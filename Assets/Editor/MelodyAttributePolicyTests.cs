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
}
