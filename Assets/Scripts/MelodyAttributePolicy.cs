using System;
using UnityEngine;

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

public enum MelodyTimbreGrade
{
    Standard,  // 普通
    Quality,   // 不错
    Premium    // 高级
}

[Serializable]
public struct SoundTimbreAttributes
{
    // All four fields use a 0-100 scale. 50 is neutral for the three musical
    // traits, while meme is an additive novelty signal with 0 as its default.
    // TimbreQuality is the single continuous quality truth; the visible
    // grade is derived from it and never stored separately. Quality no
    // longer feeds Melody Craft — it gates how strong the timbre's hidden
    // vibe strengths can be.
    public int rhythm;
    public int emotion;
    public int memorability;
    public int meme;
    public int timbreQuality;
    // Hidden 8-dim vibe identity (order matches VibeProfile.ToArray):
    // emotional, dreamy, dark, energetic, aggressive, catchy, digital,
    // oldSchool. Authored per timbre — premium timbres get 2-3 strong
    // lanes inside their grade band, never all eight high.
    public float[] timbreVibe;

    public SoundTimbreAttributes(int rhythm, int emotion, int memorability,
        int meme, int timbreQuality = 55, float[] timbreVibe = null)
    {
        this.rhythm = ClampScore(rhythm);
        this.emotion = ClampScore(emotion);
        this.memorability = ClampScore(memorability);
        this.meme = ClampScore(meme);
        this.timbreQuality = ClampScore(timbreQuality);
        this.timbreVibe = timbreVibe;
    }

    public MelodyTimbreGrade grade => MelodyTimbreVibePolicy.GradeFor(
        timbreQuality);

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
        // Player-sampled timbres earn quality from the same evidence: tonal
        // clarity and dynamics read as production value. Range 35-85 — a
        // homemade sample never outruns authored premium gear.
        var quality = 42f + tonal * 22f + contrast * 18f + transient * 8f;

        // Hidden vibe identity from the same evidence: tonal clarity reads
        // emotional/dreamy, transients read energetic, acoustic oddity
        // reads digital, punchy shortness reads catchy. Strong lanes cap by
        // the derived grade band so a homemade sample never outclasses
        // authored premium timbres.
        var grade = MelodyTimbreVibePolicy.GradeFor(
            Mathf.RoundToInt(quality));
        var strongCap = grade == MelodyTimbreGrade.Premium ? 85f
            : grade == MelodyTimbreGrade.Quality ? 70f : 60f;
        var vibe = new[]
        {
            35f + tonal * 35f,                            // emotional
            30f + tonal * 28f + (1f - complexity) * 12f,  // dreamy
            20f + (1f - tonal) * 22f,                     // dark
            25f + transient * 40f,                        // energetic
            15f + contrast * 20f + (1f - tonal) * 15f,    // aggressive
            30f + shortness * 25f + contrast * 20f,       // catchy
            15f + unusual * 40f,                          // digital
            18f + (1f - complexity) * 18f                 // oldSchool
        };
        for (var index = 0; index < vibe.Length; index++)
            vibe[index] = Mathf.Min(vibe[index], strongCap);

        return new SoundTimbreAttributes(ClampScore(rhythm),
            ClampScore(emotion), ClampScore(memorability), ClampScore(meme),
            ClampScore(quality), vibe);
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
    // Drum-pattern evidence for the Groove direction (all counts over the
    // 16-step grid; zeros leave Groove unchanged).
    public int kickHits;
    public int snareHits;
    public int hatHits;
    public int backbeatZonesCovered; // 0-2 (steps 4-7 / 12-15)
    public float dominantTrackShare; // 0-1 share of the busiest drum track
    public float snareSpacingStability; // 0-1 regularity of snare spacing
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

        // Drum-pattern evidence: rhythm anchor, backbeat support, hat motion
        // and track balance. Bands, not checkboxes — a single kick parked on
        // step 1 earns little; a spread pattern earns the full ~15.
        groove += DrumGrooveEvidence(input.kickHits, input.snareHits,
            input.hatHits, input.backbeatZonesCovered,
            input.dominantTrackShare,
            input.snareSpacingStability) * 15f;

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

    private static float Band(float value, float zeroLow, float fullLow,
        float fullHigh, float zeroHigh)
    {
        if (value <= zeroLow || value >= zeroHigh) return 0f;
        if (value < fullLow) return (value - zeroLow) / (fullLow - zeroLow);
        return value <= fullHigh
            ? 1f
            : 1f - (value - fullHigh) / (zeroHigh - fullHigh);
    }

    /// <summary>
    /// 0-1 groove evidence from the drum pattern itself. Every axis is a
    /// continuous curve — no density threshold zeroes a track out. Classic
    /// backbeat placement is the easy path to full support, but a regular
    /// non-classic snare pattern earns nearly as much through its spacing
    /// consistency; only scattered, unpredictable snares score low.
    /// </summary>
    public static float DrumGrooveEvidence(int kickHits, int snareHits,
        int hatHits, int backbeatZonesCovered, float dominantTrackShare,
        float snareSpacingStability)
    {
        var c = DrumGrooveComponents(kickHits, snareHits, hatHits,
            backbeatZonesCovered, dominantTrackShare, snareSpacingStability);
        return .30f * c.kick + .30f * c.backbeat + .25f * c.hatMotion +
               .15f * c.balance;
    }

    /// <summary>Individual drum-groove axes for callers that need to explain
    /// (bottleneck) rather than just aggregate.</summary>
    public static (float kick, float backbeat, float hatMotion,
        float balance) DrumGrooveComponents(int kickHits, int snareHits,
        int hatHits, int backbeatZonesCovered, float dominantTrackShare,
        float snareSpacingStability)
    {
        if (kickHits + snareHits + hatHits <= 0)
            return (0f, 0f, 0f, 0f);
        var kick = AnchorCurve(kickHits, KickDensityAnchors);
        var classicBackbeat = Band(backbeatZonesCovered,
            .4f, .9f, 2.4f, 3.4f);
        var spacing = Clamp01(snareSpacingStability);
        var backbeat = Mathf.Max(classicBackbeat, .85f * spacing);
        var hatMotion = AnchorCurve(hatHits, HatMotionAnchors);
        var balance = Clamp01((.85f - dominantTrackShare) / .35f);
        return (kick, Clamp01(backbeat), hatMotion, balance);
    }

    // Anchors deliberately have no flat plateau in the working range: every
    // single kick/hat added or removed moves the curve, so drum edits stay
    // perceptible in craft without reintroducing cliffs (adjacent counts
    // differ by only a few points).
    private static readonly Vector2[] KickDensityAnchors =
    {
        new Vector2(0f, 0f), new Vector2(1f, .30f), new Vector2(2f, .55f),
        new Vector2(3f, .72f), new Vector2(4f, .85f), new Vector2(5f, .93f),
        new Vector2(6f, 1f), new Vector2(9f, .95f), new Vector2(10f, .88f),
        new Vector2(11f, .78f), new Vector2(12f, .68f),
        new Vector2(16f, .45f)
    };

    private static readonly Vector2[] HatMotionAnchors =
    {
        new Vector2(0f, 0f), new Vector2(1f, .45f), new Vector2(2f, .75f),
        new Vector2(3f, .84f), new Vector2(4f, .92f), new Vector2(6f, 1f),
        new Vector2(9f, 1f), new Vector2(10f, .98f), new Vector2(11f, .95f),
        new Vector2(12f, .90f), new Vector2(13f, .82f),
        new Vector2(14f, .72f), new Vector2(15f, .60f),
        new Vector2(16f, .48f)
    };

    /// <summary>Piecewise-linear interpolation over sorted anchors.</summary>
    public static float AnchorCurve(float value, Vector2[] anchors)
    {
        if (value <= anchors[0].x) return anchors[0].y;
        for (var index = 1; index < anchors.Length; index++)
        {
            if (value <= anchors[index].x)
            {
                var low = anchors[index - 1];
                var high = anchors[index];
                var t = (value - low.x) / Mathf.Max(.0001f, high.x - low.x);
                return Mathf.Lerp(low.y, high.y, t);
            }
        }
        return anchors[anchors.Length - 1].y;
    }

    private static int ClampScore(float value)
    {
        return Math.Max(0, Math.Min(100, (int)Math.Round(value)));
    }
}
