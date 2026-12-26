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
        private readonly int animBase;

        public Dialog_UiConfirm(string title, string text, string confirmLabel, string cancelLabel, Action onConfirm)
        {
            this.title = title ?? string.Empty;
            this.text = text ?? string.Empty;
            this.confirmLabel = confirmLabel ?? string.Empty;
            this.cancelLabel = cancelLabel ?? string.Empty;
            this.onConfirm = onConfirm;
            animBase = nextAnimBase;
            nextAnimBase += 4;
            if (nextAnimBase > 999000)
            {
                nextAnimBase = 880000;
            }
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

        public override void DoWindowContents(Rect inRect)
        {
            float cardRadius = UiTheme.DialogCornerRadius;
            Color borderColor = UiTheme.WindowBorder;
            UiWidgets.DrawRoundedRect(inRect, borderColor, cardRadius);
            Rect card = inRect.ContractedBy(1f);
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
            if (UiWidgets.Button(cancelRect, cancelLabel, false, animBase + 1))
            {
                Close();
                return;
            }
            if (UiWidgets.Button(confirmRect, confirmLabel, true, animBase + 2))
            {
                Action action = onConfirm;
                Close();
                action?.Invoke();
            }
        }

        public override void OnAcceptKeyPressed()
        {
            Action action = onConfirm;
            Close();
            action?.Invoke();
            Event.current?.Use();
        }

        public override void OnCancelKeyPressed()
        {
            Close();
            Event.current?.Use();
        }
    }
}
