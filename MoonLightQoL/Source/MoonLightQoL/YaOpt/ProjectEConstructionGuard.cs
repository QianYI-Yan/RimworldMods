using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;

namespace MoonLightQoL.YaOpt
{
    public enum CompatGuardState
    {
        Inactive = 0,
        Active = 1,
        Degraded = 2
    }

    /// <summary>
    /// ProjectE 凝聚器建造供料兼容护栏（仅在 sz.yaopt + Natsuki.ProjectE 同时启用时生效）：
    /// 1) 用独立可达性检查替代可能被 YaOpt OptConstructDeliverResources 改写的 CanTouch/RCellFinder 路径；
    /// 2) HasJobOnThing 扫描阶段禁止 ProjectE 立即生成材料，只允许 JobOnThing/执行阶段走单一供料路径。
    /// </summary>
    internal static class ProjectEConstructionGuard
    {
        private const BindingFlags StaticAny = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static;

        [ThreadStatic]
        private static int scanDepth;

        private static bool installed;
        private static bool patchesApplied;
        private static Type utilityType;
        private static MethodInfo canSupplyBlueprintMethod;
        private static MethodInfo canSupplyFrameMethod;
        private static MethodInfo trySpawnMissingMethod;

        public static CompatGuardState State { get; private set; } = CompatGuardState.Inactive;
        public static string StatusDetail { get; private set; } = string.Empty;

        public static bool ModDetected => YaOptBridge.IsProjectEPresent;
        public static bool GuardEnabled => State == CompatGuardState.Active
            && (MoonLightQoLMod.Settings == null || MoonLightQoLMod.Settings.yaoptCompatProjectEConstructionGuard);
        public static bool PatchesApplied => patchesApplied;

        public static void Install(Harmony harmony)
        {
            if (installed)
            {
                return;
            }
            installed = true;
            try
            {
                if (!YaOptBridge.IsAvailable || !ModDetected)
                {
                    State = CompatGuardState.Inactive;
                    StatusDetail = string.Empty;
                    return;
                }
                utilityType = FindType("EquivalentExchange.EnergyCondenserConstructionUtility");
                if (utilityType == null)
                {
                    Degrade("ProjectE utility type not found");
                    return;
                }
                canSupplyBlueprintMethod = FindMethod(utilityType, "CanSupplyBlueprintResources", 2);
                canSupplyFrameMethod = FindMethod(utilityType, "CanSupplyFrameResources", 2);
                trySpawnMissingMethod = FindMethod(utilityType, "TrySpawnMissingConstructionResources", 4);
                MethodInfo tryGetPortableMethod = FindMethod(utilityType, "TryGetPortableConstructionRequest", 5);
                if (canSupplyBlueprintMethod == null || canSupplyFrameMethod == null || trySpawnMissingMethod == null)
                {
                    Degrade("ProjectE construction utility signatures changed");
                    return;
                }

                MethodInfo blueprintHasJob = typeof(WorkGiver_ConstructDeliverResourcesToBlueprints).GetMethod(
                    "HasJobOnThing",
                    BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance,
                    null,
                    new[] { typeof(Pawn), typeof(Thing), typeof(bool) },
                    null);
                MethodInfo frameHasJob = typeof(WorkGiver_ConstructDeliverResourcesToFrames).GetMethod(
                    "HasJobOnThing",
                    BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance,
                    null,
                    new[] { typeof(Pawn), typeof(Thing), typeof(bool) },
                    null);
                MethodInfo resourceDeliver = typeof(WorkGiver_ConstructDeliverResources).GetMethod(
                    "ResourceDeliverJobFor",
                    BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance,
                    null,
                    new[] { typeof(Pawn), typeof(IConstructible), typeof(bool), typeof(bool) },
                    null);
                if (blueprintHasJob == null || frameHasJob == null || resourceDeliver == null)
                {
                    Degrade("Vanilla construction workgiver signatures changed");
                    return;
                }

                Patch(harmony, canSupplyBlueprintMethod, prefix: nameof(CanSupplyBlueprintPrefix));
                Patch(harmony, canSupplyFrameMethod, prefix: nameof(CanSupplyFramePrefix));
                Patch(harmony, trySpawnMissingMethod, prefix: nameof(TrySpawnMissingPrefix));
                if (tryGetPortableMethod != null)
                {
                    Patch(harmony, tryGetPortableMethod, prefix: nameof(TryGetPortablePrefix));
                }
                Patch(harmony, blueprintHasJob, prefix: nameof(ScanPrefix), finalizer: nameof(ScanFinalizer), prefixPriority: Priority.First);
                Patch(harmony, frameHasJob, prefix: nameof(ScanPrefix), finalizer: nameof(ScanFinalizer), prefixPriority: Priority.First);
                Patch(harmony, resourceDeliver, postfix: nameof(ResourceDeliverPostfix), postfixPriority: Priority.Last);

                patchesApplied = true;
                State = CompatGuardState.Active;
                StatusDetail = "active";
            }
            catch (Exception ex)
            {
                Degrade(ex.GetType().Name + ": " + ex.Message);
            }
        }

        private static void Degrade(string detail)
        {
            patchesApplied = false;
            State = CompatGuardState.Degraded;
            StatusDetail = detail ?? string.Empty;
            try
            {
                Log.Warning("[MoonLightQoL] ProjectEConstructionGuard degraded: " + StatusDetail);
            }
            catch (Exception)
            {
                // ignore logging failure
            }
        }

        private static Type FindType(string fullName)
        {
            try
            {
                Assembly[] assemblies = AppDomain.CurrentDomain.GetAssemblies();
                for (int i = 0; i < assemblies.Length; i++)
                {
                    try
                    {
                        Type found = assemblies[i].GetType(fullName, false);
                        if (found != null)
                        {
                            return found;
                        }
                    }
                    catch (Exception)
                    {
                        // continue searching
                    }
                }
            }
            catch (Exception)
            {
                // ignore
            }
            return null;
        }

        private static MethodInfo FindMethod(Type type, string name, int paramCount, BindingFlags flags = StaticAny)
        {
            if (type == null)
            {
                return null;
            }
            try
            {
                MethodInfo[] methods = type.GetMethods(flags);
                for (int i = 0; i < methods.Length; i++)
                {
                    MethodInfo method = methods[i];
                    if (method.Name == name && method.GetParameters().Length == paramCount)
                    {
                        return method;
                    }
                }
            }
            catch (Exception)
            {
                // ignore
            }
            return null;
        }

        private static MethodInfo PatchMethod(string name)
        {
            return typeof(ProjectEConstructionGuard).GetMethod(name, BindingFlags.Static | BindingFlags.NonPublic);
        }

        private static void Patch(Harmony harmony, MethodInfo target, string prefix = null, string postfix = null, string finalizer = null, int? postfixPriority = null, int? prefixPriority = null)
        {
            if (target == null)
            {
                return;
            }
            HarmonyMethod prefixMethod = null;
            if (!string.IsNullOrEmpty(prefix))
            {
                MethodInfo method = PatchMethod(prefix);
                if (method != null)
                {
                    prefixMethod = new HarmonyMethod(method);
                    if (prefixPriority.HasValue)
                    {
                        prefixMethod.priority = prefixPriority.Value;
                    }
                }
            }
            HarmonyMethod postfixMethod = null;
            if (!string.IsNullOrEmpty(postfix))
            {
                MethodInfo method = PatchMethod(postfix);
                if (method != null)
                {
                    postfixMethod = new HarmonyMethod(method);
                    if (postfixPriority.HasValue)
                    {
                        postfixMethod.priority = postfixPriority.Value;
                    }
                }
            }
            HarmonyMethod finalizerMethod = null;
            if (!string.IsNullOrEmpty(finalizer))
            {
                MethodInfo method = PatchMethod(finalizer);
                if (method != null)
                {
                    finalizerMethod = new HarmonyMethod(method);
                }
            }
            harmony.Patch(target, prefixMethod, postfixMethod, null, finalizerMethod);
        }

        private static void ScanPrefix(ref int __state)
        {
            scanDepth++;
            __state = 1;
        }

        private static Exception ScanFinalizer(Exception __exception, int __state)
        {
            if (__state > 0 && scanDepth > 0)
            {
                scanDepth--;
            }
            return __exception;
        }

        private static bool CanSupplyBlueprintPrefix(Pawn pawn, Blueprint blueprint, ref bool __result)
        {
            if (!GuardEnabled)
            {
                return true;
            }
            if (!HasReliableReach(pawn, blueprint))
            {
                __result = false;
                return false;
            }
            return true;
        }

        private static bool CanSupplyFramePrefix(Pawn pawn, Frame frame, ref bool __result)
        {
            if (!GuardEnabled)
            {
                return true;
            }
            if (!HasReliableReach(pawn, frame))
            {
                __result = false;
                return false;
            }
            return true;
        }

        private static bool TrySpawnMissingPrefix(Pawn pawn, IConstructible constructible, Dictionary<ThingDef, int> missingResources, ref Thing spawned, ref bool __result)
        {
            if (!GuardEnabled)
            {
                return true;
            }
            if (scanDepth > 0 || !HasReliableReach(pawn, constructible as Thing))
            {
                spawned = null;
                __result = false;
                return false;
            }
            return true;
        }

        private static bool TryGetPortablePrefix(Pawn pawn, IConstructible constructible, object[] __args, ref bool __result)
        {
            if (!GuardEnabled)
            {
                return true;
            }
            if (scanDepth > 0 || !HasReliableReach(pawn, constructible as Thing))
            {
                if (__args != null && __args.Length >= 5)
                {
                    __args[3] = null;
                    __args[4] = 0;
                }
                __result = false;
                return false;
            }
            return true;
        }

        private static void ResourceDeliverPostfix(Pawn pawn, IConstructible c, ref Job __result)
        {
            if (!GuardEnabled || __result == null)
            {
                return;
            }
            if (!YaOptBridge.IsOptionEnabledFast("OptConstructDeliverResources"))
            {
                return;
            }
            if (!HasReliableReach(pawn, c as Thing))
            {
                __result = null;
            }
        }

        /// <summary>
        /// 独立于 YaOpt 改写路径的有效接触格检查：先用单次 Touch 可达快速否决，再校验自身格或八向邻格。
        /// </summary>
        private static bool HasReliableReach(Pawn pawn, Thing target)
        {
            if (pawn == null || target == null || target.Destroyed || !target.Spawned)
            {
                return false;
            }
            Map map = target.Map;
            if (map == null || pawn.Map != map)
            {
                return false;
            }
            try
            {
                if (!pawn.CanReach(target, PathEndMode.Touch, Danger.Deadly))
                {
                    return false;
                }
                foreach (IntVec3 self in target.OccupiedRect())
                {
                    if (!self.InBounds(map) || !self.WalkableBy(map, pawn))
                    {
                        continue;
                    }
                    if (pawn.CanReach(self, PathEndMode.OnCell, Danger.Deadly))
                    {
                        return true;
                    }
                }
                foreach (IntVec3 cell in GenAdj.CellsAdjacent8Way(target))
                {
                    if (!cell.InBounds(map))
                    {
                        continue;
                    }
                    if (!cell.WalkableBy(map, pawn))
                    {
                        continue;
                    }
                    if (!pawn.CanReach(cell, PathEndMode.OnCell, Danger.Deadly))
                    {
                        continue;
                    }
                    if (!ReachabilityImmediate.CanReachImmediate(cell, target, map, PathEndMode.Touch, pawn))
                    {
                        continue;
                    }
                    return true;
                }
            }
            catch (Exception)
            {
                return false;
            }
            return false;
        }
    }
}
