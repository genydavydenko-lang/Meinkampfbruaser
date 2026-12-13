using System.Net;
using System.Text;
using BrowserSearch.Core;

namespace BrowserSearch.Api;

/// <summary>HTML for the landing page and the results page. No external scripts, no logos.</summary>
public static class SearchPage
{
    private const string Style = """
        :root {
          color-scheme: light dark;
          --bg: #14161c; --fg: #f0f1f5; --muted: #a4a8b5; --line: #343946;\n          --accent: #91b9ff; --panel: #20232c;
        }
        * { box-sizing: border-box; }
        body { margin: 0; padding: 30px 18px 64px; background: radial-gradient(ellipse at 50% 0%, #272d3b 0%, #191c24 42%, #121419 100%); color: var(--fg);
               font: 16px/1.5 "Segoe UI", system-ui, sans-serif; }
        .page { max-width: 820px; margin: 0 auto; }
        h1 { font-size: 22px; margin: 0 0 16px; font-weight: 600; }
        form { display: flex; gap: 8px; margin: 0 0 20px; }
        input[type=search] { flex: 1; padding: 10px 12px; font-size: 16px; color: var(--fg);
               background: var(--panel); border: 1px solid var(--line); border-radius: 13px; transition: border-color .16s, box-shadow .16s; }
        input[type=search]:focus { outline: none; border-color: #8baeff; box-shadow: 0 0 0 3px #8baeff22; }
        button { padding: 10px 20px; font-size: 15px; border: 1px solid #9dbbff55; border-radius: 13px;
               background: linear-gradient(135deg,#83aef7,#668edb); color: #101725; font-weight: 600; cursor: pointer; box-shadow: 0 5px 18px #547cc533; }
        button:hover { filter: brightness(1.09); transform: translateY(-1px); }
        .summary { color: var(--muted); font-size: 14px; margin: 0 0 20px; }
        .notice { background: var(--panel); border: 1px solid var(--line); border-radius: 8px;
               padding: 10px 12px; margin: 0 0 16px; font-size: 14px; }
        .result { margin: 0 0 15px; padding: 16px 18px; border: 1px solid #ffffff12; border-radius: 15px; background: linear-gradient(145deg,#222630,#1b1e26); box-shadow: 0 8px 22px #0002; }
        .result h2 { font-size: 18px; margin: 0 0 2px; font-weight: 600; }
        .result h2 a { color: var(--accent); text-decoration: none; }
        .result h2 a:hover { text-decoration: underline; }
        .site { font-size: 13px; color: var(--muted); }
        .url { font-size: 12px; color: var(--muted); word-break: break-all; margin: 0 0 6px; }
        .snippet { margin: 6px 0 0; }
        .empty { background: var(--panel); border: 1px solid var(--line); border-radius: 15px; padding: 18px; background: linear-gradient(145deg,#242a36,#1b1f28); }
        .pager { display: flex; gap: 16px; align-items: center; margin-top: 28px; font-size: 14px; }
        .pager a { color: var(--accent); text-decoration: none; }
        .pager span { color: var(--muted); }
        footer { margin-top: 40px; color: var(--muted); font-size: 12px; }
        """;

    public static string Landing(IndexStatistics statistics, long terms, string databasePath) =>
        Layout(
            "Поиск",
            $"""
            <h1>Поиск по локальному индексу</h1>
            {Form(string.Empty)}
            <p class="summary">Документов в индексе: {statistics.DocumentCount} · слов: {terms} · средняя длина текста: {Math.Round(statistics.AverageBodyLength, 1)} токенов</p>
            <div class="empty">
              <p>Эта страница работает только через локальный поисковый backend.</p>
              <p>Если индекс пуст, добавьте сайты и запустите обход через консольную утилиту:</p>
              <p><code>browsersearch seed</code><br /><code>browsersearch crawl --max-docs 2000 --workers 2 --depth 2 --delay-ms 1000</code></p>
            </div>
            <footer>База данных: {Escape(databasePath)}</footer>
            """);

    public static string Results(SearchResponse response, long indexDocuments, string? error) =>
        Results(response, indexDocuments, null, false, error);

    public static string Results(SearchResponse response, long indexDocuments, IReadOnlyList<WebSearchHit>? webResults = null, bool fallbackFailed = false, string? error = null)
    {
        var body = new StringBuilder();
        body.Append("<h1>Поиск по локальному индексу</h1>");
        body.Append(Form(response.Query));

        if (error is not null)
        {
            body.Append($"<div class=\"notice\">{Escape(error)}</div>");
            body.Append($"<p class=\"summary\">Документов в индексе: {indexDocuments}</p>");
            body.Append(LayoutFooter());
            return Layout(string.IsNullOrWhiteSpace(response.Query) ? "Поиск" : response.Query, body.ToString());
        }

        body.Append($"<p class=\"summary\">Найдено документов: {response.Total} · {response.TookMs} мс</p>");

        if (!string.IsNullOrEmpty(response.Corrected))
            body.Append($"<div class=\"notice\">Показаны результаты для: {Escape(response.Corrected)}</div>");

        if (response.Partial)
            body.Append("<div class=\"notice\">Полного совпадения нет. Показаны частичные результаты.</div>");

        if (response.Results.Count == 0 && webResults is { Count: > 0 })
        {
            body.Append("<p class=\"summary\">Локальный индекс пока не содержит совпадений. Показаны результаты из интернета.</p>");
            foreach (var hit in webResults)
            {
                body.Append("<div class=\"result\">");
                body.Append($"<h2><a href=\"{Escape(hit.Url)}\">{Escape(hit.Title)}</a></h2>");
                body.Append($"<div class=\"site\">{Escape(hit.Host)}</div>");
                if (!string.IsNullOrWhiteSpace(hit.Snippet))
                    body.Append($"<p class=\"snippet\">{Escape(hit.Snippet)}</p>");
                body.Append("</div>");
            }
        }
        else if (response.Results.Count == 0)
        {
            body.Append("<div class=\"empty\">");
            body.Append($"<p>По запросу ничего не найдено. Документов в локальном индексе: {indexDocuments}.</p>");
            body.Append(fallbackFailed
                ? "<p>Веб-поиск временно недоступен. Попробуйте ещё раз позже.</p>"
                : "<p>Попробуйте изменить запрос.</p>");
            body.Append("</div>");
        }
        else
        {
            foreach (var hit in response.Results)
            {
                body.Append("<div class=\"result\">");
                body.Append($"<h2><a href=\"{Escape(hit.Url)}\">{Escape(hit.Title)}</a></h2>");
                body.Append($"<div class=\"site\">{Escape(hit.Site)}</div>");
                body.Append($"<div class=\"url\">{Escape(hit.Url)}</div>");
                if (!string.IsNullOrEmpty(hit.Snippet))
                    body.Append($"<p class=\"snippet\">{Escape(hit.Snippet)}</p>");
                body.Append("</div>");
            }

            body.Append(Pager(response));
        }

        body.Append(LayoutFooter());
        return Layout(string.IsNullOrWhiteSpace(response.Query) ? "Поиск" : response.Query, body.ToString());
    }

    private static string Form(string query) => $"""
        <form action="/search" method="get">
          <input type="search" name="q" value="{Escape(query)}" placeholder="Запрос" autocomplete="off" autofocus />
          <button type="submit">Найти</button>
        </form>
        """;

    private static string Pager(SearchResponse response)
    {
        var pages = (long)Math.Ceiling(response.Total / (double)response.PerPage);
        if (pages <= 1)
            return string.Empty;

        var builder = new StringBuilder("<div class=\"pager\">");
        if (response.Page > 1)
            builder.Append($"<a href=\"{PageLink(response.Query, response.Page - 1, response.PerPage)}\">Назад</a>");

        builder.Append($"<span>Страница {response.Page} из {pages}</span>");

        if (response.Page < pages)
            builder.Append($"<a href=\"{PageLink(response.Query, response.Page + 1, response.PerPage)}\">Вперёд</a>");

        builder.Append("</div>");
        return builder.ToString();
    }

    private static string PageLink(string query, int page, int perPage) =>
        $"/search?q={Uri.EscapeDataString(query)}&amp;page={page}&amp;per_page={perPage}";

    private static string LayoutFooter() =>
        "<footer>Локальный поиск с дополнительными веб-результатами при необходимости.</footer>";

    private static string Layout(string title, string body) => $"""
        <!doctype html>
        <html lang="ru">
        <head>
        <meta charset="utf-8" />
        <meta name="viewport" content="width=device-width, initial-scale=1" />
        <title>{Escape(title)}</title>
        <style>{Style}</style>
        </head>
        <body><div class="page">
        {body}
        </div></body>
        </html>
        """;

    private static string Escape(string? value) => WebUtility.HtmlEncode(value ?? string.Empty);
}
