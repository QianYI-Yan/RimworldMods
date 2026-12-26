using System;
using System.Collections.Generic;
using UnityEngine;

namespace MoonLightQoL.Theme
{
    // ═══════════════════════════════════════════════════
    // 主题 Token（Material Design 3 + Fluent Design 2 双风格）
    // MD3 颜色通过 Custom*Hex 静态字段注入（未注入时回退默认水影蓝），
    // Fluent 使用 WinUI 3 Dark / Mica 色板；所有 UI 绘制只从这里取值。
    // ═══════════════════════════════════════════════════
    public static class MD3Theme
    {
        // ── MD3 默认色板：水影（LiquidBounce）风格深色蓝色调 ──
        public static readonly Color DefaultPrimary = new Color32(0, 168, 255, 255);
        public static readonly Color DefaultOnPrimary = new Color32(0, 20, 33, 255);
        public static readonly Color DefaultPrimaryContainer = new Color32(0, 74, 110, 255);
        public static readonly Color DefaultOnPrimaryContainer = new Color32(205, 238, 255, 255);
        public static readonly Color DefaultSecondaryContainer = new Color32(38, 72, 92, 255);
        public static readonly Color DefaultOnSecondaryContainer = new Color32(190, 232, 245, 255);
        public static readonly Color DefaultSurface = new Color32(22, 24, 33, 255);
        public static readonly Color DefaultSurfaceContainerLowest = new Color32(14, 16, 23, 255);
        public static readonly Color DefaultSurfaceContainerLow = new Color32(25, 27, 38, 255);
        public static readonly Color DefaultSurfaceContainer = new Color32(30, 33, 45, 255);
        public static readonly Color DefaultSurfaceContainerHigh = new Color32(38, 42, 58, 255);
        public static readonly Color DefaultSurfaceContainerHighest = new Color32(47, 52, 72, 255);
        public static readonly Color DefaultOnSurface = new Color32(230, 230, 236, 255);
        public static readonly Color DefaultOnSurfaceVariant = new Color32(154, 155, 166, 255);
        public static readonly Color DefaultOutline = new Color32(99, 102, 118, 255);
        public static readonly Color DefaultOutlineVariant = new Color32(58, 62, 78, 255);
        public static readonly Color DefaultDisabledText = new Color32(128, 128, 140, 255);
        public static readonly Color DefaultError = new Color32(196, 43, 28, 255);
        public static readonly Color DefaultOnError = new Color32(255, 255, 255, 255);
        public static readonly Color DefaultShadow = new Color32(0, 0, 0, 90);
        public static readonly Color DefaultScrollbarTrack = new Color32(38, 38, 46, 64);
        public static readonly Color DefaultScrollbarThumb = new Color32(82, 82, 97, 166);
        public static readonly Color DefaultScrollbarThumbDragging = new Color32(115, 115, 133, 204);

        // ── Fluent Design 2（WinUI 3 Dark / Mica）色板 ──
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

        // ── 颜色注入接入点（Mod 可在启动时从设置读取后赋值；null / 空串用默认水影蓝）──
        // 例：在 Mod 构造函数里写  MD3Theme.CustomPrimaryHex = settings.colorPrimary;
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

        // ── 当前界面风格（由设置驱动，切换后即时生效）──
        public static bool IsFluent
        {
            get
            {
                MoonLightQoLSettings settings = MoonLightQoLMod.Settings;
                return settings != null && settings.UiStyle == UiVisualStyle.FluentDesign;
            }
        }

        // ── 颜色（MD3 从注入的 16 进制读取并缓存；Fluent 直接返回 Mica 色板）──
        public static Color Primary => IsFluent ? FluentPrimary : primaryCache.Get(CustomPrimaryHex, DefaultPrimary);
        public static Color OnPrimary => IsFluent ? FluentOnPrimary : onPrimaryCache.Get(CustomOnPrimaryHex, DefaultOnPrimary);
        public static Color PrimaryContainer => IsFluent ? FluentPrimaryContainer : primaryContainerCache.Get(CustomPrimaryContainerHex, DefaultPrimaryContainer);
        public static Color OnPrimaryContainer => IsFluent ? FluentOnPrimaryContainer : onPrimaryContainerCache.Get(CustomOnPrimaryContainerHex, DefaultOnPrimaryContainer);
        public static Color SecondaryContainer => IsFluent ? FluentSecondaryContainer : secondaryContainerCache.Get(CustomSecondaryContainerHex, DefaultSecondaryContainer);
        public static Color OnSecondaryContainer => IsFluent ? FluentOnSecondaryContainer : onSecondaryContainerCache.Get(CustomOnSecondaryContainerHex, DefaultOnSecondaryContainer);
        public static Color Surface => IsFluent ? FluentSurface : surfaceCache.Get(CustomSurfaceHex, DefaultSurface);
        public static Color SurfaceContainerLowest => IsFluent ? FluentSurfaceContainerLowest : surfaceContainerLowestCache.Get(CustomSurfaceContainerLowestHex, DefaultSurfaceContainerLowest);
        public static Color SurfaceContainerLow => IsFluent ? FluentSurfaceContainerLow : surfaceContainerLowCache.Get(CustomSurfaceContainerLowHex, DefaultSurfaceContainerLow);
        public static Color SurfaceContainer => IsFluent ? FluentSurfaceContainer : surfaceContainerCache.Get(CustomSurfaceContainerHex, DefaultSurfaceContainer);
        public static Color SurfaceContainerHigh => IsFluent ? FluentSurfaceContainerHigh : surfaceContainerHighCache.Get(CustomSurfaceContainerHighHex, DefaultSurfaceContainerHigh);
        public static Color SurfaceContainerHighest => IsFluent ? FluentSurfaceContainerHighest : surfaceContainerHighestCache.Get(CustomSurfaceContainerHighestHex, DefaultSurfaceContainerHighest);
        public static Color OnSurface => IsFluent ? FluentOnSurface : onSurfaceCache.Get(CustomOnSurfaceHex, DefaultOnSurface);
        public static Color OnSurfaceVariant => IsFluent ? FluentOnSurfaceVariant : onSurfaceVariantCache.Get(CustomOnSurfaceVariantHex, DefaultOnSurfaceVariant);
        public static Color Outline => IsFluent ? FluentOutline : outlineCache.Get(CustomOutlineHex, DefaultOutline);
        public static Color OutlineVariant => IsFluent ? FluentOutlineVariant : outlineVariantCache.Get(CustomOutlineVariantHex, DefaultOutlineVariant);
        public static Color DisabledText => IsFluent ? FluentDisabledText : disabledTextCache.Get(CustomDisabledTextHex, DefaultDisabledText);
        public static Color Error => IsFluent ? FluentError : errorCache.Get(CustomErrorHex, DefaultError);
        public static Color OnError => IsFluent ? FluentOnError : onErrorCache.Get(CustomOnErrorHex, DefaultOnError);

        // ── M3 State Layer 规范化：Hover 8% / Pressed 12%，使用内容色（OnSurface / OnPrimary）──
        public static Color HoverStateLayer => WithAlpha(OnSurface, 0.08f);
        public static Color PressedStateLayer => WithAlpha(OnSurface, 0.12f);
        public static Color HoverStateLayerOnPrimary => WithAlpha(OnPrimary, 0.08f);
        public static Color PressedStateLayerOnPrimary => WithAlpha(OnPrimary, 0.12f);

        // ── 语义辅助 Token ──
        public static Color WindowBorder
        {
            get
            {
                if (IsFluent)
                {
                    // 将 rgba(255,255,255,0.08) 与 Mica 基底合成，作为不透明 1px 窗框色。
                    return Color.Lerp(FluentSurface, Color.white, 0.08f);
                }
                Color c = Color.Lerp(Surface, Outline, 0.55f);
                c.a = 1f;
                return c;
            }
        }

        // ── Shell / Layer 结构 Token ──
        // MD3：窗口基底 Surface + 导航栏 SurfaceContainerLow + App Bar SurfaceContainer（无白色高光线）。
        // Fluent：窗口与导航共用 Mica Base Surface(#202020)，右侧主内容为独立 Layer 1（SurfaceContainerLow #272727）。
        public static Color NavigationSurface => IsFluent ? FluentSurface : SurfaceContainerLow;
        public static Color TitleBarSurface => IsFluent ? FluentSurface : SurfaceContainer;
        public static Color LayerSurface => IsFluent ? FluentSurfaceContainerLow : Surface;
        public static Color CardHighlight => FluentCardHighlight;

        // ── WinUI 3 Control Token（MD3 下回退为对应 M3 Token）──
        public static Color ControlFill => IsFluent ? FluentControlFill : SurfaceContainerHigh;
        public static Color ControlStroke => IsFluent ? FluentControlStroke : Outline;
        public static Color ControlStrongStroke => IsFluent ? FluentControlStrongStroke : OnSurfaceVariant;
        public static Color SubtleFill => FluentSubtleFill;
        public static Color ControlHighlight => FluentControlHighlight;

        public static Color Shadow
        {
            get
            {
                if (IsFluent)
                {
                    return FluentShadow;
                }
                // 深色 M3 完全靠 Surface 阶梯区分层级，仅保留极弱窗口投影。
                Color c = shadowCache.Get(CustomShadowHex, DefaultShadow);
                c.a = 0.18f;
                return c;
            }
        }

        public static Color ScrollbarTrack
        {
            get
            {
                if (IsFluent)
                {
                    return FluentScrollbarTrack;
                }
                Color c = scrollbarTrackCache.Get(CustomScrollbarTrackHex, DefaultScrollbarTrack);
                c.a = 0.25f;
                return c;
            }
        }

        public static Color ScrollbarThumb
        {
            get
            {
                if (IsFluent)
                {
                    return FluentScrollbarThumb;
                }
                Color c = scrollbarThumbCache.Get(CustomScrollbarThumbHex, DefaultScrollbarThumb);
                c.a = 0.65f;
                return c;
            }
        }

        public static Color ScrollbarThumbDragging
        {
            get
            {
                if (IsFluent)
                {
                    return FluentScrollbarThumbDragging;
                }
                Color c = scrollbarThumbDraggingCache.Get(CustomScrollbarThumbDraggingHex, DefaultScrollbarThumbDragging);
                c.a = 0.8f;
                return c;
            }
        }

        public static Color WithAlpha(Color color, float alpha)
        {
            color.a = alpha;
            return color;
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

        // ── Shape Scale（MD3：卡片 12 / 弹窗 16 / 按钮 8~10 紧凑圆角 / 输入 6；Fluent：窗口 8 / 卡片 8 / 按钮与输入 4）──
        public static float WindowCornerRadius => IsFluent ? 8f : 12f;
        public static float CardCornerRadius => IsFluent ? 8f : 12f;
        public static float DialogCornerRadius => IsFluent ? 8f : 16f;
        public static float InputCornerRadius => IsFluent ? 4f : 6f;
        public static float ControlCornerRadius => IsFluent ? 4f : 8f;
        public static float NavItemCornerRadius => IsFluent ? 4f : 12f;
        public static float ButtonCornerRadius(float height) => IsFluent ? 4f : (height <= 26f ? 8f : 10f);

        // ── 尺寸 ───────────────────────────────────────
        public const float HeaderCornerRadius = 10f;   // 物品组标题圆角
        public const float ActionCornerRadius = 8f;    // 操作项 hover 圆角

        public const float MenuWidth = 340f;           // 悬浮窗宽度
        public const float MaxMenuHeight = 560f;       // 悬浮窗最大高度（超出滚动）
        public const float Padding = 10f;              // 窗口内边距（上下左右均衡）

        public const float GroupHeaderHeight = 34f;    // 组标题行高
        public const float ItemRowHeight = 30f;        // 操作项行高
        public const float GroupGap = 6f;              // 组间距
        public const float ActionIndent = 12f;         // 操作项缩进（体现子菜单层级）
        public const float ScrollbarWidth = 5f;        // 自定义浅色滚动条宽度
    }
}

