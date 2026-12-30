using HarmonyLib;
using MoonLightQoL.Notifications;
using MoonLightQoL.Policies;
using MoonLightQoL.Storage;
using Verse;

namespace MoonLightQoL.Patches
{
    [HarmonyPatch(typeof(Game), nameof(Game.Dispose))]
    public static class Patch_Game_Dispose_ClearCache
    {
        [HarmonyPostfix]
        private static void Postfix()
        {
            StorageResetUtility.ClearGameState();
            PolicyRegenerator.ClearBaselineState();
            NotificationCenter.CancelPending();
            QuitConfirmationGuard.Reset();
            MoonLightQoL.ManyCats.ManyCatsBridge.FlushPendingSaves(force: true);
            MoonLightQoL.NeedOverflow.NeedOverflowBridge.FlushPendingSaves(force: true);
            MoonLightQoLMod.Instance?.SaveSettingsIfDirty();
            MoonLightQoL.SleepQoL.SleepQoLManager.ClearRuntime();
            WorkshopUpdateLogGuard.Reset();
        }
    }
}
