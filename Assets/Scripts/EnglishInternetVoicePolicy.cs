using System;

public enum EnglishInternetVoiceProfile
{
    Casual,
    RapFan,
    Producer,
    Skeptic,
    Meme,
    LateNight
}

public enum EnglishExpressionIntent
{
    Direct,
    Surprised,
    Reluctant,
    Behavioral,
    Question,
    Understatement,
    SocialAgreement
}

public enum EnglishCommentShape
{
    Micro,
    Fragment,
    Casual,
    Developed
}

[Serializable]
public sealed class EnglishInternetVoicePlan
{
    public EnglishInternetVoiceProfile profile;
    public EnglishExpressionIntent intent;
    public EnglishCommentShape shape;
    public bool allowSlang;
    public string slangToken;
    public int emojiCount;
    public string emoji;
    public bool allowTimestamp;
    public string trustedTimestamp;
    public bool socialAgreement;
    public bool uppercaseEmphasis;
}

/// <summary>
/// Turns a grounded discussion reaction into compressed English internet
/// speech. This layer may bend grammar, but it never adds a new audio fact.
/// </summary>
public static class EnglishInternetVoicePolicy
{
    private static readonly string[] GeneralSlang =
    {
        "ngl", "tho", "fr", "nah", "bro", "yall", "kinda", "lowkey",
        "idk", "rn"
    };

    private static readonly string[] CasualEmoji = { "😭", "💀", "🔥" };
    private static readonly string[] MemeEmoji = { "💀", "😭" };
    private static readonly string[] LateNightEmoji = { "😭", "😵‍💫" };

    private static readonly string[] FreeMicro =
    {
        "wait", "no way", "what", "again", "third listen", "ok yeah",
        "still deciding", "one more time"
    };

    private static readonly string[] FreeFragment =
    {
        "ok run that back", "came back again", "almost skipped this",
        "still processing this one", "yeah im back again",
        "saving this for later", "lost me right here", "this one different"
    };

    private static readonly string[] FreeCasual =
    {
        "wait why do i like this", "yeah im playing this again",
        "why did i come back to this", "ok this grew on me fast",
        "somehow i listened to the whole thing", "i almost left too early",
        "sending this to somebody right now", "why is this actually working"
    };

    private static readonly string[] FreeDeveloped =
    {
        "i almost skipped this on the first pass but now im already playing it again",
        "i still dont know how i feel about this but somehow i finished the whole thing",
        "this did absolutely nothing for me at first and now im back for another listen",
        "i was ready to scroll away but something here kept me around until the end"
    };

    private static readonly string[] SocialAgreement =
    {
        "same here", "yeah exactly", "ok yeah exactly", "thought it was just me",
        "you heard it too", "yeah thats the part"
    };

    private static readonly string[] SocialAgreementMicro =
    {
        "same", "exactly", "me too", "you too?"
    };

    public static EnglishInternetVoicePlan Plan(string author,
        ListenerIdentityId identity, DiscussionStance stance,
        DiscussionTopic topic, int sessionIndex, int seed)
    {
        var bucket = PositiveMod(sessionIndex, 20);
        var profile = ProfileFor(author, identity, stance);
        var shape = ShapeFor(profile, bucket);
        var socialAgreement = topic == null && (bucket == 8 || bucket == 18);
        var allowSlang = bucket == 1 || bucket == 5 || bucket == 9 ||
                         bucket == 13 || bucket == 17;
        if (profile == EnglishInternetVoiceProfile.Producer)
            allowSlang = false;

        var emojiCount = bucket == 19 ? 2 :
            bucket == 2 || bucket == 6 || bucket == 10 ||
            bucket == 14 || bucket == 18 ? 1 : 0;
        if (profile == EnglishInternetVoiceProfile.Producer)
            emojiCount = 0;

        var timestamp = topic?.memorableMoment?.timestamp ?? "";
        return new EnglishInternetVoicePlan
        {
            profile = profile,
            intent = socialAgreement
                ? EnglishExpressionIntent.SocialAgreement
                : IntentFor(profile, stance, topic, bucket),
            shape = shape,
            allowSlang = allowSlang,
            slangToken = allowSlang
                ? PickSlang(profile, seed, sessionIndex)
                : "",
            emojiCount = emojiCount,
            emoji = emojiCount > 0
                ? PickEmoji(profile, seed, sessionIndex)
                : "",
            allowTimestamp = !string.IsNullOrWhiteSpace(timestamp) &&
                             (shape == EnglishCommentShape.Micro ||
                              shape == EnglishCommentShape.Fragment ||
                              bucket % 3 == 0),
            trustedTimestamp = timestamp,
            socialAgreement = socialAgreement,
            uppercaseEmphasis = bucket == 18 &&
                                profile != EnglishInternetVoiceProfile.Producer
        };
    }

    public static ReleaseAudienceLengthBand LengthBand(
        EnglishInternetVoicePlan plan)
    {
        if (plan == null) return ReleaseAudienceLengthBand.Short;
        switch (plan.shape)
        {
            case EnglishCommentShape.Micro:
                return ReleaseAudienceLengthBand.Micro;
            case EnglishCommentShape.Developed:
                return ReleaseAudienceLengthBand.Long;
            // Real casual posts such as "why is this kinda hard" belong in
            // the overlapping 3-9 word band. Do not pad them into sentences.
            default:
                return ReleaseAudienceLengthBand.Short;
        }
    }

    public static string RenderFreeListener(EnglishInternetVoicePlan plan,
        int seed, out string templateId, out string rawTemplate)
    {
        plan = plan ?? Plan("", ListenerIdentityId.RandomScroller,
            DiscussionStance.Observes, null, seed, seed);
        string[] pool;
        if (plan.socialAgreement)
            pool = plan.shape == EnglishCommentShape.Micro
                ? SocialAgreementMicro : SocialAgreement;
        else
            switch (plan.shape)
            {
                case EnglishCommentShape.Micro:
                    pool = FreeMicro;
                    break;
                case EnglishCommentShape.Fragment:
                    pool = FreeFragment;
                    break;
                case EnglishCommentShape.Developed:
                    pool = FreeDeveloped;
                    break;
                default:
                    pool = FreeCasual;
                    break;
            }

        var index = PositiveMod(seed, pool.Length);
        rawTemplate = pool[index];
        templateId = plan.socialAgreement
            ? $"english_social_agreement_{index + 1:00}"
            : $"english_free_{plan.shape.ToString().ToLowerInvariant()}_{index + 1:00}";
        return Finish(rawTemplate, plan);
    }

    public static string RenderTopic(EnglishInternetVoicePlan plan,
        DiscussionTopic topic, DiscussionStance stance,
        HumanObservation observation, int seed, out string templateId,
        out string rawTemplate)
    {
        if (topic == null)
            return RenderFreeListener(plan, seed, out templateId,
                out rawTemplate);

        plan = plan ?? Plan("", ListenerIdentityId.RandomScroller, stance,
            topic, seed, seed);
        if (plan.allowTimestamp &&
            !string.IsNullOrWhiteSpace(plan.trustedTimestamp) &&
            (plan.shape == EnglishCommentShape.Micro || seed % 3 == 0))
        {
            var timestampTemplates = plan.shape == EnglishCommentShape.Micro
                ? new[]
                {
                    "{timestamp}", "wait {timestamp}", "{timestamp} got me"
                }
                : new[]
                {
                    "wait for {timestamp}", "what happened at {timestamp}",
                    "came back for {timestamp}", "{timestamp} is crazy"
                };
            rawTemplate = timestampTemplates[PositiveMod(seed,
                timestampTemplates.Length)];
            templateId = "english_timestamp_reaction";
            return Finish(rawTemplate.Replace("{timestamp}",
                plan.trustedTimestamp), plan);
        }

        switch (plan.shape)
        {
            case EnglishCommentShape.Micro:
                rawTemplate = MicroFor(plan, topic.kind, seed);
                templateId = "english_micro_" +
                             topic.kind.ToString().ToLowerInvariant();
                break;
            case EnglishCommentShape.Fragment:
                rawTemplate = FragmentFor(plan, topic.kind, stance, seed);
                templateId = "english_fragment_" +
                             topic.kind.ToString().ToLowerInvariant();
                break;
            case EnglishCommentShape.Developed:
                rawTemplate = DevelopedFor(plan, topic.kind, stance, seed);
                templateId = "english_developed_" +
                             topic.kind.ToString().ToLowerInvariant();
                break;
            default:
                rawTemplate = CasualFor(plan, topic.kind, stance, seed);
                templateId = "english_casual_" +
                             topic.kind.ToString().ToLowerInvariant();
                break;
        }
        return Finish(rawTemplate, plan);
    }

    public static string RenderFallback(int seed, out string templateId)
    {
        var plan = Plan("", ListenerIdentityId.RandomScroller,
            DiscussionStance.Observes, null, seed, seed);
        plan.allowTimestamp = false;
        plan.trustedTimestamp = "";
        plan.socialAgreement = false;
        plan.intent = EnglishExpressionIntent.Behavioral;
        string raw;
        return RenderFreeListener(plan, seed, out templateId, out raw);
    }

    private static EnglishInternetVoiceProfile ProfileFor(string author,
        ListenerIdentityId identity, DiscussionStance stance)
    {
        if (identity == ListenerIdentityId.Producer ||
            string.Equals(author, "@808archive", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(author, "@pocketwatcher", StringComparison.OrdinalIgnoreCase))
            return EnglishInternetVoiceProfile.Producer;
        if (identity == ListenerIdentityId.Skeptic ||
            string.Equals(author, "@skipbutton", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(author, "@refundmyears", StringComparison.OrdinalIgnoreCase))
            return EnglishInternetVoiceProfile.Skeptic;
        if (identity == ListenerIdentityId.LateNightListener ||
            string.Equals(author, "@nightbus.mp3", StringComparison.OrdinalIgnoreCase))
            return EnglishInternetVoiceProfile.LateNight;
        if (stance == DiscussionStance.Jokes ||
            string.Equals(author, "@scrollingpast", StringComparison.OrdinalIgnoreCase))
            return EnglishInternetVoiceProfile.Meme;
        if (identity == ListenerIdentityId.HookLooper ||
            identity == ListenerIdentityId.BarReader ||
            identity == ListenerIdentityId.FlowWatcher)
            return EnglishInternetVoiceProfile.RapFan;
        return EnglishInternetVoiceProfile.Casual;
    }

    private static EnglishExpressionIntent IntentFor(
        EnglishInternetVoiceProfile profile, DiscussionStance stance,
        DiscussionTopic topic, int bucket)
    {
        if (topic == null || stance == DiscussionStance.Replays)
            return EnglishExpressionIntent.Behavioral;
        if (stance == DiscussionStance.Questions)
            return EnglishExpressionIntent.Question;
        if (stance == DiscussionStance.Disagrees ||
            profile == EnglishInternetVoiceProfile.Skeptic)
            return EnglishExpressionIntent.Reluctant;
        if (stance == DiscussionStance.Jokes ||
            profile == EnglishInternetVoiceProfile.Meme || bucket % 5 == 2)
            return EnglishExpressionIntent.Surprised;
        return bucket % 4 == 0 ? EnglishExpressionIntent.Understatement :
            EnglishExpressionIntent.Direct;
    }

    private static EnglishCommentShape ShapeFor(
        EnglishInternetVoiceProfile profile, int bucket)
    {
        var baseShape = ShapeForBucket(bucket);
        if (profile == EnglishInternetVoiceProfile.Producer)
            return baseShape == EnglishCommentShape.Micro
                ? EnglishCommentShape.Fragment
                : baseShape == EnglishCommentShape.Developed
                    ? EnglishCommentShape.Casual : baseShape;
        if (profile == EnglishInternetVoiceProfile.Skeptic ||
            profile == EnglishInternetVoiceProfile.Meme)
            return baseShape == EnglishCommentShape.Developed
                ? EnglishCommentShape.Fragment : baseShape;
        if (profile == EnglishInternetVoiceProfile.LateNight &&
            baseShape == EnglishCommentShape.Micro)
            return EnglishCommentShape.Casual;
        return baseShape;
    }

    private static EnglishCommentShape ShapeForBucket(int bucket)
    {
        if (bucket == 0 || bucket == 6 || bucket == 12 || bucket == 18)
            return EnglishCommentShape.Micro;
        if (bucket == 1 || bucket == 4 || bucket == 7 || bucket == 10 ||
            bucket == 13 || bucket == 16)
            return EnglishCommentShape.Fragment;
        if (bucket == 5 || bucket == 11 || bucket == 17)
            return EnglishCommentShape.Developed;
        return EnglishCommentShape.Casual;
    }

    private static string MicroFor(EnglishInternetVoicePlan plan,
        DiscussionTopicKind kind, int seed)
    {
        if (plan.profile == EnglishInternetVoiceProfile.Producer)
            return kind == DiscussionTopicKind.Groove ? "clean pocket" :
                kind == DiscussionTopicKind.BassImpact ? "low end clean" :
                kind == DiscussionTopicKind.MixCollision ? "mix is packed" :
                "nice placement";
        switch (kind)
        {
            case DiscussionTopicKind.Hook:
                return seed % 2 == 0 ? "that hook" : "hook got me";
            case DiscussionTopicKind.BassImpact:
                return seed % 2 == 0 ? "that 808" : "bass went crazy";
            case DiscussionTopicKind.Groove:
                return seed % 2 == 0 ? "drums went crazy" : "that bounce";
            case DiscussionTopicKind.VocalMoment:
                return seed % 2 == 0 ? "that vocal" : "that delivery";
            case DiscussionTopicKind.LyricLine:
            case DiscussionTopicKind.LyricMeaning:
                return seed % 2 == 0 ? "that line" : "that bar";
            case DiscussionTopicKind.MissingVocal:
                return seed % 2 == 0 ? "no vocal?" : "just the beat?";
            case DiscussionTopicKind.MixCollision:
                return seed % 2 == 0 ? "way too crowded" : "too much happening";
            case DiscussionTopicKind.StrangeSound:
            case DiscussionTopicKind.SampleMoment:
                return seed % 2 == 0 ? "wait what" : "that sound???";
            case DiscussionTopicKind.Emotion:
                return seed % 2 == 0 ? "felt that" : "this hit different";
            default:
                return seed % 2 == 0 ? "this part" : "run that back";
        }
    }

    private static string FragmentFor(EnglishInternetVoicePlan plan,
        DiscussionTopicKind kind, DiscussionStance stance, int seed)
    {
        if (plan.profile == EnglishInternetVoiceProfile.Producer)
        {
            switch (kind)
            {
                case DiscussionTopicKind.Groove: return "pocket is clean here";
                case DiscussionTopicKind.BassImpact: return "low end is carrying this";
                case DiscussionTopicKind.MixCollision: return "mix feels packed right here";
                case DiscussionTopicKind.SampleMoment: return "sample placement works right here";
                default: return "drums are sitting nice here";
            }
        }
        if (plan.profile == EnglishInternetVoiceProfile.Skeptic)
            return SkepticFragment(kind);
        switch (kind)
        {
            case DiscussionTopicKind.Hook: return "that hook got stuck already";
            case DiscussionTopicKind.BassImpact: return "the 808 is doing a lot";
            case DiscussionTopicKind.Groove: return "drums got me nodding";
            case DiscussionTopicKind.VocalMoment: return "that delivery right there";
            case DiscussionTopicKind.LyricLine:
            case DiscussionTopicKind.LyricMeaning: return "still thinking about that line";
            case DiscussionTopicKind.MissingVocal: return "wait where is the vocal";
            case DiscussionTopicKind.MixCollision: return "everything feels packed in here";
            case DiscussionTopicKind.StrangeSound:
            case DiscussionTopicKind.SampleMoment: return "what was that sound";
            case DiscussionTopicKind.Emotion: return "this hit harder than expected";
            default: return seed % 2 == 0
                ? "this part stayed with me" : "had to run that back";
        }
    }

    private static string CasualFor(EnglishInternetVoicePlan plan,
        DiscussionTopicKind kind, DiscussionStance stance, int seed)
    {
        if (plan.intent == EnglishExpressionIntent.Behavioral)
            return kind == DiscussionTopicKind.Hook
                ? "yeah im replaying that hook"
                : "ok im running that part back";
        if (plan.intent == EnglishExpressionIntent.Reluctant)
            return ReluctantFor(kind);
        if (plan.intent == EnglishExpressionIntent.Question)
            return QuestionFor(kind);
        if (plan.profile == EnglishInternetVoiceProfile.LateNight)
            return kind == DiscussionTopicKind.Emotion
                ? "why did this hit harder at 2am"
                : "this sounds different this late at night";
        if (plan.profile == EnglishInternetVoiceProfile.Producer)
            return ProducerCasual(kind);
        if (plan.intent == EnglishExpressionIntent.Understatement)
            return UnderstatementFor(kind);
        if (plan.intent == EnglishExpressionIntent.Surprised)
            return SurprisedFor(kind);
        return DirectFor(kind, seed);
    }

    private static string DevelopedFor(EnglishInternetVoicePlan plan,
        DiscussionTopicKind kind, DiscussionStance stance, int seed)
    {
        switch (kind)
        {
            case DiscussionTopicKind.Hook:
                return "i wasnt sure at first but that hook kept pulling me back for another listen";
            case DiscussionTopicKind.BassImpact:
                return "i had to turn this down and still ran that bass hit back twice";
            case DiscussionTopicKind.Groove:
                return "the first pass felt normal but the drums started making sense on replay";
            case DiscussionTopicKind.VocalMoment:
                return "i keep going back to that vocal part and still cant decide how i feel";
            case DiscussionTopicKind.LyricLine:
            case DiscussionTopicKind.LyricMeaning:
                return "i didnt catch that line the first time but now its the part i remember";
            case DiscussionTopicKind.MissingVocal:
                return "i kept waiting for the vocal to come in and the beat just carried on";
            case DiscussionTopicKind.MixCollision:
                return "i get what this is going for but everything still feels packed too close together";
            case DiscussionTopicKind.StrangeSound:
            case DiscussionTopicKind.SampleMoment:
                return "i went back twice and still dont know what that sound is doing here";
            case DiscussionTopicKind.Emotion:
                return "i wasnt ready for this to hit like that on a random late night listen";
            default:
                return "i went back for another listen and that one part still keeps pulling me in";
        }
    }

    private static string SkepticFragment(DiscussionTopicKind kind)
    {
        switch (kind)
        {
            case DiscussionTopicKind.Hook: return "hook lost me right there";
            case DiscussionTopicKind.BassImpact: return "808 is doing too much";
            case DiscussionTopicKind.Groove: return "drums feel late right here";
            case DiscussionTopicKind.VocalMoment: return "vocal still feels way back";
            case DiscussionTopicKind.LyricLine:
            case DiscussionTopicKind.LyricMeaning: return "that bar did not land";
            case DiscussionTopicKind.MixCollision: return "too much fighting for space";
            default: return "still not feeling this part";
        }
    }

    private static string ReluctantFor(DiscussionTopicKind kind)
    {
        switch (kind)
        {
            case DiscussionTopicKind.Hook: return "ok the hook actually works";
            case DiscussionTopicKind.BassImpact: return "bass is loud but it works";
            case DiscussionTopicKind.Groove: return "drums feel weird but im nodding";
            case DiscussionTopicKind.VocalMoment: return "not sold but that vocal works";
            case DiscussionTopicKind.LyricLine:
            case DiscussionTopicKind.LyricMeaning: return "that bar almost lost me honestly";
            default: return "not sure yet but this works";
        }
    }

    private static string QuestionFor(DiscussionTopicKind kind)
    {
        switch (kind)
        {
            case DiscussionTopicKind.Hook: return "why is that hook stuck already";
            case DiscussionTopicKind.BassImpact: return "why is the 808 doing that";
            case DiscussionTopicKind.Groove: return "is it me or are the drums late";
            case DiscussionTopicKind.VocalMoment: return "why does the vocal sound so far away";
            case DiscussionTopicKind.LyricLine:
            case DiscussionTopicKind.LyricMeaning: return "did anyone else catch that line";
            case DiscussionTopicKind.MissingVocal: return "wait where did the vocal go";
            case DiscussionTopicKind.MixCollision: return "why is everything so crowded here";
            default: return "did anyone else hear that part";
        }
    }

    private static string ProducerCasual(DiscussionTopicKind kind)
    {
        switch (kind)
        {
            case DiscussionTopicKind.Hook: return "hook placement is doing a lot here";
            case DiscussionTopicKind.BassImpact: return "low end is carrying this whole section";
            case DiscussionTopicKind.Groove: return "pocket is clean on this one";
            case DiscussionTopicKind.VocalMoment: return "vocal sits nicely against the drums";
            case DiscussionTopicKind.MixCollision: return "mix needs more room between those layers";
            case DiscussionTopicKind.SampleMoment: return "sample placement sells the whole opening";
            default: return "drums are sitting nice on this";
        }
    }

    private static string UnderstatementFor(DiscussionTopicKind kind)
    {
        switch (kind)
        {
            case DiscussionTopicKind.Hook: return "ok yeah that hook works";
            case DiscussionTopicKind.BassImpact: return "bass is doing its job here";
            case DiscussionTopicKind.Groove: return "yeah the drums got it";
            case DiscussionTopicKind.VocalMoment: return "voice fits this better than expected";
            case DiscussionTopicKind.LyricLine:
            case DiscussionTopicKind.LyricMeaning: return "ok that bar was clean";
            default: return "ok this part works";
        }
    }

    private static string SurprisedFor(DiscussionTopicKind kind)
    {
        switch (kind)
        {
            case DiscussionTopicKind.Hook: return "wait the hook actually works";
            case DiscussionTopicKind.BassImpact: return "wait that 808 actually hit";
            case DiscussionTopicKind.Groove: return "wait the drums actually hit";
            case DiscussionTopicKind.VocalMoment: return "wait the voice actually works here";
            case DiscussionTopicKind.LyricLine:
            case DiscussionTopicKind.LyricMeaning: return "wait that line was actually clean";
            case DiscussionTopicKind.StrangeSound:
            case DiscussionTopicKind.SampleMoment: return "wait what was that sound";
            default: return "wait why is this actually hard";
        }
    }

    private static string DirectFor(DiscussionTopicKind kind, int seed)
    {
        switch (kind)
        {
            case DiscussionTopicKind.Hook: return "that hook is not leaving my head";
            case DiscussionTopicKind.BassImpact: return "bass is carrying this whole thing";
            case DiscussionTopicKind.Groove: return "drums are crazy on this one";
            case DiscussionTopicKind.VocalMoment: return "vocal sounds good on this beat";
            case DiscussionTopicKind.LyricLine:
            case DiscussionTopicKind.LyricMeaning: return "ok that line got me";
            case DiscussionTopicKind.MissingVocal: return "the beat keeps going without the vocal";
            case DiscussionTopicKind.MixCollision: return "everything is fighting for room here";
            case DiscussionTopicKind.StrangeSound:
            case DiscussionTopicKind.SampleMoment: return "that sound changed the whole part";
            case DiscussionTopicKind.Emotion: return "this hit a little too close";
            default: return seed % 2 == 0
                ? "this part actually got me" : "yeah this part works";
        }
    }

    private static string PickSlang(EnglishInternetVoiceProfile profile,
        int seed, int sessionIndex)
    {
        string[] pool;
        switch (profile)
        {
            case EnglishInternetVoiceProfile.RapFan:
                pool = new[] { "nah", "fr", "tho", "ngl" };
                break;
            case EnglishInternetVoiceProfile.Skeptic:
                pool = new[] { "nah", "ngl", "idk" };
                break;
            case EnglishInternetVoiceProfile.Meme:
                pool = new[] { "bro", "nah", "fr" };
                break;
            case EnglishInternetVoiceProfile.LateNight:
                pool = new[] { "lowkey", "kinda", "ngl" };
                break;
            default:
                pool = GeneralSlang;
                break;
        }
        return pool[PositiveMod(seed / 17 + sessionIndex, pool.Length)];
    }

    private static string PickEmoji(EnglishInternetVoiceProfile profile,
        int seed, int sessionIndex)
    {
        var pool = profile == EnglishInternetVoiceProfile.Meme
            ? MemeEmoji : profile == EnglishInternetVoiceProfile.LateNight
                ? LateNightEmoji : CasualEmoji;
        return pool[PositiveMod(seed / 11 + sessionIndex, pool.Length)];
    }

    private static string Finish(string text, EnglishInternetVoicePlan plan)
    {
        text = (text ?? "").Trim().ToLowerInvariant();
        if (plan?.uppercaseEmphasis == true &&
            (text == "this part" || text == "that line" ||
             text == "that 808"))
            text = text.ToUpperInvariant();
        if (plan?.allowSlang == true &&
            !string.IsNullOrWhiteSpace(plan.slangToken) &&
            !ContainsWord(text, plan.slangToken))
            text = AddSlang(text, plan.slangToken);
        if (plan != null && plan.emojiCount > 0 &&
            !string.IsNullOrWhiteSpace(plan.emoji))
            text += " " + Repeat(plan.emoji, plan.emojiCount);
        return text.Trim();
    }

    private static string AddSlang(string text, string slang)
    {
        switch (slang)
        {
            case "nah":
            case "bro":
            case "idk":
            case "yall":
            case "kinda":
            case "lowkey":
                return slang + " " + text;
            default:
                return text + " " + slang;
        }
    }

    private static string Repeat(string value, int count)
    {
        var result = "";
        for (var index = 0; index < Math.Max(0, count); index++)
            result += value;
        return result;
    }

    private static bool ContainsWord(string text, string word)
    {
        var padded = " " + (text ?? "").ToLowerInvariant() + " ";
        return padded.Contains(" " + word.ToLowerInvariant() + " ");
    }

    private static int PositiveMod(int value, int count) =>
        (value & int.MaxValue) % Math.Max(1, count);
}
