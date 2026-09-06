using System.Collections.Generic;
using UnityEngine;

public sealed partial class ShowMeTheRapDemo
{
    private const int DreamStyleReward = 300;
    private bool dreamReviewAvailable;
    private bool dreamReviewUnread;
    private bool dreamTrapRequirementMet;
    private int dreamReviewRevealCount;
    private bool dreamRewardClaimed;
    private int dreamRewardPaid;
    private float dreamReviewNextRevealAt;

    private bool DreamReviewExists() => dreamReviewAvailable;

    private void PrepareDreamReview(MusicFileData master)
    {
        MusicDNASystem.EnsureAssetDNA(master);
        dreamTrapRequirementMet = master?.musicDNA?.Get("trap") >= 60f;
        dreamReviewAvailable = true;
        dreamReviewUnread = true;
        dreamReviewRevealCount = 0;
        dreamRewardClaimed = false;
        dreamRewardPaid = 0;
        dreamReviewNextRevealAt = Time.unscaledTime + .72f;
        taskUnread = true;
        contactsUnread = true;
        phoneNotificationWasPending = false;
    }

    private List<DjMikeChatLine> DreamReviewLines()
    {
        var lines = new List<DjMikeChatLine>();
        AddDjMikeLine(lines, false, "听了。", "LISTENED.");
        AddDjMikeLine(lines, true, "怎么样？", "HOW IS IT?");
        if (dreamTrapRequirementMet)
        {
            AddDjMikeLine(lines, false, "这次像那么回事。",
                "THIS TIME, IT SOUNDS LIKE THE REAL THING.");
            AddDjMikeLine(lines, true, "评价这么高？", "THAT'S HIGH PRAISE.");
            AddDjMikeLine(lines, false, "别得寸进尺。", "DON'T PUSH IT.");
        }
        else
        {
            AddDjMikeLine(lines, false, "这次不像 Trap。",
                "THIS ONE DOESN'T SOUND LIKE TRAP.");
            AddDjMikeLine(lines, true, "差这么多？", "THAT FAR OFF?");
            AddDjMikeLine(lines, false, "看标签。下次别做成爵士。",
                "READ THE TAGS. DON'T MAKE JAZZ NEXT TIME.");
        }
        return lines;
    }

    private List<DjMikeChatLine> BuildBossDreamReviewConversation()
    {
        var result = BuildBossDreamConversation();
        var review = DreamReviewLines();
        var revealed = new List<DjMikeChatLine>();
        for (var index = 0;
             index < Mathf.Min(dreamReviewRevealCount, review.Count); index++)
            revealed.Add(review[index]);
        AppendPhoneConversation(result, revealed);
        return result;
    }

    private bool DreamReviewSequencePending() =>
        DreamReviewExists() &&
        dreamReviewRevealCount < DreamReviewLines().Count;

    private bool DreamReviewComplete() =>
        DreamReviewExists() && !DreamReviewSequencePending();

    private void UpdateDreamReviewReveal()
    {
        if (!DreamReviewSequencePending() ||
            Time.unscaledTime < dreamReviewNextRevealAt) return;
        dreamReviewRevealCount++;
        dreamReviewNextRevealAt = Time.unscaledTime + .78f;
        phoneScroll = new Vector2(0f, 99999f);
        PlayStillAliveIncomingMessageSfx();
        if (!DreamReviewSequencePending())
            status = dreamTrapRequirementMet
                ? SettingsText("DREAM 风格要求已完成。",
                    "DREAM STYLE REQUIREMENT COMPLETE.")
                : SettingsText("DREAM 风格要求未完成。",
                    "DREAM STYLE REQUIREMENT MISSED.");
        SaveCareerProgress();
    }

    private void CompleteDreamReward()
    {
        if (!DreamReviewComplete()) return;
        var reward = dreamTrapRequirementMet ? DreamStyleReward : 0;
        var unpaid = Mathf.Max(0, reward - dreamRewardPaid);
        if (dreamRewardClaimed && unpaid <= 0) return;
        cash += unpaid;
        dreamRewardPaid = Mathf.Max(dreamRewardPaid, reward);
        dreamRewardClaimed = true;
        dreamReviewUnread = false;
        taskUnread = AnyPhoneMessageUnread();
        contactsUnread = taskUnread;
        status = reward > 0
            ? SettingsText("DREAM 任务奖励已到账 · $300",
                "DREAM JOB REWARD PAID · $300")
            : SettingsText("DREAM 风格要求未完成 · 无任务奖励",
                "DREAM STYLE REQUIREMENT MISSED · NO JOB REWARD");
        SaveCareerProgress();
    }

    private void DrawBossDreamReview(Rect phone, float contentX,
        float contentWidth)
    {
        UpdateDreamReviewReveal();
        if (DreamReviewComplete()) CompleteDreamReward();
        DrawPhoneBranchTranscript(phone, contentX, contentWidth,
            BuildBossDreamReviewConversation(), 0);
        if (DreamReviewSequencePending())
        {
            DrawPhoneTypingIndicator(new Rect(contentX, phone.y + 489f,
                contentWidth, 42f), SettingsText("老板", "BOSS"));
            return;
        }
        DrawDreamMissionResultCard(new Rect(contentX, phone.y + 489f,
            contentWidth, 126f));
    }

    private void DrawDreamMissionResultCard(Rect card)
    {
        DrawPhoneInsetPanel(card, new Color(.040f, .055f, .043f),
            false, false);
        GUI.color = acid;
        GUI.DrawTexture(new Rect(card.x + 4f, card.y + 4f, 3f,
            card.height - 8f), whiteTexture);
        var titleStyle = new GUIStyle(phoneContactNameStyle)
        {
            alignment = TextAnchor.MiddleLeft,
            fontSize = 13,
            fontStyle = FontStyle.Bold
        };
        var bodyStyle = new GUIStyle(phoneNavStyle)
        {
            alignment = TextAnchor.MiddleLeft,
            fontSize = 11
        };
        GUI.color = beatIce;
        GUI.Label(new Rect(card.x + 16f, card.y + 7f,
                card.width - 32f, 22f),
            SettingsText("MISSION COMPLETE // 任务完成", "MISSION COMPLETE"),
            titleStyle);
        GUI.color = Color.white;
        GUI.Label(new Rect(card.x + 16f, card.y + 34f,
            card.width - 32f, 20f), SettingsText("DREAM // 梦想", "DREAM"),
            bodyStyle);
        GUI.color = dreamTrapRequirementMet ? acid : warning;
        GUI.Label(new Rect(card.x + 16f, card.y + 57f,
                card.width - 32f, 20f),
            SettingsText(
                $"风格要求：TRAP {(dreamTrapRequirementMet ? "✓" : "✕")}",
                $"STYLE REQUIREMENT: TRAP {(dreamTrapRequirementMet ? "✓" : "✕")}"),
            bodyStyle);
        GUI.color = dreamTrapRequirementMet ? acid :
            new Color(.75f, .73f, .80f);
        GUI.Label(new Rect(card.x + 16f, card.y + 82f,
                card.width - 32f, 27f),
            SettingsText($"奖励：+${(dreamTrapRequirementMet ? DreamStyleReward : 0)}",
                $"REWARD: +${(dreamTrapRequirementMet ? DreamStyleReward : 0)}"),
            titleStyle);
        GUI.color = Color.white;
    }
}
