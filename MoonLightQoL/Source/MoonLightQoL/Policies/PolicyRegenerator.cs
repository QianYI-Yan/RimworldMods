using System;
using System.Collections.Generic;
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
        public Policy Template;
        public bool Selected;
        public float SelectionAnim;
        public float HoverAnim;
    }

    public sealed class PolicyCategoryPreview
    {
        public PolicyCategory Category;
        public readonly List<PolicyPreviewEntry> Entries = new List<PolicyPreviewEntry>();
        public string Error;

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
            foreach (PolicyCategory category in OrderedCategories)
            {
                PolicyCategoryPreview preview = new PolicyCategoryPreview
                {
                    Category = category
                };
                try
                {
                    List<Policy> templates = GenerateTemplates(category);
                    for (int i = 0; i < templates.Count; i++)
                    {
                        Policy template = templates[i];
                        preview.Entries.Add(new PolicyPreviewEntry
                        {
                            Category = category,
                            Index = i,
                            Label = NormalizeSourceLabel(template),
                            Template = template,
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

        private static List<Policy> GenerateTemplates(PolicyCategory category)
        {
            List<Policy> templates = new List<Policy>();
            switch (category)
            {
                case PolicyCategory.Apparel:
                {
                    OutfitDatabase db = new OutfitDatabase();
                    for (int i = 0; i < db.AllOutfits.Count; i++)
                    {
                        templates.Add(db.AllOutfits[i]);
                    }
                    break;
                }
                case PolicyCategory.Food:
                {
                    FoodRestrictionDatabase db = new FoodRestrictionDatabase();
                    for (int i = 0; i < db.AllFoodRestrictions.Count; i++)
                    {
                        templates.Add(db.AllFoodRestrictions[i]);
                    }
                    break;
                }
                case PolicyCategory.Drug:
                {
                    DrugPolicyDatabase db = new DrugPolicyDatabase();
                    for (int i = 0; i < db.AllPolicies.Count; i++)
                    {
                        templates.Add(db.AllPolicies[i]);
                    }
                    break;
                }
                case PolicyCategory.Reading:
                {
                    ReadingPolicyDatabase db = new ReadingPolicyDatabase();
                    for (int i = 0; i < db.AllReadingPolicies.Count; i++)
                    {
                        templates.Add(db.AllReadingPolicies[i]);
                    }
                    break;
                }
                default:
                    throw new ArgumentOutOfRangeException(nameof(category), category, null);
            }
            return templates;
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
