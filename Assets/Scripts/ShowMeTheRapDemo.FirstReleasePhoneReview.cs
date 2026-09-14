using System.Collections.Generic;
using UnityEngine;

public sealed partial class ShowMeTheRapDemo
{
    private bool firstReleasePhoneReviewAvailable;
    private bool firstReleasePhoneReviewUnread;
    private int firstReleasePhoneReviewChoice = -1;
    private int firstReleasePhoneReviewOpeningRevealCount;
    private int firstReleasePhoneReviewResponseRevealCount;
    private bool firstReleasePhoneRewardClaimed;
    private float firstReleasePhoneReviewNextRevealAt;

    private bool FirstReleasePhoneReviewExists() =>
        firstReleasePhoneReviewAvailable && firstReleaseVerdictTier >= 0;

    private void PrepareFirstReleasePhoneReview()
    {
        if (firstReleaseVerdictTier < 0)
            firstReleaseVerdictTier =
                ChapterOnePresentationPolicy.FirstReleaseCompleted;
        if (firstReleaseTaskReward < 0)
            firstReleaseTaskReward =
                ChapterOnePresentationPolicy.FirstReleaseReward(
                    firstReleaseVerdictTier);
        firstReleasePhoneReviewAvailable = true;
        firstReleasePhoneReviewUnread = true;
        firstReleasePhoneReviewChoice = -1;
        firstReleasePhoneReviewOpeningRevealCount = 0;
        firstReleasePhoneReviewResponseRevealCount = 0;
        firstReleasePhoneRewardClaimed = false;
        firstReleasePhoneReviewNextRevealAt = Time.unscaledTime + .72f;
        taskUnread = true;
        contactsUnread = true;
        phoneNotificationWasPending = false;
    }

    private List<DjMikeChatLine> FirstReleasePhoneReviewOpening()
    {
        var lines = new List<DjMikeChatLine>();
        if (firstReleaseVerdictTier ==
            ChapterOnePresentationPolicy.FirstReleaseDirectionMissed)
        {
            AddDjMikeLine(lines, false, "我听完了。", "I LISTENED TO THE WHOLE THING.");
            AddDjMikeLine(lines, false, "有一些不错的想法。", "THERE ARE SOME GOOD IDEAS HERE.");
            AddDjMikeLine(lines, false, "但这不是我们现在需要的声音。", "BUT THIS ISN'T THE SOUND WE NEED RIGHT NOW.");
            AddDjMikeLine(lines, false, "不过，至少这里重新有声音了。", "STILL, AT LEAST THIS PLACE HAS SOUND IN IT AGAIN.");
            return lines;
        }

        if (firstReleaseVerdictTier ==
            ChapterOnePresentationPolicy.FirstReleaseExcellent)
        {
            AddDjMikeLine(lines, false, "我又听了一遍。", "I LISTENED TO IT AGAIN.");
            AddDjMikeLine(lines, false, "鼓点很有感觉，采样也选得准。", "THE DRUMS FEEL RIGHT, AND THE SAMPLE CHOICE LANDS.");
            AddDjMikeLine(lines, false, "它不像是在模仿过去。", "IT DOESN'T SOUND LIKE IT'S COPYING THE PAST.");
            AddDjMikeLine(lines, false, "它像是真的属于这里。", "IT SOUNDS LIKE IT ACTUALLY BELONGS HERE.");
            return lines;
        }

        AddDjMikeLine(lines, false, "我听完了。", "I LISTENED TO THE WHOLE THING.");
        AddDjMikeLine(lines, false, "这就是我想听到的东西。", "THIS IS WHAT I WANTED TO HEAR.");
        AddDjMikeLine(lines, false, "老派的鼓，有味道的采样。", "OLD-SCHOOL DRUMS. A SAMPLE WITH CHARACTER.");
        AddDjMikeLine(lines, false, "它证明这里还活着。", "IT PROVES THIS PLACE IS STILL ALIVE.");
        return lines;
    }

    private DjMikeReplyOption[] FirstReleasePhoneReviewOptions()
    {
        return new[]
        {
            DjMikeReply(ProtagonistReplyTone.Savage,
                "所以这就算过关了？", "SO THAT MEANS I PASSED?"),
            DjMikeReply(ProtagonistReplyTone.Deadpan,
                "至少它还活着。", "AT LEAST IT'S STILL ALIVE."),
            DjMikeReply(ProtagonistReplyTone.Weird,
                "地下室现在会发工资吗？", "DOES THE BASEMENT PAY WAGES NOW?")
        };
    }

    private List<DjMikeChatLine> FirstReleasePhoneReviewResponse()
    {
        var lines = new List<DjMikeChatLine>();
        if (firstReleasePhoneReviewChoice == 0)
            AddDjMikeLine(lines, false, "任务完成了。别急着把它当毕业。",
                "THE JOB IS DONE. DON'T CALL IT GRADUATION.");
        else if (firstReleasePhoneReviewChoice == 1)
            AddDjMikeLine(lines, false, "对。接下来让它发出自己的声音。",
                "RIGHT. NOW LET IT MAKE A SOUND OF ITS OWN.");
        else if (firstReleaseTaskReward <= 0)
            AddDjMikeLine(lines, false, "先把方向找回来。下一首别再偏了。",
                "FIND THE DIRECTION AGAIN. DON'T MISS IT ON THE NEXT TRACK.");
        else
            AddDjMikeLine(lines, false, "先拿奖励。房租还是你自己想办法。",
                "TAKE THE REWARD. RENT IS STILL YOUR PROBLEM.");
        return lines;
    }

    private List<DjMikeChatLine> BuildFirstReleasePhoneReviewConversation()
    {
        var result = BuildStillAliveConversation();
        var review = new List<DjMikeChatLine>();
        var opening = FirstReleasePhoneReviewOpening();
        for (var index = 0; index < Mathf.Min(
                 firstReleasePhoneReviewOpeningRevealCount,
                 opening.Count); index++)
            review.Add(opening[index]);
        if (firstReleasePhoneReviewChoice >= 0)
        {
            review.Add(new DjMikeChatLine
            {
                mine = true,
                text = FirstReleasePhoneReviewOptions()[
                    firstReleasePhoneReviewChoice].text
            });
            var response = FirstReleasePhoneReviewResponse();
            for (var index = 0; index < Mathf.Min(
                     firstReleasePhoneReviewResponseRevealCount,
                     response.Count); index++)
                review.Add(response[index]);
        }
        AppendPhoneConversation(result, review);
        return result;
    }

    private bool FirstReleasePhoneReviewSequencePending()
    {
        if (!FirstReleasePhoneReviewExists()) return false;
        if (firstReleasePhoneReviewOpeningRevealCount <
            FirstReleasePhoneReviewOpening().Count) return true;
        if (firstReleasePhoneReviewChoice < 0) return false;
        return firstReleasePhoneReviewResponseRevealCount <
               FirstReleasePhoneReviewResponse().Count;
    }

    private bool FirstReleasePhoneReviewOptionsVisible() =>
        FirstReleasePhoneReviewExists() &&
        firstReleasePhoneReviewOpeningRevealCount >=
        FirstReleasePhoneReviewOpening().Count &&
        firstReleasePhoneReviewChoice < 0;

    private bool FirstReleasePhoneReviewComplete() =>
        FirstReleasePhoneReviewExists() &&
        firstReleasePhoneReviewChoice >= 0 &&
        !FirstReleasePhoneReviewSequencePending();

    private void SelectFirstReleasePhoneReviewReply(int option,
        ProtagonistReplyTone tone)
    {
        if (!FirstReleasePhoneReviewOptionsVisible() || option < 0 || option > 2)
            return;
        PlayDialogueChoiceConfirm();
        firstReleasePhoneReviewChoice = option;
        firstReleasePhoneReviewResponseRevealCount = 0;
        firstReleasePhoneReviewNextRevealAt = Time.unscaledTime + .62f;
        if (tone == ProtagonistReplyTone.Deadpan) protagonistDeadpan++;
        else if (tone == ProtagonistReplyTone.Weird) protagonistWeird++;
        else protagonistSavage++;
        phoneScroll = new Vector2(0f, 99999f);
        status = SettingsText("老板正在输入……", "BOSS IS TYPING...");
        SaveCareerProgress();
    }

    private void UpdateFirstReleasePhoneReviewReveal()
    {
        if (!FirstReleasePhoneReviewSequencePending() ||
            Time.unscaledTime < firstReleasePhoneReviewNextRevealAt) return;
        if (firstReleasePhoneReviewOpeningRevealCount <
            FirstReleasePhoneReviewOpening().Count)
            firstReleasePhoneReviewOpeningRevealCount++;
        else
            firstReleasePhoneReviewResponseRevealCount++;
        firstReleasePhoneReviewNextRevealAt = Time.unscaledTime + .78f;
        phoneScroll = new Vector2(0f, 99999f);
        PlayStillAliveIncomingMessageSfx();
        if (!FirstReleasePhoneReviewSequencePending())
            status = firstReleasePhoneReviewChoice < 0
                ? SettingsText("老板等你回答。", "BOSS IS WAITING.")
                : firstReleaseTaskReward > 0
                    ? SettingsText("任务奖励已发送。", "JOB REWARD SENT.")
                    : SettingsText("最终综合得分不足 · 无任务奖励",
                        "FINAL SCORE BELOW 60 · NO JOB REWARD");
        SaveCareerProgress();
    }

    private void CompleteFirstReleasePhoneReview()
    {
        if (!FirstReleasePhoneReviewComplete() || firstReleasePhoneRewardClaimed)
            return;
        // This is a separate contract payment. The release settlement has
        // already paid its own performance-derived income.
        var reward = Mathf.Max(0, firstReleaseTaskReward);
        cash += reward;
        firstReleasePhoneRewardClaimed = true;
        firstReleasePhoneReviewUnread = false;
        taskUnread = AnyPhoneMessageUnread();
        contactsUnread = taskUnread;
        status = reward > 0
            ? SettingsText("任务奖励已单独到账",
                "JOB REWARD PAID SEPARATELY")
            : SettingsText("最终综合得分不足 · 无任务奖励",
                "FINAL SCORE BELOW 60 · NO JOB REWARD");
        SaveCareerProgress();
    }

    private void BeginFirstReleaseSamplerUnlockProcess()
    {
        if (!FirstReleasePhoneReviewExists() || sampleSoundMachineUnlocked ||
            firstReleaseKitEventActive) return;
        phoneOpen = false;
        firstReleaseKitEventPending = false;
        firstReleaseKitEventActive = true;
        // The release result has already been shown. Skip only the retired
        // full-screen verdict and immediately resume the original sampler
        // discovery animation before the boss phone review.
        firstReleaseVerdictComplete = true;
        firstReleaseKitEventPhase = 0;
        firstReleaseKitEventPhaseAt = Time.unscaledTime;
        oldSchoolKitCleanBlingPlayed = false;
        ResetFirstReleaseKitDialogueReveal();
        stage = Stage.Release;
        PlayReleaseSfx(releaseRevealClip, .78f, .82f);
        SaveCareerProgress();
    }

    private string[] FirstReleasePhoneRequirementLines()
    {
        EnsureFirstReleaseStyleEvidence();
        var finalScoreMet = firstReleaseDirectionScore >= 0
            ? firstReleaseDirectionScore >= 60
            : firstReleaseVerdictTier != ChapterOnePresentationPolicy
                .FirstReleaseDirectionMissed;
        var finalScoreResult = firstReleaseDirectionScore >= 0
            ? SettingsText(
                $"最终综合得分 {firstReleaseDirectionScore}/100 · 通过需 60",
                $"FINAL SCORE {firstReleaseDirectionScore}/100 · NEED 60")
            : finalScoreMet
                ? SettingsText("最终综合得分已达到 60",
                    "FINAL SCORE REACHED 60")
                : SettingsText("最终综合得分未达到 60",
                    "FINAL SCORE BELOW 60");
        var lines = new List<string>
        {
            "✓ " + SettingsText("作品已完成并发布", "TRACK COMPLETED AND RELEASED"),
            (finalScoreMet ? "✓ " : "× ") + finalScoreResult
        };
        if (firstReleaseJazzStyleScore >= 0f)
            lines.Add((firstReleaseJazzStyleScore >= 60f ? "✓ " : "× ") +
                SettingsText("已识别 · JAZZ HIP HOP / JAZZ PIANO",
                    "DETECTED · JAZZ HIP HOP / JAZZ PIANO"));
        else
            lines.Add("• " + SettingsText("爵士风格记录不可用",
                "JAZZ STYLE RECORD UNAVAILABLE"));
        if (firstReleaseBoomBapStyleScore >= 0f &&
            firstReleaseOldSchoolStyleScore >= 0f)
        {
            var boomOldSchoolMet = firstReleaseBoomBapStyleScore >= 60f &&
                                   firstReleaseOldSchoolStyleScore >= 60f;
            lines.Add((boomOldSchoolMet ? "✓ " : "× ") + SettingsText(
                "风格质感 · BOOM BAP / OLD SCHOOL",
                "STYLE FEEL · BOOM BAP / OLD SCHOOL"));
        }
        else
            lines.Add("• " + SettingsText("老派风格记录不可用",
                "OLD-SCHOOL STYLE RECORD UNAVAILABLE"));
        if (firstReleaseSubmittedBpm >= 0f)
        {
            var bpmMet = firstReleaseSubmittedBpm >= 85f &&
                         firstReleaseSubmittedBpm <= 100f;
            lines.Add((bpmMet ? "✓ " : "× ") + SettingsText(
                $"速度 {firstReleaseSubmittedBpm:0} BPM · 要求 85–100",
                $"TEMPO {firstReleaseSubmittedBpm:0} BPM · NEED 85–100"));
        }
        return lines.ToArray();
    }

    private void CaptureFirstReleaseStyleEvidence(MusicFileData master)
    {
        if (master?.musicDNA == null) return;
        MusicDNASystem.EnsureAssetDNA(master);
        firstReleaseJazzStyleScore = master.musicDNA.Get("jazz_hiphop");
        firstReleaseBoomBapStyleScore = master.musicDNA.Get("boom_bap");
        firstReleaseOldSchoolStyleScore =
            ChapterOnePresentationPolicy.FirstReleaseOldSchoolScore(
                master.musicDNA);
    }

    private void EnsureFirstReleaseStyleEvidence()
    {
        if (firstReleaseJazzStyleScore >= 0f &&
            firstReleaseBoomBapStyleScore >= 0f &&
            firstReleaseOldSchoolStyleScore >= 0f) return;
        var master = FindMusicFile(selectedReleaseMusicFileId);
        if (master == null || master.evaluationResult?.taskId != "still_alive")
        {
            master = null;
            for (var index = firstChapterMusicLibrary.Count - 1;
                 index >= 0; index--)
            {
                var candidate = firstChapterMusicLibrary[index];
                if (candidate == null || !candidate.hasBeenReleased ||
                    candidate.evaluationResult?.taskId != "still_alive")
                    continue;
                master = candidate;
                break;
            }
        }
        CaptureFirstReleaseStyleEvidence(master);
    }

    private static Rect FirstReleasePhoneRequirementRect(Rect card, int index)
    {
        return new Rect(card.x + 16f, card.y + 63f + index * 17f,
            card.width - 32f, 16f);
    }

    private static int FirstReleaseSettlementScore(int overallScore,
        int fallbackRating)
    {
        return overallScore >= 0 ? overallScore : fallbackRating;
    }

    private void DrawFirstReleasePhoneRewardCard(Rect card)
    {
        DrawPhoneInsetPanel(card, new Color(.040f, .055f, .043f), false, false);
        GUI.color = acid;
        GUI.DrawTexture(new Rect(card.x + 4f, card.y + 4f, 3f,
            card.height - 8f), whiteTexture);
        var titleStyle = new GUIStyle(phoneContactNameStyle)
        {
            alignment = TextAnchor.MiddleLeft,
            fontSize = 14,
            fontStyle = FontStyle.Bold
        };
        GUI.color = beatIce;
        GUI.Label(new Rect(card.x + 16f, card.y + 8f,
            card.width - 32f, 22f),
            SettingsText($"任务结算 // {FirstReleaseVerdictEvaluation()}",
                $"JOB RESULT // {FirstReleaseVerdictEvaluation()}"),
            titleStyle);
        var hasReward = firstReleaseTaskReward > 0;
        GUI.color = hasReward ? acid : beatRose;
        GUI.Label(new Rect(card.x + 16f, card.y + 32f, 120f, 25f),
            hasReward
                ? $"${firstReleaseTaskReward}"
                : SettingsText("无奖励", "NO REWARD"), titleStyle);
        GUI.color = beatLavender;
        var resultStatusStyle = new GUIStyle(phoneNavStyle)
        {
            fontSize = hasReward ? phoneNavStyle.fontSize : 12,
            fontStyle = hasReward ? FontStyle.Normal : FontStyle.Bold
        };
        GUI.Label(new Rect(card.x + 138f, card.y + 33f,
                card.width - 154f, 22f),
            hasReward
                ? SettingsText("任务奖励已到账", "JOB REWARD PAID")
                : SettingsText("综合得分不足", "SCORE BELOW 60"),
            resultStatusStyle);
        GUI.color = new Color(.26f, .18f, .31f);
        GUI.DrawTexture(new Rect(card.x + 14f, card.y + 58f,
            card.width - 28f, 1f), whiteTexture);
        var requirementStyle = new GUIStyle(phoneNavStyle)
        {
            alignment = TextAnchor.MiddleLeft,
            fontSize = 11,
            clipping = TextClipping.Clip,
            wordWrap = false,
            padding = new RectOffset(0, 0, 0, 0)
        };
        var requirementLines = FirstReleasePhoneRequirementLines();
        for (var index = 0; index < requirementLines.Length; index++)
        {
            var line = requirementLines[index];
            GUI.color = line.StartsWith("✓") ? acid : beatRose;
            var lineRect = FirstReleasePhoneRequirementRect(card, index);
            var lineStyle = new GUIStyle(requirementStyle)
            {
                fontSize = line.StartsWith("×") ? 13 : 11,
                fontStyle = line.StartsWith("×")
                    ? FontStyle.Bold : FontStyle.Normal
            };
            while (lineStyle.fontSize > 10 &&
                   lineStyle.CalcSize(new GUIContent(line)).x > lineRect.width)
                lineStyle.fontSize--;
            GUI.Label(lineRect, line, lineStyle);
        }
        GUI.color = Color.white;
    }

    private void DrawBossFirstReleasePhoneReview(Rect phone, float contentX,
        float contentWidth)
    {
        UpdateFirstReleasePhoneReviewReveal();
        if (FirstReleasePhoneReviewComplete() &&
            !firstReleasePhoneRewardClaimed)
            CompleteFirstReleasePhoneReview();
        var conversation = BuildFirstReleasePhoneReviewConversation();
        var waiting = FirstReleasePhoneReviewSequencePending();
        var optionsVisible = FirstReleasePhoneReviewOptionsVisible();
        const float chatHeight = 292f;
        var scrollArea = new Rect(contentX, phone.y + 187f,
            contentWidth, chatHeight);
        DrawPhoneInsetPanel(scrollArea, new Color(.012f, .012f, .022f),
            false, false);
        var viewport = new Rect(scrollArea.x + 5f, scrollArea.y + 5f,
            scrollArea.width - 10f, scrollArea.height - 10f);
        var viewWidth = contentWidth - 18f;
        var bubbleWidth = viewWidth - 64f;
        var style = new GUIStyle(smallStyle)
        {
            alignment = TextAnchor.UpperLeft,
            fontSize = 13,
            clipping = TextClipping.Clip,
            wordWrap = true,
            padding = new RectOffset(0, 0, 0, 0)
        };
        var heights = new float[conversation.Count];
        var viewHeight = 4f;
        for (var index = 0; index < conversation.Count; index++)
        {
            if (conversation[index].startsNewConversation)
                viewHeight += PhoneConversationDividerHeight;
            var availableWidth = conversation[index].system
                ? viewWidth - 40f : bubbleWidth - 24f;
            heights[index] = conversation[index].system
                ? Mathf.Max(58f, style.CalcHeight(
                    new GUIContent(conversation[index].text),
                    availableWidth) + 24f)
                : Mathf.Max(48f, style.CalcHeight(
                    new GUIContent(conversation[index].text),
                    availableWidth) + 21f);
            viewHeight += heights[index] + 10f;
        }
        viewHeight = Mathf.Max(viewport.height, viewHeight + 4f);
        phoneScroll = BeginFunctionalVerticalScrollView(viewport, phoneScroll,
            new Rect(0f, 0f, viewWidth, viewHeight));
        var messageY = 4f;
        for (var index = 0; index < conversation.Count; index++)
        {
            var message = conversation[index];
            if (message.startsNewConversation)
            {
                DrawPhoneConversationDivider(messageY, viewWidth);
                messageY += PhoneConversationDividerHeight;
            }
            if (message.system)
            {
                var systemPanel = new Rect(8f, messageY,
                    viewWidth - 16f, heights[index]);
                DrawPhoneInsetPanel(systemPanel,
                    new Color(.035f, .047f, .056f), false, false);
                GUI.color = acid;
                GUI.DrawTexture(new Rect(systemPanel.x + 4f,
                    systemPanel.y + 4f, 3f, systemPanel.height - 8f),
                    whiteTexture);
                GUI.color = beatIce;
                GUI.Label(new Rect(systemPanel.x + 16f,
                        systemPanel.y + 8f, systemPanel.width - 28f,
                        systemPanel.height - 16f), message.text,
                    new GUIStyle(style)
                    {
                        alignment = TextAnchor.MiddleLeft,
                        fontSize = 11
                    });
                GUI.color = Color.white;
                messageY += systemPanel.height + 10f;
                continue;
            }
            var bubbleX = message.mine ? viewWidth - bubbleWidth - 5f : 42f;
            var bubble = new Rect(bubbleX, messageY, bubbleWidth,
                heights[index]);
            if (!message.mine)
                DrawContactAvatar(new Rect(3f, messageY + 5f, 34f, 34f),
                    0, true);
            GUI.color = message.mine ? new Color(.16f, .065f, .21f) :
                new Color(.055f, .043f, .073f);
            GUI.DrawTexture(bubble, whiteTexture);
            GUI.color = message.mine ? beatRose : new Color(.43f, .23f, .54f);
            GUI.DrawTexture(new Rect(bubble.x, bubble.y, bubble.width, 1f),
                whiteTexture);
            GUI.DrawTexture(new Rect(message.mine ? bubble.xMax - 3f : bubble.x,
                bubble.y, 3f, bubble.height), whiteTexture);
            GUI.color = Color.white;
            GUI.Label(new Rect(bubble.x + 12f, bubble.y + 7f,
                    bubble.width - 24f, bubble.height - 16f),
                message.text, style);
            messageY += bubble.height + 10f;
        }
        EndFunctionalVerticalScrollView(viewport, ref phoneScroll, viewHeight);

        if (waiting)
        {
            DrawPhoneTypingIndicator(new Rect(contentX, phone.y + 489f,
                contentWidth, 42f), SettingsText("老板", "BOSS"));
            return;
        }
        if (optionsVisible)
        {
            var options = FirstReleasePhoneReviewOptions();
            for (var option = 0; option < options.Length; option++)
            {
                var rect = new Rect(contentX, phone.y + 489f + option * 42f,
                    contentWidth, 38f);
                if (!DrawDjMikeReplyButton(rect, options[option], option))
                    continue;
                SelectFirstReleasePhoneReviewReply(option,
                    options[option].tone);
                return;
            }
            return;
        }
        if (FirstReleasePhoneReviewComplete())
            DrawFirstReleasePhoneRewardCard(new Rect(contentX,
                phone.y + 489f, contentWidth, 152f));
    }
}
