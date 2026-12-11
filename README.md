# Browser prototype

A minimal Windows browser prototype built with **C# WinForms** and **Microsoft Edge WebView2** (Chromium).

## Current baseline

- Chromium page rendering through the installed WebView2 Runtime.
- Address bar with URL detection and search fallback.
- Back, forward and reload.
- New and close tab.
- Ctrl+L, Ctrl+T and Ctrl+W shortcuts.
- A shared WebView2 environment and browser profile.
- Best-effort suspension of inactive tabs; the selected tab is resumed when activated.

## Requirements

- Windows 10/11 x64.
- .NET 10 SDK to build.
- Microsoft Edge WebView2 Runtime to run. Install it if missing:
  https://developer.microsoft.com/microsoft-edge/webview2/

## Build

Run `build.bat`, or:

```powershell
dotnet restore NeonBrowser.csproj
dotnet publish NeonBrowser.csproj -c Release -r win-x64 --self-contained false
```

Output: `bin/Release/net10.0-windows/win-x64/publish/Browser.exe`

## Resource strategy

- Reuse one WebView2 environment/profile rather than creating separate browser environments.
- Do not run background polling, telemetry, custom animations, AI services or optional modules unless explicitly needed.
- Suspend inactive tabs on a best-effort basis and resume the selected tab.
- Keep the WebView2 Runtime external to the app package. This avoids shipping a second Chromium engine, but means the runtime must be installed on the machine.
- Actual memory/CPU use still depends heavily on websites and their own scripts/media.

## Not implemented yet

Site Pool, live previews, media-aware tab lifecycle, custom DNS, per-site routing, extension support, security reputation layer, settings and the final visual design.

The product name and GUI identity are intentionally undecided. Do not introduce temporary project names into visible UI.

## Project notes

See [docs/PROJECT_STATUS.md](docs/PROJECT_STATUS.md) and [docs/AI_HANDOFF.md](docs/AI_HANDOFF.md).
