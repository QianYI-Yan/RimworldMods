using System.Collections.Generic;
using MoonLightQoL.Policies;
using MoonLightQoL.SleepQoL;
using MoonLightQoL.Storage;
using RimWorld;
using Verse;

namespace MoonLightQoL
{
    public class MoonLightQoLGameComponent : GameComponent
    {
        public List<ApparelPolicy> baselineOutfits = new List<ApparelPolicy>();
        public List<FoodPolicy> baselineFoods = new List<FoodPolicy>();
        public List<DrugPolicy> baselineDrugs = new List<DrugPolicy>();
        public List<ReadingPolicy> baselineReadings = new List<ReadingPolicy>();
        public List<string> baselineOutfitSources = new List<string>();
        public List<string> baselineFoodSources = new List<string>();
        public List<string> baselineDrugSources = new List<string>();
        public List<string> baselineReadingSources = new List<string>();
        public List<int> baselineOutfitOriginKinds = new List<int>();
        public List<int> baselineFoodOriginKinds = new List<int>();
        public List<int> baselineDrugOriginKinds = new List<int>();
        public List<int> baselineReadingOriginKinds = new List<int>();
        public bool baselineFromImportedSnapshot;
        public int baselineOriginKind;
        public List<int> trackedZoneIds = new List<int>();
        public List<int> trackedZonePresets = new List<int>();
        public List<PawnSleepQoLRecord> sleepQoLRecords = new List<PawnSleepQoLRecord>();

        public MoonLightQoLGameComponent(Game game)
        {
            // 异步读档会多次 new Game()；全局静态字典清理统一由主线程 Patch_Game_Dispose_ClearCache 负责，
            // SleepQoL 组件绑定延后到 StartedNewGame / PostLoadInit，避免打断主线程 UI。
        }

        public override void StartedNewGame()
        {
            // 非 Game.Dispose 路径（如 QuickTestPlay）开启新局时的静态缓存兜底清理。
            StorageResetUtility.ClearGameState();
            PolicyRegenerator.ClearBaselineState();
            SleepQoLManager.BindComponent(this);
        }

        public override void ExposeData()
        {
            if (Scribe.mode == LoadSaveMode.Saving)
            {
                PolicyRegenerator.ExportBaseline(this);
                StorageResetUtility.ExportZonePresets(trackedZoneIds, trackedZonePresets);
                SleepQoLManager.CleanupOrphansOnSaving(this);
            }

            Scribe_Collections.Look(ref baselineOutfits, "mlqBaselineOutfits", LookMode.Deep);
            Scribe_Collections.Look(ref baselineFoods, "mlqBaselineFoods", LookMode.Deep);
            Scribe_Collections.Look(ref baselineDrugs, "mlqBaselineDrugs", LookMode.Deep);
            Scribe_Collections.Look(ref baselineReadings, "mlqBaselineReadings", LookMode.Deep);
            Scribe_Collections.Look(ref baselineOutfitSources, "mlqBaselineOutfitSources", LookMode.Value);
            Scribe_Collections.Look(ref baselineFoodSources, "mlqBaselineFoodSources", LookMode.Value);
            Scribe_Collections.Look(ref baselineDrugSources, "mlqBaselineDrugSources", LookMode.Value);
            Scribe_Collections.Look(ref baselineReadingSources, "mlqBaselineReadingSources", LookMode.Value);
            Scribe_Collections.Look(ref baselineOutfitOriginKinds, "mlqBaselineOutfitOriginKinds", LookMode.Value);
            Scribe_Collections.Look(ref baselineFoodOriginKinds, "mlqBaselineFoodOriginKinds", LookMode.Value);
            Scribe_Collections.Look(ref baselineDrugOriginKinds, "mlqBaselineDrugOriginKinds", LookMode.Value);
            Scribe_Collections.Look(ref baselineReadingOriginKinds, "mlqBaselineReadingOriginKinds", LookMode.Value);
            Scribe_Values.Look(ref baselineFromImportedSnapshot, "mlqBaselineFromImportedSnapshot", false);
            Scribe_Values.Look(ref baselineOriginKind, "mlqBaselineOriginKind", 0);
            Scribe_Collections.Look(ref trackedZoneIds, "mlqTrackedZoneIds", LookMode.Value);
            Scribe_Collections.Look(ref trackedZonePresets, "mlqTrackedZonePresets", LookMode.Value);
            Scribe_Collections.Look(ref sleepQoLRecords, "mlqSleepQoLRecords", LookMode.Deep);

            if (Scribe.mode == LoadSaveMode.PostLoadInit)
            {
                if (baselineOutfits == null) baselineOutfits = new List<ApparelPolicy>();
                if (baselineFoods == null) baselineFoods = new List<FoodPolicy>();
                if (baselineDrugs == null) baselineDrugs = new List<DrugPolicy>();
                if (baselineReadings == null) baselineReadings = new List<ReadingPolicy>();
                if (baselineOutfitSources == null) baselineOutfitSources = new List<string>();
                if (baselineFoodSources == null) baselineFoodSources = new List<string>();
                if (baselineDrugSources == null) baselineDrugSources = new List<string>();
                if (baselineReadingSources == null) baselineReadingSources = new List<string>();
                if (baselineOutfitOriginKinds == null) baselineOutfitOriginKinds = new List<int>();
                if (baselineFoodOriginKinds == null) baselineFoodOriginKinds = new List<int>();
                if (baselineDrugOriginKinds == null) baselineDrugOriginKinds = new List<int>();
                if (baselineReadingOriginKinds == null) baselineReadingOriginKinds = new List<int>();
                if (trackedZoneIds == null) trackedZoneIds = new List<int>();
                if (trackedZonePresets == null) trackedZonePresets = new List<int>();
                if (sleepQoLRecords == null) sleepQoLRecords = new List<PawnSleepQoLRecord>();
                sleepQoLRecords.RemoveAll(r => r == null);
                PolicyRegenerator.ImportBaseline(this);
                StorageResetUtility.ImportZonePresets(trackedZoneIds, trackedZonePresets);
                SleepQoLManager.OnGameLoaded(this);
            }
        }

        public override void GameComponentUpdate()
        {
            // 储存目标缓存只在一个渲染帧内复用，帧首清理避免长期持有地图对象。
            StorageResetUtility.ClearCache();
            SleepQoLManager.GameComponentUpdate();
            MoonLightQoL.Notifications.NotificationCenter.UpdateFocusSnapshot();
        }

        public override void GameComponentTick()
        {
            MoonLightQoLSettings settings = MoonLightQoLMod.Settings;
            if (settings == null || !settings.sleepQolAntiProcrastination)
            {
                return;
            }
            if (Find.TickManager == null || Find.TickManager.TicksGame % 60 != 0 || Find.Maps == null)
            {
                return;
            }
            for (int m = 0; m < Find.Maps.Count; m++)
            {
                Map map = Find.Maps[m];
                if (map?.mapPawns == null)
                {
                    continue;
                }
                List<Pawn> playerPawns = map.mapPawns.SpawnedPawnsInFaction(Faction.OfPlayer);
                for (int i = 0; i < playerPawns.Count; i++)
                {
                    Pawn pawn = playerPawns[i];
                    if (pawn != null && (pawn.IsColonistPlayerControlled || pawn.IsColonySubhumanPlayerControlled))
                    {
                        SleepQoLManager.OnJobTrackerTick(pawn);
                    }
                }
            }
        }
    }
}
