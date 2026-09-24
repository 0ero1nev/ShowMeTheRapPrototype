using System;
using System.Text;
using UnityEngine;

public enum CraftBottleneck
{
    None,
    MelodyStructure,
    RhythmTooRigid,
    HatTooDense,
    KickTooDense,
    SnareSupportWeak,
    DrumMelodyCrowded,
    DevelopmentWeak,
    TooSparse,
    TooRepetitive
}

public enum CraftState
{
    Empty,
    Rough,
    Developing,
    Solid,
    Polished
}

public struct MelodyCraftResult
{
    // -1 means "not enough material to judge" — the UI shows "--" instead
    // of shaming the player's first note with a 12.
    public int score;
    public CraftState state;
    public float structure;
    public float rhythmControl;
    public float development;
    public float spaceControl;
    public float penalty;
    public bool tooSparse;
    public bool tooDense;
    public bool overRepeated;
    public bool poorAlignment;
    public bool noDevelopment;
    public bool evaluated;
}

public struct MelodyCraftInput
{
    public int noteCount;
    public int occupiedSteps;        // 0-16
    public int uniquePitchCount;     // 0-5
    public int exactHitNotes;        // notes starting on a drum hit
    public int nearHitNotes;         // notes within one step of a drum hit
    public int offBeatNotes;         // everything else
    public float offBeatStability;   // 0-1: consistency of off-beat offsets
    public float repeatedPitchScore; // 0-1: (most used pitch - 1)/(notes - 1)
    public float mirroredScore;      // 0-1: first-half notes mirrored at +8
    public float pitchSpan;          // 0-1: (highest - lowest lane) / 4
    public float[] pitchShares;      // per-lane note share, 5 entries
    // Direction scores feed ONLY the tolerance bands (spec §5D / §11) —
    // they never add to the craft score itself.
    public int directionGroove;
    public int directionEmotion;
    public int directionCatchy;
    // Drum evidence for DrumPatternQuality / DrumMelodyControl. Zeros mean
    // "no drums yet" and legitimately hold the beat's craft down.
    public int kickHits;
    public int snareHits;
    public int hatHits;
    public int backbeatZonesCovered; // 0-2 (steps 4-7 / 12-15)
    public float dominantTrackShare; // 0-1 busiest drum track share
    public int drumActiveSteps;      // 0-16 steps with any drum hit
    public float snareSpacingStability; // 0-1 regularity of snare spacing
    // Retained for callers that still pass it; craft no longer reads it.
    public int timbreQuality;
}

/// <summary>
/// Judges how well-crafted the current melody is, independent of its
/// direction. Groove/Emotion/Catchy say WHAT the player is making; craft
/// says HOW complete and controlled that attempt is. Every musical signal
/// is scored as a sweet-spot band rather than a linear "more is better":
/// total drum alignment, total repetition, a full grid or a random wall of
/// notes must all read as unfinished work, while several different valid
/// melodies (sparse emotional, dense groove, repetitive hook, stable
/// syncopation) can all reach high craft.
/// </summary>
public static class MelodyCraftPolicy
{
    public const int MinimumNotesToEvaluate = 3;

    // V3 allocation: melody 60%, drums + drum-melody relationship 40%.
    private const float StructureWeight = .18f;
    private const float RhythmWeight = .15f;
    private const float DevelopmentWeight = .15f;
    private const float SpaceWeight = .12f;
    private const float DrumPatternWeight = .22f;
    private const float DrumMelodyWeight = .18f;

    private const float DirectionLeadRequired = 12f;
    private const float MaxPenalty = 25f;

    // Continuous crowding curve (spec V3 §十): the combined drum+melody
    // occupancy crosses soft zones, never a cliff. Groove-led beats shift
    // the sum down slightly before evaluating. The zero band stops at .95
    // so removing a crowded drum actually earns crowding relief instead of
    // silently losing drum-pattern points.
    private static readonly Vector2[] CrowdingAnchors =
    {
        new Vector2(0f, 0f), new Vector2(.95f, 0f),
        new Vector2(1.25f, .12f), new Vector2(1.50f, .35f),
        new Vector2(2f, .70f)
    };

    private static void ConsiderBottleneck(ref Result result,
        CraftBottleneck name, float severity)
    {
        if (severity <= result.bottleneckSeverity) return;
        result.primaryBottleneck = name;
        result.bottleneckSeverity = Mathf.Clamp01(severity);
    }

    // V2: an unconfigured timbre counts as ordinary, and sparse patterns are
    // capped instead of multiplicatively punished — a great 4-note motif can
    // reach 75, a 3-note sketch 60, five or more notes are uncapped.
    public const int ThreeNoteCap = 60;
    public const int FourNoteCap = 75;
    public static bool DebugLoggingEnabled;

    public sealed class Result
    {
        public int score = -1;
        public CraftState state = CraftState.Empty;
        public int patternScore = -1;
        public int noteCountCap = -1;
        public float structure;
        public float rhythmControl;
        public float development;
        public float spaceControl;
        public float drumPatternQuality;
        public float drumMelodyControl;
        public CraftBottleneck primaryBottleneck = CraftBottleneck.None;
        public float bottleneckSeverity;
        public float penalty;
        public bool tooSparse;
        public bool tooDense;
        public bool overRepeated;
        public bool poorAlignment;
        public bool noDevelopment;
        public bool evaluated;
    }

    public static Result Evaluate(MelodyCraftInput input)
    {
        var result = new Result();
        if (input.noteCount < MinimumNotesToEvaluate)
            return result; // Empty: not enough material to judge.

        result.evaluated = true;
        var direction = DominantDirection(input);

        // --- Structure: a recognizable motif, not random scattering. ---
        // Raw repetition (not the x0.72 catchy discount) drives this axis:
        // one pitch copied 16 times is mechanical, however catchy.
        var repetitionTolerance = direction == CraftDirection.Catchy
            ? .97f : .94f;
        var structureRepetition = Band(input.repeatedPitchScore,
            .10f, .45f, .72f, repetitionTolerance);
        var structureMirror = Band(input.mirroredScore,
            .05f, .25f, .85f, .98f);
        var structureSpan = Band(input.pitchSpan, .08f, .22f, .85f, 1.01f);
        var structureUnique = Band(input.uniquePitchCount,
            .9f, 1.9f, 4.4f, 5.6f);
        result.structure = 100f * (.40f * Math.Max(structureRepetition,
                structureMirror) +
            .35f * structureSpan + .25f * Math.Max(structureUnique, .25f));

        // --- Rhythm control: locked, near, or CONSISTENT syncopation. ---
        var notes = Mathf.Max(1, input.noteCount);
        var controlled = (input.exactHitNotes * 1f +
                          input.nearHitNotes * .7f +
                          input.offBeatNotes *
                          (.10f + .65f * Mathf.Clamp01(
                              input.offBeatStability))) / notes;
        // V3: metronomic locking is no longer hard-capped. Perfect on-grid
        // work still scores 90 — stable syncopation simply earns the very
        // top of the band.
        result.rhythmControl = controlled <= .80f
            ? 100f * Band(controlled, .12f, .32f, .79f, .80f)
            : Mathf.Lerp(100f, 90f,
                Mathf.Clamp01((controlled - .80f) / .20f));

        // --- Development: a theme plus a little change, not a photocopy. ---
        var motif = Math.Max(
            Band(input.repeatedPitchScore * .6f, .10f, .34f, .90f, 1.01f),
            Band(input.mirroredScore, .06f, .22f, .90f, 1.01f));
        var variation = Band(input.mirroredScore, .04f, .18f, .82f, .97f);
        var pitchVariety = Math.Max(.2f, Band(input.uniquePitchCount,
            .9f, 1.9f, 4.2f, 5.6f));
        result.development = 100f * (.45f * motif + .35f * variation +
            .20f * pitchVariety);

        // --- Space control: direction-aware sweet spots. ---
        var occupancy = Mathf.Clamp01(input.occupiedSteps / 16f);
        var density = input.noteCount / 16f;
        float occupancyFloorLow, occupancyFullLow, occupancyFullHigh;
        float densityFullHigh;
        switch (direction)
        {
            case CraftDirection.Emotion: // sparse emotional melodies are fine
                occupancyFloorLow = .04f;
                occupancyFullLow = .14f;
                occupancyFullHigh = .88f;
                densityFullHigh = 1.10f;
                break;
            case CraftDirection.Groove: // dense grooves are fine
                occupancyFloorLow = .10f;
                occupancyFullLow = .28f;
                occupancyFullHigh = .97f;
                densityFullHigh = 1.70f;
                break;
            default:
                occupancyFloorLow = .08f;
                occupancyFullLow = .24f;
                occupancyFullHigh = .90f;
                densityFullHigh = 1.25f;
                break;
        }
        var spaceOccupancy = Band(occupancy,
            occupancyFloorLow, occupancyFullLow, occupancyFullHigh, .995f);
        var spaceDensity = Band(density, .08f, .22f, densityFullHigh, 2.4f);
        result.spaceControl = 100f * (.5f * spaceOccupancy +
            .5f * spaceDensity);

        // --- Drum side (40% of craft, spec V2 §1): the pattern itself plus
        // how drums and melody control each other. All density axes are
        // continuous decays — no threshold zeroes a track out. ---
        var drumComponents = MelodyAttributePolicy.DrumGrooveComponents(
            input.kickHits, input.snareHits, input.hatHits,
            input.backbeatZonesCovered, input.dominantTrackShare,
            Mathf.Clamp01(input.snareSpacingStability));
        result.drumPatternQuality = 100f *
            (.30f * drumComponents.kick + .30f * drumComponents.backbeat +
             .25f * drumComponents.hatMotion +
             .15f * drumComponents.balance);
        var drumDensity = Mathf.Clamp01(input.drumActiveSteps / 16f);
        // Crowding is continuous (spec V3 §十): the sum of drum and melody
        // occupancy crosses soft zones instead of a hard cliff. Groove-led
        // beats tolerate a denser mix.
        var crowdingSum = drumDensity + occupancy -
                          (direction == CraftDirection.Groove ? .12f : 0f);
        var crowding = MelodyAttributePolicy.AnchorCurve(crowdingSum,
            CrowdingAnchors);
        result.drumMelodyControl = 100f * (.55f *
                Band(controlled, .12f, .32f, 1f, 1.01f) +
            .45f * (1f - crowding));

        // --- Bottleneck: translate the weakest component / existing
        // penalties into one named reason. Informational only — no extra
        // deduction. ---
        ConsiderBottleneck(ref result, CraftBottleneck.HatTooDense,
            input.hatHits > 9 ? 1f - drumComponents.hatMotion : 0f);
        ConsiderBottleneck(ref result, CraftBottleneck.KickTooDense,
            input.kickHits > 6 ? 1f - drumComponents.kick : 0f);
        ConsiderBottleneck(ref result, CraftBottleneck.RhythmTooRigid,
            controlled > .80f ? (controlled - .80f) / .20f : 0f);
        ConsiderBottleneck(ref result, CraftBottleneck.DrumMelodyCrowded,
            crowding / .70f);
        ConsiderBottleneck(ref result, CraftBottleneck.SnareSupportWeak,
            input.snareHits > 0
                ? Mathf.Clamp01((0.6f - drumComponents.backbeat) / 0.6f)
                : 0f);
        ConsiderBottleneck(ref result, CraftBottleneck.MelodyStructure,
            result.structure < 55f
                ? (55f - result.structure) / 55f : 0f);
        ConsiderBottleneck(ref result, CraftBottleneck.DevelopmentWeak,
            result.development < 55f
                ? (55f - result.development) / 55f : 0f);
        if (result.tooSparse)
            ConsiderBottleneck(ref result, CraftBottleneck.TooSparse, .45f);
        if (result.overRepeated)
            ConsiderBottleneck(ref result, CraftBottleneck.TooRepetitive,
                .55f);

        // V2 allocation: melody itself 60%, drums + drum-melody 40%.
        var baseCraft = StructureWeight * result.structure +
                        RhythmWeight * result.rhythmControl +
                        DevelopmentWeight * result.development +
                        SpaceWeight * result.spaceControl +
                        DrumPatternWeight * result.drumPatternQuality +
                        DrumMelodyWeight * result.drumMelodyControl;

        // --- Concrete, bounded problem detection (spec §6/§7). ---
        var penalty = 0f;
        // Emotion-led melodies tolerate sparseness; others need a minimum
        // body of material before the grid reads as a melody at all.
        var sparseByCount = input.noteCount < 6 &&
                            direction != CraftDirection.Emotion;
        var sparseBySpace = occupancy < .14f;
        if (sparseByCount || sparseBySpace)
        {
            result.tooSparse = true;
            var severity = Mathf.Clamp01(Mathf.Max(
                sparseByCount ? (6 - input.noteCount) / 6f : 0f,
                sparseBySpace ? (.14f - occupancy) / .14f : 0f));
            penalty += 4f + 4f * severity;
        }
        if (occupancy >= .92f && (density >= 1f || input.noteCount >= 14) &&
            direction != CraftDirection.Groove)
        {
            result.tooDense = true;
            var severity = Mathf.Clamp01((occupancy - .92f) / .08f);
            penalty += 6f + 10f * severity;
        }
        if (input.repeatedPitchScore >= .85f && input.uniquePitchCount <= 1)
        {
            result.overRepeated = true;
            penalty += 8f + 4f * Mathf.Clamp01(
                (input.repeatedPitchScore - .85f) / .15f);
        }
        var attachedShare = (input.exactHitNotes + input.nearHitNotes) /
                            (float)notes;
        if (attachedShare < .20f &&
            Mathf.Clamp01(input.offBeatStability) < .35f)
        {
            result.poorAlignment = true;
            penalty += 6f;
        }
        if (input.mirroredScore >= .95f && input.uniquePitchCount <= 1)
        {
            result.noDevelopment = true;
            penalty += 5f;
        }
        result.penalty = Mathf.Min(MaxPenalty, penalty);

        // PatternCraft: what the player's editing earned, before timbre.
        result.patternScore = Mathf.Clamp(Mathf.RoundToInt(
            baseCraft - result.penalty), 0, 100);

        // V4: craft is fully decoupled from timbre quality. The grade of
        // the selected timbre no longer moves the completion score at all —
        // it only shapes the beat's vibe expression elsewhere. FinalCraft
        // is exactly what the player's pattern earned, with only the
        // low-note information caps applied on top.
        var final = (float)result.patternScore;

        // Minimum-information caps replace the old multiplicative damping:
        // sparse-but-good patterns are no longer scaled down, a 3-note
        // sketch tops out at 60, a 4-note motif at 75.
        result.noteCountCap = input.noteCount <= 2 ? 0
            : input.noteCount == 3 ? ThreeNoteCap
            : input.noteCount == 4 ? FourNoteCap
            : -1;
        if (result.noteCountCap >= 0)
            final = Mathf.Min(final, result.noteCountCap);

        result.score = Mathf.Clamp(Mathf.RoundToInt(final), 0, 100);
        result.state = StateForScore(result.score);
        return result;
    }

    public static CraftState StateForScore(int score)
    {
        if (score < 25) return CraftState.Rough;
        if (score < 45) return CraftState.Developing;
        return score < 70 ? CraftState.Solid : CraftState.Polished;
    }

    private static CraftDirection DominantDirection(MelodyCraftInput input)
    {
        var top = Mathf.Max(input.directionGroove,
            Mathf.Max(input.directionEmotion, input.directionCatchy));
        var second = Mathf.Max(
            Mathf.Min(input.directionGroove, input.directionEmotion),
            Mathf.Min(Mathf.Max(input.directionGroove,
                input.directionEmotion), input.directionCatchy));
        if (top - second < DirectionLeadRequired) return CraftDirection.None;
        if (top == input.directionGroove) return CraftDirection.Groove;
        if (top == input.directionEmotion) return CraftDirection.Emotion;
        return CraftDirection.Catchy;
    }

    // 0 below zeroLow, ramps to 1 at fullLow, plateau to fullHigh, ramps
    // back to 0 at zeroHigh. Bands, not slopes — the core of "no perfect
    // answer to grind".
    private static float Band(float value, float zeroLow, float fullLow,
        float fullHigh, float zeroHigh)
    {
        value = Mathf.Clamp(value, zeroLow, zeroHigh);
        if (value <= zeroLow || value >= zeroHigh) return 0f;
        if (value < fullLow) return (value - zeroLow) / (fullLow - zeroLow);
        return value <= fullHigh
            ? 1f
            : 1f - (value - fullHigh) / (zeroHigh - fullHigh);
    }

    private enum CraftDirection { None, Groove, Emotion, Catchy }

    public static string BuildDebugReport(MelodyCraftInput input,
        Result result, int directionGroove, int directionEmotion,
        int directionCatchy)
    {
        var report = new StringBuilder("[MelodyCraft]\n");
        report.Append("Notes: ").Append(input.noteCount).Append('\n');
        report.Append("Density: ").Append(
            (input.noteCount / 16f).ToString("0.00")).Append('\n');
        report.Append("EmptySpace: ").Append(
            (1f - Mathf.Clamp01(input.occupiedSteps / 16f))
                .ToString("0.00")).Append('\n');
        report.Append("DrumAlignment: ").Append(
            (input.noteCount > 0
                ? (input.exactHitNotes + input.nearHitNotes) /
                  (float)input.noteCount
                : 0f).ToString("0.00")).Append('\n');
        report.Append("Repetition: ").Append(
            input.repeatedPitchScore.ToString("0.00")).Append('\n');
        report.Append("PitchSpan: ").Append(
            input.pitchSpan.ToString("0.00")).Append('\n');
        report.Append("UniquePitch: ").Append(
            input.uniquePitchCount).Append('\n');
        report.Append("Direction:\nGroove ").Append(directionGroove)
            .Append("\nEmotion ").Append(directionEmotion)
            .Append("\nCatchy ").Append(directionCatchy).Append('\n');
        report.Append("Structure: ").Append(
            result.structure.ToString("0")).Append('\n');
        report.Append("RhythmControl: ").Append(
            result.rhythmControl.ToString("0")).Append('\n');
        report.Append("Development: ").Append(
            result.development.ToString("0")).Append('\n');
        report.Append("SpaceControl: ").Append(
            result.spaceControl.ToString("0")).Append('\n');
        report.Append("DrumPatternQuality: ").Append(
            result.drumPatternQuality.ToString("0")).Append('\n');
        report.Append("DrumMelodyControl: ").Append(
            result.drumMelodyControl.ToString("0")).Append('\n');
        report.Append("PrimaryBottleneck: ").AppendLine(
            result.primaryBottleneck.ToString());
        report.Append("BottleneckSeverity: ").AppendLine(
            result.bottleneckSeverity.ToString("0.00"));
        var flags = new StringBuilder();
        void Flag(string name, bool set)
        {
            if (!set) return;
            if (flags.Length > 0) flags.Append(' ');
            flags.Append(name);
        }
        Flag("TooSparse", result.tooSparse);
        Flag("TooDense", result.tooDense);
        Flag("OverRepeated", result.overRepeated);
        Flag("PoorAlignment", result.poorAlignment);
        Flag("NoDevelopment", result.noDevelopment);
        report.Append("Penalty: ")
            .AppendLine(flags.Length == 0
                ? "None"
                : $"{flags} (-{result.penalty:0})");
        report.Append("PatternCraft: ")
            .AppendLine(result.evaluated
                ? result.patternScore.ToString() : "--");
        report.Append("NoteCountCap: ").AppendLine(
            result.noteCountCap < 0
                ? "None" : result.noteCountCap.ToString());
        report.Append("FinalCraft: ")
            .Append(result.evaluated ? result.score.ToString() : "--");
        return report.ToString();
    }
}
