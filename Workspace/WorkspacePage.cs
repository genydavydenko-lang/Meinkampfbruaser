namespace Browser.Workspace;

internal static class WorkspacePage
{
    public static string Build(string theme, WorkspaceState state)
    {
        var json = System.Text.Json.JsonSerializer.Serialize(state.Cards)
            .Replace("<", "\\u003C").Replace(">", "\\u003E").Replace("&", "\\u0026");
        return Html.Replace("__THEME__", theme).Replace("__CARDS__", json);
    }

    private const string Html = """
<!doctype html>
<html lang="ru"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1">
<title>Первичный бульон</title>
<style>
*{box-sizing:border-box}html,body{margin:0;width:100%;height:100%;overflow:hidden;font-family:"Segoe UI",Arial,sans-serif}
body{--fg:#f4f3fb;--muted:#a3a6b8;--glass:rgba(38,42,57,.58);--stroke:rgba(255,255,255,.14);--accent:#b4a0ff;--shadow:rgba(0,0,0,.3);background:radial-gradient(ellipse at 50% 35%,#28273c,#191d2a 55%,#11141d);color:var(--fg)}
body[data-theme="light"]{--fg:#252b3a;--muted:#747e91;--glass:rgba(255,255,255,.7);--stroke:rgba(255,255,255,.8);--accent:#6974c7;--shadow:rgba(56,67,100,.14);background:radial-gradient(ellipse at 50% 35%,#fff,#edf1f8)}
header{height:76px;display:flex;align-items:center;gap:12px;padding:0 28px;border-bottom:1px solid var(--stroke);background:var(--glass);backdrop-filter:blur(24px)}
h1{font-size:20px;margin:0;font-weight:650;letter-spacing:-.03em}.sub{color:var(--muted);font-size:12px;margin-left:4px}
button{font:inherit;color:var(--fg);border:1px solid var(--stroke);background:var(--glass);border-radius:12px;padding:10px 14px;cursor:pointer;transition:.2s}
button:hover{border-color:var(--accent);transform:translateY(-1px)}.spacer{flex:1}
#board{position:absolute;inset:77px 0 0;overflow:auto;touch-action:pan-y}
#canvas{position:relative;min-width:100%;min-height:100%;width:1800px;height:1100px;background-image:radial-gradient(var(--stroke) .8px,transparent .8px);background-size:26px 26px}
.card{position:absolute;width:176px;height:132px;border:1px solid var(--stroke);border-radius:20px;background:var(--glass);backdrop-filter:blur(24px);box-shadow:0 16px 42px var(--shadow);padding:16px;cursor:grab;user-select:none;touch-action:none;display:flex;flex-direction:column;gap:9px}
.card.drag{z-index:20;cursor:grabbing;transform:scale(1.035);border-color:var(--accent)}
.card.pinned{border-color:var(--accent)}.icon{width:38px;height:38px;border-radius:13px;display:grid;place-items:center;background:rgba(160,145,255,.17);color:var(--accent);font-weight:700;font-size:17px}
.name{font-weight:650;font-size:14px;white-space:nowrap;overflow:hidden;text-overflow:ellipsis}.domain{font-size:11px;color:var(--muted);white-space:nowrap;overflow:hidden;text-overflow:ellipsis}
.actions{position:absolute;right:9px;top:8px;display:flex;gap:4px;opacity:0;transition:.18s}.card:hover .actions{opacity:1}.actions button{padding:3px 7px;border-radius:8px;font-size:12px}
.resize{position:absolute;width:17px;height:17px;right:4px;bottom:4px;border-right:2px solid var(--muted);border-bottom:2px solid var(--muted);cursor:nwse-resize}
.group-label{position:absolute;color:var(--muted);font-size:12px;font-weight:650;letter-spacing:.08em;text-transform:uppercase;pointer-events:none}
#toast{position:fixed;bottom:22px;left:50%;transform:translateX(-50%);padding:10px 16px;border:1px solid var(--stroke);border-radius:12px;background:var(--glass);color:var(--muted);opacity:0;transition:.2s;pointer-events:none}
@media(max-width:600px){header{padding:0 12px}.sub{display:none}#canvas{width:1200px}}
</style></head>
<body data-theme="__THEME__">
<header><button id="home" title="Вернуться на главную">← Главная</button><div><h1>Первичный бульон</h1><div class="sub">Твоё пространство ссылок и проектов</div></div><div class="spacer"></div><button id="group">＋ Группа</button><button id="add">＋ Карточка</button></header>
<div id="board"><div id="canvas"></div></div><div id="toast"></div>
<script>
const cards=__CARDS__;const canvas=document.getElementById('canvas'),board=document.getElementById('board');let active=null,changed=false;
function safeUrl(s){try{const u=new URL(s);return ['http:','https:'].includes(u.protocol)?u.href:null}catch{return null}}
function save(){if(window.chrome?.webview)chrome.webview.postMessage('workspace:save:'+JSON.stringify(cards))}
function toast(s){const t=document.getElementById('toast');t.textContent=s;t.style.opacity=1;clearTimeout(toast.timer);toast.timer=setTimeout(()=>t.style.opacity=0,1500)}
function render(){canvas.querySelectorAll('.card,.group-label').forEach(x=>x.remove());const groups=new Map();cards.forEach(c=>{const g=c.group||'Без группы';if(!groups.has(g))groups.set(g,[]);groups.get(g).push(c)});
for(const [name,items] of groups){const minX=Math.min(...items.map(c=>c.x)),minY=Math.min(...items.map(c=>c.y));const label=document.createElement('div');label.className='group-label';label.textContent=name;label.style.left=minX+'px';label.style.top=Math.max(8,minY-26)+'px';canvas.append(label)}
cards.forEach(c=>{const el=document.createElement('article');el.className='card'+(c.pinned?' pinned':'');el.style.cssText='left:'+c.x+'px;top:'+c.y+'px;width:'+c.width+'px;height:'+c.height+'px';el.dataset.id=c.id;
const icon=document.createElement('div');icon.className='icon';icon.textContent=(c.title||'?').trim().charAt(0).toUpperCase();
const name=document.createElement('div');name.className='name';name.textContent=c.title;
const domain=document.createElement('div');domain.className='domain';domain.textContent=new URL(c.url).hostname;
const actions=document.createElement('div');actions.className='actions';
const pin=document.createElement('button');pin.textContent=c.pinned?'◆':'◇';pin.title='Закрепить';pin.onclick=e=>{e.stopPropagation();c.pinned=!c.pinned;save();render()};
const edit=document.createElement('button');edit.textContent='✎';edit.title='Изменить';edit.onclick=e=>{e.stopPropagation();const title=prompt('Название карточки',c.title);if(title===null)return;const url=prompt('Адрес сайта',c.url);if(url===null)return;const valid=safeUrl(url);if(!valid){toast('Разрешены только HTTP и HTTPS');return}c.title=title.trim().slice(0,100)||new URL(valid).hostname;c.url=valid;save();render()};
const del=document.createElement('button');del.textContent='×';del.title='Удалить';del.onclick=e=>{e.stopPropagation();const i=cards.findIndex(x=>x.id===c.id);if(i>=0)cards.splice(i,1);save();render()};
actions.append(pin,edit,del);const resize=document.createElement('div');resize.className='resize';el.append(icon,name,domain,actions,resize);
el.addEventListener('dblclick',()=>{if(window.chrome?.webview)chrome.webview.postMessage('workspace:open:'+c.url)});
el.addEventListener('pointerdown',e=>start(e,c,el,e.target===resize));canvas.append(el)})}
function start(e,c,el,resizing){if(e.button!==0||c.pinned&& !resizing)return;e.preventDefault();const rect=el.getBoundingClientRect();active={c,el,resizing,x:e.clientX,y:e.clientY,left:c.x,top:c.y,w:c.width,h:c.height};el.classList.add('drag');el.setPointerCapture(e.pointerId);el.onpointermove=move;el.onpointerup=end;el.onpointercancel=end}
function move(e){if(!active)return;const dx=e.clientX-active.x,dy=e.clientY-active.y;if(active.resizing){active.c.width=Math.max(150,Math.min(360,active.w+dx));active.c.height=Math.max(112,Math.min(280,active.h+dy))}else{active.c.x=Math.max(0,active.left+dx);active.c.y=Math.max(0,active.top+dy)}active.el.style.left=active.c.x+'px';active.el.style.top=active.c.y+'px';active.el.style.width=active.c.width+'px';active.el.style.height=active.c.height+'px'}
function end(){if(!active)return;active.el.classList.remove('drag');active.el.onpointermove=null;active.el.onpointerup=null;active=null;save()}
document.getElementById('add').onclick=()=>{const title=prompt('Название карточки');if(!title)return;const raw=prompt('Адрес сайта','https://');if(!raw)return;const url=safeUrl(raw);if(!url){toast('Разрешены только HTTP и HTTPS');return}cards.push({id:crypto.randomUUID(),title:title.trim().slice(0,100)||new URL(url).hostname,url,group:'Без группы',x:36+(cards.length%5)*205,y:36+Math.floor(cards.length/5)*165,width:176,height:132,pinned:false});save();render()};
document.getElementById('group').onclick=()=>{const name=prompt('Название группы');if(!name)return;const selected=prompt('ID карточек через запятую для группы: '+cards.map(c=>c.title+' ('+c.id.slice(0,6)+')').join(', '));if(selected===null)return;const ids=selected.split(',').map(x=>x.trim());cards.forEach(c=>{if(ids.some(id=>c.id.startsWith(id)))c.group=name.trim().slice(0,50)});save();render()};
document.getElementById('home').onclick=()=>chrome.webview.postMessage('workspace:home');
let sx=0,sy=0;board.addEventListener('touchstart',e=>{if(e.touches.length===1){sx=e.touches[0].clientX;sy=e.touches[0].clientY}},{passive:true});
board.addEventListener('touchend',e=>{if(!e.changedTouches.length)return;const dx=e.changedTouches[0].clientX-sx,dy=e.changedTouches[0].clientY-sy;if(dx< -55&&Math.abs(dx)>Math.abs(dy)*1.3)chrome.webview.postMessage('workspace:home')},{passive:true});
render();
</script></body></html>
""";
}
