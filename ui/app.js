const $=s=>document.getElementById(s);
const shapes={
trash:'M3 6h18M5 6l1 15h12l1-15M9 6V3h6v3M10 10v7M14 10v7',
grid:'M3 3h7v7H3z M14 3h7v7h-7z M3 14h7v7H3z M14 14h7v7h-7z',
folder:'M3 6a2 2 0 0 1 2-2h5l2 3h7a2 2 0 0 1 2 2v9a2 2 0 0 1-2 2H5a2 2 0 0 1-2-2z M3 10h18',
moon:'M21 13a9 9 0 1 1-10-10 7 7 0 0 0 10 10Z',
history:'M3 4v6h6 M3 10a9 9 0 1 1 1 7 M12 7v5l3 2',
refresh:'M20 5v5h-5 M4 19v-5h5 M20 10a8 8 0 0 0-15-2 M4 14a8 8 0 0 0 15 2',
disk:'M3 13h18l-3-9H6z M3 13v6a1 1 0 0 0 1 1h16a1 1 0 0 0 1-1v-6 M16 16.5h.1 M18.5 16.5h.1',
search:'M10.5 18a7.5 7.5 0 1 0 0-15 7.5 7.5 0 1 0 0 15 M16 16l5 5',
right:'m9 5 7 7-7 7',left:'m15 5-7 7 7 7',arrow:'M4 12h16m-6-6 6 6-6 6',
box:'m12 2 9 5v10l-9 5-9-5V7z M3 7l9 5 9-5 M12 12v10 M7.5 4.5l9 5',
castle:'M3 20h18M5 19V9L3 7V4h4v3h3V4h4v3h3V4h4v3l-2 2v10M10 20v-5a2 2 0 0 1 4 0v5',
play:'M3 6a2 2 0 0 1 2-2h14a2 2 0 0 1 2 2v12a2 2 0 0 1-2 2H5a2 2 0 0 1-2-2z M10 9l5 3-5 3z',
layers:'m12 3 10 5-10 5L2 8z M2 12l10 5 10-5 M2 16l10 5 10-5',
star:'m12 2 2.2 7.8L22 12l-7.8 2.2L12 22l-2.2-7.8L2 12l7.8-2.2z M18 4h4 M20 2v4',
code:'m8 6-6 6 6 6 M16 6l6 6-6 6 M14 3l-4 18',
logic:'M4 4h16v16H4z M8 8h8v8H8z M8 1v3m8-3v3M8 20v3m8-3v3M1 8h3m-3 8h3M20 8h3m-3 8h3',
shield:'M12 2 3 6v5c0 5 4 9 9 11 5-2 9-6 9-11V6z M8 12l3 3 5-6',
check:'m4 12 5 5L20 6',x:'m6 6 12 12M6 18 18 6',plan:'M9 5h12M9 12h12M9 19h12M3 5h1M3 12h1M3 19h1',
map:'M3 4h18v16H3z M13 4v16 M13 12h8',
};
const icon=(s,n=18)=>'<svg width="'+n+'" height="'+n+'" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.8" stroke-linejoin="round" stroke-linecap="round" aria-hidden="true"><path d="'+shapes[s]+'"/></svg>';
const brand='<div class="brand"><svg viewBox="0 0 36 36" width="33" height="33" aria-hidden="true"><path fill="#095f56" d="M1 23 18 14 35 23 18 33Z"/><path fill="#16ab91" d="M1 16 18 7 35 16 18 26Z"/><path fill="#55d4aa" d="M1 9 18 0 35 9 18 19Z"/><path fill="#edfff6" d="m11 9 7-3.7L25 9l-7 4z"/></svg>ProjectVault</div>';
function landscape(){
let seed=23;const rand=()=>((seed=seed*16807%2147483647)/2147483647);
let s='<svg viewBox="0 0 720 260" preserveAspectRatio="none" aria-hidden="true"><defs><linearGradient id="sky" x2=".9" y2=".32"><stop stop-color="#0a393a"/><stop offset=".5" stop-color="#256561"/><stop offset="1" stop-color="#a0d4bd"/></linearGradient><linearGradient id="fog"><stop stop-color="#0e403f"/><stop offset=".33" stop-color="#0e403f" stop-opacity=".92"/><stop offset=".85" stop-color="#0e403f" stop-opacity="0"/></linearGradient><radialGradient id="light"><stop stop-color="#fff6ba" stop-opacity=".7"/><stop offset="1" stop-color="#fff2c5" stop-opacity="0"/></radialGradient><filter id="grain"><feTurbulence baseFrequency=".61" numOctaves="3" stitchTiles="stitch"/></filter></defs><rect width="720" height="260" fill="url(#sky)"/><circle cx="566" cy="73" r="165" fill="url(#light)"/><circle cx="566" cy="73" r="32" fill="#fff2c0"/>';
for(let i=0;i<24;i++){let x=355+rand()*350,y=8+rand()*98;s+='<path fill="#fffcdd" opacity=".18" d="M'+x+' '+y+'q20 -3 '+(rand()*95+16)+' 0Z"/>'}
const ridge=(pts,color,k,trees=0)=>{let line='M0 260 ',forest='';for(let x=0;x<=720;x+=2){let j=x/720*(pts.length-1),i=Math.floor(j),y=pts[i]+((pts[i+1]??pts[i])-pts[i])*(j-i)+k*(Math.sin(x*.103)*1.25+rand()*2+Math.cos(x*.38)*.63);line+='L'+x+' '+y.toFixed(1);if(trees&&x>245&&rand()>.35){let h=trees*(.2+rand()*.8),w=h*.19;forest+='<path transform="translate('+x+' '+(y+4)+') scale('+w+' '+h+')" d="M0 -1 -.63 -.59 -.32 -.62 -.83 -.32 -.45 -.37 -1 0 1 0 .45 -.37 .83 -.32 .32 -.62 .63 -.59Z"/>'}}
s+='<g fill="'+color+'"><path d="'+line+'L720 260Z"/>'+forest+'</g>'};
ridge([75,90,88,92,84,112,85,102,76,103,116,99,69,82,58,86,60],'#78aa93',1.6);
ridge([85,110,120,110,109,102,88,67,98,113,123,137,126,123,97,102,89],'#548e7c',1.5);
ridge([110,99,106,116,87,96,113,129,119,145,160,151,139,123,127,104,112],'#327565',1.3,9);
ridge([101,96,110,123,111,115,135,143,153,165,176,184,189,197,192,188,177],'#215f56',.8,15);
ridge([200,198,198,180,192,196,212,214,210,198,182,179,161,148,143,137,127],'#14504a',.8,22);
ridge([209,212,203,200,187,174,184,189,206,205,226,230,248,254,268,270,250],'#103f3b',.8,32);
ridge([257,260,258,262,268,272,257,266,254,265,255,239,224,218,199,186,179],'#082f31',.9,58);
s+='<path d="M453 50q6-2 10 3 3-6 10-7M480 38q4-1 7 2 3-4 8-5M491 58q4-1 6 2 2-3 6-4" stroke="#214f45" stroke-width="1.6" stroke-linecap="round" fill="none"/><rect width="720" height="260" fill="url(#fog)"/><rect width="720" height="260" opacity=".06" filter="url(#grain)"/></svg>';return s}
const art=landscape();

const nav={home:['空间总览','grid'],all:['全部项目','folder'],codex:['Codex 空间','code'],map:['空间地图','map'],goal:['按目标清理','plan'],sleep:['休眠仓库','moon'],log:['操作记录','history']};
const palette=['#305269','#168a7d','#be7244','#7468ae','#3877b7','#43778c','#917125'];
const icons={'Unreal Engine':'castle',Godot:'box',Python:'code','Node.js':'layers','.NET':'box','C++':'code',Unity:'logic',Rust:'star',Git:'layers'};
const esc=s=>String(s??'').replaceAll('&','&amp;').replaceAll('<','&lt;').replaceAll('>','&gt;').replaceAll('"','&quot;').replaceAll("'","&#39;");
const fmt=(v)=>{const i=Math.min(4,Math.max(0,Math.floor(Math.log(Math.abs(v)||1)/Math.log(1024))));return (v/1024**i).toFixed(i===0?0:2)+' '+['B','KiB','MiB','GiB','TiB'][i]};
const sum=(ps,key='ready')=>ps.reduce((a,p)=>a+p[key],0);
const btn=(title,fn,ic='',cls='',off=false)=>'<button class="btn '+cls+'" onclick="'+fn+'" '+(off?'disabled':'')+'>'+(ic?icon(ic,16):'')+title+'</button>';
const pair=(a,b)=>'<div class="between detailRow"><span class="dim">'+a+'</span><b>'+b+'</b></div>';
const rowIcon=p=>'<div class="vicon" style="background:'+palette[p.id%7]+'">'+icon(icons[p.kind]||icons[p.types?.[0]]||'folder',21)+'</div>';
const badge=p=>'<span class="pill '+(p.asleep?'sleep':p.idle?'wait':'')+'"><i class="dot"></i>'+(p.asleep?'已休眠':p.idle?'闲置':'近期更新')+'</span>';
const empty=t=>'<p class="empty">'+t+'</p>';
const dt=s=>new Date(s).toLocaleString('zh-CN',{hour12:false});
const gap='<div class="line"></div>';
let data=null,ps=[],page='home',q='',sort='bytes',pick=0,notice='',locked=false,selected=new Set(),goal=50,unit=1048576,review=[],sleeping=false;
const send=(action,params={})=>window.chrome.webview.postMessage({action,revision:data?.revision,...params});
const ready=()=>ps.filter(x=>x.ready>0&&!x.asleep);
function scopeIds(){
 if(bulkPage())return rootIds();
 if(page==='goal')return [...selected];
 if(page==='map')return ready().filter(p=>p.id===pick).map(p=>p.id);
 if(page!=='home'&&page!=='all')return [];
 return ready().filter(p=>(p.path+' '+p.kind).toLowerCase().includes(q.toLowerCase())).map(p=>p.id)
}
function quick(){const indices=scopeIds();if(indices.length)confirmPack(indices)}
function syncQuick(){let b=document.querySelector('.mainTop .primary');if(!b)return;if(bulkPage()){syncSelected();return}b.hidden=page==='sleep'||page==='log';b.style.display=b.hidden?'none':'flex';b.disabled=scopeIds().length===0;b.title=page==='goal'?'仅处理已勾选项目':page==='map'?'仅处理当前选中项目':'处理当前筛选范围中的文件'}
function go(s){if(s==='all'&&!data?.scan.all){allRoots();return}if(level!=='Standard'&&data){level='Standard';projectRows()}marked.clear();page=s;q='';render();if(s==='goal')auto();if(s==='codex')cxOnFocus();window.scrollTo(0,0)}
function render(){
const total=sum(ready()),side=Object.entries(nav).map(([k,[t,i]],n)=>(n===5?'<div class="line"></div>':'')+'<button class="nav '+(k===page?'active':'')+'" '+(!data&&k!=='home'&&k!=='codex'&&k!=='all'?'disabled':'')+' title="'+t+'" onclick="go(\''+k+'\')">'+icon(i,19)+'<span>'+t+'</span><em>'+({all:data?.scan.all?ps.length:cxGroups.filter(g=>g.registered).length,codex:cxGroups.filter(g=>g.registered).length,log:data?.history.length,sleep:ps.filter(p=>p.asleep).length}[k]||'')+'</em></button>').join('');
const drive=data?.scan.all?'<div class="drive"><div class="row">'+icon('layers')+'<b>全部项目</b></div><small>'+ps.length+' 个目录 · '+fmt(sum(ps,"bytes"))+'</small></div>':data?'<div class="drive"><div class="row">'+icon('disk')+'<b>'+esc(data.drive)+' 本地磁盘</b></div><div class="bar"><span style="background:#168776;width:'+(100-data.free/data.capacity*100)+'%"></span></div><small>剩余 '+fmt(data.free)+'</small></div>':'';
const heading=page==='codex'?'<div class="between mainTop"><h1>Codex 空间</h1>'+btn(cxLoading?'读取中…':'刷新索引','cxRefresh()','refresh','',cxLoading)+'</div>':'<div class="between mainTop"><div class="grow"><div class="row"><h1>'+nav[page][0]+'</h1><span class="tag">本地模式</span></div>'+(data?'<p class="dim scoper" title="'+esc(data.scan.root)+'">'+esc(data.scan.root)+'</p>':'')+'</div><div class="row">'+(data&&!data.scan.all?btn('全部项目','allRoots()','layers'):'')+(data?btn('重新扫描',"scanAgain()",'refresh')+btn(level==='Standard'?'一键清理':levels[level][0],'quick()',levels[level][1],'primary',!total):'')+'</div></div>';
$('app').innerHTML='<div class="a"><aside class="side"><div onclick="go(\'home\')">'+brand+'</div><div class="sideLabel">工作区</div>'+side+'<div class="sideBottom">'+drive+btn('<span>选择文件夹</span>',"choose()",'folder')+'<button class="row plain" title="使用说明" onclick="help()">'+icon('shield')+'<span>使用说明　1.0</span></button></div></aside><main class="content '+level+'">'+heading+modePicker()+(notice?'<div class="between message"><span>'+esc(notice)+'</span><button onclick="dismiss()">'+icon('x')+'</button></div>':'')+(page==='codex'?codexPage():!data?intro():page==='map'?mapView():page==='goal'?goals():page==='log'?records():(page==='home'?overview():'')+table())+'</main></div>';
if($('cxList')){$('cxSearch').value=cxQuery;$('cxSort').value=cxSort;cxDraw()} if($('list')){$('query').value=q;$('sort').value=sort;drawRows()}
if($('roots')){$('rootQuery').value=q;$('rootSort').value=sort;drawWorkspace()}
if($('recommend'))drawGoal();syncQuick()
}
function dismiss(){notice='';render()}
function choose(){send('choose')}
function scanAgain(){send('rescan')}
function intro(){

return '<div class="hero welcome">'+art+'<div class="row">'+icon('layers')+' 本地项目空间管理</div><h1>集中管理全部项目</h1><p>自动识别已登记的 Codex 项目。可批量清理，也能单独选择。</p>'+btn('扫描全部项目','allRoots()','layers')+'</div>'+cxBanner()+'<p class="subinfo">其他项目可以使用左侧的「选择文件夹」。</p>'
}
function overview(){
const available=ready(),v=sum(available),m=new Map();
for(let p of available)for(let g of p.groups)m.set(g.name,(m.get(g.name)||0)+g.bytes);
let parts=[...m].sort((a,b)=>b[1]-a[1]);if(parts.length>3)parts=[...parts.slice(0,2),['其他文件',parts.slice(2).reduce((n,p)=>n+p[1],0)]];
let pos=0;const colors=['#138879','#69b6e9','#f1b75e'],gradient=parts.map(([,b],i)=>{let a=pos;pos+=b/v*100;return colors[i]+' '+a+'% '+Math.max(a,pos-.6)+'%,white '+Math.max(a,pos-.6)+'% '+pos+'%'}).join(',');
const [num,u]=fmt(v).split(' ');
const firstCard=data.scan.all?workspaceHero():'<div class="hero">'+art+'<div class="row">'+icon('disk')+esc(data.drive)+' 可用空间</div><div class="num">'+fmt(data.free).split(' ')[0]+' <span>'+fmt(data.free).split(' ')[1]+'</span></div><p>共 '+fmt(data.capacity)+'　·　已用 '+((1-data.free/data.capacity)*100).toFixed(1)+'%</p>'+btn('查看空间地图','go(\'map\')','map')+'</div>';
return '<div class="heroGrid">'+firstCard+'<div class="panel donutPanel"><div class="between"><h2>可清理空间</h2><button class="link" onclick="go(\'goal\')">按目标清理 →</button></div><div class="row grow" style="gap:18px"><div class="donut" style="background:'+(v?'conic-gradient('+gradient+')':'#e6f1ed')+'"><div><b>'+num+'</b><small>'+u+'</small></div></div><div class="leg">'+(v?parts.map(([k,b],i)=>pair('<i class="dot" style="background:'+colors[i]+'"></i> '+k,fmt(b))).join(''):'<p class="dim">未发现符合规则的文件。</p>')+'</div></div><div class="dmeta">'+(permanent()?'不生成恢复包，已删除文件无法还原。':'按文件长度统计，实际节省量需扣除缓存恢复包。')+'</div></div></div>'
}
function table(){
if(bulkPage())return workspaceTable();
return (page==='sleep'?'<p class="tip minirow">休眠项目暂时退出清理推荐。唤醒时逐个还原已备份的缓存，不会覆盖新生成的文件。</p>':'')+'<section class="panel"><div class="between tableTop"><div class="row"><h2>项目空间</h2><span class="count" id="cnt"></span></div><div class="row"><label class="search">'+icon('search',16)+'<input id="query" type="search" placeholder="搜索项目或路径" oninput="q=this.value;drawRows()"></label><select id="sort" onchange="sort=this.value;drawRows()"><option value="bytes">占用从大到小</option><option value="ready">可清理量从大到小</option><option value="age">最近更新</option></select></div></div><div class="trow thead"><span>项目 / 文件夹</span><span>状态</span><span>文件大小</span><span>可清理空间</span><span>最近更新</span><span></span></div><div id="list"></div></section><div class="subinfo">扫描于 '+dt(data.scan.scanned)+'　·　'+data.scan.files.toLocaleString()+' 个文件　·　跳过 '+data.scan.skipped+' 项（链接、受保护目录、Git 元数据、恢复库等）。<br>大小按路径累计文件长度，硬链接可能重复计入总量，清理候选已排除硬链接。</div>'
}
function drawRows(){
syncQuick()
let items=ps.filter(p=>(page!=='sleep'||p.asleep)&&(p.path+' '+p.kind).toLowerCase().includes(q.toLowerCase())).sort((a,b)=>b[sort]-a[sort]);
$('cnt').textContent=items.length+' 项 · '+fmt(sum(items,'bytes'));
$('list').innerHTML=items.map(p=>'<button class="trow" title="'+esc(p.path)+'" onclick="detail('+p.id+')"><div class="row">'+rowIcon(p)+'<div class="grow"><div class="name">'+esc(p.name)+'</div><small>'+esc(p.kind)+(cxRelated(p.path).length?' · Codex':'')+'</small></div></div><div>'+badge(p)+'</div><div class="vol">'+fmt(p.bytes)+'<div class="sizeBar"><i style="width:'+(p.bytes/(ps[0].bytes||1)*100)+'%"></i></div></div><div class="green">'+(p.ready&&!p.asleep?fmt(p.ready):'—')+'</div><small>'+new Date(p.last).toLocaleDateString('zh-CN')+'</small>'+icon('right',14)+'</button>').join('')||empty('没有符合条件的项目。')
}
function mapView(){
let entries=ps.filter(p=>p.bytes>0);
if(!entries.length)return empty('当前文件夹没有可展示的文件。');
if(entries.length>24)entries=[...entries.slice(0,23),{id:-1,bytes:sum(entries.slice(23),'bytes'),name:'其他 '+(entries.length-23)+' 项'}];
let boxes=[];
function split(a,x,y,w,h){
 if(a.length===1){boxes.push({...a[0],x,y,w,h});return}
 let v=sum(a,'bytes'),i=1,p=a[0].bytes;
 while(i<a.length-1&&Math.abs(p+a[i].bytes-v/2)<Math.abs(p-v/2)){p+=a[i++].bytes}
 let r=p/v;
 if(w*1.35>h){split(a.slice(0,i),x,y,w*r,h);split(a.slice(i),x+w*r,y,w*(1-r),h)}
 else{split(a.slice(0,i),x,y,w,h*r);split(a.slice(i),x,y+h*r,w,h*(1-r))}
}
split(entries,0,0,100,100);
let p=ps[pick]||ps[0],pal=['#8fdec8','#a7c5f1','#ffd19e','#d4c0f4','#efa996','#9dd7e6','#cfdfa8'];
const tiles=boxes.map(b=>'<button title="'+esc(b.name)+' · '+fmt(b.bytes)+'" class="tile '+(b.id===pick?'sel':'')+(b.w<20||b.h<20?' tiny':'')+'" style="left:'+b.x+'%;top:'+b.y+'%;width:'+b.w+'%;height:'+b.h+'%;background:'+pal[(b.id+7)%7]+';min-height:0;min-width:0" onclick="'+(b.id<0?"go('all')":'pick='+b.id+';render()')+'">'+icon(icons[b.kind]||'folder',112)+'<b>'+esc(b.name)+'</b>'+(b.h>18&&b.w>17?'<span>'+fmt(b.bytes)+'</span>':'')+'</button>').join('');
return '<div class="panel mapBox"><div class="between minirow"><h2>'+fmt(sum(ps,'bytes'))+'</h2><span class="dim">面积按文件大小分配 · 点选色块查看详情</span></div><div class="mapLayout"><div class="map">'+tiles+'</div><aside class="inspector"><div class="between">'+rowIcon(p)+badge(p)+'</div><div><h2>'+esc(p.name)+'</h2><small>'+p.kind+' · '+fmt(p.bytes)+'</small></div>'+gap+'<div><small>可清理空间</small><div class="big green">'+fmt(p.asleep?0:p.ready)+'</div></div><div>'+pair('文件数量',p.files.toLocaleString())+pair('压缩包总量',fmt(p.packs))+pair('候选文件',p.count+' 个')+'</div><div class="grow"></div>'+btn('查看项目详情','detail('+p.id+')','arrow','primary')+'</aside></div></div><p class="subinfo">未列出零字节项目。极小项目可从项目库查找。</p>'
}
function auto(){
 const a=ready().sort((p,r)=>Number(r.idle)-Number(p.idle)||r.ready-p.ready);
 let target=goal*unit,bytes=0;selected.clear();
 for(const idle of [true,false]){
   let group=a.filter(p=>p.idle===idle).sort((a,b)=>a.ready-b.ready);
   while(bytes<target&&group.length){let i=group.findIndex(p=>p.ready>=target-bytes);let item=group.splice(i<0?group.length-1:i,1)[0];selected.add(item.id);bytes+=item.ready}
 }
 drawGoal()
}
function goals(){
return '<section class="panel goal"><div class="target">计划处理 <input aria-label="清理目标" type="number" min="0" step="any" value="'+goal+'" oninput="goal=Math.max(0,this.valueAsNumber||0);auto()"><select style="font-size:20px" onchange="unit=Number(this.value);auto()">'+['KiB','MiB','GiB'].map((u,i)=>'<option value="'+1024**(i+1)+'" '+(unit===1024**(i+1)?'selected':'')+'>'+u+'</option>').join('')+'</select> 文件</div><p class="dim" style="margin-top:12px">优先选择超过 14 天未更新的项目。'+(permanent()?'按文件大小推荐，删除后不可恢复。':'仅按原缓存大小推荐，净节省量取决于压缩结果。')+'</p></section><div class="planLayout" id="recommend"></div>'
}
function drawGoal(){
syncQuick()
const s=sum([...selected].map(i=>ps[i])),target=goal*unit;
$('recommend').innerHTML='<section><div class="between"><h2>选择项目</h2><button class="link" onclick="auto()">重新推荐</button></div>'+(ready().map(p=>'<label class="choice"><input type="checkbox" '+(selected.has(p.id)?'checked':'')+' onchange="toggle('+p.id+',this.checked)">'+rowIcon(p)+'<div class="grow"><div class="name">'+esc(p.name)+'</div><small>'+p.count+' 个文件 · '+(p.idle?'闲置':'近期更新')+'</small></div><b>'+fmt(p.ready)+'</b></label>').join('')||empty('没有可处理的文件。'))+'</section><aside class="receipt"><span>已选文件</span><div class="big green">'+fmt(s)+'</div><div class="bar"><span style="background:#128775;width:'+Math.min(100,s/(target||1)*100)+'%"></span></div><b>'+(target<=0?'请输入目标':s<target?'距目标还差 '+fmt(target-s):'达到清理目标')+'</b><p>选择了 '+selected.size+' 个项目，原始素材和历史压缩包保持不变。</p>'+btn('预览清理方案','confirmPack([...selected])','arrow','primary',!s)+'</aside>'
}
function toggle(i,on){on?selected.add(i):selected.delete(i);drawGoal()}
function show(title,html,hold=false){
 locked=hold;let d=$('drawer');
 d.innerHTML='<div class="between dhead"><h2 id="dtitle">'+title+'</h2>'+(hold?'':'<button class="plain" aria-label="关闭" onclick="closeD()">'+icon('x',21)+'</button>')+'</div><div class="dbody">'+html+'</div>';
 if(!d.open)d.showModal();d.scrollTop=0
}
function closeD(){if(!locked)$('drawer').close()}
$('drawer').addEventListener('cancel',e=>{if(locked)e.preventDefault()});
$('drawer').onclick=e=>{if(e.clientX<$('drawer').getBoundingClientRect().left)closeD()};
function detail(i){
 if(ps[i].problem){show('项目不可用','<h3>'+esc(ps[i].name)+'</h3><p class="fname">'+esc(ps[i].path)+'</p><div class="hint">'+esc(ps[i].problem)+'</div>'+cxLinks(ps[i]));return}
 const p=ps[i],rec=data.history.find(r=>r.sleepPath===p.path&&!r.restored);
 show('项目详情','<div class="row">'+rowIcon(p)+'<div class="grow"><h2>'+esc(p.name)+'</h2><small>'+p.files.toLocaleString()+' 个文件</small></div>'+badge(p)+'</div><p class="fname dim" style="margin-top:12px">'+esc(p.path)+'</p><div class="box">'+pair('文件总大小',fmt(p.bytes))+pair('历史压缩包（保留）',fmt(p.packs))+pair('最近更新',dt(p.last))+'</div><h3>自动识别 · '+levels[level][0]+'</h3>'+decisions(p)+(p.count?'<button class="link" onclick="paths('+i+',0)">逐个查看文件 →</button>':'')+cxLinks(p)+gap+'<p class="tip">只处理匹配内置规则的生成文件。'+(permanent()?'不生成恢复包，不进回收站，无法撤销。':hasDirect(p)?'中间产物直接删除，只有缓存可从恢复包还原。':'恢复包使用 ZIP 保存，可在操作记录中还原。')+'</p>'+(p.asleep&&rec?btn('唤醒并恢复缓存',"restorePreview('"+rec.id+"')",'moon','primary'):p.count?btn('预览清理方案','confirmPack(['+i+'])','arrow','primary')+(permanent()||hasDirect(p)?'':btn('休眠项目','confirmPack(['+i+'],true)','moon')):''))
}
function paths(id,offset,fromReview=false){send('paths',{id,offset,level,fromReview,options:chosen([ps[id]]).map(e=>e.path)})}
function pathPage(m){
 const p=ps[m.id],end=m.offset+m.rows.length;
 show('文件清单','<p class="fname">'+esc(p.path)+'</p><div class="between">'+(m.fromReview?btn('返回确认页','confirmPack(review,sleeping)','','mini'):btn('返回详情','detail('+m.id+')','','mini'))+'<span>'+ (m.offset+1)+'–'+end+' / '+p.count+'</span></div>'+m.rows.map(x=>'<div class="lineitem"><div class="between"><span class="fname grow">'+esc(x.path)+'</span><small>'+(x.direct?'直接删除':'可恢复')+' · '+fmt(x.size)+'</small></div><small class="dim">'+esc(x.category)+' · '+esc(x.reason)+'</small></div>').join('')+'<div class="between">'+btn('上一页','paths('+m.id+','+(m.offset-100)+','+m.fromReview+')','','mini',m.offset===0)+btn('下一页','paths('+m.id+','+end+','+m.fromReview+')','','mini',end>=p.count)+'</div>')
}
function confirmPack(ids,sleep=false){
 review=ids;sleeping=sleep;
 const items=ids.map(i=>ps[i]);if(!items.length)return;
 const summary='<div class="big green">'+fmt(sum(items))+'</div><p class="dim">待处理文件 · '+items.length+' 个项目 · '+sum(items,'count')+' 个文件</p><div class="summary">'+items.map(p=>'<div class="between"><div class="grow"><b>'+esc(p.name)+'</b><div class="sm dim fname">'+esc(p.path)+'</div><small>'+p.groups.map(g=>g.name).join('、')+'</small><button class="link" onclick="paths('+p.id+',0,true)">查看 '+p.count+' 个文件 →</button></div><span>'+fmt(p.ready)+'</span></div>').join('')+'</div>';
 if(items.some(hasDirect)){
   if(!sleep)show('深度清理 · 确认范围',summary+deepReview(items));
   return
 }
 if(permanent()){
   if(sleep)return;
   show('彻底删除 · 确认范围',summary+reviewExtras(items)+'<div class="dangerBox"><b>跳过回收站，不生成恢复包，无法撤销。</b><p>只删除清单内的文件。编译中间文件删除后可能触发重新构建。保留项目目录、源代码、对话和已有恢复包。请先关闭相关编辑器，并核对项目范围。</p></div><label class="confirmText">输入「彻底删除」确认本次操作<input id="phrase" autocomplete="off" placeholder="彻底删除" oninput="checkDelete()"></label><div class="fixedActions"><button id="commitPurge" disabled class="btn primary danger" onclick="applyPlan()">永久删除 '+sum(items,'count')+' 个文件</button>'+btn('取消','closeD()')+'</div>');
   return
 }
 show(sleep?'确认休眠项目':levels[level][0]+' · 确认范围',summary+'<h3>先备份和校验，再移除原缓存</h3><p>'+(data.scan.all?'每个项目分别备份到其根目录下的':'恢复包保存在所选文件夹的')+' <b>.ProjectVault-Archive</b> 中，可在「操作记录」里恢复。净节省量需扣除恢复包。压缩无收益的项目会跳过。</p><div class="hint">'+(sleep?'此项目将进入休眠仓库，唤醒前不参与推荐。':'')+'请先关闭相关编辑器。缓存会在下次构建时重新生成，首次启动可能较慢。正在占用或已变化的文件会跳过。请确认工程中没有将重要文件放在这些缓存位置。</div><div class="fixedActions">'+btn(sleep?'确认休眠':'确认清理','applyPlan()','shield','primary')+btn('取消','closeD()')+'</div>')
}
function applyPlan(){
 const items=review.map(i=>ps[i]),acceptDirect=$('acceptDirect')?.checked===true;
 if(items.some(hasDirect)&&(!acceptDirect||sleeping))return;
 const confirmation=$('phrase')?.value,options=chosen(items).map(e=>e.path),acceptExtras=acceptDirect||$('acceptExtras')?.checked===true;
 if(locked||options.length&&!acceptExtras||permanent()&&(sleeping||confirmation!=='彻底删除'))return;
 progress(permanent()||acceptDirect?'正在核对待删除文件…':'准备备份…');
 send('pack',{ids:review,sleep:sleeping,level,confirmation,options,acceptExtras,acceptDirect})
}
function records(){return '<div class="panel list"><div class="row">'+icon('history')+'<h2>'+(data.scan.all?'全部项目':'当前目录')+'的操作记录</h2></div><p class="sub">恢复只写回缺失的文件。已存在的文件、恢复包都会保留。</p>'+(data.history.map(r=>r.permanent?'<div class="between lineitem"><div class="grow"><h3 class="trunc">'+esc(r.label)+'</h3><p class="dim sm">'+dt(r.when)+' · '+(r.level==='Intermediate'?'深度清理 · 中间产物':'彻底删除')+' · '+(r.finished?r.count+' 个文件 · '+fmt(r.removed)+' · 跳过 '+r.skipped+' 个':'操作中断，删除数量未知')+'</p><p class="fname dim">'+esc(r.root)+'</p></div><span class="pill irreversible">不可恢复</span></div>':'<div class="between lineitem"><div class="grow"><h3 class="trunc">'+esc(r.label)+'</h3><p class="dim sm">'+dt(r.when)+' · '+(r.sleepPath?'休眠':r.level==='Deep'?'深度清理 · 缓存':'标准清理')+' · '+(r.finished?r.count+' 个文件，跳过 '+r.skipped+' 个':'操作中断，可尝试恢复')+'</p><p>恢复包 '+fmt(r.packageSize)+(r.finished?'　·　当时净节省 '+fmt(r.removed-r.packageSize):'')+'</p><p class="fname dim">'+esc(r.package)+'</p></div>'+(r.restored?'<span class="pill">已恢复</span>':!r.exists?'<span class="tag">恢复包缺失</span>':btn('恢复',"restorePreview('"+r.id+"')",'history','mini'))+'</div>').join('')||empty('这个目录尚无操作记录。'))+'</div>'}
function restorePreview(id){
 const r=data.history.find(x=>x.id===id);
 show('恢复缓存','<h2>'+esc(r.label)+'</h2><p class="fname sub">'+esc(r.package)+'</p><p>先校验恢复包，再写回缺失的缓存。目录丢失或同名文件冲突时会跳过。恢复包仍保留在本机。</p>'+btn('确认恢复',"restore('"+id+"')",'history','primary')+btn('取消','closeD()'))
}
function restore(id){progress('准备恢复…');send('restore',{id})}
function help(){show('ProjectVault · 1.0','<h2>本地项目清理</h2><h3>选择范围</h3><p>支持本地 NTFS 文件夹。启动时只读扫描全部已登记的本机 Codex 项目。其他项目也能手动选择，按工程标记或一级目录分组，跳过链接、离线文件、.git 和恢复库。文件大小按长度汇总，不是占用的分配簇。</p><h3>自动识别</h3><p>按模块识别技术栈，结合源码、构建标志、文件格式和输出证据判断。点开项目可查看各类文件的识别依据和保留示例。无法确认用途时保留。</p><h3>清理等级</h3><p>标准清理处理 24 小时以上的常规缓存。深度清理对 1 小时以上的匹配缓存保留恢复包，直接删除符合条件且已满 24 小时的中间产物。保留视频分段、每段首尾帧和编号为 10 的倍数的参考帧。分段缺失或无法核实时保留该段全部帧。彻底删除还包含分段和参考帧，可选旧日志。该档所有文件不进回收站，不留恢复包，无法通过本工具撤销。不清理整棵依赖目录或历史 ZIP。请自行核对文件并保留工程备份。</p><h3>如何恢复</h3><p>重新选择同一个扫描根目录，打开操作记录。请保留根目录里的 .ProjectVault-Archive 和本机应用数据。恢复文件内容与修改时间，不还原其他元数据。休眠表示清理缓存并暂停该项目的推荐。</p>'+btn('知道了','closeD()','','primary'))}
function progress(text){
 const cancel=text.startsWith('正在扫描')||text.startsWith('正在读取')||text.startsWith('已统计');
 if(locked&&$('progress')&&!!$('cancel')===cancel){$('progress').textContent=text;return}
 show('正在处理','<div class="row" style="padding:22px 0"><span class="spin">'+icon('refresh',20)+'</span><b id="progress">'+esc(text)+'</b></div>'+(cancel?'<button id="cancel" class="btn" onclick="send(\'cancel\')">取消扫描</button>':'<p class="dim">任务结束前请保持窗口打开。</p>'),true);
}
window.chrome.webview.addEventListener('message',e=>{
 const m=e.data;if(m.type==='codex'){receiveCatalog(m);return}
 if(m.type==='busy'){progress(m.message);return}
 locked=false;
 if(m.type==='paths'){pathPage(m);return}
 closeD();
 if(m.type==='batch'){batchReport(m);return}
 if(m.type==='scan'){
   const same=data?.scan.root===m.scan.root;data=m;marked.clear();if(!same)sort=m.scan.all?'ready':'bytes';
   level='Standard';projectRows();
   pick=0;q='';notice=m.message||'';if(!same||page==='codex')page='home';
   const v=sum(ready());unit=v>1024**3?1024**3:v>1024**2?1024**2:1024;goal=Math.max(.01,Math.round(v/unit*50)/100);
   render();if($('recommend'))auto();else{selected=new Set(ready().map(p=>p.id))}window.scrollTo(0,0);
   if(m.results)batchReport(m);
 }else if(m.type==='error'){show('操作未完成','<p>'+esc(m.message)+'</p><p class="sub">请检查项目状态和可用空间。发生中断后可重新扫描并查看操作记录。</p>'+btn('知道了','closeD()','','primary'))}
 else{notice=m.message;render()}
});
render();allRoots()

