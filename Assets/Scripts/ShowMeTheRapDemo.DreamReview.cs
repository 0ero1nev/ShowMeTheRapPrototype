using System.Collections.Generic;
using UnityEngine;

public sealed partial class ShowMeTheRapDemo
{
    private const int DreamStyleReward = 300;
    private bool dreamReviewAvailable;
    private bool dreamReviewUnread;
    private bool dreamTrapRequirementMet;
    private float dreamTrapStyleScore = -1f;
    private int dreamReviewRevealCount;
    private bool dreamRewardClaimed;
    private int dreamRewardPaid;
    private float dreamReviewNextRevealAt;

    private bool DreamReviewExists() => dreamReviewAvailable;

    private void PrepareDreamReview(MusicFileData master)
    {
        MusicDNASystem.EnsureAssetDNA(master);
        dreamTrapStyleScore = master?.musicDNA?.Get("trap") ?? -1f;
        dreamTrapRequirementMet = dreamTrapStyleScore >= 60f;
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
                : DreamFailureStatus();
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
            : DreamFailureStatus();
        SaveCareerProgress();
    }

    private string DreamFailureStatus()
    {
        return dreamTrapStyleScore >= 0f
            ? SettingsText(
                $"DREAM 未通过 · TRAP {dreamTrapStyleScore:0}/100，要求 ≥ 60 · 无任务奖励",
                $"DREAM FAILED · TRAP {dreamTrapStyleScore:0}/100, NEED ≥ 60 · NO JOB REWARD")
            : SettingsText("DREAM 未通过 · TRAP 风格未达到 60 · 无任务奖励",
                "DREAM FAILED · TRAP STYLE BELOW 60 · NO JOB REWARD");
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
            contentWidth, 152f));
    }

    private void DrawDreamMissionResultCard(Rect card)
    {
        DrawPhoneInsetPanel(card, new Color(.040f, .055f, .043f),
            false, false);
        GUI.color = dreamTrapRequirementMet ? acid : warning;
        GUI.DrawTexture(new Rect(card.x + 4f, card.y + 4f, 3f,
            card.height - 8f), whiteTexture);
        var titleStyle = new GUIStyle(phoneContactNameStyle)
        {
            alignment = TextAnchor.MiddleLeft,
            fontSize = 13,
            fontStyle = FontStyle.Bold
        };
        GUI.color = beatIce;
        GUI.Label(new Rect(card.x + 16f, card.y + 7f,
                card.width - 32f, 22f),
            SettingsText("任务结算 // DREAM", "JOB RESULT // DREAM"),
            titleStyle);
        GUI.color = dreamTrapRequirementMet ? acid : warning;
        GUI.Label(new Rect(card.x + 16f, card.y + 32f,
                120f, 25f),
            dreamTrapRequirementMet ? $"${DreamStyleReward}" :
                SettingsText("无奖励", "NO REWARD"),
            titleStyle);
        GUI.color = beatLavender;
        GUI.Label(new Rect(card.x + 138f, card.y + 33f,
                card.width - 154f, 22f),
            dreamTrapRequirementMet
                ? SettingsText("任务奖励已到账", "JOB REWARD PAID")
                : SettingsText("TRAP 风格未达标", "TRAP STYLE BELOW TARGET"),
            phoneNavStyle);
        GUI.color = new Color(.26f, .18f, .31f);
        GUI.DrawTexture(new Rect(card.x + 14f, card.y + 58f,
            card.width - 28f, 1f), whiteTexture);
        DrawMissionResultRequirementLines(card, DreamRequirementLines());
    }

    private string[] DreamRequirementLines()
    {
        var trapResult = dreamTrapStyleScore >= 0f
            ? SettingsText(
                $"TRAP 风格值 {dreamTrapStyleScore:0}/100 · 要求 ≥ 60",
                $"TRAP STYLE {dreamTrapStyleScore:0}/100 · NEED ≥ 60")
            : SettingsText(
                dreamTrapRequirementMet
                    ? "TRAP 风格要求已完成"
                    : "TRAP 风格要求未完成",
                dreamTrapRequirementMet
                    ? "TRAP STYLE REQUIREMENT PASSED"
                    : "TRAP STYLE REQUIREMENT FAILED");
        return new[]
        {
            "✓ " + SettingsText("作品已完成并发布",
                "TRACK COMPLETED AND RELEASED"),
            (dreamTrapRequirementMet ? "✓ " : "× ") + trapResult
        };
    }
}
