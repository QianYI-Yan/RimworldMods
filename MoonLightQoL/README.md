# MoonLight QoL

MoonLight QoL 是 RimWorld 1.7 的轻量功能模组，提供默认方案重新生成、储物筛选初始化、ModernExpandMenu 低耦合功能开关与统一「创意工坊发布工作台」、好多猫工具箱自动适配设置、进程内原生 WinRT Windows 系统通知推送、Need Bar Overflow 反射设置页（含 QoL 智能睡眠与单格紧凑 Gizmo / 临睡防拖堂）与 YaOpt 兼容诊断页，并使用仿 Windows 桌面窗口外观 + Material Design 3 / Windows 10 Dark 双风格的独立游戏内面板。

- Package ID：`yintx.deepseek.moonlightqol`
- 模组版本：0.7.16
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
- 旧存档（无持久基线）才回退：按游戏会话缓存一次全新数据库模板 + 单次组件图扫描（字段 / 属性 / 字典 / 嵌套包装对象）+ 自定义 `*PolicyDef` 标签匹配，并用结构指纹（类别 + 标签 + 筛选 / 用药指纹）去重，避免同名误判；即使模组方案已从原版方案数据库删除，只要其 `GameComponent` 仍持有该方案引用（如 Ancot Library 的种族着装字典），仍会作为补全模板列出。
- 每次扫描为只读操作；仅使用全新数据库模板兜底时按会话缓存构造结果，避免每次刷新重复触发模组数据库构造 / 生成补丁。
- 数据来源标记：方案条目右侧在来源 mod / Core 后追加数据来源——`新获取`（来自导入的新游戏快照基线）、`存档旧数据`（当前存档存活方案或 GameComponent 持有的旧方案）、`存档基线`（本存档自身的新游戏基线）、`旧版基线`（旧版本未记录来源元数据的基线）、`默认模板`（数据库默认模板）。旧存档回退模板在构造时即解析并填好来源标签，合并快照后持久化不会退化为「未知来源」。基线条目按项持久化来源（`baseline*OriginKinds`，与方案列表下标对齐），合并不同来源后读档仍分别保留；同时兼容读取旧字段 `baselineOriginKind`（1=存档基线 / 2=导入快照）与 0.5.8 的 `baselineFromImportedSnapshot`，无元数据的旧基线标记为「旧版基线」。
- 全局新游戏快照：真实新游戏（含正常自动快捷新游戏）捕获完成后，额外把四类基线 + 来源写入 `GenFilePaths.ConfigFolderPath` 下的全局快照文件 `MoonLightQoL_NewGameSnapshot_<环境哈希>.xml`（Windows 实际目录通常为 `%USERPROFILE%\AppData\LocalLow\Ludeon Studios\RimWorld by Ludeon Studios\Config\`；文件名哈希按 模组列表 / 版本 / DLC / 游戏版本 / 语言 计算，不写存档数据）。旧存档可从面板手动导入匹配快照；模组列表 / 版本 / 语言不一致时不复用；「导入快照」按钮 tooltip 会显示当前实际 Config 目录路径。自动捕获走 Crashlanded 回退时不写全局快照，避免覆盖原场景快照。
- 快照差异合并（不再整批替换）：导入快照前先用结构指纹（类别 + 标签 + 筛选 / 用药指纹；用药指纹包含成瘾 / 娱乐 / 定时 / 频率 / 情绪与娱乐阈值 / 携带数量并按药物 defName 排序）把快照与当前生效数据逐项比对。当前生效数据在已有基线时为「基线 + 可发现旧方案」，无基线时为「数据库默认模板 + 可发现旧方案」。快照中已存在的同指纹条目跳过，仅把有差异的新方案追加进基线；既有条目（含默认模板、旧存档旧数据、存档基线与新获取条目）及其来源保持不变。无任何差异时不修改基线、不写组件字段，仅提示「没有差异」。手动导入确认框显示快照总数 / 已存在跳过数 / 新增差异数，确认后只追加差异项；不替换或删除已有基线、默认模板、存档旧方案或当前方案列表。
- 自动获取新游戏方案：在已保存的存档中点击面板底部「获取新游戏方案」，确认后将放弃当前未保存进度，复制当前存档场景（复制失败时在销毁旧游戏前直接中止并留在原游戏）和玩家主意识形态（临时导出 `.rid`，在 `PostIdeoChosen()` 前设为临时新游戏玩家派系主意识形态，失败则回退游戏默认意识形态并记日志），保留场景预设起始地块（`ScenPart_ForcedMap` 不再被随机选点覆盖），通过游戏内快速开局启动一局临时新游戏（随机世界/地图，临时新游戏不存盘）。捕获完成后自动重新加载原存档：场景一致且未回退时对比快照差异并仅追加差异项（无场景弹窗；无差异时提示且不改动）；启动回退或场景不一致时取消导入、保持原基线不变并提示。读档 / 开新游戏 / 回主菜单会清空过期的「最后存档名」，异步开局失败会通过 `GenScene.GoToMainMenu` 清理 workflow，且仅接受本次 workflow 启动的临时新游戏完成通知；失败或超时则停留在当前游戏并提示手动处理。自动捕获的场景复制、意识形态导出、旧游戏销毁与新游戏初始化在同步长事件主线程执行（`doAsynchronously: false`，避免 OnGUI 销毁或后台线程调用 Unity API）；超时/完成状态由挂载在 `Root.Update` 全局 Postfix 的 `Tick` 驱动（长事件/切场景期间仍生效），`Game.InitNewGame` 抛出异常时由 Harmony Finalizer 中止捕获并清理状态；开始捕获前强制复查目标存档磁盘存在性；经典模式（classicMode）在无玩家主意识形态导出时也会同步到临时新游戏。

操作方式：

- 面板顶部指标条显示合计数量与各类型数量；每类型独立卡片内列出全部实际生成的方案名称（大屏下按双列排列）。
- 可逐条点击勾选，也可按类型「全选 / 清空」或全局「全选 / 全不选」；「刷新列表」会重新扫描当前游戏数据。
- 「插入所选方案」仅追加已勾选条目；「插入全部方案」会先弹出主题化二次确认（显示将追加的总数并说明命名 / 不改已有方案），确认后才追加全部条目。
- 插入时按「着装 → 食物 → 用药 → 阅读」顺序，将方案通过目标数据库的 `MakeNew*()` 分配到新 id 并追加到列表底部，再用虚方法 `CopyFrom()` 复制筛选 / 用药配置（`ReadingPolicy` 在源侧空筛选时有字段兜底）。
- **命名规则（仅作用于本模组本次插入的方案）**：
  - 基础名为模板原本地化 `label`，尾部追加 `（default）`（若已以 `（default）` 结尾则不重复）；超长基础名按共享上限 `MaxPolicyNameLength` 预截断，保证最终名称在改名框内可编辑。
  - 以当前数据库全部现有 label（不区分大小写）+ 本批次已插入名称为占用集合；冲突时按 Windows 资源管理器编号规则依次使用 `名称（default） (2)`、` (3)`……
  - 已有方案、新游戏原方案、手动改名方案及其默认方案指针均不会被修改；仅在插入时写入方案列表。
- 改名兼容：原版方案改名弹窗拒绝括号且长度上限 28；本模组对 `Dialog_RenamePolicy.NameIsValid` 与 `Dialog_Rename<Policy>.MaxNameLength` 做 Postfix：仅当原版因 `InvalidName` 拒绝时放宽为可打印、无控制字符且长度 `≤ 64` 的名称（不覆盖其他模组的自定义拒绝理由），上限与插入分配共享常量。

### 2. 储物筛选初始化

选中储物建筑（含 `Blueprint_Storage` 蓝图、带储物组的 `Frame` 框架，以及建筑或 `Building_TurretGun.gun` 等附属对象上的 `IStoreSettingsParent` ThingComp，如炮塔 / 迫击炮弹药筛选、生化舱营养等）或 `Zone_Stockpile` 储存区时，底部指令栏复制 / 粘贴储存设定按钮旁会显示「初始化储存设定」按钮；储物标签页（`ITab_Storage`）右上区域也提供兜底「重置 / Reset」按钮，覆盖不调用 `CopyPasteGizmosFor` 的自定义储物界面。

- **非破坏性默认解析**：只有解析到有效默认数据才写入，否则保持原设定不变（no-op）并提示：
  1. `defaultStorageSettings != null && filter != null` → 直接复制默认（筛选 + 优先级；**显式空默认筛选同样保持为空**，不回退固定筛选）。
  2. 否则 `fixedStorageSettings != null` → 复制其筛选（**显式空固定筛选保持为空**），优先级取默认；例如只有 `fixedStorageSettings` 的 `ASF_Basket` / `Vin_FR` 会恢复其自身固定列表，而不是全部可储存物。
  3. 否则仅在 `GetParentStoreSettings()` 返回真实父级数据且允许项 > 0 时复制父级筛选，优先级取默认；`Building_Storage.GetParentStoreSettings()` 在无固定筛选时返回的合成单例 `StorageSettings.EverStorableFixedSettings()` **不视为有效默认数据**。原版 `ThingComp` 储物组件（`CompChangeableProjectile` 炮塔 / 迫击炮弹药、`CompBiosculpterPod` 生物重塑舱营养）按真实新建初始化逻辑从宿主建筑 `defaultStorageSettings` 生成默认模板（无默认时为 `new StorageSettings(this)` 的空筛选 + `fixedStorageSettings` 优先级）；未确认新建默认逻辑的第三方 `ThingComp` 保持隔离并跳过（`MLQ.StorageSkipUnverifiedCompDefault`），不盲目套用更宽的 `GetParentStoreSettings()` 固定筛选。
  4. 无有效默认 / 固定 / 真实父级数据（如 ASF 基类下未提供任何筛选列表的 `Vin_CB` 纸板箱堆）→ 不调用 `CopyFrom`，跳过并记录 `MLQ.StorageSkipNoDefaultData`；不会把空筛选建筑重置为全部可储存物。
  5. 优先级来源与筛选来源分开解析，不再无条件回退 `EverStorable`；解析到 `StoragePriority.Unstored` 时兜底为 `Normal`。
- **储存区预设**：Harmony Postfix `Zone_Stockpile(StorageSettingsPreset, ZoneManager)` 记录 `zone.ID → preset` 并随 `MoonLightQoLGameComponent` 持久化；重置只使用已记录预设（支持改名 / 切换语言后仍正确恢复）。未记录预设的旧区域或非 `Zone_Stockpile` 模组自定义区域视为无数据（不显示或跳过重置），不改动当前筛选 / 优先级，不按标签猜测。
- **目标发现**：`StorageSettingsClipboard.CopyPasteGizmosFor(StorageSettings)` Postfix 优先读取 `StorageSettings.owner`（支持 Thing / ThingComp / `Zone_Stockpile` / `StorageGroup`），验证 owner 属于当前选中对象（沿 `Comp.parent` / `ParentHolder` / 炮塔 `gun` / 储存组成员关系），再按本帧实际提供的目标缓存执行；选择图收集允许非建筑 `IStoreSettingsParent` / ThingComp（不再要求 `def.building != null`）。
- **共享储存组**：同组共享同一 `StorageSettings` 按有效 Settings 去重只重置一次；默认从触发目标对应的选中成员解析，否则取第一个成员，避免随机成员污染全组；成员选择同时支持 `Thing` 与储存区成员（按储存区预设恢复）。
- **兼容与容错**：每次点击实时读取默认设定与 `GetParentStoreSettings()`；单个目标读取 / 解析异常按目标隔离为警告并继续其他目标；读取异常不会导致空写入。写入前为每个目标保存完整 `StorageSettings` 副本，`CopyFrom` 抛异常时自动回滚并校验恢复结果；回滚失败单独记录错误日志与 `MLQ.StorageResetRollbackFailed` 提示，不伪装成「未改动已跳过」。
- **缓存**：选中目标按帧 + 选择引用缓存并在每帧清理；`Game.Dispose` 同时清理缓存与区域预设记录；换档 / 回主菜单 / 切图后不保留旧地图引用；区域预设导出时清理当前地图已不存在的储存区 ID；批量重置遍历前拷贝目标快照，避免回调清空缓存列表导致漏重置。
- **入口优先级**：`CopyPasteGizmosFor` 与 `PlaySettings.DoPlaySettingsGlobalControls` Postfix 使用 `[HarmonyPriority(Priority.Last)]`，确保在其他同目标 Postfix 之后追加而非覆盖。
- 可在面板「储物设置」页通过 MD3 开关关闭指令 / 标签页入口（设置默认开启，写入 ModSettings）；指令不设默认快捷键。

### 3. 功能开关（从 ModernExpandMenu 迁入并适配 1.7）

面板「功能开关」页拆为「常规功能」与「Mod 上传优化」两个子页签（统一下划线动画），低耦合开关只影响本机行为 / 界面，写入本模组 ModSettings（不写存档）：

**常规功能**

| 开关 | 行为 |
|------|------|
| 界面动画 | 统一控制 `UiAnim` 驱动的页面、悬停、滑条、输入框、滚动与弹窗过渡；关闭后所有动画立即吸附目标值，开启时游戏暂停也流畅。提供 3 档速度预设：舒缓（默认，0.65x）/ 标准（0.85x）/ 轻快（1.0x）；窗口打开 / 关闭 / 最大最小化等几何动画时长同步按 `1 / SpeedScale` 缩放（不改动 Alt+F4 确认的 2 秒放行窗） |
| Alt+F4 退出游戏二次确认 | 开启后按 Alt+F4 或点击窗口关闭按钮时，通过 Harmony Prefix 拦截 RimWorld 1.7（Waylith）的 `EngineApplication.RequestShutdown("WindowClose")` 并弹出随当前 MD3 / Win10 风格变化的 `Dialog_UiConfirm` 确认框（局内提示未保存进度可能丢失，主菜单使用简明文案），确认后才放行退出；游戏内正常菜单退出（`Root.Shutdown` / `Quit(0)`）与系统关机 / 注销（`SessionEnding` / `Terminating`）自动放行，连按 Alt+F4 不会叠弹多个确认框；仍保留 `Application.wantsToQuit` 兜底 |
| 禁用开发者模式伪翻译 | 开发者模式下未翻译文本直接显示原文，不再变成带重音伪翻译字符；关闭面板后刷新界面文本 |
| 空格键仅暂停、不解除暂停 | 已暂停且本次 `TickManager.TogglePaused` 由 `KeyBindingDefOf.TogglePause` 触发时保持暂停；暂停按钮等其他解除方式不受影响 |

**Mod 上传优化**

| 开关 | 行为 |
|------|------|
| 强制显示「上传/更新到创意工坊」按钮 | 跳过 `Prefs.DevMode` 与 `ModMetaData.CanToUploadToWorkshop()` 校验，在模组「更多操作」中始终显示原版上传 / 更新入口；不自动上传，点击后仍走原版确认与 `Workshop.Upload` |
| 跳过创意工坊上传确认等待倒计时 | 任何设置了 `interactionDelay > 0` 的 `Dialog_MessageBox` 立即可交互（如创意工坊上传确认 6 秒倒计时） |
| 自定义创意工坊更新日志 / 发布工作台 | 仅在更新已有工坊条目（`PublishedFileId != Invalid`）时生效：拦截原版法律确认弹窗并打开基于 `UiDialogBase` 重写的 `Dialog_WorkshopWorkbench`「创意工坊发布工作台」（MD3 / Win10 双风格，720×600 紧凑布局），顶部展示 112×63（16:9）预览图 / Mod 名称 / 无千分位 `ID: <PublishedFileId>`（可点击复制，仅版本非空时显示版本）；中部三张全宽卡片——多行更新日志（留空回退原版时间戳，记住草稿，带字数 Badge 与清空）、由开关驱动平滑展开的「同时同步 About.xml 介绍 (`<description>)`」卡（实时 `cur / 8000` 徽标与软 / 硬限变色，可微调本次上传介绍且不修改本地 About.xml，关闭同步时不可展开编辑）、点击标题栏展开的高级发布选项卡（翻译 Mod / AssetBundle / 跳过源贴图，关闭 AssetBundle 时禁用并清空跳过源贴图）；底部完整显示法律协议提示与可点击的 Steam 协议链接、倒计时开始按钮；开始上传前将高级选项写回 `mod`，并将原窗口内平滑切换为烘焙 / Steam 提交分阶段进度条（读取 `Workshop.GetUpdateStatus` / `Workshop.CurStage`）与完成态（带打开工坊页按钮，抑制原版自动重复打开）或失败态（可「返回编辑」重试）。`Workshop.SetWorkshopItemDataFrom` Postfix 仅在 `!creating` 且勾选同步时补调 `SteamUGC.SetItemDescription`；`SteamUGC.SubmitItemUpdate` Prefix 在提交阶段把用户填写的日志替换进 change note；`Workshop.OnItemSubmitted` / `OnItemCreated` Postfix 通知结果；上传失败 `Dialog_MessageBox` 仅按本地化失败前缀匹配接管，不拦截无关弹窗；新建条目仍走原版流程；取消 / 上传中不发送更新 |

伪翻译 / 上传等待 / 强制上传 / 空格暂停 / 自定义更新日志与发布工作台分别对应 `Patches/Patch_DisablePseudoTranslation.cs` / `Patch_SkipUploadDelay.cs` / `Patch_ForceWorkshopUpload.cs` / `Patch_SpaceOnlyPause.cs` / `Patch_WorkshopUpdateLog.cs` 与 `UI/Dialog_WorkshopWorkbench.cs`；多行输入框基于原生 `Text.CurTextAreaStyle` 克隆透明底，支持中文输入法 / 英文 / 退格 / 复制粘贴。界面动画由 `UiKit/Core/UiAnim.cs` 提供，并实时绑定 `UiAnim.Enabled` 与 `UiAnim.SpeedScale`（设置字段 `uiAnimationSpeedPreset`）；Alt+F4 退出二次确认由 `Patches/Patch_QuitConfirmation.cs`（`QuitConfirmationGuard` + `Waylith.EngineApplication.RequestShutdown` Prefix 仅拦截 `WindowClose` + `Root.Shutdown` 2 秒放行窗 + `Root.Update` 弹窗 + `Application.wantsToQuit` 兜底）实现。

### 4. 好多猫工具箱静默自动适配（可选）

安装并启用 ManyCats Toolbox Continued 时，面板新增「好多猫工具箱」页，未安装时整页隐藏、不报错、不声明硬依赖。全部通过运行期反射完成，不改 ManyCats 源码 / 程序集：

- **设置管理自动适配**：反射枚举 `ManyCatsToolboxSettings` 与 `MaintenanceSettings` 的公共字段；解析 ManyCats 自身设置页绘制方法（`DrawCombatSettings` / `DrawQolSettings` / `DrawDlcSettings` / `DrawBuildLogisticsSettings` / `RangeFinderFeature.DrawSettings` / Maintenance 设置 UI 补丁等）的 IL，自动把字段映射到对应页签；按命名约定（`MCT_Settings_<PascalField>`、`_Tooltip` / `_Tip`）自动查找本地化标签与提示；未在显式适配表中的新字段自动生成通用控件（bool 开关、int/float 字符串输入校验、string 文本输入、enum 循环切换），放入所属页签底部的「自动识别的新增设置」分组，并尝试按 `enableFoo → Features.FooFeature.ApplyCurrentSettingToDefs/ApplySettings/SettingChanged/SettingsChanged` 命名约定调用刷新方法。当前版本 IL 扫描映射了 152 个设置字段引用（页签归属），另有显式适配表提供更好用的控件（滑条、颜色列表、快捷键循环、文本校验等）。
- **设置读写**：通过反射读写 ManyCats 自己的 `ManyCatsToolboxMod.Settings` / `MaintenanceMod.Settings`，变更后调用其 `Mod.WriteSettings()`（Additions 4 项走其 `ManyCatsToolboxSettingsApi.Set*`；部分设置调用其原版刷新方法如 `ChunkStackLimitFeature.ApplyCurrentSettingToDefs`、`HighFrequencyPatchManager.SyncNow`、`ChunkAutoHaulFeature.ApplySettings`、`EmergencySystem.SettingChanged` 等），写入目标仅为 ManyCats 的 ModSettings XML 配置文件，不写存档。
- **搜索（多词 + 拼音）**：页签栏上方提供主题化搜索框（复用 `UiWidgets.TextField`，空内容显示占位提示，右侧显示「匹配 N 项」与「清空」按钮）。搜索词按空白拆分为多个关键词（AND 匹配），每个关键词同时匹配条目的本地化标题、完整说明 tooltip 与原始字段名 `Member`；搜索词非空时跨全部 4 个页签统一检索，按「页签标题 → 分组标题 → 命中条目」归类展示，自动隐藏空分组与纯 Info 行，无匹配时显示空状态提示；搜索词变更时重置滚动位置并重建布局。可选适配「快速拼音搜索」Mod（`assssssqwww.PinYinSearchFast`，Workshop 3669093019）：`UI/PinyinSearchBridge.cs` 经反射查找 `PinYinSearchFast.SearchHelper.TrySearch(string, string)` 并用 `Delegate.CreateDelegate` 缓存为强类型委托，普通大小写不敏感 `IndexOf` 未命中时再调用拼音匹配；未安装或调用异常时平滑退化为普通文本搜索，无硬依赖、不报错。
- **布局修正**：技能上限行测量前先同步初始化 `manyCatsSkillCapBuffer`（读取当前 `customSkillLevelCap`），避免首次进入 QoL 页签滚到该行时高度跳变；`EnsureManyCatsLayout` 缓存校验纳入 `ManyCatsBridge.GetRangeFinderColors()?.Count`，外部增删颜色列表后自动重算布局高度。
- **功能入口**：除全部开关外，另提供 ManyCats 自带的「一键启用全部功能」按钮（点击后弹出主题化二次确认对话框，确认后才启用并写入 ManyCats ModSettings）、紧急响应 / 撤离进度 / 殖民者分组与快捷键 / 关系控制面板入口按钮；按钮在无存档时给出 ManyCats 原文提示。

### 5. 系统通知（进程内原生 WinRT Toast）

面板「系统通知」页（仅 Windows 启用；非 Windows 平台安全静默跳过、不报错）把游戏内信件（Letter）与消息（Message）实时推送到 Windows 通知中心。完全在 RimWorld 进程内通过 `combase.dll` 原生 WinRT COM（`RoGetActivationFactory` / `IToastNotificationManagerStatics` / `IXmlDocumentIO.LoadXml` / `IToastNotificationFactory` / `IToastNotifier.Show`）发送 `ToastGeneric`，不依赖外部 `.exe`、WinRT SDK DLL 或命名管道；首次发送时通过 `IShellLinkW` + `SHGetPropertyStoreFromParsingName` 在开始菜单创建指向 `Environment.ProcessPath` 的快捷方式并写入 AUMID `RimWorld.MoonLightQoL`；独立后台线程队列发送并释放 COM / HSTRING 引用，不阻塞且不触碰游戏主线程 API。

- **捕获与筛选**：Harmony Postfix 挂载 `LetterStack.ReceiveLetter` 与 `Messages.Message`（仅推送 `Messages.IsLive` 存活消息）；总开关默认关闭，开启后可按「信件 / 消息」总类与 4 种信件类型（威胁 / 任务加入 / 成长 / 其他）、4 种消息类型（威胁 / 负面 / 正面 / 中性）分别筛选；默认仅游戏窗口失焦时推送（`GetForegroundWindow` + 进程 ID 匹配当前进程）。DLC 相关 Def 分类统一通过 `DefDatabase<T>.GetNamedSilentFail` 安全查询，不硬依赖 Biotech / Anomaly / Odyssey。
- **合并与去重**：进程内结构化流水线（无命名管道 / 换行协议）。信件作为事件锚点：先到的伴随消息进入 500ms 先行缓冲，随后信件将其置于正文前，并在合并窗口（不合并 / 1 / 2 / 5 秒，默认 2 秒）内持续吸收后续消息；合并条数超过 8 条时附本地化「……另有 N 条」。可选 200ms 短时去重（默认关闭）。无锚点的消息最多等待 500ms 再单独推送；`Game.Dispose` 清理未发送缓冲。
- **语义排版与字节闸门**：正文用 `ColoredText.StripTags()` 剥离 `<color>` / `<b>` 等富文本标签并压缩连续空行；正文首个非空行与标题相同则自动去除。Toast 采用三段式 `ToastGeneric`：单行标题（安全上限 100 字符）、干净正文或合并摘要行、`placement="attribution"` 元信息（如「信件 · 重大威胁 · 殖民地名」/「消息 · 任务完成 · 殖民地名」，存档中自动附当前殖民地 / 定居点名称）。最终 XML 严格校验 UTF-8 字节数 `<= 4200`（低于 Windows 5120 字节硬上限），超限时按 UTF-8 安全截断并保持 XML 合法；开启「仅重大威胁发声」时为非 `ThreatBig` 通知写入 `<audio silent="true"/>`，重大威胁保留默认提示音。
- **页面与操作**：新增导航页「系统通知 / System Notifications」，沿用 `UiKit`（MD3 / Win10 双风格、三级字号、顶部一句摘要 + `?` 自绘 Tooltip 详述、全部动画 `UiAnim`、自绘滚动条）。卡片排布统一交给 `UiFlowLayout.UpdateBalanced` 做按列高均衡的自动推容（宽屏双列协调、操作按钮不掉出视口）。提供「发送测试通知」（无视「仅后台」限制，页内显示发送中 / 成功 / 失败 / 非 Windows 提示）与「恢复默认设置」（`Dialog_UiConfirm` 二次确认，仅重置通知项，不影响其他设置）。设置持久化字段：`enableWindowsNotifications`、`notifyOnlyWhenUnfocused`、`enableLetterPush` / `enableMessagePush`、`letterPushThreat` / `letterPushQuest` / `letterPushGrowth` / `letterPushOther`、`messagePushThreat` / `messagePushNegative` / `messagePushPositive` / `messagePushNeutral`、`notificationMergeWindowOption`、`notificationShortTimeDedup`、`notificationMuteNonThreat`。

### 6. Need Bar Overflow 设置（可选）

安装并启用 `AmCh.NeedBarOverflow` 时，面板动态显示「Need Bar Overflow / Need Bar Overflow 设置」导航页（未安装时整页隐藏，零硬依赖反射桥接 `NeedOverflow/NeedOverflowBridge.cs`）。页内提供两个子页签：

- **NBO 设置**：左侧分类列表（`UiKit` 通用 `UiMasterDetailNav`：未选中透明底仅 hover 浅高亮，MD3 选中 13f 柔和圆角容器 / Win10 选中 `#252525` 全宽底 + 左侧 3px Accent 竖条）+ 右侧详情区的 Master-Detail 排版（窄窗自动折叠为顶部导航网格 + 详情），各设置行统一接入 `UiSettingsRows` 与 `UiWidgets.SliderWithInput`（固定宽度数字输入框、非法输入红框校验）。溢出上限对数滑条支持无限上限：最右端 `2.002` 哨兵写回 `PositiveInfinity`，拉满显示 `∞`，输入 `∞ / inf / infinity / +inf / infinity / 无限` 同样写回无限，有限数值限制在 `100% ~ 10000%`；包含 5 类：溢出上限（`Setting_Common.overflow`，按原始值编码：`raw >= 0` 启用且等级 `lvl = raw`，`raw < 0` 禁用且 `lvl = -raw - 1`，允许 `+∞`）、食物设置（`Setting_Food+OverflowStats_Food` 前 5 项：OverflowBonus / DisableEating / NonHumanMult / GourmandMult / ShowHediffLvl，OverflowBonus 与 ShowHediffLvl 同样支持无限上限；写入时克隆替换静态数组引用，避免原地修改共享默认数组 `dfltStats`；`HealthStats` 二维表首版只读折叠）、速率修正（`OverflowStats_DrainGain<Need_Rest / Need_Joy / Need_KillThirst>` 的 FastDrain / SlowGain）、成员范围（`ChecksByType.membershipSetting` 12 项，Biotech 等项按运行时条件显隐）与手动禁用（`ManualConfig.disablingDefs_str` 4 类，修改后调用 `ManualConfig.ParseDisablingDefs()`）。
- **QoL**：智能睡眠全局设置 + 单格 2×2 紧凑 Gizmo（75×75，四格各 36×36、间距 3px；完全使用当前 MD3 / Win10 主题绘制，不再使用原版蓝灰贴图；左键点击「闲补 / 强补 / 休息」弹出主题化 `UiMenuWindow` 下拉选单直选目标，右键快捷清空，右下「作息」直接切换智能作息；重睡滞回滑条以百分比显示并支持输入，如 `15%`）：
  - 左上「闲补（Maintain）」：非 `Work` 时段（Anything / Joy / Sleep）低于设定值主动补觉，进入工作时段立即停止，不占工作时段；
  - 右上「强补（Direct）」：无视作息强制睡到设定值后自动关闭，并带短暂防重入冷却；优先级最高；
  - 左下「休息（Sleep Target）」：只管理 `Sleep` 时段，低于目标主动去睡；达到目标且够撑到时段结束即视为自由时段（`Anything`）继续干活，白天自由时段不主动补觉；
  - 右下「作息（Smart Schedule）」：自动兜底起床（`Sleep` 结束）≥100% 且刚进入 `Work` 时 ≥75%，若左下休息目标更高则取两者较大值；
  - 目标选项为关闭或分段步进（50% ~ 200% 步进 25%，200% ~ 500% 步进 50%，>500% 含 `Infinity` 追加 1000% 并在有限上限 ≤1000% 时补精确上限；睡眠目标本身禁止设为无限，`ClampTarget` 过滤非有限值；Gizmo Tooltip 对无限上限显示 `∞`）；按 `pawn.thingIDNumber` 持久化到 `MoonLightQoLGameComponent`，读档清理失效条目；数值统一读取 `Need_Rest.CurLevel` 绝对量与逐人 NBO 有效上限（含 `SlowGain` 恢复 / `FastDrain` 消耗预测），状态机为 `Idle / SeekingBed / Sleeping / Satisfied` 并绑定当前连续 `Sleep` 窗口，重睡滞回按 `Max(0, 目标 - 差值)` 计算；
  - 全局设置：智能作息（默认开）、全局默认休息目标（默认 100%）、重睡滞回（默认 15%）、底栏紧凑 Gizmo 显示（默认开）、临睡防拖堂（默认关，附可选超级工程最大允许拖堂上限，默认 0=不设例外）；
  - 临睡防拖堂仅处理 `!job.playerForced` 自动任务：按真实剩余睡眠时间（`estimatedBedTick = now + 剩余任务 + 到床边躺下 + 恢复所需` 并含 NBO `SlowGain` 预测）判断，未接新活跳过；进行中自动任务完成度 `<75%` 中断去睡、`≥75%` 允许收尾；正向 `IJobProgressProvider` 注册表覆盖 `DoBill`（医疗豁免）、`Frame`、采矿、砍树 / 收割、播种，未知第三方 Driver 及战斗 / 救援 / 仪式 / 已拿货搬运默认豁免；`JobGiver_Work.TryIssueJobPackage` 拒绝新任务时对未启动新 Job 返还 Job 池并加短冷却；
  - Harmony 挂点优先 Postfix `RestUtility.WakeThreshold` / `FallAsleepMaxLevel` 并辅以 `ShouldWakeUp` / `CanFallAsleep` 后置修正，Postfix `JobGiver_GetRest` / `JobGiver_Work` 优先级与任务生成、`Pawn_JobTracker.JobTrackerTick` 中断检查与 `Pawn.GetGizmos` 追加 Gizmo；**不** Transpile `Toils_LayDown.LayDown`，**不**改全局 `Pawn_TimetableTracker.CurrentAssignment`，仅决策层映射有效作息。

写入防抖约 400ms（切页签 / 关闭面板时强制 flush），提交顺序为 `ParseDisablingDefs`（如有改动）→ `Cache.CanOverflow_Clear()` → `NeedBarOverflow.ModInstance.WriteSettings()`（不可用时回退 `PatchApplier.ApplyPatches()`）；不在拖动滑条时逐帧调用 `ApplyPatches()`。页面只读浏览不会修改 NBO 配置。

### 7. YAOPT 兼容页（可选）

安装并启用 `sz.yaopt` 时，面板动态显示「YAOPT Compatibility」页（未安装时整页隐藏，零硬依赖反射桥接 `YaOpt/YaOptBridge.cs`；绝不静默修改第三方 YaOpt 配置）。提供两项低侵入兼容补丁（各自独立开关、版本 / 签名探测，异常或签名缺失时自动降级并给出明确状态 / 提示）：

| 补丁 | 行为 |
|------|------|
| `ProjectEConstructionGuard` | 仅在检测到 `Natsuki.ProjectE` 时启用：针对 `EnergyCondenserConstructionUtility` 收紧供料资格与有效接触格可达性（使用独立 `GenAdj.CellsAdjacent8Way` + `WalkableBy` + `CanReach` + `ReachabilityImmediate.CanReachImmediate` 检查，不依赖已被 YaOpt 改写的 `CanTouchTargetFromValidCell` / `RCellFinder.TryFindGoodAdjacentSpotToTouch`）；在 `HasJobOnThing` 扫描阶段禁止 ProjectE 立即生成材料（`TrySpawnMissingConstructionResources` 前缀拦截），确保扫描阶段不扣资源、单一供料所有权；`ResourceDeliverJobFor` Postfix（Priority.Last）清理不可达结果，避免与 `OptConstructDeliverResources` 竞态 |
| `ReplaceStuffFrameCacheGuard` | 仅在检测到 `Memegoddess.ReplaceStuff` 时启用：针对受 ReplaceStuff 影响的特殊 Frame（`ReplaceFrame` / `IsNewThingReplacement` 普通 Frame），在 `Frame.WorkToBuild` 期间同时旁路 YaOpt `OptFrameWorkToBuildCache` 的 `TryGet` 与 `Store`，避免特殊 Frame 反向污染普通 Frame 缓存；找不到稳定挂点时自动降级为只读告警并提示手动关闭 `OptFrameWorkToBuildCache` |

页面下方提供只读冲突诊断与建议，清楚标注 3 项保守规避项：ProjectE TimeWatch × `OptFastThingPhase` / `OptFastTickInterval`（需重启；`OptLocalDateCache` 暂不干预）、AccelerationTorch × `OptFastThingPhase` / `OptMinifiedTickRate`（`Thing.DoTick` 双 Transpiler，需重启）、NeedBarOverflow × `OptFoodNeedLocalHoist`（`Need_Food.NeedInterval` IL 碰撞，建议关闭）。提供「复制诊断信息」按钮；若用户点击「Disable & write」，必须经由主题化二次确认框确认后才调用 `YaOptBridge.TrySetOptionEnabled` 写入 YaOpt 自己的 ModSettings，并明确提示「Harmony 项读档生效 / Prepatcher 项需重启游戏」。

### 8. 游戏内自由面板

- **入口**：右下角全局功能按钮（通过 `PlaySettings.DoPlaySettingsGlobalControls` 追加，使用本模组自定义图标 `UI/Commands/MLQ_OpenPanelIcon`，贴图缺失时回退 `TexButton.OpenInspectSettings`），或从原版「选项 → Mod 设置 → MoonLight QoL」中的「打开 MoonLight QoL 面板」按钮打开（主菜单与游戏内均可用；点击时关闭当前 Mod 设置对话框，避免模态窗口遮挡面板）。
- **外观**：仿 Windows 桌面窗口：圆角 / 直角卡片 + 1px 描边 + 极弱阴影；顶部标题栏含应用图标、标题、界面风格切换按钮与最小化 / 最大化（还原）/ 关闭按钮（关闭悬停使用 Error 高亮）。MD3 模式标题栏与内容区之间保留细分割线；Win10 模式标题栏收紧为 36f，右上角三按钮齐边贴顶为直角 46×36（关闭悬停平滑过渡为 #E81123 Windows 红 + 白图标）。
- **双界面风格（标题栏一键切换，写入 ModSettings）**：
  两套风格都以官方文档为准则做**结构级**区分（不只是换色 + 调圆角）。样式层独立为 `Source/MoonLightQoL/UiKit/`（零业务依赖）：`Core/UiTheme` 持有 `UiStyleKind`、`UiThemeTokens` 与 `IUiStyleRenderer`；`Styles/Material3` 与 `Styles/Win10` 各自提供色板 Token 与渲染器；业务页面只调用 `UiWidgets` / `UiText` / `UiTheme` / `UiAnim` / `UiTooltip` / `Dialog_UiConfirm`，不再包含任何风格分支判断（`uiStyle` 持久化兼容旧值 `Fluent` / `FluentDesign` / `Fluent2`，新值写入 `Win10`）：

  | 组件 | Material Design 3 | Windows 10 Dark（UWP / Fluent 1） |
  |------|--------------------|------------------------------------|
  | 窗口骨架 | 基底 `Surface` + App Bar `SurfaceContainer` + 导航 `SurfaceContainerLow`；层级仅靠 Tonal Surface 阶梯，无白高光边、无阴影；Dark Primary 为 Tone 80 柔和浅蓝 `#9CCAFF`（OnPrimary `#003258`） | 全直角 0f 几何；标题栏与左侧导航全高纯平 `#1F1F1F`，右侧主内容 `#0C0C0C` / `#111111` 纯净平面（无圆角嵌套容器），以 1px `rgba(255,255,255,0.08)` 清晰分割线分层；短标题栏 36f + 齐边贴顶 46×36 直角三按钮；Accent 填充 `#0078D7` 配纯白 `OnPrimary` |
  | 导航 | 折叠态为 56×32 完整胶囊指示器（16f），展开态为 13f 柔和圆角矩形（对齐 Material 3 2026 的 Material Wrapped! 风格，悬停背景共用同一圆角与矩形），文字居中在胶囊下方；选中指示器跨项垂直滑动 | 左侧全高 `#1F1F1F`；选中项左侧紧贴边缘 3×24px 锐利 Accent 竖条 + `#252525` 扁平底色（指示器跨项垂直滑动）；hover 仅用柔和浅亮填充（不画矩形白框）；热区、hover 与选中指示器全宽对齐 |
  | 页签 | Primary Tabs：透明底 + 全宽 1px `OutlineVariant` 分割线 + 3px 顶部圆角 `Primary` 激活指示条（水平滑动） | 无边框 Win10 Pivot 页签头（无分段灰底槽）+ 选中底部 2px 锐利 Accent 下划线（水平滑动） |
  | 开关 | 52×32：关 `SurfaceContainerHighest` + 2px `Outline` 描边 + 16px 圆点；开 `Primary` 填充 + 24px `OnPrimary` 圆点内嵌 `Check` 勾选图标；带悬停 State Layer 光环与按压微放大 | 44×20 胶囊轮廓：关 `#2B2B2B` 轨道 + 2px 亮描边 + 浅色 10px 圆形滑块；开 Accent `#0078D7` 实心 + 10px 滑块，开态悬停提亮 `#1A88E0` / 按下 `#005A9E`；空间充足时旁侧显示本地化「开 / 关（On / Off）」 |
  | 滑块 | M3 Expressive：8px 圆角粗轨道（激活 `Primary` / 未激活 `SurfaceContainerHighest`）+ 4×22 竖直药丸 Handle（左右 4px gap）+ 末端 4px Stop Indicator | 2px 利落横轨 + 8×24 radius 4px 圆角胶囊手柄（默认 Accent `#0078D7`，hover 提亮为纯白） |
  | 输入框 | Outlined TextField：6px 圆角 + `Surface` 底 + 全周 1px `Outline`，聚焦全周 2px `Primary`；错误 `Error` | 直角 2px 全边框（静息 `rgba(255,255,255,0.40)`、hover `#FFFFFF`、focus `AccentFill` `#0078D7`）+ `#141414` 底色（非 Win11 仅底线焦点条） |
  | 按钮与卡片 | 按钮 8~10 圆角，区分 Filled（`Primary`/`OnPrimary`）、Filled Tonal（`SecondaryContainer`/`OnSecondaryContainer`）、Outlined；Hover 8% / Pressed 12% 内容色状态层；卡片纯 Tonal 无高光；对话框 28f 圆角 | 普通按钮直角 `#2B2B2B` 实心、默认无边框，仅 hover 浮现 2px Reveal 亮边 `rgba(255,255,255,0.45)`；强调按钮 `#0078D7` 配纯白文字 + 悬停提亮 / 按下加深 `#005A9E`；卡片 `#111111` 扁平 1px 细描边（无顶部高光、无黑阴影）；滚动条直角细条（静息 6px，hover / 拖动平滑展开 10px） |
  | Tooltip / 菜单 | 8f 圆角 `SurfaceContainerHighest` 深色卡片 + 1px `Outline` 描边 + 更清晰的层级阴影 + OnSurface 文字；系统菜单圆角卡片 + 状态层 hover | 0f 直角 `#2B2B2B` + 1px `#454545` 描边 + 轻阴影；系统菜单 `#2B2B2B` + `#454545` 描边 + Accent hover |
- **类 Windows 非模态行为**：
  - 位于 `WindowLayer.GameUI` 且 `absorbInputAroundWindow = false`、`forcePause = false`、`preventCameraMotion = false`：面板打开时不暂停游戏、不阻挡其他窗口与地图交互。
  - 点击其他窗口时按 `WindowStack` 规则由被点击窗口置前，本面板自动让位；再次点击本面板则重新置前；其他 `Dialog` / 浮窗层级窗口始终可正常交互。
  - 拖动标题栏与右下角缩放均通过 `WindowUpdate` 每帧读取全局鼠标位置（`UI.MousePositionOnUIInverted`）驱动；光标快速移动或移出窗口时不会丢事件、断触。
- **窗口行为**：
  - 仅标题栏区域可拖动，正常拖动不限制位置；窗口四边与四角均可拉伸缩放，不限制拉伸后的位置与尺寸，最小内容区 820×560。打开面板或分辨率变化恢复位置时会保证标题栏至少有 180×56px 留在当前屏幕内，避免整窗移出屏幕后无法抓回（不限制正常拖动 / 缩放）。
  - 缩放指示器使用 Windows 系统默认缩放光标（Waylith `SystemCursor`：`EwResize` / `NsResize` / `NwseResize` / `NeswResize`），不再使用自绘光标纹理；光标只在可见窗口矩形内的边框带（6px）与角落命中区（12px）亮起，命中区域与实际开始缩放的区域完全一致，标题栏按钮实际矩形内不触发缩放。恢复自定义光标前会清除 Unity 光标缓存，避免 Waylith 系统光标与缓存不同步导致缩放光标卡住不恢复。
  - 最小化折叠为仅标题栏，可点击标题栏按钮或双击标题栏恢复；收起状态下仍可拖动标题栏移动，并可拖动左右边缘横向调整宽度（保持收起高度）；移动与宽度变化会同步记入之后恢复的普通窗口矩形。最大化填满屏幕；打开 / 关闭 / 最小化 / 最大化 / 还原 / 恢复均带缓动动画，最小化折叠期间内容随窗口收缩裁切而非瞬间消失，最大化 / 还原图标平滑切换，关闭动画结束后才真正 `Close()` 且不会污染记忆的普通窗口位置。
  - **最大化标题栏拖动还原**：最大化后按住标题栏拖动超过 4px 会还原为之前的普通窗口尺寸，并按光标在标题栏中的相对位置定位窗口、继续跟随鼠标拖动（单击不拖动保持最大化）；标题栏与上边缘 6px 缩放带重叠时，鼠标按下优先判定为缩放而非拖动窗口。
  - **经典系统菜单**：左键单击左上角月亮图标（图标本身无悬停背景高亮，贴合原生 Windows 10 标题栏），或在标题栏任意空白处右键单击，会在点击位置 / 图标正下方弹出顶层 Windows 经典系统菜单（独立顶层窗口，最小化时同样可用）：「还原(R)」（仅最大化或最小化时启用）、「移动(M)」（方向键移动模式，Enter / Esc 完成）、「大小(S)」（仅非最大化 / 最小化时启用，方向键调整大小，Enter / Esc 完成）、「最小化(N)」（仅非最小化时启用）、「最大化(X)」（仅非最大化时启用）、分隔线与「关闭(C)」（右侧对齐 `Ctrl+W` 提示）；配齐还原 / 最小化 / 最大化 / 关闭小图标与禁用态置灰，菜单项带悬停 / 按下动画、菜单整体淡入展开；点击菜单外、Esc、R/M/S/N/X/C 快捷键或点击条目关闭；Ctrl+W 也可直接关闭面板（文本输入框聚焦时不抢占）。双击左上角月亮图标按标准 Windows 行为直接关闭窗口；系统菜单关闭 `closeOnClickedOutside` 并由 `Notify_ClickOutsideWindow` 自行接管外部点击与图标双击判定，单击不会误判双击秒关，独立第二次双击可稳定关闭窗口。
  - **仅面板内操作关闭**：Esc、回车、点击窗口外均不会关闭面板（Esc 仅关闭已打开的右键菜单或退出移动 / 大小模式），关闭途径为标题栏关闭按钮、系统菜单「关闭」、Ctrl+W 或双击左上角月亮图标（均带退场动画后调用 `Close()`）；上层模态窗口（`absorbInputAroundWindow`）阻塞输入时，面板不会响应边缘缩放 / 拖拽 / 光标切换，并会取消进行中的拖拽或缩放。
- **平板 / 大屏结构与动画**：
  - 左侧导航栏（大屏为展开式导航 + 数量徽标，窄窗口平滑折叠为紧凑图标栏）：切换「默认方案」「储物设置」「功能开关」「系统通知」，以及运行时检测到对应模组时动态追加的「好多猫工具箱」「Need Bar Overflow」「YAOPT Compatibility」页面（未安装时整页隐藏、当前页自动回退「默认方案」）；MD3 下为圆角选中底色（折叠 56×32 胶囊 / 展开 13f 柔和圆角矩形），Win10 下为全高纯平 `#1F1F1F` + 左侧贴边 3×24px 锐利 Accent 竖条 + `#252525` 扁平底色；选中指示器跨导航项垂直平滑滑动。
  - 「默认方案」页：顶部标题 + 刷新 / 全选 / 全不选工具栏；5 张指标卡（总计 + 四类数量）；可滚动分类卡片网格（宽屏双列、窄屏单列，跨阈值时平滑过渡）；每张卡片内的方案条目以**子列表项目块**呈现（36px 高、8px 间距、圆角块背景）：左侧复选框 + 方案名称，右侧以低可视度标明添加该方案的来源 mod 与数据来源（新获取 / 存档旧数据 / 存档基线 / 旧版基线 / 默认模板）；项目块按「名称 + 来源」文字长度动态计算宽度并自动换行，面板过宽时自动多列排布，过长文本自动省略；底部固定操作栏显示已选数量、状态 / 结果提示与「插入所选方案」「插入全部方案」按钮。逐条、分类「全选 / 清空」与全局「全选 / 全不选」均已生效。
  - 「储物设置」页：大屏双卡片布局（左侧开关与状态卡、右侧使用说明 + 指令预览卡），窄屏自动堆叠，跨阈值时平滑过渡。
  - 「功能开关」页：顶部「常规功能」/「Mod 上传优化」两个子页签（`PanelSubTabs.cs` 统一上滑下划线 / 平滑指示条），常规页含界面动画（3 档速度分段滑块：舒缓 / 标准 / 轻快）、Alt+F4 退出二次确认、禁用伪翻译、空格仅暂停；上传页含强制上传按钮、跳过上传确认等待与自定义更新日志；卡片按宽度响应式排列（< 760 单列、≥ 760 双列、≥ 1450 四列），每张卡片的说明文字以次要样式（Tiny + `OnSurfaceVariant`）常显。
  - 「Need Bar Overflow」页：顶部「NBO 设置」/「QoL」子页签；NBO 设置使用左侧分类列表 + 右侧详情 Master-Detail（窄窗折叠为顶部按钮栏），QoL 为可滚动全局设置页（智能作息 / 默认休息目标 / 重睡滞回 / 紧凑 Gizmo / 临睡防拖堂及可选最大拖堂上限）；「YAOPT Compatibility」页：补丁开关卡 + 可滚动冲突诊断与建议卡；页面布局复用 `UiKit` 与 `UiFlowLayout` / `UiText` / `UiWidgets`，不引入额外风格分支。
  - 「系统通知」页：大屏双列卡片（常规 / 推送范围 / 通知合并 + 信件类型 / 消息类型 / 实用操作），由 `UiFlowLayout.UpdateBalanced` 按列高均衡分配，窄屏自动单列；开关行使用主题化表面块 + Tiny 说明，合并窗口为 4 档分段滑块，操作卡提供测试通知 / 恢复默认与状态提示。
  - 「好多猫工具箱」页：顶部一键启用全部功能按钮（需主题化二次确认对话框）+ 4 个页签（战斗 / 便捷 / DLC / 额外功能）+ 可滚动设置卡片（开关、滑条、输入框、循环按钮、颜色列表、对话框入口按钮）；卡片按内容宽度响应式排布（< 760 单列、≥ 760 双列、更宽时按最小列宽 400 自动 3/4/5/6 列），每项设置的 tooltip 说明以次要样式在控件下方最多常显 2 行（超长截断并追加 `...`，悬停整张卡片查看完整说明），分组标题 / 说明文字 / 颜色列表横跨整行；自动识别的未来新增设置会出现在对应页签底部。
  - **字号层级**：页面主标题、指标条统计数字与弹窗标题为 `GameFont.Medium`；卡片 / 分组标题、开关与控件标签、按钮文字、输入框内容为 `GameFont.Small`；页面副标题摘要、控件次要说明、卡片底部备注、方案来源角标、搜索命中数与空状态提示为 `GameFont.Tiny` + `OnSurfaceVariant`。各页顶部固定区域只保留一句简短摘要，完整说明通过标题右侧紧凑的「?」信息徽章悬停 Tooltip 查看（`MLQ.*DetailTip`）。
  - **主题化 Tooltip 系统**：`UiKit/Core/UiTooltip.cs` 提供 `BeginFrame` / `Register` / `DrawOverlay`，在面板 `DoWindowContents` 末尾统一顶层绘制，替代原版黑灰提示框；同帧多个悬停命中按最小面积 / 最内层优先，约 0.25s 悬停延迟、UiAnim 平滑淡入、自动贴边防裁切（不出面板可视界）；MD3 为 8f 圆角 `SurfaceContainerHighest` 深色卡片 + 1px `Outline` 描边 + 层级阴影 + OnSurface 文字，Win10 为 0f 直角 `#2B2B2B` + 1px `#454545` 描边 + 轻阴影。
  - 界面状态变化均带动画（统一走 `UiAnim`，按未缩放时间推进，游戏暂停时仍流畅；通用状态 API 首次访问自动吸附目标，帧号戳周期回收过期状态）：各页推容布局统一由零业务依赖的 `UiKit/Core/UiFlowLayout.cs` 驱动（`ComputeColumns` / `ArrangeFlow` / `ArrangeWrap` / `UpdateTargets`：单 / 多列与列数阈值变化平滑插值、整数像素坐标对齐、按离散最终目标宽排版并在动画外框内裁切，普通连续拖拽宽度变化即时贴合；侧栏宽度与页面布局宽度按最终侧栏宽度稳定计算，消除最大化 / 还原、窗口缩放与重排时文字高频闪烁及亚像素抖动）；侧栏宽度 / 标签淡入淡出、导航选中指示条垂直滑动、ManyCats 页签下划线水平滑动、窗口几何动画期间按稳定布局宽度绘制并裁切、页面与页签切换淡入 + 微位移、条目选中 / 悬停 / 按下、标题栏三按钮（含 Win10 关闭红渐变）与系统菜单条目 hover / press、风格切换与 `?` 信息徽章、MD3 ↔ Win10 切换脉冲、ManyCats 行卡片 hover / press、搜索框边框 / 搜索清空按钮 / 命中数 / 空状态过渡、ManyCats 搜索与列数阈值内容切换、按钮启用 / 禁用底色与文字过渡（禁用期间同步衰减 hover，避免重新启用时重放旧高亮）、Policies 指标数字直接显示真实统计值（仅保留变更脉冲，推容重排时不再数字乱跳）/ 卡片刷新与全选清空反馈 / 条目按下态 / 底部操作栏紧凑展开过渡 / 状态文字 Reveal、Storage 开关状态文字交叉淡入 / 指令预览卡悬停 / 卡片高度过渡、通知页子分组与通用卡子行淡暗 / 测试结果提示条 Reveal、滚动条 hover / 拖动宽度与透明度平滑展开、全部可滚动页面统一平滑滚轮阻尼滚动（拖动手动滑块即时直跟并严格钳制范围）、Tooltip / 系统菜单淡入、二次确认弹窗开关淡入淡出、开关轨道与滑块、滑块点击 / 档位切换平滑滑动（直接拖拽直跟）、输入框 hover / focus / error 边框过渡、窗口打开 / 关闭 / 几何变化；「功能开关」页提供全局动画开关（`enableUiAnimations`，默认开启，实时绑定 `UiAnim.Enabled`）、3 档动画速度预设（`uiAnimationSpeedPreset`：Slow 0.65x 默认 / Standard 0.85x / Fast 1.0x，实时绑定 `UiAnim.SpeedScale`；窗口几何动画时长按 `1 / SpeedScale` 缩放，不改动 Alt+F4 确认的 2 秒放行窗）与 Alt+F4 退出游戏二次确认开关（`confirmAltF4Quit`，默认开启）。
- **内容样式**：全部使用 `UiKit/Core/UiTheme` Token 与 `UiWidgets` 自绘控件（卡片、按钮、复选框、开关、滑条、输入框、细滚动条），由 `IUiStyleRenderer` 按当前风格（MD3 / Win10）切换色板、圆角与控件形态，无硬编码界面配色；各页卡片统一 16f 内边距、右侧控件 16f 右边距、8f / 12f 列间距；左上角月亮图标与「功能导航」标题、导航项图标共用 16f 左基准线；Win10 下 1px 线条与图标坐标执行整数像素对齐。
- 注册原版 `Options → Mod Settings → MoonLight QoL` 页面（`SettingsCategory()` / `DoSettingsWindowContents()`），页面内使用 MD3 卡片与按钮提供「打开 MoonLight QoL 面板」入口，卡片标题左侧绘制 `UI/Commands/MLQ_OpenPanelIcon` 主图标（与独立面板标题栏一致，图标缺失时安全回退为无图标）；所有详细设置与功能仍集中在自由面板中。

### 0.7.16 更新摘要

- **剩余 P1 边界**：工坊工作台在 `CurStage` 归 `None` 后增加 2 秒宽限期等待稍后到达的 `OnItemSubmitted` 成功回调，宽限内成功照常完成、超时才判失败并清理待提交状态；`Workshop.BakeAndUpload` / `Upload` 反射方法均缺失时立即通知失败，不再等待烘焙静默超时。输入框点击框外退焦延迟改为校验 `pendingFocusBlurControlName` 且仅 1 帧内有效，避免控件关闭 / 切页后误清下一个输入框焦点。
- **高价值 P2 收口**：保存追踪忽略空文件名；Alt+F4 待处理退出请求与 `pendingApplication` 在同一锁内读取清空，确认 / 取消回调解锁清空 `activeDialog`；待提交新游戏捕获在 `Scribe` 忙期延后到下一帧且空基线不抹除已有数据；NBO 健康效果名缓存并让快照同步失败也进入节流窗口；WinRT 通知异常释放后保留 30 秒重试退避（`ForceReinitialize` 跳过节流）；SleepQoL 工作优先级补齐病床 / 强制卧床豁免；NBO 禁用项开关与 YAOPT 开关动画基址迁出跨页重叠区间。

### 0.7.15 更新摘要

- **Core / Policies / Storage**：新游戏方案捕获在异步长事件线程仅写加锁待提交缓冲，基线替换与快照写盘统一延后到 `Root.Update` 主线程；快照合并异常直接中止且不抹除基线，活体方案仅参与去重签名不污染写回基线；自动捕获销毁原游戏后失败优先重载目标存档或回退主菜单；`Patch_RenamePolicy` 限定原方案类型、`Patch_SkipUploadDelay` 仅作用于上传确认框；储物重置命令携带 `StorageSettings` 点击时回退补全目标，`StorageGroup` 优先匹配当前选中成员，优先级只在来源等于默认模板时取默认值；策略只读扫描仅遍历实例字段并支持清除旧版错误缓存；Alt+F4 确认长事件期间直接放行并清理遗留弹窗；`SaveSettings` 避开 Scribe 忙期保持脏标记重试，所有反射 `TargetMethod` 补 `Prepare` 判空；设置数值先判 NaN / Infinity 回退默认。
- **SleepQoL / NBO / YAOPT**：修复 24 小时全睡表窗口对齐与日级键、`WorkStartTick` 遇睡眠段中止、`PredictLoss` 以目标值起算、`ComputeRequiredNow` 按 NBO 有效上限封顶；病床 / 强制卧床豁免冷却与重睡阈值；防拖堂仅拒绝已知长时自动工作且不再无条件回收未知任务；睡眠性能热点前置早退，每日与保存时清理孤儿运行时，排除 Baby / Drafted；NBO 桥接延迟锁定不缓存空类型、面板与关键倍率按需同步最新状态、`Membership` 克隆替换并按字段缓存委托、`setOverflowMethod == null` 判失败；ReplaceStuff 护栏改强类型委托防地图泄漏并随 YaOpt 选项短路，ProjectE 护栏优先检查目标自身格并配对扫描深度，YaOpt 桥接缓存 Mod 检测、无 Mod 时锁定且写回目标缺失时失败返回。
- **加载顺序**：`About.xml` 补充软 `<loadAfter>`（官方内容与 NBO / YaOpt / ManyCats / ReplaceStuff / ProjectE / 拼音搜索），不增加硬依赖或冲突声明。

### 0.7.14 更新摘要

- **UiKit / UI P0 修复**：修复 Features 子页签与 `UiSubPageHost` 动画 ID 撞号（宿主迁至无冲突区间）、`WindowUpdate` 非 OnGUI 阶段查询焦点异常、`UiAccordionCard` 帧缓存死锁、`MultilineTextField` 超长滚动后失焦与 IME 丢失、多窗口并发绘制时 Tooltip 通道互相覆盖、`Dialog_UiConfirm` 与 `UiDialogBase` 动画 ID 撞车导致的半透明闪烁、`GetRingTexture` 原生纹理显存泄漏（缓存扩至 64 并先 Destroy）；`UiAnim` 改为按 `Time.frameCount` 幂等推进与清理，输入框退焦改帧末统一处理，滚轮消费延后至 `EndScrollView` 保证内层优先。
- **创意工坊工作台修复**：仅由 `OnItemSubmitted` 成功回调置成功，`CurStage` 归 None 未回调判失败；烘焙静默异常超时缩短至 60s 并可退出；失败 / 返回编辑 / 取消回滚已写回的 `translationMod` / `uploadBuildAssetPack` / `uploadSkipSourceTextures`；待提交状态按目标 Mod 校验并统一清理，关闭动画期不再拦截新上传，`Reset()` 先关闭窗口；`Game.Dispose` 补 `ManyCatsBridge.FlushPendingSaves(true)`。
- **页面与通知收口**：系统菜单动画 ID 迁出弹窗区间；NBO 禁用项动态行高、详情滚动钳制、健康只读区本地化与帧缓存；QoL 滑条拖动改为标记脏并在松手 / 离页 / 关面板落盘；ManyCats 删颜色后 `continue`、SkillCap 校验同步、Info 行宽统一；YaOpt 诊断反射按帧缓存并清理无用字段；系统通知修复 WinRT COM 释放与重连、队列上限 128、`RoInitialize` 每线程一次、AUMID `PropVariantClear` 与共享 RCW 释放、只读属性标志、信件合并顺序与 XML 锁外构建、测试状态代次；拼音搜索异常不再永久熔断；清理 16 个无引用本地化死键（中英对称 394/394）。

### 0.7.13 更新摘要

- **UiKit 子页切换宿主**：新增 `UiSubPageHost`（旧页淡出 + 新页微位移滑入，跟随 `UiAnim` 3 档速度），接入 Features / NBO 子页签、NBO 主从分类详情与 ManyCats 四页签。
- **全局 HUD Tooltip 通道**：`UiTooltip` 增加独立 `BeginOverlayFrame / RegisterOverlay / EndOverlayFrame` 通道，`Patch_UIRoot_UiTooltipOverlay` 在 `UIRoot_Play` / `UIRoot_Entry` 绘制末端叠加；面板 / 模态弹窗 / 浮动菜单打开时自动抑制。`Gizmo_SleepQoLCompact` 与储物 ITab 初始化按钮全面迁移到风格化 Tooltip，全仓不再残留 `TooltipHandler.TipRegion`。
- **主从导航与弹窗底盘**：`UiMasterDetailNav` 修复 Win10 全宽热区对齐与滚动内容宽度，新增连续滑动选中指示器与条目 Tooltip；`Dialog_UiConfirm` 迁移到 `UiDialogBase`；卡片 / 浮层圆角统一主题 Token，Win10 严格直角。
- **页面动画、推容与 Tooltip**：NBO 分类说明与设置项补齐 Tooltip、HealthStats 使用 `UiAccordionCard` 平滑展开、成员范围按宽窄屏 `UiFlowLayout` 排布；QoL 页接入 `UiFlowLayout` 均衡两列与 `MaxOvertime` 高度动画；YAOPT 守卫行移除固定高度，改为动态测高 + `UiFlowLayout` 推容 + Tooltip。
- **业务层收口**：ManyCats 页签复用 `UiSubTabs` + `UiSubPageHost`，常规滑条与 RGB 滑条升级为 `SliderWithInput`；系统菜单复用 `UiMenuVisuals` 共享面板 / 条目视觉并保留图标与快捷键列；Gizmo 激活 / 按下态补齐 `UiAnim` 平滑过渡。

### 0.7.12 更新摘要

- **UiKit 输入控件重做**：单行 / 多行输入框从原生 `Text.textFieldStyles[1]` / `Text.textAreaStyles[1]` 克隆透明 Small 样式，单行只做水平内缩（常规 10px / 紧凑 6px）、保留完整绘制高度，多行超长时内部平滑滚动；`SliderWithInput` 输入框固定语义宽度、与轨道垂直居中对齐并接入真实校验态；删除未使用的 `NumberField`。
- **新底盘组件**：新增 `UiDialogBase`、`UiAccordionCard`、`UiSettingsRows`、`UiWidgets.ProgressBar` / `Badge` 与双风格图标原语；`UiMenuWindow` 超高自动内部滚动并修复 hash 负数 / 动画 ID 碰撞。
- **NBO `Infinity` 全链路**：溢出上限对数滑条最右端 `2.002` 哨兵对应 `PositiveInfinity`，输入 `∞ / inf / infinity / +inf / 无限` 直接写回无限；食物 OverflowBonus / ShowHediffLvl 同步支持；`GetEffectiveMaxLevel` 允许无限上限。
- **SleepQoL 防死循环**：`ClampTarget` 过滤非有限值，Gizmo 目标选项改为分段步进（50%~200% 步进 25%、200%~500% 步进 50%、更高含 Infinity 追加 1000% 并补齐有限精确上限），Tooltip 显示 `∞`。
- **创意工坊发布工作台重写**：基于 `UiDialogBase` + `UiAccordionCard` + `ProgressBar`，720×600 紧凑布局、112×63（16:9）预览图与无千分位 ID / 点击复制、更新日志卡 / 开关驱动介绍同步卡 / 点击驱动高级选项卡、完整法务提示与链接、烘焙与提交分阶段进度、失败返回编辑；修复高级选项未回写 `mod`、无关 `Dialog_MessageBox` 被误吞与自动打开工坊页重复弹窗。

## 通用兼容策略

不针对具体 Mod 名单硬编码，按类别 / 公共接口做通用兼容：

- **方案类**：以新游戏生命周期捕获 + 持久化基线为主（天然纳入 DLC 条件、`DefDatabase<DrugPolicyDef>`、场景 / GameComponent 追加方案与 Harmony 补丁），旧存档回退为会话缓存的全新数据库模板 + 结构化组件 / Def 发现；插入通过 `MakeNew*()` + 虚方法 `Policy.CopyFrom()` 公共契约；命名去重纯数据驱动，不修改已有方案 label / 默认指针；改名兼容只挂原版公共改名弹窗且不覆盖其他模组自定义拒绝理由。
- **方案来源标注**：内置默认方案按本地化翻译键映射官方来源（`Core` / `Royalty` / `Ideology` / `Biotech` / `Anomaly` / `Odyssey`）；用药方案读取 `DrugPolicyDef.modContentPack`，模组新增方案优先读取匹配 `*PolicyDef` 的所属包，其次读取持有该方案的 `GameComponent` 所属程序集对应模组，官方包归一为 DLC 名，其他模组显示其 About 显示名；无法按内置键识别的代码生成方案，会检查对应数据库构造 / 生成方法的 Harmony 补丁 owner 并解析为模组名，仍无法确定时显示「未知来源 / Unknown source」。
- **储物 / 筛选类**：只依赖 `IStoreSettingsParent`、`IStorageGroupMember`、`Building_Storage` / `Blueprint_Storage` / `Frame`、`Zone_Stockpile`、`ITab_Storage`、`StorageSettings.CopyFrom` 等公共契约；指令注入在 `StorageSettingsClipboard.CopyPasteGizmosFor(StorageSettings)` 公共出口（按 `StorageSettings.owner` 身份解析）并追加 `ITab_Storage.FillTab` 兜底入口；不 Patch `Building_Storage.GetGizmos`、`Zone_Stockpile.GetGizmos` 或筛选 UI；显式空固定筛选保持为空，无有效数据保持原设定不变；`StorageResetUtility` 标记 `[StaticConstructorOnStartup]`，已移除运行期纹理 `hideFlags` 赋值以兼容 Waylith 存根。
- **底栏按钮 / 窗口类**：`PlaySettings.DoPlaySettingsGlobalControls` Postfix 只向 `WidgetRow` 追加图标，不清理 / 替换已有按钮；面板为独立 `Window` 子类与独立 MD3 命名空间，不触碰 `Dialog_ModSettings` 内部之外的其他模组窗口（仅在用户点击本模组 Mod 设置页的打开按钮时关闭当前 `Dialog_ModSettings` 以显示面板）。
- **ManyCats 适配类**：全部通过运行期反射与字符串类型名接入，不引用 ManyCats 程序集、不修改其文件；未安装时所有反射 API 安全跳过；对其设置的写入只在用户操作面板控件时发生，且仅写 ManyCats 自己的 ModSettings 配置。
- **系统通知类**：纯进程内原生 WinRT COM（`combase.dll` P/Invoke + 轻量 vtable，无外部 exe / WinRT SDK DLL / 命名管道）；仅 Windows 启用，非 Windows 平台静默跳过；后台单线程队列发送，不访问 Unity / RimWorld API；DLC 相关 Def 分类统一走 `DefDatabase<T>.GetNamedSilentFail` 安全查询，无硬 DLC 依赖；通知设置写入 ModSettings，不写存档。
- **Need Bar Overflow 类**：零硬依赖运行期反射桥接（`NeedOverflow/NeedOverflowBridge.cs`），仅在 `AmCh.NeedBarOverflow` 激活时加载页面；写入前克隆静态设置数组并替换字段引用，不原地污染共享默认数组 `dfltStats`；400ms 防抖后按 `ParseDisablingDefs` → `Cache.CanOverflow_Clear()` → `WriteSettings()` 顺序提交，不在拖动滑条时逐帧重刷补丁；未安装时整页隐藏、不影响其他功能。
- **YaOpt 兼容类**：零硬依赖反射桥接（`YaOpt/YaOptBridge.cs`），仅在 `sz.yaopt` 激活时显示页面；`ProjectEConstructionGuard` 仅在同时加载 `Natsuki.ProjectE` 时生效，`ReplaceStuffFrameCacheGuard` 仅在同时加载 `Memegoddess.ReplaceStuff` 时生效；两项补丁在 `[StaticConstructorOnStartup]` 引导阶段安装（避免 Mod 构造顺序早于第三方模组而误判不可用），各自带版本 / 签名探测与失败降级；绝不自动写入 YaOpt 配置，所有写入均在用户主动确认后调用其自身 `WriteSettings`，且明确提示读档 / 重启生效范围。

## 模组元数据声明

`About/About.xml` 面向游戏与原版 / 第三方模组管理器（RimWorld、RimSort、RimArcho 等）声明：

- 基本信息：`name`、`author`、`packageId`、`url`、`modVersion`、`supportedVersions`（仅 1.7）、`description`
- 前置依赖：`modDependencies` 声明 Harmony（`brrainz.harmony`，含 `displayName` 与 `steamWorkshopUrl`）
- 加载顺序：`loadAfter` 声明 `brrainz.harmony` 及官方内容与桥接模组（全部为软规则，不声明硬依赖或冲突）

无需声明 DLC、ManyCats Toolbox、Need Bar Overflow、YaOpt、ProjectE 或 ReplaceStuff 硬依赖：方案生成与储物重置只使用本体公共类型与接口，并在运行时读取当前已启用 DLC / 模组的数据；ManyCats / Need Bar Overflow / YaOpt 适配在运行时通过反射按需探测，未安装时静默跳过；系统通知仅在 Windows 启用且为纯进程内原生 WinRT COM 实现，不依赖外部 exe / SDK DLL / 命名管道。

## 目录结构

```
MoonLightQoL/
  ├─ About/
  │  ├─ About.xml                         模组元数据与描述（含 modIconPath）
  │  ├─ ModIcon.png                       128×128 模组列表 / 设置菜单图标
  │  └─ Preview.png                       640×360 模组详情 / 创意工坊预览图
  ├─ Assemblies/
  │  └─ MoonLightQoL.dll                  构建产物
  ├─ Languages/
  │  ├─ ChineseSimplified/
  │  │  └─ Keyed/
  │  │     └─ MoonLightQoL.xml
  │  └─ English/
  │     └─ Keyed/
  │        └─ MoonLightQoL.xml
  ├─ Textures/
  │  └─ UI/
  │     └─ Commands/
  │        ├─ MLQ_InitStorageSettings.png  储物初始化命令图标
  │        └─ MLQ_OpenPanelIcon.png        右下角面板入口图标
  ├─ Source/
  │  ├─ Directory.Build.props
  │  └─ MoonLightQoL/
  │     ├─ MoonLightQoL.csproj
  │     ├─ MoonLightQoLMod.cs              Mod 入口 / Settings / Harmony PatchAll
  │     ├─ MoonLightQoLSettings.cs         持久化设置（含动画速度预设、更新日志草稿、NBO / YaOpt 兼容字段与系统通知字段）
  │     ├─ MoonLightQoLGameComponent.cs    方案基线 / 储存区预设持久化与缓存生命周期组件
  │     ├─ UiKit/                          零业务依赖 UI 基础设施（可抽离为共享 Lib）
  │     │  ├─ Core/
  │     │  │  ├─ UiStyleKind.cs            enum { Material3, Win10 }
  │     │  │  ├─ UiThemeTokens.cs          纯 Token 数据结构（色板 / 圆角 / 描边 / 间距 / 浮层 / 外壳几何）
  │     │  │  ├─ IUiStyleRenderer.cs       风格渲染器接口（卡片 / 按钮 / 开关 / 滑块 / 输入框 / 页签 / 导航指示器等）
  │     │  │  ├─ UiTheme.cs                统一静态入口（CurrentStyle / Tokens / Renderer / GlobalAlpha）
  │     │  │  ├─ UiDrawPrimitives.cs       圆角矩形 / 描边 / 分割线 / 高光 / 滚动条 / 顶部高光原语
  │     │  │  ├─ UiWidgets.cs              统一控件 Facade（纯转发，无风格分支）
  │     │  │  ├─ UiText.cs                 三级字号文本绘制（PageTitle / SectionTitle / Body / Caption / ClampedCaption）
  │     │  │  ├─ UiAnim.cs                 通用动画引擎（float / color / rect 托管状态 / 缓动 / 缩放手柄枚举）
  │     │  │  ├─ UiFlowLayout.cs           通用推容流式布局（整行 / 等列 / 加权列 / 均衡列高 / 换行 / 动画外框裁切）
  │     │  │  ├─ UiTooltip.cs              主题化自绘 Tooltip 顶层提示系统（延迟 / 淡入 / 贴边裁切）
  │     │  │  ├─ UiSubTabs.cs              通用二级子页签栏（等宽页签 + 平滑指示条）
  │     │  │  ├─ UiMasterDetailNav.cs      通用 Master-Detail 分类导航列表 / 网格
  │     │  │  ├─ UiSliderWithInput.cs      可输入数值滑条（滑条 + 紧凑数字输入框，回车 / 失焦钳制回写）
  │  │  │  ├─ UiMenuWindow.cs           主题化浮动 / 下拉选单（MD3 / Win10 双风格，超高内部滚动）
  │  │  │  ├─ UiMenuVisuals.cs          UiKit 菜单共享视觉原语（面板 / 分割线 / 菜单项）
  │  │  │  ├─ UiSubPageHost.cs          子页签 / 分类详情平滑切换宿主（旧页淡出 + 新页滑入）
  │  │  │  ├─ UiDialogBase.cs           通用模态弹窗底盘（动画 / 双风格外壳 / 标题栏 / Header-Body-Footer 槽位）
  │  │  │  ├─ UiAccordionCard.cs        全宽手风琴折叠卡片（点击或开关驱动 + 平滑高度过渡）
  │  │  │  ├─ UiSettingsRows.cs         标准化设置行组合（开关 / 滑条 / 开关+滑条 / 操作行）
  │     │  │  └─ Dialog_UiConfirm.cs       通用主题化二次确认对话框（带开关淡入淡出动画）
  │     │  └─ Styles/
  │     │     ├─ Material3/
  │     │     │  ├─ Material3Theme.cs      MD3 色板与 Token
  │     │     │  └─ Material3Renderer.cs   MD3 专属控件绘制
  │     │     └─ Win10/
  │     │        ├─ Win10Theme.cs          Windows 10 Dark（UWP / Fluent 1）色板与 Token
  │     │        └─ Win10Renderer.cs       Win10 专属控件绘制（含整数像素对齐）
  │     ├─ UI/                             业务页面（只调用 UiKit.Core，无风格分支）
  │     │  ├─ PinyinSearchBridge.cs        可选「快速拼音搜索」Mod 反射桥接（零硬依赖）
  │     │  ├─ PanelCursors.cs              Windows 系统默认缩放光标映射（Waylith SystemCursor）
  │     │  ├─ PanelGlyphs.cs               程序化窗口图标纹理（含 NBO / YaOpt 矢量图标）
  │     │  ├─ MoonLightQoLPanel.cs         窗口外观 / 标题栏 / 最小化最大化 / 八向缩放 / 月亮图标
  │     │  ├─ PanelSystemMenu.cs           Windows 经典系统菜单（顶层窗口 / 方向键移动大小 / 快捷键）
  │     │  ├─ PanelContentUI.cs            面板外壳 / 导航滑动指示器 / 共享绘制 helper（含页面标题 + ? 信息徽章）
  │     │  ├─ PanelPoliciesPage.cs         默认方案页（指标卡 / 分类卡片 / 条目块 / 操作栏）
  │     │  ├─ PanelStoragePage.cs          储物设置页（开关 / 说明 / 指令预览卡）
  │     │  ├─ PanelFeaturesPage.cs         功能开关页（常规功能 / Mod 上传优化双子页签）
  │     │  ├─ PanelNotificationsPage.cs    系统通知页（常规 / 推送范围 / 合并窗口 / 类型筛选 / 测试与恢复默认）
  │     │  ├─ PanelNeedOverflowPage.cs     Need Bar Overflow 设置页（Master-Detail 分类列表）
  │     │  ├─ PanelNeedOverflowQolPage.cs  Need Bar Overflow · QoL 智能睡眠全局设置页
  │     │  ├─ PanelYaOptPage.cs            YAOPT 兼容页（兼容补丁开关 + 只读冲突诊断）
  │     │  ├─ Dialog_WorkshopWorkbench.cs   统一创意工坊发布工作台（更新日志 / 同步介绍 / 法务提示 / 实时进度与完成态）
  │     │  ├─ PanelManyCatsPage.cs         好多猫页外壳（页签滑动下划线 / 搜索 / 布局 / 按钮）
  │     │  ├─ PanelManyCatsRows.cs         好多猫设置行测量与控件绘制（行 hover 动画 / 说明最多 2 行 + 卡片 Tooltip）
  │     │  └─ PanelManyCatsCatalog.cs      好多猫设置目录（4 页签行定义 + 自动发现追加）
  │     ├─ Notifications/
  │     │  ├─ WinRtToastNative.cs          进程内原生 WinRT COM Toast 引擎（后台队列 / COM 与 HSTRING 释放）
  │     │  ├─ AumidRegistration.cs         开始菜单快捷方式 AUMID 注册（IShellLinkW + IPropertyStore）
  │     │  ├─ WindowFocusHelper.cs         前台窗口进程判定（仅失焦推送）
  │     │  ├─ ToastXmlBuilder.cs           ToastGeneric 三段式 XML / 语义清洗 / UTF-8 4200 字节闸门
  │     │  ├─ NotificationCenter.cs        捕获过滤 / 合并 / 去重 / 语义分类 / 测试通知状态
  │     │  ├─ Patch_LetterStack_ReceiveLetter.cs  LetterStack.ReceiveLetter Postfix 捕获
  │     │  └─ Patch_Messages_Message.cs    Messages.Message Postfix 捕获（仅存活消息）
  │     ├─ ManyCats/
  │     │  ├─ ManyCatsBridge.cs            ManyCats 反射桥核心（生命周期 / 主设置读写 / 保存）
  │     │  ├─ ManyCatsBridge.Maintenance.cs Maintenance 设置读写
  │     │  ├─ ManyCatsBridge.Actions.cs    颜色列表 / 一键全开 / 对话框 / 副作用刷新
  │     │  └─ ManyCatsAutoDiscovery.cs     设置字段自动发现 / IL 页签映射 / 本地化键推导
  │     ├─ Policies/
  │     │  ├─ PolicyRegenerator.cs         方案扫描 / 选择插入 / 命名去重
  │     │  ├─ PolicyBaseline.cs            新游戏生命周期捕获 / 持久基线 / 旧存档回退 / 全局快照
  │     │  └─ PolicySnapshotWorkflow.cs    自动快速新游戏捕获 / 自动返回原存档 / 快照导入
  │     ├─ Storage/
  │     │  └─ StorageResetUtility.cs       储物目标收集 / 默认设定重置 / 指令
  │     ├─ NeedOverflow/
  │     │  └─ NeedOverflowBridge.cs        AmCh.NeedBarOverflow 零硬依赖反射桥（读取 / 防抖提交 / 静态数组替换 / 睡眠上限读取）
  │     ├─ SleepQoL/
  │     │  ├─ PawnSleepQoLRecord.cs        按 pawnId 持久化的睡眠目标 / 覆盖设置记录
  │     │  ├─ SleepQoLSchedule.cs          本地时间窗 / 睡眠窗口 / 真实休息消耗与恢复预测
  │     │  ├─ SleepJobProgress.cs          正向任务进度提供器（Frame / 采矿 / 植物 / DoBill，医疗豁免）
  │     │  ├─ SleepQoLManager.cs           4 态状态机 / 阈值与优先级决策 / 临睡防拖堂 / Gizmo 交互
  │     │  └─ Gizmo_SleepQoLCompact.cs     单格 2×2 紧凑 Gizmo（75×75，四格 36×36）
  │     ├─ YaOpt/
  │     │  ├─ YaOptBridge.cs               sz.yaopt 反射桥（只读诊断 / 确认后写设置）
  │     │  ├─ ProjectEConstructionGuard.cs ProjectE 凝聚器供料兼容护栏
  │     │  └─ ReplaceStuffFrameCacheGuard.cs ReplaceStuff × FrameWorkToBuildCache 旁路护栏
  │     └─ Patches/                        15 个 Harmony 补丁文件（生命周期捕获、区域预设记录、储物入口、功能开关、更新日志、HUD Tooltip 叠加层、Alt+F4 退出确认与 QoL 智能睡眠等）
  ├─ build.bat                             构建 + 部署到游戏 Mods/MoonLightQoL
  ├─ README.md
  └─ _AIcoding/
     └─ _notes.md                          开发笔记与调研结论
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