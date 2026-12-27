function connect(receive){
 let source,timer,last=0
 function retry(){
  source?.close();clearTimeout(timer);source=null
  receive({state:'lost'});timer=setTimeout(open,1400)
 }
 function open(){
  last=Date.now();source=new EventSource('/api/live-dash/events')
  source.onerror=retry
  source.onmessage=e=>{
   last=Date.now()
   let raw
   try{raw=JSON.parse(e.data)}catch{}
   receive(raw||{state:'unavailable'})
  }
 }
 if(location.protocol==='file:'){receive({state:'lost'});return}
 open()
 setInterval(()=>{if(source&&Date.now()-last>3000)retry()},500)
}
