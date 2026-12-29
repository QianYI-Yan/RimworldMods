using System.Reflection;
using HarmonyLib;
using MoonLightQoL.Policies;
using RimWorld;
using Verse;

namespace MoonLightQoL.Patches
{
    [HarmonyPatch(typeof(Dialog_RenamePolicy), "NameIsValid")]
    public static class Patch_RenamePolicy_AllowParentheses
    {
        [HarmonyPostfix]
        private static void Postfix(string name, ref AcceptanceReport __result)
        {
            if (__result.Accepted || string.IsNullOrEmpty(name))
            {
                return;
            }
            string reason = __result.Reason;
            string vanillaInvalid = "InvalidName".Translate().ToString();
            if (string.IsNullOrEmpty(reason) || !string.Equals(reason, vanillaInvalid, System.StringComparison.Ordinal))
            {
                return;
            }
            if (IsAcceptablePolicyName(name))
            {
                __result = AcceptanceReport.WasAccepted;
            }
        }

        private static bool IsAcceptablePolicyName(string name)
        {
            if (string.IsNullOrWhiteSpace(name) || name.Length > PolicyRegenerator.MaxPolicyNameLength)
            {
                return false;
            }
            for (int i = 0; i < name.Length; i++)
            {
                if (char.IsControl(name[i]))
                {
                    return false;
                }
            }
            return true;
        }
    }

    [HarmonyPatch]
    public static class Patch_RenamePolicy_MaxNameLength
    {
        private static MethodBase TargetMethod()
        {
            return AccessTools.PropertyGetter(typeof(Dialog_Rename<Policy>), "MaxNameLength");
        }

        private static bool Prepare()
        {
            return TargetMethod() != null;
        }

        [HarmonyPostfix]
        private static void Postfix(object __instance, ref int __result)
        {
            if (!(__instance is Dialog_RenamePolicy))
            {
                return;
            }
            if (__result < PolicyRegenerator.MaxPolicyNameLength)
            {
                __result = PolicyRegenerator.MaxPolicyNameLength;
            }
        }
    }
}
