using System;
using System.Reflection;
using HarmonyLib;
using MoonLightQoL.UI;
using Steamworks;
using Verse;
using Verse.Steam;

namespace MoonLightQoL.Patches
{
    internal static class WorkshopUpdateLogGuard
    {
        private static ModMetaData approvedMod;
        private static Dialog_WorkshopUpdateLog activeDialog;
        private static bool dialogOpen;
        private static string pendingChangeNote;
        private static bool pendingSyncDescription;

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
            EnsureDialogState();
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
            if (dialogOpen)
            {
                return true;
            }
            OpenDialog(mod, settings);
            return true;
        }

        private static void EnsureDialogState()
        {
            if (!dialogOpen)
            {
                return;
            }
            if (activeDialog == null || Find.WindowStack == null || !Find.WindowStack.IsOpen(activeDialog))
            {
                dialogOpen = false;
                activeDialog = null;
            }
        }

        private static void OpenDialog(ModMetaData mod, MoonLightQoLSettings settings)
        {
            if (Find.WindowStack == null)
            {
                return;
            }
            dialogOpen = true;
            string initialDraft = settings.workshopUpdateLogDraft ?? string.Empty;
            bool initialSync = settings.workshopUpdateLogSyncDescription;
            Dialog_WorkshopUpdateLog dialog = new Dialog_WorkshopUpdateLog(
                mod,
                initialDraft,
                initialSync,
                (draft, sync) =>
                {
                    dialogOpen = false;
                    activeDialog = null;
                    PersistDraftAndSync(draft, sync);
                    pendingChangeNote = string.IsNullOrWhiteSpace(draft) ? null : draft;
                    pendingSyncDescription = sync;
                    approvedMod = mod;
                    ContinueUpload(mod);
                },
                (draft, sync) =>
                {
                    dialogOpen = false;
                    activeDialog = null;
                    PersistDraftAndSync(draft, sync);
                    approvedMod = null;
                    pendingChangeNote = null;
                    pendingSyncDescription = false;
                });
            activeDialog = dialog;
            Find.WindowStack.Add(dialog);
        }

        private static void PersistDraftAndSync(string draft, bool sync)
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

        private static void ContinueUpload(ModMetaData mod)
        {
            try
            {
                MethodInfo upload = AccessTools.Method(typeof(Workshop), "Upload", new[] { typeof(WorkshopUploadable) });
                if (upload == null)
                {
                    Log.Warning("[MoonLightQoL] Workshop.Upload(WorkshopUploadable) not found; custom update log upload aborted.");
                    ResetPending();
                    return;
                }
                upload.Invoke(null, new object[] { mod });
            }
            catch (Exception ex)
            {
                Log.Warning("[MoonLightQoL] Failed to continue Workshop upload after custom update log dialog: " + ex.Message);
                ResetPending();
            }
        }

        private static void ResetPending()
        {
            approvedMod = null;
            pendingChangeNote = null;
            pendingSyncDescription = false;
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

        public static bool ConsumeSyncDescription()
        {
            if (!pendingSyncDescription)
            {
                return false;
            }
            pendingSyncDescription = false;
            return true;
        }

        public static void Reset()
        {
            dialogOpen = false;
            activeDialog = null;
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
            if (!WorkshopUpdateLogGuard.ConsumeSyncDescription())
            {
                return;
            }
            try
            {
                SteamUGC.SetItemDescription(updateHandle, hook.Description);
            }
            catch (Exception ex)
            {
                Log.Warning("[MoonLightQoL] Failed to sync About description to Workshop update: " + ex.Message);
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
