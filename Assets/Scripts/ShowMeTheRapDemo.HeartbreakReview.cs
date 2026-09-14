using System.Collections.Generic;
using UnityEngine;

public sealed partial class ShowMeTheRapDemo
{
    private int heartbreakReviewTier = -1;
    private int heartbreakReviewChoice = -1;
    private int heartbreakReviewOpeningRevealCount;
    private int heartbreakReviewResponseRevealCount;
    private bool heartbreakReviewRewardClaimed;
    private int heartbreakReviewRewardPaid;
    private float heartbreakReviewNextRevealAt;
    private int heartbreakSubmittedScore = -1;
    private float heartbreakSubmittedRelevance = -1f;
    private float heartbreakSubmittedDarkness = -1f;
    private float heartbreakSubmittedEnergy = -1f;
    private float heartbreakSubmittedChaos = -1f;
    private float heartbreakSubmittedWeirdness = -1f;
    private bool heartbreakSubmittedHasMoodEvidence;
    private bool heartbreakSubmittedVoiceFxApplied;
    private float heartbreakSubmittedVoiceTexture = -1f;
    private float heartbreakSubmittedVoiceClarity = -1f;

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

        heartbreakSubmittedScore = rating;
        heartbreakSubmittedRelevance = releaseTaskRelevanceScore;
        heartbreakSubmittedDarkness = darknessCount > 0
            ? darknessTotal / darknessCount : 0f;
        heartbreakSubmittedEnergy = energyCount > 0
            ? energyTotal / energyCount : 0f;
        heartbreakSubmittedChaos = chaos;
        heartbreakSubmittedWeirdness = weirdness;
        heartbreakSubmittedHasMoodEvidence = darknessCount > 0;
        heartbreakSubmittedVoiceFxApplied =
            HeartbreakVoiceFxApplied(moodFiles);
        heartbreakSubmittedVoiceTexture =
            HeartbreakVoiceFxTexture(moodFiles) * 100f;
        heartbreakSubmittedVoiceClarity =
            HeartbreakVoiceFxClarity(moodFiles);
        var signals = new HeartbreakReviewSignals(
            heartbreakSubmittedScore,
            heartbreakSubmittedRelevance,
            heartbreakSubmittedDarkness,
            heartbreakSubmittedEnergy,
            heartbreakSubmittedChaos,
            heartbreakSubmittedWeirdness,
            heartbreakSubmittedHasMoodEvidence,
            heartbreakSubmittedVoiceFxApplied,
            heartbreakSubmittedVoiceTexture,
            heartbreakSubmittedVoiceClarity);
        heartbreakReviewTier = (int)HeartbreakReviewPolicy.Evaluate(signals);
        heartbreakReviewChoice = -1;
        heartbreakReviewOpeningRevealCount = 0;
        heartbreakReviewResponseRevealCount = 0;
        heartbreakReviewRewardClaimed = false;
        heartbreakReviewRewardPaid = 0;
        heartbreakReviewNextRevealAt = Time.unscaledTime + .72f;
        listenerContactNew = true;
    }

    private static bool HeartbreakVoiceFxApplied(
        List<MusicFileData> files)
    {
        if (files == null) return false;
        foreach (var file in files)
        {
            if (file?.tags == null) continue;
            foreach (var tag in file.tags)
                if (string.Equals(tag, "hyper-vocal",
                        System.StringComparison.OrdinalIgnoreCase))
                    return true;
        }
        return false;
    }

    private static float HeartbreakVoiceFxTexture(List<MusicFileData> files)
    {
        if (files == null) return 0f;
        var texture = 0f;
        foreach (var file in files)
        {
            if (file?.voiceFx != null && file.voiceFx.enabled)
                texture = Mathf.Max(texture,
                    Mathf.Clamp01(file.voiceFx.textureMacro));
            else if (file?.tags != null && file.tags.Exists(tag =>
                         string.Equals(tag, "hyper-vocal",
                             System.StringComparison.OrdinalIgnoreCase)))
                // Legacy masters recorded only the on/off tag. Treat them as
                // a moderate texture rather than rewriting their old verdict.
                texture = Mathf.Max(texture, .5f);
        }
        return texture;
    }

    private static float HeartbreakVoiceFxClarity(
        List<MusicFileData> files)
    {
        var texture = HeartbreakVoiceFxTexture(files);
        return HyperVocalEffect.EstimateVocalClarity(texture);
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

    private bool HeartbreakReviewComplete() =>
        HeartbreakReviewExists() && heartbreakReviewChoice >= 0 &&
        !HeartbreakReviewSequencePending();

    private int HeartbreakReviewReward() =>
        HeartbreakReviewPolicy.Reward(CurrentHeartbreakReviewTier());

    private void CompleteHeartbreakReviewReward()
    {
        if (!HeartbreakReviewComplete()) return;
        var reward = HeartbreakReviewReward();
        var unpaid = Mathf.Max(0, reward - heartbreakReviewRewardPaid);
        if (heartbreakReviewRewardClaimed && unpaid <= 0) return;

        cash += unpaid;
        heartbreakReviewRewardPaid = Mathf.Max(
            heartbreakReviewRewardPaid, reward);
        heartbreakReviewRewardClaimed = true;
        status = reward > 0
            ? SettingsText($"HEARTBREAK 任务奖励已到账 · ${reward}",
                $"HEARTBREAK JOB REWARD PAID · ${reward}")
            : SettingsText(
                $"HEARTBREAK 未通过 · {HeartbreakReviewTierLabel()} · 无任务奖励",
                $"HEARTBREAK FAILED · {HeartbreakReviewTierLabel()} · NO JOB REWARD");
        SaveCareerProgress();
    }

    private string HeartbreakReviewTierLabel()
    {
        switch (CurrentHeartbreakReviewTier())
        {
            case HeartbreakReviewTier.Heartbroken:
                return SettingsText("精准命中", "PERFECT HIT");
            case HeartbreakReviewTier.Okay:
                return SettingsText("普通完成", "STANDARD");
            case HeartbreakReviewTier.TooHappy:
                return SettingsText("情绪太开心", "TOO HAPPY");
            default:
                return SettingsText("表达太怪", "TOO WEIRD");
        }
    }

    private string[] HeartbreakRequirementLines()
    {
        if (heartbreakSubmittedScore < 0)
            return new[]
            {
                "✓ " + SettingsText("作品已完成并发布",
                    "TRACK COMPLETED AND RELEASED"),
                "• " + SettingsText("历史任务没有保存逐项判定数据",
                    "DETAILED CHECKS UNAVAILABLE FOR THIS OLD RESULT"),
                (HeartbreakReviewReward() > 0 ? "✓ " : "× ") +
                SettingsText($"任务评价 · {HeartbreakReviewTierLabel()}",
                    $"VERDICT · {HeartbreakReviewTierLabel()}")
            };

        var moodMet = !heartbreakSubmittedHasMoodEvidence ||
                      !(heartbreakSubmittedDarkness <= 45f &&
                        heartbreakSubmittedEnergy >= 55f);
        var readable = heartbreakSubmittedWeirdness < 68f &&
                       heartbreakSubmittedChaos < 75f &&
                       heartbreakSubmittedVoiceTexture <= 85f &&
                       heartbreakSubmittedVoiceClarity >= .55f;
        var perfect = CurrentHeartbreakReviewTier() ==
                      HeartbreakReviewTier.Heartbroken;
        return new[]
        {
            "✓ " + SettingsText("作品已完成并发布",
                "TRACK COMPLETED AND RELEASED"),
            (heartbreakSubmittedVoiceFxApplied ? "✓ " : "× ") +
            SettingsText(heartbreakSubmittedVoiceFxApplied
                    ? $"人声失真已应用 · 纹理 {heartbreakSubmittedVoiceTexture:0}"
                    : "人声失真未应用",
                heartbreakSubmittedVoiceFxApplied
                    ? $"VOCAL DISTORTION APPLIED · TEXTURE {heartbreakSubmittedVoiceTexture:0}"
                    : "VOCAL DISTORTION NOT APPLIED"),
            (moodMet ? "✓ " : "× ") + SettingsText(
                $"失恋情绪 · 暗度 {heartbreakSubmittedDarkness:0} / 能量 {heartbreakSubmittedEnergy:0}" +
                (moodMet ? "" : " · 过于开心"),
                $"HEARTBREAK MOOD · DARK {heartbreakSubmittedDarkness:0} / ENERGY {heartbreakSubmittedEnergy:0}" +
                (moodMet ? "" : " · TOO HAPPY")),
            (readable ? "✓ " : "× ") + SettingsText(
                $"表达可辨 · 混乱 {heartbreakSubmittedChaos:0} / 怪异 {heartbreakSubmittedWeirdness:0}",
                $"READABLE · CHAOS {heartbreakSubmittedChaos:0} / WEIRD {heartbreakSubmittedWeirdness:0}"),
            (perfect ? "✓ " : "× ") + SettingsText(
                $"精准奖励 · 综合分 {heartbreakSubmittedScore}/100 · 需 80 · 关联需 72",
                $"PERFECT REWARD · FINAL SCORE {heartbreakSubmittedScore}/100 · NEED 80 · RELEVANCE 72")
        };
    }

    private void DrawHeartbreakMissionResultCard(Rect card)
    {
        var reward = HeartbreakReviewReward();
        DrawPhoneInsetPanel(card, new Color(.040f, .032f, .052f),
            false, false);
        GUI.color = reward > 0 ? acid : warning;
        GUI.DrawTexture(new Rect(card.x + 4f, card.y + 4f, 3f,
            card.height - 8f), whiteTexture);
        var titleStyle = new GUIStyle(phoneContactNameStyle)
        {
            alignment = TextAnchor.MiddleLeft,
            fontSize = 12,
            fontStyle = FontStyle.Bold,
            clipping = TextClipping.Clip
        };
        GUI.color = beatIce;
        GUI.Label(new Rect(card.x + 16f, card.y + 8f,
                card.width - 32f, 22f),
            SettingsText($"任务结算 // {HeartbreakReviewTierLabel()}",
                $"JOB RESULT // {HeartbreakReviewTierLabel()}"), titleStyle);
        GUI.color = reward > 0 ? acid : new Color(.75f, .73f, .80f);
        GUI.Label(new Rect(card.x + 16f, card.y + 32f,
                120f, 25f),
            reward > 0
                ? $"${reward}"
                : SettingsText("无奖励", "NO REWARD"),
            titleStyle);
        GUI.color = beatLavender;
        GUI.Label(new Rect(card.x + 138f, card.y + 33f,
                card.width - 154f, 22f),
            reward > 0
                ? SettingsText("任务奖励已到账", "JOB REWARD PAID")
                : HeartbreakReviewTierLabel(), phoneNavStyle);
        GUI.color = new Color(.26f, .18f, .31f);
        GUI.DrawTexture(new Rect(card.x + 14f, card.y + 58f,
            card.width - 28f, 1f), whiteTexture);
        DrawMissionResultRequirementLines(card,
            HeartbreakRequirementLines());
    }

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
