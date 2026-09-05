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
    public void PillSellerChargesOnceAndActivatesOneSession()
    {
        var gameObject = new GameObject("pill-seller-test");
        var demo = gameObject.AddComponent<ShowMeTheRapDemo>();
        var flags = BindingFlags.Instance | BindingFlags.NonPublic;
        var type = typeof(ShowMeTheRapDemo);
        type.GetField("suppressCareerSaveForTitleReload", flags).SetValue(demo, true);
        type.GetField("cash", flags).SetValue(demo, 700);
        var select = type.GetMethod("SelectPillSellerReply", flags);
        select.Invoke(demo, new object[] { 0 });
        Assert.AreEqual(700, type.GetField("cash", flags).GetValue(demo));
        select.Invoke(demo, new object[] { 2 });
        Assert.AreEqual(200, type.GetField("cash", flags).GetValue(demo));
        Assert.IsTrue((bool)type.GetField("pillEffectActive", flags).GetValue(demo));
        select.Invoke(demo, new object[] { 1 });
        Assert.AreEqual(200, type.GetField("cash", flags).GetValue(demo));
        Object.DestroyImmediate(gameObject);
    }

    [Test]
    public void PillSellerDoesNotCompleteWithoutFiveHundredCash()
    {
        var gameObject = new GameObject("pill-seller-poor-test");
        var demo = gameObject.AddComponent<ShowMeTheRapDemo>();
        var flags = BindingFlags.Instance | BindingFlags.NonPublic;
        var type = typeof(ShowMeTheRapDemo);
        type.GetField("suppressCareerSaveForTitleReload", flags).SetValue(demo, true);
        // Awake may hydrate the active pill flag from the developer's current
        // career save; this test must begin from a clean, inactive session.
        type.GetField("pillEffectActive", flags).SetValue(demo, false);
        type.GetField("cash", flags).SetValue(demo, 499);
        var select = type.GetMethod("SelectPillSellerReply", flags);
        select.Invoke(demo, new object[] { 0 });
        select.Invoke(demo, new object[] { 0 });
        Assert.AreEqual(1, type.GetField("pillSellerDialogueStep", flags).GetValue(demo));
        Assert.IsFalse((bool)type.GetField("pillEffectActive", flags).GetValue(demo));
        Assert.AreEqual(499, type.GetField("cash", flags).GetValue(demo));
        Object.DestroyImmediate(gameObject);
    }

    [Test]
    public void VisualPresetsEscalateAndLevelZeroHasNoWaveformDrift()
    {
        Assert.Less(PillFXPreset.Levels[1].warp, PillFXPreset.Levels[2].warp);
        Assert.Less(PillFXPreset.Levels[2].warp, PillFXPreset.Levels[3].warp);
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
        Assert.AreEqual(.85f, fullSettings.playbackSpeed, .0001f);
        Assert.AreEqual(30f, fullSettings.pitchDriftCents, .0001f);
        Assert.AreEqual(.24f, fullSettings.delayMix, .0001f);
        Assert.AreEqual(.36f, fullSettings.vocalSpaceMix, .0001f);
        Assert.AreEqual(.12f, fullSettings.stereoDrift, .0001f);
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
        Assert.That(source.pitch, Is.InRange(.82f, .88f));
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
    public void InactivePerceptionRestoresPitchCapturedDuringSlowPlayback()
    {
        var gameObject = new GameObject("Pill Pitch Recovery Test");
        var source = gameObject.AddComponent<AudioSource>();
        source.pitch = .85f;
        var controller = new PillAudioFXController();
        controller.Register(source, PillAudioRole.Music);

        controller.UpdateEffect(false, 0f);

        Assert.AreEqual(1f, source.pitch, .0001f);
        Object.DestroyImmediate(gameObject);
    }

    [Test]
    public void PillGrabShaderExistsAndIsSupportedByCurrentRenderer()
    {
        var shader = Shader.Find("Hidden/ShowMeTheRap/PillTripGrab");
        Assert.IsNotNull(shader);
        Assert.IsTrue(shader.isSupported);
    }
}
