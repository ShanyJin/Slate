using System;
using System.Diagnostics;
using System.Web.Script.Serialization;
using System.Threading;

class Checks {
    static void Assert(bool b) { if(!b)throw new Exception("assertion failed"); }
    static void Reject(Action a){
        try{a();}catch(InvalidOperationException){return;}
        throw new Exception("invalid operation was not blocked");
    }
    static void Main(){
        Assert(Machine.NeedsReboot(1,2)&&Machine.NeedsReboot(2,1)&&Machine.NeedsReboot(3,2));
        Assert(!Machine.NeedsReboot(1,3)&&!Machine.NeedsReboot(3,1));
        Assert(Machine.CanSelect(1,1,0,3,true)&&!Machine.CanSelect(1,1,1,3,true));
        Assert(!Machine.CanSelect(2,2,0,3,true)&&!Machine.CanSelect(1,2,0,3,true));
        Assert(Machine.CanSelect(3,3,0,1,true)&&!Machine.CanSelect(3,3,0,1,false));
        Assert(!Machine.CanSelect(1,0,0,2,true)&&!Machine.CanSelect(1,1,0,1,true));
        int reads=0,elapsed=0;
        Assert(!Machine.ReadBack(2,true,t=>elapsed+=t,()=>{reads++;return 1;}));
        Assert(reads==1&&elapsed==3000);
        Assert(!Machine.ReadBack(2,true,t=>{},()=>{throw new InvalidOperationException();}));
        reads=0;elapsed=0;
        Assert(Machine.ReadBack(3,false,t=>elapsed+=t,()=>++reads<3?1:3));
        Assert(elapsed==1500&&reads==3);
        Assert(Machine.BootVerified(2,2,2)&&!Machine.BootVerified(2,2,1)&&!Machine.BootVerified(2,1,2));
        Console.WriteLine("PASS: SKU 48 display routes, reboot paths and HDMI guards");
        var boot=LoginFans.Default();boot.Validate();
        Assert(boot.Enabled&&boot.Cpu[1]==35&&boot.Gpu[5]==45);
        var snapshot=new System.Collections.Generic.Dictionary<string,object>{{"ct",42},{"gt",37},{"pawn",true}};
        Assert(LoginFans.Ready(snapshot));
        snapshot["fan"]=false;snapshot["recoverFan"]=false;
        Assert(ControlState.CanStart(snapshot,true,false));
        Assert(!ControlState.CanStart(snapshot,false,false)&&!ControlState.CanStart(snapshot,true,true));
        snapshot["recoverFan"]=true;Assert(!ControlState.CanStart(snapshot,true,false));
        snapshot["recoverFan"]=false;snapshot["fan"]=true;Assert(!ControlState.CanStart(snapshot,true,false));
        snapshot["fan"]=false;
        var state=new ControlState{Mode=0,Fans=new LoginFans{Enabled=true,Cpu=new[]{55},Gpu=new int[0]}};
        var serializer=new JavaScriptSerializer();
        state=ControlState.Parse(serializer.Serialize(state));
        Assert(state.Mode==0&&state.Select(true,boot).Cpu[0]==55&&state.Select(false,null).Gpu.Length==0);
        Assert(!state.Select(true,new LoginFans()).Enabled);
        state.Stop();
        state=ControlState.Parse(serializer.Serialize(state));
        Assert(!state.Mode.HasValue&&!state.Select(true,boot).Enabled&&!state.Select(false,null).Enabled);
        state.UseLoginProfile=true;Assert(state.Select(true,boot)==boot);
        Reject(()=>ControlState.Parse("{\"Mode\":3}"));
        Reject(()=>ControlState.Parse("{\"Fans\":{\"Enabled\":true,\"Cpu\":[1],\"Gpu\":[]}}"));
        Console.WriteLine("PASS: persistent fan lanes, mode, manual stop and resume guards");
        snapshot["gt"]=84;Assert(!LoginFans.Ready(snapshot));
        snapshot["gt"]=40;snapshot["pkg"]=90;Assert(!LoginFans.Ready(snapshot));
        snapshot.Remove("pkg");snapshot.Remove("ct");Assert(!LoginFans.Ready(snapshot));
        boot.Weight=70;Reject(boot.Validate);boot.Gpu=boot.Cpu;boot.Validate();
        var linkedState=ControlState.Parse(serializer.Serialize(new ControlState{Fans=boot,Mode=2}));
        Assert(linkedState.Fans.Weight==70&&linkedState.Fans.Gpu[1]==35&&linkedState.Mode==2);
        boot.Weight=101;Reject(boot.Validate);
        Assert(Fan.OemIdle(0,true,0)&&Fan.OemIdle(0,false,null));
        Assert(!Fan.OemIdle(1,false,null)&&!Fan.OemIdle(0,true,null)&&!Fan.OemIdle(0,true,1)&&!Fan.OemIdle(-1,true,0));
        Console.WriteLine("PASS: default login curves, sensor guards, linked profiles, OEM ownership");
        object scheduler=Startup.Connect();
        foreach(int mode in new[]{1,2}){
            dynamic def=Startup.Definition(scheduler,mode);
            Assert(def.Triggers[1].Delay=="PT10S"&&def.Settings.StartWhenAvailable);
            Assert(def.Actions.Count==1&&def.Actions[1].Arguments==(mode==1?"--logon":"--tray"));
            Assert(def.Triggers[1].Type==9&&def.Triggers[1].UserId==def.Principal.UserId);
            Assert(def.Principal.RunLevel==1&&def.Principal.LogonType==3);
            Assert(!def.Settings.DisallowStartIfOnBatteries&&!def.Settings.StopIfGoingOnBatteries);
        }
        Reject(()=>Startup.Definition(scheduler,3));
        Assert(Startup.Read()>=0);
        Console.WriteLine("PASS: interactive logon definitions, panel/tray and read-only task query");
        var curve=new[]{30,30,50,40,60,55,70,60,80,85,85,100};
        Fan.Validate(curve);
        Assert(Fan.Interpolate(curve,30)==30&&Fan.Interpolate(curve,75)==73&&Fan.Interpolate(curve,100)==100);
        Reject(()=>Fan.Validate(new[]{30,40,55,55,85,99}));
        Reject(()=>Fan.Validate(new[]{30,40,55,30,85,100}));
        Reject(()=>Fan.Validate(new[]{30,40,30,60,85,100}));
        Reject(()=>Fan.Validate(new[]{30,40,55,60,85,101}));
        Reject(()=>Fan.Validate(new[]{29}));
        Fan.Validate(new int[0]);Fan.Validate(new[]{42});Fan.Validate(new[]{30,40,85,100});
        Assert(Fan.Target(new int[0],80)==255&&Fan.Target(new[]{42},80)==85&&Fan.Target(new[]{75},50)==75);
        Assert(Fan.Target(new[]{30},45,Fan.CheckedHot(90,50))==100);
        Assert(Fan.Target(curve,45,Fan.CheckedHot(50,84))==97);
        Assert(Fan.Target(new int[0],45,Fan.CheckedHot(95,87))==255);
        bool invalidTemp=false;
        try{Fan.CheckedHot(50,255);}catch{invalidTemp=true;}
        Assert(invalidTemp);
        Assert(Fan.Target(curve,75)==73&&Fan.Target(new[]{30,30,85,100},85)==100);
        const ulong pl=0x012380010ABC8001UL;
        ulong next=Power.Encode(pl,35,60,8);
        Assert((next&32767)==280&&(next>>32&32767)==480&&((next^pl)&~0x7fff00007fffUL)==0);
        Reject(()=>Power.Encode(pl|(1UL<<63),35,60,8));
        Reject(()=>Power.Encode(pl,46,60,8));
        Reject(()=>Power.Encode(pl,35,30,8));
        Reject(()=>Power.Encode(pl,35,116,8));
        Reject(()=>Power.Encode(0,35,60,8));
        Reject(()=>Power.Encode(pl,35,60,0));
        var session=new Power.Session();
        ulong stock=Power.Encode(pl,45,95,8),low=Power.Encode(pl,20,30,8);
        session.Record(stock,low,1);
        Assert(session.Matches(low,1));
        session.Record(low,next,1);
        ulong timing=1UL<<20;
        Assert(session.Restore(next^timing,1)==(stock^timing));
        Reject(()=>session.Restore(next|(1UL<<63),1));
        Assert(!session.Matches(stock,1));
        session.Record(stock,low,1);
        Assert(!session.Matches(low,2));
        Reject(()=>session.Restore(low,2));
        session.Record(stock,low,2);
        Assert(!session.Matches(next,2));
        Reject(()=>session.Restore(next,2));
        Console.WriteLine("PASS: 20/30 W restore, timing changes, mode and external overrides");
        // Carry the active pair across all three modes. Each mode gets its own undo baseline.
        var cross=new Power.Session();
        cross.Record(stock,low,0);
        ulong live=low;
        int from=0;
        foreach(int to in new[]{1,2,0}){
            var saved=cross.Capture(live,from,8);
            Assert(saved[0]==20&&saved[1]==30);
            ulong restored=cross.Restore(live,from);
            Assert(restored==(from==0?stock:from==1?next:low));
            cross.Clear();
            ulong baseline=to==0?stock:to==1?next:low;
            live=Power.Limited(baseline,saved[0],saved[1],8,baseline);
            cross.Record(baseline,live,to,true);
            Assert(live==low);
            from=to;
        }
        Reject(()=>Power.Limited(low,25,40,8,low));
        Reject(()=>Power.Limited(stock|(1UL<<63),20,30,8,stock));
        Assert(cross.Capture(next,0,8)==null);
        Assert(Fan.NeedsWrite(50,50,true,false)&&!Fan.NeedsWrite(255,255,true,false));
        Assert(!Fan.NeedsWrite(50,50,false,false)&&Fan.NeedsWrite(50,255,false,false));
        Console.WriteLine("PASS: mode carry, per-mode restore, lower limits and fan channel refresh");
        Assert(!Machine.ValidTemp(0)&&!Machine.ValidTemp(255)&&Machine.ValidTemp(43));
        Assert(Fan.Weighted(60,70,70)==63&&Fan.Weighted(100,60,25)==70);
        Assert(Fan.Weighted(65,35,0)==35&&Fan.Weighted(65,35,100)==65);
        Reject(()=>Fan.Weighted(70,40,101));
        Assert(Fan.Verify(100,100,35)&&Fan.Verify(60,127,58)&&!Fan.Verify(100,127,35));
        Assert(!Fan.Verify(255,127,100)&&Fan.Verify(255,255,80));
        Assert(Fan.Target(new[]{30,30,85,100},45,80)==85);
        Console.WriteLine("PASS: thermal inputs, fan bounds and interpolation, RAPL fields and limits");
        // Serve a synthetic fixture only. No hardware initialization or device writes.
        Share.Start();Thread.Sleep(150);
        Assert(Read().Trim()=="{}");
        Share.Latest=new JavaScriptSerializer().Serialize(new{sharing=true,utc=DateTime.UtcNow.ToString("o"),ct=57,fixture=true});
        Assert(Read().Contains("\"ct\":57"));
        var p=Process.Start(new ProcessStartInfo("python","tests/check_mcp.py"){UseShellExecute=false});
        p.WaitForExit();Assert(p.ExitCode==0);
        Share.Latest=null;Assert(Read().Trim()=="{}");
        Console.WriteLine("PASS: opt-in pipe, Slate.Read.exe --json, stdio MCP and revocation");
    }
    static string Read(){
        using(var p=Process.Start(new ProcessStartInfo(@".research\test\Slate.Read.exe","--json"){UseShellExecute=false,RedirectStandardOutput=true,CreateNoWindow=true})){
            string text=p.StandardOutput.ReadToEnd();p.WaitForExit();return text;
        }
    }
}
