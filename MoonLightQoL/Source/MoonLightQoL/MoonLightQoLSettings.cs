using Verse;

namespace MoonLightQoL
{
    public class MoonLightQoLSettings : ModSettings
    {
        public bool enableStorageResetGizmo = true;
        public bool disableDevPseudoTranslation = false;
        public bool skipUploadWait = false;
        public bool forceWorkshopUpload = false;
        public bool spaceOnlyPauses = false;

        public override void ExposeData()
        {
            Scribe_Values.Look(ref enableStorageResetGizmo, "enableStorageResetGizmo", true);
            Scribe_Values.Look(ref disableDevPseudoTranslation, "disableDevPseudoTranslation", false);
            Scribe_Values.Look(ref skipUploadWait, "skipUploadWait", false);
            Scribe_Values.Look(ref forceWorkshopUpload, "forceWorkshopUpload", false);
            Scribe_Values.Look(ref spaceOnlyPauses, "spaceOnlyPauses", false);
        }
    }
}
