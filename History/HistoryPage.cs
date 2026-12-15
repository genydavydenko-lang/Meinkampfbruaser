using System.Text.Json;
using Browser.Theming;

namespace Browser.History;

internal static class HistoryPage
{
    public static string Build(string theme, IReadOnlyList<HistoryEntry> entries)
    {
        var dark = GlassTheme.IsDark(theme);
        var rows = JsonSerializer.Serialize(entries.Select(item => new
        {
            item.Id, item.Url, item.Title, time = item.VisitedAtUtc.ToLocalTime().ToString("dd.MM.yyyy HH:mm")
        }));
        return Html.Replace("__THEME__", dark ? "dark" : "light").Replace("__ROWS__", rows);
    }

    private const string Html = """
<!doctype html><html lang="ru"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1">
<title>История</title><style>
*{box-sizing:border-box}html,body{margin:0;width:100%;height:100%;font-family:"Segoe UI",Arial,sans-serif}
body{--fg:#f4f3fb;--muted:#a3a6b8;--panel:rgba(35,39,54,.78);--stroke:rgba(255,255,255,.13);--accent:#b4a0ff;--hover:rgba(180,160,255,.12);background:radial-gradient(ellipse at 50% 0,#29283d,#151923 70%);color:var(--fg)}
body[data-theme=light]{--fg:#252b3a;--muted:#747e91;--panel:rgba(255,255,255,.82);--stroke:rgba(70,80,110,.16);--accent:#6974c7;--hover:rgba(105,116,199,.10);background:linear-gradient(145deg,#f8f9fd,#e9edf5)}
header{height:92px;display:flex;align-items:center;gap:14px;padding:0 28px;border-bottom:1px solid var(--stroke);background:var(--panel);backdrop-filter:blur(20px)}
h1{font-size:23px;margin:0;font-weight:650}small{display:block;color:var(--muted);margin-top:4px}
#search{margin-left:auto;width:min(380px,38vw);height:40px;border:1px solid var(--stroke);border-radius:12px;background:var(--panel);color:var(--fg);padding:0 14px;outline:none}
button{height:40px;padding:0 15px;border-radius:11px;border:1px solid var(--stroke);background:var(--panel);color:var(--fg);cursor:pointer}button:hover{border-color:var(--accent);background:var(--hover)}
main{max-width:1000px;margin:26px auto;padding:0 24px}.day{color:var(--muted);font-size:12px;font-weight:700;letter-spacing:.08em;text-transform:uppercase;margin:24px 0 10px}
.item{display:flex;align-items:center;gap:14px;padding:13px 15px;border:1px solid var(--stroke);border-radius:14px;background:var(--panel);margin:7px 0;cursor:pointer;transition:background .15s,border-color .15s}
.item:hover{background:var(--hover);border-color:var(--accent)}.icon{width:34px;height:34px;display:grid;place-items:center;border-radius:10px;background:var(--hover);color:var(--accent);font-weight:700}
.meta{min-width:0;flex:1}.title{font-size:14px;font-weight:650;white-space:nowrap;overflow:hidden;text-overflow:ellipsis}.url{font-size:11px;color:var(--muted);white-space:nowrap;overflow:hidden;text-overflow:ellipsis;margin-top:3px}.time{font-size:11px;color:var(--muted);white-space:nowrap}
#empty{text-align:center;color:var(--muted);padding:70px 10px}
@media(max-width:650px){header{padding:0 12px;gap:7px}h1{font-size:17px}small{display:none}#search{width:32vw}.time{display:none}main{padding:0 12px}}
</style></head><body data-theme="__THEME__"><header><div><h1>История</h1><small>Недавно посещённые страницы и поисковые запросы</small></div><input id="search" type="search" placeholder="Поиск по истории…" autocomplete="off"><button id="clear">Очистить историю</button></header><main id="list"></main>
<script>
const entries=__ROWS__;const list=document.getElementById('list');let visible=entries;
function draw(){list.replaceChildren();if(!visible.length){const empty=document.createElement('div');empty.id='empty';empty.textContent='История пуста. Посещённые страницы появятся здесь.';list.append(empty);return}
let last='';for(const item of visible){const day=item.time.slice(0,10);if(day!==last){last=day;const h=document.createElement('div');h.className='day';h.textContent=day;list.append(h)}
const row=document.createElement('div');row.className='item';const icon=document.createElement('div');icon.className='icon';icon.textContent=(item.title||item.url||'?').trim().slice(0,1).toUpperCase();const meta=document.createElement('div');meta.className='meta';const title=document.createElement('div');title.className='title';title.textContent=item.title;const url=document.createElement('div');url.className='url';url.textContent=item.url;meta.append(title,url);const time=document.createElement('div');time.className='time';time.textContent=item.time.slice(11);row.append(icon,meta,time);row.addEventListener('click',()=>post('history:open:'+encodeURIComponent(item.url)));list.append(row)}}
function post(s){if(window.chrome&&chrome.webview)chrome.webview.postMessage(s)}
document.getElementById('search').addEventListener('input',e=>{const q=e.target.value.toLocaleLowerCase().trim();visible=entries.filter(x=>!q||x.title.toLocaleLowerCase().includes(q)||x.url.toLocaleLowerCase().includes(q));draw()});
document.getElementById('clear').addEventListener('click',()=>{if(confirm('Удалить всю историю браузера?'))post('history:clear')});draw();
</script></body></html>
""";
}