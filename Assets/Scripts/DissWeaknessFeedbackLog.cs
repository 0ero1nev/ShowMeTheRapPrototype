using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

public static class DissWeaknessFeedbackLog
{
    [Serializable]
    private sealed class CaseRecord
    {
        public string text;
        public string weaknessId;
        public float finalScore;
        public string result;
        public float ruleScore;
        public float conceptScore;
        public float exampleScore;
        public float aiScore;
        public string bestWindow;
        public bool hasExpectedResult;
        public bool expectedHit;
        public string timestamp;
    }

    [Serializable]
    private sealed class TrainingCaseCollection
    {
        public List<CaseRecord> cases = new List<CaseRecord>();
    }

    public static void RecordAnalysis(DissVerseAnalysis analysis)
    {
        if (!Enabled || analysis == null) return;
        for (var index = 0; index < analysis.weaknessMatches.Count; index++)
            Append("DissWeaknessCases.jsonl", Create(analysis.sourceText,
                analysis.weaknessMatches[index], false, false));
    }

    public static void RecordCorrection(string text,
        WeaknessMatchResult match, bool expectedHit)
    {
        if (!Enabled || match == null) return;
        SaveCorrection(Create(text, match, true, expectedHit));
    }

    private static bool Enabled => Application.isEditor || Debug.isDebugBuild;

    private static CaseRecord Create(string text, WeaknessMatchResult match,
        bool hasExpected, bool expected)
    {
        return new CaseRecord
        {
            text = text ?? string.Empty,
            weaknessId = match.weaknessId,
            finalScore = match.finalScore,
            result = match.state.ToString(),
            ruleScore = match.legacyRuleScore,
            conceptScore = match.conceptScore,
            exampleScore = match.exampleScore,
            aiScore = match.aiScore,
            bestWindow = match.bestWindow,
            hasExpectedResult = hasExpected,
            expectedHit = expected,
            timestamp = DateTime.UtcNow.ToString("o")
        };
    }

    private static void Append(string fileName, CaseRecord record)
    {
        try
        {
            var directory = Path.Combine(Application.persistentDataPath,
                "Debug");
            Directory.CreateDirectory(directory);
            File.AppendAllText(Path.Combine(directory, fileName),
                JsonUtility.ToJson(record) + Environment.NewLine);
        }
        catch (Exception exception)
        {
            Debug.LogWarning("[DISS WEAKNESS] Feedback log failed: " +
                             exception.Message);
        }
    }

    private static void SaveCorrection(CaseRecord record)
    {
        try
        {
            var directory = Path.Combine(Application.persistentDataPath,
                "Debug");
            Directory.CreateDirectory(directory);
            var path = Path.Combine(directory,
                "DissWeaknessTrainingCases.json");
            var collection = File.Exists(path)
                ? JsonUtility.FromJson<TrainingCaseCollection>(
                    File.ReadAllText(path))
                : new TrainingCaseCollection();
            if (collection == null) collection = new TrainingCaseCollection();
            collection.cases.Add(record);
            File.WriteAllText(path, JsonUtility.ToJson(collection, true));
        }
        catch (Exception exception)
        {
            Debug.LogWarning("[DISS WEAKNESS] Correction log failed: " +
                             exception.Message);
        }
    }
}
