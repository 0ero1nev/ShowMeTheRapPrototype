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

    private bool DjMikeBeatReviewExists() => djMikeBeatReviewTier >= 0;

    private DjBeatReviewTier CurrentDjMikeBeatReviewTier() =>
        (DjBeatReviewTier)Mathf.Clamp(djMikeBeatReviewTier, 0, 3);

    private void PrepareDjMikeBeatReview(MusicFileData master)
    {
        var totalCells = pattern.GetLength(0) * pattern.GetLength(1);
        var hitCount = 0;
        var activeLayers = 0;
        for (var track = 0; track < pattern.GetLength(0); track++)
        {
            var active = false;
            for (var step = 0; step < pattern.GetLength(1); step++)
            {
                if (!pattern[track, step]) continue;
                hitCount++;
                active = true;
            }
            if (active) activeLayers++;
        }

        var sourceVariety = master?.beatProduction?.instrumentalSourceCount ?? 0;
        if (master?.sourceFileIds != null)
            sourceVariety = Mathf.Max(sourceVariety,
                master.sourceFileIds.Count);
        var signals = new DjBeatReviewSignals(
            rating,
            master?.chaos ?? 0f,
            totalCells > 0 ? hitCount / (float)totalCells : 0f,
            activeLayers + sourceVariety);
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
        djMikeBeatReviewTier = (int)DjBeatReviewPolicy.Evaluate(signals);
        djMikeBeatReviewChoice = -1;
        djMikeBeatReviewOpeningRevealCount = 0;
        djMikeBeatReviewResponseRevealCount = 0;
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
        var tier = CurrentDjMikeBeatReviewTier();
        var opening = CurrentDjMikeReviewOpening();
        for (var index = 0;
             index < Mathf.Min(djMikeBeatReviewOpeningRevealCount,
                 opening.Length); index++)
            AddDjMikeBeatReviewLine(result, opening[index]);

        if (djMikeBeatReviewChoice < 0) return result;
        AddDjMikeBeatReviewLine(result,
            DjBeatReviewDialoguePolicy.Options(tier)[djMikeBeatReviewChoice]);
        var response = DjBeatReviewDialoguePolicy.Response(tier,
            djMikeBeatReviewChoice);
        for (var index = 0;
             index < Mathf.Min(djMikeBeatReviewResponseRevealCount,
                 response.Length); index++)
            AddDjMikeBeatReviewLine(result, response[index]);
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

    private DjMikeReplyOption[] DjMikeBeatReviewReplyOptions()
    {
        var source = DjBeatReviewDialoguePolicy.Options(
            CurrentDjMikeBeatReviewTier());
        return new[]
        {
            DjMikeReply(ProtagonistReplyTone.Savage,
                source[0].chinese, source[0].english),
            DjMikeReply(ProtagonistReplyTone.Deadpan,
                source[1].chinese, source[1].english),
            DjMikeReply(ProtagonistReplyTone.Weird,
                source[2].chinese, source[2].english)
        };
    }

    private bool DjMikeBeatReviewSequencePending()
    {
        if (!DjMikeBeatReviewExists()) return false;
        var openingCount = CurrentDjMikeReviewOpening().Length;
        if (djMikeBeatReviewOpeningRevealCount < openingCount) return true;
        if (djMikeBeatReviewChoice < 0) return false;
        return djMikeBeatReviewResponseRevealCount <
            DjBeatReviewDialoguePolicy.Response(CurrentDjMikeBeatReviewTier(),
                djMikeBeatReviewChoice).Length;
    }

    private bool DjMikeBeatReviewOptionsVisible() =>
        DjMikeBeatReviewExists() &&
        djMikeBeatReviewOpeningRevealCount >=
        CurrentDjMikeReviewOpening().Length &&
        djMikeBeatReviewChoice < 0;

    private void SelectDjMikeBeatReviewReply(int option,
        ProtagonistReplyTone tone)
    {
        if (!DjMikeBeatReviewOptionsVisible() || option < 0 || option > 2)
            return;
        PlayDialogueChoiceConfirm();
        djMikeBeatReviewChoice = option;
        djMikeBeatReviewResponseRevealCount = 0;
        djMikeBeatReviewNextRevealAt = Time.unscaledTime + .62f;
        if (tone == ProtagonistReplyTone.Deadpan) protagonistDeadpan++;
        else if (tone == ProtagonistReplyTone.Weird) protagonistWeird++;
        else protagonistSavage++;
        phoneScroll = new Vector2(0f, 99999f);
        status = SettingsText("DJ 老麦正在输入……",
            "DJ MIKE IS TYPING...");
        SaveCareerProgress();
    }

    private void UpdateDjMikeBeatReviewReveal()
    {
        if (!DjMikeBeatReviewSequencePending() ||
            Time.unscaledTime < djMikeBeatReviewNextRevealAt) return;
        var openingCount = CurrentDjMikeReviewOpening().Length;
        if (djMikeBeatReviewOpeningRevealCount < openingCount)
            djMikeBeatReviewOpeningRevealCount++;
        else
            djMikeBeatReviewResponseRevealCount++;
        djMikeBeatReviewNextRevealAt = Time.unscaledTime + .78f;
        phoneScroll = new Vector2(0f, 99999f);
        PlayReleaseSfx(releaseTickClip,
            .94f + djMikeBeatReviewResponseRevealCount * .025f, .30f);
        if (DjMikeBeatReviewSequencePending()) return;
        status = djMikeBeatReviewChoice < 0
            ? SettingsText("DJ 老麦等你回答。", "DJ MIKE IS WAITING.")
            : SettingsText("DJ 老麦已听完这首 Beat。",
                "DJ MIKE FINISHED REVIEWING THE BEAT.");
        SaveCareerProgress();
    }
}
