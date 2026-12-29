using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using MoonLightQoL.Storage;
using RimWorld;
using Verse;

namespace MoonLightQoL.Patches
{
    [HarmonyPatch(typeof(StorageSettingsClipboard), nameof(StorageSettingsClipboard.CopyPasteGizmosFor))]
    public static class Patch_StorageSettingsClipboard_ResetGizmo
    {
        [HarmonyPriority(Priority.Last)]
        [HarmonyPostfix]
        private static void Postfix(StorageSettings s, ref IEnumerable<Gizmo> __result)
        {
            if (s == null || MoonLightQoLMod.Settings == null || !MoonLightQoLMod.Settings.enableStorageResetGizmo)
            {
                return;
            }
            if (!StorageResetUtility.TryGetSelectedTargetsForSettings(s, out _))
            {
                return;
            }

            List<Gizmo> gizmos = __result == null ? new List<Gizmo>() : __result.ToList();
            gizmos.Add(StorageResetUtility.CreateResetCommand(s));
            __result = gizmos;
        }
    }
}
