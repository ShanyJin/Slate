using System;
using System.IO;
using System.Windows.Forms;
using System.Web.Script.Serialization;
using System.Threading.Tasks;
using Microsoft.Web.WebView2.Core;
partial class Backend {
    class Command {
        public string op{get;set;} public string language{get;set;} public string preference{get;set;} public int? weight{get;set;}
        public int n{get;set;} public int m{get;set;} public bool ac{get;set;}
        public bool update{get;set;} public int[] cpu{get;set;} public int[] gpu{get;set;}
    }
    // Never block the sampling thread or hold the hardware gate while a user reads.
    TaskCompletionSource<bool> pending;
    int questionId;
    void CancelQuestion(){
        var old=pending;pending=null;
        if(old!=null)old.TrySetResult(false);
    }
    async Task<bool> Confirm(Command a,string prompt){
        if(pending!=null||!ready||closing)return false;
        var answer=new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        pending=answer;
        int id=++questionId;
        try{
            if(!Send(new{question=id,kind=a.op,target=a.n,prompt}))return false;
            return await answer.Task&&id==questionId&&ready&&!closing;
        }finally{if(pending==answer)pending=null;}
    }
    bool switchingDisplay;
    async Task OfferRestart(int target,bool matched){
        string message=matched?Locale.T("固件已读回目标设置。重启后请核对开机模式。","Firmware reports the selected setting. Check the boot mode after restarting."):
            Locale.T("已发送切换请求，但固件尚未回报目标值。请重启后核对，当前不能确认切换成功。","Request sent. Firmware has not reported the target yet. Check the mode after restart.");
        message+=Locale.T("请保存工作。选择稍后重启不会撤销设置。"," Save your work. Restarting later keeps the request.");
        if(!await Confirm(new Command{op="restartDisplay",n=target},message))return;
#if TEST_BUILD
        if(smoke){Send(new{ok="Restart simulated"});return;}
#endif
        await gate.WaitAsync();
        try{if(!closing)await Task.Run(()=>Machine.RestartForDisplay(target));}
        finally{FinishWork();}
    }
    bool startupBusy;
    async Task StartupAction(int mode,bool onlyUpdate=false){
        if(startupBusy)return;
        startupBusy=true;
        string message=null;
        try{
            bool offer=mode==-2;
            if(offer){
                int current=await Task.Run(()=>Startup.Read());
                if(current==1||current==2||onlyUpdate&&current==0)return;
                mode=current==3?Startup.ExistingMode():2;
            }
            if(mode>=0){
                bool proceed=mode==0||await Confirm(new Command{op="startup"},(offer?Locale.T("将注册或更新本版本的登录启动任务，取消则保留当前设置。\n","Register or update the sign-in task for this version. Cancel to keep the current settings.\n"):"")+Locale.T("登录 Windows 时将以管理员权限启动下方程序。请确保目录可信且其他用户不能替换其中的文件。\n","At sign-in, Windows will run this program as administrator. Choose a trusted folder where other users cannot replace files.\n")+Application.ExecutablePath);
                if(proceed){
                    await Task.Run(()=>Startup.Save(mode));
                    message=mode==0?Locale.T("已关闭开机启动","Launch at sign-in disabled"):Locale.T("登录后将","At sign-in, Slate will ")+(mode==2?Locale.T("仅启动托盘后台","start in the tray"):Locale.T("打开面板","open the dashboard"));
                }
            }
        }catch(Exception ex){message=Locale.T("设置失败 · ","Settings failed · ")+ex.Message;}
        try{Send(new{startup=await Task.Run(()=>Startup.Read()),message});}
        catch(Exception e){Send(new{startup=-1,message=Locale.T("无法读取启动任务 · ","Cannot read the startup task · ")+e.Message});}
        finally{startupBusy=false;}
    }
    static string ModePrompt {get{return Locale.T("此档位将保持到手动停止托管，风扇策略保持不变。切档时 CPU 功耗会短暂恢复原值，新档位允许时将重新应用自定义值。","This mode stays selected until you stop control from the tray. Fan control stays unchanged. CPU limits briefly return to baseline. Slate reapplies your limits if the new mode permits them.");}}
    async void Receive(string packet){
        try{
            var json=System.Text.Encoding.UTF8.GetString(Convert.FromBase64String(packet));
            var a=new JavaScriptSerializer().Deserialize<Command>(json);
            if(a.op=="theme"){Locale.Select(a.language,true);menu.Theme(a.preference);return;}
            if(a.op=="answer"){
                if(pending!=null&&a.n==questionId)pending.TrySetResult(a.ac);
                return;
            }
#if TEST_BUILD
            if(smoke&&a.op=="testRestart"){await OfferRestart(a.n,a.ac);return;}
            if(smoke&&a.op=="mode"){
                bool accepted=await Confirm(a,ModePrompt);
                Send(new{ok=accepted?Locale.T("测试已确认","Test confirmed"):Locale.T("测试已取消","Test canceled")});return;
            }
#endif
            if(a.op=="ready"){ready=true;return;}
            if(a.op=="getStartup"){await StartupAction(-1);return;}
            if(smoke)return;
            if(a.op=="offerStartup"&&Machine.Known&&Machine.Admin){await StartupAction(-2,!a.ac);return;}
            if(a.op=="bootFans"){
                var plan=new LoginFans{Enabled=a.ac,Cpu=a.cpu,Gpu=a.gpu,Weight=a.weight};
                if(plan.Enabled&&a.cpu==null&&a.gpu==null&&!a.weight.HasValue)plan=LoginFans.Default();
                await gate.WaitAsync();
                try{
                    plan.Save();
                    control.UseLoginProfile=true;
                    control.Save();
                }finally{FinishWork();}
                return;
            }
            if(a.op=="restartDisplay"){
                if(!switchingDisplay&&Machine.HasRequest(a.n))await OfferRestart(a.n,Machine.LastMatched);
                return;
            }
            if(a.op=="setStartup"){await StartupAction(a.n);return;}
            if(a.op=="revealPower"){Send(new{ok=await Task.Run(()=>Machine.RevealPower())});return;}
            if(a.op=="refreshTray"){
                RefreshTray();
                Send(new{ok=Locale.T("已重新注册托盘图标，请检查任务栏及隐藏区","Tray icon registered again. Check the taskbar and hidden icons.")});
                return;
            }
            if(a.op=="traySettings"){
                System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("ms-settings:taskbar"){UseShellExecute=true});return;
            }
            if(a.op=="openPower"){Machine.OpenPower();return;}
            if(a.op=="inspect"){
                await gate.WaitAsync();
                try{Send(new{ec=await Task.Run(()=>Fan.Inspect())});}
                finally{FinishWork();}
                return;
            }
            if(a.op=="share"){sharing=a.ac;Share.Latest=null;Send(new{ok=sharing?Locale.T("已开启当前用户只读数据接口","Read-only sharing enabled for this user"):Locale.T("数据共享已停止","Sharing stopped")});return;}
            if(a.op=="copy"){Clipboard.SetText(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"mcp_server.py"));Send(new{ok=Locale.T("已复制 MCP 脚本路径","MCP script path copied")});return;}
            if(a.op=="stop"){await gate.WaitAsync();try{await Task.Run(()=>DisableControl());}finally{FinishWork();RequestSample();}Send(new{ok=Locale.T("自定义控制已停止","Fan control stopped")});return;}
            string prompt;
            switch(a.op){
                case "recoverFan":prompt=Locale.T("请先退出所有风扇控制软件。此操作会向两路上限写入 FF 并回读，尝试交还 EC。不会开启接管。","Close all other fan tools first. Slate will write FF to both caps and verify the result to return control to the EC. Software control will stay off.");break;
                case "display":
                    if(switchingDisplay||!Machine.Route(a.n))return;
                    prompt=Locale.T("请先保存工作。切换会暂时停止软件风扇控制，屏幕可能短暂变黑。写入后可选择立即重启或稍后重启。","Save your work. Switching temporarily releases fan control and may briefly blank the screen. You can restart now or later after the write.");
                    break;
                case "mode":Machine.Require(a.n>=0&&a.n<3,Locale.T("无效档位","Invalid mode"));prompt=ModePrompt;break;
                case "fan":prompt=(a.update?Locale.T("更新当前","Update "):Locale.T("开启","Enable "))+ Locale.T("双路风扇设置","dual fan control")+Locale.T("。接管方案和运行档位会在唤醒后恢复，可从托盘停止托管。请先关闭原厂自定义风扇并退出其他调速工具。",". Fan settings and mode resume after sleep. Stop control from the tray. Disable OEM fan control and exit other fan tools first.");break;
                case "cpu":prompt=Locale.T("更改 CPU 的 PL1 / PL2 为 ","Set CPU PL1 / PL2 to ")+a.n+" / "+a.m+Locale.T(" W。切档或从托盘正常退出时将尝试恢复原值。"," W. Slate tries to restore the original values when switching modes or exiting from the tray.");break;
                case "undo":prompt=Locale.T("恢复本次调整前的 CPU 功耗寄存器。","Restore the CPU limits recorded before this session changed them.");break;
                default:return;
            }
            if(!await Confirm(a,prompt))return;
            if(a.op=="display"){
                switchingDisplay=true;
                try{
                    bool verified;
                    await gate.WaitAsync();
                    try{
                        if(closing||suspended)return;
                        verified=await Task.Run(()=>Machine.Display(a.n));
                    }finally{FinishWork();RequestSample();}
                    if(!closing)await OfferRestart(a.n,verified);
                }finally{switchingDisplay=false;}
                return;
            }
            await gate.WaitAsync();
            try{
                if(closing||suspended)return;
                await Task.Run(()=>{
                    switch(a.op){
                        case "recoverFan":DisableControl();Fan.Recover();break;
                        case "mode":Machine.Mode(a.n);control.Mode=a.n;retryMode=DateTime.MinValue;bootNotice=null;control.Save();break;
                        case "cpu":case "undo":Power.Set(a.n,a.m,a.op=="undo");break;
                        case "fan":
                            Fan.Start(a.cpu,a.gpu,a.update,a.weight);
                            desired=control.Fans=new LoginFans{Enabled=true,Cpu=a.cpu,Gpu=a.gpu,Weight=a.weight};
                            control.UseLoginProfile=false;
                            if(!control.Mode.HasValue)Machine.Try(()=>control.Mode=Machine.CurrentMode());
                            control.Save();
                            break;
                    }
                });
                Send(new{ok=a.op=="mode"?Locale.T("已切档，正在核对风扇和功耗读数","Mode changed. Checking fans and power limits."):a.op=="fan"?Locale.T("正在检查 EC，以上限回读为准","Checking EC caps. Wait for verification."):Locale.T("设置已回读","Settings verified")});
            }finally{FinishWork();RequestSample();}
        }catch(Exception ex){Send(new{error=ex.Message});}
    }
}
