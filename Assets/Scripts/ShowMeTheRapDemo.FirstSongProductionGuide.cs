using UnityEngine;

public sealed partial class ShowMeTheRapDemo
{
    // Two desk hints, separate from the legacy production tutorial. Keep the
    // old dismissed flag so existing careers do not replay completed guidance.
    private bool firstSongProductionGuideDismissed;
    private int firstSongProductionGuideStep;
    private bool firstSongGuidePointerCaptured;

    private static Rect StudioProductionRackRect() =>
        new Rect(238f, 688f, 704f, 68f);
    private static Rect StudioStoreLauncherRect() =>
        new Rect(18f, 211f, 72f, 76f);

    private static Rect FirstSongProductionGuideCardRect(bool shopStep) =>
        shopStep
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
                if (firstSongProductionGuideStep == 0)
                    firstSongProductionGuideStep = 1;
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
        var shopStep = firstSongProductionGuideStep == 1;
        var target = shopStep ? StudioStoreLauncherRect() :
            new Rect(rack.x + 10f, rack.y + 8f, (rack.width - 35f) / 4f, 48f);
        var oldColor = GUI.color;
        var pulse = .7f + .3f * Mathf.Sin(Time.unscaledTime * 3.5f);
        GUI.color = new Color(acid.r, acid.g, acid.b, .75f + .25f * pulse);
        var border = new Rect(target.x - 2f, target.y - 2f,
            target.width + 4f, target.height + 4f);
        GUI.DrawTexture(new Rect(border.x, border.y, border.width, 2f), whiteTexture);
        GUI.DrawTexture(new Rect(border.x, border.yMax - 2f, border.width, 2f), whiteTexture);
        GUI.DrawTexture(new Rect(border.x, border.y, 2f, border.height), whiteTexture);
        GUI.DrawTexture(new Rect(border.xMax - 2f, border.y, 2f, border.height), whiteTexture);

        if (shopStep)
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

        var card = FirstSongProductionGuideCardRect(shopStep);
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
        var titleText = shopStep
            ? SettingsText("商店 · 素材与装备", "SHOP · BEATS & GEAR")
            : SettingsText("点击开始制作第一首歌", "START YOUR FIRST SONG");
        while (title.fontSize > 11 && title.CalcSize(new GUIContent(titleText)).x > titleRect.width)
            title.fontSize--;
        DrawPinnedLabel(titleRect, titleText, title, acid);
        DrawPinnedLabel(new Rect(card.x + 20f, card.y + 43f, card.width - 40f, 20f),
            shopStep ? SettingsText("可以从商店购买 Beat 素材，", "BUY BEAT MATERIALS FROM THE SHOP,")
                : SettingsText("这里是歌曲制作区域", "THIS IS YOUR SONG PRODUCTION AREA"),
            body, Color.white);

        var flow = shopStep ? SettingsText("或者道具装备。", "OR PICK UP ITEMS AND EQUIPMENT.") :
            SettingsText("制作 Beat → 写词录音 → 混音 → 发布",
                "MAKE BEAT → WRITE + REC → MIX → RELEASE");
        var flowRect = new Rect(card.x + 20f, card.y + 70f, card.width - 40f, 20f);
        while (body.fontSize > 8 && body.CalcSize(new GUIContent(flow)).x > flowRect.width)
            body.fontSize--;
        DrawPinnedLabel(flowRect, flow, body, new Color(.74f, .85f, .88f));
        DrawPinnedLabel(new Rect(card.x + 20f, card.y + 101f, card.width - 40f, 18f),
            shopStep ? SettingsText("点击任意区域结束引导  ·  2/2", "CLICK ANYWHERE TO FINISH  ·  2/2")
                : SettingsText("点击任意区域继续  ·  1/2", "CLICK ANYWHERE TO CONTINUE  ·  1/2"),
            body, acid);
        GUI.color = oldColor;
    }
}
