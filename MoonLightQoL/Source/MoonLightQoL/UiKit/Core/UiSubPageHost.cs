using System;
using UnityEngine;
using Verse;

namespace MoonLightQoL.UiKit.Core
{
    /// <summary>
    /// 子页签 / 分类详情页平滑切换宿主（零业务依赖）：
    /// 旧页淡出 + 微位移，随后新页淡入 + 反向微位移滑入，速度跟随 UiAnim（含 3 档 SpeedScale）。
    /// </summary>
    public sealed class UiSubPageHost
    {
        private readonly int animId;
        private int displayedIndex = -1;
        private float direction = 1f;
        private float transition = 1f;
        private bool fadingOut;

        public UiSubPageHost(int animId)
        {
            this.animId = animId;
        }

        public int DisplayedIndex => displayedIndex < 0 ? 0 : displayedIndex;

        public bool IsTransitioning => fadingOut || transition < 0.999f;

        public void Reset(int index = -1)
        {
            displayedIndex = index;
            fadingOut = false;
            transition = 1f;
            direction = 1f;
            UiAnim.SetFloat(animId, 0f);
            UiAnim.SetFloat(animId + 1, 1f);
        }

        private void Advance(int selectedIndex)
        {
            selectedIndex = Mathf.Max(0, selectedIndex);
            bool canMutateTopology = Event.current == null || Event.current.type == EventType.Layout;
            if (!UiAnim.Enabled)
            {
                if (canMutateTopology || displayedIndex < 0)
                {
                    displayedIndex = selectedIndex;
                    fadingOut = false;
                    transition = 1f;
                }
                return;
            }
            if (displayedIndex < 0)
            {
                displayedIndex = selectedIndex;
                fadingOut = false;
                transition = 1f;
                return;
            }
            if (canMutateTopology && selectedIndex != displayedIndex)
            {
                // 立即切换内容并直接进入轻快淡入，消除串行等待旧页淡出导致的切换卡顿感。
                direction = selectedIndex > displayedIndex ? 1f : -1f;
                displayedIndex = selectedIndex;
                fadingOut = false;
                transition = 0.05f;
                UiAnim.SetFloat(animId + 1, 0.05f);
                return;
            }
            if (transition < 0.999f)
            {
                transition = UiAnim.Float(animId + 1, 1f, 20f);
                if (canMutateTopology && transition >= 0.999f)
                {
                    transition = 1f;
                }
            }
        }

        public void Draw(Rect bounds, int selectedIndex, Action<Rect> drawDisplayed)
        {
            Advance(selectedIndex);
            if (drawDisplayed == null || bounds.width <= 0.5f || bounds.height <= 0.5f)
            {
                return;
            }
            float eased = UiAnim.EaseOutCubic(Mathf.Clamp01(transition));
            float alpha = 1f;
            float offsetX = 0f;
            if (fadingOut)
            {
                alpha = 1f - eased;
                offsetX = -direction * 6f * eased;
            }
            else if (transition < 0.999f)
            {
                alpha = eased;
                offsetX = direction * 18f * (1f - eased);
            }
            float previousAlpha = UiTheme.GlobalAlpha;
            bool previousEnabled = GUI.enabled;
            UiTheme.GlobalAlpha = previousAlpha * Mathf.Clamp01(alpha);
            if (fadingOut)
            {
                GUI.enabled = false;
            }
            GUI.BeginGroup(bounds);
            try
            {
                drawDisplayed(new Rect(offsetX, 0f, bounds.width, bounds.height));
            }
            finally
            {
                GUI.EndGroup();
                GUI.enabled = previousEnabled;
                UiTheme.GlobalAlpha = previousAlpha;
            }
        }
    }
}
