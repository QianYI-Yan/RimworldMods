using System;
using System.IO;
using MoonLightQoL.Patches;
using MoonLightQoL.UiKit.Core;
using Steamworks;
using UnityEngine;
using Verse;
using Verse.Steam;

namespace MoonLightQoL.UI
{
    /// <summary>统一的创意工坊发布工作台：更新日志 + About 介绍同步 + 法务提示 + 进度 / 完成态（MD3 / Win10 双风格）。</summary>
    internal sealed class Dialog_WorkshopWorkbench : Window
    {
        private enum WorkbenchPhase
        {
            Compose,
            Uploading,
            Completed,
            Failed
        }

        private const float DialogWidth = 760f;
        private const float DialogHeight = 660f;
        private const float PadX = 22f;
        private const float PadY = 18f;
        private const float HeaderHeight = 88f;
        private const float FooterHeight = 104f;
        private const float ButtonHeight = 36f;
        private const float ButtonWidth = 126f;
        private const float ButtonGap = 10f;
        private const float LogAreaHeight = 136f;
        private const float DescriptionAreaHeight = 112f;
        private const float SyncTileHeight = 42f;
        private const float OptionRowHeight = 30f;
        private const float LegalDelaySeconds = 6f;
        private const float ScrollbarReserve = 14f;
        private const int LogFieldId = 79210;
        private const int DescriptionFieldId = 79220;
        private const int ScrollbarId = 79230;

        private static int nextAnimBase = 897000;

        private readonly ModMetaData mod;
        private readonly int animBase;
        private readonly bool skipUploadWait;
        private readonly float openedRealtime;
        private readonly PublishedFileId_t publishedFileId;
        private readonly string publishedFileIdText;
        private string draft;
        private bool syncDescription;
        private string uploadDescription;
        private bool descriptionExpanded;
        private bool advancedExpanded;
        private bool translationMod;
        private bool uploadSkipSourceTextures;
        private bool uploadBuildAssetPack;
        private Texture2D previewTexture;
        private bool previewLoadAttempted;
        private WorkbenchPhase phase = WorkbenchPhase.Compose;
        private float uploadStartedRealtime;
        private bool sawWorkshopActivity;
        private float uploadProgress;
        private EItemUpdateStatus lastUpdateStatus = EItemUpdateStatus.k_EItemUpdateStatusInvalid;
        private WorkshopInteractStage lastStage = WorkshopInteractStage.None;
        private string failureMessage = string.Empty;
        private Vector2 bodyScrollPosition;
        private bool closing;
        private bool closeCompleted;
        private bool initialFocusPending = true;

        public bool IsUploading => phase == WorkbenchPhase.Uploading;

        public Dialog_WorkshopWorkbench(ModMetaData mod, string initialDraft, bool initialSyncDescription, bool skipUploadWait)
        {
            this.mod = mod;
            this.skipUploadWait = skipUploadWait;
            this.draft = initialDraft ?? string.Empty;
            this.syncDescription = initialSyncDescription;
            openedRealtime = Time.realtimeSinceStartup;
            publishedFileId = mod.GetPublishedFileId();
            publishedFileIdText = publishedFileId.ToString();
            try
            {
                uploadDescription = mod.Description ?? string.Empty;
            }
            catch (Exception)
            {
                uploadDescription = string.Empty;
            }
            translationMod = mod.translationMod;
            uploadBuildAssetPack = mod.uploadBuildAssetPack;
            uploadSkipSourceTextures = mod.uploadSkipSourceTextures;

            animBase = nextAnimBase;
            nextAnimBase += 16;
            if (nextAnimBase > 997000)
            {
                nextAnimBase = 897000;
            }
            UiAnim.SetFloat(animBase + 1, 0f);
            UiAnim.SetFloat(animBase + 12, 0f);

            layer = WindowLayer.Dialog;
            forcePause = true;
            absorbInputAroundWindow = true;
            doWindowBackground = false;
            drawShadow = false;
            doCloseX = false;
            closeOnAccept = false;
            closeOnCancel = true;
            closeOnClickedOutside = false;
            onlyOneOfTypeAllowed = true;
            draggable = false;
            resizeable = false;
            forceCatchAcceptAndCancelEventEvenIfUnfocused = false;
        }

        protected override float Margin => 0f;

        public override Vector2 InitialSize => new Vector2(DialogWidth, DialogHeight);

        public void NotifyUploadFailure(string message)
        {
            if (phase == WorkbenchPhase.Completed)
            {
                return;
            }
            failureMessage = string.IsNullOrWhiteSpace(message)
                ? "MLQ.WorkshopWorkbenchFailedUnknown".Translate()
                : message;
            phase = WorkbenchPhase.Failed;
        }

        private void BeginUpload()
        {
            if (phase != WorkbenchPhase.Compose || closing)
            {
                return;
            }
            int descLen = uploadDescription != null ? uploadDescription.Length : 0;
            if (syncDescription && descLen > MoonLightQoLSettings.WorkshopDescriptionHardLimit)
            {
                return;
            }
            initialFocusPending = false;
            GUI.FocusControl(string.Empty);
            phase = WorkbenchPhase.Uploading;
            uploadStartedRealtime = Time.realtimeSinceStartup;
            sawWorkshopActivity = false;
            uploadProgress = 0f;
            lastUpdateStatus = EItemUpdateStatus.k_EItemUpdateStatusInvalid;
            lastStage = WorkshopInteractStage.None;
            failureMessage = string.Empty;
            WorkshopUpdateLogGuard.StartUpload(mod, draft ?? string.Empty, syncDescription, uploadDescription ?? string.Empty);
        }

        private void CloseWorkbench()
        {
            if (closing || phase == WorkbenchPhase.Uploading)
            {
                return;
            }
            PersistDraft();
            closing = true;
        }

        private void PersistDraft()
        {
            WorkshopUpdateLogGuard.PersistDraftAndSync(draft ?? string.Empty, syncDescription);
        }

        private void FinishClose()
        {
            if (closeCompleted)
            {
                return;
            }
            closeCompleted = true;
            WorkshopUpdateLogGuard.OnWorkbenchClosed(this);
            Close();
        }

        private void UpdateUploadState()
        {
            if (phase != WorkbenchPhase.Uploading)
            {
                return;
            }
            if (!string.IsNullOrEmpty(failureMessage))
            {
                phase = WorkbenchPhase.Failed;
                return;
            }
            EItemUpdateStatus status = EItemUpdateStatus.k_EItemUpdateStatusInvalid;
            float progress = 0f;
            WorkshopInteractStage stage = WorkshopInteractStage.None;
            try
            {
                Workshop.GetUpdateStatus(out status, out progress);
                stage = Workshop.CurStage;
            }
            catch (Exception ex)
            {
                NotifyUploadFailure(ex.Message);
                return;
            }
            if (float.IsNaN(progress) || float.IsInfinity(progress))
            {
                progress = 0f;
            }
            if (stage != WorkshopInteractStage.None || status != EItemUpdateStatus.k_EItemUpdateStatusInvalid)
            {
                sawWorkshopActivity = true;
                lastStage = stage;
                lastUpdateStatus = status;
                uploadProgress = Mathf.Max(uploadProgress, Mathf.Clamp01(progress));
            }
            if (sawWorkshopActivity && stage == WorkshopInteractStage.None && status == EItemUpdateStatus.k_EItemUpdateStatusInvalid)
            {
                uploadProgress = 1f;
                phase = WorkbenchPhase.Completed;
                return;
            }
            if (Time.realtimeSinceStartup - uploadStartedRealtime > 300f)
            {
                NotifyUploadFailure("MLQ.WorkshopWorkbenchTimeout".Translate());
            }
        }

        public override void DoWindowContents(Rect inRect)
        {
            if (closeCompleted)
            {
                return;
            }
            float openT = UiAnim.Float(animBase + 1, closing ? 0f : 1f, closing ? 24f : 16f);
            if (closing && openT <= 0.02f)
            {
                FinishClose();
                return;
            }
            if (phase == WorkbenchPhase.Uploading)
            {
                UpdateUploadState();
            }

            float eased = UiAnim.SmoothStep(openT);
            float previousGlobalAlpha = UiTheme.GlobalAlpha;
            UiTheme.GlobalAlpha = previousGlobalAlpha * eased;
            UiTooltip.BeginFrame();
            try
            {
                float slideY = (1f - eased) * 8f;
                Rect drawRect = new Rect(inRect.x, inRect.y + slideY, inRect.width, inRect.height);
                float cardRadius = UiTheme.DialogCornerRadius;
                UiWidgets.DrawRoundedRect(drawRect, UiTheme.WindowBorder, cardRadius);
                Rect card = drawRect.ContractedBy(1f);
                UiWidgets.DrawRoundedRect(card, UiTheme.SurfaceContainer, Mathf.Max(0f, cardRadius - 1f));

                DrawHeader(card);

                float bodyTop = card.y + HeaderHeight;
                float footerTop = card.yMax - PadY - FooterHeight;
                Rect bodyRect = new Rect(card.x + PadX, bodyTop, Mathf.Max(100f, card.width - PadX * 2f), Mathf.Max(60f, footerTop - bodyTop - 6f));
                Rect footerRect = new Rect(card.x + PadX, footerTop, Mathf.Max(100f, card.width - PadX * 2f), FooterHeight);

                float progressT = Mathf.Clamp01(UiAnim.State(animBase + 12, phase != WorkbenchPhase.Compose, 10f));
                if (progressT < 0.995f)
                {
                    float saved = UiTheme.GlobalAlpha;
                    UiTheme.GlobalAlpha = saved * (1f - progressT);
                    if (UiTheme.GlobalAlpha > 0.004f)
                    {
                        DrawComposeBody(bodyRect, phase == WorkbenchPhase.Compose && !closing);
                    }
                    UiTheme.GlobalAlpha = saved;
                }
                if (phase != WorkbenchPhase.Compose || progressT > 0.005f)
                {
                    float saved = UiTheme.GlobalAlpha;
                    UiTheme.GlobalAlpha = saved * progressT;
                    if (UiTheme.GlobalAlpha > 0.004f)
                    {
                        DrawProgressBody(bodyRect);
                    }
                    UiTheme.GlobalAlpha = saved;
                }

                if (progressT < 0.995f)
                {
                    float saved = UiTheme.GlobalAlpha;
                    UiTheme.GlobalAlpha = saved * (1f - progressT);
                    if (UiTheme.GlobalAlpha > 0.004f)
                    {
                        DrawComposeFooter(footerRect, phase == WorkbenchPhase.Compose && !closing);
                    }
                    UiTheme.GlobalAlpha = saved;
                }
                if (phase != WorkbenchPhase.Compose || progressT > 0.005f)
                {
                    float saved = UiTheme.GlobalAlpha;
                    UiTheme.GlobalAlpha = saved * progressT;
                    if (UiTheme.GlobalAlpha > 0.004f)
                    {
                        DrawResultFooter(footerRect);
                    }
                    UiTheme.GlobalAlpha = saved;
                }

                UiTooltip.DrawOverlay(inRect);
            }
            finally
            {
                UiTheme.GlobalAlpha = previousGlobalAlpha;
            }
        }

        private void DrawHeader(Rect card)
        {
            float x = card.x + PadX;
            float y = card.y + 12f;
            float width = Mathf.Max(120f, card.width - PadX * 2f);
            Rect previewRect = new Rect(x, y, 64f, 64f);
            UiWidgets.DrawSurfaceTile(previewRect, UiTheme.SurfaceContainerHigh, 8f);
            EnsurePreviewLoaded();
            if (previewTexture != null)
            {
                Color oldColor = GUI.color;
                GUI.color = UiTheme.ApplyAlpha(Color.white);
                GUI.DrawTexture(previewRect.ContractedBy(3f), previewTexture, ScaleMode.ScaleToFit, true);
                GUI.color = oldColor;
            }
            float textX = previewRect.xMax + 14f;
            float textWidth = Mathf.Max(80f, x + width - textX - 34f);
            UiText.DrawLabel(new Rect(textX, y, textWidth, 18f), "MLQ.WorkshopWorkbenchTitle".Translate(), UiTheme.OnSurfaceVariant, TextAnchor.MiddleLeft, GameFont.Tiny);
            UiText.DrawLabelEllipsized(new Rect(textX, y + 18f, textWidth, 28f), mod != null ? mod.Name : string.Empty, UiTheme.OnSurface, TextAnchor.MiddleLeft, GameFont.Medium);
            string meta = "MLQ.WorkshopWorkbenchMeta".Translate(publishedFileIdText, mod != null ? mod.ModVersion : string.Empty);
            UiText.DrawLabelEllipsized(new Rect(textX, y + 46f, textWidth, 20f), meta, UiTheme.OnSurfaceVariant, TextAnchor.MiddleLeft, GameFont.Tiny);

            bool canClose = phase != WorkbenchPhase.Uploading && !closing;
            if (UiWidgets.MiniButton(new Rect(x + width - 28f, y, 28f, 28f), "×", canClose, animBase + 2))
            {
                CloseWorkbench();
            }
        }

        private void EnsurePreviewLoaded()
        {
            if (previewLoadAttempted)
            {
                return;
            }
            previewLoadAttempted = true;
            try
            {
                string path = mod != null ? mod.PreviewImagePath : null;
                if (string.IsNullOrEmpty(path) || !File.Exists(path))
                {
                    return;
                }
                Texture2D tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                if (tex.LoadImage(File.ReadAllBytes(path)))
                {
                    previewTexture = tex;
                }
                else
                {
                    UnityEngine.Object.Destroy(tex);
                }
            }
            catch (Exception ex)
            {
                Log.Warning("[MoonLightQoL] Failed to load workshop preview image: " + ex.Message);
            }
        }

        private string DescriptionWarningText(int descLen)
        {
            if (descLen >= MoonLightQoLSettings.WorkshopDescriptionHardLimit)
            {
                return "MLQ.WorkshopWorkbenchDescHardWarning".Translate(descLen, MoonLightQoLSettings.WorkshopDescriptionHardLimit);
            }
            return "MLQ.WorkshopWorkbenchDescSoftWarning".Translate(descLen, MoonLightQoLSettings.WorkshopDescriptionHardLimit);
        }

        private float MeasureComposeHeight(float width, int descLen)
        {
            float total = 18f + 6f + LogAreaHeight + 6f;
            total += Mathf.Max(16f, UiText.CalcCaptionHeight("MLQ.WorkshopLogEmptyFallback".Translate(), width)) + 10f;
            total += SyncTileHeight + 8f;
            if (syncDescription && descLen >= MoonLightQoLSettings.WorkshopDescriptionSoftLimit)
            {
                total += Mathf.Max(18f, UiText.CalcCaptionHeight(DescriptionWarningText(descLen), width)) + 8f;
            }
            total += 30f + 8f;
            if (descriptionExpanded)
            {
                total += 18f + 6f + DescriptionAreaHeight + 6f + 20f + 6f;
            }
            total += 30f + 8f;
            if (advancedExpanded)
            {
                total += (OptionRowHeight + 4f) * 3f;
            }
            return total + 8f;
        }

        private void DrawComposeBody(Rect bodyRect, bool interactive)
        {
            float contentWidth = Mathf.Max(160f, bodyRect.width - ScrollbarReserve);
            float innerWidth = Mathf.Max(120f, contentWidth - 2f);
            int descLen = uploadDescription != null ? uploadDescription.Length : 0;
            float totalHeight = MeasureComposeHeight(innerWidth, descLen);
            float maxScroll = Mathf.Max(0f, totalHeight - bodyRect.height);
            bodyScrollPosition.x = 0f;
            bodyScrollPosition.y = Mathf.Clamp(bodyScrollPosition.y, 0f, maxScroll);

            UiWidgets.BeginScrollView(bodyRect, ref bodyScrollPosition, new Rect(0f, 0f, contentWidth, totalHeight), ScrollbarId);
            try
            {
                float y = 0f;
                UiText.DrawLabel(new Rect(0f, y, innerWidth, 18f), "MLQ.WorkshopLogFieldLabel".Translate(), UiTheme.OnSurfaceVariant, TextAnchor.MiddleLeft, GameFont.Tiny);
                y += 18f + 6f;

                Rect logRect = new Rect(0f, y, innerWidth, LogAreaHeight);
                if (interactive)
                {
                    draft = UiWidgets.MultilineTextField(logRect, draft, LogFieldId, true, "MLQ.WorkshopLogFieldHint".Translate()) ?? string.Empty;
                    if (initialFocusPending)
                    {
                        GUI.FocusControl(UiWidgets.TextFieldControlName(LogFieldId));
                        initialFocusPending = false;
                    }
                }
                else
                {
                    UiTheme.Renderer.DrawTextFieldFrame(logRect, false, true, LogFieldId);
                    UiText.DrawLabel(logRect.ContractedBy(9f), draft ?? string.Empty, UiTheme.OnSurface, TextAnchor.UpperLeft, GameFont.Small, wrap: true);
                }
                y += LogAreaHeight + 6f;

                string fallback = "MLQ.WorkshopLogEmptyFallback".Translate();
                float fallbackH = Mathf.Max(16f, UiText.CalcCaptionHeight(fallback, innerWidth));
                UiText.DrawWrappedCaption(new Rect(0f, y, innerWidth, fallbackH), fallback);
                y += fallbackH + 10f;

                Rect syncTile = new Rect(0f, y, innerWidth, SyncTileHeight);
                UiWidgets.DrawSurfaceTile(syncTile, UiTheme.SurfaceContainerHigh, 8f);
                float toggleWidth = Mathf.Min(UiTheme.ToggleReserveWidth, 96f);
                UiText.DrawLabel(
                    new Rect(syncTile.x + 12f, syncTile.y, Mathf.Max(40f, syncTile.width - toggleWidth - 24f), syncTile.height),
                    "MLQ.WorkshopLogSyncDescription".Translate(),
                    UiTheme.OnSurface,
                    TextAnchor.MiddleLeft,
                    GameFont.Small);
                bool newSync = UiWidgets.ToggleSwitch(
                    new Rect(syncTile.xMax - 12f - toggleWidth, syncTile.y + 5f, toggleWidth, 32f),
                    syncDescription,
                    animBase + 4,
                    UiTheme.SurfaceContainerHigh,
                    "MLQ.ToggleOn".Translate(),
                    "MLQ.ToggleOff".Translate());
                if (interactive && newSync != syncDescription)
                {
                    syncDescription = newSync;
                }
                y += SyncTileHeight + 8f;

                if (syncDescription && descLen >= MoonLightQoLSettings.WorkshopDescriptionSoftLimit)
                {
                    string warning = DescriptionWarningText(descLen);
                    bool hard = descLen >= MoonLightQoLSettings.WorkshopDescriptionHardLimit;
                    float warningH = Mathf.Max(18f, UiText.CalcCaptionHeight(warning, innerWidth));
                    Color warningColor = hard ? UiTheme.Error : Color.Lerp(UiTheme.OnSurfaceVariant, UiTheme.Error, 0.9f);
                    UiText.DrawLabel(new Rect(0f, y, innerWidth, warningH), warning, warningColor, TextAnchor.UpperLeft, GameFont.Tiny, wrap: true);
                    y += warningH + 8f;
                }

                string descToggleLabel = descriptionExpanded
                    ? "MLQ.WorkshopWorkbenchDescCollapse".Translate()
                    : "MLQ.WorkshopWorkbenchDescExpand".Translate();
                if (UiWidgets.MiniButton(new Rect(0f, y, Mathf.Min(300f, innerWidth), 28f), descToggleLabel, interactive, animBase + 6) && interactive)
                {
                    descriptionExpanded = !descriptionExpanded;
                }
                y += 30f + 8f;

                if (descriptionExpanded)
                {
                    UiText.DrawLabel(new Rect(0f, y, innerWidth, 18f), "MLQ.WorkshopWorkbenchDescLabel".Translate(), UiTheme.OnSurfaceVariant, TextAnchor.MiddleLeft, GameFont.Tiny);
                    y += 18f + 6f;
                    Rect descRect = new Rect(0f, y, innerWidth, DescriptionAreaHeight);
                    if (interactive)
                    {
                        uploadDescription = UiWidgets.MultilineTextField(descRect, uploadDescription, DescriptionFieldId, true, "MLQ.WorkshopWorkbenchDescHint".Translate()) ?? string.Empty;
                    }
                    else
                    {
                        UiTheme.Renderer.DrawTextFieldFrame(descRect, false, true, DescriptionFieldId);
                        UiText.DrawLabel(descRect.ContractedBy(9f), uploadDescription ?? string.Empty, UiTheme.OnSurface, TextAnchor.UpperLeft, GameFont.Small, wrap: true);
                    }
                    y += DescriptionAreaHeight + 6f;
                    int currentLen = uploadDescription != null ? uploadDescription.Length : 0;
                    bool over = currentLen > MoonLightQoLSettings.WorkshopDescriptionHardLimit;
                    Color countColor = over
                        ? UiTheme.Error
                        : currentLen >= MoonLightQoLSettings.WorkshopDescriptionSoftLimit
                            ? Color.Lerp(UiTheme.OnSurfaceVariant, UiTheme.Error, 0.9f)
                            : UiTheme.OnSurfaceVariant;
                    string countText = "MLQ.WorkshopWorkbenchDescCount".Translate(currentLen, MoonLightQoLSettings.WorkshopDescriptionHardLimit);
                    UiText.DrawLabel(new Rect(0f, y, innerWidth, 20f), countText, countColor, TextAnchor.MiddleLeft, GameFont.Tiny);
                    y += 20f + 6f;
                }

                string advLabel = advancedExpanded
                    ? "MLQ.WorkshopWorkbenchAdvancedHide".Translate()
                    : "MLQ.WorkshopWorkbenchAdvancedShow".Translate();
                if (UiWidgets.MiniButton(new Rect(0f, y, Mathf.Min(260f, innerWidth), 28f), advLabel, interactive, animBase + 7) && interactive)
                {
                    advancedExpanded = !advancedExpanded;
                }
                y += 30f + 8f;

                if (advancedExpanded)
                {
                    DrawOptionRow(0f, y, innerWidth, "MLQ.WorkshopWorkbenchTranslationMod".Translate(), ref translationMod, animBase + 8, interactive);
                    y += OptionRowHeight + 4f;
                    DrawOptionRow(0f, y, innerWidth, "MLQ.WorkshopWorkbenchBuildAssetPack".Translate(), ref uploadBuildAssetPack, animBase + 9, interactive);
                    y += OptionRowHeight + 4f;
                    DrawOptionRow(0f, y, innerWidth, "MLQ.WorkshopWorkbenchSkipSourceTextures".Translate(), ref uploadSkipSourceTextures, animBase + 10, interactive);
                }
            }
            finally
            {
                UiWidgets.EndScrollView(bodyRect, ref bodyScrollPosition, totalHeight, ScrollbarId, 8f);
            }
        }

        private void DrawOptionRow(float x, float y, float width, string label, ref bool value, int animationId, bool interactive)
        {
            Rect row = new Rect(x, y, width, OptionRowHeight);
            UiWidgets.DrawSurfaceTile(row, UiTheme.SurfaceContainerHigh, 6f);
            float toggleWidth = Mathf.Min(UiTheme.ToggleReserveWidth, 92f);
            float labelWidth = Mathf.Max(40f, row.width - toggleWidth - 20f);
            Color labelColor = interactive ? UiTheme.OnSurface : UiTheme.DisabledText;
            UiText.DrawLabelEllipsized(new Rect(row.x + 10f, row.y, labelWidth, row.height), label, labelColor, TextAnchor.MiddleLeft, GameFont.Small);
            bool newValue = UiWidgets.ToggleSwitch(
                new Rect(row.xMax - 10f - toggleWidth, row.y + 1f, toggleWidth, row.height - 2f),
                value,
                animationId,
                UiTheme.SurfaceContainerHigh,
                "MLQ.ToggleOn".Translate(),
                "MLQ.ToggleOff".Translate());
            if (interactive && newValue != value)
            {
                value = newValue;
            }
        }

        private void DrawComposeFooter(Rect footerRect, bool interactive)
        {
            string legal = "ConfirmContentAuthor".Translate() + "\n" + "ConfirmSteamWorkshopUpload".Translate();
            Rect legalRect = new Rect(footerRect.x, footerRect.y, footerRect.width, 54f);
            UiTooltip.Register(legalRect, legal);
            UiText.DrawClampedCaption(legalRect, legal, 3);

            float buttonY = footerRect.yMax - ButtonHeight;
            Rect cancelRect = new Rect(footerRect.x, buttonY, ButtonWidth, ButtonHeight);
            Rect startRect = new Rect(footerRect.xMax - ButtonWidth, buttonY, ButtonWidth, ButtonHeight);
            int descLen = uploadDescription != null ? uploadDescription.Length : 0;
            bool syncOver = syncDescription && descLen > MoonLightQoLSettings.WorkshopDescriptionHardLimit;
            float remaining = skipUploadWait ? 0f : Mathf.Max(0f, LegalDelaySeconds - (Time.realtimeSinceStartup - openedRealtime));
            bool delayReady = remaining <= 0f;
            string startLabel = delayReady
                ? "MLQ.WorkshopWorkbenchStart".Translate()
                : "MLQ.WorkshopWorkbenchStartCountdown".Translate(Mathf.CeilToInt(remaining));
            bool canStart = interactive && delayReady && !syncOver;
            if (UiWidgets.Button(cancelRect, "MLQ.DialogCancel".Translate(), false, animBase + 3, interactive))
            {
                CloseWorkbench();
            }
            if (UiWidgets.Button(startRect, startLabel, true, animBase + 5, canStart))
            {
                BeginUpload();
            }
        }

        private void DrawProgressBody(Rect bodyRect)
        {
            float x = bodyRect.x + 18f;
            float width = Mathf.Max(120f, bodyRect.width - 36f);
            float y = bodyRect.y + 28f;
            if (phase == WorkbenchPhase.Uploading)
            {
                UiText.DrawLabel(new Rect(x, y, width, 30f), "MLQ.WorkshopWorkbenchUploadingTitle".Translate(), UiTheme.OnSurface, TextAnchor.MiddleLeft, GameFont.Medium);
                y += 40f;
                string stageText = BuildStatusLine();
                UiText.DrawLabel(new Rect(x, y, width, 22f), stageText, UiTheme.OnSurfaceVariant, TextAnchor.MiddleLeft, GameFont.Small);
                y += 34f;
                Rect barRect = new Rect(x, y, width, 12f);
                UiWidgets.DrawRoundedRect(barRect, UiTheme.SurfaceContainerHighest, 6f);
                float fillWidth = Mathf.Max(0f, barRect.width * Mathf.Clamp01(uploadProgress));
                if (fillWidth > 0.5f)
                {
                    UiWidgets.DrawRoundedRect(new Rect(barRect.x, barRect.y, fillWidth, barRect.height), UiTheme.Primary, 6f);
                }
                y += 22f;
                string percent = Mathf.RoundToInt(Mathf.Clamp01(uploadProgress) * 100f) + "%";
                UiText.DrawLabel(new Rect(x, y, width, 20f), percent, UiTheme.OnSurfaceVariant, TextAnchor.MiddleLeft, GameFont.Tiny);
                y += 26f;
                UiText.DrawWrappedCaption(new Rect(x, y, width, 40f), "MLQ.WorkshopWorkbenchUploadingHint".Translate());
            }
            else if (phase == WorkbenchPhase.Completed)
            {
                UiText.DrawLabel(new Rect(x, y, width, 30f), "MLQ.WorkshopWorkbenchCompletedTitle".Translate(), UiTheme.Primary, TextAnchor.MiddleLeft, GameFont.Medium);
                y += 42f;
                UiText.DrawWrappedText(new Rect(x, y, width, 44f), "MLQ.WorkshopWorkbenchCompletedDesc".Translate(mod != null ? mod.Name : string.Empty), UiTheme.OnSurface, GameFont.Small);
                y += 52f;
                string meta = "MLQ.WorkshopWorkbenchMeta".Translate(publishedFileIdText, mod != null ? mod.ModVersion : string.Empty);
                UiText.DrawLabelEllipsized(new Rect(x, y, width, 20f), meta, UiTheme.OnSurfaceVariant, TextAnchor.MiddleLeft, GameFont.Tiny);
                y += 28f;
                UiText.DrawWrappedCaption(new Rect(x, y, width, 40f), "MLQ.WorkshopWorkbenchCompletedHint".Translate());
            }
            else
            {
                UiText.DrawLabel(new Rect(x, y, width, 30f), "MLQ.WorkshopWorkbenchFailedTitle".Translate(), UiTheme.Error, TextAnchor.MiddleLeft, GameFont.Medium);
                y += 42f;
                float errorHeight = Mathf.Max(24f, UiText.CalcWrappedHeight(failureMessage, width));
                UiText.DrawWrappedText(new Rect(x, y, width, Mathf.Min(180f, errorHeight)), failureMessage, UiTheme.OnSurface, GameFont.Small);
                y += Mathf.Min(180f, errorHeight) + 14f;
                UiText.DrawWrappedCaption(new Rect(x, y, width, 44f), "MLQ.WorkshopWorkbenchFailedHint".Translate());
            }
        }

        private string BuildStatusLine()
        {
            string stageText = string.Empty;
            if (lastStage != WorkshopInteractStage.None)
            {
                stageText = ("WorkshopInteractStage_" + lastStage).Translate();
            }
            if (lastUpdateStatus != EItemUpdateStatus.k_EItemUpdateStatusInvalid)
            {
                string statusLabel = ("EItemUpdateStatus_" + lastUpdateStatus).Translate();
                if (!string.IsNullOrEmpty(stageText))
                {
                    stageText += " · ";
                }
                stageText += statusLabel;
            }
            if (string.IsNullOrEmpty(stageText))
            {
                stageText = "MLQ.WorkshopWorkbenchPreparing".Translate();
            }
            return stageText;
        }

        private void DrawResultFooter(Rect footerRect)
        {
            if (phase == WorkbenchPhase.Uploading)
            {
                UiText.DrawWrappedCaption(new Rect(footerRect.x, footerRect.y + 8f, footerRect.width, 30f), "MLQ.WorkshopWorkbenchUploadingFooter".Translate());
                return;
            }
            float buttonY = footerRect.yMax - ButtonHeight;
            if (phase == WorkbenchPhase.Completed)
            {
                Rect openRect = new Rect(footerRect.xMax - 176f, buttonY, 176f, ButtonHeight);
                Rect closeRect = new Rect(openRect.x - ButtonGap - ButtonWidth, buttonY, ButtonWidth, ButtonHeight);
                if (UiWidgets.Button(closeRect, "MLQ.WorkshopWorkbenchClose".Translate(), false, animBase + 13))
                {
                    CloseWorkbench();
                }
                if (UiWidgets.Button(openRect, "MLQ.WorkshopWorkbenchOpenSteam".Translate(), true, animBase + 14))
                {
                    OpenWorkshopPage();
                }
                return;
            }
            if (phase == WorkbenchPhase.Failed)
            {
                Rect closeRect = new Rect(footerRect.xMax - ButtonWidth, buttonY, ButtonWidth, ButtonHeight);
                if (UiWidgets.Button(closeRect, "MLQ.WorkshopWorkbenchClose".Translate(), true, animBase + 15))
                {
                    CloseWorkbench();
                }
            }
        }

        private void OpenWorkshopPage()
        {
            try
            {
                SteamUtility.OpenWorkshopPage(publishedFileId);
            }
            catch (Exception ex)
            {
                Log.Warning("[MoonLightQoL] Failed to open workshop page: " + ex.Message);
            }
        }

        public override void OnCancelKeyPressed()
        {
            if (!closing && phase != WorkbenchPhase.Uploading)
            {
                CloseWorkbench();
            }
            Event.current?.Use();
        }

        public override void PreClose()
        {
            if (!closeCompleted)
            {
                closeCompleted = true;
                PersistDraft();
                WorkshopUpdateLogGuard.OnWorkbenchClosed(this);
            }
            if (previewTexture != null)
            {
                UnityEngine.Object.Destroy(previewTexture);
                previewTexture = null;
            }
            base.PreClose();
        }
    }
}
