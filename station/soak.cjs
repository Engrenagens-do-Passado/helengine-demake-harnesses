const {chromium}=require(process.env.TEMP+'/node_modules/playwright');
const assert=require('node:assert/strict');
(async()=>{
  const browser=await chromium.launch({channel:'chrome',args:['--autoplay-policy=no-user-gesture-required','--disable-gpu']});
  try{
    const p=await browser.newPage({viewport:{width:1920,height:1080}});
    await p.goto('http://127.0.0.1:8798/');
    await p.waitForFunction(()=>!!plan&&active.readyState>=3&&!active.paused);
    const report=await p.evaluate(async()=>{
      const errors=[],timeline=[];
      let readings=0,last='',maxDrift=0;
      const end=Date.now()+66500;
      while(Date.now()<end){
        const now=(Date.now()+offset)/1000, pos=now%30;
        if(pos>1 && pos<29.8 && Math.abs(pos-15)>.3){
          const m=now>=plan.next.start?plan.next:plan.current;
          const selected=m.slots[Math.floor((now-m.start)/30)];
          if(!selected)errors.push('minute');
          else {
            const clip=active.getAttribute('src');
            const state=clip+' '+(pos<15?'intro':'close');
            if(state!==last){
              timeline.push([$('clock').textContent,clip,title.textContent,active.muted,standby.paused,active.webkitAudioDecodedByteCount]);
              last=state;
            }
            if(clip!==media(selected)||active.paused||active.muted||!standby.paused||!standby.muted||active.webkitAudioDecodedByteCount===0) errors.push('playout '+state);
            if(title.textContent!==selected.story.headline||$('copy').textContent!==(pos<15?selected.story.open:selected.story.close)||!$('fault').hidden)errors.push('story '+state);
            if(!$('next').textContent.includes((m===plan.current&&pos>=0&&now-m.start<30?m.slots[1]:plan.next.slots[0]).story.tease)&&m===plan.current)errors.push('tease '+state);
            maxDrift=Math.max(maxDrift,Math.abs(pos-active.currentTime));
            readings++;
          }
        }
        await new Promise(r=>setTimeout(r,250));
      }
      return {timeline,readings,errors:[...new Set(errors)],maxDrift};
    });
    console.log(JSON.stringify(report));
    assert.equal(report.errors.length,0);
    assert(report.readings>200&&report.timeline.length>=5&&report.maxDrift<1);
  }finally{await browser.close()}
})().catch(e=>{console.error(e);process.exitCode=1});