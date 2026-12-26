using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using System.Text;
using HarmonyLib;
using RimWorld;
using Verse;

namespace MoonLightQoL.Policies
{
    [Flags]
    public enum PolicyCategory
    {
        Apparel = 1,
        Food = 2,
        Drug = 4,
        Reading = 8
    }

    public enum PolicyOrigin
    {
        DefaultTemplate,
        SaveBaseline,
        ImportedSnapshot,
        SaveExisting,
        LegacyBaseline
    }

    public sealed class PolicyPreviewEntry
    {
        public PolicyCategory Category;
        public int Index;
        public string Label;
        public string SourceLabel;
        public PolicyOrigin Origin;
        public Policy Template;
        public bool Selected;
        public float SelectionAnim;
        public float HoverAnim;
        public float LayoutX;
        public float LayoutY;
        public float LayoutWidth;
        public float LayoutHeight;
        public bool LayoutInitialized;
        public string LabelTruncated;
        public int LabelTruncatedWidth = -1;
        public string SourceLabelTruncated;
        public int SourceLabelTruncatedWidth = -1;
    }

    public sealed class PolicyCategoryPreview
    {
        public PolicyCategory Category;
        public readonly List<PolicyPreviewEntry> Entries = new List<PolicyPreviewEntry>();
        public string Error;
        public float LayoutHeightAnim;
        public bool LayoutHeightInitialized;

        public int Count => Entries.Count;
    }

    public sealed class PolicyScanResult
    {
        public readonly List<PolicyCategoryPreview> Categories = new List<PolicyCategoryPreview>();
        public int TotalCount
        {
            get
            {
                int total = 0;
                for (int i = 0; i < Categories.Count; i++)
                {
                    total += Categories[i].Count;
                }
                return total;
            }
        }

        public PolicyCategoryPreview GetCategory(PolicyCategory category)
        {
            for (int i = 0; i < Categories.Count; i++)
            {
                if (Categories[i].Category == category)
                {
                    return Categories[i];
                }
            }
            return null;
        }
    }

    public sealed class PolicyInsertResult
    {
        public int TotalAdded;
        public readonly Dictionary<PolicyCategory, int> AddedByCategory = new Dictionary<PolicyCategory, int>();
        public readonly List<string> Errors = new List<string>();

        public PolicyInsertResult()
        {
            foreach (PolicyCategory category in PolicyRegenerator.OrderedCategories)
            {
                AddedByCategory[category] = 0;
            }
        }
    }

    public static partial class PolicyRegenerator
    {
        public const string DefaultSuffix = "（default）";
        public const int MaxPolicyNameLength = 64;

        private sealed class PolicyTemplateSource
        {
            public Policy Template;
            public string SourceLabel;
            public PolicyOrigin Origin;
        }

        private sealed class CustomPolicyDefInfo
        {
            public string Label;
            public string SourceLabel;
        }

        public static readonly PolicyCategory[] OrderedCategories =
        {
            PolicyCategory.Apparel,
            PolicyCategory.Food,
            PolicyCategory.Drug,
            PolicyCategory.Reading
        };

        public static bool CanInsertNow()
        {
            return Current.Game != null && Current.ProgramState == ProgramState.Playing;
        }

        public static string OriginLabel(PolicyOrigin origin)
        {
            switch (origin)
            {
                case PolicyOrigin.SaveBaseline:
                    return "MLQ.OriginSaveBaseline".Translate();
                case PolicyOrigin.ImportedSnapshot:
                    return "MLQ.OriginImportedSnapshot".Translate();
                case PolicyOrigin.SaveExisting:
                    return "MLQ.OriginSaveExisting".Translate();
                case PolicyOrigin.LegacyBaseline:
                    return "MLQ.OriginLegacyBaseline".Translate();
                case PolicyOrigin.DefaultTemplate:
                    return "MLQ.OriginDefaultTemplate".Translate();
                default:
                    return null;
            }
        }

        public static string CategoryName(PolicyCategory category)
        {
            switch (category)
            {
                case PolicyCategory.Apparel:
                    return "MLQ.CategoryApparel".Translate();
                case PolicyCategory.Food:
                    return "MLQ.CategoryFood".Translate();
                case PolicyCategory.Drug:
                    return "MLQ.CategoryDrug".Translate();
                case PolicyCategory.Reading:
                    return "MLQ.CategoryReading".Translate();
                default:
                    return category.ToString();
            }
        }

        public static PolicyScanResult ScanAll()
        {
            PolicyScanResult result = new PolicyScanResult();
            ClearLegacyCacheIfGameChanged();
            List<CustomPolicyDefInfo> customPolicyDefs = CollectCustomPolicyDefs();
            bool useBaseline = HasPolicyBaseline();
            Dictionary<Policy, string> componentPolicies = CollectComponentReferencedPolicies();
            foreach (PolicyCategory category in OrderedCategories)
            {
                PolicyCategoryPreview preview = new PolicyCategoryPreview
                {
                    Category = category
                };
                try
                {
                    List<PolicyTemplateSource> templates;
                    if (useBaseline)
                    {
                        templates = GetBaselineTemplates(category);
                        try
                        {
                            AppendDiscoveredLiveTemplates(category, customPolicyDefs, componentPolicies, templates);
                        }
                        catch (Exception ex)
                        {
                            Log.Warning("[MoonLightQoL] Failed to discover extra live policies for " + category + ": " + ex.Message);
                        }
                    }
                    else
                    {
                        templates = GenerateLegacyTemplates(category, customPolicyDefs, componentPolicies);
                    }
                    for (int i = 0; i < templates.Count; i++)
                    {
                        PolicyTemplateSource template = templates[i];
                        if (template == null || template.Template == null)
                        {
                            continue;
                        }
                        string sourceLabel = !string.IsNullOrEmpty(template.SourceLabel)
                            ? template.SourceLabel
                            : ResolveSourceLabel(category, template.Template);
                        string originLabel = OriginLabel(template.Origin);
                        if (!string.IsNullOrEmpty(originLabel))
                        {
                            sourceLabel = sourceLabel + " · " + originLabel;
                        }
                        preview.Entries.Add(new PolicyPreviewEntry
                        {
                            Category = category,
                            Index = i,
                            Label = NormalizeSourceLabel(template.Template),
                            SourceLabel = sourceLabel,
                            Origin = template.Origin,
                            Template = template.Template,
                            Selected = false
                        });
                    }
                }
                catch (Exception ex)
                {
                    preview.Error = ex.Message;
                    Log.Warning("[MoonLightQoL] Failed to scan generated policies for " + category + ": " + ex.Message);
                }
                result.Categories.Add(preview);
            }
            return result;
        }

        public static PolicyInsertResult InsertSelected(PolicyScanResult scan, bool insertAll)
        {
            PolicyInsertResult result = new PolicyInsertResult();
            if (!CanInsertNow())
            {
                result.Errors.Add("MLQ.NoActiveSave".Translate());
                return result;
            }
            if (scan == null)
            {
                result.Errors.Add("MLQ.NoGeneratedPolicies".Translate());
                return result;
            }

            foreach (PolicyCategory category in OrderedCategories)
            {
                PolicyCategoryPreview preview = scan.GetCategory(category);
                if (preview == null || preview.Entries.Count == 0)
                {
                    continue;
                }

                List<PolicyPreviewEntry> entries = new List<PolicyPreviewEntry>();
                for (int i = 0; i < preview.Entries.Count; i++)
                {
                    PolicyPreviewEntry entry = preview.Entries[i];
                    if (entry != null && entry.Template != null && (insertAll || entry.Selected))
                    {
                        entries.Add(entry);
                    }
                }
                if (entries.Count == 0)
                {
                    continue;
                }

                try
                {
                    HashSet<string> usedLabels = CollectExistingLabels(category);
                    int added = 0;
                    for (int i = 0; i < entries.Count; i++)
                    {
                        try
                        {
                            Policy inserted = InsertOne(category, entries[i].Template, usedLabels);
                            if (inserted != null)
                            {
                                added++;
                            }
                        }
                        catch (Exception ex)
                        {
                            string message = CategoryName(category) + " / " + entries[i].Label + ": " + ex.Message;
                            result.Errors.Add(message);
                            Log.Error("[MoonLightQoL] Failed to insert generated policy (" + message + "): " + ex);
                        }
                    }
                    result.AddedByCategory[category] = added;
                    result.TotalAdded += added;
                }
                catch (Exception ex)
                {
                    string message = CategoryName(category) + ": " + ex.Message;
                    result.Errors.Add(message);
                    Log.Error("[MoonLightQoL] Failed to access policy database for " + category + ": " + ex);
                }
            }

            return result;
        }

        public static string AllocateInsertedLabel(HashSet<string> usedLabels, string sourceLabel)
        {
            string baseLabel = string.IsNullOrWhiteSpace(sourceLabel) ? "UnnamedPolicy".Translate() : sourceLabel.Trim();
            string core = ExtractInsertedLabelCore(baseLabel);
            int maxLength = MaxPolicyNameLength - 1;
            int number = 1;
            while (true)
            {
                string numberPart = number == 1 ? string.Empty : " (" + number + ")";
                int budget = maxLength - DefaultSuffix.Length - numberPart.Length;
                if (budget < 1)
                {
                    budget = 1;
                }
                string corePart = TruncateLabelCore(core, budget);
                string candidate = corePart + DefaultSuffix + numberPart;
                if (!usedLabels.Contains(candidate))
                {
                    usedLabels.Add(candidate);
                    return candidate;
                }
                number++;
            }
        }

        private static string ExtractInsertedLabelCore(string baseLabel)
        {
            string core = baseLabel;
            if (core.EndsWith(DefaultSuffix, StringComparison.Ordinal))
            {
                core = core.Substring(0, core.Length - DefaultSuffix.Length);
            }
            else if (core.EndsWith(")", StringComparison.Ordinal))
            {
                int open = core.LastIndexOf(" (", StringComparison.Ordinal);
                if (open > 0)
                {
                    string numberText = core.Substring(open + 2, core.Length - open - 3);
                    if (int.TryParse(numberText, NumberStyles.None, CultureInfo.InvariantCulture, out int number) && number >= 2)
                    {
                        string prefix = core.Substring(0, open);
                        if (prefix.EndsWith(DefaultSuffix, StringComparison.Ordinal))
                        {
                            core = prefix.Substring(0, prefix.Length - DefaultSuffix.Length);
                        }
                    }
                }
            }
            if (string.IsNullOrWhiteSpace(core))
            {
                core = "UnnamedPolicy".Translate();
            }
            return core;
        }

        private static string TruncateLabelCore(string core, int budget)
        {
            if (string.IsNullOrEmpty(core) || core.Length <= budget)
            {
                return core ?? string.Empty;
            }
            int cut = Math.Min(budget, core.Length);
            if (cut > 0 && cut < core.Length && char.IsHighSurrogate(core[cut - 1]) && char.IsLowSurrogate(core[cut]))
            {
                cut--;
            }
            if (cut <= 0)
            {
                cut = Math.Min(2, core.Length);
            }
            return core.Substring(0, cut).TrimEnd();
        }

        private static string NormalizeSourceLabel(Policy policy)
        {
            if (policy == null)
            {
                return string.Empty;
            }
            if (!string.IsNullOrWhiteSpace(policy.label))
            {
                return policy.label;
            }
            return "UnnamedPolicy".Translate();
        }

        private static string ResolveSourceLabel(PolicyCategory category, Policy policy)
        {
            if (category == PolicyCategory.Drug && policy is DrugPolicy drugPolicy)
            {
                string fromDef = ResolveDefSource(drugPolicy.sourceDef);
                if (!string.IsNullOrEmpty(fromDef))
                {
                    return fromDef;
                }
            }

            string builtin = ResolveBuiltinSource(category, policy?.label);
            if (!string.IsNullOrEmpty(builtin))
            {
                return builtin;
            }

            string patched = ResolvePatchedSource(category);
            if (!string.IsNullOrEmpty(patched))
            {
                return patched;
            }
            return "MLQ.SourceUnknown".Translate();
        }

        private static string ResolveDefSource(Def def)
        {
            ModContentPack pack = def?.modContentPack;
            if (pack != null)
            {
                string resolved = ResolvePackName(pack);
                if (!string.IsNullOrEmpty(resolved))
                {
                    return resolved;
                }
            }
            return def != null ? "Core" : null;
        }

        private static string ResolvePackName(ModContentPack pack)
        {
            if (pack == null)
            {
                return null;
            }
            string official = GetOfficialPackName(pack.PackageId);
            if (official != null)
            {
                return official;
            }
            if (!string.IsNullOrWhiteSpace(pack.Name))
            {
                return pack.Name;
            }
            if (!string.IsNullOrWhiteSpace(pack.PackageIdPlayerFacing))
            {
                return pack.PackageIdPlayerFacing;
            }
            return pack.PackageId;
        }

        private static string ResolveAssemblySource(Assembly assembly)
        {
            if (assembly == null)
            {
                return null;
            }
            foreach (ModContentPack mod in LoadedModManager.RunningMods)
            {
                if (mod?.assemblies?.loadedAssemblies != null && mod.assemblies.loadedAssemblies.Contains(assembly))
                {
                    return ResolvePackName(mod);
                }
            }
            return null;
        }

        private static string GetOfficialPackName(string packageId)
        {
            if (string.IsNullOrEmpty(packageId))
            {
                return null;
            }
            switch (packageId.ToLowerInvariant())
            {
                case "ludeon.rimworld":
                    return "Core";
                case "ludeon.rimworld.royalty":
                    return "Royalty";
                case "ludeon.rimworld.ideology":
                    return "Ideology";
                case "ludeon.rimworld.biotech":
                    return "Biotech";
                case "ludeon.rimworld.anomaly":
                    return "Anomaly";
                case "ludeon.rimworld.odyssey":
                    return "Odyssey";
                default:
                    return null;
            }
        }

        private static string ResolveBuiltinSource(PolicyCategory category, string label)
        {
            if (string.IsNullOrEmpty(label))
            {
                return null;
            }
            switch (category)
            {
                case PolicyCategory.Apparel:
                    if (LabelMatchesAny(label, "OutfitAnything", "OutfitWorker", "OutfitSoldier", "OutfitNudist"))
                    {
                        return "Core";
                    }
                    if (LabelMatchesAny(label, "OutfitSlave"))
                    {
                        return "Ideology";
                    }
                    if (LabelMatchesAny(label, "OutfitSpacefarer"))
                    {
                        return "Odyssey";
                    }
                    break;
                case PolicyCategory.Food:
                    if (LabelMatchesAny(label, "FoodRestrictionLavish", "FoodRestrictionFine", "FoodRestrictionSimple", "FoodRestrictionPaste", "FoodRestrictionRaw", "FoodRestrictionNothing"))
                    {
                        return "Core";
                    }
                    if (LabelMatchesAny(label, "FoodRestrictionVegetarian", "FoodRestrictionCarnivore", "FoodRestrictionCannibal", "FoodRestrictionInsectMeat"))
                    {
                        return "Ideology";
                    }
                    break;
                case PolicyCategory.Reading:
                    if (LabelMatchesAny(label, "AllReadingPolicy", "TextbookPolicy", "SchematicPolicy", "NovelPolicy", "NoneReadingPolicy"))
                    {
                        return "Core";
                    }
                    if (LabelMatchesAny(label, "TomePolicy"))
                    {
                        return "Anomaly";
                    }
                    if (LabelMatchesAny(label, "MapPolicy"))
                    {
                        return "Odyssey";
                    }
                    break;
            }
            return null;
        }

        private static bool LabelMatchesAny(string label, params string[] keys)
        {
            for (int i = 0; i < keys.Length; i++)
            {
                string translated = keys[i].Translate();
                if (string.Equals(label, translated, StringComparison.Ordinal))
                {
                    return true;
                }
            }
            return false;
        }

        private static string ResolvePatchedSource(PolicyCategory category)
        {
            HashSet<string> names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (MethodBase method in GetGenerationMethods(category))
            {
                if (method == null)
                {
                    continue;
                }
                HarmonyLib.Patches info = Harmony.GetPatchInfo(method);
                if (info == null)
                {
                    continue;
                }
                CollectPatchOwners(info.Prefixes, names);
                CollectPatchOwners(info.Postfixes, names);
                CollectPatchOwners(info.Transpilers, names);
                CollectPatchOwners(info.Finalizers, names);
            }
            if (names.Count == 0)
            {
                return null;
            }
            if (names.Count == 1)
            {
                foreach (string name in names)
                {
                    return name;
                }
            }
            return string.Join(" / ", names);
        }

        private static IEnumerable<MethodBase> GetGenerationMethods(PolicyCategory category)
        {
            switch (category)
            {
                case PolicyCategory.Apparel:
                    yield return AccessTools.Constructor(typeof(OutfitDatabase), Type.EmptyTypes);
                    yield return AccessTools.Method(typeof(OutfitDatabase), "GenerateStartingOutfits");
                    yield return AccessTools.Method(typeof(OutfitDatabase), "MakeNewOutfit");
                    break;
                case PolicyCategory.Food:
                    yield return AccessTools.Constructor(typeof(FoodRestrictionDatabase), Type.EmptyTypes);
                    yield return AccessTools.Method(typeof(FoodRestrictionDatabase), "GenerateStartingFoodRestrictions");
                    yield return AccessTools.Method(typeof(FoodRestrictionDatabase), "CreateIdeologyFoodRestrictions");
                    yield return AccessTools.Method(typeof(FoodRestrictionDatabase), "MakeNewFoodRestriction");
                    break;
                case PolicyCategory.Drug:
                    yield return AccessTools.Constructor(typeof(DrugPolicyDatabase), Type.EmptyTypes);
                    yield return AccessTools.Method(typeof(DrugPolicyDatabase), "GenerateStartingDrugPolicies");
                    yield return AccessTools.Method(typeof(DrugPolicyDatabase), "MakeNewDrugPolicy");
                    yield return AccessTools.Method(typeof(DrugPolicyDatabase), "NewDrugPolicyFromDef");
                    break;
                case PolicyCategory.Reading:
                    yield return AccessTools.Constructor(typeof(ReadingPolicyDatabase), Type.EmptyTypes);
                    yield return AccessTools.Method(typeof(ReadingPolicyDatabase), "GenerateStartingPolicies");
                    yield return AccessTools.Method(typeof(ReadingPolicyDatabase), "MakeNewReadingPolicy");
                    break;
            }
        }

        private static void CollectPatchOwners(IEnumerable<Patch> patches, HashSet<string> names)
        {
            if (patches == null)
            {
                return;
            }
            foreach (Patch patch in patches)
            {
                if (patch == null || string.IsNullOrEmpty(patch.owner))
                {
                    continue;
                }
                if (string.Equals(patch.owner, MoonLightQoLMod.PackageId, StringComparison.OrdinalIgnoreCase)
                    || string.Equals(patch.owner, "MoonLight QoL", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }
                names.Add(ResolvePatchOwnerName(patch.owner));
            }
        }

        private static string ResolvePatchOwnerName(string owner)
        {
            foreach (ModContentPack mod in LoadedModManager.RunningMods)
            {
                if (string.Equals(mod.PackageId, owner, StringComparison.OrdinalIgnoreCase)
                    || string.Equals(mod.PackageIdPlayerFacing, owner, StringComparison.OrdinalIgnoreCase)
                    || string.Equals(mod.Name, owner, StringComparison.OrdinalIgnoreCase))
                {
                    return ResolvePackName(mod);
                }
            }
            return owner;
        }

        private static List<CustomPolicyDefInfo> CollectCustomPolicyDefs()
        {
            List<CustomPolicyDefInfo> result = new List<CustomPolicyDefInfo>();
            try
            {
                HashSet<string> seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach (ModContentPack mod in LoadedModManager.RunningMods)
                {
                    if (mod == null)
                    {
                        continue;
                    }
                    try
                    {
                        IEnumerable<Def> defs = mod.AllDefs;
                        if (defs == null)
                        {
                            continue;
                        }
                        foreach (Def def in defs)
                        {
                            if (def == null)
                            {
                                continue;
                            }
                            Type defType = def.GetType();
                            if (defType == typeof(DrugPolicyDef)
                                || defType.Name.IndexOf("PolicyDef", StringComparison.OrdinalIgnoreCase) < 0)
                            {
                                continue;
                            }
                            string label = !string.IsNullOrWhiteSpace(def.label) ? def.label.Trim() : def.defName;
                            if (string.IsNullOrWhiteSpace(label))
                            {
                                continue;
                            }
                            string source = ResolveDefSource(def);
                            string key = label + "|" + source;
                            if (!seen.Add(key))
                            {
                                continue;
                            }
                            result.Add(new CustomPolicyDefInfo
                            {
                                Label = label,
                                SourceLabel = source
                            });
                        }
                    }
                    catch (Exception ex)
                    {
                        Log.Warning("[MoonLightQoL] Failed to inspect defs of mod '" + mod.Name + "': " + ex.Message);
                    }
                }
            }
            catch (Exception ex)
            {
                Log.Warning("[MoonLightQoL] Failed to inspect custom policy defs: " + ex.Message);
            }
            return result;
        }

        private static List<PolicyTemplateSource> GenerateLegacyTemplates(
            PolicyCategory category,
            List<CustomPolicyDefInfo> customPolicyDefs,
            Dictionary<Policy, string> componentPolicies)
        {
            List<PolicyTemplateSource> templates = GetCachedFreshTemplates(category);
            try
            {
                AppendDiscoveredLiveTemplates(category, customPolicyDefs, componentPolicies, templates);
            }
            catch (Exception ex)
            {
                Log.Warning("[MoonLightQoL] Failed to discover live policies for " + category + ": " + ex.Message);
            }
            return templates;
        }

        private static void AppendDiscoveredLiveTemplates(
            PolicyCategory category,
            List<CustomPolicyDefInfo> customPolicyDefs,
            Dictionary<Policy, string> componentPolicies,
            List<PolicyTemplateSource> templates)
        {
            if (Current.Game == null || templates == null)
            {
                return;
            }
            List<Policy> livePolicies = GetLivePolicies(category);
            var candidates = new List<Policy>();
            var sources = new Dictionary<Policy, string>();
            for (int i = 0; i < livePolicies.Count; i++)
            {
                Policy live = livePolicies[i];
                if (live == null || sources.ContainsKey(live))
                {
                    continue;
                }
                string source = ResolveCustomPolicyDefSource(live, customPolicyDefs);
                if (string.IsNullOrEmpty(source) && componentPolicies != null
                    && componentPolicies.TryGetValue(live, out string componentSource))
                {
                    source = componentSource;
                }
                if (string.IsNullOrEmpty(source))
                {
                    continue;
                }
                sources[live] = source;
                candidates.Add(live);
            }
            if (componentPolicies != null)
            {
                // 旧存档没有新游戏基线时，模组方案可能已从数据库删除但仍被其 GameComponent 持有
                // （例如 Ancot Library 的 raceApparelPolicy 字典），这些引用同样可恢复为补全模板。
                foreach (KeyValuePair<Policy, string> pair in componentPolicies)
                {
                    Policy policy = pair.Key;
                    if (policy == null || !IsPolicyOfCategory(category, policy) || sources.ContainsKey(policy))
                    {
                        continue;
                    }
                    string source = ResolveCustomPolicyDefSource(policy, customPolicyDefs);
                    if (string.IsNullOrEmpty(source))
                    {
                        source = pair.Value;
                    }
                    sources[policy] = source;
                    candidates.Add(policy);
                }
            }

            HashSet<string> knownSignatures = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < templates.Count; i++)
            {
                PolicyTemplateSource template = templates[i];
                if (template != null && template.Template != null)
                {
                    string signature = ComputePolicySignature(category, template.Template);
                    if (!string.IsNullOrEmpty(signature))
                    {
                        knownSignatures.Add(signature);
                    }
                }
            }

            for (int i = 0; i < candidates.Count; i++)
            {
                Policy candidate = candidates[i];
                if (!sources.TryGetValue(candidate, out string source))
                {
                    continue;
                }
                string signature = ComputePolicySignature(category, candidate);
                if (!string.IsNullOrEmpty(signature) && !knownSignatures.Add(signature))
                {
                    continue;
                }
                Policy templateCopy = TryCloneTemplate(category, candidate);
                if (templateCopy == null)
                {
                    continue;
                }
                templates.Add(new PolicyTemplateSource
                {
                    Template = templateCopy,
                    SourceLabel = string.IsNullOrEmpty(source) ? "MLQ.SourceUnknown".Translate() : source,
                    Origin = PolicyOrigin.SaveExisting
                });
            }
        }

        private static bool IsPolicyOfCategory(PolicyCategory category, Policy policy)
        {
            switch (category)
            {
                case PolicyCategory.Apparel:
                    return policy is ApparelPolicy;
                case PolicyCategory.Food:
                    return policy is FoodPolicy;
                case PolicyCategory.Drug:
                    return policy is DrugPolicy;
                case PolicyCategory.Reading:
                    return policy is ReadingPolicy;
                default:
                    return false;
            }
        }

        private static List<Policy> GetLivePolicies(PolicyCategory category)
        {
            List<Policy> result = new List<Policy>();
            Game game = Current.Game;
            if (game == null)
            {
                return result;
            }
            switch (category)
            {
                case PolicyCategory.Apparel:
                    if (game.outfitDatabase?.AllOutfits != null)
                    {
                        for (int i = 0; i < game.outfitDatabase.AllOutfits.Count; i++)
                        {
                            result.Add(game.outfitDatabase.AllOutfits[i]);
                        }
                    }
                    break;
                case PolicyCategory.Food:
                    if (game.foodRestrictionDatabase?.AllFoodRestrictions != null)
                    {
                        for (int i = 0; i < game.foodRestrictionDatabase.AllFoodRestrictions.Count; i++)
                        {
                            result.Add(game.foodRestrictionDatabase.AllFoodRestrictions[i]);
                        }
                    }
                    break;
                case PolicyCategory.Drug:
                    if (game.drugPolicyDatabase?.AllPolicies != null)
                    {
                        for (int i = 0; i < game.drugPolicyDatabase.AllPolicies.Count; i++)
                        {
                            result.Add(game.drugPolicyDatabase.AllPolicies[i]);
                        }
                    }
                    break;
                case PolicyCategory.Reading:
                    if (game.readingPolicyDatabase?.AllReadingPolicies != null)
                    {
                        for (int i = 0; i < game.readingPolicyDatabase.AllReadingPolicies.Count; i++)
                        {
                            result.Add(game.readingPolicyDatabase.AllReadingPolicies[i]);
                        }
                    }
                    break;
            }
            return result;
        }

        private static Dictionary<Policy, string> CollectComponentReferencedPolicies()
        {
            Dictionary<Policy, string> discovered = new Dictionary<Policy, string>();
            if (Current.Game?.components == null)
            {
                return discovered;
            }
            List<GameComponent> components = Current.Game.components;
            for (int i = 0; i < components.Count; i++)
            {
                GameComponent component = components[i];
                if (component == null || component is MoonLightQoLGameComponent)
                {
                    continue;
                }
                HashSet<Policy> found = new HashSet<Policy>();
                try
                {
                    List<MemberInfo> members = GetPolicyCarrierMembers(component.GetType());
                    HashSet<object> visited = new HashSet<object>(ReferenceComparer.Instance);
                    for (int j = 0; j < members.Count; j++)
                    {
                        object value;
                        try
                        {
                            value = GetMemberValue(members[j], component);
                        }
                        catch
                        {
                            continue;
                        }
                        CollectPoliciesFromValue(value, 0, found, visited);
                    }
                }
                catch (Exception ex)
                {
                    Log.Warning("[MoonLightQoL] Failed to inspect game component " + component.GetType().Name + ": " + ex.Message);
                    continue;
                }
                if (found.Count == 0)
                {
                    continue;
                }
                string source = ResolveAssemblySource(component.GetType().Assembly);
                foreach (Policy policy in found)
                {
                    if (!discovered.ContainsKey(policy))
                    {
                        discovered[policy] = string.IsNullOrEmpty(source) ? "MLQ.SourceUnknown".Translate() : source;
                    }
                }
            }
            return discovered;
        }

        private static object GetMemberValue(MemberInfo member, object target)
        {
            FieldInfo field = member as FieldInfo;
            if (field != null)
            {
                return field.GetValue(target);
            }
            PropertyInfo property = member as PropertyInfo;
            if (property != null && property.GetIndexParameters().Length == 0)
            {
                MethodInfo getter = property.GetGetMethod(true);
                if (getter != null)
                {
                    return getter.Invoke(target, null);
                }
            }
            return null;
        }

        private static List<MemberInfo> GetPolicyCarrierMembers(Type type)
        {
            if (type == null)
            {
                return EmptyMembers;
            }
            if (componentMemberCache.TryGetValue(type, out List<MemberInfo> cached))
            {
                return cached;
            }
            List<MemberInfo> result = new List<MemberInfo>();
            try
            {
                for (Type current = type; current != null && current != typeof(object); current = current.BaseType)
                {
                    FieldInfo[] fields = current.GetFields(BindingFlags.Instance | BindingFlags.Static
                        | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly);
                    for (int i = 0; i < fields.Length; i++)
                    {
                        if (MayContainPolicy(fields[i].FieldType))
                        {
                            result.Add(fields[i]);
                        }
                    }
                    PropertyInfo[] properties = current.GetProperties(BindingFlags.Instance | BindingFlags.Static
                        | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly);
                    for (int i = 0; i < properties.Length; i++)
                    {
                        PropertyInfo property = properties[i];
                        if (property.GetIndexParameters().Length == 0 && MayContainPolicy(property.PropertyType))
                        {
                            result.Add(property);
                        }
                    }
                }
            }
            catch
            {
                // Reflection over unusual third-party types may fail; keep whatever was collected.
            }
            componentMemberCache[type] = result;
            return result;
        }

        private static bool MayContainPolicy(Type type)
        {
            if (type == null)
            {
                return false;
            }
            if (typeof(Policy).IsAssignableFrom(type))
            {
                return true;
            }
            if (type.IsArray)
            {
                return MayContainPolicy(type.GetElementType());
            }
            if (type.IsGenericType)
            {
                Type[] arguments = type.GetGenericArguments();
                for (int i = 0; i < arguments.Length; i++)
                {
                    if (MayContainPolicy(arguments[i]))
                    {
                        return true;
                    }
                }
                return false;
            }
            if (type == typeof(string) || type.IsPrimitive || type.IsEnum)
            {
                return false;
            }
            return typeof(IDictionary).IsAssignableFrom(type) || typeof(IEnumerable).IsAssignableFrom(type);
        }

        private static bool IsModDefinedObjectType(Type type)
        {
            if (type == null || type.IsPrimitive || type.IsEnum || type == typeof(string))
            {
                return false;
            }
            string ns = type.Namespace ?? string.Empty;
            return !(ns.StartsWith("System", StringComparison.Ordinal)
                || ns.StartsWith("UnityEngine", StringComparison.Ordinal)
                || ns.StartsWith("Verse", StringComparison.Ordinal)
                || ns.StartsWith("RimWorld", StringComparison.Ordinal)
                || ns.StartsWith("HarmonyLib", StringComparison.Ordinal));
        }

        private static void CollectPoliciesFromValue(object value, int depth, HashSet<Policy> found, HashSet<object> visited)
        {
            if (value == null || value is string || depth > 4)
            {
                return;
            }
            Policy policy = value as Policy;
            if (policy != null)
            {
                found.Add(policy);
                return;
            }
            Type valueType = value.GetType();
            if (!valueType.IsValueType && !visited.Add(value))
            {
                return;
            }
            IDictionary dictionary = value as IDictionary;
            if (dictionary != null)
            {
                int scanned = 0;
                try
                {
                    foreach (object key in dictionary.Keys)
                    {
                        if (++scanned > 4096)
                        {
                            break;
                        }
                        CollectPoliciesFromValue(key, depth + 1, found, visited);
                        object entryValue;
                        try
                        {
                            entryValue = dictionary[key];
                        }
                        catch
                        {
                            continue;
                        }
                        CollectPoliciesFromValue(entryValue, depth + 1, found, visited);
                    }
                }
                catch
                {
                    // Third-party dictionary may throw while enumerating; ignore that member.
                }
                return;
            }
            IEnumerable enumerable = value as IEnumerable;
            if (enumerable != null)
            {
                int count = 0;
                try
                {
                    foreach (object item in enumerable)
                    {
                        if (++count > 4096)
                        {
                            break;
                        }
                        CollectPoliciesFromValue(item, depth + 1, found, visited);
                    }
                }
                catch
                {
                    // Third-party collection may throw while enumerating; ignore that member.
                }
                return;
            }
            if (depth >= 3 || !IsModDefinedObjectType(valueType))
            {
                return;
            }
            List<MemberInfo> members = GetPolicyCarrierMembers(valueType);
            for (int i = 0; i < members.Count; i++)
            {
                object nested;
                try
                {
                    nested = GetMemberValue(members[i], value);
                }
                catch
                {
                    continue;
                }
                CollectPoliciesFromValue(nested, depth + 1, found, visited);
            }
        }

        private static string ComputePolicySignature(PolicyCategory category, Policy policy)
        {
            if (policy == null)
            {
                return null;
            }
            StringBuilder builder = new StringBuilder(128);
            builder.Append((int)category).Append('|').Append(NormalizeSourceLabel(policy).Trim().ToLowerInvariant()).Append('|');
            switch (category)
            {
                case PolicyCategory.Apparel:
                    AppendFilterSignature(builder, (policy as ApparelPolicy)?.filter);
                    break;
                case PolicyCategory.Food:
                    AppendFilterSignature(builder, (policy as FoodPolicy)?.filter);
                    break;
                case PolicyCategory.Drug:
                    AppendDrugPolicySignature(builder, policy as DrugPolicy);
                    break;
                case PolicyCategory.Reading:
                    ReadingPolicy reading = policy as ReadingPolicy;
                    AppendFilterSignature(builder, reading?.defFilter);
                    AppendFilterSignature(builder, reading?.effectFilter);
                    break;
            }
            return builder.ToString();
        }

        private static void AppendFilterSignature(StringBuilder builder, ThingFilter filter)
        {
            if (filter == null)
            {
                builder.Append("null;");
                return;
            }
            builder.Append(filter.AllowedDefCount).Append(':');
            try
            {
                List<string> names = new List<string>();
                foreach (ThingDef def in filter.AllowedThingDefs)
                {
                    if (def != null)
                    {
                        names.Add(def.defName);
                    }
                }
                names.Sort(StringComparer.Ordinal);
                for (int i = 0; i < names.Count; i++)
                {
                    builder.Append(names[i]).Append(',');
                }
            }
            catch
            {
                builder.Append("<error>");
            }
            builder.Append(';');
            AppendFilterConfigSignature(builder, filter);
            builder.Append(';');
        }

        private static void AppendFilterConfigSignature(StringBuilder builder, ThingFilter filter)
        {
            try
            {
                builder.Append(filter.OnlySpecialFilters ? '1' : '0').Append(':');
                builder.Append(filter.AllowedHitPointsPercents.min.ToString("R", CultureInfo.InvariantCulture))
                    .Append('~')
                    .Append(filter.AllowedHitPointsPercents.max.ToString("R", CultureInfo.InvariantCulture))
                    .Append(':');
                builder.Append(filter.AllowedMentalBreakChance.min.ToString("R", CultureInfo.InvariantCulture))
                    .Append('~')
                    .Append(filter.AllowedMentalBreakChance.max.ToString("R", CultureInfo.InvariantCulture))
                    .Append(':');
                builder.Append((int)filter.AllowedQualityLevels.min)
                    .Append('~')
                    .Append((int)filter.AllowedQualityLevels.max)
                    .Append(':');
                // ReadingPolicy.effectFilter 等 onlySpecialFilters 筛选的状态存放在 disallowedSpecialFilters 中。
                List<SpecialThingFilterDef> defs = DefDatabase<SpecialThingFilterDef>.AllDefsListForReading;
                List<string> disallowed = new List<string>();
                if (defs != null)
                {
                    for (int i = 0; i < defs.Count; i++)
                    {
                        SpecialThingFilterDef sf = defs[i];
                        if (sf != null && !filter.Allows(sf))
                        {
                            disallowed.Add(sf.defName);
                        }
                    }
                }
                disallowed.Sort(StringComparer.Ordinal);
                for (int i = 0; i < disallowed.Count; i++)
                {
                    builder.Append(disallowed[i]).Append(',');
                }
            }
            catch
            {
                builder.Append("<error>");
            }
        }

        private static void AppendDrugPolicySignature(StringBuilder builder, DrugPolicy policy)
        {
            if (policy == null)
            {
                builder.Append("null;");
                return;
            }
            builder.Append(policy.sourceDef?.defName ?? string.Empty).Append(':');
            List<DrugPolicyEntry> entries = new List<DrugPolicyEntry>();
            for (int i = 0; i < policy.Count; i++)
            {
                DrugPolicyEntry entry = policy[i];
                if (entry != null && entry.drug != null)
                {
                    entries.Add(entry);
                }
            }
            entries.Sort((a, b) => string.CompareOrdinal(a.drug.defName, b.drug.defName));
            for (int i = 0; i < entries.Count; i++)
            {
                DrugPolicyEntry entry = entries[i];
                builder.Append(entry.drug.defName).Append('/')
                    .Append(entry.allowedForAddiction ? '1' : '0')
                    .Append(entry.allowedForJoy ? '1' : '0')
                    .Append(entry.allowScheduled ? '1' : '0')
                    .Append('/')
                    .Append(entry.daysFrequency.ToString("R", CultureInfo.InvariantCulture)).Append('/')
                    .Append(entry.onlyIfMoodBelow.ToString("R", CultureInfo.InvariantCulture)).Append('/')
                    .Append(entry.onlyIfJoyBelow.ToString("R", CultureInfo.InvariantCulture)).Append('/')
                    .Append(entry.takeToInventory)
                    .Append(':');
            }
        }

        private static Policy TryCloneTemplate(PolicyCategory category, Policy live)
        {
            if (live == null)
            {
                return null;
            }
            try
            {
                string label = NormalizeSourceLabel(live);
                switch (category)
                {
                    case PolicyCategory.Apparel:
                    {
                        ApparelPolicy template = new ApparelPolicy(0, label);
                        template.CopyFrom(live);
                        return template;
                    }
                    case PolicyCategory.Food:
                    {
                        FoodPolicy template = new FoodPolicy(0, label);
                        template.CopyFrom(live);
                        return template;
                    }
                    case PolicyCategory.Drug:
                    {
                        DrugPolicy template = new DrugPolicy(0, label);
                        template.CopyFrom(live);
                        return template;
                    }
                    case PolicyCategory.Reading:
                    {
                        ReadingPolicy readingLive = live as ReadingPolicy;
                        if (readingLive == null)
                        {
                            return null;
                        }
                        ReadingPolicy template = new ReadingPolicy(0, label);
                        if (readingLive.defFilter != null && readingLive.effectFilter != null)
                        {
                            template.CopyFrom(readingLive);
                        }
                        else
                        {
                            if (readingLive.defFilter != null)
                            {
                                template.defFilter.CopyAllowancesFrom(readingLive.defFilter);
                            }
                            if (readingLive.effectFilter != null)
                            {
                                template.effectFilter.CopyAllowancesFrom(readingLive.effectFilter);
                            }
                        }
                        return template;
                    }
                    default:
                        return null;
                }
            }
            catch (Exception ex)
            {
                Log.Warning("[MoonLightQoL] Failed to snapshot mod policy '" + NormalizeSourceLabel(live) + "' (" + category + "): " + ex.Message);
                return null;
            }
        }
        private static HashSet<string> CollectExistingLabels(PolicyCategory category)
        {
            HashSet<string> used = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            switch (category)
            {
                case PolicyCategory.Apparel:
                    foreach (ApparelPolicy policy in Current.Game.outfitDatabase.AllOutfits)
                    {
                        AddExistingLabel(used, policy?.label);
                    }
                    break;
                case PolicyCategory.Food:
                    foreach (FoodPolicy policy in Current.Game.foodRestrictionDatabase.AllFoodRestrictions)
                    {
                        AddExistingLabel(used, policy?.label);
                    }
                    break;
                case PolicyCategory.Drug:
                    foreach (DrugPolicy policy in Current.Game.drugPolicyDatabase.AllPolicies)
                    {
                        AddExistingLabel(used, policy?.label);
                    }
                    break;
                case PolicyCategory.Reading:
                    foreach (ReadingPolicy policy in Current.Game.readingPolicyDatabase.AllReadingPolicies)
                    {
                        AddExistingLabel(used, policy?.label);
                    }
                    break;
            }
            return used;
        }

        private static void AddExistingLabel(HashSet<string> used, string label)
        {
            if (!string.IsNullOrEmpty(label))
            {
                used.Add(label);
            }
        }

        private static Policy InsertOne(PolicyCategory category, Policy template, HashSet<string> usedLabels)
        {
            Policy inserted = MakeNewPolicy(category);
            try
            {
                inserted.CopyFrom(template);
                inserted.label = AllocateInsertedLabel(usedLabels, template.label);
                return inserted;
            }
            catch
            {
                RemovePolicy(category, inserted);
                throw;
            }
        }

        private static Policy MakeNewPolicy(PolicyCategory category)
        {
            switch (category)
            {
                case PolicyCategory.Apparel:
                    return Current.Game.outfitDatabase.MakeNewOutfit();
                case PolicyCategory.Food:
                    return Current.Game.foodRestrictionDatabase.MakeNewFoodRestriction();
                case PolicyCategory.Drug:
                    return Current.Game.drugPolicyDatabase.MakeNewDrugPolicy();
                case PolicyCategory.Reading:
                    return Current.Game.readingPolicyDatabase.MakeNewReadingPolicy();
                default:
                    throw new ArgumentOutOfRangeException(nameof(category), category, null);
            }
        }

        private static void RemovePolicy(PolicyCategory category, Policy policy)
        {
            switch (category)
            {
                case PolicyCategory.Apparel:
                    Current.Game.outfitDatabase.AllOutfits.Remove(policy as ApparelPolicy);
                    break;
                case PolicyCategory.Food:
                    Current.Game.foodRestrictionDatabase.AllFoodRestrictions.Remove(policy as FoodPolicy);
                    break;
                case PolicyCategory.Drug:
                    Current.Game.drugPolicyDatabase.AllPolicies.Remove(policy as DrugPolicy);
                    break;
                case PolicyCategory.Reading:
                    Current.Game.readingPolicyDatabase.AllReadingPolicies.Remove(policy as ReadingPolicy);
                    break;
            }
        }
    }
}
