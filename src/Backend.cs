using System;
using System.Collections.Generic;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows.Forms;
using Data=System.Collections.Generic.Dictionary<string,object>;

// A tray process owns the sampling loop. The window uses only inherited
// streams, never a network port or a public device-command pipe.
partial class Backend:ApplicationContext {
    readonly NotifyIcon tray=new NotifyIcon();
    readonly Control dispatch=new Control();
    readonly SemaphoreSlim gate=new SemaphoreSlim(1,1);
    readonly SemaphoreSlim refresh=new SemaphoreSlim(0,1);
    readonly bool smoke,trayOnly;
    readonly Queue<object> history=new Queue<object>();
    readonly EventWaitHandle raise;
    readonly RegisteredWaitHandle listener;
    volatile bool sharing,closing;
    bool ready,fanActive;
    volatile bool bootPending;
    string bootNotice;
    readonly SlateMenu menu;
    Process ui;
    BlockingCollection<string> output;
    int windows;
    string fault;
    public Backend(bool test,bool quiet,bool login){
        bootPending=login&&!test;
        trayOnly=quiet;
        smoke=test;
        var handle=dispatch.Handle;
        SynchronizationContext.SetSynchronizationContext(new WindowsFormsSynchronizationContext());
        raise=new EventWaitHandle(false,EventResetMode.AutoReset,test?@"Local\Slate.Test.Open":@"Local\Slate.Open");
        listener=ThreadPool.RegisterWaitForSingleObject(raise,(o,b)=>Post(ShowWindow),null,-1,false);
        tray.Icon=SlateMenu.TrayIcon();
        tray.Text=Locale.T("Slate · 正在初始化","Slate · Starting");
        menu=new SlateMenu(test);
        menu.Opening+=(s,e)=>menu.Prepare(fanActive,sharing);
        menu.Action(()=>Locale.T("打开控制中心","Open Slate"),"\uE80F",(s,e)=>ShowWindow());
        menu.Action(()=>Locale.T("交还 EC 自动控制","Return fans to EC"),"\uE9CA",async (s,e)=>{
            await gate.WaitAsync();
            bootPending=false;
            try{await Task.Run(()=>Fan.Stop());}catch(Exception ex){Alert(ex.Message);}
            finally{gate.Release();}
        });
        menu.Action(()=>Locale.T("停止共享","Stop sharing"),"\uE72D",(s,e)=>{sharing=false;Share.Latest=null;});
        menu.Items.Add(new ToolStripSeparator());
        menu.Action(()=>Locale.T("恢复功耗、释放风扇并退出 Slate","Restore limits, release fans and exit"),"\uE7E8",(s,e)=>Shutdown(true));
        tray.ContextMenuStrip=menu;tray.DoubleClick+=(s,e)=>ShowWindow();if(!test)WatchTray();
        Microsoft.Win32.SystemEvents.PowerModeChanged+=PowerChanged;
        Microsoft.Win32.SystemEvents.SessionEnding+=(s,e)=>StopForSleep();
        Post(Start);
    }
    void StopForSleep(){
        bootPending=false;
        if(gate.Wait(1500))try{Machine.Try(Fan.Stop);}finally{gate.Release();}
    }
    void PowerChanged(object s,Microsoft.Win32.PowerModeChangedEventArgs e){
        if(e.Mode==Microsoft.Win32.PowerModes.Suspend)StopForSleep();
    }
    void Post(Action a){if(!closing)Machine.Try(()=>dispatch.BeginInvoke(a));}
    void Alert(string msg){
        if(smoke)File.AppendAllText("smoke.error",msg+Environment.NewLine);
        else tray.ShowBalloonTip(4500,"Slate",msg,ToolTipIcon.Warning);
    }
    async void Start(){
        try{
            await Task.Run(()=>Machine.Init());
            if(closing)return;
            if(!smoke)Share.Start();
            if(!trayOnly)ShowWindow();
            var bootClock=Stopwatch.StartNew();
            while(!closing){
                await gate.WaitAsync();
                try{
                    if(closing)break;
                    Data d=await Task.Run(()=>Machine.Sample());
                    if(closing)break;
                    if(bootPending){
                        try{
                            var plan=LoginFans.Load();
                            if(!plan.Enabled||!Machine.Known||!Machine.Admin||!Machine.AC||(bool)d["fan"])bootPending=false;
                            else if(LoginFans.Ready(d)){
                                bootPending=false;
                                await Task.Run(()=>Fan.Start(plan.Cpu,plan.Gpu,false,plan.Weight));
                                Fan.Update(d);
                            }else if(bootClock.Elapsed.TotalSeconds>=30){
                                bootPending=false;
                                bootNotice=Locale.T("登录接管已跳过，请检查温度与驱动","Skipped sign-in control. Check sensors and drivers.");
                            }
                        }catch(Exception ex){
                            bootPending=false;
                            bootNotice=Locale.T("登录接管失败 · ","Sign-in control failed · ")+ex.Message;
                        }
                        if(bootNotice!=null)Alert(bootNotice);
                    }
                    d["bootNotice"]=bootNotice;
                    d["sharing"]=sharing;
                    Share.Latest=sharing?new JavaScriptSerializer().Serialize(d):null;
                    if(fault!=(string)d["fanError"]){
                        fault=(string)d["fanError"];if(fault!=null)Alert(fault);
                    }
                    fanActive=(bool)d["fan"];
                    tray.Text="Slate · "+((bool)d["fan"]?Locale.T("软件接管","Fan control on"):Locale.T("未接管","EC auto"))+(sharing?Locale.T(" · 共享中"," · Sharing"):"");
                    Func<string,object> get=k=>d.ContainsKey(k)?d[k]:null;
                    history.Enqueue(new{tc=Math.Max(Convert.ToInt32(get("ct")),Convert.ToInt32(get("pkg"))),
                        tg=Math.Max(Convert.ToInt32(get("gt")),Convert.ToInt32(get("nvTemp"))),cr=get("cr"),gr=get("gr"),utc=d["utc"]});
                    if(history.Count>80)history.Dequeue();
#if TEST_BUILD
                    if(trayOnly&&history.Count==1&&windows==0){
                        File.AppendAllText("smoke.log","tray sampled without window"+Environment.NewLine);
                        foreach(string theme in new[]{"dark","light"}){
                            Locale.Select(theme=="dark"?"zh-CN":"en",false);menu.Theme(theme);menu.Show(new System.Drawing.Point(15,15));
                            menu.Prepare(true,true);menu.Items[2].Select();menu.Refresh();
                            using(var bmp=new System.Drawing.Bitmap(menu.Width,menu.Height)){
                                menu.DrawToBitmap(bmp,menu.ClientRectangle);
                                bmp.Save("tray-"+theme+".png",System.Drawing.Imaging.ImageFormat.Png);
                            }
                            menu.Hide();
                        }
                        Locale.Select("zh-CN",false);raise.Set();
                    }
#endif
                    if(ready)Send(new{data=d,history=history.ToArray()});
                }catch(Exception e){Machine.Try(Fan.Stop);Send(new{error=e.Message});}
                finally{gate.Release();}
                await refresh.WaitAsync(1500);
            }
        }catch(Exception e){if(!smoke)MessageBox.Show(e.Message,"Slate");else Alert(e.ToString());Shutdown();}
    }
    bool Send(object obj){
        var q=output;
        if(q!=null&&!q.IsAddingCompleted)
            return q.TryAdd(Convert.ToBase64String(Encoding.UTF8.GetBytes(new JavaScriptSerializer().Serialize(obj))));
        return false;
    }
    void ShowWindow(){
        if(closing)return;
        if(windows>0&&!tray.Visible)RefreshTray();
        if(ui!=null&&!ui.HasExited){Send(new{activate=true});return;}
        CancelQuestion();ready=false;windows++;
        var p=new Process{StartInfo=new ProcessStartInfo(Application.ExecutablePath,smoke?"--test-ui":"--ui"){
            UseShellExecute=false,CreateNoWindow=true,RedirectStandardInput=true,RedirectStandardOutput=true}};
        var q=new BlockingCollection<string>(8);
        p.OutputDataReceived+=(s,e)=>{
            if(e.Data==null||e.Data.Length>32768)return;
            Post(()=>{if(p==ui&&!closing)Receive(e.Data);});
        };
        p.EnableRaisingEvents=true;
        p.Exited+=(s,e)=>Post(()=>{
            q.CompleteAdding();
            if(ui!=p)return;
            CancelQuestion();ui=null;ready=false;output=null;
            if(smoke){
                if(windows==1&&p.ExitCode==0)ShowWindow();
                else Shutdown();
            }else if(windows==1)tray.ShowBalloonTip(3000,Locale.T("Slate 仍在运行","Slate is still running"),Locale.T("双击托盘图标重新打开。右键可释放风扇并退出。","Double-click to open. Right-click to release fans and exit."),ToolTipIcon.Info);
        });
        if(smoke)p.StartInfo.EnvironmentVariables["SLATE_TEST_VIEW"]=windows.ToString();
        p.Start();ui=p;output=q;p.BeginOutputReadLine();
        Task.Run(()=>{
            try{foreach(var line in q.GetConsumingEnumerable()){p.StandardInput.WriteLine(line);p.StandardInput.Flush();}}
            catch(IOException){}catch(InvalidOperationException){}
            finally{Machine.Try(()=>p.StandardInput.Close());}
        });
    }
    async void Shutdown(bool restore=false){
        if(closing)return;
        closing=true;CancelQuestion();Share.Latest=null;
        if(output!=null)output.CompleteAdding();
        await gate.WaitAsync();
        try{await Task.Run(()=>{try{Fan.Stop();}finally{Gpu.Close();if(restore&&!smoke)Power.RestoreOwned();}});}
        catch(Exception e){if(!smoke)MessageBox.Show(e.Message,"Slate");}
        finally{
            trayWatch.Stop();trayWatch.Dispose();listener.Unregister(null);raise.Dispose();tray.Visible=false;var icon=tray.Icon;tray.Dispose();icon.Dispose();menu.Dispose();
            dispatch.Dispose();gate.Release();ExitThread();
        }
    }
}
