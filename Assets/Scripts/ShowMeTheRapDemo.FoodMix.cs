using System;
using UnityEngine;

public sealed partial class ShowMeTheRapDemo
{
    private readonly bool[] foodMixSelected = new bool[5];
    private readonly bool[] activeFoodMix = new bool[5];
    private bool foodMixDialogOpen;
    private int foodMixDose;
    private float foodMixRemainingDays;
    private float foodMixLastGameDay;
    private Texture2D foodMixArt;

    // Ingredient illustrations are sampled from the user's reference art.
    private static readonly Rect[] FoodMixArtUv =
    {
        FoodMixArtRect(148f, 578f, 176f, 178f),
        FoodMixArtRect(428f, 576f, 176f, 180f),
        FoodMixArtRect(704f, 576f, 176f, 180f),
        FoodMixArtRect(148f, 832f, 176f, 181f),
        FoodMixArtRect(425f, 832f, 180f, 181f)
    };

    private static Rect FoodMixArtRect(float x, float y, float width,
        float height)
    {
        return new Rect(x / 1024f, 1f - (y + height) / 1536f,
            width / 1024f, height / 1536f);
    }

    private bool AnyFoodMixIngredientOwned()
    {
        for (var i = 0; i < storeFoodInventory.Length; i++)
            if (storeFoodInventory[i] > 0) return true;
        return false;
    }

    private bool FoodMixActive()
    {
        if (foodMixRemainingDays <= 0f) return false;
        for (var i = 0; i < activeFoodMix.Length; i++)
            if (activeFoodMix[i]) return true;
        return false;
    }

    private void OpenFoodMixDialog()
    {
        foodMixDialogOpen = true;
        foodMixDose = Mathf.Min(4, drugInventory == null ? 0 :
            Mathf.Min(selectedPillUseCount, drugInventory.ownedCount));
        if (drugInventory == null || drugInventory.ownedCount == 0)
            foodMixDose = 0;
        Array.Clear(foodMixSelected, 0, foodMixSelected.Length);
    }

    private bool TryTakeFoodMix(int dose, bool[] ingredients)
    {
        if (pillEffectActive || FoodMixActive() || pillBlackoutActive ||
            ingredients == null || ingredients.Length != StoreFoodNames.Length ||
            dose < 0 || dose > 5) return false;
        var pillCount = drugInventory == null ? 0 : drugInventory.ownedCount;
        if (dose > pillCount) return false;
        var any = dose > 0;
        for (var i = 0; i < ingredients.Length; i++)
        {
            if (!ingredients[i]) continue;
            if (storeFoodInventory[i] <= 0) return false;
            any = true;
        }
        if (!any) return false;
        if (dose >= 5)
        {
            // The existing five-pill blackout remains a separate outcome.
            foodMixDialogOpen = false;
            return UsePills(dose);
        }
        for (var i = 0; i < ingredients.Length; i++)
        {
            activeFoodMix[i] = ingredients[i];
            if (ingredients[i]) storeFoodInventory[i]--;
        }
        foodMixRemainingDays = PlayerAlteredState.DefaultDurationGameDays;
        foodMixLastGameDay = economyGameClock.CurrentGameDay;
        if (dose > 0)
        {
            drugInventory.ownedCount -= dose;
            selectedPillUseCount = Mathf.Clamp(selectedPillUseCount, 1,
                Mathf.Max(1, drugInventory.ownedCount));
            ActivateAlteredState(dose);
        }
        foodMixDialogOpen = false;
        status = SettingsText("混合已服用", "MIX TAKEN");
        SaveCareerProgressImmediately();
        return true;
    }

    private void ClearFoodMix()
    {
        Array.Clear(activeFoodMix, 0, activeFoodMix.Length);
        foodMixRemainingDays = 0f;
    }

    private void UpdateFoodMixLifecycle()
    {
        var hasIngredient = false;
        for (var i = 0; i < activeFoodMix.Length; i++)
            hasIngredient |= activeFoodMix[i];
        if (!hasIngredient) return;
        if (foodMixRemainingDays <= 0f)
        {
            ClearFoodMix();
            return;
        }
        var day = Mathf.Max(0f, economyGameClock.CurrentGameDay);
        foodMixRemainingDays = Mathf.Max(0f,
            foodMixRemainingDays - Mathf.Max(0f, day - foodMixLastGameDay));
        foodMixLastGameDay = day;
        if (foodMixRemainingDays > 0f) return;
        ClearFoodMix();
        SaveCareerProgressImmediately();
    }

    private void DrawFoodMixDialog(Rect phone, float contentX,
        float contentWidth)
    {
        var panel = new Rect(contentX, phone.y + 174f,
            contentWidth, 443f);
        DrawPhoneInsetPanel(panel, new Color(.047f, .028f, .070f), false,
            false);
        GUI.color = beatLavender;
        GUI.Label(new Rect(panel.x + 12f, panel.y + 9f,
                panel.width - 24f, 30f),
            SettingsText("混合配方", "MIX INGREDIENTS"), phoneContactNameStyle);
        var sectionStyle = new GUIStyle(phoneNavStyle)
        {
            alignment = TextAnchor.MiddleLeft,
            fontSize = 12,
            fontStyle = FontStyle.Bold
        };
        GUI.color = new Color(.65f, .56f, .70f);
        GUI.Label(new Rect(panel.x + 12f, panel.y + 43f, 130f, 20f),
            SettingsText("基础药剂量", "BASE DOSE"), sectionStyle);
        var noteStyle = new GUIStyle(phoneNavStyle)
        {
            alignment = TextAnchor.MiddleCenter,
            fontSize = 10,
            fontStyle = FontStyle.BoldAndItalic,
            wordWrap = true
        };
        GUI.color = new Color(.38f, .27f, .47f);
        GUI.Label(new Rect(panel.x + panel.width - 101f, panel.y + 37f,
                88f, 70f),
            SettingsText("同样的东西\n不一样的感觉", "SAME STUFF\nDIFFERENT FEELING."),
            noteStyle);
        GUI.color = Color.white;
        var minus = new Rect(panel.x + 12f, panel.y + 68f, 35f, 33f);
        var plus = new Rect(panel.x + 104f, panel.y + 68f, 35f, 33f);
        if (DrawPhoneActionButton(minus, "−"))
            foodMixDose = Mathf.Max(0, foodMixDose - 1);
        DrawPhoneInsetPanel(new Rect(panel.x + 51f, panel.y + 68f, 49f, 33f),
            new Color(.075f, .055f, .09f), false, false);
        GUI.Label(new Rect(panel.x + 51f, panel.y + 69f, 49f, 31f),
            foodMixDose.ToString(), phoneButtonLabelStyle);
        if (DrawPhoneActionButton(plus, "+"))
            foodMixDose = Mathf.Min(Mathf.Min(5,
                    drugInventory == null ? 0 : drugInventory.ownedCount),
                foodMixDose + 1);
        var ownedPills = drugInventory == null ? 0 : drugInventory.ownedCount;
        GUI.Label(new Rect(panel.x + 146f, panel.y + 72f, 75f, 24f),
            SettingsText($"持有 {ownedPills}", $"OWNED {ownedPills}"),
            phoneNavStyle);

        GUI.color = new Color(.23f, .13f, .29f);
        GUI.DrawTexture(new Rect(panel.x + 12f, panel.y + 112f,
            panel.width - 24f, 1f), whiteTexture);
        GUI.color = new Color(.65f, .56f, .70f);
        GUI.Label(new Rect(panel.x + 12f, panel.y + 120f, 160f, 22f),
            SettingsText("材料", "INGREDIENTS"), sectionStyle);
        GUI.color = Color.white;

        if (foodMixArt == null)
            foodMixArt = Resources.Load<Texture2D>("UI/FoodMixReference");
        var cardGap = 8f;
        var cardWidth = (panel.width - 24f - cardGap * 2f) / 3f;
        for (var i = 0; i < foodMixSelected.Length; i++)
        {
            var column = i % 3;
            var row = i / 3;
            var card = new Rect(panel.x + 12f + column * (cardWidth + cardGap),
                panel.y + 146f + row * 96f, cardWidth, 90f);
            DrawFoodMixIngredientCard(card, i);
        }

        var hasIngredient = foodMixDose > 0;
        for (var i = 0; i < foodMixSelected.Length; i++)
            hasIngredient |= foodMixSelected[i];
        if (foodMixDose == 5)
        {
            GUI.color = warning;
            GUI.Label(new Rect(panel.x + 12f, panel.y + 338f,
                    panel.width - 24f, 18f),
                SettingsText("5 剂会昏睡，其他材料不会消耗",
                    "5 DOSES CAUSE BLACKOUT; ADDITIONS ARE NOT USED"),
                phoneNavStyle);
            GUI.color = Color.white;
        }
        var previous = GUI.enabled;
        GUI.enabled = previous && hasIngredient;
        if (DrawPhoneActionButton(new Rect(panel.x + 12f,
                panel.y + 357f, panel.width - 24f, 36f),
                SettingsText("确认服用", "TAKE MIX"), true))
            TryBeginFirstPersonSmokingSequence(foodMixDose, foodMixSelected);
        GUI.enabled = previous;
        if (DrawPhoneActionButton(new Rect(panel.x + 12f,
                panel.y + 399f, panel.width - 24f, 34f),
                SettingsText("取消", "CANCEL")))
            foodMixDialogOpen = false;
    }

    private void DrawFoodMixIngredientCard(Rect card, int index)
    {
        var owned = StoreFoodOwnedCount(index);
        var selected = foodMixSelected[index];
        var hovered = owned > 0 && card.Contains(Event.current.mousePosition);
        DrawPhoneInsetPanel(card,
            selected ? new Color(.13f, .07f, .17f)
                : new Color(.045f, .031f, .061f), hovered, false);
        if (selected)
        {
            GUI.color = beatLavender;
            GUI.DrawTexture(new Rect(card.x + 2f, card.y + 2f,
                card.width - 4f, 2f), whiteTexture);
        }
        if (foodMixArt != null)
        {
            GUI.color = owned > 0 ? Color.white : new Color(.42f, .42f, .46f);
            var art = new Rect(card.x + (card.width - 72f) * .5f,
                card.y + 3f, 72f, 64f);
            GUI.DrawTextureWithTexCoords(art, foodMixArt,
                FoodMixArtUv[index], true);
        }
        GUI.color = new Color(.17f, .10f, .22f);
        GUI.DrawTexture(new Rect(card.x + 3f, card.y + 67f,
            card.width - 6f, 1f), whiteTexture);
        GUI.color = owned > 0 ? Color.white : new Color(.49f, .44f, .52f);
        GUI.Label(new Rect(card.x + 3f, card.y + 68f,
                card.width - 6f, 18f),
            SettingsText(StoreFoodNames[index], StoreFoodNamesEnglish[index]),
            phoneNavStyle);
        GUI.color = owned > 0 ? beatLavender : new Color(.45f, .40f, .47f);
        GUI.Label(new Rect(card.x + card.width - 26f, card.y + 4f,
            21f, 16f), owned.ToString(), phoneNavStyle);
        GUI.color = Color.white;
        if (owned <= 0) return;
        if (hovered) UseHandCursor(card);
        if (UiButton(card, GUIContent.none, GUIStyle.none))
            foodMixSelected[index] = !selected;
    }
}
