# UiKit 多风格 UI 控件库模板（Material Design 3 / Windows 10 Dark）

零业务依赖的 RimWorld 模组自绘 UI 控件库，支持在 **Material Design 3** 与 **Windows 10 Dark（UWP / Fluent 1）** 两种结构级风格之间无缝切换。整套底盘已同步自参考实现 `0.7.19`，共 **24 个 `.cs` 文件**，包含主题 Token、双风格渲染器、控件 Facade、动画 / 流式推容、弹窗与菜单底盘、输入控件、子页宿主、Master-Detail 导航及窗口 / HUD 双通道 Tooltip。

## 零业务依赖规范

- `UiKit/` 内只允许引用 `System.*`、`UnityEngine`、`Verse`（以及自身 `YourMod.UiKit.*`）；**禁止**引用任何业务命名空间（如项目自身的 `UI` / `Patches` / 设置类 / 模组桥接类）。
- 不读取业务配置、不写存档、不注册 Harmony 补丁；风格选择与开关键由调用方通过 `UiTheme.CurrentStyle` / `UiAnim.Enabled` / `UiAnim.SpeedScale` 注入。
- 所有跨帧动画统一走 `UiAnim`（按 `Time.frameCount` 幂等推进，未缩放时间驱动）；组件构造函数或静态参数接收显式 `animId` / `animBase`，调用方负责保证各页面与不同组件之间动画 ID 不重叠。
- 控件只通过 `UiWidgets` 门面或 `IUiStyleRenderer` 绘制，不在业务页按风格写 `if (IsFluent)` 分支，也不混用原版灰色控件。

## 目录结构（24 文件）

```
UiKit/
├── Core/                          （20 文件）
│   ├── UiStyleKind.cs             // 风格枚举（Material3 / Win10）
│   ├── UiThemeTokens.cs           // 纯 Token 数据结构（色板 / 圆角 / 间距 / 描边 / 字号 / Tooltip / 菜单）
│   ├── IUiStyleRenderer.cs        // 双风格渲染器接口
│   ├── UiTheme.cs                 // 统一入口（CurrentStyle / Tokens / Renderer / 常用 Token 快捷属性）
│   ├── UiDrawPrimitives.cs        // 圆角矩形、纹理缓存、描边、分割线、主题化滚动条、整数像素对齐等绘制原语
│   ├── UiWidgets.cs               // 控件 Facade：按钮 / 复选框 / 开关 / 滑条 / 输入框 / 卡片 / ProgressBar / Badge
│   ├── UiSliderWithInput.cs       // 滑条 + 固定宽度语义输入框（校验态、回车提交、退焦刷新）
│   ├── UiText.cs                  // 3 级字号文本辅助（Medium / Small / Tiny）
│   ├── UiAnim.cs                  // 动画状态机（Float / Bool / Color / Rect / State / Reveal，帧幂等进度）
│   ├── UiFlowLayout.cs            // 响应式推容布局（ComputeColumns / ArrangeFlow / ArrangeWrap / UpdateTargets / UpdateBalanced）
│   ├── UiTooltip.cs               // 主题化 Tooltip：窗口通道 + 独立 HUD Overlay 通道
│   ├── UiSubTabs.cs               // 主题化二级子页签（含滑动指示条）
│   ├── UiSubPageHost.cs           // 子页签 / 分类内容切换宿主（旧页淡出 + 新页微位移）
│   ├── UiMasterDetailNav.cs       // Master-Detail 列表 / 网格导航（连续滑动指示器、可选 Tooltip）
│   ├── UiSettingsRows.cs          // 标准设置行组合（ToggleRow / SliderRow / ToggleSliderRow / ActionRow）
│   ├── UiAccordionCard.cs         // 手风琴折叠卡（平滑展开 / 收起 + 内容裁切）
│   ├── UiDialogBase.cs            // 通用模态弹窗底盘（开合缓动、三段槽位、Tooltip 生命周期）
│   ├── Dialog_UiConfirm.cs        // 基于 UiDialogBase 的二次确认弹窗
│   ├── UiMenuVisuals.cs           // 浮动菜单共享视觉原语（面板背景 / 分割线 / 菜单项）
│   └── UiMenuWindow.cs            // 通用浮动菜单窗口（自动滚动、hover / press 动画）
└── Styles/                        （4 文件）
    ├── Material3/
    │   ├── Material3Theme.cs      // Material Design 3 色板与 Token
    │   └── Material3Renderer.cs   // MD3 结构级控件渲染实现
    └── Win10/
        ├── Win10Theme.cs          // Windows 10 Dark 色板与 Token（严格直角）
        └── Win10Renderer.cs       // Win10 结构级控件渲染实现
```

## 新模组接入步骤

1. **复制源码**：将本目录下的 `UiKit/` 整目录复制到目标项目的 `Source/YourMod/UiKit/`。
2. **替换命名空间**：将全部 `YourMod.UiKit` 替换为你的模组命名空间（例如 `MyMod.UiKit`）；模板内不含任何旧项目名称或业务命名空间残留。
3. **加入 `.csproj`**：非 SDK 风格 / 关闭默认项的项目需登记全部 24 个 `.cs` 文件（SDK 风格项目自动包含）。
4. **切换风格**：在面板初始化或设置变更时设置 `UiTheme.CurrentStyle = UiStyleKind.Material3` 或 `UiStyleKind.Win10`。
5. **接入输入与动画设置**：按需绑定 `UiAnim.Enabled` 与 `UiAnim.SpeedScale`；窗口 / 弹窗 / 页面切换动画自动跟随。
6. **规划动画 ID**：各页面与控件使用不相交的基数区间。注意渲染器与内部组件会在基址上叠加偏移：`ToggleSwitch` 使用 `+7300`（hover）与 `+7400`（pressed），滑条使用 `+7500`（hover）/ `+7600`（pressed）/ `+7700`（滑条进度）/ `+7800`（分段滑条进度）/ `+7900`（分段 hover），按钮使用 `+50000`（enabled）/ `+60000`（pressed），`UiMasterDetailNav` 指示器占用 `animBase + 0..3`、条目从 `animBase + 4 + index * 3` 起算。底盘内置高段区间：`UiMenuWindow` 使用 `4100000..4199000`（滚动条 `4200000..4299000`），`UiDialogBase` 使用 `4400000..4499000`（步进 `128`，滚动条 `4600000+`），`MultilineTextField` 滚动条使用 `4800000 + (fieldId & 0x7FFF)`。

## 底盘接口与用法

### 主题、绘制与通用控件
- `UiTheme.CurrentStyle` 切换风格；`UiTheme.Tokens` / `UiTheme.*` 读取语义色与圆角 Token；禁止在业务层写死颜色或圆角（Win10 下卡片 / 浮层严格直角）。
- `UiWidgets` 提供 `Button` / `MiniButton` / `ToggleSwitch` / `Slider` / `SegmentSlider` / `TextField` / `MultilineTextField` / `DrawCard` / `DrawSurfaceTile` / `DrawInteractiveHover` / `ProgressBar` / `Badge` 等。`TextField` / `MultilineTextField` 使用 `fieldId` 生成控件名并基于 `Event.current.rawType == EventType.MouseDown` 处理点击框外退焦、Esc 退焦与 IME；`MultilineTextField` 常驻 `BeginScrollView`（避免临界高度切换丢失焦点与打断中文 IME），计入 `Input.compositionString` 高度，并按 `TextEditor.cursorIndex` 自动跟随光标滚动。`ProgressBar(rect, progress, animationId)` 提供平滑进度；`Badge` 用于计数 / 状态角标。
- `UiText.ClampToLines` 会先设置 `Text.Font = font;` 读取实际生效字体与 `Text.LineHeight`，避免简体中文禁用 `GameFont.Tiny` 时将单行说明误截断为 `"..."`。
- `UiDrawPrimitives.DrawRoundedRectOutline` 在 `fillColor.a < 0.999f || outlineColor.a < 0.999f || UiTheme.GlobalAlpha < 0.999f` 时统一走外框环绘制路径，防止半透明描边或弹窗淡入时出现双倍色带或边缘跳动。

### `UiSliderWithInput`
```csharp
float value = UiWidgets.SliderWithInput(
    rect, current, min, max,
    sliderId, fieldId,
    formatter: v => v.ToString("0.00"),
    parser: (text, fallback) => float.TryParse(text, out var v) ? v : fallback,
    step: 0.05f);
```
滑条变化时主动退焦并刷新输入框文本；输入框非法值显示红框校验态，回车提交；`fieldId` 同时用于焦点控件名与输入框动画 ID（渲染器使用 `1500000 + fieldId * 4`）。

### `UiDialogBase` 与 `Dialog_UiConfirm`
- 继承 `UiDialogBase` 实现模态弹窗：重写 `DesiredSize` / `MeasureBannerHeight` / `MeasureBodyHeight` / `DrawBody`，可选 `DrawBanner` / `DrawFooter` / `OnCloseRequested` / `OnDialogClosed`；用 `RequestClose(afterClosed, force)` 触发关闭缓动。
- 底盘自动处理 MD3 / Win10 外壳、标题栏关闭键、GlobalAlpha、滚动体与 Tooltip 生命周期；子控件动画使用 `DialogChildAnimBase`，避免与弹窗自身动画及按钮内部偏移冲突；`IsDialogClosing` / `IsDialogClosed` 可用于抑制关闭期重复拦截。
- `Dialog_UiConfirm` 可直接用于主题化二次确认（确认 / 取消回调 + Esc 支持；通过可选 `allowAcceptKey: false` 禁用回车直确认，适用于退出确认等防误触场景）。

### `UiAccordionCard`
```csharp
float h = accordion.MeasureHeight(headerHeight, contentHeight, expanded, expandGap);
bool clicked = accordion.Draw(rect, expanded, headerHeight, contentHeight,
    drawHeader: r => { /* 标题栏内容 */ },
    drawContent: r => { /* 展开内容，自动裁切 */ },
    headerClickable: true, expandGap: 10f);
```
点击标题栏返回 `true` 时由调用方翻转 `expanded`；高度应每帧使用 `MeasureHeight` 参与外层布局，动画内部按 `(frameCount, expanded)` 缓存，并与 `UiAnim` 同帧 `Layout`+`Repaint` 快照保持一致。

### `UiSettingsRows`
提供 `MeasureToggleRow` / `DrawToggleRow`、`MeasureSliderRow` / `DrawSliderRow`、`MeasureToggleSliderRow` / `DrawToggleSliderRow`、`MeasureActionRow` / `DrawActionRow`。先用 Measure 计算行高再参与 `UiFlowLayout`；`DrawToggleSliderRow` 在关闭态按 `wasEnabled` 控制本帧滑条绘制，避免同帧溢出覆盖下方行。

### `UiSubTabs` 与 `UiSubPageHost`
- `UiSubTabs.Draw(row, labelKeys, selectedIndex, animBase, labels)` 绘制二级页签并返回新选中项；`animBase` 会占用 `animBase`、`animBase+1`、`animBase+10+i` 与 hover `+500`。
- `UiSubPageHost` 负责内容区切页过渡：`host.Draw(bounds, selectedIndex, drawDisplayed)`，回调内用 `host.DisplayedIndex` 绘制正在淡出的旧页或淡入的新页；拓扑切换仅在 `EventType.Layout` 执行以保持同帧控件树一致；`Reset(index)` 用于外部状态重置。业务页无需手写切页过渡或硬切。

### `UiMasterDetailNav`
- `DrawList(rect, labels, selectedIndex, animBase, ref scrollPosition, scrollbarId, itemHeight, gap, padding, tooltips)`：左侧分类列表，带连续滑动选中指示器；Win10 自动取消额外 padding 保证全宽热区与指示器对齐；滚动分支使用内容宽度避免压滚动条。
- `DrawGrid(rect, labels, selectedIndex, columns, animBase, itemHeight, gap, tooltips)`：窄窗折叠为网格时使用，同样支持滑动指示器与 Tooltip。

### `UiMenuWindow` 与 `UiMenuVisuals`
- 构造 `new UiMenuWindow(items, anchorUiPosition, width)`，其中 `items` 为 `UiMenuItem`（文本 / 回调 / 图标等）；窗口内部自动处理超高滚动、hover / pressed 动画、取消键与关闭清理。
- 自定义菜单需要独立绘制时复用 `UiMenuVisuals.DrawPanelSurface` / `DrawSeparator` / `ComputeContentHeight` / `DrawMenuItem`，避免维护第二套菜单视觉。

### `UiTooltip` 双通道（窗口 + HUD Overlay）
- **窗口通道**：面板 / 弹窗各自在构造时 `ownerId = UiTooltip.AllocateOwnerId()`（`UiDialogBase` 已自动持有）；每帧 `UiTooltip.BeginFrame(ownerId)` → `UiTooltip.Register(rect, text)` → 窗口末尾 `UiTooltip.EndFrame(bounds, ownerId)`（或 `DrawOverlay(bounds, ownerId)`）。按 ownerId 隔离窗口状态，多窗同帧绘制互不覆盖。
- **HUD Overlay 通道**：用于面板关闭时的世界 Gizmo / 原版 ITab 按钮。宿主补丁在 `UIRoot.UIRootOnGUI` 前缀调用 `UiTooltip.BeginOverlayFrame()`，各 HUD 控件调用 `UiTooltip.RegisterOverlay(rect, text)`，在 `UIRoot_Play` / `UIRoot_Entry` 末尾调用 `UiTooltip.EndOverlayFrame(bounds, suppressed)`。通过 `UiTooltip.RegisterOverlaySuppressor(() => 面板或非 Immediate 模态窗口当前打开)` 在窗口打开时抑制 overlay，避免两层 Tooltip 冲突。
- Tooltip 具备约 0.25s 延迟、平滑淡入、最小面积 / 最内层优先、自动贴边裁切；MD3 / Win10 分别由渲染器提供对应卡片形态。

### 推容布局 `UiFlowLayout`
- 用 `ComputeColumns` / `ArrangeFlow` / `ArrangeWrap` 生成响应式列与各行矩形，用 `UpdateTargets`（或均衡列高 `UpdateBalanced`）平滑处理列数阈值变化并保持整数像素对齐；配合 `LocalContentRect` 在动画外框内裁切绘制。
- 与 `UiSettingsRows` / `UiAccordionCard` / 动态文案测高组合时，每帧按最终稳定宽重算行高，禁止写死行高。

### 动画与输入
- `UiAnim` 提供 `Bool` / `Float` / `Color` / `Rect` / `State` / `Reveal` / `ResetState` / `SetFloat`，在每帧 `EventType.Layout` 或 `Repaint` 首次访问时推进并按 `Time.frameCount` 锁存，确保同帧 `Layout`、`Mouse`、`Repaint` 读取完全一致的动画快照。
- `UiWidgets` 的输入框点击框外退焦采用延迟 + 控件名匹配 + 1 帧时效校验，避免切页 / 控件关闭后误清下一个输入框焦点；跨输入框点击不会互吞点击。
- 所有修改 `GUI.color` / `Text.Font` / `TextAnchor` / `WordWrap` 的绘制路径必须 `try/finally` 还原，避免异常污染后续 IMGUI 状态。

## 交付前自检

1. `UiKit/` 内无旧项目名称与业务命名空间引用（只含 `System.*` / `UnityEngine` / `Verse` / 自身 `UiKit` 命名空间）。
2. 全部 24 个文件均已加入项目编译；`dotnet build -c Release` 0 警告 0 错误。
3. 风格切换不依赖业务 `if`：MD3 与 Win10 均只通过 `UiTheme.CurrentStyle` 切换渲染器。
4. 每帧成对调用 `UiTooltip.BeginFrame` / `EndFrame`（或 HUD Overlay 的 `BeginOverlayFrame` / `EndOverlayFrame`），并验证关闭 / 切页后无残留。
5. 新增动画基址与已有页面、渲染器内部偏移（`+7300/+7400/+7500/+7600/+7700/+7800/+7900/+50000/+60000` 等）不相交。
