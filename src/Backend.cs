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
    ControlState control=new ControlState();
    LoginFans desired;
    volatile bool suspended;
    int wake;
    DateTime retryFan,retryMode;
    bool WantsFans {get{var plan=desired;return plan!=null&&plan.Enabled;}}
    string bootNotice;
    readonly SlateMenu menu;
    Process ui;
    BlockingCollection<string> output;
    int windows;
    string fault;
    public Backend(bool test,bool quiet,bool login){
        if(!test)try{
            control=ControlState.Load();
            desired=control.Select(login,login?LoginFans.Load():null);
        }catch(Exception e){bootNotice=e.Message;}
        trayOnly=quiet;
        smoke=test;
        var handle=dispatch.Handle;
        SynchronizationContext.SetSynchronizationContext(new WindowsFormsSynchronizationContext());
        raise=new EventWaitHandle(false,EventResetMode.AutoReset,test?@"Local\Slate.Test.Open":@"Local\Slate.Open");
        listener=ThreadPool.RegisterWaitForSingleObject(raise,(o,b)=>Post(ShowWindow),null,-1,false);
        tray.Icon=SlateMenu.TrayIcon();
        tray.Text=Locale.T("Slate · 正在初始化","Slate · Starting");
        menu=new SlateMenu(test);
        menu.Opening+=(s,e)=>menu.Prepare(fanActive,sharing,WantsFans||control.Mode.HasValue);
        menu.Action(()=>Locale.T("打开控制中心","Open Slate"),"\uE80F",(s,e)=>ShowWindow());
        menu.Action(()=>Locale.T("停止托管并交还 EC","Stop control and return fans to EC"),"\uE9CA",async (s,e)=>{
            await gate.WaitAsync();
            try{await Task.Run(()=>DisableControl());}catch(Exception ex){Alert(ex.Message);}
            finally{gate.Release();RequestSample();}
        });
        menu.Action(()=>Locale.T("停止共享","Stop sharing"),"\uE72D",(s,e)=>{sharing=false;Share.Latest=null;});
        menu.Items.Add(new ToolStripSeparator());
        menu.Action(()=>Locale.T("恢复功耗、释放风扇并退出 Slate","Restore limits, release fans and exit"),"\uE7E8",(s,e)=>Shutdown(true));
        tray.ContextMenuStrip=menu;tray.DoubleClick+=(s,e)=>ShowWindow();if(!test)WatchTray();
        Microsoft.Win32.SystemEvents.PowerModeChanged+=PowerChanged;
        Microsoft.Win32.SystemEvents.SessionEnding+=(s,e)=>{if(!e.Cancel)StopForSleep();};
        Post(Start);
    }
    void RequestSample(){
        try{refresh.Release();}catch(SemaphoreFullException){}
    }
    void DisableControl(){
        desired=null;control.Stop();bootNotice=null;
        try{Fan.Stop();}finally{control.Save();}
    }
    void FinishWork(){
        try{if(suspended)Machine.Try(Fan.Stop);}
        finally{gate.Release();}
    }
    void StopForSleep(){
        suspended=true;
        // The UI thread may already own the gate while awaiting a sample.
        // Never wait for its continuation inside a Windows power notification.
        if(gate.Wait(0))try{Machine.Try(Fan.Stop);}finally{gate.Release();}
    }
    void PowerChanged(object s,Microsoft.Win32.PowerModeChangedEventArgs e){
        if(e.Mode==Microsoft.Win32.PowerModes.Suspend)StopForSleep();
        if(e.Mode==Microsoft.Win32.PowerModes.Resume){
            Interlocked.Exchange(ref wake,1);
            suspended=false;
            RequestSample();
        }
    }
    Data SampleControl(){
        if(Interlocked.Exchange(ref wake,0)!=0){
            Machine.Try(Fan.Stop);
            retryMode=retryFan=DateTime.MinValue;
        }
        var d=Machine.Sample();
        if(smoke||closing||suspended||Volatile.Read(ref wake)!=0||!Machine.Known||!Machine.Admin)return d;
        bool ac=Machine.AC;
        var now=DateTime.UtcNow;
        if(ac&&!(bool)d["recoverFan"]&&d.ContainsKey("mode")&&now>=retryMode&&(WantsFans||control.Mode.HasValue)){
            int current=(int)d["mode"];
            if(current>=0&&current<=2)try{
                if(WantsFans&&!control.Mode.HasValue){
                    control.Mode=current;
                    control.Save();
                }
                if(control.Mode.HasValue){
                    if(current!=control.Mode.Value||!Machine.PlanMatches(current)){
                        Machine.Mode(control.Mode.Value,true);
                        retryMode=now.AddSeconds(10);
                    }
                    d["mode"]=control.Mode.Value;
                    bootNotice=null;
                }
            }catch(Exception e){
                retryMode=now.AddSeconds(30);
                bootNotice=Locale.T("档位恢复失败 · ","Mode restore failed · ")+e.Message;
            }
        }
        if(WantsFans&&now>=retryFan&&ControlState.CanStart(d,ac,suspended||closing||Volatile.Read(ref wake)!=0)){
            retryFan=now.AddSeconds(15);
            try{
                Fan.Start(desired.Cpu,desired.Gpu,false,desired.Weight);
                Fan.Update(d);
                if(control.Fans!=desired||control.UseLoginProfile){
                    control.Fans=desired;control.UseLoginProfile=false;control.Save();
                }
            }catch(Exception e){d["fanError"]=e.Message;}
        }
        d["fanPending"]=WantsFans&&!(bool)d["fan"];
        if((bool)d["fanPending"]){
            d["activeLanes"]=new[]{desired.Cpu,desired.Gpu};
            d["cpuWeight"]=desired.Weight;
        }
        return d;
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
            if(bootNotice!=null)Alert(bootNotice);
            if(!trayOnly)ShowWindow();

            while(!closing){
                if(suspended){await refresh.WaitAsync(1500);continue;}
                await gate.WaitAsync();
                try{
                    if(closing)break;
                    if(suspended)continue;
                    Data d=await Task.Run(()=>SampleControl());
                    if(closing)break;
                    d["bootNotice"]=bootNotice;
                    d["sharing"]=sharing;
                    Share.Latest=sharing?new JavaScriptSerializer().Serialize(d):null;
                    if(fault!=(string)d["fanError"]){
                        fault=(string)d["fanError"];if(fault!=null)Alert(fault);
                    }
                    fanActive=(bool)d["fan"];
                    tray.Text="Slate · "+((bool)d["fan"]?Locale.T("软件接管","Fan control on"):WantsFans?Locale.T("等待恢复","Pending"):Locale.T("未接管","EC auto"))+(sharing?Locale.T(" · 共享中"," · Sharing"):"");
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
                finally{FinishWork();}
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
