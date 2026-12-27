const {chromium}=require(process.env.TEMP+'/node_modules/playwright');
const fs=require('fs'),assert=require('assert');
(async()=>{
 const root=process.argv[2];
 const edition=JSON.parse(fs.readFileSync(process.argv[3]||root+'/edition.json'));
 const browser=await chromium.launch({channel:'chrome', args:['--autoplay-policy=no-user-gesture-required','--disable-gpu']});
 try {
 const p=await browser.newPage({viewport:{width:1280,height:720}});
 p.on('pageerror',e=>console.log('Page error',e.message));
 await p.goto('http://127.0.0.1:8798/');
 await p.waitForFunction(()=>!!plan&&active.currentTime>0&&!active.paused&&active.readyState>=3,null,{timeout:8000});
 await p.evaluate(()=>document.fonts.ready);
 const playback=()=>p.evaluate(()=>[active.getAttribute('src'),active.currentTime,active.muted,standby.paused,active.webkitAudioDecodedByteCount]);
 console.log(await playback());
 const join=await playback();
 assert(!join[2]&&join[3]);
 await p.waitForTimeout(900);
 assert((await playback())[1]!==join[1]);
 const dir=root+'/review/'+Date.now();
 fs.mkdirSync(dir);
 console.log(dir);
 await p.screenshot({path:dir+'/actual.png'});
 await p.evaluate(e=>{
  window.sample=e;
  window.slot=(i)=>{
   const story=sample.stories[i],port=story.clip.split('-')[0], [platform,app]=sample.platforms[port];
   return {story,platform,method:(port==='windows'?'Native test':'Emulation')+'  /  '+app,first:sample.wire[i%sample.wire.length],second:sample.wire[(i+1)%sample.wire.length]};
  };
  window.stage=(i,at)=>{
   const time=Date.now();
   const start=Math.floor(time/60000)*60;
   plan={current:{start,slots:[slot(i),slot((i+1)%30)]},next:{start:start+60,slots:[slot((i+2)%30),slot((i+3)%30)]}};
   offset=(start+at)*1000-time;
   slotId=-1;
   trying=true;
   update();
  };
  stage(0,19);
 },edition);
 await p.waitForFunction(()=>active.readyState>=3&&!active.paused&&active.currentTime>19);
 const marks=await p.evaluate(async()=>{
  const decoded=new Set();
  for(let i=0;i<30;i++){
    const a=slot(i),b=slot((i+1)%30);
    draw(a,b,0);
    for(const [img,expected] of [[$('logo'),a],[$('nextLogo'),b]]){
       await img.decode();
       const port=expected.story.clip.split('-')[0];
       if(!img.naturalWidth||!img.src.endsWith('/logos/'+port+'.svg')||!img.alt.includes(expected.platform))throw Error('Logo '+port);
       decoded.add(port);
    }
  }
  draw(slot(0),slot(1),19);
  return [...decoded];
 });
 console.log('Current + next logos',marks);
 assert.equal(marks.length,10);
 for(const [width,height,theme] of [[1280,720,'light'],[1280,720,'dark'],[390,844,'light'],[390,844,'dark'],[1920,1080,'dark'],[320,640,'light'],[280,550,'dark']]){
  await p.setViewportSize({width,height});await p.emulateMedia({colorScheme:theme});
  await p.screenshot({path:dir+'/'+width+theme+'.png',fullPage:true});
  const issues=await p.evaluate(()=>{
   const issues=[];
   for(let i=0;i<30;i++)for(const t of [0,16]){
     draw(slot(i),slot((i+1)%30),t);
     for(const s of ['aside','header','footer','main','body','h1','.coming','.source']){
       const el=document.querySelector(s);
       if((s==='aside' && $('copy').getBoundingClientRect().bottom>el.getBoundingClientRect().bottom) || (s!=='h1' && el.scrollHeight>el.clientHeight+1)||el.scrollWidth>el.clientWidth+1 || (s==='h1' && el.getBoundingClientRect().bottom > $('copy').getBoundingClientRect().top))issues.push([i,t,s,el.scrollHeight-el.clientHeight,el.scrollWidth-el.clientWidth]);
     }
   }
   const portrait=document.querySelector('.hero img').getBoundingClientRect().width;
   for(const g of document.querySelectorAll('.doodles > g')){
     const width=parseFloat(getComputedStyle(g).strokeWidth);
     if(Math.abs(width-portrait*1.8/640)>.002)issues.push(['portrait stroke',width,portrait]);
   }
   for(const b of sample.wire){
     $('wire').textContent=b.text;
     const f=document.querySelector('footer');
     if(f.scrollHeight>f.clientHeight+1||f.scrollWidth>f.clientWidth+1)issues.push(['news overflow',b.text]);
   }
   draw(slot(0),slot(1),0);
   return issues;
  });
  console.log(width,issues.length,issues.slice(0,6)); if(issues.length)process.exitCode=1;
 }
 await p.evaluate(()=>stage(0,29.3));
 await p.waitForFunction(()=>active.getAttribute('src')===media(slot(1))&&active.currentTime>.2,null,{timeout:5000});
 console.log('Automatic transition',await playback());
 await p.evaluate(()=>{active.pause();lastMotion=performance.now()-5000;update()});
 await p.waitForFunction(()=>active.readyState>=3&&!active.paused);
 console.log('Recovery',await playback());
 } finally {await browser.close()}
})().catch(e=>{console.error(e);process.exitCode=1})