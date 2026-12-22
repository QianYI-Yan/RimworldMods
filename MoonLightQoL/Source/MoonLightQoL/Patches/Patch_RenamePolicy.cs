using System.Reflection;
using System.Text.RegularExpressions;
using HarmonyLib;
using RimWorld;
using Verse;

namespace MoonLightQoL.Patches
{
    [HarmonyPatch(typeof(Dialog_RenamePolicy), "NameIsValid")]
    public static class Patch_RenamePolicy_AllowParentheses
    {
        private static readonly Regex ExtendedNameRegex = new Regex(@"^[\p{L}0-9 '()\-（）]*$");

        [HarmonyPostfix]
        private static void Postfix(string name, ref AcceptanceReport __result)
        {
            if (__result.Accepted || string.IsNullOrEmpty(name))
            {
                return;
            }
            if (ExtendedNameRegex.IsMatch(name))
            {
                __result = AcceptanceReport.WasAccepted;
            }
        }
    }

    [HarmonyPatch]
    public static class Patch_RenamePolicy_MaxNameLength
    {
        private static MethodBase TargetMethod()
        {
            return AccessTools.PropertyGetter(typeof(Dialog_Rename<Policy>), "MaxNameLength");
        }

        [HarmonyPostfix]
        private static void Postfix(ref int __result)
        {
            if (__result < 64)
            {
                __result = 64;
            }
        }
    }
}
