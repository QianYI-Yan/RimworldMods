using System.Collections.Generic;
using UnityEngine;
using Verse;

namespace MoonLightQoL.UiKit.Core
{
    /// <summary>
    /// 分级文本 / 布局辅助（3 级字重规范）：
    ///   大标题 / 关键数字  = GameFont.Medium（页面主标题、指标数字、弹窗标题）
    ///   常规主文本          = GameFont.Small（卡片/分组标题、控件标签、按钮文字、输入框内容）
    ///   次要说明 / 辅助信息 = GameFont.Tiny + OnSurfaceVariant（页面摘要、控件说明、角标、命中数、空态）
    /// </summary>
    public static class UiText
    {
        private static readonly Dictionary<(string Text, int Width, int Lines, int Font), string> clampedTextCache =
            new Dictionary<(string, int, int, int), string>();

        // ── 按钮转发（实际绘制在风格渲染器）──────────────
        public static bool DrawButton(Rect rect, string label, bool emphasized, bool enabled = true, int animationId = -1)
        {
            return UiWidgets.Button(rect, label, emphasized, animationId, enabled);
        }

        public static bool DrawMiniButton(Rect rect, string label, bool enabled, int animationId = -1)
        {
            return UiWidgets.MiniButton(rect, label, enabled, animationId);
        }

        // ── 3 级字重辅助 ─────────────────────────────────
        /// <summary>页面主标题：Medium + OnSurface。</summary>
        public static void DrawPageTitle(Rect rect, string text)
        {
            DrawLabel(rect, text, UiTheme.OnSurface, TextAnchor.MiddleLeft, GameFont.Medium);
        }

        /// <summary>卡片 / 分组 / 区块标题：Small + 指定颜色（默认 OnSurface）。</summary>
        public static void DrawSectionTitle(Rect rect, string text, TextAnchor anchor = TextAnchor.MiddleLeft)
        {
            DrawSectionTitle(rect, text, UiTheme.OnSurface, anchor);
        }

        /// <summary>卡片 / 分组 / 区块标题：Small + 指定颜色。</summary>
        public static void DrawSectionTitle(Rect rect, string text, Color color, TextAnchor anchor = TextAnchor.MiddleLeft)
        {
            DrawLabel(rect, text, color, anchor, GameFont.Small);
        }

        /// <summary>常规主文本：Small + 指定颜色。</summary>
        public static void DrawBody(Rect rect, string text, Color color, TextAnchor anchor = TextAnchor.MiddleLeft, bool wrap = false)
        {
            DrawLabel(rect, text, color, anchor, GameFont.Small, wrap);
        }

        /// <summary>次要说明：Tiny + 指定颜色。</summary>
        public static void DrawCaption(Rect rect, string text, Color color, TextAnchor anchor = TextAnchor.UpperLeft, bool wrap = false)
        {
            DrawLabel(rect, text, color, anchor, GameFont.Tiny, wrap);
        }

        /// <summary>次要说明（自动换行，OnSurfaceVariant + Tiny），返回占用高度。</summary>
        public static float DrawWrappedCaption(float x, float y, float width, string text)
        {
            float height = CalcCaptionHeight(text, width);
            DrawLabel(new Rect(x, y, width, height), text, UiTheme.OnSurfaceVariant, TextAnchor.UpperLeft, GameFont.Tiny, wrap: true);
            return height;
        }

        public static void DrawWrappedCaption(Rect rect, string text)
        {
            DrawLabel(rect, text, UiTheme.OnSurfaceVariant, TextAnchor.UpperLeft, GameFont.Tiny, wrap: true);
        }

        public static float CalcCaptionHeight(string text, float width)
        {
            return CalcWrappedHeight(text, width, GameFont.Tiny);
        }

        /// <summary>
        /// 限制为最多 maxLines 行的次要说明（Tiny + OnSurfaceVariant，超长截断并追加 "..."）。
        /// rect.height 应由调用方按 min(完整高度, LineHeightOf(Tiny) * maxLines) 提供。
        /// </summary>
        public static void DrawClampedCaption(Rect rect, string text, int maxLines)
        {
            if (string.IsNullOrEmpty(text) || rect.width <= 1f || rect.height <= 1f)
            {
                return;
            }
            string clamped = ClampToLines(text, rect.width, GameFont.Tiny, maxLines);
            DrawLabel(rect, clamped, UiTheme.OnSurfaceVariant, TextAnchor.UpperLeft, GameFont.Tiny, wrap: true);
        }

        /// <summary>把文本按宽度与行数上限截断（末尾追加 "..."），结果带缓存。</summary>
        public static string ClampToLines(string text, float width, GameFont font, int maxLines)
        {
            if (string.IsNullOrEmpty(text) || maxLines <= 0)
            {
                return string.Empty;
            }
            int widthBucket = Mathf.Max(1, Mathf.FloorToInt(width));
            GameFont effectiveFont = font;
            GameFont prev = Text.Font;
            try
            {
                Text.Font = font;
                effectiveFont = Text.Font;
            }
            finally
            {
                Text.Font = prev;
            }
            var key = (text, widthBucket, maxLines, (int)effectiveFont);
            if (clampedTextCache.TryGetValue(key, out string cached))
            {
                return cached;
            }
            string clamped = ComputeClampedText(text, widthBucket, font, maxLines);
            if (clampedTextCache.Count >= 1024)
            {
                clampedTextCache.Clear();
            }
            clampedTextCache[key] = clamped;
            return clamped;
        }

        private static string ComputeClampedText(string text, float width, GameFont font, int maxLines)
        {
            GameFont oldFont = Text.Font;
            TextAnchor oldAnchor = Text.Anchor;
            bool oldWrap = Text.WordWrap;
            try
            {
                Text.Font = font;
                Text.Anchor = TextAnchor.UpperLeft;
                Text.WordWrap = true;
                // 简体中文禁用 Tiny 时 Text.Font 会回退 Small；必须使用当前生效的 Text.LineHeight。
                float maxHeight = Text.LineHeight * maxLines + 0.5f;
                if (Text.CalcHeight(text, width) <= maxHeight)
                {
                    return text;
                }
                int lo = 0;
                int hi = text.Length;
                string best = "...";
                while (lo <= hi)
                {
                    int mid = lo + (hi - lo) / 2;
                    string candidate = text.Substring(0, mid).TrimEnd() + "...";
                    if (Text.CalcHeight(candidate, width) <= maxHeight)
                    {
                        best = candidate;
                        lo = mid + 1;
                    }
                    else
                    {
                        hi = mid - 1;
                    }
                }
                return best;
            }
            finally
            {
                Text.Font = oldFont;
                Text.Anchor = oldAnchor;
                Text.WordWrap = oldWrap;
            }
        }

        // ── 通用标签 / 换行布局辅助 ───────────────────────
        public static void DrawLabelVerticallyCentered(Rect rect, string text, Color color, TextAnchor anchor, GameFont font)
        {
            DrawLabel(rect, text, color, anchor, font);
        }

        public static void DrawLabel(Rect rect, string text, Color color, TextAnchor anchor, GameFont font, bool wrap = false)
        {
            Color oldColor = GUI.color;
            GameFont oldFont = Text.Font;
            TextAnchor oldAnchor = Text.Anchor;
            bool oldWrap = Text.WordWrap;
            try
            {
                GUI.color = UiTheme.ApplyAlpha(color);
                Text.Font = font;
                Text.Anchor = anchor;
                Text.WordWrap = wrap;
                Widgets.Label(rect, text);
            }
            finally
            {
                GUI.color = oldColor;
                Text.Font = oldFont;
                Text.Anchor = oldAnchor;
                Text.WordWrap = oldWrap;
            }
        }

        public static void DrawLabelEllipsized(Rect rect, string text, Color color, TextAnchor anchor, GameFont font)
        {
            if (rect.width <= 1f || string.IsNullOrEmpty(text))
            {
                return;
            }
            GameFont oldFont = Text.Font;
            string truncated;
            try
            {
                Text.Font = font;
                truncated = text.Truncate(rect.width);
            }
            finally
            {
                Text.Font = oldFont;
            }
            DrawLabel(rect, truncated, color, anchor, font);
        }

        public static float DrawWrappedText(float x, float y, float width, string text, Color color, GameFont font)
        {
            float height = CalcWrappedHeight(text, width, font);
            DrawWrappedText(new Rect(x, y, width, height), text, color, font);
            return height;
        }

        public static void DrawWrappedText(Rect rect, string text, Color color, GameFont font)
        {
            DrawLabel(rect, text, color, TextAnchor.UpperLeft, font, true);
        }

        public static float CalcWrappedHeight(string text, float width)
        {
            return CalcWrappedHeight(text, width, GameFont.Small);
        }

        public static float CalcWrappedHeight(string text, float width, GameFont font)
        {
            if (string.IsNullOrEmpty(text))
            {
                return 0f;
            }
            GameFont oldFont = Text.Font;
            TextAnchor oldAnchor = Text.Anchor;
            bool oldWrap = Text.WordWrap;
            try
            {
                Text.Font = font;
                Text.Anchor = TextAnchor.UpperLeft;
                Text.WordWrap = true;
                float minHeight = Text.LineHeight;
                float height = Text.CalcHeight(text, Mathf.Max(10f, width));
                return Mathf.Max(minHeight, height);
            }
            finally
            {
                Text.Font = oldFont;
                Text.Anchor = oldAnchor;
                Text.WordWrap = oldWrap;
            }
        }

        public static Vector2 CalcSize(string text, GameFont font)
        {
            GameFont oldFont = Text.Font;
            try
            {
                Text.Font = font;
                return Text.CalcSize(text ?? string.Empty);
            }
            finally
            {
                Text.Font = oldFont;
            }
        }

        public static float MeasureTextWidth(string text, GameFont font)
        {
            return CalcSize(text, font).x;
        }
    }
}
