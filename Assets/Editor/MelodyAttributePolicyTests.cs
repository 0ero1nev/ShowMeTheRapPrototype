using NUnit.Framework;

public sealed class MelodyAttributePolicyTests
{
    [Test]
    public void DarkTradesSteadyGrooveForEmotion()
    {
        var steady = EvaluatePitch(2);
        var dark = EvaluatePitch(1);
        Assert.Greater(steady.groove, dark.groove);
        Assert.Greater(dark.emotion, steady.emotion);
        Assert.Less(dark.catchy, steady.catchy);
    }

    [Test]
    public void AiryTradesGrooveForEmotion()
    {
        var steady = EvaluatePitch(2);
        var airy = EvaluatePitch(4);
        Assert.Greater(airy.emotion, steady.emotion);
        Assert.Less(airy.groove, steady.groove);
    }

    [Test]
    public void DrumAlignmentRaisesOnlyGroove()
    {
        var loose = EvaluatePitch(2, 0f);
        var locked = EvaluatePitch(2, 1f);
        Assert.Greater(locked.groove, loose.groove);
        Assert.AreEqual(loose.emotion, locked.emotion);
        Assert.AreEqual(loose.catchy, locked.catchy);
    }

    [Test]
    public void RepetitionCreatesCatchyTradeoff()
    {
        var fresh = EvaluatePitch(3, 0f, 0f);
        var repeated = EvaluatePitch(3, 0f, 1f);
        Assert.Greater(repeated.catchy, fresh.catchy);
        Assert.Less(repeated.emotion, fresh.emotion);
    }

    [Test]
    public void WidePitchRangeTradesGrooveForEmotion()
    {
        var compact = EvaluatePitch(2);
        var wide = MelodyAttributePolicy.Evaluate(new MelodyAttributeInput
        {
            noteCount = 2,
            occupiedSteps = 4,
            pitchRange = 1f,
            pitchShares = new[] { .5f, 0f, 0f, 0f, .5f }
        });
        Assert.Greater(wide.emotion, compact.emotion);
        Assert.Less(wide.groove, compact.groove);
    }

    [Test]
    public void TooManyNotesTradeCatchyForMotion()
    {
        var sparse = EvaluatePitch(2);
        var busy = MelodyAttributePolicy.Evaluate(new MelodyAttributeInput
        {
            noteCount = 10,
            occupiedSteps = 15,
            pitchShares = new[] { 0f, 0f, 1f, 0f, 0f }
        });
        Assert.Greater(busy.groove, sparse.groove);
        Assert.Less(busy.catchy, sparse.catchy);
    }

    [Test]
    public void EmptyMelodyHasNoFreeIdentityScore()
    {
        var score = MelodyAttributePolicy.Evaluate(new MelodyAttributeInput());
        Assert.AreEqual(0, score.groove);
        Assert.AreEqual(0, score.emotion);
        Assert.AreEqual(0, score.catchy);
    }

    [Test]
    public void MemeTimbreRaisesCatchyForTheSameNotes()
    {
        var neutral = EvaluatePitchWithTimbre(
            new SoundTimbreAttributes(50, 50, 50, 0));
        var meme = EvaluatePitchWithTimbre(
            new SoundTimbreAttributes(50, 50, 92, 100));

        Assert.Greater(meme.catchy, neutral.catchy);
        Assert.AreEqual(neutral.groove, meme.groove);
        Assert.AreEqual(neutral.emotion, meme.emotion);
    }

    [Test]
    public void SampleEvidenceProducesAllPersistedTimbreFields()
    {
        var attributes = SoundTimbreAttributePolicy.Evaluate(
            new SampleTimbreEvidence
            {
                duration = .35f,
                transientDensity = .9f,
                tonalConfidence = .2f,
                zeroCrossingComplexity = .85f,
                dynamicContrast = .9f
            });

        Assert.Greater(attributes.rhythm, 50);
        Assert.Greater(attributes.memorability, 50);
        Assert.Greater(attributes.meme, 0);
        Assert.That(attributes.emotion, Is.InRange(0, 100));
    }

    [Test]
    public void ShortUnusualSampleIsMoreMemeLikeThanSteadyTone()
    {
        var steady = SoundTimbreAttributePolicy.Evaluate(
            new SampleTimbreEvidence
            {
                duration = 2.5f,
                transientDensity = .05f,
                tonalConfidence = .95f,
                zeroCrossingComplexity = .1f,
                dynamicContrast = .15f
            });
        var unusual = SoundTimbreAttributePolicy.Evaluate(
            new SampleTimbreEvidence
            {
                duration = .25f,
                transientDensity = .85f,
                tonalConfidence = .15f,
                zeroCrossingComplexity = .9f,
                dynamicContrast = .85f
            });

        Assert.Greater(unusual.meme, steady.meme);
        Assert.Greater(unusual.memorability, steady.memorability);
    }

    private static MelodyAttributes EvaluatePitch(int pitch,
        float alignment = 0f, float repetition = 0f)
    {
        var shares = new float[5];
        shares[pitch] = 1f;
        return MelodyAttributePolicy.Evaluate(new MelodyAttributeInput
        {
            noteCount = 1,
            occupiedSteps = 4,
            drumAlignment = alignment,
            repetition = repetition,
            pitchRange = 0f,
            pitchShares = shares
        });
    }

    private static MelodyAttributes EvaluatePitchWithTimbre(
        SoundTimbreAttributes timbre)
    {
        return MelodyAttributePolicy.Evaluate(new MelodyAttributeInput
        {
            noteCount = 1,
            occupiedSteps = 4,
            pitchShares = new[] { 0f, 0f, 1f, 0f, 0f },
            hasTimbreAttributes = true,
            timbreAttributes = timbre
        });
    }
}
