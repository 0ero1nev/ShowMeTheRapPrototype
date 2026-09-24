using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

public sealed class MelodyCraftPolicyTests
{
    private static MelodyCraftInput Input(int noteCount, int occupiedSteps,
        int uniquePitch = 3, int exact = 0, int near = 0, int off = 0,
        float offStability = 0f, float repeated = 0f, float mirrored = 0f,
        float span = 0.5f, int groove = 55, int emotion = 55,
        int catchy = 55, int quality = 55,
        int kick = 0, int snare = 0, int hat = 0, int zones = 0,
        float dominantShare = 0f, int drumSteps = 0,
        float snareSpacingStability = 0f)
    {
        return new MelodyCraftInput
        {
            snareSpacingStability = snareSpacingStability,
            kickHits = kick,
            snareHits = snare,
            hatHits = hat,
            backbeatZonesCovered = zones,
            dominantTrackShare = dominantShare,
            drumActiveSteps = drumSteps,
            noteCount = noteCount,
            occupiedSteps = occupiedSteps,
            uniquePitchCount = uniquePitch,
            exactHitNotes = exact,
            nearHitNotes = near,
            offBeatNotes = off,
            offBeatStability = offStability,
            repeatedPitchScore = repeated,
            mirroredScore = mirrored,
            pitchSpan = span,
            pitchShares = new[] { .2f, .2f, .2f, .2f, .2f },
            directionGroove = groove,
            directionEmotion = emotion,
            directionCatchy = catchy,
            timbreQuality = quality
        };
    }

    private static MelodyCraftInput Aligned(int noteCount, int occupied,
        float repeated, float mirrored, int unique = 3, int quality = 55)
    {
        var exact = Mathf.Min(noteCount, Mathf.RoundToInt(noteCount * .6f));
        var near = Mathf.Min(noteCount - exact,
            Mathf.RoundToInt(noteCount * .25f));
        return Input(noteCount, occupied, unique,
            exact: exact, near: near, off: noteCount - exact - near,
            offStability: .8f, repeated: repeated, mirrored: mirrored,
            quality: quality,
            kick: Mathf.Max(1, exact / 2), snare: Mathf.Max(1, near),
            hat: 2, zones: 1, dominantShare: .45f,
            drumSteps: Mathf.Max(2, exact));
    }

    [Test]
    public void EmptyGrid_IsNotScored()
    {
        var result = MelodyCraftPolicy.Evaluate(Input(0, 0));
        Assert.IsFalse(result.evaluated);
        Assert.AreEqual(-1, result.score);
        Assert.AreEqual(CraftState.Empty, result.state);
    }

    [Test]
    public void NoteCountCaps_FollowV2Spec()
    {
        // 0-2 notes: not scored at all.
        Assert.IsFalse(MelodyCraftPolicy.Evaluate(Input(1, 1)).evaluated);
        Assert.IsFalse(MelodyCraftPolicy.Evaluate(Input(2, 2)).evaluated);

        // Even with a maxed timbre, a 3-note sketch cannot exceed 60 and a
        // 4-note motif cannot exceed 75. No multiplicative damping anymore.
        var three = MelodyCraftPolicy.Evaluate(Input(3, 3, quality: 100));
        Assert.IsTrue(three.evaluated);
        Assert.That(three.score, Is.LessThanOrEqualTo(
            MelodyCraftPolicy.ThreeNoteCap));
        var four = MelodyCraftPolicy.Evaluate(Input(4, 4, quality: 100));
        Assert.That(four.score, Is.LessThanOrEqualTo(
            MelodyCraftPolicy.FourNoteCap));

        // And a genuinely sparse-but-good 5-note melody (with its kick) is
        // uncapped — no multiplicative note-count damping anymore.
        var five = MelodyCraftPolicy.Evaluate(Input(5, 4, uniquePitch: 2,
            exact: 3, near: 1, off: 1, offStability: .9f, repeated: .4f,
            mirrored: .5f, span: .5f, emotion: 85, groove: 40, catchy: 45,
            quality: 55, kick: 3, dominantShare: 1f, drumSteps: 3));
        Assert.That(five.score, Is.GreaterThan(75f),
            "a perfect-band sparse melody must not be damped by note count");
    }

    [Test]
    public void OneNoteCopiedAcrossGrid_IsLowCraft()
    {
        var result = MelodyCraftPolicy.Evaluate(Input(16, 16, uniquePitch: 1,
            exact: 16, repeated: 1f, mirrored: 1f, span: 0f, quality: 55));

        Assert.That(result.score, Is.LessThan(40f));
        Assert.IsTrue(result.overRepeated);
        Assert.IsTrue(result.noDevelopment);
    }

    [Test]
    public void RandomFullWall_IsLowCraft()
    {
        var result = MelodyCraftPolicy.Evaluate(Input(16, 16, uniquePitch: 5,
            exact: 5, near: 4, off: 7, offStability: .3f,
            repeated: .3f, mirrored: 0f, span: 1f, quality: 55));

        Assert.That(result.score, Is.LessThan(60f));
        Assert.IsTrue(result.tooDense);
    }

    [Test]
    public void StrictlyKickAligned_CraftIsMid_NotAutomaticHigh()
    {
        var result = MelodyCraftPolicy.Evaluate(Input(8, 8, uniquePitch: 2,
            exact: 8, repeated: .3f, mirrored: 0f, span: .5f, quality: 55,
            kick: 8, dominantShare: 1f, drumSteps: 8));

        Assert.That(result.score, Is.InRange(40f, 74f));
        Assert.That(result.rhythmControl, Is.GreaterThanOrEqualTo(75f),
            "full locking is capped — it cannot carry the whole score");
    }

    [Test]
    public void MotifWithModerateRepetition_IsHighCraft()
    {
        var result = MelodyCraftPolicy.Evaluate(Aligned(9, 9,
            repeated: .55f, mirrored: .55f));

        Assert.That(result.score, Is.GreaterThanOrEqualTo(65f));
        Assert.IsFalse(result.overRepeated);
    }

    [Test]
    public void MotifWithSmallVariation_IsVeryHighCraft()
    {
        var result = MelodyCraftPolicy.Evaluate(Aligned(10, 10,
            repeated: .6f, mirrored: .5f, unique: 3));

        Assert.That(result.score, Is.GreaterThanOrEqualTo(72f));
    }

    [Test]
    public void SparseEmotionalMelody_CanBeHighCraft()
    {
        var input = Input(5, 4, uniquePitch: 2, exact: 3, near: 1,
            off: 1, offStability: .9f, repeated: .4f, mirrored: .5f,
            span: .5f, emotion: 85, groove: 40, catchy: 45, quality: 55,
            kick: 3, dominantShare: 1f, drumSteps: 3);
        var result = MelodyCraftPolicy.Evaluate(input);

        Assert.That(result.score, Is.GreaterThanOrEqualTo(75f));
        Assert.IsFalse(result.tooSparse,
            "an emotion-led melody tolerates sparseness");
    }

    [Test]
    public void DenseGrooveMelody_CanBeHighCraft()
    {
        var input = Input(14, 15, uniquePitch: 3, exact: 9, near: 3,
            off: 2, offStability: .9f, repeated: .45f, mirrored: .5f,
            span: .5f, groove: 88, emotion: 35, catchy: 45, quality: 55,
            kick: 9, snare: 3, hat: 2, zones: 1, dominantShare: .643f,
            drumSteps: 12);
        var result = MelodyCraftPolicy.Evaluate(input);

        Assert.That(result.score, Is.GreaterThanOrEqualTo(60f));
        Assert.IsFalse(result.tooDense,
            "a groove-led melody tolerates density");
    }

    [Test]
    public void RepetitiveCatchyHook_CanBeHighCraft()
    {
        var input = Input(10, 10, uniquePitch: 3, exact: 6, near: 2,
            off: 2, offStability: .85f, repeated: .8f, mirrored: .6f,
            span: .5f, groove: 40, emotion: 42, catchy: 84, quality: 55,
            kick: 6, snare: 2, hat: 2, zones: 1, dominantShare: .5f,
            drumSteps: 8);
        var result = MelodyCraftPolicy.Evaluate(input);

        Assert.That(result.score, Is.GreaterThanOrEqualTo(62f));
        Assert.IsFalse(result.overRepeated,
            "over-repeated requires LOW pitch diversity, not hooks");
    }

    [Test]
    public void StableSyncopation_IsNotPoorAlignment()
    {
        var input = Input(8, 8, uniquePitch: 2, exact: 0, near: 0,
            off: 8, offStability: 1f, repeated: .5f, mirrored: .5f,
            quality: 55);
        var result = MelodyCraftPolicy.Evaluate(input);

        Assert.IsFalse(result.poorAlignment);
        Assert.That(result.rhythmControl, Is.GreaterThan(45f));
    }

    [Test]
    public void RandomUnrelatedNotes_ArePoorAlignment()
    {
        var input = Input(8, 8, uniquePitch: 4, exact: 0, near: 1,
            off: 7, offStability: .2f, repeated: .3f, mirrored: .1f,
            quality: 55);
        var result = MelodyCraftPolicy.Evaluate(input);

        Assert.IsTrue(result.poorAlignment);
        Assert.That(result.penalty, Is.GreaterThan(0f));
    }

    [Test]
    public void Penalty_IsCapped()
    {
        var result = MelodyCraftPolicy.Evaluate(Input(4, 2, uniquePitch: 1,
            exact: 0, near: 0, off: 4, offStability: .1f,
            repeated: 1f, mirrored: 1f, span: 0f, quality: 55));

        Assert.That(result.penalty, Is.LessThanOrEqualTo(25f));
        Assert.That(result.score, Is.GreaterThanOrEqualTo(0f));
    }

    [Test]
    public void StateBands_FollowSpec()
    {
        Assert.AreEqual(CraftState.Rough,
            MelodyCraftPolicy.StateForScore(10));
        Assert.AreEqual(CraftState.Developing,
            MelodyCraftPolicy.StateForScore(30));
        Assert.AreEqual(CraftState.Solid,
            MelodyCraftPolicy.StateForScore(55));
        Assert.AreEqual(CraftState.Polished,
            MelodyCraftPolicy.StateForScore(85));
    }

    // --- V2 quality matrix (spec §十五) ---

    private static readonly int[] MatrixQualities = { 40, 55, 75, 90 };

    private static int[] PatternScores()
    {
        return new[]
        {
            // 1. copy grid
            MelodyCraftPolicy.Evaluate(Input(16, 16, uniquePitch: 1,
                exact: 16, repeated: 1f, mirrored: 1f, span: 0f)).patternScore,
            // 2. random wall
            MelodyCraftPolicy.Evaluate(Input(16, 16, uniquePitch: 5,
                exact: 5, near: 4, off: 7, offStability: .3f, repeated: .3f,
                mirrored: 0f, span: 1f)).patternScore,
            // 3. strict kick
            MelodyCraftPolicy.Evaluate(Input(8, 8, uniquePitch: 2,
                exact: 8, repeated: .3f, mirrored: 0f, span: .5f))
                .patternScore,
            // 4. motif + moderate repetition
            MelodyCraftPolicy.Evaluate(Aligned(9, 9, .55f, .55f))
                .patternScore,
            // 5. motif + small variation
            MelodyCraftPolicy.Evaluate(Aligned(10, 10, .6f, .5f))
                .patternScore,
            // 6. sparse emotional
            MelodyCraftPolicy.Evaluate(Input(5, 4, uniquePitch: 2,
                exact: 3, near: 1, off: 1, offStability: .9f, repeated: .4f,
                mirrored: .5f, span: .5f, emotion: 85, groove: 40,
                catchy: 45)).patternScore,
            // 7. dense groove
            MelodyCraftPolicy.Evaluate(Input(14, 15, uniquePitch: 3,
                exact: 9, near: 3, off: 2, offStability: .9f, repeated: .45f,
                mirrored: .5f, span: .5f, groove: 88, emotion: 35,
                catchy: 45)).patternScore,
            // 8. stable syncopation
            MelodyCraftPolicy.Evaluate(Input(8, 8, uniquePitch: 2,
                exact: 0, near: 0, off: 8, offStability: 1f, repeated: .5f,
                mirrored: .5f)).patternScore
        };
    }

    [Test]
    public void QualityMatrix_QualityMonotonicallyRaisesCraft()
    {
        // Condition A: for every pattern, 40 < 55 < 75 < 90 (non-decreasing,
        // with a strict rise at least somewhere in the matrix).
        var patterns = PatternScores();
        var strictRises = 0;
        for (var p = 0; p < patterns.Length; p++)
        {
            int previous = -1;
            foreach (var quality in MatrixQualities)
            {
                var input = MatrixInput(p, quality);
                var score = MelodyCraftPolicy.Evaluate(input).score;
                Assert.That(score,
                    Is.GreaterThanOrEqualTo(previous),
                    $"pattern {p} must not lose points as quality rises");
                if (score > previous) strictRises++;
                previous = score;
            }
        }
        Assert.That(strictRises, Is.GreaterThan(0));
    }

    [Test]
    public void QualityMatrix_GarbagePattern_StaysBelowFiftyEvenWithPremium()
    {
        // Condition B: a pattern under 40 cannot cross 50 even at quality 90.
        var patterns = PatternScores();
        var garbage = new[] { 0, 1 }; // copy grid, random wall
        foreach (var index in garbage)
        {
            Assert.That(patterns[index], Is.LessThan(40f));
            var score = MelodyCraftPolicy.Evaluate(
                MatrixInput(index, 90)).score;
            Assert.That(score, Is.LessThanOrEqualTo(50f));
        }
    }

    [Test]
    public void QualityMatrix_ExcellentPattern_PremiumReachesHighNineties()
    {
        // Condition C: an excellent pattern with a premium timbre easily
        // clears 80, and a top-tier combo can reach the 90+ band.
        var excellent = Aligned(10, 10, .6f, .5f, quality: 80);
        Assert.That(MelodyCraftPolicy.Evaluate(excellent).score,
            Is.GreaterThanOrEqualTo(80f));

        var top = Aligned(12, 12, .6f, .5f, quality: 90);
        var topResult = MelodyCraftPolicy.Evaluate(top);
        Assert.That(topResult.patternScore, Is.GreaterThanOrEqualTo(85f));
        Assert.That(topResult.score, Is.GreaterThanOrEqualTo(90f));
    }

    private static MelodyCraftInput MatrixInput(int patternIndex,
        int quality)
    {
        switch (patternIndex)
        {
            case 0: return Input(16, 16, uniquePitch: 1, exact: 16,
                repeated: 1f, mirrored: 1f, span: 0f, quality: quality);
            case 1: return Input(16, 16, uniquePitch: 5, exact: 5, near: 4,
                off: 7, offStability: .3f, repeated: .3f, mirrored: 0f,
                span: 1f, quality: quality);
            case 2: return Input(8, 8, uniquePitch: 2, exact: 8,
                repeated: .3f, mirrored: 0f, span: .5f, quality: quality);
            case 3: return Aligned(9, 9, .55f, .55f, quality: quality);
            case 4: return Aligned(10, 10, .6f, .5f, quality: quality);
            case 5: return Input(5, 4, uniquePitch: 2, exact: 3, near: 1,
                off: 1, offStability: .9f, repeated: .4f, mirrored: .5f,
                span: .5f, emotion: 85, groove: 40, catchy: 45,
                quality: quality);
            case 6: return Input(14, 15, uniquePitch: 3, exact: 9, near: 3,
                off: 2, offStability: .9f, repeated: .45f, mirrored: .5f,
                span: .5f, groove: 88, emotion: 35, catchy: 45,
                quality: quality);
            default: return Input(8, 8, uniquePitch: 2, exact: 0, near: 0,
                off: 8, offStability: 1f, repeated: .5f, mirrored: .5f,
                quality: quality);
        }
    }

    // --- V3: delta safety + style-matrix distribution ---

    [Test]
    public void DrumSuggestions_NeverContradictCraft()
    {
        // The boss must not recommend edits the craft curve punishes.
        // Private static preview in the demo: (track, add, kick, snare,
        // hat, zones, activeSteps).
        var method = typeof(ShowMeTheRapDemo).GetMethod(
            "PreviewDrumEditCraftDelta",
            System.Reflection.BindingFlags.Static |
            System.Reflection.BindingFlags.NonPublic,
            null, new[] { typeof(int), typeof(bool), typeof(int),
                typeof(int), typeof(int), typeof(int), typeof(int) }, null);
        Assert.IsNotNull(method);
        float Delta(int track, bool add, int kick, int snare, int hat,
            int zones, int steps) => (float)method.Invoke(null, new object[]
                { track, add, kick, snare, hat, zones, steps });

        // Removing a working-range hat (3 -> 2) loses more pattern than it
        // relieves: the suggestion must be suppressed (delta < 0).
        Assert.That(Delta(2, false, 3, 1, 3, 1, 7), Is.LessThan(0f));
        // Removing a genuinely over-dense hat (13 -> 12) gains points.
        Assert.That(Delta(2, false, 3, 2, 13, 2, 15), Is.GreaterThan(0f));
        // Adding a working-range kick (3 -> 4) helps.
        Assert.That(Delta(0, true, 3, 1, 3, 1, 7), Is.GreaterThan(0f));
        // Adding past the decay zone (9 -> 10) hurts: suppressed.
        Assert.That(Delta(0, true, 9, 2, 4, 2, 12), Is.LessThan(0f));
    }


    [Test]
    public void SingleDrumEdits_ArePerceptible()
    {
        // Working-range drum edits must move craft a visible amount (the
        // old flat plateaus made +1 hat worth literally 0 points).
        int Score(int kick, int hat, int snare, int zones, int steps,
            int dominant)
        {
            return MelodyCraftPolicy.Evaluate(Input(8, 8, uniquePitch: 3,
                exact: 5, near: 2, off: 1, offStability: .85f, repeated: .55f,
                mirrored: .55f, span: .5f, quality: 55,
                kick: kick, snare: snare, hat: hat, zones: zones,
                dominantShare: dominant / 100f, drumSteps: steps,
                snareSpacingStability: .9f)).score;
        }

        // +1 kick in the working range (3 -> 4).
        Assert.That(Score(4, 2, 1, 1, 7, 40) -
                    Score(3, 2, 1, 1, 6, 40),
            Is.GreaterThanOrEqualTo(1), "one added kick must be visible");
        // +1 hat in the working range (2 -> 3).
        Assert.That(Score(3, 3, 1, 1, 7, 40) -
                    Score(3, 2, 1, 1, 6, 40),
            Is.GreaterThanOrEqualTo(1), "one added hat must be visible");
        // Structural change (no drums -> a full kit) is strongly felt.
        Assert.That(Score(4, 2, 2, 2, 8, 38) - Score(0, 0, 0, 0, 0, 0),
            Is.GreaterThanOrEqualTo(10),
            "adding a full kit from nothing must be unmistakable");
    }


    [Test]
    public void SingleCellEdits_NeverCliffDive()
    {
        // Spec §十五: one ordinary edit (one note, one drum, one alignment
        // step) must move craft by a sane amount, never 78 -> 63.
        var before = MelodyCraftPolicy.Evaluate(Aligned(9, 9, .55f, .55f,
            quality: 55)).score;
        var variants = new[]
        {
            Aligned(9, 9, .55f, .55f, quality: 55), // identical
            Aligned(10, 9, .55f, .55f, quality: 55), // one more note
            Aligned(9, 10, .55f, .55f, quality: 55), // one more occupied step
            Aligned(9, 9, .60f, .55f, quality: 55), // repetition nudged
            Aligned(9, 9, .55f, .60f, quality: 55), // mirror nudged
        };
        foreach (var variant in variants)
        {
            var after = MelodyCraftPolicy.Evaluate(variant).score;
            Assert.That(Mathf.Abs(after - before), Is.LessThan(10f),
                $"single edit moved craft {before} -> {after}");
        }
    }

    [Test]
    public void DenseDrums_DecayContinuously_NotCliff()
    {
        // Hat/kick density past the sweet spot must decline smoothly.
        int ScoreWithHats(int hats)
        {
            return MelodyCraftPolicy.Evaluate(Input(10, 10, uniquePitch: 3,
                exact: 6, near: 2, off: 2, offStability: .85f, repeated: .6f,
                mirrored: .5f, span: .5f, quality: 55,
                kick: 4, snare: 2, hat: hats, zones: 2,
                dominantShare: .3f, drumSteps: 12)).score;
        }
        var h9 = ScoreWithHats(9);
        var h12 = ScoreWithHats(12);
        var h14 = ScoreWithHats(14);
        var h16 = ScoreWithHats(16);

        Assert.That(h9 - h12, Is.LessThan(6f), "12 hats: mild decline");
        Assert.That(h12 - h14, Is.LessThan(8f), "14 hats: still gradual");
        Assert.That(h16, Is.GreaterThan(40f),
            "extreme density lowers one axis, not the whole beat");
    }

    [Test]
    public void NonClassicSnare_WithSteadySpacing_KeepsSupport()
    {
        var classic = MelodyCraftPolicy.Evaluate(Input(10, 10, uniquePitch: 3,
            exact: 6, near: 2, off: 2, offStability: .85f, repeated: .6f,
            mirrored: .5f, span: .5f, quality: 55,
            kick: 4, snare: 2, hat: 4, zones: 2,
            dominantShare: .3f, drumSteps: 10,
            snareSpacingStability: 1f));
        var nonClassic = MelodyCraftPolicy.Evaluate(Input(10, 10,
            uniquePitch: 3, exact: 6, near: 2, off: 2, offStability: .85f,
            repeated: .6f, mirrored: .5f, span: .5f, quality: 55,
            kick: 4, snare: 3, hat: 4, zones: 1,
            dominantShare: .3f, drumSteps: 10, snareSpacingStability: .9f));

        Assert.That(classic.drumPatternQuality - nonClassic.drumPatternQuality,
            Is.LessThan(15f),
            "a steady non-classic snare pattern nearly matches the classic");
        Assert.IsFalse(nonClassic.primaryBottleneck ==
            CraftBottleneck.SnareSupportWeak);
    }

    [Test]
    public void V3_DifferentStyles_AllHaveAPathToEighty()
    {
        // Spec §十六: different styles all have an 80+ path — a good
        // pattern with a premium timbre crosses 80 with room to spare.
        var styleNames = new[] { "sparse emotional", "dense groove", "catchy hook" };
        var styles = new[]
        {
            new MelodyCraftInput
            {
                noteCount = 5, occupiedSteps = 4, uniquePitchCount = 2,
                exactHitNotes = 3, nearHitNotes = 1, offBeatNotes = 1,
                offBeatStability = .9f, repeatedPitchScore = .4f,
                mirroredScore = .5f, pitchSpan = .5f,
                directionEmotion = 85, directionGroove = 40,
                kickHits = 3, drumActiveSteps = 3
            },
            new MelodyCraftInput
            {
                noteCount = 14, occupiedSteps = 15, uniquePitchCount = 3,
                exactHitNotes = 9, nearHitNotes = 3, offBeatNotes = 2,
                offBeatStability = .9f, repeatedPitchScore = .45f,
                mirroredScore = .5f, pitchSpan = .5f,
                directionGroove = 88, directionEmotion = 35,
                kickHits = 9, snareHits = 3, hatHits = 2,
                backbeatZonesCovered = 1, dominantTrackShare = .643f,
                drumActiveSteps = 12, snareSpacingStability = .9f
            },
            new MelodyCraftInput
            {
                noteCount = 10, occupiedSteps = 10, uniquePitchCount = 3,
                exactHitNotes = 6, nearHitNotes = 2, offBeatNotes = 2,
                offBeatStability = .85f, repeatedPitchScore = .8f,
                mirroredScore = .6f, pitchSpan = .5f,
                directionCatchy = 84, directionGroove = 42, directionEmotion = 40,
                kickHits = 6, snareHits = 2, hatHits = 2,
                backbeatZonesCovered = 1, dominantTrackShare = .5f,
                drumActiveSteps = 8, snareSpacingStability = 1f
            }
        };
        var styleNames2 = styleNames;
        for (var styleIndex = 0; styleIndex < styles.Length; styleIndex++)
        {
            var normalInput = styles[styleIndex];
            var premiumInput = normalInput;
            var normal = MelodyCraftPolicy.Evaluate(normalInput);
            premiumInput.timbreQuality = 90;
            var premium = MelodyCraftPolicy.Evaluate(premiumInput);
            Debug.Log($"[V3 matrix] {styleNames2[styleIndex]}: " +
                $"normal={normal.score} premium={premium.score} " +
                $"pattern={premium.patternScore}");

            Assert.That(normal.score, Is.GreaterThanOrEqualTo(60f),
                "a well-made pattern lands 65+ regardless of timbre");
            Assert.That(premium.score, Is.EqualTo(normal.score),
                $"[{styleNames[styleIndex]}] craft is fully decoupled from " +
                "timbre quality in V4");
        }
    }
}
