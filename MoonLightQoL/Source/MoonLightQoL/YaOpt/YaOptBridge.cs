using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using RimWorld;
using Verse;

namespace MoonLightQoL.YaOpt
{
    /// <summary>
    /// 对 sz.yaopt（Yet Another Optimizer）的只读反射桥与设置写入入口。
    /// 本模组不会自动修改任何 YaOpt 配置；所有写入均由用户在 YAOPT 页主动确认后发起。
    /// </summary>
    internal static class YaOptBridge
    {
        private const string PackageId = "sz.yaopt";
        private const BindingFlags StaticAny = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static;
        private const BindingFlags InstanceAny = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;

        private static readonly Dictionary<string, Type> typeCache = new Dictionary<string, Type>(StringComparer.Ordinal);
        private static readonly Dictionary<string, OptionInfo> optionsById = new Dictionary<string, OptionInfo>(StringComparer.Ordinal);

        private static bool lookupDone;
        private static bool startupCompleted;
        private static bool available;
        private static readonly Dictionary<string, bool> fastEnabledCache = new Dictionary<string, bool>(StringComparer.Ordinal);
        private static float fastCacheLastRefreshTime = -10f;
        private static Type modType;
        private static Type settingsType;
        private static Type optionType;
        private static PropertyInfo allOptimizationsProperty;
        private static PropertyInfo enabledProperty;
        private static object modInstance;
        private static object settingsInstance;
        private static MethodInfo writeSettingsMethod;
        private static bool optionsLoaded;
        private static string versionString = string.Empty;

        public static bool IsAvailable
        {
            get
            {
                EnsureLoaded();
                return available;
            }
        }

        public static string VersionString
        {
            get
            {
                EnsureLoaded();
                return versionString;
            }
        }

        public static void Initialize()
        {
            EnsureLoaded();
        }

        public static bool IsModPresent(string packageId, bool ignorePostfix = true)
        {
            try
            {
                return ModLister.GetActiveModWithIdentifier(packageId, ignorePostfix) != null;
            }
            catch (Exception)
            {
                return false;
            }
        }

        private static bool? projectEPresent;
        private static bool? replaceStuffPresent;
        private static bool? needBarOverflowPresent;
        private static bool? accelerationTorchPresent;

        public static bool IsProjectEPresent => projectEPresent ??= IsModPresent("natsuki.projecte");
        public static bool IsReplaceStuffPresent => replaceStuffPresent ??= (IsModPresent("memegoddess.replacestuff") || IsModPresent("uuugggg.replacestuff"));
        public static bool IsNeedBarOverflowPresent => needBarOverflowPresent ??= IsModPresent("amch.needbaroverflow");
        public static bool IsAccelerationTorchPresent => accelerationTorchPresent ??= IsAnyRunningModMatching("accelerationtorch", "acceleration torch", "acceleration_torch");

        public static bool IsAnyRunningModMatching(params string[] keywords)
        {
            if (keywords == null || keywords.Length == 0)
            {
                return false;
            }
            try
            {
                List<ModContentPack> mods = LoadedModManager.RunningModsListForReading;
                for (int i = 0; i < mods.Count; i++)
                {
                    ModContentPack pack = mods[i];
                    if (pack == null)
                    {
                        continue;
                    }
                    string id = pack.PackageId ?? string.Empty;
                    string name = string.Empty;
                    try
                    {
                        name = pack.ModMetaData?.Name ?? string.Empty;
                    }
                    catch (Exception)
                    {
                        name = string.Empty;
                    }
                    for (int k = 0; k < keywords.Length; k++)
                    {
                        string keyword = keywords[k];
                        if (string.IsNullOrEmpty(keyword))
                        {
                            continue;
                        }
                        if (id.IndexOf(keyword, StringComparison.OrdinalIgnoreCase) >= 0
                            || name.IndexOf(keyword, StringComparison.OrdinalIgnoreCase) >= 0)
                        {
                            return true;
                        }
                    }
                }
            }
            catch (Exception)
            {
                return false;
            }
            return false;
        }

        public static void MarkStartupComplete()
        {
            startupCompleted = true;
            EnsureLoaded();
            if (!available && !lookupDone)
            {
                lookupDone = true;
            }
        }

        public static void InvalidateFastOptionCache()
        {
            fastCacheLastRefreshTime = -10f;
            fastEnabledCache.Clear();
        }

        public static bool IsOptionEnabledFast(string settingId)
        {
            if (string.IsNullOrEmpty(settingId))
            {
                return false;
            }
            EnsureLoaded();
            if (!available)
            {
                return false;
            }
            float now = UnityEngine.Time.unscaledTime;
            if (now - fastCacheLastRefreshTime >= 1f)
            {
                fastCacheLastRefreshTime = now;
                fastEnabledCache.Clear();
            }
            if (fastEnabledCache.TryGetValue(settingId, out bool cached))
            {
                return cached;
            }
            bool enabled = IsOptionEnabled(settingId);
            fastEnabledCache[settingId] = enabled;
            return enabled;
        }

        private static void EnsureLoaded()
        {
            if (lookupDone || available)
            {
                return;
            }
            try
            {
                if (!IsModPresent(PackageId, true))
                {
                    lookupDone = true;
                    return;
                }
                modType ??= FindType("YaOpt.YaOptMod");
                settingsType ??= FindType("YaOpt.YaOptSettings");
                optionType ??= FindType("YaOpt.Settings.OptimizationOption");
                if (modType == null || settingsType == null || optionType == null)
                {
                    if (startupCompleted)
                    {
                        lookupDone = true;
                    }
                    // YaOpt assembly may still be loading when MoonLightQoL constructs; retry lazily.
                    return;
                }
                if (modInstance == null)
                {
                    modInstance = modType.GetProperty("Instance", StaticAny)?.GetValue(null);
                }
                if (settingsInstance == null && modInstance != null)
                {
                    settingsInstance = modType.GetProperty("Settings", InstanceAny)?.GetValue(modInstance);
                }
                if (settingsInstance == null)
                {
                    // YaOptGlobal.Settings is internal static; fallback only for reading.
                    Type globalType = FindType("YaOpt.YaOptGlobal");
                    settingsInstance = globalType?.GetField("Settings", StaticAny)?.GetValue(null);
                }
                if (settingsInstance == null)
                {
                    // YaOptMod constructor has not run yet; retry after mod loading finishes.
                    return;
                }
                allOptimizationsProperty = settingsType.GetProperty("AllOptimizations", InstanceAny);
                enabledProperty = optionType.GetProperty("Enabled", InstanceAny);
                writeSettingsMethod = modInstance != null
                    ? modInstance.GetType().GetMethod("WriteSettings", InstanceAny, null, Type.EmptyTypes, null)
                    : null;
                try
                {
                    Assembly assembly = modType.Assembly;
                    versionString = assembly.GetName().Version?.ToString() ?? string.Empty;
                }
                catch (Exception)
                {
                    versionString = string.Empty;
                }
                available = settingsInstance != null && allOptimizationsProperty != null && enabledProperty != null;
                lookupDone = available;
            }
            catch (Exception)
            {
                available = false;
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

        private sealed class OptionInfo
        {
            public string SettingId;
            public object Option;
            public PropertyInfo EnabledProperty;
            public PropertyInfo LockedOffProperty;
            public PropertyInfo RequiresRestartProperty;
            public PropertyInfo RuntimeSkipReasonProperty;
            public PropertyInfo NameProperty;
        }

        public struct OptionState
        {
            public bool Found;
            public bool Enabled;
            public bool LockedOff;
            public bool RequiresRestart;
            public string RuntimeSkipReason;
            public string Name;
        }

        private static void EnsureOptionIndex()
        {
            EnsureLoaded();
            if (optionsLoaded || !available)
            {
                return;
            }
            optionsLoaded = true;
            try
            {
                optionsById.Clear();
                object listObject = allOptimizationsProperty.GetValue(settingsInstance);
                if (!(listObject is IEnumerable enumerable))
                {
                    return;
                }
                PropertyInfo settingIdProperty = optionType.GetProperty("SettingId", InstanceAny);
                PropertyInfo lockedProperty = optionType.GetProperty("IsLockedOff", InstanceAny);
                PropertyInfo restartProperty = optionType.GetProperty("RequiresRestart", InstanceAny);
                PropertyInfo skipProperty = optionType.GetProperty("RuntimeSkipReason", InstanceAny);
                PropertyInfo nameProperty = optionType.GetProperty("Name", InstanceAny);
                foreach (object option in enumerable)
                {
                    if (option == null)
                    {
                        continue;
                    }
                    string settingId = settingIdProperty?.GetValue(option) as string;
                    if (string.IsNullOrEmpty(settingId))
                    {
                        continue;
                    }
                    optionsById[settingId] = new OptionInfo
                    {
                        SettingId = settingId,
                        Option = option,
                        EnabledProperty = enabledProperty,
                        LockedOffProperty = lockedProperty,
                        RequiresRestartProperty = restartProperty,
                        RuntimeSkipReasonProperty = skipProperty,
                        NameProperty = nameProperty
                    };
                }
            }
            catch (Exception)
            {
                optionsById.Clear();
            }
        }

        public static int TotalOptionCount
        {
            get
            {
                EnsureOptionIndex();
                return optionsById.Count;
            }
        }

        public static int EnabledOptionCount
        {
            get
            {
                EnsureOptionIndex();
                int count = 0;
                foreach (KeyValuePair<string, OptionInfo> pair in optionsById)
                {
                    if (GetOptionState(pair.Key).Enabled)
                    {
                        count++;
                    }
                }
                return count;
            }
        }

        public static bool TryGetOptionState(string settingId, out OptionState state)
        {
            EnsureOptionIndex();
            state = default;
            if (string.IsNullOrEmpty(settingId) || !optionsById.TryGetValue(settingId, out OptionInfo info))
            {
                return false;
            }
            try
            {
                state.Found = true;
                state.Enabled = info.EnabledProperty != null && (bool)info.EnabledProperty.GetValue(info.Option);
                state.LockedOff = info.LockedOffProperty != null && (bool)info.LockedOffProperty.GetValue(info.Option);
                state.RequiresRestart = info.RequiresRestartProperty != null && (bool)info.RequiresRestartProperty.GetValue(info.Option);
                state.RuntimeSkipReason = info.RuntimeSkipReasonProperty?.GetValue(info.Option) as string ?? string.Empty;
                state.Name = info.NameProperty?.GetValue(info.Option) as string ?? string.Empty;
                return true;
            }
            catch (Exception)
            {
                state = default;
                return false;
            }
        }

        public static OptionState GetOptionState(string settingId)
        {
            TryGetOptionState(settingId, out OptionState state);
            return state;
        }

        public static bool IsOptionEnabled(string settingId)
        {
            return TryGetOptionState(settingId, out OptionState state) && state.Enabled;
        }

        /// <summary>只在用户主动确认后调用：修改单个 YaOpt 选项并写入 YaOpt 自己的 ModSettings。</summary>
        public static bool TrySetOptionEnabled(string settingId, bool enabled, out bool requiresRestart)
        {
            requiresRestart = false;
            EnsureOptionIndex();
            if (!available || string.IsNullOrEmpty(settingId) || !optionsById.TryGetValue(settingId, out OptionInfo info))
            {
                return false;
            }
            if (writeSettingsMethod == null && modInstance != null)
            {
                writeSettingsMethod = modInstance.GetType().GetMethod("WriteSettings", InstanceAny, null, Type.EmptyTypes, null);
            }
            if (writeSettingsMethod == null || modInstance == null)
            {
                return false;
            }
            if (Scribe.mode != LoadSaveMode.Inactive || LongEventHandler.AnyEventNowOrWaiting)
            {
                Log.Warning("[MoonLightQoL] Deferred YaOpt option update for " + settingId + " because Scribe or a long event is active.");
                return false;
            }
            bool hadPrevious = false;
            bool previousValue = false;
            try
            {
                if (enabled && info.LockedOffProperty != null && (bool)info.LockedOffProperty.GetValue(info.Option))
                {
                    return false;
                }
                if (info.EnabledProperty == null || !info.EnabledProperty.CanWrite)
                {
                    return false;
                }
                previousValue = (bool)info.EnabledProperty.GetValue(info.Option);
                hadPrevious = true;
                requiresRestart = (info.RequiresRestartProperty != null && (bool)info.RequiresRestartProperty.GetValue(info.Option))
                    || IsRestartRequiredOption(settingId);
                info.EnabledProperty.SetValue(info.Option, enabled);
                bool readBack = (bool)info.EnabledProperty.GetValue(info.Option);
                if (readBack != enabled)
                {
                    fastEnabledCache[settingId] = readBack;
                    return false;
                }
                writeSettingsMethod.Invoke(modInstance, null);
                fastEnabledCache[settingId] = readBack;
                ReplaceStuffFrameCacheGuard.OnSettingChanged();
                return true;
            }
            catch (Exception ex)
            {
                if (hadPrevious && info.EnabledProperty != null && info.EnabledProperty.CanWrite)
                {
                    try
                    {
                        info.EnabledProperty.SetValue(info.Option, previousValue);
                        fastEnabledCache[settingId] = previousValue;
                    }
                    catch
                    {
                        fastEnabledCache.Remove(settingId);
                    }
                }
                else
                {
                    fastEnabledCache.Remove(settingId);
                }
                Log.Warning("[MoonLightQoL] Could not update YaOpt option " + settingId + ": " + ex.Message);
                return false;
            }
        }

        public static bool IsRestartRequiredOption(string settingId)
        {
            switch (settingId)
            {
                case "OptFastThingPhase":
                case "OptFastTickInterval":
                case "OptBedRestStatCache":
                case "OptSleepHediffCache":
                case "OptFastCurToil":
                case "OptJobDriverToilCache":
                case "OptMinifiedTickRate":
                    return true;
                default:
                    return false;
            }
        }
    }
}
