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
            captureOriginSources.Clear();
            capturePreExistingRefs.Clear();
            legacyCacheGame = null;
        }

        public static void BeginNewGameCapture()
        {
            ClearBaselineState();
            policyCaptureActive = true;
            Game game = Current.Game;
            if (game == null)
            {
                return;
            }
            foreach (PolicyCategory category in OrderedCategories)
            {
                List<Policy> live = GetLivePolicies(category);
                for (int i = 0; i < live.Count; i++)
                {
                    if (live[i] != null)
                    {
                        capturePreExistingRefs.Add(live[i]);
                    }
                }
            }
        }

        public static void NotifyPolicyCreated(Policy policy)
        {
            if (!policyCaptureActive || policy == null || captureOriginSources.ContainsKey(policy))
            {
                return;
            }
            captureOriginSources[policy] = ResolveCallStackModSource() ?? string.Empty;
        }

        public static void AbortNewGameCapture()
        {
            policyCaptureActive = false;
            captureOriginSources.Clear();
            capturePreExistingRefs.Clear();
        }

        public static void CompleteNewGameCapture()
        {
            if (!policyCaptureActive)
            {
                return;
            }
            policyCaptureActive = false;
            baselineFromImportedSnapshot = false;
            baselineOriginLegacy = false;
            try
            {
                List<CustomPolicyDefInfo> customDefs = CollectCustomPolicyDefs();
                Dictionary<PolicyCategory, List<PolicyTemplateSource>> captured =
                    new Dictionary<PolicyCategory, List<PolicyTemplateSource>>();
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
                        bool isNew = !capturePreExistingRefs.Contains(policy);
                        string originSource = null;
                        if (isNew)
                        {
                            captureOriginSources.TryGetValue(policy, out originSource);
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
                baselineTemplates.Clear();
                if (total > 0)
                {
                    foreach (KeyValuePair<PolicyCategory, List<PolicyTemplateSource>> pair in captured)
                    {
                        baselineTemplates[pair.Key] = pair.Value;
                    }
                    hasPolicyBaseline = true;
                }
                else
                {
                    hasPolicyBaseline = false;
                }
            }
            catch (Exception ex)
            {
                baselineTemplates.Clear();
                hasPolicyBaseline = false;
                Log.Warning("[MoonLightQoL] Failed to capture new-game policy baseline; keeping existing data untouched: " + ex.Message);
            }
            finally
            {
                captureOriginSources.Clear();
                capturePreExistingRefs.Clear();
            }
            if (hasPolicyBaseline && PolicySnapshotWorkflow.ShouldSaveNewGameSnapshot())
            {
                SaveNewGameSnapshot();
            }
            PolicySnapshotWorkflow.NotifyNewGameCaptureFinished(hasPolicyBaseline);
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
            PolicyOrigin origin = PolicyOrigin.DefaultTemplate;
            bool uniformOrigin = hasPolicyBaseline && TryGetUniformBaselineOrigin(out origin);
            component.baselineFromImportedSnapshot = uniformOrigin && origin == PolicyOrigin.ImportedSnapshot;
            component.baselineOriginKind = uniformOrigin
                ? (origin == PolicyOrigin.ImportedSnapshot ? 2 : (origin == PolicyOrigin.SaveBaseline ? 1 : 0))
                : 0;
            if (!hasPolicyBaseline)
            {
                return;
            }
            int nextExportId = -1;
            ExportBaselineCategory(PolicyCategory.Apparel, component.baselineOutfits, component.baselineOutfitSources, component.baselineOutfitOriginKinds, ref nextExportId);
            ExportBaselineCategory(PolicyCategory.Food, component.baselineFoods, component.baselineFoodSources, component.baselineFoodOriginKinds, ref nextExportId);
            ExportBaselineCategory(PolicyCategory.Drug, component.baselineDrugs, component.baselineDrugSources, component.baselineDrugOriginKinds, ref nextExportId);
            ExportBaselineCategory(PolicyCategory.Reading, component.baselineReadings, component.baselineReadingSources, component.baselineReadingOriginKinds, ref nextExportId);
        }

        private static void ExportBaselineCategory(
            PolicyCategory category,
            System.Collections.IList target,
            List<string> sources,
            List<int> originKinds,
            ref int nextExportId)
        {
            if (!baselineTemplates.TryGetValue(category, out List<PolicyTemplateSource> entries) || entries == null)
            {
                return;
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
                    continue;
                }
                // 持久化副本使用唯一负 id，避免同名副本或现存方案在 Scribe 读档注册 LoadID 时冲突。
                copy.id = nextExportId--;
                target.Add(copy);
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
                originKinds?.Add((int)entry.Origin);
            }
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
                result.Add(new PolicyTemplateSource
                {
                    Template = copy ?? entry.Template,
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
            PolicyNewGameSnapshot snapshot = new PolicyNewGameSnapshot
            {
                formatVersion = NewGameSnapshotFormatVersion,
                environmentHash = ComputeNewGameSnapshotEnvironmentHash(),
                scenarioName = Current.Game?.Scenario?.name ?? string.Empty,
                capturedAtUtc = DateTime.UtcNow.ToString("o", CultureInfo.InvariantCulture),
                gameVersion = VersionControl.CurrentVersionStringWithRev ?? string.Empty,
                language = LanguageDatabase.activeLanguage?.folderName ?? string.Empty
            };
            int nextExportId = -1;
            ExportBaselineCategory(PolicyCategory.Apparel, snapshot.outfits, snapshot.outfitSources, null, ref nextExportId);
            ExportBaselineCategory(PolicyCategory.Food, snapshot.foods, snapshot.foodSources, null, ref nextExportId);
            ExportBaselineCategory(PolicyCategory.Drug, snapshot.drugs, snapshot.drugSources, null, ref nextExportId);
            ExportBaselineCategory(PolicyCategory.Reading, snapshot.readings, snapshot.readingSources, null, ref nextExportId);
            return snapshot;
        }

        private static void SaveNewGameSnapshot()
        {
            if (!hasPolicyBaseline)
            {
                return;
            }
            try
            {
                PolicyNewGameSnapshot snapshot = BuildNewGameSnapshot();
                if (CountSnapshotPolicies(snapshot) <= 0)
                {
                    return;
                }
                string path = GetNewGameSnapshotFilePath(snapshot.environmentHash);
                WriteNewGameSnapshotFile(snapshot, path);
                Log.Message("[MoonLightQoL] Saved new-game policy snapshot: " + path);
            }
            catch (Exception ex)
            {
                Log.Warning("[MoonLightQoL] Failed to save new-game policy snapshot: " + ex.Message);
            }
        }

        public static bool TryGetNewGameSnapshotInfo(out PolicySnapshotInfo info)
        {
            return TryLoadNewGameSnapshot(out _, out info);
        }

        private sealed class SnapshotMergePlan
        {
            public PolicySnapshotMergeResult Result;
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
            result = BuildSnapshotMergePlan(snapshot).Result;
            return true;
        }

        public static bool MergeNewGameSnapshot(out PolicySnapshotMergeResult result, out PolicySnapshotInfo info)
        {
            result = null;
            if (!TryLoadNewGameSnapshot(out PolicyNewGameSnapshot snapshot, out info))
            {
                return false;
            }
            SnapshotMergePlan plan = BuildSnapshotMergePlan(snapshot);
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

        private static SnapshotMergePlan BuildSnapshotMergePlan(PolicyNewGameSnapshot snapshot)
        {
            SnapshotMergePlan plan = new SnapshotMergePlan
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
                List<PolicyTemplateSource> current = new List<PolicyTemplateSource>();
                try
                {
                    if (useBaseline)
                    {
                        current = GetBaselineTemplates(category);
                        try
                        {
                            AppendDiscoveredLiveTemplates(category, customPolicyDefs, componentPolicies, current);
                        }
                        catch (Exception ex)
                        {
                            Log.Warning("[MoonLightQoL] Failed to discover extra live policies while comparing snapshot for " + category + ": " + ex.Message);
                        }
                    }
                    else
                    {
                        current = GenerateLegacyTemplates(category, customPolicyDefs, componentPolicies);
                    }
                }
                catch (Exception ex)
                {
                    Log.Warning("[MoonLightQoL] Failed to enumerate current policy templates while comparing snapshot for " + category + ": " + ex.Message);
                    current = new List<PolicyTemplateSource>();
                }
                List<PolicyTemplateSource> currentClones = CloneTemplateSources(category, current);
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
                List<PolicyTemplateSource> snapshotEntries = BuildSnapshotEntries(category, snapshot);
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
            return plan;
        }

        private static List<PolicyTemplateSource> CloneTemplateSources(PolicyCategory category, List<PolicyTemplateSource> sources)
        {
            List<PolicyTemplateSource> result = new List<PolicyTemplateSource>();
            if (sources == null)
            {
                return result;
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
                    continue;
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

        private static List<PolicyTemplateSource> BuildSnapshotEntries(PolicyCategory category, PolicyNewGameSnapshot snapshot)
        {
            List<PolicyTemplateSource> entries = new List<PolicyTemplateSource>();
            if (snapshot == null)
            {
                return entries;
            }
            switch (category)
            {
                case PolicyCategory.Apparel:
                    AddSnapshotPolicyEntries(category, snapshot.outfits, snapshot.outfitSources, entries);
                    break;
                case PolicyCategory.Food:
                    AddSnapshotPolicyEntries(category, snapshot.foods, snapshot.foodSources, entries);
                    break;
                case PolicyCategory.Drug:
                    AddSnapshotPolicyEntries(category, snapshot.drugs, snapshot.drugSources, entries);
                    break;
                case PolicyCategory.Reading:
                    AddSnapshotPolicyEntries(category, snapshot.readings, snapshot.readingSources, entries);
                    break;
            }
            return entries;
        }

        private static void AddSnapshotPolicyEntries(
            PolicyCategory category,
            System.Collections.IList policies,
            List<string> sources,
            List<PolicyTemplateSource> target)
        {
            if (policies == null)
            {
                return;
            }
            for (int i = 0; i < policies.Count; i++)
            {
                Policy policy = policies[i] as Policy;
                if (policy == null)
                {
                    continue;
                }
                Policy copy = TryCloneTemplate(category, policy);
                if (copy == null)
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
                target.Add(new PolicyTemplateSource
                {
                    Template = copy,
                    SourceLabel = source,
                    Origin = PolicyOrigin.ImportedSnapshot
                });
            }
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

        private static void WriteNewGameSnapshotFile(PolicyNewGameSnapshot snapshot, string path)
        {
            if (Scribe.mode != LoadSaveMode.Inactive)
            {
                Log.Warning("[MoonLightQoL] Skipped saving new-game policy snapshot while Scribe is busy.");
                return;
            }
            string tempPath = path + ".tmp";
            try
            {
                string directory = Path.GetDirectoryName(path);
                if (!string.IsNullOrEmpty(directory))
                {
                    Directory.CreateDirectory(directory);
                }
                if (File.Exists(tempPath))
                {
                    File.Delete(tempPath);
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
                if (File.Exists(path))
                {
                    try
                    {
                        File.Replace(tempPath, path, null);
                    }
                    catch
                    {
                        File.Delete(path);
                        File.Move(tempPath, path);
                    }
                }
                else
                {
                    File.Move(tempPath, path);
                }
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
