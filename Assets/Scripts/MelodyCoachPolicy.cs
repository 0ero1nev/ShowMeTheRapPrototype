using UnityEngine;

public enum MelodyCoachAction
{
    None,
    Add,
    Remove,
    MovePitch,
    Shorten,
    Extend
}

/// <summary>
/// A concrete, visually-marked coaching target on the melody grid: which
/// note to touch and what to do with it. The boss copy describes it; the
/// grid overlay highlights it. Pure data — rendering and localization live
/// in the editor UI.
/// </summary>
public sealed class MelodyCoachHint
{
    public MelodyCoachAction action;
    public int pitch;      // target lane (destination lane for MovePitch)
    public int fromPitch;  // MovePitch: the note's current lane
    public int step;       // 0-based start step (UI shows step + 1)
    public int length;     // Add/ghost length; Shorten: resulting length
}

/// <summary>
/// Picks ONE concrete coaching target from the current grid state. Priority:
/// crowded (shorten the longest note) over sparse (add a steady note) over
/// flat (move a note to a neighbouring lane). Never more than one target —
/// the player gets a single clear move, never a checklist.
/// </summary>
public static class MelodyCoachPolicy
{
    public const int CoachHintDurationSeconds = 8;
    public const int AddNoteLength = 2;

    public static MelodyCoachHint Suggest(bool crowded, bool sparse,
        bool flat, int longestStart, int longestPitch, int longestLength,
        int latestStart, int latestPitch, int firstFreeStep)
    {
        if (crowded && longestLength >= 3)
            return new MelodyCoachHint
            {
                action = MelodyCoachAction.Shorten,
                pitch = longestPitch,
                step = longestStart,
                length = Mathf.Max(1, longestLength - 2)
            };

        if (sparse && firstFreeStep >= 0)
            return new MelodyCoachHint
            {
                action = MelodyCoachAction.Add,
                pitch = 2, // STEADY: the neutral writing lane
                step = firstFreeStep,
                length = AddNoteLength
            };

        if (flat && noteExists(latestStart))
            return new MelodyCoachHint
            {
                action = MelodyCoachAction.MovePitch,
                pitch = NeighbourLane(latestPitch),
                fromPitch = latestPitch,
                step = latestStart,
                length = 1
            };

        return null;
    }

    private static bool noteExists(int start) => start >= 0;

    /// <summary>One lane up or down, clamped to the 5-lane grid.</summary>
    public static int NeighbourLane(int pitch)
    {
        if (pitch <= 0) return Mathf.Min(4, pitch + 1);
        if (pitch >= 4) return Mathf.Max(0, pitch - 1);
        return pitch + 1; // moving up (DARK -> STEADY) is the default nudge
    }
}
