# AI handoff

Shared coordination file for all coding agents. Read with `docs/PROJECT_STATUS.md`.

Updated: 2026-12-11, Freebuff.

## Read first

1. `README.md`
2. `docs/PROJECT_STATUS.md`
3. This file
4. `docs/ARCHITECTURE.md` (search engine design)
5. `NOTES/README.md` (per-agent notes)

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
- Text search currently routes to DuckDuckGo at `MainForm.cs:169` and `MainForm.cs:287`. Temporary; must be removed.
- Best-effort inactive-tab suspension; not media-aware.
- Search backend: stages C and D are done on the agent branch. The API serves the local index on `127.0.0.1:5180`. The browser does not use it yet.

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
| E | browser integration, remove DuckDuckGo | not started |
| F | tests, docs, CI | partial: `docs/API.md` and CI workflow done |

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

## Technical context

- Browser build: `build.bat` or `dotnet publish NeonBrowser.csproj -c Release -r win-x64`.
- Search engine build: `dotnet build SearchEngine/src/BrowserSearch.Api/BrowserSearch.Api.csproj`; tests: `dotnet test SearchEngine/tests/BrowserSearch.Tests/BrowserSearch.Tests.csproj`.
- Browser CI: `.github/workflows/build.yml`, Windows runner.
- SearchEngine CI: `.github/workflows/search-engine.yml`, Windows runner, triggers on `SearchEngine/**` changes.
- Agent sandbox is Linux: WinForms cannot be built there; the search backend can be built and tested.

## Traps

- `MainForm.cs` is one large class. Do not add search logic to it; only call the HTTP client and navigate.
- WinForms controls must not be touched from background threads. Network calls use `async`/`await`.
- Do not create a second `CoreWebView2Environment`.
- Tab removal order: remove from list and strip, then dispose view and button.
- SQLite: enable WAL and `foreign_keys`. One writer; parallel readers.
- Suspend/resume of tabs is best-effort; never suspend a tab that plays media.
- Do not put crawler startup into the browser `Program.cs`.

## History

| Date | Agent | Work |
| --- | --- | --- |
| 2026-12-11 | ChatGPT | neutral naming, custom chrome, tab strip, self-contained publish, CI artifact, temporary DuckDuckGo fallback |
| 2026-12-11 | Freebuff | audit, architecture proposal, `docs/ARCHITECTURE.md`, `NOTES/`, merge with main, stage C (crawler, indexer, storage, 29 tests) |
| 2026-12-11 | Freebuff | stage D: search, BM25F, BK-tree typos, HTML page, API, admin token, 58 tests, `docs/API.md`, SearchEngine CI |
