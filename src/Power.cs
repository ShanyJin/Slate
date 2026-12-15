using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.IO;
using System.Threading;
using Data=System.Collections.Generic.Dictionary<string,object>;

static class Power {
    static Pawn msr;
    static ulong unit,energyUnit;
    static uint energy; static long last;
    static readonly Session session=new Session();
    static string notice;
    internal class Session {
        public ulong? Original {get; private set;}
        ulong lastWrite;
        int ownerMode;
        public bool Matches(ulong pl,int mode){
            if(Original.HasValue && (mode!=ownerMode || ((lastWrite^pl)&Mask)!=0))Original=null;
            return Original.HasValue;
        }
        public void Record(ulong before,ulong after,int mode,bool carry=false){
            if(!Matches(before,mode))Original=before;
            lastWrite=after;ownerMode=mode;
            if(!carry&&((Original.Value^after)&Mask)==0)Original=null;
        }
        public void Clear(){Original=null;}
        public int[] Capture(ulong current,int mode,ulong scale){
            if(!Matches(current,mode))return null;
            return new[]{(int)((current&32767)/scale),(int)((current>>32&32767)/scale)};
        }
        public ulong Restore(ulong current,int mode){
            Machine.Require(Matches(current,mode),Locale.T("档位或功耗限制已变化，没有可恢复的记录","Mode or limits changed. No baseline available."));
            Machine.Require((current>>63)==0&&(current&0x800000008000UL)==0x800000008000UL,Locale.T("固件锁定或未启用双功耗限制","Firmware locked or both limits not enabled"));
            return (current&~Mask)|(Original.Value&Mask);
        }
    }
    const ulong Mask=0x7FFF00007FFFUL;
    static ulong Read(ulong addr){return msr.Call("ioctl_read_msr",true,addr);}
    public static void Open(Data d) {
        try {
            msr=new Pawn(false);ulong u=Read(0x606);unit=1UL<<(int)(u&15);energyUnit=1UL<<(int)((u>>8)&31);
            Machine.Require(unit<=128&&energyUnit>1,Locale.T("RAPL 单位异常","Invalid RAPL unit"));
            Read(0x610);d["msr"]=true;
        } catch(Exception e){if(msr!=null)msr.Dispose();msr=null;d["msrError"]=e.Message;}
    }
    public static void Sample(Data d){
        if(msr==null)return;
        ulong pl=Read(0x610);
        d["pl1"]=(pl&32767)/(double)unit;d["pl2"]=((pl>>32)&32767)/(double)unit;
        d["lock"]=(pl>>63)!=0; d["enabled"]=(pl&0x800000008000UL)==0x800000008000UL;
        bool validMode=d.ContainsKey("mode")&&(int)d["mode"]>=0&&(int)d["mode"]<=2;
        if(validMode&&session.Original.HasValue&&!session.Matches(pl,(int)d["mode"]))
            notice=Locale.T("档位或 PL 限值已被外部更改，自定义功耗已停止，请核对读数。","External mode or limit change. Custom power control stopped. Check readings.");
        d["plNotice"]=notice;
        ulong ceiling=session.Original??pl;
        d["ceiling1"]=(ceiling&32767)/(double)unit;
        d["ceiling2"]=((ceiling>>32)&32767)/(double)unit;
        d["undo"]=validMode&&session.Original.HasValue;
        Machine.Try(()=>{
            uint e=(uint)Read(0x611);long t=Stopwatch.GetTimestamp();
            if(last!=0){double watts=unchecked(e-energy)/(double)energyUnit*Stopwatch.Frequency/(t-last);
                if(watts<250)d["cw"]=Math.Round(watts,2);}
            last=t;energy=e;
        });
        Machine.Try(()=>{double v=(Read(0x198)>>32&65535)/8192.0;if(v>0.25&&v<1.7)d["vid"]=Math.Round(v,3);});
        Machine.Try(()=>{var t=Read(0x1A2);int target=(int)(t>>16&255);if(target>=80&&target<=110){
            d["tj"]=target;d["tcc"]=target-(int)(t>>24&63);
            var s=Read(0x1B1);d["thermal"]=(s&1)!=0;
            if((s&0x80000000)!=0)d["pkg"]=target-(int)(s>>16&127);
        }});
    }
    public static ulong Encode(ulong pl,int p1,int p2,ulong scale){
        Machine.Require((pl>>63)==0&&(pl&0x800000008000UL)==0x800000008000UL,Locale.T("固件锁定或未启用双功耗限制","Firmware locked or both limits not enabled"));
        Machine.Require(p1>=15&&p1<=45&&p2>=p1&&p2<=115&&scale>0&&scale<=128,Locale.T("PL1 允许 15–45 W，PL2 不低于 PL1 且最高 115 W","PL1 must be 15–45 W. PL2 must be between PL1 and 115 W."));
        return (pl&~Mask)|((ulong)p1*scale)|((ulong)p2*scale<<32);
    }
    internal static ulong Limited(ulong old,int p1,int p2,ulong scale,ulong ceiling){
        ulong next=Encode(old,p1,p2,scale);
        Machine.Require((next&32767)<=(ceiling&32767)&&(next>>32&32767)<=(ceiling>>32&32767),
            Locale.T("超过档位上限 ","Above mode limits of ")+(ceiling&32767)/(double)scale+" / "+(ceiling>>32&32767)/(double)scale+" W");
        return next;
    }
    public static void Set(int p1,int p2,bool undo,int expected=-1) {
        Machine.Require(Machine.Admin&&Machine.Known&&msr!=null&&Machine.AC,Locale.T("需要管理员、交流电和可用的 IntelMSR 模块","Requires admin rights, AC and IntelMSR"));
        int mode=Machine.CurrentMode();
        Machine.Require(expected<0||mode==expected,Locale.T("档位已变化，请核对读数","Mode changed. Check readings."));
        ulong old=Read(0x610);
        session.Matches(old,mode);
        ulong next;
        if(undo)next=session.Restore(old,mode);
        else next=Limited(old,p1,p2,unit,session.Original??old);
        if(old==next){
            if(undo)session.Clear();
            else if(expected>=0)session.Record(old,next,mode,true);
            notice=null;
            return;
        }
        msr.Call("ioctl_write_msr",false,0x610,next);
        if(!undo)session.Record(old,next,mode);
        Thread.Sleep(300);
        ulong actual=Read(0x610);
        session.Matches(actual,mode);
        Machine.Require(((actual^next)&Mask)==0,Locale.T("PL1 / PL2 回读不一致，可能有固件或 DTT 介入","PL1 / PL2 verification failed. Firmware or DTT may have intervened."));
        notice=null;
    }
    public static int[] BeforeMode(int mode){
        if(!session.Original.HasValue)return null;
        var limits=session.Capture(Read(0x610),mode,unit);
        Machine.Require(limits!=null,Locale.T("PL 限值已变化，已取消切档，请核对读数","Limits changed. Mode switch canceled. Check readings."));
        Set(0,0,true,mode);
        return limits;
    }
    public static void AfterMode(int[] limits,int mode){
        if(limits==null)return;
        try{Set(limits[0],limits[1],false,mode);}
        catch(Exception e){
            notice=Locale.T("未能保留 PL ","Could not retain PL ")+limits[0]+" / "+limits[1]+" W · "+e.Message;
            throw new InvalidOperationException(notice,e);
        }
    }
    public static bool RestoreOwned(){
        if(!session.Original.HasValue)return false;
        if(!session.Matches(Read(0x610),Machine.CurrentMode()))return false;
        Set(0,0,true);
        return true;
    }
}

