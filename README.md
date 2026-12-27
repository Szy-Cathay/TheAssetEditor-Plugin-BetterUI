# BetterUI 1.0.2

[简体中文](README.zh.md) · **English**

BetterUI adds light and dark themes, text scaling and spacing controls to AssetEditor. File icons help you tell models, textures, skeletons and animations apart. Collapsible 3D panels give you more room to inspect a model.

**First time here?** Open AssetEditor (AE). You can install BetterUI right inside the app. No separate download needed.

**Already installed?** Open **File → Settings → Plugin settings → BetterUI** to change the look.

Supports AE **v0.80** and **v0.81**. The installation screenshots show AE v0.80 with an earlier BetterUI build. The current version is **1.0.2**. You can get AE from the [AssetEditor releases page](https://github.com/donkeyProgramming/TheAssetEditor/releases).

### What’s new in 1.0.2

- The main Pack tree, standalone browser and save dialog now share folder guides and file icons. Long names keep their extensions where space permits. Several context menus that failed to open now work again.
- Supported 3D views have smoother ground grids and clearer bone selections. Use the small arrow on a floating panel to hide it or bring it back.
- Updated layouts for animation, audio, music, text, textures, VFX, BMD and CSC editors and common dialogs. Updating keeps your BetterUI preferences.

<a id="download-install--rollback"></a>

## Installation and setup

### Step 1. Install BetterUI

1. Click **File** in the top left of AE, then **Settings**.
2. Click **Plugins**, then **Browse**.
3. Type `BetterUI` in the **Search** box.
4. Click **BetterUI** on the left. Check that the author is **Szy-Cathay** and the version is **1.0.2**.
5. Click **Install** on the right. If you have an older version, click **Update**.
6. Wait for “Restart AssetEditor to finish” at the bottom. Click **Save** in the bottom right.
7. Save your work, close AE completely, then open it again. Closing just the Settings window won’t finish the install.

![The Browse tab with BetterUI selected. Install is on the right, and Save is in the bottom right.](docs/browse-en.png)

**Did it work?** Open **File → Settings → Plugins → Installed**. Look for **BetterUI**. If the version is **1.0.2** and the status says **Loaded**, you’re ready to try it.

<details>
<summary><strong>Can’t find BetterUI? Click here to install it from a ZIP file</strong></summary>

1. [Download better-ui-1.0.2.zip](https://github.com/Szy-Cathay/TheAssetEditor-Plugin-BetterUI/releases/download/v1.0.2/better-ui-1.0.2.zip). **Leave it zipped.**
2. In AE, open **File → Settings → Plugins → Browse**.
3. Click **Install from file...** to the right of the search box.
4. Open the folder where you saved the ZIP (usually **Downloads**), select `better-ui-1.0.2.zip`, then click **Open**.
5. When you see the restart message, click **Save**. Close AE completely, then open it again.

On the [GitHub release page](https://github.com/Szy-Cathay/TheAssetEditor-Plugin-BetterUI/releases/tag/v1.0.2), the only file you need under **Assets** is `better-ui-1.0.2.zip`. Skip `plugin.json` and `Source code`.

</details>

### Step 2. Try a white background

1. At the top of Settings, click **Plugin settings**, then **BetterUI** on the left. If you closed the window, reopen it with **File → Settings**.
2. Check **Enable custom appearance** if the box is empty.
3. Click the arrow next to **Theme preset** and choose **Paper Light**. The background turns light right away.
4. Like it? Click **Save** in the bottom right. Just trying it out? Click the **×** in the top right of Settings to undo your changes.

![BetterUI settings with Charcoal Dark selected. Open the Theme preset menu to choose Paper Light.](docs/settings-en.png)

### What else can I change?

| I want to… | What to do in BetterUI |
| --- | --- |
| Use a dark background | Under **Theme preset**, choose **Charcoal Dark**. Choose **Follow AE** to match AE’s current light or dark theme. |
| Change the blue highlight | Under **Accent color**, pick one of five colors. Try **Amber** to see what changes. |
| Give buttons more space | Under **Interface density**, pick **Comfortable**. Choose **Compact** to fit more on the screen, or **Standard** for something in between. |
| Make text bigger | Drag the **Text scale** slider to the right. Try **110%** first. Drag left for smaller text. The range is 90% to 125%. |
| Get the original look back | Click **Restore native AE**. To use BetterUI again, check **Enable custom appearance**. |

**Click Save to keep your changes.** You can change the look without restarting AE.

## Troubleshooting

| What happened? | What to try |
| --- | --- |
| I can’t find the BetterUI settings. | Open **File → Settings → Plugins → Installed**. If BetterUI says **Disabled**, check its box, click **Save**, and restart AE. Once it says **Loaded**, look under **Plugin settings**. |
| AE says “Safe mode.” | Close AE, let go of the Shift key, and open AE normally. |
| AE v0.81 says the plugin was built for 0.80.0. | BetterUI 1.0.2 was built with v0.80 and tested on v0.81 too. If **Installed** shows **Loaded**, you can keep going. |
| Installation failed or the status says “Failed.” | If installing from the list failed, try the ZIP method above. If you have BetterUI 1.0.0, update to 1.0.2. If it still fails, select BetterUI under **Installed** and read the message on the right. |
| Nothing changed, or my changes disappeared. | Check **Enable custom appearance**, choose a different theme, then click **Save** in the bottom right. |

<details>
<summary><strong>Last resort — install by hand or go back to an older version</strong></summary>

Skip this if either method above worked. This is the only method that needs you to unpack the ZIP.

1. [Download the ZIP](https://github.com/Szy-Cathay/TheAssetEditor-Plugin-BetterUI/releases/download/v1.0.2/better-ui-1.0.2.zip) and close AE.
2. Press **Win + E** to open File Explorer. Paste `%USERPROFILE%\AssetEditor` into the address bar at the top and press Enter.
3. Open `Plugins`. Create it if it’s missing. If there’s already a `better-ui` folder inside, move it somewhere outside `Plugins`, such as your desktop, as a backup.
4. Create a new `better-ui` folder inside `Plugins`. Double-click the ZIP and copy **all four files** into the new folder.
5. Open `%USERPROFILE%\AssetEditor\Plugins\better-ui`. You should see `plugin.json` and `BetterUI.dll` right there, with no extra folder to open.
6. Start AE and check **File → Settings → Plugins → Installed**.

To go back to an older version, close AE, move the current `better-ui` folder out of `Plugins`, and put back a backup that works with your AE version. To turn the plugin off temporarily, uncheck BetterUI under **Installed**, click **Save**, and restart AE.

</details>

<details>
<summary>Which parts of AE change?</summary>

BetterUI styles the main window, Pack File Explorer, Kitbasher, animation and skeleton editors, BMD, CSC, VFX, Texture Preview, text, audio and music tools, plus settings, import, export and save windows. TWUI is available only in builds of AE that include it. Windows file pickers keep their usual look.

</details>

## Development

Clone with submodules and run `run.cmd`. It builds AE and `BetterUI.sln`, then starts AE with the plugin from `DevPlugins\better-ui\`.

[Technical guide (中文)](TECHNICAL.md) · [AssetEditor plugin directory](https://theasseteditorgroup.github.io/TheAssetEditor-Plugins/) · [MIT license](LICENSE)
