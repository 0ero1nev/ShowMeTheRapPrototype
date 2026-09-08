using System;

public enum HeartbreakReviewTier
{
    Heartbroken,
    Okay,
    TooHappy,
    Weird
}

public readonly struct HeartbreakReviewSignals
{
    public readonly int qualityScore;
    public readonly float taskRelevance;
    public readonly float darkness;
    public readonly float energy;
    public readonly float chaos;
    public readonly float weirdness;
    public readonly bool hasMoodEvidence;
    public readonly bool vocalDistortionApplied;
    public readonly float vocalTexture;
    public readonly float vocalClarity;

    public HeartbreakReviewSignals(int qualityScore, float taskRelevance,
        float darkness, float energy, float chaos, float weirdness,
        bool hasMoodEvidence, bool vocalDistortionApplied = true,
        float vocalTexture = 58f, float vocalClarity = 1f)
    {
        this.qualityScore = qualityScore;
        this.taskRelevance = taskRelevance;
        this.darkness = darkness;
        this.energy = energy;
        this.chaos = chaos;
        this.weirdness = weirdness;
        this.hasMoodEvidence = hasMoodEvidence;
        this.vocalDistortionApplied = vocalDistortionApplied;
        this.vocalTexture = vocalTexture;
        this.vocalClarity = vocalClarity;
    }
}

public static class HeartbreakReviewPolicy
{
    public static int Reward(HeartbreakReviewTier tier)
    {
        switch (tier)
        {
            case HeartbreakReviewTier.Heartbroken: return 400;
            case HeartbreakReviewTier.Okay: return 200;
            default: return 0;
        }
    }

    public static HeartbreakReviewTier Evaluate(
        HeartbreakReviewSignals signals)
    {
        // Weird describes the listener's inability to map the production back
        // onto his own breakup. It is not the low end of the quality ladder.
        if (signals.weirdness >= 68f || signals.chaos >= 75f ||
            signals.vocalTexture > 85f || signals.vocalClarity < .55f)
            return HeartbreakReviewTier.Weird;

        if (signals.hasMoodEvidence && signals.darkness <= 45f &&
            signals.energy >= 55f)
            return HeartbreakReviewTier.TooHappy;

        var emotionallySpecific = signals.taskRelevance < 0f ||
                                  signals.taskRelevance >= 72f;
        if (signals.qualityScore >= 80 && emotionallySpecific &&
            signals.vocalDistortionApplied &&
            signals.vocalTexture >= 45f && signals.vocalTexture <= 70f &&
            signals.vocalClarity >= .72f &&
            (!signals.hasMoodEvidence || signals.darkness >= 55f))
            return HeartbreakReviewTier.Heartbroken;
        return HeartbreakReviewTier.Okay;
    }
}

public readonly struct HeartbreakReviewLine
{
    public readonly bool mine;
    public readonly string chinese;
    public readonly string english;
    public readonly float delay;

    public HeartbreakReviewLine(bool mine, string chinese, string english,
        float delay = .78f)
    {
        this.mine = mine;
        this.chinese = chinese;
        this.english = english;
        this.delay = delay;
    }
}

public static class HeartbreakReviewDialogue
{
    public static HeartbreakReviewLine[] Opening(HeartbreakReviewTier tier)
    {
        switch (tier)
        {
            case HeartbreakReviewTier.Heartbroken:
                return new[]
                {
                    N("听完了", "Just listened to it."),
                    N("这就是我要的", "This is exactly what I wanted."),
                    N("有一句我听的时候真有点受不了",
                        "There’s one line I genuinely couldn’t handle.")
                };
            case HeartbreakReviewTier.Okay:
                return new[]
                {
                    N("听了", "Listened to it."),
                    N("挺好的", "It’s good."),
                    N("感觉确实像我失恋了",
                        "Definitely sounds like I got dumped.")
                };
            case HeartbreakReviewTier.TooHappy:
                return new[]
                {
                    N("哥", "Bro."),
                    N("这个是不是有点太开心了",
                        "Isn’t this a little too happy?")
                };
            default:
                return new[]
                {
                    N("我听了两遍", "I listened to it twice."),
                    N("第二遍还是没太懂", "Still don’t really get it.")
                };
        }
    }

    public static HeartbreakReviewLine[] Options(HeartbreakReviewTier tier)
    {
        switch (tier)
        {
            case HeartbreakReviewTier.Heartbroken:
                return new[]
                {
                    P("哪一句？", "Which line?"),
                    P("这么严重？", "That bad?"),
                    P("发给她。", "Send it to her.")
                };
            case HeartbreakReviewTier.Okay:
                return new[]
                {
                    P("你本来就失恋了。", "You did get dumped."),
                    P("就挺好？", "Just good?"),
                    P("那不是好事吗？", "Isn’t that a good thing?")
                };
            case HeartbreakReviewTier.TooHappy:
                return new[]
                {
                    P("走出来了不好吗？", "Isn’t moving on a good thing?"),
                    P("这叫释怀。", "It’s called acceptance."),
                    P("听完心情好点了吗？", "You feel better though, right?")
                };
            default:
                return new[]
                {
                    P("没听懂哪？", "What don’t you get?"),
                    P("这是比较抽象的表达。", "It’s more abstract."),
                    P("有感觉就行。", "As long as you felt something.")
                };
        }
    }

    public static HeartbreakReviewLine[] Response(
        HeartbreakReviewTier tier, int choice)
    {
        choice = Math.Max(0, Math.Min(2, choice));
        switch (tier)
        {
            case HeartbreakReviewTier.Heartbroken:
                if (choice == 0)
                    return new[]
                    {
                        N("不告诉你", "Not telling you."),
                        N("我不想再看一遍", "I don’t wanna read it again.")
                    };
                if (choice == 1)
                    return new[]
                    {
                        N("你不懂", "You don’t get it."),
                        N("她要是听到了肯定知道我在说她",
                            "If she hears this, she’ll know it’s about her.")
                    };
                return new[]
                {
                    N("你疯了？", "Are you insane?"),
                    N("……", "...", 1.25f),
                    N("等下", "Wait.", 1.15f),
                    N("你觉得几点发比较好",
                        "What time do you think I should send it?")
                };
            case HeartbreakReviewTier.Okay:
                if (choice == 0)
                    return new[]
                    {
                        N("对", "Yeah."),
                        N("那说明写得挺准", "So I guess you got it right.")
                    };
                if (choice == 1)
                    return new[]
                    {
                        N("不是\n我挺喜欢的", "No, I like it."),
                        N("就是听完没有想给她发消息",
                            "I just didn’t feel like texting her after.")
                    };
                return new[]
                {
                    N("对你来说是", "For me, yeah."),
                    N("对这首歌来说不好说", "For the song? Not sure.")
                };
            case HeartbreakReviewTier.TooHappy:
                if (choice == 0)
                    return new[]
                    {
                        N("我找你是来写歌的", "I asked you to make me a song."),
                        N("不是来走出来的", "Not help me move on.")
                    };
                if (choice == 1)
                    return new[]
                    {
                        N("我还没释怀啊", "I haven’t accepted anything.")
                    };
                return new[]
                {
                    N("好了一点", "A little."),
                    N("但这不是我要的效果", "But that wasn’t the point.")
                };
            default:
                if (choice == 0)
                    return new[]
                    {
                        N("我不知道", "I don’t know."),
                        N("但感觉我的感情经历突然变复杂了",
                            "Somehow my breakup feels more complicated now.")
                    };
                if (choice == 1)
                    return new[]
                    {
                        N("行", "Alright."),
                        N("那我可能失恋得也比较抽象",
                            "Maybe my breakup was abstract too.")
                    };
                return new[]
                {
                    N("有", "I did."),
                    N("就是不知道是什么感觉", "I’m just not sure what.")
                };
        }
    }

    private static HeartbreakReviewLine N(string chinese, string english,
        float delay = .78f) =>
        new HeartbreakReviewLine(false, chinese, english, delay);

    private static HeartbreakReviewLine P(string chinese, string english) =>
        new HeartbreakReviewLine(true, chinese, english);
}
