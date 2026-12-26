using System;
using UnityEngine;
using Verse;

namespace MoonLightQoL.UiKit.Core
{
    /// <summary>通用主题化二次确认弹窗（替代原版 Dialog_MessageBox）。</summary>
    public sealed class Dialog_UiConfirm : Window
    {
        private const float DialogWidth = 580f;
        private const float DialogHeight = 280f;
        private const float PadX = 24f;
        private const float PadY = 20f;
        private const float TitleHeight = 34f;
        private const float ButtonHeight = 36f;
        private const float ButtonWidth = 104f;
        private const float ButtonGap = 10f;

        private static int nextAnimBase = 880000;

        private readonly string title;
        private readonly string text;
        private readonly string confirmLabel;
        private readonly string cancelLabel;
        private readonly Action onConfirm;
        private readonly Action onCancel;
        private readonly int animBase;
        private bool closing;
        private bool closeCompleted;
        private Action pendingCloseAction;

        public Dialog_UiConfirm(string title, string text, string confirmLabel, string cancelLabel, Action onConfirm)
            : this(title, text, confirmLabel, cancelLabel, onConfirm, null)
        {
        }

        public Dialog_UiConfirm(string title, string text, string confirmLabel, string cancelLabel, Action onConfirm, Action onCancel)
        {
            this.title = title ?? string.Empty;
            this.text = text ?? string.Empty;
            this.confirmLabel = confirmLabel ?? string.Empty;
            this.cancelLabel = cancelLabel ?? string.Empty;
            this.onConfirm = onConfirm;
            this.onCancel = onCancel;
            animBase = nextAnimBase;
            nextAnimBase += 4;
            if (nextAnimBase > 999000)
            {
                nextAnimBase = 880000;
            }
            UiAnim.SetFloat(animBase + 3, 0f);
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
            forceCatchAcceptAndCancelEventEvenIfUnfocused = true;
        }

        public override Vector2 InitialSize => new Vector2(DialogWidth, DialogHeight);

        private void BeginClose(Action action)
        {
            if (closing)
            {
                return;
            }
            closing = true;
            pendingCloseAction = action;
        }

        private void CompleteClose()
        {
            if (closeCompleted)
            {
                return;
            }
            closeCompleted = true;
            Action action = pendingCloseAction;
            pendingCloseAction = null;
            Close();
            action?.Invoke();
        }

        public override void DoWindowContents(Rect inRect)
        {
            if (closeCompleted)
            {
                return;
            }
            float openT = UiAnim.Float(animBase + 3, closing ? 0f : 1f, closing ? 24f : 16f);
            if (closing && openT <= 0.02f)
            {
                CompleteClose();
                return;
            }

            float eased = UiAnim.SmoothStep(openT);
            float previousGlobalAlpha = UiTheme.GlobalAlpha;
            UiTheme.GlobalAlpha = previousGlobalAlpha * eased;
            try
            {
                float slideY = (1f - eased) * 8f;
                Rect drawRect = new Rect(inRect.x, inRect.y + slideY, inRect.width, inRect.height);
                float cardRadius = UiTheme.DialogCornerRadius;
                Color borderColor = UiTheme.WindowBorder;
                UiWidgets.DrawRoundedRect(drawRect, borderColor, cardRadius);
                Rect card = drawRect.ContractedBy(1f);
                UiWidgets.DrawRoundedRect(card, UiTheme.SurfaceContainer, Mathf.Max(0f, cardRadius - 1f));

                float x = card.x + PadX;
                float width = Mathf.Max(80f, card.width - PadX * 2f);
                float y = card.y + PadY;

                UiText.DrawLabel(new Rect(x, y, width, TitleHeight), title, UiTheme.OnSurface, TextAnchor.MiddleLeft, GameFont.Medium);
                y += TitleHeight + 8f;

                float buttonY = card.yMax - PadY - ButtonHeight;
                float textHeight = Mathf.Max(20f, buttonY - 16f - y);
                UiText.DrawLabel(new Rect(x, y, width, textHeight), text, UiTheme.OnSurfaceVariant, TextAnchor.UpperLeft, GameFont.Small, wrap: true);

                Rect confirmRect = new Rect(card.xMax - PadX - ButtonWidth, buttonY, ButtonWidth, ButtonHeight);
                Rect cancelRect = new Rect(confirmRect.x - ButtonGap - ButtonWidth, buttonY, ButtonWidth, ButtonHeight);
                if (!closing)
                {
                    if (UiWidgets.Button(cancelRect, cancelLabel, false, animBase + 1))
                    {
                        BeginClose(onCancel);
                        return;
                    }
                    if (UiWidgets.Button(confirmRect, confirmLabel, true, animBase + 2))
                    {
                        BeginClose(onConfirm);
                    }
                }
            }
            finally
            {
                UiTheme.GlobalAlpha = previousGlobalAlpha;
            }
        }

        public override void OnAcceptKeyPressed()
        {
            if (!closing)
            {
                BeginClose(onConfirm);
            }
            Event.current?.Use();
        }

        public override void OnCancelKeyPressed()
        {
            if (!closing)
            {
                BeginClose(onCancel);
            }
            Event.current?.Use();
        }

        public override void PreClose()
        {
            if (!closeCompleted)
            {
                pendingCloseAction = null;
            }
            base.PreClose();
        }
    }
}
