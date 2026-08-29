using System.Collections.Generic;
using UnityEngine;

public sealed partial class ShowMeTheRapDemo
{
    private int djMikeBeatReviewTier = -1;
    private int djMikeBeatReviewChoice = -1;
    private int djMikeBeatReviewOpeningRevealCount;
    private int djMikeBeatReviewResponseRevealCount;
    private float djMikeBeatReviewNextRevealAt;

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
        djMikeBeatReviewTier = (int)DjBeatReviewPolicy.Evaluate(signals);
        djMikeBeatReviewChoice = -1;
        djMikeBeatReviewOpeningRevealCount = 0;
        djMikeBeatReviewResponseRevealCount = 0;
        djMikeBeatReviewNextRevealAt = Time.unscaledTime + .72f;
        djMikeContactNew = true;
    }

    private List<DjMikeChatLine> BuildDjMikeBeatReviewConversation()
    {
        var result = new List<DjMikeChatLine>();
        var tier = CurrentDjMikeBeatReviewTier();
        var opening = DjBeatReviewDialoguePolicy.Opening(tier);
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
        var openingCount = DjBeatReviewDialoguePolicy.Opening(
            CurrentDjMikeBeatReviewTier()).Length;
        if (djMikeBeatReviewOpeningRevealCount < openingCount) return true;
        if (djMikeBeatReviewChoice < 0) return false;
        return djMikeBeatReviewResponseRevealCount <
            DjBeatReviewDialoguePolicy.Response(CurrentDjMikeBeatReviewTier(),
                djMikeBeatReviewChoice).Length;
    }

    private bool DjMikeBeatReviewOptionsVisible() =>
        DjMikeBeatReviewExists() &&
        djMikeBeatReviewOpeningRevealCount >=
        DjBeatReviewDialoguePolicy.Opening(CurrentDjMikeBeatReviewTier()).Length &&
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
        var openingCount = DjBeatReviewDialoguePolicy.Opening(
            CurrentDjMikeBeatReviewTier()).Length;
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
