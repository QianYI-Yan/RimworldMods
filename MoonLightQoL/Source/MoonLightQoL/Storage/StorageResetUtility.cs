using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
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
        private static readonly Dictionary<int, StorageSettingsPreset> recordedZonePresets = new Dictionary<int, StorageSettingsPreset>();
        private static int cachedTargetFrame = -1;
        private static Texture2D commandIcon;

        public static Texture2D CommandIcon
        {
            get
            {
                if (commandIcon == null)
                {
                    commandIcon = ContentFinder<Texture2D>.Get("UI/Commands/MLQ_InitStorageSettings", false);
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

        public static void ClearGameState()
        {
            ClearCache();
            recordedZonePresets.Clear();
        }

        public static void RecordZonePreset(Zone zone, StorageSettingsPreset preset)
        {
            if (zone != null && zone.ID >= 0 && Enum.IsDefined(typeof(StorageSettingsPreset), preset))
            {
                recordedZonePresets[zone.ID] = preset;
            }
        }

        public static void ExportZonePresets(List<int> ids, List<int> presets)
        {
            if (ids == null || presets == null)
            {
                return;
            }
            ids.Clear();
            presets.Clear();
            PruneMissingZonePresets();
            foreach (KeyValuePair<int, StorageSettingsPreset> pair in recordedZonePresets)
            {
                ids.Add(pair.Key);
                presets.Add((int)pair.Value);
            }
        }

        private static void PruneMissingZonePresets()
        {
            if (recordedZonePresets.Count == 0)
            {
                return;
            }
            List<Map> maps = Current.Game?.Maps;
            if (maps == null || maps.Count == 0)
            {
                return;
            }
            HashSet<int> liveZoneIds = new HashSet<int>();
            for (int i = 0; i < maps.Count; i++)
            {
                List<Zone> zones = maps[i]?.zoneManager?.AllZones;
                if (zones == null)
                {
                    continue;
                }
                for (int z = 0; z < zones.Count; z++)
                {
                    if (zones[z] is Zone_Stockpile stockpile && stockpile.ID >= 0)
                    {
                        liveZoneIds.Add(stockpile.ID);
                    }
                }
            }
            List<int> stale = null;
            foreach (int id in recordedZonePresets.Keys)
            {
                if (!liveZoneIds.Contains(id))
                {
                    if (stale == null)
                    {
                        stale = new List<int>();
                    }
                    stale.Add(id);
                }
            }
            if (stale != null)
            {
                for (int i = 0; i < stale.Count; i++)
                {
                    recordedZonePresets.Remove(stale[i]);
                }
            }
        }

        public static void ImportZonePresets(List<int> ids, List<int> presets)
        {
            recordedZonePresets.Clear();
            if (ids == null || presets == null)
            {
                return;
            }
            int count = Mathf.Min(ids.Count, presets.Count);
            for (int i = 0; i < count; i++)
            {
                if (ids[i] < 0)
                {
                    continue;
                }
                int raw = presets[i];
                // 先按原始 int 校验范围再转枚举，避免 256 等越界值被截断为合法枚举 0。
                if (raw < byte.MinValue || raw > byte.MaxValue)
                {
                    continue;
                }
                StorageSettingsPreset preset = (StorageSettingsPreset)raw;
                if (Enum.IsDefined(typeof(StorageSettingsPreset), preset))
                {
                    recordedZonePresets[ids[i]] = preset;
                }
            }
        }

        private static bool TryGetZonePreset(Zone zone, out StorageSettingsPreset preset)
        {
            preset = StorageSettingsPreset.DefaultStockpile;
            return zone != null
                && zone.ID >= 0
                && recordedZonePresets.TryGetValue(zone.ID, out preset)
                && Enum.IsDefined(typeof(StorageSettingsPreset), preset);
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
            if (settings == null)
            {
                return false;
            }
            if (cachedTargetSettings.Contains(settings))
            {
                return true;
            }
            IStoreSettingsParent owner = settings.owner;
            if (owner == null || !IsOwnerInSelection(owner))
            {
                return false;
            }
            if (owner is Zone ownerZone && !(ownerZone is Zone_Stockpile))
            {
                return false;
            }
            StorageResetTarget ownerTarget = CreateOwnerTarget(owner, settings);
            if (ownerTarget == null)
            {
                return false;
            }
            if (cachedTargetSettings.Add(settings))
            {
                cachedTargets.Add(ownerTarget);
            }
            targets = cachedTargets;
            return true;
        }

        public static int ResetTargets(List<StorageResetTarget> targets)
        {
            return ResetTargets(targets, out _, out _);
        }

        public static int ResetTargets(List<StorageResetTarget> targets, out int skipped)
        {
            return ResetTargets(targets, out skipped, out _);
        }

        public static int ResetTargets(List<StorageResetTarget> targets, out int skipped, out int rollbackFailed)
        {
            skipped = 0;
            rollbackFailed = 0;
            if (targets == null || targets.Count == 0)
            {
                return 0;
            }
            HashSet<StorageSettings> processed = new HashSet<StorageSettings>();
            // 写入筛选可能触发 Notify_SettingsChanged 清空缓存列表，遍历前先拷贝目标快照。
            List<StorageResetTarget> snapshot = new List<StorageResetTarget>(targets);
            int count = 0;
            for (int i = 0; i < snapshot.Count; i++)
            {
                StorageResetTarget target = snapshot[i];
                if (target == null || target.Settings == null || !processed.Add(target.Settings))
                {
                    continue;
                }
                StorageSettings backup = null;
                try
                {
                    backup = new StorageSettings();
                    backup.CopyFrom(target.Settings);
                }
                catch (Exception backupEx)
                {
                    skipped++;
                    Log.Warning("[MoonLightQoL] Skipped storage reset for " + target.DebugLabel + ": failed to snapshot current settings before write: " + backupEx.Message);
                    continue;
                }
                try
                {
                    if (TryApplyDefault(target, out string skipReasonKey))
                    {
                        count++;
                    }
                    else
                    {
                        skipped++;
                        Log.Warning("[MoonLightQoL] Skipped storage reset for " + target.DebugLabel + ": " + DescribeReason(skipReasonKey));
                    }
                }
                catch (Exception ex)
                {
                    if (TryRestoreStorageSettings(target.Settings, backup, out string restoreError))
                    {
                        skipped++;
                        Log.Warning("[MoonLightQoL] Failed to reset storage settings for " + target.DebugLabel + "; rolled back to previous settings: " + ex);
                    }
                    else
                    {
                        rollbackFailed++;
                        Log.Error("[MoonLightQoL] Failed to reset storage settings for " + target.DebugLabel
                            + " AND failed to roll back; storage settings may be partially modified. Reset error: " + ex
                            + " | Rollback error: " + restoreError);
                    }
                }
            }
            return count;
        }

        private static readonly FieldInfo FilterSettingsChangedCallbackField =
            AccessTools.Field(typeof(ThingFilter), "settingsChangedCallback");
        private static readonly FieldInfo FilterDisallowedSpecialFiltersField =
            AccessTools.Field(typeof(ThingFilter), "disallowedSpecialFilters");
        private static readonly FieldInfo StoragePriorityIntField =
            AccessTools.Field(typeof(StorageSettings), "priorityInt");

        private static bool TryRestoreStorageSettings(StorageSettings target, StorageSettings backup, out string error)
        {
            error = null;
            if (target == null || backup == null)
            {
                error = "missing target or backup settings";
                return false;
            }
            ThingFilter targetFilter = target.filter;
            Action savedCallback = null;
            bool callbackDetached = false;
            try
            {
                if (targetFilter != null && FilterSettingsChangedCallbackField != null)
                {
                    savedCallback = FilterSettingsChangedCallbackField.GetValue(targetFilter) as Action;
                    FilterSettingsChangedCallbackField.SetValue(targetFilter, null);
                    callbackDetached = true;
                }
                try
                {
                    target.Priority = backup.Priority;
                }
                catch
                {
                    if (StoragePriorityIntField != null)
                    {
                        StoragePriorityIntField.SetValue(target, backup.Priority);
                    }
                    else
                    {
                        throw;
                    }
                }
                if (targetFilter != null && backup.filter != null)
                {
                    targetFilter.CopyAllowancesFrom(backup.filter);
                }
            }
            catch (Exception ex)
            {
                error = ex.Message;
                return false;
            }
            finally
            {
                if (callbackDetached && targetFilter != null && FilterSettingsChangedCallbackField != null)
                {
                    try
                    {
                        FilterSettingsChangedCallbackField.SetValue(targetFilter, savedCallback);
                    }
                    catch
                    {
                        // ignore callback restore failure
                    }
                }
            }
            if (!StorageSettingsEqual(target, backup))
            {
                error = "restored settings did not match the pre-write snapshot";
                return false;
            }
            if (savedCallback != null)
            {
                try
                {
                    savedCallback.Invoke();
                }
                catch (Exception notifyEx)
                {
                    Log.Warning("[MoonLightQoL] Storage settings restored cleanly, but Notify_SettingsChanged threw: " + notifyEx.Message);
                }
            }
            return true;
        }

        private static bool StorageSettingsEqual(StorageSettings a, StorageSettings b)
        {
            if (ReferenceEquals(a, b))
            {
                return true;
            }
            if (a == null || b == null || a.Priority != b.Priority)
            {
                return false;
            }
            ThingFilter fa = a.filter;
            ThingFilter fb = b.filter;
            if (ReferenceEquals(fa, fb))
            {
                return true;
            }
            if (fa == null || fb == null)
            {
                return false;
            }
            if (fa.AllowedDefCount != fb.AllowedDefCount
                || !fa.AllowedHitPointsPercents.Equals(fb.AllowedHitPointsPercents)
                || !fa.AllowedMentalBreakChance.Equals(fb.AllowedMentalBreakChance)
                || !fa.AllowedQualityLevels.Equals(fb.AllowedQualityLevels))
            {
                return false;
            }
            foreach (ThingDef def in fa.AllowedThingDefs)
            {
                if (!fb.Allows(def))
                {
                    return false;
                }
            }
            if (FilterDisallowedSpecialFiltersField == null)
            {
                return false;
            }
            var sa = FilterDisallowedSpecialFiltersField.GetValue(fa) as ICollection<SpecialThingFilterDef>;
            var sb = FilterDisallowedSpecialFiltersField.GetValue(fb) as ICollection<SpecialThingFilterDef>;
            if (sa != null || sb != null)
            {
                if (sa == null || sb == null || sa.Count != sb.Count)
                {
                    return false;
                }
                foreach (SpecialThingFilterDef spec in sa)
                {
                    if (!sb.Contains(spec))
                    {
                        return false;
                    }
                }
            }
            return true;
        }

        private static string DescribeReason(string reasonKey)
        {
            if (string.IsNullOrEmpty(reasonKey))
            {
                return "no valid default data";
            }
            return reasonKey.Translate();
        }

        public static void ApplyDefault(StorageResetTarget target)
        {
            TryApplyDefault(target, out _);
        }

        public static bool TryApplyDefault(StorageResetTarget target, out string skipReasonKey)
        {
            skipReasonKey = null;
            if (target == null || target.Settings == null)
            {
                skipReasonKey = "MLQ.StorageSkipNoDefaultData";
                return false;
            }
            StorageGroup group = target.Parent as StorageGroup ?? target.Settings.owner as StorageGroup;
            if (group != null)
            {
                return TryApplyStorageGroupDefault(group, target.Settings, out skipReasonKey);
            }
            if (!TryResolveSingleDefaultTemplate(target, out StorageSettings template, out skipReasonKey))
            {
                return false;
            }
            target.Settings.CopyFrom(template);
            if (template.filter != null && template.filter.AllowedDefCount == 0)
            {
                Log.Message("[MoonLightQoL] Applied explicit empty default storage filter for " + target.DebugLabel + ".");
            }
            return true;
        }

        private static bool TryApplyStorageGroupDefault(StorageGroup group, StorageSettings groupSettings, out string skipReasonKey)
        {
            skipReasonKey = null;
            if (group?.members == null || group.members.Count == 0 || groupSettings == null)
            {
                skipReasonKey = "MLQ.StorageSkipNoDefaultData";
                return false;
            }
            StorageSettings agreedTemplate = null;
            for (int i = 0; i < group.members.Count; i++)
            {
                IStorageGroupMember member = group.members[i];
                if (member == null)
                {
                    continue;
                }
                StorageResetTarget memberTarget = CreateGroupMemberTarget(member, groupSettings);
                string memberReason = null;
                if (memberTarget == null || !TryResolveSingleDefaultTemplate(memberTarget, out StorageSettings memberTemplate, out memberReason))
                {
                    skipReasonKey = string.IsNullOrEmpty(memberReason) ? "MLQ.StorageSkipNoDefaultData" : memberReason;
                    return false;
                }
                if (agreedTemplate == null)
                {
                    agreedTemplate = memberTemplate;
                }
                else if (!StorageSettingsEqual(agreedTemplate, memberTemplate))
                {
                    skipReasonKey = "MLQ.StorageSkipNoDefaultData";
                    return false;
                }
            }
            if (agreedTemplate == null)
            {
                skipReasonKey = "MLQ.StorageSkipNoDefaultData";
                return false;
            }
            groupSettings.CopyFrom(agreedTemplate);
            return true;
        }

        private static StorageResetTarget CreateGroupMemberTarget(IStorageGroupMember member, StorageSettings groupSettings)
        {
            if (member is Zone memberZone)
            {
                return new StorageResetTarget
                {
                    Zone = memberZone,
                    Parent = memberZone as IStoreSettingsParent,
                    Settings = groupSettings
                };
            }
            if (member is Thing memberThing)
            {
                ThingDef buildDef = GetBuildDef(memberThing);
                return new StorageResetTarget
                {
                    Thing = memberThing,
                    Parent = memberThing as IStoreSettingsParent,
                    Settings = groupSettings,
                    BuildDef = buildDef,
                    SettingsDef = GetSettingsOwnerDef(memberThing as IStoreSettingsParent, buildDef)
                };
            }
            if (member is ThingComp comp)
            {
                ThingDef buildDef = GetBuildDef(comp.parent);
                return new StorageResetTarget
                {
                    Thing = comp.parent,
                    Parent = comp as IStoreSettingsParent,
                    Settings = groupSettings,
                    BuildDef = buildDef,
                    SettingsDef = GetSettingsOwnerDef(comp as IStoreSettingsParent, buildDef)
                };
            }
            return null;
        }

        private static bool TryResolveSingleDefaultTemplate(StorageResetTarget target, out StorageSettings template, out string skipReasonKey)
        {
            template = null;
            skipReasonKey = null;
            if (target == null)
            {
                skipReasonKey = "MLQ.StorageSkipNoDefaultData";
                return false;
            }
            if (target.Zone != null)
            {
                Zone_Stockpile stockpile = target.Zone as Zone_Stockpile;
                if (stockpile == null || !TryGetZonePreset(stockpile, out StorageSettingsPreset preset))
                {
                    skipReasonKey = "MLQ.StorageSkipUnknownZonePreset";
                    return false;
                }
                StorageSettings zoneTemplate = new StorageSettings();
                zoneTemplate.SetFromPreset(preset);
                template = zoneTemplate;
                return true;
            }

            if (target.Parent is ThingComp thingComp)
            {
                return TryResolveThingCompDefaultTemplate(target, thingComp, out template, out skipReasonKey);
            }

            StorageSettings defaults = target.SettingsDef?.building?.defaultStorageSettings ?? target.BuildDef?.building?.defaultStorageSettings;
            StorageSettings fixedSettings = target.SettingsDef?.building?.fixedStorageSettings ?? target.BuildDef?.building?.fixedStorageSettings;
            StorageSettings parentSettings = null;
            try
            {
                parentSettings = target.Parent?.GetParentStoreSettings();
            }
            catch (Exception ex)
            {
                Log.Warning("[MoonLightQoL] Failed to read parent storage settings for " + target.DebugLabel + ": " + ex.Message);
            }
            if (!IsUsableParentSettings(parentSettings))
            {
                parentSettings = null;
            }

            StorageSettings source = null;
            if (defaults != null && defaults.filter != null)
            {
                // 显式存在的默认设置（即使是空筛选）尊重其本身，不回退到固定筛选。
                source = defaults;
            }
            else if (fixedSettings != null)
            {
                // 显式存在的固定筛选即使是空筛选也必须尊重，不能放大为全部可储存物。
                source = fixedSettings;
            }
            else if (HasAllowedItems(parentSettings))
            {
                source = parentSettings;
            }

            if (source == null || source.filter == null)
            {
                skipReasonKey = "MLQ.StorageSkipNoDefaultData";
                return false;
            }

            StoragePriority priority = StoragePriority.Normal;
            if (defaults != null && ReferenceEquals(source, defaults))
            {
                priority = defaults.Priority;
            }
            else if (fixedSettings != null && ReferenceEquals(source, fixedSettings))
            {
                priority = fixedSettings.Priority;
            }
            else if (parentSettings != null && ReferenceEquals(source, parentSettings))
            {
                priority = parentSettings.Priority;
            }
            if (priority == StoragePriority.Unstored)
            {
                priority = StoragePriority.Normal;
            }

            StorageSettings pristine = new StorageSettings();
            pristine.CopyFrom(source);
            pristine.Priority = priority;
            template = pristine;
            return true;
        }

        private static bool TryResolveThingCompDefaultTemplate(StorageResetTarget target, ThingComp comp, out StorageSettings template, out string skipReasonKey)
        {
            template = null;
            skipReasonKey = null;
            // 仅对已核实原版新建初始化逻辑的储物组件生成默认模板：
            // CompChangeableProjectile / CompBiosculpterPod 在 Initialize/PostExposeData 中都执行
            // new StorageSettings(this) 后从 parent.def.building.defaultStorageSettings CopyFrom；
            // 它们的 GetParentStoreSettings() 返回的是更宽的 fixedStorageSettings，不能作为新建默认。
            bool knownComponent = comp is CompChangeableProjectile || comp is CompBiosculpterPod;
            if (!knownComponent)
            {
                skipReasonKey = "MLQ.StorageSkipUnverifiedCompDefault";
                return false;
            }
            ThingDef ownerDef = comp.parent?.def ?? target.SettingsDef ?? target.BuildDef;
            StorageSettings defDefault = ownerDef?.building?.defaultStorageSettings;
            StorageSettings fixedSettings = ownerDef?.building?.fixedStorageSettings;
            StoragePriority priority = StoragePriority.Normal;
            StorageSettings pristine = null;
            if (defDefault != null && defDefault.filter != null)
            {
                priority = defDefault.Priority;
                if (priority == StoragePriority.Unstored)
                {
                    priority = StoragePriority.Normal;
                }
                pristine = new StorageSettings();
                pristine.CopyFrom(defDefault);
            }
            else
            {
                // 组件新建时 GetStoreSettings 的初始筛选为空（new StorageSettings(this)），
                // 优先级取自 GetParentStoreSettings（即 fixedStorageSettings）。
                priority = fixedSettings != null ? fixedSettings.Priority : StoragePriority.Normal;
                if (priority == StoragePriority.Unstored)
                {
                    priority = StoragePriority.Normal;
                }
                pristine = new StorageSettings();
            }
            pristine.Priority = priority;
            template = pristine;
            return true;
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

        private static bool IsUsableParentSettings(StorageSettings settings)
        {
            if (settings == null || settings.filter == null)
            {
                return false;
            }
            // Building_Storage.GetParentStoreSettings() 在无固定筛选时返回该合成单例，
            // 它不是任何建筑自己的默认筛选，不能作为初始化数据来源。
            return !ReferenceEquals(settings, StorageSettings.EverStorableFixedSettings());
        }

        public static bool ResetFromOwner(IStoreSettingsParent owner)
        {
            return ResetFromOwner(owner, out _);
        }

        public static bool ResetFromOwner(IStoreSettingsParent owner, out bool rollbackFailed)
        {
            rollbackFailed = false;
            if (owner == null)
            {
                return false;
            }
            StorageSettings settings;
            try
            {
                settings = owner.GetStoreSettings();
            }
            catch (Exception ex)
            {
                Log.Warning("[MoonLightQoL] Failed to read storage settings from tab owner: " + ex.Message);
                return false;
            }
            StorageResetTarget target = CreateOwnerTarget(owner, settings);
            if (target == null)
            {
                return false;
            }
            int applied = ResetTargets(new List<StorageResetTarget> { target }, out int skipped, out int rollbackFailures);
            rollbackFailed = rollbackFailures > 0;
            return applied > 0 && skipped == 0 && !rollbackFailed;
        }

        public static Command_Action CreateResetCommand(StorageSettings sourceSettings = null)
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
                    List<StorageResetTarget> currentTargets = null;
                    if (sourceSettings != null
                        && (!TryGetSelectedTargetsForSettings(sourceSettings, out currentTargets)
                            || currentTargets == null
                            || currentTargets.Count == 0))
                    {
                        StorageResetTarget fallback = CreateOwnerTarget(sourceSettings.owner, sourceSettings);
                        currentTargets = fallback != null
                            ? new List<StorageResetTarget> { fallback }
                            : GetSelectedTargets();
                    }
                    if (currentTargets == null)
                    {
                        currentTargets = GetSelectedTargets();
                    }
                    int count = ResetTargets(currentTargets, out int skipped, out int rollbackFailures);
                    if (count > 0)
                    {
                        SoundDefOf.Tick_High.PlayOneShotOnCamera();
                        Messages.Message("MLQ.StorageResetDone".Translate(count).ToString(), MessageTypeDefOf.NeutralEvent, false);
                    }
                    if (rollbackFailures > 0)
                    {
                        Messages.Message("MLQ.StorageResetRollbackFailed".Translate(rollbackFailures).ToString(), MessageTypeDefOf.RejectInput, false);
                    }
                    if (skipped > 0)
                    {
                        Messages.Message("MLQ.StorageResetSkipped".Translate(skipped).ToString(),
                            count > 0 ? MessageTypeDefOf.NeutralEvent : MessageTypeDefOf.RejectInput, false);
                    }
                    else if (count == 0 && rollbackFailures == 0)
                    {
                        Messages.Message("MLQ.StorageResetFailed".Translate(), MessageTypeDefOf.RejectInput, false);
                    }
                }
            };
        }

        private static void CollectTargets(object obj, List<StorageResetTarget> targets)
        {
            Zone_Stockpile zone = obj as Zone_Stockpile;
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

        private static void CollectZoneTargets(Zone_Stockpile zone, List<StorageResetTarget> targets)
        {
            IStoreSettingsParent parent = zone as IStoreSettingsParent;
            if (parent == null)
            {
                return;
            }
            try
            {
                if (!parent.StorageTabVisible)
                {
                    return;
                }
                StorageSettings settings = parent.GetStoreSettings();
                if (settings == null || !cachedTargetSettings.Add(settings))
                {
                    return;
                }
                if (settings.owner is StorageGroup group)
                {
                    targets.Add(new StorageResetTarget
                    {
                        Parent = group,
                        Settings = settings
                    });
                    return;
                }
                targets.Add(new StorageResetTarget
                {
                    Zone = zone,
                    Parent = parent,
                    Settings = settings
                });
            }
            catch (Exception ex)
            {
                Log.Warning("[MoonLightQoL] Failed to inspect storage zone " + zone + ": " + ex.Message);
            }
        }

        private static void CollectThingTargets(Thing thing, List<StorageResetTarget> targets)
        {
            if (thing == null)
            {
                return;
            }
            ThingDef buildDef = GetBuildDef(thing);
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
            if (thing == null)
            {
                return null;
            }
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
            try
            {
                if (!parent.StorageTabVisible)
                {
                    return;
                }
                StorageSettings settings = parent.GetStoreSettings();
                if (settings == null || !cachedTargetSettings.Add(settings))
                {
                    return;
                }
                if (settings.owner is StorageGroup group)
                {
                    targets.Add(new StorageResetTarget
                    {
                        Parent = group,
                        Settings = settings
                    });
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
            catch (Exception ex)
            {
                Log.Warning("[MoonLightQoL] Failed to inspect storage target " + thing + ": " + ex.Message);
            }
        }

        private static bool IsOwnerInSelection(IStoreSettingsParent owner)
        {
            if (owner == null)
            {
                return false;
            }
            if (owner is Zone zone)
            {
                return IsObjectSelected(zone);
            }
            if (owner is StorageGroup group)
            {
                if (group.members != null)
                {
                    for (int i = 0; i < group.members.Count; i++)
                    {
                        IStorageGroupMember member = group.members[i];
                        if (member is Thing memberThing && IsThingInSelection(memberThing))
                        {
                            return true;
                        }
                        if (member is Zone memberZone && IsObjectSelected(memberZone))
                        {
                            return true;
                        }
                    }
                }
                return false;
            }
            if (owner is ThingComp comp)
            {
                return comp.parent != null && IsThingInSelection(comp.parent);
            }
            if (owner is Thing thing)
            {
                return IsThingInSelection(thing);
            }
            return false;
        }

        private static bool IsObjectSelected(object obj)
        {
            List<object> selected = Find.Selector?.SelectedObjects;
            if (selected == null || obj == null)
            {
                return false;
            }
            for (int i = 0; i < selected.Count; i++)
            {
                if (ReferenceEquals(selected[i], obj))
                {
                    return true;
                }
            }
            return false;
        }

        private static bool IsThingInSelection(Thing thing)
        {
            if (thing == null)
            {
                return false;
            }
            List<object> selected = Find.Selector?.SelectedObjects;
            if (selected == null || selected.Count == 0)
            {
                return false;
            }
            for (int i = 0; i < selected.Count; i++)
            {
                object obj = selected[i];
                if (ReferenceEquals(obj, thing))
                {
                    return true;
                }
                Thing selectedThing = obj as Thing;
                if (selectedThing == null)
                {
                    continue;
                }
                if (selectedThing is Building_TurretGun turretGun && ReferenceEquals(turretGun.gun, thing))
                {
                    return true;
                }
                IThingHolder holder = thing.ParentHolder;
                for (int depth = 0; holder != null && depth < 8; depth++)
                {
                    if (ReferenceEquals(holder, selectedThing))
                    {
                        return true;
                    }
                    Thing holderThing = holder as Thing;
                    if (holderThing == null)
                    {
                        break;
                    }
                    holder = holderThing.ParentHolder;
                }
            }
            return false;
        }

        private static StorageResetTarget CreateOwnerTarget(IStoreSettingsParent owner, StorageSettings settings)
        {
            if (owner == null || settings == null)
            {
                return null;
            }
            if (owner is Zone zone)
            {
                return new StorageResetTarget
                {
                    Zone = zone,
                    Parent = owner,
                    Settings = settings
                };
            }
            if (owner is StorageGroup group)
            {
                if (group.members != null)
                {
                    for (int i = 0; i < group.members.Count; i++)
                    {
                        object memberObj = group.members[i] as object;
                        if (memberObj == null || !IsObjectSelected(memberObj))
                        {
                            continue;
                        }
                        if (memberObj is Thing selectedThing)
                        {
                            ThingDef selectedDef = GetBuildDef(selectedThing);
                            return new StorageResetTarget
                            {
                                Thing = selectedThing,
                                Parent = owner,
                                Settings = settings,
                                BuildDef = selectedDef,
                                SettingsDef = selectedDef
                            };
                        }
                        if (memberObj is Zone selectedZone)
                        {
                            return new StorageResetTarget
                            {
                                Zone = selectedZone,
                                Parent = owner,
                                Settings = settings
                            };
                        }
                    }
                }
                Thing memberThing = FindGroupMemberThing(group);
                if (memberThing != null)
                {
                    ThingDef memberDef = GetBuildDef(memberThing);
                    return new StorageResetTarget
                    {
                        Thing = memberThing,
                        Parent = owner,
                        Settings = settings,
                        BuildDef = memberDef,
                        SettingsDef = memberDef
                    };
                }
                Zone memberZone = FindGroupMemberZone(group);
                if (memberZone != null)
                {
                    return new StorageResetTarget
                    {
                        Zone = memberZone,
                        Parent = owner,
                        Settings = settings
                    };
                }
                return new StorageResetTarget
                {
                    Parent = owner,
                    Settings = settings
                };
            }
            if (owner is ThingComp comp)
            {
                Thing parentThing = comp.parent;
                ThingDef buildDef = GetBuildDef(parentThing);
                return new StorageResetTarget
                {
                    Thing = parentThing,
                    Parent = owner,
                    Settings = settings,
                    BuildDef = buildDef,
                    SettingsDef = GetSettingsOwnerDef(owner, buildDef)
                };
            }
            if (owner is Thing thing)
            {
                ThingDef buildDef = GetBuildDef(thing);
                return new StorageResetTarget
                {
                    Thing = thing,
                    Parent = owner,
                    Settings = settings,
                    BuildDef = buildDef,
                    SettingsDef = GetSettingsOwnerDef(owner, buildDef)
                };
            }
            return new StorageResetTarget
            {
                Parent = owner,
                Settings = settings
            };
        }

        private static Thing FindGroupMemberThing(StorageGroup group)
        {
            if (group?.members == null || group.members.Count == 0)
            {
                return null;
            }
            Thing firstThing = null;
            for (int i = 0; i < group.members.Count; i++)
            {
                Thing memberThing = group.members[i] as Thing;
                if (memberThing == null)
                {
                    continue;
                }
                if (firstThing == null)
                {
                    firstThing = memberThing;
                }
                if (IsObjectSelected(memberThing))
                {
                    return memberThing;
                }
            }
            return firstThing;
        }

        private static Zone FindGroupMemberZone(StorageGroup group)
        {
            if (group?.members == null || group.members.Count == 0)
            {
                return null;
            }
            Zone firstZone = null;
            for (int i = 0; i < group.members.Count; i++)
            {
                Zone memberZone = group.members[i] as Zone;
                if (memberZone == null)
                {
                    continue;
                }
                if (firstZone == null)
                {
                    firstZone = memberZone;
                }
                if (IsObjectSelected(memberZone))
                {
                    return memberZone;
                }
            }
            return firstZone;
        }
    }
}
