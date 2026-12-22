using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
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

    public sealed class PolicyPreviewEntry
    {
        public PolicyCategory Category;
        public int Index;
        public string Label;
        public string SourceLabel;
        public Policy Template;
        public bool Selected;
        public float SelectionAnim;
        public float HoverAnim;
        public float LayoutX;
        public float LayoutY;
        public float LayoutWidth;
        public float LayoutHeight;
        public bool LayoutInitialized;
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

    public static class PolicyRegenerator
    {
        public const string DefaultSuffix = "（default）";

        private sealed class PolicyTemplateSource
        {
            public Policy Template;
            public string SourceLabel;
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
            List<CustomPolicyDefInfo> customPolicyDefs = CollectCustomPolicyDefs();
            foreach (PolicyCategory category in OrderedCategories)
            {
                PolicyCategoryPreview preview = new PolicyCategoryPreview
                {
                    Category = category
                };
                try
                {
                    List<PolicyTemplateSource> templates = GenerateTemplates(category, customPolicyDefs);
                    for (int i = 0; i < templates.Count; i++)
                    {
                        PolicyTemplateSource template = templates[i];
                        if (template == null || template.Template == null)
                        {
                            continue;
                        }
                        preview.Entries.Add(new PolicyPreviewEntry
                        {
                            Category = category,
                            Index = i,
                            Label = NormalizeSourceLabel(template.Template),
                            SourceLabel = !string.IsNullOrEmpty(template.SourceLabel)
                                ? template.SourceLabel
                                : ResolveSourceLabel(category, template.Template),
                            Template = template.Template,
                            Selected = false
                        });
                    }
                }
                catch (Exception ex)
                {
                    preview.Error = ex.Message;
                    Log.Error("[MoonLightQoL] Failed to scan generated policies for " + category + ": " + ex);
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
            string baseLabel = sourceLabel;
            if (string.IsNullOrWhiteSpace(baseLabel))
            {
                baseLabel = "UnnamedPolicy".Translate();
            }

            string desired = baseLabel.EndsWith(DefaultSuffix, StringComparison.Ordinal)
                ? baseLabel
                : baseLabel + DefaultSuffix;

            if (!usedLabels.Contains(desired))
            {
                usedLabels.Add(desired);
                return desired;
            }

            int number = 2;
            while (true)
            {
                string candidate = desired + " (" + number + ")";
                if (!usedLabels.Contains(candidate))
                {
                    usedLabels.Add(candidate);
                    return candidate;
                }
                number++;
            }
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
                                || !defType.Name.EndsWith("PolicyDef", StringComparison.OrdinalIgnoreCase))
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

        private static List<PolicyTemplateSource> GenerateTemplates(PolicyCategory category, List<CustomPolicyDefInfo> customPolicyDefs)
        {
            List<PolicyTemplateSource> templates = new List<PolicyTemplateSource>();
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

            ApplyPolicyDefSources(templates, customPolicyDefs);
            try
            {
                AppendDiscoveredLiveTemplates(category, customPolicyDefs, templates);
            }
            catch (Exception ex)
            {
                Log.Warning("[MoonLightQoL] Failed to discover live policies for " + category + ": " + ex.Message);
            }
            return templates;
        }

        private static void ApplyPolicyDefSources(List<PolicyTemplateSource> templates, List<CustomPolicyDefInfo> customPolicyDefs)
        {
            if (templates == null || customPolicyDefs == null || customPolicyDefs.Count == 0)
            {
                return;
            }
            for (int i = 0; i < templates.Count; i++)
            {
                PolicyTemplateSource template = templates[i];
                if (template == null || template.Template == null || !string.IsNullOrEmpty(template.SourceLabel))
                {
                    continue;
                }
                string label = NormalizeSourceLabel(template.Template).Trim();
                for (int j = 0; j < customPolicyDefs.Count; j++)
                {
                    CustomPolicyDefInfo defInfo = customPolicyDefs[j];
                    if (defInfo != null && !string.IsNullOrEmpty(defInfo.SourceLabel)
                        && string.Equals(label, defInfo.Label, StringComparison.OrdinalIgnoreCase))
                    {
                        template.SourceLabel = defInfo.SourceLabel;
                        break;
                    }
                }
            }
        }

        private static void AppendDiscoveredLiveTemplates(
            PolicyCategory category,
            List<CustomPolicyDefInfo> customPolicyDefs,
            List<PolicyTemplateSource> templates)
        {
            if (Current.Game == null || templates == null)
            {
                return;
            }
            List<Policy> livePolicies = GetLivePolicies(category);
            if (livePolicies.Count == 0)
            {
                return;
            }

            Dictionary<Policy, string> discovered = new Dictionary<Policy, string>();
            if (customPolicyDefs != null && customPolicyDefs.Count > 0)
            {
                for (int i = 0; i < livePolicies.Count; i++)
                {
                    Policy live = livePolicies[i];
                    if (live == null || string.IsNullOrWhiteSpace(live.label))
                    {
                        continue;
                    }
                    string label = live.label.Trim();
                    for (int j = 0; j < customPolicyDefs.Count; j++)
                    {
                        CustomPolicyDefInfo defInfo = customPolicyDefs[j];
                        if (defInfo != null && string.Equals(label, defInfo.Label, StringComparison.OrdinalIgnoreCase))
                        {
                            if (!discovered.ContainsKey(live))
                            {
                                discovered[live] = defInfo.SourceLabel;
                            }
                            break;
                        }
                    }
                }
            }
            CollectComponentReferencedPolicies(discovered);

            HashSet<string> knownLabels = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < templates.Count; i++)
            {
                PolicyTemplateSource template = templates[i];
                if (template != null && template.Template != null)
                {
                    string label = NormalizeSourceLabel(template.Template);
                    if (!string.IsNullOrEmpty(label))
                    {
                        knownLabels.Add(label);
                    }
                }
            }

            for (int i = 0; i < livePolicies.Count; i++)
            {
                Policy live = livePolicies[i];
                if (live == null || !discovered.TryGetValue(live, out string source))
                {
                    continue;
                }
                string label = NormalizeSourceLabel(live);
                if (knownLabels.Contains(label))
                {
                    continue;
                }
                Policy templateCopy = TryCloneTemplate(category, live);
                if (templateCopy == null)
                {
                    continue;
                }
                templates.Add(new PolicyTemplateSource
                {
                    Template = templateCopy,
                    SourceLabel = string.IsNullOrEmpty(source) ? "MLQ.SourceUnknown".Translate() : source
                });
                knownLabels.Add(label);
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

        private static void CollectComponentReferencedPolicies(Dictionary<Policy, string> discovered)
        {
            if (discovered == null || Current.Game?.components == null)
            {
                return;
            }
            List<GameComponent> components = Current.Game.components;
            for (int i = 0; i < components.Count; i++)
            {
                GameComponent component = components[i];
                if (component == null)
                {
                    continue;
                }
                HashSet<Policy> found = new HashSet<Policy>();
                try
                {
                    Type componentType = component.GetType();
                    FieldInfo[] fields = componentType.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                    for (int j = 0; j < fields.Length; j++)
                    {
                        FieldInfo field = fields[j];
                        if (field.IsStatic || !MayContainPolicy(field.FieldType))
                        {
                            continue;
                        }
                        object value;
                        try
                        {
                            value = field.GetValue(component);
                        }
                        catch
                        {
                            continue;
                        }
                        CollectPoliciesFromValue(value, 0, found);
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

        private static void CollectPoliciesFromValue(object value, int depth, HashSet<Policy> found)
        {
            if (value == null || value is string || depth > 3)
            {
                return;
            }
            Policy policy = value as Policy;
            if (policy != null)
            {
                found.Add(policy);
                return;
            }
            IDictionary dictionary = value as IDictionary;
            if (dictionary != null)
            {
                int scanned = 0;
                foreach (object key in dictionary.Keys)
                {
                    if (++scanned > 4096)
                    {
                        break;
                    }
                    object entryValue;
                    try
                    {
                        entryValue = dictionary[key];
                    }
                    catch
                    {
                        continue;
                    }
                    CollectPoliciesFromValue(entryValue, depth + 1, found);
                }
                return;
            }
            IEnumerable enumerable = value as IEnumerable;
            if (enumerable == null)
            {
                return;
            }
            int count = 0;
            try
            {
                foreach (object item in enumerable)
                {
                    if (++count > 4096)
                    {
                        break;
                    }
                    CollectPoliciesFromValue(item, depth + 1, found);
                }
            }
            catch
            {
                // Third-party collections may throw while enumerating; ignore that field.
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
                        if (readingLive.defFilter != null)
                        {
                            template.defFilter.CopyAllowancesFrom(readingLive.defFilter);
                        }
                        if (readingLive.effectFilter != null)
                        {
                            template.effectFilter.CopyAllowancesFrom(readingLive.effectFilter);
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
