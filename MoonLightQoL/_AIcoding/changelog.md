# MoonLight QoL — 版本里程碑归档（冷归档）

> **注意**：本文件为历史精炼年表，**日常开发无需读取**；具体改动细节请直接查 `git log`。当前架构与机制以 `_notes.md` 与 `modules/*.md` 为准。

- **v0.7.20**（2027-01-01，`[Gemini]`）：合入三方审查（本会话 + DeepSeek + GPT6.3Astra）P1/P2 修复——`build.bat` 保护 `PublishedFileId.txt` 并校验 `MLQ_DEPLOY_TARGET`、镜像 `Assemblies`/清理 `Defs`/排除 `.vs`；`SleepQoL` 修复 59/60 防拖堂死过滤、亚人覆盖、睡眠时段工作覆盖死代码、加班上限语义及 Gizmo `GroupsWith`/跟随全局；`NeedOverflowBridge` 修正 `dfltMembershipSetting`/`dfltDisablingDefNames` 反射名、阻断共享默认数组原地污染并禁止缺失字段静默清 dirty；`MoonLightQoLMod.MarkSettingsDirtyDelayed` 修复 QoL 滑条逐帧写盘；`ManyCatsBridge` 增加 Scribe/长事件写入保护；修复 `PanelFeaturesPage` 与 `UiMasterDetailNav` 动画 ID 撞号、`UiMenuWindow.Notify_ClickOutsideWindow`、`UiWidgets` 焦点与多行框、`UiSubPageHost` 切页空白帧、`UiSliderWithInput` 无穷大边界、`Dialog_UiConfirm` 滚动条预留、`Material3Renderer` 标题栏裁剪圆角、MD3 标题分割线、Slider/SegmentSlider 禁用态、`MoonLightQoLPanel` 月亮图标缩放排除与标题省略；加固 `PolicyBaseline` 备份保留、`StorageResetUtility` 不可读特殊过滤比较、`Workshop` 简介失败提示与目标校验、`YAOPT` 回滚/`OptMinifiedTickRate`/`uuugggg.replacestuff`、`Notifications` `Bossgroup` 与 `volatile shuttingDown`；修正文档与中英 Keyed XML，同步 `_templates/uikit-lib`。
- **v0.7.19**（2026-12-30，`[Gemini]`）：完成审查 Phase 3——消除全部 8 处动画 ID 碰撞（`Notifications`/`ManyCats`/`Gizmo`/`Features`/`UiMasterDetailNav`/`UiMenuWindow`/`UiDialogBase`/`MultilineTextField`/`PanelSystemMenu`）、`UiDrawPrimitives` 半透明描边与滚动栈安全、`UiAnim` `Layout`+`Repaint` 帧同步、`UiSubPageHost` 仅在 `Layout` 切页、`MultilineTextField` 常驻滚动与中文 IME/光标跟随、`UiText.ClampToLines` 生效字体修复、`UiMenuVisuals`/`Win10Renderer` 高对比、`Dialog_UiConfirm` `allowAcceptKey`、NBO QoL 滑条动态上限与 0.4s 防抖、拼音搜索熔断、`build.bat` `pushd "%~dp0"` + `robocopy /MIR`、中英 Keyed XML 10 处同步修正，并同步 `_templates/uikit-lib`。
- **v0.7.18**（2026-12-30，`[Gemini]`）：完成审查 Phase 2——`PolicyBaseline` 代次/游戏实例绑定与长事件门控、混合 `StorageGroup` 一致性校验与无回调安全回滚、`ITab_Storage` 动态高度、退出确认禁回车与生命周期全刷盘、`.NET 10` NBO 原地数组更新、`SleepQoL` 逆向中点积分/DoBill 进度/FinishFrame/容器活体保护/Maintain 滞回、创意工坊第二层 6s 倒计时/UTF-8 字节限额/双阶段超时与本地 `About.xml` 新鲜读取、`NotificationCenter` 防饥饿窗口与 `WinRtToastNative` STA/退出清理。
- **v0.7.17**（2026-12-30，`[Gemini]`）：Phase 1 清零 6 项 Critical（Waylith 透明文本框 `style.name` 解锁只读、`SystemMenuWindow` 延迟关闭、`TimetablePreventsLayDown` 强补保活、`NeedOverflowBridge`/`SleepQoL`/`YaOptBridge` 去反射与去全量 Tick、HUD Tooltip `ImmediateWindow` 置顶、`UiSliderWithInput` 无限值防 NaN）与 4 项最小回归防御；同期同步 `_templates/uikit-lib/`。
- **v0.7.16**（2026-12-29）：复审剩余 2 项 P1（工坊回调 2s 宽限期、输入框跨框退焦名与 1 帧校验）与 7 项 P2 收口；重写精简 `About.xml`（7,855 → 1,796 字符）与 `README.md`；`_templates/uikit-lib/` 完整同步 24 文件并修正 `TEMPLATE_GUIDE.md`。
- **v0.7.15**（2026-12-29）：Core / Policies / Storage / SleepQoL / NBO / YAOPT 加固（异步捕获主线程提交、快照合并防抹除、快捷开局失败回退、`Dialog_RenamePolicy` 泛型限定、`StorageGroup` 兜底、24h 全睡窗口与上限封顶、NBO 延迟锁定、YAOPT 强类型委托防地图泄漏）与软 `<loadAfter>`。
- **v0.7.14**（2026-12-29）：UiKit / UI / 工坊 / 通知 / ManyCats / 拼音审计修复（Features 撞号、非 OnGUI 焦点、`UiAccordionCard` 缓存死锁、`MultilineTextField` 滚动失焦、多窗 Tooltip、`Dialog_UiConfirm` 动画撞号、`GetRingTexture` 显存泄漏、WinRT 重连与 `PropVariantClear`），清理 16 个死键（394/394 对称）。
- **v0.7.13**（2026-12-29）：新增 `UiSubPageHost`、`UiTooltip` 双通道与 `UiMenuVisuals`；`Dialog_UiConfirm` 迁至 `UiDialogBase`；全项目圆角 Token 化；NBO / QoL / YAOPT / ManyCats 补齐动画、推容与 Tooltip。
- **v0.7.12**（2026-12-29）：重做原生透明输入框与 `UiSliderWithInput`；新增 `UiDialogBase`、`UiAccordionCard`、`UiSettingsRows`、`ProgressBar`/`Badge`；NBO `Infinity` 全链路与 `SleepQoL` 分段步进防死循环；重写 `Dialog_WorkshopWorkbench`。
- **v0.7.11**（2026-12-29）：抽离 `UiSubTabs`、`UiMasterDetailNav`、`UiSliderWithInput`、`UiMenuWindow`；Gizmo 主题化下拉；通知页均衡推容；修复 QoL 滞回单位显示（`0.2h → 15%`）。
- **v0.7.10**（2026-12-29）：Stage C 落地智能睡眠 QoL、单格 `75×75` 紧凑 `2×2` Gizmo 与临睡防拖堂。
- **v0.7.9**（2026-12-28）：Stage A/B/D 落地 3 档动画速度、功能开关双子页签与更新日志弹窗、NBO 反射设置页、YAOPT 兼容页与两项护栏。
- **v0.7.8**（2026-12-27）：Waylith `RequestShutdown("WindowClose")` Alt+F4 拦截、月亮图标双击关窗修复、通用 `UiFlowLayout` 推容、MD3 / Win10 规范对齐。
- **v0.7.7**（2026-12-26）：透明描边修复、Win10 深灰阶压暗、128×128 SDF 圆角纹理、窗口几何动画防闪烁、Alt+F4 确认框雏形。
- **v0.7.6**（2026-12-25）：全量审查 19 项整改（快照原子替换、储物备份回滚、通知定时器上限与总开关取消、构建脚本校验）。
- **v0.7.5**（2026-12-25）：升级通用 `UiAnim` 引擎并补齐 9 处缺失动画与平滑滚轮阻尼。
- **v0.7.4**（2026-12-24）：延迟信件去重、定时器 generation token、AUMID 原子替换、`UiTooltip` 最小面积优先。
- **v0.7.3**（2026-12-24）：全量迁入进程内原生 WinRT COM Toast 系统通知（零外部 `.exe`）。
- **v0.7.2**（2026-12-24）：`Fluent2` 重构为纯正 Windows 10 Dark、引入 `UiTooltip` 与经典系统菜单。
- **v0.7.0–0.7.1**（2026-12-23）：抽离零业务依赖 `UiKit/`，删除堆叠 75 补强，三级字号排版与 `Preview.png` 副标题重绘。
- **v0.6.0–0.6.1**（2026-12-23）：MD3 规范升级、Fluent 2 切换雏形、ManyCats 跨页签搜索与拼音适配、图标资源补齐。
- **v0.5.0–0.5.12**（2026-12-22）：大文件拆分、旧档组件图方案恢复、自动快捷新游戏快照与差异合并、来源标记与二次确认。
- **v0.1.0–0.4.x**（2026-12-22）：项目立项、默认方案扫描插入（`（default）` + ` (2)`）、储物筛选初始化、非模态 MD3 自由面板与八向缩放。
