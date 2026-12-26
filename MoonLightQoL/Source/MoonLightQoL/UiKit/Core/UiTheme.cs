using System;
using MoonLightQoL.UiKit.Styles.Material3;
using MoonLightQoL.UiKit.Styles.Win10;
using UnityEngine;

namespace MoonLightQoL.UiKit.Core
{
    /// <summary>
    /// UI 主题统一静态入口：持有当前风格（CurrentStyle）、Token（Tokens）与渲染器（Renderer）。
    /// 业务层通过回调在启动 / 切换时调用 SetStyle；UiKit 自身不引用任何业务设置类。
    /// </summary>
    public static class UiTheme
    {
        public static UiStyleKind CurrentStyle { get; private set; } = UiStyleKind.Material3;
        public static UiThemeTokens Tokens { get; private set; }
        public static IUiStyleRenderer Renderer { get; private set; }

        /// <summary>全局透明度乘数（用于弹窗淡入 / 淡出等整体过渡；默认 1）。</summary>
        public static float GlobalAlpha = 1f;

        public static event Action<UiStyleKind> StyleChanged;

        static UiTheme()
        {
            SetStyle(UiStyleKind.Material3);
        }

        public static void SetStyle(UiStyleKind style)
        {
            if (style == UiStyleKind.Win10)
            {
                Tokens = Win10Theme.CreateTokens();
                Renderer = Win10Renderer.Instance;
                CurrentStyle = UiStyleKind.Win10;
            }
            else
            {
                Tokens = Material3Theme.CreateTokens();
                Renderer = Material3Renderer.Instance;
                CurrentStyle = UiStyleKind.Material3;
            }
            StyleChanged?.Invoke(style);
        }

        public static void ToggleStyle()
        {
            SetStyle(CurrentStyle == UiStyleKind.Win10 ? UiStyleKind.Material3 : UiStyleKind.Win10);
        }

        // ── 业务层常用 Token 快捷访问（转发到 Tokens）──────────
        public static Color Primary => Tokens.Primary;
        public static Color OnPrimary => Tokens.OnPrimary;
        public static Color AccentFill => Tokens.AccentFill;
        public static Color AccentFillHover => Tokens.AccentFillHover;
        public static Color AccentFillPressed => Tokens.AccentFillPressed;
        public static Color PrimaryContainer => Tokens.PrimaryContainer;
        public static Color OnPrimaryContainer => Tokens.OnPrimaryContainer;
        public static Color SecondaryContainer => Tokens.SecondaryContainer;
        public static Color OnSecondaryContainer => Tokens.OnSecondaryContainer;
        public static Color Surface => Tokens.Surface;
        public static Color SurfaceContainerLowest => Tokens.SurfaceContainerLowest;
        public static Color SurfaceContainerLow => Tokens.SurfaceContainerLow;
        public static Color SurfaceContainer => Tokens.SurfaceContainer;
        public static Color SurfaceContainerHigh => Tokens.SurfaceContainerHigh;
        public static Color SurfaceContainerHighest => Tokens.SurfaceContainerHighest;
        public static Color OnSurface => Tokens.OnSurface;
        public static Color OnSurfaceVariant => Tokens.OnSurfaceVariant;
        public static Color Outline => Tokens.Outline;
        public static Color OutlineVariant => Tokens.OutlineVariant;
        public static Color DisabledText => Tokens.DisabledText;
        public static Color Error => Tokens.Error;
        public static Color OnError => Tokens.OnError;
        public static Color Shadow => Tokens.Shadow;
        public static Color ScrollbarTrack => Tokens.ScrollbarTrack;
        public static Color ScrollbarThumb => Tokens.ScrollbarThumb;
        public static Color ScrollbarThumbDragging => Tokens.ScrollbarThumbDragging;
        public static Color CardHighlight => Tokens.CardHighlight;
        public static Color WindowBorder => Tokens.WindowBorder;
        public static Color NavigationSurface => Tokens.NavigationSurface;
        public static Color TitleBarSurface => Tokens.TitleBarSurface;
        public static Color LayerSurface => Tokens.LayerSurface;
        public static Color ControlFill => Tokens.ControlFill;
        public static Color ControlStroke => Tokens.ControlStroke;
        public static Color ControlStrongStroke => Tokens.ControlStrongStroke;
        public static Color SubtleFill => Tokens.SubtleFill;
        public static Color ControlHighlight => Tokens.ControlHighlight;
        public static Color SelectionFill => Tokens.SelectionFill;
        public static Color HoverStateLayer => Tokens.HoverStateLayer;
        public static Color PressedStateLayer => Tokens.PressedStateLayer;
        public static Color HoverStateLayerOnPrimary => Tokens.HoverStateLayerOnPrimary;
        public static Color PressedStateLayerOnPrimary => Tokens.PressedStateLayerOnPrimary;

        public static float WindowCornerRadius => Tokens.WindowCornerRadius;
        public static float CardCornerRadius => Tokens.CardCornerRadius;
        public static float DialogCornerRadius => Tokens.DialogCornerRadius;
        public static float InputCornerRadius => Tokens.InputCornerRadius;
        public static float ControlCornerRadius => Tokens.ControlCornerRadius;
        public static float NavItemCornerRadius => Tokens.NavItemCornerRadius;
        public static float MainContentPadding => Tokens.MainContentPadding;
        public static float TitleBarHeight => Tokens.TitleBarHeight;
        public static float CaptionButtonWidth => Tokens.CaptionButtonWidth;
        public static float CaptionButtonHeight => Tokens.CaptionButtonHeight;
        public static float CaptionButtonRightMargin => Tokens.CaptionButtonRightMargin;
        public static bool CaptionButtonsFlushTop => Tokens.CaptionButtonsFlushTop;
        public static float BodyPadding => Tokens.BodyPadding;
        public static float NavContentGap => Tokens.NavContentGap;
        public static float LeftInset => Tokens.LeftInset;
        public static float NavItemHorizontalInset => Tokens.NavItemHorizontalInset;
        public static float ToggleReserveWidth => Tokens.ToggleReserveWidth;

        public static float ButtonCornerRadius(float height)
        {
            return Tokens.ButtonCornerRadiusFor(height);
        }

        public static Color WithAlpha(Color color, float alpha)
        {
            color.a = alpha;
            return color;
        }

        public static Color ApplyAlpha(Color color)
        {
            if (GlobalAlpha < 0.999f)
            {
                color.a *= Mathf.Clamp01(GlobalAlpha);
            }
            return color;
        }
    }
}
