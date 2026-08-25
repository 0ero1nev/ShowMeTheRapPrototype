using NUnit.Framework;

public sealed class RhymeArchitectureTests
{
    private sealed class StubAnalyzer : IRhymeAnalyzer
    {
        public RhymeLanguage Language { get; private set; }
        private readonly RhymeType type;

        public StubAnalyzer(RhymeLanguage language, RhymeType resultType)
        {
            Language = language;
            type = resultType;
        }

        public RhymeResult Compare(string text1, string text2,
            RhymeConfig config)
        {
            return RhymeResult.Create(type,
                TextNormalizer.ExtractEnding(text1, Language, 3),
                TextNormalizer.ExtractEnding(text2, Language, 3),
                "stub");
        }
    }

    [TestCase(RhymeType.None, false)]
    [TestCase(RhymeType.Near, false)]
    [TestCase(RhymeType.Rhyme, true)]
    [TestCase(RhymeType.Perfect, true)]
    public void IsRhymeOnlyAcceptsNormalAndPerfect(RhymeType type,
        bool expected)
    {
        Assert.AreEqual(expected,
            RhymeResult.Create(type, "", "", "").IsRhyme);
    }

    [Test]
    public void NearAcceptanceBelongsToGameConfig()
    {
        var result = RhymeResult.Create(RhymeType.Near, "", "", "");
        Assert.IsFalse(new RhymeConfig().Accepts(result));
        Assert.IsTrue(new RhymeConfig { AcceptNearRhyme = true }
            .Accepts(result));
    }

    [Test]
    public void MixedLyricsRouteByFinalPronounceableToken()
    {
        Assert.AreEqual(RhymeLanguage.English,
            LanguageDetector.DetectEndingLanguage("这条街 belongs to us"));
        Assert.AreEqual(RhymeLanguage.Chinese,
            LanguageDetector.DetectEndingLanguage("this beat 属于光"));
    }

    [Test]
    public void DetectorRoutesToTheEndingLanguageAnalyzer()
    {
        var detector = new RhymeDetector(
            new StubAnalyzer(RhymeLanguage.Chinese, RhymeType.Perfect),
            new StubAnalyzer(RhymeLanguage.English, RhymeType.Near));

        Assert.AreEqual(RhymeType.Perfect,
            detector.Compare("远方", "月光").Type);
        Assert.AreEqual(RhymeType.Near,
            detector.Compare("night", "wide").Type);
    }

    [Test]
    public void DifferentEndingLanguagesUseCrossLanguageRapFamilies()
    {
        var detector = new RhymeDetector(
            new StubAnalyzer(RhymeLanguage.Chinese, RhymeType.Perfect),
            new StubAnalyzer(RhymeLanguage.English, RhymeType.Perfect));
        var result = detector.Compare("站在远方", "never back down");

        Assert.AreEqual(RhymeType.Rhyme, result.Type);
        Assert.IsTrue(result.IsRhyme);
        Assert.AreEqual("ANG", result.RhymeUnit1);
        Assert.AreEqual("AW N", result.RhymeUnit2);
    }

    [Test]
    public void UnrelatedCrossLanguageEndingsStayRejected()
    {
        var detector = new RhymeDetector(
            new StubAnalyzer(RhymeLanguage.Chinese, RhymeType.Perfect),
            new StubAnalyzer(RhymeLanguage.English, RhymeType.Perfect));

        Assert.AreEqual(RhymeType.None,
            detector.Compare("站在远方", "alone at night").Type);
    }

    [Test]
    public void EndingExtractionKeepsAtMostThreeUnits()
    {
        Assert.AreEqual("远方的月光", TextNormalizer.Normalize("  远方的月光。 "));
        Assert.AreEqual("的月光", TextNormalizer.ExtractEnding(
            "看见远方的月光。", RhymeLanguage.Chinese, 3));
        Assert.AreEqual("the bright night", TextNormalizer.ExtractEnding(
            "into the bright night!", RhymeLanguage.English, 3));
    }
}
