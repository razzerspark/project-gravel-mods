(() => {
'use strict';
const {fields:F,vehicles:V,byId}=window.GravelVehicles;
const $=id=>document.getElementById(id), el=(tag,cls,text)=>{const n=document.createElement(tag);if(cls)n.className=cls;if(text!==undefined)n.textContent=text;return n;};
const screen=$('screen'), preview=window.GRAVEL_STANDALONE===true||location.pathname.endsWith('preview.html')||new URLSearchParams(location.search).get('preview')==='1';
let current=null,renderKey='',widgets=[],canvases=[],mock={},mockType='excavator',mockWarnings=[],mockState='active',resizeObserver,adapter,animatedValues={},animationFrom={},animationStart=0,animationUntil=0;
const reduce=matchMedia('(prefers-reduced-motion: reduce)').matches;
const base={rpm:1780,speed:11.8,fuel:72,temp:83,pressure:218,load:4.2,capacity:64,bucketAngle:18,boom:37,arm:52,depth:2.1,incline:3.2,tilt:5,lock:1,lift:2.2,articulate:9,material:'Gravel',transmission:'Automatic',gear:'D2',bed:0,roll:2,trip:36.8,brake:'Released',hauls:7,hauled:178,bladeHeight:12,bladeAngle:8,grade:2.1,trackSpeed:4.4,engineLoad:68,crossSlope:2.1,steering:8,attachment:'Bucket',attachmentAngle:12,compaction:75,vibration:'On',drum:32,coverage:540,tow:1.1,pto:'Disengaged',consumption:14.2,extension:8.1,hook:5.5,outrigger:'Deployed',rotation:25,stability:82,steerMode:'2-wheel',throttle:55,site:'Example site',position:'62, 18',zone:'Crusher area',zoneRule:'No guest spawning'};
const isnum=v=>typeof v==='number'&&Number.isFinite(v), get=k=>current?.values?.[k], clamp=(v,a,b)=>Math.min(b,Math.max(a,v));
const fmt=(k,v)=>{if(v===undefined||v===null||v==='')return '—';if(k==='lock')return v===1||v===true?'LOCKED':v===0||v===false?'UNLOCKED':'UNKNOWN';if(isnum(v))return v.toLocaleString('en-GB',{maximumFractionDigits:F[k].step<1?1:0});return String(v);};
const pct=(k,v)=>isnum(v)?clamp((v-F[k].min)/(F[k].max-F[k].min||1),0,1)*100:0;
function metric(k,parent){
 const m=el('div','metric'),label=el('div','metric-label',F[k].label),value=el('div','metric-value');m.append(label,value);parent.append(m);
 widgets.push(()=>{let v=get(k);value.textContent=fmt(k,v);value.classList.toggle('na',v===undefined||v===null);value.classList.toggle('unlocked',k==='lock'&&(v===0||v===false));if(v!==undefined&&v!==null&&F[k].unit){value.append(el('small','',F[k].unit));}if(v===undefined||v===null)value.setAttribute('aria-label','Unavailable');else value.removeAttribute('aria-label');});return m;
}
function bar(k,parent,showMetric=true){
 const row=el('div','bar-row');if(showMetric)metric(k,row);const track=el('div','bar-track'),fill=el('div','bar-fill'),scale=el('div','bar-scale');track.append(fill);scale.append(el('span','',String(F[k].min)),el('span','',F[k].max+' '+F[k].unit));row.append(track,scale);parent.append(row);
 widgets.push(()=>{const v=get(k);fill.style.width=pct(k,v)+'%';fill.classList.toggle('na',!isnum(v));if(k==='stability'||k==='fuel')fill.style.background=isnum(v)&&v<20?'var(--red)':isnum(v)&&v<40?'var(--amber)':'';else if(k==='capacity')fill.style.background=isnum(v)&&v>100?'var(--red)':isnum(v)&&v>85?'var(--amber)':'';});
}
function vertical(k,parent){const block=el('div','v-gauge'),track=el('div','v-track'),fill=el('div','v-fill');track.append(fill);block.append(track);metric(k,block);parent.append(block);widgets.push(()=>{const v=get(k);fill.style.height=pct(k,v)+'%';fill.style.background=k==='fuel'&&v<20||k==='temp'&&v>115?'var(--red)':'';});}
const css=(k)=>getComputedStyle(document.body).getPropertyValue(k).trim();
function canvas(parent,cls,label,draw){const c=el('canvas',cls);c.setAttribute('role','img');c.setAttribute('aria-label',label);parent.append(c);canvases.push({c,draw});resizeObserver?.observe(c);return c;}
function drawAll(){const now=performance.now();const progress=animationUntil>now?Math.max(0,(now-animationStart)/(animationUntil-animationStart)):1;for(const [key,value] of Object.entries(current?.values||{})){animatedValues[key]=isnum(value)&&isnum(animationFrom[key])?animationFrom[key]+(value-animationFrom[key])*progress:value;}for(const {c,draw} of canvases){const w=c.clientWidth,h=c.clientHeight;if(!w||!h)continue;const dpr=Math.min(devicePixelRatio||1,2);if(c.width!==Math.round(w*dpr)||c.height!==Math.round(h*dpr)){c.width=Math.round(w*dpr);c.height=Math.round(h*dpr);}const ctx=c.getContext('2d');ctx.setTransform(dpr,0,0,dpr,0,0);ctx.clearRect(0,0,w,h);draw(ctx,w,h);}if(progress<1)schedule();}
let frame=0;function schedule(){if(!frame)frame=requestAnimationFrame(()=>{frame=0;drawAll();});}
resizeObserver=new ResizeObserver(schedule);
function dial(ctx,w,h,k){
 const field=F[k],v=get(k),accent=css('--accent'),text=css('--text'),muted=css('--muted'),line=css('--line'),cx=w/2,cy=h*.52,r=Math.min(w*.43,h*.43),a0=Math.PI*.76,a1=Math.PI*2.24,ang=a0+(a1-a0)*pct(k,v)/100;
 const arc=(start,end,color,width)=>{ctx.beginPath();ctx.strokeStyle=color;ctx.lineWidth=width;ctx.arc(cx,cy,r,start,end);ctx.stroke();};
 arc(a0,a1,line,Math.max(5,r*.085));if(isnum(v))arc(a0,ang,accent,Math.max(5,r*.085));
 ctx.lineWidth=1;for(let i=0;i<=20;i++){let a=a0+(a1-a0)*i/20,major=i%5===0;ctx.beginPath();ctx.strokeStyle=major?muted:line;ctx.moveTo(cx+Math.cos(a)*r*.77,cy+Math.sin(a)*r*.77);ctx.lineTo(cx+Math.cos(a)*r*.92,cy+Math.sin(a)*r*.92);ctx.stroke();}
 if(isnum(v)){ctx.beginPath();ctx.strokeStyle=accent;ctx.lineWidth=2.5;ctx.moveTo(cx+Math.cos(ang)*r*.58,cy+Math.sin(ang)*r*.58);ctx.lineTo(cx+Math.cos(ang)*r*.95,cy+Math.sin(ang)*r*.95);ctx.stroke();}
 ctx.textAlign='center';ctx.textBaseline='middle';ctx.fillStyle=text;ctx.font='900 '+Math.max(15,r*.45)+'px Arial';ctx.fillText(fmt(k,v),cx,cy);ctx.font='700 '+Math.max(9,r*.13)+'px Arial';ctx.fillStyle=muted;ctx.fillText(field.unit||field.label,cx,cy+r*.33);ctx.font='700 '+Math.max(8,r*.10)+'px Arial';ctx.fillText(String(field.min),cx-r*.62,cy+r*.71);ctx.fillText(String(field.max),cx+r*.62,cy+r*.71);
}
function inclination(ctx,w,h,keys){
 const k=keys[0],v=get(k),accent=css('--accent'),text=css('--text'),muted=css('--muted'),line=css('--line'),r=Math.min(w*.4,h*.30),cx=w/2,cy=h*.40;
 ctx.save();ctx.translate(cx,cy);ctx.strokeStyle=line;ctx.lineWidth=2;ctx.beginPath();ctx.arc(0,0,r,0,Math.PI*2);ctx.stroke();
 for(let i=-4;i<=4;i++){const a=i*Math.PI/12;ctx.beginPath();ctx.moveTo(Math.sin(a)*r*.80,-Math.cos(a)*r*.80);ctx.lineTo(Math.sin(a)*r,-Math.cos(a)*r);ctx.stroke();}
 ctx.strokeStyle=muted;ctx.setLineDash([4,4]);ctx.beginPath();ctx.moveTo(-r*1.1,0);ctx.lineTo(r*1.1,0);ctx.stroke();ctx.setLineDash([]);
 if(isnum(v)){let a=(F[k].unit==='%'?Math.atan(v/100):v*Math.PI/180);ctx.rotate(clamp(a,-.8,.8));ctx.strokeStyle=accent;ctx.lineWidth=4;ctx.beginPath();ctx.moveTo(-r*.8,0);ctx.lineTo(r*.8,0);ctx.stroke();ctx.fillStyle=accent;ctx.fillRect(-r*.22,-r*.13,r*.44,r*.26);}ctx.restore();
 ctx.fillStyle=text;ctx.font='900 '+Math.max(15,Math.min(w*.13,h*.18))+'px Arial';ctx.textAlign='center';ctx.fillText(fmt(k,v)+(isnum(v)?F[k].unit:''),cx,h*.86);if(keys[1]){ctx.fillStyle=muted;ctx.font='700 '+Math.max(9,h*.09)+'px Arial';ctx.fillText(F[keys[1]].label+' '+fmt(keys[1],get(keys[1]))+(isnum(get(keys[1]))?F[keys[1]].unit:''),cx,h*.98);}
}
function machine(ctx,w,h,id,keys){
 // Original schematic line drawings; positions are schematic, not manufacturer geometry.
 const accent=css('--accent'),muted=css('--muted'),line=css('--line'),panel=css('--panel2'),text=css('--text');
 const s=Math.min(w/420,h/190), ox=(w-420*s)/2,oy=(h-190*s)/2;ctx.save();ctx.translate(ox,oy);ctx.scale(s,s);
 const path=(pts,color=muted,width=3,fill)=>{ctx.beginPath();ctx.moveTo(...pts[0]);for(const p of pts.slice(1))ctx.lineTo(...p);if(fill){ctx.closePath();ctx.fillStyle=fill;ctx.fill();}ctx.lineWidth=width;ctx.strokeStyle=color;ctx.lineJoin='round';ctx.lineCap='round';ctx.stroke();};
 const circle=(x,y,r,fill=panel,color=muted)=>{ctx.beginPath();ctx.arc(x,y,r,0,2*Math.PI);ctx.fillStyle=fill;ctx.fill();ctx.strokeStyle=color;ctx.lineWidth=3;ctx.stroke();};
 const rect=(x,y,ww,hh,fill=panel,color=muted)=>{ctx.fillStyle=fill;ctx.fillRect(x,y,ww,hh);ctx.strokeStyle=color;ctx.lineWidth=2;ctx.strokeRect(x,y,ww,hh);};
 const wheel=(x,y,r=22)=>{circle(x,y,r,'#25292f',muted);circle(x,y,r*.48,panel,muted);};
 const track=(x,y,ww)=>{rect(x,y,ww,24,'#25292f');for(let i=12;i<ww;i+=22)circle(x+i,y+12,7,panel,line);};
 const val=(k,def=0)=>isnum(get(k))?(animatedValues[k]??get(k)):def;
 const has=(...ks)=>ks.every(k=>isnum(get(k)));
 const point=(x,y,len,ang)=>[x+len*Math.cos(ang*Math.PI/180),y-len*Math.sin(ang*Math.PI/180)];
 const boom=(a,b,c,color=accent)=>{path([a,b],color,10);circle(...a,4,panel,color);circle(...b,4,panel,color);if(c){path([b,c],color,8);circle(...c,4,panel,color);}};
 ctx.strokeStyle=line;ctx.lineWidth=1;for(let x=15;x<420;x+=25){ctx.beginPath();ctx.moveTo(x,5);ctx.lineTo(x,175);ctx.stroke()}for(let y=5;y<180;y+=25){ctx.beginPath();ctx.moveTo(15,y);ctx.lineTo(405,y);ctx.stroke()}
 path([[14,170],[405,170]],muted,2);ctx.setLineDash([5,5]);path([[15,150],[405,150]],line,1);ctx.setLineDash([]);
 let unknown=false;
 if(id==='excavator'){
 track(45,141,138);rect(66,111,91,29);path([[75,110],[75,65],[115,65],[135,110]],muted,3,panel);rect(125,96,48,19);
 const ok=has('boom','arm','bucketAngle'),a=[160,111],b=point(...a,98,val('boom',45)),c=point(...b,75,val('boom',45)-val('arm',80));boom(a,b,c,ok?accent:muted);const tip=point(...c,30,-val('bucketAngle',15)-40);path([c,tip,[tip[0]+24,tip[1]+7],[c[0]+10,c[1]+22]],ok?accent:muted,3,panel);unknown=!ok;
 }else if(id==='wheel-loader'||id==='skid-steer-loader'){
 const skid=id==='skid-steer-loader';wheel(83,145,skid?19:25);wheel(177,145,skid?19:28);path([[49,130],[50,100],[100,94],[113,61],[159,61],[180,110],[198,130]],muted,3,panel);rect(117,70,37,40);
 const a=[160,100],b=point(...a,skid?98:118,clamp(val('lift',1)*13-8,-10,58));const angleKey=skid?'attachmentAngle':'bucketAngle',ok=has('lift',angleKey);boom(a,b,null,ok?accent:muted);const c=point(...b,50,-val(angleKey,0)-10);path([b,c,[c[0]-3,c[1]+22],[b[0]+10,b[1]+22]],ok?accent:muted,3,panel);unknown=!ok;
 }else if(id==='articulated-dump-truck'||id==='rigid-dump-truck'){
 const rigid=id==='rigid-dump-truck';wheel(89,143,rigid?28:23);wheel(238,143,rigid?35:24);if(!rigid)wheel(315,143,24);rect(55,108,285,19);path([[52,108],[52,65],[106,65],[136,108]],muted,3,panel);rect(63,72,34,29);const a=[336,115],b=point(...a,rigid?195:205,180-val('bed',0));const c=[b[0],b[1]-33];const ok=has('bed');path([a,b,c,[a[0]+11,a[1]-40],a],ok?accent:muted,3,panel);path([[220,119],[b[0]+50,b[1]-3]],ok?accent:muted,4);unknown=!ok;
 }else if(id==='bulldozer'){
 track(53,139,200);rect(70,105,165,34);path([[133,105],[133,55],[190,55],[209,105]],muted,3,panel);rect(143,66,43,33);const a=[220,121],b=[310,130-clamp(val('bladeHeight',0)*.6,-25,45)],ok=has('bladeHeight','bladeAngle','tilt');boom(a,b,null,ok?accent:muted);path([[b[0]-5,b[1]-35],[b[0]+16,b[1]-38],[b[0]+30,b[1]+23],[b[0]+3,b[1]+23]],ok?accent:muted,5,panel);unknown=!ok;
 }else if(id==='motor-grader'){
 wheel(75,145,17);wheel(122,145,17);wheel(342,145,22);rect(55,108,100,20);path([[112,108],[112,62],[170,62],[190,108]],muted,3,panel);path([[143,105],[215,92],[328,111],[342,125]],muted,9);const yy=143-clamp(val('bladeHeight',0)*.6,-20,45),ok=has('bladeAngle','bladeHeight');path([[223,95],[243,yy]],ok?accent:muted,5);ctx.save();ctx.translate(247,yy);ctx.rotate(-val('bladeAngle',0)*Math.PI/180*.55);path([[-47,0],[48,0],[45,13],[-47,13]],ok?accent:muted,3,panel);ctx.restore();unknown=!ok;
 }else if(id==='road-roller'){
 wheel(95,141,27);circle(289,134,35,panel,accent);circle(289,134,19,panel,muted);rect(65,108,203,17);path([[107,108],[107,57],[166,57],[181,108]],muted,3,panel);rect(116,66,42,34);rect(195,94,67,20);const active=get('vibration')==='On';if(active){for(let i=0;i<3;i++)path([[255+i*13,178],[261+i*13,171],[267+i*13,178]],accent,2);}unknown=get('vibration')===undefined;
 }else if(id==='tractor'){
 wheel(106,132,36);wheel(235,145,22);path([[74,111],[74,52],[147,52],[162,109],[256,109],[256,126],[157,126]],muted,3,panel);rect(85,63,51,43);const ok=has('lift','attachmentAngle'),a=[74,117],b=[28,145-clamp(val('lift',0)*20,0,60)];boom(a,b,null,ok?accent:muted);path([[14,b[1]+8],[51,b[1]+8],[50,b[1]+16],[18,b[1]+16]],ok?accent:muted,3,panel);unknown=!ok;
 }else if(id==='mobile-crane'||id==='telehandler'){
 const crane=id==='mobile-crane';wheel(94,145,20);wheel(210,145,20);if(crane)wheel(258,145,20);rect(60,116,crane?244:167,16);path([[73,116],[73,77],[119,77],[143,116]],muted,3,panel);rect(81,84,33,25);rect(134,102,62,15);
 let a=[165,106],angle=val('boom',30),len=clamp(65+val('extension',0)*(crane?2.1:9),65,220),ok=has('boom','extension'),b=point(...a,len,angle);
 if(crane&&get('outrigger')==='Deployed'){path([[104,129],[54,155],[54,168]],accent,4);path([[238,129],[296,155],[296,168]],accent,4);}
 boom(a,b,null,ok?accent:muted);const mid=point(...a,len*.55,angle);path([mid,b],ok?accent:muted,4);if(crane){path([b,[b[0],Math.min(159,b[1]+40)],[b[0]+9,Math.min(165,b[1]+48)]],ok?accent:muted,2);}else{let c=point(...b,30,-val('attachmentAngle',0));path([b,[b[0],b[1]+12],[c[0]+15,c[1]+12]],ok?accent:muted,4);}unknown=!ok;
 }
 ctx.font='700 9px Arial';ctx.fillStyle=unknown?muted:accent;ctx.textAlign='left';ctx.fillText(unknown?'POSITION UNAVAILABLE · REFERENCE ONLY':'SCHEMATIC POSITION',18,183);ctx.restore();
}
function buildPanel(p,grid,vehicle){const node=el('section','panel '+p.type);node.style.gridArea=p.area;node.append(el('h2','',p.title));const content=el('div','panel-content');node.append(content);grid.append(node);
 if(p.type==='dial'||p.type==='dual')p.keys.forEach(k=>{const c=canvas(content,'gauge',F[k].label,(ctx,w,h)=>dial(ctx,w,h,k));widgets.push(()=>{c.setAttribute('aria-label',F[k].label+': '+fmt(k,get(k))+' '+F[k].unit);});});
 else if(p.type==='inclination'){const c=canvas(content,'gauge',p.title,(ctx,w,h)=>inclination(ctx,w,h,p.keys));widgets.push(()=>c.setAttribute('aria-label',p.keys.map(k=>F[k].label+' '+fmt(k,get(k))).join(', ')));}
 else if(p.type==='diagram'){canvas(content,'machine',vehicle.name+' schematic',(ctx,w,h)=>machine(ctx,w,h,vehicle.id,p.keys));const values=el('div','diagram-values');content.append(values);p.keys.forEach(k=>metric(k,values));}
 else if(p.type==='vertical')p.keys.forEach(k=>vertical(k,content));
 else if(p.type==='barhero')p.keys.forEach((k,i)=>{if(p.keys.length===1||i>0)bar(k,content);else metric(k,content);});
 else p.keys.forEach(k=>metric(k,content));
}
const stateCopy={waiting:['◉','Waiting for Dirt Town','Launch Dirt Town and connect Project Gravel’s local telemetry service.'],idle:['▣','No active vehicle','The game is connected. Enter a vehicle to open its instrument panel.'],lost:['×','Connection lost','The telemetry stream is no longer fresh. Previous readings have been cleared.'],reconnecting:['↻','Reconnecting','Waiting for the local service to restore a fresh telemetry stream.'],unavailable:['—','Telemetry unavailable','No usable vehicle readings are available. Check the local telemetry adapter.']};
function clear(){resizeObserver.disconnect();widgets=[];canvases=[];screen.replaceChildren();}
function renderState(s){clear();const [symbol,title,description]=stateCopy[s.state]||stateCopy.unavailable;let box=el('div','state'),inside=el('div','state-content');inside.append(el('div','state-icon',symbol),el('h1','',title),el('p','',description));if(s.reason)inside.append(el('div','detail',s.reason));if(!preview){const a=el('a','button','Open offline preview');a.href='preview.html';inside.append(a);}box.append(inside);screen.append(box);}
let warnbar,vehicleTitle,vehicleKind;
// ---- a message for a few seconds: got into a vehicle, came into a zone or left it
const news=el('div','news');news.setAttribute('role','status');news.setAttribute('aria-live','polite');document.body.append(news);
let wasIn='',wasZone,nextZone,zoneSince=0;
function tell(cls,small,big,more){const c=el('div','note '+cls);c.append(el('small','',small),el('b','',big));if(more)c.append(el('em','',more));news.append(c);while(news.children.length>2)news.firstChild.remove();setTimeout(()=>c.classList.add('out'),5600);setTimeout(()=>c.remove(),6000);}
function follow(s){
 if(preview)return;
 if(s.state==='idle'){wasIn='';wasZone=nextZone=undefined;return;}                       // got out: the next time is news again
 if(s.state!=='active'&&s.state!=='unsupported')return;                                  // paused or lost for a moment is no news
 const v=s.values,name=s.name||'';if(name&&name!==wasIn){wasIn=name;tell('car','You are driving',name);}
 if(v.zone===undefined)return;
 const zone=v.zone+'\n'+(v.zoneRule||''),now=Date.now();if(zone!==nextZone){nextZone=zone;zoneSince=now;}
 if(zone===wasZone||now-zoneSince<800)return;                                            // along the edge it would come and go
 const old=wasZone;wasZone=zone;const rule=v.zoneRule||'';
 if(v.zone)tell(rule==='No guest spawning'?'closed':rule==='Light vehicles only'?'light':'free','You are in the zone',v.zone,rule);else if(old&&old[0]!=='\n')tell('','You left the zone',old.split('\n')[0]);
}
function renderVehicle(s){clear();const vehicle=byId[s.type]||byId.generic;const head=el('div','vehicle-head');head.style.setProperty('--vehicle',vehicle.accent);const title=el('div');vehicleTitle=el('h1','',vehicle.name);title.append(vehicleTitle,vehicleKind=el('div','sub',vehicle.subtitle));head.append(title,el('div','vehicle-code',vehicle.code));screen.append(head);warnbar=el('div','warnbar');screen.append(warnbar);const grid=el('div','grid vehicle-'+vehicle.id);grid.style.setProperty('--vehicle',vehicle.accent);grid.style.gridTemplateAreas=vehicle.areas.map(x=>'"'+x+'"').join(' ');screen.append(grid);vehicle.panels.forEach(p=>buildPanel(p,grid,vehicle));}
function place(){ // the site, the spot and the zone; nothing at all when the spot is not known
 const v=current?.values||{};if(v.hint){const c=el('span','warning active');c.append(el('i'),el('span','',v.hint));warnbar.append(c);}if(!v.position)return;
 const add=(cls,label,value,more)=>{const c=el('span','place '+cls);c.append(el('small','',label),el('b','',value));if(more)c.append(el('em','',more));warnbar.append(c);};
 if(v.zone!==undefined){const rule=v.zoneRule||'';if(v.zone)add(rule==='No guest spawning'?'closed':rule==='Light vehicles only'?'light':'free','Zone',v.zone,rule);else if(v.nearest)add('','Zone','Not in a zone','Nearest: '+v.nearest);else add('','Zone','—',rule);}
 add('',v.site||'Position',v.position);
}
function warnings(s){warnbar.replaceChildren();place();const entries=[];if(preview)entries.push({label:'SIMULATED DATA',severity:'warning'});if(s.state==='unsupported')entries.push({label:'UNSUPPORTED VEHICLE · GENERIC VIEW',severity:'warning'});if(s.warnings===null||s.warnings===undefined){entries.push({label:'WARNING STATUS UNAVAILABLE',severity:'unknown'});}else if(!s.warnings.length)entries.push({label:'NO REPORTED WARNINGS',severity:'ok'});else entries.push(...s.warnings);for(const w of entries){const chip=el('span','warning '+(w.severity==='critical'?'critical':w.severity==='warning'?'active':w.severity==='ok'?'ok':''));chip.append(el('i'),el('span','',w.label));warnbar.append(chip);}}
function update(s){const previous=current;const same=previous&&previous.type===s.type&&previous.state===s.state;animationFrom=same?{...animatedValues}:{};animatedValues={};animationStart=performance.now();animationUntil=reduce||!same?animationStart:animationStart+160;current=s;follow(s);const active=s.state==='active'||s.state==='unsupported';const key=active?s.state+':'+s.type:s.state+':'+(s.reason||'');if(key!==renderKey){renderKey=key;if(active)renderVehicle(s);else renderState(s);}if(active){if(s.state==='unsupported')vehicleTitle.textContent=s.name||'Unknown vehicle';else if(!preview&&s.name){const v=byId[s.type];vehicleTitle.textContent=s.name;vehicleTitle.title=s.name;vehicleKind.textContent=(s.name.toLowerCase()===v.name.toLowerCase()?'':v.name+' · ')+v.subtitle;}warnings(s);widgets.forEach(f=>f());schedule();}
 const captions={waiting:'WAITING FOR GAME',idle:'CONNECTED · NO VEHICLE',active:'LIVE TELEMETRY',lost:'CONNECTION LOST',reconnecting:'RECONNECTING',unsupported:'UNSUPPORTED VEHICLE',unavailable:'TELEMETRY UNAVAILABLE'};
 $('connection').textContent=preview?'SIMULATION · '+(active?'PREVIEW':captions[s.state]):captions[s.state];$('signal').className='signal '+(preview?'sim':active||s.state==='idle'?'live':s.state==='lost'?'lost':'');$('freshness').textContent=!preview&&active&&s.timestamp?'· '+new Date(s.timestamp).toLocaleTimeString('en-GB'):'';$('footerStatus').textContent=preview?'SIMULATED · NOT GAME DATA':'READ ONLY · LOCAL';
}
function previewUpdate(){if(mockState==='active'||mockState==='unsupported'){update({state:mockState,type:mockState==='unsupported'?'generic':mockType,values:{...mock},warnings:mockWarnings.slice(),name:'Example modded vehicle'});}else update({state:mockState});}
function resetMock(){mock={...base,...byId[mockType].defaults};mockWarnings=[];mockState='active';}
function buildControls(){
 const box=$('controls');box.hidden=false;const header=el('div','control-header'),title=el('strong','','SIMULATION / DEVELOPMENT PREVIEW'),vehicle=el('select');vehicle.setAttribute('aria-label','Vehicle dashboard');for(const v of V){const op=el('option','',v.name);op.value=v.id;vehicle.append(op);}vehicle.value=mockType;
 const reset=el('button','','Reset readings'),live=el('button','','Hide controls');header.append(title,vehicle,reset,live);box.append(header);const rows=el('div','control-row');box.append(rows);
 let expanded=true;live.onclick=()=>{expanded=!expanded;rows.hidden=!expanded;rows.style.display=expanded?'':'none';live.textContent=expanded?'Hide controls':'Show controls';};
 function rebuild(){rows.replaceChildren();const used=new Set(byId[mockType].panels.flatMap(p=>p.keys));const keys=[...new Set(['rpm','speed','fuel','load',...used])].filter(k=>F[k].max>1).slice(0,14);
 for(const k of keys){const field=F[k],label=el('label'),out=el('output','',field.label+' · '+fmt(k,mock[k])+' '+field.unit),input=el('input');input.type='range';input.min=field.min;input.max=field.max;input.step=field.step;input.value=mock[k]??field.min;input.setAttribute('aria-label',field.label);input.oninput=()=>{mock[k]=Number(input.value);out.textContent=field.label+' · '+fmt(k,mock[k])+' '+field.unit;previewUpdate();};label.append(out,input);rows.append(label);}
 const stateLabel=el('label','','Connection state'),stateSel=el('select');for(const s of ['active','waiting','idle','lost','reconnecting','unsupported','unavailable']){let o=el('option','',s[0].toUpperCase()+s.slice(1));o.value=s;stateSel.append(o);}stateSel.value=mockState;stateSel.onchange=()=>{mockState=stateSel.value;previewUpdate();};stateLabel.append(stateSel);rows.append(stateLabel);
 for(const [label,severity] of [['Hydraulic warning','warning'],['High temperature','critical'],['Stability warning','critical']]){const wrap=el('label','warn-test'),check=el('input');check.type='checkbox';check.checked=mockWarnings.some(w=>w.label===label);check.onchange=()=>{mockWarnings=mockWarnings.filter(w=>w.label!==label);if(check.checked)mockWarnings.push({label,severity});previewUpdate();};wrap.append(check,el('span','',label));rows.append(wrap);}
 const missing=el('button','','Test missing readings');missing.onclick=()=>{for(const key of used)if(F[key].max>1||F[key].unit)delete mock[key];previewUpdate();};rows.append(missing);
 }
 vehicle.onchange=()=>{mockType=vehicle.value;resetMock();rebuild();previewUpdate();};reset.onclick=()=>{resetMock();rebuild();previewUpdate();};rebuild();
}
$('theme').onclick=()=>{document.body.classList.toggle('day');$('theme').setAttribute('aria-pressed',String(document.body.classList.contains('day')));schedule();};
$('full').onclick=async()=>{try{if(document.fullscreenElement)await document.exitFullscreen();else await document.body.requestFullscreen();}catch{alert('Fullscreen is unavailable in this browser. Use F11 or your browser’s fullscreen command.');}};
document.addEventListener('fullscreenchange',()=>{$('full').setAttribute('aria-pressed',String(!!document.fullscreenElement));schedule();});
if(preview){if(window.GRAVEL_STANDALONE){$('modeLink').hidden=true;document.querySelector('.brand').removeAttribute('href');}$('modeLink').href='index.html';$('modeLink').textContent='Live mode';resetMock();buildControls();previewUpdate();}else{adapter=new window.GravelAdapter.LocalAdapter(update);adapter.start();window.addEventListener('pagehide',()=>adapter.stop());}
})();
