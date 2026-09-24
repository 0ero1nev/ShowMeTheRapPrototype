using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

public sealed class ChaosReactionSystemTests
{
    private ChaosReactionManager manager;

    [SetUp]
    public void SetUp()
    {
        manager = new ChaosReactionManager(ChaosReactionConfigLoader.Load());
        manager.Memory.Clear();
    }

    [TestCase(0f, ChaosLevel.Clean)]
    [TestCase(15f, ChaosLevel.Clean)]
    [TestCase(15.01f, ChaosLevel.Off)]
    [TestCase(30f, ChaosLevel.Off)]
    [TestCase(50f, ChaosLevel.Weird)]
    [TestCase(70f, ChaosLevel.Cursed)]
    [TestCase(90f, ChaosLevel.InternetPoison)]
    [TestCase(100f, ChaosLevel.CultEvent)]
    public void ChaosLevelMappingMatchesDesign(float chaos,
        ChaosLevel expected)
    {
        Assert.AreEqual(expected, manager.CalculateChaosLevel(chaos));
    }

    [TestCase(0f, false)]
    [TestCase(20f, false)]
    [TestCase(34.99f, false)]
    [TestCase(35f, true)]
    [TestCase(100f, true)]
    public void SpecializedReactionStartsAtLightChaos(float chaos,
        bool expected)
    {
        Assert.AreEqual(expected,
            ChaosReactionManager.ShouldUseSpecializedReaction(chaos));
    }

    [Test]
    public void SameSeedAndAudioRebuildExactProfile()
    {
        var features = DogPoisonFeatures();
        var options = ForcedPoisonOptions(129831);
        var first = manager.RegenerateWithSeed("release_dog", features,
            8, true, options.fixedSeed, options);
        var second = manager.RegenerateWithSeed("release_dog", features,
            8, true, options.fixedSeed, options);

        Assert.AreEqual(JsonUtility.ToJson(first), JsonUtility.ToJson(second));
    }

    [Test]
    public void DogAndRepetitionShareOneReactionTheme()
    {
        var features = DogPoisonFeatures();
        var options = ForcedPoisonOptions(22017);
        var profile = manager.RegenerateWithSeed("release_dog", features,
            8, true, options.fixedSeed, options);

        Assert.AreEqual(ReleaseTheme.Dog, profile.theme);
        Assert.AreEqual(ReleaseTheme.Dog, profile.coverData.theme);
        Assert.AreEqual("dog_sound", profile.memorableElement);
        Assert.IsTrue(profile.comments.Any(comment =>
            comment.text.ToLowerInvariant().Contains("dog") ||
            comment.referencedFeature == "repetition"));
        Assert.Less(profile.comments.Count(comment =>
            comment.text.ToLowerInvariant().Contains("dog")),
            profile.comments.Count,
            "A theme must anchor the bit without taking over every comment.");
    }

    [Test]
    public void RetiredIgnoredOutcomeFallsBackToNormal()
    {
        var features = DogPoisonFeatures();
        var ignored = ForcedPoisonOptions(91);
        ignored.forceOutcome = true;
#pragma warning disable CS0618
        ignored.outcome = ReleaseOutcomeType.Ignored;
#pragma warning restore CS0618
        var normal = ForcedPoisonOptions(91);
        normal.forceOutcome = true;
        normal.outcome = ReleaseOutcomeType.Normal;

        var retired = manager.RegenerateWithSeed("ignored", features, 8,
            true, 91, ignored);
        var baseline = manager.RegenerateWithSeed("normal", features, 8,
            true, 91, normal);

        Assert.AreEqual(ReleaseOutcomeType.Normal, retired.outcome);
        Assert.AreEqual(baseline.comments.Count, retired.comments.Count);
    }

    [Test]
    public void ConfigurationDoesNotContainRetiredIgnoredOutcome()
    {
        var config = ChaosReactionConfigLoader.Load();

        Assert.IsFalse(config.outcomes.SelectMany(table => table.weights)
            .Any(weight => weight.id == "Ignored"));
        Assert.IsFalse(config.outcomeModifiers
            .Any(modifier => modifier.outcome == "Ignored"));
    }

    [Test]
    public void ConsecutiveReleasesAvoidRecentlyUsedCommentTemplates()
    {
        var features = DogPoisonFeatures();
        var options = ForcedPoisonOptions(31827);
        options.forceOutcome = true;
        options.outcome = ReleaseOutcomeType.Normal;

        var first = manager.GenerateReaction("cooldown_first", features,
            2, true, 1, options);
        var second = manager.GenerateReaction("cooldown_second", features,
            2, true, 2, options);
        var firstTemplates = first.comments.Select(comment =>
            comment.templateId).ToHashSet();
        var secondTemplates = second.comments.Select(comment =>
            comment.templateId).ToHashSet();

        Assert.That(firstTemplates, Has.None.Empty);
        Assert.That(secondTemplates, Has.None.Empty);
        Assert.That(firstTemplates.Intersect(secondTemplates), Is.Empty,
            "A fresh compatible template should win over one used by the previous release.");
    }

    [Test]
    public void CultEventLevelDoesNotGuaranteeCultOutcomeOrEvent()
    {
        var features = DogPoisonFeatures();
        features.chaosScore = 100f;
        var cultOutcomes = 0;
        var cultEvents = 0;
        const int samples = 300;
        for (var seed = 1; seed <= samples; seed++)
        {
            var profile = manager.RegenerateWithSeed("cult_" + seed,
                features, 4, true, seed);
            if (profile.outcome == ReleaseOutcomeType.Cult) cultOutcomes++;
            if (profile.becameCult) cultEvents++;
        }

        Assert.Less(cultOutcomes, samples * .12f);
        Assert.Less(cultEvents, samples * .10f);
        Assert.Greater(cultOutcomes, 0);
    }

    [Test]
    public void StoredProfileRoundTripsWithCommentsAndCover()
    {
        var profile = manager.RegenerateWithSeed("round_trip",
            DogPoisonFeatures(), 8, false, 7719,
            ForcedPoisonOptions(7719));
        var json = JsonUtility.ToJson(profile);
        var restored = JsonUtility.FromJson<ReleaseReactionProfile>(json);

        Assert.AreEqual(profile.seed, restored.seed);
        Assert.AreEqual(profile.displayTitle, restored.displayTitle);
        Assert.AreEqual(profile.comments.Count, restored.comments.Count);
        Assert.AreEqual(profile.coverData.mode, restored.coverData.mode);
    }

    [Test]
    public void MusicMasterPersistsProfileAsAnImmutableJsonSnapshot()
    {
        var profile = manager.RegenerateWithSeed("master_snapshot",
            DogPoisonFeatures(), 8, true, 4401,
            ForcedPoisonOptions(4401));
        var master = new MusicFileData
        {
            id = "master_snapshot",
            displayName = "snapshot.wav",
            type = MusicFileType.FullMix,
            reactionProfile = profile
        };
        master.CaptureReactionProfile();
        var restoredMaster = JsonUtility.FromJson<MusicFileData>(
            JsonUtility.ToJson(master));
        restoredMaster.RestoreReactionProfile();

        Assert.IsNotEmpty(restoredMaster.reactionProfileJson);
        Assert.IsNotNull(restoredMaster.reactionProfile);
        Assert.AreEqual(profile.seed, restoredMaster.reactionProfile.seed);
        Assert.AreEqual(profile.comments.Count,
            restoredMaster.reactionProfile.comments.Count);
    }

    [Test]
    public void ReleaseMemoryKeepsRecentAndRepresentativeRecords()
    {
        for (var index = 0; index < 22; index++)
        {
            var profile = manager.RegenerateWithSeed("memory_" + index,
                DogPoisonFeatures(), 4, true, 100 + index,
                ForcedPoisonOptions(100 + index));
            manager.Memory.Record(profile, DogPoisonFeatures(), index);
        }

        Assert.That(manager.Memory.Store.recent.Count,
            Is.InRange(10, 20));
        Assert.IsNotNull(manager.Memory.Store.mostMemeRelease);
        Assert.IsNotNull(manager.Memory.Store.mostHatedRelease);
        Assert.IsNotNull(manager.Memory.Store.highestChaosRelease);
    }

    private static ChaosAudioFeatureData DogPoisonFeatures() =>
        new ChaosAudioFeatureData
        {
            chaosScore = 85f,
            vocalTrackCount = 5,
            beatTrackCount = 1,
            sfxCount = 1,
            sfxTypes = new List<string> { "dog" },
            dominantGenre = "trap",
            clippingAmount = .25f,
            repetitionAmount = .86f,
            distortionAmount = .72f,
            durationSeconds = 94f,
            playerSongTitle = "NO SIGNAL"
        };

    private static ChaosGenerationOptions ForcedPoisonOptions(int seed) =>
        new ChaosGenerationOptions
        {
            useFixedSeed = true,
            fixedSeed = seed,
            forceChaosLevel = true,
            chaosLevel = ChaosLevel.InternetPoison,
            forceTheme = true,
            theme = ReleaseTheme.Dog,
            forceCoverMode = true,
            coverMode = CoverInterpretationMode.WrongGenre
        };
}
