using NUnit.Framework;

public sealed class DissWeaknessAnalyzerTests
{
    [Test]
    public void CatalogContainsExactlyThreeOpponentsAndNineWeaknesses()
    {
        Assert.AreEqual(3, DissWeaknessCatalog.ProfileCount);
        var total = 0;
        for (var profileIndex = 0;
             profileIndex < DissWeaknessCatalog.ProfileCount; profileIndex++)
        {
            var profile = DissWeaknessCatalog.GetProfile(profileIndex);
            Assert.AreEqual(3, profile.weaknesses.Length, profile.id);
            total += profile.weaknesses.Length;
            for (var weaknessIndex = 0;
                 weaknessIndex < profile.weaknesses.Length; weaknessIndex++)
            {
                var weakness = profile.weaknesses[weaknessIndex];
                Assert.IsNotEmpty(weakness.id);
                Assert.IsNotEmpty(weakness.dirtCN);
                Assert.IsNotEmpty(weakness.dirtEN);
                Assert.IsNotEmpty(weakness.semanticMeaningCN);
                Assert.IsNotEmpty(weakness.semanticMeaningEN);
                Assert.Greater(weakness.coreKeywordsCN.Length, 0);
                Assert.Greater(weakness.coreKeywordsEN.Length, 0);
                Assert.Greater(weakness.attackKeywordsCN.Length, 0);
                Assert.Greater(weakness.attackKeywordsEN.Length, 0);
            }
        }
        Assert.AreEqual(9, total);
    }

    [TestCase(0, "rusty_fake_chain", "脖子上的黄金怎么一股塑料味")]
    [TestCase(0, "rusty_fake_street", "你不是来自街头，你只是路过")]
    [TestCase(0, "rusty_sellout", "你的原则多少钱一条")]
    [TestCase(1, "vanta_fake_freestyle", "别人即兴靠脑子，你即兴靠屏幕")]
    [TestCase(1, "vanta_stolen_flow", "你唯一原创的部分就是你的艺名")]
    [TestCase(1, "vanta_bought_fame", "榜单不是爬上去的，是你买上去的")]
    [TestCase(2, "static_afraid_face", "摘了面罩你还剩下什么")]
    [TestCase(2, "static_fake_tough", "你的胆子跟滤镜一起关了")]
    [TestCase(2, "static_fake_mystery", "天天说没人找得到你，外卖小哥第一个不同意")]
    public void ChineseSemanticExamplesHitTheirIntendedWeakness(
        int profileIndex, string weaknessId, string line)
    {
        AssertHit(profileIndex, weaknessId, line);
    }

    [TestCase(0, "rusty_fake_chain", "Plastic on your neck and you call it gold")]
    [TestCase(0, "rusty_fake_street", "You claim the block, but the block don't claim you")]
    [TestCase(0, "rusty_sellout", "Your principles disappear when the sponsor pays")]
    [TestCase(1, "vanta_fake_freestyle", "Your freestyle comes with a script")]
    [TestCase(1, "vanta_stolen_flow", "Every flow you got sounds borrowed")]
    [TestCase(1, "vanta_bought_fame", "Half your fans are bots")]
    [TestCase(2, "static_afraid_face", "Take off the mask, what you got left")]
    [TestCase(2, "static_fake_tough", "Gangster online, silent in person")]
    [TestCase(2, "static_fake_mystery", "Nobody can find you? Your delivery guy can")]
    public void EnglishSemanticExamplesHitTheSameLanguageIndependentConcept(
        int profileIndex, string weaknessId, string line)
    {
        AssertHit(profileIndex, weaknessId, line);
    }

    [Test]
    public void EveryCuratedHitAndMissExampleObeysItsContract()
    {
        for (var profileIndex = 0;
             profileIndex < DissWeaknessCatalog.ProfileCount; profileIndex++)
        {
            var profile = DissWeaknessCatalog.GetProfile(profileIndex);
            for (var weaknessIndex = 0;
                 weaknessIndex < profile.weaknesses.Length; weaknessIndex++)
            {
                var weakness = profile.weaknesses[weaknessIndex];
                AssertExamples(profile, weakness, weakness.exampleHitsCN, true);
                AssertExamples(profile, weakness, weakness.exampleHitsEN, true);
                AssertExamples(profile, weakness, weakness.exampleMissesCN, false);
                AssertExamples(profile, weakness, weakness.exampleMissesEN, false);
            }
        }
    }

    [Test]
    public void CoreTopicWithoutAttackDoesNotHit()
    {
        var profile = DissWeaknessCatalog.GetProfile(0);
        var analysis = DissWeaknessAnalyzer.AnalyzeLine(
            "你的金链很好看", profile);
        Assert.IsFalse(analysis.hit);
        Assert.Less(analysis.semanticScore, .5f);
    }

    [Test]
    public void GenericAttackWithoutWeaknessAnchorDoesNotHit()
    {
        var profile = DissWeaknessCatalog.GetProfile(0);
        var analysis = DissWeaknessAnalyzer.AnalyzeLine(
            "你就是个假的", profile);
        Assert.IsFalse(analysis.hit);
    }

    [Test]
    public void CreativeDeliveryDriverPunchlineHitsWithoutCoreKeyword()
    {
        var profile = DissWeaknessCatalog.GetProfile(2);
        var analysis = DissWeaknessAnalyzer.AnalyzeLine(
            "外卖都能送到你家", profile);
        Assert.IsTrue(analysis.hit);
        Assert.AreEqual("static_fake_mystery", analysis.matchedWeaknessId);
        Assert.IsTrue(analysis.creativeBonus);
    }

    [Test]
    public void MixedChineseAndEnglishStillMapsToOneConceptId()
    {
        var profile = DissWeaknessCatalog.GetProfile(1);
        var analysis = DissWeaknessAnalyzer.AnalyzeLine(
            "你的 Flow 全是 copied 来的", profile);
        Assert.IsTrue(analysis.hit);
        Assert.AreEqual("vanta_stolen_flow", analysis.matchedWeaknessId);
    }

    [Test]
    public void VerseCanHitAllThreeOpponentWeaknessesOnce()
    {
        var analysis = DissWeaknessAnalyzer.Analyze(
            "你那金链就是批发市场的假货\n" +
            "街头根本不认识你这个传奇\n" +
            "嘴上不接广告转头直播卖货", 0);
        Assert.AreEqual(3, analysis.HitCount);
        Assert.IsTrue(analysis.WeaknessHit("rusty_fake_chain"));
        Assert.IsTrue(analysis.WeaknessHit("rusty_fake_street"));
        Assert.IsTrue(analysis.WeaknessHit("rusty_sellout"));
    }

    [Test]
    public void RepeatNormalizationIgnoresCaseSpacingAndPunctuation()
    {
        var first = DissWeaknessAnalyzer.NormalizeForRepeatComparison(
            "Plastic on your neck, and you call it GOLD!");
        var repeated = DissWeaknessAnalyzer.NormalizeForRepeatComparison(
            "  plastic ON your neck——and you call it gold。 ");
        Assert.AreEqual(first, repeated);
    }

    [Test]
    public void RepeatNormalizationKeepsDifferentWordsDistinct()
    {
        var first = DissWeaknessAnalyzer.NormalizeForRepeatComparison(
            "你的金链是塑料");
        var different = DissWeaknessAnalyzer.NormalizeForRepeatComparison(
            "你的金链是玻璃");
        Assert.AreNotEqual(first, different);
    }

    private static void AssertHit(int profileIndex, string weaknessId,
        string line)
    {
        var profile = DissWeaknessCatalog.GetProfile(profileIndex);
        var analysis = DissWeaknessAnalyzer.AnalyzeLine(line, profile);
        Assert.IsTrue(analysis.hit, line + " should hit");
        Assert.AreEqual(weaknessId, analysis.matchedWeaknessId, line);
        Assert.GreaterOrEqual(analysis.semanticScore, .66f);
    }

    private static void AssertExamples(DissOpponentWeaknessProfile profile,
        DissWeakness weakness, string[] examples, bool expectedHit)
    {
        for (var index = 0; index < examples.Length; index++)
        {
            var analysis = DissWeaknessAnalyzer.AnalyzeLine(
                examples[index], profile);
            Assert.AreEqual(expectedHit, analysis.hit,
                weakness.id + ": " + examples[index]);
            if (expectedHit)
                Assert.AreEqual(weakness.id, analysis.matchedWeaknessId,
                    examples[index]);
        }
    }
}
