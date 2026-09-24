using System.Text;
using UnityEngine;

/// <summary>
/// Voice-changer vibe modifier. The changer's four macros (correction,
/// texture, space, voice) each carry an 8-dim vibe influence. The modifier
/// is applied at a restrained 30% strength to the finished mix profile.
/// Each effect tier caps how far any single
/// dimension may move, and extreme settings carry side effects: a naturalness
/// penalty and extra chaos that the release side already knows how to price.
/// </summary>
public static class VoiceChangerVibePolicy
{
    // Effect tiers cap per-dimension movement so "strong plugin" never
    // means "free god roll". The owned changer is Quality-tier for now;
    // tiers exist so future gear can slot in without redesign.
    public enum Tier { Standard, Quality, Premium, Legendary }

    // The changer is a decoration on the vocal vibe: ±10 at entry tier,
    // topping out at ±20 so it can tint a take but never rewrite it.
    public const float StandardCap = 10f;
    public const float QualityCap = 15f;
    public const float PremiumCap = 20f;
    public const float LegendaryCap = 20f;

    public const float OriginalWeight = .7f;
    public const float EffectWeight = .3f;

    // On while the vocal vibe pipeline is being verified in the editor: one
    // compact [LYRIC DEBUG] + [Vocal Vibe Debug] block per captured take so
    // a stale build is immediately visible in the Console.
    public static bool DebugLoggingEnabled = true;

    public sealed class Result
    {
        public VibeProfile modifier = new VibeProfile();
        public float naturalnessPenalty;
        public float chaosPenalty;
    }

    public static Tier CurrentTier => Tier.Quality;

    public static float CapFor(Tier tier)
    {
        switch (tier)
        {
            case Tier.Legendary: return LegendaryCap;
            case Tier.Standard: return StandardCap;
            default: return QualityCap;
        }
    }

    /// <summary>
    /// Builds the modifier profile from the changer's macros. Strengths
    /// scale with distance from neutral, so a subtle setup only nudges the
    /// vibe and an extreme setup earns both its gains and its side effects.
    /// </summary>
    public static Result Evaluate(VoiceFxRenderSettings fx)
    {
        var result = new Result();
        if (fx == null || !fx.enabled) return result;

        var cap = CapFor(CurrentTier);
        var values = new float[8];

        // --- Voice (pitch character): low -> Dark/Emotional, high ->
        // Digital/Catchy, extreme either way -> Digital/Aggressive. ---
        var signed = Mathf.Clamp((Mathf.Clamp01(fx.voiceMacro) - .5f) * 2f,
            -1f, 1f);
        var depth = Mathf.Abs(signed);
        if (signed < 0f)
        {
            values[2] += 18f * depth;   // Dark
            values[0] += 12f * depth;   // Emotional
        }
        else if (signed > 0f)
        {
            values[6] += 15f * depth;   // Digital
            values[5] += 10f * depth;   // Catchy
            values[1] += 8f * depth;    // Dreamy
        }
        if (depth > .75f)
        {
            var extreme = (depth - .75f) / .25f;
            values[6] += 15f * extreme; // Digital
            values[4] += 15f * extreme; // Aggressive
            // Extreme retuning is a statement, not a cleanup.
            result.naturalnessPenalty += 20f * extreme;
        }

        // --- Correction (tune): light polish reads clean; heavy autotune
        // reads digital/hooky and costs emotion. ---
        var correction = Mathf.Clamp01(fx.correctionMacro);
        if (correction <= .5f)
        {
            var gentle = correction / .5f;
            values[0] += 5f * gentle;   // Emotional
            values[5] += 5f * gentle;   // Catchy
        }
        else
        {
            var heavy = (correction - .5f) / .5f;
            values[6] += 18f * heavy;   // Digital
            values[5] += 12f * heavy;   // Catchy
            values[0] -= 8f * heavy;    // Emotional (over-tuned feels cold)
        }

        // --- Texture: low stays clean/catchy, high breaks the voice. ---
        var texture = Mathf.Clamp01(fx.textureMacro);
        if (texture >= .65f)
        {
            var broken = (texture - .65f) / .35f;
            values[6] += 20f * broken;  // Digital
            values[2] += 10f * broken;  // Dark
            values[4] += 8f * broken;   // Aggressive
            result.chaosPenalty += 15f * broken;
        }
        else
        {
            var clean = 1f - texture / .65f;
            values[5] += 8f * clean;    // Catchy
            values[0] += 5f * clean;    // Emotional
        }

        // --- Space: focused reads intimate, wide reads dreamy/digital. ---
        var space = Mathf.Clamp01(fx.spaceMacro);
        var wide = Mathf.Clamp01((space - .5f) / .5f);
        var focused = Mathf.Clamp01((.5f - space) / .5f);
        values[1] += 15f * wide;        // Dreamy
        values[6] += 5f * wide;         // Digital
        values[2] += 5f * focused;      // Dark
        values[0] += 8f * focused;      // Emotional

        for (var dimension = 0; dimension < values.Length; dimension++)
            values[dimension] = Mathf.Clamp(values[dimension], -cap, cap);
        result.modifier = new VibeProfile
        {
            emotional = values[0], dreamy = values[1], dark = values[2],
            energetic = values[3], aggressive = values[4], catchy = values[5],
            digital = values[6], oldSchool = values[7]
        };
        return result;
    }

    /// <summary>
    /// Applies the signed changer modifier to the finished mix at a restrained
    /// weight. A zero/disabled modifier is therefore a true passthrough, while
    /// enabled FX visibly tint the existing song instead of replacing 30% of
    /// every axis with zero.
    /// </summary>
    public static VibeProfile Blend(VibeProfile original,
        VibeProfile modifier)
    {
        if (original == null) return modifier;
        if (modifier == null) return original;
        var a = original.ToArray();
        var b = modifier.ToArray();
        var values = new float[8];
        for (var dimension = 0; dimension < 8; dimension++)
            values[dimension] = Mathf.Clamp(
                a[dimension] + b[dimension] * EffectWeight, 0f, 100f);
        return new VibeProfile
        {
            emotional = values[0], dreamy = values[1], dark = values[2],
            energetic = values[3], aggressive = values[4], catchy = values[5],
            digital = values[6], oldSchool = values[7]
        };
    }

    public static string BuildDebugReport(VoiceFxRenderSettings fx,
        Result result, VibeProfile before, VibeProfile after)
    {
        var names = new[] { "Emotional", "Dreamy", "Dark", "Energetic",
            "Aggressive", "Catchy", "Digital", "OldSchool" };
        var report = new StringBuilder("[VoiceChangerVibe]\n");
        report.Append("Tier: ").AppendLine(CurrentTier.ToString());
        report.Append($"Macros: voice {fx?.voiceMacro:0.00}" +
                      $" correction {fx?.correctionMacro:0.00}" +
                      $" texture {fx?.textureMacro:0.00}" +
                      $" space {fx?.spaceMacro:0.00}\n");
        report.AppendLine("Modifier:");
        var m = result.modifier.ToArray();
        for (var d = 0; d < 8; d++)
            report.Append(' ').Append(names[d]).Append(' ')
                .AppendLine(m[d].ToString("+0.0;-0.0"));
        report.Append("NaturalnessPenalty: ")
            .AppendLine(result.naturalnessPenalty.ToString("0.0"));
        report.Append("ChaosPenalty: ")
            .AppendLine(result.chaosPenalty.ToString("0.0"));
        if (before != null && after != null)
        {
            report.AppendLine("Mix tint at 30%:");
            var b = before.ToArray();
            var a = after.ToArray();
            for (var d = 0; d < 8; d++)
                report.Append(' ').Append(names[d]).Append(' ')
                    .Append(b[d].ToString("0")).Append(" -> ")
                    .AppendLine(a[d].ToString("0"));
        }
        return report.ToString();
    }
}
