# AI handoff

Shared coordination file for all coding agents.

## Read first

1. `README.md`
2. `docs/PROJECT_STATUS.md`
3. This file

## Non-negotiable project rules

- Do not add a temporary product name or branding to the GUI. The product name is undecided.
- Preserve the C# WinForms + WebView2 baseline unless the owner explicitly approves an architecture change.
- Prefer small, reviewable commits.
- Inspect the latest file before editing it. Never overwrite another agent's newer work blindly.
- Never claim a build or feature works without CI or a reproducible test.
- Avoid background polling, telemetry, animations and optional services unless required.
- Do not disable browser security or GPU acceleration as a generic optimization.
- Keep user-facing instructions in README.md; keep technical status here and in PROJECT_STATUS.md.

## Current baseline

- Windows desktop browser prototype.
- C# WinForms + Microsoft Edge WebView2 Runtime (Chromium).
- .NET 10, x64; CI publish is self-contained so end users do not need to install .NET separately.
- Shared WebView2 Environment/profile.
- Basic navigation and tabs.
- Custom frameless window chrome, compact hover-responsive tab strip, separate address row, favicon/title tab labels, close active/all tabs.
- Local custom new-tab page.
- Text search currently routes to DuckDuckGo as a temporary non-Google fallback; this is NOT a project-owned search engine.
- Best-effort inactive-tab suspension.
- CI is configured to publish a self-contained ZIP artifact named `browser-win-x64` after a successful build. WebView2 Evergreen Runtime remains an external prerequisite.

## Important limitations

- Media-aware suspension is not implemented. Never suspend a tab known to be playing audio/video.
- Site Pool is not implemented.
- Unified View is not implemented.
- No custom domain reputation/security layer is implemented.
- Architecture/design specification is expected from the project owner.

## Agent work log

### ChatGPT — 2026-12-11

- Removed temporary visible branding from the main window and runtime profile folder.
- Changed namespace and output assembly identity to neutral `Browser`.
- Added README, project status and shared handoff documentation.
- Added best-effort resume-on-tab-selection.
- Inspected CI failure for commit `55c0809`: Program.cs could not resolve MainForm in that intermediate commit snapshot. The final source files currently show the same `Browser` namespace; a fresh CI run must verify the latest commit.
- Added workflow packaging plan: publish Windows x64 and upload a ZIP artifact.
- Next: verify CI, fix compile errors, then ask owner to run a manual smoke test.

### ChatGPT — 2026-12-11 (distribution update)

- Changed Windows x64 publishing from framework-dependent to self-contained. End users no longer need to install .NET 10 Desktop Runtime separately.
- Updated README and local build script. WebView2 Runtime remains required.
- SmartScreen warnings cannot be safely disabled from app code; trusted code signing and publisher reputation are the legitimate route.

### For other agents

Append a dated section with agent name, commit SHA, files changed, implementation summary, actual test/build result, known issues and next handoff.


### ChatGPT — 2026-12-11 (custom browser chrome)

- Replaced the stock TabControl/ToolStrip layout with a custom frameless WinForms window.
- Added an integrated compact tab strip: tabs are visually quiet at rest, gain a subtle border on hover/selection, show title when space allows, load site favicon when exposed by WebView2, and close from the hover-side X area.
- Added new-tab and close-all controls, window minimize/maximize/close controls, a separate navigation/address row, and a local custom new-tab page.
- Removed Google navigation. Text search currently uses DuckDuckGo as a temporary external fallback so the address bar remains usable. The UI is ours; the search index/backend is not. Do not call this our own search engine.
- Added this limitation and next-step plan to README and PROJECT_STATUS.
- Build has NOT yet been verified after these changes. Run GitHub Actions and fix compile/runtime issues before claiming the UI works.
- Manual test checklist: window resize from all edges/corners, maximize/restore, tab hover and X click, favicon/title updates, plus, close-all, Ctrl+T/Ctrl+W/Ctrl+L, new-tab search field, direct URL and text search.
- Next: decide and build a project-owned search backend. SearXNG is a possible self-hosted metasearch starting point; a genuinely independent index requires crawler, storage, ranking and ongoing operations.
