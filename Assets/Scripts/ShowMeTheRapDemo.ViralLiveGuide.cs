using UnityEngine;

public sealed partial class ShowMeTheRapDemo
{
    private enum ViralLiveGuideStep { None, Chat, Cards, Timing }
    private ViralLiveGuideStep viralLiveGuideStep;
    private bool viralLiveGuidePointerCaptured;
    private bool viralLiveGuideSeen;

    private bool ViralLiveGuideActive() =>
        viralChallengePhase == ViralChallengePhase.Live &&
        viralLiveGuideStep != ViralLiveGuideStep.None;

    private void ResetViralLiveGuide()
    {
        viralLiveGuideStep = ViralLiveGuideStep.None;
        viralLiveGuidePointerCaptured = false;
    }

    private void BeginViralLiveGuide()
    {
        ResetViralLiveGuide();
        viralLiveGuideSeen = true;
        viralLiveGuideStep = ViralLiveGuideStep.Chat;
        SaveCareerProgress();
        // Use the real mixed chat and response cards as a preview, with no
        // active scoring node. Discard these messages when the song starts.
        for (var i = 0; i < 5; i++) SpawnViralPreMomentChat();
        foreach (var comment in viralLiveComments)
            comment.bornAt = Time.unscaledTime - .5f;
    }

    private void AdvanceViralLiveGuide()
    {
        if (!ViralLiveGuideActive()) return;
        if (viralLiveGuideStep == ViralLiveGuideStep.Chat)
            viralLiveGuideStep = ViralLiveGuideStep.Cards;
        else if (viralLiveGuideStep == ViralLiveGuideStep.Cards)
            viralLiveGuideStep = ViralLiveGuideStep.Timing;
        else
        {
            // Start a fresh clock only after the final acknowledgement.
            StartViralLiveSession();
        }
    }

    private void StartViralLiveSession()
    {
        ResetViralLiveGuide();
        viralGameplayState = ViralGameplayState.Playing;
        viralSongTime = 0f;
        viralLastRenderedSongTime = 0f;
        viralRenderedSongTimeValid = false;
        viralLiveStartedAt = Time.unscaledTime;
        viralAudioDspStartedAt = -1d;
        viralActionStartedAt = Time.unscaledTime;
        viralRhythmCycleStartedAt = Time.unscaledTime;
        viralNextAutoPerformanceAt = Time.unscaledTime + 1.2f;
        viralNextAudienceMoodDriftAt = Time.unscaledTime + 2.4f;
        viralNextOrganicCommentAt = Time.unscaledTime + .55f;
        viralLiveComments.Clear();
        viralChatCandidates.Clear();
        viralCommentSequence = 0;
        viralLastCommentText = "";
        viralMomentPreferredCard = -1;
        viralMomentNegativeHypeCard = -1;
        viralPreMomentClueStreak = viralPreMomentAmbientStreak = 0;
        viralMomentRareClueUsed = false;
        SpawnViralTaggedComment(ViralCommentTag.Normal, .05f);
        SpawnViralTaggedComment(ViralCommentTag.Normal, .34f);
        StartViralChallengeAudio();
        EnsureViralTimingFeedbackAudio();
    }

    private bool HandleViralLiveGuideInput(Event input)
    {
        if (input == null) return false;
        var active = ViralLiveGuideActive();
        if (!active && !viralLiveGuidePointerCaptured) return false;
        if (input.type == EventType.MouseDown)
        {
            if (active && !viralLiveGuidePointerCaptured && input.button == 0)
                AdvanceViralLiveGuide();
            viralLiveGuidePointerCaptured = true;
        }
        else if (input.type == EventType.MouseUp)
            viralLiveGuidePointerCaptured = false;
        else if (input.type != EventType.MouseDrag &&
                 input.type != EventType.ScrollWheel &&
                 input.type != EventType.ContextClick &&
                 input.type != EventType.KeyDown && input.type != EventType.KeyUp)
            return false;
        // Consume the entire final click too, including its mouse-up, so it
        // never also selects a response or registers a timing judgement.
        input.Use();
        return true;
    }

    private static Rect ViralLiveRhythmPanelRect() => new Rect(8f, 446f, 1164f, 306f);

    private static Rect ViralLiveChatFeedRect(Rect room) =>
        new Rect(room.xMax - Mathf.Min(306f, room.width * .34f), room.y + 60f,
            Mathf.Min(292f, room.width * .34f),
            Mathf.Min(286f, room.height - 108f));

    private Rect ViralLiveGuideTargetRect(Rect room, Rect rhythmPanel)
    {
        if (viralLiveGuideStep == ViralLiveGuideStep.Chat)
            return ViralLiveChatFeedRect(room);
        if (viralLiveGuideStep == ViralLiveGuideStep.Cards)
        {
            var cards = ViralMomentInteractionPanelRect(rhythmPanel);
            return new Rect(cards.x, cards.y + 25f, cards.width, cards.height - 25f);
        }
        return ViralTimingRailRect(rhythmPanel);
    }

    private void DrawViralLiveGuide(Rect room, Rect rhythmPanel)
    {
        if (!ViralLiveGuideActive()) return;
        var oldColor = GUI.color;
        var target = ViralLiveGuideTargetRect(room, rhythmPanel);
        var focus = new Rect(target.x - 4f, target.y - 4f,
            target.width + 8f, target.height + 8f);
        GUI.color = new Color(0f, 0f, 0f, .64f);
        GUI.DrawTexture(new Rect(0f, 0f, 1180f, focus.y), whiteTexture);
        GUI.DrawTexture(new Rect(0f, focus.yMax, 1180f, 760f - focus.yMax), whiteTexture);
        GUI.DrawTexture(new Rect(0f, focus.y, focus.x, focus.height), whiteTexture);
        GUI.DrawTexture(new Rect(focus.xMax, focus.y, 1180f - focus.xMax, focus.height), whiteTexture);
        var pulse = .75f + .25f * Mathf.Sin(Time.unscaledTime * 4f);
        GUI.color = new Color(acid.r, acid.g, acid.b, pulse);
        GUI.DrawTexture(new Rect(focus.x, focus.y, focus.width, 2f), whiteTexture);
        GUI.DrawTexture(new Rect(focus.x, focus.yMax - 2f, focus.width, 2f), whiteTexture);
        GUI.DrawTexture(new Rect(focus.x, focus.y, 2f, focus.height), whiteTexture);
        GUI.DrawTexture(new Rect(focus.xMax - 2f, focus.y, 2f, focus.height), whiteTexture);

        var chatStep = viralLiveGuideStep == ViralLiveGuideStep.Chat;
        var timingStep = viralLiveGuideStep == ViralLiveGuideStep.Timing;
        var panel = chatStep ? new Rect(420f, 220f, 500f, 126f)
            : new Rect(420f, 300f, 500f, 126f);
        Vector2 tip;
        Vector2 tail;
        if (chatStep)
        {
            tip = new Vector2(focus.xMax + 9f, focus.center.y);
            tail = new Vector2(panel.x - 12f, focus.center.y);
        }
        else if (timingStep)
        {
            tip = new Vector2(ViralTimelineJudgeX(target), focus.y - 9f);
            tail = new Vector2(panel.x - 12f, panel.center.y);
            // A static example at the judgement line; this is not a scored node.
            GUI.color = beatRose;
            GUI.DrawTexture(new Rect(tip.x - 3f, target.y, 6f, target.height), whiteTexture);
            var marker = new GUIStyle(phoneNavStyle)
            {
                fontSize = 12, alignment = TextAnchor.MiddleCenter,
                normal = { textColor = beatRose }
            };
            ClearViralCardStyleBackgrounds(marker);
            GUI.color = Color.white;
            GUI.Label(new Rect(tip.x + 12f, target.y + 7f, 200f, 22f),
                SettingsText("节奏点到线时点击", "CLICK WHEN THE BEAT HITS"), marker);
        }
        else
        {
            tip = new Vector2(focus.center.x, focus.y - 9f);
            tail = new Vector2(focus.center.x, panel.yMax + 12f);
        }
        DrawViralLiveGuideArrow(tail, tip, pulse);
        DrawViralRoundedPanel(panel, new Color(.025f, .020f, .038f, .99f), acid);
        var label = new GUIStyle(subtitleStyle)
        {
            fontSize = 19, alignment = TextAnchor.MiddleLeft,
            fontStyle = FontStyle.Bold, wordWrap = false,
            normal = { textColor = Color.white }
        };
        ClearViralCardStyleBackgrounds(label);
        GUI.color = Color.white;
        var heading = new GUIStyle(label) { fontSize = 11, normal = { textColor = acid } };
        GUI.Label(new Rect(panel.x + 20f, panel.y + 12f, panel.width - 40f, 20f),
            SettingsText("开播前引导", "BEFORE YOU GO LIVE") + "  ·  " +
            (int)viralLiveGuideStep + "/3", heading);
        var copy = chatStep ? SettingsText("通过弹幕观察观众期待", "READ CHAT TO SEE WHAT VIEWERS WANT")
            : timingStep ? SettingsText("在节奏点来临时点击", "CLICK WHEN THE BEAT ARRIVES")
            : SettingsText("选出最适合的反应", "CHOOSE THE BEST RESPONSE");
        while (label.fontSize > 12 && label.CalcSize(new GUIContent(copy)).x > panel.width - 40f)
            label.fontSize--;
        GUI.Label(new Rect(panel.x + 20f, panel.y + 39f, panel.width - 40f, 32f), copy, label);
        var footer = new GUIStyle(heading) { fontSize = 12 };
        GUI.Label(new Rect(panel.x + 20f, panel.y + 85f, panel.width - 40f, 24f),
            timingStep ? SettingsText("点击任意位置，正式开始直播", "CLICK ANYWHERE TO GO LIVE")
                : SettingsText("点击任意位置继续", "CLICK ANYWHERE TO CONTINUE"), footer);
        GUI.color = oldColor;
    }

    private void DrawViralLiveGuideArrow(Vector2 tail, Vector2 tip, float pulse)
    {
        var direction = (tip - tail).normalized;
        tip -= direction * (1f - pulse) * 8f;
        var oldMatrix = GUI.matrix;
        var pivot = new Vector3(tail.x, tail.y, 0f);
        GUI.matrix = oldMatrix * Matrix4x4.TRS(pivot,
            Quaternion.Euler(0f, 0f, Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg),
            Vector3.one) * Matrix4x4.Translate(-pivot);
        GUI.color = acid;
        var length = Vector2.Distance(tail, tip);
        GUI.DrawTexture(new Rect(tail.x, tail.y - 3f, length - 12f, 6f), whiteTexture);
        for (var row = 0; row < 8; row++)
            GUI.DrawTexture(new Rect(tail.x + length - 16f + row * 2f,
                tail.y - 16f + row * 2f, 2f, 32f - row * 4f), whiteTexture);
        GUI.matrix = oldMatrix;
        GUI.color = Color.white;
    }
}
