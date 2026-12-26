using MoonLightQoL.UiKit.Core;
using UnityEngine;

namespace MoonLightQoL.UiKit.Styles.Fluent2
{
    /// <summary>Fluent Design 2 / WinUI 3 Dark（Mica）专属色板与 Token。</summary>
    public static class Fluent2Theme
    {
        private static readonly Color FluentSurface = new Color32(32, 32, 32, 255);                    // #202020 Mica 基底
        private static readonly Color FluentSurfaceContainerLowest = new Color32(26, 26, 26, 255);
        private static readonly Color FluentSurfaceContainerLow = new Color32(39, 39, 39, 255);        // #272727 层表面
        private static readonly Color FluentSurfaceContainer = new Color32(44, 44, 44, 255);           // #2C2C2C 卡片
        private static readonly Color FluentSurfaceContainerHigh = new Color32(50, 50, 50, 255);       // #323232 Hover
        private static readonly Color FluentSurfaceContainerHighest = new Color32(56, 56, 56, 255);
        private static readonly Color FluentPrimary = new Color32(96, 205, 255, 255);                  // #60CDFF Fluent Blue
        private static readonly Color FluentOnPrimary = new Color32(0, 0, 0, 255);
        private static readonly Color FluentPrimaryContainer = new Color32(28, 59, 74, 255);
        private static readonly Color FluentOnPrimaryContainer = new Color32(166, 232, 255, 255);
        private static readonly Color FluentOnSurface = new Color32(255, 255, 255, 255);
        private static readonly Color FluentOnSurfaceVariant = new Color32(207, 207, 207, 255);         // #CFCFCF
        private static readonly Color FluentSecondaryContainer = new Color32(50, 50, 50, 255);         // #323232
        private static readonly Color FluentOnSecondaryContainer = new Color32(255, 255, 255, 255);
        private static readonly Color FluentOutline = new Color(1f, 1f, 1f, 0.14f);
        private static readonly Color FluentOutlineVariant = new Color(1f, 1f, 1f, 0.06f);             // rgba(255,255,255,0.06)
        private static readonly Color FluentControlFill = new Color32(50, 50, 50, 255);                 // ControlFill #323232
        private static readonly Color FluentControlStroke = new Color(1f, 1f, 1f, 0.07f);
        private static readonly Color FluentControlStrongStroke = new Color(1f, 1f, 1f, 0.45f);
        private static readonly Color FluentSubtleFill = new Color(1f, 1f, 1f, 0.06f);
        private static readonly Color FluentControlHighlight = new Color(1f, 1f, 1f, 0.08f);
        private static readonly Color FluentDisabledText = new Color32(122, 122, 122, 255);             // #7A7A7A
        private static readonly Color FluentError = new Color32(255, 153, 164, 255);
        private static readonly Color FluentOnError = new Color32(0, 0, 0, 255);
        private static readonly Color FluentShadow = new Color32(0, 0, 0, 40);
        private static readonly Color FluentScrollbarTrack = new Color32(255, 255, 255, 16);
        private static readonly Color FluentScrollbarThumb = new Color32(255, 255, 255, 70);
        private static readonly Color FluentScrollbarThumbDragging = new Color32(255, 255, 255, 110);
        private static readonly Color FluentCardHighlight = new Color(1f, 1f, 1f, 0.06f);

        public static UiThemeTokens CreateTokens()
        {
            Color windowBorder = Color.Lerp(FluentSurface, Color.white, 0.08f);
            windowBorder.a = 1f;
            return new UiThemeTokens
            {
                Primary = FluentPrimary,
                OnPrimary = FluentOnPrimary,
                PrimaryContainer = FluentPrimaryContainer,
                OnPrimaryContainer = FluentOnPrimaryContainer,
                SecondaryContainer = FluentSecondaryContainer,
                OnSecondaryContainer = FluentOnSecondaryContainer,
                Surface = FluentSurface,
                SurfaceContainerLowest = FluentSurfaceContainerLowest,
                SurfaceContainerLow = FluentSurfaceContainerLow,
                SurfaceContainer = FluentSurfaceContainer,
                SurfaceContainerHigh = FluentSurfaceContainerHigh,
                SurfaceContainerHighest = FluentSurfaceContainerHighest,
                OnSurface = FluentOnSurface,
                OnSurfaceVariant = FluentOnSurfaceVariant,
                Outline = FluentOutline,
                OutlineVariant = FluentOutlineVariant,
                DisabledText = FluentDisabledText,
                Error = FluentError,
                OnError = FluentOnError,
                Shadow = FluentShadow,
                ScrollbarTrack = FluentScrollbarTrack,
                ScrollbarThumb = FluentScrollbarThumb,
                ScrollbarThumbDragging = FluentScrollbarThumbDragging,
                CardHighlight = FluentCardHighlight,
                WindowBorder = windowBorder,
                NavigationSurface = FluentSurface,
                TitleBarSurface = FluentSurface,
                LayerSurface = FluentSurfaceContainerLow,
                ControlFill = FluentControlFill,
                ControlStroke = FluentControlStroke,
                ControlStrongStroke = FluentControlStrongStroke,
                SubtleFill = FluentSubtleFill,
                ControlHighlight = FluentControlHighlight,
                SelectionFill = FluentControlFill,
                HoverStateLayer = UiThemeTokens.WithAlpha(FluentOnSurface, 0.08f),
                PressedStateLayer = UiThemeTokens.WithAlpha(FluentOnSurface, 0.12f),
                HoverStateLayerOnPrimary = UiThemeTokens.WithAlpha(FluentOnPrimary, 0.08f),
                PressedStateLayerOnPrimary = UiThemeTokens.WithAlpha(FluentOnPrimary, 0.12f),

                WindowCornerRadius = 8f,
                CardCornerRadius = 8f,
                DialogCornerRadius = 8f,
                InputCornerRadius = 4f,
                ControlCornerRadius = 4f,
                NavItemCornerRadius = 4f,
                ButtonCornerRadiusSmall = 4f,
                ButtonCornerRadiusLarge = 4f,

                CardStrokeThickness = 1f,
                FocusStrokeThickness = 2f,
                NavAccentBarWidth = 3f,
                NavAccentBarHeight = 16f,

                MainContentPadding = 14f
            };
        }
    }
}
