using NUnit.Framework;

public sealed class FreeLyricStoryPlannerTests
{
    private const string TimeStory = "时间在这流淌，方向模糊\n" +
        "墙上的钟停了，我却还在{blank}\n" +
        "他们说错过的东西不会{blank}";

    [TestCase("时间", "time")]
    [TestCase("时光", "time")]
    [TestCase("孤独", "emotion")]
    [TestCase("失恋", "relationship")]
    [TestCase("梦想", "dream")]
    [TestCase("家", "place")]
    [TestCase("城市", "city_night")]
    [TestCase("你好", "greeting")]
    [TestCase("hello", "greeting")]
    [TestCase("一碗热汤", "generic")]
    [TestCase("time", "time")]
    [TestCase("me and you", "relationship")]
    [TestCase("monkey", "generic")]
    [TestCase("homework", "generic")]
    public void ThemeSelectsAWholeFourLinePlan(string theme, string kind)
    {
        for (var variant = 0; variant < 2; variant++)
        {
            var plan = FreeLyricStoryPlanner.Build(theme, variant);
            Assert.AreEqual(kind, plan.kind);
            Assert.That(plan.openingChinese, Does.Contain(theme));
            Assert.That(plan.openingEnglish, Does.Contain(theme));
            for (var line = 1; line < 3; line++)
            {
                Assert.IsNotEmpty(plan.Starter(line, false));
                Assert.IsNotEmpty(plan.Starter(line, true));
                Assert.That(plan.Preview(line, false), Does.Contain("______"));
                Assert.That(plan.Preview(line, true), Does.Contain("______"));
                Assert.That(plan.Starter(line, false), Does.Not.Contain("上一句"));
                Assert.That(plan.Starter(line, false), Does.Not.Contain("下一句"));
            }
            foreach (var english in new[] { false, true })
            {
                Assert.IsEmpty(plan.Starter(3, english));
                Assert.IsEmpty(plan.Suffix(3, english));
                Assert.That(plan.Preview(3, english), Does.Not.Contain("______"));
                Assert.That(plan.Preview(3, english), Does.Not.Contain("{blank}"));
            }
        }
    }

    [TestCase("你好吗", "generic")]
    [TestCase("开心", "generic")]
    [TestCase("梦想家", "dream")]
    [TestCase("爱情", "relationship")]
    [TestCase("夜晚", "city_night")]
    [TestCase("回家", "place")]
    [TestCase("害怕", "emotion")]
    public void ChineseSingleCharactersDoNotHijackLongerThemes(
        string theme, string expectedKind)
    {
        Assert.AreEqual(expectedKind,
            FreeLyricStoryPlanner.Build(theme, 0).kind);
    }

    [Test]
    public void GreetingFallbackIsAConversationNotABreakup()
    {
        for (var variant = 0; variant < 2; variant++)
        {
            var plan = FreeLyricStoryPlanner.Build("你好", variant);
            Assert.AreEqual("greeting", plan.kind);
            Assert.That(plan.Opening(false), Does.Contain("你好"));
            Assert.That(plan.Opening(false), Does.Not.Contain("少了一双鞋"));
            Assert.That(plan.Preview(1, false), Does.Not.Contain("收进箱子"));
        }
    }

    [Test]
    public void UserWritesTheCompleteEndingWithoutTemplateText()
    {
        var fallback = FreeLyricStoryPlanner.Build("时间", 0);
        Assert.IsTrue(FreeLyricStoryPlanner.TryParse(TimeStory, fallback, false, out var plan));
        Assert.AreEqual("时间在这流淌，方向模糊", plan.Compose(0, "时间", false));
        Assert.AreEqual("墙上的钟停了，我却还在等你", plan.Compose(1, "等你", false));
        Assert.AreEqual("他们说错过的东西不会回来", plan.Compose(2, "回来", false));
        Assert.AreEqual("天亮之前，我想再见你一次", plan.Compose(3, "天亮之前，我想再见你一次", false));
        Assert.AreEqual("我把时钟留在昨天", plan.Compose(3, "我把时钟留在昨天", false));
        Assert.AreNotSame(fallback, plan);
        Assert.AreNotSame(fallback.startersChinese, plan.startersChinese);
    }

    [Test]
    public void EnglishMiddleBlankHasCorrectSpacing()
    {
        var raw = "Time slipped away while I watched the window\n" +
                  "Before daylight I want to {blank} one more time\n" +
                  "They say what we miss will never {blank}";
        Assert.IsTrue(FreeLyricStoryPlanner.TryParse(raw,
            FreeLyricStoryPlanner.Build("time", 0), true, out var plan));
        Assert.AreEqual("Before daylight I want to see you one more time",
            plan.Compose(1, " see you ", true));
    }

    [Test]
    public void EnglishPunctuationAfterTheBlankDoesNotGainASpace()
    {
        var raw = "Time slipped away while I watched the window\n" +
                  "The clock stopped but I am still {blank}.\n" +
                  "They say what we miss will never {blank}.";
        Assert.IsTrue(FreeLyricStoryPlanner.TryParse(raw,
            FreeLyricStoryPlanner.Build("time", 0), true, out var plan));
        Assert.AreEqual("The clock stopped but I am still waiting.", plan.Compose(1, "waiting", true));
    }

    [Test]
    public void CompleteEnglishLinesBecomeDeterministicPlayerBlanks()
    {
        var raw = "Your little horsey sketch slid out from beneath the till\n" +
                  "I held it up and watched you hide a nervous smile.\n" +
                  "I almost asked what it meant before you turned away.";
        Assert.IsTrue(FreeLyricStoryPlanner.TryParse(raw,
            FreeLyricStoryPlanner.Build("horsey", 0), true, out var plan));
        Assert.AreEqual("Your little horsey sketch slid out from beneath the till",
            plan.Opening(true));
        Assert.AreEqual("I held it up and watched you hide a nervous grin.",
            plan.Compose(1, "grin", true));
        Assert.AreEqual("I almost asked what it meant before you turned back.",
            plan.Compose(2, "back", true));
    }

    [Test]
    public void SmallModelLabelsAndOneExtraLineAreSafelyNormalized()
    {
        var raw = "The first line:\n" +
                  "Horsey crossed the yard while I waited beside the gate.\n" +
                  "The second line:\n" +
                  "You waved me closer and tried to hide your smile.\n" +
                  "The third line:\n" +
                  "I stepped through the mud and finally understood the joke.\n" +
                  "You ran back home before I could answer.";
        Assert.IsTrue(FreeLyricStoryPlanner.TryParse(raw,
            FreeLyricStoryPlanner.Build("horsey", 0), true, out var plan));
        Assert.AreEqual("You waved me closer and tried to hide your laugh.",
            plan.Compose(1, "laugh", true));
        Assert.AreEqual("I stepped through the mud and finally understood the answer.",
            plan.Compose(2, "answer", true));
    }

    [Test]
    public void CompleteEnglishStoryStillRequiresThemeAndBoundedOutput()
    {
        var noTheme = "I crossed the yard while waiting beside the gate.\n" +
                      "You waved me closer and tried to hide your smile.\n" +
                      "I stepped through the mud and understood the joke.";
        Assert.IsFalse(FreeLyricStoryPlanner.TryParse(noTheme,
            FreeLyricStoryPlanner.Build("horsey", 0), true, out _));
        Assert.IsFalse(FreeLyricStoryPlanner.TryParse(noTheme +
            "\nI turned around.\nYou called me back.",
            FreeLyricStoryPlanner.Build("horsey", 0), true, out _));
    }

    [Test]
    public void EnglishContinuationUsesFixedOpeningAndDropsModelEcho()
    {
        var fallback = FreeLyricStoryPlanner.Build("horsey", 0);
        var raw = fallback.Opening(true) + "\n" +
                  "I asked what you meant and watched you hide a smile.\n" +
                  "The room went quiet while you searched for an answer.\n" +
                  "You looked away before I could ask again.";
        Assert.IsTrue(FreeLyricStoryPlanner.TryParseEnglishContinuation(raw,
            fallback, out var plan));
        Assert.AreEqual(fallback.Opening(true), plan.Opening(true));
        Assert.AreEqual("I asked what you meant and watched you hide a laugh.",
            plan.Compose(1, "laugh", true));
        Assert.AreEqual("The room went quiet while you searched for a reason.",
            plan.Compose(2, "reason", true));
    }

    [Test]
    public void EnglishContinuationAlsoAcceptsModelThatDoesNotEchoOpening()
    {
        var fallback = FreeLyricStoryPlanner.Build("horsey", 0);
        var raw = "I asked what you meant and watched you hide a smile.\n" +
                  "The room went quiet while you searched for an answer.\n" +
                  "You looked away before I could ask again.";
        Assert.IsTrue(FreeLyricStoryPlanner.TryParseEnglishContinuation(raw,
            fallback, out var plan));
        Assert.AreEqual(fallback.Opening(true), plan.Opening(true));
    }

    [Test]
    public void MeAndYouFallbacksKeepTheRelationshipSceneAndAllowNaturalFills()
    {
        var first = FreeLyricStoryPlanner.Build("me and you", 0);
        var second = FreeLyricStoryPlanner.Build("me and you", 1);
        Assert.AreNotEqual(first.Opening(true), second.Opening(true));
        foreach (var plan in new[] { first, second })
        {
            if (plan.Opening(true).StartsWith("You said"))
            {
                Assert.AreEqual("You said 'me and you' by the door, then left your keys", plan.Opening(true));
                Assert.AreEqual("I kept your number, but I never call", plan.Compose(1, "call", true));
                Assert.AreEqual("I tell my friends I'm fine, then stare at the wall", plan.Compose(2, "the wall", true));
            }
            else
            {
                Assert.AreEqual("Our old photo says 'me and you'; I leave it by the bed", plan.Opening(true));
                Assert.AreEqual("I leave your side untouched and try to sleep", plan.Compose(1, "sleep", true));
                Assert.AreEqual("I boxed up all your clothes, but there's one thing I keep", plan.Compose(2, "keep", true));
            }
        }
    }

    [TestCase("The recording light comes on; I leave the first line with me and you",
        "I kept your number but I never {blank}")]
    [TestCase("Your message still says me and you on my phone",
        "Dust falls from the speaker wall; I shape the next bar into {blank}")]
    [TestCase("Your message still says me and you on my phone",
        "I shape this verse into another {blank}")]
    [TestCase("Your message still says me and you on my phone",
        "I turn my breathing into {blank}")]
    public void EnglishWritingProcessFillerRejectsTheEntirePlan(string opening, string middle)
    {
        var fallback = FreeLyricStoryPlanner.Build("me and you", 0);
        var original = fallback.Opening(true);
        Assert.IsFalse(FreeLyricStoryPlanner.TryParse(opening + "\n" + middle +
            "\nI tell my friends I'm fine then stare at {blank}", fallback, true, out var plan));
        Assert.IsNull(plan);
        Assert.AreEqual(original, fallback.Opening(true));
    }

    [Test]
    public void OrdinaryMusicScenesAndConversationalEnglishAreStillAccepted()
    {
        var raw = "The recording light catches me and you laughing through the glass\n" +
            "You turn the speakers down so I can {blank}\n" +
            "I nearly say I miss you but I {blank}";
        Assert.IsTrue(FreeLyricStoryPlanner.TryParse(raw,
            FreeLyricStoryPlanner.Build("me and you", 0), true, out var plan));
        Assert.AreEqual("You turn the speakers down so I can hear you", plan.Compose(1, "hear you", true));
        Assert.AreEqual("I nearly say I miss you but I don't", plan.Compose(2, "don't", true));
    }

    [Test]
    public void WritingScaffoldDetectionHandlesCaseAndWhitespaceWithoutBlockingLongerWords()
    {
        Assert.IsTrue(FreeLyricStoryPlanner.HasEnglishWritingScaffold("I shape the NEXT\tBAR into a song"));
        Assert.IsFalse(FreeLyricStoryPlanner.HasEnglishWritingScaffold("The next bartender remembers me"));
        Assert.IsFalse(FreeLyricStoryPlanner.HasEnglishWritingScaffold(null));
    }

    [TestCase(false, "天亮之前，我想再见你一次")]
    [TestCase(true, "Before daylight, I want to see you one more time.")]
    public void EndingIgnoresEvenStaleTemplateStartersAndSuffixes(bool english, string ending)
    {
        var plan = FreeLyricStoryPlanner.Build("时间", 0);
        (english ? plan.startersEnglish : plan.startersChinese)[3] = "old starter";
        (english ? plan.suffixesEnglish : plan.suffixesChinese)[3] = "old suffix";
        Assert.AreEqual(ending, plan.Compose(3, "  " + ending + "  ", english));
        Assert.IsEmpty(plan.Starter(3, english));
        Assert.IsEmpty(plan.Suffix(3, english));
        Assert.That(plan.Preview(3, english), Does.Not.Contain("______"));
    }

    [Test]
    public void AiCannotSupplyAFourthLineTemplate()
    {
        Assert.IsFalse(FreeLyricStoryPlanner.TryParse(TimeStory + "\n天亮之前，我想再{blank}一次",
            FreeLyricStoryPlanner.Build("时间", 0), false, out var plan));
        Assert.IsNull(plan);
    }

    [Test]
    public void PromptReservesTheCompleteEndingForThePlayer()
    {
        var plan = FreeLyricStoryPlanner.Build("时间", 0);
        Assert.That(FreeLyricStoryPlanner.BuildPrompt(plan, false), Does.Contain("只输出前三行"));
        Assert.That(FreeLyricStoryPlanner.BuildPrompt(plan, false), Does.Contain("第四句由玩家自由写完整一句"));
        Assert.That(FreeLyricStoryPlanner.BuildPrompt(plan, true), Does.Contain("next THREE"));
        Assert.That(FreeLyricStoryPlanner.BuildPrompt(plan, true), Does.Contain("player writes line 4 as a COMPLETE sentence"));
        Assert.That(FreeLyricStoryPlanner.BuildPrompt(plan, true), Does.Contain(plan.Opening(true)));
        Assert.That(FreeLyricStoryPlanner.BuildPrompt(plan, true), Does.Contain("fixed opening"));
    }

    [Test]
    public void ChangingFilledWordsCannotRegenerateLaterStarters()
    {
        var plan = FreeLyricStoryPlanner.Build("时间", 0);
        var third = plan.Preview(2, false);
        var fourth = plan.Preview(3, false);
        plan.Compose(1, "等你", false);
        plan.Compose(1, "诗歌", false);
        Assert.AreEqual(third, plan.Preview(2, false));
        Assert.AreEqual(fourth, plan.Preview(3, false));
        Assert.That(third, Does.Not.Contain("诗歌"));
    }

    [TestCase(0)]
    [TestCase(int.MinValue)]
    [TestCase(int.MaxValue)]
    public void FixedSaltIsStableAndSafe(int salt)
    {
        var first = FreeLyricStoryPlanner.Build("时间", salt);
        var second = FreeLyricStoryPlanner.Build("时间", salt);
        Assert.AreEqual(first.openingChinese, second.openingChinese);
        CollectionAssert.AreEqual(first.startersChinese, second.startersChinese);
    }

    [TestCase("只有第一句时间\n没有后面两句")]
    [TestCase("时间走过窗边\n墙上的钟停了{blank}\n他们说不会回来")]
    [TestCase("时间走过窗边\n墙上的钟{blank}却{blank}\n他们说不会{blank}")]
    [TestCase("时间走过窗边\n上一句停在诗歌，我要{blank}\n他们说不会{blank}")]
    [TestCase("雨水敲打玻璃\n墙上的钟停了{blank}\n他们说不会{blank}")]
    [TestCase("时间走过窗边\n墙上的钟停了{blank}\n墙上的钟停了{blank}")]
    [TestCase("01 时间走过窗边\n墙上的钟停了{blank}\n他们说不会{blank}")]
    public void InvalidAiOutputIsRejectedAsAWhole(string raw)
    {
        var fallback = FreeLyricStoryPlanner.Build("时间", 0);
        var original = fallback.Preview(2, false);
        Assert.IsFalse(FreeLyricStoryPlanner.TryParse(raw, fallback, false, out var parsed));
        Assert.IsNull(parsed);
        Assert.AreEqual(original, fallback.Preview(2, false));
    }

    [Test]
    public void BlankCannotBecomeAnEmptyCompletedLine()
    {
        var plan = FreeLyricStoryPlanner.Build("时间", 0);
        Assert.AreEqual("", plan.Compose(1, "  ", false));
        Assert.AreEqual("", plan.Compose(3, null, true));
    }
}
