using System;
using UnityEngine;
using Verse;

namespace MoonLightQoL.UiKit.Core
{
    /// <summary>
    /// 通用模态弹窗底盘（零业务依赖）：统一打开 / 关闭缓动动画、GlobalAlpha 传递、Margin = 0、
    /// MD3 / Win10 双风格外壳、标准标题栏与关闭键、Header / Scrollable Body / Footer 三段槽位与 Tooltip 生命周期。
    /// </summary>
    public abstract class UiDialogBase : Window
    {
        private static int nextAnimBase = 4400000;

        private readonly int animBase;
        private readonly int scrollbarId;
        private readonly int tooltipOwnerId;
        private Vector2 bodyScrollPosition;
        private bool dialogClosing;
        private bool dialogClosed;
        private Action pendingCloseAction;

        protected override float Margin => 0f;

        protected int DialogAnimBase => animBase;
        protected int DialogChildAnimBase => animBase + 8;
        public bool IsDialogClosing => dialogClosing || dialogClosed;
        public bool IsDialogClosed => dialogClosed;

        protected virtual Vector2 DesiredSize => new Vector2(640f, 480f);
        public override Vector2 InitialSize => DesiredSize;

        protected virtual bool AllowClose => true;
        protected virtual bool ShowCloseButton => true;
        protected virtual string DialogTitle => string.Empty;
        protected virtual float DialogTitleHeight => UiTheme.TitleBarHeight;
        protected virtual float DialogPaddingX => 22f;
        protected virtual float DialogPaddingY => 16f;
        protected virtual float BannerSpacing => 12f;
        protected virtual float FooterSpacing => 10f;
        protected virtual float ScrollbarReserve => 14f;
        protected virtual float FooterHeight => 0f;

        protected UiDialogBase()
        {
            animBase = nextAnimBase;
            nextAnimBase += 128;
            if (nextAnimBase > 4499000)
            {
                nextAnimBase = 4400000;
            }
            scrollbarId = 4600000 + (animBase - 4400000);
            tooltipOwnerId = UiTooltip.AllocateOwnerId();
            UiAnim.SetFloat(animBase + 1, 0f);
            layer = WindowLayer.Dialog;
            forcePause = true;
            absorbInputAroundWindow = true;
            doWindowBackground = false;
            drawShadow = false;
            doCloseX = false;
            closeOnAccept = false;
            closeOnCancel = false;
            closeOnClickedOutside = false;
            onlyOneOfTypeAllowed = false;
            draggable = false;
            resizeable = false;
            forceCatchAcceptAndCancelEventEvenIfUnfocused = false;
        }

        protected abstract float MeasureBannerHeight(float width);

        protected virtual void DrawBanner(Rect rect)
        {
        }

        protected abstract float MeasureBodyHeight(float width);

        protected abstract void DrawBody(Rect contentRect);

        protected virtual void DrawFooter(Rect rect)
        {
        }

        protected virtual void OnCloseRequested()
        {
        }

        protected virtual void OnDialogClosed()
        {
        }

        protected void RequestClose(Action afterClosed = null, bool force = false)
        {
            if (dialogClosing || dialogClosed || (!force && !AllowClose))
            {
                return;
            }
            dialogClosing = true;
            pendingCloseAction = afterClosed;
            OnCloseRequested();
        }

        private void CompleteClose()
        {
            if (dialogClosed)
            {
                return;
            }
            dialogClosed = true;
            Action after = pendingCloseAction;
            pendingCloseAction = null;
            OnDialogClosed();
            Close();
            after?.Invoke();
        }

        public override void DoWindowContents(Rect inRect)
        {
            if (dialogClosed)
            {
                return;
            }
            float openT = UiAnim.Float(animBase + 1, dialogClosing ? 0f : 1f, dialogClosing ? 24f : 16f);
            if (dialogClosing && openT <= 0.02f)
            {
                CompleteClose();
                return;
            }

            float eased = UiAnim.SmoothStep(openT);
            float previousGlobalAlpha = UiTheme.GlobalAlpha;
            int ownerId = tooltipOwnerId;
            UiTheme.GlobalAlpha = previousGlobalAlpha * eased;
            UiTooltip.BeginFrame(ownerId);
            try
            {
                float slideY = (1f - eased) * 8f;
                Rect drawRect = new Rect(inRect.x, inRect.y + slideY, inRect.width, inRect.height);
                DrawShell(drawRect);
                Rect card = drawRect.ContractedBy(1f);
                DrawTitleBar(card);

                float x = card.x + DialogPaddingX;
                float width = Mathf.Max(80f, card.width - DialogPaddingX * 2f);
                float y = card.y + DialogTitleHeight;
                float bannerHeight = MeasureBannerHeight(width);
                if (bannerHeight > 1f)
                {
                    DrawBanner(new Rect(x, y, width, bannerHeight));
                    y += bannerHeight + BannerSpacing;
                }
                float footerHeight = FooterHeight;
                Rect footerRect = new Rect(x, card.yMax - DialogPaddingY - footerHeight, width, footerHeight);
                float bodyBottom = footerHeight > 1f ? footerRect.y - FooterSpacing : card.yMax - DialogPaddingY;
                Rect bodyRect = new Rect(x, y, width, Mathf.Max(0f, bodyBottom - y));
                if (bodyRect.height > 4f && bodyRect.width > 40f)
                {
                    DrawScrollableBody(bodyRect);
                }
                if (footerHeight > 1f)
                {
                    DrawFooter(footerRect);
                }
                HandleEscapeKey();
                UiWidgets.FlushPendingFocusBlur();
            }
            finally
            {
                UiTooltip.EndFrame(inRect, ownerId);
                UiTheme.GlobalAlpha = previousGlobalAlpha;
            }
        }

        private void DrawShell(Rect drawRect)
        {
            float radius = UiTheme.DialogCornerRadius;
            UiWidgets.DrawRoundedRect(drawRect, UiTheme.WindowBorder, radius);
            Rect card = drawRect.ContractedBy(1f);
            UiWidgets.DrawRoundedRect(card, UiTheme.SurfaceContainer, Mathf.Max(0f, radius - 1f));
        }

        private void DrawTitleBar(Rect card)
        {
            float titleHeight = DialogTitleHeight;
            Rect titleBar = new Rect(card.x, card.y, card.width, titleHeight);
            UiWidgets.DrawTitleBarBackground(titleBar, Mathf.Max(0f, UiTheme.DialogCornerRadius - 1f), false);
            UiWidgets.DrawTitleBarDivider(card, titleBar.yMax);

            bool flushTop = UiTheme.Tokens.CaptionButtonsFlushTop;
            Rect closeRect;
            if (flushTop)
            {
                float w = Mathf.Max(40f, UiTheme.Tokens.CaptionButtonWidth);
                float h = Mathf.Max(30f, Mathf.Min(titleHeight, UiTheme.Tokens.CaptionButtonHeight));
                closeRect = new Rect(card.xMax - w, card.y, w, h);
            }
            else
            {
                const float size = 32f;
                closeRect = new Rect(card.xMax - DialogPaddingX - size, card.y + Mathf.Max(4f, (titleHeight - size) * 0.5f), size, size);
            }

            float titleX = card.x + DialogPaddingX;
            float titleWidth = Mathf.Max(20f, closeRect.x - titleX - 12f);
            if (!string.IsNullOrEmpty(DialogTitle))
            {
                UiText.DrawLabelEllipsized(
                    new Rect(titleX, card.y + 1f, titleWidth, Mathf.Max(20f, titleHeight - 2f)),
                    DialogTitle,
                    UiTheme.OnSurface,
                    TextAnchor.MiddleLeft,
                    GameFont.Medium);
            }

            if (ShowCloseButton)
            {
                bool hovered = AllowClose && Mouse.IsOver(closeRect);
                float hover = UiAnim.State(animBase + 2, hovered, 22f);
                Color iconColor;
                if (flushTop)
                {
                    if (hover > 0.005f)
                    {
                        Color closeBg = UiTheme.Error;
                        closeBg.a *= hover;
                        UiWidgets.DrawRoundedRect(closeRect, closeBg, 0f);
                    }
                    iconColor = Color.Lerp(UiTheme.OnSurface, UiTheme.OnPrimary, hover);
                }
                else
                {
                    if (hover > 0.005f)
                    {
                        Color hoverBg = UiTheme.HoverStateLayer;
                        hoverBg.a *= hover;
                        UiWidgets.DrawRoundedRect(closeRect, hoverBg, closeRect.height * 0.5f);
                    }
                    iconColor = Color.Lerp(UiTheme.OnSurfaceVariant, UiTheme.OnSurface, hover);
                }
                if (!AllowClose)
                {
                    iconColor = UiTheme.DisabledText;
                }
                float glyphSize = 12f;
                Rect glyphRect = new Rect(
                    Mathf.Round(closeRect.center.x - glyphSize * 0.5f),
                    Mathf.Round(closeRect.center.y - glyphSize * 0.5f),
                    glyphSize,
                    glyphSize);
                UiWidgets.DrawCloseGlyph(glyphRect, iconColor);
                if (AllowClose && Widgets.ButtonInvisible(closeRect))
                {
                    RequestClose();
                    Event.current?.Use();
                }
            }
        }

        private void DrawScrollableBody(Rect bodyRect)
        {
            float contentWidth = Mathf.Max(80f, bodyRect.width - ScrollbarReserve);
            float contentHeight = Mathf.Max(bodyRect.height - 1f, MeasureBodyHeight(contentWidth));
            float maxScroll = Mathf.Max(0f, contentHeight - bodyRect.height);
            bodyScrollPosition.x = 0f;
            bodyScrollPosition.y = Mathf.Clamp(bodyScrollPosition.y, 0f, maxScroll);
            UiWidgets.BeginScrollView(bodyRect, ref bodyScrollPosition, new Rect(0f, 0f, contentWidth, contentHeight), scrollbarId);
            try
            {
                DrawBody(new Rect(0f, 0f, contentWidth, contentHeight));
            }
            finally
            {
                UiWidgets.EndScrollView(bodyRect, ref bodyScrollPosition, contentHeight, scrollbarId, 8f);
            }
        }

        private void HandleEscapeKey()
        {
            if (dialogClosing || !AllowClose || Event.current == null)
            {
                return;
            }
            if (Event.current.type == EventType.KeyDown
                && Event.current.keyCode == KeyCode.Escape
                && string.IsNullOrEmpty(GUI.GetNameOfFocusedControl()))
            {
                RequestClose();
                Event.current.Use();
            }
        }

        public override void PreClose()
        {
            if (!dialogClosed)
            {
                dialogClosed = true;
                pendingCloseAction = null;
                OnDialogClosed();
            }
            base.PreClose();
        }
    }
}
