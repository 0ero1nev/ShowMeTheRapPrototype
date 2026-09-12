using UnityEngine;

public sealed partial class ShowMeTheRapDemo
{
    private bool beatKeyboardGuideDismissed;
    private bool beatKeyboardGuidePointerCaptured;
    private bool beatRecordingGuideCompleted;
    private bool beatStopRecordingGuideCompleted;
    private bool beatMelodyGuideCompleted;
    private bool beatMelodyRecordingGuideCompleted;
    private bool beatMelodyStopRecordingGuideCompleted;
    private bool beatSoundGuideCompleted;
    private bool beatSampleGuideCompleted;
    private const int BeatStopGuideMinimumHits = 4;
    private const float BeatStopGuideDelaySeconds = 3f;
    private const int BeatMelodyStopGuideMinimumNotes = 4;
    private const float BeatMelodyStopGuideDelaySeconds = 3f;

    private bool ShouldShowBeatKeyboardGuide()
    {
        return !beatKeyboardGuideDismissed && BeatGuidePageAvailable();
    }

    private bool BeatGuidePageAvailable()
    {
        return stage == Stage.Beat &&
               !showingPrologue && !titleScreenOpen && !tutorialRunActive &&
               !BackboardBeatArrangementLocked && !phoneOpen && !storeOpen &&
               !settingsOpen && !customMelodyRecorderOpen && !notebookOpen &&
               !microphoneInspectOpen && !cityMapOpen && !dissBattleOpen &&
               !surveyFeedbackPromptOpen && !viralChallengeOpen &&
               !MusicFileNamingOpen() && !MusicLibraryCapacityOpen();
    }

    private bool ShouldShowBeatRecordingGuide()
    {
        return beatKeyboardGuideDismissed && !beatRecordingGuideCompleted &&
               !beatboxMode && !melodyPadMode && BeatGuidePageAvailable();
    }

    private void CompleteBeatRecordingGuide()
    {
        // Complete only after the real drum recorder has successfully started.
        // Previewing keys and dismissing the first card must not skip this step.
        if (stage != Stage.Beat || !beatboxMode || beatRecordingGuideCompleted) return;
        beatKeyboardGuideDismissed = true;
        beatRecordingGuideCompleted = true;
        SaveCareerProgress();
    }

    private bool ShouldShowBeatStopRecordingGuide()
    {
        if (beatStopRecordingGuideCompleted || !beatRecordingGuideCompleted ||
            !beatboxMode || melodyPadMode || !BeatGuidePageAvailable() ||
            beatEvents.Count < BeatStopGuideMinimumHits)
            return false;
        // Time starts at the first recorded hit, not at the REC click. Using
        // this take's events also resets the delay correctly on a fresh take.
        var sinceFirstHit = Time.unscaledTime - beatPadStartTime - beatEvents[0].time;
        return sinceFirstHit >= BeatStopGuideDelaySeconds;
    }

    private void CompleteBeatStopRecordingGuide()
    {
        // Called only after stopping and converting a nonempty take. A player
        // who finishes before the hint appears has already learned this step.
        if (beatboxMode || beatEvents.Count == 0 || beatStopRecordingGuideCompleted) return;
        beatStopRecordingGuideCompleted = true;
        SaveCareerProgress();
    }

    private void AcknowledgeBeatKeyboardGuide()
    {
        if (!ShouldShowBeatKeyboardGuide()) return;
        beatKeyboardGuideDismissed = true;
        SaveCareerProgress();
    }

    private bool ShouldShowBeatMelodyGuide()
    {
        return beatStopRecordingGuideCompleted && !beatMelodyGuideCompleted &&
               !beatboxMode && !melodyPadMode && BeatGuidePageAvailable();
    }

    private void CompleteBeatMelodyGuide()
    {
        // Only a melody note played after finishing the drums acknowledges this
        // step. A note played while recording melody also demonstrates the keys.
        if (!beatStopRecordingGuideCompleted || beatMelodyGuideCompleted ||
            beatboxMode || !BeatGuidePageAvailable()) return;
        beatMelodyGuideCompleted = true;
        SaveCareerProgress();
    }

    private bool ShouldShowBeatMelodyRecordingGuide()
    {
        return beatStopRecordingGuideCompleted && beatMelodyGuideCompleted &&
               !beatMelodyRecordingGuideCompleted && !beatboxMode &&
               !melodyPadMode && BeatGuidePageAvailable();
    }

    private void CompleteBeatMelodyRecordingGuide()
    {
        // Only a successfully started melody recorder completes this step.
        // Starting it before previewing a note also demonstrates the button.
        if (stage != Stage.Beat || !melodyPadMode ||
            !beatStopRecordingGuideCompleted || beatMelodyRecordingGuideCompleted) return;
        beatMelodyRecordingGuideCompleted = true;
        SaveCareerProgress();
    }

    private bool ShouldShowBeatMelodyStopRecordingGuide()
    {
        if (beatMelodyStopRecordingGuideCompleted || !beatMelodyRecordingGuideCompleted ||
            !melodyPadMode || beatboxMode || !BeatGuidePageAvailable() ||
            melodyPadEvents.Count < BeatMelodyStopGuideMinimumNotes) return false;
        // Wait for actual playing, not time spent idle after clicking REC.
        var sinceFirstNote = Time.unscaledTime - melodyPadStartTime - melodyPadEvents[0].time;
        return sinceFirstNote >= BeatMelodyStopGuideDelaySeconds;
    }

    private void CompleteBeatMelodyStopRecordingGuide()
    {
        // Only called after the stopped take has been converted to panel notes.
        // Empty takes leave the instruction available on the next recording.
        if (melodyPadMode || melodyPadEvents.Count == 0 ||
            !beatMelodyRecordingGuideCompleted || beatMelodyStopRecordingGuideCompleted) return;
        beatMelodyStopRecordingGuideCompleted = true;
        SaveCareerProgress();
    }

    private bool ShouldShowBeatSoundGuide()
    {
        return beatMelodyStopRecordingGuideCompleted && !beatSoundGuideCompleted &&
               !beatboxMode && !melodyPadMode && BeatGuidePageAvailable();
    }

    private void AcknowledgeBeatSoundGuide()
    {
        // A real KIT or MELODY knob click acknowledges discovery even if another
        // sound has not been unlocked. Never change unlocks or music here.
        if (!ShouldShowBeatSoundGuide()) return;
        beatSoundGuideCompleted = true;
        SaveCareerProgress();
    }

    private bool ShouldShowBeatSampleGuide()
    {
        // Show this immediately on the first Beat-page visit after the
        // sampler discovery. It must not wait behind the older Beat tutorial
        // chain because STREET STORY explicitly requires a personal sample.
        return CanUseSampleSoundMachine() && !beatSampleGuideCompleted &&
               !beatboxMode && !melodyPadMode && BeatGuidePageAvailable();
    }

    private void AcknowledgeBeatSampleGuide()
    {
        // Opening the sampler is the taught action; recording a sample is optional.
        if (!ShouldShowBeatSampleGuide()) return;
        beatSampleGuideCompleted = true;
        SaveCareerProgress();
    }

    private bool HandleBeatKeyboardGuideInput(Event input)
    {
        if (input == null) return false;
        var sampleGuideVisible = ShouldShowBeatSampleGuide();
        // SAMPLE SOUND is drawn before the older guide chain after its unlock,
        // so it also owns input priority without mutating the saved state of
        // those earlier guides.
        var visible = !sampleGuideVisible && ShouldShowBeatKeyboardGuide();
        var overRecordingCard = (ShouldShowBeatRecordingGuide() || ShouldShowBeatStopRecordingGuide()) &&
                                BeatRecordingGuideCardRect().Contains(input.mousePosition);
        var overMelodyCard = ShouldShowBeatMelodyGuide() &&
                             BeatMelodyGuideCardRect().Contains(input.mousePosition);
        var overMelodyRecordingCard = (ShouldShowBeatMelodyRecordingGuide() ||
                                      ShouldShowBeatMelodyStopRecordingGuide()) &&
                                     BeatMelodyRecordingGuideCardRect().Contains(input.mousePosition);
        var overSoundCard = ShouldShowBeatSoundGuide() &&
                            BeatSoundGuideCardRect().Contains(input.mousePosition);
        var overSampleCard = sampleGuideVisible &&
                             BeatSampleGuideCardRect().Contains(input.mousePosition);
        if (!visible && !overRecordingCard && !overMelodyCard && !overMelodyRecordingCard &&
            !overSoundCard && !overSampleCard && !beatKeyboardGuidePointerCaptured) return false;

        // Consume both halves of the dismissing click before any page control
        // sees it. Follow-up cards shield only their own text, never the record
        // buttons. Keyboard performance is left to the normal pad handlers.
        if (input.type == EventType.MouseDown)
        {
            if (visible && !beatKeyboardGuidePointerCaptured && input.button == 0)
                AcknowledgeBeatKeyboardGuide();
            beatKeyboardGuidePointerCaptured = true;
        }
        else if (input.type == EventType.MouseUp)
            beatKeyboardGuidePointerCaptured = false;
        else if (input.type != EventType.MouseDrag &&
                 input.type != EventType.ContextClick &&
                 input.type != EventType.ScrollWheel)
            return false;

        input.Use();
        return true;
    }

    private void DrawBeatKeyboardGuide()
    {
        if (ShouldShowBeatSampleGuide())
        {
            DrawBeatRecordButtonGuide(BeatSampleSoundButtonRect(),
                BeatSampleGuideCardRect(), "beat.guide.sample_heading",
                "beat.guide.sample_instruction", beatRose);
            return;
        }
        if (ShouldShowBeatSoundGuide())
        {
            var soundCard = BeatSoundGuideCardRect();
            DrawBeatRecordButtonGuide(BeatKitSoundControlRect(), soundCard,
                "beat.guide.sound_heading", "beat.guide.sound_instruction", beatIce);
            DrawBeatGuideTargetArrow(BeatMelodySoundControlRect(), soundCard, beatIce);
            return;
        }
        if (ShouldShowBeatMelodyStopRecordingGuide())
        {
            DrawBeatRecordButtonGuide(BeatMelodyRecordButtonRect(),
                BeatMelodyRecordingGuideCardRect(), "beat.guide.melody_stop_heading",
                "beat.guide.melody_stop_instruction", beatIce);
            return;
        }
        if (ShouldShowBeatMelodyRecordingGuide())
        {
            DrawBeatRecordButtonGuide(BeatMelodyRecordButtonRect(),
                BeatMelodyRecordingGuideCardRect(), "beat.guide.melody_record_heading",
                "beat.guide.melody_record_instruction", beatIce);
            return;
        }
        if (ShouldShowBeatMelodyGuide())
        {
            DrawBeatMelodyGuide();
            return;
        }
        if (ShouldShowBeatStopRecordingGuide())
        {
            DrawBeatRecordingGuide(true);
            return;
        }
        if (ShouldShowBeatRecordingGuide())
        {
            DrawBeatRecordingGuide(false);
            return;
        }
        if (!ShouldShowBeatKeyboardGuide()) return;
        var oldColor = GUI.color;
        GUI.color = new Color(0f, 0f, 0f, .58f);
        GUI.DrawTexture(new Rect(0f, 0f, 1180f, 708f), whiteTexture);

        // Root production coordinates, outside the page's GUILayout area.
        // Keep the card centered on the same 1180 x 708 canvas at any scale.
        var card = new Rect(290f, 228f, 600f, 252f);
        DrawBeatChassisPanel(card, true);
        GUI.color = new Color(.012f, .016f, .028f, 1f);
        GUI.DrawTexture(new Rect(card.x + 8f, card.y + 8f,
            card.width - 16f, card.height - 16f), whiteTexture);
        GUI.color = acid;
        GUI.DrawTexture(new Rect(card.x + 26f, card.y + 24f, 4f, 27f), whiteTexture);

        var title = new GUIStyle(beatHardwareSmallLabelStyle)
        {
            alignment = TextAnchor.MiddleLeft,
            fontSize = 22,
            fontStyle = FontStyle.Bold,
            wordWrap = false,
            clipping = TextClipping.Clip,
            padding = new RectOffset(0, 0, 0, 0)
        };
        DrawPinnedLabel(new Rect(card.x + 42f, card.y + 20f, 528f, 35f),
            Loc("beat.guide.heading"), title, Color.white);

        DrawBeatKeyboardGuideRow(new Rect(card.x + 26f, card.y + 74f, 548f, 50f),
            "JKL", Loc("beat.guide.drums"), beatRose, title);
        DrawBeatKeyboardGuideRow(new Rect(card.x + 26f, card.y + 134f, 548f, 50f),
            "12345", Loc("beat.guide.melody"), beatIce, title);

        var footer = new GUIStyle(title)
        {
            fontSize = 14,
            fontStyle = FontStyle.Normal,
            alignment = TextAnchor.MiddleCenter
        };
        DrawPinnedLabel(new Rect(card.x + 26f, card.y + 207f, 548f, 24f),
            Loc("beat.guide.dismiss"), footer, new Color(.74f, .80f, .86f));
        GUI.color = oldColor;
    }

    private static Rect BeatRecordingGuideCardRect()
    {
        var target = BeatDrumRecordButtonRect();
        return new Rect(Mathf.Max(24f, target.center.x - 125f),
            target.y - 144f, 420f, 108f);
    }

    private void DrawBeatRecordingGuide(bool stopping)
    {
        DrawBeatRecordButtonGuide(BeatDrumRecordButtonRect(), BeatRecordingGuideCardRect(),
            stopping ? "beat.guide.stop_heading" : "beat.guide.record_heading",
            stopping ? "beat.guide.stop_instruction" : "beat.guide.record_instruction", acid);
    }

    private static Rect BeatMelodyRecordingGuideCardRect()
    {
        var target = BeatMelodyRecordButtonRect();
        return new Rect(target.center.x - 210f, target.y - 144f, 420f, 108f);
    }

    private static Rect BeatSoundGuideCardRect()
    {
        var kit = BeatKitSoundControlRect();
        var melody = BeatMelodySoundControlRect();
        return new Rect((kit.center.x + melody.center.x) * .5f - 230f,
            kit.y - 144f, 460f, 108f);
    }

    private static Rect BeatSampleGuideCardRect()
    {
        var target = BeatSampleSoundButtonRect();
        // The sampler now lives on the top rail, so place its explanation
        // below the button and leave the actual click target unobstructed.
        return new Rect(Mathf.Clamp(target.center.x - 210f, 24f, 736f),
            target.yMax + 22f, 420f, 108f);
    }

    private void DrawBeatRecordButtonGuide(Rect target, Rect card,
        string headingKey, string instructionKey, Color accent)
    {
        var oldColor = GUI.color;
        DrawBeatChassisPanel(card, true);
        GUI.color = new Color(.012f, .016f, .028f, 1f);
        GUI.DrawTexture(new Rect(card.x + 8f, card.y + 8f,
            card.width - 16f, card.height - 16f), whiteTexture);

        GUI.color = Color.white;
        var title = new GUIStyle(beatHardwareSmallLabelStyle)
        {
            alignment = TextAnchor.MiddleLeft,
            fontSize = 16,
            fontStyle = FontStyle.Bold,
            padding = new RectOffset(0, 0, 0, 0)
        };
        DrawPinnedLabel(new Rect(card.x + 20f, card.y + 14f, card.width - 40f, 24f),
            Loc(headingKey), title, accent);
        var copy = new GUIStyle(title) { fontSize = 19, wordWrap = true };
        DrawPinnedLabel(new Rect(card.x + 20f, card.y + 42f, card.width - 40f, 52f),
            Loc(instructionKey), copy, Color.white);
        DrawBeatGuideTargetArrow(target, card, accent);
        GUI.color = oldColor;
    }

    private void DrawBeatGuideTargetArrow(Rect target, Rect card, Color accent)
    {
        var oldColor = GUI.color;
        // Share geometry with the exact control being taught. Leave it usable.
        GUI.color = new Color(accent.r, accent.g, accent.b,
            .78f + .18f * Mathf.Sin(Time.unscaledTime * 4f));
        DrawOutline(new Rect(target.x - 4f, target.y - 4f,
            target.width + 8f, target.height + 8f), 2f);
        var arrowX = Mathf.Round(target.center.x);
        if (card.center.y < target.center.y)
        {
            var tipY = Mathf.Round(target.y - 8f);
            GUI.DrawTexture(new Rect(arrowX - 3f, card.yMax + 6f, 6f,
                Mathf.Max(0f, tipY - 10f - (card.yMax + 6f))), whiteTexture);
            for (var row = 0; row < 6; row++)
                GUI.DrawTexture(new Rect(arrowX - 12f + row * 2f,
                    tipY - 12f + row * 2f, 24f - row * 4f, 2f), whiteTexture);
        }
        else
        {
            var tipY = Mathf.Round(target.yMax + 8f);
            for (var row = 0; row < 6; row++)
                GUI.DrawTexture(new Rect(arrowX - 2f - row * 2f,
                    tipY + row * 2f, 4f + row * 4f, 2f), whiteTexture);
            var lineY = tipY + 12f;
            GUI.DrawTexture(new Rect(arrowX - 3f, lineY, 6f,
                Mathf.Max(0f, card.y - 6f - lineY)), whiteTexture);
        }
        GUI.color = oldColor;
    }

    private static Rect BeatMelodyGuideCardRect()
    {
        var panel = BeatPlateRect(1026f, 294f, 632f, 456f);
        return new Rect(panel.x + 16f, panel.center.y - 66f, panel.width - 32f, 132f);
    }

    private void DrawBeatMelodyGuide()
    {
        var oldColor = GUI.color;
        var panel = BeatPlateRect(1026f, 294f, 632f, 456f);
        var card = BeatMelodyGuideCardRect();
        GUI.color = new Color(beatIce.r, beatIce.g, beatIce.b, .84f);
        DrawOutline(new Rect(panel.x - 2f, panel.y - 2f,
            panel.width + 4f, panel.height + 4f), 2f);
        DrawBeatChassisPanel(card, true);
        GUI.color = new Color(.012f, .016f, .028f, 1f);
        GUI.DrawTexture(new Rect(card.x + 8f, card.y + 8f,
            card.width - 16f, card.height - 16f), whiteTexture);
        GUI.color = Color.white;
        var style = new GUIStyle(beatHardwareSmallLabelStyle)
        {
            fontSize = 20,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleCenter,
            wordWrap = true,
            padding = new RectOffset(0, 0, 0, 0)
        };
        DrawPinnedLabel(new Rect(card.x + 18f, card.y + 14f,
            card.width - 36f, 46f), Loc("beat.guide.find_melody"), style, beatIce);
        DrawBeatKeyboardGuideKeys(new Rect(card.center.x - 120f, card.y + 67f,
            240f, 50f), "12345", beatIce, style);
        GUI.color = oldColor;
    }

    private void DrawBeatKeyboardGuideRow(Rect row, string keys,
        string label, Color accent, GUIStyle style)
    {
        GUI.color = new Color(accent.r, accent.g, accent.b, .07f);
        GUI.DrawTexture(row, whiteTexture);
        DrawBeatKeyboardGuideKeys(row, keys, accent, style);
        DrawPinnedLabel(new Rect(row.x + 282f, row.y, row.width - 296f, row.height),
            label, style, accent);
    }

    private void DrawBeatKeyboardGuideKeys(Rect row, string keys,
        Color accent, GUIStyle style)
    {
        var keyStyle = new GUIStyle(style)
        {
            fontSize = 23,
            alignment = TextAnchor.MiddleCenter
        };
        for (var index = 0; index < keys.Length; index++)
        {
            var key = new Rect(row.x + 8f + index * 48f, row.y + 5f, 40f, 38f);
            GUI.color = new Color(accent.r, accent.g, accent.b, .26f);
            GUI.DrawTexture(new Rect(key.x, key.y + 4f, key.width, key.height), whiteTexture);
            GUI.color = new Color(.04f, .05f, .08f);
            GUI.DrawTexture(key, whiteTexture);
            GUI.color = accent;
            DrawOutline(key, 1f);
            DrawPinnedLabel(key, keys[index].ToString(), keyStyle, accent);
        }
    }
}
