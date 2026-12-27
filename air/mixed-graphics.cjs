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
 await p.waitForFunction(()=>!!plan);
 const editionDir=path.join(w,'air7test','review','editor','editions');
 const files=fs.readdirSync(editionDir).filter(x=>/^\d+-[a-f0-9]{64}\.json$/.test(x)).sort();
 const checked=fs.readFileSync(path.join(editionDir,files.at(-1)));
 assert(files.at(-1).includes(require('node:crypto').createHash('sha256').update(checked).digest('hex')));
 const decisions=JSON.parse(checked);
 const cards=decisions.entries.filter(e=>e.copy.kind==='slide'&&e.status==='approved').map(e=>({id:e.copy.id,revision:e.revision,title:e.copy.title,text:e.copy.text,reviewed:e.updated.slice(0,10)}));
 const raw=JSON.parse(require('node:child_process').execFileSync('dotnet',[process.argv[3],root,'--proofs'],{encoding:'utf8'}));
 assert.equal(raw.filter(p=>p.pixels).length,3);
 assert.equal(raw.filter(p=>p.tables).length,6);
 const clips=(await p.request.get("http://127.0.0.1:8817/lineup.json")).ok();assert(clips);
 await p.evaluate(async ({cards,raw})=>{
    window.reel=structuredClone(plan.slides);
    const take=reel.find(x=>x.proof.hasAudio);
    if(!take)throw Error('Need mixed rehearsal');
    const base={...take,seconds:15,priority:false,position:2,first:null,second:null,proof:raw.find(p=>p.data)};
    window.qaCards=cards.map(card=>({...base,card,label:card.title,id:card.id}));
    window.qaTables=raw.filter(p=>p.tables||p.pixels||p.conversion).map(proof=>({...base,proof,id:proof.id,label:proof.label,card:null}));
 },{cards,raw});
 await p.evaluate(async()=>{busy=true;await document.fonts.ready;const sample=plan.slides.find(x=>x.proof.hasAudio);
 window.fake=['psp','ps3','windows','x360','n64','ps1','ps2','dc','gc','xbox'].map((key,i)=>{
    const s=structuredClone(sample);s.proof.platform={key,name:['PSP','PlayStation 3','Windows','Xbox 360','Nintendo 64','PlayStation','PlayStation 2','Dreamcast','GameCube','Xbox'][i],method:'Emulation',app:'DuckStation'};s.proof.section='Route choice';return s;
 });});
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
   const cases=[...qaCards,...qaTables,{...qaCards[0],card:{title:'W'.repeat(40),text:'W'.repeat(150),id:'long',reviewed:'2026-12-17'}}]
   function bounds(parent,child,item){
     const a=document.querySelector(parent).getBoundingClientRect(),b=document.querySelector(child).getBoundingClientRect();
     if(b.left<a.left-1||b.top<a.top-1||b.right>a.right+1||b.bottom>a.bottom+1)err.push([item,parent,child,[a.x,a.y,a.width,a.height],[b.x,b.y,b.width,b.height]])
   }
   for(const [index,first] of cases.entries()){
     const slides=structuredClone([first, ...cases.slice(index+1,index+2),...fake.slice(0,4)]);
     slides.forEach((x,k)=>{x.start=1800000000+k*15;x.priority=false;x.block=0});
     cut(slides[0],slides[1],2,true);draw(slides,1800000002,true);
     if(first.card){
        bounds('#explainer','#question',index);bounds('#explainer','#answer',index);
        if($('answer').textContent!==first.card.text||$('question').textContent!==first.card.title)err.push([index,'approved fields']);
     }else{
        bounds('#tableReport','.sheet',index);bounds('#tableReport','#gameTitle',index);bounds('#tableReport','.detail',index);
     }
     if(!active.paused||!active.muted||!standby.paused||!standby.muted)err.push([index,'audio']);
     for(const sel of ['body','header','.coming','.source','#show','#next','footer','aside']){
       const el=document.querySelector(sel);
       if(el.scrollWidth>el.clientWidth+2||el.scrollHeight>el.clientHeight+2)err.push([index,'slide',sel,el.scrollWidth-el.clientWidth,el.scrollHeight-el.clientHeight])
     }
     draw(slides,1800000004,false);
     if($('question').textContent||$('answer').textContent||!$('explainer').hidden)err.push([index,'withdrawal']);
   }
   return err;
  });
  console.log(width,failures.length,failures.slice(0,2),[...new Set(failures.map(f=>f[2]))]);if(failures.length)results.push(width);
  await p.evaluate(()=>{const slides=structuredClone(qaCards.concat(fake));draw(slides,slides[0].start+2,true)});
  await p.screenshot({path:path.join(dir,width+'.png'),fullPage:true});
 }
 await p.setViewportSize({width:1280,height:720});
 await p.evaluate(()=>{const i=plan.slides.findIndex(x=>x.proof.hasAudio);const s=plan.slides[i];offset=(s.start+16)*1000-Date.now();s.programme='Helengine News';s.format='news';s.first=s.second={date:'2026-12-17',text:'The prologue preview matched base colors for 580 of 755 material references.'};connectedAt=performance.now();lastSecond='';tick()});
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