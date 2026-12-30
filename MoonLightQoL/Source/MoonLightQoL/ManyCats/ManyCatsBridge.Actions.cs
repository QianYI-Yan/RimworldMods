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
        public static IList GetRangeFinderColors(bool createIfNull = false)
        {
            EnsureLoaded();
            if (mainSettings == null)
            {
                return null;
            }
            FieldInfo field = GetMainField("rangeFinderCustomColors");
            if (field == null)
            {
                return null;
            }
            try
            {
                object value = field.GetValue(mainSettings);
                if (value is IList list)
                {
                    return list;
                }
                if (value == null && createIfNull)
                {
                    var created = new List<Color>();
                    field.SetValue(mainSettings, created);
                    return created;
                }
            }
            catch (Exception ex)
            {
                WarnOnce("colors", "Could not access ManyCats Toolbox Range Finder colors: " + ex.Message);
            }
            return null;
        }

        public static bool InvokeEnableAllFeatures()
        {
            EnsureLoaded();
            if (mainModType == null || mainSettings == null)
            {
                return false;
            }
            MethodInfo method = mainModType.GetMethod("EnableAllFeatures", StaticAny);
            if (method == null)
            {
                WarnOnce("enable-all", "ManyCats Toolbox EnableAllFeatures method not found.");
                return false;
            }
            try
            {
                method.Invoke(null, null);
                bool saved = WriteMainSettings();
                if (!saved)
                {
                    MarkMainDirty();
                }
                HighFrequencySync();
                return saved;
            }
            catch (Exception ex)
            {
                WarnOnce("enable-all-ex", "Could not invoke ManyCats Toolbox EnableAllFeatures: " + ex.Message);
                return false;
            }
        }

        public static bool OpenManyCatsDialog(string typeName, params object[] args)
        {
            Type type = FindTypeBySimpleName(typeName);
            if (type == null || Find.WindowStack == null)
            {
                WarnOnce("dialog:" + typeName, "ManyCats Toolbox dialog not found: " + typeName);
                return false;
            }
            try
            {
                object instance = Activator.CreateInstance(
                    type,
                    BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic,
                    null,
                    args ?? Array.Empty<object>(),
                    null);
                if (instance is Window window)
                {
                    Find.WindowStack.Add(window);
                    return true;
                }
            }
            catch (Exception ex)
            {
                WarnOnce("dialog-ex:" + typeName, "Could not open ManyCats Toolbox dialog " + typeName + ": " + ex.Message);
            }
            return false;
        }

        private static void RunMainSideEffects(string name)
        {
            bool handled = false;
            switch (name)
            {
                case "enableRangeFinder":
                case "rangeFinderHoldKey":
                case "rangeFinderMouseKey":
                    InvokeStaticByFullName("ManyCatsToolbox.Features.RangeFinderFeature", "Reset");
                    handled = true;
                    break;
                case "enableChunkStacking75":
                    InvokeStaticByFullName("ManyCatsToolbox.Features.ChunkStackLimitFeature", "ApplyCurrentSettingToDefs");
                    handled = true;
                    break;
                case "enableAnyStoneChunkToSpecificBlocks":
                    InvokeStaticByFullName("ManyCatsToolbox.Features.AnyStoneChunkToSpecificBlocksFeature", "ApplyCurrentSettingToDefs");
                    handled = true;
                    break;
                case "enableSteamGeyserMinifiable":
                    InvokeStaticByFullName("ManyCatsToolbox.Features.SteamGeyserMinifiableFeature", "ApplyCurrentSettingToDefs");
                    handled = true;
                    break;
                case "enableSpecialTreesIgnoreBuildingProximity":
                    InvokeStaticByFullName("ManyCatsToolbox.Features.SpecialTreesIgnoreBuildingProximityFeature", "ApplyCurrentSettingToDefs");
                    handled = true;
                    break;
                case "enableExplosionProofBridges":
                    InvokeStaticByFullName("ManyCatsToolbox.Features.BridgeExplosionProtectionFeature", "ApplyCurrentSettingToDefs");
                    handled = true;
                    break;
                case "enableDisablePsychicWhispers":
                case "enableDisableSolarFlare":
                    InvokeStaticByFullName("ManyCatsToolbox.Features.DisableRandomEventsFeatureUtility", "CleanupBlockedConditions");
                    handled = true;
                    break;
                case "enableEmergencyLockdown":
                    InvokeStaticByFullName("ManyCatsToolbox.Features.EmergencySystem", "SettingChanged");
                    handled = true;
                    break;
                case "enableMechResurrectionRememberGroup":
                    InvokeStaticByFullName("ManyCatsToolbox.Features.MechGroupMemoryFeature", "SettingsChanged");
                    handled = true;
                    break;
                case "enableGrassFloorBeautyBoost":
                    InvokeStaticByFullName("ManyCatsToolbox.Features.GrassFloorBeautyFeature", "ApplyCurrentSettingToDefs");
                    handled = true;
                    break;
            }
            if (ChunkHaulFields.Contains(name))
            {
                InvokeStaticByFullName("ManyCatsToolbox.Features.ChunkAutoHaulFeature", "ApplySettings");
                handled = true;
            }
            if (!handled)
            {
                TryInvokeConventionSideEffect(name);
            }
            HighFrequencySync();
        }

        /// <summary>
        /// 对 ManyCats 后续新增、未在显式映射表中的设置按命名约定寻找对应的刷新方法：
        /// enableFooBar → ManyCatsToolbox.Features.FooBarFeature.ApplyCurrentSettingToDefs / ApplySettings 等。
        /// 找不到时静默跳过，不影响设置字段本身的保存。
        /// </summary>
        private static void TryInvokeConventionSideEffect(string fieldName)
        {
            if (string.IsNullOrEmpty(fieldName))
            {
                return;
            }
            string baseName = fieldName;
            if (baseName.StartsWith("enable", StringComparison.Ordinal) && baseName.Length > 6)
            {
                baseName = baseName.Substring(6);
            }
            else if (baseName.StartsWith("disable", StringComparison.Ordinal) && baseName.Length > 7)
            {
                baseName = baseName.Substring(7);
            }
            if (string.IsNullOrEmpty(baseName))
            {
                return;
            }
            string typeSimpleName = char.ToUpperInvariant(baseName[0]) + baseName.Substring(1) + "Feature";
            Type featureType = FindTypeBySimpleName(typeSimpleName);
            if (featureType == null)
            {
                return;
            }
            string[] candidateMethods = { "ApplyCurrentSettingToDefs", "ApplySettings", "SettingChanged", "SettingsChanged" };
            for (int i = 0; i < candidateMethods.Length; i++)
            {
                MethodInfo method = featureType.GetMethod(candidateMethods[i], StaticAny, null, Type.EmptyTypes, null);
                if (method == null)
                {
                    continue;
                }
                try
                {
                    method.Invoke(null, null);
                }
                catch (Exception ex)
                {
                    WarnOnce("auto-side:" + typeSimpleName, "ManyCats Toolbox auto side effect failed for " + typeSimpleName + "." + candidateMethods[i] + ": " + ex.Message);
                }
                return;
            }
        }

        private static void HighFrequencySync()
        {
            InvokeStaticByFullName("ManyCatsToolbox.HighFrequencyPatchManager", "SyncNow");
        }

        private static void InvokeStaticByFullName(string typeName, string methodName)
        {
            Type type = FindType(typeName);
            if (type == null)
            {
                return;
            }
            MethodInfo method = type.GetMethod(methodName, StaticAny, null, Type.EmptyTypes, null);
            if (method == null)
            {
                WarnOnce("method:" + typeName + "." + methodName, "ManyCats Toolbox method not found: " + typeName + "." + methodName);
                return;
            }
            try
            {
                method.Invoke(null, null);
            }
            catch (Exception ex)
            {
                WarnOnce("method-ex:" + typeName + "." + methodName, "ManyCats Toolbox method failed: " + typeName + "." + methodName + ": " + ex.Message);
            }
        }

    }
}
