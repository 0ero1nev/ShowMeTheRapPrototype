using System;
using System.Collections.Generic;
using UnityEngine;

public enum LivehouseUpgradeType
{
    Stage,
    Lighting,
    PosterWall,
    Bar,
    AudienceArea
}

public enum LivehouseUpgradeFailure
{
    None,
    MaxLevel,
    NotEnoughCash,
    NotEnoughFans,
    StoryLocked
}

public struct LivehouseAudienceMix
{
    public int support;
    public int neutral;
    public int hater;

    public LivehouseAudienceMix(int supportPercent, int neutralPercent,
        int haterPercent)
    {
        support = supportPercent;
        neutral = neutralPercent;
        hater = haterPercent;
    }
}

public static class LivehouseAudienceReactionSystem
{
    public static LivehouseAudienceMix MixForFame(int fame)
    {
        fame = Mathf.Max(0, fame);
        if (fame < 20) return new LivehouseAudienceMix(10, 25, 65);
        if (fame < 100) return new LivehouseAudienceMix(25, 45, 30);
        if (fame < 500) return new LivehouseAudienceMix(45, 35, 20);
        if (fame < 2000) return new LivehouseAudienceMix(70, 20, 10);
        if (fame < 5000) return new LivehouseAudienceMix(65, 20, 15);
        return new LivehouseAudienceMix(58, 18, 24);
    }

    public static float CommentInterval(int fame)
    {
        if (fame >= 5000) return 2.7f;
        if (fame >= 1000) return 3.3f;
        if (fame >= 100) return 4.2f;
        if (fame >= 20) return 5.2f;
        return 6.8f;
    }

    public static bool IsPoorPerformance(int perfectCount, int goodCount,
        int missCount)
    {
        var hits = Mathf.Max(0, perfectCount) + Mathf.Max(0, goodCount);
        var misses = Mathf.Max(0, missCount);
        var resolved = hits + misses;
        return misses >= 3 &&
               (misses >= 6 || resolved > 0 && misses * 100 >= resolved * 35);
    }
}

[Serializable]
public sealed class LivehouseData
{
    public int stageLevel;
    public int lightingLevel;
    public int posterWallLevel;
    public int barLevel;
    public int audienceAreaLevel;

    public LivehouseData Clone()
    {
        return new LivehouseData
        {
            stageLevel = Mathf.Clamp(stageLevel, 0, 3),
            lightingLevel = Mathf.Clamp(lightingLevel, 0, 3),
            posterWallLevel = Mathf.Clamp(posterWallLevel, 0, 3),
            barLevel = Mathf.Clamp(barLevel, 0, 3),
            audienceAreaLevel = Mathf.Clamp(audienceAreaLevel, 0, 3)
        };
    }

    public int Level(LivehouseUpgradeType type)
    {
        switch (type)
        {
            case LivehouseUpgradeType.Stage: return stageLevel;
            case LivehouseUpgradeType.Lighting: return lightingLevel;
            case LivehouseUpgradeType.PosterWall: return posterWallLevel;
            case LivehouseUpgradeType.Bar: return barLevel;
            default: return audienceAreaLevel;
        }
    }

    public void SetLevel(LivehouseUpgradeType type, int level)
    {
        level = Mathf.Clamp(level, 0, 3);
        switch (type)
        {
            case LivehouseUpgradeType.Stage:
                stageLevel = level;
                break;
            case LivehouseUpgradeType.Lighting:
                lightingLevel = level;
                break;
            case LivehouseUpgradeType.PosterWall:
                posterWallLevel = level;
                break;
            case LivehouseUpgradeType.Bar:
                barLevel = level;
                break;
            default:
                audienceAreaLevel = level;
                break;
        }
    }
}

public static class LivehouseUpgradeManager
{
    private static readonly int[] StageCosts = { 500, 2000, 10000 };
    private static readonly int[] LightingCosts = { 300, 1500, 5000 };
    private static readonly int[] PosterCosts = { 200, 1000, 5000 };

    public static int Cost(LivehouseUpgradeType type, int currentLevel)
    {
        if (currentLevel < 0 || currentLevel >= 3) return 0;
        switch (type)
        {
            case LivehouseUpgradeType.Stage: return StageCosts[currentLevel];
            case LivehouseUpgradeType.Lighting:
                return LightingCosts[currentLevel];
            case LivehouseUpgradeType.PosterWall:
                return PosterCosts[currentLevel];
            default: return 0;
        }
    }

    public static int FanRequirement(LivehouseUpgradeType type,
        int targetLevel)
    {
        if (type != LivehouseUpgradeType.Stage) return 0;
        if (targetLevel >= 3) return 5000;
        return targetLevel >= 2 ? 200 : 0;
    }

    public static bool StoryRequired(LivehouseUpgradeType type,
        int targetLevel)
    {
        return type == LivehouseUpgradeType.Stage && targetLevel >= 3;
    }

    public static bool BuyUpgrade(LivehouseUpgradeType type,
        LivehouseData data, ref int cash, int fans, bool storyUnlocked,
        out LivehouseUpgradeFailure failure)
    {
        failure = LivehouseUpgradeFailure.None;
        if (data == null)
        {
            failure = LivehouseUpgradeFailure.MaxLevel;
            return false;
        }
        var level = data.Level(type);
        if (level >= 3 || Cost(type, level) <= 0)
        {
            failure = LivehouseUpgradeFailure.MaxLevel;
            return false;
        }
        var targetLevel = level + 1;
        var cost = Cost(type, level);
        if (cash < cost)
        {
            failure = LivehouseUpgradeFailure.NotEnoughCash;
            return false;
        }
        if (fans < FanRequirement(type, targetLevel))
        {
            failure = LivehouseUpgradeFailure.NotEnoughFans;
            return false;
        }
        if (StoryRequired(type, targetLevel) && !storyUnlocked)
        {
            failure = LivehouseUpgradeFailure.StoryLocked;
            return false;
        }

        cash -= cost;
        data.SetLevel(type, targetLevel);
        return true;
    }

    public static int PerformanceIncome(int stageLevel)
    {
        switch (Mathf.Clamp(stageLevel, 0, 3))
        {
            case 1: return 110;
            case 2: return 160;
            case 3: return 240;
            default: return 100;
        }
    }
}

public sealed partial class ShowMeTheRapDemo
{
    private enum LivehouseCrowdVoice
    {
        Support,
        Neutral,
        Hater
    }

    private sealed class LivehouseCrowdComment
    {
        public string text;
    }

    private static bool LivehouseEnabled => true;
    // Keep the feature available for development without exposing the
    // unfinished venue in the normal studio launcher rail.
    private static bool LivehouseLauncherVisible => false;

    private const string LivehouseBackgroundResource =
        "UI/LivehouseBackground";
    private const string LivehouseLauncherIconResource =
        "UI/LivehouseLauncherIcon";
    private const string LivehouseAudienceResource =
        "UI/LivehouseAudienceSpritesV2";
    private const string LivehousePerformerResource =
        "UI/LivehousePerformerFramesV1";
    private const string LivehousePerformerXKey =
        "ShowMeTheRap.Livehouse.PerformerX";
    private const string LivehousePerformerYKey =
        "ShowMeTheRap.Livehouse.PerformerY";
    private const string LivehouseAudience1XKey =
        "ShowMeTheRap.Livehouse.Audience1X";
    private const string LivehouseAudience1YKey =
        "ShowMeTheRap.Livehouse.Audience1Y";
    private const string LivehouseAudience2XKey =
        "ShowMeTheRap.Livehouse.Audience2X";
    private const string LivehouseAudience2YKey =
        "ShowMeTheRap.Livehouse.Audience2Y";
    private const string LivehouseChartResource = "Livehouse/SongChart";
    private const float LivehouseCountdownDuration = 5f;
    private const float LivehouseRhythmPanelX = 22f;
    private static readonly string[] LivehousePosterResources =
    {
        "Room/Decoration/UserDecor/poster-01-rap-or-die",
        "Room/Decoration/UserDecor/poster-04-bad-ideas-good-music",
        "Room/Decoration/UserDecor/poster-06-underground",
        "Room/Decoration/UserDecor/sticker-01-dripping-smiley",
        "Room/Decoration/UserDecor/sticker-02-rap",
        "Room/Decoration/UserDecor/sticker-07-dripping-heart",
        "Room/Decoration/UserDecor/note-01-dont-quit"
    };
    private static readonly int[] LivehousePosterUnlockLevels =
    {
        1, 2, 3, 1, 2, 3, 2
    };
    private static readonly string[] LivehousePosterXKeys =
    {
        "ShowMeTheRap.Livehouse.Poster1X",
        "ShowMeTheRap.Livehouse.Poster2X",
        "ShowMeTheRap.Livehouse.Poster3X",
        "ShowMeTheRap.Livehouse.Poster4X",
        "ShowMeTheRap.Livehouse.Poster5X",
        "ShowMeTheRap.Livehouse.Poster6X",
        "ShowMeTheRap.Livehouse.Poster7X"
    };
    private static readonly string[] LivehousePosterYKeys =
    {
        "ShowMeTheRap.Livehouse.Poster1Y",
        "ShowMeTheRap.Livehouse.Poster2Y",
        "ShowMeTheRap.Livehouse.Poster3Y",
        "ShowMeTheRap.Livehouse.Poster4Y",
        "ShowMeTheRap.Livehouse.Poster5Y",
        "ShowMeTheRap.Livehouse.Poster6Y",
        "ShowMeTheRap.Livehouse.Poster7Y"
    };

    private bool livehouseSongPickerOpen;
    private bool livehouseActive;
    private bool livehousePerformanceStarted;
    private bool livehousePerformancePaused;
    private bool livehousePerformanceFinished;
    private bool livehouseCountdownActive;
    private float livehouseCountdownEndsAt;
    private string livehouseSelectedSongId = "";
    private Vector2 livehouseSongPickerScroll;
    private Texture2D livehouseBackgroundTexture;
    private Texture2D livehouseLauncherIconTexture;
    private Texture2D livehouseAudienceTexture;
    private Texture2D livehousePerformerTexture;
    private Vector2 livehousePerformerPosition;
    private Vector2 livehousePerformerDragStartPointer;
    private Vector2 livehousePerformerDragStartPosition;
    private bool livehousePerformerPositionLoaded;
    private bool livehousePerformerDragging;
    private readonly Vector2[] livehouseAudiencePositions =
        new Vector2[2];
    private Vector2 livehouseAudienceDragStartPointer;
    private Vector2 livehouseAudienceDragStartPosition;
    private bool livehouseAudiencePositionsLoaded;
    private int livehouseAudienceDraggingIndex = -1;
    private LivehouseData livehouseData = new LivehouseData();
    private bool livehouseUpgradeOpen;
    private bool livehouseUpgradeResumeAfterClose;
    private bool livehousePerformanceRewardGranted;
    private int livehouseLastPerformanceIncome;
    private int livehouseLastPerformanceFans;
    private string livehouseUpgradeFeedback = "";
    private readonly Texture2D[] livehousePosterTextures =
        new Texture2D[7];
    private readonly Vector2[] livehousePosterPositions =
        new Vector2[7];
    private Vector2 livehousePosterDragStartPointer;
    private Vector2 livehousePosterDragStartPosition;
    private bool livehousePosterPositionsLoaded;
    private int livehousePosterDraggingIndex = -1;
    private AudioSource livehouseAudioSource;
    private AudioSource livehouseFeedbackAudioSource;
    private AudioClip livehouseHitSfxClip;
    private AudioClip livehouseMissSfxClip;
    private LivePerformanceManager livehouseGameplay;
    private LivehouseSongChart livehouseChart;
    private float livehousePlaybackStartedAt;
    private float livehouseFeedbackStartedAt = -10f;
    private LivehouseJudgement livehouseFeedbackJudgement;
    private LivehouseDirection livehouseFeedbackDirection;
    private int livehouseFeedbackDirectionMask;
    private readonly List<LivehouseCrowdComment> livehouseCrowdComments =
        new List<LivehouseCrowdComment>();
    private float livehouseNextCrowdCommentAt;
    private int livehouseCrowdCommentSequence;
    private string livehousePendingCrowdReply = "";
    private LivehouseCrowdVoice livehousePendingCrowdReplyVoice;
    private float livehousePendingCrowdReplyAt;
    private int livehouseCrowdMissMilestone;

    private List<MusicFileData> LivehouseSongs()
    {
        EnsureFirstChapterMusicLibrary();
        var releaseOrder = modularRoomController == null ||
                           modularRoomController.CurrentState == null
            ? null
            : modularRoomController.CurrentState.releasedSongIds;
        return StudioReleasedSongsNewestFirst(firstChapterMusicLibrary,
            releaseOrder);
    }

    private void DrawLivehouseLauncher()
    {
        if (!LivehouseEnabled || !LivehouseLauncherVisible) return;

        var blocked = phoneOpen || storeOpen || notebookOpen ||
                      microphoneInspectOpen || cityMapOpen || settingsOpen ||
                      roomPlacementEditMode || dissBattleOpen ||
                      livehouseSongPickerOpen;
        // Keep the venue permanently visible on the right launcher rail. It
        // sits below the record store instead of sharing its hit area.
        var button = new Rect(1098f, 204f, 72f, 78f);
        var hovered = !blocked && button.Contains(Event.current.mousePosition);
        var accent = hovered ? new Color(1f, .72f, .25f) : beatRose;

        if (livehouseLauncherIconTexture == null)
        {
            livehouseLauncherIconTexture =
                LoadBundledTexture(LivehouseLauncherIconResource);
            if (livehouseLauncherIconTexture != null)
            {
                livehouseLauncherIconTexture.filterMode = FilterMode.Point;
                livehouseLauncherIconTexture.wrapMode = TextureWrapMode.Clamp;
            }
        }

        if (studioHomeRoomTexture != null)
            DrawStudioHomeHotspotGlow(button, accent, hovered, 2.4f);

        GUI.color = new Color(0f, 0f, 0f, .70f);
        GUI.DrawTexture(new Rect(button.x + 3f, button.y + 4f,
            button.width, button.height), whiteTexture);
        GUI.color = new Color(.018f, .013f, .032f, .97f);
        GUI.DrawTexture(button, whiteTexture);
        var iconRect = new Rect(button.x + 11f, button.y + 1f, 50f, 50f);
        if (livehouseLauncherIconTexture != null)
        {
            GUI.color = hovered
                ? Color.white
                : new Color(1f, 1f, 1f, .92f);
            GUI.DrawTexture(iconRect, livehouseLauncherIconTexture,
                ScaleMode.ScaleToFit, true);
        }
        else
        {
            DrawLivehouseMicrophoneIcon(new Rect(button.x + 23f,
                button.y + 8f, 26f, 31f), accent);
        }

        var liveBadge = new Rect(button.x + 4f, button.y + 4f, 23f, 13f);
        GUI.color = new Color(1f, .18f, .30f, .96f);
        GUI.DrawTexture(liveBadge, whiteTexture);
        var badgeStyle = new GUIStyle(phoneNavStyle)
        {
            alignment = TextAnchor.MiddleCenter,
            fontSize = 7,
            fontStyle = FontStyle.Bold,
            padding = new RectOffset(0, 0, 0, 0)
        };
        badgeStyle.normal.textColor = Color.white;
        GUI.color = Color.white;
        GUI.Label(liveBadge, "LIVE", badgeStyle);

        var labelStyle = new GUIStyle(phoneNavStyle)
        {
            alignment = TextAnchor.MiddleCenter,
            fontSize = 8,
            fontStyle = FontStyle.Bold,
            padding = new RectOffset(0, 0, 0, 0)
        };
        labelStyle.normal.textColor = accent;
        GUI.color = Color.white;
        GUI.Label(new Rect(button.x + 2f, button.y + 48f,
            button.width - 4f, 19f), "LIVE HOUSE", labelStyle);
        var hintStyle = new GUIStyle(labelStyle) { fontSize = 7 };
        hintStyle.normal.textColor = new Color(accent.r, accent.g, accent.b,
            hovered ? 1f : .72f);
        GUI.Label(new Rect(button.x + 2f, button.y + 63f,
            button.width - 4f, 12f), SettingsText("登台", "ENTER"),
            hintStyle);

        var wasEnabled = GUI.enabled;
        GUI.enabled = wasEnabled && !blocked;
        if (!blocked) UseHandCursor(button);
        if (UiButton(button, new GUIContent("", SettingsText(
                "LIVEHOUSE｜选择一首已发行作品进行表演。",
                "LIVEHOUSE | Choose a released song to perform.")),
                GUIStyle.none))
        {
            livehouseSongPickerScroll = Vector2.zero;
            livehouseSongPickerOpen = true;
            StopLobbyBgm();
        }
        GUI.enabled = wasEnabled;
        GUI.color = Color.white;
    }

#if UNITY_EDITOR
    private void OpenLivehouseEditorDebug()
    {
        if (!LivehouseEnabled || livehouseActive) return;
        titleScreenOpen = false;
        livehouseSongPickerScroll = Vector2.zero;
        livehouseSongPickerOpen = true;
        StopLobbyBgm();
        status = SettingsText("LIVEHOUSE 调试入口 · 选择一首已发行作品",
            "LIVEHOUSE DEBUG · CHOOSE A RELEASED SONG");
        Debug.Log("Livehouse debug opened with F10.");
    }
#endif

    private void DrawLivehouseSongPicker()
    {
        GUI.enabled = true;
        GUI.color = new Color(.002f, .001f, .007f, .84f);
        GUI.DrawTexture(new Rect(0f, 0f, 1180f, 760f), whiteTexture);

        var panel = new Rect(225f, 94f, 730f, 572f);
        GUI.color = new Color(0f, 0f, 0f, .60f);
        GUI.DrawTexture(new Rect(panel.x + 10f, panel.y + 12f,
            panel.width, panel.height), whiteTexture);
        GUI.color = new Color(.012f, .009f, .025f, .995f);
        GUI.DrawTexture(panel, whiteTexture);
        GUI.color = beatRose;
        DrawLivehousePixelFrame(panel, 3f);
        GUI.DrawTexture(new Rect(panel.x, panel.y + 70f,
            panel.width, 2f), whiteTexture);
        GUI.color = Color.white;

        var title = new GUIStyle(phoneHeaderStyle)
        {
            alignment = TextAnchor.MiddleLeft,
            fontSize = 25,
            clipping = TextClipping.Clip
        };
        title.normal.textColor = Color.white;
        GUI.Label(new Rect(panel.x + 28f, panel.y + 13f,
            panel.width - 100f, 34f),
            SettingsText("LIVEHOUSE // 选择表演歌曲",
                "LIVEHOUSE // CHOOSE YOUR SET"), title);
        var subtitle = new GUIStyle(smallStyle)
        {
            alignment = TextAnchor.MiddleLeft,
            fontSize = 11
        };
        subtitle.normal.textColor = new Color(.72f, .67f, .78f);
        GUI.Label(new Rect(panel.x + 29f, panel.y + 45f,
            panel.width - 110f, 20f), SettingsText(
            "只显示已经发布的完整作品",
            "ONLY RELEASED MASTERS CAN BE PERFORMED"), subtitle);

        var close = new Rect(panel.xMax - 57f, panel.y + 16f, 38f, 38f);
        DrawLivehouseButtonFace(close, "×", warning,
            close.Contains(Event.current.mousePosition));
        UseHandCursor(close);
        if (UiButton(close, GUIContent.none, GUIStyle.none))
        {
            livehouseSongPickerOpen = false;
            return;
        }

        var songs = LivehouseSongs();
        var viewport = new Rect(panel.x + 22f, panel.y + 84f,
            panel.width - 44f, panel.height - 108f);
        if (songs.Count == 0)
        {
            var emptyStyle = new GUIStyle(bodyStyle)
            {
                alignment = TextAnchor.MiddleCenter,
                fontSize = 17,
                wordWrap = true
            };
            emptyStyle.normal.textColor = new Color(.72f, .67f, .78f);
            GUI.Label(new Rect(viewport.x + 80f, viewport.y + 105f,
                viewport.width - 160f, 120f), SettingsText(
                "还没有可以登台的作品。\n先在发布页面发行一首完整歌曲。",
                "NO SONGS ARE READY FOR THE STAGE YET.\nRELEASE A FULL MIX FIRST."),
                emptyStyle);
            return;
        }

        const float rowHeight = 92f;
        var contentHeight = Mathf.Max(viewport.height,
            songs.Count * rowHeight + 4f);
        livehouseSongPickerScroll = GUI.BeginScrollView(viewport,
            livehouseSongPickerScroll,
            new Rect(0f, 0f, viewport.width - 18f, contentHeight));
        for (var index = 0; index < songs.Count; index++)
            DrawLivehouseSongRow(new Rect(2f, index * rowHeight,
                viewport.width - 28f, rowHeight - 8f), songs[index], index);
        GUI.EndScrollView();
    }

    private void DrawLivehouseSongRow(Rect row, MusicFileData song,
        int index)
    {
        var hovered = row.Contains(Event.current.mousePosition);
        var accent = index % 2 == 0 ? beatRose : beatIce;
        GUI.color = hovered
            ? new Color(.075f, .047f, .09f, .99f)
            : new Color(.025f, .019f, .039f, .98f);
        GUI.DrawTexture(row, whiteTexture);
        GUI.color = new Color(accent.r, accent.g, accent.b,
            hovered ? 1f : .62f);
        GUI.DrawTexture(new Rect(row.x, row.y, 4f, row.height), whiteTexture);
        if (hovered) DrawLivehousePixelFrame(row, 2f);

        var cover = new Rect(row.x + 13f, row.y + 8f, 68f, 68f);
        if (!DrawMusicFileAlbumCover(cover, song))
        {
            GUI.color = new Color(.18f, .06f, .24f, .96f);
            GUI.DrawTexture(cover, whiteTexture);
            GUI.color = accent;
            GUI.Label(cover, "♪", subtitleStyle);
        }
        GUI.color = Color.white;

        var nameStyle = new GUIStyle(phoneContactNameStyle)
        {
            alignment = TextAnchor.MiddleLeft,
            fontSize = 16,
            clipping = TextClipping.Clip
        };
        nameStyle.normal.textColor = Color.white;
        var displayName = string.IsNullOrWhiteSpace(song.displayName)
            ? SettingsText("未命名作品", "UNTITLED") : song.displayName;
        var nameRect = new Rect(row.x + 98f, row.y + 10f,
            row.width - 250f, 30f);
        var nameContent = new GUIContent(displayName, displayName);
        const int minimumNameFontSize = 10;
        while (nameStyle.fontSize > minimumNameFontSize &&
               nameStyle.CalcSize(nameContent).x > nameRect.width)
            nameStyle.fontSize--;
        var fittedDisplayName = MixDesktopShortName(displayName,
            nameRect.width, nameStyle);
        GUI.Label(nameRect, new GUIContent(fittedDisplayName, displayName),
            nameStyle);
        var duration = song.clip == null ? "--:--" :
            TimeSpan.FromSeconds(song.clip.length).ToString(@"mm\:ss");
        var tempo = song.bpm > 0f
            ? $"{Mathf.RoundToInt(song.bpm)} BPM"
            : "-- BPM";
        GUI.Label(new Rect(row.x + 99f, row.y + 42f,
            row.width - 250f, 22f),
            $"{tempo}  ·  {duration}", smallStyle);

        var choose = new Rect(row.xMax - 132f, row.y + 22f, 112f, 40f);
        DrawLivehouseButtonFace(choose,
            SettingsText("登台", "PERFORM"), accent,
            hovered || choose.Contains(Event.current.mousePosition));
        UseHandCursor(row);
        if (UiButton(row, new GUIContent("", SettingsText(
                $"选择《{displayName}》并进入 LIVEHOUSE",
                $"PERFORM {displayName} AT THE LIVEHOUSE")), GUIStyle.none))
            EnterLivehouse(song);
        GUI.color = Color.white;
    }

    private void EnterLivehouse(MusicFileData song)
    {
        if (!LivehouseEnabled) return;

        if (song == null) return;
        livehouseSelectedSongId = song.id;
        livehouseSongPickerOpen = false;
        livehouseActive = true;
        livehousePerformanceStarted = false;
        livehousePerformancePaused = false;
        livehousePerformanceFinished = false;
        phoneOpen = false;
        storeOpen = false;
        cityMapOpen = false;
        settingsOpen = false;
        StopLobbyBgm();
        if (livehouseAudioSource != null)
            livehouseAudioSource.Stop();
        livehouseGameplay = null;
        livehousePerformanceRewardGranted = false;
        livehouseLastPerformanceIncome = 0;
        livehouseLastPerformanceFans = 0;
        ResetLivehouseCrowdComments();
        status = SettingsText(
            $"已进入 LIVEHOUSE · 先布置场地，准备好后点击开始表演",
            $"LIVEHOUSE READY · UPGRADE THE VENUE OR START THE SET");
    }

    private void StartLivehousePerformance(MusicFileData song)
    {
        if (song == null) return;
        EnsureMusicFileClip(song);
        if (song.clip == null)
        {
            status = SettingsText("歌曲音频暂时无法读取",
                "THE SONG AUDIO COULD NOT BE LOADED");
            livehousePerformanceStarted = false;
            return;
        }

        if (livehouseAudioSource == null)
        {
            livehouseAudioSource = gameObject.AddComponent<AudioSource>();
            livehouseAudioSource.playOnAwake = false;
            livehouseAudioSource.loop = false;
            livehouseAudioSource.spatialBlend = 0f;
            livehouseAudioSource.priority = 12;
        }
        if (beatSource != null) beatSource.Stop();
        if (vocalSource != null) vocalSource.Stop();
        livehouseAudioSource.Stop();
        livehouseAudioSource.clip = song.clip;
        livehouseAudioSource.volume = .94f;
        livehouseAudioSource.pitch = 1f;
        livehouseAudioSource.time = 0f;
        EnsureLivehouseGameplay(song.clip.length);
        livehouseFeedbackStartedAt = -10f;
        livehouseFeedbackJudgement = LivehouseJudgement.None;
        livehousePerformanceStarted = true;
        livehousePerformancePaused = false;
        livehousePerformanceFinished = false;
        livehousePerformanceRewardGranted = false;
        livehouseLastPerformanceIncome = 0;
        livehouseLastPerformanceFans = 0;
        livehouseCountdownActive = true;
        livehouseCountdownEndsAt = Time.unscaledTime +
                                    LivehouseCountdownDuration;
        ResetLivehouseCrowdComments();
        livehouseNextCrowdCommentAt = livehouseCountdownEndsAt + .55f;
        status = SettingsText("准备登台 · 5 秒后开演",
            "GET READY · SET STARTS IN 5");
    }

    private void UpdateLivehousePerformance()
    {
        if (!livehousePerformanceStarted || livehousePerformancePaused ||
            livehousePerformanceFinished || livehouseAudioSource == null ||
            livehouseAudioSource.clip == null)
            return;

        if (livehouseCountdownActive)
        {
            if (Time.unscaledTime < livehouseCountdownEndsAt) return;

            livehouseCountdownActive = false;
            livehouseAudioSource.time = 0f;
            livehouseAudioSource.Play();
            livehousePlaybackStartedAt = Time.unscaledTime;
            var song = FindMusicFile(livehouseSelectedSongId);
            var songName = song == null ? "" : song.displayName;
            status = SettingsText($"LIVEHOUSE 演出中 · {songName}",
                $"LIVE AT THE LIVEHOUSE · {songName}");
        }

        var songTime = livehouseAudioSource.time;
        // Hot-reloading while Play Mode is already running can preserve the
        // previously cached empty chart. Recover in place so the player does
        // not have to stop Play Mode and re-enter the venue.
        if (livehouseGameplay == null ||
            livehouseGameplay.Spawner.Notes.Count == 0)
            EnsureLivehouseGameplay(livehouseAudioSource.clip.length);
        if (livehouseGameplay != null)
        {
            var missesBefore = livehouseGameplay.MissCount;
            livehouseGameplay.Update(songTime);
            if (livehouseGameplay.MissCount > missesBefore)
                TriggerLivehouseFeedback(LivehouseJudgement.Miss,
                    livehouseGameplay.LastDirection,
                    livehouseGameplay.LastDirectionMask);
            HandleLivehouseRhythmInput(songTime);
        }
        UpdateLivehouseCrowdComments();
        if (livehouseAudioSource.isPlaying) return;
        if (songTime < livehouseAudioSource.clip.length - .05f &&
            Time.unscaledTime - livehousePlaybackStartedAt < .5f)
            return;

        livehouseGameplay?.Complete(songTime);
        GrantLivehousePerformanceRewards();
        livehousePerformanceFinished = true;
        status = SettingsText(
            $"LIVEHOUSE 演出结束 · 收入 ¥{livehouseLastPerformanceIncome} · 粉丝 +{livehouseLastPerformanceFans}",
            $"LIVEHOUSE SET COMPLETE · ¥{livehouseLastPerformanceIncome} · +{livehouseLastPerformanceFans} FANS");
    }

    private void GrantLivehousePerformanceRewards()
    {
        if (livehousePerformanceRewardGranted) return;
        if (livehouseData == null) livehouseData = new LivehouseData();
        livehousePerformanceRewardGranted = true;
        livehouseLastPerformanceIncome =
            LivehouseUpgradeManager.PerformanceIncome(
                livehouseData.stageLevel);
        livehouseLastPerformanceFans = 2 +
            livehouseData.posterWallLevel * 2;
        cash += livehouseLastPerformanceIncome;
        fans += livehouseLastPerformanceFans;
        SaveCareerProgress();
    }

    private void ResetLivehouseCrowdComments()
    {
        livehouseCrowdComments.Clear();
        livehouseCrowdCommentSequence = 0;
        livehouseNextCrowdCommentAt = 0f;
        livehousePendingCrowdReply = "";
        livehousePendingCrowdReplyAt = 0f;
        livehouseCrowdMissMilestone = 0;
    }

    private void UpdateLivehouseCrowdComments()
    {
        if (livehouseCountdownActive || livehouseAudioSource == null ||
            !livehouseAudioSource.isPlaying) return;

        var now = Time.unscaledTime;
        var poorPerformance = livehouseGameplay != null &&
            LivehouseAudienceReactionSystem.IsPoorPerformance(
                livehouseGameplay.PerfectCount, livehouseGameplay.GoodCount,
                livehouseGameplay.MissCount);
        if (poorPerformance && livehouseGameplay.MissCount >=
            livehouseCrowdMissMilestone + 3)
        {
            livehouseCrowdMissMilestone = livehouseGameplay.MissCount;
            livehouseNextCrowdCommentAt = Mathf.Min(
                livehouseNextCrowdCommentAt, now + .15f);
            if (livehousePendingCrowdReplyVoice ==
                LivehouseCrowdVoice.Support)
                livehousePendingCrowdReply = "";
        }
        if (!string.IsNullOrEmpty(livehousePendingCrowdReply) &&
            now >= livehousePendingCrowdReplyAt)
        {
            AddLivehouseCrowdComment(livehousePendingCrowdReply);
            livehousePendingCrowdReply = "";
            livehouseNextCrowdCommentAt = now +
                LivehouseAudienceReactionSystem.CommentInterval(fans) * .72f;
            return;
        }
        if (now < livehouseNextCrowdCommentAt) return;

        var voice = PickLivehouseCrowdVoice();
        var line = PickLivehouseCrowdLine(voice, LivehouseFameTier(fans));
        AddLivehouseCrowdComment(line);
        ScheduleLivehouseCrowdDebate(voice);
        livehouseNextCrowdCommentAt = now +
            LivehouseAudienceReactionSystem.CommentInterval(fans) *
            UnityEngine.Random.Range(.86f, 1.14f);
    }

    private LivehouseCrowdVoice PickLivehouseCrowdVoice()
    {
        if (livehouseGameplay != null &&
            LivehouseAudienceReactionSystem.IsPoorPerformance(
                livehouseGameplay.PerfectCount, livehouseGameplay.GoodCount,
                livehouseGameplay.MissCount))
            return LivehouseCrowdVoice.Hater;

        var mix = LivehouseAudienceReactionSystem.MixForFame(fans);
        if (livehouseGameplay != null &&
            livehouseGameplay.Audience.State == AudienceReactionState.Cheer &&
            UnityEngine.Random.value < .30f)
            return LivehouseCrowdVoice.Support;
        if (livehouseGameplay != null &&
            livehouseGameplay.Audience.State == AudienceReactionState.Bored &&
            UnityEngine.Random.value < .38f)
            return LivehouseCrowdVoice.Hater;

        var roll = UnityEngine.Random.Range(0, 100);
        if (roll < mix.support) return LivehouseCrowdVoice.Support;
        return roll < mix.support + mix.neutral
            ? LivehouseCrowdVoice.Neutral
            : LivehouseCrowdVoice.Hater;
    }

    private void AddLivehouseCrowdComment(string text)
    {
        if (string.IsNullOrWhiteSpace(text)) return;
        livehouseCrowdComments.Add(new LivehouseCrowdComment
        {
            text = text.Replace("[NAME]", LivehousePlayerName())
        });
        livehouseCrowdCommentSequence++;
        while (livehouseCrowdComments.Count > 3)
            livehouseCrowdComments.RemoveAt(0);
    }

    private string LivehousePlayerName()
    {
        return string.IsNullOrWhiteSpace(playerId)
            ? DisplayPlayerId()
            : playerId.Trim();
    }

    private void ScheduleLivehouseCrowdDebate(LivehouseCrowdVoice voice)
    {
        if (fans < 100 || !string.IsNullOrEmpty(livehousePendingCrowdReply))
            return;
        if (livehouseGameplay != null &&
            LivehouseAudienceReactionSystem.IsPoorPerformance(
                livehouseGameplay.PerfectCount, livehouseGameplay.GoodCount,
                livehouseGameplay.MissCount))
            return;
        var shouldReply = voice == LivehouseCrowdVoice.Hater ||
                          livehouseCrowdCommentSequence % 4 == 2 ||
                          fans >= 2000 && UnityEngine.Random.value < .28f;
        if (!shouldReply) return;

        livehousePendingCrowdReplyVoice =
            voice == LivehouseCrowdVoice.Hater
                ? LivehouseCrowdVoice.Support
                : LivehouseCrowdVoice.Hater;
        livehousePendingCrowdReply = PickLivehouseDebateReply(
            livehousePendingCrowdReplyVoice);
        livehousePendingCrowdReplyAt = Time.unscaledTime + 1.15f;
    }

    private static int LivehouseFameTier(int fame)
    {
        if (fame < 20) return 0;
        if (fame < 100) return 1;
        if (fame < 500) return 2;
        if (fame < 2000) return 3;
        if (fame < 5000) return 4;
        return 5;
    }

    private string PickLivehouseDebateReply(LivehouseCrowdVoice voice)
    {
        var supportZh = new[]
        {
            "不，兄弟，你根本没听懂。", "你睡着了吧，这段明明炸了。",
            "[NAME] 一路都是这么练出来的。", "说过誉的再听一遍。"
        };
        var supportEn = new[]
        {
            "Nah bro, you're sleeping.", "Run it back. That part was hard.",
            "[NAME] has been grinding for this.", "Calling this overrated is wild."
        };
        var haterZh = new[]
        {
            "又开始吹了。", "一首好歌不代表实力强。",
            "粉丝滤镜也太厚了。", "吹得比歌强。"
        };
        var haterEn = new[]
        {
            "Here come the fanboys.", "One good song proves nothing.",
            "The fan goggles are crazy.", "The hype is bigger than the music."
        };
        var zh = voice == LivehouseCrowdVoice.Support ? supportZh : haterZh;
        var en = voice == LivehouseCrowdVoice.Support ? supportEn : haterEn;
        var pool = UsesEnglishContent() ? en : zh;
        return pool[UnityEngine.Random.Range(0, pool.Length)];
    }

    private string PickLivehouseCrowdLine(LivehouseCrowdVoice voice,
        int tier)
    {
        string[] zh;
        string[] en;
        LivehouseCrowdLinePool(voice, tier, out zh, out en);
        var pool = UsesEnglishContent() ? en : zh;
        return pool[UnityEngine.Random.Range(0, pool.Length)];
    }

    private static void LivehouseCrowdLinePool(LivehouseCrowdVoice voice,
        int tier, out string[] zh, out string[] en)
    {
        if (tier <= 0)
        {
            if (voice == LivehouseCrowdVoice.Hater)
            {
                zh = new[] { "谁让他上台的？", "兄弟以为自己准备好了 💀", "这不行。", "把麦克风拿走吧。", "退钱。", "没实力但是自信挺足。", "全靠 beat 撑着。" };
                en = new[] { "Who let him on stage?", "Bro thought he was ready 💀", "This ain't it.", "Get this mic away from him.", "My ears are asking for a refund.", "He got a lot of confidence for no reason.", "The beat carried him." };
                return;
            }
            if (voice == LivehouseCrowdVoice.Neutral)
            {
                zh = new[] { "额……还行吧。", "没有那么糟。", "我听过更差的。", "他需要找到自己的风格。", "别太激动。" };
                en = new[] { "Okay... I guess.", "Not terrible.", "I've heard worse.", "He needs to find his sound.", "Don't get too excited." };
                return;
            }
            zh = new[] { "好像有点东西。", "至少他敢上台。", "这一段还真卡上了。" };
            en = new[] { "Something is there, maybe.", "At least he got on stage.", "Okay, that part landed." };
            return;
        }

        if (tier == 1)
        {
            if (voice == LivehouseCrowdVoice.Support)
            {
                zh = new[] { "好吧，他确实可以。", "感觉会火。", "这哥们可能真有东西。", "有点东西。" };
                en = new[] { "Okay, he's actually nice.", "Someone check this guy.", "Bro might have something.", "I wasn't expecting that." };
                return;
            }
            if (voice == LivehouseCrowdVoice.Neutral)
            {
                zh = new[] { "等等，这是谁？", "我是来看笑话的但是……", "比想象中好。", "这个人叫啥。" };
                en = new[] { "Wait, who is this?", "I came here to hate but...", "Better than I expected.", "What's this guy called?" };
                return;
            }
            zh = new[] { "拉完了。", "吹得比歌强。", "就这？", "替人尴尬的毛病犯了。" };
            en = new[] { "Bro peaked in the basement.", "The hype is bigger than the music.", "This ain't it.", "Second-hand embarrassment." };
            return;
        }

        if (tier == 2)
        {
            if (voice == LivehouseCrowdVoice.Support)
            {
                zh = new[] { "[NAME] 终于来了。", "感觉 [NAME] 一直在进步。", "我第一天就在了。", "会更火的。", "[NAME]，udg king。" };
                en = new[] { "[NAME] finally showed up.", "This dude been grinding.", "I've been here since day one.", "People are sleeping on [NAME].", "[NAME]. Underground knows." };
                return;
            }
            if (voice == LivehouseCrowdVoice.Neutral)
            {
                zh = new[] { "比想象中好。", "他在进步。", "不过上一首更好。", "还没火，但是感觉会火。", "继续看看。" };
                en = new[] { "Okay, I see the vision.", "He's improving.", "The last track was better though.", "Not famous yet, but he's cooking.", "Keep watching." };
                return;
            }
            zh = new[] { "全靠 beat 撑着。", "还是老一套地下声音。", "我没看出来哪里强。", "他需要一首更好的歌。" };
            en = new[] { "The beat carried him.", "Same old underground sound.", "I don't see it.", "He needs a better song." };
            return;
        }

        if (tier == 3)
        {
            if (voice == LivehouseCrowdVoice.Support)
            {
                zh = new[] { "[NAME] 粉丝现在到处都是。", "[NAME] 真的一直在进步。", "我第一天就在了。", "地下圈早就知道了。" };
                en = new[] { "[NAME] fans are everywhere now.", "[NAME] has been grinding.", "I've been here since day one.", "Underground knows." };
                return;
            }
            if (voice == LivehouseCrowdVoice.Neutral)
            {
                zh = new[] { "看看还能不能继续。", "上一首其实更好。", "我开始明白了。", "先别急着封神。" };
                en = new[] { "Let's see if he can do it again.", "The last track was better though.", "Okay, I see the vision.", "Don't call him a legend yet." };
                return;
            }
            zh = new[] { "还是不懂为什么这么火。", "一首好歌不代表实力强。", "过誉了。", "吹得比歌强。" };
            en = new[] { "Still don't understand the hype.", "One good song doesn't make you a legend.", "Overrated.", "The hype is bigger than the music." };
            return;
        }

        if (tier == 4)
        {
            if (voice == LivehouseCrowdVoice.Support)
            {
                zh = new[] { "我早知道会这样。", "[NAME] 真的走起来了。", "还记得没人认识他的时候吗？", "这个场地都是因为他变大的。", "太疯狂了。" };
                en = new[] { "I knew this was coming.", "[NAME] really made it out.", "Remember when nobody knew him?", "This venue got bigger because of him.", "That's crazy." };
                return;
            }
            if (voice == LivehouseCrowdVoice.Neutral)
            {
                zh = new[] { "这次确实比上一场稳。", "看看下一首还能不能做到。", "我开始明白为什么有人追了。" };
                en = new[] { "This set is cleaner than the last one.", "Let's see if the next track holds up.", "I'm starting to understand the hype." };
                return;
            }
            zh = new[] { "火了之后变了。", "以前的 [NAME] 更好。", "吹得太过了。", "被商业化了。" };
            en = new[] { "He changed after getting famous.", "Old [NAME] was better.", "Too much hype.", "Industry got to him." };
            return;
        }

        if (voice == LivehouseCrowdVoice.Support)
        {
            zh = new[] { "这个地方创造历史了。", "我在所有人之前就看过 [NAME]。", "以前大家还嘲笑他。", "现在所有人都知道这个名字。", "传奇了。" };
            en = new[] { "This place made history.", "I saw [NAME] before everyone else.", "People used to laugh at this dude.", "Now everybody knows the name.", "Legend status." };
            return;
        }
        if (voice == LivehouseCrowdVoice.Neutral)
        {
            zh = new[] { "名气很大，但这场要靠作品说话。", "下一首才是考验。", "我承认他走出来了。" };
            en = new[] { "Big name, but the music still has to speak.", "The next track is the real test.", "I admit he made it out." };
            return;
        }
        zh = new[] { "过誉了。", "以前的 [NAME] 更好。", "粉丝现在到处都是，歌就一般。", "被商业化了。", "名气比实力大。" };
        en = new[] { "Overrated.", "Old [NAME] was better.", "Fans everywhere, music still mid.", "Industry got to him.", "The fame is bigger than the talent." };
    }

    private void EnsureLivehouseGameplay(float songLength)
    {
        if (livehouseGameplay == null)
            livehouseGameplay = new LivePerformanceManager(2f);
        if (livehouseChart == null || livehouseChart.notes == null ||
            livehouseChart.notes.Length == 0)
        {
            var chartAsset = Resources.Load<TextAsset>(LivehouseChartResource);
            var loaded = chartAsset == null
                ? null
                : JsonUtility.FromJson<LivehouseSongChart>(chartAsset.text);
            livehouseChart = loaded != null && loaded.notes != null &&
                             loaded.notes.Length > 0
                ? loaded
                : BuildFallbackLivehouseChart();
        }
        livehouseGameplay.Start(livehouseChart.notes, songLength);
    }

    private static LivehouseSongChart BuildFallbackLivehouseChart()
    {
        var directions = new[]
        {
            "up", "left", "down", "right", "up", "up", "left", "right",
            "down", "left", "up", "right", "left", "down", "right", "up",
            "down", "right", "left", "up", "left", "down", "up", "right",
            "up", "left", "right", "down", "left", "up", "down", "right"
        };
        var notes = new LivehouseChartEvent[directions.Length];
        for (var index = 0; index < directions.Length; index++)
        {
            notes[index] = new LivehouseChartEvent
            {
                time = 1f + index,
                direction = directions[index]
            };
        }
        return new LivehouseSongChart { notes = notes };
    }

    private void HandleLivehouseRhythmInput(float songTime)
    {
        var anyPressed = Input.GetKeyDown(KeyCode.UpArrow) ||
                         Input.GetKeyDown(KeyCode.DownArrow) ||
                         Input.GetKeyDown(KeyCode.LeftArrow) ||
                         Input.GetKeyDown(KeyCode.RightArrow);
        if (!anyPressed) return;

        var directions = new List<LivehouseDirection>(4);
        if (Input.GetKey(KeyCode.UpArrow))
            directions.Add(LivehouseDirection.Up);
        if (Input.GetKey(KeyCode.DownArrow))
            directions.Add(LivehouseDirection.Down);
        if (Input.GetKey(KeyCode.LeftArrow))
            directions.Add(LivehouseDirection.Left);
        if (Input.GetKey(KeyCode.RightArrow))
            directions.Add(LivehouseDirection.Right);
        JudgeLivehouseInput(directions, songTime);
    }

    private void JudgeLivehouseInput(
        IReadOnlyList<LivehouseDirection> directions,
        float songTime)
    {
        var judgement = livehouseGameplay.Judge(directions, songTime);
        if (judgement != LivehouseJudgement.None)
            TriggerLivehouseFeedback(judgement,
                livehouseGameplay.LastDirection,
                livehouseGameplay.LastDirectionMask);
    }

    private void TriggerLivehouseFeedback(LivehouseJudgement judgement,
        LivehouseDirection direction, int directionMask)
    {
        livehouseFeedbackStartedAt = Time.unscaledTime;
        livehouseFeedbackJudgement = judgement;
        livehouseFeedbackDirection = direction;
        livehouseFeedbackDirectionMask = directionMask;
        PlayLivehouseFeedbackSfx(judgement);
    }

    private void PlayLivehouseFeedbackSfx(LivehouseJudgement judgement)
    {
        EnsureLivehouseFeedbackAudio();
        if (livehouseFeedbackAudioSource == null) return;
        var clip = judgement == LivehouseJudgement.Miss
            ? livehouseMissSfxClip : livehouseHitSfxClip;
        if (clip == null) return;

        // Every judgement should read as a single, immediate transient. Stop
        // the preceding cue so rapid corrections never stack into a wash.
        livehouseFeedbackAudioSource.Stop();
        livehouseFeedbackAudioSource.pitch =
            judgement == LivehouseJudgement.Perfect ? 1.04f :
            judgement == LivehouseJudgement.Good ? .94f : .96f;
        livehouseFeedbackAudioSource.PlayOneShot(clip,
            judgement == LivehouseJudgement.Perfect ? .90f :
            judgement == LivehouseJudgement.Good ? .70f : .92f);
    }

    private void EnsureLivehouseFeedbackAudio()
    {
        if (livehouseFeedbackAudioSource == null)
        {
            livehouseFeedbackAudioSource = gameObject.AddComponent<AudioSource>();
            livehouseFeedbackAudioSource.playOnAwake = false;
            livehouseFeedbackAudioSource.loop = false;
            livehouseFeedbackAudioSource.spatialBlend = 0f;
            livehouseFeedbackAudioSource.priority = 0;
            livehouseFeedbackAudioSource.ignoreListenerPause = true;
            livehouseFeedbackAudioSource.bypassEffects = true;
            livehouseFeedbackAudioSource.bypassListenerEffects = true;
            livehouseFeedbackAudioSource.bypassReverbZones = true;
        }
        if (livehouseHitSfxClip == null)
            livehouseHitSfxClip = Resources.Load<AudioClip>(
                "Audio/Livehouse/Hit");
        if (livehouseMissSfxClip == null)
            livehouseMissSfxClip = Resources.Load<AudioClip>(
                "Audio/Livehouse/Miss");
    }

    private void ToggleLivehousePerformance()
    {
        if (livehouseCountdownActive) return;

        var song = FindMusicFile(livehouseSelectedSongId);
        if (song == null) return;
        if (!livehousePerformanceStarted || livehousePerformanceFinished)
        {
            StartLivehousePerformance(song);
            return;
        }
        if (livehouseAudioSource == null) return;
        if (livehousePerformancePaused)
        {
            livehouseAudioSource.UnPause();
            livehousePerformancePaused = false;
            status = SettingsText($"继续表演 · {song.displayName}",
                $"PERFORMANCE RESUMED · {song.displayName}");
        }
        else
        {
            livehouseAudioSource.Pause();
            livehousePerformancePaused = true;
            status = SettingsText("演出已暂停", "PERFORMANCE PAUSED");
        }
    }

    private void StopLivehousePerformance()
    {
        if (livehouseAudioSource != null)
            livehouseAudioSource.Stop();
        livehousePerformanceStarted = false;
        livehousePerformancePaused = false;
        livehousePerformanceFinished = false;
        livehouseCountdownActive = false;
        livehousePerformerDragging = false;
        livehouseAudienceDraggingIndex = -1;
        livehousePosterDraggingIndex = -1;
        livehouseUpgradeOpen = false;
        livehouseUpgradeResumeAfterClose = false;
        ResetLivehouseCrowdComments();
    }

    private void ExitLivehouse()
    {
        StopLivehousePerformance();
        livehouseActive = false;
        livehouseSelectedSongId = "";
        status = SettingsText("已返回地下录音室",
            "BACK AT THE UNDERGROUND STUDIO");
    }

    private void DrawLivehouseView()
    {
        if (livehousePerformanceStarted &&
            (livehouseGameplay == null ||
             livehouseGameplay.Spawner.Notes.Count == 0) &&
            livehouseAudioSource != null && livehouseAudioSource.clip != null)
        {
            EnsureLivehouseGameplay(livehouseAudioSource.clip.length);
            livehouseGameplay.Update(livehouseAudioSource.time);
        }

        if (livehouseBackgroundTexture == null)
        {
            livehouseBackgroundTexture =
                LoadBundledTexture(LivehouseBackgroundResource);
            if (livehouseBackgroundTexture != null)
            {
                livehouseBackgroundTexture.filterMode = FilterMode.Point;
                livehouseBackgroundTexture.wrapMode = TextureWrapMode.Clamp;
            }
        }

        GUI.color = new Color(.008f, .006f, .013f);
        GUI.DrawTexture(new Rect(0f, 0f, 1180f, 760f), whiteTexture);
        if (livehouseBackgroundTexture != null)
        {
            GUI.color = Color.white;
            GUI.DrawTexture(new Rect(0f, 0f, 1180f, 760f),
                livehouseBackgroundTexture, ScaleMode.ScaleAndCrop);
        }
        GUI.color = new Color(.03f, .012f, .02f, .09f);
        GUI.DrawTexture(new Rect(0f, 0f, 1180f, 760f), whiteTexture);
        GUI.color = new Color(0f, 0f, 0f, .09f);
        for (var y = 1; y < 760; y += 4)
            GUI.DrawTexture(new Rect(0f, y, 1180f, 1f), whiteTexture);
        DrawLivehouseEvolutionDecor();
        DrawLivehouseLightPulse();
        DrawLivehouseAudience();
        DrawLivehousePerformer();
        GUI.color = Color.white;

        var song = FindMusicFile(livehouseSelectedSongId);
        DrawLivehouseNowPlaying(song);
        DrawLivehouseScoreHud();
        DrawLivehouseRhythmTrack();
        DrawLivehouseCrowdComments();

        if (!livehousePerformanceFinished && !livehouseUpgradeOpen)
        {
            var back = new Rect(22f, 684f, 178f, 50f);
            DrawLivehouseButtonFace(back,
                SettingsText("‹ 返回录音室", "‹ BACK TO STUDIO"), beatIce,
                back.Contains(Event.current.mousePosition));
            UseHandCursor(back);
            if (UiButton(back, new GUIContent("", SettingsText(
                    "结束演出并返回主页面", "END THE SET AND RETURN HOME")),
                    GUIStyle.none))
            {
                ExitLivehouse();
                return;
            }

            var upgrades = new Rect(216f, 684f, 220f, 50f);
            DrawLivehouseButtonFace(upgrades,
                SettingsText("升级场地", "VENUE UPGRADES"),
                new Color(1f, .72f, .25f),
                !livehouseCountdownActive &&
                upgrades.Contains(Event.current.mousePosition));
            var upgradeEnabled = GUI.enabled;
            GUI.enabled = upgradeEnabled && !livehouseCountdownActive;
            if (!livehouseCountdownActive) UseHandCursor(upgrades);
            if (UiButton(upgrades, GUIContent.none, GUIStyle.none))
                OpenLivehouseUpgradePanel();
            GUI.enabled = upgradeEnabled;

            var control = new Rect(927f, 684f, 231f, 50f);
            var controlLabel = livehouseCountdownActive
                ? SettingsText("准备开演…", "GET READY…")
                : !livehousePerformanceStarted
                ? SettingsText("开始表演", "START PERFORMANCE")
                : livehousePerformancePaused
                    ? SettingsText("继续演出", "RESUME SET")
                    : SettingsText("暂停演出", "PAUSE SET");
            DrawLivehouseButtonFace(control, controlLabel, beatRose,
                !livehouseCountdownActive &&
                control.Contains(Event.current.mousePosition));
            if (!livehouseCountdownActive) UseHandCursor(control);
            if (!livehouseCountdownActive &&
                UiButton(control, GUIContent.none, GUIStyle.none))
                ToggleLivehousePerformance();
        }
        if (livehouseUpgradeOpen)
            DrawLivehouseUpgradePanel();
        else
        {
            if (livehouseCountdownActive)
                DrawLivehouseCountdown();
            if (livehousePerformancePaused)
                DrawLivehousePausedOverlay();
            if (livehousePerformanceFinished)
                DrawLivehouseResult(song);
        }
        GUI.color = Color.white;
    }

    private void DrawLivehouseScoreHud()
    {
        if (livehouseGameplay == null) return;
        var panel = new Rect(789f, 18f, 369f, 91f);
        GUI.color = new Color(.005f, .004f, .012f, .88f);
        GUI.DrawTexture(panel, whiteTexture);
        GUI.color = beatIce;
        GUI.DrawTexture(new Rect(panel.xMax - 5f, panel.y, 5f,
            panel.height), whiteTexture);

        var label = new GUIStyle(phoneNavStyle)
        {
            alignment = TextAnchor.MiddleLeft,
            fontSize = 9,
            fontStyle = FontStyle.Bold
        };
        label.normal.textColor = new Color(.67f, .72f, .82f);
        GUI.color = Color.white;
        GUI.Label(new Rect(panel.x + 18f, panel.y + 7f, 130f, 18f),
            "LIVE SCORE", label);
        GUI.Label(new Rect(panel.x + 190f, panel.y + 7f, 150f, 18f),
            SettingsText("节奏连击", "FLOW COMBO"), label);

        var value = new GUIStyle(phoneHeaderStyle)
        {
            alignment = TextAnchor.MiddleLeft,
            fontSize = 28,
            fontStyle = FontStyle.Bold
        };
        value.normal.textColor = Color.white;
        GUI.Label(new Rect(panel.x + 18f, panel.y + 29f, 160f, 40f),
            livehouseGameplay.Score.ToString("000000"), value);
        value.normal.textColor = livehouseGameplay.Combo >= 5
            ? new Color(1f, .72f, .25f) : beatRose;
        GUI.Label(new Rect(panel.x + 190f, panel.y + 29f, 160f, 40f),
            $"FLOW x{livehouseGameplay.Combo}", value);
        GUI.color = Color.white;
    }

    private void DrawLivehouseRhythmTrack()
    {
        if (livehouseGameplay == null || !livehousePerformanceStarted ||
            livehouseCountdownActive)
            return;

        var impactOffset = LivehouseTrackImpactOffset();
        var panel = new Rect(LivehouseRhythmPanelX + impactOffset.x,
            127f + impactOffset.y, 384f, 532f);
        GUI.color = new Color(.004f, .003f, .011f, .76f);
        GUI.DrawTexture(panel, whiteTexture);
        GUI.color = new Color(beatRose.r, beatRose.g, beatRose.b, .72f);
        DrawLivehousePixelFrame(panel, 2f);

        var laneTop = 174f + impactOffset.y;
        var judgeY = 575f + impactOffset.y;
        const float laneWidth = 74f;
        const float laneGap = 14f;
        var laneStart = panel.x + 18f;
        var directions = new[]
        {
            LivehouseDirection.Left, LivehouseDirection.Down,
            LivehouseDirection.Up, LivehouseDirection.Right
        };
        for (var lane = 0; lane < directions.Length; lane++)
        {
            var x = laneStart + lane * (laneWidth + laneGap);
            GUI.color = lane % 2 == 0
                ? new Color(.08f, .055f, .10f, .72f)
                : new Color(.045f, .05f, .095f, .72f);
            GUI.DrawTexture(new Rect(x, laneTop, laneWidth,
                judgeY - laneTop + 49f), whiteTexture);
            DrawLivehouseArrow(new Rect(x + 8f, judgeY, 58f, 42f),
                directions[lane], new Color(1f, 1f, 1f, .35f), false);
        }

        GUI.color = new Color(1f, .25f, .55f, .92f);
        GUI.DrawTexture(new Rect(laneStart - 7f, judgeY - 4f,
            346f, 4f), whiteTexture);
        GUI.color = new Color(1f, .25f, .55f, .18f);
        GUI.DrawTexture(new Rect(laneStart - 7f, judgeY - 10f,
            346f, 16f), whiteTexture);

        var songTime = livehouseAudioSource == null
            ? 0f : livehouseAudioSource.time;
        var notes = livehouseGameplay.Spawner.Notes;
        for (var index = 0; index < notes.Count; index++)
        {
            var note = notes[index];
            if (!note.Spawned || note.Resolved) continue;
            var delta = note.HitTime - songTime;
            var normalized = 1f - delta / note.LeadTime;
            var y = Mathf.Lerp(laneTop + 8f, judgeY,
                Mathf.Clamp01(normalized));
            if (delta < 0f)
                y += Mathf.Clamp01(-delta / LivePerformanceManager.GoodWindow) *
                     32f;
            var lane = LivehouseLane(note.Direction);
            var x = laneStart + lane * (laneWidth + laneGap) + 8f;
            var close = Mathf.Abs(delta) <=
                        LivePerformanceManager.PerfectWindow;
            DrawLivehouseArrow(new Rect(x, y, 58f, 42f), note.Direction,
                close ? new Color(1f, .73f, .25f) : beatIce, true);
        }

        DrawLivehouseImpactFx(laneStart, laneTop, judgeY, laneWidth,
            laneGap);

        var guide = new GUIStyle(smallStyle)
        {
            alignment = TextAnchor.MiddleCenter,
            fontSize = 10,
            fontStyle = FontStyle.Bold
        };
        guide.normal.textColor = new Color(.72f, .68f, .80f);
        GUI.color = Color.white;
        var progress = livehouseAudioSource == null ||
                       livehouseAudioSource.clip == null ||
                       livehouseAudioSource.clip.length <= 0f
            ? 0f : livehouseAudioSource.time /
                   livehouseAudioSource.clip.length;
        var guideText = progress >= .20f
            ? SettingsText("双键需要同时按下", "HIT DOUBLE ARROWS TOGETHER")
            : progress >= .35f
                ? SettingsText("节奏正在加速", "THE FLOW IS SPEEDING UP")
                : SettingsText("方向键踩准判定线",
                    "HIT ARROWS ON THE BEAT LINE");
        GUI.Label(new Rect(panel.x + 8f, panel.y + 7f,
            panel.width - 16f, 28f), guideText, guide);
        DrawLivehouseJudgement(impactOffset);
        GUI.color = Color.white;
    }

    private Vector2 LivehouseTrackImpactOffset()
    {
        var age = Time.unscaledTime - livehouseFeedbackStartedAt;
        if (age < 0f || age > .24f) return Vector2.zero;
        var fade = 1f - age / .24f;
        var strength = livehouseFeedbackJudgement ==
                       LivehouseJudgement.Perfect ? 5f :
            livehouseFeedbackJudgement == LivehouseJudgement.Good ? 2.2f :
            4f;
        return new Vector2(Mathf.Sin(age * 192f) * strength * fade,
            Mathf.Sin(age * 147f + .7f) * strength * .42f * fade);
    }

    private void DrawLivehouseImpactFx(float laneStart, float laneTop,
        float judgeY, float laneWidth, float laneGap)
    {
        var age = Time.unscaledTime - livehouseFeedbackStartedAt;
        if (livehouseFeedbackJudgement == LivehouseJudgement.None ||
            age < 0f || age > .42f)
            return;

        var progress = Mathf.Clamp01(age / .42f);
        var fade = 1f - progress;
        var color = livehouseFeedbackJudgement ==
                    LivehouseJudgement.Perfect
            ? new Color(1f, .75f, .22f)
            : livehouseFeedbackJudgement == LivehouseJudgement.Good
                ? beatIce : warning;

        GUI.color = new Color(color.r, color.g, color.b, fade * .92f);
        GUI.DrawTexture(new Rect(laneStart - 10f, judgeY - 7f,
            352f, 10f), whiteTexture);

        var directionMask = livehouseFeedbackDirectionMask == 0
            ? 1 << (int)livehouseFeedbackDirection
            : livehouseFeedbackDirectionMask;
        var directions = new[]
        {
            LivehouseDirection.Left, LivehouseDirection.Down,
            LivehouseDirection.Up, LivehouseDirection.Right
        };
        for (var index = 0; index < directions.Length; index++)
        {
            var direction = directions[index];
            if ((directionMask & (1 << (int)direction)) == 0) continue;
            var lane = LivehouseLane(direction);
            var laneX = laneStart + lane * (laneWidth + laneGap);

            GUI.color = new Color(color.r, color.g, color.b,
                fade * (livehouseFeedbackJudgement ==
                        LivehouseJudgement.Perfect ? .28f : .18f));
            GUI.DrawTexture(new Rect(laneX, laneTop, laneWidth,
                judgeY - laneTop + 49f), whiteTexture);

            var expansion = progress * 80f;
            var burst = new Rect(laneX + 37f - (64f + expansion) * .5f,
                judgeY + 21f - (50f + expansion) * .5f,
                64f + expansion, 50f + expansion);
            GUI.color = new Color(color.r, color.g, color.b, fade);
            DrawLivehousePixelFrame(burst, progress < .34f ? 4f : 2f);

            if (livehouseFeedbackJudgement == LivehouseJudgement.Perfect)
            {
                var inner = new Rect(burst.x + 12f, burst.y + 9f,
                    burst.width - 24f, burst.height - 18f);
                GUI.color = new Color(1f, 1f, 1f, fade * .72f);
                DrawLivehousePixelFrame(inner, 2f);
            }
            else if (livehouseFeedbackJudgement == LivehouseJudgement.Miss)
            {
                for (var strip = 0; strip < 4; strip++)
                {
                    var stripDirection = strip % 2 == 0 ? -1f : 1f;
                    GUI.color = new Color(color.r, color.g, color.b,
                        fade * (.42f + strip * .09f));
                    GUI.DrawTexture(new Rect(laneX + stripDirection *
                        (8f + progress * 24f),
                        judgeY - 30f + strip * 19f,
                        laneWidth, 4f), whiteTexture);
                }
            }
        }
        GUI.color = Color.white;
    }

    private static int LivehouseLane(LivehouseDirection direction)
    {
        switch (direction)
        {
            case LivehouseDirection.Left: return 0;
            case LivehouseDirection.Down: return 1;
            case LivehouseDirection.Up: return 2;
            default: return 3;
        }
    }

    private void DrawLivehouseArrow(Rect rect, LivehouseDirection direction,
        Color accent, bool solid)
    {
        GUI.color = solid
            ? new Color(.015f, .012f, .027f, .98f)
            : new Color(.015f, .012f, .027f, .45f);
        GUI.DrawTexture(rect, whiteTexture);
        GUI.color = accent;
        DrawLivehousePixelFrame(rect, solid ? 3f : 2f);
        var style = new GUIStyle(phoneHeaderStyle)
        {
            alignment = TextAnchor.MiddleCenter,
            fontSize = 29,
            fontStyle = FontStyle.Bold
        };
        style.normal.textColor = accent;
        GUI.color = Color.white;
        GUI.Label(rect, LivehouseArrowGlyph(direction), style);
    }

    private static string LivehouseArrowGlyph(LivehouseDirection direction)
    {
        switch (direction)
        {
            case LivehouseDirection.Up: return "↑";
            case LivehouseDirection.Down: return "↓";
            case LivehouseDirection.Left: return "←";
            default: return "→";
        }
    }

    private void DrawLivehouseJudgement(Vector2 impactOffset)
    {
        var age = Time.unscaledTime - livehouseFeedbackStartedAt;
        if (livehouseFeedbackJudgement == LivehouseJudgement.None ||
            age < 0f || age > .72f)
            return;
        string text;
        Color color;
        switch (livehouseFeedbackJudgement)
        {
            case LivehouseJudgement.Perfect:
                text = "ON BEAT!";
                color = new Color(1f, .75f, .25f);
                break;
            case LivehouseJudgement.Good:
                text = "KEEP FLOW";
                color = beatIce;
                break;
            default:
                text = "MISS";
                color = warning;
                break;
        }
        var style = new GUIStyle(phoneHeaderStyle)
        {
            alignment = TextAnchor.MiddleCenter,
            fontSize = 22,
            fontStyle = FontStyle.Bold
        };
        style.normal.textColor = color;
        GUI.color = Color.white;
        var rise = Mathf.Clamp01(age / .72f) * 13f;
        GUI.Label(new Rect(LivehouseRhythmPanelX + 11f + impactOffset.x,
            129f + impactOffset.y - rise, 360f, 52f), text, style);
    }

    private void DrawLivehouseAudience()
    {
        var state = livehouseGameplay == null
            ? AudienceReactionState.Idle
            : livehouseGameplay.Audience.State;
        EnsureLivehouseAudiencePositions();

        var firstBody = new Rect(livehouseAudiencePositions[0].x,
            livehouseAudiencePositions[0].y, 126f, 256f);
        var secondBody = new Rect(livehouseAudiencePositions[1].x,
            livehouseAudiencePositions[1].y, 136f, 272f);
        HandleLivehouseAudienceDrag(0, firstBody);
        HandleLivehouseAudienceDrag(1, secondBody);
        firstBody.position = livehouseAudiencePositions[0];
        secondBody.position = livehouseAudiencePositions[1];

        if (livehouseAudienceTexture == null)
        {
            livehouseAudienceTexture =
                LoadBundledTexture(LivehouseAudienceResource);
            ConfigureBundledTexture(livehouseAudienceTexture);
        }

        if (livehouseAudienceTexture != null)
        {
            DrawLivehouseAudienceSprite(firstBody,
                LivehouseAudienceFrameUv(0, state, 0f), 0f, state);
            DrawLivehouseAudienceSprite(secondBody,
                LivehouseAudienceFrameUv(1, state, 1.7f), 1.7f, state);
            DrawLivehouseAudienceDragHint(0, firstBody);
            DrawLivehouseAudienceDragHint(1, secondBody);
            return;
        }

        DrawLivehouseAudienceMember(firstBody.x + 50f,
            firstBody.y + 89f, 0f, state, false);
        DrawLivehouseAudienceMember(secondBody.x + 56f,
            secondBody.y + 71f, 1.7f, state, true);
        DrawLivehouseAudienceDragHint(0, firstBody);
        DrawLivehouseAudienceDragHint(1, secondBody);
    }

    private void EnsureLivehouseAudiencePositions()
    {
        if (livehouseAudiencePositionsLoaded) return;
        livehouseAudiencePositions[0] = ClampLivehouseAudiencePosition(0,
            new Vector2(PlayerPrefs.GetFloat(LivehouseAudience1XKey, 820f),
                PlayerPrefs.GetFloat(LivehouseAudience1YKey, 426f)));
        livehouseAudiencePositions[1] = ClampLivehouseAudiencePosition(1,
            new Vector2(PlayerPrefs.GetFloat(LivehouseAudience2XKey, 1004f),
                PlayerPrefs.GetFloat(LivehouseAudience2YKey, 404f)));
        livehouseAudiencePositionsLoaded = true;
    }

    private void HandleLivehouseAudienceDrag(int index, Rect body)
    {
        if (livehousePerformanceFinished || livehouseUpgradeOpen ||
            Event.current == null) return;
        var current = Event.current;
        var hitRect = new Rect(body.x + 10f, body.y + 18f,
            body.width - 20f, body.height - 24f);
        if (hitRect.Contains(current.mousePosition)) UseHandCursor(hitRect);

        if (current.type == EventType.MouseDown && current.button == 0 &&
            hitRect.Contains(current.mousePosition))
        {
            livehouseAudienceDraggingIndex = index;
            livehouseAudienceDragStartPointer = current.mousePosition;
            livehouseAudienceDragStartPosition =
                livehouseAudiencePositions[index];
            current.Use();
            return;
        }

        if (current.type == EventType.MouseDrag && current.button == 0 &&
            livehouseAudienceDraggingIndex == index)
        {
            livehouseAudiencePositions[index] =
                ClampLivehouseAudiencePosition(index,
                    livehouseAudienceDragStartPosition +
                    current.mousePosition -
                    livehouseAudienceDragStartPointer);
            current.Use();
            return;
        }

        if (current.type == EventType.MouseUp && current.button == 0 &&
            livehouseAudienceDraggingIndex == index)
        {
            livehouseAudienceDraggingIndex = -1;
            var xKey = index == 0 ? LivehouseAudience1XKey :
                LivehouseAudience2XKey;
            var yKey = index == 0 ? LivehouseAudience1YKey :
                LivehouseAudience2YKey;
            PlayerPrefs.SetFloat(xKey, livehouseAudiencePositions[index].x);
            PlayerPrefs.SetFloat(yKey, livehouseAudiencePositions[index].y);
            PlayerPrefs.Save();
            status = SettingsText("观众位置已保存",
                "AUDIENCE POSITION SAVED");
            current.Use();
        }
    }

    private static Vector2 ClampLivehouseAudiencePosition(int index,
        Vector2 position)
    {
        var width = index == 0 ? 126f : 136f;
        var height = index == 0 ? 256f : 272f;
        return new Vector2(Mathf.Clamp(position.x, 0f, 1180f - width),
            Mathf.Clamp(position.y, 110f, 684f - height));
    }

    private void DrawLivehouseAudienceDragHint(int index, Rect body)
    {
        var hovered = !livehousePerformanceFinished &&
                      body.Contains(Event.current.mousePosition);
        if (!hovered && livehouseAudienceDraggingIndex != index) return;

        var hintRect = new Rect(body.x - 8f, body.y - 23f,
            body.width + 16f, 21f);
        GUI.color = new Color(0f, 0f, 0f, .76f);
        GUI.DrawTexture(hintRect, whiteTexture);
        var hintStyle = new GUIStyle(phoneNavStyle)
        {
            alignment = TextAnchor.MiddleCenter,
            fontSize = 8,
            fontStyle = FontStyle.Bold
        };
        hintStyle.normal.textColor = beatIce;
        GUI.color = Color.white;
        GUI.Label(hintRect,
            SettingsText("拖动观众", "DRAG AUDIENCE"), hintStyle);
    }

    private void DrawLivehouseAudienceSprite(Rect body, Rect sourceUv,
        float phase, AudienceReactionState state)
    {
        var time = livehousePerformancePaused
            ? livehouseAudioSource == null ? 0f : livehouseAudioSource.time
            : Time.unscaledTime;
        var bob = state == AudienceReactionState.Bored
            ? 0f : Mathf.Sin(time * (state == AudienceReactionState.Cheer
                ? 6.2f : 2.1f) + phase) *
                (state == AudienceReactionState.Cheer ? 8f : 2f);
        var sway = state == AudienceReactionState.Bored
            ? 0f : Mathf.Sin(time * 1.8f + phase) *
                (state == AudienceReactionState.Cheer ? 6f : 2f);

        body.x += sway;
        body.y += bob;
        GUI.color = state == AudienceReactionState.Bored
            ? new Color(.62f, .65f, .75f, .78f)
            : state == AudienceReactionState.Cheer
                ? Color.white
                : new Color(.91f, .91f, .96f, .96f);
        GUI.DrawTextureWithTexCoords(body, livehouseAudienceTexture,
            sourceUv, true);
        GUI.color = Color.white;
    }

    private static Rect LivehouseAudienceFrameUv(int audienceIndex,
        AudienceReactionState state, float phase)
    {
        var time = Time.unscaledTime + phase;
        float x;
        float width;
        if (audienceIndex == 0)
        {
            width = 118f;
            if (state == AudienceReactionState.Bored)
                x = 258f; // Phone pose.
            else if (state == AudienceReactionState.Cheer)
                x = Mathf.FloorToInt(time * 4.5f) % 2 == 0
                    ? 380f : 494f;
            else
                x = Mathf.FloorToInt(time * 1.25f) % 2 == 0
                    ? 22f : 145f;
        }
        else
        {
            width = 128f;
            if (state == AudienceReactionState.Bored)
                x = 1382f; // Phone pose.
            else if (state == AudienceReactionState.Cheer)
                x = Mathf.FloorToInt(time * 4.5f) % 2 == 0
                    ? 1137f : 1255f;
            else
                x = Mathf.FloorToInt(time * 1.25f) % 2 == 0
                    ? 886f : 1010f;
        }

        const float atlasWidth = 1536f;
        const float atlasHeight = 1024f;
        const float sourceY = 256f;
        const float sourceHeight = 256f;
        return new Rect(x / atlasWidth,
            1f - (sourceY + sourceHeight) / atlasHeight,
            width / atlasWidth, sourceHeight / atlasHeight);
    }

    private void DrawLivehousePerformer()
    {
        if (livehousePerformerTexture == null)
        {
            livehousePerformerTexture =
                LoadBundledTexture(LivehousePerformerResource);
            ConfigureBundledTexture(livehousePerformerTexture);
        }
        if (livehousePerformerTexture == null) return;
        EnsureLivehousePerformerPosition();

        var animationTime = livehouseAudioSource != null &&
                            livehouseAudioSource.isPlaying
            ? livehouseAudioSource.time
            : Time.unscaledTime;
        var frame = Mathf.FloorToInt(animationTime * 2.4f) % 2;
        var reactionAge = Time.unscaledTime - livehouseFeedbackStartedAt;
        if (reactionAge >= 0f && reactionAge <= .42f)
            frame = livehouseFeedbackJudgement == LivehouseJudgement.Miss
                ? 3 : 2;
        if (livehousePerformancePaused) frame = 0;

        var bob = livehousePerformancePaused ? 0f :
            Mathf.Sin(animationTime * 4.8f) * 1.8f;
        var body = new Rect(livehousePerformerPosition.x,
            livehousePerformerPosition.y + bob, 170f, 340f);
        HandleLivehousePerformerDrag(body);
        body.x = livehousePerformerPosition.x;
        body.y = livehousePerformerPosition.y + bob;
        GUI.color = livehouseCountdownActive
            ? new Color(.86f, .88f, .96f, .94f)
            : Color.white;
        GUI.DrawTextureWithTexCoords(body, livehousePerformerTexture,
            new Rect(frame * .25f, 0f, .25f, 1f), true);

        var hitRect = LivehousePerformerDragRect(body);
        var hovered = !livehousePerformanceFinished &&
                      hitRect.Contains(Event.current.mousePosition);
        if (hovered || livehousePerformerDragging)
        {
            GUI.color = new Color(0f, 0f, 0f, .76f);
            var hintRect = new Rect(body.x - 12f, body.y - 27f,
                body.width + 24f, 24f);
            GUI.DrawTexture(hintRect, whiteTexture);
            var hintStyle = new GUIStyle(phoneNavStyle)
            {
                alignment = TextAnchor.MiddleCenter,
                fontSize = 9,
                fontStyle = FontStyle.Bold
            };
            hintStyle.normal.textColor = beatIce;
            GUI.color = Color.white;
            GUI.Label(hintRect,
                SettingsText("拖动调整位置", "DRAG TO POSITION"),
                hintStyle);
        }
        GUI.color = Color.white;
    }

    private void EnsureLivehousePerformerPosition()
    {
        if (livehousePerformerPositionLoaded) return;
        livehousePerformerPosition = new Vector2(
            PlayerPrefs.GetFloat(LivehousePerformerXKey, 604f),
            PlayerPrefs.GetFloat(LivehousePerformerYKey, 405f));
        livehousePerformerPosition = ClampLivehousePerformerPosition(
            livehousePerformerPosition);
        livehousePerformerPositionLoaded = true;
    }

    private void HandleLivehousePerformerDrag(Rect body)
    {
        if (livehousePerformanceFinished || livehouseUpgradeOpen ||
            Event.current == null) return;
        var current = Event.current;
        var hitRect = LivehousePerformerDragRect(body);
        if (hitRect.Contains(current.mousePosition)) UseHandCursor(hitRect);

        if (current.type == EventType.MouseDown && current.button == 0 &&
            hitRect.Contains(current.mousePosition))
        {
            livehousePerformerDragging = true;
            livehousePerformerDragStartPointer = current.mousePosition;
            livehousePerformerDragStartPosition =
                livehousePerformerPosition;
            current.Use();
            return;
        }

        if (current.type == EventType.MouseDrag && current.button == 0 &&
            livehousePerformerDragging)
        {
            livehousePerformerPosition = ClampLivehousePerformerPosition(
                livehousePerformerDragStartPosition +
                current.mousePosition - livehousePerformerDragStartPointer);
            current.Use();
            return;
        }

        if (current.type == EventType.MouseUp && current.button == 0 &&
            livehousePerformerDragging)
        {
            livehousePerformerDragging = false;
            PlayerPrefs.SetFloat(LivehousePerformerXKey,
                livehousePerformerPosition.x);
            PlayerPrefs.SetFloat(LivehousePerformerYKey,
                livehousePerformerPosition.y);
            PlayerPrefs.Save();
            status = SettingsText("主角位置已保存",
                "PERFORMER POSITION SAVED");
            current.Use();
        }
    }

    private static Rect LivehousePerformerDragRect(Rect body)
    {
        return new Rect(body.x + 18f, body.y + 54f,
            body.width - 36f, body.height - 78f);
    }

    private static Vector2 ClampLivehousePerformerPosition(
        Vector2 position)
    {
        return new Vector2(Mathf.Clamp(position.x, 0f, 1010f),
            Mathf.Clamp(position.y, 0f, 420f));
    }

    private void DrawLivehouseAudienceMember(float x, float y, float phase,
        AudienceReactionState state, bool jacket)
    {
        var time = livehousePerformancePaused
            ? livehouseAudioSource == null ? 0f : livehouseAudioSource.time
            : Time.unscaledTime;
        var idleBob = state == AudienceReactionState.Bored
            ? 0f : Mathf.Sin(time * (state == AudienceReactionState.Cheer
                ? 6.2f : 2.1f) + phase) *
                (state == AudienceReactionState.Cheer ? 7f : 2f);
        var sway = state == AudienceReactionState.Bored
            ? 0f : Mathf.Sin(time * 1.8f + phase) *
                (state == AudienceReactionState.Cheer ? 8f : 3f);
        var baseColor = jacket
            ? new Color(.10f, .13f, .20f, .97f)
            : new Color(.16f, .075f, .12f, .97f);
        var edgeColor = state == AudienceReactionState.Cheer
            ? new Color(1f, .33f, .58f, .92f)
            : state == AudienceReactionState.Bored
                ? new Color(.32f, .36f, .48f, .82f)
                : new Color(.56f, .25f, .48f, .74f);
        var headY = y + idleBob;

        GUI.color = baseColor;
        GUI.DrawTexture(new Rect(x - 13f + sway, headY, 34f, 35f),
            whiteTexture);
        GUI.DrawTexture(new Rect(x - 22f + sway, headY + 34f, 52f, 77f),
            whiteTexture);
        GUI.DrawTexture(new Rect(x - 18f + sway, headY + 108f, 20f, 48f),
            whiteTexture);
        GUI.DrawTexture(new Rect(x + 10f + sway, headY + 108f, 20f, 48f),
            whiteTexture);

        if (state == AudienceReactionState.Cheer)
        {
            var wave = Mathf.Sin(time * 7.4f + phase) * 8f;
            GUI.DrawTexture(new Rect(x - 39f + sway, headY + 25f - wave,
                15f, 67f), whiteTexture);
            GUI.DrawTexture(new Rect(x + 31f + sway, headY + 18f + wave,
                15f, 72f), whiteTexture);
            GUI.color = edgeColor;
            GUI.DrawTexture(new Rect(x - 40f + sway, headY + 20f - wave,
                17f, 9f), whiteTexture);
            GUI.DrawTexture(new Rect(x + 30f + sway, headY + 13f + wave,
                17f, 9f), whiteTexture);
        }
        else if (state == AudienceReactionState.Bored)
        {
            GUI.DrawTexture(new Rect(x - 32f, headY + 47f, 14f, 55f),
                whiteTexture);
            GUI.DrawTexture(new Rect(x + 27f, headY + 47f, 14f, 55f),
                whiteTexture);
            GUI.color = beatIce;
            GUI.DrawTexture(new Rect(x + 28f, headY + 72f, 19f, 27f),
                whiteTexture);
            GUI.color = new Color(.75f, .92f, 1f, .88f);
            GUI.DrawTexture(new Rect(x + 31f, headY + 75f, 13f, 19f),
                whiteTexture);
        }
        else
        {
            GUI.DrawTexture(new Rect(x - 34f + sway, headY + 43f,
                14f, 59f), whiteTexture);
            GUI.DrawTexture(new Rect(x + 29f + sway, headY + 43f,
                14f, 59f), whiteTexture);
        }

        GUI.color = edgeColor;
        GUI.DrawTexture(new Rect(x - 13f + sway, headY, 34f, 4f),
            whiteTexture);
        GUI.DrawTexture(new Rect(x - 22f + sway, headY + 34f, 52f, 4f),
            whiteTexture);
        GUI.color = Color.white;
    }

    private void DrawLivehouseCrowdComments()
    {
        if (!livehousePerformanceStarted || livehouseCountdownActive ||
            livehousePerformanceFinished || livehouseUpgradeOpen ||
            livehouseCrowdComments.Count == 0) return;

        var latest = livehouseCrowdComments[
            livehouseCrowdComments.Count - 1];
        var left = Mathf.Min(livehouseAudiencePositions[0].x,
            livehouseAudiencePositions[1].x);
        var right = Mathf.Max(livehouseAudiencePositions[0].x + 126f,
            livehouseAudiencePositions[1].x + 136f);
        var crowdTop = Mathf.Min(livehouseAudiencePositions[0].y,
            livehouseAudiencePositions[1].y);
        var width = Mathf.Clamp(right - left + 140f, 300f, 620f);
        var center = (left + right) * .5f;
        var line = new Rect(
            Mathf.Clamp(center - width * .5f, 8f, 1172f - width),
            Mathf.Clamp(crowdTop - 38f, 112f, 642f), width, 32f);
        var style = new GUIStyle(phoneHeaderStyle)
        {
            alignment = TextAnchor.MiddleCenter,
            fontSize = 16,
            fontStyle = FontStyle.Bold,
            wordWrap = false,
            clipping = TextClipping.Clip
        };
        var content = new GUIContent(latest.text);
        while (style.fontSize > 10 && style.CalcSize(content).x > line.width)
            style.fontSize--;
        style.normal.textColor = new Color(.015f, .01f, .018f, 1f);
        GUI.color = Color.white;
        GUI.Label(line, content, style);
        GUI.color = Color.white;
    }

    private void DrawLivehouseCountdown()
    {
        var seconds = Mathf.Clamp(Mathf.CeilToInt(
            livehouseCountdownEndsAt - Time.unscaledTime), 1,
            Mathf.RoundToInt(LivehouseCountdownDuration));

        GUI.color = new Color(.002f, .001f, .008f, .64f);
        GUI.DrawTexture(new Rect(0f, 0f, 1180f, 760f), whiteTexture);

        var panel = new Rect(420f, 180f, 340f, 326f);
        GUI.color = new Color(.012f, .008f, .026f, .97f);
        GUI.DrawTexture(panel, whiteTexture);
        GUI.color = beatRose;
        DrawLivehousePixelFrame(panel, 3f);

        var readyStyle = new GUIStyle(phoneHeaderStyle)
        {
            alignment = TextAnchor.MiddleCenter,
            fontSize = 22,
            fontStyle = FontStyle.Bold
        };
        readyStyle.normal.textColor = beatIce;
        var numberStyle = new GUIStyle(phoneHeaderStyle)
        {
            alignment = TextAnchor.MiddleCenter,
            fontSize = 112,
            fontStyle = FontStyle.Bold
        };
        numberStyle.normal.textColor = new Color(1f, .30f, .62f);
        var hintStyle = new GUIStyle(phoneNavStyle)
        {
            alignment = TextAnchor.MiddleCenter,
            fontSize = 12,
            fontStyle = FontStyle.Bold
        };
        hintStyle.normal.textColor = new Color(.80f, .77f, .88f);

        GUI.color = Color.white;
        GUI.Label(new Rect(panel.x + 20f, panel.y + 25f,
            panel.width - 40f, 42f),
            SettingsText("准备登台", "GET READY"), readyStyle);
        GUI.Label(new Rect(panel.x + 20f, panel.y + 66f,
            panel.width - 40f, 164f), seconds.ToString(), numberStyle);
        GUI.Label(new Rect(panel.x + 20f, panel.y + 240f,
            panel.width - 40f, 44f),
            SettingsText("跟着节奏按方向键", "FOLLOW THE ARROW KEYS"),
            hintStyle);
        GUI.color = Color.white;
    }

    private void DrawLivehousePausedOverlay()
    {
        GUI.color = new Color(0f, 0f, 0f, .45f);
        GUI.DrawTexture(new Rect(0f, 0f, 1180f, 760f), whiteTexture);
        var style = new GUIStyle(phoneHeaderStyle)
        {
            alignment = TextAnchor.MiddleCenter,
            fontSize = 38,
            fontStyle = FontStyle.Bold
        };
        style.normal.textColor = Color.white;
        GUI.color = Color.white;
        GUI.Label(new Rect(300f, 325f, 580f, 70f),
            SettingsText("演出暂停", "SET PAUSED"), style);
    }

    private void DrawLivehouseResult(MusicFileData song)
    {
        if (livehouseGameplay == null) return;
        GUI.color = new Color(.002f, .001f, .008f, .76f);
        GUI.DrawTexture(new Rect(0f, 0f, 1180f, 760f), whiteTexture);
        var panel = new Rect(332f, 114f, 516f, 530f);
        GUI.color = new Color(.012f, .008f, .024f, .995f);
        GUI.DrawTexture(panel, whiteTexture);
        GUI.color = beatRose;
        DrawLivehousePixelFrame(panel, 3f);

        var title = new GUIStyle(phoneHeaderStyle)
        {
            alignment = TextAnchor.MiddleCenter,
            fontSize = 32,
            fontStyle = FontStyle.Bold
        };
        title.normal.textColor = Color.white;
        GUI.color = Color.white;
        GUI.Label(new Rect(panel.x + 20f, panel.y + 24f,
            panel.width - 40f, 50f), "LIVE RESULT", title);
        var songName = song == null || string.IsNullOrWhiteSpace(song.displayName)
            ? SettingsText("未知作品", "UNKNOWN TRACK") : song.displayName;
        var subtitle = new GUIStyle(smallStyle)
        {
            alignment = TextAnchor.MiddleCenter,
            fontSize = 12,
            clipping = TextClipping.Clip
        };
        subtitle.normal.textColor = new Color(.70f, .66f, .78f);
        GUI.Label(new Rect(panel.x + 38f, panel.y + 72f,
            panel.width - 76f, 24f), songName, subtitle);

        DrawLivehouseResultRow(panel.y + 118f,
            SettingsText("得分", "SCORE"),
            livehouseGameplay.Score.ToString("000000"), beatRose);
        DrawLivehouseResultRow(panel.y + 176f, "PERFECT",
            livehouseGameplay.PerfectCount.ToString(),
            new Color(1f, .73f, .25f));
        DrawLivehouseResultRow(panel.y + 224f, "GOOD",
            livehouseGameplay.GoodCount.ToString(), beatIce);
        DrawLivehouseResultRow(panel.y + 272f, "MISS",
            livehouseGameplay.MissCount.ToString(), warning);
        DrawLivehouseResultRow(panel.y + 320f,
            SettingsText("最高连击", "MAX FLOW"),
            $"x{livehouseGameplay.MaxCombo}", acid);
        DrawLivehouseResultRow(panel.y + 368f,
            SettingsText("演出收入", "SHOW REWARD"),
            $"¥{livehouseLastPerformanceIncome}  ·  +{livehouseLastPerformanceFans} FANS",
            new Color(1f, .72f, .25f));

        var replay = new Rect(panel.x + 38f, panel.yMax - 82f, 202f, 48f);
        var exit = new Rect(panel.xMax - 240f, panel.yMax - 82f, 202f, 48f);
        DrawLivehouseButtonFace(replay,
            SettingsText("再演一次", "PLAY AGAIN"), beatRose,
            replay.Contains(Event.current.mousePosition));
        DrawLivehouseButtonFace(exit,
            SettingsText("返回录音室", "BACK TO STUDIO"), beatIce,
            exit.Contains(Event.current.mousePosition));
        UseHandCursor(replay);
        UseHandCursor(exit);
        if (UiButton(replay, GUIContent.none, GUIStyle.none))
            ToggleLivehousePerformance();
        if (UiButton(exit, GUIContent.none, GUIStyle.none))
            ExitLivehouse();
        GUI.color = Color.white;
    }

    private void DrawLivehouseResultRow(float y, string label, string value,
        Color accent)
    {
        var row = new Rect(378f, y, 424f, 42f);
        GUI.color = new Color(.035f, .026f, .052f, .96f);
        GUI.DrawTexture(row, whiteTexture);
        GUI.color = accent;
        GUI.DrawTexture(new Rect(row.x, row.y, 4f, row.height), whiteTexture);
        var labelStyle = new GUIStyle(phoneNavStyle)
        {
            alignment = TextAnchor.MiddleLeft,
            fontSize = 12,
            fontStyle = FontStyle.Bold
        };
        labelStyle.normal.textColor = new Color(.78f, .74f, .84f);
        var valueStyle = new GUIStyle(phoneHeaderStyle)
        {
            alignment = TextAnchor.MiddleRight,
            fontSize = 21,
            fontStyle = FontStyle.Bold
        };
        valueStyle.normal.textColor = accent;
        GUI.color = Color.white;
        GUI.Label(new Rect(row.x + 18f, row.y, 220f, row.height), label,
            labelStyle);
        GUI.Label(new Rect(row.x + 220f, row.y, row.width - 238f,
            row.height), value, valueStyle);
    }

    private void DrawLivehouseNowPlaying(MusicFileData song)
    {
        var panel = new Rect(20f, 18f, 518f, 91f);
        GUI.color = new Color(.005f, .004f, .012f, .88f);
        GUI.DrawTexture(panel, whiteTexture);
        GUI.color = beatRose;
        GUI.DrawTexture(new Rect(panel.x, panel.y, 5f, panel.height),
            whiteTexture);
        GUI.color = Color.white;

        var liveStyle = new GUIStyle(phoneNavStyle)
        {
            alignment = TextAnchor.MiddleLeft,
            fontSize = 10,
            fontStyle = FontStyle.Bold
        };
        var pulse = .68f + Mathf.Sin(Time.unscaledTime * 5.2f) * .28f;
        liveStyle.normal.textColor = new Color(1f, .30f, .38f, pulse);
        var state = livehousePerformanceFinished
            ? SettingsText("演出结束", "SET COMPLETE")
            : livehousePerformancePaused
                ? SettingsText("暂停", "PAUSED")
                : SettingsText("现场演出", "LIVE NOW");
        GUI.Label(new Rect(panel.x + 19f, panel.y + 7f,
            panel.width - 38f, 18f), $"● LIVEHOUSE  //  {state}", liveStyle);

        var songName = song == null || string.IsNullOrWhiteSpace(song.displayName)
            ? SettingsText("未知作品", "UNKNOWN TRACK") : song.displayName;
        var nameStyle = new GUIStyle(phoneHeaderStyle)
        {
            alignment = TextAnchor.MiddleLeft,
            fontSize = 21,
            clipping = TextClipping.Clip
        };
        nameStyle.normal.textColor = Color.white;
        GUI.Label(new Rect(panel.x + 19f, panel.y + 27f,
            panel.width - 38f, 34f), songName, nameStyle);

        var progress = LivehouseProgress();
        var track = new Rect(panel.x + 19f, panel.y + 69f,
            panel.width - 92f, 8f);
        GUI.color = new Color(.20f, .16f, .23f, .96f);
        GUI.DrawTexture(track, whiteTexture);
        GUI.color = beatRose;
        GUI.DrawTexture(new Rect(track.x, track.y,
            track.width * progress, track.height), whiteTexture);
        GUI.color = Color.white;
        GUI.Label(new Rect(track.xMax + 8f, panel.y + 61f, 58f, 24f),
            LivehouseTimeLabel(song), smallStyle);
    }

    private float LivehouseProgress()
    {
        if (!livehousePerformanceStarted) return 0f;
        if (livehouseAudioSource == null ||
            livehouseAudioSource.clip == null ||
            livehouseAudioSource.clip.length <= .01f)
            return livehousePerformanceFinished ? 1f : 0f;
        return Mathf.Clamp01(livehouseAudioSource.time /
                             livehouseAudioSource.clip.length);
    }

    private string LivehouseTimeLabel(MusicFileData song)
    {
        if (song == null || song.clip == null) return "--:--";
        var seconds = !livehousePerformanceStarted ||
                      livehouseAudioSource == null ? 0f :
            livehouseAudioSource.time;
        return TimeSpan.FromSeconds(seconds).ToString(@"mm\:ss");
    }

    private void DrawLivehouseEvolutionDecor()
    {
        if (livehouseData == null) livehouseData = new LivehouseData();
        var stageLevel = Mathf.Clamp(livehouseData.stageLevel, 0, 3);
        if (stageLevel >= 1)
        {
            var backdrop = new Rect(430f, 138f, 480f, 318f);
            GUI.color = new Color(.006f, .005f, .012f, .78f);
            GUI.DrawTexture(backdrop, whiteTexture);
            GUI.color = new Color(.32f, .30f, .38f, .92f);
            GUI.DrawTexture(new Rect(410f, 126f, 520f, 8f), whiteTexture);
            GUI.DrawTexture(new Rect(418f, 126f, 7f, 335f), whiteTexture);
            GUI.DrawTexture(new Rect(915f, 126f, 7f, 335f), whiteTexture);
            GUI.color = new Color(.035f, .028f, .048f, .98f);
            GUI.DrawTexture(new Rect(444f, 343f, 54f, 126f), whiteTexture);
            GUI.DrawTexture(new Rect(842f, 343f, 54f, 126f), whiteTexture);
            GUI.color = beatRose;
            DrawLivehousePixelFrame(new Rect(444f, 343f, 54f, 126f), 2f);
            DrawLivehousePixelFrame(new Rect(842f, 343f, 54f, 126f), 2f);
        }

        if (stageLevel >= 2)
        {
            var screen = new Rect(512f, 164f, 316f, 142f);
            GUI.color = new Color(.012f, .018f, .032f, .98f);
            GUI.DrawTexture(screen, whiteTexture);
            GUI.color = beatIce;
            DrawLivehousePixelFrame(screen, 3f);
            for (var bar = 0; bar < 12; bar++)
            {
                var height = 16f + Mathf.Abs(Mathf.Sin(
                    Time.unscaledTime * 2.2f + bar * .71f)) * 76f;
                GUI.color = bar % 2 == 0
                    ? new Color(1f, .20f, .52f, .52f)
                    : new Color(.20f, .86f, 1f, .48f);
                GUI.DrawTexture(new Rect(screen.x + 15f + bar * 24f,
                    screen.yMax - 15f - height, 11f, height), whiteTexture);
            }
            GUI.color = new Color(.72f, .70f, .85f, .10f);
            GUI.DrawTexture(new Rect(382f, 420f, 220f, 48f), whiteTexture);
            GUI.DrawTexture(new Rect(738f, 414f, 230f, 54f), whiteTexture);
        }

        if (stageLevel >= 3)
        {
            var logoStyle = new GUIStyle(phoneHeaderStyle)
            {
                alignment = TextAnchor.MiddleCenter,
                fontSize = 27,
                fontStyle = FontStyle.Bold
            };
            logoStyle.normal.textColor = Color.white;
            GUI.color = Color.white;
            GUI.Label(new Rect(520f, 205f, 300f, 54f),
                "RAP OR DIE", logoStyle);
            GUI.color = new Color(.025f, .022f, .035f, .98f);
            GUI.DrawTexture(new Rect(392f, 360f, 29f, 58f), whiteTexture);
            GUI.DrawTexture(new Rect(920f, 360f, 29f, 58f), whiteTexture);
            GUI.color = new Color(1f, .24f, .52f, .95f);
            GUI.DrawTexture(new Rect(396f, 364f, 21f, 13f), whiteTexture);
            GUI.DrawTexture(new Rect(924f, 364f, 21f, 13f), whiteTexture);
        }

        DrawLivehousePosterWall();
        GUI.color = Color.white;
    }

    private void DrawLivehousePosterWall()
    {
        var level = livehouseData == null ? 0 :
            Mathf.Clamp(livehouseData.posterWallLevel, 0, 3);
        if (level <= 0) return;
        EnsureLivehousePosterPositions();
        for (var index = 0; index < livehousePosterPositions.Length; index++)
        {
            if (LivehousePosterUnlockLevels[index] > level) continue;
            if (livehousePosterTextures[index] == null)
            {
                livehousePosterTextures[index] =
                    LoadBundledTexture(LivehousePosterResources[index]);
                ConfigureBundledTexture(livehousePosterTextures[index]);
            }
            if (livehousePosterTextures[index] == null) continue;

            var size = LivehousePosterSize(index);
            var body = new Rect(livehousePosterPositions[index], size);
            HandleLivehousePosterDrag(index, body);
            body.position = livehousePosterPositions[index];
            GUI.color = Color.white;
            GUI.DrawTexture(body, livehousePosterTextures[index],
                ScaleMode.ScaleToFit, true);
            DrawLivehousePosterDragHint(index, body);
        }
        GUI.color = Color.white;
    }

    private void EnsureLivehousePosterPositions()
    {
        if (livehousePosterPositionsLoaded) return;
        var defaults = new[]
        {
            new Vector2(900f, 148f),
            new Vector2(1024f, 160f),
            new Vector2(774f, 146f),
            new Vector2(824f, 306f),
            new Vector2(1038f, 318f),
            new Vector2(920f, 326f),
            new Vector2(1080f, 160f)
        };
        for (var index = 0; index < livehousePosterPositions.Length; index++)
        {
            livehousePosterPositions[index] = ClampLivehousePosterPosition(
                index, new Vector2(
                    PlayerPrefs.GetFloat(LivehousePosterXKeys[index],
                        defaults[index].x),
                    PlayerPrefs.GetFloat(LivehousePosterYKeys[index],
                        defaults[index].y)));
        }
        livehousePosterPositionsLoaded = true;
    }

    private void HandleLivehousePosterDrag(int index, Rect body)
    {
        if (livehousePerformanceFinished || livehouseUpgradeOpen ||
            Event.current == null) return;
        var current = Event.current;
        if (body.Contains(current.mousePosition)) UseHandCursor(body);

        if (current.type == EventType.MouseDown && current.button == 0 &&
            body.Contains(current.mousePosition))
        {
            livehousePosterDraggingIndex = index;
            livehousePosterDragStartPointer = current.mousePosition;
            livehousePosterDragStartPosition =
                livehousePosterPositions[index];
            current.Use();
            return;
        }
        if (current.type == EventType.MouseDrag && current.button == 0 &&
            livehousePosterDraggingIndex == index)
        {
            livehousePosterPositions[index] = ClampLivehousePosterPosition(
                index, livehousePosterDragStartPosition +
                current.mousePosition - livehousePosterDragStartPointer);
            current.Use();
            return;
        }
        if (current.type == EventType.MouseUp && current.button == 0 &&
            livehousePosterDraggingIndex == index)
        {
            livehousePosterDraggingIndex = -1;
            PlayerPrefs.SetFloat(LivehousePosterXKeys[index],
                livehousePosterPositions[index].x);
            PlayerPrefs.SetFloat(LivehousePosterYKeys[index],
                livehousePosterPositions[index].y);
            PlayerPrefs.Save();
            status = SettingsText("墙面装饰位置已保存",
                "WALL DECOR POSITION SAVED");
            current.Use();
        }
    }

    private static Vector2 LivehousePosterSize(int index)
    {
        switch (index)
        {
            case 1: return new Vector2(98f, 144f);
            case 2: return new Vector2(106f, 143f);
            case 3: return new Vector2(72f, 81f);
            case 4: return new Vector2(76f, 81f);
            case 5: return new Vector2(72f, 82f);
            case 6: return new Vector2(78f, 88f);
            default: return new Vector2(110f, 143f);
        }
    }

    private static Vector2 ClampLivehousePosterPosition(int index,
        Vector2 position)
    {
        var size = LivehousePosterSize(index);
        return new Vector2(Mathf.Clamp(position.x, 0f, 1180f - size.x),
            Mathf.Clamp(position.y, 110f, 674f - size.y));
    }

    private void DrawLivehousePosterDragHint(int index, Rect body)
    {
        var hovered = !livehousePerformanceFinished &&
                      !livehouseUpgradeOpen &&
                      body.Contains(Event.current.mousePosition);
        if (!hovered && livehousePosterDraggingIndex != index) return;
        var hint = new Rect(body.x - 7f, body.y - 21f,
            body.width + 14f, 19f);
        GUI.color = new Color(0f, 0f, 0f, .80f);
        GUI.DrawTexture(hint, whiteTexture);
        var style = new GUIStyle(phoneNavStyle)
        {
            alignment = TextAnchor.MiddleCenter,
            fontSize = 8,
            fontStyle = FontStyle.Bold
        };
        style.normal.textColor = beatIce;
        GUI.color = Color.white;
        GUI.Label(hint, SettingsText("拖动装饰", "DRAG DECOR"), style);
    }

    private void OpenLivehouseUpgradePanel()
    {
        if (livehouseCountdownActive || livehouseUpgradeOpen) return;
        livehouseUpgradeResumeAfterClose = livehouseAudioSource != null &&
            livehouseAudioSource.isPlaying && !livehousePerformancePaused;
        if (livehouseUpgradeResumeAfterClose)
        {
            livehouseAudioSource.Pause();
            livehousePerformancePaused = true;
        }
        livehouseUpgradeFeedback = "";
        livehouseUpgradeOpen = true;
    }

    private void CloseLivehouseUpgradePanel()
    {
        livehouseUpgradeOpen = false;
        if (livehouseUpgradeResumeAfterClose && livehouseAudioSource != null &&
            livehousePerformanceStarted && !livehousePerformanceFinished)
        {
            livehouseAudioSource.UnPause();
            livehousePerformancePaused = false;
        }
        livehouseUpgradeResumeAfterClose = false;
    }

    private void DrawLivehouseUpgradePanel()
    {
        if (livehouseData == null) livehouseData = new LivehouseData();
        GUI.color = new Color(0f, 0f, 0f, .72f);
        GUI.DrawTexture(new Rect(0f, 0f, 1180f, 760f), whiteTexture);
        var panel = new Rect(145f, 66f, 890f, 624f);
        GUI.color = new Color(.010f, .007f, .020f, .995f);
        GUI.DrawTexture(panel, whiteTexture);
        GUI.color = new Color(1f, .72f, .25f);
        DrawLivehousePixelFrame(panel, 3f);
        GUI.color = Color.white;

        var title = new GUIStyle(phoneHeaderStyle)
        {
            alignment = TextAnchor.MiddleLeft,
            fontSize = 27,
            fontStyle = FontStyle.Bold
        };
        title.normal.textColor = Color.white;
        GUI.Label(new Rect(panel.x + 28f, panel.y + 16f, 510f, 38f),
            SettingsText("LIVEHOUSE // 场地成长",
                "LIVEHOUSE // VENUE EVOLUTION"), title);
        var balanceStyle = new GUIStyle(phoneNavStyle)
        {
            alignment = TextAnchor.MiddleRight,
            fontSize = 12,
            fontStyle = FontStyle.Bold
        };
        balanceStyle.normal.textColor = beatIce;
        GUI.Label(new Rect(panel.x + 525f, panel.y + 18f, 290f, 34f),
            SettingsText($"余额 ¥{cash:N0}  ·  粉丝 {fans:N0}",
                $"BALANCE ¥{cash:N0}  ·  FANS {fans:N0}"), balanceStyle);

        var close = new Rect(panel.xMax - 50f, panel.y + 14f, 34f, 34f);
        DrawLivehouseButtonFace(close, "×", warning,
            close.Contains(Event.current.mousePosition));
        UseHandCursor(close);
        if (UiButton(close, GUIContent.none, GUIStyle.none))
        {
            CloseLivehouseUpgradePanel();
            return;
        }

        GUI.color = new Color(1f, .72f, .25f, .65f);
        GUI.DrawTexture(new Rect(panel.x, panel.y + 64f,
            panel.width, 2f), whiteTexture);
        DrawLivehouseUpgradeRow(new Rect(panel.x + 24f, panel.y + 82f,
            panel.width - 48f, 132f), LivehouseUpgradeType.Stage);
        DrawLivehouseUpgradeRow(new Rect(panel.x + 24f, panel.y + 224f,
            panel.width - 48f, 132f), LivehouseUpgradeType.Lighting);
        DrawLivehouseUpgradeRow(new Rect(panel.x + 24f, panel.y + 366f,
            panel.width - 48f, 132f), LivehouseUpgradeType.PosterWall);

        var footerStyle = new GUIStyle(smallStyle)
        {
            alignment = TextAnchor.MiddleCenter,
            fontSize = 11,
            fontStyle = FontStyle.Bold
        };
        footerStyle.normal.textColor = string.IsNullOrEmpty(
            livehouseUpgradeFeedback)
            ? new Color(.68f, .64f, .75f) : new Color(1f, .77f, .32f);
        GUI.color = Color.white;
        GUI.Label(new Rect(panel.x + 30f, panel.yMax - 101f,
            panel.width - 60f, 32f), string.IsNullOrEmpty(
            livehouseUpgradeFeedback)
                ? SettingsText("升级会立即改变当前场地，并自动保存。",
                    "UPGRADES CHANGE THIS VENUE IMMEDIATELY AND AUTO-SAVE.")
                : livehouseUpgradeFeedback, footerStyle);

        var done = new Rect(panel.x + 278f, panel.yMax - 62f, 334f, 42f);
        DrawLivehouseButtonFace(done,
            SettingsText("完成布置", "DONE"), beatRose,
            done.Contains(Event.current.mousePosition));
        UseHandCursor(done);
        if (UiButton(done, GUIContent.none, GUIStyle.none))
            CloseLivehouseUpgradePanel();
        GUI.color = Color.white;
    }

    private void DrawLivehouseUpgradeRow(Rect row,
        LivehouseUpgradeType type)
    {
        var level = livehouseData.Level(type);
        var maxed = level >= 3;
        var targetLevel = Mathf.Min(3, level + 1);
        var cost = LivehouseUpgradeManager.Cost(type, level);
        var fanRequirement = LivehouseUpgradeManager.FanRequirement(type,
            targetLevel);
        var storyRequired = LivehouseUpgradeManager.StoryRequired(type,
            targetLevel);
        var requirementsMet = !maxed && cash >= cost &&
            fans >= fanRequirement &&
            (!storyRequired || internetDistrictStoryUnlocked);
        var accent = type == LivehouseUpgradeType.Stage ? beatRose :
            type == LivehouseUpgradeType.Lighting ? beatIce :
            new Color(1f, .72f, .25f);

        GUI.color = new Color(.027f, .020f, .040f, .98f);
        GUI.DrawTexture(row, whiteTexture);
        GUI.color = accent;
        GUI.DrawTexture(new Rect(row.x, row.y, 5f, row.height), whiteTexture);

        var heading = new GUIStyle(phoneHeaderStyle)
        {
            alignment = TextAnchor.MiddleLeft,
            fontSize = 18,
            fontStyle = FontStyle.Bold
        };
        heading.normal.textColor = Color.white;
        var typeName = LivehouseUpgradeTypeName(type);
        GUI.color = Color.white;
        GUI.Label(new Rect(row.x + 20f, row.y + 10f, 290f, 30f),
            $"{typeName}  //  LV{level}", heading);

        var nextStyle = new GUIStyle(phoneNavStyle)
        {
            alignment = TextAnchor.MiddleLeft,
            fontSize = 11,
            fontStyle = FontStyle.Bold
        };
        nextStyle.normal.textColor = accent;
        GUI.Label(new Rect(row.x + 20f, row.y + 42f, 410f, 22f),
            maxed ? SettingsText("已完成最高级改造", "MAXIMUM UPGRADE") :
            SettingsText($"下一级：{LivehouseUpgradeName(type, targetLevel)}",
                $"NEXT: {LivehouseUpgradeName(type, targetLevel)}"),
            nextStyle);

        var description = new GUIStyle(smallStyle)
        {
            alignment = TextAnchor.UpperLeft,
            fontSize = 10,
            wordWrap = true
        };
        description.normal.textColor = new Color(.76f, .72f, .82f);
        GUI.Label(new Rect(row.x + 20f, row.y + 66f, 525f, 45f),
            LivehouseUpgradeDescription(type, maxed ? level : targetLevel),
            description);

        var requirement = maxed ? "LV3 / MAX" :
            LivehouseUpgradeRequirementText(type, targetLevel, cost);
        var requirementStyle = new GUIStyle(smallStyle)
        {
            alignment = TextAnchor.MiddleRight,
            fontSize = 9,
            fontStyle = FontStyle.Bold,
            wordWrap = true
        };
        requirementStyle.normal.textColor = requirementsMet || maxed
            ? new Color(.64f, .92f, .72f) : warning;
        GUI.Label(new Rect(row.x + 548f, row.y + 17f, 122f, 50f),
            requirement, requirementStyle);

        var buy = new Rect(row.xMax - 150f, row.y + 72f, 128f, 42f);
        var wasEnabled = GUI.enabled;
        GUI.enabled = wasEnabled && requirementsMet;
        DrawLivehouseButtonFace(buy, maxed ? "MAX" : $"¥{cost:N0}",
            accent, requirementsMet &&
            buy.Contains(Event.current.mousePosition));
        if (requirementsMet) UseHandCursor(buy);
        if (UiButton(buy, GUIContent.none, GUIStyle.none))
            BuyLivehouseUpgrade(type);
        GUI.enabled = wasEnabled;
        GUI.color = Color.white;
    }

    private void BuyLivehouseUpgrade(LivehouseUpgradeType type)
    {
        if (!LivehouseUpgradeManager.BuyUpgrade(type, livehouseData,
                ref cash, fans, internetDistrictStoryUnlocked,
                out var failure))
        {
            livehouseUpgradeFeedback = failure ==
                LivehouseUpgradeFailure.NotEnoughFans
                ? SettingsText("粉丝数量还不够。", "NOT ENOUGH FANS YET.")
                : failure == LivehouseUpgradeFailure.StoryLocked
                    ? SettingsText("先完成关键剧情。",
                        "COMPLETE THE KEY STORY FIRST.")
                    : SettingsText("资金不足。", "NOT ENOUGH CASH.");
            return;
        }

        SaveCareerProgress();
        livehouseUpgradeFeedback = type == LivehouseUpgradeType.Stage
            ? SettingsText("等等……这里真的不一样了。",
                "WAIT... THIS PLACE LOOKS DIFFERENT.")
            : type == LivehouseUpgradeType.Lighting
                ? SettingsText("灯亮起来了，气氛也回来了。",
                    "THE LIGHTS CHANGED THE WHOLE ROOM.")
                : SettingsText("这面墙开始记住我们的故事。",
                    "THIS WALL IS STARTING TO REMEMBER US.");
    }

    private static string LivehouseUpgradeTypeName(
        LivehouseUpgradeType type)
    {
        switch (type)
        {
            case LivehouseUpgradeType.Stage: return "STAGE / 舞台";
            case LivehouseUpgradeType.Lighting: return "LIGHTING / 灯光";
            default: return "POSTER WALL / 海报墙";
        }
    }

    private string LivehouseUpgradeName(LivehouseUpgradeType type, int level)
    {
        if (type == LivehouseUpgradeType.Stage)
            return level == 1 ? "SMALL UNDERGROUND STAGE" :
                level == 2 ? "PROFESSIONAL STAGE" : "LEGENDARY STAGE";
        if (type == LivehouseUpgradeType.Lighting)
            return level == 1 ? "COLOR LIGHTS" :
                level == 2 ? "MOVING LIGHTS" : "LASER SHOW";
        return level == 1 ? SettingsText("海报与贴纸", "POSTER & STICKER") :
            level == 2 ? SettingsText("历史装饰墙", "HISTORY WALL") :
            "LEGEND WALL";
    }

    private string LivehouseUpgradeDescription(LivehouseUpgradeType type,
        int level)
    {
        if (type == LivehouseUpgradeType.Stage)
            return level == 1
                ? SettingsText("黑色背景布、新音箱和小型灯架。演出收入 +10%。",
                    "BLACK BACKDROP, NEW SPEAKERS AND A SMALL TRUSS. +10% SHOW INCOME.")
                : level == 2
                    ? SettingsText("LED 屏幕、多色设备和烟雾机。",
                        "LED SCREEN, PROFESSIONAL GEAR AND A SMOKE MACHINE.")
                    : SettingsText("巨型 Logo、专业舞台与摄像设备。",
                        "GIANT LOGO, PRO STAGE GEAR AND CAMERAS.");
        if (type == LivehouseUpgradeType.Lighting)
            return level == 1
                ? SettingsText("增加红、蓝、紫三色舞台灯。",
                    "ADDS RED, BLUE AND PURPLE STAGE LIGHTS.")
                : level == 2
                    ? SettingsText("灯光开始扫过舞台并跟随节奏。",
                        "MOVING LIGHTS SWEEP ACROSS THE STAGE.")
                    : SettingsText("加入大型演出的动态激光效果。",
                        "ADDS A FULL LASER SHOW FOR BIG SETS.");
        return level == 1
            ? SettingsText("墙上出现 1 张海报和 1 枚贴纸，共 2 件。",
                "ONE POSTER AND ONE STICKER APPEAR: 2 PIECES.")
            : level == 2
                ? SettingsText("新增海报、贴纸和留言，共 5 件。",
                    "MORE POSTERS, STICKERS AND A NOTE: 5 PIECES.")
                : SettingsText("凑齐 7 件可拖动墙面装饰，记录传奇时刻。",
                    "ALL 7 DRAGGABLE PIECES COMPLETE THE LEGEND WALL.");
    }

    private string LivehouseUpgradeRequirementText(
        LivehouseUpgradeType type, int targetLevel, int cost)
    {
        var fanRequirement = LivehouseUpgradeManager.FanRequirement(type,
            targetLevel);
        var text = $"¥{cost:N0}";
        if (fanRequirement > 0)
            text += SettingsText($"\n粉丝 {fanRequirement:N0}",
                $"\n{fanRequirement:N0} FANS");
        if (LivehouseUpgradeManager.StoryRequired(type, targetLevel))
            text += SettingsText("\n关键剧情", "\nKEY STORY");
        return text;
    }

    private void DrawLivehouseLightPulse()
    {
        if (studioLampGlowTexture == null) return;
        var level = livehouseData == null ? 0 :
            Mathf.Clamp(livehouseData.lightingLevel, 0, 3);
        var pulse = .65f + Mathf.Sin(Time.unscaledTime *
            (level >= 2 ? 3.4f : 1.7f)) * .18f;
        if (level == 0)
        {
            GUI.color = new Color(1f, .92f, .78f, .06f * pulse);
            GUI.DrawTexture(new Rect(425f, -45f, 330f, 430f),
                studioLampGlowTexture, ScaleMode.StretchToFill, true);
        }
        else
        {
            var sweep = level >= 2
                ? Mathf.Sin(Time.unscaledTime * 1.45f) * 120f : 0f;
            var colors = new[]
            {
                new Color(1f, .10f, .28f, .085f * pulse),
                new Color(.14f, .50f, 1f, .078f * pulse),
                new Color(.68f, .16f, 1f, .080f * pulse)
            };
            for (var index = 0; index < colors.Length; index++)
            {
                GUI.color = colors[index];
                GUI.DrawTexture(new Rect(110f + index * 360f +
                    (index - 1) * sweep, -60f, 340f, 470f),
                    studioLampGlowTexture, ScaleMode.StretchToFill, true);
            }
            if (level >= 3)
            {
                for (var laser = 0; laser < 7; laser++)
                {
                    var alpha = .16f + Mathf.Sin(Time.unscaledTime * 6f +
                        laser) * .07f;
                    GUI.color = laser % 2 == 0
                        ? new Color(.18f, 1f, .72f, alpha)
                        : new Color(1f, .18f, .55f, alpha);
                    GUI.DrawTexture(new Rect(90f, 165f + laser * 37f,
                        1000f, 2f), whiteTexture);
                }
            }
        }
        GUI.color = Color.white;
    }

    private void DrawLivehouseButtonFace(Rect rect, string label,
        Color accent, bool hovered)
    {
        GUI.color = new Color(0f, 0f, 0f, .62f);
        GUI.DrawTexture(new Rect(rect.x + 4f, rect.y + 5f,
            rect.width, rect.height), whiteTexture);
        GUI.color = hovered
            ? new Color(.075f, .045f, .085f, .98f)
            : new Color(.017f, .013f, .029f, .96f);
        GUI.DrawTexture(rect, whiteTexture);
        GUI.color = accent;
        DrawLivehousePixelFrame(rect, hovered ? 3f : 2f);
        var style = new GUIStyle(phoneButtonLabelStyle)
        {
            alignment = TextAnchor.MiddleCenter,
            fontSize = 12,
            fontStyle = FontStyle.Bold,
            clipping = TextClipping.Clip
        };
        style.normal.textColor = hovered ? Color.white : accent;
        GUI.color = Color.white;
        GUI.Label(rect, label, style);
    }

    private void DrawLivehousePixelFrame(Rect rect, float thickness)
    {
        GUI.DrawTexture(new Rect(rect.x, rect.y, rect.width, thickness),
            whiteTexture);
        GUI.DrawTexture(new Rect(rect.x, rect.yMax - thickness,
            rect.width, thickness), whiteTexture);
        GUI.DrawTexture(new Rect(rect.x, rect.y, thickness, rect.height),
            whiteTexture);
        GUI.DrawTexture(new Rect(rect.xMax - thickness, rect.y,
            thickness, rect.height), whiteTexture);
    }

    private void DrawLivehouseMicrophoneIcon(Rect rect, Color color)
    {
        GUI.color = color;
        GUI.DrawTexture(new Rect(rect.x + 7f, rect.y, 10f, 13f),
            whiteTexture);
        GUI.DrawTexture(new Rect(rect.x + 5f, rect.y + 4f, 14f, 7f),
            whiteTexture);
        GUI.DrawTexture(new Rect(rect.x + 3f, rect.y + 9f, 3f, 7f),
            whiteTexture);
        GUI.DrawTexture(new Rect(rect.x + 18f, rect.y + 9f, 3f, 7f),
            whiteTexture);
        GUI.DrawTexture(new Rect(rect.x + 6f, rect.y + 16f, 12f, 3f),
            whiteTexture);
        GUI.DrawTexture(new Rect(rect.x + 11f, rect.y + 18f, 3f, 7f),
            whiteTexture);
        GUI.DrawTexture(new Rect(rect.x + 6f, rect.y + 25f, 13f, 3f),
            whiteTexture);
        GUI.color = Color.white;
    }
}
