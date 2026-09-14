using System;

public static class NovaRadioDialogue
{
    public enum Speaker
    {
        Nova,
        Player,
        Feya
    }

    public sealed class Line
    {
        public readonly Speaker speaker;
        public readonly string chinese;
        public readonly string english;
        public readonly float delay;

        public Line(Speaker who, string cn, string en, float pause = .78f)
        {
            speaker = who;
            chinese = cn;
            english = en;
            delay = pause;
        }
    }

    private static Line N(string cn, string en, float pause = .78f)
        => new Line(Speaker.Nova, cn, en, pause);

    private static Line P(string cn, string en)
        => new Line(Speaker.Player, cn, en);

    private static Line F(string cn, string en, float pause = .78f)
        => new Line(Speaker.Feya, cn, en, pause);

    public static Line[] DirectMessages() => new[]
    {
        N("yo 小孩", "yo, kid"),
        N("听说你把那个厂牌又弄起来了", "heard you're bringing the label back"),
        P("你消息还挺快", "word travels fast, huh"),
        N("我现在靠这个吃饭", "kinda how I make a living now"),
        N("Feya也在？", "Feya's back too?"),
        P("嗯", "yeah"),
        N("带她来我电台", "bring her on my show"),
        N("我想看看她现在还敢不敢见我", "wanna see if she's still got the guts to face me",
            1.15f)
    };

    public static Line[] RadioAppearance() => new[]
    {
        N("欢迎来到一个前 rapper 靠说话交房租的节目。",
            "Welcome to the show where a former rapper pays rent by talking."),
        F("你以前不也靠说话。", "You always got paid to talk."),
        N("那时候押韵。", "Yeah, but it used to rhyme."),
        P("现在不押了？", "Not anymore?"),
        N("现在按小时算钱。", "Now I get paid by the hour."),
        N("有人问，Feya怎么又回去了。", "Someone's asking why Feya went back."),
        F("做歌。", "To make music."),
        N("你以前走的时候可不是这么说的。",
            "That's not what you said when you left."),
        F("你以前还说要当 rapper。", "You used to say you were gonna be a rapper."),
        N("……", "...", 1.65f),
        N("下一个问题。", "Next question.")
    };
}

[Serializable]
public sealed class NovaRadioStoryState
{
    public bool unlocked;
    public bool unread;
    public bool radioStarted;
    public bool complete;
    public int revealCount;

    public NovaRadioStoryState Clone()
        => (NovaRadioStoryState)MemberwiseClone();

    public void Normalize()
    {
        var maximum = radioStarted
            ? NovaRadioDialogue.RadioAppearance().Length
            : NovaRadioDialogue.DirectMessages().Length;
        revealCount = Math.Max(0, Math.Min(revealCount, maximum));
        if (!unlocked)
        {
            unread = false;
            radioStarted = false;
            complete = false;
            revealCount = 0;
            return;
        }
        complete = radioStarted && revealCount >= maximum;
    }
}

public static class NovaRadioStoryPolicy
{
    // The follow-up is authored but intentionally paused. Completing the
    // Emo Rap request must currently end at the returning client's thread.
    public const bool AutoUnlockEnabled = false;

    public static bool ShouldUnlock(bool emoRapBeatCompleted,
        bool alreadyUnlocked)
        => AutoUnlockEnabled && emoRapBeatCompleted && !alreadyUnlocked;
}
