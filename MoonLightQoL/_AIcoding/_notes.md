# MoonLight QoL — 开发笔记

## 项目功能底线（必须遵守）

- **不得在未作用任何目标功能时对任何数据进行破坏性更改**：启动、加载、打开面板、扫描 / 刷新、捕获基线等只读行为不得写入方案数据库、储物筛选 / 优先级、存档或游戏数据。
- **没有获取到数据时不得自动覆盖**：任何默认值解析 / 捕获失败、来源为空、区域预设未知、共享组默认不明确或目标未明确选择作用时 → 保持原数据不变（no-op）并提示原因；禁止写入空筛选、空对象、猜测预设或 `EverStorable` 等替代值；禁止覆盖本应由游戏 / 模组正常生成的数据。
- 只有用户显式触发「插入所选 / 全部方案」「初始化储存设定」或切换设置后，才允许对明确解析到有效数据的目标写入；多目标操作按目标隔离，失败 / 跳过目标保持原样。
- 基线捕获只读取 / 复制自身所需数据（存入本模组自己的 GameComponent）；捕获失败不得写入伪造空基线、不得清空已有基线或修改原方案。

## 项目信息

- 目录：`MoonLightQoL/`
- Package ID：`yintx.deepseek.moonlightqol`
- 显示名：`MoonLight QoL`
- 作者：yintx
- 版本：0.5.6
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
- 边界：仅在 `GameComponent.StartedNewGame` / `Scenario.PostGameStart` 中额外追加方案且不走数据库生成器的模组，不会被全新数据库扫描捕获（v0.4.0 起由新游戏生命周期基线捕获；旧存档回退再以组件图 / Def 引用扫描补充，见 v0.4.0 章节）。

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
  - 目标收集：选中 `Thing`（排除 `Zone`）实现 `IStoreSettingsParent` 的建筑本体 + `ThingWithComps.AllComps` 中实现 `IStoreSettingsParent` 的 Comp；额外收集 `Building_TurretGun.gun` 上的 Comp（原版迫击炮 `CompChangeableProjectile` 在 gun 子对象而非建筑本体上，其 `GetGizmos` 走 `CopyPasteGizmosFor`）；要求 `StorageTabVisible`、`BuildDef.building != null`；按有效 `StorageSettings` 引用用 `HashSet` 去重。
  - 默认设定解析：`StorageResetTarget.SettingsDef` 记录设置所属对象 Def（`ThingComp.parent.def` / 非蓝图框架的 `thing.def`，蓝图与框架回退 `BuildDef`）；`ApplyDefault` 优先用 `SettingsDef.building.defaultStorageSettings` 再回退 `BuildDef`，避免炮塔弹药误用炮塔本体 def 而清空 `MortarShells` 筛选。
  - 性能：`GetSelectedTargets` 按 `Time.frameCount` + 选中对象引用列表缓存（同帧且选择未变直接复用，选择变化立即失效），`TryGetSelectedTargetsForSettings` 用缓存 `HashSet<StorageSettings>` O(1) 判断；`CreateResetCommand()` 不再为每个 Gizmo 复制整份选中目标列表，点击时实时读取缓存目标。缓存生命周期：`MoonLightQoLGameComponent.GameComponentUpdate()` 每帧调用 `ClearCache()`（只在一个渲染帧内复用），`Patch_Game_Dispose_ClearCache` Postfix `Game.Dispose` 再清一次，避免静态字段在切图 / 换档 / 回主菜单后继续持有旧 `Game` / `Map` / `StorageGroup` 引用。
  - `BuildDef`：`Blueprint_Storage.BuildDef` / `Frame.BuildDef` / `thing.def`。
  - 执行：点击时重新读取当前选中目标（保证多选不同类型建筑时由一个分组指令一次重置全部目标）；优先 `buildDef.building.defaultStorageSettings` → `CopyFrom`；为空则新建 `StorageSettings`（空筛选）+ 取 `GetParentStoreSettings()?.Priority` 后 `CopyFrom`，与 `PostMake` 初始状态一致。
  - `CommandIcon` 用自生成 `Textures/UI/Commands/MLQ_InitStorageSettings.png`（64×64 圆环箭头 + 三条滑块），缺失回退 `UI/Commands/PasteSettings`。
- **面板入口**：`Patch_PlaySettings_OpenPanelButton` Postfix 与 ManyCats 同挂点，追加自定义图标按钮（`ContentFinder<Texture2D>.Get("UI/Commands/MLQ_OpenPanelIcon", false)`，贴图缺失时回退 `TexButton.OpenInspectSettings`）；已存在面板时不重复添加。
- **面板窗口**（`MoonLightQoLPanel : Window`，partial 拆为窗口外观 / 内容两文件）：
  - 非模态协作窗口：`layer = WindowLayer.GameUI`、`forcePause = false`、`absorbInputAroundWindow = false`、`preventCameraMotion = false`、`doWindowBackground = false`、`drawShadow = false`、`doCloseX = doCloseButton = false`、`closeOnClickedOutside = closeOnCancel = closeOnAccept = false`、`onlyOneOfTypeAllowed = true`、`draggable = resizeable = false`；仅标题栏关闭按钮调用 `Close()`。`GameUI` 与主标签页同层，点击其他窗口时由 `WindowStack.Notify_ClickedInsideWindow` 将被点击窗口置前，本面板自然让位；`Dialog`/`Super` 层窗口始终在本面板之上且可交互；`GetsInput` 检查因不 absorb 而对所有层开放。
  - **几何变更踩坑**：`Window.WindowOnGUI()` 会在回调后用 `GUI.Window` 的返回值重写 `windowRect`，所以在 `DoWindowContents` 回调内直接改 `windowRect` 会被覆盖。现统一由 `WindowUpdate()`（每帧在 OnGUI 前执行）推进窗口几何：拖动 / 缩放直接更新 `windowRect`，最小化 / 最大化 / 还原 / 恢复通过 `StartWindowAnimation()` + `UpdateWindowAnimation()` 缓动（`Time.realtimeSinceStartup` + easeOutCubic），避免回调覆盖问题。
  - **Windows 同款八向缩放 + 自由位置**：移除右下角专用缩放抓手；`WindowUpdate()` 轮询全局鼠标，`HitTestResizeEdges` 在可见卡片矩形内严格命中四边（6px 带）与四角（12px 方块）并返回 `ResizeEdges` 标志（`!card.Contains(mouse)` 直接返回 None，指示范围与可拉伸区域完全一致）；仅排除标题栏三个按钮实际矩形（`IsOverCaptionButtons`），右上角与按钮上方 / 右侧边缘仍可缩放；`Input.GetMouseButtonDown(0)` 触发 `BeginResize`，拖动期间用 `ApplyResize` 按起始矩形与鼠标 delta 调整对应边（对边固定）；不限制窗口在屏幕内的位置，也不限制缩放后的尺寸（左下/左上缩放可产生负坐标，右下可超出屏幕），只保留最小 820×560 内容区。`PanelCursors` 改用 Waylith 系统光标（`HardwareCursor.SetSystem(SystemCursor.EwResize / NsResize / NwseResize / NeswResize)`，即 Windows 默认缩放光标，不再自绘纹理）；离开边缘 / 关闭时仅在确实激活过缩放光标时通过 `RestoreDefault()` 恢复 RimWorld 自定义光标（`Prefs.CustomCursorEnabled ? CustomCursor.Deactivate() + CustomCursor.Activate() : HardwareCursor.Reset()`，先 Deactivate 是为了清除 `UnityEngine.Cursor` 的 `_lastTexture/_lastHotspot` 缓存——`HardwareCursor.SetSystem` 绕过该缓存，直接 Activate 会命中缓存提前返回导致缩放光标卡住），打开面板不再重置光标；通过 `WindowStack.GetWindowAt(mouse) == this` 避免遮挡在上层窗口时劫持边缘。`WindowUpdate()` 交互分支前检查 `WindowStack.GetsInput(this)`：上层模态窗口吸收输入时取消进行中的拖拽 / 缩放并恢复光标；`DoWindowContents` 的标题栏拖动起点同样要求 `GetsInput(this)`。
  - **拖动 / 缩放快速移动断触修复**：不再依赖窗口内 `MouseDrag` 事件逐帧算 delta（光标快速移出窗口后事件丢失），改为在 `WindowUpdate()` 全局轮询 `Input.GetMouseButton(0)` + `UI.MousePositionOnUIInverted`，鼠标松开即结束（即使松开点在窗口外）；拖动位置不再 clamp 到屏幕内。
  - 标题栏：`TitleBarHeight = 44`、`CaptionButtonWidth = 46`、`CaptionButtonHeight = 34`；`SurfaceContainerHigh`，仅顶部圆角（用同色 `Widgets.DrawRectFast` 覆盖底部圆角）；左侧程序化新月（主色圆 + 标题栏底色圆切割）+ 标题 `MLQ.PanelTitle`；右侧三个大触控标题栏按钮（图标 14×14）；关闭悬停 `MD3Theme.Error` 底 + `MD3Theme.OnError` 图标，悬停颜色按 `UiAnim.State` 平滑过渡。
  - **卡片 1px 描边踩坑**：`MD3Widgets.DrawRoundedRectOutline(card, outline, 10f, 1f, new Color(0,0,0,0))` 并不是「只画描边」——它先 `DrawRoundedRect` 整块填充 outline 色，再用透明色内缩覆盖；透明色 alpha=0 混合是 no-op，无法擦除底层，导致整张卡片（含文字）被半透明 outline 色整体染色。修复：改为**不透明描边环**——先 `MD3Widgets.DrawCard(card, borderColor, CardCornerRadius)`（borderColor = `Color.Lerp(Surface, Outline, 0.55f)` 且强制 alpha=1），再用 `MD3Widgets.DrawRoundedRect(card.ContractedBy(1f), MD3Theme.Surface, CardCornerRadius - 1f)` 覆盖内部；标题栏也相应内缩 1px 并使用 `CardCornerRadius - 1f` 圆角。
  - 窗口图标 / 按钮图标全部由 `PanelGlyphs` 在静态构造函数中用 32×32 RGBA 距离场生成白色 alpha 纹理（最小化 / 最大化 / 还原 / 关闭 / 勾选 / Policy 列表 / Storage 箱体），绘制时用 `GUI.color` 着色，无需额外贴图资源。
  - 默认尺寸按屏幕自适应：`DefaultContentWidth = 1340`、`DefaultContentHeight = 840`，实际默认窗口取 `min(默认, 屏幕 - 横向 32 / 纵向 64)` 居中（避免顶部消息遮挡标题栏）；最小内容区 `820×560`；普通窗口位置 / 大小在本次游戏会话内用静态 `lastNormalRect` 记忆，`PreClose()` 保存并 `SaveSettingsIfDirty()`。`EnsureReachableRect` 仅在打开恢复 / `Notify_ResolutionChanged` 时保证标题栏至少 180×56px 留在屏幕内，正常拖动 / 缩放仍不限制。
  - **Waylith IMGUI 两趟 Dispatch 踩坑**：`GUI.RunPendingWindows()` 同一帧可能对已 `TryRemove` 的窗口再次执行 `DoWindowContents`；关闭动画结束在 `DoWindowContents` 调 `Close()` 后，第二趟回调会把关闭收缩目标写回 `normalRect/lastNormalRect`。修复：`PreClose()` 保持 `closing = true` 并置 `preClosed = true`，`DoWindowContents` 开头检测 `preClosed` 直接返回；`SaveNormalRect` / `DoWindowContents` 同步分支也排除 `closing`。
  - **v0.3.1 动画补齐**：打开从 94% 居中缩放淡入（`StartOpenAnimation`）；关闭按钮走 0.14s 缩退动画 `BeginCloseAnimation`，结束后才 `Close()`；最小化折叠动画期间避免 `minimized=true` 导致整张卡片变标题栏，用 `visualMinimized = minimized && !(animating && kind == Minimize)` 保持正常布局并随窗口收缩裁切；最大化 / 还原图标用 `UiAnim.State(6311/6312)` 与 `DrawCaptionButton` 双 glyph 交叉淡化；按钮 `MD3Button` / `DrawMiniButton` 以 `enabledT`（`State(animationId+50000)`）插值启用/禁用底色、文字与 hover，禁用时仍推进 hover 衰减；方案操作栏状态文字以 `policyStatusVisibilityAnim` 淡入淡出 + `UiAnim.TowardColor` 颜色过渡；`MD3Scrollbar` 的显隐（70000+id）与拖动高亮（71000+id）平滑过渡。
  - **v0.3.2 交互与重排动画**：标题栏顶部与上边缘 6px 缩放带重叠，Waylith 的 OnGUI MouseDown 可能早于 `WindowUpdate`，曾导致顶部边缘被标题栏拖动抢走。现 `TryBeginResizeAt(mouse, fromMouseDownEvent)` 统一处理命中/光标/开始缩放：`WindowUpdate` 用轮询、`DoWindowContents` 的 MouseDown 分支优先开始缩放；`CanStartWindowDrag` 在存在缩放命中时禁止标题栏拖动，双击最大化同样排除缩放带。最大化后拖动标题栏：`BeginPendingMaximizedDrag` 记录光标相对位置（`pendingMaxDragRatioX` / `pendingMaxDragOffsetY`），`WindowUpdate` 在按住且位移 ≥4px 时 `BeginRestoreDragFromMaximized` 按旧普通尺寸还原窗口、把光标映射回相对位置并继续 `draggingWindow` 跟随拖动；单击/未移动保持最大化。方案卡片内 `PolicyPreviewEntry.LayoutX/Y/Width/Height` 与 `PolicyCategoryPreview.LayoutHeightAnim` 按 `PolicyReflowSpeed=16` 平滑趋近 `LayoutPolicyChips` 的目标布局，每行数量变化时块滑动重排、卡片高度同步过渡。
  - **v0.3.3 收起后交互**：原先 `WindowUpdate` 对 `maximized || minimized` 直接 return，且 `DoWindowContents` 的拖动/缩放入口都排除 `minimized`，导致收起为标题栏后不能拖动、不能改宽度。现在仅 `maximized` 提前返回；`HitTestActiveResizeEdges` 在 minimized 时把命中边过滤为 `Left | Right`（顶部/底部不触发高度缩放，仍走标题栏拖动）；`DoWindowContents` 的缩放 fallback 与拖动块允许 minimized，`CanStartWindowDrag` 使用 activeEdges；`ApplyResize` 在 minimized 时只改 x/width、保持 68px 高度，`ApplyWindowDrag` 更新 x/y；两者都通过 `SyncNormalRectFromMinimizedWindow` 同步 `normalRect` / `lastNormalRect` / `rectBeforeMinimize` 的 x/y/width 并保留普通窗口高度，`RestoreFromMinimize` 恢复后沿用新位置与宽度。
- **面板内容（平板 / 大屏结构 + v0.2 动画）**：
  - 动画基础：`UiAnim`（`Dt = min(Time.unscaledDeltaTime, 0.05)`，指数趋近 `Toward01`，`State(id, on)` 静态 hover/active 过渡缓存，`EaseOutCubic` / `SmoothStep`）；所有 UI 动画更新只在 `EventType.Repaint` 帧推进一次（避免 IMGUI 每帧多次事件加速动画），游戏暂停时仍以未缩放时间运行。
  - 左侧 MD3 导航栏：外层 16px 圆角 + 1px 协调描边，内部项 9~12px 圆角（不再使用与容器不匹配的大胶囊）；内容宽度 ≥ 960 时展开（216px：`MLQ.NavSections` + 图标 + 文件名 + 数量徽标），低于阈值折叠为 76px 紧凑图标栏；`sidebarExpand` 平滑插值，导航宽度、项高、图标位移、标签 / 标题淡入淡出均连续过渡；激活背景 / 文字 / 图标颜色和 hover 状态平滑过渡；切换页面时旧页淡出 + 新页横向滑入（`pageTransition` 0.22s）。
  - 「默认方案」页：顶部标题 + 3 个工具栏按钮（刷新 / 全选 / 全不选；`全不选` 与卡片内 `清空` 的 `DrawButton` / `DrawMiniButton` 返回值已正确接回 `SetAllSelected(false)` / `SetCategorySelected(false)`）；5 张指标卡；分类卡片网格宽 ≥ 760 双列、否则单列，跨阈值时 `policyColumnsBlend` 将每张卡片在两个布局的矩形间平滑插值（卡片高度取内容实测最大值）；卡片内方案条目为**子列表项目块**：`LayoutPolicyChips` 按 `Text.CalcSize(label)`（Small）+ `Text.CalcSize(source)`（Tiny）+ 内边距 + `EntrySourceGap=24px` 计算块宽（150px 起）并自动换行（36px 高、8px 间距、8px 圆角、`SurfaceContainerHigh` 块背景）；块内左侧为复选框 + 名称，右侧以低可视度 `OnSurfaceVariant`（alpha 0.68、Tiny）显示来源，过窄时用 `string.Truncate(width)` 省略；选中 / 悬停动画保存在 `PolicyPreviewEntry.SelectionAnim / HoverAnim`，复选框填充 / 描边 / 勾选缩放随选中值平滑过渡。
  - **方案来源解析**（`PolicyPreviewEntry.SourceLabel`）：`DrugPolicy` 优先读取 `sourceDef.modContentPack`（官方包按 packageId 归一为 Core / Royalty / Ideology / Biotech / Anomaly / Odyssey，其他模组用 About `Name`）；其余内置默认按本地化翻译键映射：Apparel（OutfitAnything/Worker/Soldier/Nudist→Core，Slave→Ideology，Spacefarer→Odyssey）、Food（Lavish/Fine/Simple/Paste/Raw/Nothing→Core，Vegetarian/Carnivore/Cannibal/InsectMeat→Ideology）、Reading（All/Textbook/Schematic/Novel/None→Core，Tome→Anomaly，Map→Odyssey）；其余无法识别的代码生成方案通过 `Harmony.GetPatchInfo` 检查对应数据库构造 / 生成方法上的补丁 owner，映射到已加载 Mod（packageId / Name / 官方包名），仍未知回退 `MLQ.SourceUnknown`。
  - 「储物设置」页：宽 ≥ 820 双卡片、否则上下堆叠，跨阈值时 `storageColumnsBlend` 对两张卡片矩形平滑插值；开关文本颜色按 `storageEnabledAnim` 过渡；`MD3ToggleSwitch` 改用未缩放时间 + 轨道 / 滑块同步颜色过渡；`MD3Button` / `DrawMiniButton` / 标题栏按钮悬停均用 `UiAnim.State` 平滑高亮。
  - 滚动使用 `MD3BeginScrollView` / `MD3EndScrollView`（策略 5101、储物 5102），内容宽 = 视口宽 - 14；主内容经 `GUI.BeginGroup(mainRect)` 裁切以承载切页滑动，页面两页的 `finally` 中结束滚动并重置文字状态。`MD3Scrollbar` 仅在 `MouseDrag` 时更新位置，并在 `Repaint` / 事件入口检测 `!Input.GetMouseButton(0)` 清理拖动状态，避免松手在面板外后状态残留导致下次点击跳转。
  - 所有颜色来自 `MD3Theme` Token；文字 helper 保存恢复 `GUI.color` / `Text.Font` / `Text.Anchor` / `Text.WordWrap`；面板正文 / 标题 / 按钮 / 消息全部走 Keyed 本地化（`MLQ.*`），中英 key 已用脚本核对无缺失。
- **主题**：复制 `_templates/md3-ui-lib/MD3Theme.cs`、`MD3Widgets.cs`，命名空间改为 `MoonLightQoL.Theme` / `MoonLightQoL.UI`；在 MD3Theme 补 `Error` / `OnError`（默认 `#C42B1C` / 白）及对应 `CustomErrorHex` / `CustomOnErrorHex`。

## 已知边界 / 待人工验证

- 已完成：`dotnet build` 0 警告 0 错误、`build.bat` 部署、About / 中英 Keyed XML 校验、本地化 key 覆盖校验、archo 扫描识别为 `#pq42`、archo `test run --map` 隔离烟雾测试（0 error clusters，mod 已加载，4 个 Harmony 补丁被分析识别）、`rimworld-probe` 多轮实测（方案扫描/插入命名、储物重置与 Gizmo、非模态/让位、面板打开与最大化/还原/最小化/恢复、平板大屏布局双页渲染，errors=0，并查看截图确认视觉）。
- net10.0 正式构建（Krafs 1.7.5041 + Lib.Harmony 2.4.3）在 RimWorld 1.7.5041 实测通过：4 个补丁 owner 均为 `yintx.deepseek.moonlightqol`（Harmony 与游戏内 0Harmony 3.0.0.0 运行期兼容），`scan total=27`、`suffixOk=True`、`storageOk=True`、`nonModal=True`、`coop=True`、`panelScan=27`、`errors=0`。
- v0.2.0 探针（`rimworld-probe`，1.7.5041）：`selectNoneOk=True`、`categoryClearOk=True`（全选 27 → 清空分类 -6 → 全不选 0）、`resizeHitOk=True`（9 个采样点完整命中 4 边 / 4 角 / 中心）、`resizeMathOk=True`（左上缩放保持对边、放大到 3350×2550 超出屏幕、最小 836 宽钳制、左拉可产生负坐标）、`cursorOk=True`（4 张 32×32 光标纹理）、`maximizeOk/restoreOk/minimizeOk/unminimizeOk=True`（中间帧为缓动中间值，终态精确）、`errors=0`；截图确认大屏 / 紧凑 / 最小尺寸 / 储物页布局与芯片流式换行、导航圆角、全选与全不选视觉状态。
- v0.2.1 code-review 修复探针（1.7.5041）：`turretOk=True`（`Turret_Mortar` 的 `gun` 上 `CompChangeableProjectile` 被收集，迫击炮 / 储物架多选命令出现，`Shell_HighExplosive` / `Shell_Firefoam` 筛选与优先级恢复到 `Artillery_Mortar` def 默认，`multiCount=2`、同帧切换单选后 `singleCount=1` 缓存刷新）、`cursorOrientationOk=True`（NWSE 为 ``\``、NESW 为 ``/``）、`resizeHitOk=True`（右上角返回 `Right|Top=6`，标题栏关闭按钮区域返回 `None=0`）、其余 UI / 窗口动画回归全部通过，`errors=0`。
- v0.2.2 code-review 修复探针（1.7.5041）：`disposePatchOk=True`（`Game.Dispose` Postfix 挂载本模组）、`cacheLifecycleOk=True`（`MoonLightQoLGameComponent` 自动加入 `Current.Game.components`，缓存 1/1/1 → 手动调用 `GameComponentUpdate` 后 0/0/0）、`modalInputOk=True`（模态窗口置顶时 `GetsInput(panel)=False`，`WindowUpdate` 取消 `draggingWindow` / `resizing` 并清空 `resizeEdges`，移除模态窗口后恢复输入）；此前的炮塔、光标方向、缩放命中、选择逻辑与窗口动画全部回归通过，`errors=0`。
- v0.3.0 探针（1.7.5041）：`sourceOk=True`（27 项内置方案来源全部正确：Apparel 4 Core + Ideology Slave + Odyssey Spacefarer、Food 6 Core + 4 Ideology、Drug 4 Core、Reading 5 Core + Anomaly Tomes + Odyssey Maps；伪造 `DrugPolicyDef.modContentPack` 解析为 `Probe Test Mod`，`ludeon.rimworld.ideology` 归一为 `Ideology`）、`cursorSystemOk=True`（8 种边 / 角映射到 `EwResize` / `NsResize` / `NwseResize` / `NeswResize` 并实际 Apply / RestoreDefault）、`resizeHitOk=True`（可见卡片外 1px 返回 None、卡片内边缘返回对应边、右上角 6、关闭按钮区 0）、其余存储 / 缓存 / 模态 / 选择 / 窗口动画回归全部通过，`errors=0`；截图确认项目块背景、名称与右侧低可视度来源。
- 尚未用真实鼠标输入自动化验证按钮点击后的即时反馈与缩放光标观感（命中区、缩放数学、光标纹理与窗口动画已由探针逐项验证；拖拽与缩放继续采用 `WindowUpdate` 全局轮询）。
- 仅 `GameComponent.StartedNewGame` 追加且既无自定义 `*PolicyDef` 标签匹配、也未被任何 `GameComponent` 字段持有的方案仍无法识别（会与玩家自建方案无法区分）；自带 `*PolicyDef` 或由组件持有引用的模组方案（如种族专属着装）自 v0.3.5 起可发现。
- 底部指令仍只注入 `CopyPasteGizmosFor` 公共出口；完全不调用该出口的自定义储物界面自 v0.4.0 起由 `ITab_Storage.FillTab` 兜底「重置 / Reset」按钮覆盖；两者都无有效默认数据时保持原设定不变（no-op）。
- csproj 按需求构建 `net10.0` 并引用 `Krafs.Rimworld.Ref 1.7.5041`；About 只声明 1.7（不标注需求外版本）。
- v0.3.1 code-review 修复探针（1.7.5041）：`cursorRestoreOk=True`（通过 `Waylith.EngineApplication.Instance.Window.Cursor` 校验：自定义光标 baseline → 系统缩放光标 → `RestoreDefault` 后恢复为同一 baseline 对象）、`openAnimStartedOk/openAnimOk=True`（打开时 94% 居中起始并缓动到目标）、`clampOk=True`（右 / 左 / 超大矩形与 `SetInitialSizeAndPosition` 均保留可抓取标题栏）、`buttonAnimOk/statusAnimOk=True`（选择切换时 `enabledT` / 状态可见度出现中间帧并收敛）、`scrollbarAnimOk=True`、`minimizeVisualOk=True`（折叠中仍为 Minimize kind 且内容裁切）、`glyphAnimOk=True`（最大化后 6312=1 / 6311=0）、`closeAnimOk/preCloseRectOk=True`（关闭中间帧缩放、结束后窗口移除且 `lastNormalRect` 保持普通窗口矩形），此前全部回归通过，`errors=0`；截图确认最小化中内容随卡片裁切、最大化按钮显示还原图标、关闭中卡片缩退。
- v0.3.2 探针（1.7.5041）：`topEdgeOk=True`（上边缘点命中 Top=4，`TryBeginResizeAt` 进入 resizing 且不进入 dragging）、`dragGuardOk=True`（上边缘点 `CanStartWindowDrag=False`、标题栏内部 True）、`maxRestoreOk=True`（最大化拖动还原到旧尺寸 1000×700，位置按光标比例计算 (140,50) 并进入 dragging）、`pendingReleaseOk=True`（未按鼠标时 pending 清除且保持最大化）、`reflowOk=True`（1500→1200 宽度变化：Apparel 条目 LayoutY 0→27.32→44、卡片高度 136→163.34→180，中间帧严格处于起止之间），`errors=0`；截图确认重排中间帧块平滑移动。
- v0.3.3 探针（1.7.5041）：`minimizedDragAllowedOk=True`（收起状态左边缘 active=Left、顶部 active=None 但可拖动，栏中心可拖动）、`minimizedResizeOk=True`（左边缘拖动 -100px：`windowRect` 变 `(0,100,1100,68)`，`normalRect` 变 `(0,100,1100,700)` 保持 700 高度）、`minimizedDragOk=True`（拖动 +50/+30：`windowRect` 与 `normalRect` / `rectBeforeMinimize` 同步为 `(50,130,1100,700)` 但收起高度仍 68）、`minimizedRestoreOk=True`（恢复后普通窗口为 `(50,130,1100,700)`），`errors=0`。
- v0.3.4 修复：`HitTestActiveResizeEdges` 在 `maximized` 时直接返回 `None`，避免最大化后标题栏顶部 6px 边缘带 / 顶部 12px 角落区因仍命中缩放边而阻断双击还原（最大化时本就不响应缩放）。探针（1.7.5041）：`maxEdgesOk=True`（最大化顶部 raw=4 / 左上=5 / 右上=6 时 active 均=0）、`normalEdgesOk=True`（普通窗口顶部 active=4、左侧=1）、`minEdgesOk=True`（收起状态顶部 active=0、左侧=1），`errors=0`。
- 版本 0.3.4 已 git 提交并推送 `origin/main`（修复最大化标题栏顶部边缘/顶角双击无法还原窗口）；`source-only` 未改动（默认只推 `main`，需明确要求才同步 `source-only`）。
- v0.3.5 多模组环境兼容修复（本机 429 模组完整 loadout 探针 `archo test run --map --probe` 验证）：
  - 诊断：完整环境全新扫描着装仅 6 条但实际存档 DB 有 7 条（缺 Kiiro 种族着装 `Kiiro`，由 Ancot Library `ApparelPolicyDef` + `GameComponent_AncotLibrary.StartedNewGame()` 生成并保存在 `raceApparelPolicy` 字典）；252 个模组储物 Def 中 211 个 `defaultStorageSettings` 为空筛选（Adaptive Storage Framework / Warehouse Storage / Neat Storage / Fridge 等），重置后全禁用；`CollectTargets` 排除 `Zone` 导致储存区无按钮；`StorageResetUtility` 静态纹理字段触发 `StaticConstructorOnStartup` 警告，MD3 运行时纹理 `hideFlags` 在 Waylith 存根产生警告。
  - `PolicyRegenerator`：除全新 DB 生成外，扫描已加载模组 `*PolicyDef`（非 `DrugPolicyDef`）标签匹配现存同标签方案，并反射检查 `GameComponent` 实例字段（仅包含 `Policy` 的字段及字典 / 集合，深度 / 数量受限）收集组件持有的方案引用；为发现的方案创建独立 `Policy` 模板快照（`ApparelPolicy`/`FoodPolicy`/`DrugPolicy`/`ReadingPolicy` 带 id 构造并 `CopyFrom`），解析 `*PolicyDef` 所属包或组件程序集所属模组为来源，单条快照失败仅跳过并警告。
  - `StorageResetUtility`：`defaultStorageSettings` 为空筛选时按 `GetParentStoreSettings()` → `fixedStorageSettings` → `StorageSettings.EverStorableFixedSettings()` 回退，并保留默认优先级；支持任意实现 `IStoreSettingsParent` 且 `StorageTabVisible` 的 `Zone`（含 `Zone_Stockpile`），按标签前缀识别 `DumpingStockpile` / `CorpseStockpile` 预设，否则恢复 `DefaultStockpile`；读设置 / 父级设置异常按目标隔离；类加 `[StaticConstructorOnStartup]`；移除 `MD3Widgets` / `PanelGlyphs` 运行期纹理的 `hideFlags` 赋值以消除 Waylith 存根警告。
  - 探针结果（完整 loadout，`setup/diag` 0 error，仅 2 条无关启动错误 DeflectorShields 等）：`SCAN Apparel=7 (含 Kiiro) / Food=10 / Drug=5 / Reading=7`；`KIRO_ENTRY Apparel:Kiiro=[Kiiro Race]`；`INSERT_ALL total=29 errors=0`，各类型均生成「（default）」副本并保留原方案；`MODSTORE`（经真实 `Thing.GetGizmos()` 找到并执行本模组指令）`ASF_Basket fresh=0 def=0 → after=531 prio=Important`、`ASF_BigShelf → 5677`、`Vin_FR → 792`、`sbz_Fridge → 1467`、`ASF_MeatHook → 217`；`ZONE_RESET default before=0 after=5239 cmd=True`；`ZONE_DUMP_RESET after=365 expected=365 cmd=True`；原始 `Shelf` 重置 3017 保持与默认一致；Kiiro 等新插入方案不产生错误。
  - 文档同步：About.xml / README / 中英 Keyed 更新储物区支持、空默认筛选回退与模组方案发现说明，版本 0.3.5。

- v0.4.0 通用化兼容重构 + 非破坏性底线（本机完整 loadout 探针，含 `savestoragesettings`、ASF、Warehouse、Neat、Fridge、KV 等）：
  - **项目功能底线**：只读行为（启动 / 加载 / 打开面板 / 扫描 / 基线捕获）不得写入游戏或存档数据；无有效默认数据或未显式触发时保持原设定不变（no-op），禁止写入空筛选 / 猜测值 / 无条件 `EverStorable`；多目标按目标隔离；基线捕获只复制到本模组 GameComponent，失败不写入伪造空基线。
  - **方案基线**：`Patches/Patch_PolicyLifecycle.cs` 在 `Game.InitNewGame` 前缀开始捕获、`GameComponentUtility.StartedNewGame` 后缀（晚于场景 PostGameStart 与全部组件 StartedNewGame）完成基线；`MakeNew*` Postfix 记录调用栈所属模组作为来源；`Policies/PolicyBaseline.cs` 将四类基线方案 + 来源 + 区域预设通过 `MoonLightQoLGameComponent.ExposeData` Scribe 持久化；旧存档回退为按会话缓存一次的全新 DB + 单次组件图扫描（字段 / 属性 / 字典键值 / 嵌套模组对象）+ 自定义 `*PolicyDef` 标签匹配 + 结构指纹去重；即使已有基线，扫描也会补充后来懒生成且能被 Def / 组件引用识别的模组方案。
  - **方案命名 / 改名**：`MaxPolicyNameLength=64` 与 `AllocateInsertedLabel` 共享，插入名截断到 `<64`（探针 `len1=63 len2=63`）；`NameIsValid` Postfix 仅在原版 `InvalidName` 或空原因时接受可打印无控制字符名称，不覆盖其他模组自定义拒绝理由；`MaxNameLength` Postfix 使用共享常量。
  - **储物默认解析**：`TryApplyDefault` 返回 `HasData` / 跳过原因；规则为：默认允许 > 0 → 默认；否则显式 `fixedStorageSettings != null`（即使为空也保留）→ 固定筛选；否则 `GetParentStoreSettings()` 有允许项 → 父级筛选；再否则 no-op。优先级来源与筛选来源分离；共享 StorageGroup 按组只重置一次并优先取选中成员默认；非建筑 `IStoreSettingsParent` / ThingComp 不再被 `def.building` 拦截。
  - **目标发现 / 入口**：`CopyPasteGizmosFor` Postfix 读取 `StorageSettings.owner` 验证选中归属（Thing / Comp / Zone_Stockpile / StorageGroup / 炮塔 gun / ParentHolder），`HarmonyPriority(Priority.Last)`；新增 `ITab_Storage.FillTab` Postfix 兜底重置按钮与 `ResetFromOwner`；`Patch_ZoneStockpile_RecordPreset` 记录构造预设并按 zone.ID 持久化（`ImportZonePresets` 修复 `StorageSettingsPreset : byte` 的 `Enum.IsDefined` 类型问题）；未知预设 / 非 Zone_Stockpile 区域跳过不猜标签；`Game.Dispose` / 组件构造清理缓存与预设表。
  - **探针结果（setup/diag 0 error，仅 2 条无关启动错误 DeflectorShields 等）**：`BASELINE has=True`；`READONLY_POLICY before=30 after=30 labelsUnchanged=True`；`SCAN Apparel=8`（Kiiro→`Kiiro Race`、探针组件注入 `ProbeInjectedOutfit`→`Probe (test only)`）/ Food=10 / Drug=5 / Reading=7；`NODATA_NOOP applied=False before=1 after=1 steel=True`；`EMPTYFIXED applied=True before=1 after=0`；`UNKNOWNZONE_NOOP applied=False before=1 after=1 steel=True`；`SHELF_RESET 3017 prio=Preferred`；`MODSTORE ASF_Basket 0→531/Important、ASF_BigShelf 0→5677/Important（0.4.1 审查确认该值来自合成 EverStorable 父级回退，现为 no-op）、Vin_FR 0→792/Normal、sbz_Fridge 0→1467/Preferred、ASF_MeatHook 0→217/Important`；`ZONE_DEFAULT 5239==expected`、改名垃圾区 `365==expected`、改名尸体区 `355==expected`、预设导出/清空/导入往返 `ids=6 after=365 expected=365`；`OWNER_RESET ok=True after=3017 itabPatched=True`；`INSERT_ALL total=30 errors=0`、`BASELINE_STABLE_AFTER_INSERT total=30`、`LONG_LABEL len1=63 len2=63`、`RENAME accepted=True maxNameLen=64`；`BASELINE_ROUNDTRIP exportedOutfits=8 hasAfterClear=False legacyTotal=30 hasAfterImport=True importedTotal=30`；`READONLY_PANEL before=3017 after=3017 same=True`；面板打开截图无异常。
  - **ITab 兜底按钮隔离沙箱验证**（`probe.mjs`，仅 Harmony + MoonLightQoL + Probe，未动玩家 loadout）：`itab-patch postfix=[yintx.deepseek.moonlightqol]`；选中木架并打开 `ITab_Storage` 后截图确认顶部栏 `Priority: Preferred | Reset | X` 排布正常，按钮位于 (174,10,96×26) 不与优先级 / 关闭按钮重叠，`errors=[startup:0 setup:0 spawn-shelf:0 tab:0]`。
  - **已知测试边界**：探针未做真实鼠标点击 ITab 兜底按钮 / 真实存读档 Scribe 往返（已做 Export/Import 与预设往返）；完整未加载 QoL 的独立基准探针未单独运行，改以“作用前初始值采样 + 只读回归（before/after 一致）”验证本模组未污染初始数据。（验证期间玩家 Archo 计划发生过外部变更，后续 ITab 验证改用隔离沙箱，未改动玩家计划。）

- v0.4.1 代码审查修复 + 纸板箱堆（`Vin_CB`）存档核查：
  - **审查修复**：
    - High：`TryApplyDefault` 新增 `IsUsableParentSettings`，忽略 `Building_Storage.GetParentStoreSettings()` 在无固定筛选时返回的合成单例 `StorageSettings.EverStorableFixedSettings()`；`Vin_CB` 等空默认且无固定筛选的建筑重置改为 no-op，不再写入全部可储存物；`ASF_Basket` / `Vin_FR` 等仅有 `fixedStorageSettings` 的建筑恢复自身固定列表。
    - Medium：`CreateOwnerTarget` 对任意 `Zone` 生成带 `Zone` 的目标（非 `Zone_Stockpile` 走 `MLQ.StorageSkipUnknownZonePreset` 跳过），`TryGetSelectedTargetsForSettings` 与 `Patch_ITabStorage_ResetButton` 对非 `Zone_Stockpile` 区域不添加指令 / 不绘制按钮。
    - Medium：`ExportBaseline` 为持久化的基线副本分配唯一负 id（`-1` 递减，跨四类共享计数器），避免同 label 副本或现存方案在 Scribe 读档注册 `GetUniqueLoadID` 时冲突。
    - Low：`Patch_RenamePolicy.NameIsValid` Postfix 仅在拒绝原因为原版 `InvalidName` 文本时放宽，不再接受空原因拒绝（不覆盖其他模组的 `WasRejected` / 默认 false）。
    - Low：`ComputePolicySignature` / `AppendFilterSignature` 补充 `OnlySpecialFilters`、生命值百分比 / 精神崩溃概率 / 品质范围与 `disallowedSpecialFilters`（经 `ThingFilter.Allows(SpecialThingFilterDef)` 读取）签名，修复 `ReadingPolicy.effectFilter`（`onlySpecialFilters: true`）全部同指纹与特殊筛选漏判。
  - **存档核查（用户请求）**：最早包含纸板箱堆 `Vin_CB` 的存档是 `绮罗#§#绮罗新家园3.rws`（2026-12-19 19:49，早于 MoonLightQoL 首个提交 12/22 20:46；403 个 modIds，不含本模组）。其中 `<thing Class="AdaptiveStorage.ThingClass"><def>Vin_CB</def><id>Vin_CB144946</id>`（pos `(174,0,127)`，spawnedTick `68303`）的 `<settings>` 为 `priority=Important`、`allowedDefs=5569`；该列表与同存档首个服装方案「任意」的 5569 列表完全一致（包含 `TextBook`/`Beer`/`Wall`/`Vin_CB`/`ASF_Basket` 等，属于全允许 / `EverStorable` 列表，而非该建筑自身默认筛选）；后续 `新家园4-10` / `Autosave-3` 中保持同样全允许（`5755` 随模组数变化）。模组 XML：ASF 基类 `AdaptiveStorageBase` 显式定义 `<defaultStorageSettings><priority>Important</priority><filter /></defaultStorageSettings>`（空筛选），`Vin_CB` 自身未定义 default/fixed 筛选；原版 `Building_Storage.PostMake` 只复制 defaultStorageSettings → 新建时天然全禁用，并非本模组造成；0.4.0 的父级回退会把它错误写成 EverStorable（全允许），0.4.1 已改为 no-op。
  - **隔离沙箱探针（Harmony + Adaptive Storage Framework + Warehouse Storage + LWM Adaptive Deep Storage + Probe；`probe.mjs run`，base2 无 QoL / withqol 有 QoL）**：
    - 两轮均 `errors=[startup:0 setup:0 inspect-storage:0 baseline-export:0 done:0]`，且**作用前 fresh 值完全一致**：`ever-storable=1033`；`Vin_CB default=0 fixed=-1 fresh=0 priority=Important`；`ASF_Basket default=0 fixed=183 fresh=0 priority=Important`；`ASF_BigShelf default=0 fixed=-1 fresh=0 priority=Important`；`Shelf default=647 fixed=800 fresh=647 priority=Preferred`；`Vin_FR default=0 fixed=199 fresh=0 priority=Normal`。
    - withqol `ResetFromOwner`：`Vin_CB applied=False after=0 priority=Important`、`ASF_Basket applied=True after=183 priority=Important`、`ASF_BigShelf applied=False after=0`、`Shelf applied=True after=647 priority=Preferred`、`Vin_FR applied=True after=199 priority=Normal`；`SCAN total=27`（新增筛选指纹字段后无异常）。
    - `ExportBaseline` 持久化副本检查：`baselineOutfits count=6 uniqueIds=True negative=True ids=[-1..-6]`、`baselineFoods count=10 [-7..-16]`、`baselineDrugs count=4 [-17..-20]`、`baselineReadings count=7 [-21..-27]`，均 `dupLabels=False`。
  - **已知边界**：未重跑完整 430 模组 loadout 探针（本轮用隔离控制 + 回归探针覆盖行为差异）；未做真实鼠标点击 / 真实存读档 Scribe 端到端往返（负 id 通过 `ExportBaseline` 直接检查验证）。

- v0.5.0 功能开关迁移 + ManyCats Toolbox 静默适配 + 自动发现 + 堆叠补强：
  - **从 ModernExpandMenu 迁入 4 项低耦合功能（ModernExpandMenu 目录未改动）**：`Patches/Patch_DisablePseudoTranslation.cs`（开发模式缺翻译回退原文，关闭面板时刷新已开窗口 `Notify_ResolutionChanged`）、`Patch_SkipUploadDelay.cs`（交互延迟 > 0 的确认框可立即确认）、`Patch_ForceWorkshopUpload.cs`（Mod 列表 More Actions 始终显示上传项，不自动上传）、`Patch_SpaceOnlyPause.cs`（仅空格键切换暂停）。默认全关，运行时按 `MoonLightQoLSettings` 判定，不干涉关闭状态；新增 `PanelFeaturesPage` 与 4 个 bool 设置字段（`ExposeData` 持久化到本模组 ModSettings）。
  - **打开面板入口**：`MoonLightQoLMod` 注册原版 `SettingsCategory()` / `DoSettingsWindowContents`，MD3 卡片内「打开 MoonLight QoL 面板」按钮会先移除 `Dialog_ModSettings` 再打开自由面板；右下角功能按钮改调 `OpenPanel()`，已有面板不重复创建。面板 `PreClose()` 保存 QoL 设置、flush ManyCats pending save、伪翻译开关变化时通知窗口刷新。
  - **ManyCats Toolbox Continued 1.1.8 只针对 UI 的静默适配（可选依赖，未安装安全 no-op）**：`ManyCats/ManyCatsBridge.cs` 反射查找 `ManyCatsToolbox.ManyCatsToolboxMod`、`ManyCatsToolboxSettings`、`MaintenanceMod/Settings` 并缓存；读写 Main/Maintenance 设置、Additions 4 项走 public `ManyCatsToolboxSettingsApi.Set*`、Maintenance 优先 internal static 属性触发保存/副作用；修改后写其 ModSettings XML（`WriteSettings` / `Save`）与 `HighFrequencyPatchManager.SyncNow`，不写存档。`UI/PanelManyCatsPage.cs` 提供 Combat / QoL / DLC / Extra 四页签 MD3 设置行（Bool / IntSlider / FloatSlider / KeyCycle / ScopeToggle / SkillCap 文本校验 / RangeFinder 颜色列表增删改 / 对话框入口 / 一键启用全部功能），显式覆盖 1.1.8 当前全部用户可见设置，并对未来新增字段自动发现。
  - **通用自动适配**：`ManyCats/ManyCatsAutoDiscovery.cs` 反射遍历 Main/Maintenance 公共实例字段（bool/int/float/string/enum；排除内部版本号、隐藏 legacy 字段与已显式处理字段）；通过解析 `ManyCatsToolbox*` 程序集 IL 定位各 `Draw*` 方法引用的 settings 字段来判定所属页签（未映射默认 QoL）；label/tooltip 先探测 ManyCats 本地化 key（含 `MCT_Settings_*` / `MCT_*` 与 `CanTranslate` 回退），缺失时 Humanize 字段名；`PanelManyCatsPage` 末尾追加「自动识别的新增设置」分组，使用通用控件写入并按 `enableFooBar → FooBarFeature` 命名约定尝试刷新方法。探针实测 `auto-discovery-mapped=152`。
  - **ManyCats 堆叠补强（自动常驻，无开关）**：`ManyCats/Patch_ManyCats_ChunkStackBypass.cs` 仅在 ManyCats 存在时手动安装 Harmony Postfix，使 `ChunkStackLimitFeature.ExternalStackManagerActive()` 返回 false，取消 OgreStack / StackXXL 等已知堆叠管理模组白名单短路，让 ManyCats 自身按 `stackLimit == 1` 判定把天然石块 / 钢渣等设为 75；已有自定义上限（!=1）保持，只改运行期 `ThingDef.stackLimit`，不写存档。
  - **新建游戏基线捕获**：`Patch_PolicyLifecycle` 的基线捕获机制沿用 v0.4.0（`GameComponentUtility.StartedNewGame` 后缀 + 旧存档回退扫描），本版本未改存档格式。
  - **宽屏紧凑布局与说明常显（用户追加需求）**：Features 页卡片宽 ≥ 760 双列（< 760 单列），同排两张卡片等高；ManyCats 页设置行改为响应式双列卡片网格（分组标题 / 说明 / RangeFinder 颜色列表横跨整行，其余控件两两配对、同排等高、奇数行左列显示），每张设置卡片在控件下方常显 ManyCats 原本的 tooltip 说明（与 Features 页一致），不再依赖悬停 tooltip；滑条 / 开关 / 循环 / 文本 / 按钮 / 技能上限 / 自动识别字段的小尺寸/换行校验高度均在 `MeasureManyCatsRowHeight` 与绘制中保持一致。「一键启用全部功能」点击后弹出 `Dialog_MessageBox.CreateConfirmation` 二次确认，确认后才 flush pending saves 并调用 `InvokeEnableAllFeatures`；新增中英 key `MLQ.ManyCatsEnableAllConfirmTitle/Text`。
  - **ManyCatsBridge.EnsureLoaded 兼容加固**：`mainInstance` / `maintenanceInstance` 与对应 Settings 在为空时分别重试读取，避免因 `LoadModManager.CreateModClasses` 反射实例化顺序导致 `Mod.WriteSettings()` 拿不到 `Instance`。
  - **代码审查修复（code-review agent）**：
    - High：`Patch_ForceWorkshopUpload` 的 `DoModInfo` Prefix 改为 `Prefs.DevMode || forceWorkshopUpload`，修复默认关闭时把原版开发者模式上传入口覆盖为 false 的回归；`CanToUploadToWorkshop` Postfix 仅对 `!Official && Source == ContentSource.ModsFolder` 且原结果为 false 时置 true，保留官方 / 工坊来源限制，只跳过作者校验。
    - Low：`PanelManyCatsPage` 的 `__RomanceBlockAll` 行改用自有中英键 `MLQ.ManyCatsRomanceBlockAll(_Tooltip)`（ManyCats 1.1.8 缺失 `MCT_Relation_GlobalBlockRomance` 键）。
    - Low：`ManyCatsBridge.FlushPendingSaves(bool force = false)` 仅在 `WriteMainSettings()` 成功时清除 `mainDirty`，失败保留脏标记并 1 秒节流重试（避免每帧 IO）；面板关闭 / 按钮操作 / 确认一键全开使用 `force: true`，避免节流窗口内关闭面板漏写。`InvokeEnableAllFeatures` 写盘失败时同样保留 `mainDirty = true`，由后续 flush 重试。
    - 死代码清理：移除未使用的 `ManyCatsBridge.ResetRangeFinder`、`PanelManyCatsPage.AddHeaderIfKey`、`ManyCatsRow.IsFloat`；文档 stale 修正（README `Patch_SkipUploadDelay.cs`、About「四项轻量增强」、152 字段映射描述）。
  - **死文件/孤立文件审计标记（代码审查附加）**：整文件级死文件 0 个——38 个 `.cs` 与 csproj `<Compile Include>` 38/38 对齐（拆分 + MD3Text/Dialog 后由 30 增至 38），About / Languages / Textures 均有引用；Harmony 补丁类由 `PatchAll` 反射加载、`MoonLightQoLGameComponent` 由游戏自动实例化、`Patch_ManyCats_ChunkStackBypass` 显式 `Install`、`MLQ_InitStorageSettings.png` 由 `ContentFinder` 加载，均非孤立。保留候选：`MappedFieldCount` 为诊断属性（历史探针引用）；`Source/Directory.Build.props` 的 `RimWorldDir` 为模板遗留未用属性（无功能影响，暂留与其他模组一致）。v0.4.x 既有未使用成员（`MD3Widgets.DrawVerticalFade/DrawHoverState/MD3SegmentSlider/MD3NumberField`、`UiAnim.ResetState`、`StorageResetUtility.ApplyDefault`）仅标记，不属本版改动故未删除；`bin/obj` 被 .gitignore 忽略。
  - **死文件归档政策（用户追加指示）**：不直接删除死文件；已建立 `_AIcoding/_deadfiles/` 归档区（不参与编译、不被 build.bat 部署），包含 `README.md` 规则/清单与 `2026-12-23-v0.5.0-removed-unused-members.txt`（v0.5.0 清理的 3 个未使用成员片段文本存档），随 git 提交保留供以后参考。
  - **探针（隔离沙箱 Harmony + ManyCats + OgreStack + MoonLightQoL + Probe，mlq05b/c/d/e/f/g）**：最终 commit 对应 mlq05g `assertions=39 failures=0 errors=0`；确认 4 补丁 owner、`upload-dev-preserved-when-off` / `upload-dev-not-forced-when-off` / `upload-dev-forced-when-on` / `upload-official-blocked` / `upload-modsfolder-allowed`（修复开发者模式保留与官方来源拦截）、伪翻译开关生效/恢复、`Dialog_MessageBox` 延迟跳过/恢复、ManyCats 可用、`auto-discovery-mapped=152`、堆叠 bypass 生效、`stack-initial slag=75 sandstone=75 marble=75`（持久化配置二次启动验证 Mod 构造期补丁早于 ManyCats 应用；全新配置 mlq05f 为 1 且开启开关后恢复 75）、calling SetMainBool(false/true) 后自定义 12 保持且新 1 恢复 75、Maintenance/Main 设置读写与保存、RangeFinder 颜色列表读取、面板打开、ManyCats 四页签与 Features 页截图绘制 0 错误、`ConfirmEnableAllFeatures` 打开确认对话框且确认前不修改设置、`enable-all-invoked` 反射调用 `ManyCatsToolboxMod.EnableAllFeatures` 成功并改变设置。截图确认 Features 页双列、ManyCats Combat/QoL/DLC 三页双列卡片 + 说明常显 + 布局不溢出；中英 Keyed 91 键完全对齐（XML 解析通过）。
  - **最终独立复审（code-review agent 追加复核 `f67de03..6df639a`）**：确认原 High/Low 均修复、归档目录未编译/未部署、文档 stale 修正、EnableAllFeatures 目标为 ManyCats 1.1.8 `private static void`；指出唯一残余 Low（`InvokeEnableAllFeatures` 写盘失败未保留重试标记）已补修为失败置 `mainDirty = true`，随后 mlq05g 39 断言全通过并再次提交推送。
  - **大文件拆分（纯文件重组，无逻辑改动，用户请求）**：`PanelManyCatsPage.cs`（1581 → Page 372 / Rows 681 / Catalog 561）、`PanelContentUI.cs`（1342 → Core 379 / Policies 783 / Storage 210）、`ManyCatsBridge.cs`（1176 → Core 745 / Maintenance 217 / Actions 250）拆为 partial 文件；`PolicyRegenerator.cs`（1338）与 `MoonLightQoLPanel.cs`（1033）按评估保留不拆。拆分前后非空代码行逐行计数校验 0 丢失 / 0 新增，构建 0 警告 0 错误；csproj 与 README 目录结构同步，相关文件说明见「关键文件」。
  - **v0.5.1 版本收口**：上述审查修复（`6df639a` / `481732f`）与大文件拆分（`713ba81`）合并为 0.5.1 补丁版本；About.xml `modVersion`、README 与笔记版本号同步为 0.5.1（无新增玩法改动）。
  - **v0.5.2 UI 修复与更宽屏适配**：
    - **圆角接缝修复**：`MD3Widgets.DrawRoundedRect` 改为先把外接矩形四边/半径对齐整数像素网格（保留像素对齐的满宽，避免相邻控件独立取整产生 1px 间隙）并用固体色退化无圆角，圆角纹理设 `Clamp` + `Bilinear`；修复半透明 hover 叠加层九宫格切片在非整数坐标下出现 1px 亮/暗竖线的问题。
    - **更宽屏多列**：`PanelFeaturesPage` 列数改为响应式 1 / 2 / 4（< 760 单列、≥ 760 双列、≥ 1450 四列），同排卡片等高；`PanelManyCatsPage` 布局从固定双列改为按最小列宽 400 自动 1–6 列（< 760 单列，≥ 760 双列，随宽度 3/4/5/6 列），分组标题 / 说明 / 颜色列表仍横跨整行，行组内等高。
    - **主题化二次确认**：新增 `UI/Dialog_MD3Confirm.cs`（`WindowLayer.Dialog` 模态、MD3 卡片 + 主题按钮 + Esc 取消 / Enter 确认），替换 ManyCats「一键启用全部功能」的原版 `Dialog_MessageBox`；新增中英键 `MLQ.DialogConfirm` / `MLQ.DialogCancel`。
    - **探针（ui2）**：`assertions=5 failures=0 errors=0`；校验 `FeaturesColumnsForWidth` = 1/2/4、`ManyCatsColumnsForWidth` = 1/2/3/4、面板打开、`Dialog_MD3Confirm` 打开且无原版 `Dialog_MessageBox`，截图确认 MD3 确认框与 1280 下双列布局正常。
  - **v0.5.3 UI 复用整理**：抽出 `UI/MD3Text.cs`（`DrawButton` / `DrawMiniButton` / `DrawPageTitle` / `DrawLabel` / `DrawLabelVerticallyCentered` / `DrawLabelEllipsized` / `DrawWrappedText` / `CalcWrappedHeight`），面板既有 helper 改为薄封装委托；`Dialog_MD3Confirm` 改用 `MD3Text.DrawLabel`。同步工作区模板 `_templates/md3-ui-lib/`：更新 `MD3Theme.cs`、`MD3Widgets.cs` 并新增 `UiAnim.cs`、`MD3Text.cs`、`Dialog_MD3Confirm.cs` 与 `TEMPLATE_GUIDE.md`（5 个核心文件整套复制即可复用；后续新模组不再重复造轮子）。
  - **v0.5.4 审查修复 + 面板入口自定义图标**：
    - `MD3Widgets.DrawRoundedRect` 实心回退不再每次 `SolidColorMaterials.NewSolidColorTexture`（避免 0.5px 高度 / 半径 0 时每帧泄漏 `Texture2D`），改用静态 1×1 白纹理；抽出 `SnapRect` / `SnapRadius` / `DrawRoundedRectNoSnap`，`DrawRoundedRectOutline`、`MD3ToggleSwitch`、滑块内嵌矩形均先对齐像素网格再由外层整数内缩派生，修复 0.5 小数坐标下描边左右 / 上下粗细不均。
    - `MD3Text.DrawLabelEllipsized` 先设 `Text.Font` 再 `Truncate`，修复 Tiny 来源标签按 Small 字体截断偏短。
    - `PanelFeaturesPage` 四列布局标签自动换行 + 行高 / 卡片高度动态计算（`MeasureFeatureToggleRowHeight` / `MeasureFeatureCardHeight(cardWidth, labelKey, descKey)`），避免英文长标签溢出挤压开关。
    - 同步 `_templates/md3-ui-lib/`：`Dialog_MD3Confirm.cs` 清理残留 `using MoonLightQoL.Theme;` → `using YourMod.Theme;`；`MD3SettingsTemplate.cs` 同步命名空间与依赖注释（MD3Theme + MD3Widgets + UiAnim + MD3Text）；`MD3Widgets.cs` / `MD3Text.cs` 同步上述修复。
    - 右下角功能按钮改用用户提供图标（640×640 原图高质量缩放为 128×128 `Textures/UI/Commands/MLQ_OpenPanelIcon.png`，`ContentFinder` 加载，缺失回退 `TexButton.OpenInspectSettings`）。
  - **v0.5.5 性能审查修复（UI 热路径 + 写盘节流）**：
    - ManyCats 页布局缓存：`manyCatsLayoutEntries` 按 `(tab, contentWidth, rows 引用/数量, 语言)` 复用布局与行高，技能上限 / 自动字段校验有效性变化、颜色列表增删时失效；只绘制滚动视口内条目（`viewTop/viewBottom` 裁剪）；`GetManyCatsLabel` / `GetManyCatsTooltip` 进程内面板缓存（语言变化清空）；`MD3Text.DrawWrappedText(Rect, …)` 已知高度重载消除标签 / 错误提示的重复 `CalcHeight` 测量。
    - 方案页：`PolicyPreviewEntry` 增加按 1px 宽度分桶的截断文本缓存（`LabelTruncated` / `SourceLabelTruncated`），避免每个 GUI 事件逐字符 `GenText.Truncate`；`DrawPolicyGrid` 与 chip 循环按滚动视口裁剪卡片和 chip 绘制。
    - ManyCats 延迟写盘：新增 `SetMainValueDeferred` / `SetMaintenanceValueDeferred`（自动发现文本 / 数值字段使用），`FlushPendingSaves` 支持 main + maintenance 双脏标记与 0.4s 静默防抖（失败仍 1s 重试），延迟 main 副作用在 flush 时统一调用 `RunMainSideEffects`；`FlushManyCatsPendingSavesIfReady` 移到 `DrawPanelContent` 末尾，切换页签后仍可刷新。
    - `MoonLightQoLMod` 增加 `settingsDirty`（`MarkSettingsDirty` / `SaveSettings` / `SaveSettingsIfDirty`），面板 `PreClose` 仅在设置确有未保存变更时写盘；功能 / 储物开关仍在点击时立即保存。
    - `_templates/md3-ui-lib/MD3Text.cs` 同步已知高度 `DrawWrappedText` 重载。
  - **v0.5.6 旧存档删除模组方案后可恢复补全**：用户反馈旧存档（无 0.4.0+ 新游戏基线）中原版方案界面删除绮罗种族着装 `Kiiro`（由 Ancot Library `GameComponent_AncotLibrary.StartedNewGame()` 生成并存入 `raceApparelPolicy` 字典）后，面板补全列表消失。根因是旧存档回退路径 `AppendDiscoveredLiveTemplates` 只以当前存活方案列表 `GetLivePolicies()` 为入口，`CollectComponentReferencedPolicies` 虽已从组件字典收集到被删方案引用，却因不在存活列表而被过滤。修复：候选集合扩展为「存活方案（Def 标签匹配/组件引用）」+「组件引用且类型匹配的任意方案（含已从数据库删除者）」，优先用 `*PolicyDef` 匹配来源，其次组件程序集来源，并按既有结构指纹去重。探针（Harmony + HAR + Ancot Library + Kiiro Race + MoonLightQoL）：`ClearBaselineState()` 模拟旧存档后删除 `Kiiro`，`component-dict-count=1 kiiro-hits=1`，删除前后 `ScanAll()` 均列出 `Kiiro <Kiiro Race>`，`errors=0`。
  - **已知边界**：ManyCats 未安装时导航不显示 ManyCats 页；自动发现仅覆盖公共实例字段中 bool/int/float/string/enum，集合 / 颜色 / 字典等复杂类型需显式适配（当前 `rangeFinderCustomColors` / `colonistGroupShortcutChords` 已显式处理或排除）；IL 页签映射依赖 ManyCats 1.1.8 方法命名，未来版本方法大改时未映射字段退回 QoL 页但不会崩溃；ManyCats 对已被外部修改过的 def（relinquished）不再重新接管属其自身语义。

## 关键文件

- 入口与设置：`Source/MoonLightQoL/MoonLightQoLMod.cs`、`MoonLightQoLSettings.cs`
- 方案：`Source/MoonLightQoL/Policies/PolicyRegenerator.cs`、`PolicyBaseline.cs`
- 储物：`Source/MoonLightQoL/Storage/StorageResetUtility.cs`
- ManyCats：`Source/MoonLightQoL/ManyCats/ManyCatsBridge.cs`（核心/主设置）、`ManyCatsBridge.Maintenance.cs`（Maintenance 设置读写）、`ManyCatsBridge.Actions.cs`（颜色列表/一键全开/对话框/副作用刷新）、`ManyCatsAutoDiscovery.cs`、`Patch_ManyCats_ChunkStackBypass.cs`
- 补丁：`Source/MoonLightQoL/Patches/`（`Patch_PolicyLifecycle.cs`、`Patch_ZoneStockpile_RecordPreset.cs`、`Patch_ITabStorage_ResetButton.cs`、`Patch_PlaySettings_OpenPanelButton.cs`、`Patch_RenamePolicy.cs`、`Patch_StorageSettingsClipboard_ResetGizmo.cs`、`Patch_Game_Dispose_ClearCache.cs`、`Patch_DisablePseudoTranslation.cs`、`Patch_SkipUploadDelay.cs`、`Patch_ForceWorkshopUpload.cs`、`Patch_SpaceOnlyPause.cs`）
- 界面：`Source/MoonLightQoL/UI/MoonLightQoLPanel.cs`、`PanelContentUI.cs`（外壳/导航/共享 helper）、`PanelPoliciesPage.cs`、`PanelStoragePage.cs`、`PanelFeaturesPage.cs`、`PanelManyCatsPage.cs`（页外壳/布局）、`PanelManyCatsRows.cs`（行测量/绘制）、`PanelManyCatsCatalog.cs`（设置目录/自动发现追加）、`Dialog_MD3Confirm.cs`（MD3 二次确认对话框）、`MD3Text.cs`（文本/按钮/换行辅助）、`PanelGlyphs.cs`、`PanelCursors.cs`、`UiAnim.cs`、`MD3Widgets.cs`、`Theme/MD3Theme.cs`
- 资源与本地化：`Textures/UI/Commands/MLQ_InitStorageSettings.png`、`Textures/UI/Commands/MLQ_OpenPanelIcon.png`、`Languages/ChineseSimplified/Keyed/MoonLightQoL.xml`、`Languages/English/Keyed/MoonLightQoL.xml`、`About/About.xml`
- 构建：`build.bat`、`Source/MoonLightQoL/MoonLightQoL.csproj`
