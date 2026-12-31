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
        public static bool GetMaintenanceBool(string name)
        {
            EnsureLoaded();
            if (name == "__RomanceBlockAll")
            {
                return GetMaintenanceInt("RomanceGlobalMode") == 1;
            }
            if (name == "__BoomSlaughterOnly")
            {
                return GetMaintenanceInt("BoomAnimalExplosionMode") == 1;
            }
            if (name == "__BoomSuppressAll")
            {
                return GetMaintenanceInt("BoomAnimalExplosionMode") == 2;
            }
            PropertyInfo property = GetMaintenanceProperty(name);
            if (property != null && property.PropertyType == typeof(bool))
            {
                try
                {
                    return (bool)property.GetValue(null, null);
                }
                catch (Exception)
                {
                    return false;
                }
            }
            FieldInfo field = GetMaintenanceField(name);
            if (field == null || field.FieldType != typeof(bool) || maintenanceSettings == null)
            {
                return false;
            }
            try
            {
                return (bool)field.GetValue(maintenanceSettings);
            }
            catch (Exception)
            {
                return false;
            }
        }

        public static int GetMaintenanceInt(string name)
        {
            EnsureLoaded();
            PropertyInfo property = GetMaintenanceProperty(name);
            if (property != null && property.PropertyType == typeof(int))
            {
                try
                {
                    return (int)property.GetValue(null, null);
                }
                catch (Exception)
                {
                    return 0;
                }
            }
            FieldInfo field = GetMaintenanceField(name);
            if (field == null || field.FieldType != typeof(int) || maintenanceSettings == null)
            {
                return 0;
            }
            try
            {
                return (int)field.GetValue(maintenanceSettings);
            }
            catch (Exception)
            {
                return 0;
            }
        }

        public static bool SetMaintenanceBool(string name, bool value)
        {
            EnsureLoaded();
            if (name == "__RomanceBlockAll")
            {
                return SetMaintenanceInt("RomanceGlobalMode", value ? 1 : 0);
            }
            if (name == "__BoomSlaughterOnly")
            {
                return SetMaintenanceInt("BoomAnimalExplosionMode", value ? 1 : 0);
            }
            if (name == "__BoomSuppressAll")
            {
                return SetMaintenanceInt("BoomAnimalExplosionMode", value ? 2 : 0);
            }
            PropertyInfo property = GetMaintenanceProperty(name);
            if (property != null && property.PropertyType == typeof(bool) && property.CanWrite)
            {
                try
                {
                    property.SetValue(null, value, null);
                    return true;
                }
                catch (Exception ex)
                {
                    WarnOnce("maint-set:" + name, "Could not set ManyCats Toolbox maintenance setting " + name + ": " + ex.Message);
                    return false;
                }
            }
            if (maintenanceSettings == null)
            {
                return false;
            }
            FieldInfo field = GetMaintenanceField(name);
            if (field == null || field.FieldType != typeof(bool))
            {
                return false;
            }
            try
            {
                bool old = (bool)field.GetValue(maintenanceSettings);
                if (old == value)
                {
                    return true;
                }
                field.SetValue(maintenanceSettings, value);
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

        public static bool SetMaintenanceInt(string name, int value)
        {
            EnsureLoaded();
            PropertyInfo property = GetMaintenanceProperty(name);
            if (property != null && property.PropertyType == typeof(int) && property.CanWrite)
            {
                try
                {
                    property.SetValue(null, value, null);
                    return true;
                }
                catch (Exception ex)
                {
                    WarnOnce("maint-set:" + name, "Could not set ManyCats Toolbox maintenance setting " + name + ": " + ex.Message);
                    return false;
                }
            }
            if (maintenanceSettings == null)
            {
                return false;
            }
            FieldInfo field = GetMaintenanceField(name);
            if (field == null || field.FieldType != typeof(int))
            {
                return false;
            }
            try
            {
                int old = (int)field.GetValue(maintenanceSettings);
                if (old == value)
                {
                    return true;
                }
                field.SetValue(maintenanceSettings, value);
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

        private static bool WriteMaintenanceSettings()
        {
            if (!CanWriteSettingsSafely())
            {
                return false;
            }
            if (maintenanceInstance is Mod mod)
            {
                try
                {
                    mod.WriteSettings();
                    return true;
                }
                catch (Exception ex)
                {
                    WarnOnce("write-maint", "Could not write ManyCats Toolbox maintenance settings: " + ex.Message);
                    return false;
                }
            }
            WarnOnce("write-maint-missing", "ManyCats Toolbox maintenance mod instance is unavailable; settings were not saved.");
            return false;
        }

    }
}
