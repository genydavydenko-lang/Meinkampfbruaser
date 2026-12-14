# GROK — UI asset generation task

Updated: 2026-12-14

## Your task

Generate the browser's UI image assets for the existing C# WinForms + WebView2 project. The visual direction is premium glass / frosted glass, restrained gradients, rounded geometry, clean monochrome line icons. The browser has both light and dark themes.

**Generate the actual image files and commit them to this repository.** Do not merely describe them or return prompts.

## Required files and exact locations

Create these folders if they do not exist:

- `Assets/Brand/`
- `Assets/Icons/Light/`
- `Assets/Icons/Dark/`

### Brand
- `Assets/Brand/app-logo.png` — original geometric browser mark, transparent background, 256×256 px. No text, no letters, no national or political symbols. It should look crisp as a small app icon.

### UI icons
Generate every icon below in BOTH theme folders, using the same shape and proportions:

- `nav-back.png`
- `nav-forward.png`
- `nav-reload.png`
- `nav-home.png`
- `action-settings.png`
- `action-new-tab.png`
- `action-close-all-tabs.png`
- `tab-close.png`
- `window-minimize.png`
- `window-maximize.png`
- `window-restore.png`
- `window-close.png`

Exact paths:
- Light: `Assets/Icons/Light/<filename>`
- Dark: `Assets/Icons/Dark/<filename>`

## Image requirements

- PNG with transparent background, 64×64 px for UI icons.
- Clean, consistent vector-like line artwork, centered with generous transparent padding.
- Light theme icons: dark graphite strokes (#343A48), with restrained muted accent only where useful.
- Dark theme icons: soft near-white strokes (#E8EAF2), with restrained lavender accent (#B7A5FF) only where useful.
- Consistent 2.5–3 px visual stroke at 64×64, rounded caps and joins.
- No backgrounds, no tiles, no circles behind icons, no labels, no text, no shadows, no gradients inside the glyphs.
- Use matching silhouettes between Light and Dark variants. Only colors differ.
- Avoid emoji, Unicode glyphs, stock icon packs copied from proprietary products, and overly decorative 3D artwork.
- Make the close icon unmistakably an X; distinguish maximize (single square) from restore (overlapping squares).

## Important project constraints

- Do not edit `MainForm.cs`, `GlassTheme.cs`, `SettingsForm.cs`, search code, workflows, or browser behavior.
- Do not change the existing WinForms + WebView2 architecture.
- Do not add temporary product branding or rename the browser.
- Do not add external runtime dependencies.
- Do not create a ZIP or executable. Commit only the requested image assets and, if needed, a short asset inventory note.
- Preserve the exact filenames and directory structure above. The next coding pass will wire these images into the existing buttons and tab controls.

## Completion report

After committing, report:
1. Commit SHA and branch.
2. Exact list of generated files.
3. Confirmation that every PNG has transparency and the requested dimensions.
4. Any file you could not generate.

Do not claim assets were committed unless the commit is visible in GitHub.
