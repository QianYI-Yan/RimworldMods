using System;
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
        [HarmonyPostfix]
        private static void Postfix(string fileName)
        {
            PolicySnapshotWorkflow.NotifySaveWritten(fileName);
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
