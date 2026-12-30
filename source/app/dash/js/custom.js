'use strict'
const parts={picture:'Vehicle picture',map:'Map',bar:'Site and zone bar',messages:'Messages',totals:'Totals',stickBlock:'Big stick colour'}
const groups={
 Driving:['speed','gear','throttle','brake','trip','trackSpeed'],
 Engine:['rpm','engineLoad'],Load:['payloadTonnes','material'],Slope:['incline','roll','grade'],
 'Arms, bed and blade':'bedAngle gateAngle boomAngle stickAngle bucketTurn slewAngle bladeLift bladePitch bladeTurn bladeTilt armAngle bend hookSwing hookSlide hookLocked vibration'.split(' '),
 'Grade sticks':[...gradeKeys,'nearGroup','nearSticks','stickBlock'],Place:places.filter(k=>k!=='zoneColour'),'Whole parts':Object.keys(parts).filter(k=>k!=='stickBlock')
}
const allChoices=Object.values(groups).flat()
const picks={
 Everything:allChoices,'Just the map':['map'],
 Driving:[...groups.Driving,...groups.Engine,'incline','picture','bar',...groups.Place,'messages','totals'],
 Hauling:['payloadTonnes','material','bedAngle','gateAngle','speed','gear','trip','roll','picture','bar',...groups.Place,'messages','totals'],
 Digging:['boomAngle','stickAngle','bucketTurn','slewAngle','armAngle','rpm','engineLoad','incline','roll','picture','messages'],
 Grading:[...gradeKeys,'nearGroup','nearSticks','stickBlock',...groups.Slope,'bladeLift','bladePitch','bladeTurn','bladeTilt','trackSpeed','messages'],
 Nothing:[]
}
const labelFor=k=>parts[k]||fields[k][0]
const enabled=k=>window.dashDesign?.()?k==='messages'?dashDesign().messages:k==='stickBlock'?dashDesign().grade==='strip':k==='totals':!layout?.off.includes(k)&&!(k==='picture'&&storage('hidePicture'))      // hidden: for every vehicle, not only this one
const canDraw=()=>enabled('picture')&&canShowPicture()
// At first only what matters most for this vehicle, so that the screen is not full: eight readings, and what belongs to the grade sticks
const defaults=()=>{
 const order=[...new Set([...(Object.hasOwn(priority,type)?priority[type]:[]),...keys])],show=new Set([...order.slice(0,8),...gradeKeys])
 return{order,off:['map',...order.filter(k=>!show.has(k))],size:'Normal',first:null,big:false}
}
const copyLayout=x=>({...x,order:[...x.order],off:[...x.off]})
function availableTiles(panel){
 const list=layout.order.filter(k=>k!==layout.first&&enabled(k)&&values[k]!=null&&!(panel&&gradeKeys.includes(k)))
 return list.slice(0,layout.count??list.length)
}
function loadLayout(){
 layout=storage('custom:'+type)
 if(!layout){
  const old=storage('layout:'+type)
  layout=defaults()

  if(storage('map'))setKeys(['map'],true)
  layout.big=!!storage('mapBig')
  if(old){
   layout.order=[...new Set([...(old.order||[]).filter(k=>keys.includes(k)),...layout.order])]
   layout.off=[...layout.off.filter(k=>!keys.includes(k)),...(old.off||[]).filter(k=>keys.includes(k))]
   layout.count=old.count
  }
  storage('custom:'+type,layout)
 }
 if(pcLook&&pcLook.no>(storage('pcNo:'+type)||0))usePcLook()
 applyLayout()
}
// What was picked in the PC app. It counts for every vehicle, until something is changed here again: the last change wins
let pcLook=storage('pcLook'),asking=0
function usePcLook(){
 storage('pcNo:'+type,pcLook.no);if(pcLook.on.includes('picture'))storage('hidePicture',false)
 layout={...defaults(),off:allChoices.filter(k=>!pcLook.on.includes(k)),size:pcLook.size,first:pcLook.first||null,big:pcLook.on.length===1&&pcLook.on[0]==='map'}
 if(keys.includes(layout.first))layout.order=[layout.first,...layout.order.filter(k=>k!==layout.first)]
 storage('custom:'+type,layout)
}
async function hearPc(no){
 if(!no||preview||pcLook?.no===no||asking===no)return
 asking=no
 try{
  const r=await fetch('../api/live-dash/look'),x=r.ok?await r.json():null
  if(!x||!Array.isArray(x.on)||!Number.isFinite(x.no))return
  pcLook={no:x.no,on:x.on.filter(k=>allChoices.includes(k)),size:['Small','Normal','Big'].includes(x.size)?x.size:'Normal',first:allChoices.includes(x.first)&&!parts[x.first]?x.first:null}
  storage('pcLook',pcLook)
  if(layout&&pcLook.no>(storage('pcNo:'+type)||0)){usePcLook();applyLayout();render()}
 }catch{}finally{asking=0}
}
function rememberMap(){
 if(!layout)return
 setKeys(['map'],!!storage('map'))
 layout.big=!!storage('mapBig')
 storage('custom:'+type,layout)
}
for(const id of ['mapon','mapsmall'])$(id).addEventListener('click',()=>queueMicrotask(()=>{rememberMap();render()}))
function applyLayout(){
 document.body.dataset.size=layout.size
 $('stats').hidden=!enabled('totals')
 if(tab==='stats'&&!enabled('totals'))tab='home'
 news.hidden=!enabled('messages')
 if(news.hidden)news.replaceChildren()
 if(window.mapMode&&(!!storage('map')!==enabled('map')||!!storage('mapBig')!==layout.big))window.mapMode(enabled('map'),layout.big)
 window.markDock?.()
 placeKey='';signature=''
}
function save(){
 storage('custom:'+type,layout)
 tab='home'
 applyLayout()
 render()
}
function setKeys(list,on){
 const off=new Set(layout.off)
 for(const k of list)on?off.delete(k):off.add(k)
 layout.off=[...off]
 if(!enabled(layout.first)||(!enabled('bar')&&places.includes(layout.first)))layout.first=null
}
function button(text,fn){
 const b=el('button',text)
 b.onclick=fn
 return b
}
const switches=[],quick=[],sizes=[]
function makeSwitch(name,list){
 const b=button('',()=>{
  const on=!list.every(enabled)
  if(on&&list.includes('picture'))storage('hidePicture',false)
  setKeys(list,on)
  if(list.includes('map'))layout.big=on&&!keys.some(enabled)&&!enabled('picture')
  if(list.some(k=>keys.includes(k)))delete layout.count
  if(on&&list.some(k=>groups.Place.includes(k)))setKeys(['bar'],true)
  save()
 })
 b.className='switch'
 b.setAttribute('role','switch')
 b.setAttribute('aria-label',name)
 switches.push({b,list})
 return b
}
for(const [name,list] of Object.entries(picks)){
 const b=button(name,()=>{
  if(list.includes('picture'))storage('hidePicture',false)
  layout={...defaults(),size:layout.size,off:allChoices.filter(k=>!list.includes(k)),big:name==='Just the map'}
  if(!['Everything','Nothing','Just the map'].includes(name))layout.order=[...new Set([...list.filter(k=>keys.includes(k)),...layout.order])]
  save()
 })
 quick.push({b,list});$('picks').append(b)
}
for(const name of ['Small','Normal','Big']){
 const b=button(name,()=>{layout.size=name;save()})
 sizes.push(b);$('sizes').append(b)
}
// the quick way to no vehicle at all, at the top
const hide=button('',()=>{const on=!!enabled('picture');storage('hidePicture',on);if(!on)setKeys(['picture'],true);save()})
hide.className='switch';hide.setAttribute('role','switch');hide.setAttribute('aria-label','Hide vehicle image')
{const row=el('div','','head'),label=el('div','Hide vehicle image');label.append(el('small','For every vehicle. Your readings get the room.'));row.id='hideRow';row.append(label,hide);$('picks').previousElementSibling.before(row)}
const rows=[]
for(const [name,list] of Object.entries(groups)){
 const group=el('div','','group'),head=el('div','','head'),body=el('div','','items'),amount=el('span')
 body.hidden=true
 head.title=explain[name]||'';head.dataset.say=head.title
 const open=button(name,()=>{body.hidden=!body.hidden;open.setAttribute('aria-expanded',String(!body.hidden))})
 open.setAttribute('aria-expanded','false')
 open.append(amount)
 head.append(open,makeSwitch(name,list))
 group.append(head,body);$('groups').append(group)
 for(const k of list){
  const row=el('div','','item'),label=el('div',labelFor(k)),hint=el('span','not on this vehicle')
  label.append(hint);row.append(label)
  const about=el('p',explain[k]||'','about'),ask=button('?',()=>{about.hidden=!about.hidden;ask.setAttribute('aria-expanded',String(!about.hidden))})
  about.hidden=true;ask.className='ask';ask.setAttribute('aria-label','What is '+labelFor(k)+'?');ask.setAttribute('aria-expanded','false')
  row.title=row.dataset.say=explain[k]||'';row.append(ask)
  let pin
  if(!parts[k]){
   pin=button('Put first',()=>{
    layout.first=k
    setKeys([k],true)
    if(places.includes(k))setKeys(['bar'],true)
    if(keys.includes(k))layout.order=[k,...layout.order.filter(x=>x!==k)]
    save()
   })
   pin.setAttribute('aria-label','Put first · '+labelFor(k))
   row.append(pin)
  }
  row.append(makeSwitch(labelFor(k),[k]),about);body.append(row)
  rows.push({k,label,hint,pin,amount,list})
 }
}
// with a mouse: what it is about, in the bar at the bottom that is always there
let hovering=''
$('groups').addEventListener('mouseover',e=>{const w=e.target.closest('[data-say]')?.dataset.say||'';if(w!==hovering){hovering=w;tellCount()}})
$('groups').addEventListener('mouseleave',()=>{hovering='';tellCount()})
function tellCount(){const n=allChoices.filter(enabled).length;$('count').textContent=hovering&&matchMedia('(hover:hover)').matches?hovering:n?n+' switched on':'Everything off'}
let lastEditor=''
function refreshEditor(){
 if(!dialog.open)return
 const availability=JSON.stringify([layout,!!storage('hidePicture'),Object.keys(values).sort(),canShowPicture()])
 if(availability===lastEditor)return
 lastEditor=availability;hide.setAttribute('aria-checked',String(!enabled('picture')))
 for(const {b,list} of switches){
  const n=list.filter(enabled).length
  b.setAttribute('aria-checked',String(n===list.length))
  b.classList.toggle('partial',n>0&&n<list.length)
 }
 for(const {k,label,hint,pin,amount,list} of rows){
  const missing=k==='stickBlock'?false:k==='picture'?!canShowPicture():!parts[k]&&values[k]==null
  hint.hidden=!missing;hint.textContent=missing&&gradeKeys.includes(k)&&values.gradeMode?'only while the hold is on':'not on this vehicle';label.classList.toggle('quiet',missing)
  if(pin){pin.classList.toggle('on',layout.first===k);pin.textContent=layout.first===k?'First':'Put first'}
  amount.textContent=list.filter(enabled).length+' / '+list.length
 }
 const n=allChoices.filter(enabled).length
 for(const {b,list} of quick)b.classList.toggle('on',list.length===n&&list.every(enabled))
 for(const b of sizes)b.classList.toggle('on',layout.size===b.textContent)
 $('first').textContent=layout.first?labelFor(layout.first):'Open a group and tap Put first.'
 tellCount()
}
// A pinned value stays above the picture, map and groups, even on a split dashboard.
const pinned=el('article')
pinned.id='pinned'
$('place').before(pinned)
function paintFirst(){
 const k=layout.first
 pinned.hidden=!k||values[k]==null||!enabled(k)
 if(pinned.hidden)return
 const x=values[k]
 const value=typeof x==='number'?x.toFixed(k==='trip'?3:k==='rpm'?0:gradeKeys.includes(k)?2:1):x===''?noZone():String(x)
 const word=k==='gradeDiff'?Math.abs(x)<=toleranceMetres?'On grade':(x>0?'Cut ':'Fill ')+Math.abs(x).toFixed(2)+' m':null
 pinned.replaceChildren(el('small',labelFor(k)),el('div',word||value+' '+fields[k][1]))
}
// always: what has no moving drawing shows its photo, its outline or its name
function canShowPicture(){return !!window.GravelMachines}
const styles=storage('styles')||[]
function drawStyles(){
 const root=$('styles')
 function update(){storage('styles',styles);drawStyles()}
 function nameStyle(index){
  const name=prompt('Name your style',styles[index]?.name||'')?.trim()
  if(!name)return
  if(styles.some((s,i)=>i!==index&&s.name.toLowerCase()===name.toLowerCase()))return alert('That name is taken. Try another one.')
  if(index===styles.length)styles.push({name,layout:copyLayout(layout)})
  else styles[index].name=name
  update()
 }
 root.replaceChildren(button('+ Save current style',()=>nameStyle(styles.length)))
 styles.forEach(({name,layout:saved},i)=>{
  const row=el('div','','styleRow')
  row.append(button(name,()=>{layout=copyLayout(saved);save()}),button('Rename',()=>nameStyle(i)),button('Delete',()=>{
   if(confirm('Delete “'+name+'”?')){styles.splice(i,1);update()}
  }))
  row.firstChild.setAttribute('aria-label','Use '+name)
  root.append(row)
 })
}
$('setup').onclick=()=>{
 $('kind').textContent=$('name').textContent+' · Changes apply straight away'
 drawStyles();session?.settings()
 lastEditor='';dialog.showModal();$('scroll').scrollTop=0;refreshEditor()
}
$('close').onclick=()=>dialog.close()
$('reset').onclick=()=>{layout=defaults();save()}
