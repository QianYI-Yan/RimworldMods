using UnityEngine;

namespace MoonLightQoL.UiKit.Core
{
    /// <summary>
    /// 与绘制逻辑无关的纯主题 Token 数据（色板、圆角、描边、间距）。
    /// 由各风格 Theme 类构建，UiTheme 统一持有；业务层只读，不硬编码配色。
    /// </summary>
    public sealed class UiThemeTokens
    {
        // ── 色板 ──────────────────────────────────────────────
        public Color Primary;
        public Color OnPrimary;
        public Color AccentFill;
        public Color AccentFillHover;
        public Color AccentFillPressed;
        public Color PrimaryContainer;
        public Color OnPrimaryContainer;
        public Color SecondaryContainer;
        public Color OnSecondaryContainer;
        public Color Surface;
        public Color SurfaceContainerLowest;
        public Color SurfaceContainerLow;
        public Color SurfaceContainer;
        public Color SurfaceContainerHigh;
        public Color SurfaceContainerHighest;
        public Color OnSurface;
        public Color OnSurfaceVariant;
        public Color Outline;
        public Color OutlineVariant;
        public Color DisabledText;
        public Color Error;
        public Color OnError;
        public Color Shadow;
        public Color ScrollbarTrack;
        public Color ScrollbarThumb;
        public Color ScrollbarThumbDragging;
        public Color CardHighlight;

        // ── 语义 / 外壳 Token ─────────────────────────────────
        public Color WindowBorder;
        public Color NavigationSurface;
        public Color TitleBarSurface;
        public Color LayerSurface;
        public Color ControlFill;
        public Color ControlStroke;
        public Color ControlStrongStroke;
        public Color SubtleFill;
        public Color ControlHighlight;
        public Color SelectionFill;

        // ── State Layer ───────────────────────────────────────
        public Color HoverStateLayer;
        public Color PressedStateLayer;
        public Color HoverStateLayerOnPrimary;
        public Color PressedStateLayerOnPrimary;

        // ── 圆角 ──────────────────────────────────────────────
        public float WindowCornerRadius;
        public float CardCornerRadius;
        public float DialogCornerRadius;
        public float InputCornerRadius;
        public float ControlCornerRadius;
        public float NavigationCornerRadius;
        public float NavPillCornerRadius;
        public float NavItemCornerRadius;
        public float MetricCardCornerRadius;
        public float ButtonCornerRadiusSmall;
        public float ButtonCornerRadiusLarge;

        // ── 描边 ──────────────────────────────────────────────
        public float CardStrokeThickness = 1f;
        public float FocusStrokeThickness = 2f;
        public float NavAccentBarWidth = 3f;
        public float NavAccentBarHeight = 16f;

        // ── 间距 ──────────────────────────────────────────────
        public float SpacingXS = 4f;
        public float SpacingS = 8f;
        public float SpacingM = 10f;
        public float SpacingL = 14f;
        public float SpacingXL = 18f;

        // ── 窗口外壳几何 ──────────────────────────────────────
        public float TitleBarHeight = 44f;
        public float CaptionButtonWidth = 46f;
        public float CaptionButtonHeight = 34f;
        public float CaptionButtonRightMargin = 8f;
        public bool CaptionButtonsFlushTop;
        public float BodyPadding = 14f;
        public float NavContentGap = 14f;
        public float LeftInset = 16f;
        public float NavItemHorizontalInset = 8f;
        public float InfoBadgeCornerRadius = 10f;
        public float ToggleReserveWidth = 52f;

        // ── 滚动条 ────────────────────────────────────────────
        public float ScrollbarRestWidth = 5f;
        public float ScrollbarHoverWidth = 5f;
        public float ScrollbarRadius = 2.5f;

        // ── 浮层（Tooltip / 系统菜单）──────────────────────────
        public Color TooltipBackground;
        public Color TooltipBorder;
        public Color TooltipText;
        public Color TooltipShadow;
        public float TooltipCornerRadius = 8f;
        public float TooltipBorderThickness;
        public float TooltipMaxWidth = 380f;
        public float TooltipPadding = 10f;

        public Color MenuBackground;
        public Color MenuBorder;
        public Color MenuText;
        public Color MenuDisabledText;
        public Color MenuHoverFill;
        public Color MenuHoverText;
        public Color MenuSeparator;
        public Color MenuShadow;
        public float MenuCornerRadius = 8f;
        public float MenuBorderThickness = 1f;
        public float MenuItemHeight = 30f;
        public float MenuSeparatorHeight = 9f;
        public float MenuWidth = 236f;
        public float MenuPaddingY = 4f;

        // ── 内容区留白（Win10 主内容纯平面内边距；MD3 为 0）──
        public float MainContentPadding;

        public float ButtonCornerRadiusFor(float height)
        {
            return height <= 26f ? ButtonCornerRadiusSmall : ButtonCornerRadiusLarge;
        }

        public static Color WithAlpha(Color color, float alpha)
        {
            color.a = alpha;
            return color;
        }

        public static Color MultiplyAlpha(Color color, float mul)
        {
            color.a *= mul;
            return color;
        }
    }
}
