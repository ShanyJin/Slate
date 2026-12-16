using System;
using System.Runtime.InteropServices;
using System.Windows.Forms;

partial class Backend {
    [DllImport("user32.dll",CharSet=CharSet.Unicode)]
    static extern IntPtr FindWindow(string name,string title);
    readonly Timer trayWatch=new Timer{Interval=1500};
    IntPtr shell;
    int settle;
    void RefreshTray(){
        if(smoke||closing)return;
        tray.Visible=false;
        tray.Visible=true;
    }
    void WatchTray(){
        trayWatch.Tick+=(s,e)=>{
            if(closing)return;
            var current=FindWindow("Shell_TrayWnd",null);
            if(current!=shell){shell=current;settle=0;}
            if(shell==IntPtr.Zero){trayWatch.Interval=1500;return;}
            if(settle==0||settle==3){
                RefreshTray();
            }
            if(settle<4)settle++;
            trayWatch.Interval=settle==4?5000:1500;
        };
        trayWatch.Start();
    }
}
