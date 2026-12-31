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
        private int pendingIndex = -1;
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
            pendingIndex = -1;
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
                    pendingIndex = -1;
                    fadingOut = false;
                    transition = 1f;
                }
                return;
            }
            if (displayedIndex < 0)
            {
                displayedIndex = selectedIndex;
                pendingIndex = -1;
                fadingOut = false;
                transition = 1f;
                return;
            }
            if (fadingOut)
            {
                if (pendingIndex < 0 || selectedIndex != pendingIndex)
                {
                    pendingIndex = selectedIndex;
                    direction = selectedIndex >= displayedIndex ? 1f : -1f;
                }
                transition = UiAnim.Float(animId, 1f, 30f);
                if (canMutateTopology && transition >= 0.999f)
                {
                    displayedIndex = pendingIndex >= 0 ? pendingIndex : displayedIndex;
                    pendingIndex = -1;
                    fadingOut = false;
                    // 避免切页结束同帧 Repaint 因帧幂等拿到 0 而出现整帧空白。
                    transition = 0.08f;
                    UiAnim.SetFloat(animId + 1, 0.08f);
                }
                return;
            }
            if (transition < 0.999f)
            {
                pendingIndex = selectedIndex != displayedIndex ? selectedIndex : -1;
                transition = UiAnim.Float(animId + 1, 1f, 22f);
                if (canMutateTopology && transition >= 0.999f)
                {
                    transition = 1f;
                    if (pendingIndex >= 0 && pendingIndex != displayedIndex)
                    {
                        direction = pendingIndex > displayedIndex ? 1f : -1f;
                        fadingOut = true;
                        transition = 0f;
                        UiAnim.SetFloat(animId, 0f);
                    }
                    else
                    {
                        pendingIndex = -1;
                    }
                }
                return;
            }
            if (canMutateTopology && selectedIndex != displayedIndex)
            {
                pendingIndex = selectedIndex;
                direction = selectedIndex > displayedIndex ? 1f : -1f;
                fadingOut = true;
                transition = 0f;
                UiAnim.SetFloat(animId, 0f);
            }
            else if (canMutateTopology)
            {
                pendingIndex = -1;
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
