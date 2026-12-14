using Browser.Theming;

namespace Browser.Search;

/// <summary>Local new-tab page. It follows the active theme and sends its query by web message.</summary>
internal static class StartPage
{
    public static string Html(ThemePalette palette)
    {
        var template = """
<!doctype html>
<html lang="ru"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1">
<style>
*{box-sizing:border-box}body{margin:0;min-height:100vh;background:radial-gradient(ellipse at 50% 35%,__GLOW__ 0,__BG1__ 48%,__BG2__ 100%);color:__TEXT__;font:16px 'Segoe UI',sans-serif;display:grid;place-items:center}
main{width:min(680px,88vw);margin-top:-7vh;text-align:center}.mark{font-size:30px;color:__ACCENT__;margin-bottom:22px}.word{font-size:34px;font-weight:600;letter-spacing:.3px;margin:0 0 34px}.search{height:58px;border:1px solid __BORDER__;border-radius:17px;background:__SURFACE__;display:flex;align-items:center;padding:0 19px;box-shadow:0 12px 40px #0002}.search:focus-within{border-color:__ACCENT__;box-shadow:0 0 0 3px __RING__}.search span{color:__MUTED__;font-size:20px;margin-right:12px}.search input{width:100%;border:0;outline:0;background:transparent;color:__TEXT__;font:16px 'Segoe UI',sans-serif}.hint{color:__MUTED__;font-size:12px;margin-top:17px}
</style></head><body><main><div class="mark">◈</div><h1 class="word">Новая вкладка</h1><form class="search" id="f"><span>⌕</span><input id="q" autofocus autocomplete="off" placeholder="Поиск или адрес сайта"></form><div class="hint">Введите адрес сайта или поисковый запрос</div></main>
<script>document.getElementById('f').addEventListener('submit',e=>{e.preventDefault();const q=document.getElementById('q').value.trim();if(q&&window.chrome&&chrome.webview)chrome.webview.postMessage('search:'+q)});</script></body></html>
""";
        return template
            .Replace("__GLOW__", palette.Hex(Mix(palette.WindowBack, palette.Accent, 0.16)))
            .Replace("__BG1__", palette.Hex(palette.ContentBack))
            .Replace("__BG2__", palette.Hex(palette.WindowBack))
            .Replace("__TEXT__", palette.Hex(palette.Text))
            .Replace("__ACCENT__", palette.Hex(palette.Accent))
            .Replace("__BORDER__", palette.Hex(palette.Border))
            .Replace("__SURFACE__", palette.Hex(palette.Surface))
            .Replace("__MUTED__", palette.Hex(palette.Muted))
            .Replace("__RING__", palette.Hex(Mix(palette.Surface, palette.Accent, 0.35)));
    }

    private static System.Drawing.Color Mix(System.Drawing.Color a, System.Drawing.Color b, double amount)
    {
        byte Blend(byte x, byte y) => (byte)Math.Clamp((int)Math.Round(x + (y - x) * amount), 0, 255);
        return System.Drawing.Color.FromArgb(Blend(a.R, b.R), Blend(a.G, b.G), Blend(a.B, b.B));
    }
}
