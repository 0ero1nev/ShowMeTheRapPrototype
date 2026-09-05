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
    private const int StoreDesktopCategoryAdvertisement = 8;
    private const int StoreDesktopWaveformBars = 42;
    private const int StoreDesktopWaveformSampleCount = 1024;
    private readonly float[] storeDesktopWaveformSamples =
        new float[StoreDesktopWaveformSampleCount];
    private readonly float[] storeDesktopWaveformDisplay =
        new float[StoreDesktopWaveformBars];
    private readonly float[] storeDesktopWaveformTargets =
        new float[StoreDesktopWaveformBars];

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

    private static Rect StoreDesktopAdvertisementPanelRect()
    {
        return ReleaseDesktopRect(359f, 187f, 1196f, 610f);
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
        ReleaseDesktopLabel(ReleaseDesktopRect(35f, 73f, 700f, 39f),
            SettingsText("目录(C)　试听(P)　购买(B)　帮助(H)",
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
        if (storeCategory == StoreDesktopCategoryAdvertisement)
        {
            storeSelectedItem = -1;
            DrawStoreDesktopCategories(catalog);
            DrawStoreDesktopAdvertisement();
            return;
        }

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
            SettingsText("节拍", "BEATS"),
            SettingsText("人声", "VOCALS"),
            SettingsText("音效", "SFX"),
            SettingsText("音色", "SOUNDS"),
            SettingsText("效果器", "EFFECTS"),
            SettingsText("行头", "GEAR"),
            SettingsText("已拥有", "OWNED"),
            SettingsText("广告位", "AD SPACE")
        };
        for (var category = 0; category < labels.Length; category++)
        {
            var count = StoreDesktopCategoryCount(catalog, category);
            var row = ReleaseDesktopRect(48f, 246f + category * 38f, 276f, 34f);
            var isAdvertisement = category == StoreDesktopCategoryAdvertisement;
            var label = isAdvertisement ? labels[category] :
                $"{labels[category]}   {count}";
            DrawStoreDesktopCategoryRow(row, label,
                category == storeCategory,
                isAdvertisement || count > 0 || category == StoreDesktopCategoryAll,
                category);
        }

        ReleaseDesktopPanel(ReleaseDesktopRect(48f, 596f, 276f, 174f),
            new Color(.77f, .74f, .82f), new Color(.52f, .46f, .60f));
        ReleaseDesktopLabel(ReleaseDesktopRect(62f, 607f, 246f, 29f),
            SettingsText("货架规则", "SHELF RULES"), releaseDesktopSmall,
            ReleaseDesktopBlue);
        var noteStyle = new GUIStyle(releaseDesktopTiny)
        {
            wordWrap = true,
            alignment = TextAnchor.UpperLeft,
            clipping = TextClipping.Clip
        };
        ReleaseDesktopLabel(ReleaseDesktopRect(62f, 642f, 246f, 111f),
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
            storeCategory = category;
            storePage = 0;
            storeSelectedItem = -1;
        }
        GUI.enabled = previous;
    }

    private void DrawStoreDesktopAdvertisement()
    {
        var panel = StoreDesktopAdvertisementPanelRect();
        ReleaseDesktopFill(panel, Color.red);
        var advertisementStyle = new GUIStyle(releaseDesktopTitleBarText)
        {
            alignment = TextAnchor.MiddleCenter,
            fontStyle = FontStyle.Bold,
            fontSize = 72,
            wordWrap = true
        };
        ReleaseDesktopLabel(panel,
            SettingsText("广告位招租", "AD SPACE FOR RENT"),
            advertisementStyle, Color.black);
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
        var selected = storeIndex == storeSelectedItem;
        var hovered = rect.Contains(Event.current.mousePosition);
        var fill = selected ? new Color(.78f, .73f, .88f) :
            hovered ? new Color(.91f, .89f, .94f) : Color.white;
        ReleaseDesktopPanel(rect, fill,
            selected ? ReleaseDesktopBlue : new Color(.52f, .46f, .60f));

        var cover = new Rect(rect.x + 8f, rect.y + 8f, rect.width - 16f,
            rect.height * .50f);
        DrawStoreDesktopCover(cover, storeIndex, false);

        var nameStyle = new GUIStyle(releaseDesktopSmall)
        {
            fontStyle = FontStyle.Bold,
            wordWrap = true,
            alignment = TextAnchor.UpperLeft,
            clipping = TextClipping.Clip
        };
        ReleaseDesktopLabel(new Rect(rect.x + 10f, cover.yMax + 7f,
                rect.width - 20f, 39f), StoreDisplayName(storeIndex), nameStyle,
            ReleaseDesktopInk);
        ReleaseDesktopLabel(new Rect(rect.x + 10f, rect.yMax - 54f,
                rect.width - 20f, 22f), StoreDesktopItemMeta(storeIndex),
            releaseDesktopTiny, new Color(.34f, .28f, .42f));

        var owned = storePurchased[storeIndex];
        var priceText = owned ? SettingsText("已拥有", "OWNED") :
            $"¥{storePrices[storeIndex]}";
        ReleaseDesktopLabel(new Rect(rect.x + 10f, rect.yMax - 29f,
                rect.width - 20f, 23f), priceText, releaseDesktopSmall,
            owned ? new Color(.16f, .40f, .19f) : ReleaseDesktopBlue);

        if (hovered) UseHandCursor(rect);
        if (UiButton(rect, GUIContent.none, GUIStyle.none))
            storeSelectedItem = storeIndex;
    }

    private void DrawStoreDesktopPreview(int storeIndex)
    {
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

        var cover = ReleaseDesktopRect(1200f, 239f, 335f, 190f);
        DrawStoreDesktopCover(cover, storeIndex, true);
        var titleStyle = new GUIStyle(releaseDesktopSmall)
        {
            fontStyle = FontStyle.Bold,
            wordWrap = true,
            alignment = TextAnchor.UpperLeft,
            clipping = TextClipping.Clip
        };
        ReleaseDesktopLabel(ReleaseDesktopRect(1200f, 442f, 335f, 45f),
            StoreDisplayName(storeIndex), titleStyle, ReleaseDesktopInk);
        var descriptionStyle = new GUIStyle(releaseDesktopTiny)
        {
            wordWrap = true,
            alignment = TextAnchor.UpperLeft,
            clipping = TextClipping.Clip
        };
        ReleaseDesktopLabel(ReleaseDesktopRect(1200f, 488f, 335f, 67f),
            StoreDisplayDescription(storeIndex), descriptionStyle,
            new Color(.29f, .24f, .37f));
        ReleaseDesktopLabel(ReleaseDesktopRect(1200f, 557f, 335f, 25f),
            StoreDesktopItemMeta(storeIndex), releaseDesktopTiny,
            ReleaseDesktopBlue);

        DrawStoreDesktopWaveform(ReleaseDesktopRect(1200f, 589f, 335f, 70f),
            storeIndex);
        DrawStoreDesktopPreviewProgress(ReleaseDesktopRect(1200f, 668f, 335f, 22f),
            storeIndex);

        var canPreview = StoreDesktopCanPreview(storeIndex);
        var previewText = !canPreview
            ? SettingsText("无音频预览", "NO PREVIEW")
            : StoreDesktopItemPreviewing(storeIndex)
                ? SettingsText("停止试听", "STOP PREVIEW")
                : SettingsText("试听", "PREVIEW");
        if (ReleaseDesktopButton(ReleaseDesktopRect(1200f, 710f, 159f, 53f),
                previewText, canPreview))
            PreviewStoreDesktopItem(storeIndex);

        var actionEnabled = StoreDesktopPrimaryActionEnabled(storeIndex);
        if (ReleaseDesktopButton(ReleaseDesktopRect(1375f, 710f, 160f, 53f),
                StoreDesktopPrimaryActionText(storeIndex), actionEnabled,
                actionEnabled ? new Color(.73f, .68f, .82f) : (Color?)null))
            ActivateStoreDesktopItem(storeIndex);
    }

    private void DrawStoreDesktopCover(Rect rect, int storeIndex, bool large)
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
        ReleaseDesktopLabel(ReleaseDesktopRect(36f, 821f, 1120f, 36f),
            SettingsText(
                $"READY · {catalogCount} 件商品通过音频检查 · BEAT 可先试听再购买",
                $"READY · {catalogCount} ITEMS PASSED AUDIO CHECKS · PREVIEW BEATS BEFORE BUYING"),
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
            if (IsStoreMixerBeatIndex(index) &&
                !StoreMixerBeatVisibleInCatalog(index)) continue;
            var belongsToSecondChapter =
                index >= SecondChapterStoreItemStartIndex &&
                index < OrganicHipHopStoreItemStartIndex ||
                index >= InternetStoreExpansionStartIndex &&
                index != StoreDogVocalizerIndex &&
                !IsJazzHipHopStoreBeatIndex(index) &&
                !IsFirstChapterVocalStoreIndex(index) &&
                index != FirstChapterWoohSfxStoreIndex;
            if (belongsToSecondChapter != internetStudioActive) continue;
            items.Add(index);
        }
        if (!internetStudioActive)
            items.Sort((left, right) =>
            {
                var leftOrganic = IsStoreMixerBeatIndex(left) &&
                                  left >= OrganicHipHopStoreItemStartIndex;
                var rightOrganic = IsStoreMixerBeatIndex(right) &&
                                   right >= OrganicHipHopStoreItemStartIndex;
                if (leftOrganic == rightOrganic) return left.CompareTo(right);
                return leftOrganic ? -1 : 1;
            });
        return items;
    }

    private List<int> FilterStoreCatalogItems(List<int> catalog)
    {
        var filtered = new List<int>();
        var query = (storeSearch ?? "").Trim();
        foreach (var index in catalog)
        {
            if (!StoreDesktopItemMatchesCategory(index, storeCategory)) continue;
            if (query.Length > 0 &&
                StoreDisplayName(index).IndexOf(query,
                    StringComparison.OrdinalIgnoreCase) < 0 &&
                StoreDisplayDescription(index).IndexOf(query,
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
        if (category == StoreDesktopCategoryAdvertisement) return false;
        if (category == StoreDesktopCategoryOwned)
            return storeIndex >= 0 && storeIndex < storePurchased.Length &&
                   storePurchased[storeIndex];
        return StoreDesktopItemCategory(storeIndex) == category;
    }

    private static int StoreDesktopItemCategory(int storeIndex)
    {
        if (storeIndex >= StoreGearStartIndex && storeIndex <= StoreGearEndIndex)
            return StoreDesktopCategoryGear;
        if (storeIndex == StoreAutoToneIndex ||
            storeIndex == StoreCatVocalizerIndex ||
            storeIndex == StoreGrumpyCatVocalizerIndex ||
            storeIndex == StoreOiiaVocalizerIndex ||
            storeIndex == StoreDogVocalizerIndex)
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
            return SettingsText($"节拍 · {bpm} BPM{duration}",
                $"BEAT · {bpm} BPM{duration}");
        }
        switch (StoreDesktopItemCategory(storeIndex))
        {
            case StoreDesktopCategoryGear:
                return SettingsText("行头 · 永久道具", "GEAR · PERMANENT ITEM");
            case StoreDesktopCategoryEffects:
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
                return SettingsText("节拍 · 工程素材", "BEAT · PROJECT ASSET");
            case StoreDesktopCategoryVocals:
                return SettingsText("人声 · 工程素材", "VOCAL · PROJECT ASSET");
            case StoreDesktopCategorySfx:
                return SettingsText("音效 · 单发", "SFX · ONE-SHOT");
            default:
                return SettingsText("音色包", "SOUND PACK");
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
        if (storeIndex == StoreCatVocalizerIndex ||
            storeIndex == StoreGrumpyCatVocalizerIndex ||
            storeIndex == StoreOiiaVocalizerIndex ||
            storeIndex == StoreDogVocalizerIndex)
            return LoadStoreReplacementVocalizerClip(storeIndex);
        return null;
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
               storeIndex == StoreHulusiIndex || storeIndex == StoreNeonDustIndex ||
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
        else if (storeIndex == StoreHulusiIndex || storeIndex == StoreNeonDustIndex)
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
