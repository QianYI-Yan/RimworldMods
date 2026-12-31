using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Security.Cryptography;
using System.Text;
using RimWorld;
using Verse;

namespace MoonLightQoL.Policies
{
    public sealed class PolicySnapshotInfo
    {
        public string ScenarioName;
        public string CapturedAtUtc;
        public string CaptureId;
        public int TotalCount;
    }

    public sealed class PolicySnapshotMergeResult
    {
        public int SnapshotTotal;
        public int AddedCount;
        public int SkippedCount;
        public readonly Dictionary<PolicyCategory, int> AddedByCategory = new Dictionary<PolicyCategory, int>();
        public readonly Dictionary<PolicyCategory, int> SkippedByCategory = new Dictionary<PolicyCategory, int>();

        public PolicySnapshotMergeResult()
        {
            foreach (PolicyCategory category in PolicyRegenerator.OrderedCategories)
            {
                AddedByCategory[category] = 0;
                SkippedByCategory[category] = 0;
            }
        }
    }

    public sealed class PolicyNewGameSnapshot : IExposable
    {
        public int formatVersion = 1;
        public string environmentHash;
        public string scenarioName;
        public string capturedAtUtc;
        public string captureId;
        public string gameVersion;
        public string language;
        public List<ApparelPolicy> outfits = new List<ApparelPolicy>();
        public List<FoodPolicy> foods = new List<FoodPolicy>();
        public List<DrugPolicy> drugs = new List<DrugPolicy>();
        public List<ReadingPolicy> readings = new List<ReadingPolicy>();
        public List<string> outfitSources = new List<string>();
        public List<string> foodSources = new List<string>();
        public List<string> drugSources = new List<string>();
        public List<string> readingSources = new List<string>();

        public void ExposeData()
        {
            Scribe_Values.Look(ref formatVersion, "formatVersion", 1);
            Scribe_Values.Look(ref environmentHash, "environmentHash");
            Scribe_Values.Look(ref scenarioName, "scenarioName");
            Scribe_Values.Look(ref capturedAtUtc, "capturedAtUtc");
            Scribe_Values.Look(ref captureId, "captureId");
            Scribe_Values.Look(ref gameVersion, "gameVersion");
            Scribe_Values.Look(ref language, "language");
            Scribe_Collections.Look(ref outfits, "outfits", LookMode.Deep);
            Scribe_Collections.Look(ref foods, "foods", LookMode.Deep);
            Scribe_Collections.Look(ref drugs, "drugs", LookMode.Deep);
            Scribe_Collections.Look(ref readings, "readings", LookMode.Deep);
            Scribe_Collections.Look(ref outfitSources, "outfitSources", LookMode.Value);
            Scribe_Collections.Look(ref foodSources, "foodSources", LookMode.Value);
            Scribe_Collections.Look(ref drugSources, "drugSources", LookMode.Value);
            Scribe_Collections.Look(ref readingSources, "readingSources", LookMode.Value);
        }
    }

    public static partial class PolicyRegenerator
    {
        private static readonly Dictionary<Type, List<MemberInfo>> componentMemberCache = new Dictionary<Type, List<MemberInfo>>();
        private static readonly List<MemberInfo> EmptyMembers = new List<MemberInfo>();

        private static readonly Dictionary<PolicyCategory, List<PolicyTemplateSource>> baselineTemplates =
            new Dictionary<PolicyCategory, List<PolicyTemplateSource>>();
        private static readonly Dictionary<PolicyCategory, List<PolicyTemplateSource>> legacyFreshTemplates =
            new Dictionary<PolicyCategory, List<PolicyTemplateSource>>();
        private static readonly Dictionary<PolicyCategory, string> legacyFreshErrors =
            new Dictionary<PolicyCategory, string>();
        private static readonly Dictionary<Policy, string> captureOriginSources = new Dictionary<Policy, string>();

        private static Game legacyCacheGame;
        private static HashSet<Policy> capturePreExistingRefs = new HashSet<Policy>();
        private static volatile bool policyCaptureActive;
        private static bool hasPolicyBaseline;
        private static bool baselineFromImportedSnapshot;
        private static bool baselineOriginLegacy;
        private static readonly object captureLock = new object();
        private static long captureGeneration;
        private static System.WeakReference<Game> captureTargetGame;
        private static System.WeakReference<Game> pendingCaptureGame;
        private static long pendingCaptureGeneration;
        private static Dictionary<PolicyCategory, List<PolicyTemplateSource>> pendingCapturedBaseline;
        private static bool pendingCaptureReady;
        private static bool pendingCaptureHasBaseline;
        private static string pendingCaptureError;

        private sealed class ReferenceComparer : IEqualityComparer<object>
        {
            public static readonly ReferenceComparer Instance = new ReferenceComparer();

            public new bool Equals(object x, object y)
            {
                return ReferenceEquals(x, y);
            }

            public int GetHashCode(object obj)
            {
                return RuntimeHelpers.GetHashCode(obj);
            }
        }

        public static bool IsCapturingNewGameDefaults => policyCaptureActive;

        public static void ClearBaselineState()
        {
            policyCaptureActive = false;
            hasPolicyBaseline = false;
            baselineFromImportedSnapshot = false;
            baselineOriginLegacy = false;
            baselineTemplates.Clear();
            legacyFreshTemplates.Clear();
            legacyFreshErrors.Clear();
            lock (captureLock)
            {
                captureGeneration++;
                captureTargetGame = null;
                captureOriginSources.Clear();
                capturePreExistingRefs.Clear();
                pendingCapturedBaseline = null;
                pendingCaptureGame = null;
                pendingCaptureGeneration = 0;
                pendingCaptureReady = false;
                pendingCaptureHasBaseline = false;
                pendingCaptureError = null;
            }
            legacyCacheGame = null;
        }

        public static void BeginNewGameCapture()
        {
            Game game = Current.Game;
            HashSet<Policy> preExisting = new HashSet<Policy>();
            if (game != null)
            {
                foreach (PolicyCategory category in OrderedCategories)
                {
                    List<Policy> live = GetLivePolicies(category);
                    for (int i = 0; i < live.Count; i++)
                    {
                        if (live[i] != null)
                        {
                            preExisting.Add(live[i]);
                        }
                    }
                }
            }
            // 不在异步长事件线程清空主线程正在读取的 baselineTemplates / legacyFreshTemplates。
            lock (captureLock)
            {
                captureGeneration++;
                captureTargetGame = game != null ? new System.WeakReference<Game>(game) : null;
                captureOriginSources.Clear();
                capturePreExistingRefs.Clear();
                foreach (Policy p in preExisting)
                {
                    capturePreExistingRefs.Add(p);
                }
                pendingCapturedBaseline = null;
                pendingCaptureGame = null;
                pendingCaptureGeneration = 0;
                pendingCaptureReady = false;
                pendingCaptureHasBaseline = false;
                pendingCaptureError = null;
                policyCaptureActive = true;
            }
        }

        public static void NotifyPolicyCreated(Policy policy)
        {
            if (!policyCaptureActive || policy == null)
            {
                return;
            }
            lock (captureLock)
            {
                if (!policyCaptureActive || captureOriginSources.ContainsKey(policy))
                {
                    return;
                }
                captureOriginSources[policy] = ResolveCallStackModSource() ?? string.Empty;
            }
        }

        public static void AbortNewGameCapture()
        {
            lock (captureLock)
            {
                captureGeneration++;
                policyCaptureActive = false;
                captureTargetGame = null;
                captureOriginSources.Clear();
                capturePreExistingRefs.Clear();
                pendingCapturedBaseline = null;
                pendingCaptureGame = null;
                pendingCaptureGeneration = 0;
                pendingCaptureReady = false;
                pendingCaptureHasBaseline = false;
                pendingCaptureError = null;
            }
        }

        public static void CompleteNewGameCapture()
        {
            if (!policyCaptureActive)
            {
                return;
            }
            long gen;
            System.WeakReference<Game> targetGameRef;
            Dictionary<Policy, string> originSnapshot;
            HashSet<Policy> preExistingSnapshot;
            lock (captureLock)
            {
                if (!policyCaptureActive)
                {
                    return;
                }
                policyCaptureActive = false;
                gen = captureGeneration;
                targetGameRef = captureTargetGame;
                originSnapshot = new Dictionary<Policy, string>(captureOriginSources);
                preExistingSnapshot = new HashSet<Policy>(capturePreExistingRefs);
                captureOriginSources.Clear();
                capturePreExistingRefs.Clear();
            }
            Dictionary<PolicyCategory, List<PolicyTemplateSource>> captured = null;
            bool capturedHasBaseline = false;
            string captureError = null;
            try
            {
                captured = new Dictionary<PolicyCategory, List<PolicyTemplateSource>>();
                List<CustomPolicyDefInfo> customDefs = CollectCustomPolicyDefs();
                int total = 0;
                foreach (PolicyCategory category in OrderedCategories)
                {
                    List<PolicyTemplateSource> entries = new List<PolicyTemplateSource>();
                    List<Policy> live = GetLivePolicies(category);
                    for (int i = 0; i < live.Count; i++)
                    {
                        Policy policy = live[i];
                        if (policy == null)
                        {
                            continue;
                        }
                        bool isNew = !preExistingSnapshot.Contains(policy);
                        string originSource = null;
                        if (isNew)
                        {
                            originSnapshot.TryGetValue(policy, out originSource);
                        }
                        string source = ResolveBaselineSource(category, policy, isNew, originSource, customDefs);
                        Policy copy = TryCloneTemplate(category, policy);
                        if (copy == null)
                        {
                            continue;
                        }
                        entries.Add(new PolicyTemplateSource
                        {
                            Template = copy,
                            SourceLabel = string.IsNullOrEmpty(source) ? "MLQ.SourceUnknown".Translate() : source,
                            Origin = PolicyOrigin.SaveBaseline
                        });
                        total++;
                    }
                    captured[category] = entries;
                }
                capturedHasBaseline = total > 0;
            }
            catch (Exception ex)
            {
                captureError = ex.Message;
                captured = null;
                capturedHasBaseline = false;
            }
            // 异步长事件线程只提交结果；baselineTemplates 替换与 Scribe 快照保存统一延后到主线程 Root.Update。
            lock (captureLock)
            {
                if (gen != captureGeneration)
                {
                    return;
                }
                pendingCapturedBaseline = captured;
                pendingCaptureGame = targetGameRef;
                pendingCaptureGeneration = gen;
                pendingCaptureHasBaseline = capturedHasBaseline;
                pendingCaptureError = captureError;
                pendingCaptureReady = true;
            }
        }

        public static void ProcessPendingNewGameCaptureOnMainThread()
        {
            if (LongEventHandler.AnyEventNowOrWaiting || Scribe.mode != LoadSaveMode.Inactive)
            {
                return;
            }
            Dictionary<PolicyCategory, List<PolicyTemplateSource>> captured;
            System.WeakReference<Game> targetGameRef;
            long capturedGen;
            bool hasBaseline;
            string error;
            lock (captureLock)
            {
                if (!pendingCaptureReady)
                {
                    return;
                }
                captured = pendingCapturedBaseline;
                targetGameRef = pendingCaptureGame;
                capturedGen = pendingCaptureGeneration;
                hasBaseline = pendingCaptureHasBaseline;
                error = pendingCaptureError;
                pendingCapturedBaseline = null;
                pendingCaptureGame = null;
                pendingCaptureGeneration = 0;
                pendingCaptureHasBaseline = false;
                pendingCaptureError = null;
                pendingCaptureReady = false;
                if (capturedGen != captureGeneration)
                {
                    return;
                }
            }
            if (targetGameRef != null)
            {
                if (!targetGameRef.TryGetTarget(out Game targetGame)
                    || Current.Game == null
                    || !ReferenceEquals(Current.Game, targetGame))
                {
                    Log.Warning("[MoonLightQoL] Discarded stale new-game policy capture because Current.Game changed.");
                    PolicySnapshotWorkflow.NotifyNewGameCaptureFinished(false, "stale capture discarded");
                    return;
                }
            }
            if (!string.IsNullOrEmpty(error))
            {
                Log.Warning("[MoonLightQoL] Failed to capture new-game policy baseline; keeping existing data untouched: " + error);
                PolicySnapshotWorkflow.NotifyNewGameCaptureFinished(false, error);
                return;
            }
            if (!hasBaseline || captured == null)
            {
                Log.Warning("[MoonLightQoL] New-game policy capture produced an empty baseline; keeping existing data untouched.");
                PolicySnapshotWorkflow.NotifyNewGameCaptureFinished(false, null);
                return;
            }
            bool oldFromImported = baselineFromImportedSnapshot;
            bool oldOriginLegacy = baselineOriginLegacy;
            bool oldHasBaseline = hasPolicyBaseline;
            Dictionary<PolicyCategory, List<PolicyTemplateSource>> oldTemplates =
                new Dictionary<PolicyCategory, List<PolicyTemplateSource>>(baselineTemplates);
            baselineFromImportedSnapshot = false;
            baselineOriginLegacy = false;
            baselineTemplates.Clear();
            foreach (KeyValuePair<PolicyCategory, List<PolicyTemplateSource>> pair in captured)
            {
                baselineTemplates[pair.Key] = pair.Value;
            }
            hasPolicyBaseline = true;
            bool snapshotSaved = true;
            string snapshotError = null;
            if (hasPolicyBaseline && PolicySnapshotWorkflow.ShouldSaveNewGameSnapshot())
            {
                snapshotSaved = SaveNewGameSnapshot(PolicySnapshotWorkflow.EnsureCaptureId(), out snapshotError);
                if (!snapshotSaved)
                {
                    baselineTemplates.Clear();
                    foreach (KeyValuePair<PolicyCategory, List<PolicyTemplateSource>> pair in oldTemplates)
                    {
                        baselineTemplates[pair.Key] = pair.Value;
                    }
                    baselineFromImportedSnapshot = oldFromImported;
                    baselineOriginLegacy = oldOriginLegacy;
                    hasPolicyBaseline = oldHasBaseline;
                    Log.Warning("[MoonLightQoL] New-game policy snapshot capture failed; rolled back in-memory baseline: " + snapshotError);
                }
            }
            PolicySnapshotWorkflow.NotifyNewGameCaptureFinished(hasPolicyBaseline && snapshotSaved, snapshotError);
        }

        private static string ResolveBaselineSource(
            PolicyCategory category,
            Policy policy,
            bool isNew,
            string originSource,
            List<CustomPolicyDefInfo> customDefs)
        {
            string unknown = "MLQ.SourceUnknown".Translate();
            if (isNew)
            {
                if (category == PolicyCategory.Drug && policy is DrugPolicy drugPolicy)
                {
                    string defSource = ResolveDefSource(drugPolicy.sourceDef);
                    if (!string.IsNullOrEmpty(defSource))
                    {
                        return defSource;
                    }
                }
                string customSource = ResolveCustomPolicyDefSource(policy, customDefs);
                if (!string.IsNullOrEmpty(customSource))
                {
                    return customSource;
                }
                if (!string.IsNullOrEmpty(originSource))
                {
                    return originSource;
                }
                string direct = ResolveSourceLabel(category, policy);
                return IsUnknownSource(direct, unknown) ? unknown : direct;
            }
            string resolved = ResolveSourceLabel(category, policy);
            if (!IsUnknownSource(resolved, unknown))
            {
                return resolved;
            }
            string customSourceExisting = ResolveCustomPolicyDefSource(policy, customDefs);
            if (!string.IsNullOrEmpty(customSourceExisting))
            {
                return customSourceExisting;
            }
            if (!string.IsNullOrEmpty(originSource))
            {
                return originSource;
            }
            return unknown;
        }

        private static string ResolveCustomPolicyDefSource(Policy policy, List<CustomPolicyDefInfo> customDefs)
        {
            if (policy == null || customDefs == null || customDefs.Count == 0)
            {
                return null;
            }
            string label = NormalizeSourceLabel(policy).Trim();
            if (string.IsNullOrEmpty(label))
            {
                return null;
            }
            for (int i = 0; i < customDefs.Count; i++)
            {
                CustomPolicyDefInfo defInfo = customDefs[i];
                if (defInfo != null && !string.IsNullOrEmpty(defInfo.SourceLabel)
                    && string.Equals(label, defInfo.Label, StringComparison.OrdinalIgnoreCase))
                {
                    return defInfo.SourceLabel;
                }
            }
            return null;
        }

        private static bool IsUnknownSource(string source, string unknown)
        {
            return string.IsNullOrEmpty(source) || string.Equals(source, unknown, StringComparison.Ordinal);
        }

        private static string ResolveCallStackModSource()
        {
            try
            {
                StackTrace trace = new StackTrace(false);
                StackFrame[] frames = trace.GetFrames();
                if (frames == null)
                {
                    return null;
                }
                Assembly ownAssembly = typeof(PolicyRegenerator).Assembly;
                for (int i = 0; i < frames.Length; i++)
                {
                    MethodBase method = frames[i]?.GetMethod();
                    Type declaringType = method?.DeclaringType;
                    Assembly assembly = declaringType?.Assembly;
                    if (assembly == null || assembly == ownAssembly)
                    {
                        continue;
                    }
                    string assemblyName = assembly.GetName()?.Name ?? string.Empty;
                    if (assemblyName == "Assembly-CSharp"
                        || assemblyName.StartsWith("0Harmony", StringComparison.OrdinalIgnoreCase)
                        || assemblyName.StartsWith("HarmonyLib", StringComparison.OrdinalIgnoreCase)
                        || assemblyName.StartsWith("System", StringComparison.Ordinal)
                        || assemblyName.StartsWith("Unity", StringComparison.Ordinal)
                        || assemblyName == "mscorlib"
                        || assemblyName == "netstandard")
                    {
                        continue;
                    }
                    string source = ResolveAssemblySource(assembly);
                    if (!string.IsNullOrEmpty(source))
                    {
                        return source;
                    }
                }
            }
            catch
            {
                // Stack inspection is best-effort; source resolution falls back to def/component/patched-source rules.
            }
            return null;
        }

        public static void ExportBaseline(MoonLightQoLGameComponent component)
        {
            if (component == null)
            {
                return;
            }
            if (!hasPolicyBaseline)
            {
                ClearComponentBaseline(component);
                component.baselineFromImportedSnapshot = false;
                component.baselineOriginKind = 0;
                return;
            }
            int nextExportId = -1;
            // 先在临时列表构建全部四类模板并核对三表数量一致；任一条克隆失败都保留原有完整基线，绝不写出残缺数据。
            if (!TryBuildBaselineCategory(PolicyCategory.Apparel, out List<ApparelPolicy> outfits, out List<string> outfitSources, out List<int> outfitOriginKinds, ref nextExportId, out string error)
                || !TryBuildBaselineCategory(PolicyCategory.Food, out List<FoodPolicy> foods, out List<string> foodSources, out List<int> foodOriginKinds, ref nextExportId, out error)
                || !TryBuildBaselineCategory(PolicyCategory.Drug, out List<DrugPolicy> drugs, out List<string> drugSources, out List<int> drugOriginKinds, ref nextExportId, out error)
                || !TryBuildBaselineCategory(PolicyCategory.Reading, out List<ReadingPolicy> readings, out List<string> readingSources, out List<int> readingOriginKinds, ref nextExportId, out error))
            {
                Log.Warning("[MoonLightQoL] Failed to export policy baseline; keeping existing baseline data untouched: " + error);
                return;
            }
            ReplaceList(component.baselineOutfits, outfits);
            ReplaceList(component.baselineFoods, foods);
            ReplaceList(component.baselineDrugs, drugs);
            ReplaceList(component.baselineReadings, readings);
            ReplaceList(component.baselineOutfitSources, outfitSources);
            ReplaceList(component.baselineFoodSources, foodSources);
            ReplaceList(component.baselineDrugSources, drugSources);
            ReplaceList(component.baselineReadingSources, readingSources);
            ReplaceList(component.baselineOutfitOriginKinds, outfitOriginKinds);
            ReplaceList(component.baselineFoodOriginKinds, foodOriginKinds);
            ReplaceList(component.baselineDrugOriginKinds, drugOriginKinds);
            ReplaceList(component.baselineReadingOriginKinds, readingOriginKinds);
            PolicyOrigin origin = PolicyOrigin.DefaultTemplate;
            bool uniformOrigin = TryGetUniformBaselineOrigin(out origin);
            component.baselineFromImportedSnapshot = uniformOrigin && origin == PolicyOrigin.ImportedSnapshot;
            component.baselineOriginKind = uniformOrigin
                ? (origin == PolicyOrigin.ImportedSnapshot ? 2 : (origin == PolicyOrigin.SaveBaseline ? 1 : 0))
                : 0;
        }

        private static void ClearComponentBaseline(MoonLightQoLGameComponent component)
        {
            component.baselineOutfits.Clear();
            component.baselineFoods.Clear();
            component.baselineDrugs.Clear();
            component.baselineReadings.Clear();
            component.baselineOutfitSources.Clear();
            component.baselineFoodSources.Clear();
            component.baselineDrugSources.Clear();
            component.baselineReadingSources.Clear();
            component.baselineOutfitOriginKinds.Clear();
            component.baselineFoodOriginKinds.Clear();
            component.baselineDrugOriginKinds.Clear();
            component.baselineReadingOriginKinds.Clear();
        }

        private static void ReplaceList<T>(List<T> target, List<T> source)
        {
            if (target == null)
            {
                return;
            }
            target.Clear();
            if (source != null)
            {
                target.AddRange(source);
            }
        }

        private static bool TryBuildBaselineCategory<T>(
            PolicyCategory category,
            out List<T> policies,
            out List<string> sources,
            out List<int> originKinds,
            ref int nextExportId,
            out string error) where T : Policy
        {
            policies = new List<T>();
            sources = new List<string>();
            originKinds = new List<int>();
            error = null;
            if (!baselineTemplates.TryGetValue(category, out List<PolicyTemplateSource> entries) || entries == null)
            {
                return true;
            }
            for (int i = 0; i < entries.Count; i++)
            {
                PolicyTemplateSource entry = entries[i];
                if (entry == null || entry.Template == null)
                {
                    continue;
                }
                Policy copyPolicy = TryCloneTemplate(category, entry.Template);
                if (!(copyPolicy is T copy))
                {
                    error = "failed to clone baseline template for category " + category + " (entry " + i + ")";
                    return false;
                }
                // 持久化副本使用唯一负 id，避免同名副本或现存方案在 Scribe 读档注册 LoadID 时冲突。
                copy.id = nextExportId--;
                policies.Add(copy);
                string sourceLabel = entry.SourceLabel;
                if (string.IsNullOrEmpty(sourceLabel))
                {
                    sourceLabel = ResolveSourceLabel(category, entry.Template);
                }
                if (string.IsNullOrEmpty(sourceLabel))
                {
                    sourceLabel = "MLQ.SourceUnknown".Translate();
                }
                sources.Add(sourceLabel);
                originKinds.Add((int)entry.Origin);
            }
            if (policies.Count != sources.Count || policies.Count != originKinds.Count)
            {
                error = "baseline export table count mismatch for category " + category;
                return false;
            }
            return true;
        }

        private static bool TryGetUniformBaselineOrigin(out PolicyOrigin origin)
        {
            origin = PolicyOrigin.DefaultTemplate;
            bool hasAny = false;
            foreach (PolicyCategory category in OrderedCategories)
            {
                if (!baselineTemplates.TryGetValue(category, out List<PolicyTemplateSource> entries) || entries == null)
                {
                    continue;
                }
                for (int i = 0; i < entries.Count; i++)
                {
                    PolicyTemplateSource entry = entries[i];
                    if (entry == null || entry.Template == null)
                    {
                        continue;
                    }
                    if (!hasAny)
                    {
                        origin = entry.Origin;
                        hasAny = true;
                    }
                    else if (entry.Origin != origin)
                    {
                        return false;
                    }
                }
            }
            return hasAny;
        }

        private static void RefreshBaselineOriginFlags()
        {
            PolicyOrigin origin = PolicyOrigin.DefaultTemplate;
            bool uniformOrigin = hasPolicyBaseline && TryGetUniformBaselineOrigin(out origin);
            baselineFromImportedSnapshot = uniformOrigin && origin == PolicyOrigin.ImportedSnapshot;
            baselineOriginLegacy = uniformOrigin && origin == PolicyOrigin.LegacyBaseline;
        }

        public static void ImportBaseline(MoonLightQoLGameComponent component)
        {
            baselineTemplates.Clear();
            hasPolicyBaseline = false;
            baselineFromImportedSnapshot = false;
            baselineOriginLegacy = false;
            if (component == null)
            {
                return;
            }
            PolicyOrigin origin;
            if (component.baselineOriginKind == 2)
            {
                origin = PolicyOrigin.ImportedSnapshot;
            }
            else if (component.baselineOriginKind == 1)
            {
                origin = PolicyOrigin.SaveBaseline;
            }
            else if (component.baselineFromImportedSnapshot)
            {
                origin = PolicyOrigin.ImportedSnapshot;
            }
            else
            {
                origin = PolicyOrigin.LegacyBaseline;
            }
            int total = 0;
            total += ImportBaselineCategory(PolicyCategory.Apparel, component.baselineOutfits, component.baselineOutfitSources, component.baselineOutfitOriginKinds, origin);
            total += ImportBaselineCategory(PolicyCategory.Food, component.baselineFoods, component.baselineFoodSources, component.baselineFoodOriginKinds, origin);
            total += ImportBaselineCategory(PolicyCategory.Drug, component.baselineDrugs, component.baselineDrugSources, component.baselineDrugOriginKinds, origin);
            total += ImportBaselineCategory(PolicyCategory.Reading, component.baselineReadings, component.baselineReadingSources, component.baselineReadingOriginKinds, origin);
            hasPolicyBaseline = total > 0 && policyCaptureActive == false;
            RefreshBaselineOriginFlags();
        }

        private static int ImportBaselineCategory(
            PolicyCategory category,
            System.Collections.IList policies,
            List<string> sources,
            List<int> originKinds,
            PolicyOrigin fallbackOrigin)
        {
            if (policies == null)
            {
                return 0;
            }
            List<PolicyTemplateSource> entries = new List<PolicyTemplateSource>();
            for (int i = 0; i < policies.Count; i++)
            {
                Policy policy = policies[i] as Policy;
                if (policy == null)
                {
                    continue;
                }
                string source = sources != null && i < sources.Count ? sources[i] : null;
                if (string.IsNullOrEmpty(source))
                {
                    source = ResolveSourceLabel(category, policy);
                }
                if (string.IsNullOrEmpty(source))
                {
                    source = "MLQ.SourceUnknown".Translate();
                }
                PolicyOrigin entryOrigin = fallbackOrigin;
                if (originKinds != null && i < originKinds.Count)
                {
                    int kind = originKinds[i];
                    if (kind >= (int)PolicyOrigin.DefaultTemplate && kind <= (int)PolicyOrigin.LegacyBaseline)
                    {
                        entryOrigin = (PolicyOrigin)kind;
                    }
                }
                entries.Add(new PolicyTemplateSource
                {
                    Template = policy,
                    SourceLabel = source,
                    Origin = entryOrigin
                });
            }
            if (entries.Count > 0)
            {
                baselineTemplates[category] = entries;
            }
            return entries.Count;
        }

        private static List<PolicyTemplateSource> GetBaselineTemplates(PolicyCategory category)
        {
            List<PolicyTemplateSource> result = new List<PolicyTemplateSource>();
            if (!hasPolicyBaseline || !baselineTemplates.TryGetValue(category, out List<PolicyTemplateSource> entries) || entries == null)
            {
                return result;
            }
            for (int i = 0; i < entries.Count; i++)
            {
                PolicyTemplateSource entry = entries[i];
                if (entry == null || entry.Template == null)
                {
                    continue;
                }
                Policy copy = TryCloneTemplate(category, entry.Template);
                if (copy == null)
                {
                    throw new InvalidOperationException("Failed to clone baseline template for " + category);
                }
                result.Add(new PolicyTemplateSource
                {
                    Template = copy,
                    SourceLabel = entry.SourceLabel,
                    Origin = entry.Origin
                });
            }
            return result;
        }

        public static bool HasPolicyBaseline()
        {
            return hasPolicyBaseline;
        }

        private const int NewGameSnapshotFormatVersion = 1;

        public static PolicyNewGameSnapshot BuildNewGameSnapshot()
        {
            string captureId = PolicySnapshotWorkflow.EnsureCaptureId();
            return BuildNewGameSnapshot(captureId, out _);
        }

        private static PolicyNewGameSnapshot BuildNewGameSnapshot(string captureId, out string error)
        {
            error = null;
            PolicyNewGameSnapshot snapshot = new PolicyNewGameSnapshot
            {
                formatVersion = NewGameSnapshotFormatVersion,
                environmentHash = ComputeNewGameSnapshotEnvironmentHash(),
                scenarioName = Current.Game?.Scenario?.name ?? string.Empty,
                capturedAtUtc = DateTime.UtcNow.ToString("o", CultureInfo.InvariantCulture),
                captureId = captureId ?? string.Empty,
                gameVersion = VersionControl.CurrentVersionStringWithRev ?? string.Empty,
                language = LanguageDatabase.activeLanguage?.folderName ?? string.Empty
            };
            int nextExportId = -1;
            if (!TryBuildBaselineCategory(PolicyCategory.Apparel, out List<ApparelPolicy> outfits, out List<string> outfitSources, out _, ref nextExportId, out error)
                || !TryBuildBaselineCategory(PolicyCategory.Food, out List<FoodPolicy> foods, out List<string> foodSources, out _, ref nextExportId, out error)
                || !TryBuildBaselineCategory(PolicyCategory.Drug, out List<DrugPolicy> drugs, out List<string> drugSources, out _, ref nextExportId, out error)
                || !TryBuildBaselineCategory(PolicyCategory.Reading, out List<ReadingPolicy> readings, out List<string> readingSources, out _, ref nextExportId, out error))
            {
                Log.Warning("[MoonLightQoL] Failed to build complete new-game policy snapshot: " + error);
                return null;
            }
            snapshot.outfits = outfits;
            snapshot.outfitSources = outfitSources;
            snapshot.foods = foods;
            snapshot.foodSources = foodSources;
            snapshot.drugs = drugs;
            snapshot.drugSources = drugSources;
            snapshot.readings = readings;
            snapshot.readingSources = readingSources;
            return snapshot;
        }

        private static bool SaveNewGameSnapshot(string captureId, out string error)
        {
            error = null;
            if (!hasPolicyBaseline)
            {
                error = "no policy baseline is available";
                return false;
            }
            if (Scribe.mode != LoadSaveMode.Inactive)
            {
                error = "Scribe is busy; snapshot capture cannot start now";
                return false;
            }
            try
            {
                PolicyNewGameSnapshot snapshot = BuildNewGameSnapshot(captureId, out error);
                if (snapshot == null)
                {
                    return false;
                }
                if (string.IsNullOrEmpty(snapshot.environmentHash))
                {
                    error = "snapshot environment hash is empty";
                    return false;
                }
                if (CountSnapshotPolicies(snapshot) <= 0)
                {
                    error = "snapshot contains no policies";
                    return false;
                }
                string path = GetNewGameSnapshotFilePath(snapshot.environmentHash);
                if (!WriteNewGameSnapshotFile(snapshot, path, out error))
                {
                    return false;
                }
                Log.Message("[MoonLightQoL] Saved new-game policy snapshot: " + path + " (capture " + captureId + ")");
                return true;
            }
            catch (Exception ex)
            {
                error = ex.Message;
                return false;
            }
        }

        public static bool TryGetNewGameSnapshotInfo(out PolicySnapshotInfo info)
        {
            return TryLoadNewGameSnapshot(out _, out info);
        }

        private sealed class SnapshotMergePlan
        {
            public PolicySnapshotMergeResult Result;
            public string Error;
            public readonly Dictionary<PolicyCategory, List<PolicyTemplateSource>> CurrentTemplates =
                new Dictionary<PolicyCategory, List<PolicyTemplateSource>>();
            public readonly Dictionary<PolicyCategory, List<PolicyTemplateSource>> AddedTemplates =
                new Dictionary<PolicyCategory, List<PolicyTemplateSource>>();
        }

        public static bool PreviewNewGameSnapshotMerge(out PolicySnapshotMergeResult result, out PolicySnapshotInfo info)
        {
            result = null;
            if (!TryLoadNewGameSnapshot(out PolicyNewGameSnapshot snapshot, out info))
            {
                return false;
            }
            if (!TryBuildSnapshotMergePlan(snapshot, out SnapshotMergePlan plan))
            {
                return false;
            }
            result = plan.Result;
            return true;
        }

        public static bool MergeNewGameSnapshot(out PolicySnapshotMergeResult result, out PolicySnapshotInfo info)
        {
            return MergeNewGameSnapshot(out result, out info, null);
        }

        public static bool MergeNewGameSnapshot(out PolicySnapshotMergeResult result, out PolicySnapshotInfo info, string expectedCaptureId)
        {
            result = null;
            if (!TryLoadNewGameSnapshot(out PolicyNewGameSnapshot snapshot, out info))
            {
                return false;
            }
            if (!string.IsNullOrEmpty(expectedCaptureId)
                && !string.Equals(info.CaptureId, expectedCaptureId, StringComparison.Ordinal))
            {
                Log.Warning("[MoonLightQoL] Aborted policy snapshot merge because snapshot changed since preview (expected "
                    + expectedCaptureId + ", got " + (info.CaptureId ?? "null") + ").");
                return false;
            }
            if (!TryBuildSnapshotMergePlan(snapshot, out SnapshotMergePlan plan))
            {
                Log.Warning("[MoonLightQoL] Aborted policy snapshot merge without modifying baseline: " + (plan?.Error ?? "unknown error"));
                return false;
            }
            result = plan.Result;
            if (result.AddedCount <= 0)
            {
                return true;
            }
            Dictionary<PolicyCategory, List<PolicyTemplateSource>> mergedBaseline =
                new Dictionary<PolicyCategory, List<PolicyTemplateSource>>();
            int total = 0;
            foreach (PolicyCategory category in OrderedCategories)
            {
                List<PolicyTemplateSource> merged = new List<PolicyTemplateSource>();
                if (plan.CurrentTemplates.TryGetValue(category, out List<PolicyTemplateSource> existing) && existing != null)
                {
                    for (int i = 0; i < existing.Count; i++)
                    {
                        PolicyTemplateSource entry = existing[i];
                        if (entry != null && entry.Template != null)
                        {
                            merged.Add(entry);
                        }
                    }
                }
                if (plan.AddedTemplates.TryGetValue(category, out List<PolicyTemplateSource> additions) && additions != null)
                {
                    for (int i = 0; i < additions.Count; i++)
                    {
                        PolicyTemplateSource entry = additions[i];
                        if (entry != null && entry.Template != null)
                        {
                            merged.Add(entry);
                        }
                    }
                }
                mergedBaseline[category] = merged;
                total += merged.Count;
            }
            if (total <= 0)
            {
                return false;
            }
            baselineTemplates.Clear();
            foreach (KeyValuePair<PolicyCategory, List<PolicyTemplateSource>> pair in mergedBaseline)
            {
                if (pair.Value != null && pair.Value.Count > 0)
                {
                    baselineTemplates[pair.Key] = pair.Value;
                }
            }
            hasPolicyBaseline = true;
            RefreshBaselineOriginFlags();
            MoonLightQoLGameComponent component = Current.Game?.GetComponent<MoonLightQoLGameComponent>();
            if (component != null)
            {
                ExportBaseline(component);
            }
            return true;
        }

        private static bool TryBuildSnapshotMergePlan(PolicyNewGameSnapshot snapshot, out SnapshotMergePlan plan)
        {
            plan = new SnapshotMergePlan
            {
                Result = new PolicySnapshotMergeResult
                {
                    SnapshotTotal = CountSnapshotPolicies(snapshot)
                }
            };
            List<CustomPolicyDefInfo> customPolicyDefs = CollectCustomPolicyDefs();
            Dictionary<Policy, string> componentPolicies = CollectComponentReferencedPolicies();
            bool useBaseline = HasPolicyBaseline();
            foreach (PolicyCategory category in OrderedCategories)
            {
                List<PolicyTemplateSource> current;
                try
                {
                    current = useBaseline
                        ? GetBaselineTemplates(category)
                        : GetCachedFreshTemplates(category);
                }
                catch (Exception ex)
                {
                    plan.Error = "Failed to enumerate current policy templates for " + category + ": " + ex.Message;
                    Log.Warning("[MoonLightQoL] " + plan.Error);
                    return false;
                }
                if (!TryCloneTemplateSourcesStrict(category, current, out List<PolicyTemplateSource> currentClones, out string cloneError))
                {
                    plan.Error = "Failed to clone current policy templates for " + category + ": " + cloneError;
                    Log.Warning("[MoonLightQoL] " + plan.Error);
                    return false;
                }
                plan.CurrentTemplates[category] = currentClones;
                HashSet<string> signatures = new HashSet<string>(StringComparer.Ordinal);
                for (int i = 0; i < currentClones.Count; i++)
                {
                    string signature = ComputePolicySignature(category, currentClones[i].Template);
                    if (!string.IsNullOrEmpty(signature))
                    {
                        signatures.Add(signature);
                    }
                }
                List<PolicyTemplateSource> discovered = new List<PolicyTemplateSource>();
                try
                {
                    AppendDiscoveredLiveTemplates(category, customPolicyDefs, componentPolicies, discovered);
                }
                catch (Exception ex)
                {
                    Log.Warning("[MoonLightQoL] Failed to discover extra live policies while comparing snapshot for " + category + ": " + ex.Message);
                }
                // SaveExisting 仅参与去重签名，绝不并入写回存档基线的 mergedBaseline。
                for (int i = 0; i < discovered.Count; i++)
                {
                    PolicyTemplateSource entry = discovered[i];
                    if (entry == null || entry.Template == null)
                    {
                        continue;
                    }
                    string signature = ComputePolicySignature(category, entry.Template);
                    if (!string.IsNullOrEmpty(signature))
                    {
                        signatures.Add(signature);
                    }
                }
                if (!TryBuildSnapshotEntries(category, snapshot, out List<PolicyTemplateSource> snapshotEntries, out string snapshotEntryError))
                {
                    plan.Error = "Failed to clone snapshot policy entries for " + category + ": " + snapshotEntryError;
                    Log.Warning("[MoonLightQoL] " + plan.Error);
                    return false;
                }
                List<PolicyTemplateSource> additions = new List<PolicyTemplateSource>();
                for (int i = 0; i < snapshotEntries.Count; i++)
                {
                    PolicyTemplateSource entry = snapshotEntries[i];
                    string signature = ComputePolicySignature(category, entry.Template);
                    bool exists = !string.IsNullOrEmpty(signature) && !signatures.Add(signature);
                    if (exists)
                    {
                        plan.Result.SkippedCount++;
                        plan.Result.SkippedByCategory[category] = plan.Result.SkippedByCategory[category] + 1;
                    }
                    else
                    {
                        additions.Add(entry);
                        plan.Result.AddedCount++;
                        plan.Result.AddedByCategory[category] = plan.Result.AddedByCategory[category] + 1;
                    }
                }
                plan.AddedTemplates[category] = additions;
            }
            return true;
        }

        private static bool TryCloneTemplateSourcesStrict(
            PolicyCategory category,
            List<PolicyTemplateSource> sources,
            out List<PolicyTemplateSource> result,
            out string error)
        {
            result = new List<PolicyTemplateSource>();
            error = null;
            if (sources == null)
            {
                return true;
            }
            for (int i = 0; i < sources.Count; i++)
            {
                PolicyTemplateSource entry = sources[i];
                if (entry == null || entry.Template == null)
                {
                    continue;
                }
                Policy copy = TryCloneTemplate(category, entry.Template);
                if (copy == null)
                {
                    error = "clone failed for entry " + i;
                    return false;
                }
                result.Add(new PolicyTemplateSource
                {
                    Template = copy,
                    SourceLabel = entry.SourceLabel,
                    Origin = entry.Origin
                });
            }
            return true;
        }

        private static bool TryBuildSnapshotEntries(
            PolicyCategory category,
            PolicyNewGameSnapshot snapshot,
            out List<PolicyTemplateSource> entries,
            out string error)
        {
            entries = new List<PolicyTemplateSource>();
            error = null;
            if (snapshot == null)
            {
                return true;
            }
            switch (category)
            {
                case PolicyCategory.Apparel:
                    return TryAddSnapshotPolicyEntries(category, snapshot.outfits, snapshot.outfitSources, entries, out error);
                case PolicyCategory.Food:
                    return TryAddSnapshotPolicyEntries(category, snapshot.foods, snapshot.foodSources, entries, out error);
                case PolicyCategory.Drug:
                    return TryAddSnapshotPolicyEntries(category, snapshot.drugs, snapshot.drugSources, entries, out error);
                case PolicyCategory.Reading:
                    return TryAddSnapshotPolicyEntries(category, snapshot.readings, snapshot.readingSources, entries, out error);
                default:
                    return true;
            }
        }

        private static bool TryAddSnapshotPolicyEntries(
            PolicyCategory category,
            System.Collections.IList policies,
            List<string> sources,
            List<PolicyTemplateSource> target,
            out string error)
        {
            error = null;
            if (policies == null)
            {
                return true;
            }
            for (int i = 0; i < policies.Count; i++)
            {
                Policy policy = policies[i] as Policy;
                if (policy == null)
                {
                    error = "snapshot entry " + i + " is null or invalid";
                    return false;
                }
                Policy copy = TryCloneTemplate(category, policy);
                if (copy == null)
                {
                    error = "failed to clone snapshot entry " + i;
                    return false;
                }
                string source = sources != null && i < sources.Count ? sources[i] : null;
                if (string.IsNullOrEmpty(source))
                {
                    source = ResolveSourceLabel(category, policy);
                }
                if (string.IsNullOrEmpty(source))
                {
                    source = "MLQ.SourceUnknown".Translate();
                }
                target.Add(new PolicyTemplateSource
                {
                    Template = copy,
                    SourceLabel = source,
                    Origin = PolicyOrigin.ImportedSnapshot
                });
            }
            return true;
        }

        private static bool TryLoadNewGameSnapshot(out PolicyNewGameSnapshot snapshot, out PolicySnapshotInfo info)
        {
            snapshot = null;
            info = null;
            if (Scribe.mode != LoadSaveMode.Inactive)
            {
                Log.Warning("[MoonLightQoL] Skipped loading new-game policy snapshot while Scribe is busy.");
                return false;
            }
            try
            {
                string hash = ComputeNewGameSnapshotEnvironmentHash();
                string path = GetNewGameSnapshotFilePath(hash);
                if (!File.Exists(path))
                {
                    return false;
                }
                PolicyNewGameSnapshot loaded = new PolicyNewGameSnapshot();
                Scribe.loader.InitLoading(path);
                bool finalized = false;
                try
                {
                    loaded.ExposeData();
                    Scribe.loader.FinalizeLoading();
                    finalized = true;
                }
                finally
                {
                    if (!finalized)
                    {
                        try
                        {
                            Scribe.ForceStop();
                        }
                        catch
                        {
                            // ignored
                        }
                    }
                }
                if (loaded == null || loaded.formatVersion != NewGameSnapshotFormatVersion)
                {
                    return false;
                }
                if (!string.Equals(loaded.environmentHash, hash, StringComparison.Ordinal))
                {
                    return false;
                }
                int total = CountSnapshotPolicies(loaded);
                if (total <= 0)
                {
                    return false;
                }
                snapshot = loaded;
                info = new PolicySnapshotInfo
                {
                    ScenarioName = loaded.scenarioName ?? string.Empty,
                    CapturedAtUtc = loaded.capturedAtUtc ?? string.Empty,
                    CaptureId = loaded.captureId ?? string.Empty,
                    TotalCount = total
                };
                return true;
            }
            catch (Exception ex)
            {
                Log.Warning("[MoonLightQoL] Failed to load new-game policy snapshot: " + ex.Message);
                return false;
            }
        }

        private static bool WriteNewGameSnapshotFile(PolicyNewGameSnapshot snapshot, string path, out string error)
        {
            error = null;
            if (Scribe.mode != LoadSaveMode.Inactive)
            {
                error = "Scribe is busy";
                return false;
            }
            string tempPath = path + ".tmp-" + Guid.NewGuid().ToString("N");
            try
            {
                string directory = Path.GetDirectoryName(path);
                if (!string.IsNullOrEmpty(directory))
                {
                    Directory.CreateDirectory(directory);
                }
                Scribe.saver.InitSaving(tempPath, "MoonLightQoLNewGameBaseline");
                bool finalized = false;
                try
                {
                    snapshot.ExposeData();
                    Scribe.saver.FinalizeSaving();
                    finalized = true;
                }
                finally
                {
                    if (!finalized)
                    {
                        try
                        {
                            Scribe.ForceStop();
                        }
                        catch
                        {
                            // ignored
                        }
                    }
                }
                if (!File.Exists(tempPath) || new FileInfo(tempPath).Length <= 0)
                {
                    error = "written snapshot temp file is missing or empty";
                    return false;
                }
                return TryReplaceSnapshotFile(tempPath, path, out error);
            }
            catch (Exception ex)
            {
                error = ex.Message;
                return false;
            }
            finally
            {
                if (File.Exists(tempPath))
                {
                    try
                    {
                        File.Delete(tempPath);
                    }
                    catch
                    {
                        // ignored
                    }
                }
            }
        }

        private static bool TryReplaceSnapshotFile(string tempPath, string targetPath, out string error)
        {
            error = null;
            bool targetExisted = File.Exists(targetPath);
            string backupPath = targetPath + ".bak-" + Guid.NewGuid().ToString("N");
            bool backupCreated = false;
            bool canDeleteBackup = false;
            try
            {
                if (targetExisted)
                {
                    File.Copy(targetPath, backupPath, true);
                    backupCreated = File.Exists(backupPath) && new FileInfo(backupPath).Length > 0;
                }
                bool replaced = false;
                if (targetExisted)
                {
                    try
                    {
                        File.Replace(tempPath, targetPath, null, true);
                        replaced = true;
                    }
                    catch (Exception replaceEx)
                    {
                        try
                        {
                            File.Move(tempPath, targetPath, true);
                            replaced = true;
                        }
                        catch (Exception moveEx)
                        {
                            error = "replace failed: " + replaceEx.Message + " | move failed: " + moveEx.Message;
                        }
                    }
                }
                else
                {
                    try
                    {
                        File.Move(tempPath, targetPath, true);
                        replaced = true;
                    }
                    catch (Exception moveEx)
                    {
                        error = "move failed: " + moveEx.Message;
                    }
                }
                bool verified = replaced
                    && File.Exists(targetPath)
                    && new FileInfo(targetPath).Length > 0;
                if (verified)
                {
                    canDeleteBackup = true;
                    return true;
                }
                if (targetExisted && backupCreated)
                {
                    try
                    {
                        File.Copy(backupPath, targetPath, true);
                        if (File.Exists(targetPath) && new FileInfo(targetPath).Length > 0)
                        {
                            canDeleteBackup = true;
                            Log.Warning("[MoonLightQoL] Restored previous new-game policy snapshot after failed replacement: " + targetPath);
                        }
                        else
                        {
                            error = (error ?? "snapshot replace verification failed") + " | failed to restore backup snapshot; backup kept at: " + backupPath;
                        }
                    }
                    catch (Exception restoreEx)
                    {
                        error = (error ?? "snapshot replace verification failed") + " | backup restore failed: " + restoreEx.Message + " | backup kept at: " + backupPath;
                    }
                }
                else if (string.IsNullOrEmpty(error))
                {
                    error = "snapshot file verification failed after replace";
                }
                return false;
            }
            catch (Exception ex)
            {
                error = ex.Message;
                if (targetExisted && backupCreated)
                {
                    try
                    {
                        if (!File.Exists(targetPath) || new FileInfo(targetPath).Length <= 0)
                        {
                            File.Copy(backupPath, targetPath, true);
                        }
                        if (File.Exists(targetPath) && new FileInfo(targetPath).Length > 0)
                        {
                            canDeleteBackup = true;
                        }
                        else
                        {
                            error += " | backup kept at: " + backupPath;
                        }
                    }
                    catch
                    {
                        error += " | backup kept at: " + backupPath;
                    }
                }
                return false;
            }
            finally
            {
                if (canDeleteBackup && backupCreated && File.Exists(backupPath))
                {
                    try
                    {
                        File.Delete(backupPath);
                    }
                    catch
                    {
                        // ignored
                    }
                }
            }
        }

        private static int CountSnapshotPolicies(PolicyNewGameSnapshot snapshot)
        {
            if (snapshot == null)
            {
                return 0;
            }
            return (snapshot.outfits?.Count ?? 0)
                + (snapshot.foods?.Count ?? 0)
                + (snapshot.drugs?.Count ?? 0)
                + (snapshot.readings?.Count ?? 0);
        }

        private static string ComputeNewGameSnapshotEnvironmentHash()
        {
            StringBuilder builder = new StringBuilder();
            builder.Append("mlq-policy-snapshot-v").Append(NewGameSnapshotFormatVersion).Append('\n');
            builder.Append(VersionControl.CurrentVersionStringWithRev ?? string.Empty).Append('\n');
            builder.Append(LanguageDatabase.activeLanguage?.folderName ?? string.Empty).Append('\n');
            List<ModContentPack> mods = LoadedModManager.RunningModsListForReading;
            for (int i = 0; i < mods.Count; i++)
            {
                ModContentPack mod = mods[i];
                if (mod == null)
                {
                    continue;
                }
                builder.Append(mod.PackageId ?? string.Empty).Append('@')
                    .Append(mod.ModMetaData?.ModVersion ?? string.Empty).Append('\n');
            }
            using (SHA256 sha = SHA256.Create())
            {
                byte[] bytes = sha.ComputeHash(Encoding.UTF8.GetBytes(builder.ToString()));
                StringBuilder hex = new StringBuilder(bytes.Length * 2);
                for (int i = 0; i < bytes.Length; i++)
                {
                    hex.Append(bytes[i].ToString("x2", CultureInfo.InvariantCulture));
                }
                return hex.ToString();
            }
        }

        private static string GetNewGameSnapshotFilePath(string environmentHash)
        {
            return Path.Combine(GenFilePaths.ConfigFolderPath, "MoonLightQoL_NewGameSnapshot_" + environmentHash + ".xml");
        }

        public static void ClearLegacyFreshErrors()
        {
            legacyFreshErrors.Clear();
        }

        private static void ClearLegacyCacheIfGameChanged()
        {
            Game game = Current.Game;
            if (!ReferenceEquals(legacyCacheGame, game))
            {
                legacyFreshTemplates.Clear();
                legacyFreshErrors.Clear();
                legacyCacheGame = game;
            }
        }

        private static List<PolicyTemplateSource> GetCachedFreshTemplates(PolicyCategory category)
        {
            ClearLegacyCacheIfGameChanged();
            if (legacyFreshErrors.TryGetValue(category, out string cachedError))
            {
                throw new InvalidOperationException(cachedError);
            }
            if (legacyFreshTemplates.TryGetValue(category, out List<PolicyTemplateSource> cached))
            {
                return new List<PolicyTemplateSource>(cached);
            }

            List<PolicyTemplateSource> templates = new List<PolicyTemplateSource>();
            try
            {
                switch (category)
                {
                    case PolicyCategory.Apparel:
                    {
                        OutfitDatabase db = new OutfitDatabase();
                        for (int i = 0; i < db.AllOutfits.Count; i++)
                        {
                            AddFreshTemplate(category, templates, db.AllOutfits[i]);
                        }
                        break;
                    }
                    case PolicyCategory.Food:
                    {
                        FoodRestrictionDatabase db = new FoodRestrictionDatabase();
                        for (int i = 0; i < db.AllFoodRestrictions.Count; i++)
                        {
                            AddFreshTemplate(category, templates, db.AllFoodRestrictions[i]);
                        }
                        break;
                    }
                    case PolicyCategory.Drug:
                    {
                        DrugPolicyDatabase db = new DrugPolicyDatabase();
                        for (int i = 0; i < db.AllPolicies.Count; i++)
                        {
                            AddFreshTemplate(category, templates, db.AllPolicies[i]);
                        }
                        break;
                    }
                    case PolicyCategory.Reading:
                    {
                        ReadingPolicyDatabase db = new ReadingPolicyDatabase();
                        for (int i = 0; i < db.AllReadingPolicies.Count; i++)
                        {
                            AddFreshTemplate(category, templates, db.AllReadingPolicies[i]);
                        }
                        break;
                    }
                    default:
                        throw new ArgumentOutOfRangeException(nameof(category), category, null);
                }
            }
            catch (Exception ex)
            {
                legacyFreshErrors[category] = ex.Message;
                Log.Warning("[MoonLightQoL] Failed to build legacy fresh policy templates for " + category + ": " + ex.Message);
                throw;
            }
            legacyFreshTemplates[category] = templates;
            return new List<PolicyTemplateSource>(templates);
        }

        private static void AddFreshTemplate(PolicyCategory category, List<PolicyTemplateSource> templates, Policy policy)
        {
            if (policy == null)
            {
                return;
            }
            templates.Add(new PolicyTemplateSource
            {
                Template = policy,
                SourceLabel = ResolveSourceLabel(category, policy),
                Origin = PolicyOrigin.DefaultTemplate
            });
        }
    }
}
