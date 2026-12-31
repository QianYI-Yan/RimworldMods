using System;
using System.Reflection;
using HarmonyLib;
using MoonLightQoL.UI;
using RimWorld;
using Steamworks;
using Verse;
using Verse.Steam;

namespace MoonLightQoL.Patches
{
    internal static class WorkshopUpdateLogGuard
    {
        private static ModMetaData approvedMod;
        private static Dialog_WorkshopWorkbench activeWorkbench;
        private static ModMetaData pendingTargetMod;
        private static bool pendingTargetValidated;
        private static string pendingChangeNote;
        private static bool pendingSyncDescription;
        private static string pendingDescription;
        private static bool pendingDescriptionSyncFailed;
        private static bool explicitOpenInProgress;

        public static bool PendingDescriptionSyncFailed => pendingDescriptionSyncFailed;

        public static Dialog_WorkshopWorkbench ActiveWorkbench => activeWorkbench;

        public static bool ShouldSuppressAutoOpen =>
            !explicitOpenInProgress
            && activeWorkbench != null
            && activeWorkbench.IsUploading
            && !activeWorkbench.IsDialogClosing;

        public static bool ShouldIntercept(WorkshopUploadable item)
        {
            if (!(item is ModMetaData mod))
            {
                return false;
            }
            if (approvedMod == mod)
            {
                approvedMod = null;
                return false;
            }
            EnsureWorkbenchState();
            MoonLightQoLSettings settings = MoonLightQoLMod.Settings;
            if (settings == null || !settings.enableWorkshopUpdateLog)
            {
                return false;
            }
            if (Workshop.CurStage != WorkshopInteractStage.None)
            {
                return false;
            }
            if (mod.GetPublishedFileId() == PublishedFileId_t.Invalid)
            {
                return false;
            }
            if (activeWorkbench != null)
            {
                return true;
            }
            OpenWorkbench(mod, settings);
            return true;
        }

        public static bool TryInterceptWindowAdd(Window window)
        {
            if (window is Dialog_ConfirmModUpload confirmDialog)
            {
                MoonLightQoLSettings settings = MoonLightQoLMod.Settings;
                if (settings == null || !settings.enableWorkshopUpdateLog)
                {
                    return false;
                }
                ModMetaData mod = GetConfirmDialogMod(confirmDialog);
                if (mod == null || mod.GetPublishedFileId() == PublishedFileId_t.Invalid)
                {
                    return false;
                }
                EnsureWorkbenchState();
                if (Workshop.CurStage != WorkshopInteractStage.None && activeWorkbench == null)
                {
                    return false;
                }
                if (activeWorkbench != null)
                {
                    if (ReferenceEquals(mod, pendingTargetMod))
                    {
                        return true;
                    }
                    return false;
                }
                OpenWorkbench(mod, settings);
                return true;
            }
            if (window is Dialog_WorkshopOperationInProgress)
            {
                EnsureWorkbenchState();
                if (activeWorkbench != null && activeWorkbench.IsUploading)
                {
                    return true;
                }
                return false;
            }
            if (window is Dialog_MessageBox messageBox)
            {
                EnsureWorkbenchState();
                if (activeWorkbench != null && activeWorkbench.IsUploading && IsWorkshopFailureMessage(messageBox.text))
                {
                    activeWorkbench.NotifyUploadFailure(messageBox.text);
                    return true;
                }
                return false;
            }
            return false;
        }

        private static bool IsWorkshopFailureMessage(string text)
        {
            if (string.IsNullOrEmpty(text))
            {
                return false;
            }
            return MatchesTranslationPrefix(text, "WorkshopSubmissionFailed")
                || MatchesTranslationPrefix(text, "ModAssetPackBakeFailed")
                || MatchesTranslationPrefix(text, "WorkshopUploadStagingFailed");
        }

        private static bool MatchesTranslationPrefix(string text, string key)
        {
            const string marker = "__MLQ_WORKSHOP_MARKER__";
            string sample = key.Translate(marker);
            int markerIndex = sample.IndexOf(marker, StringComparison.Ordinal);
            if (markerIndex < 0)
            {
                return text.IndexOf(sample, StringComparison.Ordinal) >= 0;
            }
            string prefix = sample.Substring(0, markerIndex);
            if (prefix.Length > 0)
            {
                return text.StartsWith(prefix, StringComparison.Ordinal);
            }
            string suffix = sample.Substring(markerIndex + marker.Length);
            if (suffix.Length == 0)
            {
                return false;
            }
            if (text.EndsWith(suffix, StringComparison.Ordinal))
            {
                return true;
            }
            int lineBreak = suffix.IndexOf('\n');
            string anchor = (lineBreak >= 0 ? suffix.Substring(0, lineBreak) : suffix).Trim();
            return anchor.Length >= 4 && text.IndexOf(anchor, StringComparison.Ordinal) >= 0;
        }

        internal static string FormatEResult(EResult result, bool ioFailure)
        {
            if (ioFailure)
            {
                return "IOFailure";
            }
            string raw = result.ToString();
            if (raw.StartsWith("k_EResult", StringComparison.Ordinal))
            {
                raw = raw.Substring(9);
            }
            return GenText.SplitCamelCase(raw);
        }

        private static ModMetaData GetConfirmDialogMod(Dialog_ConfirmModUpload dialog)
        {
            try
            {
                FieldInfo field = AccessTools.Field(typeof(Dialog_ConfirmModUpload), "mod");
                return field?.GetValue(dialog) as ModMetaData;
            }
            catch (Exception)
            {
                return null;
            }
        }

        private static void EnsureWorkbenchState()
        {
            if (activeWorkbench != null)
            {
                if (Find.WindowStack == null
                    || !Find.WindowStack.IsOpen(activeWorkbench)
                    || activeWorkbench.IsDialogClosing)
                {
                    activeWorkbench = null;
                    ResetPending();
                }
                return;
            }
            ResetPending();
        }

        private static string GetModDraftKey(ModMetaData mod)
        {
            if (mod == null)
            {
                return string.Empty;
            }
            PublishedFileId_t id = mod.GetPublishedFileId();
            if (id != PublishedFileId_t.Invalid)
            {
                return id.m_PublishedFileId.ToString();
            }
            return mod.PackageIdPlayerFacing ?? mod.Name ?? string.Empty;
        }

        private static void OpenWorkbench(ModMetaData mod, MoonLightQoLSettings settings)
        {
            if (Find.WindowStack == null)
            {
                return;
            }
            string key = GetModDraftKey(mod);
            Dialog_WorkshopWorkbench workbench = new Dialog_WorkshopWorkbench(
                mod,
                settings.GetWorkshopDraftFor(key),
                settings.GetWorkshopSyncFor(key),
                settings.skipUploadWait);
            activeWorkbench = workbench;
            Find.WindowStack.Add(workbench);
        }

        public static void PersistDraftAndSync(string draft, bool sync, ModMetaData mod = null)
        {
            MoonLightQoLSettings settings = MoonLightQoLMod.Settings;
            if (settings == null)
            {
                return;
            }
            string key = GetModDraftKey(mod ?? activeWorkbench?.TargetMod ?? pendingTargetMod);
            settings.SetWorkshopDraftAndSyncFor(key, draft ?? string.Empty, sync);
            MoonLightQoLMod.Instance?.MarkSettingsDirty();
            MoonLightQoLMod.Instance?.SaveSettingsIfDirty();
        }

        public static void StartUpload(ModMetaData mod, string draft, bool syncDescription, string description)
        {
            PersistDraftAndSync(draft, syncDescription, mod);
            if (Workshop.CurStage != WorkshopInteractStage.None)
            {
                activeWorkbench?.NotifyUploadFailure("UploadAlreadyInProgress".Translate());
                ResetPending();
                return;
            }
            pendingChangeNote = string.IsNullOrWhiteSpace(draft) ? null : draft;
            pendingSyncDescription = syncDescription;
            pendingDescription = description ?? string.Empty;
            pendingDescriptionSyncFailed = false;
            pendingTargetMod = mod;
            pendingTargetValidated = false;
            approvedMod = mod;
            try
            {
                MethodInfo bakeAndUpload = AccessTools.Method(typeof(Workshop), "BakeAndUpload", new[] { typeof(ModMetaData) });
                if (bakeAndUpload == null)
                {
                    Log.Warning("[MoonLightQoL] Workshop.BakeAndUpload(ModMetaData) not found; falling back to Workshop.Upload.");
                    MethodInfo upload = AccessTools.Method(typeof(Workshop), "Upload", new[] { typeof(WorkshopUploadable) });
                    if (upload == null)
                    {
                        Log.Warning("[MoonLightQoL] Workshop.Upload(WorkshopUploadable) not found; upload aborted.");
                        ResetPending();
                        activeWorkbench?.NotifyUploadFailure("MLQ.WorkshopWorkbenchFailedUnknown".Translate());
                        return;
                    }
                    upload.Invoke(null, new object[] { mod });
                    return;
                }
                bakeAndUpload.Invoke(null, new object[] { mod });
            }
            catch (Exception ex)
            {
                Log.Warning("[MoonLightQoL] Failed to start Workshop upload: " + ex.Message);
                ResetPending();
                activeWorkbench?.NotifyUploadFailure(ex.InnerException?.Message ?? ex.Message);
            }
        }

        public static void OnWorkbenchClosed(Dialog_WorkshopWorkbench workbench)
        {
            if (activeWorkbench == workbench)
            {
                activeWorkbench = null;
                ResetPending();
            }
        }

        public static void MarkDescriptionSyncFailed()
        {
            pendingDescriptionSyncFailed = true;
        }

        public static bool MatchesActiveTarget(PublishedFileId_t publishedFileId)
        {
            if (pendingTargetMod == null)
            {
                return true;
            }
            if (publishedFileId == PublishedFileId_t.Invalid)
            {
                return false;
            }
            return pendingTargetMod.GetPublishedFileId() == publishedFileId;
        }

        public static void ResetPending()
        {
            approvedMod = null;
            pendingTargetMod = null;
            pendingTargetValidated = false;
            pendingChangeNote = null;
            pendingSyncDescription = false;
            pendingDescription = null;
            pendingDescriptionSyncFailed = false;
        }

        public static bool ValidatePendingTarget(WorkshopItemHook hook)
        {
            if (pendingTargetMod == null || hook == null)
            {
                return false;
            }
            bool matches = false;
            try
            {
                FieldInfo ownerField = AccessTools.Field(typeof(WorkshopItemHook), "owner");
                if (ownerField != null && ownerField.GetValue(hook) is ModMetaData ownerMod)
                {
                    matches = ReferenceEquals(ownerMod, pendingTargetMod);
                }
                else
                {
                    PublishedFileId_t targetId = pendingTargetMod.GetPublishedFileId();
                    matches = targetId != PublishedFileId_t.Invalid && hook.PublishedFileId == targetId;
                }
            }
            catch (Exception)
            {
                matches = false;
            }
            if (!matches)
            {
                ResetPending();
                return false;
            }
            pendingTargetValidated = true;
            return true;
        }

        private static bool ValidateCurrentUploadingTarget()
        {
            if (pendingTargetMod == null)
            {
                return false;
            }
            try
            {
                FieldInfo hookField = AccessTools.Field(typeof(Workshop), "uploadingHook");
                if (hookField != null && hookField.GetValue(null) is WorkshopItemHook hook)
                {
                    return ValidatePendingTarget(hook);
                }
            }
            catch (Exception)
            {
                // fall through to flag
            }
            return pendingTargetValidated;
        }

        public static bool TryConsumeChangeNote(out string note)
        {
            note = null;
            if (string.IsNullOrEmpty(pendingChangeNote))
            {
                return false;
            }
            if (Workshop.CurStage != WorkshopInteractStage.SubmittingItem)
            {
                return false;
            }
            if (!ValidateCurrentUploadingTarget())
            {
                return false;
            }
            note = pendingChangeNote;
            pendingChangeNote = null;
            return true;
        }

        public static bool TryConsumeSyncDescription(out string description)
        {
            description = null;
            if (!pendingSyncDescription || !pendingTargetValidated)
            {
                return false;
            }
            description = pendingDescription;
            pendingSyncDescription = false;
            pendingDescription = null;
            return true;
        }

        public static void OpenWorkshopPageExplicit(PublishedFileId_t pfid)
        {
            explicitOpenInProgress = true;
            try
            {
                SteamUtility.OpenWorkshopPage(pfid);
            }
            finally
            {
                explicitOpenInProgress = false;
            }
        }

        public static void Reset()
        {
            if (activeWorkbench != null)
            {
                try
                {
                    if (Find.WindowStack != null && Find.WindowStack.IsOpen(activeWorkbench))
                    {
                        Find.WindowStack.TryRemove(activeWorkbench, false);
                    }
                }
                catch (Exception)
                {
                    // ignore cleanup failures during teardown
                }
            }
            activeWorkbench = null;
            explicitOpenInProgress = false;
            ResetPending();
        }
    }

    [HarmonyPatch]
    public static class Patch_WorkshopUpload_CustomLog
    {
        private static MethodBase TargetMethod()
        {
            return AccessTools.Method(typeof(Workshop), "Upload", new[] { typeof(WorkshopUploadable) });
        }

        private static bool Prepare()
        {
            return TargetMethod() != null;
        }

        private static bool Prefix(WorkshopUploadable item)
        {
            return !WorkshopUpdateLogGuard.ShouldIntercept(item);
        }
    }

    [HarmonyPatch(typeof(WindowStack), nameof(WindowStack.Add))]
    public static class Patch_WindowStack_Add_WorkshopWorkbench
    {
        private static bool Prefix(Window window)
        {
            return !WorkshopUpdateLogGuard.TryInterceptWindowAdd(window);
        }
    }

    [HarmonyPatch]
    public static class Patch_WorkshopSetItemData_SyncDescription
    {
        private static MethodBase TargetMethod()
        {
            return AccessTools.Method(typeof(Workshop), "SetWorkshopItemDataFrom");
        }

        private static bool Prepare()
        {
            return TargetMethod() != null;
        }

        private static void Postfix(UGCUpdateHandle_t updateHandle, WorkshopItemHook hook, bool creating)
        {
            if (hook == null)
            {
                return;
            }
            if (!WorkshopUpdateLogGuard.ValidatePendingTarget(hook))
            {
                return;
            }
            if (creating)
            {
                return;
            }
            if (!WorkshopUpdateLogGuard.TryConsumeSyncDescription(out string description))
            {
                return;
            }
            try
            {
                string finalDescription = description ?? hook.Description ?? string.Empty;
                bool ok = SteamUGC.SetItemDescription(updateHandle, finalDescription);
                if (!ok)
                {
                    WorkshopUpdateLogGuard.MarkDescriptionSyncFailed();
                    Log.Warning("[MoonLightQoL] SteamUGC.SetItemDescription returned false; description sync may have failed or exceeded Steam limits.");
                }
            }
            catch (Exception ex)
            {
                WorkshopUpdateLogGuard.MarkDescriptionSyncFailed();
                Log.Warning("[MoonLightQoL] Failed to sync description to Workshop update: " + ex.Message);
            }
        }
    }

    [HarmonyPatch(typeof(SteamUGC), nameof(SteamUGC.SubmitItemUpdate), new[] { typeof(UGCUpdateHandle_t), typeof(string) })]
    public static class Patch_SteamUGC_SubmitItemUpdate_CustomNote
    {
        private static void Prefix(ref string pchChangeNote)
        {
            if (WorkshopUpdateLogGuard.TryConsumeChangeNote(out string note) && !string.IsNullOrEmpty(note))
            {
                pchChangeNote = note;
            }
        }
    }

    [HarmonyPatch]
    public static class Patch_Workshop_OnItemSubmitted_Result
    {
        private static MethodBase TargetMethod()
        {
            return AccessTools.Method(typeof(Workshop), "OnItemSubmitted", new[] { typeof(SubmitItemUpdateResult_t), typeof(bool) });
        }

        private static bool Prepare()
        {
            return TargetMethod() != null;
        }

        private static void Postfix(SubmitItemUpdateResult_t result, bool IOFailure)
        {
            Dialog_WorkshopWorkbench workbench = WorkshopUpdateLogGuard.ActiveWorkbench;
            if (workbench == null || !workbench.IsUploading)
            {
                return;
            }
            if (!WorkshopUpdateLogGuard.MatchesActiveTarget(result.m_nPublishedFileId))
            {
                return;
            }
            if (!IOFailure && result.m_eResult == EResult.k_EResultOK)
            {
                workbench.NotifyUploadSuccess(WorkshopUpdateLogGuard.PendingDescriptionSyncFailed);
                return;
            }
            string label = WorkshopUpdateLogGuard.FormatEResult(result.m_eResult, IOFailure);
            workbench.NotifyUploadFailure("WorkshopSubmissionFailed".Translate(label));
        }
    }

    [HarmonyPatch]
    public static class Patch_Workshop_OnItemCreated_Result
    {
        private static MethodBase TargetMethod()
        {
            return AccessTools.Method(typeof(Workshop), "OnItemCreated", new[] { typeof(CreateItemResult_t), typeof(bool) });
        }

        private static bool Prepare()
        {
            return TargetMethod() != null;
        }

        private static void Postfix(CreateItemResult_t result, bool IOFailure)
        {
            if (!IOFailure && result.m_eResult == EResult.k_EResultOK)
            {
                return;
            }
            Dialog_WorkshopWorkbench workbench = WorkshopUpdateLogGuard.ActiveWorkbench;
            if (workbench != null && workbench.IsUploading)
            {
                string label = WorkshopUpdateLogGuard.FormatEResult(result.m_eResult, IOFailure);
                workbench.NotifyUploadFailure("WorkshopSubmissionFailed".Translate(label));
            }
        }
    }

    [HarmonyPatch(typeof(SteamUtility), nameof(SteamUtility.OpenWorkshopPage))]
    public static class Patch_SteamUtility_OpenWorkshopPage_SuppressAuto
    {
        private static bool Prefix()
        {
            return !WorkshopUpdateLogGuard.ShouldSuppressAutoOpen;
        }
    }
}