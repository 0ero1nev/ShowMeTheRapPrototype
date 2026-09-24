using System;
using System.Collections.Generic;
using UnityEngine;

public sealed partial class ShowMeTheRapDemo
{
    private const int StoreDesktopItemsPerPage = 6;
    private const int StoreDesktopCategoryAll = 0;
    private const int StoreDesktopCategoryBeats = 1;
    private const int StoreDesktopCategoryVocals = 2;
    private const int StoreDesktopCategorySfx = 3;
    private const int StoreDesktopCategorySounds = 4;
    private const int StoreDesktopCategoryEffects = 5;
    private const int StoreDesktopCategoryGear = 6;
    private const int StoreDesktopCategoryOwned = 7;
    private const int StoreDesktopCategoryFood = 8;
    private const int StoreDesktopWaveformBars = 42;
    private const int StoreDesktopWaveformSampleCount = 1024;
    private static readonly string[] StoreDesktopCoverTemplateResources =
    {
        "UI/StoreCoverTemplates/NetworkNight",
        "UI/StoreCoverTemplates/SubwayCrown",
        "UI/StoreCoverTemplates/VocalShards",
        "UI/StoreCoverTemplates/VinylNoir",
        "UI/StoreCoverTemplates/ChromeHeart",
        "UI/StoreCoverTemplates/CloudSignal"
    };
    private readonly float[] storeDesktopWaveformSamples =
        new float[StoreDesktopWaveformSampleCount];
    private readonly float[] storeDesktopWaveformDisplay =
        new float[StoreDesktopWaveformBars];
    private readonly float[] storeDesktopWaveformTargets =
        new float[StoreDesktopWaveformBars];
    [NonSerialized] private Texture2D[] storeDesktopCoverTemplates;
    [NonSerialized] private MaterialVibeCatalog storeDesktopVibeCatalog;
    [NonSerialized] private bool storeDesktopVibeCatalogLoaded;
    private Vector2 storeDesktopPreviewScroll;
    private int storeDesktopPreviewScrollItem = -1;

    private static Rect StoreDesktopCategoryPanelRect()
    {
        return ReleaseDesktopRect(31f, 187f, 310f, 610f);
    }

    private static Rect StoreDesktopCatalogPanelRect()
    {
        return ReleaseDesktopRect(359f, 187f, 805f, 610f);
    }

    private static Rect StoreDesktopPreviewPanelRect()
    {
        return ReleaseDesktopRect(1180f, 187f, 375f, 610f);
    }

    private static Rect StoreDesktopStatusRect()
    {
        return ReleaseDesktopRect(18f, 814f, 1564f, 51f);
    }

    private void DrawStoreDesktop()
    {
        if (Event.current.type == EventType.KeyDown &&
            Event.current.keyCode == KeyCode.Escape)
        {
            Event.current.Use();
            CloseStoreDesktop();
            return;
        }

        var previousEnabled = GUI.enabled;
        var previousColor = GUI.color;
        var previousContentColor = GUI.contentColor;
        var previousMatrix = GUI.matrix;
        try
        {
            GUI.enabled = true;
            GUI.color = GUI.contentColor = Color.white;
            EnsureReleaseDesktopStyles();
            if (releaseForumPlateTexture != null)
                GUI.DrawTexture(ReleaseDesktopMonitorRect(), releaseForumPlateTexture,
                    ScaleMode.StretchToFill);
            else
                ReleaseDesktopFill(new Rect(0f, 0f, 1180f, 708f),
                    ReleaseDesktopInk);

            GUI.matrix = previousMatrix * ReleaseDesktopScreenMatrix();
            GUI.BeginGroup(new Rect(0f, 0f, 1180f, 708f));
            try
            {
                DrawStoreDesktopShell();
                var catalog = BuildStoreCatalogItems();
                DrawStoreDesktopToolbar(catalog);
                DrawStoreDesktopContent(catalog);
                DrawStoreDesktopStatus(catalog.Count);
            }
            finally
            {
                GUI.EndGroup();
            }
        }
        finally
        {
            GUI.matrix = previousMatrix;
            GUI.enabled = previousEnabled;
            GUI.color = previousColor;
            GUI.contentColor = previousContentColor;
        }
    }

    private void DrawStoreDesktopShell()
    {
        ReleaseDesktopFill(ReleaseDesktopRect(0f, 0f, 1600f, 900f),
            new Color(.025f, .018f, .065f));
        ReleaseDesktopPanel(ReleaseDesktopRect(10f, 17f, 1580f, 866f),
            new Color(.79f, .77f, .84f), new Color(.94f, .91f, .98f));
        ReleaseDesktopFill(ReleaseDesktopRect(17f, 25f, 1566f, 45f),
            ReleaseDesktopBlue);
        ReleaseDesktopLabel(ReleaseDesktopRect(32f, 25f, 700f, 45f),
            "UNDERGO STORE v1.02", releaseDesktopTitleBarText, Color.white);
        ReleaseDesktopLabel(ReleaseDesktopRect(760f, 25f, 360f, 45f),
            internetStudioActive ? "• NET MARKET / ONLINE" : "• LOCAL / OFFLINE",
            releaseDesktopTitleBarSmall, Color.white);
        ReleaseDesktopLabel(ReleaseDesktopRect(1328f, 25f, 190f, 45f),
            DateTime.Now.ToString("hh:mm tt"), releaseDesktopTitleBarSmall,
            Color.white);
        if (ReleaseDesktopButton(ReleaseDesktopRect(1540f, 31f, 36f, 27f),
                "×", true))
            CloseStoreDesktop();

        ReleaseDesktopFill(ReleaseDesktopRect(18f, 70f, 1564f, 48f),
            new Color(.87f, .85f, .89f));
        var foodSelected = storeCategory == StoreDesktopCategoryFood ||
                           IsStoreFoodIndex(storeSelectedItem);
        ReleaseDesktopLabel(ReleaseDesktopRect(35f, 73f, 700f, 39f),
            foodSelected
                ? SettingsText("目录(C)　购买(B)　帮助(H)",
                    "CATALOG(C)   BUY(B)   HELP(H)")
                : SettingsText("目录(C)　试听(P)　购买(B)　帮助(H)",
                    "CATALOG(C)   PREVIEW(P)   BUY(B)   HELP(H)"),
            releaseDesktopSmall);
    }

    private void DrawStoreDesktopToolbar(List<int> catalog)
    {
        ReleaseDesktopPanel(ReleaseDesktopRect(31f, 132f, 655f, 41f),
            Color.white, new Color(.34f, .27f, .43f));
        ReleaseDesktopLabel(ReleaseDesktopRect(44f, 132f, 94f, 41f),
            SettingsText("搜索", "SEARCH"), releaseDesktopSmall);

        var searchRect = ReleaseDesktopRect(139f, 137f, 450f, 31f);
        var searchStyle = new GUIStyle(GUI.skin.textField)
        {
            font = releaseDesktopText.font,
            fontSize = 14,
            alignment = TextAnchor.MiddleLeft,
            clipping = TextClipping.Clip,
            padding = new RectOffset(7, 7, 2, 2)
        };
        var nextSearch = GUI.TextField(searchRect, storeSearch ?? "", 48,
            searchStyle);
        if (!string.Equals(nextSearch, storeSearch, StringComparison.Ordinal))
        {
            storeSearch = nextSearch;
            storePage = 0;
            storeSelectedItem = -1;
        }
        if (ReleaseDesktopButton(ReleaseDesktopRect(600f, 137f, 72f, 31f),
                SettingsText("清除", "CLEAR"), !string.IsNullOrEmpty(storeSearch)))
        {
            storeSearch = "";
            storePage = 0;
            storeSelectedItem = -1;
            GUI.FocusControl(null);
        }

        ReleaseDesktopLabel(ReleaseDesktopRect(712f, 132f, 440f, 41f),
            SettingsText($"本章可用商品 {catalog.Count} 件",
                $"{catalog.Count} VERIFIED ITEMS IN THIS CHAPTER"),
            releaseDesktopSmall);
        ReleaseDesktopPanel(ReleaseDesktopRect(1196f, 132f, 359f, 41f),
            new Color(.77f, .73f, .83f), new Color(.34f, .27f, .43f));
        var oldAlignment = releaseDesktopHeading.alignment;
        releaseDesktopHeading.alignment = TextAnchor.MiddleCenter;
        ReleaseDesktopLabel(ReleaseDesktopRect(1196f, 132f, 359f, 41f),
            SettingsText($"余额  ¥{cash}", $"BALANCE  ¥{cash}"),
            releaseDesktopHeading, ReleaseDesktopBlue);
        releaseDesktopHeading.alignment = oldAlignment;
    }

    private void DrawStoreDesktopContent(List<int> catalog)
    {
        var filtered = FilterStoreCatalogItems(catalog);
        var pageCount = Mathf.Max(1,
            Mathf.CeilToInt(filtered.Count / (float)StoreDesktopItemsPerPage));
        storePage = Mathf.Clamp(storePage, 0, pageCount - 1);

        if (storeSelectedItem < 0 || !filtered.Contains(storeSelectedItem))
            storeSelectedItem = filtered.Count > 0 ? filtered[0] : -1;

        DrawStoreDesktopCategories(catalog);
        DrawStoreDesktopCatalog(filtered, pageCount);
        DrawStoreDesktopPreview(storeSelectedItem);
    }

    private void DrawStoreDesktopCategories(List<int> catalog)
    {
        var panel = StoreDesktopCategoryPanelRect();
        ReleaseDesktopPanel(panel, ReleaseDesktopPaper,
            new Color(.34f, .27f, .43f));
        ReleaseDesktopLabel(ReleaseDesktopRect(48f, 199f, 270f, 35f),
            SettingsText("商品目录", "CATALOG"), releaseDesktopHeading,
            ReleaseDesktopBlue);

        var labels = new[]
        {
            SettingsText("全部", "ALL"),
            SettingsText("Beat", "BEATS"),
            SettingsText("人声", "VOCALS"),
            SettingsText("音效", "SFX"),
            SettingsText("音色", "SOUNDS"),
            SettingsText("效果器", "EFFECTS"),
            SettingsText("行头", "GEAR"),
            SettingsText("已拥有", "OWNED"),
            SettingsText("食物", "FOOD")
        };
        for (var category = 0; category < labels.Length; category++)
        {
            if (category == StoreDesktopCategoryFood && !StoreFoodUnlocked())
                continue;
            var count = StoreDesktopCategoryCount(catalog, category);
            var row = ReleaseDesktopRect(48f, 246f + category * 34f, 276f, 31f);
            var label = $"{labels[category]}   {count}";
            DrawStoreDesktopCategoryRow(row, label,
                category == storeCategory,
                count > 0 || category == StoreDesktopCategoryAll,
                category);
        }

        ReleaseDesktopPanel(ReleaseDesktopRect(48f, 558f, 276f, 174f),
            new Color(.77f, .74f, .82f), new Color(.52f, .46f, .60f));
        ReleaseDesktopLabel(ReleaseDesktopRect(62f, 569f, 246f, 29f),
            SettingsText("货架规则", "SHELF RULES"), releaseDesktopSmall,
            ReleaseDesktopBlue);
        var noteStyle = new GUIStyle(releaseDesktopTiny)
        {
            wordWrap = true,
            alignment = TextAnchor.UpperLeft,
            clipping = TextClipping.Clip
        };
        ReleaseDesktopLabel(ReleaseDesktopRect(62f, 604f, 246f, 111f),
            SettingsText(
                "• 缺失音轨自动下架\n• 短音频仅作为音效上架\n• 同源重复 Beat 只保留一份",
                "• MISSING TRACKS ARE HIDDEN\n• SHORT AUDIO IS LISTED AS SFX\n• DUPLICATE AUDIO IS LISTED ONCE"),
            noteStyle, new Color(.25f, .20f, .32f));
    }

    private void DrawStoreDesktopCategoryRow(Rect rect, string label,
        bool selected, bool enabled, int category)
    {
        var baseColor = selected ? new Color(.28f, .10f, .63f) :
            enabled ? new Color(.85f, .83f, .89f) : new Color(.75f, .73f, .78f);
        var hovered = enabled && rect.Contains(Event.current.mousePosition);
        ReleaseDesktopPanel(rect,
            hovered ? Color.Lerp(baseColor, Color.white, .18f) : baseColor,
            selected ? ReleaseDesktopBlue : new Color(.52f, .46f, .60f));
        ReleaseDesktopLabel(new Rect(rect.x + 15f, rect.y, rect.width - 30f,
                rect.height), label, releaseDesktopSmall,
            selected ? Color.white : enabled ? ReleaseDesktopInk :
                new Color(.45f, .41f, .49f));
        if (hovered) UseHandCursor(rect);
        var previous = GUI.enabled;
        GUI.enabled = enabled;
        if (UiButton(rect, GUIContent.none, GUIStyle.none))
        {
            if (category == StoreDesktopCategoryFood)
                StopStoreMixerBeatPreview();
            storeCategory = category;
            storePage = 0;
            storeSelectedItem = -1;
        }
        GUI.enabled = previous;
    }

    private void DrawStoreDesktopCatalog(List<int> filtered, int pageCount)
    {
        var panel = StoreDesktopCatalogPanelRect();
        ReleaseDesktopPanel(panel, ReleaseDesktopPaper,
            new Color(.34f, .27f, .43f));
        ReleaseDesktopLabel(ReleaseDesktopRect(378f, 199f, 430f, 35f),
            SettingsText("地下货架", "UNDERGROUND SHELF"), releaseDesktopHeading,
            ReleaseDesktopBlue);

        var first = storePage * StoreDesktopItemsPerPage;
        var last = Mathf.Min(first + StoreDesktopItemsPerPage, filtered.Count);
        if (filtered.Count == 0)
        {
            var emptyStyle = new GUIStyle(releaseDesktopText)
            {
                alignment = TextAnchor.MiddleCenter,
                wordWrap = true
            };
            ReleaseDesktopLabel(ReleaseDesktopRect(405f, 350f, 710f, 150f),
                SettingsText("没有匹配的商品。\n换个关键词，或回到“全部”。",
                    "NO MATCHING ITEMS.\nTRY ANOTHER SEARCH OR RETURN TO ALL."),
                emptyStyle, new Color(.36f, .31f, .43f));
        }
        for (var visible = first; visible < last; visible++)
        {
            var local = visible - first;
            var column = local % 3;
            var row = local / 3;
            var card = ReleaseDesktopRect(378f + column * 257f,
                247f + row * 266f, 244f, 251f);
            DrawStoreDesktopProductCard(card, filtered[visible]);
        }

        var previousRect = ReleaseDesktopRect(884f, 754f, 75f, 31f);
        var nextRect = ReleaseDesktopRect(1065f, 754f, 75f, 31f);
        if (ReleaseDesktopButton(previousRect, "←", storePage > 0))
        {
            storePage--;
            storeSelectedItem = filtered[storePage * StoreDesktopItemsPerPage];
        }
        ReleaseDesktopLabel(ReleaseDesktopRect(965f, 754f, 94f, 31f),
            $"{storePage + 1} / {pageCount}", releaseDesktopSmall,
            ReleaseDesktopInk);
        if (ReleaseDesktopButton(nextRect, "→", storePage < pageCount - 1))
        {
            storePage++;
            var selected = storePage * StoreDesktopItemsPerPage;
            if (selected < filtered.Count) storeSelectedItem = filtered[selected];
        }
    }

    private void DrawStoreDesktopProductCard(Rect rect, int storeIndex)
    {
        if (IsStoreFoodIndex(storeIndex))
        {
            DrawStoreFoodCard(rect, storeIndex - storeNames.Length);
            return;
        }
        var selected = storeIndex == storeSelectedItem;
        var hovered = rect.Contains(Event.current.mousePosition);
        var owned = storePurchased[storeIndex];
        var fill = selected ? new Color(.78f, .73f, .88f) :
            hovered ? new Color(.91f, .89f, .94f) : Color.white;
        ReleaseDesktopPanel(rect, fill,
            selected ? ReleaseDesktopBlue : new Color(.52f, .46f, .60f));

        var cover = StoreDesktopProductCoverRect(rect);
        DrawStoreDesktopCover(cover, storeIndex, false);
        if (storeIndex == StoreVoiceChangerIndex && !owned)
        {
            var badge = new Rect(cover.xMax - 45f, cover.y + 6f, 39f, 19f);
            ReleaseDesktopFill(badge, beatRose);
            ReleaseDesktopLabel(badge, "NEW", releaseDesktopTiny,
                Color.white);
        }

        var displayName = StoreDisplayName(storeIndex);
        var nameRect = StoreDesktopProductNameRect(rect);
        var nameStyle = new GUIStyle(releaseDesktopSmall)
        {
            fontStyle = FontStyle.Bold,
            wordWrap = true,
            alignment = TextAnchor.UpperLeft,
            clipping = TextClipping.Clip
        };
        for (var fontSize = nameStyle.fontSize; fontSize > 10; fontSize--)
        {
            nameStyle.fontSize = fontSize;
            if (nameStyle.CalcHeight(new GUIContent(displayName),
                    nameRect.width) <= nameRect.height) break;
        }
        ReleaseDesktopLabel(nameRect, displayName, nameStyle,
            ReleaseDesktopInk);
        var cardMetaRect = StoreDesktopProductMetaRect(rect);
        if (StoreDesktopHasCreativeMeta(storeIndex))
        {
            var rowHeight = (cardMetaRect.height - 2f) * .5f;
            var styleRect = new Rect(cardMetaRect.x, cardMetaRect.y,
                cardMetaRect.width, rowHeight);
            var moodRect = new Rect(cardMetaRect.x,
                styleRect.yMax + 2f, cardMetaRect.width, rowHeight);
            var styleMeta = StoreDesktopStyleMeta(storeIndex);
            var moodMeta = StoreDesktopMoodMeta(storeIndex);
            ReleaseDesktopLabel(styleRect, styleMeta,
                FitStoreSingleLineStyle(releaseDesktopTiny, styleRect,
                    styleMeta, 8, 0), ReleaseDesktopBlue);
            ReleaseDesktopLabel(moodRect, moodMeta,
                FitStoreSingleLineStyle(releaseDesktopTiny, moodRect,
                    moodMeta, 8, 0), new Color(.36f, .25f, .48f));
        }
        else if (StoreDesktopIsGear(storeIndex))
        {
            var rowHeight = (cardMetaRect.height - 2f) * .5f;
            var categoryRect = new Rect(cardMetaRect.x, cardMetaRect.y,
                cardMetaRect.width, rowHeight);
            var effectRect = new Rect(cardMetaRect.x,
                categoryRect.yMax + 2f, cardMetaRect.width, rowHeight);
            var categoryMeta = StoreDesktopItemMeta(storeIndex);
            var effectMeta = StoreDesktopGearEffectMeta(storeIndex);
            ReleaseDesktopLabel(categoryRect, categoryMeta,
                FitStoreSingleLineStyle(releaseDesktopTiny, categoryRect,
                    categoryMeta, 8, 0), new Color(.34f, .28f, .42f));
            ReleaseDesktopLabel(effectRect, effectMeta,
                FitStoreSingleLineStyle(releaseDesktopTiny, effectRect,
                    effectMeta, 8, 0), ReleaseDesktopBlue);
        }
        else
        {
            var itemMeta = StoreDesktopItemMeta(storeIndex);
            ReleaseDesktopLabel(cardMetaRect, itemMeta,
                FitStoreSingleLineStyle(releaseDesktopTiny, cardMetaRect,
                    itemMeta, 8, 0), new Color(.34f, .28f, .42f));
        }

        var priceText = owned && StoreDesktopIsGear(storeIndex)
            ? gearEquipped[storeIndex - StoreGearStartIndex]
                ? SettingsText("已装备", "EQUIPPED")
                : SettingsText("已拥有 · 未装备", "OWNED · UNEQUIPPED")
            : owned ? SettingsText("已拥有", "OWNED") :
                $"¥{storePrices[storeIndex]}";
        ReleaseDesktopLabel(StoreDesktopProductPriceRect(rect), priceText,
            releaseDesktopSmall,
            owned ? new Color(.16f, .40f, .19f) : ReleaseDesktopBlue);

        if (hovered) UseHandCursor(rect);
        if (UiButton(rect, GUIContent.none, GUIStyle.none))
            storeSelectedItem = storeIndex;
    }

    private static Rect StoreDesktopProductCoverRect(Rect rect)
    {
        // Leave enough vertical room for three-line localized product names.
        return new Rect(rect.x + 8f, rect.y + 8f, rect.width - 16f,
            rect.height * .39f);
    }

    private static Rect StoreDesktopProductNameRect(Rect rect)
    {
        var cover = StoreDesktopProductCoverRect(rect);
        var meta = StoreDesktopProductMetaRect(rect);
        return new Rect(rect.x + 10f, cover.yMax + 6f,
            rect.width - 20f, Mathf.Max(0f, meta.y - cover.yMax - 10f));
    }

    private static Rect StoreDesktopProductMetaRect(Rect rect)
    {
        return new Rect(rect.x + 10f, rect.yMax - 62f,
            rect.width - 20f, 32f);
    }

    private static Rect StoreDesktopProductPriceRect(Rect rect)
    {
        return new Rect(rect.x + 10f, rect.yMax - 27f,
            rect.width - 20f, 21f);
    }

    private void DrawStoreDesktopPreview(int storeIndex)
    {
        if (IsStoreFoodIndex(storeIndex))
        {
            DrawStoreFoodPreview(storeIndex - storeNames.Length);
            return;
        }
        var panel = StoreDesktopPreviewPanelRect();
        ReleaseDesktopPanel(panel, new Color(.80f, .78f, .85f),
            new Color(.34f, .27f, .43f));
        ReleaseDesktopLabel(ReleaseDesktopRect(1198f, 199f, 335f, 35f),
            SettingsText("试听台", "PREVIEW DECK"), releaseDesktopHeading,
            ReleaseDesktopBlue);

        if (storeIndex < 0 || storeIndex >= storeNames.Length)
        {
            ReleaseDesktopLabel(ReleaseDesktopRect(1210f, 390f, 315f, 90f),
                SettingsText("从货架选择一件商品", "SELECT AN ITEM FROM THE SHELF"),
                releaseDesktopSmall, new Color(.40f, .35f, .46f));
            return;
        }

        if (storeDesktopPreviewScrollItem != storeIndex)
        {
            storeDesktopPreviewScrollItem = storeIndex;
            storeDesktopPreviewScroll = Vector2.zero;
        }

        var viewport = ReleaseDesktopRect(1196f, 239f, 347f, 542f);
        // The preview copy is localized and some product names wrap to more
        // than one line. Keep enough scrollable room for the measured text
        // layout below instead of clipping the last controls when it expands.
        var content = ReleaseDesktopRect(0f, 0f, 326f, 680f);
        storeDesktopPreviewScroll = GUI.BeginScrollView(viewport,
            storeDesktopPreviewScroll, content, false, true,
            GUIStyle.none, GUI.skin.verticalScrollbar);
        try
        {
            DrawStoreDesktopPreviewScrollableContent(storeIndex);
        }
        finally
        {
            GUI.EndScrollView();
        }
    }

    private void DrawStoreDesktopPreviewScrollableContent(int storeIndex)
    {
        var cover = ReleaseDesktopRect(0f, 0f, 326f, 160f);
        DrawStoreDesktopCover(cover, storeIndex, true);
        var verticalGap = ReleaseDesktopRect(0f, 0f, 0f, 4f).height;
        var titleStyle = new GUIStyle(releaseDesktopSmall)
        {
            fontStyle = FontStyle.Bold,
            wordWrap = true,
            alignment = TextAnchor.UpperLeft,
            clipping = TextClipping.Clip
        };
        var displayName = StoreDisplayName(storeIndex);
        var titleRect = ReleaseDesktopRect(0f, 169f, 326f, 34f);
        titleRect.height = Mathf.Max(titleRect.height,
            titleStyle.CalcHeight(new GUIContent(displayName), titleRect.width));
        ReleaseDesktopLabel(titleRect, displayName, titleStyle,
            ReleaseDesktopInk);
        var descriptionStyle = new GUIStyle(releaseDesktopTiny)
        {
            wordWrap = true,
            alignment = TextAnchor.UpperLeft,
            clipping = TextClipping.Clip
        };
        var description = StoreDisplayDescription(storeIndex);
        var descriptionRect = ReleaseDesktopRect(0f, 0f, 326f, 65f);
        descriptionRect.y = titleRect.yMax + verticalGap;
        descriptionRect.height = Mathf.Max(descriptionRect.height,
            descriptionStyle.CalcHeight(new GUIContent(description),
                descriptionRect.width));
        ReleaseDesktopLabel(descriptionRect, description, descriptionStyle,
            new Color(.29f, .24f, .37f));

        var detailsRect = ReleaseDesktopRect(0f, 0f, 326f, 113f);
        detailsRect.y = descriptionRect.yMax +
            ReleaseDesktopRect(0f, 0f, 0f, 8f).height;

        if (IsStoreMelodyInstrument(storeIndex))
            DrawStoreDesktopTimbreGrade(detailsRect, storeIndex);
        else if (StoreDesktopCanPreview(storeIndex))
            DrawStoreDesktopVibeTopThree(detailsRect, storeIndex);
        else
        {
            var metaRect = new Rect(detailsRect.x, detailsRect.y,
                detailsRect.width,
                ReleaseDesktopRect(0f, 0f, 0f, 20f).height);
            ReleaseDesktopLabel(metaRect,
                StoreDesktopItemMeta(storeIndex), releaseDesktopTiny,
                new Color(.34f, .28f, .42f));
            if (StoreDesktopIsGear(storeIndex))
            {
                var effectRect = metaRect;
                effectRect.y += ReleaseDesktopRect(0f, 0f, 0f, 24f).height;
                ReleaseDesktopLabel(effectRect,
                    StoreDesktopGearEffectMeta(storeIndex), releaseDesktopTiny,
                    ReleaseDesktopBlue);
            }
        }
        var waveformRect = ReleaseDesktopRect(0f, 0f, 326f, 56f);
        waveformRect.y = detailsRect.yMax +
            ReleaseDesktopRect(0f, 0f, 0f, 10f).height;
        DrawStoreDesktopWaveform(waveformRect, storeIndex);
        var progressRect = ReleaseDesktopRect(0f, 0f, 326f, 20f);
        progressRect.y = waveformRect.yMax +
            ReleaseDesktopRect(0f, 0f, 0f, 5f).height;
        DrawStoreDesktopPreviewProgress(progressRect, storeIndex);

        var canPreview = StoreDesktopCanPreview(storeIndex);
        var previewText = !canPreview
            ? SettingsText("无音频预览", "NO PREVIEW")
            : StoreDesktopItemPreviewing(storeIndex)
                ? SettingsText("停止试听", "STOP PREVIEW")
                : SettingsText("试听", "PREVIEW");
        var previewButtonRect = ReleaseDesktopRect(0f, 0f, 155f, 51f);
        previewButtonRect.y = progressRect.yMax +
            ReleaseDesktopRect(0f, 0f, 0f, 10f).height;
        if (ReleaseDesktopButton(previewButtonRect, previewText, canPreview))
            PreviewStoreDesktopItem(storeIndex);

        var actionEnabled = StoreDesktopPrimaryActionEnabled(storeIndex);
        var actionButtonRect = ReleaseDesktopRect(171f, 0f, 155f, 51f);
        actionButtonRect.y = previewButtonRect.y;
        if (ReleaseDesktopButton(actionButtonRect,
                StoreDesktopPrimaryActionText(storeIndex), actionEnabled,
                actionEnabled ? new Color(.73f, .68f, .82f) : (Color?)null))
            ActivateStoreDesktopItem(storeIndex);
    }

    private void DrawStoreDesktopVibeTopThree(Rect rect, int storeIndex)
    {
        var profile = StoreDesktopVibeProfile(storeIndex);
        var scaleX = rect.width / 326f;
        var scaleY = rect.height / 113f;
        // Store entries are source materials, not finished songs, so they do
        // not receive a genre label. Only show the material's Vibe profile.
        ReleaseDesktopLabel(new Rect(rect.x + 9f * scaleX, rect.y,
                rect.width - 18f * scaleX,
                14f * scaleY), SettingsText("VIBE", "VIBE"),
            new GUIStyle(releaseDesktopTiny)
            {
                alignment = TextAnchor.MiddleLeft
            }, new Color(.60f, .52f, .72f));

        if (profile == null)
        {
            ReleaseDesktopLabel(new Rect(rect.x, rect.y + 20f * scaleY,
                    rect.width, 85f * scaleY),
                SettingsText("此商品没有音频 Vibe 数据", "NO AUDIO VIBE DATA"),
                releaseDesktopTiny, new Color(.38f, .32f, .45f));
            return;
        }

        var top = StoreDesktopTopVibeIndices(profile);
        for (var rank = 0; rank < top.Length; rank++)
        {
            var value = StoreDesktopVibeValue(profile, top[rank]);
            var row = new Rect(rect.x,
                rect.y + (20f + rank * 25f) * scaleY,
                rect.width, 22f * scaleY);
            ReleaseDesktopPanel(row, new Color(.70f, .65f, .79f),
                new Color(.29f, .17f, .47f));
            ReleaseDesktopFill(new Rect(row.x + 2f * scaleX,
                    row.y + 2f * scaleY,
                    Mathf.Max(0f, (row.width - 4f * scaleX) * value / 100f),
                    row.height - 4f * scaleY),
                rank == 0 ? new Color(.43f, .20f, .72f) :
                    new Color(.54f, .34f, .76f));
            var labelStyle = new GUIStyle(releaseDesktopTiny)
            {
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleLeft
            };
            var scoreStyle = new GUIStyle(labelStyle)
            {
                alignment = TextAnchor.MiddleRight
            };
            ReleaseDesktopLabel(new Rect(row.x + 9f * scaleX, row.y,
                    row.width - 75f * scaleX, row.height),
                StoreDesktopVibeLabel(top[rank]), labelStyle, Color.white);
            ReleaseDesktopLabel(new Rect(row.x + row.width - 72f * scaleX,
                    row.y, 62f * scaleX, row.height),
                $"{Mathf.RoundToInt(value)}/100",
                scoreStyle, Color.white);
        }
    }

    // Melody timbres show only their quality grade — the hidden vibe
    // identity is deliberately not revealed as numbers (V2/V3 timbre
    // rework: the grade is the player-facing truth).
    private void DrawStoreDesktopTimbreGrade(Rect rect, int storeIndex)
    {
        var instrumentIndex = StoreMelodyInstrumentIndex(storeIndex);
        var quality = instrumentIndex >= 0 &&
                      instrumentIndex < melodyInstrumentTimbres.Length
            ? melodyInstrumentTimbres[instrumentIndex].timbreQuality
            : 55;
        var grade = MelodyTimbreVibePolicy.GradeFor(quality);
        var gradeLabel = grade == MelodyTimbreGrade.Premium
            ? SettingsText("高级音色", "PREMIUM TIMBRE")
            : grade == MelodyTimbreGrade.Quality
                ? SettingsText("不错音色", "GOOD TIMBRE")
                : SettingsText("普通音色", "STANDARD TIMBRE");

        var headerHeight = ReleaseDesktopRect(0f, 0f, 0f, 22f).height;
        ReleaseDesktopFill(new Rect(rect.x, rect.y, rect.width, headerHeight),
            new Color(.20f, .10f, .38f));
        var headerStyle = new GUIStyle(releaseDesktopTiny)
        {
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleLeft
        };
        ReleaseDesktopLabel(new Rect(rect.x + 9f,
                rect.y, rect.width - 18f, headerHeight),
            SettingsText("音色等级", "TIMBRE GRADE"), headerStyle,
            Color.white);

        var row = new Rect(rect.x, rect.y + headerHeight + 6f,
            rect.width - 0f,
            ReleaseDesktopRect(0f, 0f, 0f, 30f).height);
        row.x += 9f;
        row.width -= 18f;
        ReleaseDesktopPanel(row, new Color(.70f, .65f, .79f),
            new Color(.29f, .17f, .47f));
        var gradeStyle = new GUIStyle(releaseDesktopTiny)
        {
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleCenter
        };
        gradeStyle.normal.textColor = Color.white;
        ReleaseDesktopLabel(row, gradeLabel, gradeStyle, Color.white);
    }

    private VibeProfile StoreDesktopVibeProfile(int storeIndex)    {
        if (!StoreDesktopCanPreview(storeIndex)) return null;

        var musicFileId = StoreDesktopVibeMusicFileId(storeIndex);
        var ownedFile = string.IsNullOrEmpty(musicFileId)
            ? null : FindMusicFile(musicFileId);
        if (ownedFile?.vibeProfile != null)
            return StoreDesktopHasCreativeMeta(storeIndex)
                ? StoreDesktopAuthoredVibeProfile(ownedFile, storeIndex)
                : ownedFile.vibeProfile.Clone();

        // Preview store audio with the same authored metadata that will be
        // persisted after purchase. Otherwise buying an item changes its
        // apparent Vibe because the old preview path only inferred values from
        // catalog copy and marketing labels.
        if (IsStoreMixerBeatIndex(storeIndex))
        {
            var slot = StoreMixerBeatSlot(storeIndex);
            if (slot >= 0)
            {
                var previewFile = new MusicFileData
                {
                    id = musicFileId,
                    generation = 0
                };
                PopulateStoreMixerBeatMetadata(previewFile, storeIndex, slot);
                return previewFile.vibeProfile?.Clone();
            }
        }

        var resourcePath = StoreDesktopVibeResourcePath(storeIndex);
        var record = StoreDesktopMaterialVibeCatalog()
            ?.FindByResourcePath(resourcePath);
        var catalogProfile = record?.vibeProfile?.Clone();

        var type = StoreDesktopVibeMusicFileType(storeIndex);
        var material = new MusicFileData
        {
            type = type,
            displayName = StoreDisplayName(storeIndex),
            tags = new List<string>()
        };
        var classification = StoreDesktopHasCreativeMeta(storeIndex)
            ? StoreDesktopStyleTag(storeIndex, true) + " " +
              StoreDesktopMoodTag(storeIndex, true)
            : resourcePath + " " + StoreDisplayDescription(storeIndex);
        float confidence;
        bool existingDna;
        var resolved = VibeProfileResolver.ResolveMaterialVibe(material,
            classification, material.displayName, out confidence,
            out existingDna);
        var preview = StoreDesktopMergeVibeProfiles(catalogProfile, resolved);
        return StoreDesktopHasCreativeMeta(storeIndex)
            ? StoreVibeBalancePolicy.Balance(preview,
                StoreDesktopStyleTag(storeIndex, true),
                StoreDesktopMoodTag(storeIndex, true), type)
            : preview;
    }

    private static VibeProfile StoreDesktopAuthoredVibeProfile(
        MusicFileData material, int storeIndex)
    {
        var classification = StoreDesktopStyleTag(storeIndex, true) + " " +
                             StoreDesktopMoodTag(storeIndex, true);
        var measured = VibeProfileResolver.ResolveAuthoredStoreVibe(material,
            classification);
        return StoreVibeBalancePolicy.Balance(measured,
            StoreDesktopStyleTag(storeIndex, true),
            StoreDesktopMoodTag(storeIndex, true), material.type);
    }

    private MaterialVibeCatalog StoreDesktopMaterialVibeCatalog()
    {
        if (storeDesktopVibeCatalogLoaded) return storeDesktopVibeCatalog;
        storeDesktopVibeCatalogLoaded = true;
        var catalogAsset = Resources.Load<TextAsset>(
            "Data/MaterialVibeCatalog");
        if (catalogAsset != null)
            storeDesktopVibeCatalog = JsonUtility.FromJson<MaterialVibeCatalog>(
                catalogAsset.text);
        return storeDesktopVibeCatalog;
    }

    private string StoreDesktopVibeMusicFileId(int storeIndex)
    {
        if (IsStoreMixerBeatIndex(storeIndex))
        {
            var slot = StoreMixerBeatSlot(storeIndex);
            return slot >= 0 ? $"store_mixer_beat_{slot + 1:00}" : "";
        }
        if (storeIndex == StoreBackboardBeatIndex)
            return StoreBackboardBeatMusicFileId;
        if (storeIndex == StoreCatVocalizerIndex)
            return StoreCatVocalizerMusicFileId;
        if (storeIndex == StoreGrumpyCatVocalizerIndex)
            return StoreGrumpyCatVocalizerMusicFileId;
        if (storeIndex == StoreOiiaVocalizerIndex)
            return StoreOiiaVocalizerMusicFileId;
        if (storeIndex == StoreDogVocalizerIndex)
            return StoreDogVocalizerMusicFileId;
        return "";
    }

    private string StoreDesktopVibeResourcePath(int storeIndex)
    {
        if (IsStoreMixerBeatIndex(storeIndex))
        {
            var slot = StoreMixerBeatSlot(storeIndex);
            return slot >= 0 && slot < storeMixerBeatResources.Length
                ? storeMixerBeatResources[slot] : "";
        }
        if (storeIndex == StoreBackboardBeatIndex)
            return "Audio/Beats/BackboardBeatLoop1";
        if (storeIndex == StoreFahMelodyIndex)
            return "Audio/Instruments/Fah";
        if (storeIndex == StoreCatVocalizerIndex)
            return StoreCatVocalizerResource;
        if (storeIndex == StoreGrumpyCatVocalizerIndex)
            return StoreGrumpyCatVocalizerResource;
        if (storeIndex == StoreOiiaVocalizerIndex)
            return StoreOiiaVocalizerResource;
        if (storeIndex == StoreDogVocalizerIndex)
            return StoreDogVocalizerResource;
        return "";
    }

    private static MusicFileType StoreDesktopVibeMusicFileType(int storeIndex)
    {
        if (IsStoreMixerBeatIndex(storeIndex))
            return StoreMixerMusicFileType(storeIndex);
        if (storeIndex == StoreBackboardBeatIndex) return MusicFileType.Beat;
        if (storeIndex == StoreStartup1995BellIndex ||
            storeIndex == StoreFahMelodyIndex) return MusicFileType.Instrument;
        return MusicFileType.SFX;
    }

    private static VibeProfile StoreDesktopMergeVibeProfiles(
        VibeProfile first, VibeProfile second)
    {
        if (first == null) return second?.Clone();
        if (second == null) return first.Clone();
        return new VibeProfile
        {
            emotional = Mathf.Max(first.emotional, second.emotional),
            dreamy = Mathf.Max(first.dreamy, second.dreamy),
            dark = Mathf.Max(first.dark, second.dark),
            energetic = Mathf.Max(first.energetic, second.energetic),
            aggressive = Mathf.Max(first.aggressive, second.aggressive),
            catchy = Mathf.Max(first.catchy, second.catchy),
            digital = Mathf.Max(first.digital, second.digital),
            oldSchool = Mathf.Max(first.oldSchool, second.oldSchool)
        };
    }

    private static int[] StoreDesktopTopVibeIndices(VibeProfile profile)
    {
        var ranked = new[] { 0, 1, 2, 3, 4, 5, 6, 7 };
        if (profile == null) return new[] { 0, 1, 2 };
        for (var rank = 0; rank < 3; rank++)
        {
            for (var candidate = rank + 1; candidate < ranked.Length;
                 candidate++)
            {
                if (StoreDesktopVibeValue(profile, ranked[candidate]) <=
                    StoreDesktopVibeValue(profile, ranked[rank])) continue;
                var previous = ranked[rank];
                ranked[rank] = ranked[candidate];
                ranked[candidate] = previous;
            }
        }
        return new[] { ranked[0], ranked[1], ranked[2] };
    }

    private static float StoreDesktopVibeValue(VibeProfile profile, int index)
    {
        if (profile == null) return 0f;
        switch (index)
        {
            case 0: return profile.emotional;
            case 1: return profile.dreamy;
            case 2: return profile.dark;
            case 3: return profile.energetic;
            case 4: return profile.aggressive;
            case 5: return profile.catchy;
            case 6: return profile.digital;
            case 7: return profile.oldSchool;
            default: return 0f;
        }
    }

    private string StoreDesktopVibeLabel(int index)
    {
        switch (index)
        {
            case 0: return SettingsText("情绪感", "EMOTIONAL");
            case 1: return SettingsText("梦幻", "DREAMY");
            case 2: return SettingsText("阴暗", "DARK");
            case 3: return SettingsText("能量", "ENERGETIC");
            case 4: return SettingsText("攻击性", "AGGRESSIVE");
            case 5: return SettingsText("抓耳", "CATCHY");
            case 6: return SettingsText("数码感", "DIGITAL");
            case 7: return SettingsText("复古感", "OLD SCHOOL");
            default: return "VIBE";
        }
    }

    private void DrawStoreDesktopCover(Rect rect, int storeIndex, bool large)
    {
        var coverTexture = StoreDesktopCoverTemplate(storeIndex);
        if (coverTexture != null)
        {
            GUI.DrawTexture(rect, coverTexture, ScaleMode.ScaleAndCrop, false);
            // The generated templates already reserve this area. A restrained
            // overlay keeps every runtime title readable after wide card crops.
            ReleaseDesktopFill(new Rect(rect.x, rect.y, rect.width * .48f,
                    rect.height), new Color(0f, 0f, 0f, .15f));
        }
        else
        {
            DrawStoreDesktopFallbackCover(rect, storeIndex, large);
        }

        DrawStoreDesktopCoverTitle(rect, storeIndex, large);
    }

    private Texture2D StoreDesktopCoverTemplate(int storeIndex)
    {
        if (storeDesktopCoverTemplates == null ||
            storeDesktopCoverTemplates.Length !=
            StoreDesktopCoverTemplateResources.Length)
        {
            storeDesktopCoverTemplates =
                new Texture2D[StoreDesktopCoverTemplateResources.Length];
            for (var i = 0; i < StoreDesktopCoverTemplateResources.Length; i++)
                storeDesktopCoverTemplates[i] = Resources.Load<Texture2D>(
                    StoreDesktopCoverTemplateResources[i]);
        }

        var templateIndex = StoreDesktopCoverTemplateIndex(storeIndex);
        return templateIndex >= 0 &&
               templateIndex < storeDesktopCoverTemplates.Length
            ? storeDesktopCoverTemplates[templateIndex]
            : null;
    }

    private static int StoreDesktopCoverTemplateIndex(int storeIndex)
    {
        var stableIndex = Mathf.Abs(storeIndex);
        switch (StoreDesktopItemCategory(storeIndex))
        {
            case StoreDesktopCategoryVocals:
                return stableIndex % 2 == 0 ? 2 : 4;
            case StoreDesktopCategorySfx:
                return stableIndex % 2 == 0 ? 0 : 2;
            case StoreDesktopCategorySounds:
                return stableIndex % 2 == 0 ? 3 : 4;
            case StoreDesktopCategoryEffects:
            case StoreDesktopCategoryGear:
                return stableIndex % 2 == 0 ? 0 : 1;
            default:
                return stableIndex % StoreDesktopCoverTemplateResources.Length;
        }
    }

    private string StoreDesktopCoverTitle(int storeIndex)
    {
        if (storeIndex < 0 || storeIndex >= storeNamesEnglish.Length)
            return "UNTITLED";
        var title = storeNamesEnglish[storeIndex] ?? "UNTITLED";
        var separator = title.IndexOf(" //", StringComparison.Ordinal);
        return separator > 0 ? title.Substring(0, separator) : title;
    }

    private void DrawStoreDesktopCoverTitle(Rect rect, int storeIndex,
        bool large)
    {
        var titleRect = new Rect(rect.x + rect.width * .055f,
            rect.y + rect.height * .12f, rect.width * .42f,
            rect.height * .70f);
        var title = StoreDesktopCoverTitle(storeIndex);
        var titleStyle = new GUIStyle(releaseDesktopHeading)
        {
            alignment = TextAnchor.MiddleLeft,
            clipping = TextClipping.Clip,
            fontStyle = FontStyle.Bold,
            fontSize = large ? 28 : 16,
            wordWrap = true,
            padding = new RectOffset(0, 0, 0, 0)
        };
        var minimumSize = large ? 15 : 9;
        while (titleStyle.fontSize > minimumSize &&
               titleStyle.CalcHeight(new GUIContent(title), titleRect.width) >
               titleRect.height)
            titleStyle.fontSize--;

        var shadowRect = new Rect(titleRect.x + (large ? 2f : 1f),
            titleRect.y + (large ? 2f : 1f), titleRect.width,
            titleRect.height);
        ReleaseDesktopLabel(shadowRect, title, titleStyle,
            new Color(0f, 0f, 0f, .88f));
        ReleaseDesktopLabel(titleRect, title, titleStyle,
            new Color(.96f, .95f, .90f));
    }

    private void DrawStoreDesktopFallbackCover(Rect rect, int storeIndex,
        bool large)
    {
        var palette = new[]
        {
            new Color(.14f, .055f, .36f), new Color(.10f, .30f, .42f),
            new Color(.43f, .10f, .30f), new Color(.29f, .18f, .48f),
            new Color(.08f, .36f, .29f), new Color(.42f, .26f, .08f)
        };
        var baseColor = palette[Mathf.Abs(storeIndex) % palette.Length];
        ReleaseDesktopPanel(rect, baseColor, new Color(.24f, .18f, .31f));
        var stripeCount = large ? 9 : 6;
        for (var stripe = 0; stripe < stripeCount; stripe++)
        {
            var phase = Mathf.Abs(Mathf.Sin((storeIndex + 3) * (stripe + 2) * .73f));
            var stripeWidth = rect.width * (.22f + phase * .57f);
            var stripeHeight = Mathf.Max(2f, rect.height * .025f);
            ReleaseDesktopFill(new Rect(rect.x + rect.width * .08f,
                    rect.y + rect.height * (.15f + stripe * .075f),
                    stripeWidth, stripeHeight),
                new Color(.90f, .82f, 1f, .40f));
        }
    }

    private void DrawStoreDesktopWaveform(Rect rect, int storeIndex)
    {
        ReleaseDesktopPanel(rect, new Color(.13f, .09f, .19f),
            new Color(.45f, .39f, .53f));
        var canPreview = StoreDesktopCanPreview(storeIndex);
        var previewing = StoreDesktopItemPreviewing(storeIndex);
        if (previewing && Event.current.type == EventType.Repaint)
            UpdateStoreDesktopLiveWaveform();
        var bars = StoreDesktopWaveformBars;
        var gap = 2f;
        var width = (rect.width - 12f - gap * (bars - 1)) / bars;
        for (var bar = 0; bar < bars; bar++)
        {
            var signal = previewing
                ? storeDesktopWaveformDisplay[bar]
                : canPreview
                    ? .16f + Mathf.Abs(Mathf.Sin(
                        (storeIndex + 1) * (bar + 5) * .37f)) * .74f
                    : .08f;
            var height = rect.height * signal;
            ReleaseDesktopFill(new Rect(rect.x + 6f + bar * (width + gap),
                    rect.center.y - height * .5f, width, height),
                canPreview ? new Color(.72f, .55f, .95f) :
                    new Color(.35f, .31f, .40f));
        }
    }

    private void UpdateStoreDesktopLiveWaveform()
    {
        if (storeBeatPreviewSource == null ||
            !storeBeatPreviewSource.isPlaying) return;

        storeBeatPreviewSource.GetOutputData(storeDesktopWaveformSamples, 0);
        var samplesPerBar = storeDesktopWaveformSamples.Length /
                            StoreDesktopWaveformBars;
        var framePeak = .0001f;
        for (var bar = 0; bar < StoreDesktopWaveformBars; bar++)
        {
            var peak = 0f;
            var start = bar * samplesPerBar;
            var end = bar == StoreDesktopWaveformBars - 1
                ? storeDesktopWaveformSamples.Length
                : start + samplesPerBar;
            for (var sample = start; sample < end; sample++)
                peak = Mathf.Max(peak,
                    Mathf.Abs(storeDesktopWaveformSamples[sample]));
            storeDesktopWaveformTargets[bar] = peak;
            framePeak = Mathf.Max(framePeak, peak);
        }

        // Normalising per frame keeps quiet previews legible. A quicker attack
        // and slower release makes the columns react without flickering.
        for (var bar = 0; bar < StoreDesktopWaveformBars; bar++)
        {
            var target = .12f + Mathf.Pow(
                storeDesktopWaveformTargets[bar] / framePeak, .62f) * .80f;
            var blend = target > storeDesktopWaveformDisplay[bar] ? .62f : .24f;
            storeDesktopWaveformDisplay[bar] = Mathf.Lerp(
                storeDesktopWaveformDisplay[bar], target, blend);
        }
    }

    private void DrawStoreDesktopPreviewProgress(Rect rect, int storeIndex)
    {
        var clip = LoadStoreDesktopPreviewClip(storeIndex);
        var duration = clip != null ? clip.length : 0f;
        var elapsed = StoreDesktopItemPreviewing(storeIndex) &&
                      storeBeatPreviewSource != null
            ? Mathf.Clamp(storeBeatPreviewSource.time, 0f, duration) : 0f;
        var progress = duration > .01f ? elapsed / duration : 0f;
        ReleaseDesktopFill(new Rect(rect.x, rect.y, rect.width, 5f),
            new Color(.47f, .42f, .53f));
        if (progress > 0f)
            ReleaseDesktopFill(new Rect(rect.x, rect.y, rect.width * progress, 5f),
                ReleaseDesktopBlue);
        ReleaseDesktopLabel(new Rect(rect.x, rect.y + 4f, rect.width, rect.height - 4f),
            duration > .01f
                ? $"{StoreDesktopTime(elapsed)} / {StoreDesktopTime(duration)}"
                : SettingsText("此商品没有试听文件", "NO PREVIEW FILE FOR THIS ITEM"),
            releaseDesktopTiny, new Color(.31f, .26f, .38f));
    }

    private void DrawStoreDesktopStatus(int catalogCount)
    {
        var statusRect = StoreDesktopStatusRect();
        ReleaseDesktopPanel(statusRect, new Color(.18f, .14f, .29f),
            new Color(.61f, .54f, .73f));
        var foodSelected = storeCategory == StoreDesktopCategoryFood ||
                           IsStoreFoodIndex(storeSelectedItem);
        ReleaseDesktopLabel(ReleaseDesktopRect(36f, 821f, 1120f, 36f),
            foodSelected
                ? SettingsText(
                    $"READY · {catalogCount} 件商品在售 · 食物可直接购买",
                    $"READY · {catalogCount} ITEMS FOR SALE · FOOD IS READY TO BUY")
                : SettingsText(
                    $"READY · {catalogCount} 件商品在售 · BEAT 可先试听再购买",
                    $"READY · {catalogCount} ITEMS FOR SALE · PREVIEW BEATS BEFORE BUYING"),
            releaseDesktopSmall, Color.white);
        ReleaseDesktopLabel(ReleaseDesktopRect(1260f, 821f, 292f, 36f),
            SettingsText("ESC 关闭", "ESC TO CLOSE"), releaseDesktopSmall,
            new Color(.84f, .79f, .93f));
    }

    private List<int> BuildStoreCatalogItems()
    {
        var items = new List<int>();
        for (var index = 0; index < storeNames.Length; index++)
        {
            if (index >= storePrices.Length || storePrices[index] <= 0) continue;
            if (index == StoreVoiceChangerIndex &&
                !HeartbreakVoiceFxStoreAvailable()) continue;
            if (!sfxSamplerUnlocked && IsStoreOneShotSfxIndex(index))
                continue;
            if (IsStoreMixerBeatIndex(index) &&
                !StoreMixerBeatVisibleInCatalog(index)) continue;
            var belongsToSecondChapter =
                index >= SecondChapterStoreItemStartIndex &&
                index < OrganicHipHopStoreItemStartIndex ||
                index >= InternetStoreExpansionStartIndex &&
                index != StoreDogVocalizerIndex &&
                !IsJazzHipHopStoreBeatIndex(index) &&
                !IsFirstChapterVocalStoreIndex(index) &&
                index != FirstChapterWoohSfxStoreIndex &&
                !IsArcadeSfxStoreIndex(index) &&
                !IsImportedAudioStoreIndex(index) &&
                index != StoreVoiceChangerIndex;
            if (!StoreItemSharedBetweenChapters(index) &&
                belongsToSecondChapter != internetStudioActive) continue;
            items.Add(index);
        }
        if (StoreFoodUnlocked())
            for (var foodIndex = 0; foodIndex < StoreFoodNames.Length; foodIndex++)
                items.Add(storeNames.Length + foodIndex);
        if (!internetStudioActive)
            items.Sort((left, right) =>
            {
                var leftOrganic =
                    left >= OrganicHipHopStoreItemStartIndex &&
                    left < OrganicHipHopStoreItemStartIndex +
                           OrganicHipHopStoreItemCount;
                var rightOrganic =
                    right >= OrganicHipHopStoreItemStartIndex &&
                    right < OrganicHipHopStoreItemStartIndex +
                            OrganicHipHopStoreItemCount;
                if (leftOrganic == rightOrganic) return left.CompareTo(right);
                return leftOrganic ? -1 : 1;
            });
        return items;
    }

    private static bool StoreItemSharedBetweenChapters(int storeIndex)
    {
        return IsStoreOneShotSfxIndex(storeIndex) ||
               IsStoreEffectIndex(storeIndex) ||
               storeIndex == StoreFahMelodyIndex;
    }

    private static bool IsStoreEffectIndex(int storeIndex)
    {
        return storeIndex == StoreAutoToneIndex ||
               storeIndex == StoreVoiceChangerIndex ||
               storeIndex == StoreCatVocalizerIndex ||
               storeIndex == StoreGrumpyCatVocalizerIndex ||
               storeIndex == StoreOiiaVocalizerIndex ||
               storeIndex == StoreDogVocalizerIndex;
    }

    private bool HeartbreakVoiceFxStoreAvailable()
    {
        var completed = completedTasks != null && completedTasks.Length > 3 &&
                        completedTasks[3];
        return HeartbreakIntroComplete() || completed;
    }

    private bool HeartbreakVoiceFxShoppingRequired()
    {
        // FEAT temporarily reuses brief slot 3, but its new device is the SFX
        // sampler. Only the completed HEARTBREAK briefing may request the
        // voice changer.
        return studioTaskAccepted && briefIndex == 3 &&
               !producerCollabActive && HeartbreakIntroComplete() &&
               completedTasks != null && completedTasks.Length > 3 &&
               !completedTasks[3] && !VoiceChangerUnlocked();
    }

    private bool Track05808ShoppingRequired()
    {
        return track05MissionAccepted && !track05DemoSubmitted &&
               !Track05Required808Owned();
    }

    private bool Track05Required808Owned()
    {
        return Track05Required808StoreIndex >= 0 &&
               Track05Required808StoreIndex < storePurchased.Length &&
               storePurchased[Track05Required808StoreIndex];
    }

    private string Track05Required808MusicFileId()
    {
        var slot = StoreMixerBeatSlot(Track05Required808StoreIndex);
        return $"store_mixer_beat_{slot + 1:00}";
    }

    private void OpenTrack05808Store()
    {
        PlayDialogueChoiceConfirm();
        phoneOpen = false;
        selectedPublisher = -1;
        storeOpen = true;
        storePage = 0;
        storeCategory = StoreDesktopCategorySfx;
        storeSelectedItem = Track05Required808StoreIndex;
        storeSearch = "";
        status = SettingsText(
            "TRACK 05 // 已定位 RARE 808 // F 单发",
            "TRACK 05 // RARE 808 // F ONE-SHOT SELECTED");
    }

    private bool ShouldShowProducerFeatSfxGuide()
    {
        return studioTaskAccepted && producerCollabActive &&
               sfxSamplerUnlocked && stage == Stage.Brief &&
               !DemoPreferences.LoadProducerFeatSfxGuideDismissed() &&
               !showingPrologue && !titleScreenOpen && !tutorialRunActive &&
               !phoneOpen && !storeOpen && !notebookOpen &&
               !microphoneInspectOpen && !cityMapOpen && !dissBattleOpen &&
               !settingsOpen && !surveyFeedbackPromptOpen &&
               !viralChallengeOpen && !feyaArrivalActive &&
               !internetEpilogueActive && !internetStudioIntroActive &&
               !MusicFileNamingOpen() && !MusicLibraryCapacityOpen();
    }

    private int TaskGuidedStoreCategory()
    {
        if (Track05808ShoppingRequired())
            return StoreDesktopCategorySfx;
        if (HeartbreakVoiceFxShoppingRequired())
            return StoreDesktopCategoryEffects;
        return StoreDesktopCategoryAll;
    }

    private int TaskGuidedStoreSelectedItem()
    {
        if (Track05808ShoppingRequired())
            return Track05Required808StoreIndex;
        return HeartbreakVoiceFxShoppingRequired()
            ? StoreVoiceChangerIndex : -1;
    }

    private bool ShouldShowHeartbreakVoiceFxGuide()
    {
        return HeartbreakVoiceFxShoppingRequired() && stage == Stage.Brief &&
               !DemoPreferences.LoadHeartbreakVoiceFxGuideDismissed() &&
               !showingPrologue && !titleScreenOpen && !tutorialRunActive &&
               !phoneOpen && !storeOpen && !notebookOpen &&
               !microphoneInspectOpen && !cityMapOpen && !dissBattleOpen &&
               !settingsOpen && !surveyFeedbackPromptOpen &&
               !viralChallengeOpen && !feyaArrivalActive &&
               !internetEpilogueActive && !internetStudioIntroActive &&
               !MusicFileNamingOpen() && !MusicLibraryCapacityOpen();
    }

    private void AcknowledgeHeartbreakVoiceFxGuide()
    {
        if (!HeartbreakVoiceFxShoppingRequired()) return;
        DemoPreferences.MarkHeartbreakVoiceFxGuideDismissed();
        status = SettingsText(
            "新商品已加入商店 · 购买 VOICE FX // 变音器",
            "NEW STORE ITEM · BUY VOICE FX // VOICE CHANGER");
    }

    private void AcknowledgeProducerFeatSfxGuide()
    {
        if (!ShouldShowProducerFeatSfxGuide()) return;
        DemoPreferences.MarkProducerFeatSfxGuideDismissed();
    }

    private bool HandleTaskEquipmentGuideInput(Event input)
    {
        if (input == null) return false;
        var mixerGuide = ShouldShowHeartbreakVoiceFxMixerGuide();
        var featGuide = ShouldShowProducerFeatSfxGuide();
        var heartbreakGuide = ShouldShowHeartbreakVoiceFxGuide();
        if (!mixerGuide && !featGuide && !heartbreakGuide) return false;
        if (input.type == EventType.MouseDown && input.button == 0)
        {
            if (mixerGuide)
            {
                AcknowledgeHeartbreakVoiceFxMixerGuide();
            }
            else if (featGuide)
            {
                AcknowledgeProducerFeatSfxGuide();
                OpenSfxSamplerDesktop();
            }
            else
            {
                AcknowledgeHeartbreakVoiceFxGuide();
                storeOpen = true;
                storePage = 0;
                storeCategory = StoreDesktopCategoryEffects;
                storeSelectedItem = StoreVoiceChangerIndex;
                storeSearch = "";
                status = SettingsText(
                    "已定位新商品 · 购买 VOICE FX // 变音器",
                    "NEW ITEM SELECTED · BUY VOICE FX // VOICE CHANGER");
            }
            input.Use();
            return true;
        }
        if (input.type == EventType.MouseDrag ||
            input.type == EventType.ContextClick ||
            input.type == EventType.ScrollWheel)
        {
            input.Use();
            return true;
        }
        return false;
    }

    private void DrawTaskEquipmentGuide()
    {
        if (ShouldShowHeartbreakVoiceFxMixerGuide())
        {
            DrawHeartbreakVoiceFxMixerGuide();
            return;
        }
        var featGuide = ShouldShowProducerFeatSfxGuide();
        if (!featGuide && !ShouldShowHeartbreakVoiceFxGuide()) return;

        GUI.color = new Color(0f, 0f, 0f, .72f);
        GUI.DrawTexture(new Rect(0f, 0f, 1180f, 760f), whiteTexture);
        var card = new Rect(286f, 218f, 608f, 282f);
        DrawBeatChassisPanel(card, true);
        var screen = new Rect(card.x + 10f, card.y + 10f,
            card.width - 20f, card.height - 20f);
        GUI.color = new Color(.006f, .011f, .019f, .99f);
        GUI.DrawTexture(screen, whiteTexture);
        var accent = featGuide ? acid : beatRose;
        GUI.color = accent;
        GUI.DrawTexture(new Rect(screen.x, screen.y, 4f, screen.height),
            whiteTexture);

        var title = new GUIStyle(beatHardwareSmallLabelStyle)
        {
            fontSize = 20,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleLeft,
            clipping = TextClipping.Clip,
            padding = new RectOffset(0, 0, 0, 0)
        };
        var body = new GUIStyle(title)
        {
            fontSize = 14,
            fontStyle = FontStyle.Normal,
            wordWrap = true,
            alignment = TextAnchor.UpperLeft
        };
        var foot = new GUIStyle(title)
        {
            fontSize = 11,
            alignment = TextAnchor.MiddleRight
        };
        GUI.color = Color.white;
        DrawPinnedLabel(new Rect(screen.x + 24f, screen.y + 18f,
                screen.width - 48f, 34f),
            featGuide
                ? SettingsText("【新设备已解锁】", "【NEW DEVICE UNLOCKED】")
                : SettingsText("【新的制作要求】",
                    "【NEW PRODUCTION REQUIREMENT】"),
            title, accent);
        DrawPinnedLabel(new Rect(screen.x + 24f, screen.y + 67f,
                screen.width - 48f, 154f),
            featGuide
                ? SettingsText(
                    "@808档案室送来的音效器已经放到桌面。\n\n你可以把枪声、猫叫或爆炸声放到歌曲或 Beat 的指定时间。\n\nFEAT 的唯一要求仍然是成品包含 BASEMENT CHROME。",
                    "THE SFX SAMPLER FROM @808ARCHIVE IS NOW ON YOUR DESK.\n\nPLACE GUNSHOTS, MEOWS, OR EXPLOSIONS AT EXACT TIMES IN A SONG OR BEAT.\n\nFEAT'S ONLY REQUIREMENT IS STILL TO INCLUDE BASEMENT CHROME.")
                : SettingsText(
                    "这次的人声需要有一点失真和破碎感。\n\n你目前没有能改变人声音色的设备。\n\n商店已上新 VOICE FX // 变音器，购买后可在 Mixer 中使用。",
                    "THIS VOCAL NEEDS A DISTORTED, BROKEN TEXTURE.\n\nYOU DO NOT OWN A DEVICE THAT CAN CHANGE VOCAL TONE YET.\n\nVOICE FX // VOICE CHANGER IS NOW IN THE STORE. BUY IT TO USE VOICE MOD IN THE MIXER."),
            body, Color.white);
        DrawPinnedLabel(new Rect(screen.x + 24f, screen.yMax - 31f,
                screen.width - 48f, 18f),
            featGuide
                ? SettingsText("点击任意区域 · 打开音效器",
                    "CLICK ANYWHERE · OPEN SFX SAMPLER")
                : SettingsText("点击任意区域继续 · 然后前往商店",
                    "CLICK ANYWHERE · THEN OPEN THE STORE"), foot, beatIce);
        GUI.color = Color.white;
    }

    private void DrawHeartbreakVoiceFxStoreHint(Rect launcher)
    {
        if (!HeartbreakVoiceFxShoppingRequired() || storeOpen) return;
        var pulse = .75f + Mathf.Sin(Time.unscaledTime * 5f) * .18f;
        var hint = new Rect(launcher.xMax + 8f, launcher.y + 3f, 188f, 34f);
        GUI.color = new Color(beatRose.r, beatRose.g, beatRose.b, pulse);
        GUI.DrawTexture(hint, whiteTexture);
        GUI.color = Color.white;
        var style = new GUIStyle(phoneNavStyle)
        {
            alignment = TextAnchor.MiddleCenter,
            fontSize = 9,
            fontStyle = FontStyle.Bold,
            clipping = TextClipping.Clip,
            padding = new RectOffset(4, 4, 0, 0)
        };
        GUI.Label(hint, SettingsText("NEW · 去商店购买变音器",
            "NEW · BUY VOICE FX IN STORE"), style);
    }

    private List<int> FilterStoreCatalogItems(List<int> catalog)
    {
        var filtered = new List<int>();
        var query = (storeSearch ?? "").Trim();
        foreach (var index in catalog)
        {
            if (!StoreDesktopItemMatchesCategory(index, storeCategory)) continue;
            if (IsStoreFoodIndex(index))
            {
                var foodIndex = index - storeNames.Length;
                if (query.Length == 0 ||
                    StoreFoodNames[foodIndex].IndexOf(query,
                        StringComparison.OrdinalIgnoreCase) >= 0 ||
                    StoreFoodNamesEnglish[foodIndex].IndexOf(query,
                        StringComparison.OrdinalIgnoreCase) >= 0)
                    filtered.Add(index);
                continue;
            }
            if (query.Length > 0 &&
                StoreDisplayName(index).IndexOf(query,
                    StringComparison.OrdinalIgnoreCase) < 0 &&
                StoreDisplayDescription(index).IndexOf(query,
                    StringComparison.OrdinalIgnoreCase) < 0 &&
                StoreDesktopCreativeMeta(index).IndexOf(query,
                    StringComparison.OrdinalIgnoreCase) < 0)
                continue;
            filtered.Add(index);
        }
        return filtered;
    }

    private int StoreDesktopCategoryCount(List<int> catalog, int category)
    {
        var count = 0;
        foreach (var index in catalog)
            if (StoreDesktopItemMatchesCategory(index, category)) count++;
        return count;
    }

    private bool StoreDesktopItemMatchesCategory(int storeIndex, int category)
    {
        if (category == StoreDesktopCategoryAll) return true;
        if (IsStoreFoodIndex(storeIndex))
            return category == StoreDesktopCategoryFood ||
                   category == StoreDesktopCategoryOwned &&
                   StoreFoodOwnedCount(storeIndex - storeNames.Length) > 0;
        if (category == StoreDesktopCategoryOwned)
            return storeIndex >= 0 && storeIndex < storePurchased.Length &&
                   storePurchased[storeIndex];
        return StoreDesktopItemCategory(storeIndex) == category;
    }

    private static int StoreDesktopItemCategory(int storeIndex)
    {
        if (storeIndex >= StoreGearStartIndex && storeIndex <= StoreGearEndIndex)
            return StoreDesktopCategoryGear;
        if (IsStoreEffectIndex(storeIndex))
            return StoreDesktopCategoryEffects;
        if (IsStoreOneShotSfxIndex(storeIndex))
            return StoreDesktopCategorySfx;
        if (IsStoreVocalHookIndex(storeIndex))
            return StoreDesktopCategoryVocals;
        if (IsStoreMixerBeatIndex(storeIndex) || storeIndex == 2 ||
            storeIndex == StoreBackboardBeatIndex)
            return StoreDesktopCategoryBeats;
        return StoreDesktopCategorySounds;
    }

    private string StoreDesktopItemMeta(int storeIndex)
    {
        if (IsStoreMixerBeatIndex(storeIndex))
        {
            var slot = StoreMixerBeatSlot(storeIndex);
            var bpm = slot >= 0 && slot < storeMixerBeatBpms.Length
                ? storeMixerBeatBpms[slot] : 0;
            var clip = LoadStoreMixerBeatClip(storeIndex);
            var duration = clip != null ? $" · {StoreDesktopTime(clip.length)}" : "";
            if (IsStoreOneShotSfxIndex(storeIndex))
                return SettingsText($"音效 · 单发{duration}",
                    $"SFX · ONE-SHOT{duration}");
            if (IsStoreVocalHookIndex(storeIndex))
                return bpm > 0
                    ? SettingsText($"人声 · {bpm} BPM{duration}",
                        $"VOCAL · {bpm} BPM{duration}")
                    : SettingsText($"人声 · 自由速度{duration}",
                        $"VOCAL · FREE TEMPO{duration}");
            return SettingsText($"Beat · {bpm} BPM{duration}",
                $"BEAT · {bpm} BPM{duration}");
        }
        switch (StoreDesktopItemCategory(storeIndex))
        {
            case StoreDesktopCategoryGear:
                return SettingsText("行头 · 永久道具", "GEAR · PERMANENT ITEM");
            case StoreDesktopCategoryEffects:
                if (storeIndex == StoreVoiceChangerIndex)
                    return SettingsText("人声效果器 · 永久解锁",
                        "VOCAL EFFECT · PERMANENT UNLOCK");
                if (storeIndex == StoreCatVocalizerIndex ||
                    storeIndex == StoreGrumpyCatVocalizerIndex ||
                    storeIndex == StoreOiiaVocalizerIndex ||
                    storeIndex == StoreDogVocalizerIndex)
                {
                    var clip = LoadStoreReplacementVocalizerClip(storeIndex);
                    var chineseDuration = clip != null
                        ? $" · {clip.length:0.00} 秒" : "";
                    var englishDuration = clip != null
                        ? $" · {clip.length:0.00}s" : "";
                    return SettingsText($"替换型人声效果器{chineseDuration}",
                        $"REPLACEMENT VOCAL EFFECT{englishDuration}");
                }
                return SettingsText("人声效果器", "VOCAL EFFECT");
            case StoreDesktopCategoryBeats:
                return SettingsText("Beat · 工程素材", "BEAT · PROJECT ASSET");
            case StoreDesktopCategoryVocals:
                return SettingsText("人声 · 工程素材", "VOCAL · PROJECT ASSET");
            case StoreDesktopCategorySfx:
                return SettingsText("音效 · 单发", "SFX · ONE-SHOT");
            default:
                return SettingsText("音色包", "SOUND PACK");
        }
    }

    private static bool StoreDesktopHasCreativeMeta(int storeIndex)
    {
        var category = StoreDesktopItemCategory(storeIndex);
        return category == StoreDesktopCategoryBeats ||
               category == StoreDesktopCategoryVocals ||
               category == StoreDesktopCategorySfx;
    }

    private static bool StoreDesktopIsGear(int storeIndex)
    {
        return storeIndex >= StoreGearStartIndex &&
               storeIndex <= StoreGearEndIndex;
    }

    private string StoreDesktopGearEffectMeta(int storeIndex)
    {
        if (!StoreDesktopIsGear(storeIndex)) return "";
        var effect = GearEffectText(storeIndex - StoreGearStartIndex);
        return SettingsText($"效果 // {effect}", $"EFFECT // {effect}");
    }

    private string StoreDesktopStyleMeta(int storeIndex)
    {
        return SettingsText(
            $"风格 // {StoreDesktopStyleTag(storeIndex, false)}",
            $"STYLE // {StoreDesktopStyleTag(storeIndex, true)}");
    }

    private string StoreDesktopMoodMeta(int storeIndex)
    {
        return SettingsText(
            $"情感 // {StoreDesktopMoodTag(storeIndex, false)}",
            $"MOOD // {StoreDesktopMoodTag(storeIndex, true)}");
    }

    private string StoreDesktopCreativeMeta(int storeIndex)
    {
        if (!StoreDesktopHasCreativeMeta(storeIndex)) return "";
        return SettingsText(
            $"风格 {StoreDesktopStyleTag(storeIndex, false)} · 情感 {StoreDesktopMoodTag(storeIndex, false)}",
            $"STYLE {StoreDesktopStyleTag(storeIndex, true)} · MOOD {StoreDesktopMoodTag(storeIndex, true)}");
    }

    private static string StoreDesktopStyleTag(int storeIndex, bool english)
    {
        switch (storeIndex)
        {
            case 2: return english ? "TRAP" : "TRAP";
            case StoreBackboardBeatIndex: return english ? "BOUNCE HIP-HOP" : "弹跳 HIP-HOP";
            case 13: return english ? "DARK TRAP" : "暗黑 TRAP";
            case 14: return english ? "BOUNCE HIP-HOP" : "弹跳 HIP-HOP";
            case 15: return english ? "HIGH-SPEED TRAP" : "高速 TRAP";
            case 16: return english ? "LO-FI HIP-HOP" : "LO-FI HIP-HOP";
            case 17: return english ? "GLITCH TRAP" : "故障 TRAP";
            case 18: return english ? "TRAP BOUNCE" : "TRAP BOUNCE";
            case 19: return english ? "CYBER TRAP" : "赛博 TRAP";
            case 20: return english ? "DARK TRAP" : "暗黑 TRAP";
            case 21: return english ? "AMBIENT TRAP" : "氛围 TRAP";
            case 22: return english ? "GUITAR TRAP" : "吉他 TRAP";
            case 23: return english ? "AMBIENT TRAP" : "氛围 TRAP";
            case 25: return english ? "TRAP HOOK" : "TRAP HOOK";
            case 26: return english ? "HYPERPOP TRAP" : "HYPERPOP TRAP";
            case 27: return english ? "CLOUD TRAP" : "CLOUD TRAP";
            case 28: return english ? "MELODIC TRAP" : "旋律 TRAP";
            case 29: return english ? "SUB-BASS TRAP" : "SUB-BASS TRAP";
            case 30: return english ? "GLITCH TRAP" : "故障 TRAP";
            case 31: return english ? "LO-FI TRAP" : "LO-FI TRAP";
            case 32: return english ? "JAZZ HIP-HOP" : "JAZZ HIP-HOP";
            case 33: return english ? "SOUL HIP-HOP" : "SOUL HIP-HOP";
            case 34: return english ? "BOOM BAP" : "BOOM BAP";
            case 35: return english ? "LO-FI HIP-HOP" : "LO-FI HIP-HOP";
            case 42: return english ? "HARD HIP-HOP" : "硬派 HIP-HOP";
            case 43:
            case 44: return english ? "INDUSTRIAL TRAP" : "工业 TRAP";
            case 47: return english ? "DIGITAL HIP-HOP" : "电子 HIP-HOP";
            case 48: return english ? "ELECTRONIC HIP-HOP" : "电子 HIP-HOP";
            case 50: return english ? "HARDCORE RAP" : "HARDCORE RAP";
            case 51: return english ? "EMO RAP" : "EMO RAP";
            case 52: return english ? "MELODIC EMO RAP" : "旋律 EMO RAP";
            case 53: return english ? "JAZZ HIP-HOP" : "JAZZ HIP-HOP";
            case 54: return english ? "BOOM BAP / JAZZ" : "BOOM BAP / JAZZ";
            case FirstChapterMaleVocalStoreIndex:
                return english ? "BOOM BAP VOCAL" : "BOOM BAP 人声";
            case FirstChapterClubVocalStoreIndex:
                return english ? "CLUB RAP" : "俱乐部 RAP";
            case ImportedAudioStoreStartIndex + 1:
                return english ? "FREESTYLE RAP" : "FREESTYLE RAP";
            // One-shot SFX get an authored source label so each sample reads
            // as a distinct flavor instead of the generic SFX fallback.
            case StoreMixerBeatStartIndex + 11:
                return english ? "VOCAL AD-LIB" : "人声点缀";
            case InternetStoreExpansionStartIndex:
            case InternetStoreExpansionStartIndex + 1:
            case InternetStoreSfxExpansionStartIndex:
                return english ? "VOCAL ONE-SHOT" : "人声单发";
            case InternetStoreExpansionStartIndex + 2:
                return english ? "VOCAL ONE-SHOT" : "人声单发";
            case InternetStoreExpansionStartIndex + 6:
                return english ? "VOCAL AD-LIB" : "人声点缀";
            case FirstChapterWoohSfxStoreIndex:
                return english ? "VOCAL FX" : "人声音效";
            case ArcadeSfxStoreStartIndex:
            case ArcadeSfxStoreStartIndex + 1:
            case ArcadeSfxStoreStartIndex + 2:
                return english ? "ARCADE" : "街机";
            case ArcadeSfxStoreStartIndex + 3:
                return english ? "SYNTH" : "合成";
            case ArcadeSfxStoreStartIndex + 4:
            case ArcadeSfxStoreStartIndex + 5:
                return english ? "SIREN" : "警笛";
            case ArcadeSfxStoreStartIndex + 6:
            case ArcadeSfxStoreStartIndex + 7:
                return english ? "ANIMAL" : "动物";
            case ArcadeSfxStoreStartIndex + 8:
                return english ? "WEAPON" : "武器";
            case ArcadeSfxStoreStartIndex + 9:
                return english ? "FIREWORK" : "烟花";
            case Track05Required808StoreIndex:
                return english ? "SUB-BASS" : "低频";
            case ImportedAudioStoreStartIndex + 2:
            case ImportedAudioStoreStartIndex + 3:
                return english ? "VOCAL AD-LIB" : "人声点缀";
            case StoreThudSfxIndex:
                return english ? "IMPACT" : "重击";
            default:
                return StoreDesktopItemCategory(storeIndex) ==
                       StoreDesktopCategoryVocals
                    ? english ? "RAP VOCAL" : "RAP 人声"
                    : english ? "HIP-HOP" : "HIP-HOP";
        }
    }

    private static string StoreDesktopMoodTag(int storeIndex, bool english)
    {
        switch (storeIndex)
        {
            case 2: return english ? "COLD / DARK" : "冷酷 / 阴暗";
            case StoreBackboardBeatIndex: return english ? "RELAXED / PLAYFUL" : "松弛 / 俏皮";
            case 13: return english ? "TENSE / AGGRESSIVE" : "紧张 / 强势";
            case 14: return english ? "PLAYFUL / ENERGETIC" : "俏皮 / 活力";
            case 15: return english ? "URGENT / CONFIDENT" : "急迫 / 自信";
            case 16: return english ? "NOCTURNAL / INTROSPECTIVE" : "夜色 / 内省";
            case 17: return english ? "FRANTIC / EXPERIMENTAL" : "躁动 / 实验";
            case 18: return english ? "ENERGETIC / CATCHY" : "活力 / 抓耳";
            case 19: return english ? "FUTURISTIC / CONFIDENT" : "未来 / 自信";
            case 20: return english ? "OMINOUS / INTENSE" : "压迫 / 强烈";
            case 21: return english ? "SPACIOUS / MELANCHOLIC" : "空旷 / 忧郁";
            case 22: return english ? "EMOTIONAL / BOUNCY" : "情绪 / 灵动";
            case 23: return english ? "SPACIOUS / MOODY" : "空旷 / 情绪化";
            case 25: return english ? "PLAYFUL / CONFIDENT" : "俏皮 / 自信";
            case 26: return english ? "BRIGHT / EUPHORIC" : "明亮 / 兴奋";
            case 27: return english ? "DREAMY / MELANCHOLIC" : "梦幻 / 忧郁";
            case 28: return english ? "BRIGHT / CATCHY" : "明亮 / 抓耳";
            case 29: return english ? "BROODING / RESTRAINED" : "深沉 / 克制";
            case 30: return english ? "CHAOTIC / EXPERIMENTAL" : "混乱 / 实验";
            case 31: return english ? "INTROSPECTIVE / MELANCHOLIC" : "内省 / 忧郁";
            case 32: return english ? "WARM / RELAXED" : "温暖 / 松弛";
            case 33: return english ? "SOULFUL / GROUNDED" : "深情 / 沉稳";
            case 34: return english ? "RAW / LAID-BACK" : "粗粝 / 松弛";
            case 35: return english ? "DREAMY / NOCTURNAL" : "梦幻 / 夜色";
            case 42: return english ? "FORCEFUL / ENERGETIC" : "有力 / 活力";
            case 43: return english ? "AGGRESSIVE / TENSE" : "侵略 / 紧张";
            case 44: return english ? "DARK / MECHANICAL" : "阴暗 / 机械";
            case 47: return english ? "UPBEAT / PLAYFUL" : "轻快 / 俏皮";
            case 48: return english ? "BRIGHT / FUTURISTIC" : "明亮 / 未来";
            case 50: return english ? "AGGRESSIVE / INTENSE" : "侵略 / 强烈";
            case 51: return english ? "VULNERABLE / MELANCHOLIC" : "脆弱 / 忧郁";
            case 52: return english ? "EMOTIONAL / YEARNING" : "感性 / 渴望";
            case 53: return english ? "WARM / RELAXED" : "温暖 / 松弛";
            case 54: return english ? "MELLOW / SOULFUL" : "柔和 / 深情";
            case FirstChapterMaleVocalStoreIndex:
                return english ? "RAW / CONFIDENT" : "粗粝 / 自信";
            case FirstChapterClubVocalStoreIndex:
                return english ? "BOLD / PROVOCATIVE" : "大胆 / 挑衅";
            case ImportedAudioStoreStartIndex + 1:
                return english ? "RAW / CONFIDENT" : "粗粝 / 自信";
            // One-shot SFX mood keywords are the vibe engine input, so every
            // sample maps to a distinct emotional top-three.
            case StoreMixerBeatStartIndex + 11:
                return english ? "CONFIDENT / PLAYFUL" : "自信 / 俏皮";
            case InternetStoreExpansionStartIndex:
                return english ? "BRIGHT / CATCHY" : "明亮 / 抓耳";
            case InternetStoreExpansionStartIndex + 1:
                return english ? "PLAYFUL / BRIGHT" : "俏皮 / 明亮";
            case InternetStoreExpansionStartIndex + 2:
                return english ? "OMINOUS / AGGRESSIVE" : "压迫 / 侵略";
            case InternetStoreExpansionStartIndex + 6:
                return english ? "PLAYFUL / CONFIDENT" : "俏皮 / 自信";
            case InternetStoreSfxExpansionStartIndex:
                return english ? "MELODIC / BRIGHT" : "旋律 / 明亮";
            case FirstChapterWoohSfxStoreIndex:
                return english ? "HYPE / EUPHORIC" : "高亢 / 兴奋";
            case ArcadeSfxStoreStartIndex:
                return english ? "FRANTIC / DIGITAL" : "躁动 / 数码";
            case ArcadeSfxStoreStartIndex + 1:
                return english ? "BRIGHT / PLAYFUL" : "明亮 / 俏皮";
            case ArcadeSfxStoreStartIndex + 2:
                return english ? "OMINOUS / TENSE" : "压迫 / 紧张";
            case ArcadeSfxStoreStartIndex + 3:
                return english ? "FUTURISTIC / ENERGETIC" : "未来 / 活力";
            case ArcadeSfxStoreStartIndex + 4:
                return english ? "URGENT / DARK" : "急迫 / 阴暗";
            case ArcadeSfxStoreStartIndex + 5:
                return english ? "HYPE / URGENT" : "高亢 / 急迫";
            case ArcadeSfxStoreStartIndex + 6:
                return english ? "BRIGHT / PLAYFUL" : "明亮 / 俏皮";
            case ArcadeSfxStoreStartIndex + 7:
                return english ? "AGGRESSIVE / DARK" : "侵略 / 阴暗";
            case ArcadeSfxStoreStartIndex + 8:
                return english ? "INTENSE / RAGE" : "强烈 / 狂暴";
            case ArcadeSfxStoreStartIndex + 9:
                return english ? "BRIGHT / UPLIFTING" : "明亮 / 振奋";
            case Track05Required808StoreIndex:
                return english ? "BROODING / DARK" : "深沉 / 阴暗";
            case ImportedAudioStoreStartIndex + 2:
                return english ? "CONFIDENT / HARD" : "自信 / 硬派";
            case ImportedAudioStoreStartIndex + 3:
                return english ? "AGGRESSIVE / FRANTIC" : "侵略 / 躁动";
            case StoreThudSfxIndex:
                return english ? "PUNCH / DARK" : "冲击 / 阴暗";
            default:
                return StoreDesktopItemCategory(storeIndex) ==
                       StoreDesktopCategoryVocals
                    ? english ? "EXPRESSIVE" : "有表现力"
                    : english ? "VERSATILE" : "多面";
        }
    }

    private static string StoreDesktopTime(float seconds)
    {
        var totalSeconds = Mathf.Max(0, Mathf.FloorToInt(seconds));
        return $"{totalSeconds / 60}:{totalSeconds % 60:00}";
    }

    private static bool StoreDesktopCanPreview(int storeIndex)
    {
        return IsStoreMixerBeatIndex(storeIndex) ||
               storeIndex == StoreBackboardBeatIndex ||
               storeIndex == StoreStartup1995BellIndex ||
               storeIndex == StoreFahMelodyIndex ||
               storeIndex == StoreCatVocalizerIndex ||
               storeIndex == StoreGrumpyCatVocalizerIndex ||
               storeIndex == StoreOiiaVocalizerIndex ||
               storeIndex == StoreDogVocalizerIndex;
    }

    private AudioClip LoadStoreDesktopPreviewClip(int storeIndex)
    {
        if (IsStoreMixerBeatIndex(storeIndex))
            return LoadStoreMixerBeatClip(storeIndex);
        if (storeIndex == StoreBackboardBeatIndex)
            return LoadBeatClip(BackboardBeatIndex, false);
        if (storeIndex == StoreStartup1995BellIndex)
            return LoadStore1995StartupBellPreviewClip();
        if (storeIndex == StoreFahMelodyIndex)
            return LoadStoreFahPreviewClip();
        if (storeIndex == StoreCatVocalizerIndex ||
            storeIndex == StoreGrumpyCatVocalizerIndex ||
            storeIndex == StoreOiiaVocalizerIndex ||
            storeIndex == StoreDogVocalizerIndex)
            return LoadStoreReplacementVocalizerClip(storeIndex);
        return null;
    }

    private AudioClip LoadStore1995StartupBellPreviewClip()
    {
        if (startup1995BellStorePreviewClip != null)
            return startup1995BellStorePreviewClip;

        var previousInstrument = melodyInstrument;
        try
        {
            melodyInstrument = Startup1995BellMelodyInstrument;
            startup1995BellStorePreviewClip = CreateInstrumentPreviewClip(2);
            if (startup1995BellStorePreviewClip != null)
                startup1995BellStorePreviewClip.name = "1995 Startup Bell Preview";
        }
        finally
        {
            // Store auditioning must never replace the player's chosen timbre.
            melodyInstrument = previousInstrument;
        }
        return startup1995BellStorePreviewClip;
    }

    private AudioClip LoadStoreFahPreviewClip()
    {
        if (fahStorePreviewClip != null) return fahStorePreviewClip;
        if (fahWave == null || fahWave.Length < 2)
            fahWave = LoadMonoSample("Audio/Instruments/Fah");

        var previousInstrument = melodyInstrument;
        try
        {
            melodyInstrument = FahMelodyInstrument;
            fahStorePreviewClip = CreateInstrumentPreviewClip(2);
            if (fahStorePreviewClip != null)
                fahStorePreviewClip.name = "fah Store Preview";
        }
        finally
        {
            melodyInstrument = previousInstrument;
        }
        return fahStorePreviewClip;
    }

    private static AudioClip LoadStoreCatVocalizerClip()
    {
        return Resources.Load<AudioClip>(StoreCatVocalizerResource);
    }

    private static AudioClip LoadStoreGrumpyCatVocalizerClip()
    {
        return Resources.Load<AudioClip>(StoreGrumpyCatVocalizerResource);
    }

    private static AudioClip LoadStoreOiiaVocalizerClip()
    {
        return Resources.Load<AudioClip>(StoreOiiaVocalizerResource);
    }

    private static AudioClip LoadStoreDogVocalizerClip()
    {
        return Resources.Load<AudioClip>(StoreDogVocalizerResource);
    }

    private static AudioClip LoadStoreReplacementVocalizerClip(int storeIndex)
    {
        return storeIndex == StoreCatVocalizerIndex
            ? LoadStoreCatVocalizerClip()
            : storeIndex == StoreGrumpyCatVocalizerIndex
                ? LoadStoreGrumpyCatVocalizerClip()
                : storeIndex == StoreOiiaVocalizerIndex
                    ? LoadStoreOiiaVocalizerClip()
                    : storeIndex == StoreDogVocalizerIndex
                        ? LoadStoreDogVocalizerClip() : null;
    }

    private bool StoreDesktopItemPreviewing(int storeIndex)
    {
        if (!StoreDesktopCanPreview(storeIndex) ||
            storeBeatPreviewSource == null ||
            !storeBeatPreviewSource.isPlaying) return false;
        var clip = LoadStoreDesktopPreviewClip(storeIndex);
        return clip != null && storeBeatPreviewSource.clip == clip;
    }

    private void PreviewStoreDesktopItem(int storeIndex)
    {
        if (IsStoreFoodIndex(storeIndex)) return;
        EnsureStoreBeatPreviewSource();
        var clip = LoadStoreDesktopPreviewClip(storeIndex);
        if (clip == null || storeBeatPreviewSource == null)
        {
            status = SettingsText("商店试听音频暂时无法读取",
                "STORE PREVIEW AUDIO COULD NOT BE LOADED");
            return;
        }
        if (storeBeatPreviewSource.isPlaying &&
            storeBeatPreviewSource.clip == clip)
        {
            StopStoreMixerBeatPreview();
            status = SettingsText("商店试听已停止", "STORE PREVIEW STOPPED");
            return;
        }
        if (archivedTaskPlaybackTask >= 0)
            StopArchivedTaskPlayback();
        if (vocalSource != null) vocalSource.Stop();
        storeBeatPreviewSource.Stop();
        storeBeatPreviewSource.enabled = true;
        storeBeatPreviewSource.mute = false;
        storeBeatPreviewSource.clip = clip;
        storeBeatPreviewSource.loop = false;
        storeBeatPreviewSource.pitch = 1f;
        storeBeatPreviewSource.panStereo = 0f;
        storeBeatPreviewSource.spatialBlend = 0f;
        storeBeatPreviewSource.volume = .82f;
        storeBeatPreviewSource.time = 0f;
        storeBeatPreviewSource.Play();
        status = SettingsText($"正在试听：{storeNames[storeIndex]}",
            $"PREVIEWING: {StoreDisplayName(storeIndex)}");
    }

    private bool StoreDesktopPrimaryActionEnabled(int storeIndex)
    {
        if (storeIndex < 0 || storeIndex >= storePrices.Length) return false;
        var owned = storePurchased[storeIndex];
        if (!owned) return cash >= storePrices[storeIndex];
        if (IsStoreMixerBeatIndex(storeIndex)) return false;
        return storeIndex == 0 || storeIndex == 1 || storeIndex == 3 ||
               storeIndex == 4 || storeIndex == StoreBackboardBeatIndex ||
               IsStoreMelodyInstrument(storeIndex) ||
               storeIndex == StoreAutoToneIndex ||
               storeIndex >= StoreGearStartIndex && storeIndex <= StoreGearEndIndex;
    }

    private string StoreDesktopPrimaryActionText(int storeIndex)
    {
        if (storeIndex < 0 || storeIndex >= storePrices.Length) return "";
        var owned = storePurchased[storeIndex];
        if (owned && IsStoreMixerBeatIndex(storeIndex))
            return SettingsText("已拥有", "OWNED");
        return StorePrimaryButtonText(storeIndex, owned,
            cash >= storePrices[storeIndex]);
    }

    private void ActivateStoreDesktopItem(int storeIndex)
    {
        if (storeIndex < 0 || storeIndex >= storePrices.Length) return;
        var owned = storePurchased[storeIndex];
        if (!owned)
        {
            BuyStoreItem(storeIndex);
            return;
        }
        if (storeIndex == StoreAutoToneIndex)
            ToggleAutoTone();
        else if (IsStoreMelodyInstrument(storeIndex))
            SelectMelodyInstrument(StoreMelodyInstrumentIndex(storeIndex));
        else if (storeIndex >= StoreGearStartIndex && storeIndex <= StoreGearEndIndex)
            ToggleGear(storeIndex - StoreGearStartIndex);
        else if (storeIndex == 0 || storeIndex == 1 || storeIndex == 3 ||
                 storeIndex == 4 || storeIndex == StoreBackboardBeatIndex)
            PreviewStoreSound(storeIndex);
    }

    private void CloseStoreDesktop()
    {
        StopStoreMixerBeatPreview();
        storeOpen = false;
        status = SettingsText("商店已关闭 · 贫穷仍在后台运行",
            "SHOP CLOSED · POVERTY IS STILL RUNNING IN THE BACKGROUND");
    }
}
