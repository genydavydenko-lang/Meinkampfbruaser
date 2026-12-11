# Project status

Updated: 2026-12-11, Freebuff.

## Baseline

- Windows desktop application, C# WinForms shell.
- Microsoft Edge WebView2 Runtime provides the Chromium engine.
- .NET 10 Windows target, x64 self-contained publish.
- One shared WebView2 Environment and user-data profile.
- Each open tab owns a WebView2 control.
- Inactive-tab suspension is best-effort and not media-aware.

## Implemented

- Custom frameless browser window chrome with integrated top tab strip and separate address/navigation row.
- Compact hover-responsive tab buttons with page title, favicon where the site exposes one, and close-on-click behavior.
- Create tab, close active tab, close all tabs; Ctrl+L, Ctrl+T, Ctrl+W.
- Local custom new-tab start page.
- URL navigation, back, forward, reload.
- Text search currently routes to DuckDuckGo (`html.duckduckgo.com`) as a temporary external fallback. This is NOT a project-owned search engine and must be removed at stage E.
- CI publishes a self-contained ZIP artifact `browser-win-x64` after a successful main-branch build. WebView2 Evergreen Runtime stays an external prerequisite.

## Search backend

- Stage A (audit) and stage B (architecture) are done and approved by the owner.
- Architecture proposal: `docs/ARCHITECTURE.md`.
- Stage C (crawler, indexer, SQLite storage, tests) is **done** on branch `freebuff/91802d4502b2341bd93d5b86`.
- Stage D (Search API, BM25F, typo fix, HTML results page) is **done** on the same branch. Backend runs on its own; the browser still uses DuckDuckGo.
- Stage E (browser integration) and the remaining parts of stage F (full run instructions) are not started. The SearchEngine CI workflow exists.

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
| `MainForm.cs:169` | internal `browser-search://query/` route → `html.duckduckgo.com` | replace at stage E |
| `MainForm.cs:287` | address bar text → `html.duckduckgo.com` | replace at stage E |
| `README.md:32` | text says temporary search uses DuckDuckGo | update at stage E |
| `docs/PROJECT_STATUS.md` | this file, same fallback note | update at stage E |

Google, Bing, Brave and SearXNG are not used in the browser code on main.

## Build and distribution

- GitHub Actions workflow: `.github/workflows/build.yml`.
- On a successful main-branch build the workflow publishes a self-contained Windows x64 app and uploads `browser-win-x64.zip` as artifact `browser-win-x64`.
- Artifact retention: 14 days. Download from Actions → successful run → Artifacts.
- The ZIP is a self-contained test build, not a signed installer. It includes the .NET runtime but still requires WebView2 Runtime.

## Known issues / risks

- No automated UI tests exist.
- Tab suspension is not media-aware. Background audio/video may be interrupted; do not claim Smart Sleep is media-safe.
- Site Pool, live page previews and Unified View are not implemented.
- No custom domain reputation/security layer is implemented. Keep WebView2 security checks enabled.
- `NewWindowRequested` is not handled: `target=_blank` links do not open an app tab.
- Navigation buttons refresh on `NavigationCompleted` only; SPA route changes may leave them stale.
- The search backend will ship with an empty index; first results appear only after a crawl.
- The search API has no crawl trigger; a user must run the CLI to add documents.
- Search results were checked on a 6-document index only; behaviour on 100k+ documents is unmeasured.

## Next steps

1. Stage E: replace DuckDuckGo with the local Search API, add the error page, handle `NewWindowRequested`. No crawler inside the browser.
2. Stage F: confirm the `search-engine.yml` run on GitHub Actions, add full run instructions to `README.md`, publish the API in the browser release if the owner agrees.
3. Owner decision needed: whether the browser starts the backend on demand, or the user starts it.
