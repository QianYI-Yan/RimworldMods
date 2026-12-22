# MoonLight QoL — 开发笔记

## 项目信息

- 目录：`MoonLightQoL/`
- Package ID：`yintx.deepseek.moonlightqol`
- 显示名：`MoonLight QoL`
- 作者：yintx
- 版本：0.1.0
- 目标：RimWorld 1.7（`net10.0`，`Krafs.Rimworld.Ref 1.7.5041`，`Lib.Harmony 2.4.3`；`About.xml` 仅声明需求版本 1.7）
- 模组关系声明：`About.xml` 含 `url`、`loadAfter`（`brrainz.harmony`）与 `modDependencies`（Harmony，含 `displayName` 与 `steamWorkshopUrl`），供游戏与模组管理器识别依赖 / 排序；无 DLC 硬依赖。archo 重新 scan 后识别为 `depends: pkg:brrainz.harmony`、`load-after: pkg:brrainz.harmony`，`archo why` 显示两条顺序约束均 satisfied，`archo problems --subject '#pq42'` 0 error / 0 warning / 0 info
- 构建脚本：`build.bat`（`MLQ_NO_PAUSE=1` 可无暂停执行）

> 环境备注：需求版本为 RimWorld 1.7（Waylith / .NET 10），测试运行环境同为 `1.7.5041` / archo `env:1.7`。已确认本模组使用的关键 API（`Dialog_RenamePolicy.NameIsValid`、`Dialog_Rename<T>.MaxNameLength`、`StorageSettingsClipboard.CopyPasteGizmosFor`、`PlaySettings.DoPlaySettingsGlobalControls`、`StorageSettings` / `IStoreSettingsParent` / `Building_Storage` / `Blueprint_Storage` / `Frame` / 四个方案数据库 `MakeNew*` 等）在 1.7 程序集中签名一致。
>
> 隔离烟雾测试（archo `test run --map`，临时计划 `mlq-smoke` = Core + MoonLightQoL，测试后已恢复 `plan:default` 并删除临时计划）：`status: map`，加载 28.0s，选中地图运行 15.7s，`error clusters: 0`，`loaded from: 1 of 1`（`yintx.deepseek.moonlightqol` 从部署目录加载），分析确认 `4 patches in 1 assemblies`。
>
> 使用 `rimworld-probe` 探针（Harmony + MoonLightQoL + probe，`Speed=Paused`，隐藏窗口，`probe.mjs run`，隔离沙箱）实测通过，`[Probe] RESULT ... errors=0`（最终一轮 mlq4）：
> - 方案扫描：Apparel 6 / Food 10 / Drug 4 / Reading 7 = 27；每类选第 1 条插入 → 各 +1；首插名 `Anything（default）` / `Lavish（default）` / `Social drugs（default）` / `Anything（default）`；再次插入得到 `Anything（default） (2)` 等，`suffixOk=True`。
> - 储物：Shelf 默认 `defaultStorageSettings` 存在（Priority=Preferred，默认允许 Steel）；人工改为 Low 且禁用 Steel 后，`Shelf.GetGizmos()` 中出现 groupKey `0x4D4C5101` 的 `Command_Action` "Initialize Storage Settings"；执行 action 后 Priority 恢复 Preferred、Steel 恢复允许，`storageOk=True`。
> - 面板：`layer=GameUI, forcePause=False, absorbInputAroundWindow=False, preventCameraMotion=False`，`nonModal=True`；额外加入同层 `OtherProbeWindow` 后 `GetsInput` 两者均 True，`Notify_ClickedInsideWindow` 依次点击可互换置顶顺序（`coopOk=True`，点击其他窗口时本面板让位）。
> - 窗口几何：默认 `rect=(16,32,1248,656)`；`ToggleMaximize` → `(0,0,1280,720)`；还原 → `(16,32,1248,656)`；`Minimize` → `(16,32,1248,68)`；`RestoreFromMinimize` → `(16,32,1248,656)`；全程 `errors=0`，无 `Exception filling window`。
> - 截图（临时目录已回收）视觉确认：大屏导航栏（Navigation / Default Policies 27 / Storage Settings）+ 标题与工具栏 + 5 指标卡 + 双列分类卡片 + 底部固定操作栏；Storage 页双卡片（开关状态 + 使用说明 + 指令预览）；MD3 开关/复选框/按钮/滚动条/标题栏按钮渲染正常，修复描边染色后文字为高对比 `OnSurface` 色。
>
> 尚未用真实鼠标事件自动化测试按钮点击 / 标题栏拖拽 / 缩放手柄快速拖动的实际手感（拖拽与缩放逻辑已改为每帧轮询全局鼠标位置，不依赖连续 MouseDrag 事件，从原理上消除快速移动离开窗口导致的断触）。

## 用户需求与已确认决定

| 项目 | 决定 |
|------|------|
| 方案重新生成入口 | 游戏内自由面板（右下角全局功能按钮唤出，类似 `gimmecat.manycats.toolbox.continued`） |
| 扫描显示 | 先获取游戏实际生成数量与逐条列表，再手动勾选单个 / 多个或点「插入全部」 |
| 插入位置 | 追加到当前存档对应类型列表底部（`MakeNew*()`） |
| 命名范围 | 仅本模组重新生成插入的方案；不改新游戏原方案、旧存档已有方案、手动新建方案；加载时不追溯改名 |
| 命名格式 | 本地化自动名 + `（default）`；冲突按 Windows 资源管理器机制 `名称（default） (2)`、` (3)`……（`namingTiming=regen`，`duplicateFormat=suffix-first`） |
| 储物初始化 | 底部指令栏按钮，无默认快捷键；对选中的储物建筑一次性取默认建造设定替换当前筛选与优先级 |
| 兼容性 | 按类别 / 公共接口通用兼容，不针对具体 Mod 名单硬编码 |
| 设置页 | 不注册原版 Mod Settings；使用游戏内自由面板；窗口外观仿 Windows 操作系统窗口，内容用 MD3 库 / 风格；仅限手动关闭 |

## 调研结论

### 默认方案生成机制（RimWorld 源码，行为已在 1.7.5041 实测验证）

- `Verse.Game` 字段初始化器创建四个数据库：`new OutfitDatabase()`、`new FoodRestrictionDatabase()`、`new DrugPolicyDatabase()`、`new ReadingPolicyDatabase()`；构造函数内调用 `GenerateStarting*()`。
- 新游戏：`Page_SelectScenario.BeginScenarioConfiguration()` → `Current.Game = new Game()`，构造数据库生成初始方案；新游戏初始化末尾调用 `GameComponentUtility.StartedNewGame()`。
- 读档：`SavedGameLoaderNow.LoadGameFromSaveFileNow()` 也先 `new Game()`，随后 Scribe 深加载以存档方案列表覆盖数据库列表。
- 数据库方法：`MakeNew*()` 分配 `max(id)+1` 并追加到列表底部；`CopyFrom()` 复制筛选 / 用药条目 / 来源 def，但不复制 `label`。
- 原版改名：`Dialog_RenamePolicy.ValidNameRegex = "^[\\p{L}0-9 '\\-]*$"` 不允许括号；`Dialog_Rename<T>.MaxNameLength = 28`。
- 边界：仅在 `GameComponent.StartedNewGame` / `Scenario.PostGameStart` 中额外追加方案且不走数据库生成器的模组，不会被全新数据库扫描捕获。

### 储物默认设定机制

- `Building_Storage.PostMake()`：`settings = new StorageSettings(this)`（优先级取自 `GetParentStoreSettings()`，筛选为空）；若 `def.building.defaultStorageSettings != null` 则 `settings.CopyFrom(...)`。
- `BuildingProperties.ResolveReferences()`：`defaultStorageSettings == null && fixedStorageSettings != null` 时以 `fixedStorageSettings` 的副本作为 `defaultStorageSettings`。
- `Blueprint_Storage.PostMake()` / `Frame` / `CompChangeableProjectile.Initialize` / `CompBiosculpterPod.Initialize` 等都从 `def.building.defaultStorageSettings` 初始化；`StorageSettings.CopyFrom` 同时复制 `Priority` 与 `filter.CopyAllowancesFrom` 并 `TryNotifyChanged()`。
- `StorageSettingsClipboard.CopyPasteGizmosFor(StorageSettings s)` 被 `Building_Storage`、`Blueprint_Storage`、`Frame`、`Building_Grave`、`Building_OutfitStand`、`Building_Bookcase`、`Building_GrowthVat`、`CompBiosculpterPod`、`Building_TurretGun`（`CompChangeableProjectile`）调用。
- `Zone_Stockpile` 也调用 `CopyPasteGizmosFor`，按需求排除储存区。

### 底栏入口

- `gimmecat.manycats.toolbox.continued` 通过 Postfix `PlaySettings.DoPlaySettingsGlobalControls(WidgetRow row, bool worldView)`，在 `!worldView` 时 `row.ButtonIcon(TexButton.OpenInspectSettings, tooltip, ...)` 打开自己的设置窗口。本模组使用同一挂点与图标。

## 实现要点与踩坑

- **扫描**：每次面板打开 / 点击刷新时构造全新数据库对象并快照模板；每类独立 try/catch。`DrugPolicyDatabase` 自动遍历全部 `DrugPolicyDef`（含其他 Mod 注入 / 动态 def）。
- **插入**：`MakeNew*()` → `CopyFrom(template)` → 用当前 DB 全部 label（`OrdinalIgnoreCase`）+ 本批已插入集合分配唯一名；失败时从目标列表移除刚新增对象回滚。
- **命名**：`DefaultSuffix = "（default）"`（全角括号）。若模板 `label` 已以该后缀结尾则不重复；冲突追加 `" (2)"` 等。空名回退 `"UnnamedPolicy".Translate()`。
- **改名兼容**：两个低风险 Harmony Postfix：
  - `Dialog_RenamePolicy.NameIsValid(string)`：原结果不接受时，若匹配扩展正则 `^[\p{L}0-9 '()\-（）]*$` 则返回 `AcceptanceReport.WasAccepted`。
  - `Dialog_Rename<Policy>.MaxNameLength` getter：上限至少 64。用 `[HarmonyPatch]` + 静态 `TargetMethod()` + `AccessTools.PropertyGetter`。
- **储物重置**：
  - Patch `StorageSettingsClipboard.CopyPasteGizmosFor` Postfix，`ref IEnumerable<Gizmo> __result` 物化为 `List<Gizmo>` 再追加 `Command_Action`（groupKey = `0x4D4C5101`，`alsoClickIfOtherInGroupClicked = false`）——对同样 Postfix 该方法的 Mod（本机 Better Filter）顺序无关，且不碰 `Building_Storage.GetGizmos`。
  - 目标收集：选中 `Thing`（排除 `Zone`）实现 `IStoreSettingsParent` 的建筑本体 + `ThingWithComps.AllComps` 中实现 `IStoreSettingsParent` 的 Comp；要求 `StorageTabVisible`、`BuildDef.building != null`；按有效 `StorageSettings` 引用去重。
  - `BuildDef`：`Blueprint_Storage.BuildDef` / `Frame.BuildDef` / `thing.def`。
  - 执行：点击时重新读取当前选中目标（保证多选不同类型建筑时由一个分组指令一次重置全部目标）；优先 `buildDef.building.defaultStorageSettings` → `CopyFrom`；为空则新建 `StorageSettings`（空筛选）+ 取 `GetParentStoreSettings()?.Priority` 后 `CopyFrom`，与 `PostMake` 初始状态一致。
  - `CommandIcon` 用自生成 `Textures/UI/Commands/MLQ_InitStorageSettings.png`（64×64 圆环箭头 + 三条滑块），缺失回退 `UI/Commands/PasteSettings`。
- **面板入口**：`Patch_PlaySettings_OpenPanelButton` Postfix 与 ManyCats 同挂点，追加 `TexButton.OpenInspectSettings` 按钮；已存在面板时不重复添加。
- **面板窗口**（`MoonLightQoLPanel : Window`，partial 拆为窗口外观 / 内容两文件）：
  - 非模态协作窗口：`layer = WindowLayer.GameUI`、`forcePause = false`、`absorbInputAroundWindow = false`、`preventCameraMotion = false`、`doWindowBackground = false`、`drawShadow = false`、`doCloseX = doCloseButton = false`、`closeOnClickedOutside = closeOnCancel = closeOnAccept = false`、`onlyOneOfTypeAllowed = true`、`draggable = resizeable = false`；仅标题栏关闭按钮调用 `Close()`。`GameUI` 与主标签页同层，点击其他窗口时由 `WindowStack.Notify_ClickedInsideWindow` 将被点击窗口置前，本面板自然让位；`Dialog`/`Super` 层窗口始终在本面板之上且可交互；`GetsInput` 检查因不 absorb 而对所有层开放。
  - **重要踩坑（已修复）**：`Window.WindowOnGUI()` 会执行 `windowRect = GUI.Window(ID, windowRect, ...)`，在 `DoWindowContents` 回调内直接改 `windowRect` 会在回调返回后被 `GUI.Window` 返回值覆盖。因此标题栏按钮触发的几何变更（最小化 / 最大化 / 还原）仍通过 `QueueWindowRect()` 记录到 `pendingWindowRect`，在重写的 `WindowOnGUI()` 开头应用后再调用 `base.WindowOnGUI()`。
  - **拖动 / 缩放快速移动断触修复**：不再在 `DoWindowContents` 里依赖 `MouseDrag` 事件逐帧算 delta（光标快速移出窗口后事件不再送到窗口导致卡住 / 断触），也不使用原生 `GUI.DragWindow()`；改为在 `MouseDown` 时记录起始内容尺寸与 `Verse.UI.MousePositionOnUIInverted`，重写 `WindowUpdate()` 每帧轮询 `Input.GetMouseButton(0)` + `UI.MousePositionOnUIInverted` 更新 `windowRect`（标题栏拖动限制在屏幕内；缩放 clamp 到最小 820×560 内容区与屏幕右 / 下边界），鼠标松开即自动结束（即使松开点在窗口外）。`WindowUpdate` 由 `UIRoot.Update` 每帧驱动，不受 OnGUI 事件分发范围影响。
  - 标题栏：`TitleBarHeight = 44`、`CaptionButtonWidth = 46`、`CaptionButtonHeight = 34`；`SurfaceContainerHigh`，仅顶部圆角（用同色 `Widgets.DrawRectFast` 覆盖底部圆角）；左侧程序化新月（主色圆 + 标题栏底色圆切割）+ 标题 `MLQ.PanelTitle`；右侧三个大触控标题栏按钮（图标 14×14）；关闭悬停 `MD3Theme.Error` 底 + `MD3Theme.OnError` 图标。右下角缩放抓手 28×28 热区 + 18×18 图标。
  - **卡片 1px 描边踩坑**：`MD3Widgets.DrawRoundedRectOutline(card, outline, 10f, 1f, new Color(0,0,0,0))` 并不是「只画描边」——它先 `DrawRoundedRect` 整块填充 outline 色，再用透明色内缩覆盖；透明色 alpha=0 混合是 no-op，无法擦除底层，导致整张卡片（含文字）被半透明 outline 色整体染色。修复：改为**不透明描边环**——先 `MD3Widgets.DrawCard(card, borderColor, CardCornerRadius)`（borderColor = `Color.Lerp(Surface, Outline, 0.55f)` 且强制 alpha=1），再用 `MD3Widgets.DrawRoundedRect(card.ContractedBy(1f), MD3Theme.Surface, CardCornerRadius - 1f)` 覆盖内部；标题栏也相应内缩 1px 并使用 `CardCornerRadius - 1f` 圆角。
  - 窗口图标 / 按钮图标全部由 `PanelGlyphs` 在静态构造函数中用 32×32 RGBA 距离场生成白色 alpha 纹理（最小化 / 最大化 / 还原 / 关闭 / 勾选 / 缩放手柄 / Policy 列表 / Storage 箱体），绘制时用 `GUI.color` 着色，无需额外贴图资源。
  - 默认尺寸按屏幕自适应：`DefaultContentWidth = 1340`、`DefaultContentHeight = 840`，实际默认窗口取 `min(默认, 屏幕 - 横向 32 / 纵向 64)` 居中（避免顶部消息遮挡标题栏）；最小内容区 `820×560`；普通窗口位置 / 大小在本次游戏会话内用静态 `lastNormalRect` 记忆，`PreClose()` 保存并 `SaveSettings()`。
- **面板内容（平板 / 大屏结构）**：
  - 左侧 MD3 导航栏：内容宽度 ≥ 960 时展开（216px，标题 `MLQ.NavSections` + `PanelGlyphs.Policy` / `Storage` 图标 + 文件名 + 激活 pill + 方案数量徽标）；低于阈值折叠为 76px 紧凑图标栏（图标 + 短标签 `NavPoliciesShort` / `NavStorageShort`）。页面状态 `currentPage`（Policies / Storage），两页各自维护滚动位置。
  - 「默认方案」页：顶部标题 + 右侧 3 个工具栏按钮（刷新 / 全选 / 全不选，108×36）；说明文字；5 张指标卡（总计高亮 + 四类数量，52px 高）；中间滚动区为分类卡片网格——内容宽 ≥ 760 时双列（[Apparel, Food] / [Drug, Reading] 对齐行高），否则单列；卡片含主色圆点 + 类别标题 + 数量 + 分组全选 / 清空（56×24）+ 28px 行（整行点击切换 + 18px MD3 复选框）；底部固定操作栏 68px：左已选数量 + 状态 / 错误提示（错误色 `MD3Theme.Error`），右「插入所选」/「插入全部」按钮（38px 高，禁用样式 + 原因提示）。
  - 「储物设置」页：标题 + 说明；内容宽 ≥ 820 时双卡片（左 54% 指令开关卡：Storage 图标 + 标题 + 58px 开关行 `MD3ToggleSwitch` id 5201 + 动态状态说明；右使用说明卡：`StorageInfoBody` + 指令预览框显示 `StorageResetUtility.CommandIcon`、命令名与描述），窄屏自动上下堆叠。
  - 滚动使用 `MD3BeginScrollView` / `MD3EndScrollView`（策略 5101、储物 5102），内容宽 = 视口宽 - 14；两页的 `finally` 中结束滚动并重置文字状态。
  - 所有颜色来自 `MD3Theme` Token；文字 helper 保存恢复 `GUI.color` / `Text.Font` / `Text.Anchor` / `Text.WordWrap`；面板正文 / 标题 / 按钮 / 消息全部走 Keyed 本地化（`MLQ.*`），中英 key 已用脚本核对无缺失。
- **主题**：复制 `_templates/md3-ui-lib/MD3Theme.cs`、`MD3Widgets.cs`，命名空间改为 `MoonLightQoL.Theme` / `MoonLightQoL.UI`；在 MD3Theme 补 `Error` / `OnError`（默认 `#C42B1C` / 白）及对应 `CustomErrorHex` / `CustomOnErrorHex`。

## 已知边界 / 待人工验证

- 已完成：`dotnet build` 0 警告 0 错误、`build.bat` 部署、About / 中英 Keyed XML 校验、本地化 key 覆盖校验、archo 扫描识别为 `#pq42`、archo `test run --map` 隔离烟雾测试（0 error clusters，mod 已加载，4 个 Harmony 补丁被分析识别）、`rimworld-probe` 多轮实测（方案扫描/插入命名、储物重置与 Gizmo、非模态/让位、面板打开与最大化/还原/最小化/恢复、平板大屏布局双页渲染，errors=0，并查看截图确认视觉）。
- net10.0 正式构建（Krafs 1.7.5041 + Lib.Harmony 2.4.3）在 RimWorld 1.7.5041 实测通过：4 个补丁 owner 均为 `yintx.deepseek.moonlightqol`（Harmony 与游戏内 0Harmony 3.0.0.0 运行期兼容），`scan total=27`、`suffixOk=True`、`storageOk=True`、`nonModal=True`、`coop=True`、`panelScan=27`、`errors=0`。
- 尚未用真实鼠标输入自动化验证按钮点击 / 标题栏拖拽 / 缩放手柄快速拖动的手感（拖拽与缩放已改为 `WindowUpdate` 全局轮询，不依赖窗口内 MouseDrag 事件）。
- 仅 `GameComponent.StartedNewGame` 追加、不经过数据库生成流程的方案不会扫描到。
- 只显示复用 `CopyPasteGizmosFor` 的储物对象；若某 Mod 完全重写 `GetGizmos` 且不调用该公共出口，则不会出现本模组按钮（符合通用接口兼容策略）。
- csproj 按需求构建 `net10.0` 并引用 `Krafs.Rimworld.Ref 1.7.5041`；About 只声明 1.7（不标注需求外版本）。
- 未提交 / 推送 git（按工作区规则等待用户指示；默认只推 `main`，不动 `source-only`）。

## 关键文件

- 入口与设置：`Source/MoonLightQoL/MoonLightQoLMod.cs`、`MoonLightQoLSettings.cs`
- 方案：`Source/MoonLightQoL/Policies/PolicyRegenerator.cs`
- 储物：`Source/MoonLightQoL/Storage/StorageResetUtility.cs`
- 补丁：`Source/MoonLightQoL/Patches/Patch_PlaySettings_OpenPanelButton.cs`、`Patch_RenamePolicy.cs`、`Patch_StorageSettingsClipboard_ResetGizmo.cs`
- 界面：`Source/MoonLightQoL/UI/MoonLightQoLPanel.cs`、`PanelContentUI.cs`、`PanelGlyphs.cs`、`MD3Widgets.cs`、`Theme/MD3Theme.cs`
- 资源与本地化：`Textures/UI/Commands/MLQ_InitStorageSettings.png`、`Languages/ChineseSimplified/Keyed/MoonLightQoL.xml`、`Languages/English/Keyed/MoonLightQoL.xml`、`About/About.xml`
- 构建：`build.bat`、`Source/MoonLightQoL/MoonLightQoL.csproj`
