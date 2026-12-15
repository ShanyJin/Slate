using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Management;
using System.Runtime.InteropServices;
using System.Security.Principal;
using System.Threading;
using System.Windows.Forms;
using Data = System.Collections.Generic.Dictionary<string,object>;

static class Machine {
    public static bool Admin = new WindowsPrincipal(WindowsIdentity.GetCurrent()).IsInRole(WindowsBuiltInRole.Administrator);
    static readonly Data info = new Data();
    public static bool Known,Compatible;
    public static int Sku,Version;
    public static string Card,Framework;
    static string[] schemes = {"a9932169-f1fb-4dff-9034-fe1c4ca1886e","653fbb7f-248b-41d0-aa49-03fabbfd5e8e","5da85d85-eb0c-4710-a805-6da8bbcf1f02"};
    public static void Require(bool ok,string message) { if(!ok) throw new InvalidOperationException(message); }
    public static void Each(string query,Action<ManagementObject> f,bool wmi=false) {
        using(var q=new ManagementObjectSearcher(wmi?@"root\wmi":@"root\cimv2","SELECT "+query))
        using(var rows=q.Get()) foreach(ManagementObject row in rows) using(row) f(row);
    }
    public static void Try(Action a) {try{a();}catch(Exception e){Trace.WriteLine(e.Message);}}
    public static void Init(){
        Each("Model,Manufacturer FROM Win32_ComputerSystem",r=>{info["model"]=r["Model"];info["brand"]=r["Manufacturer"];});
        Each("Name,NumberOfCores,NumberOfLogicalProcessors FROM Win32_Processor",r=>{info["cpu"]=r["Name"];info["cores"]=r["NumberOfCores"];info["threads"]=r["NumberOfLogicalProcessors"];});
        Each("SMBIOSBIOSVersion FROM Win32_BIOS",r=>info["bios"]=r["SMBIOSBIOSVersion"]);
        var video=new List<string>();
        Each("Name,PNPDeviceID,DriverVersion FROM Win32_VideoController",r=>{
            string id=""+r["PNPDeviceID"];
            if(id.StartsWith("PCI")) video.Add(""+r["Name"]);
            if(id.StartsWith(@"PCI\VEN_10DE&DEV_28A0&SUBSYS_1517152D&REV_A1\")){Card=id;info["driver"]=r["DriverVersion"];}
        });
        info["video"]=video;
        // Disabled GPUs can disappear from Win32_VideoController while still
        // being present in PnP. Keep the exact device ID for the return to MSHybrid.
        Try(()=>Each(@"DeviceID FROM Win32_PnPEntity WHERE DeviceID LIKE 'ACPI%NVDA0820%' OR DeviceID LIKE 'PCI%1517152D%'",r=>{
            string id=""+r["DeviceID"];
            if(id.StartsWith(@"ACPI\NVDA0820\"))Framework=id;
            if(id.StartsWith(@"PCI\VEN_10DE&DEV_28A0&SUBSYS_1517152D&REV_A1\"))Card=id;
        }));
        var disks=new List<string>(); var ram=new List<string>();
        Try(()=>Each("Model,Size FROM Win32_DiskDrive",r=>disks.Add(r["Model"]+" · "+Math.Round(Convert.ToDouble(r["Size"])/1e9)+" GB")));
        Try(()=>Each("Capacity,ConfiguredClockSpeed FROM Win32_PhysicalMemory",r=>ram.Add((Convert.ToInt64(r["Capacity"])>>30)+" GB · "+r["ConfiguredClockSpeed"]+" MT/s")));
        info["ram"]=ram; info["disks"]=disks;
        Try(()=>Each("DesignedCapacity FROM BatteryStaticData",r=>info["design"]=r["DesignedCapacity"],true));
        Try(()=>Each("FullChargedCapacity FROM BatteryFullChargedCapacity",r=>info["full"]=r["FullChargedCapacity"],true));
        Try(()=>Each("CycleCount FROM BatteryCycleCount",r=>info["cycles"]=r["CycleCount"],true));
        Try(()=>{
            var b=Query(513); Sku=Word(b,1);Version=BitConverter.ToUInt16(b,0);
            Compatible=Version>=0x100&&Version<0x400&&Sku>=48&&Sku<=55;
            info["sku"]=Sku;info["protocol"]=Version.ToString("X4");
            if(Compatible) {
                var a=Query(514); info["adapter"]=Word(a,2); info["dds"]=Word(a,5)==2; info["hsr"]=Word(a,3)==2;
            }
        });
        Known=Compatible&&Sku==48&&Version==0x10D&&""+info["brand"]=="COLORFUL"&&""+info["model"]=="G15 24"&&
            (""+info["cpu"]).Contains("13620H")&&""+info["bios"]=="DQ121";
        info["known"]=Known;info["admin"]=Admin;info["compatible"]=Compatible;info["devices"]=Card!=null&&Framework!=null;
        info["pawn"]=File.Exists(Pawn.Lib);
        info["plans"]=schemes.Select(s=>Microsoft.Win32.Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Control\Power\User\PowerSchemes\"+s)!=null).ToArray();
        if(Known) Try(()=>Power.Open(info));
    }
    // RW_GMWMI accepts a 32-byte request, then returns a different buffer.
    // 0xFA00 selects telemetry. Only the two explicit actions below use 0xFB00.
    static Mutex bus=new Mutex(false,@"Local\Slate.GMWMI");
    static byte[] Transfer(int sub,int? value) {
        bool locked=false;
        try {
            try{locked=bus.WaitOne(1200);}catch(AbandonedMutexException){locked=true;}
            Require(locked,Locale.T("固件接口忙","Firmware interface busy"));
            byte[] b=new byte[32]; b[1]=(byte)(value.HasValue?251:250); b[2]=(byte)sub;b[3]=(byte)(sub>>8);
            if(value.HasValue)b[4]=(byte)value.Value;
            bool sent=false;
            Each("* FROM RW_GMWMI",o=>{if(!sent){o["BufferBytes"]=b;o.Put();sent=true;}},true);
            Require(sent,Locale.T("未找到 RW_GMWMI","RW_GMWMI unavailable"));
            byte[] res=null;Each("* FROM RW_GMWMI",o=>{if(res==null)res=(byte[])o["BufferBytes"];},true);
            Require(res!=null&&res.Length==32,Locale.T("固件返回长度错误","Invalid firmware response length"));
            if(!value.HasValue){
                int response=BitConverter.ToUInt16(res,2);
                Require(response==sub||(sub==515&&response==0),Locale.T("固件响应与查询不匹配","Unexpected firmware response"));
            }
            return res;
        } finally {if(locked)bus.ReleaseMutex();}
    }
    public static byte[] Query(int sub){return Transfer(sub,null);}
    public static int Word(byte[] b,int n){return BitConverter.ToInt32(b,n*4);}
    public static bool ValidTemp(int n){return n>0&&n<=115;}
    public static bool AC {get{return SystemInformation.PowerStatus.PowerLineStatus==PowerLineStatus.Online;}}
    public static int CurrentMode(){
        int mode=Word(Query(768),1);
        Require(mode>=0&&mode<=2,Locale.T("无法确认运行模式","Cannot verify operating mode"));
        return mode;
    }
    public static void Mode(int n){
        Require(Known&&n>=0&&n<3&&AC,Locale.T("仅支持适配机型接入电源时切换","Switching requires AC power and supported hardware"));
        var old=Active();var id=new Guid(schemes[n]); int prev=CurrentMode();
        Require(n!=prev,Locale.T("已在此档位","Mode already active"));
        var limits=Power.BeforeMode(prev);
        bool switched=false;
        try{
            Require(PowerSetActiveScheme(IntPtr.Zero,ref id)==0,Locale.T("原厂电源方案不可用，请确认已安装原厂控制中心","OEM power plan missing. Check the OEM control center installation."));
            switched=true;
            Transfer(768,n);Thread.Sleep(350);
            Require(CurrentMode()==n&&Active()==id,Locale.T("档位回读不一致","Mode verification failed"));
        }catch(Exception ex){
            if(switched){
                PowerSetActiveScheme(IntPtr.Zero,ref old);
                Try(()=>Transfer(768,prev));
                Thread.Sleep(350);
            }
            try{
                Require(CurrentMode()==prev&&Active()==old,Locale.T("无法确认原档位，请检查功耗","Cannot verify previous mode. Check power limits."));
                Power.AfterMode(limits,prev);
            }catch(Exception rollback){throw new InvalidOperationException(ex.Message+" · "+rollback.Message);}
            throw;
        }finally{Fan.ModeChanged();}
        try{Power.AfterMode(limits,n);}
        catch(Exception e){throw new InvalidOperationException(Locale.T("已切档 · ","Mode changed · ")+e.Message);}
    }
    static void Device(string id,bool disable){
        Run("pnputil.exe",(disable?"/disable-device ":"/enable-device ")+"\""+id+"\"");Thread.Sleep(1000);
    }
    public static void Display(int n){
        Require(Known&&Admin&&n>=1&&n<=3&&AC&&!(bool)info["dds"],Locale.T("需要管理员、接入电源及匹配的显卡接口","Requires admin rights, AC and a supported graphics interface"));
        var b=Query(515);int prev=Word(b,1);
        Require(prev>=1&&prev<=3&&prev!=n,Locale.T("当前模式无效或已选中","Invalid or current mode"));
        if(n==3) Require(prev==1&&Word(b,2)==0&&Word(b,3)==1,Locale.T("请拔掉外接显示器并在混合模式重启后操作","Disconnect external displays and restart in Hybrid mode first"));
        bool change=n==3||prev==3;
        if(change)Require(Card!=null&&Framework!=null,Locale.T("显卡或 NVIDIA 平台设备未匹配，已阻止切换","GPU or NVIDIA platform device not matched. Switch blocked."));
        Gpu.Close();
        try {
            if(change){Device(Card,n==3);Device(Framework,n==3);}
            Transfer(515,n);Thread.Sleep(500);
            Require(Word(Query(515),1)==n,Locale.T("显示模式回读不符，请检查设备管理器","Display verification failed. Check Device Manager."));
        }catch{
            Try(()=>Transfer(515,prev));
            if(change){Try(()=>Device(Card,false));Try(()=>Device(Framework,false));}
            throw;
        }
    }
    static void Run(string file,string args){
        using(var p=Process.Start(new ProcessStartInfo(Path.Combine(Environment.SystemDirectory,file),args){CreateNoWindow=true,UseShellExecute=false})){
            Require(p.WaitForExit(15000)&&p.ExitCode==0,file+Locale.T(" 执行失败，请检查权限及设备状态"," failed. Check permissions and device status."));
        }
    }
    [DllImport("powrprof.dll")]static extern uint PowerGetActiveScheme(IntPtr k,out IntPtr g);
    [DllImport("kernel32.dll")]static extern IntPtr LocalFree(IntPtr p);
    [DllImport("powrprof.dll")]static extern uint PowerSetActiveScheme(IntPtr k,ref Guid g);
    static Guid Active(){IntPtr p;Require(PowerGetActiveScheme(IntPtr.Zero,out p)==0,Locale.T("电源方案不可读","Cannot read power plan"));try{return (Guid)Marshal.PtrToStructure(p,typeof(Guid));}finally{LocalFree(p);}}
    static readonly string[] hiddenKeys={
        "7f2f5cfa-f10c-4823-b5e1-e93ae85f46b5",
        "93b8b6dc-0698-4d1c-9ee4-0644e900c85d",
        "bae08b81-2d5e-4688-ad6a-13243356654b"
    };
    static bool Visible(string key){
        var value=Microsoft.Win32.Registry.GetValue(@"HKEY_LOCAL_MACHINE\SYSTEM\CurrentControlSet\Control\Power\PowerSettings\54533251-82be-4824-96c1-47b60b740d00\"+key,"Attributes",null);
        return value!=null&&(Convert.ToInt32(value)&1)==0;
    }
    public static string RevealPower(){
        Require(Admin,Locale.T("需要管理员权限","Administrator required"));
        var failures=new List<string>();
        foreach(string key in hiddenKeys){
            try{
                if(!Visible(key))Run("powercfg.exe","-attributes SUB_PROCESSOR "+key+" -ATTRIB_HIDE");
                if(!Visible(key))failures.Add(key);
            }catch{failures.Add(key);}
        }
        Require(failures.Count==0,Locale.T("未能显示或验证以下选项 · ","Cannot reveal or verify · ")+String.Join(" / ",failures));
        return Locale.T("三项设置均已显示，重新打开高级电源选项即可查看","All three options are visible. Reopen Advanced Power Options.");
    }
    public static void OpenPower(){
        Process.Start(new ProcessStartInfo(Path.Combine(Environment.SystemDirectory,"control.exe"),"powercfg.cpl,,3"){UseShellExecute=false});
    }
    [DllImport("kernel32.dll")]static extern bool GetSystemTimes(out long idle,out long kernel,out long user);
    [DllImport("kernel32.dll")]static extern bool GlobalMemoryStatusEx([In,Out]ulong[] m);
    [DllImport("pdh.dll")]static extern int PdhOpenQuery(string s,IntPtr x,out IntPtr q);
    [DllImport("pdh.dll",CharSet=CharSet.Unicode)]static extern int PdhAddEnglishCounter(IntPtr q,string s,IntPtr x,out IntPtr c);
    [DllImport("pdh.dll")]static extern int PdhCollectQueryData(IntPtr q);
    [DllImport("pdh.dll")]static extern int PdhGetFormattedCounterValue(IntPtr c,uint fmt,IntPtr type,out Counter v);
    struct Counter{public uint status;public double val;}
    static IntPtr freq,qry;
    static long lastTotal,lastIdle;
    static void Windows(Data d){
        long i,k,u; if(GetSystemTimes(out i,out k,out u)){
            if(lastTotal>0&&k+u>lastTotal)d["load"]=Math.Round(100-100.0*(i-lastIdle)/(k+u-lastTotal),1);
            lastIdle=i;lastTotal=k+u;
        }
        ulong[] mem=new ulong[8];mem[0]=64;
        if(GlobalMemoryStatusEx(mem)){d["memTotal"]=Math.Round(mem[1]/1073741824.0,1);d["mem"]=Math.Round((mem[1]-mem[2])/1073741824.0,1);}
        if(qry==IntPtr.Zero&&PdhOpenQuery(null,IntPtr.Zero,out qry)==0)
            PdhAddEnglishCounter(qry,@"\Processor Information(_Total)\% Processor Performance",IntPtr.Zero,out freq);
        Counter v;
        if(freq!=IntPtr.Zero&&PdhCollectQueryData(qry)==0&&PdhGetFormattedCounterValue(freq,0x8200,IntPtr.Zero,out v)==0&&v.status<=1&&Known)
            d["ghz"]=Math.Round(2.4*v.val/100,2);
        d["ac"]=AC;
        var percent=SystemInformation.PowerStatus.BatteryLifePercent;
        if(percent<=1&&percent>=0)d["battery"]=Math.Round(100*percent);
        Try(()=>Each("RemainingCapacity,Voltage,ChargeRate,DischargeRate,Charging,Discharging FROM BatteryStatus",r=>{
            d["remaining"]=r["RemainingCapacity"];d["batV"]=Convert.ToDouble(r["Voltage"])/1000;
            d["batW"]=(Convert.ToDouble(r["ChargeRate"])-Convert.ToDouble(r["DischargeRate"]))/1000;
            d["charging"]=r["Charging"];d["discharging"]=r["Discharging"];
        },true));
        Try(()=>d["powerVisible"]=hiddenKeys.Count(Visible));
    }
    public static Data Sample(){
        var d=new Data(info); d["utc"]=DateTime.UtcNow.ToString("o");
        Try(()=>Windows(d));
        if(Compatible){
            Try(()=>{
                var b=Query(512);
                if(ValidTemp(Word(b,1)))d["ct"]=Word(b,1);
                if(ValidTemp(Word(b,2)))d["gt"]=Word(b,2);
                if(d.ContainsKey("ct")){d["cr"]=Word(b,3)&65535;d["gr"]=Word(b,4)&65535;d["brightnessCode"]=Word(b,5);}
                if(Sku==52||Sku==53){var sys=Query(519);d["st"]=Word(sys,1);d["sr"]=Word(sys,2);}
            });
            Try(()=>{var b=Query(515); d["display"]=Word(b,1);d["hdmi"]=Word(b,2);d["boot"]=Word(b,3);});
            if(Version>=262)Try(()=>d["mode"]=Word(Query(768),1));
        }
        if(!d.ContainsKey("display")||(int)d["display"]!=3)Try(()=>Gpu.Sample(d));
        Try(()=>Power.Sample(d));
        Fan.Update(d);
        return d;
    }
}



