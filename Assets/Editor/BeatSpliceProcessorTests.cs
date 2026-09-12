using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

public sealed class StitchModeSystemTests
{
    private readonly List<AudioClip> clips = new List<AudioClip>();

    [TearDown]
    public void TearDown()
    {
        foreach (var clip in clips)
            if (clip != null) Object.DestroyImmediate(clip);
        clips.Clear();
    }

    [Test]
    public void BoardIsFixedAtThreeTracksByEightColumns()
    {
        Assert.AreEqual(3, StitchModeController.TrackCount);
        Assert.AreEqual(8, StitchModeController.ColumnCount);
        Assert.AreEqual(4, StitchModeController.BeatsPerBar);
    }

    [TestCase(144f, 146f, true)]
    [TestCase(148f, 146f, true)]
    [TestCase(148.01f, 146f, false)]
    [TestCase(92f, 146f, false)]
    public void TempoWindowIsTwoBpm(float source, float target, bool expected)
    {
        Assert.AreEqual(expected,
            StitchModeController.IsBpmCompatible(source, target));
    }

    [Test]
    public void OneShotsAndVocalsBypassTempoMatching()
    {
        Assert.IsFalse(StitchModeController.RequiresBpmMatch(
            File("fx", MusicFileType.SFX, 0f, OneBarClip(.2f))));
        Assert.IsFalse(StitchModeController.RequiresBpmMatch(
            File("vocal", MusicFileType.Vocal, 92f, OneBarClip(.2f))));
        Assert.IsTrue(StitchModeController.RequiresBpmMatch(
            File("beat", MusicFileType.Beat, 146f, OneBarClip(.2f))));
    }

    [Test]
    public void AddSnapsToCellAndUsesAutomaticClipLength()
    {
        var controller = new StitchModeController();
        var twoBars = ConstantClip("Two bars", .2f, 1000, 4000);

        Assert.IsTrue(controller.TryAdd(
            File("beat", MusicFileType.Beat, 120f, twoBars), 1, 3,
            out var error), error);

        Assert.AreEqual(120f, controller.Project.bpm);
        Assert.AreEqual(1, controller.Project.clips[0].trackIndex);
        Assert.AreEqual(3, controller.Project.clips[0].startColumn);
        Assert.AreEqual(2, controller.Project.clips[0].lengthInColumns);
    }

    [Test]
    public void SameTrackOverlapIsRejectedButOtherTrackOverlapIsAllowed()
    {
        var controller = new StitchModeController();
        var twoBars = ConstantClip("Two bars", .2f, 1000, 4000);
        var beat = File("beat", MusicFileType.Beat, 120f, twoBars);

        Assert.IsTrue(controller.TryAdd(beat, 0, 1, out _));
        Assert.IsFalse(controller.TryAdd(beat, 0, 2, out var overlap));
        Assert.AreEqual("TRACK_OVERLAP", overlap);
        Assert.IsTrue(controller.TryAdd(beat, 1, 2, out var parallel),
            parallel);
    }

    [Test]
    public void PlacedClipCanMoveAndBeRemoved()
    {
        var controller = new StitchModeController();
        var beat = File("beat", MusicFileType.Beat, 120f,
            OneBarClip(.2f));
        Assert.IsTrue(controller.TryAdd(beat, 0, 0, out _));

        Assert.IsTrue(controller.TryMove(0, 2, 6, out var error), error);
        Assert.AreEqual(2, controller.Project.clips[0].trackIndex);
        Assert.AreEqual(6, controller.Project.clips[0].startColumn);
        controller.RemoveAt(0);
        Assert.IsFalse(controller.HasContent);
    }

    [Test]
    public void RendererPlacesSequentialAndParallelAudioOnTimeline()
    {
        var positive = File("positive", MusicFileType.Beat, 120f,
            OneBarClip(.4f));
        var negative = File("negative", MusicFileType.SFX, 0f,
            OneBarClip(-.2f));
        var files = new Dictionary<string, MusicFileData>
        {
            [positive.id] = positive,
            [negative.id] = negative
        };
        var project = new StitchProjectData
        {
            bpm = 120f,
            clips = new List<StitchClipData>
            {
                new StitchClipData { sourceFileId = positive.id,
                    trackIndex = 0, startColumn = 0, lengthInColumns = 1 },
                new StitchClipData { sourceFileId = negative.id,
                    trackIndex = 1, startColumn = 0, lengthInColumns = 1 },
                new StitchClipData { sourceFileId = positive.id,
                    trackIndex = 0, startColumn = 2, lengthInColumns = 1 }
            }
        };

        var rendered = StitchRenderService.Render(project,
            id => files.TryGetValue(id, out var file) ? file : null);
        clips.Add(rendered);
        var output = new float[rendered.samples];
        rendered.GetData(output, 0);
        var framesPerBar = Mathf.RoundToInt(
            StitchModeController.SecondsPerColumn(120f) * rendered.frequency);

        Assert.AreEqual(framesPerBar * 8, rendered.samples);
        Assert.That(output[500], Is.EqualTo(.2f).Within(.002f),
            "Parallel +0.4 and -0.2 clips should sum.");
        Assert.That(output[framesPerBar + 500], Is.EqualTo(0f).Within(.002f),
            "Column two should remain silent.");
        Assert.That(output[framesPerBar * 2 + 500],
            Is.EqualTo(.4f).Within(.002f),
            "The later block should begin at column three.");
    }

    [Test]
    public void StitchRecipeSurvivesLibraryJsonRoundTrip()
    {
        var library = new MusicFileLibraryData
        {
            files = new List<MusicFileData>
            {
                new MusicFileData
                {
                    id = "stitch_01", displayName = "STITCH_01.wav",
                    type = MusicFileType.Beat, bpm = 146f,
                    stitchProject = new StitchProjectData
                    {
                        bpm = 146f,
                        clips = new List<StitchClipData>
                        {
                            new StitchClipData { sourceFileId = "beat_a",
                                trackIndex = 0, startColumn = 2,
                                lengthInColumns = 4 }
                        }
                    }
                }
            }
        };

        var restored = JsonUtility.FromJson<MusicFileLibraryData>(
            JsonUtility.ToJson(library));

        Assert.AreEqual(MusicFileType.Beat, restored.files[0].type);
        Assert.AreEqual(146f, restored.files[0].stitchProject.bpm);
        Assert.AreEqual("beat_a",
            restored.files[0].stitchProject.clips[0].sourceFileId);
        Assert.AreEqual(2,
            restored.files[0].stitchProject.clips[0].startColumn);
    }

    private MusicFileData File(string id, MusicFileType type, float bpm,
        AudioClip clip)
    {
        return new MusicFileData
        {
            id = id, displayName = id + ".wav", type = type,
            bpm = bpm, clip = clip, tags = new List<string>()
        };
    }

    private AudioClip OneBarClip(float value)
    {
        return ConstantClip("One bar", value, 1000, 2000);
    }

    private AudioClip ConstantClip(string name, float value, int rate,
        int samples)
    {
        var clip = AudioClip.Create(name, samples, 1, rate, false);
        clips.Add(clip);
        var data = new float[samples];
        for (var index = 0; index < data.Length; index++) data[index] = value;
        clip.SetData(data, 0);
        return clip;
    }
}
