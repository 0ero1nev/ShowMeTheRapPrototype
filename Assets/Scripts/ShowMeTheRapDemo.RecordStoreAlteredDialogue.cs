using System;
using UnityEngine;

public sealed partial class ShowMeTheRapDemo
{
    private struct RecordStoreAlteredDialogueLine
    {
        public bool player;
        public string chinese;
        public string english;

        public RecordStoreAlteredDialogueLine(bool player, string chinese,
            string english)
        {
            this.player = player;
            this.chinese = chinese;
            this.english = english;
        }
    }

    private bool recordStoreAlteredDialogueActive;
    private int recordStoreAlteredDialogueLevel;
    private int recordStoreAlteredDialogueVariant;
    private int recordStoreAlteredDialogueLineIndex;
    private float recordStoreAlteredDialogueLineStartedAt;
    private int recordStoreAlteredDialogueLastVisibleCount;
    private readonly int[] recordStoreAlteredDialogueSeenMasks = new int[5];
    private int recordStoreAlteredDialogueLastKey = -1;

    private bool RecordStoreAlteredDialogueOptionAvailable()
    {
        // The owner observes the player's current state. Song metadata is
        // deliberately not consulted here.
        return playerAlteredState.IsActive && CurrentPillFxLevel() > 0;
    }

    private void BeginRecordStoreAlteredDialogue()
    {
        if (!RecordStoreAlteredDialogueOptionAvailable()) return;
        BeginRecordStoreAlteredDialogue(CurrentPillFxLevel());
    }

    private void BeginRecordStoreAlteredDialogue(int level)
    {
        level = Mathf.Clamp(level, 1, 4);
        recordStoreAlteredDialogueActive = true;
        recordStoreAlteredDialogueLevel = level;
        recordStoreAlteredDialogueVariant =
            ChooseRecordStoreAlteredDialogueVariant(level);
        recordStoreAlteredDialogueLineIndex = 0;
        recordStoreAlteredDialogueLineStartedAt = Time.unscaledTime;
        recordStoreAlteredDialogueLastVisibleCount = 0;
        recordStoreOwnerNotice = "";
        recordStoreOwnerShowingSales = false;
        recordStorePage = RecordStorePageAlteredDialogue;
    }

    private int ChooseRecordStoreAlteredDialogueVariant(int level)
    {
        level = Mathf.Clamp(level, 1, 4);
        var count = RecordStoreAlteredDialogueVariantCount(level);
        var seen = recordStoreAlteredDialogueSeenMasks[level];

        // The first Level 4 conversation is the owner's unambiguous boundary.
        if (level == 4 && seen == 0)
            return MarkRecordStoreAlteredDialogueSeen(level, 0);

        var allSeenMask = (1 << count) - 1;
        if ((seen & allSeenMask) == allSeenMask)
        {
            seen = 0;
            recordStoreAlteredDialogueSeenMasks[level] = 0;
        }

        var seed = unchecked((int)(pillEffectActivatedUtcTicks ^
                                   (pillEffectActivatedUtcTicks >> 32)));
        var start = AlteredDialoguePositiveModulo(
            seed + level * 17 + BitCount(seen) * 11,
            count);
        for (var offset = 0; offset < count; offset++)
        {
            var candidate = (start + offset) % count;
            var key = level * 16 + candidate;
            if ((seen & (1 << candidate)) != 0) continue;
            if (count > 1 && key == recordStoreAlteredDialogueLastKey)
                continue;
            return MarkRecordStoreAlteredDialogueSeen(level, candidate);
        }

        var fallback = AlteredDialoguePositiveModulo(start + 1, count);
        return MarkRecordStoreAlteredDialogueSeen(level, fallback);
    }

    private int MarkRecordStoreAlteredDialogueSeen(int level, int variant)
    {
        recordStoreAlteredDialogueSeenMasks[level] |= 1 << variant;
        recordStoreAlteredDialogueLastKey = level * 16 + variant;
        return variant;
    }

    private static int AlteredDialoguePositiveModulo(int value, int divisor)
    {
        var result = value % divisor;
        return result < 0 ? result + divisor : result;
    }

    private static int BitCount(int value)
    {
        var count = 0;
        while (value != 0)
        {
            count += value & 1;
            value >>= 1;
        }
        return count;
    }

    private static int RecordStoreAlteredDialogueVariantCount(int level)
    {
        switch (Mathf.Clamp(level, 1, 4))
        {
            case 1: return 3;
            case 2: return 3;
            case 3: return 4;
            default: return 5;
        }
    }

    private void DrawRecordStoreAlteredDialogue()
    {
        if (!recordStoreAlteredDialogueActive)
        {
            recordStorePage = RecordStorePageOwner;
            return;
        }

        var lines = RecordStoreAlteredDialogueLines(
            recordStoreAlteredDialogueLevel,
            recordStoreAlteredDialogueVariant);
        if (lines == null || lines.Length == 0)
        {
            FinishRecordStoreAlteredDialogue();
            return;
        }

        recordStoreAlteredDialogueLineIndex = Mathf.Clamp(
            recordStoreAlteredDialogueLineIndex, 0, lines.Length - 1);
        var line = lines[recordStoreAlteredDialogueLineIndex];
        var text = SettingsText(line.chinese, line.english);
        const float charactersPerSecond = 20f;
        var visibleCount = Mathf.Clamp(Mathf.FloorToInt(
            (Time.unscaledTime - recordStoreAlteredDialogueLineStartedAt) *
            charactersPerSecond), 0, text.Length);
        var complete = visibleCount >= text.Length;

        DrawRecordStoreOwnerPortrait();
        var panel = new Rect(58f, 552f, 1064f, 164f);
        DrawFeyaDialogueFrame(panel);

        if (Event.current.type == EventType.Repaint)
            UpdatePixelDialogueBlip(text, visibleCount,
                ref recordStoreAlteredDialogueLastVisibleCount,
                line.player ? .78f : .91f, .020f, .70f);

        var speakerStyle = new GUIStyle(smallStyle)
        {
            fontSize = 14,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleLeft
        };
        speakerStyle.normal.textColor = line.player ? beatIce : acid;
        GUI.Label(new Rect(panel.x + 30f, panel.y + 13f,
                panel.width - 60f, 25f),
            line.player
                ? Loc("story.dialogue.me")
                : Loc("story.record_store.owner.name"), speakerStyle);

        var dialogueStyle = new GUIStyle(bodyStyle)
        {
            fontSize = 21,
            alignment = TextAnchor.UpperLeft,
            wordWrap = true,
            padding = new RectOffset(0, 0, 0, 0)
        };
        dialogueStyle.normal.textColor = Color.white;
        GUI.Label(new Rect(panel.x + 34f, panel.y + 44f,
                panel.width - 68f, 88f),
            text.Substring(0, visibleCount), dialogueStyle);
        DrawFeyaContinueMarker(panel, complete);

        UseHandCursor(panel);
        if (!UiButton(panel, GUIContent.none, GUIStyle.none)) return;
        if (!complete)
        {
            recordStoreAlteredDialogueLineStartedAt = Time.unscaledTime -
                text.Length / charactersPerSecond;
            recordStoreAlteredDialogueLastVisibleCount = text.Length;
            return;
        }

        if (recordStoreAlteredDialogueLineIndex < lines.Length - 1)
        {
            recordStoreAlteredDialogueLineIndex++;
            recordStoreAlteredDialogueLineStartedAt = Time.unscaledTime;
            recordStoreAlteredDialogueLastVisibleCount = 0;
            PlayReleaseSfx(releaseTickClip,
                .90f + recordStoreAlteredDialogueLineIndex * .01f, .28f);
            return;
        }

        FinishRecordStoreAlteredDialogue();
    }

    private string CurrentRecordStoreAlteredDialogueText()
    {
        var lines = RecordStoreAlteredDialogueLines(
            recordStoreAlteredDialogueLevel,
            recordStoreAlteredDialogueVariant);
        if (lines == null || lines.Length == 0) return "";
        var line = lines[Mathf.Clamp(recordStoreAlteredDialogueLineIndex,
            0, lines.Length - 1)];
        return SettingsText(line.chinese, line.english);
    }

    private void FinishRecordStoreAlteredDialogue()
    {
        CancelRecordStoreAlteredDialogue();
        recordStorePage = RecordStorePageOwner;
    }

    private void CancelRecordStoreAlteredDialogue()
    {
        recordStoreAlteredDialogueActive = false;
        recordStoreAlteredDialogueLineIndex = 0;
        recordStoreAlteredDialogueLastVisibleCount = 0;
    }

    private void ResetRecordStoreAlteredDialogueSession()
    {
        CancelRecordStoreAlteredDialogue();
        Array.Clear(recordStoreAlteredDialogueSeenMasks, 0,
            recordStoreAlteredDialogueSeenMasks.Length);
        recordStoreAlteredDialogueLastKey = -1;
    }

    private static RecordStoreAlteredDialogueLine OwnerLine(string chinese,
        string english)
    {
        return new RecordStoreAlteredDialogueLine(false, chinese, english);
    }

    private static RecordStoreAlteredDialogueLine PlayerLine(string chinese,
        string english)
    {
        return new RecordStoreAlteredDialogueLine(true, chinese, english);
    }

    private static RecordStoreAlteredDialogueLine[]
        RecordStoreAlteredDialogueLines(int level, int variant)
    {
        switch (Mathf.Clamp(level, 1, 4))
        {
            case 1: return RecordStoreAlteredLevelOneLines(variant);
            case 2: return RecordStoreAlteredLevelTwoLines(variant);
            case 3: return RecordStoreAlteredLevelThreeLines(variant);
            default: return RecordStoreAlteredLevelFourLines(variant);
        }
    }

    private static RecordStoreAlteredDialogueLine[]
        RecordStoreAlteredLevelOneLines(int variant)
    {
        switch (AlteredDialoguePositiveModulo(variant, 3))
        {
            case 0:
                return new[]
                {
                    PlayerLine("最近卖得怎么样？", "How are sales?"),
                    OwnerLine("还行。", "Not bad."),
                    PlayerLine("具体呢？", "Like, how many?"),
                    OwnerLine("你今天还挺关心生意。",
                        "You're pretty interested in sales today."),
                    PlayerLine("一直都挺关心。", "I'm always interested."),
                    OwnerLine("是吗。", "Are you.")
                };
            case 1:
                return new[]
                {
                    OwnerLine("还有事？", "Anything else?"),
                    PlayerLine("没了。", "Nope."),
                    OwnerLine("那你怎么还在这？",
                        "Then why are you still here?"),
                    PlayerLine("待会儿。", "Just hanging out."),
                    OwnerLine("行。", "Alright.")
                };
            default:
                return new[]
                {
                    PlayerLine("我感觉下一张会卖得更好。",
                        "I think the next one's gonna sell even better."),
                    OwnerLine("挺好。", "Good."),
                    PlayerLine("真的，我最近状态特别好。",
                        "Seriously. I've been feeling really good lately."),
                    OwnerLine("听出来了。", "I can tell.")
                };
        }
    }

    private static RecordStoreAlteredDialogueLine[]
        RecordStoreAlteredLevelTwoLines(int variant)
    {
        switch (AlteredDialoguePositiveModulo(variant, 3))
        {
            case 0:
                return new[]
                {
                    PlayerLine("最近卖得怎么样？", "How are sales?"),
                    OwnerLine("刚跟你说了。", "I just told you."),
                    PlayerLine("说了吗？", "You did?"),
                    OwnerLine("嗯。", "Yeah."),
                    PlayerLine("多少？", "How many?"),
                    OwnerLine("四十七。", "Forty-seven."),
                    PlayerLine("不错。", "Not bad."),
                    OwnerLine("这次记住。", "Try to remember this time.")
                };
            case 1:
                return new[]
                {
                    OwnerLine("你是不是来补货的？",
                        "Weren't you here to restock?"),
                    PlayerLine("对。", "Yeah."),
                    OwnerLine("那你把东西放下啊。",
                        "Then put the records down."),
                    PlayerLine("哦。", "Oh."),
                    OwnerLine("……", "..."),
                    PlayerLine("怎么了？", "What?"),
                    OwnerLine("没事。", "Nothing.")
                };
            default:
                return new[]
                {
                    PlayerLine("我刚是不是来过？", "Was I just here?"),
                    OwnerLine("十分钟前。", "Ten minutes ago."),
                    PlayerLine("哦。", "Oh."),
                    OwnerLine("你今天挺忙啊。", "Busy day, huh.")
                };
        }
    }

    private static RecordStoreAlteredDialogueLine[]
        RecordStoreAlteredLevelThreeLines(int variant)
    {
        switch (AlteredDialoguePositiveModulo(variant, 4))
        {
            case 0:
                return new[]
                {
                    PlayerLine("最近卖得怎么样？", "How are sales?"),
                    OwnerLine("你今天第三次问了。",
                        "That's the third time you've asked me today."),
                    PlayerLine("是吗？", "Really?"),
                    OwnerLine("是。", "Yeah."),
                    PlayerLine("那卖得怎么样？", "So how are sales?"),
                    OwnerLine("……", "..."),
                    OwnerLine("还行。", "They're fine.")
                };
            case 1:
                return new[]
                {
                    PlayerLine("你刚才叫我？", "Did you just call me?"),
                    OwnerLine("没有。", "No."),
                    PlayerLine("哦。", "Oh."),
                    OwnerLine("……", "..."),
                    PlayerLine("怎么了？", "What?"),
                    OwnerLine("没事。", "Nothing.")
                };
            case 2:
                return new[]
                {
                    PlayerLine("这歌你听了吗？",
                        "Did you listen to the track?"),
                    OwnerLine("听了。", "Yeah."),
                    PlayerLine("你觉得怎么样？", "What'd you think?"),
                    OwnerLine("还行。", "It's alright."),
                    PlayerLine("我也觉得。", "Yeah, I thought so too."),
                    OwnerLine("嗯。", "Mm."),
                    PlayerLine("……", "..."),
                    OwnerLine("……", "..."),
                    PlayerLine("你刚才是不是说话了？",
                        "Did you just say something?"),
                    OwnerLine("没有。", "No.")
                };
            default:
                return new[]
                {
                    OwnerLine("最近新歌做得怎么样？",
                        "How's the new stuff coming along?"),
                    PlayerLine("特别好。", "Really good."),
                    OwnerLine("那就行。", "Good."),
                    PlayerLine("我现在有特别多想法。",
                        "I've got so many ideas right now."),
                    OwnerLine("看得出来。", "I can tell."),
                    PlayerLine("怎么看出来的？", "How can you tell?"),
                    OwnerLine("猜的。", "Lucky guess.")
                };
        }
    }

    private static RecordStoreAlteredDialogueLine[]
        RecordStoreAlteredLevelFourLines(int variant)
    {
        switch (AlteredDialoguePositiveModulo(variant, 5))
        {
            case 0:
                return new[]
                {
                    PlayerLine("最近卖得怎么样？", "How are sales?"),
                    OwnerLine("先等会儿。", "Hold on."),
                    PlayerLine("怎么了？", "What?"),
                    OwnerLine("你今天别在我店里待太久。",
                        "Don't hang around here too long today."),
                    PlayerLine("为什么？", "Why?"),
                    OwnerLine("我不想知道你吃了什么。",
                        "I don't wanna know what you took."),
                    PlayerLine("我什么都没吃。", "I didn't take anything."),
                    OwnerLine("那更奇怪了。", "That's even weirder.")
                };
            case 1:
                return new[]
                {
                    OwnerLine("专辑放那就行。",
                        "Just leave the records there."),
                    PlayerLine("我还想待会儿。",
                        "I wanna hang around for a bit."),
                    OwnerLine("别。", "Don't."),
                    PlayerLine("为什么？", "Why?"),
                    OwnerLine("因为这是我的店。", "Because it's my store.")
                };
            case 2:
                return new[]
                {
                    PlayerLine("你是不是一直在看我？",
                        "Have you been watching me?"),
                    OwnerLine("没有。", "No."),
                    PlayerLine("有。", "You have."),
                    OwnerLine("我在看你别撞我架子。",
                        "I'm watching you not knock over my shelves.")
                };
            case 3:
                return new[]
                {
                    PlayerLine("最近卖了多少？", "How many did we sell?"),
                    OwnerLine("五十二。", "Fifty-two."),
                    PlayerLine("五十二什么？", "Fifty-two what?"),
                    OwnerLine("……", "..."),
                    PlayerLine("怎么了？", "What?"),
                    OwnerLine("没什么。", "Nothing."),
                    OwnerLine("你今天早点回去吧。",
                        "Maybe head home early today.")
                };
            default:
                return new[]
                {
                    PlayerLine("你是不是觉得我不太对？",
                        "You think I'm acting weird?"),
                    OwnerLine("是。", "Yeah."),
                    PlayerLine("哪里？", "How?"),
                    OwnerLine("我不想参与。", "I don't wanna get involved.")
                };
        }
    }
}
