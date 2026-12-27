/* Proposed read-only local transport contract; replace URL or supply an adapter when
   Project Gravel's real documented interface becomes available. No game access here. */
(() => {
const MAX_AGE=2500;
const STATES=['waiting','idle','active','lost','reconnecting','unsupported','unavailable'];
function normalize(raw,now=Date.now()){
 if(!raw||typeof raw!=='object'||!['waiting','idle','active','unsupported','unavailable'].includes(raw.state))return {state:'unavailable',reason:'Invalid telemetry message'};
 if(raw.state==='waiting'||raw.state==='idle'||raw.state==='unavailable')return {state:raw.state,reason:typeof raw.reason==='string'?raw.reason:''};
 if(typeof raw.timestamp!=='number'||!Number.isFinite(raw.timestamp)||raw.timestamp>now+1000||now-raw.timestamp>MAX_AGE)return {state:'lost',reason:'Telemetry expired or timestamp invalid'};
 const vehicle=raw.vehicle;
 if(!vehicle||typeof vehicle.type!=='string')return {state:'unavailable',reason:'Vehicle identity unavailable'};
 const type=vehicle.type.toLowerCase().trim();
 const data={};
 for(const [key,value] of Object.entries(raw.values||{})){
  if(!Object.hasOwn(window.GravelVehicles.fields,key))continue;
  if(typeof value==='number'&&Number.isFinite(value)||typeof value==='string'&&value.length<=120||typeof value==='boolean')data[key]=value;
 }
 const fields=window.GravelVehicles.fields;
 for(const [k,v] of Object.entries(data)){
  if(fields[k].unit||fields[k].max>1){if(typeof v!=='number')delete data[k];}else if(k==='lock'&&![0,1,true,false].includes(v))delete data[k];
 }
 const warnings=Array.isArray(raw.warnings)?raw.warnings.filter(w=>w&&['warning','critical'].includes(w.severity)&&typeof w.label==='string').slice(0,8).map(w=>({label:w.label.slice(0,60),severity:w.severity})):null;
 const supported=Object.hasOwn(window.GravelVehicles.byId,type)&&type!=='generic';
 return {state:raw.state==='unsupported'||!supported?'unsupported':Object.keys(data).length?'active':'unavailable',type:supported&&raw.state!=='unsupported'?type:'generic',name:typeof vehicle.name==='string'?vehicle.name.slice(0,100):type,values:data,warnings,timestamp:raw.timestamp};
}
class LocalAdapter{
 constructor(onUpdate,url='/api/live-dash/events'){this.onUpdate=onUpdate;this.url=url;this.source=null;this.last=null;this.capture=null;this.everConnected=false;this.timer=null;this.reconnecting=false;}
 start(){
  if(this.source)return;
  if(location.protocol==='file:'){this.onUpdate({state:'waiting',reason:'Live mode requires the local Project Gravel web server.'});return;}
  this.onUpdate({state:'waiting'});
  this.source=new EventSource(this.url);
  this.source.onopen=()=>{this.everConnected=true;this.reconnecting=false;this.last=Date.now();this.capture=null;this.onUpdate({state:'waiting'});};
  this.source.onmessage=(e)=>{this.last=Date.now();this.reconnecting=false;try{const state=normalize(JSON.parse(e.data));this.capture=typeof state.timestamp==='number'?state.timestamp:null;this.onUpdate(state);}catch{this.capture=null;this.onUpdate({state:'unavailable',reason:'Malformed telemetry message'});}};
  this.source.onerror=()=>{this.last=null;this.capture=null;this.reconnecting=true;this.onUpdate({state:this.everConnected?'lost':'waiting',reason:'Local telemetry stream disconnected'});};
  this.timer=setInterval(()=>{if(this.reconnecting&&this.everConnected){this.onUpdate({state:'reconnecting'});return;}if((this.last!==null&&Date.now()-this.last>MAX_AGE)||(this.capture!==null&&Date.now()-this.capture>MAX_AGE)){this.onUpdate({state:'lost',reason:'No fresh telemetry received'});}},500);
 }
 stop(){this.source?.close();this.source=null;clearInterval(this.timer);this.timer=null;this.last=null;this.capture=null;}
}
window.GravelAdapter={LocalAdapter,normalize,MAX_AGE,STATES};
})();
