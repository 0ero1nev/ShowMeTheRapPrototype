using System.Linq;
using NUnit.Framework;

public sealed class FeyaStudioVisitDialogueTests
{
    [Test]
    public void IncludesEveryAuthoredConversationWithBilingualLines()
    {
        CollectionAssert.AreEqual(
            new[] { "01", "02", "03", "04", "05", "06", "07", "08",
                "09", "10", "11", "15", "16" },
            FeyaStudioVisitDialogue.All.Select(item => item.id).ToArray());

        foreach (var definition in FeyaStudioVisitDialogue.All)
        {
            Assert.IsNotEmpty(definition.titleChinese, definition.id);
            Assert.IsNotEmpty(definition.titleEnglish, definition.id);
            Assert.IsNotNull(definition.lines, definition.id);
            Assert.IsNotEmpty(definition.lines, definition.id);
            foreach (var line in definition.lines)
            {
                Assert.IsNotEmpty(line.chinese, definition.id);
                Assert.IsNotEmpty(line.english, definition.id);
            }
        }
    }

    [Test]
    public void FirstFeyaVisitAlwaysUsesFixedConversation()
    {
        foreach (var roll in new[] { 0f, .25f, .5f, .999999f })
            Assert.AreEqual(0, FeyaStudioVisitDialogue.PickDefinition(
                false, -1, null, roll));
    }

    [Test]
    public void FirstEntryIntoChapterTwoStudioIsGuaranteed()
    {
        Assert.IsTrue(FeyaStudioVisitDialogue.ShouldAppear(true, true,
            false, 0f));
        Assert.IsTrue(FeyaStudioVisitDialogue.ShouldAppear(true, true,
            false, 1f));
        Assert.IsFalse(FeyaStudioVisitDialogue.ShouldAppear(false, true,
            false, 0f));
        Assert.IsFalse(FeyaStudioVisitDialogue.ShouldAppear(true, false,
            false, 0f));
    }

    [Test]
    public void LaterReturnsUseTheAppearanceChance()
    {
        Assert.IsTrue(FeyaStudioVisitDialogue.ShouldAppear(true, true,
            true, FeyaStudioVisitDialogue.AppearanceChance - .0001f));
        Assert.IsFalse(FeyaStudioVisitDialogue.ShouldAppear(true, true,
            true, FeyaStudioVisitDialogue.AppearanceChance));
        Assert.IsFalse(FeyaStudioVisitDialogue.ShouldAppear(true, true,
            true, .999999f));
    }

    [Test]
    public void AcquiredBeatEventsAreRemovedFromTheRandomPool()
    {
        var beatIndexes = FeyaStudioVisitDialogue.All
            .Select((definition, index) => new { definition, index })
            .Where(item => item.definition.DropsBeat)
            .Select(item => item.index)
            .ToArray();

        for (var sample = 0; sample < 1000; sample++)
        {
            var picked = FeyaStudioVisitDialogue.PickDefinition(true, -1,
                index => beatIndexes.Contains(index), sample / 1000f);
            CollectionAssert.DoesNotContain(beatIndexes, picked);
        }
    }

    [Test]
    public void ConsecutiveConversationIsAvoidedWhenAlternativesExist()
    {
        for (var previous = 1;
             previous < FeyaStudioVisitDialogue.All.Length;
             previous++)
        {
            for (var sample = 0; sample < 100; sample++)
            {
                var picked = FeyaStudioVisitDialogue.PickDefinition(true,
                    previous, null, sample / 100f);
                Assert.AreNotEqual(previous, picked);
            }
        }
    }

    [Test]
    public void RareEventsAreWeightedBelowNormalConversations()
    {
        var normal = FeyaStudioVisitDialogue.All.Single(item =>
            item.id == "02");
        var rare = FeyaStudioVisitDialogue.All.Single(item =>
            item.id == "15");

        Assert.IsTrue(rare.rare);
        Assert.Less(rare.weight, normal.weight);
    }

    [Test]
    public void BeatEventsDropTheRequestedLibraryIds()
    {
        CollectionAssert.AreEqual(
            new[] { "fridge_F", "door2", "untitled_47", "ashline_86",
                "after_3am" },
            FeyaStudioVisitDialogue.All.Where(item => item.DropsBeat)
                .Select(item => item.beatId).ToArray());
        Assert.AreEqual(5, FeyaStudioVisitDialogue.All
            .Count(item => item.DropsBeat));
        Assert.IsTrue(FeyaStudioVisitDialogue.All
            .Where(item => item.DropsBeat)
            .All(item => !string.IsNullOrEmpty(item.beatResource)));
    }
}
