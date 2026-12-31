using System.Collections.Generic;
using HarmonyLib;
using MoonLightQoL.UiKit.Core;
using RimWorld;
using UnityEngine;
using Verse;

namespace MoonLightQoL.Patches
{
    [HarmonyPatch(typeof(UIRoot), nameof(UIRoot.UIRootOnGUI))]
    public static class Patch_UIRoot_BeginTooltipOverlay
    {
        private static void Prefix()
        {
            UiTooltip.BeginOverlayFrame();
        }
    }

    [HarmonyPatch(typeof(UIRoot_Play), nameof(UIRoot_Play.UIRootOnGUI))]
    public static class Patch_UIRootPlay_EndTooltipOverlay
    {
        [HarmonyPriority(Priority.Last)]
        private static void Postfix()
        {
            Rect bounds = new Rect(0f, 0f, Verse.UI.screenWidth, Verse.UI.screenHeight);
            UiTooltip.EndOverlayFrame(bounds, UiTooltipOverlayGuard.ShouldSuppress());
        }
    }

    [HarmonyPatch(typeof(UIRoot_Entry), nameof(UIRoot_Entry.UIRootOnGUI))]
    public static class Patch_UIRootEntry_EndTooltipOverlay
    {
        [HarmonyPriority(Priority.Last)]
        private static void Postfix()
        {
            Rect bounds = new Rect(0f, 0f, Verse.UI.screenWidth, Verse.UI.screenHeight);
            UiTooltip.EndOverlayFrame(bounds, UiTooltipOverlayGuard.ShouldSuppress());
        }
    }

    internal static class UiTooltipOverlayGuard
    {
        public static bool ShouldSuppress()
        {
            if (UiTooltip.IsOverlaySuppressed())
            {
                return true;
            }
            if (Find.UIRoot != null && Find.UIRoot.screenshotMode != null && Find.UIRoot.screenshotMode.FiltersCurrentEvent)
            {
                return true;
            }
            WindowStack stack = Find.WindowStack;
            if (stack == null)
            {
                return true;
            }
            IList<Window> windows = stack.Windows;
            for (int i = 0; i < windows.Count; i++)
            {
                Window window = windows[i];
                if (window == null || window is ImmediateWindow)
                {
                    continue;
                }
                if (window.layer == WindowLayer.Dialog || window.layer == WindowLayer.Super)
                {
                    return true;
                }
                if (window.layer == WindowLayer.GameUI && !(window is MainTabWindow_Inspect))
                {
                    return true;
                }
            }
            return false;
        }
    }
}
