using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

public sealed class AlteredExclusiveSfxTests
{
    private const BindingFlags Private = BindingFlags.Instance |
                                         BindingFlags.NonPublic;

    [Test]
    public void CatalogHasNineLockedNonStoreSoundsInExpectedRarities()
    {
        Assert.AreEqual(9, AlteredExclusiveSfxCatalog.All.Count);
        Assert.AreEqual(3, AlteredExclusiveSfxCatalog.All.Count(item =>
            item.rarity == SfxRarity.Common));
        Assert.AreEqual(3, AlteredExclusiveSfxCatalog.All.Count(item =>
            item.rarity == SfxRarity.Uncommon));
        Assert.AreEqual(3, AlteredExclusiveSfxCatalog.All.Count(item =>
            item.rarity == SfxRarity.Rare));
        Assert.IsTrue(AlteredExclusiveSfxCatalog.All.All(item =>
            item.source == SfxSource.AlteredDiscovery));
        Assert.IsFalse(AlteredExclusiveSfxCatalog.StoreItems.Any());
    }

    [TestCase(0, 0f)]
    [TestCase(1, .10f)]
    [TestCase(2, .20f)]
    [TestCase(3, .35f)]
    [TestCase(4, .50f)]
    public void DiscoveryChanceMatchesCapturedDose(int dose, float chance)
    {
        Assert.AreEqual(chance,
            AlteredExclusiveSfxCatalog.DiscoveryChance(dose), .0001f);
    }

    [Test]
    public void DiscoveryStopsWhenEverySoundIsOwned()
    {
        SfxDefinition found;
        Assert.IsFalse(AlteredExclusiveSfxCatalog.TryDiscover(4,
            "all-owned", AlteredExclusiveSfxCatalog.All.Select(item => item.id)
                .ToList(), null, out found));
        Assert.IsNull(found);
    }

    [Test]
    public void MatchingRenderedAnomalyIsPreferredAndNeverDuplicated()
    {
        var song = new MusicFileData
        {
            psychedelicFxEvents = new List<PsychedelicFxEvent>
            {
                new PsychedelicFxEvent { effect = "REVERSE FRAGMENT" }
            }
        };
        var priority = AlteredExclusiveSfxCatalog.PriorityIdsForSong(song);
        CollectionAssert.AreEquivalent(new[]
        {
            AlteredExclusiveSfxCatalog.ReverseBreathId,
            AlteredExclusiveSfxCatalog.GhostVoiceId
        }, priority);

        SfxDefinition found = null;
        for (var seed = 0; seed < 10000 && found == null; seed++)
        {
            SfxDefinition candidate;
            if (AlteredExclusiveSfxCatalog.TryDiscover(4,
                    "priority-" + seed, new List<string>(), priority,
                    out candidate)) found = candidate;
        }
        Assert.NotNull(found);
        CollectionAssert.Contains(priority, found.id);

        var owned = new List<string> { found.id };
        SfxDefinition second = null;
        for (var seed = 0; seed < 10000 && second == null; seed++)
        {
            SfxDefinition candidate;
            if (AlteredExclusiveSfxCatalog.TryDiscover(4,
                    "no-repeat-" + seed, owned, priority,
                    out candidate)) second = candidate;
        }
        Assert.NotNull(second);
        Assert.AreNotEqual(found.id, second.id);
    }

    [Test]
    public void UnlockRegistersAnOrdinaryOwnedSamplerSfxAndPersistsId()
    {
        var host = new GameObject("Altered exclusive SFX test");
        host.SetActive(false);
        var demo = host.AddComponent<ShowMeTheRapDemo>();
        Set(demo, "suppressCareerSaveForTitleReload", true);

        Assert.IsTrue(Call<bool>(demo, "UnlockAlteredExclusiveSfx",
            AlteredExclusiveSfxCatalog.WrongRoomId));
        Assert.IsFalse(Call<bool>(demo, "UnlockAlteredExclusiveSfx",
            AlteredExclusiveSfxCatalog.WrongRoomId));
        var library = Get<List<MusicFileData>>(demo,
            "firstChapterMusicLibrary");
        var file = library.Single(item =>
            item.id == AlteredExclusiveSfxCatalog.WrongRoomId);
        Assert.AreEqual(MusicFileType.SFX, file.type);
        Assert.AreEqual(SfxSource.AlteredDiscovery, file.sfxSource);
        Assert.IsNotNull(file.clip);

        var save = Call<object>(demo, "BuildCareerSaveData", false);
        var json = JsonUtility.ToJson(save);
        StringAssert.Contains(AlteredExclusiveSfxCatalog.WrongRoomId, json);
        Get<List<string>>(demo, "unlockedAlteredExclusiveSfxIds").Clear();
        library.Remove(file);
        var restored = JsonUtility.FromJson(json, save.GetType());
        Call<object>(demo, "ApplyCareerSaveData", restored);
        CollectionAssert.Contains(Get<List<string>>(demo,
                "unlockedAlteredExclusiveSfxIds"),
            AlteredExclusiveSfxCatalog.WrongRoomId);
        Assert.IsTrue(library.Any(item =>
            item.id == AlteredExclusiveSfxCatalog.WrongRoomId));
        Object.DestroyImmediate(host);
    }

    [Test]
    public void EveryExclusiveDefinitionLoadsAnAudibleClip()
    {
        foreach (var definition in AlteredExclusiveSfxCatalog.All)
        {
            var clip = Resources.Load<AudioClip>(definition.resourcePath);
            Assert.NotNull(clip, definition.id);
            Assert.Greater(clip.length, .25f, definition.id);
            Assert.LessOrEqual(clip.length, 6.2f, definition.id);
        }
    }

    [Test]
    public void CompletedMasterCanNeverRollDiscoveryTwice()
    {
        var songId = "";
        for (var seed = 0; seed < 10000 && songId.Length == 0; seed++)
        {
            SfxDefinition candidate;
            var id = "one-roll-" + seed;
            if (AlteredExclusiveSfxCatalog.TryDiscover(4, id,
                    new List<string>(), null, out candidate)) songId = id;
        }
        Assert.IsNotEmpty(songId);

        var host = new GameObject("One discovery roll test");
        host.SetActive(false);
        var demo = host.AddComponent<ShowMeTheRapDemo>();
        Set(demo, "suppressCareerSaveForTitleReload", true);
        var song = new MusicFileData { id = songId, drugTaskSong = true };
        Call<object>(demo, "TryDiscoverAlteredExclusiveSfx", song, 4);
        var owned = Get<List<string>>(demo,
            "unlockedAlteredExclusiveSfxIds");
        Assert.AreEqual(1, owned.Count);
        Assert.IsTrue(song.alteredExclusiveSfxDiscoveryRolled);
        Assert.IsNotEmpty(song.alteredExclusiveSfxDiscoveredId);

        Call<object>(demo, "TryDiscoverAlteredExclusiveSfx", song, 4);
        Assert.AreEqual(1, owned.Count);
        Object.DestroyImmediate(host);
    }

    private static void Set(ShowMeTheRapDemo demo, string name, object value)
    {
        typeof(ShowMeTheRapDemo).GetField(name, Private)
            .SetValue(demo, value);
    }

    private static T Get<T>(ShowMeTheRapDemo demo, string name)
    {
        return (T)typeof(ShowMeTheRapDemo).GetField(name, Private)
            .GetValue(demo);
    }

    private static T Call<T>(ShowMeTheRapDemo demo, string name,
        params object[] args)
    {
        return (T)typeof(ShowMeTheRapDemo).GetMethod(name, Private)
            .Invoke(demo, args);
    }
}
