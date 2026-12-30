# 模块卡：UiKit 底盘、双风格与主面板

涉及目录：`Source/MoonLightQoL/UiKit/`（24 个 `.cs` 文件，零业务依赖）、`UI/MoonLightQoLPanel.cs`、`UI/PanelContentUI.cs`、`UI/PanelSystemMenu.cs`、`UI/PanelCursors.cs`、`UI/PanelGlyphs.cs`、`Patches/Patch_UIRoot_UiTooltipOverlay.cs`。

## 一、UiKit 分层架构与模板同步

- **`UiKit/Core/`（20 文件）**：`UiStyleKind`、`UiThemeTokens`、`IUiStyleRenderer`、`UiTheme`、`UiDrawPrimitives`、`UiWidgets`、`UiSliderWithInput`、`UiText`、`UiAnim`、`UiFlowLayout`、`UiTooltip`、`UiSubTabs`、`UiSubPageHost`、`UiMasterDetailNav`、`UiSettingsRows`、`UiAccordionCard`、`UiDialogBase`、`Dialog_UiConfirm`、`UiMenuVisuals`、`UiMenuWindow`。
- **`UiKit/Styles/`（4 文件）**：`Material3/`（Theme + Renderer）、`Win10/`（Theme + Renderer）。
- **零业务依赖**：仅允许 `System.*`、`UnityEngine`、`Verse` 与自身 `UiKit` 命名空间。同步模板时复制 24 文件到 `_templates/uikit-lib/UiKit/` 并将 `MoonLightQoL.UiKit` 替换为 `YourMod.UiKit`（必须独立提交）。

## 二、双风格核心差异

- **Material Design 3**：Dark Primary `#9CCAFF` / OnPrimary `#003258`、52×32 Switch（带勾选）、展开导航 `13f` 柔和圆角 / 折叠 `56×32` 胶囊、Outlined `4f` 输入框、Dialog `28f` 圆角、Tonal Surface 层级无高光边。
- **Windows 10 Dark（UWP / Fluent 1）**：全直角 `0f`、`#1F1F1F` 导航 / `#0C0C0C` 主内容 / `#111111` 卡片 / `#2B2B2B` 控件、`#0078D7` Accent 配纯白文字、标题栏 `36f` + `46×36` 齐边按钮（关闭 hover `#E81123`）、左缘 `3×24px` 选中竖条、全宽热区对齐、普通按钮无边框仅 hover 2px Reveal 亮边。

## 三、关键实现与已踩大坑

1. **Waylith 透明输入框只读锁死（0.7.17 修复）**：
   - RimWorld 1.7 Waylith `GUI.cs:1138-1153` 中，多行框若 `style.name` 为 `"textfield"` 或 `"textarea"` 且 `normal/focused.background == null`，会被引擎强制设 `readOnly = true`（吞掉中英文、IME、退格、粘贴）。
   - `UiDrawPrimitives` 必须显式设置 `name = "UiKit_TransparentTextField"` / `"UiKit_TransparentTextArea"`，并从 `Text.textFieldStyles[1]` / `Text.textAreaStyles[1]`（`GameFont.Small`）克隆。
   - 单行框只做水平内缩（常规 `10px` / 紧凑 `6px`），垂直保持完整绘制区避免裁字；`GUI.SetNextControlName` 必须紧贴滚动/非滚动分支内的 `GUI.TextArea` 前调用。
2. **输入焦点退焦防护**：`UiWidgets` 点击框外退焦记录 `pendingFocusBlurControlName` 且仅在 `frameDiff <= 1` 时生效，避免控件隐藏/切页后误清下一个输入框焦点。
3. **Tooltip 双通道（窗口 + HUD Overlay）**：
   - 窗口通道按 `UiTooltip.AllocateOwnerId()` 独立持有状态，避免主面板与弹窗同帧互相清 `HoverStartTime`。
   - HUD Overlay 通道（`Patch_UIRoot_UiTooltipOverlay`，`Priority.Last`）用于面板关闭时的世界 Gizmo 与 `ITab_Storage` 按钮：`RegisterOverlay` 经 `GUIUtility.GUIToScreenPoint` 转屏幕坐标，`EndOverlayFrame` 在 `Find.WindowStack.ImmediateWindow(..., WindowLayer.Super, ...)` 内渲染，稳浮于所有 `GUI.Window` 之上；面板/模态窗打开时通过 `RegisterOverlaySuppressor` 自动抑制。
4. **`UiSliderWithInput` 无限上限防 NaN（0.7.17 修复）**：两套渲染器的 `DrawSlider` 入口对非有限 `min/max/value` 做归一化保护；`SliderWithInput` 对 `max = +∞` 使用有限 `sliderMax` 并特判两侧同为 `+∞`。
5. **非模态自由窗口与系统菜单延迟关闭（0.7.17 修复）**：
   - `MoonLightQoLPanel` 在 `WindowLayer.GameUI`、`absorbInputAroundWindow = false`，拖动与八向缩放由 `WindowUpdate` 全局轮询鼠标驱动；`WindowUpdate` 严禁调用 `GUI.GetNameOfFocusedControl()`（非 OnGUI 会抛异常），改读取 `DoWindowContents` 缓存的 `textFieldFocused`。
   - `UiAnim.Enabled == false` 时 `BeginCloseAnimation()` 先 `SaveNormalRect()` 再直接 `Close()`（不闪缩 94%）。
   - `SystemMenuWindow.Notify_ClickOutsideWindow()` **严禁同步调用 `Close()`**（位于 `WindowStack.NotifyOutsideClicks` `foreach` 遍历中必抛 `InvalidOperationException`），改为置位 `pendingClose` / `pendingDoubleClickCloseOwner` 延迟至 `WindowUpdate` / `DoWindowContents` 执行；配合 `openedFromAppIcon` `0.45s` 时间窗兜底双击月亮关窗。
6. **纹理与动画 ID（0.7.19 完成全量隔离）**：
   - `UiDrawPrimitives.GetRingTexture` 缓存上限 `64`，淘汰前必须遍历 `UnityEngine.Object.Destroy`。
   - `UiAnim` 在同帧首次 `Layout` / `Repaint` 推进并锁存，`UiAccordionCard` 按 `(frame, expanded)` 缓存，`UiSubPageHost` 仅在 `Layout` 提交切页切换。
   - `UiText.ClampToLines` 使用生效后的 `Text.Font` 与 `Text.LineHeight`（修复简体中文禁用 `Tiny` 时误截断为 `"..."`）。
   - `UiDrawPrimitives.DrawRoundedRectOutline` 判断 `fillColor.a < 0.999f || outlineColor.a < 0.999f || UiTheme.GlobalAlpha < 0.999f` 统一走外框环路径。
   - 独立动画段：`Notifications` 卡片步长 `200`、`ManyCats` 行 `2000000 + displayedTabIndex * 100000` / 搜索 `2500000+` / SkillCap `85000` / 颜色 `2800000+` (`fieldId 86000+`)、`Gizmo_SleepQoLCompact` `3000000+`、`Features` `76010 + tabIndex * 20 + i`、`UiMasterDetailNav` 指示器 `+0..3`、`UiMenuWindow` `4100000+`（滚动条 `4200000+`）、`UiDialogBase` `4400000+`（步进 `128`，滚动条 `4600000+`）、`MultilineTextField` 滚动条 `4800000+`、`SystemMenuWindow` `5000000+`。
7. **IMGUI 状态安全**：`UiText` / `UiDrawPrimitives` / `UiWidgets` / `UiTooltip` 修改 `GUI.color / Text.Font / Anchor / WordWrap` 必须 `try/finally` 还原；`Widgets.DrawRectFast` 不响应 `GlobalAlpha`，淡入淡出区域统一用 `DrawRoundedRect(..., 0f)`。
