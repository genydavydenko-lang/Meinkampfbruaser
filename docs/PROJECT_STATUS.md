# Project status

Updated: 2026-12-11, Freebuff.

## Baseline

- Windows desktop application, C# WinForms shell.
- Microsoft Edge WebView2 Runtime provides the Chromium engine.
- .NET 10 Windows target, x64 self-contained publish.
- One shared WebView2 Environment and user-data profile.
- Each open tab owns a WebView2 control.
- Smart Sleep (suspending inactive tabs) is **not implemented**. The tab suspension code was removed in `5a5c325` and is absent from the current tree. It needs its own stage and a real Windows test.

## Implemented

- Custom frameless browser window chrome with integrated top tab strip and separate address/navigation row.
- Compact hover-responsive tab buttons with page title, favicon where the site exposes one, and close-on-click behavior.
- Create tab, close active tab, close all tabs; Ctrl+L, Ctrl+T, Ctrl+W.
- Local custom new-tab start page.
- URL navigation, back, forward, reload.
- Text search goes to the local backend on `127.0.0.1:5180`. It searches the local index first and uses Yandex Search as a web fallback only when the local index has no matches.
- CI publishes a self-contained ZIP artifact `browser-win-x64` after a successful main-branch build. WebView2 Evergreen Runtime stays an external prerequisite.

## Search backend

- Stage A (audit) and stage B (architecture) are done and approved by the owner.
- Architecture proposal: `docs/ARCHITECTURE.md`.
- Stage C (crawler, indexer, SQLite storage, tests) is **done** on branch `freebuff/91802d4502b2341bd93d5b86`.
- Stage D (Search API, BM25F, typo fix, HTML results page) is **done** on the same branch. The backend runs on its own; since stage E the browser uses only this backend.
- Stage E (browser integration, error page, `NewWindowRequested`, backend launch and shutdown) is **done** on the same branch.
- Stage F (full audit of the current version) is **done**: see the stage F section below.

### Stage F result

Audit of `c732214` on branch `freebuff/91802d4502b2341bd93d5b86`. No new features were added in the correction commit that follows it.

Audit findings:

- No external search provider is embedded in the browser chrome. Yandex fallback is implemented inside the local search backend (`SearchEngine/src/BrowserSearch.Api/WebFallbackSearch.cs`).
- No admin token is used or shown by the browser.
- The browser has no automated tests; only the backend has them (58).
- The start page sent its query through the unregistered scheme `browser-search://`, which WebView2 does not guarantee to raise in `NavigationStarting`.

Corrections in this stage:

| File | Change |
| --- | --- |
| `MainForm.cs` | start page sends the query with `window.chrome.webview.postMessage` and the tab handles `WebMessageReceived`; only `about:` pages are accepted, the `browser-search://` route is gone |
| `MainForm.cs` | «Подготавливаем локальный поиск…» page shows if the backend is not ready in 400 ms |
| `MainForm.cs` | `NewWindowRequested` sets `Handled` only for http/https, so `mailto:` keeps working |
| `Search/SearchPages.cs` | new preparing page; retry button uses `postMessage` instead of the custom scheme |
| `SearchEngine/src/BrowserSearch.Api/BrowserSearch.Api.csproj` | publish drops `*.pdb`, `web.config` and `*.staticwebassets.endpoints.json` |
| `README.md`, this file | Outdated DuckDuckGo references removed; Smart Sleep remains absent. |

Smart Sleep is not part of this stage. The function is absent and needs a separate stage with a real Windows test.

### Stage E result

Browser files changed:

| File | Change |
| --- | --- |
| `Search/SearchBackend.cs` | finds `browsersearch-api.exe` (packaged `search\` folder, next to `Browser.exe`, build output, or `BROWSERSEARCH_API_PATH`), starts it on demand, probes `/api/stats`, blocks a second instance, stops only the process it started |
| `Search/SearchPages.cs` | internal error page: backend missing, port 5180 busy, backend did not start; retry link, recent backend output |
| `MainForm.cs` | address bar resolves URL vs query, start page queries the local backend, `NewWindowRequested` opens an app tab, backend stops on `FormClosed`, favicon call fixed |
| `NeonBrowser.csproj` | excludes `SearchEngine/**` from the browser build |

The backend starts only on the first search request. Port conflicts and a missing backend show the internal page. No crawler call was added to the browser.

Verified on 2026-12-11 in the Linux sandbox (browser itself cannot run here):

- `dotnet build NeonBrowser.csproj -c Release -p:EnableWindowsTargeting=true`: succeeded.
- `dotnet test` for the backend: 58 passed, 0 failed.
- Fresh empty database: `/api/stats` answered 1.6 s after start; `/search?q=test` returned the page with «Найдено документов: 0».
- Self-contained backend publish for `win-x64`: one file `browsersearch-api.exe`, 108 MB on disk, 45 MB inside a ZIP. Framework-dependent publish: 4.3 MB folder, 1.9 MB ZIP, but it needs the .NET 10 Runtime on the user machine.

Not verified yet: the browser behaviour on Windows (backend start from the app, error page, retry, shutdown, port conflict). The branch CI workflow `browser-check.yml` builds and packages the browser and uploads `browser-win-x64-branch` for that test.

Two old problems were found and fixed while building: the browser project compiled `SearchEngine/**/*.cs` into itself, and `MainForm.cs` called `GetFaviconAsync()` without the format argument that WebView2 1.0.4370.26 requires. The browser code did not compile before these two fixes.

### Stage C result

Projects under `SearchEngine/`:

| Project | Content |
| --- | --- |
| `BrowserSearch.Core` | policy, models, URL tools |
| `BrowserSearch.Storage` | SQLite schema, queue, documents, postings, history |
| `BrowserSearch.Crawl` | robots.txt, sitemap, HTTP fetcher, crawler, seeder |
| `BrowserSearch.Index` | text extraction, normalization, tokenizer, language, SimHash, index writing |
| `BrowserSearch.Cli` | `seed`, `crawl`, `stats`, `sites` |
| `BrowserSearch.Tests` | 29 xUnit tests |

Owner limits are implemented: 2000 documents, 2 concurrent downloads, 1 request per second per host, depth 2, robots.txt checked before every fetch.

Verified on 2026-12-11:

- `dotnet test`: 29 passed, 0 failed.
- Live crawl of `www.w3.org` (depth 1, max 4 documents): 4 fetched, 4 indexed, 1032 terms, 0 failed. Fetches were about one second apart, so the host delay works.
- Database is created in `%LOCALAPPDATA%\BrowserSearch\search.db`; `BROWSERSEARCH_DB` and `--db` override it.

Known stage C limits:

- Duplicate detection is exact SHA-256 plus SimHash over 16-bit buckets; it is not checked against very large indexes yet.
- Sitemap seeding is limited to 5 sitemaps and 200 URLs per site.
- Site-specific limits in the `sites` table are stored but the crawler uses the run policy.
- No scheduling of re-crawls yet; `next_check_at` is stored for stage D.

### Stage D result

New projects under `SearchEngine/`:

| Project | Content |
| --- | --- |
| `BrowserSearch.Search` | query parsing, BM25F, BK-tree typo correction, snippets, `SearchService` |
| `BrowserSearch.Api` | ASP.NET Core minimal API, HTML results page, admin API |

Endpoints: `/api/search`, `/search`, `/api/stats`, `/api/admin/sites` (GET, POST, DELETE), `/api/admin/queue`. Admin calls need `X-Admin-Token` from `BROWSERSEARCH_ADMIN_TOKEN`; without a token they answer 401. The service refuses to start when the URL is not loopback. Contract and formula: `docs/API.md`.

Owner limits are kept: the API does not start a crawl, so no network traffic starts on its own. Crawling stays in the CLI.

Verified on 2026-12-11:

- `dotnet test`: 58 passed, 0 failed (29 stage C + 29 stage D).
- Live run: 6 pages of `www.w3.org` indexed, API started on `http://127.0.0.1:5180`.
  - `q=html`: 1 result in 51 ms.
  - `q=standards`: 5 results.
  - `q=accesibility`: corrected to `accessibility`, 3 results.
  - `q=` → 400, `lang=de` → 400, admin without token → 401, unknown path → 404.
  - `BROWSERSEARCH_URL=http://0.0.0.0:5199` → startup refused.
- Windows cross-publish `-r win-x64` succeeded (`browsersearch-api.exe`, `e_sqlite3.dll`).

Known stage D limits:

- An empty index returns zero results; the index is filled only by the CLI.
- Stored text is normalized to lower case, so snippets are lower case.
- At most 1000 ranked documents per query.
- The HTML page and API are not tested in the Linux sandbox on Windows; the Windows CI workflow was added but its run result is not confirmed from this sandbox.
- The BK-tree is rebuilt when the term count changes or after 5 minutes.

### Audit of external search usage

Audit was done on main at commit `7af1157` (`ci: add Windows build verification`), then re-checked after merging main at `3c5d3e6` (`Refine tab strip ordering and active tab styling`). There the browser code is different: Google is gone, DuckDuckGo replaced it.

| Where | What | Status |
| --- | --- | --- |
| `MainForm.cs:169` | internal `browser-search://query/` route → `html.duckduckgo.com` | removed at stage E |
| `MainForm.cs:287` | address bar text → `html.duckduckgo.com` | removed at stage E |
| `README.md:32` | text says temporary search uses DuckDuckGo | updated at stage E |
| `docs/PROJECT_STATUS.md` | this file, same fallback note | update at stage E |

Google, Bing, Brave and SearXNG are not used in the browser code on main.

## Build and distribution

- GitHub Actions workflow: `.github/workflows/build.yml`.
- On a successful main-branch build the workflow publishes a self-contained Windows x64 app, publishes the search backend into `search\` inside the package, and uploads `browser-win-x64.zip` as artifact `browser-win-x64`.
- `.github/workflows/browser-check.yml` builds the browser, runs the backend tests and uploads `browser-win-x64-branch` for branch testing. It does not publish a release.
- Artifact retention: 14 days. Download from Actions → successful run → Artifacts.
- The ZIP is a self-contained test build, not a signed installer. It includes the .NET runtime but still requires WebView2 Runtime.

## Known issues / risks

- No automated UI tests exist.
- Smart Sleep (suspending inactive tabs) is not implemented. All tabs run at the same time. Do not claim it exists or that it is media-safe.
- Site Pool, live page previews and Unified View are not implemented.
- No custom domain reputation/security layer is implemented. Keep WebView2 security checks enabled.
- `NewWindowRequested` opens http/https links in an app tab; other schemes are left to the system.
- Inactive tabs are never suspended, so many open tabs keep their full memory and CPU cost.
- Navigation buttons refresh on `NavigationCompleted` only; SPA route changes may leave them stale.
- The search backend ships with an empty index; first results appear only after a crawl.
- The search API has no crawl trigger; a user must run the CLI to add documents.
- The browser behaviour of stage E is not verified on Windows yet, and the `browser-check.yml` result is not confirmed from the sandbox.
- The package grows by about 45 MB (compressed) because the backend is self-contained. Alternatives are listed in the next-steps section.
- Search results were checked on a 6-document index only; behaviour on 100k+ documents is unmeasured.

## Next steps

1. Owner test of stage E on Windows from `browser-win-x64-branch`.
2. Owner decision on backend publication size:
   - now: self-contained single file, 45 MB compressed in the ZIP, no .NET Runtime needed;
   - small: framework-dependent, 1.9 MB compressed, but the user must install the .NET 10 Runtime;
   - middle: trimmed self-contained, about 30 MB expected, but trimming ASP.NET Core + reflection JSON is risky and untested.
3. Stage F remaining: confirm the new `browser-check.yml` run on GitHub Actions, decide whether the 12 start sites are crawled for a first real index.


## Independent diagnostics logger

A process-wide logger is initialized before WinForms startup. It writes one UTF-8 log per browser process to `%LOCALAPPDATA%\\Browser\\Logs\\`, with a fallback under `%TEMP%\\Browser\\Logs\\`. It records managed unhandled exceptions, UI-thread and unobserved-task exceptions, WebView2 process/navigation failures, tab lifecycle, and search-backend process output/exit. It intentionally avoids search terms and full URL query strings. The user can open the log folder with Ctrl+Shift+L. See `docs/DIAGNOSTICS.md`. This is not a native memory-dump collector and cannot guarantee a final entry after power loss, forced termination, or OS/native crashes.


## Web fallback provider

- The local SQLite index is always queried first.
- Only when the local index returns zero results, the backend requests Yandex Search HTML and extracts up to 10 organic links.
- The browser address bar continues to show the local backend URL; the search provider is not opened as a separate browser tab.
- The query is sent to Yandex in that fallback case, so it is not private/local-only. This behaviour requires internet access and may be affected by Yandex anti-bot or markup changes.
- DuckDuckGo is no longer used.
