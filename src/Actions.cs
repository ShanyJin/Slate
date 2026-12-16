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
    bool startupBusy;
    async Task StartupAction(int mode){
        if(startupBusy)return;
        startupBusy=true;
        string message=null;
        try{
            bool offer=mode==-2;
            if(offer){
                int current=await Task.Run(()=>Startup.Read());
                if(current==1||current==2)return;
                mode=2;
            }
            if(mode>=0){
                bool proceed=mode==0||await Confirm(new Command{op="startup"},(offer?Locale.T("建议登录后仅启动 Slate 托盘后台 并在接电时自动接管风扇。取消可保持当前启动设置。\n","Start Slate in the tray at sign-in and control fans on AC power. Cancel to keep the current startup settings.\n"):"")+Locale.T("登录 Windows 时将以管理员权限启动下方程序。请确保目录可信且其他用户不能替换其中的文件。\n","At sign-in, Windows will run this program as administrator. Choose a trusted folder where other users cannot replace files.\n")+Application.ExecutablePath);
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
    static string ModePrompt {get{return Locale.T("风扇策略保持不变。切档时 CPU 功耗会短暂恢复原值，新档位允许时将重新应用自定义值。","Fan control stays unchanged. CPU limits briefly return to baseline. Slate reapplies your limits if the new mode permits them.");}}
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
            if(smoke&&a.op=="mode"){
                bool accepted=await Confirm(a,ModePrompt);
                Send(new{ok=accepted?Locale.T("测试已确认","Test confirmed"):Locale.T("测试已取消","Test canceled")});return;
            }
#endif
            if(a.op=="ready"){ready=true;return;}
            if(a.op=="getStartup"){await StartupAction(-1);return;}
            if(smoke)return;
            if(a.op=="offerStartup"&&Machine.Known&&Machine.Admin){await StartupAction(-2);return;}
            if(a.op=="bootFans"){
                var plan=new LoginFans{Enabled=a.ac,Cpu=a.cpu,Gpu=a.gpu,Weight=a.weight};
                if(plan.Enabled&&a.cpu==null&&a.gpu==null&&!a.weight.HasValue)plan=LoginFans.Default();
                plan.Save();
                if(!plan.Enabled)bootPending=false;
                return;
            }
            if(a.op=="setStartup"){await StartupAction(a.n);return;}
            if(a.op=="revealPower"){Send(new{ok=await Task.Run(()=>Machine.RevealPower())});return;}
            if(a.op=="openPower"){Machine.OpenPower();return;}
            if(a.op=="inspect"){
                await gate.WaitAsync();
                try{Send(new{ec=await Task.Run(()=>Fan.Inspect())});}
                finally{gate.Release();}
                return;
            }
            if(a.op=="share"){sharing=a.ac;Share.Latest=null;Send(new{ok=sharing?Locale.T("已开启当前用户只读数据接口","Read-only sharing enabled for this user"):Locale.T("数据共享已停止","Sharing stopped")});return;}
            if(a.op=="copy"){Clipboard.SetText(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"mcp_server.py"));Send(new{ok=Locale.T("已复制 MCP 脚本路径","MCP script path copied")});return;}
            if(a.op=="stop"){bootPending=false;bootNotice=null;await gate.WaitAsync();try{await Task.Run(()=>Fan.Stop());}finally{gate.Release();}Send(new{ok=Locale.T("自定义控制已停止","Fan control stopped")});return;}
            string prompt;
            switch(a.op){
                case "recoverFan":prompt=Locale.T("请先退出所有风扇控制软件。此操作会向两路上限写入 FF 并回读，尝试交还 EC。不会开启接管。","Close all other fan tools first. Slate will write FF to both caps and verify the result to return control to the EC. Software control will stay off.");break;
                case "display":prompt=Locale.T("切换显示模式可能导致短暂黑屏，核显模式会禁用独显及 NVIDIA 平台设备。请保存工作，切换后手动重启。","The screen may go blank briefly. Integrated mode disables the discrete GPU and NVIDIA platform device. Save your work and restart after switching.");break;
                case "mode":Machine.Require(a.n>=0&&a.n<3,Locale.T("无效档位","Invalid mode"));prompt=ModePrompt;break;
                case "fan":prompt=(a.update?Locale.T("更新当前","Update "):Locale.T("开启","Enable "))+ Locale.T("双路风扇设置","dual fan control")+Locale.T("。关闭窗口后后台仍会接管，托盘可交还 EC。请先关闭原厂自定义风扇并退出其他调速工具。",". Control continues after closing the window. Use the tray to release the fans. Disable OEM fan control and exit other fan tools first.");break;
                case "cpu":prompt=Locale.T("更改 CPU 的 PL1 / PL2 为 ","Set CPU PL1 / PL2 to ")+a.n+" / "+a.m+Locale.T(" W。切档或从托盘正常退出时将尝试恢复原值。"," W. Slate tries to restore the original values when switching modes or exiting from the tray.");break;
                case "undo":prompt=Locale.T("恢复本次调整前的 CPU 功耗寄存器。","Restore the CPU limits recorded before this session changed them.");break;
                default:return;
            }
            if(!await Confirm(a,prompt))return;
            await gate.WaitAsync();
            try{
                if(closing)return;
                await Task.Run(()=>{
                    switch(a.op){
                        case "recoverFan":Fan.Recover();break;
                        case "mode":Machine.Mode(a.n);break;
                        case "display":Fan.Stop();Machine.Display(a.n);break;
                        case "cpu":case "undo":Power.Set(a.n,a.m,a.op=="undo");break;
                        case "fan":bootPending=false;bootNotice=null;Fan.Start(a.cpu,a.gpu,a.update,a.weight);break;
                    }
                });
                Send(new{ok=a.op=="mode"?Locale.T("已切档，正在核对风扇和功耗读数","Mode changed. Checking fans and power limits."):a.op=="display"?Locale.T("已读回显示设置，请手动重启","Display setting verified. Restart Windows."):a.op=="fan"?Locale.T("正在检查 EC，以上限回读为准","Checking EC caps. Wait for verification."):Locale.T("设置已回读","Settings verified")});
            }finally{gate.Release();if(refresh.CurrentCount==0)refresh.Release();}
        }catch(Exception ex){Send(new{error=ex.Message});}
    }
}
