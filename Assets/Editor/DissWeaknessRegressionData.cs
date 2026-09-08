using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

[Serializable]
public sealed class DissWeaknessRegressionCorpus
{
    public DissWeaknessRegressionGroup[] weaknesses =
        Array.Empty<DissWeaknessRegressionGroup>();
}

[Serializable]
public sealed class DissWeaknessRegressionGroup
{
    public string weaknessId;
    public int profileIndex;
    public string[] hit = Array.Empty<string>();
    public string[] miss = Array.Empty<string>();
}

public static class DissWeaknessRegressionData
{
    public const string RelativePath =
        "Resources/Data/diss_weakness_regression.json";

    public static DissWeaknessRegressionCorpus Load()
    {
        var path = Path.Combine(Application.dataPath, RelativePath);
        if (!File.Exists(path))
            throw new FileNotFoundException("Diss regression corpus missing.",
                path);
        var corpus = JsonUtility.FromJson<DissWeaknessRegressionCorpus>(
            File.ReadAllText(path));
        if (corpus == null || corpus.weaknesses == null)
            throw new InvalidDataException(
                "Diss regression corpus JSON is invalid.");
        return corpus;
    }

    public static DissWeaknessRegressionGroup Find(
        DissWeaknessRegressionCorpus corpus, string weaknessId)
    {
        for (var index = 0; index < corpus.weaknesses.Length; index++)
            if (string.Equals(corpus.weaknesses[index].weaknessId,
                    weaknessId, StringComparison.OrdinalIgnoreCase))
                return corpus.weaknesses[index];
        return null;
    }
}
