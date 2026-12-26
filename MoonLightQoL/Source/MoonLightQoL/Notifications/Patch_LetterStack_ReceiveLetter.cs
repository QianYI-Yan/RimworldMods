using System;
using HarmonyLib;
using Verse;

namespace MoonLightQoL.Notifications
{
    [HarmonyPatch(typeof(LetterStack), nameof(LetterStack.ReceiveLetter), new[] { typeof(Letter), typeof(string), typeof(int), typeof(bool) })]
    public static class Patch_LetterStack_ReceiveLetter
    {
        public static void Postfix(Letter let)
        {
            NotificationCenter.CaptureLetter(let);
        }
    }
}
