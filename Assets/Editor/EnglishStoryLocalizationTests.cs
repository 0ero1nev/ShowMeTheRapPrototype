using System.Linq;
using NUnit.Framework;

public sealed class EnglishStoryLocalizationTests
{
    [TestCase("boss", "老板 // UNDERGO", "BOSS // UNDERGO")]
    [TestCase("moon", "DJ 老麦", "DJ MIKE")]
    [TestCase("blockfm", "街区电台", "BLOCK FM")]
    [TestCase("vanta", "黑墨", "VANTA")]
    [TestCase("listener", "@凌晨两点在线", "@OnlineAt2AM")]
    [TestCase("unknown", "陌生号码", "UNKNOWN")]
    [TestCase("feya", "菲娅", "FEYA")]
    [TestCase("challenge", "热榜小子", "KID VIRAL")]
    [TestCase("emo", "@凌晨两点在线", "@OnlineAt2AM")]
    [TestCase("producer", "@808档案室", "@808ARCHIVE")]
    [TestCase("radio", "@负一层电台", "@B1MENT RADIO")]
    public void ContactNamesUseTheApprovedChineseAndEnglishNames(
        string contact, string chinese, string english)
    {
        var key = "contact." + contact + ".name";
        Assert.That(GameLocalization.Get(GameUiLanguage.Chinese, key), Is.EqualTo(chinese));
        Assert.That(GameLocalization.Get(GameUiLanguage.English, key), Is.EqualTo(english));
    }

    [Test]
    public void ChapterOneEnglishStoryLinesArePresentAndContainNoChineseFallback()
    {
        var keys = new[]
        {
            "app.header.incoming_call",
            "app.header.release_incident",
            "opening.prompt.continue",
            "opening.prompt.answer",
            "opening.prompt.studio",
            "opening.identity.title",
            "opening.identity.subtitle",
            "opening.identity.copy",
            "opening.identity.stage_name",
            "opening.identity.placeholder",
            "opening.identity.preview",
            "opening.identity.waiting",
            "opening.identity.registered",
            "opening.identity.unregistered",
            "opening.identity.action",
            "opening.identity.entered",
            "opening.boss.speech",
            "opening.stage.page.0", "opening.stage.page.1",
            "opening.stage.page.2", "opening.stage.page.3",
            "opening.stage.page.4", "opening.stage.page.5",
            "opening.stage.page.6", "opening.stage.voice",
            "opening.stage.closer", "opening.stage.clearer",
            "beat.boss.opening_guidance",
            "contact.unknown.opening.0", "contact.unknown.merge.3",
            "contact.unknown.heartbreak.opening",
            "contact.unknown.heartbreak.merge.7",
            "contact.unknown.track05.opening.0",
            "contact.unknown.track05.merge.0",
            "contact.unknown.track05.merge.1",
            "contact.unknown.track05.merge.2",
            "contact.unknown.track05.merge.3",
            "contact.unknown.track05.merge.4",
            "contact.unknown.track05.merge.5",
            "contact.unknown.track05.merge.6",
            "contact.unknown.track05.merge.7",
            "contact.unknown.track05.first_insert.0",
            "contact.unknown.track05.first_insert.1",
            "contact.unknown.track05.return.0",
            "contact.unknown.track05.return.1",
            "contact.unknown.track05.return.2",
            "contact.unknown.track05.return.3",
            "story.feya.arrival.next_day",
            "story.feya.arrival.choice.0",
            "story.feya.arrival.choice.1",
            "story.feya.arrival.response.0",
            "story.feya.arrival.response.1"
        };
        foreach (var key in keys)
        {
            var line = GameLocalization.Get(GameUiLanguage.English, key);
            Assert.That(line, Does.Not.StartWith("["), key);
            Assert.That(line.Any(character =>
                character >= 0x3400 && character <= 0x9fff), Is.False, key);
        }
    }

    [Test]
    public void OpeningFlowHasDedicatedTranslationsForEveryUiLanguage()
    {
        var keys = new[]
        {
            "app.header.incoming_call", "app.header.release_incident",
            "opening.prompt.continue", "opening.prompt.answer",
            "opening.prompt.studio", "opening.identity.title",
            "opening.identity.subtitle", "opening.identity.copy",
            "opening.identity.stage_name", "opening.identity.placeholder",
            "opening.identity.preview", "opening.identity.waiting",
            "opening.identity.registered", "opening.identity.unregistered",
            "opening.identity.action", "opening.identity.entered",
            "opening.boss.speech", "opening.stage.page.0",
            "opening.stage.page.1", "opening.stage.page.2",
            "opening.stage.page.3", "opening.stage.page.4",
            "opening.stage.page.5", "opening.stage.page.6",
            "opening.stage.voice", "opening.stage.closer",
            "opening.stage.clearer"
        };
        foreach (var key in keys)
        {
            var english = GameLocalization.Get(GameUiLanguage.English, key);
            Assert.That(english, Does.Not.StartWith("["), key);
            Assert.That(GameLocalization.Get(GameUiLanguage.Japanese, key),
                Is.Not.EqualTo(english), key + " Japanese fallback");
            Assert.That(GameLocalization.Get(GameUiLanguage.Korean, key),
                Is.Not.EqualTo(english), key + " Korean fallback");
        }
    }

    [Test]
    public void Track05EnglishReviewsMatchTheir808Outcome()
    {
        var success = GameLocalization.Get(GameUiLanguage.English,
            "contact.unknown.track05.review.0.3");
        var overused = GameLocalization.Get(GameUiLanguage.English,
            "contact.unknown.track05.review.1.0");
        var misplaced = GameLocalization.Get(GameUiLanguage.English,
            "contact.unknown.track05.review.2.3");
        Assert.That(success.ToLowerInvariant(), Does.Contain("hit"));
        Assert.That(overused.ToLowerInvariant(), Does.Contain("money"));
        Assert.That(misplaced.ToLowerInvariant(), Does.Contain("where"));
    }

    [Test]
    public void FeyaArrivalEnglishDialogueHasAllExpectedStages()
    {
        for (var index = 0; index <= 8; index++)
            AssertEnglishKey("story.feya.arrival.line." + index);
        AssertEnglishKey("story.feya.arrival.choice.0");
        AssertEnglishKey("story.feya.arrival.choice.1");
        AssertEnglishKey("story.feya.arrival.response.0");
        AssertEnglishKey("story.feya.arrival.response.1");
    }

    private static void AssertEnglishKey(string key)
    {
        var value = GameLocalization.Get(GameUiLanguage.English, key);
        Assert.That(value, Does.Not.StartWith("["), key);
        Assert.That(value.Any(character =>
            character >= 0x3400 && character <= 0x9fff), Is.False, key);
    }
}
