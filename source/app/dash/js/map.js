// The live map beside the readings: the host's own site, or what the host shares with a guest. It only shows; nothing can be sent.
(()=>{
const box=$('mapbox'),cv=$('map'),c=cv.getContext('2d'),shades={yellow:'#ffcb02',green:'#4db85c',blue:'#4a90e2',orange:'#f59a1b',red:'#e8553e'}
let data={state:'off',zones:[],people:[],cars:[]},view={x:0,z:0,k:1},fitted='',pic=null,picNo='',timer=0,grab=null,asked=false
let forced=null      // a design decides itself where the map is
const on=()=>forced??!!storage('map'),big=()=>!!storage('mapBig'),follow=()=>storage('mapFollow')!==false
const why={none:'Get the Crew Sync mod in the app to see the host’s map',ask:'Plain map. Click SYNC in the app. The host has to allow it first',waiting:'Plain map. Waiting for the host to let you in',refused:'Plain map. The host does not share with you right now',closed:'Plain map. The host has not switched sharing on',searching:'Plain map. Looking for the host'}
function me(){                                            // ten times a second from the readings, else once a second with the map
 const p=typeof values.position==='string'?values.position.split(',').map(Number):null
 if(p&&p.length===2&&p.every(Number.isFinite))return p
 const m=data.people.find(p=>p.me);return m?[m.x,m.z]:data.me||null
}
// the picture may be turned: the map is shown the way the picture lies, so that it is straight
const turn=()=>data.pic?{c:Math.cos(data.pic.turn),s:Math.sin(data.pic.turn),f:data.pic.mir?-1:1}:{c:1,s:0,f:1}
function at(x,z){const t=turn(),q=x-view.x,r=z-view.z;return[cv.clientWidth/2+(q*t.c+r*t.s)*view.k,cv.clientHeight/2+(r*t.c-q*t.s)*t.f*view.k]}
function ground(u,v){const t=turn(),a=(u-cv.clientWidth/2)/view.k,b=(v-cv.clientHeight/2)/view.k*t.f;return[view.x+a*t.c-b*t.s,view.z+a*t.s+b*t.c]}
function fit(){
 const l=[],t=turn(),add=(x,z,r=0,q=r)=>{const u=x*t.c+z*t.s,v=(z*t.c-x*t.s)*t.f;l.push([u-r,v-q],[u+r,v+q])}
 if(data.pic)add(data.pic.cx,data.pic.cz,data.pic.w*data.pic.size/2,data.pic.h*data.pic.size/2)
 else{for(const z of data.zones)add(z.x,z.z,z.r);for(const p of [...data.people,...data.cars])add(p.x,p.z,20);const m=me();if(m)add(m[0],m[1],60)}
 if(!l.length)add(0,0,150)
 const u0=Math.min(...l.map(p=>p[0])),u1=Math.max(...l.map(p=>p[0])),v0=Math.min(...l.map(p=>p[1])),v1=Math.max(...l.map(p=>p[1])),u=(u0+u1)/2,v=(v0+v1)/2*t.f
 view={x:u*t.c-v*t.s,z:u*t.s+v*t.c,k:Math.max(.02,Math.min(12,.92*Math.min(cv.clientWidth/Math.max(60,u1-u0),cv.clientHeight/Math.max(60,v1-v0))))}
}
function label(t,x,y,col,used){
 c.font='bold 13px Arial';const w=Math.min(230,c.measureText(t).width+14)
 for(const [dx,dy] of [[14,-11],[-w-14,-11],[-w/2,-36],[-w/2,14]]){
  const r=[x+dx,y+dy,w,22];if(used.some(q=>r[0]<q[0]+q[2]&&q[0]<r[0]+r[2]&&r[1]<q[1]+q[3]&&q[1]<r[1]+r[3]))continue
  used.push(r);c.fillStyle='#0d0f13e0';c.fillRect(...r);c.strokeStyle=col;c.lineWidth=1;c.strokeRect(...r);c.fillStyle='#f6f7f8';c.textAlign='left';c.textBaseline='middle';c.fillText(t,r[0]+7,r[1]+11.5,w-14);return
 }
}
function paint(){
 if(box.hidden||document.hidden)return
 const w=cv.clientWidth,h=cv.clientHeight,k=Math.min(2,devicePixelRatio);if(!w||!h)return
 if(cv.width!==Math.round(w*k)||cv.height!==Math.round(h*k)){cv.width=Math.round(w*k);cv.height=Math.round(h*k)}
 const key=data.state+'|'+data.site+'|'+!!data.pic;if(key!==fitted){fitted=key;fit()}
 const m=me();if(m&&follow()&&!grab){view.x=m[0];view.z=m[1]}
 c.setTransform(k,0,0,k,0,0);c.fillStyle='#0d0f13';c.fillRect(0,0,w,h)
 let step=Math.pow(10,Math.floor(Math.log10(100/view.k)));if(step*view.k<20)step*=5;else if(step*view.k<45)step*=2
 const reach=Math.hypot(w,h)/2/view.k;c.strokeStyle='#23272e';c.lineWidth=1;c.beginPath()
 for(let x=Math.ceil((view.x-reach)/step)*step;x<view.x+reach;x+=step){c.moveTo(...at(x,view.z-reach));c.lineTo(...at(x,view.z+reach))}
 for(let z=Math.ceil((view.z-reach)/step)*step;z<view.z+reach;z+=step){c.moveTo(...at(view.x-reach,z));c.lineTo(...at(view.x+reach,z))}
 c.stroke()
 if(data.pic&&pic){const [x,y]=at(data.pic.cx,data.pic.cz),s=data.pic.size*view.k;c.drawImage(pic,x-data.pic.w*s/2,y-data.pic.h*s/2,data.pic.w*s,data.pic.h*s)}
 const used=[],names=[]
 for(const z of data.zones){
  const col=shades[z.c]||shades.yellow,[x,y]=at(z.x,z.z);c.beginPath()
  if(z.p)z.p.forEach((p,i)=>c[i?'lineTo':'moveTo'](...at(p[0],p[1])));else c.arc(x,y,z.r*view.k,0,7)
  c.closePath();c.fillStyle=col+'33';c.fill();c.strokeStyle=col;c.lineWidth=2;c.stroke();names.push([z.n+(z.w===0?' · no spawning':z.w===1?' · light only':''),x,y,col])
 }
 for(const v of data.cars){const [x,y]=at(v.x,v.z);c.fillStyle='#0d0f13';c.strokeStyle='#f6f7f8';c.lineWidth=2;c.fillRect(x-6,y-6,12,12);c.strokeRect(x-6,y-6,12,12)}
 const dot=(x,y,mine)=>{c.beginPath();c.arc(x,y,mine?9:7,0,7);c.fillStyle=mine?'#ffcb02':'#f6f7f8';c.fill();c.strokeStyle='#0d0f13';c.lineWidth=2;c.stroke();used.push([x-9,y-9,18,18])}
 for(const p of data.people)if(!p.me){const [x,y]=at(p.x,p.z);dot(x,y);names.unshift([p.n+(p.car?' · '+p.car:''),x,y,'#a8b2c1'])}
 if(m){const [x,y]=at(...m);dot(x,y,true);names.unshift(['You',x,y,'#ffcb02'])}
 if(view.k>.25||names.length<14)for(const n of names)if(n[1]>-50&&n[1]<w+50&&n[2]>-20&&n[2]<h+20)label(...n,used)
}
function say(){
 $('mapname').textContent=data.site||'Live map'
 $('mapsay').textContent=preview?'Sample map':data.state==='synced'?'Synced with the host':data.state==='host'?'Your site':data.state==='basic'?why[data.why]||'Plain map. The host has to allow Crew Sync first':'Start Dirt Town to see the map'
 $('mapsay').className=data.state==='basic'?'plain':''
}
function take(d){
 data={zones:[],people:[],cars:[],...d};const no=data.pic?data.pic.no:''
 if(no!==picNo){picNo=no;pic=null;if(no&&!preview){const i=new Image;i.onload=()=>{if(picNo===no){pic=i;paint()}};i.src='../api/live-dash/map.jpg?'+encodeURIComponent(no)}}
 say();paint()
}
async function ask(){
 if(asked||box.hidden||document.hidden)return
 if(preview)return take({state:'host',site:'Sample site',me:[40,-10],zones:[{n:'Loading',c:'green',x:-90,z:-60,r:45,p:null,w:2},{n:'Tip area',c:'red',x:120,z:70,r:60,p:[[70,20],[180,35],[165,120],[80,110]],w:0},{n:'Parking',c:'blue',x:-60,z:95,r:30,p:null,w:1}],people:[{n:'You',x:40,z:-10,me:true,car:''},{n:'Player 2',x:-80,z:-45,car:'Excavator'}],cars:[{n:'Hauler',x:-55,z:92}]})
 asked=true;try{const r=await fetch('../api/live-dash/map');if(r.ok)take(await r.json())}catch{take({state:'off'})}finally{asked=false}
}
function layout(){
 const o=on();box.hidden=!o;if(forced!==null){$('mapme').classList.toggle('on',follow());if(o){ask();requestAnimationFrame(()=>{fitted='';paint()})}return}$('mapon').classList.toggle('on',o);$('split').className=o?big()?'big':'side':'';$('mapsmall').textContent=big()?'Bigger readings':'Bigger map';$('mapme').classList.toggle('on',follow())
 if(o){ask();requestAnimationFrame(()=>{fitted='';paint()})}
}
function zoom(by,u=cv.clientWidth/2,v=cv.clientHeight/2){const a=ground(u,v);view.k=Math.max(.02,Math.min(12,view.k*by));const b=ground(u,v);view.x+=a[0]-b[0];view.z+=a[1]-b[1];paint()}
window.mapHere=o=>{if(o===forced)return;forced=o;layout()}
window.mapMode=(o,b)=>{storage('map',o);storage('mapBig',b);layout()}      // phone.js
$('mapon').onclick=()=>{storage('map',!on());if(on()&&tab!=='home'){tab='home';render()}layout()}
$('mapsmall').onclick=()=>{storage('mapBig',!big());layout()}
$('mapme').onclick=()=>{storage('mapFollow',!follow());layout()}
$('mapfit').onclick=()=>{storage('mapFollow',false);layout()}
$('mapin').onclick=()=>zoom(1.3);$('mapout').onclick=()=>zoom(1/1.3)
cv.onwheel=e=>{e.preventDefault();zoom(Math.pow(1.0015,-e.deltaY),e.offsetX,e.offsetY)}
const fingers=new Map()      // two of them zoom, one moves the map
const pinch=()=>{const [a,b]=[...fingers.values()],r=cv.getBoundingClientRect();return[Math.hypot(a[0]-b[0],a[1]-b[1]),(a[0]+b[0])/2-r.left,(a[1]+b[1])/2-r.top]}
cv.onpointerdown=e=>{fingers.set(e.pointerId,[e.clientX,e.clientY]);grab=fingers.size===1?[e.clientX,e.clientY]:null;cv.setPointerCapture(e.pointerId)}
cv.onpointermove=e=>{if(fingers.size===2&&fingers.has(e.pointerId)){const old=pinch();fingers.set(e.pointerId,[e.clientX,e.clientY]);const now=pinch();if(old[0]>10&&now[0]>10)follow()?zoom(now[0]/old[0]):zoom(now[0]/old[0],now[1],now[2]);return}if(!grab)return;if(follow()&&Math.hypot(e.clientX-grab[0],e.clientY-grab[1])<5)return;if(follow()){storage('mapFollow',false);$('mapme').classList.remove('on')}const a=ground(0,0),b=ground(e.clientX-grab[0],e.clientY-grab[1]);view.x+=a[0]-b[0];view.z+=a[1]-b[1];grab=[e.clientX,e.clientY];paint()}
cv.onpointerup=cv.onpointercancel=e=>{fingers.delete(e.pointerId);const l=[...fingers.values()];grab=l.length===1?l[0].slice():null}
new ResizeObserver(paint).observe(cv);setInterval(ask,1000);setInterval(()=>{if(follow())paint()},100);document.addEventListener('visibilitychange',()=>{if(!document.hidden)ask()})
layout()
})()
