using System;
using System.Collections.Generic;

public sealed class ReactionRandomContext
{
    private readonly Random random;

    public ReactionRandomContext(int seed)
    {
        random = new Random(seed);
    }

    public double Value() => random.NextDouble();
    public bool Chance(float chance) => Value() < Math.Max(0f, Math.Min(1f, chance));
    public int Range(int minimum, int maximumExclusive) =>
        maximumExclusive <= minimum ? minimum : random.Next(minimum, maximumExclusive);
    public float Range(float minimum, float maximum) =>
        minimum + (maximum - minimum) * (float)Value();

    public T Pick<T>(IReadOnlyList<T> values)
    {
        if (values == null || values.Count == 0) return default;
        return values[Range(0, values.Count)];
    }

    public string PickWeighted(IReadOnlyList<NamedWeight> weights,
        Func<NamedWeight, float> modifier = null)
    {
        if (weights == null || weights.Count == 0) return "";
        var total = 0f;
        for (var i = 0; i < weights.Count; i++)
            total += Math.Max(0f, weights[i].weight *
                (modifier == null ? 1f : modifier(weights[i])));
        if (total <= 0f) return weights[0].id;
        var cursor = (float)Value() * total;
        for (var i = 0; i < weights.Count; i++)
        {
            cursor -= Math.Max(0f, weights[i].weight *
                (modifier == null ? 1f : modifier(weights[i])));
            if (cursor < 0f) return weights[i].id;
        }
        return weights[weights.Count - 1].id;
    }
}

public static class ChaosStableHash
{
    public static int Of(string value)
    {
        unchecked
        {
            uint hash = 2166136261;
            var source = value ?? "";
            for (var i = 0; i < source.Length; i++)
            {
                hash ^= source[i];
                hash *= 16777619;
            }
            return (int)hash;
        }
    }
}

[Serializable]
public sealed class ChaosGenerationOptions
{
    public bool useFixedSeed;
    public int fixedSeed;
    public bool forceChaosLevel;
    public ChaosLevel chaosLevel;
    public bool forceTheme;
    public ReleaseTheme theme;
    public bool forceOutcome;
    public ReleaseOutcomeType outcome;
    public bool forceCoverMode;
    public CoverInterpretationMode coverMode;
}
