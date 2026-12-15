namespace Browser.Workspace;

internal static class WorkspacePage
{
    public static string Build(string theme, IReadOnlyList<WorkspaceTabView> tabs)
    {
        var json = System.Text.Json.JsonSerializer.Serialize(tabs, new System.Text.Json.JsonSerializerOptions { PropertyNamingPolicy = System.Text.Json.JsonNamingPolicy.CamelCase })
            .Replace("<", "\\u003C").Replace(">", "\\u003E").Replace("&", "\\u0026");
        return Html.Replace("__THEME__", theme).Replace("__TABS__", json);
    }

    private const string Html = """
<!doctype html>
<html lang="ru"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1">
<title>Рабочее пространство</title>
<style>
*{box-sizing:border-box}html,body{margin:0;width:100%;height:100%;overflow:hidden;font-family:"Segoe UI",Arial,sans-serif}
body{--fg:#f4f3fb;--muted:#a3a6b8;--glass:rgba(38,42,57,.76);--stroke:rgba(255,255,255,.14);--accent:#b4a0ff;--shadow:rgba(0,0,0,.32);--panel:rgba(23,26,38,.9);background:radial-gradient(ellipse at 50% 35%,#28273c,#191d2a 55%,#11141d);color:var(--fg)}
body[data-theme="light"]{--fg:#252b3a;--muted:#747e91;--glass:rgba(255,255,255,.82);--stroke:rgba(80,90,120,.16);--accent:#6974c7;--shadow:rgba(56,67,100,.14);--panel:rgba(250,251,255,.96);background:radial-gradient(ellipse at 50% 35%,#fff,#edf1f8)}
header{height:76px;display:flex;align-items:center;gap:12px;padding:0 22px;border-bottom:1px solid var(--stroke);background:var(--glass);backdrop-filter:blur(24px);position:relative;z-index:5}
h1{font-size:18px;margin:0;font-weight:650;letter-spacing:-.03em}.sub{color:var(--muted);font-size:11px;margin-top:3px}
button,input{font:inherit;color:var(--fg)}button{border:1px solid var(--stroke);background:var(--glass);border-radius:11px;padding:9px 13px;cursor:pointer;transition:.16s}button:hover{border-color:var(--accent);background:color-mix(in srgb,var(--accent) 12%,var(--glass))}button:disabled{opacity:.35;cursor:default}
#filter{width:min(220px,20vw);height:34px;border:1px solid transparent;border-radius:10px;background:rgba(127,127,150,.10);padding:0 12px;outline:none;font-size:12px;transition:.18s}#filter:focus{border-color:color-mix(in srgb,var(--accent) 55%,transparent);background:var(--panel)}#minimal{height:34px;padding:0 11px;font-size:11px;border-color:transparent;background:rgba(127,127,150,.10);color:var(--muted)}#minimal.active{color:var(--accent);border-color:color-mix(in srgb,var(--accent) 45%,transparent);background:color-mix(in srgb,var(--accent) 12%,transparent)}.spacer{flex:1}
#board::-webkit-scrollbar{width:9px;height:9px}#board::-webkit-scrollbar-track{background:transparent}#board::-webkit-scrollbar-thumb{background:rgba(145,150,175,.28);border:2px solid transparent;background-clip:padding-box;border-radius:20px}#board::-webkit-scrollbar-thumb:hover{background:rgba(165,160,205,.48);border:2px solid transparent;background-clip:padding-box}#board{scrollbar-color:rgba(145,150,175,.35) transparent;scrollbar-width:thin}
body.minimal .tab-card{height:176px!important;border-radius:14px;backdrop-filter:blur(16px);box-shadow:0 8px 24px var(--shadow)}body.minimal .preview,body.minimal .preview-placeholder{height:104px;filter:saturate(.38) contrast(.94) brightness(.88)}body.minimal .card-meta{height:70px;padding:8px 11px}body.minimal .tab-url{display:none}body.minimal .tab-title{font-size:12px}body.minimal .tab-group{font-size:9px}body.minimal .tab-card.selected{box-shadow:0 0 0 2px color-mix(in srgb,var(--accent) 25%,transparent),0 10px 24px var(--shadow)}
#board{position:absolute;inset:77px 0 0;overflow:auto;overscroll-behavior:contain;touch-action:pan-y}
#canvas{position:relative;width:2400px;height:1600px;min-width:100%;min-height:100%;background-image:radial-gradient(var(--stroke) .8px,transparent .8px);background-size:26px 26px;user-select:none}
 .tab-card{position:absolute;width:250px;height:220px;border:1px solid var(--stroke);border-radius:17px;background:var(--glass);backdrop-filter:blur(20px);box-shadow:0 12px 32px var(--shadow);overflow:hidden;cursor:grab;user-select:none;touch-action:pan-y;z-index:1;transition:left .045s linear,top .045s linear,border-color .12s,box-shadow .12s,transform .12s}
 .group-frame{position:absolute;border:2px solid color-mix(in srgb,var(--accent) 78%,transparent);border-radius:23px;background:color-mix(in srgb,var(--accent) 5%,transparent);pointer-events:none;z-index:8;transition:left .045s linear,top .045s linear,width .045s linear,height .045s linear;box-shadow:0 0 0 1px color-mix(in srgb,var(--accent) 12%,transparent),0 8px 26px var(--shadow)}
 .group-frame .group-caption{position:absolute;left:15px;top:-13px;padding:4px 11px;border:1px solid color-mix(in srgb,var(--accent) 55%,var(--stroke));border-radius:9px;background:var(--panel);color:var(--accent);font-size:10px;font-weight:750;letter-spacing:.06em;text-transform:uppercase;max-width:220px;overflow:hidden;text-overflow:ellipsis;white-space:nowrap;pointer-events:auto;cursor:grab;touch-action:none;box-shadow:0 4px 14px var(--shadow)}
.tab-card:hover{border-color:color-mix(in srgb,var(--accent) 65%,var(--stroke))}.tab-card.selected{border:2px solid var(--accent);box-shadow:0 0 0 3px color-mix(in srgb,var(--accent) 17%,transparent),0 14px 34px var(--shadow)}
.tab-card.active-tab:after{content:"АКТИВНАЯ";position:absolute;right:11px;top:10px;font-size:9px;letter-spacing:.08em;color:var(--accent);font-weight:750;background:var(--panel);padding:4px 7px;border-radius:7px}
.tab-card.dragging{z-index:20;cursor:grabbing;transform:scale(1.015);box-shadow:0 20px 46px var(--shadow);border-color:var(--accent)}
.preview{display:block;width:100%;height:142px;object-fit:cover;object-position:top center;background:linear-gradient(135deg,color-mix(in srgb,var(--accent) 20%,var(--panel)),var(--panel));border-bottom:1px solid var(--stroke);pointer-events:none}
.preview-placeholder{height:142px;display:grid;place-items:center;background:linear-gradient(135deg,color-mix(in srgb,var(--accent) 17%,var(--panel)),var(--panel));color:var(--accent);font-size:30px;font-weight:700;border-bottom:1px solid var(--stroke)}
.card-meta{height:76px;padding:9px 12px 8px;display:flex;flex-direction:column;gap:4px;min-width:0}
.tab-title{font-size:12px;font-weight:700;white-space:nowrap;overflow:hidden;text-overflow:ellipsis;padding-right:25px}
.tab-url{font-size:10px;color:var(--muted);white-space:nowrap;overflow:hidden;text-overflow:ellipsis}
.tab-group{font-size:9px;color:var(--accent);margin-top:auto;letter-spacing:.04em;white-space:nowrap;overflow:hidden;text-overflow:ellipsis}
.close{position:absolute;right:8px;top:8px;width:25px;height:25px;padding:0;border-radius:8px;opacity:0;pointer-events:none;display:grid;place-items:center;background:var(--panel);z-index:2}
.tab-card:hover .close,.tab-card.selected .close{opacity:1;pointer-events:auto}
#lasso{position:absolute;inset:0;width:100%;height:100%;pointer-events:none;z-index:50;overflow:visible}
#lassoPath{fill:color-mix(in srgb,var(--accent) 14%,transparent);stroke:var(--accent);stroke-width:2;stroke-linecap:round;stroke-linejoin:round;stroke-dasharray:6 4}
#empty{position:absolute;left:50%;top:44%;transform:translate(-50%,-50%);text-align:center;color:var(--muted);font-size:14px;pointer-events:none}
#toast{position:fixed;bottom:20px;left:50%;transform:translateX(-50%);padding:9px 14px;border:1px solid var(--stroke);border-radius:11px;background:var(--panel);color:var(--muted);opacity:0;transition:.2s;pointer-events:none;z-index:30}
#context{position:fixed;display:none;min-width:190px;padding:6px;border:1px solid var(--stroke);border-radius:14px;background:var(--panel);box-shadow:0 18px 48px var(--shadow);backdrop-filter:blur(24px);z-index:1000}
#context button{display:block;width:100%;text-align:left;border:0;background:transparent;padding:9px 11px;border-radius:8px;font-size:12px}#context button:hover{background:color-mix(in srgb,var(--accent) 17%,transparent)}#context .danger{color:#ff858e}
#group-labels{position:absolute;inset:0;pointer-events:none;z-index:0}.group-label{position:absolute;color:var(--muted);font-size:11px;font-weight:700;letter-spacing:.06em;text-transform:uppercase;opacity:.85}
#count{font-variant-numeric:tabular-nums;color:var(--muted);font-size:11px;white-space:nowrap}
@media(max-width:760px){header{padding:0 10px;gap:7px}h1{font-size:15px}.sub{display:none}#filter{width:120px}.tab-card{width:220px;height:200px}.preview,.preview-placeholder{height:124px}.card-meta{height:76px}}
</style></head>
<body data-theme="__THEME__">
<header>
 <div><h1>Рабочее пространство</h1><div class="sub">Свайп от правого края влево возвращает к странице. Обводи вкладки мышью, чтобы выделить.</div></div>
 <div class="spacer"></div>
 <input id="filter" type="search" placeholder="Найти вкладку…" autocomplete="off">
 <button id="minimal" type="button" title="Единый минималистичный стиль">Минимализм</button>
 <span id="count">0 вкладок</span>
 <button id="actions">Действия ▾</button>
</header>
<div id="board"><div id="canvas"><div id="group-labels"></div><div id="empty">Открытые вкладки появятся здесь</div><svg id="lasso"><path id="lassoPath"></path></svg></div></div>
<div id="context">
 <button data-action="group">✚　Сгруппировать выбранные</button>
 <button data-action="ungroup">↗　Убрать из группы</button>
 <button data-action="select-all">▧　Выбрать все</button>
 <button data-action="clear">Очистить выделение</button>
 <button data-action="close-selected" class="danger">×　Закрыть выбранные</button>
 <button data-action="close-all" class="danger">⌫　Закрыть все вкладки</button>
</div>
<div id="toast"></div>
<script>
let tabs=__TABS__;
const canvas=document.getElementById('canvas'),board=document.getElementById('board'),lasso=document.getElementById('lasso'),lassoPath=document.getElementById('lassoPath'),menu=document.getElementById('context');
const selected=new Set();let drawing=null,drag=null,touch=null,menuTarget=null,inertiaFrame=0,navigationSwipe=null,groupDrag=null;
const byId=id=>tabs.find(t=>t.id===id);
function post(message){if(window.chrome?.webview)chrome.webview.postMessage(message)}
function safeText(value){return String(value??'')}
function notify(message){const el=document.getElementById('toast');el.textContent=message;el.style.opacity='1';clearTimeout(notify.timer);notify.timer=setTimeout(()=>el.style.opacity='0',1700)}
function updateToolbar(){const visible=tabs.filter(matches).length;document.getElementById('count').textContent=visible+' / '+tabs.length+' вкладок';document.getElementById('empty').style.display=tabs.length?'none':'block'}
function matches(t){const q=document.getElementById('filter').value.trim().toLocaleLowerCase();return !q||[t.title,t.url,t.group].some(v=>safeText(v).toLocaleLowerCase().includes(q))}
function saveLayout(){post('workspace:layout:'+JSON.stringify(tabs.map(({id,x,y,width,height,group})=>({id,x,y,width,height,group}))))}
function render(){
 canvas.querySelectorAll('.tab-card').forEach(el=>el.remove());
 tabs.forEach(tab=>{
  const el=document.createElement('article');el.className='tab-card'+(selected.has(tab.id)?' selected':'')+(tab.active?' active-tab':'');el.dataset.id=tab.id;el.style.cssText='left:'+tab.x+'px;top:'+tab.y+'px;width:'+tab.width+'px;height:'+tab.height+'px';el.style.display=matches(tab)?'block':'none';
  if(tab.preview){const img=document.createElement('img');img.className='preview';img.alt='';img.src=tab.preview;el.append(img)}
  else{const ph=document.createElement('div');ph.className='preview-placeholder';ph.textContent=(tab.title||'В').trim().slice(0,1).toUpperCase();el.append(ph)}
  const meta=document.createElement('div');meta.className='card-meta';
  const title=document.createElement('div');title.className='tab-title';title.textContent=safeText(tab.title);
  const url=document.createElement('div');url.className='tab-url';url.textContent=safeText(tab.url||'Внутренняя страница');
  const group=document.createElement('div');group.className='tab-group';group.textContent='Группа: '+safeText(tab.group||'Без группы');
  meta.append(title,url,group);
  const close=document.createElement('button');close.className='close';close.type='button';close.textContent='×';close.title='Закрыть вкладку';close.setAttribute('aria-label','Закрыть вкладку');
  close.addEventListener('pointerdown',e=>e.stopPropagation());close.addEventListener('click',e=>{e.stopPropagation();post('workspace:close:'+tab.id)});
  el.append(meta,close);el.addEventListener('pointerdown',e=>startCard(e,tab,el));el.addEventListener('dblclick',e=>{if(!e.target.closest('.close'))post('workspace:activate:'+tab.id)});
  canvas.append(el);
 });
 renderGroupLabels();updateToolbar();
}
function renderGroupLabels(){
  const layer=document.getElementById('group-labels');layer.replaceChildren();const groups=new Map();
  tabs.filter(matches).forEach(t=>{const name=t.group||'Без группы';if(name==='Без группы')return;if(!groups.has(name))groups.set(name,[]);groups.get(name).push(t)});
  for(const [name,items] of groups){
   if(items.length<2)continue;
   const x=Math.min(...items.map(t=>t.x))-14,y=Math.min(...items.map(t=>t.y))-34;
   const right=Math.max(...items.map(t=>t.x+t.width))+14,bottom=Math.max(...items.map(t=>t.y+t.height))+14;
   const frame=document.createElement('div');frame.className='group-frame';frame.style.left=x+'px';frame.style.top=y+'px';frame.style.width=(right-x)+'px';frame.style.height=(bottom-y)+'px';
   const caption=document.createElement('div');caption.className='group-caption';caption.textContent=name+' · '+items.length;caption.title='Перетащить всю группу';caption.addEventListener('pointerdown',e=>startGroupDrag(e,name));frame.append(caption);layer.append(frame);
  }
}
function startGroupDrag(e,name){
 if(e.pointerType==='mouse'&&e.button!==0)return;
 e.preventDefault();e.stopPropagation();
 const members=tabs.filter(t=>(t.group||'Без группы').toLocaleLowerCase()===name.toLocaleLowerCase());
 if(members.length<2)return;
 groupDrag={pointerId:e.pointerId,x:e.clientX,y:e.clientY,items:members.map(t=>({id:t.id,x:t.x,y:t.y}))};
 try{canvas.setPointerCapture(e.pointerId)}catch{}
}
document.addEventListener('pointermove',e=>{
 if(!groupDrag||e.pointerId!==groupDrag.pointerId)return;
 const dx=e.clientX-groupDrag.x,dy=e.clientY-groupDrag.y;
 groupDrag.items.forEach(item=>{
  const t=byId(item.id);if(!t)return;
  t.x=Math.max(0,item.x+dx);t.y=Math.max(0,item.y+dy);
  const card=canvas.querySelector('[data-id="'+item.id+'"]');
  if(card){card.style.left=t.x+'px';card.style.top=t.y+'px'}
 });
 renderGroupLabels();
},true);
document.addEventListener('pointerup',e=>{
 if(!groupDrag||e.pointerId!==groupDrag.pointerId)return;
 groupDrag=null;saveLayout();
},true);
document.addEventListener('pointercancel',e=>{
 if(groupDrag&&e.pointerId===groupDrag.pointerId)groupDrag=null;
},true);

function point(e){const r=canvas.getBoundingClientRect();return{x:e.clientX-r.left,y:e.clientY-r.top}}
function startCard(e,tab,el){
 if(navigationSwipe)return;
 if(e.pointerType==='touch'){touch={x:e.clientX,y:e.clientY,time:Date.now(),id:tab.id};return}
 if(e.button!==0||e.target.closest('button'))return;
 e.preventDefault();if(!selected.has(tab.id)){selected.clear();selected.add(tab.id);canvas.querySelectorAll('.tab-card').forEach(card=>card.classList.toggle('selected',selected.has(card.dataset.id)))}
 // Dragging any member of a group moves the entire group as one unit.
 const movingIds=new Set(selected);
 for(const id of [...movingIds]){const member=byId(id);if(member&&(member.group||'Без группы')!=='Без группы')tabs.filter(t=>t.group===member.group).forEach(t=>movingIds.add(t.id))}
 const p=point(e);drag={startX:p.x,startY:p.y,items:[...movingIds].map(id=>{const t=byId(id);return{id,x:t.x,y:t.y}}),moved:false,samples:[{x:e.clientX,y:e.clientY,time:performance.now()}]};el.setPointerCapture(e.pointerId);drag.items.forEach(item=>canvas.querySelector('[data-id="'+item.id+'"]')?.classList.add('dragging'));el.onpointermove=moveCard;el.onpointerup=endCard;el.onpointercancel=endCard;
}
function moveCard(e){if(!drag)return;const p=point(e),dx=p.x-drag.startX,dy=p.y-drag.startY;if(Math.abs(dx)+Math.abs(dy)>2)drag.moved=true;drag.samples.push({x:e.clientX,y:e.clientY,time:performance.now()});if(drag.samples.length>4)drag.samples.shift();drag.items.forEach(item=>{const t=byId(item.id);if(!t)return;t.x=Math.max(0,item.x+dx);t.y=Math.max(0,item.y+dy);const el=canvas.querySelector('[data-id="'+item.id+'"]');if(el){el.style.left=t.x+'px';el.style.top=t.y+'px'}});renderGroupLabels()}
function endCard(e){if(!drag)return;const el=e.currentTarget;drag.items.forEach(item=>canvas.querySelector('[data-id="'+item.id+'"]')?.classList.remove('dragging'));el.onpointermove=null;el.onpointerup=null;el.onpointercancel=null;const state=drag;drag=null;if(state.moved){const a=state.samples[Math.max(0,state.samples.length-2)],b=state.samples[state.samples.length-1],dt=Math.max(1,b.time-a.time);let vx=(b.x-a.x)/dt,vy=(b.y-a.y)/dt;const speed=Math.hypot(vx,vy);if(speed>.18){cancelAnimationFrame(inertiaFrame);let last=performance.now();const tick=now=>{const delta=Math.min(32,now-last);last=now;state.items.forEach(item=>{const t=byId(item.id);if(!t)return;t.x=Math.max(0,t.x+vx*delta);t.y=Math.max(0,t.y+vy*delta);const card=canvas.querySelector('[data-id="'+item.id+'"]');if(card){card.style.left=t.x+'px';card.style.top=t.y+'px'}});renderGroupLabels();vx*=Math.pow(.91,delta/16);vy*=Math.pow(.91,delta/16);if(Math.hypot(vx,vy)>.025)inertiaFrame=requestAnimationFrame(tick);else saveLayout()};inertiaFrame=requestAnimationFrame(tick)}else saveLayout()}}
function insidePolygon(p,poly){let inside=false;for(let i=0,j=poly.length-1;i<poly.length;j=i++){const a=poly[i],b=poly[j];if(((a.y>p.y)!==(b.y>p.y))&&(p.x<(b.x-a.x)*(p.y-a.y)/(b.y-a.y)+a.x))inside=!inside}return inside}
function updateLasso(){lassoPath.setAttribute('d',drawing?.points.length?('M '+drawing.points.map(p=>p.x+','+p.y).join(' L ')+(drawing.closed?' Z':'')): '')}
function startLasso(e){
 if(navigationSwipe)return;
 if(e.pointerType==='touch'){touch={x:e.clientX,y:e.clientY,time:Date.now(),id:null};return}
 if(e.button!==0||e.target.closest('.tab-card'))return;
 e.preventDefault();const p=point(e);drawing={points:[p],closed:false,additive:e.ctrlKey};if(!drawing.additive)selected.clear();canvas.setPointerCapture(e.pointerId);updateLasso();renderSelection();
}
function renderSelection(){canvas.querySelectorAll('.tab-card').forEach(el=>el.classList.toggle('selected',selected.has(el.dataset.id)));updateToolbar()}
canvas.addEventListener('pointerdown',startLasso);
canvas.addEventListener('pointermove',e=>{
 if(touch){return}
 if(!drawing)return;const p=point(e),last=drawing.points[drawing.points.length-1];if(Math.hypot(p.x-last.x,p.y-last.y)<5)return;drawing.points.push(p);updateLasso();
 const poly=drawing.points;tabs.forEach(t=>{const center={x:t.x+t.width/2,y:t.y+t.height/2};if(insidePolygon(center,poly))selected.add(t.id);else if(!drawing.additive)selected.delete(t.id)});renderSelection();
});
function endGesture(e){
 if(touch){const dx=e.clientX-touch.x,dy=e.clientY-touch.y,id=touch.id;touch=null;if(Math.abs(dx)>65&&Math.abs(dx)>Math.abs(dy)*1.25){if(dx<0)post('workspace:home');else post('workspace:previous')}else if(id){post('workspace:activate:'+id)}return}
 if(!drawing)return;drawing.closed=true;updateLasso();const poly=drawing.points;if(poly.length>=3){tabs.forEach(t=>{if(insidePolygon({x:t.x+t.width/2,y:t.y+t.height/2},poly))selected.add(t.id)});renderSelection()}drawing=null;setTimeout(()=>{lassoPath.setAttribute('d','')},140);updateToolbar()
}
// Touch Events avoid the pointer-capture cancellation that WebView2 can trigger during native panning.
let nativeTouchStart=null,nativeTouchHandled=false,nativeTouchSeen=false;
document.addEventListener('touchstart',e=>{
 if(e.touches.length!==1||e.target.closest('button,input,#context,.close')){nativeTouchStart=null;return}
 nativeTouchSeen=true;const p=e.touches[0];nativeTouchStart={x:p.clientX,y:p.clientY};nativeTouchHandled=false;
},{capture:true,passive:true});
document.addEventListener('touchmove',e=>{
 if(!nativeTouchStart||e.touches.length!==1)return;
 const p=e.touches[0],dx=p.clientX-nativeTouchStart.x,dy=p.clientY-nativeTouchStart.y;
 if(Math.abs(dx)>24&&Math.abs(dx)>Math.abs(dy)*1.2){e.preventDefault();nativeTouchHandled=true}
},{capture:true,passive:false});
document.addEventListener('touchend',e=>{
 if(!nativeTouchStart)return;
 const p=e.changedTouches[0],dx=p.clientX-nativeTouchStart.x,dy=p.clientY-nativeTouchStart.y;
 if(nativeTouchHandled&&Math.abs(dx)>65&&Math.abs(dx)>Math.abs(dy)*1.2)post(dx<0?'workspace:home':'workspace:previous');
 nativeTouchStart=null;nativeTouchHandled=false;nativeTouchSeen=false;
},{capture:true,passive:true});
document.addEventListener('touchcancel',()=>{nativeTouchStart=null;nativeTouchHandled=false;nativeTouchSeen=false},{capture:true,passive:true});
// Pointer fallback for pen and touch devices which do not emit Touch Events.
document.addEventListener('pointerdown',e=>{
 if(e.pointerType!=='touch'||e.target.closest('button,input,#context,.close'))return;
 navigationSwipe={x:e.clientX,y:e.clientY,id:e.pointerId};
},true);
document.addEventListener('pointerup',e=>{
 if(!navigationSwipe||e.pointerId!==navigationSwipe.id)return;
 const dx=e.clientX-navigationSwipe.x,dy=e.clientY-navigationSwipe.y;
 if(!nativeTouchSeen&&Math.abs(dx)>70&&Math.abs(dx)>Math.abs(dy)*1.25)post(dx<0?'workspace:home':'workspace:previous');
 navigationSwipe=null;
},true);
document.addEventListener('pointercancel',()=>navigationSwipe=null,true);
let workspaceWheelX=0,workspaceWheelReset=0;
document.addEventListener('wheel',e=>{
 if(Math.abs(e.deltaX)<=Math.abs(e.deltaY)*1.15)return;
 workspaceWheelX+=e.deltaX;clearTimeout(workspaceWheelReset);
 workspaceWheelReset=setTimeout(()=>workspaceWheelX=0,180);
 if(Math.abs(workspaceWheelX)>62){post(workspaceWheelX>0?'workspace:home':'workspace:previous');workspaceWheelX=0;}
},{passive:true});

canvas.addEventListener('pointerup',endGesture);canvas.addEventListener('pointercancel',()=>{touch=null;drawing=null;lassoPath.setAttribute('d','')});
function openMenu(x,y){menu.style.display='block';const w=menu.offsetWidth,h=menu.offsetHeight;menu.style.left=Math.min(x,innerWidth-w-10)+'px';menu.style.top=Math.min(y,innerHeight-h-10)+'px'}
function closeMenu(){menu.style.display='none'}
canvas.addEventListener('contextmenu',e=>{e.preventDefault();const card=e.target.closest('.tab-card');if(card&&!selected.has(card.dataset.id)){selected.clear();selected.add(card.dataset.id);renderSelection()}menuTarget=card?.dataset.id||null;openMenu(e.clientX,e.clientY)});
document.getElementById('actions').addEventListener('click',e=>{const r=e.currentTarget.getBoundingClientRect();openMenu(r.left,r.bottom+6)});
document.addEventListener('pointerdown',e=>{if(!menu.contains(e.target)&&e.target.id!=='actions')closeMenu()});
menu.addEventListener('click',e=>{const action=e.target.closest('button')?.dataset.action;if(!action)return;closeMenu();const ids=[...selected];if(action==='group'){if(!ids.length){notify('Сначала выдели вкладки');return}const name=prompt('Название группы:','Новая группа');if(!name?.trim())return;const group=name.trim().slice(0,60);ids.forEach(id=>{const t=byId(id);if(t)t.group=group});const items=tabs.filter(t=>t.group===group);const startX=Math.max(24,Math.min(...items.map(t=>t.x))),startY=Math.max(44,Math.min(...items.map(t=>t.y)));items.forEach((t,i)=>{t.x=startX+(i%3)*276;t.y=startY+Math.floor(i/3)*244});render();saveLayout();notify('Группа «'+group+'» создана')}
 else if(action==='ungroup'){ids.forEach(id=>{const t=byId(id);if(t)t.group='Без группы'});render();saveLayout()}
 else if(action==='select-all'){tabs.forEach(t=>selected.add(t.id));renderSelection()}
 else if(action==='clear'){selected.clear();renderSelection()}
 else if(action==='close-selected'){if(ids.length)post('workspace:close-selected:'+JSON.stringify(ids))}
 else if(action==='close-all')post('workspace:close-all');
});
document.getElementById('filter').addEventListener('input',()=>{canvas.querySelectorAll('.tab-card').forEach(el=>{const t=byId(el.dataset.id);el.style.display=matches(t)?'block':'none'});renderGroupLabels();updateToolbar()});
document.getElementById('filter').addEventListener('keydown',e=>{if(e.key==='Escape'){e.currentTarget.value='';e.currentTarget.dispatchEvent(new Event('input'))}});
window.updateTabs=next=>{const old=new Map(tabs.map(t=>[t.id,t]));tabs=next.map(t=>({...old.get(t.id),...t,preview:old.get(t.id)?.preview||t.preview||null}));const keep=new Set(tabs.map(t=>t.id));for(const id of [...selected])if(!keep.has(id))selected.delete(id);render()};
window.setPreview=(id,data)=>{const t=byId(id);if(!t||!data)return;t.preview=data;const el=canvas.querySelector('[data-id="'+id+'"]');if(!el)return;const old=el.querySelector('.preview,.preview-placeholder');const img=document.createElement('img');img.className='preview';img.alt='';img.src=data;if(old)old.replaceWith(img);else el.prepend(img)};
document.getElementById('minimal').addEventListener('click',e=>{document.body.classList.toggle('minimal');e.currentTarget.classList.toggle('active',document.body.classList.contains('minimal'))});
render();
</script></body></html>
""";
}

