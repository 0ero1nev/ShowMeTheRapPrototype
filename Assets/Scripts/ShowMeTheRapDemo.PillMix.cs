using System;
using System.Collections.Generic;
using UnityEngine;

public sealed partial class ShowMeTheRapDemo
{
    [SerializeField, HideInInspector] private int pillMixesRemaining;
    [SerializeField] private bool pillEffectActive;
    private long pillEffectActivatedUtcTicks;
    [SerializeField] private DrugInventory drugInventory = new DrugInventory();
    private readonly PlayerAlteredState playerAlteredState =
        new PlayerAlteredState();
    private int selectedPillUseCount = 1;
    private bool pillBlackoutActive;
    private float pillBlackoutStartedAt;
    private bool pillBlackoutCanContinue;
    private readonly GlobalPillFXController pillVisualFX =
        new GlobalPillFXController();
    private readonly PillAudioFXController pillAudioFX =
        new PillAudioFXController();
#if UNITY_EDITOR
    private int pillDebugForcedLevel = -1;
#endif
    private bool pillSellerContactUnlocked;
    private bool pillSellerContactUnread;
    private int pillSellerDialogueStep;
    private readonly int[] pillSellerDialogueChoices = { -1, -1 };
    private bool pillSellerPaymentRejected;
    private int pillSellerResponseRevealCount;
    private float pillSellerNextRevealAt;

    private bool PillSellerHasUnread()
    {
        if (!PillSellerContactIsUnlocked()) return false;
        if (!pillSellerContactUnlocked)
        {
            pillSellerContactUnlocked = true;
            pillSellerContactUnread = true;
        }
        return pillSellerContactUnread;
    }

    private bool PillSellerContactIsUnlocked()
    {
        // The seller is chapter-two side content. Keeping this separate from
        // the saved contact flag also hides prematurely unlocked legacy saves
        // until the Internet chapter is genuinely available.
        return InternetChallengeContactIsUnlocked();
    }

    private void DrawPillSellerContactRow(int rowIndex, float rowStep,
        float rowHeight, float viewWidth, bool viewportHovered,
        GUIStyle nameStyle, GUIStyle timeStyle, GUIStyle previewStyle)
    {
        var row = new Rect(0f, rowIndex * rowStep, viewWidth - 4f, rowHeight);
        var hovered = viewportHovered && row.Contains(Event.current.mousePosition);
        var drawn = DrawPhoneInsetPanel(row, new Color(.045f, .025f, .060f),
            hovered, hovered && Event.current.type == EventType.MouseDown);
        GUI.color = new Color(.72f, .30f, .88f);
        GUI.DrawTexture(new Rect(drawn.x + 3f, drawn.y + 3f, 2f,
            drawn.height - 6f), whiteTexture);
        DrawContactAvatar(new Rect(drawn.x + 11f, drawn.y + 12f, 56f, 56f),
            PillSellerContactIndex, true);
        var status = new Rect(drawn.xMax - 109f, drawn.y + 9f, 96f, 22f);
        GUI.color = Color.white;
        GUI.Label(new Rect(drawn.x + 78f, drawn.y + 8f,
            drawn.width - 200f, 24f), "？？？", nameStyle);
        if (pillSellerContactUnread)
        {
            GUI.color = acid;
            GUI.Label(status, Loc("phone.contact.new_message"), timeStyle);
            DrawPhoneUnreadAlert(status);
        }
        else GUI.Label(status, "03:33", timeStyle);
        GUI.color = Color.white;
        var preview = pillSellerDialogueStep >= 2
            ? SettingsText("吃了你就知道了", "YOU'LL KNOW WHEN YOU TAKE IT")
            : SettingsText("听说你写歌的", "HEARD YOU MAKE MUSIC");
        GUI.Label(new Rect(drawn.x + 78f, drawn.y + 38f,
            drawn.width - 98f, 36f), preview, previewStyle);
        if (hovered) UseHandCursor(row);
        if (!UiButton(row, GUIContent.none, GUIStyle.none)) return;
        SetPhoneConversationInitialScroll(PillSellerContactIndex, true);
        pillSellerContactUnread = false;
        phoneNotificationWasPending = false;
        selectedPublisher = PillSellerContactIndex;
        phoneAppPage = 4;
        taskUnread = AnyPhoneMessageUnread();
        contactsUnread = taskUnread;
        SaveCareerProgress();
    }

    private void DrawPillSellerContactChat(Rect phone)
    {
        UpdatePillSellerDialogueReveal();
        var contentX = phone.x + 30f;
        var contentWidth = phone.width - 60f;
        var header = new Rect(contentX, phone.y + 101f, contentWidth, 76f);
        DrawPhoneInsetPanel(header, new Color(.027f, .022f, .038f), false, false);
        if (DrawPhoneActionButton(new Rect(header.x + 8f, header.y + 11f, 48f, 52f), "<"))
        {
            foodMixDialogOpen = false;
            phoneAppPage = 1;
            phoneScroll = Vector2.zero;
            return;
        }
        DrawContactAvatar(new Rect(header.x + 68f, header.y + 11f, 54f, 54f),
            PillSellerContactIndex, true);
        GUI.Label(new Rect(header.x + 135f, header.y + 12f, 180f, 28f),
            "？？？", phoneContactNameStyle);
        GUI.Label(new Rect(header.x + 135f, header.y + 42f, 180f, 20f),
            SettingsText("未知联系人", "UNKNOWN CONTACT"), phoneNavStyle);

        if (pillSellerDialogueStep >= 2 && foodMixDialogOpen)
        {
            DrawFoodMixDialog(phone, contentX, contentWidth);
            return;
        }

        var conversation = BuildPillSellerConversation();
        DrawPhoneBranchTranscript(phone, contentX, contentWidth, conversation,
            PillSellerContactIndex);
        if (PillSellerResponsePending())
        {
            DrawPhoneTypingIndicator(new Rect(contentX, phone.y + 489f,
                contentWidth, 42f), "？？？");
            return;
        }
        if (pillSellerDialogueStep >= 2)
        {
            DrawPillInventoryControls(phone, contentX, contentWidth);
            return;
        }
        if (pillSellerPaymentRejected)
        {
            var notice = new Rect(contentX, phone.y + 489f,
                contentWidth, 80f);
            DrawPhoneInsetPanel(notice, new Color(.075f, .040f, .085f),
                false, false);
            GUI.color = warning;
            GUI.Label(new Rect(notice.x + 14f, notice.y + 8f,
                    notice.width - 28f, 27f),
                SettingsText("现金不足 · 需要 ¥500",
                    "NOT ENOUGH CASH · ¥500 REQUIRED"), phoneNavStyle);
            GUI.color = beatLavender;
            GUI.Label(new Rect(notice.x + 14f, notice.y + 38f,
                    notice.width - 28f, 25f),
                SettingsText($"当前现金 · ¥{cash}", $"CURRENT CASH · ¥{cash}"),
                phoneNavStyle);
            GUI.color = Color.white;
            if (DrawPhoneActionButton(new Rect(contentX, phone.y + 575f,
                    contentWidth, 38f), SettingsText("返回对话", "BACK TO CHAT")))
                pillSellerPaymentRejected = false;
            return;
        }
        var options = PillSellerOptions(pillSellerDialogueStep);
        for (var i = 0; i < options.Length; i++)
        {
            if (!DrawDjMikeReplyButton(new Rect(contentX,
                    phone.y + 489f + i * 42f, contentWidth, 38f), options[i], i))
                continue;
            SelectPillSellerReply(i);
            return;
        }
    }

    private void DrawPillInventoryControls(Rect phone, float contentX,
        float contentWidth)
    {
        if (drugInventory == null) drugInventory = new DrugInventory();
        var panel = new Rect(contentX, phone.y + 475f, contentWidth, 142f);
        DrawPhoneInsetPanel(panel, new Color(.055f, .027f, .074f), false,
            false);
        GUI.color = pillEffectActive || FoodMixActive() ? acid : beatLavender;
        GUI.Label(new Rect(panel.x + 12f, panel.y + 7f,
                panel.width - 24f, 23f),
            pillEffectActive || FoodMixActive()
                ? SettingsText($"基础药物 ×{drugInventory.ownedCount} · 药效中",
                    $"BASE DRUG ×{drugInventory.ownedCount} · EFFECT ACTIVE")
                : SettingsText($"基础药物 ×{drugInventory.ownedCount}",
                    $"BASE DRUG ×{drugInventory.ownedCount}"), phoneNavStyle);
        GUI.color = Color.white;

        if (DrawPhoneActionButton(new Rect(panel.x + 12f, panel.y + 34f,
                (panel.width - 30f) * .5f, 34f),
                SettingsText("购买 1 粒 · ¥500", "BUY 1 · ¥500")))
            TryPurchasePills(1);
        if (DrawPhoneActionButton(new Rect(panel.center.x + 3f,
                panel.y + 34f, (panel.width - 30f) * .5f, 34f),
                SettingsText("购买 5 粒 · ¥2500", "BUY 5 · ¥2500")))
            TryPurchasePills(5);

        var useLabelWidth = PillInventoryUseLabelWidth(panel);
        var useLabel = new Rect(panel.x + 12f, panel.y + 78f,
            useLabelWidth, 26f);
        GUI.Label(useLabel,
            SettingsText("这次吃多少？", "HOW MANY THIS TIME?"),
            phoneNavStyle);
        var minus = new Rect(useLabel.xMax + 6f, panel.y + 76f, 32f, 31f);
        var amount = new Rect(minus.xMax + 4f, panel.y + 76f, 28f, 31f);
        var plus = new Rect(amount.xMax + 4f, panel.y + 76f, 32f, 31f);
        if (DrawPhoneActionButton(minus, "−"))
            selectedPillUseCount = Mathf.Max(1, selectedPillUseCount - 1);
        GUI.Label(amount, selectedPillUseCount.ToString(), phoneNavStyle);
        if (DrawPhoneActionButton(plus, "+"))
            selectedPillUseCount = Mathf.Min(
                Mathf.Max(1, drugInventory.ownedCount),
                selectedPillUseCount + 1);

        var wasEnabled = GUI.enabled;
        GUI.enabled = wasEnabled && !pillEffectActive && !FoodMixActive() &&
                      (drugInventory.ownedCount > 0 ||
                       AnyFoodMixIngredientOwned());
        if (DrawPhoneActionButton(PillInventoryTakeButtonRect(panel),
                PillInventoryTakeButtonLabel()))
            OpenFoodMixDialog();
        GUI.enabled = wasEnabled;

        if (pillSellerPaymentRejected)
        {
            GUI.color = warning;
            GUI.Label(new Rect(panel.x + 12f, panel.y + 112f,
                    panel.width - 24f, 22f),
                SettingsText("现金不足。", "NOT ENOUGH CASH."),
                phoneNavStyle);
            GUI.color = Color.white;
        }
    }

    private static float PillInventoryUseLabelWidth(Rect panel)
    {
        return Mathf.Clamp((panel.width - 24f) * .38f, 88f, 116f);
    }

    private static Rect PillInventoryTakeButtonRect(Rect panel)
    {
        var x = panel.x + 12f + PillInventoryUseLabelWidth(panel) +
                6f + 32f + 4f + 28f + 4f + 32f + 8f;
        return new Rect(x, panel.y + 76f,
            Mathf.Max(0f, panel.xMax - 12f - x), 34f);
    }

    private string PillInventoryTakeButtonLabel()
    {
        return SettingsText("服用", "TAKE");
    }

    private List<DjMikeChatLine> BuildPillSellerConversation()
    {
        var lines = new List<DjMikeChatLine>();
        AddPillLine(lines, false, DisplayPlayerId());
        AddPillLine(lines, true, SettingsText("？", "?"));
        AddPillLine(lines, false, SettingsText("听说你写歌的",
            "HEARD YOU MAKE MUSIC"));
        AddPillLine(lines, false, SettingsText("我这有个好东西",
            "I'VE GOT SOMETHING GOOD"));
        if (pillSellerDialogueStep <= 0) return lines;

        var step0 = BuildPillSellerStep0Response();
        if (pillSellerDialogueStep == 1)
        {
            AddRevealedDjMikeLines(lines, step0, pillSellerResponseRevealCount);
            return lines;
        }
        AddRevealedDjMikeLines(lines, step0, step0.Count);
        AddRevealedDjMikeLines(lines, BuildPillSellerStep1Response(),
            pillSellerResponseRevealCount);
        return lines;
    }

    private List<DjMikeChatLine> BuildPillSellerStep0Response()
    {
        var lines = new List<DjMikeChatLine>();
        var first = PillSellerChoice(0);
        AddPillLine(lines, true, PillSellerOptions(0)[first].text);
        if (first == 0)
        {
            AddPillLine(lines, false, SettingsText("不重要",
                "DOESN'T MATTER"));
            AddPillLine(lines, false, SettingsText("重要的是东西",
                "THE STUFF IS WHAT MATTERS"));
        }
        else if (first == 1)
        {
            AddPillLine(lines, false, SettingsText("好东西", "GOOD STUFF"));
            AddPillLine(lines, true, SettingsText("……", "..."));
            AddPillLine(lines, false, SettingsText("真是好东西",
                "REALLY GOOD STUFF"));
        }
        else
        {
            AddPillLine(lines, false, SettingsText("我还知道你写歌",
                "I ALSO KNOW YOU MAKE MUSIC"));
            AddPillLine(lines, true, SettingsText("所以？", "SO?"));
            AddPillLine(lines, false, SettingsText("所以才找你",
                "THAT'S WHY I REACHED OUT"));
        }
        AddPillLine(lines, false, "💊");
        AddPillLine(lines, true, SettingsText("这什么", "WHAT'S THIS?"));
        AddPillLine(lines, false, SettingsText("灵感", "INSPIRATION"));
        AddPillLine(lines, true, SettingsText("？", "?"));
        AddPillLine(lines, false, SettingsText("吃了以后写歌特别牛",
            "TAKE IT AND YOU'LL MAKE CRAZY GOOD MUSIC"));
        return lines;
    }

    private List<DjMikeChatLine> BuildPillSellerStep1Response()
    {
        var lines = new List<DjMikeChatLine>();
        var second = PillSellerChoice(1);
        AddPillLine(lines, true, PillSellerOptions(1)[second].text);
        if (second == 0)
        {
            AddPillLine(lines, false, SettingsText("真的", "SERIOUSLY"));
            AddPillLine(lines, false, SettingsText("牛到你自己都听不懂",
                "SO GOOD EVEN YOU WON'T UNDERSTAND IT"));
        }
        else if (second == 1)
        {
            AddPillLine(lines, false, SettingsText("都说了", "TOLD YOU"));
            AddPillLine(lines, false, SettingsText("灵感", "INSPIRATION"));
        }
        else
        {
            AddPillLine(lines, false, SettingsText("你问题好多",
                "YOU ASK A LOT OF QUESTIONS"));
            AddPillLine(lines, false, SettingsText("写歌的时候也这样？",
                "YOU LIKE THIS WHEN YOU WRITE TOO?"));
        }
        AddPillLine(lines, false, SettingsText("一颗 500", "500 EACH"));
        AddPillLine(lines, true, SettingsText("行", "ALRIGHT"));
        AddPillLine(lines, false, SettingsText("写歌的时候吃",
            "TAKE IT WHEN YOU MAKE MUSIC"));
        AddPillLine(lines, true, SettingsText("什么感觉？",
            "WHAT DOES IT FEEL LIKE?"));
        AddPillLine(lines, false, SettingsText(
            "你会听见很多以前听不见的东西",
            "YOU'LL HEAR THINGS YOU COULDN'T HEAR BEFORE"));
        AddPillLine(lines, true, SettingsText("比如？", "LIKE WHAT?"));
        AddPillLine(lines, false, SettingsText("吃了你就知道了",
            "YOU'LL KNOW WHEN YOU TAKE IT"));
        return lines;
    }

    private bool PillSellerResponsePending()
    {
        if (pillSellerDialogueStep <= 0) return false;
        var current = pillSellerDialogueStep == 1
            ? BuildPillSellerStep0Response()
            : BuildPillSellerStep1Response();
        return pillSellerResponseRevealCount < current.Count;
    }

    private void UpdatePillSellerDialogueReveal()
    {
        if (!PillSellerResponsePending() ||
            Time.unscaledTime < pillSellerNextRevealAt)
            return;
        pillSellerResponseRevealCount++;
        pillSellerNextRevealAt = Time.unscaledTime + .62f;
        phoneScroll = new Vector2(0f, 99999f);
        PlayReleaseSfx(releaseTickClip,
            .94f + pillSellerResponseRevealCount * .018f, .30f);
    }

    private int PillSellerChoice(int step)
    {
        if (step < 0 || step >= pillSellerDialogueChoices.Length) return 0;
        return Mathf.Clamp(pillSellerDialogueChoices[step], 0, 2);
    }

    private static void AddPillLine(List<DjMikeChatLine> lines, bool mine, string text)
    {
        lines.Add(new DjMikeChatLine { mine = mine, text = text });
    }

    private DjMikeReplyOption[] PillSellerOptions(int step)
    {
        if (step == 0) return new[] {
            new DjMikeReplyOption { text = SettingsText("你谁？", "WHO ARE YOU?") },
            new DjMikeReplyOption { text = SettingsText("什么东西？", "WHAT IS IT?") },
            new DjMikeReplyOption { text = SettingsText("你怎么知道我名字？",
                "HOW DO YOU KNOW MY NAME?") } };
        return new[] {
            new DjMikeReplyOption { text = SettingsText("真的假的", "SERIOUSLY?") },
            new DjMikeReplyOption { text = SettingsText("这到底什么东西",
                "WHAT IS THIS STUFF, EXACTLY?") },
            new DjMikeReplyOption { text = SettingsText("不会吃死人吧",
                "THIS WON'T KILL ME, RIGHT?") } };
    }

    private void SelectPillSellerReply(int choice)
    {
        if (pillSellerDialogueStep < 0 || pillSellerDialogueStep > 1) return;
        pillSellerPaymentRejected = false;
        pillSellerDialogueChoices[pillSellerDialogueStep] = Mathf.Clamp(choice, 0, 2);
        pillSellerDialogueStep++;
        pillSellerResponseRevealCount = 0;
        pillSellerNextRevealAt = Time.unscaledTime + .62f;
        phoneScroll = new Vector2(0f, 99999f);
        if (pillSellerDialogueStep == 2)
            status = SettingsText("联系人已解锁 · 可以单独购买和服用",
                "CONTACT UNLOCKED · BUY AND TAKE SEPARATELY");
        SaveCareerProgressImmediately();
    }

    public void ActivatePillEffectSession()
    {
        ActivateAlteredState(1);
    }

    private bool TryPurchasePills(int count)
    {
        count = Mathf.Clamp(count, 1, 99);
        var cost = count * 500;
        if (cash < cost)
        {
            pillSellerPaymentRejected = true;
            status = SettingsText($"现金不足 · 需要 ¥{cost}",
                $"NOT ENOUGH CASH · ¥{cost} REQUIRED");
            return false;
        }
        if (drugInventory == null) drugInventory = new DrugInventory();
        cash -= cost;
        drugInventory.ownedCount += count;
        pillSellerPaymentRejected = false;
        selectedPillUseCount = Mathf.Clamp(selectedPillUseCount, 1,
            Mathf.Max(1, drugInventory.ownedCount));
        status = SettingsText($"已购买 {count} 粒 · 持有 {drugInventory.ownedCount}",
            $"BOUGHT {count} · OWNED {drugInventory.ownedCount}");
        SaveCareerProgressImmediately();
        return true;
    }

    private bool UsePills(int count)
    {
        if (pillEffectActive || pillBlackoutActive || drugInventory == null)
            return false;
        count = Mathf.Clamp(count, 1, drugInventory.ownedCount);
        if (drugInventory.ownedCount < count || count <= 0) return false;
        drugInventory.ownedCount -= count;
        selectedPillUseCount = Mathf.Clamp(selectedPillUseCount, 1,
            Mathf.Max(1, drugInventory.ownedCount));
        if (count >= 5)
            BeginPillBlackout();
        else
            ActivateAlteredState(count);
        SaveCareerProgressImmediately();
        return true;
    }

    private void ActivateAlteredState(int dose)
    {
        playerAlteredState.Activate(Mathf.Clamp(dose, 1, 4),
            economyGameClock.CurrentGameDay);
        pillEffectActive = true;
        pillEffectActivatedUtcTicks = DateTime.UtcNow.Ticks;
        pillMixesRemaining = 0;
        ResetRecordStoreAlteredDialogueSession();
        pillAudioFX.BeginSession();
        SaveCareerProgressImmediately();
    }

    public bool PillEffectActive => pillEffectActive;

    private int CurrentPillFxLevel()
    {
        return playerAlteredState.CurrentLevel;
    }

    private void CompletePillEffectSession()
    {
        if (!pillEffectActive && !playerAlteredState.IsActive) return;
        CleanupHallucination();
        ClearFoodMix();
        playerAlteredState.Clear(economyGameClock.CurrentGameDay);
        pillEffectActive = false;
        pillMixesRemaining = 0;
        CancelRecordStoreAlteredDialogue();
        pillVisualFX.BeginRecovery(.8f);
        pillAudioFX.BeginRecovery(.8f);
        SaveCareerProgressImmediately();
    }

    private void CompletePillEffectAfterSuccessfulMix(int capturedDoseLevel)
    {
        if (capturedDoseLevel <= 0 || !playerAlteredState.IsActive) return;
        CompletePillEffectSession();
    }

    private void UpdateAlteredStateLifecycle()
    {
        UpdateFoodMixLifecycle();
        if (pillBlackoutActive)
        {
            var elapsed = Time.unscaledTime - pillBlackoutStartedAt;
            pillBlackoutCanContinue = elapsed >= 2.15f;
            var fade = Mathf.Clamp01(elapsed / 1.05f);
            AudioListener.volume = masterVolume * (1f - fade);
            pillAudioFX.UpdateEffect(true, 1f);
            return;
        }
        if (!playerAlteredState.IsActive)
        {
            pillEffectActive = false;
            return;
        }
        pillEffectActive = true;
        if (!playerAlteredState.Advance(economyGameClock.CurrentGameDay)) return;
        pillEffectActive = false;
        ClearFoodMix();
        CleanupHallucination();
        CancelRecordStoreAlteredDialogue();
        pillVisualFX.BeginRecovery(.8f);
        pillAudioFX.BeginRecovery(.8f);
        SaveCareerProgressImmediately();
    }

    private void BeginPillBlackout()
    {
        ClearFoodMix();
        CleanupHallucination();
        playerAlteredState.Clear(economyGameClock.CurrentGameDay);
        pillEffectActive = false;
        CancelRecordStoreAlteredDialogue();
        pillBlackoutActive = true;
        pillBlackoutCanContinue = false;
        pillBlackoutStartedAt = Time.unscaledTime;
        phoneOpen = false;
        recordStoreOpen = false;
        storeOpen = false;
        pillVisualFX.ForceLevel(4);
        pillAudioFX.BeginSession();
        pillAudioFX.Trigger(PillAudioEvent.FilterSweep);
    }

    private void FinishPillBlackout()
    {
        if (!pillBlackoutActive || !pillBlackoutCanContinue) return;
        pillBlackoutActive = false;
        pillBlackoutCanContinue = false;
        economyGameClock.Restore(economyGameClock.CurrentGameDay + 1f);
        AudioListener.volume = masterVolume;
        pillVisualFX.BeginRecovery(.8f);
        pillAudioFX.BeginRecovery(.8f);
        status = SettingsText("醒过来了。", "YOU CAME TO.");
        SaveCareerProgressImmediately();
    }

    private void DrawPillBlackout(float width, float height)
    {
        if (!pillBlackoutActive) return;
        var elapsed = Time.unscaledTime - pillBlackoutStartedAt;
        var blackAlpha = Mathf.SmoothStep(0f, 1f,
            Mathf.Clamp01((elapsed - .22f) / .88f));
        GUI.color = new Color(.18f, .02f, .24f,
            (1f - blackAlpha) * .34f);
        GUI.DrawTexture(new Rect(0f, 0f, width, height), whiteTexture);
        GUI.color = new Color(0f, 0f, 0f, blackAlpha);
        GUI.DrawTexture(new Rect(0f, 0f, width, height), whiteTexture);
        GUI.color = Color.white;
        if (elapsed < 1.30f) return;

        var textStyle = new GUIStyle(titleStyle)
        {
            alignment = TextAnchor.MiddleCenter,
            fontSize = 25,
            wordWrap = true
        };
        textStyle.normal.textColor = Color.white;
        GUI.Label(new Rect(width * .18f, height * .38f, width * .64f, 80f),
            SettingsText("磕太多可不行。", "DON'T OVERDO IT."), textStyle);
        if (!pillBlackoutCanContinue) return;
        var button = new Rect(width * .5f - 110f, height * .62f, 220f, 44f);
        if (UiButton(button, SettingsText("继续", "CONTINUE"), buttonStyle))
            FinishPillBlackout();
    }

    private void BakeDrugSongFxForRelease(MusicFileData file)
    {
        if (!EnsureAlteredSongMetadata(file)) return;
        var doseLevel = SongAlteredStateLevel(file);
        if (doseLevel <= 0) return;
        EnsureMusicFileClip(file);
        if (file.clip == null) return;
        if (file.drugFx == null)
            file.drugFx = DrugSongPostProcessor.Plan(file.id,
                file.clip.length, doseLevel);
        RegisterAlteredSongEffect(file);
        if (file.drugFx == null || file.drugFx.baked) return;
        if (file.drugFx.fxType == DrugFxType.None)
        {
            file.drugFx.baked = true;
            return;
        }

        // The initial clean master may still be finishing its asynchronous
        // write. It must not race and overwrite the permanent post-process.
        if (mixAlchemyResultWriteTask != null)
        {
            try { mixAlchemyResultWriteTask.Wait(); }
            catch (Exception exception)
            {
                Debug.LogWarning($"Clean master write failed before Drug FX: {exception.Message}");
            }
            mixAlchemyResultWriteTask = null;
        }
        var cleanClip = file.clip;
        var bakedClip = DrugSongPostProcessor.BakePlanned(cleanClip,
            file.drugFx);
        if (bakedClip == null || bakedClip == cleanClip) return;
        file.clip = bakedClip;
        RegisterAlteredSongEffect(file);
        WriteMusicFileClip(file);
        DestroyTransientAlchemyClip(cleanClip);
    }

    private static void RegisterAlteredSongEffect(MusicFileData file)
    {
        if (file?.alteredStateData == null || file.drugFx == null) return;
        file.alteredStateData.fxSeed = file.drugFx.seed;
        if (file.drugFx.fxType == DrugFxType.None) return;
        if (file.alteredStateData.bakedEffects == null)
            file.alteredStateData.bakedEffects = new List<DrugFxData>();
        for (var index = 0;
             index < file.alteredStateData.bakedEffects.Count; index++)
        {
            var existing = file.alteredStateData.bakedEffects[index];
            if (existing == null || existing.seed != file.drugFx.seed ||
                existing.fxType != file.drugFx.fxType) continue;
            file.alteredStateData.bakedEffects[index] = file.drugFx;
            return;
        }
        file.alteredStateData.bakedEffects.Add(file.drugFx);
    }

    private static int SongAlteredStateLevel(MusicFileData file)
    {
        if (file?.alteredStateData == null ||
            !file.alteredStateData.createdUnderInfluence) return 0;
        return Mathf.Clamp(file.alteredStateData.doseLevel, 0, 4);
    }

    private static bool EnsureAlteredSongMetadata(MusicFileData file)
    {
        if (file == null) return false;
        if (file.alteredStateData != null)
            return file.alteredStateData.createdUnderInfluence;

        // Missing metadata is Normal unless an older version left explicit
        // evidence that this was a drug-task master. This keeps arbitrary old
        // songs out of the new comments/post-processing path while preserving
        // already-created altered masters.
        var legacyLevel = file.drugFx != null && file.drugFx.doseLevel > 0
            ? file.drugFx.doseLevel
            : file.psychedelicFxLevel > 0
                ? file.psychedelicFxLevel
                : file.drugTaskSong ? 1 : 0;
        if (legacyLevel <= 0) return false;
        file.alteredStateData = SongAlteredStateData.Create(
            Mathf.Clamp(legacyLevel, 1, 4), file.drugFx);
        return true;
    }

    private float PillEffectElapsedSeconds()
    {
        if (pillEffectActivatedUtcTicks <= 0) return 0f;
        return Mathf.Max(0f, (float)new TimeSpan(
            DateTime.UtcNow.Ticks - pillEffectActivatedUtcTicks).TotalSeconds);
    }

    private static void ApplyPillGenesAndTags(MixAnalysisResult analysis,
        int level, List<PsychedelicFxEvent> events)
    {
        AddPillTag(analysis.resultTags, "psychedelic");
        AddPillTag(analysis.resultTags, "glitch");
        AddPillTag(analysis.resultTags, "psychedelic-vocal");
        AddPillTag(analysis.resultTags, "psychedelic-beat");
        if (events.Exists(item => item.effect == "VOCAL CHOP" || item.effect == "STUTTER"))
            AddPillTag(analysis.resultTags, "broken_vocal");
        if (events.Exists(item => item.effect == "BITCRUSH")) AddPillTag(analysis.resultTags, "distorted");
        if (level >= 2) AddPillTag(analysis.resultTags, "experimental");
        if (level >= 3) AddPillTag(analysis.resultTags, "unstable");
        analysis.genes.Add(new AudioGene { sourceId = "three_mix_pill", geneId = "glitch",
            type = GeneType.Texture, dominance = 12f + level * 7f, survival = 1f,
            tags = new List<string>(analysis.resultTags) });
    }

    private static void AddPillTag(List<string> tags, string value)
    {
        if (!tags.Exists(tag => string.Equals(tag, value, StringComparison.OrdinalIgnoreCase))) tags.Add(value);
    }

    private void DrawGlobalPillVisualFx(float canvasWidth, float canvasHeight)
    {
        pillVisualFX.SetFoodMix(activeFoodMix, FoodMixActive());
        pillVisualFX.Draw(whiteTexture, new Rect(0f, 0f, canvasWidth, canvasHeight),
            Event.current.mousePosition, stage == Stage.Mix);
        DrawPillMixConsumptionNotice(canvasWidth);
        DrawAlteredExclusiveSfxNotice(canvasWidth, canvasHeight);
    }

    private bool PillMixConsumptionNoticeVisible()
    {
        return playerAlteredState.IsActive && !pillBlackoutActive;
    }

    private void DrawPillMixConsumptionNotice(float canvasWidth)
    {
        if (!PillMixConsumptionNoticeVisible()) return;
        const float noticeWidth = 520f;
        const float noticeHeight = 42f;
        var notice = new Rect((canvasWidth - noticeWidth) * .5f, 42f,
            noticeWidth, noticeHeight);
        GUI.color = new Color(.025f, .010f, .040f, .94f);
        GUI.DrawTexture(notice, whiteTexture);
        GUI.color = new Color(.86f, .62f, 1f, .96f);
        DrawOutline(notice, 2f);
        var style = new GUIStyle(phoneNavStyle)
        {
            alignment = TextAnchor.MiddleCenter,
            fontSize = 13,
            fontStyle = FontStyle.Bold,
            wordWrap = false
        };
        style.normal.textColor = Color.white;
        GUI.color = Color.white;
        GUI.Label(notice,
            SettingsText("完成一次混音后，药效将结束",
                "THE EFFECT ENDS AFTER ONE COMPLETED MIX"), style);
        GUI.color = Color.white;
    }

    private void UpdatePillVisualFxLifecycle()
    {
        if (pillBlackoutActive)
        {
            pillVisualFX.UpdateEffect(true, 1f);
            return;
        }
        var intensity = playerAlteredState.VisualIntensity;
        if (stage == Stage.Mix)
        {
            intensity += CurrentPillFxLevel() * .025f;
            if (mixAlchemyRendering)
                intensity += Mathf.Lerp(0f, .06f, Mathf.Clamp01(
                    (Time.unscaledTime - mixAlchemyRenderStartedAt) /
                    MixAlchemyRenderDuration));
        }
#if UNITY_EDITOR
        if (pillDebugForcedLevel >= 0)
        {
            pillVisualFX.ForceLevel(pillDebugForcedLevel);
            return;
        }
#endif
        pillVisualFX.UpdateEffect(pillEffectActive, intensity);
    }

    private void UpdatePillAudioFxLifecycle()
    {
        if (pillBlackoutActive) return;
        var intensity = playerAlteredState.VisualIntensity;
        if (stage == Stage.Mix)
        {
            intensity += CurrentPillFxLevel() * .025f;
            if (mixAlchemyRendering ||
                (beatSource != null && beatSource.isPlaying) ||
                (vocalSource != null && vocalSource.isPlaying))
                intensity += .06f;
        }
        pillAudioFX.UpdateEffect(pillEffectActive, Mathf.Min(1f, intensity));
    }

    private AudioSource CreatePillMusicAudioSource(string objectName,
        PillAudioRole role)
    {
        var child = new GameObject(objectName);
        child.transform.SetParent(transform, false);
        var source = child.AddComponent<AudioSource>();
        pillAudioFX.Register(source, role);
        return source;
    }

    private void PreparePillAudioAudition(AudioSource source,
        MusicFileData file)
    {
        var level = CurrentPillFxLevel();
        if (source == null || file == null || level <= 0 ||
            !playerAlteredState.IsActive) return;
        var role = file.type == MusicFileType.Beat
            ? PillAudioRole.Beat
            : file.type == MusicFileType.Vocal ||
              file.type == MusicFileType.Adlib
                ? PillAudioRole.Vocal
                : file.type == MusicFileType.FullMix
                    ? PillAudioRole.Song : PillAudioRole.Instrument;
        var openingEvent = level >= 4
            ? PillAudioEvent.BitcrushBurst
            : level == 3
                ? PillAudioEvent.Stutter
                : level == 2
                    ? PillAudioEvent.DelayBurst
                    : PillAudioEvent.FilterSweep;
        var intensity = Mathf.Min(1f,
            playerAlteredState.VisualIntensity + level * .025f + .06f);
        pillAudioFX.PrepareAudition(source, role, intensity, openingEvent);
    }

    private Vector2 PillWaveformVisualOffset(int bar)
        => pillVisualFX.WaveformOffset(bar);

#if UNITY_EDITOR
    public void DebugForcePillVisualLevel(int level)
    {
        pillDebugForcedLevel = Mathf.Clamp(level, -1, 4);
        if (pillDebugForcedLevel < 0) UpdatePillVisualFxLifecycle();
        else pillVisualFX.ForceLevel(pillDebugForcedLevel);
    }

    public void DebugTriggerPillBurst(PillGlitchBurst burst)
    {
        pillVisualFX.TriggerBurst(burst);
    }

    public void DebugConfigurePillCursor(bool enabled, float smoothTime,
        float driftStrength, float maxOffset, float ghostOpacity,
        float overshoot)
    {
        pillVisualFX.ConfigureDebugCursor(enabled, new PillCursorSettings {
            smoothTime = Mathf.Clamp(smoothTime, .01f, .5f),
            driftStrength = Mathf.Clamp(driftStrength, 0f, 15f),
            maxOffset = Mathf.Clamp(maxOffset, 1f, 140f),
            ghostOpacity = Mathf.Clamp01(ghostOpacity),
            overshoot = Mathf.Clamp(overshoot, 0f, 35f)
        });
    }

    public void DebugConfigurePillAudio(bool enabled, bool active,
        float intensity, float pitchDrift, float delayMix,
        float vocalSpaceMix, float stereoDrift, float filterAmount,
        float stutterFrequency, float bitcrushAmount)
    {
        pillAudioFX.ConfigureDebug(enabled, active, intensity,
            new PillAudioSettings {
                pitchDriftCents = Mathf.Clamp(pitchDrift, 0f, 90f),
                delayMix = Mathf.Clamp01(delayMix),
                vocalSpaceMix = Mathf.Clamp01(vocalSpaceMix),
                stereoDrift = Mathf.Clamp(stereoDrift, 0f, .8f),
                filterAmount = Mathf.Clamp01(filterAmount),
                stutterFrequency = Mathf.Clamp01(stutterFrequency),
                bitcrushAmount = Mathf.Clamp01(bitcrushAmount)
            });
    }

    public void DebugTriggerPillAudioEvent(PillAudioEvent audioEvent)
    {
        pillAudioFX.Trigger(audioEvent);
    }
#endif
}
