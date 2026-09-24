using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

public sealed class VibeQualityPolicyTests
{
    private const BindingFlags Private = BindingFlags.Instance |
                                         BindingFlags.Static |
                                         BindingFlags.NonPublic;

    private static VibeProfile Profile(float emotional, float dreamy,
        float dark, float energetic, float aggressive, float catchy,
        float digital, float oldSchool)
    {
        return new VibeProfile
        {
            emotional = emotional, dreamy = dreamy, dark = dark,
            energetic = energetic, aggressive = aggressive, catchy = catchy,
            digital = digital, oldSchool = oldSchool
        };
    }

    private static VibeProfile EmoSource()
    {
        return Profile(70f, 50f, 65f, 20f, 8f, 30f, 6f, 8f);
    }

    // A modest source whose clarity lands in the 45-59 no-modifier band,
    // matching the spec's Case A baseline.
    private static VibeProfile ModestEmoSource()
    {
        return Profile(60f, 42f, 55f, 20f, 8f, 30f, 6f, 8f);
    }

    private static VibeProfile PremiumEmoSfx()
    {
        return Profile(90f, 60f, 85f, 20f, 10f, 35f, 6f, 6f);
    }

    private static VibeProfile HyperpopSfx()
    {
        return Profile(10f, 10f, 10f, 90f, 30f, 85f, 95f, 5f);
    }

    private static List<WeightedVibeBlend.Contribution> One(
        VibeProfile vibe, float gain = 1f)
    {
        return new List<WeightedVibeBlend.Contribution>
        {
            new WeightedVibeBlend.Contribution(vibe,
                WeightedVibeBlend.SfxWeight, gain)
        };
    }

    // --- Weighted blend (spec §6/§7) ---

    [Test]
    public void SameDirectionSfx_ReinforcesWithDiminishingReturns()
    {
        var one = WeightedVibeBlend.Blend(EmoSource(), One(PremiumEmoSfx()));
        var two = WeightedVibeBlend.Blend(EmoSource(), new List<
            WeightedVibeBlend.Contribution>
        {
            new WeightedVibeBlend.Contribution(PremiumEmoSfx(),
                WeightedVibeBlend.SfxWeight, 1f),
            new WeightedVibeBlend.Contribution(PremiumEmoSfx(),
                WeightedVibeBlend.SfxWeight, 1f)
        });
        var five = WeightedVibeBlend.Blend(EmoSource(), new List<
            WeightedVibeBlend.Contribution>
        {
            new WeightedVibeBlend.Contribution(PremiumEmoSfx(),
                WeightedVibeBlend.SfxWeight, 1f),
            new WeightedVibeBlend.Contribution(PremiumEmoSfx(),
                WeightedVibeBlend.SfxWeight, 1f),
            new WeightedVibeBlend.Contribution(PremiumEmoSfx(),
                WeightedVibeBlend.SfxWeight, 1f),
            new WeightedVibeBlend.Contribution(PremiumEmoSfx(),
                WeightedVibeBlend.SfxWeight, 1f),
            new WeightedVibeBlend.Contribution(PremiumEmoSfx(),
                WeightedVibeBlend.SfxWeight, 1f)
        });

        // Source 70: one premium SFX moves it up, the second less, five
        // converge toward (but never reach) the SFX's own 90.
        Assert.That(one.emotional, Is.GreaterThan(70f));
        Assert.That(two.emotional, Is.GreaterThan(one.emotional));
        Assert.That(two.emotional - one.emotional,
            Is.LessThan(one.emotional - 70f));
        Assert.That(five.emotional, Is.LessThan(90f),
            "stacking can never exceed the contributor's own vibe");
        Assert.That(five.emotional, Is.GreaterThan(two.emotional));
    }

    [Test]
    public void ConflictingSfx_DilutesSourceAndRaisesNewVibe()
    {
        var blended = WeightedVibeBlend.Blend(EmoSource(),
            One(HyperpopSfx()));

        Assert.That(blended.emotional, Is.LessThan(70f));
        Assert.That(blended.dark, Is.LessThan(65f));
        Assert.That(blended.digital, Is.GreaterThan(6f));
        Assert.That(blended.energetic, Is.GreaterThan(20f));
    }

    [Test]
    public void InaudiblePlacement_EarnsNoVibeWeight()
    {
        var silent = WeightedVibeBlend.Blend(EmoSource(),
            One(PremiumEmoSfx(), 0.05f));

        Assert.That(silent.emotional, Is.LessThan(71.5f),
            "a near-zero gain placement must barely move the blend");
        var exact = WeightedVibeBlend.Blend(EmoSource(), One(PremiumEmoSfx()));
        Assert.That(exact.emotional,
            Is.EqualTo((70f + 90f * .35f) / 1.35f).Within(.05f));
    }

    [Test]
    public void AlignedSfx_ProtectsDominantAxes_MisalignedStillDilutes()
    {
        // Beat: emotional 51 dominant. The inserted SFX is emo-aligned but
        // locally weak in emotional (28) — its placement must not wash the
        // shared dominant axes down, while genuinely shared-and-stronger
        // axes still grow.
        var beat = Profile(51f, 40f, 60f, 20f, 8f, 30f, 6f, 10f);
        var quietEmo808 = Profile(28f, 55f, 75f, 20f, 10f, 30f, 8f, 10f);
        var blended = WeightedVibeBlend.Blend(beat, One(quietEmo808));

        Assert.That(blended.emotional,
            Is.GreaterThanOrEqualTo(50.95f),
            "an aligned SFX must not dilute a shared dominant axis");
        Assert.That(blended.dark, Is.GreaterThan(60f),
            "a stronger shared axis grows toward the SFX");
        Assert.That(blended.dreamy, Is.GreaterThan(40f));

        // A misaligned SFX (top 3 shares only one axis) still averages the
        // shared dimension down — that is real dilution, not a penalty.
        var misaligned = Profile(28f, 10f, 10f, 15f, 10f, 20f, 60f, 8f);
        var washed = WeightedVibeBlend.Blend(beat, One(misaligned));
        Assert.That(washed.emotional, Is.LessThan(51f));

        // Stacked aligned SFX still cannot exceed the contributors.
        var five = WeightedVibeBlend.Blend(beat, new List<
            WeightedVibeBlend.Contribution>
        {
            new WeightedVibeBlend.Contribution(quietEmo808,
                WeightedVibeBlend.SfxWeight, 1f),
            new WeightedVibeBlend.Contribution(quietEmo808,
                WeightedVibeBlend.SfxWeight, 1f),
            new WeightedVibeBlend.Contribution(quietEmo808,
                WeightedVibeBlend.SfxWeight, 1f),
            new WeightedVibeBlend.Contribution(quietEmo808,
                WeightedVibeBlend.SfxWeight, 1f),
            new WeightedVibeBlend.Contribution(quietEmo808,
                WeightedVibeBlend.SfxWeight, 1f)
        });
        Assert.That(five.dark, Is.LessThanOrEqualTo(75.05f));
        Assert.That(five.emotional,
            Is.GreaterThanOrEqualTo(50.95f));
    }

    // --- Clarity (spec §9/§12) ---

    [Test]
    public void FocusedProfile_ClarityFarAboveEvenSpread()
    {
        var focused = VibeClarityPolicy.Evaluate(
            Profile(85f, 5f, 78f, 10f, 6f, 15f, 8f, 5f), 20f);
        var flat = VibeClarityPolicy.Evaluate(
            Profile(45f, 50f, 48f, 52f, 47f, 55f, 50f, 45f), 20f);

        // The flat profile has a far larger vibe SUM but no identity.
        Assert.That(focused.finalClarity,
            Is.GreaterThan(flat.finalClarity + 15f));
        Assert.That(flat.separation, Is.LessThan(.25f));
    }

    [Test]
    public void ChaosMultiplier_FollowsSpecCurve()
    {
        Assert.That(VibeClarityPolicy.ChaosMultiplier(35f),
            Is.EqualTo(1f).Within(.001f));
        Assert.That(VibeClarityPolicy.ChaosMultiplier(20f),
            Is.EqualTo(1f).Within(.001f));
        Assert.That(VibeClarityPolicy.ChaosMultiplier(60f),
            Is.EqualTo(.90f).Within(.01f));
        Assert.That(VibeClarityPolicy.ChaosMultiplier(80f),
            Is.EqualTo(.70f).Within(.01f));
        Assert.That(VibeClarityPolicy.ChaosMultiplier(100f),
            Is.EqualTo(.45f).Within(.001f));

        var previous = 2f;
        for (var chaos = 0f; chaos <= 100f; chaos += 5f)
        {
            var current = VibeClarityPolicy.ChaosMultiplier(chaos);
            Assert.That(current, Is.LessThanOrEqualTo(previous + .0001f),
                "the curve must be monotonically non-increasing");
            previous = current;
        }
    }

    // --- Release modifier (identity + genre strength) ---

    [Test]
    public void Identity_FollowsBands()
    {
        Assert.That(VibeQualityPolicy.IdentityForClarity(85f),
            Is.EqualTo(12f).Within(.01f));
        Assert.That(VibeQualityPolicy.IdentityForClarity(75f),
            Is.EqualTo(10f).Within(.01f));
        Assert.That(VibeQualityPolicy.IdentityForClarity(65f),
            Is.EqualTo(6.67f).Within(.05f));
        Assert.That(VibeQualityPolicy.IdentityForClarity(50f),
            Is.EqualTo(0f).Within(.01f));
        Assert.That(VibeQualityPolicy.IdentityForClarity(40f),
            Is.EqualTo(-3f).Within(.05f));
        Assert.That(VibeQualityPolicy.IdentityForClarity(20f),
            Is.EqualTo(-6f).Within(.01f));

        // Continuous: no adjacent clarity value may jump the identity.
        // The steepest transition (clarity 78→81, +6→+10) ramps at ~1.33
        // per point — a smooth slope, not a step.
        var previous = VibeQualityPolicy.IdentityForClarity(0f);
        for (var clarity = 1f; clarity <= 100f; clarity += 1f)
        {
            var current = VibeQualityPolicy.IdentityForClarity(clarity);
            Assert.That(Mathf.Abs(current - previous), Is.LessThan(1.5f));
            previous = current;
        }
    }

    [Test]
    public void GenreStrength_FollowsQualityBands()
    {
        Assert.AreEqual(-6, VibeQualityPolicy.GenreStrengthForQuality(0f));
        Assert.AreEqual(-6, VibeQualityPolicy.GenreStrengthForQuality(39.9f));
        Assert.AreEqual(0, VibeQualityPolicy.GenreStrengthForQuality(40f));
        Assert.AreEqual(0, VibeQualityPolicy.GenreStrengthForQuality(59f));
        Assert.AreEqual(10, VibeQualityPolicy.GenreStrengthForQuality(60f));
        Assert.AreEqual(10, VibeQualityPolicy.GenreStrengthForQuality(74f));
        Assert.AreEqual(15, VibeQualityPolicy.GenreStrengthForQuality(75f));
        Assert.AreEqual(15, VibeQualityPolicy.GenreStrengthForQuality(89f));
        Assert.AreEqual(18, VibeQualityPolicy.GenreStrengthForQuality(90f));
    }

    [Test]
    public void ReleaseModifier_ClearDirectionEarnsIdentityAndStrength()
    {
        // The player's "strong persona" case: Emotional 85 / Dreamy 75 /
        // Dark 60, rest low. EmoRap quality 77 -> +15 strength, clarity
        // ~77 -> +10 identity.
        var result = VibeQualityPolicy.EvaluateReleaseModifier(
            Profile(85f, 75f, 60f, 15f, 10f, 18f, 10f, 12f), 20f);
        Assert.That(result.identityScore, Is.GreaterThanOrEqualTo(6f));
        Assert.AreEqual(SongGenre.EmoRap, result.genre);
        Assert.AreEqual(15, result.genreStrengthScore);
        Assert.That(result.modifier,
            Is.GreaterThanOrEqualTo(15f),
            "a clear, mature style must move the rating far more than ±6");

        // The flat "a bit of everything" case: no real lead, no genre
        // combo fits the Top 3, both components punish.
        var flat = VibeQualityPolicy.EvaluateReleaseModifier(
            Profile(45f, 15f, 15f, 45f, 12f, 10f, 40f, 42f), 20f);
        Assert.That(flat.identityScore, Is.LessThanOrEqualTo(0f));
        Assert.AreEqual(SongGenre.Undefined, flat.genre);
        Assert.AreEqual(-6, flat.genreStrengthScore);
        Assert.That(flat.modifier, Is.LessThanOrEqualTo(-5f));

        // Total bounds.
        Assert.That(result.modifier, Is.LessThanOrEqualTo(30f));
        Assert.That(flat.modifier,
            Is.GreaterThanOrEqualTo(VibeQualityPolicy.ModifierMinimum));
    }

    [Test]
    public void StackedPremiumSfx_ChainClarifiesThenChaoticSpillDilutes()
    {
        // Case A: no SFX — moderate clarity, neutral modifier.
        var none = VibeQualityPolicy.EvaluateReleaseModifier(
            ModestEmoSource(), 25f);
        Assert.That(none.modifier, Is.EqualTo(0f).Within(.1f));

        // Case B/C: matched premium SFX clarifies the identity.
        var blended = WeightedVibeBlend.Blend(ModestEmoSource(),
            One(PremiumEmoSfx()));
        var withOne = VibeQualityPolicy.EvaluateReleaseModifier(blended, 25f);
        Assert.That(withOne.clarity.finalClarity,
            Is.GreaterThan(none.clarity.finalClarity));
        Assert.That(withOne.modifier,
            Is.GreaterThanOrEqualTo(none.modifier));

        // Case D/E: five wild-direction premium SFX spread the profile.
        var wild = new List<WeightedVibeBlend.Contribution>();
        for (var index = 0; index < 5; index++)
            wild.Add(new WeightedVibeBlend.Contribution(HyperpopSfx(),
                WeightedVibeBlend.SfxWeight, 1f));
        var muddy = VibeQualityPolicy.EvaluateReleaseModifier(
            WeightedVibeBlend.Blend(ModestEmoSource(), wild), 82f);

        Assert.That(muddy.clarity.finalClarity,
            Is.LessThan(withOne.clarity.finalClarity));
        Assert.That(muddy.modifier,
            Is.LessThan(withOne.modifier),
            "scattered vibes plus chaos must lose the identity bonus");
        Assert.That(muddy.modifier,
            Is.GreaterThanOrEqualTo(VibeQualityPolicy.ModifierMinimum));
    }

    [Test]
    public void GenreResolver_ReadsRawVibe_UntouchedByClarity()
    {
        var raw = Profile(82f, 61f, 76f, 15f, 10f, 30f, 18f, 8f);
        var genre = SongGenreResolver.Resolve(raw);
        Assert.AreEqual(SongGenre.EmoRap, genre.genre);

        // Clarity evaluation must not mutate the raw profile.
        var before = raw.Clone();
        VibeQualityPolicy.EvaluateReleaseModifier(raw, 90f);
        Assert.AreEqual(before.emotional, raw.emotional);
        Assert.AreEqual(before.dark, raw.dark);
    }

    // --- Integration: sampler blend + 808 task evidence (spec §23.9) ---

    [Test]
    public void SamplerBlend_UsesWeights_AndKeeps808Evidence()
    {
        var host = new GameObject("Vibe blend sampler test");
        host.SetActive(false);
        var demo = host.AddComponent<ShowMeTheRapDemo>();
        try
        {
            var demoType = typeof(ShowMeTheRapDemo);
            var library = (List<MusicFileData>)demoType
                .GetField("firstChapterMusicLibrary", Private)
                .GetValue(demo);
            library.Clear();
            library.Add(new MusicFileData
            {
                id = "beat", type = MusicFileType.Beat,
                displayName = "emo_beat.wav",
                vibeProfile = EmoSource(), vibeManualOverride = true
            });
            library.Add(new MusicFileData
            {
                id = "sfx_808", type = MusicFileType.SFX,
                displayName = "premium_emo_808.wav",
                vibeProfile = PremiumEmoSfx(), vibeManualOverride = true,
                tags = new List<string> { "808" }
            });
            var placements = new List<SfxPlacementData>
            {
                new SfxPlacementData
                {
                    sfxFileId = "sfx_808", gain = .8f, timeNormalized = .5f
                }
            };

            demoType
                .GetMethod("BlendSfxSamplerResultVibe", Private)
                .Invoke(demo, new object[] {
                    library[0], (IReadOnlyList<SfxPlacementData>)placements });

            var blended = library[0].vibeProfile;
            // (70×1 + 90×.35×.8) / (1 + .35×.8) = 76.1 — weighted, not +25.
            Assert.That(blended.emotional,
                Is.EqualTo((70f + 90f * .35f * .8f) / (1f + .35f * .8f))
                    .Within(.1f));
            Assert.That(blended.emotional, Is.LessThan(80f),
                "one placement must not stack the profile anywhere near 95");

            // 808 task evidence keeps its exact legacy thresholds.
            var evidence = demoType
                .GetMethod("ApplySfxSamplerEmoRapEvidence", Private)
                .Invoke(demo, new object[] {
                    library[0], (IReadOnlyList<SfxPlacementData>)placements });
            Assert.IsTrue((bool)evidence);
            var traits = library[0].emoRapTraits;
            Assert.That(traits.bass, Is.EqualTo(80f).Within(.01f));
            Assert.IsTrue(EmoRapBeatPolicy.Evaluate(library[0]).bass);

            var quiet = new List<SfxPlacementData>
            {
                new SfxPlacementData
                {
                    sfxFileId = "sfx_808", gain = .5f, timeNormalized = .2f
                }
            };
            var quietBeat = new MusicFileData
            {
                id = "quiet_beat", type = MusicFileType.Beat,
                displayName = "quiet.wav", vibeProfile = EmoSource(),
                vibeManualOverride = true
            };
            demoType
                .GetMethod("ApplySfxSamplerEmoRapEvidence", Private)
                .Invoke(demo, new object[] {
                    quietBeat, (IReadOnlyList<SfxPlacementData>)quiet });
            Assert.IsFalse(EmoRapBeatPolicy.Evaluate(quietBeat).bass,
                "a gain .5 placement must stay below the 60-point threshold");
        }
        finally
        {
            Object.DestroyImmediate(host);
        }
    }
}
