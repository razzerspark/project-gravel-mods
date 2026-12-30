// Everywhere, since 3.6.9 on a PC too: big buttons at the thumb, one for the vehicle and one for the map, and the rest behind MORE.
(()=>{
const silence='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MCBjcW09MCBkZWFkem9uZT0yMSwxMSBmYXN0X3Bza2lwPTEgY2hyb21hX3FwX29mZnNldD0wIHRocmVhZHM9MSBsb29rYWhlYWRfdGhyZWFkcz0xIHNsaWNlZF90aHJlYWRzPTAgbnI9MCBkZWNpbWF0ZT0xIGludGVybGFjZWQ9MCBibHVyYXlfY29tcGF0PTAgc3RpdGNoYWJsZT0xIGNvbnN0cmFpbmVkX2ludHJhPTAgYmZyYW1lcz0wIHdlaWdodHA9MCBrZXlpbnQ9MjAga2V5aW50X21pbj0xIHNjZW5lY3V0PTQwIGludHJhX3JlZnJlc2g9MCByY19sb29rYWhlYWQ9MTAgcmM9Y3JmIG1idHJlZT0xIGNyZj0yMy4wIHFjb21wPTAuNjAgcXBtaW49MCBxcG1heD02OSBxcHN0ZXA9NCBpcF9yYXRpbz0xLjQwIGFxPTE6MS4yMACAAAAAD2WIhAazn///D0UAAVefgAEYIAcBGCAHARggBwEYIAcBGCAHARggBwEYIAcBGCAHAAAABkGaIBrOdQEYIAcBGCAHARggBwEYIAcBGCAHARggBwEYIAcBGCAHAAAABkGaQBrOdQEYIAcBGCAHARggBwEYIAcBGCAHARggBwEYIAcBGCAHAAAABkGaYBrOdQEYIAcBGCAHARggBwEYIAcBGCAHARggBwEYIAcBGCAHAAAABkGagBrOdQEYIAcBGCAHARggBwEYIAcBGCAHARggBwEYIAcBGCAHAAAABkGaoBrOdQEYIAcBGCAHARggBwEYIAcBGCAHARggBwEYIAcAAAAGQZrAGs51ARggBwEYIAcBGCAHARggBwEYIAcBGCAHARggBwEYIAcAAAAGQZrgGs51ARggBwEYIAcBGCAHARggBwEYIAcBGCAHARggBwEYIAcAAAAGQZsAGs51ARggBwEYIAcBGCAHARggBwEYIAcBGCAHARggBwEYIAcBGCAHARggBwEYIAcBGCAHAAAABkGbIBrOdQEYIAcBGCAHARggBwEYIAcAAAAGQZtAGs51ARggBwEYIAcBGCAHARggBwEYIAcBGCAHARggBwAAAAZBm2AaznUBGCAHARggBwEYIAcBGCAHARggBwEYIAcBGCAHARggBwAAAAZBm4AaznUBGCAHARggBwEYIAcBGCAHARggBwEYIAcBGCAHARggBwAAAAZBm6AaznUBGCAHARggBwEYIAcBGCAHARggBwEYIAcBGCAHARggBwAAAAZBm8AaznUBGCAHARggBwEYIAcBGCAHARggBwEYIAcBGCAHARggBwAAAAZBm+AaznUBGCAHARggBwEYIAcBGCAHARggBwEYIAcBGCAHAAAABkGaABrOdQEYIAcBGCAHARggBwEYIAcBGCAHARggBwEYIAcBGCAHAAAABkGaIBrOdQEYIAcBGCAHARggBwEYIAcBGCAHARggBwEYIAcBGCAHAAAABkGaQBrOdQEYIAcBGCAHARggBwEYIAcBGCAHARggBwEYIAcBGCAHAAAABkGaYBrOdQEYIAcBGCAHARggBwEYIAcBGCAHARggBwEYIAcBGCAH'
const scanned=/^\/[a-z2-7]{20}\//.test(location.pathname)
const pc=!scanned&&!matchMedia('(pointer:coarse)').matches
document.body.classList.add('phone');document.body.classList.toggle('pc',pc)
// a tablet has room to spare: css/design.css lays it out in its own way. Half of an iPad beside another app is a phone again
const tablet=()=>document.body.classList.toggle('tablet',pc?innerWidth>=760&&innerHeight>=480:Math.min(innerWidth,innerHeight)>=600)
tablet();addEventListener('resize',tablet)
const pageTabs=$('tabs'),nav=document.querySelector('nav'),dock=el('div');dock.id='dock'
const which=()=>storage('map')?storage('mapBig')?'map':'both':'vehicle'
const buttons={}
function mark(){
 const now=tab==='home'?which():''
 for(const k in buttons)buttons[k].classList.toggle('on',k===(nav.classList.contains('open')||!now?'more':now==='both'?'vehicle':now))
 document.body.dataset.view=now||'page'
 // one button is lit, not two
 const busy=!now||nav.classList.contains('open');dock.querySelectorAll('.tab').forEach((b,i)=>b.classList.toggle('on',!busy&&!!pageTabs.children[i]?.classList.contains('on')))
}
function show(k){
 nav.classList.remove('open')
 if(k!=='more'){tab='home';$('split').hidden=false;window.mapMode(k!=='vehicle',k==='map');rememberMap();render()}
 mark()
}
for(const [k,t] of [['vehicle','Vehicle'],['map','Map'],['custom','Customise'],['more','More']]){
 const b=buttons[k]=el('button',t);b.id='go-'+k
 b.onclick=()=>{if(k==='custom'){nav.classList.remove('open');mark();$('setup').click()}else if(k==='more'){nav.classList.toggle('open');mark()}else show(k)}
 dock.append(b)
}
document.body.append(dock)
// with a design from the PC its pages are here instead
new MutationObserver(()=>{for(const b of dock.querySelectorAll('.tab'))b.remove();[...pageTabs.children].forEach((t,i)=>{const b=el('button',t.textContent,'tab'+(t.classList.contains('on')&&tab==='home'?' on':''));b.onclick=()=>{nav.classList.remove('open');if(tab!=='home'){tab='home';render()}pageTabs.children[i]?.click();mark()};buttons.more.before(b)})}).observe(pageTabs,{childList:true,subtree:true,attributes:true,attributeFilter:['class']})
$('setup').hidden=true
const both=el('button','Both');both.id='both'
both.onclick=()=>show('both')
nav.prepend(both)
window.markDock=mark
$('mapon').hidden=$('home').hidden=$('mapsmall').hidden=true
nav.addEventListener('click',e=>{if(e.target!==awake){nav.classList.remove('open')}setTimeout(mark)})
document.querySelector('main').addEventListener('click',()=>{if(nav.classList.contains('open')){nav.classList.remove('open');mark()}})
if(!document.fullscreenEnabled)$('full').hidden=true      // an iPhone has none. From its home screen the page is full anyway
// Browsers let only web sites with a certificate ask for the screen to stay on. A film that runs does it too: this one is black, silent and one dot big
const awake=el('button','Keep screen on');awake.id='awake';nav.prepend(awake)
let film
awake.onclick=async()=>{
 if(film&&!film.paused){film.pause();awake.textContent='Keep screen on';awake.classList.remove('on');return}
 try{
  if(!film){film=document.createElement('video');film.setAttribute('playsinline','');film.id='film';film.src='data:video/mp4;base64,'+silence
   film.addEventListener('timeupdate',()=>{if(film.currentTime>15)film.currentTime=1});film.addEventListener('pause',()=>{awake.textContent='Keep screen on';awake.classList.remove('on')});document.body.append(film)}
  await film.play();awake.textContent='Screen stays on';awake.classList.add('on')
 }catch{$('note').textContent='Not possible here. Set your screen lock to a longer time'}
}
mark()
})()

startDashboard()
