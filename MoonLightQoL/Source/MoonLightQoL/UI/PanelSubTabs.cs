using MoonLightQoL.UiKit.Core;
using UnityEngine;
using Verse;

namespace MoonLightQoL.UI
{
    public partial class MoonLightQoLPanel
    {
        /// <summary>统一的页内子页签条：等宽页签 + 平滑底部指示条。返回本帧选中的页签索引。</summary>
        private int DrawSubTabStrip(Rect row, string[] labelKeys, int selectedIndex, int animBase, string[] labels = null)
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
                string label = labels != null ? (labels[i] ?? string.Empty) : (labelKeys[i].Translate());
                if (UiWidgets.DrawTab(tabRects[i], label, i == selectedIndex, animBase + 10 + i) && result != i)
                {
                    result = i;
                }
            }

            Rect selectedRect = tabRects[Mathf.Clamp(result, 0, count - 1)];
            string selectedLabel = labels != null
                ? (labels[Mathf.Clamp(result, 0, count - 1)] ?? string.Empty)
                : labelKeys[Mathf.Clamp(result, 0, count - 1)].Translate();
            float targetCenterX = selectedRect.center.x;
            float targetIndicatorWidth = UiWidgets.TabIndicatorWidth(selectedRect, selectedLabel);
            float centerX = UiAnim.Float(animBase, targetCenterX, 18f);
            float width = UiAnim.Float(animBase + 1, targetIndicatorWidth, 18f);
            UiWidgets.DrawTabIndicator(row, centerX, width, 1f);
            return result;
        }
    }
}
