# Project status

Updated: 2026-12-11

## Current technical baseline

- Windows desktop application.
- C# WinForms shell.
- Microsoft Edge WebView2 Runtime provides the Chromium engine.
- .NET 10 Windows target.
- One shared WebView2 Environment and user-data profile.
- Tabs are separate WebView2 controls sharing that environment.
- Inactive initialized tabs are suspended best-effort; selected tab is resumed.

## Current functionality

- Address/search bar.
- Back, forward, reload.
- Create/close tabs.
- Ctrl+L, Ctrl+T, Ctrl+W.

## Current limitations / known risks

- No successful build result has been confirmed in this work session yet.
- No automated tests exist.
- Tab suspension is not yet media-aware. Audio/video playing in an inactive tab may need to keep that tab alive; this requires explicit media-state tracking.
- A paused YouTube tab is not yet automatically suspended based on video state.
- Site Pool and live page previews are not implemented.
- No custom security/reputation layer is implemented. Keep WebView2 reputation checking enabled unless a reviewed requirement says otherwise.
- Resource use depends on page content; WebView2 does not make heavy websites lightweight by itself.

## Immediate next steps

1. Confirm CI build and fix compile/API errors.
2. Add media-aware tab lifecycle without breaking audio/video playback.
3. Add lightweight Site Pool architecture after product architecture is supplied.
4. Add performance measurements (idle RAM, one tab, several suspended tabs, active media).
5. Keep optional systems lazy-loaded and disabled until invoked.
