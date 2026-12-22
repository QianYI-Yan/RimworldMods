using HarmonyLib;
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
            StorageResetUtility.ClearCache();
        }
    }
}
