using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;

public sealed class PsychedelicFxProcessorTests
{
    [Test]
    public void ThreeLevelsGenerateDeterministicTwoToFiveEvents()
    {
        for (var level = 1; level <= 3; level++)
        {
            var first = PsychedelicFxProcessor.GenerateEvents(12f, level, 91);
            var second = PsychedelicFxProcessor.GenerateEvents(12f, level, 91);
            Assert.That(first.Count, Is.InRange(2, 5));
            Assert.AreEqual(first.Count, second.Count);
            for (var i = 0; i < first.Count; i++)
            {
                Assert.AreEqual(first[i].effect, second[i].effect);
                Assert.AreEqual(first[i].startSeconds, second[i].startSeconds);
                Assert.That(first[i].startSeconds, Is.GreaterThanOrEqualTo(0f));
                Assert.That(first[i].startSeconds + first[i].durationSeconds,
                    Is.LessThanOrEqualTo(12.001f));
            }
        }
    }

    [Test]
    public void FirstMutationIsAudibleDuringShortOpeningPreview()
    {
        for (var level = 1; level <= 3; level++)
        {
            var events = PsychedelicFxProcessor.GenerateEvents(60f, level, 91);
            Assert.IsNotEmpty(events);
            Assert.That(events[0].startSeconds, Is.LessThanOrEqualTo(3.2f));
            Assert.That(events[0].durationSeconds, Is.GreaterThanOrEqualTo(.22f));
            Assert.That(events[0].amount, Is.GreaterThanOrEqualTo(.44f));
        }
    }

    [Test]
    public void ContinuousStemBedTreatsBeatAndVocalDifferently()
    {
        const int rate = 8000;
        var source = new float[rate * 2];
        for (var i = 0; i < source.Length; i++)
            source[i] = Mathf.Sin(i * .071f) * .32f +
                        Mathf.Sin(i * .013f) * .12f;
        var beat = (float[])source.Clone();
        var vocal = (float[])source.Clone();
        PsychedelicFxProcessor.ApplyStemBed(beat, 1, rate,
            MusicFileType.Beat, 2, 77);
        PsychedelicFxProcessor.ApplyStemBed(vocal, 1, rate,
            MusicFileType.Vocal, 2, 77);
        CollectionAssert.AreNotEqual(source, beat);
        CollectionAssert.AreNotEqual(source, vocal);
        CollectionAssert.AreNotEqual(beat, vocal);
        Assert.That(MeanAbsoluteDifference(source, beat), Is.GreaterThan(.01f));
        Assert.That(MeanAbsoluteDifference(source, vocal), Is.GreaterThan(.01f));
    }

    private static float MeanAbsoluteDifference(float[] left, float[] right)
    {
        var total = 0f;
        for (var i = 0; i < left.Length; i++)
            total += Mathf.Abs(left[i] - right[i]);
        return total / left.Length;
    }

    [Test]
    public void OfflineProcessorChangesCopyWithoutMutatingSource()
    {
        var source = AudioClip.Create("source", 8000, 1, 8000, false);
        var data = new float[8000];
        for (var i = 0; i < data.Length; i++) data[i] = Mathf.Sin(i * .071f) * .3f;
        source.SetData(data, 0);
        List<PsychedelicFxEvent> events;
        var result = PsychedelicFxProcessor.Process(source, 3, 77, out events);
        var after = new float[data.Length];
        source.GetData(after, 0);
        CollectionAssert.AreEqual(data, after);
        Assert.AreNotSame(source, result);
        Assert.That(events.Count, Is.InRange(2, 5));
        Object.DestroyImmediate(result);
        Object.DestroyImmediate(source);
    }

    [Test]
    public void ActivationEndsAfterOneCompletedMixSession()
    {
        var gameObject = new GameObject("pill-test");
        var demo = gameObject.AddComponent<ShowMeTheRapDemo>();
        var flags = BindingFlags.Instance | BindingFlags.NonPublic;
        typeof(ShowMeTheRapDemo).GetField("suppressCareerSaveForTitleReload", flags)
            .SetValue(demo, true);
        demo.ActivatePillEffectSession();
        var field = typeof(ShowMeTheRapDemo).GetField("pillEffectActive", flags);
        var complete = typeof(ShowMeTheRapDemo).GetMethod(
            "CompletePillEffectSession", flags);
        Assert.IsTrue((bool)field.GetValue(demo));
        complete.Invoke(demo, null);
        Assert.IsFalse((bool)field.GetValue(demo));
        complete.Invoke(demo, null);
        Assert.IsFalse((bool)field.GetValue(demo));
        Object.DestroyImmediate(gameObject);
    }

    [Test]
    public void PillSellerUnlocksPurchaseWithoutAutoTakingPill()
    {
        var gameObject = new GameObject("pill-seller-test");
        var demo = gameObject.AddComponent<ShowMeTheRapDemo>();
        var flags = BindingFlags.Instance | BindingFlags.NonPublic;
        var type = typeof(ShowMeTheRapDemo);
        type.GetField("suppressCareerSaveForTitleReload", flags).SetValue(demo, true);
        // Awake can hydrate the developer's real inventory before suppression
        // is set. This test owns a clean inventory explicitly.
        type.GetField("drugInventory", flags).SetValue(demo,
            new DrugInventory());
        type.GetField("cash", flags).SetValue(demo, 700);
        var select = type.GetMethod("SelectPillSellerReply", flags);
        select.Invoke(demo, new object[] { 0 });
        Assert.AreEqual(700, type.GetField("cash", flags).GetValue(demo));
        select.Invoke(demo, new object[] { 2 });
        Assert.AreEqual(700, type.GetField("cash", flags).GetValue(demo));
        Assert.IsFalse((bool)type.GetField("pillEffectActive", flags).GetValue(demo));
        var purchase = type.GetMethod("TryPurchasePills", flags);
        Assert.IsTrue((bool)purchase.Invoke(demo, new object[] { 1 }));
        Assert.AreEqual(200, type.GetField("cash", flags).GetValue(demo));
        var inventory = (DrugInventory)type.GetField("drugInventory", flags)
            .GetValue(demo);
        Assert.AreEqual(1, inventory.ownedCount);
        Object.DestroyImmediate(gameObject);
    }

    [Test]
    public void PillSellerPurchaseDoesNotCompleteWithoutFiveHundredCash()
    {
        var gameObject = new GameObject("pill-seller-poor-test");
        var demo = gameObject.AddComponent<ShowMeTheRapDemo>();
        var flags = BindingFlags.Instance | BindingFlags.NonPublic;
        var type = typeof(ShowMeTheRapDemo);
        type.GetField("suppressCareerSaveForTitleReload", flags).SetValue(demo, true);
        // Awake may hydrate the active pill flag from the developer's current
        // career save; this test must begin from a clean, inactive session.
        type.GetField("pillEffectActive", flags).SetValue(demo, false);
        type.GetField("drugInventory", flags).SetValue(demo,
            new DrugInventory());
        type.GetField("cash", flags).SetValue(demo, 499);
        var purchase = type.GetMethod("TryPurchasePills", flags);
        Assert.IsFalse((bool)purchase.Invoke(demo, new object[] { 1 }));
        Assert.IsFalse((bool)type.GetField("pillEffectActive", flags).GetValue(demo));
        Assert.AreEqual(499, type.GetField("cash", flags).GetValue(demo));
        var inventory = (DrugInventory)type.GetField("drugInventory", flags)
            .GetValue(demo);
        Assert.AreEqual(0, inventory.ownedCount);
        Object.DestroyImmediate(gameObject);
    }

    [Test]
    public void PillSellerConversationAndRepliesFollowEnglishUiLanguage()
    {
        var gameObject = new GameObject("pill-seller-localization-test");
        var demo = gameObject.AddComponent<ShowMeTheRapDemo>();
        var flags = BindingFlags.Instance | BindingFlags.NonPublic;
        var type = typeof(ShowMeTheRapDemo);
        type.GetField("suppressCareerSaveForTitleReload", flags)
            .SetValue(demo, true);
        type.GetField("uiLanguageIndex", flags).SetValue(demo, 1);
        type.GetField("pillSellerDialogueStep", flags).SetValue(demo, 2);
        var choices = (int[])type.GetField("pillSellerDialogueChoices", flags)
            .GetValue(demo);
        choices[0] = 0;
        choices[1] = 0;

        var conversation = (System.Collections.IEnumerable)type.GetMethod(
            "BuildPillSellerConversation", flags).Invoke(demo, null);
        var transcript = "";
        foreach (var line in conversation)
            transcript += "\n" + line.GetType().GetField("text").GetValue(line);
        StringAssert.Contains("HEARD YOU MAKE MUSIC", transcript);
        StringAssert.Contains("INSPIRATION", transcript);
        StringAssert.Contains("500 EACH", transcript);
        StringAssert.DoesNotContain("听说你写歌的", transcript);
        StringAssert.DoesNotContain("灵感", transcript);

        var options = (System.Array)type.GetMethod("PillSellerOptions", flags)
            .Invoke(demo, new object[] { 0 });
        Assert.AreEqual("WHO ARE YOU?",
            options.GetValue(0).GetType().GetField("text")
                .GetValue(options.GetValue(0)));
        Object.DestroyImmediate(gameObject);
    }

    [Test]
    public void PillSellerConversationToleratesIncompleteSavedChoices()
    {
        var gameObject = new GameObject("pill-seller-legacy-save-test");
        var demo = gameObject.AddComponent<ShowMeTheRapDemo>();
        var flags = BindingFlags.Instance | BindingFlags.NonPublic;
        var type = typeof(ShowMeTheRapDemo);
        type.GetField("suppressCareerSaveForTitleReload", flags)
            .SetValue(demo, true);
        type.GetField("pillSellerDialogueStep", flags).SetValue(demo, 2);
        var choices = (int[])type.GetField("pillSellerDialogueChoices", flags)
            .GetValue(demo);
        choices[0] = -1;
        choices[1] = -1;

        Assert.DoesNotThrow(() => type.GetMethod(
            "BuildPillSellerConversation", flags).Invoke(demo, null));
        Object.DestroyImmediate(gameObject);
    }

    [Test]
    public void PillTakeButtonStaysInsidePhonePanelAndIsLocalized()
    {
        var flags = BindingFlags.Instance | BindingFlags.Static |
                    BindingFlags.NonPublic;
        var type = typeof(ShowMeTheRapDemo);
        var panel = new Rect(0f, 0f, 318f, 142f);
        var button = (Rect)type.GetMethod("PillInventoryTakeButtonRect",
            flags).Invoke(null, new object[] { panel });
        Assert.GreaterOrEqual(button.width, 60f);
        Assert.LessOrEqual(button.xMax, panel.xMax - 12f);

        var gameObject = new GameObject("pill-take-localization-test");
        var demo = gameObject.AddComponent<ShowMeTheRapDemo>();
        type.GetField("suppressCareerSaveForTitleReload", flags)
            .SetValue(demo, true);
        type.GetField("uiLanguageIndex", flags).SetValue(demo, 0);
        Assert.AreEqual("服用", type.GetMethod(
            "PillInventoryTakeButtonLabel", flags).Invoke(demo, null));
        type.GetField("uiLanguageIndex", flags).SetValue(demo, 1);
        Assert.AreEqual("TAKE", type.GetMethod(
            "PillInventoryTakeButtonLabel", flags).Invoke(demo, null));
        Object.DestroyImmediate(gameObject);
    }

    [Test]
    public void VisualPresetsEscalateAndLevelZeroHasNoWaveformDrift()
    {
        Assert.Less(PillFXPreset.Levels[1].warp, PillFXPreset.Levels[2].warp);
        Assert.Less(PillFXPreset.Levels[2].warp, PillFXPreset.Levels[3].warp);
        Assert.Less(PillFXPreset.Levels[3].warp, PillFXPreset.Levels[4].warp);
        Assert.Less(PillFXPreset.Levels[1].noise, PillFXPreset.Levels[3].noise);
        Assert.Greater(PillFXPreset.Levels[1].burstMinSeconds,
            PillFXPreset.Levels[3].burstMinSeconds);
        Assert.LessOrEqual(PillFXPreset.Levels[3].cursorMaxOffset, 40f);
        var controller = new GlobalPillFXController();
        controller.SetPillLevel(0);
        Assert.AreEqual(Vector2.zero, controller.WaveformOffset(7));
    }

    [Test]
    public void CursorSettingsScaleContinuouslyWithIntensity()
    {
        var normal = PillCursorSettings.FromIntensity(0f);
        var half = PillCursorSettings.FromIntensity(.5f);
        var strongest = PillCursorSettings.FromIntensity(1f);
        Assert.AreEqual(.04f, normal.smoothTime, .0001f);
        Assert.AreEqual(.18f, strongest.smoothTime, .0001f);
        Assert.Greater(half.driftStrength, normal.driftStrength);
        Assert.Less(half.driftStrength, strongest.driftStrength);
        Assert.AreEqual(45f, strongest.maxOffset, .0001f);
        Assert.AreEqual(.30f, strongest.ghostOpacity, .0001f);
        Assert.AreEqual(12f, strongest.overshoot, .0001f);
        var precision = strongest.ForPrecisionInteraction();
        Assert.LessOrEqual(precision.smoothTime, .095f);
        Assert.LessOrEqual(precision.driftStrength, 1.25f);
        Assert.LessOrEqual(precision.maxOffset, 16f);
        Assert.LessOrEqual(precision.overshoot, 4f);
        var released = strongest.DuringRelease(1f);
        Assert.AreEqual(0f, released.driftStrength, .0001f);
        Assert.AreEqual(0f, released.ghostOpacity, .0001f);
        Assert.AreEqual(0f, released.overshoot, .0001f);
        Assert.AreEqual(4f, released.maxOffset, .0001f);
    }

    [Test]
    public void PerceptionAudioProcessesPlaybackBufferWithoutChangingClip()
    {
        var fullSettings = PillAudioSettings.FromIntensity(1f);
        Assert.AreEqual(48f, fullSettings.pitchDriftCents, .0001f);
        Assert.AreEqual(.36f, fullSettings.delayMix, .0001f);
        Assert.AreEqual(.50f, fullSettings.vocalSpaceMix, .0001f);
        Assert.AreEqual(.22f, fullSettings.stereoDrift, .0001f);
        Assert.AreEqual(.50f, fullSettings.filterAmount, .0001f);
        Assert.AreEqual(.46f, fullSettings.bitcrushAmount, .0001f);
        const int frames = 4096;
        var gameObject = new GameObject("Pill Perception Audio Test");
        var source = gameObject.AddComponent<AudioSource>();
        var clip = AudioClip.Create("untouched source", frames, 2, 48000, false);
        var original = new float[frames * 2];
        for (var i = 0; i < original.Length; i++)
            original[i] = Mathf.Sin(i * .037f) * .35f;
        clip.SetData(original, 0);
        source.clip = clip;

        var controller = new PillAudioFXController();
        controller.Register(source, PillAudioRole.Vocal);
        Assert.AreEqual(1, controller.BindingCount);
        var intensityField = typeof(PillAudioFXController).GetField("intensity",
            BindingFlags.Instance | BindingFlags.NonPublic);
        Assert.IsNotNull(intensityField);
        intensityField.SetValue(controller, .75f);
        controller.UpdateEffect(true, .75f);
        Assert.AreEqual(1f, source.pitch, .0001f);
        intensityField.SetValue(controller, 0f);
        controller.UpdateEffect(false, 0f);
        Assert.AreEqual(1f, source.pitch, .0001f);
        var filter = gameObject.GetComponent<PillPerceptionAudioFilter>();
        filter.SetParameters(1f, PillAudioSettings.FromIntensity(1f), 20f, .08f);
        var playbackBuffer = (float[])original.Clone();
        var callback = typeof(PillPerceptionAudioFilter).GetMethod(
            "OnAudioFilterRead", BindingFlags.Instance | BindingFlags.NonPublic);
        Assert.IsNotNull(callback);
        callback.Invoke(filter, new object[] { playbackBuffer, 2 });

        var changed = false;
        for (var i = 0; i < playbackBuffer.Length; i++)
            if (Mathf.Abs(playbackBuffer[i] - original[i]) > .00001f)
            {
                changed = true;
                break;
            }
        Assert.IsTrue(changed);
        Assert.AreSame(clip, source.clip);
        var stored = new float[original.Length];
        clip.GetData(stored, 0);
        CollectionAssert.AreEqual(original, stored);
        Object.DestroyImmediate(clip);
        Object.DestroyImmediate(gameObject);
    }

    [Test]
    public void PerceptionNeverChangesGameplayAudioSourcePitch()
    {
        var gameObject = new GameObject("Pill Pitch Recovery Test");
        var source = gameObject.AddComponent<AudioSource>();
        source.pitch = .85f;
        var controller = new PillAudioFXController();
        controller.Register(source, PillAudioRole.Music);

        controller.UpdateEffect(false, 0f);

        Assert.AreEqual(.85f, source.pitch, .0001f);
        Object.DestroyImmediate(gameObject);
    }

    [Test]
    public void ResetDoesNotSwallowNewAuditionOpeningEvent()
    {
        var gameObject = new GameObject("Pill Reset Race Test");
        var source = gameObject.AddComponent<AudioSource>();
        var filter = gameObject.AddComponent<PillPerceptionAudioFilter>();
        filter.Initialize(PillAudioRole.Vocal);
        filter.ResetPerceptionState();
        filter.SetParameters(.8f, PillAudioSettings.FromIntensity(1f),
            18f, .1f);
        filter.Trigger(PillAudioEvent.DelayBurst, 1f, 1f, 1);

        var callback = typeof(PillPerceptionAudioFilter).GetMethod(
            "OnAudioFilterRead", BindingFlags.Instance | BindingFlags.NonPublic);
        var buffer = new float[4096 * 2];
        for (var index = 0; index < buffer.Length; index++)
            buffer[index] = Mathf.Sin(index * .031f) * .3f;
        callback.Invoke(filter, new object[] { buffer, 2 });

        var activeEvent = typeof(PillPerceptionAudioFilter).GetField(
            "activeEvent", BindingFlags.Instance | BindingFlags.NonPublic);
        Assert.AreEqual(PillAudioEvent.DelayBurst,
            (PillAudioEvent)activeEvent.GetValue(filter));
        Object.DestroyImmediate(gameObject);
    }

    [Test]
    public void PrepareAuditionImmediatelyAppliesDoseAndMaterialRole()
    {
        var gameObject = new GameObject("Pill Audition Priming Test");
        var source = gameObject.AddComponent<AudioSource>();
        var controller = new PillAudioFXController();
        controller.Register(source, PillAudioRole.Vocal);

        controller.PrepareAudition(source, PillAudioRole.Beat, .835f,
            PillAudioEvent.Stutter);

        Assert.AreEqual(.835f, controller.Intensity, .0001f);
        var filter = gameObject.GetComponent<PillPerceptionAudioFilter>();
        Assert.AreEqual(PillAudioRole.Beat, filter.Role);
        var requestedIntensity = typeof(PillPerceptionAudioFilter).GetField(
            "requestedIntensity", BindingFlags.Instance |
                                  BindingFlags.NonPublic);
        Assert.AreEqual(.835f, (float)requestedIntensity.GetValue(filter),
            .0001f);
        Object.DestroyImmediate(gameObject);
    }

    [Test]
    public void AlteredPreviewPrintsFxWithoutChangingLibraryClip()
    {
        const int frames = 48000;
        var source = AudioClip.Create("preview source", frames, 1, 48000,
            false);
        var original = new float[frames];
        for (var index = 0; index < frames; index++)
            original[index] = Mathf.Sin(index * .041f) * .32f;
        source.SetData(original, 0);

        List<PsychedelicFxEvent> events;
        var preview = PsychedelicFxProcessor.BuildPreview(source,
            MusicFileType.Vocal, 3, 8172, out events);

        Assert.AreNotSame(source, preview);
        Assert.IsNotEmpty(events);
        var rendered = new float[frames];
        preview.GetData(rendered, 0);
        var openingChanged = false;
        for (var index = 0; index < 4096; index++)
            if (Mathf.Abs(rendered[index] - original[index]) > .0001f)
            {
                openingChanged = true;
                break;
            }
        Assert.IsTrue(openingChanged,
            "The opening preview must already sound altered.");
        var stored = new float[frames];
        source.GetData(stored, 0);
        CollectionAssert.AreEqual(original, stored);
        Object.DestroyImmediate(preview);
        Object.DestroyImmediate(source);
    }

    [Test]
    public void PillGrabShaderExistsAndIsSupportedByCurrentRenderer()
    {
        var shader = Shader.Find("Hidden/ShowMeTheRap/PillTripGrab");
        Assert.IsNotNull(shader);
        Assert.IsTrue(shader.isSupported);
    }
}
