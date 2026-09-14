using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

public sealed class MissionRequirementChecklistTests
{
    private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
    private GameObject host;
    private ShowMeTheRapDemo demo;

    [SetUp]
    public void SetUp()
    {
        host = new GameObject("Mission requirement checklist test");
        host.SetActive(false);
        demo = host.AddComponent<ShowMeTheRapDemo>();
        Set("uiLanguageIndex", 0);
    }

    [TearDown]
    public void TearDown()
    {
        Object.DestroyImmediate(host);
    }

    private void Set(string field, object value) => typeof(ShowMeTheRapDemo)
        .GetField(field, Private).SetValue(demo, value);

    private string[] Lines(string method) => (string[])typeof(ShowMeTheRapDemo)
        .GetMethods(Private)
        .Single(candidate => candidate.Name == method &&
                             candidate.GetParameters().Length == 0)
        .Invoke(demo, null);

    private string Text(string method) => (string)typeof(ShowMeTheRapDemo)
        .GetMethods(Private)
        .Single(candidate => candidate.Name == method &&
                             candidate.GetParameters().Length == 0)
        .Invoke(demo, null);

    [Test]
    public void Track05ChecklistExplainsTheOneToFourHitLimit()
    {
        Set("track05SubmittedMelodyNotes", 5);
        Set("track05ReviewTier", Track05EightOhEightPolicy.TooMany);

        var lines = Lines("Track05RequirementLines");

        Assert.That(lines[1], Does.StartWith("✓ ").And.Contain("RARE 808"));
        Assert.That(lines[2], Does.StartWith("× ").And.Contain("使用过多")
            .And.Contain("要求 1–4"));
        Assert.That(lines[3], Does.Contain("最终评分不参与判定"));
    }

    [Test]
    public void ProducerFeatChecklistMarksSfxAsOptional()
    {
        Set("producerCollabUsedSfx", false);

        var lines = Lines("ProducerFeatRequirementLines");

        Assert.That(lines[0], Does.StartWith("✓ "));
        Assert.That(lines[1], Does.StartWith("✓ ").And.Contain("BASEMENT CHROME"));
        Assert.That(lines[2], Does.StartWith("• ").And.Contain("不影响任务"));
        Assert.That(lines[3], Does.Contain("等级不参与判定"));
    }

    [Test]
    public void EmoRapSummaryNamesEveryMissingRequirement()
    {
        var state = ReadyRequest();
        Assert.IsTrue(state.Accept());
        Assert.IsTrue(state.RequestRevision("bad", "bad.wav", new EmoRapBeatReview
        {
            guitar = false,
            emotion = true,
            bass = false
        }));
        Set("emoBoyRequest", state);

        var summary = Text("EmoRapReviewSummary");

        Assert.That(summary, Does.Contain("吉他 ×"));
        Assert.That(summary, Does.Contain("情绪 ✓"));
        Assert.That(summary, Does.Contain("808 ×"));
        Assert.That(summary, Does.Contain("未通过：吉他 / 808"));
        Assert.That(summary, Does.Contain("修改后重新上传"));
    }

    private static EmoBoyRequestState ReadyRequest()
    {
        var state = new EmoBoyRequestState { unlocked = true };
        for (var step = 0; step < EmoBoyDialogue.ChoiceCount; step++)
        {
            state.revealCount = state.CurrentLines().Length;
            Assert.IsTrue(state.SelectReply(0));
        }
        state.revealCount = state.CurrentLines().Length;
        return state;
    }
}
