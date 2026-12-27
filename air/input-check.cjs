'use strict';
// node air/input-check.cjs <channel root> <preview Air.dll>
// Use a running local preview only. No queue writes or production requests.
const fs=require('node:fs'),path=require('node:path'),assert=require('node:assert/strict');
const {execFileSync}=require('node:child_process'),{createHash}=require('node:crypto');
const work=process.env.TEMP;
if(!/^C:\\sweet-temp\\/i.test(work))throw Error('Sweet Storage lease required');
const {chromium}=require(process.env.PLAYWRIGHT_MODULE||path.join(work,'node_modules/playwright'));
const [root,dll]=process.argv.slice(2),url='http://127.0.0.1:8817/';
const out=fs.mkdtempSync(path.join(work,'inputs-'));
const catalog=JSON.parse(execFileSync('dotnet',[dll,root,'--proofs'],{encoding:'utf8'}));
const entries=catalog.filter(p=>p.study?.key.startsWith('play'));
assert.deepEqual(entries.map(p=>p.study.key).sort(),['playasilo','playchuvadebala','playdesonrado','playespeciais','playfio','playgears','playinfinito']);
const hash=b=>createHash('sha256').update(b).digest('hex');
const errors=[],checks=[];
async function verify(file,digest){
  const response=await fetch(url+file,{redirect:'error'});
  assert.equal(response.status,200,file);
  assert.equal(hash(Buffer.from(await response.arrayBuffer())),digest,file);
}
async function checkMode(browser,air){
  const page=await browser.newPage({viewport:{width:1920,height:1080}});
  page.on('pageerror',e=>errors.push(e.message));
  page.setDefaultTimeout(9000);
  // Freeze the private page clock so each test can address an exact point in the slot.
  await page.addInitScript(()=>{window.setInterval=()=>0});
  await page.goto(url+(air?'?air':''));
  await page.waitForFunction(()=>!!plan);
  await page.evaluate(async()=>{
    busy=true;
    await document.fonts.ready;
    window.slot=(proof,start=0)=>({proof,id:proof.id,seconds:proof.seconds,start,format:'latest',programme:'Latest Proofs',position:1,block:1});
    window.place=(a,b,at)=>{
      const s=slot(a),n=slot(b,a.seconds);
      cut(s,n,at,true);draw([s,n],at,true);
    };
    window.isolated=()=>standby.hidden&&standby.muted&&standby.paused&&
      (!outputs.has(standby)||outputs.get(standby).gain.gain.value===0);
  });
  for(const [i,a] of entries.entries()){
    const b=entries[(i+1)%entries.length];
    const replay=a.study.key==='playgears';
    await page.evaluate(([a,b])=>place(a,b,1.25),[a,b]);
    await page.waitForFunction(()=>!active.paused&&!active.seeking&&active.readyState>=3&&active.currentTime>=1.25);
    const data=await page.evaluate(async()=>{
      await Promise.all([$('logo').decode(),$('nextLogo').decode()]);
      fit();
      const overflow=['show','next','wire','now-label','gameName','tail'].filter(id=>{
        const el=$(id);
        return el.scrollWidth>el.clientWidth+2||el.scrollHeight>el.clientHeight+2;
      });
      return {label:$('now-label').textContent,game:$('gameName').textContent,topic:$('show').textContent,
        wire:$('wire').textContent,next:$('next').textContent,mode:$('mode').textContent,
        date:$('proof').dateTime,basis:$('basis').textContent,digest:$('tail').textContent,
        silent:active.muted,isolated:isolated(),duration:active.duration,src:active.currentSrc,
        visible:!active.hidden&&!report&&$('menuFrames').hidden&&$('fault').hidden,overflow};
    });
    checks.push({id:a.id,air,...data});
    assert.equal(data.mode,air?'DX11':'Preview');
    assert.equal(data.game,a.study.game);assert.equal(data.topic,a.study.topic);
    assert.equal(data.label,'On now · Helengine · '+(replay?'Input replay':'Virtual input demo'));
    assert.equal(data.next,b.study.game+' · '+(b.study.key==='playgears'?'Replay':'Demo'));
    assert.equal(data.wire,replay?'Recorded input · 2 excerpts':'Virtual controls · 30 s demo');
    assert.equal(data.digest,'SHA-256 '+a.fingerprint.slice(0,12));
    assert.equal(data.date,a.date);assert.equal(data.basis,'Recorded');
    assert.equal(data.src,url+'media/'+a.clip+'.mp4');
    assert(data.visible&&data.isolated&&data.silent===!replay&&Math.abs(data.duration-30)<.002,a.id);
    if(data.overflow.length)errors.push([a.id,'layout',data.overflow]);
    if(air)await page.screenshot({path:path.join(out,a.study.key+'.png'),animations:'disabled'});
    await page.evaluate(()=>{active.currentTime=29.78});
    await page.waitForFunction(()=>active.ended);
    assert(await page.evaluate(()=>!report&&$('menuFrames').hidden&&!active.hidden&&isolated()),'Unexpected end card');
    const fallback=await page.evaluate(async([a,b])=>{
      active.dispatchEvent(new Event('error'));draw([slot(a),slot(b,30)],29.9,true);
      const img=$('menuFrames').firstElementChild;await img.decode();
      return isolated()&&!canSound&&active.hidden&&active.paused&&active.muted&&report&&!$('menuFrames').hidden&&
        img.naturalWidth===1920&&img.naturalHeight===1080&&img.src.endsWith('/'+a.study.image+'.png')&&
        $('timing').textContent==='Silent'&&$('wire').textContent.includes('unavailable')&&
        [...outputs.values()].every(o=>o.gain.gain.value===0);
    },[a,b]);
    assert(fallback,'Invalid fallback '+a.id);
  }
  for(const [width,height] of [[1280,720],[1024,768],[768,576],[740,390],[390,844],[320,640]]){
    await page.setViewportSize({width,height});
    const faults=await page.evaluate(entries=>{
      const failures=[];
      for(const [i,a] of entries.entries()){
        // The video rectangle is fixed across the seven studies. Exercise every
        // title, date, next-item pairing and footer without restarting the feed.
        report=false;
        draw([slot(a),slot(entries[(i+1)%entries.length],30)],1,true);
        for(const selector of ['#show','#next','#wire','#now-label','#gameName','footer','.source','.coming']){
          const el=document.querySelector(selector);
          if(selector==='#next'){
            // At phone widths the font's descent can extend beyond its line box.
            // Check the actual text against the visible cue and surrounding logo.
            const range=document.createRange();range.selectNodeContents(el);
            const box=el.closest('.coming').getBoundingClientRect();
            const plate=$('nextLogo').parentNode.getBoundingClientRect();
            for(const r of range.getClientRects()){
              if(r.left<box.left-1||r.right>box.right+1||r.top<box.top-1||r.bottom>box.bottom+1||
                 r.left<plate.right&&r.right>plate.left&&r.top<plate.bottom&&r.bottom>plate.top||
                 r.bottom>el.getBoundingClientRect().bottom+1&&getComputedStyle(el).overflowY!=='visible')
                failures.push([a.id,'clipped or overlapping cue']);
            }
            continue;
          }
          if(el.scrollWidth>el.clientWidth+2||el.scrollHeight>el.clientHeight+2)failures.push([a.id,selector,el.scrollWidth-el.clientWidth,el.scrollHeight-el.clientHeight]);
        }
        if(document.documentElement.scrollWidth>innerWidth+1)failures.push([a.id,'page']);
      }
      return failures;
    },entries);
    if(faults.length)errors.push({air,width,height,faults});
    if(air&&width===740)await page.locator('.coming').screenshot({path:path.join(out,'cue-740.png')});
  }
  const reserve=catalog.find(p=>p.data),old=catalog.find(p=>p.study?.key==='orbit');
  assert(reserve&&old);
  const withdrawn=await page.evaluate(([reserve,old,a])=>{
    const x=slot(reserve),n=slot(a,15);
    x.card={title:'Withdrawal test',text:'Local preview',id:'test',reviewed:reserve.date};
    cut(x,n,0,true);draw([x,n],0,true);
    if($('explainer').hidden||$('question').textContent!==x.card.title)return false;
    draw([x,n],1,false);
    const clear=$('explainer').hidden&&!$('question').textContent&&!$('answer').textContent&&!$('cardArt').childElementCount&&
      !$('report').hidden&&$('menuFrames').hidden&&active.muted&&standby.muted;
    place(old,a,26);
    return clear&&report&&!$('menuFrames').hidden&&$('show').textContent==='Two texture caches'&&
      $('now-label').textContent.endsWith('Model inspection')&&!canSound;
  },[reserve,old,entries[0]]);
  assert(withdrawn,'Withdrawal or previous catalogue regression');
  await page.close();
}
(async()=>{
  console.log(out);
  await verify('playout.js',hash(fs.readFileSync(path.join(__dirname,'screen','playout.js'))));
  for(const p of entries){
    assert(p.study.frames===900&&p.seconds===30&&p.isVideo&&p.study.film);
    assert.equal(p.hasAudio,p.study.key==='playgears');assert.equal(p.hasAudio,p.study.sound);
    await verify('media/'+p.clip+'.mp4',p.fingerprint);
    await verify('stills/'+p.study.image+'.png',p.study.image);
  }
  const browser=await chromium.launch({channel:'chrome',chromiumSandbox:true,args:['--disable-gpu','--mute-audio','--autoplay-policy=no-user-gesture-required']});
  try{
    await checkMode(browser,true);await checkMode(browser,false);
    assert.deepEqual(errors,[]);
  }finally{
    await browser.close();
    fs.writeFileSync(path.join(out,'checks.json'),JSON.stringify({checks,errors},null,2));
  }
  console.log('PASS 7 clips + images verified, 14 label and fallback checks, 98 layouts, withdrawal, previous study, silent standby');
})().catch(e=>{console.error(e);process.exitCode=1});
