using System;
using HarmonyLib;
using RimWorld;
using Verse;

namespace MoonLightQoL.Patches
{
    [HarmonyPatch]
    public static class Patch_SkipUploadDelay
    {
        private static object cachedLanguage;
        private static string cachedConfirmAuthorRaw;

        private static System.Reflection.MethodBase TargetMethod()
        {
            return AccessTools.PropertyGetter(typeof(Dialog_MessageBox), "InteractionDelayExpired");
        }

        private static bool Prepare()
        {
            return TargetMethod() != null;
        }

        private static string GetConfirmContentAuthorRaw()
        {
            object activeLang = LanguageDatabase.activeLanguage;
            if (!ReferenceEquals(cachedLanguage, activeLang) || cachedConfirmAuthorRaw == null)
            {
                cachedLanguage = activeLang;
                try
                {
                    cachedConfirmAuthorRaw = "ConfirmContentAuthor".Translate().RawText ?? string.Empty;
                }
                catch
                {
                    cachedConfirmAuthorRaw = string.Empty;
                }
            }
            return cachedConfirmAuthorRaw;
        }

        private static bool Prefix(Dialog_MessageBox __instance, ref bool __result)
        {
            if (MoonLightQoLMod.Settings == null || !MoonLightQoLMod.Settings.skipUploadWait)
            {
                return true;
            }
            if (__instance == null || __instance.interactionDelay <= 0f)
            {
                return true;
            }
            if (__instance is Dialog_ConfirmModUpload)
            {
                __result = true;
                return false;
            }
            // RimWorld 1.7 的 6 秒倒计时位于第二层普通 Dialog_MessageBox（ConfirmContentAuthor）。
            string expectedRaw = GetConfirmContentAuthorRaw();
            if (__instance.buttonADestructive
                && !string.IsNullOrEmpty(expectedRaw)
                && __instance.text != null
                && string.Equals(__instance.text.RawText, expectedRaw, StringComparison.Ordinal))
            {
                __result = true;
                return false;
            }
            return true;
        }
    }
}
