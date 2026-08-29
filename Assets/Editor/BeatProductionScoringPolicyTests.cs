using System.Collections.Generic;
using NUnit.Framework;

public sealed class BeatProductionScoringPolicyTests
{
    [Test]
    public void VocalAndAdlibNeverChangeBeatScore()
    {
        var beat = Beat("beat", 100f, 72f, 18f);
        var vocal = new MusicFileData
        {
            id = "vocal", type = MusicFileType.Vocal,
            bpm = 172f, energy = 100f, chaos = 100f
        };
        var adlib = new MusicFileData
        {
            id = "adlib", type = MusicFileType.Adlib,
            bpm = 60f, energy = 0f, chaos = 100f
        };

        var beatOnly = BeatProductionScoringPolicy.Analyze(
            new List<MusicFileData> { beat });
        var withVoices = BeatProductionScoringPolicy.Analyze(
            new List<MusicFileData> { beat, vocal, adlib });

        Assert.AreEqual(beatOnly.total, withVoices.total);
        Assert.AreEqual(beatOnly.compatibility, withVoices.compatibility);
        Assert.AreEqual(1, withVoices.instrumentalSourceCount);
    }

    [Test]
    public void ConflictingInstrumentalBpmsLoseCompatibility()
    {
        var compatible = BeatProductionScoringPolicy.Analyze(
            new List<MusicFileData>
            {
                Beat("a", 100f, 70f, 18f),
                Beat("b", 103f, 74f, 22f)
            });
        var conflicting = BeatProductionScoringPolicy.Analyze(
            new List<MusicFileData>
            {
                Beat("a", 100f, 70f, 18f),
                Beat("b", 145f, 74f, 22f)
            });

        Assert.Greater(compatible.compatibility,
            conflicting.compatibility);
        Assert.Greater(compatible.total, conflicting.total);
    }

    [Test]
    public void InstrumentalLayersProduceARealNonZeroScore()
    {
        var result = BeatProductionScoringPolicy.Analyze(
            new List<MusicFileData>
            {
                Beat("store_mixer_beat_01", 92f, 82f, 22f),
                new MusicFileData
                {
                    id = "sample", type = MusicFileType.Sample,
                    bpm = 92f, energy = 68f, chaos = 30f
                }
            });

        Assert.GreaterOrEqual(result.total, 60);
        Assert.AreEqual(2, result.instrumentalSourceCount);
        Assert.AreEqual(result.total,
            result.rhythm + result.compatibility + result.arrangement +
            result.soundDesign + result.technical);
    }

    [Test]
    public void VoiceOnlyMixHasZeroBeatScore()
    {
        var result = BeatProductionScoringPolicy.Analyze(
            new List<MusicFileData>
            {
                new MusicFileData { type = MusicFileType.Vocal },
                new MusicFileData { type = MusicFileType.Adlib }
            });

        Assert.AreEqual(0, result.total);
        Assert.AreEqual(0, result.instrumentalSourceCount);
    }

    private static MusicFileData Beat(string id, float bpm,
        float energy, float chaos)
    {
        return new MusicFileData
        {
            id = id,
            type = MusicFileType.Beat,
            bpm = bpm,
            energy = energy,
            chaos = chaos,
            tags = new List<string> { "beat" }
        };
    }
}
