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
    public void BoardIsFixedAtFourTracksBySixteenColumns()
    {
        Assert.AreEqual(4, StitchModeController.TrackCount);
        Assert.AreEqual(16, StitchModeController.ColumnCount);
        Assert.AreEqual(4, StitchModeController.BeatsPerBar);
    }

    [Test]
    public void AnySourceWithBpmMetadataCanBeAutoAligned()
    {
        var controller = new StitchModeController();
        controller.SetProjectBpm(167f);
        var vocal = File("vocal", MusicFileType.Vocal, 146f,
            OneBarClip(.2f));

        Assert.IsTrue(controller.TryAdd(vocal, 0, 0, out var error), error);
        Assert.AreEqual(167f, controller.Project.bpm);
    }

    [Test]
    public void OneShotDoesNotLockBoardTempoBeforeFirstBeat()
    {
        var controller = new StitchModeController();
        var siren = File("siren", MusicFileType.SFX, 0f,
            OneBarClip(.2f));
        var beat = File("beat", MusicFileType.Beat, 146f,
            OneBarClip(.2f));

        Assert.IsTrue(controller.TryAdd(siren, 0, 0, out var sirenError),
            sirenError);
        Assert.AreEqual(0f, controller.Project.bpm,
            "A tempo-free sound must not lock the board to fallback BPM.");
        Assert.AreEqual(StitchModeController.DefaultBpm,
            controller.EffectiveBpm);

        Assert.IsTrue(controller.TryAdd(beat, 2, 0, out var beatError),
            beatError);
        Assert.AreEqual(146f, controller.Project.bpm,
            "The first tempo-bearing source should establish board BPM.");
    }

    [Test]
    public void DifferentTempoSourcesAreAcceptedAndKeepTheirBarLength()
    {
        var controller = new StitchModeController();
        controller.SetProjectBpm(167f);
        var twoBarsAt162 = ConstantClip("Two bars at 162", .2f, 1000,
            Mathf.RoundToInt(2f * 240f / 162f * 1000f));
        var beat = File("beat_162", MusicFileType.Beat, 162f,
            twoBarsAt162);

        Assert.IsTrue(controller.TryAdd(beat, 0, 0, out var error), error);
        Assert.AreEqual(167f, controller.Project.bpm);
        Assert.AreEqual(2, controller.Project.clips[0].lengthInColumns);
    }

    [Test]
    public void TempoSourceWithoutMetadataCanStillBePlaced()
    {
        var controller = new StitchModeController();
        controller.SetProjectBpm(167f);
        var beat = File("unknown_bpm", MusicFileType.Beat, 0f,
            OneBarClip(.2f));

        Assert.IsTrue(controller.TryAdd(beat, 0, 0, out var error), error);
        Assert.AreEqual(167f, controller.Project.bpm);
    }

    [Test]
    public void ProjectTempoCanBeAdjustedAndIsClamped()
    {
        var controller = new StitchModeController();

        controller.SetProjectBpm(146.4f);
        Assert.AreEqual(146f, controller.Project.bpm);
        controller.SetProjectBpm(10f);
        Assert.AreEqual(StitchModeController.MinBpm,
            controller.Project.bpm);
        controller.SetProjectBpm(400f);
        Assert.AreEqual(StitchModeController.MaxBpm,
            controller.Project.bpm);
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
    public void RepeatedVerticalMovesPreserveTheGrabbedColumnOffset()
    {
        var controller = new StitchModeController();
        var fourBars = ConstantClip("Four bars", .2f, 1000, 8000);
        var beat = File("beat", MusicFileType.Beat, 120f, fourBars);
        Assert.IsTrue(controller.TryAdd(beat, 2, 1, out var addError),
            addError);

        // Grab the third cell of the block. The pointer remains over column 3
        // while the block moves vertically, so its left edge stays at 1.
        for (var move = 0; move < 4; move++)
        {
            var track = move % 2 == 0 ? 0 : 2;
            Assert.IsTrue(controller.TryMoveFromGrabbedCell(
                0, track, 3, 2, out var moveError), moveError);
            Assert.AreEqual(track, controller.Project.clips[0].trackIndex);
            Assert.AreEqual(1, controller.Project.clips[0].startColumn);
        }
    }

    [Test]
    public void CopyUsesAutomaticLengthAndStillRejectsOverlap()
    {
        var controller = new StitchModeController();
        var twoBars = ConstantClip("Two bars to copy", .2f, 1000, 4000);
        var beat = File("copy_beat", MusicFileType.Beat, 120f, twoBars);
        Assert.IsTrue(controller.TryAdd(beat, 0, 0, out var addError),
            addError);
        Assert.IsTrue(controller.TryAdd(beat, 1, 4, out var copyError),
            copyError);
        Assert.AreEqual(2, controller.Project.clips[1].lengthInColumns);
        Assert.IsFalse(controller.TryAdd(beat, 0, 1, out var overlap));
        Assert.AreEqual("TRACK_OVERLAP", overlap);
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

        Assert.AreEqual(framesPerBar * 16, rendered.samples);
        Assert.That(output[500], Is.EqualTo(.2f).Within(.002f),
            "Parallel +0.4 and -0.2 clips should sum.");
        Assert.That(output[framesPerBar + 500], Is.EqualTo(0f).Within(.002f),
            "Column two should remain silent.");
        Assert.That(output[framesPerBar * 2 + 500],
            Is.EqualTo(.4f).Within(.002f),
            "The later block should begin at column three.");
    }

    [Test]
    public void RendererAutoAlignsAnySourceWithBpmMetadata()
    {
        var ramp = AudioClip.Create("Tempo ramp", 2000, 1, 1000, false);
        clips.Add(ramp);
        var data = new float[ramp.samples];
        for (var i = 0; i < data.Length; i++) data[i] = i / 2000f;
        ramp.SetData(data, 0);
        var vocal = File("tempo_vocal", MusicFileType.Vocal, 120f, ramp);
        var project = new StitchProjectData
        {
            bpm = 240f,
            clips = new List<StitchClipData>
            {
                new StitchClipData
                {
                    sourceFileId = vocal.id,
                    trackIndex = 0,
                    startColumn = 0,
                    lengthInColumns = 1
                }
            }
        };

        var rendered = StitchRenderService.Render(project,
            id => id == vocal.id ? vocal : null);
        clips.Add(rendered);
        var output = new float[rendered.samples];
        rendered.GetData(output, 0);

        Assert.That(output[500], Is.EqualTo(.5f).Within(.01f),
            "A 120 BPM vocal at project BPM 240 should play at 2x speed.");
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
