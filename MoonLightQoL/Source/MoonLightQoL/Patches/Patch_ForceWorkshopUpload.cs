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

            private static bool transpilerWarnedZero;

            private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
            {
                FieldInfo forceDevModeField = typeof(Patch_ForceWorkshopUpload).GetField(
                    nameof(forceDevMode), BindingFlags.Static | BindingFlags.NonPublic);
                List<CodeInstruction> list = new List<CodeInstruction>(instructions);
                if (forceDevModeField == null)
                {
                    for (int i = 0; i < list.Count; i++)
                    {
                        yield return list[i];
                    }
                    yield break;
                }
                int replaced = 0;
                for (int i = 0; i < list.Count; i++)
                {
                    CodeInstruction instruction = list[i];
                    if (instruction.opcode == OpCodes.Call
                        && instruction.operand is MethodInfo method
                        && method.Name == "get_DevMode"
                        && method.DeclaringType == typeof(Prefs)
                        && NextIsSteamManagerInitialized(list, i))
                    {
                        var replacement = new CodeInstruction(OpCodes.Ldsfld, forceDevModeField);
                        replacement.labels.AddRange(instruction.labels);
                        replacement.blocks.AddRange(instruction.blocks);
                        yield return replacement;
                        replaced++;
                    }
                    else
                    {
                        yield return instruction;
                    }
                }
                if (replaced == 0 && !transpilerWarnedZero)
                {
                    transpilerWarnedZero = true;
                    Verse.Log.Warning("[MoonLightQoL] Patch_ForceWorkshopUpload: no Prefs.DevMode upload-button branch matched in Page_ModsConfig.DoModInfo.");
                }
            }

            private static bool NextIsSteamManagerInitialized(List<CodeInstruction> list, int index)
            {
                int inspected = 0;
                for (int i = index + 1; i < list.Count && inspected < 6; i++, inspected++)
                {
                    CodeInstruction instruction = list[i];
                    if (instruction.opcode == OpCodes.Nop)
                    {
                        continue;
                    }
                    if (instruction.opcode == OpCodes.Call
                        && instruction.operand is MethodInfo next
                        && next.Name == "get_Initialized"
                        && next.DeclaringType?.FullName == "Verse.Steam.SteamManager")
                    {
                        return true;
                    }
                    if (instruction.opcode == OpCodes.Call || instruction.opcode == OpCodes.Callvirt)
                    {
                        return false;
                    }
                }
                return false;
            }
        }
    }
}
