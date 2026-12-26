# UiKit 多风格 UI 控件库模板（Material Design 3 / Fluent 2）

零业务依赖的 RimWorld 模组自绘 UI 控件库源码，支持在 **Material Design 3** 与 **Fluent Design 2（WinUI 3）** 两种结构级风格之间无缝切换。同步自 `MoonLightQoL/Source/MoonLightQoL/UiKit/`。

## 目录结构

```
UiKit/
├── Core/
│   ├── UiStyleKind.cs          // 风格枚举：Material3 / Fluent2
│   ├── UiThemeTokens.cs        // 纯 Token 数据结构（色板、圆角、描边、间距等）
│   ├── IUiStyleRenderer.cs     // 风格渲染器接口
│   ├── UiTheme.cs              // 统一静态入口（CurrentStyle / Tokens / Renderer）
│   ├── UiDrawPrimitives.cs     // 底层圆角矩形、纹理缓存、描边、分割线、滚动条等绘制原语
│   ├── UiWidgets.cs            // 统一控件 Facade（转发给 UiTheme.Renderer，无 if (IsFluent)）
│   ├── UiText.cs               // 3 级字号文本辅助（Medium / Small / Tiny）
│   ├── UiAnim.cs               // 动画状态机（Repaint 帧驱动）
│   └── Dialog_UiConfirm.cs     // 主题化模态二次确认弹窗
└── Styles/
    ├── Material3/
    │   ├── Material3Theme.cs   // Material Design 3 色板与 Token
    │   └── Material3Renderer.cs// MD3 结构级控件渲染实现
    └── Fluent2/
        ├── Fluent2Theme.cs     // Win11 Dark Fluent 2 / WinUI 3 色板与 Token
        └── Fluent2Renderer.cs  // Fluent 2 结构级控件渲染实现
```

## 新模组接入步骤

1. **复制源码**：将本目录下的 `UiKit/` 整目录复制到目标项目的 `Source/YourMod/UiKit/`。
2. **替换命名空间**：将 `YourMod.UiKit` 全局替换为你的模组命名空间（例如 `MyMod.UiKit`）。
3. **加入 `.csproj`**：添加全部 13 个 `.cs` 文件的 `<Compile Include="UiKit\..." />` 条目（SDK 风格项目自动包含）。
4. **切换风格**：在面板渲染入口或设置变更时设置 `UiTheme.CurrentStyle = UiStyleKind.Material3` 或 `UiStyleKind.Fluent2`。
5. **调用控件与文本**：业务页面只引用 `YourMod.UiKit.Core`（`UiTheme`、`UiWidgets`、`UiText`、`UiAnim`、`Dialog_UiConfirm`），严禁在业务页面编写 `if (IsFluent)` 分支。

## 排版与字号规范

- `GameFont.Medium`：页面主标题、关键统计数值、弹窗标题。
- `GameFont.Small`：卡片/分组标题、主控件标签、按钮、输入框。
- `GameFont.Tiny`（配 `OnSurfaceVariant`）：顶部副说明、控件下方次要提示、备注、角标、搜索计数。
- 页面顶部固定区域保持 1 句短摘要，完整说明挂在标题旁 `?` 悬停提示；列表项常显说明限制高度并挂 `TooltipHandler.TipRegion` 完整悬停。
