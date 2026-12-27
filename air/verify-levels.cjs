'use strict';
const {chromium}=require(process.env.PLAYWRIGHT_MODULE||process.env.TEMP+'/node_modules/playwright');
const {execFileSync}=require('node:child_process');
const fs=require('node:fs'),path=require('node:path'),assert=require('node:assert/strict');
const root=process.argv[2],dll=process.argv[3],base='http://127.0.0.1:8817/';
const catalog=JSON.parse(execFileSync('dotnet',[dll,root,'--proofs'],{encoding:'utf8'}));
const proof=catalog.filter(p=>p.hasAudio);
const quiet=catalog.filter(p=>!p.hasAudio);
assert.equal(proof.length,30+proof.filter(p=>p.opening||p.study).length);assert.equal(quiet.length,14+quiet.filter(p=>p.opening).length+quiet.filter(p=>p.pair||p.scan||p.flow||p.mips||p.menu||p.study).length);
const dir=path.join(process.env.TEMP,'chrome-'+Date.now());
fs.mkdirSync(dir,{recursive:true});
console.log(dir);
(async()=>{
 const browser=await chromium.launch({channel:'chrome',chromiumSandbox:true,args:['--disable-gpu','--autoplay-policy=no-user-gesture-required','--mute-audio']});
 const errors=[],log=[];
 try {
  const page=await browser.newPage({viewport:{width:1280,height:720}});
  page.on('pageerror',e=>errors.push(e.name));
  await page.addInitScript(()=>{window.setInterval=()=>0});
  await page.route('**/playout.js',r=>r.fulfill({path:path.join(path.dirname(dll),'screen','playout.js'),contentType:'text/javascript'}));
  await page.goto(base+'?air');
  await page.waitForFunction(()=>!!plan);
  await page.evaluate(async()=>{
    busy=true;
    await document.fonts.ready;
    window.take=(a,b)=>{
      const item=(proof,start)=>({start,seconds:proof.seconds,proof,programme:'Latest Proofs',id:proof.id,label:proof.label,position:1,format:'latest',block:0});
      const s=item(a,0),n=item(b,a.seconds);
      // Dishonored's legal notice has no signal at 4s. Sample its logo instead.
      const at=a.study&&a.hasAudio?(a.study.key==='batman'?47:20):a.id.startsWith('opening-dishonored-')?17:4;
      cut(s,n,at,true);draw([s,n],at,true);
    };
    window.watch=()=>{
      for(const v of [active,standby]){
        const o=outputs.get(v);
        if(!o||o.input)continue;
        o.input=context.createAnalyser();o.input.fftSize=8192;o.source.connect(o.input);
        o.output=context.createAnalyser();o.output.fftSize=8192;o.gain.connect(o.output);
      }
    };
    window.inspect=()=>{
      const read=(node)=>{
        const a=new Float32Array(8192);node.getFloatTimeDomainData(a);
        let max=0,sum=0;
        for(const value of a){max=Math.max(max,Math.abs(value));sum+=value*value;}
        return {max,sum};
      };
      const levels=[active,standby].map(v=>{
         const out=outputs.get(v);if(!out?.input)return {gain:0,before:0,after:0,max:0};
         const input=read(out.input),output=read(out.output);
         return {gain:out.gain.gain.value,before:input.sum,after:output.sum,max:output.max};
      });
      return {state:context?.state,active:levels[0],standby:levels[1],hush:standby.paused&&standby.muted&&standby.hidden,mode:document.body.dataset.slate,
        audible:[active,standby].filter(v=>!v.muted&&!v.paused).length,desired:desiredDb,db:levels[0].before&&levels[0].after?10*Math.log10(levels[0].after/levels[0].before):null,
        fault:!$('fault').hidden,visible:!active.hidden};
    };
  });
  const seq=[];
  for(let i=0;i<proof.length;i++){
    seq.push(proof[i]);
    const before=Math.floor(i*quiet.length/proof.length);
    seq.push(...quiet.slice(before,Math.floor((i+1)*quiet.length/proof.length)));
  }
  assert.equal(new Set(seq.map(x=>x.id)).size,catalog.length);
  for(let i=0;i<seq.length;i++){
    const a=seq[i],b=seq[(i+1)%seq.length];
    await page.evaluate(([a,b])=>take(a,b),[a,b]);
    if(a.isVideo)await page.waitForFunction(h=>!active.paused&&!active.seeking&&active.readyState>=3&&active.currentTime>=4.06&&(!h||context?.state==='running'&&outputs.has(active)),a.hasAudio,{timeout:6000});
    await page.evaluate(()=>watch());
    let x=null;
    for(let j=0;j<5;j++){
      await page.waitForTimeout(j===0?290:100);
      x=await page.evaluate(()=>inspect());
      if(!a.hasAudio||x.db!==null&&Math.abs(x.db-a.trimDb)<.1)break;
    }
    log.push({id:a.id,expected:a.trimDb,...x});
    if(!x.hush||x.standby.max>1e-8||x.standby.gain!==0||x.fault||x.visible!==a.isVideo||x.audible!==Number(a.hasAudio))
      errors.push([a.id,'isolation',x]);
    if(a.hasAudio){
      if(x.db===null||Math.abs(x.db-a.trimDb)>.1||Math.abs(x.active.gain-10**(a.trimDb/20))>1e-5||x.active.max>1)
        errors.push([a.id,'level',x]);
    }else if(x.active.max>1e-8||x.active.gain!==0||x.desired!==0)errors.push([a.id,'unexpected signal',x]);
  }
  const sample=proof.find(p=>p.id==='ps2');
  for(const trimDb of [100,-999,'4',null,undefined]){
    const check=await page.evaluate(([a,b])=>{take(a,b);return desiredDb;},[{...sample,trimDb},quiet[1]]);
    assert.equal(check,0);
  }
  console.log('Audible',log.filter(x=>x.audible).length,'silent',log.filter(x=>!x.audible).length,'faults',errors.length);
  console.log('Trim measured',log.filter(x=>x.db!==null).map(x=>x.id+' '+x.db.toFixed(1)).join(', '));
  if(errors.length)console.log(JSON.stringify(errors.slice(0,2)));
  assert.equal(errors.length,0);
 }finally{fs.writeFileSync(path.join(dir,'readings.json'),JSON.stringify({log,errors},null,1));await browser.close();}
})().catch(e=>{console.error(e.message);process.exitCode=1});
