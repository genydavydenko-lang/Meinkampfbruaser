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

- Use PacketStauzer as the product name in the GUI. Do not reintroduce temporary NEON or generic placeholder branding.
- Preserve the C# WinForms + WebView2 baseline unless the owner explicitly approves an architecture change.
- Internet search must go to Yandex when Yandex is selected. Never replace it with the local backend and never use another external engine without owner approval. The local index is a separate mode that the user must select.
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
- Text search goes to Yandex by default (`https://yandex.ru/search/?text=…`). The local backend on `127.0.0.1:5180` is used only when the user selects the local index. The browser starts `search\browsersearch-api.exe` on the first local query and stops it on exit.
- Best-effort inactive-tab suspension; not media-aware.
- Search backend: stages C and D are done. The API serves the local index on `127.0.0.1:5180`; the browser uses it only in the explicit local-index mode.
- Stage C1 features are on `main`: settings window with themes and DoH, tab session restore (`Session/SessionStore.cs`), downloads page and history (`Downloads/*`, Ctrl+J).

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

## Technical context

- Browser build: `build.bat` or `dotnet publish NeonBrowser.csproj -c Release -r win-x64`.
- Search engine build: `dotnet build SearchEngine/src/BrowserSearch.Api/BrowserSearch.Api.csproj`; tests: `dotnet test SearchEngine/tests/BrowserSearch.Tests/BrowserSearch.Tests.csproj`.
- Browser CI: `.github/workflows/build.yml` (main, with release) and `.github/workflows/browser-check.yml` (branch check, no release), Windows runners.
- SearchEngine CI: `.github/workflows/search-engine.yml`, Windows runner, triggers on `SearchEngine/**` changes.
- Agent sandbox is Linux: WinForms cannot be built there; the search backend can be built and tested.

## Traps

- `MainForm.cs` is one large class. Do not add search logic to it; only call the HTTP client and navigate.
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


## Stage G — glass UI theme and chrome follow-up (ChatGPT, 2026-12-14)

- Commit `b4a81df`: tracks the internal start page with `BrowserTab.IsStartPage`, applies light/dark theme changes to the live WebView2 document through `ExecuteScriptAsync` instead of reloading the page, and refines toolbar/tab control sizing and glass surfaces.
- Commit `26e0b8f`: updates the home-button path to the new `ShowStartPage(BrowserTab, CoreWebView2)` signature and keeps the root color scheme theme-aware.
- `NOTES/GROK.md` contains a specific request for Grok to generate transparent PNG assets under `Assets/Brand/` and `Assets/Icons/{Light,Dark}/`. Grok must commit the actual images; do not claim they exist until visible in the repository.
- Current UI image assets are not yet wired into controls. Existing glyphs remain fallback until the assets are generated and a follow-up integration commit is made.
- Required next checks: Windows browser build, manual light → dark → light switch on the start page, verify normal websites are not recolored, inspect tabs/toolbar hover and disabled states. The agent environment cannot run WinForms interactively.


## Stage H — settings refresh and quiet start page (ChatGPT, 2026-12-14)

- Browser project version bumped to `0.1.1`.
- `SettingsForm.cs`: wider settings layout, improved sidebar/card spacing, larger action controls, and owner-drawn themed combo-box items so dropdowns follow the active light/dark palette.
- `MainForm.cs`: removed the three inert start-page shortcut tiles (they had no actions), removed pointer-following parallax and unnecessary focus/hover motion. The search field remains functional; browser tabs remain clickable and close from their trailing area.
- No browser navigation, local-search, DNS, or persistence behavior was intentionally changed.
- CI/manual verification is still required. Do not describe the Windows build or interactive appearance as verified until the new Actions runs complete and the app is checked on Windows.

## PacketStauzer 0.2.0 — Plan A

- Product-facing window title and app mark now use PacketStauzer.
- Settings brand and About page use PacketStauzer.
- Settings surface was flattened: cards use a quiet solid surface without visible nested outlines; navigation buttons use subdued selected/idle fills and fit the sidebar width.
- Settings minimum size was raised to preserve the appearance layout; DNS, protocol and theme controls remain intact.
- Project version metadata is 0.2.0.
- MainForm.cs, SettingsForm.cs, NeonBrowser.csproj and README.md were updated.
- Windows build and browser-check workflows were triggered. Do not mark the stage verified until both complete successfully and the Windows app is tested.
- Plan A visual integration is now implemented in `MainForm.cs`, `SettingsForm.cs`, `IconAssets.cs` and `NeonBrowser.csproj` (see the Stage A implementation note below).

## Stage A implementation — PacketStauzer visual baseline (ChatGPT, 2026-12-14)

- The transparent PNG pack is present in `Assets/Brand/app-logo.png` and `Assets/Icons/{Light,Dark}/` (25 files total).
- `IconAssets.cs` loads and caches the theme-matched toolbar and window-control images. `NeonBrowser.csproj` copies the PNG assets beside the application output.
- `MainForm.cs` uses the real logo in the browser chrome and start page, replaces temporary navigation/window glyphs with the supplied icons, and updates the maximize/restore icon with the window state.
- Fixed start-page state tracking: WebView2 `about:blank` navigation from `NavigateToString` is kept classified as the internal start page. The address bar remains empty for it, and live theme changes are applied to the already-open start page after navigation completion and when the theme changes.
- `SettingsForm.cs` receives a more compact layout: narrower sidebar, reduced padding and footer height, tighter navigation and action buttons, and cards sized to fit the minimum window width. Theme, DNS-over-HTTPS and protocol settings are retained.
- Windows build and browser-check workflows were triggered after these changes. Their final results are not yet confirmed; do not describe the stage as CI-verified until both are green. WinForms still needs a manual Windows visual check.

## Stage C1A — toolbar, tabs, dialogs, live theme preview (Freebuff, 2026-12-14)

- Toolbar order is now Back, Forward, Home, Settings, address field, Downloads. Reload moved inside the address capsule, so the requested order stays exact.
- `MainForm.cs` no longer paints the bars with gradients. Both bars use one solid colour per theme, so rounding a child button can not leave a colour seam or a rectangle.
- `AddressField` (`ModernControls.cs`) paints a rounded capsule with border and focus accent. The text box sits inside it, so the corners are clean.
- `GlassButton` (`SettingsForm.cs`) now has hover, pressed, disabled and focus states, and clears its background with the parent colour. No flat strips or pixel edges.
- Tabs: `LayoutTabs` / `AnimateTabs` shrink tabs in steps — full title, first word, icon only — with a 16 ms timer. `TabMinWidth` 40, `TabMaxWidth` 176. Tab controls (`+`, close all) were moved out of the tab strip into `_tabActions`, so they never shrink.
- Tab drag: `DragTabTo` reorders `_tabs`. A drag suppresses the click, and the close area is ignored on narrow tabs. Stage C2.1 replaced this with the eased strip described below.
- Close all now uses `ConfirmDialog` (new file, themed, Escape/Enter, draggable card).
- Window chrome: `OnResize` calls `SyncWindowChrome`, so the maximize/restore icon follows the real `WindowState` after a system restore. `BeginWindowDrag` restores a maximized window under the pointer before the native move starts. Snap Layouts are still a C2 task.
- Downloads page uses `ThemePalette.FromPalette`, so it reads the same `GlassPalette` as the window. `ApplyTheme` re-renders an open downloads tab, and the hard-coded red/green values were replaced by theme tokens.
- `ThemePreview` (new file) paints a miniature window instead of nesting `GlassCard` controls. This removes the dark corner artefacts.
- Project version is 0.2.1. `dotnet build -c Release -p:EnableWindowsTargeting=true` passes with 0 errors. WinForms was not run on Windows: the toolbar, drag, window state and preview are built, not visually verified. Do not call them verified until the owner checks them on Windows 11.

## Stage C2 — versions, chrome clean-up, window sizing, start page (Freebuff, 2026-12-14)

- Version is 0.3.0. `NeonBrowser.csproj` writes `VERSION.txt` on every build and every publish: version, UTC build time, short commit, build type. `AppInfo.cs` reads the file; the settings sidebar shows version and build date, and the window title carries the version.
- CI packages `browser-win-x64-<version>.zip`, also overwrites `browser-win-x64.zip`, and stops with an error if `VERSION.txt` is missing.
- All buttons use one `GlassButton` in `ModernControls.cs`. It fills with a single solid colour (no vertical gradient, no gloss line), so the stripes on the top edge of small buttons are gone. Hover and press fade with a 16 ms timer. `WindowChromeButton` and `TabAddButton` derive from it and keep no plate at rest.
- The `+` button is a child of `_tabStrip`, not of `_tabActions`. `MoveAddButtonLast` keeps it after the last tab. `UpdateTabTargets` subtracts its slot, so tabs and `+` never overlap.
- `_toolbarReserve` is a 138 px right-docked empty panel in the address bar (three window buttons wide). Nothing is placed inside it.
- Window sizing: `CreateParams` adds `WS_THICKFRAME | WS_MAXIMIZEBOX | WS_MINIMIZEBOX`, `WM_NCCALCSIZE` returns an empty non-client area, and `WM_GETMINMAXINFO` clamps a maximized window to the monitor work area. `GlassTheme.SetRoundedCorners` turns DWM rounding off when maximized. Native Snap Layouts are still not wired: the caption buttons are WinForms controls, so Windows does not get `HTMAXBUTTON` for them.
- Settings: the About page and its nav item are removed. Save and Cancel are `GlassButton`s. DNS over HTTPS has a `ToggleSwitch`, the custom URL field enables only for "Свой сервер", and `CheckConnectionAsync` sends a real DNS question to the chosen resolver. The "Пароли и ключи" page is a placeholder and stores nothing.
- Start page: `main` is shifted up by `translateY(-7vh)`. Quick-access tiles come from `LoadQuickLinks` / `SaveQuickLinks` (`%LOCALAPPDATA%\Browser\quicklinks.json`). Drag reorder uses a FLIP animation with the Web Animations API, and the page posts the new order to the host.
- `dotnet build -c Release` passes with 0 errors. WinForms and the new page were not run on Windows. Do not call the visual result verified until the owner checks it.

## Stage C2.1 — Liquid Glass, stable start page, animated tabs (Freebuff, 2026-12-14)

- Version is 0.4.0.
- Start-page shift: the page used `translateY(-7vh)` on top of `place-items:center`, and the `autofocus` input made WebView2 scroll the field into view when a tab was shown again. Both are gone. The body is a grid with fixed rows (`minmax(16px,1fr) auto minmax(52px,1.35fr)`), `main` sits in row 2, `html,body` have `overflow:hidden`, the field takes focus with `preventScroll`, and a scroll guard keeps the offset at zero. `main` is still above the centre, without viewport units.
- Liquid Glass: two fixed layers (`.glow`, `.wake`) follow the pointer with different easing in one `requestAnimationFrame` loop that stops when idle. The loop runs only while the pointer moves or the glow fades. Clicks add a `.ripple` element that expands and fades by CSS animation and removes itself on `animationend`; at most 16 are kept. The layers are `pointer-events:none`, so tiles and the search field keep working. Colours come from the `data-theme` variables (`--glow-a`, `--glow-b`, `--ripple`), so a theme change needs no page reload. `prefers-reduced-motion` hides the effects.
- Tab strip: `_tabStrip` is a plain `Panel` now, not a `FlowLayoutPanel`. `UpdateTabTargets` computes a slot for every tab, `AnimateTabs` eases bounds and opacity toward it with the 16 ms timer, and the timer stops when nothing moves. Opening, closing, reordering and resizing use the same path.
- New tab: bounds start at zero width and fade in; closing tab: it shrinks at its own left edge and fades, then `FinishClosingTab` disposes it.
- Drag: `StartTabDrag` lifts the tab (shadow, raised paint, brought to front); `DragTabTo` swaps the order at the nearest tab centre and lets the others slide; `EndTabDrag` returns it. `Detached` adds an accent outline when the pointer leaves the strip. One window only: a detached tab returns to the strip, so the WebView2 and its page state are kept. Real tab moving between windows is not implemented.
- Tab width: the right 6 px of a tab resize it (`IsResizeEdge`, `Cursors.SizeWE`, `ResizeTab`). Width is stored in `BrowserTabButton.WidthOverride`, clipped to 72–320 px and to the free room in the strip, so tabs can not overlap.
- Verified in a browser only for the start page (layout, glow, ripple, both themes, resize). WinForms (tab drag, resize, opening/closing) is compiled, not run on Windows.
- `dotnet build -c Release -p:EnableWindowsTargeting=true` passes with 0 errors.

## Stage C2.2 addendum — fluid background rework (Freebuff, 2026-12-14)

- Version is 0.4.1.
- The Liquid Glass effect is a single full-page canvas (`#fluid`, `z-index:1`, `pointer-events:none`, `main` stays `z-index:3`). All painting runs in one `requestAnimationFrame` loop that stops when the pointer rests and the waves are gone; `visibilitychange` stops it too.
- Body: a damped spring (`k = 26`, `c = 8.6`) chases the pointer, so it lags, keeps momentum and settles after a stop. Speed sets stretch (up to 0.38 along the move) and the heading sets a smoothed rotation angle. Four soft radial lobes on an irregular sine contour form the shape; they are offset from the centre, so it is never a plain oval. There is no CSS wobble and no constant rotation.
- Trail: the last 20 pointer samples live for 850 ms; each is drawn as a soft dot whose radius and alpha follow the sample speed. The dots go out with the age, so the trace bends with the path and dissolves.
- Waves: every 380 ms of movement (and on each left click) a cluster of three fronts is queued at the body, with delays 0 / 180 / 380 ms. Tiers differ in speed (400 / 290 / 210 px/s), alpha (0.78 / 0.58 / 0.44), spread (0.60 / 0.80 / 1.02 of the screen diagonal) and ellipse ratio/rotation, so fronts reach the page edges. Each front is a radial gradient band on an irregular contour and fades out as it grows. At most 16 waves exist; a new one is skipped when the cap is reached (no abrupt removal). When a front meets an edge it sends one mirrored, weaker front back (tiers 0–1 only).
- Colours and strength come from the existing CSS variables; their own alpha is ignored and `--glow-strength` sets the weight, so both themes use one code path. `prefers-reduced-motion` hides the canvas.
- Verified in a browser: layers 0/1/3, canvas does not take hits (`elementFromPoint` gives `q` and `.dot`), slow sweep, fast swipe, click cluster, leave/return (alpha 1 → 0.02 → 0.51), idle → waves 0 and loop stopped, live theme switch, resize to 900×600, no console errors. WinForms side is unchanged in this addendum and still needs a Windows run.
## Stage C2.2 — background liquid glass, stable tab drag, HTTPS security (Freebuff, 2026-12-14)

- Version is 0.4.0.
- Start-page layering was the cause of the waves covering the plates. `main` was `z-index:2` and `.ripples` was `z-index:3`, so a wave painted over the search plate and the tiles. The order is now `.ambient` 0, `.liquid` 1, `.ripples` 2, `main` 3. The effects are background only; the glass plates still use `backdrop-filter`, so the colour is seen through them, not over them.
- Liquid motion: `.glow` and `.wake` are still two layers, but each body holds three offset radial light cores. The step loop turns the smoothed pointer velocity into an angle and a non-uniform scale, so the body stretches along the movement and thins across it instead of staying a circle. Velocity is a damped spring (inertia), the trail layer follows at 0.07, and a CSS `wobble` animation on `.blob-wrap` keeps the light alive while the pointer stands still. The wobble runs only while `body.liquid-on` is set (pointer inside) and is turned off by `prefers-reduced-motion`.
- Waves: `.ripple` has no border and no ring. It is a blurred, irregular `border-radius` body with two colour stops whose keyframes morph the radius and rotate it while it expands. At most 12 exist; each removes itself on `animationend`.
- Tab drag jitter had one cause: `DragTabTo` reordered `_tabs` from the *animated* `Left` of the neighbours. Moving the order moved the animation, which moved the order again, so the two tabs swapped back and forth. The order is now frozen for the whole drag. `StartTabDrag` stores the slot right edges in `_dragSlots`; `UpdateDragInsert` picks the insert place from those frozen edges with an 8 px margin (`DragSwapMargin`), and `UpdateTabTargets` takes the dragged tab out of the row and opens one gap at `_dragInsert`. `EndTabDrag` commits the order once. The dragged tab uses `FollowSpeed` 0.55 while the others keep 0.28.
- Black corners under a dragged tab: the shadow was three stacked translucent rounded rectangles offset by a few pixels, which stacked to a dark band at the bottom corners. It is one `PathGradientBrush` that fades to fully transparent at the edge. `StyleTab` no longer writes the tab fill into the button `BackColor` (it stays the strip colour, so no dark erase colour can show), and `_tabStrip` is a `BufferedPanel` that always paints its own surface.
- HTTPS: nothing in the browser turned certificate checking off, but nothing reported it either. `CoreWebView2.ServerCertificateErrorDetected` is now handled: the page is cancelled by default, the error text goes into the tab state, and the badge turns red. `UpdateSecurityForUrl` sets the state from the scheme the engine reports, so plain http is never shown as protected. The badge (`SecurityBadge` in `ModernControls.cs`) is docked left inside `_addressFrame`; a click opens `SecurityInfoDialog` (`ConfirmDialog.cs`). "Всё равно перейти" adds the host to `_allowedCertificateHosts` for this session only and reloads the page; the next certificate error still comes to the handler. Typed addresses without a scheme are tried over https first and get exactly one http fallback on a connection failure (`FallbackHttpsUrl` / `FallbackHttpUrl`, matched with `SameUrl`).
- Verified: the start page in a browser (layer order, layout at 1280×720 → 900×600 → 1280×720, glow transform with non-uniform scale, wave creation and removal, both themes, screenshots). The drag insert/layout/drop maths was run as a model of `UpdateTabTargets`/`UpdateDragInsert`/`EndTabDrag`. WinForms drag, paint and the whole HTTPS path need a Windows run: they are compiled, not executed.
- `dotnet build -c Release -p:EnableWindowsTargeting=true` passes with 0 errors.
