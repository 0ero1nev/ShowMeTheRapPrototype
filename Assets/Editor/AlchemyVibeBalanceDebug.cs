using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

public static class AlchemyVibeBalanceDebug
{
    [MenuItem("Tools/Show Me The Rap/Debug/Print Alchemy SFX Matrix")]
    public static void PrintAllIngredientCombinations()
    {
        Debug.Log(BuildReport());
    }

    public static string BuildReport()
    {
        var report = new StringBuilder();
        report.AppendLine("[Alchemy Balance Matrix]");
        report.AppendLine("All 32 ingredient combinations x Dose 1-4");
        report.AppendLine("Selection: locked -> rarity -> specificity -> " +
            "minimumDose -> seeded random");
        var discoveryRecipes = AlchemyVibeSystem.AllSfx.ToDictionary(
            item => item.id, item => new List<string>());
        var selectedCounts = AlchemyVibeSystem.AllSfx.ToDictionary(
            item => item.id, item => 0);
        var eligibleCounts = AlchemyVibeSystem.AllSfx.ToDictionary(
            item => item.id, item => 0);
        for (var mask = 0; mask < 1 << 5; mask++)
        {
            var active = new bool[5];
            var names = new List<string>();
            foreach (var ingredient in AlchemyVibeSystem.AllIngredients)
            {
                active[ingredient.foodMixIndex] =
                    (mask & (1 << ingredient.foodMixIndex)) != 0;
                if (active[ingredient.foodMixIndex])
                    names.Add(ingredient.displayName);
            }
            var recipe = names.Count == 0 ? "Base only" :
                string.Join(" + ", names);
            for (var dose = 1; dose <= 4; dose++)
            {
                var result = AlchemyVibeSystem.Evaluate(
                    AlchemyVibeSystem.DefaultBaseDrugId, dose, active,
                    new string[0], $"matrix-{mask}-{dose}");
                var recipeKey = recipe + " | Dose " + dose;
                foreach (var eligible in result.eligibleSfx)
                {
                    discoveryRecipes[eligible.id].Add(recipeKey);
                    eligibleCounts[eligible.id]++;
                }
                if (result.selectedSfx != null)
                    selectedCounts[result.selectedSfx.id]++;
                report.Append(recipe).Append(" | Dose ").Append(dose)
                    .Append(" | SelectedSfx: ")
                    .Append(result.selectedSfx == null
                        ? "None" : result.selectedSfx.displayName)
                    .Append(" | EligibleSfx: ")
                    .AppendLine(result.eligibleSfx.Count == 0 ? "None" :
                        string.Join(", ", result.eligibleSfx.ConvertAll(
                            item => item.displayName)));
            }
        }
        report.AppendLine().AppendLine("[Discovery Coverage]");
        foreach (var definition in AlchemyVibeSystem.AllSfx)
        {
            var recipes = discoveryRecipes[definition.id];
            report.Append(definition.displayName).Append(" | Eligible in ")
                .Append(recipes.Count).Append("/128 | Selected in ")
                .Append(selectedCounts[definition.id]).AppendLine("/128");
            report.AppendLine(recipes.Count == 0
                ? "  UNREACHABLE"
                : "  Recipes: " + string.Join("; ", recipes));
        }
        report.AppendLine().AppendLine("[Coverage Warnings]");
        var anyWarning = false;
        foreach (var definition in AlchemyVibeSystem.AllSfx)
        {
            if (eligibleCounts[definition.id] == 0)
            {
                anyWarning = true;
                report.AppendLine("UNREACHABLE: " + definition.displayName);
            }
            if (selectedCounts[definition.id] >= 64)
            {
                anyWarning = true;
                report.Append("DOMINATES: ").Append(definition.displayName)
                    .Append(" selected in ").Append(selectedCounts[definition.id])
                    .AppendLine("/128 recipes");
            }
            else if (eligibleCounts[definition.id] > 0 &&
                     selectedCounts[definition.id] == 0)
            {
                anyWarning = true;
                report.Append("FIRST-DISCOVERY COVERED: ")
                    .Append(definition.displayName)
                    .Append(" eligible in ").Append(eligibleCounts[definition.id])
                    .AppendLine(" recipes but never selected while all SFX " +
                        "are locked; it remains discoverable after higher " +
                        "ranked candidates unlock");
            }
        }
        if (!anyWarning) report.AppendLine("None");
        return report.ToString();
    }
}
