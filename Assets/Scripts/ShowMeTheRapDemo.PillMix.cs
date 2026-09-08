using System;
using System.Collections.Generic;
using UnityEngine;

public sealed partial class ShowMeTheRapDemo
{
    [SerializeField, HideInInspector] private int pillMixesRemaining;
    [SerializeField] private bool pillEffectActive;
    private long pillEffectActivatedUtcTicks;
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
            DrawPhoneUnreadDot(status);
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
        pillSellerContactUnread = false;
        phoneNotificationWasPending = false;
        selectedPublisher = PillSellerContactIndex;
        phoneAppPage = 4;
        phoneScroll = new Vector2(0f, 99999f);
        taskUnread = AnyPhoneMessageUnread();
        contactsUnread = taskUnread;
        SaveCareerProgress();
    }

    private void DrawPillSellerContactChat(Rect phone)
    {
        var contentX = phone.x + 30f;
        var contentWidth = phone.width - 60f;
        var header = new Rect(contentX, phone.y + 101f, contentWidth, 76f);
        DrawPhoneInsetPanel(header, new Color(.027f, .022f, .038f), false, false);
        if (DrawPhoneActionButton(new Rect(header.x + 8f, header.y + 11f, 48f, 52f), "<"))
        {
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

        var conversation = BuildPillSellerConversation();
        DrawPhoneBranchTranscript(phone, contentX, contentWidth, conversation,
            PillSellerContactIndex);
        if (pillSellerDialogueStep >= 2)
        {
            GUI.color = pillEffectActive ? acid : beatLavender;
            GUI.Label(new Rect(contentX, phone.y + 505f, contentWidth, 48f),
                pillEffectActive
                    ? SettingsText("药效已生效 · 完成下一次混音后结束",
                        "EFFECT ACTIVE · ENDS AFTER THE NEXT MIX")
                    : SettingsText("交易完成", "TRANSACTION COMPLETE"), phoneNavStyle);
            GUI.color = Color.white;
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

    private List<DjMikeChatLine> BuildPillSellerConversation()
    {
        var lines = new List<DjMikeChatLine>();
        AddPillLine(lines, false, DisplayPlayerId());
        AddPillLine(lines, true, "？");
        AddPillLine(lines, false, "听说你写歌的");
        AddPillLine(lines, false, "我这有个好东西");
        if (pillSellerDialogueStep <= 0) return lines;
        AddPillLine(lines, true, PillSellerOptions(0)[pillSellerDialogueChoices[0]].text);
        var first = pillSellerDialogueChoices[0];
        if (first == 0) { AddPillLine(lines, false, "不重要"); AddPillLine(lines, false, "重要的是东西"); }
        else if (first == 1) { AddPillLine(lines, false, "好东西"); AddPillLine(lines, true, "……"); AddPillLine(lines, false, "真是好东西"); }
        else { AddPillLine(lines, false, "我还知道你写歌"); AddPillLine(lines, true, "所以？"); AddPillLine(lines, false, "所以才找你"); }
        AddPillLine(lines, false, "💊"); AddPillLine(lines, true, "这什么");
        AddPillLine(lines, false, "灵感"); AddPillLine(lines, true, "？");
        AddPillLine(lines, false, "吃了以后写歌特别牛");
        if (pillSellerDialogueStep <= 1) return lines;
        AddPillLine(lines, true, PillSellerOptions(1)[pillSellerDialogueChoices[1]].text);
        var second = pillSellerDialogueChoices[1];
        if (second == 0) { AddPillLine(lines, false, "真的"); AddPillLine(lines, false, "牛到你自己都听不懂"); }
        else if (second == 1) { AddPillLine(lines, false, "都说了"); AddPillLine(lines, false, "灵感"); }
        else { AddPillLine(lines, false, "你问题好多"); AddPillLine(lines, false, "写歌的时候也这样？"); }
        AddPillLine(lines, false, "一颗 500"); AddPillLine(lines, true, "行");
        AddPillLine(lines, false, "写歌的时候吃"); AddPillLine(lines, true, "什么感觉？");
        AddPillLine(lines, false, "你会听见很多以前听不见的东西");
        AddPillLine(lines, true, "比如？"); AddPillLine(lines, false, "吃了你就知道了");
        return lines;
    }

    private static void AddPillLine(List<DjMikeChatLine> lines, bool mine, string text)
    {
        lines.Add(new DjMikeChatLine { mine = mine, text = text });
    }

    private DjMikeReplyOption[] PillSellerOptions(int step)
    {
        if (step == 0) return new[] {
            new DjMikeReplyOption { text = "你谁？" },
            new DjMikeReplyOption { text = "什么东西？" },
            new DjMikeReplyOption { text = "你怎么知道我名字？" } };
        return new[] {
            new DjMikeReplyOption { text = "真的假的" },
            new DjMikeReplyOption { text = "这到底什么东西" },
            new DjMikeReplyOption { text = "不会吃死人吧" } };
    }

    private void SelectPillSellerReply(int choice)
    {
        if (pillSellerDialogueStep < 0 || pillSellerDialogueStep > 1) return;
        pillSellerPaymentRejected = false;
        pillSellerDialogueChoices[pillSellerDialogueStep] = Mathf.Clamp(choice, 0, 2);
        pillSellerDialogueStep++;
        phoneScroll = new Vector2(0f, 99999f);
        if (pillSellerDialogueStep == 2)
        {
            if (cash >= 500)
            {
                cash -= 500;
                ActivatePillEffectSession();
            }
            else
            {
                pillSellerDialogueStep = 1;
                pillSellerDialogueChoices[1] = -1;
                pillSellerPaymentRejected = true;
                status = SettingsText("现金不足 · 需要 ¥500", "NOT ENOUGH CASH · ¥500 REQUIRED");
            }
        }
        SaveCareerProgressImmediately();
    }

    public void ActivatePillEffectSession()
    {
        pillEffectActive = true;
        pillEffectActivatedUtcTicks = DateTime.UtcNow.Ticks;
        pillMixesRemaining = 0;
        pillAudioFX.BeginSession();
        SaveCareerProgressImmediately();
    }

    public bool PillEffectActive => pillEffectActive;

    private int CurrentPillFxLevel()
    {
        if (!pillEffectActive) return 0;
        var elapsed = PillEffectElapsedSeconds();
        if (mixAlchemyRendering && elapsed >= 12f) return 3;
        return elapsed >= 38f ? 3 : elapsed >= 14f ? 2 : 1;
    }

    private void CompletePillEffectSession()
    {
        if (!pillEffectActive) return;
        pillEffectActive = false;
        pillMixesRemaining = 0;
        pillVisualFX.BeginRecovery(.8f);
        pillAudioFX.BeginRecovery(.8f);
        SaveCareerProgressImmediately();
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
        pillVisualFX.Draw(whiteTexture, new Rect(0f, 0f, canvasWidth, canvasHeight),
            Event.current.mousePosition, stage == Stage.Mix);
    }

    private void UpdatePillVisualFxLifecycle()
    {
        var elapsed = PillEffectElapsedSeconds();
        var intensity = Mathf.Lerp(.35f, .70f, Mathf.Clamp01(elapsed / 48f));
        if (stage == Stage.Mix)
        {
            intensity += .20f;
            if (mixAlchemyRendering)
                intensity += Mathf.Lerp(0f, .10f, Mathf.Clamp01(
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
        var elapsed = PillEffectElapsedSeconds();
        var intensity = Mathf.Lerp(.50f, .72f, Mathf.Clamp01(elapsed / 48f));
        if (stage == Stage.Mix)
        {
            intensity += .20f;
            if (mixAlchemyRendering ||
                (beatSource != null && beatSource.isPlaying) ||
                (vocalSource != null && vocalSource.isPlaying))
                intensity += .10f;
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

    private Vector2 PillWaveformVisualOffset(int bar)
        => pillVisualFX.WaveformOffset(bar);

#if UNITY_EDITOR
    public void DebugForcePillVisualLevel(int level)
    {
        pillDebugForcedLevel = Mathf.Clamp(level, -1, 3);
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
        float intensity, float playbackSpeed, float pitchDrift, float delayMix,
        float vocalSpaceMix, float stereoDrift, float filterAmount,
        float stutterFrequency, float bitcrushAmount)
    {
        pillAudioFX.ConfigureDebug(enabled, active, intensity,
            new PillAudioSettings {
                playbackSpeed = Mathf.Clamp(playbackSpeed, .35f, 1f),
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
