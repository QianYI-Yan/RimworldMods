using UnityEngine;
using Verse;

namespace MoonLightQoL.UiKit.Core
{
    /// <summary>通用 Master-Detail 分类导航列表（零业务依赖），支持连续滑动选中指示器与 Win10 全宽热区。</summary>
    public static class UiMasterDetailNav
    {
        public const float DefaultItemHeight = 40f;
        public const float DefaultGap = 4f;
        public const float DefaultPadding = 8f;

        private const int IndicatorAnimOffset = 0;
        private const int ItemAnimOffset = 4;
        private const float ScrollbarReserve = 14f;
        private static int activeDragNavAnimBase = -1;

        public static int DrawList(
            Rect rect,
            string[] labels,
            int selectedIndex,
            int animBase,
            ref Vector2 scrollPosition,
            int scrollbarId,
            float itemHeight = DefaultItemHeight,
            float gap = DefaultGap,
            float padding = DefaultPadding,
            string[] tooltips = null)
        {
            if (labels == null || labels.Length == 0)
            {
                return selectedIndex;
            }
            int count = labels.Length;
            selectedIndex = Mathf.Clamp(selectedIndex, 0, count - 1);
            Rect viewRect = rect.ContractedBy(1f);
            float contentWidth = Mathf.Max(1f, viewRect.width - ScrollbarReserve);
            float effectivePadding = UiTheme.CurrentStyle == UiStyleKind.Win10 ? 0f : padding;
            float contentHeight = effectivePadding * 2f + count * itemHeight + (count - 1) * gap;
            int result = selectedIndex;
            if (contentHeight > viewRect.height + 0.5f)
            {
                UiWidgets.BeginScrollView(viewRect, ref scrollPosition, new Rect(0f, 0f, contentWidth, contentHeight), scrollbarId);
                try
                {
                    result = DrawListContent(
                        new Rect(0f, 0f, contentWidth, contentHeight),
                        labels,
                        selectedIndex,
                        animBase,
                        0f,
                        contentWidth,
                        itemHeight,
                        gap,
                        effectivePadding,
                        tooltips);
                }
                finally
                {
                    UiWidgets.EndScrollView(viewRect, ref scrollPosition, contentHeight, scrollbarId, 8f);
                }
            }
            else
            {
                result = DrawListContent(
                    new Rect(viewRect.x, viewRect.y, viewRect.width, viewRect.height),
                    labels,
                    selectedIndex,
                    animBase,
                    viewRect.x,
                    viewRect.width,
                    itemHeight,
                    gap,
                    effectivePadding,
                    tooltips);
            }
            return result;
        }

        private static int DrawListContent(
            Rect area,
            string[] labels,
            int selectedIndex,
            int animBase,
            float containerX,
            float containerWidth,
            float itemHeight,
            float gap,
            float padding,
            string[] tooltips)
        {
            float x = area.x + padding;
            float width = Mathf.Max(40f, containerWidth - padding * 2f);
            float y = area.y + padding;
            int count = labels.Length;
            Rect[] itemRects = new Rect[count];
            Rect[] containerRects = new Rect[count];
            for (int i = 0; i < count; i++)
            {
                itemRects[i] = new Rect(x, y, width, itemHeight);
                containerRects[i] = new Rect(containerX, y, containerWidth, itemHeight);
                y += itemHeight + gap;
            }
            int clamped = Mathf.Clamp(selectedIndex, 0, count - 1);
            DrawSlidingIndicator(area, containerRects[clamped], itemRects[clamped], animBase);
            int result = clamped;
            for (int i = 0; i < count; i++)
            {
                string tip = tooltips != null && i < tooltips.Length ? tooltips[i] : null;
                DrawNavRow(itemRects[i], labels[i] ?? string.Empty, i, clamped, animBase, tip, ref result);
            }
            return result;
        }

        public static int DrawGrid(
            Rect rect,
            string[] labels,
            int selectedIndex,
            int columns,
            int animBase,
            float itemHeight = 34f,
            float gap = 8f,
            string[] tooltips = null)
        {
            if (labels == null || labels.Length == 0)
            {
                return selectedIndex;
            }
            int count = labels.Length;
            selectedIndex = Mathf.Clamp(selectedIndex, 0, count - 1);
            columns = Mathf.Max(1, Mathf.Min(columns, count));
            int rows = Mathf.Max(1, (count + columns - 1) / columns);
            float buttonWidth = Mathf.Max(70f, (rect.width - gap * (columns - 1)) / columns);
            Rect[] itemRects = new Rect[count];
            for (int i = 0; i < count; i++)
            {
                int row = i / columns;
                int col = i % columns;
                itemRects[i] = new Rect(
                    rect.x + col * (buttonWidth + gap),
                    rect.y + row * (itemHeight + gap),
                    buttonWidth,
                    itemHeight);
            }
            DrawSlidingIndicator(rect, itemRects[selectedIndex], itemRects[selectedIndex], animBase);
            int result = selectedIndex;
            for (int i = 0; i < count; i++)
            {
                string tip = tooltips != null && i < tooltips.Length ? tooltips[i] : null;
                DrawNavRow(itemRects[i], labels[i] ?? string.Empty, i, selectedIndex, animBase, tip, ref result);
            }
            return result;
        }

        private static void DrawSlidingIndicator(Rect originArea, Rect containerTarget, Rect itemTarget, int animBase)
        {
            float relX = UiAnim.Float(animBase + IndicatorAnimOffset, itemTarget.x - originArea.x, 18f);
            float relY = UiAnim.Float(animBase + IndicatorAnimOffset + 1, itemTarget.y - originArea.y, 18f);
            float width = UiAnim.Float(animBase + IndicatorAnimOffset + 2, itemTarget.width, 18f);
            float height = UiAnim.Float(animBase + IndicatorAnimOffset + 3, itemTarget.height, 18f);
            float x = originArea.x + relX;
            float y = originArea.y + relY;
            Rect animatedItem = new Rect(x, y, width, height);
            Rect animatedContainer = UiTheme.CurrentStyle == UiStyleKind.Win10
                ? new Rect(containerTarget.x, y, containerTarget.width, height)
                : animatedItem;
            UiWidgets.DrawMasterDetailNavIndicator(animatedContainer, animatedItem, 1f);
        }

        private static void DrawNavRow(
            Rect itemRect,
            string label,
            int index,
            int selectedIndex,
            int animBase,
            string tooltip,
            ref int result)
        {
            bool isSelected = index == selectedIndex;
            bool isOver = Mouse.IsOver(itemRect);
            float active = UiAnim.State(animBase + ItemAnimOffset + index * 3, isSelected, 18f);
            float hover = UiAnim.State(animBase + ItemAnimOffset + index * 3 + 1, !isSelected && isOver, 22f);
            UiWidgets.DrawMasterDetailNavItem(itemRect, active, hover, label);
            UiTooltip.Register(itemRect, string.IsNullOrEmpty(tooltip) ? label : tooltip);

            // 按住左键在竖排 Tab 上滑动即可快速切换页面，无需反复点击释放。
            Event ev = Event.current;
            if (ev != null && GUI.enabled)
            {
                if (ev.type == EventType.MouseDown && ev.button == 0 && isOver)
                {
                    activeDragNavAnimBase = animBase;
                    if (result != index)
                    {
                        result = index;
                    }
                    ev.Use();
                    return;
                }
                if (activeDragNavAnimBase == animBase)
                {
                    if (!Input.GetMouseButton(0) || ev.type == EventType.MouseUp)
                    {
                        activeDragNavAnimBase = -1;
                    }
                    else if (isOver && result != index)
                    {
                        result = index;
                    }
                }
            }
            if (Widgets.ButtonInvisible(itemRect) && result != index)
            {
                result = index;
            }
        }
    }
}
