// Older iPads and phones. Written the old way on purpose: this file has to run where the others cannot.
(function(){
 var fine
 var has=window.CSS&&CSS.supports
 fine=has&&Object.hasOwn&&[].at&&Element.prototype.replaceChildren&&window.HTMLDialogElement&&window.ResizeObserver
 if(!fine){
  var main=document.querySelector('main'),box=document.createElement('div'),h=document.createElement('h2'),p=document.createElement('p')
  h.textContent='This device is too old for Live Dash';p.textContent='It needs iOS or iPadOS 15.4, or a browser from 2022 or later. Look for an update in the settings of this device, or open the page on another one.'
  box.id='tooOld';box.appendChild(h);box.appendChild(p);main.parentNode.insertBefore(box,main);main.style.display='none';return
 }
 // iPadOS 15 cannot size letters by the box they are in: the boxes are measured instead
 if(CSS.supports('width','1cqw'))return
 var see=new ResizeObserver(function(l){l.forEach(function(e){var b=e.target,r=e.contentRect;if(r.width){b.style.setProperty('--qw',r.width/100+'px');b.style.setProperty('--qh',r.height/100+'px')}})}),seen=new WeakSet()
 function look(){document.querySelectorAll('article').forEach(function(b){if(!seen.has(b)){seen.add(b);see.observe(b)}})}
 look();new MutationObserver(look).observe(document.body,{childList:true,subtree:true})
})()
