using System;
using System.IO;
using System.Security.Principal;
using System.Windows.Forms;

// Current-user interactive logon only. The UI can select a mode, never a command.
static class Startup {
    const string Tag="Slate.Panel.Logon.v1";
    static string User {get{return WindowsIdentity.GetCurrent().User.Value;}}
    static string Name {get{return "Slate.Panel."+User;}}
    static string Exe {get{return Application.ExecutablePath;}}
    internal static dynamic Connect(){
        dynamic service=Activator.CreateInstance(Type.GetTypeFromProgID("Schedule.Service",true));
        service.Connect();
        return service;
    }
    internal static dynamic Definition(object scheduler,int mode){
        Machine.Require(mode==1||mode==2,Locale.T("启动方式无效","Invalid launch option"));
        dynamic service=scheduler,task=service.NewTask(0);
        task.RegistrationInfo.Source=Tag;
        task.RegistrationInfo.Description=Locale.T("Slate 控制中心 · 当前用户登录时启动","Slate · Launch at user sign-in");
        task.Principal.UserId=User;
        task.Principal.LogonType=3; // interactive token
        task.Principal.RunLevel=1;
        dynamic trigger=task.Triggers.Create(9);
        trigger.UserId=User;
        trigger.Delay="PT10S";
        task.Settings.StartWhenAvailable=true;
        task.Settings.DisallowStartIfOnBatteries=false;
        task.Settings.StopIfGoingOnBatteries=false;
        task.Settings.ExecutionTimeLimit="PT0S";
        task.Settings.MultipleInstances=2;
        dynamic action=task.Actions.Create(0);
        action.Path=Exe;
        action.WorkingDirectory=Path.GetDirectoryName(Exe);
        action.Arguments=mode==2?"--tray":"--logon";
        return task;
    }
    static dynamic Find(object parent){
        dynamic folder=parent,task;
        try{task=folder.GetTask(Name);}
        catch(FileNotFoundException){return null;}
        catch(System.Runtime.InteropServices.COMException e){
            if(e.ErrorCode==unchecked((int)0x80070002))return null;
            throw;
        }
        Machine.Require(task.Definition.RegistrationInfo.Source==Tag,Locale.T("同名任务不属于 Slate，无法修改","A task with this name already exists and is not managed by Slate."));
        return task;
    }
    public static int ExistingMode(){
        dynamic service=Connect(),task=Find(service.GetFolder(@"\"));
        if(task!=null&&task.Definition.Actions.Count==1&&task.Definition.Actions[1].Arguments=="--logon")return 1;
        return 2;
    }
    public static int Read(){
        dynamic service=Connect(),task=Find(service.GetFolder(@"\"));
        if(task==null)return 0;
        dynamic def=task.Definition;
        if(!task.Enabled||def.Actions.Count!=1||def.Triggers.Count!=1||!def.Triggers[1].Enabled)return 3;
        if(def.Triggers[1].Type!=9||def.Triggers[1].Delay!="PT10S"||def.Principal.RunLevel!=1||def.Principal.LogonType!=3)return 3;
        dynamic action=def.Actions[1];
        if(!String.Equals((string)action.Path,Exe,StringComparison.OrdinalIgnoreCase))return 3;
        return action.Arguments=="--tray"?2:action.Arguments=="--logon"?1:3;
    }
    public static void Save(int mode){
        Machine.Require(Machine.Admin&&mode>=0&&mode<=2,Locale.T("需要管理员权限和有效的启动方式","Requires admin rights and a valid launch option"));
        dynamic service=Connect(),folder=service.GetFolder(@"\");
        dynamic existing=Find(folder);
        if(mode==0){
            if(existing!=null)folder.DeleteTask(Name,0);
        }else{
            Machine.Require(!Exe.Contains("%")&&Path.GetPathRoot(Exe).Length==3,Locale.T("请将程序放入固定的本地目录","Keep Slate in a fixed local directory"));
            dynamic def=Definition(service,mode);
            folder.RegisterTaskDefinition(Name,def,existing==null?2:4,User,null,3,null);
        }
        Machine.Require(Read()==mode,Locale.T("启动任务回读不一致，请在设置中重试","Startup task verification failed. Retry in Settings."));
    }
}
