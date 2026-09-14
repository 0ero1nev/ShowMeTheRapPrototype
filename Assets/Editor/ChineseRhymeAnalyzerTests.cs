using NUnit.Framework;

public sealed class ChineseRhymeAnalyzerTests
{
    private ChineseRhymeAnalyzer analyzer;

    [SetUp]
    public void SetUp()
    {
        analyzer = ChineseRhymeAnalyzer.CreateDefault();
    }

    [TestCase("光", "霜")]
    [TestCase("光", "望")]
    [TestCase("走过漫长的时光", "看见远方的月光")]
    public void ExactCoreFinalIsPerfect(string left, string right)
    {
        var result = analyzer.Compare(left, right, new RhymeConfig());

        Assert.AreEqual(RhymeType.Perfect, result.Type);
        Assert.IsTrue(result.IsRhyme);
        StringAssert.EndsWith("UANG", result.RhymeUnit1);
        StringAssert.EndsWith("UANG", result.RhymeUnit2);
    }

    [Test]
    public void ToneDifferenceDoesNotCancelRhyme()
    {
        var result = analyzer.Compare("光", "望", new RhymeConfig());

        Assert.AreEqual(RhymeType.Perfect, result.Type);
        Assert.AreEqual("guang1", result.Pronunciation1);
        Assert.AreEqual("wang4", result.Pronunciation2);
        StringAssert.Contains("声调不同", result.Explanation);
    }

    [Test]
    public void FrontAndBackNasalWithSameNucleusIsPerfect()
    {
        var result = analyzer.Compare("安", "光", new RhymeConfig());

        Assert.AreEqual(RhymeType.Perfect, result.Type);
        Assert.IsTrue(result.IsRhyme);
        StringAssert.Contains("忽略前后鼻音", result.Explanation);
    }

    [Test]
    public void NearAndQuietArePerfectUnderRapNasalRule()
    {
        var result = analyzer.Compare("靠近", "宁静", new RhymeConfig());

        Assert.AreEqual(RhymeType.Perfect, result.Type);
        Assert.IsTrue(result.IsRhyme);
        StringAssert.EndsWith("IN", result.RhymeUnit1);
        StringAssert.EndsWith("ING", result.RhymeUnit2);
    }

    [Test]
    public void DifferentCoreVowelsAreNotGroupedByNasalCoda()
    {
        var result = analyzer.Compare("能", "中", new RhymeConfig());

        Assert.AreEqual(RhymeType.None, result.Type);
    }

    [Test]
    public void RetroflexApicalIDoesNotRhymeWithOrdinaryI()
    {
        var result = analyzer.Compare("当时我们的故事", "我又回到这里",
            new RhymeConfig());

        Assert.AreEqual(RhymeType.None, result.Type);
        StringAssert.EndsWith("IR", result.RhymeUnit1);
        StringAssert.EndsWith("I", result.RhymeUnit2);
    }

    [Test]
    public void RetroflexApicalIStillRhymesWithItself()
    {
        var result = analyzer.Compare("当时我们的故事", "后来成了往事",
            new RhymeConfig());

        Assert.AreEqual(RhymeType.Perfect, result.Type);
        StringAssert.EndsWith("IR", result.RhymeUnit1);
        StringAssert.EndsWith("IR", result.RhymeUnit2);
    }

    [Test]
    public void ExistingRapSlantPairRemainsNear()
    {
        var result = analyzer.Compare("灭", "面", new RhymeConfig());

        Assert.AreEqual(RhymeType.Near, result.Type);
    }

    [Test]
    public void CharacterFinalFallbackIsVisibleAndStillDeterministic()
    {
        var result = analyzer.Compare("江", "光", new RhymeConfig());

        Assert.AreEqual(RhymeType.Rhyme, result.Type);
        Assert.AreEqual("[iang]", result.Pronunciation1);
        StringAssert.Contains("方括号", result.Explanation);
    }

    [Test]
    public void PolyphonicSuffixUsesPhraseContext()
    {
        var result = analyzer.Compare("银行", "步行", new RhymeConfig());

        Assert.AreEqual(RhymeType.None, result.Type);
        StringAssert.EndsWith("hang2", result.Pronunciation1);
        StringAssert.EndsWith("xing2", result.Pronunciation2);
        StringAssert.EndsWith("ANG", result.RhymeUnit1);
        StringAssert.EndsWith("ING", result.RhymeUnit2);
    }

    [Test]
    public void SameLiteralEndingIsNotPromotedToPerfect()
    {
        var result = analyzer.Compare("月光", "月光", new RhymeConfig());

        Assert.AreEqual(RhymeType.Rhyme, result.Type);
        StringAssert.Contains("重复用词", result.Explanation);
    }

    [Test]
    public void StaticDetectorUsesOfflineChineseAnalyzer()
    {
        RhymeDetector.ConfigureDefault(ChineseRhymeAnalyzer.CreateDefault(),
            null);
        var result = RhymeDetector.Compare("光", "霜");

        Assert.AreEqual(RhymeType.Perfect, result.Type);
    }
}
