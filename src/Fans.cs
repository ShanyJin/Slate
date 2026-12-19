using System;
using System.IO;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using Microsoft.Win32;
using Data=System.Collections.Generic.Dictionary<string,object>;

// Only this child owns EC ports. Parent supplies a fresh, bounded cap pair each
// sample. EOF, timeout, bad data, or failed verification all release both caps.
static class Fan {
    static Process child;
    static int[] cpu,gpu;
    static int lastCpu,lastGpu,lastMix;
    static int? weight;
    static volatile string workerError;
    static volatile bool initialized;
    static DateTime started;
    static volatile string report;
    static string fault;
    static bool recoveryNeeded,refreshCaps;
    public static void ModeChanged(){
        if(child!=null){refreshCaps=true;report=null;}
    }
    internal static bool NeedsWrite(int last,int target,bool refresh,bool retry){
        return last!=target||(refresh&&target!=255)||retry;
    }
    // A lane is either [] (firmware), [cap] (manual), or alternating
    // temperature/cap pairs. The safety envelope applies to both sources.
    static readonly int[] safety={30,30,60,30,70,60,80,85,85,100};
    public static void Validate(int[] a){
        Machine.Require(a!=null&&a.Length<=32,Locale.T("每路最多 16 个节点","Up to 16 points per channel"));
        if(a.Length==0)return;
        if(a.Length==1){Machine.Require(a[0]>=30&&a[0]<=100,Locale.T("手动上限应为 30–100%","Manual caps must be 30–100%"));return;}
        Machine.Require(a.Length>=4&&a.Length%2==0&&a[0]==30&&a[a.Length-2]==85&&a[a.Length-1]==100,Locale.T("曲线需覆盖 30–85°C，末点固定为 100%","Curves must span 30–85°C and end at 100%"));
        for(int i=0;i<a.Length;i+=2)
            Machine.Require(a[i+1]>=30&&a[i+1]<=100&&(i==0||(a[i]>a[i-2]&&a[i+1]>=a[i-1])),Locale.T("温度须递增，风扇上限不可下降","Temperatures must increase and caps cannot decrease"));
    }
    public static int Interpolate(int[] a,int t){
        if(a.Length==0)return 255;
        if(a.Length==1)return a[0];
        if(t<=a[0])return a[1];
        for(int i=2;i<a.Length;i+=2)if(t<=a[i])
            return a[i-1]+(int)Math.Ceiling((a[i+1]-a[i-1])*(t-a[i-2])/(double)(a[i]-a[i-2]));
        return 100;
    }
    public static int Weighted(int c,int g,int percent){
        Machine.Require(percent>=0&&percent<=100,Locale.T("温度权重应在 0–100% 之间","Temperature weights must be 0–100%"));
        return (c*percent+g*(100-percent)+50)/100;
    }
    internal static int CheckedHot(int c,int g){
        Machine.Require(Machine.ValidTemp(c)&&Machine.ValidTemp(g),Locale.T("温度读数无效","Invalid temperature reading")+" · CPU "+c+"°C / GPU "+g+"°C");
        return Math.Max(c,g);
    }
    public static int Target(int[] a,int t,int? hotter=null){
        return Math.Max(Interpolate(safety,hotter??t),Interpolate(a,t));
    }
    // A numeric duty can corroborate a noisy cap register. Releasing
    // control always needs exact FF. An invalid duty is never evidence.
    public static bool Verify(int requested,int cap,int duty){
        return requested==cap||(requested<=100&&duty>=0&&duty<=100&&Math.Abs(requested-duty)<=15);
    }
    internal static bool OemIdle(int status,bool running,int? firmware){
        return status==0&&(!running||firmware==0);
    }
    static bool Running(string name){
        var ps=Process.GetProcessesByName(name);
        try{return ps.Length>0;}finally{foreach(var p in ps)p.Dispose();}
    }
    static void NoConflict(){
        foreach(var n in new[]{"ecc","fan-controller"})
            Machine.Require(!Running(n),Locale.T("请先退出 ","Close ")+n+".exe");
        bool running=Running("ControlCenter")||Running("ControlCenterDaemon");
        int status=Convert.ToInt32(Registry.GetValue(@"HKEY_LOCAL_MACHINE\SOFTWARE\WOW6432Node\NL5\ControlCenter","FanControlStatus",running?-1:0)??(running?-1:0));
        int? firmware=null;
        if(running&&status==0)Machine.Try(()=>firmware=Machine.Word(Machine.Query(518),1));
        Machine.Require(OemIdle(status,running,firmware),Locale.T("原厂自定义风扇已开启或状态未知，请关闭原厂风扇控制或退出原厂面板","OEM fan control is active or unknown. Disable it or exit the OEM panel."));
    }
    public static void Start(int[] c,int[] g,bool update,int? cpuWeight){
        Machine.Require(Machine.Admin&&Machine.Known&&Machine.AC,Locale.T("风扇需要匹配的固件、管理员权限和交流电","Fan control requires supported firmware, admin rights and AC power"));
        Validate(c);Validate(g);NoConflict();
        if(cpuWeight.HasValue){
            Weighted(0,0,cpuWeight.Value);
            Machine.Require(c.Length>=4&&c.SequenceEqual(g),Locale.T("联动模式要求两路使用同一条曲线","Linked fans must share one curve"));
        }
        Machine.Require(c.Length+g.Length>0,Locale.T("请为至少一路选择曲线或手动","Choose a curve or manual control for at least one fan"));
        Machine.Require(update==(child!=null),Locale.T("接管状态已变化，请重新确认","Control state changed. Confirm again."));
        if(update){Machine.Require(!child.HasExited,Locale.T("控制进程已退出","Controller exited"));cpu=c;gpu=g;weight=cpuWeight;lastMix=0;return;}
        fault=null;report=null;recoveryNeeded=false;refreshCaps=false;
        cpu=c;gpu=g;weight=cpuWeight;lastCpu=lastGpu=lastMix=0;
        workerError=null;initialized=false;started=DateTime.UtcNow;
        var p=new Process{StartInfo=new ProcessStartInfo(System.Windows.Forms.Application.ExecutablePath,"--fan"){
            UseShellExecute=false,RedirectStandardInput=true,RedirectStandardOutput=true,CreateNoWindow=true}};
        p.OutputDataReceived+=(s,e)=>{
            if(e.Data==null||child!=p)return;
            if(e.Data=="READY")initialized=true;
            else if(e.Data.StartsWith("!"))workerError=System.Text.Encoding.UTF8.GetString(Convert.FromBase64String(e.Data.Substring(1)));
            else report=e.Data;
        };
        p.Start();child=p;p.BeginOutputReadLine();
    }
    public static void Stop(){
        if(child==null)return;
        var p=child;Machine.Try(()=>p.StandardInput.Close());
        if(!p.WaitForExit(4500)){fault=Locale.T("风扇进程无响应，请检查散热并重启","Fan process unresponsive. Check cooling and restart.");throw new Exception(fault);}
        p.WaitForExit();int code=p.ExitCode;child=null;p.Dispose();report=null;
        if(code!=0){
            recoveryNeeded=code==3||code==4;
            fault=(code==3?Locale.T("未确认风扇释放，请检查转速并重启。","Could not verify fan release. Check RPM and restart. "):"")+(workerError??(Locale.T("控制进程异常退出 · 代码 ","Controller exited with code ")+code));
            throw new Exception(fault);
        }
    }
    public static void Update(Data d){
        if(child!=null)try{
            NoConflict();
            if(child.HasExited){Stop();throw new Exception(Locale.T("风扇子进程意外结束","Fan process exited unexpectedly"));}
            Machine.Require(Machine.AC,Locale.T("已断开交流电，已请求交还 EC","AC disconnected. Returning control to the EC."));
            Machine.Require(d.ContainsKey("ct")&&d.ContainsKey("gt"),Locale.T("CPU 或 GPU 温度缺失，已请求交还 EC","CPU or GPU temperature missing. Returning control to the EC."));
            int ct=(int)d["ct"],gt=(int)d["gt"];
            if(d.ContainsKey("pkg"))ct=Math.Max(ct,(int)d["pkg"]);
            if(d.ContainsKey("nvTemp"))gt=Math.Max(gt,Convert.ToInt32(d["nvTemp"]));
            int hot=CheckedHot(ct,gt);
            lastCpu=Math.Max(ct,lastCpu-2);lastGpu=Math.Max(gt,lastGpu-2);
            if(weight.HasValue)lastMix=Math.Max(Weighted(ct,gt,weight.Value),lastMix-2);
            if(initialized){
                int x=Target(cpu,weight.HasValue?lastMix:lastCpu,hot),y=Target(gpu,weight.HasValue?lastMix:lastGpu,hot);
                child.StandardInput.WriteLine(x+","+y+","+DateTime.UtcNow.Ticks+(refreshCaps?",1":""));
                refreshCaps=false;
                child.StandardInput.Flush();
            }else Machine.Require((DateTime.UtcNow-started).TotalSeconds<15,Locale.T("初始化超过 15 秒，请检查 WMI 与 PawnIO","Startup exceeded 15 seconds. Check WMI and PawnIO."));
            var line=report;
            if(line!=null){
                var values=line.Split(',').Select(int.Parse).ToArray();
                d["caps"]=values.Take(2).ToArray();d["duty"]=values.Skip(2).Take(2).ToArray();d["sentCaps"]=values.Skip(4).ToArray();
            }
        }catch(Exception e){fault=e.Message;Machine.Try(Stop);}
        if(child!=null){d["activeLanes"]=new[]{cpu,gpu};d["cpuWeight"]=weight;d["laneTemps"]=weight.HasValue?new[]{lastMix,lastMix}:new[]{lastCpu,lastGpu};}
        d["fan"]=child!=null;d["fanError"]=fault;d["recoverFan"]=recoveryNeeded;
    }
    static Pawn io;
    public static void Recover(){
        Machine.Require(recoveryNeeded&&child==null&&Machine.Admin&&Machine.Known&&Machine.AC,Locale.T("当前不满足手动恢复条件","Manual recovery unavailable"));
        NoConflict();
        using(var m=new Mutex(false,@"Global\Access_EC")){
            try{Machine.Require(m.WaitOne(2000),Locale.T("EC 正由其他程序使用","Another program is using the EC"));}catch(AbandonedMutexException){}
            try{
                using(io=new Pawn(true)){
                    NoConflict();
                    Machine.Require(Release(true,true),Locale.T("未能确认 FF/FF。请停止高负载并检查散热，不要继续尝试接管。","Could not verify FF/FF. Stop heavy workloads and check cooling. Do not retry control."));
                    recoveryNeeded=false;fault=null;
                }
            }finally{io=null;m.ReleaseMutex();}
        }
    }
    // Single diagnostic snapshot. No arbitrary register or port arguments.
    public static int[] Inspect(){
        Machine.Require(child==null&&Machine.Admin&&Machine.Known,Locale.T("请先停止曲线并以管理员运行","Stop fan control and run as administrator"));
        NoConflict();
        using(var m=new Mutex(false,@"Global\Access_EC")){
            try{Machine.Require(m.WaitOne(500),Locale.T("EC 正由其他程序使用","Another program is using the EC"));}catch(AbandonedMutexException){}
            try{
                using(io=new Pawn(true)){
                    return new int[]{Read(44),Read(45),Read(46),Read(47),Read(88),
                        Read(176)+256*Read(177),Read(178)+256*Read(179)};
                }
            }finally{io=null;m.ReleaseMutex();}
        }
    }
    static byte In(ulong port){return (byte)io.Call("ioctl_pio_read",true,port);}
    static void Out(ulong port,ulong b){io.Call("ioctl_pio_write",false,port,b);}
    static void Ready(){
        for(int i=0;i<100;i++){if((In(0x66)&2)==0)return;Thread.Sleep(1);}
        throw new TimeoutException();
    }
    static byte Read(byte reg){
        Ready();if((In(0x66)&1)!=0)In(0x62);
        Out(0x66,0x80);Ready();Out(0x62,reg);
        for(int i=0;i<5;i++){if((In(0x66)&1)!=0)return In(0x62);Thread.Sleep(1);}
        Ready();return In(0x62);
    }
    static void Write(byte reg,int val){
        Machine.Require((reg==44||reg==45)&&(val==255||val>=30&&val<=100),Locale.T("EC 范围错误","Invalid EC range"));
        Ready();Out(0x66,0x81);Ready();Out(0x62,reg);Ready();Out(0x62,(byte)val);Ready();
    }
    static bool Release(bool first,bool second){
        for(int i=0;i<3;i++){
            if(first)Machine.Try(()=>Write(44,255));
            if(second)Machine.Try(()=>Write(45,255));
            Thread.Sleep(250);
            try{if((!first||Read(44)==255)&&(!second||Read(45)==255))return true;}catch{}
        }
        return false;
    }
    static void Error(string stage,Exception e){
        var ex=e.GetBaseException();
        string msg=stage+" · "+ex.Message+" (0x"+ex.HResult.ToString("X8")+")";
        Machine.Try(()=>{Console.WriteLine("!"+Convert.ToBase64String(System.Text.Encoding.UTF8.GetBytes(msg)));Console.Out.Flush();});
    }
    public static int Worker(){
        try{
            Machine.Require(Machine.Admin&&Console.IsInputRedirected,Locale.T("无管理员权限或后台管道未连接","Admin rights or backend connection missing"));
            Machine.Init();Machine.Require(Machine.Known,Locale.T("子进程未识别到匹配的机型和固件","Fan worker could not verify hardware and firmware"));
            return ControlLoop();
        }catch(Exception e){Error(Locale.T("初始化","Initialization"),e);return 2;}
    }
    static int ControlLoop(){
        using(var mutex=new Mutex(false,@"Global\Access_EC")){
            try{Machine.Require(mutex.WaitOne(2000),Locale.T("Access_EC 互斥锁忙，请检查其他硬件监控软件","Access_EC is busy. Check other monitoring tools."));}catch(AbandonedMutexException){}
            bool ownsFirst=false,ownsSecond=false;int result=0;
            string stage=Locale.T("打开 PawnIO 或加载 LpcACPIEC","Opening PawnIO or loading LpcACPIEC");
            try{
                io=new Pawn(true);
                stage=Locale.T("接管前检查","Preflight");
                NoConflict();
                int first=0,second=0;
                for(int i=0;i<3;i++){
                    first=Read(44);second=Read(45);
                    if(first==255&&second==255)break;
                    Thread.Sleep(250);
                }
                if(first!=255||second!=255){
                    Error(stage,new InvalidOperationException(Locale.T("上限初值非 FF，未写入 · 2C=","Initial cap was not FF. No write performed · 2C=")+first.ToString("X2")+" 2D="+second.ToString("X2")+Locale.T("。请检查原控制器是否已释放",". Check whether the previous controller released both fans.")));
                    return 4;
                }
                Console.WriteLine("READY");Console.Out.Flush();
                int a=255,b=255;
                while(true){
                    stage=Locale.T("后台心跳","Backend heartbeat");
                    var read=System.Threading.Tasks.Task.Run(()=>Console.ReadLine());
                    if(!read.Wait(6000))throw new TimeoutException(Locale.T("6 秒没有收到后台指令","No backend command for 6 seconds"));
                    if(read.Result==null)break;
                    var args=read.Result.Split(',');
                    bool refresh=args.Length==4&&args[3]=="1";
                    long issued=long.Parse(args[2]);
                    NoConflict();
                    stage=Locale.T("温度与供电保护","Temperature and power checks");
                    var query=System.Threading.Tasks.Task.Run(()=>Machine.Query(512));
                    if(!query.Wait(2000))throw new TimeoutException(Locale.T("WMI 读取超过 2 秒","WMI read exceeded 2 seconds"));
                    var sample=query.Result;
                    int c=Machine.Word(sample,1),g=Machine.Word(sample,2);
                    Machine.Require(Machine.AC,Locale.T("已断开交流电，已请求交还 EC","AC disconnected. Returning control to the EC."));
                    int hot=CheckedHot(c,g);
                    Machine.Require(Math.Abs(DateTime.UtcNow.Ticks-issued)<TimeSpan.FromSeconds(5).Ticks,Locale.T("过期请求","Stale request"));
                    Machine.Require(hot<70||(Machine.Word(sample,3)>0&&Machine.Word(sample,4)>0),Locale.T("风扇转速异常","Abnormal fan speed"));
                    int floor=Interpolate(safety,hot);
                    int x=Math.Max(floor,int.Parse(args[0])),y=Math.Max(floor,int.Parse(args[1]));
                    Machine.Require((x<=100||x==255)&&(y<=100||y==255),Locale.T("无效上限","Invalid cap"));
                    int rx=0,ry=0,dx=0,dy=0;
                    bool okX=false,okY=false;
                    stage=Locale.T("写入与回读","Write and verify");
                    for(int attempt=0;attempt<2;attempt++){
                        bool changed=false;
                        if(!okX&&NeedsWrite(a,x,refresh,attempt>0&&ownsFirst)){ownsFirst=true;Write(44,x);changed=true;}
                        if(!okY&&NeedsWrite(b,y,refresh,attempt>0&&ownsSecond)){ownsSecond=true;Write(45,y);changed=true;}
                        if(changed)Thread.Sleep(250);
                        rx=Read(44);ry=Read(45);dx=Read(46);dy=Read(47);
                        okX=Verify(x,rx,dx);okY=Verify(y,ry,dy);
                        if(okX&&okY)break;
                    }
                    Machine.Require(okX&&okY,Locale.T("请求 / 上限 / 占空比 · CPU ","Request / cap / duty · CPU ")+x+"/"+rx+"/"+dx+"，GPU "+y+"/"+ry+"/"+dy);
                    a=x;b=y;ownsFirst=a!=255;ownsSecond=b!=255;
                    Console.WriteLine(rx+","+ry+","+dx+","+dy+","+a+","+b);Console.Out.Flush();
                }
            }catch(Exception e){Error(stage,e);result=2;}
            finally{
                if((ownsFirst||ownsSecond)&&!Release(ownsFirst,ownsSecond))result=3;
                if(io!=null)io.Dispose();mutex.ReleaseMutex();
            }
            return result;
        }
    }
}

