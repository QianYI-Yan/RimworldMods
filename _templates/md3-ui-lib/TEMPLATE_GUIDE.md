# MD3 UI 控件库模板

可复用的 **Material Design 3** 风格 UI 控件库源码，供工作区各 RimWorld 模组复制使用。

## 定位

| 目录 | 用途 |
|------|------|
| `_templates/md3-ui-style/` | **规范文档**（色板 Token / 尺寸 / 绘制约定 / 控件 API 清单） |
| `_templates/md3-ui-lib/`（本目录） | **可复制代码**（Theme / Widgets / UiAnim / Text / ConfirmDialog） |

规范看 STYLE_GUIDE.md，代码从这里复制。

## 文件

- `MD3Theme.cs` — 主题 Token（色板 / 阴影 / 滚动条色 / 尺寸常量）+ 十六进制颜色解析 + **颜色注入接入点**
- `MD3Widgets.cs` — 绘制控件（圆角 / 卡片 / hover / 滚动条 / 按钮 / 开关 / 滑块 / 输入框 / 数字输入框 / 输入框样式转换）
- `UiAnim.cs` — 动画缓动 / 状态过渡缓存（`UiAnim.State`、`Toward01`、`WithAlphaMul`、`ResizeEdges`）；`MD3Widgets` 的按钮 / 开关 / 滑块 / 滚动条动画依赖它
- `MD3Text.cs` — 文本与按钮辅助（`DrawButton` / `DrawMiniButton` / `DrawPageTitle` / `DrawLabel` / `DrawLabelVerticallyCentered` / `DrawLabelEllipsized` / `DrawWrappedText`（含已知高度 `Rect` 重载）/ `CalcWrappedHeight`）
- `Dialog_MD3Confirm.cs` — MD3 风格二次确认对话框（替代原版 `Dialog_MessageBox`：模态、主题化卡片与按钮、Esc 取消 / Enter 确认）
- `MD3SettingsTemplate.cs` — **MD3 设置界面参考模板**（Mod 设置窗口骨架：左侧固定预览栏 + 主 tab / 子 tab + 卡片 + 开关 / 滑块 / 数值输入 / 颜色行 + 滚动）

## 使用步骤（新模组接入）

1. **复制源码**到目标项目（5 个核心文件直接整套复制，不要重新手写）：
   ```
   Source/YourMod/Theme/MD3Theme.cs
   Source/YourMod/UI/MD3Widgets.cs
   Source/YourMod/UI/UiAnim.cs
   Source/YourMod/UI/MD3Text.cs
   Source/YourMod/UI/Dialog_MD3Confirm.cs
   ```
   需要设置界面骨架时可再复制 `MD3SettingsTemplate.cs`。
2. **改命名空间**（模板已用占位 `YourMod`，全局替换成你的模组命名空间）：
   - `MD3Theme.cs`：`namespace YourMod.Theme`
   - `MD3Widgets.cs` / `UiAnim.cs` / `MD3Text.cs` / `Dialog_MD3Confirm.cs`：`namespace YourMod.UI`
   - （`MD3Widgets` / `MD3Text` 内用相对引用 `Theme.MD3Theme`，C# 会向上解析到 `YourMod.Theme`，无需改）
3. **csproj** 加编译项：
   ```xml
   <Compile Include="Theme\MD3Theme.cs" />
   <Compile Include="UI\MD3Widgets.cs" />
   <Compile Include="UI\UiAnim.cs" />
   <Compile Include="UI\MD3Text.cs" />
   <Compile Include="UI\Dialog_MD3Confirm.cs" />
   ```
4. **颜色注入**（可选）：Mod 启动时从设置读取后赋值，未赋值用默认水影蓝：
   ```csharp
   MD3Theme.CustomPrimaryHex = settings.colorPrimary;      // 例：只改主色
   // 全部 15 个：CustomPrimaryHex / CustomOnPrimaryHex / CustomSurfaceHex /
   //   CustomSurfaceContainerHex / CustomSurfaceContainerHighHex / CustomOnSurfaceHex /
   //   CustomOnSurfaceVariantHex / CustomOutlineHex / CustomDisabledTextHex /
   //   CustomErrorHex / CustomOnErrorHex / CustomShadowHex /
   //   CustomScrollbarTrackHex / CustomScrollbarThumbHex / CustomScrollbarThumbDraggingHex
   ```
5. **使用**：
   ```csharp
   using YourMod.Theme;
   using YourMod.UI;
   // MD3Widgets.DrawCard(rect, MD3Theme.Surface, MD3Theme.CardCornerRadius);
   // MD3Text.DrawWrappedText(x, y, width, desc, MD3Theme.OnSurfaceVariant, GameFont.Small);
   // Find.WindowStack.Add(new Dialog_MD3Confirm(title, text, "Confirm".Translate(), "Cancel".Translate(), onConfirm));
   ```

## 设计要点

- **已解耦**：MD3Theme 默认「水影蓝」深色色板，**不依赖任何模组设置类**；颜色通过 `Custom*Hex` 静态字段注入（参考 ModernExpandMenu 的 `ModernExpandMenuSettings` 颜色字段 + `FromHex`）。
- **纹理**：圆角矩形 64x64 九宫格 + 1x16 渐变遮罩 + 输入框背景纹理（深色圆角 + 反色 20% 边框），`[StaticConstructorOnStartup]` 主线程生成，消除启动警告。
- **圆角接缝防护**：`DrawRoundedRect` 先把外接矩形四边与圆角对齐整数像素网格（共享边界用同一取整结果），圆角纹理设为 `Clamp` + `Bilinear`，避免半透明 hover 叠加层九宫格切片在非整数坐标下出现 1px 亮/暗接缝线。
- **动画**：`UiAnim` 只在实际 Repaint 帧推进状态，游戏暂停时仍以未缩放时间运行；`MD3Widgets` 的按钮 / 开关 / 滑块 / 滚动条与 `MD3Text.DrawMiniButton` 共用它。
- **滚动条**：MD3 细条（`MD3BeginScrollView` / `MD3EndScrollView`），不用原版 `showScrollbars`。
- **输入框**：纯 MD3（深色圆角背景 + 主色描边环 + 无边框 `GUI.TextField` 输入），不叠加原版输入框外观。
- **可选功能**（原版输入框全局 MD3）：`ToMd3TextFieldStyle(original)` 把原版 `Text.CurTextFieldStyle` 转成 MD3 样式（深色圆角背景 + 反色 20% 边框），配合 Harmony patch `Text.CurTextFieldStyle` getter 即可全局替换（参考 ModernExpandMenu 的 `Patch_Md3StyleAllInputs.cs`）。

## 控件 API 清单

| 方法 | 说明 |
|------|------|
| `DrawCard(rect, surfaceColor, radius)` | 卡片背景（含阴影） |
| `DrawRoundedRect(rect, color, radius)` / `DrawRoundedRectOutline(...)` | 圆角矩形 / 描边环（不覆盖内部） |
| `DrawHoverState(rect, radius)` | hover 高亮层（主色半透明） |
| `DrawVerticalFade(rect, color, opaqueAtBottom)` | 滚动上下边缘淡出遮罩 |
| `MD3BeginScrollView(rect, ref pos, contentRect)` / `MD3EndScrollView(rect, ref pos, contentHeight, id, cornerInset)` / `MD3Scrollbar(...)` | MD3 细滚动条（拖动支持） |
| `MD3Button(rect, label, emphasized=false, animationId=-1, enabled=true)` | MD3 按钮（带悬停 / 禁用过渡动画） |
| `MD3ToggleSwitch(rect, value, id)` | 安卓滑动开关 |
| `MD3Slider(rect, value, min, max, id)` | 滑块（点击/拖动） |
| `MD3SegmentSlider(rect, value, segmentCount, id)` | **多段滑块**（离散档位，点击吸附最近档位，用于排列组合类选项） |
| `MD3TextField(rect, text, id, valid)` | 输入框（深色圆角背景 + 主色/红色描边环 + 无边框原生输入） |
| `MD3NumberField(rect, ref value, ref buffer, min, out submitted, out cancelled)` | 数字输入（Enter 提交 / ESC 取消） |
| `ToMd3TextFieldStyle(original)` | 把原版输入框样式转成 MD3（深色圆角背景 + 反色 20% 边框，供全局替换） |
| `MD3Text.DrawWrappedText(...)` / `CalcWrappedHeight(...)` | 自动换行文本绘制 / 高度测量（支持字体参数） |
| `MD3Text.DrawLabel(rect, text, color, anchor, font, wrap=false)` | 保存 / 恢复 GUI 状态的安全文字绘制 |
| `MD3Text.DrawButton(...)` / `DrawMiniButton(...)` / `DrawPageTitle(...)` / `DrawLabelVerticallyCentered(...)` / `DrawLabelEllipsized(...)` | 按钮 / 小按钮 / 页标题 / 垂直居中标签 / 省略截断标签 |
| `new Dialog_MD3Confirm(title, text, confirmLabel, cancelLabel, onConfirm)` | MD3 风格模态二次确认框（`WindowLayer.Dialog`，Esc 取消 / Enter 确认） |

## 色板 Token（MD3Theme 静态属性）

`Primary` / `OnPrimary` / `Surface` / `SurfaceContainer` / `SurfaceContainerHigh` / `OnSurface` / `OnSurfaceVariant` / `Outline` / `DisabledText` / `Error` / `OnError` / `HoverStateLayer` / `Shadow` / `ScrollbarTrack` / `ScrollbarThumb` / `ScrollbarThumbDragging`

尺寸常量：`WindowCornerRadius` / `HeaderCornerRadius` / `ActionCornerRadius` / `CardCornerRadius` / `MenuWidth` / `MaxMenuHeight` / `Padding` / `GroupHeaderHeight` / `ItemRowHeight` / `GroupGap` / `ActionIndent` / `ScrollbarWidth`

## 参考实现

- `MoonLightQoL/Source/MoonLightQoL/Theme/MD3Theme.cs` + `UI/MD3Widgets.cs` + `UI/UiAnim.cs` + `UI/MD3Text.cs` + `UI/Dialog_MD3Confirm.cs`（当前模板的同步来源：像素接缝修复、动画状态、文本辅助、MD3 确认框）
- `ModernExpandMenu/Source/ModernExpandMenu/Theme/MD3Theme.cs` + `UI/MD3Widgets.cs`（完整应用：颜色设置注入 + 全部控件 + 输入框全局替换）
- `asrtylsUIMod-ZhCN/Source/AstrylsUIZhCN/Theme/` + `UI/`（解耦版复制，聚合设置界面卡片块）

## 维护注意

- **RimWorld 模组间不能引用对方 DLL**，共享 UI 库只能**源码复制**（各模组独立命名空间），无法直接引用程序集。
- 修改库代码后需手动同步到各使用项目（或写脚本批量替换命名空间复制）；请保持 5 个核心文件（MD3Theme / MD3Widgets / UiAnim / MD3Text / Dialog_MD3Confirm）整套版本一致。
- 模板当前以 MoonLightQoL 的实现为最新同步来源；新增控件 / 修复时先改 MoonLightQoL（或直接改模板后再同步）并一起更新本指南。
