# AI handoff

Shared coordination file for all coding agents. Read with `docs/PROJECT_STATUS.md`.

Updated: 2026-12-14, Freebuff. Browser stage C1 (settings, themes, DoH, session, downloads) is implemented but not yet accepted on Windows.

## Read first

1. `README.md`
2. `docs/PROJECT_STATUS.md`
3. This file
4. `docs/ARCHITECTURE.md` (search engine design)
5. `NOTES/README.md` (per-agent notes)

## Delivery rule (owner, 2026-12-14)

After every completed stage or substantial update:

1. Push the changes to the GitHub branch.
2. Check a Release build.
3. Rebuild the ZIP package.
4. Make the newest ZIP downloadable and give its direct file link in the report.

The direct link format is `https://github.com/genydavydenko-lang/Meinkampfbruaser/releases/download/<tag>/browser-win-x64.zip`. Do not present an older build as the new one. If the build is not published yet, say so.

Branch builds publish to tag `latest-branch-test` through `.github/workflows/browser-check.yml`. Main builds keep `latest-test` through `build.yml`. Never point a branch build at `latest-test`.

## Non-negotiable project rules

- Do not add a temporary product name or branding to the GUI. The product name is undecided.
- Preserve the C# WinForms + WebView2 baseline unless the owner explicitly approves an architecture change.
- Never use Google, DuckDuckGo, Bing, Brave, SearXNG or another external engine as a search source, not even as a fallback.
- Do not run the crawler inside the browser process. Do not index pages while a search query is handled.
- Do not break tabs, the address bar, custom chrome, Smart Sleep, GPU acceleration or WebView2 SmartScreen.
- Admin endpoints require a token. The API binds to `127.0.0.1` only.
- No secrets in the repository. Tokens come from environment variables.
- Never present demo data as real search results.
- Never claim a build or feature works without CI or a reproducible test.
- Prefer small, reviewable commits. Inspect the latest file before editing.
- Avoid background polling, telemetry, animations and optional services.

## Current baseline

- Windows desktop browser prototype: C# WinForms + WebView2, .NET 10, x64.
- Custom frameless window chrome, compact tab strip, separate address row, local new-tab page.
- Text search uses the project's own backend on `127.0.0.1:5180`. The browser starts `search\browsersearch-api.exe` on the first query and stops it on exit. No external engine is used.
- Dark and light themes, settings window, DNS over HTTPS, tab session restore and downloads page (stage C1).
- WebView2 creates one shared environment; tabs are not suspended (Smart Sleep is still absent).
- Search backend: stages C and D are done on the agent branch. The API serves the local index on `127.0.0.1:5180`.

## Audit baseline

- Audit commit: `7af11575bc461323e984e372de1c1ffe4eb97163` on `main`, branch `freebuff/91802d4502b2341bd93d5b86`.
- Main later moved to `3c5d3e6` (`Refine tab strip ordering and active tab styling`), where Google was replaced by DuckDuckGo. Both findings are correct for their own commit.
- Always state the commit SHA when you report an audit. The branch moves.

## Search engine plan

| Stage | Scope | State |
| --- | --- | --- |
| A | repository audit | done |
| B | architecture | done, approved |
| C | storage, crawler, indexer, tests | done |
| D | Search API, BM25F, typos, HTML page | done |
| E | browser integration, remove DuckDuckGo | done |
| F | full audit of the current version and small corrections | done |
| F | tests, docs, CI | partial: docs, `docs/API.md`, backend CI and branch browser CI done; real index not crawled |

Owner decisions:

- Backend runs locally on the user machine, loopback only, started on demand and stopped with the browser.
- SQLite file lives in `%LOCALAPPDATA%\BrowserSearch`, not next to the executable.
- Start sites (12): `ru.wikipedia.org`, `en.wikipedia.org`, `developer.mozilla.org`, `learn.microsoft.com`, `docs.python.org`, `docs.github.com`, `www.rfc-editor.org`, `www.w3.org`, `www.loc.gov`, `www.gutenberg.org`, `archive.org`, `www.nasa.gov`.
- First run limits: 2000 documents total, 2 concurrent downloads, at most 1 request per second per host, crawl depth 2.
- robots.txt is checked for every URL before fetching.

## Stage C handoff (Freebuff)

Done on branch `freebuff/91802d4502b2341bd93d5b86`.

- `SearchEngine/src/BrowserSearch.Storage` — SQLite schema (`documents`, `document_text`, `terms`, `postings`, `simhash_buckets`, `crawl_queue`, `crawl_history`, `sites`, `settings`). Call `SqliteStore.InitializeAsync()` before any work.
- `SearchEngine/src/BrowserSearch.Crawl` — robots parser with `*`/`$`, crawl-delay and sitemap; robots cache blocks the site when the file cannot be read; sitemap and sitemapindex parsing; HTTP fetcher with manual redirects, 8 MB body cap, retries; `Crawler` worker loop; `CrawlSeeder`.
- `SearchEngine/src/BrowserSearch.Index` — AngleSharp extraction, normalization, unicode tokenizer, ru/en detector, SimHash, posting writer.
- `SearchEngine/src/BrowserSearch.Cli` — `seed`, `crawl`, `stats`, `sites`; flags `--db`, `--host`, `--max-docs`, `--workers`, `--depth`, `--delay-ms`, `--sitemap-urls`.
- Tests: `cd SearchEngine && dotnet test tests/BrowserSearch.Tests/BrowserSearch.Tests.csproj` → 29 passed.
- Live check: crawl of `www.w3.org` indexed 4 documents, 1032 terms, no failures.

Rules that matter for stage D:

- Search happens only over the local index; never call an external engine.
- BM25F weights: title 3.0, URL 2.0, description 1.5, body 1.0; k1 1.2, b 0.75.
- `postings` already stores per-field term frequencies and `document_text` stores field lengths. `documents.doc_count` counterpart is `terms.doc_count`.
- Admin API must bind to `127.0.0.1` and require `X-Admin-Token` from `BROWSERSEARCH_ADMIN_TOKEN`.
- The browser must not start the crawler. Start the backend as a separate process on demand.
- Do not change tab behavior, Smart Sleep, GPU or SmartScreen settings.

## Stage D handoff (Freebuff)

Done on branch `freebuff/91802d4502b2341bd93d5b86`, no browser files changed.

- `BrowserSearch.Search` — `QueryParser` (512 chars, 16 tokens, stop words), `Bm25F` (weights 3.0/2.0/1.5/1.0, k1 1.2, b 0.75, bonuses), `BkTree`, `TypoCorrector` (1 edit for 3–5 letters, 2 for 6+), `SnippetBuilder`, `SearchService` (AND, OR fallback with `partial`, language filter, pagination).
- `BrowserSearch.Api` — `/api/search`, `/search`, `/api/stats`, `/api/admin/sites` (GET/POST/DELETE), `/api/admin/queue`. JSON is snake_case. Admin needs `X-Admin-Token`. Startup refuses non-loopback URLs.
- `SqliteStore` additions: `GetIndexStatisticsAsync`, `GetLivePostingsAsync`, `GetDocumentLengthsAsync`, `GetSearchDocumentsAsync`, `GetDictionaryAsync`, `GetHostDocumentCountsAsync`, `GetLastIndexedAtAsync`, `GetQueueAsync`.
- Tests: `cd SearchEngine && dotnet test tests/BrowserSearch.Tests/BrowserSearch.Tests.csproj` → 58 passed.
- Live check: 6 pages of `www.w3.org`, API queries `html`, `standards`, typo `accesibility`; error paths 400/401/404 verified.
- CI: `.github/workflows/search-engine.yml` (Windows, restore/build/test/publish win-x64). Its Actions result is not confirmed from the Linux sandbox.

Notes for stage E:

- Response fields are snake_case: `per_page`, `took_ms`, `partial`, `corrected`, `indexed_at`.
- The API does not crawl. Do not add crawler start to the browser.
- `/search` already renders a full results page; the browser can navigate to it directly.
- If the API is off, WebView2 shows a connection error; stage E still needs the project error page.

## Stage E handoff (Freebuff)

Done on branch `freebuff/91802d4502b2341bd93d5b86`. DuckDuckGo is removed from the browser.

- `Search/SearchBackend.cs` — backend lifecycle: locate the exe, probe `GET /api/stats`, start the process, single-instance gate, `Shutdown()` with `Kill(entireProcessTree: true)` for the process this browser started only. 20 s ready timeout. `BROWSERSEARCH_API_PATH` overrides the path.
- `Search/SearchPages.cs` — internal dark error page for missing backend, busy port 5180 and failed start. Retry link uses the internal `browser-search://query/<text>` route.
- `MainForm.cs` — `OnNavigationStarting` (internal query route → `RunLocalSearchAsync`), `OnNewWindowRequested` (http/https → new app tab), `LooksLikeAddress` (http/https/file/about, or a host with a dot or `localhost`), `ResolveAddress` keeps `file:`/`about:`, `RunLocalSearchAsync` waits for the backend then navigates to `/search?q=...`, `FormClosed` calls `SearchBackend.Instance.Shutdown()`.
- `NeonBrowser.csproj` — `<Compile Remove="SearchEngine/**/*.cs" />`. Without it the browser build swallows the backend sources and fails.
- `MainForm.cs` favicon call now passes `CoreWebView2FaviconImageFormat.Png`; the parameterless overload does not exist in WebView2 1.0.4370.26.
- CI: `.github/workflows/browser-check.yml` (branch build + backend tests + package `browser-win-x64-branch`), `.github/workflows/build.yml` now publishes the backend into `search\`, `search-engine.yml` publishes it self-contained single file.
- Sizes for `win-x64`: self-contained single file 108 MB on disk / 45 MB in ZIP; framework-dependent 4.3 MB / 1.9 MB plus an installed .NET 10 Runtime.

Verified in the Linux sandbox: browser project compiles with `-p:EnableWindowsTargeting=true`; backend tests 58 passed; fresh database answers `/api/stats` in 1.6 s. The browser itself was not run: WinForms needs Windows.

## Stage C1 handoff (Freebuff)

Owner asked for C1 only, in this repository. C2–C4 are not started and need separate approval.

- `Settings/AppSettings.cs` — settings file `%LOCALAPPDATA%\Browser\settings.json`, atomic write. Fields: `Theme`, `DohEnabled`, `DohProvider`, `CustomDohTemplate`.
- `Net/Doh.cs` — `BuildBrowserArguments` returns `--dns-over-https-mode=secure --dns-over-https-templates=<template>` for the WebView2 environment options; `TestAsync` sends a real RFC 8484 wire query with HTTP/2 preferred and GET fallback. No DoH API exists in WebView2, so this remains a Chromium switch.
- `Session/SessionStore.cs` — `%LOCALAPPDATA%\Browser\session.json`, temp file + `File.Move(..., true)`, maximum 40 tabs. `MainForm.SaveSession`, `RestoreSessionAsync` and a 1.2 s debounce timer.
- `Downloads/DownloadManager.cs` — attaches to `CoreWebView2.DownloadStarting` for each tab, sets `Handled = true` and writes `ResultFilePath`, tracks real `BytesReceived`/`StateChanged`, saves history to `downloads.json`. Retry uses `HttpClient` and cannot reuse WebView2 cookies.
- `Downloads/DownloadsPage.cs` — internal page, receives `{type:list, items:[…]}` by `PostWebMessageAsJson`, sends `downloads:list|cancel|retry|open|folder|remove|downloads-folder` by `postMessage`. Polls every 800 ms while visible.
- `Theming/*` — palette, preview card, rounded tabs, start page. Do not switch the preview to `Region` or layered transparency: that is what makes black corners.
- `SettingsForm.cs` — theme cards, DoH provider/endpoint, real reachability test, restart prompt on DNS change.
- `MainForm.cs` — one downloads tab at a time, one start-page tab per new tab, session save on tab/navigation changes, Ctrl+J and Ctrl+,

Verified in the Linux sandbox: build succeeds; DoH test returned records from Cloudflare, Google and Quad9; generated pages have no unreplaced tokens and pass `node --check`; settings round-trip works. Windows UI behaviour is not verified.

## Technical context

- Browser build: `build.bat` or `dotnet publish NeonBrowser.csproj -c Release -r win-x64`.
- Search engine build: `dotnet build SearchEngine/src/BrowserSearch.Api/BrowserSearch.Api.csproj`; tests: `dotnet test SearchEngine/tests/BrowserSearch.Tests/BrowserSearch.Tests.csproj`.
- Browser CI: `.github/workflows/build.yml` (main, with release) and `.github/workflows/browser-check.yml` (branch check, no release), Windows runners.
- SearchEngine CI: `.github/workflows/search-engine.yml`, Windows runner, triggers on `SearchEngine/**` changes.
- Agent sandbox is Linux: WinForms cannot be built there; the search backend can be built and tested.

## Traps

- `MainForm.cs` is one large class. Do not add search logic to it; only call the HTTP client and navigate.
- DoH arguments are read only when `CoreWebView2Environment` is created, and the environment is cached in a static field. Changing DNS at runtime cannot affect existing tabs. The app restarts itself instead.
- `CoreWebView2EnvironmentOptions.AdditionalBrowserArguments` is the only DoH path. Do not replace it with an `HttpClient` setting and call it DoH.
- Download history and session files live in `%LOCALAPPDATA%\Browser`, not next to the exe.
- The WebView2 default download dialog is suppressed (`DownloadStarting.Handled = true`); the internal downloads page is the only download UI.
- Never use `Control.Region` or a transparent panel behind the theme preview or tabs. Clear with the real parent color and draw rounded paths with anti-aliasing.
- Theme change reloads start and downloads pages. Do not reload normal web pages on a theme change.
- WinForms controls must not be touched from background threads. Network calls use `async`/`await`.
- Do not create a second `CoreWebView2Environment`.
- Tab removal order: remove from list and strip, then dispose view and button.
- SQLite: enable WAL and `foreign_keys`. One writer; parallel readers.
- Smart Sleep is not implemented: the tree has no tab suspension code (it was removed in `5a5c325`). Do not describe it as working. Restoring it needs its own stage and a real Windows test.
- Do not put crawler startup into the browser `Program.cs`.
- The backend must not start at browser startup. It starts on the first query, through `SearchBackend.EnsureReadyAsync()`. Do not add another start path.
- `browser-search://query/<text>` is an internal route from the start page and the error page. It is cancelled in `NavigationStarting`; it never leaves the machine.
- The address bar shows `http://127.0.0.1:5180/search?q=...` while results are open. That is intended.
- Do not add DuckDuckGo, Google, Bing, Brave or SearXNG back as a fallback. The error page is the only fallback.

## History

| Date | Agent | Work |
| --- | --- | --- |
| 2026-12-11 | ChatGPT | neutral naming, custom chrome, tab strip, self-contained publish, CI artifact, temporary DuckDuckGo fallback |
| 2026-12-11 | Freebuff | audit, architecture proposal, `docs/ARCHITECTURE.md`, `NOTES/`, merge with main, stage C (crawler, indexer, storage, 29 tests) |
| 2026-12-11 | Freebuff | stage D: search, BM25F, BK-tree typos, HTML page, API, admin token, 58 tests, `docs/API.md`, SearchEngine CI |
| 2026-12-11 | Freebuff | stage E: local backend launch and shutdown, internal error page, URL vs query routing, `NewWindowRequested`, backend in the browser package, branch browser CI |
