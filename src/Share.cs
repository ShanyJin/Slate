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
using System.Windows.Forms;

static class Share {
    public static volatile string Latest=null;
    static string name=
#if TEST_BUILD
        "Test."+
#endif
        "Slate2.Telemetry."+WindowsIdentity.GetCurrent().User.Value;
    public static void Start(){
        Task.Run(()=>{
            var acl=new PipeSecurity();
            acl.SetAccessRuleProtection(true,false);
            acl.AddAccessRule(new PipeAccessRule(WindowsIdentity.GetCurrent().User,PipeAccessRights.FullControl,System.Security.AccessControl.AccessControlType.Allow));
            while(true)try{
                using(var s=new NamedPipeServerStream(name,PipeDirection.Out,1,PipeTransmissionMode.Byte,PipeOptions.Asynchronous,4096,65536,acl)){
                    s.WaitForConnection();
                    var b=System.Text.Encoding.UTF8.GetBytes(Latest??"{}");
                    s.WriteAsync(b,0,b.Length).Wait(1000);
                }
            }catch{Thread.Sleep(500);}
        });
    }
    public static int Read(){
        using(var c=new NamedPipeClientStream(".",name,PipeDirection.In,PipeOptions.Asynchronous,TokenImpersonationLevel.Identification)){
            c.Connect(1500);using(var sr=new StreamReader(c)){
                string s=sr.ReadToEnd();var bytes=System.Text.Encoding.UTF8.GetBytes(s);
                using(var stdout=Console.OpenStandardOutput())stdout.Write(bytes,0,bytes.Length);
                return s=="{}"?1:0;
            }
        }
    }
}


class SnapshotReader {
    public static int Main(string[] args){
        try{return Share.Read();}catch{return 2;}
    }
}
