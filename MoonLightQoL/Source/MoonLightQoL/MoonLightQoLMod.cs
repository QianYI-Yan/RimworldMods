using System.Reflection;
using HarmonyLib;
using Verse;

namespace MoonLightQoL
{
    public class MoonLightQoLMod : Mod
    {
        public const string PackageId = "yintx.deepseek.moonlightqol";

        public static MoonLightQoLMod Instance;
        public static MoonLightQoLSettings Settings;

        public MoonLightQoLMod(ModContentPack content) : base(content)
        {
            Instance = this;
            Settings = GetSettings<MoonLightQoLSettings>();
            Harmony harmony = new Harmony(PackageId);
            harmony.PatchAll(Assembly.GetExecutingAssembly());
        }

        public void SaveSettings()
        {
            WriteSettings();
        }
    }
}
