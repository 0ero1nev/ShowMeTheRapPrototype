using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEngine;

/// <summary>
/// Turns lyric text evidence into 8-dim vibe contributions. This never
/// touches VibeProfileResolver — it is a separate, semantic evidence source
/// that only participates when the text actually says something
/// (LyricMeaningConfidence gate lives in VocalExpressionProfile).
/// </summary>
public static class LyricsVibeResolver
{
    private sealed class Lane
    {
        public readonly string name;
        public readonly float floor;
        public readonly float ceiling;
        public readonly string[] concepts;

        public Lane(string name, float floor, float ceiling,
            params string[] concepts)
        {
            this.name = name;
            this.floor = floor;
            this.ceiling = ceiling;
            this.concepts = concepts;
        }
    }

    // Concept ids must match LyricsDNAAnalyzer's Concepts table. Lane
    // values are ABSOLUTE profile levels (spec example: "lost my way /
    // thinking about yesterday" -> Emotional 80), not small additive
    // nudges — the 50/30/15/5 fusion weights stay untouched.
    private static readonly Lane[] Lanes =
    {
        new Lane("emotional", 45f, 85f,
            "sad", "loneliness", "love", "nostalgic", "failure"),
        new Lane("dreamy", 40f, 75f,
            "dream", "nostalgic", "hopeful", "love"),
        new Lane("dark", 35f, 65f,
            "sad", "struggle", "failure", "violence"),
        new Lane("aggressive", 40f, 80f,
            "angry", "violence", "self_expression", "commercial"),
        new Lane("oldSchool", 30f, 60f,
            "street", "nostalgic", "struggle"),
        new Lane("catchy", 35f, 70f,
            "self_expression", "commercial", "success", "hopeful")
        // Energetic/digital are performance-and-effect lanes: lyrics don't
        // decide them.
    };

    public sealed class Result
    {
        public VibeProfile vibe = new VibeProfile();
        public readonly List<string> evidence = new List<string>();
    }

    /// <summary>
    /// Chooses which text a captured take is analyzed against: the first
    /// non-blank source wins. Callers pass sources best-first (live notebook
    /// draft, task's committed lyric, fresh recognition of this take, then
    /// whatever the file already saved). Never lets an empty or stale
    /// session field erase a real draft and sink the take back to the
    /// performance-only fallback.
    /// </summary>
    public static string ResolveCapturedDraftFromSources(
        params string[] sources)
    {
        foreach (var source in sources ?? Array.Empty<string>())
            if (!string.IsNullOrWhiteSpace(source)) return source;
        return "";
    }

    public static string ResolveCapturedDraft(string sessionLyrics,
        string savedDraft)
    {
        return ResolveCapturedDraftFromSources(sessionLyrics, savedDraft);
    }

    public static Result Evaluate(LyricsDNAAnalysis analysis,
        string text)
    {
        var result = new Result();
        if (analysis == null) return result;
        var dna = analysis.dna;
        var values = new float[8];
        foreach (var lane in Lanes)
        {
            var best = 0f;
            string bestConcept = null;
            foreach (var concept in lane.concepts)
            {
                var value = dna.Get(concept);
                if (value <= best) continue;
                best = value;
                bestConcept = concept;
            }
            if (best <= 0f) continue;
            var dimension = Array.FindIndex(new[] { "emotional", "dreamy",
                    "dark", "energetic", "aggressive", "catchy", "digital",
                    "oldSchool" },
                name => name == lane.name);
            if (dimension < 0) continue;
            var contribution = Mathf.Lerp(lane.floor, lane.ceiling,
                Mathf.Clamp01(best / 100f));
            values[dimension] = Mathf.Max(values[dimension], contribution);
            result.evidence.Add(
                $"{bestConcept} +{contribution:0}");
        }

        // Structural hook evidence: short, repeated lines read catchy
        // regardless of concept hits.
        var lines = (text ?? "").Split(new[] { '\n', '\r' },
            StringSplitOptions.RemoveEmptyEntries);
        var distinct = lines.Distinct().Count();
        if (lines.Length >= 3 && distinct <= Mathf.Ceil(lines.Length * .6f))
        {
            values[5] = Mathf.Max(values[5], 55f);
            result.evidence.Add("repeated-hook 55");
        }

        // Pain shades into aggression even without an angry word — anger
        // is one of the ways hurt expresses itself. Capped low so a sad
        // lyric still reads sad first (emo rap sits around ~30 here).
        values[4] = Mathf.Max(values[4],
            Mathf.Min(30f, values[0] * .22f + values[2] * .18f));

        result.vibe = new VibeProfile
        {
            emotional = values[0], dreamy = values[1], dark = values[2],
            energetic = values[3], aggressive = values[4], catchy = values[5],
            digital = values[6], oldSchool = values[7]
        };
        return result;
    }
}

/// <summary>
/// Vocal vibe model: the lyrics decide the song's style direction, the
/// delivered performance decides how strongly that direction is expressed.
/// There is no weighted average of parallel lanes any more — the final
/// profile is the lyric direction scaled by an expression multiplier, with
/// the voice changer allowed only a small decoration that can never flip
/// the lyric's main direction. Without a valid lyric the delivery itself
/// becomes the direction (meme/freestyle channel), with the semantic lanes
/// capped so shouted nonsense can never fake deep emotion.
/// </summary>
public static class VocalPerformanceQuality
{
    // The lyric owns the persona, so even the weakest delivery keeps 55%
    // of its direction; a full-strength performance releases it whole.
    public const float MinMultiplier = .55f;
    public const float MaxMultiplier = 1f;

    /// <summary>
    /// Expression quality 0-100 from the take's measured delivery: diction
    /// carries the most "quality" signal, energy/rhythm/flow the delivery
    /// drive, recorded emotion the least (it is a mood, not a skill).
    /// </summary>
    public static float Evaluate(float energy, float emotion, float clarity,
        float rhythm, float flow)
    {
        return Mathf.Clamp(
            energy * .20f + emotion * .15f + clarity * .25f +
            rhythm * .20f + flow * .20f, 0f, 100f);
    }

    /// <summary>Quality 0-100 maps to the 0.4-1.0 intensity multiplier:
    /// a weak take keeps the style direction at 40% strength, a strong
    /// take releases it in full.</summary>
    public static float MultiplierFor(float quality)
    {
        return Mathf.Lerp(MinMultiplier, MaxMultiplier,
            Mathf.Clamp01(quality / 100f));
    }
}

/// <summary>
/// The 8-dim style direction derived from the lyric text. This is the
/// "what the song is about" half of the vocal vibe; a direction derived
/// from a meaningful lyric is authoritative, otherwise callers fall back
/// to a delivery-derived direction.
/// </summary>
public static class LyricsVibeDirection
{
    public const float ValidConfidence = VocalExpressionProfile
        .LyricsLeadThreshold;

    public static VibeProfile Resolve(LyricsDNAAnalysis analysis,
        string text)
    {
        return LyricsVibeResolver.Evaluate(analysis, text).vibe;
    }

    public static bool IsValid(LyricsDNAAnalysis analysis)
    {
        return analysis != null &&
               analysis.meaningConfidence >= ValidConfidence;
    }
}

public sealed class VocalExpressionProfile
{
    public const float LyricsLeadThreshold = 60f;

    // Lyric-derived direction (authoritative when the confidence clears
    // the lead threshold).
    public VibeProfile lyricsVibe = new VibeProfile();
    public float lyricMeaningConfidence;

    // Measured delivery: drives expression quality, and becomes the
    // fallback direction when the lyrics carry no valid meaning.
    public float energyScore;
    public float emotionScore;
    public float clarityScore;
    public float rhythmScore;
    public float flowScore;
    public float vocalDensity;

    // Voice changer decoration (small, capped, direction-locked).
    public VibeProfile effectModifier = new VibeProfile();

    public bool LyricLed => lyricMeaningConfidence >= LyricsLeadThreshold;

    // Music never reads as an absolute zero: dimensions the lyric (and the
    // delivery) do not express keep a low living floor instead of 0.
    public const float UnexpressedBaseline = 12f;

    public float ExpressionQuality()
    {
        return VocalPerformanceQuality.Evaluate(energyScore, emotionScore,
            clarityScore, rhythmScore, flowScore);
    }

    public float ExpressionMultiplier()
    {
        return VocalPerformanceQuality.MultiplierFor(ExpressionQuality());
    }

    /// <summary>FinalVibe = LyricsDirection × ExpressionMultiplier, then
    /// the changer modifier is added inside its cap under soft genre
    /// protection: a light effect touch cannot push another dimension past
    /// the direction's lead (top − 5), heavy use earns up to +15 over it —
    /// surprises stay possible, rewrites do not.</summary>
    public VibeProfile Fuse()
    {
        var direction = (LyricLed ? lyricsVibe
            : PerformanceFallbackDirection()).ToArray();
        var multiplier = ExpressionMultiplier();
        var cap = VoiceChangerVibePolicy.CapFor(
            VoiceChangerVibePolicy.CurrentTier);
        var modifier = effectModifier.ToArray();
        var fused = new float[8];
        var effectIntensity = 0f;
        for (var dimension = 0; dimension < 8; dimension++)
        {
            var tint = Mathf.Clamp(modifier[dimension], -cap, cap);
            effectIntensity = Mathf.Max(effectIntensity,
                Mathf.Abs(tint) / Mathf.Max(1f, cap));
            fused[dimension] = Mathf.Clamp(
                direction[dimension] * multiplier + tint, 0f, 100f);
        }

        // Baseline: an unexpressed axis stays alive instead of hitting 0.
        for (var dimension = 0; dimension < 8; dimension++)
            fused[dimension] = Mathf.Max(fused[dimension],
                UnexpressedBaseline);

        // Soft genre protection: how far a non-lead dimension may rise
        // above the lead scales with how much effect the player used
        // (light touch: lead − 5 … maxed changer: lead + 15). The lyric's
        // own scaled value is never clamped away.
        var top = TopDimension(direction);
        var allowedMax = fused[top] + Mathf.Lerp(-5f, 15f, effectIntensity);
        for (var dimension = 0; dimension < 8; dimension++)
        {
            if (dimension == top) continue;
            if (fused[dimension] > allowedMax)
                fused[dimension] = Mathf.Max(allowedMax,
                    direction[dimension] * multiplier);
        }

        // Gibberish guard on the fallback path: shouted nonsense keeps the
        // meme/experimental lanes open but can never read as deep emotion.
        if (!LyricLed)
        {
            fused[0] = Mathf.Min(fused[0], 40f);
            fused[1] = Mathf.Min(fused[1], 30f);
            fused[7] = Mathf.Min(fused[7], 30f);
        }

        return new VibeProfile
        {
            emotional = fused[0], dreamy = fused[1], dark = fused[2],
            energetic = fused[3], aggressive = fused[4], catchy = fused[5],
            digital = fused[6], oldSchool = fused[7]
        };
    }

    /// <summary>No valid lyric: the delivery itself names the direction
    /// (freestyle/meme channel), using the measured performance axes.</summary>
    private VibeProfile PerformanceFallbackDirection()
    {
        return new VibeProfile
        {
            energetic = Mathf.Clamp(energyScore * .86f, 0f, 100f),
            aggressive = Mathf.Clamp(35f + flowScore * .55f, 0f, 100f),
            catchy = Mathf.Clamp(vocalDensity * .55f, 0f, 100f),
            emotional = Mathf.Max(emotionScore * .34f, energyScore * .18f),
            dark = Mathf.Clamp(emotionScore * .22f, 0f, 100f)
        };
    }

    private static int TopDimension(float[] values)
    {
        var top = 0;
        for (var dimension = 1; dimension < values.Length; dimension++)
            if (values[dimension] > values[top]) top = dimension;
        return top;
    }

    public string BuildDebugReport(LyricsVibeResolver.Result lyrics,
        string performanceSummary)
    {
        var report = new StringBuilder("[Vocal Vibe Debug]\n");
        report.Append("Lyric Direction: ")
            .AppendLine(LyricLed ? "LYRIC-LED" : "PERFORMANCE FALLBACK");
        report.Append("Lyrics Confidence: ")
            .AppendLine(lyricMeaningConfidence.ToString("0"));
        if (lyrics != null && lyrics.evidence.Count > 0)
            report.Append("Lyrics Evidence: ")
                .AppendLine(string.Join(", ", lyrics.evidence));
        report.Append("Performance: ").AppendLine(performanceSummary ?? "");
        report.Append("Expression Quality: ")
            .Append(ExpressionQuality().ToString("0"))
            .Append(" × Multiplier ")
            .AppendLine(ExpressionMultiplier().ToString("0.00"));
        var fused = Fuse();
        report.Append("Final:\n");
        report.Append("EMOTIONAL ").AppendLine(fused.emotional.ToString("0"));
        report.Append("DREAMY ").AppendLine(fused.dreamy.ToString("0"));
        report.Append("DARK ").AppendLine(fused.dark.ToString("0"));
        report.Append("ENERGETIC ").AppendLine(fused.energetic.ToString("0"));
        report.Append("AGGRESSIVE ").AppendLine(fused.aggressive.ToString("0"));
        report.Append("CATCHY ").AppendLine(fused.catchy.ToString("0"));
        report.Append("DIGITAL ").AppendLine(fused.digital.ToString("0"));
        report.Append("OLDSCHOOL ").AppendLine(fused.oldSchool.ToString("0"));
        return report.ToString();
    }
}

/// <summary>Spec entry point: compose the final vocal vibe from the
/// expression profile (direction × multiplier + capped decoration).</summary>
public static class FinalVocalVibe
{
    public static VibeProfile Compose(VocalExpressionProfile expression)
    {
        return expression == null ? new VibeProfile() : expression.Fuse();
    }
}
