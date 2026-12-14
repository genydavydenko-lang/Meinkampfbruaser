# Project status

Updated: 2026-12-14, Freebuff. Stage C1 of the browser stage C plan is in progress: C1 is implemented, C2–C4 are not started.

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
- Text search goes to the project's own local backend on `127.0.0.1:5180`. No external search engine is used, not even as a fallback.
- Settings (Ctrl+,): dark and light themes with a live preview, DNS over HTTPS section.
- DNS over HTTPS for the Chromium engine: system DNS, Cloudflare, Google Public DNS, Quad9 or a custom endpoint, with a real RFC 8484 reachability test. Applied at the next browser start.
- Automatic tab session save and restore (addresses, order, active tab); atomic JSON write.
- Internal downloads page (Ctrl+J) fed by real WebView2 download events, with cancel, retry, open file, open folder, remove and persisted history.
- CI publishes a self-contained ZIP artifact `browser-win-x64` after a successful main-branch build. WebView2 Evergreen Runtime stays an external prerequisite.

## Search backend

- Stage A (audit) and stage B (architecture) are done and approved by the owner.
- Architecture proposal: `docs/ARCHITECTURE.md`.
- Stage C (crawler, indexer, SQLite storage, tests) is **done** on branch `freebuff/91802d4502b2341bd93d5b86`.
- Stage D (Search API, BM25F, typo fix, HTML results page) is **done** on the same branch. The backend runs on its own; since stage E the browser uses only this backend.
- Stage E (browser integration, error page, `NewWindowRequested`, backend launch and shutdown) is **done** on the same branch.
- Stage F (full audit of the current version) is **done**: see the stage F section below.

### Stage C1 result (browser)

Stage C1 was requested by the owner as a separate correction stage. Only C1 is in this branch; C2–C4 are not started. The project had no settings, theme preview, downloads or session code, so C1 created them instead of editing existing screens.

| File | Content |
| --- | --- |
| `Settings/AppSettings.cs` | JSON settings in `%LOCALAPPDATA%\Browser\settings.json`, atomic write, enum validation, DoH template rules |
| `Theming/ThemePalette.cs` | one color key set for the dark and light themes |
| `Theming/ThemePreviewControl.cs` | settings preview drawn with GDI+ anti-aliasing on an opaque parent background; no `Region`, no layered transparency |
| `Theming/TabButton.cs` | owner-drawn rounded tab with anti-aliased corners and double buffering |
| `Theming/Gfx.cs`, `Search/StartPage.cs` | rounded-path helper and theme-aware start page |
| `SettingsForm.cs` | theme cards, DoH provider/endpoint, reachability test, saved mode status, dark title bar |
| `Net/Doh.cs` | Chromium switches and a real DNS-over-HTTPS wire-query test |
| `Session/SessionStore.cs` | tab session file with crash-safe replace |
| `Downloads/DownloadManager.cs`, `Downloads/DownloadEntry.cs`, `Downloads/DownloadsPage.cs` | download tracking, history, retry, internal page with progress |
| `MainForm.cs` | theme switch, settings window, session restore, downloads tab and messages, downloads button, Ctrl+J and Ctrl+, |

The theme preview is new, so the reported black-corner defect could not be reproduced in this tree. The preview avoids the known causes: it does not use `Control.Region`, it does not compose a transparent child over a parent panel, it clears with the real parent color, and it draws arcs with `SmoothingMode.AntiAlias`. Tabs use the same approach instead of flat rectangular buttons.

Checks in the Linux sandbox on 2026-12-14:

- `dotnet build NeonBrowser.csproj -c Release -p:EnableWindowsTargeting=true` — succeeded.
- DoH test code (real network): Cloudflare, Google and Quad9 returned an A record for `example.com`; a closed port returned a connection error. Quad9 answers only over HTTP/2, so the test requests HTTP/2 with fallback to HTTP/1.1.
- Start page and downloads page generated for both themes; no unreplaced `__TOKEN__` remains; both inline scripts pass `node --check`; download list JSON serializes quotes safely.
- Settings save/load round-trip: theme, DoH mode and template survive; `http://` endpoint is rejected, `https://…{?dns}` is accepted.

Not verified: the WinForms windows, the theme preview image, the downloads page layout inside WebView2 and the actual browser DNS traffic. These need a Windows run. The Chromium DoH switches are not a public WebView2 API and Microsoft does not guarantee them across versions.

Stage C1 limits:

- DoH is applied only when the WebView2 environment is created, so a saved DNS change needs a browser restart. The app offers the restart.
- In `secure` mode there is no fallback to system DNS; an unreachable server blocks page loads. The DNS test checks the endpoint, not the resolver the browser process really used.
- No pinned tabs exist, so the session cannot restore them.
- Retry of a failed download uses a separate `HttpClient` request without WebView2 cookies or authorization; speed is not displayed.
- Theme change reloads internal pages. Search result pages keep their own `prefers-color-scheme` styling.
- The start page, downloads page and settings stayed in Russian because the rest of the UI is Russian; README is English.

### Stage F result

Audit of `c732214` on branch `freebuff/91802d4502b2341bd93d5b86`. No new features were added in the correction commit that follows it.

Audit findings:

- No external search engine is left in the browser code (`MainForm.cs`, `Program.cs`, `Search/*.cs`).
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
| `README.md`, this file | DuckDuckGo and Smart Sleep claims removed |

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
- Settings and theme preview are not tested on Windows. Theme preview geometry was not viewed.
- DoH is applied with Chromium switches and cannot be confirmed from inside the app; Windows testing is required.
- Downloads page actions (open/cancel/retry/remove) are not tested on Windows.
- Session restore opens every saved tab at once, up to 40, which can be slow and memory-heavy.
- Navigation buttons refresh on `NavigationCompleted` only; SPA route changes may leave them stale.
- The search backend ships with an empty index; first results appear only after a crawl.
- The search API has no crawl trigger; a user must run the CLI to add documents.
- The browser behaviour of stage E is not verified on Windows yet, and the `browser-check.yml` result is not confirmed from the sandbox.
- The package grows by about 45 MB (compressed) because the backend is self-contained. Alternatives are listed in the next-steps section.
- Search results were checked on a 6-document index only; behaviour on 100k+ documents is unmeasured.

## Next steps

1. Owner test of stage C1 on Windows: settings, both themes, DoH, session restore, downloads.
2. Owner decision: continue with C2 (Windows 11 snap layouts and Liquid Glass) only after C1 is accepted.

### Older next steps

1. Owner test of stage E on Windows from `browser-win-x64-branch`.
2. Owner decision on backend publication size:
   - now: self-contained single file, 45 MB compressed in the ZIP, no .NET Runtime needed;
   - small: framework-dependent, 1.9 MB compressed, but the user must install the .NET 10 Runtime;
   - middle: trimmed self-contained, about 30 MB expected, but trimming ASP.NET Core + reflection JSON is risky and untested.
3. Stage F remaining: confirm the new `browser-check.yml` run on GitHub Actions, decide whether the 12 start sites are crawled for a first real index.
