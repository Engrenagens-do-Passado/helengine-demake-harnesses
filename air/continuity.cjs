const fs=require('node:fs'),path=require('node:path'),assert=require('node:assert/strict'),{randomUUID}=require('node:crypto');
const w=process.env.TEMP,root=process.argv[2],proof=process.argv[3];
if(!/^C:\\sweet-temp\\/i.test(w))throw Error('test lease required');
const {chromium}=require(w+'/node_modules/playwright');
const base='http://127.0.0.1:8817/';
(async()=>{
 const b=await chromium.launch({channel:'chrome',args:['--disable-gpu','--autoplay-policy=no-user-gesture-required']});
 try{
 const p=await b.newPage({viewport:{width:1280,height:720}}),err=[];
 p.on('pageerror',e=>err.push(e.message));
 const dir=path.join(root,'review','test-urgent-'+Date.now());fs.mkdirSync(dir);console.log(dir);
 const snap=async s=>{await p.screenshot({path:dir+'/'+s+'.png'});console.log(s,await p.evaluate(()=>[activeKey,active.paused,standby.paused,active.muted,standby.muted,$('proof').textContent,$('ribbon').textContent,$('timing').textContent]))};
 await p.goto(base+'?air');
 await p.waitForFunction(()=>plan&&active.currentTime>.12&&!active.paused&&!active.muted&&active.webkitAudioDecodedByteCount>0);
 await snap('recorded');
 const before=await (await p.request.get(base+'lineup.json')).json();
 if((before.nowMs/1000)%30>26)await p.waitForTimeout(4500);
 const slots=(await (await p.request.get(base+'lineup.json')).json()).slides;
 const token=randomUUID().replaceAll('-','');
 const file=path.join(w,'air-test-run','review','requests',token);
 fs.writeFileSync(file+'.journal',JSON.stringify({token,id:proof,requested:Math.floor(Date.now()/1000)}));fs.renameSync(file+'.journal',file+'.request');
 await p.waitForFunction(()=>plan.slides[2].priority,null,{timeout:6000});
 const after=await p.evaluate(()=>plan.slides);
 assert.deepEqual(after.slice(0,2),slots.slice(0,2));
 assert.equal(after[2].proof.id,proof);assert.equal(after[2].start,slots[2].start);
 assert.equal(after[3].proof.id,slots[2].proof.id);
 assert.equal(after[3].start,slots[2].start+15);
 await snap('forecast');
 await p.waitForFunction(()=>report&&$('report').hidden===false,null,{timeout:68000});
 await p.waitForTimeout(600);await snap('report');
 for(let i=0;i<11;i++){
  assert(await p.evaluate(()=>report&&$('objects').textContent==='5,195'&&$('basis').textContent==='Verified'&&[...document.querySelectorAll('video')].every(v=>v.muted&&v.paused&&v.hidden)));
  await p.waitForTimeout(1060);
 }
 await p.waitForFunction(()=>!report&&!active.paused&&!active.muted&&active.currentTime>.25&&active.webkitAudioDecodedByteCount>0,null,{timeout:8500});
 await snap('resumed');
 assert(await p.evaluate(()=>standby.muted&&standby.paused&&!$('logo').hidden&&$('basis').textContent==='Recorded'&&$('fault').hidden));
 assert.deepEqual(err,[]);console.log('PASS authentic running clock +2, 15 s report, silence, dated proof, following clip audio');
 }finally{await b.close()}
})().catch(e=>{console.error(e);process.exitCode=1});