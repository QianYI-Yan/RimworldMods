using MoonLightQoL.UiKit.Core;
using UnityEngine;
using Verse;

namespace MoonLightQoL.UiKit.Styles.Win10
{
    /// <summary>
    /// Windows 10 Dark（UWP / Fluent 1）专属渲染器：
    /// 全直角几何、纯平 #1F1F1F 导航 + #0C0C0C/#111111 内容平面、1px 分割线、
    /// 3×24px 贴边 Accent 竖条、Pivot 2px 下划线页签、44×20 胶囊开关、2px 轨道 + 8×24 竖条手柄滑块、
    /// 2px 全边框 TextBox 与 #2B2B2B + Reveal 2px 高亮边按钮。
    /// </summary>
    public sealed class Win10Renderer : IUiStyleRenderer
    {
        public static readonly Win10Renderer Instance = new Win10Renderer();

        private int draggingSliderId = -1;

        private static UiThemeTokens T => UiTheme.Tokens;

        private static Color Transparent => new Color(0f, 0f, 0f, 0f);

        private static float Round(float value)
        {
            return Mathf.Round(value);
        }

        // ── 外壳 / 层级 ───────────────────────────────────────
        public void DrawMainContentBackdrop(Rect mainRect)
        {
            UiDrawPrimitives.DrawRoundedRect(mainRect, T.Surface, 0f);
            float dividerX = Round(mainRect.x);
            float dividerY = Round(mainRect.y);
            float dividerHeight = Mathf.Max(1f, Round(mainRect.height));
            float dividerWidth = Mathf.Max(1f, Round(mainRect.width));
            // 主内容纯平面：仅以 1px rgba(255,255,255,0.08) 分割线与标题栏 / 左侧全高导航分隔。
            UiDrawPrimitives.DrawRoundedRect(new Rect(dividerX, dividerY, 1f, dividerHeight), T.OutlineVariant, 0f);
            UiDrawPrimitives.DrawRoundedRect(new Rect(dividerX, dividerY, dividerWidth, 1f), T.OutlineVariant, 0f);
        }

        public void DrawNavigationBackdrop(Rect navRect)
        {
            // 左侧导航栏全高纯平 #1F1F1F（无外框、无圆角）。
            UiDrawPrimitives.DrawRoundedRect(navRect, T.NavigationSurface, 0f);
        }

        public void DrawTitleBarBackground(Rect titleBar, float radius, bool titleOnly)
        {
            UiDrawPrimitives.DrawRoundedRect(titleBar, T.TitleBarSurface, 0f);
        }

        public void DrawTitleBarDivider(Rect innerCard, float y)
        {
            // Win10：标题栏与左侧导航同为 #1F1F1F 全高纯平无缝衔接，分割线由 DrawMainContentBackdrop 仅在主内容区绘制。
        }

        public void DrawStyleToggleButton(Rect rect, string label, float hover, float pressed)
        {
            Rect r = UiDrawPrimitives.SnapRect(rect);
            Color fill = Color.Lerp(T.ControlFill, Color.black, pressed * 0.22f);
            UiDrawPrimitives.DrawRoundedRectNoSnap(r, fill, 0f);
            UiDrawPrimitives.DrawRoundedRectOutline(r, new Color(1f, 1f, 1f, 0.16f), 0f, 1f, Transparent);
            if (hover > 0.005f)
            {
                UiDrawPrimitives.DrawRoundedRectOutline(r, new Color(1f, 1f, 1f, 0.45f * hover), 0f, 2f, Transparent);
            }
            UiText.DrawLabel(r, label, Color.Lerp(T.OnSurface, T.OnSurfaceVariant, pressed * 0.35f), TextAnchor.MiddleCenter, GameFont.Small);
        }

        // ── 卡片 / 容器 ───────────────────────────────────────
        public void DrawCard(Rect rect, Color surfaceColor, float radius)
        {
            Rect r = UiDrawPrimitives.SnapRect(rect);
            UiDrawPrimitives.DrawRoundedRectOutline(r, T.OutlineVariant, 0f, 1f, surfaceColor);
        }

        public void DrawSurfaceTile(Rect rect, Color surfaceColor, float radius)
        {
            Rect r = UiDrawPrimitives.SnapRect(rect);
            UiDrawPrimitives.DrawRoundedRectOutline(r, T.OutlineVariant, 0f, 1f, surfaceColor);
        }

        public void DrawInteractiveHover(Rect rect, float radius, float hover, float pressed)
        {
            if (hover <= 0.004f && pressed <= 0.004f)
            {
                return;
            }
            Rect r = UiDrawPrimitives.SnapRect(rect);
            float fillAlpha = 0.06f * hover + 0.03f * pressed;
            if (fillAlpha > 0.002f)
            {
                UiDrawPrimitives.DrawRoundedRectNoSnap(r, new Color(1f, 1f, 1f, fillAlpha), 0f);
            }
            float borderAlpha = 0.24f * hover + 0.10f * pressed;
            if (borderAlpha > 0.002f)
            {
                UiDrawPrimitives.DrawRoundedRectOutline(r, new Color(1f, 1f, 1f, borderAlpha), 0f, 1f, Transparent);
            }
        }

        // ── 导航 / 页签 ───────────────────────────────────────
        public void DrawNavIndicator(Rect navRect, Rect itemRect, float expandT, float alpha)
        {
            Rect bg = UiDrawPrimitives.SnapRect(new Rect(navRect.x, itemRect.y, navRect.width, itemRect.height));
            Color bgColor = T.SelectionFill;
            bgColor.a *= alpha;
            UiDrawPrimitives.DrawRoundedRectNoSnap(bg, bgColor, 0f);

            float barWidth = T.NavAccentBarWidth;
            float barHeight = T.NavAccentBarHeight;
            Rect accentBar = new Rect(
                Round(navRect.x),
                Round(itemRect.center.y - barHeight * 0.5f),
                barWidth,
                barHeight);
            UiDrawPrimitives.DrawRoundedRect(accentBar, UiThemeTokens.WithAlpha(T.Primary, T.Primary.a * alpha), 0f);
        }

        public void DrawNavItem(Rect itemRect, float expandT, float active, float hover, Texture2D glyph, string expandedLabel, string compactLabel, string badge)
        {
            Rect hoverRect = UiDrawPrimitives.SnapRect(itemRect);
            if (hover > 0.005f && active < 0.995f)
            {
                // Win10 NavigationView：悬停只给柔和浅亮填充，不画矩形白框；选中态由左侧 Accent 竖条 + 底色表达。
                Color hoverFill = T.HoverStateLayer;
                hoverFill.a *= hover * (1f - active);
                UiDrawPrimitives.DrawRoundedRectNoSnap(hoverRect, hoverFill, 0f);
            }

            Color iconColor = Color.Lerp(T.OnSurfaceVariant, T.OnSurface, active);
            Color labelColor = iconColor;
            float compactIconX = itemRect.center.x - 12f;
            // Win10 导航项热区为全宽（NavItemHorizontalInset = 0），内容仍统一对齐 16f 左基准线。
            float contentLeft = itemRect.x + UiTheme.LeftInset;
            float expandedIconX = contentLeft;
            float iconX = Mathf.Lerp(compactIconX, expandedIconX, expandT);
            float iconY = Mathf.Lerp(itemRect.y + 12f, itemRect.y + (itemRect.height - 24f) * 0.5f, expandT);
            Rect iconRect = new Rect(Round(iconX), Round(iconY), 24f, 24f);
            UiDrawPrimitives.DrawGlyph(iconRect, glyph, iconColor);

            float expandedAlpha = Mathf.Clamp01((expandT - 0.35f) / 0.65f);
            float compactAlpha = Mathf.Clamp01(1f - expandT * 1.8f);
            if (expandedAlpha > 0.01f)
            {
                float badgeWidth = string.IsNullOrEmpty(badge) ? 0f : 36f;
                float labelOffsetX = contentLeft - itemRect.x + 34f;
                UiText.DrawLabelVerticallyCentered(
                    new Rect(contentLeft + 34f, itemRect.y, Mathf.Max(20f, itemRect.width - labelOffsetX - badgeWidth - UiTheme.LeftInset), itemRect.height),
                    expandedLabel,
                    UiAnim.WithAlphaMul(labelColor, expandedAlpha),
                    TextAnchor.MiddleLeft,
                    GameFont.Small);
                if (!string.IsNullOrEmpty(badge))
                {
                    UiText.DrawLabelVerticallyCentered(
                        new Rect(itemRect.xMax - UiTheme.LeftInset - badgeWidth, itemRect.y, badgeWidth, itemRect.height),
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

        public void DrawMasterDetailNavIndicator(Rect containerRect, Rect itemRect, float alpha)
        {
            Rect bg = UiDrawPrimitives.SnapRect(new Rect(containerRect.x, itemRect.y, containerRect.width, itemRect.height));
            Color bgColor = T.SelectionFill;
            bgColor.a *= alpha;
            UiDrawPrimitives.DrawRoundedRectNoSnap(bg, bgColor, 0f);
            float barWidth = T.NavAccentBarWidth;
            float barHeight = T.NavAccentBarHeight;
            Rect accentBar = new Rect(
                Round(containerRect.x),
                Round(itemRect.center.y - barHeight * 0.5f),
                barWidth,
                barHeight);
            UiDrawPrimitives.DrawRoundedRect(accentBar, UiThemeTokens.WithAlpha(T.Primary, T.Primary.a * alpha), 0f);
        }

        public void DrawMasterDetailNavItem(Rect itemRect, float active, float hover, string label)
        {
            if (hover > 0.005f && active < 0.995f)
            {
                Color hoverFill = T.HoverStateLayer;
                hoverFill.a *= hover * (1f - active);
                UiDrawPrimitives.DrawRoundedRectNoSnap(UiDrawPrimitives.SnapRect(itemRect), hoverFill, 0f);
            }
            Color textColor = Color.Lerp(T.OnSurfaceVariant, T.OnSurface, active);
            UiText.DrawLabelVerticallyCentered(
                new Rect(itemRect.x + UiTheme.LeftInset, itemRect.y, Mathf.Max(10f, itemRect.width - UiTheme.LeftInset - 12f), itemRect.height),
                label,
                textColor,
                TextAnchor.MiddleLeft,
                GameFont.Small);
        }

        public float TabGap => 4f;

        public void DrawTabStripBackground(Rect tabRow)
        {
            // Win10 Pivot：无分段底槽、无边框页签头。
        }

        public bool DrawTab(Rect rect, string label, bool selected, int animId)
        {
            float active = UiAnim.State(animId, selected, 18f);
            bool hovered = Mouse.IsOver(rect);
            float hover = UiAnim.State(animId + 500, hovered && !selected, 22f);
            if (hover > 0.005f && active < 0.995f)
            {
                UiDrawPrimitives.DrawRoundedRect(rect, new Color(1f, 1f, 1f, 0.05f * hover * (1f - active)), 0f);
            }
            Color textColor = Color.Lerp(T.OnSurfaceVariant, T.OnSurface, active);
            UiText.DrawLabel(rect, label, textColor, TextAnchor.MiddleCenter, GameFont.Small);
            return Widgets.ButtonInvisible(rect);
        }

        public float GetTabIndicatorWidth(Rect tabRect, string label)
        {
            float labelWidth = UiText.MeasureTextWidth(label, GameFont.Small);
            return Mathf.Clamp(labelWidth + 16f, 24f, Mathf.Max(24f, tabRect.width - 8f));
        }

        public void DrawTabIndicator(Rect tabRow, float centerX, float width, float alpha)
        {
            float w = Mathf.Max(1f, Round(width));
            Rect bar = new Rect(Round(centerX - w * 0.5f), Round(tabRow.yMax - 2f), w, 2f);
            UiDrawPrimitives.DrawRoundedRect(bar, UiThemeTokens.WithAlpha(T.Primary, T.Primary.a * alpha), 0f);
        }

        // ── 指标卡 ────────────────────────────────────────────
        public void DrawMetricCard(Rect card, bool isTotal)
        {
            Color bg = isTotal ? T.SurfaceContainerHigh : T.SurfaceContainer;
            Rect r = UiDrawPrimitives.SnapRect(card);
            UiDrawPrimitives.DrawRoundedRectOutline(r, T.OutlineVariant, 0f, 1f, bg);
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
            return DrawWin10Button(rect, label, emphasized, animationId, enabled);
        }

        public bool DrawMiniButton(Rect rect, string label, bool enabled, int animationId)
        {
            return DrawWin10Button(rect, label, false, animationId, enabled);
        }

        private bool DrawWin10Button(Rect rect, string label, bool emphasized, int animationId, bool enabled)
        {
            const int enabledAnimOffset = 50000;
            const int pressedAnimOffset = 60000;
            float enabledT = animationId >= 0
                ? UiAnim.State(animationId + enabledAnimOffset, enabled, 18f)
                : (enabled ? 1f : 0f);
            bool hovered = enabled && Mouse.IsOver(rect);
            bool pressedInput = hovered && Input.GetMouseButton(0);
            float hover = animationId >= 0
                ? UiAnim.State(animationId, hovered, 22f)
                : (hovered ? 1f : 0f);
            float pressed = animationId >= 0
                ? UiAnim.State(animationId + pressedAnimOffset, pressedInput, 32f)
                : (pressedInput ? 1f : 0f);

            Color baseFill = emphasized ? T.AccentFill : T.ControlFill;
            if (emphasized)
            {
                baseFill = Color.Lerp(baseFill, T.AccentFillHover, hover * 0.85f);
                baseFill = Color.Lerp(baseFill, T.AccentFillPressed, pressed * 0.9f);
            }
            else
            {
                baseFill = Color.Lerp(baseFill, T.OnSurface, hover * 0.045f);
                if (pressed > 0.001f)
                {
                    baseFill = Color.Lerp(baseFill, Color.black, pressed * 0.35f);
                }
            }
            Color fill = Color.Lerp(T.SurfaceContainerHigh, baseFill, enabledT);
            Rect r = UiDrawPrimitives.SnapRect(rect);
            if (enabledT < 0.995f)
            {
                UiDrawPrimitives.DrawRoundedRectOutline(r, T.OutlineVariant, 0f, 1f, fill);
            }
            else
            {
                UiDrawPrimitives.DrawRoundedRectNoSnap(r, fill, 0f);
            }
            // UWP Dark 普通按钮默认无边框，仅 Hover 时浮现 2px 半透明 Reveal 边框。
            if (!emphasized && hover > 0.005f)
            {
                Color reveal = new Color(1f, 1f, 1f, 0.45f * hover * enabledT);
                UiDrawPrimitives.DrawRoundedRectOutline(r, reveal, 0f, 2f, Transparent);
            }
            Color textColor = Color.Lerp(T.DisabledText, emphasized ? T.OnPrimary : T.OnSurface, enabledT);
            UiText.DrawLabel(r, label, textColor, TextAnchor.MiddleCenter, GameFont.Small);
            return enabled && Widgets.ButtonInvisible(rect);
        }

        // ── 开关 / 滑块 ───────────────────────────────────────
        public bool DrawToggleSwitch(Rect rect, bool value, int switchId, Color? backdrop, string onLabel, string offLabel)
        {
            // Windows 10 ToggleSwitch：44×20 圆角胶囊轮廓（关态 2px 描边，开态 Accent 实心）+ 10px 圆形滑块；
            // 空间充足时在开关右侧显示本地化「开 / 关」。
            float animated = UiAnim.Bool(switchId, value, 18f);
            float hoverT = UiAnim.State(switchId + 7300, Mouse.IsOver(rect), 22f);
            float pressedT = UiAnim.State(switchId + 7400, Mouse.IsOver(rect) && Input.GetMouseButton(0), 32f);

            const float trackWidth = 44f;
            const float trackHeight = 20f;
            Rect track = new Rect(rect.x, Round(rect.y + (rect.height - trackHeight) * 0.5f), trackWidth, trackHeight);
            Rect snappedTrack = UiDrawPrimitives.SnapRect(track);
            float radius = trackHeight * 0.5f;
            // Windows 10 Dark：关闭态为深灰 #2B2B2B 轨道 + 亮描边 + 浅色圆形滑块；开启态为 Accent #0078D7 实心，
            // 开态悬停提亮到 #1A88E0、按下加深。
            Color offFill = Color.Lerp(T.ControlFill, T.OnSurface, hoverT * 0.06f);
            Color onFill = Color.Lerp(T.AccentFill, T.AccentFillHover, hoverT * 0.95f);
            onFill = Color.Lerp(onFill, T.AccentFillPressed, pressedT * 0.85f);
            Color trackFill = Color.Lerp(offFill, onFill, animated);
            if (animated < 0.995f)
            {
                Color outline = Color.Lerp(T.OnSurface, T.AccentFill, animated);
                float outlineAlpha = Mathf.Lerp(0.78f + 0.10f * hoverT, 0f, animated);
                UiDrawPrimitives.DrawRoundedRectOutline(
                    snappedTrack,
                    UiThemeTokens.WithAlpha(outline, outlineAlpha),
                    UiDrawPrimitives.SnapRadius(radius, snappedTrack),
                    2f,
                    trackFill);
            }
            else
            {
                UiDrawPrimitives.DrawRoundedRectNoSnap(snappedTrack, trackFill, UiDrawPrimitives.SnapRadius(radius, snappedTrack));
            }

            const float knobSize = 10f;
            float knobCenterX = Mathf.Lerp(track.x + 5f + knobSize * 0.5f, track.xMax - 5f - knobSize * 0.5f, animated);
            Rect knob = new Rect(Round(knobCenterX - knobSize * 0.5f), Round(track.center.y - knobSize * 0.5f), knobSize, knobSize);
            Rect snappedKnob = UiDrawPrimitives.SnapRect(knob);
            Color knobColor = Color.Lerp(T.OnSurfaceVariant, T.OnSurface, Mathf.Max(animated, hoverT * 0.6f));
            UiDrawPrimitives.DrawRoundedRectNoSnap(snappedKnob, knobColor, UiDrawPrimitives.SnapRadius(knobSize * 0.5f, snappedKnob));

            if (!string.IsNullOrEmpty(onLabel) || !string.IsNullOrEmpty(offLabel))
            {
                float onWidth = string.IsNullOrEmpty(onLabel) ? 0f : UiText.MeasureTextWidth(onLabel, GameFont.Small);
                float offWidth = string.IsNullOrEmpty(offLabel) ? 0f : UiText.MeasureTextWidth(offLabel, GameFont.Small);
                float labelWidth = Mathf.Max(onWidth, offWidth);
                float labelX = track.xMax + 8f;
                if (labelWidth > 0f && labelX + labelWidth <= rect.xMax + 0.5f)
                {
                    Rect labelRect = new Rect(Round(labelX), rect.y, Mathf.Ceil(labelWidth), rect.height);
                    if (!string.IsNullOrEmpty(offLabel) && animated < 0.995f)
                    {
                        UiText.DrawLabel(labelRect, offLabel, UiAnim.WithAlphaMul(T.OnSurface, 1f - animated), TextAnchor.MiddleLeft, GameFont.Small);
                    }
                    if (!string.IsNullOrEmpty(onLabel) && animated > 0.005f)
                    {
                        UiText.DrawLabel(labelRect, onLabel, UiAnim.WithAlphaMul(T.OnSurface, animated), TextAnchor.MiddleLeft, GameFont.Small);
                    }
                }
            }

            if (Widgets.ButtonInvisible(rect))
            {
                return !value;
            }
            return value;
        }

        public float DrawSlider(Rect rect, float value, float min, float max, int sliderId)
        {
            // Windows 10 Slider：2px 利落横轨 + 8×24 竖条手柄（hover 提亮为纯白）；点击跳转平滑，直接拖拽直跟。
            const float handleWidth = 8f;
            const float handleHeight = 24f;
            float trackLeft = rect.x + handleWidth * 0.5f;
            float trackWidth = Mathf.Max(1f, rect.width - handleWidth);
            float centerY = rect.y + rect.height * 0.5f;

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

            bool hovered = Mouse.IsOver(rect);
            bool dragging = draggingSliderId == sliderId;
            float hoverT = UiAnim.State(sliderId + 7500, hovered || dragging, 22f);
            float pressT = UiAnim.State(sliderId + 7600, dragging, 28f);

            float trackY = Round(centerY - 1f);
            Rect trackRect = new Rect(Round(trackLeft), trackY, Mathf.Max(1f, Round(trackWidth)), 2f);
            UiDrawPrimitives.DrawRoundedRect(trackRect, new Color(1f, 1f, 1f, 0.28f + 0.10f * hoverT), 0f);
            float handleCenter = trackLeft + trackWidth * t;
            float activeWidth = handleCenter - trackLeft;
            if (activeWidth > 0.5f)
            {
                UiDrawPrimitives.DrawRoundedRect(
                    new Rect(Round(trackLeft), trackY, Mathf.Max(1f, Round(activeWidth)), 2f),
                    Color.Lerp(T.AccentFill, T.AccentFillHover, pressT * 0.5f),
                    0f);
            }
            // UWP Slider Handle：8×24px 圆角胶囊竖条（radius 4），默认 Accent #0078D7，Hover 提亮纯白。
            Color handleColor = Color.Lerp(T.AccentFill, T.OnSurface, hoverT);
            Rect handleRect = new Rect(Round(handleCenter - handleWidth * 0.5f), Round(centerY - handleHeight * 0.5f), handleWidth, handleHeight);
            UiDrawPrimitives.DrawRoundedRect(handleRect, handleColor, 4f);
            return value;
        }

        public int DrawSegmentSlider(Rect rect, int value, int segmentCount, int sliderId)
        {
            int count = Mathf.Max(2, segmentCount);
            float centerY = rect.y + rect.height * 0.5f;
            float padX = 10f;
            Rect trackRect = new Rect(Round(rect.x + padX), Round(centerY - 1f), Mathf.Max(1f, Round(rect.width - padX * 2f)), 2f);
            float step = Mathf.Max(0.0001f, trackRect.width / (count - 1));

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

            UiDrawPrimitives.DrawRoundedRect(trackRect, new Color(1f, 1f, 1f, 0.28f), 0f);
            if (animated > 0.0001f)
            {
                UiDrawPrimitives.DrawRoundedRect(
                    new Rect(trackRect.x, trackRect.y, Mathf.Max(1f, Round(step * animated)), trackRect.height),
                    T.AccentFill,
                    0f);
            }
            for (int i = 0; i < count; i++)
            {
                float x = Round(trackRect.x + step * i);
                Rect tick = new Rect(x - 1f, Round(centerY - 6f), 2f, 12f);
                UiDrawPrimitives.DrawRoundedRect(tick, T.OnSurfaceVariant, 0f);
            }
            float selectedX = Round(trackRect.x + step * animated);
            float segmentHover = UiAnim.State(sliderId + 7900, Mouse.IsOver(rect) || draggingSliderId == sliderId, 22f);
            Color selectedColor = Color.Lerp(T.AccentFill, T.OnSurface, segmentHover);
            Rect selectedTick = new Rect(selectedX - 4f, Round(centerY - 12f), 8f, 24f);
            UiDrawPrimitives.DrawRoundedRect(selectedTick, selectedColor, 4f);
            return value;
        }

        // ── 输入框 ────────────────────────────────────────────
        public void DrawTextFieldFrame(Rect rect, bool focused, bool valid, int fieldId)
        {
            // Windows 10 TextBox：直角 0 圆角，底色走 Token，常态 1px 描边 + Focus 2px Primary；hover / focus / error 平滑过渡。
            Rect r = UiDrawPrimitives.SnapRect(rect);
            Color background = T.SurfaceContainerLowest;
            int animId = 1500000 + fieldId * 4;
            bool hovered = !focused && Mouse.IsOver(rect);
            float hoverT = UiAnim.State(animId, hovered, 22f);
            float focusT = UiAnim.State(animId + 1, focused, 20f);
            float errorT = UiAnim.State(animId + 2, !valid, 22f);
            Color baseBorder = Color.Lerp(T.ControlStroke, T.ControlStrongStroke, hoverT);
            Color focusBorder = Color.Lerp(baseBorder, T.Primary, focusT);
            Color border = Color.Lerp(focusBorder, T.Error, errorT);
            float thickness = Mathf.Lerp(1f, T.FocusStrokeThickness, focusT);
            UiDrawPrimitives.DrawRoundedRectOutline(r, border, 0f, thickness, background);
        }
    }
}
