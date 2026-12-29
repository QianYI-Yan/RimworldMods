using System.Collections.Generic;
using HarmonyLib;
using MoonLightQoL.SleepQoL;
using RimWorld;
using Verse;
using Verse.AI;

namespace MoonLightQoL.Patches
{
    [HarmonyPatch(typeof(RestUtility), "WakeThreshold")]
    [HarmonyAfter("amch.needbaroverflow")]
    public static class Patch_RestUtility_WakeThreshold_SleepQoL
    {
        [HarmonyPostfix]
        private static void Postfix(Pawn p, ref float __result)
        {
            SleepQoLManager.ModifyWakeThreshold(p, ref __result);
        }
    }

    [HarmonyPatch(typeof(RestUtility), "FallAsleepMaxLevel")]
    [HarmonyAfter("amch.needbaroverflow")]
    public static class Patch_RestUtility_FallAsleepMaxLevel_SleepQoL
    {
        [HarmonyPostfix]
        private static void Postfix(Pawn p, ref float __result)
        {
            SleepQoLManager.ModifyFallAsleepMaxLevel(p, ref __result);
        }
    }

    [HarmonyPatch(typeof(RestUtility), nameof(RestUtility.ShouldWakeUp))]
    [HarmonyAfter("amch.needbaroverflow")]
    public static class Patch_RestUtility_ShouldWakeUp_SleepQoL
    {
        [HarmonyPostfix]
        private static void Postfix(Pawn pawn, ref bool __result)
        {
            if (SleepQoLManager.TryGetShouldWakeUpOverride(pawn, out bool shouldWake))
            {
                __result = shouldWake;
            }
        }
    }

    [HarmonyPatch(typeof(RestUtility), nameof(RestUtility.CanFallAsleep))]
    [HarmonyAfter("amch.needbaroverflow")]
    public static class Patch_RestUtility_CanFallAsleep_SleepQoL
    {
        [HarmonyPostfix]
        private static void Postfix(Pawn pawn, ref bool __result)
        {
            if (!__result)
            {
                return;
            }
            if (SleepQoLManager.TryGetCanFallAsleepOverride(pawn, out bool canSleep))
            {
                __result = canSleep;
            }
        }
    }

    [HarmonyPatch(typeof(JobGiver_GetRest), nameof(JobGiver_GetRest.GetPriority))]
    [HarmonyAfter("amch.needbaroverflow")]
    public static class Patch_JobGiver_GetRest_GetPriority_SleepQoL
    {
        [HarmonyPostfix]
        private static void Postfix(Pawn pawn, ref float __result)
        {
            if (SleepQoLManager.TryGetRestPriorityOverride(pawn, out float priority))
            {
                __result = priority;
            }
        }
    }

    [HarmonyPatch(typeof(JobGiver_GetRest), "TryGiveJob")]
    [HarmonyAfter("amch.needbaroverflow")]
    public static class Patch_JobGiver_GetRest_TryGiveJob_SleepQoL
    {
        [HarmonyPostfix]
        private static void Postfix(Pawn pawn, ref Job __result)
        {
            if (__result != null)
            {
                return;
            }
            if (SleepQoLManager.TryGiveQoLSleepJob(pawn, out Job job))
            {
                __result = job;
            }
        }
    }

    [HarmonyPatch(typeof(JobGiver_Work), nameof(JobGiver_Work.GetPriority))]
    [HarmonyAfter("amch.needbaroverflow")]
    public static class Patch_JobGiver_Work_GetPriority_SleepQoL
    {
        [HarmonyPostfix]
        private static void Postfix(Pawn pawn, ref float __result)
        {
            if (__result <= 0f)
            {
                return;
            }
            if (SleepQoLManager.TryGetWorkPriorityOverride(pawn, out float priority))
            {
                __result = priority;
            }
        }
    }

    [HarmonyPatch(typeof(JobGiver_Work), nameof(JobGiver_Work.TryIssueJobPackage))]
    [HarmonyAfter("amch.needbaroverflow")]
    public static class Patch_JobGiver_Work_TryIssueJobPackage_SleepQoL
    {
        [HarmonyPostfix]
        private static void Postfix(Pawn pawn, ref ThinkResult __result)
        {
            if (!__result.IsValid)
            {
                return;
            }
            Job job = __result.Job;
            if (job == null || job.playerForced)
            {
                return;
            }
            if (ReferenceEquals(pawn?.CurJob, job) || ReferenceEquals(pawn?.jobs?.curJob, job))
            {
                return;
            }
            if (job.startTick >= 0)
            {
                return;
            }
            if (!SleepQoLManager.ShouldRejectNewJob(pawn, job))
            {
                return;
            }
            __result = ThinkResult.NoJob;
        }
    }

    [HarmonyPatch(typeof(Pawn_JobTracker), nameof(Pawn_JobTracker.JobTrackerTick))]
    [HarmonyAfter("amch.needbaroverflow")]
    public static class Patch_Pawn_JobTracker_JobTrackerTick_SleepQoL
    {
        private static readonly AccessTools.FieldRef<Pawn_JobTracker, Pawn> PawnField =
            AccessTools.FieldRefAccess<Pawn_JobTracker, Pawn>("pawn");

        [HarmonyPostfix]
        private static void Postfix(Pawn_JobTracker __instance)
        {
            Pawn pawn = null;
            try
            {
                pawn = PawnField(__instance);
            }
            catch
            {
                return;
            }
            if (pawn != null)
            {
                SleepQoLManager.OnJobTrackerTick(pawn);
            }
        }
    }

    [HarmonyPatch(typeof(Pawn), nameof(Pawn.GetGizmos))]
    [HarmonyAfter("amch.needbaroverflow")]
    public static class Patch_Pawn_GetGizmos_SleepQoL
    {
        [HarmonyPostfix]
        private static IEnumerable<Gizmo> Postfix(IEnumerable<Gizmo> __result, Pawn __instance)
        {
            if (__result != null)
            {
                foreach (Gizmo gizmo in __result)
                {
                    yield return gizmo;
                }
            }
            if (SleepQoLManager.ShouldShowGizmo(__instance))
            {
                yield return new Gizmo_SleepQoLCompact(__instance);
            }
        }
    }
}
