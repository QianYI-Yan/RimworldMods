using System;
using UnityEngine;
using Verse;

namespace MoonLightQoL.UiKit.Core
{
    /// <summary>
    /// 通用全宽手风琴折叠卡片（零业务依赖）：点击标题栏或外部开关驱动展开 / 收起，
    /// 内容区用 UiAnim 平滑高度过渡 + GUI.BeginGroup 裁切，告别硬切。
    /// </summary>
    public sealed class UiAccordionCard
    {
        private readonly int animId;
        private int cachedFrame = -1;
        private EventType cachedEventType;
        private bool cachedExpanded;
        private float cachedReveal;

        public UiAccordionCard(int animId)
        {
            this.animId = animId;
        }

        private float ResolveReveal(bool expanded)
        {
            int frame = Time.frameCount;
            EventType eventType = Event.current?.type ?? EventType.Ignore;
            if (cachedFrame == frame && cachedEventType == eventType && cachedExpanded == expanded)
            {
                return cachedReveal;
            }
            cachedFrame = frame;
            cachedEventType = eventType;
            cachedExpanded = expanded;
            cachedReveal = UiAnim.State(animId, expanded, 16f);
            return cachedReveal;
        }

        public float MeasureHeight(float headerHeight, float contentHeight, bool expanded, float expandGap = 0f)
        {
            float reveal = UiAnim.EaseOutCubic(ResolveReveal(expanded));
            return headerHeight + (Mathf.Max(0f, contentHeight) + Mathf.Max(0f, expandGap)) * reveal;
        }

        /// <summary>绘制卡片并返回标题栏是否被点击（供调用方切换展开状态）。</summary>
        public bool Draw(
            Rect rect,
            bool expanded,
            float headerHeight,
            float contentHeight,
            Action<Rect> drawHeader,
            Action<Rect> drawContent,
            bool headerClickable = true,
            float expandGap = 0f,
            Color? surfaceColor = null)
        {
            float reveal = UiAnim.EaseOutCubic(ResolveReveal(expanded));
            UiWidgets.DrawCard(rect, surfaceColor ?? UiTheme.SurfaceContainer, UiTheme.CardCornerRadius);
            Rect headerRect = new Rect(rect.x, rect.y, rect.width, Mathf.Max(1f, headerHeight));
            drawHeader?.Invoke(headerRect);
            bool clicked = false;
            if (headerClickable && rect.height >= headerHeight - 0.5f)
            {
                clicked = Widgets.ButtonInvisible(headerRect);
            }
            float totalGap = Mathf.Max(0f, expandGap) * reveal;
            float visibleContentHeight = Mathf.Max(0f, contentHeight) * reveal;
            if (visibleContentHeight > 0.5f && drawContent != null)
            {
                Rect clip = new Rect(rect.x, headerRect.yMax + totalGap, rect.width, visibleContentHeight);
                if (clip.height > 0.5f)
                {
                    if (totalGap > 0.5f)
                    {
                        UiWidgets.DrawDivider(new Rect(rect.x + UiSettingsRows.PadX, headerRect.yMax + totalGap * 0.5f, Mathf.Max(1f, rect.width - UiSettingsRows.PadX * 2f), 1f), UiTheme.OutlineVariant);
                    }
                    GUI.BeginGroup(clip);
                    try
                    {
                        drawContent(new Rect(0f, 0f, rect.width, contentHeight));
                    }
                    finally
                    {
                        GUI.EndGroup();
                    }
                }
            }
            return clicked;
        }
    }
}
