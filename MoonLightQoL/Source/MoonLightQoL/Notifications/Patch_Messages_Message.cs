using System;
using HarmonyLib;
using Verse;

namespace MoonLightQoL.Notifications
{
    [HarmonyPatch(typeof(Messages), nameof(Messages.Message), new[] { typeof(Message), typeof(bool) })]
    public static class Patch_Messages_Message
    {
        public static void Postfix(Message msg)
        {
            if (!Messages.IsLive(msg))
            {
                return;
            }
            NotificationCenter.CaptureMessage(msg);
        }
    }
}
