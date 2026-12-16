using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.IO.Pipes;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Principal;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows.Forms;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;

partial class Slate:Form {
    static bool smoke=false;
    [DllImport("user32.dll")]static extern bool SetProcessDPIAware();
    [DllImport("dwmapi.dll")]static extern int DwmSetWindowAttribute(IntPtr hwnd,int attr,ref int value,int size);
    [STAThread]static int Main(string[] args){
        try {
            string arg=args.Length==0?"":args[0];
#if TEST_BUILD
            smoke=true;
#else
            if(!Machine.Admin)return 2;
            if(arg=="--fan")return Fan.Worker();
            if(arg=="--json")return Share.Read();
#endif
            SetProcessDPIAware();Application.EnableVisualStyles();
            if(arg==(smoke?"--test-ui":"--ui")){
                if(!Console.IsInputRedirected||!Console.IsOutputRedirected)return 2;
                Application.Run(new Slate());return 0;
            }
            bool first;
            using(var m=new Mutex(true,@"Local\Slate.Panel"+(smoke?".Test":""),out first)){
                if(!first){
                    if(arg=="--tray"||arg=="--logon")return 0;
                    try{using(var ev=EventWaitHandle.OpenExisting(@"Local\Slate.Open"))ev.Set();}
                    catch{MessageBox.Show(Locale.T("已有旧版 Slate 在运行，请先关闭旧版。","An older Slate instance is running. Exit it first."));}
                    return 1;
                }
                Application.Run(new Backend(smoke,arg=="--tray",arg=="--tray"||arg=="--logon"));GC.KeepAlive(m);
            }
            return 0;
        }catch(Exception e){if(args.Length==0)MessageBox.Show(e.Message);return 2;}
    }
    WebView2 web=new WebView2{Dock=DockStyle.Fill,DefaultBackgroundColor=Color.FromArgb(27,28,31)};
    readonly string dir=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"SlatePanel");
    const string origin="https://slate.invalid/";
    volatile bool closing;
    static string Asset(string key){using(var s=new StreamReader(Assembly.GetExecutingAssembly().GetManifestResourceStream(key)))return s.ReadToEnd();}
    public Slate(){
        Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath);Text=Locale.T("Slate   ·   笔记本控制中心","Slate   ·   Laptop Control Center");BackColor=Color.FromArgb(27,28,31);
        float scale;using(var g=CreateGraphics())scale=g.DpiX/96;
        Size=new Size((int)(1180*scale),(int)(800*scale));MinimumSize=new Size(780,580);
        StartPosition=FormStartPosition.CenterScreen;Controls.Add(web);
        int on=1;DwmSetWindowAttribute(Handle,20,ref on,4);
        Shown+=Open;
        FormClosing+=(s,e)=>closing=true;
    }
    async void Open(object sender,EventArgs ev){
        try{

            var env=await CoreWebView2Environment.CreateAsync(null,Path.Combine(dir,smoke?"Test":"Web"));
            await web.EnsureCoreWebView2Async(env);
            var w=web.CoreWebView2;var settings=w.Settings;
            settings.AreDevToolsEnabled=false;settings.AreDefaultContextMenusEnabled=false;settings.AreBrowserAcceleratorKeysEnabled=false;
            settings.IsStatusBarEnabled=false;settings.IsZoomControlEnabled=false;
            string html=Asset("index").Replace("/*CSS*/",Asset("style")).Replace("/*JS*/",Asset("app").Replace("/*CPU*/",Asset("cpu")).Replace("/*SETTINGS*/",Asset("settings")).Replace("/*EDITOR*/",Asset("editor")));
            w.AddWebResourceRequestedFilter("*",CoreWebView2WebResourceContext.All);
            w.WebResourceRequested+=(s,e)=>{
                bool ok=e.Request.Uri==origin;
                e.Response=env.CreateWebResourceResponse(new MemoryStream(System.Text.Encoding.UTF8.GetBytes(ok?html:"")),ok?200:404,ok?"OK":"Not Found","Content-Type: text/html; charset=utf-8\r\nCache-Control: no-store");
            };
            w.NavigationStarting+=(s,e)=>e.Cancel=e.Uri!=origin;
            w.NewWindowRequested+=(s,e)=>e.Handled=true;
            w.PermissionRequested+=(s,e)=>{
                e.SavesInProfile=false;
                e.State=CoreWebView2PermissionState.Deny;
            };
            w.WebMessageReceived+=(s,e)=>{
                if(e.Source!=origin||closing)return;
                try{
                    if(e.WebMessageAsJson.Contains("\"theme\"")){
                        var msg=new JavaScriptSerializer().Deserialize<System.Collections.Generic.Dictionary<string,object>>(e.WebMessageAsJson);
                        if((string)msg["op"]=="theme"){
                            Locale.Select(msg.ContainsKey("language")?msg["language"] as string:null,false);
                            Text=Locale.T("Slate   ·   笔记本控制中心","Slate   ·   Laptop Control Center");
                            int dark=(bool)msg["light"]?0:1;
                            DwmSetWindowAttribute(Handle,20,ref dark,4);
                        }
                    }
                    Console.WriteLine(Convert.ToBase64String(System.Text.Encoding.UTF8.GetBytes(e.WebMessageAsJson)));
                    Console.Out.Flush();
                }catch{Close();}
            };
            Listen();
            w.Navigate(origin);
        }catch(Exception ex){if(!smoke)MessageBox.Show(ex.Message);else File.WriteAllText("smoke.error",ex.ToString());Close();}
    }
    async void Listen(){
        try{
            while(!closing){
                var line=await Task.Run(()=>Console.ReadLine());
                if(closing)return;
                if(line==null){Close();return;}
                var json=System.Text.Encoding.UTF8.GetString(Convert.FromBase64String(line));
                if(json=="{\"activate\":true}"){
                    if(WindowState==FormWindowState.Minimized)WindowState=FormWindowState.Normal;
                    Show();Activate();BringToFront();continue;
                }
                web.CoreWebView2.PostWebMessageAsJson(json);
#if TEST_BUILD
                PreviewFrame();
#endif
            }
        }catch(Exception ex){if(smoke)File.WriteAllText("smoke.error",ex.ToString());if(!closing)Close();}
    }
}
