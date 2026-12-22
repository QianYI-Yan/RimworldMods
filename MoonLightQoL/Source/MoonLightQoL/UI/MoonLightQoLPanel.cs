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
        private const float CardCornerRadius = 10f;
        private const float TitleBarHeight = 44f;
        private const float CaptionButtonWidth = 46f;
        private const float CaptionButtonHeight = 34f;
        private const float BodyPadding = 14f;

        private const float DefaultContentWidth = 1340f;
        private const float DefaultContentHeight = 840f;
        private const float MinContentWidth = 820f;
        private const float MinContentHeight = 560f;

        private const float ResizeEdgeBand = 7f;
        private const float ResizeCornerBand = 13f;
        private const float WindowAnimDurationMax = 0.18f;
        private const float WindowAnimDurationMin = 0.16f;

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
        private bool windowAnimating;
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
            Rect target = lastNormalRect != Rect.zero ? lastNormalRect : DefaultWindowRect();
            normalRect = target;
            windowRect = target;
            minimized = false;
            maximized = false;
            wasMaximizedBeforeMinimize = false;
            resizing = false;
            resizeEdges = ResizeEdges.None;
            draggingWindow = false;
            windowAnimating = false;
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

            bool inputAllowed = Find.WindowStack == null || Find.WindowStack.GetsInput(this);
            if (!inputAllowed)
            {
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

            if (maximized || minimized)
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
                    Vector2 target = dragStartWindowPos + (mouse - dragStartMouseScreen);
                    windowRect.x = target.x;
                    windowRect.y = target.y;
                    normalRect = windowRect;
                    lastNormalRect = windowRect;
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

            ResizeEdges hoverEdges = HitTestResizeEdges(mouse);
            UpdateResizeCursor(hoverEdges);
            if (hoverEdges != ResizeEdges.None && Input.GetMouseButtonDown(0))
            {
                BeginResize(hoverEdges, mouse);
            }
        }

        private ResizeEdges HitTestResizeEdges(Vector2 mouse)
        {
            Rect card = windowRect.ContractedBy(CardInset);
            if (card.width <= 0f || card.height <= 0f)
            {
                return ResizeEdges.None;
            }
            const float pad = 3f;
            if (mouse.x < card.x - pad || mouse.x > card.xMax + pad || mouse.y < card.y - pad || mouse.y > card.yMax + pad)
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
            resizing = false;
            resizeEdges = ResizeEdges.None;
            draggingWindow = false;
            ResetCursor();
            if (maximized)
            {
                windowRect = MaximizedRect();
            }
            else if (minimized)
            {
                Rect baseRect = NormalOrFallbackRect();
                windowRect = new Rect(baseRect.x, baseRect.y, Mathf.Min(baseRect.width, Verse.UI.screenWidth), MinimizedFullHeight);
            }
            else
            {
                normalRect = NormalOrFallbackRect();
                windowRect = normalRect;
            }
        }

        public override void PostOpen()
        {
            base.PostOpen();
            UiAnim.ResetAll();
            EnsureScanned();
        }

        public override void PreClose()
        {
            SaveNormalRect();
            resizing = false;
            resizeEdges = ResizeEdges.None;
            draggingWindow = false;
            windowAnimating = false;
            ResetCursor();
            base.PreClose();
            if (MoonLightQoLMod.Instance != null)
            {
                MoonLightQoLMod.Instance.SaveSettings();
            }
        }

        public override void DoWindowContents(Rect inRect)
        {
            if (!maximized && !minimized && !windowAnimating && !resizing && !draggingWindow && normalRect != Rect.zero && normalRect != windowRect)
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
            Color borderColor = Color.Lerp(MD3Theme.Surface, MD3Theme.Outline, 0.55f);
            borderColor.a = 1f;
            MD3Widgets.DrawCard(card, borderColor, CardCornerRadius);
            Rect innerCard = card.ContractedBy(border);
            MD3Widgets.DrawRoundedRect(innerCard, MD3Theme.Surface, CardCornerRadius - border);

            Rect titleBar = minimized
                ? innerCard
                : new Rect(innerCard.x, innerCard.y, innerCard.width, TitleBarHeight - border);
            if (DrawTitleBar(titleBar, minimized))
            {
                return;
            }

            if (!maximized && !minimized && !resizing && !windowAnimating)
            {
                Rect dragArea = GetTitleBarDragArea(titleBar);
                if (Event.current.type == EventType.MouseDown
                    && Event.current.button == 0
                    && dragArea.Contains(Event.current.mousePosition))
                {
                    Vector2 mouseScreen = Verse.UI.MousePositionOnUIInverted;
                    if (Find.WindowStack == null || (Find.WindowStack.GetsInput(this) && Find.WindowStack.GetWindowAt(mouseScreen) == this))
                    {
                        draggingWindow = true;
                        dragStartMouseScreen = mouseScreen;
                        dragStartWindowPos = windowRect.position;
                        Event.current.Use();
                    }
                }
            }

            if (!minimized)
            {
                Color divider = MD3Theme.Outline;
                divider.a = 0.35f;
                Widgets.DrawRectFast(new Rect(innerCard.x, titleBar.yMax, innerCard.width, 1f), divider);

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
            float reserved = 8f + CaptionButtonWidth * 3f;
            return new Rect(titleBar.x, titleBar.y, Mathf.Max(0f, titleBar.width - reserved), titleBar.height);
        }

        private bool DrawTitleBar(Rect titleBar, bool titleOnly)
        {
            Color titleBarColor = MD3Theme.SurfaceContainerHigh;
            float titleRadius = CardCornerRadius - 1f;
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

            string minimizeTip = minimized ? "MLQ.WindowUnminimize".Translate() : "MLQ.WindowMinimize".Translate();
            string maximizeTip = maximized ? "MLQ.WindowRestore".Translate() : "MLQ.WindowMaximize".Translate();
            bool minimizeClicked = DrawCaptionButton(
                minimizeRect,
                minimized ? PanelGlyphs.Restore : PanelGlyphs.Minimize,
                minimizeTip,
                false,
                6301);
            bool maximizeClicked = DrawCaptionButton(maximizeRect, PanelGlyphs.Maximize, maximizeTip, false, 6302);
            bool closeClicked = DrawCaptionButton(closeRect, PanelGlyphs.Close, "MLQ.WindowClose".Translate(), true, 6303);

            DrawAppIconAndTitle(titleBar, minimizeRect.x - 10f, titleBarColor);

            if (closeClicked)
            {
                draggingWindow = false;
                resizing = false;
                Close();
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
                    StartWindowAnimation(MaximizedRect(), WindowAnimDurationMax);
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

        private bool DrawCaptionButton(Rect rect, Texture2D glyph, string tooltip, bool isClose, int animationId)
        {
            float hover = UiAnim.State(animationId, Mouse.IsOver(rect), 24f);
            if (hover > 0.005f)
            {
                Color hoverBg = isClose ? MD3Theme.Error : MD3Theme.HoverStateLayer;
                hoverBg.a *= hover;
                MD3Widgets.DrawRoundedRect(rect, hoverBg, 8f);
            }
            Color glyphColor = isClose
                ? Color.Lerp(MD3Theme.OnSurface, MD3Theme.OnError, hover)
                : MD3Theme.OnSurface;
            DrawGlyph(new Rect(rect.center.x - 7f, rect.center.y - 7f, 14f, 14f), glyph, glyphColor);
            TooltipHandler.TipRegion(rect, tooltip);
            return Widgets.ButtonInvisible(rect);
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

        private void Minimize()
        {
            if (minimized)
            {
                return;
            }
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
            StartWindowAnimation(collapsed, WindowAnimDurationMin);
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
                StartWindowAnimation(MaximizedRect(), WindowAnimDurationMax);
            }
            else
            {
                Rect restored = rectBeforeMinimize == Rect.zero ? NormalOrFallbackRect() : rectBeforeMinimize;
                normalRect = restored;
                StartWindowAnimation(restored, WindowAnimDurationMax);
            }
        }

        private void ToggleMaximize()
        {
            if (maximized)
            {
                maximized = false;
                Rect restored = NormalOrFallbackRect();
                normalRect = restored;
                StartWindowAnimation(restored, WindowAnimDurationMax);
            }
            else
            {
                SaveNormalRect();
                maximized = true;
                StartWindowAnimation(MaximizedRect(), WindowAnimDurationMax);
            }
        }

        private void StartWindowAnimation(Rect target, float duration)
        {
            windowAnimStartRect = windowRect;
            windowAnimTargetRect = target;
            windowAnimStartTime = Time.realtimeSinceStartup;
            windowAnimDuration = Mathf.Max(0.01f, duration);
            windowAnimating = true;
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
    }
}
