using System;
using Verse;

namespace MoonLightQoL
{
    public enum UiVisualStyle
    {
        MaterialDesign3 = 0,
        Windows10Dark = 1
    }

    public class MoonLightQoLSettings : ModSettings
    {
        public bool enableStorageResetGizmo = true;
        public bool disableDevPseudoTranslation = false;
        public bool skipUploadWait = false;
        public bool forceWorkshopUpload = false;
        public bool spaceOnlyPauses = false;
        public string uiStyle = "MD3";

        public UiVisualStyle UiStyle
        {
            get
            {
                if (string.Equals(uiStyle, "Win10", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(uiStyle, "Windows10", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(uiStyle, "Windows10Dark", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(uiStyle, "Fluent", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(uiStyle, "FluentDesign", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(uiStyle, "Fluent2", StringComparison.OrdinalIgnoreCase))
                {
                    return UiVisualStyle.Windows10Dark;
                }
                return UiVisualStyle.MaterialDesign3;
            }
            set
            {
                uiStyle = value == UiVisualStyle.Windows10Dark ? "Win10" : "MD3";
            }
        }

        public override void ExposeData()
        {
            Scribe_Values.Look(ref enableStorageResetGizmo, "enableStorageResetGizmo", true);
            Scribe_Values.Look(ref disableDevPseudoTranslation, "disableDevPseudoTranslation", false);
            Scribe_Values.Look(ref skipUploadWait, "skipUploadWait", false);
            Scribe_Values.Look(ref forceWorkshopUpload, "forceWorkshopUpload", false);
            Scribe_Values.Look(ref spaceOnlyPauses, "spaceOnlyPauses", false);
            Scribe_Values.Look(ref uiStyle, "uiStyle", "MD3");
            if (string.IsNullOrEmpty(uiStyle))
            {
                uiStyle = "MD3";
            }
        }
    }
}
