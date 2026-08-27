using NUnit.Framework;

public sealed class ViralChatTextPolicyTests
{
    [TestCase("AI看了都沉默")]
    [TestCase("AI motion tracking is confused")]
    [TestCase("人工智能也没看懂")]
    [TestCase("this looks AI generated")]
    public void BannedAiTermsNeverReachChat(string source)
    {
        var result = ViralChatTextPolicy.Sanitize(source);
        Assert.IsFalse(ViralChatTextPolicy.ContainsBannedAiTerm(result));
    }

    [Test]
    public void OrdinaryWordsContainingThoseLettersArePreserved()
    {
        Assert.AreEqual("WAIT THIS IS GOOD",
            ViralChatTextPolicy.Sanitize("WAIT THIS IS GOOD"));
    }
}
