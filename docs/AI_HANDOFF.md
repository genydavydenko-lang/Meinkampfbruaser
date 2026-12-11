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
