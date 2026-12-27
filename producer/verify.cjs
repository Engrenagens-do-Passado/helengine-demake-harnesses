const {chromium}=require(process.env.TEMP+'/node_modules/playwright'),fs=require('fs'),path=require('path'),assert=require('node:assert/strict'),{execFileSync}=require('child_process');
const w=process.env.TEMP,root=process.argv[2],origin='http://127.0.0.1:8799',build=process.argv[3]||'desk-ui4';
const studio=path.join(root,'bin',build,'Studio.dll'),fixtures=path.join(w,process.argv[4]||'studio-tests4');
if(!/^studio-tests[0-9-]*$/.test(path.basename(fixtures))||path.dirname(fixtures)!==w)throw Error('isolated fixtures required');
if(!/^C:\\sweet-temp\\/i.test(w))throw Error('Expected the leased Windows test folder.');
const issue=()=>execFileSync('dotnet',[studio,fixtures,'--local','--pair'],{encoding:'utf8'}).trim();
(async()=>{
 const b=await chromium.launch({channel:'chrome',args:['--disable-gpu']});
 try{
 const p=await b.newPage({viewport:{width:390,height:844},isMobile:true,hasTouch:true});
 p.setDefaultTimeout(5000);
 const dir=path.join(root,'review','panel-'+Date.now());fs.mkdirSync(dir);console.log(dir);
 const errors=[];
 p.on('pageerror',e=>errors.push(e.message));
 const shot=async tag=>p.screenshot({path:path.join(dir,tag+'.png')});
 const harness=async tag=>{
  const html=(await p.content()).replace('<script src="/desk.js" defer=""></script>','').replace(/<script[^>]*><\/script>/g,'').replace('href="/desk.css"','href="desk.css"').replaceAll('src="/mark.png"','src="mark.png"').replaceAll('href="/mark.png"','href="mark.png"');
  const out=path.join(w,'desk-web');fs.mkdirSync(out,{recursive:true});
  for(const f of ['desk.css','mark.png','barlow.woff2','lilita.woff2'])fs.copyFileSync(path.join(root,'producer','web',f),path.join(out,f));
  fs.writeFileSync(path.join(out,'desk.css'),fs.readFileSync(path.join(out,'desk.css'),'utf8').replaceAll("url('/","url('"));
  fs.writeFileSync(path.join(out,tag+'.html'),html);
 };
 const api=(name,body)=>p.evaluate(async([name,body])=>{
  const headers={'X-Helen-Desk':'1','Content-Type':'application/json'};
  const r=await fetch('/api/'+name,{method:body?'POST':'GET',headers,body:body&&JSON.stringify(body)});
  return {status:r.status,json:await r.json().catch(()=>null)}
 },[name,body]);
 await p.addInitScript(()=>{const real=Date.now.bind(Date);Date.now=()=>real()+900000});
 await p.goto(origin);await p.locator('#pair').waitFor();await p.evaluate(()=>document.fonts.ready);
 await shot('login');await harness('login');
 assert.equal((await api('book')).status,401);
 assert.equal((await api('decision',{action:'approve'})).status,401);
 for(const x of ['/desk.json','/review/','/editor/','/edition.json','/Studio.dll','/api/air','/api/book?foo=1']){
  assert.ok([403,404].includes((await p.request.get(origin+x)).status()),x);
 }
 const code=issue();assert.ok(/^\d{9}$/.test(code));
 await p.goto(origin+'/#'+code);await p.reload();await p.locator('#desk').waitFor();
 assert.equal(new URL(p.url()).hash,'');assert.equal((await api('pair',{code})).status,401);
 assert.equal((await p.request.post(origin+'/api/decision',{headers:{'X-Helen-Desk':'1',Origin:'http://wrong.test'},data:{}})).status(),403);
 await p.evaluate(()=>document.fonts.ready);
 await shot('queue');await harness('queue');
 const entries=(await api('book')).json.entries;
 assert.equal(entries.filter(x=>x.copy.kind==='slide').length>=6,true);
 const stationary=await api('book'),base=Math.floor(Date.now()/1000)-2;
 const live={version:stationary.json.version,now:'Latest Proofs',next:'Xbox',platform:'GameCube',nextPlatform:'Xbox',start:base,change:base+30,
   list:Array.from({length:12},(_,i)=>({start:base+i*30,seconds:30,programme:'Latest Proofs',platform:['GameCube','Xbox','Helengine','PSP'][i%4],
     section:'Cell',id:i===2?'inventory-x':'verified-clip',priority:i===2,date:'2026-12-17'}))};
 const guidepath=path.join(fixtures,'review','guide');fs.mkdirSync(guidepath,{recursive:true});
 fs.writeFileSync(path.join(guidepath,'current.json'),JSON.stringify(live));
 await p.evaluate(()=>getGuide());await p.locator('#guide').waitFor();
 assert.match(await p.locator('#starts').innerText(),/EM 2[5-9] S/i);
 await p.locator('#timeline summary').click();
 assert.equal(await p.locator('#timeline li').count(),11);
 assert.match(await p.locator('#timeline li').nth(2).innerText(),/Verificado.*17.*2026.*UTC/);
 await shot('agenda');await harness('agenda');
 const full=structuredClone(live),longStart=Math.floor(Date.now()/1000)-46;
 full.start=longStart;full.change=longStart+52;
 full.list.forEach((x,i)=>{x.start=i?longStart+52+30*(i-1):longStart;x.seconds=i?30:52});
 full.list[0].label='Editor · Scene tour';
 fs.writeFileSync(path.join(guidepath,'current.json'),JSON.stringify(full));
 assert.equal((await api('air')).status,200,'52 second tour still active');
 await p.evaluate(()=>getGuide());await p.locator('#guide').waitFor();
 assert.equal(await p.locator('#current').innerText(),'Editor · Scene tour');
 assert.equal(await p.locator('#reviewNow').isHidden(),true);
 full.list[0].seconds=30;
 fs.writeFileSync(path.join(guidepath,'current.json'),JSON.stringify(full));
 assert.equal((await api('air')).status,204,'broken or stale sequence');
 full.list[0].seconds=52;
 fs.writeFileSync(path.join(guidepath,'current.json'),JSON.stringify(full));
 fs.utimesSync(path.join(guidepath,'current.json'),new Date(0),new Date(0));
 await p.evaluate(()=>getGuide());
 assert.equal(await p.locator('#timeline').isHidden(),true);
 await p.locator('#kind').selectOption('slide');await shot('proposals');await harness('proposals');
 await p.locator('#kind').selectOption('all');
 assert(!entries.some(x=>x.copy.text.includes('Good luck.')));
 for(const width of [280,320,360,390,414,768,1280]){
  await p.setViewportSize({width,height:820});
  const dif=await p.evaluate(()=>document.documentElement.scrollWidth-window.innerWidth);
  assert(dif<=0,'width '+width+' overflow '+dif);
  if(width===280||width===1280)await shot('view'+width);
 }
 await p.setViewportSize({width:390,height:844});
 const first=entries.find(x=>x.status==='pending'&&x.copy.kind==='show'),card=p.locator('[data-entry="'+first.copy.id+'"]');
 assert.equal(first.seal,null);
 await card.locator('summary').click();await shot('evidence');
 await card.locator('[data-action="approve"]').click();await card.waitFor({state:'detached'});
 const stale=await api('decision',{id:first.copy.id,revision:first.revision,action:'reject',text:first.copy.text});assert.equal(stale.status,409);
 await p.locator('[data-mode=approved]').click();await card.waitFor();await shot('approved');await harness('approved');
 let next=(await api('book')).json.entries.find(x=>x.copy.id===first.copy.id);
 assert(next.seal&&next.status==='approved');
 await card.locator('[data-action=edit]').click();
 await card.locator('textarea').fill('Temporary name '+Date.now().toString().slice(-6));await shot('edit');await harness('edit');
 await card.locator('button[type=submit]').click();await p.locator('[data-mode=pending][aria-pressed=true]').waitFor();
 let changed=(await api('book')).json.entries.find(x=>x.copy.id===first.copy.id);
 assert.equal(changed.status,'pending');assert.equal(changed.seal,null);
 const wrong=await api('decision',{action:'approve',revision:changed.revision,id:first.copy.id,text:'not the displayed text'});assert.equal(wrong.status,409);
 await card.locator('[data-action=reject]').click();await card.waitFor({state:'detached'});
 await p.locator('[data-mode=rejected]').click();await card.waitFor();await harness('rejected');
 await card.locator('[data-action=return]').click();await card.waitFor({state:'detached'});
 await p.locator('#compose').click();await p.locator('#fresh').fill('Test only <i>literal</i> '+Date.now());
 await p.locator('#write button[type=submit]').click();await p.locator('#write').waitFor({state:'hidden'});
 assert.equal(await p.locator('article h2 i').count(),0);
 const fresh=(await api('book')).json.entries[0];assert(fresh.status==='pending'&&fresh.seal===null);
 await p.locator('#compose').click();await p.locator('#draftKind').selectOption('slide');
 const title='Editorial '+Date.now(),body='Test body '+Date.now();
 await p.locator('#freshTitle').fill(title);await p.locator('#fresh').fill(body);
 await p.locator('#write button[type=submit]').click();await p.locator('#write').waitFor({state:'hidden'});
 const concept=(await api('book')).json.entries[0];
 assert.equal(concept.copy.title,title);assert.equal(concept.copy.kind,'slide');
 const bad={id:concept.copy.id,revision:concept.revision,action:'approve',text:body,title:title+'x'};
 assert.equal((await api('decision',bad)).status,409);
 assert.equal((await api('decision',{...bad,title:null})).status,409);
 const card2=p.locator('[data-entry="'+concept.copy.id+'"]');
 await card2.locator('[data-action=approve]').click();await card2.waitFor({state:'detached'});
 await p.locator('[data-mode=approved]').click();await card2.waitFor();
 await card2.locator('[data-action=edit]').click();
 await card2.locator('.titleEdit input').fill(title+' edit');
 await card2.locator('button[type=submit]').click();await p.locator('[data-mode=pending][aria-pressed=true]').waitFor();
 const afterTitle=(await api('book')).json.entries[0];assert.equal(afterTitle.seal,null);assert.equal(afterTitle.status,'pending');assert.equal(afterTitle.copy.text,body);assert.equal(afterTitle.copy.title,title+' edit');
 await card2.locator('[data-action=approve]').click();await card2.waitFor({state:'detached'});
 const currentBook=(await api('book')).json;
 const slide=currentBook.entries.find(x=>x.copy.id===concept.copy.id);
 const anchor=Math.floor(Date.now()/1000)-1;
 const inGuide={...live,version:currentBook.version,start:anchor,change:anchor+15,list:[
    {...live.list[0],id:slide.copy.id,start:anchor,seconds:15,label:slide.copy.title,basis:'Reviewed',game:'Helen of Code'},
    {...live.list[1],start:anchor+15,label:'Xbox',basis:'Recorded'},
    {...live.list[2],start:anchor+45,label:'UE3 to HELE · Textures',basis:'Verified',seconds:15}
 ]};
 fs.writeFileSync(path.join(guidepath,'current.json'),JSON.stringify(inGuide));
 await p.evaluate(()=>getGuide());
 await p.locator('#reviewNow').waitFor();assert(await p.locator('#reviewNext').isHidden());
 assert.equal(await p.locator('#schedule .review-link').count(),1);
 await p.locator('#reviewNow').click();await card2.waitFor();
 assert.equal(await p.locator('#kind').inputValue(),'slide');
 assert.equal(await p.locator('[data-mode=approved]').getAttribute('aria-pressed'),'true');
 assert.equal(await p.evaluate(()=>document.activeElement.closest('article')?.dataset.entry),slide.copy.id);
 for(const width of [280,320,360,390,414,768,1280]){
   await p.setViewportSize({width,height:844});
   assert(await p.evaluate(()=>document.documentElement.scrollWidth<=window.innerWidth),'action overflow '+width);
 }
 await p.setViewportSize({width:390,height:844});
 await shot('open-current');await harness('open-current');
 await card2.locator('[data-action=reject]').click();await card2.waitFor({state:'detached'});
 const removed=(await api('book')).json.entries.find(x=>x.copy.id===slide.copy.id);
 assert.equal(removed.status,'rejected');assert.equal(removed.seal,null);
 assert(await p.locator('#guide').isHidden());assert.equal(await p.locator('#current').textContent(),'');
 await p.locator('[data-mode=rejected]').click();await card2.waitFor();
 await card2.locator('[data-action=return]').click();await card2.waitFor({state:'detached'});
 const recovered=(await api('book')).json.entries.find(x=>x.copy.id===slide.copy.id);
 assert.equal(recovered.status,'pending');assert.equal(recovered.seal,null);
 console.log('PASS 52 second programme, stale times, review shortcut, direct rejection, guide removal, return stays pending');
 console.log('PASS clock skew +15 minutes, dated proof list, stale guide, slide draft, exact title + body approval, title-only edit revokes');
 await p.locator('#account summary').click();await p.locator('#logout').click();await p.locator('#pair').waitFor();
 assert.equal((await api('book')).status,401);assert.equal(await p.locator('article').count(),0);
 assert.deepEqual(errors,[]);
 console.log('PASS pairing, one use, restricted API, private file checks, cross-origin refusal, 7 widths, approval, stale decision, edit revokes, exact text, rejection, recovery, literal text, logout');
 }finally{await b.close()}
})().catch(e=>{console.error(e.message.replace(/#[0-9]{9}/g,"#hidden"),e.stack?.split("\n").filter(x=>x.includes("verify.cjs")).at(-1));process.exitCode=1})