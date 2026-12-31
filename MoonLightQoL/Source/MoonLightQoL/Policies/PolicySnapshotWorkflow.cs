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

        private static volatile WorkflowState state = WorkflowState.Idle;
        private static volatile string targetSaveFileName = string.Empty;
        private static DateTime deadlineUtc;
        private static volatile string lastKnownSaveFileName = string.Empty;
        private static string returnableSaveCheckedName;
        private static bool returnableSaveExists;
        private static volatile bool loadedGameReadyForSnapshot;
        private static volatile Game captureGame;
        private static volatile bool captureUsedFallback;
        private static volatile int captureCompletion;
        private static volatile string workerError;
        private static volatile bool staleNewGameDetected;
        private static volatile string activeCaptureId = string.Empty;
        private static volatile bool captureIdeoDegraded;
        private static volatile string captureIdeoDegradeReason;
        private static volatile bool disposedOriginalGame;
        private static volatile bool pendingOriginalGameRecovery;
        private static volatile string pendingRecoveryTarget = string.Empty;
        private static volatile bool pendingRecoveryNotice;

        public static string LastKnownSaveFileName => lastKnownSaveFileName ?? string.Empty;

        public static string EnsureCaptureId()
        {
            string id = activeCaptureId;
            if (string.IsNullOrEmpty(id))
            {
                id = Guid.NewGuid().ToString("N");
                activeCaptureId = id;
            }
            return id;
        }

        public static bool IsIdle => state == WorkflowState.Idle && !pendingOriginalGameRecovery;

        public static bool ShouldSaveNewGameSnapshot()
        {
            return state != WorkflowState.WaitingForCapture || !captureUsedFallback;
        }

        public static void NotifyNewGameStarted()
        {
            lastKnownSaveFileName = string.Empty;
            returnableSaveCheckedName = null;
            if (state != WorkflowState.WaitingForCapture)
            {
                activeCaptureId = string.Empty;
                captureIdeoDegraded = false;
                captureIdeoDegradeReason = null;
            }
            if (state == WorkflowState.WaitingForCapture
                && (captureGame == null || !ReferenceEquals(Current.Game, captureGame)))
            {
                staleNewGameDetected = true;
            }
        }

        public static void NotifyMainMenu()
        {
            if (state != WorkflowState.Idle || pendingOriginalGameRecovery)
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
            returnableSaveCheckedName = null;
            if (!HasReturnableSave())
            {
                return false;
            }
            targetSaveFileName = lastKnownSaveFileName;
            deadlineUtc = DateTime.UtcNow.AddSeconds(CaptureTimeoutSeconds);
            captureGame = null;
            captureUsedFallback = false;
            loadedGameReadyForSnapshot = false;
            captureCompletion = 0;
            workerError = null;
            staleNewGameDetected = false;
            activeCaptureId = Guid.NewGuid().ToString("N");
            captureIdeoDegraded = false;
            captureIdeoDegradeReason = null;
            disposedOriginalGame = false;
            pendingOriginalGameRecovery = false;
            pendingRecoveryTarget = string.Empty;
            pendingRecoveryNotice = false;
            state = WorkflowState.WaitingForCapture;
            Log.Message("[MoonLightQoL] Auto new-game policy capture started; target save=" + targetSaveFileName);
            // 同步长事件在主线程执行（LongEventsUpdate），避免在 OnGUI 中销毁旧游戏或从后台线程调用 Unity API。
            LongEventHandler.QueueLongEvent(StartQuickNewGame, "GeneratingMap", doAsynchronously: false, null);
            return true;
        }

        private static void StartQuickNewGame()
        {
            if (state != WorkflowState.WaitingForCapture)
            {
                return;
            }
            string ideoTempPath = null;
            try
            {
                Scenario scenario = TryCopyCurrentScenario();
                if (scenario == null)
                {
                    workerError = "Failed to copy current scenario for policy capture; staying in current game.";
                    return;
                }
                ideoTempPath = TryExportPlayerIdeo(out bool classicMode, out bool ideoNeeded, out bool ideoExportFailed);
                if (ideoNeeded && ideoExportFailed)
                {
                    MarkIdeoDegraded("failed to export the target save primary ideoligion");
                }
                try
                {
                    if (Current.Game != null)
                    {
                        disposedOriginalGame = true;
                        Current.Game.Dispose();
                    }
                }
                catch (Exception ex)
                {
                    workerError = "Failed to dispose current game for policy capture: " + ex;
                    return;
                }
                MemoryUtility.ClearAllMapsAndWorld();
                captureUsedFallback = false;
                if (!TryStartQuickNewGameWithScenario(scenario, ideoTempPath, classicMode, ideoNeeded, out bool ideoApplyFailed))
                {
                    captureUsedFallback = true;
                    MemoryUtility.ClearAllMapsAndWorld();
                    Root_Play.SetupForQuickTestPlay();
                    if (ideoNeeded)
                    {
                        MarkIdeoDegraded("quick capture fell back to Crashlanded scenario; target ideoligion was not applied");
                    }
                }
                else if (ideoNeeded && ideoApplyFailed)
                {
                    MarkIdeoDegraded("failed to apply the target save primary ideoligion to the quick capture game");
                }
                captureGame = Current.Game;
                PageUtility.InitGameStart();
            }
            catch (Exception ex)
            {
                workerError = "Failed to start quick new game for policy capture: " + ex;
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

        private static string TryExportPlayerIdeo(out bool classicMode, out bool needed, out bool failed)
        {
            classicMode = ModsConfig.IdeologyActive && (Find.IdeoManager?.classicMode ?? false);
            needed = false;
            failed = false;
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
                needed = true;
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
                failed = true;
                Log.Warning("[MoonLightQoL] Failed to export target save ideoligion for quick capture; continuing with generated ideoligion.");
                return null;
            }
            catch (Exception ex)
            {
                TryDeleteTempFile(path);
                failed = true;
                Log.Warning("[MoonLightQoL] Failed to export target save ideoligion for quick capture: " + ex.Message);
                return null;
            }
        }

        private static bool TryStartQuickNewGameWithScenario(Scenario scenario, string ideoPath, bool classicMode, bool ideoNeeded, out bool ideoApplyFailed)
        {
            ideoApplyFailed = false;
            try
            {
                StartQuickNewGameWithScenario(scenario, ideoPath, classicMode, ideoNeeded, out ideoApplyFailed);
                return true;
            }
            catch (Exception ex)
            {
                Log.Warning("[MoonLightQoL] Failed to start quick capture with current scenario; falling back to Crashlanded: " + ex.Message);
                return false;
            }
        }

        private static void StartQuickNewGameWithScenario(Scenario scenario, string ideoPath, bool classicMode, bool ideoNeeded, out bool ideoApplyFailed)
        {
            Current.ProgramState = ProgramState.Entry;
            Game.ClearCaches();
            Current.Game = new Game();
            captureGame = Current.Game;
            Current.Game.InitData = new GameInitData();
            Current.Game.Scenario = scenario;
            Find.Scenario.PreConfigure();
            Current.Game.storyteller = new Storyteller(StorytellerDefOf.Cassandra, DifficultyDefOf.Rough);
            Current.Game.World = WorldGenerator.GenerateWorld(0.3f, GenText.RandomSeedString(), OverallRainfall.Normal, OverallTemperature.Normal, OverallPopulation.Normal, LandmarkDensity.Normal);
            TryApplyCapturedIdeo(ideoPath, classicMode, ideoNeeded, out ideoApplyFailed);
            if (!Find.GameInitData.startingTile.Valid)
            {
                Find.GameInitData.ChooseRandomStartingTile();
            }
            Find.GameInitData.mapSize = 250;
            Find.Scenario.PostIdeoChosen();
        }

        private static bool TryApplyCapturedIdeo(string ideoPath, bool classicMode, bool ideoNeeded, out bool failed)
        {
            failed = false;
            if (!ModsConfig.IdeologyActive)
            {
                return false;
            }
            try
            {
                IdeoManager ideoManager = Find.IdeoManager;
                if (ideoManager == null)
                {
                    failed = ideoNeeded;
                    return false;
                }
                ideoManager.classicMode = classicMode;
                if (string.IsNullOrEmpty(ideoPath))
                {
                    if (ideoNeeded)
                    {
                        Log.Warning("[MoonLightQoL] Target save ideoligion path is missing; quick capture continues with generated ideoligion.");
                    }
                    failed = ideoNeeded;
                    return false;
                }
                if (!GameDataSaveLoader.TryLoadIdeo(ideoPath, out Ideo loadedIdeo) || loadedIdeo == null)
                {
                    Log.Warning("[MoonLightQoL] Failed to load target save ideoligion for quick capture; continuing with generated ideoligion.");
                    failed = ideoNeeded;
                    return false;
                }
                loadedIdeo = IdeoGenerator.InitLoadedIdeo(loadedIdeo);
                Faction playerFaction = Find.GameInitData?.playerFaction ?? Faction.OfPlayerSilentFail;
                if (playerFaction?.ideos == null)
                {
                    Log.Warning("[MoonLightQoL] Target save ideoligion could not be applied because the quick game has no player ideoligion tracker.");
                    failed = ideoNeeded;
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
                failed = ideoNeeded;
                return false;
            }
        }

        private static void MarkIdeoDegraded(string reason)
        {
            captureIdeoDegraded = true;
            captureIdeoDegradeReason = reason;
            Log.Warning("[MoonLightQoL] Auto policy capture ideoligion fallback: " + reason);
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

        public static void NotifyNewGameCaptureFinished(bool captured, string error = null)
        {
            if (state != WorkflowState.WaitingForCapture)
            {
                return;
            }
            if (!captured && !string.IsNullOrEmpty(error))
            {
                workerError = "New-game policy capture failed: " + error;
            }
            // 新游戏初始化在异步长事件线程执行；这里只记录结果，状态迁移由主线程 Tick 处理。
            captureCompletion = captured ? 1 : -1;
        }

        public static void NotifyNewGameInitFailed(Exception ex)
        {
            if (state == WorkflowState.WaitingForCapture)
            {
                workerError = "New-game initialization failed during auto policy capture: " + (ex?.Message ?? "unknown error");
            }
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
                    workerError = "Loaded an unexpected save during auto policy capture: " + fileName;
                }
                return;
            }
            if (state != WorkflowState.Idle)
            {
                workerError = "Loaded another save during auto policy capture; canceling.";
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

        public static void OnRootUpdate()
        {
            PolicyRegenerator.ProcessPendingNewGameCaptureOnMainThread();
            Tick();
        }

        public static void Tick()
        {
            if (pendingOriginalGameRecovery)
            {
                if (!LongEventHandler.AnyEventNowOrWaiting && Scribe.mode == LoadSaveMode.Inactive)
                {
                    pendingOriginalGameRecovery = false;
                    string target = pendingRecoveryTarget;
                    pendingRecoveryTarget = string.Empty;
                    RecoverOriginalGame(target);
                }
                return;
            }
            if (pendingRecoveryNotice && !LongEventHandler.AnyEventNowOrWaiting && Scribe.mode == LoadSaveMode.Inactive)
            {
                try
                {
                    if (Find.WindowStack != null)
                    {
                        pendingRecoveryNotice = false;
                        Messages.Message("MLQ.SnapshotAutoFailed".Translate(), MessageTypeDefOf.RejectInput, false);
                    }
                }
                catch
                {
                    // ignored
                }
            }
            if (state == WorkflowState.Idle)
            {
                return;
            }
            string error = workerError;
            if (!string.IsNullOrEmpty(error))
            {
                workerError = null;
                Fail(error);
                return;
            }
            if (state == WorkflowState.WaitingForCapture)
            {
                if (staleNewGameDetected)
                {
                    staleNewGameDetected = false;
                    Fail("Canceled stale auto policy capture because a different new game started.");
                    return;
                }
                int completion = captureCompletion;
                if (completion != 0)
                {
                    captureCompletion = 0;
                    if (completion < 0)
                    {
                        Fail("New-game policy capture produced no baseline; staying in the new game.");
                        return;
                    }
                    if (captureGame == null || !ReferenceEquals(Current.Game, captureGame))
                    {
                        Fail("Ignored policy capture completion from an unexpected game; resetting workflow.");
                        return;
                    }
                    state = WorkflowState.WaitingForReturnLoad;
                    deadlineUtc = DateTime.UtcNow.AddSeconds(CaptureTimeoutSeconds);
                    return;
                }
                if (DateTime.UtcNow >= deadlineUtc)
                {
                    Fail("Timed out waiting for new-game policy capture; staying in the new game.");
                }
                return;
            }
            if (state == WorkflowState.WaitingForReturnLoad)
            {
                if (LongEventHandler.AnyEventNowOrWaiting)
                {
                    return;
                }
                if (!HasSavedGame(targetSaveFileName))
                {
                    Fail("Target save is missing before returning: " + targetSaveFileName);
                    return;
                }
                string fileName = targetSaveFileName;
                state = WorkflowState.WaitingForApply;
                deadlineUtc = DateTime.UtcNow.AddSeconds(ReturnTimeoutSeconds);
                try
                {
                    // Tick 运行在 Root.Update Postfix（主线程、Game.UpdatePlay 之外）；
                    // LoadGame 会同步 Dispose 旧游戏并入队读档长事件，随后 Root_Play.Update 因长事件立即返回。
                    GameDataSaveLoader.LoadGame(fileName);
                }
                catch (Exception ex)
                {
                    Fail("Failed to load target save after policy capture: " + ex);
                    return;
                }
                return;
            }
            if (state == WorkflowState.WaitingForApply)
            {
                if (loadedGameReadyForSnapshot)
                {
                    if (LongEventHandler.AnyEventNowOrWaiting || Scribe.mode != LoadSaveMode.Inactive)
                    {
                        return;
                    }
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

        private static void RecoverOriginalGame(string targetSave)
        {
            if (!string.IsNullOrEmpty(targetSave) && HasSavedGame(targetSave))
            {
                try
                {
                    GameDataSaveLoader.LoadGame(targetSave);
                    return;
                }
                catch (Exception ex)
                {
                    Log.Warning("[MoonLightQoL] Failed to reload original save during capture recovery: " + ex.Message);
                }
            }
            try
            {
                GenScene.GoToMainMenu();
            }
            catch (Exception ex)
            {
                Log.Warning("[MoonLightQoL] Failed to return to main menu during capture recovery: " + ex.Message);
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
            string expectedCaptureId = activeCaptureId;
            bool ideoDegraded = captureIdeoDegraded;
            string ideoDegradeReason = captureIdeoDegradeReason;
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
            if (!string.IsNullOrEmpty(expectedCaptureId)
                && !string.Equals(expectedCaptureId, info.CaptureId ?? string.Empty, StringComparison.Ordinal))
            {
                Log.Warning("[MoonLightQoL] Auto-capture snapshot captureId mismatch (expected "
                    + expectedCaptureId + ", file has " + (info.CaptureId ?? string.Empty)
                    + "); refusing to import a historical snapshot.");
                Messages.Message("MLQ.SnapshotAutoStaleCapture".Translate(), MessageTypeDefOf.RejectInput, false);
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
            bool applied = ApplySnapshotAndNotify(true);
            if (applied && ideoDegraded)
            {
                Log.Warning("[MoonLightQoL] Auto policy capture completed with ideoligion fallback: " + (ideoDegradeReason ?? "unknown reason"));
                Messages.Message("MLQ.SnapshotAutoIdeoDegraded".Translate(), MessageTypeDefOf.RejectInput, false);
            }
        }

        public static bool ApplyCachedSnapshot(out PolicySnapshotMergeResult result, out string error, string expectedCaptureId = null)
        {
            result = null;
            error = null;
            if (!PolicyRegenerator.MergeNewGameSnapshot(out result, out _, expectedCaptureId))
            {
                error = "MLQ.SnapshotImportFailed".Translate();
                return false;
            }
            return true;
        }

        private static bool ApplySnapshotAndNotify(bool showMessage)
        {
            if (!ApplyCachedSnapshot(out PolicySnapshotMergeResult result, out string error))
            {
                if (showMessage)
                {
                    Messages.Message(error, MessageTypeDefOf.RejectInput, false);
                }
                return false;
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
            return true;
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
            bool needRecovery = disposedOriginalGame;
            string recoveryTarget = targetSaveFileName;
            Reset();
            Log.Warning("[MoonLightQoL] " + message);
            if (needRecovery)
            {
                pendingRecoveryNotice = shouldNotify;
                if (LongEventHandler.AnyEventNowOrWaiting || Scribe.mode != LoadSaveMode.Inactive)
                {
                    pendingOriginalGameRecovery = true;
                    pendingRecoveryTarget = recoveryTarget ?? string.Empty;
                }
                else
                {
                    RecoverOriginalGame(recoveryTarget);
                }
                return;
            }
            if (shouldNotify)
            {
                try
                {
                    if (Find.WindowStack != null)
                    {
                        Messages.Message("MLQ.SnapshotAutoFailed".Translate(), MessageTypeDefOf.RejectInput, false);
                    }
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
            captureCompletion = 0;
            workerError = null;
            staleNewGameDetected = false;
            activeCaptureId = string.Empty;
            captureIdeoDegraded = false;
            captureIdeoDegradeReason = null;
            disposedOriginalGame = false;
            pendingOriginalGameRecovery = false;
            pendingRecoveryTarget = string.Empty;
            pendingRecoveryNotice = false;
        }
    }
}
