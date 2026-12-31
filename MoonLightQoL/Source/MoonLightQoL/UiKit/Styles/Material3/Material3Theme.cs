using System;
using System.Collections.Generic;
using MoonLightQoL.UiKit.Core;
using UnityEngine;

namespace MoonLightQoL.UiKit.Styles.Material3
{
    /// <summary>
    /// Material Design 3 专属色板与 Token（深色水影蓝基调）。
    /// 颜色可通过 Custom*Hex 静态字段注入（null / 空串回退默认值），解析结果按输入字符串缓存。
    /// </summary>
    public static class Material3Theme
    {
        // ── MD3 默认色板 ──────────────────────────────────────
        // M3 Dark Theme：Primary 采用 Tone 80 柔和去饱和浅蓝（配 Tone 20 深色 OnPrimary），避免高饱和刺眼。
        public static readonly Color DefaultPrimary = new Color32(168, 199, 250, 255);       // #A8C7FA MD3 Dark tone 80
        public static readonly Color DefaultOnPrimary = new Color32(6, 46, 111, 255);          // #062E6F MD3 Dark tone 20
        public static readonly Color DefaultPrimaryContainer = new Color32(40, 71, 119, 255);  // #284777
        public static readonly Color DefaultOnPrimaryContainer = new Color32(214, 227, 255, 255); // #D6E3FF
        public static readonly Color DefaultSecondaryContainer = new Color32(40, 71, 119, 255);
        public static readonly Color DefaultOnSecondaryContainer = new Color32(214, 227, 255, 255);
        public static readonly Color DefaultSurface = new Color32(17, 19, 24, 255);            // #111318
        public static readonly Color DefaultSurfaceContainerLowest = new Color32(12, 14, 18, 255); // #0C0E12
        public static readonly Color DefaultSurfaceContainerLow = new Color32(22, 25, 32, 255); // #161920
        public static readonly Color DefaultSurfaceContainer = new Color32(28, 32, 38, 255);   // #1C2026
        public static readonly Color DefaultSurfaceContainerHigh = new Color32(39, 43, 51, 255); // #272B33
        public static readonly Color DefaultSurfaceContainerHighest = new Color32(49, 54, 64, 255); // #313640
        public static readonly Color DefaultOnSurface = new Color32(226, 226, 233, 255);       // #E2E2E9
        public static readonly Color DefaultOnSurfaceVariant = new Color32(196, 198, 208, 255); // #C4C6D0
        public static readonly Color DefaultOutline = new Color32(142, 145, 153, 255);         // #8E9199
        public static readonly Color DefaultOutlineVariant = new Color32(68, 71, 78, 255);     // #44474E
        public static readonly Color DefaultDisabledText = new Color32(128, 128, 140, 255);
        public static readonly Color DefaultError = new Color32(196, 43, 28, 255);
        public static readonly Color DefaultOnError = new Color32(255, 255, 255, 255);
        public static readonly Color DefaultShadow = new Color32(0, 0, 0, 90);
        public static readonly Color DefaultScrollbarTrack = new Color32(38, 38, 46, 64);
        public static readonly Color DefaultScrollbarThumb = new Color32(82, 82, 97, 166);
        public static readonly Color DefaultScrollbarThumbDragging = new Color32(115, 115, 133, 204);

        // ── 颜色注入接入点（null / 空串用默认色）──────────────
        public static string CustomPrimaryHex;
        public static string CustomOnPrimaryHex;
        public static string CustomPrimaryContainerHex;
        public static string CustomOnPrimaryContainerHex;
        public static string CustomSecondaryContainerHex;
        public static string CustomOnSecondaryContainerHex;
        public static string CustomSurfaceHex;
        public static string CustomSurfaceContainerLowestHex;
        public static string CustomSurfaceContainerLowHex;
        public static string CustomSurfaceContainerHex;
        public static string CustomSurfaceContainerHighHex;
        public static string CustomSurfaceContainerHighestHex;
        public static string CustomOnSurfaceHex;
        public static string CustomOnSurfaceVariantHex;
        public static string CustomOutlineHex;
        public static string CustomOutlineVariantHex;
        public static string CustomDisabledTextHex;
        public static string CustomErrorHex;
        public static string CustomOnErrorHex;
        public static string CustomShadowHex;
        public static string CustomScrollbarTrackHex;
        public static string CustomScrollbarThumbHex;
        public static string CustomScrollbarThumbDraggingHex;

        private static readonly Dictionary<string, Color> hexParseCache = new Dictionary<string, Color>(StringComparer.Ordinal);

        /// <summary>解析 16 进制颜色（可带 # 前缀，如 #RRGGBB 或 RRGGBB），失败返回兜底色；结果按输入字符串缓存。</summary>
        public static Color FromHex(string hex, Color fallback)
        {
            if (string.IsNullOrEmpty(hex))
            {
                return fallback;
            }
            if (hexParseCache.TryGetValue(hex, out Color cached))
            {
                return cached;
            }
            string clean = hex.TrimStart('#').Trim();
            if (clean.Length < 6)
            {
                return fallback;
            }
            try
            {
                int r = Convert.ToInt32(clean.Substring(0, 2), 16);
                int g = Convert.ToInt32(clean.Substring(2, 2), 16);
                int b = Convert.ToInt32(clean.Substring(4, 2), 16);
                Color parsed = new Color32((byte)Mathf.Clamp(r, 0, 255), (byte)Mathf.Clamp(g, 0, 255), (byte)Mathf.Clamp(b, 0, 255), 255);
                if (hexParseCache.Count >= 256)
                {
                    hexParseCache.Clear();
                }
                hexParseCache[hex] = parsed;
                return parsed;
            }
            catch (Exception)
            {
                return fallback;
            }
        }

        private sealed class HexColorCache
        {
            private string lastHex;
            private Color lastColor;
            private bool initialized;

            public Color Get(string hex, Color fallback)
            {
                if (initialized && string.Equals(lastHex, hex, StringComparison.Ordinal))
                {
                    return lastColor;
                }
                lastHex = hex;
                lastColor = FromHex(hex, fallback);
                initialized = true;
                return lastColor;
            }
        }

        private static readonly HexColorCache primaryCache = new HexColorCache();
        private static readonly HexColorCache onPrimaryCache = new HexColorCache();
        private static readonly HexColorCache primaryContainerCache = new HexColorCache();
        private static readonly HexColorCache onPrimaryContainerCache = new HexColorCache();
        private static readonly HexColorCache secondaryContainerCache = new HexColorCache();
        private static readonly HexColorCache onSecondaryContainerCache = new HexColorCache();
        private static readonly HexColorCache surfaceCache = new HexColorCache();
        private static readonly HexColorCache surfaceContainerLowestCache = new HexColorCache();
        private static readonly HexColorCache surfaceContainerLowCache = new HexColorCache();
        private static readonly HexColorCache surfaceContainerCache = new HexColorCache();
        private static readonly HexColorCache surfaceContainerHighCache = new HexColorCache();
        private static readonly HexColorCache surfaceContainerHighestCache = new HexColorCache();
        private static readonly HexColorCache onSurfaceCache = new HexColorCache();
        private static readonly HexColorCache onSurfaceVariantCache = new HexColorCache();
        private static readonly HexColorCache outlineCache = new HexColorCache();
        private static readonly HexColorCache outlineVariantCache = new HexColorCache();
        private static readonly HexColorCache disabledTextCache = new HexColorCache();
        private static readonly HexColorCache errorCache = new HexColorCache();
        private static readonly HexColorCache onErrorCache = new HexColorCache();
        private static readonly HexColorCache shadowCache = new HexColorCache();
        private static readonly HexColorCache scrollbarTrackCache = new HexColorCache();
        private static readonly HexColorCache scrollbarThumbCache = new HexColorCache();
        private static readonly HexColorCache scrollbarThumbDraggingCache = new HexColorCache();

        /// <summary>构建当前 MD3 Token 快照（读取 Custom*Hex 注入值与默认色板）。</summary>
        public static UiThemeTokens CreateTokens()
        {
            Color primary = primaryCache.Get(CustomPrimaryHex, DefaultPrimary);
            Color onPrimary = onPrimaryCache.Get(CustomOnPrimaryHex, DefaultOnPrimary);
            Color primaryContainer = primaryContainerCache.Get(CustomPrimaryContainerHex, DefaultPrimaryContainer);
            Color onPrimaryContainer = onPrimaryContainerCache.Get(CustomOnPrimaryContainerHex, DefaultOnPrimaryContainer);
            Color secondaryContainer = secondaryContainerCache.Get(CustomSecondaryContainerHex, DefaultSecondaryContainer);
            Color onSecondaryContainer = onSecondaryContainerCache.Get(CustomOnSecondaryContainerHex, DefaultOnSecondaryContainer);
            Color surface = surfaceCache.Get(CustomSurfaceHex, DefaultSurface);
            Color onSurface = onSurfaceCache.Get(CustomOnSurfaceHex, DefaultOnSurface);
            Color onSurfaceVariant = onSurfaceVariantCache.Get(CustomOnSurfaceVariantHex, DefaultOnSurfaceVariant);
            Color outline = outlineCache.Get(CustomOutlineHex, DefaultOutline);
            Color outlineVariant = outlineVariantCache.Get(CustomOutlineVariantHex, DefaultOutlineVariant);
            Color error = errorCache.Get(CustomErrorHex, DefaultError);
            Color shadow = shadowCache.Get(CustomShadowHex, DefaultShadow);
            shadow.a = 0.18f;
            Color scrollbarTrack = scrollbarTrackCache.Get(CustomScrollbarTrackHex, DefaultScrollbarTrack);
            scrollbarTrack.a = 0.25f;
            Color scrollbarThumb = scrollbarThumbCache.Get(CustomScrollbarThumbHex, DefaultScrollbarThumb);
            scrollbarThumb.a = 0.65f;
            Color scrollbarThumbDragging = scrollbarThumbDraggingCache.Get(CustomScrollbarThumbDraggingHex, DefaultScrollbarThumbDragging);
            scrollbarThumbDragging.a = 0.8f;

            Color windowBorder = Color.Lerp(surface, outline, 0.55f);
            windowBorder.a = 1f;
            Color tooltipShadow = shadow;
            tooltipShadow.a = 0.32f;

            Color hover = UiThemeTokens.WithAlpha(onSurface, 0.08f);
            return new UiThemeTokens
            {
                Primary = primary,
                OnPrimary = onPrimary,
                AccentFill = primary,
                AccentFillHover = Color.Lerp(primary, Color.white, 0.12f),
                AccentFillPressed = primary,
                PrimaryContainer = primaryContainer,
                OnPrimaryContainer = onPrimaryContainer,
                SecondaryContainer = secondaryContainer,
                OnSecondaryContainer = onSecondaryContainer,
                Surface = surface,
                SurfaceContainerLowest = surfaceContainerLowestCache.Get(CustomSurfaceContainerLowestHex, DefaultSurfaceContainerLowest),
                SurfaceContainerLow = surfaceContainerLowCache.Get(CustomSurfaceContainerLowHex, DefaultSurfaceContainerLow),
                SurfaceContainer = surfaceContainerCache.Get(CustomSurfaceContainerHex, DefaultSurfaceContainer),
                SurfaceContainerHigh = surfaceContainerHighCache.Get(CustomSurfaceContainerHighHex, DefaultSurfaceContainerHigh),
                SurfaceContainerHighest = surfaceContainerHighestCache.Get(CustomSurfaceContainerHighestHex, DefaultSurfaceContainerHighest),
                OnSurface = onSurface,
                OnSurfaceVariant = onSurfaceVariant,
                Outline = outline,
                OutlineVariant = outlineVariant,
                DisabledText = disabledTextCache.Get(CustomDisabledTextHex, DefaultDisabledText),
                Error = error,
                OnError = onErrorCache.Get(CustomOnErrorHex, DefaultOnError),
                Shadow = shadow,
                ScrollbarTrack = scrollbarTrack,
                ScrollbarThumb = scrollbarThumb,
                ScrollbarThumbDragging = scrollbarThumbDragging,
                CardHighlight = UiThemeTokens.WithAlpha(Color.white, 0f),
                WindowBorder = windowBorder,
                NavigationSurface = surfaceContainerLowCache.Get(CustomSurfaceContainerLowHex, DefaultSurfaceContainerLow),
                TitleBarSurface = surfaceContainerCache.Get(CustomSurfaceContainerHex, DefaultSurfaceContainer),
                LayerSurface = surface,
                ControlFill = surfaceContainerHighCache.Get(CustomSurfaceContainerHighHex, DefaultSurfaceContainerHigh),
                ControlStroke = outline,
                ControlStrongStroke = onSurfaceVariant,
                SubtleFill = UiThemeTokens.WithAlpha(Color.white, 0.06f),
                ControlHighlight = UiThemeTokens.WithAlpha(Color.white, 0.08f),
                SelectionFill = secondaryContainer,
                HoverStateLayer = hover,
                PressedStateLayer = UiThemeTokens.WithAlpha(onSurface, 0.12f),
                HoverStateLayerOnPrimary = UiThemeTokens.WithAlpha(onPrimary, 0.08f),
                PressedStateLayerOnPrimary = UiThemeTokens.WithAlpha(onPrimary, 0.12f),

                WindowCornerRadius = 12f,
                CardCornerRadius = 12f,
                DialogCornerRadius = 28f,
                InputCornerRadius = 10f,
                ControlCornerRadius = 8f,
                NavigationCornerRadius = 16f,
                NavPillCornerRadius = 16f,
                NavItemCornerRadius = 13f,
                MetricCardCornerRadius = 10f,
                ButtonCornerRadiusSmall = 8f,
                ButtonCornerRadiusLarge = 10f,

                CardStrokeThickness = 0f,
                FocusStrokeThickness = 2f,
                NavAccentBarWidth = 0f,
                NavAccentBarHeight = 0f,

                TitleBarHeight = 44f,
                CaptionButtonWidth = 46f,
                CaptionButtonHeight = 34f,
                CaptionButtonRightMargin = 8f,
                CaptionButtonsFlushTop = false,
                BodyPadding = 14f,
                NavContentGap = 14f,
                LeftInset = 16f,
                NavItemHorizontalInset = 8f,
                InfoBadgeCornerRadius = 10f,
                ToggleReserveWidth = 56f,

                ScrollbarRestWidth = 5f,
                ScrollbarHoverWidth = 5f,
                ScrollbarRadius = 2.5f,

                TooltipBackground = surfaceContainerHighestCache.Get(CustomSurfaceContainerHighestHex, DefaultSurfaceContainerHighest),
                TooltipBorder = UiThemeTokens.WithAlpha(outline, 0.65f),
                TooltipText = onSurface,
                TooltipShadow = tooltipShadow,
                TooltipCornerRadius = 8f,
                TooltipBorderThickness = 1f,
                TooltipMaxWidth = 380f,
                TooltipPadding = 10f,

                MenuBackground = surfaceContainerHighCache.Get(CustomSurfaceContainerHighHex, DefaultSurfaceContainerHigh),
                MenuBorder = UiThemeTokens.WithAlpha(outlineVariant, 0.8f),
                MenuText = onSurface,
                MenuDisabledText = disabledTextCache.Get(CustomDisabledTextHex, DefaultDisabledText),
                MenuHoverFill = hover,
                MenuHoverText = onSurface,
                MenuSeparator = UiThemeTokens.WithAlpha(outlineVariant, 0.8f),
                MenuShadow = shadow,
                MenuCornerRadius = 8f,
                MenuBorderThickness = 1f,
                MenuItemHeight = 30f,
                MenuSeparatorHeight = 9f,
                MenuWidth = 236f,
                MenuPaddingY = 4f,

                MainContentPadding = 0f
            };
        }
    }
}
