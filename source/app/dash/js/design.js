// The design from the PC app: pages with tiles, looks, colours, warnings and grade sticks. source/app/Design.cs makes it, this shows it.
'use strict'
;(()=>{
const looks=['normal','day','black','red','amber'],grades=['edge','words','corner','strip','off'],styles=['num','bar','dial','beer'],whole=['picture','map','place','cut'],backs={normal:'#191d24',day:'#ffffff',black:'#000000',red:'#000000',amber:'#000000'}
const units=[0,2,3,5],gridUnits=[0,1,1,2],grids=[0,4,5]      // in the grid of an iPad a reading takes one place, a tall one two
const one=(x,of,normal)=>of.includes(x)?x:normal,known=k=>whole.includes(k)||Object.hasOwn(fields,k)&&k!=='zoneColour'
const numeric=k=>Object.hasOwn(fields,k)&&(!!fields[k][2]||!!fields[k][1])
// ---- only what is known gets through, also from our own app
function tile(t){
 if(!t||!known(t.k))return null
 const limit=x=>numeric(t.k)&&Number.isFinite(x)&&x>0?x:null
 return{k:t.k,w:t.w>=4?4:t.w===2?2:1,z:[1,2,3].includes(t.z)?t.z:2,s:one(t.s,styles,'num'),c:/^#[0-9a-f]{6}$/i.test(t.c)?t.c:'',lo:limit(t.lo),hi:limit(t.hi)}
}
const tiles=(l,most=24)=>Array.isArray(l)?l.slice(0,most).map(tile).filter(Boolean):[]
function clean(d){
 if(!d||!Array.isArray(d.pages))return null
 const pages=d.pages.slice(0,6).filter(Boolean).map((p,i)=>({name:String(p.name||'Page '+(i+1)).slice(0,12),when:one(p.when,['','grade','load','tip'],''),p:tiles(p.p),l:Array.isArray(p.l)?tiles(p.l):null,t:Array.isArray(p.t)?tiles(p.t,25):null,m:Array.isArray(p.m)?tiles(p.m,25):null}))
 if(!pages.length)return null
 const hour=(x,n)=>Number.isInteger(x)&&x>=0&&x<24?x:n
 return{look:one(d.look,looks,'normal'),night:one(d.night,['black','red','amber'],'red'),auto:one(d.auto,['off','phone','times'],'off'),from:hour(d.from,21),to:hour(d.to,7),pad:grids.includes(d.pad)?d.pad:0,pc:grids.includes(d.pc)?d.pc:0,size:one(d.size,['Small','Normal','Big'],'Normal'),grade:one(d.grade,grades,'edge'),peaks:!!d.peaks,smart:!!d.smart,messages:d.messages!==false,pages}
}
function read(x){
 if(!x||!Number.isFinite(x.no))return null
 const main=clean(x.main),own={};if(!main)return null
 for(const [k,v] of Object.entries(x.own||{}).slice(0,200)){const d=clean(v);if(d)own[k]=d}
 return{no:x.no,on:!!x.on,main,own}
}
let pc=read(storage('pcDesign')),here=storage('designHere')||{},asking=0,trying=false
if(preview)pc=null
async function hear(no){
 if(!no||pc?.no===no||asking===no)return
 asking=no
 try{
  const r=await fetch('../api/live-dash/design'),x=r.ok?read(await r.json()):null
  if(!x)return
  pc=x;if(!preview)storage('pcDesign',pc)
  if(here.no!==pc.no){here={no:pc.no,use:true,look:''};storage('designHere',here)}      // what was changed last counts
  apply()
 }catch{}finally{asking=0}
}
const mine=()=>current.vehicle&&pc?.own[current.vehicle.id]||pc?.main
const active=()=>pc?.on&&(preview?trying:here.use!==false)&&identity?mine():null
window.dashDesign=active

// ---- colours that can be read: too dark on dark is moved towards white, and the other way round in the bright look
const rgb=h=>[1,3,5].map(i=>parseInt(h.slice(i,i+2),16)),light=c=>c.reduce((s,v,i)=>{v/=255;return s+(v<=.03928?v/12.92:((v+.055)/1.055)**2.4)*[.2126,.7152,.0722][i]},0)
const contrast=(a,b)=>{const x=light(a),y=light(b);return(Math.max(x,y)+.05)/(Math.min(x,y)+.05)}
function readable(h,back){const c=rgb(h),b=rgb(back),to=light(b)>.4?0:255;let now=c;for(let i=1;i<=20&&contrast(now,b)<4.5;i++)now=c.map(v=>Math.round(v+(to-v)*i/20));return'rgb('+now.join(',')+')'}

// ---- where the tiles go, as in the app
function pack(list,cols,grid){
 const taken=[],free=(x,y)=>!(taken[y]??=Array(cols).fill(false))[x],out=[]
 for(const t of list){
  const w=Math.min(cols,t.w),h=(grid?gridUnits:units)[t.z];let c=null
  for(let y=0;!c;y++)for(let x=0;x+w<=cols&&!c;x++){let ok=true;for(let a=0;a<h&&ok;a++)for(let b=0;b<w&&ok;b++)ok=free(x+b,y+a);if(ok)c={x,y,w,h}}
  for(let a=0;a<h;a++)for(let b=0;b<w;b++){free(c.x+b,c.y+a);taken[c.y+a][c.x+b]=true}
  out.push(c)
 }
 for(const c of out)for(;;){if(c.x+c.w>=cols)break;let ok=true;for(let a=0;a<c.h;a++)if(!free(c.x+c.w,c.y+a))ok=false;if(!ok)break;for(let a=0;a<c.h;a++)taken[c.y+a][c.x+c.w]=true;c.w++}
 const rows=Math.max(1,...out.map(c=>c.y+c.h))      // and none at the bottom
 for(const c of out)for(;;){if(c.y+c.h>=rows)break;let ok=true;for(let b=0;b<c.w;b++)if(!free(c.x+b,c.y+c.h))ok=false;if(!ok)break;for(let b=0;b<c.w;b++)taken[c.y+c.h][c.x+b]=true;c.h++}
 return out
}
const most=k=>k==='payloadTonnes'?40:Object.hasOwn(fields,k)?fields[k][2]||0:0,wide=(s,u)=>[...s].reduce((n,c)=>n+(c==='.'||c===','||c===' '?.52:/\d/.test(c)?1:1.12),0)+(u?.length||0)*.5

// ---- the page itself
const top=el('div'),pages=el('div'),tabs=el('div'),edge=el('div'),corner=el('div'),focus=el('div'),split=$('split'),hero=$('hero'),mapbox=$('mapbox')
top.id='dtop';pages.id='pages';tabs.id='tabs';edge.id='edge';corner.id='corner';focus.id='focus';for(const e of [top,pages,tabs,edge,corner,focus])e.hidden=true
const topName=el('b'),topSay=el('span'),topPlace=el('i'),topStick=el('em');top.append(topSay,topName,topPlace,topStick)
split.before(top,pages,tabs);document.body.append(edge,corner,focus);tabs.setAttribute('role','tablist');focus.setAttribute('role','dialog')
let built='',shown=[],page=0,big=null,bigTile=null,was=false,lookNow=''
const lying=()=>innerWidth>innerHeight,tablet=()=>document.body.classList.contains('tablet'),onPc=()=>document.body.classList.contains('pc')
// so many along and down on an iPad: as the app says, or as it was picked on this iPad
const grid=d=>!tablet()?0:grids.includes(here.pad)&&!preview?here.pad:onPc()?d.pc:d.pad
const forGrid=p=>(onPc()?p.m:p.t)||p.p.map(t=>({...t,z:t.z===3&&t.w>1?3:2}))
const svg=(tag,at={},...kids)=>{const e=document.createElementNS('http://www.w3.org/2000/svg',tag);for(const k in at)e.setAttribute(k,at[k]);e.append(...kids);return e}
function dial(){
 const r=42,len=2*Math.PI*r*.75,arc=cl=>svg('circle',{cx:50,cy:50,r,class:cl,'stroke-dasharray':len+' 999',transform:'rotate(135 50 50)'}),v=arc('on');v.style.strokeDashoffset=len
 return{e:svg('svg',{viewBox:'0 0 100 92',class:'dial','aria-hidden':true},arc('off'),v),set:f=>v.style.strokeDashoffset=len*(1-f)}
}
let glasses=0
function beer(){
 const id='g'+ ++glasses,body='M14 14H66L61 112Q60 118 54 118H26Q20 118 19 112Z',liquid=svg('rect',{x:10,y:0,width:62,height:104,class:'liquid'}),foam=svg('g',{class:'foam'},...[[20,7],[31,9],[43,8],[54,9],[62,6]].map(([x,r])=>svg('circle',{cx:x,cy:0,r}))),drip=svg('path',{d:'M58 12q9 2 7 16-1 6-5 5-3-1-3-7Z',class:'drip'})
 const g=svg('g',{'clip-path':'url(#'+id+')'},liquid),bubbles=[[28,96],[40,84],[52,99],[34,70],[48,62]].map(([x,y])=>svg('circle',{cx:x,cy:y,r:1.8,class:'bubble'}));g.append(...bubbles)
 return{e:svg('svg',{viewBox:'0 0 92 124',class:'beer','aria-hidden':true},svg('defs',{},svg('clipPath',{id},svg('path',{d:body}))),svg('path',{d:'M66 34H76Q86 34 86 46V72Q86 84 74 84H64',class:'glass'}),g,svg('path',{d:body,class:'glass'}),foam,drip),
  set(f){const y=116-Math.max(0,Math.min(1,f))*98;liquid.style.transform='translateY('+y+'px)';foam.style.transform='translateY('+y+'px)';foam.style.opacity=f>.02?1:0;drip.style.opacity=f>=.995?1:0;bubbles.forEach(b=>b.style.opacity=+b.getAttribute('cy')>y+8?.7:0)}}
}
function make(t,where){
 const box=el('article','','dt s-'+t.s+' z'+t.z+' k-'+t.k),o={t,box,n:0}
 if(t.c&&lookNow!=='red'&&lookNow!=='amber')box.style.setProperty('--own',readable(t.c,backs[lookNow]))
 if(t.k==='picture'||t.k==='map'){box.classList.add('host');box.append(el('small',t.k==='map'?'Map':'Vehicle picture'))}
 else if(t.k==='cut'){o.marker=el('i');o.word=el('div','','cutword');o.sub=el('small');const g=el('div','','cutguide'),r=el('div');g.append(o.marker);r.append(o.word,o.sub);box.append(g,r)}
 else{
  o.num=el('span');o.val=el('div','','dv');o.val.append(o.num);const f=fields[t.k]
  o.label=el('small',t.k==='place'?'Where you are':f[0]);if(f?.[1])o.val.append(el('em',f[1]))
  o.extra=el('div','','dx');o.label.style.setProperty('--l',o.label.textContent.length);const text=el('div','','dtext');text.append(o.label,o.val,o.extra);o.text=text
  if(t.s==='dial'&&most(t.k)){o.gauge=dial();box.append(o.gauge.e,text)}
  else if(t.s==='beer'&&t.k==='payloadTonnes'){o.gauge=beer();box.append(o.gauge.e,text)}
  else{box.append(text);if(t.s==='bar'&&most(t.k)){const b=el('div','','dbar'),i=el('i');b.append(i);box.append(b);o.gauge={set:v=>i.style.transform='scaleX('+v+')'}}}
 }
 // two taps on a reading: over the whole screen, and two taps bring it back
 let tapped=0;box.addEventListener('click',e=>{if(e.target.closest('button'))return;const n=performance.now();if(n-tapped<380){tapped=0;where==='focus'?unfocus():focusOn(t)}else tapped=n})
 return o
}
function build(d){
 const many=grid(d),cols=many?many-(lying()?0:1):lying()?4:2,      // upright one fewer along and more down, else the numbers are too small
  key=JSON.stringify([d.pages,cols,many,tablet(),lookNow,d.size]);if(key===built)return
 built=key;home();shown=d.pages.map((p,i)=>{
  const root=el('div','','dpage'),grid_=el('div','','dgrid'),list=many?forGrid(p):cols===4&&p.l?p.l:p.p,where=pack(list,cols,!!many),made=list.map(t=>make(t))
  grid_.style.gridTemplateColumns='repeat('+cols+',minmax(0,1fr))';grid_.style.gridTemplateRows='repeat('+Math.max(1,...where.map(c=>c.y+c.h))+',minmax('+(many?'76px':'var(--unit)')+',1fr))'
  made.forEach((o,j)=>{const c=where[j];o.box.style.gridArea=(c.y+1)+'/'+(c.x+1)+'/span '+c.h+'/span '+c.w;o.box.dataset.w=c.w;o.box.dataset.h=c.h;grid_.append(o.box)})
  grid_.classList.toggle('many',!!many);if(!list.length)root.append(el('p','This page is empty. Add readings in the PC app.','empty'));root.append(grid_);root.setAttribute('aria-label',p.name);return{root,made,p}
 })
 pages.replaceChildren(...shown.map(s=>s.root))
 tabs.replaceChildren(...shown.map((s,i)=>{const b=el('button',s.p.name);b.setAttribute('role','tab');b.onclick=()=>{byHand();go(i)};return b}))
 tabs.classList.toggle('single',shown.length<2)
 if(page>=shown.length)page=0;requestAnimationFrame(()=>{pages.scrollLeft=page*pages.clientWidth;host()});mark()
}
const calm=matchMedia('(prefers-reduced-motion:reduce)')
function go(i){page=i;mark();host();pages.scrollTo({left:i*pages.clientWidth,behavior:calm.matches?'auto':'smooth'})}
function mark(){[...tabs.children].forEach((b,i)=>{b.classList.toggle('on',i===page);b.setAttribute('aria-selected',String(i===page));if(i===page&&tabs.scrollWidth>tabs.clientWidth)b.scrollIntoView({block:'nearest',inline:'nearest'})})}
let rest=0
pages.addEventListener('scroll',()=>{clearTimeout(rest);rest=setTimeout(()=>{const i=Math.round(pages.scrollLeft/Math.max(1,pages.clientWidth));if(i!==page&&i<shown.length){page=i;mark()}host()},90)},{passive:true})
for(const e of ['touchmove','wheel'])pages.addEventListener(e,()=>byHand(),{passive:true})
addEventListener('resize',()=>requestAnimationFrame(()=>{const d=active();if(d&&was){build(d);fill(d);pages.scrollLeft=page*pages.clientWidth}}))
// there is one drawing and one map: they move to where they are looked at
function host(){
 if(!was)return
 const all=big?[bigTile]:shown[page]?.made||[],p=all.find(o=>o.t.k==='picture'),m=all.find(o=>o.t.k==='map')
 if(p){if(hero.parentNode!==p.box)p.box.append(hero);hero.hidden=false}else if(hero.parentNode!==$('board')){hero.hidden=true}
 if(m&&mapbox.parentNode!==m.box)m.box.append(mapbox)
 window.mapHere?.(!!m);machine=!!p&&canShowPicture();drawUntil=performance.now()+110;schedule()
}
function home(){const b=$('board');if(hero.parentNode!==b)b.prepend(hero);if(mapbox.parentNode!==split)split.prepend(mapbox)}
function focusOn(t){big=t;bigTile=make(t,'focus');const x=el('button','Close');x.onclick=unfocus;focus.replaceChildren(bigTile.box,x);focus.hidden=false;focus.setAttribute('aria-label',t.k);fill(active());host();x.focus({preventScroll:true})}
function unfocus(){if(!big)return;big=bigTile=null;home();focus.hidden=true;focus.replaceChildren();host()}
addEventListener('keydown',e=>{if(e.key==='Escape')unfocus();if(was&&!dialog.open&&!/^(INPUT|SELECT)$/.test(e.target.tagName)&&(e.key==='ArrowRight'||e.key==='ArrowLeft')){byHand();go(Math.max(0,Math.min(shown.length-1,page+(e.key==='ArrowRight'?1:-1))))}})

// ---- what the tiles say
const tops=(()=>{try{return JSON.parse(sessionStorage.getItem('gravel4:tops'))||{}}catch{return{}}})()
function top_(k){const id=current.vehicle?.id||type;return tops[id]?.[k]}
function peak(){
 const id=current.vehicle?.id||type,o=tops[id]??={};let more=false
 for(const k of ['speed','payloadTonnes'])if(Number.isFinite(values[k])&&values[k]>(o[k]||0)){o[k]=values[k];more=true}
 if(more)try{sessionStorage.setItem('gravel4:tops',JSON.stringify(tops))}catch{}
}
const say=(k,x)=>typeof x==='number'?x.toFixed(k==='trip'?3:k==='rpm'?0:['gradeDiff','gradeTilt','holdHeight','holdOffset'].includes(k)?2:1):typeof x==='boolean'?x?'On':'Off':x===''?(k==='zone'?noZone():'None'):String(x)
function put(e,t){if(e.textContent!==t)e.textContent=t}
function tileSay(o,d){
 const {t,box}=o,k=t.k
 if(k==='picture'||k==='map')return
 if(k==='cut'){
  const diff=values.gradeMode==='free'?null:values.gradeDiff,ok=Number.isFinite(diff),flat=ok&&Math.abs(diff)<=toleranceMetres,name=stick()
  put(o.word,!ok?values.gradeMode==='free'?'FREEHAND':'HOLD OFF':flat?'ON GRADE':(diff>0?'CUT ':'FILL ')+Math.abs(diff).toFixed(2)+' m');o.word.style.setProperty('--n',Math.max(9,o.word.textContent.length))
  put(o.sub,name?(name.on?'':'Nearest: ')+name.is+' sticks':ok?values.gradeMode==='level'?'Level':'':'Switch the grade hold on to see it')
  box.dataset.cut=!ok?'none':flat?'flat':diff>0?'cut':'fill';o.marker.style.top=(50-(ok&&!flat?Math.max(-44,Math.min(44,diff*200)):0))+'%';return
 }
 let x=values[k];const f=fields[k],fix=k==='payloadTonnes'?current.vehicle.fix:null
 if(k==='place')x=[values.site,values.zone||(values.zone===''?noZone():null),values.zoneRule].filter(Boolean).join(' · ')||undefined
 const none=x==null,s=none?'–':say(k,x);box.classList.toggle('none',none);put(o.num,s);box.classList.toggle('words',s.length>9&&typeof x==='string')
 const n=Math.max(o.n,k==='place'?9:3,wide(s,f?.[1]));o.n=n
 const num=typeof x==='number'?Math.abs(x):0,full=fix?.full||0,share=full?num/full:most(k)?num/most(k):0;o.gauge?.set(Math.min(1,share))
 // a warning is never only a colour: it has a word too
 const over=full&&num>full*1.001,level=!none&&typeof x==='number'&&(over||t.hi&&num>=t.hi)?2:!none&&typeof x==='number'&&t.lo&&num>=t.lo?1:0
 box.classList.toggle('lo',level===1);box.classList.toggle('hi',level===2)
 const more=[];if(level)more.push(over?'▲▲ Overload':level===2?'▲▲ Too high':'▲ High');if(full&&!none)more.push(Math.round(num/full*100)+'% full');else if(k==='payloadTonnes'&&t.s!=='num'&&!none)more.push('No maximum set');if(fix&&fix.k!==1&&!none)more.push('Adjusted');const p=d.peaks&&(k==='speed'||k==='payloadTonnes')?top_(k):0;if(p)more.push('Top '+say(k,p))
 put(o.extra,more.join(' · '))
}
function fill(d){for(const s of shown){for(const o of s.made)tileSay(o,d);even(s.made)};if(bigTile)tileSay(bigTile,d)}
// on a tablet the numbers in tiles of one size are of one size too: the longest one decides
function even(made){
 const on=document.body.classList.contains('tablet'),longest={},kind=o=>o.t.s==='dial'||o.t.s==='beer'?'':o.box.dataset.h+' '+o.box.dataset.w
 for(const o of made)if(o.val&&kind(o)&&!o.box.classList.contains('words'))longest[kind(o)]=Math.max(longest[kind(o)]||0,o.n)
 for(const o of made)if(o.val){const n=on&&longest[kind(o)]||o.n;if(n!==o.even){o.even=n;o.val.style.setProperty('--n',n)}}
}

// ---- grade sticks: which ones, without looking for it. The colour is always the real one, in every look
function stick(){
 if(values.gradeMode==='sticks'&&Object.hasOwn(stickColours,values.gradeGroup))return{is:values.gradeGroup,on:true}
 if(values.gradeMode!=='level'&&Object.hasOwn(stickColours,values.nearGroup)&&values.nearSticks<30)return{is:values.nearGroup,on:false}
 return null
}
let stickKey=''
function sticks(d){
 const s=stick(),key=JSON.stringify([s,d?.grade,lookNow]);if(key===stickKey)return
 stickKey=key;const on=s&&d;edge.hidden=!on||d.grade!=='edge';corner.hidden=!on||d.grade!=='corner';put(topStick,on&&d.grade==='words'?(s.on?'On ':'Near ')+s.is+' sticks':'');document.body.classList.toggle('edged',!edge.hidden);document.body.classList.toggle('stickwords',!!on&&d.grade==='words')
 if(!on)return
 const c=stickColours[s.is],say=(s.on?'':'Nearest: ')+s.is;document.body.style.setProperty('--stick',c);document.body.style.setProperty('--stickink',readable(c,backs[lookNow]));document.body.style.setProperty('--sticktext',['Black','Red','Blue'].includes(s.is)?'#fff':'#101217')
 for(const e of [edge,corner]){e.className=(s.on?'':'near ')+(s.is==='Black'?'black':'');e.replaceChildren(el('b',say))}
}

// ---- pages that come by themselves, if that is switched on. Whoever swipes has the last word until something new happens
let smartSaw='',smartSince=0,smartBack=null,smartOff='',loadWas=[],bladeWas=[]
function now_(){
 const t=Date.now(),raw=values.payloadTonnes,b=values.bladeLift
 if(Number.isFinite(raw)){loadWas.push([t,raw]);loadWas=loadWas.filter(x=>t-x[0]<8000)}else loadWas=[]
 if(Number.isFinite(b)){bladeWas.push([t,b]);bladeWas=bladeWas.filter(x=>t-x[0]<4000)}else bladeWas=[]
 const hold=['sticks','level'].includes(values.gradeMode)&&Number.isFinite(values.gradeDiff),blade=bladeWas.length>1&&Math.abs(b-bladeWas[0][1])>=3&&values.nearSticks<15
 if(hold||blade)return'grade'
 if(values.bedAngle>8)return'tip'
 if(loadWas.length>1&&raw-loadWas[0][1]>.5&&!(values.speed>4))return'load'
 return''
}
function smart(d){
 const s=d.smart?now_():'',t=Date.now();if(s!==smartSaw){smartSaw=s;smartSince=t}
 if(!d.smart){smartBack=null;return}
 if(s!==smartOff&&s)smartOff=''
 if(s&&t-smartSince>700&&smartOff!==s){const i=shown.findIndex(x=>x.p.when===s);if(i>=0&&i!==page){smartBack??=page;go(i)}}
 else if(!s&&smartBack!==null&&t-smartSince>6000){const i=smartBack;smartBack=null;smartOff='';if(i<shown.length&&i!==page)go(i)}
}
function byHand(){smartBack=null;smartOff=smartSaw}

// ---- the look, and the night one by itself
const darkPhone=matchMedia('(prefers-color-scheme:dark)')
function night(d){if(d.auto==='phone')return darkPhone.matches;if(d.auto!=='times'||d.from===d.to)return false;const h=new Date().getHours();return d.from<d.to?h>=d.from&&h<d.to:h>=d.from||h<d.to}
function look(d){return!d?'':here.look&&looks.includes(here.look)&&!preview?here.look:night(d)?d.night:d.look}
const metaColour=document.querySelector('meta[name=theme-color]')
function dress(d){
 const l=look(d);if(l===lookNow)return
 lookNow=l;if(l){document.body.dataset.look=l;document.body.classList.toggle('day',l==='day')}else{delete document.body.dataset.look;document.body.classList.toggle('day',!!storage('day'))}
 metaColour.content=!l||l==='normal'?'#0d0f13':l==='day'?'#e4e8ed':'#000000';stickKey='';schedule()
}
// a black look stands still for hours: every minute everything moves by a dot or two, so that nothing burns in
let step=0;setInterval(()=>{step=(step+1)%8;const on=was&&['black','red','amber'].includes(lookNow);pages.style.transform=on?'translate('+[0,1,2,1,0,-1,-2,-1][step]+'px,'+[0,1,0,-1,0,1,0,-1][step]+'px)':''},60000)

// ---- called by dash.js at every reading: true when the design is on the screen
let homeBefore=''
window.showDesign=()=>{
 const d=active(),on=!!d&&tab==='home';if(d)peak()
 document.body.classList.toggle('design',on);document.body.classList.toggle('hasdesign',!!d);if(document.body.classList.contains('phone'))$('setup').hidden=!d;dress(d||!identity&&pc?.on&&!preview&&here.use!==false&&pc.main||null);sticks(on?d:null)
 if(on!==was){
  was=on;for(const e of [top,pages,tabs])e.hidden=!on
  if(!on){unfocus();home();built='';window.mapHere?.(null);hero.hidden=false}else{signature='';split.hidden=true;pinned.hidden=true;gradePanel.hidden=true;$('place').hidden=true}
 }
 if(!on){if(d)$('split').hidden=tab!=='home';return false}
 split.hidden=true;$('list').hidden=true;$('summary').hidden=true;pinned.hidden=true;gradePanel.hidden=true;$('place').hidden=true
 document.body.dataset.size=d.size;news.hidden=!d.messages;paintBlock()
 put(topName,$('name').textContent);put(topSay,$('link').textContent);topSay.className=$('link').className
 for(const id of ['home','all','stats'])$(id).classList.toggle('on',id==='home')
 build(d);fill(d);smart(d)
 if(hero.parentNode.classList?.contains('host')){machine=canShowPicture();drawUntil=performance.now()+110;schedule()}
 return true
}
function apply(){built='';if(identity){placeKey='';signature='';render()}quick()}

// ---- on this phone: whether it follows the PC, and another look for a moment. The rest is done in the app
const box=el('div');box.id='designBox';$('kind').after(box)
function quick(){
 box.hidden=!pc?.on;if(box.hidden)return
 const use=here.use!==false,row=el('div','','head'),label=el('div','Design from the PC'),b=el('button','','switch');label.append(el('small','Change it in the app: Live Dash, CUSTOMISE IT. It shows here straight away.'))
 b.setAttribute('role','switch');b.setAttribute('aria-label','Design from the PC');b.setAttribute('aria-checked',String(use));b.onclick=()=>{here={...here,no:pc.no,use:!use};storage('designHere',here);if(use)applyLayout();apply()}
 row.append(label,b);box.replaceChildren(row);document.body.classList.toggle('follows',use);if(!use)return
 const l=el('div','','looks');for(const [k,t] of [['','As in the app'],['normal','Normal'],['day','Bright'],['black','True black'],['red','Night red'],['amber','Night amber']]){const c=el('button',t);c.classList.toggle('on',(here.look||'')===k);c.onclick=()=>{here={...here,no:pc.no,look:k};storage('designHere',here);apply()};l.append(c)}
 box.append(el('h3',onPc()?'Look on this screen':tablet()?'Look on this iPad or tablet':'Look on this phone'),l)
 if(tablet()){const n=el('div','','looks grids');for(const [k,t] of [[null,'As in the app'],[0,'Like the phone'],[4,'4 × 4'],[5,'5 × 5']]){const c=el('button',t);c.classList.toggle('on',(here.pad??null)===k);c.onclick=()=>{here={...here,no:pc.no,pad:k};storage('designHere',here);apply()};n.append(c)}box.append(el('h3','How many readings on a page'),n)}
 const again=el('button','Forget the peaks');again.onclick=()=>{again.textContent='Forgotten';setTimeout(()=>again.textContent='Forget the peaks',2000);for(const k in tops)delete tops[k];try{sessionStorage.removeItem('gravel4:tops')}catch{}render()};box.append(el('h3','Top speed and heaviest load'),again)
}
window.hearDesign=hear;quick()
$('setup').addEventListener('click',quick)

// ---- in the preview: the own design with readings that move, for trying it without the game
if(preview){
 const start=Date.now();window.tryDesign=on=>{trying=on;if(!on)return;ask()}
 const ask=async()=>{if(!trying)return;try{const r=await fetch('../api/live-dash/design'),x=r.ok?read(await r.json()):null;if(x&&(x.no!==pc?.no)){pc={...x,on:true};built='';render()}}catch{}}
 setInterval(ask,1000)
 window.sampleValues=()=>{
  const t=(Date.now()-start)/1000,w=(a,b,s,o=0)=>a+(b-a)*(.5+.5*Math.sin(t/s+o)),c=t%60,names=Object.keys(stickColours),v={}
  for(const [k,f] of Object.entries(fields))if(f[1])v[k]=+w(0,(f[2]||20)*.6,7,k.length).toFixed(2)
  const load=c<20?c*1.6:c<40?32:Math.max(0,32-(c-40)*4),held=c>30&&c<50
  return{...v,speed:c<20?0:+w(8,64,5).toFixed(1),rpm:Math.round(w(780,2300,4)),gear:String(1+Math.floor(w(0,5.9,5))),brake:c<20?'On':'Released',trip:+(t/90).toFixed(3),payloadTonnes:+load.toFixed(1),material:'Gravel',bedAngle:c>=40&&c<50?48:0,hookLocked:true,vibration:false,holdGrade:held,tiltLock:held,gradeMode:held?'sticks':'free',gradeGroup:held?names[Math.floor(t/60)%8]:undefined,gradeDiff:held?+w(-.2,.2,3).toFixed(2):undefined,nearGroup:c>22&&c<=30?names[Math.floor(t/60)%8]:undefined,nearSticks:c>22&&c<=30?12:undefined,site:'Sample site',zone:c<20?'Loading':c>40?'Tip area':'',zoneColour:c<20?'green':'red',zoneRule:'',position:Math.round(w(-80,120,9))+', '+Math.round(w(-60,80,7)),nearest:'Parking, 30 m'}
 }
}
})()
