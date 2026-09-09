using System;
using System.Collections.Generic;
using System.Linq;

/// <summary>
/// Rates the authored Rare 808 placements carried by a released master.
/// 0 = restrained/effective, 1 = overused, 2 = missing or stacked badly.
/// </summary>
public static class Track05EightOhEightPolicy
{
    public const int Good = 0;
    public const int TooMany = 1;
    public const int MissingOrMisplaced = 2;

    public static int Evaluate(IEnumerable<float> normalizedPlacements)
    {
        var placements = (normalizedPlacements ?? Array.Empty<float>())
            .Where(value => !float.IsNaN(value) && !float.IsInfinity(value))
            .Select(value => Math.Max(0f, Math.Min(1f, value)))
            .OrderBy(value => value)
            .ToArray();
        if (placements.Length == 0) return MissingOrMisplaced;
        if (placements.Length >= 5) return TooMany;

        // Several one-shots stacked almost on top of each other do not create
        // a clearer drop; they only overload the same moment.
        for (var index = 1; index < placements.Length; index++)
            if (placements[index] - placements[index - 1] < .025f)
                return MissingOrMisplaced;
        return Good;
    }
}
