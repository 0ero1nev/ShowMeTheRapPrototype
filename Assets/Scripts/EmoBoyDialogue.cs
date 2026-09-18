using System;
using System.Collections.Generic;

// Dialogue data only. Rendering, choices, audio and files use the existing phone
// and production systems; no reply changes the assignment or player stats.
public static class EmoBoyDialogue
{
    // Internal class/save names retain "EmoBoy" for compatibility, but this
    // request is the chapter-one HEARTBREAK listener returning in chapter two.
    public const string ContactName = "@OnlineAt2AM";
    public const string TaskId = "EmoRapBeatTask";
    public const string VocalFileId = "emo_boy_vocal_final_7";
    public const string VocalFileName = "emo_vocal_final_7.wav";
    public const string VocalResourcePath = "Audio/EmoBoy/emo_vocal_final_7";
    public const int ChoiceCount = 4;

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
        N("yo", "yo"), N("刚看了你直播。", "just watched your stream."),
        N("最后那个 beat 挺狠的。", "that last beat went hard.")
    };

    public static Line[] Options(int step)
    {
        switch (step)
        {
            case 0: return new[] { P("你还看我直播？", "you watch my streams now?"), P("哪个 beat？", "which beat?"), P("你最近挺闲啊。", "you got a lot of free time lately.") };
            case 1: return new[] { P("你又失恋了？", "you get dumped again?"), P("想做啥？", "what are you trying to make?"), P("多少钱？", "how much?") };
            case 2: return new[] { P("你什么时候开始说 808 了？", "since when do you talk about 808s?"), P("你要自己唱？", "you're gonna sing on it?"), P("怎么突然想做歌了？", "what made you wanna start making music?") };
            case 3: return new[] { P("你放下了吗？", "have you?"), P("你这要求听起来不像放下了。", "none of this sounds like you've moved on."), P("她会听吗？", "you think she'll hear it?") };
            case 5: return new[] { P("你这文件怎么叫 final_7？", "why is this called final_7?"), P("发来吧。", "send it."), P("别告诉我还是写她的。", "don't tell me it's still about her.") };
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
                if (choice == 0)
                    lines.AddRange(new[] { N("看啊。", "yeah."), N("最近一直在看。", "been watching lately.") });
                else if (choice == 1)
                    lines.AddRange(new[] { N("最后那个。", "the last one."), N("有点丧的那个。", "the kinda depressing one."), N("我挺喜欢的。", "i liked it.") });
                else
                    lines.AddRange(new[] { N("还行。", "kinda."), N("主要晚上睡不着。", "mostly just can't sleep at night."), P("看出来了。", "yeah, i can tell.") });
                if (streamWasHot || streamPeakViewers >= 1000)
                    lines.AddRange(new[] { N("你现在直播间人还挺多。", "you actually had a lot of people in there."), N("我从开播就在。", "i was there from the start.") });
                else if (streamPeakViewers >= 10 && streamPeakViewers < 20)
                    lines.AddRange(new[] { N("直播间不就十来个人吗。", "there were like ten people in there."), N("我就是其中一个。", "i was one of them.") });
                else
                    lines.AddRange(new[] { N("我一直挂着听呢。", "i had the stream on the whole time."), N("最后那个 beat 听完才走。", "stayed till that last beat finished.") });
                lines.AddRange(new[] { N("话说。", "btw."), N("你现在接 beat 的单吗？", "you taking beat commissions now?") });
                break;
            case 1:
                if (choice == 0)
                    lines.AddRange(new[] { N("……", "..."), N("没有。", "no."), N("这次是我自己想做。", "this one's for me.") });
                else if (choice == 1)
                    lines.Add(N("emo rap。", "emo rap."));
                else
                    lines.AddRange(new[] { N("靠。", "damn."), N("都老客户了。", "i'm a returning customer."), P("所以呢？", "and?"), N("会给。", "i'll pay.") });
                lines.AddRange(new[] { N("我最近听了不少。", "been listening to a lot of stuff lately."), N("想自己试试。", "kinda wanna try making something myself."), N("要吉他的。", "i want guitar."), N("情绪重一点。", "something emotional."), N("808 得狠。", "and the 808s gotta hit hard.") });
                break;
            case 2:
                if (choice == 0)
                    lines.AddRange(new[] { N("我最近学了不少好吗。", "i've learned some stuff, alright."), P("看出来了。", "apparently.") });
                else if (choice == 1)
                    lines.AddRange(new[] { N("对。", "yeah."), P("你会吗？", "can you?"), N("不会。", "no."), P("行。", "cool.") });
                else
                    lines.AddRange(new[] { N("不知道。", "idk."), N("上次那首做完以后就一直在听这些。", "after that song we did, i just kept listening to this kinda stuff."), N("听多了感觉我也能写。", "listened to enough of it that i started thinking i could write too.") });
                lines.AddRange(new[] { N("反正先给我搞个 beat。", "anyway, just make me a beat first."), N("吉他。", "guitar."), N("情绪。", "emotion."), N("808。", "808s."), N("越听越像我已经放下了越好。", "make it sound like i've moved on.") });
                break;
            case 3:
                if (choice == 0)
                    lines.Add(N("这个不重要。", "that's not important."));
                else if (choice == 1)
                    lines.AddRange(new[] { N("音乐是音乐。", "music is music."), N("生活是生活。", "life is life.") });
                else
                    lines.AddRange(new[] { N("……", "...", 1.65f), N("应该会吧。", "probably."), P("哦。", "oh."), N("不是给她做的。", "it's not for her.") });
                lines.AddRange(new[] { N("做不做？", "so you doing it or not?"), P("发要求。", "send the requirements.") });
                break;
            case 5:
                if (choice == 0) lines.AddRange(new[] { N("别管。", "don't worry about it."), N("前六个都不算 final。", "the first six weren't actually final.") });
                else if (choice == 1) lines.Add(N("来了。", "sending it."));
                else lines.AddRange(new[] { N("不是。", "it's not."), N("这是写放下一个人的。", "it's about moving on from someone.", 1.65f), P("哦。", "oh."), N("放下她。", "moving on from her.", 1.65f) });
                break;
        }
        return lines.ToArray();
    }

    public static Line[] Completion(bool offerVocal)
    {
        var lines = new List<Line> { N("卧槽。", "holy shit."), N("对对对。", "yeah yeah yeah."), N("就是这个。", "that's it.") };
        if (offerVocal)
        {
            lines.Add(N("等我一下。", "gimme a sec."));
            lines.Add(N("我录个人声。", "lemme record some vocals."));
            lines.Add(N(VocalFileName, VocalFileName));
        }
        return lines.ToArray();
    }

    public static Line[] Revision(EmoRapRevisionReason reason)
    {
        switch (reason)
        {
            case EmoRapRevisionReason.Emotion: return new[] {
                N("听完了。", "listened to it."), N("这个好像不太对。", "something's kinda off."),
                P("哪不对？", "what's wrong?"), N("不够丧。", "not sad enough."),
                N("我要那种她听了会觉得我过得不太好。", "i want her to hear it and think i'm not doing great."),
                N("但又不能觉得我真的过得不好。", "but not like i'm actually doing bad."),
                P("……", "..."), N("你懂我意思吧？", "you know what i mean?") };
            case EmoRapRevisionReason.Guitar: return new[] {
                N("感觉快对了。", "it's almost there."), N("但吉他呢？", "but where's the guitar?"),
                P("一定要有？", "you really need guitar?"), N("必须有。", "absolutely."),
                N("没吉他我怎么让她知道我受过伤。", "how's she supposed to know i've been hurt without guitar?") };
            case EmoRapRevisionReason.Bass: return new[] {
                N("这个氛围可以。", "the vibe works."), N("但 808 太客气了。", "but the 808s are way too polite."),
                N("再狠点。", "make them hit harder."), P("多狠？", "how hard?"),
                N("狠到她手机震一下以为我给她发消息了。", "hard enough that her phone vibrates and she thinks i texted her.") };
            default: return Array.Empty<Line>();
        }
    }

    public static Line[] RevisionOptions(EmoRapRevisionReason reason)
    {
        switch (reason)
        {
            case EmoRapRevisionReason.Emotion: return new[] { P("懂了。", "got it."), P("完全没懂。", "not at all."), P("你要求还挺多。", "you're asking for a lot.") };
            case EmoRapRevisionReason.Guitar: return new[] { P("行，我加。", "fine, i'll add it."), P("原来吉他还有这功能。", "didn't know guitars could do that."), P("你可以买把吉他。", "you could just buy a guitar.") };
            case EmoRapRevisionReason.Bass: return new[] { P("懂了。", "got it."), P("这个标准很具体。", "that's weirdly specific."), P("你还是想给她发消息吧。", "you still wanna text her, don't you?") };
            default: return Array.Empty<Line>();
        }
    }

    public static Line[] RevisionResponse(EmoRapRevisionReason reason)
    {
        switch (reason)
        {
            case EmoRapRevisionReason.Emotion: return new[] { N("反正再 emo 一点。", "just make it more emo."), N("改改发我。", "change it and send it back.") };
            case EmoRapRevisionReason.Guitar: return new[] { N("别贫了 😭", "bro 😭"), N("加点吉他再发我。", "add some guitar and send it back.") };
            case EmoRapRevisionReason.Bass: return new[] { N("……", "...", 1.65f), N("先改 808。", "just fix the 808s.") };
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
    public int[] choices = { -1, -1, -1, -1 };
    public string beatFileId = "";
    public string submittedFileName = "";
    public bool vocalOffered, vocalReceived;
    public bool released;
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

    public bool CompleteBeat(string fileId, string fileName = "")
    {
        if (!CanUpload || string.IsNullOrEmpty(fileId)) return false;
        beatFileId = fileId;
        submittedFileName = fileName ?? "";
        beatCompleted = true;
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
        choices = new[] { -1, -1, -1, -1 };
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
