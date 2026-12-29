function connect(receive){
 let source,timer,last=0
 const phone=!location.pathname.startsWith('/live-dash/')
 function retry(){
  source?.close();clearTimeout(timer);source=null
  receive({state:'lost',reason:phone?'Is Project Gravel open on your PC? Is this on the same Wi-Fi?':''});timer=setTimeout(open,1400)
 }
 function open(){
  last=Date.now();source=new EventSource('../api/live-dash/events')
  source.onerror=retry
  source.onmessage=e=>{
   last=Date.now()
   let raw
   try{raw=JSON.parse(e.data)}catch{}
   // a phone's clock is not the PC's clock: the time of the readings is told in the time of this device
   if(Number.isFinite(raw?.now)&&Number.isFinite(raw.timestamp))raw.timestamp+=Date.now()-raw.now
   receive(raw||{state:'unavailable'})
  }
 }
 if(location.protocol==='file:'){receive({state:'lost'});return}
 open()
 setInterval(()=>{if(source&&Date.now()-last>3000)retry()},500)
}
