using System;
using MoonLightQoL.Theme;
using UnityEngine;
using Verse;

namespace MoonLightQoL.UI
{
    internal sealed class Dialog_MD3Confirm : Window
    {
        private const float DialogWidth = 580f;
        private const float DialogHeight = 280f;
        private const float PadX = 24f;
        private const float PadY = 20f;
        private const float TitleHeight = 34f;
        private const float ButtonHeight = 36f;
        private const float ButtonWidth = 104f;
        private const float ButtonGap = 10f;
        private const float CardRadius = 14f;

        private static int nextAnimBase = 880000;

        private readonly string title;
        private readonly string text;
        private readonly string confirmLabel;
        private readonly string cancelLabel;
        private readonly Action onConfirm;
        private readonly int animBase;

        public Dialog_MD3Confirm(string title, string text, string confirmLabel, string cancelLabel, Action onConfirm)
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
            Color borderColor = Color.Lerp(MD3Theme.SurfaceContainer, MD3Theme.Outline, 0.55f);
            borderColor.a = 1f;
            MD3Widgets.DrawRoundedRect(inRect, borderColor, CardRadius);
            Rect card = inRect.ContractedBy(1f);
            MD3Widgets.DrawRoundedRect(card, MD3Theme.SurfaceContainer, CardRadius - 1f);

            float x = card.x + PadX;
            float width = Mathf.Max(80f, card.width - PadX * 2f);
            float y = card.y + PadY;

            DrawLabel(new Rect(x, y, width, TitleHeight), title, MD3Theme.OnSurface, GameFont.Medium, TextAnchor.MiddleLeft, false);
            y += TitleHeight + 8f;

            float buttonY = card.yMax - PadY - ButtonHeight;
            float textHeight = Mathf.Max(20f, buttonY - 16f - y);
            DrawLabel(new Rect(x, y, width, textHeight), text, MD3Theme.OnSurfaceVariant, GameFont.Small, TextAnchor.UpperLeft, true);

            Rect confirmRect = new Rect(card.xMax - PadX - ButtonWidth, buttonY, ButtonWidth, ButtonHeight);
            Rect cancelRect = new Rect(confirmRect.x - ButtonGap - ButtonWidth, buttonY, ButtonWidth, ButtonHeight);
            if (MD3Widgets.MD3Button(cancelRect, cancelLabel, false, animBase + 1))
            {
                Close();
                return;
            }
            if (MD3Widgets.MD3Button(confirmRect, confirmLabel, true, animBase + 2))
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

        private static void DrawLabel(Rect rect, string value, Color color, GameFont font, TextAnchor anchor, bool wrap)
        {
            Color oldColor = GUI.color;
            GameFont oldFont = Text.Font;
            TextAnchor oldAnchor = Text.Anchor;
            bool oldWrap = Text.WordWrap;
            GUI.color = color;
            Text.Font = font;
            Text.Anchor = anchor;
            Text.WordWrap = wrap;
            Widgets.Label(rect, value);
            GUI.color = oldColor;
            Text.Font = oldFont;
            Text.Anchor = oldAnchor;
            Text.WordWrap = oldWrap;
        }
    }
}
