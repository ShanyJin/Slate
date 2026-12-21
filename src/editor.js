
const temps=[40,50,60,70,80,85],names=["CPU","GPU"],palette=["#81dfc6","#97baff"]
const safety=[[30,30],[60,30],[70,60],[80,85],[85,100]]
const laneText=()=>({curve:L("曲线","Curve"),manual:L("手动","Manual"),auto:L("EC 自动","EC auto")})
const clamp=(v,a,b)=>Math.max(a,Math.min(v,b))
function convert(a){return [[30,a[0]],...temps.map((t,i)=>[t,a[i]])]}
function initialEditor(){
 return cfg.editor?structuredClone(cfg.editor):cfg.curves.map(a=>({kind:"curve",curve:convert(a),cap:60}))
}
let lanes=initialEditor(),lane=0,selected=2,drag=null

let linked=!!cfg.linked,weight=cfg.weight??70,shared=cfg.shared?structuredClone(cfg.shared):{kind:"curve",curve:structuredClone(lanes[0].curve)}
function fanSnapshot(){
 return structuredClone({editor:lanes,linked,weight,shared})
}
if(!Array.isArray(cfg.fanProfiles)){
 cfg.fanProfiles=cfg.editor?[{name:L("原有方案","Imported profile"),...fanSnapshot()}]:[]
 cfg.lastFan=cfg.fanProfiles[0]?.name
}
let selectedFanName=cfg.lastFan
function fanChoices(){
 const current=JSON.stringify(fanSnapshot())
 return L('<option value="">新建方案</option>',"<option value=\"\">New profile</option>")+cfg.fanProfiles.map(({name,...data},i)=>
  `<option value="${i}" ${name===selectedFanName&&JSON.stringify(data)===current?"selected":""}>${esc(name)} · ${data.linked?L("联动","Linked"):L("独立","Separate")}</option>`).join("")
}
function fanFields(){
 return `<div class="profileFields"><label>${L("风扇方案","Fan profiles")}<select id="fanProfiles" onchange="loadFan()">${fanChoices()}</select></label>
 <label>${L("方案名称","Profile name")}<input id="fanName" placeholder="${L("例如  安静办公","e.g. Quiet office")}" maxlength="24"></label>
 <div class="row">${button(L("保存方案","Save profile"),"saveFan()",true,"")}<button id="deleteFan" onclick="deleteProfile(true)">${L("删除","Delete")}</button></div></div>`
}
function selectFan(){
 const key=$("fanProfiles").value
 $("fanName").value=key===""?"":cfg.fanProfiles[+key].name
 $("deleteFan").disabled=key===""
}
function loadFan(){
 selectFan()
 selectedFanName=$("fanName").value
 if($("fanProfiles").value==="")return toast(L("保留当前曲线，输入新名称即可另存","Enter a new name to save a copy of this curve"))
 const p=structuredClone(cfg.fanProfiles[num("fanProfiles")])
 lanes=p.editor;linked=p.linked;weight=p.weight;shared=p.shared
 lane=0;selected=1
 renderEditor()
 toast(d.fan?L("已载入，点击应用修改后生效","Loaded. Select Apply changes to activate."):L("已载入，开启接管后生效","Loaded. Turn on fan control to activate."))
}
function draft(){return linked?shared:lanes[lane]}
function targets(){return linked?[shared.curve.flat(),shared.curve.flat()]:lanes.map(encodeLane)}
function useLinked(value){linked=value;lane=0;selected=1;renderEditor()}
function mixTemp(){return hot()&&gtemp()?Math.round((hot()*weight+gtemp()*(100-weight))/100):null}
function changeWeight(v){weight=+v;draw()}
function linkHeader(){
 $("strategy").innerHTML=button(L("独立控制","Independent"),"useLinked(false)",true,linked?"":"chosen")+button(L("加权联动","Weighted"),"useLinked(true)",true,linked?"chosen":"")
 $("weights").innerHTML=linked?`<span class="mint" id="cpuPct"></span><input id="weight" aria-label="CPU ${L("温度权重","weight")}" type="range" min="0" max="100" step="1" value="${weight}" oninput="changeWeight(this.value)"><span class="blue" id="gpuPct"></span>`:`<small>${L("两路分别设置，曲线跟随各自温度","Each fan follows its own temperature")}</small>`
}


function decodeLanes(){
 if(!d.activeLanes)return
 linked=d.cpuWeight!=null
 if(linked){
   weight=d.cpuWeight
   const values=d.activeLanes[0]
   shared.curve=values.reduce((r,v,i)=>i%2?r:[...r,[v,values[i+1]]],[])
   return
 }
 d.activeLanes.forEach((a,j)=>{
  lanes[j].kind=a.length===0?"auto":a.length===1?"manual":"curve"
  if(a.length===1)lanes[j].cap=a[0]
  if(a.length>1)lanes[j].curve=a.reduce((r,v,i)=>i%2?r:[...r,[v,a[i+1]]],[])
 })
}
function encodeLane(x){return x.kind==="auto"?[]:x.kind==="manual"?[x.cap]:x.curve.flat()}
function valueAt(a,t){
 if(t<=a[0][0])return a[0][1]
 for(let i=1;i<a.length;i++)if(t<=a[i][0]){
   let [x,y]=a[i-1],[X,Y]=a[i]
   return y+Math.ceil((Y-y)*(t-x)/(X-x))
 }
 return 100
}
function fanTop(){
 return `<section class="ownership row"><div><h2>${L("软件接管","Software control")} <small id="activeState"></small></h2><small id="runDetail"></small></div><button id="take" role="switch" aria-label="${L("软件接管","Software control")}" aria-checked="false" onclick="takeover()"><span></span></button></section>
 <div id="rescue" hidden></div><div class="grid" id="trends"></div>
 <section class="fanEdit">${fanFields()}<div class="linkBar"><div class="segments" id="strategy"></div><div class="weights" id="weights"></div></div><div class="row"><div class="segments" id="channels"></div><div class="segments" id="method"></div></div>
 <div id="bodyEditor"></div>
 <div class="row fanBottom"><small id="draftState"></small><div class="row"><span id="commit"></span></div></div></section>`
}
function chartHistory(rpm){
 const keys=rpm?["cr","gr"]:["tc","tg"],u=rpm?" RPM":"°C",end=Date.parse(hist.at(-1)?.utc)
 const max=rpm?Math.max(4000,Math.ceil(Math.max(0,...hist.flatMap(a=>keys.map(k=>a[k]||0)))/1000)*1000):100
 const span=+cfg.span*1000,recent=hist.filter(a=>end-Date.parse(a.utc)<=span)
 let lines=keys.map((k,j)=>{
    let path="",tail="",prev=0
    for(let a of recent){
      const stamp=Date.parse(a.utc)
      if(a[k]==null){prev=0;continue}
      let x=34+352*(1-(end-stamp)/span),y=94-84*a[k]/max
      path+=(stamp-prev>5000?"M":"L")+x+" "+y;prev=stamp
      tail=`<circle cx="${x}" cy="${y}" r="3.4" fill="${palette[j]}"/>`
    }
    return `<path d="${path}" fill="none" stroke="${palette[j]}" stroke-width="2" vector-effect="non-scaling-stroke"/>${tail}`
 }).join("")
 return `<section class="trend"><div class="row"><h2>${rpm?L("风扇转速","Fan speed"):L("实时温度","Temperature")}</h2><small>${L("近","Last")} ${cfg.span} ${L("秒","s")}</small></div>
 <div class="readings">${keys.map((k,j)=>`<span style="color:${palette[j]}">${names[j]}　<b>${fmt(hist.at(-1)?.[k])}</b>${u}</span>`).join("")}</div>
 <svg viewBox="0 0 395 115" preserveAspectRatio="none">${[0,.5,1].map(t=>`<text x="0" y="${98-t*84}">${max*t}</text><path d="M34 ${94-t*84}H386" stroke="#3c4045" stroke-dasharray="3 4"/>`).join("")}${lines}<text x="34" y="112">−${cfg.span} s</text><text x="203" y="112">−${cfg.span/2} s</text><text x="385" text-anchor="end" y="112">${L("现在","Now")}</text></svg></section>`
}
function switchLane(j){lane=j;selected=1;renderEditor()}
function switchKind(k){lanes[lane].kind=k;renderEditor()}
function renderEditor(){
 drag=null
 linkHeader()
 const a=draft()
 $("channels").className=linked?"":"segments"
 $("channels").innerHTML=linked?'<span id="mixPreview"></span>':names.map((n,j)=>button(n+L(" 风扇"," fan"),`switchLane(${j})`,true,j===lane?"chosen":"")).join("")
 $("method").innerHTML=linked?"":Object.entries(laneText()).map(([k,v])=>button(v,`switchKind('${k}')`,true,a.kind===k?"chosen":"")).join("")
 $("bodyEditor").innerHTML=a.kind==="auto"?`<div class="explain"><h2>${names[lane]} ${L("风扇由 EC 自动控制","fan is controlled by the EC")}</h2><p>${L("这一路不限制转速，另一条风扇仍可单独使用曲线或手动上限。","This channel is unrestricted. The other fan can still use a curve or a manual cap.")}</p></div>`:
 a.kind==="manual"?`<div class="manual"><div class="row"><h2>${names[lane]} ${L("手动上限","Manual cap")}</h2><b id="manualLabel">${a.cap}%</b></div>
 <input aria-label="${L("手动上限","Manual cap")}" type="range" id="slider" min="30" max="100" value="${a.cap}" oninput="lanes[lane].cap=Number(this.value);$('manualLabel').innerText=this.value+'%';fanStatus()">
 <div class="row"><small>30%</small><small>100%</small></div><p>${L("设置占空比上限，实际转速取决于固件。温度升高时，保护策略可能提高此上限。","Sets a duty cycle cap. Firmware determines actual RPM. Thermal protection may raise the cap.")}</p></div>`:
 `<div class="row curveLegend"><small>${L("上限 %　·","Cap % ·")}　${linked?L("同一曲线控制两路风扇","One curve for both fans"):names[lane]+L(" 温度"," temperature")}</small><span id="pointInfo"></span></div>
 <div id="curve" tabindex="0" role="group" aria-label="${L("曲线编辑器，方向键移动选中点，Delete 删除","Curve editor. Arrow keys move a point. Delete removes it.")}"></div>
 <div class="row tools"><small>${L("拖动调节，双击空白加点，右键删点","Drag to adjust, double-click to add, right-click to remove.")}</small><div class="row">${button(L("＋ 节点","＋ Point"),"addNode()",true,"")}${button(L("− 节点","− Point"),"removeNode()",true,"")}${button(L("重置","Reset"),"resetLane()",true,"link")}</div></div>`
 if(a.kind==="curve"){bindEditor();draw()}
 fanStatus()
}
function resetLane(){draft().curve=convert(lane?[35,45,60,75,95,100]:[35,40,55,70,90,100]);selected=2;draw()}
function addNode(t,y){
 const a=draft().curve
 if(a.length>=16)return toast(L("每路最多 16 个节点","Up to 16 points per fan"))
 if(t==null){
   let i=1;for(let j=2;j<a.length;j++)if(a[j][0]-a[j-1][0]>a[i][0]-a[i-1][0])i=j
   t=Math.round((a[i][0]+a[i-1][0])/2);y=valueAt(a,t)
 }
 const i=a.findIndex(p=>p[0]>t)
 if(i<1||a[i-1][0]===t)return toast(L("请在两个不同温度节点之间添加","Add a point between two temperatures"))
 a.splice(i,0,[t,clamp(y,a[i-1][1],a[i][1])]);selected=i;draw()
}
function removeNode(i=selected){
 const a=draft().curve
 if(i<=0||i>=a.length-1)return toast(L("保留起点与高温保护终点","The first and last points are required"))
 a.splice(i,1);selected=i-1;draw()
}
function moveNode(t,y){
 const a=draft().curve,i=selected
 if(i===a.length-1)return
 a[i]=[i===0?30:clamp(t,a[i-1][0]+1,a[i+1][0]-1),clamp(y,i?a[i-1][1]:30,a[i+1][1])]
 draw()
}
const px=t=>42+(t-30)*750/55,py=y=>183-(y-30)*164/70
function bindEditor(){
 const host=$("curve")
 function pos(e){
   let rect=host.getBoundingClientRect()
   return [Math.round(30+((e.clientX-rect.left)*820/rect.width-42)*55/750),Math.round(30+(183-(e.clientY-rect.top)*215/rect.height)*70/164)]
 }
 host.onpointerdown=e=>{
   if(e.button!==0||e.target.dataset.i==null)return
   e.preventDefault();host.focus({preventScroll:true});selected=+e.target.dataset.i
   drag=e.pointerId;host.setPointerCapture(drag);draw()
 }
 host.onpointermove=e=>{if(drag===e.pointerId)moveNode(...pos(e))}
 host.onlostpointercapture=host.onpointerup=host.onpointercancel=()=>{drag=null}
 host.ondblclick=e=>{if(e.target.dataset.i==null)addNode(...pos(e))}
 host.oncontextmenu=e=>{e.preventDefault();if(e.target.dataset.i!=null)removeNode(+e.target.dataset.i)}
 host.onkeydown=e=>{
    const [t,y]=draft().curve[selected]
    if(["Backspace","Delete"].includes(e.key)){e.preventDefault();return removeNode()}
    if(e.key.startsWith("Arrow")){
      e.preventDefault()
      moveNode(t+(e.key==="ArrowRight")-(e.key==="ArrowLeft"),y+(e.key==="ArrowUp")-(e.key==="ArrowDown"))
    }
 }
}
function draw(){
 const a=draft().curve,color=palette[lane]
 selected=clamp(selected,0,a.length-1)
 const [t,v]=a[selected],temp=linked?mixTemp():lane?gtemp():hot()
 if(linked){
   $("cpuPct").innerText="CPU "+weight+"%"
   $("gpuPct").innerText="GPU "+(100-weight)+"%"
   $("mixPreview").innerText=L("加权温度 ","Weighted temperature ")+fmt(temp,"°C")+L("　·　双风扇同步","　·　Both fans linked")
 }
 const line=b=>b.map(([x,y])=>[px(x),py(y)]).join(" ")
 const other=lanes[1-lane],sample=clamp(temp,30,85)
 $("pointInfo").innerText=`${t}°C　·　${v}%　　${selected+1} / ${a.length}`
 $("curve").innerHTML=`<svg viewBox="0 0 820 215" preserveAspectRatio="none">
 ${[30,50,70,90,100].map(v=>`<text x="5" y="${py(v)+4}">${v}</text><path d="M42 ${py(v)}H792" stroke="#41454d" stroke-dasharray="3 4"/>`).join("")}
 ${[30,40,50,60,70,80,85].map(t=>`<text text-anchor="middle" x="${px(t)}" y="207">${t}°</text>`).join("")}
 <polygon points="${line(safety)} 792,183" fill="#e5aa6712"/><polyline points="${line(safety)}" fill="none" stroke="#dfb270" stroke-dasharray="4 5" opacity=".6"/>
 ${!linked&&other.kind==="curve"?`<polyline points="${line(other.curve)}" fill="none" opacity=".36" stroke="${palette[1-lane]}" stroke-width="2"/>`:""}
 <polyline points="${line(a)}" fill="none" stroke="${color}" stroke-linejoin="round" stroke-width="2.6"/>
 ${temp?`<path d="M${px(sample)} 10V183" stroke="#ddd" stroke-dasharray="3 3"/><circle cx="${px(sample)}" cy="${py(Math.max(valueAt(safety,Math.max(hot(),gtemp())),valueAt(a,sample)))}" r="4" fill="white"/>`:""}
 ${a.map(([t,v],i)=>`<g transform="translate(${px(t)},${py(v)})"><circle r="${i===selected?8:5.5}" fill="${i===selected?color:"#23262b"}" stroke="${color}" stroke-width="2.5"/><circle r="13" fill="transparent" data-i="${i}"><title>${t}°C · ${v}%</title></circle></g>`).join("")}</svg>`
 fanStatus()
}
function saveFan(){
 const name=$("fanName").value.trim()
 if(!name)return toast(L("请填写风扇方案名称","Enter a fan profile name"))
 const others=cfg.fanProfiles.filter(p=>p.name!==name)
 if(others.length>=10)return toast(L("最多保存 10 个方案，请删除或更新已有方案","10 profiles saved. Delete or update one first."))
 selectedFanName=name
 const data=fanSnapshot()
 cfg.fanProfiles=[{name,...data},...others]
 Object.assign(cfg,data,{lastFan:name})
 if(cfg.bootProfile===name)syncLoginPlan();else persist();$("fanProfiles").innerHTML=fanChoices();selectFan()
 toast(L("风扇方案已保存，接管状态不变","Profile saved. Fan control unchanged."))
}
function takeover(){
 if(d.fan||d.fanPending)send("stop")
 else commitFan(false)
}
function commitFan(update){
 const [cpu,gpu]=targets()
 if(!cpu.length&&!gpu.length)return toast(L("两路均为 EC 自动，请关闭接管","Both fans are on EC auto. Turn off software control."))
 send("fan",{cpu,gpu,update,weight:linked?weight:null})
}
function fanStatus(){
 $("rescue").hidden=!d.recoverFan
 if(d.recoverFan)$("rescue").innerHTML=button(L("恢复 EC 自动","Return to EC"),"send('recoverFan')",!!d.ac,"")
 const ok=d.known&&d.admin&&d.pawn&&d.ac&&d.ct&&d.gt
 const active=d.activeLanes||[],changed=(d.cpuWeight??null)!==(linked?weight:null)||JSON.stringify(active)!==JSON.stringify(targets())
 $("take").setAttribute("aria-checked",String(!!(d.fan||d.fanPending)));$("take").disabled=!d.fan&&!d.fanPending&&!ok
 $("activeState").innerText=d.fan?(d.caps?L("接管中","Active"):L("验证中","Verifying")):d.fanPending?L("等待恢复","Pending"):L("已关闭","Off")
 $("runDetail").innerText=d.fan?(d.cpuWeight!=null?L("加权 ","Weighted ")+d.cpuWeight+"/"+(100-d.cpuWeight)+"　":"")+active.map((a,j)=>`${names[j]} ${a.length===0?L("EC 自动","EC auto"):a.length===1?L("手动","Manual"):L("曲线","Curve")} ${d.sentCaps&&a.length?d.sentCaps[j]+"%":""}`).join("　·　")+L("　|　关闭窗口后继续运行","　|　Runs in the tray"):
 d.fanPending?L("EC 暂管 · 接电且检查通过后自动恢复，关闭开关可取消","EC auto · Resumes on AC after checks pass. Switch off to cancel."):d.fanError?L("控制已中断，请检查提示","Control interrupted. Check the warning."):!ok?L("EC 自动 · 接管需管理员权限、适配固件、PawnIO、接电与有效温度","EC auto · Requires admin, supported firmware, PawnIO, AC and valid temperatures"):L("EC 自动控制　·　可先编辑，再开启接管","EC auto · Edit first, then enable control")
 $("draftState").innerText=(d.fan?(changed?L("有未应用修改","Unapplied changes"):L("当前方案生效","Active profile")):L("编辑不会接管风扇","Editing only"))+L("　·　橙线为保护下限","　·　Orange shows the thermal minimum")
 $("commit").innerHTML=d.fan?button(L("应用修改","Apply changes"),"commitFan(true)",!!(changed&&ok)):""
}
function updateFan(){
 $("trends").innerHTML=chartHistory(false)+chartHistory(true)
 if(!$("bodyEditor").children.length){selectFan();renderEditor()}
 if($("curve")&&drag===null)draw()
 else fanStatus()
}

