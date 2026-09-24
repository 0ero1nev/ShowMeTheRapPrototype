using System;
using UnityEngine;

public sealed partial class ShowMeTheRapDemo
{
    private static readonly string[] StoreFoodNames =
        { "可乐", "辣椒", "糖", "咖啡", "镇定剂" };
    private static readonly string[] StoreFoodNamesEnglish =
        { "COLA", "CHILI", "SUGAR", "COFFEE", "SEDATIVE" };
    private static readonly int[] StoreFoodPrices = { 20, 15, 10, 30, 500 };
    private readonly int[] storeFoodInventory = new int[5];

    private bool IsStoreFoodIndex(int storeIndex)
    {
        return storeIndex >= storeNames.Length &&
               storeIndex < storeNames.Length + StoreFoodNames.Length;
    }

    private bool StoreFoodUnlocked()
    {
        return PillSellerContactIsUnlocked();
    }

    private int StoreFoodOwnedCount(int index)
    {
        return index >= 0 && index < storeFoodInventory.Length
            ? Mathf.Max(0, storeFoodInventory[index]) : 0;
    }

    private bool TryPurchaseStoreFood(int index)
    {
        if (!StoreFoodUnlocked() || index < 0 ||
            index >= StoreFoodPrices.Length) return false;
        var price = StoreFoodPrices[index];
        if (cash < price)
        {
            status = SettingsText($"现金不足 · 需要 ¥{price}",
                $"NOT ENOUGH CASH · ¥{price} REQUIRED");
            return false;
        }
        cash -= price;
        storeFoodInventory[index]++;
        status = SettingsText(
            $"已购买{StoreFoodNames[index]} · 持有 {storeFoodInventory[index]}",
            $"BOUGHT {StoreFoodNamesEnglish[index]} · OWNED {storeFoodInventory[index]}");
        SaveCareerProgressImmediately();
        return true;
    }

    private void DrawStoreFoodCard(Rect rect, int index)
    {
        var selected = storeSelectedItem == storeNames.Length + index;
        ReleaseDesktopPanel(rect,
            selected ? new Color(.78f, .73f, .88f) : Color.white,
            selected ? ReleaseDesktopBlue : new Color(.52f, .46f, .60f));
        var art = new Rect(rect.x + 8f, rect.y + 8f,
            rect.width - 16f, rect.height * .39f);
        ReleaseDesktopFill(art, index == 4
            ? new Color(.22f, .14f, .35f)
            : new Color(.20f + index * .09f, .16f, .38f));
        var artStyle = new GUIStyle(releaseDesktopHeading)
        {
            alignment = TextAnchor.MiddleCenter,
            fontSize = 25
        };
        ReleaseDesktopLabel(art, StoreFoodNamesEnglish[index], artStyle,
            Color.white);
        ReleaseDesktopLabel(StoreDesktopProductNameRect(rect),
            SettingsText(StoreFoodNames[index], StoreFoodNamesEnglish[index]),
            releaseDesktopSmall, ReleaseDesktopInk);
        ReleaseDesktopLabel(StoreDesktopProductMetaRect(rect),
            SettingsText($"食物 · 持有 {StoreFoodOwnedCount(index)}",
                $"FOOD · OWNED {StoreFoodOwnedCount(index)}"),
            releaseDesktopTiny, new Color(.34f, .28f, .42f));
        ReleaseDesktopLabel(StoreDesktopProductPriceRect(rect),
            $"¥{StoreFoodPrices[index]}", releaseDesktopSmall,
            ReleaseDesktopBlue);
        if (rect.Contains(Event.current.mousePosition)) UseHandCursor(rect);
        if (UiButton(rect, GUIContent.none, GUIStyle.none))
        {
            StopStoreMixerBeatPreview();
            storeSelectedItem = storeNames.Length + index;
        }
    }

    private void DrawStoreFoodPreview(int index)
    {
        ReleaseDesktopPanel(StoreDesktopPreviewPanelRect(),
            new Color(.80f, .78f, .85f), new Color(.34f, .27f, .43f));
        ReleaseDesktopLabel(ReleaseDesktopRect(1198f, 199f, 335f, 35f),
            SettingsText("商品详情", "ITEM DETAILS"), releaseDesktopHeading,
            ReleaseDesktopBlue);
        ReleaseDesktopLabel(ReleaseDesktopRect(1210f, 260f, 315f, 55f),
            SettingsText(StoreFoodNames[index], StoreFoodNamesEnglish[index]),
            releaseDesktopHeading, ReleaseDesktopInk);
        ReleaseDesktopLabel(ReleaseDesktopRect(1210f, 334f, 315f, 40f),
            SettingsText($"单价 ¥{StoreFoodPrices[index]}",
                $"PRICE ¥{StoreFoodPrices[index]}"),
            releaseDesktopSmall, ReleaseDesktopBlue);
        ReleaseDesktopLabel(ReleaseDesktopRect(1210f, 386f, 315f, 40f),
            SettingsText($"持有 {StoreFoodOwnedCount(index)}",
                $"OWNED {StoreFoodOwnedCount(index)}"),
            releaseDesktopSmall, ReleaseDesktopInk);
        ReleaseDesktopLabel(ReleaseDesktopRect(1210f, 459f, 315f, 100f),
            index == 4
                ? SettingsText("独立配料 · 购买后可在 TAKE 弹窗中加入基础药物。",
                    "A separate ingredient. Add it to the base drug in the TAKE dialog.")
                : SettingsText("购买后加入库存。", "Added to your inventory."),
            releaseDesktopSmall, new Color(.34f, .28f, .42f));
        if (ReleaseDesktopButton(ReleaseDesktopRect(1210f, 690f, 315f, 51f),
                cash >= StoreFoodPrices[index]
                    ? SettingsText("购买", "BUY")
                    : SettingsText("余额不足", "INSUFFICIENT FUNDS"),
                cash >= StoreFoodPrices[index]))
            TryPurchaseStoreFood(index);
    }
}
