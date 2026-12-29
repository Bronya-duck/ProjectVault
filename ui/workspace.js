// Root selection is scoped to this scan. A filter change resets the selection.
const marked=new Set();
let needsSelection=false;
const extras=new Set();
let availableExtras=[];
let level='Standard';
const levels={
 Standard:['标准清理','shield','24 小时以上 · 可恢复'],
 Deep:['深度清理','layers','清理可重建产物 · 缓存可恢复'],
 Purge:['彻底删除','trash','扩大清理范围 · 全部不可恢复']
};
const permanent=()=>level==='Purge';
function modePicker(){
 if(!data||!['all','home','map','goal'].includes(page))return '';
 const active=data.scan.items.filter(p=>!data.asleep.includes(p.path));
 const options=active.flatMap(p=>p.choices).filter(e=>extras.has(e.path));
 const totals={Standard:sum(active),Deep:sum(active.map(p=>p.deep))+sum(options,'deepBytes'),Purge:sum(active.map(p=>p.purge))+sum(options,'bytes')};
 return '<div role="group" aria-label="清理等级" class="levels">'+Object.entries(levels).map(([key,[title,ic,hint]])=>
   '<button class="level '+key+'" title="所有项目的候选文件，未扣除恢复包" aria-pressed="'+(key===level)+'" onclick="chooseLevel(\''+key+'\')">'+icon(ic,21)+'<span><b>'+title+'</b><strong>'+fmt(totals[key])+'</strong><small>'+hint+'</small></span></button>'
 ).join('')+'</div>'+extraPicker()
}
function retentionText(e){
 return '保留 '+e.parts+' 个视频分段、'+e.keptFrames+' 张图片，共 '+fmt(e.keptBytes)
}
function extraPicker(){
 if(level==='Standard')return '';
 const direct=sum(ready())-sum(ready(),'cacheBytes');
 const breakdown=permanent()?'全部直接删除 · '+fmt(sum(ready())):'中间产物直接删除 '+fmt(direct)+'　·　可恢复缓存 '+fmt(sum(ready(),'cacheBytes'));

 const rows=availableExtras.map((e,i)=>{
   const selected=extras.has(e.path);
   const description=!e.auto?'仅限 7 天以上的指定日志，删除后无法回查。':!selected?'此目录暂不处理。':permanent()?'将删除全部匹配的编号帧和视频分段，保留成片及脚本。':retentionText(e);
   return '<label class="extraRow"><input type="checkbox" '+(selected?'checked':'')+' onchange="toggleExtra('+i+',this.checked)"><span class="grow"><b>'+esc(e.project)+' · '+esc(e.name)+'</b><small class="fname">'+esc(e.path)+'</small><small class="retention">'+description+'</small></span><span>'+e.count+' 个文件</span><b>'+fmt(e.bytes)+'</b></label>'
 }).join('');
 const note=permanent()?'包含符合条件的近期中间产物，旧日志另选。源文件、交付目录和用途不明的文件仍保留。':'按项目类型核对生成文件，保留最近 24 小时的中间产物。点击项目可查看识别依据。';
 return '<section class="panel extraPanel"><div class="between"><b>全部项目 · 处理方式</b><span>'+breakdown+'</span></div><p>'+note+'</p>'+(rows?'<div class="extraList">'+rows+'</div>':'')+'</section>'
}
function toggleExtra(index,on){
 const e=availableExtras[index];
 if(level==='Standard'||!e||locked)return;
 if(on)extras.add(e.path);else extras.delete(e.path);
 const scroll=document.querySelector('.extraList')?.scrollTop||0;
 chooseLevel(level,true);
 if(document.querySelector('.extraList'))document.querySelector('.extraList').scrollTop=scroll
}
function chosen(items){return level==='Standard'?[]:items.flatMap(p=>p.choices.filter(e=>(permanent()||e.auto)&&extras.has(e.path)))}
function hasDirect(p){return level==='Deep'&&p.ready>p.cacheBytes}
function deepReview(items){
 const caches=sum(items,'cacheBytes'),direct=sum(items)-caches;
 const dirs=chosen(items).map(e=>'<p class="fname">'+esc(e.path)+' · 删除 '+fmt(e.bytes)+'</p><p class="retention">'+retentionText(e)+'</p>').join('');
 return '<div class="box">'+pair('直接删除 · 中间产物',fmt(direct))+pair('备份后移除 · 缓存',fmt(caches))+'</div><div class="dangerBox"><b>中间产物不进回收站，不生成恢复包。</b>'+dirs+'<p>保留源文件、脚本和成片。'+(dirs?'参考帧无法还原完整序列。逐帧编辑可能需要重新渲染，请确认有备份或能够重建。':'下次构建可能变慢。')+'</p></div><div class="fixedActions"><label class="directAck"><input type="checkbox" id="acceptDirect" onchange="$(\'commitDeep\').disabled=!this.checked"> 我确认直接删除清单中的中间产物，无法撤销。</label><button class="btn primary danger" id="commitDeep" disabled onclick="applyPlan()">确认深度清理</button>'+btn('取消','closeD()')+'</div>'
}
function checkDelete(){
 $('commitPurge').disabled=$('phrase').value!=='彻底删除'||!!$('acceptExtras')&&!$('acceptExtras').checked;
}
function reviewExtras(items){
 const rows=chosen(items);
 if(!rows.length)return '';
 return '<div class="dangerBox"><b>其中 '+rows.length+' 组渲染文件或日志 · '+fmt(sum(rows,'bytes'))+'</b>'+rows.map(e=>'<p class="fname">'+esc(e.name)+' · '+esc(e.path)+' · '+fmt(e.bytes)+'</p>').join('')+'<label><input type="checkbox" id="acceptExtras" onchange="checkDelete()"> 我已确认这些文件有备份、可重建或无需保留。删除渲染帧后可能需要重新渲染。</label></div>'
}
function projectRows(){
 if(level==='Standard'){
   needsSelection=false;
   extras.clear();
   data.scan.items.flatMap(p=>p.choices).filter(e=>e.auto).forEach(e=>extras.add(e.path));
 }
 availableExtras=[];
 ps=data.scan.items.map((p,id)=>{
   const row={...p,...(level==='Standard'?{}:permanent()?p.purge:p.deep),id,age:+new Date(p.last),asleep:data.asleep.includes(p.path),idle:Date.now()-new Date(p.last)>14*86400000};
   if(level!=='Standard'&&!row.asleep){
     row.groups=[...row.groups];
     if(!permanent())row.choices=p.choices.filter(e=>e.deepCount>0).map(e=>({...e,name:'渲染帧',bytes:e.deepBytes,count:e.deepCount,keptBytes:e.bytes-e.deepBytes}));
     for(const e of row.choices){
       availableExtras.push({...e,project:p.name});
       if(extras.has(e.path)){row.ready+=e.bytes;row.count+=e.count;row.groups.push(e)}
     }
   }
   return row
 });
 availableExtras.sort((a,b)=>b.bytes-a.bytes);
}
function chooseLevel(key,refresh=false){
 if(!Object.hasOwn(levels,key)||key===level&&!refresh||locked)return;
 level=key;projectRows();
 const valid=new Set(ready().map(p=>p.id));
 const before=marked.size;
 for(const id of marked)if(!valid.has(id))marked.delete(id);
 notice=before!==marked.size?'部分已选项目在本档没有可处理的文件，已取消勾选。请核对清理范围。':'';
 if(before&&!marked.size)needsSelection=true;
 for(const id of selected)if(!valid.has(id))selected.delete(id);
 render();
}
function scopeLabel(n,filtered){
 const action=permanent()?'彻底删除':level==='Deep'?'深度清理':'清理';
 return n?action+'所选 ('+n+')':filtered?action+'筛选结果':(level==='Standard'?'一键':'')+action+'全部'
}
function bulkPage(){return data?.scan.all&&(page==='home'||page==='all')}
function allRoots(){send('scanAll')}
function profiles(p){
 const types=p.types.filter(t=>t!=='Git');
 if(types.length)return types;
 const categories=Object.values(p.preserved).sort((a,b)=>b.bytes-a.bytes);
 const main=categories.find(g=>['媒体与工程素材','文档与报告','数据与模型','源码与配置','交付与发布'].includes(g.name));
 return main?[main.name]:p.types.length?p.types:['未确定类型']
}
function projectBadge(p){
 if(p.problem)return '';
 const t=profiles(p);
 return '<span class="techBadge" title="'+esc(t.join(' · '))+'">'+esc(t[0])+(t.length>1?' +'+(t.length-1):'')+'</span>'
}
function matchesRoot(p){return [p.name,p.kind,p.path,...profiles(p)].join(' ').toLowerCase().includes(q.trim().toLowerCase())}
function decisions(p){
 const kept=Object.values(p.preserved).sort((a,b)=>b.bytes-a.bytes);
 const remainder=Math.max(0,p.bytes-p.ready-sum(kept,'bytes'));
 const explanation=permanent()?'未选中的日志或渲染目录。':level==='Deep'?'包括近期中间产物、保留的分段和参考帧，以及未选目录。':'扩展缓存与中间产物未加入标准清理。';
 const row=(g,reason)=>'<div class="whyRow"><div class="between"><b>'+esc(g.name)+(g.count?' · '+g.count.toLocaleString()+' 个':'')+'</b><strong>'+fmt(g.bytes)+'</strong></div><small>'+esc(reason)+'</small>'+(g.example?'<div class="fname">'+esc(g.example)+'</div>':'')+'</div>';
 const groups=p.groups.map(g=>row(g,g.reason||(g.auto?'已核对渲染描述、成片和文件时间。':'符合旧诊断日志路径和时间要求。'))).join('');
 return '<div class="profileTags">'+profiles(p).map(t=>'<span>'+esc(t)+'</span>').join('')+'</div>'+
  '<div class="decisions"><details open><summary>可清理 · '+fmt(p.ready)+'</summary>'+(groups||'<p class="dim">当前等级没有匹配项。</p>')+'</details>'+
  '<details '+(!groups?'open':'')+'><summary>保留 · '+fmt(p.bytes-p.ready)+'</summary>'+
  (remainder?row({name:'本档未纳入',bytes:remainder},explanation):'')+kept.map(g=>row(g,g.reason)).join('')+
  '<small>每类显示一个文件示例。跳过的目录不计入总量。</small></details></div>'
}
function visibleRoots(){return ready().filter(matchesRoot)}
function rootIds(){return needsSelection?[]:visibleRoots().filter(p=>!marked.size||marked.has(p.id)).map(p=>p.id)}
function toggleRoot(id,on){needsSelection=false;if(on)marked.add(id);else marked.delete(id);syncSelected()}
function markVisible(on){
 needsSelection=false;
 marked.clear();if(on)visibleRoots().forEach(p=>marked.add(p.id));
 document.querySelectorAll('#roots input[data-id]').forEach(c=>c.checked=marked.has(+c.dataset.id));
 syncSelected()
}
function syncSelected(){
 const el=$('selectAll');if(!el)return;
 const visible=visibleRoots(),selected=visible.filter(p=>marked.has(p.id));
 el.disabled=!visible.length;el.checked=visible.length>0&&selected.length===visible.length;
 el.indeterminate=selected.length>0&&!el.checked;
 $('selectionLabel').textContent=selected.length?'已选 '+selected.length+' 个项目 · '+fmt(sum(selected)):'可处理 '+visible.length+' 个项目 · '+fmt(sum(visible));
 $('bulkButton').disabled=needsSelection||visible.length===0;
 const label=needsSelection?'请重新选择项目':scopeLabel(selected.length,q.trim())+(!selected.length&&q.trim()?' ('+visible.length+')':'');
 $('bulkButton').innerHTML=icon(permanent()?'trash':'star',16)+label;
 const b=document.querySelector('.mainTop .primary');
 if(b){b.innerHTML=icon(permanent()?'trash':'star',16)+label;b.title=label;b.disabled=needsSelection||!visible.length}
 $('clearSelection').hidden=!selected.length
}
function workspaceHero(){
 const items=data.scan.items,unavailable=items.filter(p=>p.problem).length;
 const [num,u]=fmt(sum(items,'bytes')).split(' ');
 return '<div class="hero projectsHero">'+art+'<div class="row">'+icon('layers',19)+'全部项目 · 文件总量</div><div class="num">'+num+' <span>'+u+'</span></div><p>'+items.length+' 个登记目录　·　'+ready().length+' 个可清理　·　'+unavailable+' 个不可用</p>'+btn('查看空间地图',"go('map')",'map')+'</div>'
}
function workspaceTable(){
 return '<section class="panel rootsTable"><div class="between tableTop"><div class="row"><h2>全部项目</h2><span id="visibleCount" class="count"></span></div><div class="row"><label class="search">'+icon('search',16)+'<input id="rootQuery" type="search" placeholder="项目、类型或路径" oninput="q=this.value;marked.clear();drawWorkspace()"></label><select id="rootSort" onchange="sort=this.value;drawWorkspace()"><option value="ready">可清理量从大到小</option><option value="bytes">占用从大到小</option><option value="age">最近更新</option></select></div></div><div class="between bulkActions"><div class="row"><label class="row"><input type="checkbox" id="selectAll" onchange="markVisible(this.checked)">全选可清理项</label><span id="selectionLabel" class="green"></span><button class="link" id="clearSelection" onclick="markVisible(false)">清空选择</button></div><button class="btn primary mini" id="bulkButton" onclick="quick()">一键清理全部</button></div><div class="rootRow head"><span></span><span>项目 / 位置</span><span>状态</span><span>文件大小</span><span>可清理空间</span><span>单独操作</span></div><div id="roots"></div></section><div class="subinfo">扫描于 '+dt(data.scan.scanned)+' · '+data.scan.files.toLocaleString()+' 个文件 · 跳过 '+data.scan.skipped+' 项（受保护、链接或无法读取等）。每个已登记目录单独统计，子项目不会重复计入父项目。独立对话目录不自动加入。</div>'
}
function drawWorkspace(){
 const visible=ps.filter(matchesRoot).sort((a,b)=>b[sort]-a[sort]||b.bytes-a.bytes);
 $('visibleCount').textContent=visible.length+' 个';
 $('roots').innerHTML=visible.map(p=>{
  const ok=!p.problem&&p.ready>0&&!p.asleep;
  const value=p.problem?'—':fmt(p.bytes);
  const state=p.problem?'<span class="pill wait">不可用</span>':p.files?badge(p):'<span class="tag">空目录</span>';
  return '<div class="rootRow"><input type="checkbox" aria-label="选择 '+esc(p.name)+'" data-id="'+p.id+'" onchange="toggleRoot('+p.id+',this.checked)" '+(ok?'':'disabled ')+(marked.has(p.id)?'checked':'')+'><button class="row rootName" onclick="detail('+p.id+')" title="'+esc(p.path)+'">'+rowIcon(p)+'<div class="grow"><div class="rootTitle"><div class="name">'+esc(p.name)+'</div>'+projectBadge(p)+'</div><div class="trunc dim sm">'+esc(p.path)+'</div></div></button><div>'+state+'</div><span>'+value+'</span><span class="green">'+(ok?fmt(p.ready):'—')+'</span><div class="row">'+(ok?btn(permanent()?'删除':'清理','confirmPack(['+p.id+'])','','mini'):'')+'<button class="plain" onclick="detail('+p.id+')" aria-label="项目详情">'+icon('right',15)+'</button></div></div>'
 }).join('')||empty('没有匹配的项目。');
 syncSelected()
}
function batchReport(m){
 const rows=m.results.map(r=>'<div class="lineitem"><div class="between"><b>'+esc(r.name)+'</b><span class="'+(r.problem?'dim':'green')+'">'+(r.problem?'未完成':fmt(r.saved))+'</span></div><div class="fname dim sm">'+esc(r.path)+'</div><p class="sub">'+(r.problem?esc(r.problem):'清理 '+r.files+' 个文件 · 直接删除 '+r.direct+' 个 · 跳过 '+r.skipped+' 个')+'</p>'+(r.warning?'<p class="hint">'+esc(r.warning)+'</p>':'')+'</div>').join('');
 show('清理结果','<p class="tip">'+esc(m.message)+'</p>'+rows+'<div class="fixedActions">'+btn('查看操作记录',"closeD();go('log')",'history','primary')+btn('完成','closeD()')+'</div>')
}
