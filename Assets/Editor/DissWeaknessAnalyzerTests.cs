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

    [TestCase("Chain 挂满胸口，可惜没一条是真货")]
    [TestCase("你那链子全是假货")]
    [TestCase("戴十条 chain 也没一条是真的")]
    [TestCase("钻石闪得挺亮，可惜像儿童玩具")]
    [TestCase("脖子上挂那么重，结果全是高仿")]
    [TestCase("这身珠宝看着百万，其实批发市场拿的")]
    [TestCase("Your chain ain't even real")]
    [TestCase("All that ice and none of it genuine")]
    [TestCase("哇，好贵的链子，塑料都能反光了")]
    [TestCase("九块九的 chain 也敢出来 flex")]
    [TestCase("That chain on your neck ain't ice, it's cosplay, you flex like a king with a crown off eBay")]
    public void FakeChainSemanticVariantsHitWithoutAi(string line)
    {
        var profile = DissWeaknessCatalog.GetProfile(0);
        var analysis = DissWeaknessAnalyzer.AnalyzeLine(line, profile);
        Assert.IsTrue(analysis.hit, line);
        Assert.AreEqual("rusty_fake_chain", analysis.matchedWeaknessId, line);
    }

    [Test]
    public void DissAiBudgetAllowsDebouncedLocalInference()
    {
        var config = DissWeaknessScoringConfig.Default;
        Assert.GreaterOrEqual(config.aiTimeBudgetSeconds, 3f);
        Assert.Greater(config.aiDraftDebounceSeconds, .5f);
        Assert.Less(config.aiDraftDebounceSeconds, 2f);
        Assert.GreaterOrEqual(config.aiDraftMaximumAttempts, 2);
    }

    [Test]
    public void FakeChainImplicitWearAndMaterialFailureHitsWithoutKeywordsOrAi()
    {
        const string line = "脖子挂得挺闪，仔细一看掉色比你掉粉还快";
        var analysis = DissWeaknessAnalyzer.Analyze(line, 0);
        var match = FindMatch(analysis, "rusty_fake_chain");

        Assert.IsTrue(analysis.WeaknessHit("rusty_fake_chain"));
        Assert.AreEqual(0f, match.explicitTargetScore,
            "The regression sentence must not pass through explicit targets.");
        Assert.GreaterOrEqual(match.implicitTargetScore, .90f);
        Assert.GreaterOrEqual(match.weaknessMeaningScore, .75f);
        Assert.IsTrue(match.strongSemanticPatternEvidence);
        Assert.AreEqual("wear_appearance_material_failure",
            match.matchedImplicitTargetPatternId);
        Assert.GreaterOrEqual(match.finalScore, .78f);
    }

    [Test]
    public void AiMissCannotOverrideStrongFakeChainImplicitPattern()
    {
        const string line = "脖子挂得挺闪，仔细一看掉色比你掉粉还快";
        var analysis = DissWeaknessAnalyzer.Analyze(line, 0);
        var match = FindMatch(analysis, "rusty_fake_chain");

        Assert.IsTrue(match.strongSemanticPatternEvidence);
        DissWeaknessAnalyzer.ApplyAiJudgement(analysis,
            "rusty_fake_chain", new AiWeaknessJudgement
            {
                targetMatched = false,
                weaknessMatched = false,
                opponentDirected = false,
                contradiction = true,
                confidence = .99f,
                reason = "incorrect model miss"
            });

        Assert.IsTrue(analysis.WeaknessHit("rusty_fake_chain"));
        Assert.GreaterOrEqual(match.finalScore, .78f);
    }

    [TestCase("你脖子很长")]
    [TestCase("你今天穿得很闪")]
    [TestCase("你掉粉掉得真快")]
    public void FakeChainSingleImplicitCueDoesNotCreateTarget(string line)
    {
        var analysis = DissWeaknessAnalyzer.Analyze(line, 0);
        var match = FindMatch(analysis, "rusty_fake_chain");

        Assert.IsFalse(analysis.WeaknessHit("rusty_fake_chain"), line);
        Assert.Less(match.implicitTargetScore, .65f, line);
        Assert.IsFalse(match.strongSemanticPatternEvidence, line);
    }

    [TestCase("你的衣服掉色比你掉粉还快")]
    [TestCase("你脖子旁边的衣服闪得很亮，结果马上掉色")]
    public void FakeChainCompetingObjectSuppressesImplicitTarget(string line)
    {
        var analysis = DissWeaknessAnalyzer.Analyze(line, 0);
        var match = FindMatch(analysis, "rusty_fake_chain");

        Assert.IsFalse(analysis.WeaknessHit("rusty_fake_chain"), line);
        Assert.LessOrEqual(match.implicitTargetScore, .20f, line);
        Assert.IsFalse(match.strongSemanticPatternEvidence, line);
    }

    [TestCase("你的链子挺帅")]
    [TestCase("你的链子是真的")]
    [TestCase("这条 chain 看起来不错")]
    [TestCase("我也想买一条金链")]
    [TestCase("我的链子是假的")]
    [TestCase("你这链子可不是假的")]
    [TestCase("Your chain is actually real")]
    [TestCase("谁说你的链子是假的")]
    [TestCase("他们说你链子是假的，我看倒是真的")]
    public void FakeChainPraiseSelfReferenceAndReversalsMiss(string line)
    {
        var profile = DissWeaknessCatalog.GetProfile(0);
        var analysis = DissWeaknessAnalyzer.AnalyzeLine(line, profile);
        Assert.IsFalse(analysis.hit, line);
    }

    [Test]
    public void FakeChainHitsAcrossAdjacentLinesAndRecordsBestWindow()
    {
        var analysis = DissWeaknessAnalyzer.Analyze(
            "Chain 挂满胸口\n可惜没一条是真货", 0);
        Assert.IsTrue(analysis.WeaknessHit("rusty_fake_chain"));
        var match = FindMatch(analysis, "rusty_fake_chain");
        Assert.NotNull(match);
        Assert.AreEqual(0, match.bestWindowStartLine);
        Assert.AreEqual(1, match.bestWindowEndLine);
        StringAssert.Contains("Chain 挂满胸口", match.bestWindow);
        StringAssert.Contains("没一条是真货", match.bestWindow);
    }

    [Test]
    public void ContextlessNegatedAuthenticityDoesNotHitFakeChain()
    {
        var analysis = DissWeaknessAnalyzer.Analyze("没一条是真货", 0);
        Assert.IsFalse(analysis.WeaknessHit("rusty_fake_chain"));
        Assert.Less(FindMatch(analysis, "rusty_fake_chain").finalScore, .68f);
    }

    [Test]
    public void AiMissCannotOverrideStrongDeterministicEvidence()
    {
        var analysis = DissWeaknessAnalyzer.Analyze(
            "你那链子全是假货", 0);
        var match = FindMatch(analysis, "rusty_fake_chain");
        Assert.IsTrue(match.strongDirectMatch);

        DissWeaknessAnalyzer.ApplyAiJudgement(analysis,
            "rusty_fake_chain", new AiWeaknessJudgement
            {
                targetMatched = false,
                weaknessMatched = false,
                opponentDirected = false,
                contradiction = true,
                confidence = .99f,
                reason = "incorrect model miss"
            });

        Assert.IsTrue(analysis.WeaknessHit("rusty_fake_chain"));
        Assert.GreaterOrEqual(match.finalScore, .78f);
    }

    [Test]
    public void GenericAttackWithoutWeaknessAnchorDoesNotHit()
    {
        var profile = DissWeaknessCatalog.GetProfile(0);
        var analysis = DissWeaknessAnalyzer.AnalyzeLine(
            "你就是个假的", profile);
        Assert.IsFalse(analysis.hit);
    }

    [TestCase("金链 假货 批发")]
    [TestCase("金链，假货，批发")]
    [TestCase("Flow 抄袭 原创")]
    [TestCase("chain fake plastic")]
    public void KeywordPileIsNotACompleteAttackSentence(string line)
    {
        var analysis = DissWeaknessAnalyzer.Analyze(line, 0);
        Assert.IsFalse(analysis.HasCompleteSentence, line);
        Assert.AreEqual(0, analysis.HitCount, line);
    }

    [TestCase("3123213323")]
    [TestCase("1 2 3 4 5")]
    [TestCase("!?! / ---")]
    [TestCase("")]
    public void NumbersAndPunctuationDoNotCountAsValidWords(string line)
    {
        Assert.IsFalse(DissWeaknessAnalyzer.ContainsLexicalContent(line), line);
        Assert.IsFalse(DissWeaknessAnalyzer.IsCompleteAttackSentence(line),
            line);
    }

    [TestCase("你1234")]
    [TestCase("是123456789")]
    public void NumbersDoNotPadShortTextIntoACompleteSentence(string line)
    {
        Assert.IsTrue(DissWeaknessAnalyzer.ContainsLexicalContent(line), line);
        Assert.IsFalse(DissWeaknessAnalyzer.IsCompleteAttackSentence(line),
            line);
    }

    [TestCase("fake")]
    [TestCase("假货")]
    [TestCase("you're 100 percent fake")]
    public void WrittenWordsAreRecognizedAsLexicalContent(string line)
    {
        Assert.IsTrue(DissWeaknessAnalyzer.ContainsLexicalContent(line), line);
    }

    [TestCase("金链就是批发市场的假货")]
    [TestCase("外卖都能送到你家")]
    [TestCase("Your chain is fake")]
    [TestCase("Take off the mask")]
    public void ShortAttackBarStillCountsAsACompleteSentence(string line)
    {
        Assert.IsTrue(DissWeaknessAnalyzer.IsCompleteAttackSentence(line),
            line);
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

    [TestCase("偷flow也敢叫原创")]
    [TestCase("你这flow全是偷来的")]
    [TestCase("flow是从别人嘴里抄的")]
    public void FlowBesideChineseCharactersStillHitsStolenFlow(string line)
    {
        var profile = DissWeaknessCatalog.GetProfile(1);
        var analysis = DissWeaknessAnalyzer.AnalyzeLine(line, profile);
        Assert.IsTrue(analysis.hit, line);
        Assert.AreEqual("vanta_stolen_flow", analysis.matchedWeaknessId, line);
    }

    [Test]
    public void FlowInsideALongerEnglishWordDoesNotMatch()
    {
        var profile = DissWeaknessCatalog.GetProfile(1);
        var analysis = DissWeaknessAnalyzer.AnalyzeLine(
            "你的 flower 是偷来的", profile);
        Assert.IsFalse(analysis.hit);
    }

    [Test]
    public void SemanticMeaningCanHitWithoutAnyRequiredKeywords()
    {
        const string line = "地下 Demo 换了件外套，就成了你的招牌";
        var profile = DissWeaknessCatalog.GetProfile(1);
        var analysis = DissWeaknessAnalyzer.Analyze(line, 1);
        Assert.IsFalse(analysis.lines[0].hit,
            "The keyword fallback should not pretend to understand the metaphor.");

        DissWeaknessAnalyzer.ApplySemanticJudgement(analysis, profile, 0,
            "vanta_stolen_flow", .82f, true, true, .86f,
            "The metaphor accuses her of repackaging an underground demo.");
        analysis.RebuildHits();

        Assert.IsTrue(analysis.WeaknessHit("vanta_stolen_flow"));
        Assert.IsTrue(analysis.lines[0].creativeBonus);
    }

    [Test]
    public void DeterministicContradictionRejectsLiteralKeywordOverlap()
    {
        var profile = DissWeaknessCatalog.GetProfile(1);
        var analysis = DissWeaknessAnalyzer.Analyze(
            "你的 Flow 没有偷任何人的", 1);
        Assert.IsFalse(analysis.lines[0].hit);

        DissWeaknessAnalyzer.ApplySemanticJudgement(analysis, profile, 0,
            "", .08f, false, false, .91f,
            "The line denies theft instead of attacking the opponent.");
        analysis.RebuildHits();

        Assert.IsFalse(analysis.lines[0].hit);
        Assert.AreEqual(0, analysis.HitCount);
    }

    [Test]
    public void LowConfidenceSemanticMissKeepsOfflineFallback()
    {
        var profile = DissWeaknessCatalog.GetProfile(1);
        var analysis = DissWeaknessAnalyzer.Analyze("你的 Flow 是偷来的", 1);

        DissWeaknessAnalyzer.ApplySemanticJudgement(analysis, profile, 0,
            "", .42f, false, false, .40f, "Unsure");
        analysis.RebuildHits();

        Assert.IsTrue(analysis.WeaknessHit("vanta_stolen_flow"));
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

    private static WeaknessMatchResult FindMatch(DissVerseAnalysis analysis,
        string weaknessId)
    {
        for (var index = 0; index < analysis.weaknessMatches.Count; index++)
            if (analysis.weaknessMatches[index].weaknessId == weaknessId)
                return analysis.weaknessMatches[index];
        return null;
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
