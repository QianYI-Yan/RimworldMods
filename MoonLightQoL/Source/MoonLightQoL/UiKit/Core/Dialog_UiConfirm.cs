using System;
using UnityEngine;
using Verse;

namespace MoonLightQoL.UiKit.Core
{
    /// <summary>通用主题化二次确认弹窗（基于 UiDialogBase，替代原版 Dialog_MessageBox）。</summary>
    public sealed class Dialog_UiConfirm : UiDialogBase
    {
        private const float DialogWidth = 580f;
        private const float DialogHeight = 280f;
        private const float ButtonHeight = 36f;
        private const float ButtonWidth = 104f;
        private const float ButtonGap = 10f;

        private readonly string title;
        private readonly string text;
        private readonly string confirmLabel;
        private readonly string cancelLabel;
        private readonly Action onConfirm;
        private readonly Action onCancel;
        private readonly bool allowAcceptKey;
        private bool closing;

        public Dialog_UiConfirm(string title, string text, string confirmLabel, string cancelLabel, Action onConfirm)
            : this(title, text, confirmLabel, cancelLabel, onConfirm, null, true)
        {
        }

        public Dialog_UiConfirm(string title, string text, string confirmLabel, string cancelLabel, Action onConfirm, Action onCancel)
            : this(title, text, confirmLabel, cancelLabel, onConfirm, onCancel, true)
        {
        }

        public Dialog_UiConfirm(string title, string text, string confirmLabel, string cancelLabel, Action onConfirm, Action onCancel, bool allowAcceptKey)
        {
            this.title = title ?? string.Empty;
            this.text = text ?? string.Empty;
            this.confirmLabel = confirmLabel ?? string.Empty;
            this.cancelLabel = cancelLabel ?? string.Empty;
            this.onConfirm = onConfirm;
            this.onCancel = onCancel;
            this.allowAcceptKey = allowAcceptKey;
            layer = WindowLayer.Dialog;
            forcePause = true;
            absorbInputAroundWindow = true;
            onlyOneOfTypeAllowed = false;
            forceCatchAcceptAndCancelEventEvenIfUnfocused = true;
        }

        protected override Vector2 DesiredSize => new Vector2(DialogWidth, DialogHeight);

        protected override string DialogTitle => title;

        protected override bool AllowClose => false;

        protected override bool ShowCloseButton => false;

        protected override float DialogTitleHeight => 48f;

        protected override float DialogPaddingX => 24f;

        protected override float DialogPaddingY => 16f;

        protected override float BannerSpacing => 0f;

        protected override float FooterHeight => ButtonHeight;

        protected override float FooterSpacing => 10f;

        protected override float ScrollbarReserve => 10f;

        protected override float MeasureBannerHeight(float width)
        {
            return 0f;
        }

        protected override float MeasureBodyHeight(float width)
        {
            return Mathf.Max(20f, UiText.CalcWrappedHeight(text, width, GameFont.Small));
        }

        protected override void DrawBody(Rect contentRect)
        {
            UiText.DrawLabel(contentRect, text, UiTheme.OnSurfaceVariant, TextAnchor.UpperLeft, GameFont.Small, wrap: true);
        }

        protected override void DrawFooter(Rect footer)
        {
            if (closing)
            {
                return;
            }
            Rect confirmRect = new Rect(footer.xMax - ButtonWidth, footer.y, ButtonWidth, ButtonHeight);
            Rect cancelRect = new Rect(confirmRect.x - ButtonGap - ButtonWidth, footer.y, ButtonWidth, ButtonHeight);
            if (UiWidgets.Button(cancelRect, cancelLabel, false, DialogChildAnimBase))
            {
                BeginClose(onCancel);
                return;
            }
            if (UiWidgets.Button(confirmRect, confirmLabel, true, DialogChildAnimBase + 1))
            {
                BeginClose(onConfirm);
            }
        }

        private void BeginClose(Action action)
        {
            if (closing)
            {
                return;
            }
            closing = true;
            RequestClose(action, force: true);
        }

        public override void OnAcceptKeyPressed()
        {
            if (!allowAcceptKey)
            {
                Event.current?.Use();
                return;
            }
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
    }
}
