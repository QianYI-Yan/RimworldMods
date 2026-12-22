# MoonLight QoL

MoonLight QoL 是 RimWorld 1.7 的轻量功能模组，提供默认方案重新生成与储物筛选初始化两项增强，并使用仿 Windows 桌面窗口外观 + Material Design 3 风格的独立游戏内面板。

- Package ID：`yintx.deepseek.moonlightqol`
- 模组版本：0.3.5
- 支持版本：RimWorld 1.7
- 前置依赖：Harmony（`brrainz.harmony`，Steam Workshop 2009463077）
- 界面语言：简体中文 / English

## 功能

### 1. 重新生成默认方案

打开面板后会扫描当前游戏（含已启用 DLC、Def 注入及 Harmony 补丁）实际可生成的默认方案，并按四大类型展示真实数量与逐条列表：

| 类型 | 来源 |
|------|------|
| 着装 | `OutfitDatabase` 构造时生成的开局方案（含 Ideology 奴隶、Odyssey 太空旅者等条件方案） |
| 食物 | `FoodRestrictionDatabase` 构造时生成的开局方案（含 Ideology 饮食限制等） |
| 用药 | 全部 `DrugPolicyDef` 生成的用药方案（含其他模组添加 / 动态注入的 def） |
| 阅读 | `ReadingPolicyDatabase` 构造时生成的阅读方案（含 DLC / 书籍类 Def 条件方案） |
| 模组新增 | 模组通过自定义 `*PolicyDef`（如种族 `ApparelPolicyDef`）或 `GameComponent` 持有 / 生成的默认方案（如模组种族专属着装方案），按当前存档实际方案识别并标注模组来源 |

操作方式：

- 面板顶部指标条显示合计数量与各类型数量；每类型独立卡片内列出全部实际生成的方案名称（大屏下按双列排列）。
- 可逐条点击勾选，也可按类型「全选 / 清空」或全局「全选 / 全不选」；「刷新列表」会重新扫描当前游戏数据。
- 「插入所选方案」仅追加已勾选条目；「插入全部方案」追加全部条目。
- 插入时按「着装 → 食物 → 用药 → 阅读」顺序，将方案通过目标数据库的 `MakeNew*()` 分配到新 id 并追加到列表底部，再用 `CopyFrom()` 复制筛选 / 用药配置。
- **命名规则（仅作用于本模组本次插入的方案）**：
  - 基础名为模板原本地化 `label`，尾部追加 `（default）`（若已以 `（default）` 结尾则不重复）。
  - 以当前数据库全部现有 label（不区分大小写）+ 本批次已插入名称为占用集合；冲突时按 Windows 资源管理器编号规则依次使用 `名称（default） (2)`、` (3)`……
  - 已有方案、新游戏原方案、手动改名方案及其默认方案指针均不会被修改；不向存档写入自定义持久化元数据。
- 改名兼容：原版方案改名弹窗的正则不允许括号且长度上限为 28；本模组对 `Dialog_RenamePolicy.NameIsValid` 与 `Dialog_Rename<Policy>.MaxNameLength` 做了低风险 Postfix，使 `（default）` / `(2)` 等名称可正常改名（上限 64）。

模组方案发现：除全新数据库构造 / 生成器 / Harmony 补丁 / `DrugPolicyDef` 注入外，还会扫描当前存档：读取各模组 `*PolicyDef`（非原版 `DrugPolicyDef`）的标签并匹配同标签的现存默认方案，以及检查 `GameComponent` 实例字段（含字典 / 列表）中引用的方案对象（如种族政策组件的 `Dictionary<ThingDef, ApparelPolicy>`），并解析其所属模组作为来源标注。仅通过 `StartedNewGame` 直接追加且既无对应 PolicyDef、也未被任何 GameComponent 持有的方案仍无法与玩家自建方案区分；插入的模板会为每条方案独立快照，单个模组方案快照失败只跳过该条并记录警告，不阻断整类扫描。

### 2. 储物筛选初始化

选中储物建筑（含 `Blueprint_Storage` 蓝图、带储物组的 `Frame` 框架，以及建筑或 `Building_TurretGun.gun` 等附属对象上的 `IStoreSettingsParent` ThingComp，如炮塔 / 迫击炮弹药筛选、生化舱营养等）或任意实现 `IStoreSettingsParent` 的储存区（含原版 `Zone_Stockpile`）时，底部指令栏复制 / 粘贴储存设定按钮旁会显示「初始化储存设定」按钮：

- 一键用该建筑**建造完成时的默认储存设定**替换当前储存筛选与优先级：
  - 优先读取 `BuildDef.building.defaultStorageSettings`（含原版 `ResolveReferences` 从 `fixedStorageSettings` 生成的运行时默认设定）；
  - 若默认设定为空筛选（部分储物框架 / 深度储物 Mod 会将 `defaultStorageSettings` 写成空筛选，导致建造后默认全禁用），回退到该目标的有效固定可存筛选：先取 `GetParentStoreSettings()`，再取 `fixedStorageSettings`，最后回退 `StorageSettings.EverStorableFixedSettings()`（全部可储存物），并保留默认优先级；
  - 若目标完全没有默认设定，则复刻 `PostMake` 初始状态：空筛选 + 父级储存优先级（无父级时为 Normal）。
- 储存区恢复为预设：按区域标签前缀识别垃圾 / 尸体储存区（`DumpingStockpile` / `CorpseStockpile`），其余重置为默认储存区预设（`DefaultStockpile`）。
- 每次点击实时读取默认设定与 `GetParentStoreSettings()`，兼容运行时修改 Def / 默认值或自定义 `IStoreSettingsParent` 的模组；读取 / 枚举第三方设置异常会按目标隔离为警告，不中断其他目标。
- 重置默认值按储存设置所属对象解析 Def：炮塔弹药读取 `gun` def（如 `Artillery_Mortar`）的默认储存设定而非炮塔本体 def；蓝图 / 框架仍使用建筑 `BuildDef`。
- 选中目标列表按帧与选择引用缓存并复用，去重使用 `HashSet<StorageSettings>`，多选大量储物建筑时避免每帧重复全量扫描与分配；缓存每帧清理一次，并在 `Game.Dispose` 时清空，换档 / 回主菜单 / 切图后不会保留旧地图引用。
- 联动储物组（`IStorageGroupMember` / `StorageGroup`）的 `GetStoreSettings()` 共享设置，写入时全组一起重置。
- 可在面板的「储物设置」页中通过 MD3 开关关闭该指令按钮（设置默认开启，写入 ModSettings）。
- 指令不设默认快捷键；多选时所有选中储物目标按有效 `StorageSettings` 引用去重后一并重置。

### 3. 游戏内自由面板

- **入口**：右下角全局功能按钮（与 ManyCats Toolbox Continued 相同的 `PlaySettings.DoPlaySettingsGlobalControls` 追加挂点，使用 `TexButton.OpenInspectSettings` 图标）。
- **外观**：仿 Windows 桌面窗口：圆角卡片 + 1px 描边 + 柔和阴影；顶部标题栏含应用图标、标题与最小化 / 最大化（还原）/ 关闭按钮（关闭悬停使用 MD3 Error 红色高亮）。
- **类 Windows 非模态行为**：
  - 位于 `WindowLayer.GameUI` 且 `absorbInputAroundWindow = false`、`forcePause = false`、`preventCameraMotion = false`：面板打开时不暂停游戏、不阻挡其他窗口与地图交互。
  - 点击其他窗口时按 `WindowStack` 规则由被点击窗口置前，本面板自动让位；再次点击本面板则重新置前；其他 `Dialog` / 浮窗层级窗口始终可正常交互。
  - 拖动标题栏与右下角缩放均通过 `WindowUpdate` 每帧读取全局鼠标位置（`UI.MousePositionOnUIInverted`）驱动；光标快速移动或移出窗口时不会丢事件、断触。
- **窗口行为**：
  - 仅标题栏区域可拖动，正常拖动不限制位置；窗口四边与四角均可拉伸缩放，不限制拉伸后的位置与尺寸，最小内容区 820×560。打开面板或分辨率变化恢复位置时会保证标题栏至少有 180×56px 留在当前屏幕内，避免整窗移出屏幕后无法抓回（不限制正常拖动 / 缩放）。
  - 缩放指示器使用 Windows 系统默认缩放光标（Waylith `SystemCursor`：`EwResize` / `NsResize` / `NwseResize` / `NeswResize`），不再使用自绘光标纹理；光标只在可见窗口矩形内的边框带（6px）与角落命中区（12px）亮起，命中区域与实际开始缩放的区域完全一致，标题栏按钮实际矩形内不触发缩放。恢复自定义光标前会清除 Unity 光标缓存，避免 Waylith 系统光标与缓存不同步导致缩放光标卡住不恢复。
  - 最小化折叠为仅标题栏，可点击标题栏按钮或双击标题栏恢复；收起状态下仍可拖动标题栏移动，并可拖动左右边缘横向调整宽度（保持收起高度）；移动与宽度变化会同步记入之后恢复的普通窗口矩形。最大化填满屏幕；打开 / 关闭 / 最小化 / 最大化 / 还原 / 恢复均带缓动动画，最小化折叠期间内容随窗口收缩裁切而非瞬间消失，最大化 / 还原图标平滑切换，关闭动画结束后才真正 `Close()` 且不会污染记忆的普通窗口位置。
  - **最大化标题栏拖动还原**：最大化后按住标题栏拖动超过 4px 会还原为之前的普通窗口尺寸，并按光标在标题栏中的相对位置定位窗口、继续跟随鼠标拖动（单击不拖动保持最大化）；标题栏与上边缘 6px 缩放带重叠时，鼠标按下优先判定为缩放而非拖动窗口。
  - **仅可手动关闭**：Esc、回车、点击窗口外均不会关闭，只有标题栏关闭按钮会触发关闭（带退场动画后调用 `Close()`）；上层模态窗口（`absorbInputAroundWindow`）阻塞输入时，面板不会响应边缘缩放 / 拖拽 / 光标切换，并会取消进行中的拖拽或缩放。
- **平板 / 大屏结构与动画**：
  - 左侧 MD3 导航栏（大屏为展开式导航 + 数量徽标，窄窗口平滑折叠为紧凑图标栏）：切换「默认方案」与「储物设置」两个页面；导航项使用与容器协调的圆角与描边。
  - 「默认方案」页：顶部标题 + 刷新 / 全选 / 全不选工具栏；5 张指标卡（总计 + 四类数量）；可滚动分类卡片网格（宽屏双列、窄屏单列，跨阈值时平滑过渡）；每张卡片内的方案条目以**子列表项目块**呈现（36px 高、8px 间距、圆角块背景）：左侧复选框 + 方案名称，右侧以低可视度标明添加该方案的来源；项目块按「名称 + 来源」文字长度动态计算宽度并自动换行，面板过宽时自动多列排布，过长文本自动省略；底部固定操作栏显示已选数量、状态 / 结果提示与「插入所选方案」「插入全部方案」按钮。逐条、分类「全选 / 清空」与全局「全选 / 全不选」均已生效。
  - 「储物设置」页：大屏双卡片布局（左侧开关与状态卡、右侧使用说明 + 指令预览卡），窄屏自动堆叠，跨阈值时平滑过渡。
  - 界面状态变化均带动画：侧栏宽度 / 标签淡入淡出、布局列数过渡、方案子列表项目块每行数量变化时的位置/宽度平滑重排（卡片高度同步过渡）、页面切换滑入淡入、条目选中与悬停、按钮 / 标题栏按钮悬停、按钮启用 / 禁用底色与文字过渡（禁用期间同步衰减 hover，避免重新启用时重放旧高亮）、方案操作栏状态文字颜色与淡入淡出、滚动条拖动高亮与显隐过渡、开关轨道与滑块、窗口打开 / 关闭 / 几何变化。
- **内容样式**：全部使用 MD3 Token 与自绘控件（卡片、按钮、复选框、开关、细滚动条），色板从 `Theme/MD3Theme.cs` 读取，无硬编码界面配色；动画统一按未缩放时间推进，游戏暂停时仍然流畅。
- 不注册原版 `Options → Mod Settings` 的 `SettingsCategory()` / `DoSettingsWindowContents()`，所有设置与功能都在该自由面板中。

## 通用兼容策略

不针对具体 Mod 名单硬编码，按类别 / 公共接口做通用兼容：

- **方案类**：扫描通过构造全新方案数据库复用原版生成流程，天然纳入 DLC 条件、`DefDatabase<DrugPolicyDef>` 与任何修改构造 / 生成器的 Harmony 补丁；同时按数据驱动方式发现模组自定义 `*PolicyDef` 与 `GameComponent` 持有的模组方案（不针对具体 Mod 名称）。插入通过 `MakeNew*()` + `Policy.CopyFrom()` 公共契约；命名去重纯数据驱动，不修改已有方案 label / 默认指针；改名兼容只挂原版公共改名弹窗。
- **方案来源标注**：内置默认方案按本地化翻译键映射官方来源（`Core` / `Royalty` / `Ideology` / `Biotech` / `Anomaly` / `Odyssey`）；用药方案读取 `DrugPolicyDef.modContentPack`，模组新增方案优先读取匹配 `*PolicyDef` 的所属包，其次读取持有该方案的 `GameComponent` 所属程序集对应模组，官方包归一为 DLC 名，其他模组显示其 About 显示名；无法按内置键识别的代码生成方案，会检查对应数据库构造 / 生成方法的 Harmony 补丁 owner 并解析为模组名，仍无法确定时显示「未知来源 / Unknown source」。
- **储物 / 筛选类**：只依赖 `IStoreSettingsParent`、`IStorageGroupMember`、`Building_Storage` / `Blueprint_Storage` / `Frame`、`Zone`、`StorageSettings.CopyFrom` 等公共契约；指令注入在 `StorageSettingsClipboard.CopyPasteGizmosFor(StorageSettings)` 公共出口并以物化列表追加（与同样 Postfix 该方法的筛选 / 复制粘贴类 Mod 顺序无关）；不 Patch `Building_Storage.GetGizmos`、`Zone_Stockpile.GetGizmos` 或筛选 UI。默认筛选为空时按公共父级 / 固定筛选契约回退，适配把默认筛选留空的深度储物 / 储物框架 Mod；`StorageResetUtility` 标记 `[StaticConstructorOnStartup]`，纹理等资源在主线程安全获取；已移除运行期纹理 `hideFlags` 赋值以兼容 Waylith 存根。
- **底栏按钮 / 窗口类**：`PlaySettings.DoPlaySettingsGlobalControls` Postfix 只向 `WidgetRow` 追加图标，不清理 / 替换已有按钮；面板为独立 `Window` 子类与独立 MD3 命名空间，不触碰 `Dialog_ModSettings` 或其他模组窗口。

## 模组元数据声明

`About/About.xml` 面向游戏与原版 / 第三方模组管理器（RimWorld、RimSort、RimArcho 等）声明：

- 基本信息：`name`、`author`、`packageId`、`url`、`modVersion`、`supportedVersions`（仅 1.7）、`description`
- 前置依赖：`modDependencies` 声明 Harmony（`brrainz.harmony`，含 `displayName` 与 `steamWorkshopUrl`）
- 加载顺序：`loadAfter` 声明 `brrainz.harmony`，确保依赖先加载再挂载 Harmony 补丁

无需声明 DLC 依赖：方案生成与储物重置只使用本体公共类型与接口，并在运行时读取当前已启用 DLC / 模组的数据。

## 目录结构

```
MoonLightQoL/
├─ About/About.xml                       模组元数据与描述
├─ Assemblies/MoonLightQoL.dll           构建产物
├─ Languages/
│  ├─ ChineseSimplified/Keyed/MoonLightQoL.xml
│  └─ English/Keyed/MoonLightQoL.xml
├─ Textures/UI/Commands/MLQ_InitStorageSettings.png
├─ Source/
│  ├─ Directory.Build.props
│  └─ MoonLightQoL/
│     ├─ MoonLightQoL.csproj
│     ├─ MoonLightQoLMod.cs              Mod 入口 / Settings / Harmony PatchAll
│     ├─ MoonLightQoLSettings.cs         持久化设置
│     ├─ MoonLightQoLGameComponent.cs    每帧清理储存重置缓存的生命周期组件
│     ├─ Theme/MD3Theme.cs               MD3 主题 Token
│     ├─ UI/MD3Widgets.cs                自绘 MD3 控件库
│     ├─ UI/UiAnim.cs                    动画缓动 / 状态过渡缓存 / 缩放手柄枚举
│     ├─ UI/PanelCursors.cs              Windows 系统默认缩放光标映射（Waylith SystemCursor）
│     ├─ UI/PanelGlyphs.cs               程序化窗口图标纹理
│     ├─ UI/MoonLightQoLPanel.cs         窗口外观 / 标题栏 / 最小化最大化 / 八向缩放
│     ├─ UI/PanelContentUI.cs            面板卡片与控件内容
│     ├─ Policies/PolicyRegenerator.cs   方案扫描 / 选择插入 / 命名去重
│     ├─ Storage/StorageResetUtility.cs  储物目标收集 / 默认设定重置 / 指令
│     └─ Patches/                        4 个 Harmony 补丁文件（含 Game.Dispose 清缓存）
├─ build.bat                             构建 + 部署到游戏 Mods/MoonLightQoL
├─ README.md
└─ _AIcoding/_notes.md                   开发笔记与调研结论
```

## 构建与部署

需要 .NET 10 SDK（`net10.0`，NuGet 引用 `Krafs.Rimworld.Ref 1.7.5041` 与 `Lib.Harmony 2.4.3`）。

直接运行项目根目录的 `build.bat`：

```bat
build.bat
```

脚本会执行：

1. `dotnet build Source\MoonLightQoL\MoonLightQoL.csproj -c Release`
2. 将 `Assemblies\MoonLightQoL.dll`、`About`、`Languages`、`Textures`、`Defs` 与 `Source`（不含 `bin/obj`）部署到
   `D:\app\game\steam\steamapps\common\RimWorld\Mods\MoonLightQoL`

设置环境变量 `MLQ_NO_PAUSE=1` 可让脚本结束时不等待按键。

## 许可与链接

- 源码仓库：[github.com/QianYI-Yan/RimworldMods](https://github.com/QianYI-Yan/RimworldMods/tree/main/MoonLightQoL)
- 本项目采用 CC BY-NC-SA 4.0 协议授权（见工作区根目录 [LICENSE](../LICENSE)）。

----

[![](https://img.shields.io/badge/Powered_by-DeepSeek_V4.1_Flash-4D6BFE?style=flat-square&logo=deepseek&logoColor=white)](https://www.deepseek.com/)
[![](https://img.shields.io/badge/Powered_by-Github_Copilot-4D6BFE?style=flat-square&logo=githubcopilot&logoColor=white)](https://github.com/features/copilot)