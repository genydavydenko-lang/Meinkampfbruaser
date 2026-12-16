namespace Browser.Workspace;

internal static class WorkspacePage
{
    public static string Build(string theme, IReadOnlyList<WorkspaceTabView> tabs)
    {
        var json = System.Text.Json.JsonSerializer.Serialize(tabs, new System.Text.Json.JsonSerializerOptions { PropertyNamingPolicy = System.Text.Json.JsonNamingPolicy.CamelCase })
            .Replace("<", "\\u003C").Replace(">", "\\u003E").Replace("&", "\\u0026");
        return Html
            .Replace("__THEME__", theme)
            .Replace("__TABS__", json)
            .Replace("</script></body></html>", "</script>\n" + InternalNavigation.Script + "\n</body></html>");
    }

    private const string Html = """
<!doctype html>
<html lang="ru"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1">
<title>Рабочее пространство</title>
<style>
*{box-sizing:border-box}html,body{margin:0;width:100%;height:100%;overflow:hidden;font-family:"Segoe UI",Arial,sans-serif}
body{--fg:#f4f3fb;--muted:#a3a6b8;--glass:rgba(38,42,57,.76);--stroke:rgba(255,255,255,.14);--accent:#b4a0ff;--shadow:rgba(0,0,0,.32);--panel:rgba(23,26,38,.9);background:radial-gradient(ellipse at 50% 35%,#28273c,#191d2a 55%,#11141d);color:var(--fg)}
body[data-theme="light"]{--fg:#252b3a;--muted:#747e91;--glass:rgba(255,255,255,.82);--stroke:rgba(80,90,120,.16);--accent:#6974c7;--shadow:rgba(56,67,100,.14);--panel:rgba(250,251,255,.96);background:radial-gradient(ellipse at 50% 35%,#fff,#edf1f8)}
header{height:72px;display:flex;align-items:center;gap:12px;padding:0 22px;border-bottom:1px solid var(--stroke);background:var(--glass);backdrop-filter:blur(24px);position:relative;z-index:5}
h1{font-size:18px;margin:0;font-weight:650;letter-spacing:-.03em}.sub{color:var(--muted);font-size:11px;margin-top:3px}
button,input{font:inherit;color:var(--fg)}button{border:1px solid var(--stroke);background:var(--glass);border-radius:10px;padding:9px 13px;cursor:pointer;transition:border-color .16s,background .16s}button:hover{border-color:var(--accent);background:color-mix(in srgb,var(--accent) 12%,var(--glass))}button:disabled{opacity:.35;cursor:default}
#filter{width:min(220px,20vw);height:34px;border:1px solid transparent;border-radius:10px;background:rgba(127,127,150,.10);padding:0 12px;outline:none;font-size:12px;transition:border-color .18s,background .18s}#filter:focus{border-color:color-mix(in srgb,var(--accent) 55%,transparent);background:var(--panel)}#minimal{height:34px;padding:0 11px;font-size:11px;border-color:transparent;background:rgba(127,127,150,.10);color:var(--muted)}#minimal.active{color:var(--accent);border-color:color-mix(in srgb,var(--accent) 45%,transparent);background:color-mix(in srgb,var(--accent) 12%,transparent)}.spacer{flex:1}
#board::-webkit-scrollbar{width:9px;height:9px}#board::-webkit-scrollbar-track{background:transparent}#board::-webkit-scrollbar-thumb{background:rgba(145,150,175,.28);border:2px solid transparent;background-clip:padding-box;border-radius:20px}#board::-webkit-scrollbar-thumb:hover{background:rgba(165,160,205,.48);border:2px solid transparent;background-clip:padding-box}#board{scrollbar-color:rgba(145,150,175,.35) transparent;scrollbar-width:thin}
body.minimal .tab-card{height:176px!important;border-radius:14px;backdrop-filter:blur(16px);box-shadow:0 8px 24px var(--shadow)}body.minimal .preview,body.minimal .preview-fallback{height:104px;filter:saturate(.38) contrast(.94) brightness(.88)}body.minimal .card-meta{height:70px;padding:8px 11px}body.minimal .tab-url{display:none}body.minimal .tab-title{font-size:12px}body.minimal .tab-group{font-size:9px}body.minimal .tab-card.selected{box-shadow:0 0 0 2px color-mix(in srgb,var(--accent) 25%,transparent),0 10px 24px var(--shadow)}
#board{position:absolute;inset:73px 0 0;overflow:auto;overscroll-behavior:contain;touch-action:pan-y}
#canvas{position:relative;width:100%;height:100%;min-width:100%;min-height:100%;background-image:radial-gradient(var(--stroke) .8px,transparent .8px);background-size:26px 26px;user-select:none}
body{animation:workspace-enter .22s cubic-bezier(.2,.75,.25,1) both}
@keyframes workspace-enter{from{opacity:0;transform:translateY(10px) scale(.992);filter:blur(3px)}to{opacity:1;transform:translateY(0) scale(1);filter:blur(0)}}
.tab-card{animation:card-enter .24s cubic-bezier(.2,.75,.25,1) both}
@keyframes card-enter{from{opacity:0;transform:translateY(9px) scale(.985)}to{opacity:1;transform:translateY(0) scale(1)}}
.tab-card{position:absolute;width:250px;height:220px;border:1px solid var(--stroke);border-radius:14px;background:linear-gradient(145deg,color-mix(in srgb,var(--glass) 92%,white 8%),var(--glass));backdrop-filter:blur(20px);box-shadow:0 12px 32px var(--shadow);overflow:hidden;cursor:grab;user-select:none;touch-action:pan-y;z-index:1;transition:border-color .12s,box-shadow .12s}
.group-frame{position:absolute;border:1.5px solid color-mix(in srgb,var(--accent) 78%,transparent);border-radius:16px;background:transparent;pointer-events:none;z-index:0;transition:opacity .16s ease,top .12s ease,left .12s ease,width .12s ease,height .12s ease}
.group-frame .group-caption{position:absolute;left:12px;top:3px;width:max-content;max-width:calc(100% - 24px);min-width:min(150px,calc(100% - 24px));height:clamp(30px,3.2vw,38px);padding:0 clamp(10px,1.4vw,16px);display:flex;align-items:center;border:1px solid color-mix(in srgb,var(--accent) 72%,var(--stroke));border-radius:11px;background:var(--panel);color:var(--accent);font-size:clamp(10px,1vw,13px);line-height:1.2;font-weight:750;letter-spacing:.045em;text-transform:uppercase;overflow:hidden;text-overflow:ellipsis;white-space:nowrap;pointer-events:auto;cursor:grab;touch-action:none;box-shadow:0 5px 16px var(--shadow);user-select:none}
.tab-card:hover{border-color:color-mix(in srgb,var(--accent) 65%,var(--stroke))}.tab-card.selected{border:2px solid var(--accent);box-shadow:0 0 0 3px color-mix(in srgb,var(--accent) 17%,transparent),0 14px 34px var(--shadow)}
.tab-card.active-tab:after{content:"АКТИВНАЯ";position:absolute;right:11px;top:10px;font-size:9px;letter-spacing:.08em;color:var(--accent);font-weight:750;background:var(--panel);padding:4px 7px;border-radius:7px}
.tab-card.dragging{z-index:20;cursor:grabbing;transform:scale(1.012);box-shadow:0 20px 46px var(--shadow);border-color:var(--accent)}
.preview{display:block;width:100%;height:142px;object-fit:cover;object-position:top center;background:linear-gradient(135deg,color-mix(in srgb,var(--accent) 20%,var(--panel)),var(--panel));border-bottom:1px solid var(--stroke);pointer-events:none}
.preview-fallback{height:142px;display:grid;place-items:center;background:linear-gradient(135deg,color-mix(in srgb,var(--accent) 17%,var(--panel)),var(--panel));border-bottom:1px solid var(--stroke);pointer-events:none}
.preview-fallback img{width:46px;height:46px;border-radius:12px;object-fit:contain;background:var(--glass);border:1px solid var(--stroke);padding:5px}
.preview-fallback svg{width:40px;height:40px;color:var(--muted);opacity:.75}
.card-meta{height:76px;padding:9px 12px 8px;display:flex;flex-direction:column;gap:4px;min-width:0}
.tab-title{font-size:12px;font-weight:700;white-space:nowrap;overflow:hidden;text-overflow:ellipsis;padding-right:25px}
.tab-url{font-size:10px;color:var(--muted);white-space:nowrap;overflow:hidden;text-overflow:ellipsis}
.tab-group{font-size:9px;color:var(--accent);margin-top:auto;letter-spacing:.04em;white-space:nowrap;overflow:hidden;text-overflow:ellipsis}
.close{position:absolute;right:8px;top:8px;width:25px;height:25px;padding:0;border-radius:8px;opacity:0;pointer-events:none;display:grid;place-items:center;background:var(--panel);z-index:2}
.tab-card:hover .close,.tab-card.selected .close{opacity:1;pointer-events:auto}
.resize{position:absolute;right:0;bottom:0;width:20px;height:20px;cursor:nwse-resize;z-index:2;opacity:.35;background:linear-gradient(135deg,transparent 0 48%,var(--muted) 48% 54%,transparent 54% 66%,var(--muted) 66% 72%,transparent 72%);pointer-events:none}
.tab-card:hover .resize,.tab-card.selected .resize{opacity:.75;pointer-events:auto}
#lasso{position:absolute;inset:0;width:100%;height:100%;pointer-events:none;z-index:50;overflow:visible}
#lassoPath{fill:color-mix(in srgb,var(--accent) 14%,transparent);stroke:var(--accent);stroke-width:2;stroke-linecap:round;stroke-linejoin:round;stroke-dasharray:6 4}
#empty{position:absolute;left:50%;top:44%;transform:translate(-50%,-50%);text-align:center;color:var(--muted);font-size:14px;pointer-events:none}
#toast{position:fixed;bottom:20px;left:50%;transform:translateX(-50%);padding:9px 14px;border:1px solid var(--stroke);border-radius:10px;background:var(--panel);color:var(--muted);opacity:0;transition:opacity .2s;pointer-events:none;z-index:30}
#context{position:fixed;display:none;min-width:190px;padding:6px;border:1px solid var(--stroke);border-radius:12px;background:var(--panel);box-shadow:0 18px 48px var(--shadow);backdrop-filter:blur(24px);z-index:1000}
#context button{display:block;width:100%;text-align:left;border:0;background:transparent;padding:9px 11px;border-radius:8px;font-size:12px}#context button:hover{background:color-mix(in srgb,var(--accent) 17%,transparent)}#context .danger{color:#ff858e}
#group-labels{position:absolute;inset:0;pointer-events:none;z-index:4}
#name-dialog{position:fixed;inset:0;z-index:1001;display:grid;place-items:center;padding:18px;background:rgba(8,10,16,.5);backdrop-filter:blur(8px)}
#name-dialog[hidden]{display:none!important}
#name-dialog form{width:min(380px,92vw);border:1px solid var(--stroke);border-radius:14px;background:var(--panel);padding:18px;box-shadow:0 24px 70px var(--shadow)}
#name-dialog h2{margin:0 0 12px;font-size:16px}#name-input{width:100%;height:38px;border:1px solid var(--stroke);border-radius:10px;background:rgba(127,127,150,.10);padding:0 12px;outline:none;font-size:13px}#name-input:focus{border-color:var(--accent)}#name-dialog .actions{display:flex;justify-content:flex-end;gap:8px;margin-top:16px}
#count{font-variant-numeric:tabular-nums;color:var(--muted);font-size:11px;white-space:nowrap}
@media(max-width:760px){header{padding:0 10px;gap:7px}h1{font-size:15px}.sub{display:none}#filter{width:120px}}
</style></head>
<body data-theme="__THEME__" data-ps-page="workspace">
<header>
 <div><h1>Первичный бульон</h1><div class="sub">Рабочее пространство. Стрелка влево возвращает на главную, обводи вкладки, чтобы выделить.</div></div>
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
 <button data-action="rename-group">✎　Переименовать группу</button>
 <button data-action="ungroup-group">⇱　Распустить группу</button>
 <button data-action="close-group" class="danger">×　Закрыть группу</button>
 <button data-action="select-all">▧　Выбрать все</button>
 <button data-action="clear">Очистить выделение</button>
 <button data-action="close-selected" class="danger">×　Закрыть выбранные</button>
 <button data-action="close-all" class="danger">⌫　Закрыть все вкладки</button>
</div>
<div id="name-dialog" hidden>
 <form id="name-form">
  <h2>Название группы</h2>
  <input id="name-input" maxlength="60" autocomplete="off" placeholder="Новая группа">
  <div class="actions"><button type="button" id="name-cancel">Отмена</button><button type="submit">Сохранить</button></div>
 </form>
</div>
<div id="toast"></div>
<script>
let tabs=__TABS__;
const canvas=document.getElementById('canvas'),board=document.getElementById('board'),lasso=document.getElementById('lasso'),lassoPath=document.getElementById('lassoPath'),menu=document.getElementById('context');
const nameDialog=document.getElementById('name-dialog'),nameForm=document.getElementById('name-form'),nameInput=document.getElementById('name-input');
const selected=new Set();
let drawing=null,drag=null,resizeDrag=null,groupDrag=null,menuTarget=null,pendingGroupIds=[],pendingMode='create',pendingRename='',pendingTabs=null;
let inertiaFrame=0,wheelFrame=0,wheelVX=0,wheelVY=0;
const MIN_W=190,MAX_W=420,MIN_H=150,MAX_H=320,CAPTION_OFFSET=30,GROUP_PAD=14;
// Smooth mouse-wheel and trackpad movement with a decaying inertial tail.
board.addEventListener('wheel',e=>{
 if(e.ctrlKey)return;
 const unit=e.deltaMode===1?16:e.deltaMode===2?board.clientHeight:1;
 const dx=e.deltaX*unit*.58,dy=e.deltaY*unit*.58;
 e.preventDefault();
 wheelVX=Math.max(-56,Math.min(56,wheelVX+dx*.14));
 wheelVY=Math.max(-56,Math.min(56,wheelVY+dy*.14));
 if(!wheelFrame){let last=performance.now();const tick=now=>{
  const dt=Math.min(32,now-last);last=now;
  board.scrollLeft+=wheelVX*dt/16;board.scrollTop+=wheelVY*dt/16;
  const decay=Math.pow(.86,dt/16);wheelVX*=decay;wheelVY*=decay;
  if(Math.hypot(wheelVX,wheelVY)>.18)wheelFrame=requestAnimationFrame(tick);
  else{wheelFrame=0;wheelVX=wheelVY=0}
 };wheelFrame=requestAnimationFrame(tick)}
},{passive:false});
const byId=id=>tabs.find(t=>t.id===id);
const normGroup=name=>{const value=String(name??'').trim();return value&&value.toLocaleLowerCase()!=='без группы'?value:'Без группы'};
const isRealGroup=name=>normGroup(name)!=='Без группы';
function post(message){if(window.chrome?.webview)chrome.webview.postMessage(message)}
function safeText(value){return String(value??'')}
function notify(message){const el=document.getElementById('toast');el.textContent=message;el.style.opacity='1';clearTimeout(notify.timer);notify.timer=setTimeout(()=>el.style.opacity='0',1700)}
function updateToolbar(){const visible=tabs.filter(matches).length;document.getElementById('count').textContent=visible+' / '+tabs.length+' вкладок';document.getElementById('empty').style.display=tabs.length?'none':'block'}
function matches(t){const q=document.getElementById('filter').value.trim().toLocaleLowerCase();return !q||[t.title,t.url,t.group].some(v=>safeText(v).toLocaleLowerCase().includes(q))}
function clampCard(t){
 t.x=Math.max(0,Math.round(Number(t.x)||0));t.y=Math.max(0,Math.round(Number(t.y)||0));
 t.width=Math.round(Math.max(MIN_W,Math.min(MAX_W,Number(t.width)||250)));
 t.height=Math.round(Math.max(MIN_H,Math.min(MAX_H,Number(t.height)||220)));
 t.group=normGroup(t.group);
 return t;
}
function ensureCanvasBounds(){
 const maxRight=tabs.reduce((m,t)=>Math.max(m,t.x+t.width),0);
 const maxBottom=tabs.reduce((m,t)=>Math.max(m,t.y+t.height),0);
 const width=Math.max(board.clientWidth,maxRight+720,board.scrollLeft+board.clientWidth+900);
 const height=Math.max(board.clientHeight,maxBottom+560,board.scrollTop+board.clientHeight+720);
 canvas.style.width=Math.ceil(width)+'px';canvas.style.height=Math.ceil(height)+'px';
}
board.addEventListener('scroll',ensureCanvasBounds,{passive:true});
window.addEventListener('resize',ensureCanvasBounds);
function saveLayout(){ensureCanvasBounds();post('workspace:layout:'+JSON.stringify(tabs.map(({id,x,y,width,height,group})=>({id,x:Math.round(x),y:Math.round(y),width:Math.round(width),height:Math.round(height),group:normGroup(group)}))))}
function groupMembers(name,exclude){const key=normGroup(name).toLocaleLowerCase();return tabs.filter(t=>normGroup(t.group).toLocaleLowerCase()===key&&!exclude?.has(t.id))}
function boundsOf(items){
 if(!items.length)return null;
 const minX=Math.min(...items.map(t=>t.x)),minY=Math.min(...items.map(t=>t.y));
 const maxX=Math.max(...items.map(t=>t.x+t.width)),maxY=Math.max(...items.map(t=>t.y+t.height));
   const x=Math.max(0,minX-GROUP_PAD),y=Math.max(0,minY-CAPTION_OFFSET);
  return{x,y,right:maxX+GROUP_PAD,bottom:maxY+GROUP_PAD,width:Math.max(0,maxX+GROUP_PAD-x),height:Math.max(0,maxY+GROUP_PAD-y),minY};
}
function positionGroupFrame(frame,items){
 const b=boundsOf(items),caption=frame.querySelector('.group-caption');
 frame.style.left=b.x+'px';frame.style.top=b.y+'px';frame.style.width=b.width+'px';
 // The caption has its own row above the cards. Near the top edge it moves below them instead of overlapping.
 const topSpace=b.minY-b.y;
 let captionTop=3,height=b.height;
 if(topSpace<27){captionTop=b.height+4;height=b.height+30}
 frame.style.height=height+'px';
 if(caption)caption.style.top=captionTop+'px';
}
function insideRect(point,rect,pad){return point.x>=rect.x-pad&&point.x<=rect.right+pad&&point.y>=rect.y-pad&&point.y<=rect.bottom+pad}
function makeCard(tab){
 const el=document.createElement('article');
 el.className='tab-card'+(selected.has(tab.id)?' selected':'')+(tab.active?' active-tab':'');
 el.dataset.id=tab.id;
 el.style.cssText='left:'+tab.x+'px;top:'+tab.y+'px;width:'+tab.width+'px;height:'+tab.height+'px';
 el.style.display=matches(tab)?'block':'none';
 if(tab.preview){const img=document.createElement('img');img.className='preview';img.alt='';img.src=tab.preview;el.append(img)}
 else{
  const ph=document.createElement('div');ph.className='preview-fallback';
  if(tab.icon){const icon=document.createElement('img');icon.alt='';icon.src=tab.icon;ph.append(icon)}
  else{
   const glyph=document.createElementNS('http://www.w3.org/2000/svg','svg');glyph.setAttribute('viewBox','0 0 24 24');glyph.setAttribute('fill','none');glyph.setAttribute('stroke','currentColor');glyph.setAttribute('stroke-width','1.5');
   const circle=document.createElementNS('http://www.w3.org/2000/svg','circle');circle.setAttribute('cx','12');circle.setAttribute('cy','12');circle.setAttribute('r','8.5');
   const line=document.createElementNS('http://www.w3.org/2000/svg','path');line.setAttribute('d','M3.5 12h17M12 3.5c2.6 2.4 3.9 5.2 3.9 8.5s-1.3 6.1-3.9 8.5c-2.6-2.4-3.9-5.2-3.9-8.5s1.3-6.1 3.9-8.5Z');
   glyph.append(circle,line);ph.append(glyph)
  }
  el.append(ph)
 }
 const meta=document.createElement('div');meta.className='card-meta';
 const title=document.createElement('div');title.className='tab-title';title.textContent=safeText(tab.title);
 const url=document.createElement('div');url.className='tab-url';url.textContent=safeText(tab.url||'Внутренняя страница');
 const group=document.createElement('div');group.className='tab-group';group.textContent='Группа: '+safeText(tab.group||'Без группы');
 meta.append(title,url,group);
 const close=document.createElement('button');close.className='close';close.type='button';close.textContent='×';close.title='Закрыть вкладку';close.setAttribute('aria-label','Закрыть вкладку');
 close.addEventListener('pointerdown',e=>e.stopPropagation());
 close.addEventListener('click',e=>{e.stopPropagation();post('workspace:close:'+tab.id)});
 const resize=document.createElement('div');resize.className='resize';resize.title='Изменить размер карточки';resize.setAttribute('aria-hidden','true');
 resize.addEventListener('pointerdown',e=>startResize(e,tab));
 el.append(meta,close,resize);
 el.addEventListener('pointerdown',e=>startCard(e,tab,el));
 el.addEventListener('dblclick',e=>{if(!e.target.closest('.close,.resize'))post('workspace:activate:'+tab.id)});
 return el;
}
function render(){
 canvas.querySelectorAll('.tab-card').forEach(el=>el.remove());
 tabs.forEach(tab=>canvas.append(makeCard(tab)));
 renderGroupLabels();updateToolbar();ensureCanvasBounds();
}
function renderGroupLabels(){
 const layer=document.getElementById('group-labels');layer.replaceChildren();
 const groups=new Map();
 tabs.filter(matches).forEach(t=>{const name=normGroup(t.group);if(!isRealGroup(name))return;if(!groups.has(name))groups.set(name,[]);groups.get(name).push(t)});
 for(const [name,items] of groups){
  if(items.length<2)continue;
  const frame=document.createElement('div');
  frame.className='group-frame';frame.dataset.group=name;
  const caption=document.createElement('div');caption.className='group-caption';caption.textContent=name+' · '+items.length;caption.title='Двойной клик — переименовать, перетаскивание — переместить группу';
  caption.addEventListener('pointerdown',e=>startGroupDrag(e,name));
  caption.addEventListener('dblclick',e=>{e.preventDefault();e.stopPropagation();openNameDialog(items.map(t=>t.id),'rename',name)});
  caption.addEventListener('contextmenu',e=>{
   e.preventDefault();e.stopPropagation();
   items.forEach(t=>selected.add(t.id));renderSelection();
   menuTarget=items[0]?.id||null;openMenu(e.clientX,e.clientY);
  });
  frame.append(caption);layer.append(frame);positionGroupFrame(frame,items);
 }
}
function syncGroupFrames(){
 const layer=document.getElementById('group-labels');
 layer.querySelectorAll('.group-frame').forEach(frame=>{
  const name=frame.dataset.group||'';
  const items=tabs.filter(t=>normGroup(t.group).toLocaleLowerCase()===name.toLocaleLowerCase()&&matches(t));
  if(items.length<2){frame.remove();return}
  positionGroupFrame(frame,items);
 });
}
function point(e){const r=canvas.getBoundingClientRect();return{x:e.clientX-r.left,y:e.clientY-r.top}}
function startGroupDrag(e,name){
 if(e.pointerType==='mouse'&&e.button!==0)return;
 e.preventDefault();e.stopPropagation();closeMenu();
 const members=groupMembers(name);
 if(members.length<2)return;
 groupDrag={pointerId:e.pointerId,x:e.clientX,y:e.clientY,items:members.map(t=>({id:t.id,x:t.x,y:t.y})),samples:[{x:e.clientX,y:e.clientY,time:performance.now()}]};
 try{canvas.setPointerCapture(e.pointerId)}catch{}
}
function startResize(e,tab){
 if(e.pointerType==='mouse'&&e.button!==0)return;
 e.preventDefault();e.stopPropagation();closeMenu();
 resizeDrag={pointerId:e.pointerId,id:tab.id,startX:e.clientX,startY:e.clientY,width:tab.width,height:tab.height};
 try{e.currentTarget.setPointerCapture(e.pointerId)}catch{}
}
function startCard(e,tab,el){
 if(e.pointerType==='touch'||e.button!==0||e.target.closest('button,.resize'))return;
 e.preventDefault();closeMenu();
 if(e.ctrlKey||e.metaKey){if(selected.has(tab.id))selected.delete(tab.id);else selected.add(tab.id)}
 else if(!selected.has(tab.id)){selected.clear();selected.add(tab.id)}
 if(!selected.has(tab.id)){
  canvas.querySelectorAll('.tab-card').forEach(card=>card.classList.toggle('selected',selected.has(card.dataset.id)));
  return;
 }
 const movingIds=[...selected].filter(id=>byId(id));
 const p=point(e);
 drag={pointerId:e.pointerId,startX:p.x,startY:p.y,moved:false,samples:[{x:e.clientX,y:e.clientY,time:performance.now()}],items:movingIds.map(id=>{const t=byId(id);return{id,x:t.x,y:t.y}})};
 el.classList.add('dragging');
 try{el.setPointerCapture(e.pointerId)}catch{}
}
function moveDrag(e){
 if(drag){
  if(e.pointerId!==drag.pointerId)return;
  const p=point(e),dx=p.x-drag.startX,dy=p.y-drag.startY;
  if(Math.abs(dx)+Math.abs(dy)>2)drag.moved=true;
  drag.samples.push({x:e.clientX,y:e.clientY,time:performance.now()});if(drag.samples.length>5)drag.samples.shift();
  drag.items.forEach(item=>{const t=byId(item.id);if(!t)return;t.x=Math.max(0,item.x+dx);t.y=Math.max(0,item.y+dy);const el=canvas.querySelector('[data-id="'+item.id+'"]');if(el){el.style.left=t.x+'px';el.style.top=t.y+'px'}});
  syncGroupFrames();return;
 }
 if(groupDrag){
  if(e.pointerId!==groupDrag.pointerId)return;
  const dx=e.clientX-groupDrag.x,dy=e.clientY-groupDrag.y;
  groupDrag.items.forEach(item=>{const t=byId(item.id);if(!t)return;t.x=Math.max(0,item.x+dx);t.y=Math.max(0,item.y+dy);const card=canvas.querySelector('[data-id="'+item.id+'"]');if(card){card.style.left=t.x+'px';card.style.top=t.y+'px'}});
  groupDrag.samples.push({x:e.clientX,y:e.clientY,time:performance.now()});if(groupDrag.samples.length>5)groupDrag.samples.shift();
  syncGroupFrames();ensureCanvasBounds();return;
 }
 if(resizeDrag){
  if(e.pointerId!==resizeDrag.pointerId)return;
  const t=byId(resizeDrag.id);if(!t)return;
  t.width=Math.round(Math.max(MIN_W,Math.min(MAX_W,resizeDrag.width+(e.clientX-resizeDrag.startX))));
  t.height=Math.round(Math.max(MIN_H,Math.min(MAX_H,resizeDrag.height+(e.clientY-resizeDrag.startY))));
  const el=canvas.querySelector('[data-id="'+t.id+'"]');if(el){el.style.width=t.width+'px';el.style.height=t.height+'px'}
  syncGroupFrames();
 }
}
function applyDropGroups(movedIds){
 const moving=new Set(movedIds);
 const remaining=new Map();
 tabs.forEach(t=>{const name=normGroup(t.group);if(!isRealGroup(name)||moving.has(t.id))return;if(!remaining.has(name))remaining.set(name,[]);remaining.get(name).push(t)});
 const frames=new Map();
 for(const [name,items] of remaining){const b=boundsOf(items);if(b)frames.set(name.toLocaleLowerCase(),{name,b})}
 let changed=false;
 for(const id of movedIds){
  const t=byId(id);if(!t)continue;
  const center={x:t.x+t.width/2,y:t.y+t.height/2};
  let target=null;
  for(const {name,b} of frames.values()){if(insideRect(center,b,8)){target=name;break}}
  const current=normGroup(t.group);
  if(target){
   if(normGroup(t.group)!==normGroup(target)){t.group=normGroup(target);changed=true}
   continue;
  }
  if(!isRealGroup(current))continue;
  const own=frames.get(current.toLocaleLowerCase());
  // When the whole group moves together there is nothing left to leave; keep membership.
  if(!own)continue;
  if(!insideRect(center,own.b,10)){t.group='Без группы';changed=true}
 }
 return changed;
}
function startCardInertia(state){
 const samples=state.samples||[];if(samples.length<2){saveLayout();return}
 const a=samples[Math.max(0,samples.length-2)],b=samples[samples.length-1],dt=Math.max(1,b.time-a.time);
 let vx=(b.x-a.x)/dt,vy=(b.y-a.y)/dt;
 if(Math.hypot(vx,vy)<.12){saveLayout();return}
 cancelAnimationFrame(inertiaFrame);let last=performance.now();
 const tick=now=>{
  const delta=Math.min(32,now-last);last=now;
  state.items.forEach(item=>{const t=byId(item.id);if(!t)return;t.x=Math.max(0,t.x+vx*delta);t.y=Math.max(0,t.y+vy*delta);const card=canvas.querySelector('[data-id="'+item.id+'"]');if(card){card.style.left=t.x+'px';card.style.top=t.y+'px'}});
  syncGroupFrames();ensureCanvasBounds();vx*=Math.pow(.90,delta/16);vy*=Math.pow(.90,delta/16);
  if(Math.hypot(vx,vy)>.025)inertiaFrame=requestAnimationFrame(tick);
  else{inertiaFrame=0;saveLayout()}
 };inertiaFrame=requestAnimationFrame(tick);
}
function finishPointer(e){
 if(drag){
  if(e.pointerId!==drag.pointerId)return;
  const state=drag,moved=drag.moved,ids=drag.items.map(i=>i.id);
  canvas.querySelectorAll('.tab-card.dragging').forEach(el=>el.classList.remove('dragging'));
  drag=null;
  const changed=moved&&applyDropGroups(ids);
  if(changed)render();else renderGroupLabels();
  if(moved)startCardInertia(state);else saveLayout();
  if(pendingTabs){applyTabs(pendingTabs);pendingTabs=null}
  return;
 }
 if(groupDrag){
  if(e.pointerId!==groupDrag.pointerId)return;
  const state=groupDrag;groupDrag=null;renderGroupLabels();startCardInertia(state);return;
 }
 if(resizeDrag){
  if(e.pointerId!==resizeDrag.pointerId)return;
  resizeDrag=null;renderGroupLabels();saveLayout();return;
 }
 if(drawing)endLasso();
}
document.addEventListener('pointermove',moveDrag,true);
document.addEventListener('pointerup',finishPointer,true);
document.addEventListener('pointercancel',finishPointer,true);

function insidePolygon(p,poly){let inside=false;for(let i=0,j=poly.length-1;i<poly.length;j=i++){const a=poly[i],b=poly[j];if(((a.y>p.y)!==(b.y>p.y))&&(p.x<(b.x-a.x)*(p.y-a.y)/(b.y-a.y)+a.x))inside=!inside}return inside}
function updateLasso(){lassoPath.setAttribute('d',drawing?.points.length?('M '+drawing.points.map(p=>p.x+','+p.y).join(' L ')+(drawing.closed?' Z':'')): '')}
function startLasso(e){
 if(e.pointerType==='touch'||e.button!==0||e.target.closest('.tab-card,.group-caption'))return;
 e.preventDefault();closeMenu();
 const p=point(e);drawing={pointerId:e.pointerId,points:[p],closed:false,additive:e.ctrlKey};
 if(!drawing.additive)selected.clear();
 try{canvas.setPointerCapture(e.pointerId)}catch{}
 updateLasso();renderSelection();
}
function renderSelection(){canvas.querySelectorAll('.tab-card').forEach(el=>el.classList.toggle('selected',selected.has(el.dataset.id)));updateToolbar()}
function endLasso(){
 if(!drawing||drawing.closed)return;
 drawing.closed=true;updateLasso();
 const poly=drawing.points;
 if(poly.length>=3){tabs.forEach(t=>{if(insidePolygon({x:t.x+t.width/2,y:t.y+t.height/2},poly))selected.add(t.id)});renderSelection()}
 drawing=null;setTimeout(()=>{lassoPath.setAttribute('d','')},140);updateToolbar();
}
canvas.addEventListener('pointerdown',startLasso);
canvas.addEventListener('pointermove',e=>{
 if(!drawing||e.pointerId!==drawing.pointerId)return;
 const p=point(e),last=drawing.points[drawing.points.length-1];
 if(Math.hypot(p.x-last.x,p.y-last.y)<5)return;
 drawing.points.push(p);updateLasso();
 const poly=drawing.points;
 tabs.forEach(t=>{const center={x:t.x+t.width/2,y:t.y+t.height/2};if(insidePolygon(center,poly))selected.add(t.id);else if(!drawing.additive)selected.delete(t.id)});
 renderSelection();
});

function openMenu(x,y){menu.style.display='block';const w=menu.offsetWidth,h=menu.offsetHeight;menu.style.left=Math.min(x,innerWidth-w-10)+'px';menu.style.top=Math.min(y,innerHeight-h-10)+'px'}
function closeMenu(){menu.style.display='none'}
canvas.addEventListener('contextmenu',e=>{e.preventDefault();const card=e.target.closest('.tab-card');if(card&&!selected.has(card.dataset.id)){selected.clear();selected.add(card.dataset.id);renderSelection()}menuTarget=card?.dataset.id||null;openMenu(e.clientX,e.clientY)});
document.getElementById('actions').addEventListener('click',e=>{const r=e.currentTarget.getBoundingClientRect();menuTarget=null;openMenu(r.left,r.bottom+6)});
document.addEventListener('pointerdown',e=>{if(!menu.contains(e.target)&&e.target.id!=='actions')closeMenu()});
document.addEventListener('keydown',e=>{if(e.key==='Escape'){closeMenu();closeNameDialog()}});
function openNameDialog(ids,mode='create',current=''){
 pendingGroupIds=ids.slice();pendingMode=mode;pendingRename=current||'';
 const heading=nameDialog.querySelector('h2');if(heading)heading.textContent=mode==='rename'?'Переименовать группу':'Название группы';
 nameInput.value=mode==='rename'?current:'';
 nameDialog.hidden=false;
 requestAnimationFrame(()=>{nameInput.focus();nameInput.select()});
}
function closeNameDialog(){nameDialog.hidden=true;pendingGroupIds=[];pendingMode='create';pendingRename=''}
function applyGroup(name){
 const group=normGroup(name).slice(0,60);
 const targets=pendingGroupIds.map(byId).filter(Boolean);
 if(!targets.length)return;
 if(pendingMode==='rename'){
  targets.forEach(t=>{t.group=group});
  render();saveLayout();notify(group==='Без группы'?'Группа распущена':'Группа переименована в «'+group+'»');return;
 }
 const startX=Math.max(24,Math.min(...targets.map(t=>t.x)));
 const startY=Math.max(44,Math.min(...targets.map(t=>t.y)));
 targets.forEach((t,i)=>{t.group=group;t.x=Math.round(startX+(i%3)*276);t.y=Math.round(startY+Math.floor(i/3)*244)});
 render();saveLayout();notify('Группа «'+group+'» создана');
}
nameForm.addEventListener('submit',e=>{e.preventDefault();const name=nameInput.value.trim();if(!name){nameInput.focus();return}applyGroup(name);closeNameDialog()});
document.getElementById('name-cancel').addEventListener('click',closeNameDialog);
menu.addEventListener('click',e=>{
 const action=e.target.closest('button')?.dataset.action;if(!action)return;
 closeMenu();const ids=[...selected].filter(id=>byId(id));
 // The group action looks at the right-clicked card first, then at one common selected group.
 const targetTab=menuTarget?byId(menuTarget):null;
 let groupName=targetTab&&isRealGroup(targetTab.group)?normGroup(targetTab.group):null;
 if(!groupName){
  const names=new Set(ids.map(id=>byId(id)).filter(t=>t&&isRealGroup(t.group)).map(t=>normGroup(t.group)));
  if(names.size===1)groupName=[...names][0];
 }
 if(action==='group'){
  if(!ids.length){notify('Сначала выдели вкладки');return}
  openNameDialog(ids,'create');
 } else if(action==='ungroup'){
  ids.forEach(id=>{const t=byId(id);if(t)t.group='Без группы'});render();saveLayout();
 } else if(action==='rename-group'){
  if(!groupName){notify('Выбери вкладку в группе');return}
  openNameDialog(groupMembers(groupName).map(t=>t.id),'rename',groupName);
 } else if(action==='ungroup-group'){
  if(!groupName){notify('Выбери вкладку в группе');return}
  groupMembers(groupName).forEach(t=>{t.group='Без группы'});render();saveLayout();notify('Группа распущена');
 } else if(action==='close-group'){
  if(!groupName){notify('Выбери вкладку в группе');return}
  const members=groupMembers(groupName).map(t=>t.id);if(members.length)post('workspace:close-selected:'+JSON.stringify(members));
 } else if(action==='select-all'){
  tabs.forEach(t=>selected.add(t.id));renderSelection();
 } else if(action==='clear'){
  selected.clear();renderSelection();
 } else if(action==='close-selected'){
  if(ids.length)post('workspace:close-selected:'+JSON.stringify(ids));
 } else if(action==='close-all')post('workspace:close-all');
});
document.getElementById('filter').addEventListener('input',()=>{
 canvas.querySelectorAll('.tab-card').forEach(el=>{const t=byId(el.dataset.id);el.style.display=matches(t)?'block':'none'});
 renderGroupLabels();updateToolbar();
});
document.getElementById('filter').addEventListener('keydown',e=>{if(e.key==='Escape'){e.currentTarget.value='';e.currentTarget.dispatchEvent(new Event('input'))}});

function applyTabs(next){
 const old=new Map(tabs.map(t=>[t.id,t]));
 tabs=next.map(t=>{const previous=old.get(t.id);return clampCard({...previous,...t,preview:t.preview||previous?.preview||null,icon:t.icon||previous?.icon||null})});
 const keep=new Set(tabs.map(t=>t.id));
 for(const id of [...selected])if(!keep.has(id))selected.delete(id);
 render();
}
window.updateTabs=next=>{if(drag||groupDrag||resizeDrag||drawing){pendingTabs=next;return}applyTabs(next)};
window.setTheme=t=>{document.body.dataset.theme=t;document.documentElement.style.colorScheme=t};
window.setPreview=(id,data)=>{const t=byId(id);if(!t||!data)return;t.preview=data;const el=canvas.querySelector('[data-id="'+id+'"]');if(!el)return;const old=el.querySelector('.preview,.preview-fallback');if(!old)return;const img=document.createElement('img');img.className='preview';img.alt='';img.src=data;old.replaceWith(img)};
window.psSaveLayout=saveLayout;
window.psCanNavigate=()=>!drag&&!groupDrag&&!resizeDrag&&!drawing&&menu.style.display!=='block'&&nameDialog.hidden;
window.psBeforeLeave=message=>{if(message==='workspace:home')saveLayout()};
document.getElementById('minimal').addEventListener('click',e=>{document.body.classList.toggle('minimal');e.currentTarget.classList.toggle('active',document.body.classList.contains('minimal'))});
tabs=tabs.map(clampCard);
render();
</script></body></html>
""";
}
