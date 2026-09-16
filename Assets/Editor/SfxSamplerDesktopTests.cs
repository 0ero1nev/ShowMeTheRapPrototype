using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

public sealed class SfxSamplerDesktopTests
{
    private const BindingFlags Private = BindingFlags.Instance |
                                         BindingFlags.Static |
                                         BindingFlags.NonPublic;
    private GameObject host;
    private ShowMeTheRapDemo demo;
    private readonly List<AudioClip> clips = new List<AudioClip>();

    [SetUp]
    public void SetUp()
    {
        host = new GameObject("SFX Sampler desktop test");
        host.SetActive(false);
        demo = host.AddComponent<ShowMeTheRapDemo>();
        Set("suppressCareerSaveForTitleReload", true);
        Set("firstChapterMusicLibraryLoaded", true);
        Set("showingPrologue", false);
    }

    [TearDown]
    public void TearDown()
    {
        foreach (var clip in clips)
            if (clip != null) Object.DestroyImmediate(clip);
        Object.DestroyImmediate(host);
    }

    [Test]
    public void DeviceAppearsOnlyAfterSamplerUnlock()
    {
        Set("sfxSamplerUnlocked", false);
        Assert.IsFalse((bool)Call("ShouldShowSfxSamplerDevice"));

        Set("sfxSamplerUnlocked", true);
        Assert.IsTrue((bool)Call("ShouldShowSfxSamplerDevice"));
    }

    [Test]
    public void ProductionFlowAddsSamplerBetweenMixAndReleaseAfterUnlock()
    {
        Set("sfxSamplerUnlocked", false);
        CollectionAssert.AreEqual(new[] { 0, 1, 2, 3 },
            (int[])Call("StudioProductionFlowSteps"));

        Set("sfxSamplerUnlocked", true);
        CollectionAssert.AreEqual(new[] { 0, 1, 2, 4, 3 },
            (int[])Call("StudioProductionFlowSteps"));
    }

    [Test]
    public void SamplerDesktopKeepsLobbyBackgroundMusicStopped()
    {
        Set("sfxSamplerUnlocked", true);
        var lobbySource = host.AddComponent<AudioSource>();
        lobbySource.volume = .14f;
        Set("lobbyBgmSource", lobbySource);

        Call("OpenSfxSamplerDesktop");

        Assert.IsTrue((bool)Get("sfxSamplerDesktopOpen"));
        Assert.That(lobbySource.volume, Is.EqualTo(0f).Within(.001f));

        lobbySource.volume = .14f;
        Call("UpdateLobbyBgm");

        Assert.That(lobbySource.volume, Is.EqualTo(0f).Within(.001f));
    }

    [Test]
    public void DesktopDeviceUsesLockedFeatPosition()
    {
        Set("sfxSamplerDevicePositionCustomized", true);
        Set("sfxSamplerDeviceSourcePosition", new Vector2(20f, 20f));

        var rect = (Rect)Call("SfxSamplerStudioSourceRect");

        Assert.AreEqual(new Rect(1010f, 521f, 116f, 80f), rect);
    }

    [Test]
    public void PlacementEditorCanMoveAndScaleSamplerDevice()
    {
        var controller = host.AddComponent<ModularRoomController>();
        controller.Initialize();
        Set("modularRoomController", controller);
        RoomPlacementEditItem placement;
        Assert.IsTrue(controller.TryGetPlacementEditItem(
            ModularRoomController.SfxSamplerDevicePlacementKey,
            out placement));
        var moved = new Vector2(800f, 470f);
        Assert.IsTrue(controller.ApplyPlacementEdit(placement.key, moved,
            1.25f, placement.sortingOrder, false));

        var rect = (Rect)Call("SfxSamplerStudioSourceRect");

        Assert.AreEqual(moved, rect.center);
        Assert.AreEqual(145f, rect.width, .001f);
        Assert.AreEqual(100f, rect.height, .001f);
    }

    [Test]
    public void SamplerLocalLightingStaysInsideAndBelowDevice()
    {
        var device = new Rect(100f, 200f, 116f, 80f);
        var screen = (Rect)Call("SfxSamplerScreenGlowRect", device);
        var shadow = (Rect)Call("SfxSamplerContactShadowRect", device);

        Assert.GreaterOrEqual(screen.xMin, device.xMin);
        Assert.LessOrEqual(screen.xMax, device.xMax);
        Assert.GreaterOrEqual(screen.yMin, device.yMin);
        Assert.LessOrEqual(screen.yMax, device.yMax);
        Assert.GreaterOrEqual(shadow.yMin, device.center.y);
        Assert.LessOrEqual(shadow.xMax, device.xMax);
    }

    [Test]
    public void StartingFeatRefreshesSamplerToLockedPosition()
    {
        Set("sfxSamplerDevicePositionCustomized", true);
        Set("sfxSamplerDeviceSourcePosition", new Vector2(20f, 20f));

        Call("StartProducerFeatVerse");

        Assert.IsFalse((bool)Get("sfxSamplerDevicePositionCustomized"));
        Assert.AreEqual(new Vector2(1010f, 521f),
            (Vector2)Get("sfxSamplerDeviceSourcePosition"));
    }

    [Test]
    public void MultipleDifferentEffectsRenderAtIndependentSongPoints()
    {
        Set("sfxSamplerUnlocked", true);
        var song = File("song", MusicFileType.FullMix,
            SilentClip("Song", 8000));
        var hitA = File("hit_a", MusicFileType.SFX,
            PulseClip("Hit A", 320, .45f));
        var hitB = File("hit_b", MusicFileType.SFX,
            PulseClip("Hit B", 480, -.38f));
        Library().Add(song);
        Library().Add(hitA);
        Library().Add(hitB);
        var placements = new List<SfxPlacementData>
        {
            new SfxPlacementData
                { sfxFileId = hitA.id, timeNormalized = .20f, gain = .72f },
            new SfxPlacementData
                { sfxFileId = hitB.id, timeNormalized = .70f, gain = .64f }
        };

        var result = (MusicFileData)Call("BuildSfxSamplerResult",
            song, placements);

        Assert.NotNull(result);
        clips.Add(result.clip);
        Assert.AreEqual(MusicFileType.FullMix, result.type);
        Assert.AreEqual(2, result.sfxPlacements.Count);
        CollectionAssert.Contains(result.sourceFileIds, "hit_a");
        CollectionAssert.Contains(result.sourceFileIds, "hit_b");
        CollectionAssert.Contains(result.tags, "inserted-sfx");
        Assert.IsFalse(result.hasBeenReleased);

        var samples = new float[result.clip.samples * result.clip.channels];
        Assert.IsTrue(result.clip.GetData(samples, 0));
        Assert.That(PeakAround(samples, 1600, 100), Is.GreaterThan(.05f));
        Assert.That(PeakAround(samples, 5600, 100), Is.GreaterThan(.05f));
        Assert.That(PeakAround(samples, 4000, 100), Is.LessThan(.001f));
    }

    [Test]
    public void SfxMasterKeepsTaskVocalEligibilityAfterParentMixIsGone()
    {
        const string draft = "第一句\n第二句\n第三句\n第四句";
        var vocal = File("task_vocal", MusicFileType.Vocal,
            SilentClip("Task Vocal", 8000));
        vocal.lyricTaskIndex = 2;
        vocal.lyricDraft = draft;
        var legacyMix = File("legacy_mix", MusicFileType.FullMix,
            SilentClip("Legacy Mix", 8000));
        legacyMix.parentIds.Add(vocal.id);
        legacyMix.sourceFileIds.Add(vocal.id);
        var effect = File("gun", MusicFileType.SFX,
            PulseClip("Gun", 320, .45f));
        Library().Add(vocal);
        Library().Add(legacyMix);
        Library().Add(effect);

        var result = (MusicFileData)Call("BuildSfxSamplerResult", legacyMix,
            new List<SfxPlacementData> { new SfxPlacementData
                { sfxFileId = effect.id, timeNormalized = .5f, gain = .72f } });

        Assert.NotNull(result);
        clips.Add(result.clip);
        Assert.AreEqual(2, result.lyricTaskIndex);
        Assert.AreEqual(draft, result.lyricDraft);
        Library().Remove(legacyMix);
        Library().Remove(vocal);
        Set("releaseRouteSelection", 0);
        Set("briefIndex", 2);
        Assert.AreEqual(TaskReleaseReadiness.Ready,
            Call("TaskReleaseReadinessFor", result));
    }

    [Test]
    public void Authored808PlacementContributesToEmoRapBassEvidence()
    {
        var song = File("song", MusicFileType.FullMix,
            SilentClip("Song", 8000));
        song.emoRapTraits = new EmoRapBeatTraits
            { guitar = 80f, emotion = 80f };
        var bass = File("rare_808", MusicFileType.SFX,
            PulseClip("Rare 808", 480, .45f));
        bass.tags.Add("808");
        Library().Add(song);
        Library().Add(bass);

        var result = (MusicFileData)Call("BuildSfxSamplerResult", song,
            new List<SfxPlacementData> { new SfxPlacementData
                { sfxFileId = bass.id, timeNormalized = .5f, gain = .72f } });

        Assert.NotNull(result);
        clips.Add(result.clip);
        Assert.That(result.emoRapTraits.bass, Is.EqualTo(72f).Within(.001f));
        Assert.IsTrue(EmoRapBeatPolicy.Evaluate(result).Accepted);
        CollectionAssert.Contains(result.tags, "808");
    }

    [Test]
    public void OrdinarySfxPlacementDoesNotInvent808Evidence()
    {
        var song = File("song", MusicFileType.FullMix,
            SilentClip("Song", 8000));
        song.emoRapTraits = new EmoRapBeatTraits
            { guitar = 80f, emotion = 80f };
        var effect = File("gun", MusicFileType.SFX,
            PulseClip("Gun", 320, .45f));
        effect.tags.Add("sound-effect");
        Library().Add(song);
        Library().Add(effect);

        var result = (MusicFileData)Call("BuildSfxSamplerResult", song,
            new List<SfxPlacementData> { new SfxPlacementData
                { sfxFileId = effect.id, timeNormalized = .5f, gain = 1.15f } });

        Assert.NotNull(result);
        clips.Add(result.clip);
        Assert.That(result.emoRapTraits.bass, Is.EqualTo(0f).Within(.001f));
        Assert.IsFalse(EmoRapBeatPolicy.Evaluate(result).bass);
        CollectionAssert.DoesNotContain(result.tags, "808");
    }

    [Test]
    public void SongPreviewIncludesPendingTimelineEffectsBeforeRender()
    {
        var song = File("song", MusicFileType.FullMix,
            SilentClip("Song", 8000));
        var effect = File("gun", MusicFileType.SFX,
            PulseClip("Gun", 320, .45f));
        Library().Add(song);
        Library().Add(effect);
        Set("sfxSamplerSelectedSongId", song.id);
        var placements = (List<SfxPlacementData>)Get(
            "sfxSamplerPlacements");
        placements.Add(new SfxPlacementData
            { sfxFileId = effect.id, timeNormalized = .5f, gain = .72f });

        Call("ToggleSfxSamplerPreview", song, false);

        var source = (AudioSource)Get("sfxSamplerPreviewSource");
        var preview = (AudioClip)Get("sfxSamplerArrangementPreviewClip");
        Assert.NotNull(preview);
        Assert.AreSame(preview, source.clip);
        Assert.AreNotSame(song.clip, source.clip);
        var samples = new float[preview.samples * preview.channels];
        Assert.IsTrue(preview.GetData(samples, 0));
        Assert.That(PeakAround(samples, 4000, 180), Is.GreaterThan(.05f));

        Call("StopSfxSamplerPreview");
        Assert.IsNull(Get("sfxSamplerArrangementPreviewClip"));
    }

    [Test]
    public void AddingPlacementRebuildsRunningPreviewWithTimelineEffect()
    {
        var song = File("song", MusicFileType.FullMix,
            SilentClip("Song", 8000));
        var effect = File("gun", MusicFileType.SFX,
            PulseClip("Gun", 320, .45f));
        Library().Add(song);
        Library().Add(effect);
        Set("sfxSamplerSelectedSongId", song.id);
        var activeAudioHost = new GameObject("Active arrangement preview");
        var songSource = activeAudioHost.AddComponent<AudioSource>();
        songSource.clip = song.clip;
        songSource.Play();
        songSource.time = .2f;
        Set("sfxSamplerPreviewSource", songSource);
        Set("sfxSamplerPreviewFileId", song.id);

        Call("AddSfxSamplerPlacement", effect.id, .5f);

        var arrangement = (AudioClip)Get(
            "sfxSamplerArrangementPreviewClip");
        Assert.IsNotNull(arrangement);
        Assert.AreSame(arrangement, songSource.clip);
        Assert.AreNotSame(song.clip, songSource.clip);
        Assert.AreEqual(song.id, Get("sfxSamplerPreviewFileId"));
        Assert.That(songSource.time, Is.EqualTo(.2f).Within(.04f));
        var samples = new float[arrangement.samples * arrangement.channels];
        Assert.IsTrue(arrangement.GetData(samples, 0));
        Assert.That(PeakAround(samples, 4000, 180), Is.GreaterThan(.05f));
        var placements = (List<SfxPlacementData>)Get(
            "sfxSamplerPlacements");
        Assert.That(placements[0].gain, Is.EqualTo(1.15f).Within(.001f));
        Call("StopSfxSamplerPreview");
        Object.DestroyImmediate(activeAudioHost);
    }

    [Test]
    public void AddingPlacementStartsSongPreviewWhenTransportIsStopped()
    {
        var song = File("song", MusicFileType.FullMix,
            SilentClip("Song", 8000));
        var effect = File("gun", MusicFileType.SFX,
            PulseClip("Gun", 320, .45f));
        Library().Add(song);
        Library().Add(effect);
        Set("sfxSamplerSelectedSongId", song.id);

        Call("AddSfxSamplerPlacement", effect.id, .5f);

        var songSource = (AudioSource)Get("sfxSamplerPreviewSource");
        var arrangement = (AudioClip)Get(
            "sfxSamplerArrangementPreviewClip");
        Assert.IsNotNull(arrangement);
        Assert.AreSame(arrangement, songSource.clip);
        Assert.AreEqual(song.id, Get("sfxSamplerPreviewFileId"));
        var samples = new float[arrangement.samples * arrangement.channels];
        Assert.IsTrue(arrangement.GetData(samples, 0));
        Assert.That(PeakAround(samples, 4000, 180), Is.GreaterThan(.05f));
        Assert.That(songSource.volume,
            Is.EqualTo(.74f).Within(.001f));
        Call("StopSfxSamplerPreview");
    }

    [Test]
    public void PreviewCanSeekWhilePaused()
    {
        var song = File("song", MusicFileType.FullMix,
            SilentClip("Song", 8000));
        Library().Add(song);
        Set("sfxSamplerSelectedSongId", song.id);
        var activeAudioHost = new GameObject("Active seek preview source");
        var source = activeAudioHost.AddComponent<AudioSource>();
        source.clip = song.clip;
        source.Play();
        source.Pause();
        Set("sfxSamplerPreviewSource", source);
        Set("sfxSamplerPreviewFileId", song.id);
        Set("sfxSamplerPausedFileId", song.id);

        Call("SeekSfxSamplerPreview", song, .625f);

        Assert.That(source.time, Is.EqualTo(.625f).Within(.002f));
        Assert.AreEqual(song.id, Get("sfxSamplerPausedFileId"));
        Object.DestroyImmediate(activeAudioHost);
    }

    [Test]
    public void SamplerLibraryIncludesSongsAndBeatsButNotOtherTracks()
    {
        Library().Add(File("master", MusicFileType.FullMix,
            SilentClip("Master", 8000)));
        Library().Add(File("gun", MusicFileType.SFX,
            PulseClip("Gun", 200, .4f)));
        Library().Add(File("beat", MusicFileType.Beat,
            SilentClip("Beat", 8000)));
        Library().Add(File("vocal", MusicFileType.Vocal,
            SilentClip("Vocal", 8000)));

        var songs = (List<MusicFileData>)Call("SfxSamplerSongs");
        var effects = (List<MusicFileData>)Call("SfxSamplerEffects");

        CollectionAssert.AreEquivalent(new[] { "master", "beat" },
            songs.ConvertAll(file => file.id));
        Assert.AreEqual(1, effects.Count);
        Assert.AreEqual("gun", effects[0].id);
    }

    [Test]
    public void BeatRenderStaysABeatAndIncludesTimelineEffect()
    {
        var beat = File("beat", MusicFileType.Beat,
            SilentClip("Beat", 8000));
        var effect = File("gun", MusicFileType.SFX,
            PulseClip("Gun", 320, .45f));
        Library().Add(beat);
        Library().Add(effect);
        var placements = new List<SfxPlacementData>
        {
            new SfxPlacementData
                { sfxFileId = effect.id, timeNormalized = .5f, gain = .72f }
        };

        var result = (MusicFileData)Call("BuildSfxSamplerResult",
            beat, placements);

        Assert.NotNull(result);
        clips.Add(result.clip);
        Assert.AreEqual(MusicFileType.Beat, result.type);
        CollectionAssert.Contains(result.parentIds, beat.id);
        CollectionAssert.Contains(result.sourceFileIds, effect.id);
        CollectionAssert.Contains(result.tags, "inserted-sfx");
        var samples = new float[result.clip.samples * result.clip.channels];
        Assert.IsTrue(result.clip.GetData(samples, 0));
        Assert.That(PeakAround(samples, 4000, 180), Is.GreaterThan(.05f));
    }

    [Test]
    public void BeatPreviewIncludesPendingTimelineEffectsBeforeRender()
    {
        var beat = File("beat", MusicFileType.Beat,
            SilentClip("Beat", 8000));
        var effect = File("gun", MusicFileType.SFX,
            PulseClip("Gun", 320, .45f));
        Library().Add(beat);
        Library().Add(effect);
        Set("sfxSamplerSelectedSongId", beat.id);
        var placements = (List<SfxPlacementData>)Get(
            "sfxSamplerPlacements");
        placements.Add(new SfxPlacementData
            { sfxFileId = effect.id, timeNormalized = .5f, gain = .72f });

        Call("ToggleSfxSamplerPreview", beat, false);

        var source = (AudioSource)Get("sfxSamplerPreviewSource");
        var preview = (AudioClip)Get("sfxSamplerArrangementPreviewClip");
        Assert.NotNull(preview);
        Assert.AreSame(preview, source.clip);
        Assert.AreNotSame(beat.clip, source.clip);
        var samples = new float[preview.samples * preview.channels];
        Assert.IsTrue(preview.GetData(samples, 0));
        Assert.That(PeakAround(samples, 4000, 180), Is.GreaterThan(.05f));

        Call("StopSfxSamplerPreview");
    }

    [Test]
    public void ArcadeNotificationNameDoesNotMatchCatInsideNotification()
    {
        var arcade = File("arcade", MusicFileType.SFX,
            PulseClip("Arcade", 200, .4f));
        arcade.displayName = "Arcade Glitch Notification.wav";
        var cat = File("cat", MusicFileType.SFX,
            PulseClip("Cat", 200, .4f));
        cat.displayName = "Cat Meow One-shot.wav";

        Assert.AreEqual("GLITCH", Call("SfxSamplerFriendlyName", arcade));
        Assert.AreEqual("CAT MEOW", Call("SfxSamplerFriendlyName", cat));
    }

    [Test]
    public void StoreSoundEffectsHaveDistinctSamplerGlyphLabels()
    {
        var displayNames = new[]
        {
            "Oval Wooh SFX (113 BPM).wav",
            "Arcade Glitch Notification.wav",
            "Happy Retro Arcade.wav",
            "Arcade Game Over.wav",
            "Live Arcade Synth FX (130 BPM, C# minor).wav",
            "Police Siren Pass By.wav",
            "Hyper Cop Car Siren (88 BPM).wav",
            "Cat Meow One-shot.wav",
            "Zombie Dogs Bark.wav",
            "Machine Gun Burst.wav",
            "Firework Rocket.wav"
        };
        var labels = new HashSet<string>();

        foreach (var displayName in displayNames)
        {
            var effect = File(displayName, MusicFileType.SFX,
                PulseClip(displayName, 200, .4f));
            effect.displayName = displayName;
            labels.Add((string)Call("SfxSamplerFriendlyName", effect));
        }

        Assert.AreEqual(displayNames.Length, labels.Count);
        CollectionAssert.Contains(labels, "SIREN");
        CollectionAssert.Contains(labels, "SIREN // HYPER");
    }

    [Test]
    public void SelectingSongFromListClearsPendingArrangement()
    {
        var first = File("first", MusicFileType.FullMix,
            SilentClip("First", 8000));
        var second = File("second", MusicFileType.FullMix,
            SilentClip("Second", 12000));
        Library().Add(first);
        Library().Add(second);
        Set("sfxSamplerSelectedSongId", first.id);
        var tracks = (List<string>)Get("sfxSamplerTrackEffectIds");
        tracks.Add("gun");
        var placements = (List<SfxPlacementData>)Get(
            "sfxSamplerPlacements");
        placements.Add(new SfxPlacementData
            { sfxFileId = "gun", timeNormalized = .4f });

        Call("SelectSfxSamplerSong", second);

        Assert.AreEqual(second.id, Get("sfxSamplerSelectedSongId"));
        Assert.AreEqual(0, tracks.Count);
        Assert.AreEqual(0, placements.Count);
    }

    [Test]
    public void SelectingCurrentSongKeepsPendingArrangement()
    {
        var song = File("song", MusicFileType.FullMix,
            SilentClip("Song", 8000));
        Library().Add(song);
        Set("sfxSamplerSelectedSongId", song.id);
        var tracks = (List<string>)Get("sfxSamplerTrackEffectIds");
        tracks.Add("gun");

        Call("SelectSfxSamplerSong", song);

        CollectionAssert.AreEqual(new[] { "gun" }, tracks);
    }

    [Test]
    public void ClickingSongLibraryItemSelectsAndStartsItsPreview()
    {
        var first = File("first", MusicFileType.FullMix,
            SilentClip("First", 8000));
        var second = File("second", MusicFileType.FullMix,
            SilentClip("Second", 12000));
        Library().Add(first);
        Library().Add(second);
        Set("sfxSamplerSelectedSongId", first.id);

        Call("SelectAndToggleSfxSamplerSong", second);

        Assert.AreEqual(second.id, Get("sfxSamplerSelectedSongId"));
        Assert.AreEqual(second.id, Get("sfxSamplerPreviewFileId"));
        var source = (AudioSource)Get("sfxSamplerPreviewSource");
        Assert.AreSame(second.clip, source.clip);
    }

    [Test]
    public void TimelineAcceptsAtMostFiveDifferentEffectTracks()
    {
        for (var index = 0; index < 6; index++)
        {
            var effect = File("effect_" + index, MusicFileType.SFX,
                PulseClip("Effect " + index, 120, .2f));
            Library().Add(effect);
            Call("SelectSfxSamplerTrackEffect", effect);
        }

        var tracks = (List<string>)Get("sfxSamplerTrackEffectIds");
        Assert.AreEqual(5, tracks.Count);
        CollectionAssert.DoesNotContain(tracks, "effect_5");
    }

    [Test]
    public void DeletingTrackAlsoDeletesEveryPointOnThatTrack()
    {
        var tracks = (List<string>)Get("sfxSamplerTrackEffectIds");
        tracks.Add("gun");
        tracks.Add("dog");
        var placements = (List<SfxPlacementData>)Get("sfxSamplerPlacements");
        placements.Add(new SfxPlacementData
            { sfxFileId = "gun", timeNormalized = .1f });
        placements.Add(new SfxPlacementData
            { sfxFileId = "dog", timeNormalized = .4f });
        placements.Add(new SfxPlacementData
            { sfxFileId = "gun", timeNormalized = .8f });

        Call("RemoveSfxSamplerTrack", "gun");

        CollectionAssert.AreEqual(new[] { "dog" }, tracks);
        Assert.AreEqual(1, placements.Count);
        Assert.AreEqual("dog", placements[0].sfxFileId);
    }

    [Test]
    public void ClickingAnExistingPointAgainRemovesIt()
    {
        var song = File("song", MusicFileType.FullMix,
            SilentClip("Song", 8000));
        var effect = File("gun", MusicFileType.SFX,
            PulseClip("Gun", 200, .4f));
        Library().Add(song);
        Library().Add(effect);
        Set("sfxSamplerSelectedSongId", song.id);

        Call("ToggleSfxSamplerPlacement", effect.id, .35f, .012f);
        var placements = (List<SfxPlacementData>)Get(
            "sfxSamplerPlacements");
        Assert.AreEqual(1, placements.Count);

        Call("ToggleSfxSamplerPlacement", effect.id, .356f, .012f);

        Assert.AreEqual(0, placements.Count);
    }

    [Test]
    public void ClickingAwayFromAnExistingPointAddsAnotherPoint()
    {
        var song = File("song", MusicFileType.FullMix,
            SilentClip("Song", 8000));
        var effect = File("gun", MusicFileType.SFX,
            PulseClip("Gun", 200, .4f));
        Library().Add(song);
        Library().Add(effect);
        Set("sfxSamplerSelectedSongId", song.id);

        Call("ToggleSfxSamplerPlacement", effect.id, .20f, .012f);
        Call("ToggleSfxSamplerPlacement", effect.id, .28f, .012f);

        var placements = (List<SfxPlacementData>)Get(
            "sfxSamplerPlacements");
        Assert.AreEqual(2, placements.Count);
    }

    [Test]
    public void RenderProgressIndicatorAdvancesAcrossFrames()
    {
        Assert.AreEqual("·", Call("SfxSamplerRenderDots", 0f));
        Assert.AreEqual("··", Call("SfxSamplerRenderDots", .26f));
        Assert.AreEqual("···", Call("SfxSamplerRenderDots", .51f));
        Assert.AreEqual("·", Call("SfxSamplerRenderDots", .76f));

        var firstHeight = (float)Call("SfxSamplerRenderWaveHeight", 7, 0f);
        var nextHeight = (float)Call("SfxSamplerRenderWaveHeight", 7, .17f);
        Assert.That(firstHeight, Is.InRange(0f, 1f));
        Assert.That(nextHeight, Is.InRange(0f, 1f));
        Assert.That(nextHeight, Is.Not.EqualTo(firstHeight).Within(.001f));
    }

    private MusicFileData File(string id, MusicFileType type, AudioClip clip)
    {
        return new MusicFileData
        {
            id = id,
            displayName = id + ".wav",
            type = type,
            clip = clip,
            bpm = 120f,
            tags = new List<string>(),
            parentIds = new List<string>(),
            sourceFileIds = new List<string>(),
            sfxPlacements = new List<SfxPlacementData>()
        };
    }

    private AudioClip SilentClip(string name, int sampleCount)
    {
        var clip = AudioClip.Create(name, sampleCount, 1, 8000, false);
        clip.SetData(new float[sampleCount], 0);
        clips.Add(clip);
        return clip;
    }

    private AudioClip PulseClip(string name, int sampleCount, float value)
    {
        var samples = new float[sampleCount];
        for (var index = 0; index < samples.Length; index++)
            samples[index] = value;
        var clip = AudioClip.Create(name, sampleCount, 1, 8000, false);
        clip.SetData(samples, 0);
        clips.Add(clip);
        return clip;
    }

    private static float PeakAround(float[] samples, int center, int radius)
    {
        var peak = 0f;
        for (var index = Mathf.Max(0, center - radius);
             index < Mathf.Min(samples.Length, center + radius); index++)
            peak = Mathf.Max(peak, Mathf.Abs(samples[index]));
        return peak;
    }

    private List<MusicFileData> Library() =>
        (List<MusicFileData>)typeof(ShowMeTheRapDemo)
            .GetField("firstChapterMusicLibrary", Private).GetValue(demo);

    private void Set(string field, object value) => typeof(ShowMeTheRapDemo)
        .GetField(field, Private).SetValue(demo, value);

    private object Get(string field) => typeof(ShowMeTheRapDemo)
        .GetField(field, Private).GetValue(demo);

    private object Call(string method, params object[] arguments) =>
        typeof(ShowMeTheRapDemo).GetMethod(method, Private)
            .Invoke(demo, arguments);
}
