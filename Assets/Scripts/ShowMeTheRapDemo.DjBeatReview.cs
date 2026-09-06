using System.Collections.Generic;
using UnityEngine;

public sealed partial class ShowMeTheRapDemo
{
    private int djMikeBeatReviewTier = -1;
    private int djMikeBeatReviewChoice = -1;
    private int djMikeBeatReviewOpeningRevealCount;
    private int djMikeBeatReviewResponseRevealCount;
    private float djMikeBeatReviewNextRevealAt;
    private bool djMikeUsedPersonalSample;
    private bool djMikePersonalSampleStrong;
    private bool djMikeBeatReviewRewardClaimed;
    private int djMikeBeatReviewRewardPaid;

    private bool DjMikeBeatReviewExists() => djMikeBeatReviewTier >= 0;

    private DjBeatReviewTier CurrentDjMikeBeatReviewTier() =>
        (DjBeatReviewTier)Mathf.Clamp(djMikeBeatReviewTier, 0, 3);

    private void PrepareDjMikeBeatReview(MusicFileData master)
    {
        djMikeUsedPersonalSample =
            melodyInstrument >= CustomMelodyInstrumentStart &&
            HasActiveMelodyStep();
        djMikePersonalSampleStrong = djMikeUsedPersonalSample &&
            (melodyGrooveScore + melodyEmotionScore + melodyCatchyScore) / 3 >= 72;
        if (master?.musicDNA != null)
        {
            master.musicDNA.Set("personal_sample",
                djMikeUsedPersonalSample ? 100f : 0f);
            if (djMikeUsedPersonalSample)
            {
                master.musicDNA.Set("authenticity", 80f);
                master.musicDNA.Set("rawness", Mathf.Max(70f,
                    master.musicDNA.Get("rawness")));
            }
        }
        // This field remains the persisted "review exists" sentinel. Street
        // Story's verdict now depends only on its authored personal-sample
        // requirement, not the old four-band production score.
        djMikeBeatReviewTier = 0;
        djMikeBeatReviewChoice = -1;
        djMikeBeatReviewOpeningRevealCount = 0;
        djMikeBeatReviewResponseRevealCount = 0;
        djMikeBeatReviewRewardClaimed = false;
        djMikeBeatReviewRewardPaid = 0;
        djMikeBeatReviewNextRevealAt = Time.unscaledTime + .72f;
        djMikeContactNew = true;
    }

    private bool HasActiveMelodyStep()
    {
        for (var step = 0; step < pattern.GetLength(1); step++)
            if (pattern[3, step]) return true;
        return false;
    }

    private DjBeatReviewDialogueLine[] CurrentDjMikeReviewOpening()
    {
        if (!djMikeUsedPersonalSample)
            return new[]
            {
                new DjBeatReviewDialogueLine(false, "歌不错。", "The track is good."),
                new DjBeatReviewDialogueLine(false, "但是我想听的是你的声音。", "But I wanted to hear your sound."),
                new DjBeatReviewDialogueLine(false, "不是别人的回忆。", "Not somebody else's memory.")
            };
        if (djMikePersonalSampleStrong)
            return new[]
            {
                new DjBeatReviewDialogueLine(false, "你知道最有意思的是什么吗？", "You know what's most interesting?"),
                new DjBeatReviewDialogueLine(false, "这个地下室以前留下很多声音。", "This basement left a lot of sounds behind."),
                new DjBeatReviewDialogueLine(false, "现在你又留下了一个。", "Now you've left one more.")
            };
        return new[]
        {
            new DjBeatReviewDialogueLine(false, "对。", "Yeah."),
            new DjBeatReviewDialogueLine(false, "就是这个。", "That's it."),
            new DjBeatReviewDialogueLine(false, "以前地下音乐就是这样来的。", "This is how underground music used to get made."),
            new DjBeatReviewDialogueLine(false, "没有完美设备。", "No perfect equipment."),
            new DjBeatReviewDialogueLine(false, "只有手边能找到的东西。", "Just whatever you could find around you.")
        };
    }

    private List<DjMikeChatLine> BuildDjMikeBeatReviewConversation()
    {
        var result = new List<DjMikeChatLine>();
        var opening = CurrentDjMikeReviewOpening();
        for (var index = 0;
             index < Mathf.Min(djMikeBeatReviewOpeningRevealCount,
                 opening.Length); index++)
            AddDjMikeBeatReviewLine(result, opening[index]);
        return result;
    }

    private List<DjMikeChatLine> BuildDjMikeContactHistory()
    {
        // A new beat review is another exchange with the same contact, not a
        // replacement thread. The intro/job conversation is reconstructed
        // from its persisted choices and reveal checkpoint, then the review is
        // appended behind a visual conversation divider.
        var result = BuildDjMikeConversation();
        if (DjMikeBeatReviewExists())
            AppendPhoneConversation(result,
                BuildDjMikeBeatReviewConversation());
        return result;
    }

    private void AddDjMikeBeatReviewLine(List<DjMikeChatLine> target,
        DjBeatReviewDialogueLine line)
    {
        target.Add(new DjMikeChatLine
        {
            mine = line.mine,
            text = SettingsText(line.chinese, line.english)
        });
    }

    private bool DjMikeBeatReviewSequencePending()
    {
        if (!DjMikeBeatReviewExists()) return false;
        return djMikeBeatReviewOpeningRevealCount <
               CurrentDjMikeReviewOpening().Length;
    }

    private bool DjMikeBeatReviewOptionsVisible() => false;

    private bool DjMikeBeatReviewComplete()
    {
        return DjMikeBeatReviewExists() &&
               !DjMikeBeatReviewSequencePending();
    }

    private int DjMikeBeatReviewReward()
    {
        if (!djMikeUsedPersonalSample) return 0;
        return djMikePersonalSampleStrong &&
               DjMikeBeatReviewHasExcellentGrade() ? 400 : 200;
    }

    private bool DjMikeBeatReviewHasExcellentGrade()
    {
        const int streetStoryTask = 1;
        if (streetStoryTask >= completedTaskGrades.Length) return false;
        var grade = completedTaskGrades[streetStoryTask];
        return grade == "S" || grade == "A" || grade == "B";
    }

    private string DjMikeBeatReviewEvaluation()
    {
        if (!djMikeUsedPersonalSample)
            return SettingsText("要求未完成", "REQUIREMENT MISSED");
        return DjMikeBeatReviewReward() == 400
            ? SettingsText("优秀", "EXCELLENT")
            : SettingsText("完成", "COMPLETE");
    }

    private void CompleteDjMikeBeatReviewReward()
    {
        if (!DjMikeBeatReviewComplete())
            return;
        var reward = DjMikeBeatReviewReward();
        var unpaid = Mathf.Max(0, reward - djMikeBeatReviewRewardPaid);
        if (djMikeBeatReviewRewardClaimed && unpaid <= 0)
            return;
        cash += unpaid;
        djMikeBeatReviewRewardPaid = Mathf.Max(
            djMikeBeatReviewRewardPaid, reward);
        djMikeBeatReviewRewardClaimed = true;
        status = reward > 0
            ? SettingsText(
                $"STREET STORY 任务奖励已到账 · ${reward}",
                $"STREET STORY JOB REWARD PAID · ${reward}")
            : SettingsText(
                "STREET STORY 未使用自己的声音 · 无任务奖励",
                "STREET STORY DID NOT USE YOUR OWN VOICE · NO JOB REWARD");
        phoneScroll = new Vector2(0f, 99999f);
        SaveCareerProgress();
    }

    private void UpdateDjMikeBeatReviewReveal()
    {
        if (!DjMikeBeatReviewSequencePending() ||
            Time.unscaledTime < djMikeBeatReviewNextRevealAt) return;
        djMikeBeatReviewOpeningRevealCount++;
        djMikeBeatReviewNextRevealAt = Time.unscaledTime + .78f;
        phoneScroll = new Vector2(0f, 99999f);
        PlayReleaseSfx(releaseTickClip,
            .94f + djMikeBeatReviewResponseRevealCount * .025f, .30f);
        if (DjMikeBeatReviewSequencePending()) return;
        status = SettingsText("DJ 老麦已听完这首 Beat。",
            "DJ MIKE FINISHED REVIEWING THE BEAT.");
        SaveCareerProgress();
    }
}
