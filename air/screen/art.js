'use strict';
// SHA-256 of the exact ID, headline and body. No draft copy is shipped to the player.
// Only locally authored primitives and bounded numeric values enter SVG markup.
const channelArt=(()=>{
const keys=new Map([
  ['d160ea8cc248226067478ed412640e9518ec4ec7ca32957fc4f5fd890ba53b19','harness-purpose'],
  ['8dcffbb3bf3e416d7d2d6f65dde224db731cd787d37eb4d67bb6c5bc9a59058b','package-table'],
  ['f595d3247b21804c8bb2665093f75c5e215c3e35c24a3040abe37f31137e2f86','artist-purpose'],
  ['665a595defcf9a24f64aef57d5dda1b93898ded2b733e1c1116b2e46875277db','features'],
  ['99794735af3a716dac0e098bdf120526facd0932f2eac865632e39751425b614','feature-reduction'],
  ['7bebc9b6096819647159226352222850407e7d8f36f589f26d027b4d3e488ba1','texture-counts'],
  ['cf305bb77d86c44c65087ae4eee862afe1cfb0070b36d4b8801c6e2afaa5f521','skin-weights'],
  ['13ad26b968e06f06a9b0f0c31a8a789b7abc8cd0321f84e856acaa9209f82e38','bulletstorm-fade'],
  ['627d40244f219e235e780fa7de003e23580f269f7209f36567dd301bce815e03','arkham-touch'],
  ['8367617f11bce90631877d967717f7f9e2f47b0321dc5d7920076eabb483c657','infinite-switch'],
  ['f1cdc7daab03959ce1a0608e696c1e454e07c6f5c30e462ba0d0013e0ad20271','physics-near'],
  ['4080bb46fa3131917d0b234dece4ad563ab85d128d813912789625f4e00f8f19','physics-trigger'],
  ['5ff9ae2bff6d060e91c934b5fa085f7bab4018264dc6c723e7f146292b913eca','physics-sleep'],
  ['39773ee707c772501fd0efe1e1f8f531dc3964e0c004a95657c07080e7864236','physics-travel'],
  ['c35274bfcbe23ef19acf1d5182f6f049134b14d2ec93b1cf03b8002559885027','physics-slide'],
  ['eca7922e5a7e20942af541fa95273c577bd9e698118a71b03e8a5b30664288c4','physics-body'],
  ['4c188f17079fc5dd1df6ad5102925db7698b8ef76e4251354017c857005ccab5','physics-tiny'],
  ['29b3aa2191bf6f2b11ad533b11d0b339a9cf98b8d79a9fed8374ea026bdcd514','physics-seam'],
  ['f73eeee0481d183e94985e78e79857c1a53157a44b72839b0c04e6818216d720','physics-bytes'],
  ['e8907d1d02fd29a3ae5255396f2da85c766c5e1492233c522c8741f67f0e661d','physics-pages']
]);
function diagram(i,durations=[]){
const ink='#1c102e',paper='#fff3d8',lemon='#ffdc4e',pink='#ff75ae',lime='#d1ff56',blue='#8edbee',purple='#6441ac';
const rect=(x,y,w,h,fill=paper,sw=6,more='')=>'<rect x="'+x+'" y="'+y+'" width="'+w+'" height="'+h+'" fill="'+fill+'" stroke="'+ink+'" stroke-width="'+sw+'" '+more+'/>';
const line=(x,y,a,b,c=ink,w=6,d='')=>'<path d="M'+x+' '+y+'L'+a+' '+b+'" stroke="'+c+'" stroke-width="'+w+'" fill="none" stroke-dasharray="'+d+'"/>';
const dot=(x,y,r,col=lime,w=6)=>'<circle cx="'+x+'" cy="'+y+'" r="'+r+'" fill="'+col+'" stroke="'+ink+'" stroke-width="'+w+'"/>';
const label=(x,y,t,size=35,c=ink,face='Barlow')=>'<text x="'+x+'" y="'+y+'" text-anchor="middle" font-family="'+face+'" font-size="'+size+'" fill="'+c+'">'+t+'</text>';
const name=(x,y,t,size=39,c=ink)=>label(x,y,t,size,c,'Lilita');
const tag=(x,y,w,t,col=ink,tc=paper,size=30)=>rect(x-w/2,y-36,w,52,col,0)+label(x,y,t,size,tc);
const arrow=(x,y,a,b,col=ink,w=8,d='')=>{
const t=Math.atan2(b-y,a-x),r=2.4*w,pt=(f,h)=>[a-f*Math.cos(t)+h*Math.sin(t),b-f*Math.sin(t)-h*Math.cos(t)].join(',');
return line(x,y,a-r*.78*Math.cos(t),b-r*.78*Math.sin(t),col,w,d)+'<polygon points="'+[pt(0,0),pt(r,-w*1.3),pt(r,w*1.3)].join(' ')+'" fill="'+col+'"/>'}
const ball=(x,y,r,col=lime)=>dot(x,y,r,col)+dot(x-r*.33,y-r*.33,r*.17,'#fffbeb',0)+dot(x,y,4,ink,0)
const repeat=(n,f)=>Array.from({length:n},(_,j)=>f(j)).join('');
const crate=(x,y,w,col)=>rect(x,y,w,w,col)+rect(x+12,y+12,w-24,w-24,'none',4)+line(x+11,y+11,x+w-11,y+w-11,ink,6)+line(x+w-11,y+11,x+11,y+w-11,ink,6);
const path=(d,fill='none',stroke=ink,w=6)=>'<path stroke-linejoin="round" stroke-linecap="round" d="'+d+'" fill="'+fill+'" stroke="'+stroke+'" stroke-width="'+w+'"/>';
const file=(x,y,w,h,c)=>path('M'+x+' '+y+'h'+(w-50)+'l50 50v'+(h-50)+'h-'+w+'Z',c)+path('M'+(x+w-50)+' '+y+'v50h50',paper);
const cube=(x,y,r)=>path('M'+x+' '+(y-r)+'l'+(.86*r)+' '+(.48*r)+'v'+r+'l-'+(.86*r)+' '+(.5*r)+'l-'+(.86*r)+' -'+(.5*r)+'v-'+r+'Z',lemon)+
 path('M'+x+' '+y+'l'+(.86*r)+' -'+(.52*r)+'v'+r+'l-'+(.86*r)+' '+(.5*r)+'Z',pink)+
 path('M'+x+' '+y+'l-'+(.86*r)+' -'+(.52*r)+'v'+r+'l'+(.86*r)+' '+(.5*r)+'Z',lime);
const mountain=(x,y,k,c)=>'<g transform="translate('+x+' '+y+') scale('+k+')">'+rect(0,0,250,204,blue)+dot(172,49,27,lemon,5)+path('M0 161L88 54L157 142L198 101L250 168V204H0Z',c)+path('M0 183L53 154L110 193L159 163L250 185V204H0Z',purple)+'</g>';
const pencil=(x,y,angle)=>'<g transform="translate('+x+' '+y+') rotate('+angle+')">'+rect(-22,-224,44,180,lemon)+rect(-22,-246,44,32,pink)+path('M-22 -44L0 4L22 -44Z',paper)+path('M-6 -9L0 4L6 -9Z',ink)+'</g>';
const node=(x,y,w,txt,c,size=35)=>rect(x+6,y+6,w,87,ink)+rect(x,y,w,87,c)+name(x+w/2,y+56,txt,size);
let s='';
switch(i){
case 'harness-purpose':
  s=file(64,157,201,240,blue)+repeat(3,j=>line(96,244+43*j,227,244+43*j,ink,10))+arrow(298,286,443,286,purple,15)+cube(579,283,116)+
    tag(163,490,198,'UE3',ink,paper,36)+tag(580,490,267,'Helengine',ink,lime,36);break;
case 'package-table':
  s=file(65,79,357,438,lemon)+repeat(3,j=>rect(101,165+94*j,270,73,paper,4)+dot(133,201+94*j,11,ink)+line(165,201+94*j,329,201+94*j,ink,7))+
    repeat(3,j=>arrow(374,201+94*j,521,102+175*j,purple,8))+cube(606,105,74)+mountain(533,222,.59,lime)+ball(608,460,63,pink);break;
case 'artist-purpose':
  s=rect(81,94,581,381,ink)+rect(93,106,557,351,blue,4)+dot(508,196,55,lemon)+
    path('M93 380L248 187L360 317L428 248L600 457H93Z',purple)+path('M93 406Q232 300 445 401Q535 435 650 331V457H93Z',lime)+
    path('M365 394Q257 344 209 395T134 398','none',ink,9)+pencil(364,391,30)+rect(314,475,114,50,pink)+rect(250,525,238,25,lemon);break;
case 'features':
  s=mountain(36,79,.85,lime)+cube(149,423,103)+path('M276 167H356V431H266','none',purple,10)+arrow(353,301,468,301,purple,12)+
    rect(472,240,236,195,pink)+path('M529 232V194H650V232','none',ink,22)+rect(455,233,269,83,lemon)+rect(561,289,58,55,paper)+
    path('M533 227L507 95L547 88L576 227Z',blue)+pencil(627,228,24)+rect(455,233,269,83,lemon)+rect(561,289,58,55,paper);break;
case 'feature-reduction': {
  const mesh=(x,steps,c)=>{
    const pt=(j,k)=>[x+284*j/steps,406-203*k/steps-64*Math.sin(Math.PI*j/steps)];
    return repeat(steps,k=>repeat(steps,j=>{
      const a=pt(j,k),b=pt(j+1,k),d=pt(j,k+1),e=pt(j+1,k+1);
      return path('M'+a+'L'+b+'L'+e+'L'+d+'Z',c,ink,3)+line(...a,...e,ink,3)
    }));
  };
  s=mesh(54,2,lime)+mesh(421,7,pink)+tag(196,489,249,'Rendering')+tag(564,489,242,'Collision');break;
}
case 'texture-counts':
  s=repeat(3,j=>mountain(58+j*34,66+j*43,.97,lime))+arrow(402,257,494,257,purple,10)+mountain(513,174,.86,lime)+
    name(198,447,'75,789',61)+name(608,447,'9,682',61)+label(198,501,'Decoded',38)+label(608,501,'Distinct',38);break;
case 'skin-weights':
  s=path('M142 54H393V284L629 194L694 377L355 509Q142 553 142 359Z',blue)+path('M167 264L392 252L399 286L463 464L338 509L300 513Z',pink)+
    path('M396 286L629 194L694 377L462 464Z',lemon)+
    line(267,116,267,374,ink,24)+line(267,374,602,288,ink,24)+dot(267,116,22,paper)+dot(267,374,31,lime)+dot(602,288,22,paper)+
    repeat(4,j=>line(150+j*58,256,180+j*85,508-j*12,ink,3,'6 9'))+tag(545,114,266,'Skin weights')+arrow(470,134,345,324,purple,7);break;
case 'bulletstorm-fade':
  s=path('M260 309H343V158H413M343 309V456H413','none',purple,11)+dot(343,309,12,purple)+
    node(45,265,215,'Fade',lemon,46)+node(412,114,295,'CameraFade',lime,37)+node(412,412,295,'SetSoundMode',pink,34);break;
case 'arkham-touch':
  s=path('M232 292H291V131H444M291 292V455H444','none',purple,10)+node(42,248,195,'Touch',lemon,48)+
    node(441,88,274,'CompareBool',lime)+node(441,412,274,'CompareBool',pink)+tag(292,208,192,'Touched')+tag(292,379,199,'UnTouched');break;
case 'infinite-switch':
  s=repeat(3,j=>path('M322 '+(118+182*j)+'L499 300','none',purple,9)+node(44,75+182*j,281,'LevelVisibility', [lemon,lime,pink][j],34))+
    node(497,256,212,'Switch',blue,47)+dot(498,300,15,purple)+tag(535,197,145,'Input 0');break;
case 'lineup': {
  // New or edited copy has no verified topic art yet. Draw the real timing of the current and upcoming slots.
  const span=Math.max(1,...durations);
  s=tag(380,97,401,'Lineup  /  seconds',ink,lime,36)+durations.map((v,j)=>{
    const y=173+j*129;
    return label(103,y+52,['Now','Next','+2'][j],44)+rect(192,y,441,73,'#e2d4c3',4)+
      rect(192,y,441*v/span,73,[lime,pink,blue][j],4)+name(688,y+56,v,48);
  }).join('');
  break;
}
case 'inventory':
  s=repeat(3,j=>{const y=423-j*126;return path('M70 '+y+'l300 -120l315 120l-315 119Z',[purple,pink,lime][j])+
      repeat(4,k=>line(130+60*k,y-24-24*k,445+60*k,y+95-24*k,ink,3)+line(133+63*k,y+24+24*k,433+63*k,y-96+24*k,ink,3))});break;

case 'physics-near':
s=rect(94,38,290,290,'#e3f0ad',5,'stroke-dasharray="12 7"')+rect(346,278,290,290,'#ffccda',5,'stroke-dasharray="12 7"')+
rect(346,278,38,50,'url(#hatch)',2)+ball(239,183,145,lime)+ball(491,423,145,pink)+tag(553,144,224,'BOX OVERLAP')+arrow(510,167,386,276,ink,6)+tag(193,473,162,'GAP',ink,lemon)+arrow(242,434,350,329,ink,6);break;
case 'physics-trigger':
s=rect(218,86,330,420,'#e7d8ff',5,'stroke-dasharray="12 10"')+
tag(383,152,252,'TRIGGER ZONE',purple)+line(72,305,690,305,ink,5,'14 10')+arrow(630,305,725,305)+
repeat(3,j=>ball([210,383,618][j],305,44,[lime,lemon,pink][j])+tag([173,383,600][j],412,155,['Enter','Stay','Exit'][j],ink,paper,35));break;
case 'physics-sleep':
s=repeat(2,j=>{
const x=j*366+92,col=j?lime:'#c3a9ec';return line(x-29,431,x+242,431)+crate(x,323,105,col)+crate(x+105,323,105,col)+crate(x+52,218,105,col)+name(x+104,515,['At rest','Awake'][j],47)
})+name(135,185,'Z',46,purple)+name(166,145,'Z',57,purple)+name(212,92,'Z',70,purple)+arrow(397,121,505,222,purple,13)+tag(356,106,182,'PUSH',ink,lime)+repeat(3,j=>line(637+j*12,202+j*16,672+j*18,161+j*32,ink,6));break;
case 'physics-travel':
s=rect(405,65,36,445,'url(#hatch)')+tag(423,78,134,'WALL')+line(75,291,674,291,ink,6,'12 11')+
dot(625,291,44,'none',5).replace('<circle','<circle stroke-dasharray="12 7"')+ball(97,291,44,blue)+arrow(160,291,302,291,purple)+ball(361,291,44,lime)+
tag(292,174,230,'FIRST HIT')+arrow(322,196,358,231,ink,6)+name(97,410,'X = 3',34)+name(328,410,'X = 9',34)+name(621,410,'X = 15',34)+label(97,454,'Start',29)+label(328,454,'Stop',29)+label(621,454,'Target',29);break;
case 'physics-slide':
s=rect(430,62,44,458,'url(#hatch)')+arrow(122,475,650,123,purple,8,'15 12')+ball(122,475,44,blue)+
arrow(159,450,386,299,ink,9)+ball(386,299,44,lemon)+arrow(386,247,386,171,ink,9)+ball(386,123,44,lime)+
tag(167,104,249,'ACTUAL  (9, 8)',ink,lime,29)+line(298,95,339,117,ink,4)+label(601,85,'Target (15, 8)',28,purple)+label(227,548,'Start (3, 0)',31)+name(216,238,'Slide',46)+line(283,226,372,202,ink,5);break;
case 'physics-body':
s=rect(413,307,224,205,'url(#hatch)')+line(67,514,690,514,ink,7)+ball(312,151,100,lime)+ball(312,301,100,lemon)+
line(212,439,412,439,ink,5)+line(212,420,212,457)+line(412,420,412,457)+label(311,487,'68 units',34)+arrow(421,152,625,152,purple,10)+tag(558,248,176,'CLEAR')+tag(532,410,165,'BLOCK',ink,pink);break;
case 'physics-tiny':
s=rect(285,69,83,448,'url(#hatch)')+tag(326,84,190,'PILLAR')+
arrow(235,415,570,218,purple,8,'14 10')+ball(235,415,48,blue)+arrow(235,355,235,271,ink,8)+ball(235,215,48,lime)+
tag(108,321,150,'1 / 64',ink,lime,34)+label(550,180,'Requested',34,purple)+label(118,179,'Result',30)+label(563,404,'Sideways',34)+name(562,463,'0 units',53)+label(375,563,'Direction diagram · not to scale',26);break;
case 'physics-seam':
s=rect(75,98,418,407,'#d7efa4')+rect(264,98,417,407,'#f6c3de')+rect(264,98,229,407,'#ffe887')+
repeat(5,y=>repeat(5,x=>dot(293+43*x,155+73*y,11,ink,0)))+name(169,324,'A',76)+name(589,324,'B',76)+tag(379,74,320,'SHARED FLOOR')+label(380,561,'25 samples per join',38);break;
case 'physics-bytes':
s=tag(380,96,358,'YARD  /  WINDOWS')+name(380,258,'7,142 B',126)+
rect(62,308,635,65,lime,5)+rect(695,308,2.3,65,pink,1)+label(130,418,'Used',31)+
line(698,376,698,449,purple,5)+line(698,449,620,449,purple,5)+tag(492,460,260,'26 B FREE',purple,paper,36)+label(378,553,'Limit per file  ·  7,168 bytes',33);break;
case 'physics-pages':
s=label(379,98,'10 sections prepared',40)+repeat(10,j=>rect(44+68*j,136,59,97,j<3?[lime,lemon,pink][j]:'#e6d8c6',4)+name(73+68*j,199,String(j+1),36))+
label(379,338,'9 loads in replay order',39)+repeat(9,j=>{let n=[1,2,1,2,1,2,1,2,3][j];return dot(79+j*75,414,33,[lime,lemon,pink][n-1],4)+name(79+j*75,427,n,36)})+tag(380,536,444,'3 DISTINCT SECTIONS',ink,lime,35);break;
}
return '<svg viewBox="0 0 760 600" xmlns="http://www.w3.org/2000/svg"><defs><pattern id="hatch" width="19" height="19" patternUnits="userSpaceOnUse" patternTransform="rotate(35)"><rect width="19" height="19" fill="'+pink+'"/><rect width="7" height="19" fill="'+ink+'"/></pattern></defs>'+s+'</svg>'
}
function paint(host,key,durations=[]){
  const identity=[key,...durations].join('/');
  if(host.dataset.art===identity && host.firstElementChild)return;
  const doc=new DOMParser().parseFromString(diagram(key,durations),'image/svg+xml');
  if(doc.documentElement.localName!=='svg')throw new Error('Invalid channel drawing');
  host.replaceChildren(document.importNode(doc.documentElement,true));
  host.dataset.art=identity;
}
function explain(card,slots){
  const host=document.getElementById('cardArt');
  if(!card){
    if(host.firstChild){host.replaceChildren();delete host.dataset.art;host.removeAttribute('aria-label')}
    return;
  }
  const key=keys.get(card.illustrationKey);
  if(key){
    paint(host,key);
    host.setAttribute('aria-label',card.title);
  }else{
    const durations=slots.slice(0,3).map(s=>s.seconds).filter(v=>Number.isSafeInteger(v)&&v>0&&v<=600);
    paint(host,'lineup',durations);
    host.setAttribute('aria-label','Lineup in seconds');
  }
}
function bar(id,n,d){
  const el=typeof id==='string'?document.getElementById(id):id;
  const width=d>0?Math.max(0,Math.min(1,n/d)):0;
  el.style.setProperty('--ratio',width);
  el.dataset.ratio=String(width);
}
function report(p){
  if(p.data){
    paint(document.getElementById('sceneArt'),'inventory');return;
  }
  const t=p.tables,px=p.pixels,c=p.conversion;
  if(!t&&!px&&!c)return;
  const g=document.getElementById('comparison');
  if(g.dataset.proof===p.id)return;
  const a=t?t.imports:px?px.distinctImages:c.distinctPixels;
  const b=t?t.exports:px?px.decoded:c.textures;
  const max=Math.max(a,b,1);
  const labels=t?['Import entries','Export entries']:px?['Distinct images','Decoded']:['Distinct pixel hashes','Textures'];
  [a,b].forEach((n,k)=>{
    const row=g.children[k];
    row.firstElementChild.textContent=labels[k];
    row.lastElementChild.textContent=n.toLocaleString('en-US');
    bar(row.children[1],n,max);
  });
  g.dataset.proof=p.id;
}
// Credit the original game's studio only for the identified Windows studies.
const dx9Studios=new Map([
  ['dx9fio','DICE'],['dx9asilo','Rocksteady Studios'],['dx9desonrado','Arkane Studios'],
  ['dx9especiais','YAGER'],['dx9infinito','Irrational Games'],
  ['dx9chuvadebala','People Can Fly'],['dx9gears','Epic Games']
]);
function dx9Credit(study){
  return study?.film?dx9Studios.get(study.key):undefined;
}
return {explain,bar,report,dx9Credit};
})();
