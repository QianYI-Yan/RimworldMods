using System.Collections.Generic;
using MoonLightQoL.UiKit.Core;
using UnityEngine;
using Verse;

namespace MoonLightQoL.UiKit.Styles.Fluent2
{
    /// <summary>
    /// Fluent Design 2 / WinUI 3 Dark（Mica）专属渲染器（0.7.0 已实现的全部 Fluent 2 结构规范）：
    /// Mica Base + 右侧独立 Layer 1 容器、NavigationView SubtleFill + 3px×16px Accent 竖条、
    /// Pivot / Segmented Tabs、40×20 ToggleSwitch、双环 Thumb Slider、底部强调线 TextBox、
    /// WinUI 3 Control Elevation Border 按钮与 SettingsCard 卡片。
    /// </summary>
    public sealed class Fluent2Renderer : IUiStyleRenderer
    {
        public static readonly Fluent2Renderer Instance = new Fluent2Renderer();

        private int draggingSliderId = -1;
        private readonly Dictionary<int, float> switchAnimationProgress = new Dictionary<int, float>();

        private static UiThemeTokens T => UiTheme.Tokens;

        // ── 外壳 / 层级 ───────────────────────────────────────
        public void DrawMainContentBackdrop(Rect mainRect)
        {
            if (mainRect.width <= T.MainContentPadding * 2f + 20f || mainRect.height <= T.MainContentPadding * 2f + 20f)
            {
                return;
            }
            // WinUI 3 Layer 1：右侧主内容作为独立抬起的容器（#272727，8px 圆角 + 1px 细描边 + 顶部微亮线）。
            UiDrawPrimitives.DrawRoundedRectOutline(mainRect, T.OutlineVariant, T.WindowCornerRadius, 1f, T.LayerSurface);
            UiDrawPrimitives.DrawTopHighlight(mainRect, T.WindowCornerRadius, T.CardHighlight);
        }

        public void DrawNavigationBackdrop(Rect navRect)
        {
            // WinUI 3 NavigationView：无外框，直接铺在 Mica Base（#202020）上。
        }

        public void DrawTitleBarBackground(Rect titleBar, float radius, bool titleOnly)
        {
            Color color = T.TitleBarSurface;
            UiDrawPrimitives.DrawRoundedRect(titleBar, color, radius);
            if (!titleOnly && titleBar.height > radius)
            {
                Widgets.DrawRectFast(new Rect(titleBar.x, titleBar.yMax - radius, titleBar.width, radius), color);
            }
        }

        public void DrawTitleBarDivider(Rect innerCard, float y)
        {
            // Fluent 2：标题栏与窗口导航区共同融入同一 Mica Base，不画割裂窗口的标题栏分割线。
        }

        public void DrawStyleToggleButton(Rect rect, string label, float hover, float pressed)
        {
            float radius = T.ButtonCornerRadiusFor(rect.height);
            Color bg = T.ControlFill;
            Color borderColor = T.ControlStroke;
            UiDrawPrimitives.DrawRoundedRectOutline(rect, borderColor, radius, 1f, bg);
            float stateAlpha = Mathf.Max(hover * 0.08f, pressed * 0.12f);
            if (stateAlpha > 0.005f && rect.width > 2f && rect.height > 2f)
            {
                Color content = T.OnSurface;
                UiDrawPrimitives.DrawRoundedRect(rect.ContractedBy(1f), UiThemeTokens.WithAlpha(content, content.a * stateAlpha), Mathf.Max(0f, radius - 1f));
            }
            UiDrawPrimitives.DrawTopHighlight(rect, radius, T.CardHighlight);
            UiText.DrawLabel(rect, label, T.OnSurface, TextAnchor.MiddleCenter, GameFont.Small);
        }

        // ── 卡片 / 容器 ───────────────────────────────────────
        public void DrawCard(Rect rect, Color surfaceColor, float radius)
        {
            // Win11 SettingsCard：1px 细描边 + 顶部 1px 极淡高光线，无黑阴影。
            radius = Mathf.Min(radius, T.CardCornerRadius);
            Color border = UiThemeTokens.MultiplyAlpha(T.OutlineVariant, 1f);
            UiDrawPrimitives.DrawRoundedRectOutline(rect, border, radius, 1f, surfaceColor);
            UiDrawPrimitives.DrawTopHighlight(rect, radius, T.CardHighlight);
        }

        public void DrawSurfaceTile(Rect rect, Color surfaceColor, float radius)
        {
            radius = Mathf.Min(radius, T.CardCornerRadius);
            UiDrawPrimitives.DrawRoundedRectOutline(rect, T.OutlineVariant, radius, 1f, surfaceColor);
            UiDrawPrimitives.DrawTopHighlight(rect, radius, T.CardHighlight);
        }

        // ── 导航 / 页签 ───────────────────────────────────────
        public void DrawNavItem(Rect itemRect, float expandT, float active, float hover, Texture2D glyph, string expandedLabel, string compactLabel, string badge)
        {
            // WinUI 3 NavigationView：无外框铺在 Mica Base 上；选中项 SubtleFill（4px 圆角）
            // + 左侧 3px 宽、固定 16px 高（垂直居中）的 Accent 竖条，随选中动画从 0 展开到 16px。
            const float radius = 4f;
            Rect indicatorRect = itemRect;
            if (hover > 0.005f && active < 0.995f)
            {
                Color hoverColor = T.HoverStateLayer;
                hoverColor.a *= hover * (1f - active);
                UiDrawPrimitives.DrawRoundedRect(indicatorRect, hoverColor, radius);
            }
            if (active > 0.005f)
            {
                Color activeBg = T.SubtleFill;
                activeBg.a *= active;
                UiDrawPrimitives.DrawRoundedRect(indicatorRect, activeBg, radius);
                float barHeight = T.NavAccentBarHeight * active;
                Rect accentBar = new Rect(indicatorRect.x, indicatorRect.center.y - barHeight * 0.5f, T.NavAccentBarWidth, barHeight);
                UiDrawPrimitives.DrawRoundedRect(accentBar, T.Primary, T.NavAccentBarWidth * 0.5f);
            }

            Color iconColor = Color.Lerp(T.OnSurfaceVariant, T.OnSurface, active);
            Color labelColor = iconColor;
            float iconX = Mathf.Lerp(itemRect.center.x - 12f, itemRect.x + 14f, expandT);
            float iconY = Mathf.Lerp(itemRect.y + 12f, itemRect.y + (itemRect.height - 24f) * 0.5f, expandT);
            UiDrawPrimitives.DrawGlyph(new Rect(iconX, iconY, 24f, 24f), glyph, iconColor);

            float expandedAlpha = Mathf.Clamp01((expandT - 0.35f) / 0.65f);
            float compactAlpha = Mathf.Clamp01(1f - expandT * 1.8f);
            if (expandedAlpha > 0.01f)
            {
                float badgeWidth = string.IsNullOrEmpty(badge) ? 0f : 36f;
                UiText.DrawLabelVerticallyCentered(
                    new Rect(itemRect.x + 48f, itemRect.y, Mathf.Max(20f, itemRect.width - 48f - badgeWidth - 8f), itemRect.height),
                    expandedLabel,
                    UiAnim.WithAlphaMul(labelColor, expandedAlpha),
                    TextAnchor.MiddleLeft,
                    GameFont.Small);
                if (!string.IsNullOrEmpty(badge))
                {
                    UiText.DrawLabelVerticallyCentered(
                        new Rect(itemRect.xMax - 10f - badgeWidth, itemRect.y, badgeWidth, itemRect.height),
                        badge,
                        UiAnim.WithAlphaMul(T.OnSurfaceVariant, expandedAlpha),
                        TextAnchor.MiddleRight,
                        GameFont.Small);
                }
            }
            if (compactAlpha > 0.01f)
            {
                UiText.DrawLabelVerticallyCentered(
                    new Rect(itemRect.x, itemRect.y + 40f, itemRect.width, 22f),
                    compactLabel,
                    UiAnim.WithAlphaMul(labelColor, compactAlpha),
                    TextAnchor.MiddleCenter,
                    GameFont.Tiny);
            }
        }

        public float TabGap => 4f;

        public void DrawTabStripBackground(Rect tabRow)
        {
            // WinUI 3 Pivot / Segmented Tabs：浅层容器底槽（比 Layer 1 更深一档）。
            UiDrawPrimitives.DrawRoundedRect(tabRow, T.Surface, 6f);
        }

        public bool DrawTab(Rect rect, string label, bool selected, int animId)
        {
            // WinUI 3 Pivot / Segmented Tabs：底槽之上选中项抬起为 ControlFill
            //（4px 圆角 + 1px 玻璃细描边 + 顶部 1px 微亮高光）+ 底部居中 2px 短 Accent 指示条。
            float active = UiAnim.State(animId, selected, 18f);
            bool hovered = Mouse.IsOver(rect);
            float hover = UiAnim.State(animId + 500, hovered && !selected, 22f);
            float labelWidth = UiText.MeasureTextWidth(label, GameFont.Small);
            const float radius = 4f;
            Rect itemRect = new Rect(rect.x + 1f, rect.y + 3f, Mathf.Max(4f, rect.width - 2f), Mathf.Max(4f, rect.height - 6f));
            if (hover > 0.005f && active < 0.995f)
            {
                UiDrawPrimitives.DrawRoundedRect(itemRect, UiAnim.WithAlphaMul(T.SubtleFill, hover * (1f - active)), radius);
            }
            if (active > 0.005f)
            {
                Color fill = UiThemeTokens.WithAlpha(T.ControlFill, active);
                Color border = UiThemeTokens.WithAlpha(T.OutlineVariant, T.OutlineVariant.a * active);
                UiDrawPrimitives.DrawRoundedRectOutline(itemRect, border, radius, 1f, fill);
                if (active > 0.5f)
                {
                    UiDrawPrimitives.DrawTopHighlight(itemRect, radius, T.CardHighlight);
                }
                float barWidth = Mathf.Min(itemRect.width * 0.55f, Mathf.Max(20f, labelWidth + 12f));
                const float barHeight = 2f;
                Rect bar = new Rect(itemRect.center.x - barWidth * 0.5f, itemRect.yMax - barHeight - 1f, barWidth, barHeight);
                UiDrawPrimitives.DrawRoundedRect(bar, UiThemeTokens.WithAlpha(T.Primary, active), 1f);
            }
            Color textColor = Color.Lerp(T.OnSurfaceVariant, T.OnSurface, active);
            UiText.DrawLabel(itemRect, label, textColor, TextAnchor.MiddleCenter, GameFont.Small);
            return Widgets.ButtonInvisible(rect);
        }

        // ── 指标卡 ────────────────────────────────────────────
        public void DrawMetricCard(Rect card, bool isTotal)
        {
            Color bg = isTotal ? T.SurfaceContainerHigh : T.SurfaceContainer;
            DrawSurfaceTile(card, bg, 10f);
        }

        public Color MetricLabelColor(bool isTotal)
        {
            return isTotal ? T.Primary : T.OnSurfaceVariant;
        }

        public Color MetricValueColor(bool isTotal)
        {
            return isTotal ? T.Primary : T.OnSurface;
        }

        // ── 按钮 ──────────────────────────────────────────────
        public bool DrawButton(Rect rect, string label, bool emphasized, int animationId, bool enabled)
        {
            // Fluent 2 / WinUI 3 —— 4px 圆角；emphasized = Accent 填充 + 顶部微亮边；普通 = 控件填充
            //        + 1px Control Elevation Border（OutlineVariant 细描边 + 顶部 1px 微亮高光线），状态层内缩 1px 保留描边。
            float radius = T.ButtonCornerRadiusFor(rect.height);
            const int enabledAnimOffset = 50000;
            const int pressedAnimOffset = 60000;
            float enabledT = animationId >= 0
                ? UiAnim.State(animationId + enabledAnimOffset, enabled, 18f)
                : (enabled ? 1f : 0f);
            Color baseColor = emphasized
                ? Color.Lerp(T.SurfaceContainerHigh, T.Primary, enabledT)
                : Color.Lerp(T.Surface, T.ControlFill, enabledT);
            Color contentColor = emphasized ? T.OnPrimary : T.OnSurface;
            Color textColor = emphasized
                ? Color.Lerp(T.DisabledText, T.OnPrimary, enabledT)
                : Color.Lerp(T.DisabledText, T.OnSurface, enabledT);
            bool outline = !emphasized;
            if (outline)
            {
                UiDrawPrimitives.DrawRoundedRectOutline(rect, T.OutlineVariant, radius, 1f, baseColor);
            }
            else
            {
                UiDrawPrimitives.DrawRoundedRect(rect, baseColor, radius);
            }

            bool hovered = enabled && Mouse.IsOver(rect);
            bool pressedInput = hovered && Input.GetMouseButton(0);
            float hover = animationId >= 0
                ? UiAnim.State(animationId, hovered, 22f)
                : (hovered ? 1f : 0f);
            float pressed = animationId >= 0
                ? UiAnim.State(animationId + pressedAnimOffset, pressedInput, 32f)
                : (pressedInput ? 1f : 0f);
            float stateAlpha = Mathf.Max(hover * 0.08f, pressed * 0.12f) * enabledT;
            if (stateAlpha > 0.005f && rect.width > 1f && rect.height > 1f)
            {
                Color stateColor = UiThemeTokens.WithAlpha(contentColor, contentColor.a * stateAlpha);
                if (outline)
                {
                    // 描边按钮状态层内缩 1px，保留 1px 细描边可见。
                    UiDrawPrimitives.DrawRoundedRect(rect.ContractedBy(1f), stateColor, Mathf.Max(0f, radius - 1f));
                }
                else
                {
                    UiDrawPrimitives.DrawRoundedRect(rect, stateColor, radius);
                }
            }
            UiDrawPrimitives.DrawTopHighlight(rect, radius, T.CardHighlight);

            UiText.DrawLabel(rect, label, textColor, TextAnchor.MiddleCenter, GameFont.Small);
            return enabled && Widgets.ButtonInvisible(rect);
        }

        public bool DrawMiniButton(Rect rect, string label, bool enabled, int animationId)
        {
            // WinUI 3 Standard Button：ControlFill + 1px 细描边 + 顶部 1px 微亮高光线。
            const int enabledAnimOffset = 50000;
            float radius = T.ButtonCornerRadiusFor(rect.height);
            float enabledT = animationId >= 0
                ? UiAnim.State(animationId + enabledAnimOffset, enabled, 18f)
                : (enabled ? 1f : 0f);
            Color baseColor = Color.Lerp(T.Surface, T.ControlFill, enabledT);
            Color contentColor = T.OnSurface;
            Color textColor = Color.Lerp(T.DisabledText, T.OnSurface, enabledT);
            UiDrawPrimitives.DrawRoundedRectOutline(rect, T.OutlineVariant, radius, 1f, baseColor);

            bool hovered = enabled && Mouse.IsOver(rect);
            float hover = animationId >= 0
                ? UiAnim.State(animationId, hovered, 22f)
                : (hovered ? 1f : 0f);
            float pressed = animationId >= 0
                ? UiAnim.State(animationId + 60000, hovered && Input.GetMouseButton(0), 32f)
                : (hovered && Input.GetMouseButton(0) ? 1f : 0f);
            float stateAlpha = Mathf.Max(hover * 0.08f, pressed * 0.12f) * enabledT;
            if (stateAlpha > 0.005f && rect.width > 2f && rect.height > 2f)
            {
                Color stateColor = UiThemeTokens.WithAlpha(contentColor, contentColor.a * stateAlpha);
                // 状态层内缩 1px，保留 1px 描边可见。
                UiDrawPrimitives.DrawRoundedRect(rect.ContractedBy(1f), stateColor, Mathf.Max(0f, radius - 1f));
            }
            UiDrawPrimitives.DrawTopHighlight(rect, radius, T.CardHighlight);
            UiText.DrawLabel(rect, label, textColor, TextAnchor.MiddleCenter, GameFont.Small);
            return enabled && Widgets.ButtonInvisible(rect);
        }

        // ── 开关 / 滑块 ───────────────────────────────────────
        public bool DrawToggleSwitch(Rect rect, bool value, int switchId, Color? backdrop)
        {
            // WinUI 3 ToggleSwitch —— 40×20 修长轨道；关闭态透明/底色轨道 + 1px 强描边 + 12px 中性圆点；
            //                开启态 Accent 填充 + 12px 深色圆点；Hover 时圆点平滑放大到 14px。
            float target = value ? 1f : 0f;
            float animated = switchAnimationProgress.TryGetValue(switchId, out float current) ? current : target;
            if (UiAnim.IsRepaint)
            {
                animated = UiAnim.Toward01(animated, target, 18f, UiAnim.Dt);
                if (Mathf.Abs(animated - target) < 0.001f)
                {
                    animated = target;
                }
                switchAnimationProgress[switchId] = animated;
            }
            float hoverT = UiAnim.State(switchId + 7300, Mouse.IsOver(rect), 22f);

            const float trackWidth = 40f;
            const float trackHeight = 20f;
            var track = new Rect(rect.x, rect.y + (rect.height - trackHeight) / 2f, trackWidth, trackHeight);
            Rect snappedTrack = UiDrawPrimitives.SnapRect(track);
            float snappedRadius = UiDrawPrimitives.SnapRadius(trackHeight / 2f, snappedTrack);
            Color backdropColor = backdrop ?? T.SurfaceContainer;
            Color strokeColor = UiThemeTokens.WithAlpha(
                T.ControlStrongStroke,
                T.ControlStrongStroke.a * (1f - animated));
            Color trackFill = Color.Lerp(backdropColor, T.Primary, animated);
            if (animated < 0.995f && strokeColor.a > 0.004f)
            {
                UiDrawPrimitives.DrawRoundedRectNoSnap(snappedTrack, strokeColor, snappedRadius);
                UiDrawPrimitives.DrawRoundedRectNoSnap(
                    new Rect(snappedTrack.x + 1f, snappedTrack.y + 1f, snappedTrack.width - 2f, snappedTrack.height - 2f),
                    trackFill,
                    Mathf.Max(0f, snappedRadius - 1f));
            }
            else
            {
                UiDrawPrimitives.DrawRoundedRectNoSnap(snappedTrack, trackFill, snappedRadius);
            }

            float dotSize = Mathf.Lerp(12f, 14f, hoverT);
            float dotX = track.x + 4f + (track.width - 12f - 8f) * animated - (dotSize - 12f) * 0.5f;
            var dot = new Rect(dotX, track.y + (track.height - dotSize) / 2f, dotSize, dotSize);
            Rect snappedDot = UiDrawPrimitives.SnapRect(dot);
            Color dotColor = Color.Lerp(T.OnSurfaceVariant, T.OnPrimary, animated);
            UiDrawPrimitives.DrawRoundedRectNoSnap(snappedDot, dotColor, UiDrawPrimitives.SnapRadius(dotSize / 2f, snappedDot));

            if (Widgets.ButtonInvisible(rect))
            {
                return !value;
            }
            return value;
        }

        public float DrawSlider(Rect rect, float value, float min, float max, int sliderId)
        {
            // WinUI 3 Slider —— 4px 细轨道；双层圆形 Thumb：18px 中性浅色外环 + 10px Accent 内芯
            //                （Hover 内芯放大 12px，拖动缩小 8px）。
            float t = Mathf.InverseLerp(min, max, value);
            float trackLeft = rect.x;
            float trackWidth = Mathf.Max(1f, rect.width);
            float centerY = rect.y + rect.height / 2f;
            bool dragging = draggingSliderId == sliderId;
            bool hovered = Mouse.IsOver(rect);

            const float trackHeight = 4f;
            var fluentTrack = new Rect(trackLeft, centerY - trackHeight / 2f, trackWidth, trackHeight);
            UiDrawPrimitives.DrawRoundedRect(fluentTrack, T.SurfaceContainerHighest, 2f);
            var fill = new Rect(fluentTrack.x, fluentTrack.y, fluentTrack.width * t, fluentTrack.height);
            if (fill.width > 1f)
            {
                UiDrawPrimitives.DrawRoundedRect(fill, T.Primary, 2f);
            }
            float hoverT = UiAnim.State(sliderId + 7500, hovered || dragging, 22f);
            float dragT = UiAnim.State(sliderId + 7600, dragging, 28f);
            float innerSize = Mathf.Lerp(Mathf.Lerp(10f, 12f, hoverT), 8f, dragT);
            float centerX = fluentTrack.x + fluentTrack.width * t;
            const float outerSize = 18f;
            Rect outer = new Rect(centerX - outerSize / 2f, centerY - outerSize / 2f, outerSize, outerSize);
            Rect snappedOuter = UiDrawPrimitives.SnapRect(outer);
            UiDrawPrimitives.DrawRoundedRectNoSnap(snappedOuter, T.OnSurfaceVariant, UiDrawPrimitives.SnapRadius(outerSize / 2f, snappedOuter));
            Rect inner = new Rect(centerX - innerSize / 2f, centerY - innerSize / 2f, innerSize, innerSize);
            Rect snappedInner = UiDrawPrimitives.SnapRect(inner);
            UiDrawPrimitives.DrawRoundedRectNoSnap(snappedInner, T.Primary, UiDrawPrimitives.SnapRadius(innerSize / 2f, snappedInner));

            // 交互：点击轨道跳转 / 按住拖动
            bool mouseDown = Event.current.type == EventType.MouseDown && Event.current.button == 0 && Mouse.IsOver(rect);
            bool consumed = false;
            if (mouseDown)
            {
                draggingSliderId = sliderId;
            }
            if (draggingSliderId == sliderId)
            {
                if (mouseDown || Event.current.type == EventType.MouseDrag)
                {
                    float localT = Mathf.Clamp01((Event.current.mousePosition.x - trackLeft) / trackWidth);
                    value = Mathf.Lerp(min, max, localT);
                    Event.current.Use();
                    consumed = true;
                }
                if (Event.current.type == EventType.MouseUp && Event.current.button == 0)
                {
                    draggingSliderId = -1;
                    Event.current.Use();
                    consumed = true;
                }
                if (!consumed && !mouseDown && !Input.GetMouseButton(0))
                {
                    draggingSliderId = -1;
                }
            }
            return value;
        }

        public int DrawSegmentSlider(Rect rect, int value, int segmentCount, int sliderId)
        {
            int count = Mathf.Max(2, segmentCount);
            float centerY = rect.y + rect.height / 2f;
            float padX = 10f;
            var trackRect = new Rect(rect.x + padX, centerY - 1f, Mathf.Max(1f, rect.width - padX * 2f), 2f);
            float step = Mathf.Max(0.0001f, trackRect.width / (count - 1));

            bool mouseDown = Event.current.type == EventType.MouseDown && Event.current.button == 0 && Mouse.IsOver(rect);
            bool consumed = false;
            if (mouseDown)
            {
                draggingSliderId = sliderId;
            }
            if (draggingSliderId == sliderId)
            {
                if (mouseDown || Event.current.type == EventType.MouseDrag)
                {
                    float localX = Mathf.Clamp(Event.current.mousePosition.x - trackRect.x, 0f, trackRect.width);
                    value = Mathf.Clamp(Mathf.RoundToInt(localX / step), 0, count - 1);
                    Event.current.Use();
                    consumed = true;
                }
                if (Event.current.type == EventType.MouseUp && Event.current.button == 0)
                {
                    draggingSliderId = -1;
                    Event.current.Use();
                    consumed = true;
                }
                if (!consumed && !mouseDown && !Input.GetMouseButton(0))
                {
                    draggingSliderId = -1;
                }
            }

            UiDrawPrimitives.DrawRoundedRect(trackRect, T.SurfaceContainerHighest, 1f);
            if (value > 0)
            {
                UiDrawPrimitives.DrawRoundedRect(new Rect(trackRect.x, trackRect.y, step * value, trackRect.height), T.Primary, 1f);
            }
            for (int i = 0; i < count; i++)
            {
                bool selected = i == value;
                float size = selected ? 12f : 10f;
                var dot = new Rect(trackRect.x + step * i - size / 2f, centerY - size / 2f, size, size);
                UiDrawPrimitives.DrawRoundedRect(dot, selected ? T.OnSurfaceVariant : T.SurfaceContainerHighest, size / 2f);
                if (selected)
                {
                    UiDrawPrimitives.DrawRoundedRect(dot.ContractedBy(3f), T.Primary, 3f);
                }
            }
            return value;
        }

        // ── 输入框 ────────────────────────────────────────────
        public void DrawTextFieldFrame(Rect rect, bool focused, bool valid)
        {
            // WinUI 3 TextBox —— 4px 圆角，ControlFill 填充 + 全周 1px 极细描边 + 底部 1px ControlStrongStroke 较亮底边线；
            //                聚焦时仅底部变 2px Accent 激活条（顶/左右保持极细描边，不整体变蓝框）；错误态走 Error。
            float radius = T.InputCornerRadius;
            Color background = T.ControlFill;
            UiDrawPrimitives.DrawRoundedRect(rect, background, radius);
            UiDrawPrimitives.DrawRoundedRectOutline(rect, valid ? T.ControlStroke : T.Error, radius, 1f, background);
            Color bottomColor = !valid
                ? T.Error
                : (focused ? T.Primary : T.ControlStrongStroke);
            float bottomHeight = focused || !valid ? 2f : 1f;
            Rect bottomLine = new Rect(
                rect.x + radius,
                rect.yMax - bottomHeight,
                Mathf.Max(1f, rect.width - radius * 2f),
                bottomHeight);
            UiDrawPrimitives.DrawRoundedRect(bottomLine, bottomColor, bottomHeight * 0.5f);
        }

        public void DrawNumberFieldFrame(Rect rect)
        {
            float radius = T.InputCornerRadius;
            Color background = T.ControlFill;
            UiDrawPrimitives.DrawRoundedRect(rect, background, radius);
            UiDrawPrimitives.DrawRoundedRectOutline(rect, T.ControlStroke, radius, 1f, background);
            Rect bottomLine = new Rect(rect.x + radius, rect.yMax - 1f, Mathf.Max(1f, rect.width - radius * 2f), 1f);
            UiDrawPrimitives.DrawRoundedRect(bottomLine, T.ControlStrongStroke, 0.5f);
        }
    }
}
