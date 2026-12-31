using MoonLightQoL.UiKit.Core;
using UnityEngine;
using Verse;

namespace MoonLightQoL.UiKit.Styles.Material3
{
    /// <summary>
    /// Material Design 3 专属渲染器（0.7.0 已实现的全部 M3 结构规范）：
    /// Tonal Surface 阶梯卡片、Navigation Drawer/Rail 胶囊指示器、Primary Tabs、
    /// 48×28 Switch（勾选图标）、Expressive 8px 滑块、Outlined TextField、Filled / Filled Tonal 按钮。
    /// </summary>
    public sealed class Material3Renderer : IUiStyleRenderer
    {
        public static readonly Material3Renderer Instance = new Material3Renderer();

        private int draggingSliderId = -1;

        private static UiThemeTokens T => UiTheme.Tokens;

        // ── 外壳 / 层级 ───────────────────────────────────────
        public void DrawMainContentBackdrop(Rect mainRect)
        {
            // MD3 主内容直接绘制在窗口 Surface 基底上，由 Tonal 阶梯承托。
        }

        public void DrawNavigationBackdrop(Rect navRect)
        {
            // MD3 Navigation Drawer/Rail：SurfaceContainerLow 柔和 Tonal 容器（无白高光线）。
            UiDrawPrimitives.DrawRoundedRect(navRect, T.NavigationSurface, T.NavigationCornerRadius);
        }

        public void DrawTitleBarBackground(Rect titleBar, float radius, bool titleOnly)
        {
            Color color = T.TitleBarSurface;
            // 当标题栏高度低于 2*radius 时，避免圆角被钳制到 height/2 与卡片外圆角产生方肩溢出；
            // 使用裁剪矩形只绘制卡片顶部圆角区域，再平直补齐标题栏下半部。
            float safeRadius = Mathf.Max(0f, radius);
            if (!titleOnly && safeRadius > 0.5f && titleBar.height < safeRadius * 2f)
            {
                float clipHeight = Mathf.Max(1f, titleBar.height);
                GUI.BeginGroup(new Rect(titleBar.x, titleBar.y, titleBar.width, clipHeight));
                try
                {
                    UiDrawPrimitives.DrawRoundedRect(new Rect(0f, 0f, titleBar.width, safeRadius * 2f), color, safeRadius);
                }
                finally
                {
                    GUI.EndGroup();
                }
                return;
            }
            UiDrawPrimitives.DrawRoundedRect(titleBar, color, safeRadius);
            if (!titleOnly && titleBar.height > safeRadius)
            {
                // 仅保留顶部圆角，底部与内容区平直衔接。
                UiDrawPrimitives.DrawRoundedRect(new Rect(titleBar.x, titleBar.yMax - safeRadius, titleBar.width, safeRadius), color, 0f);
            }
        }

        public void DrawTitleBarDivider(Rect innerCard, float y)
        {
            Color divider = UiThemeTokens.WithAlpha(T.Outline, 0.35f);
            UiDrawPrimitives.DrawRoundedRect(new Rect(innerCard.x, y, innerCard.width, 1f), divider, 0f);
        }

        public void DrawStyleToggleButton(Rect rect, string label, float hover, float pressed)
        {
            float radius = T.ButtonCornerRadiusFor(rect.height);
            Color bg = T.SurfaceContainerHigh;
            Color borderColor = UiThemeTokens.WithAlpha(T.Outline, 0.7f);
            UiDrawPrimitives.DrawRoundedRectOutline(rect, borderColor, radius, 1f, bg);
            float stateAlpha = Mathf.Max(hover * 0.08f, pressed * 0.12f);
            if (stateAlpha > 0.005f && rect.width > 2f && rect.height > 2f)
            {
                Color content = T.Primary;
                UiDrawPrimitives.DrawRoundedRect(rect.ContractedBy(1f), UiThemeTokens.WithAlpha(content, content.a * stateAlpha), Mathf.Max(0f, radius - 1f));
            }
            UiText.DrawLabel(rect, label, T.Primary, TextAnchor.MiddleCenter, GameFont.Small);
        }

        // ── 卡片 / 容器 ───────────────────────────────────────
        public void DrawCard(Rect rect, Color surfaceColor, float radius)
        {
            UiDrawPrimitives.DrawRoundedRect(rect, surfaceColor, radius);
        }

        public void DrawSurfaceTile(Rect rect, Color surfaceColor, float radius)
        {
            UiDrawPrimitives.DrawRoundedRect(rect, surfaceColor, radius);
        }

        public void DrawInteractiveHover(Rect rect, float radius, float hover, float pressed)
        {
            float strength = Mathf.Max(hover, pressed);
            if (strength <= 0.005f)
            {
                return;
            }
            Color layer = Color.Lerp(T.HoverStateLayer, T.PressedStateLayer, pressed);
            layer.a *= strength;
            UiDrawPrimitives.DrawRoundedRect(rect, layer, Mathf.Min(radius, T.CardCornerRadius));
        }

        // ── 导航 / 页签 ───────────────────────────────────────
        private static float NavIndicatorRadius(Rect itemRect, float expandT)
        {
            // 折叠 Rail 保持 56×32 完整胶囊；展开 Drawer 使用 Material 3 新版柔和圆角矩形。
            return Mathf.Lerp(T.NavPillCornerRadius, T.NavItemCornerRadius, expandT);
        }

        public void DrawNavIndicator(Rect navRect, Rect itemRect, float expandT, float alpha)
        {
            Rect compactPill = new Rect(itemRect.center.x - 28f, itemRect.y + 6f, 56f, 32f);
            Rect expandedPill = new Rect(itemRect.x, itemRect.y, itemRect.width, itemRect.height);
            Rect indicatorRect = UiDrawPrimitives.LerpRect(compactPill, expandedPill, expandT);
            float radius = NavIndicatorRadius(itemRect, expandT);
            Color activeBg = T.SecondaryContainer;
            activeBg.a *= alpha;
            UiDrawPrimitives.DrawRoundedRect(indicatorRect, activeBg, radius);
        }

        public void DrawNavItem(Rect itemRect, float expandT, float active, float hover, Texture2D glyph, string expandedLabel, string compactLabel, string badge)
        {
            // MD3 Navigation Drawer / Rail：选中指示器由 DrawNavIndicator 统一绘制（支持跨项平滑滑动）；
            // 本方法只负责 hover 叠层、图标与文字，图标左基准与全局左基准 16f 对齐。
            Rect compactPill = new Rect(itemRect.center.x - 28f, itemRect.y + 6f, 56f, 32f);
            Rect expandedPill = new Rect(itemRect.x, itemRect.y, itemRect.width, itemRect.height);
            Rect indicatorRect = UiDrawPrimitives.LerpRect(compactPill, expandedPill, expandT);
            float radius = NavIndicatorRadius(itemRect, expandT);

            if (hover > 0.005f && active < 0.995f)
            {
                Color hoverColor = T.HoverStateLayer;
                hoverColor.a *= hover * (1f - active);
                UiDrawPrimitives.DrawRoundedRect(indicatorRect, hoverColor, radius);
            }

            Color iconColor = Color.Lerp(T.OnSurfaceVariant, T.OnSecondaryContainer, active);
            Color labelColor = Color.Lerp(T.OnSurfaceVariant, T.OnSecondaryContainer, active);

            float iconX = Mathf.Lerp(compactPill.center.x - 12f, itemRect.x + 8f, expandT);
            float iconY = Mathf.Lerp(compactPill.y + 4f, itemRect.y + (itemRect.height - 24f) * 0.5f, expandT);
            UiDrawPrimitives.DrawGlyph(new Rect(iconX, iconY, 24f, 24f), glyph, iconColor);

            float expandedAlpha = Mathf.Clamp01((expandT - 0.35f) / 0.65f);
            float compactAlpha = Mathf.Clamp01(1f - expandT * 1.8f);
            if (expandedAlpha > 0.01f)
            {
                float badgeWidth = string.IsNullOrEmpty(badge) ? 0f : 36f;
                UiText.DrawLabelVerticallyCentered(
                    new Rect(itemRect.x + 42f, itemRect.y, Mathf.Max(20f, itemRect.width - 42f - badgeWidth - 8f), itemRect.height),
                    expandedLabel,
                    UiAnim.WithAlphaMul(labelColor, expandedAlpha),
                    TextAnchor.MiddleLeft,
                    GameFont.Small);
                if (!string.IsNullOrEmpty(badge))
                {
                    UiText.DrawLabelVerticallyCentered(
                        new Rect(itemRect.xMax - 10f - badgeWidth, itemRect.y, badgeWidth, itemRect.height),
                        badge,
                        UiAnim.WithAlphaMul(T.OnSecondaryContainer, expandedAlpha * 0.85f),
                        TextAnchor.MiddleRight,
                        GameFont.Small);
                }
            }
            if (compactAlpha > 0.01f)
            {
                // M3 Navigation Rail：文字居中显示在图标胶囊下方。
                UiText.DrawLabelVerticallyCentered(
                    new Rect(itemRect.x, compactPill.yMax + 2f, itemRect.width, 22f),
                    compactLabel,
                    UiAnim.WithAlphaMul(labelColor, compactAlpha),
                    TextAnchor.MiddleCenter,
                    GameFont.Tiny);
            }
        }

        public void DrawMasterDetailNavIndicator(Rect containerRect, Rect itemRect, float alpha)
        {
            Color activeBg = T.SecondaryContainer;
            activeBg.a *= alpha;
            UiDrawPrimitives.DrawRoundedRect(itemRect, activeBg, T.NavItemCornerRadius);
        }

        public void DrawMasterDetailNavItem(Rect itemRect, float active, float hover, string label)
        {
            if (hover > 0.005f && active < 0.995f)
            {
                Color hoverColor = T.HoverStateLayer;
                hoverColor.a *= hover * (1f - active);
                UiDrawPrimitives.DrawRoundedRect(itemRect, hoverColor, T.NavItemCornerRadius);
            }
            Color textColor = Color.Lerp(T.OnSurfaceVariant, T.OnSecondaryContainer, active);
            UiText.DrawLabelVerticallyCentered(
                new Rect(itemRect.x + 14f, itemRect.y, Mathf.Max(10f, itemRect.width - 28f), itemRect.height),
                label,
                textColor,
                TextAnchor.MiddleLeft,
                GameFont.Small);
        }

        public float TabGap => 0f;

        public void DrawTabStripBackground(Rect tabRow)
        {
            // MD3 Primary Tabs：底部全宽 1px OutlineVariant 分割线。
            UiDrawPrimitives.DrawRoundedRect(new Rect(tabRow.x, tabRow.yMax - 1f, tabRow.width, 1f), T.OutlineVariant, 0f);
        }

        public bool DrawTab(Rect rect, string label, bool selected, int animId)
        {
            // MD3 Primary Tabs：底色透明；激活指示条由 DrawTabIndicator 统一滑动绘制。
            float active = UiAnim.State(animId, selected, 18f);
            bool hovered = Mouse.IsOver(rect);
            float hover = UiAnim.State(animId + 500, hovered && !selected, 22f);
            float radius = T.ControlCornerRadius;
            if (hover > 0.005f && active < 0.995f)
            {
                Rect hoverRect = new Rect(rect.x + 2f, rect.y + 2f, Mathf.Max(1f, rect.width - 4f), Mathf.Max(1f, rect.height - 6f));
                UiDrawPrimitives.DrawRoundedRect(hoverRect, UiAnim.WithAlphaMul(T.HoverStateLayer, hover * (1f - active)), radius);
            }
            Color textColor = Color.Lerp(T.OnSurfaceVariant, T.Primary, active);
            UiText.DrawLabel(rect, label, textColor, TextAnchor.MiddleCenter, GameFont.Small);
            return Widgets.ButtonInvisible(rect);
        }

        public float GetTabIndicatorWidth(Rect tabRect, string label)
        {
            float labelWidth = UiText.MeasureTextWidth(label, GameFont.Small);
            return Mathf.Clamp(labelWidth + 12f, 28f, Mathf.Max(28f, tabRect.width - 8f));
        }

        public void DrawTabIndicator(Rect tabRow, float centerX, float width, float alpha)
        {
            Rect bar = new Rect(centerX - width * 0.5f, tabRow.yMax - 4f, Mathf.Max(1f, width), 3f);
            UiDrawPrimitives.DrawRoundedRect(bar, UiThemeTokens.WithAlpha(T.Primary, T.Primary.a * alpha), bar.height * 0.5f);
        }

        // ── 指标卡 ────────────────────────────────────────────
        public void DrawMetricCard(Rect card, bool isTotal)
        {
            Color bg = isTotal ? T.SecondaryContainer : T.SurfaceContainer;
            UiDrawPrimitives.DrawRoundedRect(card, bg, T.MetricCardCornerRadius);
        }

        public Color MetricLabelColor(bool isTotal)
        {
            return isTotal ? T.OnSecondaryContainer : T.OnSurfaceVariant;
        }

        public Color MetricValueColor(bool isTotal)
        {
            return isTotal ? T.OnSecondaryContainer : T.OnSurface;
        }

        // ── 按钮 ──────────────────────────────────────────────
        public bool DrawButton(Rect rect, string label, bool emphasized, int animationId, bool enabled)
        {
            // MD3 —— 8~10 紧凑圆角；emphasized = Filled（Primary / OnPrimary），普通 = Filled Tonal（SecondaryContainer / OnSecondaryContainer）；
            //        State Layer 使用内容色 Hover 8% / Pressed 12%，无高光描边。
            float radius = T.ButtonCornerRadiusFor(rect.height);
            const int enabledAnimOffset = 50000;
            const int pressedAnimOffset = 60000;
            float enabledT = animationId >= 0
                ? UiAnim.State(animationId + enabledAnimOffset, enabled, 18f)
                : (enabled ? 1f : 0f);
            Color baseColor = emphasized
                ? Color.Lerp(T.SurfaceContainerHigh, T.Primary, enabledT)
                : Color.Lerp(T.SurfaceContainerHigh, T.SecondaryContainer, enabledT);
            Color contentColor = emphasized ? T.OnPrimary : T.OnSecondaryContainer;
            Color textColor = emphasized
                ? Color.Lerp(T.DisabledText, T.OnPrimary, enabledT)
                : Color.Lerp(T.DisabledText, T.OnSecondaryContainer, enabledT);
            UiDrawPrimitives.DrawRoundedRect(rect, baseColor, radius);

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
                UiDrawPrimitives.DrawRoundedRect(rect, stateColor, radius);
            }

            UiText.DrawLabel(rect, label, textColor, TextAnchor.MiddleCenter, GameFont.Small);
            return enabled && Widgets.ButtonInvisible(rect);
        }

        public bool DrawMiniButton(Rect rect, string label, bool enabled, int animationId)
        {
            // MD3 Outlined Button：Surface 透明感底色 + 1px Outline 描边 + Primary 内容色。
            const int enabledAnimOffset = 50000;
            float radius = T.ButtonCornerRadiusFor(rect.height);
            float enabledT = animationId >= 0
                ? UiAnim.State(animationId + enabledAnimOffset, enabled, 18f)
                : (enabled ? 1f : 0f);
            Color baseColor = T.Surface;
            Color contentColor = T.Primary;
            Color outline = UiThemeTokens.WithAlpha(T.Outline, T.Outline.a * enabledT);
            UiDrawPrimitives.DrawRoundedRectOutline(rect, outline, radius, 1f, baseColor);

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
            Color textColor = Color.Lerp(T.DisabledText, T.Primary, enabledT);
            UiText.DrawLabel(rect, label, textColor, TextAnchor.MiddleCenter, GameFont.Small);
            return enabled && Widgets.ButtonInvisible(rect);
        }

        // ── 开关 / 滑块 ───────────────────────────────────────
        public bool DrawToggleSwitch(Rect rect, bool value, int switchId, Color? backdrop, string onLabel, string offLabel)
        {
            // MD3 Switch —— 52×32 轨道：关态 SurfaceContainerHighest + 2px Outline + 16px 圆点；
            //                开态 Primary 填充（无描边）+ 24px OnPrimary 圆点 + 勾选图标；
            //                手柄带悬停 State Layer 光环与按压微放大。
            float animated = UiAnim.Bool(switchId, value, 18f);
            bool hovered = Mouse.IsOver(rect);
            bool pressedInput = hovered && Input.GetMouseButton(0);
            float hoverT = UiAnim.State(switchId + 7300, hovered, 22f);
            float pressedT = UiAnim.State(switchId + 7400, pressedInput, 32f);

            const float trackWidth = 52f;
            const float trackHeight = 32f;
            var track = new Rect(rect.x, rect.y + (rect.height - trackHeight) / 2f, trackWidth, trackHeight);
            Rect snappedTrack = UiDrawPrimitives.SnapRect(track);
            float snappedRadius = UiDrawPrimitives.SnapRadius(trackHeight / 2f, snappedTrack);
            Color trackFill = Color.Lerp(T.SurfaceContainerHighest, T.Primary, animated);
            if (animated < 0.995f)
            {
                Color outline = UiThemeTokens.WithAlpha(T.Outline, T.Outline.a * (1f - animated));
                if (outline.a > 0.004f)
                {
                    UiDrawPrimitives.DrawRoundedRectOutline(snappedTrack, outline, snappedRadius, 2f, trackFill);
                }
                else
                {
                    UiDrawPrimitives.DrawRoundedRectNoSnap(snappedTrack, trackFill, snappedRadius);
                }
            }
            else
            {
                UiDrawPrimitives.DrawRoundedRectNoSnap(snappedTrack, trackFill, snappedRadius);
            }

            float baseKnobSize = Mathf.Lerp(16f, 24f, animated);
            float knobSize = baseKnobSize + pressedT * 4f;
            float knobCenterX = Mathf.Lerp(snappedTrack.x + 16f, snappedTrack.xMax - 16f, animated);
            float knobCenterY = snappedTrack.center.y;

            float haloAlpha = Mathf.Max(hoverT * 0.10f, pressedT * 0.14f);
            if (haloAlpha > 0.004f)
            {
                const float haloSize = 40f;
                Rect haloRect = new Rect(knobCenterX - haloSize * 0.5f, knobCenterY - haloSize * 0.5f, haloSize, haloSize);
                Color haloColor = Color.Lerp(T.OnSurfaceVariant, T.Primary, animated);
                haloColor = UiThemeTokens.WithAlpha(haloColor, haloColor.a * haloAlpha);
                UiDrawPrimitives.DrawRoundedRect(haloRect, haloColor, haloSize * 0.5f);
            }

            var knob = new Rect(knobCenterX - knobSize * 0.5f, knobCenterY - knobSize * 0.5f, knobSize, knobSize);
            Rect snappedKnob = UiDrawPrimitives.SnapRect(knob);
            Color knobColor = Color.Lerp(T.Outline, T.OnPrimary, animated);
            UiDrawPrimitives.DrawRoundedRectNoSnap(snappedKnob, knobColor, UiDrawPrimitives.SnapRadius(knobSize / 2f, snappedKnob));
            if (animated > 0.35f && UiDrawPrimitives.CheckGlyph != null)
            {
                float glyphSize = Mathf.Min(16f, knobSize - 6f);
                float glyphAlpha = Mathf.Clamp01((animated - 0.35f) / 0.5f);
                Rect glyphRect = new Rect(
                    snappedKnob.center.x - glyphSize * 0.5f,
                    snappedKnob.center.y - glyphSize * 0.5f,
                    glyphSize,
                    glyphSize);
                UiDrawPrimitives.DrawGlyph(glyphRect, UiDrawPrimitives.CheckGlyph, UiThemeTokens.WithAlpha(T.Primary, glyphAlpha));
            }

            if (Widgets.ButtonInvisible(rect))
            {
                return !value;
            }
            return value;
        }

        public float DrawSlider(Rect rect, float value, float min, float max, int sliderId)
        {
            // MD3 Expressive Slider —— 8px 圆角轨道；竖直 4×22px Primary 药丸 Handle 与轨道留 4px gap；末端 4px Stop Indicator。
            const float trackInset = 3f;
            float trackLeft = rect.x + trackInset;
            float trackWidth = Mathf.Max(1f, rect.width - trackInset * 2f);
            float centerY = rect.y + rect.height / 2f;

            bool isMouseDrag = Event.current != null && Event.current.type == EventType.MouseDrag;
            bool mouseDown = GUI.enabled && Event.current != null && Event.current.type == EventType.MouseDown && Event.current.button == 0 && Mouse.IsOver(rect);
            bool consumed = false;
            if (!GUI.enabled && draggingSliderId == sliderId)
            {
                draggingSliderId = -1;
            }
            if (mouseDown)
            {
                draggingSliderId = sliderId;
            }
            if (draggingSliderId == sliderId && Event.current != null)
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

            float safeMin = float.IsFinite(min) ? min : 0f;
            float safeMax = float.IsFinite(max) && max > safeMin ? max : safeMin + 1f;
            float safeVal = float.IsPositiveInfinity(value) ? safeMax : (float.IsFinite(value) ? value : safeMin);
            float targetT = Mathf.Clamp01(Mathf.InverseLerp(safeMin, safeMax, safeVal));
            int animId = sliderId + 7700;
            if (isMouseDrag && draggingSliderId == sliderId)
            {
                UiAnim.ResetState(animId);
            }
            float t = UiAnim.Float(animId, targetT, 20f);

            const float trackHeight = 12f;
            bool isDraggingThis = draggingSliderId == sliderId;
            float handleWidth = isDraggingThis ? 2f : 4f;
            const float handleHeight = 26f;
            const float gap = 4f;
            float handleCenter = trackLeft + trackWidth * t;
            float trackTop = centerY - trackHeight / 2f;

            float activeWidth = handleCenter - gap - handleWidth * 0.5f - trackLeft;
            if (activeWidth > 0.5f)
            {
                UiDrawPrimitives.DrawRoundedRect(new Rect(trackLeft, trackTop, activeWidth, trackHeight), T.Primary, trackHeight / 2f);
            }
            float inactiveStart = handleCenter + gap + handleWidth * 0.5f;
            float inactiveWidth = trackLeft + trackWidth - inactiveStart;
            if (inactiveWidth > 0.5f)
            {
                UiDrawPrimitives.DrawRoundedRect(
                    new Rect(inactiveStart, trackTop, inactiveWidth, trackHeight),
                    T.SurfaceContainerHighest,
                    trackHeight / 2f);
            }

            const float stopSize = 4f;
            var stop = new Rect(trackLeft + trackWidth - stopSize - 2f, centerY - stopSize / 2f, stopSize, stopSize);
            Rect snappedStop = UiDrawPrimitives.SnapRect(stop);
            Color stopColor = t >= 0.999f ? T.OnPrimary : T.Primary;
            stopColor.a *= t >= 0.999f ? 0.85f : 0.75f;
            UiDrawPrimitives.DrawRoundedRectNoSnap(snappedStop, stopColor, UiDrawPrimitives.SnapRadius(stopSize / 2f, snappedStop));

            var handle = new Rect(handleCenter - handleWidth * 0.5f, centerY - handleHeight / 2f, handleWidth, handleHeight);
            UiDrawPrimitives.DrawRoundedRect(handle, T.Primary, handleWidth / 2f);
            return value;
        }

        public int DrawSegmentSlider(Rect rect, int value, int segmentCount, int sliderId)
        {
            int count = Mathf.Max(2, segmentCount);
            float centerY = rect.y + rect.height / 2f;
            float padX = 10f;
            var trackRect = new Rect(rect.x + padX, centerY - 6f, Mathf.Max(1f, rect.width - padX * 2f), 12f);
            float step = Mathf.Max(0.0001f, trackRect.width / (count - 1));

            // 交互：点击轨道任意位置吸附到最近档位（含拖动跟随）
            bool isMouseDrag = Event.current != null && Event.current.type == EventType.MouseDrag;
            bool mouseDown = GUI.enabled && Event.current != null && Event.current.type == EventType.MouseDown && Event.current.button == 0 && Mouse.IsOver(rect);
            bool consumed = false;
            if (!GUI.enabled && draggingSliderId == sliderId)
            {
                draggingSliderId = -1;
            }
            if (mouseDown)
            {
                draggingSliderId = sliderId;
            }
            if (draggingSliderId == sliderId && Event.current != null)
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

            int animId = sliderId + 7800;
            if (isMouseDrag && draggingSliderId == sliderId)
            {
                UiAnim.ResetState(animId);
            }
            float animated = Mathf.Clamp(UiAnim.Float(animId, value, 20f), 0f, count - 1);

            // 绘制：轨道（已选区段主色填充）+ 分段圆点（选中手柄平滑滑动）
            float trackRadius = trackRect.height * 0.5f;
            UiDrawPrimitives.DrawRoundedRect(trackRect, T.SurfaceContainerHighest, trackRadius);
            if (animated > 0.0001f)
            {
                UiDrawPrimitives.DrawRoundedRect(new Rect(trackRect.x, trackRect.y, step * animated, trackRect.height), T.Primary, trackRadius);
            }
            for (int i = 0; i < count; i++)
            {
                float dotX = trackRect.x + step * i;
                var dot = new Rect(dotX - 2f, centerY - 2f, 4f, 4f);
                Color dotColor = i <= animated + 0.01f ? T.OnPrimary : T.OnSurfaceVariant;
                dotColor.a *= 0.65f;
                UiDrawPrimitives.DrawRoundedRect(dot, dotColor, 2f);
            }
            var selectedHandle = new Rect(trackRect.x + step * animated - (draggingSliderId == sliderId ? 1f : 2f), centerY - 13f, draggingSliderId == sliderId ? 2f : 4f, 26f);
            UiDrawPrimitives.DrawRoundedRect(selectedHandle, T.Primary, selectedHandle.width * 0.5f);
            return value;
        }

        // ── 输入框 ────────────────────────────────────────────
        public void DrawTextFieldFrame(Rect rect, bool focused, bool valid, int fieldId)
        {
            // MD3 Tonal TextField —— 10px 柔和圆角胶囊，SurfaceContainerHighest 底色；未聚焦无硬边框，hover 亮 OutlineVariant，focus 2px Primary。
            float radius = T.InputCornerRadius;
            Color background = T.SurfaceContainerHighest;
            int animId = 1500000 + fieldId * 4;
            bool hovered = !focused && Mouse.IsOver(rect);
            Color targetBorder = !valid
                ? T.Error
                : (focused
                    ? T.Primary
                    : (hovered ? T.OutlineVariant : Color.clear));
            Color borderColor = UiAnim.Color(animId, targetBorder, 20f);
            float focusT = UiAnim.State(animId + 1, focused, 20f);
            float thickness = Mathf.Lerp(1f, T.FocusStrokeThickness, focusT);
            UiDrawPrimitives.DrawRoundedRect(rect, background, radius);
            if (borderColor.a > 0.01f)
            {
                UiDrawPrimitives.DrawRoundedRectOutline(rect, borderColor, radius, thickness, background);
            }
        }
    }
}
