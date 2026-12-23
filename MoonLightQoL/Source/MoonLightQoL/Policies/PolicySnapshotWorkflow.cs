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

        public static string LastKnownSaveFileName => lastKnownSaveFileName ?? string.Empty;

        public static bool IsIdle => state == WorkflowState.Idle;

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
            state = WorkflowState.WaitingForCapture;
            Log.Message("[MoonLightQoL] Auto new-game policy capture started; target save=" + targetSaveFileName);
            LongEventHandler.QueueLongEvent(StartQuickNewGame, "GeneratingMap", doAsynchronously: true, null);
            return true;
        }

        private static void StartQuickNewGame()
        {
            try
            {
                Scenario scenario = TryCopyCurrentScenario();
                if (Current.Game != null)
                {
                    Current.Game.Dispose();
                }
                MemoryUtility.ClearAllMapsAndWorld();
                if (scenario == null || !TryStartQuickNewGameWithScenario(scenario))
                {
                    MemoryUtility.ClearAllMapsAndWorld();
                    Root_Play.SetupForQuickTestPlay();
                }
                PageUtility.InitGameStart();
            }
            catch (Exception ex)
            {
                Fail("Failed to start quick new game for policy capture: " + ex);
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
                Log.Warning("[MoonLightQoL] Failed to copy current scenario for quick capture; falling back to Crashlanded: " + ex.Message);
                return null;
            }
        }

        private static bool TryStartQuickNewGameWithScenario(Scenario scenario)
        {
            try
            {
                StartQuickNewGameWithScenario(scenario);
                return true;
            }
            catch (Exception ex)
            {
                Log.Warning("[MoonLightQoL] Failed to start quick capture with current scenario; falling back to Crashlanded: " + ex.Message);
                return false;
            }
        }

        private static void StartQuickNewGameWithScenario(Scenario scenario)
        {
            Current.ProgramState = ProgramState.Entry;
            Game.ClearCaches();
            Current.Game = new Game();
            Current.Game.InitData = new GameInitData();
            Current.Game.Scenario = scenario;
            Find.Scenario.PreConfigure();
            Current.Game.storyteller = new Storyteller(StorytellerDefOf.Cassandra, DifficultyDefOf.Rough);
            Current.Game.World = WorldGenerator.GenerateWorld(0.3f, GenText.RandomSeedString(), OverallRainfall.Normal, OverallTemperature.Normal, OverallPopulation.Normal, LandmarkDensity.Normal);
            Find.GameInitData.ChooseRandomStartingTile();
            Find.GameInitData.mapSize = 250;
            Find.Scenario.PostIdeoChosen();
        }

        public static void NotifyNewGameCaptureFinished(bool captured)
        {
            if (state != WorkflowState.WaitingForCapture)
            {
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
            Reset();
            if (!matches)
            {
                Log.Warning("[MoonLightQoL] Auto policy capture returned to an unexpected save: " + lastKnownSaveFileName);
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
                Log.Message("[MoonLightQoL] Auto-capture snapshot scenario '"
                    + FormatScenarioName(info.ScenarioName)
                    + "' differs from target save scenario '"
                    + FormatScenarioName(currentScenario)
                    + "'; importing automatically because the capture was started from this save.");
            }
            ApplySnapshotAndNotify(true);
        }

        public static bool ApplyCachedSnapshot(out int total, out string error)
        {
            total = 0;
            error = null;
            if (!PolicyRegenerator.ImportNewGameSnapshot(out total, out _))
            {
                error = "MLQ.SnapshotImportFailed".Translate();
                return false;
            }
            MoonLightQoLGameComponent component = Current.Game?.GetComponent<MoonLightQoLGameComponent>();
            if (component != null)
            {
                PolicyRegenerator.ExportBaseline(component);
            }
            return true;
        }

        private static void ApplySnapshotAndNotify(bool showMessage)
        {
            if (!ApplyCachedSnapshot(out int total, out string error))
            {
                if (showMessage)
                {
                    Messages.Message(error, MessageTypeDefOf.RejectInput, false);
                }
                return;
            }
            Log.Message("[MoonLightQoL] Imported new-game policy snapshot: " + total + " policies");
            if (showMessage)
            {
                Messages.Message("MLQ.SnapshotApplied".Translate(total), MessageTypeDefOf.PositiveEvent, false);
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
        }
    }
}
