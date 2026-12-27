'use strict';
// node air/meter-graphics.cjs [<channel root> <preview Air.dll>]
// With no arguments, exercise local layouts and a muted browser counter on one archived clip.
// With a preview, also test each archived video's actual metadata and the seven new files.
const fs=require('node:fs'),path=require('node:path'),assert=require('node:assert/strict');
const {execFileSync}=require('node:child_process');
const work=process.env.TEMP;
if(!/^C:[\\/]sweet-temp[\\/]/i.test(work))throw Error('Sweet Storage lease required');
const {chromium}=require(process.env.PLAYWRIGHT_MODULE||path.join(work,'node_modules/playwright'));
const [root,dll]=process.argv.slice(2);
const out=fs.mkdtempSync(path.join(work,'meters-'));
const base='http://127.0.0.1:8817/';
const manifest=JSON.parse(fs.readFileSync(path.join(__dirname,'../review/proofs/dx9-20261219/dx9.json'),'utf8'));
const replays=JSON.parse(fs.readFileSync(path.join(__dirname,'../review/proofs/replay-20261220/replay.json'),'utf8'));
const demos=manifest.map(({take,recorded,renderSeconds})=>{
  const {key}=take;
  return {id:key,clip:key,game:take.game,study:{...take,key,film:true},hasAudio:key==='dx9gears',
    seconds:30,date:recorded,isVideo:true,fingerprint:take.source,
    platform:{key:'windows',name:'Windows',method:'DirectX 9.0c',app:'Helengine'},
    meter:{label:'EXPORT',fileFps:30,renderFps:+(take.frames/renderSeconds).toFixed(2),hardware:'RTX 4090 · Ryzen 7 9800X3D',api:'Windows · DirectX 9.0c'}};
});
assert.equal(demos.length,7);
const cases=['PRESENT','CAPTURE','PLAYBACK'].map((label,i)=>({
  ...demos[0],id:'fixture-'+label,study:null,clip:'fixture-'+label,hasAudio:false,
  opening:i===0?{game:'PS1',scope:'Opening',sound:false,presented:300,source:450,fps:23.6}:null,
  camera:i===1?{start:1,renderSeconds:35,duration:36,shot:'Editor'}:null,label:'Fixture',section:'Test',
  meter:{label,fileFps:i===1?null:29.97,renderFps:i===2?null:23.6,
    hardware:['PlayStation 3','PC · GPU unknown','PC'][i],api:['DuckStation · Emulation','Windows · DirectX 11','Emulation'][i]}
}));
const errors=[];
async function prepare(browser,real,air){
  const page=await browser.newPage({viewport:{width:1920,height:1080},reducedMotion:'reduce'});
  page.on('pageerror',e=>errors.push(e.message));
  page.setDefaultTimeout(9000);
  await page.addInitScript(synthetic=>{
    window.setInterval=()=>0;
    if(synthetic){
      HTMLMediaElement.prototype.play=async function(){this.dispatchEvent(new Event('playing'))};
      HTMLMediaElement.prototype.pause=function(){};
      HTMLMediaElement.prototype.load=function(){};
      window.AudioContext=undefined;
    }
  },!real);
  await page.route('**/*',route=>{
    const url=route.request().url();
    if(!url.startsWith(base))return route.abort();
    const name=new URL(url).pathname.slice(1)||'index.html';
    if(name==='lineup.json')return route.fulfill({json:{slides:[]}});
    if(real==='archive'&&name==='media/playgears.mp4')
      return route.fulfill({path:path.join(__dirname,'../review/proofs/play-20261219/playgears.mp4'),contentType:'video/mp4'});
    if(real===true)return route.continue();
    if(name.startsWith('media/'))return route.abort();
    if(!/^(?:logos\/)?[a-z\d.-]+$/i.test(name))return route.abort();
    const folder=['playout.js','art.js','index.html','studio.css'].includes(name)?'screen':'../channel';
    return route.fulfill({path:path.join(__dirname,folder,name)});
  });
  await page.goto(base+(air?'?air':''));
  await page.evaluate(async synthetic=>{
    busy=true;
    if(synthetic){
      for(const video of [active,standby])video.onerror=null;
    }
    await document.fonts.ready;
    set('clock','18:59:59 UTC');
    window.slot=(proof,start=0)=>({proof,id:proof.id,seconds:proof.seconds,start,format:'latest',programme:'Latest Proofs',position:1,block:1});
    window.place=(a,b)=>{
      const s=slot(a),n=slot(b||a,a.seconds);
      cut(s,n,0,true);draw([s,n],0,true);
    };
    window.checkMeter=()=>{
      fit();
      const faults=[];
      const frame=active.getBoundingClientRect(),bar=document.querySelector('header').getBoundingClientRect();
      for(const id of ['fpsMeter','rigMeter','hardware','api','renderFps','rateLabel','fileFps','mode','clock']){
        const el=$(id),r=el.getBoundingClientRect();
        if(el.scrollWidth>el.clientWidth+2||r.left<bar.left-1||r.right>bar.right+1||r.bottom>frame.top+1)
          faults.push([id,'bounds',r.toJSON(),el.clientWidth,el.scrollWidth]);
      }
      const word=document.querySelector('.wordmark').getBoundingClientRect();
      for(const id of ['fpsMeter','rigMeter','mode','clock']){
        const r=$(id).getBoundingClientRect();
        if(word.left<r.right&&r.left<word.right&&word.top<r.bottom&&r.top<word.bottom)
          faults.push([id,'overlaps wordmark']);
      }
      for(const id of ['show','series','gameName','now-label','wire','tail','method']){
        const el=$(id),box=el.closest('.source,footer,.facts').getBoundingClientRect();
        if(!el.offsetWidth)continue;
        const range=document.createRange();range.selectNodeContents(el);
        for(const r of range.getClientRects())if(r.left<box.left-2||r.right>box.right+2||r.top<box.top-2||r.bottom>box.bottom+2)
          faults.push([id,'caption',r.toJSON(),box.toJSON()]);
      }
      if(Math.abs(frame.width*9/16-frame.height)>1||getComputedStyle(active).objectFit!=='contain')faults.push('frame');
      if(!standby.muted||!standby.hidden)faults.push('standby');
      if($('fpsMeter').hidden||$('rigMeter').hidden||report||active.hidden)faults.push('missing');
      if(document.documentElement.scrollWidth>innerWidth+1)faults.push('page');
      return faults;
    };
    window.clearMeters=()=>['fpsMeter','rigMeter'].every(id=>$(id).hidden)&&['hardware','api','rateLabel','renderFps','fileFps'].every(id=>!$(id).textContent);
  },!real);
  return page;
}
async function fixture(browser,air){
  const page=await prepare(browser,false,air);
  const all=[...demos,...cases];
  for(const [width,height] of [[1920,1080],[1280,720],[1024,768],[768,576],[740,390],[390,844],[320,640]]){
    await page.setViewportSize({width,height});
    const faults=await page.evaluate(([all,air])=>{
      const issues=[];
      for(const [i,a] of all.entries()){
        place(a,all[(i+1)%all.length]);
        const m=a.meter;
        for(const key of ['api','hardware','fileFps','renderFps','rateLabel']){
          if($(key).textContent!==String(m[key==='rateLabel'?'label':key]??'—'))issues.push([key,a.id,$(key).textContent]);
        }
        if(a.study&&($('mode').textContent!==(air?'DX9':'Preview')||!$('series').textContent.startsWith('Original game')||
          $('show').textContent!==a.study.topic||!$('now-label').textContent.includes('Virtual input demo')||
          $('wire').textContent.includes('excerpts')||!$('wire').textContent.includes('900 frames')||
          canSound!==(a.id==='dx9gears')||active.muted===canSound))issues.push(['study',a.id]);
        issues.push(...checkMeter());
        if(issues.length)break;
      }
      return issues;
    },[all,air]);
    if(width===1920||faults.length){
      await page.evaluate(a=>place(a),demos[0]);
      await page.screenshot({path:path.join(out,'header-'+width+'-'+air+'.png'),clip:await page.locator('header').boundingBox()});
    }
    assert.deepEqual(faults,[],JSON.stringify({width,height,faults}));
  }
  const safe=await page.evaluate(([a,s])=>{
    place(a,s);
    playbackFault(active);
    if(!clearMeters()||!active.muted||!standby.muted||!report)return false;
    const image={...a,isVideo:false,hasAudio:false,study:{...a.study,film:false}};
    place(image,s);
    if(!clearMeters())return false;
    place(s,a);
    Object.defineProperty(active,'ended',{value:true,configurable:true});
    finishOpening(active);
    if(!clearMeters()||$('startupStats').hidden)return false;
    place({...a,meter:{label:'UNKNOWN',hardware:'C:\\private',api:'https://private',fileFps:-1,renderFps:99}});
    return ['hardware','api','fileFps','renderFps'].every(id=>$(id).textContent==='—');
  },[demos.at(-1),cases[0]]);
  assert(safe,'Stale, private or invalid meter');
  const old=await page.evaluate(a=>{
    const play={...a,study:{...a.study,key:'playgears'}};
    place(play,a);
    if($('ribbon').textContent!=='DX11'||!$('wire').textContent.includes('2 excerpts')||
      !$('next').textContent.endsWith('DX9')||!canSound||active.muted||$('series').textContent!=='Helengine Demake Harnesses')return false;
    const short={...a,hasAudio:false,study:{...a.study,key:'orbit',frames:720,sound:false}};
    place(short,play);
    Object.defineProperty(active,'ended',{value:true,configurable:true});
    finishStudy(active);
    return clearMeters()&&report&&!$('menuFrames').hidden&&active.muted&&standby.muted;
  },demos.at(-1));
  assert(old,'Old replay or end-of-study still');
  const playback=await page.evaluate(([p,next])=>{
    place(p,next);
    const v=active;
    let frame,cancelled=false;
    Object.defineProperties(v,{ended:{value:false,configurable:true},paused:{value:false,configurable:true},
      seeking:{value:false,configurable:true}});
    v.requestVideoFrameCallback=f=>{frame=f;return 77};
    v.cancelVideoFrameCallback=id=>{cancelled=id===77};
    const read=()=>$('renderFps').textContent;
    const send=(time,count)=>frame(time,{presentationTime:time,presentedFrames:count});
    showMeter(p.meter);
    send(0,1);send(250,7);
    if(read()!=='—')return false;
    send(500,16);send(750,17);
    if(read()!=='30.0')return false;
    send(1000,26);send(1500,36);send(2000,46);send(2500,56);
    draw([slot(p)],3,true);
    if(read()!=='20.0'||$('fileFps').textContent!=='29.97')return false;
    v.dispatchEvent(new Event('seeking'));
    if(!cancelled||read()!=='—')return false;
    v.dispatchEvent(new Event('playing'));
    send(3000,100);send(3750,117);
    if(read()!=='22.7')return false;
    const stale=frame;
    place(next,p);
    stale(4300,{presentationTime:4300,presentedFrames:143});
    return read()===String(next.meter.renderFps)&&$('rateLabel').textContent==='EXPORT'&&!playbackSample;
  },[cases.at(-1),demos[0]]);
  assert(playback,'Playback counter, seek or cut reset');
  await page.close();
}
async function archivedClock(browser){
  const page=await prepare(browser,'archive',false);
  const {take,recorded}=JSON.parse(fs.readFileSync(path.join(__dirname,'../review/proofs/play-20261219/play.json'),'utf8'))
    .find(x=>x.take.key==='playgears');
  const clip={id:take.key,clip:take.key,game:take.game,date:recorded,study:{...take,film:true},
    seconds:take.seconds,fingerprint:take.source,isVideo:true,hasAudio:false,
    platform:{key:'windows',name:'Windows',method:'Helengine',app:'DirectX 11'},
    meter:{label:'PLAYBACK',fileFps:take.frames/take.seconds,renderFps:null,hardware:'PC · GPU unknown',api:'Windows · DirectX 11'}};
  await page.evaluate(p=>place(p),clip);
  await page.waitForFunction(()=>Number($('renderFps').textContent)>0&&active.currentTime>1.1);
  const counter=await page.evaluate(()=>({rate:$('renderFps').textContent,file:$('fileFps').textContent,
    label:$('rateLabel').textContent,muted:active.muted&&standby.muted}));
  assert.match(counter.rate,/^\d+\.\d$/);
  assert.equal(counter.label,'PLAYBACK');assert.equal(counter.file,'30');assert(counter.muted);
  await page.close();
}
async function preview(browser){
  for(const name of ['index.html','studio.css','art.js','playout.js']){
    const response=await fetch(base+(name==='index.html'?'':name),{redirect:'error'});
    assert(response.ok&&Buffer.from(await response.arrayBuffer()).equals(fs.readFileSync(path.join(__dirname,'screen',name))),
      'Preview screen differs from source '+name);
  }
  const proofs=JSON.parse(execFileSync('dotnet',[dll,root,'--proofs'],{encoding:'utf8',maxBuffer:4000000}));
  const page=await prepare(browser,true,true);
  const videos=proofs.filter(p=>p.isVideo);
  assert.equal(proofs.filter(p=>!p.isVideo&&p.meter).length,0);
  const incoming=videos.filter(p=>p.study?.key.startsWith('dx9'));
  assert.deepEqual(incoming.map(p=>p.study.key).sort(),demos.map(p=>p.id).sort());
  let sampled=false;
  for(const [i,p] of videos.entries()){
    assert(p.meter?.label&&p.meter.hardware&&p.meter.api,p.id);
    await page.evaluate(([p,n])=>place(p,n),[p,videos[(i+1)%videos.length]]);
    await page.waitForFunction(()=>!active.paused&&!active.seeking&&active.readyState>=3&&active.currentTime>0&&$('fault').hidden);
    if(!sampled&&p.meter.label==='PLAYBACK'&&p.meter.renderFps===null){
      await page.waitForFunction(()=>Number($('renderFps').textContent)>0&&$('rateLabel').textContent==='PLAYBACK');
      sampled=true;
    }
    const result=await page.evaluate(()=>({faults:checkMeter(),hardware:$('hardware').textContent,api:$('api').textContent,
      file:$('fileFps').textContent,rate:$('renderFps').textContent,label:$('rateLabel').textContent,
      isolated:[...outputs].every(([v,o])=>o.gain.gain.value===0||v===active&&canSound&&!active.muted),
      canSound,muted:active.muted,source:active.currentSrc,credit:$('series').textContent,mode:$('mode').textContent}));
    assert.deepEqual(result.faults,[],p.id);
    assert.equal(result.hardware,p.meter.hardware);
    assert.equal(result.api,p.meter.api);
    const format=value=>value===null?'—':new Intl.NumberFormat('en-US',{maximumFractionDigits:2,useGrouping:false}).format(value);
    assert.equal(result.label,p.meter.label);
    assert.equal(result.file,format(p.meter.fileFps));
    if(p.meter.label!=='PLAYBACK'||p.meter.renderFps!==null)assert.equal(result.rate,format(p.meter.renderFps));
    assert.equal(result.canSound,p.hasAudio);
    assert(result.isolated,p.id);
    assert.equal(result.muted,!p.hasAudio);
    assert.equal(result.source,base+'media/'+p.clip+'.mp4');
    if(incoming.includes(p)){
      assert.equal(result.mode,'DX9');assert(result.credit.startsWith('Original game'));
      assert.equal(p.hasAudio,p.study.key==='dx9gears');
      assert.equal(p.fingerprint,replays.find(x=>x.take.key===p.study.key).take.source);
      assert.equal(p.study.recordedInput,true);
      assert.equal(p.meter.label,'PLAYBACK');
      assert.equal(p.meter.fileFps,30);
      assert.equal(p.meter.renderFps,null);
      assert.equal(await page.evaluate(()=>$('now-label').textContent.includes('Input replay')),true);
      assert.equal(await page.evaluate(()=>document.body.innerText.includes('Recorded input · 30 s · 900 frames')),true);
      assert.equal(p.study.frames,900);assert.equal(p.seconds,30);
      await page.waitForFunction(()=>active.currentTime>1.5&&Number($('renderFps').textContent)>0);
      await page.screenshot({path:path.join(out,p.study.key+'.png')});
    }
  }
  await page.close();
  console.log('Preview verified',videos.length,'videos, playback sampled',sampled);
}
(async()=>{
  const browser=await chromium.launch({channel:'chrome',chromiumSandbox:true,args:['--disable-gpu','--mute-audio','--autoplay-policy=no-user-gesture-required']});
  try{
    await fixture(browser,true);await fixture(browser,false);
    await archivedClock(browser);
    if(root&&dll)await preview(browser);
    assert.deepEqual(errors,[]);
  }finally{await browser.close()}
  console.log('PASS 140 layouts, DX9 routing, isolated media, absent rates, still and fault handling',out);
})().catch(e=>{console.error(out,e);process.exitCode=1});
