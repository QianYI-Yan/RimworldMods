using System;
using HarmonyLib;
using Verse;

namespace MoonLightQoL.Notifications
{
    [HarmonyPatch(typeof(LetterStack), nameof(LetterStack.ReceiveLetter), new[] { typeof(Letter), typeof(string), typeof(int), typeof(bool) })]
    public static class Patch_LetterStack_ReceiveLetter
    {
        public static void Postfix(Letter let, int delayTicks)
        {
            if (let == null || delayTicks > 0 || !let.CanShowInLetterStack)
            {
                return;
            }
            LetterStack stack = Find.LetterStack;
            if (stack == null || stack.LettersListForReading == null || !stack.LettersListForReading.Contains(let))
            {
                return;
            }
            NotificationCenter.CaptureLetter(let);
        }
    }
}
