using Verse;

namespace MoonLightQoL
{
    public class MoonLightQoLSettings : ModSettings
    {
        public bool enableStorageResetGizmo = true;

        public override void ExposeData()
        {
            Scribe_Values.Look(ref enableStorageResetGizmo, "enableStorageResetGizmo", true);
        }
    }
}
