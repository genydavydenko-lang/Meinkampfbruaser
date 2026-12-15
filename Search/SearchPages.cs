using System.Net;
using System.Text.Json;

namespace Browser.Search;

/// <summary>Internal pages shown while the local backend starts, or when it is not available. No external search is used.</summary>
internal static class SearchPages
{
    /// <summary>Shown while the backend process starts, so the tab is not silent for up to 20 seconds.</summary>
    public static string Preparing(string query) => Layout("Подготавливаем локальный поиск…", $"""
        <h1>Подготавливаем локальный поиск…</h1>
        <p>Запускаем локальный поисковый сервис. Первый запуск занимает несколько секунд.</p>
        <p class="muted">Запрос: {Escape(query)}</p>
        <div class="spin"></div>
        """);

    public static string BackendError(string query, SearchBackendStatus status, string log)
    {
        var (title, message) = status switch
        {
            SearchBackendStatus.NotInstalled => ("Поисковый backend не найден",
                "Файл browsersearch-api.exe отсутствует рядом с браузером. Переустановите архив браузера."),
            SearchBackendStatus.PortBusy => ("Порт 5180 занят",
                "Порт 127.0.0.1:5180 уже использует другая программа. Закройте её и повторите попытку."),
            _ => ("Поисковый backend не запустился",
                "Локальный поисковый сервис не ответил. Повторите попытку или перезапустите браузер. Внешний поиск не используется.")
        };

        var details = string.IsNullOrWhiteSpace(log)
            ? string.Empty
            : $"<details><summary>Подробности</summary><pre>{Escape(log)}</pre></details>";

        var retry = string.IsNullOrWhiteSpace(query)
            ? string.Empty
            : $$"""
            <p><button class="retry" id="retry" type="button">Повторить поиск</button></p>
            <script>document.getElementById('retry').addEventListener('click',()=>{ if(window.chrome&&chrome.webview){ chrome.webview.postMessage('search:'+{{JsString(query)}}); } });</script>
            """;

        return Layout(title, $"""
            <h1>{Escape(title)}</h1>
            <p>{Escape(message)}</p>
            <p class="muted">Запрос: {Escape(query)}</p>
            {retry}
            {details}
            """);
    }

    private static string Layout(string title, string body) => $$"""
        <!doctype html>
        <html lang="ru"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1">
        <title>{{Escape(title)}}</title>
        <style>
        *{box-sizing:border-box}
        body{margin:0;min-height:100vh;background:radial-gradient(ellipse at 50% 35%,#29243e 0,#171923 48%,#111319 100%);color:#f1eff8;font:16px 'Segoe UI',sans-serif;display:grid;place-items:center;padding:24px}
        main{width:min(680px,92vw)}
        .mark{font-size:26px;color:#b59aff;margin-bottom:18px}
        h1{font-size:24px;font-weight:600;margin:0 0 12px}
        p{margin:0 0 12px;line-height:1.5}
        .muted{color:#9a97ab;font-size:14px}
        .retry{display:inline-block;margin-top:8px;padding:10px 18px;border:1px solid #6c5a99;border-radius:12px;color:#e8e2ff;text-decoration:none;background:#242632;font:inherit;cursor:pointer}
        .retry:hover{border-color:#a98bff}
        .spin{width:34px;height:34px;border:3px solid #2c2f36;border-top-color:#a98bff;border-radius:50%;animation:spin 1s linear infinite;margin-top:10px}
        @keyframes spin{to{transform:rotate(360deg) } }
        details{margin-top:20px;color:#9a97ab;font-size:13px}
        pre{white-space:pre-wrap;word-break:break-word;background:#191b22;border:1px solid #2c2f36;border-radius:10px;padding:12px;color:#c9c6d6}
        footer{margin-top:26px;color:#8a879a;font-size:12px}
        </style></head><body><main>
        <div class="mark">◈</div>
        {{body}}
        <footer>Локальный поиск. Свой индекс, без внешних поисковых систем.</footer>
        </main></body></html>
        """;

    private static string Escape(string? value) => WebUtility.HtmlEncode(value ?? string.Empty);

    private static string JsString(string value) => JsonSerializer.Serialize(value);
}
