using System;
using System.Collections.Generic;

// Dialogue data only. Rendering, choices, audio and files use the existing phone
// and production systems; no reply changes the assignment or player stats.
public static class EmoBoyDialogue
{
    public const string ContactName = "xXemo4everXx";
    public const string TaskId = "EmoRapBeatTask";
    public const string VocalFileId = "emo_boy_vocal_final_7";
    public const string VocalFileName = "emo_vocal_final_7.wav";
    public const string VocalResourcePath = "Audio/EmoBoy/emo_vocal_final_7";
    public const int ChoiceCount = 5;

    public sealed class Line
    {
        public readonly string chinese, english;
        public readonly bool mine;
        public readonly float delay;
        public Line(string cn, string en, bool player = false, float pause = .78f)
        { chinese = cn; english = en; mine = player; delay = pause; }
    }

    private static Line N(string cn, string en, float pause = .78f)
        => new Line(cn, en, false, pause);
    private static Line P(string cn, string en) => new Line(cn, en, true);

    public static Line[] Opening() => new[]
    {
        N("yo", "yo"), N("刚看了你直播", "saw ur stream earlier"),
        N("那个beat挺狠的", "that beat was hard")
    };

    public static Line[] Options(int step)
    {
        switch (step)
        {
            case 0: return new[] { P("谢了", "appreciate it"), P("哪个beat？", "which beat"), P("还真有人看啊？", "u actually watched that?") };
            case 1: return new[] { P("想做啥？", "what u need"), P("看情况", "depends"), P("多少钱？", "how much") };
            case 2: return new[] { P("咋了？", "what happened"), P("女生？", "girl?"), P("懂了", "say less") };
            case 3: return new[] { P("有点惨", "that's rough"), P("有没有可能她只是爱刷动态", "maybe she just likes stories"), P("你俩谈多久？", "how long were you together") };
            case 4: return new[] { P("你听起来可不像挺好的", "you don't sound fine"), P("懂了", "got it"), P("这主意听着就不太行", "this is a terrible idea") };
            case 5: return new[] { P("你这文件怎么叫final_7", "this says final_7"), P("发来吧", "send it"), P("别告诉我还是写她的", "please tell me this isn't about her") };
            default: return Array.Empty<Line>();
        }
    }

    public static Line[] Response(int step, int choice, int streamPeakViewers = 0,
        bool streamWasHot = false)
    {
        if (choice < 0 || choice > 2) return Array.Empty<Line>();
        var lines = new List<Line>();
        switch (step)
        {
            case 0:
                if (choice == 0) lines.AddRange(new[] { N("必须的", "yeah bro"), N("你也接单做beat吗？", "u make beats for people too?") });
                else if (choice == 1) lines.AddRange(new[] { N("最后那个", "the one at the end"), N("不知道算啥风格", "idk what it was"), N("但听着挺丧的", "but it sounded sad"), N("我就想要这种", "i need that") });
                else
                {
                    lines.AddRange(new[] { N("看了", "yeah"), N("全程都在", "all of it") });
                    if (streamWasHot || streamPeakViewers >= 1000)
                        lines.AddRange(new[] { N("你那场都火起来了", "ur stream was popping off"), N("我从开播就蹲着了", "i was there from the start") });
                    else if (streamPeakViewers >= 10 && streamPeakViewers < 20)
                        lines.AddRange(new[] { N("直播间不就十来个人吗", "there were like a dozen people"), N("我就是其中一个", "i was one of them") });
                    else
                        lines.AddRange(new[] { N("我一直挂在直播间听呢", "i had ur stream on the whole time"), N("最后那个beat我听完才走", "stayed till that last beat finished") });
                }
                lines.AddRange(new[] { N("话说", "anyway"), N("你接单吗？", "u taking requests?") });
                break;
            case 1:
                if (choice == 0) lines.Add(N("想做个emo rap", "need an emo rap beat"));
                else if (choice == 1) lines.AddRange(new[] { N("丧一点的", "something sad"), N("emo rap那种", "emo rap kinda thing") });
                else lines.AddRange(new[] { N("靠", "damn"), N("这么直接", "straight to business"), N("放心 会给钱", "i'll pay"), N("我想做个emo rap", "need an emo rap beat") });
                lines.AddRange(new[] { N("想要吉他的", "guitar"), N("808得狠一点", "808s"), N("有点情绪的那种", "something emotional") });
                break;
            case 2:
                if (choice == 0) lines.AddRange(new[] { N("说来话长", "it's complicated"), N("她现在不回我消息了", "she doesn't text me anymore") });
                else if (choice == 1) lines.AddRange(new[] { N("你怎么知道", "how did u know"), P("猜的", "lucky guess"), N("嗯", "yeah"), N("她现在不回我了", "she stopped texting me") });
                else lines.AddRange(new[] { N("终于", "finally"), N("碰到个不问东问西的了", "someone who doesn't ask questions"), N("她不回我消息了", "she stopped texting me", 1.65f) });
                lines.Add(N("但我每条动态她都看", "but she still watches all my stories"));
                break;
            case 3:
                if (choice == 0) lines.AddRange(new[] { N("谢了兄弟", "thanks bro"), N("这几周确实挺难熬的", "been a rough few weeks") });
                else if (choice == 1) lines.AddRange(new[] { N("不", "nah"), N("你不懂", "u don't understand"), N("她看得特别快", "she watches them FAST"), P("...", "..."), N("我发出去两分钟她就看了", "like 2 mins after i post"), N("这绝对说明点什么", "that means something") });
                else lines.AddRange(new[] { N("三个星期", "3 weeks"), P("...", "..."), N("咋了", "what"), P("没事", "nothing"), N("也快一个月了", "almost a month") });
                lines.AddRange(new[] { N("反正", "anyway"), N("我想要吉他的", "need guitar"), N("情绪重一点", "something emotional"), N("808得狠", "and make the 808 hit"), N("我要让她听出来我现在过得挺好的", "i want her to hear it and know i'm doing fine") });
                break;
            case 4:
                if (choice == 0) lines.Add(N("所以才找你做beat啊", "that's why i need the beat"));
                else if (choice == 1) lines.Add(N("靠谱", "my guy"));
                else lines.AddRange(new[] { N("可能吧", "probably"), N("但还是得做", "still doing it") });
                break;
            case 5:
                if (choice == 0) lines.AddRange(new[] { N("别管", "ignore that"), N("前六个都不算final", "the other 6 weren't final") });
                else if (choice == 1) lines.Add(N("来了", "bet"));
                else lines.AddRange(new[] { N("不是", "it's not"), N("这是写放下一个人的", "it's about moving on", 1.65f), N("放下她", "from her", 1.65f) });
                break;
        }
        return lines.ToArray();
    }

    public static Line[] Completion(bool offerVocal)
    {
        var lines = new List<Line>();
        if (offerVocal)
        {
            lines.Add(N("等我一下", "give me a sec"));
            lines.Add(N("我录个人声", "lemme record a vocal"));
            lines.Add(N(VocalFileName, VocalFileName));
        }
        return lines.ToArray();
    }

    public static Line[] Revision(EmoRapRevisionReason reason)
    {
        switch (reason)
        {
            case EmoRapRevisionReason.Emotion: return new[] {
                N("听完了", "just listened"), N("这个好像不太对", "this doesn't feel right"),
                P("哪不对？", "what's off?"), N("不够丧", "not sad enough"),
                N("我要那种她听了会觉得我过得不太好", "i want her to hear it and think i'm not doing great"),
                N("但又不能觉得我真的过得不好", "but not think i'm ACTUALLY doing bad"),
                P("……", "..."), N("你懂我意思吧", "u get me right") };
            case EmoRapRevisionReason.Guitar: return new[] {
                N("感觉快对了", "we're getting there"), N("但吉他呢", "but where's the guitar"),
                P("一定要有？", "does it need guitar?"), N("必须有", "absolutely"),
                N("没吉他我怎么让她知道我受过伤", "without guitar how will she know i've been hurt") };
            case EmoRapRevisionReason.Bass: return new[] {
                N("这个氛围可以", "the vibe is right"), N("但808太客气了", "but the 808 is too polite"),
                N("再狠点", "make it hit harder"), P("多狠？", "how hard?"),
                N("狠到她手机震一下以为我给她发消息了", "so hard her phone shakes and she thinks i texted her") };
            default: return Array.Empty<Line>();
        }
    }

    public static Line[] RevisionOptions(EmoRapRevisionReason reason)
    {
        switch (reason)
        {
            case EmoRapRevisionReason.Emotion: return new[] { P("懂了", "got it"), P("完全没懂", "not even slightly"), P("你要求还挺多", "u ask for a lot") };
            case EmoRapRevisionReason.Guitar: return new[] { P("行 我加", "alright i'll add it"), P("原来吉他还有这功能", "didn't know guitars could do that"), P("你可以买把吉他", "u could buy a guitar") };
            case EmoRapRevisionReason.Bass: return new[] { P("懂了", "got it"), P("这个标准很具体", "that's very specific"), P("你还是想给她发消息吧", "u still wanna text her huh") };
            default: return Array.Empty<Line>();
        }
    }

    public static Line[] RevisionResponse(EmoRapRevisionReason reason)
    {
        switch (reason)
        {
            case EmoRapRevisionReason.Emotion: return new[] { N("反正再emo一点", "anyway make it more emo"), N("改改发我", "tweak it and send it back") };
            case EmoRapRevisionReason.Guitar: return new[] { N("别贫了 😭", "stop playing 😭"), N("加点吉他再发我", "add some guitar and send it back") };
            case EmoRapRevisionReason.Bass: return new[] { N("……", "...", 1.65f), N("先改808", "fix the 808 first") };
            default: return Array.Empty<Line>();
        }
    }
}

[Serializable]
public sealed class EmoBoyRevision
{
    public string fileId = "", fileName = "";
    public EmoRapBeatReview review;
    public int choice = -1, revealCount, responseRevealCount;
    public EmoBoyDialogue.Line[] CurrentLines() => choice < 0
        ? EmoBoyDialogue.Revision(review.Reason) : EmoBoyDialogue.RevisionResponse(review.Reason);
    public int RevealCount => choice < 0 ? revealCount : responseRevealCount;
    public bool Pending => RevealCount < CurrentLines().Length;
    public bool Done => choice >= 0 && !Pending;
    public EmoBoyRevision Clone()
    {
        var copy = (EmoBoyRevision)MemberwiseClone();
        if (review != null) copy.review = new EmoRapBeatReview {
            guitar = review.guitar, emotion = review.emotion, bass = review.bass };
        return copy;
    }
}

[Serializable]
public sealed class EmoBoyRequestState
{
    public bool unlocked, unread, accepted, beatCompleted;
    public int step, revealCount, completionRevealCount, vocalRevealCount;
    public int beatReactionTier = -1, beatReactionChoice = -1;
    public int beatReactionRevealCount, beatReactionResponseRevealCount;
    public int[] choices = { -1, -1, -1, -1, -1 };
    public string beatFileId = "";
    public string submittedFileName = "";
    public bool vocalOffered, vocalReceived;
    public int vocalChoice = -1;
    public List<EmoBoyRevision> revisions = new List<EmoBoyRevision>();
    public EmoBoyRevision LatestRevision => revisions != null && revisions.Count > 0
        ? revisions[revisions.Count - 1] : null;
    public EmoBoyRevision ActiveRevision => !beatCompleted && accepted && step == EmoBoyDialogue.ChoiceCount
        ? LatestRevision : null;
    public bool CanUpload => accepted && !beatCompleted && !ReplyPending &&
        (ActiveRevision == null || ActiveRevision.Done);
    // Snapshot the stream that prompted this request; later streams must not
    // rewrite the conversation. Old saves acquire context from their record.
    public bool streamContextCaptured, streamWasHot;
    public int streamPeakViewers;

    public void CaptureStreamContext(int peakViewers, string result, float hype = 0f)
    {
        if (streamContextCaptured) return;
        streamPeakViewers = Math.Max(0, peakViewers);
        var band = ViralHypePolicy.Band(hype);
        streamWasHot = result == "VIRAL" || band == ViralHypeBand.Hot ||
            band == ViralHypeBand.Viral;
        streamContextCaptured = true;
    }

    public EmoBoyRequestState Clone()
    {
        var copy = (EmoBoyRequestState)MemberwiseClone();
        copy.choices = choices == null ? null : (int[])choices.Clone();
        copy.revisions = revisions == null ? new List<EmoBoyRevision>()
            : revisions.ConvertAll(revision => revision?.Clone());
        return copy;
    }

    public EmoBoyDialogue.Line[] Response(int responseStep, int choice)
        => EmoBoyDialogue.Response(responseStep, choice, streamPeakViewers, streamWasHot);

    public EmoBoyDialogue.Line[] CurrentLines() => step == 0
        ? EmoBoyDialogue.Opening()
        : Response(step - 1, choices[step - 1]);
    public bool ReplyPending => revealCount < CurrentLines().Length;
    public bool RequestReady => unlocked && step == EmoBoyDialogue.ChoiceCount && !ReplyPending;
    public string AvailableTaskId => RequestReady ? EmoBoyDialogue.TaskId : null;

    public bool SelectReply(int choice)
    {
        if (!unlocked || accepted || step >= EmoBoyDialogue.ChoiceCount ||
            choice < 0 || choice > 2 || ReplyPending) return false;
        choices[step++] = choice;
        revealCount = 0;
        return true;
    }

    public bool CompleteBeat(string fileId, string fileName = "",
        EmoBoyBeatReactionTier reactionTier = EmoBoyBeatReactionTier.Okay)
    {
        if (!CanUpload || string.IsNullOrEmpty(fileId)) return false;
        beatFileId = fileId;
        submittedFileName = fileName ?? "";
        beatCompleted = true;
        beatReactionTier = (int)reactionTier;
        beatReactionChoice = -1;
        beatReactionRevealCount = 0;
        beatReactionResponseRevealCount = 0;
        completionRevealCount = 0;
        vocalChoice = -1;
        vocalRevealCount = 0;
        unread = true;
        return true;
    }

    public bool RequestRevision(string fileId, string fileName, EmoRapBeatReview review)
    {
        if (!CanUpload || string.IsNullOrEmpty(fileId) || review == null || review.Accepted) return false;
        if (revisions == null) revisions = new List<EmoBoyRevision>();
        revisions.Add(new EmoBoyRevision { fileId = fileId, fileName = fileName ?? "",
            review = new EmoRapBeatReview { guitar = review.guitar,
                emotion = review.emotion, bass = review.bass } });
        unread = true;
        return true;
    }

    public bool SelectRevisionReply(int choice)
    {
        var revision = ActiveRevision;
        if (!accepted || revision == null || revision.Pending || revision.choice >= 0 || choice < 0 || choice > 2)
            return false;
        revision.choice = choice;
        revision.responseRevealCount = 0;
        return true;
    }

    public bool Accept()
    {
        if (AvailableTaskId != EmoBoyDialogue.TaskId || beatCompleted) return false;
        accepted = true;
        return true;
    }

    // Missing state is a pre-Emo save. Preserve valid choices, and reopen the
    // first damaged checkpoint instead of inventing a player response.
    public void Normalize(bool streamFinished, int peakViewers = 0, string result = "")
    {
        if (streamFinished) CaptureStreamContext(peakViewers, result);
        if (streamFinished && !unlocked) { unlocked = true; unread = true; }
        var previous = choices;
        choices = new[] { -1, -1, -1, -1, -1 };
        var valid = 0;
        while (valid < Math.Min(Math.Max(step, 0), choices.Length) &&
               previous != null && valid < previous.Length &&
               previous[valid] >= 0 && previous[valid] <= 2)
        { choices[valid] = previous[valid]; valid++; }
        if (valid != step) { revealCount = 0; if (!beatCompleted) accepted = false; }
        step = valid;
        revealCount = Math.Max(0, Math.Min(revealCount, CurrentLines().Length));
        completionRevealCount = Math.Max(0, Math.Min(completionRevealCount,
            EmoBoyDialogue.Completion(vocalOffered).Length));
        var legacyBeatReaction = beatCompleted &&
                                 (beatReactionTier < 0 || beatReactionTier > 3);
        if (beatCompleted)
        {
            if (legacyBeatReaction)
                beatReactionTier = (int)EmoBoyBeatReactionTier.Okay;
            if (beatReactionChoice < -1 || beatReactionChoice > 2)
                beatReactionChoice = -1;
            var tier = (EmoBoyBeatReactionTier)beatReactionTier;
            beatReactionRevealCount = Math.Max(0, Math.Min(
                beatReactionRevealCount,
                EmoBoyBeatReactionDialogue.Opening(tier).Length));
            beatReactionResponseRevealCount = Math.Max(0, Math.Min(
                beatReactionResponseRevealCount,
                EmoBoyBeatReactionDialogue.Response(tier,
                    beatReactionChoice).Length));
            if (beatReactionChoice < 0)
                beatReactionResponseRevealCount = 0;
            else
                beatReactionRevealCount =
                    EmoBoyBeatReactionDialogue.Opening(tier).Length;
            // Completed legacy saves were already beyond the old acceptance
            // dialogue. Do not insert a new mandatory choice before a vocal
            // file they may already have received.
            if (legacyBeatReaction && vocalChoice >= 0)
            {
                beatReactionRevealCount =
                    EmoBoyBeatReactionDialogue.Opening(tier).Length;
                beatReactionChoice = 0;
                beatReactionResponseRevealCount =
                    EmoBoyBeatReactionDialogue.Response(tier, 0).Length;
            }
        }
        else
        {
            beatReactionTier = -1;
            beatReactionChoice = -1;
            beatReactionRevealCount = 0;
            beatReactionResponseRevealCount = 0;
        }
        if (vocalChoice < -1 || vocalChoice > 2) vocalChoice = -1;
        // Existing saves may already have chosen a vocal reply under the old,
        // shorter acceptance dialogue. Keep that completed checkpoint complete.
        if (vocalChoice >= 0) completionRevealCount = EmoBoyDialogue.Completion(vocalOffered).Length;
        vocalRevealCount = Math.Max(0, Math.Min(vocalRevealCount,
            EmoBoyDialogue.Response(5, vocalChoice).Length));
        if (beatCompleted) accepted = true;
        if (revisions == null) revisions = new List<EmoBoyRevision>();
        revisions.RemoveAll(revision => revision == null || revision.review == null || revision.review.Accepted);
        foreach (var revision in revisions)
        {
            if (revision.choice < -1 || revision.choice > 2) revision.choice = -1;
            revision.revealCount = Math.Max(0, Math.Min(revision.revealCount,
                EmoBoyDialogue.Revision(revision.review.Reason).Length));
            if (revision.choice >= 0)
                revision.revealCount = EmoBoyDialogue.Revision(revision.review.Reason).Length;
            revision.responseRevealCount = Math.Max(0, Math.Min(revision.responseRevealCount,
                EmoBoyDialogue.RevisionResponse(revision.review.Reason).Length));
        }
    }
}
