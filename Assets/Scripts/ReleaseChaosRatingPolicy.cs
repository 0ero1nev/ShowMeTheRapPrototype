using System;

/// <summary>
/// Keeps production quality and audience reaction as separate axes. Chaos can
/// make a master fail as a release while still making the audience curious,
/// amused, divided, or oddly loyal.
/// </summary>
public static class ReleaseChaosRatingPolicy
{
    public static int Apply(int rating, float chaos)
    {
        rating = Math.Max(20, Math.Min(100, rating));
        if (float.IsNaN(chaos) || chaos < 35f)
            return rating;

        // Reuse the existing MixCulture bands. Medium chaos is a C-level
        // production problem; heavy chaos is a D-level production problem.
        // The comment system remains free to treat either one as a meme or an
        // accidental hit.
        if (chaos >= 75f)
            return Math.Min(rating, 34);
        if (chaos >= 55f)
            return Math.Min(rating, 57);

        // Light chaos should be felt without making every unusual mix fail.
        return Math.Max(20, rating - 4);
    }
}
