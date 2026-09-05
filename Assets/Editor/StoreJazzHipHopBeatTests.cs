using System;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

public sealed class StoreJazzHipHopBeatTests
{
    private const BindingFlags Private = BindingFlags.Instance |
                                         BindingFlags.Static |
                                         BindingFlags.NonPublic;
    private GameObject host;
    private ShowMeTheRapDemo demo;

    [SetUp]
    public void SetUp()
    {
        host = new GameObject("Jazz Hip-Hop store beat test");
        host.SetActive(false);
        demo = host.AddComponent<ShowMeTheRapDemo>();
        Set("suppressCareerSaveForTitleReload", true);
    }

    [TearDown]
    public void TearDown()
    {
        Object.DestroyImmediate(host);
    }

    private void Set(string name, object value) => typeof(ShowMeTheRapDemo)
        .GetField(name, Private).SetValue(demo, value);

    private T Call<T>(string name, params object[] args) =>
        (T)typeof(ShowMeTheRapDemo).GetMethod(name, Private)
            .Invoke(demo, args);

    [TestCase(53, 36, "piano", "acoustic_piano")]
    [TestCase(54, 37, "electric-piano", "electric_piano")]
    public void IrisBeatsAreFifteenSecondJazzHipHopProducts(int storeIndex,
        int expectedSlot, string instrumentTag, string instrumentDna)
    {
        Assert.IsTrue(Call<bool>("IsStoreMixerBeatIndex", storeIndex));
        Assert.IsTrue(Call<bool>("IsJazzHipHopStoreBeatIndex", storeIndex));
        Assert.AreEqual(expectedSlot,
            Call<int>("StoreMixerBeatSlot", storeIndex));
        Assert.AreEqual(storeIndex,
            Call<int>("StoreMixerBeatStoreIndex", expectedSlot));
        Assert.IsTrue(Call<bool>("StoreMixerBeatVisibleInCatalog", storeIndex));

        var clip = Call<AudioClip>("LoadStoreMixerBeatClip", storeIndex);
        Assert.IsNotNull(clip);
        Assert.That(clip.length, Is.EqualTo(15f).Within(.02f));

        Assert.IsTrue(Call<bool>("RegisterPurchasedStoreMixerBeatLoaded",
            storeIndex));
        var file = Call<MusicFileData>("FindMusicFile",
            $"store_mixer_beat_{expectedSlot + 1:00}");
        Assert.IsNotNull(file);
        Assert.AreEqual(MusicFileType.Beat, file.type);
        Assert.AreEqual(80f, file.bpm);
        Assert.AreEqual("Eb major", file.key);
        CollectionAssert.Contains(file.tags, "jazz-hiphop");
        CollectionAssert.Contains(file.tags, "boom-bap");
        CollectionAssert.Contains(file.tags, instrumentTag);
        Assert.That(file.musicDNA.Get("jazz_hiphop"), Is.EqualTo(90f));
        Assert.That(file.musicDNA.Get("boom_bap"), Is.EqualTo(78f));
        Assert.That(file.musicDNA.Get("swing"), Is.EqualTo(82f));
        Assert.That(file.musicDNA.Get(instrumentDna), Is.EqualTo(88f));
        Assert.IsTrue(file.genes.Exists(gene => string.Equals(gene.geneId,
            "jazz_hiphop", StringComparison.OrdinalIgnoreCase)));
    }
}
