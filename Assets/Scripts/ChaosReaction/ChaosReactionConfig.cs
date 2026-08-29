using System;
using System.Collections.Generic;
using UnityEngine;

[Serializable]
public sealed class ChaosLevelConfig
{
    public string level;
    public float maxChaos;
    public float noneThemeChance;
    public float fakeGenreChance;
    public float titleCorruptionChance;
    public float threadChance;
    public float themeReferenceMin;
    public float themeReferenceMax;
}

[Serializable]
public sealed class NamedWeight
{
    public string id;
    public float weight;
}

[Serializable]
public sealed class ChaosWeightTable
{
    public string level;
    public List<NamedWeight> weights = new List<NamedWeight>();
}

[Serializable]
public sealed class OutcomeModifier
{
    public string outcome;
    public float commentMultiplier = 1f;
    public List<NamedWeight> archetypeMultipliers = new List<NamedWeight>();
}

[Serializable]
public sealed class ThemeFeatureWeight
{
    public string feature;
    public string theme;
    public float multiplier = 1f;
}

[Serializable]
public sealed class ChaosReactionConfig
{
    public int version = 1;
    public int minimumComments = 2;
    public int maximumComments = 30;
    public int recentMemoryLimit = 16;
    public float callbackChanceMin = .10f;
    public float callbackChanceMax = .30f;
    public float featureCommentChanceMin = .25f;
    public float featureCommentChanceMax = .45f;
    public float maximumMemeChance = .20f;
    public float maximumCultChance = .08f;
    public List<ChaosLevelConfig> levels = new List<ChaosLevelConfig>();
    public List<ChaosWeightTable> outcomes = new List<ChaosWeightTable>();
    public List<ChaosWeightTable> archetypes = new List<ChaosWeightTable>();
    public List<ChaosWeightTable> coverModes = new List<ChaosWeightTable>();
    public List<OutcomeModifier> outcomeModifiers = new List<OutcomeModifier>();
    public List<ThemeFeatureWeight> themeFeatureWeights = new List<ThemeFeatureWeight>();

    public ChaosLevelConfig ForLevel(ChaosLevel level) =>
        levels.Find(item => string.Equals(item.level, level.ToString(),
            StringComparison.OrdinalIgnoreCase));

    public List<NamedWeight> OutcomeWeights(ChaosLevel level) =>
        FindTable(outcomes, level);

    public List<NamedWeight> ArchetypeWeights(ChaosLevel level) =>
        FindTable(archetypes, level);

    public List<NamedWeight> CoverModeWeights(ChaosLevel level) =>
        FindTable(coverModes, level);

    public OutcomeModifier ForOutcome(ReleaseOutcomeType outcome) =>
        outcomeModifiers.Find(item => string.Equals(item.outcome,
            outcome.ToString(), StringComparison.OrdinalIgnoreCase));

    private static List<NamedWeight> FindTable(List<ChaosWeightTable> tables,
        ChaosLevel level)
    {
        var table = tables.Find(item => string.Equals(item.level,
            level.ToString(), StringComparison.OrdinalIgnoreCase));
        return table?.weights ?? new List<NamedWeight>();
    }

    public void Validate()
    {
        if (levels == null || levels.Count != 6)
            throw new InvalidOperationException("Chaos config requires six level definitions.");
        foreach (ChaosLevel level in Enum.GetValues(typeof(ChaosLevel)))
        {
            if (ForLevel(level) == null || OutcomeWeights(level).Count == 0 ||
                ArchetypeWeights(level).Count == 0 || CoverModeWeights(level).Count == 0)
                throw new InvalidOperationException("Incomplete chaos config for " + level + ".");
        }
    }
}

public static class ChaosReactionConfigLoader
{
    public const string ResourcePath = "ChaosReaction/chaos_reaction_config";

    public static ChaosReactionConfig Load()
    {
        var asset = Resources.Load<TextAsset>(ResourcePath);
        if (asset == null)
            throw new InvalidOperationException("Missing Resources/" + ResourcePath + ".json");
        var config = JsonUtility.FromJson<ChaosReactionConfig>(asset.text);
        if (config == null) throw new InvalidOperationException("Invalid chaos reaction config JSON.");
        config.Validate();
        return config;
    }
}
