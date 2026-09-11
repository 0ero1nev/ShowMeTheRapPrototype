using System;
using UnityEngine;

public sealed partial class ShowMeTheRapDemo
{
    private bool rapArchiveOpen;
    private bool[] styleArchiveUnlocked =
        new bool[StyleArchiveCatalog.Entries.Count];
    private Texture2D[] styleArchiveImages;
    private Texture2D rapArchiveLauncherTexture;
    private int selectedStyleArchiveIndex;
    private Vector2 styleArchiveScroll;
    private int styleArchiveLockedShakeIndex = -1;
    private float styleArchiveLockedShakeUntil;
    private string styleArchiveDiscoveryName = "";
    private float styleArchiveDiscoveryUntil;

    private static Rect StudioRapArchiveLauncherRect() =>
        new Rect(18f, 302f, 72f, 76f);

    public bool UnlockStyle(string styleId)
    {
        var index = StyleArchiveIndex(styleId);
        if (index < 0) return false;
        EnsureStyleArchiveStateSize();
        if (styleArchiveUnlocked[index]) return false;

        styleArchiveUnlocked[index] = true;
        selectedStyleArchiveIndex = index;
        styleArchiveDiscoveryName = StyleArchiveCatalog.Entries[index]
            .DisplayName(UsesEnglishContent());
        styleArchiveDiscoveryUntil = Time.unscaledTime + 2f;
        SaveCareerProgressImmediately();
        return true;
    }

    private void UnlockStylesForStudioTask(int task)
    {
        switch (task)
        {
            case 0:
                UnlockStyle("boom_bap");
                UnlockStyle("jazz_hiphop");
                break;
            case 2:
                UnlockStyle("trap");
                break;
            case 3:
                UnlockStyle("emo_rap");
                break;
        }
    }

    private int StyleArchiveIndex(string styleId)
    {
        if (string.IsNullOrWhiteSpace(styleId)) return -1;
        for (var index = 0; index < StyleArchiveCatalog.Entries.Count; index++)
            if (string.Equals(StyleArchiveCatalog.Entries[index].id, styleId,
                    StringComparison.OrdinalIgnoreCase) ||
                string.Equals(StyleArchiveCatalog.Entries[index].unlockId,
                    styleId, StringComparison.OrdinalIgnoreCase))
                return index;
        return -1;
    }

    private void EnsureStyleArchiveStateSize()
    {
        if (styleArchiveUnlocked != null &&
            styleArchiveUnlocked.Length == StyleArchiveCatalog.Entries.Count)
            return;
        var resized = new bool[StyleArchiveCatalog.Entries.Count];
        if (styleArchiveUnlocked != null)
            Array.Copy(styleArchiveUnlocked, resized,
                Mathf.Min(styleArchiveUnlocked.Length, resized.Length));
        styleArchiveUnlocked = resized;
    }

    private void OpenRapArchive()
    {
        EnsureStyleArchiveStateSize();
        rapArchiveOpen = true;
        phoneOpen = false;
        var firstUnlocked = FirstUnlockedStyleArchiveIndex();
        if (firstUnlocked >= 0 &&
            (selectedStyleArchiveIndex < 0 ||
             selectedStyleArchiveIndex >= styleArchiveUnlocked.Length ||
             !styleArchiveUnlocked[selectedStyleArchiveIndex]))
            selectedStyleArchiveIndex = firstUnlocked;
        status = SettingsText("说唱图鉴已打开", "RAP ARCHIVE OPEN");
    }

    private void CloseRapArchive()
    {
        rapArchiveOpen = false;
        phoneOpen = false;
        status = SettingsText("已返回工作室", "RETURNED TO STUDIO");
    }

    private void DrawRapArchiveLauncher()
    {
        if (storeOpen || phoneOpen || notebookOpen || microphoneInspectOpen)
            return;

        var launcher = StudioRapArchiveLauncherRect();
        if (rapArchiveLauncherTexture == null)
            rapArchiveLauncherTexture = LoadBundledTexture(
                "UI/RapArchiveLauncher");
        var hovered = GUI.enabled && UseHandCursor(launcher);
        if (studioHomeRoomTexture != null && GUI.enabled)
            DrawStudioHomeHotspotGlow(launcher, beatLavender, hovered, .8f);

        var pressed = hovered && Input.GetMouseButton(0);
        var drawn = launcher;
        if (pressed)
        {
            drawn.y += 2f;
            drawn.height -= 2f;
        }

        GUI.color = new Color(0f, 0f, 0f, .55f);
        GUI.DrawTexture(new Rect(drawn.x + 5f, drawn.y + 6f,
            drawn.width - 2f, drawn.height - 2f), whiteTexture);
        if (rapArchiveLauncherTexture != null)
        {
            GUI.color = hovered ? Color.white : new Color(.88f, .88f, .94f);
            GUI.DrawTexture(new Rect(drawn.x - 2f, drawn.y - 5f,
                    drawn.width + 4f, drawn.height + 5f),
                rapArchiveLauncherTexture, ScaleMode.ScaleToFit, true);
        }
        else
        {
            GUI.color = new Color(.16f, .10f, .23f);
            GUI.DrawTexture(drawn, whiteTexture);
        }

        var labelStyle = new GUIStyle(phoneNavStyle)
        {
            alignment = TextAnchor.MiddleCenter,
            fontSize = 8,
            fontStyle = FontStyle.Bold,
            padding = new RectOffset(0, 0, 0, 0),
            clipping = TextClipping.Clip
        };
        GUI.color = hovered ? acid : Color.white;
        GUI.Label(new Rect(drawn.x + 2f, drawn.yMax - 15f,
                drawn.width - 4f, 16f),
            SettingsText("图鉴", "ARCHIVE"), labelStyle);
        GUI.color = Color.white;

        if (UiButton(launcher, GUIContent.none, GUIStyle.none))
            OpenRapArchive();
    }

    private int FirstUnlockedStyleArchiveIndex()
    {
        for (var index = 0; index < styleArchiveUnlocked.Length; index++)
            if (styleArchiveUnlocked[index]) return index;
        return -1;
    }

    private int StyleArchiveUnlockedCount()
    {
        var count = 0;
        for (var index = 0; index < styleArchiveUnlocked.Length; index++)
            if (styleArchiveUnlocked[index]) count++;
        return count;
    }

    private void EnsureStyleArchiveImages()
    {
        if (styleArchiveImages != null &&
            styleArchiveImages.Length == StyleArchiveCatalog.Entries.Count)
            return;
        styleArchiveImages = new Texture2D[StyleArchiveCatalog.Entries.Count];
        for (var index = 0; index < styleArchiveImages.Length; index++)
            styleArchiveImages[index] = LoadBundledTexture(
                StyleArchiveCatalog.Entries[index].image);
    }

    private void DrawRapArchive()
    {
        EnsureStyleArchiveStateSize();
        EnsureStyleArchiveImages();
        var english = UsesEnglishContent();

        GUI.color = new Color(.025f, .024f, .031f);
        GUI.DrawTexture(new Rect(0f, 0f, 1180f, 760f), whiteTexture);
        GUI.color = new Color(.17f, .16f, .20f, .62f);
        GUI.DrawTexture(new Rect(0f, 0f, 1180f, 760f), noiseTexture);
        GUI.color = Color.white;

        var board = new Rect(35f, 36f, 590f, 660f);
        GUI.color = new Color(.035f, .038f, .048f, .98f);
        GUI.DrawTexture(board, whiteTexture);
        GUI.color = new Color(.26f, .25f, .31f);
        DrawArchiveBorder(board, 3f);

        var paper = new Rect(646f, 54f, 500f, 632f);
        GUI.color = new Color(.12f, .105f, .11f, .85f);
        GUI.DrawTexture(new Rect(paper.x + 8f, paper.y + 9f,
            paper.width, paper.height), whiteTexture);
        GUI.color = new Color(.84f, .81f, .73f);
        GUI.DrawTexture(paper, whiteTexture);
        GUI.color = new Color(.16f, .14f, .13f, .12f);
        GUI.DrawTexture(paper, noiseTexture);

        DrawArchiveTape(new Rect(board.x + 28f, 20f, 390f, 76f));
        GUI.color = Color.black;
        var archiveTitleStyle = new GUIStyle(titleStyle)
        {
            fontSize = 38, alignment = TextAnchor.MiddleLeft,
            fontStyle = FontStyle.Bold, clipping = TextClipping.Clip
        };
        GUI.Label(new Rect(board.x + 46f, 29f, 372f, 50f),
            "RAP ARCHIVE", archiveTitleStyle);
        var subStyle = new GUIStyle(phoneNavStyle)
        {
            fontSize = 12, alignment = TextAnchor.MiddleLeft,
            fontStyle = FontStyle.Bold
        };
        GUI.Label(new Rect(board.x + 48f, 72f, 370f, 20f),
            english ? "COLLECT STYLES. LEARN THE CULTURE."
                : "收集风格 · 认识文化", subStyle);

        GUI.color = new Color(.80f, .78f, .84f);
        var countStyle = new GUIStyle(phoneNavStyle)
        {
            fontSize = 15, alignment = TextAnchor.MiddleRight,
            fontStyle = FontStyle.Bold
        };
        GUI.Label(new Rect(board.xMax - 178f, board.y + 29f, 148f, 48f),
            StyleArchiveUnlockedCount() + " / " +
            StyleArchiveCatalog.Entries.Count + "\nDISCOVERED", countStyle);

        var gridViewport = new Rect(board.x + 20f, board.y + 92f,
            board.width - 40f, board.height - 158f);
        var gridRows = Mathf.CeilToInt(StyleArchiveCatalog.Entries.Count / 2f);
        var gridContentHeight = Mathf.Max(gridViewport.height,
            10f + gridRows * 256f);
        styleArchiveScroll = GUI.BeginScrollView(gridViewport,
            styleArchiveScroll,
            new Rect(0f, 0f, gridViewport.width - 16f, gridContentHeight),
            false, gridRows > 2);
        for (var index = 0; index < StyleArchiveCatalog.Entries.Count; index++)
        {
            var column = index % 2;
            var row = index / 2;
            var card = new Rect(10f + column * 264f,
                10f + row * 256f, 244f, 225f);
            DrawStyleArchiveCard(card, index);
        }
        GUI.EndScrollView();

        var back = new Rect(board.x + 30f, board.yMax - 52f, 144f, 34f);
        GUI.color = new Color(.10f, .10f, .13f);
        GUI.DrawTexture(back, whiteTexture);
        GUI.color = Color.white;
        GUI.Label(new Rect(back.x + 10f, back.y + 4f, back.width - 20f,
            25f), english ? "ESC  BACK" : "ESC  返回", subStyle);
        if (back.Contains(Event.current.mousePosition)) UseHandCursor(back);
        if (UiButton(back, GUIContent.none, GUIStyle.none)) CloseRapArchive();

        var selected = selectedStyleArchiveIndex;
        if (selected < 0 || selected >= styleArchiveUnlocked.Length ||
            !styleArchiveUnlocked[selected]) selected = FirstUnlockedStyleArchiveIndex();
        if (selected >= 0) DrawStyleArchiveDetail(paper, selected, english);
        else DrawEmptyStyleArchiveDetail(paper, english);

        GUI.color = new Color(.94f, .70f, .26f, .42f);
        GUI.DrawTexture(new Rect(paper.x + 30f, paper.y - 11f, 92f, 23f),
            whiteTexture);
        GUI.DrawTexture(new Rect(paper.xMax - 128f, paper.yMax - 10f,
            96f, 22f), whiteTexture);
        GUI.color = Color.white;
        DrawStyleArchiveDiscoveryToast();
    }

    private void DrawStyleArchiveCard(Rect card, int index)
    {
        var unlocked = styleArchiveUnlocked[index];
        var selected = unlocked && selectedStyleArchiveIndex == index;
        var shake = !unlocked && styleArchiveLockedShakeIndex == index &&
                    Time.unscaledTime < styleArchiveLockedShakeUntil
            ? Mathf.Round(Mathf.Sin(Time.unscaledTime * 52f) * 4f) : 0f;
        card.x += shake;

        GUI.color = selected ? new Color(.94f, .64f, .23f) :
            new Color(.20f, .20f, .24f);
        GUI.DrawTexture(new Rect(card.x - 4f, card.y - 4f,
            card.width + 8f, card.height + 8f), whiteTexture);
        GUI.color = unlocked ? Color.white : new Color(.10f, .105f, .13f);
        GUI.DrawTexture(card, whiteTexture);

        var imageRect = new Rect(card.x + 8f, card.y + 8f,
            card.width - 16f, card.height - 52f);
        if (unlocked && styleArchiveImages[index] != null)
        {
            GUI.color = Color.white;
            GUI.DrawTexture(imageRect, styleArchiveImages[index],
                ScaleMode.ScaleAndCrop);
            GUI.color = new Color(0f, 0f, 0f, .18f);
            GUI.DrawTexture(imageRect, noiseTexture);
        }
        else
        {
            GUI.color = new Color(.075f, .078f, .095f);
            GUI.DrawTexture(imageRect, whiteTexture);
            GUI.color = new Color(.25f, .25f, .30f);
            DrawArchiveLock(new Rect(imageRect.center.x - 25f,
                imageRect.center.y - 31f, 50f, 62f));
        }

        GUI.color = new Color(.035f, .035f, .043f);
        GUI.DrawTexture(new Rect(card.x + 8f, card.yMax - 42f,
            card.width - 16f, 34f), whiteTexture);
        GUI.color = unlocked ? Color.white : new Color(.42f, .42f, .48f);
        var nameStyle = new GUIStyle(phoneContactNameStyle)
        {
            fontSize = 17, fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleCenter, clipping = TextClipping.Clip
        };
        GUI.Label(new Rect(card.x + 10f, card.yMax - 41f,
            card.width - 20f, 32f), unlocked
                ? StyleArchiveCatalog.Entries[index].displayNameEN : "???",
            nameStyle);
        GUI.color = Color.white;

        if (card.Contains(Event.current.mousePosition)) UseHandCursor(card);
        if (!UiButton(card, GUIContent.none, GUIStyle.none)) return;
        if (unlocked)
            selectedStyleArchiveIndex = index;
        else
        {
            styleArchiveLockedShakeIndex = index;
            styleArchiveLockedShakeUntil = Time.unscaledTime + .28f;
        }
    }

    private void DrawStyleArchiveDetail(Rect paper, int index, bool english)
    {
        var entry = StyleArchiveCatalog.Entries[index];
        var ink = new Color(.075f, .068f, .062f);
        var title = new GUIStyle(titleStyle)
        {
            fontSize = entry.displayNameEN.Length > 10 ? 34 : 42,
            fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleLeft,
            clipping = TextClipping.Clip
        };
        var meta = new GUIStyle(phoneNavStyle)
        {
            fontSize = 13, fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleLeft
        };
        var body = new GUIStyle(phoneNavStyle)
        {
            fontSize = english ? 13 : 14, wordWrap = true,
            alignment = TextAnchor.UpperLeft, clipping = TextClipping.Clip,
            richText = false
        };
        var label = new GUIStyle(phoneContactNameStyle)
        {
            fontSize = 14, fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleLeft
        };

        GUI.color = ink;
        GUI.Label(new Rect(paper.x + 32f, paper.y + 24f,
            paper.width - 64f, 52f), entry.displayNameEN, title);
        GUI.DrawTexture(new Rect(paper.x + 32f, paper.y + 76f,
            paper.width - 64f, 4f), whiteTexture);
        GUI.Label(new Rect(paper.x + 32f, paper.y + 83f,
            paper.width - 64f, 24f), entry.Location(english).ToUpperInvariant() +
            " · " + entry.era, meta);
        GUI.Label(new Rect(paper.x + 32f, paper.y + 116f,
            paper.width - 64f, 43f), entry.Tagline(english), body);

        var representative = new Rect(paper.xMax - 178f, paper.y + 174f,
            140f, 100f);
        if (styleArchiveImages[index] != null)
        {
            GUI.color = Color.white;
            GUI.DrawTexture(representative, styleArchiveImages[index],
                ScaleMode.ScaleAndCrop);
            GUI.color = ink;
            DrawArchiveBorder(representative, 2f);
        }

        DrawArchiveSectionLabel(new Rect(paper.x + 32f, paper.y + 176f,
            118f, 27f), english ? "WHAT IS IT?" : "这是什么？", label);
        GUI.color = ink;
        GUI.Label(new Rect(paper.x + 32f, paper.y + 210f, 270f, 72f),
            entry.Description(english), body);

        DrawArchiveSectionLabel(new Rect(paper.x + 32f, paper.y + 295f,
            90f, 27f), english ? "ORIGIN" : "起源", label);
        GUI.color = ink;
        GUI.Label(new Rect(paper.x + 32f, paper.y + 329f,
            paper.width - 64f, 74f), entry.Origin(english), body);

        DrawArchiveSectionLabel(new Rect(paper.x + 32f, paper.y + 412f,
            128f, 27f), english ? "SOUND" : "声音特征", label);
        var y = paper.y + 451f;
        DrawArchiveSpecRow(paper, ref y, "BPM", entry.bpm, meta);
        DrawArchiveSpecRow(paper, ref y, english ? "DRUMS" : "鼓",
            entry.Drums(english), meta);
        DrawArchiveSpecRow(paper, ref y, english ? "MELODY" : "旋律 / SAMPLE",
            entry.Melody(english), meta);
        DrawArchiveSpecRow(paper, ref y, "BASS / 808", entry.Bass(english), meta);
        DrawArchiveSpecRow(paper, ref y, english ? "VOCALS" : "人声",
            entry.Vocal(english), meta);
        GUI.color = Color.white;
    }

    private void DrawEmptyStyleArchiveDetail(Rect paper, bool english)
    {
        GUI.color = new Color(.075f, .068f, .062f);
        var title = new GUIStyle(titleStyle)
        {
            fontSize = 38, alignment = TextAnchor.MiddleCenter,
            fontStyle = FontStyle.Bold
        };
        var body = new GUIStyle(phoneNavStyle)
        {
            fontSize = 16, alignment = TextAnchor.MiddleCenter,
            wordWrap = true
        };
        DrawArchiveLock(new Rect(paper.center.x - 32f,
            paper.y + 165f, 64f, 80f));
        GUI.Label(new Rect(paper.x + 40f, paper.y + 272f,
            paper.width - 80f, 58f), "RAP ARCHIVE", title);
        GUI.Label(new Rect(paper.x + 70f, paper.y + 342f,
            paper.width - 140f, 80f), english
                ? "DISCOVER A STYLE IN A STORY OR MUSIC JOB.\nTHE ARCHIVE WILL UPDATE AUTOMATICALLY."
                : "在剧情或音乐任务中接触一种风格后，\n图鉴会自动更新。", body);
        GUI.color = Color.white;
    }

    private void DrawArchiveSectionLabel(Rect rect, string text,
        GUIStyle style)
    {
        GUI.color = new Color(.07f, .065f, .06f);
        GUI.DrawTexture(rect, whiteTexture);
        GUI.color = new Color(.84f, .81f, .73f);
        GUI.Label(new Rect(rect.x + 10f, rect.y, rect.width - 20f,
            rect.height), text, style);
    }

    private void DrawArchiveSpecRow(Rect paper, ref float y, string name,
        string value, GUIStyle style)
    {
        GUI.color = new Color(.12f, .105f, .09f, .20f);
        GUI.DrawTexture(new Rect(paper.x + 32f, y,
            paper.width - 64f, 29f), whiteTexture);
        GUI.color = new Color(.075f, .068f, .062f);
        GUI.Label(new Rect(paper.x + 42f, y + 2f, 124f, 25f), name, style);
        GUI.Label(new Rect(paper.x + 170f, y + 2f,
            paper.width - 212f, 25f), value, style);
        y += 31f;
    }

    private void DrawArchiveBorder(Rect rect, float thickness)
    {
        GUI.DrawTexture(new Rect(rect.x, rect.y, rect.width, thickness), whiteTexture);
        GUI.DrawTexture(new Rect(rect.x, rect.yMax - thickness,
            rect.width, thickness), whiteTexture);
        GUI.DrawTexture(new Rect(rect.x, rect.y, thickness, rect.height), whiteTexture);
        GUI.DrawTexture(new Rect(rect.xMax - thickness, rect.y,
            thickness, rect.height), whiteTexture);
    }

    private void DrawArchiveTape(Rect rect)
    {
        GUI.color = new Color(.78f, .75f, .68f, .94f);
        GUI.DrawTexture(rect, whiteTexture);
        GUI.color = new Color(.15f, .14f, .13f, .10f);
        GUI.DrawTexture(rect, noiseTexture);
    }

    private void DrawArchiveLock(Rect rect)
    {
        var shackle = new Rect(rect.x + rect.width * .22f, rect.y,
            rect.width * .56f, rect.height * .55f);
        DrawArchiveBorder(shackle, Mathf.Max(3f, rect.width * .10f));
        GUI.DrawTexture(new Rect(rect.x, rect.y + rect.height * .38f,
            rect.width, rect.height * .62f), whiteTexture);
        GUI.color = new Color(.075f, .078f, .095f);
        GUI.DrawTexture(new Rect(rect.center.x - rect.width * .07f,
            rect.y + rect.height * .59f, rect.width * .14f,
            rect.height * .23f), whiteTexture);
    }

    private void DrawStyleArchiveDiscoveryToast()
    {
        if (string.IsNullOrEmpty(styleArchiveDiscoveryName) ||
            Time.unscaledTime >= styleArchiveDiscoveryUntil) return;
        var rect = new Rect(390f, 275f, 400f, 158f);
        GUI.color = new Color(.015f, .013f, .020f, .96f);
        GUI.DrawTexture(rect, whiteTexture);
        GUI.color = new Color(.94f, .64f, .23f);
        DrawArchiveBorder(rect, 4f);
        var kicker = new GUIStyle(phoneNavStyle)
        {
            fontSize = 15, fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleCenter
        };
        var name = new GUIStyle(titleStyle)
        {
            fontSize = 30, fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleCenter
        };
        GUI.color = Color.white;
        GUI.Label(new Rect(rect.x + 20f, rect.y + 16f,
            rect.width - 40f, 25f), "NEW STYLE DISCOVERED", kicker);
        GUI.color = new Color(.94f, .64f, .23f);
        GUI.Label(new Rect(rect.x + 20f, rect.y + 49f,
            rect.width - 40f, 48f), styleArchiveDiscoveryName, name);
        GUI.color = new Color(.78f, .75f, .82f);
        GUI.Label(new Rect(rect.x + 20f, rect.y + 112f,
            rect.width - 40f, 25f), "RAP ARCHIVE UPDATED", kicker);
        GUI.color = Color.white;
    }
}
