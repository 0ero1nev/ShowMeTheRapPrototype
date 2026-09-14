using System.Collections.Generic;
using UnityEngine;

public sealed partial class ShowMeTheRapDemo
{
    private const int EmoBoyContactIndex = 11;
    private EmoBoyRequestState emoBoyRequest = new EmoBoyRequestState();
    private float emoBoyNextRevealAt;
    private bool emoRapUploadOpen;
    private Vector2 emoRapUploadScroll;
    private string emoRapUploadFileId = "";
    private string emoRapUploadError = "";
    private readonly System.Runtime.CompilerServices.ConditionalWeakTable<AudioClip, EmoRapBeatTraits>
        renderedEmoRapTraits = new System.Runtime.CompilerServices.ConditionalWeakTable<AudioClip, EmoRapBeatTraits>();

    private bool EmoRapBeatTaskActive => emoBoyRequest.accepted && !emoBoyRequest.beatCompleted;
    private string EmoRapBrief => SettingsText("吉他 / 情绪 / 808 · Emo Rap",
        "Guitar / Emotion / 808s · Emo Rap");
    private string EmoRapNewRequestSummary => SettingsText(
        "老客户。新阶段。\n", "Returning client. New phase.\n") + EmoRapBrief;

#if UNITY_EDITOR
    // Editor-only shortcut for repeatedly testing the chapter-two request.
    // Internal progression and player builds continue to use the authored
    // post-stream unlock path.
    private static readonly bool DebugTriggerReturningClientOnChapterTwoClick = false;
    private int returningClientDebugPhoneReopenFrame = -1;

    private bool TryTriggerReturningClientOnChapterTwoClick()
    {
        if (!DebugTriggerReturningClientOnChapterTwoClick) return false;

        emoBoyRequest = new EmoBoyRequestState { unlocked = true };
        emoBoyRequest.CaptureStreamContext(
            viralChallengeRecord != null ? viralChallengeRecord.peakViewers : 0,
            viralChallengeRecord != null ? viralChallengeRecord.challengeType : "",
            viralHype);

        // A fresh editor career can enter chapter two through the map shortcut.
        // Seed a complete, valid chapter-one transcript so the returning-client
        // exchange still appears as one continuous conversation.
        heartbreakDialogueStep = 4;
        for (var step = 0; step < heartbreakDialogueChoices.Length; step++)
            heartbreakDialogueChoices[step] = 0;
        heartbreakDialogueRevealCount = HeartbreakResponseLines(3, 0).Count;
        heartbreakDialogueNextRevealAt = Time.unscaledTime;

        internetStudioIntroSeen = true;
        internetStudioIntroActive = false;
        internetStudioActive = false;
        OpenReturningClientDebugConversation();
        // The map hotspot is handled late in the IMGUI pass. Reassert the
        // conversation on the next rendered frame so the map-closing click or
        // another hub control cannot immediately replace the phone state.
        returningClientDebugPhoneReopenFrame = Time.frameCount + 1;
        emoBoyRequest.unread = false;
        listenerContactNew = false;
        taskUnread = AnyPhoneMessageUnread();
        contactsUnread = taskUnread;
        phoneNotificationWasPending = false;
        status = SettingsText(
            "第二章任务调试已触发 · @凌晨两点在线回来了",
            "CHAPTER TWO REQUEST DEBUG · @OnlineAt2AM IS BACK");
        Debug.Log("[DEBUG] Returning-client request triggered from chapter two.");
        return true;
    }

    private void OpenReturningClientDebugConversation()
    {
        phoneOpen = true;
        phoneAppPage = 4;
        selectedPublisher = ListenerContactIndex;
        phoneScroll = new Vector2(0f, 99999f);
        phoneMessagePopupActive = false;
        storeOpen = false;
        notebookOpen = false;
        microphoneInspectOpen = false;
        settingsOpen = false;
        cityMapOpen = false;
    }

    private void ReopenReturningClientDebugConversationIfReady()
    {
        if (returningClientDebugPhoneReopenFrame < 0 ||
            Time.frameCount < returningClientDebugPhoneReopenFrame) return;
        returningClientDebugPhoneReopenFrame = -1;
        OpenReturningClientDebugConversation();
        Debug.Log("[DEBUG] Returning-client conversation opened on the next frame.");
    }
#endif

    private void UnlockEmoBoyAfterStream()
    {
        if (emoBoyRequest.unlocked) return;
        emoBoyRequest.CaptureStreamContext(viralChallengeRecord.peakViewers,
            viralChallengeRecord.challengeType, viralHype);
        emoBoyRequest.unlocked = true;
        NotifyEmoBoyMessage();
    }

    private void NotifyEmoBoyMessage()
    {
        emoBoyRequest.unread = true;
        taskUnread = contactsUnread = true;
        phoneNotificationWasPending = false;
    }

    private string EmoBoyMessagePreview() => emoBoyRequest.beatCompleted
        ? SettingsText("对对对 · 就是这个", "yes yes yes · that's the one")
        : emoBoyRequest.LatestRevision != null ? SettingsText("改改发我 · EMO RAP", "tweak it and send it back · EMO RAP")
        : emoBoyRequest.accepted ? "EMO RAP · " + EmoRapBrief
        : SettingsText("刚看了你直播 · 最后那个 beat 挺狠的",
            "just watched your stream · that last beat went hard");

    private void MarkEmoBoyContactRead()
    {
        emoBoyRequest.unread = false;
        taskUnread = AnyPhoneMessageUnread();
        contactsUnread = taskUnread;
        SaveCareerProgress();
    }

    private void DrawEmoBoyInteractiveChat(Rect phone, float contentX, float contentWidth)
    {
        if (emoRapUploadOpen && EmoRapBeatTaskActive)
        {
            DrawEmoRapUploadPicker(phone, contentX, contentWidth);
            return;
        }
        UpdateEmoBoyDialogueReveal();
        var conversation = BuildEmoBoyConversation();
        DrawPhoneBranchTranscript(phone, contentX, contentWidth, conversation,
            ListenerContactIndex);
        if (EmoBoyResponsePending())
        {
            DrawPhoneTypingIndicator(new Rect(contentX, phone.y + 489f,
                contentWidth, 42f), PublisherName(EmoBoyContactIndex));
            return;
        }

        var choiceStep = emoBoyRequest.beatCompleted
            ? (emoBoyRequest.vocalOffered && emoBoyRequest.vocalChoice < 0 ? 5 : -1)
            : emoBoyRequest.step < EmoBoyDialogue.ChoiceCount ? emoBoyRequest.step : -1;
        var revision = emoBoyRequest.ActiveRevision;
        var options = revision != null && revision.choice < 0
            ? EmoBoyDialogue.RevisionOptions(revision.review.Reason)
            : EmoBoyDialogue.Options(choiceStep);
        if (options.Length > 0)
        {
            for (var option = 0; option < options.Length; option++)
            {
                var reply = new DjMikeReplyOption { text = SettingsText(
                    options[option].chinese, options[option].english) };
                if (DrawDjMikeReplyButton(new Rect(contentX,
                    phone.y + 489f + option * 42f, contentWidth, 38f), reply, option))
                {
                    SelectEmoBoyReply(option);
                    return;
                }
            }
            return;
        }
        DrawEmoRapMissionCard(new Rect(contentX, phone.y + 489f, contentWidth, 126f));
    }

    private List<DjMikeChatLine> BuildEmoBoyConversation()
    {
        // This is one returning-client thread. Preserve the entire chapter-one
        // HEARTBREAK exchange above the new chapter-two conversation.
        var result = BuildHeartbreakConversation();
        AddEmoBoyLines(result, EmoBoyDialogue.Opening(),
            emoBoyRequest.step == 0 ? emoBoyRequest.revealCount : int.MaxValue);
        for (var step = 0; step < emoBoyRequest.step; step++)
        {
            var choice = emoBoyRequest.choices[step];
            AddEmoBoyLines(result, new[] { EmoBoyDialogue.Options(step)[choice] }, 1);
            AddEmoBoyLines(result, emoBoyRequest.Response(step, choice),
                step == emoBoyRequest.step - 1 ? emoBoyRequest.revealCount : int.MaxValue);
        }
        foreach (var revision in emoBoyRequest.revisions)
        {
            result.Add(new DjMikeChatLine { mine = true,
                text = SettingsText("已上传：", "UPLOADED: ") + revision.fileName });
            AddEmoBoyLines(result, EmoBoyDialogue.Revision(revision.review.Reason), revision.revealCount);
            if (revision.choice < 0) continue;
            AddEmoBoyLines(result, new[] { EmoBoyDialogue.RevisionOptions(revision.review.Reason)[revision.choice] }, 1);
            AddEmoBoyLines(result, EmoBoyDialogue.RevisionResponse(revision.review.Reason), revision.responseRevealCount);
        }
        if (!emoBoyRequest.beatCompleted) return result;
        if (!string.IsNullOrEmpty(emoBoyRequest.submittedFileName))
            result.Add(new DjMikeChatLine { mine = true,
                text = SettingsText("已上传：", "UPLOADED: ") + emoBoyRequest.submittedFileName });
        AddEmoBoyLines(result, EmoBoyDialogue.Completion(emoBoyRequest.vocalOffered),
            emoBoyRequest.completionRevealCount);
        if (emoBoyRequest.vocalChoice >= 0)
        {
            AddEmoBoyLines(result, new[] { EmoBoyDialogue.Options(5)[emoBoyRequest.vocalChoice] }, 1);
            AddEmoBoyLines(result, EmoBoyDialogue.Response(5, emoBoyRequest.vocalChoice),
                emoBoyRequest.vocalRevealCount);
        }
        return result;
    }

    private void AddEmoBoyLines(List<DjMikeChatLine> result,
        EmoBoyDialogue.Line[] lines, int count)
    {
        for (var i = 0; i < lines.Length && i < count; i++)
            result.Add(new DjMikeChatLine { mine = lines[i].mine,
                text = SettingsText(lines[i].chinese, lines[i].english) });
    }

    private EmoBoyDialogue.Line[] CurrentEmoBoyRevealLines()
    {
        if (emoBoyRequest.ActiveRevision != null) return emoBoyRequest.ActiveRevision.CurrentLines();
        if (!emoBoyRequest.beatCompleted) return emoBoyRequest.CurrentLines();
        return emoBoyRequest.vocalChoice < 0
            ? EmoBoyDialogue.Completion(emoBoyRequest.vocalOffered)
            : EmoBoyDialogue.Response(5, emoBoyRequest.vocalChoice);
    }

    private int EmoBoyRevealCount => emoBoyRequest.ActiveRevision != null
        ? emoBoyRequest.ActiveRevision.RevealCount : !emoBoyRequest.beatCompleted
        ? emoBoyRequest.revealCount : emoBoyRequest.vocalChoice < 0
        ? emoBoyRequest.completionRevealCount : emoBoyRequest.vocalRevealCount;

    private bool EmoBoyResponsePending() => EmoBoyRevealCount < CurrentEmoBoyRevealLines().Length;

    private void SelectEmoBoyReply(int choice)
    {
        if (choice < 0 || choice > 2 || EmoBoyResponsePending()) return;
        if (emoBoyRequest.beatCompleted)
        {
            if (!emoBoyRequest.vocalOffered || emoBoyRequest.vocalChoice >= 0) return;
            emoBoyRequest.vocalChoice = choice;
            emoBoyRequest.vocalRevealCount = 0;
        }
        else if (emoBoyRequest.ActiveRevision != null)
        {
            if (!emoBoyRequest.SelectRevisionReply(choice)) return;
        }
        else if (!emoBoyRequest.SelectReply(choice)) return;
        PlayDialogueChoiceConfirm();
        emoBoyNextRevealAt = Time.unscaledTime + .62f;
        phoneScroll = new Vector2(0f, 99999f);
        SaveCareerProgress();
    }

    private void UpdateEmoBoyDialogueReveal()
    {
        // Keep the transcript/control tree unchanged between layout and input
        // or repaint, including while the player is dragging its scrollbar.
        if (Event.current != null && Event.current.type != EventType.Layout) return;
        if (!EmoBoyResponsePending() || Time.unscaledTime < emoBoyNextRevealAt) return;
        var revision = emoBoyRequest.ActiveRevision;
        if (revision != null)
        {
            if (revision.choice < 0) revision.revealCount++;
            else revision.responseRevealCount++;
        }
        else if (!emoBoyRequest.beatCompleted) emoBoyRequest.revealCount++;
        else if (emoBoyRequest.vocalChoice < 0) emoBoyRequest.completionRevealCount++;
        else emoBoyRequest.vocalRevealCount++;
        var lines = CurrentEmoBoyRevealLines();
        var next = EmoBoyRevealCount;
        emoBoyNextRevealAt = Time.unscaledTime + (next < lines.Length ? lines[next].delay : .78f);
        PlayReleaseSfx(releaseTickClip, 1f, .30f);
        if (!EmoBoyResponsePending())
        {
            if (emoBoyRequest.beatCompleted && emoBoyRequest.vocalChoice >= 0)
                ReceiveEmoBoyVocal();
            SaveCareerProgress();
        }
    }

    private void DrawEmoRapMissionCard(Rect card)
    {
        DrawPhoneInsetPanel(card, new Color(.065f, .035f, .072f), false, false);
        var title = new GUIStyle(phoneContactNameStyle) { fontSize = 14 };
        var body = new GUIStyle(phoneNavStyle) { fontSize = 11, wordWrap = true };
        GUI.color = beatRose;
        GUI.Label(new Rect(card.x + 14f, card.y + 8f, card.width - 28f, 24f),
            emoBoyRequest.beatCompleted ? SettingsText("任务完成 // EMO RAP", "COMPLETED // EMO RAP")
                : emoBoyRequest.LatestRevision != null ? SettingsText("等待修改 // EMO RAP", "REVISION // EMO RAP")
                : emoBoyRequest.accepted ? SettingsText("当前任务 // EMO RAP", "CURRENT TASK // EMO RAP")
                : SettingsText("新请求 // EMO RAP", "NEW REQUEST // EMO RAP"), title);
        GUI.color = Color.white;
        GUI.Label(new Rect(card.x + 14f, card.y + 34f, card.width - 28f, 36f),
            emoBoyRequest.vocalReceived ? EmoBoyDialogue.VocalFileName : EmoRapReviewSummary(), body);
        if (!emoBoyRequest.beatCompleted)
        {
            if (DrawPhoneActionButton(new Rect(card.x + 14f, card.y + 78f,
                card.width - 28f, 38f), emoBoyRequest.accepted
                    ? emoBoyRequest.LatestRevision != null
                        ? SettingsText("重新上传 >", "UPLOAD REVISION >")
                        : SettingsText("上传文件 >", "UPLOAD FILE >")
                    : SettingsText("接受任务 >", "ACCEPT REQUEST >"), true))
            {
                if (emoBoyRequest.accepted) OpenEmoRapUploadPicker();
                else AcceptEmoRapBeatTask();
            }
        }
        else if (emoBoyRequest.vocalOffered && emoBoyRequest.vocalChoice >= 0 && !emoBoyRequest.vocalReceived)
        {
            if (DrawPhoneActionButton(new Rect(card.x + 14f, card.y + 78f,
                card.width - 28f, 38f), SettingsText("接收文件 >", "RECEIVE FILE >")))
                ReceiveEmoBoyVocal();
        }
        else
            GUI.Label(new Rect(card.x + 14f, card.y + 78f, card.width - 28f, 30f),
                emoBoyRequest.vocalReceived ? SettingsText("已存入作品文档", "SAVED TO PROJECT FILES")
                : SettingsText("文件已交付", "FILE DELIVERED"), body);
    }

    private string EmoRapReviewSummary()
    {
        var review = emoBoyRequest.beatCompleted ? new EmoRapBeatReview {
            guitar = true, emotion = true, bass = true } : emoBoyRequest.LatestRevision?.review;
        if (review == null) return EmoRapNewRequestSummary;
        var checks = SettingsText("吉他", "GUITAR") +
                     (review.guitar ? " ✓" : " ×") + " / " +
                     SettingsText("情绪", "EMOTION") +
                     (review.emotion ? " ✓" : " ×") + " / 808" +
                     (review.bass ? " ✓" : " ×");
        if (emoBoyRequest.beatCompleted) return checks;
        var missing = new List<string>();
        if (!review.guitar) missing.Add(SettingsText("吉他", "GUITAR"));
        if (!review.emotion) missing.Add(SettingsText("情绪", "EMOTION"));
        if (!review.bass) missing.Add("808");
        return checks + "\n" + SettingsText("未通过：", "FAILED: ") +
               string.Join(" / ", missing) + SettingsText(
                   " · 修改后重新上传", " · UPLOAD A REVISION");
    }

    private static bool EmoRapUploadHasAudio(AudioClip clip)
    {
        if (clip == null || clip.samples <= 0 || clip.channels <= 0) return false;
        var frames = Mathf.Min(4096, clip.samples);
        var samples = new float[frames * clip.channels];
        // Bounded silence check, not musical/style classification.
        for (var window = 0; window < 8; window++)
        {
            if (!clip.GetData(samples, (clip.samples - frames) * window / 7)) return false;
            foreach (var sample in samples)
                if (!float.IsNaN(sample) && !float.IsInfinity(sample) && Mathf.Abs(sample) > .002f) return true;
        }
        return false;
    }

    private void AcceptEmoRapBeatTask()
    {
        if (!emoBoyRequest.Accept()) return;
        emoBoyRequest.unread = false;
        PlayDialogueChoiceConfirm();
        status = SettingsText("已接受 EMO RAP 任务 · 点击上传文件交付",
            "EMO RAP ACCEPTED · UPLOAD A FILE TO DELIVER");
        SaveCareerProgress();
    }

    private static bool IsEmoRapUploadCandidate(MusicFileData file)
    {
        if (!MusicFileRecordIsVisible(file)) return false;
        // Adlibs are voice recordings too. Mixed songs remain eligible as a
        // finished-file category; this is not audio-content classification.
        return file.type == MusicFileType.Beat || file.type == MusicFileType.Melody ||
            file.type == MusicFileType.SFX || file.type == MusicFileType.Sample ||
            file.type == MusicFileType.FullMix;
    }

    private List<MusicFileData> EmoRapUploadFiles()
        => firstChapterMusicLibrary.FindAll(IsEmoRapUploadCandidate);

    private void OpenEmoRapUploadPicker()
    {
        if (!emoBoyRequest.CanUpload) return;
        EnsureFirstChapterMusicLibrary();
        emoRapUploadFileId = "";
        emoRapUploadError = "";
        emoRapUploadScroll = Vector2.zero;
        emoRapUploadOpen = true;
    }

    private void CloseEmoRapUploadPicker()
    {
        emoRapUploadOpen = false;
        emoRapUploadFileId = "";
        emoRapUploadError = "";
    }

    private void DrawEmoRapUploadPicker(Rect phone, float contentX, float contentWidth)
    {
        var panel = new Rect(contentX, phone.y + 187f, contentWidth, 292f);
        DrawPhoneInsetPanel(panel, new Color(.012f, .012f, .022f), false, false);
        var title = new GUIStyle(phoneContactNameStyle) { fontSize = 14 };
        var body = new GUIStyle(phoneNavStyle) { fontSize = 11, wordWrap = true };
        GUI.Label(new Rect(panel.x + 12f, panel.y + 8f, panel.width - 24f, 24f),
            SettingsText("上传文件 // 作品文档", "UPLOAD FILE // PROJECT FILES"), title);
        GUI.Label(new Rect(panel.x + 12f, panel.y + 35f, panel.width - 24f, 22f),
            SettingsText("选择一个文件 · 不支持人声 / Adlib", "SELECT A FILE · NO VOCALS / ADLIBS"), body);
        var files = EmoRapUploadFiles();
        var viewport = new Rect(panel.x + 8f, panel.y + 64f, panel.width - 16f, panel.height - 72f);
        var viewHeight = Mathf.Max(viewport.height, files.Count * 62f);
        var viewWidth = viewport.width - 20f;
        emoRapUploadScroll = BeginFunctionalVerticalScrollView(viewport, emoRapUploadScroll,
            new Rect(0f, 0f, viewWidth, viewHeight));
        if (files.Count == 0)
            GUI.Label(new Rect(12f, 24f, viewWidth - 24f, 100f),
                SettingsText("作品文档里暂无可上传文件。\n先保存 Beat、旋律、采样、音效或混音成品，再来上传。",
                    "NO ELIGIBLE FILES YET.\nSAVE A BEAT, MELODY, SAMPLE, SFX OR MIX, THEN COME BACK TO UPLOAD."), body);
        for (var index = 0; index < files.Count; index++)
        {
            var file = files[index];
            var row = new Rect(0f, index * 62f, viewWidth, 56f);
            var selected = file.id == emoRapUploadFileId;
            var hovered = row.Contains(Event.current.mousePosition);
            DrawPhoneInsetPanel(row, selected ? new Color(.16f, .065f, .21f)
                : new Color(.055f, .043f, .073f), hovered, false);
            var name = (selected ? "> " : "") + file.displayName;
            GUI.Label(new Rect(row.x + 10f, row.y + 5f, row.width - 20f, 24f), name,
                FitPhoneContactSingleLineStyle(phoneContactNameStyle, name, row.width - 20f));
            GUI.Label(new Rect(row.x + 10f, row.y + 31f, row.width - 20f, 20f),
                MusicFileDescriptor(file), body);
            if (hovered) UseHandCursor(row);
            if (UiButton(row, GUIContent.none, GUIStyle.none))
            {
                emoRapUploadFileId = file.id;
                emoRapUploadError = "";
            }
        }
        EndFunctionalVerticalScrollView(viewport, ref emoRapUploadScroll, viewHeight);

        var footer = new Rect(contentX, phone.y + 489f, contentWidth, 126f);
        DrawPhoneInsetPanel(footer, new Color(.065f, .035f, .072f), false, false);
        var selectedFile = FindMusicFile(emoRapUploadFileId);
        GUI.Label(new Rect(footer.x + 14f, footer.y + 10f, footer.width - 28f, 54f),
            !string.IsNullOrEmpty(emoRapUploadError) ? emoRapUploadError
                : IsEmoRapUploadCandidate(selectedFile) ? selectedFile.displayName
                : SettingsText("请选择要交付的文件", "SELECT A FILE TO DELIVER"), body);
        var buttonWidth = (footer.width - 38f) * .5f;
        if (DrawPhoneActionButton(new Rect(footer.x + 14f, footer.y + 78f, buttonWidth, 38f),
            SettingsText("取消", "CANCEL")))
        {
            CloseEmoRapUploadPicker();
            return;
        }
        var wasEnabled = GUI.enabled;
        GUI.enabled = wasEnabled && IsEmoRapUploadCandidate(selectedFile);
        var submit = DrawPhoneActionButton(new Rect(footer.xMax - 14f - buttonWidth,
            footer.y + 78f, buttonWidth, 38f), SettingsText("确认上传 >", "UPLOAD >"), true);
        GUI.enabled = wasEnabled;
        if (submit) SubmitEmoRapFile(emoRapUploadFileId);
    }

    private bool SubmitEmoRapFile(string fileId)
    {
        if (!emoBoyRequest.CanUpload) return false;
        var file = FindMusicFile(fileId);
        // Revalidate at confirmation, even if the selection has gone stale.
        if (!IsEmoRapUploadCandidate(file))
        {
            emoRapUploadError = SettingsText("请选择作品文档中的非人声文件。",
                "SELECT A NON-VOCAL FILE FROM PROJECT FILES.");
            return false;
        }
        EnsureMusicFileClip(file);
        if (file.clip == null)
        {
            emoRapUploadError = SettingsText("这个文件的音频暂不可用，请换一个文件。",
                "AUDIO UNAVAILABLE. PLEASE CHOOSE ANOTHER FILE.");
            return false;
        }
        // Rehydrate timeline evidence for files rendered before SFX metadata
        // contributed to the Emo Rap brief.
        ApplySfxSamplerEmoRapEvidence(file, file.sfxPlacements);
        var review = EmoRapBeatPolicy.Evaluate(file);
        if (!EmoRapUploadHasAudio(file.clip)) review = new EmoRapBeatReview();
        if (review.Accepted)
        {
            if (!emoBoyRequest.CompleteBeat(file.id, file.displayName)) return false;
        }
        else if (!emoBoyRequest.RequestRevision(file.id, file.displayName, review)) return false;
        CloseEmoRapUploadPicker();
        phoneScroll = new Vector2(0f, 99999f);
        // Only offer a playable recording. Do not fabricate a vocal from an
        // unrelated sample when the authored asset has not been supplied yet.
        emoBoyRequest.vocalOffered = review.Accepted &&
            Resources.Load<AudioClip>(EmoBoyDialogue.VocalResourcePath) != null;
        emoBoyNextRevealAt = Time.unscaledTime + .62f;
        NotifyEmoBoyMessage();
        studioToast = review.Accepted
            ? SettingsText("EMO RAP 已交付 · 收到新消息",
                "EMO RAP DELIVERED · NEW MESSAGE")
            : SettingsText("@凌晨两点在线听完了 · 看看他的修改意见",
                "@OnlineAt2AM LISTENED · CHECK HIS FEEDBACK");
        studioToastUntil = Time.unscaledTime + 3.4f;
        status = studioToast;
        SaveCareerProgress();
        return true;
    }

    private void ReceiveEmoBoyVocal()
    {
        if (!emoBoyRequest.beatCompleted || !emoBoyRequest.vocalOffered ||
            emoBoyRequest.vocalChoice < 0 || EmoBoyResponsePending() || emoBoyRequest.vocalReceived) return;
        EnsureFirstChapterMusicLibrary();
        var file = FindMusicFile(EmoBoyDialogue.VocalFileId);
        if (file == null)
        {
            var clip = Resources.Load<AudioClip>(EmoBoyDialogue.VocalResourcePath);
            if (clip == null)
            {
                status = SettingsText("录音素材暂不可用，稍后可重试接收。", "RECORDING UNAVAILABLE. TRY RECEIVING IT AGAIN LATER.");
                return;
            }
            file = new MusicFileData { id = EmoBoyDialogue.VocalFileId,
                displayName = EmoBoyDialogue.VocalFileName, type = MusicFileType.Vocal,
                clip = clip, energy = 55f, darkness = 70f,
                tags = new List<string> { "vocal", "emo rap", "emotional" } };
            MixGeneticsSystem.EnsureSeedGenes(file);
            firstChapterMusicLibrary.Add(file);
            WriteMusicFileClip(file);
            SaveFirstChapterMusicLibrary();
        }
        emoBoyRequest.vocalReceived = true;
        RequireMusicLibraryCapacity(MusicFileType.Vocal);
        SaveCareerProgress();
    }
}
