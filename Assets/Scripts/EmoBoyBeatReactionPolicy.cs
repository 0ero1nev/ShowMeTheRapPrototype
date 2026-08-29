using System;
using UnityEngine;

public enum EmoBoyBeatReactionTier
{
    Heartbroken,
    Okay,
    TooHappy,
    Weird
}

public static class EmoBoyBeatReactionPolicy
{
    public static EmoBoyBeatReactionTier Evaluate(MusicFileData file)
    {
        var traits = EmoRapBeatPolicy.ReadTraits(file);
        var emotion = SafeScore(traits.emotion);
        var chaos = SafeScore(file?.chaos ?? 0f);
        var weirdness = SafeScore(file?.weirdness ?? 0f);
        var darkness = SafeScore(file?.darkness ?? 0f);
        var energy = SafeScore(file?.energy ?? 0f);

        // Weird is an identity judgement, not a synonym for low emotional
        // quality. EmoBoy simply cannot map the abstract production back onto
        // his breakup story.
        if (weirdness >= 65f || chaos >= 72f)
            return EmoBoyBeatReactionTier.Weird;

        // Low emotion alone can still mean an unfinished draft. Require an
        // audibly bright/energetic direction before calling it "too happy."
        if (emotion < EmoRapBeatPolicy.EmotionMinimum &&
            darkness <= 48f && energy >= 45f)
            return EmoBoyBeatReactionTier.TooHappy;

        if (emotion >= 82f || emotion >= 65f && darkness >= 70f)
            return EmoBoyBeatReactionTier.Heartbroken;
        return EmoBoyBeatReactionTier.Okay;
    }

    public static bool CanComplete(EmoRapBeatReview briefReview,
        EmoBoyBeatReactionTier tier)
    {
        if (briefReview == null || !briefReview.guitar || !briefReview.bass)
            return false;
        return briefReview.emotion || tier == EmoBoyBeatReactionTier.TooHappy ||
               tier == EmoBoyBeatReactionTier.Weird;
    }

    private static float SafeScore(float value) =>
        float.IsNaN(value) || float.IsInfinity(value)
            ? 0f : Mathf.Clamp(value, 0f, 100f);
}

public static class EmoBoyBeatReactionDialogue
{
    public static EmoBoyDialogue.Line[] Opening(EmoBoyBeatReactionTier tier)
    {
        switch (tier)
        {
            case EmoBoyBeatReactionTier.Heartbroken:
                return new[]
                {
                    N("听完了", "Just listened to it."),
                    N("这就是我要的", "This is exactly what I wanted."),
                    N("有一句我听的时候真有点受不了",
                        "There’s one line I genuinely couldn’t handle.")
                };
            case EmoBoyBeatReactionTier.Okay:
                return new[]
                {
                    N("听了", "Listened to it."),
                    N("挺好的", "It’s good."),
                    N("感觉确实像我失恋了",
                        "Definitely sounds like I got dumped.")
                };
            case EmoBoyBeatReactionTier.TooHappy:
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

    public static EmoBoyDialogue.Line[] Options(EmoBoyBeatReactionTier tier)
    {
        switch (tier)
        {
            case EmoBoyBeatReactionTier.Heartbroken:
                return new[]
                {
                    P("哪一句？", "Which line?"),
                    P("这么严重？", "That bad?"),
                    P("发给她。", "Send it to her.")
                };
            case EmoBoyBeatReactionTier.Okay:
                return new[]
                {
                    P("你本来就失恋了。", "You did get dumped."),
                    P("就挺好？", "Just good?"),
                    P("那不是好事吗？", "Isn’t that a good thing?")
                };
            case EmoBoyBeatReactionTier.TooHappy:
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

    public static EmoBoyDialogue.Line[] Response(
        EmoBoyBeatReactionTier tier, int choice)
    {
        choice = Math.Max(0, Math.Min(2, choice));
        switch (tier)
        {
            case EmoBoyBeatReactionTier.Heartbroken:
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
            case EmoBoyBeatReactionTier.Okay:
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
            case EmoBoyBeatReactionTier.TooHappy:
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

    public static string PreviewChinese(EmoBoyBeatReactionTier tier)
    {
        switch (tier)
        {
            case EmoBoyBeatReactionTier.Heartbroken:
                return "有一句我真有点受不了";
            case EmoBoyBeatReactionTier.TooHappy:
                return "哥 · 这个是不是太开心了";
            case EmoBoyBeatReactionTier.Weird:
                return "听了两遍 · 还是没太懂";
            default:
                return "挺好的 · 感觉确实像我失恋了";
        }
    }

    public static string PreviewEnglish(EmoBoyBeatReactionTier tier)
    {
        switch (tier)
        {
            case EmoBoyBeatReactionTier.Heartbroken:
                return "one line genuinely got me";
            case EmoBoyBeatReactionTier.TooHappy:
                return "bro · isn't this too happy";
            case EmoBoyBeatReactionTier.Weird:
                return "listened twice · still don't get it";
            default:
                return "it's good · definitely sounds like i got dumped";
        }
    }

    private static EmoBoyDialogue.Line N(string chinese, string english,
        float pause = .78f) =>
        new EmoBoyDialogue.Line(chinese, english, false, pause);

    private static EmoBoyDialogue.Line P(string chinese, string english) =>
        new EmoBoyDialogue.Line(chinese, english, true);
}
