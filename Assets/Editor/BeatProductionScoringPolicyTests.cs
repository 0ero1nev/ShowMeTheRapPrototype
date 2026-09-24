using System;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

public sealed class BeatProductionScoringPolicyTests
{
    private readonly List<AudioClip> clips = new List<AudioClip>();

    [TearDown]
    public void TearDown()
    {
        foreach (var clip in clips)
            if (clip != null) UnityEngine.Object.DestroyImmediate(clip);
        clips.Clear();
    }

    [Test]
    public void SameAudioAndTempoScoreTheSameRegardlessOfOrigin()
    {
        var clip = CreatePulseBeat("shared", 100f, false);
        var authored = Beat("player_beat", clip, 100f, "C minor");
        authored.tags = new List<string> { "player", "offline" };
        authored.energy = 20f;
        authored.chaos = 90f;
        var purchased = Beat("store_beat", clip, 100f, "C minor");
        purchased.tags = new List<string> { "store", "mastered", "expensive" };
        purchased.energy = 95f;
        purchased.chaos = 5f;

        var authoredScore = BeatProductionScoringPolicy.Analyze(
            new[] { authored });
        var purchasedScore = BeatProductionScoringPolicy.Analyze(
            new[] { purchased });

        Assert.AreEqual(authoredScore.total, purchasedScore.total);
        Assert.AreEqual(authoredScore.rhythm, purchasedScore.rhythm);
        Assert.AreEqual(authoredScore.compatibility,
            purchasedScore.compatibility);
        Assert.AreEqual(authoredScore.arrangement,
            purchasedScore.arrangement);
        Assert.AreEqual(authoredScore.soundDesign,
            purchasedScore.soundDesign);
        Assert.AreEqual(authoredScore.technical,
            purchasedScore.technical);
    }

    [Test]
    public void QuantizedBeatHasBetterRhythmThanJitteredBeat()
    {
        var quantized = BeatProductionScoringPolicy.Analyze(new[]
        {
            Beat("quantized", CreatePulseBeat("quantized", 120f, false),
                120f, "A minor")
        });
        var jittered = BeatProductionScoringPolicy.Analyze(new[]
        {
            Beat("jittered", CreatePulseBeat("jittered", 120f, true),
                120f, "A minor")
        });

        Assert.Greater(quantized.rhythm, jittered.rhythm);
    }

    [Test]
    public void ConflictingInstrumentalTempoAndKeyLoseCompatibility()
    {
        var firstClip = CreatePulseBeat("first", 100f, false);
        var secondClip = CreatePulseBeat("second", 100f, false);
        var compatible = BeatProductionScoringPolicy.Analyze(new[]
        {
            Beat("a", firstClip, 100f, "C minor"),
            Beat("b", secondClip, 100f, "C minor")
        });
        var conflicting = BeatProductionScoringPolicy.Analyze(new[]
        {
            Beat("a", firstClip, 100f, "C minor"),
            Beat("b", secondClip, 137f, "F# major")
        });

        Assert.Greater(compatible.compatibility,
            conflicting.compatibility);
        Assert.Greater(compatible.total, conflicting.total);
    }

    [Test]
    public void VocalAndAdlibNeverChangeBeatScore()
    {
        var beat = Beat("beat", CreatePulseBeat("beat", 100f, false),
            100f, "D minor");
        var vocal = new MusicFileData
        {
            id = "vocal", type = MusicFileType.Vocal,
            clip = CreatePulseBeat("vocal", 172f, true), bpm = 172f
        };
        var adlib = new MusicFileData
        {
            id = "adlib", type = MusicFileType.Adlib,
            clip = CreatePulseBeat("adlib", 60f, true), bpm = 60f
        };

        var beatOnly = BeatProductionScoringPolicy.Analyze(
            new List<MusicFileData> { beat });
        var withVoices = BeatProductionScoringPolicy.Analyze(
            new List<MusicFileData> { beat, vocal, adlib });

        Assert.AreEqual(beatOnly.total, withVoices.total);
        Assert.AreEqual(1, withVoices.instrumentalSourceCount);
    }

    [Test]
    public void SilentOrMissingAudioCannotReceiveDefaultPoints()
    {
        var silence = AudioClip.Create("silence", 8000, 1, 8000, false);
        clips.Add(silence);
        var silent = BeatProductionScoringPolicy.Analyze(new[]
        {
            Beat("silent", silence, 100f, "C minor")
        });
        var missing = BeatProductionScoringPolicy.Analyze(new[]
        {
            Beat("missing", null, 100f, "C minor")
        });

        Assert.AreEqual(0, silent.total);
        Assert.AreEqual(0, silent.instrumentalSourceCount);
        Assert.AreEqual(0, missing.total);
        Assert.AreEqual(0,
            BeatProductionScoringPolicy.ScoreClipTechnical(null));
    }

    [Test]
    public void EmptySerializedGridFallsBackToAudibleBeatAnalysis()
    {
        var clip = CreatePulseBeat("store_loop", 125f, false);
        var withoutGrid = BeatProductionScoringPolicy.Analyze(new[]
        {
            Beat("without_grid", clip, 125f, "C")
        });
        var withEmptyGrid = BeatProductionScoringPolicy.Analyze(new[]
        {
            Beat("with_empty_grid", clip, 125f, "C", NewPattern())
        });

        Assert.AreEqual(withoutGrid.total, withEmptyGrid.total);
        Assert.AreEqual(withoutGrid.rhythm, withEmptyGrid.rhythm);
        Assert.AreEqual(withoutGrid.patternStructure,
            withEmptyGrid.patternStructure);
        Assert.AreEqual(withoutGrid.arrangement,
            withEmptyGrid.arrangement);
        Assert.IsFalse(withEmptyGrid.usedPatternEvents);
    }

    [Test]
    public void GeneratedPatternMatrixPrintsEveryCurrentDimension()
    {
        var scenarios = BuildPatternScenarios();
        foreach (var scenario in scenarios)
        {
            var clip = scenario.pattern.events.Count == 0
                ? CreateSilentClip(scenario.name)
                : CreatePatternClip(scenario.name, scenario.pattern, 100f);
            var score = BeatProductionScoringPolicy.Analyze(new[]
            {
                Beat(scenario.name, clip, 100f, "C minor",
                    scenario.pattern)
            });
            TestContext.WriteLine(
                $"{scenario.name,-38} total={score.total,3} " +
                $"groove={score.rhythm,2}/30 " +
                $"structure={score.patternStructure,2}/25 " +
                $"arrangement={score.arrangement,2}/15 " +
                $"sound={score.soundDesign,2}/15 " +
                $"technical={score.technical,2}/10 " +
                $"compatibility={score.compatibility,1}/5 " +
                $"randomness={score.randomnessScore:0.00}");
            if (score.instrumentalSourceCount > 0)
                Assert.AreEqual(BeatProductionScoringPolicy.CurrentVersion,
                    score.version, scenario.name);
            Assert.IsTrue(score.usedPatternEvents || score.total == 0,
                scenario.name);
        }
    }

    [Test]
    public void RandomAndFloodFilledPatternsRespectAcceptanceCaps()
    {
        var scenarios = BuildPatternScenarios();
        var allSteps = ScoreScenario(scenarios[2]);
        var randomThirty = ScoreScenario(scenarios[3]);
        var randomSixty = ScoreScenario(scenarios[4]);

        Assert.LessOrEqual(allSteps.total, 40, "All 16 steps filled");
        Assert.LessOrEqual(randomThirty.total, 45,
            "Pure random 30% density");
        Assert.LessOrEqual(randomSixty.total, 40,
            "Pure random 60% density");
    }

    [Test]
    public void IntentionalPatternsOutscoreRandomPatterns()
    {
        var scenarios = BuildPatternScenarios();
        var randomThirty = ScoreScenario(scenarios[3]);
        var randomSixty = ScoreScenario(scenarios[4]);
        var basic = ScoreScenario(scenarios[5]);
        var withHat = ScoreScenario(scenarios[6]);
        var variation = ScoreScenario(scenarios[7]);
        var complex = ScoreScenario(scenarios[9]);

        Assert.That(basic.total, Is.InRange(55, 72));
        Assert.Greater(withHat.total, basic.total);
        Assert.That(withHat.total, Is.InRange(60, 78));
        Assert.That(variation.total, Is.InRange(70, 88));
        Assert.Greater(variation.total, withHat.total);
        Assert.Greater(complex.total, randomThirty.total + 25);
        Assert.Greater(complex.total, randomSixty.total + 30);
        Assert.GreaterOrEqual(complex.total, 78);
    }

    [Test]
    public void SingleLayerCompatibilityDoesNotRecycleOtherScores()
    {
        var scenarios = BuildPatternScenarios();
        var basic = ScoreScenario(scenarios[5]);
        var complex = ScoreScenario(scenarios[9]);

        Assert.AreEqual(3, basic.compatibility);
        Assert.AreEqual(3, complex.compatibility);
    }

    private BeatProductionScoreData ScoreScenario(PatternScenario scenario)
    {
        var clip = scenario.pattern.events.Count == 0
            ? CreateSilentClip(scenario.name)
            : CreatePatternClip(scenario.name, scenario.pattern, 100f);
        return BeatProductionScoringPolicy.Analyze(new[]
        {
            Beat(scenario.name, clip, 100f, "C minor", scenario.pattern)
        });
    }

    private List<PatternScenario> BuildPatternScenarios()
    {
        var scenarios = new List<PatternScenario>
        {
            new PatternScenario("1. Empty", NewPattern()),
            new PatternScenario("2. Single kick every bar",
                RepeatedPattern(new[] { 0 }, new int[0], new int[0])),
            new PatternScenario("3. All 16 steps filled", AllStepsPattern()),
            new PatternScenario("4. Pure random 30% density",
                RandomPattern(.30f, 301)),
            new PatternScenario("5. Pure random 60% density",
                RandomPattern(.60f, 601)),
            new PatternScenario("6. Stable basic kick/snare pattern",
                RepeatedPattern(new[] { 0, 7, 10 }, new[] { 4, 12 },
                    new int[0])),
            new PatternScenario("7. Stable pattern + hi-hat",
                RepeatedPattern(new[] { 0, 7, 10 }, new[] { 4, 12 },
                    new[] { 0, 2, 4, 6, 8, 10, 12, 14 })),
            new PatternScenario("8. Stable + variation every 4 bars",
                VariationPattern()),
            new PatternScenario("9. Perfect identical short loop",
                RepeatedPattern(new[] { 0, 8 }, new[] { 4, 12 },
                    new[] { 0, 4, 8, 12 })),
            new PatternScenario("10. Hand-designed complex beat",
                ComplexPattern())
        };
        return scenarios;
    }

    private static BeatPatternData NewPattern()
    {
        return new BeatPatternData
        {
            version = 1,
            stepsPerBar = 16,
            barCount = 4,
            trackCount = 5,
            events = new List<BeatPatternEventData>()
        };
    }

    private static BeatPatternData RepeatedPattern(int[] kicks,
        int[] snares, int[] hats)
    {
        var pattern = NewPattern();
        for (var bar = 0; bar < pattern.barCount; bar++)
        {
            AddSteps(pattern, bar, 0, kicks, .90f);
            AddSteps(pattern, bar, 1, snares, .78f);
            AddSteps(pattern, bar, 2, hats, .52f);
        }
        return pattern;
    }

    private static BeatPatternData AllStepsPattern()
    {
        var pattern = NewPattern();
        for (var bar = 0; bar < pattern.barCount; bar++)
        for (var track = 0; track < 3; track++)
        for (var step = 0; step < pattern.stepsPerBar; step++)
            Add(pattern, bar, track, step, .75f);
        return pattern;
    }

    private static BeatPatternData RandomPattern(float density, int seed)
    {
        var pattern = NewPattern();
        var random = new System.Random(seed);
        for (var bar = 0; bar < pattern.barCount; bar++)
        for (var track = 0; track < 3; track++)
        for (var step = 0; step < pattern.stepsPerBar; step++)
        {
            if (random.NextDouble() >= density) continue;
            Add(pattern, bar, track, step,
                .35f + (float)random.NextDouble() * .65f);
        }
        return pattern;
    }

    private static BeatPatternData VariationPattern()
    {
        var pattern = RepeatedPattern(new[] { 0, 7, 10 },
            new[] { 4, 12 }, new[] { 0, 2, 4, 6, 8, 10, 12, 14 });
        Add(pattern, 3, 0, 14, .74f);
        Add(pattern, 3, 1, 15, .48f);
        Add(pattern, 3, 3, 0, .62f);
        Add(pattern, 3, 3, 8, .58f);
        Add(pattern, 3, 4, 0, .70f);
        Add(pattern, 3, 4, 10, .64f);
        return pattern;
    }

    private static BeatPatternData ComplexPattern()
    {
        var pattern = NewPattern();
        var kickBars = new[]
        {
            new[] { 0, 3, 7, 10, 14 },
            new[] { 0, 3, 7, 10, 15 },
            new[] { 0, 2, 7, 10, 14 },
            new[] { 0, 3, 7, 10, 13, 15 }
        };
        var snareBars = new[]
        {
            new[] { 4, 12 }, new[] { 4, 12 },
            new[] { 4, 11 }, new[] { 4, 12, 15 }
        };
        for (var bar = 0; bar < pattern.barCount; bar++)
        {
            AddSteps(pattern, bar, 0, kickBars[bar], .90f);
            AddSteps(pattern, bar, 1, snareBars[bar], .78f);
            AddSteps(pattern, bar, 2,
                new[] { 0, 2, 4, 6, 8, 10, 12, 14 }, .48f);
            AddSteps(pattern, bar, 3,
                bar % 2 == 0 ? new[] { 0, 6, 10 } : new[] { 0, 7, 10 },
                .60f);
            AddSteps(pattern, bar, 4,
                bar == 3 ? new[] { 0, 7, 10, 14 } :
                    new[] { 0, 7, 10 }, .68f);
        }
        return pattern;
    }

    private static void AddSteps(BeatPatternData pattern, int bar, int track,
        int[] steps, float velocity)
    {
        foreach (var step in steps) Add(pattern, bar, track, step, velocity);
    }

    private static void Add(BeatPatternData pattern, int bar, int track,
        int step, float velocity)
    {
        pattern.events.Add(new BeatPatternEventData
        {
            bar = bar,
            track = track,
            step = step,
            velocity = velocity
        });
    }

    private AudioClip CreateSilentClip(string name)
    {
        var clip = AudioClip.Create(name, 8000, 1, 8000, false);
        clips.Add(clip);
        return clip;
    }

    private AudioClip CreatePatternClip(string name, BeatPatternData pattern,
        float bpm)
    {
        const int sampleRate = 8000;
        var secondsPerStep = 60f / bpm / 4f;
        var frameCount = Mathf.CeilToInt(pattern.barCount *
            pattern.stepsPerBar * secondsPerStep * sampleRate);
        var samples = new float[frameCount];
        var noise = new System.Random(1907);
        foreach (var item in pattern.events)
        {
            var start = Mathf.RoundToInt((item.bar * pattern.stepsPerBar +
                item.step) * secondsPerStep * sampleRate);
            var length = Mathf.RoundToInt(sampleRate *
                (item.track == 4 ? .14f : item.track == 3 ? .10f : .055f));
            for (var frame = 0; frame < length && start + frame < samples.Length;
                 frame++)
            {
                var time = frame / (float)sampleRate;
                var decay = Mathf.Exp(-frame /
                    (float)Mathf.Max(1, length) * (item.track == 4 ? 2.5f : 5f));
                float voice;
                switch (item.track)
                {
                    case 0:
                        voice = Mathf.Sin(2f * Mathf.PI * 82f * time) * .72f;
                        break;
                    case 1:
                        voice = ((float)noise.NextDouble() * 2f - 1f) * .42f +
                                Mathf.Sin(2f * Mathf.PI * 190f * time) * .18f;
                        break;
                    case 2:
                        voice = ((float)noise.NextDouble() * 2f - 1f) * .20f;
                        break;
                    case 3:
                        voice = Mathf.Sin(2f * Mathf.PI * 330f * time) * .24f;
                        break;
                    default:
                        voice = Mathf.Sin(2f * Mathf.PI * 55f * time) * .34f;
                        break;
                }
                samples[start + frame] += voice * decay * item.velocity;
            }
        }
        for (var index = 0; index < samples.Length; index++)
            samples[index] = (float)Math.Tanh(samples[index] * .92f) * .88f;
        var clip = AudioClip.Create(name, samples.Length, 1, sampleRate, false);
        Assert.IsTrue(clip.SetData(samples, 0));
        clips.Add(clip);
        return clip;
    }

    private MusicFileData Beat(string id, AudioClip clip, float bpm,
        string key, BeatPatternData beatPattern = null)
    {
        return new MusicFileData
        {
            id = id,
            type = MusicFileType.Beat,
            clip = clip,
            bpm = bpm,
            key = key,
            beatPattern = beatPattern
        };
    }

    private sealed class PatternScenario
    {
        public readonly string name;
        public readonly BeatPatternData pattern;

        public PatternScenario(string name, BeatPatternData pattern)
        {
            this.name = name;
            this.pattern = pattern;
        }
    }

    private AudioClip CreatePulseBeat(string name, float bpm, bool jittered)
    {
        const int sampleRate = 8000;
        const float duration = 8f;
        var samples = new float[Mathf.RoundToInt(sampleRate * duration)];
        var interval = 60f / bpm / 2f;
        var pulse = 0;
        for (var time = 0f; time < duration; time += interval)
        {
            var jitter = jittered
                ? new[] { -.057f, .041f, .069f, -.033f }[pulse % 4]
                : 0f;
            var start = Mathf.Clamp(Mathf.RoundToInt((time + jitter) *
                sampleRate), 0, samples.Length - 1);
            var pulseFrames = Mathf.RoundToInt(sampleRate * .045f);
            var section = Mathf.Clamp(start * 4 / samples.Length, 0, 3);
            var amplitude = new[] { .48f, .62f, .54f, .72f }[section];
            for (var frame = 0; frame < pulseFrames &&
                 start + frame < samples.Length; frame++)
            {
                var decay = 1f - frame / (float)pulseFrames;
                var low = Mathf.Sin(2f * Mathf.PI * 90f * frame /
                                    sampleRate);
                var high = Mathf.Sin(2f * Mathf.PI * 1200f * frame /
                                     sampleRate) * .28f;
                samples[start + frame] += (low + high) * amplitude * decay;
            }
            pulse++;
        }

        var clip = AudioClip.Create(name, samples.Length, 1,
            sampleRate, false);
        Assert.IsTrue(clip.SetData(samples, 0));
        clips.Add(clip);
        return clip;
    }
}
