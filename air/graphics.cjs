const w=process.env.TEMP,root=process.argv[2];
const path=require('node:path'),fs=require('node:fs'),assert=require('node:assert/strict');
const {chromium}=require(w+'/node_modules/playwright');
(async()=>{
 const b=await chromium.launch({channel:'chrome',args:['--autoplay-policy=no-user-gesture-required','--disable-gpu']});
 try{
 const dir=path.join(root,'review','graphics-'+Date.now());fs.mkdirSync(dir);console.log(dir);
 const p=await b.newPage({viewport:{width:1280,height:720}}),errors=[];
 p.on('pageerror',e=>errors.push(e.message));
 // Stop timer races while drawing a single simulated frame. continuity.cjs tests the real clock.
 await p.addInitScript(()=>{window.setInterval=()=>0});
 await p.goto('http://127.0.0.1:8817/?air');
 await p.waitForFunction(()=>!!plan&&!active.paused&&active.currentTime>0);
 await p.evaluate(async()=>{busy=true;await document.fonts.ready;window.fake=structuredClone(plan.slides.filter(x=>x.proof.isVideo).slice(-10));});
 const results=[];
 for(const [width,height] of [[1280,720],[390,844],[1920,1080],[320,640],[280,550],[1024,768]]){
  await p.setViewportSize({width,height});
  const failures=await p.evaluate(async()=>{
   const set=new Set(),err=[];
   const names=['Latest Proofs','Campaign Replay','Scene Comparison','Helengine News','Platform Tour','W'.repeat(30)];
   const sample=structuredClone(window.fake);
   while(sample.length<12)sample.push(...structuredClone(sample));
   for(let i=0;i<10;i++){
     const slides=sample.slice(i).concat(sample.slice(0,i)),s=slides[0];
     s.programme=names[i%names.length];s.format=['latest','route','duel','news','relay'][i%5];
     s.first={date:'2026-12-17',text:'The prologue preview matched base colors for 580 of 755 material references.'};
     s.second={date:'2026-12-17',text:'W'.repeat(94)};
     slides.forEach((x,j)=>{x.block=j<10?0:1;x.start=1800000000+j*30;x.priority=false});
     slides[10].programme=names[(i+1)%names.length];
     for(const elapsed of [1,10,16,28]){
       draw(slides,s.start+elapsed,true);
       if(!set.has(s.proof.platform.key)){
         set.add(s.proof.platform.key);
         await $('logo').decode();await $('nextLogo').decode();
         if(!$('logo').naturalWidth||!$('nextLogo').naturalWidth)throw Error('logo');
         draw(slides,s.start+elapsed,true);
       }
       for(const selector of ['body','header','.source','.facts','.coming','aside','footer','#show','#next','#wire']){
          const el=document.querySelector(selector);
          if(el.scrollWidth>el.clientWidth+1||el.scrollHeight>el.clientHeight+1)err.push([i,elapsed,selector,el.scrollWidth-el.clientWidth,el.scrollHeight-el.clientHeight]);
       }
     }
   }
   if(set.size!==10)err.push(['logos',set.size]);
   return err;
  });
  console.log(width,failures.length,failures.slice(0,2),[...new Set(failures.map(f=>f[2]))]);if(failures.length)results.push(width);
  await p.evaluate(()=>{const slides=structuredClone(fake);draw(slides,slides[0].start+2,true)});
  await p.screenshot({path:path.join(dir,width+'.png'),fullPage:true});
 }
 await p.setViewportSize({width:1280,height:720});
 await p.evaluate(()=>{const s=plan.slides[0];offset=(s.start+16)*1000-Date.now();s.programme='Helengine News';s.format='news';s.first=s.second={date:'2026-12-17',text:'The prologue preview matched base colors for 580 of 755 material references.'};connectedAt=performance.now();lastSecond='';tick()});
 await p.waitForTimeout(350);
 await p.screenshot({path:path.join(dir,'news-simulation.png')});
 await p.evaluate(()=>{connectedAt=-99999;lastSecond='';tick()});
 assert(!await p.locator('body').innerText().then(x=>x.includes('Helengine News')||x.includes('580 of 755')));
 console.log('fail-closed expired editorial copy PASS');
 await p.evaluate(()=>{offset=(plan.slides.at(-1).start+70)*1000-Date.now();tick()});
 await p.waitForFunction(()=>!report&&!active.paused&&!active.muted&&active.currentTime>0&&plan.holding,null,{timeout:5000});
 assert(await p.evaluate(()=>plan.slides.every(s=>!s.priority&&!s.first&&!s.second&&s.programme==='Latest Proofs')));
 console.log('outage-only verified media loop PASS');
 assert.deepEqual(errors,[]);assert.deepEqual(results,[]);
 }finally{await b.close()}
})().catch(e=>{console.error(e.message);process.exitCode=1})