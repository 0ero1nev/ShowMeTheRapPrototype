using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

public sealed class ChapterTwoContactGateTests
{
    private const BindingFlags Private = BindingFlags.Instance |
                                         BindingFlags.NonPublic;
    private GameObject host;
    private ShowMeTheRapDemo demo;

    [SetUp]
    public void SetUp()
    {
        host = new GameObject("Chapter two contact gate test");
        host.SetActive(false);
        demo = host.AddComponent<ShowMeTheRapDemo>();
        Set("suppressCareerSaveForTitleReload", true);
    }

    [TearDown]
    public void TearDown()
    {
        Object.DestroyImmediate(host);
    }

    [Test]
    public void FinishingFirstTaskDoesNotRevealChapterTwoContacts()
    {
        Get<bool[]>("completedTasks")[0] = true;

        Assert.IsFalse((bool)Call("IsPhoneContactUnlocked", 10),
            "The influencer challenge must stay out of chapter one.");
        Assert.IsFalse((bool)Call("IsPhoneContactUnlocked", 12),
            "The pill seller must stay out of chapter one.");
        Assert.IsFalse((bool)Call("PillSellerHasUnread"));
        Assert.IsFalse(Get<bool>("pillSellerContactUnlocked"));
    }

    [Test]
    public void LegacyUnlockFlagsCannotLeakContactsIntoChapterOne()
    {
        Set("internetChallengeContactUnlocked", true);
        Set("internetChallengeContactUnread", true);
        Set("pillSellerContactUnlocked", true);
        Set("pillSellerContactUnread", true);

        Assert.IsFalse((bool)Call("IsPhoneContactUnlocked", 10));
        Assert.IsFalse((bool)Call("InternetChallengeContactHasUnread"));
        Assert.IsFalse((bool)Call("IsPhoneContactUnlocked", 12));
        Assert.IsFalse((bool)Call("PillSellerHasUnread"));
        Assert.IsFalse((bool)Call("AnyPhoneMessageUnread"));
    }

#if UNITY_EDITOR
    [Test]
    public void EditorStartupDoesNotAutoInjectChapterTwoInvite()
    {
        Set("showingPrologue", false);
        Set("taskUnread", false);
        Set("contactsUnread", false);

        Call("EnsureInternetChallengeDebugAccess");

        Assert.IsFalse(Get<bool>("internetChallengeDebugAccessInitialized"));
        Assert.IsFalse(Get<bool>("taskUnread"));
        Assert.IsFalse(Get<bool>("contactsUnread"));
    }
#endif

    private void Set(string field, object value) => typeof(ShowMeTheRapDemo)
        .GetField(field, Private).SetValue(demo, value);

    private T Get<T>(string field) => (T)typeof(ShowMeTheRapDemo)
        .GetField(field, Private).GetValue(demo);

    private object Call(string method, params object[] args) =>
        typeof(ShowMeTheRapDemo).GetMethod(method, Private).Invoke(demo, args);
}
