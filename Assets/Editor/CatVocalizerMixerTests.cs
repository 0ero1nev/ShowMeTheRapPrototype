using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

public sealed class CatVocalizerMixerTests
{
    private const BindingFlags PrivateInstance = BindingFlags.Instance |
                                                  BindingFlags.NonPublic;
    private const BindingFlags PrivateStatic = BindingFlags.Static |
                                                BindingFlags.NonPublic;
    private GameObject host;
    private ShowMeTheRapDemo demo;
    private AudioClip vocal;
    private AudioClip rendered;

    [SetUp]
    public void SetUp()
    {
        host = new GameObject("Cat Vocalizer Mixer test");
        host.SetActive(false);
        demo = host.AddComponent<ShowMeTheRapDemo>();
        Set("suppressCareerSaveForTitleReload", true);
        Set("firstChapterMusicLibraryLoaded", true);
    }

    [TearDown]
    public void TearDown()
    {
        if (rendered != null) Object.DestroyImmediate(rendered);
        if (vocal != null) Object.DestroyImmediate(vocal);
        if (host != null) Object.DestroyImmediate(host);
    }

    [Test]
    public void PurchaseImmediatelyAddsProtectedEffectToMixerLibrary()
    {
        Set("cash", 1000);

        Call("BuyStoreItem", 36);

        Assert.IsTrue(Get<bool[]>("storePurchased")[36]);
        var file = Library().Find(entry =>
            entry != null && entry.id == "store_cat_vocalizer");
        Assert.IsNotNull(file);
        Assert.AreEqual(MusicFileType.SFX, file.type);
        Assert.AreEqual("Cat Vocalizer.effect", file.displayName);
        Assert.IsNotNull(file.clip);
        Assert.IsTrue(file.genes.Exists(gene => gene.geneId == "cat"));
        Assert.IsTrue(file.genes.Exists(gene => gene.geneId == "meme"));
        Assert.IsFalse(file.tags.Contains("internet"));
        Assert.AreEqual(3, CallStatic<int>("MixDesktopFileCategory",
            MusicFileType.SFX));
        Assert.AreEqual(6, CallStatic<int>("MixDesktopFileIconForFile", file),
            "Vocalizer products should use the dedicated effect-pedal icon.");
        Assert.AreEqual("VOCAL FX",
            CallStatic<string>("MusicFileDescriptor", file));
        Assert.IsTrue(CallStatic<bool>("IsProtectedStoreMixerFile", file));
    }

    [Test]
    public void ExistingPurchaseRepairsMissingEffectFile()
    {
        Get<bool[]>("storePurchased")[36] = true;

        Call("EnsureFirstChapterMusicLibrary");
        Call("EnsureFirstChapterMusicLibrary");

        Assert.AreEqual(1, Library().FindAll(entry =>
            entry != null && entry.id == "store_cat_vocalizer").Count);
    }

    [Test]
    public void BuiltInRapVocalAppearsInProjectVocalFiles()
    {
        Call("EnsureFirstChapterMusicLibrary");
        Call("EnsureFirstChapterMusicLibrary");

        var files = Library().FindAll(entry => entry != null &&
            entry.id == "builtin_rap_vocal");
        Assert.AreEqual(1, files.Count);
        var file = files[0];
        Assert.AreEqual("rap_vocal.wav", file.displayName);
        Assert.AreEqual(MusicFileType.Vocal, file.type);
        Assert.AreEqual(146f, file.bpm);
        Assert.AreEqual("C# minor", file.key);
        Assert.IsTrue(file.tags.Contains("rap"));
        Assert.IsNotNull(file.clip);
        Assert.That(file.clip.length, Is.EqualTo(6.575f).Within(.02f));
    }

    [Test]
    public void GrumpyCatPurchaseAddsASeparateEffectFile()
    {
        Set("cash", 1000);

        Call("BuyStoreItem", 37);

        Assert.IsTrue(Get<bool[]>("storePurchased")[37]);
        var file = Library().Find(entry => entry != null &&
            entry.id == "store_grumpy_cat_vocalizer");
        Assert.IsNotNull(file);
        Assert.AreEqual("Grumpy Cat Vocalizer.effect", file.displayName);
        Assert.IsNotNull(file.clip);
        Assert.That(file.clip.length, Is.GreaterThan(2f));
        Assert.AreEqual(315f, CallStatic<float>(
            "ReplacementVocalizerBasePitch", file));
    }

    [Test]
    public void DogVocalizerPurchaseAddsHuskyReplacementEffect()
    {
        Set("cash", 1000);

        Call("BuyStoreItem", 46);

        Assert.IsTrue(Get<bool[]>("storePurchased")[46]);
        var file = Library().Find(entry => entry != null &&
            entry.id == "store_dog_vocalizer");
        Assert.IsNotNull(file);
        Assert.AreEqual("Dog Vocalizer.effect", file.displayName);
        Assert.AreEqual(MusicFileType.SFX, file.type);
        Assert.IsNotNull(file.clip);
        Assert.That(file.clip.length, Is.EqualTo(5.221f).Within(.02f));
        Assert.IsTrue(file.tags.Contains("dog"));
        Assert.IsTrue(file.genes.Exists(gene => gene.geneId == "dog"));
        Assert.IsTrue(CallStatic<bool>("IsReplacementVocalizerFile", file));
        Assert.IsTrue(CallStatic<bool>("IsProtectedStoreMixerFile", file));
    }

    [Test]
    public void VocalAndEffectRenderOneMeowPerDetectedRegion()
    {
        vocal = TwoPhraseVocal();
        var meow = Resources.Load<AudioClip>(
            "Audio/ReplacementEffects/CatMeow");
        Assert.IsNotNull(meow);
        var target = new MusicFileData
        {
            id = "vocal_test",
            displayName = "vocal_test.wav",
            type = MusicFileType.Vocal,
            energy = 60f,
            clip = vocal,
            tags = new List<string> { "vocal", "rap" }
        };
        var effect = new MusicFileData
        {
            id = "store_cat_vocalizer",
            displayName = "Cat Vocalizer.effect",
            type = MusicFileType.SFX,
            energy = 58f,
            chaos = 42f,
            clip = meow,
            tags = new List<string> { "cat", "weird" }
        };
        var inputs = new List<MusicFileData> { target, effect };
        var analysis = MixAlchemyPolicy.Analyze(inputs, 413);
        var arguments = new object[] { inputs, analysis, 413, null };

        rendered = (AudioClip)typeof(ShowMeTheRapDemo)
            .GetMethod("RenderMixAlchemyAudio", PrivateStatic)
            .Invoke(null, arguments);
        var replacement = (ReplacementEffectResult)arguments[3];

        Assert.IsNotNull(rendered, replacement?.failureReason);
        Assert.IsNotNull(replacement);
        Assert.IsTrue(replacement.replacementApplied);
        Assert.AreEqual(2, replacement.renderedRegionCount);
        Assert.That(Peak(rendered, 0f, .08f), Is.LessThan(.0001f),
            "The effect control must not leak the raw meow at time zero.");
        Assert.That(Peak(rendered, .20f, .38f), Is.GreaterThan(.01f));
        Assert.That(Peak(rendered, .72f, .92f), Is.GreaterThan(.01f));
        Assert.Greater(replacement.analysis.regions[1].pitchHz,
            replacement.analysis.regions[0].pitchHz * 1.45f,
            "The replacement driver must retain the Vocal's low-to-high move.");
    }

    [Test]
    public void GrumpyCatAlsoTriggersOncePerDetectedRegion()
    {
        vocal = TwoPhraseVocal();
        var grumpy = Resources.Load<AudioClip>(
            "Audio/ReplacementEffects/GrumpyCatMeow");
        Assert.IsNotNull(grumpy);
        var target = new MusicFileData
        {
            id = "vocal_grumpy_test", displayName = "vocal.wav",
            type = MusicFileType.Vocal, energy = 60f, clip = vocal,
            tags = new List<string> { "vocal", "rap" }
        };
        var effect = new MusicFileData
        {
            id = "store_grumpy_cat_vocalizer",
            displayName = "Grumpy Cat Vocalizer.effect",
            type = MusicFileType.SFX, clip = grumpy,
            tags = new List<string> { "cat", "weird" }
        };
        var inputs = new List<MusicFileData> { target, effect };
        var analysis = MixAlchemyPolicy.Analyze(inputs, 712);
        var arguments = new object[] { inputs, analysis, 712, null };

        rendered = (AudioClip)typeof(ShowMeTheRapDemo)
            .GetMethod("RenderMixAlchemyAudio", PrivateStatic)
            .Invoke(null, arguments);
        var replacement = (ReplacementEffectResult)arguments[3];

        Assert.IsNotNull(rendered, replacement?.failureReason);
        Assert.IsTrue(replacement.replacementApplied);
        Assert.AreEqual(2, replacement.renderedRegionCount);
        Assert.That(Peak(rendered, .20f, .38f), Is.GreaterThan(.01f));
        Assert.That(Peak(rendered, .72f, .92f), Is.GreaterThan(.01f));
    }

    private List<MusicFileData> Library() =>
        Get<List<MusicFileData>>("firstChapterMusicLibrary");

    private void Set(string name, object value) =>
        typeof(ShowMeTheRapDemo).GetField(name, PrivateInstance)
            .SetValue(demo, value);

    private T Get<T>(string name) => (T)typeof(ShowMeTheRapDemo)
        .GetField(name, PrivateInstance).GetValue(demo);

    private void Call(string name, params object[] args) =>
        typeof(ShowMeTheRapDemo).GetMethod(name, PrivateInstance)
            .Invoke(demo, args);

    private static T CallStatic<T>(string name, params object[] args) =>
        (T)typeof(ShowMeTheRapDemo).GetMethod(name, PrivateStatic)
            .Invoke(null, args);

    private static AudioClip TwoPhraseVocal()
    {
        const int sampleRate = 16000;
        var samples = new float[Mathf.RoundToInt(sampleRate * 1.2f)];
        AddTone(samples, sampleRate, .15f, .40f, 220f);
        AddTone(samples, sampleRate, .65f, .95f, 440f);
        var clip = AudioClip.Create("two phrase vocal", samples.Length, 1,
            sampleRate, false);
        clip.SetData(samples, 0);
        return clip;
    }

    private static void AddTone(float[] samples, int sampleRate,
        float startTime, float endTime, float pitch)
    {
        var start = Mathf.RoundToInt(startTime * sampleRate);
        var end = Mathf.RoundToInt(endTime * sampleRate);
        var fade = Mathf.RoundToInt(.008f * sampleRate);
        for (var frame = start; frame < end; frame++)
        {
            var local = frame - start;
            var envelope = Mathf.Clamp01(Mathf.Min(local / (float)fade,
                (end - 1 - frame) / (float)fade));
            samples[frame] = Mathf.Sin(frame * pitch * Mathf.PI * 2f /
                sampleRate) * .34f * envelope;
        }
    }

    private static float Peak(AudioClip clip, float startTime, float endTime)
    {
        var start = Mathf.Clamp(Mathf.RoundToInt(startTime * clip.frequency),
            0, clip.samples);
        var end = Mathf.Clamp(Mathf.RoundToInt(endTime * clip.frequency),
            start, clip.samples);
        var samples = new float[(end - start) * clip.channels];
        if (samples.Length == 0 || !clip.GetData(samples, start)) return 0f;
        var peak = 0f;
        foreach (var sample in samples)
            peak = Mathf.Max(peak, Mathf.Abs(sample));
        return peak;
    }

}
