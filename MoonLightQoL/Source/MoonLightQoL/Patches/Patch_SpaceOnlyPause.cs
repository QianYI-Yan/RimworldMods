using HarmonyLib;
using RimWorld;
using Verse;

namespace MoonLightQoL.Patches
{
    [HarmonyPatch]
    public static class Patch_SpaceOnlyPause
    {
        private static System.Reflection.MethodBase TargetMethod()
        {
            return AccessTools.Method(typeof(TickManager), "TogglePaused");
        }

        private static bool Prepare()
        {
            return TargetMethod() != null;
        }

        private static bool Prefix(TickManager __instance)
        {
            if (MoonLightQoLMod.Settings == null || !MoonLightQoLMod.Settings.spaceOnlyPauses)
            {
                return true;
            }
            if (__instance.Paused
                && UnityEngine.Event.current != null
                && UnityEngine.Event.current.type == UnityEngine.EventType.KeyDown
                && KeyBindingDefOf.TogglePause.KeyDownEvent)
            {
                return false;
            }
            return true;
        }
    }
}
