using System;
using System.Globalization;
using System.IO;
using System.Text;
using System.Xml.Linq;
using MoonLightQoL.Patches;
using MoonLightQoL.UiKit.Core;
using Steamworks;
using UnityEngine;
using Verse;
using Verse.Steam;

namespace MoonLightQoL.UI
{
    /// <summary>统一创意工坊发布工作台：基于 UiDialogBase / UiAccordionCard / UiWidgets.ProgressBar 重写。</summary>
    internal sealed class Dialog_WorkshopWorkbench : UiDialogBase
    {
        private enum WorkbenchPhase
        {
            Compose,
            Uploading,
            Completed,
            Failed
        }

        private const float DialogWidth = 720f;
        private const float DialogHeight = 600f;
        private const float CardPad = 14f;
        private const float CardGap = 12f;
        private const float CardHeaderHeight = 48f;
        private const float LogAreaHeight = 112f;
        private const float DescAreaHeight = 96f;
        private const float ButtonHeight = 36f;
        private const float ButtonWidth = 126f;
        private const float ButtonGap = 10f;
        private const float FooterComposeHeight = 108f;
        private const float FooterResultHeight = 68f;
        private const float LegalDelaySeconds = 6f;
        private const float BakeStallTimeoutSeconds = 60f;
        private const float UploadCompleteGraceSeconds = 2f;
        private const float UploadTimeoutSeconds = 300f;
        private const int LogFieldId = 79210;
        private const int DescriptionFieldId = 79220;

        private readonly ModMetaData mod;
        private readonly bool skipUploadWait;
        private readonly float openedRealtime;
        private readonly PublishedFileId_t publishedFileId;
        private readonly string publishedFileIdText;
        private readonly UiAccordionCard syncAccordion;
        private readonly UiAccordionCard advancedAccordion;
        private readonly bool originalTranslationMod;
        private readonly bool originalUploadBuildAssetPack;
        private readonly bool originalUploadSkipSourceTextures;
        private string draft;
        private bool syncDescription;
        private string uploadDescription;
        private bool advancedExpanded;
        private bool translationMod;
        private bool uploadBuildAssetPack;
        private bool uploadSkipSourceTextures;
        private bool advancedApplied;
        private bool uploadSucceeded;
        private WorkbenchPhase phase = WorkbenchPhase.Compose;
        private float uploadStartedRealtime;
        private float bakeActiveLastRealtime;
        private float lastProgressRealtime;
        private float uploadNoneObservedRealtime = -1f;
        private bool sawWorkshopActivity;
        private float uploadProgress;
        private EItemUpdateStatus lastUpdateStatus = EItemUpdateStatus.k_EItemUpdateStatusInvalid;
        private WorkshopInteractStage lastStage = WorkshopInteractStage.None;
        private string failureMessage = string.Empty;
        private bool initialFocusPending = true;
        private float copiedIdUntilRealtime = -1f;

        public bool IsUploading => phase == WorkbenchPhase.Uploading;

        protected override Vector2 DesiredSize => new Vector2(DialogWidth, DialogHeight);

        protected override string DialogTitle => "MLQ.WorkshopWorkbenchTitle".Translate();

        protected override bool AllowClose => phase != WorkbenchPhase.Uploading;

        protected override float FooterHeight => phase == WorkbenchPhase.Compose ? FooterComposeHeight : FooterResultHeight;

        public Dialog_WorkshopWorkbench(ModMetaData mod, string initialDraft, bool initialSyncDescription, bool skipUploadWait)
        {
            this.mod = mod;
            this.skipUploadWait = skipUploadWait;
            this.draft = initialDraft ?? string.Empty;
            this.syncDescription = initialSyncDescription;
            openedRealtime = Time.realtimeSinceStartup;
            publishedFileId = mod.GetPublishedFileId();
            publishedFileIdText = publishedFileId.m_PublishedFileId.ToString(CultureInfo.InvariantCulture);
            uploadDescription = ReadFreshDescriptionFromAboutXml(mod);
            translationMod = mod.translationMod;
            uploadBuildAssetPack = mod.uploadBuildAssetPack;
            uploadSkipSourceTextures = mod.uploadSkipSourceTextures;
            originalTranslationMod = translationMod;
            originalUploadBuildAssetPack = uploadBuildAssetPack;
            originalUploadSkipSourceTextures = uploadSkipSourceTextures;
            if (!uploadBuildAssetPack)
            {
                uploadSkipSourceTextures = false;
            }
            syncAccordion = new UiAccordionCard(DialogAnimBase + 4);
            advancedAccordion = new UiAccordionCard(DialogAnimBase + 6);
        }

        public override void DoWindowContents(Rect inRect)
        {
            if (phase == WorkbenchPhase.Uploading)
            {
                UpdateUploadState();
            }
            base.DoWindowContents(inRect);
        }

        protected override void OnCloseRequested()
        {
            PersistDraft();
            if (phase != WorkbenchPhase.Completed)
            {
                RollbackAdvancedOptions();
            }
        }

        private static int MeasureSteamUtf8Bytes(string text)
        {
            if (string.IsNullOrEmpty(text))
            {
                return 0;
            }
            return Encoding.UTF8.GetByteCount(text.Replace("\r\n", "\n")) + 1;
        }

        private static string ReadFreshDescriptionFromAboutXml(ModMetaData mod)
        {
            if (mod != null && mod.RootDir != null)
            {
                try
                {
                    string aboutPath = Path.Combine(mod.RootDir.FullName, "About", "About.xml");
                    if (File.Exists(aboutPath))
                    {
                        XDocument doc = XDocument.Load(aboutPath);
                        XElement root = doc.Root;
                        if (root != null)
                        {
                            XElement byVersion = root.Element("descriptionsByVersion");
                            string currentVer = RimWorld.VersionControl.CurrentVersionStringWithoutBuild;
                            if (byVersion != null && !string.IsNullOrEmpty(currentVer))
                            {
                                foreach (XElement el in byVersion.Elements())
                                {
                                    if (string.Equals(el.Name.LocalName, "v" + currentVer, StringComparison.OrdinalIgnoreCase)
                                        || string.Equals(el.Name.LocalName, currentVer, StringComparison.OrdinalIgnoreCase))
                                    {
                                        return el.Value ?? string.Empty;
                                    }
                                }
                            }
                            XElement desc = root.Element("description");
                            if (desc != null)
                            {
                                return desc.Value ?? string.Empty;
                            }
                        }
                    }
                }
                catch
                {
                    // fall back to cached mod.Description
                }
            }
            try
            {
                return mod?.Description ?? string.Empty;
            }
            catch
            {
                return string.Empty;
            }
        }

        protected override void OnDialogClosed()
        {
            PersistDraft();
            if (phase != WorkbenchPhase.Completed)
            {
                RollbackAdvancedOptions();
            }
            WorkshopUpdateLogGuard.OnWorkbenchClosed(this);
        }

        public void NotifyUploadFailure(string message)
        {
            if (phase == WorkbenchPhase.Completed || phase == WorkbenchPhase.Failed)
            {
                return;
            }
            WorkshopUpdateLogGuard.ResetPending();
            RollbackAdvancedOptions();
            uploadSucceeded = false;
            failureMessage = string.IsNullOrWhiteSpace(message)
                ? "MLQ.WorkshopWorkbenchFailedUnknown".Translate()
                : message;
            phase = WorkbenchPhase.Failed;
        }

        private bool descriptionSyncFailed;

        public void NotifyUploadSuccess(bool descSyncFailed = false)
        {
            if (phase != WorkbenchPhase.Uploading)
            {
                return;
            }
            WorkshopUpdateLogGuard.ResetPending();
            uploadSucceeded = true;
            descriptionSyncFailed = descSyncFailed;
            advancedApplied = false;
            uploadProgress = 1f;
            sawWorkshopActivity = true;
            failureMessage = descSyncFailed
                ? "SteamUGC.SetItemDescription returned false; description may not have updated."
                : string.Empty;
            phase = WorkbenchPhase.Completed;
        }

        private void RollbackAdvancedOptions()
        {
            if (!advancedApplied || mod == null)
            {
                return;
            }
            advancedApplied = false;
            mod.translationMod = originalTranslationMod;
            mod.uploadBuildAssetPack = originalUploadBuildAssetPack;
            mod.uploadSkipSourceTextures = originalUploadSkipSourceTextures;
        }

        private void ReturnToEdit()
        {
            if (phase != WorkbenchPhase.Failed)
            {
                return;
            }
            WorkshopUpdateLogGuard.ResetPending();
            RollbackAdvancedOptions();
            uploadSucceeded = false;
            descriptionSyncFailed = false;
            failureMessage = string.Empty;
            sawWorkshopActivity = false;
            uploadProgress = 0f;
            lastStage = WorkshopInteractStage.None;
            lastUpdateStatus = EItemUpdateStatus.k_EItemUpdateStatusInvalid;
            phase = WorkbenchPhase.Compose;
        }

        public ModMetaData TargetMod => mod;

        private void PersistDraft()
        {
            WorkshopUpdateLogGuard.PersistDraftAndSync(draft ?? string.Empty, syncDescription, mod);
        }

        private void BeginUpload()
        {
            if (phase != WorkbenchPhase.Compose || IsDialogClosing)
            {
                return;
            }
            int descBytes = MeasureSteamUtf8Bytes(uploadDescription);
            int logBytes = MeasureSteamUtf8Bytes(draft);
            if ((syncDescription && descBytes > MoonLightQoLSettings.WorkshopDescriptionHardLimit)
                || logBytes > MoonLightQoLSettings.WorkshopDescriptionHardLimit)
            {
                return;
            }
            if (!uploadBuildAssetPack)
            {
                uploadSkipSourceTextures = false;
            }
            mod.translationMod = translationMod;
            mod.uploadBuildAssetPack = uploadBuildAssetPack;
            mod.uploadSkipSourceTextures = uploadSkipSourceTextures;
            advancedApplied = true;

            initialFocusPending = false;
            GUI.FocusControl(string.Empty);
            phase = WorkbenchPhase.Uploading;
            uploadSucceeded = false;
            uploadStartedRealtime = Time.realtimeSinceStartup;
            bakeActiveLastRealtime = uploadStartedRealtime;
            lastProgressRealtime = uploadStartedRealtime;
            uploadNoneObservedRealtime = -1f;
            sawWorkshopActivity = false;
            uploadProgress = 0f;
            lastUpdateStatus = EItemUpdateStatus.k_EItemUpdateStatusInvalid;
            lastStage = WorkshopInteractStage.None;
            failureMessage = string.Empty;
            WorkshopUpdateLogGuard.StartUpload(mod, draft ?? string.Empty, syncDescription, uploadDescription ?? string.Empty);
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
            WorkshopInteractStage stage;
            try
            {
                stage = Workshop.CurStage;
            }
            catch (Exception ex)
            {
                NotifyUploadFailure(ex.Message);
                return;
            }
            if (stage == WorkshopInteractStage.None)
            {
                if (uploadSucceeded)
                {
                    NotifyUploadSuccess();
                    return;
                }
                if (sawWorkshopActivity)
                {
                    float now = Time.realtimeSinceStartup;
                    if (uploadNoneObservedRealtime < 0f)
                    {
                        uploadNoneObservedRealtime = now;
                        return;
                    }
                    if (now - uploadNoneObservedRealtime < UploadCompleteGraceSeconds)
                    {
                        return;
                    }
                    // CurStage 归 None 且宽限期后仍未收到 OnItemSubmitted 成功回调：判定为上传失败，避免误报成功。
                    NotifyUploadFailure("MLQ.WorkshopWorkbenchFailedUnknown".Translate());
                    return;
                }
                if (LongEventHandler.AnyEventNowOrWaiting)
                {
                    bakeActiveLastRealtime = Time.realtimeSinceStartup;
                    return;
                }
                float nowBake = Time.realtimeSinceStartup;
                if (bakeActiveLastRealtime > uploadStartedRealtime && nowBake - bakeActiveLastRealtime < 15f)
                {
                    return;
                }
                float elapsed = nowBake - uploadStartedRealtime;
                if (elapsed > BakeStallTimeoutSeconds || (bakeActiveLastRealtime > uploadStartedRealtime && nowBake - bakeActiveLastRealtime >= 15f))
                {
                    NotifyUploadFailure("MLQ.WorkshopWorkbenchTimeout".Translate());
                }
                return;
            }
            EItemUpdateStatus status = EItemUpdateStatus.k_EItemUpdateStatusInvalid;
            float progress = 0f;
            try
            {
                Workshop.GetUpdateStatus(out status, out progress);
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
            float clampedProgress = Mathf.Max(uploadProgress, Mathf.Clamp01(progress));
            float nowUpload = Time.realtimeSinceStartup;
            if (stage != lastStage || status != lastUpdateStatus || clampedProgress > uploadProgress + 0.0001f)
            {
                lastProgressRealtime = nowUpload;
            }
            else if (nowUpload - lastProgressRealtime > UploadTimeoutSeconds)
            {
                NotifyUploadFailure("MLQ.WorkshopWorkbenchTimeout".Translate());
                return;
            }
            uploadNoneObservedRealtime = -1f;
            sawWorkshopActivity = true;
            lastStage = stage;
            lastUpdateStatus = status;
            uploadProgress = clampedProgress;
        }

        protected override float MeasureBannerHeight(float width)
        {
            return 74f;
        }

        protected override void DrawBanner(Rect rect)
        {
            UiWidgets.DrawSurfaceTile(rect, UiTheme.SurfaceContainerHigh);
            const float previewW = 112f;
            const float previewH = 63f;
            Rect previewRect = new Rect(rect.x + 8f, rect.y + (rect.height - previewH) * 0.5f, previewW, previewH);
            Texture2D preview = mod != null ? mod.PreviewImage : null;
            if (preview != null)
            {
                Color oldColor = GUI.color;
                GUI.color = UiTheme.ApplyAlpha(Color.white);
                GUI.DrawTexture(previewRect, preview, ScaleMode.ScaleToFit, true);
                GUI.color = oldColor;
            }
            else
            {
                UiWidgets.DrawRoundedRect(previewRect, UiTheme.SurfaceContainerHighest, UiTheme.ControlCornerRadius);
            }
            float textX = previewRect.xMax + 14f;
            float textWidth = Mathf.Max(80f, rect.xMax - 14f - textX);
            UiText.DrawLabelEllipsized(new Rect(textX, rect.y + 7f, textWidth, 26f), mod != null ? mod.Name : string.Empty, UiTheme.OnSurface, TextAnchor.MiddleLeft, GameFont.Medium);
            Rect metaRect = new Rect(textX, rect.y + 34f, textWidth, 22f);
            UiText.DrawLabelEllipsized(metaRect, BuildMetaLine(), UiTheme.OnSurfaceVariant, TextAnchor.MiddleLeft, GameFont.Tiny);
            UiTooltip.Register(metaRect, "MLQ.WorkshopWorkbenchCopyIdHint".Translate());
            if (Widgets.ButtonInvisible(metaRect))
            {
                GUIUtility.systemCopyBuffer = publishedFileIdText;
                copiedIdUntilRealtime = Time.realtimeSinceStartup + 2f;
            }
            if (Time.realtimeSinceStartup <= copiedIdUntilRealtime)
            {
                UiText.DrawLabel(new Rect(textX, rect.y + 54f, textWidth, 16f), "MLQ.WorkshopWorkbenchIdCopied".Translate(), UiTheme.Primary, TextAnchor.MiddleLeft, GameFont.Tiny);
            }
        }

        private string BuildMetaLine()
        {
            string idLine = "MLQ.WorkshopWorkbenchId".Translate(publishedFileIdText);
            string version = mod != null ? mod.ModVersion : string.Empty;
            if (string.IsNullOrWhiteSpace(version))
            {
                return idLine;
            }
            return idLine + "    ·    " + "MLQ.WorkshopWorkbenchVersion".Translate(version);
        }

        protected override float MeasureBodyHeight(float width)
        {
            switch (phase)
            {
                case WorkbenchPhase.Compose:
                    return MeasureComposeBodyHeight(width);
                case WorkbenchPhase.Uploading:
                    return 170f;
                case WorkbenchPhase.Completed:
                    return 162f;
                default:
                    return MeasureFailedBodyHeight(width);
            }
        }

        private float MeasureComposeBodyHeight(float width)
        {
            float height = 0f;
            height += MeasureUpdateLogCardHeight() + CardGap;
            height += syncAccordion.MeasureHeight(CardHeaderHeight, MeasureSyncContentHeight(width), syncDescription) + CardGap;
            height += advancedAccordion.MeasureHeight(CardHeaderHeight, MeasureAdvancedContentHeight(width), advancedExpanded);
            return height + 4f;
        }

        private float MeasureUpdateLogCardHeight()
        {
            return CardPad * 2f + 26f + 8f + LogAreaHeight;
        }

        private float MeasureSyncContentHeight(float width)
        {
            float innerWidth = Mathf.Max(60f, width - CardPad * 2f);
            int bytes = MeasureSteamUtf8Bytes(uploadDescription);
            float warningHeight = 0f;
            if (bytes >= MoonLightQoLSettings.WorkshopDescriptionSoftLimit)
            {
                string warning = DescriptionWarningText(bytes);
                warningHeight = Mathf.Max(18f, UiText.CalcCaptionHeight(warning, innerWidth)) + 6f;
            }
            return 12f + DescAreaHeight + 8f + 18f + warningHeight + 10f;
        }

        private float MeasureAdvancedContentHeight(float width)
        {
            float innerWidth = Mathf.Max(60f, width - CardPad * 2f);
            float height = 10f;
            height += UiSettingsRows.MeasureToggleRow(innerWidth, "MLQ.WorkshopWorkbenchTranslationMod".Translate(), null) + 6f;
            height += UiSettingsRows.MeasureToggleRow(innerWidth, "MLQ.WorkshopWorkbenchBuildAssetPack".Translate(), "MLQ.WorkshopWorkbenchBuildAssetPackDesc".Translate()) + 6f;
            string skipDesc = uploadBuildAssetPack
                ? "MLQ.WorkshopWorkbenchSkipSourceTexturesDesc".Translate()
                : "MLQ.WorkshopWorkbenchSkipSourceTexturesDisabled".Translate();
            height += UiSettingsRows.MeasureToggleRow(innerWidth, "MLQ.WorkshopWorkbenchSkipSourceTextures".Translate(), skipDesc) + 10f;
            return height;
        }

        private float MeasureFailedBodyHeight(float width)
        {
            float innerWidth = Mathf.Max(80f, width - 36f);
            float errorHeight = string.IsNullOrEmpty(failureMessage) ? 20f : UiText.CalcWrappedHeight(failureMessage, innerWidth);
            float hintHeight = UiText.CalcCaptionHeight("MLQ.WorkshopWorkbenchFailedHint".Translate(), innerWidth);
            return 16f + 30f + 10f + errorHeight + 14f + hintHeight + 16f;
        }

        protected override void DrawBody(Rect contentRect)
        {
            switch (phase)
            {
                case WorkbenchPhase.Compose:
                    DrawComposeBody(contentRect);
                    break;
                case WorkbenchPhase.Uploading:
                    DrawUploadingBody(contentRect);
                    break;
                case WorkbenchPhase.Completed:
                    DrawCompletedBody(contentRect);
                    break;
                default:
                    DrawFailedBody(contentRect);
                    break;
            }
        }

        private void DrawComposeBody(Rect contentRect)
        {
            float x = contentRect.x;
            float width = contentRect.width;
            float y = contentRect.y;

            float logCardHeight = MeasureUpdateLogCardHeight();
            DrawUpdateLogCard(new Rect(x, y, width, logCardHeight));
            y += logCardHeight + CardGap;

            float syncContentHeight = MeasureSyncContentHeight(width);
            float syncHeight = syncAccordion.MeasureHeight(CardHeaderHeight, syncContentHeight, syncDescription);
            Rect syncRect = new Rect(x, y, width, syncHeight);
            syncAccordion.Draw(
                syncRect,
                syncDescription,
                CardHeaderHeight,
                syncContentHeight,
                DrawSyncHeader,
                rect => DrawSyncContent(rect),
                headerClickable: false,
                expandGap: 0f,
                surfaceColor: UiTheme.SurfaceContainerHigh);
            y += syncHeight + CardGap;

            float advancedContentHeight = MeasureAdvancedContentHeight(width);
            float advancedHeight = advancedAccordion.MeasureHeight(CardHeaderHeight, advancedContentHeight, advancedExpanded);
            Rect advancedRect = new Rect(x, y, width, advancedHeight);
            bool advancedClicked = advancedAccordion.Draw(
                advancedRect,
                advancedExpanded,
                CardHeaderHeight,
                advancedContentHeight,
                DrawAdvancedHeader,
                DrawAdvancedContent,
                headerClickable: true,
                expandGap: 0f,
                surfaceColor: UiTheme.SurfaceContainerHigh);
            if (advancedClicked)
            {
                advancedExpanded = !advancedExpanded;
            }
        }

        private void DrawUpdateLogCard(Rect card)
        {
            UiWidgets.DrawCard(card, UiTheme.SurfaceContainerHigh);
            float innerX = card.x + CardPad;
            float innerWidth = Mathf.Max(60f, card.width - CardPad * 2f);
            float y = card.y + CardPad;

            int count = MeasureSteamUtf8Bytes(draft);
            bool logOverLimit = count > MoonLightQoLSettings.WorkshopDescriptionHardLimit;
            string countText = "MLQ.WorkshopWorkbenchChangelogCount".Translate(count);
            float badgeWidth = UiWidgets.BadgeWidth(countText, 7f);
            Rect clearRect = new Rect(card.xMax - CardPad - 54f, y, 54f, 26f);
            Rect badgeRect = new Rect(clearRect.x - 8f - badgeWidth, y + 2f, badgeWidth, 22f);
            float titleWidth = Mathf.Max(40f, badgeRect.x - innerX - 8f);
            UiText.DrawLabelEllipsized(new Rect(innerX, y, titleWidth, 26f), "MLQ.WorkshopWorkbenchChangelogTitle".Translate(), UiTheme.OnSurface, TextAnchor.MiddleLeft, GameFont.Small);
            UiWidgets.Badge(
                badgeRect,
                countText,
                logOverLimit ? UiTheme.Error : UiTheme.SurfaceContainerHighest,
                logOverLimit ? UiTheme.OnError : UiTheme.OnSurfaceVariant);
            if (UiWidgets.MiniButton(clearRect, "MLQ.WorkshopWorkbenchClear".Translate(), !string.IsNullOrEmpty(draft), DialogAnimBase + 5))
            {
                draft = string.Empty;
                GUI.FocusControl(UiWidgets.TextFieldControlName(LogFieldId));
            }
            y += 26f + 8f;
            draft = UiWidgets.MultilineTextField(
                new Rect(innerX, y, innerWidth, LogAreaHeight),
                draft,
                LogFieldId,
                !logOverLimit,
                "MLQ.WorkshopLogFieldHint".Translate()) ?? string.Empty;
            if (logOverLimit)
            {
                UiText.DrawLabelEllipsized(
                    new Rect(innerX, y + LogAreaHeight + 2f, innerWidth, 18f),
                    "MLQ.WorkshopWorkbenchLogHardWarning".Translate(count, MoonLightQoLSettings.WorkshopDescriptionHardLimit),
                    UiTheme.Error,
                    TextAnchor.MiddleLeft,
                    GameFont.Tiny);
            }
            if (initialFocusPending)
            {
                GUI.FocusControl(UiWidgets.TextFieldControlName(LogFieldId));
                initialFocusPending = false;
            }
        }

        private void DrawSyncHeader(Rect header)
        {
            float innerX = header.x + CardPad;
            float innerWidth = Mathf.Max(80f, header.width - CardPad * 2f);
            float toggleWidth = Mathf.Min(UiTheme.ToggleReserveWidth, 88f);
            Rect toggleRect = new Rect(header.xMax - CardPad - toggleWidth, header.y + (header.height - 32f) * 0.5f, toggleWidth, 32f);
            int len = MeasureSteamUtf8Bytes(uploadDescription);
            string countText = "MLQ.WorkshopWorkbenchDescCountBadge".Translate(len, MoonLightQoLSettings.WorkshopDescriptionHardLimit);
            float badgeWidth = UiWidgets.BadgeWidth(countText, 7f);
            Rect badgeRect = new Rect(toggleRect.x - 8f - badgeWidth, header.y + (header.height - 22f) * 0.5f, badgeWidth, 22f);
            Color badgeBg = UiTheme.SurfaceContainerHighest;
            Color badgeFg = UiTheme.OnSurfaceVariant;
            if (len > MoonLightQoLSettings.WorkshopDescriptionHardLimit)
            {
                badgeBg = UiTheme.Error;
                badgeFg = UiTheme.OnError;
            }
            else if (len >= MoonLightQoLSettings.WorkshopDescriptionSoftLimit)
            {
                badgeBg = Color.Lerp(UiTheme.SurfaceContainerHighest, UiTheme.Error, 0.55f);
            }
            float titleWidth = Mathf.Max(40f, badgeRect.x - innerX - 8f);
            UiText.DrawLabelEllipsized(new Rect(innerX, header.y, titleWidth, header.height), "MLQ.WorkshopLogSyncDescription".Translate(), UiTheme.OnSurface, TextAnchor.MiddleLeft, GameFont.Small);
            UiWidgets.Badge(badgeRect, countText, badgeBg, badgeFg);
            bool newSync = UiWidgets.ToggleSwitch(
                toggleRect,
                syncDescription,
                DialogAnimBase + 8,
                UiTheme.SurfaceContainerHigh,
                "MLQ.ToggleOn".Translate(),
                "MLQ.ToggleOff".Translate());
            if (newSync != syncDescription)
            {
                syncDescription = newSync;
                if (!syncDescription && GUI.GetNameOfFocusedControl() == UiWidgets.TextFieldControlName(DescriptionFieldId))
                {
                    GUI.FocusControl(string.Empty);
                }
            }
        }

        private void DrawSyncContent(Rect content)
        {
            float innerX = content.x + CardPad;
            float innerWidth = Mathf.Max(60f, content.width - CardPad * 2f);
            float y = content.y + 12f;
            int len = MeasureSteamUtf8Bytes(uploadDescription);
            bool overHard = len > MoonLightQoLSettings.WorkshopDescriptionHardLimit;
            uploadDescription = UiWidgets.MultilineTextField(
                new Rect(innerX, y, innerWidth, DescAreaHeight),
                uploadDescription,
                DescriptionFieldId,
                !overHard,
                "MLQ.WorkshopWorkbenchDescHint".Translate()) ?? string.Empty;
            y += DescAreaHeight + 8f;
            UiText.DrawWrappedCaption(new Rect(innerX, y, innerWidth, 18f), "MLQ.WorkshopWorkbenchDescLabel".Translate());
            y += 18f;
            if (len >= MoonLightQoLSettings.WorkshopDescriptionSoftLimit)
            {
                y += 6f;
                string warning = DescriptionWarningText(len);
                bool hard = len > MoonLightQoLSettings.WorkshopDescriptionHardLimit;
                float warningHeight = Mathf.Max(18f, UiText.CalcCaptionHeight(warning, innerWidth));
                Color warningColor = hard ? UiTheme.Error : Color.Lerp(UiTheme.OnSurfaceVariant, UiTheme.Error, 0.9f);
                UiText.DrawLabel(new Rect(innerX, y, innerWidth, warningHeight), warning, warningColor, TextAnchor.UpperLeft, GameFont.Tiny, wrap: true);
            }
        }

        private string DescriptionWarningText(int len)
        {
            if (len > MoonLightQoLSettings.WorkshopDescriptionHardLimit)
            {
                return "MLQ.WorkshopWorkbenchDescHardWarning".Translate(len, MoonLightQoLSettings.WorkshopDescriptionHardLimit);
            }
            return "MLQ.WorkshopWorkbenchDescSoftWarning".Translate(len, MoonLightQoLSettings.WorkshopDescriptionHardLimit);
        }

        private string BuildAdvancedSummary()
        {
            System.Collections.Generic.List<string> parts = new System.Collections.Generic.List<string>();
            if (translationMod)
            {
                parts.Add("MLQ.WorkshopWorkbenchSummaryTranslation".Translate());
            }
            if (uploadBuildAssetPack)
            {
                parts.Add("MLQ.WorkshopWorkbenchSummaryAssetBundle".Translate());
            }
            if (uploadSkipSourceTextures)
            {
                parts.Add("MLQ.WorkshopWorkbenchSummarySkipTextures".Translate());
            }
            if (parts.Count == 0)
            {
                return "MLQ.WorkshopWorkbenchSummaryDefault".Translate();
            }
            return string.Join(" · ", parts);
        }

        private void DrawAdvancedHeader(Rect header)
        {
            float innerX = header.x + CardPad;
            float innerWidth = Mathf.Max(80f, header.width - CardPad * 2f);
            Rect chevronRect = new Rect(header.xMax - CardPad - 12f, header.y + (header.height - 12f) * 0.5f, 12f, 12f);
            UiWidgets.DrawChevron(chevronRect, advancedExpanded, UiTheme.OnSurfaceVariant);
            string summary = BuildAdvancedSummary();
            float summaryWidth = Mathf.Min(innerWidth * 0.55f, UiText.MeasureTextWidth(summary, GameFont.Tiny) + 4f);
            Rect summaryRect = new Rect(chevronRect.x - 10f - summaryWidth, header.y, summaryWidth, header.height);
            UiText.DrawLabelEllipsized(summaryRect, summary, UiTheme.OnSurfaceVariant, TextAnchor.MiddleRight, GameFont.Tiny);
            float titleWidth = Mathf.Max(60f, summaryRect.x - innerX - 10f);
            UiText.DrawLabelEllipsized(new Rect(innerX, header.y, titleWidth, header.height), "MLQ.WorkshopWorkbenchAdvancedTitle".Translate(), UiTheme.OnSurface, TextAnchor.MiddleLeft, GameFont.Small);
        }

        private void DrawAdvancedContent(Rect content)
        {
            float innerX = content.x + CardPad;
            float innerWidth = Mathf.Max(60f, content.width - CardPad * 2f);
            float y = content.y + 10f;
            string on = "MLQ.ToggleOn".Translate();
            string off = "MLQ.ToggleOff".Translate();

            string translationLabel = "MLQ.WorkshopWorkbenchTranslationMod".Translate();
            float rowHeight = UiSettingsRows.MeasureToggleRow(innerWidth, translationLabel, null);
            bool newTranslation = UiSettingsRows.DrawToggleRow(new Rect(innerX, y, innerWidth, rowHeight), translationLabel, null, translationMod, DialogAnimBase + 12, on, off);
            if (newTranslation != translationMod)
            {
                translationMod = newTranslation;
            }
            y += rowHeight + 6f;

            string buildLabel = "MLQ.WorkshopWorkbenchBuildAssetPack".Translate();
            string buildDesc = "MLQ.WorkshopWorkbenchBuildAssetPackDesc".Translate();
            float buildRowHeight = UiSettingsRows.MeasureToggleRow(innerWidth, buildLabel, buildDesc);
            bool newBuild = UiSettingsRows.DrawToggleRow(new Rect(innerX, y, innerWidth, buildRowHeight), buildLabel, buildDesc, uploadBuildAssetPack, DialogAnimBase + 14, on, off);
            if (newBuild != uploadBuildAssetPack)
            {
                uploadBuildAssetPack = newBuild;
                if (!uploadBuildAssetPack)
                {
                    uploadSkipSourceTextures = false;
                }
            }
            y += buildRowHeight + 6f;

            string skipLabel = "MLQ.WorkshopWorkbenchSkipSourceTextures".Translate();
            string skipDesc = uploadBuildAssetPack
                ? "MLQ.WorkshopWorkbenchSkipSourceTexturesDesc".Translate()
                : "MLQ.WorkshopWorkbenchSkipSourceTexturesDisabled".Translate();
            float skipRowHeight = UiSettingsRows.MeasureToggleRow(innerWidth, skipLabel, skipDesc);
            bool newSkip = UiSettingsRows.DrawToggleRow(
                new Rect(innerX, y, innerWidth, skipRowHeight),
                skipLabel,
                skipDesc,
                uploadBuildAssetPack && uploadSkipSourceTextures,
                DialogAnimBase + 16,
                on,
                off,
                enabled: uploadBuildAssetPack);
            if (uploadBuildAssetPack && newSkip != uploadSkipSourceTextures)
            {
                uploadSkipSourceTextures = newSkip;
            }
        }

        private void DrawUploadingBody(Rect contentRect)
        {
            float width = contentRect.width;
            float height = Mathf.Min(contentRect.height, 170f);
            Rect card = new Rect(contentRect.x, contentRect.y, width, Mathf.Max(150f, height));
            UiWidgets.DrawCard(card, UiTheme.SurfaceContainerHigh);
            float x = card.x + 18f;
            float w = Mathf.Max(40f, card.width - 36f);
            float y = card.y + 16f;
            UiText.DrawLabel(new Rect(x, y, w, 30f), "MLQ.WorkshopWorkbenchUploadingTitle".Translate(), UiTheme.OnSurface, TextAnchor.MiddleLeft, GameFont.Medium);
            y += 34f;
            UiText.DrawLabel(new Rect(x, y, w, 22f), BuildStatusLine(), UiTheme.OnSurfaceVariant, TextAnchor.MiddleLeft, GameFont.Small);
            y += 28f;
            UiWidgets.ProgressBar(new Rect(x, y, w, 12f), uploadProgress, DialogAnimBase + 9);
            y += 20f;
            string percent = Mathf.RoundToInt(Mathf.Clamp01(uploadProgress) * 100f) + "%";
            UiText.DrawLabel(new Rect(x, y, w, 20f), percent, UiTheme.OnSurfaceVariant, TextAnchor.MiddleLeft, GameFont.Tiny);
            y += 22f;
            UiText.DrawWrappedCaption(new Rect(x, y, w, 34f), "MLQ.WorkshopWorkbenchUploadingHint".Translate());
        }

        private string BuildStatusLine()
        {
            if (!sawWorkshopActivity)
            {
                return "MLQ.WorkshopWorkbenchBaking".Translate();
            }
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
            return string.IsNullOrEmpty(stageText) ? "MLQ.WorkshopWorkbenchPreparing".Translate() : stageText;
        }

        private void DrawCompletedBody(Rect contentRect)
        {
            float width = contentRect.width;
            Rect card = new Rect(contentRect.x, contentRect.y, width, Mathf.Min(contentRect.height, 162f));
            UiWidgets.DrawCard(card, UiTheme.SurfaceContainerHigh);
            float x = card.x + 18f;
            float w = Mathf.Max(40f, card.width - 36f);
            float y = card.y + 16f;
            UiText.DrawLabel(new Rect(x, y, w, 30f), "MLQ.WorkshopWorkbenchCompletedTitle".Translate(), UiTheme.Primary, TextAnchor.MiddleLeft, GameFont.Medium);
            y += 36f;
            string desc = "MLQ.WorkshopWorkbenchCompletedDesc".Translate(mod != null ? mod.Name : string.Empty);
            float descHeight = UiText.CalcWrappedHeight(desc, w, GameFont.Small);
            UiText.DrawWrappedText(new Rect(x, y, w, descHeight), desc, UiTheme.OnSurface, GameFont.Small);
            y += descHeight + 10f;
            UiText.DrawLabelEllipsized(new Rect(x, y, w, 20f), BuildMetaLine(), UiTheme.OnSurfaceVariant, TextAnchor.MiddleLeft, GameFont.Tiny);
            y += 24f;
            string hintText = descriptionSyncFailed
                ? "MLQ.WorkshopWorkbenchDescSyncFailed".Translate()
                : "MLQ.WorkshopWorkbenchCompletedHint".Translate();
            UiText.DrawWrappedText(
                new Rect(x, y, w, 34f),
                hintText,
                descriptionSyncFailed ? UiTheme.Error : UiTheme.OnSurfaceVariant,
                GameFont.Tiny);
        }

        private void DrawFailedBody(Rect contentRect)
        {
            float width = contentRect.width;
            float height = Mathf.Min(contentRect.height, MeasureFailedBodyHeight(width));
            Rect card = new Rect(contentRect.x, contentRect.y, width, Mathf.Max(150f, height));
            UiWidgets.DrawCard(card, UiTheme.SurfaceContainerHigh);
            float x = card.x + 18f;
            float w = Mathf.Max(40f, card.width - 36f);
            float y = card.y + 16f;
            UiText.DrawLabel(new Rect(x, y, w, 30f), "MLQ.WorkshopWorkbenchFailedTitle".Translate(), UiTheme.Error, TextAnchor.MiddleLeft, GameFont.Medium);
            y += 40f;
            float errorHeight = string.IsNullOrEmpty(failureMessage) ? 20f : UiText.CalcWrappedHeight(failureMessage, w);
            UiText.DrawWrappedText(new Rect(x, y, w, errorHeight), failureMessage, UiTheme.OnSurface, GameFont.Small);
            y += errorHeight + 12f;
            UiText.DrawWrappedCaption(new Rect(x, y, w, 40f), "MLQ.WorkshopWorkbenchFailedHint".Translate());
        }

        protected override void DrawFooter(Rect rect)
        {
            if (phase == WorkbenchPhase.Compose)
            {
                DrawComposeFooter(rect);
            }
            else
            {
                DrawResultFooter(rect);
            }
        }

        private void DrawComposeFooter(Rect footer)
        {
            string legal = "MLQ.WorkshopWorkbenchLegal".Translate();
            float legalHeight = Mathf.Max(16f, UiText.CalcCaptionHeight(legal, footer.width));
            UiText.DrawWrappedText(new Rect(footer.x, footer.y, footer.width, legalHeight), legal, UiTheme.OnSurfaceVariant, GameFont.Tiny);
            Rect linkRect = new Rect(footer.x, footer.y + legalHeight + 1f, Mathf.Min(footer.width, 300f), 20f);
            string linkText = "MLQ.WorkshopWorkbenchLegalLink".Translate();
            UiText.DrawLabel(linkRect, linkText, UiTheme.Primary, TextAnchor.MiddleLeft, GameFont.Tiny);
            if (Widgets.ButtonInvisible(linkRect))
            {
                Application.OpenURL("https://steamcommunity.com/sharedfiles/workshoplegalagreement");
            }
            UiTooltip.Register(linkRect, "https://steamcommunity.com/sharedfiles/workshoplegalagreement");

            float buttonY = footer.yMax - ButtonHeight;
            Rect cancelRect = new Rect(footer.x, buttonY, ButtonWidth, ButtonHeight);
            int descBytes = MeasureSteamUtf8Bytes(uploadDescription);
            int logBytes = MeasureSteamUtf8Bytes(draft);
            bool syncOver = (syncDescription && descBytes > MoonLightQoLSettings.WorkshopDescriptionHardLimit)
                || logBytes > MoonLightQoLSettings.WorkshopDescriptionHardLimit;
            float remaining = skipUploadWait ? 0f : Mathf.Max(0f, LegalDelaySeconds - (Time.realtimeSinceStartup - openedRealtime));
            bool delayReady = remaining <= 0f;
            string startLabel = delayReady
                ? "MLQ.WorkshopWorkbenchStart".Translate()
                : "MLQ.WorkshopWorkbenchStartCountdown".Translate(Mathf.CeilToInt(remaining));
            Rect startRect = new Rect(footer.xMax - 154f, buttonY, 154f, ButtonHeight);
            if (UiWidgets.Button(cancelRect, "MLQ.DialogCancel".Translate(), false, DialogAnimBase + 18, !IsDialogClosing))
            {
                RequestClose();
            }
            if (UiWidgets.Button(startRect, startLabel, true, DialogAnimBase + 20, !IsDialogClosing && delayReady && !syncOver))
            {
                BeginUpload();
            }
        }

        private void DrawResultFooter(Rect footer)
        {
            float buttonY = footer.yMax - ButtonHeight;
            if (phase == WorkbenchPhase.Uploading)
            {
                UiText.DrawWrappedCaption(new Rect(footer.x, footer.y + 8f, footer.width, 30f), "MLQ.WorkshopWorkbenchUploadingFooter".Translate());
                return;
            }
            if (phase == WorkbenchPhase.Completed)
            {
                Rect openRect = new Rect(footer.xMax - 184f, buttonY, 184f, ButtonHeight);
                Rect closeRect = new Rect(openRect.x - ButtonGap - ButtonWidth, buttonY, ButtonWidth, ButtonHeight);
                if (UiWidgets.Button(closeRect, "MLQ.WorkshopWorkbenchClose".Translate(), false, DialogAnimBase + 22))
                {
                    RequestClose();
                }
                if (UiWidgets.Button(openRect, "MLQ.WorkshopWorkbenchOpenSteam".Translate(), true, DialogAnimBase + 24))
                {
                    OpenWorkshopPage();
                }
                return;
            }
            Rect editRect = new Rect(footer.xMax - ButtonWidth, buttonY, ButtonWidth, ButtonHeight);
            Rect closeRect2 = new Rect(editRect.x - ButtonGap - ButtonWidth, buttonY, ButtonWidth, ButtonHeight);
            if (UiWidgets.Button(closeRect2, "MLQ.WorkshopWorkbenchClose".Translate(), false, DialogAnimBase + 26))
            {
                RequestClose();
            }
            if (UiWidgets.Button(editRect, "MLQ.WorkshopWorkbenchReturnEdit".Translate(), true, DialogAnimBase + 28))
            {
                ReturnToEdit();
            }
        }

        private void OpenWorkshopPage()
        {
            WorkshopUpdateLogGuard.OpenWorkshopPageExplicit(publishedFileId);
        }
    }
}
