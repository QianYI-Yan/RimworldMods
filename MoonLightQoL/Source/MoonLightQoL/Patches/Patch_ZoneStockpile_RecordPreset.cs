using System.Reflection;
using HarmonyLib;
using MoonLightQoL.Storage;
using RimWorld;
using Verse;

namespace MoonLightQoL.Patches
{
    [HarmonyPatch]
    public static class Patch_ZoneStockpile_RecordPreset
    {
        private static MethodBase TargetMethod()
        {
            return AccessTools.Constructor(typeof(Zone_Stockpile), new[] { typeof(StorageSettingsPreset), typeof(ZoneManager) });
        }

        private static bool Prepare()
        {
            return TargetMethod() != null;
        }

        [HarmonyPostfix]
        private static void Postfix(Zone_Stockpile __instance, StorageSettingsPreset preset)
        {
            StorageResetUtility.RecordZonePreset(__instance, preset);
        }
    }
}
