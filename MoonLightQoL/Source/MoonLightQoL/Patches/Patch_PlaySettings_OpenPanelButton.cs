using HarmonyLib;
using MoonLightQoL.UI;
using RimWorld;
using UnityEngine;
using Verse;

namespace MoonLightQoL.Patches
{
    [HarmonyPatch(typeof(PlaySettings), nameof(PlaySettings.DoPlaySettingsGlobalControls))]
    public static class Patch_PlaySettings_OpenPanelButton
    {
        private const string PanelIconPath = "UI/Commands/MLQ_OpenPanelIcon";
        private static Texture2D panelIcon;
        private static bool panelIconLoaded;

        [HarmonyPriority(Priority.Last)]
        [HarmonyPostfix]
        private static void Postfix(WidgetRow row, bool worldView)
        {
            if (worldView || row == null)
            {
                return;
            }

            string tooltip = "MLQ.OpenPanel".Translate() + "\n\n" + "MLQ.OpenPanelDesc".Translate();
            Texture2D icon = ResolvePanelIcon();
            bool clicked = icon != null
                ? row.ButtonIcon(icon, tooltip)
                : row.ButtonIcon(TexButton.OpenInspectSettings, tooltip);
            if (clicked)
            {
                MoonLightQoLMod.OpenPanel();
            }
        }

        private static Texture2D ResolvePanelIcon()
        {
            if (!panelIconLoaded)
            {
                panelIconLoaded = true;
                panelIcon = ContentFinder<Texture2D>.Get(PanelIconPath, false);
            }
            return panelIcon;
        }
    }
}
