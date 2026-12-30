using System;
using System.Reflection;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;

namespace MoonLightQoL.SleepQoL
{
    internal static class SleepJobProgress
    {
        private const BindingFlags InstanceAny = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;

        private static readonly FieldInfo PlantWorkDoneField = typeof(JobDriver_PlantWork).GetField("workDone", InstanceAny);
        private static readonly FieldInfo PlantSowDoneField = typeof(JobDriver_PlantSow).GetField("sowWorkDone", InstanceAny);

        public static bool IsMedicalBill(Job job)
        {
            if (job?.bill == null)
            {
                return false;
            }
            if (job.bill is Bill_Medical)
            {
                return true;
            }
            try
            {
                return job.bill.recipe != null && job.bill.recipe.IsSurgery;
            }
            catch
            {
                return false;
            }
        }

        private static float WorkSpeed(Pawn pawn)
        {
            try
            {
                return Mathf.Max(0.05f, pawn.GetStatValue(StatDefOf.WorkSpeedGlobal));
            }
            catch
            {
                return 1f;
            }
        }

        private static float ConstructionSpeed(Pawn pawn, Frame frame)
        {
            float speed = 1f;
            try
            {
                speed = Mathf.Max(0.05f, pawn.GetStatValue(StatDefOf.ConstructionSpeed) * 1.7f);
            }
            catch
            {
                speed = 0.05f;
            }
            if (frame?.Stuff != null)
            {
                try
                {
                    speed *= frame.Stuff.GetStatValueAbstract(StatDefOf.ConstructionSpeedFactor);
                }
                catch
                {
                    // ignore stuff factor failure
                }
            }
            return Mathf.Max(0.01f, speed);
        }

        private static bool TryEstimateFrame(Pawn pawn, Frame frame, out int remainingTicks)
        {
            remainingTicks = 0;
            if (frame == null)
            {
                return false;
            }
            float rate = ConstructionSpeed(pawn, frame);
            remainingTicks = Mathf.CeilToInt(Mathf.Max(0f, frame.WorkLeft) / rate);
            return true;
        }

        private static bool TryEstimateMine(Pawn pawn, Thing target, out int remainingTicks, out float progress)
        {
            remainingTicks = 0;
            progress = 0f;
            if (!(target is Mineable mineable) || target.MaxHitPoints <= 0)
            {
                return false;
            }
            int maxHp = Mathf.Max(1, target.MaxHitPoints);
            int hp = Mathf.Max(0, target.HitPoints);
            progress = 1f - (float)hp / maxHp;
            float speed = 1f;
            try
            {
                speed = Mathf.Max(0.1f, pawn.GetStatValue(StatDefOf.MiningSpeed));
            }
            catch
            {
                speed = 1f;
            }
            int damagePerHit = (target.def?.building?.isNaturalRock ?? true) ? 80 : 40;
            int hits = Mathf.Max(1, Mathf.CeilToInt((float)hp / damagePerHit));
            float ticksPerHit = 100f / speed;
            remainingTicks = Mathf.CeilToInt(hits * ticksPerHit);
            return true;
        }

        private static bool TryEstimatePlant(Pawn pawn, Plant plant, float workDone, out int remainingTicks, out float progress)
        {
            remainingTicks = 0;
            progress = 0f;
            if (plant == null || plant.def?.plant == null)
            {
                return false;
            }
            float total = plant.def.plant.harvestWork;
            if (total <= 0f)
            {
                return false;
            }
            float done = Mathf.Clamp(workDone, 0f, total);
            progress = done / total;
            float perTick = JobDriver_PlantWork.WorkDonePerTick(pawn, plant);
            if (perTick <= 0.0001f)
            {
                return false;
            }
            remainingTicks = Mathf.CeilToInt((total - done) / perTick);
            return true;
        }

        private static bool TryEstimateSow(Pawn pawn, Plant plant, float workDone, out int remainingTicks, out float progress)
        {
            remainingTicks = 0;
            progress = 0f;
            if (plant == null || plant.def?.plant == null)
            {
                return false;
            }
            float total = plant.def.plant.sowWork;
            if (total <= 0f)
            {
                return false;
            }
            float done = Mathf.Clamp(workDone, 0f, total);
            progress = done / total;
            float perTick = 1f;
            try
            {
                perTick = Mathf.Max(0.05f, pawn.GetStatValue(StatDefOf.PlantWorkSpeed));
            }
            catch
            {
                perTick = 1f;
            }
            remainingTicks = Mathf.CeilToInt((total - done) / perTick);
            return true;
        }

        private static bool TryEstimateBill(Pawn pawn, Job job, float workLeft, bool hasWorkLeft, out int remainingTicks, out float progress)
        {
            remainingTicks = 0;
            progress = 0f;
            if (job?.bill == null || IsMedicalBill(job))
            {
                return false;
            }
            float total = 0f;
            Thing ingredient = null;
            Thing giver = null;
            try
            {
                giver = job.GetTarget(TargetIndex.A).Thing;
                ingredient = job.GetTarget(TargetIndex.B).Thing;
                if (ingredient == null && job.targetQueueB != null && job.targetQueueB.Count > 0)
                {
                    ingredient = job.targetQueueB[0].Thing;
                }
                total = job.bill.GetWorkAmount(ingredient);
            }
            catch
            {
                total = 0f;
            }
            if (total <= 0f)
            {
                return false;
            }
            float left;
            if (hasWorkLeft)
            {
                left = Mathf.Clamp(workLeft, 0f, total);
            }
            else if (ingredient is UnfinishedThing uft && uft.Initialized)
            {
                left = Mathf.Clamp(uft.workLeft, 0f, total);
            }
            else
            {
                left = total;
            }
            progress = 1f - left / total;
            float speed = 1f;
            try
            {
                RecipeDef recipe = job.bill.recipe;
                StatDef workSpeedStat = recipe?.workSpeedStat;
                speed = workSpeedStat != null
                    ? Mathf.Max(0.05f, pawn.GetStatValue(workSpeedStat))
                    : 1f;
                if (recipe?.workTableSpeedStat != null && giver != null)
                {
                    speed *= Mathf.Max(0.05f, giver.GetStatValue(recipe.workTableSpeedStat));
                }
            }
            catch
            {
                speed = 1f;
            }
            remainingTicks = Mathf.CeilToInt(left / Mathf.Max(0.05f, speed));
            return true;
        }

        public static bool TryGetProgress(Pawn pawn, Job job, JobDriver driver, out float progress, out int remainingTicks)
        {
            progress = 0f;
            remainingTicks = 0;
            if (pawn == null || job == null || driver == null)
            {
                return false;
            }
            try
            {
                if (driver is JobDriver_ConstructFinishFrame)
                {
                    Frame frame = job.GetTarget(TargetIndex.A).Thing as Frame;
                    if (frame != null && frame.WorkToBuild > 0f)
                    {
                        progress = Mathf.Clamp01(frame.PercentComplete);
                        return TryEstimateFrame(pawn, frame, out remainingTicks);
                    }
                    return false;
                }
                if (driver is JobDriver_Mine)
                {
                    return TryEstimateMine(pawn, job.GetTarget(TargetIndex.A).Thing, out remainingTicks, out progress);
                }
                if (driver is JobDriver_PlantSow)
                {
                    Plant plant = job.GetTarget(TargetIndex.A).Thing as Plant;
                    float done = PlantSowDoneField != null ? (float)PlantSowDoneField.GetValue(driver) : 0f;
                    return TryEstimateSow(pawn, plant, done, out remainingTicks, out progress);
                }
                if (driver is JobDriver_PlantWork)
                {
                    Plant plant = job.GetTarget(TargetIndex.A).Thing as Plant;
                    float done = PlantWorkDoneField != null ? (float)PlantWorkDoneField.GetValue(driver) : 0f;
                    return TryEstimatePlant(pawn, plant, done, out remainingTicks, out progress);
                }
                if (driver is JobDriver_DoBill)
                {
                    if (IsMedicalBill(job))
                    {
                        return false;
                    }
                    JobDriver_DoBill doBill = (JobDriver_DoBill)driver;
                    bool started = doBill.billStartTick > 0 || doBill.ticksSpentDoingRecipeWork > 0;
                    if (started && doBill.workLeft > 0f)
                    {
                        return TryEstimateBill(pawn, job, doBill.workLeft, true, out remainingTicks, out progress);
                    }
                    Thing bThing = job.GetTarget(TargetIndex.B).Thing;
                    if (bThing == null && job.targetQueueB != null && job.targetQueueB.Count > 0)
                    {
                        bThing = job.targetQueueB[0].Thing;
                    }
                    if (bThing is UnfinishedThing uft && uft.Initialized)
                    {
                        return TryEstimateBill(pawn, job, uft.workLeft, true, out remainingTicks, out progress);
                    }
                    return TryEstimateBill(pawn, job, 0f, false, out remainingTicks, out progress);
                }
            }
            catch
            {
                return false;
            }
            return false;
        }

        public static bool TryEstimateNewJobTicks(Pawn pawn, Job job, out int workTicks, out bool isSuperProject)
        {
            workTicks = 0;
            isSuperProject = false;
            if (pawn == null || job == null)
            {
                return false;
            }
            try
            {
                if (job.bill != null)
                {
                    if (IsMedicalBill(job) || !TryEstimateBill(pawn, job, 0f, false, out workTicks, out _))
                    {
                        return false;
                    }
                    isSuperProject = workTicks > SleepQoLManager.SuperProjectWorkTicks;
                    return true;
                }
                Thing target = job.GetTarget(TargetIndex.A).Thing;
                if (target is Frame frame)
                {
                    if (!TryEstimateFrame(pawn, frame, out workTicks))
                    {
                        return false;
                    }
                    isSuperProject = workTicks > SleepQoLManager.SuperProjectWorkTicks || frame.WorkToBuild > 9500f;
                    return true;
                }
                if (target is Mineable)
                {
                    if (!TryEstimateMine(pawn, target, out workTicks, out _))
                    {
                        return false;
                    }
                    isSuperProject = workTicks > SleepQoLManager.SuperProjectWorkTicks;
                    return true;
                }
                if (target is Plant plant)
                {
                    bool sow = job.plantDefToSow != null || job.def == JobDefOf.Sow;
                    if (sow)
                    {
                        if (!TryEstimateSow(pawn, plant, 0f, out workTicks, out _))
                        {
                            return false;
                        }
                    }
                    else if (!TryEstimatePlant(pawn, plant, 0f, out workTicks, out _))
                    {
                        return false;
                    }
                    isSuperProject = workTicks > SleepQoLManager.SuperProjectWorkTicks;
                    return true;
                }
                if (job.plantDefToSow != null && job.GetTarget(TargetIndex.A).Cell.IsValid)
                {
                    float sowWork = job.plantDefToSow.plant?.sowWork ?? 0f;
                    if (sowWork > 0f)
                    {
                        float speed = 1f;
                        try
                        {
                            speed = Mathf.Max(0.05f, pawn.GetStatValue(StatDefOf.PlantWorkSpeed));
                        }
                        catch
                        {
                            speed = 1f;
                        }
                        workTicks = Mathf.CeilToInt(sowWork / speed);
                        isSuperProject = workTicks > SleepQoLManager.SuperProjectWorkTicks;
                        return true;
                    }
                }
            }
            catch
            {
                return false;
            }
            return false;
        }
    }
}
