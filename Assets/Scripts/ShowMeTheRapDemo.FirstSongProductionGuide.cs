using UnityEngine;

public sealed partial class ShowMeTheRapDemo
{
    // Two desk hints, separate from the legacy production tutorial. Keep the
    // old dismissed flag so existing careers do not replay completed guidance.
    private bool firstSongProductionGuideDismissed;
    private int firstSongProductionGuideStep;
    private bool firstSongGuidePointerCaptured;

    private static Rect StudioProductionRackRect() => new Rect(626f, 122f, 340f, 68f);
    private static Rect StudioStoreLauncherRect() => new Rect(978f, ChapterOneHubLauncherY, 88f, 92f);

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
            // Approach the shop from its lower left, clear of the task card
            // immediately underneath it and the production buttons to its left.
            var x = Mathf.Round(target.x - 6f - pulse * 4f);
            var y = Mathf.Round(target.yMax - 20f + pulse * 4f);
            for (var pixel = 0; pixel < 16; pixel++)
                GUI.DrawTexture(new Rect(x - pixel * 2f, y + pixel * 2f, 5f, 5f), whiteTexture);
            GUI.DrawTexture(new Rect(x - 15f, y, 20f, 4f), whiteTexture);
            GUI.DrawTexture(new Rect(x + 1f, y, 4f, 20f), whiteTexture);
        }
        else
        {
            var arrowX = Mathf.Round(target.center.x);
            var arrowY = Mathf.Round(target.yMax + 10f + pulse * 5f);
            for (var row = 0; row < 6; row++)
                GUI.DrawTexture(new Rect(arrowX - 2f - row * 2f,
                    arrowY + row * 2f, 4f + row * 4f, 2f), whiteTexture);
            GUI.DrawTexture(new Rect(arrowX - 3f, arrowY + 12f, 6f, 24f), whiteTexture);
        }

        var card = new Rect(rack.x, rack.yMax + 52f, rack.width, 134f);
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
