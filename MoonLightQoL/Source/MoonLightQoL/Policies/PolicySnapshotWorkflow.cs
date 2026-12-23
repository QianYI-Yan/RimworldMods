using System;
using System.IO;
using RimWorld;
using RimWorld.Planet;
using Verse;
using Verse.Profile;

namespace MoonLightQoL.Policies
{
    internal static class PolicySnapshotWorkflow
    {
        private enum WorkflowState
        {
            Idle,
            WaitingForCapture,
            WaitingForReturnLoad,
            WaitingForApply
        }

        private const double CaptureTimeoutSeconds = 180.0;
        private const double ReturnTimeoutSeconds = 180.0;

        private static WorkflowState state = WorkflowState.Idle;
        private static string targetSaveFileName = string.Empty;
        private static DateTime deadlineUtc;
        private static string lastKnownSaveFileName = string.Empty;
        private static string returnableSaveCheckedName;
        private static bool returnableSaveExists;
        private static bool loadedGameReadyForSnapshot;
        private static Game captureGame;
        private static bool captureUsedFallback;

        public static string LastKnownSaveFileName => lastKnownSaveFileName ?? string.Empty;

        public static bool IsIdle => state == WorkflowState.Idle;

        public static bool ShouldSaveNewGameSnapshot()
        {
            return state != WorkflowState.WaitingForCapture || !captureUsedFallback;
        }

        public static void NotifyNewGameStarted()
        {
            lastKnownSaveFileName = string.Empty;
            returnableSaveCheckedName = null;
            if (state == WorkflowState.WaitingForCapture
                && (captureGame == null || !ReferenceEquals(Current.Game, captureGame)))
            {
                Log.Warning("[MoonLightQoL] Canceled stale auto policy capture because a different new game started.");
                Reset();
            }
        }

        public static void NotifyMainMenu()
        {
            if (state != WorkflowState.Idle)
            {
                Log.Warning("[MoonLightQoL] Auto policy capture canceled because the game returned to the main menu.");
                Reset();
            }
            lastKnownSaveFileName = string.Empty;
            returnableSaveCheckedName = null;
        }

        public static bool CanAutoCaptureNow()
        {
            return state == WorkflowState.Idle && PolicyRegenerator.CanInsertNow() && HasReturnableSave();
        }

        public static bool CanStartAutoCapture(out string failureReason)
        {
            failureReason = null;
            if (!PolicyRegenerator.CanInsertNow())
            {
                failureReason = "MLQ.SnapshotNeedPlayingSave".Translate();
                return false;
            }
            if (state != WorkflowState.Idle)
            {
                failureReason = "MLQ.SnapshotBusy".Translate();
                return false;
            }
            if (!HasReturnableSave())
            {
                failureReason = "MLQ.SnapshotNeedSavedGame".Translate();
                return false;
            }
            return true;
        }

        public static bool HasReturnableSave()
        {
            if (string.IsNullOrEmpty(lastKnownSaveFileName))
            {
                return false;
            }
            if (!string.Equals(returnableSaveCheckedName, lastKnownSaveFileName, StringComparison.OrdinalIgnoreCase))
            {
                returnableSaveCheckedName = lastKnownSaveFileName;
                returnableSaveExists = HasSavedGame(lastKnownSaveFileName);
            }
            return returnableSaveExists;
        }

        public static bool BeginAutoCapture()
        {
            if (!CanStartAutoCapture(out _))
            {
                return false;
            }
            targetSaveFileName = lastKnownSaveFileName;
            deadlineUtc = DateTime.UtcNow.AddSeconds(CaptureTimeoutSeconds);
            captureGame = null;
            captureUsedFallback = false;
            loadedGameReadyForSnapshot = false;
            state = WorkflowState.WaitingForCapture;
            Log.Message("[MoonLightQoL] Auto new-game policy capture started; target save=" + targetSaveFileName);
            LongEventHandler.QueueLongEvent(StartQuickNewGame, "GeneratingMap", doAsynchronously: true, null);
            return true;
        }

        private static void StartQuickNewGame()
        {
            string ideoTempPath = null;
            try
            {
                Scenario scenario = TryCopyCurrentScenario();
                if (scenario == null)
                {
                    Fail("Failed to copy current scenario for policy capture; staying in current game.");
                    return;
                }
                bool classicMode;
                ideoTempPath = TryExportPlayerIdeo(out classicMode);
                if (Current.Game != null)
                {
                    Current.Game.Dispose();
                }
                MemoryUtility.ClearAllMapsAndWorld();
                captureUsedFallback = false;
                if (!TryStartQuickNewGameWithScenario(scenario, ideoTempPath, classicMode))
                {
                    captureUsedFallback = true;
                    MemoryUtility.ClearAllMapsAndWorld();
                    Root_Play.SetupForQuickTestPlay();
                }
                captureGame = Current.Game;
                PageUtility.InitGameStart();
            }
            catch (Exception ex)
            {
                Fail("Failed to start quick new game for policy capture: " + ex);
            }
            finally
            {
                TryDeleteTempFile(ideoTempPath);
            }
        }

        private static Scenario TryCopyCurrentScenario()
        {
            try
            {
                return Current.Game?.Scenario?.CopyForEditing();
            }
            catch (Exception ex)
            {
                Log.Warning("[MoonLightQoL] Failed to copy current scenario for quick capture: " + ex.Message);
                return null;
            }
        }

        private static string TryExportPlayerIdeo(out bool classicMode)
        {
            classicMode = false;
            if (!ModsConfig.IdeologyActive)
            {
                return null;
            }
            string path = null;
            try
            {
                Ideo targetIdeo = Faction.OfPlayerSilentFail?.ideos?.PrimaryIdeo;
                if (targetIdeo == null)
                {
                    return null;
                }
                classicMode = Find.IdeoManager?.classicMode ?? false;
                string directory = Path.Combine(Path.GetTempPath(), "MoonLightQoL");
                Directory.CreateDirectory(directory);
                path = Path.Combine(directory, "TargetIdeo_" + Guid.NewGuid().ToString("N") + ".rid");
                string originalFileName = targetIdeo.fileName;
                try
                {
                    GameDataSaveLoader.SaveIdeo(targetIdeo, path);
                }
                finally
                {
                    targetIdeo.fileName = originalFileName;
                }
                if (File.Exists(path) && new FileInfo(path).Length > 0)
                {
                    return path;
                }
                TryDeleteTempFile(path);
                Log.Warning("[MoonLightQoL] Failed to export target save ideoligion for quick capture; continuing with generated ideoligion.");
                return null;
            }
            catch (Exception ex)
            {
                TryDeleteTempFile(path);
                Log.Warning("[MoonLightQoL] Failed to export target save ideoligion for quick capture: " + ex.Message);
                return null;
            }
        }

        private static bool TryStartQuickNewGameWithScenario(Scenario scenario, string ideoPath, bool classicMode)
        {
            try
            {
                StartQuickNewGameWithScenario(scenario, ideoPath, classicMode);
                return true;
            }
            catch (Exception ex)
            {
                Log.Warning("[MoonLightQoL] Failed to start quick capture with current scenario; falling back to Crashlanded: " + ex.Message);
                return false;
            }
        }

        private static void StartQuickNewGameWithScenario(Scenario scenario, string ideoPath, bool classicMode)
        {
            Current.ProgramState = ProgramState.Entry;
            Game.ClearCaches();
            Current.Game = new Game();
            Current.Game.InitData = new GameInitData();
            Current.Game.Scenario = scenario;
            Find.Scenario.PreConfigure();
            Current.Game.storyteller = new Storyteller(StorytellerDefOf.Cassandra, DifficultyDefOf.Rough);
            Current.Game.World = WorldGenerator.GenerateWorld(0.3f, GenText.RandomSeedString(), OverallRainfall.Normal, OverallTemperature.Normal, OverallPopulation.Normal, LandmarkDensity.Normal);
            TryApplyCapturedIdeo(ideoPath, classicMode);
            if (!Find.GameInitData.startingTile.Valid)
            {
                Find.GameInitData.ChooseRandomStartingTile();
            }
            Find.GameInitData.mapSize = 250;
            Find.Scenario.PostIdeoChosen();
        }

        private static bool TryApplyCapturedIdeo(string ideoPath, bool classicMode)
        {
            if (string.IsNullOrEmpty(ideoPath) || !ModsConfig.IdeologyActive)
            {
                return false;
            }
            try
            {
                IdeoManager ideoManager = Find.IdeoManager;
                if (ideoManager == null)
                {
                    return false;
                }
                ideoManager.classicMode = classicMode;
                if (!GameDataSaveLoader.TryLoadIdeo(ideoPath, out Ideo loadedIdeo) || loadedIdeo == null)
                {
                    Log.Warning("[MoonLightQoL] Failed to load target save ideoligion for quick capture; continuing with generated ideoligion.");
                    return false;
                }
                loadedIdeo = IdeoGenerator.InitLoadedIdeo(loadedIdeo);
                Faction playerFaction = Find.GameInitData?.playerFaction ?? Faction.OfPlayerSilentFail;
                if (playerFaction?.ideos == null)
                {
                    Log.Warning("[MoonLightQoL] Target save ideoligion could not be applied because the quick game has no player ideoligion tracker.");
                    return false;
                }
                foreach (Ideo ideo in ideoManager.IdeosListForReading)
                {
                    if (ideo != null)
                    {
                        ideo.initialPlayerIdeo = false;
                    }
                }
                playerFaction.ideos.SetPrimary(loadedIdeo);
                loadedIdeo.initialPlayerIdeo = true;
                ideoManager.Add(loadedIdeo);
                ideoManager.RemoveUnusedStartingIdeos();
                Log.Message("[MoonLightQoL] Applied target save ideoligion to quick capture game: " + loadedIdeo.name);
                return true;
            }
            catch (Exception ex)
            {
                Log.Warning("[MoonLightQoL] Failed to apply target save ideoligion to quick capture game: " + ex.Message);
                return false;
            }
        }

        private static void TryDeleteTempFile(string path)
        {
            if (string.IsNullOrEmpty(path))
            {
                return;
            }
            try
            {
                if (File.Exists(path))
                {
                    File.Delete(path);
                }
            }
            catch (Exception ex)
            {
                Log.Warning("[MoonLightQoL] Failed to delete temporary ideoligion file: " + ex.Message);
            }
        }

        public static void NotifyNewGameCaptureFinished(bool captured)
        {
            if (state != WorkflowState.WaitingForCapture)
            {
                return;
            }
            if (captureGame == null || !ReferenceEquals(Current.Game, captureGame))
            {
                Log.Warning("[MoonLightQoL] Ignored policy capture completion from an unexpected game; resetting workflow.");
                Reset();
                return;
            }
            if (!captured)
            {
                Fail("New-game policy capture produced no baseline; staying in the new game.");
                return;
            }
            state = WorkflowState.WaitingForReturnLoad;
            deadlineUtc = DateTime.UtcNow.AddSeconds(CaptureTimeoutSeconds);
        }

        public static void NotifySaveLoaded(string fileName)
        {
            if (string.IsNullOrEmpty(fileName))
            {
                return;
            }
            lastKnownSaveFileName = fileName;
            returnableSaveCheckedName = null;
            if (state == WorkflowState.WaitingForApply)
            {
                if (!string.Equals(fileName, targetSaveFileName, StringComparison.OrdinalIgnoreCase))
                {
                    Log.Warning("[MoonLightQoL] Loaded an unexpected save during auto policy capture: " + fileName);
                    Reset();
                }
                return;
            }
            if (state != WorkflowState.Idle)
            {
                Reset();
            }
        }

        public static void NotifySaveWritten(string fileName)
        {
            if (string.IsNullOrEmpty(fileName) || fileName.StartsWith("Autosave-", StringComparison.OrdinalIgnoreCase))
            {
                return;
            }
            lastKnownSaveFileName = fileName;
            returnableSaveCheckedName = null;
        }

        public static void Tick()
        {
            if (state == WorkflowState.WaitingForCapture)
            {
                if (DateTime.UtcNow >= deadlineUtc)
                {
                    Fail("Timed out waiting for new-game policy capture; staying in the new game.");
                }
                return;
            }
            if (state == WorkflowState.WaitingForReturnLoad)
            {
                if (!HasSavedGame(targetSaveFileName))
                {
                    Fail("Target save is missing before returning: " + targetSaveFileName);
                    return;
                }
                string fileName = targetSaveFileName;
                state = WorkflowState.WaitingForApply;
                deadlineUtc = DateTime.UtcNow.AddSeconds(ReturnTimeoutSeconds);
                LongEventHandler.QueueLongEvent(() => DispatchReturnLoad(fileName), "LoadingLongEvent", doAsynchronously: true, null);
                return;
            }
            if (state == WorkflowState.WaitingForApply)
            {
                if (loadedGameReadyForSnapshot)
                {
                    loadedGameReadyForSnapshot = false;
                    ProcessLoadedGameSnapshot();
                    return;
                }
                if (DateTime.UtcNow >= deadlineUtc)
                {
                    Fail("Timed out returning to target save after policy capture; staying in the new game.");
                }
            }
        }

        private static void DispatchReturnLoad(string fileName)
        {
            if (state != WorkflowState.WaitingForApply)
            {
                return;
            }
            try
            {
                GameDataSaveLoader.LoadGame(fileName);
            }
            catch (Exception ex)
            {
                Fail("Failed to load target save after policy capture: " + ex);
            }
        }

        public static void OnGameLoaded()
        {
            if (state != WorkflowState.WaitingForApply)
            {
                return;
            }
            // Game.LoadGame runs on the async long-event thread; defer snapshot apply/dialogs to the next main-thread Tick.
            loadedGameReadyForSnapshot = true;
        }

        private static void ProcessLoadedGameSnapshot()
        {
            string expected = targetSaveFileName;
            bool matches = string.Equals(lastKnownSaveFileName, expected, StringComparison.OrdinalIgnoreCase);
            bool usedFallback = captureUsedFallback;
            Reset();
            if (!matches)
            {
                Log.Warning("[MoonLightQoL] Auto policy capture returned to an unexpected save: " + lastKnownSaveFileName);
                return;
            }
            if (usedFallback)
            {
                Log.Warning("[MoonLightQoL] Auto policy capture used the Crashlanded fallback scenario; skipped snapshot import to keep the target baseline untouched.");
                Messages.Message("MLQ.SnapshotAutoFallbackCanceled".Translate().ToString(), MessageTypeDefOf.RejectInput, false);
                return;
            }
            if (!PolicyRegenerator.TryGetNewGameSnapshotInfo(out PolicySnapshotInfo info))
            {
                Messages.Message("MLQ.SnapshotImportFailed".Translate(), MessageTypeDefOf.RejectInput, false);
                return;
            }
            string currentScenario = Current.Game?.Scenario?.name ?? string.Empty;
            if (!ScenarioNamesMatch(info.ScenarioName, currentScenario))
            {
                Log.Warning("[MoonLightQoL] Auto-capture snapshot scenario '"
                    + FormatScenarioName(info.ScenarioName)
                    + "' differs from target save scenario '"
                    + FormatScenarioName(currentScenario)
                    + "'; skipped import to keep the target baseline untouched.");
                Messages.Message("MLQ.SnapshotAutoMismatchCanceled".Translate(
                    FormatScenarioName(info.ScenarioName),
                    FormatScenarioName(currentScenario)).ToString(), MessageTypeDefOf.RejectInput, false);
                return;
            }
            ApplySnapshotAndNotify(true);
        }

        public static bool ApplyCachedSnapshot(out PolicySnapshotMergeResult result, out string error)
        {
            result = null;
            error = null;
            if (!PolicyRegenerator.MergeNewGameSnapshot(out result, out _))
            {
                error = "MLQ.SnapshotImportFailed".Translate();
                return false;
            }
            return true;
        }

        private static void ApplySnapshotAndNotify(bool showMessage)
        {
            if (!ApplyCachedSnapshot(out PolicySnapshotMergeResult result, out string error))
            {
                if (showMessage)
                {
                    Messages.Message(error, MessageTypeDefOf.RejectInput, false);
                }
                return;
            }
            if (result.AddedCount > 0)
            {
                Log.Message("[MoonLightQoL] Merged new-game policy snapshot: added " + result.AddedCount
                    + ", skipped " + result.SkippedCount + " existing policies");
                if (showMessage)
                {
                    Messages.Message("MLQ.SnapshotApplied".Translate(result.AddedCount, result.SkippedCount), MessageTypeDefOf.PositiveEvent, false);
                }
            }
            else
            {
                Log.Message("[MoonLightQoL] New-game policy snapshot has no differences; baseline unchanged (" + result.SnapshotTotal + " policies)");
                if (showMessage)
                {
                    Messages.Message("MLQ.SnapshotNoDifference".Translate(result.SnapshotTotal), MessageTypeDefOf.NeutralEvent, false);
                }
            }
        }

        public static bool ScenarioNamesMatch(string a, string b)
        {
            return string.Equals((a ?? string.Empty).Trim(), (b ?? string.Empty).Trim(), StringComparison.OrdinalIgnoreCase);
        }

        public static string FormatScenarioName(string name)
        {
            return string.IsNullOrWhiteSpace(name) ? "-" : name.Trim();
        }

        private static bool HasSavedGame(string fileName)
        {
            if (string.IsNullOrEmpty(fileName))
            {
                return false;
            }
            try
            {
                return File.Exists(GenFilePaths.FilePathForSavedGame(fileName));
            }
            catch
            {
                return false;
            }
        }

        private static void Fail(string message)
        {
            bool shouldNotify = state != WorkflowState.Idle;
            Reset();
            Log.Warning("[MoonLightQoL] " + message);
            if (shouldNotify)
            {
                try
                {
                    Messages.Message("MLQ.SnapshotAutoFailed".Translate(), MessageTypeDefOf.RejectInput, false);
                }
                catch
                {
                    // ignored
                }
            }
        }

        private static void Reset()
        {
            state = WorkflowState.Idle;
            targetSaveFileName = string.Empty;
            deadlineUtc = default(DateTime);
            loadedGameReadyForSnapshot = false;
            captureGame = null;
            captureUsedFallback = false;
        }
    }
}
