function startupProfiles(){
 return cfg.fanProfiles.filter(p=>p.linked||p.editor.some(x=>x.kind!=="auto"))
}
function syncLoginPlan(){
 const p=startupProfiles().find(p=>p.name===cfg.bootProfile)
 if(!p&&cfg.bootProfile){cfg.bootFans=false;cfg.bootProfile=""}
 const [cpu,gpu]=p?(p.linked?[p.shared.curve.flat(),p.shared.curve.flat()]:p.editor.map(encodeLane)):[null,null]
 persist()
 send("bootFans",{ac:cfg.bootFans,cpu,gpu,weight:p?.linked?p.weight:null})
}
function loginCard(){
 const options=startupProfiles().map(p=>`<option value="${esc(p.name)}" ${cfg.bootProfile===p.name?"selected":""}>${esc(p.name)}</option>`).join("")
 return `<section><div class="row"><h2>${L("登录后自动接管风扇","Fan control at sign-in")}</h2>
 <label class="shareToggle"><input id="autoFans" type="checkbox" role="switch" aria-label="${L("登录接管","Control fans at sign-in")}" ${cfg.bootFans?"checked":""} onchange="cfg.bootFans=this.checked;$('bootProfile').disabled=!this.checked;syncLoginPlan()"></label></div>
 ${row(L("启动方案","Startup profile"),`<select id="bootProfile" aria-label="${L("启动方案","Startup profile")}" ${cfg.bootFans?"":"disabled"} onchange="cfg.bootProfile=this.value;syncLoginPlan()"><option value="">${L("内置双风扇曲线","Built-in curves")}</option>${options}</select>`)}
 <p>${L("需开启上方开机启动并接入电源。原厂面板可保留，请关闭其自定义风扇。状态不明时跳过接管。更改仅影响下次登录。","Enable launch at sign-in and connect AC power. Turn off custom fans in the OEM panel. Unknown controller status blocks takeover. Changes apply next sign-in.")}</p></section>`
}
function syncStartup(value,msg){
 if($("startupMode")){
  $("startupMode").value=String(value)
  $("startupMode").disabled=value<0
  $("startupNote").innerText=value<0?msg:value===0?L("开机启动已关闭，登录接管不会运行。","Launch at sign-in is off. Automatic fan control will not run."):value===3?L("检测到旧路径或任务异常，请重新选择启动方式。","The task or path has changed. Select a startup option again."):L("登录约 10 秒后启动。仅托盘模式可双击图标打开。","Starts about 10 seconds after sign-in. Double-click the tray icon to open Slate.")
 }
 if(msg)toast(msg)
}
function setupPage(){
 send("getStartup")
 const choice=(key,values)=>`<select aria-label="${key}" onchange="cfg.${key}=this.value;persist();setTheme()">${values.map(([v,s])=>`<option value="${v}" ${v===cfg[key]?"selected":""}>${s}</option>`).join("")}</select>`
 return `<section>${title(L("外观与启动","Appearance and startup"))}
 ${row(L("语言 / Language","Language / 语言"),`<select id="language" aria-label="Language" onchange="changeLanguage(this.value)"><option value="zh-CN" ${language==="zh-CN"?"selected":""}>简体中文</option><option value="en" ${language==="en"?"selected":""}>English</option></select>`,"e774")}
 ${row(L("面板主题","Theme"),choice("theme",[["dark",L("深色","Dark")],["light",L("亮色","Light")],["system",L("跟随 Windows","Use Windows setting")]]),"e790")}
 ${row(L("开机启动","Launch at sign-in"),`<select id="startupMode" disabled aria-label="${L("开机启动","Launch at sign-in")}" onchange="this.disabled=true;send('setStartup',{n:+this.value})">
 <option value="-1" disabled>${L("暂不可用","Unavailable")}</option><option value="0">${L("关闭","Off")}</option><option value="1">${L("登录后打开面板","Open dashboard")}</option><option value="2">${L("登录后仅驻留托盘","Tray only")}</option><option value="3" disabled>${L("需要更新","Update required")}</option></select>`,"e7e8")}
 <div class="item"><small>${L("托盘图标可能在隐藏区。可在 Windows「其他系统托盘图标」中打开 Slate。","Check the hidden icons menu or enable Slate under Other system tray icons.")}</small><span></span>${button(L("恢复托盘图标","Restore tray icon"),"send('refreshTray')",true,"")}${button(L("任务栏设置","Taskbar settings"),"send('traySettings')",true,"")}</div>
 <small id="startupNote">${L("登录后可自动打开面板或仅驻留托盘。","Open the dashboard or start in the tray at sign-in.")}</small>
 ${row(L("打开面板时显示","Startup page"),choice("start",Object.entries(pages).filter(([k])=>k!=="settings").map(([k,v])=>[k,v[0]])),"e80f")}
 ${row(L("风扇历史图时间范围","Chart history"),choice("span",[["60",L("60 秒","60 s")],["30",L("30 秒","30 s")],["15",L("15 秒","15 s")]]),"e9d9")}</section>
 ${loginCard()}
 <section id="compatibility">${title(L("机型兼容性","Compatibility"),`<small class="${d.known?"mint":"warn"}">${d.known?L("本机已匹配","Device matched"):L("本机未适配","Unsupported device")}</small>`)}
 <p>${L("硬件控制仅适用于这套广达模具中已验证的机型和固件。其他机型不开放 EC、CPU 功耗、运行模式和显卡切换控制。","Hardware controls require a verified model and firmware on this Quanta chassis. Fan, CPU power, operating mode and graphics controls are unavailable on other models.")}</p>
 ${row(L("当前适配","Supported"),L("七彩虹 隐星 G15 24 · i7-13620H · BIOS DQ121","COLORFUL G15 24 · i7-13620H · BIOS DQ121"))}
 ${row(L("本机识别","This device"),esc(d.brand)+" "+esc(d.model)+" · BIOS "+esc(d.bios)+" · SKU "+fmt(d.sku)+L(" · 协议 "," · Protocol ")+esc(d.protocol))}
 <details><summary>${L("同模具参考机型 · 未适配","Related models · Unsupported")}</summary><p>${L("公开评测提到神舟战神 S8（2023 款）和雷神 911X 猎荒者（2023 款）。不同批次的主板、BIOS 和 EC 可能不同，不能据此判断可写。资料来源见 README。","Reports describe the 2023 Hasee ZhanShen S8 and Thunderobot 911X Hunter as sharing this chassis. Boards, BIOS and EC firmware can differ. See the README for sources.")}</p></details></section>
 ${sharingCard()}
 <section>${title(L("后台运行","Background activity"))}${row(L("关闭窗口","Close window"),L("保留托盘后台，继续执行已接管的策略","Keeps active policies running in the tray"))}${row(L("完全退出","Exit Slate"),L("右键托盘 → 恢复功耗、释放风扇并退出 Slate","Tray menu → Restore limits, release fans and exit"))}${row(L("手动启动","Manual launch"),L("默认不接管风扇，关闭数据共享","Starts with EC fan control and sharing off"))}<p>${L("偏好只保存在本机。更改主题和显示范围不会修改硬件设置。","Preferences stay on this PC. Appearance and chart settings do not affect hardware.")}</p></section>`
}
const preferredLight=matchMedia("(prefers-color-scheme: light)")
function setTheme(){
 const light=cfg.theme==="light"||cfg.theme==="system"&&preferredLight.matches
 document.documentElement.classList.toggle("light",light)
 send("theme",{light,preference:cfg.theme,language})
}
preferredLight.addEventListener("change",setTheme)

function sharingCard(){
 return `<section><div class="row"><div><h2>${L("数据共享","Data sharing")}</h2><small>${L("仅允许本机同一用户读取硬件快照，退出后台后自动关闭。","Read-only access for this Windows user. Exiting the backend stops sharing.")}</small></div>
 <label class="shareToggle"><span id="shareText"></span><input type="checkbox" role="switch" id="shareToggle" aria-label="${L("数据共享","Data sharing")}" onchange="send('share',{ac:this.checked})"></label></div>
 <details><summary>${L("接入 AI 或其他工具","Connect AI tools and other apps")}</summary><p>${L("在程序目录使用 PowerShell 读取 JSON。","Read JSON in PowerShell from the app folder.")}</p>
 <code>.\\Slate.Read.exe --json | ConvertFrom-Json</code>
 <p>${L("在 MCP 客户端选择标准输入输出，命令填 python，参数填脚本路径。客户端可能将读数发送给模型服务。","Use stdio in your MCP client. Set the command to python and pass the script path as an argument. Clients may send readings to external services.")}</p>
 ${button(L("复制 MCP 脚本路径","Copy MCP script path"),"send('copy')",true,"")}</details></section>`
}
function syncShare(){
 $("shareToggle").checked=!!d.sharing
 $("shareText").innerText=d.sharing?L("已开启","On"):L("已关闭","Off")
}

