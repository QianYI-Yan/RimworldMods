using MoonLightQoL.UiKit.Core;
using UnityEngine;

namespace MoonLightQoL.UiKit.Styles.Win10
{
    /// <summary>Windows 10 Dark（UWP / Fluent 1）专属色板与 Token。</summary>
    public static class Win10Theme
    {
        private static readonly Color Surface = new Color32(12, 12, 12, 255);                      // #0C0C0C 主内容纯平面
        private static readonly Color SurfaceLowest = new Color32(7, 7, 7, 255);                     // #070707
        private static readonly Color SurfaceLow = new Color32(16, 16, 16, 255);                     // #101010 次级容器
        private static readonly Color SurfaceContainer = new Color32(17, 17, 17, 255);               // #111111 卡片表面
        private static readonly Color SurfaceHigh = new Color32(27, 27, 27, 255);                    // #1B1B1B 列表 / 控件容器
        private static readonly Color SurfaceHighest = new Color32(38, 38, 38, 255);                 // #262626 强调容器
        private static readonly Color NavSurface = new Color32(31, 31, 31, 255);                     // #1F1F1F 导航全高纯平
        private static readonly Color AccentText = new Color32(76, 194, 255, 255);                   // #4CC2FF 深色文本 / 线条高亮
        private static readonly Color AccentFill = new Color32(0, 120, 215, 255);                    // #0078D7 Windows 10 Accent
        private static readonly Color AccentFillHover = new Color32(26, 136, 224, 255);              // #1A88E0 Hover 提亮
        private static readonly Color AccentFillPressed = new Color32(0, 90, 158, 255);              // #005A9E 按下
        private static readonly Color OnPrimary = new Color32(255, 255, 255, 255);                   // UWP Accent Button 纯白文字
        private static readonly Color OnSurface = new Color32(255, 255, 255, 255);
        private static readonly Color OnSurfaceVariant = new Color32(197, 197, 197, 255);            // #C5C5C5
        private static readonly Color DisabledText = new Color32(122, 122, 122, 255);                // #7A7A7A
        private static readonly Color Error = new Color32(232, 17, 35, 255);                         // #E81123 Windows 红
        private static readonly Color OnError = new Color32(255, 255, 255, 255);
        private static readonly Color WindowBorder = new Color32(38, 38, 38, 255);                   // #262626
        private static readonly Color ControlFill = new Color32(43, 43, 43, 255);                    // #2B2B2B 按钮 / 控件底色
        private static readonly Color Outline = new Color(1f, 1f, 1f, 0.40f);                        // rgba(255,255,255,0.40)
        private static readonly Color OutlineVariant = new Color(1f, 1f, 1f, 0.08f);                 // rgba(255,255,255,0.08)
        private static readonly Color ControlStrongStroke = new Color(1f, 1f, 1f, 1f);
        private static readonly Color HoverLayer = new Color(1f, 1f, 1f, 0.09f);                     // hover rgba(255,255,255,0.09)
        private static readonly Color PressedLayer = new Color(1f, 1f, 1f, 0.04f);
        private static readonly Color SelectionFill = new Color32(37, 37, 37, 255);                  // #252525 选中项
        private static readonly Color Shadow = new Color(0f, 0f, 0f, 0.48f);
        private static readonly Color ScrollbarTrack = new Color32(255, 255, 255, 22);
        private static readonly Color ScrollbarThumb = new Color32(255, 255, 255, 92);
        private static readonly Color ScrollbarThumbDragging = new Color32(255, 255, 255, 150);
        private static readonly Color TooltipBackground = new Color32(43, 43, 43, 255);              // #2B2B2B
        private static readonly Color TooltipBorder = new Color32(69, 69, 69, 255);                  // #454545

        public static UiThemeTokens CreateTokens()
        {
            return new UiThemeTokens
            {
                Primary = AccentText,
                OnPrimary = OnPrimary,
                AccentFill = AccentFill,
                AccentFillHover = AccentFillHover,
                AccentFillPressed = AccentFillPressed,
                PrimaryContainer = SurfaceHighest,
                OnPrimaryContainer = OnSurface,
                SecondaryContainer = SelectionFill,
                OnSecondaryContainer = OnSurface,
                Surface = Surface,
                SurfaceContainerLowest = SurfaceLowest,
                SurfaceContainerLow = SurfaceLow,
                SurfaceContainer = SurfaceContainer,
                SurfaceContainerHigh = SurfaceHigh,
                SurfaceContainerHighest = SurfaceHighest,
                OnSurface = OnSurface,
                OnSurfaceVariant = OnSurfaceVariant,
                Outline = Outline,
                OutlineVariant = OutlineVariant,
                DisabledText = DisabledText,
                Error = Error,
                OnError = OnError,
                Shadow = Shadow,
                ScrollbarTrack = ScrollbarTrack,
                ScrollbarThumb = ScrollbarThumb,
                ScrollbarThumbDragging = ScrollbarThumbDragging,
                CardHighlight = new Color(1f, 1f, 1f, 0f),

                WindowBorder = WindowBorder,
                NavigationSurface = NavSurface,
                TitleBarSurface = NavSurface,
                LayerSurface = Surface,
                ControlFill = ControlFill,
                ControlStroke = Outline,
                ControlStrongStroke = ControlStrongStroke,
                SubtleFill = new Color(1f, 1f, 1f, 0.06f),
                ControlHighlight = HoverLayer,
                SelectionFill = SelectionFill,

                HoverStateLayer = HoverLayer,
                PressedStateLayer = PressedLayer,
                HoverStateLayerOnPrimary = new Color(1f, 1f, 1f, 0.10f),
                PressedStateLayerOnPrimary = new Color(0f, 0f, 0f, 0.18f),

                WindowCornerRadius = 0f,
                CardCornerRadius = 0f,
                DialogCornerRadius = 0f,
                InputCornerRadius = 0f,
                ControlCornerRadius = 0f,
                NavItemCornerRadius = 0f,
                ButtonCornerRadiusSmall = 0f,
                ButtonCornerRadiusLarge = 0f,

                CardStrokeThickness = 1f,
                FocusStrokeThickness = 2f,
                NavAccentBarWidth = 3f,
                NavAccentBarHeight = 24f,

                SpacingXS = 4f,
                SpacingS = 8f,
                SpacingM = 12f,
                SpacingL = 16f,
                SpacingXL = 20f,

                TitleBarHeight = 36f,
                CaptionButtonWidth = 46f,
                CaptionButtonHeight = 36f,
                CaptionButtonRightMargin = 0f,
                CaptionButtonsFlushTop = true,
                BodyPadding = 0f,
                NavContentGap = 0f,
                LeftInset = 16f,
                NavItemHorizontalInset = 0f,
                InfoBadgeCornerRadius = 0f,
                ToggleReserveWidth = 80f,

                ScrollbarRestWidth = 6f,
                ScrollbarHoverWidth = 10f,
                ScrollbarRadius = 0f,

                TooltipBackground = TooltipBackground,
                TooltipBorder = TooltipBorder,
                TooltipText = OnSurface,
                TooltipShadow = new Color(0f, 0f, 0f, 0.35f),
                TooltipCornerRadius = 0f,
                TooltipBorderThickness = 1f,
                TooltipMaxWidth = 380f,
                TooltipPadding = 10f,

                MenuBackground = TooltipBackground,
                MenuBorder = TooltipBorder,
                MenuText = OnSurface,
                MenuDisabledText = DisabledText,
                MenuHoverFill = AccentFill,
                MenuHoverText = OnSurface,
                MenuSeparator = TooltipBorder,
                MenuShadow = new Color(0f, 0f, 0f, 0.35f),
                MenuCornerRadius = 0f,
                MenuBorderThickness = 1f,
                MenuItemHeight = 30f,
                MenuSeparatorHeight = 9f,
                MenuWidth = 236f,
                MenuPaddingY = 4f,

                MainContentPadding = 16f
            };
        }
    }
}
