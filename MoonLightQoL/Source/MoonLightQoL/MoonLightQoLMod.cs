using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using MoonLightQoL.ManyCats;
using MoonLightQoL.NeedOverflow;
using MoonLightQoL.Patches;
using MoonLightQoL.UiKit.Core;
using MoonLightQoL.UI;
using MoonLightQoL.YaOpt;
using RimWorld;
using UnityEngine;
using Verse;

namespace MoonLightQoL
{
    public class MoonLightQoLMod : Mod
    {
        public const string PackageId = "yintx.moonlightqol";

        public static MoonLightQoLMod Instance;
        public static MoonLightQoLSettings Settings;
        private static bool lastPseudoTranslationSetting;
        private static Texture2D settingsPanelIcon;
        private static bool settingsPanelIconLoaded;
        private bool settingsDirty;
        private float nextSettingsRetryUnscaledTime;

        public MoonLightQoLMod(ModContentPack content) : base(content)
        {
            Instance = this;
            Settings = GetSettings<MoonLightQoLSettings>();
            lastPseudoTranslationSetting = Settings.disableDevPseudoTranslation;
            ApplyUiStyleFromSettings();
            ApplyUiAnimationsFromSettings();
            ManyCatsBridge.Initialize();
            NeedOverflowBridge.Initialize();
            YaOptBridge.Initialize();
            QuitConfirmationGuard.Initialize();
            UiTooltip.RegisterOverlaySuppressor(() => Find.WindowStack != null && Find.WindowStack.IsOpen<MoonLightQoLPanel>());
            Patcher = new Harmony(PackageId);
            Patcher.PatchAll(Assembly.GetExecutingAssembly());
        }

        internal static Harmony Patcher;

        public override string SettingsCategory()
        {
            return "MoonLight QoL";
        }

        public override void DoSettingsWindowContents(Rect inRect)
        {
            UiAnim.BeginFrame();
            const float padding = 24f;
            Rect card = new Rect(inRect.x, inRect.y, inRect.width, Mathf.Min(inRect.height, 190f));
            UiWidgets.DrawCard(card, UiTheme.SurfaceContainer);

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
                OpenPanel(fromSettings: true);
            }
        }

        public void MarkSettingsDirty()
        {
            settingsDirty = true;
        }

        public void MarkSettingsDirtyDelayed(float delaySeconds)
        {
            settingsDirty = true;
            float delay = Mathf.Max(0f, delaySeconds);
            nextSettingsRetryUnscaledTime = Mathf.Max(nextSettingsRetryUnscaledTime, Time.unscaledTime + delay);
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
            if (Scribe.mode != LoadSaveMode.Inactive)
            {
                settingsDirty = true;
                nextSettingsRetryUnscaledTime = Time.unscaledTime + 1.5f;
                return;
            }
            try
            {
                WriteSettings();
                settingsDirty = false;
                nextSettingsRetryUnscaledTime = 0f;
            }
            catch (Exception ex)
            {
                settingsDirty = true;
                nextSettingsRetryUnscaledTime = Time.unscaledTime + 1.5f;
                Log.Warning("[MoonLightQoL] Failed to save mod settings; will retry later: " + ex.Message);
            }
        }

        public void SaveSettingsIfDirty()
        {
            if (settingsDirty)
            {
                SaveSettings();
            }
        }

        public void TickSettingsRetry()
        {
            if (!settingsDirty || Scribe.mode != LoadSaveMode.Inactive || LongEventHandler.AnyEventNowOrWaiting)
            {
                return;
            }
            if (Time.unscaledTime < nextSettingsRetryUnscaledTime)
            {
                return;
            }
            SaveSettings();
        }

        public static void OpenPanel(bool fromSettings = false)
        {
            if (Find.WindowStack == null)
            {
                return;
            }
            bool preferDialogLayer = fromSettings
                || Current.ProgramState == ProgramState.Entry
                || Find.WindowStack.WindowOfType<Dialog_Options>() != null
                || Find.WindowStack.WindowOfType<Page_ModsConfig>() != null;
            MoonLightQoLPanel existing = Find.WindowStack.WindowOfType<MoonLightQoLPanel>();
            if (existing != null)
            {
                existing.SetLayerForContext(preferDialogLayer);
                // 保留拖拽 / 键盘自由移动；重复点击入口时仅把已完全移出或可见面积过小的窗口拉回屏幕并置前。
                existing.EnsureReachableFromEntry();
                return;
            }
            Find.WindowStack.Add(new MoonLightQoLPanel(preferDialogLayer));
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
            UiAnim.SpeedScale = Settings != null
                ? Settings.UiAnimationSpeedScale
                : MoonLightQoLSettings.UiAnimationScaleSlow;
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
            List<Window> windows = new List<Window>(Find.WindowStack.Windows);
            for (int i = 0; i < windows.Count; i++)
            {
                windows[i]?.Notify_ResolutionChanged();
            }
        }
    }

    [StaticConstructorOnStartup]
    internal static class CompatibilityGuardBootstrap
    {
        static CompatibilityGuardBootstrap()
        {
            try
            {
                MoonLightQoL.NeedOverflow.NeedOverflowBridge.MarkStartupComplete();
                MoonLightQoL.YaOpt.YaOptBridge.MarkStartupComplete();
                Harmony harmony = MoonLightQoLMod.Patcher ?? new Harmony(MoonLightQoLMod.PackageId);
                ProjectEConstructionGuard.Install(harmony);
                ReplaceStuffFrameCacheGuard.Install(harmony);
            }
            catch (Exception ex)
            {
                Log.Warning("[MoonLightQoL] Could not install compatibility guards: " + ex.Message);
            }
        }
    }
}
