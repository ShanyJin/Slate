
// Migrate v0.3 profiles without replaying hardware writes.
function migrateProfiles(old){
 return (Array.isArray(old)?old:[]).filter(p=>typeof p?.name==="string"&&Array.isArray(p.vals)&&p.vals.length>=2)
 .map(p=>({name:p.name,vals:p.vals.slice(0,2).map(Number)})).slice(0,10)
}
function profileOptions(){
 return L('<option value="">新建方案</option>',"<option value=\"\">New profile</option>")+cfg.profiles.map((p,i)=>`<option value="${i}">${esc(p.name)} · ${esc(p.vals.join(" / "))} W</option>`).join("")
}
function cpuField(id,label,min,max,value){
 return `<div class="limit"><label for="${id}">${label}</label><div class="row"><input id="${id}Range" type="range" aria-label="${label}" min="${min}" max="${max}" value="${value}" oninput="$('${id}').value=this.value;updateCpu()"><input type="number" id="${id}" min="${min}" max="${max}" value="${value}" oninput="$('${id}Range').value=this.value;updateCpu()">W</div></div>`
}
function cpuDefaults(){return [Math.min(45,Math.floor(d.pl1||45)),Math.min(115,Math.floor(d.pl2||80))]}
let cpuSnapshot
function cpuKey(){return [d.mode,d.pl1,d.pl2,!!d.undo].join("/")}
function power(){
 cpuSnapshot=cpuKey()
 const [pl1,pl2]=cpuDefaults()
 return `<div id="modes"></div><section class="cpuBox">
 ${title(L("自定义 CPU 功耗方案","CPU power profiles"),'<small id="cpuState"></small>')}
 <div class="profileFields"><label>${L("已保存的方案","Saved profiles")}<select id="profiles" onchange="loadProfile()">${profileOptions()}</select></label>
 <label>${L("方案名称","Profile name")}<input id="profileName" placeholder="${L("例如  日常办公","e.g. Office")}" maxlength="24" oninput="updateCpu()"></label>
 <div class="row">${button(L("保存方案","Save profile"),"saveProfile()",true,"")}<button id="deleteCpu" onclick="deleteProfile(false)" disabled>${L("删除","Delete")}</button></div></div>
 <div class="grid limits">${cpuField("p1",L("PL1 · 持续功耗","PL1 · Sustained"),15,45,pl1)}${cpuField("p2",L("PL2 · 短时功耗","PL2 · Short burst"),15,115,pl2)}</div>
 <div class="row cpuActions"><div><b id="cpuLive"></b><div class="thin" id="cpuHint"></div></div>
 <div class="row"><button id="undo" onclick="send('undo')">${L("恢复原值","Restore")}</button><button id="applyCpu" class="primary" onclick="send('cpu',{n:num('p1'),m:num('p2')})">${L("应用到 CPU","Apply to CPU")}</button></div></div></section>
 ${advancedPower()}`
}
function validLimits(a,b){
 return Number.isInteger(a)&&Number.isInteger(b)&&a>=15&&a<=45&&b>=a&&b<=115
}
function loadProfile(){
 const p=$("profiles").value===""?null:cfg.profiles[num("profiles")]
 $("deleteCpu").disabled=!p
 $("profileName").value=p?.name||""
 ;(p?.vals||cpuDefaults()).forEach((x,i)=>{$("p"+(i+1)).value=x;$("p"+(i+1)+"Range").value=x})
 updateCpu()
}
function saveProfile(){
 const name=$("profileName").value.trim(),vals=[num("p1"),num("p2")]
 if(!name)return toast(L("请填写方案名称","Enter a profile name"))
 if(!validLimits(...vals))return toast(L("请检查两项功耗范围","Check both power limits"))
 if(!cfg.profiles.some(p=>p.name===name)&&cfg.profiles.length>=10)return toast(L("已保存 10 个方案，请使用已有名称更新方案","10 profiles saved. Reuse a name to update a profile."))
 cfg.profiles=[{name,vals},...cfg.profiles.filter(p=>p.name!==name)]
 persist();$("profiles").innerHTML=profileOptions();$("profiles").value="0";$("deleteCpu").disabled=false;toast(L("方案已保存，硬件设置未改变","Profile saved. Hardware unchanged."))
}
function updateCpu(){
 const a=num("p1"),b=num("p2")
 const state=!d.known?L("未适配此机型","Unsupported model"):!d.admin?L("需要管理员权限","Administrator required"):!d.ac?L("请连接电源","Connect AC power"):![0,1,2].includes(d.mode)?L("等待档位读数","Waiting for mode"):!d.msr||d.pl1==null||d.pl2==null?L("寄存器不可读","Register unreadable"):d.lock?L("固件已锁定","Firmware locked"):!d.enabled?L("双功耗限制未启用","Both limits must be enabled"):""
 const invalid=!validLimits(a,b)?L("PL1 为 15–45 W，PL2 不低于 PL1 且不超过 115 W","PL1 must be 15–45 W. PL2 must be between PL1 and 115 W."):a>d.ceiling1||b>d.ceiling2?`${L("超过当前上限","Above current limits")} ${d.ceiling1} / ${d.ceiling2} W`:""
 $("cpuState").innerText=state||(d.undo?`${L("自定义中 · 原值","Custom · Original")} ${d.ceiling1} / ${d.ceiling2} W`:L("未接管功耗","System limits"))
 $("cpuLive").innerText=`${L("当前读数　PL1","Live　PL1")} ${fmt(d.pl1," W")}　/　PL2 ${fmt(d.pl2," W")}`
 const same=a===d.pl1&&b===d.pl2
 const limited=!d.undo&&(d.ceiling1<45||d.ceiling2<115)
 $("cpuHint").innerText=state||invalid||(same?(d.undo?L("已生效，切档后将尝试保留。","Active. Slate will try to keep these limits across modes."):limited?L("与读数相同。若旧版限值残留，请重启电脑后复查。","Already set. Restart Windows if old limits persist."):L("与读数相同，修改数值后可应用。","Already set. Change a value to apply.")):L("应用前不会更改功耗。","Limits change only after you apply."))
 $("undo").title=state||(d.undo?`${L("恢复至","Restore to")} ${d.ceiling1} / ${d.ceiling2} W`:L("本次没有可恢复的记录","No saved baseline this session"))
 $("applyCpu").title=state||invalid||(same?L("与当前读数相同","Matches current readings"):L("确认后写入","Write after confirmation"))
 $("cpuHint").classList.toggle("warn",!!invalid)
 $("applyCpu").disabled=!!(invalid||state)||same
 $("undo").disabled=!!state||!d.undo
}
function updatePower(){
 $("modes").innerHTML=modesView()
 if(d.pl1!=null&&d.pl2!=null&&[0,1,2].includes(d.mode)&&cpuSnapshot!==cpuKey()){
  const prior=cpuSnapshot.split("/")
  const sameLimits=+prior[1]===d.pl1&&+prior[2]===d.pl2
  const matchesDraft=num("p1")===d.pl1&&num("p2")===d.pl2
  cpuSnapshot=cpuKey()
  if(!sameLimits&&!matchesDraft&&$("profiles").value==="")loadProfile()
 }
 updateCpu()
 $("visibleCount").innerText=d.powerVisible==null?L("状态未知","Unknown"):`${L("已显示","Visible")} ${d.powerVisible} / 3 ${L("项","options")}`
}



// Only delete a saved copy. The editor and the active hardware policy stay intact.
function deleteProfile(fan){
 const picker=$(fan?"fanProfiles":"profiles"),list=fan?cfg.fanProfiles:cfg.profiles
 if(picker.value==="")return
 const i=Number(picker.value),p=list[i]
 if(!p||!confirm(`${L("删除","Delete ")}${fan?L("风扇","fan"):"CPU"}${L("方案「"," profile “")}${p.name}${L("」？","”? ")}${L("当前编辑值和硬件设置会保留。","Draft and hardware settings will stay unchanged.")}`))return
 list.splice(i,1)
 if(fan&&cfg.lastFan===p.name){
  const next=list[0]
  for(const k of ["editor","linked","weight","shared"]) {
   if(next)cfg[k]=structuredClone(next[k])
   else delete cfg[k]
  }
  cfg.lastFan=next?.name
 }
 if(fan&&cfg.bootProfile===p.name){cfg.bootFans=false;cfg.bootProfile="";syncLoginPlan()}else persist()
 picker.innerHTML=fan?fanChoices():profileOptions()
 picker.value=""
 $(fan?"fanName":"profileName").value=""
 $(fan?"deleteFan":"deleteCpu").disabled=true
 toast(L("方案已删除，当前控制状态不变","Profile deleted. Active settings unchanged."))
}
