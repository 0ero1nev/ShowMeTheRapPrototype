using NUnit.Framework;

public sealed class DissFinalComebackPolicyTests
{
    [Test]
    public void ComebackIsOfferedOnlyOnFirstLethalHitInOddOneFinal()
    {
        Assert.IsTrue(DissFinalComebackPolicy.ShouldOffer(true, 3, 3, 0,
            false));
        Assert.IsFalse(DissFinalComebackPolicy.ShouldOffer(true, 2, 3, 0,
            false));
        Assert.IsFalse(DissFinalComebackPolicy.ShouldOffer(false, 3, 3, 0,
            false));
        Assert.IsFalse(DissFinalComebackPolicy.ShouldOffer(true, 3, 3, 1,
            false));
        Assert.IsFalse(DissFinalComebackPolicy.ShouldOffer(true, 3, 3, 0,
            true));
    }

    [Test]
    public void FinalVerseRequiresOneCompleteNewDamagingAttack()
    {
        Assert.IsTrue(DissFinalComebackPolicy.FinalVerseSucceeds(true, false,
            12));
        Assert.IsFalse(DissFinalComebackPolicy.FinalVerseSucceeds(false, false,
            12));
        Assert.IsFalse(DissFinalComebackPolicy.FinalVerseSucceeds(true, true,
            12));
        Assert.IsFalse(DissFinalComebackPolicy.FinalVerseSucceeds(true, false,
            0));
    }
}
