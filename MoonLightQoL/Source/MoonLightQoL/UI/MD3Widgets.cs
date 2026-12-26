using System.Collections.Generic;
using UnityEngine;
using Verse;

namespace MoonLightQoL.UI
{
    // ═══════════════════════════════════════════════════
    // MD3 基础绘制控件：圆角矩形、卡片、hover 状态层
    // 使用预生成的圆角矩形纹理 + 九宫格拉伸实现圆角，
    // 避免依赖 Unity 原生 GUI 皮肤。
    // ═══════════════════════════════════════════════════
    [StaticConstructorOnStartup]
    public static class MD3Widgets
    {
        // 圆角矩形纹理：64x64，四角圆角半径 16（采样基准）。
        // StaticConstructorOnStartup 保证静态字段在游戏启动时于主线程初始化，
        // 满足 Unity 纹理必须主线程创建的要求（消除 RimWorld 启动警告）
        private const int TextureSize = 64;
        private const float TextureCorner = 16f;

        private static readonly Texture2D roundedRectTexture = CreateRoundedRectTexture();
        private static readonly Texture2D whiteTexture = CreateWhiteTexture();

        private static Texture2D CreateWhiteTexture()
        {
            var texture = new Texture2D(1, 1, TextureFormat.RGBA32, false);
            texture.SetPixel(0, 0, Color.white);
            texture.wrapMode = TextureWrapMode.Clamp;
            texture.filterMode = FilterMode.Point;
            texture.Apply();
            return texture;
        }

        // 垂直渐变纹理（滚动内容顶部/底部淡出遮罩）：
        // fadeTopTexture   —— 顶部不透明 → 向下渐透明（内容从顶部边缘淡入时遮挡硬截断）
        // fadeBottomTexture—— 底部不透明 → 向上渐透明（内容从底部边缘淡出时遮挡硬截断）
        private static readonly Texture2D fadeTopTexture = CreateFadeTexture(opaqueAtBottom: false);
        private static readonly Texture2D fadeBottomTexture = CreateFadeTexture(opaqueAtBottom: true);

        /// <summary>生成 1x16 垂直渐变遮罩纹理（pixels[0] 为纹理底部，GUI 中显示在 rect 底部）。</summary>
        private static Texture2D CreateFadeTexture(bool opaqueAtBottom)
        {
            const int height = 16;
            var texture = new Texture2D(1, height, TextureFormat.RGBA32, false);
            var pixels = new Color[height];
            for (int y = 0; y < height; y++)
            {
                float alpha = opaqueAtBottom ? (height - 1 - y) / (float)(height - 1) : y / (float)(height - 1);
                pixels[y] = new Color(1f, 1f, 1f, alpha);
            }
            texture.SetPixels(pixels);
            texture.wrapMode = TextureWrapMode.Clamp;
            texture.filterMode = FilterMode.Bilinear;
            texture.Apply();
            return texture;
        }

        /// <summary>
        /// 绘制垂直渐变遮罩（用于滚动内容上下边缘淡出，避免内容被窗口边缘硬截断）。
        /// color 为遮罩色（通常取窗口表面色）；opaqueAtBottom=true 时底部不透明。
        /// </summary>
        public static void DrawVerticalFade(Rect rect, Color color, bool opaqueAtBottom)
        {
            Color oldColor = GUI.color;
            GUI.color = color;
            GUI.DrawTexture(rect, opaqueAtBottom ? fadeBottomTexture : fadeTopTexture);
            GUI.color = oldColor;
        }

        /// <summary>
        /// 绘制圆角矩形描边：先整块填充 outlineColor，再用 fillColor 内缩覆盖中间，留出描边环。
        /// 用于窗口外框上下左右描边（MD3 Outline token）。
        /// </summary>
        public static void DrawRoundedRectOutline(Rect rect, Color outlineColor, float radius, float thickness, Color fillColor)
        {
            Rect snapped = SnapRect(rect);
            float snappedRadius = SnapRadius(radius, snapped);
            DrawRoundedRectNoSnap(snapped, outlineColor, snappedRadius);
            int inset = Mathf.Max(1, Mathf.RoundToInt(thickness));
            float innerWidth = snapped.width - inset * 2f;
            float innerHeight = snapped.height - inset * 2f;
            if (innerWidth < 1f || innerHeight < 1f)
            {
                return;
            }
            Rect inner = new Rect(snapped.x + inset, snapped.y + inset, innerWidth, innerHeight);
            DrawRoundedRectNoSnap(inner, fillColor, Mathf.Max(0f, snappedRadius - inset));
        }

        /// <summary>
        /// 生成四角圆角矩形纹理：中心与边全不透明，四角按到圆心的距离场
        /// 计算 alpha，得到平滑圆角遮罩。
        /// </summary>
        private static Texture2D CreateRoundedRectTexture()
        {
            var texture = new Texture2D(TextureSize, TextureSize, TextureFormat.RGBA32, mipChain: false);
            var pixels = new Color[TextureSize * TextureSize];
            for (int y = 0; y < TextureSize; y++)
            {
                for (int x = 0; x < TextureSize; x++)
                {
                    pixels[y * TextureSize + x] = new Color(1f, 1f, 1f, CornerAlphaAt(x, y));
                }
            }
            texture.SetPixels(pixels);
            texture.wrapMode = TextureWrapMode.Clamp;
            texture.filterMode = FilterMode.Bilinear;
            texture.Apply();
            return texture;
        }

        /// <summary>计算纹理中某像素的圆角遮罩 alpha（0~1）。</summary>
        private static float CornerAlphaAt(int x, int y)
        {
            return CornerAlphaAt(x, y, TextureCorner);
        }

        /// <summary>计算纹理中某像素的圆角遮罩 alpha（0~1，radius 为圆角半径）。</summary>
        private static float CornerAlphaAt(int x, int y, float radius)
        {
            float dx = 0f;
            float dy = 0f;
            bool insideCorner = true;

            if (x < radius && y < radius)
            {
                dx = radius - x;
                dy = radius - y;
            }
            else if (x >= TextureSize - radius && y < radius)
            {
                dx = x - (TextureSize - radius);
                dy = radius - y;
            }
            else if (x < radius && y >= TextureSize - radius)
            {
                dx = radius - x;
                dy = y - (TextureSize - radius);
            }
            else if (x >= TextureSize - radius && y >= TextureSize - radius)
            {
                dx = x - (TextureSize - radius);
                dy = y - (TextureSize - radius);
            }
            else
            {
                insideCorner = false;
            }

            if (!insideCorner)
            {
                return 1f;
            }
            float distance = Mathf.Sqrt(dx * dx + dy * dy);
            return Mathf.Clamp01(radius - distance);
        }

        /// <summary>
        /// 绘制圆角矩形（九宫格拉伸，圆角形状保持正确）。
        /// </summary>
        public static void DrawRoundedRect(Rect rect, Color color, float radius)
        {
            Rect snapped = SnapRect(rect);
            DrawRoundedRectNoSnap(snapped, color, SnapRadius(radius, snapped));
        }

        public static Rect SnapRect(Rect rect)
        {
            if (rect.width < 1f || rect.height < 1f)
            {
                return rect;
            }
            // 对齐像素网格：九宫格切片在整数边界拼接，避免非整数坐标下亚像素采样产生 1px 接缝/重叠亮线
            float snapX = Mathf.Round(rect.x);
            float snapY = Mathf.Round(rect.y);
            float snapXMax = Mathf.Round(rect.xMax);
            float snapYMax = Mathf.Round(rect.yMax);
            if (snapXMax <= snapX)
            {
                snapXMax = snapX + 1f;
            }
            if (snapYMax <= snapY)
            {
                snapYMax = snapY + 1f;
            }
            return new Rect(snapX, snapY, snapXMax - snapX, snapYMax - snapY);
        }

        private static float SnapRadius(float radius, Rect snappedRect)
        {
            return Mathf.Clamp(Mathf.Round(radius), 0f, Mathf.Min(snappedRect.width, snappedRect.height) * 0.5f);
        }

        private static void DrawRoundedRectNoSnap(Rect rect, Color color, float radius)
        {
            if (rect.width < 1f || rect.height < 1f)
            {
                return;
            }

            Color oldColor = GUI.color;
            // 无圆角或连圆角都放不下时退化为实心矩形
            // （允许 width == radius*2 的胶囊形，如细滚动条两端半圆）
            if (radius <= 0f || rect.width < radius * 2f || rect.height < radius * 2f)
            {
                GUI.color = color;
                GUI.DrawTexture(rect, whiteTexture);
                GUI.color = oldColor;
                return;
            }

            float cornerUv = TextureCorner / TextureSize;
            float centerUv = 1f - cornerUv * 2f;

            GUI.color = color;

            // 中心主体（全实心，UV 任意）
            DrawTextureWithUv(new Rect(rect.x + radius, rect.y + radius, rect.width - radius * 2f, rect.height - radius * 2f),
                new Rect(cornerUv, cornerUv, centerUv, centerUv));
            // 四条边（GUI 纹理 v=0 在底部：目标顶部 ← v 大，目标底部 ← v 小）
            DrawTextureWithUv(new Rect(rect.x + radius, rect.y, rect.width - radius * 2f, radius),
                new Rect(cornerUv, 1f - cornerUv, centerUv, cornerUv));
            DrawTextureWithUv(new Rect(rect.x + radius, rect.yMax - radius, rect.width - radius * 2f, radius),
                new Rect(cornerUv, 0f, centerUv, cornerUv));
            DrawTextureWithUv(new Rect(rect.x, rect.y + radius, radius, rect.height - radius * 2f),
                new Rect(0f, cornerUv, cornerUv, centerUv));
            DrawTextureWithUv(new Rect(rect.xMax - radius, rect.y + radius, radius, rect.height - radius * 2f),
                new Rect(1f - cornerUv, cornerUv, cornerUv, centerUv));
            // 四角：圆角尖端必须朝外（目标角的外侧），
            // 目标左上角取纹理视觉左上角（v 方向已正确翻转）
            DrawTextureWithUv(new Rect(rect.x, rect.y, radius, radius),
                new Rect(0f, 1f - cornerUv, cornerUv, cornerUv));
            DrawTextureWithUv(new Rect(rect.xMax - radius, rect.y, radius, radius),
                new Rect(1f - cornerUv, 1f - cornerUv, cornerUv, cornerUv));
            DrawTextureWithUv(new Rect(rect.x, rect.yMax - radius, radius, radius),
                new Rect(0f, 0f, cornerUv, cornerUv));
            DrawTextureWithUv(new Rect(rect.xMax - radius, rect.yMax - radius, radius, radius),
                new Rect(1f - cornerUv, 0f, cornerUv, cornerUv));

            GUI.color = oldColor;
        }

        /// <summary>
        /// 绘制卡片：
        /// MD3 —— 无阴影、无高光描边，层级完全由 Tonal Surface 亮度阶梯（Low → Container → High）区分；
        /// Fluent 2 —— Win11 SettingsCard：1px rgba(255,255,255,0.06) 细描边 + 顶部 1px 极淡高光线，无黑阴影。
        /// </summary>
        public static void DrawCard(Rect rect, Color surfaceColor, float radius)
        {
            DrawSurfaceCard(rect, surfaceColor, radius);
        }

        /// <summary>卡片表面：MD3 纯 Tonal 填充；Fluent 1px OutlineVariant 描边 + 顶部高光线。</summary>
        public static void DrawSurfaceCard(Rect rect, Color surfaceColor, float radius)
        {
            if (Theme.MD3Theme.IsFluent)
            {
                radius = Mathf.Min(radius, Theme.MD3Theme.CardCornerRadius);
                DrawRoundedRectOutline(rect, Theme.MD3Theme.OutlineVariant, radius, 1f, surfaceColor);
                DrawFluentTopHighlight(rect, radius);
                return;
            }
            DrawRoundedRect(rect, surfaceColor, radius);
        }

        /// <summary>卡片内部列表项 / 面板表面：MD3 纯 Tonal 填充；Fluent 1px 细描边 + 顶部高光线。</summary>
        public static void DrawSurfaceTile(Rect rect, Color surfaceColor, float radius)
        {
            if (Theme.MD3Theme.IsFluent)
            {
                radius = Mathf.Min(radius, Theme.MD3Theme.CardCornerRadius);
                DrawRoundedRectOutline(rect, Theme.MD3Theme.OutlineVariant, radius, 1f, surfaceColor);
                DrawFluentTopHighlight(rect, radius);
                return;
            }
            DrawRoundedRect(rect, surfaceColor, radius);
        }

        /// <summary>Fluent 控件顶部 1px 极淡高光线（WinUI 3 微亮描边质感）。</summary>
        public static void DrawFluentTopHighlight(Rect rect, float radius)
        {
            if (rect.width <= 10f || rect.height <= 3f)
            {
                return;
            }
            float inset = Mathf.Min(radius, rect.width * 0.25f);
            float width = rect.width - inset * 2f - 2f;
            if (width <= 2f)
            {
                return;
            }
            DrawRoundedRect(new Rect(rect.x + inset + 1f, rect.y + 1f, width, 1f), Theme.MD3Theme.CardHighlight, 0.5f);
        }

        /// <summary>
        /// 绘制 hover 状态层（M3 规范：内容色 OnSurface @ 8%）。
        /// </summary>
        public static void DrawHoverState(Rect rect, float radius)
        {
            DrawRoundedRect(rect, Theme.MD3Theme.HoverStateLayer, radius);
        }

        // 当前正在拖动的滚动条滑块 id（-1 表示无），避免多个滚动条拖动互相冲突
        private static int draggingScrollbarId = -1;

        /// <summary>
        /// MD3 滚动视口：隐藏原版默认滚动条（太丑），由 EndScrollView 绘制 MD3 细滚动条。
        /// </summary>
        public static void MD3BeginScrollView(Rect viewRect, ref Vector2 scrollPosition, Rect contentRect)
        {
            Widgets.BeginScrollView(viewRect, ref scrollPosition, contentRect, showScrollbars: false);
        }

        /// <summary>
        /// 结束 MD3 滚动视口并绘制 MD3 细滚动条（轨道 + 滑块，支持拖动）。
        /// scrollbarId 用于区分多个滚动条；cornerInset 为轨道上下缩进（避开圆角）。
        /// </summary>
        public static void MD3EndScrollView(Rect viewRect, ref Vector2 scrollPosition, float contentHeight, int scrollbarId, float cornerInset)
        {
            Widgets.EndScrollView();
            MD3Scrollbar(viewRect, ref scrollPosition, contentHeight, scrollbarId, cornerInset);
        }

        /// <summary>
        /// MD3 自定义细滚动条（替代 U3D 默认滚动条）：轨道贴右缘、上下缩进避开圆角，
        /// 支持按住滑块拖动。仅在内容超出视口时显示。
        /// </summary>
        public static void MD3Scrollbar(Rect viewRect, ref Vector2 scrollPosition, float contentHeight, int scrollbarId, float cornerInset)
        {
            bool shouldShow = contentHeight > viewRect.height + 0.5f;
            int visibilityAnimId = 70000 + scrollbarId;
            int dragAnimId = 71000 + scrollbarId;
            float visibility = UiAnim.State(visibilityAnimId, shouldShow, 18f);
            if (!shouldShow && draggingScrollbarId == scrollbarId)
            {
                draggingScrollbarId = -1;
            }
            float drag = UiAnim.State(dragAnimId, shouldShow && draggingScrollbarId == scrollbarId, 22f);
            if (!shouldShow && visibility <= 0.005f)
            {
                return;
            }
            if (draggingScrollbarId != -1 && Event.current.type != EventType.MouseDown && !Input.GetMouseButton(0))
            {
                draggingScrollbarId = -1;
            }
            float trackTop = viewRect.y + cornerInset;
            float trackHeight = Mathf.Max(1f, viewRect.height - cornerInset * 2f);
            float safeContentHeight = Mathf.Max(1f, contentHeight);
            float thumbHeight = Mathf.Clamp(trackHeight * trackHeight / safeContentHeight, Mathf.Min(24f, trackHeight), trackHeight);
            float maxScroll = Mathf.Max(1f, contentHeight - viewRect.height);
            float scrollableTrack = Mathf.Max(1f, trackHeight - thumbHeight);
            float thumbOffset = scrollableTrack * Mathf.Clamp01(scrollPosition.y / maxScroll);
            var trackRect = new Rect(viewRect.xMax - Theme.MD3Theme.ScrollbarWidth - 3f, trackTop, Theme.MD3Theme.ScrollbarWidth, trackHeight);
            var thumbRect = new Rect(trackRect.x, trackRect.y + thumbOffset, Theme.MD3Theme.ScrollbarWidth, thumbHeight);

            // 按下滑块开始拖动；只在实际拖动时更新位置，避免松手在窗口外后状态残留导致下一次点击跳转
            if (shouldShow && Event.current.type == EventType.MouseDown && Event.current.button == 0 && Mouse.IsOver(thumbRect))
            {
                draggingScrollbarId = scrollbarId;
                Event.current.Use();
            }
            if (draggingScrollbarId == scrollbarId)
            {
                if (Event.current.type == EventType.MouseDrag)
                {
                    float mouseY = Event.current.mousePosition.y;
                    float newOffset = mouseY - trackRect.y - thumbHeight / 2f;
                    float clampedOffset = Mathf.Clamp(newOffset, 0f, scrollableTrack);
                    scrollPosition.y = clampedOffset / scrollableTrack * maxScroll;
                    Event.current.Use();
                }
                if (Event.current.type == EventType.MouseUp && Event.current.button == 0)
                {
                    draggingScrollbarId = -1;
                    Event.current.Use();
                }
                else if (Event.current.type == EventType.Repaint && !Input.GetMouseButton(0))
                {
                    draggingScrollbarId = -1;
                }
            }

            // 绘制（拖动颜色与显隐均平滑过渡）
            DrawRoundedRect(trackRect, UiAnim.WithAlphaMul(Theme.MD3Theme.ScrollbarTrack, visibility), Theme.MD3Theme.ScrollbarWidth / 2f);
            Color thumbColor = Color.Lerp(Theme.MD3Theme.ScrollbarThumb, Theme.MD3Theme.ScrollbarThumbDragging, drag);
            DrawRoundedRect(thumbRect, UiAnim.WithAlphaMul(thumbColor, visibility), Theme.MD3Theme.ScrollbarWidth / 2f);
        }

        // 当前正在拖动的滑块 id（-1 表示无），避免多个滑块拖动互相冲突
        private static int draggingSliderId = -1;

        // 滑动开关的圆点动画进度缓存（key 为开关 id）
        private static readonly Dictionary<int, float> switchAnimationProgress = new Dictionary<int, float>();

        /// <summary>
        /// 滑动开关（两套设计系统结构不同）：
        /// MD3 Switch —— 48×28 饱满轨道；关闭态 SurfaceContainerHighest + 2px Outline 描边 + 14px Outline 圆点；
        ///                开启态 Primary 填充（无描边）+ 22px OnPrimary 圆点 + 圆点内 Primary 勾选图标，圆点平滑缩放。
        /// WinUI 3 ToggleSwitch —— 40×20 修长轨道；关闭态透明/底色轨道 + 1px 强描边 + 12px 中性圆点；
        ///                开启态 Accent 填充 + 12px 深色圆点；Hover 时圆点平滑放大到 14px。
        /// 滑块与轨道颜色均有平滑动画（按未缩放时间推进，暂停时也生效）；点击返回切换后的值。
        /// </summary>
        public static bool MD3ToggleSwitch(Rect rect, bool value, int switchId, Color? backdrop = null)
        {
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
            bool fluent = Theme.MD3Theme.IsFluent;

            if (fluent)
            {
                const float trackWidth = 40f;
                const float trackHeight = 20f;
                var track = new Rect(rect.x, rect.y + (rect.height - trackHeight) / 2f, trackWidth, trackHeight);
                Rect snappedTrack = SnapRect(track);
                float snappedRadius = SnapRadius(trackHeight / 2f, snappedTrack);
                Color backdropColor = backdrop ?? Theme.MD3Theme.SurfaceContainer;
                Color strokeColor = Theme.MD3Theme.WithAlpha(
                    Theme.MD3Theme.ControlStrongStroke,
                    Theme.MD3Theme.ControlStrongStroke.a * (1f - animated));
                Color trackFill = Color.Lerp(backdropColor, Theme.MD3Theme.Primary, animated);
                if (animated < 0.995f && strokeColor.a > 0.004f)
                {
                    DrawRoundedRectNoSnap(snappedTrack, strokeColor, snappedRadius);
                    DrawRoundedRectNoSnap(
                        new Rect(snappedTrack.x + 1f, snappedTrack.y + 1f, snappedTrack.width - 2f, snappedTrack.height - 2f),
                        trackFill,
                        Mathf.Max(0f, snappedRadius - 1f));
                }
                else
                {
                    DrawRoundedRectNoSnap(snappedTrack, trackFill, snappedRadius);
                }

                float dotSize = Mathf.Lerp(12f, 14f, hoverT);
                float dotX = track.x + 4f + (track.width - 12f - 8f) * animated - (dotSize - 12f) * 0.5f;
                var dot = new Rect(dotX, track.y + (track.height - dotSize) / 2f, dotSize, dotSize);
                Rect snappedDot = SnapRect(dot);
                Color dotColor = Color.Lerp(Theme.MD3Theme.OnSurfaceVariant, Theme.MD3Theme.OnPrimary, animated);
                DrawRoundedRectNoSnap(snappedDot, dotColor, SnapRadius(dotSize / 2f, snappedDot));
            }
            else
            {
                const float trackWidth = 48f;
                const float trackHeight = 28f;
                var track = new Rect(rect.x, rect.y + (rect.height - trackHeight) / 2f, trackWidth, trackHeight);
                Rect snappedTrack = SnapRect(track);
                float snappedRadius = SnapRadius(trackHeight / 2f, snappedTrack);
                Color trackFill = Color.Lerp(Theme.MD3Theme.SurfaceContainerHighest, Theme.MD3Theme.Primary, animated);
                if (animated < 0.995f)
                {
                    Color outline = Theme.MD3Theme.WithAlpha(Theme.MD3Theme.Outline, Theme.MD3Theme.Outline.a * (1f - animated));
                    if (outline.a > 0.004f)
                    {
                        DrawRoundedRectOutline(snappedTrack, outline, snappedRadius, 2f, trackFill);
                    }
                    else
                    {
                        DrawRoundedRectNoSnap(snappedTrack, trackFill, snappedRadius);
                    }
                }
                else
                {
                    DrawRoundedRectNoSnap(snappedTrack, trackFill, snappedRadius);
                }

                float knobSize = Mathf.Lerp(14f, 22f, animated);
                float knobCenterX = Mathf.Lerp(track.x + 6f + knobSize * 0.5f, track.xMax - 3f - knobSize * 0.5f, animated);
                var knob = new Rect(knobCenterX - knobSize * 0.5f, track.center.y - knobSize * 0.5f, knobSize, knobSize);
                Rect snappedKnob = SnapRect(knob);
                Color knobColor = Color.Lerp(Theme.MD3Theme.Outline, Theme.MD3Theme.OnPrimary, animated);
                DrawRoundedRectNoSnap(snappedKnob, knobColor, SnapRadius(knobSize / 2f, snappedKnob));
                if (animated > 0.35f && PanelGlyphs.Check != null)
                {
                    float glyphSize = Mathf.Min(14f, knobSize - 4f);
                    float glyphAlpha = Mathf.Clamp01((animated - 0.35f) / 0.5f);
                    Rect glyphRect = new Rect(
                        snappedKnob.center.x - glyphSize * 0.5f,
                        snappedKnob.center.y - glyphSize * 0.5f,
                        glyphSize,
                        glyphSize);
                    Color oldColor = GUI.color;
                    GUI.color = Theme.MD3Theme.WithAlpha(Theme.MD3Theme.Primary, glyphAlpha);
                    GUI.DrawTexture(glyphRect, PanelGlyphs.Check);
                    GUI.color = oldColor;
                }
            }

            if (Widgets.ButtonInvisible(rect))
            {
                return !value;
            }
            return value;
        }

        /// <summary>
        /// 滑块（两套设计系统结构不同）：
        /// MD3 Expressive Slider —— 8px 圆角轨道（激活 Primary / 未激活 SurfaceContainerHighest）；
        ///                竖直 4×22px Primary 圆角药丸 Handle，与轨道左右留 4px gap；未激活轨道末端 4px Stop Indicator 圆点。
        /// WinUI 3 Slider —— 4px 细轨道；双层圆形 Thumb：18px 中性浅色外环 + 10px Accent 内芯
        ///                （Hover 内芯放大 12px，拖动缩小 8px）。支持点击轨道跳转与拖动。
        /// </summary>
        public static float MD3Slider(Rect rect, float value, float min, float max, int sliderId)
        {
            float t = Mathf.InverseLerp(min, max, value);
            bool fluent = Theme.MD3Theme.IsFluent;
            const float md3TrackInset = 3f;
            float trackLeft = fluent ? rect.x : rect.x + md3TrackInset;
            float trackWidth = Mathf.Max(1f, rect.width - (fluent ? 0f : md3TrackInset * 2f));
            float centerY = rect.y + rect.height / 2f;
            bool dragging = draggingSliderId == sliderId;
            bool hovered = Mouse.IsOver(rect);

            if (fluent)
            {
                const float trackHeight = 4f;
                var fluentTrack = new Rect(trackLeft, centerY - trackHeight / 2f, trackWidth, trackHeight);
                DrawRoundedRect(fluentTrack, Theme.MD3Theme.SurfaceContainerHighest, 2f);
                var fill = new Rect(fluentTrack.x, fluentTrack.y, fluentTrack.width * t, fluentTrack.height);
                if (fill.width > 1f)
                {
                    DrawRoundedRect(fill, Theme.MD3Theme.Primary, 2f);
                }
                float hoverT = UiAnim.State(sliderId + 7500, hovered || dragging, 22f);
                float dragT = UiAnim.State(sliderId + 7600, dragging, 28f);
                float innerSize = Mathf.Lerp(Mathf.Lerp(10f, 12f, hoverT), 8f, dragT);
                float centerX = fluentTrack.x + fluentTrack.width * t;
                const float outerSize = 18f;
                Rect outer = new Rect(centerX - outerSize / 2f, centerY - outerSize / 2f, outerSize, outerSize);
                Rect snappedOuter = SnapRect(outer);
                DrawRoundedRectNoSnap(snappedOuter, Theme.MD3Theme.OnSurfaceVariant, SnapRadius(outerSize / 2f, snappedOuter));
                Rect inner = new Rect(centerX - innerSize / 2f, centerY - innerSize / 2f, innerSize, innerSize);
                Rect snappedInner = SnapRect(inner);
                DrawRoundedRectNoSnap(snappedInner, Theme.MD3Theme.Primary, SnapRadius(innerSize / 2f, snappedInner));
            }
            else
            {
                const float trackHeight = 8f;
                const float handleWidth = 4f;
                const float handleHeight = 22f;
                const float gap = 4f;
                float handleCenter = trackLeft + trackWidth * t;
                float trackTop = centerY - trackHeight / 2f;

                float activeWidth = handleCenter - gap - handleWidth * 0.5f - trackLeft;
                if (activeWidth > 0.5f)
                {
                    DrawRoundedRect(new Rect(trackLeft, trackTop, activeWidth, trackHeight), Theme.MD3Theme.Primary, trackHeight / 2f);
                }
                float inactiveStart = handleCenter + gap + handleWidth * 0.5f;
                float inactiveWidth = trackLeft + trackWidth - inactiveStart;
                if (inactiveWidth > 0.5f)
                {
                    DrawRoundedRect(
                        new Rect(inactiveStart, trackTop, inactiveWidth, trackHeight),
                        Theme.MD3Theme.SurfaceContainerHighest,
                        trackHeight / 2f);
                }

                const float stopSize = 4f;
                var stop = new Rect(trackLeft + trackWidth - stopSize, centerY - stopSize / 2f, stopSize, stopSize);
                Rect snappedStop = SnapRect(stop);
                Color stopColor = t >= 0.999f ? Theme.MD3Theme.Primary : Theme.MD3Theme.OnSurfaceVariant;
                DrawRoundedRectNoSnap(snappedStop, stopColor, SnapRadius(stopSize / 2f, snappedStop));

                var handle = new Rect(handleCenter - handleWidth * 0.5f, centerY - handleHeight / 2f, handleWidth, handleHeight);
                DrawRoundedRect(handle, Theme.MD3Theme.Primary, handleWidth / 2f);
            }

            // 交互：点击轨道跳转 / 按住拖动
            bool mouseDown = Event.current.type == EventType.MouseDown && Event.current.button == 0 && Mouse.IsOver(rect);
            bool consumed = false;
            if (mouseDown)
            {
                draggingSliderId = sliderId;
                dragging = true;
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

        /// <summary>
        /// MD3 多段滑块（离散档位）：轨道 + 分段圆点，点击任意位置吸附到最近档位。
        /// 用于"排列组合"类离散选项（如滚动收起策略的 2×2 组合）。
        /// segmentCount 为档位数；返回 0~segmentCount-1 的新档位。
        /// </summary>
        public static int MD3SegmentSlider(Rect rect, int value, int segmentCount, int sliderId)
        {
            int count = Mathf.Max(2, segmentCount);
            float centerY = rect.y + rect.height / 2f;
            float padX = 10f;
            var trackRect = new Rect(rect.x + padX, centerY - 1f, Mathf.Max(1f, rect.width - padX * 2f), 2f);
            float step = Mathf.Max(0.0001f, trackRect.width / (count - 1));

            // 交互：点击轨道任意位置吸附到最近档位（含拖动跟随）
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

            // 绘制：轨道（已选区段主色填充）+ 分段圆点（当前档位高亮）
            if (Theme.MD3Theme.IsFluent)
            {
                DrawRoundedRect(trackRect, Theme.MD3Theme.SurfaceContainerHighest, 1f);
                if (value > 0)
                {
                    DrawRoundedRect(new Rect(trackRect.x, trackRect.y, step * value, trackRect.height), Theme.MD3Theme.Primary, 1f);
                }
                for (int i = 0; i < count; i++)
                {
                    bool selected = i == value;
                    float size = selected ? 12f : 10f;
                    var dot = new Rect(trackRect.x + step * i - size / 2f, centerY - size / 2f, size, size);
                    DrawRoundedRect(dot, selected ? Theme.MD3Theme.OnSurfaceVariant : Theme.MD3Theme.SurfaceContainerHighest, size / 2f);
                    if (selected)
                    {
                        DrawRoundedRect(dot.ContractedBy(3f), Theme.MD3Theme.Primary, 3f);
                    }
                }
            }
            else
            {
                DrawRoundedRect(trackRect, Theme.MD3Theme.SurfaceContainerHighest, 1f);
                if (value > 0)
                {
                    DrawRoundedRect(new Rect(trackRect.x, trackRect.y, step * value, trackRect.height), Theme.MD3Theme.Primary, 1f);
                }
                for (int i = 0; i < count; i++)
                {
                    var dot = new Rect(trackRect.x + step * i - 5f, centerY - 5f, 10f, 10f);
                    bool selected = i == value;
                    DrawRoundedRect(dot, selected ? Theme.MD3Theme.Primary : Theme.MD3Theme.SurfaceContainerHighest, 5f);
                    if (selected)
                    {
                        DrawRoundedRect(dot.ContractedBy(2f), Theme.MD3Theme.Surface, 3f);
                    }
                }
            }
            return value;
        }

        /// <summary>
        /// 按钮：
        /// MD3 —— 8~10 紧凑圆角；emphasized = Filled（Primary / OnPrimary），普通 = Filled Tonal（SecondaryContainer / OnSecondaryContainer）；
        ///        State Layer 使用内容色 Hover 8% / Pressed 12%，无高光描边。
        /// Fluent 2 / WinUI 3 —— 4px 圆角；emphasized = Accent 填充 + 顶部微亮边；普通 = 控件填充
        ///        + 1px Control Elevation Border（OutlineVariant 细描边 + 顶部 1px 微亮高光线），状态层内缩 1px 保留描边。
        /// 返回是否被点击。
        /// </summary>
        public static bool MD3Button(Rect rect, string label, bool emphasized = false, int animationId = -1, bool enabled = true)
        {
            float radius = Theme.MD3Theme.ButtonCornerRadius(rect.height);
            const int enabledAnimOffset = 50000;
            const int pressedAnimOffset = 60000;
            float enabledT = animationId >= 0
                ? UiAnim.State(animationId + enabledAnimOffset, enabled, 18f)
                : (enabled ? 1f : 0f);
            bool fluent = Theme.MD3Theme.IsFluent;
            Color baseColor;
            Color contentColor;
            Color textColor;
            if (fluent)
            {
                baseColor = emphasized
                    ? Color.Lerp(Theme.MD3Theme.SurfaceContainerHigh, Theme.MD3Theme.Primary, enabledT)
                    : Color.Lerp(Theme.MD3Theme.Surface, Theme.MD3Theme.ControlFill, enabledT);
                contentColor = emphasized ? Theme.MD3Theme.OnPrimary : Theme.MD3Theme.OnSurface;
                textColor = emphasized
                    ? Color.Lerp(Theme.MD3Theme.DisabledText, Theme.MD3Theme.OnPrimary, enabledT)
                    : Color.Lerp(Theme.MD3Theme.DisabledText, Theme.MD3Theme.OnSurface, enabledT);
            }
            else
            {
                baseColor = emphasized
                    ? Color.Lerp(Theme.MD3Theme.SurfaceContainerHigh, Theme.MD3Theme.Primary, enabledT)
                    : Color.Lerp(Theme.MD3Theme.SurfaceContainerHigh, Theme.MD3Theme.SecondaryContainer, enabledT);
                contentColor = emphasized ? Theme.MD3Theme.OnPrimary : Theme.MD3Theme.OnSecondaryContainer;
                textColor = emphasized
                    ? Color.Lerp(Theme.MD3Theme.DisabledText, Theme.MD3Theme.OnPrimary, enabledT)
                    : Color.Lerp(Theme.MD3Theme.DisabledText, Theme.MD3Theme.OnSecondaryContainer, enabledT);
            }
            bool fluentOutline = fluent && !emphasized;
            if (fluentOutline)
            {
                DrawRoundedRectOutline(rect, Theme.MD3Theme.OutlineVariant, radius, 1f, baseColor);
            }
            else
            {
                DrawRoundedRect(rect, baseColor, radius);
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
                Color stateColor = Theme.MD3Theme.WithAlpha(contentColor, contentColor.a * stateAlpha);
                if (fluentOutline)
                {
                    // 描边按钮状态层内缩 1px，保留 1px 细描边可见。
                    DrawRoundedRect(rect.ContractedBy(1f), stateColor, Mathf.Max(0f, radius - 1f));
                }
                else
                {
                    DrawRoundedRect(rect, stateColor, radius);
                }
            }
            if (fluent)
            {
                DrawFluentTopHighlight(rect, radius);
            }

            Color oldColor = GUI.color;
            GameFont oldFont = Text.Font;
            TextAnchor oldAnchor = Text.Anchor;
            bool oldWrap = Text.WordWrap;
            GUI.color = textColor;
            Text.Font = GameFont.Small;
            Text.Anchor = TextAnchor.MiddleCenter;
            Text.WordWrap = false;
            Widgets.Label(rect, label);
            GUI.color = oldColor;
            Text.Font = oldFont;
            Text.Anchor = oldAnchor;
            Text.WordWrap = oldWrap;
            return enabled && Widgets.ButtonInvisible(rect);
        }

        // 无边框透明文本输入样式（仅文字，背景与描边环由 MD3 自绘；文字/光标颜色跟随主题，每帧更新）
        private static GUIStyle md3TextFieldStyle;

        private static GUIStyle GetMd3TextFieldStyle()
        {
            if (md3TextFieldStyle == null)
            {
                md3TextFieldStyle = new GUIStyle(GUI.skin.textField)
                {
                    border = new RectOffset(0, 0, 0, 0),
                    margin = new RectOffset(0, 0, 0, 0),
                    padding = new RectOffset(0, 0, 0, 0),
                    alignment = TextAnchor.MiddleLeft,
                    wordWrap = false
                };
                // 去掉原版灰底 / 白框，只保留文字（背景与描边环由 MD3 自绘）
                md3TextFieldStyle.normal.background = null;
                md3TextFieldStyle.hover.background = null;
                md3TextFieldStyle.focused.background = null;
                md3TextFieldStyle.active.background = null;
            }
            md3TextFieldStyle.normal.textColor = Theme.MD3Theme.OnSurface;
            md3TextFieldStyle.focused.textColor = Theme.MD3Theme.OnSurface;
            return md3TextFieldStyle;
        }

        // 全局 MD3 输入框样式缓存（按原始样式引用区分字号/字体，避免每帧新建产生 GC）
        private static readonly Dictionary<GUIStyle, GUIStyle> md3TextFieldStyleCache = new Dictionary<GUIStyle, GUIStyle>(new StyleReferenceComparer());

        private sealed class StyleReferenceComparer : IEqualityComparer<GUIStyle>
        {
            public bool Equals(GUIStyle a, GUIStyle b) => ReferenceEquals(a, b);
            public int GetHashCode(GUIStyle style) => System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(style);
        }

        // MD3 输入框背景纹理（深色圆角背景 + 边缘反色 20% 边框色），随主题背景色缓存重建
        private static Texture2D md3TextFieldBgTexture;
        private static Color md3TextFieldBgCacheColor;

        private static Texture2D GetMd3TextFieldBgTexture()
        {
            Color bg = Theme.MD3Theme.SurfaceContainerHigh;
            if (md3TextFieldBgTexture == null || md3TextFieldBgCacheColor != bg)
            {
                if (md3TextFieldBgTexture != null)
                {
                    Object.Destroy(md3TextFieldBgTexture);
                }
                md3TextFieldBgTexture = CreateMd3TextFieldBgTexture(bg);
                md3TextFieldBgCacheColor = bg;
            }
            return md3TextFieldBgTexture;
        }

        /// <summary>生成 MD3 输入框背景纹理：深色圆角背景 + 边缘反色 20% 边框（64x64，9-slice 拉伸用）。</summary>
        private static Texture2D CreateMd3TextFieldBgTexture(Color bg)
        {
            const float radius = 6f;               // 圆角半径（与 9-slice border 一致；小圆角避免低输入框 9-slice 折断）
            const float borderThickness = 1.5f;    // 边框厚度（像素）
            // 边框色 = 背景色反色的 20% 强度混合（输入框附近反色，形成弱对比描边）
            Color border = Color.Lerp(bg, new Color(1f - bg.r, 1f - bg.g, 1f - bg.b, 1f), 0.2f);
            var texture = new Texture2D(TextureSize, TextureSize, TextureFormat.RGBA32, false);
            var pixels = new Color[TextureSize * TextureSize];
            for (int y = 0; y < TextureSize; y++)
            {
                for (int x = 0; x < TextureSize; x++)
                {
                    float alpha = CornerAlphaAt(x, y, radius);
                    float distToEdge = Mathf.Min(x, Mathf.Min(y, Mathf.Min(TextureSize - 1 - x, TextureSize - 1 - y)));
                    Color c = distToEdge < borderThickness ? border : bg;
                    c.a = alpha;
                    pixels[y * TextureSize + x] = c;
                }
            }
            texture.SetPixels(pixels);
            texture.wrapMode = TextureWrapMode.Clamp;
            texture.filterMode = FilterMode.Bilinear;
            texture.Apply();
            return texture;
        }

        /// <summary>
        /// 把原版输入框样式转换为 MD3 样式（克隆原始样式保留字号/字体）：深色圆角背景
        /// + 反色 20% 边框（9-slice 纹理，随主题色重建）；文字/光标颜色跟随主题，每帧更新。
        /// 供"原版输入框全部改为 MD3 样式"可选功能使用（Text.CurTextFieldStyle 全局替换）。
        /// </summary>
        public static GUIStyle ToMd3TextFieldStyle(GUIStyle original)
        {
            if (original == null)
            {
                return GetMd3TextFieldStyle();
            }
            Texture2D background = GetMd3TextFieldBgTexture();
            if (!md3TextFieldStyleCache.TryGetValue(original, out GUIStyle style))
            {
                style = new GUIStyle(original)
                {
                    border = new RectOffset(6, 6, 6, 6),   // 9-slice：圆角半径 6（与纹理一致）
                    margin = new RectOffset(0, 0, 0, 0),
                    padding = new RectOffset(8, 8, 3, 3),   // 文字避开边框/圆角
                    alignment = TextAnchor.MiddleLeft,
                    wordWrap = false
                };
                md3TextFieldStyleCache[original] = style;
            }
            if (style.normal.background != background)
            {
                style.normal.background = background;
                style.hover.background = background;
                style.focused.background = background;
                style.active.background = background;
            }
            style.normal.textColor = Theme.MD3Theme.OnSurface;
            style.focused.textColor = Theme.MD3Theme.OnSurface;
            return style;
        }

        /// <summary>
        /// 文本输入框（两套设计系统结构不同）：
        /// MD3 Outlined TextField —— 6px 圆角，Surface 底色 + 全周 1px Outline 描边；聚焦全周 2px Primary；错误态 Error。
        /// WinUI 3 TextBox —— 4px 圆角，ControlFill 填充 + 全周 1px 极细描边 + 底部 1px ControlStrongStroke 较亮底边线；
        ///                聚焦时仅底部变 2px Accent 激活条（顶/左右保持极细描边，不整体变蓝框）；错误态走 Error。
        /// fieldId 用于区分多个输入框（控件名）；hint 为可选的空内容占位提示；返回编辑后的文本。
        /// </summary>
        public static string MD3TextField(Rect rect, string text, int fieldId, bool valid, string hint = null)
        {
            string controlName = "MD3TextField" + fieldId;

            // 点击聚焦（聚焦后原生控件才接收键盘输入 / 显示光标）
            if (Event.current.type == EventType.MouseDown && Event.current.button == 0 && Mouse.IsOver(rect))
            {
                GUI.FocusControl(controlName);
            }
            bool focused = GUI.GetNameOfFocusedControl() == controlName;
            float radius = Theme.MD3Theme.InputCornerRadius;
            if (Theme.MD3Theme.IsFluent)
            {
                Color background = Theme.MD3Theme.ControlFill;
                DrawRoundedRect(rect, background, radius);
                DrawRoundedRectOutline(rect, valid ? Theme.MD3Theme.ControlStroke : Theme.MD3Theme.Error, radius, 1f, background);
                Color bottomColor = !valid
                    ? Theme.MD3Theme.Error
                    : (focused ? Theme.MD3Theme.Primary : Theme.MD3Theme.ControlStrongStroke);
                float bottomHeight = focused || !valid ? 2f : 1f;
                Rect bottomLine = new Rect(
                    rect.x + radius,
                    rect.yMax - bottomHeight,
                    Mathf.Max(1f, rect.width - radius * 2f),
                    bottomHeight);
                DrawRoundedRect(bottomLine, bottomColor, bottomHeight * 0.5f);
            }
            else
            {
                Color background = Theme.MD3Theme.Surface;
                Color borderColor = !valid
                    ? Theme.MD3Theme.Error
                    : (focused ? Theme.MD3Theme.Primary : Theme.MD3Theme.Outline);
                DrawRoundedRect(rect, background, radius);
                DrawRoundedRectOutline(rect, borderColor, radius, focused ? 2f : 1f, background);
            }

            GUI.SetNextControlName(controlName);
            GameFont oldFont = Text.Font;
            Text.Font = GameFont.Small;   // 让 GUI.skin.font 使用游戏字体
            string result = GUI.TextField(rect.ContractedBy(8f), text, GetMd3TextFieldStyle());
            Text.Font = oldFont;
            if (!focused && string.IsNullOrEmpty(result) && !string.IsNullOrEmpty(hint))
            {
                Color hintColor = Theme.MD3Theme.OnSurfaceVariant;
                hintColor.a *= 0.75f;
                MD3Text.DrawLabelEllipsized(
                    new Rect(rect.x + 9f, rect.y, Mathf.Max(1f, rect.width - 18f), rect.height),
                    hint,
                    hintColor,
                    TextAnchor.MiddleLeft,
                    GameFont.Small);
            }
            return result;
        }

        /// <summary>
        /// 数字输入框：主题化圆角 + 描边外观；输入处理使用原版 Widgets.TextFieldNumeric
        /// （Windows 键盘/输入法兼容、可靠保存数值），仅绘制主题边框包裹。
        /// </summary>
        public static void MD3NumberField(Rect rect, ref float value, ref string buffer, float min, out bool submitted, out bool cancelled)
        {
            float radius = Theme.MD3Theme.InputCornerRadius;
            if (Theme.MD3Theme.IsFluent)
            {
                Color background = Theme.MD3Theme.ControlFill;
                DrawRoundedRect(rect, background, radius);
                DrawRoundedRectOutline(rect, Theme.MD3Theme.ControlStroke, radius, 1f, background);
                Rect bottomLine = new Rect(rect.x + radius, rect.yMax - 1f, Mathf.Max(1f, rect.width - radius * 2f), 1f);
                DrawRoundedRect(bottomLine, Theme.MD3Theme.ControlStrongStroke, 0.5f);
            }
            else
            {
                Color background = Theme.MD3Theme.Surface;
                DrawRoundedRect(rect, background, radius);
                DrawRoundedRectOutline(rect, Theme.MD3Theme.Outline, radius, 1f, background);
            }

            // 原版可靠的数值输入（无上限，仅按下限限制）；文字画在背景上，不被覆盖
            Widgets.TextFieldNumeric(rect.ContractedBy(1f), ref value, ref buffer, min, 1E+09f);

            submitted = false;
            cancelled = false;
            if (Event.current.type == EventType.KeyDown)
            {
                if (Event.current.keyCode == KeyCode.Return)
                {
                    submitted = true;
                    Event.current.Use();
                }
                else if (Event.current.keyCode == KeyCode.Escape)
                {
                    cancelled = true;
                    Event.current.Use();
                }
            }
        }

        /// <summary>按 UV 子区域绘制圆角纹理。</summary>
        private static void DrawTextureWithUv(Rect rect, Rect uv)
        {
            GUI.DrawTextureWithTexCoords(rect, roundedRectTexture, uv);
        }
    }
}

