'use strict';
const $=id=>document.getElementById(id);
const fields=['pending','approved','rejected'];
let ledger=null,mode='pending',locked=false,editing='',timer=0,guide=null;
function tell(message) {
  clearTimeout(timer);
  $('notice').textContent=message;
  timer=setTimeout(()=>$('notice').textContent='',5300);
}
function error(message='') {
  $('issue').textContent=message;
  $('issue').hidden=!message;
  if(message)$('issue').scrollIntoView({block:'nearest'});
}
function showDesk(visible) {
  $('desk').hidden=!visible;$('account').hidden=!visible;$('pair').hidden=visible;
  $('status').textContent='';
  if(!visible){guide=null;clearGuide();$('timeline').open=false;$('schedule').replaceChildren();$('freshTitle').value='';ledger=null;editing='';$('list').replaceChildren();$('account').open=false;$('pin').value='';$('write').hidden=true;$('fresh').value='';}
}
async function api(path,body) {
  const init={credentials:'same-origin',cache:'no-store',headers:{'X-Helen-Desk':'1'},signal:AbortSignal.timeout(9000)};
  if(body){init.method='POST';init.headers['Content-Type']='application/json';init.body=JSON.stringify(body)}
  const res = await fetch('/api/'+path,init);
  if(res.status===204)return null;
  const data=res.headers.get('content-type')?.includes('application/json')?await res.json():null;
  if(!res.ok) {
    if(res.status===401&&path!=='pair')showDesk(false);
    const e=Error(data?.message||(res.status===429?'Muitas tentativas. Aguarde cinco minutos.':res.status===401?(path==='pair'?'Código expirado, inválido ou já usado.':'Conecte este aparelho para continuar.'):'O painel não aceitou a solicitação. Atualize e tente de novo.'));
    e.status=res.status;throw e;
  }
  return data;
}
function report(e){
  error(e.status?e.message:'Sem resposta do servidor. Confira o Wi-Fi ou a Tailscale e atualize a fila. Nenhuma ação será repetida automaticamente.');
}
async function run(action) {
  if(locked)return;
  locked=true;error();
  const controls=[...document.querySelectorAll('button,select,textarea,input')].filter(b=>!b.disabled);
  controls.forEach(b=>b.disabled=true);
  const busy=$('desk').hidden?$('login'):$('list');
  busy.setAttribute('aria-busy','true');
  try {await action()}
  catch(e){report(e)}
  finally {locked=false;busy.removeAttribute('aria-busy');controls.forEach(b=>b.disabled=false)}
}
const formatDay=d=>new Date(d+'T12:00:00Z').toLocaleDateString('pt-BR',{timeZone:'UTC',day:'2-digit',month:'short',year:'numeric'});
function meter(box,counter) {
  const update=()=>{
    counter.textContent=box.value.length+' / '+box.maxLength;
    const invalid=/[\r\n\t]/.test(box.value)||!box.value.trim();
    box.setCustomValidity(invalid?'Escreva uma única linha.':'');
    if(invalid&&box.value)box.setAttribute('aria-invalid','true');else box.removeAttribute('aria-invalid');
  };
  box.oninput=update;update();
}
function blockNew(){
  if(editing||!$('write').hidden){error('Salve ou cancele a edição aberta primeiro.');return true}
  return false;
}
function decision(entry,action,text,focusIndex,title=entry?.copy.title??null) {
  return run(async()=>{
    const res=await api('decision',{id:entry?.copy.id||'',revision:entry?.revision||0,action,text,title});
    ledger=res.state;editing='';
    if(action==='new'||action==='new-slide'||action==='save'){mode='pending';$('write').hidden=true;$('fresh').value='';$('freshTitle').value='';$('kind').value=filter='all'}
    render();paintGuide();tell(res.message);
    const items=[...$('list').querySelectorAll('h2')];
    const same=[...$('list').children].find(a=>a.dataset.entry===res.state.target);
    const focus=same?.querySelector('h2')||items[Math.min(focusIndex,items.length-1)]||document.querySelector('[data-mode="'+mode+'"]');
    focus.focus({preventScroll:true});
    focus.closest('article')?.scrollIntoView({block:'nearest'});
    void getGuide();
  })
}
function editCard(article,entry,i){
  if(blockNew())return;
  const form=article.querySelector('form'),box=form.querySelector('textarea'),actions=article.querySelector('.decisions');
  editing=entry.copy.id;
  const headline=form.querySelector('input'),isSlide=entry.copy.kind==='slide';
  form.querySelector('.titleEdit').hidden=!isSlide;
  headline.required=isSlide;headline.value=entry.copy.title||'';
  box.maxLength=isSlide?150:entry.copy.kind==='show'?30:94;box.value=entry.copy.text;
  meter(box,form.querySelector('small'));
  form.hidden=false;actions.hidden=true;
  box.focus();
  box.setSelectionRange(box.value.length,box.value.length);
  form.onsubmit=e=>{e.preventDefault();void decision(entry,'save',box.value,i,isSlide?headline.value:null)};
  form.querySelector('[data-action=cancel]').onclick=()=>{
    editing='';form.hidden=true;actions.hidden=false;error();actions.querySelector('[data-action=edit]').focus();
  }
}
function make(entry,i){
  const a=$('entry').content.firstElementChild.cloneNode(true),c=entry.copy;
  const put=(s,t)=>a.querySelector(s).textContent=t;
  a.dataset.entry=c.id;a.dataset.kind=c.kind;
  const isSlide=c.kind==='slide';
  put('.meta strong',isSlide?'Slide · 15 s':c.kind==='show'?'Nome do programa':'Notícia');
  put('.meta span',formatDay(c.date)+' · v'+entry.revision);
  put('h2',isSlide?c.title:c.text);
  if(isSlide){put('.script',c.text);a.querySelector('.script').hidden=false;}
  put('.placement',isSlide?c.label+' · Sem áudio':c.kind==='show'?'Faixa de programação · 5 min':'Rodapé · '+c.label);
  put('.reference p',c.detail);put('.reference small',c.source);
  const add=(id,label,cls='')=>{
    const b=document.createElement('button');b.type='button';b.dataset.action=id;
    b.textContent=label;b.className=cls;
    b.onclick=()=>{if(id==='edit')editCard(a,entry,i);else if(!blockNew())void decision(entry,id,c.text,i)};
    a.querySelector('.decisions').append(b);
  };
  if(entry.status==='pending'){add('approve','Aprovar','primary');add('edit','Editar');add('reject','Recusar','danger')}
  else if(entry.status==='approved'){add('edit','Editar','secondary');add('return','Voltar à fila');add('reject','Recusar','danger')}
  else{add('return','Voltar à fila','secondary');add('edit','Editar')}
  return a;
}
function render(){
  if(!ledger)return;
  const all=ledger.entries.filter(x=>$('kind').value==='all'||x.copy.kind===$('kind').value);
  for(const tag of document.querySelectorAll('[data-mode]')){
    tag.setAttribute('aria-pressed',String(tag.dataset.mode===mode));
    tag.querySelector('span').textContent=all.filter(e=>e.status===tag.dataset.mode).length;
  }
  const visible=all.filter(x=>x.status===mode).sort((a,b)=>(b.copy.kind==='slide')-(a.copy.kind==='slide'));
  $('list').replaceChildren(...visible.map(make));
  $('empty').hidden=!!visible.length;
  $('empty').textContent=({pending:'Nenhum texto pendente neste filtro.',approved:'Nenhum texto aprovado neste filtro.',rejected:'Nenhum texto recusado neste filtro.'})[mode];
}
let guideKey='',guideAt=0,guideBusy=false;
const airTime=()=>guide.nowMs/1000+(performance.now()-guideAt)/1000;
function approvedRow(row){
  return row?.basis==='Reviewed'&&guide?.version===ledger?.version&&ledger?.entries.find(x=>
    x.status==='approved'&&x.copy.kind==='slide'&&x.copy.id===row.id&&x.copy.title===row.label);
}
function attachReview(button,row){
  const item=approvedRow(row);
  button.hidden=!item;
  button.onclick=null;
  if(!item){button.removeAttribute('aria-label');return false}
  button.setAttribute('aria-label','Ver texto de '+item.copy.title);
  button.onclick=()=>{
    if(locked||blockNew())return;
    if(!approvedRow(row)||performance.now()-guideAt>18000){
      error('A grade mudou. Atualize para abrir o texto.');return;
    }
    error();mode='approved';$('kind').value=filter='slide';
    render();
    const selected=[...$('list').children].find(a=>a.dataset.entry===item.copy.id);
    if(!selected)return;
    $('timeline').open=false;
    selected.querySelector('h2').focus({preventScroll:true});
    selected.scrollIntoView({block:'center'});
  };
  return true;
}
function clearGuide(){
  $('guide').hidden=true;$('timeline').hidden=true;guideKey='';
  $('schedule').replaceChildren();$('current').textContent='';$('next').textContent='';
  for(const name of ['reviewNow','reviewNext'])attachReview($(name),null);
}
function paintGuide(){
  const seconds=guide&&airTime();
  const index=guide?.list?.findIndex(x=>x.start<=seconds&&x.start+x.seconds>seconds)??-1;
  if(index<0||!ledger||guide.version!==ledger.version||performance.now()-guideAt>18000){
    if(guideKey||!$('guide').hidden)clearGuide();return;
  }
  const current=guide.list[index],next=guide.list[index+1];
  if(!next){clearGuide();return}
  const label=x=>x.label||x.platform+' · '+x.section;
  const basis=x=>x.basis==='Reviewed'?'Aprovado':(x.basis==='Verified'||x.id.startsWith('inventory-')||x.id.startsWith('tables-'))?'Verificado':'Gravado';
  const left=Math.max(0,Math.ceil(next.start-seconds));
  const key=guide.version+"-"+index+"-"+JSON.stringify(guide.list);
  if(key!==guideKey){
    guideKey=key;
    const set=(id,value)=>$(id).textContent=value;
    set('current',label(current));set('next',label(next));
    attachReview($('reviewNow'),current);attachReview($('reviewNext'),next);
    const rows=guide.list.slice(index).filter(x=>x.start-current.start<=300).map((x,i)=>{
      const li=document.createElement('li'),start=document.createElement('b'),title=document.createElement('strong'),data=document.createElement('small');
      if(!i)li.setAttribute('aria-current','true');
      start.textContent=i?new Date(x.start*1000).toLocaleTimeString('pt-BR',{hour12:false,hour:'2-digit',minute:'2-digit',second:'2-digit',timeZone:'America/Sao_Paulo'}):'Agora';
      title.textContent=(x.priority?'Prioridade · ':'')+label(x);title.lang='en';
      data.textContent=(x.game&&x.game!==label(x)?x.game+' · ':'')+x.seconds+' s · '+basis(x)+' em '+x.date.split('-').reverse().join('/')+' UTC';
      li.append(start,title,data);
      if(approvedRow(x)){
        const review=document.createElement('button');
        review.type='button';review.className='review-link';review.textContent='Ver texto';
        attachReview(review,x);li.append(review);
      }
      return li;
    });
    $('schedule').replaceChildren(...rows);
  }
  $('starts').textContent='Em '+left+' s';
  $('guide').hidden=false;$('timeline').hidden=false;
}
async function getGuide(){
  if(!ledger||document.hidden||guideBusy)return;
  const before=performance.now();guideBusy=true;
  try{
    const fresh=await api('air');
    guideAt=(before+performance.now())/2;
    guide=ledger?fresh:null;
  }catch{guide=null}
  finally{guideBusy=false}
  paintGuide();
}
async function loadDesk(receive=false){
  if(receive)await api('receive',{});
  ledger=await api('book');showDesk(true);render();
  void getGuide();
}
function pair(code){
  return run(async()=>{
    $('pin').removeAttribute('aria-invalid');
    if(!/^\d{9}$/.test(code)) { $('pin').setAttribute('aria-invalid','true');throw Object.assign(Error('Digite os nove números do código.'),{status:400}) }
    try { await api('pair',{code}); $('pin').value='';await loadDesk(true); }
    catch(e){if(e.status===401)$('pin').setAttribute('aria-invalid','true');throw e}
  })
}
$('login').onsubmit=e=>{e.preventDefault();void pair($('pin').value.replace(/\s/g,''))};
$('logout').onclick=()=>run(async()=>{await api('logout',{});showDesk(false)});
for(const el of document.querySelectorAll('[data-mode]')){
  el.onclick=()=>{if(blockNew())return;error();mode=el.dataset.mode;render()}
}
let filter='all';
$('kind').onchange=()=>{if(blockNew()){$('kind').value=filter;return}filter=$('kind').value;render()};
$('sync').onclick=()=>{if(!blockNew())void run(async()=>{await loadDesk(true);tell('Fila atualizada.')})};
$('compose').onclick=()=>{
  if(blockNew())return;
  $('write').hidden=false;adjustForm();
};
function adjustForm(){
  const slide=$('draftKind').value==='slide';
  $('freshTitleLabel').hidden=!slide;$('freshTitle').required=slide;$('fresh').maxLength=slide?150:94;
  meter($('fresh'),$('balance'));$(slide?'freshTitle':'fresh').focus();
}
$('draftKind').onchange=adjustForm;
$('cancel').onclick=()=>{$('write').hidden=true;$('fresh').value='';$('freshTitle').value='';error();$('compose').focus()};
$('write').onsubmit=e=>{e.preventDefault();const slide=$('draftKind').value==='slide';void decision(null,slide?'new-slide':'new',$('fresh').value,0,slide?$('freshTitle').value:null)};
async function start(){
  const code=location.hash.slice(1);
  if(location.hash)history.replaceState(null,'',location.pathname);
  $('status').textContent='Abrindo a redação…';
  try{await loadDesk(true)}
  catch(e){showDesk(false);if(e.status===401&&/^\d{9}$/.test(code))await pair(code);else if(e.status!==401)report(e)}
}
document.addEventListener('visibilitychange',()=>{if(document.hidden){guide=null;paintGuide()}else if(ledger&&!locked){if(!editing&&$('write').hidden)void run(async()=>loadDesk(true));else void getGuide()}});
setInterval(()=>{if(!locked)void getGuide()},6000);
setInterval(paintGuide,250);
void start();