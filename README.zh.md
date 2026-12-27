# BetterUI 1.0.2

**简体中文** · [English](README.md)

BetterUI 为 AssetEditor 提供深浅主题、字号和间距设置。你可以在文件树里按图标分辨模型、贴图、骨骼和动画，也可以收起 3D 视窗里的工具面板，留出更多空间看模型。

**第一次用？** 先打开 AssetEditor（下面简称 AE）。直接在里面装就行，不用先下载文件。

**已经装好了？** 打开 **文件 → 设置 → 插件设置 → BetterUI**，就能改外观。

支持 AE **v0.80** 和 **v0.81**。下方安装示意图来自 AE v0.80 和旧版 BetterUI，当前版本是 **1.0.2**。还没有 AE？可到 [AssetEditor 发布页](https://github.com/donkeyProgramming/TheAssetEditor/releases) 获取。

### 1.0.2 的变化

- 主窗口和独立 Pack 浏览、保存窗口共用文件树样式。目录引导线帮助定位层级，长文件名会尽量保留扩展名。修复了部分右键菜单打不开的问题。
- 支持的 3D 视窗采用抗锯齿地面网格和更醒目的骨骼选中色。点浮窗边上的小箭头即可收起或恢复面板。
- 调整了动画、音频、音乐、文本、贴图、VFX、BMD、CSC 等编辑器和常用对话框的布局。更新会保留原来的 BetterUI 设置。

<a id="下载安装与回退"></a>

## 安装和使用

### 第一步，装上 BetterUI

1. 点 AE 左上角的 **文件 → 设置**。
2. 点 **插件**，再点 **浏览**。
3. 在 **搜索** 框里输入 `BetterUI`。
4. 点左边的 **BetterUI**，确认作者是 **Szy-Cathay**，版本是 **1.0.2**。
5. 点右边的 **安装**。如果已经装过旧版，点 **更新**。
6. 等窗口下方出现「重启 AssetEditor 以完成」，点右下角的 **保存**。
7. 保存手头的工作，关掉整个 AE，再重新打开。只关设置窗口还不够。

![在「插件」的「浏览」页搜索 BetterUI，右侧有「安装」按钮，右下角是「保存」。](docs/browse-cn.png)

**怎么知道装好了？** 打开 **文件 → 设置 → 插件 → 已安装**。找到 **BetterUI**，看到版本 **1.0.2**、状态 **已加载**，就可以换颜色了。

<details>
<summary><strong>搜不到？点这里，用下载的 ZIP 安装</strong></summary>

1. 点 [下载 better-ui-1.0.2.zip](https://github.com/Szy-Cathay/TheAssetEditor-Plugin-BetterUI/releases/download/v1.0.2/better-ui-1.0.2.zip)。保留原文件，**不要解压**。
2. 在 AE 里打开 **文件 → 设置 → 插件 → 浏览**。
3. 点搜索框右边的 **从文件安装...**。
4. 打开保存 ZIP 的文件夹（通常是「下载」），选中 `better-ui-1.0.2.zip`，点 **打开**。
5. 等出现重启提示，点 **保存**。关掉整个 AE，再重新打开。

如果从 [GitHub 发布页](https://github.com/Szy-Cathay/TheAssetEditor-Plugin-BetterUI/releases/tag/v1.0.2) 下载，在 **Assets** 里只选 `better-ui-1.0.2.zip`。跳过 `plugin.json` 和 `Source code`。

</details>

### 第二步，试着把背景换成白色

1. 在设置窗口上方点 **插件设置**，再点左边的 **BetterUI**。如果窗口关了，点 **文件 → 设置** 重新打开。
2. 看看 **启用自定义外观** 前面有没有打勾。空着就点一下。
3. 点 **主题预设** 右边的小箭头，选 **清爽纸白**。背景会马上变亮。
4. 喜欢就点右下角的 **保存**。只想试试，就点设置窗口右上角的 **×**，回到刚才的样子。

![BetterUI 设置页。图中选的是中性炭黑，点这个下拉框可以换成清爽纸白。](docs/settings-cn.png)

### 还想改哪里？

| 我想…… | 在 BetterUI 里这样做 |
| --- | --- |
| 把背景调暗 | 在 **主题预设** 里选 **中性炭黑**。选 **跟随 AE** 就会跟着 AE 当前的深浅配色走。 |
| 换掉选中按钮的蓝色 | 在 **强调色** 里点喜欢的颜色，比如 **琥珀金**。有五种颜色可选。 |
| 让按钮离远一点 | 把 **界面密度** 调成 **宽松**。想一屏放下更多内容就选 **紧凑**，平时可以用 **标准**。 |
| 把字放大 | 把 **字号缩放** 的滑块往右拖，先试试 **110%**。往左拖会缩小，范围是 90% 到 125%。 |
| 换回 AE 原来的样子 | 点 **一键恢复 AE 原生界面**。以后想再用，重新勾选 **启用自定义外观**。 |

**改完记得点「保存」。** 调外观时不用重启 AE。

## 遇到问题怎么办？

| 看到的情况 | 可以这样做 |
| --- | --- |
| 找不到 BetterUI 设置 | 先看 **文件 → 设置 → 插件 → 已安装**。如果显示 **已禁用**，勾选 BetterUI 前的框，点 **保存**，重启 AE。显示 **已加载** 后，去 **插件设置** 找它。 |
| 提示「安全模式」 | 关掉 AE，松开 Shift 键，再正常打开 AE。 |
| v0.81 提示插件是为 0.80.0 做的 | 1.0.2 用 v0.80 构建，也在 v0.81 测过。看 **已安装** 里的状态，显示 **已加载** 就能继续。 |
| 安装失败或显示「加载失败」 | 在线安装失败时，试试上面的 ZIP 安装方法。如果装的是 1.0.0，先更新到 1.0.2。仍然失败时，点 **已安装** 里的 BetterUI，查看右侧的提示。 |
| 改完没变化，或下次打开又变回去了 | 勾选 **启用自定义外观**，试着换一个主题，然后点右下角的 **保存**。 |

<details>
<summary><strong>手动解压安装或换回旧版（备用方法）</strong></summary>

用上面任意一种方法装好了，就跳过这里。只有手动安装才需要解压。

1. [下载 ZIP](https://github.com/Szy-Cathay/TheAssetEditor-Plugin-BetterUI/releases/download/v1.0.2/better-ui-1.0.2.zip)，关闭 AE。
2. 同时按下 **Windows 徽标键和 E 键** 打开文件资源管理器。把 `%USERPROFILE%\AssetEditor` 粘贴到上方地址栏，按回车。
3. 打开 `Plugins` 文件夹。没有就新建一个。里面如果已经有 `better-ui`，先把它移到桌面等其他位置备份。
4. 在 `Plugins` 里新建 `better-ui` 文件夹。双击 ZIP，把里面的 **4 个文件** 全部复制进去。
5. 打开 `%USERPROFILE%\AssetEditor\Plugins\better-ui`，应该直接看到 `plugin.json` 和 `BetterUI.dll`，中间没有多余的文件夹。
6. 打开 AE，到 **文件 → 设置 → 插件 → 已安装** 查看状态。

想换回旧版，先关掉 AE，把现在的 `better-ui` 文件夹移出 `Plugins`，再把适合当前 AE 版本的备份放回去。只想暂时停用插件，可以在 **已安装** 里取消勾选 BetterUI，点 **保存** 后重启 AE。

</details>

<details>
<summary>哪些地方会变样？</summary>

主窗口、Pack 文件浏览器、Kitbasher、动画和骨骼编辑器、BMD、CSC、VFX、贴图预览、文本、音频和音乐工具，以及设置、导入、导出和保存窗口都会换上新外观。TWUI 需要 AE 开放相应入口。Windows 自带的文件选择窗口会保持原样。

</details>

## 开发

克隆仓库时一并拉取子模块，再运行 `run.cmd`。脚本会构建 AE 和 `BetterUI.sln`，并启动从 `DevPlugins\better-ui\` 加载插件的 AE。

[技术手册](TECHNICAL.md) · [AssetEditor 插件列表](https://theasseteditorgroup.github.io/TheAssetEditor-Plugins/) · [MIT 许可证](LICENSE)
