using NUnit.Framework;

public sealed class AnonymousChatHistoryPolicyTests
{
    [Test]
    public void CompletedLegacyConversationRestoresEveryRevealedLine()
    {
        Assert.AreEqual(9, AnonymousChatHistoryPolicy.RestoreRevealCount(
            12, 0, true, 9));
    }

    [Test]
    public void IncompleteLegacyConversationDoesNotInventMessages()
    {
        Assert.AreEqual(0, AnonymousChatHistoryPolicy.RestoreRevealCount(
            12, 0, false, 9));
    }

    [Test]
    public void CurrentSaveKeepsAndClampsExactRevealProgress()
    {
        Assert.AreEqual(4, AnonymousChatHistoryPolicy.RestoreRevealCount(
            13, 4, false, 9));
        Assert.AreEqual(9, AnonymousChatHistoryPolicy.RestoreRevealCount(
            13, 40, true, 9));
    }

    [Test]
    public void FullyRevealedConversationRepairsMissingCompletionCheckpoint()
    {
        Assert.That(
            AnonymousChatHistoryPolicy.ShouldRepairFullyRevealedConversation(
                false, 1, 1, 11, 11), Is.True);
        Assert.That(
            AnonymousChatHistoryPolicy.ShouldRepairFullyRevealedConversation(
                false, 1, 1, 10, 11), Is.False,
            "An unfinished typing sequence must resume normally.");
        Assert.That(
            AnonymousChatHistoryPolicy.ShouldRepairFullyRevealedConversation(
                true, 1, 1, 11, 11), Is.False,
            "An existing checkpoint must not be completed twice.");
    }
}
