using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

public sealed class StudioHomeRoomTests
{
    private const BindingFlags PrivateStatic = BindingFlags.Static |
                                                BindingFlags.NonPublic;
    private GameObject host;

    [SetUp]
    public void SetUp()
    {
        host = new GameObject("Studio home room test");
        host.SetActive(false);
        host.AddComponent<ShowMeTheRapDemo>();
    }

    [TearDown]
    public void TearDown() => Object.DestroyImmediate(host);

    private static T Call<T>(string name, params object[] args) =>
        (T)typeof(ShowMeTheRapDemo).GetMethod(name, PrivateStatic)
            .Invoke(null, args);

    [TestCase(0, 1)]
    [TestCase(1, 1)]
    [TestCase(3, 1)]
    [TestCase(4, 2)]
    [TestCase(7, 3)]
    public void ShelfPagesHoldThreeCollectibles(int itemCount,
        int expectedPages)
    {
        Assert.AreEqual(expectedPages,
            Call<int>("StudioShelfPageCount", itemCount));
    }

    [TestCase(-1, 0, 0)]
    [TestCase(5, 0, 0)]
    [TestCase(4, 7, 2)]
    [TestCase(1, 7, 1)]
    public void ShelfPageIsClampedWhenCollectionChanges(int requestedPage,
        int itemCount, int expectedPage)
    {
        Assert.AreEqual(expectedPage,
            Call<int>("StudioShelfClampedPage", requestedPage, itemCount));
    }

    [TestCase(0, 0)]
    [TestCase(3, 0)]
    [TestCase(4, 1)]
    [TestCase(8, 5)]
    public void ReleaseCarouselScrollsOneAlbumAtATime(int itemCount,
        int expectedMaxOffset)
    {
        Assert.AreEqual(expectedMaxOffset,
            Call<int>("StudioReleaseShelfMaxOffset", itemCount));
    }

    [TestCase(-1, 4, 0)]
    [TestCase(3, 4, 1)]
    [TestCase(2, 7, 2)]
    public void ReleaseCarouselOffsetIsClamped(int requestedOffset,
        int itemCount, int expectedOffset)
    {
        Assert.AreEqual(expectedOffset,
            Call<int>("StudioReleaseShelfClampedOffset", requestedOffset,
                itemCount));
    }

    [Test]
    public void ReleaseShelfUsesSavedNewestFirstOrder()
    {
        var older = ReleasedMix("older");
        var newest = ReleasedMix("newest");
        var legacyMiddle = ReleasedMix("legacy-middle");
        var unreleased = new MusicFileData
        {
            id = "draft",
            type = MusicFileType.FullMix,
            hasBeenReleased = false
        };
        var library = new List<MusicFileData>
        {
            older, unreleased, legacyMiddle, newest
        };

        var result = Call<List<MusicFileData>>(
            "StudioReleasedSongsNewestFirst", library,
            new[] { "newest", "older" });

        CollectionAssert.AreEqual(
            new[] { newest, older, legacyMiddle }, result);
    }

    [Test]
    public void RoomReleaseHistoryKeepsNewestUniqueSongFirst()
    {
        var roomHost = new GameObject("Release history room");
        try
        {
            var room = roomHost.AddComponent<ModularRoomController>();
            room.RecordReleasedSong("song-a");
            room.RecordReleasedSong("song-b");
            room.RecordReleasedSong("song-a");

            CollectionAssert.AreEqual(new[] { "song-a", "song-b" },
                room.CurrentState.releasedSongIds);
        }
        finally
        {
            Object.DestroyImmediate(roomHost);
        }
    }

    private static MusicFileData ReleasedMix(string id) =>
        new MusicFileData
        {
            id = id,
            type = MusicFileType.FullMix,
            hasBeenReleased = true
        };

    [Test]
    public void ShelfCardsRemainInsideTheirBay()
    {
        var shelf = Call<Rect>("StudioReleaseShelfRect");
        for (var slot = 0; slot < 3; slot++)
        {
            var card = Call<Rect>("StudioShelfCardRect", shelf, slot);
            Assert.GreaterOrEqual(card.xMin, shelf.xMin);
            Assert.LessOrEqual(card.xMax, shelf.xMax);
            Assert.GreaterOrEqual(card.yMin, shelf.yMin);
            Assert.LessOrEqual(card.yMax, shelf.yMax);
        }
    }

    [Test]
    public void InternetReleaseShelfFitsThreeAlbumsInOneRow()
    {
        var shelf = new Rect(40f, 100f, 620f, 180f);
        var visibleSlots = (int)typeof(ShowMeTheRapDemo).GetField(
                "InternetReleaseShelfVisibleSlots", PrivateStatic)
            .GetRawConstantValue();
        Assert.AreEqual(3, visibleSlots);
        Assert.AreEqual(5,
            Call<int>("StudioReleaseShelfMaxOffsetForSlots", 8,
                visibleSlots));
        for (var slot = 0; slot < visibleSlots; slot++)
        {
            var card = Call<Rect>("StudioInternetShelfCardRectForSlots",
                shelf, slot, visibleSlots);
            Assert.GreaterOrEqual(card.xMin, shelf.xMin);
            Assert.LessOrEqual(card.xMax, shelf.xMax);
            Assert.GreaterOrEqual(card.yMin, shelf.yMin);
            Assert.LessOrEqual(card.yMax, shelf.yMax);
        }
    }

    [Test]
    public void InternetReleaseAlbumsRestOnTheLowerShelfRail()
    {
        var shelf = new Rect(40f, 100f, 620f, 180f);
        var card = Call<Rect>("StudioInternetShelfCardRectForSlots",
            shelf, 0, 3);
        var homeAligned = Call<Rect>("StudioReleaseShelfAlbumCaseRect",
            card, false);
        var internetAligned = Call<Rect>("StudioReleaseShelfAlbumCaseRect",
            card, true);

        Assert.Greater(internetAligned.y, homeAligned.y,
            "The tall internet bay must not leave the album at its top edge.");
        Assert.AreEqual(card.yMax - 21f, internetAligned.yMax, .001f);
        Assert.AreEqual(card.yMax - 4f,
            internetAligned.yMax + 3f + 14f, .001f,
            "The cover title should finish just above the lower shelf rail.");
    }

    [Test]
    public void InternetReleaseCardDoesNotStealNextPagerClick()
    {
        var shelf = new Rect(40f, 100f, 620f, 180f);
        var lastCard = Call<Rect>("StudioInternetShelfCardRectForSlots",
            shelf, 2, 3);
        var cardHitArea = Call<Rect>("StudioReleaseShelfCardHitRect",
            lastCard, true);
        var next = Call<Rect>("StudioInternetShelfOffsetButtonRect",
            shelf, false);

        Assert.IsFalse(cardHitArea.Overlaps(next),
            "The album preview target must not intercept the next arrow.");
    }

    [Test]
    public void InternetShelfPlacementAreaDoesNotReserveHeaderSpace()
    {
        var shelf = new Rect(40f, 100f, 620f, 180f);
        var album = Call<Rect>("StudioInternetShelfCardRectForSlots",
            shelf, 0, 5);
        var sound = Call<Rect>("StudioInternetCompactShelfCardRect",
            shelf, 0);

        Assert.AreEqual(shelf.y + 6f, album.y, .001f);
        Assert.AreEqual(shelf.y + 5f, sound.y, .001f);
        Assert.Less(album.y, shelf.y + 27f);
        Assert.Less(sound.y, shelf.y + 27f);
        Assert.LessOrEqual(album.yMax, shelf.yMax);
        Assert.LessOrEqual(sound.yMax, shelf.yMax);
    }

    [Test]
    public void InternetSfxCardsLeaveSymmetricGuttersForEdgeArrows()
    {
        var shelf = new Rect(20f, 40f, 460f, 150f);
        var first = Call<Rect>("StudioInternetCompactShelfCardRect",
            shelf, 0);
        var second = Call<Rect>("StudioInternetCompactShelfCardRect",
            shelf, 1);
        var third = Call<Rect>("StudioInternetCompactShelfCardRect",
            shelf, 2);
        var previous = Call<Rect>("StudioInternetShelfOffsetButtonRect",
            shelf, true);
        var next = Call<Rect>("StudioInternetShelfOffsetButtonRect",
            shelf, false);

        Assert.AreEqual(shelf.x + shelf.width * .25f, first.center.x,
            .001f);
        Assert.AreEqual(shelf.center.x, second.center.x, .001f);
        Assert.AreEqual(shelf.x + shelf.width * .75f, third.center.x,
            .001f);
        Assert.AreEqual(previous.xMin - shelf.xMin,
            shelf.xMax - next.xMax, .001f);
        Assert.Less(previous.xMax, first.xMin);
        Assert.Greater(next.xMin, third.xMax);
    }

    [Test]
    public void InternetSfxCardsUseCompactSpacing()
    {
        var shelf = new Rect(20f, 40f, 460f, 150f);
        var first = Call<Rect>("StudioCompactShelfCardRect", shelf, 0);
        var second = Call<Rect>("StudioCompactShelfCardRect", shelf, 1);
        var legacyFirst = Call<Rect>("StudioShelfCardRect", shelf, 0);
        var legacySecond = Call<Rect>("StudioShelfCardRect", shelf, 1);

        Assert.Less(second.center.x - first.center.x,
            legacySecond.center.x - legacyFirst.center.x);
        Assert.AreEqual(1f, second.xMin - first.xMax, .001f);
        Assert.LessOrEqual(second.xMax, shelf.xMax);
    }

    [Test]
    public void ShelfBaysAlignWithTheRightHandArtwork()
    {
        var releases = Call<Rect>("StudioReleaseShelfRect");
        var effects = Call<Rect>("StudioEffectShelfRect");
        var sounds = Call<Rect>("StudioSoundShelfRect");

        Assert.AreEqual(808f, releases.x);
        Assert.AreEqual(808f, effects.x);
        Assert.AreEqual(808f, sounds.x);
        Assert.AreEqual(1169f, releases.xMax);
        Assert.AreEqual(releases.width, effects.width);
        Assert.AreEqual(releases.height, effects.height);
        Assert.Less(releases.yMax, effects.yMin);
        Assert.Less(effects.yMax, sounds.yMin);
        Assert.LessOrEqual(sounds.yMax, 625f);
    }

    [TestCase(24, true)]
    [TestCase(39, true)]
    [TestCase(49, true)]
    [TestCase(57, true)]
    [TestCase(58, true)]
    [TestCase(67, true)]
    [TestCase(69, true)]
    [TestCase(71, true)]
    [TestCase(72, true)]
    [TestCase(13, false)]
    [TestCase(50, false)]
    [TestCase(68, false)]
    [TestCase(73, false)]
    public void SoundShelfContainsOnlyOneShotSfx(int storeIndex,
        bool expected)
    {
        Assert.AreEqual(expected,
            Call<bool>("StudioShelfStoreItemIsSound", storeIndex));
    }

    [TestCase(24, 0, 0)]
    [TestCase(45, 0, 4)]
    [TestCase(49, 1, 0)]
    [TestCase(60, 1, 4)]
    [TestCase(58, 2, 0)]
    [TestCase(63, 2, 4)]
    [TestCase(64, 3, 0)]
    [TestCase(69, 3, 4)]
    public void SoundShelfChoosesTheExpectedAtlasCell(int storeIndex,
        int expectedAtlas, int expectedSlot)
    {
        var arguments = new object[] { storeIndex, -1, -1 };
        Assert.IsTrue(Call<bool>("StudioSfxShelfIconAddress", arguments));
        Assert.AreEqual(expectedAtlas, arguments[1]);
        Assert.AreEqual(expectedSlot, arguments[2]);
    }

    [TestCase(0, 0f, .5f)]
    [TestCase(2, .6666667f, .5f)]
    [TestCase(3, 0f, 0f)]
    [TestCase(4, .3333333f, 0f)]
    public void SoundShelfAtlasUvMatchesTheThreeByTwoGrid(int slot,
        float expectedX, float expectedY)
    {
        var uv = Call<Rect>("StudioSfxShelfIconUv", slot);
        Assert.AreEqual(expectedX, uv.x, .0001f);
        Assert.AreEqual(expectedY, uv.y, .0001f);
        Assert.AreEqual(1f / 3f, uv.width, .0001f);
        Assert.AreEqual(.5f, uv.height, .0001f);
    }

    [Test]
    public void SoundShelfAtlasRowsShareOneVisibleCartridgeBaseline()
    {
        var source = new Rect(100f, 200f, 80f, 80f);
        var bottomPadding = new[]
        {
            new[] { 35, 87 },
            new[] { 58, 96 },
            new[] { 36, 87 },
            new[] { 54, 113 }
        };
        float? sharedBaseline = null;
        for (var atlas = 0; atlas < bottomPadding.Length; atlas++)
            for (var row = 0; row < bottomPadding[atlas].Length; row++)
            {
                var slot = row * 3;
                var drawn = Call<Rect>("StudioSfxShelfIconDrawRect",
                    source, atlas, slot);
                var visibleBottom = drawn.yMax - drawn.height *
                    (bottomPadding[atlas][row] / 512f);
                if (sharedBaseline.HasValue)
                    Assert.AreEqual(sharedBaseline.Value, visibleBottom,
                        .0001f);
                else
                    sharedBaseline = visibleBottom;
                Assert.AreEqual(source.size, drawn.size);
            }
    }

    [Test]
    public void SoundShelfAtlasCellsShareOneVisibleHorizontalCenter()
    {
        var source = new Rect(100f, 200f, 80f, 80f);
        var visibleCenters = new[]
        {
            new[] { 284f, 255.5f, 225f, 284f, 256f },
            new[] { 270.5f, 247.5f, 241.5f, 271f, 245.5f },
            new[] { 266.5f, 254.5f, 241.5f, 266.5f, 254.5f },
            new[] { 289.5f, 255.5f, 226.5f, 289.5f, 256f }
        };

        for (var atlas = 0; atlas < visibleCenters.Length; atlas++)
            for (var slot = 0; slot < visibleCenters[atlas].Length; slot++)
            {
                var drawn = Call<Rect>("StudioSfxShelfIconDrawRect",
                    source, atlas, slot);
                var visibleCenter = drawn.x + drawn.width *
                    (visibleCenters[atlas][slot] / 512f);
                Assert.AreEqual(source.center.x, visibleCenter, .0001f);
            }
    }

    [Test]
    public void SoundShelfTransparencyRemovesOutsideGrayButKeepsWhiteIcon()
    {
        var source = new Texture2D(9, 9, TextureFormat.RGBA32, false);
        var pixels = new Color32[81];
        for (var index = 0; index < pixels.Length; index++)
            pixels[index] = index % 2 == 0
                ? new Color32(253, 253, 254, 255)
                : new Color32(218, 219, 220, 255);
        for (var y = 3; y <= 5; y++)
            for (var x = 3; x <= 5; x++)
                pixels[y * 9 + x] = new Color32(18, 12, 25, 255);
        pixels[4 * 9 + 4] = new Color32(255, 255, 255, 255);
        source.SetPixels32(pixels);
        source.Apply();

        Texture2D result = null;
        try
        {
            result = Call<Texture2D>(
                "BuildTransparentSfxShelfAtlasTexture", source, "test");
            Assert.AreEqual(0f, result.GetPixel(0, 0).a);
            Assert.AreEqual(0f, result.GetPixel(1, 1).a);
            Assert.AreEqual(1f, result.GetPixel(3, 3).a);
            Assert.AreEqual(1f, result.GetPixel(4, 4).a);
        }
        finally
        {
            Object.DestroyImmediate(source);
            if (result != null && result != source)
                Object.DestroyImmediate(result);
        }
    }

    [Test]
    public void LampFlickerRemainsBoundedAndActuallyVaries()
    {
        var lowest = 1f;
        var highest = 0f;
        for (var sample = 0; sample < 1000; sample++)
        {
            var intensity = Call<float>("StudioHomeLampIntensity",
                sample / 50f, 0f);
            Assert.That(intensity, Is.InRange(0f, 1f));
            lowest = Mathf.Min(lowest, intensity);
            highest = Mathf.Max(highest, intensity);
        }

        Assert.That(lowest, Is.GreaterThanOrEqualTo(.85f));
        Assert.That(highest, Is.LessThanOrEqualTo(1f));
        Assert.Greater(highest - lowest, .1f,
            "The light should breathe gently instead of staying static.");
    }

    [Test]
    public void CatHeadUsesExactSourcePixelRect()
    {
        var source = Call<Rect>("StudioHomeCatHeadSourcePixelRect");
        Assert.AreEqual(new Rect(68f, 628f, 108f, 108f), source);
    }

    [Test]
    public void CatHeadMapsThroughRenderedBackgroundRect()
    {
        var source = new Rect(68f, 628f, 108f, 108f);
        var rendered = new Rect(20f, 30f, 1180f, 760f);
        var mapped = Call<Rect>("StudioSourcePixelRectToRenderedRect",
            source, 1563f, 1006f, rendered);

        Assert.AreEqual(rendered.x + source.x * rendered.width / 1563f,
            mapped.x, .001f);
        Assert.AreEqual(rendered.y + source.y * rendered.height / 1006f,
            mapped.y, .001f);
        Assert.AreEqual(source.width * rendered.width / 1563f,
            mapped.width, .001f);
        Assert.AreEqual(source.height * rendered.height / 1006f,
            mapped.height, .001f);
    }

    [Test]
    public void AspectFitRenderedRectIncludesLetterboxOffset()
    {
        var rendered = Call<Rect>("StudioTextureRenderedRect",
            new Rect(0f, 0f, 200f, 200f), 100f, 50f,
            ScaleMode.ScaleToFit);

        Assert.AreEqual(new Rect(0f, 50f, 200f, 100f), rendered);
    }

    [Test]
    public void RuntimeLampControllerUsesSlowRequestedIntensityRange()
    {
        for (var sample = 0; sample < 800; sample++)
        {
            var intensity = RoomAnimationController.EvaluateLampIntensity(
                sample / 40f, 1.73f);
            Assert.That(intensity, Is.InRange(.85f, 1f));
        }
    }
}
