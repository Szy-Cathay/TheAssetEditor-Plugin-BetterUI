# BetterUI `1.0.1`

[中文](README.zh.md) | **English**

Open **Settings → Plugin settings → BetterUI** to choose Charcoal Dark, Paper Light, or Follow AE. Pick one of five accent colors, select a density level, and adjust font scaling from 90% to 125%. Changes appear in the editor immediately and stay visible as you switch tabs. Click **Save** to keep them or close Settings to restore the previous appearance.

> [!IMPORTANT]
> BetterUI `1.0.1` was built against AssetEditor `v0.80` and tested on `v0.80` and `v0.81`. You may see a build version warning on `v0.81`. BetterUI checks the theme resources it needs and no longer disables itself solely because the version differs or is unknown. [Build baseline](https://github.com/donkeyProgramming/TheAssetEditor/tree/c4e82b8c1e552ff5e7cadd789fe5c1e48e2cbfbd) · [Official v0.80 release](https://github.com/donkeyProgramming/TheAssetEditor/releases/tag/v0.80)

## Coverage

| Area | Highlights |
| --- | --- |
| MainWindow | 32 DIP custom titlebar, 24 DIP status bar, rounded Pack File Explorer, and seamless active-tab workspace accent frame preserving drag, close, middle-click, and context menus. |
| Kitbasher | Flat monochrome tool bands, unified Scene Outliner card, Mesh / Material / Animation (and Weight) inspector tabs, and a compact collapsible animation bar with editable texture paths and full-path tooltips. |
| Batch 1 Animation Editors | Super View, Keyframe Editor, Rider Animation Editor, Animation Retarget Tool, and Skeleton Editor share floating rounded cards, workflow-focused tabs, clean META attributes, and a unified animation bar. |
| Batch 2 Visual & 3D Editors | BMD, CSC, VFX, Texture Preview, and TWUI with floating rounded cards, Kitbasher-aligned flat monochrome top toolbars, 39 DIP left vertical tool rails for BMD/CSC (preserving CSC's 242×258 Porthole & timeline), and 5-channel Texture Preview. (TWUI editor registration is debug-only in upstream AE.) |
| Batch 3A Document, Audio & Music Editors | Text / XML / VariantMesh Editor (standalone & embedded), Animation Pack Editor, Meta Editor, Audio Editor & Audio Explorer (with compact menus & waveform transport bar), Campaign Animation Set Editor, Music Project & Music Script Viewer, and Animation Batch Exporter. |
| Batch 3B Standalone Dialogs | Settings (General, Plugins → Installed / Browse, and Plugin settings → BetterUI), Help → About AssetEditor, Kitbasher Save Dialog, Import & Export Dialogs, MeshFitter / ReRigging / BoneMapping Windows, Pack File Browser / Save / New Pack, Text Input, Selection List, Photo Studio, Pin Tool, Render Settings, and New MetaData Entry. |

Floating cards are separated by 7 DIP transparent resize gutters whose hover/drag highlight tapers smoothly in both thickness and opacity along the rounded corners. Mouse interaction uses subtle surface/icon feedback while keyboard navigation displays a crisp focus ring; native host validation remains intact. Click **Restore native AE** to switch back immediately, then **Save** to keep the native appearance. To turn BetterUI back on, select **Enable custom appearance** on the same page and save.

## Download, Install & Rollback

The plugin ID is `better-ui`. The host supplies all runtime dependencies (`dependsOn: []`). The plugin archive is named `better-ui-1.0.1.zip`, with `plugin.json`, `BetterUI.dll`, `BetterUI.deps.json`, and `BetterUI.pdb` at the ZIP root. [GitHub Releases](https://github.com/Szy-Cathay/TheAssetEditor-Plugin-BetterUI/releases) · [AssetEditor plugin directory](https://theasseteditorgroup.github.io/TheAssetEditor-Plugins/)

1. Close AssetEditor. For v0.81, upgrade from BetterUI 1.0.0 to 1.0.1. [Build instructions (中文)](TECHNICAL.md#依赖与本地重建)
2. When updating BetterUI, back up the existing `better-ui` folder and move it out of the plugin directory. Extract the archive into `%USERPROFILE%\AssetEditor\Plugins\better-ui\` so `plugin.json` and `BetterUI.dll` sit side by side.
3. Start AssetEditor and verify `BetterUI` `1.0.1` in **Settings → Plugins → Installed**. Open **Settings → Plugin settings → BetterUI**.

You can also install a listed release or select **Install from file** in **Settings → Plugins → Browse**. Restart to apply the queued change. To roll back, close AssetEditor, move `better-ui` out of the plugin directory, and restore a compatible backup if needed. You can also disable BetterUI in **Installed**, save the settings, and restart.

## Development

Clone with submodules and run `run.cmd` to build the host and `BetterUI.sln` and launch AssetEditor with `DevPlugins\better-ui\`. [Source repository](https://github.com/Szy-Cathay/TheAssetEditor-Plugin-BetterUI) · [Technical guide (中文)](TECHNICAL.md)

BetterUI is available under the MIT License. [LICENSE](LICENSE)
