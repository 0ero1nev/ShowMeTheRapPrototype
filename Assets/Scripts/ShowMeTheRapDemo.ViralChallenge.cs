using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

public sealed partial class ShowMeTheRapDemo
{
    private enum ViralChallengePhase
    {
        Setup,
        Live,
        Results
    }

    private enum ViralActionResult
    {
        Cool,
        Meme,
        Flop
    }

    private enum ViralCommentTag
    {
        Normal,
        Good,
        Perfect,
        Sync,
        SyncFail,
        Hype,
        Viral,
        Fail,
        FailStreak,
        Troll,
        Fan,
        Absurd,
        Fall,
        Fall808,
        Repeat,
        Question,
        Brainrot,
        Chat,
        Aura
    }

    private enum ViralNodeType { Normal, Strong, Style, Viral }
    private enum ViralTimingGrade { None, Perfect, Good, Bad, Miss }
    private enum ViralGameplayState
    {
        Preparing, Countdown, Playing, Finishing, Result
    }
    private enum ViralMomentInteractionState
    {
        Idle,
        AudienceHint,
        CardSelect,
        CardLocked,
        Timing,
        Reaction,
        GiftRush,
        GiftRushEnd
    }
    private enum ViralAudienceTrendTarget
    {
        Funny,
        Skill,
        Cute,
        Hype,
        Interaction
    }
    // Give each phase one job: highlighted chat first, then the card choice,
    // then a timing-only focus shortly before the authored Moment.
    private const float ViralAudienceHintLeadSeconds = 9f;
    private const float ViralMomentCardLeadSeconds = 7f;
    private const float ViralTimingFocusLeadSeconds = 4f;
    private const float ViralCardSelectionSeconds = 10f;
    // Keep each four-frame performance on screen long enough to read after a
    // response click. Procedural motion is normalized against the old .78s
    // choreography below, so this slows the move instead of adding extra loops.
    private const float ViralActionAnimationSeconds = 1.35f;
    private const float ViralActionChoreographySeconds = .78f;
    // Gift Rush freezes the track and scheduler, pays out once, then returns
    // HYPE to a deterministic rebuilding point.
    private const float ViralGiftRushSeconds = 7f;
    private const float ViralGiftRushResetHype = 60f;
    private const int ViralGiftRushBaseCash = 40;
    private const int ViralGiftRushBaseFans = 3;
    private enum ViralResponseCardType { Cool, Funny, Cute, Risk }

    [Flags]
    private enum ViralActionTag
    {
        None = 0, Casual = 1, Style = 2, Aggressive = 4, Funny = 8,
        Cute = 16, Extreme = 32, Meme = 64
    }

    private sealed class ViralChallengeNode
    {
        public float time;
        public ViralNodeType type;
        public float strength;
        public bool triggered;
        public ViralTimingGrade grade;
        public int action = -1;
    }

    [Serializable]
    private sealed class ViralChatMoment
    {
        public string text = "";
        public string context = "";
        public int likes;

        public ViralChatMoment Clone()
        {
            return new ViralChatMoment
            {
                text = text ?? "",
                context = context ?? "",
                likes = likes
            };
        }
    }

    private sealed class ViralChatCandidate
    {
        public string text;
        public string context;
        public float heat;
        public int successCountAtSpawn;
    }

    private sealed class ViralTimingSettings
    {
        public float perfectWindow = .16f;
        public float goodWindow = .34f;
        public float badWindow = .58f;
        public float finishDelay = 1f;
    }

    [Serializable]
    private sealed class ViralChallengeRecord
    {
        public int songId = -1;
        public string musicFileId = "";
        public string influencerId = "KID VIRAL";
        public int[] selectedActions = { -1, -1, -1 };
        public string challengeType = "";
        public int startingViewers;
        public int peakViewers;
        public int viralGain;
        public int fansGain;
        public int moneyEarned;
        public int giftRushCount;
        public int giftIncome;
        public int giftFansGain;
        public int streetCredGain;
        public string comboId = "";
        public int perfectCount;
        public int goodCount;
        public int badCount;
        public int missCount;
        public int popularityGain;
        public int peakHypeChain;
        public int bestMomentScore;
        public string bestMoment = "";
        public ViralChatMoment[] topChat = new ViralChatMoment[0];
        public CurrentLiveAudienceProfile audienceProfile =
            new CurrentLiveAudienceProfile();

        public ViralChallengeRecord Clone()
        {
            return new ViralChallengeRecord
            {
                songId = songId,
                musicFileId = musicFileId ?? "",
                influencerId = influencerId,
                selectedActions = selectedActions == null
                    ? new[] { -1, -1, -1 }
                    : (int[])selectedActions.Clone(),
                challengeType = challengeType ?? "",
                startingViewers = startingViewers,
                peakViewers = peakViewers,
                viralGain = viralGain,
                fansGain = fansGain,
                moneyEarned = moneyEarned,
                giftRushCount = giftRushCount,
                giftIncome = giftIncome,
                giftFansGain = giftFansGain,
                streetCredGain = streetCredGain,
                comboId = comboId ?? "",
                perfectCount = perfectCount,
                goodCount = goodCount,
                badCount = badCount,
                missCount = missCount,
                popularityGain = popularityGain,
                peakHypeChain = peakHypeChain,
                bestMomentScore = bestMomentScore,
                bestMoment = bestMoment ?? "",
                topChat = CloneViralChatMoments(topChat),
                audienceProfile = audienceProfile == null
                    ? new CurrentLiveAudienceProfile()
                    : audienceProfile.Clone()
            };
        }

        private static ViralChatMoment[] CloneViralChatMoments(
            ViralChatMoment[] source)
        {
            if (source == null || source.Length == 0)
                return new ViralChatMoment[0];
            var clone = new ViralChatMoment[source.Length];
            for (var i = 0; i < source.Length; i++)
                clone[i] = source[i] == null
                    ? new ViralChatMoment() : source[i].Clone();
            return clone;
        }
    }

    private sealed class ViralActionDefinition
    {
        public readonly string id;
        public readonly string zh;
        public readonly string en;
        public readonly int category;
        public readonly int cool;
        public readonly int funny;
        public readonly int aggressive;
        public readonly int weird;
        public readonly int cute;
        public readonly KeyCode key;
        public readonly bool unlocked;
        public readonly ViralActionTag tags;
        public readonly int viralValue;
        public readonly int fanValue;
        public readonly int streetValue;

        public ViralActionDefinition(string id, string zh, string en,
            int category, int cool, int funny, int aggressive, int weird,
            int cute, KeyCode key, bool unlocked, ViralActionTag tags,
            int viralValue, int fanValue, int streetValue)
        {
            this.id = id;
            this.zh = zh;
            this.en = en;
            this.category = category;
            this.cool = cool;
            this.funny = funny;
            this.aggressive = aggressive;
            this.weird = weird;
            this.cute = cute;
            this.key = key;
            this.unlocked = unlocked;
            this.tags = tags;
            this.viralValue = viralValue;
            this.fanValue = fanValue;
            this.streetValue = streetValue;
        }
    }

    private sealed class ViralResponseCardDefinition
    {
        public readonly string id;
        public readonly string zh;
        public readonly string en;
        public readonly ViralResponseCardType type;
        public readonly int animationAction;
        public readonly ViralActionTag eventTags;

        public ViralResponseCardDefinition(string id, string zh, string en,
            ViralResponseCardType type, int animationAction,
            ViralActionTag eventTags)
        {
            this.id = id;
            this.zh = zh;
            this.en = en;
            this.type = type;
            this.animationAction = animationAction;
            this.eventTags = eventTags;
        }
    }

    private sealed class ViralComboDefinition
    {
        public readonly string id;
        public readonly string zh;
        public readonly string en;
        public readonly string result;
        public readonly int[] actions;

        public ViralComboDefinition(string id, string zh, string en,
            string result, params int[] actions)
        {
            this.id = id;
            this.zh = zh;
            this.en = en;
            this.result = result;
            this.actions = actions;
        }
    }

    private struct ViralSongMood
    {
        public int cool;
        public int aggressive;
        public int weird;
        public int cute;
    }

    private struct ViralAudienceMood
    {
        public float funny;
        public float skill;
        public float cute;
        public float hype;
        public float interaction;
    }

    private struct ViralPrediction
    {
        public string type;
        public string comboId;
        public int viral;
        public int fans;
        public int street;
    }

    private sealed class ViralLiveComment
    {
        public string author;
        public string text;
        public ViralCommentTag tag;
        public ViralChatMessageType chatType;
        public string targetResponse;
        public float influence;
        public float bornAt;
        public Color color;
        public bool presentationEmphasis;
        public float displayY = -1f;
    }

    private struct ViralHitParticleState
    {
        public bool active;
        public float bornAt;
        public float duration;
        public Vector2 direction;
        public float distance;
        public float size;
        public Color color;
    }

    private struct ViralFloatingFeedbackState
    {
        public bool active;
        public float bornAt;
        public float duration;
        public int lane;
        public string text;
        public Color color;
    }

    private struct ViralMomentOutcome
    {
        public int score;
        public int viral;
        public int fans;
        public int money;
        public int street;
        public float timingMultiplier;
        public float contextMultiplier;
        public float varietyMultiplier;
        public float hypeMultiplier;
        public float audienceMatch;
        public float eventQuality;
        public float eventImpact;
        public float hypeChange;
    }

    private static readonly ViralActionDefinition[] ViralActions =
    {
        new ViralActionDefinition("HEAD_NOD", "摇头", "HEAD NOD",
            1, 3, 0, 1, 0, 0, KeyCode.Alpha1, true,
            ViralActionTag.Casual | ViralActionTag.Style, 70, 80, 45),
        new ViralActionDefinition("FINGER_GUN", "比枪手势", "FINGER GUN",
            1, 2, 0, 4, 0, 0, KeyCode.Alpha2, true,
            ViralActionTag.Aggressive | ViralActionTag.Style, 95, 45, 110),
        new ViralActionDefinition("HAND_DANCE", "手势舞", "HAND DANCE",
            1, 3, 1, 0, 1, 1, KeyCode.Alpha3, true,
            ViralActionTag.Style, 75, 115, 55),
        new ViralActionDefinition("DOUBLE_HEART", "双指比心", "FINGER HEART",
            4, 1, 0, 0, 0, 4, KeyCode.Alpha4, true,
            ViralActionTag.Cute | ViralActionTag.Style, 85, 130, 25),
        new ViralActionDefinition("SHRUG", "耸肩", "SHRUG",
            2, 1, 4, 0, 2, 0, KeyCode.Alpha5, true,
            ViralActionTag.Funny | ViralActionTag.Casual, 120, 70, -20),
        new ViralActionDefinition("WAVE", "挥手", "WAVE",
            4, 2, 0, 0, 0, 2, KeyCode.Alpha6, true,
            ViralActionTag.Casual | ViralActionTag.Cute, 55, 105, 35),
        new ViralActionDefinition("FALL", "摔倒", "FALL", 2, 0, 4, 0, 2, 0,
            KeyCode.Q, false, ViralActionTag.Funny | ViralActionTag.Extreme |
            ViralActionTag.Meme, 260, 80, -120),
        new ViralActionDefinition("ANIME_POSE", "???", "???", 4, 2, 1, 0,
            2, 3, KeyCode.W, false, ViralActionTag.Style |
            ViralActionTag.Cute, 150, 150, 20),
        new ViralActionDefinition("SPIN", "???", "???", 4, 2, 3, 0, 3, 0,
            KeyCode.E, false, ViralActionTag.Funny | ViralActionTag.Style,
            150, 80, 10),
        new ViralActionDefinition("DAB", "???", "???", 1, 2, 2, 2, 1, 0,
            KeyCode.R, false, ViralActionTag.Style | ViralActionTag.Meme,
            175, 65, 35),
        new ViralActionDefinition("FAKE_CRY", "???", "???", 2, 0, 4, 0, 1,
            1, KeyCode.T, false, ViralActionTag.Funny | ViralActionTag.Meme,
            210, 90, -65),
        new ViralActionDefinition("NPC_DANCE", "???", "???", 4, 0, 3, 0,
            4, 0, KeyCode.Y, false, ViralActionTag.Funny | ViralActionTag.Meme,
            230, 70, -85)
    };

    // Response cards describe a content strategy. animationAction is only the
    // performance used after the card has been chosen and timed.
    private static readonly ViralResponseCardDefinition[] ViralResponseCards =
    {
        new ViralResponseCardDefinition("CONTROL_THE_BEAT", "跟着 Groove",
            "FEEL THE GROOVE", ViralResponseCardType.Cool, 0,
            ViralActionTag.Casual | ViralActionTag.Style),
        new ViralResponseCardDefinition("CAMERA_FINGER_GUN", "摆个 Pose",
            "STRIKE A POSE", ViralResponseCardType.Risk, 1,
            ViralActionTag.Aggressive | ViralActionTag.Style),
        new ViralResponseCardDefinition("INSTANT_CHOREO", "跟着跳",
            "DANCE ALONG", ViralResponseCardType.Cool, 2,
            ViralActionTag.Style),
        new ViralResponseCardDefinition("HEART_THE_CHAT", "回个爱心",
            "SEND SOME LOVE", ViralResponseCardType.Cute, 3,
            ViralActionTag.Cute | ViralActionTag.Style),
        new ViralResponseCardDefinition("FUNNY_FALL", "整个大的",
            "GO BIG", ViralResponseCardType.Funny, 6,
            ViralActionTag.Funny | ViralActionTag.Extreme |
            ViralActionTag.Meme),
        new ViralResponseCardDefinition("ANSWER_THE_CHAT", "回应弹幕",
            "REPLY TO CHAT", ViralResponseCardType.Cute, 5,
            ViralActionTag.Casual | ViralActionTag.Cute)
    };

    // A separate entry for each move keeps Groove and Dance from sharing
    // one slot in the rotation, while preserving the existing scoring moods.
    private static readonly ViralAudienceTrendTarget[] ViralResponseCardTrends =
    {
        ViralAudienceTrendTarget.Skill, ViralAudienceTrendTarget.Hype,
        ViralAudienceTrendTarget.Skill, ViralAudienceTrendTarget.Cute,
        ViralAudienceTrendTarget.Funny, ViralAudienceTrendTarget.Interaction
    };

    // Independently authored chat, not translations or button instructions.
    // Players read the room: enjoying the groove, posing, dancing, returning
    // affection, making a scene, or acknowledging chat. Array order follows
    // ViralResponseCards; each language has ten lines per response.
    private static readonly string[][] ViralResponseCardCluesZh =
    {
        new[]
        {
            "这beat可以啊", "等等 好像真有点东西", "这段好听", "🔥🔥🔥",
            "有感觉了", "这鼓我喜欢", "刚刚那一下爽", "可以可以", "别停", "这段留着"
        },
        new[]
        {
            "哥们开始装起来了", "💀💀💀", "他真觉得自己很帅", "有那味了",
            "别装了哈哈哈", "让他装", "这镜头可以", "哥们入戏了", "😭😭", "帅完了"
        },
        new[]
        {
            "动起来啊", "怎么还坐着", "这段不跳？", "🕺🕺", "来了来了",
            "这段有点上头", "别坐着了", "跟上跟上", "这不得动一下", "气氛起来了"
        },
        new[]
        {
            "主播今天可以", "爱了爱了", "🫶🫶🫶", "好可爱哈哈", "主播看看我",
            "今天不喷你了", "难得支持一下", "❤️❤️", "我们还是爱你的", "给你个W"
        },
        new[]
        {
            "有点无聊了", "然后呢", "就这？", "整点活啊", "💀",
            "主播没活了", "来点节目效果", "我要睡着了", "救一下场", "做点什么啊哥"
        },
        new[]
        {
            "主播看弹幕吗", "看看我看看我", "这里！！", "他根本不看我们", "主播？",
            "看到我了吗", "回一下啊", "👋👋", "读弹幕！", "别装看不见"
        }
    };

    private static readonly string[][] ViralResponseCardCluesEn =
    {
        new[]
        {
            "wait this hard", "okayyy", "🔥🔥🔥", "this beat tho", "ngl this goes",
            "W beat", "hold up", "okay I hear it", "keep this", "this part >>>"
        },
        new[]
        {
            "bro thinks he's him 💀", "LET HIM COOK", "😭😭😭",
            "nahhh bro feeling himself", "okay tough guy", "he think he hard",
            "this mf 💀", "album cover ahh", "bro locked in", "😭 let him pose"
        },
        new[]
        {
            "MOVE BRO", "🕺🕺🕺", "how are u sitting rn", "THIS PART", "get up 😭",
            "okay we moving", "bro just sitting there", "vibe with it", "YOOOO",
            "this got me moving"
        },
        new[]
        {
            "WE LOVE U", "🫶🫶🫶", "W streamer", "love u bro", "rare chat W",
            "okay that was cute", "❤️❤️❤️", "chat loves u today", "my goat",
            "protect this man"
        },
        new[]
        {
            "do something 😭", "bro we falling off", "💀💀💀", "entertain us",
            "is that it", "stream dying", "WAKE UP", "bro ran out of content",
            "do SOMETHING", "save the stream 💀"
        },
        new[]
        {
            "NOTICE ME", "READ CHAT BRO", "👋👋👋", "HELLO???", "bro ignoring us",
            "LOOK AT CHAT", "say something 😭", "over here", "he does NOT read chat",
            "notice us bro"
        }
    };

    // This chat set uses only the ten supplied lines, with no rare alternatives.
    private static readonly string[][] ViralResponseCardRareCluesZh =
    {
        Array.Empty<string>(), Array.Empty<string>(), Array.Empty<string>(),
        Array.Empty<string>(), Array.Empty<string>(), Array.Empty<string>()
    };

    private static readonly string[][] ViralResponseCardRareCluesEn =
    {
        Array.Empty<string>(), Array.Empty<string>(), Array.Empty<string>(),
        Array.Empty<string>(), Array.Empty<string>(), Array.Empty<string>()
    };

    // Dedicated filler avoids accidentally hinting at a different response
    // through the generic Chat/Fan pools while the player reads a Moment.
    private static readonly string[] ViralMomentAmbientChatZh =
    {
        "这个beat还行", "808有点大", "刚进来 这是第几首", "这谁的歌",
        "耳机音量开太大了", "我外卖到了", "这灯有点好看", "画质怎么糊了",
        "刚卡了一下", "你们那边有延迟吗", "刚刚谁说的笑死", "前面的别刷了",
        "有人知道歌名吗", "这房间贴了多少海报", "边吃饭边看", "我网又卡了",
        "这音箱有点东西", "今天播多久", "耳机党集合", "差点坐过站"
    };

    private static readonly string[] ViralMomentAmbientChatEn =
    {
        "song name?", "bass is LOUD", "just got here what did i miss",
        "my headphones fighting for their life", "is it lagging for anyone else",
        "chat moving so fast", "who produced this", "the lighting kinda clean",
        "my food finally here", "why am i watching this at 3am", "wifi sold me",
        "anyone else on mobile", "that poster in the back", "volume check",
        "mods awake?", "brb", "youtube compression 😭", "wrong tab my bad",
        "how long they been live", "lurking from work"
    };

    // Moment-leading chat is authored as audience language, not objective UI.
    // Array order follows ViralAudienceTrendTarget: Funny, Skill, Cute, Hype,
    // Interaction. The player infers the room's direction from several voices.
    private static readonly string[][] ViralMomentRequestsZh =
    {
        new[]
        {
            "整点节目效果", "别告诉我你要认真唱", "搞个大的",
            "我要看事故", "今天必须出一个名场面", "主播别太正常",
            "来点预料之外的", "别稳了 直接放飞"
        },
        new[]
        {
            "来个狠的", "这个beat不跳真的可惜", "副歌了兄弟动起来",
            "让我看看水平", "别光站着", "这段能不能秀一下",
            "下一拍给我踩住", "这段来点真功夫"
        },
        new[]
        {
            "比个心看看", "别装高冷", "来点可爱的",
            "给旁边哥们一个心", "这段宠一下粉不过分吧",
            "对镜头笑一下", "来个能让老粉尖叫的"
        },
        new[]
        {
            "别怂", "气氛都到这了", "这段必须顶起来",
            "Drop给我接住", "来个能剪进切片的",
            "这一段必须有画面", "别让前面的铺垫白费"
        },
        new[]
        {
            "主播看我", "点个名啊", "回复一下弹幕",
            "跟观众互动一下", "读我名字", "别光顾着跳",
            "接一下刚才那句话", "随便挑个人回一下"
        }
    };

    private static readonly string[][] ViralMomentExpectationsZh =
    {
        new[]
        {
            "他今天肯定要整活", "这人一认真我就想笑",
            "感觉要出事故", "这种地方不搞点抽象说不过去",
            "他这个表情一看就没好事", "旁边那位已经做好心理准备了"
        },
        new[]
        {
            "这首歌最爽就是副歌", "这个beat很适合跳",
            "前面铺垫这么久该有大招了", "这里不上动作真的浪费",
            "这一段很考验真本事", "他要是接住我就服"
        },
        new[]
        {
            "感觉比心会很搭", "这段适合宠一下粉",
            "他只要别装酷就有了", "这里来点可爱的应该很对",
            "镜头都给到脸了该互动了", "这段突然温柔一下会很杀"
        },
        new[]
        {
            "我只等drop", "高潮应该就在这",
            "这段要是接住就有了", "前面铺垫这么久别让我白等",
            "直播间就差这一把火", "这个点过去可就没机会了"
        },
        new[]
        {
            "弹幕喊半天了他看见没", "这时候回弹幕效果应该不错",
            "他要是接一句弹幕就有意思了", "观众都递话了看他接不接",
            "他刚才是不是瞄到弹幕了", "这时候回应一下气氛正好"
        }
    };

    private static readonly string[] ViralMomentPredictionsZh =
    {
        "感觉要来了", "他是不是准备那个动作", "这个地方肯定有东西",
        "兄弟别让我失望", "副歌来了", "我感觉他要整活",
        "不要翻车啊哈哈", "我赌他会摔", "下一拍要来了",
        "等等 他是不是在等这个点", "旁边哥们已经准备好了",
        "这里绝对要发生点什么", "他刚才往镜头看了一眼",
        "这个停顿不像是没事", "旁边那位突然认真了",
        "我有预感下一秒要出事", "这段肯定提前设计过",
        "弹幕先别刷 我想看清楚"
    };

    private static readonly string[][] ViralMomentTrollsZh =
    {
        new[] { "别整了我害怕", "他一整活旁边人就遭殃", "求你正常一次", "别听他们的要出事", "我先替旁边那位报警" },
        new[] { "不要跳哈哈", "他跳舞一定灾难", "求你站着就好", "坐着唱也挺好的", "别为难自己的四肢" },
        new[] { "不要比心求你了", "装高冷挺适合你的", "别突然可爱我不习惯", "镜头会尴尬的", "还是继续板着脸吧" },
        new[] { "别期待了等下又没接住", "散了吧不会有东西的", "这段大概率白等", "他看起来已经忘了下一拍", "建议大家降低预期" },
        new[] { "别看弹幕都是害你的", "主播看不见也挺好", "别点名我先跑了", "回谁都别回刚才那个", "弹幕没有一个真心帮你的" }
    };

    private static readonly string[][] ViralMomentRequestsEn =
    {
        new[] { "do something unhinged", "give us a disaster", "make this a clip", "do something stupid here" },
        new[] { "this beat needs a move", "show us what you got", "move when the hook hits", "don't waste this drop" },
        new[] { "do the heart", "drop the cool act", "give chat something cute", "heart the camera" },
        new[] { "don't fold here", "catch this drop", "make the next part count", "give us a clip" },
        new[] { "read chat", "say my name", "answer somebody", "stop ignoring us" }
    };

    private static readonly string[][] ViralMomentExpectationsEn =
    {
        new[] { "he is definitely about to do something dumb", "this feels like an accident waiting to happen", "no way he stays normal here" },
        new[] { "the hook is the best part", "this beat was made for a move", "all this build better lead somewhere" },
        new[] { "a heart would actually work here", "this part needs fan service", "he might finally drop the tough act" },
        new[] { "I only came for the drop", "if he catches this part we have a clip", "the build has to pay off here" },
        new[] { "chat has been feeding him lines", "this is where you answer chat", "let's see if he notices us" }
    };

    private static readonly string[] ViralMomentPredictionsEn =
    {
        "something is coming", "he is waiting for that beat", "this part definitely has a move",
        "don't let us down", "the hook is here", "I think he is about to troll",
        "please don't sell this", "I bet he falls", "next beat is the one",
        "wait his friend looks ready", "this is about to become a clip"
    };

    private static readonly string[][] ViralMomentTrollsEn =
    {
        new[] { "please act normal for once", "every stunt hurts his friend", "do not give him ideas" },
        new[] { "do NOT dance lmao", "him dancing would be a disaster", "standing still is safer" },
        new[] { "please don't do the heart", "the tough act works better", "cute is not in the budget" },
        new[] { "lower your expectations chat", "he is about to miss again", "this build is going nowhere" },
        new[] { "chat is setting you up", "ignoring us might be smarter", "do not read my name" }
    };

    private static readonly string[][] ViralHypeStateCommentsZh =
    {
        new[]
        {
            "有点冷了", "人呢", "主播状态不太对", "刚才那下把气氛打没了",
            "怎么突然安静了", "弹幕都去吃饭了？", "哥们救一下场",
            "旁边那位都不知道说什么了"
        },
        new[]
        {
            "慢慢热起来了", "这直播开始有点意思", "再来一个就有了",
            "好像找到感觉了", "人数开始往上走了", "这段比刚才顺",
            "别停 继续这个状态", "直播间终于醒了"
        },
        new[]
        {
            "弹幕开始看不清了", "直播间突然来人了", "这次还能整什么",
            "怎么突然这么多人", "刚进来就赶上大的？", "弹幕刷慢点",
            "这场开始不对劲了", "外面是不是有人搬过来了"
        },
        new[]
        {
            "谁录屏了", "这段马上要被搬运", "外面是不是都在看", "切片组上班",
            "刚才那段已经传出去了", "直播间人数疯了", "评论区马上见",
            "我朋友刚把链接甩给我"
        }
    };

    private static readonly string[][] ViralHypeStateCommentsEn =
    {
        new[] { "the room went quiet", "where did everybody go", "that killed the mood" },
        new[] { "okay the room is warming up", "this is getting interesting", "one more good moment" },
        new[] { "chat is moving too fast", "where did all these viewers come from", "what does he do next" },
        new[] { "somebody clip that", "this is leaving the stream", "the whole internet is here", "clip team clock in" }
    };

    private static readonly string[] ViralGiftRushCommentsZh =
    {
        "卧槽", "送了送了", "这波真炸了", "主播起飞", "榜一来了",
        "谁送的火箭", "再来一个", "今天有东西啊", "🔥🔥🔥", "WWWWW"
    };

    private static readonly string[] ViralGiftRushCommentsEn =
    {
        "W", "LETS GOOO", "HE'S COOKING", "WHO SENT THAT", "BROOOO",
        "🔥🔥🔥", "ANOTHER ONE", "BIG W", "CLIP THAT",
        "CHAT IS GOING CRAZY"
    };

    private static readonly ViralComboDefinition[] ViralCombos =
    {
        new ViralComboDefinition("DRAMA", "DRAMA HYPE CHAIN", "DRAMA HYPE CHAIN",
            "MEME", 2, 3, 5),
        new ViralComboDefinition("TOO_COOL", "TOO COOL HYPE CHAIN",
            "TOO COOL HYPE CHAIN", "COOL", 1, 0, 4),
        new ViralComboDefinition("WTF", "WTF HYPE CHAIN", "WTF HYPE CHAIN",
            "MEME", 6, 7, 2)
    };

    // Chinese and English use separate, native livestream vocabularies. They
    // deliberately are not translations of one another.
    private static readonly string[] ViralNormalReactionsZh =
    {
        "来了", "刚来", "？", "？？？", "这是在干嘛", "不是 这谁啊",
        "刚进来 什么情况", "好好好", "行", "有点意思", "让我看看",
        "这歌还行", "这beat可以啊", "这谁的歌", "主播自己做的吗",
        "怎么有点上头", "不是 怎么越听越顺耳了", "这直播间怎么这么多人",
        "主播是干什么工作的", "主播多大", "主播哪里人", "主播每天播吗",
        "主播几点下播", "主播怎么不说话", "主播看弹幕", "主播看一下弹幕",
        "主播能看到吗", "主播别装看不见"
    };

    private static readonly string[] ViralGoodReactionsZh =
    {
        "可以", "这波可以", "有点东西", "还真行", "好好好", "这下有了",
        "感觉来了", "对味了", "这一下可以", "有点帅", "这动作还挺合适",
        "还真给他跟上了", "不是 还可以啊", "我以为他不会", "渐入佳境了",
        "开始有感觉了"
    };

    private static readonly string[] ViralPerfectReactionsZh =
    {
        "不是哥们你开辅助了？", "这手是装了吸附吗", "判定线：你礼貌吗",
        "这不是判定线 这是磁铁", "建议严查鞋底", "节拍器看了都想拜师",
        "我的延迟都没他准", "这一拍踩得比我上班打卡还准",
        "不是运气 我盯着呢", "主播你偷偷练了多久", "手柄替他玩的吧",
        "这波属于人和beat签了合同", "拍子路过被他拽回来了",
        "别按了 判定线快冒烟了", "这谁还分得清主播和节拍器",
        "完了 给他找到说明书了", "刚进来 这是决赛吗",
        "不是 直播间有高手", "这一下值得弹幕集体起立",
        "我撤回刚才的问号", "前面的问号现在全是感叹号",
        "黑子正在删除输入框", "房管把刚才说他不会的挂一下",
        "切片老师已经起标题了", "算法：好的我知道该推谁了",
        "这段明天出现在我妈手机里", "导演呢 给他加鸡腿",
        "有人录屏吗 我手在鼓掌", "我不允许这段没有回放",
        "我家猫都开始点头了", "楼下以为我在装修",
        "耳机说它尽力了", "808：收到", "这一下把弹幕打整齐了",
        "这下连隔壁直播间都听到了", "主播的手比弹幕先到",
        "刚才那一下我替判定线疼", "这拍子现在归主播管了",
        "慢放呢 我要逐帧举报", "不是 这也能正好卡上？"
    };

    private static readonly string[] ViralSyncReactionsZh =
    {
        "谁说内娱没有齐舞", "内娱有自己的齐舞", "早知道留到春晚看了",
        "这不比春晚差", "春晚缺你俩", "春晚节目组在看吗",
        "建议今年春晚安排一下", "我宣布今年春晚提前开始",
        "春晚导演睡不着了", "央视后台已经开始研究了",
        "导演组连夜偷素材", "节目单有你俩一份", "这不得上春晚",
        "这同步率什么水平", "同步率99%", "动作老师出来解释一下",
        "你俩排练多久", "说没练过我是不信的", "这默契离谱",
        "一个动作都不差", "像复制粘贴", "逐帧看都找不出差",
        "两个人像一个人", "这波属于双人成行", "建议直接出道",
        "组合名想好了", "这俩是不是背着我偷偷练了",
        "刚才谁说他们不会跳的", "我宣布成立新男团",
        "经纪公司已经在路上了", "内娱最后的希望",
        "练习生终于找到工作了", "这不得签约", "资本看了流泪",
        "我以为进错直播间了", "确定不是晚会？",
        "等等 这是个人直播？", "主播背着我们排练了？"
    };

    private static readonly string[] ViralSyncFailReactionsZh =
    {
        "早知道留到春晚看了（事故版）", "这是什么杂技节目",
        "春晚看了沉默", "动作一致也是一种天赋", "别人齐舞 你们齐卡",
        "这默契用错地方了", "一个都没跟上但居然很整齐",
        "动作老师已经退出直播间", "经纪公司走到门口又回去了",
        "导演组：素材还是很好的", "谁说失败不能同步",
        "这不是齐舞 这是一起倒闭", "节目效果也是效果",
        "两个人同时忘动作也是默契", "说没排练过这段我信了"
    };

    private static readonly string[] ViralGreatReactionsZh =
    {
        "卧槽", "不是", "？", "？？？？？", "等一下", "不是 他真会啊",
        "真会？", "我去", "有东西的", "这下真有了", "这波没得说",
        "坏了 真让他装到了", "给他装到了", "不是蒙的？",
        "我承认刚才声音大了点", "刚才谁说他不会的", "黑子说话", "黑子呢",
        "怎么没人说话了", "这下黑子沉默了", "有实力的", "主播有点东西",
        "这哥们真会"
    };

    private static readonly string[] ViralPeakReactionsZh =
    {
        "来了", "就是这", "这段有了", "这段真可以", "不是 这不得火？",
        "感觉要火", "这下真要火了", "录屏", "有人录吗", "这段录一下",
        "切片呢", "这段能剪", "这段发出去真有了", "这下吃上互联网了",
        "流量密码让他找到了", "你是懂流量的", "这波只能给到拉满",
        "评论区已经能想象到了", "明天不会全是这个吧", "感觉马上要刷到了"
    };

    private static readonly string[] ViralFailReactionsZh =
    {
        "？", "啊？", "不是", "哥们", "你", "哈哈", "怎么了", "没跟上啊",
        "慢了", "这一下没跟上", "怎么突然乱了", "刚才不是还挺好吗",
        "不是你刚才不是会吗", "夸早了", "撤回", "当我上一条没发",
        "这波怎么说", "这波不好说", "这波只能给到拉完了", "拉了",
        "有点拉", "很难评", "主播解释一下", "突然有点尴尬"
    };

    private static readonly string[] ViralFailStreakReactionsZh =
    {
        "别", "哥", "稳住", "怎么越来越不对了", "主播怎么了", "别紧张啊",
        "感觉他开始慌了", "有点急了", "主播急了", "开始汗流浃背了",
        "汗流浃背了老弟", "越跳越乱了", "我怎么开始替他紧张了",
        "不是刚才还挺帅的吗", "刚才那个人呢", "要不歇会", "哥你缓一下",
        "旁边哥们表情不对了", "感觉合作要黄", "我已经不敢看了",
        "刚才谁夸他的"
    };

    private static readonly string[] ViralFunnyReactionsZh =
    {
        "？", "？？？", "不是", "不是哥们", "哈哈哈哈哈哈", "你干嘛",
        "什么意思", "我请问呢", "这是什么意思", "我没看懂", "好抽象",
        "太抽象了", "我真服了", "这什么动作", "谁教你的", "怎么想到的",
        "你别说", "你还真别说", "有点东西", "虽然没看懂但是想笑",
        "艺术我不懂", "这波很难评价", "主播多少有点自己的理解",
        "这是什么新赛道"
    };

    // Short laughter messages are emitted as an immediate crowd burst after
    // a funny move. Keep them separate from the descriptive funny pool so the
    // room briefly looks like a real chat laughing together.
    private static readonly string[] ViralFunnyLaughBurstZh =
    {
        "哈哈哈", "哈哈哈哈", "哈哈哈哈哈哈", "哈哈哈哈哈哈哈哈",
        "hhhh", "hhhhhh", "hhhhhhhh", "笑死", "救命哈哈哈哈",
        "不是哈哈哈哈", "？？？哈哈哈哈", "哥你在干嘛哈哈哈",
        "我真绷不住了", "哈哈哈哈别这样", "旁边那个也笑了"
    };

    private static readonly string[] ViralFallReactionsZh =
    {
        "？", "？？？？？", "我草", "不是？？？", "哈哈哈哈哈哈哈哈",
        "怎么躺下了", "你干嘛", "哥们你先起来", "起来", "地上凉",
        "主播还好吗", "有人管一下吗", "怎么突然倒了", "不是你来真的",
        "给我看傻了", "这算动作吗", "这波属于工伤", "旁边人都看傻了",
        "这也在计划里吗", "别管 效果出来了", "早知道留到春晚看了（摔跤版）",
        "这是什么杂技节目", "动作一致也是一种天赋", "别人齐舞 你们齐倒",
        "倒下都能同步", "这不是齐舞 这是一起倒闭", "春晚看了沉默"
    };

    private static readonly string[] ViralFall808ReactionsZh =
    {
        "不是 他怎么正好倒这了", "哈哈哈哈哈哈哈哈", "808：坐下",
        "这一下真给他震倒了", "低音一响人没了", "不是这808劲这么大吗",
        "音响赔钱", "地板没事吧", "哥你还好吗", "旁边人都懵了",
        "不是故意的我不信", "这也能卡上？", "你别说还真合适",
        "这段给我录下来"
    };

    private static readonly string[] ViralRepeatReactionsZh =
    {
        "又来？", "不是 又是这个", "怎么还是这个", "哥是不是只会这一招",
        "又开始了", "我就知道", "哈哈哈哈又来了", "主播真的很喜欢这个动作",
        "第三次了哥", "换一个", "还有别的吗", "老师只教了这一招是吧",
        "别急 他等下还要来", "我已经知道下一步是什么了", "不会又来吧", "果然"
    };

    private static readonly string[] ViralQuestionReactionsZh =
    {
        "主播多大", "主播哪里人", "主播做什么工作的", "主播有对象吗",
        "主播单身吗", "主播衣服有链接吗", "主播帽子哪买的", "主播用什么耳机",
        "这麦多少钱", "主播几点下播", "主播每天播吗", "主播有群吗",
        "主播看私信吗", "主播回一下", "主播能看到我吗",
        "一个亿能私联主播吗", "两个亿能加微信吗", "主播V我50看看实力",
        "主播能借我50吗", "主播缺房管吗", "主播缺助理吗", "主播缺对象吗",
        "刚来 有课代表吗"
    };

    private static readonly string[] ViralBrainrotReactionsZh =
    {
        "关注了 能退吗", "取关了 之前没关注", "主播爆个金币",
        "我妈问我在看什么", "我爸说这个不行", "我奶说小伙挺精神",
        "我家猫看了一眼走了", "狗刚才叫了一声", "在公司厕所看的",
        "老板来了", "老板现在也在看", "外卖到了主播帮我拿一下",
        "主播你先播着我去洗个澡", "刚睡醒 这是哪", "刚分手就刷到这个",
        "我请问呢", "好好好", "这下不得不看了", "算法你什么意思",
        "大数据觉得我喜欢这个？", "为什么会推给我"
    };

    private static readonly string[] ViralChatReactionsZh =
    {
        "黑子说话", "黑子呢", "怎么没人说话了", "这下黑子沉默了",
        "刚才谁夸他的", "刚才谁说他不会的", "弹幕别太损了", "房管呢",
        "你们是真坏啊", "刚才谁说不行的"
    };

    private static readonly string[] ViralAuraReactionsZh =
    {
        "给他装到了", "坏了 真让他装到了", "这波只能给到拉满",
        "有实力的", "这下吃上互联网了", "流量密码让他找到了",
        "这波只能给到拉完了", "夸早了"
    };

    private static readonly string[] ViralFanReactionsZh =
    {
        "这歌真可以", "什么时候发歌", "已经关注了", "主播别管弹幕",
        "从第一天就在了", "感觉你真要火了", "快发完整版", "继续做歌",
        "已经加歌单了", "别忘了老粉"
    };

    private static readonly string[] ViralTrollReactionsZh =
    {
        "就这", "很难评", "谁在听这个", "主播觉得自己火了",
        "可以下播了", "取关了 之前没关注", "这也叫歌？", "没人问啊",
        "职业生涯速通", "主播最大粉丝是自己"
    };

    private static readonly string[] ViralNormalReactionsEn =
    {
        "yo", "wait", "???", "who is this", "what's happening 😭",
        "just got here", "what did I miss", "chat what is this", "okayyy",
        "hold up", "wait this song kinda hard", "this beat lowkey hard",
        "who made this", "is this his song?", "why is this actually catchy",
        "okay I see it", "let him cook", "chat let him cook",
        "bro might be cooking", "what are they doing 😭", "how did I get here",
        "why am I still watching"
    };

    private static readonly string[] ViralGoodReactionsEn =
    {
        "okay", "okayyy", "I see you", "not bad", "wait", "hold on",
        "that was clean", "okay that worked", "lowkey clean", "I see the vision",
        "wait he's getting it", "bro got rhythm", "okay he can move",
        "that actually fit", "not gonna lie that was nice", "he's warming up"
    };

    private static readonly string[] ViralPerfectReactionsEn =
    {
        "bro has rhythm aim assist", "check his shoes for magnets",
        "the judge line just got mugged", "the metronome is taking notes",
        "my ping could never", "chat delete the question marks",
        "the beat signed a contract with him", "808 said yes sir",
        "somebody check the replay", "my cat started nodding",
        "bro clocked in exactly on time", "the judge line is overheating",
        "mods investigate that timing", "he dragged the beat back into place",
        "he found the instruction manual", "the algorithm just stood up",
        "clip editor already making the thumbnail", "the hater stopped typing",
        "even the lag hit perfect", "that timing needs a permit",
        "the beat owes him money now", "I looked away for ONE second",
        "bro and the beat share one brain cell", "the timeline filed a complaint",
        "not the casual frame-perfect", "the controller played itself",
        "wait are we in the finals", "this stream got a boss fight now",
        "my headphones just applauded", "the beat said my bad",
        "he landed on the exact pixel", "slow-mo that I need evidence",
        "chat just stood up", "who let the metronome stream",
        "that was suspiciously legal", "the timing line needs a vacation"
    };

    private static readonly string[] ViralSyncReactionsEn =
    {
        "WHO SAID POP HAS NO CHOREO", "the synchronization is crazy",
        "did they rehearse this in secret", "two people one animation",
        "copy and paste choreography", "99% sync rate",
        "the choreographer needs to explain", "they share one controller",
        "this is a whole award show", "book them for the halftime show",
        "the talent agency is calling", "new duo just dropped",
        "okay what is the group name", "they practiced this I don't care",
        "motion tracking gave up", "not one frame out of place",
        "bro I thought this was a livestream", "this looks pre-recorded",
        "the director just found the finale", "somebody sign them",
        "the chemistry is unfair", "same brain same beat",
        "that was suspiciously synchronized", "duo queue working perfectly"
    };

    private static readonly string[] ViralSyncFailReactionsEn =
    {
        "synchronized failure is still synchronization",
        "two people one mistake", "they missed in the exact same font",
        "the choreographer just disconnected", "the agency stopped calling",
        "that was a coordinated shutdown", "same brain wrong beat",
        "the timing was wrong but the teamwork was right",
        "this is not choreography this is co-op damage",
        "they rehearsed the mistake", "award show blooper of the year",
        "the director said keep rolling", "failing together builds character"
    };

    private static readonly string[] ViralGreatReactionsEn =
    {
        "YOOOO", "WAIT", "???", "AIN'T NO WAY", "nah hold on",
        "wait he's actually good", "BRO CAN MOVE???", "nah he actually got it",
        "okay he's locked in", "bro locked in", "HE HIT THAT", "that was clean",
        "nah that was crazy", "bro cooked", "HE COOKED", "let him cook",
        "I wasn't familiar with your motion", "my bad bro I wasn't familiar",
        "okay I take it back", "haters real quiet rn", "chat got quiet 😭"
    };

    private static readonly string[] ViralPeakReactionsEn =
    {
        "CLIP IT", "SOMEBODY CLIP THAT", "nah clip this", "THIS THE ONE",
        "this is the clip", "yeah this is going viral",
        "oh this is definitely getting posted", "TikTok gonna eat this up",
        "this about to be everywhere", "I can already see the edits",
        "yeah it's over", "bro found the formula", "he knows what he's doing",
        "this might actually blow up", "chat we're witnessing history 😭"
    };

    private static readonly string[] ViralFailReactionsEn =
    {
        "?", "bro", "BRO 😭", "wait", "nah", "what was that", "bro what 😭",
        "you good?", "he lost it", "that was rough", "little awkward",
        "nah that wasn't it", "bro missed the vibe", "what happened 😭",
        "wait weren't you just good", "I spoke too soon", "nvm", "I take it back",
        "forget what I said", "chat ignore my last message"
    };

    private static readonly string[] ViralFailStreakReactionsEn =
    {
        "bro", "BRO", "nah stop 😭", "you good???", "he's nervous",
        "bro getting nervous", "he's panicking 😭", "bro lost the rhythm",
        "it's getting worse", "somebody help him", "nah he's fighting for his life",
        "bro is struggling", "this is painful", "I can't watch 😭",
        "wait what happened to him", "he was doing so good", "bro fell apart",
        "the other guy looks concerned 😭", "yeah this collab might be over"
    };

    private static readonly string[] ViralFunnyReactionsEn =
    {
        "???", "BRO???", "WHAT 😭", "nah what is he doing", "bro what",
        "WHAT IS THAT", "why did he do that 😭", "I'm crying", "nahhhh",
        "this dude 😭", "what am I watching", "bro got his own technique",
        "I don't understand but I respect it", "wait why did that kinda work",
        "lowkey worked", "bro might be onto something", "this is so unserious",
        "internet was a mistake"
    };

    private static readonly string[] ViralFunnyLaughBurstEn =
    {
        "HAHAHA", "HAHAHAHA", "LMAO", "LMAOOOO", "I'M CRYING",
        "BROOOO 😭", "NAHHH 😭", "PLEASE 😭", "I CAN'T",
        "chat is losing it"
    };

    private static readonly string[] ViralFallReactionsEn =
    {
        "???", "BRO", "AIN'T NO WAY 😭", "WHY DID HE FALL", "GET UP 😭",
        "bro get up", "you good???", "IS HE OKAY", "nahhh 😭",
        "why is he on the floor", "who told him to do that", "I'm crying",
        "the other dude looks so confused", "bro committed to it",
        "wait was that intentional", "nah that had to be intentional"
    };

    private static readonly string[] ViralFall808ReactionsEn =
    {
        "THE 808 TOOK HIM OUT 😭", "bro got hit by the bass",
        "808 said SIT DOWN", "THE BASS 😭", "nah the 808 got hands",
        "bro got folded by the 808", "why did that line up perfectly 😭",
        "AIN'T NO WAY", "wait that was actually perfect", "nah he planned that",
        "there's no way that was accidental", "CLIP THAT"
    };

    private static readonly string[] ViralRepeatReactionsEn =
    {
        "again???", "bro not again 😭", "HE DID IT AGAIN", "same move 😭",
        "does he know another move", "bro got one move",
        "that's his signature at this point", "not this again",
        "I knew he was gonna do it", "called it", "watch he's gonna do it again",
        "there it is 😭", "bro really loves that move", "okay we get it",
        "please do something else"
    };

    private static readonly string[] ViralAuraReactionsEn =
    {
        "+1000 aura", "aura 📈", "infinite aura", "okay aura", "bro gained aura",
        "nah that's negative aura", "-500 aura", "aura gone",
        "bro lost all his aura", "aura bankruptcy", "generational aura loss"
    };

    private static readonly string[] ViralQuestionReactionsEn =
    {
        "how old is bro", "where is he from", "what does bro do for a living",
        "is he single", "what headphones are those", "where'd you get that shirt",
        "what mic is that", "what time you ending stream", "you stream every day?",
        "bro read chat", "READ CHAT", "check your DMs", "bro ignoring chat",
        "can bro see us", "can I get a follow", "$1 million for a follow back?",
        "how much to join the stream", "what song is this",
        "where can I stream this"
    };

    private static readonly string[] ViralBrainrotReactionsEn =
    {
        "bro can you lend me $20", "bro owes me money",
        "my mom said turn this off", "my dog just left the room",
        "my cat is watching this", "watching this at work rn",
        "my boss just walked in", "my boss watching too",
        "just woke up what is happening", "how did I get here",
        "why did the algorithm show me this", "TikTok explain yourself",
        "I was supposed to go to sleep", "it's 3am bro", "I have work tomorrow",
        "chat I forgot my laundry", "anyone else hungry",
        "bro blink twice if you need help"
    };

    private static readonly string[] ViralChatReactionsEn =
    {
        "chat chill", "CHAT 😭", "y'all are evil", "why is chat like this",
        "leave bro alone", "nah chat is right", "who said that 😭", "mods???",
        "MODS", "ban that guy 😭", "W chat", "L chat",
        "chat switched up so fast", "y'all were hating 10 seconds ago",
        "now everybody a fan 😭"
    };

    private static readonly string[] ViralFanReactionsEn =
    {
        "been here since day one", "don't listen to chat bro 😭",
        "THE SONG IS ACTUALLY FIRE", "drop this already",
        "when is this dropping???", "I need this on my playlist", "underrated fr",
        "bro is gonna blow up", "remember us when you're famous", "day 1 gang",
        "LET'S GOOOO", "FINALLY THIS SONG", "I knew this would go viral",
        "common W", "keep cooking king"
    };

    private static readonly string[] ViralTrollReactionsEn =
    {
        "fell off already", "3 viewers 💀", "mid", "who listens to this",
        "bro thinks he's famous", "pack it up", "it's over", "L + ratio",
        "delete the song", "nobody asked for this",
        "we making it back to 0 listeners 🔥", "bro's biggest fan is himself",
        "career speedrun any%", "this MIGHT be music",
        "Spotify gonna file a restraining order"
    };

    private static readonly string[] ViralCommentAuthors =
    {
        "lilgoat23", "anime_lover", "darkside99", "fakeprodd",
        "memeking", "808archive", "cutegirl777", "real_rapper",
        "drillking99", "nightshift", "wavyfan", "basementkid"
    };

    private static readonly ViralCommentTag[] ViralPeakCommentPattern =
    {
        ViralCommentTag.Hype, ViralCommentTag.Hype, ViralCommentTag.Fan,
        ViralCommentTag.Hype, ViralCommentTag.Absurd, ViralCommentTag.Hype
    };

    private static readonly ViralCommentTag[] ViralMemeCommentPattern =
    {
        ViralCommentTag.Absurd, ViralCommentTag.Hype, ViralCommentTag.Absurd,
        ViralCommentTag.Fan, ViralCommentTag.Hype
    };

    private static readonly ViralCommentTag[] ViralWinningCommentPattern =
    {
        ViralCommentTag.Normal, ViralCommentTag.Hype, ViralCommentTag.Hype,
        ViralCommentTag.Fan, ViralCommentTag.Absurd
    };

    private static readonly ViralCommentTag[] ViralFirstWinCommentPattern =
    {
        ViralCommentTag.Normal, ViralCommentTag.Hype, ViralCommentTag.Hype,
        ViralCommentTag.Normal
    };

    private static readonly ViralCommentTag[] ViralColdCommentPattern =
    {
        ViralCommentTag.Normal, ViralCommentTag.Troll, ViralCommentTag.Fail,
        ViralCommentTag.Normal, ViralCommentTag.Troll
    };

    private static readonly ViralCommentTag[] ViralNormalCommentPattern =
    {
        ViralCommentTag.Normal, ViralCommentTag.Normal, ViralCommentTag.Fan,
        ViralCommentTag.Normal, ViralCommentTag.Absurd, ViralCommentTag.Troll
    };

    private bool viralChallengeOpen;
    private ViralChallengePhase viralChallengePhase;
    private const int ViralProducerFeatSongId = 100;
#if UNITY_EDITOR
    private bool viralEditorDebugSongUnlocked;
#endif
    private const float ViralRhythmResolveHoldSeconds = .72f;
    // Align the rhythm judgement with the right edge of the left-side chat
    // feed, so players can read reactions without losing the incoming nodes.
    private const float ViralTimelineJudgeNormalizedX = .28f;
    private int viralSelectedSong = -1;
    // Gameplay still uses the authored task slot for balancing and legacy
    // archive stems. The file ID distinguishes every released master inside
    // that slot, so remixes and free releases remain individually selectable.
    private string viralSelectedMusicFileId = "";
    private string viralPreviewPlaybackMusicFileId = "";
    private Vector2 viralSongPickerScroll;
    private readonly int[] viralSelectedActions = { -1, -1, -1 };
    private readonly int[] viralTimingGrades = { -1, -1, -1 };
    private readonly List<ViralChallengeNode> viralChallengeNodes =
        new List<ViralChallengeNode>();
    private readonly ViralTimingSettings viralTimingSettings =
        new ViralTimingSettings();
    private ViralGameplayState viralGameplayState =
        ViralGameplayState.Preparing;
    private float viralSongDuration;
    private float viralSongTime;
    private float viralLastRenderedSongTime;
    private bool viralRenderedSongTimeValid;
    private float viralTimingPressFeedbackAt = -99f;
    private float viralFinishAt;
    private int viralActiveAction = -1;
    private ViralMomentInteractionState viralMomentInteractionState =
        ViralMomentInteractionState.Idle;
    private readonly int[] viralMomentCardChoices = { 0, 1, 2 };
    private readonly int[] viralPreviousMomentCardChoices = { -1, -1, -1 };
    private int viralMomentSelectedCard = -1;
    private int viralMomentPreferredCard = -1;
    private int viralMomentNegativeHypeCard = -1;
    private int viralPreMomentClueStreak;
    private int viralPreMomentAmbientStreak;
    private bool viralMomentRareClueUsed;
    private ViralChallengeNode viralActiveMomentNode;
    private float viralMomentResolveUntil;
    private float viralGiftRushUntil;
    private float viralGiftRushStartedAt;
    private float viralGiftRushExitStartedAt;
    private float viralGiftRushPausedSeconds;
    private float viralCardSelectionStartedAt = -1f;
    private float viralCardSelectionPausedSeconds;
    private float viralGiftRushNextCommentAt;
    private bool viralGiftRushPending;
    private int viralGiftRushCount;
    private int viralGiftRushIncome;
    private int viralGiftRushFansGain;
    private GiftRushFxController viralGiftRushFx;
    private float viralNextAutoPerformanceAt;
    private int viralLastUsedAction = -1;
    private int viralRepeatedActionCount;
    private int viralPerfectCount;
    private int viralGoodCount;
    private int viralBadCount;
    private int viralMissCount;
    private int viralLiveViralGain;
    private int viralLiveFansGain;
    private int viralLiveMoneyEarned;
    private int viralLiveStreetGain;
    private float viralRewardTrafficUnits;
    private float viralRewardFanUnits;
    private float viralRewardIncomeUnits;
    private float viralRewardStreetUnits;
    private int viralStartingPopularity;
    private int viralCurrentPopularity;
    private int viralBestMomentValue;
    private int viralLastMomentScore;
    private float viralLastMomentAt;
    private string viralBestMoment = "";
    private string viralCurrentSection = "INTRO";
    private int viralLiveActionIndex = -1;
    private float viralLiveNextActionAt;
    private float viralActionStartedAt;
    private float viralLiveStartedAt;
    private double viralAudioDspStartedAt = -1d;
    private int viralViewers;
    private int viralStartingViewers;
    private int viralTargetViewers;
    private int viralPeakViewers;
    private float viralHype;
    private float viralTargetHype;
    private float viralLastHypeChange;
    private float viralLastHypeChangeAt = -99f;
    private ViralHypeBand viralLastHypeBand = ViralHypeBand.Building;
    private float viralHypeStateBannerUntil;
    private string viralHypeStateBanner = "";
    private ViralAudienceMood viralAudienceMood;
    private float viralNextAudienceMoodDriftAt;
    private readonly int[] viralMomentTrendUseCounts = new int[ViralResponseCards.Length];
    private readonly int[] viralAmbientTrendUseCounts = new int[ViralResponseCards.Length];
    private int viralLastMomentTrendCard = -1;
    private int viralLastAmbientTrendCard = -1;
    private int viralPlannedMomentCard = -1;
    private ViralAudienceTrendTarget viralMomentTrendPrimary =
        ViralAudienceTrendTarget.Hype;
    private ViralAudienceTrendTarget viralMomentTrendSecondary =
        ViralAudienceTrendTarget.Skill;
    private float viralLastAudienceMatch;
    private float viralLastEventQuality;
    private ViralActionResult viralCurrentActionResult;
    private string viralCurrentCombo = "";
    private float viralMomentUntil;
    private float viralRhythmCycleStartedAt;
    private float viralRhythmOneWaySeconds = 1.05f;
    private float viralRhythmJudgementUntil;
    private string viralRhythmJudgement = "";
    private float viralNextOrganicCommentAt;
    private int viralCommentSequence;
    private int viralClueColorIndex;
    private static readonly Color[] ViralClueColors =
    {
        new Color(.30f, .92f, 1f),
        new Color(1f, .86f, .30f),
        new Color(1f, .48f, .76f),
        new Color(.48f, 1f, .60f),
        new Color(.76f, .60f, 1f)
    };
    private int viralSuccessStreak;
    private int viralPeakHypeChain;
    private int viralFailStreak;
    private string viralLastCommentText = "";
    private readonly List<ViralLiveComment> viralLiveComments =
        new List<ViralLiveComment>();
    private readonly List<ViralChatCandidate> viralChatCandidates =
        new List<ViralChatCandidate>();
    private const int ViralHitParticlePoolSize = 12;
    private const int ViralFloatingFeedbackPoolSize = 4;
    private readonly ViralHitParticleState[] viralHitParticlePool =
        new ViralHitParticleState[ViralHitParticlePoolSize];
    private readonly ViralFloatingFeedbackState[] viralFloatingFeedbackPool =
        new ViralFloatingFeedbackState[ViralFloatingFeedbackPoolSize];
    private bool viralHitFeedbackActive;
    private float viralHitFeedbackStartedAt;
    private ViralTimingGrade viralHitFeedbackGrade = ViralTimingGrade.None;
    private ViralNodeType viralHitFeedbackNodeType = ViralNodeType.Normal;
    private float viralHitFeedbackStrength;
    private float viralHitFeedbackTimingDelta;
    private ViralChallengeRecord viralChallengeRecord =
        new ViralChallengeRecord();

    private bool ViralChallengeCompleted() =>
        viralChallengeRecord != null &&
        !string.IsNullOrEmpty(viralChallengeRecord.challengeType);
    private AudioClip viralPreviousBeatClip;
    private AudioClip viralPreviousVocalClip;
    private AudioSource viralTimingSfxSource;
    private AudioClip viralPerfectSfxClip;
    private AudioClip viralGoodSfxClip;
    private AudioClip viralBadSfxClip;
    private AudioClip viralMissSfxClip;
    private AudioClip viralTimingSubLayerClip;
    private AudioClip viralTimingBrightLayerClip;
    private AudioClip viralTimingWhooshLayerClip;
    private ViralTimingGrade viralLastTimingGrade = ViralTimingGrade.None;
    private bool viralPreviousBeatLoop;
    private bool viralPreviousVocalLoop;
    private float viralPreviousBeatVolume;
    private float viralPreviousVocalVolume;
    private Texture2D viralRoundedOuterMaskTexture;
    private Texture2D viralRoundedInnerMaskTexture;
    private Texture2D viralCircleMaskTexture;
    private Texture2D viralHitRingTexture;
    private Texture2D viralPlayButtonTexture;
    private Texture2D viralStopButtonTexture;
    private GUIStyle viralRoundedOuterStyle;
    private GUIStyle viralRoundedInnerStyle;

    private void OpenViralChallenge()
    {
        StopArchivedTaskPlayback();
        viralChallengeOpen = true;
        StopLobbyBgm();
        viralChallengePhase = ViralChallengePhase.Setup;
        viralGameplayState = ViralGameplayState.Preparing;
        ResetViralLiveGuide();
        ResetLiveMusicPreview();
        var latestRelease = LatestReleasedViralMusicFile();
        viralSelectedMusicFileId = latestRelease == null
            ? "" : latestRelease.id ?? "";
        viralSelectedSong = latestRelease == null
            ? LatestReleasedViralSong()
            : ViralSongSlotForPublishedSong(latestRelease);
        viralSongPickerScroll = Vector2.zero;
        for (var slot = 0; slot < viralSelectedActions.Length; slot++)
            viralSelectedActions[slot] = -1;
        viralLiveComments.Clear();
        phoneOpen = false;
        settingsOpen = false;
        cityMapOpen = false;
        MarkInternetChallengeContactRead();
        taskUnread = AnyPhoneMessageUnread();
        contactsUnread = taskUnread;
        status = ViralChallengeCompleted()
            ? SettingsText("正在准备下一场直播",
                "SETTING UP YOUR NEXT STREAM")
            : SettingsText("正在设计 Viral Challenge",
                "DESIGNING A VIRAL CHALLENGE");
        SaveCareerProgress();
    }

    private void ExitViralChallenge()
    {
        if (archivedTaskPlaybackTask >= 0) StopArchivedTaskPlayback();
        else if (viralChallengePhase == ViralChallengePhase.Live &&
                 !ViralLiveGuideActive())
            StopViralChallengeAudio();
        viralChallengeOpen = false;
        ResetViralLiveGuide();
        viralLiveComments.Clear();
        status = viralChallengePhase == ViralChallengePhase.Results
            ? SettingsText("Challenge 已发布 · 传播记录已保存",
                "CHALLENGE PUBLISHED · TREND RECORD SAVED")
            : SettingsText("已返回互联网录音室",
                "RETURNED TO THE INTERNET STUDIO");
        SaveCareerProgress();
    }

    private int LatestReleasedViralSong()
    {
        for (var task = Mathf.Min(completedTasks.Length, briefs.Length) - 1;
             task >= 0; task--)
        {
            if (!completedTasks[task]) continue;
            if (task <= 1 && ViralProducerFeatSongIsAvailable())
                return ViralProducerFeatSongId;
            return task;
        }
        if (ViralProducerFeatSongIsAvailable()) return ViralProducerFeatSongId;
        return -1;
    }

    private List<MusicFileData> ViralReleasedSongsNewestFirst()
    {
        EnsureFirstChapterMusicLibrary();
        var releaseOrder = modularRoomController == null ||
                           modularRoomController.CurrentState == null
            ? null
            : modularRoomController.CurrentState.releasedSongIds;
        return StudioReleasedSongsNewestFirst(firstChapterMusicLibrary,
            releaseOrder);
    }

    private MusicFileData LatestReleasedViralMusicFile()
    {
        var songs = ViralReleasedSongsNewestFirst();
        return songs.Count == 0 ? null : songs[0];
    }

    private int ViralSongSlotForPublishedSong(MusicFileData song)
    {
        if (song == null) return -1;
        if (PublishedSongUsesProducerFeatBeat(song))
            return ViralProducerFeatSongId;
        var task = ResolveMusicFileLyricTaskIndex(song);
        // TRACK 05 already owns the legacy instrumental/free-release fallback.
        // Keeping that balance slot lets every published FullMix participate
        // without inventing an array index that old saves cannot represent.
        return task >= 0 ? task : 4;
    }

    private bool ViralProducerFeatSongIsAvailable()
    {
#if UNITY_EDITOR
        return producerFeatStoryComplete || viralEditorDebugSongUnlocked;
#else
        return producerFeatStoryComplete;
#endif
    }

#if UNITY_EDITOR
    private void EnableViralChallengeEditorDebugSong()
    {
        viralEditorDebugSongUnlocked = true;
    }
#endif

    private void SelectViralAction(int action)
    {
        for (var slot = 0; slot < viralSelectedActions.Length; slot++)
        {
            if (viralSelectedActions[slot] != action) continue;
            for (var shift = slot; shift < viralSelectedActions.Length - 1;
                 shift++)
                viralSelectedActions[shift] = viralSelectedActions[shift + 1];
            viralSelectedActions[viralSelectedActions.Length - 1] = -1;
            RefreshViralSongPreviewReactions();
            return;
        }

        for (var slot = 0; slot < viralSelectedActions.Length; slot++)
        {
            if (viralSelectedActions[slot] >= 0) continue;
            viralSelectedActions[slot] = action;
            RefreshViralSongPreviewReactions();
            return;
        }
        viralSelectedActions[2] = action;
        RefreshViralSongPreviewReactions();
    }

    private void SelectViralSongAndPreview(int task)
    {
        var available = task == ViralProducerFeatSongId
            ? ViralProducerFeatSongIsAvailable()
            : task >= 0 && task < completedTasks.Length &&
              completedTasks[task];
        if (!available)
            return;
        viralSelectedMusicFileId = "";
        viralSelectedSong = task;
        if (archivedTaskPlaybackTask != task ||
            !string.IsNullOrEmpty(viralPreviewPlaybackMusicFileId))
            PlayViralSongPreview(task);
        RefreshViralSongPreviewReactions();
    }

    private void SelectViralSongAndPreview(MusicFileData song)
    {
        if (!StudioShelfIsReleasedSong(song)) return;
        var task = ViralSongSlotForPublishedSong(song);
        if (task < 0) return;
        var musicFileId = song.id ?? "";
        viralSelectedMusicFileId = musicFileId;
        viralSelectedSong = task;
        if (archivedTaskPlaybackTask != task ||
            !string.Equals(viralPreviewPlaybackMusicFileId, musicFileId,
                StringComparison.Ordinal))
            PlayViralSongPreview(task);
        RefreshViralSongPreviewReactions();
    }

    private void PlayViralSongPreview(int song)
    {
        StopArchivedTaskPlayback();
        var published = SelectedPublishedSongForViralChallenge(song);
        var publishedMix = published == null ? null : published.clip;
        var archivedBeat = publishedMix != null
            ? publishedMix : ViralSongBeatClip(song);
        var archivedVocal = publishedMix != null
            ? null : ViralSongVocalClip(song);
        if (archivedBeat == null && archivedVocal == null) return;

        archivePlaybackPreviousBeatClip = beatSource.clip;
        archivePlaybackPreviousVocalClip = vocalSource.clip;
        archivePlaybackPreviousBeatLoop = beatSource.loop;
        archivePlaybackPreviousVocalLoop = vocalSource.loop;
        beatSource.Stop();
        vocalSource.Stop();
        beatSource.enabled = true;
        beatSource.mute = false;
        beatSource.pitch = 1f;
        beatSource.spatialBlend = 0f;
        vocalSource.enabled = true;
        vocalSource.mute = false;
        vocalSource.pitch = 1f;
        vocalSource.spatialBlend = 0f;
        StopLobbyBgm();
        beatSource.clip = archivedBeat;
        beatSource.loop = false;
        beatSource.volume = publishedMix != null ? .92f : .55f;
        vocalSource.clip = archivedVocal;
        vocalSource.loop = false;
        vocalSource.volume = 1f;
        var offset = publishedMix != null ? 0f : ViralSongVocalOffset(song);
        var dspStart = AudioSettings.dspTime + .08d;
        if (archivedBeat != null)
        {
            beatSource.time = 0f;
            beatSource.PlayScheduled(dspStart);
        }
        if (archivedVocal != null)
        {
            vocalSource.time = Mathf.Clamp(offset < 0f ? -offset : 0f,
                0f, Mathf.Max(0f, archivedVocal.length - .001f));
            vocalSource.PlayScheduled(dspStart + Mathf.Max(0f, offset));
        }
        archivedTaskPlaybackTask = song;
        viralPreviewPlaybackMusicFileId = viralSelectedMusicFileId ?? "";
        archivedTaskPlaybackEndsAt = Time.unscaledTime +
            LiveMusicPreviewSeconds;
        MarkLiveMusicPreviewStarted(song);
        status = SettingsText($"正在试听《{ViralSongTitle(song)}》",
            $"PREVIEWING {ViralSongTitle(song)}");
    }

    private void RefreshViralSongPreviewReactions()
    {
        if (viralChallengePhase != ViralChallengePhase.Setup) return;
        PrepareLiveMusicPreview(viralSelectedSong);
    }

    private ViralActionResult ViralPreviewReactionForSong(int task)
    {
        var hasCoolMatch = false;
        for (var slot = 0; slot < viralSelectedActions.Length; slot++)
        {
            if (viralSelectedActions[slot] < 0) continue;
            var result = EvaluateViralAction(task, viralSelectedActions[slot],
                slot > 0 ? viralSelectedActions[slot - 1] : -1);
            if (result == ViralActionResult.Meme)
                return ViralActionResult.Meme;
            if (result == ViralActionResult.Cool) hasCoolMatch = true;
        }
        if (hasCoolMatch) return ViralActionResult.Cool;
        var mood = ViralSongMoodAt(task);
        if (mood.weird + mood.cute >= 4) return ViralActionResult.Meme;
        if (mood.cool + mood.aggressive >= 6)
            return ViralActionResult.Cool;
        return ViralActionResult.Flop;
    }

    private bool ViralChallengeReady()
    {
        return LiveMusicPreviewCanStart();
    }

    private void BeginViralChallengeLive()
    {
        if (!ViralChallengeReady() ||
            viralChallengePhase == ViralChallengePhase.Live) return;
        StopArchivedTaskPlayback();
        StopLobbyBgm();
        if (beatSource != null) beatSource.Stop();
        if (vocalSource != null) vocalSource.Stop();
        viralChallengePhase = ViralChallengePhase.Live;
        viralGameplayState = ViralGameplayState.Preparing;
        viralLiveActionIndex = -1;
        viralLiveStartedAt = Time.unscaledTime;
        viralAudioDspStartedAt = -1d;
        viralLiveNextActionAt = 0f;
        viralActionStartedAt = Time.unscaledTime;
        viralRhythmJudgementUntil = 0f;
        viralRhythmJudgement = "";
        viralLastTimingGrade = ViralTimingGrade.None;
        for (var slot = 0; slot < viralTimingGrades.Length; slot++)
            viralTimingGrades[slot] = -1;
        var previewProfile = EnsureCurrentLiveAudienceProfile();
        viralViewers = Mathf.Max(40, previewProfile.initialViewers +
            fans * 2 + internetTraffic / 80);
        viralStartingViewers = viralViewers;
        viralTargetViewers = viralViewers;
        viralPeakViewers = viralViewers;
        // Keep the readable baseline used by the timing tutorial. Preview
        // reactions shape who arrives and how they grow; only a live argument
        // or an already-breaking sound opens with extra heat.
        viralHype = Mathf.Clamp(36f +
            (previewProfile.specialEvent == SongPreviewEventType.ChatArgument
                ? 8f : previewProfile.specialEvent ==
                    SongPreviewEventType.SuddenViral ? 12f : 0f), 24f, 64f);
        viralTargetHype = viralHype;
        viralLastHypeChange = 0f;
        viralLastHypeChangeAt = -99f;
        viralLastHypeBand = ViralHypePolicy.Band(viralHype);
        viralHypeStateBannerUntil = 0f;
        viralHypeStateBanner = "";
        InitializeViralAudienceMood();
        viralCurrentCombo = "";
        viralMomentUntil = 0f;
        viralLiveComments.Clear();
        viralChatCandidates.Clear();
        viralChallengeNodes.Clear();
        viralSongDuration = ViralChallengeSongDuration();
        GenerateViralChallengeNodes();
        viralSongTime = 0f;
        viralLastRenderedSongTime = 0f;
        viralRenderedSongTimeValid = false;
        viralTimingPressFeedbackAt = -99f;
        viralFinishAt = 0f;
        viralActiveAction = -1;
        viralMomentInteractionState = ViralMomentInteractionState.Idle;
        viralMomentSelectedCard = -1;
        viralMomentPreferredCard = -1;
        viralMomentNegativeHypeCard = -1;
        for (var slot = 0; slot < viralPreviousMomentCardChoices.Length;
             slot++)
            viralPreviousMomentCardChoices[slot] = -1;
        RollViralMomentCards();
        viralActiveMomentNode = null;
        viralMomentResolveUntil = 0f;
        viralGiftRushUntil = 0f;
        viralGiftRushStartedAt = 0f;
        viralGiftRushExitStartedAt = 0f;
        viralGiftRushPausedSeconds = 0f;
        viralCardSelectionStartedAt = -1f;
        viralCardSelectionPausedSeconds = 0f;
        viralGiftRushNextCommentAt = 0f;
        viralGiftRushPending = false;
        viralGiftRushCount = 0;
        viralGiftRushIncome = 0;
        viralGiftRushFansGain = 0;
        EnsureViralGiftRushFx().ResetGiftRushFx();
        viralNextAutoPerformanceAt = Time.unscaledTime + 1.2f;
        viralLastUsedAction = -1;
        viralRepeatedActionCount = 0;
        for (var slot = 0; slot < viralSelectedActions.Length; slot++)
            viralSelectedActions[slot] = -1;
        viralPerfectCount = viralGoodCount = viralBadCount = viralMissCount = 0;
        viralLiveViralGain = viralLiveFansGain = viralLiveStreetGain = 0;
        viralLiveMoneyEarned = 0;
        viralRewardTrafficUnits = viralRewardFanUnits = 0f;
        viralRewardIncomeUnits = viralRewardStreetUnits = 0f;
        viralBestMomentValue = 0;
        viralLastMomentScore = 0;
        viralLastMomentAt = -99f;
        viralBestMoment = "";
        viralCurrentSection = "INTRO";
        viralStartingPopularity = ViralPopularityValue(0, 0, 0);
        viralCurrentPopularity = viralStartingPopularity;
        viralCommentSequence = 0;
        viralClueColorIndex = 0;
        viralSuccessStreak = 0;
        viralPeakHypeChain = 0;
        viralFailStreak = 0;
        viralLastAudienceMatch = 0f;
        viralLastEventQuality = 0f;
        viralLastCommentText = "";
        ResetViralHitFeedback();
        viralRhythmOneWaySeconds = ViralRhythmDurationFromSong();
        viralRhythmCycleStartedAt = Time.unscaledTime;
        if (viralLiveGuideSeen)
            StartViralLiveSession();
        else
            BeginViralLiveGuide();
    }

    private void InitializeViralAudienceMood()
    {
        Array.Clear(viralMomentTrendUseCounts, 0, viralMomentTrendUseCounts.Length);
        Array.Clear(viralAmbientTrendUseCounts, 0, viralAmbientTrendUseCounts.Length);
        viralLastMomentTrendCard = viralLastAmbientTrendCard = -1;
        viralPlannedMomentCard = -1;
        var songMood = ViralSongMoodAt(viralSelectedSong);
        viralAudienceMood = new ViralAudienceMood
        {
            funny = 34f + songMood.weird * 7f,
            skill = 34f + (songMood.cool + songMood.aggressive) * 5f,
            cute = 28f + songMood.cute * 9f,
            hype = 44f + songMood.aggressive * 4f,
            interaction = 42f
        };
        ApplyLiveMusicAudienceMood(ref viralAudienceMood);
        ClampViralAudienceMood();
        viralNextAudienceMoodDriftAt = Time.unscaledTime + 2.4f;
    }

    private void UpdateViralAudienceMood()
    {
        if (Time.unscaledTime < viralNextAudienceMoodDriftAt) return;
        viralNextAudienceMoodDriftAt = Time.unscaledTime +
            UnityEngine.Random.Range(2.4f, 3.8f);
        viralAudienceMood.funny = Mathf.MoveTowards(viralAudienceMood.funny,
            46f, UnityEngine.Random.Range(1f, 4f));
        viralAudienceMood.skill = Mathf.MoveTowards(viralAudienceMood.skill,
            46f, UnityEngine.Random.Range(1f, 4f));
        viralAudienceMood.cute = Mathf.MoveTowards(viralAudienceMood.cute,
            42f, UnityEngine.Random.Range(1f, 3f));
        viralAudienceMood.hype = Mathf.Lerp(viralAudienceMood.hype,
            Mathf.Clamp(viralHype, 18f, 94f), .22f);
        viralAudienceMood.interaction = Mathf.MoveTowards(
            viralAudienceMood.interaction, 48f,
            UnityEngine.Random.Range(1f, 3f));
        switch (ViralHypePolicy.Band(viralTargetHype))
        {
            case ViralHypeBand.Cold:
                viralTargetViewers = Mathf.Max(120, viralTargetViewers -
                    Mathf.RoundToInt(UnityEngine.Random.Range(70, 151) /
                        LiveMusicAudienceGrowthMultiplier()));
                break;
            case ViralHypeBand.Hot:
                viralTargetViewers += Mathf.RoundToInt(
                    UnityEngine.Random.Range(80, 221) *
                    LiveMusicAudienceGrowthMultiplier());
                break;
            case ViralHypeBand.Viral:
                viralTargetViewers += Mathf.RoundToInt(
                    UnityEngine.Random.Range(420, 901) *
                    LiveMusicAudienceGrowthMultiplier(true));
                viralAudienceMood.hype += 3f;
                break;
        }
        ClampViralAudienceMood();
    }

    private void ClampViralAudienceMood()
    {
        viralAudienceMood.funny = Mathf.Clamp(viralAudienceMood.funny, 0f, 100f);
        viralAudienceMood.skill = Mathf.Clamp(viralAudienceMood.skill, 0f, 100f);
        viralAudienceMood.cute = Mathf.Clamp(viralAudienceMood.cute, 0f, 100f);
        viralAudienceMood.hype = Mathf.Clamp(viralAudienceMood.hype, 0f, 100f);
        viralAudienceMood.interaction = Mathf.Clamp(
            viralAudienceMood.interaction, 0f, 100f);
    }

    private void ApplyViralHypeChange(float change, int momentScore)
    {
        if (viralMomentInteractionState == ViralMomentInteractionState.GiftRush ||
            viralMomentInteractionState == ViralMomentInteractionState.GiftRushEnd)
            return;
        // Base every result on the value the player can currently see. Using
        // the previous target let an old increase hide a new penalty: the
        // target went down internally while the rendered bar kept climbing.
        var visibleBefore = viralHype;
        var previousBand = ViralHypePolicy.Band(visibleBefore);
        viralLastHypeChange = change;
        viralLastHypeChangeAt = Time.unscaledTime;
        viralTargetHype = Mathf.Clamp(visibleBefore + change, 0f, 100f);
        viralHype = Mathf.MoveTowards(visibleBefore, viralTargetHype,
            Mathf.Max(2f, Mathf.Abs(change) * .35f));
        viralTargetViewers = Mathf.Max(120, viralTargetViewers +
            ViralHypePolicy.ViewerChange(change, momentScore));
        var nextBand = ViralHypePolicy.Band(viralTargetHype);
        if (nextBand != previousBand)
            EnterViralHypeBand(nextBand);
        viralLastHypeBand = nextBand;
        if (viralTargetHype >= 100f) viralGiftRushPending = true;
    }

    private void StartViralGiftRush()
    {
        if (viralMomentInteractionState == ViralMomentInteractionState.GiftRush)
            return;
        viralMomentInteractionState = ViralMomentInteractionState.GiftRush;
        viralGiftRushPending = false;
        viralHype = viralTargetHype = 100f;
        viralGiftRushStartedAt = Time.unscaledTime;
        viralGiftRushUntil = Time.unscaledTime + ViralGiftRushSeconds;
        viralGiftRushNextCommentAt = Time.unscaledTime + .72f;
        viralGiftRushCount++;

        var resolved = Mathf.Max(1, viralPerfectCount + viralGoodCount +
            viralBadCount + viralMissCount);
        var timingMultiplier = 1f + viralPerfectCount / (float)resolved * .35f;
        var chainMultiplier = viralPeakHypeChain >= 10 ? 1.30f :
            viralPeakHypeChain >= 5 ? 1.20f :
            viralPeakHypeChain >= 3 ? 1.10f : 1f;
        var giftCash = Mathf.RoundToInt(ViralGiftRushBaseCash *
            timingMultiplier * chainMultiplier);
        var giftFans = Mathf.RoundToInt(ViralGiftRushBaseFans *
            timingMultiplier);
        viralGiftRushIncome += giftCash;
        viralGiftRushFansGain += giftFans;
        EnsureViralGiftRushFx().StartGiftRushFx(giftCash,
            viralGiftRushCount);
        var giftReactionActions = new[] { 0, 3, 5 };
        viralActiveAction = giftReactionActions[UnityEngine.Random.Range(0,
            giftReactionActions.Length)];
        viralActionStartedAt = Time.unscaledTime;
        viralTargetViewers += 2200 + giftCash * 12;
        viralPeakViewers = Mathf.Max(viralPeakViewers, viralTargetViewers);
        viralHypeStateBanner = SettingsText("礼物爆发！", "GIFT RUSH!");
        viralHypeStateBannerUntil = viralGiftRushUntil;
        if (beatSource != null && beatSource.isPlaying) beatSource.Pause();
        if (vocalSource != null && vocalSource.isPlaying) vocalSource.Pause();
        SpawnViralGiftRushComment();
    }

    private void UpdateViralGiftRush()
    {
        viralHype = viralTargetHype = 100f;
        if (Time.unscaledTime >= viralGiftRushNextCommentAt)
        {
            SpawnViralGiftRushComment();
            viralGiftRushNextCommentAt = Time.unscaledTime +
                UnityEngine.Random.Range(.16f, .34f);
        }
        if (Time.unscaledTime >= viralGiftRushUntil) EndViralGiftRush();
    }

    private void SpawnViralGiftRushComment()
    {
        var pool = UsesEnglishContent()
            ? ViralGiftRushCommentsEn : ViralGiftRushCommentsZh;
        var text = pool[UnityEngine.Random.Range(0, pool.Length)];
        SpawnViralTaggedComment(ViralCommentTag.Viral, 0f, text,
            SettingsText("礼物爆发", "GIFT RUSH"), 1.8f,
            ViralChatMessageType.Reaction);
    }

    private void EndViralGiftRush()
    {
        if (viralMomentInteractionState != ViralMomentInteractionState.GiftRush)
            return;
        viralGiftRushPausedSeconds += Mathf.Max(0f,
            Time.unscaledTime - viralGiftRushStartedAt);
        if (beatSource != null) beatSource.UnPause();
        if (vocalSource != null) vocalSource.UnPause();
        viralGiftRushExitStartedAt = Time.unscaledTime;
        viralHype = 100f;
        viralTargetHype = ViralGiftRushResetHype;
        if (viralGiftRushFx != null) viralGiftRushFx.StopGiftRushFx();
        viralLastHypeChange = 0f;
        viralGiftRushPending = false;
        viralMomentSelectedCard = -1;
        viralMomentPreferredCard = -1;
        viralMomentNegativeHypeCard = -1;
        viralActiveMomentNode = null;
        viralMomentInteractionState = ViralMomentInteractionState.GiftRushEnd;
        viralMomentResolveUntil = Time.unscaledTime + .85f;
        viralHypeStateBanner = SettingsText(
            "礼物爆发结束 · 重新蓄势  100% → 60%",
            "GIFT RUSH ENDED · BUILD AGAIN  100% → 60%");
        viralHypeStateBannerUntil = viralMomentResolveUntil;
    }

    private GiftRushFxController EnsureViralGiftRushFx()
    {
        if (viralGiftRushFx == null)
            viralGiftRushFx = GetComponent<GiftRushFxController>();
        if (viralGiftRushFx == null)
            viralGiftRushFx = gameObject.AddComponent<GiftRushFxController>();
        return viralGiftRushFx;
    }

    private void EnterViralHypeBand(ViralHypeBand band)
    {
        string banner;
        ViralCommentTag tag;
        switch (band)
        {
            case ViralHypeBand.Cold:
                banner = SettingsText("直播间正在降温", "THE ROOM IS COOLING");
                tag = ViralCommentTag.Fail;
                break;
            case ViralHypeBand.Hot:
                banner = SettingsText("弹幕正在加速", "CHAT MOVING FAST");
                tag = ViralCommentTag.Hype;
                viralTargetViewers += 360;
                break;
            case ViralHypeBand.Viral:
                banner = SettingsText("整个互联网都在看", "THE INTERNET IS WATCHING");
                tag = ViralCommentTag.Viral;
                viralTargetViewers += 1800;
                viralMomentUntil = Mathf.Max(viralMomentUntil,
                    Time.unscaledTime + 2.4f);
                break;
            default:
                banner = SettingsText("直播间重新热起来了",
                    "THE ROOM IS WARMING UP");
                tag = ViralCommentTag.Good;
                break;
        }
        viralHypeStateBanner = banner;
        viralHypeStateBannerUntil = Time.unscaledTime + 2.2f;

        var pools = UsesEnglishContent()
            ? ViralHypeStateCommentsEn : ViralHypeStateCommentsZh;
        var pool = pools[(int)band];
        SpawnViralTaggedComment(tag, .16f,
            PickViralFreshComment(pool), banner, 1.18f);
        if (band == ViralHypeBand.Viral)
            SpawnViralTaggedComment(ViralCommentTag.Viral, .34f,
                PickViralFreshComment(pool), banner, 1.35f);
    }

    private void StartViralChallengeAudio()
    {
        // Starting the default selection does not pass through song preview.
        StopLobbyBgm();
        if (beatSource == null || vocalSource == null) return;
        viralPreviousBeatClip = beatSource.clip;
        viralPreviousVocalClip = vocalSource.clip;
        viralPreviousBeatLoop = beatSource.loop;
        viralPreviousVocalLoop = vocalSource.loop;
        viralPreviousBeatVolume = beatSource.volume;
        viralPreviousVocalVolume = vocalSource.volume;
        beatSource.Stop();
        vocalSource.Stop();
        beatSource.clip = ViralSongBeatClip(viralSelectedSong);
        vocalSource.clip = ViralSongVocalClip(viralSelectedSong);
        // The livestream always has at least one full minute of music. Short
        // stems loop independently until the challenge timer finishes.
        beatSource.loop = beatSource.clip != null &&
                          beatSource.clip.length + .05f < viralSongDuration;
        var offset = ViralSongVocalOffset(viralSelectedSong);
        var vocalFirstPassEnd = vocalSource.clip == null ? 0f :
            vocalSource.clip.length + Mathf.Max(0f, offset);
        vocalSource.loop = vocalSource.clip != null &&
                           vocalFirstPassEnd + .05f < viralSongDuration;
        beatSource.volume = .84f;
        vocalSource.volume = .92f;
        var dspStart = AudioSettings.dspTime + .06d;
        viralAudioDspStartedAt = dspStart;
        viralLiveStartedAt = Time.unscaledTime + .06f;
        if (beatSource.clip != null)
        {
            beatSource.time = 0f;
            beatSource.PlayScheduled(dspStart);
        }
        if (vocalSource.clip != null)
        {
            vocalSource.time = Mathf.Clamp(offset < 0f ? -offset : 0f,
                0f, Mathf.Max(0f, vocalSource.clip.length - .001f));
            vocalSource.PlayScheduled(dspStart + Mathf.Max(0f, offset));
        }
    }

    private void StopViralChallengeAudio()
    {
        if (beatSource == null || vocalSource == null) return;
        beatSource.Stop();
        vocalSource.Stop();
        beatSource.clip = viralPreviousBeatClip;
        vocalSource.clip = viralPreviousVocalClip;
        beatSource.loop = viralPreviousBeatLoop;
        vocalSource.loop = viralPreviousVocalLoop;
        beatSource.volume = viralPreviousBeatVolume;
        vocalSource.volume = viralPreviousVocalVolume;
        viralAudioDspStartedAt = -1d;
    }

    private void EnsureViralTimingFeedbackAudio()
    {
        if (viralTimingSfxSource == null)
        {
            viralTimingSfxSource = gameObject.AddComponent<AudioSource>();
        }
        viralTimingSfxSource.enabled = true;
        viralTimingSfxSource.playOnAwake = false;
        viralTimingSfxSource.loop = false;
        viralTimingSfxSource.mute = false;
        viralTimingSfxSource.volume = 1f;
        viralTimingSfxSource.spatialBlend = 0f;
        viralTimingSfxSource.priority = 0;
        viralTimingSfxSource.ignoreListenerPause = true;
        viralTimingSfxSource.bypassEffects = true;
        viralTimingSfxSource.bypassListenerEffects = true;
        viralTimingSfxSource.bypassReverbZones = true;

        // Use authored, already-audible WAV feedback instead of relying on the
        // quiet procedural fallback under a near-full-volume beat and vocal.
        viralPerfectSfxClip = Resources.Load<AudioClip>(
            "Audio/Viral/Splice/ESM_VCSFX_FX_foley_one_shot_impact_punch_crisp_attack_strike_hard_02") ??
            Resources.Load<AudioClip>(
            "Audio/Freestyle/Reactions/success_crowd_hit") ??
            viralPerfectSfxClip ?? BuildViralTimingSfxClip(
                ViralTimingGrade.Perfect);
        viralGoodSfxClip = Resources.Load<AudioClip>(
            "Audio/Viral/Splice/ESM_VCSFX_FX_foley_one_shot_impact_punch_crisp_attack_strike_hard_03") ??
            Resources.Load<AudioClip>(
            "Audio/Freestyle/Reactions/success_radio_spark") ??
            viralGoodSfxClip ?? BuildViralTimingSfxClip(
                ViralTimingGrade.Good);
        viralBadSfxClip = Resources.Load<AudioClip>(
            "Audio/Viral/Splice/FF_CRT_sfx_punch_knockout_low") ??
            Resources.Load<AudioClip>(
            "Audio/Freestyle/Reactions/fail_missed_word") ??
            viralBadSfxClip ?? BuildViralTimingSfxClip(
                ViralTimingGrade.Bad);
        viralMissSfxClip = Resources.Load<AudioClip>(
            "Audio/Viral/Splice/ESM_FG2_FX_combat_one_shot_hit_whoosh_punch_02") ??
            Resources.Load<AudioClip>(
            "Audio/Freestyle/Reactions/fail_vinyl_drop") ??
            viralMissSfxClip ?? BuildViralTimingSfxClip(
                ViralTimingGrade.Miss);
        viralTimingSubLayerClip = viralTimingSubLayerClip ??
            BuildViralFeedbackLayer("Viral timing sub", .22f, 74f,
                46f, .50f, false);
        viralTimingBrightLayerClip = viralTimingBrightLayerClip ??
            BuildViralFeedbackLayer("Viral timing bling", .17f, 1840f,
                2580f, .24f, false);
        viralTimingWhooshLayerClip = viralTimingWhooshLayerClip ??
            BuildViralFeedbackLayer("Viral timing whoosh", .28f, 820f,
                130f, .23f, true);
    }

    private static AudioClip BuildViralFeedbackLayer(string clipName,
        float duration, float startFrequency, float endFrequency,
        float amplitude, bool noisy)
    {
        const int sampleRate = 44100;
        var data = new float[Mathf.CeilToInt(sampleRate * duration)];
        uint noiseState = 2246822519u;
        var phase = 0f;
        for (var sample = 0; sample < data.Length; sample++)
        {
            var t = sample / (float)sampleRate;
            var progress = Mathf.Clamp01(t / duration);
            var frequency = Mathf.Lerp(startFrequency, endFrequency,
                Mathf.SmoothStep(0f, 1f, progress));
            phase += Mathf.PI * 2f * frequency / sampleRate;
            noiseState ^= noiseState << 13;
            noiseState ^= noiseState >> 17;
            noiseState ^= noiseState << 5;
            var noise = noiseState / (float)uint.MaxValue * 2f - 1f;
            var body = Mathf.Sin(phase);
            if (noisy) body = body * .32f + noise * .68f;
            var attack = Mathf.Clamp01(t / .008f);
            var envelope = attack * Mathf.Pow(1f - progress,
                noisy ? 1.4f : 2.2f);
            data[sample] = Mathf.Clamp(body * envelope * amplitude,
                -.9f, .9f);
        }
        var clip = AudioClip.Create(clipName, data.Length, 1, sampleRate,
            false);
        clip.SetData(data, 0);
        return clip;
    }

    private static AudioClip BuildViralTimingSfxClip(ViralTimingGrade grade)
    {
        const int sampleRate = 44100;
        var duration = grade == ViralTimingGrade.Perfect ? .38f :
            grade == ViralTimingGrade.Good ? .29f :
            grade == ViralTimingGrade.Bad ? .34f : .42f;
        var data = new float[Mathf.CeilToInt(sampleRate * duration)];
        uint noiseState = (uint)(grade + 1) * 747796405u + 2891336453u;
        for (var sample = 0; sample < data.Length; sample++)
        {
            var t = sample / (float)sampleRate;
            noiseState ^= noiseState << 13;
            noiseState ^= noiseState >> 17;
            noiseState ^= noiseState << 5;
            var noise = (noiseState / (float)uint.MaxValue) * 2f - 1f;
            float value;
            switch (grade)
            {
                case ViralTimingGrade.Perfect:
                {
                    var click = t < .022f
                        ? noise * Mathf.Exp(-t * 145f) * .34f : 0f;
                    var impactFrequency = Mathf.Lerp(118f, 58f,
                        Mathf.Clamp01(t / .20f));
                    var impact = Mathf.Sin(Mathf.PI * 2f *
                        impactFrequency * t) * Mathf.Exp(-t * 15f) * .48f;
                    var sparkleTime = Mathf.Max(0f, t - .045f);
                    var sparkle = t >= .045f
                        ? (Mathf.Sin(Mathf.PI * 2f * 1760f * sparkleTime) +
                           Mathf.Sin(Mathf.PI * 2f * 2480f * sparkleTime) *
                           .54f) * Mathf.Exp(-sparkleTime * 9.5f) * .18f
                        : 0f;
                    value = click + impact + sparkle;
                    break;
                }
                case ViralTimingGrade.Good:
                {
                    var click = t < .016f
                        ? noise * Mathf.Exp(-t * 180f) * .20f : 0f;
                    var ping = Mathf.Sin(Mathf.PI * 2f * 920f * t) *
                               Mathf.Exp(-t * 16f) * .32f;
                    var body = Mathf.Sin(Mathf.PI * 2f * 230f * t) *
                               Mathf.Exp(-t * 18f) * .17f;
                    value = click + ping + body;
                    break;
                }
                case ViralTimingGrade.Bad:
                {
                    var thud = Mathf.Sin(Mathf.PI * 2f *
                        Mathf.Lerp(94f, 66f, t / duration) * t) *
                        Mathf.Exp(-t * 12f) * .38f;
                    var rattle = noise * Mathf.Exp(-t * 21f) * .13f;
                    var detune = Mathf.Sin(Mathf.PI * 2f * 181f * t) *
                                 Mathf.Exp(-t * 15f) * .12f;
                    value = thud + rattle + detune;
                    break;
                }
                default:
                {
                    var frequency = Mathf.Lerp(510f, 118f,
                        Mathf.Clamp01(t / duration));
                    var gate = Mathf.FloorToInt(t * 70f) % 3 == 0
                        ? .30f : 1f;
                    var drop = Mathf.Sin(Mathf.PI * 2f * frequency * t) *
                               Mathf.Exp(-t * 5.5f) * .34f * gate;
                    var glitch = noise * Mathf.Exp(-t * 10f) * .10f * gate;
                    value = drop + glitch;
                    break;
                }
            }
            var fade = Mathf.Clamp01((duration - t) / .025f);
            data[sample] = Mathf.Clamp(value * fade, -.92f, .92f);
        }
        var clip = AudioClip.Create("Viral " + grade + " hit feedback",
            data.Length, 1, sampleRate, false);
        clip.SetData(data, 0);
        return clip;
    }

    private void PlayViralTimingFeedback(ViralTimingGrade grade)
    {
        EnsureViralTimingFeedbackAudio();
        if (viralTimingSfxSource == null) return;
        AudioClip clip;
        float volume;
        switch (grade)
        {
            case ViralTimingGrade.Perfect:
                clip = viralPerfectSfxClip;
                volume = 1f;
                viralTimingSfxSource.pitch = 1f;
                break;
            case ViralTimingGrade.Good:
                clip = viralGoodSfxClip;
                volume = .96f;
                viralTimingSfxSource.pitch = 1f;
                break;
            case ViralTimingGrade.Bad:
                clip = viralBadSfxClip;
                volume = .92f;
                viralTimingSfxSource.pitch = 1f;
                break;
            default:
                clip = viralMissSfxClip;
                volume = 1f;
                viralTimingSfxSource.pitch = 1f;
                break;
        }
        if (clip == null) return;
        viralTimingSfxSource.Stop();
        viralTimingSfxSource.PlayOneShot(clip, volume);
        if (grade == ViralTimingGrade.Perfect)
        {
            viralTimingSfxSource.PlayOneShot(viralTimingSubLayerClip, .76f);
            viralTimingSfxSource.PlayOneShot(viralTimingBrightLayerClip, .58f);
        }
        else if (grade == ViralTimingGrade.Good)
            viralTimingSfxSource.PlayOneShot(viralTimingBrightLayerClip, .26f);
        else if (grade == ViralTimingGrade.Bad)
            viralTimingSfxSource.PlayOneShot(viralTimingSubLayerClip, .32f);
        else
            viralTimingSfxSource.PlayOneShot(viralTimingWhooshLayerClip, .62f);
    }

    private void DisposeViralFeedbackAudio()
    {
        if (viralTimingSubLayerClip != null)
            Destroy(viralTimingSubLayerClip);
        if (viralTimingBrightLayerClip != null)
            Destroy(viralTimingBrightLayerClip);
        if (viralTimingWhooshLayerClip != null)
            Destroy(viralTimingWhooshLayerClip);
        viralTimingSubLayerClip = null;
        viralTimingBrightLayerClip = null;
        viralTimingWhooshLayerClip = null;
    }

    private Color ViralTimingFeedbackColor(ViralTimingGrade grade)
    {
        switch (grade)
        {
            case ViralTimingGrade.Perfect: return new Color(1f, .08f, .20f);
            case ViralTimingGrade.Good: return acid;
            case ViralTimingGrade.Bad: return warning;
            case ViralTimingGrade.Miss: return new Color(.62f, .55f, .68f);
            default: return beatRose;
        }
    }

    private void ResetViralHitFeedback()
    {
        viralHitFeedbackActive = false;
        viralHitFeedbackGrade = ViralTimingGrade.None;
        for (var i = 0; i < viralHitParticlePool.Length; i++)
            viralHitParticlePool[i].active = false;
        for (var i = 0; i < viralFloatingFeedbackPool.Length; i++)
            viralFloatingFeedbackPool[i].active = false;
    }

    private void TriggerViralHitFeedback(ViralChallengeNode node, int action,
        ViralTimingGrade grade, float timingDelta, int viralDelta,
        int fanDelta, int streetDelta, int moneyDelta)
    {
        viralHitFeedbackActive = true;
        viralHitFeedbackStartedAt = Time.unscaledTime;
        viralHitFeedbackGrade = grade;
        viralHitFeedbackNodeType = node == null
            ? ViralNodeType.Normal : node.type;
        viralHitFeedbackStrength = node == null ? .35f : node.strength;
        viralHitFeedbackTimingDelta = timingDelta;

        var particleCount = grade == ViralTimingGrade.Perfect ? 10 :
            grade == ViralTimingGrade.Good ? 6 :
            grade == ViralTimingGrade.Bad ? 3 : 5;
        var intensity = ViralHitNodeIntensity();
        var color = ViralTimingFeedbackColor(grade);
        for (var i = 0; i < viralHitParticlePool.Length; i++)
        {
            if (i >= particleCount)
            {
                viralHitParticlePool[i].active = false;
                continue;
            }
            var angle = (i / (float)particleCount) * Mathf.PI * 2f +
                        viralHitFeedbackStrength * .61f;
            viralHitParticlePool[i] = new ViralHitParticleState
            {
                active = true,
                bornAt = viralHitFeedbackStartedAt,
                duration = grade == ViralTimingGrade.Perfect ? .32f : .24f,
                direction = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)),
                distance = Mathf.Lerp(21f, 43f,
                    (i % 4) / 3f) * intensity,
                size = 2f + i % 3,
                color = color
            };
        }

        for (var i = 0; i < viralFloatingFeedbackPool.Length; i++)
            viralFloatingFeedbackPool[i].active = false;
        if (viralDelta != 0)
            viralFloatingFeedbackPool[0] = new ViralFloatingFeedbackState
            {
                active = true,
                bornAt = viralHitFeedbackStartedAt + .025f,
                duration = .62f,
                lane = 0,
                text = viralDelta >= 500
                    ? SettingsText("🔥 这个瞬间出圈了",
                        "🔥 THIS MOMENT WENT VIRAL")
                    : SettingsText("切片开始扩散", "THE CLIP IS SPREADING"),
                color = beatRose
            };
        if (fanDelta != 0)
            viralFloatingFeedbackPool[1] = new ViralFloatingFeedbackState
            {
                active = true,
                bornAt = viralHitFeedbackStartedAt + .065f,
                duration = .58f,
                lane = 1,
                text = SettingsText("❤️ 观众开始关注了",
                    "❤️ THE CHAT IS FOLLOWING"),
                color = beatIce
            };
        if (moneyDelta != 0)
            viralFloatingFeedbackPool[2] = new ViralFloatingFeedbackState
            {
                active = true,
                bornAt = viralHitFeedbackStartedAt + .105f,
                duration = .58f,
                lane = 2,
                text = SettingsText("💰 切片开始产生收益",
                    "💰 THE CLIPS ARE EARNING"),
                color = new Color(1f, .76f, .18f)
            };
        if (streetDelta != 0)
            viralFloatingFeedbackPool[3] = new ViralFloatingFeedbackState
            {
                active = true,
                bornAt = viralHitFeedbackStartedAt + .145f,
                duration = .58f,
                lane = 3,
                text = streetDelta >= 0
                    ? SettingsText("⭐ 圈内认可这个表现",
                        "⭐ THE SCENE RESPECTS THAT")
                    : SettingsText("圈内并不买账",
                        "THE STREETS ARE NOT IMPRESSED"),
                color = streetDelta >= 0 ? acid : warning
            };
    }

    private float ViralHitNodeIntensity()
    {
        switch (viralHitFeedbackNodeType)
        {
            case ViralNodeType.Viral: return 1.65f;
            case ViralNodeType.Strong: return 1.34f;
            case ViralNodeType.Style: return 1.14f;
            default: return 1f;
        }
    }

    private float ViralHitFeedbackAge()
    {
        return viralHitFeedbackActive
            ? Time.unscaledTime - viralHitFeedbackStartedAt : 99f;
    }

    private Vector2 ViralTimelineImpactOffset()
    {
        var age = ViralHitFeedbackAge();
        if (viralHitFeedbackGrade != ViralTimingGrade.Perfect || age < 0f ||
            age > .10f) return Vector2.zero;
        var fade = 1f - age / .10f;
        var strength = ViralHitNodeIntensity() * 1.65f * fade;
        return new Vector2(Mathf.Sin(age * 173f) * strength,
            Mathf.Sin(age * 231f + .8f) * strength * .45f);
    }

    private void ApplyViralHitPose(ref Rect player, ref Rect influencer)
    {
        var age = ViralHitFeedbackAge();
        if (age < 0f || age > .42f) return;
        var gradeScale = viralHitFeedbackGrade == ViralTimingGrade.Perfect
            ? 1f : viralHitFeedbackGrade == ViralTimingGrade.Good ? .58f :
                viralHitFeedbackGrade == ViralTimingGrade.Bad ? .28f : .18f;
        if (viralHitFeedbackGrade == ViralTimingGrade.Miss)
        {
            player.x += Mathf.Sin(age * 91f) * (1f - age / .42f) * 3f;
            return;
        }
        var compression = age < .05f
            ? age / .05f : Mathf.Clamp01(1f - (age - .05f) / .22f);
        var rebound = age <= .05f ? 0f :
            Mathf.Sin(Mathf.Clamp01((age - .05f) / .24f) * Mathf.PI) *
            gradeScale;
        var scaleX = 1f + compression * .09f * gradeScale - rebound * .035f;
        var scaleY = 1f - compression * .16f * gradeScale + rebound * .10f;
        ScaleViralRectFromBottom(ref player, scaleX, scaleY,
            -rebound * 9f * ViralHitNodeIntensity());
        if (viralHitFeedbackNodeType == ViralNodeType.Viral)
            ScaleViralRectFromBottom(ref influencer,
                1f + rebound * .025f, 1f + rebound * .055f,
                -rebound * 5f);
    }

    private static void ScaleViralRectFromBottom(ref Rect rect,
        float scaleX, float scaleY, float lift)
    {
        var centerX = rect.center.x;
        var bottom = rect.yMax;
        rect.width *= scaleX;
        rect.height *= scaleY;
        rect.x = centerX - rect.width * .5f;
        rect.y = bottom - rect.height + lift;
    }

    private void UpdateViralChallenge()
    {
        if (!viralChallengeOpen) return;
        if (viralChallengePhase == ViralChallengePhase.Setup)
        {
            UpdateLiveMusicPreviewCompletion();
            UpdateArchivedTaskPlayback();
        }
        if (ViralLiveGuideActive())
        {
            // Keep the example chat readable for as long as the player needs.
            // No clock, audience drift, scoring or automatic misses yet.
            foreach (var comment in viralLiveComments)
                comment.bornAt = Time.unscaledTime - .5f;
            return;
        }

        for (var i = viralLiveComments.Count - 1; i >= 0; i--)
        {
            var item = viralLiveComments[i];
            if (Time.unscaledTime - item.bornAt > 8f &&
                !(ViralMomentHintsPinned() && IsViralMomentHint(item)))
                viralLiveComments.RemoveAt(i);
        }

        if (viralChallengePhase != ViralChallengePhase.Live) return;

        viralViewers = (int)Mathf.MoveTowards(viralViewers,
            viralTargetViewers, Time.unscaledDeltaTime *
            Mathf.Max(90f, Mathf.Abs(viralTargetViewers - viralViewers) * .82f));
        viralHype = Mathf.MoveTowards(viralHype, viralTargetHype,
            Time.unscaledDeltaTime * 14f);
        viralPeakViewers = Mathf.Max(viralPeakViewers, viralViewers);
        if (viralMomentInteractionState == ViralMomentInteractionState.GiftRush)
        {
            UpdateViralRealtimeGameplay();
            return;
        }
        UpdateViralAudienceMood();
        if (!ViralMomentHintsPinned() &&
            Time.unscaledTime >= viralNextOrganicCommentAt)
        {
            SpawnViralOrganicComment();
            var heat = Mathf.SmoothStep(0f, 1f,
                Mathf.Clamp01(viralHype / 88f));
            var liveProgress = viralSongDuration <= 0f ? 0f :
                Mathf.Clamp01(viralSongTime / viralSongDuration);
            var pace = Mathf.SmoothStep(0f, 1f, liveProgress);
            var interval = Mathf.Lerp(1.95f, .34f, pace) *
                           Mathf.Lerp(1f, .72f, heat);
            interval *= ViralHypePolicy.ChatIntervalMultiplier(viralHype);
            interval /= Mathf.Lerp(1f, 1.65f,
                Mathf.InverseLerp(1f, 10f, viralSuccessStreak));
            if (ViralPreMomentChatActive())
                interval = Mathf.Min(interval, .72f);
            if (Time.unscaledTime < viralMomentUntil)
                interval = Mathf.Min(interval, .18f);
            interval = Mathf.Clamp(interval, .16f, 2f);
            viralNextOrganicCommentAt = Time.unscaledTime + interval;
        }
        UpdateViralRealtimeGameplay();
    }

    private bool ViralMomentHintsPinned()
    {
        return viralMomentInteractionState ==
                   ViralMomentInteractionState.AudienceHint ||
               viralMomentInteractionState ==
                   ViralMomentInteractionState.CardSelect;
    }

    private static bool IsViralMomentHint(ViralLiveComment comment)
    {
        return comment != null &&
               (comment.chatType == ViralChatMessageType.Request ||
                comment.chatType == ViralChatMessageType.Expectation ||
                comment.chatType == ViralChatMessageType.Prediction);
    }

    private void UpdateViralRealtimeGameplay()
    {
        if (viralGameplayState == ViralGameplayState.Finishing)
        {
            if (Time.unscaledTime >= viralFinishAt) FinishViralChallenge();
            return;
        }
        if (viralGameplayState != ViralGameplayState.Playing) return;

        viralSongTime = CurrentViralSongTime();
        viralCurrentSection = ViralSectionAt(viralSongTime);
        UpdateViralMomentInteraction();

        if (viralSongTime >= viralSongDuration)
        {
            viralGameplayState = ViralGameplayState.Finishing;
            viralFinishAt = Time.unscaledTime +
                            viralTimingSettings.finishDelay;
            SpawnViralTaggedComment(ViralCommentTag.Normal, .05f);
        }
    }

    private void UpdateViralMomentInteraction()
    {
        if (viralMomentInteractionState == ViralMomentInteractionState.GiftRush)
        {
            UpdateViralGiftRush();
            return;
        }
        if (viralMomentInteractionState == ViralMomentInteractionState.GiftRushEnd)
        {
            var exitProgress = Mathf.Clamp01((Time.unscaledTime -
                viralGiftRushExitStartedAt) / .70f);
            viralHype = Mathf.Lerp(100f, ViralGiftRushResetHype,
                Mathf.SmoothStep(0f, 1f, exitProgress));
            viralTargetHype = ViralGiftRushResetHype;
            if (Time.unscaledTime >= viralMomentResolveUntil)
            {
                viralHype = viralTargetHype = ViralGiftRushResetHype;
                viralMomentInteractionState = ViralMomentInteractionState.Idle;
            }
            return;
        }
        if (viralMomentInteractionState == ViralMomentInteractionState.Idle)
        {
            var nextMoment = NextUnresolvedViralMoment();
            if (nextMoment != null && viralSongTime >=
                nextMoment.time - ViralAudienceHintLeadSeconds &&
                viralActiveMomentNode != nextMoment)
            {
                viralActiveMomentNode = nextMoment;
                PrepareViralMomentChatTrend(nextMoment);
                RollViralMomentCards();
                SpawnViralPreferredCardClue(ViralChatMessageType.Request, 0f);
                SpawnViralPreferredCardClue(ViralChatMessageType.Expectation, .45f);
                SpawnViralPreferredCardClue(ViralChatMessageType.Request, .90f);
                viralNextOrganicCommentAt = Mathf.Min(
                    viralNextOrganicCommentAt, Time.unscaledTime + .38f);
                viralMomentInteractionState =
                    ViralMomentInteractionState.AudienceHint;
            }
            if (Time.unscaledTime >= viralNextAutoPerformanceAt)
            {
                var action = UnityEngine.Random.Range(0, 6);
                if (action == viralActiveAction) action = (action + 1) % 6;
                viralActiveAction = action;
                viralActionStartedAt = Time.unscaledTime;
                viralNextAutoPerformanceAt = Time.unscaledTime +
                    UnityEngine.Random.Range(2.1f, 3.8f);
            }
            return;
        }

        if (viralMomentInteractionState == ViralMomentInteractionState.AudienceHint)
        {
            if (viralActiveMomentNode != null && viralSongTime >=
                viralActiveMomentNode.time - ViralMomentCardLeadSeconds)
            {
                viralMomentSelectedCard = -1;
                viralMomentInteractionState =
                    ViralMomentInteractionState.CardSelect;
                BeginViralCardSelectionPause();
            }
            return;
        }

        if (viralMomentInteractionState == ViralMomentInteractionState.CardSelect)
        {
            if (Input.GetKeyDown(KeyCode.Alpha1))
                SelectViralResponseCard(viralMomentCardChoices[0]);
            else if (Input.GetKeyDown(KeyCode.Alpha2))
                SelectViralResponseCard(viralMomentCardChoices[1]);
            else if (Input.GetKeyDown(KeyCode.Alpha3))
                SelectViralResponseCard(viralMomentCardChoices[2]);
            if (viralMomentInteractionState ==
                    ViralMomentInteractionState.CardSelect &&
                ViralCardSelectionSecondsRemaining() <= 0f)
                SelectViralResponseCard(viralMomentCardChoices[0]);
            if (viralActiveMomentNode != null &&
                viralSongTime > viralActiveMomentNode.time +
                viralTimingSettings.badWindow)
                MissActiveViralMoment();
            return;
        }

        if (viralMomentInteractionState == ViralMomentInteractionState.CardLocked)
        {
            if (viralActiveMomentNode != null && viralSongTime >=
                viralActiveMomentNode.time - ViralTimingFocusLeadSeconds)
                viralMomentInteractionState = ViralMomentInteractionState.Timing;
            if (viralActiveMomentNode != null &&
                viralSongTime > viralActiveMomentNode.time +
                    viralTimingSettings.badWindow)
                MissActiveViralMoment();
            return;
        }

        if (viralMomentInteractionState == ViralMomentInteractionState.Timing)
        {
            if (Input.GetKeyDown(KeyCode.Space) ||
                Input.GetKeyDown(KeyCode.Return))
                TryResolveViralMomentTiming();
            if (viralActiveMomentNode != null &&
                viralSongTime > viralActiveMomentNode.time +
                viralTimingSettings.badWindow)
                MissActiveViralMoment();
            return;
        }

        if (viralMomentInteractionState == ViralMomentInteractionState.Reaction &&
            Time.unscaledTime >= viralMomentResolveUntil)
        {
            if (viralGiftRushPending)
            {
                StartViralGiftRush();
                return;
            }
            viralMomentInteractionState = ViralMomentInteractionState.Idle;
            viralMomentSelectedCard = -1;
            viralMomentPreferredCard = -1;
            viralMomentNegativeHypeCard = -1;
            viralActiveMomentNode = null;
            viralNextAutoPerformanceAt = Time.unscaledTime + 1.1f;
        }
    }

    private float CurrentViralSongTime()
    {
        if (ViralLiveGuideActive()) return 0f;
        var elapsed = viralAudioDspStartedAt >= 0d
            ? (float)(AudioSettings.dspTime - viralAudioDspStartedAt)
            : Time.unscaledTime - viralLiveStartedAt;
        var activeGiftPause = viralMomentInteractionState ==
                              ViralMomentInteractionState.GiftRush
            ? Mathf.Max(0f, Time.unscaledTime - viralGiftRushStartedAt) : 0f;
        var activeCardPause = viralMomentInteractionState ==
                              ViralMomentInteractionState.CardSelect &&
                              viralCardSelectionStartedAt >= 0f
            ? Mathf.Max(0f, Time.unscaledTime - viralCardSelectionStartedAt)
            : 0f;
        return Mathf.Clamp(elapsed - viralGiftRushPausedSeconds -
            viralCardSelectionPausedSeconds - activeGiftPause -
            activeCardPause, 0f, viralSongDuration);
    }

    private ViralChallengeNode NextUnresolvedViralMoment()
    {
        for (var i = 0; i < viralChallengeNodes.Count; i++)
            if (!viralChallengeNodes[i].triggered)
                return viralChallengeNodes[i];
        return null;
    }

    private void RollViralMomentCards()
    {
        viralPreMomentClueStreak = 0;
        viralPreMomentAmbientStreak = 0;
        viralMomentRareClueUsed = false;
        var trend = ViralTrendTargetId(viralMomentTrendPrimary);
        // The real Moment already chose its exact move before clues appear.
        // Guide-only deals do not consume the live rotation.
        viralMomentPreferredCard = viralPlannedMomentCard >= 0
            ? viralPlannedMomentCard
            : PickViralResponseCard(trend, ViralResponseRelation.Strong, -1, -1);
        viralPlannedMomentCard = -1;
        viralMomentNegativeHypeCard = PickViralResponseCard(trend,
            ViralResponseRelation.Opposed, viralMomentPreferredCard, -1);
        var neutralCard = PickViralResponseCard(trend,
            ViralResponseRelation.Neutral, viralMomentPreferredCard,
            viralMomentNegativeHypeCard);
        viralMomentCardChoices[0] = viralMomentPreferredCard;
        viralMomentCardChoices[1] = neutralCard;
        viralMomentCardChoices[2] = viralMomentNegativeHypeCard;
        for (var slot = viralMomentCardChoices.Length - 1; slot > 0; slot--)
        {
            var swap = UnityEngine.Random.Range(0, slot + 1);
            var held = viralMomentCardChoices[slot];
            viralMomentCardChoices[slot] = viralMomentCardChoices[swap];
            viralMomentCardChoices[swap] = held;
        }
        for (var slot = 0; slot < viralMomentCardChoices.Length; slot++)
            viralPreviousMomentCardChoices[slot] =
                viralMomentCardChoices[slot];
    }

    private int PickViralResponseCard(string trend,
        ViralResponseRelation relation, int excludedA, int excludedB)
    {
        var unseen = new int[ViralResponseCards.Length];
        var unseenCount = 0;
        var all = new int[ViralResponseCards.Length];
        var allCount = 0;
        for (var card = 0; card < ViralResponseCards.Length; card++)
        {
            if (card == excludedA || card == excludedB ||
                ViralResponseDealPolicy.RelationFor(trend,
                    ViralResponseCards[card].id) != relation) continue;
            all[allCount++] = card;
            var seen = false;
            for (var previous = 0;
                 previous < viralPreviousMomentCardChoices.Length; previous++)
                if (viralPreviousMomentCardChoices[previous] == card)
                {
                    seen = true;
                    break;
                }
            if (!seen) unseen[unseenCount++] = card;
        }
        if (unseenCount > 0)
            return unseen[UnityEngine.Random.Range(0, unseenCount)];
        if (allCount > 0)
            return all[UnityEngine.Random.Range(0, allCount)];
        for (var card = 0; card < ViralResponseCards.Length; card++)
            if (card != excludedA && card != excludedB) return card;
        return 0;
    }

    private void SelectViralResponseCard(int card)
    {
        if (ViralLiveGuideActive()) return;
        if (viralMomentInteractionState !=
                ViralMomentInteractionState.CardSelect ||
            viralActiveMomentNode == null || card < 0 ||
            card >= ViralResponseCards.Length) return;
        EndViralCardSelectionPause();
        viralMomentSelectedCard = card;
        viralMomentInteractionState =
            ViralMomentInteractionState.CardLocked;

        viralRhythmJudgement = SettingsText(
            "动作已锁定 · 准备卡点",
            "RESPONSE LOCKED · GET READY");
        viralRhythmJudgementUntil = Time.unscaledTime + 2f;
    }

    private void BeginViralCardSelectionPause()
    {
        if (!Mathf.Approximately(viralCardSelectionStartedAt, -1f)) return;
        viralCardSelectionStartedAt = Time.unscaledTime;
        if (beatSource != null && beatSource.isPlaying) beatSource.Pause();
        if (vocalSource != null && vocalSource.isPlaying) vocalSource.Pause();
    }

    private float ViralCardSelectionSecondsRemaining()
    {
        if (Mathf.Approximately(viralCardSelectionStartedAt, -1f)) return 0f;
        return Mathf.Max(0f, ViralCardSelectionSeconds -
            (Time.unscaledTime - viralCardSelectionStartedAt));
    }

    private void EndViralCardSelectionPause()
    {
        if (Mathf.Approximately(viralCardSelectionStartedAt, -1f)) return;
        viralCardSelectionPausedSeconds += Mathf.Max(0f,
            Time.unscaledTime - viralCardSelectionStartedAt);
        viralCardSelectionStartedAt = -1f;
        if (beatSource != null) beatSource.UnPause();
        if (vocalSource != null) vocalSource.UnPause();
    }

    private void TryResolveViralMomentTiming()
    {
        if (ViralLiveGuideActive()) return;
        if (viralMomentInteractionState != ViralMomentInteractionState.Timing ||
            viralActiveMomentNode == null) return;

        // Acknowledge every accepted press immediately, including an early
        // press that deliberately leaves the selected response armed.
        viralTimingPressFeedbackAt = Time.unscaledTime;

        // Mouse timing is resolved from OnGUI, which can run after Update.
        // Sample the clock again at the actual press instead of judging with
        // the song time cached on the previous frame.
        // Judge the frame the player actually saw. The realtime DSP clock can
        // already be one or more presentation frames ahead of the image on
        // screen, which makes a visually centered click feel inexplicably late.
        var inputSongTime = viralRenderedSongTimeValid
            ? viralLastRenderedSongTime
            : CurrentViralSongTime();
        var delta = inputSongTime - viralActiveMomentNode.time;
        var decision = ViralMomentTimingPolicy.Evaluate(delta,
            viralTimingSettings.perfectWindow,
            viralTimingSettings.goodWindow,
            viralTimingSettings.badWindow);
        if (decision == ViralMomentTimingDecision.TooEarly)
        {
            // The rail contains ordinary beat peaks before the authored
            // Moment. Hitting one of them is a valid musical click, so keep the
            // selected response armed instead of consuming it as a miss.
            viralRhythmJudgement = SettingsText(
                "还没到 MOMENT · 继续等节点",
                "MOMENT NOT HERE YET · KEEP IT ARMED");
            viralRhythmJudgementUntil = Time.unscaledTime + .55f;
            // A restrained fail cue acknowledges the press immediately while
            // leaving the response armed for the real Moment.
            EnsureViralTimingFeedbackAudio();
            if (viralTimingSfxSource != null && viralBadSfxClip != null)
            {
                viralTimingSfxSource.Stop();
                viralTimingSfxSource.pitch = 1f;
                viralTimingSfxSource.PlayOneShot(viralBadSfxClip, .42f);
            }
            return;
        }
        var grade = decision == ViralMomentTimingDecision.Perfect
            ? ViralTimingGrade.Perfect
            : decision == ViralMomentTimingDecision.Good
                ? ViralTimingGrade.Good
                : decision == ViralMomentTimingDecision.Bad
                    ? ViralTimingGrade.Bad : ViralTimingGrade.Miss;
        if (viralMomentSelectedCard < 0 ||
            viralMomentSelectedCard >= ViralResponseCards.Length) return;
        var action = ViralResponseCards[viralMomentSelectedCard].animationAction;
        viralActiveAction = action;
        viralActionStartedAt = Time.unscaledTime;
        if (viralLastUsedAction == action) viralRepeatedActionCount++;
        else viralRepeatedActionCount = 1;
        viralLastUsedAction = action;
        viralSelectedActions[0] = viralSelectedActions[1];
        viralSelectedActions[1] = viralSelectedActions[2];
        viralSelectedActions[2] = action;
        ResolveViralNode(viralActiveMomentNode, action, grade, delta);
        viralMomentInteractionState = ViralMomentInteractionState.Reaction;
        viralMomentResolveUntil = Time.unscaledTime + .86f;
    }

    private void MissActiveViralMoment()
    {
        if (viralActiveMomentNode != null &&
            !viralActiveMomentNode.triggered)
        {
            var action = viralMomentSelectedCard >= 0 &&
                         viralMomentSelectedCard < ViralResponseCards.Length
                ? ViralResponseCards[viralMomentSelectedCard].animationAction
                : -1;
            ResolveViralNode(viralActiveMomentNode, action,
                ViralTimingGrade.Miss,
                viralSongTime - viralActiveMomentNode.time);
        }
        viralMomentInteractionState = ViralMomentInteractionState.Reaction;
        viralMomentResolveUntil = Time.unscaledTime + .78f;
    }

    private float ViralChallengeSongDuration()
    {
        var beat = ViralSongBeatClip(viralSelectedSong);
        var vocal = ViralSongVocalClip(viralSelectedSong);
        var duration = beat != null ? beat.length : 0f;
        if (vocal != null)
            duration = Mathf.Max(duration, vocal.length +
                Mathf.Max(0f, ViralSongVocalOffset(viralSelectedSong)));
        // Songs shorter than the one-minute livestream format are repeated;
        // longer songs keep their natural length, capped for the demo.
        return Mathf.Clamp(duration > 0f ? Mathf.Max(60f, duration) : 60f,
            60f, 120f);
    }

    private float ViralLiveSecondsRemaining()
    {
        return Mathf.Max(0f, viralSongDuration - viralSongTime);
    }

    private string ViralLiveCountdownText()
    {
        var remaining = Mathf.CeilToInt(ViralLiveSecondsRemaining());
        return (remaining / 60).ToString("00") + ":" +
               (remaining % 60).ToString("00");
    }

    private int ViralSongBpm(int song)
    {
        if (song == ViralProducerFeatSongId)
            return beatBpms[Mathf.Clamp(ProducerCollabBeatIndex, 0,
                beatBpms.Length - 1)];
        if (song >= 0 && song < completedTaskBeatBpms.Length &&
            completedTaskBeatBpms[song] > 0)
            return completedTaskBeatBpms[song];
        var fallback = new[] { 140, 92, 132, 108, 124 };
        return fallback[Mathf.Clamp(song, 0, fallback.Length - 1)];
    }

    private bool ViralPatternCell(int song, int track, int step)
    {
        if (song >= 0 && song < completedTaskBeatPatterns.Length)
        {
            var encoded = completedTaskBeatPatterns[song];
            var index = track * 16 + step;
            if (!string.IsNullOrEmpty(encoded) && index < encoded.Length)
                return encoded[index] == '1';
        }
        var variant = Mathf.Abs(song == ViralProducerFeatSongId ? 5 : song);
        switch (track)
        {
            case 0: return step == 0 || step == 8 ||
                step == (variant % 2 == 0 ? 11 : 10);
            case 1: return step == 4 || step == 12;
            case 2: return step % 2 == 0 ||
                variant % 3 == 0 && step == 15;
            case 3: return step == 0 || step == 7 ||
                variant % 2 == 1 && step == 12;
            case 4: return song == ViralProducerFeatSongId
                ? step == 0 || step == 3 || step == 7 || step == 10
                : step == 0 || step == 8;
            default: return false;
        }
    }

    private void GenerateViralChallengeNodes()
    {
        viralChallengeNodes.Clear();
        // Chapter two is built around a handful of authored livestream
        // moments, not a continuous note chart. Snap each event to a real beat
        // so the song can breathe between decisions.
        AddViralMomentAt(.16f, ViralNodeType.Strong, .72f);
        AddViralMomentAt(.32f, ViralNodeType.Style, .78f);
        AddViralMomentAt(.48f, ViralNodeType.Strong, .86f);
        AddViralMomentAt(.60f, ViralNodeType.Viral, 1f);
        AddViralMomentAt(.76f, ViralNodeType.Style, .88f);
        AddViralMomentAt(.88f, ViralNodeType.Viral, 1f);
        if (viralSongDuration > 82f)
        {
            AddViralMomentAt(.68f, ViralNodeType.Strong, .90f);
            AddViralMomentAt(.94f, ViralNodeType.Style, .84f);
        }
        viralChallengeNodes.Sort((a, b) => a.time.CompareTo(b.time));
    }

    private void AddViralMomentAt(float normalizedTime,
        ViralNodeType type, float strength)
    {
        var beatSeconds = 60f / Mathf.Max(60, ViralSongBpm(
            viralSelectedSong));
        var rawTime = viralSongDuration * normalizedTime;
        var snappedTime = Mathf.Round(rawTime / beatSeconds) * beatSeconds;
        AddViralSectionNode(Mathf.Clamp(snappedTime, 2.5f,
            viralSongDuration - 1.2f), type, strength);
    }

    private static bool ViralAllowsHatVariation(string section,
        int absoluteStep, int step)
    {
        var barInPhrase = absoluteStep / 16 % 4;
        var offBeat = step % 4 == 2 || step == 15;
        if (section == "DROP") return true;
        if (section == "HOOK") return offBeat || barInPhrase == 3;
        if (section == "OUTRO") return offBeat || barInPhrase >= 2;
        return section == "VERSE" && barInPhrase == 3 && offBeat;
    }

    private static float ViralPhraseGapScale(int absoluteStep,
        string section)
    {
        var barInPhrase = absoluteStep / 16 % 4;
        if (section == "INTRO")
        {
            switch (barInPhrase)
            {
                case 1: return .90f;
                case 2: return 1.18f;
                case 3: return .76f;
                default: return 1f;
            }
        }
        switch (barInPhrase)
        {
            case 1: return .76f; // Build speed.
            case 2: return 1.42f; // Leave a breath before the burst.
            case 3: return .48f; // Fast fill / variation.
            default: return 1f;
        }
    }

    private void AddViralSectionNode(float time, ViralNodeType type,
        float strength)
    {
        for (var i = viralChallengeNodes.Count - 1; i >= 0; i--)
            if (Mathf.Abs(viralChallengeNodes[i].time - time) < .32f)
                viralChallengeNodes.RemoveAt(i);
        viralChallengeNodes.Add(new ViralChallengeNode
        {
            time = time, type = type, strength = strength
        });
    }

    private string ViralSectionAt(float time)
    {
        var progress = viralSongDuration <= 0f ? 0f : time / viralSongDuration;
        if (progress < .12f) return "INTRO";
        if (progress < .38f) return "VERSE";
        if (progress < .58f) return "HOOK";
        if (progress < .82f) return "DROP";
        return "OUTRO";
    }

    private void ResolveViralNode(ViralChallengeNode node, int action,
        ViralTimingGrade grade, float delta)
    {
        if (node == null || node.triggered) return;
        node.triggered = true;
        node.grade = grade;
        node.action = action;
        viralLastTimingGrade = grade;
        PlayViralTimingFeedback(grade);
        if (grade == ViralTimingGrade.Miss &&
            (action < 0 || action >= ViralActions.Length))
        {
            viralRhythmJudgement = SettingsText("错过瞬间", "MISSED MOMENT");
            viralRhythmJudgementUntil = Time.unscaledTime + .75f;
            viralSuccessStreak = 0;
            viralFailStreak++;
            viralCurrentActionResult = ViralActionResult.Flop;
            viralMissCount++;
            var previousStreet = viralLiveStreetGain;
            AccumulateViralCareerRewards(default(ViralMomentOutcome), grade);
            ApplyViralHypeChange(-18f, 0);
            viralLastMomentScore = 0;
            viralLastMomentAt = Time.unscaledTime;
            TriggerViralHitFeedback(node, action, grade, delta,
                0, 0, viralLiveStreetGain - previousStreet, 0);
            SpawnViralTaggedComment(viralFailStreak >= 2
                ? ViralCommentTag.FailStreak : ViralCommentTag.Fail, .1f);
            return;
        }
        if (grade == ViralTimingGrade.Perfect) viralPerfectCount++;
        else if (grade == ViralTimingGrade.Good) viralGoodCount++;
        else if (grade == ViralTimingGrade.Bad) viralBadCount++;
        else viralMissCount++;
        if (grade == ViralTimingGrade.Perfect ||
            grade == ViralTimingGrade.Good)
        {
            viralSuccessStreak++;
            viralFailStreak = 0;
        }
        else
        {
            viralSuccessStreak = 0;
            viralFailStreak++;
        }
        viralPeakHypeChain = Mathf.Max(viralPeakHypeChain,
            viralSuccessStreak);
        var move = ViralActions[action];
        var actionFits = ViralActionFitsNode(move, node.type);
        var outcome = CalculateViralMomentOutcome(node, action, grade);
        viralLastAudienceMatch = outcome.audienceMatch;
        viralLastEventQuality = outcome.eventQuality;
        var previousViral = viralLiveViralGain;
        var previousFans = viralLiveFansGain;
        var previousStreetGain = viralLiveStreetGain;
        var previousMoney = viralLiveMoneyEarned;
        AccumulateViralCareerRewards(outcome, grade);
        var viralDelta = viralLiveViralGain - previousViral;
        var fanDelta = viralLiveFansGain - previousFans;
        var streetDelta = viralLiveStreetGain - previousStreetGain;
        var moneyDelta = viralLiveMoneyEarned - previousMoney;
        ApplyViralHypeChange(outcome.hypeChange, outcome.score);
        viralRhythmJudgement = grade == ViralTimingGrade.Perfect
            ? SettingsText("完美瞬间", "PERFECT MOMENT")
            : grade == ViralTimingGrade.Good
                ? SettingsText("有效瞬间", "GOOD MOMENT")
                : SettingsText("错过瞬间", "MISSED MOMENT");
        viralRhythmJudgementUntil = Time.unscaledTime + .75f;
        viralCurrentActionResult = outcome.contextMultiplier >= 1.65f ||
                                   move.funny + move.weird >= 5
            ? ViralActionResult.Meme : grade == ViralTimingGrade.Bad ||
              grade == ViralTimingGrade.Miss
                ? ViralActionResult.Flop : ViralActionResult.Cool;
        TriggerViralHitFeedback(node, action, grade, delta, viralDelta,
            fanDelta, streetDelta, moneyDelta);
        viralLastMomentScore = outcome.score;
        viralLastMomentAt = Time.unscaledTime;
        SpawnViralHitCommentBurst(node, grade, viralCurrentActionResult);
        if ((move.tags & ViralActionTag.Funny) != 0)
            SpawnViralFunnyLaughBurst(node, grade);
        var selectedCard = ViralSelectedResponseCard(action);
        SpawnViralTaggedComment(ViralResponseEventCommentTag(selectedCard,
                grade, outcome.audienceMatch, outcome.eventQuality), .18f,
            null, ViralMomentContextName(node) + " + " +
                  ViralResponseCardName(viralMomentSelectedCard),
            Mathf.Lerp(.75f, 1.45f, outcome.eventQuality / 100f));
        if (grade == ViralTimingGrade.Bad || grade == ViralTimingGrade.Miss)
        {
            var early = delta < 0f;
            var timingComment = move.id == "FALL" && early
                ? SettingsText("哥你怎么自己倒了 还没开始呢",
                    "bro fell over before the drop even started")
                : early
                    ? SettingsText("急什么 还没到呢",
                        "hold on the moment isn't here yet")
                    : SettingsText("拍子都走了你才来",
                        "the beat left before that move arrived");
            SpawnViralTaggedComment(ViralCommentTag.Fail, .08f,
                timingComment, ViralMomentContextName(node) + " + " +
                (early ? "EARLY" : "LATE"), 1.45f);
        }
        SpawnViralSyncCommentBurst(node, action, grade);
        if (!actionFits && node.type != ViralNodeType.Normal)
            SpawnViralTaggedComment(ViralCommentTag.Absurd, .28f);
        if (viralRepeatedActionCount >= 3)
            SpawnViralTaggedComment(ViralCommentTag.Repeat, .32f);
        var momentValue = outcome.score;
        if (momentValue > viralBestMomentValue)
        {
            viralBestMomentValue = momentValue;
            viralBestMoment = ViralMomentContextName(node) + " + " +
                ViralResponseCardName(viralMomentSelectedCard) + " + " +
                viralRhythmJudgement +
                "  ·  MOMENT " + ViralCompactNumber(momentValue);
        }
        if (viralTargetHype >= 100f) viralGiftRushPending = true;
    }

    private static ViralCommentTag ViralResponseEventCommentTag(
        ViralResponseCardDefinition card, ViralTimingGrade grade,
        float audienceMatch, float eventQuality)
    {
        if (grade == ViralTimingGrade.Miss || grade == ViralTimingGrade.Bad)
            return card != null && card.type == ViralResponseCardType.Funny
                ? ViralCommentTag.Absurd : ViralCommentTag.Fail;
        if (audienceMatch < 42f) return ViralCommentTag.Question;
        if (eventQuality >= 84f) return ViralCommentTag.Viral;
        if (card == null) return ViralCommentTag.Good;
        switch (card.type)
        {
            case ViralResponseCardType.Funny: return ViralCommentTag.Absurd;
            case ViralResponseCardType.Cute: return ViralCommentTag.Fan;
            case ViralResponseCardType.Risk: return ViralCommentTag.Hype;
            default: return ViralCommentTag.Aura;
        }
    }

    private ViralMomentOutcome CalculateViralMomentOutcome(
        ViralChallengeNode node, int action, ViralTimingGrade grade)
    {
        var move = ViralActions[action];
        var card = ViralSelectedResponseCard(action);
        var audienceMatch = ViralAudienceCardMatch(card);
        var timingScore = grade == ViralTimingGrade.Perfect ? 100f :
            grade == ViralTimingGrade.Good ? 70f :
            grade == ViralTimingGrade.Bad ? 38f : 20f;
        var randomScore = UnityEngine.Random.Range(28f, 82f);
        var eventQuality = audienceMatch * .48f + timingScore * .42f +
                           randomScore * .10f;
        var eventImpact = Mathf.Clamp(move.viralValue * .28f +
            move.funny * 7f + move.weird * 6f + node.strength * 12f +
            (card != null && card.type == ViralResponseCardType.Risk ? 12f :
                card != null && card.type == ViralResponseCardType.Funny
                    ? 9f : 0f), 0f, 100f);
        var hypeTiming = grade == ViralTimingGrade.Perfect
            ? ViralHypeTiming.Perfect : grade == ViralTimingGrade.Good
                ? ViralHypeTiming.Good : grade == ViralTimingGrade.Bad
                    ? ViralHypeTiming.Bad : ViralHypeTiming.Miss;
        var hypeChange = ViralHypePolicy.CalculateChange(audienceMatch,
            hypeTiming, eventImpact);
        var responseRelation = ViralResponseDealPolicy.RelationFor(
            ViralTrendTargetId(viralMomentTrendPrimary),
            card == null ? "" : card.id);
        hypeChange = ViralResponseDealPolicy.ResolveHypeChange(
            responseRelation, hypeTiming, hypeChange);
        var eventMultiplier = Mathf.Lerp(.55f, 1.45f,
            Mathf.Clamp01(eventQuality / 100f));
        var timing = grade == ViralTimingGrade.Perfect ? 1.5f :
            grade == ViralTimingGrade.Good ? 1f :
            grade == ViralTimingGrade.Bad ? .6f : .2f;
        var song = .82f + Mathf.Clamp01(ViralSongScore(viralSelectedSong) /
                                        100f) * .43f;
        var context = ViralMomentContextMultiplier(move, node.type);
        var variety = ViralVarietyMultiplier();
        var hype = ViralHypeChainMultiplier(viralSuccessStreak);
        var nodeEnergy = node.strength * 72f;
        var actionViral = move.viralValue + move.funny * 24f +
                          move.weird * 18f + nodeEnergy;
        var actionFans = move.fanValue + move.cool * 9f + move.cute * 14f;
        if (node.type == ViralNodeType.Style &&
            ViralActionFitsNode(move, node.type)) actionFans += 70f;
        var viral = Mathf.Max(0, Mathf.RoundToInt(actionViral * timing * song *
            context * variety * hype * eventMultiplier));
        var fans = Mathf.Max(0, Mathf.RoundToInt(actionFans * timing * song *
            Mathf.Lerp(1f, context, .34f) * variety * Mathf.Min(1.5f, hype) *
            eventMultiplier));
        var street = Mathf.RoundToInt(move.streetValue * timing * song *
            (ViralActionFitsNode(move, node.type) ? 1.12f : .72f) * variety *
            eventMultiplier);
        if (card != null)
            switch (card.type)
            {
                case ViralResponseCardType.Funny:
                    viral = Mathf.RoundToInt(viral * 1.28f);
                    break;
                case ViralResponseCardType.Cute:
                    fans = Mathf.RoundToInt(fans * 1.30f);
                    break;
                case ViralResponseCardType.Risk:
                    viral = Mathf.RoundToInt(viral * 1.35f);
                    if (grade == ViralTimingGrade.Perfect)
                        street = Mathf.RoundToInt(street * 1.20f);
                    break;
                default:
                    street = Mathf.RoundToInt(street * 1.25f);
                    break;
            }
        if (grade == ViralTimingGrade.Bad) street -= 24;
        if (grade == ViralTimingGrade.Miss) street -= 36;
        if (!ViralActionFitsNode(move, node.type) &&
            node.type != ViralNodeType.Normal) street -= 18;
        var score = Mathf.Max(0, Mathf.RoundToInt(viral + fans * .72f +
            Mathf.Max(0, street) * 1.6f));
        var audience = Mathf.Max(viralViewers, viralTargetViewers);
        // These raw values drive the Moment score. Career settlement is
        // budgeted separately across the entire stream, including penalties.
        var money = Mathf.Max(0, Mathf.RoundToInt((score * .018f +
            audience * .00055f)));
        return new ViralMomentOutcome
        {
            score = score,
            viral = viral,
            fans = fans,
            money = money,
            street = street,
            timingMultiplier = timing,
            contextMultiplier = context,
            varietyMultiplier = variety,
            hypeMultiplier = hype,
            audienceMatch = audienceMatch,
            eventQuality = eventQuality,
            eventImpact = eventImpact,
            hypeChange = hypeChange
        };
    }

    private ViralResponseCardDefinition ViralSelectedResponseCard(int action)
    {
        if (viralMomentSelectedCard >= 0 &&
            viralMomentSelectedCard < ViralResponseCards.Length)
            return ViralResponseCards[viralMomentSelectedCard];
        for (var card = 0; card < ViralResponseCards.Length; card++)
            if (ViralResponseCards[card].animationAction == action)
                return ViralResponseCards[card];
        return null;
    }

    private float ViralAudienceCardMatch(ViralResponseCardDefinition card)
    {
        if (card == null) return 50f;
        float moodMatch;
        switch (card.type)
        {
            case ViralResponseCardType.Funny:
                moodMatch = viralAudienceMood.funny * .75f +
                            viralAudienceMood.hype * .25f;
                break;
            case ViralResponseCardType.Cute:
                moodMatch = viralAudienceMood.cute * .58f +
                            viralAudienceMood.interaction * .42f;
                break;
            case ViralResponseCardType.Risk:
                moodMatch = viralAudienceMood.hype * .65f +
                            viralAudienceMood.funny * .35f;
                break;
            default:
                moodMatch = viralAudienceMood.skill * .72f +
                            viralAudienceMood.hype * .28f;
                break;
        }
        var trend = ViralTrendTargetId(viralMomentTrendPrimary);
        var relation = ViralResponseDealPolicy.RelationFor(trend, card.id);
        return ViralResponseDealPolicy.AudienceMatch(moodMatch, relation);
    }

    private static float ViralHypeChainMultiplier(int chain)
    {
        if (chain >= 10) return 2f;
        if (chain >= 5) return 1.5f;
        if (chain >= 3) return 1.2f;
        return 1f;
    }

    private float ViralVarietyMultiplier()
    {
        if (viralRepeatedActionCount >= 4) return .18f;
        if (viralRepeatedActionCount == 3) return .30f;
        if (viralRepeatedActionCount == 2) return .70f;
        var unique = 0;
        for (var i = 0; i < viralSelectedActions.Length; i++)
        {
            var action = viralSelectedActions[i];
            if (action < 0) continue;
            var seen = false;
            for (var previous = 0; previous < i; previous++)
                if (viralSelectedActions[previous] == action)
                {
                    seen = true;
                    break;
                }
            if (!seen) unique++;
        }
        return unique >= 3 ? 1.30f : unique == 2 ? 1.12f : 1f;
    }

    private static float ViralMomentContextMultiplier(
        ViralActionDefinition move, ViralNodeType type)
    {
        if (move.id == "FALL" && type == ViralNodeType.Strong) return 2f;
        if (move.id == "ANIME_POSE" &&
            (type == ViralNodeType.Style || type == ViralNodeType.Viral))
            return 2f;
        var fits = ViralActionFitsNode(move, type);
        switch (type)
        {
            case ViralNodeType.Style: return fits ? 1.38f : .72f;
            case ViralNodeType.Strong: return fits ? 1.58f : .68f;
            case ViralNodeType.Viral: return fits ? 1.82f : .74f;
            default: return 1f;
        }
    }

    private string ViralMomentContextName(ViralChallengeNode node)
    {
        if (node == null) return viralCurrentSection;
        switch (node.type)
        {
            case ViralNodeType.Strong: return "808 DROP";
            case ViralNodeType.Style: return "STYLE BREAK";
            case ViralNodeType.Viral: return "VIRAL DROP";
            default: return viralCurrentSection;
        }
    }

    private void SpawnViralSyncCommentBurst(ViralChallengeNode node,
        int action, ViralTimingGrade grade)
    {
        if (!ViralActionCreatesSyncMoment(action)) return;
        var context = grade == ViralTimingGrade.Bad
            ? SettingsText(viralCurrentSection + " + 双人动作失误",
                viralCurrentSection + " + DUO MISTAKE")
            : SettingsText(viralCurrentSection + " + 双人齐舞",
                viralCurrentSection + " + DUO SYNC");
        if (grade == ViralTimingGrade.Perfect)
        {
            SpawnViralTaggedComment(ViralCommentTag.Sync, .18f, null,
                context, 1.55f);
            SpawnViralTaggedComment(ViralCommentTag.Sync, .41f, null,
                context, 1.35f);
            viralMomentUntil = Mathf.Max(viralMomentUntil,
                Time.unscaledTime + 2.25f);
            viralTargetViewers += node != null &&
                                  node.type == ViralNodeType.Viral
                ? 1800 : 950;
            viralTargetHype = Mathf.Clamp(viralTargetHype + 12f, 0f, 100f);
            return;
        }
        if (grade == ViralTimingGrade.Good)
        {
            SpawnViralTaggedComment(ViralCommentTag.Sync, .24f, null,
                context, 1.05f);
            return;
        }
        SpawnViralTaggedComment(ViralCommentTag.SyncFail, .16f, null,
            context, 1.45f);
        SpawnViralTaggedComment(ViralCommentTag.SyncFail, .38f, null,
            context, 1.20f);
        viralTargetViewers += 420;
    }

    private static bool ViralActionCreatesSyncMoment(int action)
    {
        if (action < 0 || action >= ViralActions.Length) return false;
        var id = ViralActions[action].id;
        return id == "HAND_DANCE" || id == "DOUBLE_HEART" ||
               id == "ANIME_POSE" || id == "SPIN" || id == "NPC_DANCE";
    }

    private static bool ViralActionFitsNode(ViralActionDefinition move,
        ViralNodeType type)
    {
        if (move == null || type == ViralNodeType.Normal) return true;
        if (type == ViralNodeType.Style)
            return (move.tags & (ViralActionTag.Style |
                                 ViralActionTag.Cute)) != 0;
        if (type == ViralNodeType.Strong)
            return (move.tags & (ViralActionTag.Aggressive |
                                 ViralActionTag.Funny)) != 0;
        return (move.tags & (ViralActionTag.Aggressive |
                             ViralActionTag.Funny |
                             ViralActionTag.Meme |
                             ViralActionTag.Extreme)) != 0;
    }

    private static int ViralActionNodeBonus(ViralActionDefinition move,
        ViralNodeType type)
    {
        if (!ViralActionFitsNode(move, type)) return 0;
        switch (type)
        {
            case ViralNodeType.Style: return 140;
            case ViralNodeType.Strong: return 150;
            case ViralNodeType.Viral: return 460;
            default: return 0;
        }
    }

    private int ViralPopularityValue(int viralGain, int fanGain,
        int streetGain)
    {
        return Mathf.Max(0, ChallengeSongPopularity(viralSelectedSong) +
            viralGain + fanGain * 3 + streetGain * 12);
    }

    private void TryHitViralRhythmAction(int slot)
    {
        if (viralChallengePhase != ViralChallengePhase.Live ||
            slot != viralLiveActionIndex || slot < 0 ||
            slot >= viralTimingGrades.Length || viralTimingGrades[slot] >= 0 ||
            Time.unscaledTime < viralRhythmCycleStartedAt)
            return;
        var distance = Mathf.Abs(ViralRhythmCursorPosition() - .5f);
        var grade = distance <= .055f ? 3 : distance <= .12f ? 2 :
            distance <= .22f ? 1 : 0;
        ResolveViralRhythmAction(slot, grade);
    }

    private void ResolveViralRhythmAction(int slot, int grade)
    {
        if (slot < 0 || slot >= viralTimingGrades.Length ||
            viralTimingGrades[slot] >= 0)
            return;
        viralTimingGrades[slot] = Mathf.Clamp(grade, 0, 3);
        viralRhythmJudgement = grade >= 3 ? "PERFECT" :
            grade == 2 ? "GREAT" : grade == 1 ? "GOOD" : "MISS";
        viralLastTimingGrade = grade >= 3 ? ViralTimingGrade.Perfect :
            grade >= 1 ? ViralTimingGrade.Good : ViralTimingGrade.Miss;
        PlayViralTimingFeedback(viralLastTimingGrade);
        viralRhythmJudgementUntil = Time.unscaledTime +
            ViralRhythmResolveHoldSeconds;
        viralActionStartedAt = Time.unscaledTime;
        EvaluateViralLiveAction(slot, grade);
        viralLiveNextActionAt = Time.unscaledTime +
            ViralRhythmResolveHoldSeconds;
    }

    private void AdvanceViralRhythmAction()
    {
        viralLiveActionIndex++;
        if (viralLiveActionIndex >= viralSelectedActions.Length)
        {
            FinishViralChallenge();
            return;
        }
        viralRhythmCycleStartedAt = Time.unscaledTime + .22f;
        viralLiveNextActionAt = 0f;
    }

    private float ViralRhythmCursorPosition()
    {
        var elapsed = Mathf.Max(0f,
            Time.unscaledTime - viralRhythmCycleStartedAt);
        return Mathf.PingPong(elapsed / viralRhythmOneWaySeconds, 1f);
    }

    private float ViralRhythmDurationFromSong()
    {
        // Archived generated beats contain four four-beat bars. Dividing the
        // loop by eight makes one sweep last two beats, so the centre target
        // lands on a real beat while still giving the player two chances.
        if (beatSource != null && beatSource.clip != null &&
            beatSource.clip.length > .1f)
            return Mathf.Clamp(beatSource.clip.length / 8f, .72f, 1.55f);
        return 1.05f;
    }

    private bool ViralRhythmAllActionsHit()
    {
        for (var slot = 0; slot < viralTimingGrades.Length; slot++)
            if (viralTimingGrades[slot] <= 0) return false;
        return true;
    }

    private void EvaluateViralLiveAction(int slot, int timingGrade)
    {
        var actionId = viralSelectedActions[slot];
        var actionResult = EvaluateViralAction(viralSelectedSong,
            actionId, slot > 0 ? viralSelectedActions[slot - 1] : -1);
        viralCurrentActionResult = timingGrade <= 0
            ? ViralActionResult.Flop : actionResult;
        var songHeat = ChallengeSongPopularity(viralSelectedSong);
        var reactionCount = 3;
        var timingScale = timingGrade >= 3 ? 1.65f :
            timingGrade == 2 ? 1.32f : timingGrade == 1 ? 1f : 0f;
        switch (viralCurrentActionResult)
        {
            case ViralActionResult.Cool:
                viralTargetViewers += Mathf.RoundToInt((420 + songHeat / 24f +
                    slot * 170) * timingScale);
                viralTargetHype = Mathf.Clamp(viralTargetHype +
                    15f * timingScale, 0f, 100f);
                reactionCount = timingGrade >= 3 ? 10 : 6;
                break;
            case ViralActionResult.Meme:
                viralTargetViewers += Mathf.RoundToInt((1100 + songHeat / 12f +
                    slot * 520) * timingScale);
                viralTargetHype = Mathf.Clamp(viralTargetHype +
                    23f * timingScale, 0f, 100f);
                reactionCount = timingGrade >= 3 ? 14 : 9;
                break;
            default:
                viralTargetViewers = Mathf.Max(120,
                    viralTargetViewers - (timingGrade <= 0 ? 520 : 160) -
                    slot * 90);
                viralTargetHype = Mathf.Clamp(viralTargetHype -
                    (timingGrade <= 0 ? 20f : 11f), 0f, 100f);
                reactionCount = 3;
                break;
        }

        if (slot == 2 && ViralRhythmAllActionsHit())
        {
            var combo = ActiveViralCombo();
            if (combo != null)
            {
                viralCurrentCombo = combo.id;
                viralMomentUntil = Time.unscaledTime + 2.35f;
                viralTargetViewers += combo.result == "MEME" ? 5200 : 3100;
                viralTargetHype = Mathf.Clamp(viralTargetHype + 24f, 0f, 100f);
                reactionCount += 12;
            }
        }
        SpawnViralLiveComments(viralCurrentActionResult, reactionCount,
            !string.IsNullOrEmpty(viralCurrentCombo));
    }

    private void SpawnViralLiveComments(ViralActionResult result, int count,
        bool viralMoment)
    {
        var visibleCount = Mathf.Clamp(Mathf.CeilToInt(count * .42f), 2, 6);
        var livePerformance = viralChallengePhase == ViralChallengePhase.Live;
        if (livePerformance && result == ViralActionResult.Flop)
            visibleCount = 5;
        for (var i = 0; i < visibleCount; i++)
        {
            ViralCommentTag tag;
            if (result == ViralActionResult.Flop)
                tag = viralFailStreak >= 2 ? ViralCommentTag.FailStreak :
                    i < 3 ? ViralCommentTag.Fail :
                    i == 3 ? ViralCommentTag.Troll : ViralCommentTag.Fail;
            else if (viralMoment)
                tag = i < 3 ? ViralCommentTag.Viral :
                    ViralPeakCommentPattern[i % ViralPeakCommentPattern.Length];
            else if (result == ViralActionResult.Meme)
                tag = ViralMemeCommentPattern[i %
                    ViralMemeCommentPattern.Length];
            else
            {
                var successPattern = viralSuccessStreak >= 2
                    ? ViralWinningCommentPattern
                    : ViralFirstWinCommentPattern;
                tag = successPattern[i % successPattern.Length];
            }
            var clippedFailure = result == ViralActionResult.Flop &&
                                 livePerformance && i == visibleCount - 1;
            SpawnViralTaggedComment(tag,
                i * (viralMoment ? .10f : .19f),
                clippedFailure ? SettingsText("已经录下来了",
                    "too late I clipped it 💀") : null);
        }
    }

    private void SpawnViralHitCommentBurst(ViralChallengeNode node,
        ViralTimingGrade grade, ViralActionResult result)
    {
        var isFall = node != null && node.action >= 0 &&
                     node.action < ViralActions.Length &&
                     ViralActions[node.action].id == "FALL";
        if (isFall)
            SpawnViralTaggedComment(node.type == ViralNodeType.Strong
                ? ViralCommentTag.Fall808 : ViralCommentTag.Fall, .08f, null,
                node.type == ViralNodeType.Strong
                    ? SettingsText("808 DROP + 摔倒", "808 DROP + FALL")
                    : SettingsText("直播动作 + 摔倒", "LIVE MOVE + FALL"),
                node.type == ViralNodeType.Strong ? 1.65f : 1.30f);
        if (grade != ViralTimingGrade.Perfect)
        {
            SpawnViralLiveComments(result,
                grade == ViralTimingGrade.Good ? 4 : 3, false);
            return;
        }

        // The livestream audience is part of the hit effect: comments arrive
        // as a short escalating burst after the visual impact, not all at once.
        SpawnViralTaggedComment(ViralCommentTag.Perfect, .12f);
        SpawnViralTaggedComment(ViralCommentTag.Perfect, .23f);
        SpawnViralTaggedComment(node != null &&
            node.type == ViralNodeType.Viral
                ? ViralCommentTag.Viral : ViralCommentTag.Perfect, .34f);
        SpawnViralTaggedComment(ViralCommentTag.Perfect, .45f);
        if (node != null && node.type == ViralNodeType.Strong)
            SpawnViralTaggedComment(ViralCommentTag.Perfect, .56f);
        else if (node != null && node.type == ViralNodeType.Viral)
        {
            SpawnViralTaggedComment(ViralCommentTag.Viral, .56f);
            SpawnViralTaggedComment(ViralCommentTag.Fan, .67f);
            viralNextOrganicCommentAt = Mathf.Min(viralNextOrganicCommentAt,
                Time.unscaledTime + .74f);
        }
    }

    private void SpawnViralFunnyLaughBurst(ViralChallengeNode node,
        ViralTimingGrade grade)
    {
        var pool = UsesEnglishContent()
            ? ViralFunnyLaughBurstEn : ViralFunnyLaughBurstZh;
        var context = (node == null ? viralCurrentSection :
            ViralMomentContextName(node)) +
            SettingsText(" + 搞笑动作", " + FUNNY MOVE");
        SpawnViralTaggedComment(ViralCommentTag.Absurd, .06f,
            PickViralFreshComment(pool), context, .62f);
        SpawnViralTaggedComment(ViralCommentTag.Absurd, .17f,
            PickViralFreshComment(pool), context, .62f);
        if (grade == ViralTimingGrade.Perfect)
            SpawnViralTaggedComment(ViralCommentTag.Absurd, .29f,
                PickViralFreshComment(pool), context, .72f);
    }

    private void SpawnViralOrganicComment()
    {
        if (ViralPreMomentChatActive())
        {
            SpawnViralPreMomentChat();
            viralCommentSequence++;
            return;
        }
        if (viralMomentInteractionState == ViralMomentInteractionState.Idle &&
            Time.unscaledTime >= viralMomentUntil)
        {
            var band = ViralHypePolicy.Band(viralHype);
            var stateChance = band == ViralHypeBand.Cold ? .42f :
                band == ViralHypeBand.Viral ? .36f :
                band == ViralHypeBand.Hot ? .22f : 0f;
            if (UnityEngine.Random.value < stateChance)
            {
                SpawnViralHypeAmbientComment(band);
                viralCommentSequence++;
                return;
            }
        }
        if (viralMomentInteractionState == ViralMomentInteractionState.Idle &&
            Time.unscaledTime >= viralMomentUntil &&
            UnityEngine.Random.value < .48f)
        {
            SpawnViralAudienceTrendComment();
            viralCommentSequence++;
            return;
        }
        if (viralMomentInteractionState == ViralMomentInteractionState.Idle &&
            Time.unscaledTime >= viralMomentUntil &&
            TrySpawnLiveMusicAudienceComment())
        {
            viralCommentSequence++;
            return;
        }
        var tag = ViralWeightedOrganicCommentTag();
        viralCommentSequence++;
        SpawnViralTaggedComment(tag, 0f);
    }

    private void SpawnViralHypeAmbientComment(ViralHypeBand band)
    {
        var pools = UsesEnglishContent()
            ? ViralHypeStateCommentsEn : ViralHypeStateCommentsZh;
        var pool = pools[(int)band];
        var tag = band == ViralHypeBand.Cold ? ViralCommentTag.Fail :
            band == ViralHypeBand.Viral ? ViralCommentTag.Viral :
            band == ViralHypeBand.Hot ? ViralCommentTag.Hype :
            ViralCommentTag.Normal;
        SpawnViralTaggedComment(tag, 0f,
            PickViralFreshComment(pool),
            SettingsText("直播间气氛", "ROOM ENERGY"), .48f,
            ViralChatMessageType.Ambient);
    }

    private bool ViralPreMomentChatActive()
    {
        // Each Moment now authors exactly three prominent clues on entry.
        // Organic comments remain ambient so the signal stays readable.
        return false;
    }

    private void PrepareViralMomentChatTrend(ViralChallengeNode node)
    {
        var scores = ViralAudienceMoodScores();
        if (node != null)
        {
            switch (node.type)
            {
                case ViralNodeType.Strong:
                    scores[(int)ViralAudienceTrendTarget.Skill] += 18f;
                    scores[(int)ViralAudienceTrendTarget.Hype] += 16f;
                    scores[(int)ViralAudienceTrendTarget.Funny] += 10f;
                    break;
                case ViralNodeType.Style:
                    scores[(int)ViralAudienceTrendTarget.Skill] += 17f;
                    scores[(int)ViralAudienceTrendTarget.Cute] += 12f;
                    scores[(int)ViralAudienceTrendTarget.Interaction] += 8f;
                    break;
                case ViralNodeType.Viral:
                    scores[(int)ViralAudienceTrendTarget.Hype] += 20f;
                    scores[(int)ViralAudienceTrendTarget.Funny] += 16f;
                    scores[(int)ViralAudienceTrendTarget.Skill] += 8f;
                    break;
                default:
                    scores[(int)ViralAudienceTrendTarget.Interaction] += 9f;
                    scores[(int)ViralAudienceTrendTarget.Skill] += 7f;
                    break;
            }
        }

        switch (ViralHypePolicy.Band(viralTargetHype))
        {
            case ViralHypeBand.Cold:
                scores[(int)ViralAudienceTrendTarget.Interaction] += 8f;
                scores[(int)ViralAudienceTrendTarget.Funny] += 5f;
                break;
            case ViralHypeBand.Hot:
                scores[(int)ViralAudienceTrendTarget.Hype] += 11f;
                scores[(int)ViralAudienceTrendTarget.Skill] += 7f;
                break;
            case ViralHypeBand.Viral:
                scores[(int)ViralAudienceTrendTarget.Hype] += 18f;
                scores[(int)ViralAudienceTrendTarget.Funny] += 11f;
                scores[(int)ViralAudienceTrendTarget.Skill] += 10f;
                break;
        }

        viralPlannedMomentCard = PickViralBalancedTrendCard(scores,
            viralMomentTrendUseCounts, viralLastMomentTrendCard);
        viralLastMomentTrendCard = viralPlannedMomentCard;
        var primary = (int)ViralResponseCardTrends[viralPlannedMomentCard];
        scores[primary] = float.MinValue;
        var secondary = 0;
        for (var i = 1; i < scores.Length; i++)
            if (scores[i] > scores[secondary]) secondary = i;
        viralMomentTrendPrimary = (ViralAudienceTrendTarget)primary;
        viralMomentTrendSecondary = (ViralAudienceTrendTarget)secondary;
    }

    private void SpawnViralPreMomentChat()
    {
        // Roughly half the room suggests a mood, mixed with unrelated chat.
        // Bound both streaks: no wall of hints, and no long clue drought.
        if (viralMomentPreferredCard >= 0 &&
            ViralChatTrendPolicy.ShouldUseMixedCardClue(
                UnityEngine.Random.value, viralPreMomentClueStreak,
                viralPreMomentAmbientStreak))
        {
            viralPreMomentClueStreak++;
            viralPreMomentAmbientStreak = 0;
            SpawnViralPreferredCardClue(
                UnityEngine.Random.value < .60f
                    ? ViralChatMessageType.Request
                    : ViralChatMessageType.Expectation, 0f);
            return;
        }
        viralPreMomentClueStreak = 0;
        viralPreMomentAmbientStreak++;
        SpawnViralNonClueComment(0f);
    }

    private void SpawnViralNonClueComment(float delay)
    {
        var pool = UsesEnglishContent()
            ? ViralMomentAmbientChatEn : ViralMomentAmbientChatZh;
        SpawnViralTaggedComment(ViralCommentTag.Normal, delay,
            PickViralFreshComment(pool),
            SettingsText("直播闲聊", "LIVE CHAT"), .30f,
            ViralChatMessageType.Ambient);
    }

    private void SpawnViralPreferredCardClue(
        ViralChatMessageType chatType, float delay)
    {
        if (viralMomentPreferredCard < 0 ||
            viralMomentPreferredCard >= ViralResponseCards.Length) return;
        // Keep the natural wording, but the message type gives clues a bright
        // rotating color in both the opening guide and the live chat.
        SpawnViralTaggedComment(ViralCommentTag.Normal, delay,
            PickViralPreferredCardClue(UnityEngine.Random.value),
            SettingsText("直播闲聊", "LIVE CHAT"), .30f, chatType,
            ViralTrendTargetId(viralMomentTrendPrimary),
            ViralChatTrendPolicy.InfluenceFor(chatType));
    }

    private string PickViralPreferredCardClue(float rareRoll)
    {
        var english = UsesEnglishContent();
        var rarePool = english
            ? ViralResponseCardRareCluesEn[viralMomentPreferredCard]
            : ViralResponseCardRareCluesZh[viralMomentPreferredCard];
        if (rarePool.Length > 0 &&
            ViralChatTrendPolicy.ShouldUseRareCardClue(rareRoll,
                viralMomentRareClueUsed))
        {
            var candidate = rarePool[UnityEngine.Random.Range(0, rarePool.Length)];
            if (!ViralCommentTextRecentlyUsed(candidate))
            {
                viralMomentRareClueUsed = true;
                return candidate;
            }
        }
        // Pick the tier once before deduplication. Retrying across both tiers
        // would accidentally make the rare tells more frequent.
        var pool = english
            ? ViralResponseCardCluesEn[viralMomentPreferredCard]
            : ViralResponseCardCluesZh[viralMomentPreferredCard];
        return PickViralFreshComment(pool);
    }

    private void SpawnViralMomentTrendComment(ViralChatMessageType chatType,
        ViralAudienceTrendTarget target, float delay)
    {
        var text = ViralMomentTrendText(chatType, target);
        var tag = ViralTrendCommentTag(target);
        if (chatType == ViralChatMessageType.Prediction)
            tag = ViralCommentTag.Hype;
        else if (chatType == ViralChatMessageType.Troll)
            tag = ViralCommentTag.Troll;
        var influence = ViralChatTrendPolicy.InfluenceFor(chatType);
        SpawnViralTaggedComment(tag, delay, text,
            SettingsText("观众期待 · ", "CHAT EXPECTATION · ") +
            (viralActiveMomentNode == null ? viralCurrentSection :
                ViralMomentContextName(viralActiveMomentNode)), .42f,
            chatType, ViralTrendTargetId(target), influence);
    }

    private string ViralMomentTrendText(ViralChatMessageType chatType,
        ViralAudienceTrendTarget target)
    {
        string[] pool;
        if (chatType == ViralChatMessageType.Prediction)
            pool = UsesEnglishContent()
                ? ViralMomentPredictionsEn : ViralMomentPredictionsZh;
        else
        {
            var index = (int)target;
            if (chatType == ViralChatMessageType.Request)
                pool = UsesEnglishContent()
                    ? ViralMomentRequestsEn[index] : ViralMomentRequestsZh[index];
            else if (chatType == ViralChatMessageType.Troll)
                pool = UsesEnglishContent()
                    ? ViralMomentTrollsEn[index] : ViralMomentTrollsZh[index];
            else
                pool = UsesEnglishContent()
                    ? ViralMomentExpectationsEn[index] :
                    ViralMomentExpectationsZh[index];
        }
        return PickViralFreshComment(pool);
    }

    private static ViralCommentTag ViralTrendCommentTag(
        ViralAudienceTrendTarget target)
    {
        switch (target)
        {
            case ViralAudienceTrendTarget.Funny:
                return ViralCommentTag.Absurd;
            case ViralAudienceTrendTarget.Skill:
                return ViralCommentTag.Good;
            case ViralAudienceTrendTarget.Cute:
                return ViralCommentTag.Fan;
            case ViralAudienceTrendTarget.Interaction:
                return ViralCommentTag.Chat;
            default:
                return ViralCommentTag.Hype;
        }
    }

    private static string ViralTrendTargetId(ViralAudienceTrendTarget target)
    {
        switch (target)
        {
            case ViralAudienceTrendTarget.Funny: return "funny";
            case ViralAudienceTrendTarget.Skill: return "skill";
            case ViralAudienceTrendTarget.Cute: return "cute";
            case ViralAudienceTrendTarget.Interaction: return "interaction";
            default: return "hype";
        }
    }

    private void SpawnViralAudienceTrendComment()
    {
        var card = PickViralBalancedTrendCard(ViralAudienceMoodScores(),
            viralAmbientTrendUseCounts, viralLastAmbientTrendCard);
        viralLastAmbientTrendCard = card;
        var trend = ViralResponseCardTrends[card];
        var pools = UsesEnglishContent()
            ? ViralResponseCardCluesEn : ViralResponseCardCluesZh;
        var pool = pools[card];
        var text = PickViralFreshComment(pool);
        var tag = ViralTrendCommentTag(trend);
        SpawnViralTaggedComment(tag, 0f, text,
            SettingsText("观众趋势 · ", "AUDIENCE TREND · ") +
            viralCurrentSection, .72f, ViralChatMessageType.Expectation,
            ViralTrendTargetId(trend));
    }

    private float[] ViralAudienceMoodScores()
    {
        return new[]
        {
            viralAudienceMood.funny, viralAudienceMood.skill,
            viralAudienceMood.cute, viralAudienceMood.hype,
            viralAudienceMood.interaction
        };
    }

    private int PickViralBalancedTrendCard(float[] scores, int[] useCounts,
        int previousCard)
    {
        // Cover all six moves before repeating. Mood changes the order, not
        // whether love, comedy and chat attention can appear at all.
        var leastUsed = Mathf.Min(useCounts);
        var candidates = 0;
        for (var card = 0; card < useCounts.Length; card++)
            if (useCounts[card] == leastUsed) candidates++;
        var weights = new float[useCounts.Length];
        var total = 0f;
        var selected = -1;
        for (var card = 0; card < useCounts.Length; card++)
        {
            if (useCounts[card] != leastUsed ||
                candidates > 1 && card == previousCard) continue;
            weights[card] = 1f + Mathf.Clamp(
                scores[(int)ViralResponseCardTrends[card]], 0f, 150f) / 100f;
            total += weights[card];
            selected = card;
        }
        var roll = UnityEngine.Random.value * total;
        for (var card = 0; card < weights.Length; card++)
        {
            if (weights[card] <= 0f) continue;
            roll -= weights[card];
            if (roll < 0f)
            {
                selected = card;
                break;
            }
        }
        useCounts[selected]++;
        return selected;
    }

    private ViralCommentTag ViralWeightedOrganicCommentTag()
    {
        // A real chat is mostly noise. Performance-specific lines remain a
        // minority until a temporary event (viral moment, fall, fail streak)
        // shifts the mix for a few seconds.
        if (Time.unscaledTime < viralMomentUntil || viralHype >= 90f)
        {
            var peakRoll = UnityEngine.Random.value;
            if (peakRoll < .48f) return ViralCommentTag.Viral;
            if (peakRoll < .72f) return ViralCommentTag.Hype;
            if (peakRoll < .84f) return ViralCommentTag.Aura;
            if (peakRoll < .93f) return ViralCommentTag.Fan;
            return ViralCommentTag.Chat;
        }
        if (viralFailStreak >= 2)
        {
            var failRoll = UnityEngine.Random.value;
            if (failRoll < .56f) return ViralCommentTag.FailStreak;
            if (failRoll < .72f) return ViralCommentTag.Fail;
            if (failRoll < .84f) return ViralCommentTag.Chat;
            if (failRoll < .92f) return ViralCommentTag.Troll;
            return ViralCommentTag.Brainrot;
        }

        var roll = UnityEngine.Random.value;
        if (roll < .35f) return ViralCommentTag.Normal;
        if (roll < .60f)
        {
            if (viralCurrentActionResult == ViralActionResult.Flop)
                return ViralCommentTag.Fail;
            if (viralCurrentActionResult == ViralActionResult.Meme)
                return ViralCommentTag.Absurd;
            return viralSuccessStreak >= 2
                ? ViralCommentTag.Hype : ViralCommentTag.Good;
        }
        if (roll < .75f) return ViralCommentTag.Question;
        if (roll < .85f) return ViralCommentTag.Brainrot;
        if (roll < .90f) return ViralCommentTag.Chat;
        if (roll < .95f)
            return UnityEngine.Random.value < .62f
                ? ViralCommentTag.Fan : ViralCommentTag.Troll;
        if (viralRepeatedActionCount >= 3) return ViralCommentTag.Repeat;
        return viralHype >= 70f ? ViralCommentTag.Aura :
            ViralCommentTag.Absurd;
    }

    private void SpawnViralTaggedComment(ViralCommentTag tag, float delay,
        string forcedText = null, string context = null,
        float heatMultiplier = 1f,
        ViralChatMessageType chatType = ViralChatMessageType.Reaction,
        string targetResponse = "", float influence = 0f)
    {
        var pool = ViralReactionPool(tag);
        var text = forcedText;
        for (var attempt = 0; string.IsNullOrEmpty(text) && attempt < 12;
             attempt++)
        {
            var candidate = pool[UnityEngine.Random.Range(0, pool.Length)];
            if (!ViralCommentTextRecentlyUsed(candidate) || attempt == 11)
                text = candidate;
        }
        text = SanitizeViralCommentText(text);
        viralLastCommentText = text;
        viralLiveComments.Add(new ViralLiveComment
        {
            author = ViralCommentAuthors[UnityEngine.Random.Range(0,
                ViralCommentAuthors.Length)],
            text = text,
            tag = tag,
            bornAt = Time.unscaledTime + delay,
            color = ViralLiveCommentColor(chatType),
            chatType = chatType,
            targetResponse = targetResponse,
            influence = influence,
            presentationEmphasis = viralMomentInteractionState ==
                ViralMomentInteractionState.GiftRush &&
                UnityEngine.Random.value < .22f
        });
        ApplyViralChatTrend(tag, targetResponse, influence);
        CaptureViralChatCandidate(text, tag, context, heatMultiplier);
        while (viralLiveComments.Count > 12)
            viralLiveComments.RemoveAt(0);
    }

    private static string SanitizeViralCommentText(string text)
    {
        return ViralChatTextPolicy.Sanitize(text);
    }

    private void ApplyViralChatTrend(ViralCommentTag tag,
        string targetResponse = "", float influence = 0f)
    {
        if (influence > 0f && !string.IsNullOrEmpty(targetResponse))
        {
            switch (targetResponse)
            {
                case "funny":
                    viralAudienceMood.funny += influence;
                    break;
                case "skill":
                    viralAudienceMood.skill += influence;
                    break;
                case "cute":
                    viralAudienceMood.cute += influence;
                    break;
                case "interaction":
                    viralAudienceMood.interaction += influence;
                    break;
                case "hype":
                    viralAudienceMood.hype += influence;
                    break;
            }
            ClampViralAudienceMood();
            return;
        }

        switch (tag)
        {
            case ViralCommentTag.Absurd:
            case ViralCommentTag.Fail:
            case ViralCommentTag.Fall:
            case ViralCommentTag.Fall808:
                viralAudienceMood.funny += 1.2f;
                break;
            case ViralCommentTag.Good:
            case ViralCommentTag.Perfect:
            case ViralCommentTag.Aura:
                viralAudienceMood.skill += 1.1f;
                viralAudienceMood.hype += .4f;
                break;
            case ViralCommentTag.Fan:
                viralAudienceMood.cute += .9f;
                viralAudienceMood.interaction += .8f;
                break;
            case ViralCommentTag.Hype:
            case ViralCommentTag.Viral:
                viralAudienceMood.hype += 1.1f;
                break;
            case ViralCommentTag.Chat:
            case ViralCommentTag.Question:
                viralAudienceMood.interaction += .9f;
                break;
        }
        ClampViralAudienceMood();
    }

    private void CaptureViralChatCandidate(string text, ViralCommentTag tag,
        string context, float heatMultiplier)
    {
        if (viralChallengePhase != ViralChallengePhase.Live ||
            string.IsNullOrEmpty(text)) return;
        var viewersAtMoment = Mathf.Max(viralViewers, viralTargetViewers);
        var timingWeight = viralLastTimingGrade == ViralTimingGrade.Perfect
            ? 1.35f : viralLastTimingGrade == ViralTimingGrade.Good ? 1f :
                viralLastTimingGrade == ViralTimingGrade.Bad ? .88f : .80f;
        var streakWeight = 1f + Mathf.Min(.42f,
            Mathf.Max(0, viralSuccessStreak) * .025f);
        var eventWeight = Time.unscaledTime - viralLastMomentAt <= 1.35f
            ? 1f + Mathf.Clamp(viralLastMomentScore / 1800f, 0f, 2.25f)
            : 1f;
        var heat = Mathf.Max(1f, viewersAtMoment) * ViralCommentHeatWeight(tag) *
                   timingWeight * streakWeight * eventWeight * Mathf.Max(.1f,
                       heatMultiplier) * UnityEngine.Random.Range(.82f, 1.18f);
        viralChatCandidates.Add(new ViralChatCandidate
        {
            text = text,
            context = string.IsNullOrEmpty(context)
                ? ViralCurrentChatContext(tag) : context,
            heat = heat,
            successCountAtSpawn = viralPerfectCount + viralGoodCount
        });
        if (viralChatCandidates.Count > 512)
            viralChatCandidates.RemoveAt(0);
    }

    private string ViralCurrentChatContext(ViralCommentTag tag)
    {
        if (tag == ViralCommentTag.Normal ||
            tag == ViralCommentTag.Question ||
            tag == ViralCommentTag.Brainrot || tag == ViralCommentTag.Chat)
            return SettingsText("直播闲聊 · ", "LIVE CHAT · ") +
                   viralCurrentSection;
        return viralCurrentSection + " + " +
               viralLastTimingGrade.ToString().ToUpperInvariant();
    }

    private static float ViralCommentHeatWeight(ViralCommentTag tag)
    {
        switch (tag)
        {
            case ViralCommentTag.Sync: return 2.75f;
            case ViralCommentTag.SyncFail: return 2.45f;
            case ViralCommentTag.Fall808: return 3.10f;
            case ViralCommentTag.Viral: return 2.10f;
            case ViralCommentTag.Fall: return 1.90f;
            case ViralCommentTag.Perfect: return 1.55f;
            case ViralCommentTag.Absurd: return 1.35f;
            case ViralCommentTag.Hype: return 1.25f;
            case ViralCommentTag.Brainrot: return 1.15f;
            case ViralCommentTag.Aura: return 1.15f;
            case ViralCommentTag.Repeat: return 1f;
            case ViralCommentTag.Fan: return .95f;
            case ViralCommentTag.FailStreak: return .90f;
            case ViralCommentTag.Troll: return .85f;
            case ViralCommentTag.Good: return .80f;
            case ViralCommentTag.Chat: return .75f;
            case ViralCommentTag.Question: return .65f;
            case ViralCommentTag.Fail: return .65f;
            default: return .38f;
        }
    }

    private bool ViralCommentTextRecentlyUsed(string candidate)
    {
        if (candidate == viralLastCommentText) return true;
        var first = Mathf.Max(0, viralLiveComments.Count - 12);
        for (var i = first; i < viralLiveComments.Count; i++)
            if (viralLiveComments[i].text == candidate) return true;
        return false;
    }

    private string PickViralFreshComment(string[] pool)
    {
        if (pool == null || pool.Length == 0) return "";
        for (var attempt = 0; attempt < 18; attempt++)
        {
            var candidate = pool[UnityEngine.Random.Range(0, pool.Length)];
            if (!ViralCommentTextRecentlyUsed(candidate) || attempt == 17)
                return candidate;
        }
        return pool[0];
    }

    private string[] ViralReactionPool(ViralCommentTag tag)
    {
        var chinese = !UsesEnglishContent();
        switch (tag)
        {
            case ViralCommentTag.Good:
                return chinese ? ViralGoodReactionsZh : ViralGoodReactionsEn;
            case ViralCommentTag.Perfect:
                return chinese ? ViralPerfectReactionsZh :
                    ViralPerfectReactionsEn;
            case ViralCommentTag.Sync:
                return chinese ? ViralSyncReactionsZh : ViralSyncReactionsEn;
            case ViralCommentTag.SyncFail:
                return chinese ? ViralSyncFailReactionsZh :
                    ViralSyncFailReactionsEn;
            case ViralCommentTag.Hype:
                return chinese ? ViralGreatReactionsZh : ViralGreatReactionsEn;
            case ViralCommentTag.Viral:
                return chinese ? ViralPeakReactionsZh : ViralPeakReactionsEn;
            case ViralCommentTag.Fail:
                return chinese ? ViralFailReactionsZh : ViralFailReactionsEn;
            case ViralCommentTag.FailStreak:
                return chinese ? ViralFailStreakReactionsZh :
                    ViralFailStreakReactionsEn;
            case ViralCommentTag.Troll:
                return chinese ? ViralTrollReactionsZh : ViralTrollReactionsEn;
            case ViralCommentTag.Fan:
                return chinese ? ViralFanReactionsZh : ViralFanReactionsEn;
            case ViralCommentTag.Absurd:
                return chinese ? ViralFunnyReactionsZh : ViralFunnyReactionsEn;
            case ViralCommentTag.Fall:
                return chinese ? ViralFallReactionsZh : ViralFallReactionsEn;
            case ViralCommentTag.Fall808:
                return chinese ? ViralFall808ReactionsZh :
                    ViralFall808ReactionsEn;
            case ViralCommentTag.Repeat:
                return chinese ? ViralRepeatReactionsZh :
                    ViralRepeatReactionsEn;
            case ViralCommentTag.Question:
                return chinese ? ViralQuestionReactionsZh :
                    ViralQuestionReactionsEn;
            case ViralCommentTag.Brainrot:
                return chinese ? ViralBrainrotReactionsZh :
                    ViralBrainrotReactionsEn;
            case ViralCommentTag.Chat:
                return chinese ? ViralChatReactionsZh : ViralChatReactionsEn;
            case ViralCommentTag.Aura:
                return chinese ? ViralAuraReactionsZh : ViralAuraReactionsEn;
            default:
                return chinese ? ViralNormalReactionsZh :
                    ViralNormalReactionsEn;
        }
    }

    private Color ViralLiveCommentColor(ViralChatMessageType chatType)
    {
        if (chatType != ViralChatMessageType.Request &&
            chatType != ViralChatMessageType.Expectation &&
            chatType != ViralChatMessageType.Prediction)
            return Color.white;

        // Assign once on spawn, independently of the gameplay random stream.
        // Filler does not advance the palette, so consecutive clues differ.
        var color = ViralClueColors[viralClueColorIndex];
        viralClueColorIndex = (viralClueColorIndex + 1) % ViralClueColors.Length;
        return color;
    }

    private ReleaseRewardAmounts ViralCareerRewardBudget()
    {
        // The producer FEAT occupies the same progression slot as Street Story.
        var task = viralSelectedSong == ViralProducerFeatSongId ? 1 : viralSelectedSong;
        return ReleaseEconomyPolicy.LivestreamBudget(
            ViralSongScore(viralSelectedSong), task);
    }

    private void AccumulateViralCareerRewards(ViralMomentOutcome outcome,
        ViralTimingGrade grade)
    {
        var timing = grade == ViralTimingGrade.Perfect ? 1f :
            grade == ViralTimingGrade.Good ? .7f :
            grade == ViralTimingGrade.Bad ? .2f : 0f;
        var performance = Mathf.Clamp01(outcome.eventQuality / 100f) * timing;
        var card = viralMomentSelectedCard >= 0 &&
                   viralMomentSelectedCard < ViralResponseCards.Length
            ? ViralResponseCards[viralMomentSelectedCard] : null;
        var viralMove = card != null && (card.type == ViralResponseCardType.Funny ||
                                        card.type == ViralResponseCardType.Risk);
        var fanMove = card != null && card.type == ViralResponseCardType.Cute;
        viralRewardTrafficUnits += performance * (viralMove ? 1f : .85f);
        viralRewardFanUnits += performance * (fanMove ? 1f : .85f);
        viralRewardIncomeUnits += performance;
        // A missed node spends only its share of the same reputation budget.
        // Successful comedy can still trade credibility for reach.
        viralRewardStreetUnits += grade == ViralTimingGrade.Miss ? -1f :
            grade == ViralTimingGrade.Bad ? -.5f :
            performance * Mathf.Clamp(outcome.street / 120f, -1f, 1f);
        RefreshViralCareerRewards();
    }

    private void RefreshViralCareerRewards()
    {
        var budget = ViralCareerRewardBudget();
        var nodes = Mathf.Max(1, viralChallengeNodes.Count);
        // Round once after accumulation so six- and eight-node songs share
        // the same whole-stream ceiling, including small reputation rewards.
        viralLiveViralGain = Mathf.RoundToInt(budget.traffic *
            Mathf.Clamp01(viralRewardTrafficUnits / nodes));
        viralLiveFansGain = Mathf.RoundToInt(budget.fans *
            Mathf.Clamp01(viralRewardFanUnits / nodes));
        viralLiveMoneyEarned = Mathf.RoundToInt(budget.income *
            Mathf.Clamp01(viralRewardIncomeUnits / nodes));
        viralLiveStreetGain = Mathf.Clamp(Mathf.RoundToInt(budget.reputation *
            Mathf.Clamp(viralRewardStreetUnits / nodes, -1f, 1f)),
            -Mathf.Max(0, streetReputation), Mathf.Max(0, 999 - streetReputation));
        viralCurrentPopularity = ViralPopularityValue(viralLiveViralGain,
            viralLiveFansGain, viralLiveStreetGain);
    }

    private void FinishViralChallenge()
    {
        if (viralGameplayState == ViralGameplayState.Result) return;
        viralGameplayState = ViralGameplayState.Result;
        RefreshViralCareerRewards();
        var viralGain = Mathf.Max(0, viralLiveViralGain);
        var fansGain = Mathf.Max(0, viralLiveFansGain + viralGiftRushFansGain);
        var moneyEarned = Mathf.Max(0, viralLiveMoneyEarned);
        var streetGain = viralLiveStreetGain;
        var budget = ViralCareerRewardBudget();
        var type = viralGain >= budget.traffic * .8f || viralBestMomentValue >= 1500
            ? "VIRAL" : moneyEarned >= budget.income * .45f ? "COOL" : "FLOP";
        var popularityGain = ViralPopularityValue(viralGain, fansGain,
                                 streetGain) - viralStartingPopularity;
        var topChat = BuildViralTopChatMoments();

        internetTraffic = Mathf.Max(0, internetTraffic + viralGain);
        fans = Mathf.Max(0, fans + fansGain);
        cash = Mathf.Max(0, cash + moneyEarned + viralGiftRushIncome);
        // Legacy streams could exceed 999. Stop further gains there without
        // silently deleting old reputation as part of this settlement.
        streetReputation = Mathf.Max(0, streetReputation + streetGain);
        viralChallengeRecord = new ViralChallengeRecord
        {
            songId = viralSelectedSong,
            musicFileId = viralSelectedMusicFileId ?? "",
            influencerId = "KID VIRAL",
            selectedActions = (int[])viralSelectedActions.Clone(),
            challengeType = type,
            startingViewers = viralStartingViewers,
            peakViewers = viralPeakViewers,
            viralGain = viralGain,
            fansGain = fansGain,
            moneyEarned = moneyEarned,
            giftRushCount = viralGiftRushCount,
            giftIncome = viralGiftRushIncome,
            giftFansGain = viralGiftRushFansGain,
            streetCredGain = streetGain,
            comboId = viralCurrentCombo ?? "",
            perfectCount = viralPerfectCount,
            goodCount = viralGoodCount,
            badCount = viralBadCount,
            missCount = viralMissCount,
            popularityGain = popularityGain,
            peakHypeChain = viralPeakHypeChain,
            bestMomentScore = viralBestMomentValue,
            bestMoment = string.IsNullOrEmpty(viralBestMoment)
                ? SettingsText("没有抓住明显的节奏点", "NO CLEAR BEAT MOMENT")
                : viralBestMoment,
            topChat = topChat,
            audienceProfile = currentLiveAudienceProfile == null
                ? new CurrentLiveAudienceProfile()
                : currentLiveAudienceProfile.Clone()
        };
        internetChallengeContactUnread = false;
#if UNITY_EDITOR
        internetChallengeDebugInviteUnread = false;
#endif
        viralChallengePhase = ViralChallengePhase.Results;
        UnlockEmoBoyAfterStream();
        StopViralChallengeAudio();
        SaveCareerProgress();
    }

    private ViralChatMoment[] BuildViralTopChatMoments()
    {
        var ranked = new List<ViralChatMoment>();
        var finalSuccessCount = viralPerfectCount + viralGoodCount;
        for (var i = 0; i < viralChatCandidates.Count; i++)
        {
            var candidate = viralChatCandidates[i];
            if (candidate == null || string.IsNullOrEmpty(candidate.text))
                continue;
            var laterSuccesses = Mathf.Max(0, finalSuccessCount -
                candidate.successCountAtSpawn);
            var followThrough = 1f + Mathf.Min(.55f, laterSuccesses * .035f);
            var likes = Mathf.Clamp(Mathf.RoundToInt(candidate.heat *
                followThrough), 1, 9999999);
            ViralChatMoment duplicate = null;
            for (var item = 0; item < ranked.Count; item++)
                if (ranked[item].text == candidate.text)
                {
                    duplicate = ranked[item];
                    break;
                }
            if (duplicate != null)
            {
                var previous = duplicate.likes;
                duplicate.likes = Mathf.Max(previous, likes) +
                                  Mathf.Min(previous, likes) / 8;
                if (likes >= previous) duplicate.context = candidate.context;
                continue;
            }
            ranked.Add(new ViralChatMoment
            {
                text = candidate.text,
                context = candidate.context,
                likes = likes
            });
        }
        ranked.Sort((left, right) => right.likes.CompareTo(left.likes));
        var count = Mathf.Min(10, ranked.Count);
        var result = new ViralChatMoment[count];
        for (var i = 0; i < count; i++) result[i] = ranked[i].Clone();
        return result;
    }

    private ViralActionResult EvaluateViralAction(int song, int action,
        int previousAction)
    {
        if (action < 0 || action >= ViralActions.Length)
            return ViralActionResult.Flop;
        var mood = ViralSongMoodAt(song);
        var move = ViralActions[action];
        var coolScore = move.cool * (mood.cool + 2) +
                        move.aggressive * mood.aggressive +
                        move.weird * mood.weird + move.cute * mood.cute;
        var contrastScore = move.cute * mood.aggressive +
                            move.funny * mood.aggressive +
                            move.aggressive * mood.cute +
                            move.weird * mood.cool + move.funny * 2;
        if (previousAction >= 0 && previousAction < ViralActions.Length)
        {
            var previous = ViralActions[previousAction];
            if (previous.category != move.category) contrastScore += 2;
            if (previous.category == move.category && move.cool > 1)
                coolScore += 3;
        }
        if (contrastScore >= 17 && move.funny + move.weird + move.cute >= 3)
            return ViralActionResult.Meme;
        if (coolScore >= 17)
            return ViralActionResult.Cool;
        return ViralActionResult.Flop;
    }

    private ViralSongMood ViralSongMoodAt(int task)
    {
        if (task == ViralProducerFeatSongId)
            return new ViralSongMood
            {
                cool = 5, aggressive = 4, weird = 2, cute = 0
            };
        switch (Mathf.Clamp(task, 0, 9))
        {
            case 0: return new ViralSongMood { cool = 3, aggressive = 5 };
            case 1: return new ViralSongMood { cool = 4, aggressive = 3,
                weird = 1 };
            case 2: return new ViralSongMood { cool = 3, aggressive = 2,
                weird = 3, cute = 1 };
            case 3: return new ViralSongMood { cool = 2, aggressive = 1,
                weird = 1, cute = 3 };
            case 4: return new ViralSongMood { cool = 5, aggressive = 2,
                weird = 2 };
            default: return new ViralSongMood { cool = 2, aggressive = 2,
                weird = 2, cute = 2 };
        }
    }

    private ViralComboDefinition ActiveViralCombo()
    {
        foreach (var combo in ViralCombos)
        {
            var match = true;
            for (var slot = 0; slot < viralSelectedActions.Length; slot++)
                if (viralSelectedActions[slot] != combo.actions[slot])
                    match = false;
            if (match) return combo;
        }
        return null;
    }

    private ViralPrediction PredictViralChallenge()
    {
        var cool = 0;
        var meme = 0;
        var flop = 0;
        for (var slot = 0; slot < viralSelectedActions.Length; slot++)
        {
            if (viralSelectedActions[slot] < 0) continue;
            var result = EvaluateViralAction(viralSelectedSong,
                viralSelectedActions[slot],
                slot > 0 ? viralSelectedActions[slot - 1] : -1);
            if (result == ViralActionResult.Cool) cool++;
            else if (result == ViralActionResult.Meme) meme++;
            else flop++;
        }

        var combo = ActiveViralCombo();
        var type = combo != null
            ? combo.result
            : meme >= 2 ? "MEME" : cool >= 2 ? "COOL" : "FLOP";
        return new ViralPrediction
        {
            type = type,
            comboId = combo == null ? "" : combo.id,
            viral = Mathf.Clamp(18 + meme * 23 + cool * 12 - flop * 8 +
                                (combo != null ? 18 : 0), 4, 96),
            fans = Mathf.Clamp(20 + meme * 15 + cool * 13 - flop * 6 +
                               (combo != null ? 10 : 0), 5, 90),
            street = Mathf.Clamp(45 + cool * 16 - meme * 10 - flop * 13 +
                                 (combo != null && combo.result == "COOL"
                                     ? 15 : 0), 5, 92)
        };
    }

    private int ChallengeSongPopularity(int task)
    {
        if (task == ViralProducerFeatSongId)
            return Mathf.Max(0, producerFeatArchiveInternetTraffic);
        if (task < 0 || task >= completedTaskInternetTraffic.Length) return 0;
        return Mathf.Max(0, completedTaskInternetTraffic[task]);
    }

    private int ViralSongScore(int song)
    {
        if (song == ViralProducerFeatSongId)
            return Mathf.Max(0, producerFeatArchiveScore);
        return song >= 0 && song < completedTaskScores.Length
            ? Mathf.Max(0, completedTaskScores[song]) : 0;
    }

    private string ViralSongTitle(int song)
    {
        var selectedRelease = SelectedPublishedSongForViralChallenge(song);
        var selectedTitle = PublishedSongDisplayTitle(selectedRelease);
        if (!string.IsNullOrWhiteSpace(selectedTitle)) return selectedTitle;

        var stored = song == ViralProducerFeatSongId
            ? producerFeatArchiveSongTitle
            : song >= 0 && song < completedTaskSongTitles.Length
                ? completedTaskSongTitles[song] : "";
        if (!string.IsNullOrWhiteSpace(stored)) return stored;

        var released = FindPublishedSongForViralChallenge(song);
        var publishedTitle = PublishedSongDisplayTitle(released);
        if (!string.IsNullOrWhiteSpace(publishedTitle))
        {
            if (song == ViralProducerFeatSongId)
                producerFeatArchiveSongTitle = publishedTitle;
            else if (song >= 0 && song < completedTaskSongTitles.Length)
                completedTaskSongTitles[song] = publishedTitle;
            return publishedTitle;
        }

        return song == ViralProducerFeatSongId
            ? "FEAT // BASEMENT CHROME"
            : song == 0 ? "Still Alive" : BriefTitleAt(song);
    }

    private static string PublishedSongDisplayTitle(MusicFileData song)
    {
        if (song == null || string.IsNullOrWhiteSpace(song.displayName))
            return "";
        var title = Path.GetFileNameWithoutExtension(song.displayName).Trim();
        return string.IsNullOrWhiteSpace(title) ? song.displayName.Trim() : title;
    }

    private MusicFileData FindPublishedSongForViralChallenge(int song)
    {
        EnsureFirstChapterMusicLibrary();
        var selected = SelectedPublishedSongForViralChallenge(song);
        if (selected != null) return selected;
        var releaseOrder = modularRoomController == null ||
                           modularRoomController.CurrentState == null
            ? null
            : modularRoomController.CurrentState.releasedSongIds;
        if (releaseOrder != null)
            for (var index = 0; index < releaseOrder.Length; index++)
            {
                var candidate = FindMusicFile(releaseOrder[index]);
                if (PublishedSongMatchesViralSlot(candidate, song))
                    return candidate;
            }

        for (var index = firstChapterMusicLibrary.Count - 1; index >= 0;
             index--)
        {
            var candidate = firstChapterMusicLibrary[index];
            if (PublishedSongMatchesViralSlot(candidate, song))
                return candidate;
        }

        // TRACK 05 may be an instrumental and therefore has no lyric task
        // ancestry in older saves. It is the last authored chapter-one release,
        // so use the newest otherwise-unassigned task master as migration data.
        if (song == 4)
            for (var index = firstChapterMusicLibrary.Count - 1; index >= 0;
                 index--)
            {
                var candidate = firstChapterMusicLibrary[index];
                if (candidate == null || !candidate.hasBeenReleased ||
                    candidate.type != MusicFileType.FullMix ||
                    ResolveMusicFileLyricTaskIndex(candidate) >= 0 ||
                    PublishedSongUsesProducerFeatBeat(candidate))
                    continue;
                return candidate;
            }
        return null;
    }

    private MusicFileData SelectedPublishedSongForViralChallenge(int song)
    {
        if (song != viralSelectedSong ||
            string.IsNullOrEmpty(viralSelectedMusicFileId)) return null;
        var selected = FindMusicFile(viralSelectedMusicFileId);
        return StudioShelfIsReleasedSong(selected) ? selected : null;
    }

    private bool PublishedSongMatchesViralSlot(MusicFileData candidate,
        int song)
    {
        if (candidate == null || !candidate.hasBeenReleased ||
            candidate.type != MusicFileType.FullMix)
            return false;
        return song == ViralProducerFeatSongId
            ? PublishedSongUsesProducerFeatBeat(candidate)
            : ResolveMusicFileLyricTaskIndex(candidate) == song;
    }

    private bool PublishedSongUsesProducerFeatBeat(MusicFileData candidate)
    {
        return MusicFileProvenancePolicy.CollectSources(
            new[] { candidate }, FindMusicFile).Contains(
            MusicFileProvenancePolicy.ProducerFeatBeatId);
    }

    private AudioClip ViralSongBeatClip(int song)
    {
        var selectedRelease = SelectedPublishedSongForViralChallenge(song);
        if (selectedRelease != null && selectedRelease.clip != null)
            return selectedRelease.clip;
        if (song == ViralProducerFeatSongId)
            return producerFeatArchiveBeatClip != null
                ? producerFeatArchiveBeatClip : producerFeatBeatClip;
        return song >= 0 && song < completedTaskBeatClips.Length
            ? completedTaskBeatClips[song] : null;
    }

    private AudioClip ViralSongVocalClip(int song)
    {
        var selectedRelease = SelectedPublishedSongForViralChallenge(song);
        if (selectedRelease != null && selectedRelease.clip != null)
            return null;
        if (song == ViralProducerFeatSongId)
            return producerFeatArchiveVocalClip;
        return song >= 0 && song < completedTaskVocalClips.Length
            ? completedTaskVocalClips[song] : null;
    }

    private float ViralSongVocalOffset(int song)
    {
        var selectedRelease = SelectedPublishedSongForViralChallenge(song);
        if (selectedRelease != null && selectedRelease.clip != null)
            return 0f;
        if (song == ViralProducerFeatSongId)
            return producerFeatArchiveVocalOffset;
        return song >= 0 && song < completedTaskVocalOffsets.Length
            ? completedTaskVocalOffsets[song] : 0f;
    }

    private string ViralSongGenre(int task)
    {
        if (task == ViralProducerFeatSongId) return "Industrial Trap";
        switch (task)
        {
            case 0: return "Dark Drill";
            case 1: return "Boom Bap";
            case 2: return "Hyperpop";
            case 3: return "Melodic Trap";
            case 4: return "Minimal Trap";
            default: return "Underground Rap";
        }
    }

    private string ViralSongMoodLabel(int task)
    {
        if (task == ViralProducerFeatSongId)
            return SettingsText("冷硬 / 合作", "COLD / COLLAB");
        switch (task)
        {
            case 0: return SettingsText("黑暗 / 凶狠", "DARK / AGGRESSIVE");
            case 1: return SettingsText("街头 / 冷静", "STREET / COOL");
            case 2: return SettingsText("能量 / 怪诞", "ENERGETIC / WEIRD");
            case 3: return SettingsText("忧郁 / 柔软", "SAD / SOFT");
            case 4: return SettingsText("克制 / 冷酷", "MINIMAL / COLD");
            default: return SettingsText("地下 / 实验", "UNDERGROUND / EXPERIMENTAL");
        }
    }

    private static string ViralCompactNumber(int value)
    {
        if (value >= 1000000) return (value / 1000000f).ToString("0.0") + "M";
        if (value >= 1000) return (value / 1000f).ToString("0.0") + "K";
        return value.ToString("N0");
    }

    private void DrawViralChallenge()
    {
        HandleViralLiveGuideInput(Event.current);
        DrawViralChallengeBackdrop();
        if (viralChallengePhase == ViralChallengePhase.Live)
            DrawViralChallengeLive();
        else
            DrawViralChallengeSetup();
    }

    private void DrawViralChallengeBackdrop()
    {
        GUI.color = new Color(.015f, .012f, .025f);
        GUI.DrawTexture(new Rect(0f, 0f, 1180f, 760f), whiteTexture);
        var backdropTexture = viralChallengeRoomTexture != null
            ? viralChallengeRoomTexture
            : internetStudioTexture;
        if (backdropTexture != null)
        {
            GUI.color = new Color(.68f, .58f, .76f, .44f);
            GUI.DrawTexture(new Rect(0f, 0f, 1180f, 760f),
                backdropTexture, ScaleMode.ScaleAndCrop);
        }
        GUI.color = new Color(.006f, .004f, .013f, .72f);
        GUI.DrawTexture(new Rect(0f, 0f, 1180f, 760f), whiteTexture);
        GUI.color = Color.white;
    }

    private void DrawViralChallengeHeader(bool showBack = true)
    {
        GUI.color = new Color(.025f, .021f, .040f, .96f);
        GUI.DrawTexture(new Rect(0f, 0f, 1180f, 72f), whiteTexture);
        GUI.color = beatLavender;
        GUI.DrawTexture(new Rect(0f, 70f, 1180f, 2f), whiteTexture);
        GUI.color = Color.white;

        if (showBack)
        {
            var back = new Rect(16f, 14f, 52f, 42f);
            DrawViralButton(back, "<", true, true);
            if (UiButton(back, GUIContent.none, GUIStyle.none))
                ExitViralChallenge();
        }
        var title = new GUIStyle(titleStyle)
        {
            fontSize = 25,
            alignment = TextAnchor.MiddleLeft,
            padding = new RectOffset(0, 0, 0, 0),
            wordWrap = false,
            clipping = TextClipping.Clip
        };
        GUI.Label(new Rect(82f, 7f, 470f, 36f),
            viralChallengePhase == ViralChallengePhase.Setup
                ? SettingsText("直播音乐选择", "LIVE MUSIC SELECT")
                : SettingsText("网红合作", "INFLUENCER CHALLENGE"), title);
        var tiny = new GUIStyle(phoneNavStyle)
        {
            fontSize = 10,
            alignment = TextAnchor.MiddleLeft
        };
        GUI.color = beatLavender;
        GUI.Label(new Rect(84f, 44f, 460f, 17f),
            (viralChallengePhase == ViralChallengePhase.Setup
                ? "PREVIEW CHAT // " : "VIRAL CHALLENGE // ") +
            PublisherName(InternetChallengeContactIndex), tiny);
        GUI.color = Color.white;

        var live = viralChallengePhase == ViralChallengePhase.Live;
        var shownFans = fans + (live ? Mathf.Max(0, viralLiveFansGain) : 0);
        var shownStreet = streetReputation +
                          (live ? viralLiveStreetGain : 0);
        var shownViral = internetTraffic +
                         (live ? Mathf.Max(0, viralLiveViralGain) : 0);
        if (live)
        {
            DrawViralHeaderStat(new Rect(716f, 10f, 142f, 50f),
                SettingsText("当前观看", "VIEWERS"),
                ViralCompactNumber(viralViewers), beatIce);
            DrawViralHeaderStat(new Rect(864f, 10f, 142f, 50f),
                "HYPE", Mathf.RoundToInt(viralHype) + "%", beatRose);
            DrawViralHeaderStat(new Rect(1012f, 10f, 152f, 50f),
                "HYPE CHAIN", viralSuccessStreak > 1
                    ? "×" + viralSuccessStreak : "—", acid);
        }
        else
        {
            DrawViralHeaderStat(new Rect(760f, 10f, 122f, 50f),
                SettingsText("粉丝", "FANS"), ViralCompactNumber(shownFans),
                beatIce);
            DrawViralHeaderStat(new Rect(888f, 10f, 128f, 50f),
                SettingsText("街头声望", "STREET CRED"),
                shownStreet.ToString(), acid);
            DrawViralHeaderStat(new Rect(1022f, 10f, 142f, 50f),
                SettingsText("互联网流量", "VIRAL"),
                ViralCompactNumber(shownViral), beatRose);
        }
    }

    private string ViralHypeBandLabel(ViralHypeBand band)
    {
        switch (band)
        {
            case ViralHypeBand.Cold:
                return SettingsText("冷场", "COOLING");
            case ViralHypeBand.Hot:
                return SettingsText("升温", "MOVING FAST");
            case ViralHypeBand.Viral:
                return SettingsText("爆炸前夕", "ABOUT TO BLOW");
            default:
                return SettingsText("蓄势", "BUILDING");
        }
    }

    private void DrawViralHeaderStat(Rect rect, string label, string value,
        Color color)
    {
        GUI.color = new Color(.045f, .038f, .065f, .94f);
        GUI.DrawTexture(rect, whiteTexture);
        GUI.color = color;
        GUI.DrawTexture(new Rect(rect.x, rect.y, 3f, rect.height), whiteTexture);
        var labelStyle = new GUIStyle(phoneNavStyle)
        {
            fontSize = 10,
            alignment = TextAnchor.MiddleLeft,
            padding = new RectOffset(0, 0, 0, 0),
            margin = new RectOffset(0, 0, 0, 0),
            clipping = TextClipping.Overflow,
            wordWrap = false,
            normal = { textColor = new Color(.72f, .70f, .76f) }
        };
        var valueStyle = new GUIStyle(subtitleStyle)
        {
            fontSize = 17,
            alignment = TextAnchor.MiddleLeft,
            padding = new RectOffset(0, 0, 0, 0),
            margin = new RectOffset(0, 0, 0, 0),
            clipping = TextClipping.Overflow,
            wordWrap = false,
            normal = { textColor = Color.white }
        };
        GUI.color = Color.white;
        GUI.Label(new Rect(rect.x + 10f, rect.y + 3f, rect.width - 14f, 19f),
            label, labelStyle);
        GUI.Label(new Rect(rect.x + 10f, rect.y + 21f,
                rect.width - 14f, 26f),
            value, valueStyle);
    }

    private void DrawViralChallengeSetup()
    {
        DrawViralChallengeHeader();
        DrawViralSongPicker(new Rect(14f, 84f, 264f, 660f));
        DrawViralSetupCenter(new Rect(290f, 84f, 576f, 660f));
        DrawViralPredictionPanel(new Rect(878f, 84f, 288f, 660f));
    }

    private void DrawViralSongPicker(Rect panel)
    {
        DrawViralPanel(panel, new Color(.022f, .018f, .034f, .96f),
            new Color(.20f, .15f, .27f));
        var head = new GUIStyle(subtitleStyle)
        {
            fontSize = 15,
            alignment = TextAnchor.MiddleLeft,
            normal = { textColor = new Color(.86f, .84f, .90f) }
        };
        GUI.Label(new Rect(panel.x + 14f, panel.y + 10f,
            panel.width - 28f, 28f),
            SettingsText("选择一首已发布的歌", "CHOOSE A RELEASED SONG"), head);
        var songs = ViralReleasedSongsNewestFirst();
        var legacySlots = new List<int>();
        // Saves from before the persistent music library only have task audio
        // archives. Keep those usable when no released masters can be restored.
        if (songs.Count == 0)
        {
            var featDrawn = false;
            var producerFeatAvailable = ViralProducerFeatSongIsAvailable();
            for (var task = 0;
                 task < completedTasks.Length && task < briefs.Length; task++)
            {
                if (!completedTasks[task]) continue;
                legacySlots.Add(task);
                if (task != 1 || !producerFeatAvailable) continue;
                legacySlots.Add(ViralProducerFeatSongId);
                featDrawn = true;
            }
            if (producerFeatAvailable && !featDrawn)
                legacySlots.Add(ViralProducerFeatSongId);
        }

        var released = songs.Count + legacySlots.Count;
        var infoTop = panel.yMax - 128f;
        var viewport = new Rect(panel.x + 8f, panel.y + 44f,
            panel.width - 16f, infoTop - panel.y - 52f);
        if (released > 0)
        {
            const float rowHeight = 66f;
            var contentHeight = Mathf.Max(viewport.height,
                released * rowHeight);
            var content = new Rect(0f, 0f, viewport.width - 16f,
                contentHeight);
            viralSongPickerScroll = BeginFunctionalVerticalScrollView(
                viewport, viralSongPickerScroll, content);
            var row = 0;
            for (var index = 0; index < songs.Count; index++, row++)
                DrawViralSongCard(new Rect(2f, row * rowHeight,
                    content.width - 4f, 60f), songs[index], index);
            for (var index = 0; index < legacySlots.Count; index++, row++)
                DrawViralSongCard(new Rect(2f, row * rowHeight,
                    content.width - 4f, 60f), legacySlots[index]);
            EndFunctionalVerticalScrollView(viewport,
                ref viralSongPickerScroll, contentHeight);
        }
        if (released == 0)
        {
            GUI.color = beatLavender;
            GUI.Label(new Rect(panel.x + 18f, panel.y + 88f,
                    panel.width - 36f, 90f),
                SettingsText("还没有可以参加 Challenge 的发行作品。",
                    "NO RELEASED TRACKS ARE READY FOR A CHALLENGE."),
                bodyStyle);
            GUI.color = Color.white;
        }

        if (viralSelectedSong >= 0)
        {
            var info = new Rect(panel.x + 10f, panel.yMax - 128f,
                panel.width - 20f, 116f);
            DrawViralPanel(info, new Color(.030f, .025f, .046f),
                new Color(.16f, .12f, .22f));
            GUI.color = beatLavender;
            GUI.Label(new Rect(info.x + 12f, info.y + 8f,
                    info.width - 24f, 20f),
                SettingsText("歌曲信息", "SONG INFO"), phoneNavStyle);
            GUI.color = Color.white;
            var infoStyle = new GUIStyle(smallStyle) { fontSize = 12 };
            GUI.Label(new Rect(info.x + 12f, info.y + 32f,
                info.width - 24f, 74f),
                SettingsText(
                    "数值已隐藏。可以试听并观察观众分歧，也可以直接开播。",
                    "STATS HIDDEN. PREVIEW THE ROOM OR GO LIVE RIGHT AWAY."),
                infoStyle);
        }
    }

    private void DrawViralSongCard(Rect rect, int task)
    {
        DrawViralSongCard(rect, task, null, task);
    }

    private void DrawViralSongCard(Rect rect, MusicFileData song,
        int colorIndex)
    {
        DrawViralSongCard(rect, ViralSongSlotForPublishedSong(song), song,
            colorIndex);
    }

    private void DrawViralSongCard(Rect rect, int task,
        MusicFileData publishedSong, int colorIndex)
    {
        var interactive = viralChallengePhase == ViralChallengePhase.Setup;
        var publishedId = publishedSong == null
            ? "" : publishedSong.id ?? "";
        var selected = publishedSong == null
            ? viralSelectedSong == task &&
              string.IsNullOrEmpty(viralSelectedMusicFileId)
            : string.Equals(viralSelectedMusicFileId, publishedId,
                StringComparison.Ordinal);
        var hovered = rect.Contains(Event.current.mousePosition);
        DrawViralRoundedPanel(rect,
            selected ? new Color(.19f, .055f, .34f, .98f) :
            hovered ? new Color(.075f, .055f, .100f, .98f) :
                new Color(.036f, .030f, .052f, .98f),
            selected ? beatLavender : new Color(.12f, .10f, .16f));
        var accent = task == ViralProducerFeatSongId
            ? new Color(1f, .68f, .18f)
            : beatColors[Mathf.Abs(colorIndex) % beatColors.Length];
        GUI.color = accent;
        GUI.DrawTexture(new Rect(rect.x + 3f, rect.y + 3f, 4f,
            rect.height - 6f), whiteTexture);
        var nameStyle = new GUIStyle(subtitleStyle)
        {
            fontSize = 14,
            alignment = TextAnchor.UpperLeft,
            clipping = TextClipping.Clip,
            wordWrap = false,
            padding = new RectOffset(0, 0, 0, 0),
            normal = { textColor = Color.white }
        };
        GUI.color = Color.white;
        GUI.Label(new Rect(rect.x + 16f, rect.y + 7f,
            rect.width - 62f, 22f), publishedSong == null
                ? ViralSongTitle(task)
                : PublishedSongDisplayTitle(publishedSong),
            nameStyle);
        var traffic = ChallengeSongPopularity(task);
        var iconStyle = new GUIStyle(phoneNavStyle)
        {
            fontSize = 22,
            alignment = TextAnchor.MiddleLeft,
            padding = new RectOffset(0, 0, 0, 0),
            normal = { textColor = new Color(1f, .40f, .16f) }
        };
        var trafficStyle = new GUIStyle(phoneNavStyle)
        {
            fontSize = 13,
            alignment = TextAnchor.MiddleLeft,
            normal = { textColor = new Color(.72f, .66f, .76f) }
        };
        GUI.color = Color.white;
        GUI.Label(new Rect(rect.x + 14f, rect.y + 27f, 28f, 27f),
            "🔥", iconStyle);
        GUI.Label(new Rect(rect.x + 43f, rect.y + 31f,
            rect.width - 88f, 20f),
            traffic > 0 ? ViralCompactNumber(traffic) : "—", trafficStyle);
        GUI.color = Color.white;
        if (hovered && interactive) UseHandCursor(rect);
        var play = new Rect(rect.xMax - 49f, rect.y + 10f, 40f, 40f);
        var selectionHitRect = selected
            ? new Rect(rect.x, rect.y, rect.width - 55f, rect.height)
            : rect;
        if (interactive && UiButton(selectionHitRect, GUIContent.none,
                GUIStyle.none))
        {
            if (publishedSong == null) SelectViralSongAndPreview(task);
            else SelectViralSongAndPreview(publishedSong);
        }
        if (selected)
        {
            DrawViralSongPlayButton(play,
                archivedTaskPlaybackTask == task &&
                string.Equals(viralPreviewPlaybackMusicFileId, publishedId,
                    StringComparison.Ordinal), interactive);
            if (interactive && UiButton(play, GUIContent.none,
                    GUIStyle.none))
            {
                if (archivedTaskPlaybackTask == task &&
                    string.Equals(viralPreviewPlaybackMusicFileId, publishedId,
                        StringComparison.Ordinal))
                    StopArchivedTaskPlayback();
                else if (publishedSong == null)
                    SelectViralSongAndPreview(task);
                else SelectViralSongAndPreview(publishedSong);
            }
        }
    }

    private void DrawViralSongPlayButton(Rect rect, bool playing,
        bool interactive)
    {
        EnsureViralSongCardTextures();
        var hovered = interactive && rect.Contains(Event.current.mousePosition);
        GUI.color = !interactive ? new Color(.5f, .48f, .54f) :
            hovered ? beatRose : Color.white;
        GUI.DrawTexture(rect,
            playing ? viralStopButtonTexture : viralPlayButtonTexture,
            ScaleMode.StretchToFill, true);
        GUI.color = Color.white;
        if (hovered) UseHandCursor(rect);
    }

    private void DrawViralRoundedPanel(Rect rect, Color fill, Color border)
    {
        EnsureViralSongCardTextures();
        GUI.color = border;
        GUI.Box(rect, GUIContent.none, viralRoundedOuterStyle);
        GUI.color = fill;
        GUI.Box(new Rect(rect.x + 2f, rect.y + 2f,
            rect.width - 4f, rect.height - 4f), GUIContent.none,
            viralRoundedInnerStyle);
        GUI.color = Color.white;
    }

    private void EnsureViralSongCardTextures()
    {
        if (viralRoundedOuterMaskTexture == null)
            viralRoundedOuterMaskTexture = BuildViralRoundedMaskTexture(32,
                9f, "Viral rounded card outer mask");
        if (viralRoundedInnerMaskTexture == null)
            viralRoundedInnerMaskTexture = BuildViralRoundedMaskTexture(32,
                7f, "Viral rounded card inner mask");
        if (viralCircleMaskTexture == null)
            viralCircleMaskTexture = BuildViralRoundedMaskTexture(32, 16f,
                "Viral circle mask");
        if (viralHitRingTexture == null)
            viralHitRingTexture = BuildViralHitRingTexture();
        if (viralPlayButtonTexture == null)
            viralPlayButtonTexture = BuildViralPlaybackButtonTexture(false);
        if (viralStopButtonTexture == null)
            viralStopButtonTexture = BuildViralPlaybackButtonTexture(true);
        if (viralRoundedOuterStyle == null ||
            viralRoundedOuterStyle.normal.background == null)
            viralRoundedOuterStyle = new GUIStyle
        {
            normal = { background = viralRoundedOuterMaskTexture },
            border = new RectOffset(10, 10, 10, 10)
        };
        if (viralRoundedInnerStyle == null ||
            viralRoundedInnerStyle.normal.background == null)
            viralRoundedInnerStyle = new GUIStyle
        {
            normal = { background = viralRoundedInnerMaskTexture },
            border = new RectOffset(8, 8, 8, 8)
        };
    }

    private static Texture2D BuildViralRoundedMaskTexture(int size,
        float radius, string textureName)
    {
        const int samples = 4;
        var pixels = new Color32[size * size];
        for (var y = 0; y < size; y++)
        for (var x = 0; x < size; x++)
        {
            var covered = 0;
            for (var sy = 0; sy < samples; sy++)
            for (var sx = 0; sx < samples; sx++)
            {
                var px = x + (sx + .5f) / samples;
                var py = y + (sy + .5f) / samples;
                var nearestX = Mathf.Clamp(px, radius, size - radius);
                var nearestY = Mathf.Clamp(py, radius, size - radius);
                var dx = px - nearestX;
                var dy = py - nearestY;
                if (dx * dx + dy * dy <= radius * radius) covered++;
            }
            pixels[y * size + x] = new Color32(255, 255, 255,
                (byte)Mathf.RoundToInt(255f * covered / (samples * samples)));
        }
        var texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
        {
            name = textureName,
            filterMode = FilterMode.Bilinear,
            wrapMode = TextureWrapMode.Clamp
        };
        texture.SetPixels32(pixels);
        texture.Apply(false, true);
        return texture;
    }

    private static Texture2D BuildViralPlaybackButtonTexture(bool stop)
    {
        const int size = 64;
        const int samples = 4;
        const float center = size * .5f;
        const float radius = 28f;
        const float thickness = 3.25f;
        var pixels = new Color32[size * size];
        for (var y = 0; y < size; y++)
        for (var x = 0; x < size; x++)
        {
            var covered = 0;
            for (var sy = 0; sy < samples; sy++)
            for (var sx = 0; sx < samples; sx++)
            {
                var px = x + (sx + .5f) / samples - center;
                var py = y + (sy + .5f) / samples - center;
                var distance = Mathf.Sqrt(px * px + py * py);
                var ring = distance <= radius &&
                           distance >= radius - thickness;
                var glyph = stop
                    ? Mathf.Abs(px) <= 7f && Mathf.Abs(py) <= 7f
                    : px >= -7f && px <= 12f &&
                      Mathf.Abs(py) <= 11f * (12f - px) / 19f;
                if (ring || glyph) covered++;
            }
            pixels[y * size + x] = new Color32(255, 255, 255,
                (byte)Mathf.RoundToInt(255f * covered / (samples * samples)));
        }
        var texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
        {
            name = stop ? "Viral stop button" : "Viral play button",
            filterMode = FilterMode.Bilinear,
            wrapMode = TextureWrapMode.Clamp
        };
        texture.SetPixels32(pixels);
        texture.Apply(false, true);
        return texture;
    }

    private static Texture2D BuildViralHitRingTexture()
    {
        const int size = 64;
        const int samples = 4;
        const float center = size * .5f;
        const float outerRadius = 29f;
        const float innerRadius = 24.5f;
        var pixels = new Color32[size * size];
        for (var y = 0; y < size; y++)
        for (var x = 0; x < size; x++)
        {
            var covered = 0;
            for (var sy = 0; sy < samples; sy++)
            for (var sx = 0; sx < samples; sx++)
            {
                var px = x + (sx + .5f) / samples - center;
                var py = y + (sy + .5f) / samples - center;
                var distance = Mathf.Sqrt(px * px + py * py);
                if (distance <= outerRadius && distance >= innerRadius)
                    covered++;
            }
            pixels[y * size + x] = new Color32(255, 255, 255,
                (byte)Mathf.RoundToInt(255f * covered / (samples * samples)));
        }
        var texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
        {
            name = "Viral hit feedback ring",
            filterMode = FilterMode.Point,
            wrapMode = TextureWrapMode.Clamp
        };
        texture.SetPixels32(pixels);
        texture.Apply(false, true);
        return texture;
    }

    private void DisposeViralSongCardTextures()
    {
        if (viralRoundedOuterMaskTexture != null)
            Destroy(viralRoundedOuterMaskTexture);
        if (viralRoundedInnerMaskTexture != null)
            Destroy(viralRoundedInnerMaskTexture);
        if (viralCircleMaskTexture != null) Destroy(viralCircleMaskTexture);
        if (viralHitRingTexture != null) Destroy(viralHitRingTexture);
        if (viralPlayButtonTexture != null) Destroy(viralPlayButtonTexture);
        if (viralStopButtonTexture != null) Destroy(viralStopButtonTexture);
        viralRoundedOuterMaskTexture = null;
        viralRoundedInnerMaskTexture = null;
        viralCircleMaskTexture = null;
        viralHitRingTexture = null;
        viralPlayButtonTexture = null;
        viralStopButtonTexture = null;
        viralRoundedOuterStyle = null;
        viralRoundedInnerStyle = null;
    }

    private void DrawViralSongCover(Rect rect, int task)
    {
        GUI.color = beatColors[task % beatColors.Length];
        GUI.DrawTexture(rect, whiteTexture);
        var inset = new Rect(rect.x + 3f, rect.y + 3f,
            rect.width - 6f, rect.height - 6f);
        GUI.color = Color.white;
        if (releaseCommentAvatarsTexture != null)
        {
            const int columns = 3;
            const int rows = 3;
            var index = (task * 2 + 1) % (columns * rows);
            var column = index % columns;
            var row = index / columns;
            var uv = new Rect(column / (float)columns,
                1f - (row + 1f) / rows, 1f / columns, 1f / rows);
            GUI.DrawTextureWithTexCoords(inset, releaseCommentAvatarsTexture,
                uv, true);
        }
        else
        {
            GUI.color = new Color(.018f, .012f, .026f, .82f);
            GUI.DrawTexture(inset, whiteTexture);
            var number = new GUIStyle(titleStyle)
            {
                fontSize = 16,
                alignment = TextAnchor.MiddleCenter,
                normal = { textColor = Color.white }
            };
            GUI.color = Color.white;
            GUI.Label(inset, (task + 1).ToString("00"), number);
        }
        GUI.color = new Color(0f, 0f, 0f, .18f);
        GUI.DrawTexture(new Rect(inset.x, inset.yMax - 14f,
            inset.width, 14f), whiteTexture);
        GUI.color = Color.white;
        var tiny = new GUIStyle(phoneNavStyle)
        {
            fontSize = 8,
            normal = { textColor = Color.white }
        };
        GUI.Label(new Rect(inset.x + 2f, inset.yMax - 14f,
            inset.width - 4f, 13f), "TRACK " + (task + 1), tiny);
    }

    private void DrawViralSetupCenter(Rect panel)
    {
        if (viralChallengePhase == ViralChallengePhase.Setup)
        {
            DrawLiveMusicPreviewStage(panel);
            return;
        }
        DrawViralPanel(panel, new Color(.018f, .014f, .030f, .95f),
            new Color(.19f, .13f, .26f));
        var room = new Rect(panel.x + 8f, panel.y + 8f,
            panel.width - 16f, 406f);
        var running = viralChallengePhase != ViralChallengePhase.Setup;
        DrawViralRoom(room, running);
        DrawViralRoomHitFlash(room);
        if (running)
        {
            DrawViralCompactPerformers(room);
        }
        if (viralLiveComments.Count > 0) DrawViralLiveComments(room);
        DrawViralCompactLiveStatus(room);
        var bubble = new Rect(room.x + 10f, room.y + 12f, 352f, 58f);
        DrawViralRoundedPanel(bubble, new Color(.94f, .92f, .94f),
            Color.white);
        var bubbleStyle = new GUIStyle(smallStyle)
        {
            fontSize = 13,
            wordWrap = true,
            alignment = TextAnchor.MiddleLeft
        };
        bubbleStyle.normal.textColor = new Color(.12f, .08f, .16f);
        var bubbleCopy = viralChallengePhase == ViralChallengePhase.Live
            ? SettingsText("热榜小子：直播开了！动作跟上！",
                "KID VIRAL: WE'RE LIVE! HIT THE MOVES!")
            : viralChallengePhase == ViralChallengePhase.Results
                ? SettingsText("热榜小子：互联网已经替我们做出判断了。",
                    "KID VIRAL: THE INTERNET HAS MADE ITS DECISION.")
                : SettingsText("热榜小子：Yo！选首歌，我们把它拍成 Challenge。",
                    "KID VIRAL: YO! PICK A TRACK AND LET'S TURN IT INTO A CHALLENGE.");
        GUI.Label(new Rect(bubble.x + 14f, bubble.y + 5f,
            bubble.width - 26f, bubble.height - 10f), bubbleCopy, bubbleStyle);

        DrawViralActionBuilder(new Rect(panel.x + 8f, room.yMax + 8f,
            panel.width - 16f, panel.yMax - room.yMax - 16f));
    }

    private void DrawViralActionBuilder(Rect rect)
    {
        if (viralChallengePhase == ViralChallengePhase.Live)
        {
            DrawViralRhythmChallenge(rect);
            return;
        }
        DrawViralPanel(rect, new Color(.026f, .021f, .040f),
            new Color(.17f, .12f, .23f));
        var builderTitle = new GUIStyle(subtitleStyle)
        {
            fontSize = 14,
            alignment = TextAnchor.MiddleLeft,
            normal = { textColor = new Color(.90f, .88f, .93f) }
        };
        if (viralChallengePhase == ViralChallengePhase.Results)
        {
            GUI.Label(new Rect(rect.x + 14f, rect.y + 8f,
                rect.width - 220f, 24f),
                SettingsText("🎬 最佳名场面", "🎬 BEST MOMENT"),
                builderTitle);
            var scoreStyle = new GUIStyle(phoneNavStyle)
            {
                fontSize = 10,
                alignment = TextAnchor.MiddleRight,
                normal = { textColor = beatLavender }
            };
            GUI.Label(new Rect(rect.xMax - 260f, rect.y + 8f,
                    246f, 24f),
                SettingsText("最高 HYPE CHAIN  ×",
                    "PEAK HYPE CHAIN  ×") +
                viralChallengeRecord.peakHypeChain, scoreStyle);
            var moments = viralChallengeRecord.topChat;
            var top = moments != null && moments.Length > 0
                ? moments[0] : null;
            var moment = new Rect(rect.x + 14f, rect.y + 43f,
                rect.width - 28f, rect.height - 55f);
            DrawViralRoundedPanel(moment, new Color(.054f, .025f, .062f),
                new Color(.42f, .12f, .34f));
            GUI.Label(new Rect(moment.x + 14f, moment.y + 10f,
                    moment.width - 150f, 42f),
                viralChallengeRecord.bestMoment,
                new GUIStyle(subtitleStyle)
                {
                    fontSize = 14,
                    alignment = TextAnchor.MiddleLeft,
                    wordWrap = true,
                    normal = { textColor = Color.white }
                });
            GUI.Label(new Rect(moment.xMax - 134f, moment.y + 10f,
                    120f, 42f),
                "MOMENT  " + ViralCompactNumber(
                    viralChallengeRecord.bestMomentScore), scoreStyle);
            GUI.color = beatRose;
            GUI.Label(new Rect(moment.x + 14f, moment.y + 61f,
                    moment.width - 28f, 54f),
                top == null
                    ? SettingsText("“这段要火”", "“THIS PART WILL BLOW UP”")
                    : "“" + top.text + "”",
                new GUIStyle(titleStyle)
                {
                    fontSize = 18,
                    alignment = TextAnchor.MiddleCenter,
                    wordWrap = true
                });
            GUI.color = Color.white;
            if (top != null)
                GUI.Label(new Rect(moment.x + 14f, moment.yMax - 30f,
                        moment.width - 28f, 20f),
                    top.context + "   ♥ " + ViralCompactNumber(top.likes),
                    new GUIStyle(phoneNavStyle)
                    {
                        fontSize = 9,
                        alignment = TextAnchor.MiddleCenter,
                        normal = { textColor = beatIce }
                    });
            return;
        }
        GUI.Label(new Rect(rect.x + 14f, rect.y + 8f,
            rect.width - 28f, 24f),
            SettingsText("普通段落自动表演，关键 MOMENT 才需要回应",
                "THE SHOW RUNS AUTOMATICALLY UNTIL A KEY MOMENT"),
            builderTitle);
        GUI.color = beatLavender;
        GUI.Label(new Rect(rect.x + 14f, rect.y + 38f,
            rect.width - 28f, 38f),
            SettingsText("判定杆全程运行。选牌后点击上方节奏杆完成卡点。",
                "THE TIMING RAIL ALWAYS RUNS. PICK A CARD, THEN CLICK THE RAIL."),
            new GUIStyle(phoneNavStyle) { alignment = TextAnchor.UpperLeft });
        GUI.color = Color.white;
        DrawViralMomentInteractionPanel(new Rect(rect.x + 12f, rect.y + 82f,
            rect.width - 24f, rect.height - 94f), false);
    }

    private void DrawViralTopChatEntry(Rect rect, ViralChatMoment moment,
        int rank)
    {
        GUI.color = rank == 1
            ? new Color(.20f, .055f, .18f, .94f)
            : new Color(.052f, .043f, .070f, .92f);
        GUI.DrawTexture(rect, whiteTexture);
        var rankStyle = new GUIStyle(phoneContactNameStyle)
        {
            fontSize = 11,
            alignment = TextAnchor.MiddleCenter,
            normal = { textColor = rank <= 3 ? beatRose : beatLavender }
        };
        var textStyle = new GUIStyle(phoneContactNameStyle)
        {
            fontSize = 10,
            alignment = TextAnchor.MiddleLeft,
            clipping = TextClipping.Clip,
            wordWrap = false,
            normal = { textColor = Color.white }
        };
        var likesStyle = new GUIStyle(phoneNavStyle)
        {
            fontSize = 9,
            alignment = TextAnchor.MiddleRight,
            normal = { textColor = rank <= 3 ? beatRose : beatIce }
        };
        GUI.color = Color.white;
        GUI.Label(new Rect(rect.x + 2f, rect.y, 24f, rect.height),
            rank.ToString(), rankStyle);
        GUI.Label(new Rect(rect.x + 28f, rect.y, rect.width - 88f,
            rect.height), "“" + SanitizeViralCommentText(moment.text) + "”",
            textStyle);
        GUI.Label(new Rect(rect.xMax - 61f, rect.y, 57f, rect.height),
            "♥ " + ViralCompactNumber(moment.likes), likesStyle);
    }

    private void DrawViralRhythmChallenge(Rect rect)
    {
        DrawViralPanel(rect, new Color(.020f, .016f, .034f),
            new Color(.36f, .11f, .46f));
        if (!ViralLiveGuideActive() &&
            viralMomentInteractionState != ViralMomentInteractionState.Timing)
        {
            DrawViralFocusedMomentPhase(rect);
            return;
        }
        var titleStyle = new GUIStyle(subtitleStyle)
        {
            fontSize = 13,
            alignment = TextAnchor.MiddleLeft,
            normal = { textColor = Color.white }
        };
        GUI.Label(new Rect(rect.x + 14f, rect.y + 6f,
                236f, 24f),
            viralCurrentSection + "  //  " +
            SettingsText("剩余 ", "TIME LEFT ") +
            ViralLiveCountdownText(),
            titleStyle);

        var timingReady = viralMomentInteractionState ==
                          ViralMomentInteractionState.Timing;
        var instruction = new Rect(rect.x + 272f, rect.y + 4f,
            rect.width - 286f, 29f);
        DrawViralRoundedPanel(instruction,
            new Color(.10f, .025f, .105f, .96f),
            new Color(beatRose.r, beatRose.g, beatRose.b, .82f));
        var instructionStyle = new GUIStyle(phoneContactNameStyle)
        {
            fontSize = 12,
            alignment = TextAnchor.MiddleCenter,
            normal = { textColor = Color.white }
        };
        ClearViralCardStyleBackgrounds(instructionStyle);
        GUI.Label(instruction, timingReady ? SettingsText(
                "节点到达判定线时，按下【空格键】",
                "PRESS 【SPACE】 WHEN THE NODE HITS THE LINE") : SettingsText(
                "选择会让观众们兴奋的反应  卡上节拍  引爆全场",
                "① READ CHAT  →  ② PICK A RESPONSE  →  ③ HIT THE BEAT"),
            instructionStyle);

        var rail = ViralTimingRailRect(rect);
        rail.position += ViralTimelineImpactOffset();
        DrawViralBeatWaveform(rail);
        DrawViralActiveMomentTarget(rail);
        DrawViralTimelineHitFeedback(rail);
        var judgeX = ViralTimelineJudgeX(rail);
        var judgePulse = .72f + Mathf.Sin(Time.unscaledTime * 9f) * .24f;
        var judgeColor = timingReady ? acid : beatLavender;
        GUI.color = new Color(judgeColor.r, judgeColor.g, judgeColor.b,
            judgePulse * (timingReady ? .18f : .08f));
        GUI.DrawTexture(new Rect(judgeX - 8f, rail.y - 5f,
            16f, rail.height + 10f), whiteTexture);
        GUI.color = new Color(1f, 1f, 1f,
            timingReady ? judgePulse : .50f);
        GUI.DrawTexture(new Rect(judgeX - 2f, rail.y - 6f,
            4f, rail.height + 12f), whiteTexture);
        GUI.color = judgeColor;
        GUI.DrawTexture(new Rect(judgeX - .75f, rail.y - 8f,
            1.5f, rail.height + 16f), whiteTexture);
        GUI.color = Color.white;

        DrawViralTimingPressAcknowledgement(rail, judgeX, timingReady);
        HandleViralTimingRailButton(rail, timingReady);

        var interactionPanel = ViralMomentInteractionPanelRect(rect);
        if (ViralLiveGuideActive())
            DrawViralMomentInteractionPanel(interactionPanel, false);
        else
            DrawViralTimingInputPrompt(interactionPanel);
        DrawViralRhythmLegend(new Rect(rect.x + 20f, rect.yMax - 25f,
            rect.width - 40f, 18f));
    }

    private void DrawViralFocusedMomentPhase(Rect rect)
    {
        if (viralMomentInteractionState == ViralMomentInteractionState.CardSelect)
        {
            DrawViralMomentInteractionPanel(new Rect(rect.x + 128f,
                rect.y + 22f, rect.width - 256f, rect.height - 42f), true);
            return;
        }

        if (viralMomentInteractionState == ViralMomentInteractionState.CardLocked)
        {
            DrawViralLockedResponse(rect, SettingsText(
                "已锁定 · 准备卡点", "LOCKED · GET READY"));
            return;
        }

        if (viralMomentInteractionState == ViralMomentInteractionState.Reaction)
        {
            var grade = viralLastTimingGrade == ViralTimingGrade.Perfect
                ? "PERFECT" : viralLastTimingGrade == ViralTimingGrade.Good
                    ? "GOOD" : viralLastTimingGrade == ViralTimingGrade.Bad
                        ? "BAD" : "MISS";
            GUI.Label(new Rect(rect.x, rect.y + 54f, rect.width, 70f), grade,
                new GUIStyle(titleStyle)
                {
                    fontSize = 38,
                    alignment = TextAnchor.MiddleCenter,
                    normal = { textColor = ViralTimingFeedbackColor(
                        viralLastTimingGrade) }
                });
            GUI.Label(new Rect(rect.x, rect.y + 132f, rect.width, 45f),
                "🔥 " + (viralLastHypeChange >= 0f ? "+" : "") +
                Mathf.RoundToInt(viralLastHypeChange),
                new GUIStyle(subtitleStyle)
                {
                    fontSize = 24,
                    alignment = TextAnchor.MiddleCenter,
                    normal = { textColor = viralLastHypeChange >= 0f
                        ? acid : warning }
                });
            if (viralSuccessStreak > 1)
                GUI.Label(new Rect(rect.x, rect.y + 182f, rect.width, 30f),
                    "HYPE CHAIN  ×" + viralSuccessStreak, phoneContactNameStyle);
            return;
        }

        if (viralMomentInteractionState == ViralMomentInteractionState.GiftRush ||
            viralMomentInteractionState == ViralMomentInteractionState.GiftRushEnd)
        {
            var active = viralMomentInteractionState ==
                         ViralMomentInteractionState.GiftRush;
            GUI.Label(new Rect(rect.x, rect.y + 48f, rect.width, 72f),
                active ? SettingsText("礼物爆发！", "GIFT RUSH!") :
                    SettingsText("高潮结束 · 重新蓄势",
                        "GIFT RUSH ENDED · BUILD AGAIN"),
                new GUIStyle(titleStyle)
                {
                    fontSize = active ? 42 : 28,
                    alignment = TextAnchor.MiddleCenter,
                    normal = { textColor = active ? beatRose : acid }
                });
            GUI.Label(new Rect(rect.x, rect.y + 128f, rect.width, 42f),
                active ? "🎁  💸  🌹 ×5  🚀  ❤️" : "🔥 100%  →  60%",
                new GUIStyle(subtitleStyle)
                {
                    fontSize = 24,
                    alignment = TextAnchor.MiddleCenter,
                    normal = { textColor = Color.white }
                });
            if (active)
                GUI.Label(new Rect(rect.x, rect.y + 182f, rect.width, 28f),
                    SettingsText("无需操作 · 享受礼物爆发",
                        "NO INPUT · ENJOY THE RUSH"), phoneContactNameStyle);
            return;
        }

        var hint = viralMomentInteractionState ==
                   ViralMomentInteractionState.AudienceHint;
        GUI.Label(new Rect(rect.x, rect.y + 90f, rect.width, 48f),
            hint ? SettingsText("观察高亮弹幕 · 观众正在暗示他们想看什么",
                "READ THE HIGHLIGHTED CHAT · THE CROWD IS DROPPING HINTS") :
                SettingsText("角色自动表演 · 等待下一个 MOMENT",
                    "AUTO PERFORMANCE · WAIT FOR THE NEXT MOMENT"),
            new GUIStyle(subtitleStyle)
            {
                fontSize = hint ? 20 : 16,
                alignment = TextAnchor.MiddleCenter,
                normal = { textColor = hint ? acid : beatLavender }
            });
        if (viralSuccessStreak > 1)
            GUI.Label(new Rect(rect.x, rect.y + 148f, rect.width, 28f),
                "HYPE CHAIN  ×" + viralSuccessStreak, phoneContactNameStyle);
    }

    private void DrawViralLockedResponse(Rect rect, string heading)
    {
        if (viralMomentSelectedCard < 0 ||
            viralMomentSelectedCard >= ViralResponseCards.Length) return;
        GUI.Label(new Rect(rect.x, rect.y + 30f, rect.width, 30f), heading,
            new GUIStyle(phoneContactNameStyle)
            {
                fontSize = 16,
                alignment = TextAnchor.MiddleCenter,
                normal = { textColor = acid }
            });
        var card = new Rect(rect.center.x - 104f, rect.y + 70f, 208f,
            rect.height - 100f);
        DrawViralResponseCard(card, viralMomentSelectedCard, "✓", false);
    }

    private void DrawViralTimingInputPrompt(Rect rect)
    {
        if (viralMomentSelectedCard < 0 ||
            viralMomentSelectedCard >= ViralResponseCards.Length) return;
        var card = ViralResponseCards[viralMomentSelectedCard];
        var pulse = .72f + Mathf.Sin(Time.unscaledTime * 8f) * .22f;
        var key = new Rect(rect.center.x - 112f, rect.y + 3f, 224f,
            Mathf.Min(47f, rect.height - 24f));
        DrawViralRoundedPanel(key,
            new Color(.16f, .045f, .20f, .98f),
            new Color(acid.r, acid.g, acid.b, pulse));
        GUI.Label(key, SettingsText("按  空格键", "PRESS  SPACE"),
            new GUIStyle(titleStyle)
            {
                fontSize = 23,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter,
                normal = { textColor = Color.white }
            });
        GUI.Label(new Rect(rect.x, key.yMax + 1f, rect.width,
                Mathf.Max(18f, rect.yMax - key.yMax - 1f)),
            SettingsText("节点经过判定线时按下  ·  已锁定：",
                "HIT IT AT THE LINE  ·  LOCKED: ") +
            SettingsText(card.zh, card.en),
            new GUIStyle(phoneContactNameStyle)
            {
                fontSize = 11,
                alignment = TextAnchor.MiddleCenter,
                normal = { textColor = acid }
            });
    }

    private static Rect ViralTimingRailRect(Rect panel)
    {
        return new Rect(panel.x + 20f, panel.y + 39f,
            panel.width - 40f, Mathf.Max(48f, panel.height * .28f));
    }

    private static Rect ViralMomentInteractionPanelRect(Rect panel)
    {
        var actionY = ViralTimingRailRect(panel).yMax + 13f;
        return new Rect(panel.x + 12f, actionY, panel.width - 24f,
            Mathf.Max(56f, panel.yMax - actionY - 32f));
    }

    private void HandleViralTimingRailButton(Rect rail, bool timingReady)
    {
        if (!timingReady || ViralLiveGuideActive()) return;
        // Use the exact same native control path as the response cards, which
        // are already confirmed to receive clicks in the live Game view.
        // GUI.Button performs Unity's own scaled hit testing and resolves once
        // on release, avoiding both the old manual coordinate path and the
        // RepeatButton/MouseDown combination that could swallow the press.
        if (UiButton(rail, GUIContent.none, GUIStyle.none))
            TryResolveViralMomentTiming();
    }

    private void DrawViralTimingPressAcknowledgement(Rect rail, float judgeX,
        bool timingReady)
    {
        if (timingReady)
        {
            var hintStyle = new GUIStyle(phoneNavStyle)
            {
                fontSize = 9,
                alignment = TextAnchor.UpperRight,
                normal = { textColor = acid }
            };
            GUI.Label(new Rect(rail.xMax - 190f, rail.y + 5f, 180f, 18f),
                SettingsText("点击节奏杆  /  空格", "CLICK RAIL  /  SPACE"),
                hintStyle);
        }

        var age = Time.unscaledTime - viralTimingPressFeedbackAt;
        if (age < 0f || age > .14f) return;
        var fade = 1f - age / .14f;
        GUI.color = new Color(1f, 1f, 1f, fade * .72f);
        GUI.DrawTexture(new Rect(judgeX - 15f, rail.y - 7f,
            30f, rail.height + 14f), whiteTexture);
        GUI.color = Color.white;
    }

    private void DrawViralMomentInteractionPanel(Rect rect, bool interactive)
    {
        if (!interactive || viralMomentInteractionState ==
                ViralMomentInteractionState.CardSelect)
        {
            var selecting = interactive && viralMomentInteractionState ==
                ViralMomentInteractionState.CardSelect;
            var cardCountdown = selecting
                ? ViralCardSelectionSecondsRemaining()
                : viralActiveMomentNode == null ? 0f :
                    Mathf.Max(0f, viralActiveMomentNode.time - viralSongTime);
            var header = !interactive
                ? SettingsText("关键 MOMENT 会随机出现 3 张动作牌",
                    "EACH KEY MOMENT DEALS 3 RANDOM MOVE CARDS")
                : SettingsText("选择动作牌", "PICK A MOVE") + "   " +
                  Mathf.CeilToInt(cardCountdown) + "s";
            GUI.Label(new Rect(rect.x + 4f, rect.y, rect.width - 8f,
                    selecting ? 38f : 22f),
                header, new GUIStyle(phoneContactNameStyle)
                {
                    fontSize = selecting ? 27 : 13,
                    fontStyle = selecting ? FontStyle.Bold : FontStyle.Normal,
                    alignment = TextAnchor.MiddleCenter,
                    normal = { textColor = selecting && cardCountdown <= 3f
                        ? warning : interactive ? beatRose : Color.white }
                });
            var cardTop = selecting ? 55f : 25f;
            if (selecting)
            {
                var progress = Mathf.Clamp01(cardCountdown /
                    ViralCardSelectionSeconds);
                var bar = new Rect(rect.x + 24f, rect.y + 42f,
                    rect.width - 48f, 7f);
                GUI.color = new Color(.12f, .09f, .16f, .95f);
                GUI.DrawTexture(bar, whiteTexture);
                GUI.color = cardCountdown <= 3f ? warning : acid;
                GUI.DrawTexture(new Rect(bar.x, bar.y,
                    bar.width * progress, bar.height), whiteTexture);
                GUI.color = Color.white;
            }
            var cards = new Rect(rect.x, rect.y + cardTop, rect.width,
                rect.height - cardTop);
            const float gap = 8f;
            var width = (cards.width - gap * 2f) / 3f;
            for (var slot = 0; slot < viralMomentCardChoices.Length; slot++)
                DrawViralResponseCard(new Rect(
                        cards.x + (width + gap) * slot, cards.y,
                        width, cards.height), viralMomentCardChoices[slot],
                    (slot + 1).ToString(), interactive);
            return;
        }

        if (viralMomentInteractionState ==
            ViralMomentInteractionState.Reaction)
        {
            var headline = viralLastHypeChange < 0f
                ? SettingsText("观众没接住这个选择",
                    "THE CHAT DIDN'T WANT THAT")
                : viralLastTimingGrade == ViralTimingGrade.Perfect &&
                           viralLastMomentScore >= 900
                ? SettingsText("🔥 这个瞬间正在出圈",
                    "🔥 THIS MOMENT IS GOING VIRAL")
                : viralLastTimingGrade == ViralTimingGrade.Bad ||
                  viralLastTimingGrade == ViralTimingGrade.Miss
                    ? SettingsText("观众看出来没有卡上",
                        "THE CHAT SAW THAT TIMING")
                    : SettingsText("直播间开始起反应了",
                        "THE ROOM IS REACTING");
            GUI.Label(new Rect(rect.x, rect.y, rect.width, rect.height * .62f),
                headline, new GUIStyle(titleStyle)
            {
                fontSize = 18,
                alignment = TextAnchor.MiddleCenter,
                normal = { textColor = viralLastHypeChange < 0f ? warning :
                    viralLastTimingGrade == ViralTimingGrade.Perfect
                        ? beatRose : Color.white }
            });
            GUI.color = beatIce;
            GUI.Label(new Rect(rect.x, rect.y + rect.height * .58f,
                    rect.width, rect.height * .40f),
                SettingsText("峰值观看  ", "PEAK VIEWERS  ") +
                ViralCompactNumber(viralPeakViewers),
                new GUIStyle(phoneNavStyle)
                {
                    fontSize = 10,
                    alignment = TextAnchor.MiddleCenter
                });
            GUI.color = Color.white;
            return;
        }

        var next = NextUnresolvedViralMoment();
        var nextIn = next == null ? 0f : Mathf.Max(0f, next.time - viralSongTime);
        GUI.Label(rect,
            SettingsText("角色正在自动表演  ·  观察弹幕",
                "AUTO PERFORMANCE  ·  WATCH THE CHAT") +
            (next == null ? "" : SettingsText("  ·  下个 MOMENT ",
                "  ·  NEXT MOMENT ") + Mathf.CeilToInt(nextIn) + "s"),
            new GUIStyle(subtitleStyle)
            {
                fontSize = 14,
                alignment = TextAnchor.MiddleCenter,
                normal = { textColor = beatLavender }
            });
    }

    private void DrawViralResponseCard(Rect rect, int cardIndex,
        string key, bool interactive)
    {
        if (cardIndex < 0 || cardIndex >= ViralResponseCards.Length) return;
        var card = ViralResponseCards[cardIndex];
        var action = card.animationAction;
        var hovered = interactive && rect.Contains(Event.current.mousePosition);
        var selected = false;
        DrawViralRoundedPanel(rect,
            selected ? new Color(.18f, .07f, .22f) :
            hovered ? new Color(.15f, .055f, .20f) :
                new Color(.045f, .037f, .060f),
            selected ? acid : hovered ? beatRose :
                new Color(.16f, .12f, .22f));
        GUI.color = acid;
        var keyStyle = new GUIStyle(subtitleStyle)
        {
            fontSize = 15,
            alignment = TextAnchor.MiddleLeft
        };
        ClearViralCardStyleBackgrounds(keyStyle);
        GUI.Label(new Rect(rect.x + 9f, rect.y + 5f, 24f, 20f), key,
            keyStyle);
        GUI.color = Color.white;
        if (selected)
        {
            var readyStyle = new GUIStyle(phoneNavStyle)
            {
                fontSize = 9,
                alignment = TextAnchor.MiddleRight,
                normal = { textColor = acid }
            };
            ClearViralCardStyleBackgrounds(readyStyle);
            GUI.Label(new Rect(rect.xMax - 51f, rect.y + 5f, 42f, 18f),
                SettingsText("已选", "READY"), readyStyle);
        }
        const float cardFooterHeight = 45f;
        var thumbnailHeight = Mathf.Clamp(
            rect.height - cardFooterHeight - 22f, 42f, 104f);
        DrawViralActionThumbnail(new Rect(rect.x + 12f, rect.y + 22f,
            rect.width - 24f, thumbnailHeight), action);
        var nameStyle = new GUIStyle(subtitleStyle)
        {
            fontSize = 15,
            alignment = TextAnchor.MiddleCenter,
            normal = { textColor = Color.white }
        };
        ClearViralCardStyleBackgrounds(nameStyle);
        GUI.Label(new Rect(rect.x + 8f, rect.yMax - cardFooterHeight,
                rect.width - 16f, 24f), ViralResponseCardName(cardIndex),
            nameStyle);
        GUI.color = beatLavender;
        var descriptionStyle = new GUIStyle(phoneNavStyle)
        {
            fontSize = 10,
            alignment = TextAnchor.MiddleCenter
        };
        ClearViralCardStyleBackgrounds(descriptionStyle);
        GUI.Label(new Rect(rect.x + 8f, rect.yMax - 22f,
                rect.width - 16f, 18f), ViralResponseCardDescription(cardIndex),
            descriptionStyle);
        GUI.color = Color.white;
        if (!interactive) return;
        if (hovered) UseHandCursor(rect);
        if (UiButton(rect, GUIContent.none, GUIStyle.none))
            SelectViralResponseCard(cardIndex);
    }

    private static void ClearViralCardStyleBackgrounds(GUIStyle style)
    {
        style.normal.background = null;
        style.hover.background = null;
        style.active.background = null;
        style.focused.background = null;
        style.onNormal.background = null;
        style.onHover.background = null;
        style.onActive.background = null;
        style.onFocused.background = null;
    }

    private string ViralResponseCardName(int cardIndex)
    {
        if (cardIndex < 0 || cardIndex >= ViralResponseCards.Length) return "—";
        var card = ViralResponseCards[cardIndex];
        return SettingsText(card.zh, card.en);
    }

    private string ViralResponseCardDescription(int cardIndex)
    {
        if (cardIndex < 0 || cardIndex >= ViralResponseCards.Length) return "";
        switch (ViralResponseCards[cardIndex].type)
        {
            case ViralResponseCardType.Funny:
                return SettingsText("整活 / 传播", "FUNNY / VIRAL");
            case ViralResponseCardType.Cute:
                return SettingsText("互动 / 吸粉", "CUTE / FANS");
            case ViralResponseCardType.Risk:
                return SettingsText("高风险 / 爆点", "RISK / BREAKOUT");
            default:
                return SettingsText("实力 / 圈内认可", "SKILL / CRED");
        }
    }

    private string ViralMomentTypeLabel(ViralChallengeNode node)
    {
        if (node == null) return "MOMENT";
        switch (node.type)
        {
            case ViralNodeType.Strong: return "808 DROP";
            case ViralNodeType.Style:
                return SettingsText("副歌 / 同步段", "HOOK / DUO SECTION");
            case ViralNodeType.Viral:
                return SettingsText("高潮爆点", "VIRAL PEAK");
            default: return "SPECIAL BEAT";
        }
    }

    private void DrawViralRhythmLegend(Rect rect)
    {
        var style = new GUIStyle(phoneNavStyle)
        {
            fontSize = 9,
            alignment = TextAnchor.MiddleCenter
        };
        GUI.color = beatLavender;
        GUI.Label(rect, SettingsText(
            "粉色 MOMENT 标记碰到绿色判定线时点击  ·  也可按空格",
            "CLICK WHEN THE PINK MOMENT HITS THE GREEN LINE  ·  OR PRESS SPACE"),
            style);
        GUI.color = Color.white;
    }

    private string ViralMomentTimingPrompt()
    {
        if (viralActiveMomentNode == null)
            return SettingsText("等待 MOMENT", "WAIT FOR THE MOMENT");
        var secondsUntil = viralActiveMomentNode.time - viralSongTime;
        var visibleAhead = ViralTimelineSecondsAcross() *
                           (1f - ViralTimelineJudgeNormalizedX);
        if (secondsUntil > visibleAhead)
            return SettingsText("等待粉色 MOMENT 进入轨道",
                "WAIT FOR THE PINK MOMENT TO ENTER");
        if (Mathf.Abs(secondsUntil) <= viralTimingSettings.goodWindow)
            return SettingsText("现在点击！", "HIT NOW!");
        if (secondsUntil > viralTimingSettings.goodWindow)
            return SettingsText("等粉色 MOMENT 到绿色判定线",
                "WAIT FOR PINK TO REACH GREEN");
        return SettingsText("立即点击！", "HIT IT!");
    }

    private void DrawViralAnimatedJudgement(Rect rect)
    {
        var age = ViralHitFeedbackAge();
        if (!viralHitFeedbackActive || age < 0f || age > .62f) return;
        var local = Mathf.Clamp01(age / .27f);
        var startingScale = viralHitFeedbackGrade == ViralTimingGrade.Perfect
            ? .40f : viralHitFeedbackGrade == ViralTimingGrade.Good ? .20f :
                .10f;
        var scale = 1f + startingScale * Mathf.Exp(-local * 5.4f) *
                    Mathf.Cos(local * 8.2f);
        var fade = Mathf.Clamp01(1f - (age - .46f) / .16f);
        var color = ViralTimingFeedbackColor(viralHitFeedbackGrade);
        color.a = fade;
        var glitchX = viralHitFeedbackGrade == ViralTimingGrade.Miss
            ? Mathf.Sin(age * 112f) * 3f * fade : 0f;
        var style = new GUIStyle(subtitleStyle)
        {
            fontSize = Mathf.RoundToInt(17f * scale),
            alignment = TextAnchor.MiddleRight,
            normal = { textColor = color }
        };
        var y = rect.y - (viralHitFeedbackGrade == ViralTimingGrade.Good
            ? local * 4f : 0f);
        GUI.Label(new Rect(rect.x + glitchX, y, rect.width, rect.height),
            viralRhythmJudgement, style);
    }

    private void DrawViralTimelineHitFeedback(Rect rail)
    {
        var age = ViralHitFeedbackAge();
        if (!viralHitFeedbackActive || age < 0f || age > .58f) return;
        EnsureViralSongCardTextures();
        var center = new Vector2(ViralTimelineJudgeX(rail), rail.center.y);
        var color = ViralTimingFeedbackColor(viralHitFeedbackGrade);
        var intensity = ViralHitNodeIntensity();

        if (age <= .11f)
        {
            var compression = age < .045f
                ? Mathf.Lerp(1f, .78f, age / .045f)
                : Mathf.Lerp(.78f, 1.12f, (age - .045f) / .065f);
            var coreSize = 15f * compression * Mathf.Min(1.35f, intensity);
            var coreAlpha = Mathf.Clamp01(1f - age / .14f);
            GUI.color = new Color(color.r, color.g, color.b, coreAlpha);
            GUI.DrawTexture(new Rect(center.x - coreSize * .5f,
                    center.y - coreSize * .5f, coreSize, coreSize),
                viralCircleMaskTexture, ScaleMode.StretchToFill, true);
        }

        if (viralHitFeedbackGrade == ViralTimingGrade.Perfect ||
            viralHitFeedbackGrade == ViralTimingGrade.Good)
        {
            DrawViralExpandingHitRing(center, age,
                viralHitFeedbackGrade == ViralTimingGrade.Perfect
                    ? .24f : .19f,
                viralHitFeedbackGrade == ViralTimingGrade.Perfect
                    ? 68f * intensity : 40f * intensity, color, 1f);
            if (viralHitFeedbackGrade == ViralTimingGrade.Perfect)
                DrawViralExpandingHitRing(center, age - .045f, .24f,
                    52f * intensity, Color.white, .62f);
        }
        else if (viralHitFeedbackGrade == ViralTimingGrade.Bad)
        {
            var direction = Mathf.Sign(viralHitFeedbackTimingDelta);
            if (Mathf.Approximately(direction, 0f)) direction = 1f;
            var slide = Mathf.Clamp01(age / .18f) * 16f * direction;
            GUI.color = new Color(color.r, color.g, color.b,
                Mathf.Clamp01(1f - age / .32f));
            GUI.DrawTexture(new Rect(center.x + slide - 9f,
                center.y - 2f, 18f, 4f), whiteTexture);
            GUI.DrawTexture(new Rect(center.x - slide - 5f,
                center.y + 6f, 10f, 2f), whiteTexture);
        }
        else
        {
            var fade = Mathf.Clamp01(1f - age / .40f);
            for (var shard = 0; shard < 4; shard++)
            {
                var side = shard % 2 == 0 ? -1f : 1f;
                var drop = age * (18f + shard * 5f);
                GUI.color = new Color(color.r, color.g, color.b, fade * .75f);
                GUI.DrawTexture(new Rect(center.x + side *
                    (5f + age * (15f + shard * 4f)),
                    center.y - 5f + shard * 3f + drop, 5f, 2f),
                    whiteTexture);
            }
        }

        for (var i = 0; i < viralHitParticlePool.Length; i++)
        {
            var particle = viralHitParticlePool[i];
            if (!particle.active || Time.unscaledTime < particle.bornAt)
                continue;
            var particleAge = Time.unscaledTime - particle.bornAt;
            if (particleAge >= particle.duration)
            {
                viralHitParticlePool[i].active = false;
                continue;
            }
            var progress = particleAge / particle.duration;
            var travel = Mathf.Sin(progress * Mathf.PI * .5f) *
                         particle.distance;
            var position = center + particle.direction * travel;
            var particleColor = particle.color;
            particleColor.a = (1f - progress) * .92f;
            GUI.color = particleColor;
            GUI.DrawTexture(new Rect(position.x - particle.size * .5f,
                position.y - particle.size * .5f, particle.size,
                particle.size), whiteTexture);
        }
        GUI.color = Color.white;
    }

    private void DrawViralExpandingHitRing(Vector2 center, float age,
        float duration, float diameter, Color color, float alpha)
    {
        if (age < 0f || age > duration) return;
        var progress = Mathf.Clamp01(age / duration);
        var eased = 1f - Mathf.Pow(1f - progress, 3f);
        var size = Mathf.Lerp(12f, diameter, eased);
        color.a = (1f - progress) * alpha;
        GUI.color = color;
        GUI.DrawTexture(new Rect(center.x - size * .5f,
                center.y - size * .5f, size, size),
            viralHitRingTexture, ScaleMode.StretchToFill, true);
    }

    private void DrawViralBeatWaveform(Rect rail)
    {
        if (Event.current != null && Event.current.type == EventType.Repaint)
        {
            // This exact song time is what the following waveform and node
            // markers represent. Keep it until the next presented frame so a
            // pointer press is judged against what the player could see.
            viralLastRenderedSongTime = viralSongTime;
            viralRenderedSongTimeValid = true;
        }
        GUI.color = new Color(.025f, .018f, .040f, .99f);
        GUI.DrawTexture(rail, whiteTexture);
        GUI.color = new Color(beatLavender.r, beatLavender.g,
            beatLavender.b, .12f);
        GUI.DrawTexture(new Rect(rail.x + 3f, rail.center.y - .5f,
            rail.width - 6f, 1f), whiteTexture);

        var secondsAcross = ViralTimelineSecondsAcross();
        var secondsPerPixel = secondsAcross / Mathf.Max(1f, rail.width);
        var scoreRampSeconds = Mathf.Max(.10f, secondsPerPixel * 6f);
        var barCount = Mathf.Clamp(Mathf.RoundToInt(rail.width / 8f), 48, 96);
        var cellWidth = rail.width / barCount;
        for (var bar = 0; bar < barCount; bar++)
        {
            var normalized = (bar + .5f) / barCount;
            var sampleTime = viralSongTime +
                (normalized - ViralTimelineJudgeNormalizedX) * secondsAcross;
            var amplitude = ViralWaveformAmplitude(sampleTime);
            var node = ViralNodeNearTime(sampleTime, scoreRampSeconds);
            var scoreRamp = 0f;
            if (node != null)
            {
                var distance = Mathf.Abs(node.time - sampleTime);
                scoreRamp = Mathf.Clamp01(1f - distance /
                    scoreRampSeconds);
                scoreRamp = Mathf.SmoothStep(0f, 1f, scoreRamp);
                var peakAmplitude = .62f + node.strength * .36f;
                var rampBase = Mathf.Min(amplitude,
                    .20f + node.strength * .06f);
                amplitude = Mathf.Lerp(rampBase, peakAmplitude,
                    Mathf.Pow(scoreRamp, .82f));
            }
            var height = Mathf.Lerp(3f, rail.height - 7f, amplitude);
            var color = Color.Lerp(new Color(.18f, .46f, .56f),
                beatIce, amplitude);
            color.a = .36f + amplitude * .48f;
            if (node != null)
            {
                color = Color.Lerp(color, ViralNodeDisplayColor(node.type),
                    .42f + scoreRamp * .58f);
                color.a = node.triggered ? .30f : .58f + scoreRamp * .40f;
            }
            var width = Mathf.Max(2f, cellWidth *
                (node == null ? .46f : Mathf.Lerp(.48f, .78f, scoreRamp)));
            var x = rail.x + bar * cellWidth + (cellWidth - width) * .5f;
            if (node != null && !node.triggered)
            {
                var glow = new Color(color.r, color.g, color.b,
                    .04f + scoreRamp * .15f);
                GUI.color = glow;
                GUI.DrawTexture(new Rect(x - 2f,
                    rail.center.y - height * .58f, width + 4f,
                    height * 1.16f), whiteTexture);
            }
            GUI.color = color;
            GUI.DrawTexture(new Rect(x, rail.center.y - height * .5f,
                width, height), whiteTexture);
            if (scoreRamp > .82f && node != null && !node.triggered)
            {
                var cap = ViralNodeDisplayColor(node.type);
                cap.a = Mathf.Lerp(.25f, .88f, scoreRamp);
                GUI.color = cap;
                GUI.DrawTexture(new Rect(x, rail.center.y - height * .5f,
                    width, 1.5f), whiteTexture);
            }
        }
        DrawViralWaveformNodeMarkers(rail);
        GUI.color = Color.white;
    }

    private void DrawViralActiveMomentTarget(Rect rail)
    {
        var node = viralActiveMomentNode;
        if (node == null || node.triggered) return;
        var judgeX = ViralTimelineJudgeX(rail);
        var secondsAcross = ViralTimelineSecondsAcross();
        var goodPixels = viralTimingSettings.goodWindow /
                         Mathf.Max(.01f, secondsAcross) * rail.width;
        var perfectPixels = viralTimingSettings.perfectWindow /
                            Mathf.Max(.01f, secondsAcross) * rail.width;

        // The shaded band makes the actual accepted area visible instead of
        // asking players to infer a hidden timing window.
        GUI.color = new Color(acid.r, acid.g, acid.b, .075f);
        GUI.DrawTexture(new Rect(judgeX - goodPixels, rail.y,
            goodPixels * 2f, rail.height), whiteTexture);
        GUI.color = new Color(1f, 1f, 1f, .10f);
        GUI.DrawTexture(new Rect(judgeX - perfectPixels, rail.y,
            perfectPixels * 2f, rail.height), whiteTexture);

        var targetX = ViralTimelineXForTime(rail, node.time);
        var targetVisible = targetX >= rail.x && targetX <= rail.xMax;
        var targetColor = new Color(1f, .10f, .48f);
        var markerStyle = new GUIStyle(phoneContactNameStyle)
        {
            fontSize = 9,
            alignment = TextAnchor.MiddleCenter,
            fontStyle = FontStyle.Bold,
            normal = { textColor = targetColor }
        };
        if (!targetVisible)
        {
            if (targetX > rail.xMax)
            {
                var secondsUntil = Mathf.Max(0f, node.time - viralSongTime);
                GUI.color = new Color(targetColor.r, targetColor.g,
                    targetColor.b, .88f);
                GUI.DrawTexture(new Rect(rail.xMax - 4f, rail.y + 3f,
                    4f, rail.height - 6f), whiteTexture);
                GUI.color = Color.white;
                GUI.Label(new Rect(rail.xMax - 116f, rail.y + 3f,
                    108f, 18f), "MOMENT  " + secondsUntil.ToString("0.0") + "s  →",
                    markerStyle);
            }
            GUI.color = Color.white;
            return;
        }

        var distanceToJudge = Mathf.Abs(targetX - judgeX);
        var inGoodWindow = distanceToJudge <= goodPixels;
        var pulse = .78f + Mathf.Sin(Time.unscaledTime * 13f) * .22f;
        GUI.color = new Color(targetColor.r, targetColor.g, targetColor.b,
            inGoodWindow ? pulse * .24f : .13f);
        GUI.DrawTexture(new Rect(targetX - 12f, rail.y,
            24f, rail.height), whiteTexture);
        GUI.color = targetColor;
        GUI.DrawTexture(new Rect(targetX - 2.5f, rail.y,
            5f, rail.height), whiteTexture);
        GUI.color = Color.white;
        GUI.Label(new Rect(targetX - 42f, rail.y + 1f, 84f, 18f),
            inGoodWindow ? SettingsText("现在点击", "HIT NOW") : "▼ MOMENT",
            markerStyle);

        var lineStyle = new GUIStyle(phoneNavStyle)
        {
            fontSize = 8,
            alignment = TextAnchor.LowerCenter,
            normal = { textColor = acid }
        };
        GUI.Label(new Rect(judgeX - 42f, rail.yMax - 18f, 84f, 16f),
            SettingsText("判定线", "HIT LINE"), lineStyle);
        GUI.color = Color.white;
    }

    private float ViralTimelineSecondsAcross()
    {
        var progress = viralSongDuration <= 0f ? 0f : Mathf.Clamp01(
            viralSongTime / viralSongDuration);
        float baseSecondsAcross;
        if (progress < .12f)
            baseSecondsAcross = Mathf.Lerp(4.55f, 4.10f,
                Mathf.SmoothStep(0f, 1f, progress / .12f));
        else if (progress < .38f)
            baseSecondsAcross = Mathf.Lerp(4.10f, 3.48f,
                Mathf.SmoothStep(0f, 1f, (progress - .12f) / .26f));
        else if (progress < .58f)
            baseSecondsAcross = Mathf.Lerp(3.48f, 2.92f,
                Mathf.SmoothStep(0f, 1f, (progress - .38f) / .20f));
        else if (progress < .82f)
            baseSecondsAcross = Mathf.Lerp(2.92f, 2.18f,
                Mathf.SmoothStep(0f, 1f, (progress - .58f) / .24f));
        else
            baseSecondsAcross = Mathf.Lerp(2.18f, 1.98f,
                Mathf.SmoothStep(0f, 1f, (progress - .82f) / .18f));

        // Keep the rail visibly musical instead of scrolling at one mechanical
        // rate. A four-bar phrase alternates between a short breath and a push,
        // with a quicker two-bar ripple layered underneath. Both waves meet at
        // their loop boundaries, so nodes never pop when a new phrase begins.
        var beatSeconds = 60f / Mathf.Max(60, ViralSongBpm(
            viralSelectedSong));
        var phraseSeconds = Mathf.Max(.01f, beatSeconds * 16f);
        var phrasePhase = Mathf.Repeat(viralSongTime / phraseSeconds, 1f);
        var phraseAngle = phrasePhase * Mathf.PI * 2f;
        var sectionVariation = ViralSectionAt(viralSongTime) == "DROP"
            ? 1.30f : ViralSectionAt(viralSongTime) == "OUTRO" ? 1.18f : 1f;
        var variation = (Mathf.Sin(phraseAngle) * .065f +
                         Mathf.Sin(phraseAngle * 2f) * .030f) *
                        sectionVariation;
        return baseSecondsAcross * (1f + variation);
    }

    private static float ViralTimelineJudgeX(Rect rail)
    {
        return rail.x + rail.width * ViralTimelineJudgeNormalizedX;
    }

    private float ViralTimelineXForTime(Rect rail, float time)
    {
        return ViralTimelineJudgeX(rail) +
               (time - viralSongTime) / ViralTimelineSecondsAcross() *
               rail.width;
    }

    private Color ViralNodeDisplayColor(ViralNodeType type)
    {
        switch (type)
        {
            case ViralNodeType.Style: return beatLavender;
            case ViralNodeType.Strong: return beatRose;
            case ViralNodeType.Viral: return new Color(1f, .13f, .04f);
            default: return beatIce;
        }
    }

    private void DrawViralWaveformNodeMarkers(Rect rail)
    {
        var markerStyle = new GUIStyle(phoneNavStyle)
        {
            fontSize = 8,
            alignment = TextAnchor.MiddleCenter,
            fontStyle = FontStyle.Bold
        };
        for (var i = 0; i < viralChallengeNodes.Count; i++)
        {
            var node = viralChallengeNodes[i];
            var x = ViralTimelineXForTime(rail, node.time);
            if (x < rail.x + 3f || x > rail.xMax - 3f) continue;
            var color = ViralNodeDisplayColor(node.type);
            color.a = node.triggered ? .23f : .92f;
            var height = Mathf.Lerp(rail.height * .42f,
                rail.height * .94f, node.strength);
            GUI.color = new Color(color.r, color.g, color.b,
                node.triggered ? .025f : .10f);
            GUI.DrawTexture(new Rect(x - 8f, rail.center.y - height * .55f,
                16f, height * 1.10f), whiteTexture);
            GUI.color = color;
            GUI.DrawTexture(new Rect(x - 1.5f, rail.center.y - height * .5f,
                3f, height), whiteTexture);

            var marker = node.type == ViralNodeType.Style ? "★" :
                node.type == ViralNodeType.Strong ? "808" :
                node.type == ViralNodeType.Viral ? "DROP" : "";
            if (!string.IsNullOrEmpty(marker) && !node.triggered)
            {
                markerStyle.normal.textColor = color;
                GUI.Label(new Rect(x - 24f, rail.y - 1f, 48f, 14f),
                    marker, markerStyle);
            }

            if (node.triggered || i >= viralChallengeNodes.Count - 1)
                continue;
            var next = viralChallengeNodes[i + 1];
            var nextX = ViralTimelineXForTime(rail, next.time);
            if (next.triggered || next.time - node.time > .88f ||
                nextX > rail.xMax) continue;
            GUI.color = new Color(acid.r, acid.g, acid.b, .58f);
            GUI.DrawTexture(new Rect(x + 3f, rail.center.y - 1.5f,
                Mathf.Max(1f, nextX - x - 6f), 3f), whiteTexture);
        }
        GUI.color = Color.white;
    }

    private float ViralWaveformAmplitude(float time)
    {
        if (time < 0f || time > viralSongDuration) return .025f;
        var stepDuration = 60f / Mathf.Max(60, ViralSongBpm(
            viralSelectedSong)) / 4f;
        var stepPosition = time / Mathf.Max(.01f, stepDuration);
        var step = Mathf.FloorToInt(stepPosition);
        var fraction = stepPosition - step;
        var current = ViralPatternStepStrength(step);
        var next = ViralPatternStepStrength(step + 1);
        var currentPulse = current * Mathf.Pow(1f - fraction, 2.25f);
        var nextPulse = next * Mathf.Pow(fraction, 2.25f);
        var sectionBoost = ViralSectionAt(time) == "DROP" ? 1.16f : 1f;
        var texture = .035f + Mathf.Abs(Mathf.Sin(
            stepPosition * 1.37f + viralSelectedSong * .73f)) * .045f;
        return Mathf.Clamp01((Mathf.Max(currentPulse, nextPulse) + texture) *
                             sectionBoost);
    }

    private float ViralPatternStepStrength(int absoluteStep)
    {
        var step = (absoluteStep % 16 + 16) % 16;
        var kick = ViralPatternCell(viralSelectedSong, 0, step);
        var snare = ViralPatternCell(viralSelectedSong, 1, step);
        var hat = ViralPatternCell(viralSelectedSong, 2, step);
        var melody = ViralPatternCell(viralSelectedSong, 3, step);
        var bass = ViralPatternCell(viralSelectedSong, 4, step);
        var strength = bass ? .82f : kick ? .68f : snare ? .52f :
            melody ? .34f : hat ? .16f : .04f;
        var layers = (kick ? 1 : 0) + (snare ? 1 : 0) + (hat ? 1 : 0) +
                     (melody ? 1 : 0) + (bass ? 1 : 0);
        return Mathf.Clamp01(strength + Mathf.Max(0, layers - 1) * .09f);
    }

    private ViralChallengeNode ViralNodeNearTime(float time,
        float maximumDistance)
    {
        ViralChallengeNode nearest = null;
        var nearestDistance = maximumDistance;
        for (var i = 0; i < viralChallengeNodes.Count; i++)
        {
            var distance = Mathf.Abs(viralChallengeNodes[i].time - time);
            if (distance >= nearestDistance) continue;
            nearestDistance = distance;
            nearest = viralChallengeNodes[i];
        }
        return nearest;
    }

    private Color ViralScoreRampColor(float scoreRamp)
    {
        var mutedPink = new Color(.48f, .075f, .29f);
        var hotPink = new Color(.94f, .055f, .34f);
        var perfectRed = new Color(1f, .045f, .075f);
        return scoreRamp < .72f
            ? Color.Lerp(mutedPink, hotPink, scoreRamp / .72f)
            : Color.Lerp(hotPink, perfectRed,
                (scoreRamp - .72f) / .28f);
    }

    private void DrawViralActionCard(Rect rect, int action)
    {
        var interactive = viralChallengePhase == ViralChallengePhase.Setup;
        var selected = Array.IndexOf(viralSelectedActions, action) >= 0;
        var hovered = rect.Contains(Event.current.mousePosition);
        DrawViralPanel(rect,
            selected ? new Color(.18f, .055f, .29f) :
            hovered ? new Color(.075f, .055f, .105f) :
                new Color(.040f, .034f, .058f),
            selected ? beatRose : new Color(.11f, .09f, .15f));
        DrawViralActionThumbnail(new Rect(rect.x + 5f, rect.y + 4f,
            rect.width - 10f, 46f), action);
        var style = new GUIStyle(phoneContactNameStyle)
        {
            fontSize = 9,
            alignment = TextAnchor.MiddleCenter,
            wordWrap = false,
            clipping = TextClipping.Clip,
            normal = { textColor = Color.white }
        };
        ClearViralCardStyleBackgrounds(style);
        GUI.Label(new Rect(rect.x + 3f, rect.yMax - 21f,
            rect.width - 6f, 18f), ViralActionName(action), style);
        if (hovered && interactive) UseHandCursor(rect);
        if (interactive && UiButton(rect, GUIContent.none, GUIStyle.none))
            SelectViralAction(action);
    }

    private void DrawViralActionThumbnail(Rect rect, int action)
    {
        // The card already supplies its own background. The old opaque
        // thumbnail backing became a conspicuous black rectangle on hover.
        if (action == 6)
        {
            DrawViralFallActionIcon(rect);
        }
        else if (viralActionIconsTexture != null && action >= 0 && action < 6)
        {
            var column = action % 3;
            var topRow = action < 3;
            var iconSize = Mathf.Min(rect.width * .74f,
                rect.height * .94f);
            var icon = new Rect(rect.center.x - iconSize * .5f,
                rect.center.y - iconSize * .5f, iconSize, iconSize);
            GUI.color = Color.white;
            GUI.DrawTextureWithTexCoords(icon, viralActionIconsTexture,
                new Rect(column / 3f, topRow ? .5f : 0f,
                    1f / 3f, .5f), true);
        }
        else
        {
            var actionSheet = ViralPlayerActionSheet(action);
            if (actionSheet != null)
            {
                GUI.color = Color.white;
                GUI.DrawTextureWithTexCoords(rect, actionSheet,
                    new Rect(.5f, 0f, .25f, 1f), true);
            }
        }
        GUI.color = Color.white;
    }

    private void DrawViralFallActionIcon(Rect rect)
    {
        EnsureViralSongCardTextures();
        var size = Mathf.Min(rect.width, rect.height) * .76f;
        var figure = new Rect(rect.center.x - size * .5f,
            rect.center.y - size * .5f, size, size);
        var previousMatrix = GUI.matrix;
        GUI.matrix = ViralFallIconMatrix(previousMatrix, figure.center);
        GUI.color = beatIce;
        GUI.DrawTexture(new Rect(figure.center.x - size * .11f,
                figure.y + size * .08f, size * .22f, size * .22f),
            viralCircleMaskTexture, ScaleMode.StretchToFill, true);
        GUI.DrawTexture(new Rect(figure.center.x - size * .07f,
            figure.y + size * .30f, size * .14f, size * .37f), whiteTexture);
        GUI.DrawTexture(new Rect(figure.center.x - size * .30f,
            figure.y + size * .38f, size * .60f, size * .09f), whiteTexture);
        GUI.DrawTexture(new Rect(figure.center.x - size * .26f,
            figure.y + size * .64f, size * .22f, size * .09f), whiteTexture);
        GUI.DrawTexture(new Rect(figure.center.x + size * .04f,
            figure.y + size * .64f, size * .28f, size * .09f), whiteTexture);
        GUI.matrix = previousMatrix;

        GUI.color = beatRose;
        var impactX = figure.xMax - size * .10f;
        var impactY = figure.yMax - size * .13f;
        GUI.DrawTexture(new Rect(impactX, impactY, size * .25f, 3f),
            whiteTexture);
        GUI.DrawTexture(new Rect(impactX + size * .04f,
            impactY - size * .12f, 3f, size * .11f), whiteTexture);
        GUI.DrawTexture(new Rect(impactX + size * .15f,
            impactY - size * .09f, 3f, size * .09f), whiteTexture);
        GUI.color = Color.white;
    }

    private static Matrix4x4 ViralFallIconMatrix(Matrix4x4 canvasMatrix,
        Vector2 center)
    {
        // The pivot is in the 1180x760 canvas, not screen coordinates.
        // Rotate locally before applying the page's scale/letterbox offset;
        // RotateAroundPivot pre-multiplies and moves this icon off its card
        // whenever the Game view is not at the native canvas size.
        var pivot = new Vector3(center.x, center.y, 0f);
        return canvasMatrix * Matrix4x4.TRS(pivot,
            Quaternion.Euler(0f, 0f, 58f), Vector3.one) *
            Matrix4x4.Translate(-pivot);
    }

    private Texture2D ViralPlayerActionSheet(int action)
    {
        return action >= 0 && action < viralPlayerActionFramesTextures.Length
            ? viralPlayerActionFramesTextures[action] : null;
    }

    private Texture2D ActiveViralPlayerActionSheet(out int frame)
    {
        frame = 0;
        if (viralChallengePhase != ViralChallengePhase.Live ||
            viralActiveAction < 0) return null;
        var elapsed = Time.unscaledTime - viralActionStartedAt;
        if (elapsed < 0f || elapsed >= ViralActionAnimationSeconds) return null;
        var sheet = ViralPlayerActionSheet(viralActiveAction);
        if (sheet == null) return null;
        frame = Mathf.Clamp(Mathf.FloorToInt(
            elapsed / ViralActionAnimationSeconds * 4f), 0, 3);
        return sheet;
    }

    private Texture2D ViralInfluencerActionSheet(int action)
    {
        return action >= 0 &&
               action < viralInfluencerActionFramesTextures.Length
            ? viralInfluencerActionFramesTextures[action] : null;
    }

    private Texture2D ActiveViralInfluencerActionSheet(out int frame)
    {
        frame = 0;
        if (viralChallengePhase != ViralChallengePhase.Live ||
            viralActiveAction < 0) return null;
        var elapsed = Time.unscaledTime - viralActionStartedAt;
        if (elapsed < 0f || elapsed >= ViralActionAnimationSeconds) return null;
        var sheet = ViralInfluencerActionSheet(viralActiveAction);
        if (sheet == null) return null;
        frame = Mathf.Clamp(Mathf.FloorToInt(
            elapsed / ViralActionAnimationSeconds * 4f), 0, 3);
        return sheet;
    }

    private void DrawViralInfluencerPortrait(Rect rect)
    {
        DrawViralPanel(rect, new Color(.020f, .014f, .030f), beatLavender);
        if (viralInfluencerFramesTexture == null)
        {
            DrawReleaseCommentAvatar(new Rect(rect.x + 3f, rect.y + 3f,
                rect.width - 6f, rect.height - 6f),
                "KID VIRAL", beatLavender);
            return;
        }
        GUI.color = Color.white;
        // Crop the head and shoulders from the first quarter of the sheet.
        GUI.DrawTextureWithTexCoords(new Rect(rect.x + 4f, rect.y + 4f,
                rect.width - 8f, rect.height - 8f),
            viralInfluencerFramesTexture,
            new Rect(.045f, .47f, .155f, .48f), true);
        GUI.color = Color.white;
    }

    private string ViralActionName(int action)
    {
        if (action < 0 || action >= ViralActions.Length) return "—";
        return SettingsText(ViralActions[action].zh, ViralActions[action].en);
    }

    private void DrawViralPredictionPanel(Rect panel)
    {
        if (viralChallengePhase == ViralChallengePhase.Live)
        {
            DrawViralLiveSidePanel(panel);
            return;
        }
        if (viralChallengePhase == ViralChallengePhase.Results)
        {
            DrawViralResultSidePanel(panel);
            return;
        }
        DrawViralPanel(panel, new Color(.018f, .015f, .030f, .97f),
            new Color(.18f, .13f, .24f));
        var panelTitle = new GUIStyle(subtitleStyle)
        {
            fontSize = 15,
            alignment = TextAnchor.MiddleLeft,
            normal = { textColor = Color.white }
        };
        GUI.Label(new Rect(panel.x + 16f, panel.y + 12f,
            panel.width - 32f, 28f),
            SettingsText("试听或直接开播", "PREVIEW OR GO LIVE"), panelTitle);
        GUI.color = beatLavender;
        GUI.Label(new Rect(panel.x + 16f, panel.y + 49f,
            panel.width - 32f, 20f),
            SettingsText("正在试听", "NOW PREVIEWING"), phoneNavStyle);
        GUI.color = Color.white;
        var preview = new Rect(panel.x + 16f, panel.y + 75f,
            panel.width - 32f, 184f);
        DrawViralPanel(preview, new Color(.035f, .030f, .050f),
            new Color(.12f, .10f, .16f));
        var trackStyle = new GUIStyle(subtitleStyle)
        {
            fontSize = 17,
            alignment = TextAnchor.UpperLeft,
            wordWrap = true,
            normal = { textColor = Color.white }
        };
        var selectedTitle = viralSelectedSong >= 0
            ? ViralSongTitle(viralSelectedSong)
            : SettingsText("尚未选择歌曲", "NO TRACK SELECTED");
        GUI.Label(new Rect(preview.x + 14f, preview.y + 14f,
            preview.width - 28f, 48f), selectedTitle, trackStyle);
        var metadata = viralSelectedSong >= 0
            ? SettingsText(
                "隐藏标签与评分。先听声音，再读弹幕。\n试听片段  00:07",
                "TAGS AND SCORES STAY HIDDEN. TRUST THE ROOM.\nPREVIEW CLIP  00:07")
            : SettingsText("从左侧选择一首已发布歌曲。",
                "CHOOSE A RELEASED TRACK ON THE LEFT.");
        GUI.color = beatLavender;
        GUI.Label(new Rect(preview.x + 14f, preview.y + 68f,
            preview.width - 28f, 96f), metadata,
            new GUIStyle(phoneNavStyle)
            {
                alignment = TextAnchor.UpperLeft,
                wordWrap = true,
                fontSize = 11
            });
        GUI.color = Color.white;

        var rulesY = panel.y + 286f;
        var rulesTitleStyle = new GUIStyle(panelTitle)
        {
            fontSize = 18,
            fontStyle = FontStyle.Bold,
            normal = { textColor = Color.white }
        };
        GUI.Label(new Rect(panel.x + 16f, rulesY,
            panel.width - 32f, 28f),
            SettingsText("玩法", "HOW TO PLAY"), rulesTitleStyle);
        var rulesCard = new Rect(panel.x + 12f, rulesY + 34f,
            panel.width - 24f, 190f);
        DrawViralRoundedPanel(rulesCard,
            new Color(.035f, .026f, .052f, .96f),
            new Color(.30f, .20f, .39f, .92f));
        var rulesStyle = new GUIStyle(phoneNavStyle)
        {
            alignment = TextAnchor.UpperLeft,
            wordWrap = true,
            fontSize = 15,
            fontStyle = FontStyle.Normal,
            normal = { textColor = new Color(.95f, .93f, .97f) }
        };
        ClearViralCardStyleBackgrounds(rulesStyle);
        GUI.color = Color.white;
        GUI.Label(new Rect(rulesCard.x + 14f, rulesCard.y + 11f,
            rulesCard.width - 28f, rulesCard.height - 20f),
            SettingsText(
                "• 普通段落自动表演，观察弹幕正在期待什么\n\n• MOMENT 出现时从随机 3 张回应牌中选一张\n\n• 判定杆全程运行，选牌后点击节奏杆或按空格卡点\n\n• 观众反应会告诉你这次内容是否成立",
                "• WATCH CHAT TRENDS DURING AUTOMATIC SECTIONS\n\n• PICK 1 OF 3 RANDOM RESPONSE CARDS AT A MOMENT\n\n• LAND ONE SHORT TIMING WINDOW\n\n• LET THE CHAT TELL YOU IF THE CONTENT WORKED"),
            rulesStyle);
        GUI.color = Color.white;

        var publish = new Rect(panel.x + 16f, panel.yMax - 72f,
            panel.width - 32f, 52f);
        var ready = ViralChallengeReady();
        if (DrawViralButton(publish,
                SettingsText("开始直播", "START LIVE"),
                ready, false) &&
            UiButton(publish, GUIContent.none, GUIStyle.none))
            BeginViralChallengeLive();
    }

    private void DrawViralPredictionBar(float x, float y, float width,
        string label, int value, Color color)
    {
        GUI.Label(new Rect(x, y, 84f, 22f), label, phoneContactNameStyle);
        var bar = new Rect(x + 84f, y + 5f, width - 126f, 12f);
        GUI.color = new Color(.08f, .07f, .11f);
        GUI.DrawTexture(bar, whiteTexture);
        GUI.color = color;
        GUI.DrawTexture(new Rect(bar.x, bar.y,
            bar.width * Mathf.Clamp01(value / 100f), bar.height), whiteTexture);
        GUI.color = Color.white;
        GUI.Label(new Rect(x + width - 38f, y, 38f, 22f),
            value + "%", phoneNavStyle);
    }

    private void DrawViralLiveSidePanel(Rect panel)
    {
        DrawViralPanel(panel, new Color(.018f, .015f, .030f, .97f),
            beatRose);
        GUI.color = warning;
        GUI.DrawTexture(new Rect(panel.x + 16f, panel.y + 19f, 11f, 11f),
            whiteTexture);
        GUI.color = Color.white;
        GUI.Label(new Rect(panel.x + 36f, panel.y + 10f,
            panel.width - 156f, 30f),
            SettingsText("正在直播", "LIVE NOW"), new GUIStyle(subtitleStyle)
            {
                normal = { textColor = Color.white }
            });
        var remaining = ViralLiveSecondsRemaining();
        var urgent = remaining <= 10f;
        var countdownPulse = urgent
            ? .66f + Mathf.Sin(Time.unscaledTime * 8f) * .28f : 1f;
        var countdownStyle = new GUIStyle(subtitleStyle)
        {
            fontSize = 15,
            alignment = TextAnchor.MiddleRight,
            normal =
            {
                textColor = urgent
                    ? new Color(1f, .12f, .18f, countdownPulse)
                    : beatRose
            }
        };
        GUI.Label(new Rect(panel.xMax - 132f, panel.y + 10f,
                116f, 30f),
            SettingsText("剩余 ", "LEFT ") + ViralLiveCountdownText(),
            countdownStyle);

        var viewers = new Rect(panel.x + 16f, panel.y + 54f,
            panel.width - 32f, 92f);
        DrawViralPanel(viewers, new Color(.040f, .030f, .056f),
            new Color(.20f, .13f, .28f));
        GUI.color = beatLavender;
        GUI.Label(new Rect(viewers.x, viewers.y + 8f, viewers.width, 20f),
            SettingsText("实时观看", "LIVE VIEWERS"), phoneNavStyle);
        GUI.color = Color.white;
        var numberStyle = new GUIStyle(titleStyle)
        {
            fontSize = 31,
            alignment = TextAnchor.MiddleCenter
        };
        GUI.Label(new Rect(viewers.x, viewers.y + 28f, viewers.width, 50f),
            ViralCompactNumber(viralViewers), numberStyle);

        GUI.Label(new Rect(panel.x + 16f, panel.y + 166f,
            panel.width - 32f, 24f),
            SettingsText("直播热度", "LIVE HYPE"), phoneContactNameStyle);
        var hypeBar = new Rect(panel.x + 16f, panel.y + 198f,
            panel.width - 70f, 18f);
        GUI.color = new Color(.08f, .07f, .11f);
        GUI.DrawTexture(hypeBar, whiteTexture);
        GUI.color = viralHype >= 70f ? beatRose : beatLavender;
        GUI.DrawTexture(new Rect(hypeBar.x, hypeBar.y,
            hypeBar.width * viralHype / 100f, hypeBar.height), whiteTexture);
        GUI.color = Color.white;
        GUI.Label(new Rect(hypeBar.xMax + 7f, hypeBar.y - 3f, 42f, 24f),
            Mathf.RoundToInt(viralHype) + "%", phoneNavStyle);

        var statusY = panel.y + 248f;
        GUI.color = viralSuccessStreak > 1 ? acid : beatLavender;
        GUI.Label(new Rect(panel.x + 16f, statusY,
                panel.width - 32f, 28f),
            viralSuccessStreak > 1
                ? "HYPE CHAIN  ×" + viralSuccessStreak
                : SettingsText("普通直播中", "STREAMING"),
            new GUIStyle(phoneContactNameStyle)
            {
                fontSize = 14,
                alignment = TextAnchor.MiddleCenter
            });
        GUI.color = beatLavender;
        GUI.Label(new Rect(panel.x + 16f, statusY + 38f,
                panel.width - 32f, 24f),
            SettingsText("其他收益将在结算时统一展示",
                "REWARDS ARE REVEALED AFTER THE STREAM"),
            new GUIStyle(phoneNavStyle)
            {
                fontSize = 10,
                alignment = TextAnchor.MiddleCenter,
                wordWrap = true
            });
        GUI.color = Color.white;
    }

    private void DrawViralFloatingFeedback(Rect panel, float resultRowY)
    {
        var now = Time.unscaledTime;
        for (var i = 0; i < viralFloatingFeedbackPool.Length; i++)
        {
            var item = viralFloatingFeedbackPool[i];
            if (!item.active || now < item.bornAt) continue;
            var age = now - item.bornAt;
            if (age >= item.duration)
            {
                item.active = false;
                viralFloatingFeedbackPool[i] = item;
                continue;
            }
            var progress = Mathf.Clamp01(age / item.duration);
            var pop = 1f + Mathf.Sin(Mathf.Min(1f, progress * 2.4f) *
                Mathf.PI) * .18f;
            var fade = Mathf.Clamp01(1f - (progress - .70f) / .30f);
            var color = item.color;
            color.a = fade;
            var style = new GUIStyle(subtitleStyle)
            {
                fontSize = Mathf.RoundToInt(14f * pop),
                alignment = TextAnchor.MiddleRight,
                normal = { textColor = color }
            };
            var baseY = resultRowY + item.lane * 50f + 7f;
            GUI.Label(new Rect(panel.xMax - 176f,
                    baseY - progress * 24f, 154f, 28f),
                item.text, style);
        }
    }

    private static string SignedViralNumber(int value)
    {
        return (value >= 0 ? "+" : "-") +
               ViralCompactNumber(Mathf.Abs(value));
    }

    private string ViralLiveViralStatus()
    {
        var budget = ViralCareerRewardBudget();
        if (viralLiveViralGain >= budget.traffic * .65f)
            return SettingsText("正在出圈", "BREAKOUT");
        if (viralLiveViralGain >= budget.traffic * .25f)
            return SettingsText("快速扩散", "SPREADING");
        return SettingsText("正在升温", "WARMING UP");
    }

    private string ViralLiveFanStatus()
    {
        var budget = ViralCareerRewardBudget();
        if (viralLiveFansGain >= budget.fans * .65f)
            return SettingsText("大量关注", "FLOCKING IN");
        if (viralLiveFansGain >= budget.fans * .25f)
            return SettingsText("持续增长", "GROWING");
        return SettingsText("正在观察", "WATCHING");
    }

    private string ViralLiveStreetStatus()
    {
        if (viralLiveStreetGain >= ViralCareerRewardBudget().reputation * .5f)
            return SettingsText("圈内认可", "RESPECTED");
        if (viralLiveStreetGain < 0)
            return SettingsText("正在掉价", "LOSING FACE");
        return SettingsText("态度保留", "UNDECIDED");
    }

    private static int ViralResultPercent(int value, float benchmark,
        bool signed)
    {
        var percent = Mathf.RoundToInt(value / Mathf.Max(1f, benchmark) * 100f);
        return signed ? Mathf.Clamp(percent, -100, 100)
            : Mathf.Clamp(percent, 0, 100);
    }

    private void DrawViralResultMeter(Rect rect, string icon, string label,
        int percent, Color positiveColor, string displayValue = null)
    {
        var activeColor = percent < 0 ? warning : positiveColor;
        var iconStyle = new GUIStyle(subtitleStyle)
        {
            fontSize = 18,
            alignment = TextAnchor.MiddleCenter,
            normal = { textColor = activeColor }
        };
        var labelStyle = new GUIStyle(phoneContactNameStyle)
        {
            fontSize = 10,
            alignment = TextAnchor.MiddleLeft,
            clipping = TextClipping.Clip,
            normal = { textColor = new Color(.92f, .91f, .95f) }
        };
        GUI.Label(new Rect(rect.x, rect.y, 25f, rect.height), icon, iconStyle);
        GUI.Label(new Rect(rect.x + 29f, rect.y, 70f, rect.height), label,
            labelStyle);

        var bar = new Rect(rect.x + 101f, rect.center.y - 7f,
            rect.width - 158f, 14f);
        GUI.color = new Color(.055f, .052f, .068f, 1f);
        GUI.DrawTexture(bar, whiteTexture);
        const int segmentCount = 10;
        const float gap = 2f;
        var segmentWidth = (bar.width - gap * (segmentCount - 1)) /
                           segmentCount;
        var filled = Mathf.CeilToInt(Mathf.Abs(percent) * .1f);
        for (var segment = 0; segment < segmentCount; segment++)
        {
            GUI.color = segment < filled
                ? activeColor
                : new Color(.105f, .102f, .125f, 1f);
            GUI.DrawTexture(new Rect(bar.x + segment * (segmentWidth + gap),
                bar.y + 1f, segmentWidth, bar.height - 2f), whiteTexture);
        }
        GUI.color = Color.white;
        var valueStyle = new GUIStyle(subtitleStyle)
        {
            fontSize = 15,
            alignment = TextAnchor.MiddleRight,
            normal = { textColor = activeColor }
        };
        GUI.Label(new Rect(rect.xMax - 52f, rect.y, 52f, rect.height),
            string.IsNullOrEmpty(displayValue) ? percent + "%" : displayValue,
            valueStyle);
    }

    private void DrawViralResultSidePanel(Rect panel)
    {
        var typeColor = viralChallengeRecord.challengeType == "VIRAL"
            ? beatRose : viralChallengeRecord.challengeType == "COOL"
                ? acid : beatLavender;
        DrawViralPanel(panel, new Color(.018f, .015f, .030f, .97f),
            typeColor);
        GUI.Label(new Rect(panel.x + 16f, panel.y + 9f,
            panel.width - 32f, 24f), "LIVE RESULT",
            new GUIStyle(subtitleStyle)
            {
                fontSize = 14,
                normal = { textColor = Color.white }
            });
        var typeStyle = new GUIStyle(titleStyle)
        {
            fontSize = 20,
            alignment = TextAnchor.MiddleLeft
        };
        GUI.color = typeColor;
        GUI.Label(new Rect(panel.x + 16f, panel.y + 35f,
            94f, 30f), viralChallengeRecord.challengeType,
            typeStyle);
        GUI.color = Color.white;
        var peakCopy = SettingsText("开播 ", "LIVE ") +
                       ViralCompactNumber(
                           viralChallengeRecord.startingViewers) + "  →  " +
                       SettingsText("峰值 ", "PEAK ") +
                       ViralCompactNumber(viralChallengeRecord.peakViewers);
        GUI.Label(new Rect(panel.x + 112f, panel.y + 39f,
            panel.width - 128f, 22f), peakCopy,
            new GUIStyle(phoneNavStyle)
            {
                fontSize = 9,
                alignment = TextAnchor.MiddleRight,
                normal = { textColor = beatLavender }
            });

        var meterPanel = new Rect(panel.x + 10f, panel.y + 72f,
            panel.width - 20f, 132f);
        DrawViralRoundedPanel(meterPanel, new Color(.012f, .013f, .019f),
            new Color(.085f, .080f, .105f));
        var rewardBudget = ViralCareerRewardBudget();
        var viralPercent = ViralResultPercent(
            viralChallengeRecord.viralGain, rewardBudget.traffic, false);
        var fanPercent = ViralResultPercent(
            viralChallengeRecord.fansGain, rewardBudget.fans, false);
        var streetPercent = ViralResultPercent(
            viralChallengeRecord.streetCredGain, rewardBudget.reputation, true);
        DrawViralResultMeter(new Rect(meterPanel.x + 8f, meterPanel.y + 4f,
                meterPanel.width - 16f, 38f), "🔥", "Viral", viralPercent,
            new Color(.48f, .18f, .96f));
        DrawViralResultMeter(new Rect(meterPanel.x + 8f, meterPanel.y + 46f,
                meterPanel.width - 16f, 38f), "👥", "Fans", fanPercent,
            new Color(.42f, .30f, .90f),
            "+" + ViralCompactNumber(viralChallengeRecord.fansGain));
        DrawViralResultMeter(new Rect(meterPanel.x + 8f, meterPanel.y + 88f,
                meterPanel.width - 16f, 38f), "♛", "Street Cred",
            streetPercent, new Color(1f, .68f, .16f),
            (viralChallengeRecord.streetCredGain >= 0 ? "+" : "") +
            viralChallengeRecord.streetCredGain);

        GUI.Label(new Rect(panel.x + 14f, panel.y + 207f,
                panel.width - 28f, 20f),
            SettingsText("切片收益  +¥", "CLIP PAYOUT  +¥") +
            ViralCompactNumber(viralChallengeRecord.moneyEarned),
            new GUIStyle(phoneNavStyle)
            {
                fontSize = 9,
                alignment = TextAnchor.MiddleRight,
                normal = { textColor = new Color(1f, .76f, .18f) }
            });

        GUI.Label(new Rect(panel.x + 14f, panel.y + 226f,
                panel.width - 28f, 20f),
            SettingsText("热度爆发  ", "GIFT RUSHES  ") +
            viralChallengeRecord.giftRushCount + SettingsText(" 次", "") +
            SettingsText("  ·  礼物收入  +¥", "  ·  GIFTS  +¥") +
            ViralCompactNumber(viralChallengeRecord.giftIncome),
            new GUIStyle(phoneNavStyle)
            {
                fontSize = 9,
                alignment = TextAnchor.MiddleRight,
                normal = { textColor = beatRose }
            });

        var moments = viralChallengeRecord.topChat;
        var momentCount = moments == null ? 0 : Mathf.Min(10, moments.Length);
        GUI.Label(new Rect(panel.x + 14f, panel.y + 252f,
                panel.width - 28f, 26f),
            SettingsText("🔥 TOP 10 弹幕总结", "🔥 TOP 10 CHAT RECAP"),
            new GUIStyle(subtitleStyle)
            {
                fontSize = 12,
                alignment = TextAnchor.MiddleLeft,
                normal = { textColor = Color.white }
            });
        GUI.Label(new Rect(panel.xMax - 58f, panel.y + 254f, 42f, 22f),
            momentCount + "/10", new GUIStyle(phoneNavStyle)
            {
                fontSize = 9,
                alignment = TextAnchor.MiddleRight,
                normal = { textColor = beatLavender }
            });
        for (var i = 0; i < momentCount; i++)
        {
            var item = new Rect(panel.x + 14f, panel.y + 280f + i * 26f,
                panel.width - 28f, 23f);
            DrawViralTopChatEntry(item, moments[i], i + 1);
        }
        if (momentCount == 0)
        {
            GUI.color = beatLavender;
            GUI.Label(new Rect(panel.x + 16f, panel.y + 294f,
                    panel.width - 32f, 42f),
                SettingsText("本场没有形成爆评。", "NO CHAT MOMENTS LANDED."),
                phoneNavStyle);
            GUI.color = Color.white;
        }

        var back = new Rect(panel.x + 16f, panel.yMax - 54f,
            panel.width - 32f, 42f);
        if (DrawViralButton(back, SettingsText("完成并返回互联网",
                "BACK TO INTERNET"), true, true) &&
            UiButton(back, GUIContent.none, GUIStyle.none))
            ExitViralChallenge();
    }

    private void DrawViralChallengeLive()
    {
        var rhythmPanel = ViralLiveRhythmPanelRect();
        DrawViralChallengeHeader(false);
        var stagePanel = new Rect(8f, 78f, 1164f, 360f);
        DrawViralPanel(stagePanel, new Color(.010f, .008f, .018f, .98f),
            new Color(.22f, .12f, .30f));
        var room = new Rect(stagePanel.x + 5f, stagePanel.y + 5f,
            stagePanel.width - 10f, stagePanel.height - 10f);
        var liveMatrix = GUI.matrix;
        if (viralGiftRushFx != null && viralGiftRushFx.IsRushActive)
        {
            var center = room.center + viralGiftRushFx.CameraShake;
            GUI.matrix = liveMatrix * Matrix4x4.TRS(center,
                Quaternion.identity, Vector3.one * viralGiftRushFx.CameraScale) *
                Matrix4x4.TRS(-room.center, Quaternion.identity, Vector3.one);
        }
        DrawViralRoom(room, true);
        DrawViralRoomHitFlash(room);
        DrawViralCompactPerformers(room);
        DrawViralLiveComments(room);
        GUI.matrix = liveMatrix;
        if (viralGiftRushFx != null)
            viralGiftRushFx.Draw(room, whiteTexture, subtitleStyle,
                beatRose, beatLavender, acid);
        DrawViralHypeStateBanner(room);

        var livePulse = .70f + Mathf.Sin(Time.unscaledTime * 7f) * .28f;
        GUI.color = new Color(1f, .08f, .20f, livePulse);
        GUI.DrawTexture(new Rect(room.xMax - 86f, room.y + 13f, 8f, 8f),
            whiteTexture);
        var liveStyle = new GUIStyle(phoneNavStyle)
        {
            fontSize = 11,
            alignment = TextAnchor.MiddleLeft,
            normal = { textColor = Color.white }
        };
        GUI.color = Color.white;
        GUI.Label(new Rect(room.xMax - 70f, room.y + 7f, 56f, 22f),
            ViralLiveGuideActive() ? SettingsText("待开播", "READY") : "LIVE",
            liveStyle);

        var flow = new Rect(room.center.x - 110f,
            room.yMax - 52f, 220f, 30f);
        var hypeBand = ViralHypePolicy.Band(viralHype);
        var flowColor = hypeBand == ViralHypeBand.Viral ? warning :
            hypeBand == ViralHypeBand.Hot ? beatRose : beatLavender;
        DrawViralRoundedPanel(flow, new Color(.018f, .015f, .026f, .92f),
            flowColor);
        var flowStyle = new GUIStyle(phoneContactNameStyle)
        {
            fontSize = 14,
            alignment = TextAnchor.MiddleCenter,
            normal = { textColor = flowColor }
        };
        GUI.Label(flow, ViralHypeBandLabel(hypeBand), flowStyle);
        DrawViralAnimatedJudgement(new Rect(room.center.x - 122f,
            room.yMax - 90f, 244f, 36f));
        DrawViralFloatingFeedback(room, room.y + 120f);
        DrawViralRightHypeMeter(room);

        DrawViralRhythmChallenge(rhythmPanel);
        DrawViralLiveGuide(room, rhythmPanel);
    }

    private void DrawViralRightHypeMeter(Rect room)
    {
        var rushScale = viralGiftRushFx == null ? 1f :
            viralGiftRushFx.HypeScale;
        var rushShake = viralGiftRushFx == null ? 0f :
            viralGiftRushFx.HypeShakeX;
        var panel = new Rect(room.x + 20f + rushShake, room.y + 48f,
            164f, 246f);
        var band = ViralHypePolicy.Band(viralHype);
        var color = band == ViralHypeBand.Viral ? warning :
            band == ViralHypeBand.Hot ? beatRose :
            band == ViralHypeBand.Cold ? new Color(.60f, .53f, .68f) :
            beatLavender;
        var pulse = band == ViralHypeBand.Viral
            ? .74f + Mathf.Sin(Time.unscaledTime * 10f) * .24f : 1f;
        var changeAge = Time.unscaledTime - viralLastHypeChangeAt;
        var changeFlash = changeAge >= 0f && changeAge < .30f
            ? 1f - changeAge / .30f : 0f;
        var fill = new Color(.016f + changeFlash * .08f,
            .012f, .026f + changeFlash * .05f, .94f);
        DrawViralRoundedPanel(panel, fill,
            new Color(color.r, color.g, color.b, pulse));

        var title = new GUIStyle(phoneContactNameStyle)
        {
            fontSize = 13,
            alignment = TextAnchor.MiddleCenter,
            normal = { textColor = Color.white }
        };
        GUI.Label(new Rect(panel.x + 8f, panel.y + 8f,
            panel.width - 16f, 24f),
            SettingsText("直播热度", "LIVE HYPE"), title);
        var hypeNumber = new Rect(panel.x + 8f, panel.y + 30f,
            panel.width - 16f, 42f);
        if (rushScale > 1f)
        {
            var center = hypeNumber.center;
            hypeNumber.width *= rushScale;
            hypeNumber.height *= rushScale;
            hypeNumber.center = center;
        }
        GUI.Label(hypeNumber, Mathf.RoundToInt(viralHype) + "%",
            new GUIStyle(titleStyle)
            {
                fontSize = Mathf.RoundToInt(31f * rushScale),
                alignment = TextAnchor.MiddleCenter,
                normal = { textColor = color }
            });

        var bar = new Rect(panel.x + 20f, panel.y + 80f, 38f, 138f);
        GUI.color = new Color(.055f, .048f, .075f, 1f);
        GUI.DrawTexture(bar, whiteTexture);
        var filledHeight = bar.height * Mathf.Clamp01(viralHype / 100f);
        GUI.color = new Color(color.r, color.g, color.b, pulse);
        GUI.DrawTexture(new Rect(bar.x, bar.yMax - filledHeight,
            bar.width, filledHeight), whiteTexture);
        var rushFlash = viralGiftRushFx == null ? 0f :
            viralGiftRushFx.HypeFlash;
        if (rushFlash > 0f)
        {
            GUI.color = new Color(1f, 1f, 1f, rushFlash * .58f);
            GUI.DrawTexture(bar, whiteTexture);
        }
        for (var segment = 1; segment < 10; segment++)
        {
            GUI.color = new Color(.02f, .016f, .03f, .68f);
            var y = bar.y + bar.height * segment / 10f;
            GUI.DrawTexture(new Rect(bar.x, y, bar.width, 2f), whiteTexture);
        }

        GUI.color = color;
        GUI.Label(new Rect(panel.x + 68f, panel.y + 87f,
            panel.width - 76f, 40f), ViralHypeBandLabel(band),
            new GUIStyle(phoneNavStyle)
            {
                fontSize = 11,
                alignment = TextAnchor.MiddleCenter,
                wordWrap = true,
                normal = { textColor = color }
            });
        if (changeAge >= 0f && changeAge < 2.4f &&
            Mathf.Abs(viralLastHypeChange) >= .5f)
        {
            var positive = viralLastHypeChange > 0f;
            GUI.color = positive ? acid : warning;
            GUI.Label(new Rect(panel.x + 68f, panel.y + 137f,
                panel.width - 76f, 44f),
                (positive ? "▲ +" : "▼ ") +
                Mathf.RoundToInt(viralLastHypeChange),
                new GUIStyle(subtitleStyle)
                {
                    fontSize = 21,
                    alignment = TextAnchor.MiddleCenter,
                    normal = { textColor = positive ? acid : warning }
                });
        }
        GUI.color = new Color(.78f, .74f, .82f);
        GUI.Label(new Rect(panel.x + 66f, panel.y + 189f,
            panel.width - 72f, 34f),
            SettingsText("观众气氛", "CROWD\nENERGY"),
            new GUIStyle(phoneNavStyle)
            {
                fontSize = 9,
                alignment = TextAnchor.MiddleCenter,
                wordWrap = true
            });
        GUI.color = Color.white;
    }

    private void DrawViralHypeStateBanner(Rect room)
    {
        if (Time.unscaledTime >= viralHypeStateBannerUntil ||
            string.IsNullOrEmpty(viralHypeStateBanner)) return;
        var remaining = viralHypeStateBannerUntil - Time.unscaledTime;
        var alpha = Mathf.Clamp01(remaining / .42f);
        var band = ViralHypePolicy.Band(viralTargetHype);
        var color = band == ViralHypeBand.Viral ? warning :
            band == ViralHypeBand.Hot ? beatRose :
            band == ViralHypeBand.Cold ? new Color(.66f, .58f, .72f) : acid;
        var scalePulse = band == ViralHypeBand.Viral
            ? Mathf.Sin(Time.unscaledTime * 11f) * 2f : 0f;
        var style = new GUIStyle(titleStyle)
        {
            fontSize = Mathf.RoundToInt((band == ViralHypeBand.Viral
                ? 24f : 18f) + scalePulse),
            alignment = TextAnchor.MiddleCenter,
            normal = { textColor = new Color(color.r, color.g, color.b,
                alpha) }
        };
        GUI.Label(new Rect(room.x + room.width * .25f, room.y + 22f,
            room.width * .50f, 42f), viralHypeStateBanner, style);
    }

    private void DrawViralCompactPerformers(Rect room)
    {
        var rawElapsed = Mathf.Max(0f,
            Time.unscaledTime - viralActionStartedAt);
        var elapsed = rawElapsed / ViralActionAnimationSeconds *
            ViralActionChoreographySeconds;
        var action = viralActiveAction >= 0 &&
                     rawElapsed < ViralActionAnimationSeconds
            ? viralActiveAction : -1;
        var beat = Mathf.Sin(elapsed * 7.4f);
        var doubleBeat = Mathf.Sin(elapsed * 14.8f);
        var playerX = 0f;
        var playerY = beat * 4f;
        var influencerX = 0f;
        var influencerY = -beat * 3f;
        var playerTilt = 0f;
        var influencerTilt = 0f;

        switch (action)
        {
            case 0: // Head nod: confident lean on the beat.
                playerX = 10f + beat * 5f;
                playerY = Mathf.Abs(doubleBeat) * -6f;
                break;
            case 1: // Finger gun: repeated forward hit.
                playerX = Mathf.Max(0f, doubleBeat) * 18f;
                influencerX = -Mathf.Max(0f, doubleBeat) * 6f;
                break;
            case 2: // Hand dance: fast mirrored side-to-side motion.
                playerX = Mathf.Sin(elapsed * 10.5f) * 13f;
                influencerX = -Mathf.Sin(elapsed * 10.5f) * 8f;
                playerY = -Mathf.Abs(doubleBeat) * 7f;
                break;
            case 3: // Finger heart: both performers bounce inward.
                playerX = 8f + beat * 7f;
                influencerX = -8f - beat * 7f;
                playerY = influencerY = -Mathf.Abs(doubleBeat) * 8f;
                break;
            case 4: // Shrug: deliberately awkward, loose wobble.
                playerX = Mathf.Sin(elapsed * 13f) * 9f;
                playerY = Mathf.Abs(beat) * 5f;
                influencerX = Mathf.Sin(elapsed * 4f) * 4f;
                break;
            case 5: // Wave: broad, readable side sway.
                playerX = Mathf.Sin(elapsed * 5.2f) * 22f;
                influencerX = Mathf.Sin(elapsed * 5.2f + 1.4f) * 9f;
                playerY = -Mathf.Abs(beat) * 4f;
                break;
            case 6: // Fall: both performers collapse for a sync-fail gag.
                var fall = Mathf.SmoothStep(0f, 1f,
                    Mathf.Clamp01(elapsed / .42f));
                playerX = -28f * fall;
                influencerX = 24f * fall;
                playerY = 62f * fall;
                influencerY = 58f * fall;
                playerTilt = fall;
                influencerTilt = fall;
                break;
            case 7: // Cute dance: both performers bounce together.
                playerX = beat * 12f;
                influencerX = -beat * 12f;
                playerY = Mathf.Abs(doubleBeat) * -10f;
                influencerY = Mathf.Abs(doubleBeat) * -8f;
                break;
        }

        var player = new Rect(room.center.x - 148f + playerX,
            room.y + 102f + playerY, 134f + playerTilt * 46f,
            214f - playerTilt * 92f);
        var influencer = new Rect(room.center.x + 28f + influencerX,
            room.y + 94f + influencerY, 138f + influencerTilt * 42f,
            222f - influencerTilt * 96f);
        if (viralMomentInteractionState ==
                ViralMomentInteractionState.CardSelect ||
            viralMomentInteractionState ==
                ViralMomentInteractionState.CardLocked ||
            viralMomentInteractionState == ViralMomentInteractionState.Timing)
        {
            ScaleViralRectFromBottom(ref player, 1.10f, 1.10f, -8f);
            ScaleViralRectFromBottom(ref influencer, 1.10f, 1.10f, -8f);
            player.x -= 12f;
            influencer.x += 12f;
        }
        ApplyViralHitPose(ref player, ref influencer);
        DrawViralPerformer(player, true);
        DrawViralPerformer(influencer, false);
        DrawViralPhoneRig(new Rect(room.center.x - 112f,
            room.yMax - 142f, 224f, 134f));

        if (action >= 0)
        {
            var actionStyle = new GUIStyle(phoneContactNameStyle)
            {
                fontSize = 13,
                alignment = TextAnchor.MiddleCenter
            };
            GUI.color = viralCurrentActionResult == ViralActionResult.Meme
                ? beatRose : viralCurrentActionResult == ViralActionResult.Cool
                    ? acid : beatLavender;
            GUI.Label(new Rect(room.center.x - 170f, room.y + 76f,
                340f, 24f),
                ViralActionName(action) + "  //  " +
                viralRhythmJudgement, actionStyle);
            GUI.color = Color.white;
        }

        if (Time.unscaledTime < viralMomentUntil)
        {
            var combo = ActiveViralCombo();
            var pulse = .72f + Mathf.Sin(Time.unscaledTime * 14f) * .22f;
            var banner = new Rect(room.center.x - 185f,
                room.yMax - 39f, 370f, 31f);
            GUI.color = new Color(beatRose.r, beatRose.g, beatRose.b, pulse);
            GUI.DrawTexture(banner, whiteTexture);
            GUI.color = Color.white;
            GUI.Label(banner, "🔥 VIRAL MOMENT // " +
                (combo == null ? "CLIPPED LIVE" :
                    SettingsText(combo.zh, combo.en)),
                phoneContactNameStyle);
        }
    }

    private void DrawViralCompactLiveStatus(Rect room)
    {
        var live = new Rect(room.x + 204f, room.y + 9f, 132f, 48f);
        GUI.color = Color.white;
        var labelStyle = new GUIStyle(phoneNavStyle)
        {
            fontSize = 11,
            alignment = TextAnchor.MiddleLeft,
            normal = { textColor = new Color(.88f, .86f, .91f) }
        };
        GUI.Label(new Rect(live.x + 2f, live.y,
            live.width - 8f, 19f), "Fans", labelStyle);
        DrawViralAudienceIcon(new Rect(live.x, live.y + 22f, 24f, 20f));
        var audienceStyle = new GUIStyle(subtitleStyle)
        {
            fontSize = 17,
            alignment = TextAnchor.MiddleLeft,
            normal = { textColor = Color.white }
        };
        GUI.Label(new Rect(live.x + 29f, live.y + 19f,
            live.width - 35f, 27f),
            ViralCompactNumber(CurrentViralAudienceCount()), audienceStyle);
        GUI.color = new Color(1f, 1f, 1f, .13f);
        GUI.DrawTexture(new Rect(live.xMax - 1f, live.y + 5f,
            1f, 38f), whiteTexture);
        GUI.color = Color.white;

        if (viralChallengePhase != ViralChallengePhase.Live) return;
        var bar = new Rect(room.x + 12f, room.yMax - 18f,
            room.width - 24f, 8f);
        GUI.color = new Color(.06f, .045f, .08f, .92f);
        GUI.DrawTexture(bar, whiteTexture);
        GUI.color = viralHype >= 70f ? beatRose : beatLavender;
        GUI.DrawTexture(new Rect(bar.x, bar.y,
            bar.width * viralHype / 100f, bar.height), whiteTexture);
        GUI.color = Color.white;
    }

    private void DrawViralAudienceIcon(Rect rect)
    {
        EnsureViralSongCardTextures();
        GUI.color = beatLavender;
        GUI.DrawTexture(new Rect(rect.x + 4f, rect.y, 8f, 8f),
            viralCircleMaskTexture, ScaleMode.StretchToFill, true);
        GUI.DrawTexture(new Rect(rect.x + 1f, rect.y + 8f, 14f, 11f),
            viralCircleMaskTexture, ScaleMode.StretchToFill, true);
        GUI.color = new Color(.91f, .72f, 1f);
        GUI.DrawTexture(new Rect(rect.x + 14f, rect.y + 2f, 7f, 7f),
            viralCircleMaskTexture, ScaleMode.StretchToFill, true);
        GUI.DrawTexture(new Rect(rect.x + 11f, rect.y + 9f, 12f, 10f),
            viralCircleMaskTexture, ScaleMode.StretchToFill, true);
        GUI.color = Color.white;
    }

    private int CurrentViralAudienceCount()
    {
        if (viralChallengePhase == ViralChallengePhase.Live)
            return Mathf.Max(0, viralViewers);
        if (viralChallengePhase == ViralChallengePhase.Results)
            return Mathf.Max(0, viralChallengeRecord.peakViewers);
        return PredictViralAudienceCount();
    }

    private int PredictViralAudienceCount()
    {
        var audience = Mathf.Max(480, 620 + fans * 7 +
            internetTraffic / 26);
        var songHeat = ChallengeSongPopularity(viralSelectedSong);
        var archiveScore = ViralSongScore(viralSelectedSong);
        audience += Mathf.Max(songHeat / 18,
            archiveScore * 18 + Mathf.Max(0, viralSelectedSong) * 83);
        for (var slot = 0; slot < viralSelectedActions.Length; slot++)
        {
            var action = viralSelectedActions[slot];
            if (action < 0) continue;
            var result = EvaluateViralAction(viralSelectedSong, action,
                slot > 0 ? viralSelectedActions[slot - 1] : -1);
            switch (result)
            {
                case ViralActionResult.Cool:
                    audience += 420 + songHeat / 24 + slot * 170;
                    break;
                case ViralActionResult.Meme:
                    audience += 1100 + songHeat / 12 + slot * 520;
                    break;
                default:
                    audience = Mathf.Max(120,
                        audience - 160 - slot * 90);
                    break;
            }
        }
        if (viralSelectedActions[2] >= 0)
        {
            var combo = ActiveViralCombo();
            if (combo != null)
                audience += combo.result == "MEME" ? 5200 : 3100;
        }
        return Mathf.Max(0, audience);
    }

    private void DrawViralRoomHitFlash(Rect room)
    {
        if (viralHitFeedbackGrade != ViralTimingGrade.Perfect) return;
        var age = ViralHitFeedbackAge();
        if (age < 0f || age > .14f) return;
        var progress = Mathf.Clamp01(age / .14f);
        var nodeIntensity = ViralHitNodeIntensity();
        var flash = (1f - progress) * .10f * nodeIntensity;
        var color = viralHitFeedbackNodeType == ViralNodeType.Viral
            ? new Color(1f, .08f, .27f, flash * 1.30f)
            : progress < .25f
                ? new Color(1f, 1f, 1f, flash)
                : new Color(.72f, .14f, 1f, flash);
        GUI.color = color;
        GUI.DrawTexture(room, whiteTexture);
        if (viralHitFeedbackNodeType == ViralNodeType.Viral)
        {
            GUI.color = new Color(1f, .12f, .32f,
                (1f - progress) * .42f);
            GUI.DrawTexture(new Rect(room.x + room.width * .18f,
                room.y + 34f, room.width * .24f, 5f), whiteTexture);
            GUI.DrawTexture(new Rect(room.x + room.width * .58f,
                room.y + 34f, room.width * .24f, 5f), whiteTexture);
        }
        GUI.color = Color.white;
    }

    private void DrawViralRoom(Rect rect, bool live)
    {
        var roomTexture = viralChallengeRoomTexture != null
            ? viralChallengeRoomTexture
            : internetStudioTexture;
        if (roomTexture != null)
        {
            GUI.color = live
                ? new Color(1f, .94f, 1f, 1f)
                : new Color(.88f, .82f, .92f, 1f);
            GUI.DrawTexture(rect, roomTexture, ScaleMode.ScaleAndCrop);
        }
        GUI.color = new Color(.015f, .010f, .025f, live ? .08f : .14f);
        GUI.DrawTexture(rect, whiteTexture);
        GUI.color = Color.white;
        if (!live)
        {
            DrawViralPerformer(new Rect(rect.center.x - 150f,
                rect.y + 104f, 136f, 218f), true);
            DrawViralPerformer(new Rect(rect.center.x + 28f,
                rect.y + 96f, 140f, 226f), false);
            DrawViralPhoneRig(new Rect(rect.center.x - 112f,
                rect.yMax - 142f, 224f, 134f));
        }
    }

    private void DrawViralPerformers(Rect live)
    {
        var rawElapsed = Mathf.Max(0f,
            Time.unscaledTime - viralActionStartedAt);
        var elapsed = rawElapsed / ViralActionAnimationSeconds *
            ViralActionChoreographySeconds;
        var bounce = Mathf.Sin(elapsed * 8.2f) * 7f;
        var currentAction = viralActiveAction >= 0 &&
                            rawElapsed < ViralActionAnimationSeconds
            ? viralActiveAction : -1;
        var sway = currentAction == 2 ? Mathf.Min(1f, elapsed / 1.4f) * 56f :
            currentAction == 5 ? Mathf.Sin(elapsed * 2.4f) * 28f :
            currentAction == 6 ? Mathf.Sin(elapsed * 4f) * 18f : 0f;
        var player = new Rect(live.center.x - 250f + sway,
            live.y + 150f + (currentAction == 2 ? elapsed * 24f : bounce),
            210f, 310f);
        var influencer = new Rect(live.center.x + 42f - sway * .25f,
            live.y + 142f - bounce * .6f, 210f, 318f);
        ApplyViralHitPose(ref player, ref influencer);
        DrawViralPerformer(player, true);
        DrawViralPerformer(influencer, false);
        DrawViralPhoneRig(new Rect(live.center.x - 64f,
            live.yMax - 238f, 128f, 214f));

        if (currentAction >= 0)
        {
            var actionStyle = new GUIStyle(titleStyle)
            {
                fontSize = 24,
                alignment = TextAnchor.MiddleCenter
            };
            GUI.color = viralCurrentActionResult == ViralActionResult.Meme
                ? beatRose : viralCurrentActionResult == ViralActionResult.Cool
                    ? acid : beatLavender;
            GUI.Label(new Rect(live.center.x - 210f, live.y + 76f,
                420f, 46f),
                ViralActionName(currentAction) + "  //  " +
                viralRhythmJudgement, actionStyle);
            GUI.color = Color.white;
        }
        if (Time.unscaledTime < viralMomentUntil)
        {
            var combo = ActiveViralCombo();
            var pulse = .78f + Mathf.Sin(Time.unscaledTime * 15f) * .22f;
            GUI.color = new Color(beatRose.r, beatRose.g, beatRose.b, pulse);
            GUI.DrawTexture(new Rect(live.center.x - 250f, live.y + 116f,
                500f, 50f), whiteTexture);
            GUI.color = Color.white;
            GUI.Label(new Rect(live.center.x - 250f, live.y + 116f,
                500f, 50f),
                "🔥 VIRAL MOMENT! // " +
                (combo == null ? "CLIPPED LIVE" :
                    SettingsText(combo.zh, combo.en)),
                titleStyle);
        }
    }

    private void DrawViralPerformer(Rect rect, bool player)
    {
        var frame = 0;
        var actionSheet = player
            ? ActiveViralPlayerActionSheet(out frame)
            : ActiveViralInfluencerActionSheet(out frame);
        var sheet = player
            ? actionSheet != null ? actionSheet : dissPlayerFramesTexture
            : actionSheet != null ? actionSheet
            : viralInfluencerFramesTexture != null
                ? viralInfluencerFramesTexture : dissOpponentFramesTexture;
        if (sheet != null)
        {
            if (player && actionSheet == null)
                frame = Mathf.FloorToInt((Time.unscaledTime * 5f) % 4f);
            else if (!player && actionSheet == null)
                frame = CurrentViralInfluencerFrame();
            if (!player)
            {
                // The influencer sheet contains more horizontal breathing
                // room than the player sheet. Correct it here so KID VIRAL keeps
                // a natural body proportion wherever the shared renderer is
                // used.
                var correctedWidth = rect.width * 1.25f;
                rect.x = rect.center.x - correctedWidth * .5f;
                rect.width = correctedWidth;
                if (viralChallengePhase == ViralChallengePhase.Setup)
                {
                    rect.x += Mathf.Sin(Time.unscaledTime * 1.55f) * 4f;
                    rect.y -= Mathf.Abs(Mathf.Sin(
                        Time.unscaledTime * 2.15f)) * 4f;
                }
            }
            GUI.color = Color.white;
            GUI.DrawTextureWithTexCoords(rect, sheet,
                new Rect(frame * .25f, 0f, .25f, 1f), true);
            GUI.color = Color.white;
            return;
        }
        DrawDissAvatar(rect, player);
    }

    private int CurrentViralInfluencerFrame()
    {
        if (viralChallengePhase == ViralChallengePhase.Setup ||
            viralActiveAction < 0 ||
            Time.unscaledTime - viralActionStartedAt >=
            ViralActionAnimationSeconds)
            return Mathf.FloorToInt(Time.unscaledTime * 1.35f) % 4;

        var action = Mathf.Abs(viralActiveAction) % 4;
        var elapsed = Mathf.Max(0f,
            Time.unscaledTime - viralActionStartedAt) /
            ViralActionAnimationSeconds * ViralActionChoreographySeconds;
        var pulse = Mathf.FloorToInt(elapsed * 2.8f) % 2;
        return (action + pulse) % 4;
    }

    private void DrawViralPhoneRig(Rect rect)
    {
        EnsureViralSongCardTextures();
        var bodyHeight = Mathf.Min(rect.height * .64f, rect.width * .46f);
        var body = new Rect(rect.x, rect.y, rect.width, bodyHeight);
        var bodyShadow = new Rect(body.x + 3f, body.y + 5f,
            body.width, body.height);
        GUI.color = new Color(0f, 0f, 0f, .48f);
        GUI.Box(bodyShadow, GUIContent.none, viralRoundedOuterStyle);
        DrawViralRoundedPanel(body, new Color(.020f, .019f, .026f, 1f),
            new Color(.28f, .27f, .33f, 1f));

        // A second inset bezel and a narrow glass gap make the camera read as
        // an actual landscape phone instead of a flat monitor panel.
        var bezel = new Rect(body.x + 5f, body.y + 5f,
            body.width - 10f, body.height - 10f);
        DrawViralRoundedPanel(bezel, new Color(.006f, .006f, .009f, 1f),
            new Color(.095f, .09f, .115f, 1f));
        var lensRail = Mathf.Clamp(body.width * .065f, 8f, 15f);
        var screen = new Rect(bezel.x + lensRail, bezel.y + 4f,
            bezel.width - lensRail * 2f, bezel.height - 8f);
        GUI.color = new Color(.004f, .003f, .008f, 1f);
        GUI.DrawTexture(screen, whiteTexture);
        var display = new Rect(screen.x + 2f, screen.y + 2f,
            screen.width - 4f, screen.height - 4f);
        var roomTexture = viralChallengeRoomTexture != null
            ? viralChallengeRoomTexture
            : internetStudioTexture;
        if (roomTexture != null)
        {
            GUI.color = Color.white;
            GUI.DrawTexture(display, roomTexture, ScaleMode.ScaleAndCrop);
        }
        GUI.color = new Color(.012f, .008f, .022f, .22f);
        GUI.DrawTexture(display, whiteTexture);
        var phonePlayerFrame = 0;
        var phonePlayerActionSheet =
            ActiveViralPlayerActionSheet(out phonePlayerFrame);
        var phonePlayerSheet = phonePlayerActionSheet != null
            ? phonePlayerActionSheet : dissPlayerFramesTexture;
        if (phonePlayerSheet != null)
        {
            if (phonePlayerActionSheet == null)
                phonePlayerFrame = Mathf.FloorToInt(
                    Time.unscaledTime * 5f) % 4;
            GUI.color = Color.white;
            GUI.DrawTextureWithTexCoords(new Rect(
                    display.x + display.width * .20f,
                    display.y + display.height * .08f,
                    display.width * .20f, display.height * .88f),
                phonePlayerSheet,
                new Rect(phonePlayerFrame * .25f, 0f, .25f, 1f), true);
        }
        var phoneInfluencerFrame = 0;
        var phoneInfluencerActionSheet =
            ActiveViralInfluencerActionSheet(out phoneInfluencerFrame);
        var influencerSheet = phoneInfluencerActionSheet != null
            ? phoneInfluencerActionSheet
            : viralInfluencerFramesTexture != null
            ? viralInfluencerFramesTexture : dissOpponentFramesTexture;
        if (influencerSheet != null)
        {
            if (phoneInfluencerActionSheet == null)
                phoneInfluencerFrame = CurrentViralInfluencerFrame();
            var phoneBob = Mathf.Sin(Time.unscaledTime * 2.15f) *
                           display.height * .025f;
            GUI.color = Color.white;
            GUI.DrawTextureWithTexCoords(new Rect(
                    display.x + display.width * .545f,
                    display.y + display.height * .06f + phoneBob,
                    display.width * .26f, display.height * .90f),
                influencerSheet,
                new Rect(phoneInfluencerFrame * .25f, 0f, .25f, 1f), true);
        }

        // Glass reflection, recording indicator and a real circular shutter.
        GUI.color = new Color(.50f, .70f, .86f, .10f);
        GUI.DrawTexture(new Rect(display.x + 2f, display.y + 2f,
            display.width * .56f, 2f), whiteTexture);
        var recSize = Mathf.Clamp(display.height * .14f, 4f, 8f);
        GUI.color = beatRose;
        GUI.DrawTexture(new Rect(display.x + 5f, display.y + 5f,
            recSize, recSize), viralCircleMaskTexture,
            ScaleMode.StretchToFill, true);
        var recStyle = new GUIStyle(phoneNavStyle)
        {
            fontSize = Mathf.RoundToInt(Mathf.Clamp(display.height * .13f,
                7f, 10f)),
            alignment = TextAnchor.MiddleLeft,
            normal = { textColor = new Color(1f, .78f, .88f) }
        };
        GUI.color = Color.white;
        GUI.Label(new Rect(display.x + 8f + recSize, display.y + 1f,
            Mathf.Max(30f, display.width * .24f), 16f), "REC  00:12",
            recStyle);
        var shutterSize = Mathf.Clamp(body.height * .24f, 11f, 20f);
        var shutter = new Rect(bezel.xMax - lensRail * .5f -
                               shutterSize * .5f,
            body.center.y - shutterSize * .5f, shutterSize, shutterSize);
        GUI.color = new Color(.88f, .88f, .92f);
        GUI.DrawTexture(shutter, viralCircleMaskTexture,
            ScaleMode.StretchToFill, true);
        GUI.color = beatRose;
        GUI.DrawTexture(new Rect(shutter.x + 3f, shutter.y + 3f,
                shutter.width - 6f, shutter.height - 6f),
            viralCircleMaskTexture, ScaleMode.StretchToFill, true);

        // Front camera, microphone and physical side buttons.
        var cameraSize = Mathf.Clamp(body.height * .075f, 3f, 6f);
        GUI.color = new Color(.08f, .18f, .27f);
        GUI.DrawTexture(new Rect(bezel.x + lensRail * .5f - cameraSize * .5f,
                body.center.y - cameraSize * .5f, cameraSize, cameraSize),
            viralCircleMaskTexture, ScaleMode.StretchToFill, true);
        GUI.color = new Color(.34f, .33f, .39f);
        GUI.DrawTexture(new Rect(body.x + body.width * .20f, body.y - 2f,
            body.width * .15f, 2f), whiteTexture);
        GUI.DrawTexture(new Rect(body.xMax + 1f, body.y + body.height * .24f,
            2f, body.height * .24f), whiteTexture);

        // Clamp, articulated head and three-legged camera support.
        var clampWidth = Mathf.Clamp(rect.width * .18f, 22f, 44f);
        var clamp = new Rect(rect.center.x - clampWidth * .5f,
            body.yMax - 1f, clampWidth, Mathf.Clamp(rect.height * .085f,
                8f, 15f));
        DrawViralRoundedPanel(clamp, new Color(.045f, .042f, .052f, 1f),
            new Color(.24f, .23f, .28f, 1f));
        var jointSize = Mathf.Clamp(rect.width * .055f, 7f, 12f);
        GUI.color = new Color(.16f, .15f, .19f);
        GUI.DrawTexture(new Rect(rect.center.x - jointSize * .5f,
                clamp.yMax - 1f, jointSize, jointSize),
            viralCircleMaskTexture, ScaleMode.StretchToFill, true);
        var legTop = clamp.yMax + jointSize * .55f;
        var legLength = Mathf.Max(8f, rect.yMax - legTop - 5f);
        var legWidth = Mathf.Clamp(rect.width * .023f, 3f, 6f);
        DrawViralRigLeg(new Rect(rect.center.x - legWidth * .5f,
            legTop, legWidth, legLength), -17f);
        DrawViralRigLeg(new Rect(rect.center.x - legWidth * .5f,
            legTop, legWidth, legLength), 17f);
        DrawViralRigLeg(new Rect(rect.center.x - legWidth * .5f,
            legTop, legWidth, legLength * .94f), 0f);
        GUI.color = Color.white;
    }

    private void DrawViralRigLeg(Rect leg, float angle)
    {
        var previousMatrix = GUI.matrix;
        GUIUtility.RotateAroundPivot(angle,
            new Vector2(leg.center.x, leg.y));
        GUI.color = new Color(.055f, .052f, .064f, 1f);
        GUI.DrawTexture(leg, whiteTexture);
        GUI.color = new Color(.24f, .23f, .28f, .72f);
        GUI.DrawTexture(new Rect(leg.x, leg.y, 1f, leg.height), whiteTexture);
        GUI.matrix = previousMatrix;
    }

    private void DrawViralLiveComments(Rect live)
    {
        var now = Time.unscaledTime;
        var activeCount = 0;
        for (var index = 0; index < viralLiveComments.Count; index++)
            if (viralLiveComments[index].bornAt <= now) activeCount++;
        if (activeCount <= 0) return;

        var visibleCount = Mathf.Min(5, activeCount);
        var skipActive = activeCount - visibleCount;
        var feed = ViralLiveChatFeedRect(live);
        const float rowHeight = 45f;
        var authorStyle = new GUIStyle(phoneNavStyle)
        {
            fontSize = 12,
            alignment = TextAnchor.MiddleLeft,
            fontStyle = FontStyle.Bold
        };
        var commentStyle = new GUIStyle(subtitleStyle)
        {
            fontSize = 15,
            alignment = TextAnchor.MiddleLeft,
            fontStyle = FontStyle.Normal,
            wordWrap = false
        };
        var activeSeen = 0;
        var order = 0;
        for (var index = 0; index < viralLiveComments.Count; index++)
        {
            var item = viralLiveComments[index];
            if (item.bornAt > now) continue;
            if (activeSeen++ < skipActive) continue;
            var targetY = feed.yMax - (visibleCount - order) * rowHeight;
            if (item.displayY < 0f) item.displayY = targetY + 18f;
            item.displayY = Mathf.MoveTowards(item.displayY, targetY,
                Time.unscaledDeltaTime * 150f);
            var age = now - item.bornAt;
            var enter = Mathf.SmoothStep(0f, 1f,
                Mathf.Clamp01(age / .24f));
            var fade = Mathf.Clamp01(1f - (age - 6.6f) / 1.4f);
            var keyHint = ViralMomentHintsPinned() &&
                          IsViralMomentHint(item);
            var rushEmphasis = viralMomentInteractionState ==
                               ViralMomentInteractionState.GiftRush &&
                               item.presentationEmphasis;
            var dimAmbient = ViralMomentHintsPinned() &&
                             item.chatType == ViralChatMessageType.Ambient;
            if (keyHint) fade = 1f;
            var alpha = enter * fade * (dimAmbient ? .42f : 1f);
            commentStyle.fontSize = keyHint ? 17 : rushEmphasis ? 17 : 15;
            commentStyle.fontStyle = keyHint || rushEmphasis
                ? FontStyle.Bold : FontStyle.Normal;
            var row = new Rect(feed.x, item.displayY,
                feed.width, rowHeight - 3f);
            authorStyle.normal.textColor = new Color(.72f, .70f, .76f,
                alpha);
            commentStyle.normal.textColor = new Color(item.color.r,
                item.color.g, item.color.b, alpha);
            GUI.Label(new Rect(row.x, row.y, row.width, 18f),
                item.author, authorStyle);
            GUI.Label(new Rect(row.x, row.y + 17f, row.width, 24f),
                item.text, commentStyle);
            order++;
        }
        GUI.color = Color.white;
    }

    private void DrawViralLiveHud(Rect live)
    {
        var hud = new Rect(live.x + 24f, live.yMax - 86f,
            live.width - 48f, 62f);
        DrawViralPanel(hud, new Color(.018f, .014f, .028f, .93f),
            new Color(.17f, .12f, .23f));
        GUI.Label(new Rect(hud.x + 14f, hud.y + 9f, 72f, 22f),
            "HYPE", phoneContactNameStyle);
        var bar = new Rect(hud.x + 86f, hud.y + 13f,
            hud.width - 164f, 16f);
        GUI.color = new Color(.09f, .07f, .12f);
        GUI.DrawTexture(bar, whiteTexture);
        GUI.color = viralHype >= 70f ? beatRose : beatLavender;
        GUI.DrawTexture(new Rect(bar.x, bar.y,
            bar.width * viralHype / 100f, bar.height), whiteTexture);
        GUI.color = Color.white;
        GUI.Label(new Rect(hud.xMax - 68f, hud.y + 8f, 54f, 24f),
            Mathf.RoundToInt(viralHype) + "%", phoneContactNameStyle);
        for (var slot = 0; slot < 3; slot++)
        {
            var active = slot == viralLiveActionIndex;
            var done = slot < viralLiveActionIndex;
            GUI.color = active ? acid : done ? beatIce : beatLavender;
            GUI.Label(new Rect(hud.x + 92f + slot * 244f,
                hud.y + 35f, 230f, 19f),
                $"{slot + 1}  {ViralActionName(viralSelectedActions[slot])}",
                phoneNavStyle);
        }
        GUI.color = Color.white;
    }

    private void DrawViralChallengeResults()
    {
        DrawViralChallengeHeader(false);
        var panel = new Rect(244f, 104f, 692f, 584f);
        DrawViralPanel(panel, new Color(.018f, .014f, .030f, .98f),
            viralChallengeRecord.challengeType == "VIRAL" ? beatRose :
            viralChallengeRecord.challengeType == "COOL" ? acid : beatLavender);
        var title = new GUIStyle(titleStyle)
        {
            fontSize = 30,
            alignment = TextAnchor.MiddleCenter
        };
        GUI.Label(new Rect(panel.x + 30f, panel.y + 24f,
            panel.width - 60f, 44f), "CHALLENGE RESULTS", title);
        GUI.color = viralChallengeRecord.challengeType == "VIRAL" ? beatRose :
            viralChallengeRecord.challengeType == "COOL" ? acid : beatLavender;
        GUI.Label(new Rect(panel.x + 30f, panel.y + 75f,
            panel.width - 60f, 42f), viralChallengeRecord.challengeType,
            title);
        GUI.color = Color.white;
        if (!string.IsNullOrEmpty(viralChallengeRecord.comboId))
        {
            var combo = ActiveViralCombo();
            GUI.Label(new Rect(panel.x + 30f, panel.y + 118f,
                panel.width - 60f, 28f),
                "🔥 " + (combo == null ? viralChallengeRecord.comboId :
                    SettingsText(combo.zh, combo.en)), subtitleStyle);
        }
        var peak = new Rect(panel.x + 54f, panel.y + 164f,
            panel.width - 108f, 108f);
        DrawViralPanel(peak, new Color(.040f, .030f, .056f),
            new Color(.20f, .13f, .28f));
        GUI.color = beatLavender;
        GUI.Label(new Rect(peak.x, peak.y + 10f, peak.width, 22f),
            SettingsText("最高同时观看", "PEAK VIEWERS"), phoneNavStyle);
        GUI.color = Color.white;
        var peakStyle = new GUIStyle(titleStyle)
        {
            fontSize = 39,
            alignment = TextAnchor.MiddleCenter
        };
        GUI.Label(new Rect(peak.x, peak.y + 30f, peak.width, 62f),
            ViralCompactNumber(viralChallengeRecord.peakViewers), peakStyle);

        var rowY = panel.y + 294f;
        DrawViralResultRow(panel.x + 54f, rowY, panel.width - 108f,
            SettingsText("互联网流量", "VIRAL"),
            "+" + ViralCompactNumber(viralChallengeRecord.viralGain), beatRose);
        DrawViralResultRow(panel.x + 54f, rowY + 50f, panel.width - 108f,
            SettingsText("粉丝", "FANS"),
            "+" + ViralCompactNumber(viralChallengeRecord.fansGain), beatIce);
        DrawViralResultRow(panel.x + 54f, rowY + 100f, panel.width - 108f,
            SettingsText("街头声望", "STREET CRED"),
            (viralChallengeRecord.streetCredGain >= 0 ? "+" : "") +
            viralChallengeRecord.streetCredGain,
            viralChallengeRecord.streetCredGain >= 0 ? acid : warning);

        GUI.color = beatRose;
        GUI.Label(new Rect(panel.x + 54f, rowY + 151f,
                panel.width - 108f, 26f),
            SettingsText("热度爆发  ", "GIFT RUSHES  ") +
            viralChallengeRecord.giftRushCount + SettingsText(" 次", "") +
            SettingsText("  ·  礼物收入  +¥", "  ·  GIFTS  +¥") +
            ViralCompactNumber(viralChallengeRecord.giftIncome),
            phoneContactNameStyle);
        var verdict = viralChallengeRecord.challengeType == "VIRAL"
            ? SettingsText("这场直播已经冲出直播间。",
                "THIS STREAM BROKE OUT OF THE ROOM.")
            : viralChallengeRecord.challengeType == "COOL"
                ? SettingsText("街头认可了这次表演。",
                    "THE STREETS APPROVE.")
                : SettingsText("没人知道你到底想做什么。",
                    "NOBODY KNOWS WHAT YOU WERE TRYING TO DO.");
        GUI.color = beatLavender;
        GUI.Label(new Rect(panel.x + 54f, rowY + 184f,
            panel.width - 108f, 44f), verdict, subtitleStyle);
        GUI.color = Color.white;

        var back = new Rect(panel.center.x - 164f,
            panel.yMax - 62f, 328f, 44f);
        if (DrawViralButton(back,
                SettingsText("返回互联网", "BACK TO INTERNET"), true, false) &&
            UiButton(back, GUIContent.none, GUIStyle.none))
            ExitViralChallenge();
    }

    private void DrawViralResultRow(float x, float y, float width,
        string label, string value, Color color)
    {
        var row = new Rect(x, y, width, 42f);
        DrawViralPanel(row, new Color(.035f, .029f, .050f),
            new Color(.10f, .08f, .14f));
        GUI.Label(new Rect(row.x + 14f, row.y + 5f,
            row.width - 120f, row.height - 10f), label, phoneContactNameStyle);
        var valueStyle = new GUIStyle(subtitleStyle)
        {
            fontSize = 19,
            alignment = TextAnchor.MiddleRight
        };
        GUI.color = color;
        GUI.Label(new Rect(row.x + row.width - 150f, row.y + 3f,
            132f, row.height - 6f), value, valueStyle);
        GUI.color = Color.white;
    }

    private void DrawViralPanel(Rect rect, Color fill, Color border)
    {
        GUI.color = border;
        GUI.DrawTexture(rect, whiteTexture);
        GUI.color = fill;
        GUI.DrawTexture(new Rect(rect.x + 2f, rect.y + 2f,
            rect.width - 4f, rect.height - 4f), whiteTexture);
        GUI.color = Color.white;
    }

    private bool DrawViralButton(Rect rect, string label, bool enabled,
        bool subtle)
    {
        var hovered = enabled && rect.Contains(Event.current.mousePosition);
        var color = !enabled ? new Color(.11f, .09f, .13f) :
            subtle ? hovered ? new Color(.15f, .11f, .19f) :
                new Color(.065f, .052f, .082f) :
            hovered ? new Color(.72f, .20f, .91f) :
                new Color(.52f, .10f, .76f);
        DrawViralPanel(rect, color,
            enabled ? (hovered ? beatRose : beatLavender) :
                new Color(.16f, .13f, .18f));
        var style = new GUIStyle(subtitleStyle)
        {
            alignment = TextAnchor.MiddleCenter,
            fontSize = rect.height >= 42f ? 16 : 12,
            normal = { textColor = Color.white }
        };
        GUI.color = enabled ? Color.white : new Color(.40f, .37f, .43f);
        GUI.Label(rect, label, style);
        GUI.color = Color.white;
        if (hovered) UseHandCursor(rect);
        return enabled;
    }
}
