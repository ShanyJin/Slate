using System;
using System.IO;
using System.Threading.Tasks;
using Microsoft.Web.WebView2.Core;

partial class Slate {
    int previewCount;
    bool previewBusy;
    async void PreviewFrame(){
        if(previewBusy)return;
        previewBusy=true;
        try{await Preview();}
        catch(Exception ex){File.WriteAllText("smoke.error",ex.ToString());Close();}
        finally{previewBusy=false;}
    }
    async Task<bool> Preview(){
        if(smoke&&Environment.GetEnvironmentVariable("SLATE_TEST_VIEW")=="2"){
            await Task.Delay(350);
            File.AppendAllText("smoke.log","reconnected "+await web.CoreWebView2.ExecuteScriptAsync("hist.length")+Environment.NewLine);
            Close();return true;
        }
        if(smoke&&++previewCount==(Environment.GetEnvironmentVariable("SLATE_LONG_PREVIEW")=="1"?40:3)){
            await Task.Delay(400);
            await web.CoreWebView2.ExecuteScriptAsync("window.initialFrames=hist.length;send('mode',{n:d.mode===1?2:1})");
            await Task.Delay(7300);
            using(var fs=File.Create("mode-dark.png"))await web.CoreWebView2.CapturePreviewAsync(CoreWebView2CapturePreviewImageFormat.Png,fs);
            var waiting=await web.CoreWebView2.ExecuteScriptAsync(@"(()=>{
                const box=$('confirmBox'),live=hist.length>=initialFrames+2;
                const opened=box.open&&question.kind==='mode';
                document.documentElement.classList.add('light');
                return [opened,live,document.activeElement===$('reject')];
            })()");
            await Task.Delay(200);
            using(var fs=File.Create("mode-light.png"))await web.CoreWebView2.CapturePreviewAsync(CoreWebView2CapturePreviewImageFormat.Png,fs);
            await web.CoreWebView2.ExecuteScriptAsync("setTheme();const savedData=d;d={...d,known:true,ac:true,plans:[true,true,true],mode:(question.target+1)%3};syncQuestion();$('accept').click();d=savedData");
            await Task.Delay(500);
            var accepted=await web.CoreWebView2.ExecuteScriptAsync("!$('confirmBox').open&&$('toast').innerText==='测试已确认'");
            await web.CoreWebView2.ExecuteScriptAsync("send('mode',{n:0})");
            await Task.Delay(450);
            await web.CoreWebView2.ExecuteScriptAsync("$('confirmBox').dispatchEvent(new Event('cancel'))");
            await Task.Delay(500);
            var cancelled=await web.CoreWebView2.ExecuteScriptAsync("!$('confirmBox').open&&$('toast').innerText==='测试已取消'");
            File.AppendAllText("smoke.log","dialog "+waiting+" "+accepted+" "+cancelled+Environment.NewLine);
            await web.CoreWebView2.ExecuteScriptAsync("$('toast').style.display='none'");
            await web.CoreWebView2.ExecuteScriptAsync("show('display');send('testRestart',{n:2,ac:false})");
            await Task.Delay(550);
            using(var fs=File.Create("restart.png"))await web.CoreWebView2.CapturePreviewAsync(CoreWebView2CapturePreviewImageFormat.Png,fs);
            var later=await web.CoreWebView2.ExecuteScriptAsync("(()=>{const ok=$('confirmBox').open&&$('reject').innerText==='稍后重启'&&$('questionCopy').innerText.includes('不能确认');$('reject').click();return ok})()");
            await Task.Delay(300);
            await web.CoreWebView2.ExecuteScriptAsync("send('testRestart',{n:1,ac:true})");
            await Task.Delay(500);
            await web.CoreWebView2.ExecuteScriptAsync("$('accept').click()");
            await Task.Delay(400);
            var now=await web.CoreWebView2.ExecuteScriptAsync("$('toast').innerText==='Restart simulated'");
            File.AppendAllText("smoke.log","restart "+later+" "+now+Environment.NewLine);
            await web.CoreWebView2.ExecuteScriptAsync("$('toast').style.display='none'");
            foreach(string page in new[]{"home","fan","power","monitor","battery","display","settings"}){
                await web.CoreWebView2.ExecuteScriptAsync("show('"+page+"')");
                await Task.Delay(260);
                string result=await web.CoreWebView2.ExecuteScriptAsync("[document.querySelector('h1').innerText,document.querySelector('main').scrollWidth-document.querySelector('main').clientWidth,window.errors]");
                File.AppendAllText("smoke.log",result+Environment.NewLine);
                using(var fs=File.Create(page+".png"))await web.CoreWebView2.CapturePreviewAsync(CoreWebView2CapturePreviewImageFormat.Png,fs);
                if(page=="power"){
                    var status=await web.CoreWebView2.ExecuteScriptAsync(@"(()=>{
                        $('advance').scrollIntoView();
                        const old=cfg.profiles;
                        cfg.profiles=[{name:'CPU',vals:[25,50]}];
                        $('profiles').innerHTML=profileOptions();$('profiles').value='0';loadProfile();
                        const ok=num('p1')===25&&num('p2')===50&&num('p1Range')===25;
                        const real=d;
                        d={...real,mode:0,pl1:25,pl2:50,undo:true,ceiling1:45,ceiling2:95};
                        updatePower();
                        d={...d,mode:1,ceiling1:30,ceiling2:60};
                        updatePower();
                        const retained=$('profiles').value==='0'&&$('profileName').value==='CPU'&&num('p1')===25&&num('p2')===50;
                        cfg.profiles=old;$('profiles').innerHTML=profileOptions();loadProfile();
                        d={...real,mode:1,admin:true,ac:true,known:true,msr:true,enabled:true,lock:false,pl1:20,pl2:30,ceiling1:45,ceiling2:95,undo:true};
                        updatePower();
                        const applied=!$('undo').disabled&&$('applyCpu').disabled&&num('p1')===20;
                        $('p1').value=25; updatePower();
                        const draft=num('p1')===25&&!$('applyCpu').disabled;
                        d={...d,mode:2,pl1:35,pl2:60,ceiling1:35,ceiling2:60,undo:false};
                        updatePower();
                        const fresh=num('p1')===35&&num('p2Range')===60&&$('undo').disabled;
                        d={...d,pl1:20,pl2:30,ceiling1:20,ceiling2:30};
                        updatePower();
                        const legacy=num('p1')===20&&$('cpuHint').innerText.includes('重启');
                        d=real;updatePower();
                        return [ok&&retained,applied&&draft,fresh,legacy&&!$('watts')&&!$('status')];
                    })()");
                    File.AppendAllText("smoke.log","power "+status+Environment.NewLine);
                    await Task.Delay(250);
                    using(var fs=File.Create("advanced.png"))await web.CoreWebView2.CapturePreviewAsync(CoreWebView2CapturePreviewImageFormat.Png,fs);
                }
                if(page=="fan"){
                    string profiles=await web.CoreWebView2.ExecuteScriptAsync(@"(()=>{
                        const old=structuredClone(cfg),snapshot=fanSnapshot(),ask=window.confirm;
                        try{
                            cfg.fanProfiles=[];cfg.profiles=[];
                            useLinked(false);switchLane(1);switchKind('manual');lanes[1].cap=73;
                            $('fanName').value='独立';saveFan();
                            useLinked(true);changeWeight(63);$('fanName').value='联动';saveFan();
                            changeWeight(77);saveFan();
                            const two=cfg.fanProfiles.length===2&&cfg.fanProfiles[0].weight===77;
                            $('fanProfiles').value='1';loadFan();
                            const one=!linked&&lanes[1].cap===73;
                            window.confirm=()=>false;deleteProfile(true);
                            const cancel=cfg.fanProfiles.length===2;
                            window.confirm=()=>true;deleteProfile(true);
                            const del=cfg.fanProfiles.length===1&&$('deleteFan').disabled;
                            $('fanProfiles').value='0';loadFan();
                            const mix=linked&&weight===77;deleteProfile(true);
                            show('power');$('profileName').value='测试';$('p1').value=20;$('p2').value=30;saveProfile();
                            const saved=!$('deleteCpu').disabled;deleteProfile(false);
                            const cpu=saved&&!cfg.profiles.length&&$('deleteCpu').disabled&&num('p1')===20;
                            return [two,one,cancel,del,mix,cpu,!JSON.parse(localStorage.getItem('settings')).fanProfiles.length];
                        }finally{
                            window.confirm=ask;cfg=old;persist();lanes=snapshot.editor;linked=snapshot.linked;
                            weight=snapshot.weight;shared=snapshot.shared;lane=0;selectedFanName=cfg.lastFan;show('fan');
                        }
                    })()");
                    File.AppendAllText("smoke.log","profiles "+profiles+Environment.NewLine);
                    string check=await web.CoreWebView2.ExecuteScriptAsync(@"(()=>{
                        const original=structuredClone(lanes);useLinked(false);
                        const n=lanes[0].curve.length;
                        addNode(55,48);moveNode(56,50);
                        const moved=lanes[0].curve[selected].join(',')==='56,50';
                        removeNode();
                        const removed=lanes[0].curve.length===n;
                        switchLane(1);switchKind('manual');
                        $('slider').value=72;$('slider').dispatchEvent(new Event('input'));
                        const manual=encodeLane(lanes[1])[0]===72&&encodeLane(lanes[0]).length>1;
                        switchLane(0);switchKind('auto');
                        const single=encodeLane(lanes[0]).length===0&&encodeLane(lanes[1])[0]===72;
                        const off=$('take').getAttribute('aria-checked')==='false';
                        lanes=original;useLinked(true);changeWeight(65);
                        const together=targets()[0].join(',')===targets()[1].join(',')&&weight===65;
                        changeWeight(70);
                        return [moved,removed,manual,single,off,together];
                    })()");
                    File.AppendAllText("smoke.log","editor "+check+Environment.NewLine);
                    await Task.Delay(250);
                    using(var fs=File.Create("linked.png"))await web.CoreWebView2.CapturePreviewAsync(CoreWebView2CapturePreviewImageFormat.Png,fs);
                }
                if(page=="display"){
                    var route=await web.CoreWebView2.ExecuteScriptAsync(@"(()=>{
                        const old=d;
                        d={...d,display:2,boot:2,verifiedDisplay:2,primaryAdapter:'test-gpu'};
                        update();
                        const ok=article.innerText.includes(L('均已匹配','settings verified'))&&article.innerText.includes('test-gpu');
                        d=old;update();return ok;
                    })()");
                    if(route!="true")throw new Exception("Display feedback missing");
                }
                if(page=="battery"){
                    var batteryCheck=await web.CoreWebView2.ExecuteScriptAsync(@"(()=>{
                        const saved=d;
                        d={...saved,ac:true,battery:100,charging:true};update();
                        const quiet=!$('high')&&!$('warning').innerText.includes('接电提醒');
                        d={...saved,ac:false,battery:1};update();
                        const low=$('warning').innerText.includes('电量较低');
                        d=saved;update();return [quiet,low];
                    })()");
                    File.AppendAllText("smoke.log","battery "+batteryCheck+Environment.NewLine);
                }
                if(page=="settings"){
                    var bootCheck=await web.CoreWebView2.ExecuteScriptAsync(@"(()=>{
                        const old=structuredClone(cfg);
                        cfg.bootFans=true;cfg.bootProfile='';show('settings');
                        const on=$('autoFans').checked&&!$('bootProfile').disabled;
                        $('autoFans').click();const off=$('bootProfile').disabled&&!cfg.bootFans;
                        $('autoFans').click();const again=cfg.bootFans;
                        cfg=old;persist();show('settings');return [on,off,again];
                    })()");
                    File.AppendAllText("smoke.log","boot "+bootCheck+Environment.NewLine);
                    var match=await web.CoreWebView2.ExecuteScriptAsync("$('compatibility').textContent.includes('战神 S8')&&$('compatibility').textContent.includes('911X')&&$('compatibility').textContent.includes('DQ121')");
                    File.AppendAllText("smoke.log","compatibility "+match+Environment.NewLine);
                    string startup=await web.CoreWebView2.ExecuteScriptAsync(@"(()=>{
                        syncStartup(2);const tray=$('startupMode').value==='2'&&!$('startupMode').disabled;
                        syncStartup(1);const panel=$('startupMode').value==='1';
                        syncStartup(0);return [tray,panel,$('startupMode').value==='0'];
                    })()");
                    File.AppendAllText("smoke.log","startup "+startup+Environment.NewLine);
                    await web.CoreWebView2.ExecuteScriptAsync("cfg.theme='light';setTheme();show('settings')");
                    await Task.Delay(250);
                    using(var fs=File.Create("light.png"))await web.CoreWebView2.CapturePreviewAsync(CoreWebView2CapturePreviewImageFormat.Png,fs);
                    await web.CoreWebView2.ExecuteScriptAsync("show('fan')");
                    await Task.Delay(250);
                    using(var fs=File.Create("light-fan.png"))await web.CoreWebView2.CapturePreviewAsync(CoreWebView2CapturePreviewImageFormat.Png,fs);
                }
            }
            await web.CoreWebView2.ExecuteScriptAsync(@"cfg.theme='dark';show('settings');$('language').value='en';$('language').dispatchEvent(new Event('change'));window.langPass=true");
            await Task.Delay(500);
            foreach(string page in new[]{"home","fan","power","monitor","battery","display","settings"}){
                await web.CoreWebView2.ExecuteScriptAsync("show('"+page+"')");
                await Task.Delay(380);
                string result=await web.CoreWebView2.ExecuteScriptAsync(@"(()=>{
                    const main=document.querySelector('main');
                    const untranslated=(main.innerText.replace('语言','').replace('简体中文','').match(/[一-龥]+/g)||[]);
                    const overflow=main.scrollWidth-main.clientWidth;
                    langPass=langPass&&!overflow&&!untranslated.length&&!window.errors.length&&document.documentElement.lang==='en';
                    return [page,untranslated,overflow,window.errors]
                })()");
                File.AppendAllText("smoke.log","English "+result+Environment.NewLine);
                using(var fs=File.Create("en-"+page+".png"))await web.CoreWebView2.CapturePreviewAsync(CoreWebView2CapturePreviewImageFormat.Png,fs);
            }
            await web.CoreWebView2.ExecuteScriptAsync("send('mode',{n:1})");
            await Task.Delay(500);
            var lang=await web.CoreWebView2.ExecuteScriptAsync(@"(()=>{
                const dialog=$('questionCopy').innerText.includes('Fan control')&&$('confirmBox').open;
                answerQuestion(false);
                const old=cfg.profiles;
                cfg.profiles=[{name:'游戏',vals:[20,30]}];
                show('power');const kept=$('profiles').textContent.includes('游戏');
                cfg.profiles=old;changeLanguage('zh-CN');
                return [langPass,dialog,kept,document.querySelector('h1').innerText==='设置'];
            })()");
            File.AppendAllText("smoke.log","languages "+lang+Environment.NewLine);
            BeginInvoke(new Action(Close));return true;
        }

        return false;
    }
}
