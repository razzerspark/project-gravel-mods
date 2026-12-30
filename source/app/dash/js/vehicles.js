const fields={
 speed:['Travel speed','km/h',100],rpm:['Engine speed','rpm',3000],gear:['Gear',''],engineLoad:['Engine load','%',100],throttle:['Pedal','%',100],brake:['Parking brake',''],trip:['Trip','km'],trackSpeed:['Track speed','km/h',40],incline:['Slope','°',45],roll:['Lean','°',45],grade:['Grade','%',100],site:['Site',''],position:['Position','m'],zone:['Zone',''],nearest:['Nearest zone',''],zoneRule:['Zone rule',''],zoneColour:['Zone colour',''],payloadTonnes:['Payload','t'],material:['Material',''],
 bedAngle:['Bed tip','°',90],gateAngle:['Tailgate angle','°',90],boomAngle:['Boom','°',90],stickAngle:['Stick','°',180],bucketTurn:['Bucket','°',180],slewAngle:['Slew','°'],
 bladeLift:['Blade lift','°',45],bladePitch:['Blade pitch','°',45],bladeTurn:['Blade angle','°',45],bladeTilt:['Blade tilt','°',45],armAngle:['Lift arms','°',90],bend:['Steering bend','°',45],
 hookSwing:['Hook swing','°'],hookSlide:['Hook slide','m'],hookLocked:['Hook locked',''],vibration:['Vibration',''],holdGrade:['Hold grade',''],tiltLock:['Tilt lock',''],holdHeight:['Grade height','m'],holdOffset:['Grade offset','m'],
 gradeDiff:['Cut or fill','m'],gradeGroup:['Stick colour',''],gradeMode:['What it follows',''],gradeTilt:['Blade tilt error','°'],nearGroup:['Nearest sticks',''],nearSticks:['Distance to sticks','m']
}
const priority={
 excavator:['rpm','engineLoad','boomAngle','stickAngle','bucketTurn','incline','roll','trackSpeed','throttle','speed'],
 bulldozer:['trackSpeed','bladeLift','bladeTurn','bladeTilt','holdGrade','incline','roll','grade','engineLoad','rpm','speed'],
 'articulated-dump-truck':['speed','payloadTonnes','bedAngle','gear','rpm','engineLoad','incline'],
 'wheel-loader':['speed','engineLoad','armAngle','bucketTurn','rpm','gear','incline','roll','throttle'],
 'road-roller':['speed','vibration','rpm','grade','incline','roll','engineLoad','trip']
}
// No DOM, storage or timers. Seconds, kilometres, km/h, tonnes.
;(()=>{
const fresh=()=>({seconds:0,drive:0,idle:0,sampled:0,km:0,hard:0,cycles:0,cycleSeconds:0,zones:{}})
const finite=Number.isFinite
class Tracker{
 constructor(total=fresh(),config={}){this.total=total;this.session=fresh();this.config=config;this.break()}
 break(){this.prev=null;this.trip=null;this.active=new Set();this.site=null}
 step(time,v){
  if(!finite(time)||!v){this.break();return []}
  const c=this.config
  if(this.prev&&time===this.prev.time)return [...this.active]
  if(this.prev&&(time<this.prev.time||time-this.prev.time>1250||v.site!==this.site))this.break()
  const p=this.prev?.v,dt=p?(time-this.prev.time)/1000:0
  this.site=v.site
  const loading=c.loading&&c.dumping&&c.loading!==c.dumping&&v.zone===c.loading
  const dumping=c.dumping&&v.zone===c.dumping
  if(v.zone==null)this.trip=null
  if(loading&&!this.trip)this.trip={start:time}
  if(this.trip&&loading){
   this.trip.mass=finite(v.payloadTonnes)&&v.payloadTonnes>0?v.payloadTonnes:null
   this.trip.material=v.material
  }
  if(this.trip&&!finite(v.payloadTonnes))this.trip.mass=null
  if(this.trip&&!loading&&!dumping&&finite(v.payloadTonnes)&&v.payloadTonnes!==this.trip.mass)this.trip.mass=null
  const arrived=this.trip&&dumping&&!this.trip.counted
  const emptied=this.trip&&dumping&&this.trip.mass>0&&v.payloadTonnes===0
  for(const a of [this.session,this.total]){
   a.seconds+=dt
   if(finite(v.speed)&&v.speed>=0){
    a.top=Math.max(a.top||0,v.speed)
    if(p&&finite(p.speed)&&p.speed>=0){
     a.sampled+=dt;a.km+=(p.speed+v.speed)*dt/7200
     if(p.speed>0)a.drive+=dt
     else a.idle+=dt
    }
   }
   if(p&&finite(p.engineLoad)&&finite(v.engineLoad)){
    a.loadTime=true;if(p.engineLoad>=90)a.hard+=dt
   }
   if(p?.zone){
    const z=JSON.stringify([p.site||'',p.zone]);a.zones[z]=(a.zones[z]||0)+dt
   }
   if(arrived){
    const duration=(time-this.trip.start)/1000
    a.cycles++;a.cycleSeconds+=duration;a.lastCycle=duration
    a.history=[...(a.history||[]),[c.loading,c.dumping,duration,time]].slice(-100)
   }
   if(emptied){
    a.tonnes=(a.tonnes||0)+this.trip.mass;a.loads=(a.loads||0)+1
    if(typeof this.trip.material==='string'&&this.trip.material){
     const k=JSON.stringify(this.trip.material)
     a.materials??={};a.materials[k]=(a.materials[k]||0)+this.trip.mass
    }
   }
  }
  if(arrived)this.trip.counted=true
  if(emptied||this.trip?.counted&&!dumping)this.trip=null
  if(loading&&!this.trip)this.trip={start:time,mass:v.payloadTonnes,material:v.material}
  this.prev={time,v:{...v}}
  for(const [label,x,limit] of [['Speed',v.speed,c.speed],['Zone speed',v.zone===c.zone?v.speed:null,c.zoneSpeed],['Slope',v.incline,c.incline],['Lean',v.roll,c.roll]]){
   if(!finite(x)||!finite(limit)||limit<=0||Math.abs(x)<limit*.95)this.active.delete(label)
   else if(Math.abs(x)>limit)this.active.add(label)
  }
  return [...this.active]
 }
}
function describe(a){
 const n=x=>+x.toFixed(2),out={'Session time':n(a.seconds)+' s'}
 if(a.top!=null)out['Top speed']=n(a.top)+' km/h'
 if(a.sampled)Object.assign(out,{'Driving':n(a.drive)+' s','Idle (stationary)':n(a.idle)+' s','Average speed':n(a.km*3600/a.sampled)+' km/h','Distance':a.km.toFixed(3)+' km','Moving':n(100*a.drive/a.sampled)+'%'})
 if(a.loadTime)out['Engine at 90% or more']=n(a.hard)+' s'
 for(const [k,t] of Object.entries(a.zones))out['Zone · '+JSON.parse(k).filter(Boolean).join(' / ')]=n(t)+' s'
 if(a.cycles)Object.assign(out,{'Zone trips':a.cycles,'Last trip':n(a.lastCycle)+' s','Mean trip':n(a.cycleSeconds/a.cycles)+' s'})
 if(a.loads){
  out.Loads=a.loads;out.Delivered=n(a.tonnes)+' t'
  if(a.seconds)out['Delivery rate']=n(a.tonnes*3600/a.seconds)+' t/h'
  for(const [k,t] of Object.entries(a.materials||{}))out['Material · '+JSON.parse(k)]=n(t)+' t'
 }
 return out
}
globalThis.GravelStats={Tracker,describe,fresh}
})()

;
// Angles in degrees, distances in metres. Columns of R are body axes.
(()=>{
const I=[[1,0,0],[0,1,0],[0,0,1]], O=[0,0,0], deg=180/Math.PI
const dot=(a,b)=>a[0]*b[0]+a[1]*b[1]+a[2]*b[2], norm=a=>Math.sqrt(dot(a,a)),
 add=(a,b,k=1)=>a.map((x,i)=>x+k*b[i]), sub=(a,b)=>add(a,b,-1),
 cross=([x,y,z],[a,b,c])=>[y*c-z*b,z*a-x*c,x*b-y*a],
 unit=a=>a.map(x=>x/norm(a)), local=(r,x)=>r.map(y=>dot(y,x)),
 rotate=(r,x)=>I.map((_,i)=>r.reduce((s,c,j)=>s+c[i]*x[j],0)),
 rel=(a,b)=>({p:local(a.r,sub(b.p,a.p)),r:b.r.map(v=>local(a.r,v))})
function parse(line){
 const f=line.trim().split('\t'), ms=+f[1]
 if(f[0]!=='t'||!/^\d+$/.test(f[1])||!Number.isSafeInteger(ms)||f.length<3||f.length>26)return
 const parts=[]
 for(const s of f.slice(2)){
  const a=s.trim().split(/ +/)
  if(a.length!==(parts.length?12:3)||a.some(x=>! /^-?\d{1,8}$/.test(x)))return
  const v=a.map(x=>x/1000)
  if(!parts.length){
   if(Math.abs(norm(v)-1)>.005)return
   parts.push({p:O,r:I,up:v})
  }else{
   const p=v.slice(0,3),r=[3,6,9].map(i=>v.slice(i,i+3))
   if(norm(p)>500||r.some(x=>Math.abs(norm(x)-1)>.004)||Math.abs(dot(r[0],r[1]))>.004||norm(sub(cross(...r),r[2]))>.006)return
   const x=unit(r[0]),z=unit(cross(...r))
   parts.push({p,r:[x,cross(z,x),z]})
  }
 }
 return {ms,parts}
}
function recording(data){
 let name,n,group=0,rows=[],bad=0,last=-1
 for(const l of data.split(/\r?\n/)){
  if(!l||l.startsWith('#')||l.startsWith('e\t'))continue
  if(l.startsWith('vehicle\t')){
   const f=l.split('\t');name=f[1];n=+f[2];group++;last=-1
   if(!name||f.length!==3||!Number.isInteger(n)||n<1||n>24){n=0;bad++}
   continue
  }
  const a=parse(l)
  if(!a||a.parts.length!==n||a.ms<=last){bad++;group++;continue}
  rows.push({...a,name,group});last=a.ms
 }
 return {rows,bad}
}
// Fit one screw-free revolute or prismatic DOF. Reject inconsistent pairs permanently.
function fit(e,b){
 if(e.bad)return
 if(!e.base){e.base=b;e.history=[];e.min=e.max=e.prev=0;return}
 const a=e.base,d=sub(b.p,a.p)
 const v=a.r.reduce((s,x,i)=>add(s,cross(x,b.r[i]),.5),O)
 const cos=(a.r.reduce((s,x,i)=>s+dot(x,b.r[i]),0)-1)/2
 const t=Math.atan2(norm(v),cos),h=e.history
 if(norm(d)>.02||t>.015)e.moved=true
 if(!e.axis){
  if(!h.length||norm(sub(h.at(-1).d,d))>.008||norm(sub(h.at(-1).v,v))>.01)h.push({d,v,cos})
  if(h.length<6)return
  if(t>.21&&norm(v)>.08){
   e.axis=unit(v);e.kind='turn'
   // d = (I - R)(pivot - first origin). Choose the point nearest that origin.
   e.pivot=add(a.p,add(d,cross(e.axis,d),norm(v)/(1-cos)),.5)
  }else if(norm(d)>.12&&t<.004){e.axis=unit(d);e.kind='slide'}
  else {if(h.length>96)e.bad=true;return}
 }else h.push({d,v,cos})
 for(const s of h){
  const u=e.axis,sin=dot(u,s.v)
  let value
  if(e.kind==='slide'){
   value=dot(s.d,u)
   if(norm(add(s.d,u,-value))>.012||norm(s.v)>.006||s.cos<.99995)e.bad=true
  }else{
   const r=sub(e.pivot,a.p)
   const expected=add(add(O,r,1-s.cos),cross(u,r),-sin)
   if(norm(sub(expected,s.d))>.025+.003*norm(r)||norm(add(s.v,u,-sin))>.012)e.bad=true
   value=Math.atan2(sin,s.cos)*deg
   value+=360*Math.round((e.prev-value)/360)
  }
  e.prev=value;e.min=Math.min(e.min,value);e.max=Math.max(e.max,value)
 }
 h.length=0
 return !e.bad
}
class Solver{
 reset(){this.key=null}
 push(frame){
  if(!frame||frame.paused){this.reset();return {state:'learning',joints:[]}}
  const {parts:p,name,ms,group}=frame,key=JSON.stringify([name,group,p.length])
  if(key!==this.key||ms<this.ms||ms-this.ms>2500){this.edges=[];this.key=key}
  this.ms=ms
  const out={parts:p,joints:[],state:'learning'}
  if(/^hauler_l30d(?:_\d+)?$/.test(name.replace(/^delivered_/,''))&&p.length===3){
   const [,a,b]=p,z=a.r[2]
   out.bed=Math.atan2(dot(b.r[2],a.r[1]),dot(b.r[2],z))*deg
   out.articulate=Math.atan2(z[0],z[2])*deg
   out.state='measured'
  }
  const adj=p.map(()=>[])
  for(let i=0;i<p.length;i++)for(let j=i+1;j<p.length;j++){
   const e=this.edges[24*i+j]??={}
   if(!e.bad&&fit(e,rel(p[i],p[j]))){adj[i].push([j,e]);adj[j].push([i,e])}
  }
  // Root at body zero. Only bridges have an unambiguous direction.
  const seen=[],low=[]
  let clock=0
  function visit(i,parent){
   seen[i]=low[i]=++clock
   for(const [j,e] of adj[i]){
    if(j===parent)continue
    if(seen[j]){low[i]=Math.min(low[i],seen[j]);continue}
    visit(j,i);low[i]=Math.min(low[i],low[j])
    if(low[j]<=seen[i])continue
    const rev=i>j,axis=rev?local(e.base.r,e.axis).map(x=>-x):e.axis
    const pivot=e.pivot&&(rev?local(e.base.r,sub(e.pivot,e.base.p)):e.pivot)
    out.joints.push({parent:i,part:j,kind:e.kind,axis,pivot,point:pivot&&add(p[i].p,rotate(p[i].r,pivot)),value:e.prev,min:e.min,max:e.max})
   }
  }
  // A rigid pair could be either parent. Do not assign its neighbours yet.
  if(this.edges.every(e=>e.moved))visit(0,-1)
  if(out.joints.length===p.length-1&&p.length>1&&out.state==='learning')out.state='inferred'
  return out
 }
}
globalThis.GravelSolver={parse,recording,Solver}
})();
/* Project Gravel | independent canvas studies. Local joint angles in degrees.
   Axis rows: minimum, maximum, parked, seconds out, seconds back, caption.
   Drawing coordinates in 540 x 340 units. +x forward, +y down. */
(function(){
'use strict';
const rigs={
 'articulated-dump-truck':{name:'Hauler',root:[61,222],base:[117,230],pin:[154,-12],joint:[448,92],axes:{
 bed:[0,65,0,6.5,6.5,'Tip body'],articulate:[-44.7,44.5,0,2,2,'Steer']}},
 excavator:{name:'Excavator',root:[145,208],length:158,stick:104,base:[163,219],pin:[75,-22],elbowBase:[82,-32],ear:[-20,-9],curlBase:[35,-8],curlPin:[15,-17],joint:[450,88],face:[458,230],axes:{
 boom:[null,null,30,null,null,'Boom'],arm:[null,null,105,null,null,'Stick bend'],bucketAngle:[null,null,0,null,null,'Bucket curl'],rotation:[null,null,0,null,null,'Swing'],tilt:[null,null,0,null,null,'Tool tilt']}},
 bulldozer:{name:'Dozer',root:[159,240],length:193,base:[270,172],pin:[161,-5],joint:[455,93],face:[458,230],axes:{
 bladeLift:[null,null,-4,null,null,'Blade lift'],bladeAngle:[null,null,0,null,null,'Blade yaw'],tilt:[null,null,0,null,null,'Edge tilt']}},
 'wheel-loader':{name:'Loader',root:[225,178],length:130,base:[213,232],pin:[77,0],curlBase:[40,-6],curlPin:[6,-27],joint:[455,96],axes:{
 liftAngle:[null,null,-34,null,null,'Lift arms'],bucketAngle:[null,null,0,null,null,'Bucket roll'],articulate:[null,null,0,null,null,'Steer']}},
 'hooklift-truck':{name:'Hooklift',root:[54,222],base:[107,231],pin:[115,-6],joint:[452,87],axes:{
 bed:[null,null,0,null,null,'Tip frame'],hookSlide:[null,null,0,null,null,'Hook slide · %'],steering:[null,null,0,null,null,'Steer']}},
 'road-roller':{name:'Roller',root:[309,223],joint:[455,99],axes:{
 drumAngle:[null,null,0,null,null,'Drum phase'],articulate:[null,null,0,null,null,'Steer']}},
 'pickup-truck':{name:'Pickup',root:[328,250],rear:[96,250],joint:[451,90],axes:{
 steering:[null,null,0,null,null,'Steer'],wheelAngle:[null,null,0,null,null,'Wheel phase']}}
};
const rad=Math.PI/180, states=new WeakMap(), Y='#ffbe00',O='#e58c00',K='#101218',D='#30353d',G='#868e97',W='#fff6db',S='#525963';
function draw(c,w,h,id,values){
 if(!c||!(w>0&&h>0))return;
 const r=Object.hasOwn(rigs,id)?rigs[id]:null;
 c.clearRect(0,0,w,h);if(!r)return;
 const v={...values},a={},has={},now=performance.now();
 let old=states.get(c);if(!old||old.id!==id)states.set(c,old={id,data:{}});
 for(const [k,[lo,hi,park]] of Object.entries(r.axes)){
  let t=v[k],p=old.data[k];has[k]=Number.isFinite(t);
  if(!has[k]){delete old.data[k];a[k]=park;continue}
  const wrap=k==='rotation'||k==='wheelAngle'||k==='drumAngle';
  if(!p||now-p.last>300)p=old.data[k]={to:t,from:t,start:now};
  const sample=()=>p.from+(p.to-p.from)*Math.min(1,(now-p.start)/90);
  if(p.to!==t){
   let f=sample();if(wrap)f=t+(((f-t)%360+540)%360-180);
   p.from=f;p.start=now;p.to=t;
  }
  p.last=now;a[k]=sample();
 }
 const col=k=>has[k]?Y:G, P=(p,d,x,y=0)=>[p[0]+x*Math.cos(d*rad)-y*Math.sin(d*rad),p[1]+x*Math.sin(d*rad)+y*Math.cos(d*rad)];
 function at(p,d,fn){c.save();c.translate(...p);c.rotate(d*rad);fn();c.restore()}
 function paint(f,e=K,n=3){if(f){c.fillStyle=f;c.fill()}if(n){c.lineWidth=n;c.strokeStyle=e;c.stroke()}}
 function poly(f,...l){c.beginPath();for(let i=0;i<l.length;i+=2)c.lineTo(l[i],l[i+1]);c.closePath();paint(f)}
 function box(x,y,b,h,f,e=K,n=2){c.beginPath();c.rect(x,y,b,h);paint(f,e,n)}
 function disk(p,b,f,e=K,n=2){c.beginPath();c.arc(...p,b,0,7);paint(f,e,n)}
 function bar(p,q,n,f){c.beginPath();c.moveTo(...p);c.lineTo(...q);paint(null,f,n)}
 function pin(p){disk(p,6,S);disk(p,2,W,K,0)}
 function ram(p,q,f){
  let m=p.map((x,i)=>x+(q[i]-x)*.51);
  bar(p,q,9,K);bar(p,q,5,W);bar(p,m,14,K);bar(p,m,9,f);pin(p);pin(q)
 }
 function tyre(p,b,k){
  at(p,k?a[k]:0,()=>{
   disk([0,0],b,K,S,3);
   for(let i=0;i<18;i++)at([0,0],i*20,()=>box(-3,-b,7,b*.22,D,K,0));
   disk([0,0],b*.57,k?col(k):S);disk([0,0],b*.39,D);
   for(let i=0;i<6;i++)disk(P([0,0],i*60,b*.28),1.8,W,K,0);
   pin([0,0]);if(k)box(-3,-b+3,6,10,col(k),K,0)
  })
 }
 function cab(x,y,z=1){
  at([x,y],0,()=>{c.scale(z,z);
   poly(Y,0,0,6,-78,61,-78,82,-23,82,0);
   poly(D,9,-27,13,-71,54,-71,69,-27);
   poly(S,14,-32,39,-70,53,-70,31,-32);
   bar([31,-71],[31,-27],4,K);box(-1,-84,67,7,D);
   box(11,-19,13,4,K);box(69,-16,12,8,W);
   box(11,-92,10,8,O)
  })
 }
 function vents(x,y){for(let i=0;i<5;i++)box(x,y+6*i,32,3,K,K,0)}
 function tracks(x,y,b){
  bar([x,y],[x+b,y],54,K);bar([x,y],[x+b,y],48,S);bar([x,y],[x+b,y],38,K);
  for(let i=0;i<=6;i++){let p=[x+i*b/6,y];disk(p,i%6?11:17,D,G);pin(p)}
  for(let i=0;i<b;i+=13)for(let j of [-26,22])box(x+i,y+j,9,4,G,K,0)
 }
 const A=r.root;
 c.save();let z=Math.min(w/540,h/340);c.translate((w-540*z)/2,(h-340*z)/2);c.scale(z,z);c.lineJoin=c.lineCap='round';
 c.save();if(id==="articulated-dump-truck"){c.translate(39,34);c.scale(.895,.895)}if(id==="excavator"){c.translate(4,26);c.scale(.91,.91)}
 bar([20,288],[id==="wheel-loader"||id==="bulldozer"?300:405,288],2,S);
 for(let x=28;x<(id==="wheel-loader"||id==="bulldozer"?300:405);x+=14)bar([x,294],[x-5,299],2,D);
 if(id==='articulated-dump-truck'||id==='hooklift-truck'){
  const hook=!!r.axes.hookSlide,d=-a.bed,b=col('bed');
  box(42,222,349,22,D);box(214,236,54,24,S);
  cab(280,221,1.05);
  if(!hook){poly(Y,331,182,385,182,402,196,402,225,336,225);vents(360,190)}
  else {box(276,212,95,17,Y);box(356,193,14,9,W)}
  for(let x of [94,176,332])tyre([x,hook?254:249],hook?33:38);
  at(A,d,()=>{
   if(!hook){
    poly(b,-32,-66,191,-66,211,-77,217,-66,200,-59,186,0,0,0);
    for(let i=0;i<5;i++)poly(has.bed?O:S,3+36*i,-52,30+36*i,-52,39+36*i,-12,14+36*i,-12);
    bar([-30,-64],[190,-64],5,has.bed?W:G);
   }else{
    box(-14,-16,132,16,b);box(112,-16,95-.68*a.hookSlide,16,col("hookSlide"));disk([0,-8],10,S);
    let x=207-.68*a.hookSlide;
    poly(col('hookSlide'),x-85,-13,x-85,-25,x-19,-25,x-19,-87,x-34,-87,x-37,-100,x-31,-105,x-28,-97,x,-97,x,-13);
    ram([16,-21],[x-71,-21],col('hookSlide'))
   }
  });
  ram(r.base,P(A,d,...r.pin),b);pin(A)
 }
 if(id==='excavator'){
  tracks(46,260,136);box(74,218,87,17,S);cab(79,201,.81);
  poly(Y,18,183,32,168,79,168,79,194,161,194,170,220,26,220);vents(36,178);
  const d=-a.boom,e=d+a.arm,f=e+a.bucketAngle,B=P(A,d,r.length),C=P(B,e,r.stick);
  at(A,d,()=>{poly(col('boom'),-9,-5,60,-39,88,-39,r.length+7,-8,r.length+6,8,73,-13,6,11);
   bar([66,-29],[137,-9],3,D)});
  at(B,e,()=>poly(col('arm'),-27,-15,17,-12,r.stick+6,-6,r.stick+6,6,0,12,-27,0));
  at(C,f,()=>{poly(col('bucketAngle'),-7,-6,9,-19,32,-15,40,-4,40,24,29,32,31,15,13,11,0,7);
   bar([38,4],[38,21],4,D)});
  ram(r.base,P(A,d,...r.pin),col('boom'));
  ram(P(A,d,...r.elbowBase),P(B,e,...r.ear),col('arm'));
  ram(P(B,e,...r.curlBase),P(C,f,...r.curlPin),col('bucketAngle'));
  [A,B,C].forEach(pin)
 }
 if(id==='wheel-loader'){
  cab(111,185);poly(Y,27,163,46,145,108,145,118,180,203,180,225,205,266,205,266,236,51,236,27,217);
  vents(49,156);box(134,194,45,40,S);bar([143,207],[169,207],4,W);
  tyre([86,243],44);tyre([250,243],44);
  const d=-a.liftAngle,B=P(A,d,r.length),f=-a.bucketAngle;
  at(A,d,()=>poly(col('liftAngle'),-9,-10,67,-23,136,-6,133,9,69,1,-7,12));
  at(B,f,()=>{poly(col('bucketAngle'),-6,2,0,-37,16,-42,31,8,75,23,69,31,8,30,-6,14);
   bar([13,23],[58,25],4,D)});
  ram(r.base,P(A,d,...r.pin),col('liftAngle'));
  ram(P(A,d,...r.curlBase),P(B,f,...r.curlPin),col('bucketAngle'));pin(A);pin(B)
 }
 if(id==='bulldozer'){
  cab(89,184,1.12);box(194,117,11,48,D);
  poly(Y,43,151,82,151,88,179,173,179,188,149,270,149,290,168,290,220,43,220);
  vents(227,161);box(41,206,245,24,D);tracks(64,260,190);
  let d=-a.bladeLift,B=P(A,d,r.length);
  at(A,d,()=>poly(col('bladeLift'),-7,-8,193,-10,193,10,-7,8));
  at(B,d,()=>{poly(col('bladeLift'),-9,-28,17,-55,29,-53,19,-15,22,11,42,30,40,34,-8,31);bar([1,26],[35,29],6,D)});
  ram(r.base,P(A,d,...r.pin),col('bladeLift'));pin(A);pin(B)
 }
 if(id==='road-roller'){
  cab(121,178,1.12);poly(Y,32,165,53,141,116,141,129,174,214,174,214,224,34,224);vents(55,156);
  box(175,202,115,28,S);tyre([92,235],52);
  at(A,a.drumAngle,()=>{disk([0,0],64,S,G,4);disk([0,0],54,D);disk([0,0],43,col('drumAngle'));
   for(let i=0;i<6;i++)disk(P([0,0],i*60,34),5,K);
   box(-4,-61,8,18,col('drumAngle'))});
  poly(D,201,190,227,190,257,208,321,208,327,236,212,236);pin(A)
 }
 if(id==='pickup-truck'){
  poly(Y,23,179,149,179,161,125,235,125,282,174,373,181,397,195,397,243,25,243);
  poly(D,159,175,169,133,230,133,267,175);bar([190,133],[190,175],6,K);
  bar([25,179],[144,179],6,S);box(139,184,5,51,K);box(159,189,20,5,K);
  box(371,194,25,11,W);box(22,190,10,18,'#ed583c');box(16,227,389,16,D);
  for(let p of [r.rear,A])tyre(p,37,'wheelAngle')
 }
 c.restore();
 // Plan views share joint centres with their moving outlines.
 function inset(p,title,fn){
  at(p,0,()=>{disk([0,0],57,null,S,1.5);
   c.font='bold 13px Arial';c.fillStyle=W;c.textAlign='center';c.fillText(title,0,-65);fn()})
 }
 inset(r.joint,id==='excavator'?'SWING':id==='bulldozer'?'BLADE':'STEERING',()=>{
  if(id==='excavator'){
   for(let y of [-19,9])box(-27,y,54,10,S);
   at([0,0],a.rotation,()=>{box(-25,-13,40,26,col('rotation'));box(1,-5,48,10,col('rotation'))})
  }else if(id==='bulldozer'){
   box(-44,-22,51,44,S);box(0,-5,31,10,D);at([28,0],a.bladeAngle,()=>box(-5,-37,10,74,col('bladeAngle')));pin([28,0]);return
  }else if(r.axes.steering){
   box(-43,-16,85,32,D);box(15,-13,21,26,S);
   for(let y of [-20,20]){box(-36,y-5,18,10,S);at([27,y],a.steering,()=>box(-12,-5,24,10,col('steering')))}
   return
  }else{
   box(-48,-17,39,34,S);bar([-16,0],[0,0],8,D);
   at([0,0],a.articulate,()=>{bar([0,0],[17,0],8,G);box(10,-17,36,34,col('articulate'));box(20,-12,12,24,D)})
  }pin([0,0])
 });
 if(r.face)inset(r.face,'FRONT',()=>at([0,0],a.tilt,()=>{box(-42,-13,84,26,col('tilt'));bar([-39,8],[39,8],3,K);pin([0,0])}));
 c.restore();
}
function plot(c,w,h,v){
 const p=v?.parts||[],links=v?.joints||[]
 if(!p.length)return
 c.save()
 const scale=Math.min(w*.43,h*.19)/Math.max(1,...p.flatMap(a=>a.p.map(Math.abs)),...links.flatMap(a=>a.point?.map(Math.abs)||[]))
 for(const i of [1,0]){
  const xy=q=>[w/2+q[2]*scale,h*(i?.27:.77)-q[i]*scale]
  c.fillStyle='#939ca8';c.font='bold 12px sans-serif';c.fillText(i?'SIDE':'TOP',10,i?18:h/2+18)
  for(const a of links){
   c.strokeStyle='#ffbc00';c.lineWidth=2;c.beginPath();c.moveTo(...xy(p[a.parent].p))
   if(a.point)c.lineTo(...xy(a.point))
   c.lineTo(...xy(p[a.part].p));c.stroke()
   if(a.point){c.beginPath();c.arc(...xy(a.point),6,0,7);c.stroke()}
  }
  p.forEach(({p:q,r},j)=>{
   const [x,y]=xy(q)
   c.fillStyle=c.strokeStyle='#ced5db';c.beginPath();c.arc(x,y,4,0,7);c.fill()
   c.beginPath();c.moveTo(x,y);c.lineTo(x+r[2][2]*17,y-r[2][i]*17);c.stroke();c.fillText(String(j),x+6,y-7)
  })
 }
 c.restore()
}
const sessions=new WeakMap()
/* The game's own joint angles, where the mod sends them, go before angles worked out from the parts.
   Excavator: the game adds its three as  -boom + stick + bucket,  the same sum as the drawing. */
const joints={'articulated-dump-truck':{bed:'bedAngle'},'hooklift-truck':{bed:'bedAngle'},excavator:{boom:'boomAngle',arm:'stickAngle',bucketAngle:'bucketTurn',rotation:'slewAngle'},bulldozer:{bladeLift:'bladeLift',bladeAngle:'bladeTurn',tilt:'bladeTilt'},'wheel-loader':{liftAngle:'armAngle',articulate:'bend'}}
function fromGame(id,values,v){
 const map=Object.hasOwn(joints,id)?joints[id]:{},found={}
 for(const [k,from] of Object.entries(map))if(Number.isFinite(values[from]))found[k]=values[from]
 if(id==='wheel-loader'&&Number.isFinite(values.bucketTurn)&&Number.isFinite(values.armAngle))found.bucketAngle=values.armAngle+values.bucketTurn
 return Object.keys(found).length?{...v,...found}:v
}
const moves=(id,values)=>Object.hasOwn(joints,id)&&Object.values(joints[id]).some(k=>Number.isFinite(values[k]))
function display(c,w,h,id,values={}){
 let v=values
 if(values.pose){
  const {name,group,line}=values.pose
  let s=sessions.get(c)
  if(!s||s.group!==group||s.name!==name){
   s={group,name,solver:new GravelSolver.Solver()};sessions.set(c,s);states.delete(c)
  }
  const frame=GravelSolver.parse(line)
  if(!frame){c.clearRect(0,0,w,h);sessions.delete(c);return}
  if(s.line!==line){s.line=line;s.result=s.solver.push({...frame,name,group})}
  v=s.result
 }else sessions.delete(c)
 v=fromGame(id,values,v)
 if(!Object.hasOwn(rigs,id)){c.clearRect(0,0,w,h);plot(c,w,h,v);return}
 if(v.parts?.length>1&&!moves(id,values)&&v.bed==null&&w>=320){
  c.clearRect(0,0,w,h);draw(c,w*.64,h,id,v)
  c.save();c.translate(w*.64,0);plot(c,w*.36,h,v);c.restore()
 }else draw(c,w,h,id,v)
}
window.GravelMachines={draw:display,moves,rigs,plot,reset(c){sessions.delete(c);states.delete(c)}}
})();
