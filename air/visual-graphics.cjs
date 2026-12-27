'use strict';
const fs=require('node:fs'),path=require('node:path'),assert=require('node:assert/strict');
const {execFileSync}=require('node:child_process');
const {chromium}=require(process.env.TEMP+'/node_modules/playwright');
const root=process.argv[2],dll=process.argv[3],url='http://127.0.0.1:8817/';
const proofs=JSON.parse(execFileSync('dotnet',[dll,root,'--proofs'],{encoding:'utf8'}));
const pixels=proofs.filter(p=>p.pixels),tables=proofs.filter(p=>p.tables);assert.equal(pixels.length,3);assert.equal(tables.length,6);
const cameras=proofs.filter(p=>p.camera),tex=proofs.find(p=>p.conversion),audio=proofs.find(p=>p.hasAudio);
assert.equal(proofs.filter(p=>p.hasAudio&&!p.opening&&!p.study).length,30);
assert.equal(cameras.length,3);assert(tex&&audio);
const dir=path.join(root,'review','visual-qa-'+Date.now());fs.mkdirSync(dir);
console.log(dir);
(async()=>{
 const browser=await chromium.launch({channel:'chrome',args:['--disable-gpu','--autoplay-policy=no-user-gesture-required']});
 try{
 const page=await browser.newPage({viewport:{width:1280,height:720}});
 const errors=[];page.on('pageerror',e=>errors.push(e.message));
 await page.addInitScript(()=>{window.setInterval=()=>0});
 const patch=path.join(path.dirname(dll),'screen','playout.js');
 await page.route('**/playout.js',r=>r.fulfill({path:patch,contentType:'text/javascript'}));
 await page.goto(url+'?air');
 await page.waitForFunction(()=>!!plan);
 await page.evaluate(async proofs=>{
   busy=true;await document.fonts.ready;
   let seq=0;window.entry=(proof,at=0)=>({
      start:at,seconds:proof.seconds,proof,id:proof.id,label:proof.label,programme:'Latest Proofs',block:0,position:1,format:'latest'
   });
   window.setScene=(p,t)=>{
      const clip=proofs.find(y=>y.hasAudio&&y.id!==p.id);
      const second=p.hasAudio?proofs.find(y=>y.camera):clip;
      const copy=[entry(p),entry(second,p.seconds),entry(clip,p.seconds+second.seconds)];
      cut(copy[0],copy[1],t,true);draw(copy,t,true);
   };
   window.measure=(p,t)=>{
     const x=entry(p),clip=entry(proofs.find(y=>y.hasAudio),p.seconds);
     draw([x,clip],t,true);
     const failures=[];
     for(const selector of ['body','header','.source','.facts','.coming','aside','footer','#show','#next','#wire','#tail','#tableReport','.sheet','.totals','.detail']){
       const el=document.querySelector(selector);
       if(el.scrollWidth>el.clientWidth+2||el.scrollHeight>el.clientHeight+2)failures.push([p.label,t,selector,el.scrollWidth-el.clientWidth,el.scrollHeight-el.clientHeight]);
     }
     if($('show').textContent!==p.label||$('proof').dateTime!==p.date||$('basis').textContent!==p.basis)failures.push(['wrong label or date',p.label]);
     if(p.camera&&($('mode').textContent!=='Editor'||$('method').textContent!=='Editor / DirectX 11'||$('logo').hidden))failures.push(['wrong capture label',p.id]);
     if(p.conversion||p.pixels||p.tables){
       const m=$('tableReport').getBoundingClientRect();
       for(const sel of ['.sheet','#edition','#gameTitle','.totals','.detail']){
         const b=document.querySelector(sel).getBoundingClientRect();
         if(b.left<m.left-1||b.top<m.top-1||b.right>m.right+1||b.bottom>m.bottom+1)failures.push(['clipped report',sel]);
       }
       if(p.pixels){
         if(document.body.dataset.slate!=='pixels'||$('gameTitle').textContent!==p.pixels.game||!$('edition').textContent.includes('Partial')||
           !$('revision').textContent.startsWith(numbers.format(p.pixels.examined))||$('examinedLabel').textContent!=='Not decoded')failures.push(['decode scope',p.id]);
         for(const [id,prop] of Object.entries({valid:'decoded',examined:'objectErrors',errors:'packageErrors',imports:'distinctImages',exports:'packages'}))
           if($(id).textContent!==numbers.format(p.pixels[prop]))failures.push([p.id,id]);
       }else if(p.tables){
         if(document.body.dataset.slate!=='tables'||$('revision').textContent!=='UE3 '+p.tables.revisions||$('gameTitle').textContent!==p.tables.game)failures.push(['table scope',p.id]);
         for(const id of ['valid','examined','errors','imports','exports'])if($(id).textContent!==numbers.format(p.tables[id]))failures.push([p.id,id]);
       }else if($('exportsLabel').textContent!=='Texture files written'||$('valid').textContent!=='507'||$('examined').textContent!=='507'||$('imports').textContent!=='584'||$('exports').textContent!=='0'||$('errors').textContent!=='0')failures.push(['wrong totals']);
     }
     return failures;
   };
 },proofs);
 for(const candidate of [audio,tex,...cameras,audio,...tables,...pixels,audio]){
    let start=candidate.camera?.start??0;
    const when=candidate.camera?5:2;
    await page.evaluate(([p,t])=>setScene(p,t),[candidate,when]);
    if(candidate.isVideo)await page.waitForFunction(({start,when})=>!active.paused&&active.readyState>=3&&!active.seeking&&active.currentTime>=start+when+.06&&$('fault').hidden,{start,when},{timeout:6500});
    else await page.waitForTimeout(60);
    const state=await page.evaluate(()=>({audible:[active,standby].filter(v=>!v.paused&&!v.muted).length,quiet:standby.paused&&standby.muted,muted:active.muted,
       decoded:active.webkitAudioDecodedByteCount>0,media:active.currentTime,tag:document.body.dataset.slate,visible:!active.hidden,hideSound:$('sound').hidden,fault:!$('fault').hidden}));
    const title=candidate.camera?.shot||state.tag+'-'+candidate.platform.key;
    console.log(title,Math.round(100*state.media)/100,'audible',state.audible,'fault',state.fault);
    assert.equal(state.audible,Number(candidate.hasAudio));assert(state.quiet&&state.hideSound&&!state.fault);
    assert.equal(state.visible,candidate.isVideo);assert.equal(state.muted,!candidate.hasAudio);
    if(candidate.hasAudio)assert(state.decoded);
    if(candidate.camera)assert(Math.abs(state.media-(start+when))<1.5);
    if(candidate.camera||candidate.conversion||candidate.pixels||candidate.tables){
      for(const [width,height] of [[1280,720],[390,844],[1920,1080],[320,640],[280,550],[1024,768]]){
        await page.setViewportSize({width,height});
        const failures=await page.evaluate(p=>[p.seconds-1,10,2].flatMap(t=>measure(p,t)),candidate);
        errors.push(...failures.map(e=>[width,...e]));
        if([1280,390].includes(width))await page.screenshot({path:path.join(dir,title.replaceAll(' ','-')+'-'+width+'.jpg'),quality:95,fullPage:true});
      }
      await page.setViewportSize({width:1280,height:720});
    }
 }
 for(const p of cameras){
   const res=await page.request.get(url+'media/'+p.id+'.mp4',{headers:{Range:'bytes=0-511'}});
   assert(res.status()===206&&(await res.body()).length===512);await res.dispose();
 }
 for(const name of [tex.id,...pixels.map(p=>p.id),...tables.map(p=>p.id),'unknown','approved.sha256','camera-2026-12-17-'+('f'.repeat(64))]){
   const r=await page.request.get(url+'media/'+name+'.mp4');assert.equal(r.status(),404);
 }
 console.log('six sizes / video, conversion, 6 tables and 3 texture audits / restricted byte ranges / failures',errors.length,errors.slice(0,4));
 assert.equal(errors.length,0);
 }finally{await browser.close()}
})().catch(e=>{console.error(e);process.exitCode=1})