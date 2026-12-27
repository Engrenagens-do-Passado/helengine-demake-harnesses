'use strict';
const {chromium}=require(process.env.TEMP+'/node_modules/playwright');
const {execFileSync}=require('node:child_process');
const fs=require('node:fs'),path=require('node:path'),assert=require('node:assert/strict');
const root=process.argv[2],dll=process.argv[3],base='http://127.0.0.1:8817/';
const catalog=JSON.parse(execFileSync('dotnet',[dll,root,'--proofs'],{encoding:'utf8'}));
const additions=catalog.filter(p=>p.pair||p.scan||p.flow||p.mips);
assert.equal(additions.length,23);assert.equal(catalog.length,67+catalog.filter(p=>p.opening||p.menu||p.study).length);
const dir=path.join(root,'review','boards-'+Date.now());
fs.mkdirSync(dir,{recursive:true});console.log(dir);
(async()=>{
 const browser=await chromium.launch({channel:'chrome',args:['--disable-gpu','--autoplay-policy=no-user-gesture-required','--mute-audio']});
 const errors=[],log=[];
 try{
   const page=await browser.newPage({viewport:{width:1920,height:1080}});
   page.on('pageerror',e=>errors.push(['page',e.message]));
   await page.addInitScript(()=>{window.setInterval=()=>0});
   for(const [file,mime] of Object.entries({'index.html':'text/html','playout.js':'text/javascript','studio.css':'text/css'})){
     await page.route(file==='index.html'?base+'?air':base+file,r=>r.fulfill({path:path.join(path.dirname(dll),'screen',file),contentType:mime+'; charset=utf-8'}));
   }
   for(const p of additions.filter(p=>p.pair||p.mips)){
     for(const key of p.pair?[p.pair.referencePng,p.pair.demakePng]:[p.mips.large.png,p.mips.small.png]){
       const response=await page.request.get(base+'stills/'+key+'.png');
       assert.equal(response.status(),200);assert.equal(response.headers()['content-type'],'image/png');
       assert.equal(require('node:crypto').createHash('sha256').update(await response.body()).digest('hex'),key);
     }
   }
   for(const name of ['stills/'+'0'.repeat(64)+'.png','mipmaps/samples.json','stills/samples.json','stills/frameset.png','frameset.json','review/proofs/frameset.json']){
     assert.equal((await page.request.get(base+name)).status(),404);
   }
   await page.goto(base+'?air');await page.waitForFunction(()=>!!plan);
   await page.evaluate(async()=>{
     busy=true;
     await document.fonts.ready;
     window.render=(a,b,sec=4,card=null,fresh=true)=>{
       const t=1797556600;
       const item=(proof,start)=>({start,seconds:proof.seconds,proof,programme:'Latest Proofs',id:proof.id,label:proof.label,position:1,format:'latest',block:0});
       const s=item(a,t),n=item(b,t+a.seconds);s.card=card;
       cut(s,n,sec,fresh);draw([s,n],t+sec,fresh);fit();
       set('clock',utc((t+sec)*1000)+' UTC');$('fill').style.transform='scaleX('+(sec/a.seconds)+')';
     };
   });
   const tests=[[1920,1080],[1280,720],[1024,768],[768,576],[740,390],[390,844],[320,640]];
   for(const [width,height] of tests){
     await page.setViewportSize({width,height});
     for(const p of additions){
       const next=catalog.find(q=>q.hasAudio&&q.platform.key!==(p.platform.key==='ps1'?'ps1':'psp'));
       const id=p.mips?'mip-'+p.platform.key+'-'+p.mips.export:p.flow?'links-'+p.platform.key:p.pair?.clip||'catalog';
       await page.evaluate(([a,b])=>render(a,b),[p,next]);
       if(p.mips)await page.waitForFunction(()=>[...document.querySelectorAll('#mips img')].length===2&&[...document.querySelectorAll('#mips img')].every(i=>i.complete&&i.naturalWidth>0));
       if(p.pair)await page.waitForFunction(()=>[...document.querySelectorAll('#frames img')].length===2&&[...document.querySelectorAll('#frames img')].every(i=>i.complete&&i.naturalWidth>0));
       const x=await page.evaluate(async()=>{
         await document.fonts.ready;fit();
         await new Promise(r=>requestAnimationFrame(()=>requestAnimationFrame(r)));
         const faults=[];
         const vis=el=>el.getBoundingClientRect().width>0&&el.getBoundingClientRect().height>0;
         const box=el=>el.getBoundingClientRect();
         const parent=document.querySelector('section');
         const r=box(parent);let maxImageArea=0;
         for(const el of document.querySelectorAll('#mips img,#mips figcaption,#frames figcaption,#frames b,#frames span,#frames img,#scan h1,#scan table,#scan th,#scan td,#scanScope,#show,#next,#wire,#now-label,header,.coming,.source')){
           if(!vis(el))continue;
           if(el.scrollWidth>el.clientWidth+2&&el.clientWidth>0)faults.push('width '+(el.id||el.className||el.tagName));
           const b=box(el);
           if(parent.contains(el)&&(b.top<r.top-1||b.bottom>r.bottom+1||b.left<r.left-1||b.right>r.right+1))faults.push('section '+(el.id||el.tagName));
           if(el.tagName==='IMG')maxImageArea+=b.width*b.height;
         }
         const slate=document.body.dataset.slate;
         if(slate==='mips'){
           const [a,b]=document.querySelectorAll('#mips img');
           if(a.naturalWidth!==512||b.naturalWidth!==32||getComputedStyle(b).imageRendering!=='pixelated')faults.push('mip image');
           if(!vis(a)||!vis(b)||!$('wire').textContent.includes('Game by')||!$('highMip').textContent.includes('TFC')||!$('lowMip').textContent.includes('UPK'))faults.push('labels');
           if($('proof').dateTime!=='2026-12-18'||!$('method').textContent.includes('Offline'))faults.push('proof scope');
         }else if(slate==='pair'){
           if(!['pcDate','demoDate','demoPort','logo'].every(id=>vis($(id))))faults.push('labels or logo missing');
           if(maxImageArea<.44*r.width*r.height)faults.push('small picture');
           if($('pcDate').dateTime!=='2026-12-16'||$('demoDate').dateTime!=='2026-12-17')faults.push('date');
           if(!$('now-label').innerText.toLowerCase().includes('emulation'))faults.push('emulation');
           if(!$('demoPort').innerText.includes($('method').textContent.split(' / ')[1]))faults.push('emulator');
         }else if(slate==='catalog'){
           if($('scanRows').children.length!==7||$('readSum').innerText!=='13,815'||$('testedSum').innerText!=='13,884'||$('errorSum').innerText!=='69')faults.push('table');
         }else if(slate==='links'){
           const svg=$('links');
           if(!vis(svg)||!svg.textContent.includes('Offline')||!$('proof').dateTime||!$('method').textContent.includes('PC'))faults.push('scope');
           for(const t of svg.querySelectorAll('text')){
             const b=t.getBBox();
             if(b.x<0||b.x+b.width>1200||b.y<0||b.y+b.height>675)faults.push('overflow '+t.textContent);
             if(t.getAttribute('class')==='caption'&&b.y>150&&b.y<570&&b.width>350)faults.push('node '+t.textContent);
           }
         }else faults.push('unexpected slate');
         if(document.documentElement.scrollWidth>innerWidth+2)faults.push('viewport');
         if(![active,standby].every(v=>v.paused&&v.muted&&v.hidden)||!$('fault').hidden)faults.push('unexpected playback');
         return {slate,faults};
       });
       if(x.faults.length)errors.push([width,id,x.faults]);
       log.push({width,height,id,...x});
       if([1920,1280,390].includes(width))await page.screenshot({path:path.join(dir,width+'-'+id+'.png'),fullPage:true,animations:'disabled'});
     }
   }
   await page.evaluate(([game,pair])=>{
     render(pair,game,13,null,true);
     if(!$('now-label').innerText.toLowerCase().includes('emulation')||$('frames').hidden)throw Error('late cue concealed emulation');
     render(game,{...pair});
     const n={start:0,seconds:pair.seconds,proof:pair,programme:'Latest Proofs',id:pair.id,label:pair.label,position:1,format:'latest',block:0};
     const copy={id:'qa',title:'Private preview',text:'Offline check',reviewed:'2026-12-18'};
     draw([{...n,proof:game},{...n,start:game.seconds,card:copy}],1,true);
     if(!$('nextLogo').parentElement.hidden)throw Error('future fallback logo on editorial text');
     render(pair,game,3,copy,true);
     if(!$('frames').hidden||!$('logo').hidden||$('explainer').hidden)throw Error('approval fallback shown behind card');
     render(pair,game,4,null,false);
     if($('frames').hidden||!$('explainer').hidden||$('question').innerText!=='')throw Error('revoked text still present');
     render(game,pair);
     if(!$('frames').hidden||!$('scan').hidden||active.hidden||$('nextLogo').hidden)throw Error('game transition');
   },[catalog.find(p=>p.hasAudio),additions[0]]);
   console.log('Views',log.length,'errors',errors.length);
   if(errors.length)console.log(JSON.stringify(errors.slice(0,8)));assert.equal(errors.length,0);
 }finally{fs.writeFileSync(path.join(dir,'results.json'),JSON.stringify({log,errors},null,1));await browser.close()}
})().catch(e=>{console.error(e.message);process.exitCode=1});
