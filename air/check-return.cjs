'use strict';
const {chromium}=require(process.env.TEMP+'/node_modules/playwright');
const fs=require('node:fs'),path=require('node:path');
// One opt-in diagnostic of the authorized event. No profile, stream key or recording.
const videoId='GeYps5bcmrs',root=process.argv[2],seconds=Number(process.argv[3]||35);
if(!root||!path.isAbsolute(root)||!fs.existsSync(path.join(root,'approved.sha256'))||
   !Number.isInteger(seconds)||seconds<5||seconds>60)throw new Error('check-return.cjs <channel directory> [5..60 seconds]');
(async()=>{
 const b=await chromium.launch({channel:'chrome',headless:true,args:['--mute-audio','--disable-gpu','--autoplay-policy=no-user-gesture-required','--disable-background-media-suspend']});
 let logs=[];
 const report=(entry)=>{const sample={utc:new Date().toISOString(),...entry};logs.push(sample);if(entry.ready===true||entry.source)console.log(JSON.stringify(sample))};
 const dir=path.join(root,'review','audio-return');
 fs.mkdirSync(dir,{recursive:true});
 const out=path.join(dir,'public-'+Date.now()+'.json');
 try {
 const c=await b.newContext({viewport:{width:856,height:640},locale:'en-US'});
 const p=await c.newPage();
 await p.goto('https://www.youtube.com/watch?v='+videoId,{waitUntil:'domcontentloaded',timeout:30000});
 await p.waitForSelector('video.html5-main-video',{state:'attached',timeout:20000});
 for(let n=0;n<15;n++){
   const readiness=await p.evaluate(async()=>{
     const v=document.querySelector('video.html5-main-video'),m=document.querySelector('#movie_player');
     if(!v||!m)return {ready:false};
     const id=m.getVideoData?.()?.video_id,isAd=m.classList.contains('ad-showing');
     if(isAd||!id||v.readyState<2)return {ready:false,isAd,stage:v.readyState,err:m.getPlayerState?.()};
     v.muted=false;v.volume=1;await v.play().catch(()=>{});
     return {ready:true,id,stage:v.readyState,live:!!m.getVideoData?.()?.isLive,ad:isAd,paused:v.paused,muted:v.muted,bytes:v.webkitAudioDecodedByteCount};
   });
   if(n%4===0||readiness.ready)report(readiness);
   if(readiness.ready&&readiness.id===videoId&&readiness.live&&!readiness.paused)break;
   await p.waitForTimeout(1350);
 }
 const initial=await p.evaluate(async id=>{
   const m=document.querySelector('#movie_player'),v=document.querySelector('video.html5-main-video');
   if(m?.getVideoData?.()?.video_id!==id||!m.getVideoData()?.isLive||m.classList.contains('ad-showing')||!v||v.readyState<2)return {source:'no live playback',state:m?.getPlayerState?.(),mediaError:v?.error?.code};
   const a=new AudioContext();
   const scope=a.createAnalyser();scope.fftSize=4096;
   const source=a.createMediaElementSource(v);
   source.connect(scope);const gain=a.createGain();gain.gain.value=0;scope.connect(gain);gain.connect(a.destination);
   await a.resume();
   window.__ret={a,scope,source,gain,v,m,data:new Float32Array(scope.fftSize),base:v.webkitAudioDecodedByteCount};
   return {source:'player',hz:a.sampleRate,state:a.state,id:m.getVideoData().video_id,ready:v.readyState,mediaSrc:(v.currentSrc||'').startsWith('blob:')};
 },videoId);
 report(initial);
 if(initial.source!=='player')throw Error('Playback not confirmed');
 for(let i=0;i<seconds;i+=2){
    const obs=await p.evaluate(async id=>{
      let {a,scope,v,m,data,base,source,gain}=window.__ret;
      const fresh=document.querySelector('#movie_player video.html5-main-video');
      m=document.querySelector('#movie_player');
      if(!fresh||!m||!m.getVideoData?.()?.isLive||m.classList.contains('ad-showing')||m.getVideoData?.()?.video_id!==id)
        {await new Promise(r=>setTimeout(r,2000));return {ignored:true}}
      if(fresh!==v){
        source.disconnect();
        v=fresh;source=a.createMediaElementSource(v);source.connect(scope);
        base=v.webkitAudioDecodedByteCount;
        window.__ret={a,scope,v,m,data,base,source,gain};
      }
      if(v.paused||v.muted){v.muted=false;v.volume=1;await Promise.race([v.play().catch(()=>{}),new Promise(r=>setTimeout(r,1500))]);}
      if(a.state!=='running')await a.resume();
      let sum=0,max=0,ct=0;
      for(let t=0;t<20;t++){
        await new Promise(r=>setTimeout(r,100));
        if(m.getVideoData?.()?.video_id!==id||m.classList.contains('ad-showing'))return {ignored:true};
        scope.getFloatTimeDomainData(data);
        for(let z of data){sum+=z*z;max=Math.max(max,Math.abs(z));ct++}
      }
      return {time:+v.currentTime.toFixed(2),buffer:v.buffered.length?+(v.buffered.end(v.buffered.length-1)-v.currentTime).toFixed(2):null,
        ytState:m.getPlayerState?.(),ready:v.readyState,error:v.error?.code||0,connected:v.isConnected,muted:v.muted,
        bytes:v.webkitAudioDecodedByteCount-base,playing:!v.paused&&v.readyState>=3&&!v.muted,track:a.state,rms:+(10*Math.log10(Math.max(1e-12,sum/ct))).toFixed(1),peak:+(20*Math.log10(Math.max(1e-6,max))).toFixed(1)};
    },videoId);
    report(obs);
    if(obs.error||obs.connected===false||obs.time===0&&obs.ready===0)break;
 }
   const valid=logs.filter(s=>s.playing&&!s.error&&s.connected&&s.track==='running'&&Number.isFinite(s.peak)&&s.bytes>0);
   if(!valid.length)throw Error('No usable player measurements');
   console.log(JSON.stringify({id:videoId,receptionSamples:valid.length,aboveMinus60:valid.filter(s=>s.peak>-60).length,
      digitalSilence:valid.filter(s=>s.peak===-120).length,peak:Math.max(...valid.map(s=>s.peak)),
      gap:logs.some(s=>s.ignored||s.error||s.connected===false)}));
 } finally{
   await b.close();fs.writeFileSync(out,JSON.stringify(logs,null,2),{flag:'wx'});console.log(path.basename(out));
 }
})().catch(e=>{console.error(e.name,String(e.message).split('\n')[0].replace(/https?:\/\/\S+/g,'[url]').slice(0,135));process.exitCode=1});
