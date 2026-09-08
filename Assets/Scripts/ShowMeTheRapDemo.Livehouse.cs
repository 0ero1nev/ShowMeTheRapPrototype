using System;
using System.Collections.Generic;
using UnityEngine;

public sealed partial class ShowMeTheRapDemo
{
    // Temporarily keep the Livehouse feature dormant until its trigger is ready.
    private static bool LivehouseEnabled => false;

    private const string LivehouseBackgroundResource =
        "UI/LivehouseBackground";

    private bool livehouseSongPickerOpen;
    private bool livehouseActive;
    private bool livehousePerformanceStarted;
    private bool livehousePerformancePaused;
    private bool livehousePerformanceFinished;
    private string livehouseSelectedSongId = "";
    private Vector2 livehouseSongPickerScroll;
    private Texture2D livehouseBackgroundTexture;
    private AudioSource livehouseAudioSource;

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
        if (!LivehouseEnabled) return;

        var blocked = phoneOpen || storeOpen || notebookOpen ||
                      microphoneInspectOpen || cityMapOpen || settingsOpen ||
                      roomPlacementEditMode || dissBattleOpen ||
                      livehouseSongPickerOpen;
        var button = new Rect(1116f, 66f, 54f, 58f);
        var hovered = !blocked && button.Contains(Event.current.mousePosition);
        var accent = hovered ? new Color(1f, .72f, .25f) : beatRose;

        if (studioHomeRoomTexture != null)
            DrawStudioHomeHotspotGlow(button, accent, hovered, 2.4f);

        GUI.color = new Color(0f, 0f, 0f, .70f);
        GUI.DrawTexture(new Rect(button.x + 3f, button.y + 4f,
            button.width, button.height), whiteTexture);
        GUI.color = new Color(.018f, .013f, .032f, .97f);
        GUI.DrawTexture(button, whiteTexture);
        GUI.color = accent;
        DrawLivehousePixelFrame(button, 2f);
        DrawLivehouseMicrophoneIcon(new Rect(button.x + 15f,
            button.y + 7f, 24f, 29f), accent);

        var labelStyle = new GUIStyle(phoneNavStyle)
        {
            alignment = TextAnchor.MiddleCenter,
            fontSize = 7,
            fontStyle = FontStyle.Bold,
            padding = new RectOffset(0, 0, 0, 0)
        };
        labelStyle.normal.textColor = accent;
        GUI.color = Color.white;
        GUI.Label(new Rect(button.x + 2f, button.y + 40f,
            button.width - 4f, 13f), "LIVEHOUSE", labelStyle);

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
        GUI.Label(new Rect(row.x + 98f, row.y + 10f,
            row.width - 250f, 30f), displayName, nameStyle);
        var duration = song.clip == null ? "--:--" :
            TimeSpan.FromSeconds(song.clip.length).ToString(@"mm\:ss");
        GUI.Label(new Rect(row.x + 99f, row.y + 42f,
            row.width - 250f, 22f),
            $"{Mathf.RoundToInt(song.bpm)} BPM  ·  {duration}", smallStyle);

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
        StartLivehousePerformance(song);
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
        livehouseAudioSource.Play();
        livehousePerformanceStarted = true;
        livehousePerformancePaused = false;
        livehousePerformanceFinished = false;
        status = SettingsText($"LIVEHOUSE 演出中 · {song.displayName}",
            $"LIVE AT THE LIVEHOUSE · {song.displayName}");
    }

    private void UpdateLivehousePerformance()
    {
        if (!livehousePerformanceStarted || livehousePerformancePaused ||
            livehousePerformanceFinished || livehouseAudioSource == null ||
            livehouseAudioSource.clip == null || livehouseAudioSource.isPlaying)
            return;
        livehousePerformanceFinished = true;
        status = SettingsText("LIVEHOUSE 演出结束",
            "LIVEHOUSE SET COMPLETE");
    }

    private void ToggleLivehousePerformance()
    {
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
        DrawLivehouseLightPulse();
        GUI.color = Color.white;

        var song = FindMusicFile(livehouseSelectedSongId);
        DrawLivehouseNowPlaying(song);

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

        var control = new Rect(927f, 684f, 231f, 50f);
        var controlLabel = livehousePerformanceFinished ||
                           !livehousePerformanceStarted
            ? SettingsText("重新开始演出", "PLAY AGAIN")
            : livehousePerformancePaused
                ? SettingsText("继续演出", "RESUME SET")
                : SettingsText("暂停演出", "PAUSE SET");
        DrawLivehouseButtonFace(control, controlLabel, beatRose,
            control.Contains(Event.current.mousePosition));
        UseHandCursor(control);
        if (UiButton(control, GUIContent.none, GUIStyle.none))
            ToggleLivehousePerformance();
        GUI.color = Color.white;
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
        var seconds = livehouseAudioSource == null ? 0f :
            livehouseAudioSource.time;
        return TimeSpan.FromSeconds(seconds).ToString(@"mm\:ss");
    }

    private void DrawLivehouseLightPulse()
    {
        if (studioLampGlowTexture == null) return;
        var pulse = .65f + Mathf.Sin(Time.unscaledTime * 1.7f) * .18f;
        GUI.color = new Color(1f, .38f, .12f, .055f * pulse);
        GUI.DrawTexture(new Rect(148f, -45f, 330f, 410f),
            studioLampGlowTexture, ScaleMode.StretchToFill, true);
        GUI.DrawTexture(new Rect(700f, -45f, 330f, 410f),
            studioLampGlowTexture, ScaleMode.StretchToFill, true);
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
