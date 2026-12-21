using System;
using System.IO;
using System.Web.Script.Serialization;
using Data=System.Collections.Generic.Dictionary<string,object>;

// Desired state survives a worker exit. Only explicit user actions change it.
sealed class ControlState {
    static readonly string file=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"SlatePanel","control.json");
    public LoginFans Fans{get;set;}
    public int? Mode{get;set;}
    public bool UseLoginProfile{get;set;}
    public void Stop(){
        Fans=new LoginFans();
        Mode=null;
        UseLoginProfile=false;
    }
    public LoginFans Select(bool login,LoginFans startup){
        if(login&&(!startup.Enabled||UseLoginProfile||Fans==null))return startup;
        return Fans;
    }
    public static ControlState Parse(string json){
        var state=new JavaScriptSerializer().Deserialize<ControlState>(json);
        Machine.Require(state!=null&&(!state.Mode.HasValue||(state.Mode>=0&&state.Mode<=2)),Locale.T("保存的模式无效","Invalid saved mode"));
        if(state.Fans!=null)state.Fans.Validate();
        return state;
    }
    public static ControlState Load(){
        return File.Exists(file)?Parse(File.ReadAllText(file)):new ControlState();
    }
    public void Save(){LoginFans.Write(file,this);}
    public static bool CanStart(Data d,bool ac,bool paused){
        return !paused&&ac&&!(bool)d["fan"]&&!(bool)d["recoverFan"]&&LoginFans.Ready(d);
    }
}
