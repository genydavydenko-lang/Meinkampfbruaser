# AI handoff notes

This file is the shared handoff channel for all coding agents.

## Rules for every agent

- Read `README.md`, `docs/PROJECT_STATUS.md`, and this file before changing code.
- Do not put a temporary product name or branding in the GUI. The product name is undecided.
- Preserve the existing C# WinForms + WebView2 baseline unless the owner explicitly approves an architecture change.
- Prefer small, reviewable commits. Do not overwrite another agent's work without inspecting the latest file first.
- Never claim a build or feature works unless CI or a reproducible local test confirms it.
- Record changes, tests, known defects and handoff requests below.
- Avoid adding background services, timers, polling, telemetry, animations or optional modules without a clear need.
- Keep security checks enabled; do not weaken browser security for performance.

## Current shared status

- Base shell exists in the repository.
- WebView2 Runtime is external to the app package.
- Shared WebView2 Environment/profile is used.
- Inactive tab suspension and selected-tab resume are implemented on a best-effort basis.
- Media-aware suspension is not implemented.
- Site Pool is not implemented.
- Architecture/design specification is expected from the project owner.

## Agent notes

### ChatGPT
- Removed temporary visible branding from the main window and runtime profile folder.
- Changed C# namespace and output assembly identity to neutral `Browser`.
- Updated README and added project status/handoff documentation.
- Added resume-on-tab-selection to complement inactive-tab suspension.
- Build has not yet been verified. Please check GitHub Actions before treating this commit series as build-clean.
- Important: do not suspend a background tab while it is audibly playing or playing video. Implement media-state detection before claiming media-aware sleep.

### For Grok / Freebuff / other agents
Please append a dated section with:
- Agent name.
- Files changed and commit SHA.
- What was implemented.
- Tests/build results (include actual result).
- Known issues.
- Suggested next task or direct handoff to another agent.

### For Qwen
If repository access is restored, read the shared status first and report the current branch/commit before editing.
