'use strict';
const {chromium}=require(process.env.PLAYWRIGHT_MODULE||process.env.TEMP+'/node_modules/playwright');
const fs=require('node:fs'),assert=require('node:assert/strict'),path=require('node:path');
const [cardsPath,out,dll,root]=process.argv.slice(2);
const cards=JSON.parse(fs.readFileSync(cardsPath,'utf8').replace(/^\uFEFF/,''));
const cat=JSON.parse(require('child_process').execFileSync('dotnet',[dll,root,'--proofs'],{encoding:'utf8'}));
const reserve=cat.find(x=>x.data);
const cases=[...cards.map(x=>({id:x.id,p:reserve,card:{...x,illustrationKey:x.hash,reviewed:'2026-12-18'}})),{id:'edited',p:reserve,card:{id:cards[0].id,text:'Edited copy for layout testing.',title:'Edited copy',reviewed:'2026-12-18',illustrationKey:'no-match'}},
 ...cat.filter(p=>!p.isVideo||p.opening||p.study).map(p=>({id:p.id.split('-2026')[0]+'-'+p.platform.key+'-'+p.fingerprint.slice(0,5),p}))];
fs.mkdirSync(out,{recursive:true});
(async()=>{
const b=await chromium.launch({channel:'chrome',chromiumSandbox:true,args:['--disable-gpu','--mute-audio','--autoplay-policy=no-user-gesture-required']});
const errors=[],log=[];
try{
const page=await b.newPage();page.on('pageerror',e=>errors.push(e.message));
await page.addInitScript(()=>window.setInterval=()=>0);
await page.goto('http://127.0.0.1:8817/?air');
await page.waitForFunction(()=>!!plan);
await page.evaluate(async()=>{busy=true;await document.fonts.ready});
for(const [width,height] of [[1920,1080],[1280,720],[1024,768],[768,576],[740,390],[390,844],[320,640]]){
 await page.setViewportSize({width,height});
 for(const test of cases){
 const x=await page.evaluate(async({t,next})=>{
  const {id,p,card}=t;
  const slide=(proof,at)=>({start:at,id:proof.id,seconds:proof.seconds,proof,programme:'Latest Proofs',position:1,block:1,format:'latest'});
  const a=slide(p,0),n=slide(next,p.seconds),o=slide(next,p.seconds+30);
  if(card)a.card=card;
  if(p.opening||p.study?.film){
    cut(a,n,(p.opening?.videoSeconds??p.study.frames/30)-.23,true);
    await new Promise((resolve,reject)=>{const to=setTimeout(()=>reject(new Error('no ended')),4000);active.addEventListener('ended',()=>{clearTimeout(to);resolve()},{once:true})});
    if(p.study?.key.startsWith('play')){
      if(report||!$('menuFrames').hidden||active.hidden)throw Error('Unexpected end card '+p.id);
      // For a full-length take, the illustration is only a fallback for a failed video.
      playbackFault(active);
    }
  }else cut(a,n,4,true);
  draw([a,n,o],p.opening||p.study?.film?p.seconds-3:4,true);fit();set('mode','Preview');set('clock','');
  if(card)set('basis','Draft');
  if(p.menu||p.study)await document.querySelector('#menuFrames img').decode();
  if(p.pair||p.mips)await Promise.all([...document.querySelectorAll((p.pair?'#frames':'#mips')+' img')].map(im=>im.decode()));
  const el=document.querySelector('section'),r=el.getBoundingClientRect();
  const faults=[];
  const rect=x=>x.getBoundingClientRect();
  for(const x of el.querySelectorAll('#menuFrames img,#cardArt, #cardArt svg,#question,#answer,#startupStats,#frameGauge,#startupTitle,#scan table,#scan th,#scan td,#sceneArt,#report dl,#report p,#comparison,.sheet,.totals,.detail,#gameTitle,#scanScope,#mips img,#links,#frames img')){
    const b=rect(x);if(!b.width||!b.height)continue;
    if(b.top<r.top-1||b.left<r.left-1||b.bottom>r.bottom+1||b.right>r.right+1)faults.push('out '+(x.id||x.tagName));
    if(x.clientWidth&&x.scrollWidth>x.clientWidth+2)faults.push('wide '+(x.id||x.tagName));
  }
  for(const t of document.querySelectorAll('#cardArt text')){
    const a=t.getBBox();if(a.x<0||a.y<0||a.x+a.width>761||a.y+a.height>601)faults.push('glyph '+t.textContent);
  }
  const visible=(s)=>[...document.querySelectorAll(s)].some(x=>rect(x).width>0&&rect(x).height>0);
  if(!visible('#cardArt svg,#menuFrames img,#mips img,#frames img,#links,#report svg,#comparison .bar,#scan .bar,#frameGauge'))faults.push('missing picture');
  if(document.documentElement.scrollWidth>innerWidth+1)faults.push('overflow');
  if(card){
    const key=$('cardArt').dataset.art;
    if(id==='edited'?!key.startsWith('lineup/'):key!==id.slice(6))faults.push('wrong diagram '+key);
    if($('question').textContent!==card.title||$('answer').textContent!==card.text)faults.push('copy');
  }else if($('cardArt').children.length)faults.push('stale art');
  if(p.opening&&Math.abs(Number($('frameGauge').dataset.ratio)-p.opening.presented/p.opening.source)>1e-9)faults.push('gauge');
  if(p.scan&&document.querySelectorAll('#scan .bar').length!==7)faults.push('missing bars');
  if(!active.muted||!standby.muted||!active.paused||!standby.paused)faults.push('audio');
  return {faults,slate:document.body.dataset.slate,art:$('cardArt').dataset.art};
 },{t:test,next:cat[0]});
 if(test.p.menu)for(const [index,elapsed] of [[0,0],[0,4.99],[1,5],[1,9.99],[2,10],[2,14.99]]){
    const verified=await page.evaluate(async({p,index,elapsed})=>{
      const a={id:p.id,proof:p,start:0,seconds:15,block:1,position:1,programme:'Latest Proofs',format:'latest'};
      draw([a],elapsed,true);fit();
      const img=document.querySelector('#menuFrames img');await img.decode();
      const f=img.getBoundingClientRect(),s=document.querySelector('section').getBoundingClientRect();
      return !img.parentNode.hidden&&img.src.endsWith(p.menu.steps[index].png+'.png')&&img.naturalWidth===1280&&img.naturalHeight===720&&
        Math.abs(f.width-s.width)<1&&Math.abs(f.height-s.height)<1&&$('show').textContent===p.menu.steps[index].label&&
        $('wire').textContent.includes('Simulated input')&&active.paused&&standby.paused&&active.muted&&standby.muted;
    },{p:test.p,index,elapsed});
    if(!verified)x.faults.push('Menu state '+elapsed);
    if(width===1920&&elapsed===index*5)await page.screenshot({path:path.join(out,'menu-'+test.p.menu.key+'-'+index+'.jpg'),type:'jpeg',quality:94});
 }
 log.push({id:test.id,width,...x});if(x.faults.length)errors.push([test.id,width,x.faults]);
 if(width===1920||width===390&&['slide-physics-pages','slide-harness-purpose','slide-skin-weights'].includes(test.id))
   await page.screenshot({path:path.join(out,width+'-'+test.id+'.jpg'),type:'jpeg',quality:93,fullPage:width===390,animations:'disabled'});
 }
}
const stale=await page.evaluate(({c,p})=>{const a={start:0,seconds:15,card:c,proof:p,block:1,position:1};draw([a],2,true);draw([a],3,false);
 return [$('cardArt').children.length,$('answer').textContent,$('explainer').hidden,!$('report').hidden]},{c:cases[0].card,p:reserve});
assert.deepEqual(stale,[0,'',true,true]);
}finally{await b.close();fs.writeFileSync(path.join(out,'checks.json'),JSON.stringify({errors,log},null,2));console.log('Checks',log.length,'errors',errors.length,JSON.stringify(errors.slice(0,9)))}
assert.equal(errors.length,0)
})().catch(e=>{console.error(e);process.exitCode=1})
