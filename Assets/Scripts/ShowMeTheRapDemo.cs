using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using UnityEngine;
using UnityEngine.Networking;

public sealed partial class ShowMeTheRapDemo : MonoBehaviour
{
    [DllImport("SignalsmithUnity", CallingConvention = CallingConvention.Cdecl)]
    private static extern int sm_pitch_correct(
        float[] input,
        int sampleCount,
        int sampleRate,
        float[] correctionSemitones,
        int correctionCount,
        int correctionHop,
        float[] output);

    [Serializable]
    private sealed class OllamaOptions
    {
        public float temperature = .82f;
        public int num_predict = 150;
    }

    [Serializable]
    private sealed class OllamaRequest
    {
        public string model = "qwen2.5:1.5b";
        public string prompt;
        public bool stream = false;
        public bool think = false;
        public string keep_alive = "10m";
        public OllamaOptions options = new OllamaOptions();
    }

    [Serializable]
    private sealed class OllamaResponse
    {
        public string response;
    }

    [Serializable]
    private sealed class LocalTranscriptPayload
    {
        public string text;
    }

    [Serializable]
    private sealed class QwenServerRequest
    {
        public string audio;
        public string language;
        public string prompt;
        public int max_new_tokens = 256;
    }

    [Serializable]
    private sealed class QwenServerResponse
    {
        public bool ok;
        public string text;
        public string error;
    }

    private sealed class RhymeLine
    {
        public string ending = "";
        public string lastToken = "";
        public string highlightToken = "";
        public readonly List<string> exactUnits = new List<string>();
        public readonly List<string> familyUnits = new List<string>();
    }

    private sealed class RhymeAnalysis
    {
        public int pairCount;
        public int accuracy;
        public int density;
        public int chain;
        public int complexity;
        public int bonus;
        public string scheme = "—";
        public readonly HashSet<string> matchedTokens =
            new HashSet<string>(StringComparer.OrdinalIgnoreCase);
    }

    private const string LabelName = "UNDERGO RECORDS";
    private enum Stage { Brief, Beat, Lyrics, Record, Mix, Release, Freestyle }
    private enum VocalTakeKind { Missing, Silent, Fragmented, Unscripted, Performed, Simulated, Quiet, Unknown }
    // RapHead is the professional voice in the release feed. Casual is kept
    // separate so ordinary listeners no longer sound like reviewers.
    private enum CommentPersona { Fan, Hater, RapHead, Casual }

    private readonly string[] beatNames =
    {
        "冷蓝 Trap", "便利店 Boom Bap", "失控 PluggnB", "雨夜 UK Drill", "旧敞篷 G-Funk",
        "Basement Chrome", "Y2K 数码亚比", "Backboard Beat"
    };
    private readonly int[] beatBpms = { 138, 92, 154, 142, 98, 146, 128, 114 };
    private readonly float[] bassRoots = { 43.65f, 49f, 55f, 41.20f, 55f, 46.25f, 51.91f, 49f };
    private readonly float[] bassIntervals = { 1f, 1.12246f, .8909f, 1.33484f };
    private readonly float[] melodyRoots = { 110f, 98f, 123.47f, 87.31f, 130.81f, 73.42f, 164.81f, 98f };
    private readonly float[] melodySustainSteps = { 5.5f, 8f, 6f, 4.5f, 7f, 8f, 5f, 8f };
    private readonly int[] pitchScaleDegrees = { 0, 2, 3, 5, 7, 8, 10 };
    private readonly Color[] beatColors =
    {
        new Color(0.55f, 0.31f, 1f),
        new Color(1f, 0.46f, 0.19f),
        new Color(0.15f, 0.84f, 0.72f),
        new Color(0.20f, 0.48f, 1f),
        new Color(1f, 0.78f, 0.12f),
        new Color(0.48f, 0.70f, 0.92f),
        new Color(1f, 0.30f, 0.76f),
        new Color(0.42f, 0.88f, 0.96f)
    };
    private readonly int[] recommendedBeats = { 1, 2, 0, 0, 1, 2, 1, 1, 0, 0 };

    private readonly string[] trackNames = { "KICK", "SNARE", "HI-HAT", "MELODY", "808 BASS" };
    private readonly string[] trackRoles = { "重拍 / 冲击", "第 2·4 拍", "速度 / 律动", "旋律起点", "低音 / 震感" };
    private readonly string[] trackDescriptions =
    {
        "底鼓｜低沉的“咚”。决定 Beat 的重心。\n新手建议：先放在第 1、9 格。",
        "军鼓｜清脆的“啪”。让人听出主要节拍。\n新手建议：放在第 5、13 格。",
        "踩镲｜短促的“呲”。负责速度感和律动。\n新手建议：先隔一格放一个。",
        "旋律｜歌曲里最容易被记住的音符。\n所有音符都已限制在同一调内，随便点也不会太离谱。",
        "808 低音｜会震动的长低音，让鼓点突然像一首完整的歌。\n建议先跟着 Kick 放，再删掉一半。"
    };
    private readonly bool[,] pattern = new bool[5, 16];
    private readonly int[] melodyPitches = new int[16];
    private readonly int[] melodyLengths = new int[16];
    // Style-generated notes keep their octave and dynamics internally while
    // remaining editable on the same five visible pitch lanes.
    private readonly int[] melodyOctaveOffsets = new int[16];
    private readonly float[] melodyVelocities = new float[16];
    // A single timeline step can contain several pitch lanes. The legacy
    // one-dimensional arrays remain the primary voice used by the existing
    // synth, while this matrix preserves every placed note (including chords).
    private readonly int[,] melodyLaneLengths = new int[5, 16];
    private readonly int[] safeMelodyDegrees = { 0, 3, 5, 7, 10 };
    // 原背景图中下排彩色 Pad 的真实像素区域（1672×941），不再使用估算的悬浮矩形。
    private readonly Rect[] studioPadSourceRects =
    {
        new Rect(205, 486, 57, 43), new Rect(277, 486, 57, 43), new Rect(352, 486, 57, 43),
        new Rect(426, 486, 57, 43), new Rect(500, 486, 57, 43), new Rect(575, 486, 57, 43),
        new Rect(652, 486, 57, 43), new Rect(728, 486, 57, 43), new Rect(807, 486, 57, 43),
        new Rect(885, 486, 57, 43), new Rect(961, 486, 57, 43), new Rect(1036, 486, 57, 43),
        new Rect(1113, 486, 57, 43)
    };
    private int creativeMoodIndex;
    private int melodyDragStart = -1;
    private int melodyDragPitch = -1;
    private bool melodyDraggingExistingNote;
    private int melodyDragPointerOffset;
    private int melodyDragFixedLength = 1;
    private int melodyGrooveScore;
    private int melodyEmotionScore;
    private int melodyCatchyScore;
    // Craft: editor-only completion feedback. -1 means "not yet judgeable".
    private int melodyCraftScore = -1;
    private MelodyCraftPolicy.Result melodyCraftResult;
    // Live melody-timbre vibe expression (editor preview of what the saved
    // beat will carry into the vibe blend).
    private MelodyTimbreVibePolicy.Result melodyMaterialVibeResult;
    // Edit-result feedback: at craft 80+ the boss alternates between
    // qualifying edits instead of commenting on every one.
    private bool melodyEditFeedbackSkipToggle;
    // Melody coach: one concrete, visually-marked grid target. Cleared on
    // any melody edit or timeout; never auto-executes the suggestion.
    private MelodyCoachHint melodyCoachHint;
    private float melodyCoachHintUntil;
    // Drum coach: highlighted pad cell for concrete drum suggestions
    // (track = 0 Kick / 1 Snare / 2 Hi-Hat).
    private int drumCoachTrack = -1;
    private int drumCoachStep = -1;
    private float drumCoachHintUntil;
    private int melodyGrooveDelta;
    private int melodyEmotionDelta;
    private int melodyCatchyDelta;
    private int melodyFeedbackStep = -1;
    private int melodyFeedbackPitch = -1;
    private float melodyAttributeFeedbackUntil;
    private float melodyNoteFlashUntil;
    private bool melodyGrooveMilestoneFound;
    private bool melodyEmotionMilestoneFound;
    private bool melodyCatchyMilestoneFound;
    private string melodyMilestoneTitle = "";
    private float melodyMilestoneUntil;
    private readonly string[] trackVolumeInput =
        { "100", "90", "82", "135", "100" };

    private readonly string[] briefTitles =
    {
        "STILL ALIVE",
        "Street Story / 地下往事",
        "DREAM // 梦想",
        "HEARTBREAK // 失恋",
        "TRACK 05 // 808 DROP",
        "妈，我最近挺好的",
        "外卖员最后的温柔",
        "凌晨便利店史诗",
        "早晨是我的敌人",
        "二十元巨制"
    };

    private readonly string[] briefMoods =
    {
        "生存 / 厂牌宣言",
        "地下 / 叙事 / 回忆 / 街头",
        "野心 / 未来 / 证明自己",
        "失去 / 回忆 / 放下",
        "808 / 落点 / 克制",
        "亲情 / 报喜不报忧",
        "挽回 / 社会关系",
        "小人物 / 史诗",
        "愤怒 / 起床失败",
        "炫耀 / 预算不足"
    };

    private readonly string[] briefs =
    {
        "制作一首能够代表地下厂牌精神的老派嘻哈作品。",
        "制作一首关于地下室过去与现在的歌。必须录制自己的声音并用于 Beat。",
        "现在什么都没有。那就写写以后想拥有什么。",
        "做一首失恋的歌，而且人声不能太干净。要有一种“声音已经坏掉了”的感觉。",
        "购买一个 808 音效，完成一首歌的混音，把 808 放到合适的位置后发布任务曲。",
        "妈妈问你最近过得怎么样。你看了一眼欠租通知，回复“挺好的”。把所有没说出口的话写进歌里。",
        "你被外卖员拉黑了。写一首过度深情的歌挽回他。",
        "楼下便利店凌晨停电。你决定为最后一根烤肠写首史诗。",
        "你的闹钟连续响了七次。请用一首歌证明错的是早晨。",
        "厂牌需要一首听起来很贵、但预算只有二十元的单曲。"
    };

    private readonly string[] keywords =
    {
        "还活着",
        "地下室的故事",
        "梦想",
        "留下的痕迹",
        "留空间",
        "别担心",
        "不要香菜",
        "最后一根",
        "再睡五分钟",
        "现金还是扫码"
    };

    private readonly string[] suggestedVerses =
    {
        "灯还亮着 证明我们还活着\n没人记得 就让名字再传播\n设备旧了 也能录出新的歌\n门还没关 这里不会被淹没",
        "那年地下室 灯光彻夜不灭\n街区的人 都往楼下集结\n旧墙听过 每一段真实经历\n现在轮到我们 把往事说给新人",
        "现在两手空空 也敢抬头看远方\n总有一天名字会越过这面旧墙\n没人替我证明 就自己走到台上\n从地下室出发 把以后写成奖章",
        "钥匙还躺在门边 像你随时会回来\n洗衣机里那件外套 还留着你的尘埃\n我把照片删了 可街角仍在倒带\n不是忘不了你 是生活还没学会放开",
        "低频落下去 地板跟着震\n不是每一拍 都需要出声\n留到该砸的地方 再让它发生\n这一颗 808 替我把话说狠",
        "别担心 我最近真的挺好\n冰箱虽然空 梦想暂时没倒\n你问老朋友 我说很久没聊\n坏消息留到我成功再讲好",
        "不要香菜 但你别走开\n电话不接 我还在等待\n凌晨三点 门口徘徊\n这单超时 但感情还在",
        "最后一根 在黑暗里发光\n便利店停电 像世界散场\n没人会忘记 它曾经滚烫\n所以我替它 把最后一段唱响",
        "再睡五分钟 等我彻底睡醒\n闹钟不懂我 房间需要安静\n太阳太刺眼 我拒绝先认命\n迟到不是错 是梦想还没天明",
        "现金还是扫码 气势不能少\n预算只有二十 先画一张钞票\nLogo必须做大 本人保持低调\n听起来很贵 至少没人报销"
    };
    private readonly string[] briefTitlesEnglish =
    {
        "STILL ALIVE",
        "STREET STORY",
        "DREAM",
        "HEARTBREAK",
        "TRACK 05 // 808 DROP",
        "DOING FINE, MOM",
        "DELIVERY DRIVER BLUES",
        "LAST HOT DOG STANDING",
        "FIVE MORE MINUTES",
        "TWENTY-YUAN BUDGET"
    };
    private readonly string[] briefMoodsEnglish =
    {
        "SURVIVAL / LABEL STATEMENT",
        "UNDERGROUND / STORYTELLING / MEMORY / STREET",
        "AMBITION / FUTURE / PROVE YOURSELF",
        "LOSS / MEMORY / LETTING GO",
        "808 / IMPACT / RESTRAINT",
        "FAMILY / HIDING THE BAD NEWS",
        "REGRET / CUSTOMER SERVICE",
        "SMALL PEOPLE / EPIC SCALE",
        "ANGER / FAILED TO WAKE UP",
        "FLEX / NO BUDGET"
    };
    private readonly string[] briefsEnglish =
    {
        "Create an old-school hip-hop track that represents the spirit of an underground label.",
        "Document the basement's story. Record your own voice and use it as a sample in the beat.",
        "You got nothing right now. Write about what you plan to have someday.",
        "Make a heartbreak song, but do not let the vocal sound too clean. It should feel like the voice itself is breaking.",
        "Buy an 808 one-shot, finish a mix, place the 808 where it hits, then publish the task song.",
        "Mom asks how you're doing. You look at the overdue rent notice and type “fine.” Put everything you didn't send into the song.",
        "Your delivery driver blocked you. Write an unnecessarily sincere song to win them back.",
        "The convenience store lost power at midnight. Give the final hot dog the epic farewell it deserves.",
        "Your alarm has gone off seven times. Prove in one song that morning is the real problem.",
        "The label needs a single that sounds expensive. The total budget is twenty yuan."
    };
    private readonly string[] keywordsEnglish =
    {
        "still alive",
        "basement story",
        "dream",
        "traces left behind",
        "808 drop",
        "don't worry",
        "no cilantro",
        "last one",
        "five more minutes",
        "cash or scan"
    };
    private readonly string[] suggestedVersesEnglish =
    {
        "Lights still burning, UNDERGO is still alive\nDust on every cable, but the sound will survive\nNobody remembers, so we make them recognize\nThis is not the ending, it's the night we arrive",
        "Back in the basement, the lights stayed on\nThe whole block came down when the night ran long\nThese old walls remember every voice and scar\nNow we tell the new kids who we really are",
        "Empty hands, but I can see beyond this room\nOne day our name will make these old walls move\nNo one proves it for me, I will build the truth\nFrom a basement floor to everything I choose",
        "Your key by the door still waits every night\nYour coat on the chair holds the shape of goodbye\nI deleted the pictures, the hallway kept light\nYou left months ago, but this room can't move on",
        "Low end falling, feel it shake the floor\nNot every beat needs to beg for more\nSave the heavy hit for the point of the bar\nOne clean 808 says what the words are for",
        "Don't worry, Mom, I swear that I am fine\nEmpty fridge humming like a warning sign\nYou ask about the rent, I say give it time\nI'll send the bad news when success is on the line",
        "No cilantro, but please come back tomorrow\nCold food on the doorstep, warm delivery sorrow\nI called twelve times, dignity can follow\nThis order came late, now my whole heart feels hollow",
        "The last one in the heater held the light\nPower cut out and the store became the night\nNobody remembers how it burned so bright\nSo I give that final hot dog one last rite",
        "Five more minutes, let me stay in bed\nAlarm keeps talking like it pays overhead\nMorning picked a fight and woke up dead\nBeing late isn't wrong, the clock is wrong instead",
        "Cash or scan, either way I have a plan\nTwenty yuan budget, still building up the brand\nMake the logo huge so nobody sees my hand\nIf it sounds expensive, no one checks the stand"
    };
    private readonly string[][] taskRhymeEndings =
    {
        new[] { "活着", "传播", "新歌", "淹没" },
        new[] { "不灭", "集结", "经历", "新人" },
        new[] { "远方", "旧墙", "台上", "奖章" },
        new[] { "回来", "尘埃", "倒带", "放开" },
        new[] { "震", "声", "生", "狠" },
        new[] { "挺好", "没倒", "没聊", "讲好" },
        new[] { "走开", "等待", "徘徊", "还在" },
        new[] { "发光", "散场", "滚烫", "唱响" },
        new[] { "睡醒", "安静", "认命", "天明" },
        new[] { "不能少", "钞票", "低调", "报销" }
    };
    private readonly string[][] taskRhymeEndingsEnglish =
    {
        new[] { "alive", "survive", "recognize", "arrive" },
        new[] { "on", "long", "scar", "are" },
        new[] { "room", "move", "truth", "choose" },
        new[] { "night", "goodbye", "light", "on" },
        new[] { "floor", "more", "bar", "for" },
        new[] { "fine", "sign", "time", "line" },
        new[] { "tomorrow", "sorrow", "follow", "hollow" },
        new[] { "light", "night", "bright", "rite" },
        new[] { "bed", "overhead", "dead", "instead" },
        new[] { "plan", "brand", "hand", "stand" }
    };

    private readonly string[] publisherNames =
    {
        "contact.boss.name",
        "contact.moon.name",
        "contact.blockfm.name",
        "contact.vanta.name",
        "contact.listener.name"
    };
    private readonly string[] publisherDescriptions =
    {
        "contact.boss.description",
        "contact.moon.description",
        "contact.blockfm.description",
        "contact.vanta.description",
        "contact.listener.description"
    };
    private readonly string[] publisherRoles =
    {
        "contact.boss.role",
        "contact.moon.role",
        "contact.blockfm.role",
        "contact.vanta.role",
        "contact.listener.role"
    };
    private readonly string[] publisherLastMessages =
    {
        "contact.boss.last",
        "contact.moon.last",
        "contact.blockfm.last",
        "contact.vanta.last",
        "contact.listener.last"
    };
    private readonly string[] publisherMessageTimes =
    {
        "contact.boss.time",
        "contact.moon.time",
        "contact.blockfm.time",
        "contact.vanta.time",
        "contact.listener.time"
    };
    private readonly string[][] publisherChatMessages =
    {
        new[]
        {
            "THEM|contact.boss.chat.0",
            "THEM|contact.boss.chat.1",
            "THEM|contact.boss.chat.2",
            "THEM|contact.boss.chat.3",
            "THEM|contact.boss.chat.4",
            "THEM|contact.boss.chat.5",
            "ME|contact.boss.chat.6",
            "THEM|contact.boss.chat.7",
            "THEM|contact.boss.chat.8",
            "THEM|contact.boss.chat.9",
            "THEM|contact.boss.chat.10",
            "ME|contact.boss.chat.11",
            "THEM|contact.boss.chat.12",
            "THEM|contact.boss.chat.13",
            "THEM|contact.boss.chat.14",
            "THEM|contact.boss.chat.15",
            "THEM|contact.boss.chat.16",
            "ME|contact.boss.chat.17",
            "THEM|contact.boss.chat.18",
            "THEM|contact.boss.chat.19",
            "THEM|contact.boss.chat.20",
            "THEM|contact.boss.chat.21",
            "THEM|contact.boss.chat.23",
            "THEM|contact.boss.chat.24",
            "THEM|contact.boss.chat.25",
            "THEM|contact.boss.chat.26"
        },
        new[]
        {
            "THEM|contact.moon.chat.0",
            "ME|contact.moon.chat.1",
            "THEM|contact.moon.chat.2",
            "THEM|contact.moon.chat.3"
        },
        new[]
        {
            "THEM|contact.blockfm.chat.0",
            "ME|contact.blockfm.chat.1",
            "THEM|contact.blockfm.chat.2",
            "THEM|contact.blockfm.chat.3"
        },
        new[]
        {
            "THEM|contact.vanta.chat.0",
            "ME|contact.vanta.chat.1",
            "THEM|contact.vanta.chat.2",
            "THEM|contact.vanta.chat.3"
        },
        new[]
        {
            "THEM|contact.listener.chat.0",
            "THEM|contact.listener.chat.1",
            "THEM|contact.listener.chat.2",
            "THEM|contact.listener.chat.3"
        }
    };
    private readonly int[] publisherFanRequirements = { 0, 0, 15, 50, 0 };
    private readonly int[] briefPublishers = { 0, 1, 0, 4, 8, 0, 2, 2, 3, 3 };
    // BLOCK FM and VANTA sent the retired generic commissions. Keep their
    // numeric slots so old saves and the remaining publisher indices stay
    // compatible, but never expose them as current contacts or job sources.
    private const int RetiredBlockFmPublisherIndex = 2;
    private const int RetiredVantaPublisherIndex = 3;
    private const int ListenerContactIndex = 4;
    private const int DissContactIndex = 5;
    private const int ProducerContactIndex = 6;
    // Story and system contacts live above the normal publisher indices.
    // Radio must stay distinct from the anonymous chapter contact.
    private const int RadioContactIndex = 9;
    private const int UnknownContactIndex = 8;
    private const int InternetChallengeContactIndex = 10;
    private const int PillSellerContactIndex = 12;
    private const int LivehouseContactIndex = 13;
    private string[] dissWeakPointLabels =
    {
        "RUSTY KID 天天炫耀限量金链，但批发网站出现了同款。",
        "RUSTY KID 自称街区传奇，真正住在那里的人却没听说过他。",
        "RUSTY KID 说永不接广告，几天后就在直播里带货。"
    };
    private string[] dissWeakPointChipLabels = { "假链", "假街头", "恰饭王" };

    private readonly string[] commentTemplates =
    {
        "热评：第一次听像事故，第三次听已经开始跟唱。",
        "黑粉：Beat没有等你，但后期老师把它拽回来了。",
        "老粉：我从混音师还没修完第三句时就在听了。",
        "乐评人：这不是跑调，这是对音高体系的温柔反抗。",
        "路人：建议戴耳机，主要是不想让邻居发现。",
        "制作人粉丝：人声可以删，Beat留下，谢谢。",
        "Rapper粉丝：Beat可以删，人声……也先留着观察一下。",
        "营销号：全网都在问，这首歌到底得罪了谁？",
        "老粉：这个收尾以前是不是有人接过？",
        "考古号：三年前也有个工程叫FINAL_v27。",
        "路人：为什么评论区突然都在打哑谜？"
    };

    private Stage stage;
    private bool showingPrologue = true;
    private int prologuePage;
    private float prologuePanelRevealAt;
    private string playerId = "";
    private bool phoneOpen;
    private bool settingsOpen;
    [SerializeField, Min(1f)]
    private float secondsPerGameDay = EconomyGameClock.DefaultSecondsPerGameDay;
    private readonly EconomyGameClock economyGameClock =
        new EconomyGameClock();
    private bool economyClockApplicationPaused;
    private bool economyClockSkipNextDelta;
    private bool cityMapOpen;
    private string cityMapMessage = "";
    private bool internetStudioActive;
    private bool internetDistrictStoryUnlocked;
    private bool careerCityLockMaskInternetUnlocked;
    private bool settingsVolumeDragging;
    private float masterVolume = .82f;
    private float volumeBeforeMute = .82f;
    private int phoneAppPage;
    private int selectedPublisher = -1;
    private readonly bool[] completedTasks = new bool[10];
    private readonly int[] completedTaskScores = new int[10];
    private readonly int[] completedTaskInternetTraffic = new int[10];
    private readonly int[] completedTaskVocalScores = new int[10];
    private readonly int[] completedTaskBeatScores = new int[10];
    private readonly int[] completedTaskBeatBpms = new int[10];
    private readonly int[] completedTaskBeatStyles = new int[10];
    private readonly string[] completedTaskBeatPatterns = new string[10];
    private readonly int[] completedTaskAttempts = new int[10];
    private readonly string[] completedTaskGrades = new string[10];
    private readonly string[] completedTaskBossComments = new string[10];
    private readonly string[] completedTaskAudienceComments = new string[10];
    private readonly string[] completedTaskSongTitles = new string[10];
    private readonly AudioClip[] completedTaskBeatClips = new AudioClip[10];
    private readonly AudioClip[] completedTaskVocalClips = new AudioClip[10];
    private readonly float[] completedTaskVocalOffsets = new float[10];
    private int archivedTaskPlaybackTask = -1;
    private AudioClip archivePlaybackPreviousBeatClip;
    private AudioClip archivePlaybackPreviousVocalClip;
    private bool archivePlaybackPreviousBeatLoop;
    private bool archivePlaybackPreviousVocalLoop;
    private float archivedTaskPlaybackEndsAt;
    // Dialogue choices do not branch the Street Story plot. They build the
    // player's version of the protagonist: terse, strange, or sharp-tongued.
    private int djMikeDialogueStep;
    private readonly int[] djMikeDialogueChoices = { -1, -1, -1 };
    private int djMikeResponseRevealCount;
    private float djMikeNextRevealAt;
    private int protagonistDeadpan;
    private int protagonistWeird;
    private int protagonistSavage;
    [Serializable]
    private sealed class StoryFlags
    {
        public bool producerContact1Complete;
        public bool producerContact2Complete;
        public bool producerContact3Complete;
        public bool producerArrivalComplete;
    }
    private readonly StoryFlags storyFlags = new StoryFlags();
    [Serializable]
    private sealed class EndingTendency
    {
        public int reunion;
        public int future;
    }
    private readonly EndingTendency ending = new EndingTendency();
    private bool anonymousContactUnlocked;
    private bool anonymousContactUnread;
    private bool internetChallengeContactUnlocked;
    private bool internetChallengeContactUnread;
    private int anonymousDialogueStep;
    private int anonymousDialogueChoice = -1;
    private int anonymousResponseRevealCount;
    private float anonymousNextRevealAt;
    private bool anonymousHeartbreakJokeUnlocked;
    private int anonymousHeartbreakDialogueStep;
    private int anonymousHeartbreakDialogueChoice = -1;
    private int anonymousHeartbreakResponseRevealCount;
    private float anonymousHeartbreakNextRevealAt;
    private bool anonymousTrack05Unlocked;
    private bool track05InvitePending;
    private int anonymousTrack05DialogueStep;
    private int anonymousTrack05DialogueChoice = -1;
    private int anonymousTrack05ResponseRevealCount;
    private float anonymousTrack05NextRevealAt;
    private bool track05MissionAccepted;
    private bool track05BeatActive;
    private bool track05DemoSubmitted;
    private bool track05First808Placed;
    private int track05ReviewRevealCount;
    private float track05NextReviewRevealAt;
    private int track05ReviewTier;
    private int track05SubmittedMelodyNotes;
    private bool feyaArrivalPending;
    private bool feyaArrivalActive;
    private bool internetEpiloguePending;
    private bool internetEpilogueActive;
    private int internetEpilogueLineIndex;
    private float internetEpilogueLineStartedAt;
    private int internetEpilogueLastVisibleCount;
    private bool internetStudioIntroSeen;
    private bool internetStudioIntroActive;
    private int internetStudioIntroLineIndex;
    private float internetStudioIntroLineStartedAt;
    private int internetStudioIntroLastVisibleCount;
    private bool surveyFeedbackPromptPending;
    private bool surveyFeedbackPromptOpen;
    private int feyaArrivalPhase;
    private int feyaArrivalDialogueIndex;
    private int feyaArrivalChoice = -1;
    private float feyaArrivalLineStartedAt;
    private float feyaArrivalPauseUntil;
    private int feyaArrivalLastVisibleCount;
    private bool dissContactNew;
    private bool listenerContactNew;
    private enum DreamAmbitionChoice
    {
        Unknown,
        Top,
        LeaveBasement,
        Upstairs
    }
    private int dreamDialogueStep;
    private readonly int[] dreamDialogueChoices = { -1, -1 };
    private int dreamDialogueRevealCount;
    private float dreamDialogueNextRevealAt;
    private DreamAmbitionChoice dreamAmbitionChoice;
    private int stillAliveDialogueStep;
    private int stillAliveDialogueRevealCount;
    private float stillAliveDialogueNextRevealAt;
    private int heartbreakDialogueStep;
    private readonly int[] heartbreakDialogueChoices = { -1, -1, -1, -1 };
    private int heartbreakDialogueRevealCount;
    private float heartbreakDialogueNextRevealAt;
    private Vector2 phoneScroll;
    private int activeVerticalScrollbarControl;
    private float activeVerticalScrollbarDragOffset;
    private bool dissBattleOpen;
    private int dissBattleRound;
    private int dissBattlePhase;
    private int dissPlayerCrowd;
    private int dissOpponentCrowd;
    private string dissBattleBars = "";
    private string dissBattleLog = "";
    private string dissOpponentLastBar = "";
    private bool dissOpponentVoiceGenerating;
    private bool dissOpponentVoicePlaying;
    private float dissOpponentVoiceStartedAt;
    private float dissOpponentVoiceDuration = 2.5f;
    private AudioSource dissOpponentVoiceSource;
    private AudioClip dissOpponentVoiceClip;
    private bool dissOpponentVoiceClipOwned;
    private bool dissOpponentVoiceQueued;
    private string dissOpponentVoiceKey = "default";
    private readonly Dictionary<string, int> dissOpponentVoiceLastTakes =
        new Dictionary<string, int>();
    private int dissLastDamage;
    private int dissLastWeakHits;
    private int dissLastRhymeHits;
    private int dissPreviewDamage;
    private int dissPreviewWeakHits;
    private int dissPreviewRhymeHits;
    private int dissPreviewWordplay;
    private bool dissScoreBreakdownActive;
    private int dissScoreBreakdownStep = -1;
    private float dissScoreBreakdownStepStartedAt;
    private DissVerseAnalysis dissPreviewAnalysis;
    private bool dissWeaknessDebugOpen;
    private string dissWeaknessFeedbackStatus = "";
    private int dissSemanticAnalysisGeneration;
    private bool dissSemanticAnalysisPending;
    private bool dissSemanticDraftAnalysisPending;
    private float dissSemanticJudgementStartedAt = -10f;
    private float dissInvalidSubmitPopupStartedAt = -10f;
    private float dissInvalidSubmitPopupUntil;
    private bool dissTranscriptReady;
    private readonly HashSet<string> dissSubmittedVerseKeys =
        new HashSet<string>(StringComparer.Ordinal);
    private bool dissLastSubmissionRepeated;
    private bool dissPreviousLyricGuide;
    private Vector2 dissTranscriptScroll;
    private float dissKnifeStartedAt;
    private bool dissKnifeTargetsOpponent;
    private float dissOpponentHitUntil;
    private float dissPlayerHitUntil;
    private float dissChainCeremonyStartedAt = -10f;
    private int dissResultFanDelta;
    private int dissResultStreetDelta;
    private int dissResultTrafficDelta;
    private int dissResultHostLineIndex = -1;
    private bool dissRewardClaimed;
    private bool dissStoryComplete;
    private int dissBattleGeneration;
    private bool taskUnread = true;
    private bool contactsUnread = true;
    private bool studioTaskAccepted;
    private bool freeSessionMode;
    private bool firstSongTutorialComplete;
    private const bool EnableTutorialFlow = false;
    private bool tutorialRunActive;
    private bool chapterOneFlowDirectEntry;
    private bool tutorialBeatEdited;
    private bool tutorialMelodyTabOpened;
    private bool tutorialMelodyAdded;
    private bool tutorialBeatPreviewed;
    private bool tutorialLyricsGenerated;
    private bool tutorialTakePreviewed;
    private bool tutorialReleaseCommentsAcknowledged;
    private Rect tutorialBeatKickRect;
    private Rect tutorialMelodyTabRect;
    private Rect tutorialMelodyGridRect;
    private Rect tutorialBeatPlayRect;
    private Rect tutorialBeatSaveRect;
    private Rect tutorialLyricsGenerateRect;
    private Rect tutorialLyricsContinueRect;
    private Rect tutorialLyricsTextRect;
    private Rect tutorialRecordStartRect;
    private Rect tutorialTakePreviewRect;
    private Rect tutorialTakeUseRect;
    private Rect tutorialMixSubmitRect;
    private Rect tutorialReleaseFinishRect;
    private bool lyricsAiGenerating;
    private int lyricsGeneration;
    private bool storeOpen;
    private bool notebookOpen;
    private bool microphoneInspectOpen;
    private float studioDialogueStartedAt;
    private int studioDialogueLastVisibleCount;
    private bool firstStudioBossGreetingActive;
    private bool firstStudioBossGreetingOpensJobPopup;
    private float firstStudioBossGreetingStartedAt;
    private int firstStudioBossGreetingLastVisibleCount;
    private bool phoneNotificationWasPending;
    private bool phoneNotificationSoundActive;
    private float phoneNotificationSoundUntil;
    private float nextPhoneNotificationPulseAt;
    private int phoneNotificationPulseIndex;
    private bool phoneMessagePopupActive;
    private float phoneMessagePopupStartedAt;
    private float phoneMessagePopupUntil;
    private int phoneMessagePopupContact = -1;
    private string studioToast = "";
    private float studioToastUntil;
    private float demoEndPromptUntil;
    private int storePage;
    private int storeCategory;
    private int storeSelectedItem = -1;
    private string storeSearch = "";
    private bool bassTrackUnlocked;
    private bool autoToneUnlocked;
    private bool autoToneEnabled;
    private string autoToneEngineStatus = "SIGNALSMITH DSP 待机";
    private int melodyInstrument;
    // The studio starts with its sampled jazz piano, electric piano, guitar,
    // and the trimmed OIIA vocal sample. The two bell timbres arrive with the
    // chapter-two studio; Hulusi and Neon Dust remain optional shop finds.
    private readonly bool[] melodyInstrumentUnlocked =
        { true, true, false, true, false, true, false, false, false, false, false };
    private readonly string[] melodyInstrumentNames =
    {
        "爵士钢琴", "电钢琴", "葫芦丝", "短拨电吉他", "NEON DUST SAMPLE",
        "OIIA CAT", "MY SAMPLE", "微光铃", "可爱拨弦铃", "1995 开机铃",
        "fah"
    };
    // Every selectable timbre owns explicit 0-100 musical attributes. The
    // custom slot is analyzed at recording/load time and kept separately.
    // Every selectable timbre owns explicit 0-100 musical attributes plus a
    // hidden 8-dim vibe identity (emotional, dreamy, dark, energetic,
    // aggressive, catchy, digital, oldSchool). Strong lanes respect the
    // grade bands: standard ~60-75, quality ~70-85, premium ~85-95, and no
    // timbre is strong everywhere. The custom slot is analyzed at
    // recording/load time and kept separately.
    private static readonly float[][] MelodyInstrumentTimbreVibes =
    {
        new[] {52f, 62f, 30f, 38f, 10f, 45f, 12f, 68f},  // jazz piano
        new[] {55f, 66f, 28f, 32f, 8f, 48f, 10f, 58f},   // electric piano
        new[] {70f, 68f, 35f, 26f, 6f, 40f, 8f, 45f},    // hulusi
        new[] {30f, 22f, 40f, 68f, 72f, 42f, 10f, 38f},  // electric guitar
        new[] {35f, 74f, 30f, 55f, 20f, 60f, 78f, 15f},  // Neon Dust
        new[] {18f, 15f, 12f, 60f, 25f, 72f, 70f, 20f},  // OIIA meme sample
        new[] {50f, 50f, 50f, 50f, 50f, 50f, 50f, 50f},  // custom placeholder
        new[] {40f, 76f, 20f, 45f, 8f, 80f, 25f, 30f},   // tiny bell
        new[] {45f, 88f, 18f, 55f, 10f, 92f, 40f, 22f},  // Astra cutest bell
        new[] {35f, 55f, 25f, 60f, 15f, 87f, 90f, 60f},  // Astra 1995 bell
        new[] {90f, 60f, 55f, 40f, 20f, 86f, 15f, 30f}   // fah vocal
    };

    private readonly SoundTimbreAttributes[] melodyInstrumentTimbres =
    {
        new SoundTimbreAttributes(52, 86, 62, 0, 54, MelodyInstrumentTimbreVibes[0]),   // sampled jazz piano
        new SoundTimbreAttributes(60, 78, 68, 0, 52, MelodyInstrumentTimbreVibes[1]),   // sampled electric piano
        new SoundTimbreAttributes(42, 90, 68, 8, 56, MelodyInstrumentTimbreVibes[2]),   // hulusi
        new SoundTimbreAttributes(68, 64, 58, 0, 58, MelodyInstrumentTimbreVibes[3]),   // electric guitar
        new SoundTimbreAttributes(48, 80, 68, 15, 68, MelodyInstrumentTimbreVibes[4]),  // Neon Dust
        new SoundTimbreAttributes(38, 48, 92, 100, 45, MelodyInstrumentTimbreVibes[5]), // OIIA meme sample
        new SoundTimbreAttributes(50, 50, 50, 0, 55, MelodyInstrumentTimbreVibes[6]),   // custom slot placeholder
        new SoundTimbreAttributes(58, 86, 80, 0, 72, MelodyInstrumentTimbreVibes[7]),   // tiny bell sample
        new SoundTimbreAttributes(72, 84, 88, 0, 84, MelodyInstrumentTimbreVibes[8]),   // Astra cutest bell preset
        new SoundTimbreAttributes(66, 76, 92, 0, 80, MelodyInstrumentTimbreVibes[9]),   // Astra 1995 startup bell
        new SoundTimbreAttributes(44, 70, 90, 100, 78, MelodyInstrumentTimbreVibes[10]) // fah vocal sample
    };
    private const int OiiaCatMelodyInstrument = 5;
    private const float OiiaCatSampleRoot = 220f;
    private const int CustomMelodyInstrumentStart = 6;
    private const int CustomMelodySlotCount = 1;
    private const int TinyBellMelodyInstrument = 7;
    private const float TinyBellSampleRoot = 1046.50f; // analyzed C6
    private const int CutestBellMelodyInstrument = 8;
    private const int Startup1995BellMelodyInstrument = 9;
    private const int FahMelodyInstrument = 10;
    private const float FahSampleRoot = 432.44f; // analyzed median near A4
    private const float CustomMelodySampleMaxSeconds = 3f;
    private readonly float[][] customMelodySamples =
        new float[CustomMelodySlotCount][];
    private readonly float[] customMelodySampleRoots =
        { 220f };
    private readonly SoundTimbreAttributes[] customMelodySampleTimbres =
        { new SoundTimbreAttributes(50, 50, 50, 0) };
    private bool customMelodyRecorderOpen;
    private bool customMelodyRecording;
    private bool customMelodyRecorderError;
    private int customMelodySlot;
    private bool customMelodySampleNamingOpen;
    private int customMelodySampleNamingSlot = -1;
    private string customMelodySampleNameInput = "";
    private bool customMelodySampleNameFocus;
    private string customMelodyRecorderStatus = "录下一个短声音，系统会生成 5 个音高。";
    private string customMelodyDeviceName = "";
    private AudioClip customMelodyCaptureClip;
    private float customMelodyRecordingStartedAt;
    private const int BackboardBeatIndex = 7;
    private const int StoreBackboardBeatIndex = 12;
    private readonly bool[] soundUnlocked = { true, true, true, true, true, true, true, false };
    private const int StoreHulusiIndex = 6;
    private const int StoreAutoToneIndex = 7;
    private const int StoreGearStartIndex = 8;
    private const int StoreGearEndIndex = 10;
    private const int StoreNeonDustIndex = 11;
    private const int StoreCatVocalizerIndex = 36;
    private const string StoreCatVocalizerResource =
        "Audio/ReplacementEffects/CatMeow";
    private const string StoreCatVocalizerMusicFileId =
        "store_cat_vocalizer";
    private const int StoreGrumpyCatVocalizerIndex = 37;
    private const string StoreGrumpyCatVocalizerResource =
        "Audio/ReplacementEffects/GrumpyCatMeow";
    private const string StoreGrumpyCatVocalizerMusicFileId =
        "store_grumpy_cat_vocalizer";
    private const int StoreOiiaVocalizerIndex = 38;
    private const string StoreOiiaVocalizerResource =
        "Audio/Instruments/OiiaCatVocalChop";
    private const string StoreOiiaVocalizerMusicFileId =
        "store_oiia_vocalizer";
    private const int StoreDogVocalizerIndex = 46;
    private const string StoreDogVocalizerResource =
        "Audio/ReplacementEffects/DogHuskyBarkHowl";
    private const string StoreDogVocalizerMusicFileId =
        "store_dog_vocalizer";
    private const int StoreMixerBeatStartIndex = 13;
    private const int InternetStoreExpansionStartIndex = 39;
    private const int InternetStoreExpansionCount = 7;
    private const int InternetStoreMelodicExpansionStartIndex = 47;
    private const int InternetStoreMelodicExpansionCount = 2;
    private const int InternetStoreSfxExpansionStartIndex = 49;
    private const int InternetStoreSfxExpansionCount = 1;
    private const int InternetStoreVocalExpansionStartIndex = 50;
    private const int InternetStoreVocalExpansionCount = 3;
    private const int JazzHipHopStoreBeatStartIndex = 53;
    private const int JazzHipHopStoreBeatCount = 2;
    private const int FirstChapterMaleVocalStoreIndex = 55;
    private const int FirstChapterClubVocalStoreIndex = 56;
    private const int FirstChapterVocalStoreCount = 2;
    private const int FirstChapterWoohSfxStoreIndex = 57;
    private const int FirstChapterSfxStoreCount = 1;
    private const int ArcadeSfxStoreStartIndex = 58;
    private const int ArcadeSfxStoreCount = 10;
    private const int StoreVoiceChangerIndex =
        ArcadeSfxStoreStartIndex + ArcadeSfxStoreCount;
    // New catalog audio is appended after the voice changer so existing save
    // arrays keep every previously shipped product at the same index.
    private const int ImportedAudioStoreStartIndex = StoreVoiceChangerIndex + 1;
    private const int ImportedAudioStoreCount = 4;
    private const int StoreStartup1995BellIndex =
        ImportedAudioStoreStartIndex + ImportedAudioStoreCount;
    private const int StoreFahMelodyIndex = StoreStartup1995BellIndex + 1;
    private const int StoreThudSfxIndex = StoreFahMelodyIndex + 1;
    // TRACK 05 teaches the standalone timeline-SFX workflow with the imported
    // Rare 808 one-shot. Keeping this tied to the catalog constant preserves
    // store/save indices when more products are appended later.
    private const int Track05Required808StoreIndex =
        ImportedAudioStoreStartIndex;
    private const int DuplicateCrateDrop09StoreIndex = 21;
    private const int CanonicalCrateBeat09StoreIndex = 23;
    private const int SecondChapterStoreItemStartIndex = 22;
    private const int OrganicHipHopStoreItemStartIndex = 32;
    private const int OrganicHipHopStoreItemCount = 4;
    private const int OriginalStoreMixerBeatCount = 23;
    private const int StoreMixerBeatCountBeforeJazz =
        OriginalStoreMixerBeatCount + InternetStoreExpansionCount +
        InternetStoreMelodicExpansionCount + InternetStoreSfxExpansionCount +
        InternetStoreVocalExpansionCount;
    private const int StoreMixerBeatCountBeforeArcadeSfx =
        StoreMixerBeatCountBeforeJazz + JazzHipHopStoreBeatCount +
        FirstChapterVocalStoreCount + FirstChapterSfxStoreCount;
    private const int StoreMixerBeatCountBeforeImportedAudio =
        StoreMixerBeatCountBeforeArcadeSfx + ArcadeSfxStoreCount;
    private const int StoreMixerBeatCount =
        StoreMixerBeatCountBeforeImportedAudio + ImportedAudioStoreCount + 1;
    private const float MinimumStoreMixerBeatCatalogSeconds = .9f;
    private readonly bool[] storePurchased =
        new bool[StoreThudSfxIndex + 1];
    private readonly string[] storeMixerBeatResources =
    {
        "Audio/StoreBeats/CrateBeat01", "Audio/StoreBeats/CrateBeat02",
        "Audio/StoreBeats/CrateBeat03", "Audio/StoreBeats/CrateBeat04",
        "Audio/StoreBeats/CrateBeat05", "Audio/StoreBeats/CrateBeat06",
        "Audio/StoreBeats/CrateBeat07", "Audio/StoreBeats/CrateBeat08",
        // Retired save slot: CRATE DROP 09 and NET DROP 02 previously pointed
        // at the same file. Keep the slot so old bool-array saves stay aligned,
        // but only expose the canonical NET DROP 02 entry below.
        null,
        "Audio/StoreBeats/InternetBeat01", "Audio/StoreBeats/CrateBeat09",
        "Audio/StoreBeats/VOX_HP_vocal_oneshot_adlib_wet_what",
        "Audio/StoreBeats/VOX_HP_160_vocal_hook_dry_mini_skirt_lead_Em",
        "Audio/StoreBeats/VOX_HP_170_vocal_hook_pitched_silicone_F#m",
        "Audio/StoreBeats/InternetBeat06",
        "Audio/StoreBeats/InternetBeat07", "Audio/StoreBeats/InternetBeat08",
        "Audio/StoreBeats/InternetBeat09", "Audio/StoreBeats/InternetBeat10",
        "Audio/StoreBeats/OrganicHipHopSessions/SS_ohhs_78_drum_loop_soulboi_full",
        "Audio/StoreBeats/OrganicHipHopSessions/SS_ohhs_86_drum_loop_promise_full",
        "Audio/StoreBeats/OrganicHipHopSessions/SS_ohhs_86_drum_loop_loose_top",
        "Audio/StoreBeats/OrganicHipHopSessions/SS_ohhs_80_drum_loop_galaxy_top_lofi",
        "Audio/StoreBeats/MYLK_vocal_ooi",
        "Audio/StoreBeats/MYLK_vocal_ikuwayo_cute",
        "Audio/StoreBeats/MYLK_vocal_hentai",
        "Audio/StoreBeats/KMRBI_GHS_95_drum_loop_ouch",
        "Audio/StoreBeats/KMRBI_GHS_165_songstarter_loop_industry_G#m",
        "Audio/StoreBeats/KMRBI_GHS_140_songstarter_loop_engineroom_G#m",
        "Audio/StoreBeats/VOX_HP_vocal_oneshot_adlib_wet_okay",
        "Audio/StoreBeats/SSTN_125_C_MelodicLoops_Whirly_Piano_Stutters",
        "Audio/StoreBeats/SSTN_125_B_MelodicLoops_Jazzy_Saw_Stutter_Chords",
        "Audio/StoreBeats/SSTN_VocalOneshots_SpokenJapanese1",
        "Audio/StoreBeats/Macrath_Hardcore_Complete_10s",
        "Audio/StoreBeats/Emo_Rap_Complete_Phrase_10s",
        "Audio/StoreBeats/Emo_Rap_Clear_Sung_Phrase_8_8s",
        "Audio/StoreBeats/IrisJazzHipHop/IrisJazzPianoBeat15s",
        "Audio/StoreBeats/IrisJazzHipHop/IrisElectricPianoBeat15s",
        "Audio/StoreBeats/KMRBI_MTV3_140_vocal_loop_male_break_dry",
        "Audio/StoreBeats/TRKTRN_PASHAGUD_110_VOCAL_FUCK_THE_CLUB",
        "Audio/StoreBeats/TRKTRN_PASHAGUD_113_OVAL_WOOH",
        "Audio/StoreBeats/ArcadeSfx/ArcadeGlitchNotification",
        "Audio/StoreBeats/ArcadeSfx/HappyRetroArcade",
        "Audio/StoreBeats/ArcadeSfx/ArcadeGameOver",
        "Audio/StoreBeats/ArcadeSfx/LiveArcadeSynthFx130_CSharpMinor",
        "Audio/StoreBeats/ArcadeSfx/PoliceSirenPassBy",
        "Audio/StoreBeats/ArcadeSfx/HyperCopCarSiren",
        "Audio/StoreBeats/ArcadeSfx/CatMeow",
        "Audio/StoreBeats/ArcadeSfx/ZombieDogsBark",
        "Audio/StoreBeats/ArcadeSfx/MachineGun",
        "Audio/StoreBeats/ArcadeSfx/FireworkRocket",
        "Audio/StoreBeats/UserImports/RARE_2S_NHW_RP_808_F_1",
        "Audio/StoreBeats/UserImports/BOS_TLC_125_Kit_Vocal_Loop_Freestyle_Verse_Six_Full_Hang_Dry_DSharp",
        "Audio/StoreBeats/UserImports/MO_WC_vocal_adlib_damn",
        "Audio/StoreBeats/UserImports/MO_WC_vocal_adlib_what_the_fuck",
        "Audio/StoreBeats/UserImports/ThudSoundEffect"
    };
    private readonly string[] storeMixerBeatFileNames =
    {
        "Night Crate 01.wav", "Pocket Bounce 02.wav",
        "Chrome Sprint 03.wav", "Afterhours Loop 04.wav",
        "Crate Drop 05.wav", "Crate Drop 06.wav",
        "Crate Drop 07.wav", "Crate Drop 08.wav",
        "Crate Drop 09.wav",
        "Net Drop 01.wav", "Net Drop 02.wav",
        "What Ad-lib (Wet).wav", "Mini Skirt Hook (160 BPM, Em).wav",
        "Silicone Hook (170 BPM, F# minor).wav", "Net Drop 06.wav",
        "Net Drop 07.wav", "Net Drop 08.wav",
        "Net Drop 09.wav", "Net Drop 10.wav",
        "Soulboi Kit (78 BPM, Dm).wav",
        "Promise Kit (86 BPM, Cm).wav",
        "Loose Kit (86 BPM, Dm).wav",
        "Galaxy Kit (80 BPM, Am).wav",
        "OOI Vocal One-shot.wav", "Ikuwayo Cute Vocal One-shot.wav",
        "Hentai Vocal One-shot.wav", "Ouch Drum Loop (95 BPM).wav",
        "Industry Songstarter (165 BPM, G# minor).wav",
        "Engine Room Songstarter (140 BPM, G# minor).wav",
        "Okay Wet Vocal Ad-lib.wav",
        "Whirly Piano Stutters (125 BPM, C).wav",
        "Jazzy Saw Stutter Chords (125 BPM, B).wav",
        "Spoken Japanese 1 Vocal One-shot.wav",
        "Macrath Hardcore Complete 10s.mp3",
        "Emo Rap Complete Phrase 10s.wav",
        "Emo Rap Clear Sung Phrase 8.8s.wav",
        "Iris Jazz Piano Beat (80 BPM, Eb major).wav",
        "Iris Electric Piano Beat (80 BPM, Eb major).wav",
        "Male Break Dry Vocal Loop (140 BPM).wav",
        "Fuck the Club Vocal (110 BPM).wav",
        "Oval Wooh SFX (113 BPM).wav",
        "Arcade Glitch Notification.wav",
        "Happy Retro Arcade.wav",
        "Arcade Game Over.wav",
        "Live Arcade Synth FX (130 BPM, C# minor).wav",
        "Police Siren Pass By.wav",
        "Hyper Cop Car Siren (88 BPM).wav",
        "Cat Meow One-shot.wav",
        "Zombie Dogs Bark.wav",
        "Machine Gun Burst.wav",
        "Firework Rocket.wav",
        "Rare 808 One-shot (F).wav",
        "Freestyle Verse Six Vocal Loop (125 BPM, D#).wav",
        "Damn Vocal Ad-lib.wav",
        "What the Fuck Vocal Ad-lib.wav",
        "Thud Sound Effect.mp3"
    };
    private readonly int[] storeMixerBeatBpms =
        { 160, 120, 158, 133, 185, 152, 152, 144, 136,
          162, 136, 0, 160, 170, 129, 152, 108, 152, 123,
          78, 86, 86, 80, 0, 0, 0, 95, 165, 140, 0, 125, 125, 0, 0, 0, 0,
          80, 80, 140, 110, 113,
          0, 0, 0, 130, 0, 88, 0, 0, 0, 0,
          0, 125, 0, 0, 0 };
    private readonly bool[] gearEquipped = new bool[3];
    private readonly string[] storeNames =
    {
        "伦敦雾 // DRILL 套件",
        "日落巡游 // G-FUNK 套件",
        "休眠模式 // 无署名 BEAT",
        "地下室铬光 // 音色套件",
        "千禧赛博天使 // 音色套件",
        "808 低音轨 // 扩展",
        "地下室葫芦丝",
        "自动修音 // 人声改造",
        "假钻金链 // 视觉增幅器",
        "劳力士（卖家自称）",
        "匪帮头巾 // 便利店限定",
        "霓虹尘埃 // 朦胧音色切片",
        "篮板 Beat",
        "夜间音箱 01",
        "口袋弹跳 02",
        "铬光冲刺 03",
        "深夜循环 04",
        "唱片箱掉落 05",
        "唱片箱掉落 06",
        "唱片箱掉落 07",
        "唱片箱掉落 08",
        "唱片箱掉落 09",
        "网络掉落 01",
        "网络掉落 02",
        "什么？！// 湿声人声点缀",
        "迷你裙 // 160 BPM 人声副歌",
        "硅胶 // 170 BPM 变调副歌",
        "网络掉落 06",
        "网络掉落 07",
        "网络掉落 08",
        "网络掉落 09",
        "网络掉落 10",
        "灵魂小子 // 原生态录音",
        "承诺 // 原生态录音",
        "松弛 // 原生态录音",
        "银河 // 原生态录音",
        "猫叫替声器 // 标准猫叫",
        "暴躁猫替声器 // 长猫叫",
        "OIIA 替声器 // 梗音替换",
        "OOI // MYLK 人声单发",
        "出发吧 // 可爱人声单发",
        "变态 // MYLK 人声单发",
        "好痛 // 95 BPM 鼓循环",
        "工业 // 165 BPM 歌曲开场",
        "机房 // 140 BPM 歌曲开场",
        "好的 // 湿声人声点缀",
        "狗叫替声器 // 哈士奇",
        "旋转钢琴 // 125 BPM 断奏循环",
        "爵士锯波 // 125 BPM 断奏和弦",
        "日语口语 1 // 人声单发",
        "MACRATH 硬核 // 10 秒人声",
        "情绪说唱 // 完整乐句",
        "情绪说唱 // 清晰演唱乐句",
        "鸢尾爵士钢琴 // 80 BPM",
        "鸢尾电钢琴 // 80 BPM",
        "男声 Break // 140 BPM 干声循环",
        "FUCK THE CLUB // 110 BPM 人声",
        "OVAL WOOH // 113 BPM 音效",
        "街机故障提示 // 电子单发",
        "快乐复古街机 // 8-BIT 音效",
        "GAME OVER // 街机语音",
        "LIVE ARCADE // 130 BPM 合成音效",
        "警笛掠过 // 现场音效",
        "超级警车 // 88 BPM 警笛",
        "猫叫 // 动物单发",
        "僵尸犬吠 // 怪物音效",
        "机关枪连射 // 武器音效",
        "烟花火箭 // 爆炸音效",
        "VOICE FX // 变音器",
        "RARE 808 // F 单发",
        "FREESTYLE VERSE SIX // 125 BPM 人声循环",
        "DAMN // 人声单发",
        "WHAT THE FUCK // 人声单发",
        "1995 开机铃 // 复古数码音色",
        "fah // 人声音色",
        "THUD // 重击音效"
    };
    private readonly string[] storeDescriptions =
    {
        "滑音低音、阴暗钢琴和不肯落在正拍的 Kick。解锁「雨夜 UK Drill」。",
        "Funk Bass、口哨 Lead 和一辆并不存在的旧敞篷。解锁「旧敞篷 G-Funk」。",
        "146 BPM · 调性未标注　｜　完整地下室 Trap Beat，冷硬 808 与金属军鼓，适合阴暗叙事。",
        "冷硬 Kick、金属 Snare、失真 808，以及像坏掉地下室音箱一样的空间。解锁原创「Basement Chrome」。",
        "玻璃 Pluck、数码闪光和旧 MP3 播放器里的弹跳鼓组。解锁原创「Y2K 数码亚比」。",
        "不是换音色：给编曲器永久增加第 5 行独立 808 轨。附赠一套会震桌子的示范 Pattern。",
        "气声、簧片感和一点不合时宜的民族气质。适合把任何主题突然吹得很深情。",
        "本地硬修音：将人声吸附到 Beat 调性并保留音色。录音页可随时关闭。",
        "镜头里至少值三张专辑。装备后播放量 +8%，脖子负担 +40%。",
        "没人能看清表盘，但厂牌报价立刻自信。装备后本次发行收入 +12%。",
        "无法证明你来自哪个街区。装备后 DISS 攻击伤害 +10，家人担忧 +20。",
        "从你提供的参考 Beat 分离并重制的朦胧旋律切片。不是换皮：每颗 MELODY 格都会触发真实采样。",
        "114 BPM · 调性未标注　｜　34 秒 Bounce Hip-Hop Beat，弹跳鼓组与低沉贝斯，适合松弛 Flow。",
        "160 BPM · 调性未标注　｜　12 秒暗黑 Trap Beat，重 808 与紧凑鼓点，适合高压说唱。",
        "120 BPM · 调性未标注　｜　4 秒 Bounce Hip-Hop Beat，短促弹跳循环，适合快速搭建段落。",
        "158 BPM · 调性未标注　｜　3 秒高速 Trap Beat，铬光合成器与利落鼓点，适合短句切入。",
        "133 BPM · 调性未标注　｜　7 秒夜间 Lo-Fi Beat，朦胧纹理与松散律动，适合低声叙事。",
        "185 BPM · 调性未标注　｜　5.3 秒 Glitch Trap Beat，碎拍与高速脉冲，适合密集 Flow。",
        "152 BPM · 调性未标注　｜　6.4 秒 Trap Bounce Beat，弹跳低频与清脆军鼓，适合副歌。",
        "152 BPM · 调性未标注　｜　6.5 秒 Cyber Trap Beat，数码合成器与硬鼓，适合未来感段落。",
        "144 BPM · 调性未标注　｜　10.5 秒暗黑 Trap Beat，厚重低频与压迫氛围，适合主歌。",
        "136 BPM · 调性未标注　｜　11 秒氛围 Trap Beat，宽阔铺底与克制鼓组，适合旋律说唱。",
        "162 BPM · 调性未标注　｜　7.4 秒轻快 Guitar Trap Beat，清亮吉他拨弦与弹跳鼓点，适合灵动开场。",
        "136 BPM · 调性未标注　｜　10.5 秒氛围 Trap Beat，空间合成器与稳健节奏，适合完整段落。",
        "时长：0.54 秒　｜　Wet Vocal Ad-lib，一击式人声点缀。",
        "160 BPM · E minor　｜　12 秒干声 Vocal Hook，清晰女声主旋律，适合直接切入副歌。",
        "170 BPM · F♯ minor　｜　12.7 秒变调 Vocal Hook，高音质感与快速律动，适合高速 Trap。",
        "129 BPM · 调性未标注　｜　7.4 秒 Cloud Trap Beat，漂浮铺底与轻盈鼓组，适合旋律说唱。",
        "152 BPM · 调性未标注　｜　6.4 秒 Melodic Trap Beat，明亮旋律与弹跳低频，适合副歌。",
        "108 BPM · 调性未标注　｜　5.9 秒 Sub Bass Trap Beat，深沉次低频与留白鼓点，适合慢 Flow。",
        "152 BPM · 调性未标注　｜　12.6 秒 Glitch Trap Beat，故障切片与密集鼓组，适合实验段落。",
        "123 BPM · 调性未标注　｜　5.2 秒 Lo-Fi Trap Beat，柔化鼓点与旧磁带质感，适合内省主歌。",
        "78 BPM · D minor　｜　12.3 秒原生态 Jazz Hip-Hop Beat，完整鼓组与旧唱片钢琴，温暖松弛。",
        "86 BPM · C minor　｜　原生态 Hip-Hop Beat，完整鼓组与 Soul 吉他，温暖但有重量。",
        "86 BPM · D minor　｜　11.2 秒原生态 Hip-Hop Beat，Top 鼓组与贝斯吉他，更松、更脏。",
        "80 BPM · A minor　｜　原生态 Lo-Fi Hip-Hop Beat，Top 鼓组与合成器，适合夜间氛围。",
        "用标准猫叫演唱 Vocal 的节奏、旋律和强弱。原人声不会进入最终输出。",
        "用更长、更低沉、更暴躁的猫叫演唱 Vocal。独立效果器；原人声不会进入最终输出。",
        "把 Vocal 的每个音节替换成 O / II / A meme 声音，并跟随相对旋律。原人声不会进入输出。",
        "时长：1.1 秒　｜　MYLK 人声 One-shot。",
        "时长：0.9 秒　｜　可爱系日语人声 One-shot。",
        "时长：1.5 秒　｜　MYLK 人声 One-shot。",
        "95 BPM · 调性未标注　｜　5.1 秒 Hip-Hop Beat，重击鼓循环与喊声质感，适合节奏底座。",
        "165 BPM · G♯ minor　｜　11.6 秒工业 Trap Beat，金属打击与机械低频，适合强硬主歌。",
        "140 BPM · G♯ minor　｜　13.7 秒工业 Trap Beat，机房氛围与沉重脉冲，适合暗黑段落。",
        "时长：0.60 秒　｜　Wet Vocal Ad-lib，一击式人声点缀。",
        "用 Husky bark/howl 逐音节替换 Rap Vocal。保留 onset、停顿和 flow；原人声不会进入输出。",
        "125 BPM · C　｜　15.4 秒旋律 Beat，旋转钢琴断奏循环，适合轻快律动。",
        "125 BPM · B　｜　15.4 秒旋律 Beat，爵士锯波断奏和弦，适合电子说唱。",
        "时长：2.84 秒　｜　日语口语人声 One-shot，可作为插入音效使用。",
        "自由速度 · 无固定调性　｜　10.1 秒 Hardcore 完整 Vocal，激烈喊唱质感，适合采样或叠加。",
        "自由速度 · 无固定调性　｜　10.1 秒 Emo Rap 完整 Vocal，情绪化说唱乐句，可直接加入混音。",
        "自由速度 · 无固定调性　｜　8.8 秒 Emo Rap 清晰演唱 Vocal，旋律完整，适合副歌或重混。",
        "80 BPM · E♭ major　｜　15 秒 Jazz Hip-Hop 钢琴和弦 Beat，温暖、松弛、带旧唱片质感。",
        "80 BPM · E♭ major　｜　15 秒 Jazz Hip-Hop 电钢琴和弦 Beat，柔和、圆润、适合 Boom Bap。",
        "140 BPM · 调性未标注　｜　13.7 秒男声干声 Vocal Loop，Break 乐句清晰，适合切片、叠加或重混。",
        "110 BPM · 调性未标注　｜　8.7 秒干声 Vocal Loop，短促直接的俱乐部乐句，适合切片、叠唱或重混。",
        "113 BPM · 调性未标注　｜　2.76 秒 WOOH 人声音效，可作为单发音效插入段落、转场或重拍。",
        "时长：0.39 秒　｜　低频街机故障提示音，适合菜单切换、转场和重拍点缀。",
        "时长：4.00 秒　｜　明亮复古 8-bit 街机提示音，适合胜利段落和轻快转场。",
        "时长：0.72 秒　｜　街机 GAME OVER 语音提示，适合 Punchline 后的快速落点。",
        "130 BPM · C♯ minor　｜　3.00 秒现场街机合成音效，可切片作为电子段落和过门。",
        "时长：9.15 秒　｜　由远及近掠过的警笛，适合叙事场景、Intro 和紧张转场。",
        "88 BPM · 调性未标注　｜　5.45 秒夸张警车警笛，适合 Hyperpop 与高速段落。",
        "时长：0.60 秒　｜　清晰猫叫单发，可用于节拍空隙、笑点或采样切片。",
        "时长：1.43 秒　｜　僵尸犬连续吠叫，适合恐怖氛围和侵略性转场。",
        "时长：2.12 秒　｜　机关枪连续射击音效，适合密集节奏切片和强势段落。",
        "时长：2.19 秒　｜　烟花升空并爆开的火箭音效，适合高潮、结尾和 Drop。",
        "改变人声的质感。",
        "时长：1.71 秒　｜　F 调 808 单发，适合重拍、Drop 和低频点缀。",
        "125 BPM · D♯　｜　23.04 秒 Freestyle 干声 Vocal Loop，完整长句适合切片、叠唱或重混。",
        "时长：0.83 秒　｜　DAMN 干声 Vocal Ad-lib，可作为单发音效插入 Punchline。",
        "时长：1.67 秒　｜　WHAT THE FUCK 干声 Vocal Ad-lib，可作为反应音效或转场强调。",
        "复古电脑开机质感的 FM 铃声，带双声道延迟与明亮高八度泛音。购买后加入 Melody 音色。",
        "1.75 秒原声 fah 人声采样，可随 Melody 键盘变调演奏。第一章与第二章商店均有出售。",
        "时长：3.11 秒　｜　低沉重击单发音效，可放入音效器时间线。第一章与第二章商店均有出售。"
    };
    private readonly string[] storeNamesEnglish =
    {
        "LONDON FOG DRILL KIT",
        "SUNSET G-FUNK PACK",
        "SLEEP MODE // UNSIGNED BEAT",
        "BASEMENT CHROME KIT",
        "Y2K CYBER ANGEL PACK",
        "808 BASS TRACK // EXPANSION",
        "BASEMENT HULUSI",
        "AUTO TUNE // VOCAL MOD",
        "FAKE DIAMOND CHAIN // VISUAL AMP",
        "ROLEX (SELLER'S CLAIM)",
        "GANG BANDANA // STORE EXCLUSIVE",
        "NEON DUST // HAZY MELODY SLICE",
        "BACKBOARD BEAT",
        "NIGHT CRATE 01", "POCKET BOUNCE 02", "CHROME SPRINT 03",
        "AFTERHOURS LOOP 04", "CRATE DROP 05", "CRATE DROP 06",
        "CRATE DROP 07", "CRATE DROP 08", "CRATE DROP 09",
        "NET DROP 01", "NET DROP 02", "WHAT?! // WET VOCAL AD-LIB",
        "MINI SKIRT // 160 BPM VOCAL HOOK",
        "SILICONE // 170 BPM PITCHED HOOK", "NET DROP 06", "NET DROP 07", "NET DROP 08",
        "NET DROP 09", "NET DROP 10",
        "SOULBOI // ORGANIC SESSION",
        "PROMISE // ORGANIC SESSION",
        "LOOSE // ORGANIC SESSION",
        "GALAXY // ORGANIC SESSION",
        "CAT VOCALIZER // TEXTBOOK MEOW",
        "GRUMPY CAT VOCALIZER // LONG MEOW",
        "OIIA VOCALIZER // MEME REPLACEMENT",
        "OOI // MYLK VOCAL ONE-SHOT",
        "IKUWAYO // CUTE VOCAL ONE-SHOT",
        "HENTAI // MYLK VOCAL ONE-SHOT",
        "OUCH // 95 BPM DRUM LOOP",
        "INDUSTRY // 165 BPM SONGSTARTER",
        "ENGINE ROOM // 140 BPM SONGSTARTER",
        "OKAY // WET VOCAL AD-LIB",
        "DOG VOCALIZER // HUSKY REPLACEMENT",
        "WHIRLY PIANO // 125 BPM STUTTER LOOP",
        "JAZZY SAW // 125 BPM STUTTER CHORDS",
        "SPOKEN JAPANESE 1 // VOCAL ONE-SHOT",
        "MACRATH HARDCORE // 10S VOCAL",
        "EMO RAP // COMPLETE PHRASE",
        "EMO RAP // CLEAR SUNG PHRASE",
        "IRIS JAZZ PIANO // 80 BPM",
        "IRIS ELECTRIC PIANO // 80 BPM",
        "MALE BREAK // 140 BPM DRY VOCAL LOOP",
        "FUCK THE CLUB // 110 BPM VOCAL",
        "OVAL WOOH // 113 BPM SFX",
        "ARCADE GLITCH // NOTIFICATION ONE-SHOT",
        "HAPPY RETRO ARCADE // 8-BIT SFX",
        "GAME OVER // ARCADE VOICE",
        "LIVE ARCADE // 130 BPM SYNTH FX",
        "POLICE SIREN PASS-BY // FIELD SFX",
        "HYPER COP CAR // 88 BPM SIREN",
        "CAT MEOW // ANIMAL ONE-SHOT",
        "ZOMBIE DOGS // MONSTER BARK",
        "MACHINE GUN // WEAPON BURST",
        "FIREWORK ROCKET // EXPLOSION SFX",
        "VOICE FX // VOICE CHANGER",
        "RARE 808 // F ONE-SHOT",
        "FREESTYLE VERSE SIX // 125 BPM VOCAL LOOP",
        "DAMN // VOCAL ONE-SHOT",
        "WHAT THE FUCK // VOCAL ONE-SHOT",
        "1995 STARTUP BELL // RETRO DIGITAL TIMBRE",
        "fah // VOCAL TIMBRE",
        "THUD // IMPACT SFX"
    };
    private readonly string[] storeDescriptionsEnglish =
    {
        "Sliding bass, dark piano, and kicks that refuse the downbeat. Unlocks Rainy Night UK Drill.",
        "Funk bass, whistle lead, and an imaginary old convertible. Unlocks Old Convertible G-Funk.",
        "146 BPM · key unlisted  |  Full basement Trap beat with cold 808s and metallic snares for dark storytelling.",
        "Hard kicks, metallic snares, distorted 808s, and a broken-basement-speaker room sound.",
        "Glass plucks, digital sparkle, and bouncing drums from an old MP3 player.",
        "Adds a permanent fifth 808 track to the sequencer, plus a desk-shaking demo pattern.",
        "Breathy reeds and unexpectedly heartfelt folk color for any melody.",
        "Local hard tuning that follows the beat key while preserving vocal tone. Toggle it while recording.",
        "Worth at least three albums on camera. +8% plays; +40% neck strain.",
        "Nobody can read the dial, but the label quote gains confidence. +12% release income.",
        "Proves nothing about your block. +10 DISS damage; +20 family concern.",
        "A hazy melody slice rebuilt from your reference beat. Every MELODY step triggers the real sample.",
        "114 BPM · key unlisted  |  34-sec Bounce Hip-Hop beat with springy drums and low bass for a relaxed flow.",
        "160 BPM · key unlisted  |  12-sec Dark Trap beat with heavy 808s and tight drums for high-pressure rap.",
        "120 BPM · key unlisted  |  4-sec Bounce Hip-Hop beat with a compact loop for building sections quickly.",
        "158 BPM · key unlisted  |  3-sec high-speed Trap beat with chrome synths and sharp drums for short bars.",
        "133 BPM · key unlisted  |  7-sec Night Lo-Fi beat with hazy texture and loose groove for quiet storytelling.",
        "185 BPM · key unlisted  |  5.3-sec Glitch Trap beat with broken drums and fast pulses for dense flows.",
        "152 BPM · key unlisted  |  6.4-sec Trap Bounce beat with elastic lows and crisp snares for hooks.",
        "152 BPM · key unlisted  |  6.5-sec Cyber Trap beat with digital synths and hard drums for futuristic verses.",
        "144 BPM · key unlisted  |  10.5-sec Dark Trap beat with thick lows and tense atmosphere for verses.",
        "136 BPM · key unlisted  |  11-sec Ambient Trap beat with wide pads and restrained drums for melodic rap.",
        "162 BPM · key unlisted  |  7.4-sec upbeat Guitar Trap beat with bright guitar plucks and bouncing drums for a nimble opening.",
        "136 BPM · key unlisted  |  10.5-sec Ambient Trap beat with spacious synths and a steady groove for full sections.",
        "Length: 0.54 sec  |  Wet vocal ad-lib for one-shot accents.",
        "160 BPM · E minor  |  12-sec dry vocal hook with a clear female lead, ready for a chorus.",
        "170 BPM · F# minor  |  12.7-sec pitched vocal hook with a bright high register for fast Trap.",
        "129 BPM · key unlisted  |  7.4-sec Cloud Trap beat with floating pads and light drums for melodic rap.",
        "152 BPM · key unlisted  |  6.4-sec Melodic Trap beat with a bright lead and bouncing lows for hooks.",
        "108 BPM · key unlisted  |  5.9-sec Sub Bass Trap beat with deep lows and sparse drums for a slow flow.",
        "152 BPM · key unlisted  |  12.6-sec Glitch Trap beat with chopped textures and dense drums for experiments.",
        "123 BPM · key unlisted  |  5.2-sec Lo-Fi Trap beat with softened drums and worn-tape texture for introspection.",
        "78 BPM · D minor  |  12.3-sec Organic Jazz Hip-Hop beat with full drums and dusty vinyl piano.",
        "86 BPM · C minor  |  Organic Hip-Hop beat with full drums and soul guitar; warm with real weight.",
        "86 BPM · D minor  |  11.2-sec Organic Hip-Hop beat with top drums and bass guitar; loose and dirty.",
        "80 BPM · A minor  |  Organic Lo-Fi Hip-Hop beat with top drums and synth for a floating night mood.",
        "Sings the Vocal's rhythm, melody, and dynamics with a textbook cat meow. No dry human Vocal reaches the output.",
        "Sings the Vocal with a longer, lower, grumpier cat meow. A separate replacement effect with no dry human Vocal.",
        "Replaces every Vocal syllable with O / II / A meme phonemes while following the relative melody. No dry human Vocal.",
        "Length: 1.1 sec  |  MYLK vocal one-shot.",
        "Length: 0.9 sec  |  Cute Japanese vocal one-shot.",
        "Length: 1.5 sec  |  MYLK vocal one-shot.",
        "95 BPM · key unlisted  |  5.1-sec Hip-Hop beat with a heavy drum loop and shouted texture for rhythm beds.",
        "165 BPM · G# minor  |  11.6-sec Industrial Trap beat with metallic hits and mechanical lows for hard verses.",
        "140 BPM · G# minor  |  13.7-sec Industrial Trap beat with engine-room ambience and heavy pulses.",
        "Length: 0.60 sec  |  Wet vocal ad-lib for one-shot accents.",
        "Replaces each Rap syllable with a Husky bark/howl while preserving onsets, gaps, and flow. No dry Vocal.",
        "125 BPM · C  |  15.4-sec melodic beat with a whirly piano stutter loop for upbeat grooves.",
        "125 BPM · B  |  15.4-sec melodic beat with jazzy saw stutter chords for electronic rap.",
        "Length: 2.84 sec  |  Spoken Japanese vocal one-shot for insert SFX.",
        "Free tempo · no fixed key  |  10.1-sec complete Hardcore vocal with an aggressive shouted delivery.",
        "Free tempo · no fixed key  |  10.1-sec complete Emo Rap vocal with an emotional rap phrase for mixing.",
        "Free tempo · no fixed key  |  8.8-sec clearly sung Emo Rap vocal with a complete melody for hooks or remixes.",
        "80 BPM · Eb major  |  15-second warm, loose Jazz Hip-Hop piano chord beat.",
        "80 BPM · Eb major  |  15-second mellow electric-piano Jazz Hip-Hop beat for Boom Bap.",
        "140 BPM · key unlisted  |  13.7-sec dry male vocal loop with a clear break phrase for chopping, layering, or remixing.",
        "110 BPM · key unlisted  |  8.7-sec dry vocal loop with a direct club phrase for chopping, layering, or remixing.",
        "113 BPM · key unlisted  |  2.76-sec WOOH vocal SFX for one-shot accents, transitions, or downbeats.",
        "Length: 0.39 sec  |  Bass-heavy arcade glitch notification for menu cuts, transitions, and downbeats.",
        "Length: 4.00 sec  |  Bright retro 8-bit arcade cue for wins and upbeat transitions.",
        "Length: 0.72 sec  |  Arcade GAME OVER voice cue for a fast hit after a punchline.",
        "130 BPM · C# minor  |  3.00-sec live-arcade synth effect for electronic sections and transitions.",
        "Length: 9.15 sec  |  Passing police siren for narrative scenes, intros, and tense transitions.",
        "88 BPM · key unlisted  |  5.45-sec exaggerated cop-car siren for Hyperpop and fast sections.",
        "Length: 0.60 sec  |  Clean cat-meow one-shot for rhythmic gaps, jokes, and sample chops.",
        "Length: 1.43 sec  |  Zombie-dog bark sequence for horror texture and aggressive transitions.",
        "Length: 2.12 sec  |  Machine-gun burst for dense rhythmic chops and hard sections.",
        "Length: 2.19 sec  |  Rising and exploding firework rocket for climaxes, endings, and drops.",
        "Change the texture of vocals.",
        "Length: 1.71 sec  |  F-key 808 one-shot for downbeats, drops, and low-end accents.",
        "125 BPM · D#  |  23.04-sec dry Freestyle vocal loop with a complete phrase for chopping, layering, or remixing.",
        "Length: 0.83 sec  |  Dry DAMN vocal ad-lib for punchline one-shots.",
        "Length: 1.67 sec  |  Dry WHAT THE FUCK vocal ad-lib for reactions and transition accents.",
        "An FM bell with retro computer-startup character, stereo delay, and bright octave harmonics. Adds a Melody timbre.",
        "A 1.75-second original fah vocal sample, pitchable across the Melody keyboard. Sold in both chapter stores.",
        "Length: 3.11 sec  |  A low, heavy impact one-shot for the SFX timeline. Sold in both chapter stores."
    };
    private readonly int[] storePrices =
        { 0, 0, 0, 0, 0, 0, 0, 0, 0, 150, 100, 0, 100,
          80, 70, 70, 90, 80, 70, 80, 100, 100,
          120, 120, 60, 70, 70, 120, 110, 100, 140, 100,
          160, 180, 150, 170, 120, 140, 150,
          60, 60, 70, 100, 160, 150, 60, 140, 130, 130, 70, 100, 100, 90,
          150, 150, 110, 90, 60,
          50, 70, 50, 100, 100, 90, 50, 70, 90, 80,
          300,
          60, 140, 50, 60, 180, 120, 80 };
    private int briefIndex;
    private int beatIndex;
    private int uiLanguageIndex = -1;
    private int gameLanguageIndex = -1;
    private bool transcriptionUsesLyricGuide = true;
    private readonly string[] uiLanguageNames =
        { "中文", "ENGLISH", "日本語", "한국어" };
    private readonly string[] gameLanguageNames = { "中文", "ENGLISH", "日本語", "한국어", "AUTO" };
    private readonly string[] whisperLanguageCodes = { "zh", "en", "ja", "ko", "auto" };
    private string lyrics = "不要香菜 但你别走开\n电话不接 我还在等待\n凌晨三点 门口徘徊\n这单超时 但感情还在";
    private string status = "所有声音只在本机处理";
    private bool isRecording;
    private bool isArmingRecording;
    private AudioClip microphoneInputClip;
    private string microphoneDeviceName = "";
    private bool microphoneInputReady;
    private bool microphoneInputPreparing;
    private int microphoneInputGeneration;
    private long recordButtonPressedTimestamp;
    private float microphoneAmbientLevel;
    private float recordingCountdownStepStartedAt;
    private const float MaximumRecordingSeconds = 60f;
    // Keep the circular microphone buffer longer than the maximum take so a
    // full minute never wraps onto its own starting sample.
    private const int MicrophoneBufferSeconds = 65;
    private const int MicrophoneSampleRate = 44100;
    private int recordingStartSample;
    private int countInBeat;
    private float recordStartedAt;
    private float vocalTimingOffset = -.08f;
    private AudioClip vocalClip;
    private bool vocalIsFallback;
    private bool quietModeTake;
    private int vocalContentMode; // 0 未确认，1 照歌词本，2 自由发挥
    private bool isTranscribing;
    private bool isPreparingRecordedTake;
    private string transcribedLyrics = "";
    private string transcriptionStatus = "尚未分析实际唱词";
    private bool liveTranscriptionBusy;
    private int liveTranscriptionGeneration;
    private string liveTranscript = "";
    private string liveConfirmedTranscript = "";
    private string liveTentativeTranscript = "";
    private string livePreviousHypothesis = "";
    private int lyricEditorFirstLine;
    private int pendingLyricEditorFocusLine = -1;
    private int transcriptViewportStart;
    private int transcriptViewportTotalRows;
    private bool transcriptViewportFollowsLatest = true;
    private string liveTranscriptionStatus = "等待录音";
    private float liveInputLevel;
    // Smoothed presentation state for the diss battle hardware-style mic meter.
    // Kept separate from liveInputLevel so the UI can fall naturally and hold
    // peaks without changing any recording or scoring behaviour.
    private float dissMicDisplayLevel;
    private float dissMicPeakLevel;
    private float dissMicPeakHoldUntil;
    private float dissRecordPressedUntil;
    private float dissStopPressedUntil;
    private float dissSubmitPressedUntil;
    private int flowScore;
    private int flowKeywordHits;
    private int recordingTaskRelevanceScore = -1;
    private int flowRhymeHits;
    private int flowRhymeBonus;
    private int flowRhymeAccuracy;
    private int flowRhymeDensity;
    private int flowRhymeChainScore;
    private int flowRhymeComplexity;
    private string flowRhymeScheme = "—";
    private bool flowRhymeFinalized;
    private readonly HashSet<string> flowRhymeTokens =
        new HashSet<string>(StringComparer.OrdinalIgnoreCase);
    private int flowRhythmHits;
    private int flowRhythmAttempts;
    private float flowTimingQualityTotal;
    private int flowRhythmChain;
    private int vocalRhythmStabilityScore;
    private int vocalActivityScore;
    private int vocalClarityScore;
    private int vocalCompletenessScore;
    private int recordingRhythmScore;
    private int recordingFlowScore;
    private int recordingTimingScore;
    private int recordingEnergyScore;
    private int recordingPronunciationScore;
    private int recordingEmotionScore;
    private int recordingLyricsAccuracyScore;
    private int recordingPerformanceScore;
    private bool recordingLyricsAccuracyAvailable;
    private float flowDetectedVoiceSeconds;
    private float flowClarityTotal;
    private int flowClaritySamples;
    private Dictionary<char, string> mandarinRhymeReadings;
    private Dictionary<string, string> englishRhymeReadings;
    private string flowScoreFeedback = "等待开麦";
    private string lastFlowScoredTranscript = "";
    private float flowScoreFlashUntil;
    private float flowPreviousVoiceLevel;
    private float flowLastOnsetAt = -10f;
    private bool liveInputLikelyVoice;
    private bool flowVoiceGateOpen;
    private float flowVoiceCandidateSeconds;
    private float flowPendingVoiceOnsetAt = -1f;
    private float lowVoiceSeconds;
    private float lowVoiceWarningUntil;
    private float guidedLyricProgress;
    private float guidedConfirmedProgress;
    private float guidedVoiceSeconds;
    private float guidedLastRhythmAwardAt;
    private float recordingLeakFloor;
    private float recordingGateThreshold = .012f;
    private System.Diagnostics.Process liveWhisperProcess;
    private System.Diagnostics.Process qwenLiveServerProcess;
    private System.Diagnostics.Process ollamaServerProcess;
    private bool qwenLiveServerStarting;
    private System.Diagnostics.Process finalWhisperProcess;
    private readonly AiRuntimeProcessRegistry aiRuntimeProcesses =
        new AiRuntimeProcessRegistry();
    private readonly List<UnityWebRequest> activeOllamaRequests =
        new List<UnityWebRequest>();
    private bool aiRuntimeShuttingDown;
    private bool aiRuntimeShutdownComplete;
    private int transcriptionGeneration;
    private AudioClip autoToneClip;
    private AudioSource beatSource;
    private AudioSource vocalSource;
    private AudioSource padSource;
    private AudioSource melodyPadSource;
    private AudioSource lobbyBgmSource;
    private AudioSource storeBeatPreviewSource;
    private AudioClip startup1995BellStorePreviewClip;
    private AudioClip fahStorePreviewClip;
    private AudioSource dialogueSource;
    private AudioSource phoneNotificationSource;
    private AudioSource releaseSfxSource;
    private AudioSource releaseCommentSfxSource;
    private AudioSource dissSettlementSfxSource;
    private AudioSource dissArrowSfxSource;
    private AudioSource lyricPhraseSfxSource;
    private AudioClip dialogueBlipClip;
    private AudioClip phoneNotificationClip;
    private AudioClip dialogueChoiceConfirmClip;
    private AudioClip producerFeatBeatClip;
    private AudioClip releaseTickClip;
    private AudioClip releaseRevealClip;
    private AudioClip releaseRewardClip;
    private AudioClip releaseCommentClip;
    private AudioClip releaseCommentPopClip;
    private AudioClip releaseChartTickClip;
    private AudioClip releaseChartLockClip;
    private AudioClip releaseGoalClearClip;
    private AudioClip dissDamageCalculateClip;
    private AudioClip dissDamageConfirmClip;
    private AudioClip dissArrowLaunchClip;
    private AudioClip dissArrowImpactClip;
    private AudioClip dissArrowFinalImpactClip;
    private AudioClip lyricPhraseSelectClip;
    private AudioClip lyricLineConfirmClip;
    private AudioClip lyricFirstLineLockClip;
    private AudioClip lyricRhymeHitClip;
    private AudioClip lyricRhymeBonusClip;
    private AudioClip[] beatClips;
    private readonly AudioClip[] storeMixerBeatClips =
        new AudioClip[StoreMixerBeatCount];
    private readonly bool[] storeMixerBeatClipOwned =
        new bool[StoreMixerBeatCount];
    // 0 = unchecked, 1 = all required assets exist, -1 = incomplete/retired.
    private readonly sbyte[] storeMixerBeatContentAvailability =
        new sbyte[StoreMixerBeatCount];
    private AudioClip[] padPreviewClips;
    private readonly AudioClip[] internetPianoKeyClips = new AudioClip[24];
    private int internetPianoLastSemitone = -1;
    private float internetPianoKeyFlashUntil;
    private int padPreviewStyle = -1;
    private float[] kitKick;
    private float[] kitSnare;
    private float[] kitHat;
    private float[] kit808;
    private float[] kitBass;
    private float[][] styleKicks;
    private float[][] styleSnares;
    private float[][] styleHats;
    private float[][] styleAccents;
    private float[][] styleBassSamples;
    private float[] jazzPianoWave;
    private float[] electricPianoWave;
    private float[] tinyBellWave;
    private float[] fahWave;
    private const float IrisKeysSampleRoot = 155.56f; // Eb3
    private float[] hulusiWave;
    private float[] acousticGuitarWave;
    private float[][] uprightPianoSamples;
    private float[][] greenGuitarSamples;
    private readonly float[] uprightPianoSampleFrequencies =
        { 138.59f, 155.56f, 174.61f, 196f, 220f };
    private readonly float[] greenGuitarSampleFrequencies =
        { 164.81f, 174.61f, 185f, 196f, 207.65f };
    private float[] neonDustWave;
    private float[] neonDustLoop;
    private float[][] neonDustPitchLoops;
    private float[] oiiaCatWave;
    private bool realKitLoaded;
    private int currentBeatStep = -1;
    private int rhythmCombo;
    private int rhythmBestCombo;
    private int rhythmScore;
    private int rhythmHits;
    private string rhythmJudgement = "READY";
    private float rhythmJudgementUntil;
    private readonly float[] padFlashUntil = new float[5];
    private readonly float[] studioPadActiveUntil = new float[13];
    private readonly float[] studioMeterLevels = new float[5];
    private readonly float[] studioMeterPeaks = new float[5];
    private readonly float[] studioMeterPeakHoldUntil = new float[5];
    private readonly float[] studioMeterSpectrum = new float[256];
    private readonly float[] studioWaveformSamples = new float[512];
    private readonly int[] studioMeterBandStarts = { 1, 2, 5, 12, 28 };
    private readonly int[] studioMeterBandEnds = { 2, 5, 12, 28, 92 };
    private readonly float[] studioMeterBandGains = { 72f, 86f, 104f, 136f, 184f };
    private readonly int[] studioMeterSegmentSourceY = { 345, 328, 311, 294, 276, 259, 245, 231, 217 };
    private readonly float[] trackVolumes = { 1f, .9f, .82f, 1.35f, 1f };
    private bool trackMixDirty;
    private bool isMixing;
    private float mixProgress;
    private float mixStartedAt;
    private float mixElapsedSeconds;
    private int cash = 120;
    private int releaseIncome;
    private int releaseFanGain;
    private int releaseLabelGain;
    private int fans = 3;
    private int streetReputation;
    private int internetTraffic;
    private int labelHealth = 18;
    private int daysLeft = 7;
    private int plays;
    private int rating;
    private int releaseTaskRelevanceScore = -1;
    private int releaseCount;
    private int undergroundChartRank;
    private int releaseChartRankBefore;
    private int releaseChartRankAfter;
    private int undergroundChartScore;
    private static readonly int[] IncomeObjectiveCashRewards = { 80, 150, 300, 600 };
    private static readonly int[] ChartObjectiveTargets = { 50, 40, 25, 10, 1 };
    private static readonly int[] ChartObjectiveFanRewards = { 6, 10, 20, 40, 100 };
    private static readonly int[] ChartObjectiveRepRewards = { 2, 3, 5, 8, 15 };
    private static readonly int[] QualityObjectiveTargets = { 60, 70, 80, 90, 96 };
    private static readonly int[] QualityObjectiveCashRewards = { 60, 100, 180, 300, 500 };
    private static readonly int[] QualityObjectiveRepRewards = { 1, 2, 4, 6, 10 };
    private static readonly int[] IncomeObjectiveTargets = { 150, 400, 800, 1500 };
    private readonly int[] labelObjectiveTiers = { 0, 0, 0 };
    private int bestReleaseRating;
    private int cumulativeReleaseIncome;
    private int releaseControversyScore;
    private int releaseObjectiveRewardCash;
    private int releaseObjectiveRewardFans;
    private int releaseObjectiveRewardRep;
    private readonly List<string> releaseCompletedObjectives = new List<string>();
    private readonly List<int> recentReleasePlays = new List<int>();
    private readonly List<int> recentReleaseRatings = new List<int>();
    private readonly List<int> recentReleaseControversy = new List<int>();
    private readonly List<string> liveComments = new List<string>();
    private readonly List<string> liveCommentAuthors = new List<string>();
    private readonly List<CommentPersona> liveCommentPersonas = new List<CommentPersona>();
    private readonly List<string> liveCommentReplies = new List<string>();
    private readonly List<ReleaseCommentTrace> liveCommentTraces =
        new List<ReleaseCommentTrace>();
    private readonly HashSet<string> occupiedDiscussionFamilies =
        new HashSet<string>(StringComparer.OrdinalIgnoreCase);
    [SerializeField] private bool releaseCommentTraceEnabled = true;
    [SerializeField] private bool forceDiscussionOffline = false;
    private readonly Dictionary<string, int> commenterAppearanceCounts =
        new Dictionary<string, int>();
    // Keep a short memory across releases. The live list is cleared whenever a
    // new song is published, so without this the same offline/AI line can come
    // straight back on the next song.
    private readonly List<string> recentReleaseCommentHistory = new List<string>();
    private const int RecentReleaseCommentHistoryLimit = 12;
    private readonly Dictionary<string, int> lyricMotifHistory =
        new Dictionary<string, int>();
    private string currentReleaseMotif = "";
    private string currentReleaseMotifChinese = "";
    private string currentReleaseMotifEnglish = "";
    private int currentReleaseMotifCount;
    private int playerStyleWeirdness;
    private static readonly string[] FanCommentIds =
        { "@dayone_dre", "@basementangel", "@nightbus.mp3" };
    private static readonly string[] CasualCommentIds =
        { "@basementkid", "@scrollingpast", "@busstop.wav" };
    private bool releaseMemeViral;
    private int releaseMemeBonusPlays;
    private bool releaseChaosSpike;
    private int releaseChaosBonusPlays;
    private float releaseMemePotential;
    private string releaseBossReview = "";
    private string releaseBossReviewPoolId = "";
    private readonly List<string> recentReleaseBossReviewIds =
        new List<string>();
    private const int RecentReleaseBossReviewLimit = 12;
    private float releaseSequenceStartedAt = -100f;
    private int releaseSequenceCueMask;
    private int releaseVisibleCommentCount;
    private float releaseNextCommentRevealAt;
    private float releaseNextCountTickAt;
    private float releaseCommentPopUntil;
    private bool releaseScoreAcknowledged;
    private bool releaseResultAcknowledged;
    private bool releaseUploadPending;
    private const float ReleaseScoreHoldAt = 5.38f;
    private const float ReleaseResultHoldAt = 6.55f;
    private const float ReleaseSequenceDuration = 7.95f;
    private const float ReleaseCommentsBeginAt = 7.72f;
    private static readonly string[] HaterCommentIds =
        { "@skipbutton", "@refundmyears", "@wronglabel" };
    private static readonly string[] RapHeadCommentIds =
        { "@barcounter_16", "@pocketwatcher", "@808archive" };
    private static readonly string[] MemeSpreadComments =
    {
        "This makes no sense. I've played it fourteen times.",
        "Why is the nonsense part already stuck in my head?",
        "What did you put in this song?"
    };
    private static readonly string[] MemeSpreadCommentsChinese =
    {
        "完全听不懂，但我已经循环十四遍了。",
        "为什么最莫名其妙的那句已经住进我脑子了？",
        "你到底往这首歌里放了什么？"
    };
    private int releaseCommentTarget = 4;
    private int releaseCommentFirstVisible;
    private bool localAiEnabled = true;
    private LocalAiState localAiState = LocalAiState.Starting;
    private bool aiGenerating;
    private string aiCommentStatus = "厂牌舆情组待机";
    private int releaseGeneration;
    private Vector2 commentsScroll;
    // Temporary playtest switches. Keep them off for the authored chapter
    // order; TRACK 05 is unlocked by UNKNOWN after HEARTBREAK.
    private static readonly bool DebugTriggerHeartbreakAtCareerStart = false;
    private static readonly bool DebugTriggerProducerFeatAtCareerStart = false;
    private const int ProducerInviteEventIndex = 3;
    private const int ProducerFeatTaskRewardCash = 120;
    private readonly bool[] careerEventSeen = new bool[4];
    private bool careerEventPending;
    private bool careerEventResolved;
    private int careerEventIndex = -1;
    private string careerEventResult = "";
    private bool freestyleContactUnread;
    private bool freestyleStoryComplete;
    private bool producerCollabActive;
    private const int ProducerCollabBeatIndex = 5;
    private const int ProducerCollabBeatScore = 82;
    private bool producerCollabReleased;
    private bool producerCollabSucceeded;
    private bool producerContactUnread;
    private bool producerContactAccepted;
    private bool producerFeatStoryComplete;
    private bool sfxSamplerUnlocked;
    private bool producerCollabUsedSfx;
    private const int ProducerFeatArchiveAudioId = 99;
    private int producerFeatArchiveScore;
    private int producerFeatArchiveInternetTraffic;
    private string producerFeatArchiveSongTitle = "";
    private float producerFeatArchiveVocalOffset;
    private AudioClip producerFeatArchiveBeatClip;
    private AudioClip producerFeatArchiveVocalClip;
    private int producerFeatDialogueStep;
    private readonly int[] producerFeatDialogueChoices = { -1, -1 };
    private int producerFeatOpeningRevealCount;
    private int producerFeatResponseRevealCount;
    private float producerFeatNextRevealAt;
    private bool specialDissActive;
    private int dissOpponentProfileIndex;
    private int dissLastOpponentProfileIndex = -1;
    private bool dissOpponentProfilePrepared;
    private const int FirstStoryDissOpponentProfileIndex = 0;
    private static readonly string[] DissOpponentNames =
        { "RUSTY KID", "VANTA VEE", "STATIC GHOST" };
    private static readonly string[] DissOpponentTagsChinese =
        { "北区传说", "热榜女王", "地下频道幽灵" };
    private static readonly string[] DissOpponentTagsEnglish =
        { "NORTHSIDE LEGEND", "CHART QUEEN", "PIRATE SIGNAL GHOST" };
    private static readonly string[] DissVictoryHostLinesChinese =
    {
        "主持人：对手的麦克风还开着，但他的说唱生涯已经静音了。",
        "主持人：观众要求加赛，对手要求重新投胎。",
        "主持人：对手刚才还想要金链，现在只想要个台阶。",
        "主持人：你控制了全场，对手只控制住了眼泪。",
        "主持人：你把 Diss 战打成了对手的道歉发布会。",
        "主持人：对手准备了三页狠话，最后只用上了遗言。",
        "主持人：金链归你，对手的评论区也归你了。",
        "主持人：医护人员已入场，准备抢救对手的播放量。",
        "主持人：比赛结束了，不是时间到了，是对手没词了。",
        "主持人：胜负已定，对手唯一押中的韵是“完了”和“算了”。"
    };
    private static readonly string[] DissVictoryHostLinesEnglish =
    {
        "HOST: THEIR MIC IS STILL LIVE, BUT THEIR RAP CAREER HAS BEEN MUTED.",
        "HOST: THE CROWD WANTS A REMATCH. YOUR OPPONENT WANTS A NEW LIFE.",
        "HOST: THEY WANTED THE GOLD CHAIN. NOW THEY JUST WANT A WAY OFF THE STAGE.",
        "HOST: YOU CONTROLLED THE ROOM. YOUR OPPONENT BARELY CONTROLLED THE TEARS.",
        "HOST: YOU TURNED THE DISS BATTLE INTO YOUR OPPONENT'S PUBLIC APOLOGY.",
        "HOST: YOUR OPPONENT BROUGHT THREE PAGES OF THREATS AND ONLY USED THEIR LAST WORDS.",
        "HOST: THE CHAIN IS YOURS, AND SO IS YOUR OPPONENT'S COMMENT SECTION.",
        "HOST: THE MEDICS ARE HERE TO RESUSCITATE YOUR OPPONENT'S STREAMS.",
        "HOST: THE MATCH ENDED NOT BECAUSE TIME RAN OUT, BUT BECAUSE YOUR OPPONENT RAN OUT OF BARS.",
        "HOST: IT'S SETTLED. THE ONLY RHYME THEY LANDED WAS ‘DONE’ WITH ‘GONE.’"
    };
    private static readonly string[] DissDefeatHostLinesChinese =
    {
        "主持人：你的麦克风还开着，但观众已经开始退场了。",
        "主持人：你要求加赛，观众要求直接结算。",
        "主持人：金链没拿到，台阶也快下不去了。",
        "主持人：对手控制了全场，你只控制住了眼泪。",
        "主持人：你把 Diss 战打成了自己的退圈发布会。",
        "主持人：你准备了三页狠话，最后听起来像求职简历。",
        "主持人：金链归对手，你的评论区也快守不住了。",
        "主持人：医护人员已入场，你说你还能再抢救一下。",
        "主持人：比赛结束了，不是时间到了，是你没词了。",
        "主持人：胜负已定，你唯一押中的韵是“输了”和“服了”。"
    };
    private static readonly string[] DissDefeatHostLinesEnglish =
    {
        "HOST: YOUR MIC IS STILL LIVE, BUT THE CROWD IS ALREADY LEAVING.",
        "HOST: YOU WANT A REMATCH. THE CROWD WANTS TO GO STRAIGHT TO THE RESULT.",
        "HOST: YOU DIDN'T GET THE CHAIN, AND YOU'RE RUNNING OUT OF WAYS OFF THE STAGE.",
        "HOST: YOUR OPPONENT CONTROLLED THE ROOM. YOU BARELY CONTROLLED THE TEARS.",
        "HOST: YOU TURNED THE DISS BATTLE INTO YOUR OWN RETIREMENT ANNOUNCEMENT.",
        "HOST: YOU BROUGHT THREE PAGES OF THREATS. THEY SOUNDED LIKE A JOB APPLICATION.",
        "HOST: THE CHAIN GOES TO YOUR OPPONENT, AND YOUR COMMENT SECTION IS NEXT.",
        "HOST: THE MEDICS ARE HERE. YOU SAY THERE'S STILL TIME TO SAVE YOU.",
        "HOST: THE MATCH ENDED NOT BECAUSE TIME RAN OUT, BUT BECAUSE YOU RAN OUT OF BARS.",
        "HOST: IT'S SETTLED. THE ONLY RHYME YOU LANDED WAS ‘LOST’ WITH ‘TOSSED.’"
    };
    private string DissOpponent => DissOpponentNames[Mathf.Clamp(
        dissOpponentProfileIndex, 0, DissOpponentNames.Length - 1)];
    private string DissOpponentTag => UsesEnglishContent()
        ? DissOpponentTagsEnglish[Mathf.Clamp(dissOpponentProfileIndex, 0,
            DissOpponentTagsEnglish.Length - 1)]
        : DissOpponentTagsChinese[Mathf.Clamp(dissOpponentProfileIndex, 0,
            DissOpponentTagsChinese.Length - 1)];
    private string DissKeyword => BuildDissWeaknessNameList();
    private string DissDossier => BuildDissDossier();
    private GUIStyle titleStyle;
    private GUIStyle subtitleStyle;
    private GUIStyle bodyStyle;
    private GUIStyle buttonStyle;
    private GUIStyle cardStyle;
    private GUIStyle sceneCardStyle;
    private GUIStyle smallStyle;
    private GUIStyle phoneHeaderStyle;
    private GUIStyle phoneContactNameStyle;
    private GUIStyle phoneNavStyle;
    private GUIStyle phoneStatusStyle;
    private GUIStyle phoneButtonLabelStyle;
    private GUIStyle beatHeaderStyle;
    private GUIStyle beatButtonLabelStyle;
    private GUIStyle beatSaveButtonStyle;
    private GUIStyle beatTrackTitleStyle;
    private GUIStyle beatSectionTitleStyle;
    private GUIStyle beatHardwareLabelStyle;
    private GUIStyle beatHardwareSmallLabelStyle;
    private GUIStyle releaseHeaderStyle;
    private GUIStyle releaseLabelStyle;
    private GUIStyle releaseStatIconStyle;
    private GUIStyle releaseSmallStyle;
    private GUIStyle releaseCommentStyle;
    private GUIStyle releaseBadgeStyle;
    private GUIStyle releaseButtonStyle;
    private GUIStyle lyricEditorStyle;
    private GUIStyle lyricLineNumberStyle;
    private GUIStyle lyricBriefStyle;
    private GUIStyle recordCountdownStyle;
    private GUIStyle liveTranscriptStyle;
    private GUIStyle tagStyle;
    private GUIStyle tooltipStyle;
    private string frameTooltip = "";
    private const string TooltipResetMarker = "__RAPORDIE_TOOLTIP_RESET__";
    private Texture2D whiteTexture;
    private Texture2D noiseTexture;
    private Texture2D recordingDeskTexture;
    private Texture2D studioHomeRoomTexture;
    private ModularRoomController modularRoomController;
    private RoomAnimationController roomAnimationController;
    private Texture2D internetStudioTexture;
    private Texture2D viralChallengeRoomTexture;
    private readonly Texture2D[] openingComicPanels = new Texture2D[4];
    private Texture2D studioInteractableOutlineTexture;
    private Texture2D phoneHomeScreenTexture;
    private Texture2D hubLauncherIcons;
    private Texture2D contactAvatars;
    private Texture2D feyaAvatarTexture;
    private Texture2D feyaHalfBodyTexture;
    private Texture2D feyaSmokingIdleFramesTexture;
    private Texture2D contactsAppIcon;
    private Texture2D beatHardwarePlateTexture;
    private Texture2D beatTrackIconsTexture;
    private Texture2D beatDrumCutInTexture;
    private Texture2D beatMelodyCutInTexture;
    private Texture2D lyricHardwarePlateTexture;
    private Texture2D lyricPhraseRushPlateTexture;
    private Texture2D lyricPhraseRushFullPageV2Texture;
    private Texture2D lyricStudioConsoleFullPageV3Texture;
    private Texture2D lyricStudioConsoleFullPageV5Texture;
    private Texture2D lyricStudioConsoleFullPageV6Texture;
    private Texture2D lyricStudioConsoleFullPageV7Texture;
    private Texture2D lyricStudioConsoleFullPageV8Texture;
    private Texture2D lyricPhraseRushCardTexture;
    private Texture2D recordHardwarePlateTexture;
    private Texture2D mixHardwarePlateTexture;
    private Texture2D mixEngineerFramesTexture;
    private Texture2D releaseForumPlateTexture;
    private Texture2D releaseCommentAvatarsTexture;
    private Texture2D viralInfluencerAvatarTexture;
    private Texture2D viralActionIconsTexture;
    private Texture2D viralInfluencerFramesTexture;
    private readonly Texture2D[] viralInfluencerActionFramesTextures =
        new Texture2D[6];
    private readonly Texture2D[] viralPlayerActionFramesTextures =
        new Texture2D[6];
    private Texture2D oldSchoolKitRevealFramesTexture;
    private Texture2D settingsButtonIconTexture;
    private Texture2D studioCareerHudPlateTexture;
    private Texture2D dissBattleRuntimePlateTexture;
    private Texture2D dissBattleStagePlateTexture;
    private Texture2D dissBattleDefeatPlateTexture;
    private Texture2D dissCrowdFramesTexture;
    private Texture2D dissForegroundCrowdFramesTexture;
    private Texture2D dissPlayerFramesTexture;
    private Texture2D dissOpponentFramesTexture;
    private Texture2D[] dissOpponentFrameVariants;
    private Texture2D dissDefeatCeremonyFramesTexture;
    private Texture2D dissPlayerDefeatCeremonyFramesTexture;
    private Texture2D dissNoteArrowTexture;
    private Texture2D dissNoteImpactFramesTexture;
    private Texture2D dissEnemyNoteArrowTexture;
    private Texture2D dissEnemyNoteImpactFramesTexture;
    private Texture2D customMelodySamplerPlateTexture;
    private Texture2D careerCityMapTexture;
    private Texture2D careerCityLockMaskTexture;
    private Texture2D careerMapLauncherIconTexture;
    private Texture2D handCursorTexture;
    private bool guiHandCursorRequested;
    private bool guiHandCursorApplied;
    private bool guiCursorAppliedStateKnown;
    private Texture2D studioLampGlowTexture;
    private readonly Color acid = new Color(0.74f, 1f, 0.08f);
    private readonly Color warning = new Color(1f, 0.20f, 0.28f);
    private readonly Color beatIce = new Color(.40f, .88f, .94f);
    private readonly Color beatIceSoft = new Color(.24f, .58f, .67f);
    private readonly Color beatLavender = new Color(.72f, .57f, .83f);
    private readonly Color beatRose = new Color(.94f, .28f, .53f);
    private readonly Color lyricConsolePurple = new Color(.54f, .36f, .82f);
    private readonly Color lyricConsolePurpleBright = new Color(.78f, .62f, .96f);
    private readonly Color beatMetal = new Color(.070f, .080f, .145f);
    private readonly Color beatMetalLight = new Color(.125f, .125f, .220f);

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void EnsureInstance()
    {
        if (FindObjectOfType<ShowMeTheRapDemo>() != null) return;
        var go = new GameObject("Show Me The Rap Demo");
        go.AddComponent<ShowMeTheRapDemo>();
    }

    private void EnsureRoomRuntimeReady()
    {
        var roomWasReady = modularRoomController != null &&
                           modularRoomController.RuntimeDataReady;
        if (modularRoomController == null)
            modularRoomController = GetComponent<ModularRoomController>();
        if (modularRoomController == null)
            modularRoomController = gameObject.AddComponent<
                ModularRoomController>();
        modularRoomController.Initialize();
        if (modularRoomController.StaticBackground != null)
            studioHomeRoomTexture = modularRoomController.StaticBackground;
        if (modularRoomController.InternetStaticBackground != null)
            internetStudioTexture =
                modularRoomController.InternetStaticBackground;

        if (roomAnimationController == null)
            roomAnimationController = GetComponent<RoomAnimationController>();
        if (roomAnimationController == null)
            roomAnimationController = gameObject.AddComponent<
                RoomAnimationController>();
        if (!roomWasReady || !roomAnimationController.IsRunning)
            roomAnimationController.StartRoomAnimation();
    }

    private void Awake()
    {
        Application.runInBackground = true;
        Application.wantsToQuit -= HandleApplicationWantsToQuit;
        Application.wantsToQuit += HandleApplicationWantsToQuit;
        AppDomain.CurrentDomain.UnhandledException -= HandleUnhandledException;
        AppDomain.CurrentDomain.UnhandledException += HandleUnhandledException;
        // Always begin a fresh application session at the opening comic.
        // This is explicit because projects migrated from Tuanjie can retain
        // play-mode object state when domain/scene reload settings are imported.
        showingPrologue = true;
        prologuePage = 0;
        beatWorkspaceNeedsFreshStart = true;
        playerId = "";
        prologuePanelRevealAt = Time.unscaledTime;
        masterVolume = Mathf.Clamp01(
            DemoPreferences.LoadMasterVolume(.82f));
        volumeBeforeMute = masterVolume > .001f ? masterVolume : .82f;
        AudioListener.volume = masterVolume;
        // Follow the operating-system language until the player explicitly
        // chooses a language in Settings. Merely saving volume/fullscreen must
        // not turn an automatically detected language into a permanent choice.
        if (DemoPreferences.HasUiLanguageChoice())
            uiLanguageIndex = Mathf.Clamp(
                DemoPreferences.LoadUiLanguage(0), 0, uiLanguageNames.Length - 1);
        else
            uiLanguageIndex = DetectInitialUiLanguage();
        if (DemoPreferences.HasRecognitionLanguageChoice())
            gameLanguageIndex = Mathf.Clamp(
                DemoPreferences.LoadRecognitionLanguage(0),
                0, gameLanguageNames.Length - 1);
        else
            gameLanguageIndex = DetectInitialGameLanguage();
        LoadBossReactionMemory();
        LoadBeatBossReactionMemory();
        LoadReleaseBossReviewMemory();
        dreamAmbitionChoice = (DreamAmbitionChoice)Mathf.Clamp(
            DemoPreferences.LoadDreamAmbitionChoice(0), 0, 3);
        status = Loc("app.audio.local");
        firstSongTutorialComplete = DemoPreferences.LoadTutorialComplete();
        if (FindObjectOfType<AudioListener>() == null)
            gameObject.AddComponent<AudioListener>();
        beatSource = CreatePillMusicAudioSource("Music · Beat", PillAudioRole.Beat);
        vocalSource = CreatePillMusicAudioSource("Music · Vocal", PillAudioRole.Vocal);
        padSource = CreatePillMusicAudioSource("Music · Pad Preview",
            PillAudioRole.Instrument);
        melodyPadSource = CreatePillMusicAudioSource("Music · Melody Preview",
            PillAudioRole.Instrument);
        lobbyBgmSource = CreatePillMusicAudioSource("Music · Lobby",
            PillAudioRole.Music);
        EnsureStoreBeatPreviewSource();
        EnsurePixelDialogueAudio();
        dissOpponentVoiceSource = CreatePillMusicAudioSource(
            "Music · Diss Opponent Voice", PillAudioRole.Vocal);
        ConfigureOpponentElectronicVoice();
        phoneNotificationSource = gameObject.AddComponent<AudioSource>();
        releaseSfxSource = gameObject.AddComponent<AudioSource>();
        releaseCommentSfxSource = gameObject.AddComponent<AudioSource>();
        dissSettlementSfxSource = gameObject.AddComponent<AudioSource>();
        dissArrowSfxSource = gameObject.AddComponent<AudioSource>();
        lyricPhraseSfxSource = gameObject.AddComponent<AudioSource>();
        beatSource.loop = true;
        beatSource.volume = 0.55f;
        vocalSource.volume = 1f;
        padSource.volume = .82f;
        melodyPadSource.playOnAwake = false;
        melodyPadSource.loop = false;
        melodyPadSource.volume = .92f;
        melodyPadSource.spatialBlend = 0f;
        melodyPadSource.priority = 0;
        melodyPadSource.ignoreListenerPause = true;
        dissOpponentVoiceSource.playOnAwake = false;
        dissOpponentVoiceSource.loop = false;
        dissOpponentVoiceSource.spatialBlend = 0f;
        dissOpponentVoiceSource.volume = .96f;
        dissOpponentVoiceSource.pitch = 1f;
        phoneNotificationSource.playOnAwake = false;
        phoneNotificationSource.volume = .48f;
        phoneNotificationClip = BuildPhoneNotificationClip();
        dialogueChoiceConfirmClip = Resources.Load<AudioClip>(
            "Audio/UI/DialogueChoiceConfirm");
        producerFeatBeatClip = Resources.Load<AudioClip>(
            "Audio/Feat/BasementChromeFeat60");
        releaseSfxSource.playOnAwake = false;
        releaseSfxSource.volume = .72f;
        releaseSfxSource.spatialBlend = 0f;
        releaseSfxSource.priority = 0;
        releaseSfxSource.ignoreListenerPause = true;
        releaseCommentSfxSource.playOnAwake = false;
        releaseCommentSfxSource.volume = .92f;
        releaseCommentSfxSource.spatialBlend = 0f;
        releaseCommentSfxSource.priority = 0;
        releaseCommentSfxSource.ignoreListenerPause = true;
        dissSettlementSfxSource.playOnAwake = false;
        dissSettlementSfxSource.volume = .96f;
        dissSettlementSfxSource.spatialBlend = 0f;
        dissSettlementSfxSource.priority = 0;
        dissSettlementSfxSource.ignoreListenerPause = true;
        dissArrowSfxSource.playOnAwake = false;
        dissArrowSfxSource.volume = .92f;
        dissArrowSfxSource.spatialBlend = 0f;
        dissArrowSfxSource.priority = 0;
        dissArrowSfxSource.ignoreListenerPause = true;
        ConfigureLyricPhraseSfxSource();
        releaseTickClip = BuildReleaseSfxClip(0);
        releaseRevealClip = BuildReleaseSfxClip(1);
        releaseRewardClip = BuildReleaseSfxClip(2);
        releaseCommentClip = BuildReleaseSfxClip(3);
        releaseCommentPopClip = BuildReleaseCommentPopClip();
        releaseChartTickClip = BuildReleaseChartSfxClip(0);
        releaseChartLockClip = BuildReleaseChartSfxClip(1);
        releaseGoalClearClip = BuildReleaseChartSfxClip(2);
        dissDamageCalculateClip = BuildDissDamageCalculationClip(false);
        dissDamageConfirmClip = BuildDissDamageCalculationClip(true);
        dissArrowLaunchClip = BuildDissArrowSfxClip(0);
        dissArrowImpactClip = BuildDissArrowSfxClip(1);
        dissArrowFinalImpactClip = BuildDissArrowSfxClip(2);
        lyricPhraseSelectClip = BuildLyricPhraseSelectClip();
        lyricLineConfirmClip = BuildLyricLineConfirmClip();
        lyricFirstLineLockClip = BuildLyricFirstLineLockClip();
        lyricRhymeHitClip = BuildLyricRhymeHitClip();
        lyricRhymeBonusClip = BuildLyricRhymeBonusClip();
        lobbyBgmSource.clip = Resources.Load<AudioClip>(
            "Audio/Ambience/ArtInstallation");
        // Skip the drum intro on every loop by restarting from the melody
        // instead of relying on Unity's native loop (which returns to 0).
        lobbyBgmSource.loop = false;
        lobbyBgmSource.playOnAwake = false;
        lobbyBgmSource.volume = 0f;
        beatClips = new AudioClip[beatNames.Length];
        LoadBundledVisualResources();
        prologuePanelRevealAt = Time.unscaledTime;
        handCursorTexture = BuildPixelHandCursor();
        studioLampGlowTexture = BuildStudioLampGlowTexture();
        EnsureRoomRuntimeReady();
        LoadRealDrumKit();
        LoadOldSchoolDrumKitSounds();
        LoadCustomMelodySamples();
        BuildPadPreviewClips();
        ApplyStarterPattern();
        for (var step = 0; step < melodyPitches.Length; step++)
            melodyPitches[step] = -1;
        SyncMelodyRollFromPattern();
        lyrics = SuggestedLyrics();
        SelectBeat(0, false);
        careerSaveAvailable = TryLoadCareerProgress();
        var startFreshCareer = startFreshCareerAfterReload;
        startFreshCareerAfterReload = false;
        titleScreenOpen = !startFreshCareer;
        titleScreenStartedAt = Time.unscaledTime;
        titleMenuSelection = careerSaveAvailable ? 0 : 1;
        if (titleScreenOpen)
            StartTitleScreenMusicImmediately();
        localAiState = localAiEnabled
            ? LocalAiState.Starting : LocalAiState.Disabled;
        StartBundledOllamaServer();
        StartCoroutine(WarmupLocalAi());
    }

    private void OnDestroy()
    {
        DisposeBpmRhythmPrototype();
        DisposeRecordStoreHallucinationResources();
        recordStorePressingPanel?.Dispose();
        StopLivehousePerformance();
        StopSfxSamplerPreview();
        StopStitchPreview();
        StopAlchemySourcePreview();
        ReleaseChordModePadPreviewClip();
        ReleaseChordModePreviewClip();
        if (!suppressCareerSaveForTitleReload &&
            !CareerSaveSuppressedForHotReload())
            SaveCareerProgress();
        StopCustomMelodyCapture(true);
        ShutdownAiRuntime("OnDestroy");
        StopOpponentDissVoice();
        DisposeTitleScreenMotionResources();
        DisposeInternetStudioMotionResources();
        Cursor.SetCursor(null, Vector2.zero, CursorMode.Auto);
        Cursor.visible = true;
        if (handCursorTexture != null)
            Destroy(handCursorTexture);
        if (dialogueBlipClip != null)
            Destroy(dialogueBlipClip);
        if (freestyleTypingBlipClip != null)
            Destroy(freestyleTypingBlipClip);
        if (phoneNotificationClip != null)
            Destroy(phoneNotificationClip);
        // dialogueChoiceConfirmClip is a Resources asset owned by Unity; do
        // not Destroy it with the runtime-generated clips below.
        if (releaseTickClip != null) Destroy(releaseTickClip);
        if (releaseRevealClip != null) Destroy(releaseRevealClip);
        if (releaseRewardClip != null) Destroy(releaseRewardClip);
        if (mixAlchemyStartSfxClip != null) Destroy(mixAlchemyStartSfxClip);
        if (mixAlchemyCompleteSfxClip != null) Destroy(mixAlchemyCompleteSfxClip);
        if (mixDesktopSlotDropClip != null) Destroy(mixDesktopSlotDropClip);
        if (mixDesktopTrashDropClip != null) Destroy(mixDesktopTrashDropClip);
        for (var slot = 0; slot < storeMixerBeatClips.Length; slot++)
            if (storeMixerBeatClipOwned[slot] &&
                storeMixerBeatClips[slot] != null)
                Destroy(storeMixerBeatClips[slot]);
        if (releaseCommentClip != null) Destroy(releaseCommentClip);
        if (releaseCommentPopClip != null) Destroy(releaseCommentPopClip);
        if (releaseChartTickClip != null) Destroy(releaseChartTickClip);
        if (releaseChartLockClip != null) Destroy(releaseChartLockClip);
        if (releaseGoalClearClip != null) Destroy(releaseGoalClearClip);
        if (dissDamageCalculateClip != null) Destroy(dissDamageCalculateClip);
        if (dissDamageConfirmClip != null) Destroy(dissDamageConfirmClip);
        if (dissArrowLaunchClip != null) Destroy(dissArrowLaunchClip);
        if (dissArrowImpactClip != null) Destroy(dissArrowImpactClip);
        if (dissArrowFinalImpactClip != null) Destroy(dissArrowFinalImpactClip);
        if (lyricPhraseSelectClip != null) Destroy(lyricPhraseSelectClip);
        if (lyricLineConfirmClip != null) Destroy(lyricLineConfirmClip);
        if (lyricFirstLineLockClip != null) Destroy(lyricFirstLineLockClip);
        if (lyricRhymeHitClip != null) Destroy(lyricRhymeHitClip);
        if (lyricRhymeBonusClip != null) Destroy(lyricRhymeBonusClip);
        DisposeMelodyPadPreviewClips();
        foreach (var clip in internetPianoKeyClips)
            if (clip != null) Destroy(clip);
        for (var task = 0; task < completedTaskBeatClips.Length; task++)
        {
            if (completedTaskBeatClips[task] != null)
                Destroy(completedTaskBeatClips[task]);
            if (completedTaskVocalClips[task] != null)
                Destroy(completedTaskVocalClips[task]);
        }
        if (dissEnemyNoteArrowTexture != null)
            Destroy(dissEnemyNoteArrowTexture);
        if (dissEnemyNoteImpactFramesTexture != null)
            Destroy(dissEnemyNoteImpactFramesTexture);
        if (studioLampGlowTexture != null)
            Destroy(studioLampGlowTexture);
        if (livehouseSongPickerVinylTexture != null)
            Destroy(livehouseSongPickerVinylTexture);
        if (livehouseNowStickerTexture != null)
            Destroy(livehouseNowStickerTexture);
        if (livehousePerformButtonTextureOwned &&
            livehousePerformButtonTexture != null)
            Destroy(livehousePerformButtonTexture);
        if (recordStoreShelfFootPadTexture != null)
            Destroy(recordStoreShelfFootPadTexture);
        if (recordStoreShelfContactShadowTexture != null)
            Destroy(recordStoreShelfContactShadowTexture);
        DisposeStudioEnvironmentResources();
        if (careerCityLockMaskTexture != null)
            Destroy(careerCityLockMaskTexture);
        if (producerFeatArchiveBeatClip != null)
            Destroy(producerFeatArchiveBeatClip);
        if (producerFeatArchiveVocalClip != null)
            Destroy(producerFeatArchiveVocalClip);
        DisposeViralSongCardTextures();
        DisposeViralFeedbackAudio();
        DisposeAlbumCovers();
        DisposeFirstPersonSmokingPrototype();
        StopMicrophoneInput();
    }

    private void Update()
    {
        // Display switching must remain available before every modal/page
        // early-return so players never have to quit just to reach the desktop.
        if (HandleDisplayModeShortcut()) return;
        if (bpmRhythmPrototypeOpen)
        {
            UpdateBpmRhythmPrototype();
            return;
        }
        UpdateWindowGlassShardFx();
        // Finished masters are copied out of Unity's AudioClip incrementally,
        // including while the naming modal is open, so long songs never block
        // the frame that reveals that modal.
        UpdateMixAlchemyResultWriteCapture();
        UpdatePillAudioFxLifecycle();
        UpdateRecordStoreHallucinationLifecycle();
        UpdateFeyaStudioVisitEntryBoundary();
        if (roomAnimationController != null)
        {
            // Both studio hubs share the cat's four-frame idle clock. The
            // first-room lamp overlay is still drawn only by its own room
            // branch, so keeping this clock alive cannot leak that lighting
            // into the internet studio.
            var activeStudioTextureReady = internetStudioActive
                ? internetStudioTexture != null
                : studioHomeRoomTexture != null;
            roomAnimationController.SetRoomVisible(
                !showingPrologue && stage == Stage.Brief &&
                !livehouseActive && !recordStoreOpen &&
                activeStudioTextureReady);
        }
        // New Game is requested from an IMGUI event. Defer scene loading until
        // Update so the current GUI pass can finish before its objects vanish.
        if (freshCareerReloadPending)
        {
            ReloadFreshCareerSceneIfPending();
            return;
        }
        UpdateEconomyGameClock();
        if (UpdateFirstPersonSmokingExperience()) return;
        UpdateAlteredStateLifecycle();
        UpdateRecordStoreWeeklySettlement();
#if UNITY_EDITOR
        // Livehouse is hidden from the normal launcher while it is under
        // development. F10 opens the same song picker without shipping a
        // player-facing shortcut in builds.
        if (Input.GetKeyDown(KeyCode.F10) && !showingPrologue &&
            !livehouseActive)
        {
            OpenLivehouseEditorDebug();
            return;
        }
        // Let F9 jump straight into the influencer live challenge from the
        // title screen as well as from the studio during Play Mode debugging.
        if (Input.GetKeyDown(KeyCode.F9) && !showingPrologue)
        {
            titleScreenOpen = false;
            EnsureInternetChallengeDebugAccess();
            EnableViralChallengeEditorDebugSong();
            OpenViralChallenge();
            return;
        }
#endif
        if (titleScreenOpen)
        {
            UpdateTitleScreenMotion();
            UpdateLobbyBgm();
            UpdateTitleScreenInput();
            return;
        }
        if (livehouseSongPickerOpen)
        {
            if (Input.GetKeyDown(KeyCode.Escape))
                livehouseSongPickerOpen = false;
            return;
        }
        if (livehouseActive)
        {
            UpdateLivehousePerformance();
            if (Input.GetKeyDown(KeyCode.Escape))
                ExitLivehouse();
            return;
        }
        if (recordStoreOpen)
        {
            UpdateRecordStoreSigningPenLoop();
            UpdateRecordStoreMarketingAudio();
            UpdateRecordStoreCustomers();
            if (Input.GetKeyDown(KeyCode.Escape))
            {
                if (recordStorePressingPanel != null &&
                    recordStorePressingPanel.IsOpen)
                    recordStorePressingPanel.Close();
                else if (recordStorePage != RecordStorePageFloor)
                    BackFromRecordStorePage();
                else
                    CloseRecordStore();
            }
            return;
        }
        if (rapArchiveOpen)
        {
            if (Input.GetKeyDown(KeyCode.Escape)) CloseRapArchive();
            return;
        }
        if (TryBeginFirstReleaseKitEvent())
            return;
#if UNITY_EDITOR
        EnsureInternetChallengeDebugAccess();
#endif
        if (CustomMelodySampleNamingOpen())
        {
            // Escape mirrors the visible Cancel action and returns to the
            // sampler while keeping the recording that was already captured.
            if (Input.GetKeyDown(KeyCode.Escape))
                CancelCustomMelodySampleNaming();
            return;
        }
        if (MusicFileNamingOpen())
        {
            // Escape mirrors the visible Cancel action and returns to the
            // page beneath the naming dialog.
            if (Input.GetKeyDown(KeyCode.Escape))
                CancelMusicFileNaming();
            return;
        }
        if (MusicLibraryCapacityOpen())
        {
            // Capacity management is mandatory: Escape cannot discard the
            // newly saved file or bypass choosing an older file to delete.
            return;
        }
        if (MixDesktopDeleteConfirmationOpen())
        {
            // The dialog handles Escape as cancel; suspend navigation/shortcuts.
            return;
        }
        if (viralChallengeOpen)
        {
            UpdateLobbyBgm();
            UpdateViralChallenge();
            UpdateCareerAutosave();
            if (Input.GetKeyDown(KeyCode.Escape))
                ExitViralChallenge();
            return;
        }
#if UNITY_EDITOR
        // Keep the explicit editor-only freestyle shortcut on Shift+F8.
        if (Input.GetKey(KeyCode.LeftShift) &&
            Input.GetKeyDown(KeyCode.F8) && !showingPrologue &&
            stage != Stage.Freestyle &&
            FreestyleStoryPrerequisitesComplete())
        {
            StartFreestyleInvite();
            return;
        }
#endif
        UpdateFreestyle();
        UpdateFirstReleaseKitDialogueVoice();
        if (stage == Stage.Release && !releaseUploadPending &&
            !firstReleaseKitEventActive && !releaseResultAcknowledged &&
            !settingsOpen && (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.Space)))
            OpenReleaseDesktopThread();
        if (stage == Stage.Release && Input.GetKeyDown(KeyCode.F5) &&
            !firstReleaseKitEventActive &&
            ReleaseSequenceComplete() &&
            (!tutorialRunActive ||
             tutorialReleaseCommentsAcknowledged && !aiGenerating))
        {
            ContinueAfterReleaseResult(false);
            return;
        }
        if (Input.GetKeyDown(KeyCode.Escape))
        {
            if (ShouldShowHeartbreakVoiceFxMixerGuide())
                AcknowledgeHeartbreakVoiceFxMixerGuide();
            else if (ShouldShowProducerFeatSfxGuide())
                AcknowledgeProducerFeatSfxGuide();
            else if (ShouldShowHeartbreakVoiceFxGuide())
                AcknowledgeHeartbreakVoiceFxGuide();
            else if (ShouldShowDreamStyleGuide())
                AcknowledgeDreamStyleGuide();
            else if (firstStudioBossGreetingActive)
                CompleteFirstStudioBossGreeting();
            else if (recordStoreOwnerEventActive)
                return;
            else if (ShouldShowBeatKeyboardGuide())
                AcknowledgeBeatKeyboardGuide();
            else if (customMelodyRecorderOpen)
                CloseCustomMelodyRecorder();
            else if (settingsOpen)
                CloseSettings();
            else if (cityMapOpen)
                cityMapOpen = false;
            else if (tutorialRunActive)
                return;
            else if (dissBattleOpen)
                CloseDissBattle();
            else if (stage == Stage.Freestyle)
                ExitFreestyleToStudio();
            else if (chapterOneFlowDirectEntry &&
                     (stage == Stage.Beat || stage == Stage.Lyrics ||
                      stage == Stage.Record || stage == Stage.Mix ||
                      stage == Stage.Release))
                NavigateBack();
            else if (stage == Stage.Release)
            {
                if (releaseUploadPending)
                    NavigateBack();
                else if (firstReleaseKitEventActive)
                {
                    // The authored first-task verdict, especially the single
                    // player reply, advances only through its visible card.
                    // Once the sampler discovery begins, Escape keeps its
                    // existing accessibility shortcut.
                    if (firstReleaseVerdictComplete)
                        AdvanceFirstReleaseKitEvent();
                }
                else if (!releaseResultAcknowledged)
                    ContinueAfterReleaseResult(true);
                else if (ReleaseSequenceComplete())
                    ContinueAfterReleaseResult(true);
                else AdvanceReleasePresentation();
            }
            else
                NavigateBack();
        }
        if (isRecording &&
            Time.time - recordStartedAt >= MaximumRecordingSeconds)
            StopRecording();
        if (customMelodyRecording &&
            Time.unscaledTime - customMelodyRecordingStartedAt >=
            CustomMelodySampleMaxSeconds)
            FinishCustomMelodyRecording();
        if (trackMixDirty && !Input.GetMouseButton(0) && stage == Stage.Beat)
        {
            trackMixDirty = false;
            RebuildBeat();
            status = SettingsText("轨道音量已更新 · 当前混音已重新生成",
                "TRACK VOLUME UPDATED · MIX REBUILT");
        }
        UpdatePhoneNotificationSound();
        UpdateReleaseSequence();
        UpdateArchivedTaskPlayback();
        UpdateLobbyBgm();
        UpdateStudioMusicMeters();
        UpdateInternetStudioMotion();
        UpdateMicrophoneAmbientBaseline();
        UpdateBeatPad();
        UpdateBeatGame();
        UpdateCareerAutosave();
    }

    private void OnApplicationPause(bool paused)
    {
        economyClockApplicationPaused = paused;
        if (!paused) economyClockSkipNextDelta = true;
        if (paused) SaveCareerProgress();
    }

    private void OnApplicationQuit()
    {
        SaveCareerProgress();
        ShutdownAiRuntime("OnApplicationQuit");
    }

    private void UpdateEconomyGameClock()
    {
        if (economyClockSkipNextDelta)
        {
            economyClockSkipNextDelta = false;
            return;
        }
        var gameIsRunning = !economyClockApplicationPaused &&
                            !titleScreenOpen && !showingPrologue &&
                            !settingsOpen;
        economyGameClock.Advance(Time.unscaledDeltaTime,
            secondsPerGameDay, gameIsRunning);
    }








    private void StopLobbyBgm()
    {
        if (lobbyBgmSource == null) return;
        lobbyBgmSource.Stop();
        lobbyBgmSource.volume = 0f;
    }

    private void UpdateLobbyBgm()
    {
        if (!storeOpen && storeBeatPreviewSource != null &&
            storeBeatPreviewSource.isPlaying)
            StopStoreMixerBeatPreview();
        // The challenge owns its music, including setup and results. It uses
        // a separate Update path, so never leave studio ambience fading here
        // or let the underlying Lyrics page stop the selected song.
        if (viralChallengeOpen || sfxSamplerDesktopOpen)
        {
            StopLobbyBgm();
            return;
        }
        if (lobbyBgmSource == null || lobbyBgmSource.clip == null) return;
        var ordinaryLyricsPage = stage == Stage.Lyrics &&
                                 !specialDissActive && !dissBattleOpen &&
                                 !producerCollabActive;
        // Lyrics is still part of the studio writing session. Keep the quiet
        // lobby ambience here and reserve the player's newly made beat for
        // recording/playback. Diss writing is the exception because it has an
        // assigned battle beat.
        if (ordinaryLyricsPage && beatSource != null && beatSource.isPlaying)
        {
            beatSource.Stop();
            beatSource.time = 0f;
        }
        // The studio track establishes the room from the first frame, so it
        // also runs underneath the opening comic instead of waiting for the
        // player to finish the prologue.
        var shouldPlay = !dissBattleOpen && archivedTaskPlaybackTask < 0 &&
                         !viralChallengeOpen && !sfxSamplerDesktopOpen &&
                         (titleScreenOpen || showingPrologue ||
                          stage == Stage.Brief ||
                          ordinaryLyricsPage);
        if (shouldPlay && !lobbyBgmSource.isPlaying)
        {
            // Skip the drum intro (about 8s) and start from the melody.
            lobbyBgmSource.time = 8f;
            lobbyBgmSource.Play();
        }

        var storePreviewActive = storeOpen && storeBeatPreviewSource != null &&
                                 storeBeatPreviewSource.isPlaying;
        var targetVolume = shouldPlay
            ? storePreviewActive
                ? .018f
                : (phoneNotificationSoundActive ? .020f : .14f)
            : 0f;
        var fadeSpeed = phoneNotificationSoundActive ? .85f : .25f;
        lobbyBgmSource.volume = Mathf.MoveTowards(
            lobbyBgmSource.volume, targetVolume, Time.unscaledDeltaTime * fadeSpeed);
        if (!shouldPlay && lobbyBgmSource.isPlaying && lobbyBgmSource.volume <= .001f)
            lobbyBgmSource.Stop();
    }

    private void UpdatePhoneNotificationSound()
    {
        if (showingPrologue)
        {
            var ringing = prologuePage == 1;
            phoneNotificationSoundActive = ringing;
            if (!ringing)
            {
                if (phoneNotificationSource != null && phoneNotificationSource.isPlaying)
                    phoneNotificationSource.Stop();
            }
            else if (Time.unscaledTime >= nextPhoneNotificationPulseAt &&
                     phoneNotificationSource != null && phoneNotificationClip != null)
            {
                phoneNotificationSource.pitch = phoneNotificationPulseIndex % 2 == 0 ? 1f : .94f;
                phoneNotificationSource.PlayOneShot(phoneNotificationClip, .90f);
                phoneNotificationPulseIndex++;
                nextPhoneNotificationPulseAt = Time.unscaledTime + .68f;
            }

            phoneNotificationWasPending = false;
            return;
        }

        var pending = taskUnread && !phoneOpen && !showingPrologue &&
                      !firstStudioBossGreetingActive &&
                      !recordStoreOwnerEventActive &&
                      !dissBattleOpen && !viralChallengeOpen && stage == Stage.Brief;
        if (pending && !phoneNotificationWasPending)
        {
            phoneNotificationSoundActive = true;
            phoneNotificationSoundUntil = Time.unscaledTime + 2.45f;
            nextPhoneNotificationPulseAt = Time.unscaledTime;
            phoneNotificationPulseIndex = 0;
            if (!phoneMessagePopupActive)
            {
                var popupContact = PendingPhoneMessageContact();
                if (popupContact >= 0)
                    ShowPhoneMessagePopup(popupContact);
            }
        }

        if (!pending)
        {
            phoneNotificationSoundActive = false;
            if (phoneNotificationSource != null && phoneNotificationSource.isPlaying)
                phoneNotificationSource.Stop();
        }
        else if (phoneNotificationSoundActive)
        {
            if (Time.unscaledTime >= phoneNotificationSoundUntil)
            {
                phoneNotificationSoundActive = false;
            }
            else if (Time.unscaledTime >= nextPhoneNotificationPulseAt &&
                     phoneNotificationSource != null && phoneNotificationClip != null)
            {
                phoneNotificationSource.pitch = phoneNotificationPulseIndex % 2 == 0 ? 1f : .94f;
                phoneNotificationSource.PlayOneShot(phoneNotificationClip, .90f);
                phoneNotificationPulseIndex++;
                nextPhoneNotificationPulseAt += .68f;
            }
        }

        phoneNotificationWasPending = pending;
    }

    private int PendingPhoneMessageContact()
    {
        if (livehouseInviteUnread) return LivehouseContactIndex;
        if (PillSellerHasUnread()) return PillSellerContactIndex;
        // The opening contract's verdict is now a boss DM. Keep it ahead of
        // later chapter-one contacts so the reward must be resolved first.
        if (firstReleasePhoneReviewUnread && FirstReleasePhoneReviewExists())
            return 0;
        if (dreamReviewUnread && DreamReviewExists()) return 0;
        // Chapter-two Emo Rap continues the first-chapter listener's thread.
        if (emoBoyRequest.unread) return ListenerContactIndex;
        // Preserve unread NOVA threads from saves where that authored content
        // was already unlocked; new Emo Rap deliveries no longer unlock it.
        if (novaRadioStory.unread) return RadioContactIndex;
        if (InternetChallengeContactHasUnread())
            return InternetChallengeContactIndex;
        // The commissioner reacts to Street Story before the next anonymous
        // story beat arrives. Both messages remain unread if the player opens
        // the phone manually in the opposite order.
        if (djMikeContactNew && DjMikeBeatReviewExists())
            return 1;
        // Let the first-chapter commissioner react to HEARTBREAK before the
        // anonymous post-release story beat takes over the phone.
        if (listenerContactNew && HeartbreakReviewExists())
            return ListenerContactIndex;
        // The post-Street Story message must be read before the boss starts
        // the DREAM conversation. It is a character beat, not a new job.
        if (anonymousContactUnread)
            return UnknownContactIndex;
        // DJ Mike's reveal takes priority because it is both a new contact and
        // a new job. Normal unread jobs are routed to their existing publisher;
        // this includes the boss's Still Alive message on the first studio visit.
        if (djMikeContactNew)
            return 1;
        if (listenerContactNew && completedTasks[2] && dissStoryComplete)
            return ListenerContactIndex;
        if (dissContactNew && completedTasks[2])
            return DissContactIndex;
        if (careerEventPending &&
            careerEventIndex == ProducerInviteEventIndex)
            return ProducerContactIndex;
        if (careerEventPending || specialDissActive || briefPublishers == null ||
            briefPublishers.Length == 0)
            return -1;

        var task = Mathf.Clamp(briefIndex, 0, briefPublishers.Length - 1);
        if (IsRetiredCareerBrief(task)) return -1;
        var publisher = briefPublishers[task];
        return IsPhoneContactUnlocked(publisher) ? publisher : -1;
    }

    private bool AnyPhoneMessageUnread()
    {
        return livehouseInviteUnread || PillSellerHasUnread() ||
               emoBoyRequest.unread || novaRadioStory.unread ||
               InternetChallengeContactHasUnread() ||
               firstReleasePhoneReviewUnread || dreamReviewUnread ||
               anonymousContactUnread ||
               djMikeContactNew || listenerContactNew ||
               dissContactNew || producerContactUnread || freestyleContactUnread;
    }

    private void UpdateStudioMusicMeters()
    {
        var playing = lobbyBgmSource != null && lobbyBgmSource.isPlaying &&
                      lobbyBgmSource.volume > .001f;
        if (playing)
        {
            lobbyBgmSource.GetSpectrumData(studioMeterSpectrum, 0, FFTWindow.BlackmanHarris);
            lobbyBgmSource.GetOutputData(studioWaveformSamples, 0);
        }

        for (var band = 0; band < studioMeterLevels.Length; band++)
        {
            var strongest = 0f;
            if (playing)
            {
                for (var bin = studioMeterBandStarts[band];
                     bin < studioMeterBandEnds[band]; bin++)
                    strongest = Mathf.Max(strongest, studioMeterSpectrum[bin]);
            }

            var target = playing
                ? Mathf.Clamp01(Mathf.Pow(strongest * studioMeterBandGains[band], .52f))
                : 0f;
            var speed = target > studioMeterLevels[band] ? 9.5f : 2.4f;
            studioMeterLevels[band] = Mathf.MoveTowards(
                studioMeterLevels[band], target, Time.unscaledDeltaTime * speed);

            if (studioMeterLevels[band] >= studioMeterPeaks[band])
            {
                studioMeterPeaks[band] = studioMeterLevels[band];
                studioMeterPeakHoldUntil[band] = Time.unscaledTime + .16f;
            }
            else if (Time.unscaledTime > studioMeterPeakHoldUntil[band])
            {
                studioMeterPeaks[band] = Mathf.MoveTowards(
                    studioMeterPeaks[band], studioMeterLevels[band],
                    Time.unscaledDeltaTime * 1.15f);
            }
        }
    }

    private void OnGUI()
    {
        BeginGuiCursorPass();
        try
        {
        // Tooltips registered explicitly during this IMGUI pass must never
        // survive after the pointer leaves their current hit area.
        frameTooltip = "";
        EnsureRoomRuntimeReady();
        EnsureBundledVisualResources();
        InitStyles();
        UpdatePillVisualFxLifecycle();
        if (bpmRhythmPrototypeOpen)
        {
            DrawBpmRhythmPrototype();
            return;
        }
        if (pillBlackoutActive)
        {
            DrawGlobalPillVisualFx(Screen.width, Screen.height);
            DrawPillBlackout(Screen.width, Screen.height);
            return;
        }
        if (titleScreenOpen)
        {
            DrawTitleScreenRoot();
            DrawGlobalPillVisualFx(Screen.width, Screen.height);
            return;
        }
#if UNITY_EDITOR
        ReopenReturningClientDebugConversationIfReady();
#endif
        var studioHub = !showingPrologue && stage == Stage.Brief &&
                        !livehouseActive && !recordStoreOpen &&
                        !livehouseFirstExitDialoguePending;
        if (studioHub && recordStoreOwnerEventPending && !phoneOpen &&
            !recordStoreOwnerEventActive && !feyaStudioVisitDialogueActive)
            TryBeginRecordStoreOwnerIntroduction();
        if (studioHub && track05InvitePending && !phoneOpen &&
            !recordStoreOwnerEventActive && !feyaStudioVisitDialogueActive)
            ActivateTrack05Invite();
        if (studioHub && feyaArrivalPending && !phoneOpen &&
            !feyaArrivalActive && !recordStoreOwnerEventActive &&
            !feyaStudioVisitDialogueActive)
            BeginFeyaArrival();
        if (studioHub && internetEpiloguePending && !phoneOpen &&
            !feyaArrivalActive && !internetEpilogueActive &&
            !recordStoreOwnerEventActive && !feyaStudioVisitDialogueActive)
            BeginInternetEpilogue();
        if (studioHub && internetStudioActive && !internetStudioIntroSeen &&
            !internetStudioIntroActive && !internetEpilogueActive &&
            !feyaArrivalActive && !recordStoreOwnerEventActive &&
            !feyaStudioVisitDialogueActive)
            BeginInternetStudioIntro();
        var freestylePage = !showingPrologue && stage == Stage.Freestyle;
        var productionFlowPage = !showingPrologue &&
                                 (stage == Stage.Beat || stage == Stage.Lyrics ||
                                  stage == Stage.Record || stage == Stage.Mix ||
                                  stage == Stage.Release);
        // Production hardware ends at y=708. It previously used the studio's
        // 760-high canvas, leaving a detached 52 px footer below the machine.
        var canvasHeight = productionFlowPage || freestylePage ? 708f : 760f;
        var scale = Mathf.Min(Screen.width / 1180f, Screen.height / canvasHeight);
        var oldMatrix = GUI.matrix;
        GUI.matrix = Matrix4x4.TRS(
            new Vector3((Screen.width - 1180f * scale) * 0.5f,
                (Screen.height - canvasHeight * scale) * 0.5f, 0),
            Quaternion.identity,
            new Vector3(scale, scale, 1));

        // Force standalone IMGUI to begin every pass without the tooltip from
        // the previous hovered control. Any real control drawn below replaces
        // this marker during the same pass.
        GUI.Label(new Rect(-2048f, -2048f, 5276f, 4856f),
            new GUIContent("", TooltipResetMarker), GUIStyle.none);

        if (firstPersonSmokingActive)
        {
            DrawFirstPersonSmokingExperience(1180f, canvasHeight);
            GUI.matrix = oldMatrix;
            return;
        }

        if (livehouseFirstExitDialoguePending)
        {
            DrawLivehouseFirstExitDialogue();
            GUI.matrix = oldMatrix;
            return;
        }

        if (viralChallengeOpen)
        {
            DrawViralChallenge();
            DrawGlobalPillVisualFx(1180f, canvasHeight);
            GUI.matrix = oldMatrix;
            return;
        }

        if (livehouseActive)
        {
            DrawLivehouseView();
            DrawGlobalPillVisualFx(1180f, canvasHeight);
            GUI.matrix = oldMatrix;
            return;
        }

        if (livehouseSongPickerOpen)
        {
            DrawBackground();
            DrawLivehouseSongPicker();
            DrawGlobalPillVisualFx(1180f, canvasHeight);
            GUI.matrix = oldMatrix;
            return;
        }

        if (recordStoreOpen)
        {
            DrawRecordStoreView();
            DrawGlobalPillVisualFx(1180f, canvasHeight);
            GUI.matrix = oldMatrix;
            return;
        }

        if (rapArchiveOpen)
        {
            DrawRapArchive();
            DrawGlobalPillVisualFx(1180f, canvasHeight);
            GUI.matrix = oldMatrix;
            return;
        }

        // The feedback card is a true modal: skip the interactive scene so
        // clicks cannot leak through to the studio or phone behind it.
        if (surveyFeedbackPromptOpen)
        {
            DrawBackground();
            DrawSurveyFeedbackPrompt();
            DrawGlobalPillVisualFx(1180f, canvasHeight);
            GUI.matrix = oldMatrix;
            return;
        }

        if (HandleTaskEquipmentGuideInput(Event.current) ||
            HandleDreamStyleGuideInput(Event.current) ||
            HandleBeatKeyboardGuideInput(Event.current) ||
            HandleFirstSongProductionGuideInput(Event.current) ||
            HandleStudioProductionFlowInput(Event.current))
        {
            DrawGlobalPillVisualFx(1180f, canvasHeight);
            GUI.matrix = oldMatrix;
            return;
        }
        if (!MixDesktopDeleteConfirmationOpen() &&
            !CustomMelodySampleNamingOpen() && !sfxSamplerDesktopOpen)
            HandleSettingsPointerInput();
        DrawBackground();
        if (CustomMelodySampleNamingOpen())
        {
            DrawCustomMelodyRecorder();
            DrawCustomMelodySampleNamingModal();
            DrawGlobalPillVisualFx(1180f, canvasHeight);
            GUI.matrix = oldMatrix;
            return;
        }
        if (MusicFileNamingOpen())
        {
            DrawMusicFileNamingModal();
            DrawGlobalPillVisualFx(1180f, canvasHeight);
            GUI.matrix = oldMatrix;
            return;
        }
        if (MusicLibraryCapacityOpen())
        {
            DrawMusicLibraryCapacityModal();
            DrawGlobalPillVisualFx(1180f, canvasHeight);
            GUI.matrix = oldMatrix;
            return;
        }
        if (MixDesktopDeleteConfirmationOpen())
        {
            DrawMixDesktop();
            DrawGlobalPillVisualFx(1180f, canvasHeight);
            GUI.matrix = oldMatrix;
            return;
        }
        if (sfxSamplerDesktopOpen)
        {
            DrawSfxSamplerDesktop();
            DrawGlobalPillVisualFx(1180f, canvasHeight);
            GUI.matrix = oldMatrix;
            return;
        }
        if (studioHub && !dissBattleOpen && !internetStudioActive &&
            studioHomeRoomTexture == null)
            DrawStudioLampFlicker();
        if (studioHub && !dissBattleOpen && !internetStudioActive &&
            studioHomeRoomTexture == null)
            DrawStudioMusicMeters();
        if (studioHub && !dissBattleOpen && !internetStudioActive &&
            studioHomeRoomTexture == null)
            DrawStudioDust();
        var hardwarePage = !showingPrologue &&
                           (stage == Stage.Beat || stage == Stage.Lyrics ||
                            stage == Stage.Record || stage == Stage.Mix ||
                            stage == Stage.Release ||
                            stage == Stage.Freestyle ||
                            tutorialRunActive);
        if (!studioHub && !hardwarePage && !showingPrologue)
        {
            DrawHeader();
            if (!showingPrologue)
            {
                var backButtonEnabled = GUI.enabled;
                GUI.enabled = backButtonEnabled && !tutorialRunActive;
                DrawBackButton();
                GUI.enabled = backButtonEnabled;
            }
        }
        if (studioHub)
        {
            if (!dissBattleOpen)
            {
                if (firstStudioBossGreetingActive)
                    DrawFirstStudioBossGreeting();
                else if (recordStoreOwnerEventActive)
                    DrawRecordStoreOwnerIntroduction();
                else if (internetEpilogueActive)
                {
                    if (internetStudioActive)
                        DrawInternetStudioHubInteractables();
                    else
                        DrawStudioHubInteractables();
                    DrawInternetEpilogueEvent();
                }
                else if (feyaArrivalActive)
                {
                    // IMGUI furniture only exists for the frame in which its
                    // draw path runs. Keep the room visible under Feya's
                    // arrival modal; the hub method's blocked state disables
                    // every room interaction.
                    if (internetStudioActive)
                        DrawInternetStudioHubInteractables();
                    else
                        DrawStudioHubInteractables();
                    DrawFeyaArrivalEvent();
                }
                else if (feyaStudioVisitDialogueActive)
                {
                    // IMGUI furniture only exists for the frame in which its
                    // draw path runs. Keep the chapter-two room visible under
                    // Feya's modal while the hub method's blocked state
                    // disables every room interaction.
                    if (internetStudioActive)
                        DrawInternetStudioHubInteractables();
                    DrawFeyaStudioVisitEvent();
                }
                else if (internetStudioIntroActive)
                {
                    if (internetStudioActive)
                        DrawInternetStudioHubInteractables();
                    else
                        DrawStudioHubInteractables();
                    DrawInternetStudioIntro();
                }
                else if (internetStudioActive)
                    DrawInternetStudioHubInteractables();
                else
                    DrawStudioHubInteractables();
                if (!firstStudioBossGreetingActive &&
                    !recordStoreOwnerEventActive &&
                    !feyaArrivalActive && !internetEpilogueActive &&
                    !internetStudioIntroActive &&
                    !feyaStudioVisitDialogueActive)
                {
                    DrawStudioCareerHud();
                    DrawStudioCareerTime();
                    DrawStudioSurveyLauncher();
                    DrawLivehouseLauncher();
                    DrawRecordStoreLauncher();
                    DrawBpmRhythmDebugLauncher(true);
#if UNITY_EDITOR || DEVELOPMENT_BUILD
                    DrawFirstPersonSmokingDebugLauncher();
                    DrawOpeningSequenceDebugLauncher();
#endif
                }
            }
        }
        else
        {
            // The rebuilt Mixing Alchemy page owns its own input gating.
            // The legacy tutorial used to disable the whole Mix page and
            // expose only an old "submit to label" control; that control no
            // longer exists, leaving every label and card in Unity's nearly
            // black disabled state. Keep the new mixer fully interactive.
            var tutorialLocksProductionPage = tutorialRunActive &&
                                              stage != Stage.Mix;
            GUI.enabled = !phoneOpen && !storeOpen &&
                          !tutorialLocksProductionPage &&
                          !customMelodyRecorderOpen;
            var fullHardwarePage = showingPrologue ||
                                   stage == Stage.Beat || stage == Stage.Lyrics ||
                                   stage == Stage.Record || stage == Stage.Mix ||
                                   stage == Stage.Release ||
                                   stage == Stage.Freestyle;
            var compactTutorialPage = fullHardwarePage || tutorialRunActive;
            var contentX = fullHardwarePage ? 0f : 64f;
            var contentY = fullHardwarePage ? 0f : compactTutorialPage ? 112f : 150f;
            var contentWidth = fullHardwarePage ? 1180f : 1052f;
            var contentHeight = showingPrologue ? 760f :
                fullHardwarePage ? 708f : compactTutorialPage ? 590f : 552f;
            GUILayout.BeginArea(new Rect(contentX, contentY, contentWidth, contentHeight));
            if (showingPrologue)
            {
                DrawPrologue();
            }
            else switch (stage)
            {
                case Stage.Brief: DrawBrief(); break;
                case Stage.Beat: DrawBeat(); break;
                case Stage.Lyrics: DrawLyrics(); break;
                case Stage.Record: DrawRecord(); break;
                case Stage.Mix: DrawMix(); break;
                case Stage.Release: DrawRelease(); break;
                case Stage.Freestyle: DrawFreestyle(); break;
            }
            GUILayout.EndArea();
            GUI.enabled = true;
        }

        if (studioHub && stage == Stage.Brief && !firstStudioBossGreetingActive &&
            !recordStoreOwnerEventActive &&
            !phoneOpen && !storeOpen && !notebookOpen &&
            !microphoneInspectOpen && !cityMapOpen && !dissBattleOpen &&
            !feyaArrivalActive && !internetEpilogueActive &&
            !internetStudioIntroActive && !feyaStudioVisitDialogueActive &&
            !settingsOpen)
            DrawStudioProductionFlow();

        if (!showingPrologue && stage == Stage.Beat)
        {
            GUI.enabled = !phoneOpen && !storeOpen && !tutorialRunActive &&
                          !customMelodyRecorderOpen;
            DrawBeatAdvanceButton();
            GUI.enabled = true;
        }

        if (customMelodyRecorderOpen && stage == Stage.Beat && !showingPrologue)
            DrawCustomMelodyRecorder();

        if (!showingPrologue && stage == Stage.Brief &&
            !firstStudioBossGreetingActive && !recordStoreOwnerEventActive &&
            !dissBattleOpen &&
            !cityMapOpen && !feyaArrivalActive && !internetEpilogueActive &&
            !internetStudioIntroActive && !feyaStudioVisitDialogueActive)
            DrawPhone();
        if (!showingPrologue && !dissBattleOpen &&
            !cityMapOpen &&
            stage != Stage.Beat && stage != Stage.Lyrics &&
            stage != Stage.Record && stage != Stage.Mix &&
            stage != Stage.Release && stage != Stage.Freestyle)
        {
            GUI.enabled = !tutorialRunActive;
            if (!firstStudioBossGreetingActive &&
                !recordStoreOwnerEventActive &&
                !feyaArrivalActive && !internetEpilogueActive &&
                !internetStudioIntroActive &&
                !feyaStudioVisitDialogueActive)
            {
                DrawStore();
                DrawRapArchiveLauncher();
            }
            GUI.enabled = true;
        }

        if (!studioHub && !showingPrologue && !productionFlowPage &&
            !freestylePage)
        {
            var fullHardwarePage = stage == Stage.Beat || stage == Stage.Lyrics ||
                                   stage == Stage.Record || stage == Stage.Mix;
            var statusY = fullHardwarePage ? 730f : 710f;
            GUI.Label(new Rect(65, statusY, 700, 24), status, smallStyle);
            GUI.Label(new Rect(920, statusY, 196, 24),
                SettingsText($"¥ {cash}    粉丝 {fans}",
                    $"¥ {cash}    FANS {fans}"), smallStyle);
            if (!showingPrologue && !fullHardwarePage)
            {
                GUI.enabled = !tutorialRunActive;
                var aiLabel = !localAiEnabled
                    ? "舆情 // OFF"
                    : localAiState == LocalAiState.Online
                        ? "舆情 // ONLINE"
                        : localAiState == LocalAiState.Starting
                            ? "舆情 // STARTING"
                            : "舆情 // OFFLINE";
                var aiClicked = UiButton(new Rect(780, 704, 126, 34),
                    aiLabel, buttonStyle);
                if (aiClicked)
                {
                    localAiEnabled = !localAiEnabled;
                    localAiState = localAiEnabled
                        ? LocalAiState.Starting : LocalAiState.Disabled;
                    aiCommentStatus = localAiEnabled
                        ? "厂牌舆情组正在连接" : "厂牌舆情组已下班";
                    if (localAiEnabled) StartCoroutine(WarmupLocalAi());
                }
                GUI.enabled = true;
            }
        }
        if (studioHub && cityMapOpen && !dissBattleOpen)
            DrawCareerCityMap();
        DrawFirstSongProductionGuide();
        if (tutorialRunActive && !phoneOpen && !storeOpen)
            DrawTutorialSpotlight();
        DrawBeatKeyboardGuide();
        if (dissBattleOpen)
            DrawDissBattle();
        DrawSettingsControl();
        if (surveyFeedbackPromptOpen)
            DrawSurveyFeedbackPrompt();
        else if (!settingsOpen)
            DrawTooltip();
        DrawTaskEquipmentGuide();
        DrawDreamStyleGuide();
        DrawStyleArchiveDiscoveryToast();
        DrawDemoEndPrompt();

        DrawGlobalPillVisualFx(1180f, canvasHeight);
        GUI.matrix = oldMatrix;
        DrawOpeningSequenceOverlay();
        }
        finally
        {
            FinishGuiCursorPass();
        }
    }

    private void DrawDemoEndPrompt()
    {
        if (demoEndPromptUntil <= 0f || Time.unscaledTime >= demoEndPromptUntil)
            return;
        var shownFor = 20f - (demoEndPromptUntil - Time.unscaledTime);
        var remaining = demoEndPromptUntil - Time.unscaledTime;
        var alpha = Mathf.Clamp01(Mathf.Min(shownFor / .5f, remaining / 1f));

        GUI.color = new Color(0f, 0f, 0f, .58f * alpha);
        GUI.DrawTexture(new Rect(0f, 0f, 1180f, 760f), whiteTexture);

        var panel = new Rect(320f, 330f, 540f, 120f);
        GUI.color = new Color(.014f, .009f, .024f, .97f * alpha);
        GUI.DrawTexture(panel, whiteTexture);
        GUI.color = new Color(1f, 1f, 1f, .55f * alpha);
        DrawOutline(panel, 2f);
        GUI.color = new Color(.82f, .18f, .98f, alpha);
        GUI.DrawTexture(new Rect(panel.x + 8f, panel.y + 8f, 5f,
            panel.height - 16f), whiteTexture);

        var style = new GUIStyle(titleStyle)
        {
            alignment = TextAnchor.MiddleCenter,
            fontSize = UsesEnglishContent() ? 22 : 26,
            fontStyle = FontStyle.Bold,
            normal = { textColor = new Color(1f, 1f, 1f, alpha) }
        };
        GUI.color = Color.white;
        GUI.Label(new Rect(panel.x + 24f, panel.y + 8f,
                panel.width - 48f, panel.height - 16f),
            SettingsText("demo内容已结束", "DEMO CONTENT HAS ENDED"), style);
    }

}
