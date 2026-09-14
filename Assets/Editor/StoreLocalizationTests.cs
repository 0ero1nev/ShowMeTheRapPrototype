using System.Collections.Generic;
using System.Reflection;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

public sealed class StoreLocalizationTests
{
    private const BindingFlags Private = BindingFlags.Instance |
                                         BindingFlags.NonPublic |
                                         BindingFlags.Static;
    private GameObject host;
    private ShowMeTheRapDemo demo;

    [SetUp]
    public void SetUp()
    {
        host = new GameObject("Store localization test");
        host.SetActive(false);
        demo = host.AddComponent<ShowMeTheRapDemo>();
        Set("suppressCareerSaveForTitleReload", true);
    }

    [TearDown]
    public void TearDown()
    {
        Object.DestroyImmediate(host);
    }

    private void Set(string name, object value) => typeof(ShowMeTheRapDemo)
        .GetField(name, Private).SetValue(demo, value);

    private T Get<T>(string name) => (T)typeof(ShowMeTheRapDemo)
        .GetField(name, Private).GetValue(demo);

    private object Call(string name, params object[] args) =>
        typeof(ShowMeTheRapDemo).GetMethod(name, Private).Invoke(demo, args);

    [Test]
    public void EnglishStoreHasLocalizedNamesAndDescriptionsForEveryItem()
    {
        Set("uiLanguageIndex", 1);
        var names = Get<string[]>("storeNames");
        var descriptions = Get<string[]>("storeDescriptions");
        Assert.AreEqual(names.Length, Get<string[]>("storeNamesEnglish").Length);
        Assert.AreEqual(descriptions.Length,
            Get<string[]>("storeDescriptionsEnglish").Length);
        for (var index = 0; index < names.Length; index++)
        {
            AssertNoCjk((string)Call("StoreDisplayName", index), index);
            AssertNoCjk((string)Call("StoreDisplayDescription", index), index);
        }
    }

    [Test]
    public void ChineseStoreUsesLocalizedProductNames()
    {
        Set("uiLanguageIndex", 0);

        Assert.AreEqual("灵魂小子 // 原生态录音",
            Call("StoreDisplayName", 32));
        Assert.AreEqual("松弛 // 原生态录音",
            Call("StoreDisplayName", 34));
        Assert.AreEqual("鸢尾爵士钢琴 // 80 BPM",
            Call("StoreDisplayName", 53));
        Assert.AreEqual("鸢尾电钢琴 // 80 BPM",
            Call("StoreDisplayName", 54));
        StringAssert.StartsWith("Beat · 78 BPM",
            (string)Call("StoreDesktopItemMeta", 32));
        StringAssert.Contains("秒",
            (string)Call("StoreDesktopItemMeta", 38));
    }

    [Test]
    public void NetDrop01CopyReflectsItsLightMusicalFeel()
    {
        const int netDrop01StoreIndex = 22;

        Set("uiLanguageIndex", 0);
        Assert.AreEqual("吉他 TRAP",
            Call("StoreDesktopStyleTag", netDrop01StoreIndex, false));
        Assert.AreEqual("轻快 / 灵动",
            Call("StoreDesktopMoodTag", netDrop01StoreIndex, false));
        var chineseDescription =
            (string)Call("StoreDisplayDescription", netDrop01StoreIndex);
        StringAssert.Contains("轻快", chineseDescription);
        StringAssert.Contains("吉他拨弦", chineseDescription);
        StringAssert.DoesNotContain("合成器", chineseDescription);
        StringAssert.DoesNotContain("强势", chineseDescription);
        StringAssert.DoesNotContain("侵略", chineseDescription);

        Set("uiLanguageIndex", 1);
        Assert.AreEqual("GUITAR TRAP",
            Call("StoreDesktopStyleTag", netDrop01StoreIndex, true));
        Assert.AreEqual("UPBEAT / BOUNCY",
            Call("StoreDesktopMoodTag", netDrop01StoreIndex, true));
        var englishDescription =
            (string)Call("StoreDisplayDescription", netDrop01StoreIndex);
        StringAssert.Contains("upbeat", englishDescription);
        StringAssert.Contains("guitar plucks", englishDescription);
        StringAssert.DoesNotContain("synths", englishDescription);
        StringAssert.DoesNotContain("aggressive", englishDescription);
    }

    [Test]
    public void EveryBeatAndVocalDescriptionUsesTheDetailedMetadataFormat()
    {
        Set("internetStudioActive", false);
        var catalog = (List<int>)Call("BuildStoreCatalogItems");
        Set("internetStudioActive", true);
        catalog.AddRange((List<int>)Call("BuildStoreCatalogItems"));

        Set("uiLanguageIndex", 0);
        foreach (var index in catalog)
        {
            var category = (int)Call("StoreDesktopItemCategory", index);
            if (category != 1 && category != 2) continue;
            var description = (string)Call("StoreDisplayDescription", index);
            StringAssert.Contains("｜", description,
                $"Store item {index} needs the metadata separator.");
            Assert.IsTrue(description.Contains("BPM") ||
                          description.Contains("自由速度"),
                $"Store item {index} needs tempo metadata.");
            StringAssert.Contains("秒", description,
                $"Store item {index} needs duration metadata.");
        }

        Set("uiLanguageIndex", 1);
        foreach (var index in catalog)
        {
            var category = (int)Call("StoreDesktopItemCategory", index);
            if (category != 1 && category != 2) continue;
            var description = (string)Call("StoreDisplayDescription", index);
            StringAssert.Contains(" | ", description,
                $"Store item {index} needs the English metadata separator.");
            Assert.IsTrue(description.Contains("BPM") ||
                          description.Contains("Free tempo"),
                $"Store item {index} needs English tempo metadata.");
            StringAssert.Contains("sec", description,
                $"Store item {index} needs English duration metadata.");
        }
    }

    [Test]
    public void EnglishStoreActionsAndPolicyContainNoChinese()
    {
        Set("uiLanguageIndex", 1);
        Assert.AreEqual("BUY ¥160",
            Call("StorePrimaryButtonText", 32, false, true));
        Assert.AreEqual("INSUFFICIENT ¥160",
            Call("StorePrimaryButtonText", 32, false, false));
        Assert.AreEqual("PREVIEW BEAT",
            Call("StorePrimaryButtonText", 32, true, true));
        Assert.AreEqual(
            "PURCHASE POLICY: SOUNDS ARE REFUNDABLE. INDUSTRY DIGNITY IS NOT.",
            Call("StorePurchasePolicyText"));
    }

    [Test]
    public void PreviewAndPurchaseLabelsFitTheirButtons()
    {
        var source = new GUIStyle
        {
            font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"),
            fontSize = 18,
            padding = new RectOffset(20, 20, 12, 12)
        };
        AssertFits(source, new Rect(0, 0, 122, 44), "PREVIEW");
        AssertFits(source, new Rect(0, 0, 244, 44), "INSUFFICIENT ¥180");
    }

    [Test]
    public void EnglishHeadersAndDescriptionsFitTheirStoreRegions()
    {
        Set("uiLanguageIndex", 1);
        var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        var header = new GUIStyle { font = font, fontSize = 20 };
        var panel = new Rect(118, 132, 944, 548);
        var balanceRect = (Rect)Call("StoreBalanceRect", panel);
        var balance = "BALANCE ¥80000";
        var fittedBalance = (GUIStyle)Call("StoreBalanceStyle",
            header, balanceRect, balance);
        Assert.LessOrEqual(fittedBalance.CalcSize(new GUIContent(balance)).x,
            balanceRect.width + .01f);
        Assert.IsFalse(fittedBalance.wordWrap);
        Assert.AreEqual(TextAnchor.MiddleRight, fittedBalance.alignment);
        Assert.LessOrEqual(balanceRect.yMax, panel.y + 58f,
            "Balance must stay clear of the header divider.");
        Assert.LessOrEqual(balanceRect.xMax, panel.x + 860f,
            "Balance must stay clear of the close button.");
        Assert.LessOrEqual(fittedBalance.CalcHeight(
                new GUIContent(balance), balanceRect.width),
            balanceRect.height + .01f);

        var descriptionSource = new GUIStyle
        {
            font = font,
            fontSize = 14,
            wordWrap = true
        };
        var descriptionRect = new Rect(0, 0, 370, 61);
        var descriptions = Get<string[]>("storeDescriptions");
        for (var index = 0; index < descriptions.Length; index++)
        {
            var text = (string)Call("StoreDisplayDescription", index);
            var fitted = (GUIStyle)Call("FitStoreDescriptionStyle",
                descriptionSource, descriptionRect, text);
            Assert.LessOrEqual(fitted.CalcHeight(new GUIContent(text),
                descriptionRect.width), descriptionRect.height + .01f,
                $"Store description {index}: {text}");
        }
    }

    private void AssertFits(GUIStyle source, Rect rect, string text)
    {
        var fitted = (GUIStyle)Call("FitStoreButtonStyle", source, rect, text);
        Assert.LessOrEqual(fitted.CalcSize(new GUIContent(text)).x,
            rect.width + .01f, text);
        Assert.GreaterOrEqual(fitted.fontSize, 11);
        Assert.AreEqual(8, fitted.padding.left);
        Assert.AreEqual(8, fitted.padding.right);
    }

    private static void AssertNoCjk(string value, int index)
    {
        Assert.IsFalse(Regex.IsMatch(value ?? "", @"[\u3400-\u9fff]"),
            $"Store item {index} was not localized: {value}");
    }
}
