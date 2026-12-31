using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using RimWorld;
using UnityEngine;
using Verse;

namespace MoonLightQoL.NeedOverflow
{
    /// <summary>
    /// 对 AmCh.NeedBarOverflow 的零硬依赖反射桥：读写其静态设置副本并调用其自身解析 / 补丁刷新入口。
    /// 所有写入先落在本桥的工作副本中并做 400ms 防抖，避免拖动滑条时每帧调用 ApplyPatches。
    /// </summary>
    internal static class NeedOverflowBridge
    {
        private const string PackageId = "amch.needbaroverflow";
        private const float PendingWriteQuietSeconds = 0.4f;
        private const BindingFlags StaticAny = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static;
        private const BindingFlags InstanceAny = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;

        [Flags]
        private enum DirtyMask
        {
            None = 0,
            Overflow = 1,
            Food = 2,
            Drain = 4,
            Membership = 8,
            Disabling = 16
        }

        private static readonly Dictionary<string, Type> typeCache = new Dictionary<string, Type>(StringComparer.Ordinal);
        private static readonly HashSet<string> warned = new HashSet<string>(StringComparer.Ordinal);

        private static bool lookupDone;
        private static bool available;
        private static Type modType;
        private static Type commonType;
        private static Type foodStatsType;
        private static Type healthStatsType;
        private static Type drainGenericType;
        private static Type checksType;
        private static Type memberEnumType;
        private static Type manualType;
        private static Type disableTypeEnum;
        private static Type cacheType;
        private static Type patchApplierType;
        private static Type curLevelPatchType;
        private static Type disableCommonType;

        private static FieldInfo overflowField;
        private static FieldInfo foodStatsField;
        private static FieldInfo foodDfltStatsField;
        private static FieldInfo healthStatsField;
        private static FieldInfo healthShowDetailsField;
        private static FieldInfo membershipField;
        private static FieldInfo membershipDfltField;
        private static FieldInfo disablingStringsField;
        private static FieldInfo disablingDfltStringsField;
        private static PropertyInfo needDefByTypeProperty;
        private static PropertyInfo healthAffectProperty;
        private static PropertyInfo modInstanceProperty;
        private static MethodInfo setOverflowMethod;
        private static MethodInfo parseDisablingDefsMethod;
        private static MethodInfo clearCacheMethod;
        private static MethodInfo applyPatchesMethod;
        private static MethodInfo adjustedMaxLevelMethod;
        private static MethodInfo canOverflowMethod;
        private static Func<Need, float> adjustedMaxLevelDelegate;
        private static Func<Need, bool> canOverflowDelegate;
        private static IDictionary cachedOverflowDict;
        private static float[] cachedRestDrainStats;
        private static bool startupCompleted;

        private static bool snapshotLoaded;
        private static bool snapshotWarningLogged;
        private static readonly Dictionary<Type, float> workingOverflow = new Dictionary<Type, float>();
        private static readonly List<Type> overflowTypes = new List<Type>();
        private static float[] workingFoodStats;
        private static readonly float[][] workingDrainStats = new float[3][];
        private static readonly FieldInfo[] drainStatsFields = new FieldInfo[3];
        private static readonly FieldInfo[] drainDfltStatsFields = new FieldInfo[3];
        private static readonly Type[] drainNeedTypes = { typeof(Need_Rest), typeof(Need_Joy), typeof(Need_KillThirst) };
        private static bool[] workingMembership;
        private static string[] workingDisablingStrings;
        private static string disablingSuffix = "DISABLED";
        private static string[] membershipNames;
        private static string[] disablingTypeNames;

        private static DirtyMask dirtyMask;
        private static float dirtyQuietUntilUnscaledTime;
        private static float nextFlushAttemptUnscaledTime;

        private static readonly Dictionary<string, int> OverflowOrder = new Dictionary<string, int>(StringComparer.Ordinal)
        {
            { "Need_Food", 0 },
            { "Need_Rest", 1 },
            { "Need_Joy", 2 },
            { "Need_Mood", 3 },
            { "Need_Beauty", 4 },
            { "Need_Comfort", 5 },
            { "Need_Chemical", 6 },
            { "Need_Chemical_Any", 7 },
            { "Need_Outdoors", 8 },
            { "Need_RoomSize", 9 },
            { "Need_Indoors", 10 },
            { "Need_Suppression", 11 },
            { "Need_Deathrest", 12 },
            { "Need_KillThirst", 13 },
            { "Need_MechEnergy", 14 },
            { "Need_Learning", 15 },
            { "Need_Play", 16 },
            { "Need_Authority", 17 },
            { "Need_Sadism", 18 },
            { "Need", 100 }
        };

        private delegate ref T RefGetter<T>();

        private static class StaticArraySlot
        {
            private static readonly MethodInfo ReplaceViaRefMethod = typeof(StaticArraySlot).GetMethod(
                nameof(ReplaceViaRef), BindingFlags.NonPublic | BindingFlags.Static);

            private static readonly Dictionary<FieldInfo, Delegate> GetterCache = new Dictionary<FieldInfo, Delegate>();

            public static bool TryReplace(FieldInfo field, Array value)
            {
                if (field == null || value == null || field.FieldType != value.GetType())
                {
                    return false;
                }
                try
                {
                    if (!field.IsInitOnly)
                    {
                        field.SetValue(null, value);
                        return true;
                    }
                    if (!GetterCache.TryGetValue(field, out Delegate getterDelegate))
                    {
                        Type getterType = typeof(RefGetter<>).MakeGenericType(field.FieldType);
                        Module module = field.DeclaringType != null ? field.DeclaringType.Module : typeof(StaticArraySlot).Module;
                        DynamicMethod getter = new DynamicMethod(
                            "MLQ_GetStaticFieldRef_" + field.Name,
                            field.FieldType.MakeByRefType(),
                            Type.EmptyTypes,
                            module,
                            true);
                        ILGenerator il = getter.GetILGenerator();
                        il.Emit(OpCodes.Ldsflda, field);
                        il.Emit(OpCodes.Ret);
                        getterDelegate = getter.CreateDelegate(getterType);
                        GetterCache[field] = getterDelegate;
                    }
                    MethodInfo setter = ReplaceViaRefMethod.MakeGenericMethod(field.FieldType);
                    setter.Invoke(null, new object[] { getterDelegate, value });
                    return true;
                }
                catch (Exception ex)
                {
                    WarnOnce("array-replace:" + field.Name, "Could not replace NBO static array '" + field.Name + "': " + ex.Message);
                    return false;
                }
            }

            private static void ReplaceViaRef<T>(RefGetter<T> getter, T value) where T : class
            {
                ref T slot = ref getter();
                slot = value;
            }
        }

        public static bool IsAvailable
        {
            get
            {
                EnsureLoaded();
                return available;
            }
        }

        public static void Initialize()
        {
            EnsureLoaded();
        }

        public static void MarkStartupComplete()
        {
            startupCompleted = true;
            EnsureLoaded();
            if (!available && !lookupDone)
            {
                lookupDone = true;
                WarnOnce("startup-fail", "NeedBarOverflow bridge failed to resolve after startup; disabling bridge.");
            }
        }

        private static void EnsureLoaded()
        {
            if (lookupDone || available)
            {
                return;
            }
            try
            {
                if (ModLister.GetActiveModWithIdentifier(PackageId, true) == null)
                {
                    lookupDone = true;
                    return;
                }
                modType = FindType("NeedBarOverflow.NeedBarOverflow");
                commonType = FindType("NeedBarOverflow.Setting_Common");
                if (modType == null || commonType == null)
                {
                    return;
                }
                foodStatsType = FindType("NeedBarOverflow.Needs.Setting_Food+OverflowStats_Food");
                healthStatsType = FindType("NeedBarOverflow.Needs.Setting_Food+HealthStats");
                drainGenericType = FindType("NeedBarOverflow.Needs.OverflowStats_DrainGain`1");
                checksType = FindType("NeedBarOverflow.DisableNeedOverflow.ChecksByType");
                memberEnumType = checksType != null ? checksType.GetNestedType("MemberShipType", BindingFlags.Public | BindingFlags.NonPublic) : null;
                manualType = FindType("NeedBarOverflow.DisableNeedOverflow.ManualConfig");
                disableTypeEnum = FindType("NeedBarOverflow.DisableNeedOverflow.StatName_DisableType");
                cacheType = FindType("NeedBarOverflow.DisableNeedOverflow.Cache");
                patchApplierType = FindType("NeedBarOverflow.Patches.PatchApplier");
                curLevelPatchType = FindType("NeedBarOverflow.Patches.Need_CurLevel");
                disableCommonType = FindType("NeedBarOverflow.DisableNeedOverflow.Common");
                if (curLevelPatchType != null)
                {
                    adjustedMaxLevelMethod = curLevelPatchType.GetMethod(
                        "Adjusted_MaxLevel",
                        StaticAny,
                        null,
                        new[] { typeof(Need) },
                        null);
                    if (adjustedMaxLevelMethod != null)
                    {
                        try
                        {
                            adjustedMaxLevelDelegate = (Func<Need, float>)Delegate.CreateDelegate(
                                typeof(Func<Need, float>), adjustedMaxLevelMethod);
                        }
                        catch (Exception)
                        {
                            adjustedMaxLevelDelegate = null;
                        }
                    }
                }
                if (disableCommonType != null)
                {
                    canOverflowMethod = disableCommonType.GetMethod(
                        "CanOverflow",
                        StaticAny,
                        null,
                        new[] { typeof(Need) },
                        null);
                    if (canOverflowMethod != null)
                    {
                        try
                        {
                            canOverflowDelegate = (Func<Need, bool>)Delegate.CreateDelegate(
                                typeof(Func<Need, bool>), canOverflowMethod);
                        }
                        catch (Exception)
                        {
                            canOverflowDelegate = null;
                        }
                    }
                }

                overflowField = commonType.GetField("overflow", StaticAny);
                setOverflowMethod = commonType.GetMethod("SetOverflow", StaticAny, null, new[] { typeof(Type), typeof(float) }, null);
                needDefByTypeProperty = commonType.GetProperty("NeedDefByType", StaticAny);
                foodStatsField = foodStatsType?.GetField("overflowStats", StaticAny);
                foodDfltStatsField = foodStatsType?.GetField("dfltStats", StaticAny);
                healthStatsField = healthStatsType?.GetField("healthStats", StaticAny);
                healthShowDetailsField = healthStatsType?.GetField("showDetails", StaticAny);
                healthAffectProperty = healthStatsType?.GetProperty("AffectHealth", StaticAny);
                membershipField = checksType?.GetField("membershipSetting", StaticAny);
                membershipDfltField = checksType?.GetField("dfltMembershipSetting", StaticAny);
                disablingStringsField = manualType?.GetField("disablingDefs_str", StaticAny);
                disablingDfltStringsField = manualType?.GetField("dfltDisablingDefNames", StaticAny);
                parseDisablingDefsMethod = manualType?.GetMethod("ParseDisablingDefs", StaticAny, null, Type.EmptyTypes, null);
                FieldInfo suffixField = manualType?.GetField("suffix", StaticAny);
                if (suffixField != null && suffixField.FieldType == typeof(string))
                {
                    string suffix = suffixField.GetValue(null) as string;
                    if (!string.IsNullOrEmpty(suffix))
                    {
                        disablingSuffix = suffix;
                    }
                }
                clearCacheMethod = cacheType?.GetMethod("CanOverflow_Clear", StaticAny, null, Type.EmptyTypes, null);
                applyPatchesMethod = patchApplierType?.GetMethod("ApplyPatches", StaticAny, null, Type.EmptyTypes, null);
                modInstanceProperty = modType.GetProperty("ModInstance", StaticAny);

                if (drainGenericType != null)
                {
                    for (int i = 0; i < drainNeedTypes.Length; i++)
                    {
                        Type closed = drainGenericType.MakeGenericType(drainNeedTypes[i]);
                        drainStatsFields[i] = closed.GetField("overflowStats", StaticAny);
                        drainDfltStatsFields[i] = closed.GetField("dfltStats", StaticAny);
                    }
                }
                available = overflowField != null || foodStatsField != null || membershipField != null;
                if (available)
                {
                    try
                    {
                        cachedOverflowDict = overflowField?.GetValue(null) as IDictionary;
                        cachedRestDrainStats = drainStatsFields[0]?.GetValue(null) as float[];
                    }
                    catch (Exception)
                    {
                        cachedOverflowDict = null;
                        cachedRestDrainStats = null;
                    }
                }
                lookupDone = available || startupCompleted;
            }
            catch (Exception ex)
            {
                available = false;
                WarnOnce("load", "Failed to resolve NeedBarOverflow bridge: " + ex.Message);
            }
        }

        private static Type FindType(string fullName)
        {
            if (typeCache.TryGetValue(fullName, out Type cached))
            {
                return cached;
            }
            Type found = null;
            try
            {
                Assembly[] assemblies = AppDomain.CurrentDomain.GetAssemblies();
                for (int i = 0; i < assemblies.Length; i++)
                {
                    try
                    {
                        found = assemblies[i].GetType(fullName, false);
                    }
                    catch (Exception)
                    {
                        found = null;
                    }
                    if (found != null)
                    {
                        break;
                    }
                }
            }
            catch (Exception)
            {
                found = null;
            }
            if (found != null)
            {
                typeCache[fullName] = found;
            }
            return found;
        }

        private static void WarnOnce(string key, string message)
        {
            if (warned.Add(key))
            {
                Log.Warning("[MoonLightQoL] " + message);
            }
        }

        private static float lastSnapshotSyncTime = -10f;
        private static string[] healthEffectNamesCache;

        public static void EnsureSnapshot()
        {
            if (!IsAvailable || snapshotLoaded)
            {
                return;
            }
            ReloadSnapshotFromSource();
        }

        public static void SyncLatestFromSource(bool force = false)
        {
            if (!IsAvailable)
            {
                return;
            }
            if (snapshotLoaded && dirtyMask != DirtyMask.None)
            {
                return;
            }
            if (!force && snapshotLoaded && Time.unscaledTime - lastSnapshotSyncTime < 0.5f)
            {
                return;
            }
            ReloadSnapshotFromSource();
        }

        private static void ReloadSnapshotFromSource()
        {
            try
            {
                workingOverflow.Clear();
                if (overflowField?.GetValue(null) is IDictionary dict)
                {
                    foreach (DictionaryEntry entry in dict)
                    {
                        if (entry.Key is Type type && entry.Value is float value)
                        {
                            workingOverflow[type] = value;
                        }
                    }
                }
                overflowTypes.Clear();
                overflowTypes.AddRange(workingOverflow.Keys);
                overflowTypes.Sort(CompareNeedTypes);

                workingFoodStats = CloneFloatArray(foodStatsField?.GetValue(null), 5);
                for (int i = 0; i < workingDrainStats.Length; i++)
                {
                    workingDrainStats[i] = CloneFloatArray(drainStatsFields[i]?.GetValue(null), 2);
                }
                bool[] membership = membershipField?.GetValue(null) as bool[];
                workingMembership = membership != null
                    ? (bool[])membership.Clone()
                    : (memberEnumType != null ? new bool[Enum.GetValues(memberEnumType).Length] : Array.Empty<bool>());
                string[] disabling = disablingStringsField?.GetValue(null) as string[];
                int disablingCount = disableTypeEnum != null ? Enum.GetValues(disableTypeEnum).Length : 4;
                workingDisablingStrings = new string[disablingCount];
                for (int i = 0; i < workingDisablingStrings.Length; i++)
                {
                    workingDisablingStrings[i] = disabling != null && i < disabling.Length && disabling[i] != null
                        ? disabling[i]
                        : disablingSuffix;
                }
                membershipNames = memberEnumType != null ? Enum.GetNames(memberEnumType) : Array.Empty<string>();
                disablingTypeNames = disableTypeEnum != null ? Enum.GetNames(disableTypeEnum) : new[] { "Race", "Apparel", "Hediff", "Gene" };
                snapshotLoaded = true;
                lastSnapshotSyncTime = Time.unscaledTime;
            }
            catch (Exception ex)
            {
                lastSnapshotSyncTime = Time.unscaledTime;
                if (!snapshotWarningLogged)
                {
                    snapshotWarningLogged = true;
                    Log.Warning("[MoonLightQoL] Failed to read NeedBarOverflow settings snapshot: " + ex.Message);
                }
            }
        }

        private static int CompareNeedTypes(Type a, Type b)
        {
            string aName = a?.Name ?? string.Empty;
            string bName = b?.Name ?? string.Empty;
            int aOrder = OverflowOrder.TryGetValue(aName, out int ao) ? ao : 50;
            int bOrder = OverflowOrder.TryGetValue(bName, out int bo) ? bo : 50;
            int cmp = aOrder.CompareTo(bOrder);
            return cmp != 0 ? cmp : string.CompareOrdinal(aName, bName);
        }

        private static float[] CloneFloatArray(object raw, int fallbackLength)
        {
            if (raw is float[] source)
            {
                float[] copy = new float[source.Length];
                Array.Copy(source, copy, source.Length);
                return copy;
            }
            return new float[fallbackLength];
        }

        public static IReadOnlyList<Type> OverflowTypes
        {
            get
            {
                EnsureSnapshot();
                return overflowTypes;
            }
        }

        private static readonly Dictionary<Type, string> needDisplayNameCache = new Dictionary<Type, string>();

        public static string GetNeedDisplayName(Type type)
        {
            if (type == null)
            {
                return string.Empty;
            }
            if (needDisplayNameCache.TryGetValue(type, out string cached))
            {
                return cached;
            }
            string resolved = ResolveNeedDisplayName(type);
            if (!string.IsNullOrEmpty(resolved))
            {
                needDisplayNameCache[type] = resolved;
            }
            return resolved;
        }

        private static string ResolveNeedDisplayName(Type type)
        {
            try
            {
                if (needDefByTypeProperty?.GetValue(null) is IDictionary map && map[type] is NeedDef[] defs && defs.Length > 0)
                {
                    NeedDef def = defs[0];
                    if (def != null && !string.IsNullOrEmpty(def.label))
                    {
                        return def.LabelCap;
                    }
                }
            }
            catch (Exception)
            {
                // fall through to DefDatabase lookup
            }
            try
            {
                List<NeedDef> allDefs = DefDatabase<NeedDef>.AllDefsListForReading;
                if (allDefs != null)
                {
                    for (int i = 0; i < allDefs.Count; i++)
                    {
                        NeedDef def = allDefs[i];
                        if (def != null && def.needClass == type && !string.IsNullOrEmpty(def.label))
                        {
                            return def.LabelCap;
                        }
                    }
                }
            }
            catch (Exception)
            {
                // fall through
            }
            if (type.Name == "Need_Chemical" || type.Name == "Need_Chemical_Any")
            {
                return "MLQ.NboNeedChemical".Translate();
            }
            if (type.Name == "Need")
            {
                return "MLQ.NboNeedOther".Translate();
            }
            string name = type.Name;
            return name.StartsWith("Need_", StringComparison.Ordinal) ? name.Substring(5) : name;
        }

        public static float GetDefaultFoodStat(int index)
        {
            EnsureLoaded();
            if (foodDfltStatsField?.GetValue(null) is float[] dflt && index >= 0 && index < dflt.Length)
            {
                return dflt[index];
            }
            return index == 2 || index == 3 ? 1f : 0f;
        }

        public static float? GetDefaultDrainStat(int slot, int statIndex)
        {
            EnsureLoaded();
            if (slot < 0 || slot >= drainDfltStatsFields.Length || drainDfltStatsFields[slot] == null)
            {
                return null;
            }
            if (drainDfltStatsFields[slot].GetValue(null) is float[] dflt && statIndex >= 0 && statIndex < dflt.Length)
            {
                return dflt[statIndex];
            }
            return null;
        }

        public static float GetOverflowRaw(Type type)
        {
            EnsureSnapshot();
            if (type != null && workingOverflow.TryGetValue(type, out float value))
            {
                return value;
            }
            return -2f;
        }

        public static void SetOverflowRaw(Type type, float raw)
        {
            if (type == null)
            {
                return;
            }
            EnsureSnapshot();
            workingOverflow[type] = raw;
            MarkDirty(DirtyMask.Overflow);
        }

        public static void DecodeBoolValue(float raw, out bool enabled, out float level)
        {
            enabled = raw >= 0f;
            level = enabled ? raw : -raw - 1f;
        }

        public static float EncodeBoolValue(bool enabled, float level)
        {
            if (float.IsNaN(level) || float.IsInfinity(level))
            {
                level = 0f;
            }
            level = Mathf.Max(0f, level);
            return enabled ? level : -level - 1f;
        }

        public static int FoodStatCount => 5;

        public static float GetFoodStat(int index)
        {
            EnsureSnapshot();
            return workingFoodStats != null && index >= 0 && index < workingFoodStats.Length ? workingFoodStats[index] : 0f;
        }

        public static void SetFoodStat(int index, float value)
        {
            EnsureSnapshot();
            if (workingFoodStats == null || index < 0 || index >= workingFoodStats.Length)
            {
                return;
            }
            workingFoodStats[index] = value;
            MarkDirty(DirtyMask.Food);
        }

        public static int DrainSlotCount => workingDrainStats.Length;

        public static bool IsDrainSlotAvailable(int slot)
        {
            EnsureLoaded();
            return slot >= 0 && slot < drainStatsFields.Length && drainStatsFields[slot] != null;
        }

        public static string GetDrainNeedName(int slot)
        {
            if (slot < 0 || slot >= drainNeedTypes.Length)
            {
                return string.Empty;
            }
            return GetNeedDisplayName(drainNeedTypes[slot]);
        }

        public static float GetDrainStat(int slot, int statIndex)
        {
            EnsureSnapshot();
            if (slot < 0 || slot >= workingDrainStats.Length || workingDrainStats[slot] == null)
            {
                return -0.5f;
            }
            float[] values = workingDrainStats[slot];
            return statIndex >= 0 && statIndex < values.Length ? values[statIndex] : -0.5f;
        }

        public static void SetDrainStat(int slot, int statIndex, float raw)
        {
            EnsureSnapshot();
            if (slot < 0 || slot >= workingDrainStats.Length || workingDrainStats[slot] == null)
            {
                return;
            }
            float[] values = workingDrainStats[slot];
            if (statIndex < 0 || statIndex >= values.Length)
            {
                return;
            }
            values[statIndex] = raw;
            MarkDirty(DirtyMask.Drain);
        }

        public static int MembershipCount
        {
            get
            {
                EnsureSnapshot();
                return workingMembership != null ? workingMembership.Length : 0;
            }
        }

        public static string GetMembershipName(int index)
        {
            EnsureSnapshot();
            return membershipNames != null && index >= 0 && index < membershipNames.Length ? membershipNames[index] : index.ToString();
        }

        public static bool IsMembershipVisible(int index)
        {
            string name = GetMembershipName(index);
            if (name == "AllowPlayerMutants" || name == "AllowOtherMutants")
            {
                return ModsConfig.BiotechActive;
            }
            return true;
        }

        public static bool GetMembership(int index)
        {
            EnsureSnapshot();
            return workingMembership != null && index >= 0 && index < workingMembership.Length && workingMembership[index];
        }

        public static void SetMembership(int index, bool value)
        {
            EnsureSnapshot();
            if (workingMembership == null || index < 0 || index >= workingMembership.Length)
            {
                return;
            }
            workingMembership[index] = value;
            MarkDirty(DirtyMask.Membership);
        }

        public static int DisablingTypeCount
        {
            get
            {
                EnsureSnapshot();
                return workingDisablingStrings != null ? workingDisablingStrings.Length : 0;
            }
        }

        public static string GetDisablingTypeName(int index)
        {
            EnsureSnapshot();
            return disablingTypeNames != null && index >= 0 && index < disablingTypeNames.Length ? disablingTypeNames[index] : "Race";
        }

        public static bool IsDisablingEnabled(int index)
        {
            EnsureSnapshot();
            if (workingDisablingStrings == null || index < 0 || index >= workingDisablingStrings.Length)
            {
                return false;
            }
            string raw = workingDisablingStrings[index] ?? string.Empty;
            return !raw.EndsWith(disablingSuffix, StringComparison.Ordinal);
        }

        public static string GetDisablingText(int index)
        {
            EnsureSnapshot();
            if (workingDisablingStrings == null || index < 0 || index >= workingDisablingStrings.Length)
            {
                return string.Empty;
            }
            string raw = workingDisablingStrings[index] ?? string.Empty;
            if (raw.EndsWith(disablingSuffix, StringComparison.Ordinal))
            {
                return raw.Substring(0, Mathf.Max(0, raw.Length - disablingSuffix.Length));
            }
            return raw;
        }

        public static void SetDisabling(int index, bool enabled, string text)
        {
            EnsureSnapshot();
            if (workingDisablingStrings == null || index < 0 || index >= workingDisablingStrings.Length)
            {
                return;
            }
            text = (text ?? string.Empty).Replace('，', ',');
            string raw = enabled ? text : text + disablingSuffix;
            if (string.Equals(workingDisablingStrings[index], raw, StringComparison.Ordinal))
            {
                return;
            }
            workingDisablingStrings[index] = raw;
            MarkDirty(DirtyMask.Disabling);
        }

        public static bool HealthAffectHealth
        {
            get
            {
                EnsureLoaded();
                try
                {
                    return healthAffectProperty != null && (bool)healthAffectProperty.GetValue(null);
                }
                catch (Exception)
                {
                    return false;
                }
            }
        }

        public static bool HealthShowDetails
        {
            get
            {
                EnsureLoaded();
                try
                {
                    return healthShowDetailsField != null && (bool)healthShowDetailsField.GetValue(null);
                }
                catch (Exception)
                {
                    return false;
                }
            }
        }

        // ── 供睡眠 QoL 使用的只读数值接口（零反射/零快照重载热路径，不写入 NBO 设置）──
        private static float GetOverflowRawDirect(Type needType)
        {
            if (needType == null)
            {
                return 0f;
            }
            if (snapshotLoaded && workingOverflow.TryGetValue(needType, out float working))
            {
                return working;
            }
            IDictionary dict = cachedOverflowDict;
            if (dict == null && overflowField != null)
            {
                try
                {
                    dict = overflowField.GetValue(null) as IDictionary;
                    cachedOverflowDict = dict;
                }
                catch (Exception)
                {
                    return 0f;
                }
            }
            if (dict != null && dict.Contains(needType) && dict[needType] is float liveValue)
            {
                return liveValue;
            }
            return 0f;
        }

        public static float GetEffectiveMaxLevel(Need need)
        {
            if (need == null)
            {
                return 1f;
            }
            EnsureLoaded();
            if (!available)
            {
                return need.MaxLevel;
            }
            if (adjustedMaxLevelDelegate != null)
            {
                try
                {
                    float adjusted = adjustedMaxLevelDelegate(need);
                    if (!float.IsNaN(adjusted))
                    {
                        return float.IsPositiveInfinity(adjusted) ? adjusted : Mathf.Max(0.001f, adjusted);
                    }
                }
                catch (Exception)
                {
                    // fall through to local calculation
                }
            }
            float raw = GetOverflowRawDirect(need.GetType());
            if (raw > 0f)
            {
                bool canOverflow = true;
                if (canOverflowDelegate != null)
                {
                    try
                    {
                        canOverflow = canOverflowDelegate(need);
                    }
                    catch (Exception)
                    {
                        canOverflow = true;
                    }
                }
                if (canOverflow)
                {
                    float product = need.MaxLevel * raw;
                    return float.IsPositiveInfinity(product) ? product : Mathf.Max(0.001f, product);
                }
            }
            return Mathf.Max(0.001f, need.MaxLevel);
        }

        private static float GetRestDrainGainMultiplier(int statIndex)
        {
            if (!IsAvailable)
            {
                return 0f;
            }
            float[] stats = snapshotLoaded ? workingDrainStats[0] : cachedRestDrainStats;
            if (stats == null && drainStatsFields[0] != null)
            {
                try
                {
                    stats = drainStatsFields[0].GetValue(null) as float[];
                    cachedRestDrainStats = stats;
                }
                catch (Exception)
                {
                    return 0f;
                }
            }
            if (stats == null || statIndex < 0 || statIndex >= stats.Length)
            {
                return 0f;
            }
            float raw = stats[statIndex];
            DecodeBoolValue(raw, out bool enabled, out float level);
            if (!enabled || level <= 0f)
            {
                return 0f;
            }
            if (GetOverflowRawDirect(typeof(Need_Rest)) <= 0f)
            {
                return 0f;
            }
            return level;
        }

        public static float GetRestFastDrainMultiplier()
        {
            return GetRestDrainGainMultiplier(0);
        }

        public static float GetRestSlowGainMultiplier()
        {
            return GetRestDrainGainMultiplier(1);
        }

        public static float[,] GetHealthStatsReadOnlyCopy()
        {
            EnsureLoaded();
            try
            {
                if (healthStatsField?.GetValue(null) is float[,] source)
                {
                    int rows = source.GetLength(0);
                    int cols = source.GetLength(1);
                    float[,] copy = new float[rows, cols];
                    Array.Copy(source, copy, source.Length);
                    return copy;
                }
            }
            catch (Exception)
            {
                // read-only helper, ignore
            }
            return null;
        }

        public static string[] GetHealthEffectNames()
        {
            EnsureLoaded();
            if (healthEffectNamesCache != null)
            {
                return healthEffectNamesCache;
            }
            if (healthStatsType == null)
            {
                return Array.Empty<string>();
            }
            Type healthNameEnum = healthStatsType.GetNestedType("HealthName", BindingFlags.Public | BindingFlags.NonPublic);
            healthEffectNamesCache = healthNameEnum != null ? Enum.GetNames(healthNameEnum) : Array.Empty<string>();
            return healthEffectNamesCache;
        }

        private static void MarkDirty(DirtyMask group)
        {
            dirtyMask |= group;
            dirtyQuietUntilUnscaledTime = Time.unscaledTime + PendingWriteQuietSeconds;
        }

        public static void FlushPendingSaves(bool force = false)
        {
            if (!available || !snapshotLoaded || dirtyMask == DirtyMask.None)
            {
                return;
            }
            float now = Time.unscaledTime;
            if (!force && (now < dirtyQuietUntilUnscaledTime || now < nextFlushAttemptUnscaledTime))
            {
                return;
            }
            CommitWorkingState();
        }

        private static bool TryWriteStaticArrayInPlace<T>(FieldInfo liveField, FieldInfo dfltField, T[] source)
        {
            if (liveField == null || source == null)
            {
                return false;
            }
            T[] live = liveField.GetValue(null) as T[];
            if (live != null && live.Length == source.Length)
            {
                // .NET 10 RyuJIT 可能内联 static readonly 数组引用：原地 Copy 保证热路径立即生效；
                // 若 live 与 dflt 备份槽共享同一实例，必须确认已成功分离后再原地覆盖，避免污染恢复默认基准。
                if (dfltField != null)
                {
                    try
                    {
                        if (ReferenceEquals(live, dfltField.GetValue(null)))
                        {
                            bool replaced = StaticArraySlot.TryReplace(dfltField, (T[])live.Clone());
                            if (!replaced || ReferenceEquals(live, dfltField.GetValue(null)))
                            {
                                WarnOnce("dflt-clone-failed:" + dfltField.Name, "Could not detach shared NBO default backup array '" + dfltField.Name + "'; refusing in-place overwrite.");
                                return false;
                            }
                        }
                    }
                    catch (Exception ex)
                    {
                        WarnOnce("dflt-clone:" + dfltField.Name, "Could not detach NBO default backup array '" + dfltField.Name + "': " + ex.Message);
                        return false;
                    }
                }
                Array.Copy(source, live, source.Length);
                return true;
            }
            return StaticArraySlot.TryReplace(liveField, (T[])source.Clone());
        }

        private static void CommitWorkingState()
        {
            if (Scribe.mode != LoadSaveMode.Inactive)
            {
                nextFlushAttemptUnscaledTime = Time.unscaledTime + 0.5f;
                return;
            }
            bool ok = true;
            try
            {
                if ((dirtyMask & DirtyMask.Overflow) != 0)
                {
                    if (setOverflowMethod == null)
                    {
                        ok = false;
                    }
                    else
                    {
                        foreach (KeyValuePair<Type, float> pair in workingOverflow)
                        {
                            try
                            {
                                setOverflowMethod.Invoke(null, new object[] { pair.Key, pair.Value });
                            }
                            catch (Exception ex)
                            {
                                ok = false;
                                WarnOnce("set-overflow", "Could not set NeedBarOverflow overflow value for " + pair.Key?.Name + ": " + ex.Message);
                            }
                        }
                    }
                }

                if ((dirtyMask & DirtyMask.Food) != 0)
                {
                    if (foodStatsField == null || workingFoodStats == null)
                    {
                        ok = false;
                        WarnOnce("food-missing", "NeedBarOverflow foodStats field is unavailable; keeping dirty flag.");
                    }
                    else if (!TryWriteStaticArrayInPlace(foodStatsField, foodDfltStatsField, workingFoodStats))
                    {
                        ok = false;
                    }
                }

                if ((dirtyMask & DirtyMask.Drain) != 0)
                {
                    bool wroteAnyDrain = false;
                    for (int i = 0; i < workingDrainStats.Length; i++)
                    {
                        if (workingDrainStats[i] == null)
                        {
                            continue;
                        }
                        if (drainStatsFields[i] == null)
                        {
                            ok = false;
                            WarnOnce("drain-missing:" + i, "NeedBarOverflow drainStats field missing for index " + i + "; keeping dirty flag.");
                            continue;
                        }
                        if (!TryWriteStaticArrayInPlace(drainStatsFields[i], drainDfltStatsFields[i], workingDrainStats[i]))
                        {
                            ok = false;
                        }
                        else
                        {
                            wroteAnyDrain = true;
                            if (drainNeedTypes[i] == typeof(Need_Rest))
                            {
                                cachedRestDrainStats = drainStatsFields[i].GetValue(null) as float[];
                            }
                        }
                    }
                    if (!wroteAnyDrain && ok)
                    {
                        ok = false;
                        WarnOnce("drain-none", "No NeedBarOverflow drainStats targets were written; keeping dirty flag.");
                    }
                }

                if ((dirtyMask & DirtyMask.Membership) != 0)
                {
                    if (membershipField == null || workingMembership == null)
                    {
                        ok = false;
                        WarnOnce("membership-missing", "NeedBarOverflow membershipSetting field is unavailable; keeping dirty flag.");
                    }
                    else if (!TryWriteStaticArrayInPlace(membershipField, membershipDfltField, workingMembership))
                    {
                        ok = false;
                    }
                }

                if ((dirtyMask & DirtyMask.Disabling) != 0)
                {
                    if (disablingStringsField == null || workingDisablingStrings == null)
                    {
                        ok = false;
                        WarnOnce("disabling-missing", "NeedBarOverflow disablingDefs_str field is unavailable; keeping dirty flag.");
                    }
                    else if (!TryWriteStaticArrayInPlace(disablingStringsField, disablingDfltStringsField, workingDisablingStrings))
                    {
                        ok = false;
                    }
                    else
                    {
                        try
                        {
                            parseDisablingDefsMethod?.Invoke(null, null);
                        }
                        catch (Exception ex)
                        {
                            ok = false;
                            WarnOnce("parse-disabling", "Could not parse NeedBarOverflow disablingDefs: " + ex.Message);
                        }
                    }
                }

                try
                {
                    clearCacheMethod?.Invoke(null, null);
                }
                catch (Exception ex)
                {
                    WarnOnce("clear-cache", "Could not clear NeedBarOverflow CanOverflow cache: " + ex.Message);
                }

                bool wrote = false;
                try
                {
                    object modInstance = modInstanceProperty?.GetValue(null);
                    if (modInstance != null)
                    {
                        MethodInfo writeSettings = modInstance.GetType().GetMethod("WriteSettings", InstanceAny, null, Type.EmptyTypes, null);
                        if (writeSettings != null)
                        {
                            writeSettings.Invoke(modInstance, null);
                            wrote = true;
                        }
                    }
                }
                catch (Exception ex)
                {
                    ok = false;
                    WarnOnce("write-settings", "Could not write NeedBarOverflow settings: " + ex.Message);
                }
                if (!wrote)
                {
                    if (applyPatchesMethod == null)
                    {
                        ok = false;
                        WarnOnce("write-settings-missing", "NeedBarOverflow WriteSettings and ApplyPatches are unavailable; keeping dirty flag.");
                    }
                    else
                    {
                        try
                        {
                            applyPatchesMethod.Invoke(null, null);
                            ok = false;
                            WarnOnce("write-settings-fallback", "NeedBarOverflow WriteSettings unavailable; applied runtime patches only, keeping dirty flag.");
                        }
                        catch (Exception ex)
                        {
                            ok = false;
                            WarnOnce("apply-patches", "Could not apply NeedBarOverflow patches: " + ex.Message);
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                ok = false;
                WarnOnce("commit", "Failed to commit NeedBarOverflow settings: " + ex.Message);
            }

            if (ok)
            {
                dirtyMask = DirtyMask.None;
                nextFlushAttemptUnscaledTime = 0f;
                dirtyQuietUntilUnscaledTime = 0f;
            }
            else
            {
                nextFlushAttemptUnscaledTime = Time.unscaledTime + 1f;
            }
        }
    }
}
