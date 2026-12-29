using System;
using System.Collections.Generic;
using UnityEngine;
using Verse;
using Verse.Sound;

namespace MoonLightQoL.UiKit.Core
{
    public sealed class UiMenuItem
    {
        public string Label;
        public string RightText;
        public Texture2D Icon;
        public bool Selected;
        public bool Enabled = true;
        public Action OnSelected;
    }

    /// <summary>
    /// 主题化下拉 / 浮动选单（零业务依赖），随当前 MD3 / Win10 Dark Token 绘制。
    /// 面板与底栏 Gizmo 共用；点击外部或按 Esc 关闭。
    /// </summary>
    public sealed class UiMenuWindow : Window
    {
        private const float ShadowInset = 5f;
        private const float ItemHorizontalPad = 10f;
        private const float ItemIconSize = 16f;
        private const float ItemTextLeftWithoutIcon = 12f;
        private const float ItemTextLeftWithIcon = 34f;

        private readonly List<UiMenuItem> items;
        private readonly float menuWidth;
        private readonly Vector2 anchorUiPosition;
        private readonly int animId;
        private readonly List<Rect> itemRects = new List<Rect>();
        private static int nextScrollbarId = 873000;
        private readonly int scrollbarId;
        private float menuHeight;
        private bool needsScroll;
        private Vector2 scrollPosition;
        private bool closing;
        private bool completed;
        private bool selectedInvoked;

        public UiMenuWindow(IList<UiMenuItem> items, Vector2 anchorUiPosition, float width = 252f)
        {
            this.items = items != null ? new List<UiMenuItem>(items) : new List<UiMenuItem>();
            this.anchorUiPosition = anchorUiPosition;
            menuWidth = Mathf.Max(150f, width);
            int positiveHash = GetHashCode() & 0x7FFFFFFF;
            animId = 880000 + (positiveHash % 4000) * 2;
            scrollbarId = nextScrollbarId++;
            if (nextScrollbarId > 882000)
            {
                nextScrollbarId = 873000;
            }
            UiAnim.SetFloat(animId, 0f);
            layer = WindowLayer.Super;
            forcePause = false;
            absorbInputAroundWindow = false;
            preventCameraMotion = false;
            doWindowBackground = false;
            drawShadow = false;
            doCloseX = false;
            closeOnAccept = false;
            closeOnCancel = false;
            closeOnClickedOutside = true;
            onlyOneOfTypeAllowed = false;
            draggable = false;
            resizeable = false;
        }

        protected override float Margin => 0f;

        public override Vector2 InitialSize
        {
            get
            {
                UiThemeTokens tokens = UiTheme.Tokens;
                float itemHeight = tokens != null ? tokens.MenuItemHeight : 30f;
                float paddingY = tokens != null ? tokens.MenuPaddingY : 4f;
                float contentHeight = paddingY * 2f;
                for (int i = 0; i < items.Count; i++)
                {
                    contentHeight += itemHeight;
                    if (i < items.Count - 1)
                    {
                        contentHeight += 1f;
                    }
                }
                contentHeight = Mathf.Max(itemHeight + paddingY * 2f, contentHeight);
                float maxHeight = Mathf.Max(120f, Verse.UI.screenHeight * 0.78f);
                needsScroll = contentHeight > maxHeight + 0.5f;
                menuHeight = Mathf.Min(contentHeight, maxHeight);
                return new Vector2(menuWidth + ShadowInset * 2f, menuHeight + ShadowInset * 2f);
            }
        }

        protected override void SetInitialSizeAndPosition()
        {
            Vector2 size = InitialSize;
            float x = anchorUiPosition.x;
            float y = anchorUiPosition.y;
            if (x + size.x > Verse.UI.screenWidth - 4f)
            {
                x = Verse.UI.screenWidth - size.x - 4f;
            }
            if (y + size.y > Verse.UI.screenHeight - 4f)
            {
                y = Verse.UI.screenHeight - size.y - 4f;
            }
            if (x < 4f)
            {
                x = 4f;
            }
            if (y < 4f)
            {
                y = 4f;
            }
            windowRect = new Rect(Mathf.Round(x), Mathf.Round(y), size.x, size.y);
        }

        public override void DoWindowContents(Rect inRect)
        {
            if (completed)
            {
                return;
            }
            float openT = UiAnim.Float(animId, closing ? 0f : 1f, closing ? 26f : 20f);
            if (closing && openT <= 0.02f)
            {
                CompleteClose();
                return;
            }
            UiThemeTokens tokens = UiTheme.Tokens;
            float eased = UiAnim.EaseOutCubic(Mathf.Clamp01(openT));
            float previousAlpha = UiTheme.GlobalAlpha;
            UiTheme.GlobalAlpha = previousAlpha * eased;
            try
            {
                float offsetY = (1f - eased) * -4f;
                Rect panel = new Rect(
                    inRect.x + ShadowInset,
                    inRect.y + ShadowInset + offsetY,
                    Mathf.Max(1f, inRect.width - ShadowInset * 2f),
                    Mathf.Max(1f, inRect.height - ShadowInset * 2f));
                Color shadow = tokens.MenuShadow;
                UiDrawPrimitives.DrawRoundedRect(
                    new Rect(panel.x, panel.y + 3f, panel.width, panel.height),
                    shadow,
                    tokens.MenuCornerRadius);
                if (tokens.MenuBorderThickness > 0.01f && tokens.MenuBorder.a > 0.004f)
                {
                    UiDrawPrimitives.DrawRoundedRectOutline(
                        panel,
                        tokens.MenuBorder,
                        tokens.MenuCornerRadius,
                        tokens.MenuBorderThickness,
                        tokens.MenuBackground);
                }
                else
                {
                    UiDrawPrimitives.DrawRoundedRect(panel, tokens.MenuBackground, tokens.MenuCornerRadius);
                }

                float itemHeight = tokens.MenuItemHeight;
                float paddingY = tokens.MenuPaddingY;
                float itemsHeight = items.Count > 0 ? items.Count * itemHeight + (items.Count - 1) * 1f : 0f;
                if (needsScroll)
                {
                    Rect viewRect = new Rect(panel.x + 2f, panel.y + paddingY, Mathf.Max(4f, panel.width - 4f), Mathf.Max(4f, panel.height - paddingY * 2f));
                    float contentWidth = Mathf.Max(40f, viewRect.width - 10f);
                    float maxScroll = Mathf.Max(0f, itemsHeight - viewRect.height);
                    scrollPosition.x = 0f;
                    scrollPosition.y = Mathf.Clamp(scrollPosition.y, 0f, maxScroll);
                    UiWidgets.BeginScrollView(viewRect, ref scrollPosition, new Rect(0f, 0f, contentWidth, itemsHeight), scrollbarId);
                    try
                    {
                        itemRects.Clear();
                        float y = 0f;
                        for (int i = 0; i < items.Count; i++)
                        {
                            itemRects.Add(new Rect(0f, y, contentWidth, itemHeight));
                            y += itemHeight + 1f;
                        }
                        for (int i = 0; i < items.Count; i++)
                        {
                            if (DrawMenuItem(tokens, itemRects[i], items[i], i))
                            {
                                return;
                            }
                        }
                    }
                    finally
                    {
                        UiWidgets.EndScrollView(viewRect, ref scrollPosition, itemsHeight, scrollbarId, 4f);
                    }
                }
                else
                {
                    itemRects.Clear();
                    float y = panel.y + paddingY;
                    for (int i = 0; i < items.Count; i++)
                    {
                        itemRects.Add(new Rect(panel.x + 2f, y, Mathf.Max(4f, panel.width - 4f), itemHeight));
                        y += itemHeight + 1f;
                    }
                    for (int i = 0; i < items.Count; i++)
                    {
                        if (DrawMenuItem(tokens, itemRects[i], items[i], i))
                        {
                            return;
                        }
                    }
                }
            }
            finally
            {
                UiTheme.GlobalAlpha = previousAlpha;
            }
        }

        private bool DrawMenuItem(UiThemeTokens tokens, Rect itemRect, UiMenuItem item, int index)
        {
            if (item == null)
            {
                return false;
            }
            bool hovered = item.Enabled && !closing && Mouse.IsOver(itemRect);
            float hover = UiAnim.State(animId + 2 + index * 2, hovered, 24f);
            if (item.Selected && item.Enabled)
            {
                Color selectedFill = tokens.SecondaryContainer;
                selectedFill.a = Mathf.Max(selectedFill.a, 0.72f);
                float radius = Mathf.Max(0f, tokens.MenuCornerRadius - 2f);
                UiDrawPrimitives.DrawRoundedRect(itemRect, selectedFill, radius);
            }
            if (hover > 0.005f)
            {
                Color hoverFill = tokens.MenuHoverFill;
                hoverFill.a *= hover;
                float radius = Mathf.Max(0f, tokens.MenuCornerRadius - 2f);
                UiDrawPrimitives.DrawRoundedRect(itemRect, hoverFill, radius);
            }
            Color textColor = !item.Enabled
                ? tokens.MenuDisabledText
                : item.Selected
                    ? tokens.Primary
                    : Color.Lerp(tokens.MenuText, tokens.MenuHoverText, hover);
            float left = itemRect.x + (item.Icon != null ? ItemTextLeftWithIcon : ItemTextLeftWithoutIcon);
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
                    Mathf.Round(itemRect.x + 5f),
                    Mathf.Round(itemRect.y + 7f),
                    3f,
                    Mathf.Max(4f, itemRect.height - 14f));
                UiDrawPrimitives.DrawRoundedRect(marker, tokens.Primary, 1.5f);
            }
            float rightReserve = string.IsNullOrEmpty(item.RightText) ? 10f : 70f;
            UiText.DrawLabel(
                new Rect(left, itemRect.y, Mathf.Max(20f, itemRect.width - (left - itemRect.x) - rightReserve), itemRect.height),
                item.Label ?? string.Empty,
                textColor,
                TextAnchor.MiddleLeft,
                GameFont.Small);
            if (!string.IsNullOrEmpty(item.RightText))
            {
                UiText.DrawLabel(
                    new Rect(itemRect.xMax - 64f, itemRect.y, 56f, itemRect.height),
                    item.RightText,
                    UiAnim.WithAlphaMul(textColor, 0.7f),
                    TextAnchor.MiddleRight,
                    GameFont.Tiny);
            }
            if (hovered)
            {
                if (Widgets.ButtonInvisible(itemRect))
                {
                    Choose(item);
                    return true;
                }
            }
            else if (item.Enabled && !closing && Event.current != null && Event.current.type == EventType.MouseDown && Event.current.button == 0 && itemRect.Contains(Event.current.mousePosition))
            {
                Choose(item);
                return true;
            }
            return false;
        }

        private void Choose(UiMenuItem item)
        {
            if (closing || completed || selectedInvoked)
            {
                return;
            }
            selectedInvoked = true;
            closing = true;
            Event.current?.Use();
            item.OnSelected?.Invoke();
        }

        public override void OnCancelKeyPressed()
        {
            if (!closing)
            {
                closing = true;
                Event.current?.Use();
            }
        }

        public override void WindowUpdate()
        {
            base.WindowUpdate();
            if (closing && UiAnim.Float(animId, 0f, 26f) <= 0.02f)
            {
                CompleteClose();
            }
        }

        private void CompleteClose()
        {
            if (completed)
            {
                return;
            }
            completed = true;
            if (!selectedInvoked)
            {
                DefDatabase<SoundDef>.GetNamedSilentFail("FloatMenu_Cancel")?.PlayOneShotOnCamera();
            }
            Close();
        }

        public override void PreClose()
        {
            if (!completed && !closing)
            {
                closing = true;
            }
            base.PreClose();
        }
    }
}
