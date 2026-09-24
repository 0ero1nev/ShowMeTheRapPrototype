using UnityEngine;

public sealed partial class ShowMeTheRapDemo
{
    // Five desk hints, separate from the legacy production tutorial. Keep the
    // old dismissed flag so existing careers do not replay completed guidance.
    private const int FirstSongProductionGuideLastStep = 4;
    private bool firstSongProductionGuideDismissed;
    private int firstSongProductionGuideStep;
    private bool firstSongGuidePointerCaptured;

    private static Rect StudioProductionRackRect() =>
        new Rect(238f, 688f, 704f, 68f);
    private static Rect StudioStoreLauncherRect() =>
        new Rect(18f, 211f, 72f, 76f);

    private static Rect FirstSongProductionGuideCardRect(bool pointsAtShop) =>
        pointsAtShop
            // The shop now lives on the left rail, so its explanation sits
            // beside it instead of below the old top-right launcher.
            ? new Rect(130f, 180f, 704f, 134f)
            // Production moved to the bottom rail. Keep the complete card
            // above the buttons and inside the 1180 x 760 studio canvas.
            : new Rect(238f, 530f, 704f, 134f);

    private bool FirstSongProductionGuidePending()
    {
        return studioTaskAccepted && briefIndex == 0 && !completedTasks[0] &&
               releaseCount == 0 && !firstSongTutorialComplete &&
               !firstSongProductionGuideDismissed;
    }

    private bool ShouldShowFirstSongProductionGuide()
    {
        return FirstSongProductionGuidePending() && stage == Stage.Brief &&
               !showingPrologue && !titleScreenOpen && !tutorialRunActive &&
               !phoneOpen && !storeOpen && !notebookOpen &&
               !microphoneInspectOpen && !cityMapOpen && !dissBattleOpen &&
               !settingsOpen && !surveyFeedbackPromptOpen &&
               !viralChallengeOpen && !feyaArrivalActive &&
               !internetEpilogueActive && !internetStudioIntroActive &&
               !MusicFileNamingOpen() && !MusicLibraryCapacityOpen();
    }

    private void AcknowledgeFirstSongProductionGuide()
    {
        if (FirstSongProductionGuidePending())
            firstSongProductionGuideDismissed = true;
    }

    private bool HandleFirstSongProductionGuideInput(Event input)
    {
        if (input == null) return false;
        var visible = ShouldShowFirstSongProductionGuide();
        if (!visible && !firstSongGuidePointerCaptured) return false;

        // Run before all hub controls. Consume the entire click, including the
        // release after the final hint, so it never also activates a shortcut.
        if (input.type == EventType.MouseDown)
        {
            if (visible && !firstSongGuidePointerCaptured && input.button == 0)
            {
                if (firstSongProductionGuideStep < FirstSongProductionGuideLastStep)
                    firstSongProductionGuideStep++;
                else
                    AcknowledgeFirstSongProductionGuide();
                SaveCareerProgress();
            }
            firstSongGuidePointerCaptured = true;
        }
        else if (input.type == EventType.MouseUp)
            firstSongGuidePointerCaptured = false;
        else if (input.type != EventType.MouseDrag &&
                 input.type != EventType.ContextClick &&
                 input.type != EventType.ScrollWheel)
            return false;

        input.Use();
        return true;
    }

    private void DrawFirstSongProductionGuide()
    {
        if (!ShouldShowFirstSongProductionGuide()) return;

        var rack = StudioProductionRackRect();
        var pointsAtShop = firstSongProductionGuideStep == 1;
        var productionStepCount = sfxSamplerUnlocked ? 5 : 4;
        var productionIndex = firstSongProductionGuideStep == 0 ? 0 :
            firstSongProductionGuideStep == 2 ? 1 :
            firstSongProductionGuideStep == 3 ? 2 : productionStepCount - 1;
        EnsureBottomBarSkin();
        Rect target;
        if (pointsAtShop)
        {
            target = StudioStoreLauncherRect();
        }
        else if (bottomBarTexture5 != null)
        {
            // Highlight the skinned button frame; content alignment remains
            // independently tied to the measured black-screen bounds.
            target = StudioProductionButtonFrameRects()[productionIndex];
        }
        else
        {
            var fallbackWidth = (rack.width - 20f -
                                 (productionStepCount - 1) * 5f) /
                                productionStepCount;
            target = new Rect(
                rack.x + 10f + productionIndex * (fallbackWidth + 5f),
                rack.y + 8f, fallbackWidth, 48f);
        }
        var oldColor = GUI.color;
        var pulse = .7f + .3f * Mathf.Sin(Time.unscaledTime * 3.5f);
        GUI.color = new Color(acid.r, acid.g, acid.b, .75f + .25f * pulse);
        var border = new Rect(target.x - 2f, target.y - 2f,
            target.width + 4f, target.height + 4f);
        GUI.DrawTexture(new Rect(border.x, border.y, border.width, 2f), whiteTexture);
        GUI.DrawTexture(new Rect(border.x, border.yMax - 2f, border.width, 2f), whiteTexture);
        GUI.DrawTexture(new Rect(border.x, border.y, 2f, border.height), whiteTexture);
        GUI.DrawTexture(new Rect(border.xMax - 2f, border.y, 2f, border.height), whiteTexture);

        if (pointsAtShop)
        {
            // The shop is on the left now. Point into its right edge so the
            // guide never crosses the window boundary.
            var tipX = Mathf.Round(target.xMax + 8f - pulse * 3f);
            var y = Mathf.Round(target.center.y);
            GUI.DrawTexture(new Rect(tipX + 10f, y - 3f,
                24f + pulse * 3f, 6f), whiteTexture);
            for (var column = 0; column < 6; column++)
                GUI.DrawTexture(new Rect(tipX + column * 2f,
                    y - 12f + column * 2f, 2f, 24f - column * 4f),
                    whiteTexture);
        }
        else
        {
            // The production rail is at the bottom. Lead down from the card
            // to the first button rather than continuing below the viewport.
            var arrowX = Mathf.Round(target.center.x);
            var guideCard = FirstSongProductionGuideCardRect(false);
            var arrowY = Mathf.Round(target.y - 10f - pulse * 4f);
            GUI.DrawTexture(new Rect(arrowX - 3f, guideCard.yMax + 8f, 6f,
                Mathf.Max(0f, arrowY - 12f - (guideCard.yMax + 8f))),
                whiteTexture);
            for (var row = 0; row < 6; row++)
                GUI.DrawTexture(new Rect(arrowX - 2f - row * 2f,
                    arrowY - row * 2f, 4f + row * 4f, 2f), whiteTexture);
        }

        var card = FirstSongProductionGuideCardRect(pointsAtShop);
        DrawBeatChassisPanel(card, true);
        GUI.color = new Color(.008f, .013f, .021f, .98f);
        GUI.DrawTexture(new Rect(card.x + 8f, card.y + 8f,
            card.width - 16f, card.height - 16f), whiteTexture);
        GUI.color = acid;
        GUI.DrawTexture(new Rect(card.x + 8f, card.y + 8f, 3f,
            card.height - 16f), whiteTexture);

        var title = new GUIStyle(beatHardwareSmallLabelStyle)
        {
            fontSize = 16,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleLeft,
            wordWrap = false,
            clipping = TextClipping.Clip,
            padding = new RectOffset(0, 0, 0, 0)
        };
        GUI.color = Color.white;
        var body = new GUIStyle(title) { fontSize = 11, fontStyle = FontStyle.Normal };
        var titleRect = new Rect(card.x + 20f, card.y + 15f, card.width - 40f, 25f);
        string titleText;
        string description;
        string detail;
        switch (firstSongProductionGuideStep)
        {
            case 0:
                titleText = SettingsText("01 · 从 BEAT 开始", "01 · START WITH A BEAT");
                description = SettingsText("你可以在这里从零制作自己的 Beat。",
                    "BUILD YOUR OWN BEAT HERE FROM SCRATCH.");
                detail = SettingsText("做好后回到工作台，继续完成整首歌。",
                    "WHEN IT IS READY, RETURN TO THE DESK TO CONTINUE YOUR SONG.");
                break;
            case 1:
                titleText = SettingsText("02 · 商店也有现成素材", "02 · OR USE READY-MADE MATERIAL");
                description = SettingsText("商店可以购买 Beat，也可以购买 Vocal。",
                    "THE SHOP SELLS BOTH BEATS AND VOCALS.");
                detail = SettingsText("购买的素材会加入作品文档，可直接用于混音。",
                    "PURCHASES GO TO YOUR MUSIC LIBRARY, READY FOR THE MIXER.");
                break;
            case 2:
                titleText = SettingsText("03 · 制作你的 VOCAL", "03 · CREATE YOUR VOCAL");
                description = SettingsText("进入「写词+录音」：先写词，再录下人声。",
                    "OPEN WRITE + REC: WRITE LYRICS, THEN RECORD YOUR VOICE.");
                detail = SettingsText("也可以跳过录音，使用商店购买的 Vocal。",
                    "OR SKIP RECORDING AND USE A VOCAL BOUGHT FROM THE SHOP.");
                break;
            case 3:
                titleText = SettingsText("04 · 混成完整歌曲", "04 · BUILD THE COMPLETE SONG");
                description = SettingsText("把 Beat 和 Vocal 放进 Mixer，调整音量与效果。",
                    "PUT THE BEAT AND VOCAL IN THE MIXER; TUNE LEVELS AND FX.");
                detail = SettingsText("混音完成后，你就拥有一首可发布的完整歌曲。",
                    "FINISH THE MIX TO CREATE A COMPLETE, RELEASE-READY SONG.");
                break;
            default:
                titleText = SettingsText("05 · 发布并完成任务", "05 · RELEASE AND COMPLETE THE JOB");
                description = SettingsText("进入「发布」，把完整歌曲发布到 UNDERGO 论坛。",
                    "OPEN RELEASE AND POST THE COMPLETE SONG TO THE UNDERGO BBS.");
                detail = SettingsText("歌曲发布成功后，本次任务才会完成。",
                    "THE JOB IS COMPLETE ONCE THE SONG IS PUBLISHED.");
                break;
        }
        while (title.fontSize > 11 && title.CalcSize(new GUIContent(titleText)).x > titleRect.width)
            title.fontSize--;
        DrawPinnedLabel(titleRect, titleText, title, acid);
        DrawPinnedLabel(new Rect(card.x + 20f, card.y + 43f, card.width - 40f, 20f),
            description, body, Color.white);

        var flow = detail;
        var flowRect = new Rect(card.x + 20f, card.y + 70f, card.width - 40f, 20f);
        while (body.fontSize > 8 && body.CalcSize(new GUIContent(flow)).x > flowRect.width)
            body.fontSize--;
        DrawPinnedLabel(flowRect, flow, body, new Color(.74f, .85f, .88f));
        DrawPinnedLabel(new Rect(card.x + 20f, card.y + 101f, card.width - 40f, 18f),
            firstSongProductionGuideStep == FirstSongProductionGuideLastStep
                ? SettingsText("点击任意区域开始创作  ·  5/5",
                    "CLICK ANYWHERE TO START CREATING  ·  5/5")
                : SettingsText($"点击任意区域继续  ·  {firstSongProductionGuideStep + 1}/5",
                    $"CLICK ANYWHERE TO CONTINUE  ·  {firstSongProductionGuideStep + 1}/5"),
            body, acid);
        GUI.color = oldColor;
    }
}
