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
- Stage C (crawler, indexer, SQLite storage, tests) is in progress on branch `freebuff/91802d4502b2341bd93d5b86`.
- Stage D (Search API, BM25F, typo fix, HTML results page), stage E (browser integration) and stage F (tests, docs, CI) are not started.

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

## Next steps

1. Stage C: SQLite storage, crawler (robots.txt, sitemap, delays, limits), indexer, xUnit tests. No browser changes.
2. Stage D: Search API, BM25F ranking, typo correction, HTML results page.
3. Stage E: replace DuckDuckGo with the local Search API, add the error page.
4. Stage F: tests in CI, `docs/API.md`, run instructions.
