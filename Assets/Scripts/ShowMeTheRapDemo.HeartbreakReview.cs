using System.Collections.Generic;
using UnityEngine;

public sealed partial class ShowMeTheRapDemo
{
    private int heartbreakReviewTier = -1;
    private int heartbreakReviewChoice = -1;
    private int heartbreakReviewOpeningRevealCount;
    private int heartbreakReviewResponseRevealCount;
    private float heartbreakReviewNextRevealAt;

    private bool HeartbreakReviewExists() => heartbreakReviewTier >= 0;

    private HeartbreakReviewTier CurrentHeartbreakReviewTier() =>
        (HeartbreakReviewTier)Mathf.Clamp(heartbreakReviewTier, 0, 3);

    private void PrepareHeartbreakReview(MusicFileData master)
    {
        var moodFiles = new List<MusicFileData>();
        if (master != null) moodFiles.Add(master);
        if (master?.sourceFileIds != null)
        {
            foreach (var sourceId in master.sourceFileIds)
            {
                var source = FindMusicFile(sourceId);
                if (source != null && !moodFiles.Contains(source))
                    moodFiles.Add(source);
            }
        }

        var darknessTotal = 0f;
        var darknessCount = 0;
        var energyTotal = 0f;
        var energyCount = 0;
        var chaos = 0f;
        var weirdness = 0f;
        foreach (var file in moodFiles)
        {
            if (file.darkness > 0f && !float.IsNaN(file.darkness) &&
                !float.IsInfinity(file.darkness))
            {
                darknessTotal += Mathf.Clamp(file.darkness, 0f, 100f);
                darknessCount++;
            }
            if (file.energy > 0f && !float.IsNaN(file.energy) &&
                !float.IsInfinity(file.energy))
            {
                energyTotal += Mathf.Clamp(file.energy, 0f, 100f);
                energyCount++;
            }
            if (!float.IsNaN(file.chaos) && !float.IsInfinity(file.chaos))
                chaos = Mathf.Max(chaos,
                    Mathf.Clamp(file.chaos, 0f, 100f));
            if (!float.IsNaN(file.weirdness) &&
                !float.IsInfinity(file.weirdness))
                weirdness = Mathf.Max(weirdness,
                    Mathf.Clamp(file.weirdness, 0f, 100f));
        }

        var signals = new HeartbreakReviewSignals(
            rating,
            releaseTaskRelevanceScore,
            darknessCount > 0 ? darknessTotal / darknessCount : 0f,
            energyCount > 0 ? energyTotal / energyCount : 0f,
            chaos,
            weirdness,
            darknessCount > 0);
        heartbreakReviewTier = (int)HeartbreakReviewPolicy.Evaluate(signals);
        heartbreakReviewChoice = -1;
        heartbreakReviewOpeningRevealCount = 0;
        heartbreakReviewResponseRevealCount = 0;
        heartbreakReviewNextRevealAt = Time.unscaledTime + .72f;
        listenerContactNew = true;
    }

    private void AppendHeartbreakReviewConversation(
        List<DjMikeChatLine> conversation)
    {
        if (!HeartbreakReviewExists()) return;
        var tier = CurrentHeartbreakReviewTier();
        var opening = HeartbreakReviewDialogue.Opening(tier);
        for (var index = 0;
             index < Mathf.Min(heartbreakReviewOpeningRevealCount,
                 opening.Length); index++)
            AddHeartbreakReviewLine(conversation, opening[index], index == 0);

        if (heartbreakReviewChoice < 0) return;
        AddHeartbreakReviewLine(conversation,
            HeartbreakReviewDialogue.Options(tier)[heartbreakReviewChoice],
            false);
        var response = HeartbreakReviewDialogue.Response(tier,
            heartbreakReviewChoice);
        for (var index = 0;
             index < Mathf.Min(heartbreakReviewResponseRevealCount,
                 response.Length); index++)
            AddHeartbreakReviewLine(conversation, response[index], false);
    }

    private void AddHeartbreakReviewLine(List<DjMikeChatLine> conversation,
        HeartbreakReviewLine line, bool startsNewConversation)
    {
        conversation.Add(new DjMikeChatLine
        {
            mine = line.mine,
            text = SettingsText(line.chinese, line.english),
            startsNewConversation = startsNewConversation
        });
    }

    private DjMikeReplyOption[] HeartbreakReviewReplyOptions()
    {
        var source = HeartbreakReviewDialogue.Options(
            CurrentHeartbreakReviewTier());
        return new[]
        {
            DjMikeReply(ProtagonistReplyTone.Deadpan,
                source[0].chinese, source[0].english),
            DjMikeReply(ProtagonistReplyTone.Savage,
                source[1].chinese, source[1].english),
            DjMikeReply(ProtagonistReplyTone.Weird,
                source[2].chinese, source[2].english)
        };
    }

    private bool HeartbreakReviewSequencePending()
    {
        if (!HeartbreakReviewExists()) return false;
        var tier = CurrentHeartbreakReviewTier();
        if (heartbreakReviewOpeningRevealCount <
            HeartbreakReviewDialogue.Opening(tier).Length) return true;
        if (heartbreakReviewChoice < 0) return false;
        return heartbreakReviewResponseRevealCount <
            HeartbreakReviewDialogue.Response(tier,
                heartbreakReviewChoice).Length;
    }

    private bool HeartbreakReviewOptionsVisible() =>
        HeartbreakReviewExists() &&
        heartbreakReviewOpeningRevealCount >=
        HeartbreakReviewDialogue.Opening(
            CurrentHeartbreakReviewTier()).Length &&
        heartbreakReviewChoice < 0;

    private void SelectHeartbreakReviewReply(int option,
        ProtagonistReplyTone tone)
    {
        if (!HeartbreakReviewOptionsVisible() || option < 0 || option > 2)
            return;
        PlayDialogueChoiceConfirm();
        heartbreakReviewChoice = option;
        heartbreakReviewResponseRevealCount = 0;
        heartbreakReviewNextRevealAt = Time.unscaledTime + .62f;
        if (tone == ProtagonistReplyTone.Deadpan) protagonistDeadpan++;
        else if (tone == ProtagonistReplyTone.Weird) protagonistWeird++;
        else protagonistSavage++;
        phoneScroll = new Vector2(0f, 99999f);
        status = SettingsText("@凌晨两点在线正在输入……",
            "@OnlineAt2AM IS TYPING...");
        SaveCareerProgress();
    }

    private void UpdateHeartbreakReviewReveal()
    {
        if (Event.current != null && Event.current.type != EventType.Layout)
            return;
        if (!HeartbreakReviewSequencePending() ||
            Time.unscaledTime < heartbreakReviewNextRevealAt) return;
        var tier = CurrentHeartbreakReviewTier();
        if (heartbreakReviewOpeningRevealCount <
            HeartbreakReviewDialogue.Opening(tier).Length)
            heartbreakReviewOpeningRevealCount++;
        else
            heartbreakReviewResponseRevealCount++;
        var response = heartbreakReviewChoice >= 0
            ? HeartbreakReviewDialogue.Response(tier, heartbreakReviewChoice)
            : System.Array.Empty<HeartbreakReviewLine>();
        var nextDelay = heartbreakReviewChoice >= 0 &&
                        heartbreakReviewResponseRevealCount < response.Length
            ? response[heartbreakReviewResponseRevealCount].delay : .78f;
        heartbreakReviewNextRevealAt = Time.unscaledTime + nextDelay;
        phoneScroll = new Vector2(0f, 99999f);
        PlayReleaseSfx(releaseTickClip,
            .94f + heartbreakReviewResponseRevealCount * .018f, .30f);
        if (HeartbreakReviewSequencePending()) return;
        status = heartbreakReviewChoice < 0
            ? SettingsText("@凌晨两点在线等你回答。",
                "@OnlineAt2AM IS WAITING.")
            : SettingsText("HEARTBREAK 听后反馈已保存",
                "HEARTBREAK FEEDBACK SAVED");
        SaveCareerProgress();
    }
}
