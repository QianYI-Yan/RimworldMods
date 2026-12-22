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

        private static Rect lastNormalRect = Rect.zero;

        private Rect normalRect = Rect.zero;
        private Rect rectBeforeMinimize = Rect.zero;
        private bool minimized;
        private bool maximized;
        private bool wasMaximizedBeforeMinimize;
        private bool resizing;
        private Vector2 resizeStartContentSize;
        private Vector2 resizeStartMouseScreen;
        private bool draggingWindow;
        private Vector2 dragStartMouseScreen;
        private Vector2 dragStartWindowPos;
        private Rect pendingWindowRect;
        private bool hasPendingWindowRect;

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
            normalRect = ClampFullRect(target);
            windowRect = normalRect;
            hasPendingWindowRect = false;
            minimized = false;
            maximized = false;
            wasMaximizedBeforeMinimize = false;
            resizing = false;
            draggingWindow = false;
        }

        public override void WindowUpdate()
        {
            base.WindowUpdate();
            if (maximized || minimized)
            {
                draggingWindow = false;
                resizing = false;
                return;
            }

            Vector2 mouse = Verse.UI.MousePositionOnUIInverted;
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
                    target.x = Mathf.Clamp(target.x, 0f, Mathf.Max(0f, Verse.UI.screenWidth - windowRect.width));
                    target.y = Mathf.Clamp(target.y, 0f, Mathf.Max(0f, Verse.UI.screenHeight - windowRect.height));
                    windowRect.x = target.x;
                    windowRect.y = target.y;
                    normalRect = windowRect;
                    lastNormalRect = windowRect;
                }
            }

            if (resizing)
            {
                if (!Input.GetMouseButton(0))
                {
                    resizing = false;
                    SaveNormalRect();
                }
                else
                {
                    Vector2 delta = mouse - resizeStartMouseScreen;
                    float maxContentW = Mathf.Max(MinContentWidth, Verse.UI.screenWidth - windowRect.x - WindowMargin * 2f);
                    float maxContentH = Mathf.Max(MinContentHeight, Verse.UI.screenHeight - windowRect.y - WindowMargin * 2f);
                    float newContentW = Mathf.Clamp(resizeStartContentSize.x + delta.x, MinContentWidth, maxContentW);
                    float newContentH = Mathf.Clamp(resizeStartContentSize.y + delta.y, MinContentHeight, maxContentH);
                    windowRect.width = newContentW + WindowMargin * 2f;
                    windowRect.height = newContentH + WindowMargin * 2f;
                    normalRect = windowRect;
                    lastNormalRect = windowRect;
                }
            }
        }

        public override void WindowOnGUI()
        {
            if (hasPendingWindowRect)
            {
                hasPendingWindowRect = false;
                windowRect = pendingWindowRect;
            }
            base.WindowOnGUI();
        }

        public override void Notify_ResolutionChanged()
        {
            hasPendingWindowRect = false;
            if (maximized)
            {
                windowRect = new Rect(0f, 0f, Verse.UI.screenWidth, Verse.UI.screenHeight);
            }
            else if (minimized)
            {
                Rect baseRect = NormalOrFallbackRect();
                float width = Mathf.Min(baseRect.width, Verse.UI.screenWidth);
                windowRect = new Rect(
                    Mathf.Clamp(baseRect.x, 0f, Mathf.Max(0f, Verse.UI.screenWidth - width)),
                    Mathf.Clamp(baseRect.y, 0f, Mathf.Max(0f, Verse.UI.screenHeight - MinimizedFullHeight)),
                    width,
                    MinimizedFullHeight);
            }
            else
            {
                normalRect = ClampFullRect(NormalOrFallbackRect());
                windowRect = normalRect;
            }
        }

        private void QueueWindowRect(Rect rect)
        {
            windowRect = rect;
            pendingWindowRect = rect;
            hasPendingWindowRect = true;
        }

        public override void PostOpen()
        {
            base.PostOpen();
            EnsureScanned();
        }

        public override void PreClose()
        {
            SaveNormalRect();
            base.PreClose();
            if (MoonLightQoLMod.Instance != null)
            {
                MoonLightQoLMod.Instance.SaveSettings();
            }
        }

        public override void DoWindowContents(Rect inRect)
        {
            if (!maximized && !minimized && !resizing && !draggingWindow && normalRect != Rect.zero && normalRect != windowRect)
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

            if (!maximized && !minimized)
            {
                Rect dragArea = GetTitleBarDragArea(titleBar);
                if (Event.current.type == EventType.MouseDown
                    && Event.current.button == 0
                    && dragArea.Contains(Event.current.mousePosition))
                {
                    draggingWindow = true;
                    dragStartMouseScreen = Verse.UI.MousePositionOnUIInverted;
                    dragStartWindowPos = windowRect.position;
                    Event.current.Use();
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

            if (!maximized && !minimized)
            {
                DrawResizeGripAndHandle(card);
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
                false);
            bool maximizeClicked = DrawCaptionButton(maximizeRect, PanelGlyphs.Maximize, maximizeTip, false);
            bool closeClicked = DrawCaptionButton(closeRect, PanelGlyphs.Close, "MLQ.WindowClose".Translate(), true);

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
                Event.current.Use();
                return true;
            }
            if (maximizeClicked)
            {
                draggingWindow = false;
                resizing = false;
                if (minimized)
                {
                    RestoreFromMinimize();
                    if (!maximized)
                    {
                        ToggleMaximize();
                    }
                }
                else
                {
                    ToggleMaximize();
                }
                Event.current.Use();
                return true;
            }

            Rect dragArea = GetTitleBarDragArea(titleBar);
            if (Event.current.type == EventType.MouseDown
                && Event.current.button == 0
                && Event.current.clickCount == 2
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

        private bool DrawCaptionButton(Rect rect, Texture2D glyph, string tooltip, bool isClose)
        {
            bool hover = Mouse.IsOver(rect);
            if (hover)
            {
                MD3Widgets.DrawRoundedRect(rect, isClose ? MD3Theme.Error : MD3Theme.HoverStateLayer, 8f);
            }
            Color glyphColor = isClose && hover ? MD3Theme.OnError : MD3Theme.OnSurface;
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

        private void DrawResizeGripAndHandle(Rect card)
        {
            Rect gripRect = new Rect(card.xMax - 28f, card.yMax - 28f, 28f, 28f);
            bool hover = Mouse.IsOver(gripRect);
            if (hover || resizing)
            {
                MD3Widgets.DrawHoverState(gripRect, 6f);
            }
            DrawGlyph(new Rect(gripRect.xMax - 20f, gripRect.yMax - 20f, 18f, 18f), PanelGlyphs.ResizeGrip, MD3Theme.OnSurfaceVariant);

            if (Event.current.type == EventType.MouseDown && Event.current.button == 0 && Mouse.IsOver(gripRect))
            {
                resizing = true;
                resizeStartContentSize = new Vector2(windowRect.width - WindowMargin * 2f, windowRect.height - WindowMargin * 2f);
                resizeStartMouseScreen = Verse.UI.MousePositionOnUIInverted;
                Event.current.Use();
            }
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
            if (wasMaximized)
            {
                maximized = false;
                QueueWindowRect(ClampFullRect(NormalOrFallbackRect()));
            }
            wasMaximizedBeforeMinimize = wasMaximized;
            rectBeforeMinimize = windowRect;
            minimized = true;
            Rect collapsed = windowRect;
            collapsed.height = MinimizedFullHeight;
            QueueWindowRect(collapsed);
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
                ApplyMaximizedRect();
            }
            else
            {
                Rect restored = ClampFullRect(rectBeforeMinimize == Rect.zero ? NormalOrFallbackRect() : rectBeforeMinimize);
                normalRect = restored;
                QueueWindowRect(restored);
            }
        }

        private void ToggleMaximize()
        {
            if (maximized)
            {
                maximized = false;
                Rect restored = ClampFullRect(NormalOrFallbackRect());
                normalRect = restored;
                QueueWindowRect(restored);
            }
            else
            {
                SaveNormalRect();
                maximized = true;
                ApplyMaximizedRect();
            }
        }

        private void ApplyMaximizedRect()
        {
            maximized = true;
            QueueWindowRect(new Rect(0f, 0f, Verse.UI.screenWidth, Verse.UI.screenHeight));
        }

        private void SaveNormalRect()
        {
            if (!maximized && !minimized)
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

        private static Rect ClampFullRect(Rect rect)
        {
            float minFullW = Mathf.Min(MinContentWidth + WindowMargin * 2f, Verse.UI.screenWidth);
            float minFullH = Mathf.Min(MinContentHeight + WindowMargin * 2f, Verse.UI.screenHeight);
            float maxW = Mathf.Max(minFullW, Verse.UI.screenWidth);
            float maxH = Mathf.Max(minFullH, Verse.UI.screenHeight);
            float width = Mathf.Clamp(rect.width, minFullW, maxW);
            float height = Mathf.Clamp(rect.height, minFullH, maxH);
            float x = Mathf.Clamp(rect.x, 0f, Mathf.Max(0f, Verse.UI.screenWidth - width));
            float y = Mathf.Clamp(rect.y, 0f, Mathf.Max(0f, Verse.UI.screenHeight - height));
            return new Rect(x, y, width, height);
        }
    }
}
