using System;
using UnityEngine;

public sealed partial class ShowMeTheRapDemo
{
    private const float LiveMusicPreviewSeconds = 7f;
    private CurrentLiveAudienceProfile currentLiveAudienceProfile =
        new CurrentLiveAudienceProfile();
    private int liveMusicPreviewSong = int.MinValue;
    private int liveMusicPreviewStartedSong = int.MinValue;
    private int liveMusicPreviewCompletedSong = int.MinValue;

    private void ResetLiveMusicPreview()
    {
        currentLiveAudienceProfile = new CurrentLiveAudienceProfile();
        liveMusicPreviewSong = int.MinValue;
        liveMusicPreviewStartedSong = int.MinValue;
        liveMusicPreviewCompletedSong = int.MinValue;
    }

    private void MarkLiveMusicPreviewStarted(int song)
    {
        liveMusicPreviewStartedSong = song;
        liveMusicPreviewCompletedSong = int.MinValue;
    }

    private void UpdateLiveMusicPreviewCompletion()
    {
        if (liveMusicPreviewStartedSong != viralSelectedSong ||
            liveMusicPreviewCompletedSong == viralSelectedSong ||
            archivedTaskPlaybackTask != viralSelectedSong ||
            Time.unscaledTime < archivedTaskPlaybackEndsAt) return;
        liveMusicPreviewCompletedSong = viralSelectedSong;
    }

    private bool LiveMusicPreviewCanStart()
    {
        // Previewing helps the player read the room, but it is optional. Once
        // a released track is selected the stream can begin immediately.
        return viralSelectedSong >= 0;
    }

    private void PrepareLiveMusicPreview(int song)
    {
        viralLiveComments.Clear();
        liveMusicPreviewSong = song;
        if (song < 0)
        {
            currentLiveAudienceProfile = new CurrentLiveAudienceProfile();
            return;
        }

        var tags = LiveMusicTagsForSong(song);
        var seed = LiveMusicStableSeed(ViralSongTitle(song), song);
        var count = 10 + Mathf.Abs(seed % 11);
        currentLiveAudienceProfile = SongReactionGenerator.Generate(tags,
            count, seed, UsesEnglishContent());
        var now = Time.unscaledTime;
        for (var i = 0; i < currentLiveAudienceProfile.previewChat.Count; i++)
        {
            var message = currentLiveAudienceProfile.previewChat[i];
            viralLiveComments.Add(new ViralLiveComment
            {
                author = message.author,
                text = SanitizeViralCommentText(message.text),
                tag = LiveMusicCommentTag(message),
                chatType = message.isNoise
                    ? ViralChatMessageType.Ambient
                    : ViralChatMessageType.Reaction,
                bornAt = now + message.delay,
                color = LiveMusicViewerColor(message.viewerType),
                influence = 0f
            });
        }
    }

    private CurrentLiveAudienceProfile EnsureCurrentLiveAudienceProfile()
    {
        if (viralSelectedSong >= 0 &&
            (currentLiveAudienceProfile == null ||
             liveMusicPreviewSong != viralSelectedSong))
            PrepareLiveMusicPreview(viralSelectedSong);
        return currentLiveAudienceProfile ?? new CurrentLiveAudienceProfile();
    }

    private SongTags LiveMusicTagsForSong(int song)
    {
        var released = FindPublishedSongForViralChallenge(song);
        if (released != null) return SongReactionGenerator.TagsFromSong(released);

        // Legacy chapter saves can have archived audio without the original
        // MusicFileData. These authored defaults preserve the old track's
        // identity until the next render rebuilds its full DNA snapshot.
        switch (song)
        {
            case ViralProducerFeatSongId:
                return T(28, 78, 48, 44, 38, 74, 66, 82);
            case 0:
                return T(42, 82, 46, 42, 32, 84, 58, 62);
            case 1:
                return T(38, 52, 28, 68, 22, 54, 34, 76);
            case 2:
                return T(34, 56, 82, 28, 84, 48, 91, 72);
            case 3:
                return T(88, 26, 52, 46, 38, 82, 62, 68);
            case 4:
                return T(24, 62, 44, 56, 42, 66, 58, 86);
            default:
                return T(52, 48, 62, 38, 48, 58, 68, 58);
        }
    }

    private static SongTags T(float sad, float aggressive, float weird,
        float mainstream, float meme, float dark, float experimental,
        float technical)
    {
        return new SongTags
        {
            sad = sad,
            aggressive = aggressive,
            weird = weird,
            mainstream = mainstream,
            meme = meme,
            dark = dark,
            experimental = experimental,
            technical = technical
        };
    }

    private static int LiveMusicStableSeed(string title, int song)
    {
        unchecked
        {
            var hash = 17 + song * 486187739;
            var text = title ?? "";
            for (var i = 0; i < text.Length; i++) hash = hash * 31 + text[i];
            return hash == int.MinValue ? 0 : hash;
        }
    }

    private static ViralCommentTag LiveMusicCommentTag(ChatMessage message)
    {
        if (message == null || message.isNoise) return ViralCommentTag.Normal;
        if (!message.positive) return ViralCommentTag.Troll;
        switch (message.viewerType)
        {
            case ViewerType.MemeViewer: return ViralCommentTag.Absurd;
            case ViewerType.EmoListener: return ViralCommentTag.Fan;
            case ViewerType.ProducerViewer: return ViralCommentTag.Good;
            case ViewerType.UndergroundListener: return ViralCommentTag.Hype;
            default: return ViralCommentTag.Normal;
        }
    }

    private static Color LiveMusicViewerColor(ViewerType type)
    {
        switch (type)
        {
            case ViewerType.UndergroundListener:
                return new Color(.63f, .47f, 1f);
            case ViewerType.EmoListener:
                return new Color(.40f, .78f, 1f);
            case ViewerType.MemeViewer:
                return new Color(1f, .50f, .72f);
            case ViewerType.ProducerViewer:
                return new Color(.45f, 1f, .68f);
            default:
                return new Color(.96f, .94f, .98f);
        }
    }

    private void ApplyLiveMusicAudienceMood(ref ViralAudienceMood mood)
    {
        var profile = EnsureCurrentLiveAudienceProfile();
        mood.funny += profile.WeightFor(ViewerType.MemeViewer) * .24f;
        mood.skill += profile.WeightFor(ViewerType.ProducerViewer) * .25f;
        mood.cute += profile.WeightFor(ViewerType.EmoListener) * .12f;
        mood.hype += profile.reaction.hype * .18f +
                     profile.WeightFor(ViewerType.UndergroundListener) * .10f;
        mood.interaction += profile.reaction.confusion * .16f;
    }

    private float LiveMusicAudienceGrowthMultiplier(bool breakout = false)
    {
        var profile = EnsureCurrentLiveAudienceProfile();
        return Mathf.Clamp(breakout
            ? profile.growthMultiplier * profile.breakoutMultiplier
            : profile.growthMultiplier, .55f, 2.4f);
    }

    private bool TrySpawnLiveMusicAudienceComment()
    {
        var profile = EnsureCurrentLiveAudienceProfile();
        if (profile.previewChat == null || profile.previewChat.Count == 0 ||
            UnityEngine.Random.value >= .26f) return false;
        var dominant = profile.DominantViewer();
        ChatMessage fallback = null;
        for (var attempt = 0; attempt < 12; attempt++)
        {
            var message = profile.previewChat[UnityEngine.Random.Range(0,
                profile.previewChat.Count)];
            if (message == null || message.isNoise) continue;
            fallback = message;
            if (message.viewerType == dominant &&
                !ViralCommentTextRecentlyUsed(message.text))
                break;
        }
        if (fallback == null) return false;
        SpawnLiveMusicAudienceMessage(fallback, 0f);
        return true;
    }

    private void SpawnLiveMusicAudienceMessage(ChatMessage message,
        float delay)
    {
        var text = SanitizeViralCommentText(message.text);
        viralLastCommentText = text;
        viralLiveComments.Add(new ViralLiveComment
        {
            author = message.author,
            text = text,
            tag = LiveMusicCommentTag(message),
            chatType = ViralChatMessageType.Ambient,
            bornAt = Time.unscaledTime + delay,
            color = LiveMusicViewerColor(message.viewerType)
        });
        CaptureViralChatCandidate(text, LiveMusicCommentTag(message),
            SettingsText("试听留下的观众", "PREVIEW AUDIENCE"), .70f);
        while (viralLiveComments.Count > 12) viralLiveComments.RemoveAt(0);
    }

    private void DrawLiveMusicPreviewStage(Rect panel)
    {
        DrawViralPanel(panel, new Color(.018f, .014f, .030f, .97f),
            new Color(.24f, .14f, .32f));
        var background = new Rect(panel.x + 8f, panel.y + 8f,
            panel.width - 16f, panel.height - 16f);
        // The preview keeps the original room untouched. Song controls remain
        // in the existing side columns; only audience messages cross the room.
        DrawViralRoom(background, false);
        GUI.color = Color.white;
        if (viralSelectedSong >= 0)
            DrawLiveMusicPreviewChat(new Rect(background.x + 4f,
                background.y + 18f, background.width - 8f,
                background.height - 36f));
    }

    private void DrawLiveMusicPreviewChat(Rect feed)
    {
        var now = Time.unscaledTime;
        const int laneCount = 8;
        var textStyle = new GUIStyle(subtitleStyle)
        {
            fontSize = 17,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleLeft,
            clipping = TextClipping.Clip,
            wordWrap = false,
            padding = new RectOffset(4, 4, 2, 2)
        };
        var shadowStyle = new GUIStyle(textStyle);
        shadowStyle.normal.textColor = new Color(0f, 0f, 0f, .92f);
        var laneHeight = Mathf.Max(42f, feed.height / laneCount);
        for (var i = 0; i < viralLiveComments.Count; i++)
        {
            var item = viralLiveComments[i];
            if (item.bornAt > now) continue;
            var age = now - item.bornAt;
            var travelSeconds = 7.4f + i % 4 * .55f;
            if (age > travelSeconds) continue;
            var copy = item.author + ":  " + item.text;
            var content = new GUIContent(copy);
            var width = Mathf.Clamp(textStyle.CalcSize(content).x + 14f,
                180f, feed.width * .92f);
            var progress = Mathf.Clamp01(age / travelSeconds);
            var x = Mathf.Lerp(feed.xMax + 12f,
                feed.x - width - 12f, progress);
            var lane = (i * 5 + i / laneCount) % laneCount;
            var y = feed.y + lane * laneHeight;
            var alpha = Mathf.Min(Mathf.Clamp01(age / .18f),
                Mathf.Clamp01((travelSeconds - age) / .28f));
            textStyle.normal.textColor = new Color(item.color.r,
                item.color.g, item.color.b, alpha);
            var row = new Rect(x, y, width, 34f);
            GUI.Label(new Rect(row.x + 2f, row.y + 2f,
                row.width, row.height), content, shadowStyle);
            GUI.Label(row, content, textStyle);
        }
        GUI.color = Color.white;
    }
}
