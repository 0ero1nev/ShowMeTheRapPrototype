using System;

public enum FeyaStudioVisitSpeaker
{
    Player,
    Feya,
    Action
}

public enum FeyaStudioVisitCue
{
    None,
    Door,
    Beat
}

[Serializable]
public sealed class FeyaStudioVisitLine
{
    public FeyaStudioVisitSpeaker speaker;
    public string chinese;
    public string english;
    public FeyaStudioVisitCue cue;

    public FeyaStudioVisitLine(FeyaStudioVisitSpeaker speaker,
        string chinese, string english,
        FeyaStudioVisitCue cue = FeyaStudioVisitCue.None)
    {
        this.speaker = speaker;
        this.chinese = chinese;
        this.english = english;
        this.cue = cue;
    }
}

[Serializable]
public sealed class FeyaStudioVisitDefinition
{
    public string id;
    public string titleChinese;
    public string titleEnglish;
    public int weight;
    public bool rare;
    public string beatId;
    public string beatResource;
    public string beatFileName;
    public float beatBpm;
    public string beatKey;
    public FeyaStudioVisitLine[] lines;

    public bool DropsBeat => !string.IsNullOrEmpty(beatId);
}

public static class FeyaStudioVisitDialogue
{
    public const float AppearanceChance = .30f;

    private static FeyaStudioVisitLine P(string cn, string en)
    {
        return new FeyaStudioVisitLine(FeyaStudioVisitSpeaker.Player, cn, en);
    }

    private static FeyaStudioVisitLine F(string cn, string en)
    {
        return new FeyaStudioVisitLine(FeyaStudioVisitSpeaker.Feya, cn, en);
    }

    private static FeyaStudioVisitLine A(string cn, string en,
        FeyaStudioVisitCue cue = FeyaStudioVisitCue.None)
    {
        return new FeyaStudioVisitLine(FeyaStudioVisitSpeaker.Action, cn, en,
            cue);
    }

    public static readonly FeyaStudioVisitDefinition[] All =
    {
        new FeyaStudioVisitDefinition
        {
            id = "01", titleChinese = "第一次回来", titleEnglish = "BACK AGAIN",
            weight = 0,
            lines = new[]
            {
                P("你还真回来了。", "You really came back."),
                F("嗯。", "Yeah."),
                P("什么时候来的？", "When did you get here?"),
                F("刚刚。", "Just now."),
                P("怎么不说一声？", "Why didn't you say anything?"),
                F("你现在知道了。", "You know now."),
                P("……", "..."),
                F("这里还是一点没变。", "Nothing here has changed."),
                P("才过多久。", "It hasn't been that long."),
                F("感觉过了很久。", "It feels like it has."),
                P("你这次待多久？", "How long are you staying this time?"),
                F("不知道。", "Don't know."),
                P("行吧。", "All right."),
                F("你忙你的。", "Go do your thing.")
            }
        },
        new FeyaStudioVisitDefinition
        {
            id = "02", titleChinese = "灯", titleEnglish = "THE LIGHT",
            weight = 12,
            lines = new[]
            {
                F("你这里的灯一直这样吗？", "Has your light always been like that?"),
                P("哪样？", "Like what?"),
                F("响。", "Noisy."),
                P("灯哪会响。", "Lights don't make noise."),
                F("会。", "They do."),
                P("我怎么听不见？", "How come I can't hear it?"),
                F("那挺好的。", "That's probably good."),
                P("为什么？", "Why?"),
                F("不然你以后会一直听见。", "Otherwise you'd hear it forever.")
            }
        },
        new FeyaStudioVisitDefinition
        {
            id = "03", titleChinese = "凌晨", titleEnglish = "AFTER THREE",
            weight = 12,
            lines = new[]
            {
                F("你一般几点做歌？", "What time do you usually make music?"),
                P("不一定。怎么了？", "Whenever. Why?"),
                F("凌晨三点以后做的东西比较好。", "Things made after three in the morning are better."),
                P("为什么？", "Why?"),
                F("不知道。", "Don't know."),
                P("那你怎么得出来的？", "Then how did you figure that out?"),
                F("凌晨三点以后想的。", "I thought of it after three in the morning.")
            }
        },
        new FeyaStudioVisitDefinition
        {
            id = "04", titleChinese = "椅子", titleEnglish = "THE CHAIR",
            weight = 12,
            lines = new[]
            {
                F("这椅子不错。", "This chair is good."),
                P("那把？", "That one?"),
                F("嗯。", "Yeah."),
                P("坐得我腰疼。", "It wrecks my back."),
                F("不是拿来坐的。", "It's not for sitting."),
                P("那拿来干嘛？", "What's it for, then?"),
                F("刚刚踢了一下，声音很好。", "I kicked it just now. Sounded great."),
                P("……", "..."),
                F("再踢一下给我听。", "Kick it again for me.")
            }
        },
        new FeyaStudioVisitDefinition
        {
            id = "05", titleChinese = "听玩家的歌", titleEnglish = "YOUR NEW TRACK",
            weight = 12,
            lines = new[]
            {
                F("我听你新歌了。", "I heard your new track."),
                P("怎么样？", "How was it?"),
                F("第二遍比第一遍好。", "The second listen was better than the first."),
                P("那就是好听？", "So you liked it?"),
                F("我没这么说。", "I didn't say that."),
                P("那你为什么听第二遍？", "Then why did you listen twice?"),
                F("所以我说第二遍比较好。", "That's why I said the second listen was better.")
            }
        },
        new FeyaStudioVisitDefinition
        {
            id = "06", titleChinese = "什么都没干", titleEnglish = "NOTHING",
            weight = 12,
            lines = new[]
            {
                P("你今天来干嘛？", "What are you here for today?"),
                F("没干嘛。", "Nothing."),
                P("你已经坐这半天了。", "You've been sitting there forever."),
                F("嗯。", "Yeah."),
                P("不无聊？", "Not bored?"),
                F("还行。", "It's fine."),
                P("……", "..."),
                F("你不用招待我。", "You don't have to entertain me.")
            }
        },
        new FeyaStudioVisitDefinition
        {
            id = "07", titleChinese = "冰箱", titleEnglish = "THE FRIDGE",
            weight = 5, beatId = "fridge_F",
            beatResource = "Audio/FeyaBeats/fridge_F",
            beatFileName = "fridge_F.wav", beatBpm = 92f, beatKey = "F",
            lines = new[]
            {
                F("你听。", "Listen."),
                A("播放 Beat。", "Beat plays.", FeyaStudioVisitCue.Beat),
                P("这个底下是什么声音？", "What's that sound underneath it?"),
                F("冰箱。", "A fridge."),
                P("哪来的冰箱？", "Whose fridge?"),
                F("唱片店。", "The record store's."),
                P("你什么时候录的？", "When did you record it?"),
                F("上次。", "Last time."),
                P("你去唱片店录冰箱？", "You went to the record store to record a fridge?"),
                F("本来没想录。", "Wasn't planning to."),
                P("然后呢？", "Then what?"),
                F("它一直是 F。", "It kept humming an F."),
                P("……什么？", "...What?"),
                F("F。", "F."),
                P("行。", "Okay."),
                F("Beat 要吗？", "Want the beat?"),
                P("要。", "Yeah.")
            }
        },
        new FeyaStudioVisitDefinition
        {
            id = "08", titleChinese = "门", titleEnglish = "THE DOOR",
            weight = 5, beatId = "door2",
            beatResource = "Audio/FeyaBeats/door2",
            beatFileName = "door2.wav", beatBpm = 95f, beatKey = "",
            lines = new[]
            {
                F("关一下门。", "Close the door."),
                P("干嘛？", "Why?"),
                F("关一下。", "Just close it."),
                A("砰。", "Bang.", FeyaStudioVisitCue.Door),
                F("再来一次。", "Again."),
                A("砰。", "Bang.", FeyaStudioVisitCue.Door),
                P("你到底在干嘛？", "What are you doing?"),
                F("等一下。", "Wait."),
                A("Feya 操作电脑。", "Feya works at the computer."),
                F("好了。", "Done."),
                A("Beat 播放，其中门声变成 Snare。", "The beat plays. The door is now the snare.", FeyaStudioVisitCue.Beat),
                P("……", "..."),
                P("这是刚才那个门？", "That's the door from just now?"),
                F("嗯。", "Yeah."),
                P("给我。", "Give it to me."),
                F("我还没说要给你。", "I didn't say I was giving it to you."),
                P("那你为什么用我的门？", "Then why did you use my door?"),
                F("有道理。", "Fair point.")
            }
        },
        new FeyaStudioVisitDefinition
        {
            id = "09", titleChinese = "不知道哪来的", titleEnglish = "NO IDEA WHERE IT CAME FROM",
            weight = 5, beatId = "untitled_47",
            beatResource = "Audio/FeyaBeats/untitled_47",
            beatFileName = "untitled_47.wav", beatBpm = 140f,
            beatKey = "G# minor",
            lines = new[]
            {
                F("我电脑里多了个 Beat。", "There was an extra beat on my computer."),
                P("你做的？", "You made it?"),
                F("应该吧。", "Probably."),
                P("什么叫应该？", "What do you mean, probably?"),
                F("我不记得。", "I don't remember."),
                P("……", "..."),
                F("文件是我的。", "The file is mine."),
                P("那就是你做的。", "Then you made it."),
                F("也可能是电脑做的。", "Maybe the computer made it."),
                P("电脑不会自己做 Beat。", "Computers don't make beats by themselves."),
                F("那应该是我。", "Then it was probably me."),
                P("你不要？", "You don't want it?"),
                F("给你吧。", "You can have it.")
            }
        },
        new FeyaStudioVisitDefinition
        {
            id = "10", titleChinese = "烟灰缸", titleEnglish = "THE ASHTRAY",
            weight = 5, beatId = "ashline_86",
            beatResource = "Audio/FeyaBeats/ashline_86",
            beatFileName = "ashline_86.wav", beatBpm = 86f,
            beatKey = "D minor",
            lines = new[]
            {
                F("我把烟灰缸录了。", "I recorded the ashtray."),
                P("烟灰缸有什么声音？", "What sound does an ashtray make?"),
                F("一开始没有。", "At first, none."),
                P("后来呢？", "Then what?"),
                F("我往里面扔了几样东西。", "I threw a few things into it."),
                P("什么东西？", "What things?"),
                F("忘了。", "Forgot."),
                A("Beat 播放。", "Beat plays.", FeyaStudioVisitCue.Beat),
                P("这个吉他也是烟灰缸？", "Is that guitar the ashtray too?"),
                F("不是。", "No."),
                P("那是什么？", "What is it, then?"),
                F("吉他。", "A guitar."),
                P("……给我吧。", "...Give it to me."),
                F("本来就是给你的。", "It was already for you.")
            }
        },
        new FeyaStudioVisitDefinition
        {
            id = "11", titleChinese = "三点以后", titleEnglish = "AFTER THREE",
            weight = 5, beatId = "after_3am",
            beatResource = "Audio/FeyaBeats/after_3am",
            beatFileName = "after_3am.wav", beatBpm = 80f,
            beatKey = "D minor",
            lines = new[]
            {
                F("三点以后那个。", "The one from after three."),
                P("什么？", "What?"),
                F("Beat。", "The beat."),
                A("Beat 播放。", "Beat plays.", FeyaStudioVisitCue.Beat),
                P("听起来像天快亮了。", "Sounds like the sun's about to come up."),
                F("还没有。", "Not yet."),
                P("你怎么知道？", "How do you know?"),
                F("做完的时候窗外还是黑的。", "It was still dark outside when I finished."),
                P("几点？", "What time?"),
                F("不知道，钟停了。", "Don't know. The clock stopped."),
                P("你又不要？", "You don't want this one either?"),
                F("你问题好多。", "You ask a lot of questions."),
                P("所以？", "So?"),
                F("拿走。", "Take it.")
            }
        },
        new FeyaStudioVisitDefinition
        {
            id = "15", titleChinese = "安静", titleEnglish = "QUIET",
            weight = 1, rare = true,
            lines = new[]
            {
                F("嘘。", "Shh."),
                P("怎么了？", "What?"),
                F("……", "..."),
                P("？", "?"),
                F("刚才这里特别安静。", "It was especially quiet here just now."),
                P("这里一直挺安静的。", "It's always quiet here."),
                F("不一样。", "Not like that."),
                P("哪里不一样？", "What was different?"),
                F("刚才什么都没有。", "For a second, there was nothing."),
                P("现在呢？", "And now?"),
                F("你说话了。", "You spoke.")
            }
        },
        new FeyaStudioVisitDefinition
        {
            id = "16", titleChinese = "玩家", titleEnglish = "THE PLAYER",
            weight = 1, rare = true,
            lines = new[]
            {
                A("Feya 一直看着玩家。", "Feya keeps looking at you."),
                P("干嘛？", "What?"),
                F("没事。", "Nothing."),
                P("那你看我干嘛？", "Then why are you staring at me?"),
                F("我在想你的声音是什么颜色。", "I'm trying to work out what color your voice is."),
                P("……", "..."),
                P("什么颜色？", "What color?"),
                F("本来快想到了。", "I almost had it."),
                P("然后呢？", "Then what?"),
                F("你一说话又变了。", "Then you spoke and it changed again."),
                P("怪我？", "My fault?"),
                F("没有。", "No."),
                A("停顿。", "A pause."),
                F("下次再看。", "I'll look again next time.")
            }
        }
    };

    public static bool ShouldAppear(bool chapterTwoUnlocked,
        bool inChapterTwoStudio, bool firstVisitCompleted, float roll)
    {
        if (!chapterTwoUnlocked || !inChapterTwoStudio) return false;
        if (!firstVisitCompleted || AppearanceChance >= 1f) return true;
        return roll >= 0f && roll < AppearanceChance;
    }

    public static int PickDefinition(bool firstVisitCompleted,
        int previousIndex, Func<int, bool> beatAlreadyOwned, float roll)
    {
        if (!firstVisitCompleted) return 0;
        var total = 0;
        for (var index = 1; index < All.Length; index++)
        {
            var definition = All[index];
            if (definition.DropsBeat && beatAlreadyOwned != null &&
                beatAlreadyOwned(index)) continue;
            total += definition.weight;
        }
        if (total <= 0) return 1;

        var cursor = Math.Max(0, Math.Min(total - 1,
            (int)Math.Floor(Math.Max(0f, Math.Min(.999999f, roll)) * total)));
        var picked = 1;
        for (var index = 1; index < All.Length; index++)
        {
            var definition = All[index];
            if (definition.DropsBeat && beatAlreadyOwned != null &&
                beatAlreadyOwned(index)) continue;
            picked = index;
            if (cursor < definition.weight) break;
            cursor -= definition.weight;
        }

        if (picked != previousIndex) return picked;
        for (var offset = 1; offset < All.Length; offset++)
        {
            var candidate = 1 + (picked - 1 + offset) % (All.Length - 1);
            var definition = All[candidate];
            if (!definition.DropsBeat || beatAlreadyOwned == null ||
                !beatAlreadyOwned(candidate)) return candidate;
        }
        return picked;
    }
}
