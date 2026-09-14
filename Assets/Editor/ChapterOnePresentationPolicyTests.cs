using NUnit.Framework;

public sealed class ChapterOnePresentationPolicyTests
{
    [Test]
    public void OldSchoolKitAnimationUsesSixOrderedPhases()
    {
        var previousFrame = -1;
        for (var phase = 0;
             phase <= ChapterOnePresentationPolicy.OldSchoolKitFinalPhase;
             phase++)
        {
            var duration = ChapterOnePresentationPolicy
                .OldSchoolKitPhaseLockDuration(phase);
            Assert.That(duration, Is.GreaterThanOrEqualTo(0f));
            var frame = ChapterOnePresentationPolicy.OldSchoolKitRevealFrame(
                phase, duration + .01f);
            Assert.That(frame, Is.GreaterThanOrEqualTo(previousFrame));
            previousFrame = frame;
        }
        Assert.That(previousFrame, Is.EqualTo(5));
    }

    [Test]
    public void AnimatedKitPhasesHavePositiveLockDurations()
    {
        Assert.That(ChapterOnePresentationPolicy
            .OldSchoolKitPhaseLockDuration(1), Is.EqualTo(1.35f));
        Assert.That(ChapterOnePresentationPolicy
            .OldSchoolKitPhaseLockDuration(3), Is.EqualTo(1.10f));
        Assert.That(ChapterOnePresentationPolicy
            .OldSchoolKitPhaseLockDuration(4), Is.EqualTo(.90f));
    }

    [TestCase(59, 100f, 100, ChapterOnePresentationPolicy.FirstReleaseDirectionMissed, 0)]
    [TestCase(60, 60f, 60, ChapterOnePresentationPolicy.FirstReleaseCompleted, 200)]
    [TestCase(90, 77f, 90, ChapterOnePresentationPolicy.FirstReleaseCompleted, 200)]
    [TestCase(82, 78f, 80, ChapterOnePresentationPolicy.FirstReleaseExcellent, 400)]
    public void FirstReleaseUsesDnaThenProductionQualityForThreeVerdicts(
        int dna, float mixQuality, int beatScore, int expectedVerdict,
        int expectedReward)
    {
        var verdict = ChapterOnePresentationPolicy.FirstReleaseVerdict(
            dna, mixQuality, beatScore);
        Assert.AreEqual(expectedVerdict, verdict);
        Assert.AreEqual(expectedReward,
            ChapterOnePresentationPolicy.FirstReleaseReward(verdict));
    }

    [Test]
    public void FirstReleaseOldSchoolScoreAcceptsTextureOrExplicitEraEvidence()
    {
        var dna = new MusicDNA();
        dna.Set("rawness", 66f);
        dna.Set("warmth", 84f);
        dna.Set("swing", 82f);

        Assert.That(ChapterOnePresentationPolicy.FirstReleaseOldSchoolScore(dna),
            Is.EqualTo((66f + 84f + 82f) / 3f).Within(.01f));

        dna.Set("era_90s", 90f);
        Assert.That(ChapterOnePresentationPolicy.FirstReleaseOldSchoolScore(dna),
            Is.EqualTo(90f));
    }

    [Test]
    public void FeyaArrivalPreservesPauseSpeakersAndHiddenChoiceTiming()
    {
        Assert.That(ChapterOnePresentationPolicy.FeyaImplicationLine,
            Is.EqualTo(2));
        Assert.That(ChapterOnePresentationPolicy.FeyaImplicationPauseSeconds,
            Is.GreaterThan(.75f));
        Assert.That(ChapterOnePresentationPolicy.FeyaLineIsPlayer(0), Is.False);
        Assert.That(ChapterOnePresentationPolicy.FeyaLineIsPlayer(1), Is.True);
        Assert.That(ChapterOnePresentationPolicy.FeyaLineIsPlayer(2), Is.False);
        Assert.That(ChapterOnePresentationPolicy.FeyaLineIsPlayer(3), Is.False);
        Assert.That(ChapterOnePresentationPolicy.FeyaLineIsPlayer(4), Is.True);
        Assert.That(ChapterOnePresentationPolicy.FeyaLineIsPlayer(5), Is.False);
        Assert.That(ChapterOnePresentationPolicy.FeyaLineIsPlayer(7), Is.True);
        Assert.That(ChapterOnePresentationPolicy.FeyaLineIsPlayer(6), Is.False);
        Assert.That(ChapterOnePresentationPolicy.FeyaLineIsPlayer(8), Is.False);
        Assert.That(ChapterOnePresentationPolicy.FeyaChoiceLine, Is.EqualTo(8));
        Assert.That(ChapterOnePresentationPolicy.FeyaResponseLine, Is.EqualTo(9));
    }
}
