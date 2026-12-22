using HarmonyLib;
using MoonLightQoL.UI;
using RimWorld;
using Verse;

namespace MoonLightQoL.Patches
{
    [HarmonyPatch(typeof(PlaySettings), nameof(PlaySettings.DoPlaySettingsGlobalControls))]
    public static class Patch_PlaySettings_OpenPanelButton
    {
        [HarmonyPriority(Priority.Last)]
        [HarmonyPostfix]
        private static void Postfix(WidgetRow row, bool worldView)
        {
            if (worldView || row == null)
            {
                return;
            }

            string tooltip = "MLQ.OpenPanel".Translate() + "\n\n" + "MLQ.OpenPanelDesc".Translate();
            if (row.ButtonIcon(TexButton.OpenInspectSettings, tooltip))
            {
                if (Find.WindowStack.WindowOfType<MoonLightQoLPanel>() == null)
                {
                    Find.WindowStack.Add(new MoonLightQoLPanel());
                }
            }
        }
    }
}
