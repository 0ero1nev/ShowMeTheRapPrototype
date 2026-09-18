using NUnit.Framework;

public sealed class SongReactionGeneratorTests
{
    [Test]
    public void PreviewProducesRequestedTenToTwentyMessagesWithSeventyThirtyMix()
    {
        var profile = SongReactionGenerator.Generate(new SongTags
        {
            sad = 80,
            weird = 70,
            experimental = 90,
            mainstream = 20,
            dark = 50,
            technical = 76
        }, 17, 4172, true);

        Assert.AreEqual(17, profile.previewChat.Count);
        var noise = 0;
        for (var i = 0; i < profile.previewChat.Count; i++)
            if (profile.previewChat[i].isNoise) noise++;
        Assert.AreEqual(5, noise);
        Assert.Greater(profile.WeightFor(ViewerType.UndergroundListener),
            profile.WeightFor(ViewerType.Normie));
    }

    [Test]
    public void GeneratorClampsMessageCountToPlayableRange()
    {
        var tags = new SongTags { mainstream = 70 };
        Assert.AreEqual(10,
            SongReactionGenerator.Generate(tags, 2, 1, true).previewChat.Count);
        Assert.AreEqual(20,
            SongReactionGenerator.Generate(tags, 99, 1, true).previewChat.Count);
    }

    [Test]
    public void VeryWeirdNonMainstreamSongStartsArgumentAndKeepsBreakoutUpside()
    {
        var profile = SongReactionGenerator.Generate(new SongTags
        {
            weird = 92,
            experimental = 90,
            mainstream = 18,
            dark = 75,
            meme = 62,
            technical = 68
        }, 14, 27, true);

        Assert.AreEqual(SongPreviewEventType.ChatArgument,
            profile.specialEvent);
        Assert.AreEqual("divided", profile.chatMood);
        Assert.AreEqual(80, profile.initialViewers);
        Assert.Greater(profile.breakoutMultiplier, 1.5f);
        Assert.AreEqual("this is garbage", profile.previewChat[0].text);
        Assert.AreEqual("you don't understand art",
            profile.previewChat[1].text);
    }

    [Test]
    public void BroadSongGetsLargePositiveOpeningAudienceButSlowerBreakoutCeiling()
    {
        var profile = SongReactionGenerator.Generate(new SongTags
        {
            mainstream = 82,
            weird = 18,
            experimental = 25,
            meme = 42,
            aggressive = 35,
            technical = 70
        }, 12, 72, true);

        Assert.AreEqual(300, profile.initialViewers);
        Assert.AreEqual("positive", profile.chatMood);
        Assert.That(profile.growthMultiplier, Is.GreaterThan(1f));
        Assert.AreEqual(1f, profile.breakoutMultiplier);
    }

    [Test]
    public void DnaAdapterCachesHiddenSongTagsOnTheFinalMaster()
    {
        var song = new MusicFileData
        {
            type = MusicFileType.FullMix,
            darkness = 80,
            aggression = 62,
            weirdness = 76,
            chaos = 72,
            mixQuality = 88,
            musicDNA = new MusicDNA(),
            mixDNA = new MusicDNA()
        };
        song.musicDNA.Set("emotion", 90);
        song.musicDNA.Set("experimental", 84);
        song.musicDNA.Set("sound_design", 92);
        song.mixDNA.SetDelta("rawness", 20);

        var tags = SongReactionGenerator.TagsFromSong(song);

        Assert.That(tags.dark, Is.EqualTo(80));
        Assert.That(tags.experimental, Is.GreaterThanOrEqualTo(84));
        Assert.That(tags.technical, Is.GreaterThanOrEqualTo(92));
        Assert.That(song.songTags.weird, Is.EqualTo(tags.weird));
        Assert.That(tags.mainstream, Is.InRange(0, 100));
    }

    [Test]
    public void SameSongSeedProducesStablePreviewWithoutFixedSingleReview()
    {
        var tags = new SongTags
        {
            sad = 65,
            dark = 72,
            weird = 54,
            mainstream = 38,
            experimental = 74,
            technical = 80
        };
        var first = SongReactionGenerator.Generate(tags, 15, 992, true);
        var second = SongReactionGenerator.Generate(tags, 15, 992, true);

        for (var i = 0; i < first.previewChat.Count; i++)
        {
            Assert.AreEqual(first.previewChat[i].author,
                second.previewChat[i].author);
            Assert.AreEqual(first.previewChat[i].text,
                second.previewChat[i].text);
        }
    }
}
