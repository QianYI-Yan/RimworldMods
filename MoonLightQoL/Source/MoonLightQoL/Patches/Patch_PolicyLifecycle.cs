using System;
using System.IO;
using HarmonyLib;
using MoonLightQoL.Policies;
using RimWorld;
using Verse;

namespace MoonLightQoL.Patches
{
    [HarmonyPatch(typeof(Game), nameof(Game.InitNewGame))]
    public static class Patch_Game_InitNewGame_BeginPolicyCapture
    {
        [HarmonyPriority(Priority.First)]
        [HarmonyPrefix]
        private static void Prefix()
        {
            PolicySnapshotWorkflow.NotifyNewGameStarted();
            PolicyRegenerator.BeginNewGameCapture();
        }

        private static Exception Finalizer(Exception __exception)
        {
            if (__exception != null)
            {
                PolicyRegenerator.AbortNewGameCapture();
                PolicySnapshotWorkflow.NotifyNewGameInitFailed(__exception);
            }
            return __exception;
        }
    }

    [HarmonyPatch(typeof(GameComponentUtility), nameof(GameComponentUtility.StartedNewGame))]
    public static class Patch_GameComponentUtility_StartedNewGame_CompletePolicyCapture
    {
        [HarmonyPriority(Priority.Last)]
        [HarmonyPostfix]
        private static void Postfix()
        {
            PolicyRegenerator.CompleteNewGameCapture();
        }
    }

    [HarmonyPatch(typeof(OutfitDatabase), nameof(OutfitDatabase.MakeNewOutfit))]
    public static class Patch_OutfitDatabase_MakeNewOutfit_TrackPolicy
    {
        [HarmonyPostfix]
        private static void Postfix(ApparelPolicy __result)
        {
            PolicyRegenerator.NotifyPolicyCreated(__result);
        }
    }

    [HarmonyPatch(typeof(FoodRestrictionDatabase), nameof(FoodRestrictionDatabase.MakeNewFoodRestriction))]
    public static class Patch_FoodRestrictionDatabase_MakeNewFoodRestriction_TrackPolicy
    {
        [HarmonyPostfix]
        private static void Postfix(FoodPolicy __result)
        {
            PolicyRegenerator.NotifyPolicyCreated(__result);
        }
    }

    [HarmonyPatch(typeof(DrugPolicyDatabase), nameof(DrugPolicyDatabase.MakeNewDrugPolicy))]
    public static class Patch_DrugPolicyDatabase_MakeNewDrugPolicy_TrackPolicy
    {
        [HarmonyPostfix]
        private static void Postfix(DrugPolicy __result)
        {
            PolicyRegenerator.NotifyPolicyCreated(__result);
        }
    }

    [HarmonyPatch(typeof(ReadingPolicyDatabase), nameof(ReadingPolicyDatabase.MakeNewReadingPolicy))]
    public static class Patch_ReadingPolicyDatabase_MakeNewReadingPolicy_TrackPolicy
    {
        [HarmonyPostfix]
        private static void Postfix(ReadingPolicy __result)
        {
            PolicyRegenerator.NotifyPolicyCreated(__result);
        }
    }

    [HarmonyPatch(typeof(SavedGameLoaderNow), nameof(SavedGameLoaderNow.LoadGameFromSaveFileNow))]
    public static class Patch_SavedGameLoaderNow_TrackLoadedSave
    {
        [HarmonyPrefix]
        private static void Prefix(string fileName)
        {
            PolicySnapshotWorkflow.NotifySaveLoaded(fileName);
        }
    }

    [HarmonyPatch(typeof(GameDataSaveLoader), nameof(GameDataSaveLoader.SaveGame))]
    public static class Patch_GameDataSaveLoader_TrackSavedFile
    {
        private sealed class SaveFileProbe
        {
            public bool Exists;
            public long Length;
            public long LastWriteUtcTicks;
        }

        [HarmonyPrefix]
        private static void Prefix(string fileName, out SaveFileProbe __state)
        {
            if (string.IsNullOrEmpty(fileName))
            {
                __state = null;
                return;
            }
            if (IsAutosave(fileName))
            {
                __state = null;
                return;
            }
            __state = Capture(fileName);
        }

        [HarmonyPostfix]
        private static void Postfix(string fileName, SaveFileProbe __state)
        {
            if (string.IsNullOrEmpty(fileName))
            {
                return;
            }
            if (IsAutosave(fileName))
            {
                return;
            }
            // GameDataSaveLoader.SaveGame 内部会捕获写盘异常并正常返回，
            // 仅目标文件存在无法区分本次写入成功与旧文件残留；用写前签名确认本次确实落盘更新。
            if (!IsConfirmedWritten(fileName, __state))
            {
                Log.Warning("[MoonLightQoL] Save of '" + fileName + "' could not be confirmed on disk; keeping previous active save target for auto policy capture.");
                return;
            }
            PolicySnapshotWorkflow.NotifySaveWritten(fileName);
        }

        private static bool IsAutosave(string fileName)
        {
            return !string.IsNullOrEmpty(fileName)
                && fileName.StartsWith("Autosave-", StringComparison.OrdinalIgnoreCase);
        }

        private static SaveFileProbe Capture(string fileName)
        {
            SaveFileProbe probe = new SaveFileProbe();
            if (string.IsNullOrEmpty(fileName))
            {
                return probe;
            }
            try
            {
                string path = GenFilePaths.FilePathForSavedGame(fileName);
                if (File.Exists(path))
                {
                    FileInfo info = new FileInfo(path);
                    probe.Exists = true;
                    probe.Length = info.Length;
                    probe.LastWriteUtcTicks = info.LastWriteTimeUtc.Ticks;
                }
            }
            catch
            {
                // 无法读取写前签名时按“未确认”处理，避免使用不可信的目标存档。
            }
            return probe;
        }

        private static bool IsConfirmedWritten(string fileName, SaveFileProbe before)
        {
            try
            {
                string path = GenFilePaths.FilePathForSavedGame(fileName);
                if (!File.Exists(path))
                {
                    return false;
                }
                FileInfo info = new FileInfo(path);
                if (info.Length <= 0)
                {
                    return false;
                }
                if (before == null || !before.Exists)
                {
                    return true;
                }
                return info.LastWriteTimeUtc.Ticks != before.LastWriteUtcTicks || info.Length != before.Length;
            }
            catch
            {
                return false;
            }
        }
    }

    [HarmonyPatch(typeof(GameComponentUtility), nameof(GameComponentUtility.LoadedGame))]
    public static class Patch_GameComponentUtility_LoadedGame_ApplySnapshot
    {
        [HarmonyPriority(Priority.Last)]
        [HarmonyPostfix]
        private static void Postfix()
        {
            PolicySnapshotWorkflow.OnGameLoaded();
        }
    }

    [HarmonyPatch(typeof(GenScene), nameof(GenScene.GoToMainMenu))]
    public static class Patch_GenScene_GoToMainMenu_ResetPolicyWorkflow
    {
        [HarmonyPrefix]
        private static void Prefix()
        {
            PolicySnapshotWorkflow.NotifyMainMenu();
        }
    }

    [HarmonyPatch(typeof(Root), nameof(Root.Update))]
    public static class Patch_Root_Update_TickPolicyWorkflow
    {
        [HarmonyPriority(Priority.Last)]
        [HarmonyPostfix]
        private static void Postfix()
        {
            PolicySnapshotWorkflow.OnRootUpdate();
        }
    }
}
