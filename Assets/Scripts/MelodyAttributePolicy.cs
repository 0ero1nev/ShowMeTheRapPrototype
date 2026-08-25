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
public struct SoundTimbreAttributes
{
    // All four fields use a 0-100 scale. 50 is neutral for the three musical
    // traits, while meme is an additive novelty signal with 0 as its default.
    public int rhythm;
    public int emotion;
    public int memorability;
    public int meme;

    public SoundTimbreAttributes(int rhythm, int emotion, int memorability,
        int meme)
    {
        this.rhythm = ClampScore(rhythm);
        this.emotion = ClampScore(emotion);
        this.memorability = ClampScore(memorability);
        this.meme = ClampScore(meme);
    }

    private static int ClampScore(int value)
    {
        return Math.Max(0, Math.Min(100, value));
    }
}

[Serializable]
public sealed class SampleTimbreEvidence
{
    public float duration;
    public float transientDensity;
    public float tonalConfidence;
    public float zeroCrossingComplexity;
    public float dynamicContrast;
}

/// <summary>
/// Turns measurable properties of a microphone sample into the same timbre
/// fields used by authored instruments. This does not try to identify semantic
/// content; it treats short, sharp and acoustically unusual sounds as stronger
/// meme candidates.
/// </summary>
public static class SoundTimbreAttributePolicy
{
    public static SoundTimbreAttributes Evaluate(SampleTimbreEvidence input)
    {
        if (input == null)
            return new SoundTimbreAttributes(50, 50, 50, 0);

        var transient = Clamp01(input.transientDensity);
        var tonal = Clamp01(input.tonalConfidence);
        var complexity = Clamp01(input.zeroCrossingComplexity);
        var contrast = Clamp01(input.dynamicContrast);
        var shortness = 1f - Clamp01((input.duration - .15f) / 2.85f);
        var unusual = Math.Max(complexity, 1f - tonal);

        var rhythm = 40f + transient * 42f + contrast * 14f;
        var emotion = 40f + tonal * 38f +
                      (1f - complexity) * 12f;
        var memorability = 38f + shortness * 16f + transient * 16f +
                           contrast * 18f + unusual * 12f;
        var meme = (shortness * .30f + transient * .25f +
                    contrast * .25f + unusual * .20f) * 100f - 25f;

        return new SoundTimbreAttributes(ClampScore(rhythm),
            ClampScore(emotion), ClampScore(memorability), ClampScore(meme));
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
    public bool hasTimbreAttributes;
    public SoundTimbreAttributes timbreAttributes;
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

        if (input.hasTimbreAttributes)
        {
            // Authored and sampled timbres share this path. Musical fields are
            // centered at 50; meme is an additional memorability boost so a
            // meme sound can make an otherwise identical motif more distinctive.
            groove += (input.timbreAttributes.rhythm - 50f) * .16f;
            emotion += (input.timbreAttributes.emotion - 50f) * .16f;
            catchy += (input.timbreAttributes.memorability - 50f) * .16f;
            catchy += input.timbreAttributes.meme * .12f;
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
