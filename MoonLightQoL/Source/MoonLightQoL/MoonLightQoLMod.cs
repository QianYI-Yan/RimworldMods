using System.Reflection;
using HarmonyLib;
using MoonLightQoL.ManyCats;
using MoonLightQoL.Patches;
using MoonLightQoL.UiKit.Core;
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
            ApplyUiStyleFromSettings();
            ApplyUiAnimationsFromSettings();
            ManyCatsBridge.Initialize();
            QuitConfirmationGuard.Initialize();
            Harmony harmony = new Harmony(PackageId);
            harmony.PatchAll(Assembly.GetExecutingAssembly());
        }

        public override string SettingsCategory()
        {
            return "MoonLight QoL";
        }

        public override void DoSettingsWindowContents(Rect inRect)
        {
            const float padding = 24f;
            Rect card = new Rect(inRect.x, inRect.y, inRect.width, Mathf.Min(inRect.height, 190f));
            UiWidgets.DrawCard(card, UiTheme.SurfaceContainer, 12f);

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
            UiText.DrawLabel(
                new Rect(titleX, y, Mathf.Max(40f, width - (titleX - x)), 30f),
                "MLQ.SettingsOpenPanelTitle".Translate(),
                UiTheme.OnSurface,
                TextAnchor.MiddleLeft,
                GameFont.Medium);
            y += 36f;

            string desc = "MLQ.SettingsOpenPanelDesc".Translate();
            float descHeight = UiText.CalcCaptionHeight(desc, width);
            UiText.DrawWrappedCaption(new Rect(x, y, width, descHeight), desc);
            y += descHeight + 16f;

            Rect buttonRect = new Rect(x, y, Mathf.Min(260f, width), 38f);
            if (UiWidgets.Button(buttonRect, "MLQ.SettingsOpenPanelButton".Translate(), true, 990001))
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
            MoonLightQoLPanel existing = Find.WindowStack.WindowOfType<MoonLightQoLPanel>();
            if (existing != null)
            {
                // 保留拖拽 / 键盘自由移动；重复点击入口时仅把已完全移出或可见面积过小的窗口拉回屏幕并置前。
                existing.EnsureReachableFromEntry();
                return;
            }
            Find.WindowStack.Add(new MoonLightQoLPanel());
        }

        public static void ApplyUiStyleFromSettings()
        {
            UiStyleKind style = Settings != null && Settings.UiStyle == UiVisualStyle.Windows10Dark
                ? UiStyleKind.Win10
                : UiStyleKind.Material3;
            UiTheme.SetStyle(style);
        }

        public static void ApplyUiAnimationsFromSettings()
        {
            UiAnim.Enabled = Settings == null || Settings.enableUiAnimations;
        }

        public static UiStyleKind CurrentUiStyleKind => Settings != null && Settings.UiStyle == UiVisualStyle.Windows10Dark
            ? UiStyleKind.Win10
            : UiStyleKind.Material3;

        public static string UiStyleDisplayNameKey(UiStyleKind style)
        {
            return style == UiStyleKind.Win10 ? "MLQ.UiStyleFluent" : "MLQ.UiStyleMD3";
        }

        public static string UiStyleShortNameKey(UiStyleKind style)
        {
            return style == UiStyleKind.Win10 ? "MLQ.UiStyleFluentShort" : "MLQ.UiStyleMD3Short";
        }

        public static UiStyleKind OtherUiStyleKind(UiStyleKind style)
        {
            return style == UiStyleKind.Win10 ? UiStyleKind.Material3 : UiStyleKind.Win10;
        }

        public static void ToggleUiStyle()
        {
            if (Settings == null)
            {
                return;
            }
            Settings.UiStyle = Settings.UiStyle == UiVisualStyle.Windows10Dark
                ? UiVisualStyle.MaterialDesign3
                : UiVisualStyle.Windows10Dark;
            ApplyUiStyleFromSettings();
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
    }
}
