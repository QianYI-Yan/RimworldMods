using System.Collections.Generic;
using MoonLightQoL.NeedOverflow;
using RimWorld;
using UnityEngine;
using Verse;

namespace MoonLightQoL.SleepQoL
{
    internal static class SleepQoLSchedule
    {
        public const int HourTicks = 2500;
        public const int TicksPerDay = 60000;
        private const int NeedIntervalTicks = 150;
        private const float BaseRestGainPerInterval = 0.005714286f;
        private const float BaseRestFallPerTick = 1.5833333E-05f;

        public struct SleepWindow
        {
            public bool Valid;
            public int Key;
            public int StartTick;
            public int EndTick;
            public int WorkStartTick;
            public bool HasWork;
            public int EndHour;
        }

        public static bool IsSleepHour(Pawn pawn, int hour)
        {
            List<TimeAssignmentDef> times = pawn?.timetable?.times;
            if (times == null || times.Count == 0)
            {
                return false;
            }
            int index = ((hour % 24) + 24) % 24;
            return times[Mathf.Min(index, times.Count - 1)] == TimeAssignmentDefOf.Sleep;
        }

        public static bool IsWorkHour(Pawn pawn, int hour)
        {
            List<TimeAssignmentDef> times = pawn?.timetable?.times;
            if (times == null || times.Count == 0)
            {
                return false;
            }
            int index = ((hour % 24) + 24) % 24;
            return times[Mathf.Min(index, times.Count - 1)] == TimeAssignmentDefOf.Work;
        }

        public static TimeAssignmentDef CurrentAssignment(Pawn pawn)
        {
            return pawn?.timetable?.CurrentAssignment ?? TimeAssignmentDefOf.Anything;
        }

        public static SleepWindow FindSleepWindow(Pawn pawn, int nowTick)
        {
            SleepWindow result = default;
            if (pawn == null || pawn.RaceProps == null || !pawn.RaceProps.Humanlike || pawn.timetable?.times == null)
            {
                return result;
            }
            List<TimeAssignmentDef> times = pawn.timetable.times;
            if (times.Count < 24)
            {
                return result;
            }
            int currentHour = GenLocalDate.HourOfDay(pawn);
            int dayTick = GenLocalDate.DayTick(pawn);
            int intoHour = Mathf.Clamp(dayTick % HourTicks, 0, HourTicks - 1);

            int startHour;
            int count;
            int back = 0;
            if (IsSleepHour(pawn, currentHour))
            {
                startHour = currentHour;
                while (back < 24 && IsSleepHour(pawn, startHour - 1))
                {
                    startHour = ((startHour - 1) % 24 + 24) % 24;
                    back++;
                }
                count = 0;
                int cursor = startHour;
                while (count < 24 && IsSleepHour(pawn, cursor))
                {
                    count++;
                    cursor = ((cursor + 1) % 24 + 24) % 24;
                }
                result.StartTick = nowTick - intoHour - back * HourTicks;
            }
            else
            {
                bool found = false;
                startHour = 0;
                count = 0;
                int startOffset = 0;
                for (int offset = 1; offset <= 24; offset++)
                {
                    int hour = ((currentHour + offset) % 24 + 24) % 24;
                    if (!IsSleepHour(pawn, hour))
                    {
                        continue;
                    }
                    int prevHour = ((hour - 1) % 24 + 24) % 24;
                    if (!IsSleepHour(pawn, prevHour))
                    {
                        startHour = hour;
                        startOffset = offset;
                        found = true;
                        break;
                    }
                }
                if (!found)
                {
                    return result;
                }
                int cursor = startHour;
                while (count < 24 && IsSleepHour(pawn, cursor))
                {
                    count++;
                    cursor = ((cursor + 1) % 24 + 24) % 24;
                }
                result.StartTick = nowTick + startOffset * HourTicks - intoHour;
            }

            if (count <= 0)
            {
                return result;
            }
            result.Valid = true;
            result.Key = result.StartTick;
            result.EndTick = result.StartTick + count * HourTicks;
            result.EndHour = ((startHour + count) % 24 + 24) % 24;
            result.HasWork = false;
            result.WorkStartTick = result.EndTick;
            for (int i = 0; i < 24; i++)
            {
                int hour = ((result.EndHour + i) % 24 + 24) % 24;
                if (IsWorkHour(pawn, hour))
                {
                    result.WorkStartTick = result.EndTick + i * HourTicks;
                    result.HasWork = true;
                    break;
                }
            }
            return result;
        }

        public static float RestEffectiveness(Pawn pawn, Building_Bed bed)
        {
            if (bed != null && bed.def != null && bed.def.statBases != null
                && bed.def.statBases.StatListContains(StatDefOf.BedRestEffectiveness))
            {
                return bed.GetStatValue(StatDefOf.BedRestEffectiveness);
            }
            return StatDefOf.BedRestEffectiveness.valueIfMissing;
        }

        public static float GainPerInterval(Pawn pawn, Need_Rest rest, float level, Building_Bed bed)
        {
            if (pawn == null || rest == null)
            {
                return 0f;
            }
            float effectiveness = RestEffectiveness(pawn, bed);
            float rateMultiplier = 1f;
            try
            {
                rateMultiplier = pawn.GetStatValue(StatDefOf.RestRateMultiplier);
            }
            catch
            {
                rateMultiplier = 1f;
            }
            float gain = BaseRestGainPerInterval * effectiveness * rateMultiplier;
            float slow = NeedOverflowBridge.GetRestSlowGainMultiplier();
            if (slow > 0f)
            {
                float pct = level / Mathf.Max(0.0001f, rest.MaxLevel);
                gain /= Mathf.Max((pct - 1f) * slow + 1f, 1f);
            }
            return gain;
        }

        public static float FallPerInterval(Pawn pawn, Need_Rest rest, float level)
        {
            if (pawn == null || rest == null)
            {
                return 0f;
            }
            float categoryFactor;
            if (level < 0.01f)
            {
                categoryFactor = 0.6f;
            }
            else if (level < 0.14f)
            {
                categoryFactor = 0.3f;
            }
            else if (level < 0.28f)
            {
                categoryFactor = 0.7f;
            }
            else
            {
                categoryFactor = 1f;
            }
            float restFallFactor = pawn.health?.hediffSet?.RestFallFactor ?? 1f;
            float rateFactor = 1f;
            try
            {
                rateFactor = pawn.GetStatValue(StatDefOf.RestFallRateFactor);
            }
            catch
            {
                rateFactor = 1f;
            }
            float amount = BaseRestFallPerTick * restFallFactor * categoryFactor * NeedIntervalTicks * rateFactor;
            float fast = NeedOverflowBridge.GetRestFastDrainMultiplier();
            if (fast > 0f)
            {
                float pct = level / Mathf.Max(0.0001f, rest.MaxLevel);
                amount *= Mathf.Max((pct - 1f) * fast + 1f, 1f);
            }
            return Mathf.Max(0f, amount);
        }

        public static float PredictLoss(Pawn pawn, Need_Rest rest, float startLevel, int ticks)
        {
            if (pawn == null || rest == null || ticks <= 0 || startLevel <= 0f)
            {
                return 0f;
            }
            float level = startLevel;
            int remaining = ticks;
            int guard = 0;
            while (remaining > 0 && level > 0f && guard++ < 100000)
            {
                int step = Mathf.Min(NeedIntervalTicks, remaining);
                float perInterval = FallPerInterval(pawn, rest, level);
                level -= perInterval * ((float)step / NeedIntervalTicks);
                remaining -= step;
            }
            return Mathf.Max(0f, startLevel - Mathf.Max(0f, level));
        }

        public static int TicksToRest(Pawn pawn, Need_Rest rest, float startLevel, float target, Building_Bed bed, int maxTicks = 96000)
        {
            if (pawn == null || rest == null)
            {
                return maxTicks + 1;
            }
            if (startLevel >= target - 0.0005f)
            {
                return 0;
            }
            float level = startLevel;
            int ticks = 0;
            while (level < target - 0.0005f && ticks < maxTicks)
            {
                float gain = GainPerInterval(pawn, rest, level, bed);
                if (gain <= 0.00001f)
                {
                    return maxTicks + 1;
                }
                level += gain;
                ticks += NeedIntervalTicks;
            }
            return level >= target - 0.0005f ? ticks : maxTicks + 1;
        }

        public static int TicksToWalk(Pawn pawn, IntVec3 from, IntVec3 to, bool addLieDown = true)
        {
            int ticks = 0;
            if (pawn != null && from.IsValid && to.IsValid)
            {
                float distance = (from - to).LengthHorizontal;
                float speed = 4.6f;
                try
                {
                    speed = Mathf.Max(0.1f, pawn.GetStatValue(StatDefOf.MoveSpeed));
                }
                catch
                {
                    speed = 4.6f;
                }
                ticks = Mathf.CeilToInt(distance / speed * 60f * 1.2f);
            }
            if (addLieDown)
            {
                ticks += 45;
            }
            return Mathf.Max(0, ticks);
        }
    }
}
