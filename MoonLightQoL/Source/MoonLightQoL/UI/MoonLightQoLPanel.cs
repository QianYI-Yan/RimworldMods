using MoonLightQoL.ManyCats;
using MoonLightQoL.Theme;
using MoonLightQoL.UI;
using RimWorld;
using UnityEngine;
using Verse;

namespace MoonLightQoL.UI
{
    public partial class MoonLightQoLPanel : Window
    {
        private const float WindowMargin = 8f;
        private const float ShadowInset = 4f;
        private const float StyleToggleWidth = 96f;
        private const float StyleToggleHeight = 26f;
        private const float TitleBarHeight = 44f;
        private const float CaptionButtonWidth = 46f;
        private const float CaptionButtonHeight = 34f;
        private const float BodyPadding = 14f;

        private const float DefaultContentWidth = 1340f;
        private const float DefaultContentHeight = 840f;
        private const float MinContentWidth = 820f;
        private const float MinContentHeight = 560f;

        private const float ResizeEdgeBand = 6f;
        private const float ResizeCornerBand = 12f;
        private const float WindowAnimDurationMax = 0.18f;
        private const float WindowAnimDurationMin = 0.16f;
        private const float WindowAnimDurationOpen = 0.16f;
        private const float WindowAnimDurationClose = 0.14f;

        private enum WindowAnimKind
        {
            None,
            Geometry,
            Open,
            Minimize,
            Close
        }

        private static Rect lastNormalRect = Rect.zero;

        private Rect normalRect = Rect.zero;
        private Rect rectBeforeMinimize = Rect.zero;
        private bool minimized;
        private bool maximized;
        private bool wasMaximizedBeforeMinimize;
        private bool resizing;
        private ResizeEdges resizeEdges;
        private Rect resizeStartWindowRect;
        private Vector2 resizeStartMouse;
        private bool draggingWindow;
        private Vector2 dragStartMouseScreen;
        private Vector2 dragStartWindowPos;
        private bool pendingMaximizedDrag;
        private Vector2 pendingMaxDragMouse;
        private float pendingMaxDragRatioX;
        private float pendingMaxDragOffsetY;
        private bool windowAnimating;
        private WindowAnimKind windowAnimKind;
        private bool closing;
        private bool preClosed;
        private Rect windowAnimStartRect;
        private Rect windowAnimTargetRect;
        private float windowAnimStartTime;
        private float windowAnimDuration;
        private ResizeEdges activeCursorEdges;

        private const float CardInset = WindowMargin + ShadowInset;

        private static float MinimizedFullHeight => TitleBarHeight + ShadowInset * 2f + WindowMargin * 2f;

        protected override float Margin => WindowMargin;

        public override Vector2 InitialSize =>
            new Vector2(DefaultContentWidth + WindowMargin * 2f, DefaultContentHeight + WindowMargin * 2f);

        public MoonLightQoLPanel()
        {
            // 非模态 GameUI 窗口：不拦截其他窗口/地图输入，点击其他窗口时按 WindowStack 规则自然让位。
            layer = WindowLayer.GameUI;
            forcePause = false;
            absorbInputAroundWindow = false;
            preventCameraMotion = false;
            doWindowBackground = false;
            drawShadow = false;
            doCloseX = false;
            doCloseButton = false;
            closeOnClickedOutside = false;
            closeOnCancel = false;
            closeOnAccept = false;
            onlyOneOfTypeAllowed = true;
            draggable = false;
            resizeable = false;
        }

        protected override void SetInitialSizeAndPosition()
        {
            Rect target = lastNormalRect != Rect.zero ? EnsureReachableRect(lastNormalRect) : DefaultWindowRect();
            lastNormalRect = target;
            normalRect = target;
            windowRect = target;
            minimized = false;
            maximized = false;
            wasMaximizedBeforeMinimize = false;
            resizing = false;
            resizeEdges = ResizeEdges.None;
            draggingWindow = false;
            pendingMaximizedDrag = false;
            windowAnimating = false;
            windowAnimKind = WindowAnimKind.None;
            closing = false;
            preClosed = false;
            ResetCursor();
        }

        public override void WindowUpdate()
        {
            base.WindowUpdate();
            Vector2 mouse = Verse.UI.MousePositionOnUIInverted;

            if (windowAnimating)
            {
                UpdateWindowAnimation();
                if (windowAnimating)
                {
                    UpdateResizeCursor(ResizeEdges.None);
                    return;
                }
            }
            if (closing)
            {
                UpdateResizeCursor(ResizeEdges.None);
                return;
            }

            bool inputAllowed = Find.WindowStack == null || Find.WindowStack.GetsInput(this);
            if (!inputAllowed)
            {
                pendingMaximizedDrag = false;
                if (draggingWindow)
                {
                    draggingWindow = false;
                    SaveNormalRect();
                }
                if (resizing)
                {
                    resizing = false;
                    resizeEdges = ResizeEdges.None;
                    SaveNormalRect();
                }
                UpdateResizeCursor(ResizeEdges.None);
                return;
            }

            if (!maximized)
            {
                pendingMaximizedDrag = false;
            }
            else if (pendingMaximizedDrag)
            {
                UpdateResizeCursor(ResizeEdges.None);
                if (!Input.GetMouseButton(0))
                {
                    pendingMaximizedDrag = false;
                }
                else if ((mouse - pendingMaxDragMouse).sqrMagnitude >= 16f)
                {
                    BeginRestoreDragFromMaximized(mouse);
                }
                if (pendingMaximizedDrag || draggingWindow)
                {
                    return;
                }
            }

            if (maximized)
            {
                draggingWindow = false;
                resizing = false;
                resizeEdges = ResizeEdges.None;
                UpdateResizeCursor(ResizeEdges.None);
                return;
            }

            if (draggingWindow)
            {
                if (!Input.GetMouseButton(0))
                {
                    draggingWindow = false;
                    SaveNormalRect();
                }
                else
                {
                    ApplyWindowDrag(mouse);
                }
                UpdateResizeCursor(ResizeEdges.None);
                return;
            }

            if (resizing)
            {
                if (!Input.GetMouseButton(0))
                {
                    resizing = false;
                    resizeEdges = ResizeEdges.None;
                    SaveNormalRect();
                    UpdateResizeCursor(ResizeEdges.None);
                }
                else
                {
                    ApplyResize(mouse);
                    UpdateResizeCursor(resizeEdges);
                }
                return;
            }

            if (Find.WindowStack != null && Find.WindowStack.GetWindowAt(mouse) != this)
            {
                UpdateResizeCursor(ResizeEdges.None);
                return;
            }

            TryBeginResizeAt(mouse, false);
        }

        private ResizeEdges HitTestResizeEdges(Vector2 mouse)
        {
            Rect card = windowRect.ContractedBy(CardInset);
            if (card.width <= 0f || card.height <= 0f || !card.Contains(mouse))
            {
                return ResizeEdges.None;
            }

            bool nearLeft = mouse.x <= card.x + ResizeCornerBand;
            bool nearRight = mouse.x >= card.xMax - ResizeCornerBand;
            bool nearTop = mouse.y <= card.y + ResizeCornerBand;
            bool nearBottom = mouse.y >= card.yMax - ResizeCornerBand;
            bool inCaptionButtons = IsOverCaptionButtons(mouse, card);
            if (!inCaptionButtons)
            {
                if (nearLeft && nearTop) return ResizeEdges.Left | ResizeEdges.Top;
                if (nearRight && nearTop) return ResizeEdges.Right | ResizeEdges.Top;
            }
            if (nearLeft && nearBottom) return ResizeEdges.Left | ResizeEdges.Bottom;
            if (nearRight && nearBottom) return ResizeEdges.Right | ResizeEdges.Bottom;
            if (inCaptionButtons)
            {
                return ResizeEdges.None;
            }

            ResizeEdges edges = ResizeEdges.None;
            if (mouse.x <= card.x + ResizeEdgeBand) edges |= ResizeEdges.Left;
            else if (mouse.x >= card.xMax - ResizeEdgeBand) edges |= ResizeEdges.Right;
            if (mouse.y <= card.y + ResizeEdgeBand) edges |= ResizeEdges.Top;
            else if (mouse.y >= card.yMax - ResizeEdgeBand) edges |= ResizeEdges.Bottom;
            return edges;
        }

        private static bool IsOverCaptionButtons(Vector2 mouse, Rect card)
        {
            float titleX = card.x + 1f;
            float titleY = card.y + 1f;
            float titleWidth = card.width - 2f;
            float titleHeight = TitleBarHeight - 1f;
            float capY = titleY + (titleHeight - CaptionButtonHeight) * 0.5f;
            float buttonsX = titleX + titleWidth - 8f - CaptionButtonWidth * 3f;
            float buttonsXMax = titleX + titleWidth - 8f;
            return mouse.x >= buttonsX && mouse.x <= buttonsXMax
                && mouse.y >= capY && mouse.y <= capY + CaptionButtonHeight;
        }

        private ResizeEdges HitTestActiveResizeEdges(Vector2 mouse)
        {
            if (maximized)
            {
                return ResizeEdges.None;
            }
            ResizeEdges edges = HitTestResizeEdges(mouse);
            if (minimized)
            {
                edges &= ResizeEdges.Left | ResizeEdges.Right;
            }
            return edges;
        }

        private bool CanStartWindowDrag(Vector2 mouseScreen)
        {
            if (HitTestActiveResizeEdges(mouseScreen) != ResizeEdges.None)
            {
                return false;
            }
            return Find.WindowStack == null
                || (Find.WindowStack.GetsInput(this) && Find.WindowStack.GetWindowAt(mouseScreen) == this);
        }

        private bool TryBeginResizeAt(Vector2 mouse, bool fromMouseDownEvent)
        {
            ResizeEdges edges = HitTestActiveResizeEdges(mouse);
            UpdateResizeCursor(edges);
            if (edges == ResizeEdges.None)
            {
                return false;
            }
            if (!fromMouseDownEvent && !Input.GetMouseButtonDown(0))
            {
                return false;
            }
            BeginResize(edges, mouse);
            return true;
        }

        private void BeginResize(ResizeEdges edges, Vector2 mouse)
        {
            draggingWindow = false;
            windowAnimating = false;
            resizing = true;
            resizeEdges = edges;
            resizeStartWindowRect = windowRect;
            resizeStartMouse = mouse;
            UpdateResizeCursor(edges);
        }

        private void ApplyResize(Vector2 mouse)
        {
            Vector2 delta = mouse - resizeStartMouse;
            Rect start = resizeStartWindowRect;
            float minWidth = MinContentWidth + WindowMargin * 2f;
            float minHeight = MinContentHeight + WindowMargin * 2f;
            Rect result = start;

            if ((resizeEdges & ResizeEdges.Left) != 0)
            {
                float maxX = start.xMax - minWidth;
                result.x = Mathf.Min(start.x + delta.x, maxX);
                result.width = start.xMax - result.x;
            }
            else if ((resizeEdges & ResizeEdges.Right) != 0)
            {
                result.width = Mathf.Max(minWidth, start.width + delta.x);
            }

            if (minimized)
            {
                windowRect = result;
                SyncNormalRectFromMinimizedWindow();
                return;
            }

            if ((resizeEdges & ResizeEdges.Top) != 0)
            {
                float maxY = start.yMax - minHeight;
                result.y = Mathf.Min(start.y + delta.y, maxY);
                result.height = start.yMax - result.y;
            }
            else if ((resizeEdges & ResizeEdges.Bottom) != 0)
            {
                result.height = Mathf.Max(minHeight, start.height + delta.y);
            }

            windowRect = result;
            normalRect = result;
            lastNormalRect = result;
        }

        private void ApplyWindowDrag(Vector2 mouse)
        {
            Vector2 target = dragStartWindowPos + (mouse - dragStartMouseScreen);
            windowRect.x = target.x;
            windowRect.y = target.y;
            if (minimized)
            {
                SyncNormalRectFromMinimizedWindow();
            }
            else
            {
                normalRect = windowRect;
                lastNormalRect = windowRect;
            }
        }

        private void SyncNormalRectFromMinimizedWindow()
        {
            if (rectBeforeMinimize != Rect.zero)
            {
                rectBeforeMinimize.x = windowRect.x;
                rectBeforeMinimize.y = windowRect.y;
                rectBeforeMinimize.width = windowRect.width;
            }
            if (normalRect != Rect.zero)
            {
                normalRect.x = windowRect.x;
                normalRect.y = windowRect.y;
                normalRect.width = windowRect.width;
                lastNormalRect = normalRect;
            }
        }

        private void UpdateResizeCursor(ResizeEdges edges)
        {
            if (edges == activeCursorEdges)
            {
                return;
            }
            activeCursorEdges = edges;
            PanelCursors.Apply(edges);
        }

        private void ResetCursor()
        {
            if (activeCursorEdges == ResizeEdges.None)
            {
                return;
            }
            activeCursorEdges = ResizeEdges.None;
            PanelCursors.RestoreDefault();
        }

        public override void Notify_ResolutionChanged()
        {
            windowAnimating = false;
            windowAnimKind = WindowAnimKind.None;
            resizing = false;
            resizeEdges = ResizeEdges.None;
            draggingWindow = false;
            pendingMaximizedDrag = false;
            ResetCursor();
            if (closing)
            {
                return;
            }
            Rect safeNormal = EnsureReachableRect(NormalOrFallbackRect());
            normalRect = safeNormal;
            lastNormalRect = safeNormal;
            if (rectBeforeMinimize != Rect.zero)
            {
                rectBeforeMinimize = EnsureReachableRect(rectBeforeMinimize);
            }
            if (maximized)
            {
                windowRect = MaximizedRect();
            }
            else if (minimized)
            {
                float width = Mathf.Min(safeNormal.width, Verse.UI.screenWidth);
                windowRect = EnsureReachableRect(new Rect(safeNormal.x, safeNormal.y, width, MinimizedFullHeight));
            }
            else
            {
                windowRect = safeNormal;
            }
        }

        public override void PostOpen()
        {
            base.PostOpen();
            UiAnim.ResetAll();
            EnsureScanned();
            StartOpenAnimation();
        }

        public override void PreClose()
        {
            if (!closing)
            {
                SaveNormalRect();
            }
            // Waylith IMGUI 同一帧的第二次 Dispatch 仍可能回调已移除窗口的 DoWindowContents；
            // 保持 closing 并把 preClosed 置位，避免 pending 回调把关闭动画目标写回 normalRect。
            closing = true;
            preClosed = true;
            resizing = false;
            resizeEdges = ResizeEdges.None;
            draggingWindow = false;
            pendingMaximizedDrag = false;
            windowAnimating = false;
            windowAnimKind = WindowAnimKind.None;
            ResetCursor();
            base.PreClose();
            ManyCatsBridge.FlushPendingSaves(force: true);
            MoonLightQoLMod.NotifyPseudoTranslationSettingChangedIfNeeded();
            if (MoonLightQoLMod.Instance != null)
            {
                MoonLightQoLMod.Instance.SaveSettingsIfDirty();
            }
        }

        public override void DoWindowContents(Rect inRect)
        {
            if (preClosed)
            {
                return;
            }
            if (closing && !windowAnimating)
            {
                Close();
                return;
            }
            if (!closing && !maximized && !minimized && !windowAnimating && !resizing && !draggingWindow && normalRect != Rect.zero && normalRect != windowRect)
            {
                normalRect = windowRect;
                lastNormalRect = windowRect;
            }

            Rect card = new Rect(0f, 0f, inRect.width, inRect.height).ContractedBy(ShadowInset);
            if (card.width < 20f || card.height < 20f)
            {
                return;
            }

            const float border = 1f;
            float windowRadius = MD3Theme.WindowCornerRadius;
            Color borderColor = MD3Theme.WindowBorder;
            Color windowShadow = MD3Theme.Shadow;
            MD3Widgets.DrawRoundedRect(new Rect(card.x, card.y + 2f, card.width, card.height), windowShadow, windowRadius);
            MD3Widgets.DrawRoundedRect(card, borderColor, windowRadius);
            Rect innerCard = card.ContractedBy(border);
            MD3Widgets.DrawRoundedRect(innerCard, MD3Theme.Surface, Mathf.Max(0f, windowRadius - border));

            // 最小化折叠动画期间保持正常布局绘制，随卡片收缩裁切；动画结束后才切换为折叠标题栏。
            bool minimizeCollapsing = windowAnimating && windowAnimKind == WindowAnimKind.Minimize;
            bool visualMinimized = minimized && !minimizeCollapsing;
            Rect titleBar = visualMinimized
                ? innerCard
                : new Rect(innerCard.x, innerCard.y, innerCard.width, TitleBarHeight - border);
            if (DrawTitleBar(titleBar, visualMinimized))
            {
                return;
            }

            if (!maximized && !resizing && !windowAnimating && !closing
                && Event.current.type == EventType.MouseDown
                && Event.current.button == 0)
            {
                Vector2 resizeMouseScreen = Verse.UI.MousePositionOnUIInverted;
                if (Find.WindowStack == null || (Find.WindowStack.GetsInput(this) && Find.WindowStack.GetWindowAt(resizeMouseScreen) == this))
                {
                    // 标题栏顶部与上边缘 6px 缩放带重叠：鼠标按下事件可能早于 WindowUpdate，
                    // 这里优先开始缩放，避免被标题栏拖动抢走。
                    if (TryBeginResizeAt(resizeMouseScreen, true))
                    {
                        Event.current.Use();
                    }
                }
            }

            if (maximized && !minimized && !resizing && !windowAnimating && !closing
                && Event.current.type == EventType.MouseDown
                && Event.current.button == 0)
            {
                Rect maxDragArea = GetTitleBarDragArea(titleBar);
                if (maxDragArea.Contains(Event.current.mousePosition))
                {
                    Vector2 mouseScreen = Verse.UI.MousePositionOnUIInverted;
                    if (Find.WindowStack == null || (Find.WindowStack.GetsInput(this) && Find.WindowStack.GetWindowAt(mouseScreen) == this))
                    {
                        BeginPendingMaximizedDrag(mouseScreen);
                        Event.current.Use();
                    }
                }
            }

            if (!maximized && !resizing && !windowAnimating && !closing)
            {
                Rect dragArea = GetTitleBarDragArea(titleBar);
                if (Event.current.type == EventType.MouseDown
                    && Event.current.button == 0
                    && dragArea.Contains(Event.current.mousePosition))
                {
                    Vector2 mouseScreen = Verse.UI.MousePositionOnUIInverted;
                    if (CanStartWindowDrag(mouseScreen))
                    {
                        draggingWindow = true;
                        dragStartMouseScreen = mouseScreen;
                        dragStartWindowPos = windowRect.position;
                        Event.current.Use();
                    }
                }
            }

            if (!visualMinimized)
            {
                // Fluent 2：标题栏与窗口导航区共同融入同一 Mica Base，不画割裂窗口的标题栏底色条 / 分割线。
                if (!MD3Theme.IsFluent)
                {
                    Color divider = MD3Theme.Outline;
                    divider.a = 0.35f;
                    Widgets.DrawRectFast(new Rect(innerCard.x, titleBar.yMax, innerCard.width, 1f), divider);
                }

                Rect body = new Rect(
                    innerCard.x + BodyPadding,
                    titleBar.yMax + BodyPadding,
                    innerCard.width - BodyPadding * 2f,
                    innerCard.yMax - titleBar.yMax - BodyPadding * 2f);
                if (body.width > 10f && body.height > 10f)
                {
                    DrawPanelContent(body);
                }
            }
        }

        private static Rect GetTitleBarDragArea(Rect titleBar)
        {
            float reserved = 8f + CaptionButtonWidth * 3f + 8f + StyleToggleWidth;
            return new Rect(titleBar.x, titleBar.y, Mathf.Max(0f, titleBar.width - reserved), titleBar.height);
        }

        private bool DrawTitleBar(Rect titleBar, bool titleOnly)
        {
            Color titleBarColor = MD3Theme.TitleBarSurface;
            float titleRadius = MD3Theme.WindowCornerRadius - 1f;
            MD3Widgets.DrawRoundedRect(titleBar, titleBarColor, titleRadius);
            if (!titleOnly && titleBar.height > titleRadius)
            {
                // 仅保留顶部圆角，底部与内容区平直衔接。
                Widgets.DrawRectFast(new Rect(titleBar.x, titleBar.yMax - titleRadius, titleBar.width, titleRadius), titleBarColor);
            }

            float capY = titleBar.y + (titleBar.height - CaptionButtonHeight) * 0.5f;
            Rect closeRect = new Rect(titleBar.xMax - 8f - CaptionButtonWidth, capY, CaptionButtonWidth, CaptionButtonHeight);
            Rect maximizeRect = new Rect(closeRect.x - CaptionButtonWidth, capY, CaptionButtonWidth, CaptionButtonHeight);
            Rect minimizeRect = new Rect(maximizeRect.x - CaptionButtonWidth, capY, CaptionButtonWidth, CaptionButtonHeight);
            Rect styleRect = new Rect(
                minimizeRect.x - 8f - StyleToggleWidth,
                titleBar.y + (titleBar.height - StyleToggleHeight) * 0.5f,
                StyleToggleWidth,
                StyleToggleHeight);

            string minimizeTip = minimized ? "MLQ.WindowUnminimize".Translate() : "MLQ.WindowMinimize".Translate();
            string maximizeTip = maximized ? "MLQ.WindowRestore".Translate() : "MLQ.WindowMaximize".Translate();
            float minimizeGlyphT = UiAnim.State(6311, minimized, 24f);
            float maximizeGlyphT = UiAnim.State(6312, maximized && !minimized, 24f);
            bool interactive = !windowAnimating && !closing;
            DrawUiStyleToggle(styleRect, interactive);
            bool minimizeClicked = DrawCaptionButton(
                minimizeRect,
                PanelGlyphs.Minimize,
                PanelGlyphs.Restore,
                minimizeGlyphT,
                minimizeTip,
                false,
                6301,
                interactive);
            bool maximizeClicked = DrawCaptionButton(
                maximizeRect,
                PanelGlyphs.Maximize,
                PanelGlyphs.Restore,
                maximizeGlyphT,
                maximizeTip,
                false,
                6302,
                interactive);
            bool closeClicked = DrawCaptionButton(
                closeRect,
                PanelGlyphs.Close,
                null,
                0f,
                "MLQ.WindowClose".Translate(),
                true,
                6303,
                interactive);

            DrawAppIconAndTitle(titleBar, styleRect.x - 10f, titleBarColor);

            if (closeClicked)
            {
                draggingWindow = false;
                resizing = false;
                BeginCloseAnimation();
                Event.current.Use();
                return true;
            }
            if (minimizeClicked)
            {
                draggingWindow = false;
                resizing = false;
                if (minimized)
                {
                    RestoreFromMinimize();
                }
                else
                {
                    Minimize();
                }
                UpdateResizeCursor(ResizeEdges.None);
                Event.current.Use();
                return true;
            }
            if (maximizeClicked)
            {
                draggingWindow = false;
                resizing = false;
                if (minimized)
                {
                    minimized = false;
                    wasMaximizedBeforeMinimize = false;
                    normalRect = NormalOrFallbackRect();
                    maximized = true;
                    StartWindowAnimation(MaximizedRect(), WindowAnimDurationMax, WindowAnimKind.Geometry);
                }
                else
                {
                    ToggleMaximize();
                }
                UpdateResizeCursor(ResizeEdges.None);
                Event.current.Use();
                return true;
            }

            Rect dragArea = GetTitleBarDragArea(titleBar);
            if (Event.current.type == EventType.MouseDown
                && Event.current.button == 0
                && Event.current.clickCount == 2
                && !resizing
                && !windowAnimating
                && !closing
                && HitTestActiveResizeEdges(Verse.UI.MousePositionOnUIInverted) == ResizeEdges.None
                && dragArea.Contains(Event.current.mousePosition))
            {
                draggingWindow = false;
                if (minimized)
                {
                    RestoreFromMinimize();
                }
                else
                {
                    ToggleMaximize();
                }
                Event.current.Use();
                return true;
            }

            return false;
        }

        private bool DrawCaptionButton(
            Rect rect,
            Texture2D glyph,
            Texture2D alternateGlyph,
            float alternateT,
            string tooltip,
            bool isClose,
            int animationId,
            bool interactive)
        {
            float hover = UiAnim.State(animationId, interactive && Mouse.IsOver(rect), 24f);
            if (hover > 0.005f)
            {
                Color hoverBg = isClose ? MD3Theme.Error : MD3Theme.HoverStateLayer;
                hoverBg.a *= hover;
                MD3Widgets.DrawRoundedRect(rect, hoverBg, MD3Theme.ControlCornerRadius);
            }
            Color glyphColor = isClose
                ? Color.Lerp(MD3Theme.OnSurface, MD3Theme.OnError, hover)
                : MD3Theme.OnSurface;
            Rect glyphRect = new Rect(rect.center.x - 7f, rect.center.y - 7f, 14f, 14f);
            if (alternateGlyph == null || alternateT <= 0.005f)
            {
                DrawGlyph(glyphRect, glyph, glyphColor);
            }
            else if (alternateT >= 0.995f)
            {
                DrawGlyph(glyphRect, alternateGlyph, glyphColor);
            }
            else
            {
                DrawGlyph(glyphRect, glyph, UiAnim.WithAlphaMul(glyphColor, 1f - alternateT));
                DrawGlyph(glyphRect, alternateGlyph, UiAnim.WithAlphaMul(glyphColor, alternateT));
            }
            if (!interactive)
            {
                return false;
            }
            TooltipHandler.TipRegion(rect, tooltip);
            return Widgets.ButtonInvisible(rect);
        }

        private void DrawUiStyleToggle(Rect rect, bool interactive)
        {
            bool fluent = MD3Theme.IsFluent;
            bool hovered = interactive && Mouse.IsOver(rect);
            float hover = UiAnim.State(6401, hovered, 22f);
            float pressed = UiAnim.State(6402, hovered && Input.GetMouseButton(0), 32f);
            float radius = MD3Theme.ButtonCornerRadius(rect.height);
            Color bg = fluent ? MD3Theme.ControlFill : MD3Theme.SurfaceContainerHigh;
            Color borderColor = fluent ? MD3Theme.ControlStroke : MD3Theme.WithAlpha(MD3Theme.Outline, 0.7f);
            MD3Widgets.DrawRoundedRectOutline(rect, borderColor, radius, 1f, bg);
            float stateAlpha = Mathf.Max(hover * 0.08f, pressed * 0.12f);
            if (stateAlpha > 0.005f && rect.width > 2f && rect.height > 2f)
            {
                Color content = fluent ? MD3Theme.OnSurface : MD3Theme.Primary;
                MD3Widgets.DrawRoundedRect(rect.ContractedBy(1f), MD3Theme.WithAlpha(content, content.a * stateAlpha), Mathf.Max(0f, radius - 1f));
            }
            if (fluent)
            {
                MD3Widgets.DrawFluentTopHighlight(rect, radius);
            }
            string label = (fluent ? "MLQ.UiStyleFluentShort" : "MLQ.UiStyleMD3Short").Translate();
            MD3Text.DrawLabel(rect, label, fluent ? MD3Theme.OnSurface : MD3Theme.Primary, TextAnchor.MiddleCenter, GameFont.Small);
            if (!interactive)
            {
                return;
            }
            string currentName = (fluent ? "MLQ.UiStyleFluent" : "MLQ.UiStyleMD3").Translate();
            string nextName = (fluent ? "MLQ.UiStyleMD3" : "MLQ.UiStyleFluent").Translate();
            TooltipHandler.TipRegion(rect, "MLQ.UiStyleToggleTip".Translate(currentName, nextName));
            if (Widgets.ButtonInvisible(rect))
            {
                MoonLightQoLMod.ToggleUiStyle();
                Event.current.Use();
            }
        }

        private void DrawAppIconAndTitle(Rect titleBar, float titleAreaMaxX, Color titleBarColor)
        {
            float iconSize = 20f;
            Rect iconRect = new Rect(titleBar.x + 16f, titleBar.y + (titleBar.height - iconSize) * 0.5f, iconSize, iconSize);
            MD3Widgets.DrawRoundedRect(iconRect, MD3Theme.Primary, iconSize * 0.5f);
            Rect cutout = new Rect(iconRect.x + 7f, iconRect.y - 3f, 18f, 18f);
            MD3Widgets.DrawRoundedRect(cutout, titleBarColor, 9f);

            float textX = iconRect.xMax + 12f;
            float textWidth = Mathf.Max(40f, titleAreaMaxX - textX);
            Color oldColor = GUI.color;
            GUI.color = MD3Theme.OnSurface;
            Text.Font = GameFont.Small;
            Text.Anchor = TextAnchor.MiddleLeft;
            Text.WordWrap = false;
            Widgets.Label(new Rect(textX, titleBar.y, textWidth, titleBar.height), "MLQ.PanelTitle".Translate());
            GUI.color = oldColor;
            Text.Anchor = TextAnchor.UpperLeft;
            Text.WordWrap = true;
        }

        private void DrawGlyph(Rect rect, Texture2D glyph, Color color)
        {
            if (glyph == null)
            {
                return;
            }
            Color oldColor = GUI.color;
            GUI.color = color;
            GUI.DrawTexture(rect, glyph, ScaleMode.ScaleToFit, true);
            GUI.color = oldColor;
        }

        private void BeginPendingMaximizedDrag(Vector2 mouseScreen)
        {
            pendingMaximizedDrag = true;
            pendingMaxDragMouse = mouseScreen;
            pendingMaxDragRatioX = Mathf.Clamp01((mouseScreen.x - windowRect.x) / Mathf.Max(1f, windowRect.width));
            pendingMaxDragOffsetY = mouseScreen.y - windowRect.y;
        }

        private void BeginRestoreDragFromMaximized(Vector2 mouseScreen)
        {
            if (!maximized)
            {
                pendingMaximizedDrag = false;
                return;
            }
            Rect baseRect = NormalOrFallbackRect();
            if (baseRect.width <= 0f || baseRect.height <= 0f)
            {
                pendingMaximizedDrag = false;
                return;
            }
            Rect restored = new Rect(
                mouseScreen.x - pendingMaxDragRatioX * baseRect.width,
                mouseScreen.y - pendingMaxDragOffsetY,
                baseRect.width,
                baseRect.height);
            maximized = false;
            wasMaximizedBeforeMinimize = false;
            resizing = false;
            resizeEdges = ResizeEdges.None;
            windowAnimating = false;
            windowAnimKind = WindowAnimKind.None;
            windowRect = restored;
            normalRect = restored;
            lastNormalRect = restored;
            pendingMaximizedDrag = false;
            draggingWindow = true;
            dragStartMouseScreen = mouseScreen;
            dragStartWindowPos = restored.position;
            UpdateResizeCursor(ResizeEdges.None);
        }

        private void Minimize()
        {
            if (minimized)
            {
                return;
            }
            pendingMaximizedDrag = false;
            bool wasMaximized = maximized;
            wasMaximizedBeforeMinimize = wasMaximized;
            Rect baseRect = wasMaximized ? NormalOrFallbackRect() : windowRect;
            if (wasMaximized)
            {
                maximized = false;
            }
            rectBeforeMinimize = baseRect;
            minimized = true;
            Rect collapsed = new Rect(baseRect.x, baseRect.y, baseRect.width, MinimizedFullHeight);
            StartWindowAnimation(collapsed, WindowAnimDurationMin, WindowAnimKind.Minimize);
        }

        private void RestoreFromMinimize()
        {
            if (!minimized)
            {
                return;
            }
            minimized = false;
            if (wasMaximizedBeforeMinimize)
            {
                wasMaximizedBeforeMinimize = false;
                maximized = true;
                StartWindowAnimation(MaximizedRect(), WindowAnimDurationMax, WindowAnimKind.Geometry);
            }
            else
            {
                Rect restored = rectBeforeMinimize == Rect.zero ? NormalOrFallbackRect() : rectBeforeMinimize;
                normalRect = restored;
                StartWindowAnimation(restored, WindowAnimDurationMax, WindowAnimKind.Geometry);
            }
        }

        private void ToggleMaximize()
        {
            pendingMaximizedDrag = false;
            if (maximized)
            {
                maximized = false;
                Rect restored = NormalOrFallbackRect();
                normalRect = restored;
                StartWindowAnimation(restored, WindowAnimDurationMax, WindowAnimKind.Geometry);
            }
            else
            {
                SaveNormalRect();
                maximized = true;
                StartWindowAnimation(MaximizedRect(), WindowAnimDurationMax, WindowAnimKind.Geometry);
            }
        }

        private void StartOpenAnimation()
        {
            Rect target = windowRect;
            windowRect = ScaleRectAroundCenter(target, 0.94f);
            StartWindowAnimation(target, WindowAnimDurationOpen, WindowAnimKind.Open);
        }

        private void BeginCloseAnimation()
        {
            if (closing)
            {
                return;
            }
            pendingMaximizedDrag = false;
            closing = true;
            draggingWindow = false;
            resizing = false;
            resizeEdges = ResizeEdges.None;
            UpdateResizeCursor(ResizeEdges.None);
            Rect target = ScaleRectAroundCenter(windowRect, 0.94f);
            StartWindowAnimation(target, WindowAnimDurationClose, WindowAnimKind.Close);
        }

        private void StartWindowAnimation(Rect target, float duration, WindowAnimKind kind)
        {
            windowAnimStartRect = windowRect;
            windowAnimTargetRect = target;
            windowAnimStartTime = Time.realtimeSinceStartup;
            windowAnimDuration = Mathf.Max(0.01f, duration);
            windowAnimating = true;
            windowAnimKind = kind;
        }

        private void UpdateWindowAnimation()
        {
            float elapsed = Time.realtimeSinceStartup - windowAnimStartTime;
            float t = Mathf.Clamp01(elapsed / windowAnimDuration);
            float eased = UiAnim.EaseOutCubic(t);
            windowRect = new Rect(
                Mathf.Lerp(windowAnimStartRect.x, windowAnimTargetRect.x, eased),
                Mathf.Lerp(windowAnimStartRect.y, windowAnimTargetRect.y, eased),
                Mathf.Lerp(windowAnimStartRect.width, windowAnimTargetRect.width, eased),
                Mathf.Lerp(windowAnimStartRect.height, windowAnimTargetRect.height, eased));
            if (t >= 1f)
            {
                windowAnimating = false;
                windowRect = windowAnimTargetRect;
                WindowAnimKind finishedKind = windowAnimKind;
                windowAnimKind = WindowAnimKind.None;
                if (finishedKind == WindowAnimKind.Close)
                {
                    return;
                }
                if (!maximized && !minimized)
                {
                    normalRect = windowAnimTargetRect;
                    lastNormalRect = windowAnimTargetRect;
                }
            }
        }

        private static Rect MaximizedRect()
        {
            return new Rect(0f, 0f, Verse.UI.screenWidth, Verse.UI.screenHeight);
        }

        private void SaveNormalRect()
        {
            if (closing)
            {
                return;
            }
            if (!maximized && !minimized && !windowAnimating)
            {
                normalRect = windowRect;
            }
            if (normalRect != Rect.zero)
            {
                lastNormalRect = normalRect;
            }
        }

        private Rect NormalOrFallbackRect()
        {
            if (normalRect != Rect.zero)
            {
                return normalRect;
            }
            if (lastNormalRect != Rect.zero)
            {
                return lastNormalRect;
            }
            return DefaultWindowRect();
        }

        private static Rect DefaultWindowRect()
        {
            float maxWidth = Mathf.Max(200f, Verse.UI.screenWidth - 32f);
            float maxHeight = Mathf.Max(200f, Verse.UI.screenHeight - 64f);
            float width = Mathf.Min(DefaultContentWidth + WindowMargin * 2f, maxWidth);
            float height = Mathf.Min(DefaultContentHeight + WindowMargin * 2f, maxHeight);
            width = Mathf.Max(width, Mathf.Min(MinContentWidth + WindowMargin * 2f, Verse.UI.screenWidth));
            height = Mathf.Max(height, Mathf.Min(MinContentHeight + WindowMargin * 2f, Verse.UI.screenHeight));
            return new Rect((Verse.UI.screenWidth - width) * 0.5f, (Verse.UI.screenHeight - height) * 0.5f, width, height);
        }

        private static Rect ScaleRectAroundCenter(Rect rect, float scale)
        {
            float width = Mathf.Max(80f, rect.width * scale);
            float height = Mathf.Max(40f, rect.height * scale);
            return new Rect(rect.center.x - width * 0.5f, rect.center.y - height * 0.5f, width, height);
        }

        /// <summary>仅用于打开 / 分辨率变化恢复：保证标题栏至少有可抓取区域留在当前屏幕内。</summary>
        private static Rect EnsureReachableRect(Rect rect)
        {
            if (rect.width <= 0f || rect.height <= 0f)
            {
                return DefaultWindowRect();
            }
            float screenW = Mathf.Max(1f, Verse.UI.screenWidth);
            float screenH = Mathf.Max(1f, Verse.UI.screenHeight);
            float minVisibleW = Mathf.Min(180f, Mathf.Min(rect.width, screenW));
            float minVisibleH = Mathf.Min(TitleBarHeight + CardInset, Mathf.Min(rect.height, screenH));
            float minX = minVisibleW - rect.width;
            float maxX = screenW - minVisibleW;
            float maxY = Mathf.Max(0f, screenH - minVisibleH);
            float x = Mathf.Clamp(rect.x, Mathf.Min(minX, maxX), Mathf.Max(minX, maxX));
            float y = Mathf.Clamp(rect.y, 0f, maxY);
            return new Rect(x, y, rect.width, rect.height);
        }
    }
}
