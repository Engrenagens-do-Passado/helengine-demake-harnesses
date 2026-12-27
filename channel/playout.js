'use strict';
const $=id=>document.getElementById(id);
if (new URLSearchParams(location.search).has('air')) $('mode').textContent='Replay';

const media=s=>'media/'+s.story.clip+'.mp4';
let [active,standby]=document.querySelectorAll('video');
let plan,offset=0,slotId=-1,beat=-1,silent=false,trying=false;
let lastTime=-1,lastMotion=0,retries=0;
function draw(s,next,second){

  for (const [id,slot] of [['logo',s],['nextLogo',next]]) {
    const port=slot.story.clip.split('-')[0];
    if($(id).dataset.port!==port){
      $(id).dataset.port=port;
      $(id).src='logos/'+port+'.svg';
      $(id).alt=slot.platform+' logo';
    }
  }
  $('platform').textContent=s.platform;
  $('method').textContent=s.method;
  $('next').textContent=next.platform;
}
async function play(video){
  video.muted=silent;
  try{ await video.play(); }
  catch(error){
    if(video!==active || error.name==='AbortError')return;
    if(error.name==='NotAllowedError'&&!silent){
      silent=true;
      $('sound').hidden=false;
      return play(video);
    }
    $('fault').hidden=false;
  }
}
$('sound').onclick=()=>{
  active.muted=silent=false;
  $('sound').hidden=true;
  play(active);
};
function swap(slot,next,second){
  active.pause();
  active.muted=true;
  active.hidden=true;
  if(standby.getAttribute('src')===media(slot)) [active,standby]=[standby,active];
  else active.src=media(slot);
  active.hidden=false;
  standby.muted=true;
  active.currentTime=second;
  lastMotion=performance.now();
  lastTime=-1;
  retries=0;
  play(active);
  standby.src=media(next);
}
for(const video of [active,standby]){
  video.onplaying=()=>{if(video===active)$('fault').hidden=true};
  video.onerror=()=>{if(video===active){$('fault').textContent='Restoring the recording…';$('fault').hidden=false}};
}
function update(){
  const now=Date.now()+offset;
  $('clock').textContent=new Date(now).toISOString().slice(11,19)+' UTC';
  if(!plan)return;
  const m=now/1000>=plan.next.start?plan.next:plan.current;
  const delta=now/1000-m.start;
  if(delta<0)return;
  const i=Math.floor(delta/30)%2;
  const slot=m.slots[i], next=i===0?m.slots[1]:plan.next.slots[0];
  const second=delta%30;
  const id=Math.floor(now/30000);
  if(id!==slotId || active.getAttribute('src')!==media(slot)){
    slotId=id;beat=-1;
    swap(slot,next,second);
  }
  if(beat!==Math.floor(second/15)){
    beat=Math.floor(second/15);
    draw(slot,next,second);
  }
  if(active.currentTime!==lastTime&&!active.paused){
    lastTime=active.currentTime;
    lastMotion=performance.now();
  }
  if(performance.now()-lastMotion>3500 && second<29){
    lastMotion=performance.now();
    if(++retries<=2){
      active.load();active.currentTime=second;play(active);
    }else{
      $('fault').hidden=false;
      $('fault').textContent='Up next  /  '+next.platform;
    }
  }
  if(!active.seeking&&active.readyState>=3&&Math.abs(active.currentTime-second)>0.8)active.currentTime=second;
  $('fill').style.transform='scaleX('+(second/30)+')';
}
async function refresh(){
  if(trying)return;
  trying=true;
  try{
    const sent=Date.now();
    const response=await fetch('/minute.json',{cache:'no-store',signal:AbortSignal.timeout(4000)});
    if(!response.ok)throw Error(response.status);
    const data=await response.json();
    offset=data.nowMs-(Date.now()+sent)/2;
    plan=data;
    update();
  }catch{
    // Keep playing the last approved minute while the local director reconnects.
    if(!plan)$('fault').textContent='Waiting for the local director…';
  }finally{trying=false}
}
refresh();
setInterval(refresh,4000);
setInterval(update,125);
