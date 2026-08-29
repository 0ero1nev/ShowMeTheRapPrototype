using System.Linq;
using NUnit.Framework;

public sealed class FreestyleBarAnalyzerTests
{
    [Test]
    public void RoundContainsTwoEasyOneMediumOneWeirdWithoutDuplicates()
    {
        var words = FreestyleWordCatalog.BuildRound(20260815);

        Assert.That(words.Count, Is.EqualTo(4));
        Assert.That(words.Select(word => word.id).Distinct().Count(),
            Is.EqualTo(4));
        Assert.That(words.Count(word =>
            word.difficulty == FreestyleWordDifficulty.Easy), Is.EqualTo(2));
        Assert.That(words.Count(word =>
            word.difficulty == FreestyleWordDifficulty.Medium), Is.EqualTo(1));
        Assert.That(words.Count(word =>
            word.difficulty == FreestyleWordDifficulty.Weird), Is.EqualTo(1));
    }

    [Test]
    public void PromptDisplayUsesOnlyTheSelectedLanguage()
    {
        var word = Word("mirror");

        Assert.That(word.DisplayText(true), Is.EqualTo("MIRROR"));
        Assert.That(word.DisplayText(false), Is.EqualTo("镜子"));
        Assert.That(word.DisplayText(true), Does.Not.Contain(word.wordCN));
    }

    [TestCase("street", "i walk at street")]
    [TestCase("city", "this city is empty")]
    public void ValidScreenshotBarsUseSuccessAnimation(string wordId,
        string line)
    {
        var analysis = FreestyleBarAnalyzer.Analyze(Word(wordId), line);

        Assert.That(analysis.wordPresent, Is.True);
        Assert.That(analysis.meaningfulUse, Is.True);
        Assert.That(FreestyleFeedbackPolicy.IsSuccessfulHit(analysis),
            Is.True);
        Assert.That(FreestyleFeedbackPolicy.SelectHostReaction(
            analysis, false), Is.EqualTo(FreestyleHostReaction.GoodHit));
    }

    [Test]
    public void CoherentWeirdSentenceIsMeaningfulEvenWhenUnrealistic()
    {
        var word = Word("microwave");
        var result = FreestyleBarAnalyzer.Analyze(word,
            "我的微波炉昨晚告诉我别相信政府");

        Assert.That(result.wordPresent, Is.True);
        Assert.That(result.meaningfulUse, Is.True);
        Assert.That(result.gibberish, Is.False);
    }

    [Test]
    public void ComparisonEarnsCreativeWordplay()
    {
        var word = Word("microwave");
        var result = FreestyleBarAnalyzer.Analyze(word,
            "他们的热度三分钟，跟微波炉一样");

        Assert.That(result.meaningfulUse, Is.True);
        Assert.That(result.creativeUse, Is.True);
        Assert.That(result.wordplayScore, Is.GreaterThanOrEqualTo(15f));
        Assert.That(result.feedbackType, Is.EqualTo("FIRE_BAR"));
    }

    [Test]
    public void RepeatingOnlyTheWordDoesNotCountAsAHit()
    {
        var word = Word("cactus");
        var result = FreestyleBarAnalyzer.Analyze(word,
            "仙人掌仙人掌仙人掌");

        Assert.That(result.wordPresent, Is.True);
        Assert.That(result.meaningfulUse, Is.False);
        Assert.That(result.repetitiveSpam, Is.True);
        Assert.That(result.feedbackType, Is.EqualTo("REPETITIVE_SPAM"));
    }

    [Test]
    public void MixedGarbageTokensDoNotCountAsAHit()
    {
        var word = Word("microwave");
        var result = FreestyleBarAnalyzer.Analyze(word,
            "微波炉55abc天下");

        Assert.That(result.wordPresent, Is.True);
        Assert.That(result.meaningfulUse, Is.False);
        Assert.That(result.gibberish, Is.True);
        Assert.That(result.feedbackType, Is.EqualTo("NO_BAR"));
    }

    [Test]
    public void MissingTargetStillAllowsBarButAwardsNoWordUse()
    {
        var word = Word("mirror");
        var result = FreestyleBarAnalyzer.Analyze(word,
            "我站在窗边看着城市慢慢醒来");

        Assert.That(result.wordPresent, Is.False);
        Assert.That(result.meaningfulUse, Is.False);
        Assert.That(result.wordUseScore, Is.Zero);
        Assert.That(result.feedbackType, Is.EqualTo("WORD_MISSED"));
    }

    [Test]
    public void EnglishPluralAliasIsAccepted()
    {
        var word = Word("mirror");
        var result = FreestyleBarAnalyzer.Analyze(word,
            "These mirrors keep showing the fear I hide");

        Assert.That(result.wordPresent, Is.True);
        Assert.That(result.meaningfulUse, Is.True);
    }

    [Test]
    public void ShortCoherentChineseStreetBarCountsAsAValidHit()
    {
        var word = Word("street");
        var result = FreestyleBarAnalyzer.Analyze(word,
            "街头是我的展览");

        Assert.That(result.wordPresent, Is.True);
        Assert.That(result.meaningfulUse, Is.True);
        Assert.That(result.feedbackType, Is.EqualTo("WORD_HIT"));
    }

    [Test]
    public void ReplacementPreservesDifficultyAndDoesNotRepeat()
    {
        var current = Word("microwave");
        var used = FreestyleWordCatalog.CreateDefault()
            .Where(word => word.id != "cactus" &&
                           word.difficulty == FreestyleWordDifficulty.Weird)
            .Select(word => word.id)
            .ToList();
        used.Add(current.id);

        var replacement = FreestyleWordCatalog.ReplacementFor(current, used,
            42);

        Assert.That(replacement.id, Is.EqualTo("cactus"));
        Assert.That(replacement.difficulty,
            Is.EqualTo(FreestyleWordDifficulty.Weird));
    }

    private static FreestyleWord Word(string id)
    {
        return FreestyleWordCatalog.CreateDefault().Single(word =>
            word.id == id);
    }
}
