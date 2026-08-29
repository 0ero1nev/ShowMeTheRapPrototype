using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

public sealed class AlbumCoverGeneratorTests
{
    private static AlbumCoverContext Song(float chaos = 10, string genre = "boom_bap") => new AlbumCoverContext
    {
        songId = "cover-test", title = "STILL ALIVE", genre = genre, lyrics = "Still alive in the underground city",
        bpm = 92, key = "Dm", energy = 55, chaos = chaos, beatScore = 73, vocalScore = 65,
        taskTheme = "Still Alive", taskRelease = true
    };

    [Test]
    public void CatalogAssetsAndPresetsAreAvailable()
    {
        var catalog = AlbumCoverService.LoadCatalog();
        AlbumCoverGenerator.ValidateCatalog(catalog);
        Assert.AreEqual(8, catalog.compositions.Count);
        foreach (var asset in catalog.assets)
        {
            var source = Resources.Load<Texture2D>(asset.resource);
            Assert.IsNotNull(source, asset.id);
            Assert.IsTrue(source.isReadable, asset.id);
            Assert.LessOrEqual(asset.x + asset.width, source.width, asset.id);
            Assert.LessOrEqual(asset.y + asset.height, source.height, asset.id);
        }
    }

    [Test]
    public void RecipesAreDeterministicAndDoNotConsumeGameRandom()
    {
        var catalog = AlbumCoverService.LoadCatalog();
        var state = UnityEngine.Random.state;
        var one = AlbumCoverGenerator.GenerateAlbumCoverConfig(Song(), catalog, 1729);
        var two = AlbumCoverGenerator.GenerateAlbumCoverConfig(Song(), catalog, 1729);
        Assert.AreEqual(JsonUtility.ToJson(one), JsonUtility.ToJson(two));
        Assert.AreEqual(JsonUtility.ToJson(state), JsonUtility.ToJson(UnityEngine.Random.state));
        Assert.AreNotEqual(JsonUtility.ToJson(one), JsonUtility.ToJson(
            AlbumCoverGenerator.GenerateAlbumCoverConfig(Song(), catalog, 1730)));
        Assert.AreEqual(JsonUtility.ToJson(one), JsonUtility.ToJson(JsonUtility.FromJson<AlbumCoverData>(JsonUtility.ToJson(one))));
    }

    [Test]
    public void TagsUseSongDataAndOnlyTheChosenTaskRoute()
    {
        var catalog = AlbumCoverService.LoadCatalog();
        var context = Song(33, "Hyperpop"); context.lyrics = "孤独一个人在电脑前"; context.bpm = 180;
        var tags = AlbumCoverGenerator.CalculateVisualTags(context, catalog);
        Assert.AreEqual("hyperpop", tags.genre); Assert.AreEqual("lonely", tags.mood);
        Assert.Contains("fast", tags.values); Assert.Contains("computer", tags.values);
        context = Song(); context.genre = ""; context.lyrics = ""; context.taskTheme = "hyperpop";
        context.taskRelease = false;
        Assert.AreEqual("boom_bap", AlbumCoverGenerator.CalculateVisualTags(context, catalog).genre);
        context.taskRelease = true;
        Assert.AreEqual("hyperpop", AlbumCoverGenerator.CalculateVisualTags(context, catalog).genre);
        context.chaos = float.NaN; Assert.AreEqual(0, AlbumCoverGenerator.CalculateChaos(context));
    }

    [Test]
    public void ChaosGatesMemePoolAndRaisesElementCount()
    {
        var catalog = AlbumCoverService.LoadCatalog();
        var levels = new[] { 0, 39, 40, 50, 60, 70, 80, 90, 100 };
        var chances = new[] { 0f, 0f, .05f, .15f, .30f, .50f, .75f, 1f, 1f };
        for (var i = 0; i < levels.Length; i++)
            Assert.AreEqual(chances[i], AlbumCoverGenerator.ChaosBand(levels[i], catalog).memeChance);
        for (var seed = 1; seed <= 100; seed++)
        {
            var clean = AlbumCoverGenerator.GenerateAlbumCoverConfig(Song(10), catalog, seed);
            var corrupt = AlbumCoverGenerator.GenerateAlbumCoverConfig(Song(95), catalog, seed);
            Assert.IsFalse(clean.layers.Any(l => l.category == "meme"));
            Assert.LessOrEqual(clean.layers.Count(l => l.category == "object"), 2);
            Assert.That(corrupt.layers.Count(l => l.category == "meme"), Is.InRange(5, 10));
            Assert.Greater(corrupt.layers.Count, clean.layers.Count);
            Assert.IsTrue(corrupt.effects.Any(e => e.id == "glitch"));
        }
    }

    [Test]
    public void ParentsAreInheritedAsIndependentSnapshots()
    {
        var catalog = AlbumCoverService.LoadCatalog();
        var a = AlbumCoverGenerator.GenerateAlbumCoverConfig(Song(), catalog, 5);
        var b = AlbumCoverGenerator.GenerateAlbumCoverConfig(Song(85, "hyperpop"), catalog, 25);
        catalog.inheritanceChance = 1;
        var child = AlbumCoverGenerator.GenerateAlbumCoverConfig(Song(55), catalog, 67, new[] { a, b });
        foreach (var category in new[] { "background", "subject", "texture" })
            Assert.Contains(child.layers.First(l => l.category == category).assetId,
                new[] { a.layers.First(l => l.category == category).assetId, b.layers.First(l => l.category == category).assetId });
        var snapshot = JsonUtility.ToJson(child);
        a.layers.Clear(); b.layers.Clear();
        Assert.AreEqual(snapshot, JsonUtility.ToJson(child));
        Assert.IsNotEmpty(child.inheritedFrom);
    }

    [Test]
    public void SingleParentKeepsVisualIdentityAndAllowsNewDetails()
    {
        var catalog = AlbumCoverService.LoadCatalog();
        var parent = AlbumCoverGenerator.GenerateAlbumCoverConfig(Song(), catalog, 541);
        var source = parent.layers.First(l => l.category == "subject");
        var snapshot = JsonUtility.ToJson(parent);
        var context = Song(65, "hyperpop"); context.title = "REMIX.wav";
        // The optional texture/background probability must not disable the anchor.
        foreach (var chance in new[] { 0f, .8f, 1f })
        {
            catalog.inheritanceChance = chance;
            for (var seed = 1; seed <= 50; seed++)
            {
                var child = AlbumCoverGenerator.GenerateAlbumCoverConfig(context, catalog, seed, new[] { parent });
                var subject = child.layers.First(l => l.category == "subject");
                Assert.AreEqual(source.assetId, subject.assetId);
                Assert.AreEqual(parent.palette, child.palette);
                Assert.AreEqual(parent.composition, child.composition);
                Assert.AreEqual(source.flip, subject.flip);
                Assert.That(Mathf.Abs(subject.x - source.x), Is.LessThan(.1f));
                Assert.That(Mathf.Abs(subject.y - source.y), Is.LessThan(.1f));
                Assert.That(subject.width / source.width, Is.InRange(.9f, 1.1f));
                Assert.That(subject.height / source.height, Is.InRange(.9f, 1.1f));
                Assert.AreNotSame(source, subject);
                Assert.Contains("541", child.inheritedFrom);
                Assert.AreEqual("REMIX.wav", child.title);
                Assert.AreEqual(65, child.tags.chaos);
                Assert.IsTrue(child.effects.Any(e => e.id == "glitch"));
                Assert.IsFalse(parent.layers.Select(l => JsonUtility.ToJson(l))
                    .SequenceEqual(child.layers.Select(l => JsonUtility.ToJson(l))));
                Assert.AreEqual(JsonUtility.ToJson(child), JsonUtility.ToJson(
                    AlbumCoverGenerator.GenerateAlbumCoverConfig(context, catalog, seed, new[] { parent })));
            }
        }
        Assert.AreEqual(snapshot, JsonUtility.ToJson(parent));
    }

    [Test]
    public void BothParentsContributeToRemix()
    {
        var catalog = AlbumCoverService.LoadCatalog();
        var a = AlbumCoverGenerator.GenerateAlbumCoverConfig(Song(), catalog, 5);
        var b = AlbumCoverGenerator.GenerateAlbumCoverConfig(Song(35, "emo"), catalog, 25);
        a.layers.First(l => l.category == "subject").assetId = catalog.assets.First(x => x.category == "subject").id;
        b.layers.First(l => l.category == "subject").assetId = catalog.assets.Last(x => x.category == "subject").id;
        for (var seed = 1; seed <= 100; seed++)
        {
            var child = AlbumCoverGenerator.GenerateAlbumCoverConfig(Song(55), catalog, seed, new[] { a, b });
            var subject = child.layers.First(l => l.category == "subject");
            var anchor = subject.assetId == a.layers.First(l => l.category == "subject").assetId ? a : b;
            var other = anchor == a ? b : a;
            Assert.AreEqual(anchor.layers.First(l => l.category == "subject").assetId, subject.assetId);
            Assert.AreEqual(anchor.palette, child.palette);
            Assert.AreEqual(anchor.composition, child.composition);
            Assert.AreEqual(other.layers.First(l => l.category == "background").assetId,
                child.layers.First(l => l.category == "background").assetId);
            CollectionAssert.AreEquivalent(new[] { "5", "25" }, child.inheritedFrom);
        }
    }

    [Test]
    public void IncompleteParentsDoNotBreakGeneration()
    {
        var catalog = AlbumCoverService.LoadCatalog();
        var corrupt = new AlbumCoverData { layers = new List<AlbumCoverLayer>
        {
            null, new AlbumCoverLayer { category = "subject", assetId = "missing-asset" },
            new AlbumCoverLayer { category = "background", assetId = catalog.assets.First(a => a.category == "subject").id }
        } };
        var parents = new[] { null, new AlbumCoverData(), new AlbumCoverData { layers = null },
            new AlbumCoverData { version = 999 }, corrupt };
        var child = AlbumCoverGenerator.GenerateAlbumCoverConfig(Song(), catalog, 17, parents);
        Assert.IsEmpty(child.inheritedFrom);
        foreach (var layer in child.layers.Where(l => l.category != "text"))
            Assert.IsTrue(catalog.assets.Any(a => a.id == layer.assetId && a.category == layer.category));
        var valid = AlbumCoverGenerator.GenerateAlbumCoverConfig(Song(), catalog, 42);
        child = AlbumCoverGenerator.GenerateAlbumCoverConfig(Song(), catalog, 17, parents.Concat(new[] { valid }));
        CollectionAssert.AreEqual(new[] { "42" }, child.inheritedFrom);
    }

    [Test]
    public void MissingAncestorCoversArePreparedWithoutChangingSavedRecipes()
    {
        var grandparent = new MusicFileData { id = "cover-grandparent", type = MusicFileType.FullMix };
        var parent = new MusicFileData { id = "cover-parent", type = MusicFileType.FullMix,
            parentIds = new List<string> { grandparent.id } };
        var child = new MusicFileData { id = "cover-child", type = MusicFileType.FullMix,
            parentIds = new List<string> { parent.id, parent.id, "deleted-parent" } };
        var files = new[] { grandparent, parent, child }.ToDictionary(f => f.id);
        Func<string, MusicFileData> resolve = id => files.TryGetValue(id, out var f) ? f : null;
        using (var service = new AlbumCoverService(AlbumCoverService.LoadCatalog()))
        {
            Assert.IsTrue(service.PrepareWithAncestors(child, resolve, (f, publish) => Song(), false));
            Assert.IsNotNull(grandparent.albumCover);
            Assert.Contains(grandparent.albumCover.seed.ToString(), parent.albumCover.inheritedFrom);
            CollectionAssert.AreEqual(new[] { parent.albumCover.seed.ToString() }, child.albumCover.inheritedFrom);
            var snapshot = JsonUtility.ToJson(child.albumCover);
            files.Clear();
            Assert.IsFalse(service.PrepareWithAncestors(child, resolve, (f, publish) => Song(95), false));
            Assert.AreEqual(snapshot, JsonUtility.ToJson(child.albumCover));
            child.albumCover.published = true;
            snapshot = JsonUtility.ToJson(child.albumCover);
            Assert.IsFalse(service.PrepareWithAncestors(child, resolve, (f, publish) => Song(95), true));
            Assert.AreEqual(snapshot, JsonUtility.ToJson(child.albumCover));
        }
    }

    [Test]
    public void CyclicAndMissingAncestorsDoNotBreakPreparation()
    {
        var a = new MusicFileData { id = "cycle-a", type = MusicFileType.FullMix,
            parentIds = new List<string> { "cycle-a", "cycle-b", "missing", null } };
        var b = new MusicFileData { id = "cycle-b", type = MusicFileType.FullMix,
            parentIds = new List<string> { "cycle-a" } };
        using (var service = new AlbumCoverService(AlbumCoverService.LoadCatalog()))
        {
            Assert.IsTrue(service.PrepareWithAncestors(a, id => id == a.id ? a : id == b.id ? b : null,
                (f, publish) => Song(), false));
            Assert.IsNotNull(b.albumCover);
            Assert.IsEmpty(b.albumCover.inheritedFrom);
            CollectionAssert.AreEqual(new[] { b.albumCover.seed.ToString() }, a.albumCover.inheritedFrom);
        }
    }

    [Test]
    public void LegacySavesUpgradeAndPublishedRecipesDoNotChange()
    {
        var file = JsonUtility.FromJson<MusicFileData>("{\"id\":\"legacy-master\",\"displayName\":\"old.wav\",\"type\":6}");
        using (var service = new AlbumCoverService(AlbumCoverService.LoadCatalog()))
        {
            Assert.IsTrue(service.Prepare(file, Song(), null, false));
            file.albumCover = new AlbumCoverData(); // Unity's inline hot-reload representation of null.
            Assert.IsTrue(service.Prepare(file, Song(), null, false));
            Assert.AreEqual(AlbumCoverGenerator.StableSeed(file.id), file.albumCover.seed);
            Assert.IsTrue(service.Prepare(file, Song(), null, true));
            var snapshot = JsonUtility.ToJson(file.albumCover);
            Assert.IsFalse(service.Prepare(file, Song(99, "hyperpop"), null, true));
            Assert.AreEqual(snapshot, JsonUtility.ToJson(file.albumCover));
            var roundTrip = JsonUtility.FromJson<MusicFileData>(JsonUtility.ToJson(file));
            Assert.AreEqual(snapshot, JsonUtility.ToJson(roundTrip.albumCover));
            file.albumCover.pngFile = "";
            Assert.IsTrue(service.Prepare(file, Song(99), null, false));
            Assert.AreEqual(snapshot, JsonUtility.ToJson(file.albumCover));
        }
    }

    [Test]
    public void CoverPathsCannotEscapeTheLibrary()
    {
        foreach (var invalid in new[] { "../outside.png", "/tmp/outside.png", "..\\outside.png", "bad.jpg" })
            Assert.Throws<InvalidDataException>(() => AlbumCoverService.PngPath("/tmp/test-covers", new AlbumCoverData { pngFile = invalid }));
    }

    [Test]
    public void PngRoundTripAndMissingPngRegenerationKeepIdenticalPixels()
    {
        var directory = Path.Combine(Path.GetTempPath(), "rapordie-cover-test-" + Guid.NewGuid().ToString("N"));
        var file = new MusicFileData { id = "round-trip", type = MusicFileType.FullMix };
        Color32[] expected;
        try
        {
            using (var service = new AlbumCoverService(AlbumCoverService.LoadCatalog()))
            {
                service.Prepare(file, Song(83, "hyperpop"), null, true);
                var texture = service.Get(file.albumCover, directory, true);
                Assert.AreEqual(512, texture.width); Assert.AreEqual(512, texture.height);
                expected = texture.GetPixels32();
                Assert.Greater(expected.Distinct().Count(), 100);
                Assert.AreSame(texture, service.Get(file.albumCover, directory, true));
            }
            using (var service = new AlbumCoverService(AlbumCoverService.LoadCatalog()))
                CollectionAssert.AreEqual(expected, service.Get(file.albumCover, directory, true).GetPixels32());
            File.Delete(AlbumCoverService.PngPath(directory, file.albumCover));
            using (var service = new AlbumCoverService(AlbumCoverService.LoadCatalog()))
                CollectionAssert.AreEqual(expected, service.Get(file.albumCover, directory, true).GetPixels32());
            File.WriteAllBytes(AlbumCoverService.PngPath(directory, file.albumCover), new byte[] { 0, 1, 2 });
            using (var service = new AlbumCoverService(AlbumCoverService.LoadCatalog()))
                CollectionAssert.AreEqual(expected, service.Get(file.albumCover, directory, true).GetPixels32());
        }
        finally { if (Directory.Exists(directory)) Directory.Delete(directory, true); }
    }

    [Test]
    public void GameBridgeSharesOneRecipeAcrossLibraryAndRelease()
    {
        const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
        var host = new GameObject("Isolated album cover integration test");
        host.SetActive(false);
        var demo = host.AddComponent<ShowMeTheRapDemo>();
        try
        {
            typeof(ShowMeTheRapDemo).GetField("suppressCareerSaveForTitleReload", flags).SetValue(demo, true);
            var library = (List<MusicFileData>)typeof(ShowMeTheRapDemo).GetField("firstChapterMusicLibrary", flags).GetValue(demo);
            var file = new MusicFileData { id = "cover-bridge-test", type = MusicFileType.FullMix,
                displayName = "BRIDGE_TEST.wav", bpm = 92, energy = 55, chaos = 10 };
            var parent = new MusicFileData { id = "cover-bridge-parent", type = MusicFileType.FullMix,
                displayName = "PARENT.wav", bpm = 92, energy = 55, chaos = 10 };
            file.parentIds.Add(parent.id);
            library.Add(parent);
            library.Add(file);
            var ensure = typeof(ShowMeTheRapDemo).GetMethod("EnsureMusicFileAlbumCover", flags);
            Assert.IsTrue((bool)ensure.Invoke(demo, new object[] { file, false }));
            var preview = file.albumCover;
            Assert.IsNotNull(parent.albumCover);
            Assert.Contains(parent.albumCover.seed.ToString(), preview.inheritedFrom);
            Assert.IsTrue((bool)ensure.Invoke(demo, new object[] { file, false }));
            Assert.AreSame(preview, file.albumCover);
            Assert.IsTrue((bool)ensure.Invoke(demo, new object[] { file, true }));
            var published = file.albumCover;
            Assert.IsTrue(published.published);
            Assert.AreEqual(preview.seed, published.seed);
            Assert.IsTrue((bool)ensure.Invoke(demo, new object[] { file, false }));
            Assert.AreSame(published, file.albumCover);
        }
        finally
        {
            typeof(ShowMeTheRapDemo).GetMethod("DisposeAlbumCovers", flags).Invoke(demo, null);
            UnityEngine.Object.DestroyImmediate(host);
        }
    }

    [Test]
    public void RendererRestoresCallerRenderTarget()
    {
        var catalog = AlbumCoverService.LoadCatalog();
        var previous = RenderTexture.active;
        var sentinel = RenderTexture.GetTemporary(16, 16, 0);
        var recipe = AlbumCoverGenerator.GenerateAlbumCoverConfig(Song(), catalog, 93);
        recipe.layers[0].assetId = "missing-test-asset";
        try
        {
            RenderTexture.active = sentinel;
            using (var renderer = new AlbumCoverRenderer(catalog))
                Assert.Throws<InvalidOperationException>(() => renderer.RenderAlbumCover(recipe));
            Assert.AreSame(sentinel, RenderTexture.active);
        }
        finally { RenderTexture.active = previous; RenderTexture.ReleaseTemporary(sentinel); }
    }

    [MenuItem("Tools/Show Me The Rap/Tests/Album Covers")]
    public static void RunChecks()
    {
        var suite = new AlbumCoverGeneratorTests();
        suite.CatalogAssetsAndPresetsAreAvailable(); suite.RecipesAreDeterministicAndDoNotConsumeGameRandom();
        suite.TagsUseSongDataAndOnlyTheChosenTaskRoute(); suite.ChaosGatesMemePoolAndRaisesElementCount();
        suite.ParentsAreInheritedAsIndependentSnapshots(); suite.LegacySavesUpgradeAndPublishedRecipesDoNotChange();
        suite.SingleParentKeepsVisualIdentityAndAllowsNewDetails(); suite.BothParentsContributeToRemix();
        suite.IncompleteParentsDoNotBreakGeneration(); suite.MissingAncestorCoversArePreparedWithoutChangingSavedRecipes();
        suite.CyclicAndMissingAncestorsDoNotBreakPreparation();
        suite.CoverPathsCannotEscapeTheLibrary(); suite.PngRoundTripAndMissingPngRegenerationKeepIdenticalPixels();
        suite.RendererRestoresCallerRenderTarget();
        suite.GameBridgeSharesOneRecipeAcrossLibraryAndRelease();
        Debug.Log("[ALBUM COVER TESTS] 15 checks passed.");
    }

    [MenuItem("Tools/Show Me The Rap/Album Covers/Export QA Examples")]
    public static void ExportExamples()
    {
        var catalog = AlbumCoverService.LoadCatalog();
        var directory = Path.GetFullPath("QA/evidence/album-covers"); Directory.CreateDirectory(directory);
        var chaos = new[] { 10, 25, 45, 65, 82, 97 };
        var genres = new[] { "boom_bap", "emo", "old_school", "hyperpop", "hyperpop", "hyperpop" };
        using (var renderer = new AlbumCoverRenderer(catalog))
        for (var i = 0; i < chaos.Length; i++)
        {
            var context = Song(chaos[i], genres[i]);
            if (genres[i] == "emo") { context.title = "LONELY"; context.lyrics = "alone on an empty road"; context.taskRelease = false; }
            var recipe = AlbumCoverGenerator.GenerateAlbumCoverConfig(context, catalog, 541 + i * 137);
            var texture = renderer.RenderAlbumCover(recipe);
            try
            {
                var name = i + "_" + genres[i] + "_chaos_" + chaos[i];
                File.WriteAllBytes(Path.Combine(directory, name + ".png"), texture.EncodeToPNG());
                File.WriteAllText(Path.Combine(directory, name + ".json"), JsonUtility.ToJson(recipe, true));
            }
            finally { UnityEngine.Object.DestroyImmediate(texture); }
        }
        Debug.Log("[ALBUM COVER QA] Exported six deterministic PNG examples to " + directory);
    }

    [MenuItem("Tools/Show Me The Rap/Album Covers/Export Inheritance Examples")]
    public static void ExportInheritanceExamples()
    {
        var catalog = AlbumCoverService.LoadCatalog();
        var a = AlbumCoverGenerator.GenerateAlbumCoverConfig(Song(10), catalog, 541);
        var b = AlbumCoverGenerator.GenerateAlbumCoverConfig(Song(25, "emo"), catalog, 678);
        var context = Song(45); context.title = "REMIX";
        var recipes = new[] { a, b,
            AlbumCoverGenerator.GenerateAlbumCoverConfig(context, catalog, 1201, new[] { a }),
            AlbumCoverGenerator.GenerateAlbumCoverConfig(context, catalog, 1251, new[] { b }),
            AlbumCoverGenerator.GenerateAlbumCoverConfig(context, catalog, 1301, new[] { a, b }),
            AlbumCoverGenerator.GenerateAlbumCoverConfig(context, catalog, 1351, new[] { a, b }) };
        var names = new[] { "parent-a", "parent-b", "remix-a", "remix-b", "remix-ab-1", "remix-ab-2" };
        var directory = Path.GetFullPath("QA/evidence/album-covers/inheritance");
        Directory.CreateDirectory(directory);
        using (var renderer = new AlbumCoverRenderer(catalog))
        for (var i = 0; i < recipes.Length; i++)
        {
            var texture = renderer.RenderAlbumCover(recipes[i]);
            try
            {
                File.WriteAllBytes(Path.Combine(directory, names[i] + ".png"), texture.EncodeToPNG());
                File.WriteAllText(Path.Combine(directory, names[i] + ".json"), JsonUtility.ToJson(recipes[i], true));
            }
            finally { UnityEngine.Object.DestroyImmediate(texture); }
        }
        Debug.Log("[ALBUM COVER QA] Exported parent/remix comparisons to " + directory);
    }
}
