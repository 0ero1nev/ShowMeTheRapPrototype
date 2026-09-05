using System.Collections.Generic;
using UnityEngine;

public sealed partial class ShowMeTheRapDemo
{
    private NovaRadioStoryState novaRadioStory = new NovaRadioStoryState();
    private float novaRadioNextRevealAt;

    private void UnlockNovaRadioStory()
    {
        if (!NovaRadioStoryPolicy.ShouldUnlock(emoBoyRequest.beatCompleted,
                novaRadioStory.unlocked))
            return;
        novaRadioStory = new NovaRadioStoryState
        {
            unlocked = true,
            unread = true
        };
        novaRadioNextRevealAt = Time.unscaledTime + .34f;
        taskUnread = contactsUnread = true;
        phoneNotificationWasPending = false;
    }

    private void RestoreNovaRadioStoryAfterLoad(bool hadSavedState)
    {
        if (NovaRadioStoryPolicy.ShouldUnlock(emoBoyRequest.beatCompleted,
                novaRadioStory.unlocked))
        {
            novaRadioStory.unlocked = true;
            // Existing careers that already delivered the chapter-two beat
            // should receive this newly authored follow-up on first load.
            if (!hadSavedState) novaRadioStory.unread = true;
        }
        novaRadioStory.Normalize();
        novaRadioNextRevealAt = Time.unscaledTime + .34f;
    }

    private string NovaRadioPreview()
    {
        if (novaRadioStory.complete)
            return SettingsText("下一个问题。", "Next question.");
        if (novaRadioStory.radioStarted)
            return SettingsText("LIVE // FEYA 来到电台", "LIVE // FEYA ON AIR");
        return SettingsText("yo 小孩", "yo, kid");
    }

    private void MarkNovaRadioRead()
    {
        novaRadioStory.unread = false;
        taskUnread = AnyPhoneMessageUnread();
        contactsUnread = taskUnread;
        SaveCareerProgress();
    }

    private NovaRadioDialogue.Line[] CurrentNovaRadioLines()
        => novaRadioStory.radioStarted
            ? NovaRadioDialogue.RadioAppearance()
            : NovaRadioDialogue.DirectMessages();

    private bool NovaRadioResponsePending()
        => novaRadioStory.revealCount < CurrentNovaRadioLines().Length;

    private void UpdateNovaRadioReveal()
    {
        if (Event.current != null && Event.current.type != EventType.Layout)
            return;
        if (!NovaRadioResponsePending() ||
            Time.unscaledTime < novaRadioNextRevealAt)
            return;
        novaRadioStory.revealCount++;
        var lines = CurrentNovaRadioLines();
        novaRadioNextRevealAt = Time.unscaledTime +
                                (novaRadioStory.revealCount < lines.Length
                                    ? lines[novaRadioStory.revealCount].delay
                                    : .78f);
        PlayReleaseSfx(releaseTickClip, 1f, .30f);
        if (NovaRadioResponsePending()) return;
        if (novaRadioStory.radioStarted)
        {
            novaRadioStory.complete = true;
            status = SettingsText("NOVA 电台访谈结束", "NOVA RADIO APPEARANCE COMPLETE");
        }
        else
            status = SettingsText("NOVA 等你带 FEYA 上节目",
                "NOVA IS WAITING FOR YOU TO BRING FEYA");
        SaveCareerProgress();
    }

    private List<DjMikeChatLine> BuildNovaRadioConversation()
    {
        var result = new List<DjMikeChatLine>();
        if (novaRadioStory.radioStarted)
            AddNovaRadioLines(result, NovaRadioDialogue.DirectMessages(),
                NovaRadioDialogue.DirectMessages().Length, false);
        var lines = CurrentNovaRadioLines();
        var count = Mathf.Min(novaRadioStory.revealCount, lines.Length);
        AddNovaRadioLines(result, lines, count, novaRadioStory.radioStarted);
        return result;
    }

    private void AddNovaRadioLines(List<DjMikeChatLine> result,
        NovaRadioDialogue.Line[] lines, int count, bool onAir)
    {
        for (var index = 0; index < count; index++)
        {
            var line = lines[index];
            var text = SettingsText(line.chinese, line.english);
            if (onAir &&
                line.speaker != NovaRadioDialogue.Speaker.Player)
                text = (line.speaker == NovaRadioDialogue.Speaker.Feya
                    ? "FEYA"
                    : "NOVA") + "\n" + text;
            result.Add(new DjMikeChatLine
            {
                mine = line.speaker == NovaRadioDialogue.Speaker.Player,
                text = text,
                startsNewConversation = onAir && index == 0
            });
        }
    }

    private void StartNovaRadioAppearance()
    {
        if (!novaRadioStory.unlocked || novaRadioStory.radioStarted ||
            NovaRadioResponsePending())
            return;
        PlayDialogueChoiceConfirm();
        novaRadioStory.radioStarted = true;
        novaRadioStory.complete = false;
        novaRadioStory.revealCount = 0;
        novaRadioNextRevealAt = Time.unscaledTime + .48f;
        phoneScroll = new Vector2(0f, 99999f);
        status = SettingsText("正在接入 NOVA 电台……", "CONNECTING TO NOVA RADIO...");
        SaveCareerProgress();
    }

    private void DrawNovaRadioContactChat(Rect phone)
    {
        var contentX = phone.x + 30f;
        var contentWidth = phone.width - 60f;
        var identityPanel = new Rect(contentX, phone.y + 101f,
            contentWidth, 76f);
        DrawPhoneInsetPanel(identityPanel, new Color(.035f, .020f, .046f),
            false, false);

        if (DrawPhoneActionButton(new Rect(identityPanel.x + 8f,
                identityPanel.y + 11f, 48f, 52f), "<"))
        {
            selectedPublisher = -1;
            phoneAppPage = 1;
            phoneScroll = Vector2.zero;
            return;
        }

        var avatar = new Rect(identityPanel.x + 65f,
            identityPanel.y + 8f, 60f, 60f);
        DrawContactAvatar(avatar, RadioContactIndex, true);
        var nameStyle = new GUIStyle(phoneContactNameStyle)
        {
            alignment = TextAnchor.MiddleLeft,
            fontSize = 16,
            fontStyle = FontStyle.Bold,
            clipping = TextClipping.Clip,
            wordWrap = false,
            padding = new RectOffset(0, 0, 0, 0)
        };
        var roleStyle = new GUIStyle(phoneNavStyle)
        {
            alignment = TextAnchor.MiddleLeft,
            fontSize = 10,
            clipping = TextClipping.Clip,
            wordWrap = false,
            padding = new RectOffset(0, 0, 0, 0)
        };
        var copyX = avatar.xMax + 11f;
        GUI.color = Color.white;
        GUI.Label(new Rect(copyX, identityPanel.y + 13f,
            identityPanel.xMax - copyX - 10f, 25f), "NOVA", nameStyle);
        GUI.color = beatRose;
        GUI.Label(new Rect(copyX, identityPanel.y + 41f,
                identityPanel.xMax - copyX - 10f, 18f),
            SettingsText("前 RAPPER // 电台主持人",
                "FORMER RAPPER // RADIO HOST"), roleStyle);
        GUI.color = Color.white;

        UpdateNovaRadioReveal();
        DrawPhoneBranchTranscript(phone, contentX, contentWidth,
            BuildNovaRadioConversation(), RadioContactIndex);
        if (NovaRadioResponsePending())
        {
            DrawPhoneTypingIndicator(new Rect(contentX, phone.y + 489f,
                contentWidth, 42f), novaRadioStory.radioStarted
                    ? SettingsText("直播间", "ON AIR")
                    : "NOVA");
            return;
        }

        if (!novaRadioStory.radioStarted)
        {
            if (DrawPhoneActionButton(new Rect(contentX, phone.y + 489f,
                    contentWidth, 52f), SettingsText("带 FEYA 上节目 >",
                    "BRING FEYA ON THE SHOW >"), true))
                StartNovaRadioAppearance();
            return;
        }

        GUI.color = beatLavender;
        GUI.Label(new Rect(contentX, phone.y + 500f,
                contentWidth, 24f),
            SettingsText("NOVA 电台 // 节目已播出",
                "NOVA RADIO // APPEARANCE AIRED"), phoneNavStyle);
        GUI.color = Color.white;
        if (freestyleStoryComplete &&
            DrawPhoneActionButton(new Rect(contentX, phone.y + 542f,
                contentWidth, 46f), SettingsText("进入 FREESTYLE >",
                "ENTER FREESTYLE >"), true))
            StartFreestyleInvite();
    }
}
