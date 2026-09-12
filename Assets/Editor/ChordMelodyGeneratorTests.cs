using System;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

public sealed class ChordMelodyGeneratorTests
{
    private static readonly ChordId[] DefaultProgression =
        { ChordId.Am, ChordId.F, ChordId.C, ChordId.G };

    [Test]
    public void ShipsEightPatternsForEveryStyle()
    {
        Assert.AreEqual(32, ChordMelodyGenerator.Patterns.Count);
        foreach (MelodyStyleId style in Enum.GetValues(
                     typeof(MelodyStyleId)))
            Assert.AreEqual(8,
                ChordMelodyGenerator.GetPatterns(style).Count,
                $"{style} must own an independent eight-pattern pool.");
        Assert.That(ChordMelodyGenerator.Patterns.All(pattern =>
            pattern != null && !string.IsNullOrWhiteSpace(pattern.id) &&
            !string.IsNullOrWhiteSpace(pattern.family) &&
            pattern.notes != null && pattern.notes.Length > 0));
    }

    [Test]
    public void FourChordsGenerateOnlyOrdinaryFiveBySixteenGridEvents()
    {
        var generated = new ChordMelodyGenerator().Generate(
            DefaultProgression, ChordMelodyGenerator.Patterns[0], 1708);

        Assert.That(generated.events.Count, Is.GreaterThanOrEqualTo(8));
        Assert.That(generated.events.All(note =>
            note.step >= 0 && note.step < 16 &&
            note.noteIndex >= 0 && note.noteIndex < 5 &&
            note.octaveOffset >= -1 && note.octaveOffset <= 1 &&
            note.duration >= 1 && note.velocity > 0f &&
            note.velocity <= 1f));
        for (var bar = 0; bar < 4; bar++)
            Assert.That(generated.events.Any(note => note.step / 4 == bar),
                $"Bar {bar + 1} must contain generated Melody events.");
    }

    [Test]
    public void GenerationIsDeterministicAndDoesNotMutateProgression()
    {
        var progression = (ChordId[])DefaultProgression.Clone();
        var generator = new ChordMelodyGenerator();
        var first = generator.Generate(progression,
            ChordMelodyGenerator.Patterns[3], 44);
        var second = generator.Generate(progression,
            ChordMelodyGenerator.Patterns[3], 44);

        CollectionAssert.AreEqual(DefaultProgression, progression);
        CollectionAssert.AreEqual(
            first.events.Select(NoteKey).ToArray(),
            second.events.Select(NoteKey).ToArray());
    }

    [Test]
    public void VariationsChangePatternWithoutChangingFourChords()
    {
        var progression = (ChordId[])DefaultProgression.Clone();
        var generator = new ChordMelodyGenerator();
        var baseline = generator.Generate(progression,
            ChordMelodyGenerator.Patterns[0], 10);
        var changed = false;
        for (var seed = 11; seed < 30 && !changed; seed++)
        {
            var variation = generator.Generate(progression,
                ChordMelodyGenerator.Patterns[0], seed);
            changed = !baseline.events.Select(NoteKey).SequenceEqual(
                variation.events.Select(NoteKey));
        }

        Assert.IsTrue(changed, "Variation seeds should offer another phrase.");
        CollectionAssert.AreEqual(DefaultProgression, progression,
            "Variation must never reroll the selected chords.");
    }

    [Test]
    public void ChordsResolveToDifferentSafeLanePalettes()
    {
        var am = Enumerable.Range(0, 5)
            .Select(tone => ChordMelodyGenerator.ResolveChordTone(
                ChordId.Am, tone)).ToArray();
        var f = Enumerable.Range(0, 5)
            .Select(tone => ChordMelodyGenerator.ResolveChordTone(
                ChordId.F, tone)).ToArray();

        Assert.That(am.All(lane => lane >= 0 && lane < 5));
        Assert.That(f.All(lane => lane >= 0 && lane < 5));
        CollectionAssert.AreNotEqual(am, f);
    }

    [Test]
    public void GeneratorRejectsAnythingOtherThanFourBars()
    {
        Assert.Throws<ArgumentException>(() =>
            new ChordMelodyGenerator().Generate(
                new[] { ChordId.Am, ChordId.F },
                ChordMelodyGenerator.Patterns[0], 1));
    }

    [Test]
    public void FixedProgressionAndSeedKeepAllStylesMusicallyDistinct()
    {
        const int seed = 1708;
        var generator = new ChordMelodyGenerator();
        var sad = generator.Generate(DefaultProgression,
            MelodyStyleId.Sad, seed);
        var happy = generator.Generate(DefaultProgression,
            MelodyStyleId.Happy, seed);
        var dreamy = generator.Generate(DefaultProgression,
            MelodyStyleId.Dreamy, seed);
        var hype = generator.Generate(DefaultProgression,
            MelodyStyleId.Hype, seed);

        Assert.Less(AveragePitch(sad), AveragePitch(dreamy));
        Assert.Greater(OnBeatRatio(happy), OnBeatRatio(dreamy));
        Assert.Greater(hype.events.Count, sad.events.Count);
        Assert.Greater(AverageDuration(sad), AverageDuration(hype));
        Assert.Greater(AverageLeap(dreamy), AverageLeap(happy));
        Assert.Greater(FinalBarAscendingScore(hype), 0);
    }

    [Test]
    public void EveryStyleHonorsItsProfileAndRequiredEnding()
    {
        var generator = new ChordMelodyGenerator();
        foreach (MelodyStyleId style in Enum.GetValues(
                     typeof(MelodyStyleId)))
        {
            var profile = ChordMelodyGenerator.GetProfile(style);
            var generated = generator.Generate(DefaultProgression, style, 99);
            Assert.That(generated.events.Count,
                Is.InRange(profile.minNotes, profile.maxNotes), style.ToString());
            Assert.That(generated.events.All(note =>
                note.velocity >= profile.minVelocity - .001f &&
                note.velocity <= profile.maxVelocity + .081f));
            Assert.AreEqual(style, generated.style);
            Assert.IsFalse(string.IsNullOrWhiteSpace(generated.patternFamily));
        }
    }

    private static float AveragePitch(GeneratedMelody melody) =>
        (float)melody.events.Average(note => note.PitchValue);

    private static float AverageDuration(GeneratedMelody melody) =>
        (float)melody.events.Average(note => note.duration);

    private static float RepeatRatio(GeneratedMelody melody)
    {
        if (melody.events.Count < 2) return 0f;
        var repeats = 0;
        for (var index = 1; index < melody.events.Count; index++)
            if (melody.events[index].PitchValue ==
                melody.events[index - 1].PitchValue) repeats++;
        return repeats / (float)(melody.events.Count - 1);
    }

    private static float OnBeatRatio(GeneratedMelody melody) =>
        melody.events.Count(note => note.step % 4 == 0) /
        (float)melody.events.Count;

    private static float AverageLeap(GeneratedMelody melody)
    {
        if (melody.events.Count < 2) return 0f;
        var sum = 0f;
        for (var index = 1; index < melody.events.Count; index++)
            sum += Mathf.Abs(melody.events[index].PitchValue -
                             melody.events[index - 1].PitchValue);
        return sum / (melody.events.Count - 1);
    }

    private static int FinalBarAscendingScore(GeneratedMelody melody)
    {
        var notes = melody.events.Where(note => note.step >= 12)
            .OrderBy(note => note.step).ToArray();
        var score = 0;
        for (var index = 1; index < notes.Length; index++)
            score += Math.Sign(notes[index].PitchValue -
                               notes[index - 1].PitchValue);
        return score;
    }

    private static string NoteKey(MelodyNoteEvent note)
        => $"{note.step}:{note.noteIndex}:{note.octaveOffset}:" +
           $"{note.duration}:{note.velocity:F4}";
}

public sealed class ChordModeIntegrationTests
{
    private const BindingFlags Private =
        BindingFlags.Instance | BindingFlags.Static | BindingFlags.NonPublic;
    private GameObject host;
    private ShowMeTheRapDemo demo;

    [SetUp]
    public void SetUp()
    {
        host = new GameObject("Chord Mode integration test");
        host.SetActive(false);
        demo = host.AddComponent<ShowMeTheRapDemo>();
        Set("internetDistrictStoryUnlocked", true);
    }

    [TearDown]
    public void TearDown() => Object.DestroyImmediate(host);

    [Test]
    public void ChapterTwoUnlocksChordModeAndChapterOneDoesNot()
    {
        Set("internetDistrictStoryUnlocked", false);
        Set("chordModeUnlocked", false);
        Assert.IsFalse((bool)Call("IsChordModeUnlocked"));

        Set("internetDistrictStoryUnlocked", true);
        Assert.IsTrue((bool)Call("IsChordModeUnlocked"));
    }

    [Test]
    public void GeneratedMelodyUsesExistingTrackAndPreservesOtherTracks()
    {
        var pattern = Get<bool[,]>("pattern");
        pattern[0, 3] = true;
        pattern[1, 7] = true;
        pattern[2, 9] = true;
        pattern[4, 12] = true;
        Call("GenerateChordModeMelody");

        Call("ApplyGeneratedChordMelodyToGrid");

        Assert.IsTrue(pattern[0, 3]);
        Assert.IsTrue(pattern[1, 7]);
        Assert.IsTrue(pattern[2, 9]);
        Assert.IsTrue(pattern[4, 12]);
        var generated = Get<GeneratedMelody>("chordModeGeneratedMelody");
        var lanes = Get<int[,]>("melodyLaneLengths");
        foreach (var note in generated.events)
        {
            Assert.IsTrue(pattern[3, note.step]);
            Assert.Greater(lanes[note.noteIndex, note.step], 0);
        }
    }

    [Test]
    public void ExistingMelodyRequiresConfirmationBeforeReplacement()
    {
        var pattern = Get<bool[,]>("pattern");
        var lanes = Get<int[,]>("melodyLaneLengths");
        pattern[3, 5] = true;
        lanes[2, 5] = 2;
        Get<int[]>("melodyPitches")[5] = 2;
        Get<int[]>("melodyLengths")[5] = 2;
        Call("GenerateChordModeMelody");

        Call("TryCommitChordModeMelody");

        Assert.IsTrue(Get<bool>("chordModeReplaceConfirmationOpen"));
        Assert.IsTrue(pattern[3, 5]);
        Assert.AreEqual(2, lanes[2, 5]);
    }

    [Test]
    public void CommitWritesGridMetadataAndReturnsToMelodyMode()
    {
        Call("GenerateChordModeMelody");
        Set("chordModeOpen", true);

        Call("CommitChordModeMelody");

        Assert.IsFalse(Get<bool>("chordModeOpen"));
        var metadata = Get<ChordModeData>("committedChordModeData");
        Assert.NotNull(metadata);
        Assert.IsTrue(metadata.usedChordMode);
        Assert.AreEqual(4, metadata.progression.Length);
        Assert.IsFalse(string.IsNullOrWhiteSpace(metadata.patternId));
        Assert.IsTrue((bool)Call("HasCommittedMelody"));
    }

    [Test]
    public void EveryStyleLoadsAClearlyDifferentRecommendedProgression()
    {
        var expected = new[]
        {
            new[] { ChordId.Am, ChordId.Dm, ChordId.F, ChordId.E },
            new[] { ChordId.C, ChordId.F, ChordId.G, ChordId.C },
            new[] { ChordId.Cmaj7, ChordId.Am7, ChordId.Fmaj7, ChordId.Em7 },
            new[] { ChordId.Em, ChordId.D, ChordId.C, ChordId.B7 }
        };
        var actual = new ChordId[4][];
        for (var style = 0; style < 4; style++)
        {
            Call("SelectChordModeStyle", style);
            actual[style] = (ChordId[])
                Get<ChordId[]>("chordModeProgression").Clone();
            CollectionAssert.AreEqual(expected[style], actual[style]);
        }

        for (var left = 0; left < actual.Length; left++)
        for (var right = left + 1; right < actual.Length; right++)
            Assert.GreaterOrEqual(actual[left].Zip(actual[right],
                    (a, b) => a != b).Count(different => different), 3,
                $"Styles {left} and {right} need clearly different chords.");
    }

    [Test]
    public void SelectingAMoodUpdatesTheDraftWithoutStartingPlayback()
    {
        Set("melodyInstrument", 7);
        Call("SelectChordModeStyle", (int)MelodyStyleId.Dreamy);

        Assert.NotNull(Get<GeneratedMelody>("chordModeGeneratedMelody"));
        Assert.IsNull(Get<AudioClip>("chordModePreviewClip"));
        Assert.IsNull(Get<AudioClip>("chordModePadPreviewClip"));
        Assert.AreEqual(7, Get<int>("melodyInstrument"),
            "Changing the chord mood must preserve the player's timbre.");
    }

    [Test]
    public void ChoosingAVariationImmediatelyStartsItsPreview()
    {
        var audioHost = new GameObject("Chord variation preview audio");
        var source = audioHost.AddComponent<AudioSource>();
        Set("beatSource", source);
        Call("GenerateChordModeMelody");
        var previousSeed = Get<int>("chordModeVariationSeed");

        try
        {
            Call("PreviewNextChordModeVariation");

            Assert.AreEqual(previousSeed + 1,
                Get<int>("chordModeVariationSeed"));
            var preview = Get<AudioClip>("chordModePreviewClip");
            Assert.NotNull(preview);
            Assert.AreSame(preview, source.clip);
            Assert.IsTrue(source.isPlaying,
                "Choosing another variation should start playback immediately.");
        }
        finally
        {
            source.Stop();
            source.clip = null;
            var preview = Get<AudioClip>("chordModePreviewClip");
            if (preview != null) Object.DestroyImmediate(preview);
            Set("chordModePreviewClip", null);
            Object.DestroyImmediate(audioHost);
        }
    }

    [Test]
    public void ExtendedChordPadsUseTheExpectedSeventhChordQualities()
    {
        CollectionAssert.AreEqual(new[] { 0, 4, 7, 11 },
            (int[])Call("ChordModePadIntervals", ChordId.Cmaj7));
        CollectionAssert.AreEqual(new[] { 0, 3, 7, 10 },
            (int[])Call("ChordModePadIntervals", ChordId.Am7));
        CollectionAssert.AreEqual(new[] { 0, 4, 7, 10 },
            (int[])Call("ChordModePadIntervals", ChordId.B7));
    }

    [Test]
    public void OldSavedProgressionMigratesToTheStylesFixedChords()
    {
        var oldSave = new ChordModeData
        {
            usedChordMode = true,
            style = MelodyStyleId.Hype,
            progression = new[]
                { ChordId.G, ChordId.Em, ChordId.C, ChordId.G },
            patternId = "Hype_01",
            variationSeed = 8
        };

        Call("RestoreChordModeSessionData", oldSave, true, true);

        CollectionAssert.AreEqual(
            new[] { ChordId.Em, ChordId.D, ChordId.C, ChordId.B7 },
            Get<ChordId[]>("chordModeProgression"));
        CollectionAssert.AreEqual(
            new[] { ChordId.Em, ChordId.D, ChordId.C, ChordId.B7 },
            Get<ChordModeData>("committedChordModeData").progression);
    }

    private void Set(string name, object value) => typeof(ShowMeTheRapDemo)
        .GetField(name, Private).SetValue(demo, value);

    private T Get<T>(string name) => (T)typeof(ShowMeTheRapDemo)
        .GetField(name, Private).GetValue(demo);

    private object Call(string name, params object[] args) =>
        typeof(ShowMeTheRapDemo).GetMethod(name, Private)
            .Invoke(demo, args);
}
