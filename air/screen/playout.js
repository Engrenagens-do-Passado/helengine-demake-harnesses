'use strict';
const $=id=>document.getElementById(id);
const onAir=new URLSearchParams(location.search).has('air');
const ribbon=document.querySelector('footer');
const day=new Intl.DateTimeFormat('en-GB',{day:'2-digit',month:'short',year:'numeric',timeZone:'UTC'});
const numbers=new Intl.NumberFormat('en-US');
const stamp=x=>day.format(new Date(x+'T00:00:00Z'));
const utc=ms=>new Date(ms).toISOString().slice(11,19);
const timeLeft=seconds=>[Math.floor(seconds/60),Math.floor(seconds%60)].map(n=>String(Math.max(0,n)).padStart(2,'0')).join(':');
const videoUrl=s=>s?.proof.isVideo?'/media/'+s.proof.clip+'.mp4':'';
const virtualTests=new Set(['playasilo','playfio','playespeciais','playdesonrado','playinfinito','playchuvadebala']);
function recording(study){
  if(!study?.film)return null;
  if(study.key==='playgears'||study.recordedInput)return 'Input replay';
  return virtualTests.has(study.key)||channelArt.dx9Credit(study)?'Virtual input demo':null;
}
let [active,standby]=document.querySelectorAll('video');
let plan=null,offset=0,connectedAt=-Infinity,loading=false;
let activeKey='',lastSecond='',muted=false,report=false,lastMotion=0,lastFrame=-1,failures=0;
let lastRibbon='',busy=false,canSound=false;
const seekTime=(s,t)=>(s.proof.camera?.start||0)+t;
function set(id,value){
  const el=$(id);
  if(el.textContent!==value)el.textContent=value;
}
const masthead=document.querySelector('header');
const rateTypes=new Set(['EXPORT','PRESENT','CAPTURE','PLAYBACK']);
const fpsNumber=new Intl.NumberFormat('en-US',{maximumFractionDigits:2,useGrouping:false});
const rateText=value=>Number.isFinite(value)&&value>0?(value<.01?'<0.01':fpsNumber.format(value)):'—';
// A rate of the container is never substituted for a measurement of the run.
let currentMeter=null,playbackSample=null;
function resetPlayback(){
  const sample=playbackSample;
  if(!sample)return;
  playbackSample=null;
  sample.video.cancelVideoFrameCallback?.(sample.request);
  if(!$('fpsMeter').hidden&&$('rateLabel').textContent==='PLAYBACK')set('renderFps','—');
}
// Each observation counts frames the browser submitted to its compositor.
// Keep four half-second intervals, with at most two readout changes per second.
function samplePlayback(video){
  if(playbackSample||!video.requestVideoFrameCallback||video.paused||video.seeking||video.ended)return;
  const sample=playbackSample={video,points:[],text:'—',request:null};
  function frame(now,{presentationTime:time,presentedFrames:count}){
    if(sample!==playbackSample)return;
    if(video!==active||video.paused||video.seeking||video.ended||report||video.hidden){resetPlayback();return}
    const points=sample.points,last=points.at(-1);
    if(!Number.isFinite(time)||!Number.isSafeInteger(count)){resetPlayback();return}
    if(last&&(time<last.time||count<=last.count||time-last.time>2000)){
      points.length=0;sample.text='—';set('renderFps',sample.text);
    }
    if(!points.length||time-last.time>=500){
      points.push({time,count});
      if(points.length>5)points.shift();
      if(points.length>1){
        sample.text=(1000*(count-points[0].count)/(time-points[0].time)).toFixed(1);
        set('renderFps',sample.text);
      }
    }
    sample.request=video.requestVideoFrameCallback(frame);
  }
  sample.request=video.requestVideoFrameCallback(frame);
}
function showMeter(meter){
  const visible=!!meter&&!report&&!active.hidden&&$('fault').hidden&&$('explainer').hidden;
  masthead.classList.toggle('metered',visible);
  $('fpsMeter').hidden=$('rigMeter').hidden=!visible;
  const label=visible&&rateTypes.has(meter.label)?meter.label:'';
  const playback=label==='PLAYBACK'&&meter.renderFps===null;
  if(playback)samplePlayback(active);else resetPlayback();
  set('rateLabel',visible?label||'RATE':'');
  set('renderFps',playback?playbackSample?.text??'—':visible?rateText(label?meter.renderFps:null):'');
  set('fileFps',visible?rateText(meter.fileFps):'');
  for(const id of ['hardware','api']){
    const value=visible?meter[id]:null;
    // Public display fields only. Reject paths, URLs and control characters.
    const ok=typeof value==='string'&&/^[\p{L}\d .·+()®™×–_-]{1,42}$/u.test(value);
    set(id,visible?(ok&&value.trim()||'—'):'');
  }
}
function showLogo(id,p,card=false){
  const img=$(id);
  if(card||!p.isVideo&&!p.pair&&!p.menu){img.hidden=true;img.parentNode.classList.contains('plate')&&(img.parentNode.hidden=true);return}
  if(id==='nextLogo')img.parentNode.hidden=false;
  img.hidden=false;
  if(img.dataset.port!==p.platform.key){
    img.dataset.port=p.platform.key;img.alt=p.platform.name;
    img.src='/logos/'+p.platform.key+'.svg';
  }
}
function transition(mode,label,time,text,tail=''){
  const key=mode+'|'+text;
  set('ribbon',label);set('timing',time);set('wire',text);set('tail',tail);
  $('tail').hidden=!tail;
  ribbon.dataset.mode=mode;
  if(key!==lastRibbon){
    ribbon.classList.remove('change');
    void ribbon.offsetWidth;
    ribbon.classList.add('change');
    lastRibbon=key;
  }
}
function fit(){
  if(!$('rigMeter').hidden){
    for(const id of ['hardware','api','rateLabel','renderFps','fileFps']){
      const el=$(id);
      el.style.removeProperty('font-size');
      if(el.scrollWidth>el.clientWidth+1)el.style.fontSize=(parseFloat(getComputedStyle(el).fontSize)*el.clientWidth/el.scrollWidth*.98)+'px';
    }
  }
  for(const el of [$('show'),$('next'),$('wire'),$('question'),$('answer'),$('now-label')])el.style.removeProperty('font-size');
  const box=$('explainer'),script=box.querySelector('.script');
  if(!box.hidden && box.clientHeight){
    for(let n=0;n<28&&script.scrollHeight>box.clientHeight*.87;n++)
      for(const id of ['question','answer'])$(id).style.fontSize=(parseFloat(getComputedStyle($(id)).fontSize)*.965)+'px';
  }
  if(!matchMedia('(min-width:48rem) and (min-aspect-ratio:6/5)').matches)return;
  const wire=$('wire');
  for(let n=0;n<20&&wire.offsetHeight>ribbon.clientHeight*.94;n++)wire.style.fontSize=(parseFloat(getComputedStyle(wire).fontSize)*.95)+'px';
  for(const el of [$('show'),$('next'),$('now-label')]){
    const available=el.parentNode.clientWidth;
    if(el.scrollWidth>available+1)el.style.fontSize=(parseFloat(getComputedStyle(el).fontSize)*available/el.scrollWidth*.98)+'px';
  }
}
function label(s,fresh,compact=false){
  const p=s.proof;
  if(fresh&&s.card)return s.card.title;
  const kind=recording(p.study);
  if(channelArt.dx9Credit(p.study))return p.study.game+' · '+(compact?'DX9':'DX9 · '+kind);
  if(kind)return p.study.game+' · '+(compact?(kind==='Input replay'?'Replay':'Demo'):kind);
  if(p.study)return compact?p.study.game:p.study.topic;
  if(p.opening)return compact?p.opening.game:p.label;
  if(p.menu)return compact?p.menu.game:p.label;
  if(p.mips)return compact?p.mips.game:p.label;
  if(p.flow)return compact?p.flow.game:p.label;
  if(p.pair||p.scan)return p.label;
  if(p.pixels)return compact?p.pixels.game:p.label;
  if(p.conversion)return compact?'Textures':p.label;
  if(p.camera)return p.label;
  if(p.tables)return p.tables.game;
  if(!p.isVideo)return compact?'SP_Prison':'SP_Prison · Offline inventory';
  return compact?p.platform.name:p.platform.name+' · '+p.section;
}
const stills=new Map();
function still(sha,description){
  if(!stills.has(sha)){
    const picture=new Image();
    picture.alt=description;picture.decoding='sync';
    picture.src='/stills/'+sha+'.png';stills.set(sha,picture);
    void picture.decode().catch(()=>stills.delete(sha));
  }
  return stills.get(sha)||null;
}
function preparePair(p){
  return [still(p.pair.referencePng,'Gears of War on PC'),still(p.pair.demakePng,'Engrenagens do Passado on '+p.platform.name)];
}
function showFrames(p){
  const pair=p.pair,frames=$('frames');
  const [pc,demo]=preparePair(p);
  if(!pc||!demo)return;
  if($('pcStill').firstElementChild!==pc)$('pcStill').replaceChildren(pc);
  if($('demoStill').firstElementChild!==demo)$('demoStill').replaceChildren(demo);
  frames.dataset.port=p.platform.key;
  set('pcDate',stamp(pair.referenceDate));$('pcDate').dateTime=pair.referenceDate;
  set('demoDate',stamp(pair.recorded));$('demoDate').dateTime=pair.recorded;
  set('demoPort',p.platform.name+' · '+p.platform.app);
  set('pcHash','PC · Frame '+numbers.format(pair.referenceFrame));
  set('demoHash','Clip · Frame '+numbers.format(pair.clipFrame));
}
function showScan(p){
  const table=$('scanRows');
  if(table.dataset.proof===p.id)return;
  const largest=Math.max(...p.scan.rows.map(r=>r.total));
  const rows=p.scan.rows.map(r=>{
    const row=document.createElement('tr'),name=document.createElement('th');
    name.scope='row';name.textContent=r.title;row.append(name);
    const chart=row.insertCell(),fill=document.createElement('i');
    chart.className='scale';fill.className='bar';chart.append(fill);
    channelArt.bar(fill,r.total,largest);
    for(const n of [r.read,r.total,r.errors]){
      const cell=row.insertCell();cell.textContent=numbers.format(n);
    }
    row.classList.toggle('partial',r.errors>0);
    return row;
  });
  table.replaceChildren(...rows);table.dataset.proof=p.id;
  set('readSum',numbers.format(p.scan.read));set('testedSum',numbers.format(p.scan.total));set('errorSum',numbers.format(p.scan.errors));
  set('scanScope',numbers.format(p.scan.unusual)+' files with nonstandard extensions · Backups included');
}
function showLinks(p){
  const svg=$('links');
  if(svg.dataset.id===p.id)return;
  const {game,package:source,graph:{left,right,wires}}=p.flow;
  const nodes=[];
  function add(tag,attrs,value){
    const el=document.createElementNS('http://www.w3.org/2000/svg',tag);
    for(const [k,v] of Object.entries(attrs))el.setAttribute(k,v);
    if(value!=null)el.textContent=value;
    nodes.push(el);
  }
  const text=(x,y,value,size,fill='var(--cream)',anchor='middle',display=false)=>
    add('text',{x,y,fill,'font-size':size,'text-anchor':anchor,class:display?'headline':'caption'},value);
  const box=(x,y,width,height,fill,stroke='none')=>add('rect',{x,y,width,height,fill,stroke,'stroke-width':4,rx:7});
  const pink='var(--pink)',lime='var(--lime)',ink='var(--ink)',cream='var(--cream)';
  const accent=left[0].kind.startsWith('SeqEvent')?pink:left[0].kind.startsWith('SeqCond')?'var(--lemon)':'#89f6e8';
  text(42,82,game,65,cream,'start',true);
  text(44,135,source,34,accent,'start');
  text(1156,135,'PC  /  UE3 KISMET',32,lime,'end');
  const yAt=(list,id)=>360+(list.findIndex(n=>n.id===id)-(list.length-1)/2)*(list.length===3?136:216);
  for(const [i,w] of wires.entries()){
    const y1=yAt(left,w.from),y2=yAt(right,w.to),side=left.length>1?y1:y2;
    const paint=i%2?pink:lime;
    const d='M412 '+y1+' C490 '+y1+' 465 '+side+' 550 '+side+' H650 C730 '+side+' 710 '+y2+' 777 '+y2;
    add('path',{d,fill:'none',stroke:paint,'stroke-width':8});
    add('path',{d:'M793 '+y2+' l-29 -16 v32Z',fill:paint});
    const label=w.pin||'Input '+w.input;
    const width=Math.min(300,32+label.length*17);
    box(600-width/2,side-27,width,54,paint,ink);
    text(600,side+11,label,Math.min(34,512/label.length),ink);
  }
  for(const list of [left,right]){
    const x=list===left?38:792,height=list.length===3?114:148;
    for(const item of list){
      const y=yAt(list,item.id)-height/2;
      const [type,name]=item.kind.split('_');
      const color=list===left?accent:cream;
      box(x+7,y+8,370,height,ink);
      box(x,y,370,height,color,ink);
      const prefix={SeqAct:'ACTION',SeqEvent:'EVENT',SeqCond:'CONDITION'}[type];
      text(x+18,y+37,prefix+'  #'+item.id,29,ink,'start');
      if(list===right&&left.length===1)text(x+350,y+37,'IN '+wires.find(w=>w.to===item.id).input,27,ink,'end');
      text(x+185,y+(height===114?88:105),name,Math.min(45,635/name.length),ink);
    }
  }
  box(36,592,1128,62,ink);
  text(58,635,'Saved links  /  Package excerpt',35,lime,'start');
  text(1140,635,'Offline  /  No execution trace',34,cream,'end');
  svg.setAttribute('aria-label',game+' · Saved Kismet links · '+source);
  svg.replaceChildren(...nodes);svg.dataset.id=p.id;
}
function texturePictures(m){
  return [m.large,m.small].map(f=>still(f.png,m.game+' · Texture2D #'+m.export+' · Mip '+f.index));
}
function showMips(m){
  const pictures=texturePictures(m);
  for(const [i,id] of ['high','low'].entries()){
    const level=i===0?m.large:m.small;
    set(id+'Mip','Mip '+level.index+' · '+(level.external?'TFC':'UPK'));
    if(pictures[i]&&$(id).firstElementChild!==pictures[i])$(id).replaceChildren(pictures[i]);
  }
}
function menuPictures(menu){
  return menu.steps.map(x=>still(x.png,menu.game+' · '+x.label));
}
function showPage(s,card,slots=[s],elapsed=0){
  const p=s.proof, t=p.tables,tex=p.conversion,px=p.pixels;
  const chapter=card?'concept':p.study?'study':p.opening?'opening':p.menu?'menu':p.mips?'mips':p.flow?'links':p.pair?'pair':p.scan?'catalog':px?'pixels':tex?'texture':t?'tables':p.camera?'camera':p.isVideo?'replay':'inventory';
  document.body.dataset.slate=chapter;
  $('links').toggleAttribute('hidden',chapter!=='links');
  $('menuFrames').hidden=chapter!=='menu'&&!(chapter==='study'&&report);
  $('mips').hidden=chapter!=='mips';
  $('frames').hidden=chapter!=='pair';$('scan').hidden=chapter!=='catalog';
  $('tableReport').hidden=chapter!=='tables'&&chapter!=='texture'&&chapter!=='pixels';$('explainer').hidden=!card;$('report').hidden=chapter!=='inventory';
  set('question',card?.title??'');set('answer',card?.text??'');
  channelArt.explain(card,slots);
  if(!card)channelArt.report(p);
  if(card){
    $('explainer').dataset.variant=String([...card.id].reduce((n,c)=>n+c.charCodeAt(0),0)%3);
  }else if(p.study){
    const z=p.study;
    const shot=z.second&&elapsed>=110?z.second:z.image;
    const frame=still(shot,z.game+' · '+z.topic);
    if(z.second)still(z.second,z.game+' · Movie mix');
    if(report&&$('menuFrames').firstChild!==frame)$('menuFrames').replaceChildren(frame);
  }else if(p.menu){
    const index=Math.max(0,Math.min(2,Math.floor(elapsed/5)));
    const frame=menuPictures(p.menu)[index];
    if($('menuFrames').firstChild!==frame)$('menuFrames').replaceChildren(frame);
    $('menuFrames').dataset.index=String(index);
  }else if(p.mips){showMips(p.mips);
  }else if(p.flow){showLinks(p);
  }else if(p.pair){showFrames(p);
  }else if(p.scan){showScan(p);
  }else if(px){
    const partial=px.objectErrors+px.packageErrors>0;
    const edition=px.edition==='PC'?'PC':px.edition+' · PC';
    set('edition',edition+(partial?' · Partial':''));
    set('gameTitle',px.game);set('formats','UE3 · .upk');
    set('revision',numbers.format(px.examined)+' Texture2D objects checked');
    set('validLabel','Decoded');set('examinedLabel','Not decoded');set('errorLabel','Package errors');
    set('valid',numbers.format(px.decoded));set('examined',numbers.format(px.objectErrors));set('errors',numbers.format(px.packageErrors));
    $('errors').dataset.issue=String(px.packageErrors!==0);
    set('importsLabel','Distinct images');set('exportsLabel','Packages with pixels');
    set('imports',numbers.format(px.distinctImages));set('exports',numbers.format(px.packages));
  }else if(tex){
    set('edition','C# · In memory');set('gameTitle','Texture comparison');
    set('formats','UE3 to HELE · '+numbers.format(tex.textures)+' files');
    set('revision','RGBA32 · A8');
    set('validLabel','RGBA hashes matched');set('examinedLabel','HELE files matched');set('errorLabel','Mismatches');
    set('valid',numbers.format(tex.pixels));set('examined',numbers.format(tex.identical));set('errors',numbers.format(tex.textures-tex.identical));
    $('errors').dataset.issue='false';
    set('importsLabel','Material references');set('exportsLabel','Texture files written');
    set('imports',numbers.format(tex.references));set('exports',numbers.format(tex.written));
  }else if(t){
    set('validLabel','Files with tables read');set('examinedLabel','Files checked');set('errorLabel','Errors');
    set('importsLabel','Import entries');set('exportsLabel','Export entries');
    set('edition',t.edition==='PC'?'PC':t.edition+' · PC');
    set('gameTitle',t.game);set('formats',p.platform.key==='infinite'?'Base game · .xxx':t.scope);set('revision','UE3 '+(t.revisions||t.version+' / '+t.revision));
    for(const id of ['valid','examined','errors','imports','exports'])set(id,numbers.format(t[id]));
    $('errors').dataset.issue=String(t.errors!==0);
  }
}
function draw(slides,now,fresh){
  const [s,n]=slides,p=s.proof,q=n?.proof??p;
  const kind=recording(p.study);
  const orbit=p.study?.key==='orbit';
  const secondPass=orbit&&!report&&active.currentTime>=12;
  const card=fresh?s.card:null,seconds=Math.max(0,Math.ceil(s.start+s.seconds-now));
  showPage(s,card,slides,now-s.start);
  const credit=!card&&channelArt.dx9Credit(p.study);
  const dx=credit?'DX9':'DX11';
  document.body.toggleAttribute('data-dx9',!!credit);
  currentMeter=p.isVideo&&!card&&!report?p.meter:null;
  showMeter(currentMeter);
  set('mode',onAir?(card?'Slide':p.study?(p.study.film?dx:'Report'):p.menu?'Menu':p.pair?'Frames':p.camera?'Editor':p.opening?'PS1':p.isVideo?'Replay':'Report'):'Preview');
  showLogo('logo',p,card);showLogo('nextLogo',q,fresh&&n?.card);
  set('platform',card?'Helengine':p.platform.name);
  set('method',card?'Demake Harnesses':p.platform.method+' / '+p.platform.app);
  const d=card?.reviewed??p.date;
  set('basis',card?'Reviewed':p.isVideo?'Recorded':'Verified');
  set('proof',stamp(d));$('proof').dateTime=d;
  const strand=fresh?s.programme:'Latest Proofs';
  const menuIndex=Number($('menuFrames').dataset.index);
  set('show',orbit?(report?'Two texture caches':secondPass?'Spectre · Color maps':'Spectre · Neutral'):card?card.title:kind?p.study.topic:p.menu?p.menu.steps[menuIndex].label:label(s,false));
  set('gameName',card?'Helen of Code':p.game||'Engrenagens do Passado');
  set('series',credit?'Original game · '+credit:'Helengine Demake Harnesses');
  const name=orbit?'Helengine · Model inspection':p.study?(p.study.film?'Helengine · Input test':'PC · File analysis'):p.menu?'Helengine · Menu screens':p.opening?'DuckStation · Emulation':p.mips&&!card?'Offline · Stored mip levels':card?'Helen of Code':p.flow?'Saved links':p.pair?'Frame comparison · Emulation':p.scan?'Package tables':p.pixels?'Texture decoding':p.tables?'Package tables':p.conversion?'Offline test':p.camera?'Helengine Editor':strand;
  const marker=fresh&&s.format==='duel'?(s.position%2?' · A':' · B'):fresh&&s.format==='relay'?' · '+s.position+' / 10':'';
  set('now-label','On now · '+(kind&&!card?'Helengine · '+kind:name)+marker);
  set('next',n?label(n,fresh,true):'—');set('countdown',n?timeLeft(seconds):'');
  $('nextLogo').parentNode.hidden=!n||!!(fresh&&n?.card)||(!q.isVideo&&!q.pair&&!q.menu);
  const news=fresh?(now-s.start<15?s.first:s.second):null;
  const ahead=slides.find((x,i)=>i>0&&x.priority);
  const upcoming=slides.find((x,i)=>i>0&&x.block!==s.block&&x.position>0);
  const delta=Math.floor(now-s.start);
  const nextCard=fresh&&slides.find((x,i)=>i>0&&x.card);
  const cue=(item,tag='Coming up')=>transition('cue',tag,'In '+timeLeft(Math.ceil(item.start-now)),label(item,fresh),utc(item.start*1000)+' UTC');
  if(kind&&!card){
    const scope=report?'Video unavailable · Reference frame':
      p.study.recordedInput?'Recorded input · 30 s · 900 frames':
      credit?'Virtual controls · 30 s · 900 frames':
      p.study.key==='playgears'?'Recorded input · 2 excerpts':'Virtual controls · 30 s demo';
    transition('data',dx,canSound?(credit?'Game audio':'Stereo'):'Silent',scope,'SHA-256 '+p.fingerprint.slice(0,12));
  }else if(p.study){
    const v=p.study;
    const scope=orbit?(report?'Standard material · UV0':secondPass?'Base color · Brighter lights':'Neutral material · Inspection orbit'):v.film?(v.sound?'Simulated menu input · Opening movie':'Simulated menu input · No gameplay'):'Verified PC evidence';
    transition('data',v.film?'DX11':'Files',v.film?(v.sound?'Stereo':'Silent'):'Offline',scope,'SHA-256 '+p.fingerprint.slice(0,12));
  }else if(p.menu){
    transition('data','Menu',String(menuIndex+1)+' / 3','Simulated input · Windows / DX11','1280 × 720');
  }else if(p.opening){
    transition('data','PS1',p.opening.sound?'SPU stereo':'Silent',p.opening.scope,'SHA-256 '+p.fingerprint.slice(0,12));
  }else if(ahead&&ahead.start-now<=60){
    cue(ahead);
  }else if(card){
    if(slides.length>2){
      const later=slides[2];
      transition('guide','Lineup',utc(later.start*1000)+' UTC',label(later,fresh),'In '+timeLeft(Math.ceil(later.start-now)));
    }else if(n)cue(n,'Next');else transition('data','Helen of Code','','Helengine Demake Harnesses');
  }else if(p.mips){
    const m=p.mips;
    transition('data',m.format,'PC · UE3','Game by '+m.developer,'Texture2D #'+m.export+'  ·  '+p.fingerprint.slice(0,10));
  }else if(p.flow){
    if(delta>=11&&n&&fresh)cue(n,'Next');
    else transition('data','Verified',stamp(p.date),'UE3 Harness · Kismet / PC','SHA-256 '+p.fingerprint.slice(0,12));
  }else if(p.pair){
    if(delta>=11&&n&&fresh)cue(n,'Next');
    else transition('data','Verified',stamp(p.date),'PC original / Helengine demake','SHA-256 '+p.fingerprint.slice(0,12));
  }else if(p.scan){
    if(delta>=10&&n&&fresh)cue(n,'Next');
    else transition('data','Report',stamp(p.date),'UE3 Harness · Package tables','SHA-256 '+p.fingerprint.slice(0,12));
  }else if(p.camera){
    const c=p.camera;
    if(delta<8||delta>=24&&delta<32){
      transition('capture','DX11','Silent','Capture '+c.renderSeconds.toFixed(1)+' s  ·  File '+c.duration+' s',c.start?'Excerpt 00:09–00:39':'2560 × 1440');
    }else if(delta<17||delta>=32&&delta<43){
      transition('capture','Editor',stamp(p.date),'SP_Prison · '+numbers.format(c.meshes)+' resident mesh references','Streaming off');
    }else if(n&&fresh)cue(n,'Next');
    else transition('proof','Proof',stamp(p.date),'Helengine Editor · '+c.shot,'SHA-256 '+p.fingerprint.slice(0,12));
  }else if(p.pixels){
    if(delta>=9&&n&&fresh)cue(n,'Next');
    else transition('data','Report',stamp(p.date),'UE3 Harness · Texture decoding','SHA-256 '+p.fingerprint.slice(0,12));
  }else if(p.conversion){
    if(delta>=9&&n&&fresh)cue(n,'Next');
    else transition('data','Report',stamp(p.date),'Archived HELE files vs. C# output','SHA-256 '+p.fingerprint.slice(0,12));
  }else if(p.tables){
    if(delta>=9&&slides.length>2&&fresh)cue(slides[2],'Later');
    else transition('data','Report',stamp(p.date),'UE3 Harness · Package tables','SHA-256 '+p.fingerprint.slice(0,12));
  }else if(!p.isVideo){
    if(n&&fresh)cue(n,'Next');else transition('data','Verified',stamp(p.date),p.section);
  }else if(news&&(s.format==='news'||delta>=15&&delta<27)){
    transition('news','Lab news',stamp(news.date),news.text);
  }else if(fresh&&upcoming&&upcoming.programme!==s.programme&&(delta<8||upcoming.start-now<=30)){
    transition('cue','Next show','In '+timeLeft(Math.ceil(upcoming.start-now)),upcoming.programme,utc(upcoming.start*1000)+' UTC');
  }else if(nextCard&&(delta<7||nextCard.start-now<=30)){
    cue(nextCard);
  }else if(fresh&&upcoming&&delta<7){
    cue(upcoming);
  }else if(fresh&&slides.length>3&&delta>=17){
    const a=slides[2],b=slides[3];
    transition('guide','Lineup',utc(a.start*1000)+' UTC',label(a,fresh),utc(b.start*1000)+' UTC  ·  '+label(b,fresh,true));
  }else{
    transition('proof','Proof',stamp(p.date),p.platform.app+' · '+p.section,'SHA-256 '+p.fingerprint.slice(0,12));
  }
  fit();
}
// The only possible inputs are the two verified media tags. Open just the visible clip's path.
const outputs=new Map();
let context=null,desiredDb=0;
function haltInputs(){
  for(const {gain} of outputs.values()){
    gain.gain.cancelScheduledValues(0);gain.gain.value=0;
  }
}
function applyTrim(v){
  if(!onAir||!canSound||report||muted||v!==active||v.hidden||v.muted)return;
  if(!context&&window.AudioContext){
    try{
      context=new AudioContext({latencyHint:'interactive'});
      context.onstatechange=()=>{
        if(context.state==='running')applyTrim(active);
        else if(context.state==='suspended'&&canSound&&!report)void context.resume().catch(()=>{});
      };
    }catch{return}
  }
  if(!context)return;
  if(context.state!=='running'){
    if(context.state==='suspended')void context.resume().catch(()=>{});
    // Before connection, normal media playback remains available.
    return;
  }
  if(!outputs.has(v)){
    try{
      const gain=context.createGain();gain.gain.value=0;gain.connect(context.destination);
      const source=context.createMediaElementSource(v);source.connect(gain);
      outputs.set(v,{source,gain});
    }catch{return}
  }
  const control=outputs.get(v).gain.gain;
  control.cancelScheduledValues(0);
  control.setValueAtTime(10**(desiredDb/20),context.currentTime);
}
function preload(next){
  if(next?.proof.study)still(next.proof.study.image,next.proof.study.topic);
  if(next?.proof.menu&&!next.card)menuPictures(next.proof.menu);
  if(next?.proof.mips&&!next.card)texturePictures(next.proof.mips);
  if(next?.proof.pair&&!next.card)preparePair(next.proof);
  if(!next?.proof.isVideo)return;
  const url=videoUrl(next);
  if(standby.getAttribute('src')!==url){
    standby.muted=true;standby.pause();standby.src=url;
    if(next.proof.camera?.start)standby.currentTime=next.proof.camera.start;
  }
}
async function start(video){
  if(onAir&&muted)muted=false;
  if(video!==active||report)return;
  video.muted=muted||!canSound;
  applyTrim(video);
  try{await video.play()}
  catch(err){
    if(video!==active||err.name==='AbortError'||report)return;
    if(err.name==='NotAllowedError'&&canSound&&!muted&&!onAir){
      muted=true;$('sound').hidden=false;return start(video);
    }
    playbackFault(video);
  }
}
let opening=null,fullSlot=null;
function playbackFault(v){
  if(v!==active||report)return;
  showMeter(null);
  if(!fullSlot){$('fault').hidden=false;return}
  haltInputs();v.muted=true;v.pause();v.hidden=true;canSound=false;report=true;
  $('sound').hidden=true;$('fault').hidden=true;lastSecond='';
  $('menuFrames').replaceChildren(still(fullSlot.image,fullSlot.topic));
  $('menuFrames').hidden=false;
}
function finishStudy(v){
  if(!opening?.film||v!==active||v.hidden||!v.ended)return;
  showMeter(null);
  haltInputs();v.muted=true;v.hidden=true;canSound=false;report=true;
  $('sound').hidden=true;$('fault').hidden=true;
  $('menuFrames').replaceChildren(still(opening.image,opening.topic));
  $('menuFrames').hidden=false;lastSecond='';
}
function finishOpening(v){
  if(!opening||v!==active||!v.ended||v.hidden)return;
  showMeter(null);
  const o=opening;
  haltInputs();v.muted=true;v.hidden=true;canSound=false;report=true;
  $('sound').hidden=true;$('fault').hidden=true;
  channelArt.bar('frameGauge',o.presented,o.source);
  set('startupTitle',o.game);set('startupScope',o.scope);
  set('presented',o.presented+' / '+o.source);set('measured',o.fps.toFixed(2));
  set('startupAudio','640 × 480  ·  '+(o.sound?'SPU stereo  /  44.1 kHz':'Silent  /  No audio track'));
  $('startupStats').hidden=false;
}
$('sound').onclick=()=>{if(!canSound||report)return;muted=false;$('sound').hidden=true;void start(active)};
for(const v of [active,standby]){
  const interrupt=()=>{if(playbackSample?.video===v)resetPlayback()};
  v.onpause=v.onseeking=v.onwaiting=v.onemptied=interrupt;
  v.onended=()=>{interrupt();if(opening?.film)finishStudy(v);else finishOpening(v)};
  v.onplaying=()=>{
    if(v!==active||report){v.pause();v.muted=true;return}
    $('fault').hidden=true;showMeter(currentMeter);fit();
  };
  v.onerror=()=>playbackFault(v);
}
function cut(s,next,elapsed,fresh){
  haltInputs();
  currentMeter=null;showMeter(null);
  for(const v of [active,standby]){v.muted=true;v.pause();v.hidden=true}
  failures=0;lastMotion=performance.now();lastFrame=-1;
  // A full-slot recording follows the programme clock. Its image is for failure only.
  fullSlot=recording(s.proof.study)?s.proof.study:null;
  opening=s.proof.opening||(s.proof.study?.film&&!fullSlot?s.proof.study:null);$('startupStats').hidden=true;
  report=!s.proof.isVideo||!!(opening?.film&&elapsed>=opening.frames/30);
  canSound=!report&&s.proof.hasAudio===true&&!s.proof.camera&&
    (!fullSlot||(fullSlot.key==='playgears'||fullSlot.key==='dx9gears')&&fullSlot.sound===true);
  const trim=s.proof.trimDb;
  desiredDb=canSound&&Number.isFinite(trim)&&trim>=-24&&trim<=12?trim:0;
  showPage(s,fresh?s.card:null,[s],elapsed);$('sound').hidden=!canSound||!muted;
  if(report){
    $('fault').hidden=true;
    if(s.proof.data)for(const id of ['objects','textures','models','layers','triangles'])set(id,numbers.format(s.proof.data[id]));
    set('hash',s.proof.fingerprint.slice(0,16));
    preload(next);
    return;
  }
  const src=videoUrl(s);
  if(standby.getAttribute('src')===src)[active,standby]=[standby,active];
  if(active.getAttribute('src')!==src)active.src=src;
  active.hidden=false;
  // Preloaded openings start at frame zero on a normal switch. Only join in progress on a late connection.
  active.currentTime=opening&&elapsed<2?0:seekTime(s,elapsed);
  void start(active);preload(next);
}
function tick(){
  const ms=Date.now()+offset,now=ms/1000;
  set('clock',utc(ms)+' UTC');
  if(!plan)return;
  if(now>=plan.slides.at(-1).start+plan.slides.at(-1).seconds){
    // Keep only verified media if the clock server goes away. Never repeat a priority interrupt or stale editorial copy.
    const clips=plan.slides.filter(s=>s.proof.hasAudio===true&&!s.proof.opening&&!s.proof.study&&!s.priority);
    if(clips.length){
      let start=Math.floor(now/30)*30;
      plan={holding:true,version:0,slides:clips.map(s=>{const item={...s,start,first:null,second:null,programme:'Latest Proofs',format:'latest'};start+=item.seconds;return item})};
    }
  }
  const fresh=performance.now()-connectedAt<5000&&!plan.holding;
  const index=plan.slides.findIndex(x=>x.start<=now&&now<x.start+x.seconds);
  if(index<0){
    haltInputs();
    currentMeter=null;showMeter(null);document.body.removeAttribute('data-dx9');set('series','Helengine Demake Harnesses');
    for(const v of [active,standby]){v.muted=true;v.pause()}
    canSound=false;$('sound').hidden=true;
    opening=fullSlot=null;$('startupStats').hidden=true;
    $('fault').hidden=false;$('menuFrames').hidden=true;$('mips').hidden=true;$('frames').hidden=true;$('scan').hidden=true;$('links').setAttribute('hidden','');delete document.body.dataset.slate;$('report').hidden=true;$('explainer').hidden=true;$('tableReport').hidden=true;
    channelArt.explain(null,[]);
    set('question','');set('answer','');set('now-label','On now');
    set('show','Latest Proofs');set('wire','');set('timing','');set('tail','');set('ribbon','');
    set('next','—');set('countdown','');activeKey='';return;
  }
  const items=plan.slides.slice(index),s=items[0],next=items[1];
  const elapsed=now-s.start;
  const key=s.start+'-'+s.proof.id;
  if(key!==activeKey){activeKey=key;lastSecond='';cut(s,next,elapsed,fresh)}
  const frame=[Math.floor(now),plan.version,fresh,s.id,next?.id,items[2]?.id,s.proof.study?.key==='orbit'&&active.currentTime>=12].join('/');
  if(frame!==lastSecond){lastSecond=frame;draw(items,now,fresh);preload(next)}
  $('fill').style.transform='scaleX('+Math.min(1,elapsed/s.seconds)+')';
  if(report)return;
  if(opening&&active.ended){if(opening.film)finishStudy(active);else finishOpening(active);return}
  if(active.currentTime!==lastFrame&&!active.paused){
    lastFrame=active.currentTime;lastMotion=performance.now();
  }
  if(performance.now()-lastMotion>3100&&elapsed<s.seconds-1){
    lastMotion=performance.now();
    if(opening){void start(active);return}
    if(++failures<=2){
      active.load();active.currentTime=seekTime(s,elapsed);void start(active);
    }else{playbackFault(active)}
  }
  if(!opening&&!active.seeking&&active.readyState>=3&&Math.abs(active.currentTime-seekTime(s,elapsed))>.75)active.currentTime=seekTime(s,elapsed);
}
async function refresh(){
  if(loading||busy)return;
  loading=true;
  try{
    const sent=Date.now();
    const response=await fetch('/lineup.json',{cache:'no-store',signal:AbortSignal.timeout(2500)});
    if(!response.ok)return;
    const data=await response.json();
    if(!data.slides?.length)return;
    const delta=data.nowMs-(sent+Date.now())/2;
    if(!plan||Math.abs(delta-offset)>250)offset=delta;
    else offset+=.25*(delta-offset);
    plan=data;connectedAt=performance.now();tick();
  }catch{}finally{loading=false}
}
addEventListener('resize',fit);
document.fonts.ready.then(fit);
void refresh();
setInterval(refresh,1600);setInterval(tick,100);
