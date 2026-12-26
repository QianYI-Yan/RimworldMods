using System;
using Verse;

namespace MoonLightQoL
{
    public enum UiVisualStyle
    {
        MaterialDesign3 = 0,
        FluentDesign = 1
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
                if (string.Equals(uiStyle, "Fluent", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(uiStyle, "FluentDesign", StringComparison.OrdinalIgnoreCase))
                {
                    return UiVisualStyle.FluentDesign;
                }
                return UiVisualStyle.MaterialDesign3;
            }
            set
            {
                uiStyle = value == UiVisualStyle.FluentDesign ? "Fluent" : "MD3";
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
