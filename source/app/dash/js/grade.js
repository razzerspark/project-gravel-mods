'use strict'
const toleranceMetres=.02
const gradeKeys=['holdGrade','holdHeight','holdOffset','tiltLock','gradeDiff','gradeGroup','gradeMode','gradeTilt']
const stickColours={Red:'#e8553e',Blue:'#4a90e2',Yellow:'#ffcb02',Green:'#4db85c',Black:'#000',Purple:'#ad79ed',Pink:'#ff87bc',Cyan:'#4de0e6'}
const gradePanel=el('article')
gradePanel.id='gradePanel'
$('split').before(gradePanel)
const guide=el('div','','guide'),marker=el('div'),result=el('div'),modeLine=el('div','','mode'),detailsLine=el('div','','metrics')
guide.append(marker)
gradePanel.append(guide,result)
let lastGrade=''
function paintGrade(){
 const mode=values.gradeMode,free=mode==='free'
 const diff=enabled('gradeDiff')&&Number.isFinite(values.gradeDiff)&&!free?values.gradeDiff:null
 const showMode=enabled('gradeMode')&&['free','level','sticks'].includes(mode)
 const group=enabled('gradeGroup')&&Object.hasOwn(stickColours,values.gradeGroup)&&!free?values.gradeGroup:null
 const tilt=enabled('gradeTilt')&&Number.isFinite(values.gradeTilt)&&!free
 if(diff===null&&!showMode&&!group&&!tilt)return false
 gradePanel.hidden=false
 const sig=JSON.stringify(gradeKeys.map(k=>enabled(k)?values[k]:null))+free
 if(sig===lastGrade)return true
 lastGrade=sig
 guide.hidden=diff===null
 result.replaceChildren()
 modeLine.replaceChildren()
 if(group){
  const chip=el('span','','chip')
  chip.style.backgroundColor=stickColours[group]
  modeLine.append(chip)
 }
 if(showMode||group){
  const sticks=group?group+' sticks':'sticks'
  modeLine.append(!showMode?sticks:free?'FREEHAND':mode==='level'?'Level'+(group?' · '+sticks:''):'Following '+sticks)
  result.append(modeLine)
 }
 gradePanel.className=free?'free':''
 if(free)return true
 if(diff!==null){
  const flat=Math.abs(diff)<=toleranceMetres
  gradePanel.style.setProperty('--signal',flat?'#4db85c':diff>0?'#e8553e':'#4a90e2')
  marker.style.top=(50-(flat?0:Math.max(-46,Math.min(46,diff*200))))+'%'
  const word=el('div',flat?'ON GRADE':diff>0?'CUT':'FILL','gradeWord')
  if(!flat)word.append(el('span',Math.abs(diff).toFixed(2)+' m'))
  result.append(word)
 }
 detailsLine.replaceChildren()
 for(const [k,label] of [['holdHeight','Target'],['holdOffset','Offset'],['gradeTilt','Tilt error'],['holdGrade','Hold'],['tiltLock','Tilt lock']]){
  if(!enabled(k)||values[k]==null)continue
  const x=values[k],box=el('div')
  box.append(el('small',label),typeof x==='number'?x.toFixed(2)+' '+fields[k][1]:typeof x==='boolean'?x?'On':'Off':String(x))
  detailsLine.append(box)
 }
 if(detailsLine.childElementCount)result.append(detailsLine)
 return true
}

// The colour of the sticks as a tall strip at the side: "which stick are you on?" is answered with one look, from the corner of the eye
let lastBlock=''
function paintBlock(){
 const root=$('stickBlock'),on=!!identity&&enabled('stickBlock')&&tab!=='all'&&tab!=='stats'
 const mine=values.gradeMode==='sticks'&&Object.hasOwn(stickColours,values.gradeGroup)?values.gradeGroup:null
 const close=!mine&&values.gradeMode!=='level'&&Object.hasOwn(stickColours,values.nearGroup)&&values.nearSticks<30?values.nearGroup:null
 const name=on?mine||close:null,sig=name?name+!!mine:''
 if(sig===lastBlock)return
 lastBlock=sig;root.hidden=!name;document.body.classList.toggle('stick',!!name)
 if(!name)return
 root.replaceChildren(el('b',name),el('small',mine?'On these':'Nearest'))
 root.style.backgroundColor=stickColours[name];root.style.color=['Black','Red','Blue'].includes(name)?'#fff':'#101217'
 root.className=mine?'':'near'
}
