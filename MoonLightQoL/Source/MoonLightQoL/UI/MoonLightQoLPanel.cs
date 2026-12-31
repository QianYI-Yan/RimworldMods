using MoonLightQoL.ManyCats;
using MoonLightQoL.UiKit.Core;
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

        private enum WindowKeyboardMode
        {
            None,
            Move,
            Size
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
        private WindowKeyboardMode keyboardMode = WindowKeyboardMode.None;
        private bool textFieldFocused;
        private readonly int tooltipOwnerId = UiTooltip.AllocateOwnerId();

        private const float CardInset = WindowMargin + ShadowInset;

        private static float TitleBarHeightValue => UiTheme.TitleBarHeight;

        private static float MinimizedFullHeight => TitleBarHeightValue + ShadowInset * 2f + WindowMargin * 2f;

        protected override float Margin => WindowMargin;

        public override Vector2 InitialSize =>
            new Vector2(DefaultContentWidth + WindowMargin * 2f, DefaultContentHeight + WindowMargin * 2f);

        public MoonLightQoLPanel(bool preferDialogLayer = false)
        {
            // 主菜单或从设置/Mod 列表打开时使用 Dialog 层级置顶；游戏内从底栏打开保持非模态 GameUI 层级。
            layer = preferDialogLayer ? WindowLayer.Dialog : WindowLayer.GameUI;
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

        public void SetLayerForContext(bool preferDialogLayer)
        {
            layer = preferDialogLayer ? WindowLayer.Dialog : WindowLayer.GameUI;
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
            keyboardMode = WindowKeyboardMode.None;
            CloseSystemMenu();
            ResetCursor();
        }

        public override void WindowUpdate()
        {
            base.WindowUpdate();
            MoonLightQoL.NeedOverflow.NeedOverflowBridge.FlushPendingSaves(force: false);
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
                keyboardMode = WindowKeyboardMode.None;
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

            if (keyboardMode != WindowKeyboardMode.None)
            {
                HandleKeyboardWindowMode();
                if (keyboardMode != WindowKeyboardMode.None)
                {
                    UpdateResizeCursor(ResizeEdges.None);
                    return;
                }
            }

            if (!textFieldFocused
                && Input.GetKeyDown(KeyCode.W)
                && (Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl)))
            {
                draggingWindow = false;
                resizing = false;
                UpdateResizeCursor(ResizeEdges.None);
                BeginCloseAnimation();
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

            // 月亮应用图标热区优先于左上角缩放带，避免双击关窗/单击菜单被误判定为缩放。
            if (mouse.x <= card.x + UiTheme.LeftInset + 26f && mouse.y <= card.y + UiTheme.TitleBarHeight)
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
            float capW = UiTheme.CaptionButtonWidth;
            float capH = UiTheme.CaptionButtonHeight;
            float capY = UiTheme.CaptionButtonsFlushTop
                ? titleY
                : titleY + (UiTheme.TitleBarHeight - capH) * 0.5f;
            float buttonsX = titleX + titleWidth - UiTheme.CaptionButtonRightMargin - capW * 3f;
            float buttonsXMax = titleX + titleWidth - UiTheme.CaptionButtonRightMargin;
            return mouse.x >= buttonsX && mouse.x <= buttonsXMax
                && mouse.y >= capY && mouse.y <= capY + capH;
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
            keyboardMode = WindowKeyboardMode.None;
            CloseSystemMenu();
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
            manyCatsLastColumnCount = -1;
            manyCatsContentSlideDirection = 1;
            notificationsLastTestStatusKey = string.Empty;
            keyboardMode = WindowKeyboardMode.None;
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
            keyboardMode = WindowKeyboardMode.None;
            CloseSystemMenu();
            ResetCursor();
            base.PreClose();
            ManyCatsBridge.FlushPendingSaves(force: true);
            MoonLightQoL.NeedOverflow.NeedOverflowBridge.FlushPendingSaves(force: true);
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

            UiAnim.BeginFrame();
            UiTooltip.BeginFrame(tooltipOwnerId);
            textFieldFocused = false;

            const float border = 1f;
            float windowRadius = UiTheme.WindowCornerRadius;
            Color borderColor = UiTheme.WindowBorder;
            Color windowShadow = UiTheme.Shadow;
            UiWidgets.DrawRoundedRect(new Rect(card.x, card.y + 2f, card.width, card.height), windowShadow, windowRadius);
            UiWidgets.DrawRoundedRect(card, borderColor, windowRadius);
            Rect innerCard = card.ContractedBy(border);
            UiWidgets.DrawRoundedRect(innerCard, UiTheme.Surface, Mathf.Max(0f, windowRadius - border));

            if (keyboardMode != WindowKeyboardMode.None
                && Event.current.type == EventType.MouseDown
                && Event.current.button == 0)
            {
                keyboardMode = WindowKeyboardMode.None;
                Event.current.Use();
            }
            if (keyboardMode != WindowKeyboardMode.None
                && Event.current.type == EventType.KeyDown)
            {
                KeyCode key = Event.current.keyCode;
                if (key == KeyCode.LeftArrow || key == KeyCode.RightArrow
                    || key == KeyCode.UpArrow || key == KeyCode.DownArrow
                    || key == KeyCode.Return || key == KeyCode.KeypadEnter
                    || key == KeyCode.Escape)
                {
                    Event.current.Use();
                }
            }

            // 最小化折叠动画期间保持正常布局绘制，随卡片收缩裁切；动画结束后才切换为折叠标题栏。
            bool minimizeCollapsing = windowAnimating && windowAnimKind == WindowAnimKind.Minimize;
            bool visualMinimized = minimized && !minimizeCollapsing;
            Rect titleBar = visualMinimized
                ? innerCard
                : new Rect(innerCard.x, innerCard.y, innerCard.width, TitleBarHeightValue);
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
                // 标题栏分割线由风格渲染器决定（MD3 细分割线；Win10 1px 清晰分割线）。
                UiWidgets.DrawTitleBarDivider(innerCard, titleBar.yMax);

                float bodyPadding = UiTheme.BodyPadding;
                Rect body = new Rect(
                    innerCard.x + bodyPadding,
                    titleBar.yMax + bodyPadding,
                    innerCard.width - bodyPadding * 2f,
                    innerCard.yMax - titleBar.yMax - bodyPadding * 2f);
                if (body.width > 10f && body.height > 10f)
                {
                    // 窗口几何动画期间按稳定（最大）布局尺寸绘制内容并用动画窗口裁切，
                    // 避免最大化 / 还原 / 展开过程中每帧按动画宽度重排导致文本高频闪烁。
                    if (windowAnimating && TryGetStableContentLayout(body, out Rect stableLayoutSize))
                    {
                        GUI.BeginGroup(body);
                        try
                        {
                            DrawPanelContent(stableLayoutSize);
                        }
                        finally
                        {
                            GUI.EndGroup();
                        }
                    }
                    else
                    {
                        DrawPanelContent(body);
                    }
                }
            }

            UiWidgets.FlushPendingFocusBlur();
            string focusedControl = GUI.GetNameOfFocusedControl();
            textFieldFocused = focusedControl != null && focusedControl.StartsWith("UiTextField");
            if (textFieldFocused)
            {
                keyboardMode = WindowKeyboardMode.None;
            }

            // MD3 ↔ Win10 风格切换：约 0.14s 的轻盈过渡脉冲，避免整窗 1 帧硬闪。
            float stylePulse = UiAnim.Float(6410, 1f, 28f);
            if (Event.current.type == EventType.Repaint && stylePulse < 0.999f)
            {
                Color pulse = Color.Lerp(UiTheme.Surface, UiTheme.OnSurface, 0.25f);
                pulse.a = (1f - stylePulse) * 0.16f;
                Widgets.DrawRectFast(innerCard, pulse);
            }

            UiTooltip.DrawOverlay(innerCard, tooltipOwnerId);
        }

        private bool TryGetStableContentLayout(Rect body, out Rect layoutRect)
        {
            layoutRect = new Rect(0f, 0f, body.width, body.height);
            if (!windowAnimating || windowAnimKind == WindowAnimKind.None)
            {
                return false;
            }
            float stableWindowWidth = Mathf.Max(windowAnimStartRect.width, windowAnimTargetRect.width);
            float stableWindowHeight = Mathf.Max(windowAnimStartRect.height, windowAnimTargetRect.height);
            float frameOffsetWidth = windowRect.width - body.width;
            float frameOffsetHeight = windowRect.height - body.height;
            float stableBodyWidth = Mathf.Max(1f, stableWindowWidth - frameOffsetWidth);
            float stableBodyHeight = Mathf.Max(1f, stableWindowHeight - frameOffsetHeight);
            if (Mathf.Abs(stableBodyWidth - body.width) < 0.5f && Mathf.Abs(stableBodyHeight - body.height) < 0.5f)
            {
                return false;
            }
            layoutRect = new Rect(0f, 0f, stableBodyWidth, stableBodyHeight);
            return true;
        }

        private static Rect GetTitleBarDragArea(Rect titleBar)
        {
            float reserved = UiTheme.CaptionButtonRightMargin + UiTheme.CaptionButtonWidth * 3f + 8f + StyleToggleWidth;
            float leftInset = UiTheme.LeftInset + 28f;
            return new Rect(titleBar.x + leftInset, titleBar.y, Mathf.Max(0f, titleBar.width - reserved - leftInset), titleBar.height);
        }

        private bool DrawTitleBar(Rect titleBar, bool titleOnly)
        {
            Color titleBarColor = UiTheme.TitleBarSurface;
            float titleRadius = Mathf.Max(0f, UiTheme.WindowCornerRadius - 1f);
            UiWidgets.DrawTitleBarBackground(titleBar, titleRadius, titleOnly);

            float capW = UiTheme.CaptionButtonWidth;
            float capH = UiTheme.CaptionButtonHeight;
            float capY = UiTheme.CaptionButtonsFlushTop
                ? titleBar.y
                : titleBar.y + (titleBar.height - capH) * 0.5f;
            float rightEdge = titleBar.xMax - UiTheme.CaptionButtonRightMargin;
            Rect closeRect = new Rect(rightEdge - capW, capY, capW, capH);
            Rect maximizeRect = new Rect(closeRect.x - capW, capY, capW, capH);
            Rect minimizeRect = new Rect(maximizeRect.x - capW, capY, capW, capH);
            Rect styleRect = new Rect(
                minimizeRect.x - 8f - StyleToggleWidth,
                titleBar.y + (titleBar.height - StyleToggleHeight) * 0.5f,
                StyleToggleWidth,
                StyleToggleHeight);

            string minimizeTip = minimized ? "MLQ.WindowUnminimize".Translate() : "MLQ.WindowMinimize".Translate();
            string maximizeTip = maximized ? "MLQ.WindowRestore".Translate() : "MLQ.WindowMaximize".Translate();
            float minimizeGlyphT = UiAnim.State(6311, minimized, 24f);
            float maximizeGlyphT = UiAnim.State(6312, maximized && !minimized, 24f);
            bool inputAllowed = Find.WindowStack == null || Find.WindowStack.GetsInput(this);
            bool interactive = !windowAnimating && !closing && inputAllowed;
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

            Rect iconHitRect = DrawAppIconAndTitle(titleBar, styleRect.x - 10f, titleBarColor);

            if (interactive && Event.current != null)
            {
                Vector2 mouse = Event.current.mousePosition;
                bool overControls = styleRect.Contains(mouse)
                    || closeRect.Contains(mouse)
                    || maximizeRect.Contains(mouse)
                    || minimizeRect.Contains(mouse);
                if (Event.current.type == EventType.MouseDown && Event.current.button == 0 && iconHitRect.Contains(mouse))
                {
                    if (Event.current.clickCount >= 2)
                    {
                        draggingWindow = false;
                        resizing = false;
                        keyboardMode = WindowKeyboardMode.None;
                        CloseSystemMenu();
                        BeginCloseAnimation();
                        Event.current.Use();
                        return true;
                    }
                    draggingWindow = false;
                    resizing = false;
                    OpenSystemMenuAt(
                        new Vector2(
                            windowRect.x + WindowMargin + iconHitRect.x + 2f,
                            windowRect.y + WindowMargin + titleBar.yMax + 2f),
                        fromAppIcon: true);
                    Event.current.Use();
                }
                else if (Event.current.type == EventType.MouseDown
                    && Event.current.button == 1
                    && titleBar.Contains(mouse)
                    && !overControls)
                {
                    OpenSystemMenuAt(
                        new Vector2(
                            windowRect.x + WindowMargin + mouse.x + 2f,
                            windowRect.y + WindowMargin + mouse.y + 2f),
                        fromAppIcon: false);
                    Event.current.Use();
                }
            }

            if (keyboardMode != WindowKeyboardMode.None)
            {
                string hintKey = keyboardMode == WindowKeyboardMode.Move ? "MLQ.SysMenuMoveHint" : "MLQ.SysMenuSizeHint";
                float hintLeft = titleBar.x + UiTheme.LeftInset + 200f;
                float hintRight = styleRect.x - 10f;
                if (hintRight > hintLeft + 60f)
                {
                    UiText.DrawLabel(
                        new Rect(hintLeft, titleBar.y, hintRight - hintLeft, titleBar.height),
                        hintKey.Translate(),
                        UiTheme.Primary,
                        TextAnchor.MiddleRight,
                        GameFont.Tiny);
                }
            }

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
                && CanStartWindowDrag(Verse.UI.MousePositionOnUIInverted)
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
            bool hovered = interactive && Mouse.IsOver(rect);
            float hover = UiAnim.State(animationId, hovered, 24f);
            float pressed = UiAnim.State(animationId + 200, hovered && Input.GetMouseButton(0), 32f);
            if (hover > 0.005f)
            {
                Color hoverBg = isClose ? UiTheme.Error : UiTheme.HoverStateLayer;
                if (pressed > 0.005f)
                {
                    hoverBg = isClose
                        ? Color.Lerp(hoverBg, Color.black, pressed * 0.22f)
                        : Color.Lerp(hoverBg, UiTheme.OnSurface, pressed * 0.10f);
                }
                hoverBg.a *= hover;
                UiWidgets.DrawRoundedRect(rect, hoverBg, UiTheme.ControlCornerRadius);
            }
            Color glyphColor = isClose
                ? Color.Lerp(UiTheme.OnSurface, UiTheme.OnError, hover)
                : UiTheme.OnSurface;
            Rect glyphRect = new Rect(
                Mathf.Round(rect.center.x - 7f),
                Mathf.Round(rect.center.y - 7f),
                14f,
                14f);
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
            UiTooltip.Register(rect, tooltip);
            return Widgets.ButtonInvisible(rect);
        }

        private void DrawUiStyleToggle(Rect rect, bool interactive)
        {
            bool hovered = interactive && Mouse.IsOver(rect);
            float hover = UiAnim.State(6401, hovered, 22f);
            float pressed = UiAnim.State(6402, hovered && Input.GetMouseButton(0), 32f);
            UiStyleKind currentStyle = UiTheme.CurrentStyle;
            string label = MoonLightQoLMod.UiStyleShortNameKey(currentStyle).Translate();
            UiWidgets.DrawStyleToggleButton(rect, label, hover, pressed);
            if (!interactive)
            {
                return;
            }
            string currentName = MoonLightQoLMod.UiStyleDisplayNameKey(currentStyle).Translate();
            string nextName = MoonLightQoLMod.UiStyleDisplayNameKey(MoonLightQoLMod.OtherUiStyleKind(currentStyle)).Translate();
            UiTooltip.Register(rect, "MLQ.UiStyleToggleTip".Translate(currentName, nextName));
            if (Widgets.ButtonInvisible(rect))
            {
                MoonLightQoLMod.ToggleUiStyle();
                UiAnim.SetFloat(6410, 0f);
                Event.current.Use();
            }
        }

        private Rect DrawAppIconAndTitle(Rect titleBar, float titleAreaMaxX, Color titleBarColor)
        {
            float iconSize = 20f;
            float iconX = titleBar.x + UiTheme.LeftInset;
            Rect iconRect = new Rect(
                Mathf.Round(iconX),
                Mathf.Round(titleBar.y + (titleBar.height - iconSize) * 0.5f),
                iconSize,
                iconSize);
            Rect iconHitRect = new Rect(iconX - 6f, titleBar.y, iconSize + 12f, titleBar.height);

            // 原生 Windows 10 标题栏应用图标没有悬停背景高亮块；图标保持静态绘制。
            Color cutoutColor = titleBarColor;
            Color iconColor = UiTheme.Primary;
            UiWidgets.DrawRoundedRect(iconRect, iconColor, iconSize * 0.5f);
            Rect cutout = new Rect(iconRect.x + 7f, iconRect.y - 3f, 18f, 18f);
            UiWidgets.DrawRoundedRect(cutout, cutoutColor, 9f);

            float textX = iconRect.xMax + 12f;
            float textWidth = Mathf.Max(40f, titleAreaMaxX - textX);
            GameFont oldFont = Text.Font;
            TextAnchor oldAnchor = Text.Anchor;
            bool oldWrap = Text.WordWrap;
            try
            {
                Text.Font = GameFont.Small;
                UiText.DrawLabelEllipsized(
                    new Rect(textX, titleBar.y, textWidth, titleBar.height),
                    "MLQ.PanelTitle".Translate(),
                    UiTheme.OnSurface,
                    TextAnchor.MiddleLeft,
                    GameFont.Small);
            }
            finally
            {
                Text.Font = oldFont;
                Text.Anchor = oldAnchor;
                Text.WordWrap = oldWrap;
            }
            return iconHitRect;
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

        internal bool SystemMenuCanRestore => maximized || minimized;
        internal bool SystemMenuCanMove => !maximized;
        internal bool SystemMenuCanSize => !maximized && !minimized;
        internal bool SystemMenuCanMinimize => !minimized;
        internal bool SystemMenuCanMaximize => !maximized;

        internal void ExecuteSystemMenuAction(SystemMenuAction action)
        {
            draggingWindow = false;
            resizing = false;
            resizeEdges = ResizeEdges.None;
            pendingMaximizedDrag = false;
            keyboardMode = WindowKeyboardMode.None;
            switch (action)
            {
                case SystemMenuAction.Restore:
                    if (minimized)
                    {
                        RestoreFromMinimize();
                    }
                    else if (maximized)
                    {
                        ToggleMaximize();
                    }
                    break;
                case SystemMenuAction.Move:
                    if (SystemMenuCanMove)
                    {
                        keyboardMode = WindowKeyboardMode.Move;
                    }
                    break;
                case SystemMenuAction.Size:
                    if (SystemMenuCanSize)
                    {
                        keyboardMode = WindowKeyboardMode.Size;
                    }
                    break;
                case SystemMenuAction.Minimize:
                    if (!minimized)
                    {
                        Minimize();
                    }
                    break;
                case SystemMenuAction.Maximize:
                    if (!maximized)
                    {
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
                    }
                    break;
                case SystemMenuAction.Close:
                    BeginCloseAnimation();
                    break;
            }
            UpdateResizeCursor(ResizeEdges.None);
        }

        private void OpenSystemMenuAt(Vector2 screenAnchor, bool fromAppIcon)
        {
            if (windowAnimating || closing || Find.WindowStack == null)
            {
                return;
            }
            CloseSystemMenu();
            Vector2 windowSize = SystemMenuWindow.ComputeWindowSize();
            float screenW = Mathf.Max(1f, Verse.UI.screenWidth);
            float screenH = Mathf.Max(1f, Verse.UI.screenHeight);
            float x = Mathf.Clamp(screenAnchor.x - SystemMenuWindow.ShadowInset, 0f, Mathf.Max(0f, screenW - windowSize.x));
            float y = Mathf.Clamp(screenAnchor.y - SystemMenuWindow.ShadowInset, 0f, Mathf.Max(0f, screenH - windowSize.y));
            Find.WindowStack.Add(new SystemMenuWindow(this, new Rect(x, y, windowSize.x, windowSize.y), fromAppIcon));
        }

        internal bool IsScreenPointOnAppIcon(Vector2 screenPoint)
        {
            Vector2 local = screenPoint - new Vector2(windowRect.x + WindowMargin, windowRect.y + WindowMargin);
            float localWidth = Mathf.Max(0f, windowRect.width - WindowMargin * 2f);
            float localHeight = Mathf.Max(0f, windowRect.height - WindowMargin * 2f);
            Rect innerCard = new Rect(0f, 0f, localWidth, localHeight).ContractedBy(ShadowInset).ContractedBy(1f);
            Rect iconHit = new Rect(
                innerCard.x + UiTheme.LeftInset - 6f,
                innerCard.y,
                32f,
                UiTheme.TitleBarHeight);
            return iconHit.Contains(local);
        }

        internal void HandleAppIconDoubleClick()
        {
            draggingWindow = false;
            resizing = false;
            keyboardMode = WindowKeyboardMode.None;
            if (!closing)
            {
                BeginCloseAnimation();
            }
        }

        internal void CloseSystemMenu()
        {
            if (Find.WindowStack == null)
            {
                return;
            }
            SystemMenuWindow menu = Find.WindowStack.WindowOfType<SystemMenuWindow>();
            if (menu != null)
            {
                Find.WindowStack.TryRemove(menu, false);
            }
        }

        private void HandleKeyboardWindowMode()
        {
            if (keyboardMode == WindowKeyboardMode.None)
            {
                return;
            }
            if (Input.GetKeyDown(KeyCode.Escape) || Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter))
            {
                keyboardMode = WindowKeyboardMode.None;
                SaveNormalRect();
                return;
            }
            if (Input.GetMouseButtonDown(0))
            {
                keyboardMode = WindowKeyboardMode.None;
                return;
            }
            float dx = 0f;
            float dy = 0f;
            if (Input.GetKeyDown(KeyCode.LeftArrow)) dx -= 16f;
            if (Input.GetKeyDown(KeyCode.RightArrow)) dx += 16f;
            if (Input.GetKeyDown(KeyCode.UpArrow)) dy -= 16f;
            if (Input.GetKeyDown(KeyCode.DownArrow)) dy += 16f;
            if (Mathf.Abs(dx) < 0.01f && Mathf.Abs(dy) < 0.01f)
            {
                return;
            }
            if (keyboardMode == WindowKeyboardMode.Move)
            {
                windowRect.x += dx;
                windowRect.y += dy;
                if (minimized)
                {
                    SyncNormalRectFromMinimizedWindow();
                }
                else
                {
                    normalRect = windowRect;
                    lastNormalRect = windowRect;
                }
                return;
            }
            if (maximized || minimized)
            {
                keyboardMode = WindowKeyboardMode.None;
                return;
            }
            float minWidth = MinContentWidth + WindowMargin * 2f;
            float minHeight = MinContentHeight + WindowMargin * 2f;
            windowRect.width = Mathf.Max(minWidth, windowRect.width + dx);
            windowRect.height = Mathf.Max(minHeight, windowRect.height + dy);
            normalRect = windowRect;
            lastNormalRect = windowRect;
        }

        private void Minimize()
        {
            if (minimized)
            {
                return;
            }
            keyboardMode = WindowKeyboardMode.None;
            CloseSystemMenu();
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
            keyboardMode = WindowKeyboardMode.None;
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
            SaveNormalRect();
            keyboardMode = WindowKeyboardMode.None;
            CloseSystemMenu();
            pendingMaximizedDrag = false;
            closing = true;
            draggingWindow = false;
            resizing = false;
            resizeEdges = ResizeEdges.None;
            UpdateResizeCursor(ResizeEdges.None);
            if (!UiAnim.Enabled)
            {
                windowAnimating = false;
                windowAnimKind = WindowAnimKind.None;
                Close();
                return;
            }
            Rect target = ScaleRectAroundCenter(windowRect, 0.94f);
            StartWindowAnimation(target, WindowAnimDurationClose, WindowAnimKind.Close);
        }

        private void StartWindowAnimation(Rect target, float duration, WindowAnimKind kind)
        {
            windowAnimStartRect = windowRect;
            windowAnimTargetRect = target;
            windowAnimStartTime = Time.realtimeSinceStartup;
            windowAnimDuration = Mathf.Max(0.01f, duration / Mathf.Max(0.25f, UiAnim.SpeedScale));
            windowAnimKind = kind;
            if (!UiAnim.Enabled)
            {
                windowAnimating = false;
                windowRect = target;
                CompleteWindowAnimation(kind);
                return;
            }
            windowAnimating = true;
        }

        private void CompleteWindowAnimation(WindowAnimKind finishedKind)
        {
            windowAnimating = false;
            windowRect = windowAnimTargetRect;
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

        private void UpdateWindowAnimation()
        {
            if (!UiAnim.Enabled)
            {
                WindowAnimKind skippedKind = windowAnimKind;
                windowAnimating = false;
                windowRect = windowAnimTargetRect;
                CompleteWindowAnimation(skippedKind);
                return;
            }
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
                WindowAnimKind finishedKind = windowAnimKind;
                CompleteWindowAnimation(finishedKind);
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

        internal void EnsureReachableFromEntry()
        {
            if (closing || preClosed)
            {
                return;
            }
            if (!maximized)
            {
                Rect safe = EnsureReachableRect(windowRect);
                if (safe != windowRect)
                {
                    windowAnimating = false;
                    windowAnimKind = WindowAnimKind.None;
                    draggingWindow = false;
                    resizing = false;
                    resizeEdges = ResizeEdges.None;
                    pendingMaximizedDrag = false;
                    keyboardMode = WindowKeyboardMode.None;
                    windowRect = safe;
                    if (minimized)
                    {
                        if (rectBeforeMinimize != Rect.zero)
                        {
                            rectBeforeMinimize.x = safe.x;
                            rectBeforeMinimize.y = safe.y;
                        }
                        if (normalRect != Rect.zero)
                        {
                            normalRect.x = safe.x;
                            normalRect.y = safe.y;
                            lastNormalRect = normalRect;
                        }
                    }
                    else
                    {
                        normalRect = safe;
                        lastNormalRect = safe;
                    }
                }
            }
            Find.WindowStack?.Notify_ManuallySetFocus(this);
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
            float width = Mathf.Min(rect.width, screenW);
            float height = Mathf.Min(rect.height, screenH);
            float minVisibleW = Mathf.Min(180f, Mathf.Min(width, screenW));
            float minVisibleH = Mathf.Min(TitleBarHeightValue + CardInset, Mathf.Min(height, screenH));
            float minX = minVisibleW - width;
            float maxX = screenW - minVisibleW;
            float maxY = Mathf.Max(0f, screenH - minVisibleH);
            float x = Mathf.Clamp(rect.x, Mathf.Min(minX, maxX), Mathf.Max(minX, maxX));
            float y = Mathf.Clamp(rect.y, 0f, maxY);
            return new Rect(x, y, width, height);
        }
    }
}
