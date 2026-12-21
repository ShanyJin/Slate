
const $=id=>document.getElementById(id), main=document.querySelector("main"),article=document.querySelector("article")
let language=localStorage.getItem("language")==="en"?"en":"zh-CN"
function L(zh,en){return language==="en"?en:zh}
let pages,modes,displays
function labelPages(){
 document.documentElement.lang=language
 $("reject").innerText=L("取消","Cancel")
 $("accept").innerText=L("确认","Confirm")
 pages={home:[L("设备概览","Overview"),"e80f"],monitor:[L("实时监测","Monitoring"),"e9d9"],power:[L("性能调节","Performance"),"e945"],fan:[L("风扇控制","Fan control"),"e9ca"],display:[L("显卡切换","Graphics"),"e7f4"],battery:[L("电池管理","Battery"),"e850"],settings:[L("设置","Settings"),"e713"]}
 modes=[L("高性能","Performance"),L("游戏","Gaming"),L("办公","Office")], displays=[L("未知","Unknown"),L("混合输出","Hybrid"),L("独显直连","Discrete GPU"),L("仅核显","Integrated GPU")]
 }
labelPages()
function changeLanguage(value){
 language=value==="en"?"en":"zh-CN"
 localStorage.setItem("language",language)
 labelPages()
 setTheme()
 $("toast").style.display="none"
 show("settings")
}
const ico=x=>`<i>&#x${x};</i>`,esc=x=>String(x??"—").replace(/[<>&"']/g,c=>'&#'+c.charCodeAt(0)+';')
const fmt=(v,u="")=>v==null||typeof v==="number"&&!isFinite(v)?"—":esc(v)+u
const row=(a,b,i)=>`<div class="item">${i?ico(i):""}<small>${a}</small><span>${b}</span></div>`
const button=(label,click,enabled=true,cl="primary")=>`<button class="${cl}" onclick="${click}" ${enabled?"":"disabled"}>${label}</button>`
const link=(title,id)=>button(`${title}　${ico("e76c")}`,`show('${id}')`,true,"link")
const title=(a,b="")=>`<div class="barTitle"><h2>${a}</h2>${b}</div>`
const note=s=>`<div class="hint">${s}</div>`
const fields=(id,name,v,min,max)=>`<label>${name}<input id="${id}" type="number" min="${min}" max="${max}" value="${Number(v)}"></label>`
const num=id=>Number($(id).value)
function send(op,o={}){chrome.webview.postMessage({op,...o})}
let d={},page="home",hist=[],toastId,ecRead,settings=JSON.parse(localStorage.getItem("settings")||"{}")
let cfg={theme:"dark",start:"home",span:"60",cpu:90,gpu:84,low:20,bootFans:true,bootProfile:"",curves:[[35,40,55,70,90,100],[35,45,60,75,95,100]],...settings}
cfg.profiles=migrateProfiles(cfg.profiles)
if(cfg.start==="api")cfg.start="settings"
delete cfg.high;delete cfg.daily;delete cfg.peak
function persist(){localStorage.setItem("settings",JSON.stringify(cfg))}
function toast(msg){$("toast").innerText=msg;$("toast").style.display="block";clearTimeout(toastId);toastId=setTimeout(()=>$("toast").style.display="none",5000)}
function show(id){
 page=id;main.scrollTop=0;document.querySelector("h1").innerText=pages[id][0]
 document.querySelector("nav").innerHTML=Object.entries(pages).map(([k,[name,icon]])=>`<button title="${name}" class="${page===k?'active':''}" onclick="show('${k}')">${ico(icon)}${name}</button>`).join("")
 if(!d.utc)return
 article.innerHTML=({home,monitor,power,display,battery,fan,settings:setupPage})[page]()
 update()
}
const hot=()=>Math.max(d.ct||0,d.pkg||0)||null,gtemp=()=>Math.max(d.gt||0,d.nvTemp||0)||null

function modesView(){
 return `<div>${title(L("运行模式","Operating mode"),`<small>${d.ac?L("已接入电源","Plugged in"):L("正在使用电池","On battery")}</small>`)}
 <div class="grid three">${[2,1,0].map(n=>`<button class="mode ${n===d.mode?"on":""}" ${!d.ac||!d.known||!d.plans[n]||d.mode===n?"disabled":""} onclick="send('mode',{n:${n}})">${ico(["e945","e7fc","e8be"][n])}<b>${modes[n]}</b></button>`).join("")}</div></div>`
}
/*SETTINGS*/
/*CPU*/
function advancedPower(){
 return `<section id="advance">${title(L("Windows 高级电源选项","Windows power options"),'<small id="visibleCount"></small>')}
 <p>${L("显示异类策略、长线程和短线程调度三项设置。此操作只改变可见性，不修改电源计划的参数。","Show the heterogeneous policy and long- and short-running thread scheduling options. This only changes their visibility.")}</p>
 ${button(L("一键显示隐藏设置","Show hidden settings"),"send('revealPower')")}
 <div class="item"><small>${L("在「处理器电源管理」下调整。如窗口已打开，请重新打开。","Adjust these under Processor power management. Reopen the dialog if it is already open.")}</small><span></span>${button(L("打开高级电源选项","Open power options"),"send('openPower')",true,"")}</div></section>`
}

function graph(keys,max=100){
 const colors=["#81dfc6","#97baff"],w=420,h=78
 return `<svg class="plot" viewBox="0 0 ${w} ${h}" preserveAspectRatio="none">${[15,38,61].map(y=>`<path d="M0 ${y}H420" stroke="#393d42" stroke-dasharray="4 4"/>`).join("")}${keys.map((key,j)=>{
 const vals=hist.slice(-60).map((x,i)=>x[key]==null?null:[420*i/Math.max(10,Math.min(hist.length,60)-1),h-Math.min(h-3,x[key]/max*h)])
 let id=key+'fill',color=keys.length===1&&key==='tg'?colors[1]:colors[j]
 const segs=[];let line=[]
 for(let v of vals){if(v)line.push(v);else if(line.length){segs.push(line);line=[]}}if(line.length)segs.push(line)
 return `<defs><linearGradient id="${id}" x2="0" y2="1"><stop stop-color="${color}" stop-opacity=".25"/><stop offset="1" stop-color="${color}" stop-opacity=".01"/></linearGradient></defs>`+segs.map(a=>`<path fill="url(#${id})" d="M${a[0][0]} 78 L${a.join(' ')} L${a.at(-1)[0]} 78Z"/><polyline fill="none" stroke="${color}" stroke-width="2" points="${a.join(' ')}"/><circle cx="${a.at(-1)[0]}" cy="${a.at(-1)[1]}" r="3" fill="${color}"/>`).join("")
 }).join("")}</svg>`
}
function stats(items){return `<div class="stats">${items.map(([k,v])=>`<div><small>${k}</small><b>${v}</b></div>`).join("")}</div>`}
function metric(g){
 const col=g?"blue":"mint",t=g?gtemp():hot()
 return `<section class="metric"><div class="row"><h2><span class="${col}">${ico(g?'e7f4':'e950')}</span>${g?"GPU":"CPU"}</h2><small>${g?esc(d.gpu?.replace("NVIDIA GeForce ","").replace(" Laptop GPU","")||L("图形处理器","Graphics processor")):esc(d.cpu?.replace(/.*Core\(TM\) /,""))}</small></div>
 <div class="values"><strong>${fmt(t)}<span>°C</span></strong><small>${L("使用率","Usage")}　<span class="${col}">${fmt(g?d.gpuLoad:d.load,"%")}</span></small></div>${graph([g?"tg":"tc"])}
 ${stats([[L("频率","Clock"),g?fmt(d.clock," MHz"):fmt(d.ghz," GHz")],[g?L("功耗","Power"):d.cw==null?L("系统内存","System RAM"):L("封装功耗","Package power"),g?fmt(d.gw," W"):d.cw==null?fmt(d.mem," GB"):fmt(d.cw," W")],[L("风扇转速","Fan speed"),fmt(g?d.gr:d.cr," RPM")]])}</section>`
}
function home(){
 return `${modesView()}<div class="grid">${metric(false)}${metric(true)}</div>
 <div class="grid three">${[["fan","e9ca",d.caps?(d.cpuWeight!=null?L("加权联动","Weighted"):L("独立控制","Independent")):d.fan?L("验证中","Verifying"):d.fanPending?L("等待恢复","Pending"):L("未接管","EC auto"),L("风扇控制","Fan control")],["display","e7f4",displays[d.display]||L("未知","Unknown"),L("显卡模式","GPU mode")],["battery","e850",fmt(d.battery,"%")+(d.charging?L(" · 充电中"," · Charging"):""),L("电池电量","Battery level")]].map(([k,i,v,l])=>`<button class="tile" onclick="show('${k}')">${ico(i)}<div><small>${l}</small><b>${v}</b></div><span class="muted" style="margin-left:auto">${ico("e76c")}</span></button>`).join("")}</div>
 <div>${title(L("硬件信息","Hardware"),link(L("详细数据","Details"),"monitor"))}<section class="list">${row(L("设备型号","Model"),esc(d.brand+" "+d.model)+"　·　BIOS "+esc(d.bios),"e770")}${row(L("处理器","Processor"),esc(d.cpu)+`　·　${d.cores} ${L("核","cores")} ${d.threads} ${L("线程","threads")}`,"e950")}${row(L("显示适配器","Graphics"),esc(d.video.join("　/　")),"e7f4")}${row(L("内存","Memory"),esc(d.ram.join("　+　")),"e964")}${row(L("存储","Storage"),esc(d.disks.join("　/　")),"eda2")}</section></div>`
}
function liveRows(){
 const block=(name,items)=>`<section><h2>${name}</h2>${items.map(([k,key,u])=>row(k,fmt(d[key],u))).join("")}</section>`
 return `<section>${title(L("温度趋势","Temperatures"),L('<small><span class="mint">● CPU</span>　<span class="blue">● GPU</span>　最近 60 次采样 · 0–100°C</small>',"<small><span class=\"mint\">● CPU</span>　<span class=\"blue\">● GPU</span>　Last 60 samples · 0–100°C</small>"))}${graph(["tc","tg"])}</section>
 <div class="grid">${block(L("处理器","Processor"),[[ L("EC 温度","EC temperature"),"ct"," °C"],[L("封装温度","Package temperature"),"pkg"," °C"],[L("总使用率","Total usage"),"load","%"],[L("估算频率","Estimated clock"),"ghz"," GHz"],[L("电压读数 · PERF_STATUS","Voltage · PERF_STATUS"),"vid"," V"],[L("封装功耗","Package power"),"cw"," W"],["PL1","pl1"," W"],["PL2","pl2"," W"],["Tj Max","tj"," °C"],[L("TCC 触发温度","TCC threshold"),"tcc"," °C"],[L("热状态标志","Thermal flag"),"thermal"],[L("内存占用","RAM used"),"mem"," GB"],[L("可用总量","Usable RAM"),"memTotal"," GB"]])}
 ${block(L("独立显卡","Discrete GPU"),[[ L("EC 温度","EC temperature"),"gt"," °C"],[L("NVIDIA 温度","NVIDIA temperature"),"nvTemp"," °C"],[L("核心负载","Core load"),"gpuLoad","%"],[L("核心频率","Core clock"),"clock"," MHz"],[L("显存频率","Memory clock"),"memClock"," MHz"],[L("显存占用","VRAM used"),"vram"," MiB"],[L("显存总量","Total VRAM"),"vramTotal"," MiB"],[L("显存控制器负载","Memory controller"),"memLoad","%"],[L("实时功耗","Power draw"),"gw"," W"],[L("动态上限","Dynamic limit"),"limit"," W"],[L("请求上限","Requested limit"),"request"," W"],[L("性能状态","Performance state"),"state"],[L("驱动版本","Driver version"),"driver"]])}</div>
 <section>${title(L("嵌入式控制器","Embedded controller"),`<small>RW_GMWMI　·　SKU ${fmt(d.sku)}　·　${L("协议","Protocol")} ${fmt(d.protocol)}</small>`)}
 ${row(L("CPU / GPU 风扇","CPU / GPU fan"),fmt(d.cr," RPM")+"　/　"+fmt(d.gr," RPM"))}${row(L("上限回读 · 2C / 2D","Cap readback · 2C / 2D"),d.caps?d.caps.map(n=>n===255?L("EC 自动","EC auto"):n+"%").join("　/　"):"—")}${row(L("实际占空比 · 2E / 2F","Duty cycle · 2E / 2F"),d.duty?d.duty.map(n=>n>100?"—":n+"%").join("　/　"):"—")}${d.st!=null?row(L("第三路","Channel 3"),fmt(d.st," °C")+" · "+fmt(d.sr," RPM")):""}
 ${row(L("适配器代码 / HDMI 标志 / 亮度代码","Adapter / HDMI / brightness"),[d.adapter,d.hdmi,d.brightnessCode].map(v=>fmt(v)).join("　/　"))}${row(L("显示模式 / 开机模式","Display / boot mode"),`${displays[d.display]||"—"}　/　${displays[d.boot]||"—"}`)}
 <p>${L("接管时持续回读占空比，255 表示交还 EC。频率按 Windows 性能计数器估算。电压读数可能是请求电压，不能替代供电测量。未返回的值以 — 表示。","Slate reads fan duty during control. A cap of 255 returns control to the EC. Clock estimates use Windows counters. Voltage may be a request rather than a measurement. A dash indicates missing data.")}</p>
 ${button(d.admin?L("读取一次 EC 快照","Read EC snapshot"):L("EC 快照需要管理员权限","EC snapshot requires admin rights"),"send('inspect')",d.admin&&d.known&&!d.fan&&d.pawn,"")}
 ${ecRead?row(L("ECC 参考映射 · ","ECC reference · ")+ecRead.time,L("仅供与实时值比对，255 表示解除上限","Compare with live values only. 255 clears the cap."))+row(L("2C / 2D · 上限","2C / 2D · Cap"),ecRead.data.slice(0,2).join(" / "))+row(L("2E / 2F · 占空比","2E / 2F · Duty"),ecRead.data.slice(2,4).join(" / "))+row(L("58 · CPU 温度","58 · CPU temperature"),ecRead.data[4])+row(L("B0–B3 · 两路 RPM","B0–B3 · Both fans (RPM)"),ecRead.data.slice(-2).join(" / ")):""}</section>`
}
function monitor(){return `<div id="live" style="display:contents"></div><section><h2>${L("温度提醒","Temperature alerts")}</h2><p>${L("仅在面板内提醒。未开放温度墙写入，达到提醒值不代表硬件已降频。","Alerts appear in Slate only. They do not change thermal limits or indicate confirmed throttling.")}</p><div class="fields">${fields("cpu","CPU · °C",cfg.cpu,50,100)}${fields("gpu","GPU · °C",cfg.gpu,50,90)}</div>${button(L("保存提醒","Save alerts"),"save(['cpu','gpu'])")}</section>`}
function save(keys){
 if(!keys.every(k=>$(k).value&&$(k).checkValidity()))return toast(L("请检查输入范围","Check the input ranges"))
 for(let k of keys)cfg[k]=num(k)
 persist();toast(L("已保存至本机","Saved locally"))
}


function display(){
 return `<section>${title(L("显示路径","Display routing"),`<small>${L("开机模式","Boot mode")}　${displays[d.boot]||"—"}</small>`)}
 <p>${L("开机模式是本次启动使用的路径。固件设置可能要重启后才生效。仅核显会停用独显和 NVIDIA 平台设备。","Boot mode shows the route at startup. A new selection may require a restart. Integrated mode disables the discrete GPU and NVIDIA platform device.")}</p>
 ${row(L("Windows 主屏输出","Windows primary display"),esc(d.primaryAdapter))}
 ${d.verifiedDisplay?note(L("重启后固件设置与开机模式均已匹配 · ","Boot and firmware settings verified · ")+displays[d.verifiedDisplay]):""}
 ${d.failedDisplay?note(L("重启后未检测到目标模式，请核对固件和原厂设置。目标为 ","The selected or boot mode differs from your request. Check the OEM settings. Requested ")+displays[d.failedDisplay]):""}
 ${d.requestedDisplay?`<div class="item"><small>${d.requestedDisplay===d.display?L("已提交，重启后核对","Selected. Check after restart"):L("已发送，尚未确认","Sent, not yet verified")} · ${displays[d.requestedDisplay]}</small><span></span>${button(L("重启选项","Restart options"),"send('restartDisplay',{n:d.requestedDisplay})",true,"")}</div>`:""}
 ${[1,2,3].map(n=>`<div class="item">${ico(["","e8b0","e7f4","e950"][n])}<div><h2>${displays[n]}</h2><small>${["",L("由 Windows 和应用选择渲染设备","Windows and apps select the GPU"),L("由独立显卡直接驱动屏幕","The discrete GPU drives the display directly"),L("需拔掉外接显示器，从混合模式进入","Disconnect external displays and switch from Hybrid")][n]}</small></div><span></span>${d.display===n?L('<b class="mint">固件设置</b>','<b class="mint">Selected</b>'):button(L("切换","Switch"),`send('display',{n:${n}})`,d.admin&&d.known&&d.ac&&d.dds===false&&!!displays[d.boot]&&d.boot>0&&[1,2,3].includes(d.display)&&d.requestedDisplay!==n&&(n!==3||d.hdmi===0&&d.display===1&&d.boot!==2&&d.devices)&&(d.display!==3||d.devices))}</div>`).join("")}</section>
 <section>${title(L("切换条件","Requirements"))}${row(L("管理员权限","Administrator"),d.admin?L("已获得","Granted"):L("请右键以管理员身份运行","Run as administrator"))}${row(L("电源","AC power"),d.ac?L("已连接","Connected"):L("请连接适配器","Connect the AC adapter"))}${row(L("HDMI 标志","HDMI flag"),d.hdmi===1?L("固件检测到外接显示 · 禁止切至仅核显","External display detected. Integrated mode unavailable."):fmt(d.hdmi))}${row(L("原厂设备 ID","OEM device ID"),d.devices?L("匹配","Matched"):L("未匹配或设备已停用","Unavailable or disabled"))}${row(L("固件支持","Firmware"),d.known&&!d.dds?L("已匹配 G15 24 DQ121","G15 24 DQ121 matched"):L("只读","Read only"))}</section>`
}
function battery(){
 return `<section id="bat"></section><section><h2>${L("低电量提醒","Low battery alert")}</h2>
 <p>${L("仅在电池供电且电量低于或等于设定值时提醒。","Alerts appear only on battery power at or below the threshold.")}</p>
 <div class="fields">${fields("low",L("低电量 %","Low battery %"),cfg.low,5,60)}</div>${button(L("保存提醒","Save alert"),"save(['low'])")}</section>`
}
function updateBattery(){
 $("bat").innerHTML=title(L("电池状态","Battery status"),`<small>${d.charging?L("充电中","Charging"):d.discharging?L("放电中","Discharging"):d.ac?L("已接通电源","Plugged in"):L("电池供电","On battery")}</small>`)+`<div class="big">${fmt(d.battery,"%")}</div><div class="track"><div style="width:${d.battery||0}%"></div></div>`+stats([[L("健康度","Health"),d.full&&d.design?fmt((100*d.full/d.design).toFixed(1),"%"):"—"],[L("电压","Voltage"),fmt(d.batV," V")],[L("净充电功率","Net charge rate"),fmt(d.batW," W")],[L("循环计数","Cycle count"),d.cycles===0?L("0（可能未报告）","0 (may be unreported)"):fmt(d.cycles)]])+row(L("剩余容量","Remaining"),fmt(d.remaining," mWh"))+row(L("满充容量","Full charge"),fmt(d.full," mWh"))+row(L("设计容量","Design capacity"),fmt(d.design," mWh"))
}
/*EDITOR*/
function fan(){return fanTop()}
function update(){
 document.querySelector("footer").innerHTML=`<b>${esc(d.brand)} ${esc(d.model)}</b><div><small>${d.admin?L("管理员","Admin"):L("普通权限","Standard")}　·　${d.known?L("已匹配","Matched"):L("通用监测","Monitoring only")}</small></div>`
 const alerts=[]
 if(d.fanError)alerts.push(d.fanError)
 if(d.plNotice)alerts.push(d.plNotice)
 if(hot()>=cfg.cpu||gtemp()>=cfg.gpu)alerts.push(L("温度达到提醒值，请检查散热","Temperature alert. Check cooling."))
 if(d.thermal)alerts.push(L("CPU 报告热限制","CPU reports thermal throttling"))
 if(d.bootNotice)alerts.push(d.bootNotice)
 if(d.battery!=null&&d.ac===false&&d.battery<=cfg.low)alerts.push(L("电量较低","Low battery"))
 $("warning").innerText=alerts.join("　·　")
 if(page==="home")article.innerHTML=home()
 if(page==="monitor")$("live").innerHTML=liveRows()
 if(page==="power")updatePower()
 if(page==="display")article.innerHTML=display()
 if(page==="battery")updateBattery()
 if(page==="fan")updateFan()
 if(page==="settings")syncShare()
}
let question=null
function showQuestion(m){
 if(question)return
 question=m
 const mode=m.kind==="mode"
 const titles={fan:L("应用风扇设置？","Apply fan settings?"),cpu:L("应用 CPU 功耗方案？","Apply CPU limits?"),undo:L("恢复 CPU 功耗原值？","Restore CPU limits?"),display:L("切换显卡输出？","Switch graphics mode?"),recoverFan:L("恢复 EC 自动控制？","Return fan control to the EC?"),startup:L("启用开机启动？","Launch at sign-in?")}
 $("questionLabel").innerHTML=ico(mode?["e945","e7fc","e8be"][m.target]:"e946")+(mode?L("运行模式","Operating mode"):L("Slate · 操作确认","Slate · Confirm action"))
 $("questionTitle").innerText=mode?L("切换到「","Switch to ")+modes[m.target]+L("」模式？"," mode?"):titles[m.kind]||L("确认操作？","Confirm action?")
 if(m.kind==="display")$("questionTitle").innerText=L("切换到","Switch to ")+displays[m.target]+L("？","?")
 $("questionCopy").innerText=m.prompt
 $("accept").innerText=mode?L("确认切换","Switch mode"):L("确认","Confirm")
 $("reject").innerText=L("取消","Cancel")
 if(m.kind==="restartDisplay"){
  $("questionTitle").innerText=displays[m.target]+L(" · 现在重启电脑？"," · Restart Windows?")
  $("reject").innerText=L("稍后重启","Later")
  $("accept").innerText=L("立即重启","Restart now")
 }
 syncQuestion()
 $("confirmBox").showModal()
}
function syncQuestion(){
 if(!question)return
 const mode=question.kind==="mode",target=question.target
 const reason=!mode?"":!d.ac?L("请接入电源","Connect AC power"):!d.known?L("机型未适配","Unsupported model"):!d.plans?.[target]?L("未找到目标电源计划","Power plan unavailable"):d.mode===target?L("已处于该模式","Mode already selected"):""
 $("accept").disabled=!!reason
 $("questionStatus").innerText=reason||(mode?L("当前 · ","Current · ")+(modes[d.mode]||L("未知","Unknown"))+"　/　"+(d.fan?L("风扇接管中","Fan control on"):L("EC 自动","EC auto"))+"　/　"+(d.undo?`PL ${d.pl1} / ${d.pl2} W`:L("系统功耗","System limits")):"")
}
function answerQuestion(accepted){
 if(!question||accepted&&$("accept").disabled)return
 const n=question.question
 question=null
 $("confirmBox").close()
 send("answer",{n,ac:accepted})
}
$("confirmBox").addEventListener("cancel",e=>{e.preventDefault();answerQuestion(false)})
chrome.webview.addEventListener("message",({data:m})=>{
 if(m.question!=null){showQuestion(m);return}
 if(m.startup!=null){syncStartup(m.startup,m.message);return}
 if(m.ec){ecRead={data:m.ec,time:new Date().toLocaleTimeString()};update();return}
 if(m.ok||m.error)return toast(m.ok||m.error)
 let first=!d.utc;d=m.data;hist=m.history.map(x=>({...x,tc:x.tc||null,tg:x.tg||null}));if(first&&(d.fan||d.fanPending))decodeLanes()
 if(first)show(page);else update()
 if(first&&d.admin&&d.known&&((cfg.bootFans&&!cfg.offeredLoginFans)||!cfg.checkedTray071)){
  const fresh=cfg.bootFans&&!cfg.offeredLoginFans
  cfg.checkedTray071=true;cfg.offeredLoginFans=true;persist();send("offerStartup",{ac:!!fresh})
 }
 syncQuestion()
})
setInterval(()=>{if(d.utc&&Date.now()-Date.parse(d.utc)>5500)$("warning").innerText=L("数据已过期 · 等待硬件响应","Stale data · Waiting for hardware")},1200)
article.innerText=L("正在读取硬件…","Reading hardware…")
setTheme();show(Object.hasOwn(pages,cfg.start)?cfg.start:"home");send("ready")



