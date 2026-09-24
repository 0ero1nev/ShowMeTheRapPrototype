using System.Text;
using UnityEngine;

/// <summary>
/// Melody-timbre vibe expression. Each timbre carries a hidden 8-dim vibe
/// identity; the player's live Melody DNA (Groove/Emotion/Catchy) acts as
/// performance evidence that unlocks how much of that identity is expressed.
/// A premium emotional timbre only reaches 90+ Emotional when the player's
/// melody actually performs emotionally — and the soft gate floor (0.55)
/// keeps the timbre's own character audible even at low expression, instead
/// of erasing it.
/// </summary>
public static class MelodyTimbreVibePolicy
{
    // Grade bands for the single continuous quality truth. The visible
    // grade is always derived, never stored as a second source.
    public const int QualityBandFloor = 60;
    public const int PremiumBandFloor = 75;

    // Soft gate: DNA 30 -> 0.55 (character stays), DNA 90 -> 1.0 (full
    // expression). The floor is what keeps a timbre's personality alive
    // even when the player writes against its strengths.
    public const float GateFloor = .55f;
    public const float GateLowDna = 30f;
    public const float GateHighDna = 90f;

    public static bool DebugLoggingEnabled;

    public static MelodyTimbreGrade GradeFor(int timbreQuality)
    {
        if (timbreQuality >= PremiumBandFloor) return MelodyTimbreGrade.Premium;
        return timbreQuality >= QualityBandFloor
            ? MelodyTimbreGrade.Quality
            : MelodyTimbreGrade.Standard;
    }

    public static float ExpressionGate(int dnaScore)
    {
        return GateFloor + (1f - GateFloor) * Mathf.InverseLerp(
            GateLowDna, GateHighDna, dnaScore);
    }

    /// <summary>
    /// Direction-to-dimension influence: Emotion drives Emotional with
    /// secondary Dreamy and a little Dark; Groove drives Energetic with a
    /// little Catchy; Catchy drives Catchy with a little Energetic. Dimensions
    /// without a natural DNA mapping keep the timbre's own value untouched.
    /// </summary>
    private static readonly (int dimension, float weight, int dnaAxis)[]
        Mappings =
        {
            (0, 1.00f, 1), // Emotional <- Emotion
            (1, 0.60f, 1), // Dreamy    <- Emotion
            (2, 0.25f, 1), // Dark      <- Emotion
            (3, 1.00f, 0), // Energetic <- Groove
            (5, 0.30f, 0), // Catchy    <- Groove
            (5, 1.00f, 2), // Catchy    <- Catchy
            (3, 0.30f, 2)  // Energetic <- Catchy
        };

    public sealed class Result
    {
        public VibeProfile materialVibe;
        public float[] gates = new float[8];
    }

    public static Result Evaluate(float[] timbreVibe,
        int grooveDna, int emotionDna, int catchyDna)
    {
        var result = new Result();
        var dna = new[] { grooveDna, emotionDna, catchyDna };
        for (var dimension = 0; dimension < 8; dimension++)
            result.gates[dimension] = 0f;
        var values = new float[8];
        for (var dimension = 0; dimension < 8; dimension++)
            values[dimension] = timbreVibe != null &&
                                dimension < timbreVibe.Length
                ? Mathf.Clamp(timbreVibe[dimension], 0f, 100f)
                : 0f;

        // Each mapping's weight is its RELEASE SHARE of the dimension: the
        // primary mapping can fully express (w=1), secondary lanes only
        // ever release their share. Multiple sources take the strongest.
        foreach (var mapping in Mappings)
        {
            var gate = mapping.weight * ExpressionGate(dna[mapping.dnaAxis]);
            if (gate > result.gates[mapping.dimension])
                result.gates[mapping.dimension] = gate;
        }
        for (var dimension = 0; dimension < 8; dimension++)
            if (result.gates[dimension] <= 0f)
                result.gates[dimension] = 1f; // unmapped: timbre's own value

        for (var dimension = 0; dimension < 8; dimension++)
            values[dimension] *= result.gates[dimension];
        result.materialVibe = new VibeProfile
        {
            emotional = values[0], dreamy = values[1], dark = values[2],
            energetic = values[3], aggressive = values[4], catchy = values[5],
            digital = values[6], oldSchool = values[7]
        };
        return result;
    }

    public static string BuildDebugReport(MelodyTimbreGrade grade,
        float[] timbreVibe, int groove, int emotion, int catchy,
        Result result, VibeProfile beatVibe)
    {
        var names = new[] { "Emotional", "Dreamy", "Dark", "Energetic",
            "Aggressive", "Catchy", "Digital", "OldSchool" };
        var report = new StringBuilder("[MelodyTimbreVibe]\n");
        report.Append("TimbreGrade: ").AppendLine(grade.ToString());
        report.AppendLine("TimbreVibe:");
        for (var d = 0; d < 8; d++)
            report.Append(' ').Append(names[d]).Append(' ')
                .AppendLine((timbreVibe != null && d < timbreVibe.Length
                    ? timbreVibe[d] : 0f).ToString("0"));
        report.Append("DNA: Groove ").Append(groove)
            .Append(" Emotion ").Append(emotion)
            .Append(" Catchy ").Append(catchy).Append('\n');
        report.AppendLine("ExpressionGates:");
        for (var d = 0; d < 8; d++)
            report.Append(' ').Append(names[d]).Append(' ')
                .AppendLine(result.gates[d].ToString("0.00"));
        report.AppendLine("MelodyMaterialVibe:");
        var v = result.materialVibe;
        report.Append(" Emotional ").AppendLine(v.emotional.ToString("0"));
        report.Append(" Dreamy ").AppendLine(v.dreamy.ToString("0"));
        report.Append(" Dark ").AppendLine(v.dark.ToString("0"));
        report.Append(" Energetic ").AppendLine(v.energetic.ToString("0"));
        report.Append(" Aggressive ").AppendLine(v.aggressive.ToString("0"));
        report.Append(" Catchy ").AppendLine(v.catchy.ToString("0"));
        report.Append(" Digital ").AppendLine(v.digital.ToString("0"));
        report.Append(" OldSchool ").AppendLine(v.oldSchool.ToString("0"));
        if (beatVibe != null)
        {
            report.AppendLine("BeatVibe:");
            report.Append(" Emotional ").AppendLine(beatVibe.emotional.ToString("0"));
            report.Append(" Dreamy ").AppendLine(beatVibe.dreamy.ToString("0"));
            report.Append(" Dark ").AppendLine(beatVibe.dark.ToString("0"));
            report.Append(" Energetic ").AppendLine(beatVibe.energetic.ToString("0"));
            report.Append(" Aggressive ").AppendLine(beatVibe.aggressive.ToString("0"));
            report.Append(" Catchy ").AppendLine(beatVibe.catchy.ToString("0"));
            report.Append(" Digital ").AppendLine(beatVibe.digital.ToString("0"));
            report.Append(" OldSchool ").AppendLine(beatVibe.oldSchool.ToString("0"));
        }
        return report.ToString();
    }
}

/// <summary>
/// Fusion layer that turns a saved beat's evidence sources into its final
/// vibe profile. The melody timbre's expressed material vibe is ONE source,
/// not a wholesale override — leaving explicit room for future drum / 808 /
/// SFX / sample vibe sources to join the same blend.
/// </summary>
public static class BeatVibeResolver
{
    // Melody timbre dominates a beat's identity, tag/DNA evidence fills in
    // the rest. Centralized so future sources get their own weight here.
    public const float MelodyMaterialWeight = .65f;
    public const float TagEvidenceWeight = .35f;

    public static VibeProfile Resolve(VibeProfile tagEvidence,
        VibeProfile melodyMaterialVibe)
    {
        if (melodyMaterialVibe == null) return tagEvidence;
        if (tagEvidence == null) return melodyMaterialVibe;
        var material = melodyMaterialVibe.ToArray();
        var tags = tagEvidence.ToArray();
        var values = new float[8];
        for (var dimension = 0; dimension < 8; dimension++)
            values[dimension] = Mathf.Clamp(
                material[dimension] * MelodyMaterialWeight +
                tags[dimension] * TagEvidenceWeight, 0f, 100f);
        return new VibeProfile
        {
            emotional = values[0], dreamy = values[1], dark = values[2],
            energetic = values[3], aggressive = values[4], catchy = values[5],
            digital = values[6], oldSchool = values[7]
        };
    }
}
