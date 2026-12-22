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
        public IStoreSettingsParent Parent;
        public StorageSettings Settings;
        public ThingDef BuildDef;
    }

    public static class StorageResetUtility
    {
        private const int ResetCommandGroupKey = 0x4D4C5101;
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

        public static List<StorageResetTarget> GetSelectedTargets()
        {
            List<StorageResetTarget> targets = new List<StorageResetTarget>();
            if (Find.Selector == null)
            {
                return targets;
            }
            List<object> selected = Find.Selector.SelectedObjects;
            if (selected == null)
            {
                return targets;
            }
            for (int i = 0; i < selected.Count; i++)
            {
                try
                {
                    CollectTargets(selected[i], targets);
                }
                catch (Exception ex)
                {
                    Log.ErrorOnce("[MoonLightQoL] Failed to inspect selected storage target: " + ex, 791234501 + i);
                }
            }
            return targets;
        }

        public static bool TryGetSelectedTargetsForSettings(StorageSettings settings, out List<StorageResetTarget> targets)
        {
            targets = GetSelectedTargets();
            if (settings == null || targets.Count == 0)
            {
                return false;
            }
            for (int i = 0; i < targets.Count; i++)
            {
                if (ReferenceEquals(targets[i].Settings, settings))
                {
                    return true;
                }
            }
            return false;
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
                    Log.Error("[MoonLightQoL] Failed to reset storage settings for " + target.Thing + ": " + ex);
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

            StorageSettings defaults = target.BuildDef?.building?.defaultStorageSettings;
            if (defaults != null)
            {
                target.Settings.CopyFrom(defaults);
                return;
            }

            // 与 Building_Storage.PostMake 的初始状态保持一致：空筛选 + 父级储存优先级。
            StorageSettings parentSettings = null;
            try
            {
                parentSettings = target.Parent?.GetParentStoreSettings();
            }
            catch (Exception ex)
            {
                Log.Warning("[MoonLightQoL] Failed to read parent storage settings for " + target.Thing + ": " + ex.Message);
            }

            StorageSettings pristine = new StorageSettings();
            if (parentSettings != null)
            {
                pristine.Priority = parentSettings.Priority;
            }
            target.Settings.CopyFrom(pristine);
        }

        public static Command_Action CreateResetCommand(List<StorageResetTarget> targets)
        {
            List<StorageResetTarget> capturedTargets = new List<StorageResetTarget>(targets);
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
                    if (currentTargets.Count == 0)
                    {
                        currentTargets = capturedTargets;
                    }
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
            if (!(obj is Thing thing) || obj is Zone)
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

        private static void TryAddTarget(List<StorageResetTarget> targets, Thing thing, IStoreSettingsParent parent, ThingDef buildDef)
        {
            if (!parent.StorageTabVisible)
            {
                return;
            }
            StorageSettings settings = parent.GetStoreSettings();
            if (settings == null)
            {
                return;
            }
            for (int i = 0; i < targets.Count; i++)
            {
                if (ReferenceEquals(targets[i].Settings, settings))
                {
                    return;
                }
            }
            targets.Add(new StorageResetTarget
            {
                Thing = thing,
                Parent = parent,
                Settings = settings,
                BuildDef = buildDef
            });
        }
    }
}
