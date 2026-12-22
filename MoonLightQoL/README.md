# MoonLight QoL

MoonLight QoL 是 RimWorld 1.7 的轻量功能模组，提供默认方案重新生成与储物筛选初始化两项增强，并使用仿 Windows 桌面窗口外观 + Material Design 3 风格的独立游戏内面板。

- Package ID：`yintx.deepseek.moonlightqol`
- 模组版本：0.4.1
- 支持版本：RimWorld 1.7
- 前置依赖：Harmony（`brrainz.harmony`，Steam Workshop 2009463077）
- 界面语言：简体中文 / English

## 功能

### 1. 重新生成默认方案

打开面板后会扫描当前游戏的默认方案，并按四大类型展示真实数量与逐条列表：

| 类型 | 来源 |
|------|------|
| 着装 | 新游戏生命周期基线中的开局方案（含 DLC / 模组 / 场景 / GameComponent 追加的默认方案） |
| 食物 | 新游戏生命周期基线中的开局方案（含 Ideology 饮食限制、模组追加方案等） |
| 用药 | 全部 `DrugPolicyDef` 生成的用药方案（含其他模组添加 / 动态注入的 def） |
| 阅读 | 新游戏生命周期基线中的阅读方案（含 DLC / 书籍类 Def 条件方案） |
| 模组新增 | 模组通过自定义 `*PolicyDef`、`GameComponent` 持有 / 生成的默认方案（即使不是数据库生成流程产物），按当前存档实际方案识别并标注模组来源 |

方案基线机制：

- Harmony 在 `Game.InitNewGame` 前缀记录构造期基线并开启捕获，在 `GameComponentUtility.StartedNewGame` 后缀采集最终新游戏基线（此时场景 `PostGameStart` 与所有 `GameComponent.StartedNewGame` 已执行），并通过 `MakeNew*` 创建跟踪记录调用栈所属模组作为来源。
- 新游戏基线随本模组 `MoonLightQoLGameComponent` 用 Scribe 深拷贝持久化（四类方案 + 来源标签），读档后直接使用；捕获失败不会写入伪造空基线或改动原数据库。
- 旧存档（无持久基线）才回退：按游戏会话缓存一次全新数据库模板 + 单次组件图扫描（字段 / 属性 / 字典 / 嵌套包装对象）+ 自定义 `*PolicyDef` 标签匹配，并用结构指纹（类别 + 标签 + 筛选 / 用药指纹）去重，避免同名误判。
- 每次扫描为只读操作；仅使用全新数据库模板兜底时按会话缓存构造结果，避免每次刷新重复触发模组数据库构造 / 生成补丁。

操作方式：

- 面板顶部指标条显示合计数量与各类型数量；每类型独立卡片内列出全部实际生成的方案名称（大屏下按双列排列）。
- 可逐条点击勾选，也可按类型「全选 / 清空」或全局「全选 / 全不选」；「刷新列表」会重新扫描当前游戏数据。
- 「插入所选方案」仅追加已勾选条目；「插入全部方案」追加全部条目。
- 插入时按「着装 → 食物 → 用药 → 阅读」顺序，将方案通过目标数据库的 `MakeNew*()` 分配到新 id 并追加到列表底部，再用虚方法 `CopyFrom()` 复制筛选 / 用药配置（`ReadingPolicy` 在源侧空筛选时有字段兜底）。
- **命名规则（仅作用于本模组本次插入的方案）**：
  - 基础名为模板原本地化 `label`，尾部追加 `（default）`（若已以 `（default）` 结尾则不重复）；超长基础名按共享上限 `MaxPolicyNameLength` 预截断，保证最终名称在改名框内可编辑。
  - 以当前数据库全部现有 label（不区分大小写）+ 本批次已插入名称为占用集合；冲突时按 Windows 资源管理器编号规则依次使用 `名称（default） (2)`、` (3)`……
  - 已有方案、新游戏原方案、手动改名方案及其默认方案指针均不会被修改；仅在插入时写入方案列表。
- 改名兼容：原版方案改名弹窗拒绝括号且长度上限 28；本模组对 `Dialog_RenamePolicy.NameIsValid` 与 `Dialog_Rename<Policy>.MaxNameLength` 做 Postfix：仅当原版因 `InvalidName` 拒绝时放宽为可打印、无控制字符且长度 `< 64` 的名称（不覆盖其他模组的自定义拒绝理由），上限与插入分配共享常量。

### 2. 储物筛选初始化

选中储物建筑（含 `Blueprint_Storage` 蓝图、带储物组的 `Frame` 框架，以及建筑或 `Building_TurretGun.gun` 等附属对象上的 `IStoreSettingsParent` ThingComp，如炮塔 / 迫击炮弹药筛选、生化舱营养等）或 `Zone_Stockpile` 储存区时，底部指令栏复制 / 粘贴储存设定按钮旁会显示「初始化储存设定」按钮；储物标签页（`ITab_Storage`）右上区域也提供兜底「重置 / Reset」按钮，覆盖不调用 `CopyPasteGizmosFor` 的自定义储物界面。

- **非破坏性默认解析**：只有解析到有效默认数据才写入，否则保持原设定不变（no-op）并提示：
  1. `defaultStorageSettings` 存在且允许项 > 0 → 直接复制默认（筛选 + 优先级）。
  2. 默认存在但为空：`fixedStorageSettings != null` → 复制其筛选（**显式空固定筛选保持为空**），优先级取默认；例如只有 `fixedStorageSettings` 的 `ASF_Basket` / `Vin_FR` 会恢复其自身固定列表，而不是全部可储存物。
  3. 否则仅在 `GetParentStoreSettings()` 返回真实父级数据且允许项 > 0 时复制父级筛选，优先级取默认；`Building_Storage.GetParentStoreSettings()` 在无固定筛选时返回的合成单例 `StorageSettings.EverStorableFixedSettings()` **不视为有效默认数据**。
  4. 无有效默认 / 固定 / 真实父级数据（如 ASF 基类下未提供任何筛选列表的 `Vin_CB` 纸板箱堆）→ 不调用 `CopyFrom`，跳过并记录 `MLQ.StorageSkipNoDefaultData`；不会把空筛选建筑重置为全部可储存物。
  5. 优先级来源与筛选来源分开解析，不再无条件回退 `EverStorable`。
- **储存区预设**：Harmony Postfix `Zone_Stockpile(StorageSettingsPreset, ZoneManager)` 记录 `zone.ID → preset` 并随 `MoonLightQoLGameComponent` 持久化；重置只使用已记录预设（支持改名 / 切换语言后仍正确恢复）。未记录预设的旧区域或非 `Zone_Stockpile` 模组自定义区域视为无数据（不显示或跳过重置），不改动当前筛选 / 优先级，不按标签猜测。
- **目标发现**：`StorageSettingsClipboard.CopyPasteGizmosFor(StorageSettings)` Postfix 优先读取 `StorageSettings.owner`（支持 Thing / ThingComp / `Zone_Stockpile` / `StorageGroup`），验证 owner 属于当前选中对象（沿 `Comp.parent` / `ParentHolder` / 炮塔 `gun` / 储存组成员关系），再按本帧实际提供的目标缓存执行；选择图收集允许非建筑 `IStoreSettingsParent` / ThingComp（不再要求 `def.building != null`）。
- **共享储存组**：同组共享同一 `StorageSettings` 按有效 Settings 去重只重置一次；默认从触发目标对应的选中成员解析，否则取第一个成员，避免随机成员污染全组。
- **兼容与容错**：每次点击实时读取默认设定与 `GetParentStoreSettings()`；单个目标读取 / 解析异常按目标隔离为警告并继续其他目标；读取异常不会导致空写入。
- **缓存**：选中目标按帧 + 选择引用缓存并在每帧清理；`Game.Dispose` 同时清理缓存与区域预设记录；换档 / 回主菜单 / 切图后不保留旧地图引用。
- **入口优先级**：`CopyPasteGizmosFor` 与 `PlaySettings.DoPlaySettingsGlobalControls` Postfix 使用 `[HarmonyPriority(Priority.Last)]`，确保在其他同目标 Postfix 之后追加而非覆盖。
- 可在面板「储物设置」页通过 MD3 开关关闭指令 / 标签页入口（设置默认开启，写入 ModSettings）；指令不设默认快捷键。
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

- **方案类**：以新游戏生命周期捕获 + 持久化基线为主（天然纳入 DLC 条件、`DefDatabase<DrugPolicyDef>`、场景 / GameComponent 追加方案与 Harmony 补丁），旧存档回退为会话缓存的全新数据库模板 + 结构化组件 / Def 发现；插入通过 `MakeNew*()` + 虚方法 `Policy.CopyFrom()` 公共契约；命名去重纯数据驱动，不修改已有方案 label / 默认指针；改名兼容只挂原版公共改名弹窗且不覆盖其他模组自定义拒绝理由。
- **方案来源标注**：内置默认方案按本地化翻译键映射官方来源（`Core` / `Royalty` / `Ideology` / `Biotech` / `Anomaly` / `Odyssey`）；用药方案读取 `DrugPolicyDef.modContentPack`，模组新增方案优先读取匹配 `*PolicyDef` 的所属包，其次读取持有该方案的 `GameComponent` 所属程序集对应模组，官方包归一为 DLC 名，其他模组显示其 About 显示名；无法按内置键识别的代码生成方案，会检查对应数据库构造 / 生成方法的 Harmony 补丁 owner 并解析为模组名，仍无法确定时显示「未知来源 / Unknown source」。
- **储物 / 筛选类**：只依赖 `IStoreSettingsParent`、`IStorageGroupMember`、`Building_Storage` / `Blueprint_Storage` / `Frame`、`Zone_Stockpile`、`ITab_Storage`、`StorageSettings.CopyFrom` 等公共契约；指令注入在 `StorageSettingsClipboard.CopyPasteGizmosFor(StorageSettings)` 公共出口（按 `StorageSettings.owner` 身份解析）并追加 `ITab_Storage.FillTab` 兜底入口；不 Patch `Building_Storage.GetGizmos`、`Zone_Stockpile.GetGizmos` 或筛选 UI；显式空固定筛选保持为空，无有效数据保持原设定不变；`StorageResetUtility` 标记 `[StaticConstructorOnStartup]`，已移除运行期纹理 `hideFlags` 赋值以兼容 Waylith 存根。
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
│     ├─ MoonLightQoLGameComponent.cs    方案基线 / 储存区预设持久化与缓存生命周期组件
│     ├─ Theme/MD3Theme.cs               MD3 主题 Token
│     ├─ UI/MD3Widgets.cs                自绘 MD3 控件库
│     ├─ UI/UiAnim.cs                    动画缓动 / 状态过渡缓存 / 缩放手柄枚举
│     ├─ UI/PanelCursors.cs              Windows 系统默认缩放光标映射（Waylith SystemCursor）
│     ├─ UI/PanelGlyphs.cs               程序化窗口图标纹理
│     ├─ UI/MoonLightQoLPanel.cs         窗口外观 / 标题栏 / 最小化最大化 / 八向缩放
│     ├─ UI/PanelContentUI.cs            面板卡片与控件内容
│     ├─ Policies/PolicyRegenerator.cs   方案扫描 / 选择插入 / 命名去重
│     ├─ Policies/PolicyBaseline.cs      新游戏生命周期捕获 / 持久基线 / 旧存档回退
│     ├─ Storage/StorageResetUtility.cs  储物目标收集 / 默认设定重置 / 指令
│     └─ Patches/                        7 个 Harmony 补丁文件（生命周期捕获、区域预设记录、储物标签页入口等）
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