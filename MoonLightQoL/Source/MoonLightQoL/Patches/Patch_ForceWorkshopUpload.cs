using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using RimWorld;
using Verse;

namespace MoonLightQoL.Patches
{
    public static class Patch_ForceWorkshopUpload
    {
        private static bool forceDevMode;

        [HarmonyPatch(typeof(ModMetaData), "CanToUploadToWorkshop")]
        private static class Patch_CanUpload
        {
            private static void Postfix(ModMetaData __instance, ref bool __result)
            {
                if (__result
                    || MoonLightQoLMod.Settings == null
                    || !MoonLightQoLMod.Settings.forceWorkshopUpload
                    || __instance == null
                    || __instance.Official
                    || __instance.Source != ContentSource.ModsFolder)
                {
                    return;
                }
                __result = true;
            }
        }

        [HarmonyPatch(typeof(Page_ModsConfig), "DoModInfo")]
        private static class Patch_UploadButtonDevMode
        {
            private static void Prefix()
            {
                forceDevMode = Prefs.DevMode
                    || (MoonLightQoLMod.Settings != null && MoonLightQoLMod.Settings.forceWorkshopUpload);
            }

            private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
            {
                FieldInfo forceDevModeField = typeof(Patch_ForceWorkshopUpload).GetField(
                    nameof(forceDevMode), BindingFlags.Static | BindingFlags.NonPublic);
                if (forceDevModeField == null)
                {
                    foreach (CodeInstruction instruction in instructions)
                    {
                        yield return instruction;
                    }
                    yield break;
                }
                foreach (CodeInstruction instruction in instructions)
                {
                    if (instruction.opcode == OpCodes.Call
                        && instruction.operand is MethodInfo method
                        && method.Name == "get_DevMode"
                        && method.DeclaringType == typeof(Prefs))
                    {
                        var replacement = new CodeInstruction(OpCodes.Ldsfld, forceDevModeField);
                        replacement.labels.AddRange(instruction.labels);
                        replacement.blocks.AddRange(instruction.blocks);
                        yield return replacement;
                    }
                    else
                    {
                        yield return instruction;
                    }
                }
            }
        }
    }
}
