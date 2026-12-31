using UnityEngine;
using Verse;

namespace MoonLightQoL.UiKit.Core
{
    /// <summary>通用二级子页签栏（零业务依赖）：等宽页签 + 平滑底部指示条。</summary>
    public static class UiSubTabs
    {
        public static int Draw(Rect row, string[] labelKeys, int selectedIndex, int animBase, string[] labels = null)
        {
            int count = labels != null ? labels.Length : (labelKeys != null ? labelKeys.Length : 0);
            if (count <= 0 || row.height <= 0f)
            {
                return selectedIndex;
            }

            selectedIndex = Mathf.Clamp(selectedIndex, 0, count - 1);
            UiWidgets.DrawTabStripBackground(row);
            float gap = UiWidgets.TabGap;
            float tabWidth = Mathf.Max(60f, (row.width - gap * (count - 1)) / count);
            Rect[] tabRects = new Rect[count];
            int result = selectedIndex;
            for (int i = 0; i < count; i++)
            {
                tabRects[i] = new Rect(row.x + i * (tabWidth + gap), row.y, tabWidth, row.height);
                string label = labels != null ? (labels[i] ?? string.Empty) : labelKeys[i].Translate();
                if (UiWidgets.DrawTab(tabRects[i], label, i == selectedIndex, animBase + 10 + i) && result != i)
                {
                    result = i;
                }
            }

            Rect selectedRect = tabRects[Mathf.Clamp(result, 0, count - 1)];
            string selectedLabel = labels != null
                ? (labels[Mathf.Clamp(result, 0, count - 1)] ?? string.Empty)
                : labelKeys[Mathf.Clamp(result, 0, count - 1)].Translate();
            float targetCenterOffsetX = selectedRect.center.x - row.x;
            float targetIndicatorWidth = UiWidgets.TabIndicatorWidth(selectedRect, selectedLabel);
            float centerOffsetX = UiAnim.Float(animBase, targetCenterOffsetX, 18f);
            float width = UiAnim.Float(animBase + 1, targetIndicatorWidth, 18f);
            UiWidgets.DrawTabIndicator(row, row.x + centerOffsetX, width, 1f);
            return result;
        }
    }
}
