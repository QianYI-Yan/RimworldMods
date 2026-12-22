using System;
using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.Sound;

namespace MoonLightQoL.Storage
{
    public sealed class StorageResetTarget
    {
        public Thing Thing;
        public Zone Zone;
        public IStoreSettingsParent Parent;
        public StorageSettings Settings;
        public ThingDef BuildDef;
        public ThingDef SettingsDef;

        public string DebugLabel
        {
            get
            {
                if (Zone != null)
                {
                    return string.IsNullOrEmpty(Zone.label) ? Zone.ToString() : Zone.label;
                }
                return Thing != null ? Thing.ToString() : "storage target";
            }
        }
    }

    [StaticConstructorOnStartup]
    public static class StorageResetUtility
    {
        private const int ResetCommandGroupKey = 0x4D4C5101;
        private static readonly List<StorageResetTarget> cachedTargets = new List<StorageResetTarget>();
        private static readonly List<object> cachedSelectionRefs = new List<object>();
        private static readonly HashSet<StorageSettings> cachedTargetSettings = new HashSet<StorageSettings>();
        private static int cachedTargetFrame = -1;
        private static Texture2D commandIcon;

        public static Texture2D CommandIcon
        {
            get
            {
                if (commandIcon == null)
                {
                    commandIcon = ContentFinder<Texture2D>.Get("UI/Commands/MLQ_InitStorageSettings", true);
                    if (commandIcon == null)
                    {
                        commandIcon = ContentFinder<Texture2D>.Get("UI/Commands/PasteSettings", true);
                    }
                }
                return commandIcon;
            }
        }

        public static void ClearCache()
        {
            cachedTargets.Clear();
            cachedTargetSettings.Clear();
            cachedSelectionRefs.Clear();
            cachedTargetFrame = -1;
        }

        public static List<StorageResetTarget> GetSelectedTargets()
        {
            List<object> selected = Find.Selector?.SelectedObjects;
            if (selected == null || selected.Count == 0)
            {
                ClearCache();
                cachedTargetFrame = Time.frameCount;
                return cachedTargets;
            }
            if (cachedTargetFrame == Time.frameCount && SelectionMatches(selected))
            {
                return cachedTargets;
            }

            ClearCache();
            cachedTargetFrame = Time.frameCount;
            for (int i = 0; i < selected.Count; i++)
            {
                cachedSelectionRefs.Add(selected[i]);
            }
            for (int i = 0; i < selected.Count; i++)
            {
                try
                {
                    CollectTargets(selected[i], cachedTargets);
                }
                catch (Exception ex)
                {
                    Log.ErrorOnce("[MoonLightQoL] Failed to inspect selected storage target: " + ex, 791234501 + i);
                }
            }
            return cachedTargets;
        }

        private static bool SelectionMatches(List<object> selected)
        {
            if (cachedSelectionRefs.Count != selected.Count)
            {
                return false;
            }
            for (int i = 0; i < selected.Count; i++)
            {
                if (!ReferenceEquals(cachedSelectionRefs[i], selected[i]))
                {
                    return false;
                }
            }
            return true;
        }

        public static bool TryGetSelectedTargetsForSettings(StorageSettings settings, out List<StorageResetTarget> targets)
        {
            targets = GetSelectedTargets();
            return settings != null && cachedTargetSettings.Contains(settings);
        }

        public static int ResetTargets(List<StorageResetTarget> targets)
        {
            if (targets == null || targets.Count == 0)
            {
                return 0;
            }
            HashSet<StorageSettings> processed = new HashSet<StorageSettings>();
            int count = 0;
            for (int i = 0; i < targets.Count; i++)
            {
                StorageResetTarget target = targets[i];
                if (target == null || target.Settings == null || !processed.Add(target.Settings))
                {
                    continue;
                }
                try
                {
                    ApplyDefault(target);
                    count++;
                }
                catch (Exception ex)
                {
                    Log.Error("[MoonLightQoL] Failed to reset storage settings for " + target.DebugLabel + ": " + ex);
                }
            }
            return count;
        }

        public static void ApplyDefault(StorageResetTarget target)
        {
            if (target == null || target.Settings == null)
            {
                return;
            }
            if (target.Zone != null)
            {
                ApplyZoneDefault(target.Zone, target.Settings);
                return;
            }

            StorageSettings defaults = target.SettingsDef?.building?.defaultStorageSettings
                ?? target.BuildDef?.building?.defaultStorageSettings;
            if (HasAllowedItems(defaults))
            {
                target.Settings.CopyFrom(defaults);
                return;
            }

            // 部分储物 Mod 的 defaultStorageSettings 是空筛选（建造后默认全禁用）。
            // 此时回退到建筑的有效固定筛选（fixedStorageSettings / 父级设置 / 全部可储存物），
            // 让“初始化储存设定”恢复为可用状态而不是全禁用。
            StorageSettings parentSettings = null;
            try
            {
                parentSettings = target.Parent?.GetParentStoreSettings();
            }
            catch (Exception ex)
            {
                Log.Warning("[MoonLightQoL] Failed to read parent storage settings for " + target.DebugLabel + ": " + ex.Message);
            }

            StorageSettings fallback = HasAllowedItems(parentSettings) ? parentSettings : null;
            if (fallback == null)
            {
                StorageSettings fixedSettings = target.SettingsDef?.building?.fixedStorageSettings
                    ?? target.BuildDef?.building?.fixedStorageSettings;
                if (HasAllowedItems(fixedSettings))
                {
                    fallback = fixedSettings;
                }
            }
            if (fallback == null)
            {
                StorageSettings everStorable = StorageSettings.EverStorableFixedSettings();
                if (HasAllowedItems(everStorable))
                {
                    fallback = everStorable;
                }
            }

            StorageSettings pristine = new StorageSettings();
            if (fallback != null)
            {
                pristine.CopyFrom(fallback);
            }
            if (defaults != null)
            {
                pristine.Priority = defaults.Priority;
            }
            else if (parentSettings != null)
            {
                pristine.Priority = parentSettings.Priority;
            }
            target.Settings.CopyFrom(pristine);
        }

        private static bool HasAllowedItems(StorageSettings settings)
        {
            try
            {
                return settings?.filter != null && settings.filter.AllowedDefCount > 0;
            }
            catch
            {
                return false;
            }
        }

        private static void ApplyZoneDefault(Zone zone, StorageSettings targetSettings)
        {
            StorageSettings pristine = new StorageSettings();
            pristine.SetFromPreset(InferZonePreset(zone));
            targetSettings.CopyFrom(pristine);
        }

        private static StorageSettingsPreset InferZonePreset(Zone zone)
        {
            string label = zone?.label;
            if (!string.IsNullOrEmpty(label))
            {
                string corpseName = StorageSettingsPreset.CorpseStockpile.PresetName();
                if (!string.IsNullOrEmpty(corpseName) && label.StartsWith(corpseName, StringComparison.OrdinalIgnoreCase))
                {
                    return StorageSettingsPreset.CorpseStockpile;
                }
                string dumpingName = StorageSettingsPreset.DumpingStockpile.PresetName();
                if (!string.IsNullOrEmpty(dumpingName) && label.StartsWith(dumpingName, StringComparison.OrdinalIgnoreCase))
                {
                    return StorageSettingsPreset.DumpingStockpile;
                }
            }
            return StorageSettingsPreset.DefaultStockpile;
        }

        public static Command_Action CreateResetCommand()
        {
            return new Command_Action
            {
                defaultLabel = "MLQ.StorageResetCommandLabel".Translate(),
                defaultDesc = "MLQ.StorageResetCommandDesc".Translate(),
                icon = CommandIcon,
                groupKey = ResetCommandGroupKey,
                alsoClickIfOtherInGroupClicked = false,
                action = () =>
                {
                    List<StorageResetTarget> currentTargets = GetSelectedTargets();
                    int count = ResetTargets(currentTargets);
                    if (count > 0)
                    {
                        SoundDefOf.Tick_High.PlayOneShotOnCamera();
                        Messages.Message("MLQ.StorageResetDone".Translate(count).ToString(), MessageTypeDefOf.NeutralEvent, false);
                    }
                    else
                    {
                        Messages.Message("MLQ.StorageResetFailed".Translate(), MessageTypeDefOf.RejectInput, false);
                    }
                }
            };
        }

        private static void CollectTargets(object obj, List<StorageResetTarget> targets)
        {
            Zone zone = obj as Zone;
            if (zone != null)
            {
                CollectZoneTargets(zone, targets);
                return;
            }
            Thing thing = obj as Thing;
            if (thing == null)
            {
                return;
            }
            CollectThingTargets(thing, targets);
            if (thing is Building_TurretGun turretGun && turretGun.gun != null && !ReferenceEquals(turretGun.gun, thing))
            {
                CollectThingTargets(turretGun.gun, targets);
            }
        }

        private static void CollectZoneTargets(Zone zone, List<StorageResetTarget> targets)
        {
            IStoreSettingsParent parent = zone as IStoreSettingsParent;
            if (parent == null || !parent.StorageTabVisible)
            {
                return;
            }
            StorageSettings settings;
            try
            {
                settings = parent.GetStoreSettings();
            }
            catch (Exception ex)
            {
                Log.Warning("[MoonLightQoL] Failed to read storage settings for zone " + zone + ": " + ex.Message);
                return;
            }
            if (settings == null || !cachedTargetSettings.Add(settings))
            {
                return;
            }
            targets.Add(new StorageResetTarget
            {
                Zone = zone,
                Parent = parent,
                Settings = settings
            });
        }

        private static void CollectThingTargets(Thing thing, List<StorageResetTarget> targets)
        {
            if (thing == null)
            {
                return;
            }
            ThingDef buildDef = GetBuildDef(thing);
            if (buildDef == null || buildDef.building == null)
            {
                return;
            }

            IStoreSettingsParent directParent = thing as IStoreSettingsParent;
            if (directParent != null)
            {
                TryAddTarget(targets, thing, directParent, buildDef);
            }
            if (thing is ThingWithComps thingWithComps && thingWithComps.AllComps != null)
            {
                for (int i = 0; i < thingWithComps.AllComps.Count; i++)
                {
                    IStoreSettingsParent compParent = thingWithComps.AllComps[i] as IStoreSettingsParent;
                    if (compParent != null && !ReferenceEquals(compParent, directParent))
                    {
                        TryAddTarget(targets, thing, compParent, buildDef);
                    }
                }
            }
        }

        private static ThingDef GetBuildDef(Thing thing)
        {
            if (thing is Blueprint_Storage blueprintStorage)
            {
                return blueprintStorage.BuildDef;
            }
            if (thing is Frame frame)
            {
                return frame.BuildDef;
            }
            return thing.def;
        }

        private static ThingDef GetSettingsOwnerDef(IStoreSettingsParent parent, ThingDef buildDef)
        {
            if (parent is ThingComp comp && comp.parent != null)
            {
                return comp.parent.def ?? buildDef;
            }
            if (parent is Thing thing && !(thing is Blueprint_Storage) && !(thing is Frame))
            {
                return thing.def ?? buildDef;
            }
            return buildDef;
        }

        private static void TryAddTarget(List<StorageResetTarget> targets, Thing thing, IStoreSettingsParent parent, ThingDef buildDef)
        {
            if (!parent.StorageTabVisible)
            {
                return;
            }
            StorageSettings settings;
            try
            {
                settings = parent.GetStoreSettings();
            }
            catch (Exception ex)
            {
                Log.Warning("[MoonLightQoL] Failed to read storage settings for " + thing + ": " + ex.Message);
                return;
            }
            if (settings == null || !cachedTargetSettings.Add(settings))
            {
                return;
            }
            targets.Add(new StorageResetTarget
            {
                Thing = thing,
                Parent = parent,
                Settings = settings,
                BuildDef = buildDef,
                SettingsDef = GetSettingsOwnerDef(parent, buildDef)
            });
        }
    }
}
