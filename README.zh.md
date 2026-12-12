# BetterUI `0.1.3`

**中文** | [English](README.md)

BetterUI 为 AssetEditor 提供深色、浅色和跟随 AE 三种配色预设。通过 **视图 → 更好的UI…** 实时预览五种强调色、三档密度和 90%–125% 的字号。保存后下次启动会恢复设置，取消会回到打开面板时的外观。

> [!IMPORTANT]
> 请用 `TheAssetEditor/` 子模块的固定提交 `4aa7e9316b127d348bf1a63e47d18955fbc5a920` 构建 AssetEditor `0.79.0`（`net10.0-windows`）。官方 `v0.79` 发布早于外部文件夹插件加载功能。 [宿主源码](https://github.com/donkeyProgramming/TheAssetEditor/tree/4aa7e9316b127d348bf1a63e47d18955fbc5a920) · [官方 v0.79 发布](https://github.com/donkeyProgramming/TheAssetEditor/releases/tag/v0.79)

## 覆盖范围

| 区域 | 使用体验 |
| --- | --- |
| 主窗口 | 32 DIP 标题栏、24 DIP 状态栏、圆角 Pack 文件浏览区和连续的活动标签强调框。保留拖动、关闭、中键及右键操作。 |
| Kitbasher | 扁平单色工具带、独立场景大纲、网格／材质／动画标签和单行折叠播放栏。贴图路径仍可编辑，悬停可读完整路径。 |
| Batch 1 动画编辑器 | Super View、关键帧、骑乘动画、动画迁移和骨骼编辑器使用共用卡片与动画栏。保留 META 属性、骨骼选择、时间线与原生播放动作。 |
| Batch 2 可视化编辑器 | BMD、CSC、VFX、贴图预览及 TWUI 的画布和侧栏分区。BMD／CSC 使用左侧工具轨，CSC 保留舷窗和时间轴，贴图预览保留通道与透明背景。TWUI 入口取决于宿主的调试注册。 |
| Batch 3A 文档编辑器 | 文本与引用它的动画包、元数据、音频编辑器与浏览器、战役动画集、音乐项目与脚本、动画批量导出器。统一工具栏、列表、表格、代码区、音频传输区和导出操作区。 |
| Batch 3B 独立窗口 | 设置的「常规」与「插件 → 已安装／浏览」、帮助菜单的 About AssetEditor、Kitbasher 保存、导入导出、网格适配、重绑与骨骼映射、Pack 浏览与保存、新建 Pack、文本输入、列表选择、摄影棚、Pin Tool、渲染设置和新建元数据条目。 |

卡片以 7 DIP 透明分隔槽相隔，悬停和拖动时沿边缘显示月牙渐细与渐隐高亮。鼠标使用底色与图标反馈，键盘导航显示焦点环，输入校验沿用宿主规则。点击 **一键恢复 AE 原生界面** 会即时还原当前界面，宿主允许写入设置时也会保存停用状态。

## 下载、安装与回退

插件 ID 为 `better-ui`，运行时依赖随宿主提供，清单的 `dependsOn` 为空。发布包命名为 `better-ui-0.1.3.zip`，根目录含有 `plugin.json`、`BetterUI.dll`、`BetterUI.deps.json` 和 `BetterUI.pdb`。 [GitHub 发布页](https://github.com/Szy-Cathay/TheAssetEditor-Plugin-BetterUI/releases) · [AssetEditor 插件列表](https://theasseteditorgroup.github.io/TheAssetEditor-Plugins/)

1. 构建上文指定的宿主，关闭正在运行的 AssetEditor。 [构建步骤](TECHNICAL.md#依赖与本地重建)
2. 更新 BetterUI 时先备份并移出已有的 `better-ui` 目录。将 ZIP 解压到 `%USERPROFILE%\AssetEditor\Plugins\better-ui\`，确认 `plugin.json` 与 `BetterUI.dll` 同级。
3. 启动 AssetEditor，在 **设置 → 插件 → 已安装** 确认 `BetterUI` `0.1.3` 已加载，再打开 **视图 → 更好的UI…**。

也可以在 **设置 → 插件 → 浏览** 安装目录中的版本，或用 **从文件安装** 选择 ZIP，下次启动时应用。回退时先关闭 AssetEditor，移出 `better-ui` 目录，再按需恢复与宿主兼容的备份。也可以在 **已安装** 取消勾选 BetterUI，保存设置后重启。

## 开发

克隆时拉取子模块，再运行 `run.cmd`。脚本会构建宿主和 `BetterUI.sln`，并启动从 `DevPlugins\better-ui\` 加载插件的 AssetEditor。 [源码仓库](https://github.com/Szy-Cathay/TheAssetEditor-Plugin-BetterUI) · [技术手册](TECHNICAL.md)

BetterUI 采用 MIT 许可证。 [LICENSE](LICENSE)
