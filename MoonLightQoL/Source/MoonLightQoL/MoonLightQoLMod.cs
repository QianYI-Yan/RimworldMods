using System.Reflection;
using HarmonyLib;
using MoonLightQoL.ManyCats;
using MoonLightQoL.Theme;
using MoonLightQoL.UI;
using RimWorld;
using UnityEngine;
using Verse;

namespace MoonLightQoL
{
    public class MoonLightQoLMod : Mod
    {
        public const string PackageId = "yintx.deepseek.moonlightqol";

        public static MoonLightQoLMod Instance;
        public static MoonLightQoLSettings Settings;
        private static bool lastPseudoTranslationSetting;
        private static Texture2D settingsPanelIcon;
        private static bool settingsPanelIconLoaded;
        private bool settingsDirty;

        public MoonLightQoLMod(ModContentPack content) : base(content)
        {
            Instance = this;
            Settings = GetSettings<MoonLightQoLSettings>();
            lastPseudoTranslationSetting = Settings.disableDevPseudoTranslation;
            ManyCatsBridge.Initialize();
            Harmony harmony = new Harmony(PackageId);
            harmony.PatchAll(Assembly.GetExecutingAssembly());
            Patch_ManyCats_ChunkStackBypass.Install(harmony);
        }

        public override string SettingsCategory()
        {
            return "MoonLight QoL";
        }

        public override void DoSettingsWindowContents(Rect inRect)
        {
            const float padding = 24f;
            Rect card = new Rect(inRect.x, inRect.y, inRect.width, Mathf.Min(inRect.height, 190f));
            MD3Widgets.DrawCard(card, MD3Theme.SurfaceContainer, 12f);

            float x = card.x + padding;
            float width = Mathf.Max(80f, card.width - padding * 2f);
            float y = card.y + padding;

            Texture2D icon = ResolveSettingsPanelIcon();
            float titleX = x;
            if (icon != null)
            {
                Rect iconRect = new Rect(x, y + 1f, 28f, 28f);
                Color oldColor = GUI.color;
                GUI.color = Color.white;
                GUI.DrawTexture(iconRect, icon, ScaleMode.ScaleToFit, true);
                GUI.color = oldColor;
                titleX += 36f;
            }
            DrawText(
                new Rect(titleX, y, Mathf.Max(40f, width - (titleX - x)), 30f),
                "MLQ.SettingsOpenPanelTitle".Translate(),
                MD3Theme.OnSurface,
                GameFont.Medium);
            y += 36f;

            string desc = "MLQ.SettingsOpenPanelDesc".Translate();
            float descHeight = Text.CalcHeight(desc, width);
            DrawWrappedText(new Rect(x, y, width, descHeight), desc, MD3Theme.OnSurfaceVariant);
            y += descHeight + 16f;

            Rect buttonRect = new Rect(x, y, Mathf.Min(260f, width), 38f);
            if (MD3Widgets.MD3Button(buttonRect, "MLQ.SettingsOpenPanelButton".Translate(), true, 990001))
            {
                Dialog_ModSettings dialog = Find.WindowStack?.WindowOfType<Dialog_ModSettings>();
                if (dialog != null)
                {
                    Find.WindowStack.TryRemove(dialog, false);
                }
                OpenPanel();
            }
        }

        public void MarkSettingsDirty()
        {
            settingsDirty = true;
        }

        private static Texture2D ResolveSettingsPanelIcon()
        {
            if (!settingsPanelIconLoaded)
            {
                settingsPanelIconLoaded = true;
                settingsPanelIcon = ContentFinder<Texture2D>.Get("UI/Commands/MLQ_OpenPanelIcon", false);
            }
            return settingsPanelIcon;
        }

        public void SaveSettings()
        {
            WriteSettings();
            settingsDirty = false;
        }

        public void SaveSettingsIfDirty()
        {
            if (settingsDirty)
            {
                SaveSettings();
            }
        }

        public static void OpenPanel()
        {
            if (Find.WindowStack == null)
            {
                return;
            }
            if (Find.WindowStack.WindowOfType<MoonLightQoLPanel>() == null)
            {
                Find.WindowStack.Add(new MoonLightQoLPanel());
            }
        }

        public static void ToggleUiStyle()
        {
            if (Settings == null)
            {
                return;
            }
            Settings.UiStyle = Settings.UiStyle == UiVisualStyle.FluentDesign
                ? UiVisualStyle.MaterialDesign3
                : UiVisualStyle.FluentDesign;
            if (Instance != null)
            {
                Instance.MarkSettingsDirty();
                Instance.SaveSettings();
            }
        }

        public static void NotifyPseudoTranslationSettingChangedIfNeeded()
        {
            if (Settings == null)
            {
                return;
            }
            bool current = Settings.disableDevPseudoTranslation;
            if (current == lastPseudoTranslationSetting)
            {
                return;
            }
            lastPseudoTranslationSetting = current;
            if (Find.WindowStack == null)
            {
                return;
            }
            foreach (Window window in Find.WindowStack.Windows)
            {
                window?.Notify_ResolutionChanged();
            }
        }

        private static void DrawText(Rect rect, string text, Color color, GameFont font)
        {
            Color oldColor = GUI.color;
            GameFont oldFont = Text.Font;
            TextAnchor oldAnchor = Text.Anchor;
            bool oldWrap = Text.WordWrap;
            GUI.color = color;
            Text.Font = font;
            Text.Anchor = TextAnchor.MiddleLeft;
            Text.WordWrap = false;
            Widgets.Label(rect, text);
            GUI.color = oldColor;
            Text.Font = oldFont;
            Text.Anchor = oldAnchor;
            Text.WordWrap = oldWrap;
        }

        private static void DrawWrappedText(Rect rect, string text, Color color)
        {
            Color oldColor = GUI.color;
            GameFont oldFont = Text.Font;
            TextAnchor oldAnchor = Text.Anchor;
            bool oldWrap = Text.WordWrap;
            GUI.color = color;
            Text.Font = GameFont.Small;
            Text.Anchor = TextAnchor.UpperLeft;
            Text.WordWrap = true;
            Widgets.Label(rect, text);
            GUI.color = oldColor;
            Text.Font = oldFont;
            Text.Anchor = oldAnchor;
            Text.WordWrap = oldWrap;
        }
    }
}
