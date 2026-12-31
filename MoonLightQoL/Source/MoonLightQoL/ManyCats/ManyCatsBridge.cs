using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using RimWorld;
using UnityEngine;
using Verse;

namespace MoonLightQoL.ManyCats
{
    /// <summary>
    /// 对 ManyCats Toolbox Continued 的反射桥接：只读写其 ModSettings 并调用其自身刷新方法，
    /// 不修改其程序集或源码。未安装 ManyCats 时全部 API 安全返回 false / 默认值。
    /// </summary>
    internal static partial class ManyCatsBridge
    {
        private const BindingFlags StaticAny = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static;
        private const BindingFlags InstanceAny = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;

        private static readonly HashSet<string> AdditionsFields = new HashSet<string>(StringComparer.Ordinal)
        {
            "enableFertileBlackSoil",
            "enableRoofTreePlanting",
            "enableFullDeconstructRefund",
            "enableHayNeverRots"
        };

        private static readonly HashSet<string> ChunkHaulFields = new HashSet<string>(StringComparer.Ordinal)
        {
            "enableAutomaticChunkHauling",
            "autoHaulNaturalChunks",
            "autoHaulSteelSlag",
            "autoChunkHaulWholeMap"
        };

        private static readonly Dictionary<string, Type> typeCache = new Dictionary<string, Type>(StringComparer.Ordinal);
        private static readonly Dictionary<string, FieldInfo> mainFieldCache = new Dictionary<string, FieldInfo>(StringComparer.Ordinal);
        private static readonly Dictionary<string, FieldInfo> maintenanceFieldCache = new Dictionary<string, FieldInfo>(StringComparer.Ordinal);
        private static readonly Dictionary<string, PropertyInfo> maintenancePropertyCache = new Dictionary<string, PropertyInfo>(StringComparer.Ordinal);
        private static readonly HashSet<string> warnedMissing = new HashSet<string>(StringComparer.Ordinal);

        private static bool typeLookupDone;
        private static Type mainModType;
        private static Type mainSettingsType;
        private static Type maintenanceModType;
        private static Type maintenanceSettingsType;
        private static object mainInstance;
        private static object mainSettings;
        private static object maintenanceInstance;
        private static object maintenanceSettings;
        private static bool mainDirty;
        private static float nextFlushAttemptUnscaledTime;
        private static float mainDirtyQuietUntilUnscaledTime;
        private static bool maintenanceDirty;
        private static float nextMaintenanceFlushAttemptUnscaledTime;
        private static float maintenanceDirtyQuietUntilUnscaledTime;
        private static readonly HashSet<string> pendingMainSideEffectFields = new HashSet<string>(StringComparer.Ordinal);
        private const float PendingWriteQuietSeconds = 0.4f;

        public static bool IsAvailable
        {
            get
            {
                EnsureLoaded();
                return mainSettings != null;
            }
        }

        public static Type MainSettingsType
        {
            get
            {
                EnsureLoaded();
                return mainSettingsType;
            }
        }

        public static Type MaintenanceSettingsType
        {
            get
            {
                EnsureLoaded();
                return maintenanceSettingsType;
            }
        }

        public static void Initialize()
        {
            EnsureLoaded();
        }

        private static float lastTypeLookupAttemptRealtime = -10f;

        private static void EnsureLoaded()
        {
            if (!typeLookupDone)
            {
                float now = UnityEngine.Time.realtimeSinceStartup;
                if (now - lastTypeLookupAttemptRealtime >= 2f)
                {
                    lastTypeLookupAttemptRealtime = now;
                    mainModType = FindType("ManyCatsToolbox.ManyCatsToolboxMod");
                    mainSettingsType = FindType("ManyCatsToolbox.ManyCatsToolboxSettings");
                    maintenanceModType = FindType("ManyCatsToolbox.Maintenance.MaintenanceMod");
                    maintenanceSettingsType = FindType("ManyCatsToolbox.Maintenance.MaintenanceSettings");
                    if (mainModType != null || maintenanceModType != null)
                    {
                        typeLookupDone = true;
                    }
                }
            }
            if (mainModType != null)
            {
                if (mainInstance == null)
                {
                    mainInstance = mainModType.GetField("Instance", StaticAny)?.GetValue(null);
                }
                if (mainSettings == null)
                {
                    mainSettings = mainModType.GetField("Settings", StaticAny)?.GetValue(null);
                }
            }
            if (maintenanceModType != null)
            {
                if (maintenanceInstance == null)
                {
                    maintenanceInstance = maintenanceModType.GetField("Instance", StaticAny)?.GetValue(null);
                }
                if (maintenanceSettings == null)
                {
                    maintenanceSettings = maintenanceModType.GetField("Settings", StaticAny)?.GetValue(null);
                }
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

        private static Type FindTypeBySimpleName(string simpleName)
        {
            if (typeCache.TryGetValue(simpleName, out Type cached))
            {
                return cached;
            }
            Type found = null;
            try
            {
                Assembly[] assemblies = AppDomain.CurrentDomain.GetAssemblies();
                for (int i = 0; i < assemblies.Length && found == null; i++)
                {
                    Assembly assembly = assemblies[i];
                    string name = assembly.GetName().Name;
                    if (name == null || !name.StartsWith("ManyCatsToolbox", StringComparison.OrdinalIgnoreCase))
                    {
                        continue;
                    }
                    Type[] types;
                    try
                    {
                        types = assembly.GetTypes();
                    }
                    catch (ReflectionTypeLoadException ex)
                    {
                        types = ex.Types;
                    }
                    catch (Exception)
                    {
                        continue;
                    }
                    if (types == null)
                    {
                        continue;
                    }
                    for (int j = 0; j < types.Length; j++)
                    {
                        Type type = types[j];
                        if (type != null && string.Equals(type.Name, simpleName, StringComparison.Ordinal))
                        {
                            found = type;
                            break;
                        }
                    }
                }
            }
            catch (Exception)
            {
                found = null;
            }
            typeCache[simpleName] = found;
            return found;
        }

        private static FieldInfo GetMainField(string name)
        {
            EnsureLoaded();
            if (mainSettingsType == null)
            {
                return null;
            }
            if (mainFieldCache.TryGetValue(name, out FieldInfo cached))
            {
                return cached;
            }
            FieldInfo field = mainSettingsType.GetField(name, InstanceAny);
            if (field == null && warnedMissing.Add("main:" + name))
            {
                Log.Warning("[MoonLightQoL] ManyCats Toolbox settings field not found: " + name);
            }
            mainFieldCache[name] = field;
            return field;
        }

        private static FieldInfo GetMaintenanceField(string name)
        {
            EnsureLoaded();
            if (maintenanceSettingsType == null)
            {
                return null;
            }
            if (maintenanceFieldCache.TryGetValue(name, out FieldInfo cached))
            {
                return cached;
            }
            FieldInfo field = maintenanceSettingsType.GetField(name, InstanceAny);
            if (field == null && warnedMissing.Add("maintenance:" + name))
            {
                Log.Warning("[MoonLightQoL] ManyCats Toolbox maintenance settings field not found: " + name);
            }
            maintenanceFieldCache[name] = field;
            return field;
        }

        private static PropertyInfo GetMaintenanceProperty(string name)
        {
            EnsureLoaded();
            if (maintenanceModType == null)
            {
                return null;
            }
            if (maintenancePropertyCache.TryGetValue(name, out PropertyInfo cached))
            {
                return cached;
            }
            PropertyInfo property = maintenanceModType.GetProperty(name, StaticAny);
            maintenancePropertyCache[name] = property;
            return property;
        }

        public static bool GetMainBool(string name)
        {
            EnsureLoaded();
            if (mainSettings == null)
            {
                return false;
            }
            FieldInfo field = GetMainField(name);
            if (field == null || field.FieldType != typeof(bool))
            {
                return false;
            }
            try
            {
                return (bool)field.GetValue(mainSettings);
            }
            catch (Exception)
            {
                return false;
            }
        }

        public static int GetMainInt(string name)
        {
            EnsureLoaded();
            if (mainSettings == null)
            {
                return 0;
            }
            FieldInfo field = GetMainField(name);
            if (field == null || field.FieldType != typeof(int))
            {
                return 0;
            }
            try
            {
                return (int)field.GetValue(mainSettings);
            }
            catch (Exception)
            {
                return 0;
            }
        }

        public static float GetMainFloat(string name)
        {
            EnsureLoaded();
            if (mainSettings == null)
            {
                return 0f;
            }
            FieldInfo field = GetMainField(name);
            if (field == null || field.FieldType != typeof(float))
            {
                return 0f;
            }
            try
            {
                return (float)field.GetValue(mainSettings);
            }
            catch (Exception)
            {
                return 0f;
            }
        }

        public static bool SetMainBool(string name, bool value)
        {
            EnsureLoaded();
            if (mainSettings == null)
            {
                return false;
            }
            FieldInfo field = GetMainField(name);
            if (field == null || field.FieldType != typeof(bool))
            {
                return false;
            }
            bool old;
            try
            {
                old = (bool)field.GetValue(mainSettings);
            }
            catch (Exception)
            {
                return false;
            }
            if (old == value)
            {
                return true;
            }

            if (AdditionsFields.Contains(name))
            {
                MethodInfo apiMethod = FindStaticMethod("ManyCatsToolbox.ManyCatsToolboxSettingsApi", "Set" + PascalCase(name), typeof(bool));
                if (apiMethod != null)
                {
                    try
                    {
                        apiMethod.Invoke(null, new object[] { value });
                        bool applied = GetMainBool(name) == value;
                        if (applied)
                        {
                            if (name == "enableRoofTreePlanting")
                            {
                                InvokeStaticByFullName("ManyCatsToolbox.ContinuedAdditions.RoofTreeFeature", "ApplyCurrentSetting");
                            }
                            return true;
                        }
                        WarnOnce("additions:" + name, "ManyCats Toolbox rejected Additions setting change: " + name);
                        return false;
                    }
                    catch (Exception ex)
                    {
                        WarnOnce("additions-ex:" + name, "ManyCats Toolbox Additions setter failed for " + name + ": " + ex.Message);
                        return false;
                    }
                }
            }

            try
            {
                field.SetValue(mainSettings, value);
            }
            catch (Exception ex)
            {
                WarnOnce("main-set:" + name, "Could not set ManyCats Toolbox setting " + name + ": " + ex.Message);
                return false;
            }
            if (!WriteMainSettings())
            {
                try
                {
                    field.SetValue(mainSettings, old);
                }
                catch (Exception)
                {
                    // ignored
                }
                return false;
            }
            RunMainSideEffects(name);
            return true;
        }

        public static bool SetMainInt(string name, int value)
        {
            EnsureLoaded();
            if (mainSettings == null)
            {
                return false;
            }
            FieldInfo field = GetMainField(name);
            if (field == null || field.FieldType != typeof(int))
            {
                return false;
            }
            int old;
            try
            {
                old = (int)field.GetValue(mainSettings);
            }
            catch (Exception)
            {
                return false;
            }
            if (old == value)
            {
                return true;
            }
            try
            {
                field.SetValue(mainSettings, value);
            }
            catch (Exception ex)
            {
                WarnOnce("main-set:" + name, "Could not set ManyCats Toolbox setting " + name + ": " + ex.Message);
                return false;
            }
            if (!WriteMainSettings())
            {
                try
                {
                    field.SetValue(mainSettings, old);
                }
                catch (Exception)
                {
                    // ignored
                }
                return false;
            }
            RunMainSideEffects(name);
            return true;
        }

        public static void SetMainIntDeferred(string name, int value)
        {
            EnsureLoaded();
            if (mainSettings == null)
            {
                return;
            }
            FieldInfo field = GetMainField(name);
            if (field == null || field.FieldType != typeof(int))
            {
                return;
            }
            try
            {
                if ((int)field.GetValue(mainSettings) == value)
                {
                    return;
                }
                field.SetValue(mainSettings, value);
                if (!string.IsNullOrEmpty(name))
                {
                    pendingMainSideEffectFields.Add(name);
                }
                MarkMainDirtyScheduled();
            }
            catch (Exception ex)
            {
                WarnOnce("main-set:" + name, "Could not set ManyCats Toolbox setting " + name + ": " + ex.Message);
            }
        }

        public static void SetMainFloatDeferred(string name, float value)
        {
            EnsureLoaded();
            if (mainSettings == null)
            {
                return;
            }
            FieldInfo field = GetMainField(name);
            if (field == null || field.FieldType != typeof(float))
            {
                return;
            }
            try
            {
                if (Mathf.Abs((float)field.GetValue(mainSettings) - value) < 0.0001f)
                {
                    return;
                }
                field.SetValue(mainSettings, value);
                if (!string.IsNullOrEmpty(name))
                {
                    pendingMainSideEffectFields.Add(name);
                }
                MarkMainDirtyScheduled();
            }
            catch (Exception ex)
            {
                WarnOnce("main-set:" + name, "Could not set ManyCats Toolbox setting " + name + ": " + ex.Message);
            }
        }

        public static object GetMainValue(string name)
        {
            EnsureLoaded();
            if (mainSettings == null)
            {
                return null;
            }
            FieldInfo field = GetMainField(name);
            if (field == null)
            {
                return null;
            }
            try
            {
                return field.GetValue(mainSettings);
            }
            catch (Exception)
            {
                return null;
            }
        }

        public static object GetMaintenanceValue(string name)
        {
            EnsureLoaded();
            if (maintenanceSettings == null)
            {
                return null;
            }
            FieldInfo field = GetMaintenanceField(name);
            if (field == null)
            {
                return null;
            }
            try
            {
                return field.GetValue(maintenanceSettings);
            }
            catch (Exception)
            {
                return null;
            }
        }

        public static bool SetMainValue(string name, object value)
        {
            EnsureLoaded();
            if (mainSettings == null)
            {
                return false;
            }
            FieldInfo field = GetMainField(name);
            if (field == null || !TryConvertValue(field.FieldType, value, out object converted))
            {
                return false;
            }
            try
            {
                object old = field.GetValue(mainSettings);
                if (Equals(old, converted))
                {
                    return true;
                }
                field.SetValue(mainSettings, converted);
                if (!WriteMainSettings())
                {
                    field.SetValue(mainSettings, old);
                    return false;
                }
                RunMainSideEffects(name);
                return true;
            }
            catch (Exception ex)
            {
                WarnOnce("main-set:" + name, "Could not set ManyCats Toolbox setting " + name + ": " + ex.Message);
                return false;
            }
        }

        public static bool SetMainValueDeferred(string name, object value)
        {
            EnsureLoaded();
            if (mainSettings == null)
            {
                return false;
            }
            FieldInfo field = GetMainField(name);
            if (field == null || !TryConvertValue(field.FieldType, value, out object converted))
            {
                return false;
            }
            try
            {
                object old = field.GetValue(mainSettings);
                if (Equals(old, converted))
                {
                    return true;
                }
                field.SetValue(mainSettings, converted);
                if (!string.IsNullOrEmpty(name))
                {
                    pendingMainSideEffectFields.Add(name);
                }
                MarkMainDirtyScheduled();
                return true;
            }
            catch (Exception ex)
            {
                WarnOnce("main-set:" + name, "Could not set ManyCats Toolbox setting " + name + ": " + ex.Message);
                return false;
            }
        }

        public static bool SetMaintenanceValue(string name, object value)
        {
            EnsureLoaded();
            if (maintenanceSettings == null)
            {
                return false;
            }
            FieldInfo field = GetMaintenanceField(name);
            if (field == null || !TryConvertValue(field.FieldType, value, out object converted))
            {
                return false;
            }
            try
            {
                object old = field.GetValue(maintenanceSettings);
                if (Equals(old, converted))
                {
                    return true;
                }
                field.SetValue(maintenanceSettings, converted);
                if (!WriteMaintenanceSettings())
                {
                    field.SetValue(maintenanceSettings, old);
                    return false;
                }
                return true;
            }
            catch (Exception ex)
            {
                WarnOnce("maint-set:" + name, "Could not set ManyCats Toolbox maintenance setting " + name + ": " + ex.Message);
                return false;
            }
        }

        public static bool SetMaintenanceValueDeferred(string name, object value)
        {
            EnsureLoaded();
            if (maintenanceSettings == null)
            {
                return false;
            }
            FieldInfo field = GetMaintenanceField(name);
            if (field == null || !TryConvertValue(field.FieldType, value, out object converted))
            {
                return false;
            }
            try
            {
                object old = field.GetValue(maintenanceSettings);
                if (Equals(old, converted))
                {
                    return true;
                }
                field.SetValue(maintenanceSettings, converted);
                MarkMaintenanceDirtyScheduled();
                return true;
            }
            catch (Exception ex)
            {
                WarnOnce("maint-set:" + name, "Could not set ManyCats Toolbox maintenance setting " + name + ": " + ex.Message);
                return false;
            }
        }

        private static bool TryConvertValue(Type targetType, object value, out object converted)
        {
            converted = null;
            if (targetType == null || value == null)
            {
                return false;
            }
            if (targetType.IsInstanceOfType(value))
            {
                converted = value;
                return true;
            }
            try
            {
                if (targetType == typeof(bool) && value is bool)
                {
                    converted = value;
                    return true;
                }
                if (targetType == typeof(int) && value is int)
                {
                    converted = value;
                    return true;
                }
                if (targetType == typeof(float) && value is float)
                {
                    converted = value;
                    return true;
                }
                if (targetType == typeof(string) && value is string)
                {
                    converted = value;
                    return true;
                }
                if (targetType.IsEnum && value is string text)
                {
                    converted = Enum.Parse(targetType, text, true);
                    return true;
                }
                if (targetType.IsEnum && value is int intValue)
                {
                    converted = Enum.ToObject(targetType, intValue);
                    return true;
                }
            }
            catch (Exception)
            {
                converted = null;
            }
            return false;
        }

        public static void MarkMainDirty()
        {
            MarkMainDirtyScheduled();
        }

        private static void MarkMainDirtyScheduled()
        {
            mainDirty = true;
            mainDirtyQuietUntilUnscaledTime = Time.unscaledTime + PendingWriteQuietSeconds;
        }

        private static void MarkMaintenanceDirtyScheduled()
        {
            maintenanceDirty = true;
            maintenanceDirtyQuietUntilUnscaledTime = Time.unscaledTime + PendingWriteQuietSeconds;
        }

        private static bool CanWriteSettingsSafely()
        {
            if (Scribe.mode != LoadSaveMode.Inactive)
            {
                return false;
            }
            if (LongEventHandler.AnyEventNowOrWaiting)
            {
                return false;
            }
            return true;
        }

        public static void FlushPendingSaves(bool force = false)
        {
            float now = Time.unscaledTime;
            if (!CanWriteSettingsSafely())
            {
                if (mainDirty)
                {
                    nextFlushAttemptUnscaledTime = now + 0.5f;
                }
                if (maintenanceDirty)
                {
                    nextMaintenanceFlushAttemptUnscaledTime = now + 0.5f;
                }
                if (force && (mainDirty || maintenanceDirty))
                {
                    WarnOnce("write-deferred-scribe", "Deferred ManyCats Toolbox settings flush because Scribe or a long event is active.");
                }
                return;
            }
            if (mainDirty && (force || (now >= mainDirtyQuietUntilUnscaledTime && now >= nextFlushAttemptUnscaledTime)))
            {
                if (WriteMainSettings())
                {
                    mainDirty = false;
                    nextFlushAttemptUnscaledTime = 0f;
                    mainDirtyQuietUntilUnscaledTime = 0f;
                    FlushPendingMainSideEffects();
                }
                else
                {
                    nextFlushAttemptUnscaledTime = now + 1f;
                }
            }
            if (maintenanceDirty && (force || (now >= maintenanceDirtyQuietUntilUnscaledTime && now >= nextMaintenanceFlushAttemptUnscaledTime)))
            {
                if (WriteMaintenanceSettings())
                {
                    maintenanceDirty = false;
                    nextMaintenanceFlushAttemptUnscaledTime = 0f;
                    maintenanceDirtyQuietUntilUnscaledTime = 0f;
                }
                else
                {
                    nextMaintenanceFlushAttemptUnscaledTime = now + 1f;
                }
            }
        }

        private static void FlushPendingMainSideEffects()
        {
            if (pendingMainSideEffectFields.Count == 0)
            {
                return;
            }
            var names = new List<string>(pendingMainSideEffectFields);
            pendingMainSideEffectFields.Clear();
            for (int i = 0; i < names.Count; i++)
            {
                RunMainSideEffects(names[i]);
            }
        }

        private static bool WriteMainSettings()
        {
            if (!CanWriteSettingsSafely())
            {
                return false;
            }
            if (mainInstance is Mod mod)
            {
                try
                {
                    mod.WriteSettings();
                    return true;
                }
                catch (Exception ex)
                {
                    WarnOnce("write-main", "Could not write ManyCats Toolbox main settings: " + ex.Message);
                    return false;
                }
            }
            WarnOnce("write-main-missing", "ManyCats Toolbox main mod instance is unavailable; settings were not saved.");
            return false;
        }

        private static MethodInfo FindStaticMethod(string typeName, string methodName, params Type[] parameterTypes)
        {
            Type type = FindType(typeName);
            if (type == null)
            {
                return null;
            }
            return type.GetMethod(methodName, StaticAny, null, parameterTypes, null);
        }

        private static string PascalCase(string name)
        {
            if (string.IsNullOrEmpty(name))
            {
                return name;
            }
            return char.ToUpperInvariant(name[0]) + name.Substring(1);
        }

        private static void WarnOnce(string key, string message)
        {
            if (warnedMissing.Add(key))
            {
                Log.Warning("[MoonLightQoL] " + message);
            }
        }
    }
}
