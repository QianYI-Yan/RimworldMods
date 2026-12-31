# MoonLight QoL — 版本里程碑归档（冷归档）

> **注意**：本文件为历史精炼年表，**日常开发无需读取**；具体改动细节请直接查 `git log`。当前架构与机制以 `_notes.md` 与 `modules/*.md` 为准。

- **v0.7.23**（2027-01-01，`[Gemini]`）：根治最大化/还原动画切换瞬间导航胶囊与指示条闪烁错位（`MoonLightQoLPanel.DoWindowContents` 始终统一使用 `BeginGroup(body)` 保持坐标原点恒定为 `(0,0)`；`PanelContentUI` 导航胶囊、`UiSubTabs` 下划线与 `UiMasterDetailNav` 指示器统一改用相对坐标做 `UiAnim.Float` 插值）；彻底统一 MD3 滑条与输入框质感（`DrawSegmentSlider` 升为 12px 轨道与 4×26px 拖拽收窄手柄、`DrawTextFieldFrame` 改为无默认硬边框的 `SurfaceContainerHighest` 圆角胶囊、`UiSliderWithInput` 重置按钮改为无边框透明圆形图标按钮）；同步 `_templates/uikit-lib`。
- **v0.7.22**（2027-01-01，`[Gemini]`）：修复 `build.bat` 同步本地 `PublishedFileId.txt`（恢复部署端为 `3861108282`）；修复从 Mod 设置打开面板踢回主菜单的问题（移除关闭 `Dialog_Options`，在主菜单/设置场景自动以 `WindowLayer.Dialog` 置顶打开）；修复 `UiSliderWithInput` 左端默认值圆点破图瑕疵并对齐 28px 重置按钮；统一 `Material3Renderer.DrawSegmentSlider` 为 6px 轨道与竖直药丸手柄；恢复 `UiSubPageHost` 与主面板轻快滑入过渡动画；补齐 NBO 溢出上限与 YAOPT 冲突诊断的响应式 1~3 列推容布局；`UiMenuWindow` 新增按钮矩形锚定（优先上方弹出不遮挡触发按钮）与 `startDragSelect` 按住滑动松手即选，`Gizmo_SleepQoLCompact` 接入该能力；同步 `_templates/uikit-lib`。
- **v0.7.21**（2027-01-01，`[Gemini]`）：包名更名为 `yintx.moonlightqol`；点击 Mod 设置页打开面板时同步关闭 `Dialog_Options` 防止遮挡；修复 `ProjectEConstructionGuard.TryGetPortablePrefix` 参数绑定报错（改用 `object[] __args` 安全清零 `out` 参数）；参考 MD3 Demo 升级 `Material3Theme` Dark 色板与 `InputCornerRadius = 10f`，升级 `Material3Renderer` 滑条为 12px 轨道与拖拽收窄手柄；`UiSliderWithInput` 与 `UiSettingsRows` 支持可选 `defaultValue` 轨道刻度圆点与一键重置按钮；`UiFlowLayout` 新增通用 `ComputeResponsiveColumns`；`UiSubPageHost` 切页取消阻塞等待实现瞬时切出内容；`UiMasterDetailNav` 与主面板左侧导航新增按住左键滑动快速切页；`NeedOverflowBridge` 复用 `DefDatabase<NeedDef>` 本地化需求名并提供缺省值读取，NBO 设置重整为 4 分类（合并范围与禁用）并接入滑条缺省重置；通知页升级响应式 1~3 列推容；同步 `_templates/uikit-lib` 与中英 Keyed XML（406/406）。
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
