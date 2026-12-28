using UnityEngine;
using Verse;

namespace MoonLightQoL.UiKit.Core
{
    /// <summary>
    /// 通用 Master-Detail 分类导航列表（零业务依赖）。
    /// 复用主导航视觉：未选中透明底仅 hover 浅高亮；选中项 MD3 柔和圆角容器 / Win10 左侧 Accent 竖条 + 选中底色。
    /// </summary>
    public static class UiMasterDetailNav
    {
        public const float DefaultItemHeight = 40f;
        public const float DefaultGap = 4f;
        public const float DefaultPadding = 8f;

        public static int DrawList(
            Rect rect,
            string[] labels,
            int selectedIndex,
            int animBase,
            ref Vector2 scrollPosition,
            int scrollbarId,
            float itemHeight = DefaultItemHeight,
            float gap = DefaultGap,
            float padding = DefaultPadding)
        {
            if (labels == null || labels.Length == 0)
            {
                return selectedIndex;
            }
            int count = labels.Length;
            selectedIndex = Mathf.Clamp(selectedIndex, 0, count - 1);
            Rect viewRect = rect.ContractedBy(1f);
            float contentWidth = Mathf.Max(1f, viewRect.width - 14f);
            float contentHeight = padding * 2f + count * itemHeight + (count - 1) * gap;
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
                        viewRect.width,
                        itemHeight,
                        gap,
                        padding);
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
                    padding);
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
            float padding)
        {
            float x = area.x + padding;
            float width = Mathf.Max(40f, containerWidth - padding * 2f);
            float y = area.y + padding;
            int result = selectedIndex;
            for (int i = 0; i < labels.Length; i++)
            {
                Rect itemRect = new Rect(x, y, width, itemHeight);
                Rect containerRect = new Rect(containerX, itemRect.y, containerWidth, itemRect.height);
                DrawNavRow(containerRect, itemRect, labels[i] ?? string.Empty, i, selectedIndex, animBase, ref result);
                y += itemHeight + gap;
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
            float gap = 8f)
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
            int result = selectedIndex;
            for (int i = 0; i < count; i++)
            {
                int row = i / columns;
                int col = i % columns;
                Rect itemRect = new Rect(
                    rect.x + col * (buttonWidth + gap),
                    rect.y + row * (itemHeight + gap),
                    buttonWidth,
                    itemHeight);
                DrawNavRow(itemRect, itemRect, labels[i] ?? string.Empty, i, selectedIndex, animBase, ref result);
            }
            return result;
        }

        private static void DrawNavRow(
            Rect containerRect,
            Rect itemRect,
            string label,
            int index,
            int selectedIndex,
            int animBase,
            ref int result)
        {
            bool isSelected = index == selectedIndex;
            float active = UiAnim.State(animBase + index * 3, isSelected, 18f);
            float hover = UiAnim.State(animBase + index * 3 + 1, !isSelected && Mouse.IsOver(itemRect), 22f);
            if (active > 0.005f)
            {
                UiWidgets.DrawMasterDetailNavIndicator(containerRect, itemRect, active);
            }
            UiWidgets.DrawMasterDetailNavItem(itemRect, active, hover, label);
            UiTooltip.Register(itemRect, label);
            if (Widgets.ButtonInvisible(itemRect) && result != index)
            {
                result = index;
            }
        }
    }
}
