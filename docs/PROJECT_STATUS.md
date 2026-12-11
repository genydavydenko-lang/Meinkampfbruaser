# Project status

Updated: 2026-12-11

## Baseline

- Windows desktop application.
- C# WinForms shell.
- Microsoft Edge WebView2 Runtime provides the Chromium engine.
- .NET 10 Windows target, x64 publish.
- One shared WebView2 Environment and user-data profile.
- Each open tab currently owns a WebView2 control.
- Inactive-tab suspension is best-effort and not media-aware.

## Implemented

- Address/search bar.
- Back, forward, reload.
- Create/close tabs.
- Ctrl+L, Ctrl+T, Ctrl+W.
- Shared WebView2 Environment/profile.
- Basic inactive-tab suspension attempt.

## Build and distribution

- GitHub Actions workflow: `.github/workflows/build.yml`.
- On successful main-branch build, workflow publishes a self-contained Windows x64 app and uploads `browser-win-x64.zip` as artifact `browser-win-x64`.
- Artifact retention: 14 days. Download from Actions → successful run → Artifacts.
- The ZIP is a self-contained test build, not a signed installer. It includes the .NET runtime but still requires WebView2 Runtime.
- Runtime prerequisite: WebView2 Runtime. .NET 10 Desktop Runtime is bundled in the self-contained publish.

## Known issues / risks

- The previous CI run for commit `55c0809` failed because Program.cs could not resolve MainForm. That run checked out an intermediate commit while namespace changes were being committed. A fresh run on the latest commit must confirm whether the final source fixes it.
- A WindowsBase assembly conflict warning appeared during the previous build. It was a warning, not the reported build-stopping error; review and remove unnecessary references if it persists.
- No automated UI tests exist.
- Tab suspension is not media-aware. Background audio/video may be interrupted; do not claim Smart Sleep is media-safe.
- Site Pool and live page previews are not implemented.
- No custom security/reputation layer is implemented. Keep WebView2 security/reputation checks enabled.
- Actual resource use depends heavily on website scripts and media.

## Immediate next steps

1. Confirm the new CI publish succeeds and the ZIP artifact is produced.
2. Run the first manual smoke test on Windows.
3. Fix only reproducible issues found in that test.
4. Design media-aware tab lifecycle.
5. Define Site Pool architecture after receiving the owner's specification.
6. Measure idle RAM, one active tab, multiple suspended tabs and active media.
