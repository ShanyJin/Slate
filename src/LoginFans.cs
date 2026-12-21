using System;
using System.IO;
using System.Linq;
using System.Web.Script.Serialization;
using Data=System.Collections.Generic.Dictionary<string,object>;

// Tray-only startup has no WebView. Store validated targets separately.
sealed class LoginFans {
    public bool Enabled{get;set;}
    public int[] Cpu{get;set;}
    public int[] Gpu{get;set;}
    public int? Weight{get;set;}
    static readonly string file=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"SlatePanel","login-fans.json");
    public static LoginFans Default(){
        return new LoginFans{Enabled=true,Cpu=new[]{30,35,40,35,50,40,60,55,70,70,80,90,85,100},
            Gpu=new[]{30,35,40,35,50,45,60,60,70,75,80,95,85,100}};
    }
    public static bool Ready(Data d){
        return d.ContainsKey("ct")&&d.ContainsKey("gt")&&d.ContainsKey("pawn")&&(bool)d["pawn"]&&
            Machine.ValidTemp((int)d["ct"])&&Machine.ValidTemp((int)d["gt"])&&
            (int)d["ct"]<90&&(int)d["gt"]<84&&
            (!d.ContainsKey("pkg")||Convert.ToDouble(d["pkg"])<90)&&
            (!d.ContainsKey("nvTemp")||Convert.ToDouble(d["nvTemp"])<84);
    }
    public void Validate(){
        if(!Enabled)return;
        Fan.Validate(Cpu);Fan.Validate(Gpu);
        Machine.Require(Cpu.Length+Gpu.Length>0,Locale.T("请选择可接管的风扇方案","Select an active fan profile"));
        if(Weight.HasValue){
            Fan.Weighted(0,0,Weight.Value);
            Machine.Require(Cpu.Length>=4&&Cpu.SequenceEqual(Gpu),Locale.T("联动方案无效","Invalid linked profile"));
        }
    }
    public static LoginFans Load(){
        if(!File.Exists(file))return Default();
        var plan=new JavaScriptSerializer().Deserialize<LoginFans>(File.ReadAllText(file));
        plan.Validate();return plan;
    }
    public void Save(){
        Validate();
        Write(file,this);
    }
    internal static void Write(string file,object value){
        Directory.CreateDirectory(Path.GetDirectoryName(file));
        string json=new JavaScriptSerializer().Serialize(value);
        if(File.Exists(file)&&File.ReadAllText(file)==json)return;
        string temp=file+"."+Guid.NewGuid()+".tmp";
        try{
            File.WriteAllText(temp,json);
            if(File.Exists(file))File.Replace(temp,file,null);
            else File.Move(temp,file);
        }finally{if(File.Exists(temp))File.Delete(temp);}
    }
}
