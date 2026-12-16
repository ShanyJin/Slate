using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using Data=System.Collections.Generic.Dictionary<string,object>;

static partial class Machine {
    // SKU 48: 0x203 a2 is the selected route, a3 HDMI, a4 the boot route.
    static string bootStamp;
    static int requested,priorRequest;
    static bool receiptConsumed;
    public static bool LastMatched{get;private set;}
    public static bool HasRequest(int n){return Route(n)&&requested==n;}
    static readonly string receipt=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"SlatePanel","display-request.txt");
    internal static bool Route(int x){return x>=1&&x<=3;}
    internal static bool CanSelect(int current,int boot,int hdmi,int target,bool devices){
        if(!Route(current)||!Route(boot)||!Route(target)||current==target)return false;
        if((current==3||target==3)&&!devices)return false;
        return target!=3||(hdmi==0&&boot!=2&&current==1);
    }
    internal static bool NeedsReboot(int boot,int target){
        return target==2||(target==1&&boot==2);
    }
    internal static bool ReadBack(int target,bool deferred,Action<int> wait,Func<int> read){
        // Give the MUX the same quiet interval as the original SKU 48 panel.
        for(int i=0;i<(deferred?1:6);i++){
            wait(deferred?3000:500);
            try{if(read()==target)return true;}
            catch(Exception e){System.Diagnostics.Trace.WriteLine(e.Message);}
        }
        return false;
    }
    internal static bool BootVerified(int target,int current,int boot){
        return Route(target)&&target==current&&target==boot;
    }
    [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]
    struct DisplayDevice {
        public int Size;
        [MarshalAs(UnmanagedType.ByValTStr,SizeConst=32)]public string Name;
        [MarshalAs(UnmanagedType.ByValTStr,SizeConst=128)]public string Description;
        public int Flags;
        [MarshalAs(UnmanagedType.ByValTStr,SizeConst=128)]public string Id;
        [MarshalAs(UnmanagedType.ByValTStr,SizeConst=128)]public string Key;
    }
    [DllImport("user32.dll",CharSet=CharSet.Unicode)]
    static extern bool EnumDisplayDevices(string name,int index,ref DisplayDevice device,int flags);
    static string PrimaryAdapter(){
        var device=new DisplayDevice{Size=Marshal.SizeOf(typeof(DisplayDevice))};
        for(int i=0;i<32&&EnumDisplayDevices(null,i,ref device,0);i++){
            if((device.Flags&5)==5)return device.Description;
        }
        return null;
    }
    static void LoadDisplayRequest(){
        Each("LastBootUpTime FROM Win32_OperatingSystem",r=>bootStamp=""+r["LastBootUpTime"]);
        if(String.IsNullOrEmpty(bootStamp)||!File.Exists(receipt))return;
        var parts=File.ReadAllLines(receipt);
        int n;
        if(parts.Length!=2||!int.TryParse(parts[1],out n)||!Route(n))return;
        if(parts[0]==bootStamp)requested=n;
        else priorRequest=n;
    }
    static void RememberDisplay(int target){
        requested=target;priorRequest=0;
        if(!String.IsNullOrEmpty(bootStamp))Try(()=>{
            Directory.CreateDirectory(Path.GetDirectoryName(receipt));
            File.WriteAllLines(receipt,new[]{bootStamp,target.ToString()});
        });
    }
    static void ReportDisplay(Data d,int current,int boot){
        Try(()=>d["primaryAdapter"]=PrimaryAdapter());
        if(requested!=0){
            LastMatched=current==requested;
            d["requestedDisplay"]=requested;
        }
        if(priorRequest!=0&&Route(boot)&&Route(current)){
            if(!receiptConsumed){
                Try(()=>File.Delete(receipt));
                receiptConsumed=true;
            }
            if(!BootVerified(priorRequest,current,boot))d["failedDisplay"]=priorRequest;
            else d["verifiedDisplay"]=priorRequest;
        }
    }
    public static bool Display(int target){
        Require(Known&&Admin&&AC&&info.ContainsKey("dds")&&!(bool)info["dds"],Locale.T("请检查机型、管理员权限、供电及显卡接口","Check hardware, admin rights, AC and GPU support"));
        var b=Query(515);
        int current=Word(b,1),boot=Word(b,3);
        Require(CanSelect(current,boot,Word(b,2),target,Card!=null&&Framework!=null),
            Locale.T("显示状态已变化。请检查设备和外接显示器，进入仅核显前请先以混合模式启动。","Check devices and external displays. Boot into Hybrid before switching to integrated graphics."));
        bool change=target==3||current==3;
        bool deferred=NeedsReboot(boot,target);
        Fan.Stop();
        Gpu.Close();
        bool cardChanged=false,frameworkChanged=false;
        try{
            if(change){
                Device(Card,target==3);cardChanged=true;
                Device(Framework,target==3);frameworkChanged=true;
            }
            Require(AC,Locale.T("请连接电源","Connect AC power"));
            Transfer(515,target);
        }catch{
            if(cardChanged)Try(()=>Device(Card,current==3));
            if(frameworkChanged)Try(()=>Device(Framework,current==3));
            throw;
        }
        bool matched=ReadBack(target,deferred,Thread.Sleep,()=>Word(Query(515),1));
        if(!matched&&!deferred){
            // A live device switch must be verifiable. Restore the previous route on failure.
            Try(()=>Transfer(515,current));
            if(cardChanged)Try(()=>Device(Card,current==3));
            if(frameworkChanged)Try(()=>Device(Framework,current==3));
            throw new InvalidOperationException(Locale.T("未确认即时切换，已尝试恢复原状态，请检查设备管理器。","Live switch unverified. Attempted rollback. Check Device Manager."));
        }
        LastMatched=matched;
        RememberDisplay(target);
        return matched;
    }
    public static void RestartForDisplay(int target){
        Require(Known&&Admin&&Route(target)&&requested==target,Locale.T("显卡请求已变化","Graphics request changed"));
        Fan.Stop();
        Power.RestoreOwned();
        Run("shutdown.exe","/r /t 0");
    }
}
