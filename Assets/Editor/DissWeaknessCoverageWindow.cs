using System;
using System.Collections.Generic;
using System.Text;
using UnityEditor;
using UnityEngine;

public sealed class DissWeaknessCoverageWindow : EditorWindow
{
    private Vector2 scroll;
    private string report = "Press Refresh to validate all profiles.";

    [MenuItem("Tools/Diss/Weakness Coverage Report")]
    public static void Open()
    {
        GetWindow<DissWeaknessCoverageWindow>(
            "Diss Weakness Coverage").Refresh();
    }

    [MenuItem("Tools/Diss/Run Weakness Regression")]
    public static void RunRegressionMenu()
    {
        Debug.Log(DissWeaknessRegressionRunner.RunAndFormat());
    }

    private void OnGUI()
    {
        EditorGUILayout.LabelField("DISS WEAKNESS COVERAGE",
            EditorStyles.boldLabel);
        if (GUILayout.Button("Refresh Coverage + Offline Regression"))
            Refresh();
        scroll = EditorGUILayout.BeginScrollView(scroll);
        EditorGUILayout.TextArea(report, GUILayout.ExpandHeight(true));
        EditorGUILayout.EndScrollView();
    }

    private void Refresh()
    {
        report = DissWeaknessCoverageReport.Build() + "\n\n" +
                 DissWeaknessRegressionRunner.RunAndFormat();
        Repaint();
    }
}

public static class DissWeaknessCoverageReport
{
    public static string Build()
    {
        var corpus = DissWeaknessRegressionData.Load();
        var output = new StringBuilder();
        output.AppendLine(
            "Weakness | Targets | Weak concepts | Patterns | Positive | Negative | Tests | Migration");
        output.AppendLine(
            "---------|---------|---------------|----------|----------|----------|-------|----------");
        for (var profileIndex = 0;
             profileIndex < DissWeaknessCatalog.ProfileCount; profileIndex++)
        {
            var profile = DissWeaknessCatalog.GetProfile(profileIndex);
            for (var index = 0; index < profile.weaknesses.Length; index++)
            {
                var weakness = profile.weaknesses[index];
                var group = DissWeaknessRegressionData.Find(corpus,
                    weakness.id);
                var targetCount = DissSemanticConceptDictionary.LiteralCount(
                    weakness.targetConceptIds);
                var weakCount = DissSemanticConceptDictionary.LiteralCount(
                    weakness.weaknessConceptIds);
                var patternCount = DissSemanticConceptDictionary.PatternCount(
                    Combine(weakness.targetConceptIds,
                        weakness.weaknessConceptIds));
                var testCount = group == null ? 0 :
                    group.hit.Length + group.miss.Length;
                var warning = weakness.migrationLevel !=
                                  WeaknessMigrationLevel.FullSemantic ||
                              targetCount < 5 || weakCount < 8 ||
                              patternCount < 5 ||
                              weakness.positiveExamples.Length < 12 ||
                              weakness.negativeExamples.Length < 8 ||
                              testCount < 15
                    ? " WARNING" : string.Empty;
                output.Append(weakness.nameCN).Append(" | ")
                    .Append(targetCount).Append(" | ")
                    .Append(weakCount).Append(" | ")
                    .Append(patternCount).Append(" | ")
                    .Append(weakness.positiveExamples.Length).Append(" | ")
                    .Append(weakness.negativeExamples.Length).Append(" | ")
                    .Append(testCount).Append(" | ")
                    .Append(weakness.migrationLevel).AppendLine(warning);
            }
        }
        return output.ToString();
    }

    public static List<string> Validate()
    {
        var failures = new List<string>();
        var corpus = DissWeaknessRegressionData.Load();
        for (var profileIndex = 0;
             profileIndex < DissWeaknessCatalog.ProfileCount; profileIndex++)
        {
            var profile = DissWeaknessCatalog.GetProfile(profileIndex);
            for (var index = 0; index < profile.weaknesses.Length; index++)
            {
                var weakness = profile.weaknesses[index];
                var group = DissWeaknessRegressionData.Find(corpus,
                    weakness.id);
                if (weakness.migrationLevel !=
                    WeaknessMigrationLevel.FullSemantic)
                    failures.Add(weakness.id + ": not FullSemantic");
                if (weakness.targetConceptIds.Length == 0 ||
                    weakness.weaknessConceptIds.Length == 0)
                    failures.Add(weakness.id + ": concept IDs missing");
                if (DissSemanticConceptDictionary.LiteralCount(
                        weakness.targetConceptIds) < 5)
                    failures.Add(weakness.id + ": fewer than 5 target literals");
                if (DissSemanticConceptDictionary.LiteralCount(
                        weakness.weaknessConceptIds) < 8)
                    failures.Add(weakness.id +
                                 ": fewer than 8 weakness literals");
                if (DissSemanticConceptDictionary.PatternCount(Combine(
                        weakness.targetConceptIds,
                        weakness.weaknessConceptIds)) < 5)
                    failures.Add(weakness.id + ": fewer than 5 patterns");
                if (weakness.positiveExamples.Length < 12)
                    failures.Add(weakness.id + ": fewer than 12 positives");
                if (weakness.negativeExamples.Length < 8)
                    failures.Add(weakness.id + ": fewer than 8 negatives");
                if (group == null || group.hit.Length + group.miss.Length < 15)
                    failures.Add(weakness.id + ": regression corpus missing");
            }
        }
        return failures;
    }

    private static string[] Combine(string[] first, string[] second)
    {
        var result = new string[first.Length + second.Length];
        Array.Copy(first, result, first.Length);
        Array.Copy(second, 0, result, first.Length, second.Length);
        return result;
    }
}

public static class DissWeaknessRegressionRunner
{
    public static string RunAndFormat()
    {
        var corpus = DissWeaknessRegressionData.Load();
        var output = new StringBuilder("AI OFF REGRESSION\n");
        var failures = new List<string>();
        for (var groupIndex = 0;
             groupIndex < corpus.weaknesses.Length; groupIndex++)
        {
            var group = corpus.weaknesses[groupIndex];
            var passed = 0;
            var total = group.hit.Length + group.miss.Length;
            for (var index = 0; index < group.hit.Length; index++)
            {
                var analysis = DissWeaknessAnalyzer.Analyze(group.hit[index],
                    group.profileIndex);
                if (analysis.WeaknessHit(group.weaknessId)) passed++;
                else failures.Add(group.weaknessId + " HIT: " +
                                  group.hit[index]);
            }
            for (var index = 0; index < group.miss.Length; index++)
            {
                var analysis = DissWeaknessAnalyzer.Analyze(group.miss[index],
                    group.profileIndex);
                if (!analysis.WeaknessHit(group.weaknessId)) passed++;
                else failures.Add(group.weaknessId + " MISS: " +
                                  group.miss[index]);
            }
            output.Append(group.weaknessId).Append(' ')
                .Append(passed).Append('/').Append(total)
                .AppendLine(passed == total ? " PASS" : " FAIL");
        }
        output.Append("Remaining failures: ").AppendLine(
            failures.Count.ToString());
        for (var index = 0; index < failures.Count; index++)
            output.Append("- ").AppendLine(failures[index]);
        return output.ToString();
    }
}
