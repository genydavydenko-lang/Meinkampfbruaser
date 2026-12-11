# NEON Browser

Minimal Windows browser prototype built with **C# WinForms** and **Microsoft Edge WebView2** (Chromium).

## Alpha 0.1 scope

- Chromium-based page rendering through WebView2.
- Address bar with URL detection and Google search fallback.
- Back, forward and reload.
- New and close tab.
- Ctrl+L, Ctrl+T and Ctrl+W shortcuts.
- Inactive tabs are asked to suspend through WebView2 to reduce background CPU and memory use.

No settings, AI, extensions, VPN routing, custom DNS, weather or extra services are included yet.

## Requirements

- Windows 10/11 x64.
- .NET 10 SDK to build.
- Microsoft Edge WebView2 Runtime to run. The Evergreen Runtime is usually already installed with Microsoft Edge; otherwise install it from:
  https://developer.microsoft.com/microsoft-edge/webview2/

## Build

Run:

```bat
build.bat
```

Or manually:

```powershell
dotnet restore NeonBrowser.csproj
dotnet publish NeonBrowser.csproj -c Release -r win-x64 --self-contained false
```

The executable is created under:

`bin/Release/net10.0-windows/win-x64/publish/`

## Notes on resource use

The app does not run background polling, telemetry, custom animations or extra services. WebView2 is Chromium-based and still uses browser subprocesses; actual CPU and RAM use depends mainly on the websites opened. Inactive tabs are suspended on a best-effort basis using the WebView2 API.

## Notes for AI agents

Agents that work on this repository keep notes for each other in [`NOTES/`](NOTES/README.md).
Read `NOTES/README.md` before you start, and keep your own file up to date.

## License

Private project. License to be decided.
