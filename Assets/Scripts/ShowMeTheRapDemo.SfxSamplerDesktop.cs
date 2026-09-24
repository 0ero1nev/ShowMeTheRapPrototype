using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using UnityEngine;

public sealed partial class ShowMeTheRapDemo
{
    private const int SfxSamplerMaximumPlacements = 16;
    private const int SfxSamplerMaximumTracks = 5;
    private const int SfxSamplerSongPageSize = 6;
    private const int SfxSamplerEffectPageSize = 6;
    private const float SfxSamplerDefaultPlacementGain = 1.15f;
    private const float SfxSamplerLiveBeatGain = .74f;
    private const int SfxSamplerLivePreviewVoiceCount = 6;
    private static readonly Rect SfxSamplerDefaultStudioSourceRect =
        new Rect(1010f, 521f, 116f, 80f);

    private bool sfxSamplerDesktopOpen;
    private Texture2D sfxSamplerDeviceTexture;
    private AudioSource sfxSamplerPreviewSource;
    private AudioSource sfxSamplerPlacementPreviewSource;
    private readonly List<AudioSource> sfxSamplerPlacementPreviewVoices =
        new List<AudioSource>();
    private int sfxSamplerPlacementPreviewVoiceCursor;
    private AudioClip sfxSamplerArrangementPreviewClip;
    private string sfxSamplerPreviewFileId = "";
    private string sfxSamplerPausedFileId = "";
    private string sfxSamplerSelectedSongId = "";
    private string sfxSamplerSelectedEffectId = "";
    private int sfxSamplerSongPage;
    private int sfxSamplerEffectPage;
    private readonly List<SfxPlacementData> sfxSamplerPlacements =
        new List<SfxPlacementData>();
    private readonly List<string> sfxSamplerTrackEffectIds =
        new List<string>();
    private readonly float[] sfxSamplerWaveform = new float[96];
    private string sfxSamplerWaveformFileId = "";
    private Vector2 sfxSamplerDeviceSourcePosition =
        SfxSamplerDefaultStudioSourceRect.position;
    private bool sfxSamplerDevicePositionCustomized;
    private bool sfxSamplerDevicePressed;
    private bool sfxSamplerRenderInProgress;
    private bool sfxSamplerSeekDragging;
    private float sfxSamplerRenderProgress;
    private float sfxSamplerRenderStartedAt;
    private Coroutine sfxSamplerRenderRoutine;

    private sealed class SfxSamplerPcmClip
    {
        public string name;
        public float[] samples;
        public int channels;
        public int frequency;
    }

    private sealed class SfxSamplerRenderWorkItem
    {
        public SfxPlacementData placement;
        public SfxSamplerPcmClip effect;
        public float startSeconds;
    }

    private sealed class SfxSamplerRenderSnapshot
    {
        public SfxSamplerPcmClip source;
        public readonly List<SfxSamplerRenderWorkItem> items =
            new List<SfxSamplerRenderWorkItem>();
    }

    private sealed class SfxSamplerRenderBuffer
    {
        public string name;
        public float[] samples;
        public int channels;
        public int frequency;
        public readonly List<SfxPlacementData> applied =
            new List<SfxPlacementData>();
    }

    private bool ShouldShowSfxSamplerDevice()
    {
        if (!sfxSamplerUnlocked || stage != Stage.Brief || showingPrologue)
            return false;
        RoomPlacementEditItem placement;
        return modularRoomController == null ||
               !modularRoomController.TryGetPlacementEditItem(
                   ModularRoomController.SfxSamplerDevicePlacementKey,
                   out placement) || !placement.hidden;
    }

    private void EnsureSfxSamplerDeviceTexture()
    {
        if (sfxSamplerDeviceTexture != null) return;
        sfxSamplerDeviceTexture =
            LoadBundledTexture("UI/SfxSamplerDevice");
        if (sfxSamplerDeviceTexture == null) return;
        sfxSamplerDeviceTexture.filterMode = FilterMode.Point;
        sfxSamplerDeviceTexture.wrapMode = TextureWrapMode.Clamp;
    }

    private Rect SfxSamplerStudioSourceRect()
    {
        RoomPlacementEditItem placement;
        if (modularRoomController != null &&
            modularRoomController.TryGetPlacementEditItem(
                ModularRoomController.SfxSamplerDevicePlacementKey,
                out placement))
            return placement.visualRect;
        return SfxSamplerDefaultStudioSourceRect;
    }

    private Rect SfxSamplerStudioGuiRect()
    {
        return studioHomeRoomTexture != null
            ? StudioHomeSourcePixelRectToGuiRect(SfxSamplerStudioSourceRect())
            : new Rect(new Vector2(762f, 394f),
                new Vector2(276f, 138f));
    }

    private void ResetSfxSamplerStudioDevicePosition()
    {
        sfxSamplerDevicePositionCustomized = false;
        sfxSamplerDeviceSourcePosition =
            SfxSamplerDefaultStudioSourceRect.position;
        sfxSamplerDevicePressed = false;
    }

    private void HandleSfxSamplerStudioDeviceInput(bool blocked,
        bool placementOnly = false)
    {
        if (!ShouldShowSfxSamplerDevice() || blocked || placementOnly ||
            Event.current == null)
            return;
        var currentEvent = Event.current;
        var device = SfxSamplerStudioGuiRect();

        if (currentEvent.type == EventType.MouseDown &&
            currentEvent.button == 0 && device.Contains(currentEvent.mousePosition))
        {
            sfxSamplerDevicePressed = true;
            currentEvent.Use();
            return;
        }

        if (currentEvent.type == EventType.MouseDrag &&
            currentEvent.button == 0 && sfxSamplerDevicePressed)
        {
            currentEvent.Use();
            return;
        }

        if (currentEvent.type != EventType.MouseUp ||
            currentEvent.button != 0 || !sfxSamplerDevicePressed)
            return;

        if (device.Contains(currentEvent.mousePosition))
            OpenSfxSamplerDesktop();
        sfxSamplerDevicePressed = false;
        currentEvent.Use();
    }

    private void DrawSfxSamplerStudioDevice(bool blocked)
    {
        if (!ShouldShowSfxSamplerDevice()) return;
        EnsureSfxSamplerDeviceTexture();
        if (sfxSamplerDeviceTexture == null) return;

        var device = SfxSamplerStudioGuiRect();
        DrawSfxSamplerStudioLighting(device, blocked);
        DrawStudioEnvironmentIntegratedSprite(device,
            sfxSamplerDeviceTexture,
            ModularRoomController.SfxSamplerDevicePlacementKey);
        if (blocked)
        {
            GUI.color = new Color(.08f, .045f, .13f, .16f);
            GUI.DrawTexture(device, sfxSamplerDeviceTexture,
                ScaleMode.ScaleToFit, true);
        }

        // The screen and status light remain subtly emissive even while the
        // room placement editor blocks interaction. This avoids the device
        // reading as an unlit sticker pasted over the room.
        var screen = SfxSamplerScreenGlowRect(device);
        var screenPulse = .5f + .5f * Mathf.Sin(Time.unscaledTime * 2.15f);
        GUI.color = new Color(1f, .12f, .72f,
            .055f + screenPulse * .035f);
        GUI.DrawTexture(screen, whiteTexture);
        GUI.color = new Color(.34f, .72f, 1f,
            .22f + screenPulse * .08f);
        GUI.DrawTexture(new Rect(screen.x + 2f, screen.center.y,
            Mathf.Max(2f, screen.width - 4f), 1f), whiteTexture);
        GUI.color = Color.white;

        if (blocked) return;
        UseHandCursor(device);
        GUI.Label(device, new GUIContent("", SettingsText(
                "点击打开音效器", "CLICK TO OPEN SFX SAMPLER")),
            GUIStyle.none);
    }

    private void DrawSfxSamplerStudioLighting(Rect device, bool blocked)
    {
        if (modularRoomController != null &&
            modularRoomController.ContactShadowTexture != null)
        {
            GUI.color = new Color(.03f, .015f, .06f,
                blocked ? .38f : .54f);
            GUI.DrawTexture(SfxSamplerContactShadowRect(device),
                modularRoomController.ContactShadowTexture,
                ScaleMode.StretchToFill, true);
        }

        if (studioLampGlowTexture != null)
        {
            var glow = new Rect(device.x - device.width * .14f,
                device.y - device.height * .18f,
                device.width * 1.28f, device.height * 1.36f);
            GUI.color = new Color(1f, .36f, .10f,
                internetStudioActive ? .085f : .045f);
            GUI.DrawTexture(new Rect(glow.x - glow.width * .10f, glow.y,
                    glow.width, glow.height), studioLampGlowTexture,
                ScaleMode.StretchToFill, true);
            GUI.color = new Color(.50f, .16f, 1f,
                internetStudioActive ? .13f : .06f);
            GUI.DrawTexture(new Rect(glow.x + glow.width * .12f,
                    glow.y - glow.height * .06f, glow.width, glow.height),
                studioLampGlowTexture, ScaleMode.StretchToFill, true);
        }

        GUI.color = Color.white;
    }

    private static Rect SfxSamplerContactShadowRect(Rect device) =>
        new Rect(device.x + device.width * .08f,
            device.yMax - device.height * .045f,
            device.width * .84f, Mathf.Max(5f, device.height * .16f));

    private static Rect SfxSamplerScreenGlowRect(Rect device) =>
        new Rect(device.x + device.width * .60f,
            device.y + device.height * .245f,
            device.width * .235f, device.height * .185f);

    private void OpenSfxSamplerDesktop()
    {
        if (!sfxSamplerUnlocked) return;
        EnsureFirstChapterMusicLibrary();
        phoneOpen = false;
        storeOpen = false;
        notebookOpen = false;
        microphoneInspectOpen = false;
        cityMapOpen = false;
        settingsOpen = false;
        sfxSamplerDesktopOpen = true;
        StopLobbyBgm();
        sfxSamplerPlacements.Clear();
        sfxSamplerTrackEffectIds.Clear();
        sfxSamplerSongPage = 0;
        sfxSamplerEffectPage = 0;
        EnsureSfxSamplerSelections();
        status = SettingsText(
            "音效器已打开 · 选择音效后点击歌曲或 BEAT 时间轴放置",
            "SFX SAMPLER OPEN · SELECT A SOUND, THEN CLICK THE SONG OR BEAT TIMELINE");
        PlayAlchemyClick(1.06f);
    }

    private void CloseSfxSamplerDesktop()
    {
        if (sfxSamplerRenderInProgress)
        {
            status = SettingsText("正在生成带音效版本 · 请稍候",
                "RENDERING SFX VERSION · PLEASE WAIT");
            return;
        }
        StopSfxSamplerPreview();
        sfxSamplerDesktopOpen = false;
        sfxSamplerPlacements.Clear();
        sfxSamplerTrackEffectIds.Clear();
        status = SettingsText("音效器已关闭", "SFX SAMPLER CLOSED");
    }

    private List<MusicFileData> SfxSamplerSongs()
    {
        EnsureFirstChapterMusicLibrary();
        return firstChapterMusicLibrary
            .Where(file => MusicFileRecordIsVisible(file) &&
                           (file.type == MusicFileType.FullMix ||
                            file.type == MusicFileType.Beat))
            .OrderByDescending(file => file.generation)
            .ThenBy(file => file.displayName)
            .ToList();
    }

    private string SfxSamplerSourceTypeLabel(MusicFileData source)
    {
        return source?.type == MusicFileType.Beat
            ? "BEAT"
            : SettingsText("成品", "MASTER");
    }

    private List<MusicFileData> SfxSamplerEffects()
    {
        EnsureFirstChapterMusicLibrary();
        return firstChapterMusicLibrary
            .Where(file => MusicFileRecordIsVisible(file) &&
                           file.type == MusicFileType.SFX &&
                           !IsReplacementVocalizerFile(file))
            .OrderBy(file => file.displayName)
            .ToList();
    }

    private void EnsureSfxSamplerSelections()
    {
        var songs = SfxSamplerSongs();
        if (!songs.Any(file => file.id == sfxSamplerSelectedSongId))
            sfxSamplerSelectedSongId = songs.Count > 0 ? songs[0].id : "";
        var effects = SfxSamplerEffects();
        if (!effects.Any(file => file.id == sfxSamplerSelectedEffectId))
            sfxSamplerSelectedEffectId = effects.Count > 0
                ? effects[0].id : "";
        sfxSamplerSongPage = Mathf.Clamp(sfxSamplerSongPage, 0,
            SfxSamplerPageCount(songs.Count, SfxSamplerSongPageSize) - 1);
        sfxSamplerEffectPage = Mathf.Clamp(sfxSamplerEffectPage, 0,
            SfxSamplerPageCount(effects.Count, SfxSamplerEffectPageSize) - 1);
    }

    private static int SfxSamplerPageCount(int count, int pageSize)
    {
        return Mathf.Max(1, (count + pageSize - 1) / pageSize);
    }

    private MusicFileData sfxSamplerHoveredFile;
    private bool sfxSamplerHoveredFileIsEffect;

    private void DrawSfxSamplerDesktop()
    {
        if (Event.current.type == EventType.KeyDown &&
            Event.current.keyCode == KeyCode.Escape)
        {
            Event.current.Use();
            if (sfxSamplerRenderInProgress)
                status = SettingsText("正在生成带音效版本 · 请稍候",
                    "RENDERING SFX VERSION · PLEASE WAIT");
            else
                CloseSfxSamplerDesktop();
            return;
        }
        if (sfxSamplerRenderInProgress &&
            (Event.current.isMouse || Event.current.isKey))
            Event.current.Use();

        var previousEnabled = GUI.enabled;
        var previousColor = GUI.color;
        var previousContentColor = GUI.contentColor;
        var previousMatrix = GUI.matrix;
        try
        {
            GUI.enabled = true;
            GUI.color = GUI.contentColor = Color.white;
            EnsureReleaseDesktopStyles();
            EnsureSfxSamplerDeviceTexture();
            EnsureSfxSamplerSelections();
            if (releaseForumPlateTexture != null)
                GUI.DrawTexture(ReleaseDesktopMonitorRect(),
                    releaseForumPlateTexture, ScaleMode.StretchToFill);
            else
                ReleaseDesktopFill(new Rect(0f, 0f, 1180f, 708f),
                    ReleaseDesktopInk);

            GUI.matrix = previousMatrix * ReleaseDesktopScreenMatrix();
            GUI.BeginGroup(new Rect(0f, 0f, 1180f, 708f));
            try
            {
                DrawSfxSamplerShell();
                var songs = SfxSamplerSongs();
                var effects = SfxSamplerEffects();
                sfxSamplerHoveredFile = null;
                DrawSfxSamplerSongLibrary(songs);
                DrawSfxSamplerEffectLibrary(effects);
                DrawSfxSamplerTrackWorkspace(songs);
                DrawSfxSamplerTransport();
                DrawSfxSamplerStatus(songs, effects.Count);
                DrawSfxSamplerHoverCard();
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

    private void DrawSfxSamplerShell()
    {
        ReleaseDesktopFill(ReleaseDesktopRect(0f, 0f, 1600f, 900f),
            new Color(.025f, .012f, .048f));
        ReleaseDesktopPanel(ReleaseDesktopRect(10f, 17f, 1580f, 866f),
            new Color(.82f, .78f, .86f), new Color(.96f, .38f, .72f));
        ReleaseDesktopFill(ReleaseDesktopRect(17f, 25f, 1566f, 48f),
            new Color(.30f, .025f, .25f));
        ReleaseDesktopLabel(ReleaseDesktopRect(34f, 25f, 760f, 48f),
            "SFX SAMPLER // MULTI-POINT EDITOR",
            releaseDesktopTitleBarText, Color.white);
        ReleaseDesktopLabel(ReleaseDesktopRect(895f, 25f, 560f, 48f),
            SettingsText("选择歌曲 / BEAT → 选择音效 → 点击时间轴 → 生成",
                "SELECT SONG / BEAT → SELECT SFX → PLACE IT → RENDER"),
            releaseDesktopTitleBarSmall, Color.white);
        if (ReleaseDesktopButton(ReleaseDesktopRect(1535f, 34f, 34f, 28f),
                "×", !sfxSamplerRenderInProgress))
            CloseSfxSamplerDesktop();

        ReleaseDesktopFill(ReleaseDesktopRect(18f, 78f, 1564f, 43f),
            new Color(.90f, .86f, .91f));
        ReleaseDesktopLabel(ReleaseDesktopRect(36f, 78f, 1050f, 43f),
            SettingsText(
                "点击空白处添加音效点；再次点击已有音效点即可删除",
                "CLICK EMPTY SPACE TO ADD; CLICK AN EXISTING SFX POINT TO REMOVE"),
            releaseDesktopSmall, ReleaseDesktopInk);
        if (ReleaseDesktopButton(ReleaseDesktopRect(1320f, 84f, 225f, 31f),
                SettingsText("清空全部音效点", "CLEAR ALL POINTS"),
                sfxSamplerPlacements.Count > 0 &&
                !sfxSamplerRenderInProgress))
        {
            StopSfxSamplerPreview();
            sfxSamplerPlacements.Clear();
            PlayAlchemyClick(.86f);
        }
    }

    /// <summary>
    /// Floating card for the hovered song/beat or SFX row. List rows clip
    /// their labels, so the card is the place where the full name and the
    /// material's attributes (type, duration, BPM, top three vibes) are
    /// readable. Same pattern as the mixing desktop's vibe hover.
    /// </summary>
    private void DrawSfxSamplerHoverCard()
    {
        var file = sfxSamplerHoveredFile;
        if (file == null) return;
        if (!file.vibeManualOverride && !file.vibeAutoGenerated)
            VibeProfileResolver.RebuildMaterialVibe(file);
        var profile = file.vibeProfile;

        // The three vibe rows end below the old 218-unit card, so the pinned
        // action hint was drawn over the final row. Reserve a real footer when
        // vibe data is present; keep the compact card for files without it.
        var cardHeight = profile != null ? 270f : 128f;
        var size = ReleaseDesktopRect(0f, 0f, 316f, cardHeight).size;
        var pointer = Event.current.mousePosition;
        var popup = new Rect(pointer.x + 14f, pointer.y + 14f,
            size.x, size.y);
        var screen = ReleaseDesktopRect(0f, 0f, 1180f, 708f);
        if (popup.xMax > screen.xMax - 8f)
            popup.x = pointer.x - popup.width - 14f;
        if (popup.yMax > screen.yMax - 8f)
            popup.y = pointer.y - popup.height - 14f;
        popup.x = Mathf.Clamp(popup.x, screen.x + 8f,
            screen.xMax - popup.width - 8f);
        popup.y = Mathf.Clamp(popup.y, screen.y + 8f,
            screen.yMax - popup.height - 8f);

        ReleaseDesktopPanel(popup, new Color(.10f, .055f, .16f),
            new Color(.72f, .58f, .88f));

        var nameStyle = new GUIStyle(releaseDesktopSmall)
        {
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.UpperLeft,
            wordWrap = true,
            clipping = TextClipping.Clip,
            padding = new RectOffset(0, 0, 0, 0),
            margin = new RectOffset(0, 0, 0, 0)
        };
        ReleaseDesktopLabel(new Rect(popup.x + 12f, popup.y + 9f,
                popup.width - 24f, 44f), file.displayName, nameStyle,
            Color.white);

        var meta = SfxSamplerSourceTypeLabel(file);
        if (file.clip != null)
            meta += " · " + StoreDesktopTime(file.clip.length);
        if (file.bpm > 0f) meta += $" · {file.bpm:0} BPM";
        ReleaseDesktopLabel(new Rect(popup.x + 12f, popup.y + 56f,
                popup.width - 24f, 18f), meta,
            new GUIStyle(releaseDesktopTiny)
            {
                alignment = TextAnchor.MiddleLeft,
                clipping = TextClipping.Clip,
                wordWrap = false,
                padding = new RectOffset(0, 0, 0, 0),
                margin = new RectOffset(0, 0, 0, 0)
            }, new Color(.74f, .65f, .84f));

        if (profile != null)
        {
            // Sampler rows are materials — genre labels belong to finished
            // songs only, so the card shows vibes without a style header.
            ReleaseDesktopLabel(new Rect(popup.x + 12f, popup.y + 80f,
                    popup.width - 24f, 20f),
                "VIBE",
                new GUIStyle(releaseDesktopTiny)
                {
                    fontStyle = FontStyle.Bold,
                    alignment = TextAnchor.MiddleLeft,
                    clipping = TextClipping.Clip,
                    wordWrap = false,
                    padding = new RectOffset(0, 0, 0, 0),
                    margin = new RectOffset(0, 0, 0, 0)
                }, new Color(.82f, .70f, .92f));
            var top = StoreDesktopTopVibeIndices(profile);
            for (var rank = 0; rank < top.Length; rank++)
            {
                var value = Mathf.Clamp(
                    StoreDesktopVibeValue(profile, top[rank]), 0f, 100f);
                var row = new Rect(popup.x + 12f, popup.y + 104f +
                        rank * 25f, popup.width - 24f, 21f);
                ReleaseDesktopPanel(row, new Color(.30f, .22f, .42f),
                    new Color(.55f, .44f, .70f));
                ReleaseDesktopFill(new Rect(row.x + 1f, row.y + 1f,
                        Mathf.Max(0f, (row.width - 2f) * value / 100f),
                        row.height - 2f),
                    rank == 0 ? new Color(.48f, .20f, .75f) :
                        new Color(.39f, .24f, .58f));
                var labelStyle = new GUIStyle(releaseDesktopTiny)
                {
                    fontStyle = FontStyle.Bold,
                    alignment = TextAnchor.MiddleLeft,
                    clipping = TextClipping.Clip,
                    wordWrap = false,
                    padding = new RectOffset(0, 0, 0, 0),
                    margin = new RectOffset(0, 0, 0, 0)
                };
                labelStyle.normal.textColor = Color.white;
                ReleaseDesktopLabel(new Rect(row.x + 8f, row.y,
                        row.width - 60f, row.height),
                    StoreDesktopVibeLabel(top[rank]), labelStyle);
                ReleaseDesktopLabel(new Rect(row.xMax - 56f, row.y,
                        50f, row.height), $"{Mathf.RoundToInt(value)}/100",
                    new GUIStyle(labelStyle)
                    {
                        alignment = TextAnchor.MiddleRight
                    });
            }
        }

        var hint = sfxSamplerHoveredFileIsEffect
            ? SettingsText("点击加入音效轨并试听", "CLICK TO ADD TO AN SFX TRACK AND PREVIEW")
            : SettingsText("点击播放；再次点击暂停", "CLICK TO PLAY; CLICK AGAIN TO PAUSE");
        ReleaseDesktopLabel(new Rect(popup.x + 12f, popup.yMax - 26f,
                popup.width - 24f, 20f), hint,
            new GUIStyle(releaseDesktopTiny)
            {
                alignment = TextAnchor.MiddleLeft,
                clipping = TextClipping.Clip,
                wordWrap = false,
                padding = new RectOffset(0, 0, 0, 0),
                margin = new RectOffset(0, 0, 0, 0)
            }, new Color(.62f, .53f, .72f));
    }

    private void DrawSfxSamplerSongLibrary(List<MusicFileData> songs)
    {
        var panel = ReleaseDesktopRect(26f, 132f, 270f, 668f);
        ReleaseDesktopPanel(panel, new Color(.09f, .052f, .14f),
            new Color(.43f, .32f, .56f));
        ReleaseDesktopLabel(ReleaseDesktopRect(40f, 143f, 242f, 35f),
            SettingsText("① 选择歌曲 / BEAT", "① SONG / BEAT"),
            releaseDesktopHeading, new Color(.82f, .70f, .92f));
        ReleaseDesktopLabel(ReleaseDesktopRect(40f, 183f, 242f, 31f),
            SettingsText("可插入音效的成品或 BEAT", "MASTERS + BEATS"),
            releaseDesktopSmall, new Color(.72f, .63f, .83f));

        if (songs.Count == 0)
        {
            var empty = new GUIStyle(releaseDesktopSmall)
            {
                wordWrap = true,
                alignment = TextAnchor.MiddleCenter
            };
            ReleaseDesktopLabel(ReleaseDesktopRect(42f, 270f, 238f, 190f),
                SettingsText("还没有可用的歌曲或 BEAT\n请先完成并保存作品",
                    "NO SONGS OR BEATS YET\nFINISH AND SAVE A TRACK FIRST"),
                empty, new Color(.62f, .53f, .69f));
            return;
        }

        var durationStyle = new GUIStyle(releaseDesktopTiny)
        {
            alignment = TextAnchor.MiddleLeft,
            fontSize = 10,
            padding = new RectOffset(0, 0, 0, 0),
            margin = new RectOffset(0, 0, 0, 0),
            clipping = TextClipping.Clip,
            wordWrap = false
        };
        var typeStyle = new GUIStyle(durationStyle)
        {
            alignment = TextAnchor.MiddleRight,
            fontStyle = FontStyle.Bold
        };
        var first = sfxSamplerSongPage * SfxSamplerSongPageSize;
        for (var row = 0; row < SfxSamplerSongPageSize &&
             first + row < songs.Count; row++)
        {
            var song = songs[first + row];
            EnsureMusicFileClip(song);
            var selected = song.id == sfxSamplerSelectedSongId;
            var playing = SfxSamplerPreviewing(song);
            var paused = SfxSamplerPreviewPaused(song);
            var rect = ReleaseDesktopRect(40f, 221f + row * 72f,
                242f, 62f);
            ReleaseDesktopPanel(rect,
                selected ? new Color(.15f, .065f, .19f) :
                    new Color(.075f, .050f, .12f),
                selected ? new Color(1f, .48f, .83f) :
                    new Color(.29f, .23f, .39f));
            ReleaseDesktopLabel(new Rect(rect.x + 12f, rect.y + 4f,
                    rect.width - 78f, 27f),
                MixDesktopShortName(song.displayName, rect.width - 82f,
                    releaseDesktopSmall), releaseDesktopSmall,
                selected ? new Color(1f, .42f, .76f) : Color.white);
            ReleaseDesktopLabel(new Rect(rect.xMax - 64f, rect.y + 4f,
                    52f, 27f), SfxSamplerSourceTypeLabel(song), typeStyle,
                selected ? new Color(1f, .58f, .86f) :
                    new Color(.67f, .57f, .77f));
            ReleaseDesktopLabel(new Rect(rect.x + 12f, rect.y + 32f,
                    rect.width - 24f, 18f),
                playing
                    ? SettingsText("▶ 播放中 · 点击暂停",
                        "▶ PLAYING · CLICK TO PAUSE")
                    : paused
                        ? SettingsText("Ⅱ 已暂停 · 点击继续",
                            "Ⅱ PAUSED · CLICK TO RESUME")
                    : song.clip == null ? "--:--" :
                        StoreDesktopTime(song.clip.length),
                durationStyle, new Color(.66f, .56f, .77f));
            if (rect.Contains(Event.current.mousePosition))
            {
                sfxSamplerHoveredFile = song;
                sfxSamplerHoveredFileIsEffect = false;
            }
            if (UiButton(rect, GUIContent.none, GUIStyle.none))
                SelectAndToggleSfxSamplerSong(song);
        }
        DrawSfxSamplerPager(ReleaseDesktopRect(48f, 659f, 226f, 34f),
            ref sfxSamplerSongPage,
            SfxSamplerPageCount(songs.Count, SfxSamplerSongPageSize));
    }

    private void DrawSfxSamplerEffectLibrary(List<MusicFileData> effects)
    {
        var panel = ReleaseDesktopRect(308f, 132f, 270f, 668f);
        ReleaseDesktopPanel(panel, new Color(.10f, .055f, .15f),
            new Color(.47f, .34f, .59f));
        ReleaseDesktopLabel(ReleaseDesktopRect(322f, 143f, 242f, 35f),
            SettingsText("② 选择音效", "② SELECT AN SFX"),
            releaseDesktopHeading, new Color(.82f, .70f, .92f));
        ReleaseDesktopLabel(ReleaseDesktopRect(322f, 183f, 242f, 31f),
            SettingsText("已拥有的音效", "OWNED SFX"),
            releaseDesktopSmall, new Color(.72f, .63f, .83f));
        if (effects.Count == 0)
        {
            var empty = new GUIStyle(releaseDesktopSmall)
            {
                wordWrap = true,
                alignment = TextAnchor.MiddleCenter
            };
            ReleaseDesktopLabel(ReleaseDesktopRect(324f, 270f, 238f, 190f),
                SettingsText("还没有音效\n可从商店购买或在创作中发现",
                    "NO SFX OWNED\nBUY OR DISCOVER SOUNDS WHILE CREATING"),
                empty, new Color(.62f, .53f, .69f));
        }
        else
        {
            var first = sfxSamplerEffectPage * SfxSamplerEffectPageSize;
            for (var row = 0; row < SfxSamplerEffectPageSize &&
                 first + row < effects.Count; row++)
            {
                var effect = effects[first + row];
                var selected = effect.id == sfxSamplerSelectedEffectId;
                var rect = ReleaseDesktopRect(322f, 221f + row * 72f,
                    242f, 62f);
                var accent = SfxSamplerPlacementColor(effect.id);
                ReleaseDesktopPanel(rect,
                    selected ? new Color(.15f, .065f, .19f) :
                        new Color(.085f, .055f, .13f),
                    selected ? new Color(1f, .48f, .83f) :
                        new Color(.31f, .24f, .42f));
                DrawSfxSamplerGlyph(new Rect(rect.x + 11f, rect.y + 12f,
                    38f, 38f), effect, accent);
                ReleaseDesktopLabel(new Rect(rect.x + 59f, rect.y,
                        rect.width - 67f, rect.height),
                    SfxSamplerFriendlyName(effect), releaseDesktopSmall,
                    selected ? new Color(1f, .36f, .70f) : accent);
                if (rect.Contains(Event.current.mousePosition))
                {
                    sfxSamplerHoveredFile = effect;
                    sfxSamplerHoveredFileIsEffect = true;
                }
                if (!UiButton(rect, GUIContent.none, GUIStyle.none))
                    continue;
                SelectSfxSamplerTrackEffect(effect);
            }
            DrawSfxSamplerPager(ReleaseDesktopRect(330f, 659f, 226f, 34f),
                ref sfxSamplerEffectPage,
                SfxSamplerPageCount(effects.Count,
                    SfxSamplerEffectPageSize));
        }

        var store = ReleaseDesktopRect(322f, 710f, 242f, 69f);
        ReleaseDesktopPanel(store, new Color(.095f, .06f, .145f),
            new Color(.43f, .34f, .56f));
        ReleaseDesktopLabel(new Rect(store.x + 12f, store.y,
                44f, store.height), "+", new GUIStyle(releaseDesktopHeading)
            {
                alignment = TextAnchor.MiddleCenter,
                fontSize = 29
            }, new Color(.65f, .53f, .80f));
        var storeTitleStyle = new GUIStyle(releaseDesktopSmall)
        {
            alignment = TextAnchor.MiddleLeft,
            fontSize = 13,
            clipping = TextClipping.Clip,
            wordWrap = false
        };
        var storeHintStyle = new GUIStyle(releaseDesktopTiny)
        {
            alignment = TextAnchor.MiddleLeft,
            fontSize = 10,
            clipping = TextClipping.Clip,
            wordWrap = false
        };
        ReleaseDesktopLabel(new Rect(store.x + 59f, store.y + 7f,
                store.width - 70f, 27f),
            SettingsText("更多音效", "MORE SFX"),
            storeTitleStyle, new Color(.69f, .58f, .82f));
        ReleaseDesktopLabel(new Rect(store.x + 59f, store.y + 35f,
                store.width - 70f, 21f),
            SettingsText("打开商店", "OPEN STORE"),
            storeHintStyle, new Color(.62f, .54f, .72f));
        if (UiButton(store, new GUIContent("", SettingsText(
                "打开商店的音效分类", "OPEN THE STORE SFX CATEGORY")),
                GUIStyle.none))
        {
            StopSfxSamplerPreview();
            sfxSamplerDesktopOpen = false;
            storeOpen = true;
            storePage = 0;
            storeCategory = StoreDesktopCategorySfx;
            storeSelectedItem = -1;
            storeSearch = "";
            status = SettingsText("商店音效分类已打开",
                "STORE SFX CATEGORY OPEN");
            PlayAlchemyClick(1.02f);
        }
    }

    private void SelectSfxSamplerTrackEffect(MusicFileData effect)
    {
        if (effect == null) return;
        if (!sfxSamplerTrackEffectIds.Contains(effect.id))
        {
            if (sfxSamplerTrackEffectIds.Count >= SfxSamplerMaximumTracks)
            {
                status = SettingsText(
                    "最多使用 5 条不同的音效轨 · 请先删除一轨",
                    "MAXIMUM 5 DIFFERENT SFX TRACKS · REMOVE A TRACK FIRST");
                PlayAlchemyClick(.68f);
                return;
            }
            sfxSamplerTrackEffectIds.Add(effect.id);
        }
        sfxSamplerSelectedEffectId = effect.id;
        ToggleSfxSamplerPreview(effect, true);
        status = SettingsText(
            $"已选择音效 · {SfxSamplerFriendlyName(effect)} · 点击对应轨道放置",
            $"SFX SELECTED · {SfxSamplerFriendlyName(effect)} · CLICK ITS TRACK TO PLACE");
        PlayAlchemyClick(1.08f);
    }

    private string SfxSamplerFriendlyName(MusicFileData effect)
    {
        // Owned store one-shots: prefer the store's localized display name
        // so the sampler speaks the same language as the shop.
        var storeName = SfxSamplerStoreEffectName(effect);
        if (!string.IsNullOrEmpty(storeName)) return storeName;

        var name = (effect?.displayName ?? "SFX").ToUpperInvariant();
        if (name.Contains("MACHINE GUN") ||
            SfxSamplerNameHasToken(name, "GUNSHOT"))
            return "GUNSHOT";
        if (SfxSamplerNameHasToken(name, "DOG") ||
            SfxSamplerNameHasToken(name, "BARK")) return "DOG BARK";
        if (SfxSamplerNameHasToken(name, "CAT") ||
            SfxSamplerNameHasToken(name, "MEOW") ||
            name.Contains("CATMEOW")) return "CAT MEOW";
        if (name.Contains("HYPER COP") || name.Contains("超级警车"))
            return "SIREN // HYPER";
        if (SfxSamplerNameHasToken(name, "SIREN") ||
            name.Contains("警笛掠过")) return "SIREN";
        if (SfxSamplerNameHasToken(name, "ROCKET") ||
            SfxSamplerNameHasToken(name, "FIREWORK")) return "ROCKET";
        if (SfxSamplerNameHasToken(name, "GLASS")) return "GLASS BREAK";
        if (name.Contains("GAME OVER")) return "GAME OVER";
        if (name.Contains("HAPPY RETRO")) return "ARCADE UP";
        if (SfxSamplerNameHasToken(name, "GLITCH")) return "GLITCH";
        if (SfxSamplerNameHasToken(name, "SYNTH")) return "SYNTH FX";
        if (SfxSamplerNameHasToken(name, "WOOH")) return "WOOH";
        return Path.GetFileNameWithoutExtension(effect?.displayName ?? "SFX")
            .ToUpperInvariant();
    }

    private string SfxSamplerStoreEffectName(MusicFileData effect)
    {
        var raw = effect?.displayName ?? "";
        if (string.IsNullOrEmpty(raw)) return null;
        var baseName = Path.GetFileNameWithoutExtension(raw);
        for (var slot = 0; slot < storeMixerBeatFileNames.Length; slot++)
        {
            if (!string.Equals(
                    Path.GetFileNameWithoutExtension(
                        storeMixerBeatFileNames[slot]),
                    baseName, StringComparison.OrdinalIgnoreCase))
                continue;
            var storeIndex = StoreMixerBeatStoreIndex(slot);
            if (storeIndex < 0 || storeIndex >= storeNames.Length)
                return null;
            return StoreDisplayName(storeIndex);
        }
        return null;
    }

    private static bool SfxSamplerNameHasToken(string name, string token)
    {
        if (string.IsNullOrEmpty(name) || string.IsNullOrEmpty(token))
            return false;
        for (var start = name.IndexOf(token, StringComparison.Ordinal);
             start >= 0;
             start = name.IndexOf(token, start + token.Length,
                 StringComparison.Ordinal))
        {
            var beforeIsWord = start > 0 &&
                               char.IsLetterOrDigit(name[start - 1]);
            var after = start + token.Length;
            var afterIsWord = after < name.Length &&
                              char.IsLetterOrDigit(name[after]);
            if (!beforeIsWord && !afterIsWord) return true;
        }
        return false;
    }

    private void DrawSfxSamplerGlyph(Rect rect, MusicFileData effect,
        Color accent)
    {
        var label = SfxSamplerFriendlyName(effect);
        var pink = new Color(1f, .28f, .64f);
        var orange = new Color(1f, .45f, .12f);
        if (label == "WOOH")
        {
            DrawSfxSamplerPixel(rect, 8f, 11f, 26f, 4f, accent);
            DrawSfxSamplerPixel(rect, 6f, 15f, 4f, 16f, accent);
            DrawSfxSamplerPixel(rect, 34f, 15f, 4f, 16f, accent);
            DrawSfxSamplerPixel(rect, 10f, 31f, 24f, 4f, accent);
            DrawSfxSamplerPixel(rect, 13f, 35f, 7f, 5f, accent);
            DrawSfxSamplerPixel(rect, 14f, 20f, 3f, 7f, accent);
            DrawSfxSamplerPixel(rect, 21f, 17f, 3f, 10f, accent);
            DrawSfxSamplerPixel(rect, 28f, 20f, 3f, 7f, accent);
        }
        else if (label == "GLITCH")
        {
            DrawSfxSamplerPixel(rect, 7f, 9f, 23f, 5f, accent);
            DrawSfxSamplerPixel(rect, 13f, 15f, 25f, 5f, accent);
            DrawSfxSamplerPixel(rect, 5f, 21f, 25f, 5f, accent);
            DrawSfxSamplerPixel(rect, 11f, 27f, 27f, 5f, accent);
            DrawSfxSamplerPixel(rect, 7f, 33f, 21f, 5f, accent);
            DrawSfxSamplerPixel(rect, 30f, 10f, 7f, 3f, pink);
            DrawSfxSamplerPixel(rect, 5f, 16f, 7f, 3f, pink);
            DrawSfxSamplerPixel(rect, 31f, 22f, 9f, 3f, pink);
            DrawSfxSamplerPixel(rect, 4f, 28f, 6f, 3f, pink);
        }
        else if (label == "ARCADE UP")
        {
            DrawSfxSamplerPixel(rect, 20f, 6f, 7f, 28f, accent);
            DrawSfxSamplerPixel(rect, 13f, 12f, 21f, 8f, accent);
            DrawSfxSamplerPixel(rect, 8f, 18f, 31f, 7f, accent);
            DrawSfxSamplerPixel(rect, 14f, 36f, 19f, 4f, accent);
        }
        else if (label == "GAME OVER")
        {
            DrawSfxSamplerPixel(rect, 12f, 8f, 22f, 5f, accent);
            DrawSfxSamplerPixel(rect, 7f, 13f, 6f, 18f, accent);
            DrawSfxSamplerPixel(rect, 33f, 13f, 6f, 18f, accent);
            DrawSfxSamplerPixel(rect, 13f, 27f, 20f, 5f, accent);
            DrawSfxSamplerPixel(rect, 16f, 32f, 14f, 5f, accent);
            DrawSfxSamplerPixel(rect, 14f, 17f, 6f, 7f, accent);
            DrawSfxSamplerPixel(rect, 26f, 17f, 6f, 7f, accent);
            DrawSfxSamplerPixel(rect, 19f, 37f, 3f, 4f, accent);
            DrawSfxSamplerPixel(rect, 25f, 37f, 3f, 4f, accent);
        }
        else if (label == "SYNTH FX")
        {
            DrawSfxSamplerPixel(rect, 6f, 9f, 34f, 4f, accent);
            DrawSfxSamplerPixel(rect, 6f, 34f, 34f, 4f, accent);
            DrawSfxSamplerPixel(rect, 5f, 12f, 4f, 23f, accent);
            DrawSfxSamplerPixel(rect, 37f, 12f, 4f, 23f, accent);
            DrawSfxSamplerPixel(rect, 11f, 21f, 4f, 8f, accent);
            DrawSfxSamplerPixel(rect, 15f, 25f, 5f, 4f, accent);
            DrawSfxSamplerPixel(rect, 20f, 18f, 4f, 11f, accent);
            DrawSfxSamplerPixel(rect, 24f, 14f, 4f, 15f, accent);
            DrawSfxSamplerPixel(rect, 28f, 23f, 7f, 6f, accent);
            DrawSfxSamplerPixel(rect, 10f, 5f, 4f, 4f, accent);
            DrawSfxSamplerPixel(rect, 19f, 5f, 4f, 4f, accent);
        }
        else if (label == "SIREN")
        {
            DrawSfxSamplerPixel(rect, 12f, 18f, 22f, 15f, accent);
            DrawSfxSamplerPixel(rect, 8f, 32f, 30f, 5f, accent);
            DrawSfxSamplerPixel(rect, 17f, 13f, 12f, 5f, accent);
            DrawSfxSamplerPixel(rect, 5f, 12f, 7f, 3f, accent);
            DrawSfxSamplerPixel(rect, 34f, 12f, 7f, 3f, accent);
            DrawSfxSamplerPixel(rect, 3f, 21f, 7f, 3f, accent);
            DrawSfxSamplerPixel(rect, 36f, 21f, 7f, 3f, accent);
        }
        else if (label == "SIREN // HYPER")
        {
            DrawSfxSamplerPixel(rect, 9f, 18f, 28f, 17f, accent);
            DrawSfxSamplerPixel(rect, 13f, 12f, 20f, 7f, accent);
            DrawSfxSamplerPixel(rect, 17f, 8f, 5f, 4f, accent);
            DrawSfxSamplerPixel(rect, 24f, 8f, 5f, 4f, pink);
            DrawSfxSamplerPixel(rect, 6f, 24f, 4f, 8f, accent);
            DrawSfxSamplerPixel(rect, 36f, 24f, 4f, 8f, accent);
            DrawSfxSamplerPixel(rect, 13f, 22f, 7f, 6f, accent);
            DrawSfxSamplerPixel(rect, 26f, 22f, 7f, 6f, accent);
            DrawSfxSamplerPixel(rect, 15f, 34f, 5f, 6f, accent);
            DrawSfxSamplerPixel(rect, 26f, 34f, 5f, 6f, accent);
        }
        else if (label == "CAT MEOW")
        {
            DrawSfxSamplerPixel(rect, 9f, 13f, 5f, 22f, accent);
            DrawSfxSamplerPixel(rect, 32f, 13f, 5f, 22f, accent);
            DrawSfxSamplerPixel(rect, 13f, 11f, 20f, 5f, accent);
            DrawSfxSamplerPixel(rect, 13f, 34f, 20f, 5f, accent);
            DrawSfxSamplerPixel(rect, 9f, 7f, 8f, 9f, accent);
            DrawSfxSamplerPixel(rect, 29f, 7f, 8f, 9f, accent);
            DrawSfxSamplerPixel(rect, 15f, 21f, 4f, 5f, accent);
            DrawSfxSamplerPixel(rect, 27f, 21f, 4f, 5f, accent);
            DrawSfxSamplerPixel(rect, 21f, 27f, 4f, 4f, accent);
            DrawSfxSamplerPixel(rect, 3f, 27f, 9f, 2f, accent);
            DrawSfxSamplerPixel(rect, 34f, 27f, 9f, 2f, accent);
            DrawSfxSamplerPixel(rect, 4f, 32f, 9f, 2f, accent);
            DrawSfxSamplerPixel(rect, 33f, 32f, 9f, 2f, accent);
        }
        else if (label == "DOG BARK")
        {
            DrawSfxSamplerPixel(rect, 11f, 12f, 24f, 5f, accent);
            DrawSfxSamplerPixel(rect, 11f, 16f, 5f, 20f, accent);
            DrawSfxSamplerPixel(rect, 30f, 16f, 5f, 20f, accent);
            DrawSfxSamplerPixel(rect, 16f, 35f, 14f, 5f, accent);
            DrawSfxSamplerPixel(rect, 5f, 9f, 9f, 20f, accent);
            DrawSfxSamplerPixel(rect, 32f, 9f, 9f, 20f, accent);
            DrawSfxSamplerPixel(rect, 16f, 21f, 4f, 4f, accent);
            DrawSfxSamplerPixel(rect, 26f, 21f, 4f, 4f, accent);
            DrawSfxSamplerPixel(rect, 20f, 27f, 6f, 5f, accent);
            DrawSfxSamplerPixel(rect, 26f, 32f, 7f, 4f, pink);
        }
        else if (label == "GUNSHOT")
        {
            DrawSfxSamplerPixel(rect, 5f, 15f, 27f, 10f, accent);
            DrawSfxSamplerPixel(rect, 15f, 24f, 11f, 6f, accent);
            DrawSfxSamplerPixel(rect, 18f, 29f, 8f, 11f, accent);
            DrawSfxSamplerPixel(rect, 29f, 12f, 7f, 16f, accent);
            DrawSfxSamplerPixel(rect, 37f, 12f, 4f, 4f, orange);
            DrawSfxSamplerPixel(rect, 37f, 24f, 4f, 4f, orange);
            DrawSfxSamplerPixel(rect, 40f, 18f, 4f, 4f, orange);
            DrawSfxSamplerPixel(rect, 34f, 18f, 5f, 4f, orange);
        }
        else if (label == "ROCKET")
        {
            DrawSfxSamplerPixel(rect, 18f, 8f, 11f, 25f, accent);
            DrawSfxSamplerPixel(rect, 15f, 15f, 17f, 14f, accent);
            DrawSfxSamplerPixel(rect, 11f, 28f, 10f, 8f, accent);
            DrawSfxSamplerPixel(rect, 26f, 28f, 10f, 8f, accent);
            DrawSfxSamplerPixel(rect, 21f, 5f, 5f, 4f, accent);
            DrawSfxSamplerPixel(rect, 21f, 14f, 5f, 5f,
                new Color(.04f, .02f, .06f));
            DrawSfxSamplerPixel(rect, 20f, 34f, 7f, 5f, orange);
            DrawSfxSamplerPixel(rect, 22f, 39f, 3f, 5f, orange);
        }
        else if (label == "GLASS BREAK")
        {
            DrawSfxSamplerPixel(rect, 20f, 5f, 5f, 14f, accent);
            DrawSfxSamplerPixel(rect, 8f, 11f, 12f, 5f, accent);
            DrawSfxSamplerPixel(rect, 25f, 11f, 13f, 5f, accent);
            DrawSfxSamplerPixel(rect, 5f, 21f, 15f, 5f, accent);
            DrawSfxSamplerPixel(rect, 25f, 21f, 16f, 5f, accent);
            DrawSfxSamplerPixel(rect, 10f, 30f, 10f, 5f, accent);
            DrawSfxSamplerPixel(rect, 25f, 30f, 11f, 5f, accent);
            DrawSfxSamplerPixel(rect, 20f, 26f, 5f, 15f, accent);
        }
        else
        {
            for (var bar = 0; bar < 7; bar++)
            {
                var height = 8f + Mathf.Abs(3 - bar) * 4f;
                DrawSfxSamplerPixel(rect, 5f + bar * 5f,
                    23f - height * .5f, 3f, height, accent);
            }
        }
    }

    private void DrawSfxSamplerPixel(Rect rect, float x, float y,
        float width, float height, Color color)
    {
        const float glyphGridSize = 46f;
        var size = Mathf.Min(rect.width, rect.height);
        var scale = size / glyphGridSize;
        var originX = rect.x + (rect.width - size) * .5f;
        var originY = rect.y + (rect.height - size) * .5f;
        ReleaseDesktopFill(new Rect(originX + x * scale,
            originY + y * scale, width * scale, height * scale), color);
    }

    private void DrawSfxSamplerTrackWorkspace(List<MusicFileData> songs)
    {
        var song = FindMusicFile(sfxSamplerSelectedSongId);
        EnsureMusicFileClip(song);
        var duration = song?.clip == null ? 0f : song.clip.length;
        var panel = ReleaseDesktopRect(590f, 132f, 982f, 558f);
        ReleaseDesktopPanel(panel, new Color(.075f, .042f, .115f),
            new Color(.42f, .30f, .54f));
        ReleaseDesktopLabel(ReleaseDesktopRect(605f, 141f, 920f, 36f),
            SettingsText("③ 在歌曲 / BEAT 时间轴放置音效（最多 5 轨）",
                "③ PLACE SFX ON SONG / BEAT (MAX 5 TRACKS)"),
            releaseDesktopHeading, new Color(1f, .54f, .84f));

        var songBar = ReleaseDesktopRect(604f, 183f, 954f, 45f);
        ReleaseDesktopPanel(songBar, new Color(.075f, .055f, .12f),
            new Color(.34f, .27f, .46f));
        ReleaseDesktopLabel(new Rect(songBar.x + 11f, songBar.y,
                82f, songBar.height), song?.type == MusicFileType.Beat
                ? "BEAT:"
                : SettingsText("歌曲：", "SONG:"),
            releaseDesktopSmall, Color.white);
        ReleaseDesktopLabel(new Rect(songBar.x + 91f, songBar.y,
                songBar.width - 350f, songBar.height), song == null
                ? SettingsText("未选择", "UNTITLED")
                : MixDesktopShortName(song.displayName,
                    songBar.width - 370f,
                    releaseDesktopSmall), releaseDesktopSmall,
            new Color(.72f, .62f, .82f));
        var rightStyle = new GUIStyle(releaseDesktopSmall)
            { alignment = TextAnchor.MiddleRight };
        ReleaseDesktopLabel(new Rect(songBar.xMax - 245f, songBar.y,
                125f, songBar.height), SettingsText("长度", "LENGTH"),
            rightStyle, new Color(.74f, .64f, .84f));
        ReleaseDesktopLabel(new Rect(songBar.xMax - 112f, songBar.y,
                98f, songBar.height), duration > 0f
                ? StoreDesktopTime(duration) : "--:--",
            rightStyle, Color.white);

        var ruler = ReleaseDesktopRect(830f, 231f, 666f, 53f);
        DrawSfxSamplerTimeRuler(ruler, duration);

        for (var track = 0; track < SfxSamplerMaximumTracks; track++)
            DrawSfxSamplerTrack(track, duration);

        if (duration > 0f &&
            (SfxSamplerPreviewing(song) || SfxSamplerPreviewPaused(song)))
        {
            var progress = Mathf.Clamp01(sfxSamplerPreviewSource.time /
                                         Mathf.Max(.01f, duration));
            var trackStart = ReleaseDesktopRect(830f, 284f, 666f, 395f);
            var x = Mathf.Lerp(trackStart.x, trackStart.xMax, progress);
            ReleaseDesktopFill(new Rect(x - 1f, trackStart.y - 13f,
                2f, trackStart.height + 13f), Color.white);
            ReleaseDesktopFill(new Rect(x - 6f, trackStart.y - 13f,
                12f, 7f), Color.white);
        }

        if (sfxSamplerRenderInProgress)
            DrawSfxSamplerRenderWaveform(
                ReleaseDesktopRect(760f, 342f, 640f, 230f));
    }

    private void DrawSfxSamplerRenderWaveform(Rect rect)
    {
        var elapsed = Mathf.Max(0f,
            Time.realtimeSinceStartup - sfxSamplerRenderStartedAt);
        var lime = new Color(.70f, 1f, .06f);
        ReleaseDesktopFill(ReleaseDesktopRect(590f, 132f, 982f, 558f),
            new Color(.025f, .012f, .048f, .72f));
        ReleaseDesktopPanel(rect, new Color(.075f, .035f, .13f), lime);
        ReleaseDesktopLabel(new Rect(rect.x + 26f, rect.y + 15f,
                rect.width - 52f, 34f),
            SettingsText("正在合成音效成品", "SYNTHESIZING SFX MASTER"),
            releaseDesktopHeading, lime);

        const int barCount = 28;
        const float gap = 7f;
        var waveform = new Rect(rect.x + 28f, rect.y + 63f,
            rect.width - 56f, 92f);
        var barWidth = (waveform.width - gap * (barCount - 1)) / barCount;
        for (var bar = 0; bar < barCount; bar++)
        {
            var amount = SfxSamplerRenderWaveHeight(bar, elapsed);
            var height = 10f + amount * (waveform.height - 10f);
            var alpha = .48f + amount * .46f;
            ReleaseDesktopFill(new Rect(
                waveform.x + bar * (barWidth + gap),
                waveform.center.y - height * .5f,
                Mathf.Max(2f, barWidth), height),
                new Color(lime.r, lime.g, lime.b, alpha));
        }

        var percent = Mathf.RoundToInt(
            Mathf.Clamp01(sfxSamplerRenderProgress) * 100f);
        ReleaseDesktopLabel(new Rect(rect.x + 26f, rect.yMax - 58f,
                rect.width - 52f, 34f),
            SettingsText(
                $"混合 {sfxSamplerPlacements.Count} 个音效点 · {percent}%",
                $"MIXING {sfxSamplerPlacements.Count} SFX POINTS · {percent}%"),
            releaseDesktopSmall, Color.white);
    }

    private float SfxSamplerRenderWaveHeight(int bar, float elapsed)
    {
        var first = Mathf.Abs(Mathf.Sin(elapsed * 8.7f + bar * .79f));
        var second = Mathf.Abs(Mathf.Sin(elapsed * 5.1f + bar * 1.37f));
        var pulse = .68f + .32f * Mathf.Sin(elapsed * 3.8f + bar * .21f);
        return Mathf.Clamp01((.18f + first * .48f + second * .34f) * pulse);
    }

    private void SelectSfxSamplerSong(MusicFileData song)
    {
        if (song == null || song.id == sfxSamplerSelectedSongId) return;
        StopSfxSamplerPreview();
        sfxSamplerSelectedSongId = song.id;
        sfxSamplerPlacements.Clear();
        sfxSamplerTrackEffectIds.Clear();
        sfxSamplerWaveformFileId = "";
        status = SettingsText(
            $"已选择{(song.type == MusicFileType.Beat ? " BEAT" : "歌曲")} · {song.displayName}",
            $"{SfxSamplerSourceTypeLabel(song)} SELECTED · {song.displayName}");
        PlayAlchemyClick(1f);
    }

    private void SelectAndToggleSfxSamplerSong(MusicFileData song)
    {
        if (song == null) return;
        if (song.id != sfxSamplerSelectedSongId)
            SelectSfxSamplerSong(song);
        ToggleSfxSamplerPreview(song);
    }

    private void DrawSfxSamplerTimeRuler(Rect ruler, float duration)
    {
        for (var tick = 0; tick <= 24; tick++)
        {
            var x = Mathf.Lerp(ruler.x, ruler.xMax, tick / 24f);
            var major = tick % 4 == 0;
            ReleaseDesktopFill(new Rect(x, ruler.yMax -
                (major ? 15f : 9f), 1f, major ? 15f : 9f),
                new Color(.55f, .43f, .68f, .72f));
            if (!major) continue;
            var label = duration > 0f
                ? StoreDesktopTime(duration * tick / 24f) : "--:--";
            var style = new GUIStyle(releaseDesktopTiny)
                { alignment = tick == 0 ? TextAnchor.MiddleLeft :
                    tick == 24 ? TextAnchor.MiddleRight :
                    TextAnchor.MiddleCenter };
            ReleaseDesktopLabel(new Rect(x - 37f, ruler.y,
                74f, 28f), label, style,
                new Color(.70f, .61f, .80f));
        }
    }

    private void DrawSfxSamplerTrack(int track, float duration)
    {
        var rowY = 284f + track * 79f;
        var number = ReleaseDesktopRect(596f, rowY, 42f, 72f);
        var info = ReleaseDesktopRect(644f, rowY, 180f, 72f);
        var timeline = ReleaseDesktopRect(830f, rowY, 666f, 72f);
        var remove = ReleaseDesktopRect(1502f, rowY, 56f, 72f);
        var hasTrack = track < sfxSamplerTrackEffectIds.Count;
        var effect = hasTrack
            ? FindMusicFile(sfxSamplerTrackEffectIds[track]) : null;
        if (hasTrack && effect == null)
        {
            sfxSamplerTrackEffectIds.RemoveAt(track);
            return;
        }

        var accent = effect == null
            ? new Color(.48f, .41f, .59f)
            : SfxSamplerPlacementColor(effect.id);
        ReleaseDesktopPanel(number, new Color(.08f, .055f, .13f),
            new Color(.34f, .27f, .45f));
        var numberStyle = new GUIStyle(releaseDesktopHeading)
            { alignment = TextAnchor.MiddleCenter, fontSize = 21 };
        ReleaseDesktopLabel(number, (track + 1).ToString(), numberStyle,
            hasTrack ? accent : new Color(.54f, .46f, .65f));

        if (!hasTrack)
        {
            var empty = Rect.MinMaxRect(info.x, info.y,
                remove.xMax, info.yMax);
            ReleaseDesktopPanel(empty, new Color(.065f, .052f, .105f),
                new Color(.31f, .28f, .42f));
            ReleaseDesktopLabel(new Rect(empty.x + 18f, empty.y,
                    empty.width - 36f, empty.height),
                SettingsText("＋ 添加音效", "+  ADD SFX"),
                releaseDesktopSmall, new Color(.49f, .42f, .61f));
            if (UiButton(empty, new GUIContent("", SettingsText(
                    "使用左侧当前选中的音效建立新轨",
                    "ADD THE CURRENTLY SELECTED SFX AS A NEW TRACK")),
                    GUIStyle.none))
            {
                SelectSfxSamplerTrackEffect(
                    FindMusicFile(sfxSamplerSelectedEffectId));
            }
            return;
        }

        ReleaseDesktopPanel(info, new Color(.065f, .043f, .105f),
            new Color(.24f, .19f, .34f));
        DrawSfxSamplerGlyph(new Rect(info.x + 10f, info.y + 17f,
            36f, 36f), effect, accent);
        ReleaseDesktopLabel(new Rect(info.x + 55f, info.y,
                info.width - 63f, info.height),
            SfxSamplerFriendlyName(effect), releaseDesktopSmall, accent);
        UseHandCursor(info);
        if (UiButton(info, new GUIContent("", SettingsText(
                    "点击试听该音效", "CLICK TO PREVIEW THIS SFX")),
                GUIStyle.none))
        {
            sfxSamplerSelectedEffectId = effect.id;
            ToggleSfxSamplerPreview(effect, true);
            status = SettingsText(
                $"正在试听 · {SfxSamplerFriendlyName(effect)}",
                $"PREVIEWING · {SfxSamplerFriendlyName(effect)}");
        }

        ReleaseDesktopPanel(timeline, new Color(.04f, .037f, .077f),
            new Color(.22f, .18f, .31f));
        for (var grid = 0; grid <= 24; grid++)
        {
            var x = Mathf.Lerp(timeline.x, timeline.xMax, grid / 24f);
            ReleaseDesktopFill(new Rect(x, timeline.y + 1f, 1f,
                timeline.height - 2f), new Color(.27f, .24f, .39f,
                grid % 4 == 0 ? .68f : .35f));
        }
        ReleaseDesktopFill(new Rect(timeline.x, timeline.center.y,
            timeline.width, 1.5f), new Color(accent.r, accent.g,
            accent.b, .62f));
        for (var index = 0; index < sfxSamplerPlacements.Count; index++)
        {
            var placement = sfxSamplerPlacements[index];
            if (placement.sfxFileId != effect.id) continue;
            var x = Mathf.Lerp(timeline.x + 4f, timeline.xMax - 4f,
                Mathf.Clamp01(placement.timeNormalized));
            ReleaseDesktopFill(new Rect(x - 1f, timeline.center.y,
                2f, timeline.height * .40f), accent);
            ReleaseDesktopFill(new Rect(x - 6f, timeline.center.y - 6f,
                12f, 12f), accent);
        }
        if (duration > 0f && timeline.Contains(Event.current.mousePosition))
        {
            UseHandCursor(timeline);
            if (Event.current.type == EventType.MouseDown &&
                Event.current.button == 0)
            {
                var normalized = Mathf.Clamp01(
                    (Event.current.mousePosition.x - timeline.x) /
                    timeline.width);
                sfxSamplerSelectedEffectId = effect.id;
                ToggleSfxSamplerPlacement(effect.id, normalized,
                    10f / Mathf.Max(1f, timeline.width));
                Event.current.Use();
            }
        }

        ReleaseDesktopPanel(remove, new Color(.065f, .043f, .105f),
            new Color(.24f, .19f, .34f));
        if (ReleaseDesktopButton(new Rect(remove.x + 11f,
                remove.y + 17f, 34f, 38f), "×", true))
            RemoveSfxSamplerTrack(effect.id);
    }

    private void RemoveSfxSamplerTrack(string effectId)
    {
        StopSfxSamplerPreview();
        sfxSamplerTrackEffectIds.Remove(effectId);
        sfxSamplerPlacements.RemoveAll(placement =>
            placement != null && placement.sfxFileId == effectId);
        if (sfxSamplerSelectedEffectId == effectId)
            sfxSamplerSelectedEffectId = sfxSamplerTrackEffectIds.Count > 0
                ? sfxSamplerTrackEffectIds[0] : "";
        status = SettingsText("音效轨已删除", "SFX TRACK REMOVED");
        PlayAlchemyClick(.84f);
    }

    private void DrawSfxSamplerTransport()
    {
        var song = FindMusicFile(sfxSamplerSelectedSongId);
        EnsureMusicFileClip(song);
        var duration = song?.clip == null ? 0f : song.clip.length;
        var playing = SfxSamplerPreviewing(song);
        var paused = SfxSamplerPreviewPaused(song);
        var panel = ReleaseDesktopRect(590f, 704f, 982f, 96f);
        ReleaseDesktopPanel(panel, new Color(.10f, .055f, .14f),
            new Color(.37f, .25f, .48f));

        var play = ReleaseDesktopRect(605f, 718f, 70f, 70f);
        var canPlay = song?.clip != null;
        var playClicked = ReleaseDesktopButton(play, "", canPlay,
            new Color(.08f, .045f, .12f));
        var playIconStyle = new GUIStyle(releaseDesktopHeading)
        {
            alignment = TextAnchor.MiddleCenter,
            fontSize = playing ? 20 : 27,
            padding = new RectOffset(playing ? 0 : 3, 0, 0, 0)
        };
        ReleaseDesktopLabel(play, playing ? "Ⅱ" : "▶", playIconStyle,
            canPlay ? new Color(1f, .32f, .70f) :
                new Color(.43f, .37f, .49f));
        if (playClicked)
            ToggleSfxSamplerPreview(song);
        var progress = ReleaseDesktopRect(690f, 766f, 390f, 12f);
        HandleSfxSamplerSeekInput(progress, song, duration);
        playing = SfxSamplerPreviewing(song);
        paused = SfxSamplerPreviewPaused(song);
        var elapsed = (playing || paused) && sfxSamplerPreviewSource != null
            ? Mathf.Clamp(sfxSamplerPreviewSource.time, 0f, duration) : 0f;
        ReleaseDesktopLabel(ReleaseDesktopRect(690f, 721f, 250f, 35f),
            $"{StoreDesktopTime(elapsed)}  /  " +
            (duration > 0f ? StoreDesktopTime(duration) : "--:--"),
            releaseDesktopHeading, Color.white);
        ReleaseDesktopFill(progress, new Color(.24f, .19f, .34f));
        if (duration > 0f)
        {
            var normalized = Mathf.Clamp01(elapsed / duration);
            ReleaseDesktopFill(new Rect(progress.x, progress.y,
                progress.width * normalized,
                progress.height), new Color(1f, .46f, .82f));
            var thumbX = Mathf.Lerp(progress.x, progress.xMax, normalized);
            ReleaseDesktopFill(new Rect(thumbX - 3f, progress.y - 5f,
                6f, progress.height + 10f), Color.white);
        }

        var oldButtonSize = releaseDesktopText.fontSize;
        releaseDesktopText.fontSize = 14;
        try
        {
            var renderRect = ReleaseDesktopRect(1110f, 724f, 447f, 57f);
            if (sfxSamplerRenderInProgress)
                DrawSfxSamplerRenderProgress(renderRect);
            else if (ReleaseDesktopButton(renderRect,
                         SettingsText("生成带音效版本", "RENDER SFX VERSION"),
                         song?.clip != null &&
                         sfxSamplerPlacements.Count > 0,
                         new Color(1f, .36f, .65f)))
                RenderSfxSamplerArrangement();
        }
        finally
        {
            releaseDesktopText.fontSize = oldButtonSize;
        }
    }

    private void HandleSfxSamplerSeekInput(Rect progress, MusicFileData song,
        float duration)
    {
        var currentEvent = Event.current;
        if (currentEvent == null || song?.clip == null || duration <= 0f)
            return;
        var hitRect = new Rect(progress.x, progress.y - 10f,
            progress.width, progress.height + 20f);
        UseHandCursor(hitRect);
        if (currentEvent.type == EventType.MouseDown &&
            currentEvent.button == 0 && hitRect.Contains(currentEvent.mousePosition))
        {
            sfxSamplerSeekDragging = true;
            SeekSfxSamplerPreview(song,
                (currentEvent.mousePosition.x - progress.x) / progress.width);
            currentEvent.Use();
            return;
        }
        if (!sfxSamplerSeekDragging || currentEvent.button != 0 ||
            (currentEvent.type != EventType.MouseDrag &&
             currentEvent.type != EventType.MouseUp)) return;
        SeekSfxSamplerPreview(song,
            (currentEvent.mousePosition.x - progress.x) / progress.width);
        if (currentEvent.type == EventType.MouseUp)
            sfxSamplerSeekDragging = false;
        currentEvent.Use();
    }

    private void SeekSfxSamplerPreview(MusicFileData song, float normalized)
    {
        EnsureMusicFileClip(song);
        if (song?.clip == null) return;
        if (!SfxSamplerPreviewing(song) && !SfxSamplerPreviewPaused(song))
            ToggleSfxSamplerPreview(song);
        if (sfxSamplerPreviewSource?.clip == null ||
            sfxSamplerPreviewFileId != song.id) return;
        var timelineDuration = song.clip.length;
        var targetTime = Mathf.Clamp01(normalized) * timelineDuration;
        sfxSamplerPreviewSource.time = Mathf.Min(targetTime,
            Mathf.Max(0f, sfxSamplerPreviewSource.clip.length - .001f));
        status = SettingsText(
            $"预览定位 · {StoreDesktopTime(targetTime)}",
            $"PREVIEW SEEK · {StoreDesktopTime(targetTime)}");
    }

    private void DrawSfxSamplerRenderProgress(Rect rect)
    {
        var elapsed = Mathf.Max(0f,
            Time.realtimeSinceStartup - sfxSamplerRenderStartedAt);
        var pulse = .5f + .5f * Mathf.Sin(elapsed * 7f);
        var baseColor = Color.Lerp(new Color(.68f, .10f, .43f),
            new Color(1f, .34f, .68f), .35f + pulse * .22f);
        ReleaseDesktopPanel(rect, baseColor,
            new Color(1f, .76f, .91f));

        var sweepWidth = Mathf.Max(20f, rect.width * .18f);
        var sweepTravel = rect.width + sweepWidth;
        var sweepX = rect.x - sweepWidth +
            Mathf.Repeat(elapsed * rect.width * 1.15f, sweepTravel);
        var clippedX = Mathf.Max(rect.x, sweepX);
        var clippedMax = Mathf.Min(rect.xMax, sweepX + sweepWidth);
        if (clippedMax > clippedX)
            ReleaseDesktopFill(new Rect(clippedX, rect.y + 2f,
                clippedMax - clippedX, rect.height - 7f),
                new Color(1f, 1f, 1f, .13f));

        var label = SettingsText(
            "正在生成" + SfxSamplerRenderDots(elapsed),
            "RENDERING" + SfxSamplerRenderDots(elapsed));
        ReleaseDesktopLabel(new Rect(rect.x, rect.y + 1f,
            rect.width, rect.height - 10f), label,
            releaseDesktopText, Color.white);
        var track = new Rect(rect.x + 8f, rect.yMax - 8f,
            rect.width - 16f, 4f);
        ReleaseDesktopFill(track, new Color(.20f, .035f, .16f, .68f));
        ReleaseDesktopFill(new Rect(track.x, track.y,
            track.width * Mathf.Clamp01(sfxSamplerRenderProgress),
            track.height), Color.white);
    }

    private string SfxSamplerRenderDots(float elapsed)
    {
        return new string('·', 1 + Mathf.FloorToInt(
            Mathf.Max(0f, elapsed) * 4f) % 3);
    }

    private void DrawSfxSamplerWaveform(Rect timeline, MusicFileData song)
    {
        EnsureSfxSamplerWaveform(song);
        var center = timeline.center.y + 2f;
        var barWidth = timeline.width / sfxSamplerWaveform.Length;
        for (var index = 0; index < sfxSamplerWaveform.Length; index++)
        {
            var amount = Mathf.Clamp01(sfxSamplerWaveform[index]);
            var height = 4f + amount * (timeline.height * .64f);
            var color = index % 2 == 0
                ? new Color(.96f, .19f, .69f, .80f)
                : new Color(.70f, .24f, .92f, .66f);
            ReleaseDesktopFill(new Rect(timeline.x + index * barWidth,
                center - height * .5f, Mathf.Max(1f, barWidth - 1f), height),
                color);
        }

        var duration = song?.clip == null ? 0f : song.clip.length;
        ReleaseDesktopLabel(new Rect(timeline.x + 8f, timeline.yMax - 25f,
                80f, 20f), "0:00", releaseDesktopTiny, Color.white);
        var oldAlignment = releaseDesktopTiny.alignment;
        releaseDesktopTiny.alignment = TextAnchor.MiddleRight;
        ReleaseDesktopLabel(new Rect(timeline.xMax - 88f,
                timeline.yMax - 25f, 80f, 20f),
            duration > 0f ? StoreDesktopTime(duration) : "--:--",
            releaseDesktopTiny, Color.white);
        releaseDesktopTiny.alignment = oldAlignment;
    }

    private void EnsureSfxSamplerWaveform(MusicFileData song)
    {
        if (song != null && song.id == sfxSamplerWaveformFileId) return;
        Array.Clear(sfxSamplerWaveform, 0, sfxSamplerWaveform.Length);
        sfxSamplerWaveformFileId = song?.id ?? "";
        EnsureMusicFileClip(song);
        if (song?.clip == null || song.clip.samples <= 0) return;

        var channels = Mathf.Max(1, song.clip.channels);
        var frames = Mathf.Max(8, Mathf.Min(64,
            song.clip.samples / sfxSamplerWaveform.Length));
        var scratch = new float[frames * channels];
        for (var bar = 0; bar < sfxSamplerWaveform.Length; bar++)
        {
            var offset = Mathf.Clamp(Mathf.RoundToInt(
                    (song.clip.samples - frames) *
                    (bar / (float)Mathf.Max(1,
                        sfxSamplerWaveform.Length - 1))),
                0, Mathf.Max(0, song.clip.samples - frames));
            Array.Clear(scratch, 0, scratch.Length);
            if (!song.clip.GetData(scratch, offset)) continue;
            var peak = 0f;
            for (var sample = 0; sample < scratch.Length; sample++)
                peak = Mathf.Max(peak, Mathf.Abs(scratch[sample]));
            sfxSamplerWaveform[bar] = Mathf.Sqrt(Mathf.Clamp01(peak * 1.7f));
        }
    }

    private void DrawSfxSamplerEffectBank(List<MusicFileData> effects)
    {
        var panel = ReleaseDesktopRect(400f, 519f, 1168f, 264f);
        ReleaseDesktopPanel(panel, ReleaseDesktopPaper,
            new Color(.44f, .20f, .48f));
        ReleaseDesktopLabel(ReleaseDesktopRect(422f, 527f, 765f, 31f),
            SettingsText("③ 选择已有音效", "③ SELECT AN OWNED SFX"),
            releaseDesktopHeading, ReleaseDesktopBlue);
        if (effects.Count == 0)
        {
            ReleaseDesktopLabel(ReleaseDesktopRect(530f, 625f, 900f, 55f),
                SettingsText("还没有音效 · 可从商店购买或在创作中发现",
                    "NO SFX OWNED · BUY OR DISCOVER SOUNDS WHILE CREATING"),
                releaseDesktopHeading, new Color(.42f, .34f, .46f));
            return;
        }

        var first = sfxSamplerEffectPage * SfxSamplerEffectPageSize;
        for (var cell = 0; cell < SfxSamplerEffectPageSize &&
             first + cell < effects.Count; cell++)
        {
            var effect = effects[first + cell];
            var selected = effect.id == sfxSamplerSelectedEffectId;
            var column = cell % 5;
            var row = cell / 5;
            var rect = ReleaseDesktopRect(421f + column * 220f,
                567f + row * 78f, 205f, 65f);
            var accent = SfxSamplerPlacementColor(effect.id);
            ReleaseDesktopPanel(rect,
                selected ? Color.Lerp(Color.white, accent, .22f) : Color.white,
                selected ? accent : new Color(.56f, .49f, .61f));
            ReleaseDesktopFill(new Rect(rect.x, rect.y, 5f, rect.height),
                accent);
            ReleaseDesktopLabel(new Rect(rect.x + 12f, rect.y + 4f,
                    rect.width - 20f, 28f),
                MixDesktopShortName(effect.displayName, rect.width - 24f,
                    releaseDesktopTiny), releaseDesktopTiny,
                ReleaseDesktopInk);
            EnsureMusicFileClip(effect);
            ReleaseDesktopLabel(new Rect(rect.x + 12f, rect.y + 33f,
                    rect.width - 20f, 23f),
                effect.clip == null ? SettingsText("不可读取", "UNAVAILABLE") :
                SettingsText("点击选择并试听", "SELECT + PREVIEW"),
                releaseDesktopTiny, new Color(.40f, .32f, .44f));
            if (UiButton(rect, new GUIContent("", effect.displayName),
                    GUIStyle.none))
            {
                sfxSamplerSelectedEffectId = effect.id;
                ToggleSfxSamplerPreview(effect, true);
                PlayAlchemyClick(1.08f);
            }
        }
        DrawSfxSamplerPager(ReleaseDesktopRect(1220f, 718f, 315f, 46f),
            ref sfxSamplerEffectPage,
            SfxSamplerPageCount(effects.Count, SfxSamplerEffectPageSize));
    }

    private void DrawSfxSamplerPager(Rect rect, ref int page, int pages)
    {
        if (pages <= 1) return;
        var buttonWidth = rect.width * .30f;
        if (ReleaseDesktopButton(new Rect(rect.x, rect.y,
                buttonWidth, rect.height), "‹", page > 0))
        {
            page--;
            PlayAlchemyClick(.94f);
        }
        var style = new GUIStyle(releaseDesktopSmall)
            { alignment = TextAnchor.MiddleCenter };
        ReleaseDesktopLabel(new Rect(rect.x + buttonWidth, rect.y,
                rect.width - buttonWidth * 2f, rect.height),
            $"{page + 1}/{pages}", style, ReleaseDesktopInk);
        if (ReleaseDesktopButton(new Rect(rect.xMax - buttonWidth, rect.y,
                buttonWidth, rect.height), "›", page + 1 < pages))
        {
            page++;
            PlayAlchemyClick(1.04f);
        }
    }

    private void DrawSfxSamplerStatus(IReadOnlyList<MusicFileData> sources,
        int effectCount)
    {
        var masterCount = sources?.Count(file =>
            file?.type == MusicFileType.FullMix) ?? 0;
        var beatCount = sources?.Count(file =>
            file?.type == MusicFileType.Beat) ?? 0;
        ReleaseDesktopFill(ReleaseDesktopRect(18f, 806f, 1564f, 58f),
            new Color(.25f, .025f, .21f));
        ReleaseDesktopLabel(ReleaseDesktopRect(38f, 806f, 1110f, 58f),
            status, releaseDesktopSmall, Color.white);
        ReleaseDesktopLabel(ReleaseDesktopRect(1180f, 806f, 370f, 58f),
            SettingsText(
                $"成品 {masterCount} · BEAT {beatCount} · 音效 {effectCount}",
                $"MASTERS {masterCount} · BEATS {beatCount} · SFX {effectCount}"),
            releaseDesktopSmall, new Color(1f, .66f, .90f));
    }

    private void AddSfxSamplerPlacement(string effectId, float normalized)
    {
        if (sfxSamplerPlacements.Count >= SfxSamplerMaximumPlacements)
        {
            status = SettingsText(
                $"一首歌最多放置 {SfxSamplerMaximumPlacements} 个音效点",
                $"MAXIMUM {SfxSamplerMaximumPlacements} SFX POINTS PER SONG");
            PlayAlchemyClick(.68f);
            return;
        }
        var effect = FindMusicFile(effectId);
        var song = FindMusicFile(sfxSamplerSelectedSongId);
        EnsureMusicFileClip(song);
        if (effect == null || song?.clip == null) return;
        normalized = Mathf.Clamp01(normalized);
        sfxSamplerPlacements.Add(new SfxPlacementData
        {
            sfxFileId = effectId,
            timeNormalized = normalized,
            gain = SfxSamplerDefaultPlacementGain
        });
        sfxSamplerPlacements.Sort((left, right) =>
            left.timeNormalized.CompareTo(right.timeNormalized));
        status = SettingsText(
            $"已添加 {effect.displayName} · {StoreDesktopTime(song.clip.length * normalized)}",
            $"PLACED {effect.displayName} · {StoreDesktopTime(song.clip.length * normalized)}");
        if (track05MissionAccepted && !track05First808Placed &&
            effectId == Track05Required808MusicFileId())
        {
            track05First808Placed = true;
            anonymousContactUnread = true;
            contactsUnread = true;
            ShowPhoneMessagePopup(UnknownContactIndex);
            SaveCareerProgress();
        }
        PlaySfxSamplerPlacementPreview(song, effect, normalized);
    }

    private void ToggleSfxSamplerPlacement(string effectId,
        float normalized, float hitToleranceNormalized)
    {
        normalized = Mathf.Clamp01(normalized);
        var nearest = -1;
        var nearestDistance = Mathf.Max(0f, hitToleranceNormalized);
        for (var index = 0; index < sfxSamplerPlacements.Count; index++)
        {
            var placement = sfxSamplerPlacements[index];
            if (placement == null || placement.sfxFileId != effectId)
                continue;
            var distance = Mathf.Abs(placement.timeNormalized - normalized);
            if (distance > nearestDistance) continue;
            nearest = index;
            nearestDistance = distance;
        }

        if (nearest < 0)
        {
            AddSfxSamplerPlacement(effectId, normalized);
            return;
        }

        var removed = sfxSamplerPlacements[nearest];
        var song = FindMusicFile(sfxSamplerSelectedSongId);
        var effect = FindMusicFile(effectId);
        StopSfxSamplerPreview();
        sfxSamplerPlacements.RemoveAt(nearest);
        status = SettingsText(
            $"已删除 {effect?.displayName ?? "音效"} · " +
            $"{StoreDesktopTime((song?.clip?.length ?? 0f) * removed.timeNormalized)}",
            $"REMOVED {effect?.displayName ?? "SFX"} · " +
            $"{StoreDesktopTime((song?.clip?.length ?? 0f) * removed.timeNormalized)}");
        PlayAlchemyClick(.78f);
    }

    private void RenderSfxSamplerArrangement()
    {
        if (sfxSamplerRenderInProgress) return;
        StopSfxSamplerPreview();
        var source = FindMusicFile(sfxSamplerSelectedSongId);
        EnsureMusicFileClip(source);
        if (source?.clip == null || sfxSamplerPlacements.Count == 0)
        {
            ShowSfxSamplerRenderFailure();
            return;
        }

        var placements = sfxSamplerPlacements
            .Where(placement => placement != null)
            .Select(placement => placement.Clone()).ToList();
        sfxSamplerRenderInProgress = true;
        sfxSamplerRenderProgress = .08f;
        sfxSamplerRenderStartedAt = Time.realtimeSinceStartup;
        status = SettingsText("正在生成带音效版本 · 混合时间轴音效",
            "RENDERING SFX VERSION · MIXING TIMELINE EFFECTS");
        PlayMixAlchemyProcessSfx(false);
        sfxSamplerRenderRoutine = StartCoroutine(
            RenderSfxSamplerArrangementRoutine(source, placements));
    }

    private System.Collections.IEnumerator RenderSfxSamplerArrangementRoutine(
        MusicFileData source, IReadOnlyList<SfxPlacementData> placements)
    {
        // Give the waveform enough visible motion to acknowledge the click
        // before main-thread AudioClip reads begin.
        var revealStartedAt = Time.realtimeSinceStartup;
        while (Time.realtimeSinceStartup - revealStartedAt < .18f)
        {
            sfxSamplerRenderProgress = Mathf.Lerp(.08f, .24f,
                (Time.realtimeSinceStartup - revealStartedAt) / .18f);
            yield return null;
        }
        sfxSamplerRenderProgress = .24f;

        SfxSamplerRenderSnapshot snapshot = null;
        try
        {
            snapshot = CaptureSfxSamplerRenderSnapshot(source, placements);
        }
        catch (Exception exception)
        {
            Debug.LogWarning($"SFX sampler capture failed: {exception.Message}");
        }
        if (snapshot == null)
        {
            ShowSfxSamplerRenderFailure();
            yield break;
        }

        // All AudioClip reads above stay on Unity's main thread. The expensive
        // sample insertion and resampling below is pure PCM work, so the
        // progress animation can continue repainting while it runs.
        var renderTask = Task.Run(() => RenderSfxSamplerSnapshot(snapshot));
        var mixStartedAt = Time.realtimeSinceStartup;
        while (!renderTask.IsCompleted)
        {
            var elapsed = Time.realtimeSinceStartup - mixStartedAt;
            sfxSamplerRenderProgress = Mathf.Lerp(.24f, .80f,
                1f - Mathf.Exp(-elapsed * 1.35f));
            yield return null;
        }
        if (renderTask.IsFaulted)
        {
            var message = renderTask.Exception?.GetBaseException().Message ??
                          "unknown render error";
            Debug.LogWarning($"SFX sampler render failed: {message}");
            ShowSfxSamplerRenderFailure();
            yield break;
        }

        var buffer = renderTask.Result;
        var renderedClip = CreateSfxSamplerRenderedClip(buffer);
        var rendered = BuildSfxSamplerResultMetadata(source,
            buffer?.applied, renderedClip);
        if (rendered == null)
        {
            if (renderedClip != null)
                DestroyTransientAlchemyClip(renderedClip);
            ShowSfxSamplerRenderFailure();
            yield break;
        }

        status = SettingsText("音效混合完成 · 正在准备成品",
            "SFX MIX COMPLETE · PREPARING MASTER");
        var finishStartedAt = Time.realtimeSinceStartup;
        while (Time.realtimeSinceStartup - finishStartedAt < .28f)
        {
            sfxSamplerRenderProgress = Mathf.Lerp(.82f, .98f,
                (Time.realtimeSinceStartup - finishStartedAt) / .28f);
            yield return null;
        }

        mixAlchemyResult = rendered;
        BeginMusicFileNaming(rendered, 4);
        sfxSamplerRenderProgress = 1f;
        status = source.type == MusicFileType.Beat
            ? SettingsText("带音效的 BEAT 已生成 · 请命名",
                "SFX BEAT READY · NAME YOUR FILE")
            : SettingsText("音效成品已生成 · 请命名",
                "SFX MASTER READY · NAME YOUR FILE");
        yield return null;

        BeginMixAlchemyResultWrite(rendered);
        sfxSamplerPlacements.Clear();
        sfxSamplerTrackEffectIds.Clear();
        sfxSamplerWaveformFileId = "";
        sfxSamplerRenderInProgress = false;
        sfxSamplerRenderRoutine = null;
        PlayMixAlchemyProcessSfx(true);
    }

    private void ShowSfxSamplerRenderFailure()
    {
        sfxSamplerRenderInProgress = false;
        sfxSamplerRenderProgress = 0f;
        sfxSamplerRenderRoutine = null;
        status = SettingsText(
            "音效渲染失败 · 请确认歌曲和音效都可以试听",
            "SFX RENDER FAILED · CHECK THAT THE SONG AND SOUNDS CAN PLAY");
        PlayAlchemyClick(.66f);
    }

    private MusicFileData BuildSfxSamplerResult(MusicFileData source,
        IReadOnlyList<SfxPlacementData> requestedPlacements)
    {
        var snapshot = CaptureSfxSamplerRenderSnapshot(source,
            requestedPlacements);
        var buffer = RenderSfxSamplerSnapshot(snapshot);
        var renderedClip = CreateSfxSamplerRenderedClip(buffer);
        var result = BuildSfxSamplerResultMetadata(source,
            buffer?.applied, renderedClip);
        if (result == null && renderedClip != null)
            DestroyTransientAlchemyClip(renderedClip);
        return result;
    }

    private SfxSamplerRenderSnapshot CaptureSfxSamplerRenderSnapshot(
        MusicFileData source,
        IReadOnlyList<SfxPlacementData> requestedPlacements)
    {
        EnsureMusicFileClip(source);
        if (source?.clip == null || requestedPlacements == null ||
            requestedPlacements.Count == 0) return null;

        var candidates = requestedPlacements
            .Where(placement => placement != null &&
                   !string.IsNullOrWhiteSpace(placement.sfxFileId))
            .Select(placement => placement.Clone())
            .OrderBy(placement => placement.timeNormalized)
            .Take(SfxSamplerMaximumPlacements)
            .ToList();
        var allowedEffectIds = new HashSet<string>();
        var valid = new List<SfxPlacementData>();
        foreach (var placement in candidates)
        {
            if (!allowedEffectIds.Contains(placement.sfxFileId) &&
                allowedEffectIds.Count >= SfxSamplerMaximumTracks)
                continue;
            allowedEffectIds.Add(placement.sfxFileId);
            valid.Add(placement);
        }
        var snapshot = new SfxSamplerRenderSnapshot
        {
            source = CaptureSfxSamplerPcmClip(source.clip)
        };
        if (snapshot.source == null) return null;
        var effectCache = new Dictionary<string, SfxSamplerPcmClip>();
        foreach (var placement in valid)
        {
            var effect = FindMusicFile(placement.sfxFileId);
            if (effect == null || effect.type != MusicFileType.SFX ||
                IsReplacementVocalizerFile(effect)) continue;
            EnsureMusicFileClip(effect);
            if (effect.clip == null) continue;
            if (!effectCache.TryGetValue(effect.id, out var effectPcm))
            {
                effectPcm = CaptureSfxSamplerPcmClip(effect.clip);
                if (effectPcm == null) continue;
                effectCache[effect.id] = effectPcm;
            }
            placement.timeNormalized = Mathf.Clamp01(
                placement.timeNormalized);
            placement.gain = Mathf.Clamp(placement.gain, .05f, 1.25f);
            snapshot.items.Add(new SfxSamplerRenderWorkItem
            {
                placement = placement,
                effect = effectPcm,
                startSeconds = source.clip.length * placement.timeNormalized
            });
        }
        return snapshot.items.Count > 0 ? snapshot : null;
    }

    private static SfxSamplerPcmClip CaptureSfxSamplerPcmClip(AudioClip clip)
    {
        if (clip == null) return null;
        if (clip.loadState == AudioDataLoadState.Unloaded &&
            !clip.LoadAudioData()) return null;
        if (clip.loadState != AudioDataLoadState.Loaded) return null;
        var samples = new float[clip.samples * clip.channels];
        if (!clip.GetData(samples, 0)) return null;
        return new SfxSamplerPcmClip
        {
            name = clip.name,
            samples = samples,
            channels = clip.channels,
            frequency = clip.frequency
        };
    }

    private static SfxSamplerRenderBuffer RenderSfxSamplerSnapshot(
        SfxSamplerRenderSnapshot snapshot)
    {
        if (snapshot?.source?.samples == null || snapshot.items.Count == 0)
            return null;
        var result = new SfxSamplerRenderBuffer
        {
            name = snapshot.source.name,
            samples = snapshot.source.samples,
            channels = snapshot.source.channels,
            frequency = snapshot.source.frequency
        };
        foreach (var item in snapshot.items)
        {
            var next = AudioMixProcessor.InsertOneShotSamples(result.samples,
                result.channels, result.frequency, item.effect.samples,
                item.effect.channels, item.effect.frequency,
                item.startSeconds, item.placement.gain, false);
            if (next == null) continue;
            result.samples = next;
            result.name += " + Insert FX";
            result.applied.Add(item.placement);
        }
        if (result.applied.Count > 0)
            AudioMixProcessor.NormalizeOneShotMix(result.samples);
        return result.applied.Count > 0 ? result : null;
    }

    private static AudioClip CreateSfxSamplerRenderedClip(
        SfxSamplerRenderBuffer buffer)
    {
        if (buffer?.samples == null || buffer.channels < 1 ||
            buffer.frequency < 1) return null;
        var frameCount = buffer.samples.Length / buffer.channels;
        if (frameCount < 1) return null;
        var clip = AudioClip.Create(buffer.name, frameCount, buffer.channels,
            buffer.frequency, false);
        if (clip.SetData(buffer.samples, 0)) return clip;
        DestroyTransientAlchemyClip(clip);
        return null;
    }

    private MusicFileData BuildSfxSamplerResultMetadata(MusicFileData source,
        IReadOnlyList<SfxPlacementData> applied, AudioClip renderedClip)
    {
        if (source?.clip == null || renderedClip == null || applied == null ||
            applied.Count == 0) return null;

        var clone = JsonUtility.FromJson<MusicFileData>(
            JsonUtility.ToJson(source)) ?? new MusicFileData();
        clone.id = NewMusicFileId("sfxmix");
        clone.displayName = UniqueMusicFileName(
            Path.GetFileNameWithoutExtension(source.displayName) +
            "_SFX.wav");
        // A treated beat must remain a Beat so it can still be used as an
        // instrumental in the mixer; completed songs remain completed songs.
        clone.type = source.type;
        // Tempo belongs to the underlying song. Keep it explicit here so an
        // SFX render can never silently turn a known tempo into zero.
        clone.bpm = source.bpm;
        clone.audioPath = "";
        clone.clip = renderedClip;
        clone.hasBeenReleased = false;
        clone.reactionProfile = null;
        clone.reactionProfileJson = "";
        clone.evaluationResult = null;
        clone.parentIds = new List<string> { source.id };
        clone.sourceFileIds = source.sourceFileIds == null
            ? new List<string>() : new List<string>(source.sourceFileIds);
        if (!clone.sourceFileIds.Contains(source.id))
            clone.sourceFileIds.Add(source.id);
        clone.tags = source.tags == null
            ? new List<string>() : new List<string>(source.tags);
        if (!clone.tags.Contains("inserted-sfx"))
            clone.tags.Add("inserted-sfx");

        // Materialize task identity on the new render instead of depending on
        // the source Mix remaining in the finite project-file library. This is
        // especially important for legacy Mixes whose task metadata still
        // lives only on their Vocal parent.
        var inheritedTaskIndex = ResolveMusicFileLyricTaskIndex(source);
        if (inheritedTaskIndex >= 0)
            clone.lyricTaskIndex = inheritedTaskIndex;
        var inheritedDraft = ResolveMusicFileLyrics(source, false);
        if (!string.IsNullOrWhiteSpace(inheritedDraft))
            clone.lyricDraft = inheritedDraft;
        var inheritedTranscript = ResolveMusicFileLyrics(source, true);
        if (!string.IsNullOrWhiteSpace(inheritedTranscript))
            clone.lyricTranscript = inheritedTranscript;

        clone.tags.RemoveAll(tag => tag != null &&
            tag.StartsWith("sfx-points:", StringComparison.Ordinal));
        clone.tags.Add($"sfx-points:{applied.Count}");
        clone.sfxPlacements = source.sfxPlacements == null
            ? new List<SfxPlacementData>()
            : source.sfxPlacements.Where(item => item != null)
                .Select(item => item.Clone()).ToList();
        clone.sfxPlacements.AddRange(applied.Select(item => item.Clone()));
        ApplySfxSamplerEmoRapEvidence(clone, clone.sfxPlacements);
        if (clone.mixHistory == null)
            clone.mixHistory = new List<MixHistoryEvent>();
        foreach (var placement in applied)
        {
            if (!clone.sourceFileIds.Contains(placement.sfxFileId))
                clone.sourceFileIds.Add(placement.sfxFileId);
            clone.mixHistory.Add(new MixHistoryEvent
            {
                action = "timeline_sfx",
                targetId = placement.sfxFileId,
                time = source.clip.length * placement.timeNormalized,
                value = placement.gain
            });
        }
        clone.chaos = Mathf.Clamp(clone.chaos +
            Mathf.Min(8f, applied.Count * 1.15f), 0f, 100f);
        clone.weirdness = Mathf.Clamp(clone.weirdness +
            Mathf.Min(10f, applied.Count * 1.4f), 0f, 100f);
        BlendSfxSamplerResultVibe(clone, applied);
        return clone;
    }

    private void BlendSfxSamplerResultVibe(MusicFileData target,
        IReadOnlyList<SfxPlacementData> placements)
    {
        // Timeline SFX now blend into the source vibe by weight instead of
        // stacking additively. Additive stacking let players march high-vibe
        // SFX up to a maxed profile; a weighted average converges toward the
        // contributors, so same-direction SFX reinforce with diminishing
        // returns and clashing SFX genuinely dilute the source identity.
        if (target == null || placements == null || placements.Count == 0)
            return;
        var source = target.vibeProfile;
        if (source == null && target.vibeManualOverride == false &&
            target.vibeAutoGenerated == false)
        {
            VibeProfileResolver.RebuildMaterialVibe(target);
            source = target.vibeProfile;
        }
        var contributions = new List<WeightedVibeBlend.Contribution>();
        var names = new List<string>();
        foreach (var placement in placements)
        {
            if (placement == null ||
                string.IsNullOrWhiteSpace(placement.sfxFileId)) continue;
            var effect = FindMusicFile(placement.sfxFileId);
            if (effect?.vibeProfile == null) continue;
            // Audible factor keeps inaudible placements from earning vibe
            // weight; weight stays centralized in WeightedVibeBlend.
            contributions.Add(new WeightedVibeBlend.Contribution(
                effect.vibeProfile, WeightedVibeBlend.SfxWeight,
                Mathf.Clamp01(placement.gain)));
            names.Add(effect.displayName);
        }
        if (contributions.Count == 0) return;
        var blended = WeightedVibeBlend.Blend(source, contributions);
        blended.Clamp();
        target.vibeProfile = blended;
        target.vibeManualOverride = true;
        target.vibeAutoGenerated = false;
        target.vibeConfidence = .80f;
        if (VibeQualityPolicy.DebugLoggingEnabled)
            Debug.Log(VibeQualityPolicy.BuildBlendReport(
                source, target.displayName, contributions, names, blended));
    }

    private bool ApplySfxSamplerEmoRapEvidence(MusicFileData target,
        IReadOnlyList<SfxPlacementData> placements)
    {
        if (target == null || placements == null || placements.Count == 0)
            return false;

        var insertedBass = 0f;
        foreach (var placement in placements)
        {
            if (placement == null ||
                string.IsNullOrWhiteSpace(placement.sfxFileId)) continue;
            var effect = FindMusicFile(placement.sfxFileId);
            if (!SfxSamplerEffectIs808(effect)) continue;
            // Timeline gain is the audible contribution of this authored 808.
            // A normal placement (.72+) clears the brief's 60-point threshold;
            // turning it down far enough still prevents inaudible task credit.
            insertedBass = Mathf.Max(insertedBass,
                100f * Mathf.Clamp01(placement.gain));
        }
        if (insertedBass <= 0f) return false;

        var traits = target.emoRapTraits != null
            ? target.emoRapTraits.Clone()
            : EmoRapBeatPolicy.ReadTraits(target);
        var changed = insertedBass > traits.bass;
        traits.bass = Mathf.Max(traits.bass, insertedBass);
        target.emoRapTraits = traits;
        if (target.tags == null) target.tags = new List<string>();
        if (!target.tags.Contains("808"))
        {
            target.tags.Add("808");
            changed = true;
        }
        return changed;
    }

    private static bool SfxSamplerEffectIs808(MusicFileData effect)
    {
        if (effect == null || effect.type != MusicFileType.SFX) return false;
        if (EmoRapBeatPolicy.Is808Source(effect)) return true;

        // Saves created before the 808 production tag was authored still use
        // this stable store-file ID. Recognize it without trusting filenames.
        var slot = StoreMixerBeatSlot(Track05Required808StoreIndex);
        return string.Equals(effect.id,
            $"store_mixer_beat_{slot + 1:00}", StringComparison.Ordinal);
    }

    private static Color SfxSamplerPlacementColor(string id)
    {
        unchecked
        {
            var hash = 17;
            foreach (var character in id ?? "") hash = hash * 31 + character;
            var colors = new[]
            {
                new Color(1f, .18f, .58f), new Color(.72f, .20f, 1f),
                new Color(1f, .45f, .12f), new Color(.18f, .82f, .93f),
                new Color(.72f, 1f, .08f)
            };
            return colors[Mathf.Abs(hash % colors.Length)];
        }
    }

    private AudioSource EnsureSfxSamplerPreviewSource()
    {
        if (sfxSamplerPreviewSource == null)
            sfxSamplerPreviewSource = gameObject.AddComponent<AudioSource>();
        ConfigureSfxSamplerPreviewSource(sfxSamplerPreviewSource, 12);
        return sfxSamplerPreviewSource;
    }

    private AudioSource EnsureSfxSamplerPlacementPreviewSource()
    {
        for (var index = 0;
             index < sfxSamplerPlacementPreviewVoices.Count; index++)
        {
            var candidate = sfxSamplerPlacementPreviewVoices[index];
            if (candidate == null || candidate.isPlaying) continue;
            ConfigureSfxSamplerPreviewSource(candidate, 4);
            sfxSamplerPlacementPreviewSource = candidate;
            return candidate;
        }

        if (sfxSamplerPlacementPreviewVoices.Count <
            SfxSamplerLivePreviewVoiceCount)
        {
            sfxSamplerPlacementPreviewSource =
                gameObject.AddComponent<AudioSource>();
            sfxSamplerPlacementPreviewVoices.Add(
                sfxSamplerPlacementPreviewSource);
        }
        else
        {
            var voiceIndex = sfxSamplerPlacementPreviewVoiceCursor %
                             sfxSamplerPlacementPreviewVoices.Count;
            sfxSamplerPlacementPreviewVoiceCursor++;
            sfxSamplerPlacementPreviewSource =
                sfxSamplerPlacementPreviewVoices[voiceIndex];
            sfxSamplerPlacementPreviewSource.Stop();
        }
        ConfigureSfxSamplerPreviewSource(
            sfxSamplerPlacementPreviewSource, 4);
        return sfxSamplerPlacementPreviewSource;
    }

    private static void ConfigureSfxSamplerPreviewSource(AudioSource source,
        int priority)
    {
        if (source == null) return;
        source.enabled = true;
        source.mute = false;
        source.playOnAwake = false;
        source.loop = false;
        source.spatialBlend = 0f;
        source.ignoreListenerPause = true;
        source.priority = priority;
        source.panStereo = 0f;
        source.pitch = 1f;
        source.volume = 1f;
    }

    private void PlaySfxSamplerPlacementPreview(MusicFileData song,
        MusicFileData effect, float normalized)
    {
        EnsureMusicFileClip(song);
        EnsureMusicFileClip(effect);
        if (song?.clip == null || effect?.clip == null) return;

        var songSource = EnsureSfxSamplerPreviewSource();
        var wasPlaying = SfxSamplerPreviewing(song);
        var insertionTime = Mathf.Clamp01(normalized) * song.clip.length;
        var resumeTime = wasPlaying
            ? Mathf.Clamp(songSource.time, 0f, song.clip.length)
            : Mathf.Max(0f, insertionTime - .04f);
        var preview = BuildSfxSamplerResult(song, sfxSamplerPlacements);
        if (preview?.clip != null)
        {
            if (beatSource != null) beatSource.Stop();
            if (vocalSource != null) vocalSource.Stop();
            var previousArrangement = sfxSamplerArrangementPreviewClip;
            songSource.Stop();
            sfxSamplerArrangementPreviewClip = preview.clip;
            songSource.clip = sfxSamplerArrangementPreviewClip;
            songSource.volume = SfxSamplerLiveBeatGain;
            songSource.pitch = 1f;
            songSource.time = Mathf.Min(
                resumeTime,
                Mathf.Max(0f, songSource.clip.length - .001f));
            sfxSamplerPreviewFileId = song.id;
            sfxSamplerPausedFileId = "";
            songSource.Play();
            if (previousArrangement != null &&
                previousArrangement != sfxSamplerArrangementPreviewClip)
                DestroyTransientAlchemyClip(previousArrangement);

            // If Preview was already running, audition the newly selected SFX
            // immediately as feedback. The rebuilt arrangement clip also owns
            // the timeline event, so it will play again when the transport
            // reaches the marker (including after seeking).
            if (wasPlaying && Mathf.Abs(insertionTime - resumeTime) > .08f)
            {
                var effectSource =
                    EnsureSfxSamplerPlacementPreviewSource();
                effectSource.Stop();
                effectSource.clip = effect.clip;
                effectSource.time = 0f;
                effectSource.Play();
            }
            status = SettingsText(
                $"实时试听 · {SfxSamplerFriendlyName(effect)} + BEAT",
                $"LIVE PREVIEW · {SfxSamplerFriendlyName(effect)} + BEAT");
            return;
        }

        // Rendering should normally succeed. Keep a direct audible fallback
        // so a problematic clip never makes an insertion feel unresponsive.
        songSource.Stop();
        songSource.clip = song.clip;
        songSource.volume = SfxSamplerLiveBeatGain;
        songSource.pitch = 1f;
        songSource.time = Mathf.Min(insertionTime,
            Mathf.Max(0f, song.clip.length - .001f));
        sfxSamplerPreviewFileId = song.id;
        sfxSamplerPausedFileId = "";
        var fallbackEffectSource = EnsureSfxSamplerPlacementPreviewSource();
        fallbackEffectSource.Stop();
        fallbackEffectSource.clip = effect.clip;
        fallbackEffectSource.time = 0f;
        var fallbackStartAt = AudioSettings.dspTime + .02d;
        songSource.PlayScheduled(fallbackStartAt);
        fallbackEffectSource.PlayScheduled(fallbackStartAt);
        status = SettingsText(
            $"实时试听 · {SfxSamplerFriendlyName(effect)} + BEAT",
            $"LIVE PREVIEW · {SfxSamplerFriendlyName(effect)} + BEAT");
    }

    private bool SfxSamplerPreviewing(MusicFileData file)
    {
        return file != null && sfxSamplerPreviewSource != null &&
               sfxSamplerPreviewSource.isPlaying &&
               sfxSamplerPreviewFileId == file.id;
    }

    private bool SfxSamplerPreviewPaused(MusicFileData file)
    {
        return file != null && sfxSamplerPreviewSource != null &&
               !sfxSamplerPreviewSource.isPlaying &&
               sfxSamplerPreviewSource.clip != null &&
               sfxSamplerPreviewFileId == file.id &&
               sfxSamplerPausedFileId == file.id;
    }

    private void ToggleSfxSamplerPreview(MusicFileData file,
        bool restart = false)
    {
        EnsureMusicFileClip(file);
        if (file?.clip == null) return;
        var source = EnsureSfxSamplerPreviewSource();
        if (!restart && source.isPlaying &&
            sfxSamplerPreviewFileId == file.id)
        {
            source.Pause();
            sfxSamplerPausedFileId = file.id;
            status = SettingsText($"已暂停 · {file.displayName}",
                $"PAUSED · {file.displayName}");
            return;
        }
        if (!restart && SfxSamplerPreviewPaused(file))
        {
            source.UnPause();
            sfxSamplerPausedFileId = "";
            status = SettingsText($"继续播放 · {file.displayName}",
                $"RESUMED · {file.displayName}");
            return;
        }
        StopSfxSamplerPreview();
        var previewClip = file.clip;
        var arrangementPointCount = 0;
        if ((file.type == MusicFileType.FullMix ||
             file.type == MusicFileType.Beat) &&
            sfxSamplerPlacements.Count > 0)
        {
            var preview = BuildSfxSamplerResult(file,
                sfxSamplerPlacements);
            if (preview?.clip == null)
            {
                status = SettingsText(
                    "预览失败 · 请确认歌曲和所选音效可以播放",
                    "PREVIEW FAILED · CHECK THAT THE SONG AND SELECTED SFX CAN PLAY");
                return;
            }
            sfxSamplerArrangementPreviewClip = preview.clip;
            previewClip = sfxSamplerArrangementPreviewClip;
            arrangementPointCount = preview.sfxPlacements?.Count ?? 0;
        }
        if (beatSource != null) beatSource.Stop();
        if (vocalSource != null) vocalSource.Stop();
        source.clip = previewClip;
        source.volume = file.type == MusicFileType.SFX ? .82f : .92f;
        source.pitch = 1f;
        source.time = 0f;
        sfxSamplerPreviewFileId = file.id;
        sfxSamplerPausedFileId = "";
        source.Play();
        if (arrangementPointCount > 0)
            status = SettingsText(
                $"正在预览歌曲与 {arrangementPointCount} 个音效点 · 尚未保存",
                $"PREVIEWING SONG WITH {arrangementPointCount} SFX POINTS · NOT SAVED");
    }

    private void StopSfxSamplerPreview()
    {
        sfxSamplerSeekDragging = false;
        if (sfxSamplerPreviewSource != null)
        {
            sfxSamplerPreviewSource.Stop();
            sfxSamplerPreviewSource.clip = null;
        }
        for (var index = 0;
             index < sfxSamplerPlacementPreviewVoices.Count; index++)
        {
            var voice = sfxSamplerPlacementPreviewVoices[index];
            if (voice == null) continue;
            voice.Stop();
            voice.clip = null;
        }
        if (sfxSamplerArrangementPreviewClip != null)
        {
            DestroyTransientAlchemyClip(sfxSamplerArrangementPreviewClip);
            sfxSamplerArrangementPreviewClip = null;
        }
        sfxSamplerPreviewFileId = "";
        sfxSamplerPausedFileId = "";
    }

#if UNITY_EDITOR
    [UnityEditor.MenuItem("Show Me The Rap/Debug/Open SFX Sampler")]
    private static void OpenSfxSamplerDebugPreview()
    {
        if (!Application.isPlaying) return;
        var demos = FindObjectsByType<ShowMeTheRapDemo>(
            FindObjectsInactive.Include, FindObjectsSortMode.None);
        if (demos == null || demos.Length == 0) return;
        for (var index = 0; index < demos.Length; index++)
        {
            var demo = demos[index];
            if (demo == null || !demo.gameObject.activeInHierarchy) continue;
            demo.enabled = true;
            demo.titleScreenOpen = false;
            demo.showingPrologue = false;
            demo.stage = Stage.Brief;
            demo.internetStudioActive = false;
            demo.sfxSamplerUnlocked = true;
            demo.OpenSfxSamplerDesktop();
        }
    }
#endif
}
