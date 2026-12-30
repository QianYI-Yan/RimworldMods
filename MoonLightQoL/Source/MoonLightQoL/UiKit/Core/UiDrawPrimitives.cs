using System.Collections.Generic;
using UnityEngine;
using Verse;

namespace MoonLightQoL.UiKit.Core
{
    // ═══════════════════════════════════════════════════
    // UiKit 底层绘制原语：圆角矩形纹理缓存、九宫格拉伸、描边、分割线、
    // 顶部高光、程序化勾选图标、滚动条与滚动视口辅助。
    // 不包含任何业务依赖与风格分支（仅读取 UiTheme 当前 Token）。
    // ═══════════════════════════════════════════════════
    [StaticConstructorOnStartup]
    public static class UiDrawPrimitives
    {
        // 圆角矩形纹理：128x128，四角圆角半径 32（像素中心 SDF 采样，抗锯齿更平滑）。
        // StaticConstructorOnStartup 保证静态字段在游戏启动时于主线程初始化，
        // 满足 Unity 纹理必须主线程创建的要求（消除 RimWorld 启动警告）
        private const int TextureSize = 128;
        private const float TextureCorner = 32f;
        private const int GlyphTextureSize = 32;
        private const float GlyphCoordinateSize = 16f;

        private static readonly Texture2D roundedRectTexture = CreateRoundedRectTexture();
        private static readonly Dictionary<int, Texture2D> ringTextureCache = new Dictionary<int, Texture2D>();
        private static readonly Texture2D whiteTexture = CreateWhiteTexture();
        private static readonly Texture2D fadeTopTexture = CreateFadeTexture(opaqueAtBottom: false);
        private static readonly Texture2D fadeBottomTexture = CreateFadeTexture(opaqueAtBottom: true);

        /// <summary>程序化勾选图标（白色 alpha 纹理，由调用方按 GUI.color 着色）。</summary>
        public static readonly Texture2D CheckGlyph = CreateGlyph((x, y) => Mathf.Max(
            LineAlpha(x, y, 3.5f, 8.5f, 6.5f, 11.5f, 0.95f),
            LineAlpha(x, y, 6.5f, 11.5f, 12.5f, 4.5f, 0.95f)));

        /// <summary>通用基础矢量关闭图标。</summary>
        public static readonly Texture2D CloseGlyph = CreateGlyph((x, y) => Mathf.Max(
            LineAlpha(x, y, 4f, 4f, 12f, 12f, 1.15f),
            LineAlpha(x, y, 12f, 4f, 4f, 12f, 1.15f)));

        /// <summary>通用折叠箭头（展开 = 向下）。</summary>
        public static readonly Texture2D ChevronDownGlyph = CreateGlyph((x, y) =>
            LineAlpha(x, y, 3.5f, 6f, 8f, 10.5f, 1.2f) + LineAlpha(x, y, 8f, 10.5f, 12.5f, 6f, 1.2f));

        /// <summary>通用折叠箭头（收起 = 向右）。</summary>
        public static readonly Texture2D ChevronRightGlyph = CreateGlyph((x, y) =>
            LineAlpha(x, y, 6f, 3.5f, 10.5f, 8f, 1.2f) + LineAlpha(x, y, 10.5f, 8f, 6f, 12.5f, 1.2f));

        private static Texture2D CreateWhiteTexture()
        {
            var texture = new Texture2D(1, 1, TextureFormat.RGBA32, false);
            texture.SetPixel(0, 0, Color.white);
            texture.wrapMode = TextureWrapMode.Clamp;
            texture.filterMode = FilterMode.Point;
            texture.Apply();
            return texture;
        }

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

        private static Texture2D CreateGlyph(System.Func<float, float, float> alphaFunc)
        {
            var texture = new Texture2D(GlyphTextureSize, GlyphTextureSize, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };
            var pixels = new Color[GlyphTextureSize * GlyphTextureSize];
            for (int py = 0; py < GlyphTextureSize; py++)
            {
                float y = GlyphCoordinateSize - (py + 0.5f) * GlyphCoordinateSize / GlyphTextureSize;
                for (int px = 0; px < GlyphTextureSize; px++)
                {
                    float x = (px + 0.5f) * GlyphCoordinateSize / GlyphTextureSize;
                    float alpha = Mathf.Clamp01(alphaFunc(x, y));
                    pixels[py * GlyphTextureSize + px] = new Color(1f, 1f, 1f, alpha);
                }
            }
            texture.SetPixels(pixels);
            texture.Apply();
            return texture;
        }

        private static float LineAlpha(float x, float y, float x1, float y1, float x2, float y2, float halfWidth)
        {
            float dx = x2 - x1;
            float dy = y2 - y1;
            float lengthSq = dx * dx + dy * dy;
            float t = lengthSq > 0.0001f ? Mathf.Clamp01(((x - x1) * dx + (y - y1) * dy) / lengthSq) : 0f;
            float nearestX = x1 + dx * t;
            float nearestY = y1 + dy * t;
            float distance = Mathf.Sqrt((x - nearestX) * (x - nearestX) + (y - nearestY) * (y - nearestY));
            return Mathf.Clamp01((halfWidth - distance) * 2f + 0.5f);
        }

        /// <summary>
        /// 绘制垂直渐变遮罩（用于滚动内容上下边缘淡出，避免内容被窗口边缘硬截断）。
        /// color 为遮罩色（通常取窗口表面色）；opaqueAtBottom=true 时底部不透明。
        /// </summary>
        public static void DrawVerticalFade(Rect rect, Color color, bool opaqueAtBottom)
        {
            Color oldColor = GUI.color;
            try
            {
                GUI.color = UiTheme.ApplyAlpha(color);
                GUI.DrawTexture(rect, opaqueAtBottom ? fadeBottomTexture : fadeTopTexture);
            }
            finally
            {
                GUI.color = oldColor;
            }
        }

        /// <summary>
        /// 绘制圆角矩形描边：不透明填充沿用外层描边 + 内缩填充；
        /// 半透明 / 透明填充改为先填充背景再绘制真正的外框线，避免把整块区域叠成描边色。
        /// </summary>
        public static void DrawRoundedRectOutline(Rect rect, Color outlineColor, float radius, float thickness, Color fillColor)
        {
            Rect snapped = SnapRect(rect);
            float snappedRadius = SnapRadius(radius, snapped);
            int inset = Mathf.Max(1, Mathf.RoundToInt(thickness));
            if (fillColor.a < 0.999f || outlineColor.a < 0.999f || UiTheme.GlobalAlpha < 0.999f)
            {
                if (fillColor.a > 0.001f)
                {
                    DrawRoundedRectNoSnap(snapped, fillColor, snappedRadius);
                }
                DrawOutlineFrame(snapped, outlineColor, snappedRadius, inset);
                return;
            }
            DrawRoundedRectNoSnap(snapped, outlineColor, snappedRadius);
            float innerWidth = snapped.width - inset * 2f;
            float innerHeight = snapped.height - inset * 2f;
            if (innerWidth < 1f || innerHeight < 1f)
            {
                return;
            }
            Rect inner = new Rect(snapped.x + inset, snapped.y + inset, innerWidth, innerHeight);
            DrawRoundedRectNoSnap(inner, fillColor, Mathf.Max(0f, snappedRadius - inset));
        }

        private static void DrawOutlineFrame(Rect snapped, Color color, float radius, int thickness)
        {
            if (color.a <= 0.001f || snapped.width < 1f || snapped.height < 1f)
            {
                return;
            }
            float t = Mathf.Min(thickness, Mathf.Min(snapped.width, snapped.height) * 0.5f);
            if (radius <= 0.01f)
            {
                DrawRoundedRectNoSnap(new Rect(snapped.x, snapped.y, snapped.width, t), color, 0f);
                DrawRoundedRectNoSnap(new Rect(snapped.x, snapped.yMax - t, snapped.width, t), color, 0f);
                DrawRoundedRectNoSnap(new Rect(snapped.x, snapped.y + t, t, Mathf.Max(0f, snapped.height - t * 2f)), color, 0f);
                DrawRoundedRectNoSnap(new Rect(snapped.xMax - t, snapped.y + t, t, Mathf.Max(0f, snapped.height - t * 2f)), color, 0f);
                return;
            }
            float scale = TextureCorner / Mathf.Max(1f, radius);
            int thicknessPx = Mathf.Clamp(Mathf.RoundToInt(thickness * scale), 1, Mathf.RoundToInt(TextureCorner));
            Texture2D ringTexture = GetRingTexture(thicknessPx);
            if (ringTexture != null)
            {
                Color oldColor = GUI.color;
                try
                {
                    GUI.color = UiTheme.ApplyAlpha(color);
                    DrawNineSlice(ringTexture, snapped, radius);
                }
                finally
                {
                    GUI.color = oldColor;
                }
                return;
            }
            // 纹理创建失败时的兜底：至少绘制四条直边，避免整块覆盖。
            DrawRoundedRectNoSnap(new Rect(snapped.x + radius, snapped.y, Mathf.Max(0f, snapped.width - radius * 2f), t), color, 0f);
            DrawRoundedRectNoSnap(new Rect(snapped.x + radius, snapped.yMax - t, Mathf.Max(0f, snapped.width - radius * 2f), t), color, 0f);
            DrawRoundedRectNoSnap(new Rect(snapped.x, snapped.y + radius, t, Mathf.Max(0f, snapped.height - radius * 2f)), color, 0f);
            DrawRoundedRectNoSnap(new Rect(snapped.xMax - t, snapped.y + radius, t, Mathf.Max(0f, snapped.height - radius * 2f)), color, 0f);
        }

        private static Texture2D GetRingTexture(int thicknessPx)
        {
            if (ringTextureCache.TryGetValue(thicknessPx, out Texture2D cached) && cached != null)
            {
                return cached;
            }
            if (thicknessPx <= 0 || thicknessPx >= TextureSize / 2)
            {
                return null;
            }
            var texture = new Texture2D(TextureSize, TextureSize, TextureFormat.RGBA32, mipChain: false);
            var pixels = new Color[TextureSize * TextureSize];
            float innerRadius = Mathf.Max(0f, TextureCorner - thicknessPx);
            for (int y = 0; y < TextureSize; y++)
            {
                float py = y + 0.5f;
                for (int x = 0; x < TextureSize; x++)
                {
                    float px = x + 0.5f;
                    float outer = RoundedRectMaskAt(px, py, 0f, TextureCorner);
                    float inner = RoundedRectMaskAt(px, py, thicknessPx, innerRadius);
                    float alpha = Mathf.Clamp01(outer - inner);
                    pixels[y * TextureSize + x] = new Color(1f, 1f, 1f, alpha);
                }
            }
            texture.SetPixels(pixels);
            texture.wrapMode = TextureWrapMode.Clamp;
            texture.filterMode = FilterMode.Bilinear;
            texture.Apply();
            if (ringTextureCache.Count >= 64)
            {
                ClearRingTextureCache();
            }
            ringTextureCache[thicknessPx] = texture;
            return texture;
        }

        private static void ClearRingTextureCache()
        {
            foreach (KeyValuePair<int, Texture2D> pair in ringTextureCache)
            {
                if (pair.Value != null)
                {
                    UnityEngine.Object.Destroy(pair.Value);
                }
            }
            ringTextureCache.Clear();
        }

        /// <summary>绘制圆角矩形（九宫格拉伸，圆角形状保持正确）。</summary>
        public static void DrawRoundedRect(Rect rect, Color color, float radius)
        {
            Rect snapped = SnapRect(rect);
            DrawRoundedRectNoSnap(snapped, color, SnapRadius(radius, snapped));
        }

        /// <summary>绘制 1px 圆角分割线（radius 通常为 0.5f）。</summary>
        public static void DrawDivider(Rect rect, Color color)
        {
            DrawRoundedRect(rect, color, Mathf.Min(rect.height, 1f) * 0.5f);
        }

        /// <summary>在控件顶部绘制 1px 微亮高光线（由风格决定是否调用）。</summary>
        public static void DrawTopHighlight(Rect rect, float radius, Color highlightColor)
        {
            if (highlightColor.a <= 0.001f || rect.width <= 10f || rect.height <= 3f)
            {
                return;
            }
            float inset = Mathf.Min(radius, rect.width * 0.25f);
            float width = rect.width - inset * 2f - 2f;
            if (width <= 2f)
            {
                return;
            }
            DrawRoundedRect(new Rect(rect.x + inset + 1f, rect.y + 1f, width, 1f), highlightColor, 0.5f);
        }

        public static void DrawGlyph(Rect rect, Texture2D glyph, Color color)
        {
            if (glyph == null)
            {
                return;
            }
            Color oldColor = GUI.color;
            try
            {
                GUI.color = UiTheme.ApplyAlpha(color);
                GUI.DrawTexture(rect, glyph, ScaleMode.ScaleToFit, true);
            }
            finally
            {
                GUI.color = oldColor;
            }
        }

        public static Rect LerpRect(Rect from, Rect to, float t)
        {
            return new Rect(
                Mathf.Lerp(from.x, to.x, t),
                Mathf.Lerp(from.y, to.y, t),
                Mathf.Lerp(from.width, to.width, t),
                Mathf.Lerp(from.height, to.height, t));
        }

        /// <summary>
        /// 生成四角圆角矩形纹理：使用像素中心采样的圆角矩形 SDF，
        /// 四角与四边对称衔接，避免整数索引造成的 1px 错位与底边台阶。
        /// </summary>
        private static Texture2D CreateRoundedRectTexture()
        {
            var texture = new Texture2D(TextureSize, TextureSize, TextureFormat.RGBA32, mipChain: false);
            var pixels = new Color[TextureSize * TextureSize];
            for (int y = 0; y < TextureSize; y++)
            {
                float py = y + 0.5f;
                for (int x = 0; x < TextureSize; x++)
                {
                    float px = x + 0.5f;
                    pixels[y * TextureSize + x] = new Color(1f, 1f, 1f, RoundedRectMaskAt(px, py, 0f, TextureCorner));
                }
            }
            texture.SetPixels(pixels);
            texture.wrapMode = TextureWrapMode.Clamp;
            texture.filterMode = FilterMode.Bilinear;
            texture.Apply();
            return texture;
        }

        /// <summary>像素中心 SDF：返回内缩 inset、圆角 radius 的圆角矩形覆盖率（0~1，1px 抗锯齿）。</summary>
        private static float RoundedRectMaskAt(float px, float py, float inset, float radius)
        {
            float half = TextureSize * 0.5f - inset;
            if (half <= 0f)
            {
                return 0f;
            }
            float r = Mathf.Clamp(radius, 0f, half);
            float qx = Mathf.Abs(px - TextureSize * 0.5f) - (half - r);
            float qy = Mathf.Abs(py - TextureSize * 0.5f) - (half - r);
            float outsideX = Mathf.Max(qx, 0f);
            float outsideY = Mathf.Max(qy, 0f);
            float outside = Mathf.Sqrt(outsideX * outsideX + outsideY * outsideY);
            float inside = Mathf.Min(Mathf.Max(qx, qy), 0f);
            float distance = outside + inside - r;
            return Mathf.Clamp01(0.5f - distance);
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

        public static float SnapRadius(float radius, Rect snappedRect)
        {
            return Mathf.Clamp(Mathf.Round(radius), 0f, Mathf.Min(snappedRect.width, snappedRect.height) * 0.5f);
        }

        public static void DrawRoundedRectNoSnap(Rect rect, Color color, float radius)
        {
            if (rect.width < 1f || rect.height < 1f)
            {
                return;
            }
            color = UiTheme.ApplyAlpha(color);

            Color oldColor = GUI.color;
            try
            {
                // 无圆角或连圆角都放不下时退化为实心矩形
                // （允许 width == radius*2 的胶囊形，如细滚动条两端半圆）
                if (radius <= 0f || rect.width < radius * 2f || rect.height < radius * 2f)
                {
                    GUI.color = color;
                    GUI.DrawTexture(rect, whiteTexture);
                    return;
                }

                float safeRadius = Mathf.Min(radius, Mathf.Min(rect.width, rect.height) * 0.5f);
                GUI.color = color;
                DrawNineSlice(roundedRectTexture, rect, safeRadius);
            }
            finally
            {
                GUI.color = oldColor;
            }
        }

        private static void DrawNineSlice(Texture2D texture, Rect rect, float radius)
        {
            float cornerUv = TextureCorner / TextureSize;
            float centerUv = 1f - cornerUv * 2f;

            // 中心主体（全实心，UV 任意）
            DrawTextureWithUv(texture, new Rect(rect.x + radius, rect.y + radius, rect.width - radius * 2f, rect.height - radius * 2f),
                new Rect(cornerUv, cornerUv, centerUv, centerUv));
            // 四条边（GUI 纹理 v=0 在底部：目标顶部 ← v 大，目标底部 ← v 小）
            DrawTextureWithUv(texture, new Rect(rect.x + radius, rect.y, rect.width - radius * 2f, radius),
                new Rect(cornerUv, 1f - cornerUv, centerUv, cornerUv));
            DrawTextureWithUv(texture, new Rect(rect.x + radius, rect.yMax - radius, rect.width - radius * 2f, radius),
                new Rect(cornerUv, 0f, centerUv, cornerUv));
            DrawTextureWithUv(texture, new Rect(rect.x, rect.y + radius, radius, rect.height - radius * 2f),
                new Rect(0f, cornerUv, cornerUv, centerUv));
            DrawTextureWithUv(texture, new Rect(rect.xMax - radius, rect.y + radius, radius, rect.height - radius * 2f),
                new Rect(1f - cornerUv, cornerUv, cornerUv, centerUv));
            // 四角：圆角尖端必须朝外（目标角的外侧），
            // 目标左上角取纹理视觉左上角（v 方向已正确翻转）
            DrawTextureWithUv(texture, new Rect(rect.x, rect.y, radius, radius),
                new Rect(0f, 1f - cornerUv, cornerUv, cornerUv));
            DrawTextureWithUv(texture, new Rect(rect.xMax - radius, rect.y, radius, radius),
                new Rect(1f - cornerUv, 1f - cornerUv, cornerUv, cornerUv));
            DrawTextureWithUv(texture, new Rect(rect.x, rect.yMax - radius, radius, radius),
                new Rect(0f, 0f, cornerUv, cornerUv));
            DrawTextureWithUv(texture, new Rect(rect.xMax - radius, rect.yMax - radius, radius, radius),
                new Rect(1f - cornerUv, 0f, cornerUv, cornerUv));
        }

        /// <summary>按 UV 子区域绘制圆角纹理。</summary>
        private static void DrawTextureWithUv(Texture2D texture, Rect rect, Rect uv)
        {
            GUI.DrawTextureWithTexCoords(rect, texture, uv);
        }

        // 当前正在拖动的滚动条滑块 id（-1 表示无），避免多个滚动条拖动互相冲突
        private static int draggingScrollbarId = -1;

        private struct ScrollViewState
        {
            public float TargetY;
            public float DisplayY;
            public float LastWrittenY;
            public bool Initialized;
            public float LastUsedRealtime;
        }

        private struct ScrollFrame
        {
            public int Id;
            public float MaxScroll;
            public bool WheelOver;
        }

        private static readonly Dictionary<int, ScrollViewState> scrollViewStates = new Dictionary<int, ScrollViewState>();
        private static readonly Stack<ScrollFrame> scrollFrames = new Stack<ScrollFrame>();
        private static float lastScrollStatePrune;
        private const int ScrollAnimIdBase = 1200000;

        private static void MaybePruneScrollViewStates()
        {
            float now = Time.realtimeSinceStartup;
            if (scrollViewStates.Count < 64 && now - lastScrollStatePrune < 30f)
            {
                return;
            }
            lastScrollStatePrune = now;
            List<int> stale = null;
            foreach (KeyValuePair<int, ScrollViewState> pair in scrollViewStates)
            {
                if (now - pair.Value.LastUsedRealtime > 30f)
                {
                    if (stale == null)
                    {
                        stale = new List<int>();
                    }
                    stale.Add(pair.Key);
                }
            }
            if (stale == null)
            {
                return;
            }
            for (int i = 0; i < stale.Count; i++)
            {
                scrollViewStates.Remove(stale[i]);
                UiAnim.ResetState(ScrollAnimIdBase + stale[i]);
            }
        }

        /// <summary>
        /// 平滑阻尼滚动视口：滚轮由 UiAnim.SmoothScroll 阻尼插值；外部重置或手动拖滑块时即时同步。
        /// </summary>
        public static void BeginScrollView(Rect viewRect, ref Vector2 scrollPosition, Rect contentRect, int scrollViewId)
        {
            MaybePruneScrollViewStates();
            int animId = ScrollAnimIdBase + scrollViewId;
            float maxScroll = Mathf.Max(0f, contentRect.height - viewRect.height);
            ScrollViewState state = scrollViewStates.TryGetValue(scrollViewId, out ScrollViewState existing)
                ? existing
                : default;
            if (!state.Initialized)
            {
                float initial = Mathf.Clamp(scrollPosition.y, 0f, maxScroll);
                state.TargetY = initial;
                state.DisplayY = initial;
                state.LastWrittenY = initial;
                state.Initialized = true;
                UiAnim.ResetState(animId);
            }
            else if (Mathf.Abs(state.LastWrittenY - scrollPosition.y) > 0.5f)
            {
                float external = Mathf.Clamp(scrollPosition.y, 0f, maxScroll);
                state.TargetY = external;
                state.DisplayY = external;
                state.LastWrittenY = external;
                UiAnim.ResetState(animId);
            }

            state.TargetY = Mathf.Clamp(state.TargetY, 0f, maxScroll);
            state.DisplayY = Mathf.Clamp(UiAnim.SmoothScroll(animId, state.DisplayY, state.TargetY, 16f), 0f, maxScroll);
            state.LastUsedRealtime = Time.realtimeSinceStartup;
            scrollPosition.y = state.DisplayY;

            bool wheelOver = Event.current != null
                && Event.current.type == EventType.ScrollWheel
                && Mouse.IsOver(viewRect)
                && maxScroll > 0.5f;
            Widgets.BeginScrollView(viewRect, ref scrollPosition, contentRect, showScrollbars: false);
            scrollFrames.Push(new ScrollFrame
            {
                Id = scrollViewId,
                MaxScroll = maxScroll,
                WheelOver = wheelOver
            });
            state.DisplayY = scrollPosition.y;
            state.LastWrittenY = scrollPosition.y;
            scrollViewStates[scrollViewId] = state;
        }

        public static void EndScrollView()
        {
            if (scrollFrames.Count > 0)
            {
                ScrollFrame frame = scrollFrames.Pop();
                // 滚轮消费延后到 End：内层滚动视口先处理，外层看到事件已被使用后不再重复滚动。
                if (frame.WheelOver
                    && Event.current != null
                    && Event.current.type == EventType.ScrollWheel
                    && frame.MaxScroll > 0.5f
                    && scrollViewStates.TryGetValue(frame.Id, out ScrollViewState state))
                {
                    state.TargetY = Mathf.Clamp(state.TargetY + Event.current.delta.y * 40f, 0f, frame.MaxScroll);
                    state.LastUsedRealtime = Time.realtimeSinceStartup;
                    scrollViewStates[frame.Id] = state;
                    Event.current.Use();
                }
            }
            if (Widgets.mouseOverScrollViewStack.Count > 0)
            {
                Widgets.mouseOverScrollViewStack.Pop();
            }
            GUI.EndScrollView(false);
        }

        private static void SyncScrollImmediate(int scrollViewId, float y)
        {
            if (scrollViewStates.TryGetValue(scrollViewId, out ScrollViewState state))
            {
                state.TargetY = y;
                state.DisplayY = y;
                state.LastWrittenY = y;
                state.Initialized = true;
                state.LastUsedRealtime = Time.realtimeSinceStartup;
                scrollViewStates[scrollViewId] = state;
            }
            UiAnim.ResetState(ScrollAnimIdBase + scrollViewId);
        }

        /// <summary>
        /// 自定义细滚动条（替代 U3D 默认滚动条）：轨道贴右缘、上下缩进避开圆角，
        /// 支持按住滑块拖动。仅在内容超出视口时显示。颜色由当前 UiTheme Token 提供。
        /// </summary>
        public static void DrawScrollbar(Rect viewRect, ref Vector2 scrollPosition, float contentHeight, int scrollbarId, float cornerInset)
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
            bool hasEvent = Event.current != null;
            if (draggingScrollbarId != -1
                && (!hasEvent || (Event.current.type != EventType.MouseDown && !Input.GetMouseButton(0))))
            {
                draggingScrollbarId = -1;
            }
            float restWidth = Mathf.Max(1f, UiTheme.Tokens.ScrollbarRestWidth);
            float hoverWidth = Mathf.Max(restWidth, UiTheme.Tokens.ScrollbarHoverWidth);
            float probeWidth = Mathf.Max(hoverWidth, 10f);
            Rect hoverZone = new Rect(viewRect.xMax - probeWidth - 4f, viewRect.y, probeWidth + 4f, viewRect.height);
            bool hovered = shouldShow && Mouse.IsOver(hoverZone);
            int expandAnimId = 80000 + scrollbarId;
            float expand = UiAnim.State(expandAnimId, shouldShow && (hovered || draggingScrollbarId == scrollbarId), 22f);
            float barWidth = Mathf.Lerp(restWidth, hoverWidth, expand);
            float trackTop = viewRect.y + cornerInset;
            float trackHeight = Mathf.Max(1f, viewRect.height - cornerInset * 2f);
            float safeContentHeight = Mathf.Max(1f, contentHeight);
            float thumbHeight = Mathf.Clamp(trackHeight * trackHeight / safeContentHeight, Mathf.Min(24f, trackHeight), trackHeight);
            float maxScroll = Mathf.Max(1f, contentHeight - viewRect.height);
            float scrollableTrack = Mathf.Max(1f, trackHeight - thumbHeight);
            float thumbOffset = scrollableTrack * Mathf.Clamp01(scrollPosition.y / maxScroll);
            var trackRect = new Rect(viewRect.xMax - barWidth - 3f, trackTop, barWidth, trackHeight);
            var thumbRect = new Rect(trackRect.x, trackRect.y + thumbOffset, barWidth, thumbHeight);

            // 按下滑块开始拖动；只在实际拖动时更新位置，避免松手在窗口外后状态残留导致下一次点击跳转
            if (shouldShow && hasEvent && Event.current.type == EventType.MouseDown && Event.current.button == 0 && Mouse.IsOver(thumbRect))
            {
                draggingScrollbarId = scrollbarId;
                Event.current.Use();
            }
            if (draggingScrollbarId == scrollbarId && hasEvent)
            {
                if (Event.current.type == EventType.MouseDrag)
                {
                    float mouseY = Event.current.mousePosition.y;
                    float newOffset = mouseY - trackRect.y - thumbHeight / 2f;
                    float clampedOffset = Mathf.Clamp(newOffset, 0f, scrollableTrack);
                    float draggedScroll = Mathf.Clamp(clampedOffset / scrollableTrack * maxScroll, 0f, Mathf.Max(0f, contentHeight - viewRect.height));
                    scrollPosition.y = draggedScroll;
                    SyncScrollImmediate(scrollbarId, draggedScroll);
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

            // 绘制（拖动颜色、显隐与 hover / 拖动展开均平滑过渡）
            float alphaScale = visibility * Mathf.Lerp(0.75f, 1f, expand);
            float radius = Mathf.Min(UiTheme.Tokens.ScrollbarRadius, barWidth * 0.5f);
            DrawRoundedRect(trackRect, UiAnim.WithAlphaMul(UiTheme.ScrollbarTrack, alphaScale), radius);
            Color thumbColor = Color.Lerp(UiTheme.ScrollbarThumb, UiTheme.ScrollbarThumbDragging, drag);
            DrawRoundedRect(thumbRect, UiAnim.WithAlphaMul(thumbColor, alphaScale), radius);
        }

        // 无边框透明文本输入样式：显式克隆 RimWorld 原生 Small 字体索引样式（textFieldStyles[1] / textAreaStyles[1]），
        // 不受首帧 Text.Font 影响；去掉原版灰底 / 描边，仅保留文字与光标，颜色每帧跟随主题。
        private static GUIStyle transparentTextFieldStyle;
        private static GUIStyle transparentTextAreaStyle;

        private static GUIStyle GetNativeTextFieldStyleSource()
        {
            if (Text.textFieldStyles != null && Text.textFieldStyles.Length > 1 && Text.textFieldStyles[1] != null)
            {
                return Text.textFieldStyles[1];
            }
            return GUI.skin.textField;
        }

        private static GUIStyle GetNativeTextAreaStyleSource()
        {
            if (Text.textAreaStyles != null && Text.textAreaStyles.Length > 1 && Text.textAreaStyles[1] != null)
            {
                return Text.textAreaStyles[1];
            }
            return GUI.skin.textArea;
        }

        private static void SyncTransparentTextStyle(GUIStyle style, GUIStyle source)
        {
            Color text = UiTheme.ApplyAlpha(UiTheme.OnSurface);
            if (source != null)
            {
                style.font = source.font;
                style.fontSize = source.fontSize;
                style.clipping = source.clipping;
            }
            style.normal.background = null;
            style.hover.background = null;
            style.active.background = null;
            style.focused.background = null;
            style.onNormal.background = null;
            style.onHover.background = null;
            style.onActive.background = null;
            style.onFocused.background = null;
            style.normal.textColor = text;
            style.hover.textColor = text;
            style.active.textColor = text;
            style.focused.textColor = text;
        }

        public static GUIStyle GetTransparentTextFieldStyle(TextAnchor alignment = TextAnchor.MiddleLeft)
        {
            GUIStyle source = GetNativeTextFieldStyleSource();
            if (transparentTextFieldStyle == null)
            {
                transparentTextFieldStyle = new GUIStyle(source)
                {
                    name = "UiKit_TransparentTextField",
                    border = new RectOffset(0, 0, 0, 0),
                    margin = new RectOffset(0, 0, 0, 0),
                    padding = new RectOffset(0, 0, 0, 0),
                    wordWrap = false
                };
            }
            transparentTextFieldStyle.alignment = alignment;
            SyncTransparentTextStyle(transparentTextFieldStyle, source);
            return transparentTextFieldStyle;
        }

        public static GUIStyle GetTransparentTextAreaStyle()
        {
            GUIStyle source = GetNativeTextAreaStyleSource();
            if (transparentTextAreaStyle == null)
            {
                transparentTextAreaStyle = new GUIStyle(source)
                {
                    name = "UiKit_TransparentTextArea",
                    border = new RectOffset(0, 0, 0, 0),
                    margin = new RectOffset(0, 0, 0, 0),
                    padding = new RectOffset(0, 0, 0, 0),
                    alignment = TextAnchor.UpperLeft,
                    wordWrap = true
                };
            }
            SyncTransparentTextStyle(transparentTextAreaStyle, source);
            return transparentTextAreaStyle;
        }
    }
}
