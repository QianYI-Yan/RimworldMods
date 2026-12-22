using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Reflection;
using System.Runtime.CompilerServices;
using RimWorld;
using Verse;

namespace MoonLightQoL.Policies
{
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
        private static bool policyCaptureActive;
        private static bool hasPolicyBaseline;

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

        public static void CompleteNewGameCapture()
        {
            if (!policyCaptureActive)
            {
                return;
            }
            policyCaptureActive = false;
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
                            SourceLabel = string.IsNullOrEmpty(source) ? "MLQ.SourceUnknown".Translate() : source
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
            if (!hasPolicyBaseline)
            {
                return;
            }
            int nextExportId = -1;
            ExportBaselineCategory(PolicyCategory.Apparel, component.baselineOutfits, component.baselineOutfitSources, ref nextExportId);
            ExportBaselineCategory(PolicyCategory.Food, component.baselineFoods, component.baselineFoodSources, ref nextExportId);
            ExportBaselineCategory(PolicyCategory.Drug, component.baselineDrugs, component.baselineDrugSources, ref nextExportId);
            ExportBaselineCategory(PolicyCategory.Reading, component.baselineReadings, component.baselineReadingSources, ref nextExportId);
        }

        private static void ExportBaselineCategory(
            PolicyCategory category,
            System.Collections.IList target,
            List<string> sources,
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
                sources.Add(string.IsNullOrEmpty(entry.SourceLabel) ? "MLQ.SourceUnknown".Translate() : entry.SourceLabel);
            }
        }

        public static void ImportBaseline(MoonLightQoLGameComponent component)
        {
            baselineTemplates.Clear();
            hasPolicyBaseline = false;
            if (component == null)
            {
                return;
            }
            int total = 0;
            total += ImportBaselineCategory(PolicyCategory.Apparel, component.baselineOutfits, component.baselineOutfitSources);
            total += ImportBaselineCategory(PolicyCategory.Food, component.baselineFoods, component.baselineFoodSources);
            total += ImportBaselineCategory(PolicyCategory.Drug, component.baselineDrugs, component.baselineDrugSources);
            total += ImportBaselineCategory(PolicyCategory.Reading, component.baselineReadings, component.baselineReadingSources);
            hasPolicyBaseline = total > 0 && policyCaptureActive == false;
        }

        private static int ImportBaselineCategory(PolicyCategory category, System.Collections.IList policies, List<string> sources)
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
                entries.Add(new PolicyTemplateSource
                {
                    Template = policy,
                    SourceLabel = source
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
                    SourceLabel = entry.SourceLabel
                });
            }
            return result;
        }

        private static bool HasPolicyBaseline()
        {
            return hasPolicyBaseline;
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
                            templates.Add(new PolicyTemplateSource { Template = db.AllOutfits[i] });
                        }
                        break;
                    }
                    case PolicyCategory.Food:
                    {
                        FoodRestrictionDatabase db = new FoodRestrictionDatabase();
                        for (int i = 0; i < db.AllFoodRestrictions.Count; i++)
                        {
                            templates.Add(new PolicyTemplateSource { Template = db.AllFoodRestrictions[i] });
                        }
                        break;
                    }
                    case PolicyCategory.Drug:
                    {
                        DrugPolicyDatabase db = new DrugPolicyDatabase();
                        for (int i = 0; i < db.AllPolicies.Count; i++)
                        {
                            templates.Add(new PolicyTemplateSource { Template = db.AllPolicies[i] });
                        }
                        break;
                    }
                    case PolicyCategory.Reading:
                    {
                        ReadingPolicyDatabase db = new ReadingPolicyDatabase();
                        for (int i = 0; i < db.AllReadingPolicies.Count; i++)
                        {
                            templates.Add(new PolicyTemplateSource { Template = db.AllReadingPolicies[i] });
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
    }
}
