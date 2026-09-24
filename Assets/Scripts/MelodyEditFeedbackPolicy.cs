using UnityEngine;

/// <summary>
/// Edit-result feedback: after every Add/Remove/Move/ChangePitch the boss
/// may comment on what the edit DID — FinalCraft delta reads as quality
/// (more/less complete), Groove/Emotion/Catchy deltas read as direction
/// shifts (never as good or bad). This is a report of the outcome only: no
/// candidate scanning, no "put a note here" advice, no automatic edits.
/// </summary>
public static class MelodyEditFeedbackPolicy
{
    public const int CraftDeltaThreshold = 4;
    public const int DirectionDeltaThreshold = 6;
    // Once the melody is already polished (craft 80+), the boss gets pickier
    // and quieter — bigger deltas required, and the caller may skip every
    // other qualifying event.
    public const int HighCraftThreshold = 80;
    public const int HighCraftCraftDelta = 5;
    public const int HighCraftDirectionDelta = 7;

    public sealed class Result
    {
        public bool speak;
        public bool craftChanged;
        public bool craftImproved;
        public int craftDelta;
        public bool directionChanged;
        public int directionAxis = -1; // 0 groove, 1 emotion, 2 catchy
        public int directionDelta;
        public bool directionRising;
    }

    public static Result Evaluate(int beforeCraft, int afterCraft,
        int beforeGroove, int beforeEmotion, int beforeCatchy,
        int afterGroove, int afterEmotion, int afterCatchy)
    {
        var highCraft = afterCraft >= HighCraftThreshold;
        var craftThreshold = highCraft
            ? HighCraftCraftDelta : CraftDeltaThreshold;
        var directionThreshold = highCraft
            ? HighCraftDirectionDelta : DirectionDeltaThreshold;

        var deltas = new[]
        {
            afterGroove - beforeGroove,
            afterEmotion - beforeEmotion,
            afterCatchy - beforeCatchy
        };
        var result = new Result();
        result.craftDelta = afterCraft - beforeCraft;
        result.craftChanged = Mathf.Abs(result.craftDelta) >= craftThreshold;
        result.craftImproved = result.craftDelta > 0;

        for (var axis = 0; axis < 3; axis++)
            if (Mathf.Abs(deltas[axis]) > Mathf.Abs(result.directionDelta))
            {
                result.directionAxis = axis;
                result.directionDelta = deltas[axis];
            }
        result.directionChanged =
            Mathf.Abs(result.directionDelta) >= directionThreshold;
        result.directionRising = result.directionDelta > 0;
        result.speak = result.craftChanged || result.directionChanged;
        return result;
    }
}
