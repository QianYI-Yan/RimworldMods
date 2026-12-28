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
        private static string pendingChangeNote;
        private static bool pendingSyncDescription;
        private static string pendingDescription;

        public static Dialog_WorkshopWorkbench ActiveWorkbench => activeWorkbench;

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
                    return true;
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
                if (activeWorkbench != null && activeWorkbench.IsUploading)
                {
                    activeWorkbench.NotifyUploadFailure(messageBox.text);
                    return true;
                }
                return false;
            }
            return false;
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
            if (activeWorkbench == null)
            {
                return;
            }
            if (Find.WindowStack == null || !Find.WindowStack.IsOpen(activeWorkbench))
            {
                activeWorkbench = null;
                pendingChangeNote = null;
                pendingSyncDescription = false;
                pendingDescription = null;
            }
        }

        private static void OpenWorkbench(ModMetaData mod, MoonLightQoLSettings settings)
        {
            if (Find.WindowStack == null)
            {
                return;
            }
            Dialog_WorkshopWorkbench workbench = new Dialog_WorkshopWorkbench(
                mod,
                settings.workshopUpdateLogDraft ?? string.Empty,
                settings.workshopUpdateLogSyncDescription,
                settings.skipUploadWait);
            activeWorkbench = workbench;
            Find.WindowStack.Add(workbench);
        }

        public static void PersistDraftAndSync(string draft, bool sync)
        {
            MoonLightQoLSettings settings = MoonLightQoLMod.Settings;
            if (settings == null)
            {
                return;
            }
            settings.workshopUpdateLogDraft = draft ?? string.Empty;
            settings.workshopUpdateLogSyncDescription = sync;
            MoonLightQoLMod.Instance?.MarkSettingsDirty();
            MoonLightQoLMod.Instance?.SaveSettingsIfDirty();
        }

        public static void StartUpload(ModMetaData mod, string draft, bool syncDescription, string description)
        {
            PersistDraftAndSync(draft, syncDescription);
            pendingChangeNote = string.IsNullOrWhiteSpace(draft) ? null : draft;
            pendingSyncDescription = syncDescription;
            pendingDescription = description ?? string.Empty;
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
            }
            ResetPending();
        }

        public static void ResetPending()
        {
            approvedMod = null;
            pendingChangeNote = null;
            pendingSyncDescription = false;
            pendingDescription = null;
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
            note = pendingChangeNote;
            pendingChangeNote = null;
            return true;
        }

        public static bool TryConsumeSyncDescription(out string description)
        {
            description = null;
            if (!pendingSyncDescription)
            {
                return false;
            }
            description = pendingDescription;
            pendingSyncDescription = false;
            pendingDescription = null;
            return true;
        }

        public static void Reset()
        {
            activeWorkbench = null;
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

        private static void Postfix(UGCUpdateHandle_t updateHandle, WorkshopItemHook hook, bool creating)
        {
            if (creating || hook == null)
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
                SteamUGC.SetItemDescription(updateHandle, finalDescription);
            }
            catch (Exception ex)
            {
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
}