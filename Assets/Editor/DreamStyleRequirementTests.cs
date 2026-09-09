using System.Collections;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

public sealed class DreamStyleRequirementTests
{
    private const BindingFlags Private = BindingFlags.Instance |
                                         BindingFlags.NonPublic;
    private GameObject host;
    private ShowMeTheRapDemo demo;

    [SetUp]
    public void SetUp()
    {
        host = new GameObject("dream style requirement test");
        host.SetActive(false);
        demo = host.AddComponent<ShowMeTheRapDemo>();
        Set("suppressCareerSaveForTitleReload", true);
        Set("uiLanguageIndex", 0);
    }

    [TearDown]
    public void TearDown() => Object.DestroyImmediate(host);

    [Test]
    public void DreamBriefShowsThemeAndRequiredTrapStyle()
    {
        Assert.AreEqual("主题 // DREAM\n指定风格 // TRAP\n" +
                        "风格速写 // 重 808 · 快速 HI-HAT · 稀疏暗旋律",
            Call("PhoneMissionSummary", 2));
    }

    [Test]
    public void DreamTaskCardBrieflyExplainsTheRequiredStyle()
    {
        Assert.AreEqual("风格速写 // 重 808 · 快速 HI-HAT · 稀疏暗旋律",
            Call("RequiredMusicStyleIntroduction", 2));
        Set("uiLanguageIndex", 1);
        Assert.AreEqual(
            "STYLE SNAPSHOT // HEAVY 808S · FAST HI-HATS · SPARSE DARK MELODY",
            Call("RequiredMusicStyleIntroduction", 2));
    }

    [Test]
    public void TaskWithoutRequiredStyleHasNoStyleIntroduction()
    {
        Assert.AreEqual("", Call("RequiredMusicStyleIntroduction", 3));
    }

    [Test]
    public void DreamBossConversationExplainsStoreStyleTags()
    {
        var lines = (IList)Call("DreamSecondResponseLines", 1);
        var expected = new[]
        {
            "这次做首 Trap。",
            "怎么才算 Trap？",
            "先从 Beat 挑。",
            "商店里的东西都有风格标签。\n找标着 Trap 的。",
            "照标签买就行？",
            "至少不会做成爵士。",
            "要求还挺多。",
            "现在才一个。"
        };

        Assert.That(lines.Count, Is.GreaterThanOrEqualTo(expected.Length));
        var start = lines.Count - expected.Length;
        for (var index = 0; index < expected.Length; index++)
        {
            var line = lines[start + index];
            var text = (string)line.GetType().GetField("text")
                .GetValue(line);
            Assert.AreEqual(expected[index], text);
        }
    }

    private void Set(string field, object value) =>
        typeof(ShowMeTheRapDemo).GetField(field, Private)
            .SetValue(demo, value);

    private object Call(string method, params object[] args) =>
        typeof(ShowMeTheRapDemo).GetMethod(method, Private)
            .Invoke(demo, args);
}
