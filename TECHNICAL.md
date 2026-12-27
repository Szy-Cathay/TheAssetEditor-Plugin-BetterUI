# BetterUI 技术手册

BetterUI `1.0.2` 是 AssetEditor 的外部 WPF 插件，ID 为 `better-ui`，入口程序集为 `BetterUI.dll`，采用 MIT 许可证。 [源码仓库](https://github.com/Szy-Cathay/TheAssetEditor-Plugin-BetterUI) · [LICENSE](LICENSE) · [AssetEditor 插件列表](https://theasseteditorgroup.github.io/TheAssetEditor-Plugins/)

> 宿主基线为 `TheAssetEditor/` 子模块提交 `c4e82b8c1e552ff5e7cadd789fe5c1e48e2cbfbd`，工程版本 `0.80.0`，目标 `net10.0-windows`。官方 Windows 包 `AssetEditor_080.rar` 中的 `AssetEditor.exe` 文件版本为 `0.80.0.0`，产品版本的提交后缀与子模块一致。 [宿主源码](https://github.com/donkeyProgramming/TheAssetEditor/tree/c4e82b8c1e552ff5e7cadd789fe5c1e48e2cbfbd) · [官方 v0.80 发布](https://github.com/donkeyProgramming/TheAssetEditor/releases/tag/v0.80)

## 最终需求与实现

### 使用边界

BetterUI 是 ID 为 `better-ui` 的外部 WPF 插件。它在当前 WPF 进程内接管外观，可即时预览、保存和停用。外观层以可回退的资源覆盖、派生样式和视图布局事务实现。宿主继续负责命令路由、文件和 Pack 写入、撤销栈、校验、编辑器与对话框生命周期、3D 渲染和播放。系统文件选择器、目录选择器、Win32 消息框及仍使用系统窗框的窗口由 Windows 绘制。

### 设计系统

所有尺寸为 WPF DIP，96 DPI 下 1 DIP 对应 1 物理像素。`AppearancePalette` 从预设和宿主资源生成颜色和尺寸标记。`SlateDark` 和 `PaperLight` 选择固定基调，`FollowAe` 通过 `HostTheme.ActiveTheme` 读取当前加载的主题字典，避免提前采用下次启动才生效的设置。默认 `SlateDark`、`Blue`、`Standard`、100%。

| 层级或标记 | Dark | Light | 用途 |
| --- | --- | --- | --- |
| `Surface.Canvas` | `#141416` | `#EAEAEC` | 主窗口标题栏、文件树和状态栏共用的底色、未占用画布及原生窗口背景映射 |
| `Surface.Panel` | `#1B1B1D` | `#F2F2F4` | 工作区、编辑器侧面板与独立窗口标题栏 |
| `Surface.Card` | `#202023` | `#F8F8FA` | 分类卡片、对话框表单和嵌套工作面 |
| `Surface.Control` | `#242428` | `#FAFAFB` | 输入、工具按钮与列表面 |
| `Surface.Flyout` | `#2B2B30` | `#FFFFFF` | ComboBox、菜单和提示弹层 |
| `Text`／`Muted`／`Disabled` | `#E6E6EA`／`#A1A1AA`／`#6C6C75` | `#242427`／`#56565E`／`#696971` | 正文、辅助信息、禁用态。宿主共用禁用画刷在 Dark 用 `#888891` 兼顾仍启用的搜索占位 |
| `Border`／`StrongBorder`／`Divider` | `#2E2E34`／`#45454E`／`#28282E` | `#D5D5DA`／`#A3A3AD`／`#DCDCE2` | 边界、输入与滚动滑块、单像素分隔 |
| `Warning`／`Danger` | `#FFC38E`／`#FFADAA` | `#853B13`／`#A42E39` | 状态、校验和警示 |

| 强调预设 | Dark | Light |
| --- | --- | --- |
| Blue | `#83B6FF` | `#215DB5` |
| Teal | `#62DCC7` | `#08766C` |
| Amber | `#F5C46B` | `#875506` |
| Violet | `#C8AEFF` | `#6842B6` |
| Coral | `#FFAE96` | `#A13C2D` |

常规强调标记来自 `Focus`，主按钮和勾选的前景使用相应的 `FocusInk`。`WorkspaceAccent` 为 Blue 时取 `#2465D2`，其余取所选预设的浅色对应强调色。悬停由控件面向正文混合 6%，再向强调色混合 3%，按下对应 12% 和 6%，选中则由面板色混合 10% 和 9%。层次、图标和文字共同表达控件状态。

| 密度 | 控件基准高度 | 行高 | 搜索基准高度 | 按钮内边距（横／纵） | 输入内边距（横／纵） | 滚动槽 |
| --- | --- | --- | --- | --- | --- | --- |
| `Compact` | 19 | 17 | 24 | 4／1 | 4／1 | 9 |
| `Standard` | 22 | 20 | 24 | 6／2 | 5／2 | 9 |
| `Comfortable` | 26 | 24 | 26 | 9／4 | 6／4 | 11 |

- 正文为 `12 × FontScale / 100` DIP，标题标记在此基础上加 2 DIP。缩放范围 90%–125%，以 5% 为步长。字体回退顺序为 Segoe UI Variable Text、Segoe UI、Microsoft YaHei UI。窄 3D 检查器在舒适档压住控件密度，防止常用操作被挤出。
- 工作区标签和内容共用一张 8 DIP 圆角卡片，空工作区也保留同一圈 1 DIP 中性细边。标签间距为 2 DIP，悬停和选中时使用相同的圆角底色，悬停文字用 `Muted`，选中文字用 `Text`。关闭按钮和未保存圆点沿用原有行为。
- `GutterSplitter` 是 7 DIP 的透明命中带。原生拖动继续改变 Grid 行列尺寸，视觉反馈绘制在相邻卡片边缘。悬停厚度 1.25 DIP，拖动厚度 1.5 DIP。四个方向共享同一坐标模型。`PaneSplitter` 处理其余分隔线。固定槽滚动条在相关树、表单与卡片中保留列宽。
- 键盘 Tab、方向键和系统导航取得焦点时显示 `AppearanceKeyboardFocusVisual` 装饰器。鼠标、触笔和触摸压下时隐藏该环，悬停与按下反馈使用底色或图标。验证描边、场景选中条与键盘焦点环各自独立。
- `CheckChrome` 用 16×16 DIP、4 DIP 圆角、1 DIP 边线的指示器。矢量勾笔画宽 1.7 DIP，三态显示横杠。`RadioChrome` 外环 16×16 DIP，选中点 6×6 DIP。默认内联图标到内容留 5 DIP，空内容去掉此距。标签位于独立 Grid 栏位的适配布局按局部规则留 6 DIP。禁用组淡化至 0.55。
- 可编辑 ComboBox 采用 `EditableComboChrome`，保留 `PART_EditableTextBox` 和实际下拉 `PART_Popup`。内边距为下拉按钮列保留空间，使文字与箭头区域分开。`ComboItemChrome` 以圆角底色区分悬停与选中，选中项有 3 DIP 竖条。只读、校验、列表过滤和键鼠导航仍由宿主参与。
- 顶级菜单与扁平工具栏共享 `ToolbarMenuHeader`。菜单项间距由模板控制。主菜单的「工具」下拉保留分组，其他菜单收起多余的分隔项。`CompactMenuItem` 行圆角 4 DIP，内边距横 8／纵 3 DIP。图标槽只在有图标或选中标记时占宽，标记占 14 DIP，快捷键和子菜单箭头按共享列对齐。禁用项背景透明，行内容不透明度 0.48。BMD／CSC 的工具栏本地样式通过事务显式接入同一行模板。

### 已适配工作区

各编辑器右侧的场景大纲、属性分组、折叠标题和字段名使用常规字重。选中标签仅改变底色和文字颜色。BMD 和 CSC 先按宿主原有的粗体标记识别分组，再调整标题字重。按钮、警告和网格统计数值保留原有强调。

| 区域／入口 | 布局与工具 | 原生工作流与范围 |
| --- | --- | --- |
| MainWindow | 32 DIP 自绘标题栏、24 DIP 状态栏与左侧 Pack 文件树均使用透明背景。文件树保留 16 DIP 缩进和 2 DIP 行间距，选中底色在失焦时保留。 | `PART_ItemsHolder` 缓存、拖放／切换／中键关闭、菜单和快捷键、窗口按钮、Pack 状态及原命令。 |
| Kitbasher | 菜单下的圆角视窗铺满整个编辑区。两组横向工具和右侧大纲上沿对齐。没有节点属性时只保留大纲。底部动画浮条向上展开，左下统计和右下 XYZ 轴随之上移。 | 保留 7 DIP 宽度调整区、属性区展开时的分隔条、场景树多选与事件订阅、材质绑定、引用节点、动画回放及时间线。 |
| Batch 1 共用 `EditorHostView` | 顶部菜单下方是完整圆角场景，右侧工作面板和底部动画浮条可分别收起。展开动画时，统计和坐标轴随浮条上移。 | 共用原 `SceneObjectView`、视图模型、图形宿主、播放命令和时间线实例，保留侧栏宽度调节。 |
| Super View | 左上角独立变换工具栏，右侧保留场景与工作页、META 选中条、108 DIP 可换行字段标签和响应式 X/Y/Z 输入。 | META 原属性类型、警示绑定及查看／编辑路径，复用宿主解析和效果实现。 |
| 关键帧编辑器 | 帧号与保存固定可见，帧参数使用侧栏表单。 | 时间线、当前帧选择、路径及保存命令。 |
| 骑乘动画编辑器 | 骑手和坐骑相关表单、重置与预览按钮统一节奏。 | 骑手／坐骑资源筛选、附加骨骼、预览和重置。 |
| 动画迁移工具 | 主任务页和场景标签，与原选取和输出操作相邻。 | 源／目标骨骼、映射按钮和迁移命令，保留独立 `BoneMappingWindow`。 |
| 骨骼编辑器 | 一页内显示骨骼树、向量输入和骨骼设置，固定滚动槽和常用按钮。 | 折叠前后卡片宽度，选中骨骼、变换绑定及设置。 |
| BMD 编辑器 | 顶部工具、左侧工具轨、右侧场景树与属性、底部状态均可独立收起。 | 保留打开、保存、编辑、撤销／重做、添加和相机等原操作。收放浮窗时视口大小不变。 |
| CSC 编辑器 | 左上工具带和左侧工具轨、右侧场景树与属性、下方可调高度的时间线分别悬浮在场景内。 | 保留原相机 `242×258` 舷窗及圆形裁剪、曲线 TimeBar、Click 撤销／重做及命令启用绑定。 |
| VFX 编辑器 | 文件操作与画质选项在左上方，特效树和属性曲线分列两侧，播放和预览操作位于底部。空场景隐藏无内容的面板。 | 粒子预览、CurveEditor 原两行结构、画质绑定与快捷键。 |
| 贴图预览 | 贴图画布与五通道缩略图及信息分卡，顶部为扁平浏览工具。 | 通道切换、透明显示、缩放及贴图详情窗口，普通文件打开路径可在已启用状态下立即应用。 |
| TWUI | 画布、层级与编辑部分适配成独立可读区域。 | 原 TWUI 文档、层级和画布操作。入口在宿主的调试配置注册，Release 渲染器可单独包含该类型用于诊断。 |
| 文本编辑器 | 文档卡、单色 Open／Save 工具带、紧凑的语法选择下拉。 | XML、TWUI、VariantMesh、Anim 等复用同一视图；AvalonEdit 原语法、撤销、搜索和折叠；支持主窗、嵌入和独立窗口。 |
| 动画包 | 左侧文件过滤与文件列表，右侧嵌入的文本工具带和代码区。 | 正则校验、选择、缓存，嵌入文本沿父卡边界，保留同一文本组件。 |
| 元数据编辑器 | 左侧标题、条目、操作与强调保存，右侧描述和属性，沿用 Super View 属性模板。 | 属性验证、原条目编辑动作、选择和保存命令。 |
| 音频编辑器 | 32 DIP 菜单栏，探索器与编辑面分卡，文件项目树、过滤与 Sound Engine。 | 原 XML 工程、快捷键、Wwise 节点与媒体选择、播放命令、只读波形进度。 |
| 音频浏览器 | 左侧过滤、语言折叠、Wwise 树和共用音频传输栏，右侧对象详情。 | 语言和对象绑定、Wwise 层级、当前时间和原播放逻辑。 |
| 战役动画集 | 单色文件／历史工具带，单行生成与冻结动作，状态列表加持久元数据、姿势和挂点表。 | Campaign BIN 载入、生成、冻结、引用、骨骼、表格编辑与撤销／重做。 |
| 音乐项目 | 文件与 Build 工具带，空态和已载入的表单、分卡与子视图使用一致色板。 | 项目加载、撤销／重做、Build、被选择子视图和原表单。 |
| 音乐脚本查看器 | 函数、触发器／变量／字符串／调用数据，以及伪代码／指令三块卡片。 | 原音乐 DAT 解码、表格筛选和只读代码视图。 |
| 动画批量导出器 | 16 DIP 外边距，`*` 高度的 Pack 清单卡与 `Auto` 高度的底栏，输出格式 196 DIP，应用按钮最小宽 104 DIP。 | 原 Pack 选择、当前项目排除提示、格式项与应用命令。 |

### 已适配独立窗口

| 窗口 | 布局与原操作 |
| --- | --- |
| `SettingsWindow` | 各页使用常规字重，标签栏不画底线。常规、Pack 文件、视口和存储按内容分组，标签、分组与底部操作区间隔 12 DIP。所有标签页沿用「常规」打开时的窗口尺寸，短页保留空白，长页在内容区滚动。保存与恢复默认设置等宽等高，切页时位置不变，沿用宿主的点击行为。 |
| `SaveDialogWindow` | 14 DIP 客户区留白，路径、格式与 LOD 配置分组；LOD 表与勾选对齐，保留浏览、保存和取消。 |
| `ImportWindow` | 统一字段、圆角 `FieldSection` 展开区和右侧导入按钮，保留被选文件、导入器配置和原执行命令。 |
| `ExportWindow` | 系统路径、导出器、选项卡和右侧导出按钮，保留路径浏览与原命令。 |
| `MeshFitterWindow` | 双骨骼树卡、28 DIP 标题、分隔线、搜索与已使用骨骼筛选，保留适配确认。 |
| `ReRiggingWindow` | 与网格适配共用 `BoneMappingView` 布局并沿用原重绑提交。 |
| AnimationReTarget 的 `BoneMappingWindow` | 使用同一骨骼树适配，保留动画迁移的独立确认和应用回调。 |
| `PackFileBrowserWindow` | 和主窗口共用 `PackTreeLayout`、层级线、文件图标和搜索框，省略重复标题和外卡片。保留筛选、选择与双击。 |
| `SavePackFileWindow` | 复用同一文件树，保留简化的右键菜单及原文件名绑定。保存按钮使用常规字重，并与输入框对齐。 |
| `NewPackFileWindow` | 对齐原输入和动作区，保留新建与取消。 |
| `TextInputWindow` | 约束宽度、保留原输入内容，两个按钮各据一侧，沿用确认和取消结果。离屏用例检查输入框、主题按钮与布局恢复。 |
| `SelectionListWindow` | 圆角列表、全选／取消全选与水印过滤，保留列表选择、确认和绑定。 |
| `PhotoStudioWindow` | 原表单与拍照按钮内收，仍通过宿主截屏命令和渲染选项执行。 |
| `PinToolWindow` | 列表与现有固定动作按通用窗口样式布局，保留选择和原按钮。 |
| `RenderSettingsWindow` | 渲染表单使用主题字段面和统一间距。颜色控件留在原容器，参数通过原绑定即时应用。 |
| `NewMetaDataEntryWindow` | 条目类型列表使用圆角列表和统一选择样式；宿主用双击提交类型。 |
| 战役动画集的打开、生成、添加状态和另存为 | 统一列表筛选、文件名、路径和空列表提示。保留状态值、生成选项与校验。 |
| 动画重定向保存、Kitbash 顶点调试 | 区分保存当前动画和批量处理。顶点表使用主题色、固定编号列和数据计数。 |
| 报告、异常、长任务和更新 | 区分报告级别、折叠异常详情、显示任务进度，保留复制、取消及更新命令。 |
| 音频项目相关对话框 | 统一路径、Wwise 配置和主操作，显示音效库计数及空列表提示。 |

## 技术路线

### 插件入口和设置生命周期

程序集特性 `[AssetEditorPlugin(typeof(AppearancePlugin))]` 指向宿主 `AssetEditorPlugin` 子类。`ConfigureServices` 注册 `AppearanceTheme` 单例。`Register` 调用 `AddSettings<AppearanceSettings, AppearanceSettingsPage>()` 和 `AddStartupTask<AppearanceStartupTask>()`。BetterUI 的唯一设置入口为 **设置 → 插件设置 → BetterUI**。启动任务从宿主 DI 取设置并调用 `Apply`。清单、插件和设置键沿用 `better-ui`。

宿主通过 `ApplicationSettingsService` 管理 `ApplicationSettings.json` 的 `Plugins.better-ui`。schema 版本为 1，包含 `Enabled`、`Preset`、`Accent`、`Density` 和 `FontScale`。`HiddenKitbashPanels` 记录 Kitbash 收起的面板，`HiddenViewportPanels` 按编辑器保存其他视窗的收起状态。枚举按名称序列化，`Normalized()` 限制参数。`JsonExtensionData` 保留额外字段，识别到更高版本的 schema 时禁用编辑。

宿主把独立的设置副本绑定给 `AppearanceSettingsPage`。该页仅给内部容器设置视图模型。外观更改立即应用到真实界面，成功后才更新副本。「一键恢复 AE 原生界面」将 `Enabled` 设为 `false`，同样要点宿主的「保存」才会保留。切换标签或模板触发的 `Unloaded` 不撤销更改。

v0.80 和 v0.81 的保存按钮先在 `Click` 中关闭窗口，再执行 `SaveCommand`。宿主把副本写回原设置对象，负责文件写入和提示。插件在 `Closed` 后通过 Dispatcher 延迟检查该对象，保留宿主已提交的值，未提交时还原打开时的外观。宿主禁写时只保留本次会话的修改。

### 资源覆盖与原画刷回退

1. `AppearanceTheme.Apply` 统一在拥有 WPF `Application` 的 Dispatcher 上执行。`HostTheme.Capture` 按当前主题检查 `MergedDictionaries` 前四项来源。即使宿主版本与构建基线不同，或无法读取版本，BetterUI 也会尝试应用主题。设置页显示当前版本和已核对的基线。清单的 `assetEditorVersion` 由 `Plugin.props` 从构建所用的宿主工程读取，版本差异提示由 AssetEditor 负责。
2. 前四项依次为 `ColourDictionaries/<Theme>.xaml`、`Themes/ControlColours.xaml`、`Themes/Controls.xaml`、`Common/ValueConverters/CommonConverters.xaml`。`HostTheme` 检查 101 个 `AColour.*` 色值，验证 `HostBrushMap.json` 对应的 101 个调色板画刷和 262 个控件画刷的键与 `SolidColorBrush` 类型。基线中的空透明标记及 Markdown 拼写错位有显式映射。出现未知源键或结构漂移时报告兼容性问题。`HostTheme.LoadMap()` 通过保留的根命名空间读取 `Editors.Appearance.Theme.HostBrushMap.json`。WPF 字典的包 URI 使用新程序集名 `/BetterUI;component/`。
3. `ThemeOverlay.Dictionary` 附加到宿主合并资源末尾，其内部子字典保存随设置更换的主题标记。每个纳入覆盖的宿主画刷键都使用 `SolidColorBrush.Color` 绑定代理，数据源索引器来自同一 `ThemeBrushState`。`StaticResource` 捕获的是代理对象本身，换主题或停用时无需替换已捕获的引用，代理的颜色会跟随状态更新。
4. `ThemeStyles` 在有宿主基础样式时使用 `BasedOn` 来继承原触发器和默认值，主题替换多由 `ThemeBrushState.IsActive` 条件开启。`StaticResource` 捕获的派生样式也能在停用后退出主题分支，恢复宿主表现。既有命名样式和原控制模板在停用后由宿主字典解析。
5. `MergedDictionaries` 监听器比较宿主四个字典的对象身份。宿主换主题时分多次更新字典，`DispatcherPriority.Background` 合并刷新。刷新重新捕获配色，必要时把覆盖字典移回末尾。`Controls` 被替换或刷新失败时终止适配并回退。停用时先撤销树布局、输入订阅和代码渲染，再把代理颜色还原至当前宿主快照并摘下覆盖字典。原生捕获失败时有最近一次已验证配色兜底。

### 可逆的视图事务

`LayoutEdits` 按对象和依赖属性去重，保存先前的本地值、有效来源与需要反向执行的动作。

| 操作 | 正向与还原 |
| --- | --- |
| `Set`／`Resource`／`Bind` | 只处理可安全替换的属性。`SurfaceAdjustment` 记录本地值及写入值，撤销时尽量不覆盖宿主在运行中接管的值；原先未设置的本地值通过清空恢复。 |
| `OverrideResourceValue` | 对本地动态资源使用 `SetCurrentValue` 暂时覆盖有效值，保留不可重用的 WPF 内部表达式。撤销通过 `InvalidateProperty` 重新求值，且跳过数据绑定。普通属性仍由 `Set` 跟踪。 |
| `SubstituteBinding` | 有意替换绑定时保存同一个 `BindingBase`，撤销时用 `BindingOperations.SetBinding` 恢复。局部 `ReplaceResourceReference` 仅用于已知原键的点位。 |
| `Move`／`MoveToContent`／`MoveToChild` | 记录原 Panel 与索引，拆下同一子元素放入新宿主，并在撤销时先清空新槽再插回原位置。保留 Grid 位置、边距和绑定的独立撤销记录。 |
| `WrapContent`／`Gate`／`Replace` | 在一个事务里保存原内容。`Gate` 用继承原 Grid／DockPanel 槽位的边框包住同一对象；撤销按原索引复原。 |
| `InsertItem`／`RemoveItem`／`MoveItem` | ToolBar 和其他 ItemsControl 保存原控件实例及准确索引，按逆序还原。新图标的可视对象与原命令按钮分离，因此保持 `Click`、`Command`、快捷键和源数据。 |
| `OnRestore`／`Restore` | 记录事件、订阅、样式或需要自定义复原的资源，按 LIFO 顺序释放。每个视图独立建立事务，结构不匹配或抛错时恢复该视图的编辑，其他已适配视图继续工作。 |

### 活跃视图发现与窗口生命周期

主窗适配由 `EditorSurfaceStyles` 监看标签的 `LayoutUpdated`。从 `EditorsTabControl.Template.FindName("PART_ItemsHolder", tabs)` 取得原缓存 Panel，按当前 `SelectedItem` 找可见、内容对象同一的 `ContentPresenter`，再取得直接子 `UserControl`。时序允许先出现 presenter、下一次布局才生成视图。Batch 2 和 Batch 3A `TryApply(view)` 检查当前主题活动、已加载状态和完整类型名，用实例字典保证幂等。注册每个实例的 `Unloaded` 清理和还原，同时支持启用时处理先前已打开视图。清理与主窗缓存的切换／关页行为一起验证。

`Loaded` 在 WPF 中是 direct routed event。仅为一个 `UserControl` 类型注册类处理器，并不能保证模板实例的祖先链设有 `SubtreeHasLoadedChangeHandler`，也不能覆盖原 Presenter 晚一拍才生成子视图的情况。`TexturePreviewView` 的实际入口没有 GridSplitter，曾经只有预览窗口被事后扫描到，外观启用后打开 DDS 时不应用。主窗活跃 presenter 的重复扫描解决这个入口，分隔槽数量不参与视图发现。实例卸载仍做对称清理。

`WindowChromeStyles` 在启用时枚举 `Application.Windows`，对未来 Window 使用宿主级 Loaded／Unloaded 跟踪。独立 `TextEditorView` 可在窗口布局更新时发现。窗口级 `LayoutEdits` 管理客户区、活动焦点样式、标题栏及 `StandaloneDialogStyles` 的改动。BetterUI 设置页使用局部配色，停用后仍可在原位置重新启用。

### 工作区卡片与分隔槽

`AppearanceWorkspaceCard` 在原生 Grid 内同时覆盖标签行和内容行，切换文件时外框位置保持不变。`WorkspaceSurfaceLayout` 只负责内容裁剪和分隔槽反馈。`PART_ItemsHolder` 保留原生缓存，用 `Nonzero` 合并圆角主面、侧面和分隔槽。Kitbasher 和 Batch 1 的场景均使用完整宽度。浮窗的分隔条只跟随相应面板。Batch 2 和 Batch 3A 提供 `Surface`、`RightGutter`、`BottomGutter`，按 `round(DIP × dpiScale) / dpiScale` 对齐边界。`AppearanceWorkspaceSurfaceBounds` 为分隔槽提供位置和尺寸，不绘制边框。

`SplitterEdge.Highlight` 在归一化坐标 `(inward, along)` 上构造闭合曲面。`inward = 0` 为外边，`along ∈ [0,L]` 沿边。前缘取 `across = inward`，后缘取 `across = width - inward`，竖边投影到 `(across, along)`，横边投影到 `(along, across)`。前缘与横向标志异或时外弧逆时针，其余顺时针，内弧沿反方向回接。完整圆角的起段从顶点 `(r,0)` 到切点 `(0,r)`，外弧半径 `(r,r)`，内弧与外弧共享圆心和端部顶点，截面厚度在切点为 `t`，在顶点为 0。横边内椭圆在 WPF x/y 轴取 `(r,r-t)`，竖边取 `(r-t,r)`；终段镜像到 `L`。直边从切点接到另一角切点，内边连接 `(t,rStart)` 与 `(t,L-rEnd)`。一个冻结的 `StreamGeometry` 一次填充，圆弧和直边切口共用同一条路径。

圆角先限制到 `min(width,L/2)`，半径 ≤0.5 DIP 当作零，`t` 在有圆角时夹到 `r-0.01`，避免内弧半径为零。完全方角直接用原实色笔刷。至少一端有圆角时，绝对坐标线性渐变沿长度在首尾圆角顶点为透明，在 `rStart/L` 和 `1-rEnd/L` 进入同色满不透明段；零圆角端保持满色到端点。画刷保留选色和原不透明度。覆盖层没有命中测试，追随卡片量测和原 GridSplitter 的 `IsMouseOver`／`IsDragging`。四向几何、渐变采样和零半径由 `SplitterEdgeTests` 检查。

### 检查器切换和代码色彩

`InspectorTransition` 订阅 `ContentControl.Content`。变化时同步为检查器主体设 `Opacity=0` 和 `IsHitTestVisible=false`，屏蔽同一轮 measure 中先出现的未处理模板。`Generation` 与捕获的选中内容共同防止过期刷新。只有实现 `IViewProviderGeneric` 的选中项声明的类型、对应 `DataContext`、有效 measure/arrange 同时匹配时才提交适配。在 `LayoutUpdated` 等待就绪，`ContextIdle` 最后尝试并在无法物化时记录诊断。旧视图撤销后新视图可见，所有路径在匹配的 generation 上解遮挡。`KitbashInspectorTabs` 搬运原页内容，保留材质的解析和本地绑定；此机制能区分相同类型视图在选择变化时对应的不同模型。

`CodeEditorStyles` 维护使用 WPF AvalonEdit 的实例，并使用代码区 `CodePalette` 区分背景、行号、选择边界和文本色。`SyntaxColours` 是追加到实际 `TextView.LineTransformers` 的 `IVisualLineTransformer`。内置 `HighlightingColorizer` 存在时放在其后，且在选择渲染前处理已生成文本运行，为原色相分组提供合适的 Dark／Light 对比。`TextDocument`、语法定义、搜索、折叠和撤销栈是原实例。主题变化失效行缓存，撤销时移除自己的 transformer 和资源调整。文本与只读音乐脚本共用色板。

### 真实宿主离屏验证

- `Test.BetterUI` 执行 NUnit/WPF 单元测试，真实宿主用例按场景启动 `Test.BetterUI.Renderer`。渲染器使用 Release AE 的插件加载器和编辑器管理器，读回启动路径、宿主和插件 SHA-256、内置插件、编辑器与窗口类型。图集加载从 ZIP 解出的程序集。测试用例通过程序集元数据读取插件构建输出，便于与图集哈希核对。
- `EditorFixtures` 与 `DocumentEditorFixtures` 建立 Karl Franz、动画、材质与贴图、示例 Pack、XML/TWUI、META、Campaign BIN、音乐项目／DAT、音频项目及 Wwise 对象夹具。动画和音频测试可使用合成 PCM 及内存序列化载入，真实游戏音频库与设备为实机检查范围。标准窗用原类型和数据模型创建。实际会阻塞离屏的已知 Win32 模态入口记入报告。
- `CaptureSurface` 先按 WPF 实际尺寸量测。3D 子视口从 `D3D11Host` 的 `RenderTarget2D.GetData` 取真实像素，在拍摄时临时放到对应 `Image.Source`，完成后还原原 `D3DImage`／`ImageSource`。系统边框窗口可通过 `NativeWindowFrame` 合成 `PrintWindow` 的窗框。整窗图按 1600×900 生成，192 DPI 特写以高 DPI 重新栅格化 WPF，可按场景进一步放大。Popup 是实际 WPF 视觉树；音频菜单离屏时用短期打开绑定保持其可绘制，操作系统前台交互留给实机。
- `LayoutAudit` 按可见区和滚动裁剪核对有限尺寸、同级按钮覆盖、文字截断、卡边、1 DIP 框、透明 7 DIP 槽、窗体留白与已知控件几何。`PaletteAudit` 核对可解析实色背景上的启用文本，普通文字 3:1，Pack 状态、AvalonEdit 代码与行号 4.5:1。Dark 对近中性色大面积亮底和过亮分组边框另设门限。Popup 单独按自己的视觉根扫描，装饰像素、3D 颜色和系统标题栏不按普通文字配色判断。
- `NativeLayoutSnapshot` 对缓存身份、父子归属和顺序、Grid 行列对象和跨距、既有绑定与表达式、动态资源、命令及遮挡属性做恢复断言。对话框另比较窗口样式／客户区、`ItemTemplate` 等本地值。宿主按尺寸重制的水印 VisualBrush 核对原标记、前景和内容，允许宿主创建新实例。活动态、停用、停用后再启用、关页、切页与已打开窗口应用都各有用例。

## 改动位置与行为

### 工程、入口及设置页文件

以下路径相对于 BetterUI 仓库根目录。

| 文件 | 职责与维护点 |
| --- | --- |
| `Directory.Build.props` | `AssetEditorDir` 指向 `TheAssetEditor/`，`DevPluginsDirectory` 指向 `DevPlugins/`。导入子模块的共享构建和语言资源规则。 |
| `BetterUI/BetterUI.csproj` | 声明 WPF 插件身份，引用两项宿主项目并导入 `Plugin.props`，生成清单并镜像到 `DevPlugins/better-ui/`。 |
| `BetterUI/AppearancePlugin.cs` | 程序集插件入口、DI、插件设置页和启动任务注册。 |
| `BetterUI/Language_Cn.json` | 简体中文键表，覆盖预设、密度、恢复、状态及宿主保存提示。 |
| `BetterUI/Language_En.json` | 英语键表。与另外两份共享键和格式参数。 |
| `BetterUI/Language_Fr.json` | 法语键表。全量测试检查三份键相同且值非空。 |
| `BetterUI/Settings/AppearanceSettings.cs` | schema、枚举序列化、默认值、字体缩放规范化与设置复制。 |
| `BetterUI/Settings/AppearanceViewModel.cs` | 外观草稿、即时应用、未保存还原与恢复原生界面。 |
| `BetterUI/Settings/AppearanceSettingsPage.xaml` | 内嵌设置页的控件、局部样式和保存提示。 |
| `BetterUI/Settings/AppearanceSettingsPage.xaml.cs` | 接收宿主设置副本，更新局部配色，监听宿主设置窗口关闭。 |

### `BetterUI/Theme/` 文件清单

| 文件 | 职责与主要键 |
| --- | --- |
| `AppearanceTheme.cs` | 主题事务入口、宿主基线捕获、覆盖字典生命周期和刷新、异常回退。 |
| `AppearancePalette.cs` | 明暗与强调色、派生交互色、密度／字体计算、宿主键的逐项覆盖、`ThemeFrame`。 |
| `ThemeOverlay.cs` | 可绑定 `SolidColorBrush` 代理、`ThemeBrushState`、激活标志、资源层及视图适配器恢复顺序。 |
| `ThemeStyles.cs` | 安装通用资源和派生宿主样式，提供各套 XAML 工厂、焦点样式、局部输入和树行样式的派生方法。 |
| `HostBrushMap.json` | 固定基线的 `PaletteBrushes` 与 `ControlBrushes` 到 `AColour.*` 源键映射。 |
| `CodePalette.cs` | 代码区背景、文字、行号与保留语法色相的映射。 |
| `KeyboardFocusAppearance.cs` | 通过 WPF InputManager 区分指针和键盘导航，切换焦点装饰器状态。 |
| `ComboEditorPadding.cs` | 计算可编辑 ComboBox 中给下拉箭头和可编辑文本保留的内边距。 |
| `FileNameConverter.cs` | 从文件路径提取显示名，保留原绑定，并配合完整路径说明。 |
| `HeaderIconConverter.cs` | 将宿主原标题图标数据转换为模板需要的值。 |
| `TexturePathPlaceholder.cs` | 解析材质输入的可读占位显示，同时避免代写原路径绑定。 |
| `ControlTemplates.xaml` | 基础按钮、切换、输入、校验、水印、菜单容器、滚动或焦点模板。包括 `CheckChrome`、`RadioChrome`、`EditableComboChrome`、`ComboItemChrome`、`AnimationFilterChrome` 和 `AppearanceKeyboardFocusVisual`。 |
| `WorkspaceTemplates.xaml` | `WorkspaceTab`、窗口按钮、Pack 搜索与状态栏、`GutterSplitter` 及 `PaneSplitter`。 |
| `PackTreeTemplates.xaml`、`PackTreeElements.cs` | 主窗口根节点按来源显示图标。游戏资源（`IsCaPackFile`）用手柄，文件夹项目（`SystemFolder`）用带笔的文件夹，普通 Pack 用包裹。当前标记、只读锁和未保存圆点独立显示。长名称保留扩展名，悬停时按需读取完整路径和宿主插件预览。 |
| `PackFileKindConverter` | 文件图标按扩展名、复合后缀和必要的父目录区分模型、贴图、动画、骨骼、材质、音频、场景和代码。VFX XML 与普通 XML 共用图标。保留宿主的排除标记和其他插件注册的图标。 |
| `KitbashTemplates.xaml` | `ToolBand`、`ToolButton`、`ToolbarMenuHeader`、`InspectorLayout`、`InspectorTab`、字段折叠、贴图输入和底部动画／文件浏览模板。 |
| `AnimationEditorTemplates.xaml` | `InspectorContentTabs`、`InspectorTabPanel`、固定侧栏滚动、META 条目、骨骼树、向量输入、`PrimaryAction`、播放与槽位。 |
| `VisualEditorTemplates.xaml` | `VisualTreeItem`、`VisualListItem`、`VisualScroll`、`VisualSearch`、通道卡、树／列表容器。 |
| `DocumentEditorTemplates.xaml` | 文档列表井与原列表内容承载、`DocumentTableRow`、`DocumentTableCell`、只读 `DocumentCode`。 |
| `DialogTemplates.xaml` | `DialogMeshBone` 和 `DialogMeshBoneText`。骨骼层级、源／目标名称与索引绑定继续使用宿主数据。 |
| `MenuTemplates.xaml` | `CompactMenuItem`、自动宽度图标列、快捷键列、子菜单 Popup 和禁用态透明底。 |

### `BetterUI/Compatibility/` 文件清单

| 文件 | 职责与主要关联 |
| --- | --- |
| `HostTheme.cs` | 捕获与验证原生资源字典和画刷，提供设置页显示的宿主版本、基线版本及提交。 |
| `HostWindowStyles.cs` | 找到主窗命名控件，处理标题栏、菜单、Pack 浏览、工作区标签与状态栏，各区域都持有可恢复的布局。 |
| `MainStatusLayout.cs` | 状态栏左侧依次显示 AE 版本号、当前游戏和当前项目，列间距为 20 DIP。版本号沿用原生绑定，字号比左侧其他文字大 1 DIP，颜色相同。右侧保留安全模式提示。切换项目或返回主窗时从 AE 读取语言和游戏设置。直接编辑 Pack 时同时显示保存规则和必要的备份警告。 |
| `EditorSurfaceStyles.cs` | 监看活动 presenter 和编辑器缓存，发现 Kitbasher、Batch 1、2、3A，跟踪工作区框及需还原的表面。 |
| `WindowChromeStyles.cs` | 对已加载及后续打开的 Window 跟踪自绘窗框、焦点和客户区，转接独立窗口适配。 |
| `WorkspaceSurfaceLayout.cs` | 跟踪编辑区边界和分隔槽位置，维护缓存面板的圆角裁剪。 |
| `SplitterStyles.cs` | 原生 GridSplitter 的通用模板、跟踪与对应原厚度恢复。 |
| `SplitterEdge.cs` | 四向圆弧、内椭圆、渐变填充与鼠标／拖动绑定。 |
| `LayoutEdits.cs` | 依赖属性、动态资源、绑定、原 UI 对象、ToolBar 次序和事件的反向操作栈。 |
| `SurfaceAdjustment.cs` | 原／应用本地值快照及有条件恢复。 |
| `PackTreeLayout.cs`、`PackLabelStyles.cs` | 主窗口文件树直接显示在主窗背景上。Git Manager 提供 `GitSidebarTabs` 时，BetterUI 只调整标签外观，保留插件的切换逻辑。独立 Pack 弹窗沿用宿主标签及配色适配。 |
| `InspectorTransition.cs` | 量测前遮挡、generation 与 DataContext 校验，刷新与急停恢复。 |
| `KitbashStyles.cs` | Kitbasher 主布局、工作区、场景、检查器和工具栏适配的入口与资源。 |
| `KitbashViewportLayout.cs` | 原生 3D 控件跨越菜单下方所有行。大纲根据原生 `CurrentEditor` 绑定内容同步收放属性区、分隔条、浮窗背景和可调整边缘。动画浮条与视窗左右及底边相距 10 DIP，展开时保持 3D 渲染尺寸。 |
| `KitbashPanelHandles.cs` | 顶部工具栏、左侧工具栏、视窗选项、大纲和属性、动画栏、统计及坐标轴各自常驻一个收起箭头。隐藏后在对应边缘留恢复箭头。箭头平时无底色，悬停和按下复用工具栏的 `ToolButton` 模板。动画栏仅保留左侧的整栏隐藏箭头，点击标题文字或标题栏空白处展开和折叠内容。未提供视窗选项时省略对应箭头。通过宿主设置服务保存 `AppearanceSettings.HiddenKitbashPanels`，其余编辑器按类型单独保存到 `HiddenViewportPanels`。默认显示各组，不注册快捷键。 |
| `SceneOverlay.cs` | 让原生 3D 控件跨越菜单以下所有行列，按实际尺寸裁剪圆角。工具、面板和调节宽高的分隔条叠放在场景内，空白区域仍由 3D 控件接收输入。 |
| `KitbashHud.cs` | 接入浮窗时暂时隐藏宿主固定在上角的三项绘制。按场景实际绘制帧数计时，复用 `SceneInformationComponent.BuildStatsText` 的统计口径。下角坐标轴跟随相机矩阵，并把指针位置换算到 `ViewportGizmo.HitTestAxis` 和 `HandleClick` 所用坐标。停用时移除插件组件并恢复原生可见性。宿主升级需复核统计方法和轴的 110 像素范围、35 像素半径。 |
| `ViewportGridStyles.cs`、`GroundGrid.cs`、`Theme/GroundGrid.fx` | 监听编辑器和独立预览中的 `WpfGame` 加载与卸载。仅对已有可用原生 `GridComponent`、相机和渲染引擎的视窗创建独立着色器。复用 `GridRenderItem`，逐帧读取原有的 `ShowGrid` 和 `GridColur`。按屏幕像素计算线宽和抗锯齿覆盖率，保留单位网格和每五格的主线，远处密线逐渐淡出。红蓝地面轴与网格使用预乘透明度，只参与普通绘制。失败、卸载或停用时恢复原生网格。独立窗口中的完整编辑器沿用所属布局，只有原生视窗的预览通过 `AdornerLayer` 放置统计、坐标轴和箭头。 |
| `KitbashInspector.cs` | 根据场景项与视图类型整合检查器和材质容器，保留伴随控件与绑定。 |
| `KitbashInspectorTabs.cs` | 保持一行检查器标签和窄栏横向滚动，管理网格／材质／动画与权重页。 |
| `KitbashMaterialStyles.cs` | 材质、着色器和贴图路径行的间距、布局、水印与主题处理。 |
| `KitbashAnimationPlayer.cs` | 折叠栏、文件选择、单行播放控制与进度，保留原命令。 |
| `AnimationEditorStyles.cs` | 共用 `EditorHostView` 边界，按具体动画编辑器布局工作区、当前页、场景页、滚动与原生恢复。 |
| `AnimationEditorForms.cs` | 动画属性、原按钮、标签、骨骼和场景控件的表单样式、布局及通用主动作。 |
| `AnimationEditorPlayer.cs` | Batch 1 统一播放工具和标题行，保留原宿主播放器、参数和命令。 |
| `AnimationMetadataStyles.cs` | Super View 和 META 编辑器共享的字段标签、验证及 X/Y/Z 布局。 |
| `Batch2EditorStyles.cs` | BMD、CSC、VFX、贴图、TWUI 的实例识别、工具带、菜单与生命周期。 |
| `Batch2EditorLayouts.cs` | 场景、左右栏、时间线、39 DIP 工具轨、贴图通道和主面边界。 |
| `Batch2EditorForms.cs` | 修复局部树、输入和时间线的宿主默认样式回退，主题化控件而保留语义。 |
| `Batch3AEditorStyles.cs` | 九个文档编辑器与窗口内文本实例的分派、工作区信息、工具／动作与停用恢复。 |
| `Batch3AEditorLayouts.cs` | 文本、动画包、META、Campaign、Music Project、MusicDat 与批量导出的卡片与网格。 |
| `Batch3AEditorControls.cs` | 文档表格、列表、树、代码区、内页及滚动控件模板和可恢复样式。 |
| `Batch3AEditorAudio.cs` | 音频菜单、卡片、搜索及工具行、Sound Engine 传输和时间排版。 |
| `CodeEditorStyles.cs` | 将 AvalonEdit 可见运行着色及相关模板接入主题，在停用时撤销。 |
| `StandaloneDialogStyles.cs` | 精确匹配 18 个独立窗口，重用现有控件，对设置、About、LOD、导入导出、骨骼、Pack 与通用对话框布置卡片和动作。 |

### `Test.BetterUI/` 文件清单

| 文件 | 职责 |
| --- | --- |
| `Test.BetterUI.csproj` | NUnit/WPF 配置、真宿主夹具引用、运行时元数据、共享 `OffscreenInput` 编译。 |
| `AppearanceSettingsTests.cs` | DI、设置页注册、无独立菜单、设置小节、缩放归一化及较新 schema。 |
| `InteractionTests.cs` | 键盘与指针装饰器、检查器遮挡与旧选中项、输入校验单轮廓、窄栏标签与原网格。 |
| `LayoutEditsTests.cs` | 本地动态资源原表达式、变更后的重新求值、子项位置和原绑定。 |
| `PluginManifestTests.cs` | 输出目录清单与程序集和宿主版本一致、三语键等价。 |
| `RealHostAppearanceTests.cs` | 运行真宿主样板、Batch 1、Batch 2、Batch 2 实时打开、Batch 3A 和 Batch 3B，核对报告与诊断。 |
| `SettingsDialogStyleTests.cs` | 验证新增按钮、插件页移位、双标签、旧版单页和未知 Plugins 结构，以及启停后控件、绑定与父级的恢复。 |
| `SplitterEdgeTests.cs` | 四向外圆／内椭圆、切点、透明衰减与方角处理。 |
| `ThemeTests.cs` | 跨版本及版本未知时的启动与停用、设置页保存及未保存还原、较新 schema 保护、异常资源保护、静态画刷和样式恢复、跟随 AE、可编辑控件部件、组合框与 AvalonEdit、按键和密度。 |
| `WorkspaceSurfaceLayoutTests.cs` | 分隔槽边界在不同 DPI 下的对齐、满宽和临时坐标夹取。 |

### `Test.BetterUI.Renderer/` 文件清单

| 文件 | 职责 |
| --- | --- |
| `Test.BetterUI.Renderer.csproj` | WPF 渲染程序和 AE 项目引用。构建结束后同步所选宿主的语言文件与启动程序，避免切回旧版时沿用较新的文件。 |
| `Program.cs` | STA 入口、实际 AE 服务和语言装配、模式选择、Capture、报告及图集索引，记录包内实际加载哈希。 |
| `BatchAnimationEditors.cs` | 五类动画编辑器离屏场景和播放、骨骼栏、布局及原生恢复断言。 |
| `BatchDocumentEditors.cs` | 九个文档工具的场景、工具泡、数据绑定、留白校验与图集组合。 |
| `BatchStandaloneDialogs.cs` | 两项 3A 修整、独立窗口渲染及 `DialogLayoutSnapshot`，在窗口打开前后启用、停用并恢复。验证 BetterUI 的标签切换、未保存关闭、原生保存按钮、停用后重开与重新启用。 |
| `BatchVisualEditors.cs` | BMD、CSC、VFX、贴图、TWUI 场景，核对视口、工具轨、Popups、Tab 切换和原生命令。 |
| `ScenePanelCases.cs` | 逐组检查浮窗和常显箭头的边界、命中、隐藏和逆序恢复，检查收放前后渲染尺寸及全部隐藏时场景中央的鼠标命中。 |
| `CaptureSurface.cs` | 离屏窗口、Dispatcher 帧、1600×900 样图、192 DPI 特写、真实 D3D 像素与 Popup 合成。 |
| `DialogCases.cs` | 枚举实际宿主窗口类型，按构造参数准备依赖并识别已知 Win32 模态入口。 |
| `PluginBrowserFixture.cs` | 为 Browse 提供固定 HTTP 响应和独立的插件、待处理变更及缓存路径。 |
| `DocumentEditorFixtures.cs` | 装入文本、动画包、META、音频、Campaign、音乐数据及导出 Pack。 |
| `EditorFixtures.cs` | 注册样例 Pack／RMV、动画、材质、贴图及各编辑器数据。 |
| `LayoutAudit.cs` | 检查控件尺寸、位置、属性栏标题和标签的实际字重，对比 Pack 状态，通过 `BindingTrace` 收集绑定错误。 |
| `MaterialValues.cs` | 捕获 Karl Franz 样例材质、着色器和路径数据，验证真实编辑改变值。 |
| `NativeLayoutSnapshot.cs` | 缓存、树结构、原绑定、原动态资源、原生属性与命令身份。 |
| `NativeWindowFrame.cs` | Win32 窗口边界和系统标题栏像素读回及合成。 |
| `OffscreenInput.cs` | 只对离屏 PresentationSource 注入 WPF 鼠标、键盘和悬停，检查焦点装饰器。 |
| `PaletteAudit.cs` | 匹配可见的实色面、文本与代码，对比度和 Dark 亮面门禁。 |
| `ShowcaseAnimation.cs` | Kitbasher 动画样板与 Popup 特写，包括骨骼附加下拉、播放器及交互。 |

### 构建和渲染脚本

| 文件 | 职责 |
| --- | --- |
| `scripts/render-views.ps1` | 解包、对比 Release DLL、启动独立渲染、处理超时并记录哈希。可用 `-PackagePath` 指定 ZIP。 |
| `run.cmd` | 从仓库根目录构建宿主和解决方案，设置 `ASSETEDITOR_PLUGIN_PATHS` 后启动 `AssetEditor.exe`。 |

### 宿主敏感锚点和适配原因

| 视图或资源 | 基线上的易变点 | 适配策略与升级时的检查 |
| --- | --- | --- |
| `AssetEditor/App.xaml`、宿主主题字典 | 多个静态捕获的画刷和键控样式，换主题时依次重置多个字典。`ComboBoxItem.ItemView` 与 `ItemsView` 拼写不一致，另有 Markdown 画刷拼写错位。 | 对照四字典顺序、类型和键，保留代理并补兼容别名，换主题后检查一次连贯刷新。 |
| `MainWindow.xaml`、通用窗口样式 | 标签模板的 `PART_ItemsHolder` 承担编辑器缓存；主标题和窗口自绘标题分属不同模板命名域；工具栏溢出部件可留下小块原生外观。 | 保持缓存和事件 Setter，检查标题 `titlebar`、标签或关闭键、Pack 状态、窗口按钮可用性与原生命令。Z 顺序、标签缺口、空态和拖动槽均重测。 |
| `KitbasherView` 与 `SceneExplorerView.xaml` | 原场景树卸载会解除宿主订阅。局部触发器硬编码普通节点白字和引用灰字。 | 保持原树挂载，派生局部样式并以动态正文／次要色换色。验证参考节点、上下文菜单、多选和撤销。 |
| `SceneItemEditorView`、RMV／材质检查器 | VM 的 DataTemplate 后生成且选中对象可迅速变化。路径行有既有占位、校验、浏览按钮和长文字。本地 Combo 附加骨骼依赖原可编辑部件。 | 用遮挡与 generation 协调；从同一 `ContentControl` 和原材质控件重排。验证窄侧栏、着色器、编辑路径、清除、文件名折叠和真实下拉选择。 |
| Kitbasher 动画栏 | 原传输按钮、时间线、路径状态与弹出文件筛选散布在多个 Grid。 | 折叠时 26 DIP，展开后还原按钮命令与时间轴、选取和进度，零帧隐藏填充。 |
| Batch 1 `EditorHostView`、`SceneObjectView` | 五个入口共享外层 UserControl，真正的视图类型靠内部 `EditorView` 识别；场景插入与播放器容易改变原槽位。 | 维持宿主实例，按内部类型分派。检查场景页和工作页选择、底部动画栏和 3D 区不脱离渲染。 |
| Super View／META | `FieldName` 可以绑定在 `Label.Content` 或内层 `TextBlock.Text`。部分路径携带原验证装饰器，Vector 输入受原固定宽限制。 | 保留原标签和绑定，允许字段名换行。检查无效值的边框和警示、位置与朝向的 X/Y/Z 输入及停用还原。 |
| 关键帧、骑乘、骨骼、迁移 | 关键帧操作需要固定；骑乘重置取原命令；骨骼折叠一旦移除槽位会使宽度跳动；迁移共享映射窗口。 | 保留帧、主／源目标、设置和进度；检查长骨骼名称、折叠宽度、旋转输入、映射窗口确认与原生恢复。 |
| `BmdEditorView.xaml` | 本地「添加」菜单样式及工具栏结构会优先于全局 MenuItem，工具按钮部分内置图标。 | 动态派生工具带，逐个应用紧凑添加项；确认新增项绑定、工具轨留位、命令动作和模板恢复。 |
| `CscEditorView.xaml` | 局部输入和树行缺少 `BasedOn`，硬编码浅字。Undo/Redo 有 `Click` 路径且启用状态用 `CanUndo`／`CanRedo`。舷窗 `242×258` 及曲线层依赖原父容器。 | 保留两个 GridSplitter、ViewPort 父子和相机组，以启用绑定识别原按钮。验证 WPF 命令与 Click、舷窗裁剪、真实相机动作、时间线和局部树。 |
| `VfxEditorView.xaml` 与 CurveEditor | 本地样式缺少宿主基样式，画质和材质分组可能落回默认高亮。CurveEditor 有标题／内容两行。 | 延伸原曲线容器并保留两行，检查工具带画质的 Col 布局、曲线和粒子运行状态。 |
| `TexturePreviewView.xaml` | 无 GridSplitter，视图在活动 ContentPresenter 后生成，单靠类级 Loaded 可能漏掉普通文件路径。通道预览／详情另有本地布局。 | 活跃缓存扫描与视图实例生命周期补齐 DDS／PNG／JPEG，检查五通道、窗口和连续切换，不添加虚假拖动槽。 |
| `TwuiMainView.xaml` | 编辑类型可单独存在，宿主 Release 的普通注册不暴露其调试入口。 | 保持调试入口约束，渲染验证画布和树，对生产菜单的常规注册计数单独检查。 |
| `TextEditorView.xaml` | AvalonEdit 由 `SystemColors` 和原 syntax 配色主导。原 Toolbar 分别在独立、标签和嵌入路径使用。 | 配色独立于语法文档；对父容器判断是否新增卡边，测试格式选择、折叠、撤销、搜索与恢复。 |
| `AnimationPackView.xaml` | 原水印行为重绘 TextBox.Background 的 `VisualBrush`，正则失败有反馈，右边为实际嵌入的 `TextEditorView`。 | `AnimationFilterChrome` 直接绘制主题水印，并保留 `FilterValid`、事件和验证；嵌入工具带继承父卡片边界。 |
| `MainEditorView.xaml`（AnimationMeta） | 原条目列表与描述字段中存在每行原生分隔，模板由属性规格描述。 | 保持校验和编辑命令；检查选择、长标签、轴输入、保存及主题切换。 |
| `AudioEditorView.xaml` 与 Sound Engine | 原 Menu 布局较矮，宿主 MenuItem 禁用触发器绘制亮灰条。音频选项与原波形控件依赖原命令、绑定和尺寸回调。 | 替换角色模板、透明禁用底色，菜单保留打开绑定；播放器复用 `SizeChanged` 和宿主音频命令。核对菜单真实行、选项和遥测时间。 |
| `AudioExplorerView.xaml` | 语言使用旧 Expander，点击树条目含浏览与详情联动。 | 使用同一折叠外观和 Sound Engine 模板，核对语言、筛选、Wwise 展开选择与详情。 |
| `CampaignAnimationSetEditorView.xaml` | `SectionGroupBoxStyle` 缺少边框模板，特定动作原局部宽度会让中文换行。 | 派生原分组模板，操作固定单行，检查 BIN、引用、保存与状态表滚动。 |
| `MusicProjectEditorView.xaml` | 空态提示局部样式仅控制可见性，子视图随加载状态惰性生成。 | 保留空态可见逻辑并补主题色，同样检查已载入的嵌入视图与 Build。 |
| `MusicDatEditorView.xaml` | 原上下数据表和右侧代码 Tab 具有各自滚动与源绑定。 | 保留 Tab、函数、选择和原布局槽，检查表头、伪代码、指令与免责声明。 |
| `AnimationBatchExportView.xaml` | 原 Pack 组与输出命令在同一短表单，宿主通过绑定决定候选与当前项限制。 | 保留清单组、ComboBox 和原按钮，以星号／自动行重排；测试多 Pack 清单、底栏位置和还原。 |
| `SettingsWindow`／`SettingsView.xaml` | v0.81 将部分设置拆到单独标签。视口把渲染和相机放在同一张网格，存储用堆叠面板排列文件夹与日志。 | 按标题和分隔符分组，保留控件和绑定。按 `SaveCommand` 识别保存按钮，同排左侧为恢复默认设置。按 `PluginList`、`PluginBrowser`、`PluginSettingsPages` 定位列表。复核切页后的高度、按钮对齐、插件页延迟加载及关闭主题后的原布局。 |
| `AboutWindow` | Help → About AssetEditor 使用宿主窗口框架、三项外部命令及关闭按钮。 | 按主题度量调整操作区高度，保留原命令和 Enter／Esc，核对深浅主题及关闭主题后的恢复。 |
| `SaveDialogWindow.xaml` | DockPanel 次序决定 LOD 表、勾选与操作区；LOD 布尔列原本取系统默认模板。 | 用原 Grid 和显示器套卡，布尔列派生模板，按原索引还原，检查路径浏览、保存和取消。 |
| `ImportWindow`／`ExportWindow` | 字段标签列与冒号分列，导入器使用原 Expander 及其内容，导出器设置由 ContentControl 生成。 | 保留字段和选项宿主，仅调整可见布局、原设置内容和主按钮。验证实际 PNG 导入器和空设置的 DDS 导出器。 |
| `BoneMappingView.xaml` 及三个宿主窗口 | MeshFitter、ReRigging 和 AnimationReTarget 窗口共享此树。左树项绑定的 `BoolToColour_white_gray` 固定白／灰，原标题带下划线。 | 通过命名绑定定位源树，保留 `Children`、映射索引和已使用筛选，改用动态正文／次要文字。CustomWindowStyle、原按钮、`Result` 和 `ApplySettings` 需分别验证。 |
| 浏览和保存 Pack 窗口 | 两窗共享 Pack 浏览用户控件，保存另有文件名。 | 在原网格位置放卡、保留行为与事件，检查保存名、筛选、双击和 `DialogResult`。 |
| 新建 Pack／文本输入／列表选择 | 选取和确认位置各异。列表筛选的 `TextBoxExtensions.Watermark` 会按尺寸重建 VisualBrush；文本按钮若都靠右会重叠。 | 在不同原行位内设置主动作，依赖宿主提交。列表水印通过原附加属性读取，运行时停用后检查真实水印及原行为。 |
| PhotoStudio／PinTool | 原相机、拍摄和 Pin 动作由宿主执行，套卡可能改变数据上下文或停靠顺序。 | 只重排原控件并保留命令，独立检查参数和按键。 |
| `RenderSettingsWindow` | 重挂颜色选择器可能引发属性回调，未就绪时会触及图形状态。 | 保持 `AeAttribute` 和颜色控件原父级，仅更新间距和画刷。验证关窗还原与实机场景即时参数。 |
| `NewMetaDataEntryWindow` | 列表通过双击确认条目类型。 | 改列表卡片与条目样式，保留双击选择，按宿主提交逻辑验证。 |

## 依赖与本地重建

从 BetterUI 仓库根目录运行。请使用 Windows、.NET 10 SDK 和有 NuGet 访问权限的环境。真实 3D 图集还需要可用的 D3D11 环境。

```powershell
git submodule update --init TheAssetEditor
git -C TheAssetEditor rev-parse HEAD
dotnet restore TheAssetEditor/AssetEditor/AssetEditor.csproj
dotnet build BetterUI.sln --configuration Release -clp:ErrorsOnly
dotnet test BetterUI.sln --configuration Release --no-build
```

`BetterUI.sln` 只包含插件和 `Test.BetterUI`。默认测试包含设置布局回归用例。宿主还原生成的 `TheAssetEditor/AssetEditor/obj/project.assets.json` 供 `Plugin.props` 判断哪些依赖由宿主提供。宿主的 MonoGame 构建任务会从子模块的 `GameWorld/ContentProject/.config/dotnet-tools.json` 还原内容构建工具。 [CR 共享构建工作流](https://github.com/TheAssetEditorGroup/TheAssetEditor-Plugins/blob/b86c2cfc313e0678e97a37e512a30cb796136851/.github/workflows/build-plugin.yml)

`CompileGroundGrid` 和 `CompileSkeleton` 使用该清单中 `dotnet-mgcb` 3.8.1.303 自带的 `mgfxc.dll` 编译 DirectX 11 着色器，再将产物嵌入 `BetterUI.dll`。单独构建插件时若缺少编译器，可在 `TheAssetEditor/GameWorld/ContentProject` 运行 `dotnet tool restore`，也可用 `-p:GridEffectCompiler=...` 指向该版本的编译器。 `Theme/CscPlot.targets` 通过 Windows 的 D3D 编译器将 `CscPlot.hlsl` 编译为 WPF 像素着色器。三个编译产物均嵌入程序集。

### CI 产物与安装

Release 构建将插件镜像到 `DevPlugins/better-ui/`。共享工作流将该目录的内容压缩到 `package/better-ui-1.0.2.zip`，并在 ZIP 旁放置独立的 `package/plugin.json`。ZIP 根目录有 `plugin.json`、`BetterUI.dll`、`BetterUI.deps.json` 和 `BetterUI.pdb`，ZIP 内外清单内容相同。推送与清单版本一致的标签 `v1.0.2` 后，共享工作流为 ZIP 生成构建来源证明，并创建 GitHub Release。插件列表会核对 ZIP、标签和源码提交。 [CR 市场校验器](https://github.com/TheAssetEditorGroup/TheAssetEditor-Plugins/blob/main/tools/plugin_list.py)

以下命令只用于本地测试。版本标签会触发公开发布，测试时不要推送标签。

```powershell
New-Item -ItemType Directory -Path package -Force | Out-Null
Compress-Archive -Path 'DevPlugins/better-ui/*' -DestinationPath 'package/better-ui-1.0.2.zip' -Force
Copy-Item -LiteralPath 'DevPlugins/better-ui/plugin.json' -Destination 'package/plugin.json'
```

手动安装时，将 ZIP 解压到 `%USERPROFILE%\AssetEditor\Plugins\better-ui\`，确认 `plugin.json` 和 `BetterUI.dll` 同级，也可在 **设置 → 插件 → 浏览** 选择 ZIP 并重启。开发时运行 `run.cmd`，它构建 Debug 宿主和解决方案，给启动的宿主设置 `ASSETEDITOR_PLUGIN_PATHS` 指向 `DevPlugins`。在 **设置 → 插件 → 已安装** 核对实际加载的版本与路径，再打开 **设置 → 插件设置 → BetterUI**。 [用户安装与回退](README.zh.md#下载安装与回退)

### 正式版隔离验证

启动官方 EXE 前，确认测试进程解析到独立的 `AssetEditor` 用户目录，覆盖设置、插件、待重启变更和日志。仅更换 EXE 的目录或设置 `ASSETEDITOR_PLUGIN_PATHS` 无法隔离日常配置。用独立的原版深浅配置对照插件配置，核对「设置 → 插件 → 已安装」和「设置 → 插件设置 → BetterUI」中的即时生效、跨标签切换、未保存关闭、保存、重启、原生恢复与重新启用。

在骨架工具、Kitbash 场景树、特效树和曲线关键帧列表选中条目，将焦点移至列表外的输入框，核对选择仍在、文本及实际底色。v0.80 已为骨骼树、特效树和关键帧项补上宿主样式继承。原版浅色的场景树仍有白字配浅灰底的问题。BetterUI 沿用自己的主题样式，停用后恢复宿主行为。

### 显式真实宿主测试

先构建 Release 宿主、插件与独立渲染器，再筛选真实宿主测试类。渲染器读取子模块的 `Data/` 和 `GameWorld/ContentProject/` 等夹具，输出写入仓库内的 `.local/appearance-qa/runtime-tests/`。内置插件、内容和宿主程序应位于 `TheAssetEditor/AssetEditor/bin/Release/net10.0-windows/`。

```powershell
dotnet build TheAssetEditor/AssetEditor/AssetEditor.csproj --configuration Release -clp:ErrorsOnly
dotnet build BetterUI.sln --configuration Release -clp:ErrorsOnly
dotnet build Test.BetterUI.Renderer/Test.BetterUI.Renderer.csproj --configuration Release -clp:ErrorsOnly
dotnet test BetterUI.sln --configuration Release --no-build --filter 'FullyQualifiedName~RealHostAppearanceTests'
```

如需在子模块外构建，将同一提交的宿主源码放到 `.local/` 下，直接构建该副本的宿主工程，并在 BetterUI 和渲染器的构建命令中加入 `-p:AssetEditorDir=<副本绝对路径>/`。真实宿主测试从构建元数据读取宿主输出和插件仓库的位置。Browse 用例只使用当前运行输出目录下的夹具，验证目录加载、搜索无匹配、故障恢复、待重启项及切页回访。

`report.json` 的 `HostToolkit` 记录渲染器实际加载的 Toolkit 程序集。验收 `c4e82b8c` 的音频数字输入控件时，核对该字段为 `DotNetProjects.Wpf.Extended.Toolkit`，并检查深浅主题下的输入前景、底色及增减按钮。

### 使用包内 DLL 做离屏回读

`scripts/render-views.ps1` 默认读取 `package/better-ui-1.0.2.zip`，也可用 `-PackagePath` 指定 ZIP。脚本核对 ZIP 清单中的构建宿主版本与本地 Release 清单是否一致，对比包内、默认 Release 输出及渲染器实际加载的 DLL。传入 `-AssetEditorRoot` 可用仓库内另一份宿主源码测试同一个包。运行宿主版本与构建版本不同时，脚本会提示并继续渲染。渲染器已针对所选宿主构建时可传 `-NoBuild`。

```powershell
powershell.exe -NoProfile -ExecutionPolicy RemoteSigned -File .\scripts\render-views.ps1 -Showcase -NoBuild -TimeoutSeconds 240
powershell.exe -NoProfile -ExecutionPolicy RemoteSigned -File .\scripts\render-views.ps1 -Batch3B -NoBuild -TimeoutSeconds 240
```

| 模式 | 检查视图与输出 |
| --- | --- |
| `-Showcase` | 主窗工作区、Kitbasher、BetterUI 插件设置页、选择／焦点、材质、播放及窗口样板。写入 `showcase/<运行编号>/views/`。 |
| `-Batch1` | 五个动画入口、浮窗收放、骨骼上下布局、META 属性、动画搬运和播放。写入 `batch1/<运行编号>/views/`。 |
| `-Batch2` | BMD、CSC、VFX、贴图、TWUI 实际类型及高 DPI 特写。无筛选时还用独立窗口承载原生 3D 视窗，检查浮窗收放、网格显隐、颜色、重新启用和关闭后的恢复。写入 `batch2-v1.0.2/<运行编号>/views/`。 |
| `-Batch3A` | 九个文档类编辑器、嵌入／独立文本、动画包、音频、音乐与批量导出。写入 `batch3a-v1.0.2/<运行编号>/views/`。 |
| `-Batch3B` | 实开音频菜单、全高批量导出、设置 General／Installed／Browse／BetterUI、About、保存／导入／导出、骨骼映射、Pack 和文本输入。写入 `batch3b-v1.0.2/<运行编号>/views/`。用 `-Case SettingsWindow` 渲染深浅两套设置截图，v0.80 共 8 张，v0.81 加上 Pack 文件、视口和存储共 14 张，并在禁写模式下验证宿主保存和设置 JSON 回读。用 `-Case AboutWindow` 渲染两张 About 截图，用 `-Case CommonDialogs` 复查另外 6 个窗口，动画迁移的骨骼映射窗口单独使用 `-Case RetargetBoneMappingWindow`。 |
| 默认全量 | 省略模式参数后扫描宿主编辑器与可离屏窗口，写入 `all-views/<运行编号>/views/`。 |
| `-Case PackTree` | 检查主窗口菜单与状态栏、文件树层级、长文件名、路径提示、选中与文件状态、搜索清空按钮。覆盖深浅色与三档密度，局部图位于 `views/tree/`。在 AE 0.81 测试环境可将 `BETTERUI_QA_GIT_MANAGER` 指向 Git Manager 0.6.2 插件的独立副本目录，额外验证侧栏标签悬停、间距、切换和树展开状态。 |
| `-Batch3B -Case PackFileBrowserWindow` 或 `SavePackFileWindow` | 在真实对话框中展开目录，检查选择、图标、引导线、清空按钮、文件名绑定、保存菜单及停用恢复。 |
| `-Batch3B -Case UtilityDialogs`、`AudioDialogs` 或 `KitbashTools` | 分别复查 10 个工具及系统窗口、4 个音频窗口或 5 个 Kitbash 对话框。错误、更新与任务数据使用本地样例。 |
| `-Case MainStatus` | 在离线主窗检查状态栏左侧三列的顺序、间距、字号和颜色，以及游戏与项目切换、中英法三种语言、长名称省略、直接编辑 Pack 的提示和禁用后的还原。局部图位于 `views/status/`。版本号来自入口程序集，离线运行时使用渲染器自身的版本。 |
| `-Case MainWindow-WorkspaceTabs` | 在同一张工作区卡片中检验悬停、选中、未保存提示、关闭命令和切换后的缓存。用 `-Showcase -Case MainWindow-MultiTab` 增加第三个标签，同时显示三种状态。局部图位于 `views/workspace/`。 |
| `-Case Kitbash-` | 检查视窗裁剪、浮窗边距、工具区间隙的鼠标命中、分隔条拖动、动画栏展开和原生布局恢复。`KitbashPanelCases.cs` 逐组验证悬停、隐藏、边缘恢复、隐藏时切换选择、原坐标轴位置的点击、设置序列化和重新启用。可将 `BETTERUI_QA_BLENDER_CONTROLS` 指向 BlenderControls 插件独立副本，验证可选的坐标、轴心、X-Ray 和选择控件。 |
| `BETTERUI_QA_GRID=1` 配合 `-Case Kitbash-` | `GroundGridCases.cs` 固定相机和模型姿态，对比原生网格与插件网格，检查开关、颜色、轴线和透明度。`views/ground/` 保存透视、低视角、正交、带模型的对照图和交替绘制的毫秒耗时。计时包含每批次一次 GPU 回读，不含窗口合成和交互。 |
| `-Case MainSubmenus` | 在内存中排版主菜单的“已访问文件”“打开游戏 Pack”和“视频教程”。检查两侧弹出的预期间距为 3 DIP、首行居中对齐、间隙命中区域和双高亮。预览位于 `views/menus/`。实际屏幕边缘的弹出方向与鼠标横移由用户在 AE 内验收。 |

每次调用选一种模式。`-Case` 可筛选该模式中的场景，例如 `-Showcase -Case Kitbash-MaterialTab`。`Test.BetterUI.Renderer` 的 `--batch2-live` 由自动化用例直接调用，覆盖已启用时的文件打开、切页和关页。所有图集写入 `.local/appearance-qa/`。`index.md` 提供图集入口，`report.json` 保存窗口诊断和运行时检查，`package.json` 保存 ZIP 及实际加载 DLL 的哈希，`images.sha256` 保存 PNG 哈希。

## AssetEditor 升级后的适配步骤

1. **锁定源码和加载器合同。** 从新 commit 全量构建隔离宿主，比较 `AssetEditorPlugin`、`PluginInfo`、入口程序集特性、`IPluginRegistrar`、`IStartupTask`、DI、菜单和本地化。验证 `plugin.json` 的字段和宿主的 `assetEditorVersion` 比较逻辑、搜索目录及依赖加载顺序。检查 `ApplicationSettingsService`、较新 schema、保存被拒和退出持久化、`ASSETEDITOR_PLUGIN_PATHS` 覆盖。然后更新基线与生成清单的输入，复核 `Plugin.props` 不重复携带宿主程序集。
2. **先审计主题字典。** 静态比对 Dark／Light 色键、`ControlColours` 键和来源、`Controls` 样式及基线计数。重新提取 `HostBrushMap.json`，检查错拼、空透明、画刷类型与 Color 源键。运行原生、Dark、Light、跟随 AE、启用后切换 AE 主题、捕获前后的 StaticResource、停用后其他插件字典仍保留等测试。发现声明变动时逐项解释，避免靠更改数字掩盖键变化。
3. **审计主窗与窗口生命周期。** 打开 `MainWindow.xaml` 和标签模板，检查 `EditorsTabControl`、`PART_ItemsHolder`、可见 ContentPresenter 的内容和直接子视图，验证加载时序和缓存策略。核对主题 WindowChrome 中的 `titlebar`、边框、系统缩放、最小／最大化、关闭命令和内容边距。使用多标签拖动、关闭、取消、重开与焦点切换验证稳定。对透明槽、右／底边界及 96／144／192 DPI 接缝做分片检查。
4. **逐入口核对敏感锚点。** 先按上一节的原 XAML 根因表定位宿主变化，再用下表执行任务。每个入口至少执行已启用时打开、启用前已打开、切页／关页或关闭窗体、停用后恢复。对原命令检查 `Command` 和 `Click`，对绑定检查同一源与 `BindingBase`，对列表检查选中项、滚动和键盘导航。

| 子系统 | 升级时的入口和动作 |
| --- | --- |
| 主窗／公共控件 | Pack 当前／只读文字与选择、搜索水印、系统菜单弹层、工作区卡片和标签状态、不同密度、焦点可见环、Combo 原部件与校验。 |
| Kitbasher | `SceneExplorerView` 多选，网格／材质／动画／权重页，换节点遮挡、窄栏横滚、贴图路径编辑／浏览／清除、可编辑附加骨骼下拉和帧切换。 |
| Batch 1 | Super View META 的验证与向量、Keyframe 帧号／保存、Rider 重置及骑手／坐骑、Retarget 骨骼和设置、Skeleton 选中树与设置折叠。五个共用宿主页做原布局恢复。 |
| Batch 2 | BMD／CSC 的添加及原撤销重做、CSC 242×258 舷窗、相机命令和面板调节边缘、VFX 画质和 CurveEditor、DDS／PNG／JPEG 的普通打开路径、TWUI 调试入口与画布。 |
| Batch 3A | Text 普通、嵌入和独立窗口的文档状态；动画包非法正则；META 编辑与保存；Audio 两入口的菜单选项、语言、展开树和波形；Campaign BIN 状态表；Music 空／有项目、Build、DAT 的函数和代码；Export Pack 列表与底栏。 |
| Batch 3B | Settings 常规页、插件列表和 BetterUI 设置页、Save LOD 表与布尔列、真实导入器和导出器路径、三个共享骨骼入口、Pack 浏览／保存／新建、文本确认与取消、列表水印、Photo／Pin、实时 Render 参数与新建 META 双击。 |

5. **复跑发布门禁和实机验收。** 确认源码变更与新宿主基线，运行常规测试和显式真实宿主测试，串行运行相关渲染模式并逐窗读回，要求没有布局、配色、绑定、运行时和停用恢复诊断。生成正式 ZIP，验证 ZIP 根目录的四个文件、独立清单、数值版本和 SHA-256；让渲染器实际加载该 ZIP 的 DLL 并核对哈希。实机核对启动日志、插件页的版本、路径与依赖，试用应用／取消／重启／停用、鼠标和键盘、菜单快捷键、视口与音频、常用保存和导入导出。记录实际运行的宿主和插件构建，用户确认后再更新验收里程碑。


## v1.0.2 验收记录

2026-12-27，用户确认主界面、编辑器、工具窗口和最后一轮 Pack 文件浏览器调整，通过的末版为 `better-ui-1.0.1-packbrowser1-test.zip`。验收包 SHA-256 为 `891294FD71F1C382A9C40F31290DB32759D3F331B03D9C91D25F5166A9E528F1`，其中 BetterUI.dll 为 `7CA23D08AFD3AC669BCFEB72AA6E7591D896A594DF87F2A5E168FDD692739874`。转正时仅将插件版本改为 `1.0.2`，同步调整测试预期和文档。未修改 AE 或其他插件。

- AE 0.80（`c4e82b8c`）是构建基线。Release 构建无警告，144 项常规测试通过。显式宿主检查首轮 26 项通过，更新已过时的用例数量和控件断言后，重跑的 10 项全部通过，合计覆盖 31 项。
- AE 0.81（`55ccbcb5`）加载本地 1.0.2 包进行隔离检查。设置、音频与通用对话框、元数据编辑器、Pack 浏览与保存窗口共 48 个场景、52 项运行检查和 48 项停用恢复检查通过。0.81 仍可能提示插件的构建版本不同。
- 换设备后从 `v1.0.2` 标签开始，运行 `git submodule update --init --recursive`，按上文「依赖与本地重建」恢复。分发使用 [标签工作流](https://github.com/Szy-Cathay/TheAssetEditor-Plugin-BetterUI/actions/workflows/build.yml) 生成的 [正式 ZIP 和清单](https://github.com/Szy-Cathay/TheAssetEditor-Plugin-BetterUI/releases/tag/v1.0.2)。安装前核对发布资产摘要和来源证明，升级 AE 后按上文清单复测。

## v1.0.1 验收记录

2026-12-18，用户先后确认跨版本修复和插件设置页测试包可正常使用。两个测试包沿用 `1.0.0`，后者包含前者的修复。转正时将插件版本更新到 `1.0.1`，保留 `0.80.0` 构建基线。源码宿主离屏验证覆盖 `v0.80` 的 `c4e82b8c` 和 `v0.81` 的 `55ccbcb5`。正式 ZIP 由发布标签触发的工作流构建。

## 迁移前实机验收记录

| 用户实机通过的构建 | 验收范围 |
| --- | --- |
| `0.1.0-test.9` | MainWindow 和 Kitbasher，包含工作区与分隔槽、检查器、下拉、材质和播放。 |
| `0.1.0-test.11` | Batch 1 五个共用动画编辑器及侧栏、属性、骨骼和播放。 |
| `0.1.0-test.14` | Batch 2 五类可视化适配，以及圆角槽高亮、工具带、BMD／CSC 工具轨和贴图打开。 |
| `0.1.0-test.16` | 音频菜单和批量导出器修整，以及 Batch 3B 设置与常用对话框。 |

上述里程碑来自迁移前的 `0.1.0` 系列。
