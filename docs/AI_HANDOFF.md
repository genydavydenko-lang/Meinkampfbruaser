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
- Search backend: none yet. Architecture approved, stage C in progress.

## Audit baseline

- Audit commit: `7af11575bc461323e984e372de1c1ffe4eb97163` on `main`, branch `freebuff/91802d4502b2341bd93d5b86`.
- Main later moved to `3c5d3e6` (`Refine tab strip ordering and active tab styling`), where Google was replaced by DuckDuckGo. Both findings are correct for their own commit.
- Always state the commit SHA when you report an audit. The branch moves.

## Search engine plan

| Stage | Scope | State |
| --- | --- | --- |
| A | repository audit | done |
| B | architecture | done, approved |
| C | storage, crawler, indexer, tests | in progress |
| D | Search API, BM25F, typos, HTML page | not started |
| E | browser integration, remove DuckDuckGo | not started |
| F | tests, docs, CI | not started |

Owner decisions:

- Backend runs locally on the user machine, loopback only, started on demand and stopped with the browser.
- SQLite file lives in `%LOCALAPPDATA%\BrowserSearch`, not next to the executable.
- Start sites (12): `ru.wikipedia.org`, `en.wikipedia.org`, `developer.mozilla.org`, `learn.microsoft.com`, `docs.python.org`, `docs.github.com`, `www.rfc-editor.org`, `www.w3.org`, `www.loc.gov`, `www.gutenberg.org`, `archive.org`, `www.nasa.gov`.
- First run limits: 2000 documents total, 2 concurrent downloads, at most 1 request per second per host, crawl depth 2.
- robots.txt is checked for every URL before fetching.

## Technical context

- Browser build: `build.bat` or `dotnet publish NeonBrowser.csproj -c Release -r win-x64`.
- Search engine build: `SearchEngine/BrowserSearch.sln` (`dotnet build`, `dotnet test`).
- Browser CI: `.github/workflows/build.yml`, Windows runner.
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
| 2026-12-11 | Freebuff | audit, architecture proposal, `docs/ARCHITECTURE.md`, `NOTES/`, merge with main, stage C |
