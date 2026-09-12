using System.Collections.Generic;
using UnityEngine;

public sealed partial class ShowMeTheRapDemo
{
    private static readonly Vector2 FeyaStudioDefaultPosition =
        new Vector2(851f, 275f);
    private const float FeyaStudioBodyWidth = 210f;
    private const float FeyaStudioBodyHeight = 280f;
    private static readonly float[] FeyaSmokingFrameEndTimes =
    {
        2f, 2.35f, 2.65f, 3.1f, 3.7f, 4.15f, 4.9f, 6.4f
    };
    private bool feyaStudioVisitPresent;
    private bool feyaStudioVisitDialogueActive;
    private bool feyaStudioFirstVisitComplete;
    private bool feyaStudioVisitConversationComplete;
    private int feyaStudioVisitDefinitionIndex = -1;
    private int feyaStudioVisitPreviousDefinitionIndex = -1;
    private int feyaStudioVisitLineIndex;
    private float feyaStudioVisitLineStartedAt;
    private int feyaStudioVisitLastVisibleCount;
    private bool feyaStudioVisitWasInChapterTwoStudio;
    private Vector2 feyaStudioVisitPosition = FeyaStudioDefaultPosition;
    private bool feyaStudioVisitPositionCustomized;
    private bool feyaStudioVisitPointerDown;
    private bool feyaStudioVisitDragging;
    private Vector2 feyaStudioVisitDragStartPointer;
    private Vector2 feyaStudioVisitDragStartPosition;

    private FeyaStudioVisitDefinition CurrentFeyaStudioVisit()
    {
        return feyaStudioVisitDefinitionIndex >= 0 &&
               feyaStudioVisitDefinitionIndex < FeyaStudioVisitDialogue.All.Length
            ? FeyaStudioVisitDialogue.All[feyaStudioVisitDefinitionIndex]
            : null;
    }

    private void TryRollFeyaStudioVisitOnEntry()
    {
        TryRollFeyaStudioVisitOnEntry(Random.value, Random.value);
    }

    private void TryRollFeyaStudioVisitOnEntry(float appearanceRoll,
        float dialogueRoll)
    {
        StopFeyaStudioVisitPreview();
        feyaStudioVisitPresent = false;
        feyaStudioVisitDialogueActive = false;
        feyaStudioVisitConversationComplete = false;
        feyaStudioVisitDefinitionIndex = -1;
        feyaStudioVisitLineIndex = 0;
        feyaStudioVisitPointerDown = false;
        feyaStudioVisitDragging = false;

        var chapterTwoUnlocked = storyFlags.producerArrivalComplete &&
                                 internetDistrictStoryUnlocked;
        if (!FeyaStudioVisitDialogue.ShouldAppear(chapterTwoUnlocked,
                internetStudioActive, feyaStudioFirstVisitComplete,
                appearanceRoll)) return;

        EnsureFirstChapterMusicLibrary();
        feyaStudioVisitDefinitionIndex = FeyaStudioVisitDialogue.PickDefinition(
            feyaStudioFirstVisitComplete,
            feyaStudioVisitPreviousDefinitionIndex,
            index => FindMusicFile(
                FeyaStudioVisitDialogue.All[index].beatId) != null,
            dialogueRoll);
        feyaStudioVisitPreviousDefinitionIndex =
            feyaStudioVisitDefinitionIndex;
        feyaStudioVisitPresent = true;
        SaveCareerProgress();
    }

    private void UpdateFeyaStudioVisitEntryBoundary()
    {
        var inChapterTwoStudio = !showingPrologue && !titleScreenOpen &&
                                 stage == Stage.Brief &&
                                 internetStudioActive &&
                                 !livehouseActive && !recordStoreOpen &&
                                 !viralChallengeOpen;
        if (!inChapterTwoStudio)
        {
            feyaStudioVisitWasInChapterTwoStudio = false;
            return;
        }
        if (feyaStudioVisitWasInChapterTwoStudio) return;
        feyaStudioVisitWasInChapterTwoStudio = true;
        TryRollFeyaStudioVisitOnEntry();
    }

    private void DrawFeyaStudioVisitCharacter(bool blocked)
    {
        if (!feyaStudioVisitPresent || !internetStudioActive ||
            feyaStudioVisitDialogueActive) return;

        var bob = Mathf.Round(Mathf.Sin(Time.unscaledTime * 1.42f) * 2f);
        // Each authored frame is 384 x 512. Keep that 3:4 ratio so the
        // character is not squeezed when it is drawn in the room.
        var body = new Rect(feyaStudioVisitPosition.x,
            feyaStudioVisitPosition.y + bob, FeyaStudioBodyWidth,
            FeyaStudioBodyHeight);
        var hovered = !blocked && body.Contains(Event.current.mousePosition);
        if (hovered)
        {
            GUI.color = new Color(beatRose.r, beatRose.g, beatRose.b, .11f);
            GUI.DrawTexture(new Rect(body.x - 12f, body.y - 10f,
                body.width + 24f, body.height + 20f), whiteTexture);
        }

        if (feyaSmokingIdleFramesTexture != null)
        {
            DrawFeyaSmokingAnimation(body);
        }
        else if (feyaHalfBodyTexture != null)
        {
            GUI.color = Color.white;
            GUI.DrawTexture(body, feyaHalfBodyTexture,
                ScaleMode.StretchToFill, true);
        }
        else
        {
            GUI.color = new Color(.065f, .025f, .10f, .97f);
            GUI.DrawTexture(body, whiteTexture);
            GUI.color = beatRose;
            GUI.Label(body, "FEYA", titleStyle);
        }
        var label = new Rect(body.x + 28f, body.y - 20f,
            body.width - 56f, 22f);
        var labelStyle = new GUIStyle(phoneNavStyle)
        {
            alignment = TextAnchor.MiddleCenter,
            fontSize = 11,
            fontStyle = FontStyle.Bold
        };
        labelStyle.normal.textColor = hovered ? Color.white : beatRose;
        GUI.Label(label, hovered
            ? feyaStudioVisitConversationComplete
                ? SettingsText("拖动移动", "DRAG TO MOVE")
                : SettingsText("拖动移动 · 点击交谈", "DRAG · CLICK TO TALK")
            : feyaStudioVisitConversationComplete
                ? SettingsText("FEYA · 在听", "FEYA · LISTENING")
                : SettingsText("FEYA · ……", "FEYA · ..."), labelStyle);
        GUI.color = Color.white;

        if (blocked)
        {
            feyaStudioVisitPointerDown = false;
            feyaStudioVisitDragging = false;
            return;
        }
        UseHandCursor(body);
        HandleFeyaStudioVisitDrag(body);
    }

    private void HandleFeyaStudioVisitDrag(Rect body)
    {
        var input = Event.current;
        if (input == null) return;
        if (input.type == EventType.MouseDown && input.button == 0 &&
            body.Contains(input.mousePosition))
        {
            feyaStudioVisitPointerDown = true;
            feyaStudioVisitDragging = false;
            feyaStudioVisitDragStartPointer = input.mousePosition;
            feyaStudioVisitDragStartPosition = feyaStudioVisitPosition;
            input.Use();
            return;
        }

        if (!feyaStudioVisitPointerDown || input.button != 0) return;
        if (input.type == EventType.MouseDrag)
        {
            var delta = input.mousePosition - feyaStudioVisitDragStartPointer;
            if (!feyaStudioVisitDragging && delta.sqrMagnitude >= 16f)
                feyaStudioVisitDragging = true;
            if (feyaStudioVisitDragging)
            {
                feyaStudioVisitPosition = ClampFeyaStudioVisitPosition(
                    feyaStudioVisitDragStartPosition + delta);
                feyaStudioVisitPositionCustomized = true;
            }
            input.Use();
            return;
        }

        if (input.type != EventType.MouseUp) return;
        var dragged = feyaStudioVisitDragging;
        feyaStudioVisitPointerDown = false;
        feyaStudioVisitDragging = false;
        if (dragged)
            SaveCareerProgress();
        else if (!feyaStudioVisitConversationComplete &&
                 body.Contains(input.mousePosition))
            BeginFeyaStudioVisitDialogue();
        input.Use();
    }

    private static Vector2 ClampFeyaStudioVisitPosition(Vector2 position)
    {
        return new Vector2(
            Mathf.Clamp(position.x, 16f, 1180f - FeyaStudioBodyWidth - 16f),
            Mathf.Clamp(position.y, 60f,
                740f - FeyaStudioBodyHeight - 16f));
    }

    private void DrawFeyaSmokingAnimation(Rect body)
    {
        // Deliberately linger on the relaxed and exhale poses so this reads as
        // a natural studio idle instead of a constantly repeated gesture.
        var phase = Mathf.Repeat(Time.unscaledTime, 6.4f);
        var frame = 0;
        for (var index = 0; index < FeyaSmokingFrameEndTimes.Length; index++)
        {
            if (phase >= FeyaSmokingFrameEndTimes[index]) continue;
            frame = index;
            break;
        }

        var column = frame % 4;
        var rowFromTop = frame / 4;
        var uv = new Rect(column * .25f, rowFromTop == 0 ? .5f : 0f,
            .25f, .5f);
        GUI.color = Color.white;
        GUI.DrawTextureWithTexCoords(body, feyaSmokingIdleFramesTexture, uv,
            true);
    }

    private void BeginFeyaStudioVisitDialogue()
    {
        if (!feyaStudioVisitPresent ||
            feyaStudioVisitConversationComplete ||
            CurrentFeyaStudioVisit() == null) return;
        PlayDialogueChoiceConfirm();
        feyaStudioVisitDialogueActive = true;
        feyaStudioVisitLineIndex = 0;
        phoneOpen = false;
        storeOpen = false;
        notebookOpen = false;
        microphoneInspectOpen = false;
        cityMapOpen = false;
        ResetFeyaStudioVisitLine();
        PlayFeyaStudioVisitCue(CurrentFeyaStudioVisit().lines[0]);
    }

    private void DrawFeyaStudioVisitEvent()
    {
        var definition = CurrentFeyaStudioVisit();
        if (definition == null || definition.lines == null ||
            definition.lines.Length == 0)
        {
            feyaStudioVisitDialogueActive = false;
            return;
        }

        GUI.color = new Color(.002f, .001f, .008f, .46f);
        GUI.DrawTexture(new Rect(0f, 0f, 1180f, 760f), whiteTexture);
        GUI.color = Color.white;

        var portrait = new Rect(65f,
            198f + Mathf.Round(Mathf.Sin(Time.unscaledTime * 1.42f) * 2f),
            248f, 331f);
        if (feyaSmokingIdleFramesTexture != null)
            DrawFeyaSmokingAnimation(portrait);
        else if (feyaHalfBodyTexture != null)
            GUI.DrawTexture(portrait, feyaHalfBodyTexture,
                ScaleMode.StretchToFill, true);

        var line = definition.lines[Mathf.Clamp(feyaStudioVisitLineIndex,
            0, definition.lines.Length - 1)];
        var text = UsesEnglishContent() ? line.english : line.chinese;
        const float charactersPerSecond = 20f;
        var visibleCount = Mathf.Clamp(Mathf.FloorToInt(
            (Time.unscaledTime - feyaStudioVisitLineStartedAt) *
            charactersPerSecond), 0, text.Length);
        var complete = visibleCount >= text.Length;
        var panel = new Rect(58f, 552f, 1064f, 164f);
        DrawFeyaDialogueFrame(panel);

        if (Event.current.type == EventType.Repaint)
            UpdatePixelDialogueBlip(text, visibleCount,
                ref feyaStudioVisitLastVisibleCount,
                line.speaker == FeyaStudioVisitSpeaker.Player ? .78f :
                line.speaker == FeyaStudioVisitSpeaker.Feya ? 1.02f : .90f,
                .021f, line.speaker == FeyaStudioVisitSpeaker.Action
                    ? .42f : .74f);

        var titleStyleLocal = new GUIStyle(smallStyle)
        {
            alignment = TextAnchor.MiddleRight,
            fontSize = 12,
            fontStyle = FontStyle.Bold
        };
        titleStyleLocal.normal.textColor = definition.rare
            ? new Color(.68f, .78f, 1f) : beatLavender;
        GUI.Label(new Rect(panel.xMax - 420f, panel.y + 13f,
                380f, 25f),
            $"{definition.id} // " + (UsesEnglishContent()
                ? definition.titleEnglish : definition.titleChinese),
            titleStyleLocal);

        var playerLine = line.speaker == FeyaStudioVisitSpeaker.Player;
        var actionLine = line.speaker == FeyaStudioVisitSpeaker.Action;
        var speakerStyle = new GUIStyle(smallStyle)
        {
            fontSize = 14,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleLeft
        };
        speakerStyle.normal.textColor = actionLine ? beatLavender :
            playerLine ? beatIce : beatRose;
        GUI.Label(new Rect(panel.x + 30f, panel.y + 13f,
                300f, 25f),
            actionLine ? SettingsText("现场", "SCENE") :
            playerLine ? Loc("story.dialogue.me") : Loc("contact.feya.name"),
            speakerStyle);

        var dialogueStyle = new GUIStyle(bodyStyle)
        {
            fontSize = 21,
            alignment = TextAnchor.UpperLeft,
            fontStyle = actionLine ? FontStyle.Italic : FontStyle.Normal,
            wordWrap = true,
            padding = new RectOffset(0, 0, 0, 0)
        };
        dialogueStyle.normal.textColor = actionLine
            ? new Color(.67f, .63f, .74f) : Color.white;
        var shownText = text.Substring(0, visibleCount);
        GUI.Label(new Rect(panel.x + 34f, panel.y + 47f,
                panel.width - 68f, 82f),
            actionLine ? $"*{shownText}*" : shownText, dialogueStyle);
        DrawFeyaContinueMarker(panel, complete);

        UseHandCursor(panel);
        if (!UiButton(panel, GUIContent.none, GUIStyle.none)) return;
        if (!complete)
        {
            feyaStudioVisitLineStartedAt = Time.unscaledTime -
                text.Length / charactersPerSecond;
            feyaStudioVisitLastVisibleCount = text.Length;
            return;
        }

        if (feyaStudioVisitLineIndex < definition.lines.Length - 1)
        {
            feyaStudioVisitLineIndex++;
            ResetFeyaStudioVisitLine();
            PlayFeyaStudioVisitCue(
                definition.lines[feyaStudioVisitLineIndex]);
            return;
        }
        CompleteFeyaStudioVisitDialogue();
    }

    private void ResetFeyaStudioVisitLine()
    {
        feyaStudioVisitLineStartedAt = Time.unscaledTime;
        feyaStudioVisitLastVisibleCount = 0;
    }

    private void PlayFeyaStudioVisitCue(FeyaStudioVisitLine line)
    {
        if (line == null) return;
        if (line.cue == FeyaStudioVisitCue.Door)
        {
            var door = Resources.Load<AudioClip>(
                "Audio/StoreBeats/UserImports/ThudSoundEffect");
            if (door != null) PlayReleaseSfx(door, .82f, .92f);
            return;
        }
        if (line.cue != FeyaStudioVisitCue.Beat) return;
        var definition = CurrentFeyaStudioVisit();
        var clip = definition == null ? null :
            Resources.Load<AudioClip>(definition.beatResource);
        if (clip == null) return;
        EnsureStoreBeatPreviewSource();
        storeBeatPreviewSource.Stop();
        storeBeatPreviewSource.clip = clip;
        storeBeatPreviewSource.loop = false;
        storeBeatPreviewSource.volume = .82f;
        storeBeatPreviewSource.time = 0f;
        storeBeatPreviewSource.Play();
    }

    private void StopFeyaStudioVisitPreview()
    {
        var definition = CurrentFeyaStudioVisit();
        if (definition == null || storeBeatPreviewSource == null ||
            storeBeatPreviewSource.clip == null) return;
        var visitClip = Resources.Load<AudioClip>(definition.beatResource);
        if (visitClip != null && storeBeatPreviewSource.clip == visitClip)
            StopStoreMixerBeatPreview();
    }

    private void CompleteFeyaStudioVisitDialogue()
    {
        var definition = CurrentFeyaStudioVisit();
        StopFeyaStudioVisitPreview();
        feyaStudioVisitDialogueActive = false;
        feyaStudioVisitConversationComplete = true;
        if (definition != null && definition.id == "01")
            feyaStudioFirstVisitComplete = true;

        var receivedBeat = definition != null && definition.DropsBeat &&
                           RegisterFeyaStudioVisitBeat(definition);
        if (receivedBeat)
        {
            studioToast = SettingsText(
                $"获得 Beat：{definition.beatId}",
                $"BEAT ACQUIRED: {definition.beatId}");
            studioToastUntil = Time.unscaledTime + 4.2f;
            status = studioToast;
            PlayReleaseSfx(releaseRevealClip, .96f, .66f);
        }
        else
        {
            studioToast = SettingsText("Feya 又安静了下来。",
                "Feya goes quiet again.");
            studioToastUntil = Time.unscaledTime + 2.8f;
        }
        SaveCareerProgress();
    }

    private bool RegisterFeyaStudioVisitBeat(
        FeyaStudioVisitDefinition definition)
    {
        if (definition == null || !definition.DropsBeat) return false;
        EnsureFirstChapterMusicLibrary();
        if (FindMusicFile(definition.beatId) != null) return false;
        var clip = Resources.Load<AudioClip>(definition.beatResource);
        if (clip == null)
        {
            Debug.LogWarning("Feya Beat resource missing: " +
                             definition.beatResource);
            return false;
        }

        var file = new MusicFileData
        {
            id = definition.beatId,
            displayName = definition.beatFileName,
            type = MusicFileType.Beat,
            bpm = definition.beatBpm,
            key = definition.beatKey,
            energy = 70f,
            chaos = definition.id == "09" ? 48f : 24f,
            darkness = definition.id == "07" ? 62f : 48f,
            weirdness = definition.id == "09" ? 82f : 58f,
            generation = 0,
            tags = new List<string>
                { "beat", "feya", "gift", "splice" },
            clip = clip,
            genes = new List<AudioGene>()
        };
        if (definition.id == "07" || definition.id == "08")
            file.tags.Add("field-recording");
        if (definition.id == "11") file.tags.Add("late-night");
        MixGeneticsSystem.EnsureSeedGenes(file);
        file.beatProduction = BeatProductionScoringPolicy.Analyze(
            new[] { file });
        firstChapterMusicLibrary.Add(file);
        WriteMusicFileClip(file);
        SaveFirstChapterMusicLibrary();
        RefreshMusicLibraryCapacityState();
        return true;
    }
}
