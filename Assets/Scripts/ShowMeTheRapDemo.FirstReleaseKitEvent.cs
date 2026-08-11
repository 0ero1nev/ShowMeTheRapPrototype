using UnityEngine;

public sealed partial class ShowMeTheRapDemo
{
    private bool firstReleaseKitEventPending;
    private bool firstReleaseKitEventActive;
    private bool firstReleaseKitStorySeen;
    private int firstReleaseKitEventPhase;
    private float firstReleaseKitEventPhaseAt;
    private bool oldSchoolDrumKitUnlocked;
    private bool oldSchoolDrumKitEquipped;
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
        return oldSchoolDrumKitEquipped
            ? "OLD SCHOOL" : SettingsText("初始鼓组", "STARTER KIT");
    }

    private void CycleDrumKit()
    {
        if (!oldSchoolDrumKitUnlocked)
        {
            status = SettingsText(
                "OLD SCHOOL KIT 尚未解锁 · 完成第一首歌后留意地下室里的旧箱子",
                "OLD SCHOOL KIT LOCKED · FINISH THE FIRST SONG AND CHECK THE OLD CRATE");
            PlayReleaseSfx(releaseTickClip, .72f, .38f);
            return;
        }

        if (oldSchoolKick == null || oldSchoolSnare == null || oldSchoolHat == null)
            LoadOldSchoolDrumKitSounds();

        var wasPlaying = beatSource != null && beatSource.isPlaying;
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
        if (!firstReleaseKitEventPending || firstReleaseKitStorySeen)
            return false;
        firstReleaseKitEventPending = false;
        firstReleaseKitEventActive = true;
        firstReleaseKitEventPhase = 0;
        firstReleaseKitEventPhaseAt = Time.unscaledTime;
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
        if (returnToStudio) ReturnToStudioAfterRelease();
        else ResetRun();
    }

    private void AdvanceFirstReleaseKitEvent()
    {
        if (!firstReleaseKitEventActive) return;
        if (firstReleaseKitEventPhase == 1 &&
            Time.unscaledTime - firstReleaseKitEventPhaseAt < .72f)
            return;
        if (firstReleaseKitEventPhase < 5)
        {
            firstReleaseKitEventPhase++;
            firstReleaseKitEventPhaseAt = Time.unscaledTime;
            if (firstReleaseKitEventPhase == 5)
            {
                UnlockAndEquipOldSchoolKit();
                PlayReleaseSfx(releaseRewardClip, .82f, .94f);
            }
            else
            {
                PlayReleaseSfx(releaseTickClip,
                    .82f + firstReleaseKitEventPhase * .07f, .54f);
            }
            return;
        }

        firstReleaseKitStorySeen = true;
        firstReleaseKitEventActive = false;
        ReturnToStudioAfterRelease();
        UnlockDjMikeContact();
        status = SettingsText("获得 OLD SCHOOL KIT · 已自动装备",
            "OLD SCHOOL KIT UNLOCKED · EQUIPPED");
    }

    private void UnlockDjMikeContact()
    {
        djMikeContactUnlocked = true;
        djMikeContactNew = true;
        contactsUnread = true;
        taskUnread = true;
        phoneNotificationWasPending = false;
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

        var stats = ReleasePlateRect(184f, 185f, 410f, 138f);
        DrawReleaseEventPanel(stats, beatIce);
        GUI.Label(new Rect(stats.x + 20f, stats.y + 16f,
                stats.width - 40f, 30f),
            SettingsText("第一首歌发布", "FIRST TRACK RELEASED"),
            releaseSmallStyle);
        GUI.color = acid;
        GUI.Label(new Rect(stats.x + 20f, stats.y + 50f,
                stats.width - 40f, 34f),
            $"+ {plays:N0} PLAYS", releaseHeaderStyle);
        GUI.color = beatRose;
        GUI.Label(new Rect(stats.x + 20f, stats.y + 86f,
                stats.width - 40f, 34f),
            $"+ {releaseFanGain:N0} FANS", releaseHeaderStyle);

        var bossPortrait = ReleasePlateRect(184f, 365f, 126f, 142f);
        DrawBeatBossPortrait(bossPortrait);
        GUI.color = beatLavender;
        GUI.Label(ReleasePlateRect(185f, 514f, 260f, 28f),
            SettingsText("老板 // UNDERGO", "BOSS // UNDERGO"),
            releaseSmallStyle);

        var dialogue = ReleasePlateRect(335f, 357f, 570f, 235f);
        DrawReleaseEventPanel(dialogue, beatLavender);
        GUI.color = new Color(.84f, .90f, .96f);
        GUI.Label(new Rect(dialogue.x + 22f, dialogue.y + 18f,
                dialogue.width - 44f, dialogue.height - 36f),
            FirstReleaseKitDialogue(), releaseCommentStyle);

        DrawOldDrumMachineReveal(ReleasePlateRect(965f, 183f, 390f, 410f));

        var next = ReleasePlateRect(540f, 720f, 590f, 68f);
        tutorialReleaseFinishRect = TutorialContentRect(next);
        var canContinue = firstReleaseKitEventPhase != 1 ||
                          Time.unscaledTime - firstReleaseKitEventPhaseAt >= .72f;
        GUI.color = canContinue ? Color.white : new Color(.42f, .42f, .48f);
        GUI.Label(next, firstReleaseKitEventPhase == 5
            ? SettingsText("带上旧鼓组，回到地下室  >",
                "TAKE THE KIT BACK TO THE BASEMENT  >")
            : SettingsText("继续  >", "CONTINUE  >"), releaseButtonStyle);
        if (canContinue && GUI.Button(next, GUIContent.none, GUIStyle.none))
            AdvanceFirstReleaseKitEvent();
        if (canContinue && next.Contains(Event.current.mousePosition))
            UseHandCursor(next);
        GUI.color = Color.white;
    }

    private string FirstReleaseKitDialogue()
    {
        switch (firstReleaseKitEventPhase)
        {
            case 0:
                return SettingsText(
                    "嗯。\n\n比我想的多一点。\n至少现在不是只有我一个人在听。",
                    "HUH.\n\nA LITTLE MORE THAN I EXPECTED.\nAT LEAST I'M NOT THE ONLY ONE LISTENING NOW.");
            case 1:
                return SettingsText("等等。", "WAIT.");
            case 2:
                return SettingsText(
                    "这个东西。差点忘了。\n\n以前这里最火的时候，\n大家都用它做 Beat。\n\n不过已经吃灰几年了。",
                    "THIS THING. I ALMOST FORGOT IT.\n\nWHEN THIS PLACE WAS ALIVE,\nEVERYBODY MADE BEATS ON IT.\n\nIT'S BEEN EATING DUST FOR YEARS.");
            case 3:
                return SettingsText("你：\n\n还能用？",
                    "YOU:\n\nDOES IT STILL WORK?");
            case 4:
                return SettingsText("不知道。\n\n你试试。\n坏了算你的。",
                    "NO IDEA.\n\nYOU TRY IT.\nIF IT BREAKS, THAT'S ON YOU.");
            default:
                return SettingsText(
                    "获得新鼓组\n\nOLD SCHOOL KIT\n\nNEW KICK  ·  NEW SNARE  ·  NEW HI-HAT",
                    "NEW DRUM KIT UNLOCKED\n\nOLD SCHOOL KIT\n\nNEW KICK  ·  NEW SNARE  ·  NEW HI-HAT");
        }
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
        DrawReleaseEventPanel(rect, beatRose);
        GUI.color = new Color(.09f, .065f, .055f);
        var box = new Rect(rect.x + 42f, rect.y + 168f,
            rect.width - 84f, 176f);
        GUI.DrawTexture(box, whiteTexture);
        GUI.color = new Color(.26f, .17f, .10f);
        GUI.DrawTexture(new Rect(box.x + 8f, box.y + 9f,
            box.width - 16f, box.height - 18f), whiteTexture);

        var opening = firstReleaseKitEventPhase <= 0 ? 0f :
            firstReleaseKitEventPhase == 1
                ? Mathf.SmoothStep(0f, 1f,
                    Mathf.InverseLerp(0f, .72f,
                        Time.unscaledTime - firstReleaseKitEventPhaseAt))
                : 1f;
        var lid = new Rect(box.x - 4f, box.y - 18f - opening * 94f,
            box.width + 8f, 38f);
        GUI.color = new Color(.19f, .12f, .075f);
        GUI.DrawTexture(lid, whiteTexture);
        GUI.color = new Color(beatRose.r, beatRose.g, beatRose.b,
            opening * .22f);
        GUI.DrawTexture(new Rect(box.x + 12f, box.y + 15f,
            box.width - 24f, box.height - 30f), whiteTexture);

        if (opening > .35f)
        {
            var machine = new Rect(box.x + 30f,
                box.y + 31f - (1f - opening) * 22f,
                box.width - 60f, 104f);
            GUI.color = new Color(.055f, .065f, .085f, opening);
            GUI.DrawTexture(machine, whiteTexture);
            GUI.color = new Color(.50f, .58f, .50f, opening);
            GUI.DrawTexture(new Rect(machine.x + 12f, machine.y + 12f,
                machine.width - 24f, 24f), whiteTexture);
            for (var index = 0; index < 8; index++)
            {
                GUI.color = index % 3 == 0
                    ? new Color(beatRose.r, beatRose.g, beatRose.b, opening)
                    : new Color(.20f, .22f, .25f, opening);
                GUI.DrawTexture(new Rect(machine.x + 12f + index *
                    ((machine.width - 24f) / 8f), machine.y + 51f,
                    (machine.width - 36f) / 8f, 35f), whiteTexture);
            }
            GUI.color = new Color(.86f, .82f, .64f, opening);
            GUI.Label(new Rect(machine.x + 14f, machine.y + 11f,
                machine.width - 28f, 26f), "UNDERGO // 1989",
                releaseSmallStyle);
        }

        GUI.color = new Color(.70f, .62f, .50f);
        GUI.Label(new Rect(rect.x + 18f, rect.yMax - 45f,
                rect.width - 36f, 26f),
            firstReleaseKitEventPhase >= 5
                ? "OLD SCHOOL KIT // ONLINE"
                : SettingsText("地下室角落 // 旧器材箱",
                    "BASEMENT CORNER // OLD GEAR CRATE"),
            releaseSmallStyle);
        GUI.color = Color.white;
    }
}
