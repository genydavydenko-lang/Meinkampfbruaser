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
<title>Первичный бульон</title>
<style>
*{box-sizing:border-box}html,body{margin:0;width:100%;height:100%;overflow:hidden;font-family:"Segoe UI",Arial,sans-serif}
body{--fg:#f4f3fb;--muted:#a3a6b8;--glass:rgba(38,42,57,.66);--stroke:rgba(255,255,255,.14);--accent:#b4a0ff;--shadow:rgba(0,0,0,.3);background:radial-gradient(ellipse at 50% 35%,#28273c,#191d2a 55%,#11141d);color:var(--fg)}
body[data-theme="light"]{--fg:#252b3a;--muted:#747e91;--glass:rgba(255,255,255,.76);--stroke:rgba(80,90,120,.16);--accent:#6974c7;--shadow:rgba(56,67,100,.14);background:radial-gradient(ellipse at 50% 35%,#fff,#edf1f8)}
header{height:70px;display:flex;align-items:center;gap:12px;padding:0 24px;border-bottom:1px solid var(--stroke);background:var(--glass);backdrop-filter:blur(24px)}
h1{font-size:19px;margin:0;font-weight:650;letter-spacing:-.03em}.sub{color:var(--muted);font-size:12px;margin-top:3px}
button{font:inherit;color:var(--fg);border:1px solid var(--stroke);background:var(--glass);border-radius:11px;padding:9px 13px;cursor:pointer;transition:.18s}
button:hover{border-color:var(--accent);background:color-mix(in srgb,var(--accent) 12%,var(--glass))}
button:disabled{opacity:.35;cursor:default}.spacer{flex:1}
#board{position:absolute;inset:71px 0 0;overflow:auto;overscroll-behavior:contain}
#canvas{position:relative;width:2200px;height:1400px;min-width:100%;min-height:100%;background-image:radial-gradient(var(--stroke) .8px,transparent .8px);background-size:26px 26px;user-select:none}
.tab-card{position:absolute;width:194px;height:142px;border:1px solid var(--stroke);border-radius:18px;background:var(--glass);backdrop-filter:blur(22px);box-shadow:0 12px 32px var(--shadow);padding:15px;display:flex;flex-direction:column;gap:8px;cursor:grab;user-select:none;touch-action:none;transition:border-color .12s,box-shadow .12s}
.tab-card:hover{border-color:color-mix(in srgb,var(--accent) 65%,var(--stroke))}
.tab-card.selected{border:2px solid var(--accent);padding:14px;box-shadow:0 0 0 3px color-mix(in srgb,var(--accent) 17%,transparent),0 14px 34px var(--shadow)}
.tab-card.active-tab:after{content:"АКТИВНАЯ";position:absolute;right:12px;bottom:10px;font-size:9px;letter-spacing:.08em;color:var(--accent);font-weight:700}
.tab-card.dragging{z-index:20;cursor:grabbing;box-shadow:0 20px 46px var(--shadow)}
.tab-top{display:flex;align-items:center;gap:9px;min-width:0}.favicon{width:30px;height:30px;flex:0 0 30px;border-radius:10px;background:color-mix(in srgb,var(--accent) 18%,transparent);display:grid;place-items:center;color:var(--accent);font-size:14px;font-weight:700}
.tab-title{font-size:13px;font-weight:650;white-space:nowrap;overflow:hidden;text-overflow:ellipsis}
.tab-url{font-size:11px;color:var(--muted);white-space:nowrap;overflow:hidden;text-overflow:ellipsis}
.tab-group{font-size:10px;color:var(--muted);margin-top:auto;letter-spacing:.04em}
.close{position:absolute;right:8px;top:7px;width:25px;height:25px;padding:0;border-radius:8px;opacity:0;pointer-events:none;display:grid;place-items:center}
.tab-card:hover .close,.tab-card.selected .close{opacity:1;pointer-events:auto}
#selection{position:absolute;display:none;border:1px solid var(--accent);background:color-mix(in srgb,var(--accent) 17%,transparent);pointer-events:none;z-index:100}
#empty{position:absolute;left:50%;top:44%;transform:translate(-50%,-50%);text-align:center;color:var(--muted);font-size:14px;pointer-events:none}
#toast{position:fixed;bottom:20px;left:50%;transform:translateX(-50%);padding:9px 14px;border:1px solid var(--stroke);border-radius:11px;background:var(--glass);color:var(--muted);opacity:0;transition:.2s;pointer-events:none}
</style></head>
<body data-theme="__THEME__">
<header>
 <button id="home">← Главная</button>
 <div><h1>Первичный бульон</h1><div class="sub">Зажми левую кнопку на пустом поле и протяни рамку, чтобы выделить вкладки</div></div>
 <div class="spacer"></div>
 <span id="counter" class="sub">0 вкладок</span>
 <button id="close-selected" disabled>Закрыть выбранные</button>
</header>
<div id="board"><div id="canvas"><div id="empty">Открытые вкладки появятся здесь</div><div id="selection"></div></div></div>
<div id="toast"></div>
<script>
const tabs=__TABS__;
const canvas=document.getElementById('canvas'),board=document.getElementById('board'),selection=document.getElementById('selection');
const selected=new Set();let drag=null,marquee=null,touchSwipe=null;
const byId=id=>tabs.find(t=>t.id===id);
function post(message){if(window.chrome?.webview)chrome.webview.postMessage(message)}
function safeText(value){return String(value??'')}
function updateToolbar(){document.getElementById('counter').textContent=tabs.length+' вкладок';document.getElementById('close-selected').disabled=selected.size===0;document.getElementById('close-selected').textContent=selected.size?'Закрыть выбранные ('+selected.size+')':'Закрыть выбранные';document.getElementById('empty').style.display=tabs.length?'none':'block'}
function saveLayout(){post('workspace:layout:'+JSON.stringify(tabs.map(({id,x,y,width,height,group})=>({id,x,y,width,height,group}))))}
function render(){
 canvas.querySelectorAll('.tab-card').forEach(el=>el.remove());
 tabs.forEach(tab=>{
  const el=document.createElement('article');el.className='tab-card'+(selected.has(tab.id)?' selected':'')+(tab.active?' active-tab':'');
  el.dataset.id=tab.id;el.style.cssText='left:'+tab.x+'px;top:'+tab.y+'px;width:'+tab.width+'px;height:'+tab.height+'px';
  const top=document.createElement('div');top.className='tab-top';
  const favicon=document.createElement('div');favicon.className='favicon';favicon.textContent=(tab.title||'В').trim().slice(0,1).toUpperCase();
  const title=document.createElement('div');title.className='tab-title';title.textContent=safeText(tab.title);
  top.append(favicon,title);
  const url=document.createElement('div');url.className='tab-url';url.textContent=safeText(tab.url||'Внутренняя страница');
  const group=document.createElement('div');group.className='tab-group';group.textContent=safeText(tab.group||'Вкладки');
  const close=document.createElement('button');close.className='close';close.type='button';close.textContent='×';close.title='Закрыть вкладку';close.setAttribute('aria-label','Закрыть вкладку');
  close.addEventListener('pointerdown',e=>e.stopPropagation());
  close.addEventListener('click',e=>{e.stopPropagation();post('workspace:close:'+tab.id)});
  el.append(top,url,group,close);
  el.addEventListener('pointerdown',e=>startCard(e,tab,el));
  el.addEventListener('dblclick',e=>{if(e.target.closest('.close'))return;post('workspace:activate:'+tab.id)});
  canvas.append(el);
 });
 updateToolbar();
}
function point(e){const r=canvas.getBoundingClientRect();return{x:e.clientX-r.left,y:e.clientY-r.top}}
function startCard(e,tab,el){
 if(e.button!==0||e.target.closest('button'))return;
 e.preventDefault();
 if(!selected.has(tab.id)){selected.clear();selected.add(tab.id);canvas.querySelectorAll('.tab-card').forEach(card=>card.classList.toggle('selected',selected.has(card.dataset.id)));updateToolbar()}
 const p=point(e);drag={id:tab.id,startX:p.x,startY:p.y,items:[...selected].map(id=>{const t=byId(id);return{id,x:t.x,y:t.y}}),moved:false};
 el.setPointerCapture(e.pointerId);el.classList.add('dragging');
 el.onpointermove=moveCard;el.onpointerup=endCard;el.onpointercancel=endCard;
}
function moveCard(e){
 if(!drag)return;const p=point(e),dx=p.x-drag.startX,dy=p.y-drag.startY;
 if(Math.abs(dx)+Math.abs(dy)>2)drag.moved=true;
 drag.items.forEach(item=>{const t=byId(item.id);if(!t)return;t.x=Math.max(0,item.x+dx);t.y=Math.max(0,item.y+dy);const el=canvas.querySelector('[data-id="'+item.id+'"]');if(el){el.style.left=t.x+'px';el.style.top=t.y+'px'}});
}
function endCard(e){if(!drag)return;const el=e.currentTarget;el.classList.remove('dragging');el.onpointermove=null;el.onpointerup=null;el.onpointercancel=null;const moved=drag.moved;drag=null;if(moved)saveLayout()}
canvas.addEventListener('pointerdown',e=>{
 if(e.pointerType==='touch'&&!e.target.closest('.tab-card')){touchSwipe={x:e.clientX,y:e.clientY};return}
 if(e.button!==0||e.target.closest('.tab-card'))return;
 const p=point(e);marquee={x:p.x,y:p.y};
 if(!e.ctrlKey){
  selected.clear();
  canvas.querySelectorAll('.tab-card').forEach(el=>el.classList.remove('selected'));
  updateToolbar();
 }
 selection.style.display='block';selection.style.left=p.x+'px';selection.style.top=p.y+'px';selection.style.width='0';selection.style.height='0';
 canvas.setPointerCapture(e.pointerId);
});
canvas.addEventListener('pointermove',e=>{
 if(!marquee)return;const p=point(e),x=Math.min(p.x,marquee.x),y=Math.min(p.y,marquee.y),w=Math.abs(p.x-marquee.x),h=Math.abs(p.y-marquee.y);
 selection.style.left=x+'px';selection.style.top=y+'px';selection.style.width=w+'px';selection.style.height=h+'px';
 const rect={left:x,top:y,right:x+w,bottom:y+h};
 tabs.forEach(t=>{const hit=t.x<rect.right&&t.x+t.width>rect.left&&t.y<rect.bottom&&t.y+t.height>rect.top;if(hit)selected.add(t.id);else if(!e.ctrlKey)selected.delete(t.id)});
 canvas.querySelectorAll('.tab-card').forEach(el=>el.classList.toggle('selected',selected.has(el.dataset.id)));updateToolbar();
});
function endMarquee(){if(!marquee)return;marquee=null;selection.style.display='none';updateToolbar()}
canvas.addEventListener('pointerup',e=>{
 if(touchSwipe){const dx=e.clientX-touchSwipe.x,dy=e.clientY-touchSwipe.y;touchSwipe=null;if(dx< -55&&Math.abs(dx)>Math.abs(dy)*1.3)post('workspace:home');return}
 endMarquee();
});
canvas.addEventListener('pointercancel',()=>{touchSwipe=null;endMarquee()});
document.getElementById('close-selected').addEventListener('click',()=>{if(!selected.size)return;post('workspace:close-selected:'+JSON.stringify([...selected]))});
document.getElementById('home').addEventListener('click',()=>post('workspace:home'));
render();
</script></body></html>
""";
}
