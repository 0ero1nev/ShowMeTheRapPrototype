using System;

public enum DjBeatReviewTier
{
    Good,
    Okay,
    Experimental,
    Bad
}

public readonly struct DjBeatReviewSignals
{
    public readonly int qualityScore;
    public readonly float chaos;
    public readonly float arrangementDensity;
    public readonly int structuralVariety;

    public DjBeatReviewSignals(int qualityScore, float chaos,
        float arrangementDensity, int structuralVariety)
    {
        this.qualityScore = qualityScore;
        this.chaos = chaos;
        this.arrangementDensity = arrangementDensity;
        this.structuralVariety = structuralVariety;
    }
}

public static class DjBeatReviewPolicy
{
    public static DjBeatReviewTier Evaluate(DjBeatReviewSignals signals)
    {
        // Experimental is a production identity, not the rung below Okay.
        // A deliberately crowded or heavily transformed arrangement can take
        // this route regardless of its conventional quality score.
        var experimental = signals.chaos >= 88f ||
            signals.chaos >= 68f &&
            (signals.arrangementDensity >= .38f ||
             signals.structuralVariety >= 5) ||
            signals.arrangementDensity >= .60f &&
            signals.structuralVariety >= 4;
        if (experimental) return DjBeatReviewTier.Experimental;
        if (signals.qualityScore >= 80) return DjBeatReviewTier.Good;
        if (signals.qualityScore >= 55) return DjBeatReviewTier.Okay;
        return DjBeatReviewTier.Bad;
    }
}

public readonly struct DjBeatReviewDialogueLine
{
    public readonly bool mine;
    public readonly string chinese;
    public readonly string english;

    public DjBeatReviewDialogueLine(bool mine, string chinese, string english)
    {
        this.mine = mine;
        this.chinese = chinese;
        this.english = english;
    }
}

public static class DjBeatReviewDialoguePolicy
{
    public static DjBeatReviewDialogueLine[] Opening(DjBeatReviewTier tier)
    {
        switch (tier)
        {
            case DjBeatReviewTier.Good:
                return new[]
                {
                    Dj("听完了", "Just listened to it."),
                    Dj("这个真能放", "Yeah, I can actually play this."),
                    Dj("我今晚塞进 set 里试试",
                        "I’m throwing it in my set tonight.")
                };
            case DjBeatReviewTier.Okay:
                return new[]
                {
                    Dj("听了", "Listened to it."),
                    Dj("还不错", "Pretty good."),
                    Dj("有几个地方我挺喜欢的",
                        "There are a few parts I really like.")
                };
            case DjBeatReviewTier.Experimental:
                return new[]
                {
                    Dj("听完了", "Just listened to it."),
                    Dj("你这个比我想的实验多了",
                        "Way more experimental than I expected."),
                    Dj("有几个地方我都不知道你是怎么想到的",
                        "There were a couple parts where I had no idea where you were going with it.")
                };
            default:
                return new[]
                {
                    Dj("听完了", "Just listened to it."),
                    Dj("我在想怎么说比较尊重你",
                        "I’m trying to figure out how to say this respectfully.")
                };
        }
    }

    public static DjBeatReviewDialogueLine[] Options(DjBeatReviewTier tier)
    {
        switch (tier)
        {
            case DjBeatReviewTier.Good:
                return new[]
                {
                    Player("记得告诉他们是谁做的。",
                        "Make sure they know who made it."),
                    Player("有人跳就行。", "As long as somebody dances."),
                    Player("别放我最喜欢的那段。",
                        "Don’t play my favorite part.")
                };
            case DjBeatReviewTier.Okay:
                return new[]
                {
                    Player("就还不错？", "Just pretty good?"),
                    Player("哪几个地方？", "Which parts?"),
                    Player("那能放吗？", "So you can play it?")
                };
            case DjBeatReviewTier.Experimental:
                return new[]
                {
                    Player("不喜欢？", "You didn’t like it?"),
                    Player("我故意的。", "I did that on purpose."),
                    Player("实验失败了？", "So the experiment failed?")
                };
            default:
                return new[]
                {
                    Player("不用尊重。", "You don’t have to."),
                    Player("是不是太超前了？",
                        "Maybe it’s ahead of its time."),
                    Player("有这么差吗？", "Is it really that bad?")
                };
        }
    }

    public static DjBeatReviewDialogueLine[] Response(
        DjBeatReviewTier tier, int choice)
    {
        choice = Math.Max(0, Math.Min(2, choice));
        switch (tier)
        {
            case DjBeatReviewTier.Good:
                if (choice == 0)
                    return new[]
                    {
                        Dj("放心", "Don’t worry."),
                        Dj("要是有人问，我就说是我发现的",
                            "If anyone asks, I’ll tell them I found you.")
                    };
                if (choice == 1)
                    return new[]
                    {
                        Dj("要是没人跳，我就先跳", "If nobody does, I’ll start."),
                        Dj("不能让你太没面子", "Can’t let you look that bad.")
                    };
                return new[]
                {
                    Dj("为什么？", "Why?"),
                    Player("怕他们听懂", "Don’t want them to understand it."),
                    Dj("……行", "...Alright."),
                    Dj("你比我想的难搞", "You’re more difficult than I thought.")
                };
            case DjBeatReviewTier.Okay:
                if (choice == 0)
                    return new[]
                    {
                        Dj("你还想让我说什么", "What else do you want me to say?"),
                        Dj("给你颁个奖？", "You want an award?")
                    };
                if (choice == 1)
                    return new[]
                    {
                        Dj("我说了你下次肯定会故意多做",
                            "If I tell you, you’ll overdo them next time."),
                        Dj("不告诉你", "Not telling you.")
                    };
                return new[]
                {
                    Dj("能啊", "Yeah."),
                    Dj("不然我找你干嘛", "Why else would I hit you up?")
                };
            case DjBeatReviewTier.Experimental:
                if (choice == 0)
                    return new[]
                    {
                        Dj("没有", "Nah."),
                        Dj("挺有意思的", "It’s interesting."),
                        Dj("我就是没想到你会这么做",
                            "Just wasn’t expecting you to take it there.")
                    };
                if (choice == 1)
                    return new[]
                    {
                        Dj("那行", "Alright, good."),
                        Dj("我还以为你做着做着失控了",
                            "Thought you just lost control halfway through.")
                    };
                return new[]
                {
                    Dj("那倒没有", "Nah."),
                    Dj("至少我听完了", "I made it to the end.")
                };
            default:
                if (choice == 0)
                    return new[]
                    {
                        Dj("好", "Alright."),
                        Dj("那确实不太行", "It’s pretty bad.")
                    };
                if (choice == 1)
                    return new[]
                    {
                        Dj("对", "Yeah."),
                        Dj("大概超前了四百年", "By about 400 years.")
                    };
                return new[]
                {
                    Dj("也没有", "Not necessarily."),
                    Dj("四百年后再问我", "Ask me again in 400 years.")
                };
        }
    }

    private static DjBeatReviewDialogueLine Dj(string chinese, string english)
        => new DjBeatReviewDialogueLine(false, chinese, english);

    private static DjBeatReviewDialogueLine Player(string chinese,
        string english)
        => new DjBeatReviewDialogueLine(true, chinese, english);
}
