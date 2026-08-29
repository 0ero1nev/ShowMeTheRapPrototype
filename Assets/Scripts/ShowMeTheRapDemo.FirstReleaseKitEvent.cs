using UnityEngine;

public sealed partial class ShowMeTheRapDemo
{
    private bool firstReleaseKitEventPending;
    private bool firstReleaseKitEventActive;
    private int firstReleaseKitEventPhase;
    private float firstReleaseKitEventPhaseAt;
    private int firstReleaseKitDialogueLastVisibleCount;
    private bool firstReleaseKitDialogueRevealed;
    private bool oldSchoolKitCleanBlingPlayed;
    private bool oldSchoolDrumKitUnlocked;
    private bool oldSchoolDrumKitEquipped;
    private int beatIndexBeforeBackboard = -1;
    private bool djMikeContactUnlocked;
    private bool djMikeContactNew;
    private float[] oldSchoolKick;
    private float[] oldSchoolSnare;
    private float[] oldSchoolHat;

    private void LoadOldSchoolDrumKitSounds()
    {
        var kick = StyleSample(styleKicks, 1, kitKick);
        var snare = StyleSample(styleSnares, 1, kitSnare);
        var hat = StyleSample(styleHats, 1, kitHat);
        oldSchoolKick = BuildDustyDrumSample(kick, 0);
        oldSchoolSnare = BuildDustyDrumSample(snare, 1);
        oldSchoolHat = BuildDustyDrumSample(hat, 2);
    }

    private static float[] BuildDustyDrumSample(float[] source, int kind)
    {
        if (source == null || source.Length == 0) return source;
        var result = new float[source.Length];
        var held = 0f;
        var filtered = 0f;
        var holdSamples = kind == 2 ? 4 : 3;
        uint noiseState = (uint)(0x7137A11 + kind * 977);
        for (var index = 0; index < source.Length; index++)
        {
            if (index % holdSamples == 0) held = source[index];
            var cutoff = kind == 0 ? .24f : kind == 1 ? .31f : .38f;
            filtered += (held - filtered) * cutoff;
            noiseState = noiseState * 1664525u + 1013904223u;
            var dust = ((noiseState >> 9) / 8388607f * 2f - 1f) *
                       (kind == 2 ? .010f : .006f);
            var driven = (float)System.Math.Tanh((filtered + dust) *
                                                 (kind == 0 ? 1.55f : 1.35f));
            result[index] = Mathf.Clamp(driven *
                (kind == 0 ? .92f : kind == 1 ? .86f : .72f), -.96f, .96f);
        }
        return result;
    }

    private float[] ActiveKickSample(int style)
    {
        return oldSchoolDrumKitEquipped && oldSchoolKick != null
            ? oldSchoolKick : StyleSample(styleKicks, style, kitKick);
    }

    private float[] ActiveSnareSample(int style)
    {
        return oldSchoolDrumKitEquipped && oldSchoolSnare != null
            ? oldSchoolSnare : StyleSample(styleSnares, style, kitSnare);
    }

    private float[] ActiveHatSample(int style)
    {
        return oldSchoolDrumKitEquipped && oldSchoolHat != null
            ? oldSchoolHat : StyleSample(styleHats, style, kitHat);
    }

    private string ActiveDrumKitName()
    {
        if (BackboardBeatArrangementLocked)
            return "BACKBOARD BEAT";
        return oldSchoolDrumKitEquipped
            ? "OLD SCHOOL" : SettingsText("初始鼓组", "STARTER KIT");
    }

    private bool BackboardBeatOwned =>
        StoreBackboardBeatIndex >= 0 &&
        StoreBackboardBeatIndex < storePurchased.Length &&
        storePurchased[StoreBackboardBeatIndex];

    private bool BackboardBeatArrangementLocked =>
        beatIndex == BackboardBeatIndex && BackboardBeatOwned;

    private void EquipBackboardBeat(bool playImmediately)
    {
        if (!BackboardBeatOwned) return;
        if (beatIndex != BackboardBeatIndex)
            beatIndexBeforeBackboard = beatIndex;
        if (beatboxMode) StopBeatboxRecording();
        if (melodyPadMode) StopMelodyPadRecording();
        oldSchoolDrumKitEquipped = false;
        beatIndex = BackboardBeatIndex;
        // Switching to this kit means switching to a complete imported
        // instrumental.  Rebuild first without carrying playback state/time
        // from the previous procedural loop, then start from its downbeat.
        RebuildBeat(playImmediately: false);
        if (beatSource == null || beatSource.clip == null) return;
        beatSource.time = 0f;
        currentBeatStep = 0;
        if (playImmediately)
            beatSource.Play();
    }

    private void LeaveBackboardBeat(bool playImmediately)
    {
        if (beatIndex != BackboardBeatIndex) return;
        beatIndex = beatIndexBeforeBackboard >= 0 &&
                    beatIndexBeforeBackboard < BackboardBeatIndex
            ? beatIndexBeforeBackboard
            : 0;
        beatIndexBeforeBackboard = -1;
        oldSchoolDrumKitEquipped = false;
        RebuildBeat(playImmediately: playImmediately);
    }

    private void CycleDrumKit()
    {
        var wasPlaying = beatSource != null && beatSource.isPlaying;
        if (BackboardBeatArrangementLocked)
        {
            LeaveBackboardBeat(wasPlaying);
            padPreviewStyle = -1;
            BuildPadPreviewClips();
            status = SettingsText(
                $"KIT 已切回：{ActiveDrumKitName()} · 鼓点与 Melody 编排已恢复",
                $"KIT: {ActiveDrumKitName()} · DRUM AND MELODY EDITING RESTORED");
            return;
        }

        if (!oldSchoolDrumKitUnlocked)
        {
            if (BackboardBeatOwned)
            {
                EquipBackboardBeat(true);
                status = SettingsText(
                    "KIT 已切换：BACKBOARD BEAT · 固定伴奏，鼓点与 Melody 编排已锁定",
                    "KIT: BACKBOARD BEAT · FIXED INSTRUMENTAL, DRUM AND MELODY EDITING LOCKED");
                return;
            }
            status = SettingsText(
                "OLD SCHOOL KIT 尚未解锁 · 完成第一首歌后留意地下室里的旧箱子",
                "OLD SCHOOL KIT LOCKED · FINISH THE FIRST SONG AND CHECK THE OLD CRATE");
            PlayReleaseSfx(releaseTickClip, .72f, .38f);
            return;
        }

        if (oldSchoolKick == null || oldSchoolSnare == null || oldSchoolHat == null)
            LoadOldSchoolDrumKitSounds();

        if (oldSchoolDrumKitEquipped && BackboardBeatOwned)
        {
            EquipBackboardBeat(true);
            padPreviewStyle = -1;
            status = SettingsText(
                "KIT 已切换：BACKBOARD BEAT · 固定伴奏，鼓点与 Melody 编排已锁定",
                "KIT: BACKBOARD BEAT · FIXED INSTRUMENTAL, DRUM AND MELODY EDITING LOCKED");
            return;
        }

        oldSchoolDrumKitEquipped = !oldSchoolDrumKitEquipped;
        padPreviewStyle = -1;
        RebuildBeat(playImmediately: wasPlaying);
        BuildPadPreviewClips();

        // When the loop is stopped, audition one kick so the change is still
        // immediately audible. During playback the rebuilt loop demonstrates
        // the kit without adding an extra hit over the pattern.
        if (!wasPlaying && padPreviewClips != null &&
            padPreviewClips.Length > 0 && padPreviewClips[0] != null)
            PlayDrumPadClip(padPreviewClips[0], 0, .84f);

        status = SettingsText(
            $"鼓组音色已切换：{ActiveDrumKitName()} · Pattern 保持不变",
            $"DRUM KIT: {ActiveDrumKitName()} · PATTERN UNCHANGED");
    }

    private void UnlockAndEquipOldSchoolKit()
    {
        oldSchoolDrumKitUnlocked = true;
        oldSchoolDrumKitEquipped = true;
        if (oldSchoolKick == null || oldSchoolSnare == null || oldSchoolHat == null)
            LoadOldSchoolDrumKitSounds();
        padPreviewStyle = -1;
        if (beatSource != null && beatClips != null &&
            beatIndex >= 0 && beatIndex < beatClips.Length)
            RebuildBeat(playImmediately: false);
    }

    private bool TryBeginFirstReleaseKitEvent()
    {
        if (!firstReleaseKitEventPending || oldSchoolDrumKitUnlocked)
            return false;
        // Normally the release timeline has already stopped the song. Keep a
        // defensive stop here for skipped presentations and restored saves.
        StopReleaseSongPlayback();
        firstReleaseKitEventPending = false;
        firstReleaseKitEventActive = true;
        firstReleaseKitEventPhase = 0;
        firstReleaseKitEventPhaseAt = Time.unscaledTime;
        oldSchoolKitCleanBlingPlayed = false;
        ResetFirstReleaseKitDialogueReveal();
        PlayReleaseSfx(releaseRevealClip, .78f, .82f);
        return true;
    }

    private void ContinueAfterReleaseResult(bool returnToStudio)
    {
        if (TryBeginFirstReleaseKitEvent()) return;
        if (firstReleaseKitEventActive)
        {
            AdvanceFirstReleaseKitEvent();
            return;
        }
        if (ChapterOneStoryPolicy.ShouldCommitCareerCheckpointAfterRelease(
                returnToStudio, freeSessionMode, producerCollabReleased))
            ReturnToStudioAfterRelease();
        else
            ResetRun();
    }

    private void AdvanceFirstReleaseKitEvent()
    {
        if (!firstReleaseKitEventActive) return;
        if (Time.unscaledTime - firstReleaseKitEventPhaseAt <
            FirstReleaseKitPhaseLockDuration())
            return;
        if (firstReleaseKitEventPhase <
            ChapterOnePresentationPolicy.OldSchoolKitFinalPhase)
        {
            firstReleaseKitEventPhase++;
            firstReleaseKitEventPhaseAt = Time.unscaledTime;
            ResetFirstReleaseKitDialogueReveal();
            if (firstReleaseKitEventPhase ==
                ChapterOnePresentationPolicy.OldSchoolKitFinalPhase)
            {
                UnlockAndEquipOldSchoolKit();
            }
            else
            {
                PlayReleaseSfx(releaseTickClip,
                    .82f + firstReleaseKitEventPhase * .07f, .54f);
            }
            return;
        }

        firstReleaseKitEventActive = false;
        ReturnToStudioAfterRelease();
        UnlockDjMikeContact();
        status = SettingsText("获得 OLD SCHOOL KIT · 已自动装备",
            "OLD SCHOOL KIT UNLOCKED · EQUIPPED");
        SaveCareerProgress();
    }

    private void UnlockDjMikeContact()
    {
        djMikeContactUnlocked = true;
        djMikeContactNew = true;
        contactsUnread = true;
        taskUnread = true;
        phoneNotificationWasPending = false;
        ShowPhoneMessagePopup(1);
    }

    private void DrawFirstReleaseKitEvent()
    {
        var plate = ReleasePlateLocalRect();
        GUI.color = Color.white;
        if (releaseForumPlateTexture != null)
            GUI.DrawTexture(plate, releaseForumPlateTexture,
                ScaleMode.StretchToFill);
        else
        {
            GUI.color = new Color(.009f, .010f, .022f);
            GUI.DrawTexture(plate, whiteTexture);
        }

        var screen = ReleasePlateRect(130f, 94f, 1310f, 738f);
        GUI.color = new Color(.002f, .006f, .012f, .94f);
        GUI.DrawTexture(screen, whiteTexture);
        GUI.color = beatIce;
        GUI.Label(ReleasePlateRect(165f, 108f, 760f, 45f),
            SettingsText("UNDERGO // 地下室档案",
                "UNDERGO // BASEMENT ARCHIVE"), releaseHeaderStyle);

        // Keep the release result as a quiet status strip. The recovered kit,
        // not a stack of floating information panels, owns the center stage.
        GUI.color = new Color(.63f, .67f, .76f);
        GUI.Label(ReleasePlateRect(970f, 108f, 220f, 34f),
            SettingsText("第一首歌发布", "FIRST TRACK RELEASED"),
            releaseSmallStyle);
        // Plays can grow to four or five digits. The old pair of fixed labels
        // overflowed into each other, so render both rewards as one fitted
        // status line with a shared baseline.
        var releaseRewardText = $"+ {plays:N0} PLAYS   /   " +
                                $"+ {releaseFanGain:N0} FANS";
        var releaseRewardRect = ReleasePlateRect(1175f, 108f, 295f, 34f);
        var releaseRewardStyle = BuilderFittedStyle(releaseRewardText,
            releaseRewardRect.width - 8f, releaseRewardRect.height - 4f);
        releaseRewardStyle.alignment = TextAnchor.MiddleCenter;
        releaseRewardStyle.fontStyle = FontStyle.Bold;
        GUI.color = new Color(.82f, .91f, .91f);
        GUI.Label(releaseRewardRect, releaseRewardText, releaseRewardStyle);

        DrawOldDrumMachineReveal(ReleasePlateRect(515f, 150f, 640f, 470f));

        // The boss dialogue is a single fixed subtitle panel. Every phase is
        // the boss speaking; there is no player reply or dialogue choice.
        var dialogue = ReleasePlateRect(165f, 645f, 1215f, 155f);
        DrawReleaseEventPanel(dialogue, beatLavender);
        var bossPortrait = ReleasePlateRect(185f, 661f, 112f, 112f);
        DrawBeatBossPortrait(bossPortrait);
        GUI.color = beatLavender;
        GUI.Label(ReleasePlateRect(320f, 657f, 315f, 27f),
            SettingsText("老板 // UNDERGO", "BOSS // UNDERGO"),
            releaseSmallStyle);
        const float dialogueCharactersPerSecond = 18f;
        var fullDialogue = FirstReleaseKitDialogue();
        var dialogueElapsed = Mathf.Max(0f,
            Time.unscaledTime - firstReleaseKitEventPhaseAt);
        var dialogueVisibleCount = firstReleaseKitDialogueRevealed
            ? fullDialogue.Length
            : Mathf.Clamp(Mathf.FloorToInt(dialogueElapsed *
                dialogueCharactersPerSecond), 0, fullDialogue.Length);
        var dialogueComplete = dialogueVisibleCount >= fullDialogue.Length;
        GUI.color = new Color(.84f, .90f, .96f);
        GUI.Label(ReleasePlateRect(320f, 692f, 795f, 78f),
            fullDialogue.Substring(0, dialogueVisibleCount),
            releaseCommentStyle);

        var next = ReleasePlateRect(1150f, 721f, 205f, 52f);
        tutorialReleaseFinishRect = TutorialContentRect(dialogue);
        var canContinue = Time.unscaledTime - firstReleaseKitEventPhaseAt >=
                          FirstReleaseKitPhaseLockDuration();
        GUI.color = canContinue ? Color.white : new Color(.42f, .42f, .48f);
        GUI.Label(next, firstReleaseKitEventPhase == 5
            ? SettingsText("带走  >", "TAKE IT  >")
            : SettingsText("继续  >", "CONTINUE  >"), releaseButtonStyle);
        // The whole subtitle card is the interaction target. Players can click
        // the portrait, dialogue text, empty space, or the continue label.
        if (canContinue && UiButton(dialogue, GUIContent.none, GUIStyle.none))
        {
            if (!dialogueComplete)
            {
                firstReleaseKitDialogueRevealed = true;
                firstReleaseKitDialogueLastVisibleCount =
                    fullDialogue.Length;
            }
            else
                AdvanceFirstReleaseKitEvent();
        }
        if (canContinue && dialogue.Contains(Event.current.mousePosition))
            UseHandCursor(dialogue);
        GUI.color = Color.white;
    }

    private void ResetFirstReleaseKitDialogueReveal()
    {
        firstReleaseKitDialogueLastVisibleCount = 0;
        firstReleaseKitDialogueRevealed = false;
    }

    private void UpdateFirstReleaseKitDialogueVoice()
    {
        if (!firstReleaseKitEventActive) return;

        var dialogue = FirstReleaseKitDialogue();
        var elapsed = Mathf.Max(0f,
            Time.unscaledTime - firstReleaseKitEventPhaseAt);
        var visibleCount = firstReleaseKitDialogueRevealed
            ? dialogue.Length
            : Mathf.Clamp(Mathf.FloorToInt(elapsed * 18f),
                0, dialogue.Length);
        UpdatePixelDialogueBlip(dialogue, visibleCount,
            ref firstReleaseKitDialogueLastVisibleCount,
            .76f, .022f, .90f);
    }

    private string FirstReleaseKitDialogue()
    {
        switch (firstReleaseKitEventPhase)
        {
            case 0:
                return SettingsText(
                    "嗯。比我想的多一点。至少现在，不是只有我一个人在听。",
                    "HUH. A LITTLE MORE THAN I EXPECTED. AT LEAST I'M NOT THE ONLY ONE LISTENING NOW.");
            case 1:
                return SettingsText(
                    "等等。那边那个箱子……我差点把它忘了。",
                    "WAIT. THAT CRATE OVER THERE... I ALMOST FORGOT ABOUT IT.");
            case 2:
                return SettingsText(
                    "以前这里最火的时候，大家都用它做 Beat。后来人走光了，它就在这儿吃灰。",
                    "WHEN THIS PLACE WAS ALIVE, EVERYBODY MADE BEATS ON IT. THEN EVERYONE LEFT, AND IT JUST SAT HERE EATING DUST.");
            case 3:
                return SettingsText(
                    "把盖子打开。轻点——这灰比你刚才的鼓点还厚。",
                    "OPEN THE LID. EASY—THAT DUST IS THICKER THAN YOUR LAST BEAT.");
            case 4:
                return SettingsText(
                    "居然还能亮。敲一下……对，就是这个声音。",
                    "IT STILL LIGHTS UP. HIT IT ONCE... YEAH. THAT'S THE SOUND.");
            default:
                return SettingsText(
                    "拿去吧。OLD SCHOOL KIT。别再让它吃灰了。",
                    "TAKE IT. OLD SCHOOL KIT. DON'T LET IT GATHER DUST AGAIN.");
        }
    }

    private float FirstReleaseKitPhaseLockDuration()
    {
        return ChapterOnePresentationPolicy.OldSchoolKitPhaseLockDuration(
            firstReleaseKitEventPhase);
    }

    private void DrawReleaseEventPanel(Rect rect, Color edge)
    {
        GUI.color = new Color(.012f, .014f, .030f, .98f);
        GUI.DrawTexture(rect, whiteTexture);
        GUI.color = new Color(edge.r, edge.g, edge.b, .68f);
        GUI.DrawTexture(new Rect(rect.x, rect.y, rect.width, 2f), whiteTexture);
        GUI.DrawTexture(new Rect(rect.x, rect.yMax - 2f, rect.width, 2f), whiteTexture);
        GUI.DrawTexture(new Rect(rect.x, rect.y, 2f, rect.height), whiteTexture);
        GUI.DrawTexture(new Rect(rect.xMax - 2f, rect.y, 2f, rect.height), whiteTexture);
        GUI.color = Color.white;
    }

    private void DrawOldDrumMachineReveal(Rect rect)
    {
        // This artwork sits inside the release console already. A second
        // rose outline made it read like a floating card, so keep only the
        // dark backing and let the surrounding release panel frame it.
        GUI.color = new Color(.012f, .014f, .030f, .98f);
        GUI.DrawTexture(rect, whiteTexture);
        GUI.color = Color.white;
        GUI.color = beatRose;
        GUI.Label(new Rect(rect.x + 18f, rect.y + 10f,
                rect.width - 36f, 28f),
            SettingsText("发现物件 // 旧鼓机", "OBJECT FOUND // OLD DRUM MACHINE"),
            releaseSmallStyle);
        if (oldSchoolKitRevealFramesTexture != null)
        {
            var frame = OldSchoolKitRevealFrame();
            // Frame 05 is the first fully cleaned, powered-on image. Trigger
            // the item-acquired bling on that visual transition—not when the
            // player later presses TAKE IT. OnGUI repaints repeatedly, so the
            // boolean guard is essential.
            if (frame >= 5 && Event.current.type == EventType.Repaint)
                PlayOldSchoolKitCleanBling();
            var column = frame % 3;
            var row = frame / 3;
            // Crop the quiet top/bottom area of each portrait source cell so
            // the recovered machine can read as a large centered hero object.
            var source = new Rect(column / 3f,
                row == 0 ? 7f / 12f : 1f / 12f, 1f / 3f, 1f / 3f);
            var artHeight = rect.height - 76f;
            var art = new Rect(rect.center.x - artHeight * .5f,
                rect.y + 40f, artHeight, artHeight);
            GUI.color = Color.white;
            GUI.DrawTextureWithTexCoords(art, oldSchoolKitRevealFramesTexture,
                source);

            // A restrained pulse sells the power-on moment without washing
            // out the dark pixel artwork.
            if (frame >= 4)
            {
                var pulse = .035f + Mathf.Sin(Time.unscaledTime * 8f) * .015f;
                GUI.color = new Color(beatRose.r, beatRose.g, beatRose.b, pulse);
                GUI.DrawTexture(new Rect(art.x + 18f, art.y + 18f,
                    art.width - 36f, art.height - 36f), whiteTexture);
            }
        }
        else
        {
            GUI.color = new Color(.09f, .065f, .055f);
            GUI.DrawTexture(new Rect(rect.x + 42f, rect.y + 168f,
                rect.width - 84f, 176f), whiteTexture);
        }

        GUI.color = new Color(.70f, .62f, .50f);
        GUI.Label(new Rect(rect.x + 18f, rect.yMax - 34f,
                rect.width - 36f, 26f),
            firstReleaseKitEventPhase >= 5
                ? "OLD SCHOOL KIT // ONLINE"
                : SettingsText("地下室角落 // 旧器材箱",
                    "BASEMENT CORNER // OLD GEAR CRATE"),
            releaseSmallStyle);
        GUI.color = Color.white;
    }

    private void PlayOldSchoolKitCleanBling()
    {
        if (oldSchoolKitCleanBlingPlayed) return;
        oldSchoolKitCleanBlingPlayed = true;
        if (lyricRhymeBonusClip == null)
            lyricRhymeBonusClip = BuildLyricRhymeBonusClip();
        // The glassy two-note clip reads as a clear item acquisition cue and
        // contrasts with the dusty mechanical ticks used earlier in the
        // reveal sequence.
        PlayReleaseSfx(lyricRhymeBonusClip, 1.02f, 1f);
    }

    private int OldSchoolKitRevealFrame()
    {
        // Discovery, dust clearing, and power-on each get their own visible
        // beat while the fixed boss subtitle remains on screen below.
        return ChapterOnePresentationPolicy.OldSchoolKitRevealFrame(
            firstReleaseKitEventPhase,
            Time.unscaledTime - firstReleaseKitEventPhaseAt);
    }
}
