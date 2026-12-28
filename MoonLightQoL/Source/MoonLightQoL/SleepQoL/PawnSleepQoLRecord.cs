using Verse;

namespace MoonLightQoL.SleepQoL
{
    public enum SleepQoLMode
    {
        None,
        Direct,
        Maintain,
        SleepSchedule
    }

    public enum SleepQoLState
    {
        Idle,
        SeekingBed,
        Sleeping,
        Satisfied
    }

    public class PawnSleepQoLRecord : IExposable
    {
        public int pawnId;
        public float maintainTarget;
        public float directTarget;
        public float sleepTargetOverride = -1f;
        public int smartOverride = -1;

        public void ExposeData()
        {
            Scribe_Values.Look(ref pawnId, "pawnId", 0);
            Scribe_Values.Look(ref maintainTarget, "maintainTarget", 0f);
            Scribe_Values.Look(ref directTarget, "directTarget", 0f);
            Scribe_Values.Look(ref sleepTargetOverride, "sleepTargetOverride", -1f);
            Scribe_Values.Look(ref smartOverride, "smartOverride", -1);
        }
    }
}
