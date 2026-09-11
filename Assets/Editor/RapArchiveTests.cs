using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

public sealed class RapArchiveTests
{
    private const BindingFlags Private = BindingFlags.Instance |
                                         BindingFlags.Static |
                                         BindingFlags.NonPublic;
    private GameObject host;
    private ShowMeTheRapDemo demo;

    [SetUp]
    public void SetUp()
    {
        host = new GameObject("rap archive test");
        host.SetActive(false);
        demo = host.AddComponent<ShowMeTheRapDemo>();
        Set("suppressCareerSaveForTitleReload", true);
        Set("uiLanguageIndex", 0);
    }

    [TearDown]
    public void TearDown() => Object.DestroyImmediate(host);

    [Test]
    public void FirstVersionContainsOnlyFourFlatStyleEntries()
    {
        Assert.AreEqual(4, StyleArchiveCatalog.Entries.Count);
        CollectionAssert.AreEqual(new[]
        {
            "boom_bap", "jazz_hiphop", "trap", "emo_rap"
        }, new[]
        {
            StyleArchiveCatalog.Entries[0].id,
            StyleArchiveCatalog.Entries[1].id,
            StyleArchiveCatalog.Entries[2].id,
            StyleArchiveCatalog.Entries[3].id
        });
    }

    [Test]
    public void EveryEntryCarriesLocalizedCopyAndAnIndependentImage()
    {
        foreach (var entry in StyleArchiveCatalog.Entries)
        {
            Assert.That(entry.displayNameCN, Is.Not.Empty);
            Assert.That(entry.displayNameEN, Is.Not.Empty);
            Assert.That(entry.descriptionCN, Is.Not.Empty);
            Assert.That(entry.descriptionEN, Is.Not.Empty);
            Assert.That(entry.originCN, Is.Not.Empty);
            Assert.That(entry.originEN, Is.Not.Empty);
            Assert.That(entry.image, Does.StartWith("UI/RapArchive/"));
            Assert.AreEqual(entry.id, entry.unlockId);
        }
    }

    [Test]
    public void UnlockIsIdBasedMonotonicAndDoesNotAcceptUnknownStyles()
    {
        Assert.IsFalse(demo.UnlockStyle("not_a_style"));
        Assert.AreEqual(0, Call<int>("StyleArchiveUnlockedCount"));

        Assert.IsTrue(demo.UnlockStyle("trap"));
        Assert.AreEqual(1, Call<int>("StyleArchiveUnlockedCount"));
        Assert.IsFalse(demo.UnlockStyle("trap"));
        Assert.AreEqual(1, Call<int>("StyleArchiveUnlockedCount"));

        var unlocked = Get<bool[]>("styleArchiveUnlocked");
        Assert.IsTrue(unlocked[2]);
        Assert.IsFalse(unlocked[0]);
        Assert.IsFalse(unlocked[1]);
        Assert.IsFalse(unlocked[3]);
    }

    [Test]
    public void ArchiveSelectionFallsBackToFirstDiscoveredStyle()
    {
        demo.UnlockStyle("jazz_hiphop");
        Set("selectedStyleArchiveIndex", 3);
        Call<object>("OpenRapArchive");
        Assert.AreEqual(1, Get<int>("selectedStyleArchiveIndex"));
        Assert.IsTrue(Get<bool>("rapArchiveOpen"));

        Call<object>("CloseRapArchive");
        Assert.IsFalse(Get<bool>("phoneOpen"));
    }

    [Test]
    public void StudioLauncherSitsDirectlyBelowTheStore()
    {
        var store = CallStatic<Rect>("StudioStoreLauncherRect");
        var archive = CallStatic<Rect>("StudioRapArchiveLauncherRect");
        Assert.AreEqual(store.x, archive.x);
        Assert.Greater(archive.y, store.yMax);
    }

    [Test]
    public void StudioLauncherUsesDedicatedArchiveArtwork()
    {
        Assert.That(Resources.Load<Texture2D>("UI/RapArchiveLauncher"),
            Is.Not.Null);
    }

    [Test]
    public void StudioTasksUnlockTheRequestedArchiveStyles()
    {
        Call<object>("UnlockStylesForStudioTask", 0);
        CollectionAssert.AreEqual(new[] { true, true, false, false },
            Get<bool[]>("styleArchiveUnlocked"));

        Call<object>("UnlockStylesForStudioTask", 2);
        CollectionAssert.AreEqual(new[] { true, true, true, false },
            Get<bool[]>("styleArchiveUnlocked"));

        Call<object>("UnlockStylesForStudioTask", 3);
        CollectionAssert.AreEqual(new[] { true, true, true, true },
            Get<bool[]>("styleArchiveUnlocked"));
    }

    private void Set(string field, object value) =>
        typeof(ShowMeTheRapDemo).GetField(field, Private)
            .SetValue(demo, value);

    private T Get<T>(string field) => (T)typeof(ShowMeTheRapDemo)
        .GetField(field, Private).GetValue(demo);

    private T Call<T>(string method, params object[] args)
    {
        var result = typeof(ShowMeTheRapDemo).GetMethod(method, Private)
            .Invoke(demo, args);
        return result == null ? default : (T)result;
    }

    private static T CallStatic<T>(string method)
    {
        return (T)typeof(ShowMeTheRapDemo).GetMethod(method, Private)
            .Invoke(null, null);
    }
}
