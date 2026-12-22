using HarmonyLib;
using Verse;

namespace MoonLightQoL.Patches
{
    [HarmonyPatch]
    public static class Patch_SkipUploadDelay
    {
        private static System.Reflection.MethodBase TargetMethod()
        {
            return AccessTools.PropertyGetter(typeof(Dialog_MessageBox), "InteractionDelayExpired");
        }

        private static bool Prefix(Dialog_MessageBox __instance, ref bool __result)
        {
            if (MoonLightQoLMod.Settings == null || !MoonLightQoLMod.Settings.skipUploadWait)
            {
                return true;
            }
            if (__instance.interactionDelay > 0f)
            {
                __result = true;
                return false;
            }
            return true;
        }
    }
}
