# Browser diagnostics and crash logs

The browser has a local, process-wide diagnostics logger independent from the UI.

## Where logs are stored

Primary location:

`%LOCALAPPDATA%\Browser\Logs\`

If Windows denies access to that folder, the logger falls back to:

`%TEMP%\Browser\Logs\`

Each browser launch creates a separate file:

`browser-YYYYMMDD-HHMMSS-PROCESSID.log`

The logger keeps recent files and removes log files older than 30 days.

## How to send a log to support

1. Reproduce the problem if it is safe to do so.
2. Close and reopen the browser if it crashed.
3. Press **Ctrl+Shift+L** to open the logs folder.
4. Send the newest `browser-*.log` file from the session in which the problem happened.

If the browser cannot stay open long enough to use the shortcut, open File Explorer and paste:

`%LOCALAPPDATA%\Browser\Logs\`

If that folder does not exist, check:

`%TEMP%\Browser\Logs\`

## What is recorded

- Session start/end, application and runtime versions, OS and process architecture.
- Unhandled .NET exceptions, WinForms UI-thread exceptions and unobserved task exceptions.
- WebView2 initialization failures, failed navigations and renderer/browser process failures.
- Tab creation/closure and browser shutdown.
- Search backend start, stdout/stderr, readiness timeout and exit code.
- Diagnostic logger errors are swallowed so logging itself cannot crash the browser.

## Privacy

The logger does not intentionally record search terms, page text, form contents, cookies, or full page URLs. Navigation diagnostics are limited to URL origins. Backend output is filtered for common secret patterns and URL query strings.

A log can still contain local Windows paths, installed runtime details, exception messages, and website hostnames. Review the file before sharing it publicly. Do not post logs containing personal information or credentials in public issue trackers.

Logs stay on the computer. The browser does not upload or transmit them.

## Limits

This is a managed application logger, not a full memory-dump or Windows kernel crash collector. It records managed fatal exceptions and WebView2 process failures while the process is still able to execute managed code. Sudden power loss, forced termination, OS crashes, and some native access violations may prevent the logger from writing a final entry. For those cases, Windows Event Viewer may contain additional crash details.
