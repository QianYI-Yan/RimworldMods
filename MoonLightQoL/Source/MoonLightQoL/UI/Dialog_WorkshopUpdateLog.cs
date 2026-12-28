using System;
using MoonLightQoL.UiKit.Core;
using UnityEngine;
using Verse;

namespace MoonLightQoL.UI
{
    /// <summary>创意工坊更新日志与 About 描述同步确认弹窗（随当前 MD3 / Win10 风格绘制）。</summary>
    internal sealed class Dialog_WorkshopUpdateLog : Window
    {
        private const float DialogWidth = 660f;
        private const float DialogHeight = 474f;
        private const float PadX = 24f;
        private const float PadY = 20f;
        private const float TitleHeight = 32f;
        private const float ButtonHeight = 36f;
        private const float ButtonWidth = 112f;
        private const float ButtonGap = 10f;
        private const float TextAreaHeight = 158f;

        private static int nextAnimBase = 895000;

        private readonly ModMetaData mod;
        private readonly int animBase;
        private readonly Action<string, bool> onConfirm;
        private readonly Action<string, bool> onCancel;
        private string draft;
        private bool syncDescription;
        private bool closing;
        private bool closeCompleted;
        private bool pendingConfirm;
        private bool pendingCancel;
        private string descriptionText = string.Empty;

        public Dialog_WorkshopUpdateLog(ModMetaData mod, string initialDraft, bool initialSyncDescription, Action<string, bool> onConfirm, Action<string, bool> onCancel)
        {
            this.mod = mod;
            this.draft = initialDraft ?? string.Empty;
            this.syncDescription = initialSyncDescription;
            this.onConfirm = onConfirm;
            this.onCancel = onCancel;
            animBase = nextAnimBase;
            nextAnimBase += 6;
            if (nextAnimBase > 997000)
            {
                nextAnimBase = 895000;
            }
            UiAnim.SetFloat(animBase + 3, 0f);
            try
            {
                descriptionText = mod != null ? (mod.Description ?? string.Empty) : string.Empty;
            }
            catch (Exception)
            {
                descriptionText = string.Empty;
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
            onlyOneOfTypeAllowed = true;
            draggable = false;
            resizeable = false;
            forceCatchAcceptAndCancelEventEvenIfUnfocused = true;
        }

        public override Vector2 InitialSize => new Vector2(DialogWidth, DialogHeight);

        private void BeginClose(bool confirm)
        {
            if (closing)
            {
                return;
            }
            closing = true;
            pendingConfirm = confirm;
            pendingCancel = !confirm;
        }

        private void CompleteClose()
        {
            if (closeCompleted)
            {
                return;
            }
            closeCompleted = true;
            bool confirm = pendingConfirm;
            bool cancel = pendingCancel;
            pendingConfirm = false;
            pendingCancel = false;
            string finalDraft = draft ?? string.Empty;
            bool finalSync = syncDescription;
            Close();
            if (confirm)
            {
                onConfirm?.Invoke(finalDraft, finalSync);
            }
            else if (cancel)
            {
                onCancel?.Invoke(finalDraft, finalSync);
            }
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
                UiWidgets.DrawRoundedRect(drawRect, UiTheme.WindowBorder, cardRadius);
                Rect card = drawRect.ContractedBy(1f);
                UiWidgets.DrawRoundedRect(card, UiTheme.SurfaceContainer, Mathf.Max(0f, cardRadius - 1f));

                float x = card.x + PadX;
                float width = Mathf.Max(100f, card.width - PadX * 2f);
                float y = card.y + PadY;

                UiText.DrawLabel(new Rect(x, y, width, TitleHeight), "MLQ.WorkshopLogDialogTitle".Translate(), UiTheme.OnSurface, TextAnchor.MiddleLeft, GameFont.Medium);
                y += TitleHeight + 2f;
                string modLine = "MLQ.WorkshopLogModLine".Translate(mod != null ? mod.Name : string.Empty);
                UiText.DrawWrappedCaption(new Rect(x, y, width, 18f), modLine);
                y += 22f;

                UiText.DrawLabel(
                    new Rect(x, y, width, 18f),
                    "MLQ.WorkshopLogFieldLabel".Translate(),
                    UiTheme.OnSurfaceVariant,
                    TextAnchor.MiddleLeft,
                    GameFont.Tiny);
                y += 20f;
                Rect textAreaRect = new Rect(x, y, width, TextAreaHeight);
                draft = UiWidgets.MultilineTextField(textAreaRect, draft, 78400, true, "MLQ.WorkshopLogFieldHint".Translate()) ?? string.Empty;
                y += TextAreaHeight + 4f;

                string fallbackLine = "MLQ.WorkshopLogEmptyFallback".Translate();
                UiText.DrawWrappedCaption(new Rect(x, y, width, 18f), fallbackLine);
                y += 22f;

                Rect checkTile = new Rect(x, y, width, 40f);
                UiWidgets.DrawSurfaceTile(checkTile, UiTheme.SurfaceContainerHigh, 8f);
                string checkLabel = "MLQ.WorkshopLogSyncDescription".Translate();
                float checkToggleWidth = Mathf.Min(UiTheme.ToggleReserveWidth, 100f);
                UiText.DrawLabel(
                    new Rect(checkTile.x + 12f, checkTile.y, Mathf.Max(40f, checkTile.width - checkToggleWidth - 24f), checkTile.height),
                    checkLabel,
                    UiTheme.OnSurface,
                    TextAnchor.MiddleLeft,
                    GameFont.Small);
                bool newSync = UiWidgets.ToggleSwitch(
                    new Rect(checkTile.xMax - 12f - checkToggleWidth, checkTile.y + 5f, checkToggleWidth, 30f),
                    syncDescription,
                    animBase + 4,
                    UiTheme.SurfaceContainerHigh,
                    "MLQ.ToggleOn".Translate(),
                    "MLQ.ToggleOff".Translate());
                if (newSync != syncDescription)
                {
                    syncDescription = newSync;
                }
                y += 46f;

                int descLen = descriptionText != null ? descriptionText.Length : 0;
                if (descLen >= MoonLightQoLSettings.WorkshopDescriptionSoftLimit)
                {
                    bool hard = descLen >= MoonLightQoLSettings.WorkshopDescriptionHardLimit;
                    string warning = (hard
                        ? "MLQ.WorkshopLogDescHardWarning"
                        : "MLQ.WorkshopLogDescSoftWarning").Translate(descLen, MoonLightQoLSettings.WorkshopDescriptionHardLimit);
                    float warningHeight = Mathf.Min(48f, UiText.CalcCaptionHeight(warning, width - 12f));
                    Rect warningRect = new Rect(x, y, width, Mathf.Max(18f, warningHeight));
                    Color warningColor = hard ? UiTheme.Error : Color.Lerp(UiTheme.OnSurfaceVariant, UiTheme.Error, 0.9f);
                    UiText.DrawLabel(warningRect, warning, warningColor, TextAnchor.UpperLeft, GameFont.Tiny, wrap: true);
                }

                float buttonY = card.yMax - PadY - ButtonHeight;
                Rect confirmRect = new Rect(card.xMax - PadX - ButtonWidth, buttonY, ButtonWidth, ButtonHeight);
                Rect cancelRect = new Rect(confirmRect.x - ButtonGap - ButtonWidth, buttonY, ButtonWidth, ButtonHeight);
                if (!closing)
                {
                    if (UiWidgets.Button(cancelRect, "MLQ.DialogCancel".Translate(), false, animBase + 1))
                    {
                        BeginClose(false);
                        return;
                    }
                    if (UiWidgets.Button(confirmRect, "MLQ.WorkshopLogContinue".Translate(), true, animBase + 2))
                    {
                        BeginClose(true);
                    }
                }
            }
            finally
            {
                UiTheme.GlobalAlpha = previousGlobalAlpha;
            }
        }

        public override void OnCancelKeyPressed()
        {
            if (!closing)
            {
                BeginClose(false);
            }
            Event.current?.Use();
        }

        public override void OnAcceptKeyPressed()
        {
            Event.current?.Use();
        }

        public override void PreClose()
        {
            if (!closeCompleted)
            {
                pendingConfirm = false;
                pendingCancel = false;
            }
            base.PreClose();
        }
    }
}
