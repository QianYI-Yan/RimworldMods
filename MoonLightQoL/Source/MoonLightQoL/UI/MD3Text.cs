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
            float radius = Theme.MD3Theme.ButtonCornerRadius(rect.height);
            float enabledT = animationId >= 0
                ? UiAnim.State(animationId + enabledAnimOffset, enabled, 18f)
                : (enabled ? 1f : 0f);
            bool fluent = Theme.MD3Theme.IsFluent;
            Color baseColor;
            Color contentColor;
            Color textColor;
            if (fluent)
            {
                // WinUI 3 Standard Button：ControlFill + 1px 细描边 + 顶部 1px 微亮高光线。
                baseColor = Color.Lerp(Theme.MD3Theme.Surface, Theme.MD3Theme.ControlFill, enabledT);
                contentColor = Theme.MD3Theme.OnSurface;
                textColor = Color.Lerp(Theme.MD3Theme.DisabledText, Theme.MD3Theme.OnSurface, enabledT);
            }
            else
            {
                // MD3 Outlined Button：Surface 透明感底色 + 1px Outline 描边 + Primary 内容色。
                baseColor = Theme.MD3Theme.Surface;
                contentColor = Theme.MD3Theme.Primary;
                textColor = Color.Lerp(Theme.MD3Theme.DisabledText, Theme.MD3Theme.Primary, enabledT);
            }
            if (fluent)
            {
                MD3Widgets.DrawRoundedRectOutline(rect, Theme.MD3Theme.OutlineVariant, radius, 1f, baseColor);
            }
            else
            {
                Color outline = Theme.MD3Theme.WithAlpha(Theme.MD3Theme.Outline, Theme.MD3Theme.Outline.a * enabledT);
                MD3Widgets.DrawRoundedRectOutline(rect, outline, radius, 1f, baseColor);
            }
            bool hovered = enabled && Mouse.IsOver(rect);
            float hover = animationId >= 0
                ? UiAnim.State(animationId, hovered, 22f)
                : (hovered ? 1f : 0f);
            float pressed = animationId >= 0
                ? UiAnim.State(animationId + 60000, hovered && Input.GetMouseButton(0), 32f)
                : (hovered && Input.GetMouseButton(0) ? 1f : 0f);
            float stateAlpha = Mathf.Max(hover * 0.08f, pressed * 0.12f) * enabledT;
            if (stateAlpha > 0.005f && rect.width > 2f && rect.height > 2f)
            {
                Color stateColor = Theme.MD3Theme.WithAlpha(contentColor, contentColor.a * stateAlpha);
                // 状态层内缩 1px，保留 1px 描边可见。
                MD3Widgets.DrawRoundedRect(rect.ContractedBy(1f), stateColor, Mathf.Max(0f, radius - 1f));
            }
            if (fluent)
            {
                MD3Widgets.DrawFluentTopHighlight(rect, radius);
            }
            DrawLabel(rect, label, textColor, TextAnchor.MiddleCenter, GameFont.Small);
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
