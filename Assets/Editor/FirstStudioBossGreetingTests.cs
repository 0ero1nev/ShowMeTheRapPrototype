using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

public sealed class FirstStudioBossGreetingTests
{
    private const BindingFlags Private = BindingFlags.Instance |
                                         BindingFlags.NonPublic;
    private GameObject host;
    private ShowMeTheRapDemo demo;

    [SetUp]
    public void SetUp()
    {
        host = new GameObject("First studio boss greeting test");
        host.SetActive(false);
        demo = host.AddComponent<ShowMeTheRapDemo>();
        Set("suppressCareerSaveForTitleReload", true);
    }

    [TearDown]
    public void TearDown() => Object.DestroyImmediate(host);

    private void Set(string name, object value) => typeof(ShowMeTheRapDemo)
        .GetField(name, Private).SetValue(demo, value);

    private T Get<T>(string name) => (T)typeof(ShowMeTheRapDemo)
        .GetField(name, Private).GetValue(demo);

    private void Call(string name) => typeof(ShowMeTheRapDemo)
        .GetMethod(name, Private).Invoke(demo, null);

    [Test]
    public void NewCareerGreetingOpensAsAOneShotModal()
    {
        Call("BeginFirstStudioBossGreeting");
        Assert.IsTrue(Get<bool>("firstStudioBossGreetingActive"));

        Call("CompleteFirstStudioBossGreeting");
        Assert.IsFalse(Get<bool>("firstStudioBossGreetingActive"));

        Call("CompleteFirstStudioBossGreeting");
        Assert.IsFalse(Get<bool>("firstStudioBossGreetingActive"));
    }

    [Test]
    public void ClosingGreetingRestoresTheDeferredFirstJobPopup()
    {
        Call("BeginFirstStudioBossGreeting");
        Set("firstStudioBossGreetingOpensJobPopup", true);

        Call("CompleteFirstStudioBossGreeting");

        Assert.IsTrue(Get<bool>("phoneMessagePopupActive"));
        Assert.AreEqual(0, Get<int>("phoneMessagePopupContact"));
    }

    [Test]
    public void BossGreetingHasMatchingChineseAndEnglishCopy()
    {
        Assert.AreEqual("快点开始录歌吧，不然麦克风要发货了。",
            GameLocalization.Get(GameUiLanguage.Chinese,
                "studio.first_entry.boss.text"));
        Assert.AreEqual(
            "HURRY UP AND START RECORDING, OR THE MIC IS GETTING SHIPPED OUT.",
            GameLocalization.Get(GameUiLanguage.English,
                "studio.first_entry.boss.text"));
    }
}
