using UnityEngine;
using Verse;

namespace MoonLightQoL.UiKit.Core
{
    /// <summary>UiKit 菜单视觉原语（零业务依赖）：浮层面板、分割线与菜单项共享绘制。</summary>
    public static class UiMenuVisuals
    {
        private const float ItemHorizontalPad = 10f;
        private const float ItemIconSize = 16f;
        private const float ItemTextLeftWithoutIcon = 12f;
        private const float ItemTextLeftWithIcon = 34f;
        private const float MarkerLeft = 5f;
        private const float MarkerWidth = 3f;
        private const float MarkerVerticalInset = 7f;

        public static float ItemHeight => UiTheme.Tokens != null ? UiTheme.Tokens.MenuItemHeight : 30f;

        public static void DrawPanelSurface(Rect panelRect)
        {
            UiThemeTokens tokens = UiTheme.Tokens;
            Color shadow = tokens.MenuShadow;
            UiDrawPrimitives.DrawRoundedRect(
                new Rect(panelRect.x, panelRect.y + 3f, panelRect.width, panelRect.height),
                shadow,
                tokens.MenuCornerRadius);
            if (tokens.MenuBorderThickness > 0.01f && tokens.MenuBorder.a > 0.004f)
            {
                UiDrawPrimitives.DrawRoundedRectOutline(
                    panelRect,
                    tokens.MenuBorder,
                    tokens.MenuCornerRadius,
                    tokens.MenuBorderThickness,
                    tokens.MenuBackground);
            }
            else
            {
                UiDrawPrimitives.DrawRoundedRect(panelRect, tokens.MenuBackground, tokens.MenuCornerRadius);
            }
        }

        public static void DrawSeparator(Rect panelRect, ref float y)
        {
            UiThemeTokens tokens = UiTheme.Tokens;
            float sepHeight = tokens.MenuSeparatorHeight;
            Rect separator = new Rect(
                Mathf.Round(panelRect.x + 12f),
                Mathf.Round(y + sepHeight * 0.5f),
                Mathf.Max(1f, Mathf.Round(panelRect.width - 24f)),
                1f);
            UiDrawPrimitives.DrawRoundedRect(separator, tokens.MenuSeparator, 0f);
            y += sepHeight;
        }

        public static float ComputeContentHeight(int itemCount, float separatorExtra = 0f)
        {
            UiThemeTokens tokens = UiTheme.Tokens;
            float itemHeight = tokens != null ? tokens.MenuItemHeight : 30f;
            float paddingY = tokens != null ? tokens.MenuPaddingY : 4f;
            float height = paddingY * 2f + Mathf.Max(0, itemCount) * itemHeight;
            if (itemCount > 1)
            {
                height += itemCount - 1;
            }
            height += Mathf.Max(0f, separatorExtra);
            return Mathf.Max(itemHeight + paddingY * 2f, height);
        }

        public static void DrawMenuItem(Rect itemRect, UiMenuItem item, float hover, float pressed)
        {
            if (item == null)
            {
                return;
            }
            UiThemeTokens tokens = UiTheme.Tokens;
            float radius = Mathf.Max(0f, tokens.MenuCornerRadius - 2f);
            if (item.Selected && item.Enabled)
            {
                Color selectedFill = tokens.SecondaryContainer;
                selectedFill.a = Mathf.Max(selectedFill.a, 0.72f);
                UiDrawPrimitives.DrawRoundedRect(itemRect, selectedFill, radius);
            }
            float strength = Mathf.Max(hover, pressed);
            if (strength > 0.005f)
            {
                Color hoverFill = tokens.MenuHoverFill;
                if (pressed > 0.005f)
                {
                    hoverFill = Color.Lerp(hoverFill, Color.black, pressed * 0.18f);
                }
                hoverFill.a *= strength;
                UiDrawPrimitives.DrawRoundedRect(itemRect, hoverFill, radius);
            }
            Color textColor = !item.Enabled
                ? tokens.MenuDisabledText
                : item.Selected
                    ? Color.Lerp(tokens.Primary, tokens.MenuHoverText, hover)
                    : Color.Lerp(tokens.MenuText, tokens.MenuHoverText, hover);
            bool reserveIcon = item.Icon != null || item.ReserveIconSpace;
            float left = itemRect.x + (reserveIcon ? ItemTextLeftWithIcon : ItemTextLeftWithoutIcon);
            if (item.Icon != null)
            {
                Rect iconRect = new Rect(
                    Mathf.Round(itemRect.x + ItemHorizontalPad),
                    Mathf.Round(itemRect.center.y - ItemIconSize * 0.5f),
                    ItemIconSize,
                    ItemIconSize);
                UiDrawPrimitives.DrawGlyph(iconRect, item.Icon, textColor);
            }
            if (item.Selected)
            {
                Rect marker = new Rect(
                    Mathf.Round(itemRect.x + MarkerLeft),
                    Mathf.Round(itemRect.y + MarkerVerticalInset),
                    MarkerWidth,
                    Mathf.Max(4f, itemRect.height - MarkerVerticalInset * 2f));
                Color markerColor = Color.Lerp(tokens.Primary, tokens.MenuHoverText, hover);
                UiDrawPrimitives.DrawRoundedRect(marker, markerColor, Mathf.Min(1.5f, tokens.MenuCornerRadius));
            }
            bool hasRight = !string.IsNullOrEmpty(item.RightText);
            float rightReserve = hasRight ? Mathf.Max(24f, item.RightReserve) : 10f;
            UiText.DrawLabelEllipsized(
                new Rect(left, itemRect.y, Mathf.Max(20f, itemRect.width - (left - itemRect.x) - rightReserve), itemRect.height),
                item.Label ?? string.Empty,
                textColor,
                TextAnchor.MiddleLeft,
                GameFont.Small);
            if (hasRight)
            {
                float rightWidth = Mathf.Max(24f, item.RightTextWidth > 0f ? item.RightTextWidth : rightReserve - 14f);
                UiText.DrawLabel(
                    new Rect(itemRect.xMax - 10f - rightWidth, itemRect.y, rightWidth, itemRect.height),
                    item.RightText,
                    UiAnim.WithAlphaMul(textColor, 0.72f),
                    TextAnchor.MiddleRight,
                    item.RightFont);
            }
        }
    }
}
