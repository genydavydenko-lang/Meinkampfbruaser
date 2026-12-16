using System.Text.Json;
using Browser.Theming;

namespace Browser.Downloads;

/// <summary>Internal downloads page. It reads real data from DownloadManager and sends actions by web message.</summary>
internal static class DownloadsPage
{
    public static string Html(ThemePalette palette) => Template
        .Replace("__SCHEME__", palette.ContentBack.GetBrightness() < 0.5f ? "dark" : "light")
        .Replace("__CHROME__", palette.Hex(palette.Chrome))
        .Replace("__GLASS_TOP__", palette.Hex(palette.GlassTop))
        .Replace("__BG__", palette.Hex(palette.ContentBack))
        .Replace("__SURFACE__", palette.Hex(palette.Surface))
        .Replace("__SURFACE_ALT__", palette.Hex(palette.SurfaceAlt))
        .Replace("__BORDER__", palette.Hex(palette.Border))
        .Replace("__TEXT__", palette.Hex(palette.Text))
        .Replace("__MUTED__", palette.Hex(palette.Muted))
        .Replace("__ACCENT__", palette.Hex(palette.Accent))
        .Replace("__HOVER__", palette.Hex(palette.Hover))
        .Replace("__ERROR_BG__", palette.Hex(palette.ErrorBg))
        .Replace("__ERROR_TEXT__", palette.Hex(palette.ErrorText))
        .Replace("__SUCCESS__", palette.Hex(palette.Success));

    public static string Payload(IEnumerable<DownloadView> items) =>
        JsonSerializer.Serialize(new { type = "list", items }, new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        });

    private const string Template = """
<!doctype html>
<html lang="ru"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1">
<title>Загрузки</title>
<style>
*{box-sizing:border-box}
html{color-scheme:__SCHEME__}
body{margin:0;min-height:100vh;min-width:0;overflow-x:hidden;color:__TEXT__;font:14px 'Segoe UI',sans-serif;background-color:__BG__;
  background-image:radial-gradient(960px 420px at 50% -14%,color-mix(in srgb,__GLASS_TOP__ 36%,transparent) 0,color-mix(in srgb,__CHROME__ 28%,transparent) 42%,transparent 100%);
  background-attachment:scroll;background-repeat:no-repeat}
header{display:flex;align-items:center;gap:14px;padding:26px 32px 16px}
h1{font-size:22px;font-weight:600;margin:0;flex:1;letter-spacing:-.01em}
button{font:inherit;color:inherit;cursor:pointer;border:1px solid __BORDER__;background:__SURFACE__;
  border-radius:11px;padding:8px 15px;transition:background .15s,border-color .15s,transform .12s}
button:hover{background:__HOVER__;border-color:__ACCENT__}
button:active{transform:translateY(1px)}
button:disabled{opacity:.45;cursor:default;border-color:__BORDER__;background:__SURFACE__}
main{padding:0 32px 36px;max-width:1100px}
.empty{margin-top:40px;padding:38px;border:1px dashed __BORDER__;border-radius:16px;color:__MUTED__;text-align:center;background:__SURFACE__}
.row{display:grid;grid-template-columns:44px 1fr auto;gap:16px;align-items:center;padding:16px 18px;margin-bottom:10px;
  border:1px solid __BORDER__;border-radius:15px;background:__SURFACE__;
  box-shadow:0 6px 22px rgba(0,0,0,.07),inset 0 1px 0 rgba(255,255,255,.05)}
.icon{width:44px;height:44px;border-radius:12px;background:__SURFACE_ALT__;display:grid;place-items:center;
  color:__ACCENT__;font-weight:600;font-size:12px;text-transform:uppercase;overflow:hidden;border:1px solid __BORDER__}
.name{font-size:14.5px;font-weight:600;margin-bottom:3px;word-break:break-all}
.url{display:none}
.meta{color:__MUTED__;font-size:12px;margin-top:6px}
.bar{height:6px;background:__SURFACE_ALT__;border-radius:4px;margin-top:9px;overflow:hidden;border:1px solid __BORDER__}
.bar>i{display:block;height:100%;background:__ACCENT__;border-radius:4px;transition:width .2s linear}
.actions{display:flex;gap:8px;flex-wrap:wrap;justify-content:flex-end;max-width:330px}
.error{margin:0 32px 14px;padding:10px 14px;border:1px solid __ERROR_TEXT__;border-radius:11px;color:__ERROR_TEXT__;background:__ERROR_BG__;display:none}
.status-done{color:__SUCCESS__}.status-bad{color:__ERROR_TEXT__}
header{max-width:1080px;margin:0 auto;padding:30px 28px 20px;align-items:flex-start}
.heading{min-width:0}
.heading h1{overflow-wrap:anywhere}
#folder{border-radius:14px}
button{border-radius:13px}
.row .actions button{border-radius:12px}
.error{overflow-wrap:anywhere}
.heading{flex:1;min-width:0}
.heading h1{font-size:27px;letter-spacing:-.03em}
.heading p{margin:7px 0 0;color:__MUTED__;font-size:12px}
header #folder{border-radius:13px;background:color-mix(in srgb,__SURFACE__ 70%,transparent);backdrop-filter:blur(18px);padding:10px 15px}
main{max-width:1080px;margin:0 auto;padding:0 28px 42px}
.row{grid-template-columns:42px minmax(0,1fr) minmax(0,150px);align-items:center;min-width:0;border-radius:20px;background:linear-gradient(145deg,color-mix(in srgb,__SURFACE__ 90%,__GLASS_TOP__ 10%),color-mix(in srgb,__SURFACE__ 82%,__CHROME__ 18%));backdrop-filter:blur(20px) saturate(135%);box-shadow:0 10px 30px rgba(0,0,0,.08),inset 0 1px 0 rgba(255,255,255,.07);transition:transform .18s ease,border-color .18s ease,box-shadow .18s ease}
.info{min-width:0;max-width:100%;overflow:hidden}
.name{max-width:100%;overflow-wrap:anywhere;word-break:break-word}
.url{max-width:100%;white-space:normal;overflow-wrap:anywhere;word-break:break-word}
.meta{max-width:100%;overflow-wrap:anywhere;word-break:break-word}
.actions{min-width:0;max-width:150px;flex-wrap:wrap;gap:6px;align-content:center}
.actions button{max-width:100%;white-space:normal;overflow-wrap:anywhere}
.row:hover{transform:translateY(-2px);border-color:color-mix(in srgb,__ACCENT__ 65%,__BORDER__);box-shadow:0 16px 34px rgba(0,0,0,.12),inset 0 1px 0 rgba(255,255,255,.08)}
.icon{width:46px;height:46px;border-radius:14px;background:color-mix(in srgb,__SURFACE_ALT__ 82%,transparent);box-shadow:inset 0 1px 0 rgba(255,255,255,.08)}
.actions button{border-radius:10px;background:color-mix(in srgb,__SURFACE_ALT__ 75%,transparent);backdrop-filter:blur(12px);padding:8px 12px;font-size:12px}
.actions button:hover{background:__HOVER__;transform:translateY(-1px)}
.empty{border:1px dashed color-mix(in srgb,__BORDER__ 85%,transparent);background:color-mix(in srgb,__SURFACE__ 72%,transparent);backdrop-filter:blur(18px);border-radius:20px;padding:48px 30px}
.bar{border:0;height:5px;background:color-mix(in srgb,__SURFACE_ALT__ 78%,transparent)}
.error{border-radius:14px;max-width:1024px;margin:0 auto 14px}
@media(max-width:980px){
 header{padding:18px 16px 12px;gap:10px;flex-wrap:wrap}
 header .heading{flex:1 1 180px;min-width:0}
 header #folder{flex:0 0 auto;padding:8px 10px}
 main{width:100%;padding:0 16px 24px;min-width:0}
 .row{grid-template-columns:38px minmax(0,1fr);gap:10px;padding:13px;border-radius:18px}
 .icon{grid-column:1;grid-row:1;width:38px;height:38px}
 .info{grid-column:2;grid-row:1;min-width:0}
 .actions{grid-column:2;grid-row:2;max-width:none;justify-content:flex-start;width:100%;min-width:0}
 .actions button{flex:0 1 auto;padding:7px 9px;font-size:11px}
 .url{max-width:100%;white-space:normal;overflow-wrap:anywhere}
 .empty{padding:32px 18px}
} 

/* C3.4 responsive layout: action buttons stay inside their own column. */
.row{grid-template-columns:46px minmax(0,1fr) minmax(0,220px);gap:14px;min-width:0}
.row>*{min-width:0}
.info{min-width:0;overflow:hidden}
.actions{display:flex;flex-wrap:wrap;justify-content:flex-end;align-items:center;gap:6px;max-width:220px;min-width:0}
.actions button{flex:0 1 auto;min-width:0;max-width:100%;white-space:normal;overflow-wrap:anywhere;line-height:1.25}
.name,.url,.meta{min-width:0;overflow-wrap:anywhere;word-break:break-word}
@media(max-width:1120px){
 header{padding:18px 16px 12px;gap:10px;flex-wrap:wrap}
 main{width:100%;padding:0 16px 24px;min-width:0}
 .row{grid-template-columns:40px minmax(0,1fr);gap:10px;padding:13px;border-radius:18px}
 .icon{grid-column:1;grid-row:1;width:40px;height:40px}
 .info{grid-column:2;grid-row:1;min-width:0}
 .actions{grid-column:2;grid-row:2;max-width:none;justify-content:flex-start;width:100%;min-width:0}
 .actions button{flex:0 1 auto;padding:7px 10px;font-size:12px}
}
@media(max-width:520px){
 header #folder{width:100%}
 .row{grid-template-columns:34px minmax(0,1fr);padding:10px}
 .icon{width:34px;height:34px}
 .actions button{font-size:11px;padding:6px 8px}
}
</style></head><body>
<header><div class="heading"><h1>Загрузки</h1><p>Файлы, которые вы сохраняете из браузера.</p></div><button id="folder" type="button">Папка загрузок</button></header>
<div class="error" id="error"></div>
<main><div id="list"></div></main>
<script>
const listEl=document.getElementById('list'), errorEl=document.getElementById('error');
let items=[];
function fmt(bytes){if(bytes<0)return 'размер неизвестен';if(bytes<1024)return bytes+' Б';const u=['КБ','МБ','ГБ'];let v=bytes/1024,i=0;while(v>=1024&&i<u.length-1){v/=1024;i++}return v.toFixed(v>=10?0:1)+' '+u[i]}
function elapsed(start,end){const s=Math.max(0,Math.round((end-start)/1000));if(s<60)return s+' с';const m=Math.floor(s/60);if(m<60)return m+' мин '+(s%60)+' с';return Math.floor(m/60)+' ч '+(m%60)+' мин'}
function dateTime(ms){if(!ms)return 'время неизвестно';return new Date(ms).toLocaleString('ru-RU',{day:'2-digit',month:'2-digit',hour:'2-digit',minute:'2-digit'})}
function statusText(it){switch(it.state){case 'inprogress':return it.totalBytes>0?Math.round(it.receivedBytes*100/it.totalBytes)+'%':'загружается';case 'completed':return 'завершено';case 'interrupted':return 'ошибка';case 'cancelled':return 'отменено';default:return it.state}}
function showError(text){errorEl.textContent=text;errorEl.style.display='block';clearTimeout(showError.t);showError.t=setTimeout(()=>errorEl.style.display='none',6000)}
function act(action,id){if(window.chrome&&chrome.webview)chrome.webview.postMessage('downloads:'+action+':'+id)}
function button(text,action,id,disabled){const b=document.createElement('button');b.type='button';b.textContent=text;b.disabled=!!disabled;b.addEventListener('click',()=>act(action,id));return b}
function render(){
  listEl.textContent='';
  if(!items.length){const d=document.createElement('div');d.className='empty';d.textContent='Загрузок пока нет. Файлы, скачанные в браузере, появятся здесь.';listEl.appendChild(d);return}
  for(const it of items){
    const row=document.createElement('div');row.className='row';
    const icon=document.createElement('div');icon.className='icon';icon.textContent=(it.fileName.split('.').pop()||'файл').slice(0,4);
    const info=document.createElement('div');
    const name=document.createElement('div');name.className='name';name.textContent=it.fileName||'Файл';
    
    const meta=document.createElement('div');meta.className='meta';
    const status=document.createElement('span');
    const finished=it.finishedAt||null;
    const timeLabel=finished?'Скачано: '+dateTime(finished):'Начато: '+dateTime(it.startedAt);
    const durationLabel='Время: '+elapsed(it.startedAt,finished||Date.now());
    status.textContent=statusText(it)+' · '+fmt(it.state==='completed'&&it.totalBytes>0?it.totalBytes:it.receivedBytes)+(it.totalBytes>0&&it.state!=='completed'?' из '+fmt(it.totalBytes):'')+' · '+timeLabel+' · '+durationLabel;
    if(it.state==='completed')status.className='status-done';
    if(it.state==='interrupted'||it.state==='cancelled')status.className='status-bad';
    meta.appendChild(status);
    if(it.error){const e=document.createElement('div');e.className='meta';e.textContent=it.error;meta.appendChild(e)}
    info.append(name,meta);
    if(it.state==='inprogress'){
      const bar=document.createElement('div');bar.className='bar';
      const fill=document.createElement('i');
      const pct=it.totalBytes>0?Math.max(2,Math.min(100,it.receivedBytes*100/it.totalBytes)):12;
      fill.style.width=pct+'%';bar.appendChild(fill);info.appendChild(bar);
    }
    const actions=document.createElement('div');actions.className='actions';
    if(it.state==='completed'){
      actions.append(button('Папка','folder',it.id),button('Удалить из списка','remove',it.id));
    }else if(it.state==='inprogress'){
      actions.append(button('Отменить','cancel',it.id));
    }else{
      actions.append(button('Повторить','retry',it.id),button('Папка','folder',it.id),button('Удалить из списка','remove',it.id));
    }
    row.append(icon,info,actions);listEl.appendChild(row);
  }
}
document.getElementById('folder').addEventListener('click',()=>{if(window.chrome&&chrome.webview)chrome.webview.postMessage('downloads:downloads-folder')});
if(window.chrome&&chrome.webview){
  chrome.webview.addEventListener('message',e=>{
    const d=e.data||{};
    if(d.type==='list'){items=d.items||[];render()}
    else if(d.type==='error'){showError(d.message||'Ошибка')}
  });
  chrome.webview.postMessage('downloads:list');
  setInterval(()=>{if(!document.hidden)chrome.webview.postMessage('downloads:list')},800);
}else{
  showError('Страница загрузок открыта вне браузера.');
}
</script></body></html>
""";
}
