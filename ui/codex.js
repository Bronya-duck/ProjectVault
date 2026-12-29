// Metadata stays in the WebView's memory only. All paths are resolved again on the host.
let cx=null,cxGroups=[],threads=[],cxVersion=0,cxView='registered',cxQuery='',cxSort='weight',cxGroup=-1,cxLimit=60,cxLoading=true,cxReadAt=0;
const cxTime=n=>n?dt(n*1000):'未记录';
const cxSize=t=>t.logBytes===null&&!t.images?'—':fmt((t.logBytes||0)+t.images);
const cxCount=ts=>ts.reduce((n,t)=>n+Number(!t.agent),0);
const cxPath=s=>s.replaceAll('/','\\').replace(/\\+$/,'').toLowerCase();
const inside=(p,r)=>!!r&&(p===r||p.startsWith(r+'\\'));
function receiveCatalog(m){
 cx=m.catalog;cxVersion=m.version;cxLoading=false;cxReadAt=Date.now();
 const old=cxGroups[cxGroup]?.path;
 threads=[];
 cxGroups=cx.groups.map((g,index)=>{
   const ts=g.threads.map(t=>{
     const a={...t,key:threads.length,group:index,weight:(t.logBytes||0)+t.images};
     threads.push(a);return a
   });
   return {...g,index,threads:ts,main:cxCount(ts),weight:sum(ts,'weight'),updated:ts.reduce((a,t)=>Math.max(a,t.updated),0)}
 });
 cxGroup=old?cxGroups.findIndex(g=>g.path===old):-1;
 if(!cxGroups.some(g=>g.registered)&&cxView==='registered')cxView='unassigned';
 if(!locked&&!$('drawer').open)render()
}
function cxBanner(){
 const count=cxGroups.filter(g=>g.registered).length;
 return '<button class="panel cxBanner" onclick="go(\'codex\')"><div class="row"><div class="vicon">'+icon('code',22)+'</div><div class="grow"><h3>Codex 空间 <span class="pill">只读</span></h3><p class="dim">'+(cxLoading?'正在识别本机项目和对话…':threads.length||count?'已识别 '+count+' 个项目 · '+cxCount(threads)+' 条主对话 · '+(threads.length-cxCount(threads))+' 条子代理记录':'查看本机 Codex 索引状态')+'</p></div></div><span class="row green">查看关联 '+icon('right',16)+'</span></button>'
}
function cxRefresh(){
 cxLoading=true;render();send('codex')
}
function cxOnFocus(){
 if(cxLoading||locked||$('drawer').open||Date.now()-cxReadAt<30000)return;
 if((!data&&page==='home')||page==='codex')send('codex')
}
window.addEventListener('focus',cxOnFocus)
function cxTab(t){cxView=t;cxGroup=-1;cxLimit=60;render()}
function cxOpen(i){cxGroup=i;cxView='main';cxLimit=60;cxQuery='';render();window.scrollTo(0,0)}
function cxGo(i){closeD();page='codex';cxOpen(i)}
function cxBack(){cxView=cxGroups[cxGroup]?.registered?'registered':'unassigned';cxGroup=-1;cxQuery='';cxLimit=60;render()}
function cxScan(index){closeD();send('scanCodex',{version:cxVersion,index})}
function cxButtons(g){
 return g.canScan?btn('扫描项目目录','cxScan('+g.index+')','disk','primary mini'):'<span class="tag">目录不可用或受保护</span>'
}
function codexPage(){
 if(!cx)return empty('正在读取本机索引…');
 const g=cxGroups[cxGroup],scope=g?g.threads:threads,main=scope.filter(t=>!t.agent),sub=scope.length-main.length;
 const groups=cxGroups.filter(g=>g.registered);
 const known=scope.filter(t=>t.logBytes!==null);
 const cats=g?[['main','主对话'],['archived','已归档'],['agents','子代理']]:[['registered','已登记项目'],['unassigned','独立目录'],['main','全部主对话'],['archived','已归档'],['agents','子代理']];
 const cards=[['主对话',main.length,'含 '+main.filter(t=>t.archived).length+' 条已归档'],['子代理记录',sub,'单独计数'],['独立日志',fmt(sum(known,'logBytes')),known.length+' 个可统计文件'],['生成图片',fmt(sum(scope,'images')),'按对话 ID 关联']];
 const title=g?'<div class="between wrap"><div class="grow"><button class="link row" onclick="cxBack()">'+icon('left',15)+' 返回目录</button><h2 class="trunc" style="margin-top:9px">'+esc(g.name)+'</h2><div class="fname dim">'+esc(g.path||'未记录工作目录')+'</div></div>'+cxButtons(g)+'</div>':'<div class="between wrap"><span class="dim">已登记 '+groups.length+' 个项目　·　独立工作目录 '+cxGroups.filter(g=>!g.registered&&g.path).length+' 个</span><span class="pill">本机读取 · 清理保护</span></div>';
 return (cx.status?'<div class="hint">'+esc(cx.status)+'</div>':'')+title+'<div class="cxCards">'+cards.map(([label,val,note])=>'<div class="panel"><div class="dim">'+label+'</div><strong>'+val+'</strong><small>'+note+'</small></div>').join('')+'</div><div class="tip cxNote">共享索引和历史库共 <b>'+fmt(cx.shared)+'</b>，不分摊到单条对话。独立日志与生成图片单独计量，不含项目文件。没有可统计文件时显示「—」。'+(cx.unassignedImages?'另有 '+fmt(cx.unassignedImages)+' 生成图片尚未匹配。':'')+'</div><section class="panel"><div class="between wrap tableTop"><div class="row wrap cxTabs">'+cats.map(([key,label])=>'<button class="'+(cxView===key?'on':'')+'" onclick="'+(g?"cxView='"+key+"';cxLimit=60;render()":"cxTab('"+key+"')")+'">'+label+'</button>').join('')+'</div><div class="row"><label class="search">'+icon('search',16)+'<input id="cxSearch" type="search" placeholder="标题、路径或 ID" oninput="cxQuery=this.value;cxLimit=60;cxDraw()"></label><select id="cxSort" onchange="cxSort=this.value;cxDraw()"><option value="weight">文件大小</option><option value="updated">最近更新</option><option value="main">主对话数量</option></select></div></div><div id="cxList"></div></section><p class="subinfo">索引来源 '+esc(cx.source||'不可用')+' · 点击项目展开对话。点击对话可查看归属依据、工作目录及文件大小。仅使用索引元数据，未加载消息正文。</p>'
}
function cxDraw(){
 const isGroup=['registered','unassigned'].includes(cxView),s=cxQuery.trim().toLowerCase(),g=cxGroups[cxGroup];
 const match=t=>[t.title,t.cwd,t.id,t.parent,cxGroups[t.group].name].some(x=>x.toLowerCase().includes(s));
 let rows=isGroup?cxGroups.filter(v=>v.registered===(cxView==='registered')&&(!s||[v.name,v.path].some(x=>x.toLowerCase().includes(s))||v.threads.some(match))):(g?.threads||threads).filter(t=>(cxView==='agents'?t.agent:!t.agent&&(cxView!=='archived'||t.archived))&&(!s||match(t)));
 const k=!isGroup&&cxSort==='main'?'updated':cxSort;
 rows.sort((a,b)=>b[k]-a[k]||b.updated-a.updated);
 const cols=isGroup?['项目 / 工作目录','主对话','子代理','关联文件','最近更新']:['对话标题','归属','状态','关联文件','最近更新'];
 $('cxList').innerHTML='<div class="cxRow thead">'+cols.map(c=>'<span>'+c+'</span>').join('')+'<span></span></div>'+(rows.slice(0,cxLimit).map(t=>{
   const v=isGroup?t:cxGroups[t.group],day=t.updated?new Date(t.updated*1000).toLocaleDateString('zh-CN'):'—';
   const label=isGroup?v.name:t.title;
   return '<button class="cxRow" onclick="'+(isGroup?'cxOpen('+v.index+')':'cxDetail('+t.key+')')+'"><div class="row"><div class="vicon" style="background:'+palette[v.index%7]+'">'+icon(isGroup?'folder':'code',19)+'</div><div class="grow"><div class="name" title="'+esc(label)+'">'+esc(label)+'</div><div class="trunc dim sm" title="'+esc(v.path)+'">'+esc(isGroup?v.path||'缺少路径':t.cwd||v.name)+'</div></div></div><span class="trunc">'+(isGroup?v.main:esc(v.name))+'</span><span class="trunc">'+(isGroup?v.threads.length-v.main:t.archived?'已归档':t.agent?'子代理':'未归档')+'</span><b class="green">'+(isGroup?v.weight?fmt(v.weight):'—':cxSize(t))+'</b><small>'+day+'</small>'+icon('right',15)+'</button>'
 }).join('')||empty('没有符合当前条件的记录。'))+'<div class="between cxFoot"><small>共 '+rows.length+' 项</small>'+(cxLimit<rows.length?btn('显示更多','cxLimit+=60;cxDraw()','','mini'):'')+'</div>'
}
function cxDetail(key){
 const t=threads[key],g=cxGroups[t.group],parent=threads.find(x=>x.id===t.parent),children=threads.filter(x=>x.parent===t.id);
 show('对话关联详情','<h2>'+esc(t.title)+'</h2><p class="fname sub">'+esc(t.id)+'</p><div class="box">'+pair('关联项目',esc(g.name))+pair('依据',esc(t.evidence))+pair('类型',t.agent?'子代理':'主对话')+pair('归档状态',t.archived?'已归档':'未归档')+pair('最近更新',cxTime(t.updated))+'</div><p class="fname">'+esc(t.cwd||'无本地工作目录')+'</p>'+gap+pair('独立日志',t.logBytes===null?'无可单列文件':fmt(t.logBytes))+pair('已匹配生成图片',fmt(t.images))+pair('直接关联的下级记录',children.length)+(parent?btn('查看父对话','cxDetail('+parent.key+')','left'):'')+btn('查看该目录的全部对话','cxGo('+g.index+')','folder')+cxButtons(g)+'<p class="sub">只读记录。共享数据库的体积未计入该对话，关联目录不表示其中每个文件都由本次对话生成。</p>')
}
function cxRelated(path){
 const dir=cxPath(path);
 const contained=cxGroups.filter(g=>g.path&&inside(cxPath(g.path),dir));
 const parent=cxGroups.filter(g=>g.path&&inside(dir,cxPath(g.path))).sort((a,b)=>b.path.length-a.path.length)[0];
 if(parent&&!contained.includes(parent))contained.unshift(parent);
 return contained
}
function cxLinks(p){
 const links=cxRelated(p.path);
 if(!links.length)return '';
 return '<h3>Codex 关联目录</h3>'+links.map(g=>'<button class="between cxJump" onclick="cxGo('+g.index+')"><span class="grow"><b>'+esc(g.name)+'</b><div class="trunc dim sm">'+esc(g.path)+'</div></span><span class="green">'+g.main+' 条主对话</span>'+icon('right',16)+'</button>').join('')+'<p class="sub">上下级目录按路径关联，数字为该工作目录下的主对话总数。</p>'
}
