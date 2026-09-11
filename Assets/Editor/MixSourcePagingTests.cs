using System;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

public sealed class MixSourcePagingTests
{
    private static T Call<T>(string name, params object[] args) =>
        (T)typeof(ShowMeTheRapDemo).GetMethod(name,
            BindingFlags.Static | BindingFlags.NonPublic).Invoke(null, args);

    [Test]
    public void MixingDesktopUpperAndLowerColumnsShareTheSameWidths()
    {
        var upperLeft = Call<Rect>("MixDesktopFilesPanelRect");
        var upperRight = Call<Rect>("MixDesktopSlotsPanelRect");
        var lowerLeft = Call<Rect>("MixDesktopControlPanelRect");
        var lowerRight = Call<Rect>("MixDesktopPreviewPanelRect");

        Assert.AreEqual(upperLeft.x, lowerLeft.x);
        Assert.AreEqual(upperLeft.width, lowerLeft.width);
        Assert.AreEqual(upperRight.x, lowerRight.x);
        Assert.AreEqual(upperRight.width, lowerRight.width);
        Assert.AreEqual(upperRight.x - upperLeft.xMax,
            lowerRight.x - lowerLeft.xMax);
        Assert.AreEqual(upperRight.xMax, lowerRight.xMax);
    }

    [TestCase(true, "CANCEL")]
    [TestCase(true, "取消")]
    [TestCase(false, "CONFIRM NAME")]
    [TestCase(false, "确认名称")]
    public void NamingButtonsShowFullCaptionsWithPadding(bool useDefault, string label)
    {
        var panel = new Rect(255f, 205f, 670f, 300f);
        var rect = Call<Rect>("MusicFileNamingButtonRect", panel, useDefault);
        var other = Call<Rect>("MusicFileNamingButtonRect", panel, !useDefault);
        Assert.IsFalse(rect.Overlaps(other));
        Assert.IsTrue(panel.Contains(rect.min) && panel.Contains(rect.max));
        WithDemo(demo =>
        {
            var original = new GUIStyle
            {
                font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"),
                fontSize = 18,
                fontStyle = FontStyle.Bold,
                padding = new RectOffset(20, 20, 12, 12)
            };
            Set(demo, "buttonStyle", original);
            // Also cover the previous narrower key so fitting remains safe
            // if the dialog needs a more compact layout later.
            foreach (var width in new[] { rect.width, 220f })
            {
                var target = new Rect(rect.x, rect.y, width, rect.height);
                var style = (GUIStyle)Invoke(demo,
                    "MusicFileNamingButtonStyle", target, label);
                var size = style.CalcSize(new GUIContent(label));
                Assert.LessOrEqual(size.x, target.width, "Caption plus insets must fit.");
                Assert.LessOrEqual(size.y, target.height);
                Assert.AreEqual(TextAnchor.MiddleCenter, style.alignment);
                Assert.IsFalse(style.wordWrap);
                Assert.GreaterOrEqual(style.fontSize, 12);
            }
            Assert.AreEqual(18, original.fontSize, "Other buttons must keep their size.");
        });
    }

    [Test]
    public void CancelBeatNameReturnsToBeatMakerWithoutApplyingInput()
    {
        WithDemo(demo =>
        {
            var file = new MusicFileData
            {
                id = "beat_cancel_test",
                displayName = "beat_01.wav",
                type = MusicFileType.Beat
            };
            Set(demo, "stage", Enum.Parse(typeof(ShowMeTheRapDemo)
                .GetField("stage", Private).FieldType, "Beat"));
            Invoke(demo, "BeginMusicFileNaming", file, 1);
            Assert.AreEqual("beat_01", Get<string>(demo,
                "pendingMusicFileNameInput"));
            Set(demo, "pendingMusicFileNameInput", "Discard This Name");

            Invoke(demo, "CancelMusicFileNaming");

            Assert.IsFalse((bool)Invoke(demo, "MusicFileNamingOpen"));
            Assert.AreEqual("beat_01.wav", file.displayName);
        });
    }

    [Test]
    public void VocalNameCannotCommitBeforeFullTranscriptFinishes()
    {
        WithDemo(demo =>
        {
            var file = new MusicFileData
            {
                id = "vocal_wait_test",
                displayName = "vocal_04.wav",
                type = MusicFileType.Vocal
            };
            Invoke(demo, "BeginMusicFileNaming", file, 2);
            Set(demo, "pendingMusicFileNameInput", "heartbreak_take");
            Set(demo, "isTranscribing", true);

            Invoke(demo, "CommitMusicFileName", false);

            Assert.IsTrue((bool)Invoke(demo, "MusicFileNamingOpen"));
            Assert.AreEqual("vocal_04.wav", file.displayName);
            StringAssert.Contains("FULL-TAKE TRANSCRIPT",
                Get<string>(demo, "status"));
        });
    }

    [TestCase(false)]
    [TestCase(true)]
    public void PagingButtonHasLargeHitTargetInsideTheRow(bool previous)
    {
        var viewport = new Rect(184f, 125f, 924f, 62f);
        var button = Call<Rect>("AlchemySourcePagingButtonRect", viewport, previous);
        Assert.GreaterOrEqual(button.width, 70f);
        Assert.GreaterOrEqual(button.height, 44f);
        Assert.GreaterOrEqual(button.x, viewport.x);
        Assert.GreaterOrEqual(button.y, viewport.y);
        Assert.LessOrEqual(button.xMax, viewport.xMax);
        Assert.LessOrEqual(button.yMax, viewport.yMax);
    }

    [Test]
    public void CardsStayBetweenBothPagingButtonsWithVisibleGaps()
    {
        var viewport = new Rect(184f, 125f, 924f, 62f);
        var previous = Call<Rect>("AlchemySourcePagingButtonRect", viewport, true);
        var next = Call<Rect>("AlchemySourcePagingButtonRect", viewport, false);
        var cards = Call<Rect>("AlchemySourceListViewport", viewport, true);
        Assert.IsFalse(cards.Overlaps(previous));
        Assert.IsFalse(cards.Overlaps(next));
        Assert.GreaterOrEqual(cards.x - previous.xMax, 10f);
        Assert.GreaterOrEqual(next.x - cards.xMax, 10f);
    }

    [Test]
    public void ShortListsKeepTheirFullWidth()
    {
        var viewport = new Rect(184f, 125f, 924f, 62f);
        Assert.AreEqual(viewport, Call<Rect>("AlchemySourceListViewport", viewport, false));
    }

    [Test]
    public void NextThenPreviousReturnsWithoutReachingTheEnd()
    {
        var next = Call<float>("AlchemySourcePageOffset", 0f, 440f, 198f, false);
        Assert.AreEqual(198f, next);
        Assert.AreEqual(0f, Call<float>("AlchemySourcePageOffset", next, 440f, 198f, true));
    }

    [Test]
    public void BothEndsClampWithoutWrapping()
    {
        Assert.AreEqual(0f, Call<float>("AlchemySourcePageOffset", 0f, 440f, 198f, true));
        Assert.AreEqual(440f, Call<float>("AlchemySourcePageOffset", 440f, 440f, 198f, false));
        Assert.AreEqual(440f, Call<float>("AlchemySourcePageOffset", 396f, 440f, 198f, false));
        Assert.AreEqual(242f, Call<float>("AlchemySourcePageOffset", 440f, 440f, 198f, true));
        Assert.AreEqual(0f, Call<float>("AlchemySourcePageOffset", 44f, 440f, 198f, true));
    }

    [TestCase(0, 1)]
    [TestCase(6, 1)]
    [TestCase(7, 2)]
    [TestCase(12, 2)]
    [TestCase(13, 3)]
    public void DesktopPagingIncludesEveryFileWithoutAnEmptyTrailingPage(int count, int pages)
    {
        Assert.AreEqual(pages, Call<int>("MixDesktopPageCount", count));
    }

    [TestCase(MusicFileType.Beat, 0)]
    [TestCase(MusicFileType.Vocal, 1)]
    [TestCase(MusicFileType.FullMix, 2)]
    [TestCase(MusicFileType.SFX, 3)]
    [TestCase(MusicFileType.Adlib, -1)]
    public void DesktopIconsAndFiltersDoNotDependOnEnumOrdinals(MusicFileType type, int category)
    {
        Assert.AreEqual(category, Call<int>("MixDesktopFileCategory", type));
    }

    [Test]
    public void DesktopSeparatesInsertSfxFromReplacementEffects()
    {
        var insert = new MusicFileData
        {
            id = "store_mixer_beat_12",
            displayName = "What Ad-lib.wav",
            type = MusicFileType.SFX
        };
        var replacement = new MusicFileData
        {
            id = "store_cat_vocalizer",
            displayName = "Cat Vocalizer.effect",
            type = MusicFileType.SFX
        };

        Assert.AreEqual(3,
            Call<int>("MixDesktopFileCategoryForFile", insert));
        Assert.AreEqual(4,
            Call<int>("MixDesktopFileCategoryForFile", replacement));
    }

    [Test]
    public void DesktopFilesAndSlotsHaveSeparateUnclippedHitTargets()
    {
        var files = Call<Rect>("MixDesktopFilesPanelRect");
        var slots = Call<Rect>("MixDesktopSlotsPanelRect");
        var paging = Call<Rect>("MixDesktopRect", 253f, 515f, 724f, 35f);
        var hits = new List<Rect>();
        for (var i = 0; i < 6; i++)
        {
            var hit = Call<Rect>("MixDesktopFileRect", i);
            Assert.IsTrue(files.Contains(hit.min) && files.Contains(hit.max));
            Assert.IsFalse(hit.Overlaps(paging));
            Assert.IsFalse(hit.Overlaps(slots));
            foreach (var previous in hits) Assert.IsFalse(hit.Overlaps(previous));
            hits.Add(hit);
        }
        for (var i = 0; i < 5; i++)
        {
            var hit = Call<Rect>("MixDesktopSlotRect", i);
            Assert.IsTrue(slots.Contains(hit.min) && slots.Contains(hit.max));
            Assert.GreaterOrEqual(hit.height, 36f);
            foreach (var previous in hits) Assert.IsFalse(hit.Overlaps(previous));
            hits.Add(hit);
        }
    }

    [Test]
    public void DesktopSlotControlsHaveDedicatedNonOverlappingColumns()
    {
        for (var i = 0; i < 5; i++)
        {
            var row = Call<Rect>("MixDesktopSlotRect", i);
            var name = Call<Rect>("MixDesktopSlotNameRect", i);
            var descriptor = Call<Rect>("MixDesktopSlotDescriptorRect", i,
                true);
            var bpm = Call<Rect>("MixDesktopSlotBpmRect", i);
            var volume = Call<Rect>("MixDesktopSlotVolumeRect", i, true);
            var remove = Call<Rect>("MixDesktopSlotRemoveRect", i);

            Assert.IsTrue(row.Contains(name.min) && row.Contains(name.max));
            Assert.LessOrEqual(descriptor.xMax, bpm.xMin);
            Assert.LessOrEqual(bpm.xMax, volume.xMin);
            Assert.LessOrEqual(volume.xMax, remove.xMin);
            Assert.Less(name.xMax, remove.xMin,
                "The filename needs a visible gutter before the remove button.");
            Assert.IsTrue(row.Contains(remove.min) && row.Contains(remove.max));
        }
    }

    [Test]
    public void LongDesktopSlotNamesAreShortenedToTheirClearLane()
    {
        var style = new GUIStyle
        {
            font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"),
            fontSize = 12
        };
        const string longName =
            "this_is_a_very_long_song_name_that_must_not_run_under_remove.wav";
        const float availableWidth = 150f;

        var shortened = Call<string>("MixDesktopShortName", longName,
            availableWidth, style);

        StringAssert.EndsWith("…", shortened);
        Assert.LessOrEqual(style.CalcSize(new GUIContent(shortened)).x,
            availableWidth);
    }

    [Test]
    public void VoiceEffectHintsFitInsidePanelWithoutCoveringMixButton()
    {
        var panel = Call<Rect>("MixDesktopVoiceChangerPanelRect");
        var controlPanel = Call<Rect>("MixDesktopControlPanelRect");
        var mixButton = Call<Rect>("MixDesktopStartMixingButtonRect");
        var controls = new List<Rect>();
        for (var index = 0; index < 4; index++)
        {
            var control = Call<Rect>("MixDesktopVoiceControlRect", index);
            Assert.IsTrue(panel.Contains(control.min) && panel.Contains(control.max));
            Assert.GreaterOrEqual(control.width, 250f,
                "Each macro needs room for both endpoints and its value.");
            foreach (var previous in controls)
                Assert.IsFalse(control.Overlaps(previous));
            controls.Add(control);
        }

        Assert.Greater(mixButton.yMin, panel.yMax);
        Assert.IsFalse(mixButton.Overlaps(panel));
        Assert.IsTrue(controlPanel.Contains(mixButton.min) &&
                      controlPanel.Contains(mixButton.max),
            "The start-mixing button must stay inside its background panel.");
    }

    [Test]
    public void DesktopFilterClampsPageAndNeverChangesSelectedFiles()
    {
        WithDemo(demo =>
        {
            var library = Get<List<MusicFileData>>(demo, "firstChapterMusicLibrary");
            for (var i = 0; i < 14; i++) library.Add(new MusicFileData
            {
                id = "file" + i, displayName = "file" + i + ".wav",
                type = i % 2 == 0 ? MusicFileType.Beat : MusicFileType.FullMix
            });
            library.Add(new MusicFileData { id = "hidden", displayName = "" });
            library.Add(new MusicFileData { id = "adlib", displayName = "adlib.wav", type = MusicFileType.Adlib });
            var slots = Get<List<string>>(demo, "mixAlchemySlotIds");
            slots[0] = "file0";
            Set(demo, "mixDesktopPage", 9);
            Invoke(demo, "CollectMixDesktopFiles");
            Assert.AreEqual(14, Get<List<MusicFileData>>(demo, "mixDesktopFiles").Count);
            Assert.AreEqual(2, Get<int>(demo, "mixDesktopPage"));
            Set(demo, "mixDesktopFilter", 2);
            Invoke(demo, "CollectMixDesktopFiles");
            var visible = Get<List<MusicFileData>>(demo, "mixDesktopFiles");
            Assert.AreEqual(7, visible.Count);
            Assert.AreEqual("file13", visible[0].id, "Newest files first");
            Assert.IsTrue(visible.TrueForAll(f => f.type == MusicFileType.FullMix));
            Assert.AreEqual(1, Get<int>(demo, "mixDesktopPage"));
            Set(demo, "mixDesktopFilter", 1);
            Invoke(demo, "CollectMixDesktopFiles");
            Assert.AreEqual(0, visible.Count);
            Assert.AreEqual(0, Get<int>(demo, "mixDesktopPage"));
            Assert.AreEqual("file0", slots[0], "Filtering must never clear the queue");
        });
    }

    [Test]
    public void DesktopDropMovesExistingFileAndIgnoresOutsideDrops()
    {
        WithDemo(demo =>
        {
            var library = Get<List<MusicFileData>>(demo, "firstChapterMusicLibrary");
            library.Add(new MusicFileData { id = "beat", displayName = "beat.wav" });
            var targets = Get<Rect[]>(demo, "mixAlchemySlotDropScreenRects");
            var slots = Get<List<string>>(demo, "mixAlchemySlotIds");
            for (var i = 0; i < 5; i++) targets[i] = Call<Rect>("MixDesktopSlotRect", i);
            for (var i = 0; i < 5; i++)
            {
                Set(demo, "mixAlchemyDragPointerScreen", targets[i].center);
                Invoke(demo, "DropAlchemyFileIntoHoveredSlot", "beat");
                Assert.AreEqual("beat", slots[i]);
                Assert.AreEqual(1, slots.FindAll(id => id == "beat").Count);
            }
            Set(demo, "mixAlchemyDragPointerScreen", Vector2.zero);
            Invoke(demo, "DropAlchemyFileIntoHoveredSlot", "beat");
            Assert.AreEqual("beat", slots[4]);
        });
    }

    private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;

    [Test]
    public void TrashHitTargetCoversIconAndLabelWithoutTouchingFilesOrSlots()
    {
        var trash = Call<Rect>("MixDesktopTrashRect");
        Assert.Greater(trash.width, 100f);
        Assert.Greater(trash.height, 80f);
        Assert.IsTrue(trash.Contains(Call<Rect>("MixDesktopRect", 43f, 677f, 72f, 72f).center));
        Assert.IsTrue(trash.Contains(Call<Rect>("MixDesktopRect", 40f, 750f, 132f, 26f).center));
        for (var i = 0; i < 6; i++) Assert.IsFalse(trash.Overlaps(Call<Rect>("MixDesktopFileRect", i)));
        for (var i = 0; i < 5; i++) Assert.IsFalse(trash.Overlaps(Call<Rect>("MixDesktopSlotRect", i)));
    }

    [Test]
    public void TrashDropOnlyRequestsConfirmationAndCancelKeepsFileAndSlot()
    {
        WithDemo(demo =>
        {
            var file = AddTrashFixture(demo, "keep");
            var slots = Get<List<string>>(demo, "mixAlchemySlotIds");
            slots[0] = file.id;
            DropOnTrash(demo, file.id);
            Assert.AreEqual(file.id, Get<string>(demo, "mixDesktopPendingDeleteId"));
            Assert.AreSame(file, Invoke(demo, "FindMusicFile", file.id));
            Assert.AreEqual(file.id, slots[0]);
            Invoke(demo, "ResolveMixDesktopDelete", false);
            Assert.IsFalse((bool)Invoke(demo, "MixDesktopDeleteConfirmationOpen"));
            Assert.AreSame(file, Invoke(demo, "FindMusicFile", file.id));
            Assert.AreEqual(file.id, slots[0]);
        });
    }

    [Test]
    public void ConfirmTrashClearsOnlyDeletedFileReferencesAndPreservesOtherMixes()
    {
        WithDemo(demo =>
        {
            var file = AddTrashFixture(demo, "parent");
            var other = AddTrashFixture(demo, "other");
            var child = AddTrashFixture(demo, "child");
            child.type = MusicFileType.FullMix;
            child.parentIds = new List<string> { file.id };
            var slots = Get<List<string>>(demo, "mixAlchemySlotIds");
            slots[0] = slots[4] = file.id;
            slots[1] = other.id;
            Set(demo, "mixAlchemyResult", file);
            foreach (var field in new[] { "selectedReleaseMusicFileId", "currentBeatMusicFileId",
                         "recordingBackingMusicFileId", "currentVocalMusicFileId", "transcribingVocalMusicFileId" })
                Set(demo, field, file.id);
            DropOnTrash(demo, file.id);
            Invoke(demo, "ResolveMixDesktopDelete", true);
            Assert.IsNull(Invoke(demo, "FindMusicFile", file.id));
            Assert.AreSame(other, Invoke(demo, "FindMusicFile", other.id));
            Assert.AreSame(child, Invoke(demo, "FindMusicFile", child.id));
            CollectionAssert.Contains(child.sourceFileIds, file.id);
            Assert.AreEqual("", slots[0]);
            Assert.AreEqual("", slots[4]);
            Assert.AreEqual(other.id, slots[1]);
            Assert.IsNull(Get<MusicFileData>(demo, "mixAlchemyResult"));
            foreach (var field in new[] { "selectedReleaseMusicFileId", "currentBeatMusicFileId",
                         "recordingBackingMusicFileId", "currentVocalMusicFileId", "transcribingVocalMusicFileId" })
                Assert.AreEqual("", Get<string>(demo, field));
            Assert.IsFalse((bool)Invoke(demo, "MixDesktopDeleteConfirmationOpen"));
        });
    }

    [Test]
    public void DeletingFinalFileOnSecondPageReturnsToFirstPage()
    {
        WithDemo(demo =>
        {
            for (var i = 0; i < 7; i++) AddTrashFixture(demo, "page" + i);
            Set(demo, "mixDesktopPage", 1);
            DropOnTrash(demo, "page0");
            Invoke(demo, "ResolveMixDesktopDelete", true);
            Assert.AreEqual(0, Get<int>(demo, "mixDesktopPage"));
            Assert.AreEqual(6, Get<List<MusicFileData>>(demo, "mixDesktopFiles").Count);
        });
    }

    [Test]
    public void StoreAndTaskBeatsCannotBeDeletedThroughTrashOrConfirmation()
    {
        WithDemo(demo =>
        {
            foreach (var id in new[] { "store_mixer_beat_01", MusicFileProvenancePolicy.ProducerFeatBeatId })
            {
                var file = AddTrashFixture(demo, id);
                DropOnTrash(demo, id);
                Assert.IsFalse((bool)Invoke(demo, "MixDesktopDeleteConfirmationOpen"));
                Set(demo, "mixDesktopPendingDeleteId", id);
                Invoke(demo, "ResolveMixDesktopDelete", true);
                Assert.AreSame(file, Invoke(demo, "FindMusicFile", id));
            }
        });
    }

    [TestCase("mixAlchemyRendering")]
    [TestCase("settingsOpen")]
    [TestCase("phoneOpen")]
    [TestCase("storeOpen")]
    public void TrashDropsAreBlockedDuringRenderingOrOtherOverlays(string field)
    {
        WithDemo(demo =>
        {
            var file = AddTrashFixture(demo, "blocked");
            Set(demo, field, true);
            DropOnTrash(demo, file.id);
            Assert.IsFalse((bool)Invoke(demo, "MixDesktopDeleteConfirmationOpen"));
            Assert.AreSame(file, Invoke(demo, "FindMusicFile", file.id));
        });
    }

    [Test]
    public void TrashNeverReplacesAnExistingPendingConfirmation()
    {
        WithDemo(demo =>
        {
            AddTrashFixture(demo, "first");
            AddTrashFixture(demo, "second");
            DropOnTrash(demo, "first");
            DropOnTrash(demo, "second");
            Assert.AreEqual("first", Get<string>(demo, "mixDesktopPendingDeleteId"));
        });
    }

    [Test]
    public void DeletingResultDetachesAudioEvenWithoutASourcePreviewId()
    {
        WithDemo(demo =>
        {
            var clip = AudioClip.Create("trash-test", 64, 1, 48000, false);
            try
            {
                var file = AddTrashFixture(demo, "result");
                file.clip = clip;
                var source = demo.gameObject.AddComponent<AudioSource>();
                source.clip = clip;
                Set(demo, "vocalSource", source);
                Set(demo, "mixAlchemyResult", file);
                Set(demo, "mixAlchemyPreviewFileId", "");
                DropOnTrash(demo, file.id);
                Invoke(demo, "ResolveMixDesktopDelete", true);
                Assert.IsNull(source.clip);
            }
            finally { Object.DestroyImmediate(clip); }
        });
    }

    [TestCase(false, .075f)]
    [TestCase(true, .24f)]
    public void DropFeedbackClipsAreShortAudibleAndClickFree(bool trash, float duration)
    {
        var clip = Call<AudioClip>("BuildMixDesktopDropSfx", trash);
        try
        {
            Assert.That(clip.length, Is.EqualTo(duration).Within(.002f));
            var samples = new float[clip.samples];
            Assert.IsTrue(clip.GetData(samples, 0));
            var peak = 0f;
            var largestStep = 0f;
            for (var i = 0; i < samples.Length; i++)
            {
                peak = Mathf.Max(peak, Mathf.Abs(samples[i]));
                if (i > 0) largestStep = Mathf.Max(largestStep,
                    Mathf.Abs(samples[i] - samples[i - 1]));
            }
            Assert.That(peak, Is.InRange(.15f, .5f));
            Assert.Less(largestStep, .09f);
            Assert.AreEqual(0f, samples[0]);
            Assert.AreEqual(0f, samples[samples.Length - 1]);
        }
        finally { Object.DestroyImmediate(clip); }
    }

    [Test]
    public void SlotAndTrashDropsRouteDifferentFeedbackClips()
    {
        WithDemo(demo =>
        {
            var file = AddTrashFixture(demo, "sound");
            var targets = Get<Rect[]>(demo, "mixAlchemySlotDropScreenRects");
            targets[0] = new Rect(400, 100, 80, 50);
            Set(demo, "mixAlchemyDragPointerScreen", targets[0].center);
            Invoke(demo, "DropAlchemyFileIntoHoveredSlot", file.id);
            var source = Get<AudioSource>(demo, "mixDesktopDropSfxSource");
            Assert.AreEqual("Mixer Slot Drop - Soft Tap", source.clip.name);
            Assert.Less(source.volume, .6f, "Placement should stay quieter than the trash cue");
            var slotClip = source.clip;
            Invoke(demo, "DropAlchemyFileIntoHoveredSlot", file.id);
            Assert.AreSame(source, Get<AudioSource>(demo, "mixDesktopDropSfxSource"));
            Assert.AreSame(slotClip, source.clip, "Repeated drops reuse the same cue and source");
            Assert.IsFalse(source.loop);

            DropOnTrash(demo, file.id);
            Assert.AreEqual("Mixer Trash Drop", source.clip.name);
            Assert.AreEqual(.76f, source.volume, "Trash feedback remains unchanged");
            Assert.AreEqual(file.id, Get<string>(demo, "mixDesktopPendingDeleteId"));
        });
    }

    [Test]
    public void SlotTapDecaysQuicklyWithoutARingingTail()
    {
        var first = Call<AudioClip>("BuildMixDesktopDropSfx", false);
        var second = Call<AudioClip>("BuildMixDesktopDropSfx", false);
        try
        {
            var samples = new float[first.samples];
            var repeated = new float[second.samples];
            first.GetData(samples, 0);
            second.GetData(repeated, 0);
            CollectionAssert.AreEqual(samples, repeated);
            var totalEnergy = 0f;
            var tailEnergy = 0f;
            for (var i = 0; i < samples.Length; i++)
            {
                var energy = samples[i] * samples[i];
                totalEnergy += energy;
                if (i >= first.frequency * .035f) tailEnergy += energy;
            }
            Assert.Less(tailEnergy / totalEnergy, .01f,
                "At least 99% of energy belongs to the contact, not a sustained beep");
        }
        finally { Object.DestroyImmediate(first); Object.DestroyImmediate(second); }
    }

    [Test]
    public void HotReloadReplacesTheOldRisingSlotCue()
    {
        var old = AudioClip.Create("Mixer Slot Drop", 7938, 1, 44100, false);
        try
        {
            WithDemo(demo =>
            {
                Set(demo, "mixDesktopSlotDropClip", old);
                Invoke(demo, "PlayMixDesktopDropSfx", false);
                var source = Get<AudioSource>(demo, "mixDesktopDropSfxSource");
                Assert.AreNotSame(old, source.clip);
                Assert.AreEqual("Mixer Slot Drop - Soft Tap", source.clip.name);
            });
        }
        finally { Object.DestroyImmediate(old); }
    }

    [Test]
    public void DroppingOutsideSlotsDoesNotCreatePlacementFeedback()
    {
        WithDemo(demo =>
        {
            var file = AddTrashFixture(demo, "outside");
            Set(demo, "mixAlchemyDragPointerScreen", new Vector2(-100, -100));
            Invoke(demo, "DropAlchemyFileIntoHoveredSlot", file.id);
            Assert.IsNull(Get<AudioSource>(demo, "mixDesktopDropSfxSource"));
        });
    }

    [MenuItem("Tools/Show Me The Rap/Audio/Export Slot Drop Preview")]
    public static void ExportSlotDropPreview()
    {
        WithDemo(demo =>
        {
            Invoke(demo, "PlayMixDesktopDropSfx", false);
            var source = Get<AudioSource>(demo, "mixDesktopDropSfxSource");
            var samples = new float[source.clip.samples];
            source.clip.GetData(samples, 0);
            for (var i = 0; i < samples.Length; i++) samples[i] *= source.volume;
            var preview = AudioClip.Create("Slot Drop Preview", samples.Length, 1, source.clip.frequency, false);
            try
            {
                preview.SetData(samples, 0);
                var path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "undergo-slot-drop.wav");
                WavAudioFile.Write(preview, path);
                Debug.Log("[MixerSlotDrop] Preview at runtime gain: " + path);
            }
            finally { Object.DestroyImmediate(preview); }
        });
    }

    private static MusicFileData AddTrashFixture(ShowMeTheRapDemo demo, string id)
    {
        var file = new MusicFileData { id = id, displayName = id + ".wav", type = MusicFileType.Beat };
        Get<List<MusicFileData>>(demo, "firstChapterMusicLibrary").Add(file);
        return file;
    }

    private static void DropOnTrash(ShowMeTheRapDemo demo, string id)
    {
        var trash = Call<Rect>("MixDesktopTrashRect");
        Set(demo, "mixDesktopTrashDropScreenRect", trash);
        Set(demo, "mixAlchemyDragPointerScreen", trash.center);
        Invoke(demo, "DropAlchemyFileIntoHoveredSlot", id);
    }
    private static T Get<T>(ShowMeTheRapDemo demo, string name) =>
        (T)typeof(ShowMeTheRapDemo).GetField(name, Private).GetValue(demo);
    private static void Set(ShowMeTheRapDemo demo, string name, object value) =>
        typeof(ShowMeTheRapDemo).GetField(name, Private).SetValue(demo, value);
    private static object Invoke(ShowMeTheRapDemo demo, string name, params object[] args) =>
        typeof(ShowMeTheRapDemo).GetMethod(name, Private).Invoke(demo, args);
    private static void WithDemo(Action<ShowMeTheRapDemo> test)
    {
        var host = new GameObject("Mix desktop test");
        host.SetActive(false); // No Awake, microphone, or real career writes.
        var demo = host.AddComponent<ShowMeTheRapDemo>();
        Set(demo, "suppressCareerSaveForTitleReload", true);
        try { test(demo); }
        finally { Object.DestroyImmediate(host); }
    }

    [MenuItem("Tools/Show Me The Rap/Tests/Mixing Desktop")]
    public static void RunChecks()
    {
        var count = 0;
        foreach (var method in typeof(MixSourcePagingTests).GetMethods())
        {
            var cases = method.GetCustomAttributes(typeof(TestCaseAttribute), false);
            if (cases.Length == 0 && !method.IsDefined(typeof(TestAttribute), false)) continue;
            var arguments = cases.Length == 0 ? new[] { new object[0] } :
                Array.ConvertAll(cases, item => ((TestCaseAttribute)item).Arguments);
            foreach (var args in arguments)
            {
                method.Invoke(new MixSourcePagingTests(), args);
                count++;
            }
        }
        Debug.Log($"[MIXING DESKTOP TESTS] {count} checks passed.");
    }
}
