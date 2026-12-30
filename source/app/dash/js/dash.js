'use strict'
const $=id=>document.getElementById(id), el=(tag,t='',cl='')=>{const e=document.createElement(tag);e.textContent=t;e.className=cl;return e}
const preview=location.pathname.endsWith('preview.html'),dialog=document.querySelector('dialog'),canvas=document.querySelector('#hero canvas'),ctx=canvas.getContext('2d')
const places=['site','zone','position','zoneRule','nearest','zoneColour'],keys=Object.keys(fields).filter(k=>!places.includes(k))
const cache=new Map()
function storage(k,v){
 if(v!==undefined)cache.set(k,v)
 try{
  if(v!==undefined)localStorage.setItem('gravel4:'+k,JSON.stringify(v))
  else if(!cache.has(k))cache.set(k,JSON.parse(localStorage.getItem('gravel4:'+k)))
 }catch{$('note').textContent='Storage unavailable · This page only'}
 return cache.get(k)
}
let entry,placeKey='',current={},values={},identity='',type='',layout,tab='home',signature='',cards=[],session
let previousPaint=-100,angle=0,target=0,raf=0,last=0,drawUntil=0,machine=false
function schedule(){
 if(!raf&&tab==='home'&&identity&&!document.hidden)raf=requestAnimationFrame(draw)
}
function draw(t){
 raf=0
 if(tab!=='home'||!identity||document.hidden)return
 if(t-previousPaint<31){schedule();return}previousPaint=t
 const w=canvas.clientWidth,h=canvas.clientHeight
 if(!w||!h)return
 const scale=Math.min(2,devicePixelRatio)
 if(canvas.width!==Math.round(w*scale)||canvas.height!==Math.round(h*scale)){canvas.width=Math.round(w*scale);canvas.height=Math.round(h*scale)}
 ctx.setTransform(scale,0,0,scale,0,0);ctx.clearRect(0,0,w,h)
 if(machine){
  try{if(moving())GravelMachines.draw(ctx,w,h,type,values);else drawStill(w,h)}catch{$('centre').textContent='Drawing unavailable'}
  if(t<drawUntil)schedule()
  return
 }
 if(!cards.length||!cards[0].max)return
 angle+=(target-angle)*(1-Math.exp(-Math.min(150,t-last)/55));last=t
 if(Math.abs(target-angle)>.001)schedule();else angle=target
 const css=getComputedStyle(document.body),r=Math.min(w,h)*.405,a=.74*Math.PI,len=1.52*Math.PI
 ctx.translate(w/2,h*.53)
 for(const [f,col] of [[1,'--line'],[angle,'--y']]){
  ctx.strokeStyle=css.getPropertyValue(col);ctx.lineWidth=r*.064
  ctx.beginPath();ctx.arc(0,0,r,a,a+len*f);ctx.stroke()
 }
 for(let side=0;side<2;side++)for(let thick=0;thick<2;thick++){
  ctx.strokeStyle=css.getPropertyValue(side?'--y':'--sub');ctx.lineWidth=thick?2.5:1;ctx.beginPath()
  for(let i=0;i<=60;i++){
  if((i/60<=angle)!==!!side||(i%5===0)!==!!thick)continue
  const q=a+len*i/60,x=Math.cos(q)*r,y=Math.sin(q)*r
  ctx.moveTo(x*.93,y*.93);ctx.lineTo(x*(i%5?.90:.84),y*(i%5?.90:.84))
  }ctx.stroke()
 }
 ctx.fillStyle=css.getPropertyValue('--sub');ctx.font='bold '+Math.max(12,r*.085)+'px Arial';ctx.textAlign='center'
 ctx.fillText('0',-r*.56,r*.8);ctx.fillText(cards[0].max,r*.56,r*.8)
}
// ---- no moving drawing for this vehicle: its photo or its outline with the name under it, or the name alone
// a modded one that only looks like ours by its name: its own photo is better than a drawing that cannot move
const moving=()=>Object.hasOwn(GravelMachines.rigs,type)&&(!still||GravelMachines.moves(type,values))
let still=null,stillNo=''
function hearStill(p){
 const no=p&&/^[0-9a-f]{8}$/.test(p.no)?p.no:''
 if(no===stillNo)return
 stillNo=no;still=null;if(!no)return
 const i=new Image;i.onload=()=>{if(stillNo===no){still=p.kind==='photo'?i:tinted(i);schedule()}};i.src='../api/live-dash/vehicle?'+no
}
function tinted(i){                                       // the outlines are white: in the light look they have to be dark
 const make=col=>{const c=el('canvas');c.width=i.naturalWidth*3;c.height=i.naturalHeight*3;const x=c.getContext('2d');x.imageSmoothingQuality='high';x.drawImage(i,0,0,c.width,c.height);x.globalCompositeOperation='source-in';x.fillStyle=col;x.fillRect(0,0,c.width,c.height);return c}
 return {night:make('#fff6db'),day:make('#2b3038')}
}
function fitName(text,w,big,small,most){                  // the biggest letters that fit, in one line or more
 for(let size=big;;size-=2){
  ctx.font='bold '+size+'px Arial';const lines=[''];let wide=false
  for(const word of text.split(/\s+/)){
   const now=lines.at(-1),next=now?now+' '+word:word
   if(!now||ctx.measureText(next).width<=w)lines[lines.length-1]=next;else lines.push(word)
   if(ctx.measureText(lines.at(-1)).width>w)wide=true
  }
  if(!wide&&lines.length<=most||size<=small)return{size,lines:lines.slice(0,most)}
 }
}
function drawStill(w,h){
 const name=current.vehicle?.name||type,css=getComputedStyle(document.body),pic=still?.night?(document.body.classList.contains('day')?still.day:still.night):still
 const pad=Math.max(10,Math.min(w,h)*.06),t=fitName(name,w-2*pad,pic?Math.min(26,h*.1):Math.min(w*.13,h*.24,84),12,pic?1:3),line=t.size*1.15
 const under=pic?line+pad*.7:0
 if(pic){
  // a photo has much sand around the vehicle: up to a quarter of it may go, so that the vehicle is bigger
  const iw=pic.naturalWidth||pic.width,ih=pic.naturalHeight||pic.height,photo=!still.night,bw=(w-2*pad)*(photo?1:.72),bh=h-2*pad-under,whole=Math.min(bw/iw,bh/ih)
  const k=photo?Math.min(Math.max(bw/iw,bh/ih),whole*1.33):whole,vw=Math.min(bw,iw*k),vh=Math.min(bh,ih*k),x=(w-vw)/2,y=pad+(bh-vh)/2
  ctx.save();ctx.beginPath();if(photo&&ctx.roundRect)ctx.roundRect(x,y,vw,vh,8);else ctx.rect(x,y,vw,vh);ctx.clip()
  ctx.drawImage(pic,x-(iw*k-vw)/2,y-(ih*k-vh)/2,iw*k,ih*k);ctx.restore()
 }
 ctx.textAlign='center';ctx.textBaseline='middle';ctx.fillStyle=css.getPropertyValue('--ink');ctx.font='bold '+t.size+'px Arial'
 const top=pic?h-pad-line/2:h/2-(t.lines.length-1)*line/2-(h>150?12:0)
 t.lines.forEach((l,i)=>ctx.fillText(l,w/2,top+i*line,w-2*pad))
 if(!pic){
  const y=top+(t.lines.length-1)*line+line*.75;ctx.fillStyle=css.getPropertyValue('--y');ctx.fillRect(w/2-32,y,64,4)
  if(h>150){ctx.fillStyle=css.getPropertyValue('--sub');ctx.font='13px Arial';ctx.fillText('No picture for this one yet',w/2,y+24,w-2*pad)}
 }
 ctx.textBaseline='alphabetic'
}
new ResizeObserver(schedule).observe(canvas)
function noZone(){return values.zoneRule?'Zone unavailable':'Outside zones'}
function readings(){
 const root=$('list');root.replaceChildren()
 const row=(...items)=>{let e=el('div','','row');for(let t of items)e.append(el('span',t));root.append(e)}
 row('Reading','Value','Source','Age')
 const age=Math.max(0,Date.now()-current.timestamp)+' ms'
 const source=k=>current.simulation?'Simulation':places.includes(k)||k==='hint'?'App':['speed','trip','grade','incline','roll'].includes(k)?'Worked out':'Game'
 const data={...values,'Vehicle type':type,'Vehicle name':current.vehicle.name,State:current.state,'Feed time':current.timestamp}
 for(const [k,v] of Object.entries(data)){
  const [label,unit]=Object.hasOwn(fields,k)?fields[k]:[k,k==='Feed time'?'ms UTC':'']
  row(label,(v===''?noZone():typeof v==='object'?JSON.stringify(v):v)+' '+unit,['State','Feed time','Vehicle type','Vehicle name'].includes(k)?'App':source(k),age)
 }
 if(gameLoad!==null)row('Payload as the game says it',gameLoad+' t','Game',age)
 for(const w of current.warnings||[])row('Warning',w.label,'App',age)
}
function renderPlace(){
 const placeSig=JSON.stringify([enabled("bar"),...places.map(k=>values[k])])
 if(placeSig!==placeKey){placeKey=placeSig;$('place').replaceChildren();$('place').hidden=true
 $('place').className=shade(values)
 if(enabled('bar'))for(let k of places)if(k!==layout.first&&enabled(k)&&values[k]!=null&&k!=='zoneColour'&&!(k==='zoneRule'&&!values[k])){
  const e=el('span');e.append(el('small',fields[k][0]),values[k]||noZone());$('place').append(e);$('place').hidden=false
 }
 }
}
function render(){
 if(window.showDesign?.()){refreshEditor();return}
 paintBlock();pinned.hidden=true;gradePanel.hidden=true;$('hero').hidden=false
 $('split').hidden=tab!=='home'
 $('board').hidden=tab!=='home';$('list').hidden=tab!=='all';$('summary').hidden=tab!=='stats'
 for(let id of ['home','all','stats'])$(id).classList.toggle('on',tab===id)
 if(!identity){$('split').classList.remove('empty');$('board').hidden=false;$('board').className='solo';$('list').replaceChildren();$('summary').replaceChildren();return}
 renderPlace();refreshEditor()
 if(tab==='all')return readings()
 if(tab==='stats')return session?.show()
 paintFirst()
 const panel=paintGrade()
 const order=availableTiles(panel)
 machine=canDraw()
 $('board').hidden=!order.length&&!machine
 $('split').classList.toggle('empty',$('board').hidden)
 $('hero').hidden=$('board').hidden

 const sig=JSON.stringify([order,machine])
 if(signature!==sig){
  signature=sig;cards=[];angle=target=0;last=0
  $('tiles').replaceChildren();$('centre').replaceChildren()
  $('board').className=order.length<=(machine?0:1)?'solo':''
  for(const k of order){
   const [label,unit,max]=fields[k],main=!machine&&!cards.length,box=main?$('centre'):el('article'),num=el('span'),v=el('div','','value')
   v.append(num);box.append(el('small',label),v)
   let meter
   if(main){const u=el('div',unit);u.id='unit';box.append(u)}
   else{
    if(unit)v.append(el('em',' '+unit))
    if(max){meter=el('meter');meter.max=max;box.append(meter)}
    $('tiles').append(box)
   }
   cards.push({k,num,max,meter,v})
  }
  
 }
 cards.forEach(({k,num,max,meter,v},i)=>{
  const x=values[k],s=typeof x==='number'?x.toFixed(k==='trip'?3:k==='rpm'?0:1):String(x)
  if(num.textContent!==s)num.textContent=s;v.classList.toggle('long',s.length>5)
  if(meter)meter.value=Math.abs(x)
  if(!i&&max)target=Math.min(1,Math.abs(x)/max)
 })
 drawUntil=performance.now()+110;schedule()
}
// ---- a message for a few seconds: got into a vehicle, came into a zone or left it. The colour is the one the host picked
const shade=v=>v.zone&&['yellow','green','blue','orange','red'].includes(v.zoneColour)?'c-'+v.zoneColour:'c-yellow'
const news=el('div','','news');news.setAttribute('role','status');$('split').before(news)
let inName='',inSince=0,saidIn,wasZone,nextZone,zoneSince=0
function tell(cls,small,big,more){
 if(!enabled('messages'))return
 const c=el('div','','note '+cls);c.append(el('small',small),el('b',big));if(more)c.append(el('em',more))
 news.append(c);while(news.children.length>2)news.firstChild.remove()
 setTimeout(()=>c.classList.add('out'),5600);setTimeout(()=>c.remove(),6000)
}
function follow(s){
 // the number comes from the Vehicles page a moment later: it is waited for, but not for ever. A guest has none
 const name=s.vehicle.name||'',no=s.vehicle.number,t=Date.now();if(name!==inName){inName=name;inSince=t;saidIn=undefined}
 if(name&&(no||no===undefined||t-inSince>4500)){const full=no||name;if(full!==saidIn&&!(saidIn&&!no)){const late=saidIn===name;saidIn=full;if(!late)tell('c-yellow','You are driving',full)}}
 if(values.zone===undefined)return
 const zone=values.zone+'\n'+(values.zoneRule||''),now=Date.now();if(zone!==nextZone){nextZone=zone;zoneSince=now}
 if(zone===wasZone||now-zoneSince<800)return      // along the edge it would come and go
 const before=wasZone;wasZone=zone
 if(values.zone)tell(shade(values),'Area entered',values.zone,values.zoneRule);else if(before&&before[0]!=='\n')tell('c-yellow','Area left',before.split('\n')[0])
}
// a modded vehicle that says 20 t and means 28: put right for the eye only. Totals, trips and limits keep the game's own number
let gameLoad=null
function fixLoad(f){
 gameLoad=null
 if(f&&Number.isFinite(f.k)&&f.k>0&&f.k!==1&&Number.isFinite(values.payloadTonnes)){gameLoad=values.payloadTonnes;values.payloadTonnes=+(gameLoad*f.k).toFixed(2)}
}
function receive(s){
 if(s.state==='idle'){inName='';saidIn=undefined;wasZone=nextZone=undefined}
 const sim=preview||s.simulation===true
 let status=({idle:'On foot',lost:'Not connected',waiting:'Waiting for game',paused:'Paused'})[s.state]||(/paused/i.test(s.reason)?'Paused':'Not available')
 const ok=['active','unsupported'].includes(s.state)&&typeof s.vehicle?.type==='string'&&s.vehicle.type&&Number.isFinite(s.timestamp)&&Math.abs(Date.now()-s.timestamp)<2500
 if(!ok)entry=undefined
 else if(s.values?.pose?.group!=null)entry=s.values.pose.group
 const next=ok?JSON.stringify([sim,s.vehicle.type,s.vehicle.name,s.vehicle.number,s.vehicle.id,s.vehicle.entry??entry]):''
 const changed=next!==identity,old=values
 if(changed){
  dialog.close();signature='';cards=[];session?.break();session=null
  ctx.clearRect(0,0,canvas.width,canvas.height);window.GravelMachines?.reset(ctx)
  $('centre').replaceChildren();$('tiles').replaceChildren();$('list').replaceChildren();$('summary').replaceChildren()
 }
 identity=next;current=s;values=Object.create(null)
 if($('go-custom'))$('go-custom').disabled=!ok
 $('setup').disabled=!ok;$('link').className=ok&&!sim?'live':''
 if(!ok||changed){placeKey='';$('place').replaceChildren();$('place').hidden=true;$('message').className=''}
 if(!ok){
  news.replaceChildren()
  $('link').textContent=(sim?'Preview · ':'')+status;$('name').textContent='Live Dash'
  $('centre').textContent=status;$('age').textContent='';$('message').textContent=s.reason||''
  tab='home';render();return
 }
 type=s.vehicle.type;hearPc(s.look);window.hearDesign?.(s.design);hearStill(s.vehicle.picture)
 if(changed){
  loadLayout()
  session=window.startTotals?.(type,sim)
 }
 for(const [k,v] of Object.entries(s.values||{})){
  if(Object.hasOwn(fields,k)&&fields[k][1]&&k!=='position'&&!Number.isFinite(v))continue
  if(typeof v==='string'||typeof v==='boolean'||Number.isFinite(v)||k==='pose'&&typeof v?.line==='string')values[k]=v
 }
 if(values.gradeMode==='free')for(const k of gradeKeys)if(k!=='gradeMode')delete values[k]
 $('name').textContent=(s.vehicle.number?s.vehicle.number+' ':'')+(s.vehicle.name||type)
 $('link').textContent=sim?'Simulated data':s.state==='unsupported'?'Live · Custom':'Live'
 follow(s)
 const warnings=[...(session?.tick(s.timestamp,values)||[]),...(Array.isArray(s.warnings)?s.warnings.map(w=>w?.label):[]),values.hint].filter(Boolean)
 fixLoad(s.vehicle.fix)
 $('message').textContent=warnings.join(' · ')
 $('message').classList.toggle('alert',!!warnings.length)
 $('age').textContent='Updated '+new Date(s.timestamp).toLocaleTimeString('en-GB')
 render()
}
for(const id of ['home','all','stats'])$(id).onclick=()=>{tab=id;render()}
function day(d){document.body.classList.toggle('day',!!d);$('theme').textContent=d?'Night':'Day';schedule()}
day(storage('day'));$('theme').onclick=()=>{const d=!document.body.classList.contains('day');storage('day',d);day(d)}
$('full').onclick=async()=>{try{if(document.fullscreenElement)await document.exitFullscreen();else await document.documentElement.requestFullscreen()}catch{$('note').textContent='Fullscreen unavailable'}}
document.onfullscreenchange=()=>{$('full').textContent=document.fullscreenElement?'Exit fullscreen':'Fullscreen';schedule()}
document.onkeydown=e=>{if(e.key==='Escape'&&document.fullscreenElement&&!dialog.open)document.exitFullscreen().catch(()=>{})}
document.onvisibilitychange=()=>{if(!document.hidden)schedule()}
setInterval(()=>{if(identity&&Date.now()-current.timestamp>=2500)receive({state:'lost'})},350)
$('setup').disabled=true
const books=new Map()
let audio,lastSound=-Infinity
function enableAudio(){
 try{audio??=new AudioContext();audio.resume()}catch{$('note').textContent='Sound unavailable'}
}
function beep(){
 if(!audio||performance.now()-lastSound<1500)return
 lastSound=performance.now()
 const o=audio.createOscillator(),g=audio.createGain()
 o.frequency.value=710;g.gain.value=.08;g.gain.exponentialRampToValueAtTime(.001,audio.currentTime+.22)
 o.connect(g).connect(audio.destination);o.start();o.stop(audio.currentTime+.23)
}
function startTotals(id,sim){
 const key=(sim?'preview:':'drive:')+id
 if(books.has(key))return books.get(key)
 const {Tracker,describe,fresh}=GravelStats,c=storage(key+':settings')||{}
 const tracker=new Tracker(storage(key)||fresh(),c)
 let previous=[],saved=0
 function flush(){if(!sim)storage(key,tracker.total)}
 function settings(){
  const root=$('prefs')
  root.replaceChildren(el('p','Leave limits blank to switch off. Use exact zone names.'))
  for(const [k,label] of Object.entries({speed:'Speed (km/h)',zone:'Zone for speed limit',zoneSpeed:'Zone limit (km/h)',incline:'Slope (°)',roll:'Lean (°)',loading:'Loading zone',dumping:'Dumping zone',sound:'Play sound'})){
   const row=el('label','','choice'),input=el('input')
   input.type=k==='sound'?'checkbox':['zone','loading','dumping'].includes(k)?'text':'number'
   if(input.type==='number'){input.min=0;input.step='any'}
   input.checked=!!c[k];input.value=c[k]??''
   input.onchange=()=>{
    c[k]=input.type==='number'?+input.value:input.type==='checkbox'?input.checked:input.value.trim()
    if(k==='sound'&&input.checked){enableAudio();beep()}
    if(['loading','dumping'].includes(k))tracker.trip=null
    storage(key+':settings',c)
   }
   row.append(el('span',label),input);root.append(row)
  }
 }
 let lastShow=0
 function show(force=false){
  if(!force&&performance.now()-lastShow<500&&$('summary').childElementCount)return
  lastShow=performance.now()
  const root=$('summary')
  root.replaceChildren()
  for(const [k,label] of [['session','Session'],['total','Lifetime']]){
   const box=el('div');box.append(el('small','Worked out · '+label))
   for(let [name,value] of Object.entries(describe(tracker[k]))){
    const row=el('div','','choice');row.append(el('span',name==='Session time'?'Time':name),el('b',value));box.append(row)
   }
   const reset=el('button','Reset '+label.toLowerCase())
   reset.onclick=()=>{if(confirm('Reset '+label.toLowerCase()+' for '+id+'?')){tracker[k]=fresh();tracker.break();flush();show(true)}}
   box.append(reset);root.append(box)
  }
  const box=el('div'),exp=el('button','Export JSON')
  exp.onclick=()=>{
   const a=el('a');a.href=URL.createObjectURL(new Blob([JSON.stringify({vehicle:id,simulation:sim,source:'Worked out',session:tracker.session,lifetime:tracker.total},null,2)],{type:'application/json'}))
   a.download='gravel-totals.json';a.click();setTimeout(()=>URL.revokeObjectURL(a.href),1000)
  }
  box.append(el('small','About these totals'),el('p','Session ends on reload or close. '+(sim?'Preview totals are temporary.':'Lifetime stays in this browser when storage works. Keep one dashboard open.')),el('p','Idle means stationary. Distance uses speed. Trips run from loading zone entry to dumping zone entry. Set zones and limits in Warnings and trips.'),exp)
  root.append(box)
 }
 const api={settings,show,flush,break(){tracker.break();previous=[];flush()},tick(t,v){
  const warnings=tracker.step(t,v)
  if(c.sound&&warnings.some(x=>!previous.includes(x)))beep()
  previous=warnings
  if(t-saved>5000){saved=t;flush()}
  return warnings.map(x=>x+' limit · worked out')
 }}
 books.set(key,api);return api
}
$('stats').hidden=false
addEventListener('pagehide',()=>session?.break())
addEventListener('pointerdown',()=>{if(!audio&&storage((preview||current.simulation?'preview:':'drive:')+type+':settings')?.sound)enableAudio()},{once:false})

function startDashboard(){
if(preview){
 const root=$('test');root.hidden=false;root.append('Preview ')
 const select=el('select'),panel=el('details'),inputs=el('div')
 select.setAttribute('aria-label','Vehicle type')
 panel.append(el('summary','Enter your own test readings'),inputs)
 root.append(select,panel)
 for(const k of ['excavator','articulated-dump-truck','wheel-loader','road-roller','bulldozer','pickup-truck','hooklift-truck','generic'])select.add(new Option(k,k))
 let mock={}
 let own=false
 const try_=el('button','My design, with moving numbers');try_.onclick=()=>{own=!own;try_.classList.toggle('on',own);window.tryDesign?.(own);send()};select.before(try_)
 const send=()=>receive({state:'active',vehicle:{type:select.value,name:select.value,id:select.value,fix:own?{k:1,full:32}:undefined},timestamp:Date.now(),values:own?window.sampleValues():mock,simulation:true})
 for(const k of [...keys,...places.filter(k=>k!=='zoneColour')]){
  let e=el('input');e.placeholder=fields[k][0];e.type=fields[k][1]&&k!=='position'?'number':'text';if(e.type==='number')e.step='any';if(k==='gradeMode')e.placeholder+=' (sticks, level, free)';e.oninput=()=>{if(!e.value)delete mock[k];else mock[k]=e.type==='number'?+e.value:e.value;send()};e.setAttribute("aria-label",fields[k][0]);inputs.append(e)
 }
 select.onchange=()=>{mock={};root.querySelectorAll('input').forEach(e=>e.value='');send()};send();setInterval(send,250)
}else connect(receive)

}
