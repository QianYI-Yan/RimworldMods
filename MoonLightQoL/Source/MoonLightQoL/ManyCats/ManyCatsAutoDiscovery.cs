using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using Verse;

namespace MoonLightQoL.ManyCats
{
    internal sealed class ManyCatsAutoField
    {
        public string Name;
        public Type FieldType;
        public int Tab;
        public bool Maintenance;
    }

    /// <summary>
    /// 自动适配 ManyCats Toolbox 的设置：
    /// 1) 反射枚举其 Main / Maintenance settings 的公共字段；
    /// 2) 解析 ManyCats 自身设置页绘制方法的 IL，自动判断新字段原本属于哪个页签；
    /// 3) 通过命名约定（MCT_Settings_&lt;Field&gt; / _Tooltip）查找其本地化文本；
    /// 4) 对未在显式适配表中的新增字段生成通用控件（开关 / 数字或文本输入 / 枚举循环）。
    /// 未安装 ManyCats 或字段类型暂不支持时安全跳过。
    /// </summary>
    internal static class ManyCatsAutoDiscovery
    {
        private const BindingFlags DeclaredStaticAny = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.DeclaredOnly;
        private const BindingFlags DeclaredInstanceAny = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.DeclaredOnly;

        private static readonly HashSet<string> MainExcludedFields = new HashSet<string>(StringComparer.Ordinal)
        {
            "settingsTabIndex",
            "mctcMainSettingsSchemaVersion",
            "colonistGroupShortcutMigrationVersion",
            "colonistGroupShortcutChords",
            "colonistGroupSelectionChords",
            "rangeFinderCustomColors",
            "enableNoBoomAnimalDeathExplosion",
            "enableCenterDropToRegularDrop",
            "enableNoRandomColonistRelations",
            "enableNoRandomGlobalPawnRelations"
        };

        private static readonly HashSet<string> MaintenanceExcludedFields = new HashSet<string>(StringComparer.Ordinal)
        {
            "mctcMaintenanceSettingsSchemaVersion",
            "enableGlobalRomanceControl",
            "boomModeInitialized",
            "raidFilterInitialized",
            "globalNoRandomRelationsInitialized",
            "relationshipSettingsInitialized"
        };

        private static readonly Dictionary<short, OpCode> OpCodesByValue = BuildOpCodeMap();
        private static Dictionary<string, int> mainFieldTabs;
        private static Dictionary<string, int> maintenanceFieldTabs;
        private static bool mapsBuilt;

        public static int MappedFieldCount
        {
            get
            {
                EnsureMaps();
                return (mainFieldTabs?.Count ?? 0) + (maintenanceFieldTabs?.Count ?? 0);
            }
        }

        public static List<ManyCatsAutoField> DiscoverUnmappedFields(bool maintenance, HashSet<string> curatedNames)
        {
            EnsureMaps();
            Type settingsType = maintenance ? ManyCatsBridge.MaintenanceSettingsType : ManyCatsBridge.MainSettingsType;
            if (settingsType == null)
            {
                return new List<ManyCatsAutoField>();
            }
            FieldInfo[] fields = settingsType.GetFields(DeclaredInstanceAny);
            Array.Sort(fields, (a, b) => a.MetadataToken.CompareTo(b.MetadataToken));
            Dictionary<string, int> tabMap = maintenance ? maintenanceFieldTabs : mainFieldTabs;
            HashSet<string> excluded = maintenance ? MaintenanceExcludedFields : MainExcludedFields;
            var result = new List<ManyCatsAutoField>();
            for (int i = 0; i < fields.Length; i++)
            {
                FieldInfo field = fields[i];
                if (field == null || field.IsStatic || field.IsLiteral || field.IsInitOnly || field.IsDefined(typeof(NonSerializedAttribute), false))
                {
                    continue;
                }
                if (field.IsDefined(typeof(UnsavedAttribute), true))
                {
                    continue;
                }
                // 仅自动收集公共可写实例字段，避免把第三方运行时缓存 / 私有内部状态当成用户设置暴露。
                if (!field.IsPublic)
                {
                    continue;
                }
                string name = field.Name;
                if (string.IsNullOrEmpty(name) || name.StartsWith("<", StringComparison.Ordinal) || name.Contains("k__BackingField"))
                {
                    continue;
                }
                if (excluded.Contains(name) || (curatedNames != null && curatedNames.Contains(name)))
                {
                    continue;
                }
                if (!IsSupportedType(field.FieldType))
                {
                    continue;
                }
                int tab = 1;
                if (tabMap != null && tabMap.TryGetValue(name, out int mappedTab))
                {
                    tab = mappedTab;
                }
                result.Add(new ManyCatsAutoField
                {
                    Name = name,
                    FieldType = field.FieldType,
                    Tab = tab,
                    Maintenance = maintenance
                });
            }
            return result;
        }

        public static void ResolveAutoKeys(string fieldName, out string labelKey, out string tooltipKey)
        {
            labelKey = null;
            tooltipKey = null;
            if (string.IsNullOrEmpty(fieldName))
            {
                return;
            }
            string pascal = char.ToUpperInvariant(fieldName[0]) + fieldName.Substring(1);
            var candidates = new List<string>(4);
            candidates.Add("MCT_Settings_" + pascal);
            if (fieldName.StartsWith("enable", StringComparison.Ordinal) && fieldName.Length > 6)
            {
                string withoutEnable = fieldName.Substring(6);
                candidates.Add("MCT_Settings_" + char.ToUpperInvariant(withoutEnable[0]) + withoutEnable.Substring(1));
            }
            if (fieldName.StartsWith("disable", StringComparison.Ordinal) && fieldName.Length > 7)
            {
                string withoutDisable = fieldName.Substring(7);
                candidates.Add("MCT_Settings_" + char.ToUpperInvariant(withoutDisable[0]) + withoutDisable.Substring(1));
            }
            candidates.Add("MCT_" + pascal);

            for (int i = 0; i < candidates.Count; i++)
            {
                string candidate = candidates[i];
                if (!candidate.CanTranslate())
                {
                    continue;
                }
                labelKey = candidate;
                break;
            }
            if (labelKey == null)
            {
                return;
            }
            string[] tooltipSuffixes = { "_Tooltip", "_Tip" };
            for (int i = 0; i < tooltipSuffixes.Length; i++)
            {
                string candidate = labelKey + tooltipSuffixes[i];
                if (candidate.CanTranslate())
                {
                    tooltipKey = candidate;
                    return;
                }
            }
        }

        public static string HumanizeFieldName(string fieldName)
        {
            if (string.IsNullOrEmpty(fieldName))
            {
                return fieldName ?? string.Empty;
            }
            string name = fieldName;
            if (name.StartsWith("enable", StringComparison.Ordinal) && name.Length > 6)
            {
                name = name.Substring(6);
            }
            else if (name.StartsWith("disable", StringComparison.Ordinal) && name.Length > 7)
            {
                name = name.Substring(7);
            }
            var builder = new System.Text.StringBuilder(name.Length + 8);
            for (int i = 0; i < name.Length; i++)
            {
                char c = name[i];
                if (i > 0 && char.IsUpper(c) && !char.IsUpper(name[i - 1]) && name[i - 1] != '_')
                {
                    builder.Append(' ');
                }
                builder.Append(c == '_' ? ' ' : c);
            }
            string result = builder.ToString().Trim();
            if (result.Length > 0)
            {
                result = char.ToUpperInvariant(result[0]) + result.Substring(1);
            }
            return result;
        }

        private static void EnsureMaps()
        {
            if (mapsBuilt)
            {
                return;
            }
            mapsBuilt = true;
            mainFieldTabs = new Dictionary<string, int>(StringComparer.Ordinal);
            maintenanceFieldTabs = new Dictionary<string, int>(StringComparer.Ordinal);
            try
            {
                Type mainMod = AccessTools.TypeByName("ManyCatsToolbox.ManyCatsToolboxMod");
                Type mainSettings = ManyCatsBridge.MainSettingsType;
                ScanTypeByMethodRules(mainMod, mainSettings, mainFieldTabs, ResolveMainDrawTab);
                ScanTypeByMethodRules(AccessTools.TypeByName("ManyCatsToolbox.Features.RangeFinderFeature"), mainSettings, mainFieldTabs, name => name == "DrawSettings" ? 0 : -1);
                ScanTypeByMethodRules(AccessTools.TypeByName("ManyCatsToolbox.Features.Dialog_ColonistGroupShortcuts"), mainSettings, mainFieldTabs, name => name == "DrawPortraitControls" ? 1 : -1);

                Type maintenanceSettings = ManyCatsBridge.MaintenanceSettingsType;
                ScanTypeByMethodRules(AccessTools.TypeByName("ManyCatsToolbox.Maintenance.MaintenanceSettingsUiPatch"), maintenanceSettings, maintenanceFieldTabs, ResolveMaintenanceDrawTab);
                ScanTypeByMethodRules(AccessTools.TypeByName("ManyCatsToolbox.Maintenance.Dialog_MctExtraFeatures"), maintenanceSettings, maintenanceFieldTabs, name => name == "DoWindowContents" ? 3 : -1);
                ScanTypeByMethodRules(AccessTools.TypeByName("ManyCatsToolbox.Maintenance.Dialog_RelationControlManager"), maintenanceSettings, maintenanceFieldTabs, name => name == "DoWindowContents" ? 1 : -1);
            }
            catch (Exception ex)
            {
                Log.Warning("[MoonLightQoL] ManyCats auto-discovery scan failed (falling back to QoL tab for new fields): " + ex.Message);
            }
        }

        private static int ResolveMainDrawTab(string methodName)
        {
            if (string.IsNullOrEmpty(methodName) || !methodName.StartsWith("Draw", StringComparison.Ordinal))
            {
                return -1;
            }
            if (methodName.IndexOf("Combat", StringComparison.OrdinalIgnoreCase) >= 0
                || methodName.IndexOf("Raid", StringComparison.OrdinalIgnoreCase) >= 0
                || methodName.IndexOf("Boom", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return 0;
            }
            if (methodName.IndexOf("Dlc", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return 2;
            }
            if (methodName.IndexOf("Extra", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return 3;
            }
            if (methodName.IndexOf("Qol", StringComparison.OrdinalIgnoreCase) >= 0
                || methodName.IndexOf("BuildLogistics", StringComparison.OrdinalIgnoreCase) >= 0
                || methodName.IndexOf("BuildMaterial", StringComparison.OrdinalIgnoreCase) >= 0
                || methodName.IndexOf("PumpSpeed", StringComparison.OrdinalIgnoreCase) >= 0
                || methodName.IndexOf("CustomSkill", StringComparison.OrdinalIgnoreCase) >= 0
                || methodName.IndexOf("HomeFloor", StringComparison.OrdinalIgnoreCase) >= 0
                || methodName.IndexOf("EnemyRunAndGun", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return 1;
            }
            return -1;
        }

        private static int ResolveMaintenanceDrawTab(string methodName)
        {
            if (string.IsNullOrEmpty(methodName))
            {
                return -1;
            }
            if (methodName.IndexOf("Combat", StringComparison.OrdinalIgnoreCase) >= 0
                || methodName.IndexOf("Raid", StringComparison.OrdinalIgnoreCase) >= 0
                || methodName.IndexOf("Boom", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return 0;
            }
            if (methodName.IndexOf("Extra", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return 3;
            }
            if (methodName.IndexOf("Qol", StringComparison.OrdinalIgnoreCase) >= 0
                || methodName.IndexOf("Relation", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return 1;
            }
            return -1;
        }

        private static void ScanTypeByMethodRules(
            Type type,
            Type settingsType,
            Dictionary<string, int> tabs,
            Func<string, int> resolveTab)
        {
            if (type == null || settingsType == null)
            {
                return;
            }
            MethodInfo[] methods = type.GetMethods(DeclaredStaticAny | DeclaredInstanceAny);
            for (int i = 0; i < methods.Length; i++)
            {
                MethodInfo method = methods[i];
                if (method == null || method.IsAbstract || method.IsGenericMethodDefinition)
                {
                    continue;
                }
                int tab = resolveTab(method.Name);
                if (tab < 0)
                {
                    continue;
                }
                CollectFieldRefs(method, settingsType, tab, tabs);
            }
        }

        private static void CollectFieldRefs(MethodBase method, Type settingsType, int tab, Dictionary<string, int> tabs)
        {
            MethodBody body;
            try
            {
                body = method.GetMethodBody();
            }
            catch (Exception)
            {
                return;
            }
            byte[] il = body?.GetILAsByteArray();
            if (il == null || il.Length == 0)
            {
                return;
            }
            Module module = method.Module;
            Type[] typeArgs = method.DeclaringType != null && method.DeclaringType.IsGenericType
                ? method.DeclaringType.GetGenericArguments()
                : null;
            Type[] methodArgs = method.IsGenericMethod ? method.GetGenericArguments() : null;
            int pos = 0;
            while (pos < il.Length)
            {
                ushort code = il[pos++];
                if (code == 0xFE && pos < il.Length)
                {
                    code = (ushort)(0xFE00 | il[pos++]);
                }
                if (!OpCodesByValue.TryGetValue((short)code, out OpCode opCode))
                {
                    return;
                }
                int operandSize = GetOperandSize(opCode.OperandType, il, pos);
                if (operandSize < 0 || pos + operandSize > il.Length)
                {
                    return;
                }
                if (opCode.OperandType == OperandType.InlineField && operandSize == 4)
                {
                    try
                    {
                        int token = BitConverter.ToInt32(il, pos);
                        FieldInfo field = module.ResolveField(token, typeArgs, methodArgs);
                        if (field != null && field.DeclaringType == settingsType)
                        {
                            if (!tabs.ContainsKey(field.Name))
                            {
                                tabs[field.Name] = tab;
                            }
                        }
                    }
                    catch (Exception)
                    {
                        // ignore malformed/unresolvable tokens
                    }
                }
                pos += operandSize;
            }
        }

        private static int GetOperandSize(OperandType operandType, byte[] il, int pos)
        {
            switch (operandType)
            {
                case OperandType.InlineNone:
                    return 0;
                case OperandType.ShortInlineBrTarget:
                case OperandType.ShortInlineI:
                case OperandType.ShortInlineVar:
                    return 1;
                case OperandType.InlineVar:
                    return 2;
                case OperandType.InlineBrTarget:
                case OperandType.InlineField:
                case OperandType.InlineI:
                case OperandType.InlineMethod:
                case OperandType.InlineSig:
                case OperandType.InlineString:
                case OperandType.InlineTok:
                case OperandType.InlineType:
                case OperandType.ShortInlineR:
                    return 4;
                case OperandType.InlineI8:
                case OperandType.InlineR:
                    return 8;
                case OperandType.InlineSwitch:
                    if (pos + 4 > il.Length)
                    {
                        return -1;
                    }
                    int count = BitConverter.ToInt32(il, pos);
                    if (count < 0 || pos + 4 + count * 4L > il.Length)
                    {
                        return -1;
                    }
                    return 4 + count * 4;
                default:
                    return -1;
            }
        }

        private static Dictionary<short, OpCode> BuildOpCodeMap()
        {
            var map = new Dictionary<short, OpCode>();
            FieldInfo[] fields = typeof(OpCodes).GetFields(BindingFlags.Public | BindingFlags.Static);
            for (int i = 0; i < fields.Length; i++)
            {
                if (fields[i].GetValue(null) is OpCode opCode)
                {
                    map[(short)opCode.Value] = opCode;
                }
            }
            return map;
        }

        private static bool IsSupportedType(Type type)
        {
            return type == typeof(bool)
                || type == typeof(int)
                || type == typeof(float)
                || type == typeof(string)
                || (type != null && type.IsEnum);
        }
    }
}
