using System;

[Serializable]
public struct MelodyAttributes
{
    public int groove;
    public int emotion;
    public int catchy;

    public MelodyAttributes(int groove, int emotion, int catchy)
    {
        this.groove = groove;
        this.emotion = emotion;
        this.catchy = catchy;
    }
}

[Serializable]
public sealed class MelodyAttributeInput
{
    public int noteCount;
    public int occupiedSteps;
    public float drumAlignment;
    public float repetition;
    public float pitchRange;
    // DEEP, DARK, STEADY, BRIGHT, AIRY.
    public float[] pitchShares = new float[5];
}

/// <summary>
/// Converts authored melody evidence into identity attributes. Every rule is
/// deterministic and deliberately trades at least one quality against another;
/// there is no universally best melody layout.
/// </summary>
public static class MelodyAttributePolicy
{
    // Region modifiers follow the design language shown directly in the UI.
    //             DEEP   DARK  STEADY BRIGHT AIRY
    private static readonly float[] GrooveByPitch = { 10f, 5f, 15f, 0f, -5f };
    private static readonly float[] EmotionByPitch = { 10f, 15f, -5f, 5f, 15f };
    private static readonly float[] CatchyByPitch = { -10f, -5f, 5f, 10f, 5f };

    public static MelodyAttributes Evaluate(MelodyAttributeInput input)
    {
        if (input == null || input.noteCount <= 0)
            return new MelodyAttributes(0, 0, 0);

        var groove = 55f;
        var emotion = 55f;
        var catchy = 55f;
        var shareTotal = 0f;
        if (input.pitchShares != null)
            for (var pitch = 0; pitch < Math.Min(5, input.pitchShares.Length); pitch++)
                shareTotal += Math.Max(0f, input.pitchShares[pitch]);
        if (shareTotal <= 0f) shareTotal = 1f;

        for (var pitch = 0; pitch < 5; pitch++)
        {
            var share = input.pitchShares != null && pitch < input.pitchShares.Length
                ? Math.Max(0f, input.pitchShares[pitch]) / shareTotal : 0f;
            groove += GrooveByPitch[pitch] * share;
            emotion += EmotionByPitch[pitch] * share;
            catchy += CatchyByPitch[pitch] * share;
        }

        var alignment = Clamp01(input.drumAlignment);
        var repetition = Clamp01(input.repetition);
        var range = Clamp01(input.pitchRange);
        var manyNotes = Clamp01((input.noteCount - 5f) / 5f);
        var whitespace = Clamp01(1f - input.occupiedSteps / 16f);

        // Starts near drum hits tighten the pocket without inventing emotion.
        groove += alignment * 15f;

        // Repetition makes a hook easier to remember, at the cost of nuance.
        groove += repetition * 5f;
        emotion -= repetition * 5f;
        catchy += repetition * 20f;

        // Wide pitch movement is expressive but harder to lock to the grid.
        groove -= range * 10f;
        emotion += range * 20f;
        catchy += range * 5f;

        // Busy phrases move, but their individual hook becomes less legible.
        groove += manyNotes * 10f;
        emotion += manyNotes * 5f;
        catchy -= manyNotes * 15f;

        // Space exposes a motif. It also removes some rhythmic propulsion.
        groove -= whitespace * 5f;
        emotion += whitespace * 5f;
        catchy += whitespace * 15f;

        return new MelodyAttributes(ClampScore(groove), ClampScore(emotion),
            ClampScore(catchy));
    }

    private static float Clamp01(float value)
    {
        return Math.Max(0f, Math.Min(1f, value));
    }

    private static int ClampScore(float value)
    {
        return Math.Max(0, Math.Min(100, (int)Math.Round(value)));
    }
}
