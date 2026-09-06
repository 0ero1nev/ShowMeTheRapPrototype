using UnityEngine;

public sealed partial class ShowMeTheRapDemo
{
    private bool dreamStyleGuidePointerCaptured;

    private bool DreamStyleGuidePending()
    {
        return studioTaskAccepted && briefIndex == 2 &&
               completedTasks != null && completedTasks.Length > 2 &&
               !completedTasks[2] &&
               !DemoPreferences.LoadDreamStyleGuideDismissed();
    }

    private bool ShouldShowDreamStyleGuide()
    {
        return DreamStyleGuidePending() && stage == Stage.Brief &&
               !showingPrologue && !titleScreenOpen && !tutorialRunActive &&
               !phoneOpen && !storeOpen && !notebookOpen &&
               !microphoneInspectOpen && !cityMapOpen && !dissBattleOpen &&
               !settingsOpen && !surveyFeedbackPromptOpen &&
               !viralChallengeOpen && !feyaArrivalActive &&
               !internetEpilogueActive && !internetStudioIntroActive &&
               !MusicFileNamingOpen() && !MusicLibraryCapacityOpen();
    }

    private void AcknowledgeDreamStyleGuide()
    {
        if (!DreamStyleGuidePending()) return;
        DemoPreferences.MarkDreamStyleGuideDismissed();
        status = SettingsText(
            "风格要求已记录 · 去商店查看素材的风格标签",
            "STYLE REQUIREMENT SAVED · CHECK STYLE TAGS IN THE SHOP");
    }

    private bool HandleDreamStyleGuideInput(Event input)
    {
        if (input == null) return false;
        var visible = ShouldShowDreamStyleGuide();
        if (!visible && !dreamStyleGuidePointerCaptured) return false;

        if (input.type == EventType.MouseDown)
        {
            if (visible && !dreamStyleGuidePointerCaptured && input.button == 0)
                AcknowledgeDreamStyleGuide();
            dreamStyleGuidePointerCaptured = true;
        }
        else if (input.type == EventType.MouseUp)
            dreamStyleGuidePointerCaptured = false;
        else if (input.type != EventType.MouseDrag &&
                 input.type != EventType.ContextClick &&
                 input.type != EventType.ScrollWheel)
            return false;

        input.Use();
        return true;
    }

    private void DrawDreamStyleGuide()
    {
        if (!ShouldShowDreamStyleGuide()) return;

        GUI.color = new Color(0f, 0f, 0f, .72f);
        GUI.DrawTexture(new Rect(0f, 0f, 1180f, 760f), whiteTexture);

        var card = new Rect(286f, 218f, 608f, 282f);
        DrawBeatChassisPanel(card, true);
        var screen = new Rect(card.x + 10f, card.y + 10f,
            card.width - 20f, card.height - 20f);
        GUI.color = new Color(.006f, .011f, .019f, .99f);
        GUI.DrawTexture(screen, whiteTexture);
        GUI.color = acid;
        GUI.DrawTexture(new Rect(screen.x, screen.y, 4f, screen.height),
            whiteTexture);

        var title = new GUIStyle(beatHardwareSmallLabelStyle)
        {
            fontSize = 20,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleLeft,
            wordWrap = false,
            clipping = TextClipping.Clip,
            padding = new RectOffset(0, 0, 0, 0)
        };
        var body = new GUIStyle(title)
        {
            fontSize = 14,
            fontStyle = FontStyle.Normal,
            wordWrap = true,
            alignment = TextAnchor.UpperLeft
        };
        var foot = new GUIStyle(title)
        {
            fontSize = 11,
            alignment = TextAnchor.MiddleRight
        };

        GUI.color = Color.white;
        DrawPinnedLabel(new Rect(screen.x + 24f, screen.y + 18f,
                screen.width - 48f, 34f),
            SettingsText("【风格要求】", "【STYLE REQUIREMENT】"),
            title, acid);
        DrawPinnedLabel(new Rect(screen.x + 24f, screen.y + 67f,
                screen.width - 48f, 154f),
            SettingsText(
                "部分任务会指定歌曲风格。\n\n购买素材时，可以查看它的「风格标签」。\n\n使用符合要求的 Beat 和 Vocal，会让歌曲更接近目标风格。",
                "SOME JOBS REQUIRE A SPECIFIC SONG STYLE.\n\nCHECK AN ASSET'S STYLE TAG BEFORE BUYING IT.\n\nMATCHING BEATS AND VOCALS BRING THE SONG CLOSER TO THE TARGET STYLE."),
            body, Color.white);
        DrawPinnedLabel(new Rect(screen.x + 24f, screen.yMax - 31f,
                screen.width - 48f, 18f),
            SettingsText("点击任意区域继续", "CLICK ANYWHERE TO CONTINUE"),
            foot, beatIce);
        GUI.color = Color.white;
    }
}
