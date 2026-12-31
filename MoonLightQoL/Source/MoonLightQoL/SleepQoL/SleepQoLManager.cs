using System.Collections.Generic;
using MoonLightQoL.NeedOverflow;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;
using Verse.AI.Group;

namespace MoonLightQoL.SleepQoL
{
    internal static class SleepQoLManager
    {
        public const int SuperProjectWorkTicks = 10000;
        private const int DirectCooldownTicks = 600;
        private const int JobRejectCooldownTicks = 300;
        private const int InterruptCooldownTicks = 120;

        private sealed class PawnRuntime
        {
            public SleepQoLState sleepState;
            public int sleepWindowKey;
            public SleepQoLMode lastMode;
            public bool maintainSatisfied;
            public float maintainSatisfiedTarget;
            public int cooldownUntilTick;
            public int cachedRequiredTick = -1;
            public int cachedRequiredWindowKey;
            public int cachedRequiredEndTick;
            public int cachedRequiredWorkStartTick;
            public float cachedRequiredValue;
            public float cachedRequiredSleepTarget;
            public bool cachedRequiredSmart;
            public float cachedRequiredRest;
            public int bedCacheTick = -99999;
            public Building_Bed bedCache;
            public string lastRejectKey;
            public int rejectCooldownUntil;
            public int allowedJobId = -1;
            public int lastInterruptTick = -99999;
            public int cachedGuidanceTick = -1;
            public bool cachedGuidanceMutated;
            public Guidance cachedGuidance;
        }

        private struct Guidance
        {
            public bool HasQoL;
            public SleepQoLMode Mode;
            public bool WantsSleep;
            public bool IsFree;
            public bool Cooldown;
            public float Threshold;
        }

        private static MoonLightQoLGameComponent boundComponent;
        private static readonly Dictionary<int, PawnRuntime> runtimes = new Dictionary<int, PawnRuntime>();
        private static readonly Dictionary<int, PawnSleepQoLRecord> recordByPawnId = new Dictionary<int, PawnSleepQoLRecord>();
        private static int lastOrphanCleanupDay = -1;

        private static void RebuildRecordIndex(MoonLightQoLGameComponent component)
        {
            recordByPawnId.Clear();
            if (component?.sleepQoLRecords == null)
            {
                return;
            }
            for (int i = 0; i < component.sleepQoLRecords.Count; i++)
            {
                PawnSleepQoLRecord rec = component.sleepQoLRecords[i];
                if (rec != null)
                {
                    recordByPawnId[rec.pawnId] = rec;
                }
            }
        }

        public static void BindComponent(MoonLightQoLGameComponent component)
        {
            if (!ReferenceEquals(boundComponent, component))
            {
                runtimes.Clear();
                lastOrphanCleanupDay = -1;
            }
            boundComponent = component;
            RebuildRecordIndex(component);
        }

        public static void ClearRuntime()
        {
            runtimes.Clear();
            recordByPawnId.Clear();
            boundComponent = null;
            lastOrphanCleanupDay = -1;
        }

        public static void OnGameLoaded(MoonLightQoLGameComponent component)
        {
            BindComponent(component);
        }

        private static MoonLightQoLGameComponent Component
        {
            get
            {
                if (boundComponent == null && Current.Game != null)
                {
                    boundComponent = Current.Game.GetComponent<MoonLightQoLGameComponent>();
                }
                return boundComponent;
            }
        }

        public static void GameComponentUpdate()
        {
            if (Current.ProgramState != ProgramState.Playing)
            {
                return;
            }
            if (Find.TickManager == null || Find.TickManager.TicksGame < 10 || Find.Maps == null || Find.Maps.Count == 0)
            {
                return;
            }
            int day = Find.TickManager.TicksGame / SleepQoLSchedule.TicksPerDay;
            if (lastOrphanCleanupDay == day)
            {
                return;
            }
            lastOrphanCleanupDay = day;
            CleanupOrphans(Component, pruneRecords: true);
        }

        public static void CleanupOrphansOnSaving(MoonLightQoLGameComponent component)
        {
            CleanupOrphans(component, pruneRecords: false);
        }

        private static void CleanupOrphans(MoonLightQoLGameComponent component, bool pruneRecords)
        {
            if (Find.Maps == null || Find.Maps.Count == 0)
            {
                return;
            }
            try
            {
                HashSet<int> valid = new HashSet<int>();
                for (int i = 0; i < Find.Maps.Count; i++)
                {
                    Map map = Find.Maps[i];
                    if (map?.mapPawns == null)
                    {
                        continue;
                    }
                    List<Pawn> pawns = map.mapPawns.AllPawns;
                    for (int j = 0; j < pawns.Count; j++)
                    {
                        Pawn pawn = pawns[j];
                        if (pawn != null && !pawn.Dead)
                        {
                            valid.Add(pawn.thingIDNumber);
                        }
                    }
                }
                if (Find.WorldPawns != null)
                {
                    List<Pawn> worldPawns = Find.WorldPawns.AllPawnsAliveOrDead;
                    for (int i = 0; i < worldPawns.Count; i++)
                    {
                        Pawn pawn = worldPawns[i];
                        if (pawn != null && !pawn.Dead)
                        {
                            valid.Add(pawn.thingIDNumber);
                        }
                    }
                }
                // 休眠舱、生物舱、空投舱等容器内小人不在 AllPawns / WorldPawns 中，补充收集 IThingHolder 内活体 Pawn。
                List<Thing> holderScratch = new List<Thing>();
                for (int i = 0; i < Find.Maps.Count; i++)
                {
                    List<Thing> holders = Find.Maps[i]?.listerThings?.ThingsInGroup(ThingRequestGroup.ThingHolder);
                    if (holders == null)
                    {
                        continue;
                    }
                    for (int h = 0; h < holders.Count; h++)
                    {
                        IThingHolder holder = holders[h] as IThingHolder;
                        if (holder == null)
                        {
                            continue;
                        }
                        holderScratch.Clear();
                        ThingOwnerUtility.GetAllThingsRecursively(holder, holderScratch, allowUnreal: true);
                        for (int t = 0; t < holderScratch.Count; t++)
                        {
                            if (holderScratch[t] is Pawn contained && !contained.Dead)
                            {
                                valid.Add(contained.thingIDNumber);
                            }
                        }
                    }
                }
                if (pruneRecords && component != null && component.sleepQoLRecords != null)
                {
                    component.sleepQoLRecords.RemoveAll(r => r == null || !valid.Contains(r.pawnId));
                    RebuildRecordIndex(component);
                }
                List<int> removeRuntime = null;
                foreach (KeyValuePair<int, PawnRuntime> pair in runtimes)
                {
                    PawnRuntime runtime = pair.Value;
                    if (runtime != null && runtime.bedCache != null
                        && (runtime.bedCache.Destroyed || !runtime.bedCache.Spawned))
                    {
                        runtime.bedCache = null;
                    }
                    if (!valid.Contains(pair.Key))
                    {
                        if (removeRuntime == null)
                        {
                            removeRuntime = new List<int>();
                        }
                        removeRuntime.Add(pair.Key);
                    }
                }
                if (removeRuntime != null)
                {
                    for (int i = 0; i < removeRuntime.Count; i++)
                    {
                        runtimes.Remove(removeRuntime[i]);
                    }
                }
            }
            catch
            {
                // cleanup is best-effort; never break game update
            }
        }

        public static bool IsEligiblePawn(Pawn pawn)
        {
            if (pawn == null || pawn.Dead || pawn.Drafted || pawn.needs?.rest == null)
            {
                return false;
            }
            if (pawn.DevelopmentalStage.Baby())
            {
                return false;
            }
            if (pawn.RaceProps == null || !pawn.RaceProps.Humanlike || pawn.timetable == null)
            {
                return false;
            }
            if (!pawn.IsColonistPlayerControlled && !pawn.IsColonySubhumanPlayerControlled)
            {
                return false;
            }
            if (!NeedOverflowBridge.IsAvailable || MoonLightQoLMod.Settings == null)
            {
                return false;
            }
            return Component != null;
        }

        private static PawnSleepQoLRecord GetRecord(Pawn pawn, bool create)
        {
            MoonLightQoLGameComponent component = Component;
            if (pawn == null || component == null)
            {
                return null;
            }
            if (component.sleepQoLRecords == null)
            {
                component.sleepQoLRecords = new List<PawnSleepQoLRecord>();
                recordByPawnId.Clear();
            }
            int id = pawn.thingIDNumber;
            if (recordByPawnId.TryGetValue(id, out PawnSleepQoLRecord existing) && existing != null)
            {
                return existing;
            }
            if (!create)
            {
                return null;
            }
            PawnSleepQoLRecord created = new PawnSleepQoLRecord
            {
                pawnId = id
            };
            component.sleepQoLRecords.Add(created);
            recordByPawnId[id] = created;
            return created;
        }

        private static PawnRuntime GetRuntime(Pawn pawn)
        {
            if (pawn == null)
            {
                return null;
            }
            int id = pawn.thingIDNumber;
            if (!runtimes.TryGetValue(id, out PawnRuntime runtime))
            {
                runtime = new PawnRuntime();
                runtimes[id] = runtime;
            }
            return runtime;
        }

        public static float GetEffectiveMaxRest(Need_Rest rest)
        {
            return NeedOverflowBridge.GetEffectiveMaxLevel(rest);
        }

        private static float ClampTarget(Pawn pawn, Need_Rest rest, float target)
        {
            if (!float.IsFinite(target) || target <= 0f)
            {
                return 0f;
            }
            float max = GetEffectiveMaxRest(rest);
            if (float.IsNaN(max) || max <= 0f)
            {
                return target;
            }
            if (float.IsPositiveInfinity(max))
            {
                return target;
            }
            return Mathf.Clamp(target, 0f, max);
        }

        private static float GetSleepTargetEffective(PawnSleepQoLRecord record, Pawn pawn, Need_Rest rest)
        {
            float target;
            if (record != null && record.sleepTargetOverride >= 0f)
            {
                target = record.sleepTargetOverride;
            }
            else
            {
                target = MoonLightQoLMod.Settings != null ? MoonLightQoLMod.Settings.sleepQolDefaultSleepTarget : 1f;
            }
            if (target <= 0f)
            {
                return 0f;
            }
            return ClampTarget(pawn, rest, target);
        }

        private static bool GetSmartEffective(PawnSleepQoLRecord record)
        {
            if (record != null && record.smartOverride >= 0)
            {
                return record.smartOverride != 0;
            }
            return MoonLightQoLMod.Settings == null || MoonLightQoLMod.Settings.sleepQolSmartSchedule;
        }

        private static float GetHysteresis()
        {
            return MoonLightQoLMod.Settings != null ? MoonLightQoLMod.Settings.sleepQolHysteresis : 0.15f;
        }

        private static bool IsAsleep(Pawn pawn)
        {
            return pawn?.jobs?.curDriver?.asleep == true;
        }

        private static float ComputeRequiredNow(Pawn pawn, Need_Rest rest, SleepQoLSchedule.SleepWindow window, float sleepTarget, bool smart, PawnRuntime runtime)
        {
            int now = Find.TickManager.TicksGame;
            if (runtime != null
                && runtime.cachedRequiredTick >= 0
                && now >= runtime.cachedRequiredTick
                && now - runtime.cachedRequiredTick < 150
                && runtime.cachedRequiredWindowKey == window.Key
                && runtime.cachedRequiredEndTick == window.EndTick
                && runtime.cachedRequiredWorkStartTick == window.WorkStartTick
                && Mathf.Abs(runtime.cachedRequiredSleepTarget - sleepTarget) < 0.0005f
                && runtime.cachedRequiredSmart == smart
                && Mathf.Abs(runtime.cachedRequiredRest - rest.CurLevel) < 0.0005f)
            {
                return runtime.cachedRequiredValue;
            }
            float required = 0f;
            int toEnd = Mathf.Max(0, window.EndTick - now);
            if (sleepTarget > 0f)
            {
                required = Mathf.Max(required, SleepQoLSchedule.RequiredStartLevel(pawn, rest, sleepTarget, toEnd));
            }
            if (smart)
            {
                required = Mathf.Max(required, SleepQoLSchedule.RequiredStartLevel(pawn, rest, 1f, toEnd));
                if (window.HasWork && window.WorkStartTick > now)
                {
                    int toWork = window.WorkStartTick - now;
                    required = Mathf.Max(required, SleepQoLSchedule.RequiredStartLevel(pawn, rest, 0.75f, toWork));
                }
            }
            float maxRest = GetEffectiveMaxRest(rest);
            if (float.IsFinite(maxRest) && maxRest > 0f)
            {
                required = Mathf.Min(required, maxRest);
            }
            if (runtime != null)
            {
                runtime.cachedRequiredTick = now;
                runtime.cachedRequiredWindowKey = window.Key;
                runtime.cachedRequiredEndTick = window.EndTick;
                runtime.cachedRequiredWorkStartTick = window.WorkStartTick;
                runtime.cachedRequiredValue = required;
                runtime.cachedRequiredSleepTarget = sleepTarget;
                runtime.cachedRequiredSmart = smart;
                runtime.cachedRequiredRest = rest.CurLevel;
            }
            return required;
        }

        public static bool ShouldIgnoreTimetableForLayDown(Pawn pawn)
        {
            Guidance g = Evaluate(pawn, false);
            return g.HasQoL && g.Mode == SleepQoLMode.Direct && g.WantsSleep;
        }

        private static Guidance Evaluate(Pawn pawn, bool mutate)
        {
            Guidance g = default;
            if (!IsEligiblePawn(pawn))
            {
                return g;
            }
            Need_Rest rest = pawn.needs.rest;
            if (rest == null)
            {
                return g;
            }
            PawnRuntime runtime = GetRuntime(pawn);
            int now = Find.TickManager.TicksGame;
            if (runtime.cachedGuidanceTick == now && (!mutate || runtime.cachedGuidanceMutated))
            {
                return runtime.cachedGuidance;
            }
            // 不为未配置 Gizmo 的小人静默创建存档记录，仅按全局默认 SleepTarget/SmartSchedule 运行。
            PawnSleepQoLRecord record = GetRecord(pawn, false);
            g = EvaluateCore(pawn, rest, record, runtime, now, mutate);
            runtime.cachedGuidanceTick = now;
            runtime.cachedGuidanceMutated = mutate;
            runtime.cachedGuidance = g;
            return g;
        }

        private static Guidance EvaluateCore(Pawn pawn, Need_Rest rest, PawnSleepQoLRecord record, PawnRuntime runtime, int now, bool mutate)
        {
            Guidance g = default;

            if (runtime.cooldownUntilTick > 0 && now > runtime.cooldownUntilTick)
            {
                runtime.cooldownUntilTick = 0;
                if (runtime.sleepState == SleepQoLState.Satisfied)
                {
                    runtime.sleepState = SleepQoLState.Idle;
                    runtime.sleepWindowKey = 0;
                }
            }

            if (record != null && record.directTarget > 0f)
            {
                float direct = ClampTarget(pawn, rest, record.directTarget);
                if (rest.CurLevel >= direct - 0.0005f)
                {
                    if (mutate)
                    {
                        record.directTarget = 0f;
                        runtime.cooldownUntilTick = now + DirectCooldownTicks;
                        runtime.lastMode = SleepQoLMode.Direct;
                        runtime.sleepState = SleepQoLState.Satisfied;
                    }
                }
                else
                {
                    if (mutate)
                    {
                        runtime.lastMode = SleepQoLMode.Direct;
                        runtime.sleepState = IsAsleep(pawn) ? SleepQoLState.Sleeping : SleepQoLState.SeekingBed;
                    }
                    g.HasQoL = true;
                    g.Mode = SleepQoLMode.Direct;
                    g.WantsSleep = true;
                    g.Threshold = direct;
                    return g;
                }
            }

            if (runtime.cooldownUntilTick > now)
            {
                g.HasQoL = true;
                g.Mode = SleepQoLMode.Direct;
                g.IsFree = true;
                g.Cooldown = true;
                g.Threshold = 0f;
                return g;
            }

            TimeAssignmentDef assignment = SleepQoLSchedule.CurrentAssignment(pawn);
            float maintain = record != null ? ClampTarget(pawn, rest, record.maintainTarget) : 0f;
            if (maintain > 0f)
            {
                if (assignment == TimeAssignmentDefOf.Work)
                {
                    runtime.maintainSatisfied = false;
                }
                else
                {
                    bool sameTarget = Mathf.Abs(runtime.maintainSatisfiedTarget - maintain) < 0.01f;
                    if (rest.CurLevel >= maintain - 0.0005f)
                    {
                        if (mutate)
                        {
                            runtime.maintainSatisfied = true;
                            runtime.maintainSatisfiedTarget = maintain;
                            if (runtime.lastMode == SleepQoLMode.Maintain)
                            {
                                runtime.sleepState = SleepQoLState.Satisfied;
                            }
                        }
                    }
                    else
                    {
                        float reentry = runtime.maintainSatisfied && sameTarget ? Mathf.Max(0f, maintain - GetHysteresis()) : maintain;
                        if (rest.CurLevel < reentry - 0.0005f)
                        {
                            if (mutate)
                            {
                                runtime.maintainSatisfied = false;
                                runtime.maintainSatisfiedTarget = maintain;
                                runtime.lastMode = SleepQoLMode.Maintain;
                                runtime.sleepState = IsAsleep(pawn) ? SleepQoLState.Sleeping : SleepQoLState.SeekingBed;
                            }
                            g.HasQoL = true;
                            g.Mode = SleepQoLMode.Maintain;
                            g.WantsSleep = true;
                            g.Threshold = maintain;
                            return g;
                        }
                    }
                }
            }

            if (assignment == TimeAssignmentDefOf.Sleep)
            {
                float sleepTarget = GetSleepTargetEffective(record, pawn, rest);
                bool smart = GetSmartEffective(record);
                if (sleepTarget > 0f || smart)
                {
                    SleepQoLSchedule.SleepWindow window = SleepQoLSchedule.FindSleepWindow(pawn, now);
                    if (window.Valid)
                    {
                        if (runtime.sleepWindowKey != window.Key)
                        {
                            runtime.sleepWindowKey = window.Key;
                            runtime.sleepState = SleepQoLState.Idle;
                            runtime.cachedRequiredTick = -1;
                        }
                        float required = ComputeRequiredNow(pawn, rest, window, sleepTarget, smart, runtime);
                        if (required > 0f)
                        {
                            float hysteresis = GetHysteresis();
                            if (runtime.sleepState == SleepQoLState.Satisfied)
                            {
                                if (rest.CurLevel < Mathf.Max(0f, required - hysteresis))
                                {
                                    if (mutate)
                                    {
                                        runtime.lastMode = SleepQoLMode.SleepSchedule;
                                        runtime.sleepState = IsAsleep(pawn) ? SleepQoLState.Sleeping : SleepQoLState.SeekingBed;
                                    }
                                    g.HasQoL = true;
                                    g.Mode = SleepQoLMode.SleepSchedule;
                                    g.WantsSleep = true;
                                    g.Threshold = required;
                                    return g;
                                }
                                g.HasQoL = true;
                                g.Mode = SleepQoLMode.SleepSchedule;
                                g.IsFree = true;
                                g.Threshold = 0f;
                                return g;
                            }
                            if (rest.CurLevel >= required - 0.0005f)
                            {
                                if (mutate)
                                {
                                    runtime.lastMode = SleepQoLMode.SleepSchedule;
                                    runtime.sleepState = SleepQoLState.Satisfied;
                                }
                                g.HasQoL = true;
                                g.Mode = SleepQoLMode.SleepSchedule;
                                g.IsFree = true;
                                g.Threshold = 0f;
                                return g;
                            }
                            if (mutate)
                            {
                                runtime.lastMode = SleepQoLMode.SleepSchedule;
                                runtime.sleepState = IsAsleep(pawn) ? SleepQoLState.Sleeping : SleepQoLState.SeekingBed;
                            }
                            g.HasQoL = true;
                            g.Mode = SleepQoLMode.SleepSchedule;
                            g.WantsSleep = true;
                            g.Threshold = required;
                            return g;
                        }
                    }
                }
            }
            if (maintain > 0f && assignment != TimeAssignmentDefOf.Work
                && runtime.maintainSatisfied
                && rest.CurLevel >= Mathf.Max(0f, maintain - GetHysteresis()) - 0.0005f
                && runtime.lastMode == SleepQoLMode.Maintain)
            {
                g.HasQoL = true;
                g.Mode = SleepQoLMode.Maintain;
                g.IsFree = true;
                g.Threshold = 0f;
                return g;
            }
            return g;
        }

        private static bool IsMedicalOrForcedRest(Pawn pawn)
        {
            if (pawn == null)
            {
                return false;
            }
            if (pawn.Downed || pawn.Deathresting)
            {
                return true;
            }
            try
            {
                return pawn.InBed() && pawn.CurrentBed() != null && pawn.CurrentBed().Medical;
            }
            catch
            {
                return false;
            }
        }

        // ── RestUtility 阈值 / 决策补丁入口 ──
        public static void ModifyWakeThreshold(Pawn pawn, ref float threshold)
        {
            if (!IsEligiblePawn(pawn))
            {
                return;
            }
            Guidance g = Evaluate(pawn, true);
            if (!g.HasQoL)
            {
                return;
            }
            if ((g.Cooldown || g.IsFree) && !IsMedicalOrForcedRest(pawn))
            {
                threshold = 0f;
                return;
            }
            if (g.WantsSleep)
            {
                threshold = Mathf.Max(0f, g.Threshold);
            }
        }

        public static void ModifyFallAsleepMaxLevel(Pawn pawn, ref float threshold)
        {
            if (!IsEligiblePawn(pawn))
            {
                return;
            }
            Guidance g = Evaluate(pawn, true);
            if (!g.HasQoL)
            {
                return;
            }
            if ((g.Cooldown || g.IsFree) && !IsMedicalOrForcedRest(pawn))
            {
                threshold = 0f;
                return;
            }
            if (g.WantsSleep)
            {
                threshold = Mathf.Max(0.0001f, g.Threshold);
            }
        }

        public static bool TryGetShouldWakeUpOverride(Pawn pawn, out bool shouldWake)
        {
            shouldWake = false;
            if (!IsEligiblePawn(pawn) || pawn.Deathresting)
            {
                return false;
            }
            Guidance g = Evaluate(pawn, true);
            if (!g.HasQoL)
            {
                return false;
            }
            if (pawn.health?.hediffSet != null && pawn.health.hediffSet.HasHediffBlocksSleeping())
            {
                shouldWake = true;
                return true;
            }
            bool forcedRest = IsMedicalOrForcedRest(pawn);
            if ((g.Cooldown || g.IsFree) && !forcedRest)
            {
                shouldWake = true;
                return true;
            }
            if (g.WantsSleep && !forcedRest)
            {
                shouldWake = pawn.needs.rest.CurLevel >= g.Threshold;
                return true;
            }
            return false;
        }

        public static bool TryGetCanFallAsleepOverride(Pawn pawn, out bool canSleep)
        {
            canSleep = false;
            if (!IsEligiblePawn(pawn))
            {
                return false;
            }
            if (pawn.Deathresting)
            {
                canSleep = true;
                return true;
            }
            if (pawn.needs?.food?.Starving == true
                && pawn.ageTracker?.CurLifeStage != null
                && !pawn.ageTracker.CurLifeStage.canSleepWhenStarving)
            {
                canSleep = false;
                return true;
            }
            if (pawn.mindState != null && Find.TickManager.TicksGame - pawn.mindState.lastDisturbanceTick < 400)
            {
                canSleep = false;
                return true;
            }
            Guidance g = Evaluate(pawn, true);
            if (!g.HasQoL)
            {
                return false;
            }
            bool forcedRest = IsMedicalOrForcedRest(pawn);
            if ((g.Cooldown || g.IsFree) && !forcedRest)
            {
                canSleep = false;
                return true;
            }
            if (forcedRest)
            {
                return false;
            }
            if (g.WantsSleep)
            {
                bool jobAllows = pawn.CurJobDef == null || pawn.CurJobDef.sleepCanInterrupt;
                canSleep = pawn.needs.rest.CurLevel < g.Threshold
                    && !(pawn.health?.hediffSet != null && pawn.health.hediffSet.HasHediffBlocksSleeping())
                    && jobAllows;
                return true;
            }
            return false;
        }

        private static bool CanSleepNow(Pawn pawn)
        {
            if (pawn?.needs?.rest == null)
            {
                return false;
            }
            if (pawn.mindState != null && Find.TickManager.TicksGame < pawn.mindState.canSleepTick)
            {
                return false;
            }
            Lord lord = pawn.GetLord();
            if (lord != null && lord.CurLordToil != null && !lord.CurLordToil.AllowSatisfyLongNeeds)
            {
                return false;
            }
            return RestUtility.CanFallAsleep(pawn);
        }

        public static bool TryGetRestPriorityOverride(Pawn pawn, out float priority)
        {
            priority = 0f;
            if (!IsEligiblePawn(pawn))
            {
                return false;
            }
            Guidance g = Evaluate(pawn, true);
            if (!g.HasQoL)
            {
                return false;
            }
            if (g.WantsSleep)
            {
                if (CanSleepNow(pawn))
                {
                    priority = 8f;
                    return true;
                }
                return false;
            }
            if ((g.IsFree || g.Cooldown) && !IsMedicalOrForcedRest(pawn))
            {
                priority = 0f;
                return true;
            }
            return false;
        }

        public static bool TryGetWorkPriorityOverride(Pawn pawn, float vanillaPriority, out float priority)
        {
            priority = vanillaPriority;
            if (!IsEligiblePawn(pawn))
            {
                return false;
            }
            Guidance g = Evaluate(pawn, true);
            if (!g.HasQoL)
            {
                return false;
            }
            if (g.Mode == SleepQoLMode.Direct && g.WantsSleep)
            {
                if (vanillaPriority <= 0f)
                {
                    return false;
                }
                priority = 0f;
                return true;
            }
            if (SleepQoLSchedule.CurrentAssignment(pawn) == TimeAssignmentDefOf.Sleep)
            {
                if ((g.IsFree || g.Cooldown)
                    && !IsMedicalOrForcedRest(pawn)
                    && !pawn.Drafted
                    && !pawn.Downed
                    && !pawn.InMentalState
                    && pawn.workSettings != null
                    && pawn.workSettings.EverWork)
                {
                    priority = Mathf.Max(vanillaPriority, 5.5f);
                    return true;
                }
            }
            return false;
        }

        public static bool TryGiveQoLSleepJob(Pawn pawn, out Job job)
        {
            job = null;
            if (!IsEligiblePawn(pawn) || !pawn.Spawned || pawn.Map == null || RestUtility.DisturbancePreventsLyingDown(pawn))
            {
                return false;
            }
            Guidance g = Evaluate(pawn, true);
            if (!g.WantsSleep || !CanSleepNow(pawn))
            {
                return false;
            }
            Lord lord = pawn.GetLord();
            Building_Bed bed = null;
            if ((lord == null || lord.CurLordToil == null || lord.CurLordToil.AllowRestingInBed)
                && !pawn.IsWildMan()
                && (!pawn.InMentalState || pawn.MentalState.AllowRestingInBed))
            {
                Pawn_RopeTracker roping = pawn.roping;
                if (roping == null || !roping.IsRoped)
                {
                    bed = RestUtility.FindBedFor(pawn);
                }
            }
            if (bed != null)
            {
                job = JobMaker.MakeJob(JobDefOf.LayDown, bed);
                return true;
            }
            if (TryFindGroundSleepSpotFor(pawn, out IntVec3 cell) && cell.IsValid)
            {
                job = JobMaker.MakeJob(JobDefOf.LayDown, cell);
                return true;
            }
            return false;
        }

        private static bool TryFindGroundSleepSpotFor(Pawn pawn, out IntVec3 cell)
        {
            cell = IntVec3.Invalid;
            if (pawn == null || !pawn.Spawned || pawn.Map == null)
            {
                return false;
            }
            Map map = pawn.Map;
            IntVec3 position = pawn.Position;
            if (pawn.RaceProps.Dryad && pawn.connections != null)
            {
                foreach (Thing connectedThing in pawn.connections.ConnectedThings)
                {
                    if (pawn.CanReach(connectedThing, PathEndMode.Touch, Danger.Deadly))
                    {
                        position = connectedThing.Position;
                        break;
                    }
                }
            }
            else if (IsValidGroundSleepCell(pawn, position))
            {
                cell = position;
                return true;
            }
            for (int i = 0; i < 2; i++)
            {
                int radius = i == 0 ? 4 : 12;
                if (CellFinder.TryRandomClosewalkCellNear(position, map, radius, out IntVec3 result, c => IsValidGroundSleepCell(pawn, c))
                    && result.IsValid)
                {
                    cell = result;
                    return true;
                }
            }
            cell = CellFinder.RandomClosewalkCellNearNotForbidden(pawn, 4, c => IsValidGroundSleepCell(pawn, c));
            return cell.IsValid && IsValidGroundSleepCell(pawn, cell);
        }

        private static bool IsValidGroundSleepCell(Pawn pawn, IntVec3 cell)
        {
            if (pawn == null || pawn.Map == null || !cell.IsValid || !cell.InBounds(pawn.Map))
            {
                return false;
            }
            return !cell.IsForbidden(pawn)
                && !cell.GetTerrain(pawn.Map).avoidWander
                && pawn.CanReserve(cell);
        }

        // ── 临睡防拖堂 ──
        public static bool ShouldRejectNewJob(Pawn pawn, Job job)
        {
            if (!IsEligiblePawn(pawn) || job == null || job.playerForced)
            {
                return false;
            }
            MoonLightQoLSettings settings = MoonLightQoLMod.Settings;
            if (settings == null || !settings.sleepQolAntiProcrastination)
            {
                return false;
            }
            int now = Find.TickManager.TicksGame;
            PawnRuntime runtime = GetRuntime(pawn);
            string key = (job.def?.defName ?? "?") + "|" + job.GetTarget(TargetIndex.A).Cell + "|" + job.GetTarget(TargetIndex.C).Cell;
            if (runtime.rejectCooldownUntil > now && string.Equals(runtime.lastRejectKey, key, System.StringComparison.Ordinal))
            {
                return true;
            }
            if (!IsKnownDiscardableWorkJob(job))
            {
                return false;
            }
            if (!SleepJobProgress.TryEstimateNewJobTicks(pawn, job, out int workTicks, out bool superProject))
            {
                return false;
            }
            int travel = EstimateTicksToTarget(pawn, job);
            // 仅放行极短原地活，避免硬放行 400 工作量但跨图往返数千 tick 的长路程任务。
            if (travel + workTicks < 150)
            {
                return false;
            }
            LocalTargetInfo targetA = job.GetTarget(TargetIndex.A);
            IntVec3 jobEndCell = targetA.IsValid ? (targetA.HasThing ? targetA.Thing.Position : targetA.Cell) : pawn.Position;
            if (!JobWouldEndangerSleep(pawn, travel + workTicks, superProject, jobEndCell))
            {
                return false;
            }
            runtime.lastRejectKey = key;
            runtime.rejectCooldownUntil = now + JobRejectCooldownTicks;
            return true;
        }

        private static bool IsKnownDiscardableWorkJob(Job job)
        {
            if (job == null || job.def == null)
            {
                return false;
            }
            JobDef def = job.def;
            return def == JobDefOf.DoBill
                || def == JobDefOf.FinishFrame
                || def == JobDefOf.Mine
                || def == JobDefOf.Harvest
                || def == JobDefOf.Sow
                || def == JobDefOf.CutPlant
                || def == JobDefOf.CutPlantDesignated
                || def == JobDefOf.HarvestDesignated;
        }

        private static int EstimateTicksToTarget(Pawn pawn, Job job)
        {
            if (pawn == null || job == null || pawn.Map == null)
            {
                return 0;
            }
            LocalTargetInfo target = job.GetTarget(TargetIndex.A);
            IntVec3 cell = target.IsValid ? (target.HasThing ? target.Thing.Position : target.Cell) : pawn.Position;
            return SleepQoLSchedule.TicksToWalk(pawn, pawn.Position, cell, false);
        }

        private static Building_Bed GetCachedBed(Pawn pawn, PawnRuntime runtime, int now)
        {
            if (pawn?.Map == null)
            {
                return null;
            }
            Building_Bed current = pawn.CurrentBed();
            if (current != null)
            {
                return current;
            }
            if (runtime != null && now - runtime.bedCacheTick < 250)
            {
                if (runtime.bedCache != null && (runtime.bedCache.Destroyed || !runtime.bedCache.Spawned))
                {
                    runtime.bedCache = null;
                }
                return runtime.bedCache;
            }
            Building_Bed found = null;
            try
            {
                found = RestUtility.FindBedFor(pawn);
            }
            catch
            {
                found = null;
            }
            if (runtime != null)
            {
                runtime.bedCache = found;
                runtime.bedCacheTick = now;
            }
            return found;
        }

        private static int EstimateTicksToBedFrom(Pawn pawn, IntVec3 fromCell, PawnRuntime runtime, int now)
        {
            if (pawn?.Map == null)
            {
                return 45;
            }
            Building_Bed bed = GetCachedBed(pawn, runtime, now);
            if (bed == null)
            {
                return 45;
            }
            return SleepQoLSchedule.TicksToWalk(pawn, fromCell.IsValid ? fromCell : pawn.Position, bed.Position, true);
        }

        private static bool JobWouldEndangerSleep(Pawn pawn, int workTicks, bool isSuperProject, IntVec3 jobEndCell)
        {
            if (!IsEligiblePawn(pawn))
            {
                return false;
            }
            MoonLightQoLSettings settings = MoonLightQoLMod.Settings;
            if (settings == null || !settings.sleepQolAntiProcrastination)
            {
                return false;
            }
            int now = Find.TickManager.TicksGame;
            SleepQoLSchedule.SleepWindow window = SleepQoLSchedule.FindSleepWindow(pawn, now);
            if (!window.Valid || window.EndTick <= now)
            {
                return false;
            }
            PawnRuntime runtime = GetRuntime(pawn);
            int toBed = EstimateTicksToBedFrom(pawn, jobEndCell, runtime, now);
            int estimatedBedTick = now + Mathf.Max(0, workTicks) + toBed;
            if (now < window.StartTick && estimatedBedTick <= window.StartTick)
            {
                return false;
            }
            Need_Rest rest = pawn.needs.rest;
            float predicted = rest.CurLevel - SleepQoLSchedule.PredictLoss(pawn, rest, rest.CurLevel, estimatedBedTick - now);
            PawnSleepQoLRecord record = GetRecord(pawn, false);
            float sleepTarget = GetSleepTargetEffective(record, pawn, rest);
            bool smart = GetSmartEffective(record);
            float targetAtEnd = Mathf.Max(sleepTarget, smart ? 1f : 0f);
            if (smart && window.HasWork)
            {
                int gap = Mathf.Max(0, window.WorkStartTick - window.EndTick);
                targetAtEnd = Mathf.Max(targetAtEnd, SleepQoLSchedule.RequiredStartLevel(pawn, rest, 0.75f, gap));
            }
            if (targetAtEnd <= 0f)
            {
                return false;
            }
            targetAtEnd = Mathf.Min(targetAtEnd, GetEffectiveMaxRest(rest));
            if (predicted >= targetAtEnd - 0.0005f)
            {
                return false;
            }
            if (estimatedBedTick >= window.EndTick)
            {
                return true;
            }
            int capTicks = settings.sleepQolMaxOvertimeHours > 0f
                ? Mathf.RoundToInt(settings.sleepQolMaxOvertimeHours * SleepQoLSchedule.HourTicks)
                : 0;
            if (isSuperProject && capTicks > 0 && estimatedBedTick <= window.StartTick + capTicks)
            {
                return false;
            }
            if (predicted <= 0f)
            {
                return true;
            }
            Building_Bed bed = GetCachedBed(pawn, runtime, now);
            int sleepNeed = SleepQoLSchedule.TicksToRest(pawn, rest, predicted, targetAtEnd, bed);
            int available = window.EndTick - estimatedBedTick;
            return available < sleepNeed;
        }

        public static void OnJobTrackerTick(Pawn pawn)
        {
            MoonLightQoLSettings settings = MoonLightQoLMod.Settings;
            if (pawn == null || settings == null || !settings.sleepQolAntiProcrastination)
            {
                return;
            }
            // 调用方 MoonLightQoLGameComponent.GameComponentTick 已每 60 tick 统一触发一次，
            // 此处不再二次按 thingIDNumber % 60 过滤，避免 59/60 殖民者永久跳过。
            int now = Find.TickManager.TicksGame;
            if (!IsEligiblePawn(pawn))
            {
                return;
            }
            Pawn_JobTracker jobs = pawn.jobs;
            Job job = jobs?.curJob;
            JobDriver driver = jobs?.curDriver;
            if (job == null || driver == null || job.playerForced || job.startTick < 0)
            {
                return;
            }
            if (pawn.Downed || pawn.InMentalState || job.def == JobDefOf.LayDown)
            {
                return;
            }
            SleepQoLSchedule.SleepWindow nearWindow = SleepQoLSchedule.FindSleepWindow(pawn, now);
            if (!nearWindow.Valid || now < nearWindow.StartTick - 2 * SleepQoLSchedule.HourTicks)
            {
                return;
            }
            PawnRuntime runtime = GetRuntime(pawn);
            if (runtime.allowedJobId == job.loadID)
            {
                return;
            }
            if (!SleepJobProgress.TryGetProgress(pawn, job, driver, out float progress, out int remainingTicks))
            {
                return;
            }
            LocalTargetInfo targetA = job.GetTarget(TargetIndex.A);
            IntVec3 jobEndCell = targetA.IsValid ? (targetA.HasThing ? targetA.Thing.Position : targetA.Cell) : pawn.Position;
            if (progress >= 0.75f)
            {
                int capTicks = settings.sleepQolMaxOvertimeHours > 0f
                    ? Mathf.RoundToInt(settings.sleepQolMaxOvertimeHours * SleepQoLSchedule.HourTicks)
                    : 0;
                int estimatedBedTick = now + Mathf.Max(0, remainingTicks) + EstimateTicksToBedFrom(pawn, jobEndCell, runtime, now);
                if (estimatedBedTick <= nearWindow.StartTick + capTicks)
                {
                    runtime.allowedJobId = job.loadID;
                    return;
                }
            }
            bool superProject = remainingTicks > SuperProjectWorkTicks;
            if (!JobWouldEndangerSleep(pawn, remainingTicks, superProject, jobEndCell))
            {
                return;
            }
            if (now - runtime.lastInterruptTick < InterruptCooldownTicks)
            {
                return;
            }
            runtime.lastInterruptTick = now;
            runtime.allowedJobId = -1;
            try
            {
                pawn.jobs.EndCurrentJob(JobCondition.InterruptForced);
            }
            catch
            {
                // never let an interruption attempt break job ticking
            }
        }

        // ── 单格 2x2 紧凑 Gizmo ──
        public static bool ShouldShowGizmo(Pawn pawn)
        {
            return IsEligiblePawn(pawn)
                && MoonLightQoLMod.Settings != null
                && MoonLightQoLMod.Settings.sleepQolShowCompactGizmo
                && pawn.IsColonistPlayerControlled
                && pawn.RaceProps.Humanlike
                && !pawn.Dead
                && pawn.needs?.rest != null;
        }

        public static void GetGizmoState(Pawn pawn, out float maintain, out float direct, out float sleepTarget, out bool smart, out float maxRest)
        {
            maintain = 0f;
            direct = 0f;
            sleepTarget = 1f;
            smart = true;
            maxRest = 1f;
            if (!IsEligiblePawn(pawn))
            {
                return;
            }
            Need_Rest rest = pawn.needs.rest;
            PawnSleepQoLRecord record = GetRecord(pawn, false);
            maxRest = GetEffectiveMaxRest(rest);
            maintain = record != null ? ClampTarget(pawn, rest, record.maintainTarget) : 0f;
            direct = record != null ? ClampTarget(pawn, rest, record.directTarget) : 0f;
            sleepTarget = GetSleepTargetEffective(record, pawn, rest);
            smart = GetSmartEffective(record);
        }

        public static List<float> GetTargetOptions(Pawn pawn)
        {
            if (!IsEligiblePawn(pawn) || pawn.needs?.rest == null)
            {
                return new List<float> { 0f };
            }
            return BuildTargetOptions(pawn, pawn.needs.rest);
        }

        private static List<float> BuildTargetOptions(Pawn pawn, Need_Rest rest)
        {
            List<float> options = new List<float> { 0f };
            float max = GetEffectiveMaxRest(rest);
            if (float.IsNaN(max) || max <= 0f)
            {
                return options;
            }
            bool infiniteMax = float.IsPositiveInfinity(max);
            if (!infiniteMax && max < 0.5f)
            {
                AddTargetOption(options, max);
                return options;
            }

            float firstEnd = infiniteMax ? 2f : Mathf.Min(2f, max);
            for (float value = 0.5f; value <= firstEnd + 0.001f; value += 0.25f)
            {
                AddTargetOption(options, value);
            }

            if (infiniteMax || max > 2f + 0.001f)
            {
                float secondEnd = infiniteMax ? 5f : Mathf.Min(5f, max);
                for (float value = 2.5f; value <= secondEnd + 0.001f; value += 0.5f)
                {
                    AddTargetOption(options, value);
                }
            }

            if (infiniteMax)
            {
                AddTargetOption(options, 10f);
            }
            else
            {
                if (max >= 10f - 0.001f)
                {
                    AddTargetOption(options, 10f);
                }
                if (max <= 10f + 0.001f)
                {
                    AddTargetOption(options, max);
                }
            }
            return options;
        }

        private static void AddTargetOption(List<float> options, float value)
        {
            if (!float.IsFinite(value) || value <= 0f)
            {
                return;
            }
            for (int i = 0; i < options.Count; i++)
            {
                if (Mathf.Abs(options[i] - value) <= 0.001f)
                {
                    return;
                }
            }
            options.Add(value);
        }

        private static float NextTargetOption(Pawn pawn, Need_Rest rest, float current)
        {
            List<float> options = BuildTargetOptions(pawn, rest);
            for (int i = 0; i < options.Count; i++)
            {
                if (options[i] > current + 0.001f)
                {
                    return options[i];
                }
            }
            return options[0];
        }

        public static void CycleMaintainTarget(Pawn pawn)
        {
            if (!IsEligiblePawn(pawn) || pawn.needs?.rest == null)
            {
                return;
            }
            PawnSleepQoLRecord record = GetRecord(pawn, true);
            if (record == null)
            {
                return;
            }
            SetMaintainTarget(pawn, NextTargetOption(pawn, pawn.needs.rest, ClampTarget(pawn, pawn.needs.rest, record.maintainTarget)));
        }

        public static void CycleDirectTarget(Pawn pawn)
        {
            if (!IsEligiblePawn(pawn) || pawn.needs?.rest == null)
            {
                return;
            }
            PawnSleepQoLRecord record = GetRecord(pawn, true);
            if (record == null)
            {
                return;
            }
            SetDirectTarget(pawn, NextTargetOption(pawn, pawn.needs.rest, ClampTarget(pawn, pawn.needs.rest, record.directTarget)));
        }

        public static void CycleSleepTarget(Pawn pawn)
        {
            if (!IsEligiblePawn(pawn) || pawn.needs?.rest == null)
            {
                return;
            }
            PawnSleepQoLRecord record = GetRecord(pawn, true);
            if (record == null)
            {
                return;
            }
            float current = GetSleepTargetEffective(record, pawn, pawn.needs.rest);
            SetSleepTarget(pawn, NextTargetOption(pawn, pawn.needs.rest, current));
        }

        public static void SetMaintainTarget(Pawn pawn, float target)
        {
            if (!IsEligiblePawn(pawn) || pawn.needs?.rest == null)
            {
                return;
            }
            PawnSleepQoLRecord record = GetRecord(pawn, true);
            if (record == null)
            {
                return;
            }
            record.maintainTarget = ClampTarget(pawn, pawn.needs.rest, target);
            PawnRuntime runtime = GetRuntime(pawn);
            runtime.maintainSatisfied = false;
            runtime.maintainSatisfiedTarget = record.maintainTarget;
            runtime.cachedGuidanceTick = -1;
            if (record.maintainTarget <= 0f)
            {
                if (runtime.lastMode == SleepQoLMode.Maintain)
                {
                    runtime.sleepState = SleepQoLState.Idle;
                }
            }
        }

        public static void SetDirectTarget(Pawn pawn, float target)
        {
            if (!IsEligiblePawn(pawn) || pawn.needs?.rest == null)
            {
                return;
            }
            PawnSleepQoLRecord record = GetRecord(pawn, true);
            if (record == null)
            {
                return;
            }
            record.directTarget = ClampTarget(pawn, pawn.needs.rest, target);
            PawnRuntime runtime = GetRuntime(pawn);
            runtime.cooldownUntilTick = 0;
            runtime.cachedGuidanceTick = -1;
            runtime.sleepState = record.directTarget > 0f ? SleepQoLState.SeekingBed : SleepQoLState.Idle;
            if (record.directTarget > 0f)
            {
                runtime.lastMode = SleepQoLMode.Direct;
            }
        }

        public static void SetSleepTarget(Pawn pawn, float target)
        {
            if (!IsEligiblePawn(pawn) || pawn.needs?.rest == null)
            {
                return;
            }
            PawnSleepQoLRecord record = GetRecord(pawn, true);
            if (record == null)
            {
                return;
            }
            record.sleepTargetOverride = target <= 0f ? 0f : ClampTarget(pawn, pawn.needs.rest, target);
            PawnRuntime runtime = GetRuntime(pawn);
            runtime.sleepState = SleepQoLState.Idle;
            runtime.sleepWindowKey = 0;
            runtime.cachedRequiredTick = -1;
            runtime.cachedGuidanceTick = -1;
        }

        public static void ClearMaintainTarget(Pawn pawn)
        {
            SetMaintainTarget(pawn, 0f);
        }

        public static void ClearDirectTarget(Pawn pawn)
        {
            SetDirectTarget(pawn, 0f);
        }

        public static void ClearSleepTarget(Pawn pawn)
        {
            SetSleepTarget(pawn, 0f);
        }

        public static bool HasSleepTargetOverride(Pawn pawn)
        {
            PawnSleepQoLRecord record = GetRecord(pawn, false);
            return record != null && record.sleepTargetOverride >= 0f;
        }

        public static void ResetSleepTargetToGlobal(Pawn pawn)
        {
            if (!IsEligiblePawn(pawn))
            {
                return;
            }
            PawnSleepQoLRecord record = GetRecord(pawn, false);
            if (record != null)
            {
                record.sleepTargetOverride = -1f;
            }
            PawnRuntime runtime = GetRuntime(pawn);
            runtime.sleepState = SleepQoLState.Idle;
            runtime.sleepWindowKey = 0;
            runtime.cachedRequiredTick = -1;
            runtime.cachedGuidanceTick = -1;
        }

        public static bool HasSmartOverride(Pawn pawn)
        {
            PawnSleepQoLRecord record = GetRecord(pawn, false);
            return record != null && record.smartOverride >= 0;
        }

        public static void ResetSmartToGlobal(Pawn pawn)
        {
            if (!IsEligiblePawn(pawn))
            {
                return;
            }
            PawnSleepQoLRecord record = GetRecord(pawn, false);
            if (record != null)
            {
                record.smartOverride = -1;
            }
            PawnRuntime runtime = GetRuntime(pawn);
            runtime.sleepState = SleepQoLState.Idle;
            runtime.sleepWindowKey = 0;
            runtime.cachedRequiredTick = -1;
            runtime.cachedGuidanceTick = -1;
        }

        public static void ToggleSmartSchedule(Pawn pawn)
        {
            if (!IsEligiblePawn(pawn))
            {
                return;
            }
            PawnSleepQoLRecord record = GetRecord(pawn, true);
            if (record == null)
            {
                return;
            }
            bool current = GetSmartEffective(record);
            record.smartOverride = current ? 0 : 1;
            PawnRuntime runtime = GetRuntime(pawn);
            runtime.sleepState = SleepQoLState.Idle;
            runtime.sleepWindowKey = 0;
            runtime.cachedRequiredTick = -1;
            runtime.cachedGuidanceTick = -1;
        }
    }
}
