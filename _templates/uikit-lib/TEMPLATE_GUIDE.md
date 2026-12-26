# UiKit 多风格 UI 控件库模板（Material Design 3 / Windows 10 Dark）

零业务依赖的 RimWorld 模组自绘 UI 控件库源码，支持在 **Material Design 3** 与 **Windows 10 Dark（UWP / Fluent 1）** 两种结构级风格之间无缝切换，内置主题化自绘 `UiTooltip`。同步自 `MoonLightQoL/Source/MoonLightQoL/UiKit/`（0.7.4）。

## 目录结构

```
UiKit/
├── Core/
│   ├── UiStyleKind.cs          // 风格枚举（Material3 / Win10）
│   ├── UiThemeTokens.cs        // 纯 Token 数据结构（色板、圆角、描边、间距、Tooltip、菜单）
│   ├── IUiStyleRenderer.cs     // 风格渲染器接口
│   ├── UiTheme.cs              // 统一静态入口（CurrentStyle / Tokens / Renderer）
│   ├── UiDrawPrimitives.cs     // 底层圆角矩形、纹理缓存、描边、分割线、整数像素对齐等绘制原语
│   ├── UiWidgets.cs            // 统一控件 Facade（转发给 UiTheme.Renderer）
│   ├── UiText.cs               // 3 级字号文本辅助（Medium / Small / Tiny）
│   ├── UiTooltip.cs            // 延迟顶层主题化 Tooltip（最小面积/最内层优先、贴边防裁切）
│   ├── UiAnim.cs               // 动画状态机（Repaint 帧驱动，暂停时流畅）
│   └── Dialog_UiConfirm.cs     // 主题化模态二次确认弹窗
└── Styles/
    ├── Material3/
    │   ├── Material3Theme.cs   // Material Design 3 色板与 Token
    │   └── Material3Renderer.cs// MD3 结构级控件渲染实现
    └── Win10/
        ├── Win10Theme.cs       // Windows 10 Dark 色板与 Token（全直角、36px 满高标题按钮）
        └── Win10Renderer.cs    // Win10 结构级控件渲染实现
```

## 新模组接入步骤

1. **复制源码**：将本目录下的 `UiKit/` 整目录复制到目标项目的 `Source/YourMod/UiKit/`。
2. **替换命名空间**：将 `YourMod.UiKit` 全局替换为你的模组命名空间（例如 `MyMod.UiKit`）。
3. **加入 `.csproj`**：添加全部 14 个 `.cs` 文件的 `<Compile Include="UiKit\..." />` 条目（SDK 风格项目自动包含）。
4. **切换风格**：在面板渲染入口或设置变更时设置 `UiTheme.CurrentStyle`。
5. **Tooltip 与排版**：每帧调用 `UiTooltip.BeginFrame()` → 控件 `UiTooltip.Register(rect, text)` → 窗口末尾 `UiTooltip.DrawOverlay(bounds)`，替代原版 `TooltipHandler.TipRegion`。
