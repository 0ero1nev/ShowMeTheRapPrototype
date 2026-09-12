using System.Collections;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

public sealed class DjMikeDialoguePacingTests
{
    private const BindingFlags Private = BindingFlags.Instance |
                                         BindingFlags.NonPublic;
    private GameObject host;
    private ShowMeTheRapDemo demo;

    [SetUp]
    public void SetUp()
    {
        host = new GameObject("DJ Mike dialogue pacing test");
        host.SetActive(false);
        demo = host.AddComponent<ShowMeTheRapDemo>();
        Set("suppressCareerSaveForTitleReload", true);
        Set("uiLanguageIndex", 0);
        Set("djMikeDialogueStep", 2);
        var choices = (int[])Get("djMikeDialogueChoices");
        choices[0] = 0;
        choices[1] = 0;
    }

    [TearDown]
    public void TearDown() => Object.DestroyImmediate(host);

    [Test]
    public void ScriptedPlayerLinePausesNpcUntilClicked()
    {
        var response = (IList)Call("DjMikeCurrentResponseLines");
        var playerLineIndex = FindLine(response,
            "然后拿它写地下室？");
        Assert.GreaterOrEqual(playerLineIndex, 0);
        Assert.Less(playerLineIndex + 1, response.Count);

        Set("djMikeResponseRevealCount", playerLineIndex);
        Assert.IsTrue((bool)Call("DjMikeContinuationReplyPending"));
        Assert.IsFalse((bool)Call("DjMikeAutomatedResponsePending"));

        var beforeClick = (IList)Call("BuildDjMikeConversation");
        Assert.IsFalse(ConversationContains(beforeClick,
            "然后拿它写地下室？"));
        Assert.IsFalse(ConversationContains(beforeClick,
            "对。\n你觉得这是破墙，以前的人觉得这是舞台。\n让新人听见这一点。"));

        Call("SelectDjMikeContinuationReply");

        var afterClick = (IList)Call("BuildDjMikeConversation");
        Assert.AreEqual(beforeClick.Count + 1, afterClick.Count);
        Assert.IsTrue(ConversationContains(afterClick,
            "然后拿它写地下室？"));
        Assert.IsFalse(ConversationContains(afterClick,
                "对。\n你觉得这是破墙，以前的人觉得这是舞台。\n让新人听见这一点。"),
            "The following NPC line must remain hidden until the clicked " +
            "reply has handed control back to the timed reveal.");
        Assert.IsTrue((bool)Call("DjMikeAutomatedResponsePending"));
    }

    [Test]
    public void EveryScriptedPlayerLineBecomesAContinuationStop()
    {
        for (var step = 0; step < 2; step++)
        {
            Set("djMikeDialogueStep", step + 1);
            for (var choice = 0; choice < 3; choice++)
            {
                var choices = (int[])Get("djMikeDialogueChoices");
                choices[step] = choice;
                var response = (IList)Call("DjMikeCurrentResponseLines");
                for (var index = 0; index < response.Count; index++)
                {
                    if (!LineMine(response[index])) continue;
                    Set("djMikeResponseRevealCount", index);
                    Assert.IsTrue(
                        (bool)Call("DjMikeContinuationReplyPending"),
                        $"Step {step}, choice {choice}, response line " +
                        $"{index} should wait for a player click.");
                    Assert.IsFalse(
                        (bool)Call("DjMikeAutomatedResponsePending"));
                }
            }
        }
    }

    private static int FindLine(IList lines, string text)
    {
        for (var index = 0; index < lines.Count; index++)
            if (LineText(lines[index]) == text)
                return index;
        return -1;
    }

    private static bool ConversationContains(IList lines, string text)
    {
        for (var index = 0; index < lines.Count; index++)
            if (LineText(lines[index]) == text)
                return true;
        return false;
    }

    private static bool LineMine(object line) =>
        (bool)line.GetType().GetField("mine").GetValue(line);

    private static string LineText(object line) =>
        (string)line.GetType().GetField("text").GetValue(line);

    private void Set(string field, object value) => typeof(ShowMeTheRapDemo)
        .GetField(field, Private).SetValue(demo, value);

    private object Get(string field) => typeof(ShowMeTheRapDemo)
        .GetField(field, Private).GetValue(demo);

    private object Call(string method, params object[] args) =>
        typeof(ShowMeTheRapDemo).GetMethod(method, Private)
            .Invoke(demo, args);
}
