using HarmonyLib;
using Verse;

namespace MoonLightQoL.Patches
{
    [HarmonyPatch]
    public static class Patch_DisablePseudoTranslation
    {
        private static System.Reflection.MethodBase TargetMethod()
        {
            return AccessTools.Method(typeof(Translator), "PseudoTranslated");
        }

        private static bool Prepare()
        {
            return TargetMethod() != null;
        }

        private static bool Prefix(ref string __result, string original)
        {
            if (MoonLightQoLMod.Settings == null || !MoonLightQoLMod.Settings.disableDevPseudoTranslation)
            {
                return true;
            }
            __result = original;
            return false;
        }
    }
}
