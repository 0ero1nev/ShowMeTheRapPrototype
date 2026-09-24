using System.Collections.Generic;
using System.IO;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

public sealed class MixCompletionAudioTests
{
    private static AudioClip Build(bool complete)
    {
        return (AudioClip)typeof(ShowMeTheRapDemo).GetMethod(
            "BuildMixAlchemyProcessSfx", BindingFlags.NonPublic |
            BindingFlags.Static).Invoke(null, new object[] { complete });
    }

    [Test]
    public void CompletionIsShortAudibleAndSmoothAtBothEnds()
    {
        var clip = Build(true);
        try
        {
            Assert.That(clip.length, Is.EqualTo(.40f).Within(.001f));
            var samples = new float[clip.samples];
            Assert.IsTrue(clip.GetData(samples, 0));
            var peak = 0f;
            var largestStep = 0f;
            foreach (var sample in samples)
            {
                Assert.IsFalse(float.IsNaN(sample) || float.IsInfinity(sample));
                peak = Mathf.Max(peak, Mathf.Abs(sample));
            }
            for (var i = 1; i < samples.Length; i++)
                largestStep = Mathf.Max(largestStep,
                    Mathf.Abs(samples[i] - samples[i - 1]));
            Assert.That(peak, Is.InRange(.15f, .5f));
            Assert.Less(largestStep, .07f, "No hard cuts or clicks");
            Assert.AreEqual(0f, samples[0]);
            Assert.AreEqual(0f, samples[samples.Length - 1]);
        }
        finally { Object.DestroyImmediate(clip); }
    }

    [Test]
    public void CompletionDoesNotRandomizeBetweenRenders()
    {
        var first = Build(true);
        var second = Build(true);
        try
        {
            var a = new float[first.samples];
            var b = new float[second.samples];
            Assert.IsTrue(first.GetData(a, 0));
            Assert.IsTrue(second.GetData(b, 0));
            CollectionAssert.AreEqual(a, b);
        }
        finally
        {
            Object.DestroyImmediate(first);
            Object.DestroyImmediate(second);
        }
    }

    [Test]
    public void StartCueKeepsItsOriginalDuration()
    {
        var clip = Build(false);
        try { Assert.That(clip.length, Is.EqualTo(.58f).Within(.001f)); }
        finally { Object.DestroyImmediate(clip); }
    }

    [Test]
    public void FailedRenderNeverPlaysSuccess()
    {
        // Do not run Awake or touch the real player's career/microphone.
        var host = new GameObject("Mix completion test");
        host.SetActive(false);
        var demo = host.AddComponent<ShowMeTheRapDemo>();
        const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
        var type = typeof(ShowMeTheRapDemo);
        type.GetField("suppressCareerSaveForTitleReload", flags).SetValue(demo, true);
        try
        {
            type.GetField("mixAlchemyRendering", flags).SetValue(demo, true);
            type.GetField("mixAlchemyRenderStartedAt", flags).SetValue(demo,
                Time.unscaledTime - 3f);
            type.GetMethod("UpdateMixAlchemyRenderProcess", flags).Invoke(demo, null);
            Assert.IsFalse((bool)type.GetField("mixAlchemyRendering", flags).GetValue(demo));
            Assert.IsFalse((bool)type.GetField("mixAlchemyRenderFinalizing", flags).GetValue(demo));
            Assert.IsNull(type.GetField("mixAlchemyResult", flags).GetValue(demo));
            Assert.IsNull(type.GetField("mixAlchemyCompleteSfxClip", flags).GetValue(demo));
            Assert.IsNull(type.GetField("mixAlchemyCompleteSfxSource", flags).GetValue(demo));
        }
        finally { Object.DestroyImmediate(host); }
    }

    [Test]
    public void SettledCompletionFrameDoesNotRestartOfflineRender()
    {
        var host = new GameObject("Mix settled-frame test");
        host.SetActive(false);
        var demo = host.AddComponent<ShowMeTheRapDemo>();
        const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
        var type = typeof(ShowMeTheRapDemo);
        try
        {
            type.GetField("mixAlchemyRendering", flags).SetValue(demo, true);
            type.GetField("mixAlchemyRenderFinalizing", flags)
                .SetValue(demo, true);
            type.GetField("mixAlchemyRenderStartedAt", flags).SetValue(demo,
                Time.unscaledTime - 3f);

            type.GetMethod("UpdateMixAlchemyRenderProcess", flags)
                .Invoke(demo, null);

            Assert.IsTrue((bool)type.GetField("mixAlchemyRendering", flags)
                .GetValue(demo));
            Assert.IsTrue((bool)type.GetField("mixAlchemyRenderFinalizing", flags)
                .GetValue(demo));
            Assert.IsNull(type.GetField("mixAlchemyResult", flags)
                .GetValue(demo));
        }
        finally { Object.DestroyImmediate(host); }
    }

    [MenuItem("Tools/Show Me The Rap/Audio/Check Mix Completion")]
    public static void CheckAndExportPreview()
    {
        var tests = new MixCompletionAudioTests();
        tests.CompletionIsShortAudibleAndSmoothAtBothEnds();
        tests.CompletionDoesNotRandomizeBetweenRenders();
        tests.StartCueKeepsItsOriginalDuration();
        tests.FailedRenderNeverPlaysSuccess();
        tests.SettledCompletionFrameDoesNotRestartOfflineRender();
        var clip = Build(true);
        try
        {
            var path = Path.Combine(Path.GetTempPath(), "undergo-mix-completion.wav");
            WavAudioFile.Write(clip, path);
            Debug.Log("[MixCompletionAudio] 5 checks passed. Preview: " + path);
        }
        finally { Object.DestroyImmediate(clip); }
    }
}
