using UnityEngine;
using Verse;

namespace MoonLightQoL.UI
{
    /// <summary>可复用的 MD3 文本 / 布局辅助方法，供面板、页面与对话框共享。</summary>
    public static class MD3Text
    {
        public static bool DrawButton(Rect rect, string label, bool emphasized, bool enabled = true, int animationId = -1)
        {
            return MD3Widgets.MD3Button(rect, label, emphasized, animationId, enabled);
        }

        public static bool DrawMiniButton(Rect rect, string label, bool enabled, int animationId = -1)
        {
            const int enabledAnimOffset = 50000;
            float enabledT = animationId >= 0
                ? UiAnim.State(animationId + enabledAnimOffset, enabled, 18f)
                : (enabled ? 1f : 0f);
            MD3Widgets.DrawRoundedRect(rect, Color.Lerp(Theme.MD3Theme.SurfaceContainer, Theme.MD3Theme.SurfaceContainerHigh, enabledT), 6f);
            float hover = animationId >= 0
                ? UiAnim.State(animationId, enabled && Mouse.IsOver(rect), 22f)
                : (enabled && Mouse.IsOver(rect) ? 1f : 0f);
            float hoverAlpha = hover * enabledT;
            if (hoverAlpha > 0.005f)
            {
                MD3Widgets.DrawRoundedRect(rect, UiAnim.WithAlphaMul(Theme.MD3Theme.HoverStateLayer, hoverAlpha), 6f);
            }
            DrawLabel(
                rect,
                label,
                Color.Lerp(Theme.MD3Theme.DisabledText, Theme.MD3Theme.OnSurface, enabledT),
                TextAnchor.MiddleCenter,
                GameFont.Small);
            return enabled && Widgets.ButtonInvisible(rect);
        }

        public static void DrawPageTitle(Rect rect, string text)
        {
            DrawLabel(rect, text, Theme.MD3Theme.OnSurface, TextAnchor.MiddleLeft, GameFont.Medium);
        }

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
            GUI.color = color;
            Text.Font = font;
            Text.Anchor = anchor;
            Text.WordWrap = wrap;
            Widgets.Label(rect, text);
            GUI.color = oldColor;
            Text.Font = oldFont;
            Text.Anchor = oldAnchor;
            Text.WordWrap = oldWrap;
        }

        public static void DrawLabelEllipsized(Rect rect, string text, Color color, TextAnchor anchor, GameFont font)
        {
            if (rect.width <= 1f || string.IsNullOrEmpty(text))
            {
                return;
            }
            GameFont oldFont = Text.Font;
            Text.Font = font;
            string truncated = text.Truncate(rect.width);
            Text.Font = oldFont;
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
            float minHeight = Text.LineHeightOf(font);
            GameFont oldFont = Text.Font;
            TextAnchor oldAnchor = Text.Anchor;
            bool oldWrap = Text.WordWrap;
            Text.Font = font;
            Text.Anchor = TextAnchor.UpperLeft;
            Text.WordWrap = true;
            float height = Text.CalcHeight(text, Mathf.Max(10f, width));
            Text.Font = oldFont;
            Text.Anchor = oldAnchor;
            Text.WordWrap = oldWrap;
            return Mathf.Max(minHeight, height);
        }
    }
}
