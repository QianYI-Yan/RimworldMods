using UnityEngine;
using Verse;

namespace MoonLightQoL.UiKit.Core
{
    /// <summary>
    /// 主题化自绘 Tooltip：延迟顶层渲染，替代 RimWorld 原版黑灰提示框。
    /// 每帧调用 BeginFrame() → 各控件 Register(rect, text) → 末尾 DrawOverlay(bounds)。
    /// </summary>
    public static class UiTooltip
    {
        private const float HoverDelay = 0.25f;
        private const int FadeAnimId = 950000;

        private static bool frameHasHover;
        private static float frameArea;
        private static string frameText;
        private static Rect frameRect;

        private static bool hasTarget;
        private static string targetText;
        private static Rect targetRect;
        private static float hoverStartTime;

        private static string displayText = string.Empty;

        public static void BeginFrame()
        {
            frameHasHover = false;
            frameArea = float.PositiveInfinity;
            frameText = null;
            frameRect = default;
        }

        public static void Register(Rect rect, string text)
        {
            if (string.IsNullOrEmpty(text) || rect.width <= 0.5f || rect.height <= 0.5f)
            {
                return;
            }
            if (!Mouse.IsOver(rect))
            {
                return;
            }
            float area = rect.width * rect.height;
            if (frameHasHover && area > frameArea + 0.01f)
            {
                return;
            }
            // 最小面积 / 最内层优先：面积更小或相等的后注册控件替换外层卡片提示。
            frameHasHover = true;
            frameArea = area;
            frameText = text;
            frameRect = rect;
        }

        public static void EndFrame(Rect bounds)
        {
            DrawOverlay(bounds);
        }

        public static void DrawOverlay(Rect bounds)
        {
            if (Event.current == null)
            {
                return;
            }

            if (frameHasHover)
            {
                bool sameTarget = hasTarget
                    && string.Equals(targetText, frameText, System.StringComparison.Ordinal)
                    && Mathf.Abs(targetRect.x - frameRect.x) < 0.5f
                    && Mathf.Abs(targetRect.y - frameRect.y) < 0.5f
                    && Mathf.Abs(targetRect.width - frameRect.width) < 0.5f
                    && Mathf.Abs(targetRect.height - frameRect.height) < 0.5f;
                if (!sameTarget)
                {
                    targetText = frameText;
                    targetRect = frameRect;
                    hoverStartTime = Time.unscaledTime;
                }
                hasTarget = true;
                displayText = frameText;
            }
            else
            {
                hasTarget = false;
            }

            bool ready = hasTarget && (Time.unscaledTime - hoverStartTime) >= HoverDelay;
            float shownAlpha = UiAnim.State(FadeAnimId, ready, ready ? 16f : 26f);
            if (shownAlpha <= 0.005f)
            {
                if (!hasTarget && shownAlpha <= 0.005f)
                {
                    displayText = string.Empty;
                }
                return;
            }
            if (string.IsNullOrEmpty(displayText) || !UiAnim.IsRepaint)
            {
                return;
            }

            UiThemeTokens T = UiTheme.Tokens;
            float padding = Mathf.Max(4f, T.TooltipPadding);
            float maxTextWidth = Mathf.Max(80f, T.TooltipMaxWidth - padding * 2f);
            float naturalWidth = MeasureNaturalWidth(displayText, maxTextWidth, GameFont.Small);
            float textWidth = Mathf.Clamp(naturalWidth, 40f, maxTextWidth);
            float textHeight = UiText.CalcWrappedHeight(displayText, textWidth, GameFont.Small);

            float tipWidth = textWidth + padding * 2f;
            float tipHeight = textHeight + padding * 2f;
            float maxAllowedWidth = Mathf.Max(80f, bounds.width - 8f);
            if (tipWidth > maxAllowedWidth)
            {
                tipWidth = maxAllowedWidth;
                textWidth = Mathf.Max(40f, tipWidth - padding * 2f);
                textHeight = UiText.CalcWrappedHeight(displayText, textWidth, GameFont.Small);
                tipHeight = textHeight + padding * 2f;
            }
            string tipText = displayText;
            float maxTipHeight = Mathf.Max(120f, Mathf.Min(bounds.height - 8f, Verse.UI.screenHeight - 24f));
            if (tipHeight > maxTipHeight)
            {
                tipHeight = maxTipHeight;
                textHeight = Mathf.Max(1f, tipHeight - padding * 2f);
                float lineHeight = Mathf.Max(1f, Text.LineHeightOf(GameFont.Small));
                int maxLines = Mathf.Max(1, Mathf.FloorToInt((textHeight + 0.01f) / lineHeight));
                tipText = UiText.ClampToLines(displayText, textWidth, GameFont.Small, maxLines);
                textHeight = Mathf.Min(textHeight, UiText.CalcWrappedHeight(tipText, textWidth, GameFont.Small));
                tipHeight = textHeight + padding * 2f;
            }

            Vector2 mouse = Event.current.mousePosition;
            float x = mouse.x + 14f;
            float y = mouse.y + 18f;
            if (x + tipWidth > bounds.xMax - 4f)
            {
                x = mouse.x - 14f - tipWidth;
            }
            if (y + tipHeight > bounds.yMax - 4f)
            {
                y = mouse.y - 12f - tipHeight;
            }
            x = Mathf.Clamp(x, bounds.x + 4f, Mathf.Max(bounds.x + 4f, bounds.xMax - tipWidth - 4f));
            y = Mathf.Clamp(y, bounds.y + 4f, Mathf.Max(bounds.y + 4f, bounds.yMax - tipHeight - 4f));
            Rect tipRect = new Rect(Mathf.Round(x), Mathf.Round(y), tipWidth, tipHeight);

            float cornerRadius = T.TooltipCornerRadius;
            Color shadow = T.TooltipShadow;
            shadow.a *= shownAlpha;
            if (shadow.a > 0.004f)
            {
                UiDrawPrimitives.DrawRoundedRect(
                    new Rect(tipRect.x, tipRect.y + 2f, tipRect.width, tipRect.height),
                    shadow,
                    cornerRadius);
            }

            Color background = T.TooltipBackground;
            background.a *= shownAlpha;
            if (T.TooltipBorderThickness > 0.01f && T.TooltipBorder.a > 0.004f)
            {
                Color border = T.TooltipBorder;
                border.a *= shownAlpha;
                UiDrawPrimitives.DrawRoundedRectOutline(tipRect, border, cornerRadius, T.TooltipBorderThickness, background);
            }
            else
            {
                UiDrawPrimitives.DrawRoundedRect(tipRect, background, cornerRadius);
            }

            Color textColor = T.TooltipText;
            textColor.a *= shownAlpha;
            UiText.DrawLabel(
                new Rect(tipRect.x + padding, tipRect.y + padding, textWidth, textHeight),
                tipText,
                textColor,
                TextAnchor.UpperLeft,
                GameFont.Small,
                wrap: true);
        }

        private static float MeasureNaturalWidth(string text, float maxWidth, GameFont font)
        {
            if (string.IsNullOrEmpty(text))
            {
                return 0f;
            }
            GameFont oldFont = Text.Font;
            Text.Font = font;
            float width = 0f;
            string[] lines = text.Split('\n');
            for (int i = 0; i < lines.Length; i++)
            {
                string line = lines[i].TrimEnd('\r');
                if (line.Length == 0)
                {
                    continue;
                }
                width = Mathf.Max(width, Text.CalcSize(line).x);
            }
            Text.Font = oldFont;
            return Mathf.Min(maxWidth, width);
        }
    }
}
