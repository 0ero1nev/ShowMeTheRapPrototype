using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using UnityEngine;
using UnityEngine.Networking;

public sealed class ShowMeTheRapDemo : MonoBehaviour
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
    private const string LabelNameCn = "UNDERGO 唱片";
    private enum Stage { Brief, Beat, Lyrics, Record, Mix, Release }
    private enum VocalTakeKind { Missing, Silent, Fragmented, Unscripted, Performed, Simulated, Quiet }
    private enum CommentPersona { Fan, Hater, RapHead }

    private readonly string[] beatNames =
    {
        "冷蓝 Trap", "便利店 Boom Bap", "失控 PluggnB", "雨夜 UK Drill", "旧敞篷 G-Funk",
        "Basement Chrome", "Y2K 数码亚比"
    };
    private readonly int[] beatBpms = { 138, 92, 154, 142, 98, 146, 128 };
    private readonly float[] bassRoots = { 43.65f, 49f, 55f, 41.20f, 55f, 46.25f, 51.91f };
    private readonly float[] bassIntervals = { 1f, 1.12246f, .8909f, 1.33484f };
    private readonly float[] melodyRoots = { 110f, 98f, 123.47f, 87.31f, 130.81f, 73.42f, 164.81f };
    private readonly float[] melodySustainSteps = { 5.5f, 8f, 6f, 4.5f, 7f, 8f, 5f };
    private readonly int[] pitchScaleDegrees = { 0, 2, 3, 5, 7, 8, 10 };
    private readonly int[,] chordProgressions =
    {
        { 0, -4, 3, -2 },   // Trap: i - VI - III - VII
        { 0, 5, 3, 7 },     // Boom Bap: warm lifted movement
        { 0, 3, 7, 5 },     // PluggnB
        { 0, -2, -4, -2 },  // Drill: descending tension
        { 0, 5, 7, 3 },     // G-Funk
        { 0, -4, -2, -5 },  // Basement Chrome
        { 0, 7, 3, 10 }     // Y2K Cyber
    };
    private readonly Color[] beatColors =
    {
        new Color(0.55f, 0.31f, 1f),
        new Color(1f, 0.46f, 0.19f),
        new Color(0.15f, 0.84f, 0.72f),
        new Color(0.20f, 0.48f, 1f),
        new Color(1f, 0.78f, 0.12f),
        new Color(0.48f, 0.70f, 0.92f),
        new Color(1f, 0.30f, 0.76f)
    };
    private readonly int[] recommendedBeats = { 2, 2, 0, 0, 1, 2, 1, 1, 0, 0 };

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
    private readonly string[] trackVolumeInput =
        { "100", "90", "82", "135", "100" };

    private readonly string[] briefTitles =
    {
        "别再打给我",
        "恋爱脑最后通牒",
        "街区不会忘记",
        "我一定会成功",
        "塑料兄弟也是真兄弟",
        "妈，我最近挺好的",
        "外卖员最后的温柔",
        "凌晨便利店史诗",
        "早晨是我的敌人",
        "二十元巨制"
    };

    private readonly string[] briefMoods =
    {
        "失恋 / 嘴硬",
        "恋爱 / 上头",
        "街头 / 团体",
        "野心 / 宣言",
        "友情 / 回忆",
        "亲情 / 报喜不报忧",
        "挽回 / 社会关系",
        "小人物 / 史诗",
        "愤怒 / 起床失败",
        "炫耀 / 预算不足"
    };

    private readonly string[] briefs =
    {
        "你们分手已经三个月，对方却突然点赞了你凌晨两点的动态。写一首嘴上已经放下、每句都证明没有放下的歌。",
        "你刚认识一个人四天，已经在考虑退休后住哪里。写一首危险程度明显超过关系进度的情歌。",
        "你的街头团体只剩三个人，其中一个还要早点回家。写一首让所有人听完都以为你们控制整条街的 Gang Anthem。",
        "厂牌账户还剩 ¥120，但你决定提前感谢格莱美。写一首发誓自己一定会成功的宣言，语气不能留下任何退路。",
        "那个陪你在地下室录第一首歌的人准备离开城市。写一首关于友情的歌，但谁先煽情谁就输了。",
        "妈妈问你最近过得怎么样。你看了一眼欠租通知，回复“挺好的”。把所有没说出口的话写进歌里。",
        "你被外卖员拉黑了。写一首过度深情的歌挽回他。",
        "楼下便利店凌晨停电。你决定为最后一根烤肠写首史诗。",
        "你的闹钟连续响了七次。请用一首歌证明错的是早晨。",
        "厂牌需要一首听起来很贵、但预算只有二十元的单曲。"
    };

    private readonly string[] keywords =
    {
        "早就放下",
        "以后",
        "我的兄弟",
        "一定会",
        "那年",
        "别担心",
        "不要香菜",
        "最后一根",
        "再睡五分钟",
        "现金还是扫码"
    };

    private readonly string[] suggestedVerses =
    {
        "早就放下 却还等你回来\n删掉照片 又怕记忆空白\n朋友问起 我只说你离开\n凌晨两点 头像依旧还在",
        "认识四天 已经想到以后\n你的名字 写在下个路口\n朋友叫我冷静 我不肯松手\n这不是上头 是命运要带走",
        "我的兄弟 三个人站街上\n一个管音乐 一个负责声响\n没有豪车 也得保持嚣张\n房东一来 全员体面退场",
        "我一定会 站上最高舞台\n停更多年 名字仍是招牌\n现在没人听 以后都是未来\n先感谢世界 再等掌声归来",
        "那年地下室 你就在我身边\n没钱的晚上 也敢说明天\n走远了记得 别忘那个少年\n这句不是想你 只是说声再见",
        "别担心 我最近真的挺好\n冰箱虽然空 梦想暂时没倒\n你问老朋友 我说很久没聊\n坏消息留到我成功再讲好",
        "不要香菜 但你别走开\n电话不接 我还在等待\n凌晨三点 门口徘徊\n这单超时 但感情还在",
        "最后一根 在黑暗里发光\n便利店停电 像世界散场\n没人会忘记 它曾经滚烫\n所以我替它 把最后一段唱响",
        "再睡五分钟 等我彻底睡醒\n闹钟不懂我 房间需要安静\n太阳太刺眼 我拒绝先认命\n迟到不是错 是梦想还没天明",
        "现金还是扫码 气势不能少\n预算只有二十 先画一张钞票\nLogo必须做大 本人保持低调\n听起来很贵 至少没人报销"
    };
    private readonly string[] briefTitlesEnglish =
    {
        "DON'T CALL ME AGAIN",
        "FOUR DAYS, FOREVER",
        "THREE DEEP",
        "PRE-GRAMMY SPEECH",
        "NO ONE GETS SENTIMENTAL",
        "DOING FINE, MOM",
        "DELIVERY DRIVER BLUES",
        "LAST HOT DOG STANDING",
        "FIVE MORE MINUTES",
        "TWENTY-YUAN BUDGET"
    };
    private readonly string[] briefMoodsEnglish =
    {
        "HEARTBREAK / DENIAL",
        "ROMANCE / TOO SOON",
        "STREET / CREW",
        "AMBITION / MANIFESTO",
        "FRIENDSHIP / MEMORY",
        "FAMILY / HIDING THE BAD NEWS",
        "REGRET / CUSTOMER SERVICE",
        "SMALL PEOPLE / EPIC SCALE",
        "ANGER / FAILED TO WAKE UP",
        "FLEX / NO BUDGET"
    };
    private readonly string[] briefsEnglish =
    {
        "You broke up three months ago. They just liked your 2 A.M. post. Write a song claiming you're over it while every line proves otherwise.",
        "You met someone four days ago and already know where you'll retire together. Write a love song moving much faster than the relationship.",
        "Your street crew is down to three people, and one has to be home early. Make everyone believe you still own the whole block.",
        "The label has ¥120 left, but you're thanking the Grammys in advance. Write a victory speech with absolutely no exit strategy.",
        "The friend who recorded your first basement track is leaving town. Write about it, but whoever gets sentimental first loses.",
        "Mom asks how you're doing. You look at the overdue rent notice and type “fine.” Put everything you didn't send into the song.",
        "Your delivery driver blocked you. Write an unnecessarily sincere song to win them back.",
        "The convenience store lost power at midnight. Give the final hot dog the epic farewell it deserves.",
        "Your alarm has gone off seven times. Prove in one song that morning is the real problem.",
        "The label needs a single that sounds expensive. The total budget is twenty yuan."
    };
    private readonly string[] keywordsEnglish =
    {
        "over you",
        "forever",
        "my brothers",
        "I will",
        "back then",
        "don't worry",
        "no cilantro",
        "last one",
        "five more minutes",
        "cash or scan"
    };
    private readonly string[] suggestedVersesEnglish =
    {
        "Said I'm over you, still waiting by the door\nDeleted every picture, still checking for more\nFriends bring you up, I don't react anymore\nTwo in the morning, your name lights up my phone",
        "Four days in, I'm already saying forever\nMapped out a future where we wake up together\nMy friends say slow down, I call that pressure\nThis isn't obsession, it's destiny by measure",
        "My brothers, all three of us, run the block\nOne makes the beat and one handles the talk\nNo car, but we still make the whole street walk\nLandlord pulls up, everybody checks the clock",
        "I will put this broke little dream on a stage\nThank the whole world before they know my page\nNo streams yet, still pacing inside this cage\nSave the applause, I'm collecting it with age",
        "Back then in the basement, you were my friend\nNo money in our pockets, still betting on the end\nLeave town if you need to, the tape will still send\nThis isn't me missing you, just goodbye again",
        "Don't worry, Mom, I swear that I am fine\nEmpty fridge humming like a warning sign\nYou ask about the rent, I say give it time\nI'll send the bad news when success is on the line",
        "No cilantro, but please come back tomorrow\nCold food on the doorstep, warm delivery sorrow\nI called twelve times, dignity can follow\nThis order came late, now my whole heart feels hollow",
        "The last one in the heater held the light\nPower cut out and the store became the night\nNobody remembers how it burned so bright\nSo I give that final hot dog one last rite",
        "Five more minutes, let me stay in bed\nAlarm keeps talking like it pays overhead\nMorning picked a fight and woke up dead\nBeing late isn't wrong, the clock is wrong instead",
        "Cash or scan, either way I have a plan\nTwenty yuan budget, still building up the brand\nMake the logo huge so nobody sees my hand\nIf it sounds expensive, no one checks the stand"
    };
    private readonly string[][] taskRhymeEndings =
    {
        new[] { "回来", "空白", "离开", "还在" },
        new[] { "以后", "路口", "松手", "带走" },
        new[] { "街上", "声响", "嚣张", "退场" },
        new[] { "舞台", "招牌", "未来", "归来" },
        new[] { "身边", "明天", "少年", "再见" },
        new[] { "挺好", "没倒", "没聊", "讲好" },
        new[] { "走开", "等待", "徘徊", "还在" },
        new[] { "发光", "散场", "滚烫", "唱响" },
        new[] { "睡醒", "安静", "认命", "天明" },
        new[] { "不能少", "钞票", "低调", "报销" }
    };
    private readonly string[][] taskRhymeEndingsEnglish =
    {
        new[] { "door", "more", "anymore", "phone" },
        new[] { "forever", "together", "pressure", "measure" },
        new[] { "block", "talk", "walk", "clock" },
        new[] { "stage", "page", "cage", "age" },
        new[] { "friend", "end", "send", "again" },
        new[] { "fine", "sign", "time", "line" },
        new[] { "tomorrow", "sorrow", "follow", "hollow" },
        new[] { "light", "night", "bright", "rite" },
        new[] { "bed", "overhead", "dead", "instead" },
        new[] { "plan", "brand", "hand", "stand" }
    };

    private readonly string[] publisherNames =
    {
        "BOSS // UNDERGO",
        "MOON // 独立企划",
        "BLOCK FM // 街区电台",
        "VANTA // 网络制作人"
    };
    private readonly string[] publisherDescriptions =
    {
        "厂牌老板。预算不稳定，语气一直很稳定。",
        "喜欢情绪歌，也喜欢凌晨三点临时改需求。",
        "只收街头题材。节目播出后可能剪掉你最好的一句。",
        "只通过网络联系。头像三年没换，报价每周都换。"
    };
    private readonly string[] publisherRoles =
    {
        "厂牌老板",
        "独立企划",
        "街区电台",
        "网络制作人"
    };
    private readonly string[] publisherLastMessages =
    {
        "过来录最后一首歌。麦克风的买家又在催。",
        "凌晨两点那个情绪还在吗？我临时改了需求。",
        "节目组要一段真东西。能播的那种真。",
        "我发了个 Beat。报价在文件名里，密码另算。"
    };
    private readonly string[] publisherMessageTimes = { "03:12", "02:46", "昨天", "周一" };
    private readonly string[][] publisherChatMessages =
    {
        new[]
        {
            "THEM|你还没喝死啊？",
            "ME|暂时没有。麦克风呢？",
            "THEM|还在，但买家催我发货了。",
            "THEM|过来录最后一首歌。做完也许能多活一周。"
        },
        new[]
        {
            "THEM|凌晨两点那个情绪还在吗？",
            "ME|现在三点十七。",
            "THEM|那更好。写一首分手三个月还在嘴硬的歌。",
            "THEM|鼓别太满。我会在交稿前十分钟要求改满。"
        },
        new[]
        {
            "THEM|节目组要一段真东西。",
            "ME|多真？",
            "THEM|能播出的那种真。脏字我们会消音，没气势救不了。",
            "THEM|Beat 到现场才给。别提前把最好的一句发朋友圈。"
        },
        new[]
        {
            "THEM|我发了个 Beat。",
            "ME|文件名为什么叫 FINAL_真的最终版_47？",
            "THEM|报价在文件名里，密码另算。",
            "THEM|别问我在哪。延迟低就算见过面。"
        }
    };
    private readonly int[] publisherFanRequirements = { 0, 0, 15, 50 };
    private readonly int[] briefPublishers = { 0, 0, 2, 0, 1, 0, 2, 2, 3, 3 };
    private const int DissContactIndex = 4;
    private readonly string[] dissWeakPointLabels =
    {
        "限量金链其实来自批发网站",
        "自称北区传说，长期住在南区",
        "说自己从不接广告，上周直播卖鞋垫"
    };
    private readonly string[][] dissWeakPointTerms =
    {
        new[] { "链子", "限量", "批发", "义乌", "假货", "chain", "wholesale", "fake chain" },
        new[] { "北区", "南区", "街区", "传说", "搬家", "northside", "north side", "southside", "south side" },
        new[] { "广告", "直播", "鞋垫", "带货", "恰饭", "advert", "sponsor", "insole", "live stream" }
    };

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
    private bool settingsVolumeDragging;
    private float masterVolume = .82f;
    private float volumeBeforeMute = .82f;
    private const string MasterVolumePreference = "show_me_the_rap.master_volume";
    private const string LanguagePreference = "show_me_the_rap.language";
    private int phoneAppPage;
    private int selectedPublisher = -1;
    private readonly bool[] completedTasks = new bool[10];
    private readonly int[] completedTaskScores = new int[10];
    private readonly int[] completedTaskVocalScores = new int[10];
    private readonly int[] completedTaskBeatScores = new int[10];
    private readonly int[] completedTaskAttempts = new int[10];
    private readonly string[] completedTaskGrades = new string[10];
    private readonly string[] completedTaskBossComments = new string[10];
    private readonly string[] completedTaskAudienceComments = new string[10];
    private Vector2 phoneScroll;
    private bool dissBattleOpen;
    private int dissBattleRound;
    private int dissBattlePhase;
    private int dissPlayerCrowd;
    private int dissOpponentCrowd;
    private string dissBattleBars = "";
    private string dissBattleLog = "";
    private string dissOpponentLastBar = "";
    private int dissLastDamage;
    private int dissLastWeakHits;
    private int dissLastRhymeHits;
    private int dissPreviewDamage;
    private int dissPreviewWeakHits;
    private int dissPreviewRhymeHits;
    private int dissPreviewOnBeat;
    private bool dissTranscriptReady;
    private bool dissPreviousLyricGuide;
    private Vector2 dissTranscriptScroll;
    private float dissKnifeStartedAt;
    private bool dissKnifeTargetsOpponent;
    private float dissOpponentHitUntil;
    private float dissPlayerHitUntil;
    private bool dissRewardClaimed;
    private int dissBattleGeneration;
    private bool taskUnread = true;
    private bool contactsUnread = true;
    private bool freeSessionMode;
    private bool firstSongTutorialComplete;
    private const string TutorialCompletePreference = "rap_or_die.tutorial_complete";
    private const bool EnableTutorialFlow = true;
    private bool tutorialRunActive;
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
    private bool phoneNotificationWasPending;
    private bool phoneNotificationSoundActive;
    private float phoneNotificationSoundUntil;
    private float nextPhoneNotificationPulseAt;
    private int phoneNotificationPulseIndex;
    private string studioToast = "";
    private float studioToastUntil;
    private int storePage;
    private bool bassTrackUnlocked;
    private bool autoToneUnlocked;
    private bool autoToneEnabled;
    private string autoToneEngineStatus = "SIGNALSMITH DSP 待机";
    private int melodyInstrument;
    // The studio starts with its old synth, electric piano, and acoustic guitar.
    // Hulusi and Neon Dust remain optional instruments discovered through the shop.
    private readonly bool[] melodyInstrumentUnlocked = { true, true, false, true, false };
    private readonly string[] melodyInstrumentNames =
        { "厂牌旧合成器", "立式钢琴", "葫芦丝", "短拨电吉他", "NEON DUST SAMPLE" };
    private readonly bool[] soundUnlocked = { true, true, true, true, true, true, true };
    private const int StoreHulusiIndex = 6;
    private const int StoreAutoToneIndex = 7;
    private const int StoreGearStartIndex = 8;
    private const int StoreGearEndIndex = 10;
    private const int StoreNeonDustIndex = 11;
    private readonly bool[] storePurchased = new bool[12];
    private readonly bool[] gearEquipped = new bool[3];
    private readonly string[] storeNames =
    {
        "LONDON FOG DRILL KIT",
        "SUNSET G-FUNK PACK",
        "SLEEP MODE // 无署名 BEAT",
        "BASEMENT CHROME KIT",
        "Y2K CYBER ANGEL PACK",
        "808 BASS TRACK // EXPANSION",
        "地下室葫芦丝",
        "AUTO TUNE // 人声改造",
        "假钻金链 // 视觉增幅器",
        "劳力士（卖家自称）",
        "匪帮头巾 // 便利店限定",
        "NEON DUST // 朦胧音色切片"
    };
    private readonly string[] storeDescriptions =
    {
        "滑音低音、阴暗钢琴和不肯落在正拍的 Kick。解锁「雨夜 UK Drill」。",
        "Funk Bass、口哨 Lead 和一辆并不存在的旧敞篷。解锁「旧敞篷 G-Funk」。",
        "从旧硬盘恢复的三年前工程。作者栏损坏，只剩“02”。购买后可直接加载。",
        "冷硬 Kick、金属 Snare、失真 808，以及像坏掉地下室音箱一样的空间。解锁原创「Basement Chrome」。",
        "玻璃 Pluck、数码闪光和旧 MP3 播放器里的弹跳鼓组。解锁原创「Y2K 数码亚比」。",
        "不是换音色：给编曲器永久增加第 5 行独立 808 轨。附赠一套会震桌子的示范 Pattern。",
        "气声、簧片感和一点不合时宜的民族气质。适合把任何主题突然吹得很深情。",
        "本地硬修音：将人声吸附到 Beat 调性并保留音色。录音页可随时关闭。",
        "镜头里至少值三张专辑。装备后播放量 +8%，脖子负担 +40%。",
        "没人能看清表盘，但厂牌报价立刻自信。装备后本次发行收入 +12%。",
        "无法证明你来自哪个街区。装备后厂牌评分 +5，家人担忧 +20。",
        "从你提供的参考 Beat 分离并重制的朦胧旋律切片。不是换皮：每颗 MELODY 格都会触发真实采样。"
    };
    private readonly int[] storePrices = { 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0 };
    private int briefIndex;
    private int beatIndex;
    private int gameLanguageIndex = -1;
    private bool transcriptionUsesLyricGuide = true;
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
    private int flowScore;
    private int flowKeywordHits;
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
    private int transcriptionGeneration;
    private AudioClip autoToneClip;
    private AudioSource beatSource;
    private AudioSource vocalSource;
    private AudioSource padSource;
    private AudioSource lobbyBgmSource;
    private AudioSource dialogueSource;
    private AudioSource phoneNotificationSource;
    private AudioSource releaseSfxSource;
    private AudioClip dialogueBlipClip;
    private AudioClip phoneNotificationClip;
    private AudioClip releaseTickClip;
    private AudioClip releaseRevealClip;
    private AudioClip releaseRewardClip;
    private AudioClip releaseCommentClip;
    private AudioClip[] beatClips;
    private AudioClip[] padPreviewClips;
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
    private float[] electricPianoWave;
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
    private readonly int[] studioMeterBandStarts = { 1, 2, 5, 12, 28 };
    private readonly int[] studioMeterBandEnds = { 2, 5, 12, 28, 92 };
    private readonly float[] studioMeterBandGains = { 72f, 86f, 104f, 136f, 184f };
    private readonly int[] studioMeterSegmentSourceY = { 345, 328, 311, 294, 276, 259, 245, 231, 217 };
    private readonly float[] trackVolumes = { 1f, .9f, .82f, 1.35f, 1f };
    private bool trackMixDirty;
    private bool isMixing;
    private float mixProgress;
    private int cash = 120;
    private int releaseIncome;
    private int releaseFanGain;
    private int releaseLabelGain;
    private int fans = 3;
    private int labelHealth = 18;
    private int daysLeft = 7;
    private int plays;
    private int rating;
    private bool releaseMemeViral;
    private int releaseMemeBonusPlays;
    private float releaseMemePotential;
    private string releaseBossReview = "";
    private bool releaseBossReviewUsesAi;
    private float releaseSequenceStartedAt = -100f;
    private int releaseSequenceCueMask;
    private int releaseVisibleCommentCount;
    private float releaseNextCommentRevealAt;
    private float releaseNextCountTickAt;
    private float releaseCommentPopUntil;
    private const float ReleaseSequenceDuration = 6.75f;
    private const float ReleaseCommentsBeginAt = 7.05f;
    private readonly List<string> liveComments = new List<string>();
    private readonly List<string> liveCommentAuthors = new List<string>();
    private readonly List<CommentPersona> liveCommentPersonas = new List<CommentPersona>();
    private static readonly string[] FanCommentIds =
        { "@dayone_dre", "@basementangel", "@nightbus.mp3" };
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
    private int releaseAiCommentSlots;
    private int releaseCommentFirstVisible;
    private bool localAiEnabled = true;
    private bool aiGenerating;
    private string aiCommentStatus = "厂牌舆情组待机";
    private int releaseGeneration;
    private Vector2 commentsScroll;
    private const int ProducerInviteEventIndex = 3;
    private readonly bool[] careerEventSeen = new bool[4];
    private bool careerEventPending;
    private bool careerEventResolved;
    private int careerEventIndex = -1;
    private string careerEventResult = "";
    private bool producerCollabActive;
    private const int ProducerCollabBeatIndex = 5;
    private bool producerCollabReleased;
    private bool producerCollabSucceeded;
    private bool specialDissActive;
    private const string DissOpponent = "RUSTY KID";
    private const string DissKeyword = "假项链";
    private const string DissDossier =
        "节目组档案：RUSTY KID\n" +
        "· 自称来自北区，旧校服却印着南区校徽\n" +
        "· 每张照片都戴同一条“限量”金链\n" +
        "· 去年说永不接广告，上月代言了增高鞋垫\n" +
        "· 最怕别人提他的本名：小豪";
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
    private Texture2D whiteTexture;
    private Texture2D noiseTexture;
    private Texture2D recordingDeskTexture;
    private readonly Texture2D[] openingComicPanels = new Texture2D[4];
    private Texture2D studioInteractableOutlineTexture;
    private Texture2D phoneHomeScreenTexture;
    private Texture2D hubLauncherIcons;
    private Texture2D contactAvatars;
    private Texture2D contactsAppIcon;
    private Texture2D beatHardwarePlateTexture;
    private Texture2D beatTrackIconsTexture;
    private Texture2D lyricHardwarePlateTexture;
    private Texture2D recordHardwarePlateTexture;
    private Texture2D mixHardwarePlateTexture;
    private Texture2D mixEngineerFramesTexture;
    private Texture2D releaseForumPlateTexture;
    private Texture2D settingsButtonIconTexture;
    private Texture2D studioCareerHudPlateTexture;
    private Texture2D dissBattleRuntimePlateTexture;
    private Texture2D handCursorTexture;
    private Texture2D studioLampGlowTexture;
    private bool beatDeskLaunching;
    private readonly Color acid = new Color(0.74f, 1f, 0.08f);
    private readonly Color warning = new Color(1f, 0.20f, 0.28f);
    private readonly Color beatIce = new Color(.40f, .88f, .94f);
    private readonly Color beatIceSoft = new Color(.24f, .58f, .67f);
    private readonly Color beatLavender = new Color(.72f, .57f, .83f);
    private readonly Color beatRose = new Color(.94f, .28f, .53f);
    private readonly Color beatMetal = new Color(.070f, .080f, .145f);
    private readonly Color beatMetalLight = new Color(.125f, .125f, .220f);

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void EnsureInstance()
    {
        if (FindObjectOfType<ShowMeTheRapDemo>() != null) return;
        var go = new GameObject("Show Me The Rap Demo");
        go.AddComponent<ShowMeTheRapDemo>();
    }

    private void Awake()
    {
        Application.runInBackground = true;
        masterVolume = Mathf.Clamp01(
            PlayerPrefs.GetFloat(MasterVolumePreference, .82f));
        volumeBeforeMute = masterVolume > .001f ? masterVolume : .82f;
        AudioListener.volume = masterVolume;
        if (PlayerPrefs.HasKey(LanguagePreference))
            gameLanguageIndex = Mathf.Clamp(
                PlayerPrefs.GetInt(LanguagePreference),
                0, gameLanguageNames.Length - 1);
        else if (gameLanguageIndex < 0)
            gameLanguageIndex = DetectInitialGameLanguage();
        firstSongTutorialComplete =
            PlayerPrefs.GetInt(TutorialCompletePreference, 0) == 1;
        if (FindObjectOfType<AudioListener>() == null)
            gameObject.AddComponent<AudioListener>();
        beatSource = gameObject.AddComponent<AudioSource>();
        vocalSource = gameObject.AddComponent<AudioSource>();
        padSource = gameObject.AddComponent<AudioSource>();
        lobbyBgmSource = gameObject.AddComponent<AudioSource>();
        dialogueSource = gameObject.AddComponent<AudioSource>();
        phoneNotificationSource = gameObject.AddComponent<AudioSource>();
        releaseSfxSource = gameObject.AddComponent<AudioSource>();
        beatSource.loop = true;
        beatSource.volume = 0.55f;
        vocalSource.volume = 1f;
        padSource.volume = .82f;
        dialogueSource.playOnAwake = false;
        dialogueSource.volume = .26f;
        dialogueBlipClip = BuildDialogueBlipClip();
        phoneNotificationSource.playOnAwake = false;
        phoneNotificationSource.volume = .48f;
        phoneNotificationClip = BuildPhoneNotificationClip();
        releaseSfxSource.playOnAwake = false;
        releaseSfxSource.volume = .72f;
        releaseTickClip = BuildReleaseSfxClip(0);
        releaseRevealClip = BuildReleaseSfxClip(1);
        releaseRewardClip = BuildReleaseSfxClip(2);
        releaseCommentClip = BuildReleaseSfxClip(3);
        lobbyBgmSource.clip = Resources.Load<AudioClip>("Audio/Ambience/StudioLobbyMuffled");
        lobbyBgmSource.loop = true;
        lobbyBgmSource.playOnAwake = false;
        lobbyBgmSource.volume = 0f;
        beatClips = new AudioClip[beatNames.Length];
        recordingDeskTexture = Resources.Load<Texture2D>("PixelRecordingDesk");
        openingComicPanels[0] = Resources.Load<Texture2D>("Intro/OpeningRoomPanel");
        openingComicPanels[1] = Resources.Load<Texture2D>("Intro/OpeningPhonePanel");
        openingComicPanels[2] = Resources.Load<Texture2D>("Intro/OpeningBossPanel");
        openingComicPanels[3] = Resources.Load<Texture2D>("Intro/OpeningDoorFrames");
        prologuePanelRevealAt = Time.unscaledTime;
        studioInteractableOutlineTexture = Resources.Load<Texture2D>("StudioInteractableOutline");
        phoneHomeScreenTexture = Resources.Load<Texture2D>("UI/PhoneHomeScreen");
        hubLauncherIcons = Resources.Load<Texture2D>("UI/HubLauncherIcons");
        contactAvatars = Resources.Load<Texture2D>("UI/ContactAvatars");
        contactsAppIcon = Resources.Load<Texture2D>("UI/ContactsAppIcon");
        beatHardwarePlateTexture = Resources.Load<Texture2D>("UI/BeatHardwarePlateBaked");
        beatTrackIconsTexture = Resources.Load<Texture2D>("UI/BeatTrackIcons");
        lyricHardwarePlateTexture = Resources.Load<Texture2D>("UI/LyricHardwarePlate");
        recordHardwarePlateTexture = Resources.Load<Texture2D>("UI/RecordHardwarePlate");
        mixHardwarePlateTexture = Resources.Load<Texture2D>("UI/MixHardwarePlate");
        mixEngineerFramesTexture = Resources.Load<Texture2D>("UI/MixEngineerFrames");
        releaseForumPlateTexture = Resources.Load<Texture2D>("UI/ReleaseForumPlate");
        settingsButtonIconTexture =
            Resources.Load<Texture2D>("UI/SettingsButtonIcon");
        studioCareerHudPlateTexture =
            Resources.Load<Texture2D>("UI/StudioCareerHudPlate");
        dissBattleRuntimePlateTexture =
            Resources.Load<Texture2D>("UI/DissBattleRuntimePlate");
        if (settingsButtonIconTexture != null)
        {
            settingsButtonIconTexture.filterMode = FilterMode.Point;
            settingsButtonIconTexture.wrapMode = TextureWrapMode.Clamp;
        }
        handCursorTexture = BuildPixelHandCursor();
        studioLampGlowTexture = BuildStudioLampGlowTexture();
        LoadRealDrumKit();
        BuildPadPreviewClips();
        ApplyStarterPattern();
        for (var step = 0; step < melodyPitches.Length; step++)
            melodyPitches[step] = -1;
        SyncMelodyRollFromPattern();
        lyrics = SuggestedLyrics();
        SelectBeat(0, false);
        StartBundledOllamaServer();
        StartCoroutine(WarmupLocalAi());
    }

    private void OnDestroy()
    {
        CancelLiveTranscription(false);
        CancelFinalTranscription();
        StopQwenLiveServer();
        StopBundledOllamaServer();
        Cursor.SetCursor(null, Vector2.zero, CursorMode.Auto);
        if (handCursorTexture != null)
            Destroy(handCursorTexture);
        if (dialogueBlipClip != null)
            Destroy(dialogueBlipClip);
        if (phoneNotificationClip != null)
            Destroy(phoneNotificationClip);
        if (releaseTickClip != null) Destroy(releaseTickClip);
        if (releaseRevealClip != null) Destroy(releaseRevealClip);
        if (releaseRewardClip != null) Destroy(releaseRewardClip);
        if (releaseCommentClip != null) Destroy(releaseCommentClip);
        if (studioLampGlowTexture != null)
            Destroy(studioLampGlowTexture);
        StopMicrophoneInput();
    }

    private void Update()
    {
        if (stage == Stage.Release && !ReleaseSequenceComplete() &&
            (Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.Return)))
            SkipReleaseSequence();
        if (stage == Stage.Release && Input.GetKeyDown(KeyCode.F5) &&
            ReleaseSequenceComplete() &&
            (!tutorialRunActive ||
             tutorialReleaseCommentsAcknowledged && !aiGenerating))
        {
            ResetRun();
            return;
        }
        if (Input.GetKeyDown(KeyCode.Escape))
        {
            if (settingsOpen)
                CloseSettings();
            else if (tutorialRunActive)
                return;
            else if (dissBattleOpen)
                CloseDissBattle();
            else if (stage == Stage.Release)
            {
                if (ReleaseSequenceComplete()) ReturnToStudioAfterRelease();
                else SkipReleaseSequence();
            }
            else
                NavigateBack();
        }
        if (isRecording &&
            Time.time - recordStartedAt >= MaximumRecordingSeconds)
            StopRecording();
        if (trackMixDirty && !Input.GetMouseButton(0) && stage == Stage.Beat)
        {
            trackMixDirty = false;
            RebuildBeat();
            status = "轨道音量已更新 · 当前混音已重新生成";
        }
        UpdatePhoneNotificationSound();
        UpdateReleaseSequence();
        UpdateLobbyBgm();
        UpdateStudioMusicMeters();
        UpdateMicrophoneAmbientBaseline();
        UpdateBeatGame();
    }

    private float ReleaseSequenceElapsed()
    {
        return Mathf.Max(0f, Time.unscaledTime - releaseSequenceStartedAt);
    }

    private bool ReleaseSequenceComplete()
    {
        return ReleaseSequenceElapsed() >= ReleaseSequenceDuration;
    }

    private void BeginReleaseSequence()
    {
        releaseSequenceStartedAt = Time.unscaledTime;
        releaseSequenceCueMask = 0;
        releaseVisibleCommentCount = 0;
        releaseNextCommentRevealAt = releaseSequenceStartedAt + ReleaseCommentsBeginAt;
        releaseNextCountTickAt = releaseSequenceStartedAt + .92f;
        releaseCommentPopUntil = 0f;
    }

    private void SkipReleaseSequence()
    {
        releaseSequenceStartedAt = Time.unscaledTime - ReleaseCommentsBeginAt;
        releaseSequenceCueMask = (1 << 6) - 1;
        releaseVisibleCommentCount = 0;
        releaseNextCommentRevealAt = Time.unscaledTime;
        PlayReleaseSfx(releaseCommentClip, 1f, .72f);
    }

    private void UpdateReleaseSequence()
    {
        if (stage != Stage.Release || releaseSequenceStartedAt < 0f)
            return;

        var elapsed = ReleaseSequenceElapsed();
        PlayReleaseCue(0, .30f, elapsed, releaseRevealClip, .86f, .94f);
        PlayReleaseCue(1, .92f, elapsed, releaseTickClip, .84f, .48f);
        PlayReleaseCue(2, 2.02f, elapsed, releaseTickClip, .96f, .50f);
        PlayReleaseCue(3, 3.12f, elapsed, releaseRevealClip, 1.08f, .74f);
        PlayReleaseCue(4, 4.30f, elapsed, releaseRewardClip, 1f, .96f);
        PlayReleaseCue(5, 6.48f, elapsed, releaseTickClip, .72f, .42f);

        var counting = elapsed >= .92f && elapsed <= 1.82f ||
                       elapsed >= 2.02f && elapsed <= 2.92f ||
                       elapsed >= 3.12f && elapsed <= 4.02f;
        if (counting && Time.unscaledTime >= releaseNextCountTickAt)
        {
            var localProgress = elapsed < 2f
                ? Mathf.InverseLerp(.92f, 1.82f, elapsed)
                : elapsed < 3f
                    ? Mathf.InverseLerp(2.02f, 2.92f, elapsed)
                    : Mathf.InverseLerp(3.12f, 4.02f, elapsed);
            PlayReleaseSfx(releaseTickClip, .82f + localProgress * .48f, .30f);
            releaseNextCountTickAt = Time.unscaledTime + .095f;
        }

        if (elapsed >= ReleaseCommentsBeginAt &&
            releaseVisibleCommentCount < liveComments.Count &&
            Time.unscaledTime >= releaseNextCommentRevealAt)
        {
            releaseVisibleCommentCount++;
            releaseCommentFirstVisible = Mathf.Max(0, releaseVisibleCommentCount - 4);
            releaseCommentPopUntil = Time.unscaledTime + .24f;
            releaseNextCommentRevealAt = Time.unscaledTime + .72f;
            PlayReleaseSfx(releaseCommentClip,
                .92f + Mathf.Repeat(releaseVisibleCommentCount * .09f, .22f), .62f);
        }
    }

    private void PlayReleaseCue(int cue, float cueAt, float elapsed,
        AudioClip clip, float pitch, float volume)
    {
        var mask = 1 << cue;
        if (elapsed < cueAt || (releaseSequenceCueMask & mask) != 0)
            return;
        releaseSequenceCueMask |= mask;
        PlayReleaseSfx(clip, pitch, volume);
    }

    private void PlayReleaseSfx(AudioClip clip, float pitch, float volume)
    {
        if (releaseSfxSource == null || clip == null)
            return;
        releaseSfxSource.pitch = pitch;
        releaseSfxSource.PlayOneShot(clip, volume);
    }

    private void UpdateLobbyBgm()
    {
        if (lobbyBgmSource == null || lobbyBgmSource.clip == null) return;
        var shouldPlay = !showingPrologue && stage == Stage.Brief && !dissBattleOpen;
        if (shouldPlay && !lobbyBgmSource.isPlaying)
            lobbyBgmSource.Play();

        var targetVolume = shouldPlay
            ? (phoneNotificationSoundActive ? .020f : .14f)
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

        var pending = taskUnread && !phoneOpen && !showingPrologue && stage == Stage.Brief;
        if (pending && !phoneNotificationWasPending)
        {
            phoneNotificationSoundActive = true;
            phoneNotificationSoundUntil = Time.unscaledTime + 2.45f;
            nextPhoneNotificationPulseAt = Time.unscaledTime;
            phoneNotificationPulseIndex = 0;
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

    private void UpdateStudioMusicMeters()
    {
        var playing = lobbyBgmSource != null && lobbyBgmSource.isPlaying &&
                      lobbyBgmSource.volume > .001f;
        if (playing)
            lobbyBgmSource.GetSpectrumData(studioMeterSpectrum, 0, FFTWindow.BlackmanHarris);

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
        InitStyles();
        var studioHub = !showingPrologue && stage == Stage.Brief;
        Cursor.SetCursor(null, Vector2.zero, CursorMode.Auto);
        var scale = Mathf.Min(Screen.width / 1180f, Screen.height / 760f);
        var oldMatrix = GUI.matrix;
        GUI.matrix = Matrix4x4.TRS(
            new Vector3((Screen.width - 1180f * scale) * 0.5f, (Screen.height - 760f * scale) * 0.5f, 0),
            Quaternion.identity,
            new Vector3(scale, scale, 1));

        HandleSettingsPointerInput();
        DrawBackground();
        if (studioHub && !dissBattleOpen)
            DrawStudioLampFlicker();
        if (studioHub && !dissBattleOpen)
            DrawStudioMusicMeters();
        if (studioHub && !dissBattleOpen)
            DrawStudioDust();
        var hardwarePage = !showingPrologue &&
                           (stage == Stage.Beat || stage == Stage.Lyrics ||
                            stage == Stage.Record || stage == Stage.Mix ||
                            stage == Stage.Release ||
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
        if (!showingPrologue && !studioHub && stage != Stage.Release)
            DrawProgress();

        if (studioHub)
        {
            if (!dissBattleOpen)
            {
                DrawStudioHubInteractables();
                DrawStudioCareerHud();
            }
        }
        else
        {
            GUI.enabled = !phoneOpen && !storeOpen && !tutorialRunActive;
            var fullHardwarePage = showingPrologue ||
                                   stage == Stage.Beat || stage == Stage.Lyrics ||
                                   stage == Stage.Record || stage == Stage.Mix ||
                                   stage == Stage.Release;
            var compactTutorialPage = fullHardwarePage || tutorialRunActive;
            var contentX = fullHardwarePage ? 0f : 64f;
            var contentY = fullHardwarePage ? 0f : compactTutorialPage ? 112f : 150f;
            var contentWidth = fullHardwarePage ? 1180f : 1052f;
            var contentHeight = showingPrologue ? 760f :
                fullHardwarePage ? 728f : compactTutorialPage ? 590f : 552f;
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
            }
            GUILayout.EndArea();
            GUI.enabled = true;
        }

        if (!showingPrologue && stage == Stage.Beat)
        {
            GUI.enabled = !phoneOpen && !storeOpen && !tutorialRunActive;
            DrawBeatAdvanceButton();
            GUI.enabled = true;
        }

        if (!showingPrologue && stage == Stage.Brief && !dissBattleOpen)
            DrawPhone();
        if (!showingPrologue && !dissBattleOpen &&
            stage != Stage.Beat && stage != Stage.Lyrics &&
            stage != Stage.Record && stage != Stage.Mix &&
            stage != Stage.Release)
        {
            GUI.enabled = !tutorialRunActive;
            DrawStore();
            GUI.enabled = true;
        }

        if (!studioHub && !showingPrologue && stage != Stage.Release)
        {
            var fullHardwarePage = stage == Stage.Beat || stage == Stage.Lyrics ||
                                   stage == Stage.Record || stage == Stage.Mix;
            var statusY = fullHardwarePage ? 730f : 710f;
            GUI.Label(new Rect(65, statusY, 700, 24), status, smallStyle);
            GUI.Label(new Rect(920, statusY, 196, 24), $"¥ {cash}    粉丝 {fans}", smallStyle);
            if (!showingPrologue && !fullHardwarePage)
            {
                GUI.enabled = !tutorialRunActive;
                var aiClicked = GUI.Button(new Rect(780, 704, 126, 34),
                    localAiEnabled ? "舆情 // ON" : "舆情 // OFF", buttonStyle);
                if (aiClicked)
                {
                    localAiEnabled = !localAiEnabled;
                    aiCommentStatus = localAiEnabled ? "厂牌舆情组已上线" : "厂牌舆情组已下班";
                }
                GUI.enabled = true;
            }
        }
        if (tutorialRunActive && !phoneOpen && !storeOpen)
            DrawTutorialSpotlight();
        if (dissBattleOpen)
            DrawDissBattle();
        DrawSettingsControl();
        if (!settingsOpen)
            DrawTooltip();
        GUI.matrix = oldMatrix;
    }

    private static Rect SettingsButtonRect()
    {
        return new Rect(1118f, 8f, 52f, 52f);
    }

    private static Rect SettingsPanelRect()
    {
        return new Rect(340f, 118f, 500f, 524f);
    }

    private static Rect SettingsCloseRect(Rect panel)
    {
        return new Rect(panel.xMax - 54f, panel.y + 15f, 36f, 32f);
    }

    private static Rect SettingsVolumeRect(Rect panel)
    {
        return new Rect(panel.x + 42f, panel.y + 145f,
            panel.width - 84f, 38f);
    }

    private static Rect SettingsMuteRect(Rect panel)
    {
        return new Rect(panel.x + 42f, panel.y + 202f, 132f, 40f);
    }

    private static Rect SettingsLanguageRect(Rect panel, int index)
    {
        const float gap = 10f;
        var width = (panel.width - 84f - gap * 2f) / 3f;
        var row = index / 3;
        var column = index % 3;
        return new Rect(panel.x + 42f + column * (width + gap),
            panel.y + 340f + row * 50f, width, 40f);
    }

    private string SettingsText(string chinese, string english)
    {
        return gameLanguageIndex == 0 ? chinese : english;
    }

    private bool UsesEnglishContent()
    {
        return gameLanguageIndex != 0;
    }

    private void HandleSettingsPointerInput()
    {
        var currentEvent = Event.current;
        if (currentEvent == null)
            return;

        var button = SettingsButtonRect();
        var panel = SettingsPanelRect();
        var pointer = currentEvent.mousePosition;
        if (!settingsOpen)
        {
            if (currentEvent.type == EventType.MouseDown &&
                currentEvent.button == 0 && button.Contains(pointer))
            {
                settingsOpen = true;
                currentEvent.Use();
            }
            return;
        }

        if (currentEvent.type == EventType.MouseDrag &&
            currentEvent.button == 0 && settingsVolumeDragging)
        {
            SetMasterVolumeFromPointer(pointer.x, SettingsVolumeRect(panel));
            currentEvent.Use();
            return;
        }

        if (currentEvent.type == EventType.MouseUp &&
            currentEvent.button == 0)
        {
            settingsVolumeDragging = false;
            SaveSettings();
            currentEvent.Use();
            return;
        }

        if (currentEvent.type != EventType.MouseDown ||
            currentEvent.button != 0)
            return;

        if (!panel.Contains(pointer) ||
            SettingsCloseRect(panel).Contains(pointer))
        {
            CloseSettings();
            currentEvent.Use();
            return;
        }

        var volumeRect = SettingsVolumeRect(panel);
        if (volumeRect.Contains(pointer))
        {
            settingsVolumeDragging = true;
            SetMasterVolumeFromPointer(pointer.x, volumeRect);
            currentEvent.Use();
            return;
        }

        if (SettingsMuteRect(panel).Contains(pointer))
        {
            if (masterVolume > .001f)
            {
                volumeBeforeMute = Mathf.Max(.08f, masterVolume);
                masterVolume = 0f;
            }
            else
            {
                masterVolume = Mathf.Clamp01(
                    Mathf.Max(.08f, volumeBeforeMute));
            }
            AudioListener.volume = masterVolume;
            SaveSettings();
            currentEvent.Use();
            return;
        }

        if (!isRecording && !isTranscribing)
        {
            for (var index = 0; index < gameLanguageNames.Length; index++)
            {
                if (!SettingsLanguageRect(panel, index).Contains(pointer))
                    continue;
                SetGameLanguage(index);
                currentEvent.Use();
                return;
            }
        }

        // The modal owns every pointer press inside its chassis so controls
        // underneath it cannot receive an accidental click.
        currentEvent.Use();
    }

    private void SetMasterVolumeFromPointer(float pointerX, Rect rect)
    {
        masterVolume = Mathf.Clamp01((pointerX - rect.x) / rect.width);
        if (masterVolume > .001f)
            volumeBeforeMute = masterVolume;
        AudioListener.volume = masterVolume;
        PlayerPrefs.SetFloat(MasterVolumePreference, masterVolume);
    }

    private void SetGameLanguage(int index)
    {
        var previousSuggestedLyrics = SuggestedLyrics();
        gameLanguageIndex = Mathf.Clamp(
            index, 0, gameLanguageNames.Length - 1);
        PlayerPrefs.SetInt(LanguagePreference, gameLanguageIndex);
        PlayerPrefs.Save();
        if (string.IsNullOrWhiteSpace(lyrics) ||
            string.Equals(lyrics, previousSuggestedLyrics,
                StringComparison.Ordinal))
            lyrics = SuggestedLyrics();
        liveTranscriptionStatus = gameLanguageIndex == 4
            ? SettingsText("自动识别语言已启用",
                "AUTOMATIC LANGUAGE DETECTION ENABLED")
            : SettingsText(
                $"识别语言：{gameLanguageNames[gameLanguageIndex]}",
                $"RECOGNITION LANGUAGE: {gameLanguageNames[gameLanguageIndex]}");
        status = SettingsText(
            $"语言已切换：{gameLanguageNames[gameLanguageIndex]}",
            $"LANGUAGE: {gameLanguageNames[gameLanguageIndex]}");
    }

    private void SaveSettings()
    {
        PlayerPrefs.SetFloat(MasterVolumePreference, masterVolume);
        PlayerPrefs.SetInt(LanguagePreference, gameLanguageIndex);
        PlayerPrefs.Save();
    }

    private void CloseSettings()
    {
        SaveSettings();
        settingsVolumeDragging = false;
        settingsOpen = false;
    }

    private void DrawSettingsControl()
    {
        if (!settingsOpen)
        {
            var button = SettingsButtonRect();
            var hovered = button.Contains(Event.current.mousePosition);
            if (hovered && studioLampGlowTexture != null)
            {
                GUI.color = new Color(beatIce.r, beatIce.g,
                    beatIce.b, .22f);
                GUI.DrawTexture(new Rect(button.x - 8f, button.y - 8f,
                    button.width + 16f, button.height + 16f),
                    studioLampGlowTexture);
            }
            if (settingsButtonIconTexture != null)
            {
                GUI.color = hovered
                    ? Color.white
                    : new Color(.88f, .85f, .94f, .96f);
                GUI.DrawTexture(button, settingsButtonIconTexture,
                    ScaleMode.ScaleToFit, true);
            }
            else
            {
                GUI.color = new Color(.035f, .032f, .060f, .92f);
                GUI.DrawTexture(button, whiteTexture);
                GUI.color = hovered ? beatIce : beatLavender;
                GUI.Label(button, "⚙", beatHeaderStyle);
            }
            GUI.color = Color.white;
            GUI.Label(button, new GUIContent("",
                SettingsText("打开设置", "OPEN SETTINGS")),
                GUIStyle.none);
            if (hovered) UseHandCursor(button);
            return;
        }

        GUI.color = new Color(.002f, .002f, .010f, .82f);
        GUI.DrawTexture(new Rect(0f, 0f, 1180f, 760f), whiteTexture);

        var panel = SettingsPanelRect();
        GUI.color = new Color(0f, 0f, 0f, .62f);
        GUI.DrawTexture(new Rect(panel.x + 12f, panel.y + 14f,
            panel.width, panel.height), whiteTexture);
        GUI.color = new Color(.075f, .070f, .125f);
        GUI.DrawTexture(panel, whiteTexture);
        GUI.color = new Color(.018f, .020f, .044f);
        GUI.DrawTexture(new Rect(panel.x + 5f, panel.y + 5f,
            panel.width - 10f, panel.height - 10f), whiteTexture);
        GUI.color = new Color(.18f, .13f, .25f);
        GUI.DrawTexture(new Rect(panel.x + 6f, panel.y + 58f,
            panel.width - 12f, 2f), whiteTexture);
        GUI.color = beatIce;
        GUI.DrawTexture(new Rect(panel.x + 6f, panel.y + 58f, 116f, 2f),
            whiteTexture);
        GUI.color = Color.white;

        DrawPinnedLabel(new Rect(panel.x + 28f, panel.y + 16f,
                panel.width - 96f, 36f),
            SettingsText("系统设置 // SETTINGS", "SETTINGS // LOCAL SYSTEM"),
            phoneHeaderStyle, new Color(.88f, .91f, .94f));

        var close = SettingsCloseRect(panel);
        var closeHovered = close.Contains(Event.current.mousePosition);
        GUI.color = closeHovered ? beatRose : new Color(.17f, .12f, .22f);
        GUI.DrawTexture(close, whiteTexture);
        GUI.color = Color.white;
        DrawPinnedLabel(close, "×", phoneContactNameStyle, Color.white);

        DrawPinnedLabel(new Rect(panel.x + 42f, panel.y + 86f, 280f, 30f),
            SettingsText("主音量", "MASTER VOLUME"),
            phoneContactNameStyle, beatLavender);
        DrawPinnedLabel(new Rect(panel.xMax - 145f, panel.y + 86f, 100f, 30f),
            $"{Mathf.RoundToInt(masterVolume * 100f):000}%",
            phoneNavStyle, beatIce);

        var volume = SettingsVolumeRect(panel);
        GUI.color = new Color(.008f, .012f, .026f);
        GUI.DrawTexture(volume, whiteTexture);
        const int volumeSegments = 12;
        var litSegments = Mathf.RoundToInt(masterVolume * volumeSegments);
        for (var index = 0; index < volumeSegments; index++)
        {
            var segment = new Rect(
                volume.x + 7f + index * ((volume.width - 14f) / volumeSegments),
                volume.y + 8f,
                (volume.width - 14f) / volumeSegments - 4f,
                volume.height - 16f);
            GUI.color = index < litSegments
                ? index >= 10 ? beatRose : beatIce
                : new Color(.08f, .085f, .14f);
            GUI.DrawTexture(segment, whiteTexture);
        }
        GUI.color = Color.white;

        var mute = SettingsMuteRect(panel);
        DrawSettingsChoice(mute,
            masterVolume <= .001f
                ? SettingsText("恢复声音", "UNMUTE")
                : SettingsText("静音", "MUTE"),
            masterVolume <= .001f, false);
        DrawPinnedLabel(new Rect(mute.xMax + 18f, mute.y + 7f,
                panel.width - 242f, 30f),
            SettingsText("所有 Beat、人声与界面音效", "BEAT, VOCAL AND UI AUDIO"),
            releaseSmallStyle, new Color(.66f, .68f, .77f));

        DrawPinnedLabel(new Rect(panel.x + 42f, panel.y + 282f, 300f, 30f),
            SettingsText("语言 / 本地歌词识别", "LANGUAGE / LOCAL TRANSCRIPT"),
            phoneContactNameStyle, beatLavender);
        var languageLocked = isRecording || isTranscribing;
        for (var index = 0; index < gameLanguageNames.Length; index++)
            DrawSettingsChoice(SettingsLanguageRect(panel, index),
                gameLanguageNames[index], gameLanguageIndex == index,
                languageLocked);

        DrawPinnedLabel(new Rect(panel.x + 42f, panel.yMax - 62f,
                panel.width - 84f, 32f),
            languageLocked
                ? SettingsText("录音识别结束后才能切换语言",
                    "LANGUAGE IS LOCKED WHILE TRANSCRIBING")
                : SettingsText("设置保存在本机，不需要联网",
                    "SAVED LOCALLY // NO NETWORK REQUIRED"),
            releaseSmallStyle, new Color(.55f, .55f, .66f));

        GUI.color = new Color(0f, 0f, 0f, .15f);
        GUI.DrawTexture(panel, noiseTexture);
        GUI.color = Color.white;

        if (closeHovered) UseHandCursor(close);
        if (volume.Contains(Event.current.mousePosition))
            UseHandCursor(volume);
        if (mute.Contains(Event.current.mousePosition))
            UseHandCursor(mute);
        if (!languageLocked)
            for (var index = 0; index < gameLanguageNames.Length; index++)
                if (SettingsLanguageRect(panel, index)
                    .Contains(Event.current.mousePosition))
                    UseHandCursor(SettingsLanguageRect(panel, index));
    }

    private void DrawSettingsChoice(
        Rect rect, string label, bool selected, bool disabled)
    {
        var hovered = !disabled && rect.Contains(Event.current.mousePosition);
        GUI.color = disabled
            ? new Color(.045f, .045f, .070f)
            : selected
                ? new Color(.12f, .25f, .30f)
                : hovered
                    ? new Color(.20f, .12f, .27f)
                    : new Color(.065f, .055f, .105f);
        GUI.DrawTexture(rect, whiteTexture);
        GUI.color = disabled
            ? new Color(.30f, .29f, .36f)
            : selected ? beatIce : hovered ? beatRose : beatLavender;
        GUI.DrawTexture(new Rect(rect.x, rect.yMax - 3f, rect.width, 3f),
            whiteTexture);
        var labelColor = disabled
            ? new Color(.38f, .37f, .44f)
            : selected ? beatIce : new Color(.86f, .82f, .87f);
        GUI.color = Color.white;
        DrawPinnedLabel(rect, label, phoneNavStyle, labelColor);
        GUI.color = Color.white;
    }

    private static void DrawPinnedLabel(
        Rect rect, string text, GUIStyle sourceStyle, Color textColor)
    {
        var style = new GUIStyle(sourceStyle);
        style.normal.textColor = textColor;
        style.hover.textColor = textColor;
        style.active.textColor = textColor;
        style.focused.textColor = textColor;
        style.onNormal.textColor = textColor;
        style.onHover.textColor = textColor;
        style.onActive.textColor = textColor;
        style.onFocused.textColor = textColor;
        GUI.Label(rect, text, style);
    }

    private void DrawBackground()
    {
        GUI.color = new Color(0.018f, 0.018f, 0.022f);
        GUI.DrawTexture(new Rect(0, 0, 1180, 760), whiteTexture);

        var studioHub = !showingPrologue && stage == Stage.Brief;
        var hardwarePage = !showingPrologue &&
                           (stage == Stage.Beat || stage == Stage.Lyrics ||
                            stage == Stage.Record || stage == Stage.Mix ||
                            stage == Stage.Release ||
                            tutorialRunActive);
        if (studioHub && recordingDeskTexture != null)
        {
            GUI.color = Color.white;
            GUI.DrawTexture(new Rect(0, 0, 1180, 760), recordingDeskTexture, ScaleMode.ScaleToFit);
            GUI.color = new Color(.02f, .008f, .035f, .08f);
            GUI.DrawTexture(new Rect(0, 0, 1180, 760), whiteTexture);
            GUI.color = new Color(0f, 0f, 0f, .11f);
            for (var y = 1; y < 760; y += 4)
                GUI.DrawTexture(new Rect(0, y, 1180, 1), whiteTexture);
            GUI.color = Color.white;
            return;
        }

        if (hardwarePage)
        {
            GUI.color = new Color(.018f, .012f, .034f);
            GUI.DrawTexture(new Rect(0, 0, 1180, 760), whiteTexture);
            if (studioLampGlowTexture != null)
            {
                GUI.color = new Color(.58f, .34f, .78f, .10f);
                GUI.DrawTexture(new Rect(-130f, -100f, 680f, 520f), studioLampGlowTexture);
            }
            GUI.color = new Color(0f, 0f, 0f, .16f);
            for (var y = 1; y < 760; y += 4)
                GUI.DrawTexture(new Rect(0, y, 1180, 1), whiteTexture);
            GUI.color = Color.white;
            return;
        }

        if (showingPrologue)
        {
            GUI.color = new Color(.008f, .005f, .016f);
            GUI.DrawTexture(new Rect(0, 0, 1180, 760), whiteTexture);
            GUI.color = new Color(.34f, .12f, .46f, .12f);
            GUI.DrawTexture(new Rect(0, 0, 1180, 760), noiseTexture);
            GUI.color = Color.white;
            return;
        }

        var beforeBeatDesk = showingPrologue || stage == Stage.Brief;
        if (beforeBeatDesk && recordingDeskTexture != null)
        {
            GUI.color = Color.white;
            GUI.DrawTexture(new Rect(0, 108, 1180, 568), recordingDeskTexture,
                ScaleMode.ScaleAndCrop);
            GUI.color = new Color(.015f, .008f, .025f, showingPrologue ? .28f : .18f);
            GUI.DrawTexture(new Rect(0, 108, 1180, 568), whiteTexture);
        }

        // Y2K 地下杂志式网格与扫描线。
        GUI.color = new Color(0.52f, 0.44f, 0.70f, beforeBeatDesk ? 0.045f : 0.10f);
        for (var x = 22; x < 1180; x += 42)
            GUI.DrawTexture(new Rect(x, 0, 1, 760), whiteTexture);
        for (var y = 18; y < 760; y += 42)
            GUI.DrawTexture(new Rect(0, y, 1180, 1), whiteTexture);
        GUI.color = new Color(0f, 0f, 0f, .18f);
        for (var y = 1; y < 760; y += 4)
            GUI.DrawTexture(new Rect(0, y, 1180, 1), whiteTexture);

        GUI.color = hardwarePage
            ? new Color(.075f, .065f, .145f, .96f)
            : new Color(0.35f, 0.12f, 0.64f, 0.46f);
        GUI.DrawTexture(new Rect(0, 0, 1180, 108), whiteTexture);
        GUI.color = hardwarePage ? new Color(.40f, .88f, .94f, .74f) : new Color(.74f, 1f, .08f, .92f);
        GUI.DrawTexture(new Rect(0, 104, 1180, 4), whiteTexture);
        GUI.color = new Color(1f, 1f, 1f, .055f);
        GUI.DrawTexture(new Rect(0, 0, 1180, 760), noiseTexture);

        if (hardwarePage && studioLampGlowTexture != null)
        {
            GUI.color = new Color(.62f, .38f, .82f, .11f);
            GUI.DrawTexture(new Rect(-100f, -70f, 540f, 390f), studioLampGlowTexture);
            GUI.color = new Color(.28f, .36f, .66f, .055f);
            GUI.DrawTexture(new Rect(220f, 40f, 760f, 560f), studioLampGlowTexture);
        }
        GUI.color = hardwarePage
            ? new Color(.24f, .17f, .34f)
            : warning;
        var edgeWidth = hardwarePage ? 5f : 13f;
        GUI.DrawTexture(new Rect(0, 0, edgeWidth, 760), whiteTexture);
        GUI.DrawTexture(new Rect(1180f - edgeWidth, 0, edgeWidth, 760), whiteTexture);
        GUI.color = Color.white;

        if (hardwarePage)
        {
            var ab = new Rect(18, 676, 52, 25);
            var signal = new Rect(1058, 676, 96, 25);
            DrawPhoneInsetPanel(ab, new Color(.040f, .032f, .052f), false, false);
            DrawPhoneInsetPanel(signal, new Color(.040f, .032f, .052f), false, false);
            GUI.color = beatIce;
            GUI.DrawTexture(new Rect(ab.x + 7f, ab.center.y - 2f, 4f, 4f), whiteTexture);
            GUI.color = beatRose;
            GUI.DrawTexture(new Rect(signal.x + 7f, signal.center.y - 2f, 4f, 4f), whiteTexture);
            GUI.color = Color.white;
            GUI.Label(new Rect(ab.x + 13f, ab.y + 2f, ab.width - 16f, ab.height - 4f),
                "A/B", phoneNavStyle);
            GUI.Label(new Rect(signal.x + 13f, signal.y + 2f, signal.width - 16f, signal.height - 4f),
                "NO SIGNAL", phoneNavStyle);
        }
        else
        {
            GUI.color = acid;
            GUI.DrawTexture(new Rect(18, 676, 42, 25), whiteTexture);
            GUI.DrawTexture(new Rect(1070, 676, 84, 25), whiteTexture);
            GUI.color = Color.black;
            GUI.Label(new Rect(18, 676, 42, 25), "A/B", tagStyle);
            GUI.Label(new Rect(1070, 676, 84, 25), "NO SIGNAL", tagStyle);
            GUI.color = Color.white;
        }
    }

    private void DrawStudioLampFlicker()
    {
        if (studioLampGlowTexture == null) return;

        var power = StudioLampFlickerIntensity();
        var bulbGlow = new Rect(137f, 57f, 104f, 72f);
        var roomGlow = new Rect(102f, 69f, 176f, 228f);

        // 暗下去时只压暗灯泡中心，不会在贴图上留下矩形色块。
        GUI.color = new Color(.008f, .004f, .018f, (1f - power) * .76f);
        GUI.DrawTexture(bulbGlow, studioLampGlowTexture);

        GUI.color = new Color(.73f, .44f, 1f, .11f + power * .26f);
        GUI.DrawTexture(bulbGlow, studioLampGlowTexture);
        GUI.color = new Color(.45f, .25f, .78f, .025f + power * .075f);
        GUI.DrawTexture(roomGlow, studioLampGlowTexture);
        GUI.color = Color.white;
    }

    private static float StudioLampFlickerIntensity()
    {
        var time = Time.unscaledTime;
        var power = .82f + Mathf.Sin(time * 1.37f) * .055f;

        // 偶发的接触不良和一组短促双闪，避免形成规律节拍。
        var noise = Hash01(Mathf.FloorToInt(time * 7.5f) * 37 + 19);
        if (noise < .055f)
            power *= Mathf.Lerp(.18f, .48f, noise / .055f);
        var doubleFlash = Mathf.Repeat(time + 1.3f, 5.8f);
        if (doubleFlash < .065f)
            power *= .12f;
        else if (doubleFlash > .12f && doubleFlash < .19f)
            power *= .34f;

        return Mathf.Clamp01(power);
    }

    private void DrawStudioMusicMeters()
    {
        if (recordingDeskTexture == null) return;

        for (var column = 0; column < studioMeterLevels.Length; column++)
        {
            var activeSegments = Mathf.Clamp(
                Mathf.CeilToInt(studioMeterLevels[column] * studioMeterSegmentSourceY.Length),
                0, studioMeterSegmentSourceY.Length);
            var peakSegment = Mathf.Clamp(
                Mathf.CeilToInt(studioMeterPeaks[column] * studioMeterSegmentSourceY.Length) - 1,
                0, studioMeterSegmentSourceY.Length - 1);

            for (var segment = 0; segment < studioMeterSegmentSourceY.Length; segment++)
            {
                var sourceSlot = new Rect(
                    700f + column * 42f,
                    studioMeterSegmentSourceY[segment],
                    17f, 12f);
                var slot = StudioSourceToGuiRect(sourceSlot);

                // 先压暗原图里固定点亮的灯，再按真实音量逐格重新点亮。
                GUI.color = new Color(.012f, .008f, .020f, .84f);
                GUI.DrawTexture(slot, whiteTexture);

                var lit = segment < activeSegments;
                var peak = segment == peakSegment && studioMeterPeaks[column] > .08f;
                if (!lit && !peak) continue;

                Color led;
                if (segment >= 7)
                    led = new Color(1f, .16f, .45f);
                else if (segment == 6)
                    led = new Color(1f, .42f, .12f);
                else if (segment >= 4)
                    led = new Color(1f, .88f, .08f);
                else
                    led = new Color(.55f, 1f, .08f);

                var pulse = lit ? .78f : .46f;
                GUI.color = new Color(led.r, led.g, led.b, pulse * .18f);
                GUI.DrawTexture(new Rect(slot.x - 2f, slot.y - 2f,
                    slot.width + 4f, slot.height + 4f), whiteTexture);
                GUI.color = new Color(led.r, led.g, led.b, pulse);
                GUI.DrawTexture(slot, whiteTexture);
                GUI.color = new Color(1f, 1f, .82f, lit ? .28f : .12f);
                GUI.DrawTexture(new Rect(slot.x + 2f, slot.y + 1f,
                    Mathf.Max(1f, slot.width - 4f), 1f), whiteTexture);
            }
        }
        GUI.color = Color.white;
    }

    private void DrawStudioDust()
    {
        var time = Time.unscaledTime;
        var lampPower = StudioLampFlickerIntensity();
        for (var i = 0; i < 104; i++)
        {
            var seedX = Hash01(i * 17 + 3);
            var seedY = Hash01(i * 31 + 11);
            var speed = 2.8f + Hash01(i * 43 + 7) * 6.8f;
            var sway = Mathf.Sin(time * (.22f + Hash01(i * 13) * .28f) + i * 1.73f);
            var x = Mathf.Repeat(seedX * 1180f + time * speed + sway * (5f + seedY * 11f), 1180f);
            var y = 48f + Mathf.Repeat(seedY * 664f - time * (1.2f + seedX * 3.1f), 664f);

            var lampDistance = Vector2.Distance(new Vector2(x, y), new Vector2(178f, 180f));
            var lampLight = Mathf.Clamp01(1f - lampDistance / 330f);
            var twinkle = .55f + .45f * Mathf.Sin(time * (.7f + seedY) + i * 2.1f);
            var alpha = (.22f + lampLight * .20f) * Mathf.Lerp(.72f, 1f, twinkle) *
                        Mathf.Lerp(.48f, 1.12f, lampPower);
            var sizeRoll = Hash01(i * 59 + 19);
            var width = sizeRoll > .87f ? 5f : sizeRoll > .45f ? 4f : 3f;
            var height = sizeRoll > .82f ? 2f : 1f;

            var particle = new Rect(Mathf.Round(x), Mathf.Round(y), width, height);
            GUI.color = new Color(.30f, .20f, .46f, alpha * .42f);
            GUI.DrawTexture(new Rect(particle.x - 2f, particle.y - 2f,
                particle.width + 4f, particle.height + 4f), whiteTexture);
            GUI.color = new Color(.96f, .91f, .80f, alpha);
            GUI.DrawTexture(particle, whiteTexture);
        }

        // 灯下额外的一层慢速浮尘，让旧吊灯的光束真正“照出”空气。
        for (var i = 0; i < 14; i++)
        {
            var seedX = Hash01(900 + i * 23);
            var seedY = Hash01(1200 + i * 41);
            var x = 88f + seedX * 260f + Mathf.Sin(time * .35f + i) * 12f;
            var y = 92f + Mathf.Repeat(seedY * 360f - time * (2f + seedX * 2f), 360f);
            var alpha = (.22f + .12f * (.5f + .5f * Mathf.Sin(time * .9f + i * 1.4f))) *
                        Mathf.Lerp(.38f, 1.18f, lampPower);
            GUI.color = new Color(1f, .91f, .72f, alpha);
            GUI.DrawTexture(new Rect(Mathf.Round(x), Mathf.Round(y), i % 4 == 0 ? 4f : 3f, 2f),
                whiteTexture);
        }
        GUI.color = Color.white;
    }

    private static float Hash01(int value)
    {
        var hash = Mathf.Sin(value * 12.9898f + 78.233f) * 43758.5453f;
        return hash - Mathf.Floor(hash);
    }

    private void DrawHeader()
    {
        if (!showingPrologue && (stage == Stage.Beat || tutorialRunActive))
        {
            var header = new Rect(64f, 24f, 1052f, 76f);
            DrawBeatChassisPanel(header, false);
            GUI.color = beatLavender;
            GUI.DrawTexture(new Rect(header.x + 5f, header.y + 5f, 3f, header.height - 10f), whiteTexture);
            GUI.color = Color.white;
            GUI.Label(new Rect(header.x + 28f, header.y + 12f, 390f, 32f),
                stage == Stage.Beat ? "UNDERGO // BEAT LAB" : "UNDERGO // FIRST RELEASE", beatHeaderStyle);
            GUI.Label(new Rect(header.x + 30f, header.y + 45f, 378f, 18f),
                tutorialRunActive
                    ? $"NO.{DisplayPlayerId()} · TUTORIAL {TutorialStepNumber()}/5"
                    : $"NO.{DisplayPlayerId()} · LOCAL SESSION", phoneNavStyle);

            var bpmPanel = new Rect(header.x + 414f, header.y + 13f, 112f, 48f);
            DrawBeatScreenPanel(bpmPanel);
            GUI.Label(new Rect(bpmPanel.x + 8f, bpmPanel.y + 7f, bpmPanel.width - 16f, 18f),
                $"{beatBpms[beatIndex]} BPM", phoneButtonLabelStyle);
            GUI.Label(new Rect(bpmPanel.x + 8f, bpmPanel.y + 26f, bpmPanel.width - 16f, 14f),
                "PATTERN 01", phoneNavStyle);

            var waveform = new Rect(header.x + 538f, header.y + 13f, 246f, 48f);
            DrawBeatScreenPanel(waveform);
            DrawBeatWaveform(waveform);

            var offline = new Rect(header.xMax - 252f, header.y + 13f, 230f, 48f);
            DrawBeatScreenPanel(offline);
            GUI.color = beatRose;
            GUI.DrawTexture(new Rect(offline.x + 13f, offline.y + 18f, 7f, 7f), whiteTexture);
            GUI.color = Color.white;
            GUI.Label(new Rect(offline.x + 28f, offline.y + 7f, 120f, 18f),
                "LOCAL / OFFLINE", phoneButtonLabelStyle);
            DrawMiniStereoMeter(new Rect(offline.x + 150f, offline.y + 9f, 66f, 28f));
            return;
        }

        GUI.Label(new Rect(64, 26, 680, 54), showingPrologue ? LabelName : "SHOW ME THE RAP", titleStyle);
        GUI.Label(new Rect(66, 82, 720, 28),
            showingPrologue ? $"{LabelNameCn} · 03:17 AM // INCOMING CALL" : $"UNDERGO / {DisplayPlayerId()} 的发行事故", subtitleStyle);
        GUI.color = acid;
        GUI.DrawTexture(new Rect(900, 30, 214, 42), whiteTexture);
        GUI.color = Color.black;
        GUI.Label(new Rect(914, 37, 190, 28), "● LOCAL // OFFLINE", tagStyle);
        GUI.color = Color.white;
        GUI.Label(new Rect(902, 76, 214, 22), "REC_0007  00:00:00", smallStyle);
    }

    private void DrawBackButton()
    {
        if (stage == Stage.Brief) return;
        if (stage == Stage.Beat || tutorialRunActive)
        {
            if (DrawBeatHardwareButton(new Rect(16, 34, 42, 42), "<", false))
                NavigateBack();
            GUI.Label(new Rect(10, 78, 58, 20), "ESC", phoneNavStyle);
            return;
        }
        var oldBackground = GUI.backgroundColor;
        GUI.backgroundColor = new Color(.25f, .20f, .32f);
        if (GUI.Button(new Rect(16, 34, 42, 42), "‹", buttonStyle))
            NavigateBack();
        GUI.backgroundColor = oldBackground;
        GUI.Label(new Rect(16, 78, 84, 20), "ESC 返回", smallStyle);
    }

    private void NavigateBack()
    {
        if (phoneOpen || storeOpen || notebookOpen || microphoneInspectOpen)
        {
            phoneOpen = false;
            storeOpen = false;
            notebookOpen = false;
            microphoneInspectOpen = false;
            status = "已关闭当前窗口";
            return;
        }

        if (showingPrologue)
        {
            if (prologuePage > 0)
            {
                prologuePage--;
                prologuePanelRevealAt = Time.unscaledTime;
                if (prologuePage == 1)
                {
                    nextPhoneNotificationPulseAt = Time.unscaledTime;
                    phoneNotificationPulseIndex = 0;
                }
                else if (phoneNotificationSource != null)
                {
                    phoneNotificationSource.Stop();
                }
                status = "已返回上一格开场分镜";
            }
            return;
        }

        if (stage == Stage.Brief) return;
        StopTakePreview();
        switch (stage)
        {
            case Stage.Beat:
                beatSource.Stop();
                padSource.Stop();
                stage = Stage.Brief;
                status = "已回到录音室 · 当前 Beat 草稿仍然保留";
                break;
            case Stage.Lyrics:
                beatSource.Stop();
                stage = Stage.Beat;
                status = "已返回编曲 · 歌词草稿仍然保留";
                break;
            case Stage.Record:
                CancelRecordingForNavigation();
                stage = Stage.Lyrics;
                status = "已返回歌词本 · 已保存的 Take 不会被删除";
                break;
            case Stage.Mix:
                isMixing = false;
                CancelFinalTranscription();
                stage = Stage.Record;
                BeginMicrophoneWarmup();
                status = "已返回录音检查 · Beat、歌词和 Take 均已保留";
                break;
            case Stage.Release:
                releaseGeneration++;
                aiGenerating = false;
                stage = Stage.Mix;
                status = "已返回后期页面 · 发行结果暂时保留";
                break;
        }
    }

    private void CancelRecordingForNavigation()
    {
        isRecording = false;
        isArmingRecording = false;
        StopMicrophoneInput();
        CancelLiveTranscription(false);
        beatSource.Stop();
        vocalSource.Stop();
    }

    private void DrawPrologue()
    {
        GUI.color = new Color(.004f, .003f, .010f);
        GUI.DrawTexture(new Rect(0, 0, 1180, 760), whiteTexture);

        var elapsed = Mathf.Max(0f, Time.unscaledTime - prologuePanelRevealAt);
        if (prologuePage >= 4)
        {
            DrawOpeningIdentityPage(elapsed);
            return;
        }

        var comicRect = new Rect(0f, 0f, 1180f, 664f);
        for (var index = 0; index <= prologuePage && index < 4; index++)
        {
            var panelElapsed = index == prologuePage ? elapsed : 99f;
            var reveal = index == prologuePage
                ? Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / .34f))
                : 1f;
            var panelRect = OpeningPanelRect(index);
            panelRect.x += (1f - reveal) * (index % 2 == 0 ? -46f : 46f);
            panelRect.y += (1f - reveal) * 14f;

            switch (index)
            {
                case 0:
                {
                    var breathe = (Mathf.Sin(Time.unscaledTime * .72f) + 1f) * .8f;
                    var roomRect = new Rect(panelRect.x - breathe, panelRect.y - breathe,
                        panelRect.width + breathe * 2f, panelRect.height + breathe * 2f);
                    DrawOpeningTexture(openingComicPanels[0], roomRect);

                    var flicker = .012f +
                                  Mathf.PerlinNoise(Time.unscaledTime * 3.1f, 2.7f) * .026f;
                    GUI.color = new Color(1f, .12f, .66f, flicker);
                    GUI.DrawTexture(new Rect(panelRect.x + panelRect.width * .60f,
                        panelRect.y + panelRect.height * .04f,
                        panelRect.width * .36f, panelRect.height * .43f), whiteTexture);
                    break;
                }
                case 1:
                {
                    var ringEnvelope = Mathf.Pow(
                        Mathf.Abs(Mathf.Sin(Time.unscaledTime * 14f)), 3f);
                    var shakeX = Mathf.Round(Mathf.Sin(Time.unscaledTime * 48f) *
                                             1.4f * ringEnvelope);
                    var shakeY = Mathf.Round(Mathf.Sin(Time.unscaledTime * 64f) *
                                             .7f * ringEnvelope);
                    var phoneRect = new Rect(panelRect.x + shakeX, panelRect.y + shakeY,
                        panelRect.width, panelRect.height);
                    DrawOpeningTexture(openingComicPanels[1], phoneRect);
                    if (studioLampGlowTexture != null)
                    {
                        // Use a feathered glow instead of a translucent solid
                        // rectangle. The old rectangle exposed a cyan box as
                        // soon as the ringing panel shifted by a few pixels.
                        GUI.color = new Color(.16f, .92f, 1f,
                            .09f + ringEnvelope * .16f);
                        GUI.DrawTexture(new Rect(
                                phoneRect.x + phoneRect.width * .22f,
                                phoneRect.y + phoneRect.height * .08f,
                                phoneRect.width * .60f,
                                phoneRect.height * .78f),
                            studioLampGlowTexture);
                    }
                    break;
                }
                case 2:
                {
                    var talkBob = Mathf.Sin(Time.unscaledTime * 8.5f) * 1.1f;
                    var bossRect = new Rect(panelRect.x, panelRect.y + talkBob,
                        panelRect.width, panelRect.height);
                    DrawOpeningTexture(openingComicPanels[2], bossRect);
                    DrawOpeningBossSpeech(bossRect, panelElapsed);
                    break;
                }
                default:
                    DrawOpeningDoorAnimation(panelRect, panelElapsed);
                    break;
            }

            if (index == prologuePage && reveal < 1f)
            {
                GUI.color = new Color(0f, 0f, 0f, 1f - reveal);
                GUI.DrawTexture(panelRect, whiteTexture);
            }
        }

        GUI.color = new Color(0f, 0f, 0f, .20f);
        GUI.DrawTexture(comicRect, noiseTexture);
        GUI.color = Color.white;

        DrawOpeningProgress();
        if (prologuePage < 4)
        {
            var prompt = prologuePage == 0 ? "点击继续" :
                prologuePage == 1 ? "点击接听" :
                prologuePage == 2 ? "点击前往录音室" : "点击继续";
            GUI.color = new Color(.90f, .88f, .92f,
                .62f + (Mathf.Sin(Time.unscaledTime * 4f) + 1f) * .16f);
            GUI.Label(new Rect(916f, 700f, 210f, 28f), prompt + "  →",
                beatHardwareSmallLabelStyle);
            GUI.color = Color.white;
            var canAdvance = prologuePage < 3 || elapsed >= 1.05f;
            var wasEnabled = GUI.enabled;
            GUI.enabled = wasEnabled && canAdvance;
            var advanceClicked = GUI.Button(new Rect(0f, 0f, 1180f, 760f),
                GUIContent.none, GUIStyle.none);
            GUI.enabled = wasEnabled;
            if (advanceClicked)
                AdvanceOpeningPrologue();
            return;
        }
    }

    private void DrawOpeningIdentityPage(float elapsed)
    {
        var doorTexture = openingComicPanels[3];
        if (doorTexture != null)
        {
            GUI.color = new Color(.72f, .68f, .78f);
            GUI.DrawTextureWithTexCoords(new Rect(0f, 0f, 1180f, 760f),
                doorTexture, new Rect(.5f, 0f, .5f, .5f), true);
        }

        GUI.color = new Color(.004f, .004f, .014f, .58f);
        GUI.DrawTexture(new Rect(0f, 0f, 1180f, 760f), whiteTexture);
        GUI.color = new Color(.002f, .002f, .010f, .62f);
        GUI.DrawTexture(new Rect(0f, 0f, 620f, 760f), whiteTexture);
        GUI.color = new Color(.95f, .12f, .54f,
            .035f + (Mathf.Sin(Time.unscaledTime * 2.7f) + 1f) * .018f);
        GUI.DrawTexture(new Rect(610f, 50f, 550f, 650f), whiteTexture);
        GUI.color = new Color(0f, 0f, 0f, .18f);
        GUI.DrawTexture(new Rect(0f, 0f, 1180f, 760f), noiseTexture);

        var reveal = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / .38f));
        var slide = (1f - reveal) * 34f;

        // Left side keeps the page cinematic and lets the open studio remain visible.
        GUI.color = new Color(.96f, .18f, .58f, reveal);
        GUI.DrawTexture(new Rect(60f - slide, 58f, 8f, 98f), whiteTexture);
        GUI.color = Color.white;
        var eyebrowStyle = new GUIStyle(releaseSmallStyle)
        {
            alignment = TextAnchor.MiddleLeft,
            fontSize = 17,
            fontStyle = FontStyle.Bold,
            clipping = TextClipping.Overflow
        };
        DrawPinnedLabel(new Rect(84f - slide, 56f, 530f, 42f),
            "UNDERGO // NEW ARTIST INTAKE", eyebrowStyle,
            new Color(.92f, .30f, .62f, reveal));
        DrawPinnedLabel(new Rect(84f - slide, 99f, 500f, 38f),
            "SESSION 0007 · LOCAL / OFFLINE", eyebrowStyle,
            new Color(.48f, .87f, 1f, reveal));

        var numberStyle = new GUIStyle(titleStyle)
        {
            alignment = TextAnchor.MiddleLeft,
            fontSize = 72,
            fontStyle = FontStyle.Bold,
            clipping = TextClipping.Overflow,
            wordWrap = false
        };
        var numberRect = new Rect(50f - slide, 126f, 600f, 112f);
        DrawPinnedLabel(new Rect(numberRect.x + 3f, numberRect.y + 2f,
                numberRect.width, numberRect.height),
            "NEW VOICE", numberStyle,
            new Color(.14f, .76f, 1f, .13f * reveal));
        DrawPinnedLabel(numberRect, "NEW VOICE", numberStyle,
            new Color(.98f, .16f, .55f, .43f * reveal));

        var identityTitleStyle = new GUIStyle(titleStyle)
        {
            alignment = TextAnchor.MiddleLeft,
            fontSize = 58,
            fontStyle = FontStyle.Bold,
            wordWrap = true
        };
        identityTitleStyle.normal.textColor = new Color(.97f, .94f, .97f, reveal);
        GUI.Label(new Rect(76f - slide, 214f, 500f, 158f),
            "输入你的名字", identityTitleStyle);

        var subtitleStyle = new GUIStyle(beatSectionTitleStyle)
        {
            alignment = TextAnchor.MiddleLeft,
            fontSize = 26,
            fontStyle = FontStyle.Bold
        };
        subtitleStyle.normal.textColor = new Color(.25f, .88f, 1f, reveal);
        GUI.Label(new Rect(80f - slide, 370f, 480f, 48f),
            "开启地下说唱生涯", subtitleStyle);

        GUI.color = new Color(.60f, .55f, .68f, .72f * reveal);
        GUI.DrawTexture(new Rect(80f - slide, 438f, 408f, 2f), whiteTexture);
        GUI.color = Color.white;
        var copyStyle = new GUIStyle(releaseCommentStyle)
        {
            alignment = TextAnchor.UpperLeft,
            fontSize = 18,
            wordWrap = true
        };
        copyStyle.normal.textColor = new Color(.72f, .68f, .78f, reveal);
        GUI.Label(new Rect(80f - slide, 462f, 430f, 92f),
            "没有艺名就没有记录。\n没有记录，就当今晚什么都没发生。", copyStyle);

        eyebrowStyle.normal.textColor = new Color(.96f, .18f, .58f, reveal);
        GUI.color = Color.white;
        GUI.Label(new Rect(80f - slide, 600f, 260f, 32f),
            "///  SIGN THE NOISE", eyebrowStyle);

        // Right side is an asymmetrical registration terminal instead of a modal box.
        var cardRect = new Rect(646f + slide, 82f, 476f, 596f);
        GUI.color = new Color(.010f, .008f, .026f, .91f * reveal);
        GUI.DrawTexture(cardRect, whiteTexture);
        GUI.color = new Color(.82f, .76f, .84f, .82f * reveal);
        GUI.DrawTexture(new Rect(cardRect.x, cardRect.y, cardRect.width, 2f), whiteTexture);
        GUI.DrawTexture(new Rect(cardRect.x, cardRect.yMax - 2f, cardRect.width, 2f), whiteTexture);
        GUI.DrawTexture(new Rect(cardRect.x, cardRect.y, 2f, cardRect.height), whiteTexture);
        GUI.DrawTexture(new Rect(cardRect.xMax - 2f, cardRect.y, 2f, cardRect.height), whiteTexture);
        GUI.color = new Color(.96f, .18f, .58f, reveal);
        GUI.DrawTexture(new Rect(cardRect.x, cardRect.y, 126f, 8f), whiteTexture);
        GUI.color = new Color(.18f, .84f, 1f, reveal);
        GUI.DrawTexture(new Rect(cardRect.xMax - 88f, cardRect.yMax - 8f, 88f, 8f),
            whiteTexture);
        GUI.color = Color.white;

        var terminalHeaderStyle = new GUIStyle(beatHardwareSmallLabelStyle)
        {
            alignment = TextAnchor.MiddleLeft,
            fontSize = 16,
            clipping = TextClipping.Overflow
        };
        DrawPinnedLabel(new Rect(cardRect.x + 34f, cardRect.y + 26f,
                cardRect.width - 68f, 42f),
            "ARTIST REGISTRATION // 01", terminalHeaderStyle,
            new Color(.90f, .84f, .92f, reveal));
        GUI.color = new Color(.24f, .22f, .31f, reveal);
        GUI.DrawTexture(new Rect(cardRect.x + 34f, cardRect.y + 78f,
            cardRect.width - 68f, 2f), whiteTexture);

        DrawPinnedLabel(new Rect(cardRect.x + 38f, cardRect.y + 106f,
                cardRect.width - 76f, 42f),
            "STAGE NAME / 艺名", terminalHeaderStyle,
            new Color(.26f, .88f, 1f, reveal));

        var playerIdRect = new Rect(cardRect.x + 36f, cardRect.y + 154f,
            cardRect.width - 72f, 68f);
        var playerIdFocused =
            GUI.GetNameOfFocusedControl() == "PlayerIdField";
        var inputAccent = playerIdFocused ? beatIce : beatLavender;
        GUI.color = new Color(inputAccent.r, inputAccent.g, inputAccent.b,
            (playerIdFocused ? .96f : .62f) * reveal);
        GUI.DrawTexture(playerIdRect, whiteTexture);
        GUI.color = new Color(.012f, .010f, .030f, .98f * reveal);
        GUI.DrawTexture(new Rect(playerIdRect.x + 2f, playerIdRect.y + 2f,
            playerIdRect.width - 4f, playerIdRect.height - 4f), whiteTexture);
        GUI.color = new Color(inputAccent.r, inputAccent.g, inputAccent.b,
            (playerIdFocused ? .92f : .48f) * reveal);
        GUI.DrawTexture(new Rect(playerIdRect.x + 2f, playerIdRect.y + 2f,
            6f, playerIdRect.height - 4f), whiteTexture);
        GUI.DrawTexture(new Rect(playerIdRect.x + 12f, playerIdRect.yMax - 7f,
            playerIdRect.width - 24f, 2f), whiteTexture);

        GUI.color = new Color(1f, 1f, 1f, reveal);
        GUI.SetNextControlName("PlayerIdField");
        playerId = GUI.TextField(new Rect(playerIdRect.x + 14f, playerIdRect.y,
            playerIdRect.width - 24f, playerIdRect.height),
            playerId, 18, lyricEditorStyle);
        if (elapsed < .12f)
            GUI.FocusControl("PlayerIdField");
        if (string.IsNullOrEmpty(playerId))
        {
            var placeholderStyle = new GUIStyle(lyricEditorStyle)
            {
                fontSize = 16,
                fontStyle = FontStyle.Normal,
                alignment = TextAnchor.MiddleLeft,
                clipping = TextClipping.Clip,
                wordWrap = false
            };
            DrawPinnedLabel(new Rect(playerIdRect.x + 22f, playerIdRect.y,
                    playerIdRect.width - 40f, playerIdRect.height),
                SettingsText("输入你的艺名…", "TYPE YOUR STAGE NAME…"),
                placeholderStyle,
                new Color(.46f, .52f, .62f, .82f * reveal));
        }
        GUI.color = Color.white;

        var hasName = !string.IsNullOrWhiteSpace(playerId);
        var helperStyle = new GUIStyle(releaseSmallStyle)
        {
            alignment = TextAnchor.MiddleLeft,
            fontSize = 16
        };
        helperStyle.normal.textColor = hasName
            ? new Color(.72f, .68f, .78f, reveal)
            : new Color(.58f, .54f, .64f, reveal);
        GUI.Label(new Rect(cardRect.x + 38f, cardRect.y + 238f,
                cardRect.width - 76f, 30f),
            hasName
                ? $"署名预览  //  {playerId.Trim().ToUpperInvariant()}"
                : "等待输入 · 名字将显示在发行页面和评论区",
            helperStyle);

        GUI.color = new Color(.24f, .22f, .31f, reveal);
        GUI.DrawTexture(new Rect(cardRect.x + 34f, cardRect.y + 292f,
            cardRect.width - 68f, 2f), whiteTexture);
        GUI.color = Color.white;
        DrawPinnedLabel(new Rect(cardRect.x + 38f, cardRect.y + 308f,
                cardRect.width - 76f, 40f),
            "STATUS", terminalHeaderStyle,
            new Color(.56f, .51f, .63f, reveal));
        var statusStyle = new GUIStyle(releaseCommentStyle)
        {
            alignment = TextAnchor.UpperLeft,
            fontSize = 17,
            wordWrap = true
        };
        statusStyle.normal.textColor = new Color(.78f, .73f, .82f, reveal);
        GUI.Label(new Rect(cardRect.x + 38f, cardRect.y + 350f,
                cardRect.width - 76f, 70f),
            hasName
                ? "身份记录完成。\n录音室已经为你解锁。"
                : "身份未登记。\n录音室入口保持锁定。",
            statusStyle);

        var actionRect = new Rect(cardRect.x + 36f, cardRect.y + 468f,
            cardRect.width - 72f, 78f);
        var hovered = hasName && actionRect.Contains(Event.current.mousePosition);
        GUI.color = hasName
            ? (hovered ? beatIce : beatRose)
            : new Color(.17f, .15f, .22f, reveal);
        GUI.DrawTexture(actionRect, whiteTexture);
        GUI.color = new Color(.022f, .016f, .042f, reveal);
        GUI.DrawTexture(new Rect(actionRect.x + 3f, actionRect.y + 3f,
            actionRect.width - 6f, actionRect.height - 6f), whiteTexture);
        GUI.color = Color.white;

        var actionStyle = new GUIStyle(beatHardwareLabelStyle)
        {
            alignment = TextAnchor.MiddleCenter,
            fontSize = 21
        };
        actionStyle.normal.textColor = hasName
            ? new Color(.94f, .90f, .96f, reveal)
            : new Color(.44f, .41f, .49f, reveal);
        GUI.Label(actionRect, "开启地下说唱生涯  →", actionStyle);
        GUI.color = Color.white;
        if (hovered) UseHandCursor(actionRect);

        var wasEnabled = GUI.enabled;
        GUI.enabled = wasEnabled && hasName;
        var startClicked = GUI.Button(actionRect, GUIContent.none, GUIStyle.none);
        GUI.enabled = wasEnabled;
        if (!startClicked) return;

        playerId = playerId.Trim().ToUpperInvariant();
        showingPrologue = false;
        status = $"{playerId} 已进入录音室 · 第一份救命委托已送达";
    }

    private static Rect OpeningPanelRect(int index)
    {
        switch (index)
        {
            case 0: return new Rect(16f, 18f, 676f, 290f);
            case 1: return new Rect(686f, 24f, 478f, 258f);
            case 2: return new Rect(22f, 314f, 626f, 332f);
            default: return new Rect(638f, 288f, 526f, 358f);
        }
    }

    private void DrawOpeningTexture(Texture2D texture, Rect rect)
    {
        if (texture == null) return;
        GUI.color = Color.white;
        GUI.DrawTexture(rect, texture, ScaleMode.StretchToFill, true);
    }

    private void DrawOpeningBossSpeech(Rect panelRect, float elapsed)
    {
        const string speech =
            "你还没喝死啊？\n买家说麦克风可以晚点发货。\n你还能来录一首。";
        var visibleCount = Mathf.Clamp(
            Mathf.FloorToInt(Mathf.Max(0f, elapsed - .18f) / .045f),
            0, speech.Length);
        var visibleSpeech = speech.Substring(0, visibleCount);
        var speechStyle = new GUIStyle(releaseCommentStyle)
        {
            alignment = TextAnchor.MiddleCenter,
            fontSize = Mathf.Max(13, Mathf.RoundToInt(25f * panelRect.width / 1180f)),
            fontStyle = FontStyle.Bold,
            wordWrap = true
        };
        var speechColor = new Color(.055f, .070f, .125f);
        // GUI.Label still switches to its inherited hover state when the
        // full-screen "continue" hotspot is under the pointer. Pin every
        // interaction state to the same ink color so the pale speech bubble
        // cannot wash the dialogue out.
        speechStyle.normal.textColor = speechColor;
        speechStyle.hover.textColor = speechColor;
        speechStyle.active.textColor = speechColor;
        speechStyle.focused.textColor = speechColor;
        speechStyle.onNormal.textColor = speechColor;
        speechStyle.onHover.textColor = speechColor;
        speechStyle.onActive.textColor = speechColor;
        speechStyle.onFocused.textColor = speechColor;
        GUI.Label(new Rect(
            panelRect.x + panelRect.width * (548f / 1180f),
            panelRect.y + panelRect.height * (72f / 664f),
            panelRect.width * (566f / 1180f),
            panelRect.height * (270f / 664f)), visibleSpeech, speechStyle);
    }

    private void DrawOpeningDoorAnimation(Rect rect, float elapsed)
    {
        var texture = openingComicPanels[3];
        if (texture == null) return;
        var frame = elapsed < .24f ? 0 :
            elapsed < .50f ? 1 :
            elapsed < .82f ? 2 : 3;
        Rect uv;
        switch (frame)
        {
            case 0: uv = new Rect(0f, .5f, .5f, .5f); break;
            case 1: uv = new Rect(.5f, .5f, .5f, .5f); break;
            case 2: uv = new Rect(0f, 0f, .5f, .5f); break;
            default: uv = new Rect(.5f, 0f, .5f, .5f); break;
        }

        GUI.color = Color.white;
        GUI.DrawTextureWithTexCoords(rect, texture, uv, true);
        if (frame == 3)
        {
            var pulse = (Mathf.Sin(elapsed * 3.4f) + 1f) * .5f;
            GUI.color = new Color(.18f, .92f, 1f, .012f + pulse * .020f);
            GUI.DrawTexture(new Rect(
                rect.x + rect.width * .46f,
                rect.y + rect.height * .32f,
                rect.width * .30f,
                rect.height * .54f), whiteTexture);
            GUI.color = Color.white;
        }
    }

    private void DrawOpeningProgress()
    {
        GUI.color = new Color(.010f, .008f, .020f, .96f);
        GUI.DrawTexture(new Rect(0f, 664f, 1180f, 96f), whiteTexture);
        for (var index = 0; index < 4; index++)
        {
            GUI.color = index <= prologuePage
                ? (index == prologuePage ? beatIce : beatLavender)
                : new Color(.22f, .20f, .28f);
            GUI.DrawTexture(new Rect(48f + index * 28f, 708f, 16f, 6f), whiteTexture);
        }
        GUI.color = new Color(.56f, .53f, .62f);
        GUI.Label(new Rect(48f, 680f, 220f, 22f),
            $"OPENING // 0{prologuePage + 1}", releaseSmallStyle);
        GUI.color = Color.white;
    }

    private void AdvanceOpeningPrologue()
    {
        if (prologuePage >= 4) return;
        prologuePage++;
        prologuePanelRevealAt = Time.unscaledTime;
        if (prologuePage == 1)
        {
            nextPhoneNotificationPulseAt = Time.unscaledTime;
            phoneNotificationPulseIndex = 0;
            status = "地板上的手机正在响";
        }
        else if (prologuePage == 2)
        {
            if (phoneNotificationSource != null)
                phoneNotificationSource.Stop();
            phoneNotificationSoundActive = false;
            status = "老板正在电话里催你开工";
        }
        else if (prologuePage == 3)
        {
            status = "录音室的门已经打开";
        }
        else
        {
            status = "输入名字 · 开启地下说唱生涯";
        }
    }

    private void DrawComicCaption(Rect rect, string heading, string body, Color accentColor)
    {
        GUI.color = new Color(.006f, .004f, .014f, .88f);
        GUI.DrawTexture(new Rect(rect.x + 5f, rect.y + 6f,
            rect.width, rect.height), whiteTexture);
        GUI.color = new Color(.028f, .020f, .048f, .96f);
        GUI.DrawTexture(rect, whiteTexture);
        GUI.color = accentColor;
        GUI.DrawTexture(new Rect(rect.x, rect.y, 6f, rect.height), whiteTexture);
        GUI.Label(new Rect(rect.x + 18f, rect.y + 10f,
            rect.width - 30f, 32f), heading, subtitleStyle);
        GUI.color = new Color(.91f, .88f, .94f);
        GUI.Label(new Rect(rect.x + 14f, rect.y + 45f,
            rect.width - 28f, rect.height - 54f), body, releaseCommentStyle);
        GUI.color = Color.white;
    }

    private string DisplayPlayerId()
    {
        return string.IsNullOrWhiteSpace(playerId) ? "NEW VOICE" : playerId.Trim().ToUpperInvariant();
    }

    private int TutorialStepNumber()
    {
        switch (stage)
        {
            case Stage.Beat: return 1;
            case Stage.Lyrics: return 2;
            case Stage.Record: return 3;
            case Stage.Mix: return 4;
            case Stage.Release: return 5;
            default: return 1;
        }
    }

    private Rect TutorialContentRect(Rect localRect)
    {
        if (stage == Stage.Beat || stage == Stage.Lyrics ||
            stage == Stage.Record || stage == Stage.Mix ||
            stage == Stage.Release)
            return localRect;
        return new Rect(localRect.x + 64f, localRect.y + 112f,
            localRect.width, localRect.height);
    }

    private void DrawProgress()
    {
        var labels = new[] { "任务", "BEAT", "歌词", "录音", "后期", "发行" };
        if (stage == Stage.Beat || stage == Stage.Lyrics ||
            stage == Stage.Record || stage == Stage.Mix ||
            tutorialRunActive) return;

        for (var i = 0; i < labels.Length; i++)
        {
            var x = 64 + i * 176;
            GUI.color = i <= (int)stage ? acid : new Color(0.24f, 0.23f, 0.30f);
            GUI.DrawTexture(new Rect(x, 124, 154, 5), whiteTexture);
            GUI.color = i == (int)stage ? Color.white : new Color(0.62f, 0.60f, 0.70f);
            GUI.Label(new Rect(x, 132, 154, 20), $"0{i + 1} // {labels[i]}", smallStyle);
        }
        GUI.color = Color.white;
    }

    private void DrawTutorialSpotlight()
    {
        if (!tutorialRunActive || stage == Stage.Brief) return;

        var target = new Rect();
        var heading = "";
        var instruction = "";
        Action action = null;

        switch (stage)
        {
            case Stage.Beat:
                if (!tutorialBeatEdited)
                {
                    target = tutorialBeatKickRect;
                    heading = SettingsText("STEP 1 // 放下一颗鼓点", "STEP 1 // PLACE A KICK");
                    instruction = SettingsText("点击这个暗格。亮起后，这个位置就会发声。",
                        "CLICK THE DARK PAD. A LIT PAD PLAYS ON THAT STEP.");
                    action = () =>
                    {
                        pattern[0, 1] = !pattern[0, 1];
                        tutorialBeatEdited = true;
                        padFlashUntil[0] = Time.unscaledTime + .28f;
                        RebuildBeat(1);
                        status = "教程：已经加入一颗 KICK";
                    };
                }
                else if (!tutorialMelodyTabOpened)
                {
                    target = tutorialMelodyTabRect;
                    heading = SettingsText("STEP 2 // 找到旋律屏幕", "STEP 2 // FIND THE MELODY GRID");
                    instruction = SettingsText("右侧五层不是乐理考试：越高越明亮，越低越深沉。",
                        "NO THEORY TEST: HIGHER ROWS SOUND BRIGHTER, LOWER ROWS SOUND DEEPER.");
                    action = () =>
                    {
                        tutorialMelodyTabOpened = true;
                        status = "教程：MELODY 屏幕已就绪";
                    };
                }
                else if (!tutorialMelodyAdded)
                {
                    target = tutorialMelodyGridRect;
                    heading = SettingsText("STEP 3 // 添加一个旋律音符", "STEP 3 // ADD A MELODY NOTE");
                    instruction = SettingsText("在 AIRY 到 DEEP 之间点击；游戏会自动限制在安全调式内。",
                        "CLICK BETWEEN AIRY AND DEEP. THE GAME KEEPS NOTES IN A SAFE SCALE.");
                    action = () =>
                    {
                        var grid = tutorialMelodyGridRect;
                        var point = Event.current.mousePosition;
                        var melodyStep = Mathf.Clamp(Mathf.FloorToInt(
                            (point.x - grid.x) / Mathf.Max(1f, grid.width) * 16f), 0, 15);
                        var melodyRow = Mathf.Clamp(Mathf.FloorToInt(
                            (point.y - grid.y) / Mathf.Max(1f, grid.height) * 5f), 0, 4);
                        var melodyPitch = 4 - melodyRow;
                        pattern[3, melodyStep] = true;
                        melodyPitches[melodyStep] = melodyPitch;
                        melodyLengths[melodyStep] = Mathf.Min(2, 16 - melodyStep);
                        tutorialMelodyAdded = true;
                        RebuildBeat(melodyStep);
                        status = $"教程：旋律音符已加入第 {melodyStep + 1} 格 · 音高 {melodyPitch + 1}";
                    };
                }
                else if (!tutorialBeatPreviewed)
                {
                    target = tutorialBeatPlayRect;
                    heading = SettingsText("STEP 4 // 听一遍", "STEP 4 // PLAY IT BACK");
                    instruction = SettingsText("点击 PLAY，听鼓点和旋律如何组合。",
                        "PRESS PLAY AND HEAR HOW THE DRUMS AND MELODY FIT TOGETHER.");
                    action = () =>
                    {
                        tutorialBeatPreviewed = true;
                        if (beatSource != null)
                        {
                            beatSource.Stop();
                            beatSource.time = 0f;
                            beatSource.Play();
                        }
                        status = "教程：正在试听 Beat";
                    };
                }
                else
                {
                    target = tutorialBeatSaveRect;
                    heading = SettingsText("STEP 5 // 保存 Beat", "STEP 5 // SAVE THE BEAT");
                    instruction = SettingsText("点击保存。之后再写歌词和录音。",
                        "SAVE IT. LYRICS AND RECORDING COME NEXT.");
                    action = () =>
                    {
                        stage = Stage.Lyrics;
                        status = "教程：Beat 已保存，下一步写几句歌词";
                    };
                }
                break;

            case Stage.Lyrics:
                if (lyricsAiGenerating)
                {
                    target = tutorialLyricsTextRect;
                    heading = SettingsText("厂牌写手 // 正在写新歌词", "LABEL WRITER // WORKING");
                    instruction = SettingsText("根据任务主题和关键词生成中，请稍等。",
                        "GENERATING A DRAFT FROM THE BRIEF AND REQUIRED KEYWORD.");
                }
                else if (!tutorialLyricsGenerated)
                {
                    target = tutorialLyricsGenerateRect;
                    heading = SettingsText("STEP 6 // 准备歌词", "STEP 6 // PREPARE THE LYRICS");
                    instruction = SettingsText("点击后，厂牌写手会根据这次任务写一版新歌词。",
                        "GENERATE A FOUR-LINE DRAFT FROM THIS JOB, OR EDIT IT AFTERWARD.");
                    action = RequestNewLyrics;
                }
                else
                {
                    target = tutorialLyricsContinueRect;
                    heading = SettingsText("STEP 7 // 带上歌词本", "STEP 7 // KEEP THIS DRAFT");
                    instruction = SettingsText("进入录音棚后，歌词仍会留在屏幕上。",
                        "THE LYRICS STAY ON SCREEN WHEN YOU ENTER THE BOOTH.");
                    action = () => EnterRecordingStudio(true);
                }
                break;

            case Stage.Record:
                if (isArmingRecording)
                {
                    target = tutorialRecordStartRect;
                    heading = SettingsText("COUNT-IN // 再按一次取消", "COUNT-IN // PRESS AGAIN TO CANCEL");
                    instruction = SettingsText("三拍后开始录音；如果还没准备好，再按一次按钮。",
                        "RECORDING STARTS AFTER THREE COUNTS. PRESS THE BUTTON AGAIN TO CANCEL.");
                    action = CancelRecordingCountIn;
                }
                else if (isRecording)
                {
                    target = tutorialRecordStartRect;
                    heading = SettingsText("REC // 唱完按 STOP", "REC // PRESS STOP WHEN DONE");
                    instruction = SettingsText("最多录 60 秒，也可以随时点击 STOP 保存 Take。",
                        "RECORD UP TO 60 SECONDS, OR PRESS STOP WHEN YOU ARE DONE.");
                    action = StopRecording;
                }
                else if (vocalClip == null)
                {
                    target = tutorialRecordStartRect;
                    heading = SettingsText("STEP 8 // 开始录音", "STEP 8 // START RECORDING");
                    instruction = SettingsText("点击后先听四拍倒数，再从第一句开始。",
                        "PRESS RECORD, WAIT FOR FOUR COUNTS, THEN START FROM LINE ONE.");
                    action = StartRecording;
                }
                else if (!tutorialTakePreviewed)
                {
                    target = tutorialTakePreviewRect;
                    heading = SettingsText("STEP 9 // 配 Beat 试听", "STEP 9 // PREVIEW THE TAKE");
                    instruction = SettingsText("先听一遍。不满意时以后可以选择重新录制。",
                        "HEAR YOUR VOICE WITH THE BEAT. YOU CAN RETAKE IT LATER.");
                    action = () =>
                    {
                        PlayTakeTogether();
                        tutorialTakePreviewed = true;
                    };
                }
                else
                {
                    target = tutorialTakeUseRect;
                    heading = SettingsText("STEP 10 // 使用这个 Take", "STEP 10 // USE THIS TAKE");
                    instruction = SettingsText("确认后交给厂牌混音师处理。",
                        "CONFIRM IT AND SEND THE TAKE TO THE MIX ENGINEER.");
                    action = StartMix;
                }
                break;

            case Stage.Mix:
                if (isMixing || isTranscribing)
                {
                    target = new Rect(82f, 150f, 1016f, 360f);
                    heading = SettingsText("MIX ROOM // 混音师处理中", "MIX ROOM // PROCESSING");
                    instruction = SettingsText("这里不需要操作，等待进度完成。",
                        "NO INPUT NEEDED. WAIT FOR THE ENGINEER TO FINISH.");
                }
                else
                {
                    target = tutorialMixSubmitRect;
                    heading = SettingsText("STEP 11 // 提交厂牌", "STEP 11 // SUBMIT TO THE LABEL");
                    instruction = SettingsText("混音完成。提交后会得到评分和网友评论。",
                        "SUBMIT THE MIX TO RECEIVE A GRADE, PLAYS, MONEY, AND COMMENTS.");
                    action = () =>
                    {
                        GenerateRelease();
                        stage = Stage.Release;
                        status = "虚拟发行完成：没有任何录音离开你的电脑";
                        BeginReleaseComments();
                    };
                }
                break;

            case Stage.Release:
                if (!ReleaseSequenceComplete())
                {
                    target = TutorialContentRect(ReleasePlateLocalRect());
                    heading = SettingsText("发行中 // 正在结算", "RELEASING // CALCULATING RESULTS");
                    instruction = SettingsText("等级、收益和评价会依次揭晓。按空格可以跳过动画。",
                        "GRADE, REWARDS, AND REACTIONS WILL APPEAR IN ORDER. PRESS SPACE TO SKIP.");
                    break;
                }
                if (aiGenerating || releaseVisibleCommentCount < liveComments.Count ||
                    !tutorialReleaseCommentsAcknowledged)
                {
                    target = TutorialContentRect(
                        ReleasePlateRect(540f, 178f, 865f, 562f));
                    heading = aiGenerating || releaseVisibleCommentCount < liveComments.Count
                        ? SettingsText("STEP 12 // 评论正在出现", "STEP 12 // COMMENTS ARE ARRIVING")
                        : SettingsText("STEP 12 // 看看评论区", "STEP 12 // READ THE COMMENTS");
                    instruction = aiGenerating || releaseVisibleCommentCount < liveComments.Count
                        ? SettingsText("先看看老板和听众怎么说。等回复加载完成后再点击这里。",
                            "READ THE BOSS AND AUDIENCE REACTIONS. WAIT FOR THE REPLIES TO FINISH LOADING.")
                        : SettingsText("滚动可以查看更多回复。看完后点击评论区继续。",
                            "SCROLL FOR MORE REPLIES. CLICK THE COMMENT AREA WHEN YOU ARE DONE READING.");
                    if (!aiGenerating && releaseVisibleCommentCount >= liveComments.Count &&
                        liveComments.Count > 0)
                        action = () => tutorialReleaseCommentsAcknowledged = true;
                }
                else
                {
                    target = tutorialReleaseFinishRect;
                    heading = SettingsText("教程完成 // 继续生涯", "TUTORIAL COMPLETE // START YOUR CAREER");
                    instruction = SettingsText("评论已经看过了。点击后开放完整游戏功能。",
                        "YOU HAVE SEEN THE REACTION. CONTINUE TO UNLOCK THE FULL CAREER.");
                    action = ResetRun;
                }
                break;
        }

        if (target.width < 2f || target.height < 2f) return;
        target = new Rect(target.x - 6f, target.y - 6f,
            target.width + 12f, target.height + 12f);

        // Once RECORD is pressed the waveform, meters and deck must keep moving.
        // A heavy tutorial mask here made the otherwise responsive count-in look
        // like a frozen/black frame, especially on the first take.
        var keepRecordingDeckVisible =
            stage == Stage.Record && (isArmingRecording || isRecording);
        if (!keepRecordingDeckVisible)
        {
            DrawTutorialDimRect(new Rect(0f, 0f, 1180f, Mathf.Max(0f, target.y)));
            DrawTutorialDimRect(new Rect(0f, target.yMax, 1180f,
                Mathf.Max(0f, 760f - target.yMax)));
            DrawTutorialDimRect(new Rect(0f, target.y,
                Mathf.Max(0f, target.x), target.height));
            DrawTutorialDimRect(new Rect(target.xMax, target.y,
                Mathf.Max(0f, 1180f - target.xMax), target.height));
        }

        var pulse = .72f + Mathf.Sin(Time.unscaledTime * 5.5f) * .20f;
        GUI.color = new Color(acid.r, acid.g, acid.b, pulse);
        GUI.DrawTexture(new Rect(target.x, target.y, target.width, 3f), whiteTexture);
        GUI.DrawTexture(new Rect(target.x, target.yMax - 3f, target.width, 3f), whiteTexture);
        GUI.DrawTexture(new Rect(target.x, target.y, 3f, target.height), whiteTexture);
        GUI.DrawTexture(new Rect(target.xMax - 3f, target.y, 3f, target.height), whiteTexture);
        GUI.color = Color.white;

        var bubbleWidth = 430f;
        var bubbleHeight = 82f;
        var bubbleX = Mathf.Clamp(target.center.x - bubbleWidth * .5f, 36f, 1180f - bubbleWidth - 36f);
        var bubbleY = target.yMax + 16f;
        if (bubbleY + bubbleHeight > 690f)
            bubbleY = target.y - bubbleHeight - 16f;
        var bubble = new Rect(bubbleX, bubbleY, bubbleWidth, bubbleHeight);
        DrawPhoneInsetPanel(bubble, new Color(.045f, .030f, .060f), false, false);
        GUI.color = acid;
        GUI.DrawTexture(new Rect(bubble.x + 14f, bubble.y + 16f, 7f, 7f), whiteTexture);
        GUI.color = Color.white;
        GUI.Label(new Rect(bubble.x + 30f, bubble.y + 8f, bubble.width - 44f, 28f),
            heading, phoneContactNameStyle);
        GUI.Label(new Rect(bubble.x + 22f, bubble.y + 36f, bubble.width - 40f, 36f),
            instruction, smallStyle);

        Cursor.SetCursor(null, Vector2.zero, CursorMode.Auto);
        if (action != null)
        {
            UseHandCursor(target);
            var previousEnabled = GUI.enabled;
            GUI.enabled = true;
            if (GUI.Button(target, GUIContent.none, GUIStyle.none))
                action();
            GUI.enabled = previousEnabled;
        }

        var tutorialMaySkip = !isArmingRecording && !isRecording &&
                              (stage != Stage.Release ||
                               tutorialReleaseCommentsAcknowledged);
        if (tutorialMaySkip)
        {
            var skip = new Rect(968f, 704f, 184f, 34f);
            DrawSettingsChoice(skip,
                SettingsText("跳过教程", "SKIP TUTORIAL"), false, false);
            UseHandCursor(skip);
            var previousEnabled = GUI.enabled;
            GUI.enabled = true;
            if (GUI.Button(skip, GUIContent.none, GUIStyle.none))
                CompleteTutorialEarly();
            GUI.enabled = previousEnabled;
        }
    }

    private void CompleteTutorialEarly()
    {
        firstSongTutorialComplete = true;
        tutorialRunActive = false;
        PlayerPrefs.SetInt(TutorialCompletePreference, 1);
        PlayerPrefs.Save();
        status = SettingsText("已跳过新手教程 · 所有操作已解锁",
            "TUTORIAL SKIPPED // ALL CONTROLS UNLOCKED");
    }

    private void DrawTutorialDimRect(Rect rect)
    {
        if (rect.width <= 0f || rect.height <= 0f) return;
        GUI.color = new Color(.002f, .001f, .006f, .82f);
        GUI.DrawTexture(rect, whiteTexture);
        GUI.color = Color.white;
    }

    private void DrawStudioHubInteractables()
    {
        var microphone = new Rect(18, 205, 118, 292);
        var notebook = new Rect(970, 452, 205, 142);
        var blocked = phoneOpen || storeOpen || notebookOpen || microphoneInspectOpen;

        if (!blocked)
        {
            DrawStudioInteractableOutlines(microphone, notebook);
            DrawStudioMixerPads();
            DrawEmbeddedBeatDeskHotspot();
            DrawWorldHotspot(microphone, "麦克风", "录音入口");
            DrawWorldHotspot(notebook, "歌词本", "歌词与旧笔记");
            UseHandCursor(microphone);
            UseHandCursor(notebook);

            if (GUI.Button(microphone,
                    new GUIContent("", "麦克风｜一支已经被挂上二手网站的旧麦克风。"), GUIStyle.none))
            {
                microphoneInspectOpen = true;
                studioDialogueStartedAt = Time.unscaledTime;
                studioDialogueLastVisibleCount = 0;
            }
            if (GUI.Button(notebook,
                    new GUIContent("", "歌词本｜查看当前歌词草稿，以及没人承认是谁写下的旧句子。"), GUIStyle.none))
            {
                notebookOpen = true;
                studioDialogueStartedAt = Time.unscaledTime;
                studioDialogueLastVisibleCount = 0;
            }
        }

        if (notebookOpen)
            DrawStudioNotebook();
        if (microphoneInspectOpen)
            DrawMicrophoneInspection();

        if (!string.IsNullOrEmpty(studioToast) && Time.unscaledTime < studioToastUntil &&
            !phoneOpen && !storeOpen && !notebookOpen && !microphoneInspectOpen)
        {
            var toast = new Rect(330, 650, 520, 48);
            GUI.color = new Color(.035f, .025f, .052f, .94f);
            GUI.DrawTexture(toast, whiteTexture);
            GUI.color = acid;
            GUI.DrawTexture(new Rect(toast.x, toast.y, 5, toast.height), whiteTexture);
            GUI.color = Color.white;
            GUI.Label(new Rect(toast.x + 18, toast.y + 10, toast.width - 30, 30), studioToast, smallStyle);
        }
    }

    private void DrawStudioCareerHud()
    {
        // Keep the label-management readout in the unused top strip so the
        // studio remains the main character and none of its hotspots move.
        var plate = new Rect(10f, 7f, 1098f, 100f);
        var identity = new Rect(88f, 20f, 466f, 61f);
        var audience = new Rect(608f, 20f, 174f, 61f);
        var funds = new Rect(823f, 20f, 221f, 61f);

        if (studioCareerHudPlateTexture != null)
        {
            GUI.color = Color.white;
            GUI.DrawTexture(plate, studioCareerHudPlateTexture,
                ScaleMode.StretchToFill);
        }
        else
        {
            DrawStudioHudModule(identity, beatRose);
            DrawStudioHudModule(audience, acid);
            DrawStudioHudModule(funds, beatIce);
        }

        var labelTitle = CurrentLabelTitle();
        var nextFans = NextLabelTitleFanRequirement();
        GUI.Label(new Rect(identity.x + 10f, identity.y + 3f,
                176f, 15f),
            SettingsText("UNDERGO // 厂牌头衔", "UNDERGO // LABEL TITLE"),
            phoneNavStyle);
        DrawPinnedLabel(new Rect(identity.x + 13f, identity.y + 18f,
                244f, 25f), labelTitle, phoneContactNameStyle, beatRose);

        if (plays <= 0)
        {
            GUI.Label(new Rect(identity.x + 263f, identity.y + 19f,
                    identity.width - 276f, 25f),
                SettingsText("下一头衔：完成首次发行",
                    "NEXT: RELEASE A TRACK"), phoneNavStyle);
        }
        else if (nextFans > 0)
        {
            var progress = Mathf.Clamp01(fans / (float)nextFans);
            var progressRect = new Rect(identity.x + 270f, identity.y + 27f,
                identity.width - 287f, 5f);
            GUI.color = new Color(.10f, .09f, .15f, .95f);
            GUI.DrawTexture(progressRect, whiteTexture);
            GUI.color = new Color(beatRose.r, beatRose.g, beatRose.b, .92f);
            GUI.DrawTexture(new Rect(progressRect.x, progressRect.y,
                progressRect.width * progress, progressRect.height), whiteTexture);
            GUI.color = Color.white;
            GUI.Label(new Rect(progressRect.x, identity.y + 34f,
                    progressRect.width, 13f),
                SettingsText($"下一头衔 {nextFans:N0} 粉丝",
                    $"NEXT TITLE {nextFans:N0} FANS"), phoneNavStyle);
        }
        else
        {
            GUI.Label(new Rect(identity.x + 270f, identity.y + 20f,
                    identity.width - 287f, 22f),
                SettingsText("最高头衔", "MAX TITLE"), phoneNavStyle);
        }

        DrawStudioHudStat(audience,
            SettingsText("粉丝", "FANS"), fans.ToString("N0"), acid);
        DrawStudioHudStat(funds,
            SettingsText("厂牌资金", "LABEL FUNDS"), $"¥ {cash:N0}", beatIce);

        GUI.Label(identity, new GUIContent("", SettingsText(
            "厂牌头衔会随发行和粉丝增长。完成第一次发行即可摆脱“无名厂牌”。",
            "Your label title grows with releases and fans. Ship the first track to leave NO-NAME LABEL behind.")),
            GUIStyle.none);
        GUI.Label(audience, new GUIContent("", SettingsText(
            "粉丝越多，发行后的评论数量和正面评价概率越高。",
            "More fans bring more release comments and a higher chance of support.")),
            GUIStyle.none);
        GUI.Label(funds, new GUIContent("", SettingsText(
            "发行、演出和合作会带来收入；商店与事件会消耗厂牌资金。",
            "Releases, battles and collaborations earn money. Store items and events spend label funds.")),
            GUIStyle.none);
    }

    private void DrawStudioHudModule(Rect rect, Color accentColor)
    {
        GUI.color = new Color(0f, 0f, 0f, .76f);
        GUI.DrawTexture(new Rect(rect.x + 4f, rect.y + 5f,
            rect.width, rect.height), whiteTexture);
        GUI.color = new Color(.19f, .13f, .27f, .96f);
        GUI.DrawTexture(rect, whiteTexture);
        GUI.color = new Color(.012f, .014f, .027f, .97f);
        GUI.DrawTexture(new Rect(rect.x + 3f, rect.y + 3f,
            rect.width - 6f, rect.height - 6f), whiteTexture);
        GUI.color = new Color(accentColor.r, accentColor.g, accentColor.b, .86f);
        GUI.DrawTexture(new Rect(rect.x + 7f, rect.y + 6f, 3f,
            rect.height - 12f), whiteTexture);
        GUI.DrawTexture(new Rect(rect.x + 12f, rect.y + 6f,
            rect.width - 19f, 1f), whiteTexture);
        GUI.color = Color.white;
    }

    private void DrawStudioHudStat(Rect rect, string caption, string value,
        Color accentColor)
    {
        var valueStyle = new GUIStyle(phoneContactNameStyle)
        {
            fontSize = 18,
            alignment = TextAnchor.MiddleCenter,
            normal = { textColor = accentColor }
        };
        GUI.Label(new Rect(rect.x + 8f, rect.y + 5f, rect.width - 16f, 15f),
            caption, phoneNavStyle);
        GUI.Label(new Rect(rect.x + 8f, rect.y + 20f, rect.width - 16f, 28f),
            value, valueStyle);
    }

    private string CurrentLabelTitle()
    {
        if (plays <= 0)
            return SettingsText("无名厂牌", "NO-NAME LABEL");
        if (fans < 25)
            return SettingsText("地下新声", "BASEMENT VOICE");
        if (fans < 100)
            return SettingsText("街区热议", "BLOCK BUZZ");
        if (fans < 500)
            return SettingsText("地下势力", "UNDERGROUND FORCE");
        if (fans < 2000)
            return SettingsText("独立帝国", "INDIE EMPIRE");
        return SettingsText("地下传奇", "UNDERGROUND LEGEND");
    }

    private int NextLabelTitleFanRequirement()
    {
        if (plays <= 0) return 0;
        if (fans < 25) return 25;
        if (fans < 100) return 100;
        if (fans < 500) return 500;
        if (fans < 2000) return 2000;
        return 0;
    }

    private void DrawEmbeddedBeatDeskHotspot()
    {
        // 只让磁带机右下角那颗真实粉色播放键响应，不再移动整块设备。
        var playButton = new Rect(830, 312, 42, 42);
        var hovered = UseHandCursor(playButton);
        var pressed = hovered && Input.GetMouseButton(0) && !beatDeskLaunching;

        if (recordingDeskTexture != null && (pressed || beatDeskLaunching))
            DrawPressedStudioControl(playButton, StudioGuiToSourceRect(playButton));

        GUI.color = Color.white;
        GUI.enabled = !beatDeskLaunching;
        if (GUI.Button(playButton,
                new GUIContent("", "粉色播放键｜点击进入自由编曲。"), GUIStyle.none))
            StartCoroutine(EnterBeatDeskFromButton());
        GUI.enabled = true;
    }

    private IEnumerator EnterBeatDeskFromButton()
    {
        if (beatDeskLaunching) yield break;
        beatDeskLaunching = true;
        status = "磁带机启动中……";
        yield return new WaitForSecondsRealtime(.18f);
        beatDeskLaunching = false;
        EnterBeatWorkspace(false);
    }

    private void DrawStudioMixerPads()
    {
        var padMap = new[] { 0, 1, 2, 3, 0, 2, 1, 3, 0, 2, 1, 3, bassTrackUnlocked ? 4 : 0 };
        for (var i = 0; i < studioPadSourceRects.Length; i++)
        {
            var track = padMap[i];
            var sourcePad = studioPadSourceRects[i];
            var pad = StudioSourceToGuiRect(sourcePad);
            var hovered = UseHandCursor(pad);
            var pressed = hovered && Input.GetMouseButton(0);
            var active = Time.unscaledTime < studioPadActiveUntil[i];

            // 直接重绘原图中的这颗按钮，保留每一颗各自的透视、磨损和边缘。
            if (recordingDeskTexture != null && (pressed || active))
                DrawPressedStudioControl(pad, sourcePad);
            GUI.color = Color.white;
            if (hovered && Event.current.type == EventType.MouseDown && Event.current.button == 0)
            {
                PlayStudioPad(track, i);
                Event.current.Use();
            }
        }
    }

    private void DrawPressedStudioControl(Rect control, Rect sourceControl)
    {
        var uv = new Rect(
            sourceControl.x / recordingDeskTexture.width,
            1f - (sourceControl.y + sourceControl.height) / recordingDeskTexture.height,
            sourceControl.width / recordingDeskTexture.width,
            sourceControl.height / recordingDeskTexture.height);

        GUI.BeginGroup(control);
        GUI.color = new Color(.015f, .01f, .025f, .82f);
        GUI.DrawTexture(new Rect(0f, 0f, control.width, control.height), whiteTexture);

        // 向下移动原按钮本身，并利用 Group 裁切底边，形成沉入面板的感觉。
        GUI.color = new Color(.74f, .72f, .78f);
        GUI.DrawTextureWithTexCoords(new Rect(0f, 2f, control.width, control.height),
            recordingDeskTexture, uv);
        GUI.color = new Color(.01f, .006f, .018f, .52f);
        GUI.DrawTexture(new Rect(1f, 0f, control.width - 2f, 3f), whiteTexture);
        GUI.color = Color.white;
        GUI.EndGroup();
    }

    private Rect StudioSourceToGuiRect(Rect source)
    {
        if (recordingDeskTexture == null) return source;
        var scale = 1180f / recordingDeskTexture.width;
        var top = (760f - recordingDeskTexture.height * scale) * .5f;
        return new Rect(source.x * scale, top + source.y * scale, source.width * scale, source.height * scale);
    }

    private Rect StudioGuiToSourceRect(Rect gui)
    {
        if (recordingDeskTexture == null) return gui;
        var scale = 1180f / recordingDeskTexture.width;
        var top = (760f - recordingDeskTexture.height * scale) * .5f;
        return new Rect(gui.x / scale, (gui.y - top) / scale,
            gui.width / scale, gui.height / scale);
    }

    private bool DrawHubLauncher(Rect rect, int iconRow, string tooltip)
    {
        var hovered = GUI.enabled && UseHandCursor(rect);
        var pressed = hovered && Input.GetMouseButton(0);
        var drawRect = rect;
        if (pressed)
        {
            drawRect.y += 2f;
            drawRect.height -= 2f;
        }

        if (hubLauncherIcons != null)
        {
            var frame = hovered ? 1 : 0;
            var rowY = iconRow == 0 ? .5f : 0f;
            GUI.color = GUI.enabled
                ? (pressed ? new Color(.82f, .82f, .88f) : Color.white)
                : new Color(.4f, .4f, .46f, .7f);
            GUI.DrawTextureWithTexCoords(drawRect, hubLauncherIcons,
                new Rect(frame * .5f, rowY, .5f, .5f));
            GUI.color = Color.white;
        }

        return GUI.Button(rect, new GUIContent("", tooltip), GUIStyle.none);
    }

    private bool UseHandCursor(Rect rect)
    {
        if (!rect.Contains(Event.current.mousePosition)) return false;
        if (handCursorTexture != null)
            Cursor.SetCursor(handCursorTexture, new Vector2(4f, 1f), CursorMode.Auto);
        return true;
    }

    private static Texture2D BuildPixelHandCursor()
    {
        var cursor = new Texture2D(16, 16, TextureFormat.RGBA32, false)
        {
            name = "Studio Pixel Hand Cursor",
            filterMode = FilterMode.Point,
            wrapMode = TextureWrapMode.Clamp
        };
        var pixels = new Color32[16 * 16];
        var shape = new[]
        {
            "....XX..........",
            "...XWWX.........",
            "...XWWX.........",
            "...XWWX.........",
            "...XWWXXXX......",
            "...XWWXWWX......",
            ".XXXWWWWWWXX....",
            "XWWWWWWWWWWX....",
            "XWWWWWWWWWWX....",
            ".XWWWWWWWWWX....",
            ".XWWWWWWWWWX....",
            "..XWWWWWWWWX....",
            "..XWWWWWWWWX....",
            "...XXXXXXXXX....",
            "................",
            "................"
        };
        for (var y = 0; y < shape.Length; y++)
        {
            for (var x = 0; x < shape[y].Length; x++)
            {
                var symbol = shape[y][x];
                pixels[(15 - y) * 16 + x] = symbol == 'X'
                    ? new Color32(20, 12, 28, 255)
                    : symbol == 'W' ? new Color32(245, 238, 255, 255) : new Color32(0, 0, 0, 0);
            }
        }
        cursor.SetPixels32(pixels);
        cursor.Apply(false, false);
        return cursor;
    }

    private static Texture2D BuildStudioLampGlowTexture()
    {
        const int size = 64;
        var texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
        {
            name = "Studio Lamp Pixel Glow",
            filterMode = FilterMode.Point,
            wrapMode = TextureWrapMode.Clamp
        };
        var pixels = new Color32[size * size];
        var center = (size - 1) * .5f;
        for (var y = 0; y < size; y++)
        for (var x = 0; x < size; x++)
        {
            var dx = (x - center) / center;
            var dy = (y - center) / center;
            var distance = Mathf.Sqrt(dx * dx + dy * dy);
            var alpha = Mathf.Pow(Mathf.Clamp01(1f - distance), 2.2f);
            alpha = Mathf.Round(alpha * 12f) / 12f;
            pixels[y * size + x] = new Color32(255, 255, 255,
                (byte)Mathf.RoundToInt(alpha * 255f));
        }
        texture.SetPixels32(pixels);
        texture.Apply(false, false);
        return texture;
    }

    private void PlayStudioPad(int track, int studioPadIndex = -1)
    {
        BuildPadPreviewClips();
        if (padPreviewClips != null && track >= 0 && track < padPreviewClips.Length &&
            padPreviewClips[track] != null)
            padSource.PlayOneShot(padPreviewClips[track], Mathf.Max(.8f, trackVolumes[track]));
        padFlashUntil[track] = Time.unscaledTime + .22f;
        if (studioPadIndex >= 0 && studioPadIndex < studioPadActiveUntil.Length)
            studioPadActiveUntil[studioPadIndex] = Time.unscaledTime + .22f;
        status = $"调音台试玩 // {trackNames[track]} · 不接任务也可以先乱按";
    }

    private void EnterBeatWorkspace(bool officialTask)
    {
        phoneOpen = false;
        freeSessionMode = !officialTask;
        tutorialRunActive =
            EnableTutorialFlow && officialTask && !firstSongTutorialComplete;
        if (tutorialRunActive)
        {
            tutorialBeatEdited = false;
            tutorialMelodyTabOpened = false;
            tutorialMelodyAdded = false;
            tutorialBeatPreviewed = false;
            tutorialLyricsGenerated = false;
            tutorialTakePreviewed = false;
            tutorialReleaseCommentsAcknowledged = false;
        }
        stage = Stage.Beat;
        ResetRhythmSession();
        if (officialTask)
        {
            if (producerCollabActive)
            {
                beatIndex = ProducerCollabBeatIndex;
                ApplyStylePattern(beatIndex);
                RebuildBeat();
                status = $"@808ARCHIVE 合作进行中 · Beat 已锁定为 {beatNames[beatIndex]}";
            }
            else
            {
                ApplyThemeBeat();
                status = $"已匹配 {beatNames[beatIndex]} · 你仍然可以手动换风格";
            }
        }
        else
        {
            RebuildBeat();
            status = "FREE SESSION // 没有甲方，没有必须词，先做点声音";
        }
    }

    private void DrawStudioInteractableOutlines(Rect microphone, Rect notebook)
    {
        if (studioInteractableOutlineTexture == null) return;

        var mouse = Event.current.mousePosition;
        var hovering = microphone.Contains(mouse) || notebook.Contains(mouse);
        var pulse = hovering ? .82f + Mathf.Sin(Time.unscaledTime * 7f) * .18f : .58f;
        GUI.color = new Color(1f, 1f, 1f, pulse);
        GUI.DrawTexture(new Rect(0, 0, 1180, 760), studioInteractableOutlineTexture, ScaleMode.ScaleToFit);
        GUI.color = Color.white;
    }

    private void DrawMicrophoneInspection()
    {
        DrawStudioDialogue(
            "旧麦克风",
            "一支旧得不太行的麦克风。\n二手平台的买家说可以延迟几天发货。\n所以你还可以用它，再发一首歌。",
            true);
    }

    private void DrawWorldHotspot(Rect rect, string title, string hint)
    {
        if (!rect.Contains(Event.current.mousePosition)) return;
        GUI.color = new Color(.025f, .018f, .04f, .92f);
        GUI.DrawTexture(new Rect(rect.x, rect.y - 47, 172, 42), whiteTexture);
        GUI.color = Color.white;
        GUI.DrawTexture(new Rect(rect.x, rect.y - 47, 4, 42), whiteTexture);
        GUI.color = Color.white;
        GUI.Label(new Rect(rect.x + 10, rect.y - 43, 158, 20), title, subtitleStyle);
        GUI.Label(new Rect(rect.x + 10, rect.y - 23, 158, 18), hint, smallStyle);
    }

    private void DrawStudioNotebook()
    {
        DrawStudioDialogue(
            "旧歌词本",
            "纸页上挤着好几种完全不同的字迹。\n大部分都被污渍遮住了。\n只看清一句：UNDERGO, LET'S GO.",
            false);
    }

    private void DrawStudioDialogue(string objectName, string text, bool microphoneDialogue)
    {
        const float charactersPerSecond = 18f;
        var elapsed = Mathf.Max(0f, Time.unscaledTime - studioDialogueStartedAt);
        var visibleCount = Mathf.Clamp(Mathf.FloorToInt(elapsed * charactersPerSecond), 0, text.Length);
        var complete = visibleCount >= text.Length;
        var panel = new Rect(58, 566, 1064, 150);
        UpdateStudioDialogueBlip(text, visibleCount);

        GUI.color = new Color(.01f, .008f, .018f, .98f);
        GUI.DrawTexture(panel, whiteTexture);
        GUI.color = Color.white;
        GUI.DrawTexture(new Rect(panel.x, panel.y, panel.width, 4), whiteTexture);
        GUI.DrawTexture(new Rect(panel.x, panel.yMax - 4, panel.width, 4), whiteTexture);
        GUI.DrawTexture(new Rect(panel.x, panel.y, 4, panel.height), whiteTexture);
        GUI.DrawTexture(new Rect(panel.xMax - 4, panel.y, 4, panel.height), whiteTexture);

        GUI.color = new Color(.72f, .70f, .80f);
        GUI.Label(new Rect(panel.x + 28, panel.y + 14, 250, 24), objectName, smallStyle);
        GUI.color = Color.white;
        GUI.Label(new Rect(panel.x + 34, panel.y + 42, panel.width - 72, 88),
            "＊ " + text.Substring(0, visibleCount), bodyStyle);

        if (complete)
        {
            var blink = Mathf.FloorToInt(Time.unscaledTime * 3f) % 2 == 0;
            if (blink)
                GUI.Label(new Rect(panel.xMax - 48, panel.yMax - 38, 22, 24), "▼", subtitleStyle);
        }

        GUI.color = Color.white;
        if (GUI.Button(panel, GUIContent.none, GUIStyle.none))
        {
            if (!complete)
            {
                studioDialogueStartedAt = Time.unscaledTime - text.Length / charactersPerSecond;
                studioDialogueLastVisibleCount = text.Length;
            }
            else if (microphoneDialogue)
            {
                microphoneInspectOpen = false;
            }
            else
            {
                notebookOpen = false;
            }
        }
    }

    private void UpdateStudioDialogueBlip(string text, int visibleCount)
    {
        if (visibleCount <= studioDialogueLastVisibleCount)
        {
            studioDialogueLastVisibleCount = visibleCount;
            return;
        }

        var character = '\0';
        for (var i = studioDialogueLastVisibleCount; i < visibleCount && i < text.Length; i++)
        {
            if (char.IsLetterOrDigit(text[i]))
                character = text[i];
        }
        studioDialogueLastVisibleCount = visibleCount;

        if (character == '\0' || dialogueSource == null || dialogueBlipClip == null)
            return;

        // 轻微的确定性音高变化，让它像像素角色说话，但不会随机尖叫。
        dialogueSource.pitch = .90f + character % 7 * .025f;
        dialogueSource.PlayOneShot(dialogueBlipClip, .42f);
    }

    private static AudioClip BuildDialogueBlipClip()
    {
        const int sampleRate = 22050;
        var sampleCount = Mathf.RoundToInt(sampleRate * .045f);
        var samples = new float[sampleCount];
        const float frequency = 610f;
        var held = 0f;
        for (var i = 0; i < sampleCount; i++)
        {
            if (i % 3 == 0)
            {
                var phase = i * frequency / sampleRate;
                var square = Mathf.Sin(phase * Mathf.PI * 2f) >= 0f ? 1f : -1f;
                var triangle = 1f - 4f * Mathf.Abs(Mathf.Repeat(phase + .25f, 1f) - .5f);
                held = square * .55f + triangle * .45f;
            }

            var progress = i / (float)sampleCount;
            var attack = Mathf.Clamp01(progress / .08f);
            var decay = Mathf.Pow(1f - progress, 2.4f);
            samples[i] = held * attack * decay * .28f;
        }

        var clip = AudioClip.Create("Studio Dialogue Pixel Blip",
            sampleCount, 1, sampleRate, false);
        clip.SetData(samples, 0);
        return clip;
    }

    private static AudioClip BuildPhoneNotificationClip()
    {
        const int sampleRate = 22050;
        var sampleCount = Mathf.RoundToInt(sampleRate * .24f);
        var samples = new float[sampleCount];
        var held = 0f;
        var filtered = 0f;
        for (var i = 0; i < sampleCount; i++)
        {
            var time = i / (float)sampleRate;
            float localTime;
            float frequency;
            if (time < .078f)
            {
                localTime = time;
                frequency = 520f;
            }
            else if (time >= .108f && time < .196f)
            {
                localTime = time - .108f;
                frequency = 660f;
            }
            else
            {
                samples[i] = 0f;
                continue;
            }

            if (i % 2 == 0)
            {
                var phase = localTime * frequency;
                var sine = Mathf.Sin(phase * Mathf.PI * 2f);
                var triangle = 1f - 4f * Mathf.Abs(Mathf.Repeat(phase + .25f, 1f) - .5f);
                held = sine * .72f + triangle * .28f;
            }
            var duration = frequency < 600f ? .078f : .088f;
            var attack = Mathf.Clamp01(localTime / .014f);
            var decay = Mathf.Pow(Mathf.Clamp01(1f - localTime / duration), 1.65f);
            filtered += (held - filtered) * .16f;
            samples[i] = filtered * attack * decay * .23f;
        }

        var clip = AudioClip.Create("Phone Message Pixel Chime",
            sampleCount, 1, sampleRate, false);
        clip.SetData(samples, 0);
        return clip;
    }

    private static AudioClip BuildReleaseSfxClip(int kind)
    {
        const int sampleRate = 22050;
        var duration = kind == 1 ? .44f : kind == 2 ? .42f : .16f;
        var sampleCount = Mathf.RoundToInt(sampleRate * duration);
        var samples = new float[sampleCount];
        for (var i = 0; i < sampleCount; i++)
        {
            var time = i / (float)sampleRate;
            var progress = i / (float)sampleCount;
            var envelope = Mathf.Clamp01(time / .012f) *
                           Mathf.Pow(1f - progress, kind == 1 ? 1.25f : 2.1f);
            float signal;
            if (kind == 0)
            {
                var phase = time * 760f;
                signal = Mathf.Sin(phase * Mathf.PI * 2f) >= 0f ? .7f : -.7f;
            }
            else if (kind == 1)
            {
                var sweep = Mathf.Lerp(190f, 720f, Mathf.SmoothStep(0f, 1f, progress));
                signal = Mathf.Sin(time * sweep * Mathf.PI * 2f) * .68f +
                         Mathf.Sin(time * sweep * 2f * Mathf.PI * 2f) * .22f;
            }
            else if (kind == 2)
            {
                // Three short metallic strikes: closer to coins landing in a
                // tray than a melodic reward jingle.
                var hit = Mathf.Min(2, Mathf.FloorToInt(time / .13f));
                var local = time - hit * .13f;
                var baseFrequency = 1510f + hit * 185f;
                envelope = local < 0f ? 0f :
                    Mathf.Clamp01(local / .004f) * Mathf.Exp(-local * 25f);
                signal = Mathf.Sin(local * baseFrequency * Mathf.PI * 2f) * .62f +
                         Mathf.Sin(local * baseFrequency * 1.73f * Mathf.PI * 2f) * .26f +
                         Mathf.Sin(local * baseFrequency * 2.41f * Mathf.PI * 2f) * .12f;
            }
            else
            {
                var phase = time * 520f;
                signal = Mathf.Sin(phase * Mathf.PI * 2f) * .82f;
            }
            samples[i] = signal * envelope * .34f;
        }

        var clip = AudioClip.Create($"Release UI SFX {kind}", sampleCount, 1, sampleRate, false);
        clip.SetData(samples, 0);
        return clip;
    }

    private void DrawBrief()
    {
        GUILayout.BeginHorizontal();
        GUILayout.Label("破产倒计时 · 7 DAYS", subtitleStyle);
        GUILayout.FlexibleSpace();
        var old = GUI.color;
        GUI.color = labelHealth < 30 ? warning : acid;
        GUILayout.Label($"厂牌生命 {labelHealth}%　欠租 ¥2,000", subtitleStyle);
        GUI.color = old;
        GUILayout.EndHorizontal();
        GUILayout.Space(18);
        GUILayout.BeginVertical(sceneCardStyle, GUILayout.Height(310));
        GUILayout.Label($"{DisplayPlayerId()}，欢迎来到今天的 UNDERGO。", titleStyle);
        GUILayout.Label(
            "空调依然坏着。财务在计算卖掉饮水机能撑几天，老板正在假装没有看见房东的信息。\n\n" +
            "你的旧手机突然开始震动。看来有人愿意把工作交给一家生命值只剩 18% 的厂牌。",
            bodyStyle);
        GUILayout.Space(14);
        GUILayout.Label("查看右上角手机，读取新的创作委托。", subtitleStyle);
        GUILayout.FlexibleSpace();
        GUILayout.Label($"OFFICE_CAM_02　　第 {8 - daysLeft} 天　　网络状态：蹭到楼上的 Wi-Fi", smallStyle);
        GUILayout.EndVertical();
        GUILayout.Space(22);
        GUILayout.Label("TIP // 手机震动时代表剧情或新的行业事故正在发生。", smallStyle);
    }

    private void DrawPhone()
    {
        if (storeOpen || notebookOpen || microphoneInspectOpen) return;
        var shake = taskUnread && !phoneOpen ? Mathf.Sin(Time.unscaledTime * 38f) * 5f : 0f;
        var launcher = new Rect(1072 + shake, 98, 84, 92);
        if (!phoneOpen && DrawHubLauncher(launcher, 0,
                taskUnread
                    ? "手机｜有一条新的委托消息。"
                    : "手机｜打开通讯录、委托和 SOUNDREIN。"))
        {
            phoneOpen = true;
            taskUnread = false;
            phoneNotificationSoundActive = false;
            if (phoneNotificationSource != null)
                phoneNotificationSource.Stop();
            status = "手机已打开 · UNDERGO 内部通讯";
        }

        if (taskUnread && !phoneOpen)
        {
            GUI.color = warning;
            var badge = new Rect(launcher.center.x + 11f, launcher.y + 4f, 21, 21);
            GUI.DrawTexture(badge, whiteTexture);
            GUI.color = Color.white;
            GUI.Label(new Rect(badge.x, badge.y - 1f, badge.width, badge.height), "1", tagStyle);
        }

        if (!phoneOpen) return;

        GUI.color = new Color(0f, 0f, 0f, .62f);
        GUI.DrawTexture(new Rect(0, 108, 1180, 602), whiteTexture);
        GUI.color = Color.white;

        var showingDesktop = phoneAppPage == 0 && !careerEventPending;
        // Every app lives inside the same physical phone. Previously opening an
        // app swapped to a wide 640 x 620 panel, which made it feel like a web
        // page had replaced the handset.
        var phone = new Rect(395, 24, 390, 710);
        var currentEvent = Event.current;
        if (currentEvent.type == EventType.MouseDown && currentEvent.button == 0 &&
            !phone.Contains(currentEvent.mousePosition))
        {
            phoneOpen = false;
            status = "手机已收起 · 未读消息仍然留在通讯录";
            currentEvent.Use();
            return;
        }

        DrawPhoneFrame(phone);

        if (showingDesktop)
        {
            var screen = new Rect(phone.x + 19, phone.y + 36, phone.width - 38, phone.height - 78);
            if (phoneHomeScreenTexture != null)
            {
                GUI.color = Color.white;
                GUI.DrawTexture(screen, phoneHomeScreenTexture, ScaleMode.ScaleAndCrop);
            }
            DrawPhoneDesktopHotspots(screen);
            GUI.color = new Color(.01f, .008f, .018f, .78f);
            GUI.DrawTexture(new Rect(screen.x, screen.y, screen.width, 26), whiteTexture);
            GUI.color = Color.white;
            GUI.Label(new Rect(screen.x + 12, screen.y + 3, 150, 20), "03:17　● Wi-Fi", smallStyle);
        }
        else
        {
            var appScreen = new Rect(phone.x + 19f, phone.y + 36f,
                phone.width - 38f, phone.height - 78f);
            GUI.color = new Color(.01f, .008f, .016f);
            GUI.DrawTexture(appScreen, whiteTexture);
            GUI.color = new Color(.075f, .042f, .105f);
            GUI.DrawTexture(new Rect(appScreen.x, appScreen.y, appScreen.width, 58f), whiteTexture);
            GUI.color = new Color(.25f, .12f, .34f);
            GUI.DrawTexture(new Rect(appScreen.x, appScreen.y + 54f, appScreen.width, 3f), whiteTexture);
            GUI.color = acid;
            GUI.DrawTexture(new Rect(appScreen.x, appScreen.y + 54f, 48f, 3f), whiteTexture);
            DrawPhoneHeaderGlyph(new Rect(appScreen.x + 14f, appScreen.y + 18f, 14f, 14f));
            GUI.color = Color.white;
            GUI.Label(new Rect(appScreen.x + 38f, appScreen.y + 15f,
                appScreen.width - 124f, 28f), PhoneHeaderTitle(), phoneHeaderStyle);
            GUI.Label(new Rect(appScreen.xMax - 72f, appScreen.y + 15f, 58f, 28f),
                "03:17", phoneNavStyle);
        }
        if (showingDesktop)
        {
            GUI.color = Color.black;
            GUI.DrawTexture(new Rect(phone.center.x - 42, phone.yMax - 21, 84, 5), whiteTexture);
            GUI.color = Color.white;
            return;
        }

        if (careerEventPending)
        {
            DrawCareerEventPhone(phone);
            GUI.color = Color.black;
            GUI.DrawTexture(new Rect(phone.center.x - 42, phone.yMax - 16, 84, 5), whiteTexture);
            GUI.color = Color.white;
            return;
        }

        switch (phoneAppPage)
        {
            case 1: DrawPhoneContacts(phone); break;
            case 2: DrawPhoneJobs(phone); break;
            case 3: DrawSoundrein(phone); break;
            case 4: DrawPhoneContactChat(phone); break;
            case 5: DrawPhoneArchive(phone); break;
            default: DrawPhoneHome(phone); break;
        }
        DrawPhoneDock(phone);
        GUI.color = Color.black;
        GUI.DrawTexture(new Rect(phone.center.x - 42, phone.yMax - 16, 84, 5), whiteTexture);
        GUI.color = Color.white;
    }

    private void DrawPhoneFrame(Rect phone)
    {
        GUI.color = new Color(0f, 0f, 0f, .62f);
        GUI.DrawTexture(new Rect(phone.x - 8f, phone.y + 6f,
            phone.width + 16f, phone.height + 8f), whiteTexture);

        GUI.color = new Color(.035f, .036f, .046f);
        GUI.DrawTexture(phone, whiteTexture);
        GUI.color = new Color(.22f, .22f, .25f);
        GUI.DrawTexture(new Rect(phone.x + 4f, phone.y + 4f,
            phone.width - 8f, phone.height - 8f), whiteTexture);
        GUI.color = new Color(.055f, .052f, .065f);
        GUI.DrawTexture(new Rect(phone.x + 7f, phone.y + 7f,
            phone.width - 14f, phone.height - 14f), whiteTexture);
        GUI.color = new Color(.012f, .011f, .017f);
        GUI.DrawTexture(new Rect(phone.x + 12f, phone.y + 12f,
            phone.width - 24f, phone.height - 24f), whiteTexture);

        GUI.color = new Color(.34f, .33f, .37f);
        GUI.DrawTexture(new Rect(phone.x + 5f, phone.y + 18f, 2f,
            phone.height - 36f), whiteTexture);
        GUI.color = new Color(.018f, .017f, .024f);
        GUI.DrawTexture(new Rect(phone.xMax - 7f, phone.y + 18f, 2f,
            phone.height - 36f), whiteTexture);

        GUI.color = new Color(.13f, .13f, .16f);
        GUI.DrawTexture(new Rect(phone.x - 3f, phone.y + 112f, 4f, 34f), whiteTexture);
        GUI.DrawTexture(new Rect(phone.x - 3f, phone.y + 157f, 4f, 58f), whiteTexture);
        GUI.DrawTexture(new Rect(phone.xMax - 1f, phone.y + 135f, 4f, 62f), whiteTexture);
        GUI.color = Color.white;
    }

    private void DrawPhoneDesktopHotspots(Rect screen)
    {
        var contacts = new Rect(
            screen.x + screen.width * .018f,
            screen.y + screen.height * .145f,
            screen.width * .225f,
            screen.height * .185f);
        var soundrein = new Rect(
            screen.x + screen.width * .255f,
            screen.y + screen.height * .145f,
            screen.width * .225f,
            screen.height * .185f);
        var jobs = new Rect(
            screen.x + screen.width * .745f,
            screen.y + screen.height * .345f,
            screen.width * .235f,
            screen.height * .175f);
        var archive = new Rect(
            screen.x + screen.width * .255f,
            screen.y + screen.height * .545f,
            screen.width * .225f,
            screen.height * .175f);

        DrawContactsAppIcon(contacts);
        DrawDesktopAppHover(contacts);
        DrawDesktopAppHover(soundrein);
        DrawDesktopAppHover(jobs);
        DrawDesktopAppHover(archive);
        DrawDesktopAppLabel(contacts, SettingsText("通讯录", "CONTACTS"));
        DrawDesktopAppLabel(soundrein, "SOUNDREIN");
        DrawDesktopAppLabel(jobs, SettingsText("接单", "JOBS"));
        DrawDesktopAppLabel(archive, SettingsText("作品档案", "ARCHIVE"));

        if (GUI.Button(contacts, new GUIContent("", "通讯录｜查看委托发布人。"), GUIStyle.none))
        {
            contactsUnread = false;
            phoneAppPage = 1;
            selectedPublisher = -1;
            phoneScroll = Vector2.zero;
            status = "通讯录已打开 · 有些号码只在你红了以后才认识你";
        }
        if (GUI.Button(soundrein, new GUIContent("", "SOUNDREIN｜查看歌曲与网友评论。"), GUIStyle.none))
        {
            phoneAppPage = 3;
            phoneScroll = Vector2.zero;
            status = "SOUNDREIN 已打开 · 评论区通常比歌曲更早完成";
        }
        if (GUI.Button(jobs, new GUIContent("", "接单｜只显示尚未完成的创作委托。"),
                GUIStyle.none))
        {
            selectedPublisher = -1;
            phoneAppPage = 2;
            phoneScroll = Vector2.zero;
            status = "接单已打开 · 已完成任务不会再混在这里";
        }
        if (GUI.Button(archive, new GUIContent("", "作品档案｜查看已完成任务并重新录制。"),
                GUIStyle.none))
        {
            phoneAppPage = 5;
            phoneScroll = Vector2.zero;
            status = "作品档案已打开 · 重录会覆盖旧成绩";
        }
    }

    private void DrawContactsAppIcon(Rect contacts)
    {
        if (contactsAppIcon == null) return;

        var shake = contactsUnread
            ? Mathf.Round(Mathf.Sin(Time.unscaledTime * 31f) * 2.5f)
            : 0f;
        var shakingIcon = new Rect(
            contacts.x - 1f + shake,
            contacts.y - 5f,
            contacts.width + 2f,
            contacts.height * .92f);
        GUI.color = Color.white;
        GUI.DrawTexture(shakingIcon, contactsAppIcon, ScaleMode.ScaleToFit);

        if (!contactsUnread) return;
        GUI.color = warning;
        GUI.DrawTexture(new Rect(contacts.xMax - 17f, contacts.y + 3f, 15f, 15f), whiteTexture);
        GUI.color = Color.white;
        GUI.Label(new Rect(contacts.xMax - 17f, contacts.y + 1f, 15f, 17f), "1", tagStyle);
    }

    private void DrawDesktopAppHover(Rect rect)
    {
        if (!rect.Contains(Event.current.mousePosition)) return;
        UseHandCursor(rect);
    }

    private void DrawDesktopAppLabel(Rect rect, string label)
    {
        var labelRect = new Rect(rect.x - 4f, rect.yMax - 21f,
            rect.width + 8f, 20f);
        GUI.color = new Color(.008f, .006f, .014f, .82f);
        GUI.DrawTexture(labelRect, whiteTexture);
        GUI.color = Color.white;
        GUI.Label(labelRect, label, phoneNavStyle);
    }

    private string PhoneHeaderTitle()
    {
        switch (phoneAppPage)
        {
            case 1: return "CONTACTS";
            case 2: return selectedPublisher >= 0 && selectedPublisher < publisherNames.Length
                ? "JOBS // " + publisherNames[selectedPublisher]
                : "JOBS // ALL";
            case 3: return "SOUNDREIN";
            case 4: return selectedPublisher == DissContactIndex
                ? "UNDERGROUND DISS"
                : selectedPublisher >= 0 && selectedPublisher < publisherNames.Length
                    ? publisherNames[selectedPublisher]
                    : "MESSAGES";
            case 5: return SettingsText("作品档案 // 已完成", "ARCHIVE // COMPLETED");
            default: return "UNDERGO // PHONE";
        }
    }

    private void DrawPhoneHeaderGlyph(Rect rect)
    {
        GUI.color = new Color(.02f, .015f, .028f);
        GUI.DrawTexture(new Rect(rect.x + 2f, rect.y + 2f, rect.width, rect.height), whiteTexture);
        GUI.color = new Color(.25f, .13f, .34f);
        GUI.DrawTexture(rect, whiteTexture);
        GUI.color = acid;
        GUI.DrawTexture(new Rect(rect.x + 3f, rect.y + 3f, rect.width - 6f, rect.height - 6f), whiteTexture);
        GUI.color = new Color(.05f, .035f, .07f);
        GUI.DrawTexture(new Rect(rect.x + 6f, rect.y + 3f, 2f, rect.height - 6f), whiteTexture);
        GUI.color = Color.white;
    }

    private Rect DrawPhoneInsetPanel(Rect rect, Color fill, bool hovered, bool pressed)
    {
        var drawn = new Rect(rect.x, rect.y + (pressed ? 1f : 0f), rect.width, rect.height);
        GUI.color = new Color(.005f, .004f, .008f);
        GUI.DrawTexture(new Rect(drawn.x + 2f, drawn.y + 3f, drawn.width, drawn.height), whiteTexture);
        GUI.color = hovered ? new Color(.25f, .13f, .32f) : new Color(.14f, .09f, .19f);
        GUI.DrawTexture(drawn, whiteTexture);
        GUI.color = new Color(.025f, .020f, .034f);
        GUI.DrawTexture(new Rect(drawn.x + 2f, drawn.y + 2f, drawn.width - 4f, drawn.height - 4f), whiteTexture);
        GUI.color = hovered
            ? new Color(fill.r + .025f, fill.g + .018f, fill.b + .032f, fill.a)
            : fill;
        GUI.DrawTexture(new Rect(drawn.x + 3f, drawn.y + 3f, drawn.width - 6f, drawn.height - 6f), whiteTexture);
        GUI.color = new Color(.30f, .16f, .36f, hovered ? .75f : .40f);
        GUI.DrawTexture(new Rect(drawn.x + 3f, drawn.y + 3f, drawn.width - 6f, 1f), whiteTexture);
        GUI.color = Color.white;
        return drawn;
    }

    private bool DrawPhoneActionButton(Rect rect, string label, bool emphasized = false)
    {
        var interactive = GUI.enabled;
        var hovered = interactive && rect.Contains(Event.current.mousePosition);
        var pressed = hovered && Event.current.type == EventType.MouseDown && Event.current.button == 0;
        var fill = interactive
            ? emphasized ? new Color(.13f, .075f, .18f) : new Color(.075f, .050f, .105f)
            : new Color(.035f, .032f, .043f);
        var drawn = DrawPhoneInsetPanel(rect, fill, hovered, pressed);

        GUI.color = interactive
            ? emphasized ? acid : new Color(.58f, .34f, .70f)
            : new Color(.22f, .21f, .25f);
        GUI.DrawTexture(new Rect(drawn.x + 3f, drawn.y + 3f, drawn.width - 6f, 2f), whiteTexture);
        GUI.color = interactive ? Color.white : new Color(.40f, .39f, .44f);
        GUI.Label(new Rect(drawn.x + 8f, drawn.y + 5f, drawn.width - 16f, drawn.height - 10f),
            label, phoneButtonLabelStyle);
        GUI.color = Color.white;

        if (hovered) UseHandCursor(rect);
        return GUI.Button(rect, GUIContent.none, GUIStyle.none);
    }

    private void DrawPhoneHome(Rect phone)
    {
        var contentX = phone.x + 30;
        var contentWidth = phone.width - 60;
        GUI.Label(new Rect(contentX, phone.y + 100, contentWidth, 24),
            $"03:17　蹭网成功　粉丝 {fans}", smallStyle);
        GUI.Label(new Rect(contentX, phone.y + 130, contentWidth, 34),
            $"晚上好，{DisplayPlayerId()}", subtitleStyle);

        var appGap = 14f;
        var appWidth = (contentWidth - appGap * 2f) / 3f;
        DrawPhoneAppIcon(new Rect(contentX, phone.y + 184, appWidth, 112),
            "☎", "通讯录", () =>
            {
                contactsUnread = false;
                phoneAppPage = 1;
            });
        DrawPhoneAppIcon(new Rect(contentX + appWidth + appGap, phone.y + 184, appWidth, 112),
            "▤", "任务", () =>
            {
                selectedPublisher = -1;
                phoneAppPage = 2;
            });
        DrawPhoneAppIcon(new Rect(contentX + (appWidth + appGap) * 2f, phone.y + 184, appWidth, 112),
            "♪", "SOUNDREIN", () => phoneAppPage = 3);

        GUI.color = new Color(.12f, .08f, .18f);
        GUI.DrawTexture(new Rect(contentX, phone.y + 326, contentWidth, 126), whiteTexture);
        GUI.color = acid;
        GUI.DrawTexture(new Rect(contentX, phone.y + 326, 5, 126), whiteTexture);
        GUI.color = Color.white;
        GUI.Label(new Rect(contentX + 20, phone.y + 340, contentWidth - 40, 25), "通知 // CAREER FEED", subtitleStyle);
        var unlockedJobs = AvailableJobCount();
        GUI.Label(new Rect(contentX + 20, phone.y + 376, contentWidth - 40, 58),
            $"当前可选委托：{unlockedJobs}\n下一批联系人会在你稍微像个人物以后出现。", smallStyle);
    }

    private void DrawPhoneAppIcon(Rect rect, string glyph, string label, Action action)
    {
        GUI.color = new Color(.16f, .10f, .25f);
        GUI.DrawTexture(rect, whiteTexture);
        if (rect.Contains(Event.current.mousePosition))
        {
            GUI.color = new Color(.74f, 1f, .08f, .12f);
            GUI.DrawTexture(rect, whiteTexture);
        }
        GUI.color = new Color(.58f, .34f, .72f);
        GUI.DrawTexture(new Rect(rect.x, rect.y, rect.width, 4), whiteTexture);
        GUI.color = acid;
        GUI.Label(new Rect(rect.x + 16, rect.y + 12, rect.width - 32, 46), glyph, titleStyle);
        GUI.color = Color.white;
        GUI.Label(new Rect(rect.x + 14, rect.y + 72, rect.width - 28, 26), label, subtitleStyle);
        if (GUI.Button(rect, GUIContent.none, GUIStyle.none))
        {
            phoneScroll = Vector2.zero;
            action();
        }
    }

    private void DrawPhoneContacts(Rect phone)
    {
        var contentX = phone.x + 30;
        var contentWidth = phone.width - 60;
        GUI.Label(new Rect(contentX, phone.y + 98, contentWidth, 26),
            "消息 // 最近联系", smallStyle);

        var scrollArea = new Rect(contentX, phone.y + 128, contentWidth, 438);
        var viewWidth = contentWidth - 18f;
        var viewHeight = Mathf.Max(scrollArea.height, (publisherNames.Length + 1) * 84f);
        phoneScroll = GUI.BeginScrollView(scrollArea, phoneScroll,
            new Rect(0, 0, viewWidth, viewHeight));
        for (var i = 0; i < publisherNames.Length; i++)
        {
            var unlocked = fans >= publisherFanRequirements[i];
            var row = new Rect(0, i * 84f, viewWidth - 4f, 76f);
            var hovered = unlocked && row.Contains(Event.current.mousePosition);
            var pressed = hovered && Event.current.type == EventType.MouseDown && Event.current.button == 0;
            var drawnRow = DrawPhoneInsetPanel(row,
                unlocked ? new Color(.058f, .042f, .078f) : new Color(.030f, .028f, .037f),
                hovered, pressed);
            GUI.color = unlocked ? new Color(.47f, .26f, .58f) : new Color(.13f, .12f, .15f);
            GUI.DrawTexture(new Rect(drawnRow.x + 3f, drawnRow.y + 3f, 2f,
                drawnRow.height - 6f), whiteTexture);

            var avatar = new Rect(drawnRow.x + 11f, drawnRow.y + 10f, 56f, 56f);
            GUI.color = unlocked ? new Color(.26f, .14f, .31f) : new Color(.09f, .08f, .10f);
            GUI.DrawTexture(new Rect(avatar.x - 2f, avatar.y - 2f,
                avatar.width + 4f, avatar.height + 4f), whiteTexture);
            DrawContactAvatar(avatar, i, unlocked);

            GUI.color = unlocked ? Color.white : new Color(.46f, .44f, .50f);
            GUI.Label(new Rect(drawnRow.x + 78f, drawnRow.y + 7f, drawnRow.width - 148f, 25f),
                unlocked ? publisherNames[i] : "未知联系人", phoneContactNameStyle);
            GUI.Label(new Rect(drawnRow.xMax - 65f, drawnRow.y + 8f, 54f, 22f),
                unlocked ? publisherMessageTimes[i] : "", phoneNavStyle);
            GUI.Label(new Rect(drawnRow.x + 78f, drawnRow.y + 34f, drawnRow.width - 91f, 34f),
                unlocked
                    ? publisherLastMessages[i]
                    : $"名气不足 · 需要 {publisherFanRequirements[i]} 粉丝解锁",
                smallStyle);
            if (unlocked)
            {
                GUI.color = acid;
                GUI.DrawTexture(new Rect(drawnRow.xMax - 12f, drawnRow.y + 36f, 4f, 4f), whiteTexture);
                GUI.color = Color.white;
            }

            GUI.enabled = unlocked;
            if (unlocked)
                UseHandCursor(row);
            if (GUI.Button(row, new GUIContent("", unlocked ? "打开完整聊天" : ""), GUIStyle.none))
            {
                selectedPublisher = i;
                phoneAppPage = 4;
                phoneScroll = Vector2.zero;
            }
            GUI.enabled = true;
        }

        var dissRow = new Rect(0, publisherNames.Length * 84f, viewWidth - 4f, 76f);
        var dissHovered = dissRow.Contains(Event.current.mousePosition);
        var dissPressed = dissHovered && Event.current.type == EventType.MouseDown &&
                          Event.current.button == 0;
        var drawnDissRow = DrawPhoneInsetPanel(dissRow,
            new Color(.072f, .030f, .050f), dissHovered, dissPressed);
        GUI.color = warning;
        GUI.DrawTexture(new Rect(drawnDissRow.x + 3f, drawnDissRow.y + 3f, 2f,
            drawnDissRow.height - 6f), whiteTexture);
        var dissAvatar = new Rect(drawnDissRow.x + 11f, drawnDissRow.y + 10f, 56f, 56f);
        DrawDissAvatar(dissAvatar, false);
        GUI.color = Color.white;
        GUI.Label(new Rect(drawnDissRow.x + 78f, drawnDissRow.y + 7f,
                drawnDissRow.width - 148f, 25f),
            "地下 DISS 战", phoneContactNameStyle);
        GUI.Label(new Rect(drawnDissRow.xMax - 65f, drawnDissRow.y + 8f, 54f, 22f),
            "现在", phoneNavStyle);
        GUI.Label(new Rect(drawnDissRow.x + 78f, drawnDissRow.y + 34f,
                drawnDissRow.width - 91f, 34f),
            "匿名匹配已开启。输赢都算节目效果。", smallStyle);
        GUI.color = warning;
        GUI.DrawTexture(new Rect(drawnDissRow.xMax - 12f, drawnDissRow.y + 36f, 4f, 4f),
            whiteTexture);
        GUI.color = Color.white;
        if (dissHovered) UseHandCursor(dissRow);
        if (GUI.Button(dissRow, new GUIContent("", "打开地下 DISS 战"), GUIStyle.none))
        {
            selectedPublisher = DissContactIndex;
            phoneAppPage = 4;
            phoneScroll = Vector2.zero;
        }
        GUI.EndScrollView();

        GUI.Label(new Rect(contentX, phone.y + 574, contentWidth, 38),
            "联系人会随着名气增加。对方红了以后也可能装作不认识你。", smallStyle);
    }

    private void DrawPhoneContactChat(Rect phone)
    {
        if (selectedPublisher == DissContactIndex)
        {
            DrawDissContactChat(phone);
            return;
        }
        if (selectedPublisher < 0 || selectedPublisher >= publisherNames.Length)
        {
            phoneAppPage = 1;
            return;
        }

        var contentX = phone.x + 30f;
        var contentWidth = phone.width - 60f;
        if (DrawPhoneActionButton(new Rect(contentX, phone.y + 96f, 70f, 30f), "< BACK"))
        {
            phoneAppPage = 1;
            phoneScroll = Vector2.zero;
            return;
        }

        DrawContactAvatar(new Rect(contentX + 80f, phone.y + 94f, 46f, 46f),
            selectedPublisher, true);
        GUI.Label(new Rect(contentX + 136f, phone.y + 92f, contentWidth - 136f, 26f),
            publisherNames[selectedPublisher], phoneContactNameStyle);
        GUI.Label(new Rect(contentX + 136f, phone.y + 116f, contentWidth - 136f, 34f),
            $"{publisherRoles[selectedPublisher]} · {publisherDescriptions[selectedPublisher]}", smallStyle);

        var messages = publisherChatMessages[selectedPublisher];
        var scrollArea = new Rect(contentX, phone.y + 154f, contentWidth, 386f);
        var viewWidth = contentWidth - 18f;
        var viewHeight = Mathf.Max(scrollArea.height, messages.Length * 68f + 18f);
        phoneScroll = GUI.BeginScrollView(scrollArea, phoneScroll,
            new Rect(0, 0, viewWidth, viewHeight));
        for (var i = 0; i < messages.Length; i++)
        {
            var mine = messages[i].StartsWith("ME|", StringComparison.Ordinal);
            var text = messages[i].Substring(messages[i].IndexOf('|') + 1);
            var y = i * 68f + 4f;
            var bubbleWidth = viewWidth - 58f;
            var bubbleX = mine ? viewWidth - bubbleWidth - 6f : 44f;
            var bubble = new Rect(bubbleX, y, bubbleWidth, 56f);

            if (!mine)
                DrawContactAvatar(new Rect(4f, y + 7f, 34f, 34f), selectedPublisher, true);
            GUI.color = mine ? new Color(.28f, .10f, .39f) : new Color(.09f, .07f, .13f);
            GUI.DrawTexture(bubble, whiteTexture);
            GUI.color = mine ? acid : new Color(.53f, .28f, .70f);
            GUI.DrawTexture(new Rect(mine ? bubble.xMax - 3f : bubble.x,
                bubble.y, 3f, bubble.height), whiteTexture);
            GUI.color = Color.white;
            GUI.Label(new Rect(bubble.x + 12f, bubble.y + 7f, bubble.width - 24f, bubble.height - 14f),
                text, smallStyle);
        }
        GUI.EndScrollView();

        var job = LatestAvailableTaskForPublisher(selectedPublisher);
        GUI.enabled = job >= 0;
        var jobLabel = job >= 0
            ? SettingsText($"查看委托 // {BriefTitleAt(job)}  →",
                $"VIEW JOB // {BriefTitleAt(job)}  →")
            : SettingsText("暂时没有新的委托", "NO NEW JOBS YET");
        if (DrawPhoneActionButton(new Rect(contentX, phone.y + 552f, contentWidth, 42f),
                jobLabel, true))
        {
            briefIndex = job;
            phoneAppPage = 2;
            phoneScroll = Vector2.zero;
        }
        GUI.enabled = true;
    }

    private void DrawDissContactChat(Rect phone)
    {
        var contentX = phone.x + 30f;
        var contentWidth = phone.width - 60f;
        if (DrawPhoneActionButton(new Rect(contentX, phone.y + 96f, 70f, 30f), "< BACK"))
        {
            phoneAppPage = 1;
            phoneScroll = Vector2.zero;
            return;
        }

        DrawDissAvatar(new Rect(contentX + 80f, phone.y + 94f, 46f, 46f), false);
        GUI.Label(new Rect(contentX + 136f, phone.y + 92f, contentWidth - 136f, 26f),
            "地下 DISS 战", phoneContactNameStyle);
        GUI.Label(new Rect(contentX + 136f, phone.y + 116f, contentWidth - 136f, 34f),
            "匿名节目组 · 律师暂时在线", smallStyle);

        var messagePanel = new Rect(contentX, phone.y + 158f, contentWidth, 120f);
        DrawPhoneInsetPanel(messagePanel, new Color(.055f, .026f, .045f), false, false);
        GUI.color = warning;
        GUI.DrawTexture(new Rect(messagePanel.x + 3f, messagePanel.y + 3f, 3f,
            messagePanel.height - 6f), whiteTexture);
        GUI.color = Color.white;
        GUI.Label(new Rect(messagePanel.x + 18f, messagePanel.y + 12f,
                messagePanel.width - 36f, 96f),
            "系统：今晚有个自称“北区传说”的人缺对手。\n" +
            "两轮，每轮写 2–4 句。提到他的背景会造成弱点伤害，押韵会形成连击。",
            smallStyle);

        GUI.Label(new Rect(contentX, phone.y + 294f, contentWidth, 24f),
            "对手档案 // 可攻击情报", subtitleStyle);
        for (var i = 0; i < dissWeakPointLabels.Length; i++)
        {
            var dossier = new Rect(contentX, phone.y + 326f + i * 57f, contentWidth, 48f);
            DrawPhoneInsetPanel(dossier, new Color(.035f, .027f, .044f), false, false);
            GUI.color = warning;
            GUI.DrawTexture(new Rect(dossier.x + 12f, dossier.center.y - 3f, 6f, 6f), whiteTexture);
            GUI.color = Color.white;
            GUI.Label(new Rect(dossier.x + 28f, dossier.y + 7f,
                dossier.width - 40f, dossier.height - 12f),
                $"0{i + 1}　{dissWeakPointLabels[i]}", smallStyle);
        }

        if (DrawPhoneActionButton(new Rect(contentX, phone.y + 514f, contentWidth, 48f),
                "接受匹配 // 进入地下擂台 →", true))
            StartDissBattle();
        GUI.Label(new Rect(contentX, phone.y + 570f, contentWidth, 36f),
            "首版支持文字上麦。之后会接入录音 Take 与本地转写。", smallStyle);
    }

    private void DrawDissAvatar(Rect rect, bool player)
    {
        GUI.color = new Color(.018f, .012f, .024f);
        GUI.DrawTexture(rect, whiteTexture);
        GUI.color = player ? new Color(.20f, .10f, .30f) : new Color(.25f, .045f, .085f);
        GUI.DrawTexture(new Rect(rect.x + rect.width * .18f, rect.y + rect.height * .14f,
            rect.width * .64f, rect.height * .62f), whiteTexture);
        GUI.color = new Color(.035f, .025f, .045f);
        GUI.DrawTexture(new Rect(rect.x + rect.width * .10f, rect.y + rect.height * .08f,
            rect.width * .80f, rect.height * .34f), whiteTexture);
        GUI.color = player ? acid : warning;
        GUI.DrawTexture(new Rect(rect.x + rect.width * .30f, rect.y + rect.height * .46f,
            rect.width * .12f, rect.height * .08f), whiteTexture);
        GUI.DrawTexture(new Rect(rect.x + rect.width * .58f, rect.y + rect.height * .46f,
            rect.width * .12f, rect.height * .08f), whiteTexture);
        GUI.color = new Color(.07f, .035f, .08f);
        GUI.DrawTexture(new Rect(rect.x + rect.width * .12f, rect.y + rect.height * .76f,
            rect.width * .76f, rect.height * .18f), whiteTexture);
        GUI.color = Color.white;
    }

    private void StartDissBattle()
    {
        dissBattleGeneration++;
        phoneOpen = false;
        dissBattleOpen = true;
        dissBattleRound = 0;
        dissBattlePhase = 0;
        dissPlayerCrowd = 100;
        dissOpponentCrowd = 100;
        dissBattleBars = "";
        dissBattleLog = "主持人：两轮。谁先解释自己为什么破防，谁输。";
        dissOpponentLastBar = "";
        dissLastDamage = 0;
        dissLastWeakHits = 0;
        dissLastRhymeHits = 0;
        dissPreviewDamage = 0;
        dissPreviewWeakHits = 0;
        dissPreviewRhymeHits = 0;
        dissPreviewOnBeat = 0;
        dissTranscriptReady = false;
        dissTranscriptScroll = Vector2.zero;
        dissPreviousLyricGuide = transcriptionUsesLyricGuide;
        transcriptionUsesLyricGuide = false;
        dissRewardClaimed = false;
        beatSource.Stop();
        BeginMicrophoneWarmup();
        status = "地下 DISS 战已开始 · 本场输赢不影响主线任务";
    }

    private void CloseDissBattle()
    {
        dissBattleGeneration++;
        CancelDissRecording();
        transcriptionUsesLyricGuide = dissPreviousLyricGuide;
        dissBattleOpen = false;
        dissBattlePhase = 0;
        phoneOpen = true;
        phoneAppPage = 1;
        selectedPublisher = DissContactIndex;
        phoneScroll = Vector2.zero;
        status = "已离开地下擂台 · 节目组正在剪掉最危险的部分";
    }

    private void DrawDissBattle()
    {
        if (dissBattleRuntimePlateTexture == null)
        {
            DrawLegacyDissBattle();
            return;
        }

        GUI.color = Color.white;
        GUI.DrawTexture(DissPlateRect(0f, 0f, 1672f, 941f),
            dissBattleRuntimePlateTexture, ScaleMode.StretchToFill);

        var compactHeader = new GUIStyle(phoneContactNameStyle)
        {
            fontSize = 15,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleLeft,
            clipping = TextClipping.Clip,
            wordWrap = false
        };
        var roundStyle = new GUIStyle(compactHeader)
        {
            fontSize = 17,
            alignment = TextAnchor.MiddleCenter,
            normal = { textColor = warning }
        };
        var cyanHeader = new GUIStyle(compactHeader)
        {
            normal = { textColor = beatIce }
        };
        var redHeader = new GUIStyle(compactHeader)
        {
            normal = { textColor = warning }
        };

        GUI.Label(DissPlateRect(1302f, 28f, 236f, 62f),
            dissBattlePhase == 2
                ? SettingsText("结果", "RESULT")
                : $"ROUND {dissBattleRound + 1} / 2", roundStyle);
        GUI.Label(DissPlateRect(328f, 187f, 405f, 45f),
            $"{DisplayPlayerId()} // UNDERGO", cyanHeader);
        GUI.Label(DissPlateRect(1010f, 187f, 424f, 45f),
            SettingsText("LIL HAOV // 北区传说",
                "LIL HAOV // NORTHSIDE LEGEND"), redHeader);

        DrawDissCrowdBar(DissPlateRect(333f, 287f, 365f, 42f),
            dissPlayerCrowd, acid);
        DrawDissCrowdBar(DissPlateRect(1005f, 287f, 360f, 42f),
            dissOpponentCrowd, warning);
        GUI.Label(DissPlateRect(335f, 352f, 360f, 25f),
            SettingsText($"♥ {dissPlayerCrowd:000}　观众支持",
                $"♥ {dissPlayerCrowd:000}  CROWD SUPPORT"), phoneNavStyle);
        GUI.Label(DissPlateRect(1007f, 352f, 356f, 25f),
            SettingsText($"♥ {dissOpponentCrowd:000}　观众支持",
                $"♥ {dissOpponentCrowd:000}  CROWD SUPPORT"), phoneNavStyle);

        var feedStyle = new GUIStyle(smallStyle)
        {
            fontSize = 13,
            normal = { textColor = new Color(.55f, 1f, .38f) },
            wordWrap = true,
            padding = new RectOffset(0, 0, 0, 0)
        };
        var feed = dissBattleLog;
        if (!string.IsNullOrWhiteSpace(dissOpponentLastBar))
            feed += SettingsText($"\n对方：{dissOpponentLastBar}",
                $"\nOPPONENT: {dissOpponentLastBar}");
        GUI.Label(DissPlateRect(446f, 484f, 606f, 92f), feed, feedStyle);

        DrawDissKnifeAnimation();

        if (dissBattlePhase == 0)
            DrawDissRuntimeRecordingDeck();
        else if (dissBattlePhase == 1)
            DrawDissRuntimeProcessing();
        else
            DrawDissRuntimeResult();

        var exit = DissPlateRect(22f, 18f, 205f, 96f);
        GUI.Label(DissPlateRect(66f, 78f, 116f, 22f),
            SettingsText("退出", "EXIT"), phoneNavStyle);
        UseHandCursor(exit);
        if (GUI.Button(exit, new GUIContent("", SettingsText(
                "离开地下擂台", "LEAVE THE UNDERGROUND BATTLE")), GUIStyle.none))
            CloseDissBattle();
        GUI.color = Color.white;
    }

    private static Rect DissPlateRect(float sourceX, float sourceY,
        float sourceWidth, float sourceHeight)
    {
        const float textureWidth = 1672f;
        const float textureHeight = 941f;
        var scale = 1180f / textureWidth;
        var top = (760f - textureHeight * scale) * .5f;
        return new Rect(sourceX * scale, top + sourceY * scale,
            sourceWidth * scale, sourceHeight * scale);
    }

    private void DrawDissRuntimeRecordingDeck()
    {
        var elapsed = isRecording
            ? Mathf.Clamp(Time.time - recordStartedAt, 0f, MaximumRecordingSeconds)
            : vocalClip != null ? Mathf.Min(vocalClip.length, MaximumRecordingSeconds) : 0f;
        var timerStyle = new GUIStyle(subtitleStyle)
        {
            fontSize = 15,
            alignment = TextAnchor.MiddleCenter,
            normal = { textColor = beatIce },
            wordWrap = false
        };
        GUI.Label(DissPlateRect(137f, 827f, 176f, 55f),
            $"{Mathf.FloorToInt(elapsed / 60f):00}:{Mathf.FloorToInt(elapsed % 60f):00} / 01:00",
            timerStyle);

        DrawDissVerticalInputMeter(DissPlateRect(342f, 670f, 38f, 137f));

        var recordButton = DissPlateRect(142f, 653f, 170f, 166f);
        var stopButton = DissPlateRect(315f, 805f, 105f, 94f);
        var retakeButton = DissPlateRect(1000f, 807f, 135f, 100f);
        var submitButton = DissPlateRect(1138f, 805f, 395f, 104f);

        GUI.enabled = !isTranscribing;
        UseHandCursor(recordButton);
        if (GUI.Button(recordButton, new GUIContent("", isRecording
                ? SettingsText("录音中，按 STOP 结束", "RECORDING — PRESS STOP")
                : SettingsText("开始录音", "START RECORDING")), GUIStyle.none))
        {
            if (isArmingRecording)
                CancelRecordingCountIn();
            else if (!isRecording)
                BeginDissRecording();
        }
        GUI.enabled = isRecording || isArmingRecording;
        UseHandCursor(stopButton);
        if (GUI.Button(stopButton, GUIContent.none, GUIStyle.none))
        {
            if (isArmingRecording) CancelRecordingCountIn();
            else StopRecording();
        }

        GUI.enabled = !isRecording && !isArmingRecording && !isTranscribing &&
                      (dissTranscriptReady || vocalClip != null);
        UseHandCursor(retakeButton);
        if (GUI.Button(retakeButton, GUIContent.none, GUIStyle.none))
            ResetDissTake();

        GUI.enabled = dissTranscriptReady && !isRecording &&
                      !isArmingRecording && !isTranscribing;
        UseHandCursor(submitButton);
        if (GUI.Button(submitButton, GUIContent.none, GUIStyle.none))
            ResolvePlayerDiss();
        GUI.enabled = true;

        DrawDissRuntimeTranscript();
        DrawDissRuntimeTargets();
    }

    private void DrawDissRuntimeTranscript()
    {
        var shownTranscript = isRecording
            ? liveTranscript
            : isTranscribing && string.IsNullOrWhiteSpace(dissBattleBars)
                ? liveTranscript
                : dissBattleBars;
        var rows = SplitRecordTranscriptRows(shownTranscript);
        var viewport = DissPlateRect(425f, 657f, 550f, 218f);
        var contentHeight = Mathf.Max(viewport.height, rows.Count * 37f);
        dissTranscriptScroll = GUI.BeginScrollView(viewport, dissTranscriptScroll,
            new Rect(0f, 0f, viewport.width - 17f, contentHeight));
        var transcriptStyle = new GUIStyle(liveTranscriptStyle)
        {
            fontSize = 12,
            wordWrap = true,
            clipping = TextClipping.Clip,
            padding = new RectOffset(8, 8, 2, 1),
            normal = { textColor = new Color(.47f, 1f, .58f) }
        };
        if (rows.Count == 0)
        {
            var empty = isArmingRecording
                ? SettingsText("倒数结束后开始识别……", "TRANSCRIPT STARTS AFTER COUNT-IN...")
                : isRecording
                    ? SettingsText("正在听……", "LISTENING...")
                    : isTranscribing
                        ? SettingsText("正在整理完整唱词……", "PROCESSING FULL TRANSCRIPT...")
                        : SettingsText("按下 RECORD，直接对着麦克风开唱。",
                            "PRESS RECORD AND RAP INTO THE MIC.");
            GUI.Label(new Rect(16f, 12f, viewport.width - 32f, 44f),
                empty, transcriptStyle);
        }
        for (var index = 0; index < rows.Count; index++)
        {
            var row = new Rect(0f, index * 37f, viewport.width - 20f, 34f);
            GUI.color = new Color(.012f, .065f, .058f, .58f);
            GUI.DrawTexture(row, whiteTexture);
            GUI.color = beatIce;
            GUI.Label(new Rect(row.x + 3f, row.y, 30f, row.height),
                $"{index + 1}", phoneNavStyle);
            GUI.color = Color.white;
            GUI.Label(new Rect(row.x + 34f, row.y, row.width - 38f, row.height),
                rows[index], transcriptStyle);
        }
        GUI.EndScrollView();
    }

    private void DrawDissRuntimeTargets()
    {
        var targetLabels = UsesEnglishContent()
            ? new[] { "CHAIN", "NORTHSIDE", "ADS" }
            : new[] { "假链", "南北区", "广告" };
        for (var index = 0; index < 3; index++)
        {
            var chip = DissPlateRect(1000f + index * 154f, 657f, 144f, 58f);
            var hit = DissWeakPointHit(dissBattleBars, index);
            var style = new GUIStyle(phoneNavStyle)
            {
                fontSize = 10,
                fontStyle = FontStyle.Bold,
                normal = { textColor = hit ? acid : new Color(.82f, .71f, .24f) }
            };
            GUI.Label(chip, hit ? $"✓ {targetLabels[index]}" : targetLabels[index], style);
        }

        DrawDissRuntimeScore(DissPlateRect(1000f, 728f, 145f, 68f),
            $"DISS HIT ×{dissPreviewWeakHits}", acid);
        DrawDissRuntimeScore(DissPlateRect(1151f, 728f, 145f, 68f),
            $"RHYME ×{dissPreviewRhymeHits}", new Color(.78f, .58f, 1f));
        DrawDissRuntimeScore(DissPlateRect(1303f, 728f, 145f, 68f),
            $"ON BEAT {dissPreviewOnBeat}%", beatIce);
        DrawDissRuntimeScore(DissPlateRect(1454f, 728f, 100f, 68f),
            $"DMG {dissPreviewDamage:00}", warning);
    }

    private void DrawDissRuntimeScore(Rect rect, string text, Color color)
    {
        var style = new GUIStyle(phoneNavStyle)
        {
            fontSize = 10,
            fontStyle = FontStyle.Bold,
            normal = { textColor = color }
        };
        GUI.Label(rect, text, style);
    }

    private void DrawDissVerticalInputMeter(Rect rect)
    {
        var normalized = isRecording ? Mathf.Clamp01(liveInputLevel * 24f) : 0f;
        GUI.color = normalized > .78f ? warning : acid;
        var height = (rect.height - 6f) * normalized;
        GUI.DrawTexture(new Rect(rect.x + 3f, rect.yMax - 3f - height,
            rect.width - 6f, height), whiteTexture);
        GUI.color = Color.white;
    }

    private void DrawDissRuntimeProcessing()
    {
        var panel = DissPlateRect(425f, 657f, 550f, 218f);
        GUI.color = new Color(.004f, .025f, .025f, .88f);
        GUI.DrawTexture(panel, whiteTexture);
        GUI.color = Color.white;
        GUI.Label(new Rect(panel.x + 20f, panel.y + 24f,
                panel.width - 40f, 52f),
            SettingsText("现场正在结算押韵、弱点命中与踩拍……",
                "CALCULATING RHYMES, DISS TARGETS AND POCKET..."),
            subtitleStyle);
        DrawDissCrowdBar(new Rect(panel.x + 22f, panel.y + 91f,
                panel.width - 44f, 18f),
            Mathf.Clamp(dissLastDamage * 2, 0, 100), warning);
        GUI.Label(new Rect(panel.x + 20f, panel.y + 125f,
                panel.width - 40f, 42f),
            $"DISS HIT ×{dissLastWeakHits}   RHYME ×{dissLastRhymeHits}   DAMAGE {dissLastDamage}",
            smallStyle);
    }

    private void DrawDissRuntimeResult()
    {
        var won = dissOpponentCrowd <= dissPlayerCrowd;
        var panel = DissPlateRect(425f, 657f, 550f, 218f);
        GUI.color = new Color(.004f, .025f, .025f, .90f);
        GUI.DrawTexture(panel, whiteTexture);
        GUI.color = Color.white;
        var resultStyle = new GUIStyle(subtitleStyle)
        {
            alignment = TextAnchor.MiddleCenter,
            normal = { textColor = won ? acid : warning }
        };
        GUI.Label(new Rect(panel.x + 18f, panel.y + 15f,
                panel.width - 36f, 42f),
            won ? SettingsText("你控制了全场", "YOU CONTROLLED THE CROWD")
                : SettingsText("你变成了表情包", "YOU BECAME A REACTION IMAGE"),
            resultStyle);
        GUI.Label(new Rect(panel.x + 24f, panel.y + 64f,
                panel.width - 48f, 78f),
            won
                ? SettingsText("观众开始复读你的 Punchline。对手说自己今天状态不好。",
                    "THE CROWD IS REPEATING YOUR PUNCHLINE. YOUR OPPONENT BLAMES THE ROOM.")
                : SettingsText("你输了对战，但节目切片播放量很高。厂牌决定把失败算宣发。",
                    "YOU LOST THE BATTLE, BUT THE CLIP IS MOVING. THE LABEL CALLS IT MARKETING."),
            smallStyle);

        var returnButton = DissPlateRect(1138f, 805f, 395f, 104f);
        GUI.color = new Color(.10f, .012f, .025f, .90f);
        GUI.DrawTexture(new Rect(returnButton.x + 8f, returnButton.y + 9f,
            returnButton.width - 16f, returnButton.height - 18f), whiteTexture);
        GUI.color = Color.white;
        GUI.Label(returnButton, SettingsText("返回通讯录", "RETURN TO CONTACTS"),
            phoneButtonLabelStyle);
        UseHandCursor(returnButton);
        if (GUI.Button(returnButton, GUIContent.none, GUIStyle.none))
            CloseDissBattle();
    }

    private void DrawLegacyDissBattle()
    {
        GUI.color = new Color(.003f, .002f, .007f, .96f);
        GUI.DrawTexture(new Rect(0f, 0f, 1180f, 760f), whiteTexture);
        GUI.color = new Color(.20f, .055f, .12f);
        GUI.DrawTexture(new Rect(30f, 22f, 1120f, 716f), whiteTexture);
        GUI.color = new Color(.012f, .008f, .018f);
        GUI.DrawTexture(new Rect(35f, 27f, 1110f, 706f), whiteTexture);
        GUI.color = warning;
        GUI.DrawTexture(new Rect(35f, 27f, 1110f, 5f), whiteTexture);
        GUI.color = Color.white;

        GUI.Label(new Rect(62f, 45f, 720f, 44f),
            "UNDERGROUND DISS // CROWD BATTLE", titleStyle);
        GUI.Label(new Rect(850f, 52f, 240f, 30f),
            dissBattlePhase == 2 ? "RESULT" : $"ROUND {dissBattleRound + 1} / 2",
            subtitleStyle);

        var opponentCard = new Rect(670f, 96f, 430f, 154f);
        DrawPhoneInsetPanel(opponentCard, new Color(.070f, .022f, .046f),
            Time.unscaledTime < dissOpponentHitUntil, false);
        DrawDissAvatar(new Rect(opponentCard.x + 314f, opponentCard.y + 17f, 96f, 96f), false);
        GUI.Label(new Rect(opponentCard.x + 20f, opponentCard.y + 14f, 282f, 30f),
            SettingsText("LIL HAOV // 北区传说", "LIL HAOV // NORTHSIDE LEGEND"), subtitleStyle);
        GUI.Label(new Rect(opponentCard.x + 20f, opponentCard.y + 45f, 274f, 22f),
            "CROWD CONTROL", smallStyle);
        DrawDissCrowdBar(new Rect(opponentCard.x + 20f, opponentCard.y + 72f, 274f, 20f),
            dissOpponentCrowd, warning);
        GUI.Label(new Rect(opponentCard.x + 20f, opponentCard.y + 101f, 274f, 22f),
            SettingsText($"{dissOpponentCrowd:000}　假链仍在反光",
                $"{dissOpponentCrowd:000}  CROWD SUPPORT"), phoneNavStyle);

        var playerCard = new Rect(80f, 96f, 430f, 154f);
        DrawPhoneInsetPanel(playerCard, new Color(.045f, .035f, .068f),
            Time.unscaledTime < dissPlayerHitUntil, false);
        DrawDissAvatar(new Rect(playerCard.x + 20f, playerCard.y + 17f, 96f, 96f), true);
        GUI.Label(new Rect(playerCard.x + 132f, playerCard.y + 14f, 278f, 30f),
            $"{DisplayPlayerId()} // UNDERGO", subtitleStyle);
        GUI.Label(new Rect(playerCard.x + 132f, playerCard.y + 45f, 250f, 22f),
            "CROWD CONTROL", smallStyle);
        DrawDissCrowdBar(new Rect(playerCard.x + 132f, playerCard.y + 72f, 274f, 20f),
            dissPlayerCrowd, acid);
        GUI.Label(new Rect(playerCard.x + 132f, playerCard.y + 101f, 274f, 22f),
            SettingsText($"{dissPlayerCrowd:000}　厂牌还没拔网线",
                $"{dissPlayerCrowd:000}  CROWD SUPPORT"), phoneNavStyle);

        GUI.color = new Color(.035f, .018f, .045f);
        GUI.DrawTexture(new Rect(536f, 112f, 108f, 114f), whiteTexture);
        GUI.color = warning;
        var versusStyle = new GUIStyle(titleStyle)
        {
            alignment = TextAnchor.MiddleCenter,
            wordWrap = false,
            clipping = TextClipping.Clip
        };
        GUI.Label(new Rect(536f, 126f, 108f, 60f), "VS", versusStyle);
        DrawDissCrowdBar(new Rect(559f, 197f, 62f, 10f),
            Mathf.RoundToInt((dissPlayerCrowd + 100 - dissOpponentCrowd) * .5f), acid);
        GUI.color = Color.white;

        var logPanel = new Rect(80f, 266f, 1020f, 112f);
        DrawPhoneInsetPanel(logPanel, new Color(.030f, .022f, .040f), false, false);
        GUI.Label(new Rect(logPanel.x + 18f, logPanel.y + 12f, logPanel.width - 36f, 26f),
            dissBattlePhase == 1 ? "DISS BACK // 对方正在组织语言" : "BATTLE FEED",
            subtitleStyle);
        GUI.Label(new Rect(logPanel.x + 18f, logPanel.y + 42f, logPanel.width - 310f, 58f),
            dissBattleLog, bodyStyle);
        if (!string.IsNullOrWhiteSpace(dissOpponentLastBar))
            GUI.Label(new Rect(logPanel.x + 715f, logPanel.y + 40f, 285f, 58f),
                $"对方：{dissOpponentLastBar}", smallStyle);

        DrawDissKnifeAnimation();

        var command = new Rect(70f, 394f, 1040f, 326f);
        DrawPhoneInsetPanel(command, new Color(.022f, .016f, .030f), false, false);
        if (dissBattlePhase == 0)
        {
            DrawDissRecordingDeck(command);
        }
        else if (dissBattlePhase == 1)
        {
            GUI.Label(new Rect(command.x + 28f, command.y + 30f, command.width - 56f, 42f),
                "现场正在结算押韵、背景命中与对方破防程度……", subtitleStyle);
            DrawDissCrowdBar(new Rect(command.x + 28f, command.y + 92f,
                    command.width - 56f, 24f),
                Mathf.Clamp(dissLastDamage * 2, 0, 100), warning);
            GUI.Label(new Rect(command.x + 28f, command.y + 134f, command.width - 56f, 42f),
                $"BACKGROUND HIT ×{dissLastWeakHits}　　RHYME CHAIN ×{dissLastRhymeHits}　　DAMAGE {dissLastDamage}",
                bodyStyle);
        }
        else
        {
            var won = dissOpponentCrowd <= dissPlayerCrowd;
            GUI.Label(new Rect(command.x + 28f, command.y + 26f, command.width - 56f, 50f),
                won ? "YOU CONTROLLED THE CROWD" : "YOU BECAME A REACTION IMAGE",
                titleStyle);
            GUI.Label(new Rect(command.x + 28f, command.y + 86f, command.width - 56f, 48f),
                won
                    ? "观众开始复读你的 Punchline。对手说自己今天状态不好。"
                    : "你输了对战，但节目切片播放量很高。厂牌决定把失败算宣发。",
                bodyStyle);
            if (DrawPhoneActionButton(new Rect(command.x + 28f, command.y + 156f,
                    command.width - 56f, 48f), "返回通讯录 →", true))
                CloseDissBattle();
        }
        GUI.color = Color.white;
    }

    private void DrawDissCrowdBar(Rect rect, int value, Color fill)
    {
        GUI.color = new Color(.006f, .004f, .010f);
        GUI.DrawTexture(new Rect(rect.x - 3f, rect.y - 3f, rect.width + 6f, rect.height + 6f),
            whiteTexture);
        GUI.color = new Color(.12f, .09f, .14f);
        GUI.DrawTexture(rect, whiteTexture);
        GUI.color = fill;
        GUI.DrawTexture(new Rect(rect.x, rect.y, rect.width * Mathf.Clamp01(value / 100f),
            rect.height), whiteTexture);
        GUI.color = Color.white;
    }

    private void DrawDissRecordingDeck(Rect command)
    {
        var title = SettingsText("LIVE DISS // 实时唱词", "LIVE DISS // VOICE TRANSCRIPT");
        GUI.Label(new Rect(command.x + 20f, command.y + 10f, 590f, 28f),
            title, subtitleStyle);
        GUI.Label(new Rect(command.x + 615f, command.y + 10f, 395f, 28f),
            SettingsText("录音 → 识别 → 提交 → 伤害",
                "RECORD → RECOGNIZE → SUBMIT → DAMAGE"), phoneNavStyle);

        var controls = new Rect(command.x + 18f, command.y + 42f, 164f, 238f);
        DrawPhoneInsetPanel(controls, new Color(.030f, .020f, .042f),
            isRecording, false);
        GUI.Label(new Rect(controls.x + 10f, controls.y + 8f, controls.width - 20f, 20f),
            isRecording ? "ON AIR" : microphoneInputPreparing ? "CONNECTING" : "MIC READY",
            phoneNavStyle);
        var elapsed = isRecording
            ? Mathf.Clamp(Time.time - recordStartedAt, 0f, MaximumRecordingSeconds)
            : vocalClip != null ? Mathf.Min(vocalClip.length, MaximumRecordingSeconds) : 0f;
        GUI.Label(new Rect(controls.x + 10f, controls.y + 31f, controls.width - 20f, 27f),
            $"{Mathf.FloorToInt(elapsed / 60f):00}:{Mathf.FloorToInt(elapsed % 60f):00} / 01:00",
            subtitleStyle);
        DrawDissInputMeter(new Rect(controls.x + 16f, controls.y + 64f,
            controls.width - 32f, 14f));

        var recordLabel = isArmingRecording
            ? SettingsText($"取消倒数 {countInBeat}", $"CANCEL {countInBeat}")
            : isRecording ? "STOP" : "RECORD";
        if (DrawPhoneActionButton(new Rect(controls.x + 14f, controls.y + 91f,
                controls.width - 28f, 62f), recordLabel, true))
        {
            if (isArmingRecording)
                CancelRecordingCountIn();
            else if (isRecording)
                StopRecording();
            else if (!isTranscribing)
                BeginDissRecording();
        }

        GUI.enabled = !isRecording && !isArmingRecording && !isTranscribing &&
                      (dissTranscriptReady || vocalClip != null);
        if (DrawPhoneActionButton(new Rect(controls.x + 14f, controls.y + 162f,
                controls.width - 28f, 36f), SettingsText("重录", "RETAKE")))
            ResetDissTake();
        GUI.enabled = true;
        if (DrawPhoneActionButton(new Rect(controls.x + 14f, controls.y + 202f,
                controls.width - 28f, 30f), SettingsText("退出", "EXIT")))
            CloseDissBattle();

        var transcriptPanel = new Rect(command.x + 192f, command.y + 42f, 548f, 238f);
        DrawPhoneInsetPanel(transcriptPanel, new Color(.008f, .025f, .030f), false, false);
        var shownTranscript = isRecording
            ? liveTranscript
            : isTranscribing && string.IsNullOrWhiteSpace(dissBattleBars)
                ? liveTranscript
                : dissBattleBars;
        var rows = SplitRecordTranscriptRows(shownTranscript);
        var viewport = new Rect(transcriptPanel.x + 8f, transcriptPanel.y + 8f,
            transcriptPanel.width - 16f, transcriptPanel.height - 36f);
        var contentHeight = Mathf.Max(viewport.height - 2f, rows.Count * 42f);
        dissTranscriptScroll = GUI.BeginScrollView(viewport, dissTranscriptScroll,
            new Rect(0f, 0f, viewport.width - 18f, contentHeight));
        var rowStyle = new GUIStyle(liveTranscriptStyle)
        {
            fontSize = 14,
            richText = false,
            wordWrap = false,
            clipping = TextClipping.Clip,
            padding = new RectOffset(8, 8, 0, 0)
        };
        if (rows.Count == 0)
        {
            var empty = isArmingRecording
                ? SettingsText("倒数结束后开始识别……", "TRANSCRIPT STARTS AFTER COUNT-IN...")
                : isRecording
                    ? SettingsText("正在听……", "LISTENING...")
                    : isTranscribing
                        ? SettingsText("正在整理完整唱词……", "PROCESSING FULL TRANSCRIPT...")
                        : SettingsText("按下 RECORD，直接对着麦克风开唱。",
                            "PRESS RECORD AND RAP INTO THE MIC.");
            GUI.Label(new Rect(12f, 16f, viewport.width - 42f, 52f), empty, smallStyle);
        }
        for (var index = 0; index < rows.Count; index++)
        {
            var rowRect = new Rect(2f, index * 42f, viewport.width - 24f, 38f);
            GUI.color = index % 2 == 0
                ? new Color(.025f, .075f, .080f, .92f)
                : new Color(.018f, .050f, .060f, .92f);
            GUI.DrawTexture(rowRect, whiteTexture);
            GUI.color = beatIce;
            GUI.Label(new Rect(rowRect.x + 5f, rowRect.y, 30f, rowRect.height),
                $"{index + 1:00}", phoneNavStyle);
            GUI.color = Color.white;
            GUI.Label(new Rect(rowRect.x + 36f, rowRect.y,
                rowRect.width - 82f, rowRect.height), rows[index], rowStyle);
            GUI.Label(new Rect(rowRect.xMax - 43f, rowRect.y,
                38f, rowRect.height), $"{Mathf.Clamp(94 - index * 2, 78, 97)}%", phoneNavStyle);
        }
        GUI.EndScrollView();
        GUI.Label(new Rect(transcriptPanel.x + 10f, transcriptPanel.yMax - 27f,
                transcriptPanel.width - 20f, 20f),
            isTranscribing ? transcriptionStatus : rows.Count > 4
                ? SettingsText($"已保留全部 {rows.Count} 行 · 滚动查看",
                    $"ALL {rows.Count} LINES KEPT · SCROLL TO REVIEW")
                : liveTranscriptionStatus, phoneNavStyle);

        var scorePanel = new Rect(command.x + 750f, command.y + 42f, 272f, 238f);
        DrawPhoneInsetPanel(scorePanel, new Color(.045f, .030f, .020f), false, false);
        GUI.Label(new Rect(scorePanel.x + 10f, scorePanel.y + 7f,
            scorePanel.width - 20f, 22f), SettingsText("DISS 命中点", "DISS TARGETS"),
            phoneNavStyle);
        var targetLabels = UsesEnglishContent()
            ? new[] { "CHAIN", "NORTHSIDE", "ADS" }
            : new[] { "假链", "南北区", "广告" };
        for (var index = 0; index < 3; index++)
        {
            var chip = new Rect(scorePanel.x + 10f + index * 84f,
                scorePanel.y + 33f, 78f, 35f);
            var hit = DissWeakPointHit(dissBattleBars, index);
            GUI.color = hit ? acid : new Color(.16f, .12f, .18f);
            GUI.DrawTexture(chip, whiteTexture);
            GUI.color = hit ? Color.black : new Color(.72f, .66f, .76f);
            GUI.Label(chip, hit ? $"✓ {targetLabels[index]}" : targetLabels[index], phoneNavStyle);
            GUI.color = Color.white;
        }

        DrawDissScoreCell(new Rect(scorePanel.x + 10f, scorePanel.y + 78f, 122f, 39f),
            $"DISS HIT ×{dissPreviewWeakHits}", acid);
        DrawDissScoreCell(new Rect(scorePanel.x + 140f, scorePanel.y + 78f, 122f, 39f),
            $"RHYME ×{dissPreviewRhymeHits}", new Color(.72f, .48f, 1f));
        DrawDissScoreCell(new Rect(scorePanel.x + 10f, scorePanel.y + 124f, 122f, 39f),
            $"ON BEAT {dissPreviewOnBeat}%", beatIce);
        DrawDissScoreCell(new Rect(scorePanel.x + 140f, scorePanel.y + 124f, 122f, 39f),
            $"DMG {dissPreviewDamage:00}", warning);

        GUI.enabled = dissTranscriptReady && !isRecording && !isArmingRecording &&
                      !isTranscribing;
        if (DrawPhoneActionButton(new Rect(scorePanel.x + 10f, scorePanel.y + 176f,
                scorePanel.width - 20f, 52f),
                SettingsText("SUBMIT // 造成伤害", "SUBMIT // DEAL DAMAGE"), true))
            ResolvePlayerDiss();
        GUI.enabled = true;
    }

    private void DrawDissInputMeter(Rect rect)
    {
        GUI.color = new Color(.025f, .018f, .032f);
        GUI.DrawTexture(rect, whiteTexture);
        var normalized = isRecording ? Mathf.Clamp01(liveInputLevel * 24f) : 0f;
        GUI.color = normalized > .75f ? warning : beatIce;
        GUI.DrawTexture(new Rect(rect.x + 2f, rect.y + 2f,
            (rect.width - 4f) * normalized, rect.height - 4f), whiteTexture);
        GUI.color = Color.white;
    }

    private void DrawDissScoreCell(Rect rect, string text, Color accentColor)
    {
        GUI.color = new Color(.018f, .014f, .024f);
        GUI.DrawTexture(rect, whiteTexture);
        GUI.color = accentColor;
        GUI.DrawTexture(new Rect(rect.x, rect.y, 3f, rect.height), whiteTexture);
        GUI.color = Color.white;
        var style = new GUIStyle(phoneNavStyle)
        {
            fontSize = 10,
            fontStyle = FontStyle.Bold,
            normal = { textColor = accentColor }
        };
        GUI.Label(rect, text, style);
    }

    private void BeginDissRecording()
    {
        if (!dissBattleOpen || dissBattlePhase != 0) return;
        ResetDissTake(false);
        StartRecording();
    }

    private void ResetDissTake(bool restartMicrophone = true)
    {
        CancelDissRecording();
        dissBattleBars = "";
        dissTranscriptReady = false;
        dissPreviewDamage = 0;
        dissPreviewWeakHits = 0;
        dissPreviewRhymeHits = 0;
        dissPreviewOnBeat = 0;
        dissTranscriptScroll = Vector2.zero;
        transcribedLyrics = "";
        liveTranscript = "";
        vocalClip = null;
        if (restartMicrophone && dissBattleOpen)
            BeginMicrophoneWarmup();
    }

    private void CancelDissRecording()
    {
        isRecording = false;
        isArmingRecording = false;
        countInBeat = 0;
        beatSource.Stop();
        CancelLiveTranscription(false);
        CancelFinalTranscription();
        StopMicrophoneInput();
    }

    private IEnumerator TranscribeDissVocalRoutine(int generation)
    {
        yield return StartCoroutine(TranscribeVocalRoutine(generation));
        if (!dissBattleOpen || dissBattlePhase != 0 ||
            generation != transcriptionGeneration)
            yield break;
        dissBattleBars = CleanTranscript(!string.IsNullOrWhiteSpace(transcribedLyrics)
            ? transcribedLyrics : liveTranscript);
        if (string.IsNullOrWhiteSpace(dissBattleBars))
        {
            dissTranscriptReady = false;
            dissBattleLog = SettingsText(
                "没有听清唱词。靠近麦克风重录，这一轮不会自动提交。",
                "THE MIC DIDN'T CATCH THAT. RETAKE—NOTHING WAS SUBMITTED.");
            yield break;
        }
        PrepareDissDamagePreview();
        dissTranscriptScroll.y = 100000f;
        dissBattleLog = dissPreviewWeakHits > 0
            ? SettingsText($"已听清。命中 {dissPreviewWeakHits} 个黑料点，提交后结算伤害。",
                $"TRANSCRIPT LOCKED. {dissPreviewWeakHits} DISS TARGETS HIT—READY TO SUBMIT.")
            : SettingsText("唱词已识别。还没踩中档案，但押韵和踩拍仍会造成伤害。",
                "TRANSCRIPT LOCKED. NO TARGET HIT, BUT RHYME AND TIMING STILL DEAL DAMAGE.");
    }

    private void PrepareDissDamagePreview()
    {
        dissPreviewWeakHits = CountDissWeakPointHits(dissBattleBars);
        dissPreviewRhymeHits = Mathf.Clamp(
            FindLikelyRhymeEndings(dissBattleBars).Count / 2, 0, 6);
        var secondsPerSubdivision = 30f / Mathf.Max(1f, beatBpms[beatIndex]);
        var expectedHits = Mathf.Max(1f,
            (vocalClip != null ? vocalClip.length : 8f) / secondsPerSubdivision);
        dissPreviewOnBeat = Mathf.Clamp(
            Mathf.RoundToInt(flowRhythmHits / expectedHits * 100f), 0, 100);
        dissPreviewDamage = Mathf.Clamp(
            6 + dissPreviewWeakHits * 8 + dissPreviewRhymeHits * 4 +
            Mathf.RoundToInt(dissPreviewOnBeat * .08f), 6, 62);
        dissTranscriptReady = true;
    }

    private bool DissWeakPointHit(string bars, int index)
    {
        if (string.IsNullOrWhiteSpace(bars) || index < 0 ||
            index >= dissWeakPointTerms.Length) return false;
        foreach (var term in dissWeakPointTerms[index])
            if (bars.IndexOf(term, StringComparison.OrdinalIgnoreCase) >= 0)
                return true;
        return false;
    }

    private void ResolvePlayerDiss()
    {
        if (dissBattlePhase != 0 || !dissTranscriptReady ||
            string.IsNullOrWhiteSpace(dissBattleBars)) return;
        dissLastWeakHits = dissPreviewWeakHits;
        dissLastRhymeHits = dissPreviewRhymeHits;
        dissLastDamage = dissPreviewDamage;
        dissBattleLog = dissLastWeakHits > 0
            ? $"弱点命中 ×{dissLastWeakHits}！观众听见了不该公开的部分。"
            : dissLastRhymeHits > 0
                ? $"没有查档案，但押韵形成了 ×{dissLastRhymeHits} 连击。"
                : "攻击方向不明。观众礼貌性发出了一声“喔”。";
        dissBattlePhase = 1;
        StopMicrophoneInput();
        dissKnifeTargetsOpponent = true;
        dissKnifeStartedAt = Time.unscaledTime;
        StartCoroutine(ResolveDissRoundRoutine(dissBattleGeneration));
    }

    private int CountDissWeakPointHits(string bars)
    {
        var hits = 0;
        foreach (var terms in dissWeakPointTerms)
        {
            foreach (var term in terms)
            {
                if (bars.IndexOf(term, StringComparison.OrdinalIgnoreCase) < 0) continue;
                hits++;
                break;
            }
        }
        return hits;
    }

    private IEnumerator ResolveDissRoundRoutine(int generation)
    {
        yield return new WaitForSecondsRealtime(.72f);
        if (!dissBattleOpen || generation != dissBattleGeneration) yield break;
        dissOpponentCrowd = Mathf.Max(0, dissOpponentCrowd - dissLastDamage);
        dissOpponentHitUntil = Time.unscaledTime + .42f;
        if (dissOpponentCrowd <= 0)
        {
            FinishDissBattle();
            yield break;
        }

        yield return new WaitForSecondsRealtime(.95f);
        if (!dissBattleOpen || generation != dissBattleGeneration) yield break;
        BuildOpponentDiss(out dissOpponentLastBar, out var opponentDamage);
        dissLastDamage = opponentDamage;
        dissLastWeakHits = 1;
        dissLastRhymeHits = 1;
        dissBattleLog = $"DISS BACK！他翻出了你的厂牌旧账。BACKGROUND HIT ×1，RHYME CHAIN ×1。";
        dissKnifeTargetsOpponent = false;
        dissKnifeStartedAt = Time.unscaledTime;
        yield return new WaitForSecondsRealtime(.72f);
        if (!dissBattleOpen || generation != dissBattleGeneration) yield break;
        dissPlayerCrowd = Mathf.Max(0, dissPlayerCrowd - opponentDamage);
        dissPlayerHitUntil = Time.unscaledTime + .42f;
        yield return new WaitForSecondsRealtime(.80f);
        if (!dissBattleOpen || generation != dissBattleGeneration) yield break;

        dissBattleRound++;
        if (dissBattleRound >= 2 || dissPlayerCrowd <= 0)
        {
            FinishDissBattle();
            yield break;
        }

        dissBattleBars = "";
        dissTranscriptReady = false;
        dissPreviewDamage = 0;
        dissPreviewWeakHits = 0;
        dissPreviewRhymeHits = 0;
        dissPreviewOnBeat = 0;
        dissBattlePhase = 0;
        dissBattleLog = "ROUND 2：刚才那句已经被剪成短视频。现在轮到你把场子抢回来。";
        BeginMicrophoneWarmup();
    }

    private void BuildOpponentDiss(out string opponentBar, out int damage)
    {
        if (fans < 15)
        {
            opponentBar = "你说我链子来自批发网上／你全部粉丝还坐不满一辆大巴上";
            damage = 32;
        }
        else if (cash < 250)
        {
            opponentBar = "你查我直播到底卖了几双／先看你厂牌账户还剩几张";
            damage = 34;
        }
        else if (daysLeft <= 3)
        {
            opponentBar = "你忙着揭我住南区的底／你厂牌倒闭倒数只剩三日而已";
            damage = 36;
        }
        else
        {
            opponentBar = "你把旧麦克风当传奇供养／买家催发货还在门外守望";
            damage = 30;
        }
    }

    private void FinishDissBattle()
    {
        dissBattlePhase = 2;
        var won = dissOpponentCrowd <= dissPlayerCrowd;
        dissBattleLog = won
            ? "主持人：胜者 UNDERGO。输家要求删除未经授权的物流截图。"
            : "主持人：对手获胜。但今晚传播最广的是你被击中的表情。";
        if (dissRewardClaimed) return;
        dissRewardClaimed = true;
        var fanReward = won ? 18 : 6;
        var cashReward = won ? 120 : 35;
        fans += fanReward;
        cash += cashReward;
        status = $"DISS 战结束 · 粉丝 +{fanReward} · 演出费 ¥{cashReward}";
    }

    private void DrawDissKnifeAnimation()
    {
        var elapsed = Time.unscaledTime - dissKnifeStartedAt;
        if (elapsed < 0f || elapsed > .72f) return;
        var progress = Mathf.Clamp01(elapsed / .72f);
        var from = dissKnifeTargetsOpponent ? new Vector2(390f, 345f) : new Vector2(760f, 190f);
        var to = dissKnifeTargetsOpponent ? new Vector2(760f, 190f) : new Vector2(390f, 345f);
        var point = Vector2.Lerp(from, to, progress);
        GUI.color = dissKnifeTargetsOpponent ? acid : warning;
        GUI.DrawTexture(new Rect(point.x - 23f, point.y - 4f, 46f, 8f), whiteTexture);
        GUI.DrawTexture(new Rect(point.x + (dissKnifeTargetsOpponent ? 16f : -22f),
            point.y - 9f, 8f, 18f), whiteTexture);
        GUI.color = Color.white;
    }

    private void DrawContactAvatar(Rect rect, int publisher, bool unlocked)
    {
        if (publisher == DissContactIndex)
        {
            DrawDissAvatar(rect, false);
            return;
        }
        if (contactAvatars != null)
        {
            GUI.color = unlocked ? Color.white : new Color(.20f, .20f, .24f);
            GUI.DrawTextureWithTexCoords(rect, contactAvatars,
                new Rect(publisher * .25f, 0f, .25f, 1f));
            GUI.color = Color.white;
        }
        else
        {
            GUI.color = unlocked ? new Color(.20f, .10f, .28f) : new Color(.08f, .07f, .09f);
            GUI.DrawTexture(rect, whiteTexture);
            GUI.color = Color.white;
        }
    }

    private int LatestAvailableTaskForPublisher(int publisher)
    {
        for (var task = AvailableJobCount() - 1; task >= 0; task--)
        {
            if (!completedTasks[task] && briefPublishers[task] == publisher)
                return task;
        }
        return -1;
    }

    private void DrawPhoneJobs(Rect phone)
    {
        var availableLimit = AvailableJobCount();
        var taskIds = new List<int>();
        for (var task = 0; task < availableLimit; task++)
        {
            if (completedTasks[task]) continue;
            if (selectedPublisher >= 0 && briefPublishers[task] != selectedPublisher) continue;
            taskIds.Add(task);
        }
        if (taskIds.Count > 0 && !taskIds.Contains(briefIndex))
        {
            briefIndex = taskIds[0];
            lyrics = SuggestedLyrics();
        }

        var contentX = phone.x + 30;
        var contentWidth = phone.width - 60;
        var scrollArea = new Rect(contentX, phone.y + 100, contentWidth, 452);
        var viewWidth = contentWidth - 18;
        var viewHeight = Mathf.Max(scrollArea.height, taskIds.Count * 142f + 8f);
        phoneScroll = GUI.BeginScrollView(scrollArea, phoneScroll,
            new Rect(0, 0, viewWidth, viewHeight));
        for (var shown = 0; shown < taskIds.Count; shown++)
        {
            var task = taskIds[shown];
            var card = new Rect(0, shown * 142f, viewWidth - 4, 128);
            DrawPhoneInsetPanel(card,
                task == briefIndex
                    ? new Color(.11f, .067f, .15f)
                    : new Color(.055f, .041f, .073f),
                false, false);
            GUI.color = task == briefIndex ? acid : new Color(.58f, .34f, .72f);
            GUI.DrawTexture(new Rect(card.x + 3f, card.y + 3f, 3f, card.height - 6f), whiteTexture);
            GUI.color = Color.white;
            GUI.Label(new Rect(card.x + 20, card.y + 12, card.width - 150, 28),
                !firstSongTutorialComplete && task == 0
                    ? SettingsText("新手委托 // ", "FIRST JOB // ") +
                      BriefTitleAt(task)
                    : BriefTitleAt(task), subtitleStyle);
            GUI.Label(new Rect(card.x + 20, card.y + 45, card.width - 40, 48),
                BriefDescriptionAt(task), smallStyle);
            GUI.Label(new Rect(card.x + 20, card.y + 98, card.width - 150, 22),
                $"{publisherNames[briefPublishers[task]]}　¥{200 + task * 15}", smallStyle);
            if (DrawPhoneActionButton(new Rect(card.xMax - 108, card.y + 94, 92, 28),
                    task == briefIndex ? "SELECTED" : "SELECT", task == briefIndex))
                SelectPhoneJob(task);
        }
        GUI.EndScrollView();

        if (taskIds.Count == 0)
        {
            GUI.Label(new Rect(contentX + 12, phone.y + 166, contentWidth - 24, 90),
                SettingsText(
                    selectedPublisher >= 0
                        ? "这个联系人目前没有未完成的工作。\n做过的任务已经移到作品档案。"
                        : "当前没有未完成的任务。\n可以去作品档案重录以前的作品。",
                    selectedPublisher >= 0
                        ? "NO UNFINISHED JOBS FROM THIS CONTACT.\nCOMPLETED WORK MOVED TO ARCHIVE."
                        : "NO UNFINISHED JOBS.\nRECORD AN OLD TRACK AGAIN FROM ARCHIVE."),
                bodyStyle);
        }
        else
        {
            if (DrawPhoneActionButton(new Rect(contentX, phone.y + 568, contentWidth, 42),
                    SettingsText($"接受《{BriefTitleAt(briefIndex)}》 >",
                        $"ACCEPT // {BriefTitleAt(briefIndex)} >"), true))
                EnterBeatWorkspace(true);
        }
    }

    private void SelectPhoneJob(int task)
    {
        briefIndex = task;
        lyrics = SuggestedLyrics();
        taskUnread = false;
        status = SettingsText(
            $"已选择委托：{BriefTitleAt(briefIndex)} · 还没有正式接单",
            $"JOB SELECTED: {BriefTitleAt(briefIndex)} · NOT ACCEPTED YET");
    }

    private void DrawPhoneArchive(Rect phone)
    {
        var taskIds = new List<int>();
        for (var task = 0; task < completedTasks.Length && task < briefs.Length; task++)
            if (completedTasks[task]) taskIds.Add(task);

        var contentX = phone.x + 30f;
        var contentWidth = phone.width - 60f;
        GUI.Label(new Rect(contentX, phone.y + 92f, contentWidth, 38f),
            SettingsText($"已完成 {taskIds.Count} 个任务",
                $"{taskIds.Count} COMPLETED JOBS"), subtitleStyle);
        GUI.Label(new Rect(contentX, phone.y + 126f, contentWidth, 28f),
            SettingsText("重录会覆盖旧评分与评论，不会新增重复记录。",
                "RERECORDING OVERWRITES THE OLD SCORE AND REVIEW."),
            phoneNavStyle);

        if (taskIds.Count == 0)
        {
            DrawPhoneInsetPanel(new Rect(contentX, phone.y + 180f,
                    contentWidth, 132f),
                new Color(.045f, .036f, .060f), false, false);
            GUI.Label(new Rect(contentX + 18f, phone.y + 202f,
                    contentWidth - 36f, 88f),
                SettingsText("档案还是空的。\n先完成一次发行，这里才会留下案底。",
                    "THE ARCHIVE IS EMPTY.\nFINISH A RELEASE TO LEAVE EVIDENCE."),
                bodyStyle);
            return;
        }

        var scrollArea = new Rect(contentX, phone.y + 160f, contentWidth, 398f);
        var viewWidth = contentWidth - 18f;
        var cardHeight = 190f;
        phoneScroll = GUI.BeginScrollView(scrollArea, phoneScroll,
            new Rect(0f, 0f, viewWidth,
                Mathf.Max(scrollArea.height, taskIds.Count * cardHeight + 6f)));
        var archiveTextStyle = new GUIStyle(smallStyle)
        {
            wordWrap = true,
            clipping = TextClipping.Clip
        };
        var archiveGradeStyle = new GUIStyle(subtitleStyle)
        {
            fontSize = 20,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleCenter,
            padding = new RectOffset(0, 0, 0, 0)
        };
        for (var shown = 0; shown < taskIds.Count; shown++)
        {
            var task = taskIds[shown];
            var card = new Rect(0f, shown * cardHeight, viewWidth - 4f, 176f);
            DrawPhoneInsetPanel(card, new Color(.052f, .040f, .070f),
                false, false);
            GUI.color = GradeColor(completedTaskGrades[task]);
            GUI.DrawTexture(new Rect(card.x + 3f, card.y + 3f,
                4f, card.height - 6f), whiteTexture);
            GUI.Label(new Rect(card.x + 18f, card.y + 10f,
                    card.width - 86f, 27f),
                BriefTitleAt(task), subtitleStyle);

            var badge = new Rect(card.xMax - 58f, card.y + 9f, 42f, 38f);
            GUI.color = new Color(.025f, .019f, .034f);
            GUI.DrawTexture(badge, whiteTexture);
            GUI.color = GradeColor(completedTaskGrades[task]);
            GUI.Label(badge, completedTaskGrades[task] ?? "—", archiveGradeStyle);
            GUI.color = Color.white;

            GUI.Label(new Rect(card.x + 18f, card.y + 42f,
                    card.width - 36f, 22f),
                SettingsText(
                    $"最终 {completedTaskScores[task]:000} · 演唱 {completedTaskVocalScores[task]:000} · BEAT {completedTaskBeatScores[task]:000}",
                    $"FINAL {completedTaskScores[task]:000} · VOCAL {completedTaskVocalScores[task]:000} · BEAT {completedTaskBeatScores[task]:000}"),
                smallStyle);
            GUI.Label(new Rect(card.x + 18f, card.y + 67f,
                    card.width - 36f, 44f),
                SettingsText("老板：", "BOSS: ") +
                (completedTaskBossComments[task] ?? "—"), archiveTextStyle);
            var audience = string.IsNullOrWhiteSpace(
                completedTaskAudienceComments[task])
                ? SettingsText("评论区还没留下证词。",
                    "NO AUDIENCE COMMENT SAVED.")
                : completedTaskAudienceComments[task];
            GUI.Label(new Rect(card.x + 18f, card.y + 113f,
                    card.width - 132f, 42f), audience, archiveTextStyle);
            GUI.Label(new Rect(card.x + 18f, card.y + 151f, 110f, 18f),
                SettingsText($"录制次数 {completedTaskAttempts[task]}",
                    $"TAKES {completedTaskAttempts[task]}"), smallStyle);
            if (DrawPhoneActionButton(new Rect(card.xMax - 104f,
                    card.y + 126f, 88f, 36f),
                    SettingsText("重新录制", "RERECORD"), true))
            {
                GUI.EndScrollView();
                BeginArchivedTaskRerecord(task);
                return;
            }
        }
        GUI.EndScrollView();
    }

    private Color GradeColor(string grade)
    {
        switch (grade)
        {
            case "S": return acid;
            case "A": return beatIce;
            case "B": return beatLavender;
            case "C": return new Color(.92f, .67f, .24f);
            default: return beatRose;
        }
    }

    private void BeginArchivedTaskRerecord(int task)
    {
        if (task < 0 || task >= completedTasks.Length || !completedTasks[task])
            return;
        briefIndex = task;
        CancelLiveTranscription(true);
        CancelFinalTranscription();
        vocalClip = null;
        vocalIsFallback = false;
        quietModeTake = false;
        vocalContentMode = 0;
        isTranscribing = false;
        transcribedLyrics = "";
        transcriptionStatus = "尚未分析实际唱词";
        autoToneClip = null;
        lyrics = SuggestedLyrics();
        lyricEditorFirstLine = 0;
        ResetFlowScore();
        EnterBeatWorkspace(true);
        status = SettingsText(
            $"正在重录《{BriefTitleAt(task)}》· 新发行会覆盖档案旧成绩",
            $"RERECORDING {BriefTitleAt(task)} · THE NEW RELEASE WILL OVERWRITE THE ARCHIVE");
    }

    private int AvailableJobCount()
    {
        if (!firstSongTutorialComplete) return 1;
        return Mathf.Clamp(2 + fans / 6, 2, briefs.Length);
    }

    private void DrawSoundrein(Rect phone)
    {
        var contentX = phone.x + 30;
        var contentWidth = phone.width - 60;
        GUI.Label(new Rect(contentX, phone.y + 100, contentWidth, 30),
            $"@{DisplayPlayerId()}　✓ 本人自称", subtitleStyle);
        GUI.Label(new Rect(contentX, phone.y + 134, contentWidth, 22),
            $"粉丝 {fans}　厂牌 UNDERGO　所在地：楼下", smallStyle);
        DrawPhoneInsetPanel(new Rect(contentX, phone.y + 172, contentWidth, 112),
            new Color(.075f, .048f, .095f), false, false);
        GUI.color = acid;
        GUI.DrawTexture(new Rect(contentX + 3f, phone.y + 175, 3, 106), whiteTexture);
        GUI.color = Color.white;
        GUI.Label(new Rect(contentX + 20, phone.y + 186, contentWidth - 40, 28),
            plays > 0 ? CurrentBriefTitle() : "还没有上传歌曲", subtitleStyle);
        GUI.Label(new Rect(contentX + 20, phone.y + 226, contentWidth - 40, 44),
            plays > 0 ? $"▶ {plays:N0} 播放　评分 {rating}\n收入 ¥{releaseIncome}" :
                "平台建议：先发布，再考虑删除。", smallStyle);

        GUI.Label(new Rect(contentX, phone.y + 304, contentWidth, 28), "网友评论 // LIVE FEED", subtitleStyle);
        for (var i = 0; i < 3; i++)
        {
            var comment = liveComments.Count > i
                ? liveComments[i]
                : commentTemplates[(briefIndex + i) % commentTemplates.Length];
            DrawPhoneInsetPanel(new Rect(contentX, phone.y + 342 + i * 62, contentWidth, 52),
                new Color(.052f, .041f, .068f), false, false);
            GUI.color = Color.white;
            GUI.Label(new Rect(contentX + 14, phone.y + 350 + i * 62, contentWidth - 28, 38),
                comment, smallStyle);
        }
    }

    private void DrawPhoneDock(Rect phone)
    {
        var x = phone.x + 24;
        var y = phone.yMax - 86f;
        var width = phone.width - 48;
        GUI.color = new Color(.025f, .018f, .033f);
        GUI.DrawTexture(new Rect(x - 4f, y - 4f, width + 8f, 48f), whiteTexture);
        GUI.color = new Color(.18f, .10f, .23f);
        GUI.DrawTexture(new Rect(x - 3f, y - 3f, width + 6f, 1f), whiteTexture);
        GUI.color = Color.white;
        var tabWidth = width / 3f;
        DrawPhoneDockTab(new Rect(x, y, tabWidth - 2f, 40), "HOME", 0);
        DrawPhoneDockTab(new Rect(x + tabWidth, y, tabWidth - 2f, 40), "CONTACTS", 1);
        DrawPhoneDockTab(new Rect(x + tabWidth * 2f, y, tabWidth, 40), "SOUNDREIN", 3);
    }

    private void DrawPhoneDockTab(Rect rect, string label, int page)
    {
        var selected = phoneAppPage == page || (page == 1 && (phoneAppPage == 2 || phoneAppPage == 4));
        var hovered = rect.Contains(Event.current.mousePosition);
        var pressed = hovered && Event.current.type == EventType.MouseDown && Event.current.button == 0;
        var drawn = DrawPhoneInsetPanel(rect,
            selected ? new Color(.105f, .062f, .14f) : new Color(.047f, .036f, .060f),
            hovered, pressed);
        GUI.color = selected ? acid : new Color(.35f, .21f, .43f);
        GUI.DrawTexture(new Rect(drawn.center.x - 3f, drawn.y + 7f, 6f, 6f), whiteTexture);
        if (selected)
            GUI.DrawTexture(new Rect(drawn.x + 3f, drawn.y + 3f, drawn.width - 6f, 2f), whiteTexture);
        GUI.color = selected ? Color.white : new Color(.62f, .59f, .68f);
        GUI.Label(new Rect(drawn.x + 4, drawn.y + 16, drawn.width - 8, 20), label, phoneNavStyle);
        GUI.color = Color.white;
        if (hovered) UseHandCursor(rect);
        if (GUI.Button(rect, GUIContent.none, GUIStyle.none))
        {
            phoneAppPage = page;
            if (page == 1)
            {
                contactsUnread = false;
                selectedPublisher = -1;
            }
            phoneScroll = Vector2.zero;
        }
    }

    private void DrawCareerEventPhone(Rect phone)
    {
        var eventTitles = new[]
        {
            "地下电台 Freestyle 邀约",
            "DISS 战：对面先发了一段",
            "《不要停拍》节目试录",
            "制作人合作：指定 Beat"
        };
        var eventSenders = new[]
        {
            "@B1MENT_RADIO", "未知号码（头像戴头巾）",
            "节目导演 · 已读不回你三次", "@808ARCHIVE · 本地制作人"
        };
        var eventBodies = new[]
        {
            "今晚地下室直播。没有台本，没有提词器，麦克风上可能还有上一位选手的口红。敢来吗？",
            "有人在新歌里用了十一秒评价你的发型，并宣布你不敢回应。厂牌老板已经把链接转发了八次。",
            "网络 Freestyle 节目缺一位选手。导演说看中了你的临场能力，财务说看中了通告费。",
            "我听了你的发行。人声有点危险，幸好我这里有个 Beat 能看住它。下一首只能用 Basement Chrome，做到 B 级以上我就把合作费也结给你。"
        };
        var eventRewards = new[]
        {
            "可能获得：¥80 / 粉丝 / 一段模糊录像",
            "可能获得：热度 / 黑粉 / 永久搜索联想",
            "可能获得：¥260 / 大量曝光 / 被做成表情包",
            "合作条件：锁定 Basement Chrome\nB 级以上：合作费 ¥120 / 粉丝 +12"
        };

        var index = Mathf.Clamp(careerEventIndex, 0, eventTitles.Length - 1);
        var contentX = phone.x + 30;
        var contentWidth = phone.width - 60;
        GUI.Label(new Rect(contentX, phone.y + 100, contentWidth, 24),
            eventSenders[index] + "　● 刚刚", smallStyle);
        GUI.Label(new Rect(contentX, phone.y + 134, contentWidth, 44), eventTitles[index], subtitleStyle);

        if (careerEventResolved)
        {
            GUI.color = new Color(.16f, .10f, .24f);
            GUI.DrawTexture(new Rect(contentX, phone.y + 194, contentWidth, 230), whiteTexture);
            GUI.color = Color.white;
            GUI.Label(new Rect(contentX + 20, phone.y + 214, contentWidth - 40, 188),
                careerEventResult, bodyStyle);
            if (DrawPhoneActionButton(new Rect(contentX, phone.y + 450, contentWidth, 52),
                    "收起战报，继续做歌 >", true))
            {
                careerEventPending = false;
                careerEventResolved = false;
                phoneOpen = false;
                taskUnread = true;
                contactsUnread = true;
                status = "活动结束 · 新的创作委托已进入收件箱";
            }
            return;
        }

        GUI.Label(new Rect(contentX, phone.y + 190, contentWidth, 94), eventBodies[index], bodyStyle);
        GUI.color = new Color(.16f, .10f, .24f);
        GUI.DrawTexture(new Rect(contentX, phone.y + 300, contentWidth, index == 1 ? 112 : 76), whiteTexture);
        GUI.color = Color.white;
        GUI.Label(new Rect(contentX + 18, phone.y + 312, contentWidth - 36, index == 1 ? 88 : 52),
            index == 1 ? "节目规则：Beat 由节目组提供\n对手档案将在接受后解锁\n你需要自己寻找攻击点\n对方也会调查你的过去" : eventRewards[index], smallStyle);
        var actionWidth = (contentWidth - 14) / 2f;
        if (DrawPhoneActionButton(new Rect(contentX, phone.y + 430, actionWidth, 52), "婉拒"))
            ResolveCareerEvent(false);
        if (DrawPhoneActionButton(new Rect(contentX + actionWidth + 14, phone.y + 430,
                actionWidth, 52), "参加 >", true))
            ResolveCareerEvent(true);
        GUI.Label(new Rect(contentX, phone.y + 496, contentWidth, 34),
            "活动会改变现金、粉丝或厂牌声誉", smallStyle);
    }

    private void ResolveCareerEvent(bool accepted)
    {
        if (accepted && careerEventIndex == 1)
        {
            StartDissProgram();
            return;
        }
        careerEventResolved = true;
        if (!accepted)
        {
            careerEventResult = careerEventIndex == 1
                ? "你决定保持沉默。\n\n对方宣布自己获胜，评论区宣布双方都输了。\n\n粉丝 -2　厂牌尊严 +0"
                : careerEventIndex == ProducerInviteEventIndex
                    ? "你拒绝了制作人的 Beat。\n\n@808ARCHIVE 回复了一个“收到”，然后把文件名改成了“给别人”。\n\n没有损失。"
                    : "你拒绝了邀请。\n\n财务把“档期冲突”翻译成了“他当时在睡觉”。\n\n没有损失，也没有人记住这一天。";
            if (careerEventIndex == 1) fans = Mathf.Max(0, fans - 2);
            status = "活动已婉拒 · 经纪人正在编造档期冲突";
            return;
        }

        if (careerEventIndex == ProducerInviteEventIndex)
        {
            producerCollabActive = true;
            producerCollabReleased = false;
            producerCollabSucceeded = false;
            careerEventResult =
                "@808ARCHIVE 已发送工程文件：BASEMENT_CHROME_FINAL_v17_REALFINAL.wav\n\n" +
                "下一首正式委托将锁定 Basement Chrome。你仍然可以编辑鼓点和旋律，但不能更换 Beat 风格。\n\n" +
                "目标：综合等级 B 或以上。";
            status = "制作人合作已接受 · 下一首锁定 Basement Chrome";
            return;
        }

        if (careerEventIndex == 0)
        {
            cash += 80;
            fans += 7;
            labelHealth = Mathf.Clamp(labelHealth + 3, 0, 100);
            careerEventResult =
                "你连续 Freestyle 了四十五秒，其中十二秒在寻找下一个韵脚。\n\n" +
                "模糊录像意外传播。\n\n现金 +¥80　粉丝 +7　厂牌生命 +3";
        }
        else if (careerEventIndex == 1)
        {
            var won = rating >= 76;
            fans += won ? 16 : 6;
            labelHealth = Mathf.Clamp(labelHealth + (won ? 5 : -2), 0, 100);
            careerEventResult = won
                ? "你的回应在二十四小时内完成。\n\n对方说“不回应了”，随后连续发了六条动态。\n\n粉丝 +16　厂牌生命 +5"
                : "第三句 Punchline 没有人听懂，包括你自己。\n\n好消息是争议仍然带来了流量。\n\n粉丝 +6　厂牌生命 -2";
        }
        else
        {
            cash += 260;
            fans += 24;
            labelHealth = Mathf.Clamp(labelHealth + 8, 0, 100);
            careerEventResult =
                "节目播出后，你的忘词片段比完整表演多了三倍播放。\n\n" +
                "厂牌决定把它称为病毒营销。\n\n现金 +¥260　粉丝 +24　厂牌生命 +8";
        }
        status = "活动完成 · 职业生涯新增一段无法删除的互联网记录";
    }

    private void StartDissProgram()
    {
        careerEventPending = false;
        careerEventResolved = false;
        phoneOpen = false;
        specialDissActive = true;
        stage = Stage.Lyrics;
        beatIndex = soundUnlocked[3] ? 3 : 0;
        ApplyStylePattern(beatIndex);
        RebuildBeat();
        beatSource.Play();
        lyrics =
            "你说限量但它看着像批发\n" +
            "北区的故事配南区校徽吗\n" +
            "广告不接却把鞋垫穿到大\n" +
            "小豪别急 这一拍还没落下";
        status = $"节目组已匹配 {DissOpponent} · 指定 Beat 正在播放";
    }

    private void QueueCareerEvent()
    {
        careerEventIndex = -1;
        if (!careerEventSeen[ProducerInviteEventIndex] && fans >= 4)
            careerEventIndex = ProducerInviteEventIndex;
        else if (!careerEventSeen[0] && fans >= 12)
            careerEventIndex = 0;
        else if (!careerEventSeen[1] && rating >= 72)
            careerEventIndex = 1;
        else if (!careerEventSeen[2] && fans >= 35 && labelHealth >= 30)
            careerEventIndex = 2;

        if (careerEventIndex < 0) return;
        careerEventSeen[careerEventIndex] = true;
        careerEventPending = true;
        careerEventResolved = false;
        careerEventResult = "";
        taskUnread = true;
        contactsUnread = true;
    }

    private void DrawStore()
    {
        var launcher = new Rect(978, 98, 88, 92);
        if (!storeOpen && !phoneOpen && !notebookOpen && !microphoneInspectOpen &&
            DrawHubLauncher(launcher, 1, "地下商店｜购买音色、鼓组、效果器和行头。"))
        {
            storeOpen = true;
            phoneOpen = false;
            status = "UNDERGO 地下商城 · 售后由卖家心情决定";
        }
        if (notebookOpen || microphoneInspectOpen) return;
        if (!storeOpen) return;

        GUI.color = new Color(0f, 0f, 0f, .72f);
        GUI.DrawTexture(new Rect(0, 108, 1180, 602), whiteTexture);
        GUI.color = Color.white;

        var panel = new Rect(118, 132, 944, 548);
        GUI.color = new Color(.045f, .035f, .06f, .99f);
        GUI.DrawTexture(panel, whiteTexture);
        GUI.color = acid;
        GUI.DrawTexture(new Rect(panel.x, panel.y, panel.width, 5), whiteTexture);
        GUI.DrawTexture(new Rect(panel.x, panel.y + 62, panel.width, 2), whiteTexture);
        GUI.color = Color.white;

        GUI.Label(new Rect(panel.x + 28, panel.y + 17, 570, 38),
            "UNDERGO BLACK MARKET // 声音与行头", subtitleStyle);
        GUI.Label(new Rect(panel.x + 700, panel.y + 17, 150, 38), $"余额 ¥{cash}", subtitleStyle);
        if (GUI.Button(new Rect(panel.x + 878, panel.y + 13, 48, 42), "×", buttonStyle))
        {
            storeOpen = false;
            status = "商店已关闭 · 贫穷仍在后台运行";
        }

        const int itemsPerPage = 4;
        var pageCount = Mathf.CeilToInt(storeNames.Length / (float)itemsPerPage);
        storePage = Mathf.Clamp(storePage, 0, pageCount - 1);
        var firstItem = storePage * itemsPerPage;
        var lastItem = Mathf.Min(firstItem + itemsPerPage, storeNames.Length);
        for (var i = firstItem; i < lastItem; i++)
        {
            var visibleIndex = i - firstItem;
            var column = visibleIndex % 2;
            var row = visibleIndex / 2;
            var card = new Rect(panel.x + 28 + column * 445, panel.y + 86 + row * 205, 420, 182);
            GUI.color = new Color(.10f, .075f, .13f, .98f);
            GUI.DrawTexture(card, whiteTexture);
            GUI.color = i % 2 == 0 ? new Color(.55f, .28f, .92f) : warning;
            GUI.DrawTexture(new Rect(card.x, card.y, 7, card.height), whiteTexture);
            GUI.color = Color.white;
            GUI.Label(new Rect(card.x + 22, card.y + 16, 370, 34), storeNames[i], subtitleStyle);
            GUI.Label(new Rect(card.x + 22, card.y + 53, 370, 61), storeDescriptions[i], smallStyle);

            var owned = storePurchased[i];
            var canAfford = cash >= storePrices[i];
            var isSoundPack = i == 0 || i == 1 || i == 3 || i == 4;
            var isMelodyInstrument = i == StoreHulusiIndex || i == StoreNeonDustIndex;
            var isVocalEffect = i == StoreAutoToneIndex;
            var isGear = i >= StoreGearStartIndex && i <= StoreGearEndIndex;
            var canSwitchPurchase = owned && (isSoundPack || isMelodyInstrument || isVocalEffect || isGear);
            GUI.enabled = canSwitchPurchase || (!owned && canAfford);
            var buttonText = owned ? (canSwitchPurchase ?
                    (isMelodyInstrument ? "切换旋律" :
                        isVocalEffect ? (autoToneEnabled ? "关闭效果" : "启用效果") :
                        isGear ? (gearEquipped[i - StoreGearStartIndex] ? "卸下道具" : "装备道具") : "切换试听") : "已拥有") :
                storePrices[i] == 0 ? "免费领取并试听" :
                canAfford ? $"购买　¥{storePrices[i]}" : $"余额不足　¥{storePrices[i]}";
            if (GUI.Button(new Rect(card.x + 22, card.y + 123, 244, 44), buttonText, buttonStyle))
            {
                if (owned && isVocalEffect) ToggleAutoTone();
                else if (owned && isMelodyInstrument) SelectMelodyInstrument(StoreMelodyInstrumentIndex(i));
                else if (owned && isGear) ToggleGear(i - StoreGearStartIndex);
                else if (owned) PreviewStoreSound(i);
                else BuyStoreItem(i);
            }
            GUI.enabled = true;

            if (owned && i == 2 &&
                GUI.Button(new Rect(card.x + 276, card.y + 123, 122, 44), "加载 Beat", buttonStyle))
            {
                ApplyProducerPattern();
                RebuildBeat();
                storeOpen = false;
                status = "UNKNOWN_02 的 Pattern 已载入 · 工程备注只有“别删”";
            }
        }
        GUI.Label(new Rect(panel.x + 28, panel.y + 502, 620, 28),
            "购买协议：音色可以退款，但行业尊严不支持退款。", smallStyle);
        GUI.enabled = storePage > 0;
        if (GUI.Button(new Rect(panel.x + 690, panel.y + 494, 72, 38), "←", buttonStyle))
            storePage--;
        GUI.enabled = storePage < pageCount - 1;
        if (GUI.Button(new Rect(panel.x + 838, panel.y + 494, 72, 38), "→", buttonStyle))
            storePage++;
        GUI.enabled = true;
        GUI.Label(new Rect(panel.x + 767, panel.y + 498, 66, 30),
            $"{storePage + 1}/{pageCount}", smallStyle);
    }

    private void BuyStoreItem(int index)
    {
        if (index < 0 || index >= storePrices.Length || storePurchased[index] || cash < storePrices[index])
            return;
        cash -= storePrices[index];
        storePurchased[index] = true;
        if (index >= StoreGearStartIndex && index <= StoreGearEndIndex)
        {
            gearEquipped[index - StoreGearStartIndex] = true;
            status = $"{storeNames[index]} 已装备 · {GearEffectText(index - StoreGearStartIndex)}";
            return;
        }
        if (index == 0) soundUnlocked[3] = true;
        if (index == 1) soundUnlocked[4] = true;
        if (index == 3) soundUnlocked[5] = true;
        if (index == 4) soundUnlocked[6] = true;
        if (index == StoreAutoToneIndex)
        {
            autoToneUnlocked = true;
            autoToneEnabled = true;
            autoToneClip = null;
            status = "AUTO TUNE 已解锁并启用 · 录音页可随时 A/B 对比";
            return;
        }
        if (index == StoreHulusiIndex || index == StoreNeonDustIndex)
        {
            var instrumentIndex = StoreMelodyInstrumentIndex(index);
            melodyInstrumentUnlocked[instrumentIndex] = true;
            SelectMelodyInstrument(instrumentIndex);
            return;
        }
        if (index == 5)
        {
            UnlockBassTrack();
            return;
        }
        if (index == 2)
        {
            ApplyProducerPattern();
            if (stage == Stage.Beat) RebuildBeat();
        }
        else
        {
            PreviewStoreSound(index);
        }
        status = $"{storeNames[index]} 已免费解锁" +
                 (stage == Stage.Beat ? " · 已立即切换试听" : " · 进入编曲页即可试听");
    }

    private static int StoreMelodyInstrumentIndex(int storeIndex)
    {
        return storeIndex == StoreNeonDustIndex ? 4 : 2;
    }

    private void ToggleGear(int gearIndex)
    {
        if (gearIndex < 0 || gearIndex >= gearEquipped.Length ||
            !storePurchased[gearIndex + StoreGearStartIndex]) return;
        gearEquipped[gearIndex] = !gearEquipped[gearIndex];
        status = gearEquipped[gearIndex]
            ? $"{storeNames[gearIndex + StoreGearStartIndex]} 已装备 · {GearEffectText(gearIndex)}"
            : $"{storeNames[gearIndex + StoreGearStartIndex]} 已卸下 · 数据暂时恢复诚实";
    }

    private static string GearEffectText(int gearIndex)
    {
        if (gearIndex == 0) return "播放量 +8%";
        if (gearIndex == 1) return "发行收入 +12%";
        return "厂牌评分 +5";
    }

    private string EquippedGearSummary()
    {
        var equipped = new List<string>();
        if (gearEquipped[0]) equipped.Add("金链 +8%播放");
        if (gearEquipped[1]) equipped.Add("名表 +12%收入");
        if (gearEquipped[2]) equipped.Add("头巾 +5评分");
        return equipped.Count == 0 ? "未装备行头 · 纯靠作品硬撑" : string.Join("　/　", equipped.ToArray());
    }

    private void ToggleAutoTone()
    {
        if (!autoToneUnlocked) return;
        autoToneEnabled = !autoToneEnabled;
        if (autoToneEnabled) autoToneClip = null;
        status = autoToneEnabled
            ? "AUTO TUNE // ON · 下次试听使用硬修音版本"
            : "AUTO TUNE // OFF · 已恢复原始 Take";
    }

    private void SelectMelodyInstrument(int instrumentIndex)
    {
        if (instrumentIndex < 0 || instrumentIndex >= melodyInstrumentUnlocked.Length ||
            !melodyInstrumentUnlocked[instrumentIndex]) return;
        melodyInstrument = instrumentIndex;
        padPreviewStyle = -1;
        if (stage == Stage.Beat)
        {
            RebuildBeat();
            RestartBeatFromDownbeat();
            PreviewSelectedMelodyInstrument();
            status = $"旋律乐器已切换：{melodyInstrumentNames[melodyInstrument]} · 已从第 1 拍试听";
        }
        else
        {
            status = $"旋律乐器已选择：{melodyInstrumentNames[melodyInstrument]}";
        }
    }

    private void CycleMelodyInstrument()
    {
        for (var offset = 1; offset <= melodyInstrumentUnlocked.Length; offset++)
        {
            var candidate = (melodyInstrument + offset) % melodyInstrumentUnlocked.Length;
            if (!melodyInstrumentUnlocked[candidate]) continue;
            SelectMelodyInstrument(candidate);
            return;
        }
        status = "没有其他已解锁旋律乐器 · 去 SHOP 看看";
    }

    private void RestartBeatFromDownbeat()
    {
        if (beatSource == null || beatSource.clip == null) return;
        beatSource.time = 0f;
        beatSource.Play();
        currentBeatStep = 0;
    }

    private void PreviewSelectedMelodyInstrument()
    {
        BuildPadPreviewClips();
        if (padSource == null || padPreviewClips == null ||
            padPreviewClips.Length <= 3 || padPreviewClips[3] == null) return;
        padSource.Stop();
        padSource.PlayOneShot(padPreviewClips[3], 1f);
    }

    private void UnlockBassTrack()
    {
        bassTrackUnlocked = true;
        pattern[4, 0] = pattern[4, 3] = pattern[4, 7] =
            pattern[4, 10] = pattern[4, 14] = true;
        stage = Stage.Beat;
        storeOpen = false;
        ResetRhythmSession();
        RebuildBeat();
        status = "NEW TRACK UNLOCKED // 808 BASS · 第 5 行已加入并载入示范 Pattern";
    }

    private void PreviewStoreSound(int storeIndex)
    {
        if (producerCollabActive)
        {
            status = "制作人合作已锁定 Beat · 这一首不能临时换伴奏";
            return;
        }
        var soundIndex = storeIndex == 0 ? 3 :
            storeIndex == 1 ? 4 :
            storeIndex == 3 ? 5 :
            storeIndex == 4 ? 6 : -1;
        if (soundIndex < 0) return;
        beatIndex = soundIndex;
        ApplyStylePattern(beatIndex);
        if (stage == Stage.Beat)
        {
            RebuildBeat();
            status = $"已切换为 {beatNames[beatIndex]} · 正在试听";
        }
        else
        {
            status = $"已选择 {beatNames[beatIndex]} · 进入编曲页后播放";
        }
    }

    private int UnlockedSoundCount()
    {
        var count = 0;
        for (var i = 0; i < soundUnlocked.Length; i++)
            if (soundUnlocked[i]) count++;
        return count;
    }

    private void SelectNextUnlockedSound()
    {
        if (producerCollabActive)
        {
            status = $"@808ARCHIVE 锁定了 {beatNames[ProducerCollabBeatIndex]} · 先完成这次合作";
            return;
        }
        for (var offset = 1; offset <= soundUnlocked.Length; offset++)
        {
            var candidate = (beatIndex + offset) % soundUnlocked.Length;
            if (!soundUnlocked[candidate]) continue;
            beatIndex = candidate;
            ApplyStylePattern(beatIndex);
            RebuildBeat();
            RestartBeatFromDownbeat();
            status = $"已切换为 {beatNames[beatIndex]} · Pattern 已更换并从第 1 拍播放";
            return;
        }
        status = "没有其他已解锁音色 · 去右上角 SHOP 看看";
    }

    private void DrawBeat()
    {
        var plate = BeatPlateLocalRect();
        if (beatHardwarePlateTexture != null)
        {
            GUI.color = Color.white;
            GUI.DrawTextureWithTexCoords(plate, beatHardwarePlateTexture,
                BeatPlateTextureUvRect(), true);
        }
        else
        {
            DrawBeatChassisPanel(plate, true);
        }

        // 只有动态信息由代码绘制；机身、凹槽、旋钮和磨损全部来自统一底板。
        GUI.color = new Color(.94f, .89f, .96f);
        GUI.Label(BeatPlateRect(264f, 129f, 350f, 52f),
            "UNDERGO // BEAT LAB", beatHeaderStyle);
        GUI.color = beatLavender;
        GUI.Label(BeatPlateRect(652f, 133f, 105f, 42f), $"{beatBpms[beatIndex]} BPM", phoneNavStyle);
        GUI.Label(BeatPlateRect(785f, 133f, 140f, 42f), "PATTERN 01", phoneNavStyle);
        GUI.color = Color.white;
        DrawBeatWaveform(BeatPlateRect(958f, 126f, 205f, 55f));
        DrawMiniStereoMeter(BeatPlateRect(1200f, 137f, 104f, 34f));
        if (producerCollabActive)
        {
            GUI.color = acid;
            GUI.Label(BeatPlateRect(1320f, 132f, 225f, 42f),
                "PRODUCER LOCK", phoneNavStyle);
            GUI.color = Color.white;
        }

        DrawBeatSectionTitle(165f, 188f, 282f, "DRUMS", null);
        DrawBeatSectionTitle(1112f, 1136f, 282f,
            null, "HIGHER = BRIGHTER");
        if (!tutorialRunActive)
            DrawMelodyVolumeControl();

        tutorialMelodyTabRect = TutorialContentRect(BeatPlateRect(1090f, 244f, 505f, 92f));
        DrawBeatDrumRack(BeatPlateRect(120f, 335f, 955f, 375f));
        DrawMelodyRoll(BeatPlateRect(1090f, 335f, 505f, 375f));

        var playRect = BeatPlateRect(372f, 790f, 143f, 128f);
        if (tutorialRunActive)
            tutorialBeatPlayRect = TutorialContentRect(playRect);
        if (DrawPlateTransportControl(playRect, beatSource.isPlaying, beatIce))
        {
            beatSource.UnPause();
            status = "PLAY · 听一遍鼓点和旋律是否贴合";
        }
        if (tutorialRunActive)
        {
            GUI.Label(BeatPlateRect(670f, 805f, 540f, 90f),
                tutorialMelodyAdded
                    ? "PLAY THE LOOP, THEN SAVE YOUR FIRST BEAT."
                    : "FOLLOW THE HIGHLIGHT. THE REST UNLOCKS AFTER TUTORIAL.",
                smallStyle);
            return;
        }
        var pauseRect = BeatPlateRect(525f, 790f, 126f, 128f);
        if (DrawPlateTransportControl(pauseRect, !beatSource.isPlaying, beatLavender))
        {
            beatSource.Pause();
            status = "PAUSE · 当前 Pattern 已保留";
        }
        DrawBeatSelectorReadouts();
        var moodNames = new[] { "原始", "留白", "压迫", "梦幻", "商业" };
        var moodTooltip = SettingsText(
            $"MOOD // 编曲氛围\n当前：{moodNames[creativeMoodIndex]}\n" +
            "点击会自动重排节奏：留白更疏，压迫更密，梦幻突出旋律，商业更规整。",
            $"MOOD // Arrangement feel\nCurrent: {MoodEnglishName(creativeMoodIndex)}\n" +
            "Click to reshape the pattern: SPACE is sparse, PRESSURE is dense, DREAM favors melody, and RADIO is cleaner.");
        if (DrawPlateKnobControl(BeatPlateRect(672f, 785f, 178f, 133f),
                beatIce, moodTooltip))
        {
            creativeMoodIndex = (creativeMoodIndex + 1) % moodNames.Length;
            ApplyCreativeMood(creativeMoodIndex);
            status = $"MOOD · {MoodEnglishName(creativeMoodIndex)}";
        }
        var kitTooltip = SettingsText(
            $"KIT // 鼓组与节奏风格\n当前：{beatNames[beatIndex]}\n" +
            "点击切换整套鼓声和示范节奏。Kick 是底鼓，Snare 是军鼓，Hi-Hat 是踩镲。",
            $"KIT // Drums and rhythm style\nCurrent: {beatNames[beatIndex]}\n" +
            "Click to switch the full drum sound and demo pattern: Kick is the low thump, Snare is the crack, and Hi-Hat keeps time.");
        if (DrawPlateKnobControl(BeatPlateRect(852f, 785f, 178f, 133f),
                beatIce, kitTooltip))
        {
            SelectNextUnlockedSound();
            status = $"KIT · {beatNames[beatIndex]} · FROM BAR 1";
        }
        var melodyTooltip = SettingsText(
            $"MELODY // 旋律音色\n当前：{melodyInstrumentNames[melodyInstrument]}\n" +
            "点击只更换演奏旋律的乐器，不会改变你已经放好的音符。",
            $"MELODY // Instrument sound\nCurrent: {MelodyInstrumentPanelName()}\n" +
            "Click to change the instrument playing your melody. Your placed notes stay where they are.");
        if (DrawPlateKnobControl(BeatPlateRect(1032f, 785f, 178f, 133f),
                beatIce, melodyTooltip))
        {
            CycleMelodyInstrument();
            status = $"MELODY · {MelodyInstrumentPanelName()} · SOLO PREVIEW";
        }
    }

    private void DrawBeatSelectorReadouts()
    {
        DrawBeatSelectorReadout(694f, MoodEnglishName(creativeMoodIndex));
        DrawBeatSelectorReadout(874f, KitPanelName());
        DrawBeatSelectorReadout(1054f, MelodyInstrumentPanelName());
    }

    private void DrawBeatSelectorReadout(float sourceX, string value)
    {
        var readout = BeatPlateRect(sourceX, 899f, 134f, 18f);
        value = $"● {value}";

        // Small illuminated stencils keep each selector state visible
        // without adding another box on top of the painted hardware panel.
        GUI.color = new Color(0f, 0f, 0f, .86f);
        GUI.Label(new Rect(readout.x + 1f, readout.y + 1f,
            readout.width, readout.height), value, beatHardwareSmallLabelStyle);
        GUI.color = new Color(beatIce.r, beatIce.g, beatIce.b, .96f);
        GUI.Label(readout, value, beatHardwareSmallLabelStyle);
        GUI.color = Color.white;
    }

    private string KitPanelName()
    {
        switch (beatIndex)
        {
            case 1: return "BOOM BAP";
            case 2: return "PLUGGNB";
            case 3: return "UK DRILL";
            case 4: return "G-FUNK";
            case 5: return "CHROME";
            case 6: return "Y2K";
            default: return "TRAP";
        }
    }

    private void DrawMelodyVolumeControl()
    {
        DrawBakedVolumeInputControl(
            BeatPlateRect(1386f, 252f, 190f, 55f),
            BeatPlateRect(1400f, 270f, 72f, 29f),
            BeatPlateRect(1483f, 264f, 40f, 36f),
            BeatPlateRect(1528f, 264f, 40f, 36f),
            3);
    }

    private void DrawBakedVolumeInputControl(Rect moduleRect, Rect fieldRect,
        Rect minusRect, Rect plusRect, int track)
    {
        var controlName = $"TrackVolumeInput{track}";
        var focused = GUI.GetNameOfFocusedControl() == controlName;
        if (!focused)
            trackVolumeInput[track] =
                Mathf.RoundToInt(trackVolumes[track] * 100f).ToString();

        var hovered = GUI.enabled &&
            moduleRect.Contains(Event.current.mousePosition);
        if (DrawBakedVolumeStepButton(minusRect, "降低音量 10%"))
            SetTrackVolumePercent(track,
                Mathf.RoundToInt(trackVolumes[track] * 100f) - 10);
        if (DrawBakedVolumeStepButton(plusRect, "提高音量 10%"))
            SetTrackVolumePercent(track,
                Mathf.RoundToInt(trackVolumes[track] * 100f) + 10);

        if (focused || fieldRect.Contains(Event.current.mousePosition))
        {
            GUI.color = new Color(beatIce.r, beatIce.g, beatIce.b,
                focused ? .18f : .08f);
            GUI.DrawTexture(new Rect(fieldRect.x + 2f, fieldRect.y + 2f,
                fieldRect.width - 4f, fieldRect.height - 4f), whiteTexture);
        }

        // Keep the real text field invisible and paint its value separately.
        // The shared phone style inherits eight-pixel padding from bodyStyle;
        // Unity's TextField applies that padding differently from GUI.Label,
        // which pulled the digits above the baked display window.
        var inputStyle = new GUIStyle(GUIStyle.none)
        {
            font = phoneNavStyle.font,
            alignment = TextAnchor.MiddleCenter,
            clipping = TextClipping.Clip,
            wordWrap = false,
            fontSize = 11,
            padding = new RectOffset(0, 0, 0, 0),
            margin = new RectOffset(0, 0, 0, 0),
            contentOffset = Vector2.zero
        };
        inputStyle.normal.textColor = Color.clear;
        inputStyle.hover.textColor = Color.clear;
        inputStyle.focused.textColor = Color.clear;
        inputStyle.active.textColor = Color.clear;
        inputStyle.onNormal.textColor = Color.clear;
        inputStyle.onHover.textColor = Color.clear;
        inputStyle.onFocused.textColor = Color.clear;
        inputStyle.onActive.textColor = Color.clear;

        GUI.color = Color.white;
        GUI.SetNextControlName(controlName);
        var edited = GUI.TextField(fieldRect, trackVolumeInput[track], 3,
            inputStyle);
        var digits = "";
        for (var i = 0; i < edited.Length; i++)
            if (char.IsDigit(edited[i])) digits += edited[i];
        trackVolumeInput[track] = digits;
        if (int.TryParse(digits, out var percent))
            SetTrackVolumePercent(track, percent, false);

        focused = GUI.GetNameOfFocusedControl() == controlName;
        var displayStyle = new GUIStyle(GUI.skin.label)
        {
            font = phoneNavStyle.font,
            fontSize = 11,
            fontStyle = FontStyle.Normal,
            alignment = TextAnchor.MiddleCenter,
            clipping = TextClipping.Clip,
            wordWrap = false,
            padding = new RectOffset(0, 0, 0, 0),
            margin = new RectOffset(0, 0, 0, 0),
            contentOffset = Vector2.zero
        };
        DrawPinnedLabel(fieldRect, trackVolumeInput[track], displayStyle,
            focused ? beatIce : Color.white);

        if (focused && Event.current.type == EventType.KeyDown &&
            (Event.current.keyCode == KeyCode.Return ||
             Event.current.keyCode == KeyCode.KeypadEnter))
        {
            CommitTrackVolumeInput(track);
            GUI.FocusControl(null);
            GUIUtility.keyboardControl = 0;
            Event.current.Use();
        }
        else if (!focused && string.IsNullOrEmpty(trackVolumeInput[track]))
        {
            CommitTrackVolumeInput(track);
        }

        GUI.Label(moduleRect, new GUIContent("",
            $"{trackNames[track]} 音量：{Mathf.RoundToInt(trackVolumes[track] * 100f)}%\n点击 ± 每次调整 10%，也可以直接输入 0–180。"),
            GUIStyle.none);
        if (hovered) UseHandCursor(moduleRect);
        GUI.color = Color.white;
    }

    private bool DrawBakedVolumeStepButton(Rect rect, string tooltip)
    {
        var hovered = GUI.enabled && rect.Contains(Event.current.mousePosition);
        var clicked = GUI.Button(rect, new GUIContent("", tooltip),
            GUIStyle.none);
        if (hovered)
        {
            GUI.color = new Color(beatIce.r, beatIce.g, beatIce.b, .12f);
            GUI.DrawTexture(new Rect(rect.x + 2f, rect.y + 2f,
                rect.width - 4f, rect.height - 4f), whiteTexture);
            UseHandCursor(rect);
        }
        GUI.color = Color.white;
        return clicked;
    }

    private void SetTrackVolumePercent(int track, int percent,
        bool updateInput = true)
    {
        percent = Mathf.Clamp(percent, 0, 180);
        var next = percent / 100f;
        if (!Mathf.Approximately(trackVolumes[track], next))
        {
            trackVolumes[track] = next;
            trackMixDirty = true;
            status = $"{trackNames[track]} 音量 · {percent}%";
        }
        if (updateInput) trackVolumeInput[track] = percent.ToString();
    }

    private void CommitTrackVolumeInput(int track)
    {
        if (!int.TryParse(trackVolumeInput[track], out var percent))
            percent = Mathf.RoundToInt(trackVolumes[track] * 100f);
        SetTrackVolumePercent(track, percent);
    }

    private void DrawBeatSectionTitle(float lampX, float labelX, float railY,
        string title, string subtitle)
    {
        var lamp = BeatPlateRect(lampX, railY - 8f, 13f, 13f);
        GUI.color = new Color(.19f, .12f, .25f);
        GUI.DrawTexture(lamp, whiteTexture);
        GUI.color = beatLavender;
        GUI.DrawTexture(new Rect(lamp.x + 2f, lamp.y + 2f,
            lamp.width - 4f, lamp.height - 4f), whiteTexture);

        if (!string.IsNullOrEmpty(title))
        {
            GUI.color = beatLavender;
            GUI.Label(BeatPlateRect(labelX, railY - 22f,
                string.IsNullOrEmpty(subtitle) ? 140f : 180f, 30f),
                title, beatSectionTitleStyle);
        }
        if (!string.IsNullOrEmpty(subtitle))
        {
            GUI.color = new Color(.66f, .57f, .75f);
            GUI.Label(BeatPlateRect(labelX, railY + 7f, 250f, 24f),
                subtitle, releaseSmallStyle);
        }
        GUI.color = Color.white;
    }

    private string MelodyInstrumentPanelName()
    {
        switch (melodyInstrument)
        {
            case 1: return "UPRIGHT";
            case 2: return "HULUSI";
            case 3: return "E-GUITAR";
            case 4: return "NEON DUST";
            default: return "SYNTH 07";
        }
    }

    private static Rect BeatPlateLocalRect()
    {
        // Keep every production screen on the same 16:9 hardware canvas.
        return new Rect(0f, 0f, 1180f, 664f);
    }

    // Unlike the lyric and vocal plates, the generated beat plate contains
    // extra room/background above and to the left of the metal chassis.
    // Crop to the physical device bounds so all three screens have the same
    // apparent size, then use the same crop for every dynamic/control rect.
    private const float BeatPlateSourceWidth = 1672f;
    private const float BeatPlateSourceHeight = 940f;
    private const float BeatPlateCropX = 64f;
    private const float BeatPlateCropY = 51f;
    private const float BeatPlateCropWidth = 1577f;
    private const float BeatPlateCropHeight = 887f;

    private static Rect BeatPlateTextureUvRect()
    {
        return new Rect(
            BeatPlateCropX / BeatPlateSourceWidth,
            1f - (BeatPlateCropY + BeatPlateCropHeight) /
            BeatPlateSourceHeight,
            BeatPlateCropWidth / BeatPlateSourceWidth,
            BeatPlateCropHeight / BeatPlateSourceHeight);
    }

    private static Rect BeatPlateRect(float sourceX, float sourceY, float sourceWidth, float sourceHeight)
    {
        var plate = BeatPlateLocalRect();
        return new Rect(
            plate.x + (sourceX - BeatPlateCropX) /
            BeatPlateCropWidth * plate.width,
            plate.y + (sourceY - BeatPlateCropY) /
            BeatPlateCropHeight * plate.height,
            sourceWidth / BeatPlateCropWidth * plate.width,
            sourceHeight / BeatPlateCropHeight * plate.height);
    }

    private static Rect BeatPlateScreenRect(float sourceX, float sourceY, float sourceWidth, float sourceHeight)
    {
        return BeatPlateRect(sourceX, sourceY, sourceWidth, sourceHeight);
    }

    private static string MoodEnglishName(int mood)
    {
        switch (mood)
        {
            case 1: return "SPACE";
            case 2: return "PRESSURE";
            case 3: return "DREAM";
            case 4: return "RADIO";
            default: return "RAW";
        }
    }

    private void DrawBeatChassisPanel(Rect rect, bool screws)
    {
        GUI.color = new Color(.008f, .006f, .018f, .82f);
        GUI.DrawTexture(new Rect(rect.x + 5f, rect.y + 7f, rect.width, rect.height), whiteTexture);
        GUI.color = new Color(.19f, .13f, .27f);
        GUI.DrawTexture(rect, whiteTexture);
        GUI.color = beatMetal;
        GUI.DrawTexture(new Rect(rect.x + 3f, rect.y + 3f, rect.width - 6f, rect.height - 6f), whiteTexture);
        GUI.color = new Color(.58f, .39f, .68f, .42f);
        GUI.DrawTexture(new Rect(rect.x + 5f, rect.y + 5f, rect.width - 10f, 2f), whiteTexture);
        GUI.color = new Color(.05f, .025f, .075f, .55f);
        GUI.DrawTexture(new Rect(rect.x + 5f, rect.yMax - 7f, rect.width - 10f, 2f), whiteTexture);
        if (screws)
        {
            DrawBeatScrew(new Vector2(rect.x + 11f, rect.y + 11f));
            DrawBeatScrew(new Vector2(rect.xMax - 11f, rect.y + 11f));
            DrawBeatScrew(new Vector2(rect.x + 11f, rect.yMax - 11f));
            DrawBeatScrew(new Vector2(rect.xMax - 11f, rect.yMax - 11f));
        }
        GUI.color = Color.white;
    }

    private void DrawBeatScreenPanel(Rect rect)
    {
        GUI.color = new Color(.18f, .12f, .27f);
        GUI.DrawTexture(rect, whiteTexture);
        GUI.color = new Color(.010f, .012f, .025f);
        GUI.DrawTexture(new Rect(rect.x + 3f, rect.y + 3f, rect.width - 6f, rect.height - 6f), whiteTexture);
        GUI.color = new Color(.58f, .42f, .68f, .22f);
        GUI.DrawTexture(new Rect(rect.x + 5f, rect.y + 5f, rect.width - 10f, 1f), whiteTexture);
        GUI.color = Color.white;
    }

    private void DrawBeatModulePanel(Rect rect, string title)
    {
        GUI.color = new Color(.16f, .105f, .23f);
        GUI.DrawTexture(rect, whiteTexture);
        GUI.color = new Color(.035f, .040f, .080f);
        GUI.DrawTexture(new Rect(rect.x + 3f, rect.y + 3f, rect.width - 6f, rect.height - 6f), whiteTexture);
        GUI.color = new Color(.42f, .28f, .52f, .52f);
        GUI.DrawTexture(new Rect(rect.x + 5f, rect.y + 5f, rect.width - 10f, 2f), whiteTexture);
        GUI.color = beatLavender;
        GUI.DrawTexture(new Rect(rect.x + 14f, rect.y + 17f, 8f, 8f), whiteTexture);
        GUI.color = new Color(.88f, .82f, .94f);
        GUI.Label(new Rect(rect.x + 30f, rect.y + 9f, 180f, 26f), title, phoneContactNameStyle);
        GUI.color = new Color(.45f, .30f, .54f, .52f);
        GUI.DrawTexture(new Rect(rect.x + 105f, rect.y + 22f, rect.width - 122f, 2f), whiteTexture);
        GUI.color = Color.white;
    }

    private void DrawBeatScrew(Vector2 center)
    {
        GUI.color = new Color(.02f, .015f, .035f);
        GUI.DrawTexture(new Rect(center.x - 5f, center.y - 5f, 10f, 10f), whiteTexture);
        GUI.color = new Color(.48f, .40f, .56f);
        GUI.DrawTexture(new Rect(center.x - 3f, center.y - 3f, 6f, 6f), whiteTexture);
        GUI.color = new Color(.10f, .07f, .14f);
        GUI.DrawTexture(new Rect(center.x - 2f, center.y, 4f, 1f), whiteTexture);
    }

    private void DrawBeatWaveform(Rect rect)
    {
        var centerY = rect.center.y;
        var movement = beatSource != null && beatSource.isPlaying ? Time.unscaledTime * 4.2f : 0f;
        for (var index = 0; index < 34; index++)
        {
            var x = rect.x + 10f + index * (rect.width - 20f) / 34f;
            var wave = .5f + .5f * Mathf.Sin(index * 1.37f + movement);
            var noise = .35f + .65f * Hash01(index * 83 + beatIndex * 19);
            var height = 4f + wave * noise * 24f;
            GUI.color = new Color(beatIce.r, beatIce.g, beatIce.b, .46f + wave * .42f);
            GUI.DrawTexture(new Rect(Mathf.Round(x), Mathf.Round(centerY - height * .5f), 3f,
                Mathf.Round(height)), whiteTexture);
        }
        GUI.color = Color.white;
    }

    private void DrawMiniStereoMeter(Rect rect)
    {
        for (var row = 0; row < 2; row++)
        {
            var energy = beatSource != null && beatSource.isPlaying
                ? .48f + .38f * (.5f + .5f * Mathf.Sin(Time.unscaledTime * (4.1f + row) + row))
                : .18f;
            for (var segment = 0; segment < 10; segment++)
            {
                GUI.color = segment / 10f < energy
                    ? (segment > 7 ? beatRose : beatIce)
                    : new Color(.10f, .10f, .18f);
                GUI.DrawTexture(new Rect(rect.x + segment * 6f, rect.y + row * 14f, 4f, 7f), whiteTexture);
            }
        }
        GUI.color = Color.white;
    }

    private void DrawBeatAdvanceButton()
    {
        var back = BeatPlateScreenRect(106f, 780f, 102f, 138f);
        if (DrawPlateTransportControl(back, false, beatRose))
        {
            beatSource.Stop();
            freeSessionMode = false;
            NavigateBack();
            return;
        }

        // Match the actual generated metal frame instead of the wider placeholder
        // bounds. The face is centered around source X=1337, so both caption lines
        // share that same optical center.
        var advance = BeatPlateScreenRect(1234f, 768f, 210f, 150f);
        if (tutorialRunActive)
            tutorialBeatSaveRect = advance;
        var wasEnabled = GUI.enabled;
        if (tutorialRunActive && (!tutorialBeatEdited || !tutorialMelodyAdded || !tutorialBeatPreviewed))
            GUI.enabled = false;
        var tutorialLocked = tutorialRunActive &&
                             (!tutorialBeatEdited || !tutorialMelodyAdded || !tutorialBeatPreviewed);
        var saveLineOne = tutorialLocked ? "FINISH" : "SAVE BEAT /";
        var saveLineTwo = tutorialLocked ? "TUTORIAL" : "RECORD";
        if (DrawPlateCaptionControl(advance,
                BeatPlateScreenRect(1248f, 810f, 178f, 30f), saveLineOne,
                BeatPlateScreenRect(1248f, 846f, 178f, 30f), saveLineTwo,
                true, beatRose))
        {
            stage = Stage.Lyrics;
            status = "不用押韵。写日记、背菜单、乱说都可以。";
        }
        GUI.enabled = wasEnabled;
    }

    private bool DrawPlateTransportControl(Rect rect, bool selected, Color accent)
    {
        var interactive = GUI.enabled;
        var hovered = interactive && rect.Contains(Event.current.mousePosition);
        var pressed = hovered && Event.current.type == EventType.MouseDown && Event.current.button == 0;
        var face = new Rect(rect.x + rect.width * .12f, rect.y + rect.height * .12f + (pressed ? 2f : 0f),
            rect.width * .76f, rect.height * .73f);

        if ((selected || hovered) && studioLampGlowTexture != null)
        {
            GUI.color = new Color(accent.r, accent.g, accent.b, hovered ? .22f : .12f);
            GUI.DrawTexture(new Rect(face.x - face.width * .12f, face.y - face.height * .18f,
                face.width * 1.24f, face.height * 1.36f), studioLampGlowTexture);
        }
        if (selected || hovered)
        {
            GUI.color = new Color(accent.r, accent.g, accent.b, hovered ? .78f : .52f);
            GUI.DrawTexture(new Rect(face.x + 2f, face.y + 2f, face.width - 4f, 1f), whiteTexture);
        }

        // Button glyphs and captions are baked into BeatHardwarePlateBaked.png.
        // Only interaction feedback is drawn at runtime so the typography stays
        // pixel-identical to the lyric editor at every resolution.
        GUI.color = Color.white;
        if (hovered) UseHandCursor(rect);
        return GUI.Button(rect, GUIContent.none, GUIStyle.none);
    }

    private bool DrawPlateCaptionControl(Rect rect, Rect firstLineRect, string firstLine,
        Rect secondLineRect, string secondLine, bool selected, Color accent)
    {
        var interactive = GUI.enabled;
        var hovered = interactive && rect.Contains(Event.current.mousePosition);
        var pressed = hovered && Event.current.type == EventType.MouseDown && Event.current.button == 0;
        if ((selected || hovered) && studioLampGlowTexture != null)
        {
            GUI.color = new Color(accent.r, accent.g, accent.b, hovered ? .20f : .11f);
            GUI.DrawTexture(new Rect(rect.x + rect.width * .10f, rect.y + rect.height * .08f,
                rect.width * .80f, rect.height * .82f), studioLampGlowTexture);
        }
        var needsTutorialOverlay = firstLine != "SAVE BEAT /" || secondLine != "RECORD";
        if (needsTutorialOverlay)
        {
            GUI.color = new Color(.105f, .025f, .070f, .94f);
            GUI.DrawTexture(new Rect(rect.x + rect.width * .16f, rect.y + rect.height * .25f,
                rect.width * .68f, rect.height * .48f), whiteTexture);
            GUI.color = interactive
                ? new Color(accent.r, accent.g, accent.b, .96f)
                : new Color(.36f, .34f, .40f);
            GUI.Label(new Rect(firstLineRect.x, firstLineRect.y + (pressed ? 2f : 0f),
                firstLineRect.width, firstLineRect.height), firstLine, beatHardwareSmallLabelStyle);
            GUI.Label(new Rect(secondLineRect.x, secondLineRect.y + (pressed ? 2f : 0f),
                secondLineRect.width, secondLineRect.height), secondLine, beatHardwareSmallLabelStyle);
        }
        GUI.color = Color.white;
        if (hovered) UseHandCursor(rect);
        return GUI.Button(rect, GUIContent.none, GUIStyle.none);
    }

    private void DrawPixelTransportGlyph(Rect rect, int glyph)
    {
        var unit = Mathf.Max(2f, Mathf.Floor(Mathf.Min(rect.width, rect.height) / 9f));
        var center = rect.center;
        if (glyph == 2)
        {
            GUI.DrawTexture(new Rect(center.x - unit * 2f, center.y - unit * 2.5f,
                unit * 1.25f, unit * 5f), whiteTexture);
            GUI.DrawTexture(new Rect(center.x + unit * .75f, center.y - unit * 2.5f,
                unit * 1.25f, unit * 5f), whiteTexture);
            return;
        }

        var pointsRight = glyph == 1;
        for (var column = 0; column < 5; column++)
        {
            // A triangle is tallest at its base and shortest at its tip.
            // PLAY points right; BACK points left.
            var logicalColumn = pointsRight ? 4 - column : column;
            var height = unit * (1f + logicalColumn);
            var x = center.x + (column - 2f) * unit;
            GUI.DrawTexture(new Rect(x, center.y - height * .5f, unit, height), whiteTexture);
        }
    }

    private bool DrawPlateKnobControl(Rect rect, Color accent, string tooltip)
    {
        var interactive = GUI.enabled;
        var hovered = interactive && rect.Contains(Event.current.mousePosition);
        var pressed = hovered && Event.current.type == EventType.MouseDown && Event.current.button == 0;
        if (hovered && studioLampGlowTexture != null)
        {
            GUI.color = new Color(accent.r, accent.g, accent.b, .12f);
            GUI.DrawTexture(new Rect(rect.center.x - rect.width * .30f,
                rect.center.y - rect.width * .30f + (pressed ? 2f : 0f),
                rect.width * .60f, rect.width * .60f), studioLampGlowTexture);
        }
        if (hovered)
        {
            GUI.color = accent;
            GUI.DrawTexture(new Rect(rect.xMax - 13f, rect.y + 8f, 5f, 5f), whiteTexture);
            UseHandCursor(rect);
        }
        GUI.color = Color.white;
        return GUI.Button(rect, new GUIContent("", tooltip), GUIStyle.none);
    }

    private bool DrawBeatModeTab(Rect rect, string label, bool selected)
    {
        var hovered = rect.Contains(Event.current.mousePosition);
        var pressed = hovered && Event.current.type == EventType.MouseDown && Event.current.button == 0;
        var drawn = DrawPhoneInsetPanel(rect,
            selected ? new Color(.105f, .062f, .14f) : new Color(.038f, .030f, .050f),
            hovered, pressed);
        GUI.color = selected ? acid : new Color(.31f, .18f, .38f);
        GUI.DrawTexture(new Rect(drawn.x + 3f, drawn.y + 3f, drawn.width - 6f, 3f), whiteTexture);
        GUI.DrawTexture(new Rect(drawn.x + 16f, drawn.center.y - 3f, 6f, 6f), whiteTexture);
        GUI.color = selected ? Color.white : new Color(.66f, .63f, .71f);
        GUI.Label(new Rect(drawn.x + 28f, drawn.y + 6f, drawn.width - 42f, drawn.height - 12f),
            label, beatButtonLabelStyle);
        GUI.color = Color.white;
        if (hovered) UseHandCursor(rect);
        return GUI.Button(rect, GUIContent.none, GUIStyle.none);
    }

    private bool DrawBeatHardwareButton(Rect rect, string label, bool selected)
    {
        var interactive = GUI.enabled;
        var hovered = interactive && rect.Contains(Event.current.mousePosition);
        var pressed = hovered && Event.current.type == EventType.MouseDown && Event.current.button == 0;
        var drawn = new Rect(rect.x, rect.y + (pressed ? 2f : 0f), rect.width, rect.height - (pressed ? 2f : 0f));
        GUI.color = new Color(.012f, .008f, .025f);
        GUI.DrawTexture(new Rect(drawn.x + 3f, drawn.y + 5f, drawn.width, drawn.height), whiteTexture);
        GUI.color = hovered
            ? new Color(.18f, .16f, .29f)
            : selected ? new Color(.08f, .18f, .24f) : new Color(.070f, .060f, .125f);
        GUI.DrawTexture(drawn, whiteTexture);
        GUI.color = selected ? beatIce : new Color(.40f, .29f, .50f);
        GUI.DrawTexture(new Rect(drawn.x + 2f, drawn.y + 2f, drawn.width - 4f, 3f), whiteTexture);
        GUI.color = new Color(.65f, .53f, .72f, .45f);
        GUI.DrawTexture(new Rect(drawn.x + 3f, drawn.y + 6f, 2f, drawn.height - 10f), whiteTexture);
        GUI.color = selected ? beatRose : beatLavender;
        GUI.DrawTexture(new Rect(drawn.x + 10f, drawn.y + 11f, 6f, 6f), whiteTexture);
        GUI.color = interactive ? new Color(.93f, .90f, .96f) : new Color(.38f, .37f, .42f);
        GUI.Label(new Rect(drawn.x + 20f, drawn.y + 7f, drawn.width - 30f, drawn.height - 14f),
            label, beatButtonLabelStyle);
        GUI.color = Color.white;
        if (hovered) UseHandCursor(rect);
        return GUI.Button(rect, GUIContent.none, GUIStyle.none);
    }

    private void DrawBeatDrumRack(Rect rack)
    {
        var visibleTracks = new[] { 0, 1, 2 };
        const float padStartSourceX = 278f;
        const float padPitchSource = 43f;
        const float padWidthSource = 38f;
        const float padHeightSource = 62f;
        var gridX = BeatPlateRect(padStartSourceX, 0f, 0f, 0f).x;
        var stepPitch = BeatPlateRect(0f, 0f, padPitchSource, 0f).width;
        var stepWidth = BeatPlateRect(0f, 0f, padWidthSource, 0f).width;
        var rowCenters = new[] { 398f, 511f, 625f };

        // 生成底板误画成了 15 格。用底板自己的材质重铺严格的 16 格，
        // 视觉按钮、灯光、播放头和点击判定从此共用同一组坐标。
        for (var shownRow = 0; shownRow < visibleTracks.Length; shownRow++)
        {
            var rowCenterSource = rowCenters[shownRow];
            var tray = BeatPlateRect(270f, rowCenterSource - 40f, 693f, 80f);
            DrawBeatPlateCrop(tray, new Rect(334f, 302f, 410f, 37f));
            GUI.color = new Color(.42f, .30f, .51f, .42f);
            GUI.DrawTexture(new Rect(tray.x, tray.y, tray.width, 1f), whiteTexture);
            GUI.color = new Color(0f, 0f, 0f, .58f);
            GUI.DrawTexture(new Rect(tray.x, tray.yMax - 2f, tray.width, 2f), whiteTexture);
            GUI.color = Color.white;

            for (var step = 0; step < 16; step++)
            {
                var physicalPad = BeatPlateRect(
                    padStartSourceX + step * padPitchSource,
                    rowCenterSource - padHeightSource * .5f,
                    padWidthSource, padHeightSource);
                DrawBeatPlateCrop(physicalPad, new Rect(279f, 365f, 48f, 61f));
            }
        }

        for (var step = 0; step < 16; step++)
        {
            var marker = (step + 1).ToString();
            GUI.color = step == currentBeatStep ? beatIce :
                step % 4 == 0 ? new Color(.86f, .79f, .91f) : new Color(.48f, .45f, .56f);
            GUI.Label(new Rect(gridX + step * stepPitch,
                    BeatPlateRect(0f, 320f, 0f, 24f).y, stepWidth, 18f),
                marker, phoneNavStyle);
        }
        GUI.color = Color.white;

        for (var shownRow = 0; shownRow < visibleTracks.Length; shownRow++)
        {
            var track = visibleTracks[shownRow];
            var rowCenter = BeatPlateRect(0f, rowCenters[shownRow], 0f, 0f).y;
            var flashed = Time.unscaledTime < padFlashUntil[track];
            GUI.color = flashed ? beatIce : new Color(.90f, .86f, .94f);
            // The title and icon share the same x=199 source-pixel axis.
            GUI.Label(BeatPlateRect(132f, rowCenters[shownRow] - 39f, 134f, 25f),
                trackNames[track], beatTrackTitleStyle);
            GUI.color = Color.white;
            DrawBeatTrackIcon(BeatPlateRect(159f, rowCenters[shownRow] - 7f, 80f, 48f), shownRow);

            for (var step = 0; step < 16; step++)
            {
                var cell = new Rect(gridX + step * stepPitch,
                    BeatPlateRect(0f, rowCenters[shownRow] - padHeightSource * .5f, 0f, 0f).y,
                    stepWidth, BeatPlateRect(0f, 0f, 0f, padHeightSource).height);
                if (tutorialRunActive && track == 0 && step == 1)
                    tutorialBeatKickRect = TutorialContentRect(cell);
                if (!DrawPlateStepButton(cell, pattern[track, step],
                        step == currentBeatStep,
                        $"{trackNames[track]} · 第 {step / 4 + 1} 拍第 {step % 4 + 1} 格"))
                    continue;
                pattern[track, step] = !pattern[track, step];
                if (tutorialRunActive)
                    tutorialBeatEdited = true;
                padFlashUntil[track] = Time.unscaledTime + .28f;
                var editAction = pattern[track, step] ? "已添加" : "已移除";
                RebuildBeat(step);
                status = $"{trackNames[track]} {editAction}：第 {step / 4 + 1} 拍的第 {step % 4 + 1} 小格";
            }
            DrawPlateVolumeControl(shownRow, track);
        }
    }

    private void DrawBeatTrackIcon(Rect destination, int iconIndex)
    {
        if (beatTrackIconsTexture == null) return;
        var clamped = Mathf.Clamp(iconIndex, 0, 2);
        Rect sourcePixels;
        switch (clamped)
        {
            case 1:
                sourcePixels = new Rect(801f, 207f, 430f, 352f);
                break;
            case 2:
                sourcePixels = new Rect(1417f, 195f, 430f, 371f);
                break;
            default:
                sourcePixels = new Rect(193f, 206f, 369f, 349f);
                break;
        }
        var uv = new Rect(
            sourcePixels.x / beatTrackIconsTexture.width,
            1f - (sourcePixels.y + sourcePixels.height) / beatTrackIconsTexture.height,
            sourcePixels.width / beatTrackIconsTexture.width,
            sourcePixels.height / beatTrackIconsTexture.height);
        GUI.color = Color.white;
        GUI.DrawTextureWithTexCoords(destination, beatTrackIconsTexture, uv, true);
    }

    private void DrawBeatPlateCrop(Rect destination, Rect sourcePixels)
    {
        if (beatHardwarePlateTexture == null) return;
        var uv = new Rect(
            sourcePixels.x / beatHardwarePlateTexture.width,
            1f - (sourcePixels.y + sourcePixels.height) / beatHardwarePlateTexture.height,
            sourcePixels.width / beatHardwarePlateTexture.width,
            sourcePixels.height / beatHardwarePlateTexture.height);
        GUI.color = Color.white;
        GUI.DrawTextureWithTexCoords(destination, beatHardwarePlateTexture, uv, true);
    }

    private bool DrawPlateStepButton(Rect rect, bool active, bool playhead, string tooltip)
    {
        var interactive = GUI.enabled;
        var hovered = interactive && rect.Contains(Event.current.mousePosition);
        var pressed = hovered && Event.current.type == EventType.MouseDown && Event.current.button == 0;
        var inset = new Rect(rect.x + 5f, rect.y + 6f + (pressed ? 2f : 0f),
            rect.width - 10f, rect.height - 13f);

        if (hovered && !active)
        {
            GUI.color = new Color(beatLavender.r, beatLavender.g, beatLavender.b, .14f);
            GUI.DrawTexture(inset, whiteTexture);
        }
        if (active)
        {
            if (studioLampGlowTexture != null)
            {
                GUI.color = new Color(beatIce.r, beatIce.g, beatIce.b, .34f);
                GUI.DrawTexture(new Rect(inset.center.x - rect.width * .66f,
                    inset.center.y - rect.width * .66f, rect.width * 1.32f, rect.width * 1.32f),
                    studioLampGlowTexture);
            }
            GUI.color = new Color(.25f, .72f, .82f, .10f);
            GUI.DrawTexture(new Rect(inset.x + 2f, inset.y + 2f, inset.width - 4f, inset.height - 4f),
                whiteTexture);
            GUI.color = new Color(.30f, .78f, .88f, .52f);
            GUI.DrawTexture(new Rect(inset.center.x - 5f, inset.center.y - 7f, 10f, 14f), whiteTexture);
            GUI.color = new Color(.82f, 1f, 1f);
            GUI.DrawTexture(new Rect(inset.center.x - 2f, inset.center.y - 5f, 4f, 8f), whiteTexture);
        }
        if (playhead)
        {
            GUI.color = new Color(beatIce.r, beatIce.g, beatIce.b, .72f);
            GUI.DrawTexture(new Rect(rect.center.x, rect.y - 13f, 1f, rect.height + 26f), whiteTexture);
        }
        GUI.color = Color.white;
        if (hovered) UseHandCursor(rect);
        return GUI.Button(rect, new GUIContent("", tooltip), GUIStyle.none);
    }

    private void DrawPlateVolumeControl(int shownRow, int track)
    {
        // These three generated modules are not spaced at the old drum-row
        // pitch. Address every LCD and button by its measured source pixels;
        // deriving them from the former knob centers caused a different
        // vertical error on every row.
        var moduleY = new[] { 318f, 451f, 572f };
        var fieldY = new[] { 342f, 475f, 596f };
        var buttonY = new[] { 396f, 529f, 649f };
        shownRow = Mathf.Clamp(shownRow, 0, 2);
        DrawBakedVolumeInputControl(
            BeatPlateRect(964f, moduleY[shownRow], 86f, 113f),
            BeatPlateRect(977f, fieldY[shownRow], 62f, 45f),
            BeatPlateRect(974f, buttonY[shownRow], 35f, 32f),
            BeatPlateRect(1010f, buttonY[shownRow], 35f, 32f),
            track);
    }

    private static float VolumeKnobAngle(float normalized)
    {
        // Standard 270° knob path: lower-left -> top -> lower-right.
        return Mathf.Lerp(2.35f, 7.07f, Mathf.Clamp01(normalized));
    }

    private static string BeatTrackRole(int track)
    {
        switch (track)
        {
            case 0: return "PUNCH";
            case 1: return "BACKBEAT";
            case 2: return "MOTION";
            case 4: return "LOW END";
            default: return "TONE";
        }
    }

    private bool DrawBeatStepButton(Rect rect, bool active, bool playhead, bool downbeat, string tooltip)
    {
        var hovered = rect.Contains(Event.current.mousePosition);
        var pressed = hovered && Event.current.type == EventType.MouseDown && Event.current.button == 0;
        var drawn = new Rect(rect.x, rect.y + (pressed ? 2f : 0f), rect.width, rect.height - (pressed ? 2f : 0f));

        GUI.color = new Color(.006f, .005f, .015f);
        GUI.DrawTexture(new Rect(drawn.x + 2f, drawn.y + 4f, drawn.width, drawn.height), whiteTexture);
        GUI.color = playhead ? beatIceSoft :
            downbeat ? new Color(.31f, .22f, .39f) : new Color(.18f, .14f, .25f);
        GUI.DrawTexture(drawn, whiteTexture);
        GUI.color = active
            ? new Color(.095f, .25f, .31f)
            : hovered ? new Color(.13f, .11f, .20f) : new Color(.040f, .042f, .080f);
        GUI.DrawTexture(new Rect(drawn.x + 3f, drawn.y + 3f,
            drawn.width - 6f, drawn.height - 6f), whiteTexture);
        GUI.color = active ? new Color(beatIce.r, beatIce.g, beatIce.b, .22f) :
            new Color(.58f, .45f, .68f, .20f);
        GUI.DrawTexture(new Rect(drawn.x + 5f, drawn.y + 5f,
            drawn.width - 10f, 2f), whiteTexture);
        if (active)
        {
            GUI.color = new Color(beatIce.r, beatIce.g, beatIce.b, .22f);
            GUI.DrawTexture(new Rect(drawn.center.x - 9f, drawn.center.y - 9f, 18f, 18f), whiteTexture);
            GUI.color = beatIce;
            GUI.DrawTexture(new Rect(drawn.center.x - 5f, drawn.center.y - 5f, 10f, 10f), whiteTexture);
            GUI.color = new Color(.92f, 1f, 1f);
            GUI.DrawTexture(new Rect(drawn.center.x - 2f, drawn.center.y - 3f, 4f, 4f), whiteTexture);
        }
        if (playhead)
        {
            GUI.color = beatIce;
            GUI.DrawTexture(new Rect(drawn.x + 2f, drawn.y, drawn.width - 4f, 2f), whiteTexture);
            GUI.DrawTexture(new Rect(drawn.x, drawn.y + 2f, 2f, drawn.height - 4f), whiteTexture);
        }
        GUI.color = Color.white;
        if (hovered) UseHandCursor(rect);
        return GUI.Button(rect, new GUIContent("", tooltip), GUIStyle.none);
    }

    private void DrawBeatVolumeKnob(Rect rect, int track)
    {
        var input = Event.current;
        if (GUI.enabled && rect.Contains(input.mousePosition) &&
            (input.type == EventType.MouseDown || input.type == EventType.MouseDrag) &&
            input.button == 0)
        {
            trackVolumes[track] = Mathf.Clamp01(1f - (input.mousePosition.y - rect.y) / rect.height) * 1.8f;
            trackMixDirty = true;
            input.Use();
        }
        if (GUI.enabled && rect.Contains(input.mousePosition)) UseHandCursor(rect);

        var normalized = Mathf.Clamp01(trackVolumes[track] / 1.8f);
        var size = Mathf.Min(28f, rect.height - 16f);
        var knob = new Rect(rect.center.x - size * .5f, rect.y + 1f, size, size);
        GUI.color = new Color(.015f, .012f, .030f);
        GUI.DrawTexture(new Rect(knob.x - 4f, knob.y - 4f, knob.width + 8f, knob.height + 8f), whiteTexture);
        GUI.color = new Color(.31f, .22f, .39f);
        GUI.DrawTexture(new Rect(knob.x - 2f, knob.y - 2f, knob.width + 4f, knob.height + 4f), whiteTexture);
        GUI.color = new Color(.055f, .055f, .11f);
        GUI.DrawTexture(knob, whiteTexture);
        var angle = VolumeKnobAngle(normalized);
        var markerX = knob.center.x + Mathf.Cos(angle) * (knob.width * .34f);
        var markerY = knob.center.y + Mathf.Sin(angle) * (knob.height * .34f);
        GUI.color = beatIce;
        GUI.DrawTexture(new Rect(Mathf.Round(markerX) - 2f, Mathf.Round(markerY) - 2f, 4f, 4f), whiteTexture);
        GUI.color = Color.white;
        GUI.Label(new Rect(rect.x, rect.yMax - 16f, rect.width, 16f),
            $"{Mathf.RoundToInt(trackVolumes[track] * 100f)}", phoneNavStyle);
    }

    private void DrawBeatVolumeSlider(Rect rect, int track)
    {
        var rail = new Rect(rect.x, rect.center.y - 3f, rect.width - 38f, 6f);
        var normalized = Mathf.Clamp01(trackVolumes[track] / 1.8f);
        var currentEvent = Event.current;
        if (rect.Contains(currentEvent.mousePosition) &&
            (currentEvent.type == EventType.MouseDown || currentEvent.type == EventType.MouseDrag) &&
            currentEvent.button == 0)
        {
            trackVolumes[track] = Mathf.Clamp01((currentEvent.mousePosition.x - rail.x) / rail.width) * 1.8f;
            normalized = trackVolumes[track] / 1.8f;
            trackMixDirty = true;
            currentEvent.Use();
        }
        if (rect.Contains(currentEvent.mousePosition)) UseHandCursor(rect);

        GUI.color = new Color(.015f, .012f, .020f);
        GUI.DrawTexture(new Rect(rail.x - 2f, rail.y - 2f, rail.width + 4f, rail.height + 4f), whiteTexture);
        GUI.color = new Color(.20f, .11f, .25f);
        GUI.DrawTexture(rail, whiteTexture);
        GUI.color = acid;
        GUI.DrawTexture(new Rect(rail.x, rail.y, rail.width * normalized, rail.height), whiteTexture);
        var knobX = rail.x + rail.width * normalized - 5f;
        GUI.color = new Color(.48f, .31f, .55f);
        GUI.DrawTexture(new Rect(knobX, rail.y - 6f, 10f, 18f), whiteTexture);
        GUI.color = new Color(.91f, .87f, .94f);
        GUI.DrawTexture(new Rect(knobX + 2f, rail.y - 4f, 6f, 3f), whiteTexture);
        GUI.color = Color.white;
        GUI.Label(new Rect(rail.xMax + 7f, rect.y, 35f, rect.height),
            $"{Mathf.RoundToInt(trackVolumes[track] * 100f)}", phoneNavStyle);
    }

    private void DrawBeatPlayhead()
    {
        GUILayout.BeginHorizontal();
        GUILayout.Label("时间 →", smallStyle, GUILayout.Width(112), GUILayout.Height(24));
        for (var step = 0; step < 16; step++)
        {
            var old = GUI.backgroundColor;
            GUI.backgroundColor = step == currentBeatStep
                ? beatColors[beatIndex]
                : (step % 4 == 0 ? new Color(.38f, .30f, .48f) : new Color(.13f, .12f, .17f));
            var marker = step % 4 == 0 ? $"拍{step / 4 + 1}" :
                step % 4 == 2 ? "&" : "·";
            GUILayout.Label(new GUIContent(step == currentBeatStep ? "▼" : marker,
                    $"第 {step / 4 + 1} 拍 · 第 {step % 4 + 1} 小格"),
                tagStyle, GUILayout.Width(42), GUILayout.Height(24));
            GUI.backgroundColor = old;
        }
        GUILayout.Label("音量", smallStyle, GUILayout.Width(120), GUILayout.Height(24));
        GUILayout.EndHorizontal();
        GUILayout.Space(5);
    }

    private void DrawMelodyRoll(Rect panel)
    {
        var grid = BeatPlateRect(1166f, 349f, 420f, 355f);
        if (tutorialRunActive)
            tutorialMelodyGridRect = TutorialContentRect(grid);

        var cellWidth = grid.width / 16f;
        var rowHeight = grid.height / 5f;
        var pitchLabels = new[] { "AIRY", "BRIGHT", "STEADY", "DARK", "DEEP" };
        var pitchTooltips = new[]
        {
            "AIRY｜最高、最轻。适合飘起来、很明亮的旋律。",
            "BRIGHT｜偏高、清晰。适合有精神、容易被记住的旋律。",
            "STEADY｜位于中间，最稳妥。第一次写旋律可以从这里开始。",
            "DARK｜偏低、偏沉。适合夜晚、压迫或更严肃的感觉。",
            "DEEP｜最低、最厚。适合增加重量感或给一句旋律收尾。"
        };
        // The label column occupies the narrow framed strip immediately left of
        // the note grid (source X 1098..1166). Keep the label bounds identical
        // to that strip so longer words such as BRIGHT stay inside the frame.
        var labelColumn = BeatPlateRect(1098f, 349f, 68f, 355f);
        for (var row = 0; row < 5; row++)
        {
            var rowRect = new Rect(labelColumn.x, labelColumn.y + row * rowHeight,
                grid.xMax - labelColumn.x, rowHeight);
            var hovered = rowRect.Contains(Event.current.mousePosition);
            if (hovered)
            {
                GUI.color = new Color(beatIce.r, beatIce.g, beatIce.b, .075f);
                GUI.DrawTexture(rowRect, whiteTexture);
                GUI.color = new Color(beatIce.r, beatIce.g, beatIce.b, .58f);
                GUI.DrawTexture(new Rect(rowRect.x, rowRect.y, rowRect.width, 1f), whiteTexture);
                GUI.DrawTexture(new Rect(rowRect.x, rowRect.yMax - 1f, rowRect.width, 1f), whiteTexture);
            }
            GUI.color = row == 2 ? new Color(.90f, .82f, .94f) : beatLavender;
            GUI.Label(new Rect(labelColumn.x, rowRect.y, labelColumn.width, rowHeight),
                pitchLabels[row], phoneNavStyle);
            GUI.Label(rowRect, new GUIContent("", pitchTooltips[row]), GUIStyle.none);
        }

        DrawMelodyComputerNoise(grid, false);

        for (var pitch = 0; pitch < 5; pitch++)
        {
            for (var step = 0; step < 16; step++)
            {
                var noteLength = melodyLaneLengths[pitch, step];
                if (noteLength <= 0) continue;
                var row = 4 - pitch;
                var note = new Rect(
                    grid.x + step * cellWidth + 2f,
                    grid.y + row * rowHeight + rowHeight * .34f,
                    Mathf.Max(5f, Mathf.Min(noteLength, 16 - step) * cellWidth - 4f),
                    Mathf.Max(7f, rowHeight * .32f));
                GUI.color = new Color(0f, 0f, 0f, .62f);
                GUI.DrawTexture(new Rect(note.x + 2f, note.y + 3f,
                    note.width, note.height), whiteTexture);
                if (studioLampGlowTexture != null)
                {
                    GUI.color = new Color(beatIce.r, beatIce.g, beatIce.b, .27f);
                    GUI.DrawTexture(new Rect(note.x - 8f, note.y - note.height,
                        note.width + 16f, note.height * 3f), studioLampGlowTexture);
                }
                GUI.color = new Color(.12f, .42f, .53f, .92f);
                GUI.DrawTexture(new Rect(note.x - 1f, note.y - 1f,
                    note.width + 2f, note.height + 2f), whiteTexture);
                GUI.color = step == melodyDragStart && pitch == melodyDragPitch
                    ? new Color(.77f, 1f, 1f)
                    : new Color(.33f, .80f, .90f);
                GUI.DrawTexture(note, whiteTexture);
                GUI.color = new Color(.88f, 1f, 1f, .68f);
                GUI.DrawTexture(new Rect(note.x + 3f, note.y + 2f,
                    Mathf.Max(1f, note.width - 6f), 1f), whiteTexture);
            }
        }

        if (currentBeatStep >= 0)
        {
            var playheadX = grid.x + currentBeatStep * cellWidth;
            GUI.color = new Color(beatIce.r, beatIce.g, beatIce.b, .08f);
            GUI.DrawTexture(new Rect(playheadX - 3f, grid.y - 5f, 7f, grid.height + 10f), whiteTexture);
            GUI.color = new Color(beatIce.r, beatIce.g, beatIce.b, .70f);
            GUI.DrawTexture(new Rect(playheadX, grid.y - 5f, 1f, grid.height + 10f), whiteTexture);
        }
        DrawMelodyComputerNoise(grid, true);
        GUI.color = Color.white;

        var currentEvent = Event.current;
        if (GUI.enabled && grid.Contains(currentEvent.mousePosition) &&
            (currentEvent.type == EventType.MouseDown || currentEvent.type == EventType.MouseDrag))
        {
            var pointedStep = Mathf.Clamp(Mathf.FloorToInt(
                (currentEvent.mousePosition.x - grid.x) / cellWidth), 0, 15);
            var pointedRow = Mathf.Clamp(Mathf.FloorToInt(
                (currentEvent.mousePosition.y - grid.y) / rowHeight), 0, 4);
            var pointedPitch = 4 - pointedRow;
            if (currentEvent.type == EventType.MouseDown && currentEvent.button == 1)
            {
                var existing = FindMelodyNoteAt(pointedStep, pointedPitch);
                if (existing >= 0)
                {
                    melodyLaneLengths[pointedPitch, existing] = 0;
                    RefreshPrimaryMelodyNote(existing);
                    RebuildBeat(existing);
                    status = $"已删除第 {existing / 4 + 1} 拍的旋律音符";
                }
                currentEvent.Use();
            }
            else if (currentEvent.button == 0)
            {
                if (currentEvent.type == EventType.MouseDown)
                {
                    melodyDragStart = FindMelodyNoteAt(pointedStep, pointedPitch);
                    if (melodyDragStart < 0)
                    {
                        melodyDragStart = pointedStep;
                        melodyLaneLengths[pointedPitch, melodyDragStart] = 1;
                    }
                    melodyDragPitch = pointedPitch;
                }
                if (melodyDragStart >= 0)
                {
                    if (melodyDragPitch != pointedPitch)
                    {
                        var previousLength =
                            melodyLaneLengths[melodyDragPitch, melodyDragStart];
                        melodyLaneLengths[melodyDragPitch, melodyDragStart] = 0;
                        melodyLaneLengths[pointedPitch, melodyDragStart] =
                            Mathf.Max(1, previousLength);
                        melodyDragPitch = pointedPitch;
                    }
                    melodyLaneLengths[melodyDragPitch, melodyDragStart] =
                        Mathf.Clamp(pointedStep - melodyDragStart + 1, 1, 16 - melodyDragStart);
                    RefreshPrimaryMelodyNote(melodyDragStart, melodyDragPitch);
                }
                currentEvent.Use();
            }
        }
        if (GUI.enabled && grid.Contains(currentEvent.mousePosition))
            UseHandCursor(grid);
        if (GUI.enabled && currentEvent.type == EventType.MouseUp && melodyDragStart >= 0)
        {
            var completedStep = melodyDragStart;
            melodyDragStart = -1;
            var completedPitch = melodyDragPitch;
            melodyDragPitch = -1;
            RebuildBeat(completedStep);
            status = $"旋律音符已保存：第 {completedStep / 4 + 1} 拍开始，长度 " +
                     $"{melodyLaneLengths[Mathf.Clamp(completedPitch, 0, 4), completedStep]} 格";
            currentEvent.Use();
        }
    }

    private void DrawMelodyComputerNoise(Rect screen, bool foreground)
    {
        if (!foreground)
        {
            GUI.color = new Color(0f, 0f, 0f, .08f);
            for (var y = screen.y + 2f; y < screen.yMax; y += 4f)
                GUI.DrawTexture(new Rect(screen.x, y, screen.width, 1f), whiteTexture);
        }

        var frame = Mathf.FloorToInt(Time.unscaledTime * (foreground ? 13f : 7f));
        var count = foreground ? 13 : 20;
        for (var index = 0; index < count; index++)
        {
            var seed = frame * 97 + index * 173 + (foreground ? 619 : 0);
            var x = screen.x + Hash01(seed) * screen.width;
            var y = screen.y + Hash01(seed + 41) * screen.height;
            var width = foreground && index % 5 == 0 ? 5f + Hash01(seed + 7) * 16f : 1f + Hash01(seed + 11) * 3f;
            GUI.color = foreground
                ? new Color(.55f, .88f, 1f, .07f + Hash01(seed + 19) * .08f)
                : new Color(.76f, .58f, .92f, .035f + Hash01(seed + 23) * .06f);
            GUI.DrawTexture(new Rect(Mathf.Round(x), Mathf.Round(y), Mathf.Round(width), 1f), whiteTexture);
        }

        if (foreground && Mathf.Sin(Time.unscaledTime * 2.63f) > .91f)
        {
            var bandY = screen.y + Hash01(frame * 29) * screen.height;
            GUI.color = new Color(.48f, .83f, 1f, .075f);
            GUI.DrawTexture(new Rect(screen.x, Mathf.Round(bandY), screen.width, 2f), whiteTexture);
        }
        GUI.color = Color.white;
    }

    private int FindMelodyNoteAt(int step, int pitch)
    {
        for (var start = 0; start < 16; start++)
        {
            var length = melodyLaneLengths[pitch, start];
            if (length <= 0) continue;
            if (step >= start && step < start + length)
                return start;
        }
        return -1;
    }

    private void UpdateBeatGame()
    {
        if (showingPrologue || stage != Stage.Beat || phoneOpen || storeOpen ||
            beatSource == null || beatSource.clip == null || !beatSource.isPlaying)
        {
            currentBeatStep = -1;
            return;
        }

        var secondsPerBeat = 60f / beatBpms[beatIndex];
        var stepPosition = beatSource.time / secondsPerBeat * 4f;
        currentBeatStep = Mathf.FloorToInt(stepPosition) % 16;
    }

    private void HitLivePad(int track, float stepPosition)
    {
        var nearestAbsoluteStep = Mathf.RoundToInt(stepPosition);
        var targetStep = ((nearestAbsoluteStep % 16) + 16) % 16;
        var secondsPerStep = 60f / beatBpms[beatIndex] / 4f;
        var timingError = Mathf.Abs(stepPosition - nearestAbsoluteStep) * secondsPerStep;

        pattern[track, targetStep] = true;
        if (padPreviewClips != null && track < padPreviewClips.Length && padPreviewClips[track] != null)
            padSource.PlayOneShot(padPreviewClips[track], trackVolumes[track]);
        padFlashUntil[track] = Time.unscaledTime + .14f;
        rhythmHits++;
        if (timingError <= .025f)
        {
            rhythmJudgement = "PERFECT";
            rhythmCombo++;
            rhythmScore += 100 + Mathf.Min(rhythmCombo, 20) * 3;
        }
        else if (timingError <= .055f)
        {
            rhythmJudgement = "GOOD";
            rhythmCombo++;
            rhythmScore += 60 + Mathf.Min(rhythmCombo, 20);
        }
        else
        {
            rhythmJudgement = stepPosition < nearestAbsoluteStep ? "EARLY" : "LATE";
            rhythmCombo = 0;
            rhythmScore += 15;
        }
        rhythmBestCombo = Mathf.Max(rhythmBestCombo, rhythmCombo);
        rhythmJudgementUntil = Time.unscaledTime + .55f;
        RebuildBeat();
        status = $"{trackNames[track]} 落在第 {targetStep + 1} 格 · {rhythmJudgement} · BEST {rhythmBestCombo}";
    }

    private float RhythmGroove()
    {
        if (rhythmHits == 0) return 0f;
        return Mathf.Clamp(rhythmScore / (rhythmHits * 100f) * 100f, 0f, 100f);
    }

    private void BuildPadPreviewClips()
    {
        if (padPreviewClips != null && padPreviewStyle == beatIndex) return;
        var previewKick = StyleSample(styleKicks, beatIndex, kitKick);
        var previewSnare = StyleSample(styleSnares, beatIndex, kitSnare);
        var previewHat = StyleSample(styleHats, beatIndex, kitHat);
        var previewMelody = StyleSample(styleAccents, beatIndex, kitBass);
        var previewBass = StyleSample(styleBassSamples, beatIndex, kit808);
        var melodyClip = melodyInstrument == 0
            ? CreatePreviewClip("Pad Melody", previewMelody, 44100)
            : CreateInstrumentPreviewClip();
        padPreviewClips = new[]
        {
            CreatePreviewClip("Pad Kick", previewKick, 44100),
            CreatePreviewClip("Pad Snare", previewSnare, 44100),
            CreatePreviewClip("Pad Hat", previewHat, 22050),
            melodyClip,
            CreatePreviewClip("Pad 808", previewBass, 44100)
        };
        padPreviewStyle = beatIndex;
    }

    private AudioClip CreateInstrumentPreviewClip()
    {
        const int rate = 44100;
        var length = Mathf.RoundToInt(rate * .72f);
        var data = new float[length];
        var wave = melodyInstrument == 1 ? electricPianoWave :
            melodyInstrument == 2 ? hulusiWave :
            melodyInstrument == 3 ? acousticGuitarWave : neonDustWave;
        var frequency = melodyRoots[beatIndex] * 2f;
        for (var sample = 0; sample < length; sample++)
        {
            var t = sample / (float)rate;
            if (melodyInstrument == 1)
            {
                if (HasSampleBank(uprightPianoSamples))
                {
                    var body = ReadPitchedInstrumentSample(
                        uprightPianoSamples, uprightPianoSampleFrequencies,
                        frequency, t);
                    var brightness = ReadPitchedInstrumentSample(
                        uprightPianoSamples, uprightPianoSampleFrequencies,
                        frequency * 2f, t) * .13f;
                    var feltAttack = Mathf.Sin(2f * Mathf.PI * frequency * 5f * t) *
                                     Mathf.Exp(-t * 38f) * .08f;
                    data[sample] = (body * .94f + brightness + feltAttack) *
                                   Mathf.Clamp01(t * 80f) * .92f;
                }
                else
                {
                    var envelope = Mathf.Clamp01(t * 60f) * Mathf.Exp(-t * 2.4f);
                    var hammer = Mathf.Sin(2f * Mathf.PI * frequency * 4f * t) *
                                 Mathf.Exp(-t * 28f) * .28f;
                    data[sample] =
                        (ReadWavetable(wave, frequency, t) * .78f +
                         ReadWavetable(wave, frequency * .5f, t) * .18f +
                         hammer) * envelope * .86f;
                }
            }
            else if (melodyInstrument == 3)
            {
                if (HasSampleBank(greenGuitarSamples))
                    data[sample] = ReadPitchedInstrumentSample(
                        greenGuitarSamples, greenGuitarSampleFrequencies,
                        frequency, t) * Mathf.Clamp01(t * 100f);
                else
                {
                    var envelope = Mathf.Clamp01(t * 90f) * Mathf.Exp(-t * 5.8f);
                    var pick = Mathf.Sin(2f * Mathf.PI * frequency * 3.01f * t) *
                               Mathf.Exp(-t * 34f) * .38f;
                    data[sample] =
                        (ReadWavetable(wave, frequency, t) * .82f +
                         ReadWavetable(wave, frequency * 2.01f, t) * .16f +
                         pick) * envelope;
                }
            }
            else
            {
                var envelope = melodyInstrument == 2
                    ? Mathf.Min(1f, t * 8f) *
                      Mathf.Min(1f, (length - sample) / (rate * .16f))
                    : Mathf.Exp(-t * 5.5f);
                var vibrato = melodyInstrument == 2
                    ? 1f + Mathf.Sin(2f * Mathf.PI * 5.2f * t) * .008f
                    : 1f;
                data[sample] = melodyInstrument == 4
                    ? ReadSample(wave, sample) * envelope * .88f
                    : ReadWavetable(wave, frequency * vibrato, t) *
                      envelope * .72f;
            }
        }
        var clip = AudioClip.Create($"Pad {melodyInstrumentNames[melodyInstrument]}",
            length, 1, rate, false);
        clip.SetData(data, 0);
        return clip;
    }

    private static AudioClip CreatePreviewClip(string clipName, float[] source, int maximumSamples)
    {
        if (source == null || source.Length == 0) return null;
        var length = Mathf.Min(source.Length, maximumSamples);
        var preview = new float[length];
        Array.Copy(source, preview, length);
        var fadeSamples = Mathf.Min(2205, length);
        for (var i = 0; i < fadeSamples; i++)
            preview[length - 1 - i] *= i / (float)fadeSamples;
        var clip = AudioClip.Create(clipName, length, 1, 44100, false);
        clip.SetData(preview, 0);
        return clip;
    }

    private void ResetRhythmSession()
    {
        currentBeatStep = -1;
        rhythmCombo = 0;
        rhythmBestCombo = 0;
        rhythmScore = 0;
        rhythmHits = 0;
        rhythmJudgement = "READY";
        rhythmJudgementUntil = 0f;
        Array.Clear(padFlashUntil, 0, padFlashUntil.Length);
    }

    private static int DetectInitialGameLanguage()
    {
        switch (Application.systemLanguage)
        {
            case SystemLanguage.Chinese:
            case SystemLanguage.ChineseSimplified:
            case SystemLanguage.ChineseTraditional:
                return 0;
            case SystemLanguage.English:
                return 1;
            case SystemLanguage.Japanese:
                return 2;
            case SystemLanguage.Korean:
                return 3;
            default:
                return 4;
        }
    }

    private string WhisperLanguageCode()
    {
        return whisperLanguageCodes[Mathf.Clamp(gameLanguageIndex, 0, whisperLanguageCodes.Length - 1)];
    }

    private string BuildWhisperPrompt(bool includeLyricGuide = true)
    {
        string prompt;
        switch (WhisperLanguageCode())
        {
            case "zh": prompt = "这是一段中文说唱录音，可能夹杂英文。"; break;
            case "en": prompt = "This is an English rap vocal recording and may contain other languages."; break;
            case "ja": prompt = "これは日本語のラップ録音で、ほかの言語が混ざる場合があります。"; break;
            case "ko": prompt = "이것은 한국어 랩 보컬 녹음이며 다른 언어가 섞일 수 있습니다."; break;
            default: prompt = "This is a multilingual rap vocal recording."; break;
        }

        if (dissBattleOpen)
        {
            return prompt + (UsesEnglishContent()
                ? " This is a diss battle against Lil Haov. Possible topics include a wholesale chain, Northside versus Southside, ads, livestreams, and insoles."
                : " 这是对 Lil Haov 的说唱对战，可能提到假链、批发、北区、南区、广告、直播和鞋垫。");
        }

        if (!includeLyricGuide || !transcriptionUsesLyricGuide ||
            string.IsNullOrWhiteSpace(lyrics))
            return prompt;

        var guide = lyrics.Replace("\r", " ").Replace("\n", " ").Trim();
        if (guide.Length > 180) guide = guide.Substring(0, 180);
        return prompt + " Possible lyrics for recognition context only: " + guide;
    }

    private static string ResolveWhisperModelDirectory()
    {
        var env = Environment.GetEnvironmentVariable("SHOW_ME_THE_RAP_WHISPER_MODELS");
        if (!string.IsNullOrWhiteSpace(env) && Directory.Exists(env))
            return env;
        var bundled = Path.Combine(BundledAiRoot(), "Whisper", "models");
        if (Directory.Exists(bundled))
            return bundled;
        var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        var candidates = new[]
        {
            Path.Combine(home, "whisper-models"),
            "/opt/homebrew/share/whisper-models",
            "/usr/local/share/whisper-models"
        };
        foreach (var candidate in candidates)
            if (Directory.Exists(candidate))
                return candidate;
        // Return the home default even if it doesn't exist yet;
        // callers already handle missing files gracefully.
        return Path.Combine(home, "whisper-models");
    }

    private static string ResolveFinalWhisperModel()
    {
        var modelDirectory = ResolveWhisperModelDirectory();
        var preferredModels = new[]
        {
            "ggml-large-v3-turbo.bin",
            "ggml-large-v3-turbo-q5_0.bin",
            "ggml-large-v3-turbo-q8_0.bin",
            "ggml-base.bin"
        };
        foreach (var fileName in preferredModels)
        {
            var path = Path.Combine(modelDirectory, fileName);
            if (File.Exists(path)) return path;
        }
        return Path.Combine(modelDirectory, "ggml-large-v3-turbo.bin");
    }

    private static string ResolveLiveWhisperModel()
    {
        var modelDirectory = ResolveWhisperModelDirectory();
        var fastModels = new[]
        {
            "ggml-base.bin",
            "ggml-small-q5_1.bin",
            "ggml-small.bin"
        };
        foreach (var fileName in fastModels)
        {
            var path = Path.Combine(modelDirectory, fileName);
            if (File.Exists(path)) return path;
        }
        return ResolveFinalWhisperModel();
    }

    private static string ResolveWhisperCliPath()
    {
        var env = Environment.GetEnvironmentVariable("SHOW_ME_THE_RAP_WHISPER_CLI");
        if (!string.IsNullOrWhiteSpace(env) && File.Exists(env))
            return env;
        var bundledDirectory = Path.Combine(BundledAiRoot(), "Whisper");
        var bundledCandidates = new[]
        {
            Path.Combine(bundledDirectory, "whisper-cli.exe"),
            Path.Combine(bundledDirectory, "whisper-cli")
        };
        foreach (var candidate in bundledCandidates)
            if (File.Exists(candidate))
                return candidate;
        var candidates = new[]
        {
            "/opt/homebrew/bin/whisper-cli",   // Apple Silicon Homebrew
            "/usr/local/bin/whisper-cli",       // Intel Homebrew
            "/opt/homebrew/bin/whisper",        // alternative name
            "/usr/local/bin/whisper"
        };
        foreach (var candidate in candidates)
            if (File.Exists(candidate))
                return candidate;
        return "";
    }

    private static string ResolveQwenCondaExecutable()
    {
        var overridePath = Environment.GetEnvironmentVariable("SHOW_ME_THE_RAP_CONDA");
        if (!string.IsNullOrWhiteSpace(overridePath) && File.Exists(overridePath))
            return overridePath;
        var candidates = new[]
        {
            "/opt/homebrew/bin/conda",
            "/usr/local/bin/conda",
            "/opt/homebrew/Caskroom/miniconda/base/bin/conda"
        };
        foreach (var candidate in candidates)
            if (File.Exists(candidate))
                return candidate;
        return "";
    }

    private static string BundledAiRoot()
    {
        var dataParent = Directory.GetParent(Application.dataPath)?.FullName ?? "";
        return Path.Combine(dataParent, "AI");
    }

    private static string ResolveBundledQwenModel()
    {
        var path = Path.Combine(BundledAiRoot(), "Qwen", "Qwen3-ASR-0.6B-hf");
        return Directory.Exists(path) ? path : "";
    }

    private static string ResolveQwenExperimentScript()
    {
        var env = Environment.GetEnvironmentVariable("SHOW_ME_THE_RAP_QWEN_SCRIPT");
        if (!string.IsNullOrWhiteSpace(env) && File.Exists(env))
            return env;
        var appBundledPath = Path.Combine(BundledAiRoot(), "Qwen", "qwen3_asr_test.py");
        if (File.Exists(appBundledPath)) return appBundledPath;
        // Editor / in-project fallback
        var projectDirectory = Directory.GetParent(Application.dataPath)?.FullName ?? "";
        var editorPath = Path.Combine(projectDirectory, "Tools", "Qwen3ASRExperiment", "qwen3_asr_test.py");
        if (File.Exists(editorPath)) return editorPath;
        // Built .app fallback: look alongside the .app bundle
        // e.g. if app is at .../Show Me The Rap.app,
        // look at .../Tools/Qwen3ASRExperiment/qwen3_asr_test.py
        var parentDir = Directory.GetParent(Application.dataPath)?.FullName;
        if (parentDir != null)
        {
            var bundledPath = Path.Combine(parentDir, "..", "Tools", "Qwen3ASRExperiment", "qwen3_asr_test.py");
            bundledPath = Path.GetFullPath(bundledPath);
            if (File.Exists(bundledPath)) return bundledPath;
        }
        return "";
    }

    private static string ResolveQwenPythonExecutable()
    {
        var overridePath = Environment.GetEnvironmentVariable("SHOW_ME_THE_RAP_QWEN_PYTHON");
        if (!string.IsNullOrWhiteSpace(overridePath) && File.Exists(overridePath))
            return overridePath;
        var bundledPython = Path.Combine(BundledAiRoot(), "QwenRuntime", "bin", "python");
        if (File.Exists(bundledPython)) return bundledPython;
        var candidates = new[]
        {
            "/opt/homebrew/Caskroom/miniconda/base/envs/qwen3-asr/bin/python",
            "/usr/local/Caskroom/miniconda/base/envs/qwen3-asr/bin/python",
            "/opt/homebrew/anaconda3/envs/qwen3-asr/bin/python",
            "/usr/local/anaconda3/envs/qwen3-asr/bin/python"
        };
        foreach (var candidate in candidates)
            if (File.Exists(candidate))
                return candidate;
        return "";
    }

    private static void ConfigureQwenProcessEnvironment(
        System.Diagnostics.ProcessStartInfo startInfo)
    {
        startInfo.EnvironmentVariables["PYTHONNOUSERSITE"] = "1";
        startInfo.EnvironmentVariables["TOKENIZERS_PARALLELISM"] = "false";
        var model = ResolveBundledQwenModel();
        if (string.IsNullOrWhiteSpace(model)) return;
        startInfo.EnvironmentVariables["HF_HUB_OFFLINE"] = "1";
        startInfo.EnvironmentVariables["TRANSFORMERS_OFFLINE"] = "1";
    }

    private void StartBundledOllamaServer()
    {
        var executable = ResolveBundledOllamaExecutable();
        var models = Path.Combine(BundledAiRoot(), "Ollama", "models");
        if (!File.Exists(executable) || !Directory.Exists(models)) return;
        try
        {
            var startInfo = new System.Diagnostics.ProcessStartInfo
            {
                FileName = executable,
                Arguments = "serve",
                UseShellExecute = false,
                CreateNoWindow = true,
                WorkingDirectory = Path.GetDirectoryName(executable)
            };
            startInfo.EnvironmentVariables["OLLAMA_HOST"] = "127.0.0.1:11435";
            startInfo.EnvironmentVariables["OLLAMA_MODELS"] = models;
            startInfo.EnvironmentVariables["OLLAMA_ORIGINS"] = "*";
            ollamaServerProcess = System.Diagnostics.Process.Start(startInfo);
        }
        catch
        {
            ollamaServerProcess = null;
        }
    }

    private void StopBundledOllamaServer()
    {
        var process = ollamaServerProcess;
        ollamaServerProcess = null;
        TerminateProcessInBackground(process);
    }

    private static string QwenLiveServerDirectory()
    {
        return Path.Combine(Application.temporaryCachePath, "undergo-qwen-live-server");
    }

    private void StartQwenLiveServer()
    {
        if (qwenLiveServerProcess != null)
        {
            try
            {
                if (!qwenLiveServerProcess.HasExited)
                    return;
            }
            catch { }
            try { qwenLiveServerProcess.Dispose(); }
            catch { }
            qwenLiveServerProcess = null;
        }

        var python = ResolveQwenPythonExecutable();
        var script = ResolveQwenExperimentScript();
        if (string.IsNullOrWhiteSpace(python) || !File.Exists(script))
        {
            qwenLiveServerStarting = false;
            return;
        }

        var serverDirectory = QwenLiveServerDirectory();
        Directory.CreateDirectory(serverDirectory);
        try
        {
            var readyPath = Path.Combine(serverDirectory, "ready.json");
            if (File.Exists(readyPath))
                File.Delete(readyPath);
            foreach (var stalePath in Directory.GetFiles(serverDirectory, "request-*.json"))
                File.Delete(stalePath);
            foreach (var stalePath in Directory.GetFiles(serverDirectory, "response-*.json"))
                File.Delete(stalePath);
        }
        catch { }

        try
        {
            var model = ResolveBundledQwenModel();
            var startInfo = new System.Diagnostics.ProcessStartInfo
            {
                FileName = python,
                Arguments = $"-u {QuoteProcessArgument(script)} --server-dir " +
                            $"{QuoteProcessArgument(serverDirectory)} --language auto" +
                            (string.IsNullOrWhiteSpace(model)
                                ? "" : $" --model {QuoteProcessArgument(model)}"),
                UseShellExecute = false,
                CreateNoWindow = true
            };
            ConfigureQwenProcessEnvironment(startInfo);
            qwenLiveServerProcess = System.Diagnostics.Process.Start(startInfo);
            qwenLiveServerStarting = qwenLiveServerProcess != null;
            if (qwenLiveServerStarting)
                StartCoroutine(WatchQwenLiveServerStartup(qwenLiveServerProcess));
        }
        catch
        {
            qwenLiveServerProcess = null;
            qwenLiveServerStarting = false;
        }
    }

    private IEnumerator WatchQwenLiveServerStartup(System.Diagnostics.Process process)
    {
        var readyPath = Path.Combine(QwenLiveServerDirectory(), "ready.json");
        var startedAt = Time.realtimeSinceStartup;
        while (process != null && Time.realtimeSinceStartup - startedAt < 30f)
        {
            if (File.Exists(readyPath))
            {
                qwenLiveServerStarting = false;
                if (stage == Stage.Record && !isRecording)
                    liveTranscriptionStatus = transcriptionUsesLyricGuide
                        ? "歌词本辅助已开启 · 高精度识别就绪"
                        : "Freestyle 高精度识别已就绪";
                yield break;
            }
            try
            {
                if (process.HasExited)
                    break;
            }
            catch { break; }
            yield return null;
        }
        if (ReferenceEquals(qwenLiveServerProcess, process))
            qwenLiveServerStarting = false;
    }

    private void StopQwenLiveServer()
    {
        var process = qwenLiveServerProcess;
        qwenLiveServerProcess = null;
        qwenLiveServerStarting = false;
        TerminateProcessInBackground(process);
    }

    private bool QwenLiveServerIsReady()
    {
        if (qwenLiveServerProcess == null ||
            !File.Exists(Path.Combine(QwenLiveServerDirectory(), "ready.json")))
            return false;
        try { return !qwenLiveServerProcess.HasExited; }
        catch { return false; }
    }

    private string QwenLanguageName()
    {
        if (!transcriptionUsesLyricGuide)
            return "auto";
        switch (WhisperLanguageCode())
        {
            case "zh": return "Chinese";
            case "en": return "English";
            case "ja": return "Japanese";
            case "ko": return "Korean";
            default: return "auto";
        }
    }

    private void EnterRecordingStudio(bool useLyricGuide)
    {
        transcriptionUsesLyricGuide = useLyricGuide && !string.IsNullOrWhiteSpace(lyrics);
        vocalContentMode = transcriptionUsesLyricGuide ? 1 : 2;
        liveTranscript = "";
        liveConfirmedTranscript = "";
        liveTentativeTranscript = "";
        livePreviousHypothesis = "";
        transcriptViewportStart = 0;
        transcriptViewportTotalRows = 0;
        transcriptViewportFollowsLatest = true;
        liveTranscriptionStatus = transcriptionUsesLyricGuide ? "歌词本辅助已开启" : "现场发挥，不参考歌词本";
        stage = Stage.Record;
        status = "录音棚已就绪 · 正在后台准备麦克风";
        StartQwenLiveServer();
        BeginMicrophoneWarmup();
    }

    private void DrawLyrics()
    {
        SyncKnownDraftToLanguage();
        var pageEnabled = GUI.enabled;
        var plate = LyricPlateLocalRect();
        if (lyricHardwarePlateTexture != null)
        {
            GUI.color = Color.white;
            GUI.DrawTexture(plate, lyricHardwarePlateTexture, ScaleMode.StretchToFill);
        }
        else
        {
            DrawBeatChassisPanel(plate, true);
        }

        // 顶部数码屏保留生成稿的实体边框，只覆盖会随任务变化的内容。
        DrawLyricDisplay(LyricPlateRect(607f, 70f, 128f, 56f),
            $"{beatBpms[beatIndex]} BPM", beatIce);
        DrawLyricDisplay(LyricPlateRect(762f, 70f, 129f, 56f),
            $"DRAFT {Mathf.Max(1, lyricsGeneration + 1):00}", beatIce);
        DrawLyricWaveDisplay(LyricPlateRect(918f, 70f, 307f, 56f));
        var languageDisplay = LyricPlateRect(1251f, 70f, 152f, 56f);
        DrawLyricDisplay(languageDisplay,
            $"{WhisperLanguageCode().ToUpperInvariant()} / OFFLINE", beatIce);
        if (!tutorialRunActive &&
            DrawLyricHotspot(languageDisplay, "切换本地语音识别语言"))
        {
            SetGameLanguage(
                (gameLanguageIndex + 1) % gameLanguageNames.Length);
        }

        // 左侧 CRT 是真正可编辑的歌词区。覆盖生成稿中的示例句，但保留玻璃与机身。
        var editorScreen = LyricPlateRect(94f, 218f, 880f, 444f);
        GUI.color = new Color(.006f, .020f, .034f, 1f);
        GUI.DrawTexture(editorScreen, whiteTexture);
        GUI.color = new Color(.23f, .74f, .82f, .055f);
        for (var y = editorScreen.y + 3f; y < editorScreen.yMax - 2f; y += 4f)
            GUI.DrawTexture(new Rect(editorScreen.x + 3f, y,
                editorScreen.width - 6f, 1f), whiteTexture);
        GUI.color = Color.white;

        var lyricLines = new List<string>(SplitLyricEditorLines(lyrics));
        if (pendingLyricEditorFocusLine >= 0)
            lyricEditorFirstLine = Mathf.Max(0,
                pendingLyricEditorFocusLine - 3);
        var maximumEditorStart = Mathf.Max(0, lyricLines.Count - 4);
        lyricEditorFirstLine = Mathf.Clamp(
            lyricEditorFirstLine, 0, maximumEditorStart);
        if (editorScreen.Contains(Event.current.mousePosition) &&
            Event.current.type == EventType.ScrollWheel &&
            lyricLines.Count > 4)
        {
            lyricEditorFirstLine = Mathf.Clamp(
                lyricEditorFirstLine +
                (Event.current.delta.y > 0f ? 1 : -1),
                0, maximumEditorStart);
            Event.current.Use();
        }
        var rhymeEndings = CurrentTaskRhymeEndings();
        for (var visibleLine = 0; visibleLine < 4; visibleLine++)
        {
            var line = lyricEditorFirstLine + visibleLine;
            var numberRect = LyricPlateRect(
                108f, 257f + visibleLine * 96f, 70f, 54f);
            var lyricRow = LyricPlateRect(
                184f, 257f + visibleLine * 96f, 750f, 54f);
            GUI.Label(numberRect, $"{line + 1:00}", lyricLineNumberStyle);
            var controlName = $"LyricEditorLine{line}";
            if (GUI.GetNameOfFocusedControl() == controlName &&
                Event.current.type == EventType.KeyDown &&
                (Event.current.keyCode == KeyCode.Return ||
                 Event.current.keyCode == KeyCode.KeypadEnter))
            {
                var nextLine = line + 1;
                lyricLines.Insert(nextLine, "");
                pendingLyricEditorFocusLine = nextLine;
                Event.current.Use();
            }
            GUI.SetNextControlName(controlName);
            lyricLines[line] = GUI.TextField(lyricRow, lyricLines[line], 96,
                lyricEditorStyle);
            if (pendingLyricEditorFocusLine == line)
            {
                GUI.FocusControl(controlName);
                pendingLyricEditorFocusLine = -1;
            }

            var cleanLine = lyricLines[line].Trim()
                .TrimEnd('，', '。', '！', '？', '!', '?', ',', '.');
            var rhymeIndex = rhymeEndings.Length > 0
                ? line % rhymeEndings.Length : -1;
            var rhymeMatched = rhymeIndex >= 0 &&
                               cleanLine.EndsWith(rhymeEndings[rhymeIndex],
                                   StringComparison.Ordinal);
            GUI.color = rhymeMatched ? beatIce :
                new Color(beatLavender.r, beatLavender.g, beatLavender.b, .30f);
            GUI.DrawTexture(new Rect(lyricRow.xMax - 7f, lyricRow.center.y - 3f,
                5f, 5f), whiteTexture);
            GUI.color = Color.white;
        }
        GUI.color = new Color(.49f, .62f, .69f);
        GUI.Label(LyricPlateRect(184f, 625f, 350f, 28f),
            lyricLines.Count > 4
                ? $"LINES {lyricEditorFirstLine + 1}-" +
                  $"{Mathf.Min(lyricEditorFirstLine + 4, lyricLines.Count)} / " +
                  $"{lyricLines.Count} · SCROLL"
                : "4 LINES · ADD MORE IF NEEDED",
            phoneNavStyle);
        var addLineRect = LyricPlateRect(790f, 621f, 144f, 34f);
        GUI.color = beatIce;
        GUI.Label(addLineRect, "+ ADD LINE", phoneNavStyle);
        GUI.color = Color.white;
        if (GUI.Button(addLineRect,
                new GUIContent("", "新增一行歌词；AI 生成仍固定为四行"),
                GUIStyle.none))
        {
            lyricLines.Add("");
            lyricEditorFirstLine = Mathf.Max(0, lyricLines.Count - 4);
            pendingLyricEditorFocusLine = lyricLines.Count - 1;
        }
        lyrics = JoinLyricEditorLines(lyricLines);
        tutorialLyricsTextRect = TutorialContentRect(editorScreen);

        // 右侧任务卡：一句话说明、当前关键词、韵脚和实时写词完成度。
        var briefScreen = LyricPlateRect(1058f, 207f, 520f, 105f);
        GUI.color = new Color(.008f, .016f, .027f, 1f);
        GUI.DrawTexture(briefScreen, whiteTexture);
        GUI.color = Color.white;
        var briefText = specialDissActive
            ? $"VS. {DissOpponent}\n{DissDossier.Replace("\n", "  ")}"
            : $"{CurrentBriefTitle()}\n{CurrentBriefDescription()}";
        GUI.Label(new Rect(briefScreen.x + 11f, briefScreen.y + 8f,
            briefScreen.width - 22f, briefScreen.height - 16f),
            briefText, lyricBriefStyle);
        if (specialDissActive)
            GUI.Label(briefScreen, new GUIContent("", DissDossier), GUIStyle.none);

        var endings = CurrentTaskRhymeEndings();
        var keywordLabels = new[]
        {
            CurrentKeyword(),
            endings.Length > 0 ? endings[0] : "韵脚",
            endings.Length > 1 ? endings[1] : "韵脚",
            endings.Length > 2 ? endings[2] : "韵脚"
        };
        for (var index = 0; index < keywordLabels.Length; index++)
        {
            var key = LyricPlateRect(1032f + index * 143f, 354f, 128f, 100f);
            DrawLyricKeywordKey(key, keywordLabels[index], index == 0);
        }

        var rhymeScore = CurrentLyricDraftScore();
        DrawLyricRhymeMeter(rhymeScore);
        DrawLyricTaskData(rhymeScore);

        if (specialDissActive)
        {
            var cassette = LyricPlateRect(1288f, 630f, 292f, 190f);
            if (DrawLyricHotspot(cassette,
                    beatSource.isPlaying ? "暂停节目指定 Beat" : "播放节目指定 Beat"))
            {
                if (beatSource.isPlaying) beatSource.Pause();
                else beatSource.UnPause();
                status = beatSource.isPlaying ? "DISS PROGRAM BEAT // PLAY" : "DISS PROGRAM BEAT // PAUSE";
            }
        }

        // 底部按键直接落在生成稿的实体按钮上，点击区域与视觉完全一致。
        var backRect = LyricPlateRect(38f, 710f, 176f, 178f);
        if (DrawLyricPlateButton(backRect, beatRose, "返回编曲台"))
        {
            NavigateBack();
            return;
        }

        var newDraftRect = LyricPlateRect(238f, 710f, 224f, 178f);
        tutorialLyricsGenerateRect = TutorialContentRect(newDraftRect);
        if (DrawLyricPlateButton(newDraftRect, beatIce,
                lyricsAiGenerating ? "厂牌写手正在写新歌词" : "按当前任务生成另一版歌词") &&
            !lyricsAiGenerating)
            RequestNewLyrics();

        GUI.enabled = pageEnabled && !string.IsNullOrWhiteSpace(lyrics);
        var keepDraftRect = LyricPlateRect(474f, 710f, 224f, 178f);
        tutorialLyricsContinueRect = TutorialContentRect(keepDraftRect);
        if (DrawLyricPlateButton(keepDraftRect, beatLavender, "带着当前歌词进入录音棚"))
            EnterRecordingStudio(true);
        GUI.enabled = pageEnabled;

        var freestyleRect = LyricPlateRect(704f, 710f, 304f, 178f);
        if (DrawLyricPlateButton(freestyleRect, beatRose,
                "不使用歌词本，直接现场发挥并进入录音棚"))
            EnterRecordingStudio(false);

        if (lyricsAiGenerating)
        {
            GUI.color = new Color(.006f, .014f, .025f, .78f);
            GUI.DrawTexture(LyricPlateRect(305f, 420f, 450f, 86f), whiteTexture);
            GUI.color = beatIce;
            GUI.Label(LyricPlateRect(322f, 435f, 416f, 54f),
                "WRITER ONLINE // 正在重写四句歌词……", beatButtonLabelStyle);
            GUI.color = Color.white;
        }
    }

    private static Rect LyricPlateLocalRect()
    {
        return new Rect(0f, 0f, 1180f, 664f);
    }

    private static Rect LyricPlateRect(float sourceX, float sourceY,
        float sourceWidth, float sourceHeight)
    {
        var plate = LyricPlateLocalRect();
        const float sourceWidthPixels = 1672f;
        const float sourceHeightPixels = 941f;
        return new Rect(
            plate.x + sourceX / sourceWidthPixels * plate.width,
            plate.y + sourceY / sourceHeightPixels * plate.height,
            sourceWidth / sourceWidthPixels * plate.width,
            sourceHeight / sourceHeightPixels * plate.height);
    }

    private static string[] SplitLyricEditorLines(string draft)
    {
        var normalized = (draft ?? "").Replace("\r\n", "\n").Replace('\r', '\n');
        var sourceLines = normalized.Split(new[] { '\n' },
            StringSplitOptions.None);
        var result = new string[Mathf.Max(4, sourceLines.Length)];
        for (var index = 0; index < result.Length; index++)
            result[index] = index < sourceLines.Length
                ? sourceLines[index]
                : "";
        return result;
    }

    private static string JoinLyricEditorLines(IList<string> lines)
    {
        var builder = new StringBuilder();
        for (var index = 0; index < lines.Count; index++)
        {
            if (index > 0) builder.Append('\n');
            builder.Append(lines[index] ?? "");
        }
        return builder.ToString();
    }

    private void DrawLyricDisplay(Rect rect, string value, Color accentColor)
    {
        var screen = DrawLyricScreenSurface(rect);
        GUI.color = accentColor;
        GUI.Label(new Rect(screen.x + 4f, screen.y + 2f,
            screen.width - 8f, screen.height - 4f), value, phoneButtonLabelStyle);
        GUI.color = Color.white;
    }

    private Rect DrawLyricScreenSurface(Rect rect)
    {
        // Callers pass the pixel-measured black-glass interior, not the outer
        // metal module. Repaint that exact area so live values never cover the
        // bevel or sit above the display opening.
        var screen = rect;
        GUI.color = new Color(.003f, .010f, .021f, 1f);
        GUI.DrawTexture(screen, whiteTexture);
        GUI.color = new Color(beatIce.r, beatIce.g, beatIce.b, .032f);
        for (var y = screen.y + 2f; y < screen.yMax - 1f; y += 4f)
            GUI.DrawTexture(new Rect(screen.x + 2f, y,
                screen.width - 4f, 1f), whiteTexture);
        GUI.color = new Color(.42f, .72f, .80f, .10f);
        GUI.DrawTexture(new Rect(screen.x + 2f, screen.y + 2f,
            1f, screen.height - 4f), whiteTexture);
        GUI.color = Color.white;
        return screen;
    }

    private void DrawLyricWaveDisplay(Rect rect)
    {
        var screen = DrawLyricScreenSurface(rect);
        var time = beatSource != null && beatSource.clip != null
            ? beatSource.time
            : 0f;
        var wholeSeconds = Mathf.Max(0, Mathf.FloorToInt(time));
        var minutes = wholeSeconds / 60;
        var seconds = wholeSeconds % 60;
        var frames = Mathf.Clamp(Mathf.FloorToInt((time - wholeSeconds) * 30f),
            0, 29);
        var waveform = new Rect(screen.x + 8f, screen.y + 6f,
            screen.width * .60f, screen.height - 12f);
        DrawBeatWaveform(waveform);
        GUI.color = new Color(beatIce.r, beatIce.g, beatIce.b, .22f);
        GUI.DrawTexture(new Rect(screen.x + screen.width * .65f, screen.y + 7f,
            1f, screen.height - 14f), whiteTexture);
        GUI.color = beatIce;
        GUI.Label(new Rect(screen.x + screen.width * .66f, screen.y + 2f,
                screen.width * .33f, screen.height - 4f),
            $"{minutes:00}:{seconds:00}:{frames:00}", phoneButtonLabelStyle);
        GUI.color = Color.white;
    }

    private void DrawLyricKeywordKey(Rect rect, string label, bool primary)
    {
        // 底板已经包含立体键帽、斜边和投影；这里只重铺中央文字面，
        // 避免动态内容把整颗实体按钮重新画成扁平色块。
        var face = new Rect(
            rect.x + Mathf.Max(7f, rect.width * .09f),
            rect.y + Mathf.Max(7f, rect.height * .12f),
            rect.width - Mathf.Max(14f, rect.width * .18f),
            rect.height - Mathf.Max(15f, rect.height * .24f));
        GUI.color = new Color(.035f, .029f, .055f, 1f);
        GUI.DrawTexture(face, whiteTexture);
        GUI.color = new Color(.20f, .15f, .27f, .78f);
        GUI.DrawTexture(new Rect(face.x + 1f, face.y + 1f,
            face.width - 2f, 1f), whiteTexture);
        GUI.color = new Color(.006f, .006f, .014f, .72f);
        GUI.DrawTexture(new Rect(face.x + 2f, face.yMax - 3f,
            face.width - 4f, 2f), whiteTexture);
        GUI.DrawTexture(new Rect(face.xMax - 3f, face.y + 2f,
            2f, face.height - 4f), whiteTexture);

        var indicator = new Rect(face.x + 7f, face.y + 7f, 5f, 5f);
        GUI.color = primary ? beatIce : new Color(.34f, .22f, .42f);
        GUI.DrawTexture(indicator, whiteTexture);
        GUI.color = primary
            ? new Color(.74f, .94f, .98f)
            : new Color(.82f, .76f, .87f);
        GUI.Label(new Rect(face.x + 5f, face.y + 5f,
            face.width - 10f, face.height - 10f), label, phoneNavStyle);
        GUI.color = Color.white;
    }

    private int CurrentLyricDraftScore()
    {
        var draft = lyrics ?? "";
        var score = Mathf.Clamp(draft.Length / 2, 0, 28);
        if (KeywordMatched(draft, CurrentKeyword())) score += 24;
        var lines = draft.Split(new[] { '\r', '\n' },
            StringSplitOptions.RemoveEmptyEntries);
        var endings = CurrentTaskRhymeEndings();
        for (var index = 0; index < lines.Length && endings.Length > 0; index++)
        {
            var line = lines[index].Trim().TrimEnd('，', '。', '！', '？', '!', '?', ',', '.');
            if (line.EndsWith(endings[index % endings.Length], StringComparison.Ordinal))
                score += 12;
        }
        return Mathf.Clamp(score, 0, 100);
    }

    private void DrawLyricTaskData(int score)
    {
        var draftLines = SplitLyricEditorLines(lyrics);
        var writtenLines = 0;
        for (var index = 0; index < draftLines.Length; index++)
            if (!string.IsNullOrWhiteSpace(draftLines[index]))
                writtenLines++;

        var rhymeMatches = 0;
        var endings = CurrentTaskRhymeEndings();
        for (var index = 0;
             index < draftLines.Length && endings.Length > 0;
             index++)
        {
            var line = (draftLines[index] ?? "").Trim()
                .TrimEnd('，', '。', '！', '？', '!', '?', ',', '.');
            if (!string.IsNullOrWhiteSpace(line) &&
                line.EndsWith(endings[index % endings.Length], StringComparison.Ordinal))
                rhymeMatches++;
        }

        // The new plate has a dedicated TASK DATA LCD. Repaint only its glass
        // interior so the baked example values never remain behind live data.
        var screen = LyricPlateRect(1037f, 672f, 213f, 143f);
        GUI.color = new Color(.003f, .012f, .021f, .98f);
        GUI.DrawTexture(screen, whiteTexture);
        GUI.color = new Color(beatIce.r, beatIce.g, beatIce.b, .032f);
        for (var y = screen.y + 2f; y < screen.yMax - 1f; y += 4f)
            GUI.DrawTexture(new Rect(screen.x + 2f, y,
                screen.width - 4f, 1f), whiteTexture);

        GUI.color = new Color(.63f, .87f, .91f);
        GUI.Label(new Rect(screen.x + 9f, screen.y + 7f,
                screen.width - 18f, screen.height - 14f),
            $"LINES WRITTEN  {writtenLines}\n" +
            $"KEYWORD HIT    {(KeywordMatched(lyrics ?? "", CurrentKeyword()) ? "YES" : "NO")}\n" +
            $"RHYME MATCHES  {rhymeMatches}\n" +
            $"DRAFT SCORE    {score}%",
            lyricBriefStyle);
        GUI.color = Color.white;
    }

    private void DrawLyricRhymeMeter(int score)
    {
        // Every segment is inset into a slot that already exists in the hardware
        // artwork. Painting only the slot interior keeps its bevel, gap and glass
        // reflections instead of laying a flat progress bar over the panel.
        const int segmentCount = 17;
        var litSegments = Mathf.RoundToInt(score / 100f * segmentCount);
        for (var index = 0; index < segmentCount; index++)
        {
            // Pixel-measured from the actual 1672×941 plate. Only repaint the
            // luminous inner face (x 1062..1076, y 526..556). The slot pitch is
            // 24.0625 px across the full row; rounding it to 25 or 26 caused
            // the progressively larger drift visible near STRONG.
            var sourceX = Mathf.Round(1062f + index * 24.0625f);
            var segment = LyricPlateRect(sourceX, 526f, 15f, 31f);
            var lit = index < litSegments;

            GUI.color = lit
                ? (index >= 14 ? beatRose : beatIce)
                : new Color(.024f, .032f, .064f, 1f);
            GUI.DrawTexture(segment, whiteTexture);

            var face = new Rect(segment.x + 1f, segment.y + 1f,
                Mathf.Max(1f, segment.width - 2f),
                Mathf.Max(1f, segment.height - 2f));
            GUI.color = lit
                ? (index >= 14
                    ? new Color(beatRose.r, beatRose.g, beatRose.b, .86f)
                    : new Color(beatIce.r, beatIce.g, beatIce.b, .86f))
                : new Color(.040f, .055f, .095f, 1f);
            GUI.DrawTexture(face, whiteTexture);

            GUI.color = lit
                ? new Color(1f, 1f, 1f, .34f)
                : new Color(.20f, .25f, .36f, .12f);
            GUI.DrawTexture(new Rect(face.x + 1f, face.y + 1f,
                Mathf.Max(1f, face.width - 2f), 1f), whiteTexture);
            GUI.DrawTexture(new Rect(face.x + 1f, face.y + 2f,
                1f, Mathf.Max(1f, face.height - 4f)), whiteTexture);
            GUI.color = new Color(0f, 0f, 0f, .28f);
            GUI.DrawTexture(new Rect(face.x + 1f, face.yMax - 2f,
                Mathf.Max(1f, face.width - 2f), 1f), whiteTexture);
        }

        // The baked mock-up contains "78%"; cover its complete LCD cell before
        // drawing the live value so no old digit can remain at the right edge.
        var scoreWell = LyricPlateRect(1498f, 512f, 96f, 50f);
        GUI.color = new Color(.002f, .010f, .020f, 1f);
        GUI.DrawTexture(scoreWell, whiteTexture);
        GUI.color = beatIce;
        GUI.Label(scoreWell, $"{score}%", beatButtonLabelStyle);
        GUI.color = Color.white;
        GUI.Label(LyricPlateRect(1038f, 497f, 568f, 92f), new GUIContent("",
            $"草稿完成度 {score}%\n命中任务关键词和每行韵脚会提高录音分数"),
            GUIStyle.none);
    }

    private bool DrawLyricPlateButton(Rect rect, Color accentColor, string tooltip)
    {
        var interactive = GUI.enabled;
        var hovered = interactive && rect.Contains(Event.current.mousePosition);
        var pressed = hovered && Event.current.type == EventType.MouseDown &&
                      Event.current.button == 0;
        if (hovered && studioLampGlowTexture != null)
        {
            GUI.color = new Color(accentColor.r, accentColor.g, accentColor.b,
                pressed ? .30f : .18f);
            GUI.DrawTexture(new Rect(rect.x - 9f, rect.y - 8f + (pressed ? 2f : 0f),
                rect.width + 18f, rect.height + 16f), studioLampGlowTexture);
        }
        if (pressed)
        {
            GUI.color = new Color(.005f, .004f, .012f, .30f);
            GUI.DrawTexture(new Rect(rect.x + 5f, rect.y + 6f,
                rect.width - 10f, rect.height - 10f), whiteTexture);
            GUI.color = new Color(accentColor.r, accentColor.g, accentColor.b, .42f);
            GUI.DrawTexture(new Rect(rect.x + 10f, rect.y + 9f,
                rect.width - 20f, 2f), whiteTexture);
        }
        GUI.color = Color.white;
        if (hovered) UseHandCursor(rect);
        return GUI.Button(rect, new GUIContent("", tooltip), GUIStyle.none);
    }

    private bool DrawLyricHotspot(Rect rect, string tooltip)
    {
        var hovered = GUI.enabled && rect.Contains(Event.current.mousePosition);
        if (hovered)
        {
            GUI.color = new Color(beatIce.r, beatIce.g, beatIce.b, .10f);
            GUI.DrawTexture(rect, whiteTexture);
            GUI.color = Color.white;
            UseHandCursor(rect);
        }
        return GUI.Button(rect, new GUIContent("", tooltip), GUIStyle.none);
    }

    private void DrawRecord()
    {
        var pageEnabled = GUI.enabled;
        var elapsed = isRecording ? Time.time - recordStartedAt : 0f;
        var plate = RecordPlateLocalRect();
        if (recordHardwarePlateTexture != null)
        {
            GUI.color = Color.white;
            GUI.DrawTexture(plate, recordHardwarePlateTexture, ScaleMode.StretchToFill);
        }
        else
        {
            DrawBeatChassisPanel(plate, true);
        }

        // Top rack displays.
        var boothTitleStyle = new GUIStyle(beatHeaderStyle)
        {
            alignment = TextAnchor.MiddleCenter,
            clipping = TextClipping.Clip,
            wordWrap = false,
            padding = new RectOffset(0, 0, 0, 0),
            contentOffset = Vector2.zero
        };
        DrawPinnedLabel(RecordPlateRect(88f, 67f, 442f, 68f),
            "UNDERGO // VOCAL BOOTH", boothTitleStyle,
            new Color(.94f, .89f, .82f));
        GUI.color = beatIce;
        GUI.Label(RecordPlateRect(570f, 69f, 146f, 62f),
            $"{beatBpms[beatIndex]} BPM", phoneButtonLabelStyle);
        GUI.Label(RecordPlateRect(730f, 69f, 142f, 62f),
            $"TAKE {(vocalClip == null ? 1 : 2):00}", phoneButtonLabelStyle);
        DrawRecordMiniWaveform(RecordPlateRect(892f, 76f, 202f, 48f),
            isRecording ? liveInputLevel : .08f);
        GUI.Label(RecordPlateRect(1087f, 69f, 132f, 62f),
            isArmingRecording && countInBeat > 0
                ? "STANDBY"
                : FormatRecordingTime(
                    Mathf.Clamp(elapsed, 0f, MaximumRecordingSeconds)),
            phoneNavStyle);
        GUI.Label(RecordPlateRect(1232f, 69f, 190f, 62f),
            $"{(transcriptionUsesLyricGuide ? WhisperLanguageCode().ToUpperInvariant() : "AUTO")} / OFFLINE",
            phoneNavStyle);
        GUI.color = Color.white;

        GUI.color = beatLavender;
        GUI.Label(RecordPlateRect(230f, 167f, 440f, 36f),
            !isRecording && flowRhymeFinalized &&
            !string.IsNullOrWhiteSpace(transcribedLyrics)
                ? SettingsText("AI 识别 // 绿：关键词　紫：押韵",
                    "AI RESULT // GREEN: KEY · PURPLE: RHYME")
                : transcriptionUsesLyricGuide
                ? "LYRICS // FOLLOW THE LINE"
                : "FREESTYLE // LIVE TRANSCRIPT",
            phoneNavStyle);
        GUI.Label(RecordPlateRect(925f, 167f, 190f, 36f),
            isArmingRecording
                ? "INPUT // STANDBY"
                : "INPUT // LIVE",
            phoneNavStyle);
        GUI.color = Color.white;

        // Lyric CRT: keep the guide visible during recording; confirmed words and
        // rhyme/keyword hits are layered through the existing rich-text markup.
        HandleTranscriptViewportScroll(
            RecordPlateRect(86f, 218f, 665f, 405f));
        var recordLyricRows = BuildRecordLyricRows();
        for (var line = 0; line < recordLyricRows.Length; line++)
        {
            var rowY = 248f + line * 82f;
            var numberRect = RecordPlateRect(104f, rowY, 58f, 54f);
            var lyricRow = RecordPlateRect(166f, rowY, 562f, 54f);
            var displayLineNumber = transcriptViewportStart + line + 1;
            GUI.Label(numberRect, $"{displayLineNumber:00}",
                lyricLineNumberStyle);
            GUI.Label(lyricRow, recordLyricRows[line], liveTranscriptStyle);
        }
        GUI.color = new Color(.44f, .53f, .62f);
        var transcriptRangeSuffix =
            transcriptViewportTotalRows > 4
                ? $" // {TranscriptViewportRangeLabel()}"
                : "";
        GUI.Label(RecordPlateRect(100f, 588f, 635f, 30f),
            isArmingRecording
                ? "GET READY // 倒数结束后从第一拍开始"
                : isRecording
                    ? transcriptionUsesLyricGuide
                        ? $"REC {elapsed:0.0}s / 60.0s // STOP 可随时保存"
                        : $"REC {elapsed:0.0}s / 60.0s // STOP 可随时保存" +
                          transcriptRangeSuffix
                    : vocalClip != null
                        ? !transcriptionUsesLyricGuide && isTranscribing
                            ? $"TAKE SAVED {vocalClip.length:0.0}s // 正在识别完整唱词"
                            : !string.IsNullOrWhiteSpace(transcribedLyrics)
                                ? $"演唱分 {flowScore:000} // 关键词 +{flowKeywordHits * 5} // " +
                                  $"押韵 {flowRhymeHits}×5 = +{flowRhymeBonus}" +
                                  transcriptRangeSuffix
                                : $"TAKE SAVED {vocalClip.length:0.0}s // 可试听、重录或送去混音"
                        : transcriptionUsesLyricGuide
                            ? "最多录 60 秒 // 可随时 STOP // 唱出来更好"
                            : "最多录 60 秒 // 可随时 STOP // 戴耳机识别更准",
            phoneNavStyle);

        // Live waveform, clock and input strips.
        var recordWaveformRect = RecordPlateRect(850f, 233f, 335f, 270f);
        DrawRecordWaveform(recordWaveformRect,
            isRecording ? liveInputLevel : vocalClip != null ? .12f : .035f);
        if (isArmingRecording && countInBeat > 0)
            DrawRecordCountdownOverlay(recordWaveformRect);
        GUI.color = new Color(.50f, .48f, .58f);
        GUI.Label(RecordPlateRect(858f, 490f, 320f, 28f),
            "00:00                 00:30                 01:00", phoneNavStyle);
        GUI.color = Color.white;
        DrawRecordLevelStrip(RecordPlateRect(930f, 550f, 245f, 28f),
            beatSource.isPlaying ? .68f : .12f, beatIce);
        DrawRecordLevelStrip(RecordPlateRect(930f, 606f, 245f, 28f),
            Mathf.Clamp01(liveInputLevel * 24f), beatRose);
        GUI.color = new Color(.74f, .68f, .76f);
        GUI.Label(RecordPlateRect(852f, 548f, 80f, 30f), "BEAT", phoneNavStyle);
        GUI.Label(RecordPlateRect(852f, 604f, 80f, 30f), "VOICE", phoneNavStyle);

        // Performance feedback must compete with the lyric CRT for attention.
        // Use a bright live instrument hierarchy instead of a passive text log.
        DrawProminentFlowScorePanel();
        var cassetteRect = RecordPlateRect(1430f, 38f, 190f, 118f);
        if (autoToneUnlocked &&
            DrawLyricHotspot(cassetteRect,
                autoToneEnabled ? "关闭 AUTO TUNE" : "开启 AUTO TUNE"))
            ToggleAutoTone();

        // Bottom physical controls.
        var backRect = RecordPlateRect(255f, 735f, 155f, 175f);
        var playRect = RecordPlateRect(450f, 735f, 185f, 175f);
        var recordRect = RecordPlateRect(675f, 710f, 290f, 205f);
        var retakeRect = RecordPlateRect(1005f, 735f, 175f, 175f);
        var quietRect = RecordPlateRect(1207f, 735f, 190f, 175f);
        var mixRect = RecordPlateRect(1418f, 735f, 182f, 175f);

        GUI.enabled = pageEnabled && !isArmingRecording;
        if (DrawRecordPlateButton(backRect, "BACK", beatLavender, true))
            NavigateBack();

        var previewing = vocalSource.isPlaying || beatSource.isPlaying;
        if (DrawRecordPlateButton(playRect,
                previewing ? "STOP" : vocalClip != null ? "PLAY\nBEAT" : "PLAY\nBEAT",
                beatIce, true))
        {
            if (previewing) StopTakePreview();
            else if (vocalClip != null) PlayTakeTogether();
            else
            {
                beatSource.time = 0f;
                beatSource.Play();
            }
            if (tutorialRunActive && vocalClip != null)
                tutorialTakePreviewed = true;
        }
        tutorialTakePreviewRect = TutorialContentRect(playRect);

        var recordButtonLabel = isArmingRecording
            ? "CANCEL"
            : isRecording ? "STOP" : "RECORD";
        if (DrawRecordPlateButton(recordRect,
                recordButtonLabel, beatRose, true, true))
        {
            if (isRecording) StopRecording();
            else StartRecording();
        }
        if (vocalClip == null)
            tutorialRecordStartRect = TutorialContentRect(recordRect);

        if (DrawRecordPlateButton(retakeRect, "RETAKE", beatLavender,
                vocalClip != null && !isRecording))
            StartRecording();
        if (DrawRecordPlateButton(quietRect, "QUIET\nMODE", beatLavender,
                !isRecording))
            CreateQuietTake();
        if (DrawRecordPlateButton(mixRect, "SEND TO\nMIX", beatRose,
                vocalClip != null && !isRecording))
            StartMix();
        tutorialTakeUseRect = TutorialContentRect(mixRect);
        GUI.enabled = pageEnabled;
        DrawLowVoiceWarningOverlay();
    }

    private static Rect RecordPlateLocalRect()
    {
        return new Rect(0f, 0f, 1180f, 664f);
    }

    private static Rect RecordPlateRect(float sourceX, float sourceY,
        float sourceWidth, float sourceHeight)
    {
        var plate = RecordPlateLocalRect();
        const float sourceWidthPixels = 1672f;
        const float sourceHeightPixels = 941f;
        return new Rect(
            plate.x + sourceX / sourceWidthPixels * plate.width,
            plate.y + sourceY / sourceHeightPixels * plate.height,
            sourceWidth / sourceWidthPixels * plate.width,
            sourceHeight / sourceHeightPixels * plate.height);
    }

    private static string FormatRecordingTime(float elapsedSeconds)
    {
        var wholeSeconds = Mathf.Clamp(
            Mathf.FloorToInt(elapsedSeconds), 0,
            Mathf.RoundToInt(MaximumRecordingSeconds));
        return $"{wholeSeconds / 60:00}:{wholeSeconds % 60:00}";
    }

    private string[] BuildRecordLyricRows()
    {
        // Guided recording keeps the written verse authoritative. The hardware
        // can show four rows at once, so longer player-written verses scroll
        // through the same viewport instead of being collapsed into row four.
        if (transcriptionUsesLyricGuide && !string.IsNullOrWhiteSpace(lyrics) &&
            (isRecording || isArmingRecording || isTranscribing ||
             string.IsNullOrWhiteSpace(transcribedLyrics)))
        {
            var guideLines = SplitLyricEditorLines(lyrics);
            transcriptViewportTotalRows = guideLines.Length;
            var maximumStart = Mathf.Max(0, guideLines.Length - 4);
            if (isRecording && transcriptViewportFollowsLatest)
            {
                var totalCharacters = Mathf.Max(1, CompactLyricText(lyrics).Length);
                var currentCharacter = Mathf.RoundToInt(
                    guidedLyricProgress * totalCharacters);
                var traversed = 0;
                var currentLine = 0;
                for (var index = 0; index < guideLines.Length; index++)
                {
                    traversed += CompactLyricText(guideLines[index]).Length;
                    currentLine = index;
                    if (traversed >= currentCharacter) break;
                }
                transcriptViewportStart = Mathf.Clamp(
                    currentLine - 2, 0, maximumStart);
            }
            else
            {
                transcriptViewportStart = Mathf.Clamp(
                    transcriptViewportStart, 0, maximumStart);
            }
            return BuildGuidedLyricRows();
        }

        // During freestyle recording the newest low-latency hypothesis must
        // stay visible. Once recording stops, replace it with the final
        // high-accuracy local transcript when that becomes available.
        var transcript = isRecording && !string.IsNullOrWhiteSpace(liveTranscript)
            ? liveTranscript
            : !string.IsNullOrWhiteSpace(transcribedLyrics)
                ? transcribedLyrics
                : liveTranscript;
        if (!string.IsNullOrWhiteSpace(transcript))
        {
            var allRows = SplitRecordTranscriptRows(transcript);
            transcriptViewportTotalRows = allRows.Count;
            var maximumStart = Mathf.Max(0, allRows.Count - 4);
            if (transcriptViewportFollowsLatest)
                transcriptViewportStart = maximumStart;
            transcriptViewportStart = Mathf.Clamp(
                transcriptViewportStart, 0, maximumStart);
            var markedRows = new string[4];
            var transcriptSearchCursor = 0;
            for (var skipped = 0;
                 skipped < transcriptViewportStart && skipped < allRows.Count;
                 skipped++)
            {
                var skippedRow = allRows[skipped];
                var skippedStart = transcript.IndexOf(skippedRow,
                    transcriptSearchCursor, StringComparison.Ordinal);
                transcriptSearchCursor = (skippedStart < 0
                    ? transcriptSearchCursor
                    : skippedStart) + skippedRow.Length;
            }
            for (var index = 0; index < markedRows.Length; index++)
            {
                var sourceIndex = transcriptViewportStart + index;
                var row = sourceIndex < allRows.Count
                    ? allRows[sourceIndex]
                    : "";
                var rowStart = string.IsNullOrWhiteSpace(row)
                    ? transcriptSearchCursor
                    : transcript.IndexOf(row, transcriptSearchCursor,
                        StringComparison.Ordinal);
                if (rowStart < 0) rowStart = transcriptSearchCursor;
                var confirmedInRow = isRecording &&
                                     !transcriptionUsesLyricGuide
                    ? Mathf.Clamp(liveConfirmedTranscript.Length - rowStart,
                        0, row != null ? row.Length : 0)
                    : -1;
                markedRows[index] = string.IsNullOrWhiteSpace(row)
                    ? ""
                    : BuildLiveTranscriptMarkup(row, confirmedInRow);
                transcriptSearchCursor = rowStart + (row != null ? row.Length : 0);
            }
            if (isRecording)
            {
                for (var index = markedRows.Length - 1; index >= 0; index--)
                {
                    if (string.IsNullOrWhiteSpace(markedRows[index])) continue;
                    if (Mathf.FloorToInt(Time.unscaledTime * 2f) % 2 == 0)
                        markedRows[index] += " <color=#66E0F0>▋</color>";
                    break;
                }
            }
            return markedRows;
        }

        var emptyRows = new string[4];
        transcriptViewportStart = 0;
        transcriptViewportTotalRows = 0;
        emptyRows[0] = vocalClip != null && isTranscribing
            ? "<color=#66E0F0>ANALYZING TAKE // 正在识别完整唱词……</color>"
            : isRecording
                ? liveTranscriptionBusy
                    ? "<color=#66E0F0>LISTENING // 正在识别这一段……</color>"
                    : "<color=#777180>LISTENING // 等待清晰人声……</color>"
                : "<color=#777180>FREESTYLE MODE // 开麦后唱词会显示在这里</color>";
        return emptyRows;
    }

    private void DrawRecordMiniWaveform(Rect rect, float level)
    {
        var strength = Mathf.Clamp01(level * 18f + .10f);
        var centerY = rect.center.y;
        for (var index = 0; index < 28; index++)
        {
            var phase = Time.unscaledTime * 5.2f + index * 1.13f;
            var height = 2f + (4f + 14f * Mathf.Abs(Mathf.Sin(phase))) *
                         strength * (.55f + Hash01(8100 + index) * .55f);
            GUI.color = new Color(beatIce.r, beatIce.g, beatIce.b, .58f + strength * .34f);
            GUI.DrawTexture(new Rect(rect.x + index * rect.width / 28f,
                centerY - height * .5f, 2f, height), whiteTexture);
        }
        GUI.color = Color.white;
    }

    private void DrawRecordWaveform(Rect rect, float level)
    {
        var strength = Mathf.Clamp01(level * 20f + (vocalClip != null ? .18f : .04f));
        GUI.color = new Color(beatIce.r, beatIce.g, beatIce.b, .10f);
        for (var column = 1; column < 6; column++)
            GUI.DrawTexture(new Rect(rect.x + rect.width * column / 6f,
                rect.y, 1f, rect.height), whiteTexture);
        for (var row = 1; row < 5; row++)
            GUI.DrawTexture(new Rect(rect.x, rect.y + rect.height * row / 5f,
                rect.width, 1f), whiteTexture);

        var centerY = rect.center.y;
        for (var index = 0; index < 72; index++)
        {
            var phase = index * 1.77f + (isRecording ? Time.unscaledTime * 6f : 0f);
            var envelope = .24f + .76f * Mathf.Abs(Mathf.Sin(index * .19f + 1.3f));
            var noise = .32f + Hash01(9300 + index * 17) * .68f;
            var height = 3f + rect.height * .40f * strength * envelope * noise *
                         (.45f + .55f * Mathf.Abs(Mathf.Sin(phase)));
            GUI.color = new Color(beatIce.r, beatIce.g, beatIce.b, .50f + noise * .38f);
            GUI.DrawTexture(new Rect(rect.x + index * rect.width / 72f,
                centerY - height, 2f, height * 2f), whiteTexture);
        }
        GUI.color = Color.white;
    }

    private void DrawRecordCountdownOverlay(Rect rect)
    {
        var stepProgress = Mathf.Clamp01(
            Time.unscaledTime - recordingCountdownStepStartedAt);
        var pulse = Mathf.Sin(stepProgress * Mathf.PI);

        // The countdown belongs to the input monitor, so it never covers the
        // lyrics or looks like a modal debug message.
        GUI.color = new Color(.008f, .012f, .025f, .48f + pulse * .12f);
        GUI.DrawTexture(rect, whiteTexture);

        if (recordCountdownStyle == null)
        {
            recordCountdownStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 58,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter,
                clipping = TextClipping.Clip,
                wordWrap = false,
                normal = { textColor = Color.white }
            };
        }

        GUI.color = new Color(beatLavender.r, beatLavender.g, beatLavender.b, .76f);
        GUI.Label(new Rect(rect.x, rect.y + rect.height * .10f,
            rect.width, rect.height * .18f), "GET READY", phoneNavStyle);

        var digitScale = Mathf.Lerp(1.08f, .92f, stepProgress);
        var digitRect = new Rect(
            rect.center.x - rect.width * .24f * digitScale,
            rect.center.y - rect.height * .30f * digitScale,
            rect.width * .48f * digitScale,
            rect.height * .60f * digitScale);
        GUI.color = new Color(beatRose.r, beatRose.g, beatRose.b,
            .82f + pulse * .18f);
        GUI.Label(digitRect, Mathf.Clamp(countInBeat, 1, 3).ToString(),
            recordCountdownStyle);

        var lampWidth = Mathf.Max(8f, rect.width * .045f);
        var lampGap = lampWidth * .62f;
        var lampsWidth = lampWidth * 3f + lampGap * 2f;
        var lampX = rect.center.x - lampsWidth * .5f;
        var lampY = rect.yMax - rect.height * .14f;
        for (var index = 0; index < 3; index++)
        {
            var active = index >= 3 - countInBeat;
            GUI.color = active
                ? new Color(beatRose.r, beatRose.g, beatRose.b, .88f)
                : new Color(beatLavender.r, beatLavender.g, beatLavender.b, .18f);
            GUI.DrawTexture(new Rect(
                lampX + index * (lampWidth + lampGap), lampY,
                lampWidth, Mathf.Max(4f, lampWidth * .28f)), whiteTexture);
        }
        GUI.color = Color.white;
    }

    private void DrawRecordLevelStrip(Rect rect, float level, Color accent)
    {
        const int segments = 12;
        var active = Mathf.RoundToInt(Mathf.Clamp01(level) * segments);
        for (var index = 0; index < segments; index++)
        {
            GUI.color = index < active ? accent : new Color(.075f, .085f, .14f);
            GUI.DrawTexture(new Rect(rect.x + index * rect.width / segments,
                rect.y + 5f, rect.width / segments - 3f, rect.height - 10f), whiteTexture);
        }
        GUI.color = Color.white;
    }

    private void DrawRecordVuMeter(Rect rect, float level)
    {
        const int rows = 14;
        var active = Mathf.RoundToInt(Mathf.Clamp01(level) * rows);
        for (var row = 0; row < rows; row++)
        {
            var color = row > 11 ? beatRose :
                row > 8 ? new Color(.88f, .72f, .25f) :
                new Color(.42f, .82f, .34f);
            GUI.color = row < active ? color : new Color(.08f, .07f, .09f);
            var y = rect.yMax - (row + 1) * rect.height / rows;
            GUI.DrawTexture(new Rect(rect.x + 8f, y + 2f,
                rect.width - 16f, rect.height / rows - 3f), whiteTexture);
        }
        GUI.color = Color.white;
    }

    private void DrawProminentFlowScorePanel()
    {
        var flashing = Time.unscaledTime < flowScoreFlashUntil;
        var accent = flashing ? beatRose : beatIce;

        // Every dynamic element now sits inside a window baked into the new
        // plate. Only glow, numbers and meter fills are painted at runtime.
        var scoreWindow = RecordPlateRect(1268f, 209f, 330f, 80f);
        var scoreStyle = new GUIStyle(beatHeaderStyle)
        {
            fontSize = 30,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleCenter,
            padding = new RectOffset(0, 0, 0, 0)
        };
        if (flashing)
        {
            GUI.color = new Color(accent.r, accent.g, accent.b, .12f);
            GUI.DrawTexture(new Rect(scoreWindow.x + 3f,
                scoreWindow.y + 3f, scoreWindow.width - 6f,
                scoreWindow.height - 6f), whiteTexture);
        }
        DrawPinnedLabel(scoreWindow, $"{flowScore:000}",
            scoreStyle, accent);

        const int scoreSegments = 12;
        var litSegments = Mathf.RoundToInt(
            Mathf.Clamp01(flowScore / 100f) * scoreSegments);
        var rail = RecordPlateRect(1269f, 296f, 331f, 19f);
        var slotWidth = rail.width / scoreSegments;
        for (var index = 0; index < scoreSegments; index++)
        {
            if (index >= litSegments) continue;
            GUI.color = index >= 9 ? beatRose : beatIce;
            GUI.DrawTexture(new Rect(rail.x + index * slotWidth + 2f,
                rail.y + 3f, slotWidth - 4f, rail.height - 6f),
                whiteTexture);
        }

        DrawRecordVuMeter(RecordPlateRect(1258f, 365f, 69f, 246f),
            Mathf.Clamp01(liveInputLevel * 22f));

        DrawRecordMetricLabel(RecordPlateRect(1382f, 344f, 220f, 27f),
            SettingsText("节奏稳定", "STABILITY"));
        DrawRecordMetricLabel(RecordPlateRect(1382f, 417f, 220f, 27f),
            SettingsText("有效演唱", "ACTIVE VOICE"));
        DrawRecordMetricLabel(RecordPlateRect(1382f, 490f, 220f, 27f),
            SettingsText("声音清晰", "CLARITY"));
        DrawRecordMetricLabel(RecordPlateRect(1382f, 562f, 220f, 27f),
            SettingsText("完整度", "COMPLETENESS"));
        DrawBakedFlowValue(RecordPlateRect(1392f, 373f, 202f, 39f),
            vocalRhythmStabilityScore, beatIce);
        DrawBakedFlowValue(RecordPlateRect(1392f, 446f, 202f, 39f),
            vocalActivityScore, acid);
        DrawBakedFlowValue(RecordPlateRect(1392f, 519f, 202f, 39f),
            vocalClarityScore, new Color(.72f, 1f, .24f));
        DrawBakedFlowValue(RecordPlateRect(1392f, 591f, 202f, 39f),
            vocalCompletenessScore, beatRose);

        var headphoneMessage = SettingsText(
            "建议佩戴耳机，可获得更好的录音效果",
            "WEAR HEADPHONES FOR A CLEANER RECORDING");
        var headphoneStyle = new GUIStyle(phoneNavStyle)
        {
            fontSize = 9,
            alignment = TextAnchor.MiddleLeft,
            clipping = TextClipping.Clip,
            wordWrap = false,
            padding = new RectOffset(6, 3, 0, 0)
        };
        DrawPinnedLabel(RecordPlateRect(1301f, 642f, 302f, 33f),
            headphoneMessage, headphoneStyle,
            new Color(.60f, .84f, .88f));

        if (flashing)
            DrawFlowGainCue();
        GUI.color = Color.white;
    }

    private void DrawBakedFlowValue(Rect rect, int value,
        Color accent)
    {
        var active = value > 0;
        var voiceEnergy = isRecording
            ? Mathf.Clamp01(liveInputLevel * 28f)
            : 0f;
        var powered = isRecording || isTranscribing || active;
        var glowAlpha = isRecording
            ? Mathf.Lerp(.24f, .38f, voiceEnergy)
            : active ? .18f : .04f;

        // The plate used to stay almost black while recording, making the
        // changing scores easy to miss. Give every live channel a lit LCD
        // state and let actual microphone energy gently increase the glow.
        GUI.color = new Color(accent.r, accent.g, accent.b,
            powered ? glowAlpha * .28f : .02f);
        GUI.DrawTexture(new Rect(rect.x - 3f, rect.y - 3f,
            rect.width + 6f, rect.height + 6f), whiteTexture);
        GUI.color = new Color(accent.r, accent.g, accent.b, glowAlpha);
        GUI.DrawTexture(new Rect(rect.x + 2f, rect.y + 2f,
            rect.width - 4f, rect.height - 4f), whiteTexture);
        // GUI.color also multiplies text alpha. Reset it before drawing the
        // number; leaving the LCD tint active was the reason values looked
        // almost black even when their score was high.
        GUI.color = Color.white;

        var valueStyle = new GUIStyle(beatHeaderStyle)
        {
            fontSize = 17,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleCenter,
            padding = new RectOffset(0, 0, 0, 0)
        };
        var litText = Color.Lerp(accent, Color.white,
            isRecording ? .34f : .16f);
        DrawPinnedLabel(rect, $"{value:00}", valueStyle,
            powered ? litText : new Color(.40f, .43f, .50f));

        var lamp = new Rect(rect.x - 28f, rect.center.y - 5f, 10f, 10f);
        GUI.color = powered ? litText : new Color(.20f, .10f, .16f);
        GUI.DrawTexture(lamp, whiteTexture);
        GUI.color = Color.white;
    }

    private void DrawRecordMetricLabel(Rect rect, string label)
    {
        // Cover the legacy RHYTHM / CHAIN / KEYWORD / RHYME captions baked
        // into the first version of the plate without replacing the hardware.
        GUI.color = isRecording
            ? new Color(.055f, .050f, .078f, .97f)
            : new Color(.025f, .022f, .037f, .96f);
        GUI.DrawTexture(rect, whiteTexture);
        GUI.color = Color.white;
        var style = new GUIStyle(phoneNavStyle)
        {
            fontSize = 9,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleLeft,
            padding = new RectOffset(7, 2, 0, 0),
            normal = { textColor = isRecording
                ? new Color(.92f, .88f, .96f)
                : new Color(.72f, .67f, .78f) }
        };
        GUI.Label(rect, label, style);
    }

    private string VisibleFlowFeedback()
    {
        if (!UsesEnglishContent())
            return flowScoreFeedback;
        if (isArmingRecording)
            return "SCORING STARTS AFTER THE COUNT-IN";
        if (isTranscribing)
            return "CHECKING KEYWORDS AND END RHYMES...";
        if (flowScore <= 0)
            return isRecording
                ? "LAND A WORD ON THE BEAT TO START THE CHAIN"
                : "MIC READY";
        if (Time.unscaledTime < flowScoreFlashUntil)
            return $"SCORE UPDATED // {flowScore:000}";
        return flowRhythmChain > 1
            ? $"KEEP THE CHAIN // ×{flowRhythmChain}"
            : "KEEP RAPPING // NO PENALTY FOR MISSES";
    }

    private void DrawFlowGainCue()
    {
        // A short peripheral cue touches the lyric CRT, so players notice a
        // score event without having to abandon the line they are reading.
        var cue = RecordPlateRect(595f, 220f, 155f, 38f);
        var pulse = .72f + Mathf.Sin(Time.unscaledTime * 18f) * .18f;
        GUI.color = new Color(beatRose.r, beatRose.g, beatRose.b, pulse);
        GUI.DrawTexture(cue, whiteTexture);
        var cueStyle = new GUIStyle(phoneNavStyle)
        {
            fontSize = 10,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleCenter,
            padding = new RectOffset(3, 3, 0, 0)
        };
        DrawPinnedLabel(cue, $"FLOW +  {flowScore:000}  →",
            cueStyle, Color.white);
    }

    private void DrawLowVoiceWarningOverlay()
    {
        if (!isRecording ||
            Time.unscaledTime >= lowVoiceWarningUntil)
            return;

        var panel = RecordPlateRect(505f, 374f, 662f, 122f);
        var pulse = .82f + Mathf.Sin(Time.unscaledTime * 9f) * .10f;
        GUI.color = new Color(.005f, .008f, .018f, .93f);
        GUI.DrawTexture(panel, whiteTexture);
        GUI.color = new Color(beatRose.r, beatRose.g,
            beatRose.b, pulse);
        GUI.DrawTexture(new Rect(panel.x, panel.y,
            panel.width, 3f), whiteTexture);
        GUI.DrawTexture(new Rect(panel.x, panel.yMax - 3f,
            panel.width, 3f), whiteTexture);
        GUI.DrawTexture(new Rect(panel.x, panel.y,
            4f, panel.height), whiteTexture);
        GUI.DrawTexture(new Rect(panel.xMax - 4f, panel.y,
            4f, panel.height), whiteTexture);

        var titleStyle = new GUIStyle(beatHeaderStyle)
        {
            fontSize = 22,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleCenter,
            padding = new RectOffset(0, 0, 0, 0)
        };
        var body = new GUIStyle(phoneNavStyle)
        {
            fontSize = 10,
            alignment = TextAnchor.MiddleCenter,
            padding = new RectOffset(0, 0, 0, 0)
        };
        DrawPinnedLabel(new Rect(panel.x + 16f, panel.y + 18f,
                panel.width - 32f, 42f),
            SettingsText("声音太小了", "YOUR VOICE IS TOO QUIET"),
            titleStyle, Color.white);
        DrawPinnedLabel(new Rect(panel.x + 16f, panel.y + 65f,
                panel.width - 32f, 28f),
            SettingsText("靠近麦克风一点，或者提高输入音量",
                "MOVE CLOSER TO THE MIC OR RAISE THE INPUT LEVEL"),
            body, beatIce);
        GUI.color = Color.white;
    }

    private string BuildRecordEventFeed()
    {
        var builder = new StringBuilder();
        builder.Append(SettingsText("节奏稳定", "STABILITY")).Append("   ")
            .Append(vocalRhythmStabilityScore).Append('\n');
        builder.Append(SettingsText("有效演唱", "ACTIVE VOICE")).Append("   ")
            .Append(vocalActivityScore).Append('\n');
        builder.Append(SettingsText("声音清晰", "CLARITY")).Append("   ")
            .Append(vocalClarityScore).Append('\n');
        builder.Append(SettingsText("完整度", "COMPLETENESS")).Append("   ")
            .Append(vocalCompletenessScore).Append("\n\n");
        builder.Append(SettingsText("任务加成", "TASK BONUS")).Append(" +")
            .Append(flowKeywordHits * 5).Append("  ")
            .Append(SettingsText("押韵加成", "RHYME BONUS")).Append(" +")
            .Append(flowRhymeBonus)
            .Append('\n');
        if (flowRhymeFinalized)
            builder.Append(SettingsText("韵式", "SCHEME")).Append(' ')
                .Append(flowRhymeScheme).Append("  ")
                .Append(SettingsText("准确", "ACCURACY")).Append(' ')
                .Append(flowRhymeAccuracy).Append("  ")
                .Append(SettingsText("密度", "DENSITY")).Append(' ')
                .Append(flowRhymeDensity).Append('\n');
        else
            builder.Append(SettingsText("押韵将在录音结束后分析",
                "RHYME ANALYSIS RUNS AFTER RECORDING")).Append('\n');
        builder.Append(flowScoreFeedback);
        if (autoToneUnlocked)
            builder.Append("\n\n").Append(autoToneEngineStatus);
        return builder.ToString();
    }

    private bool DrawRecordPlateButton(Rect rect, string label, Color accent,
        bool enabled, bool primary = false)
    {
        var wasEnabled = GUI.enabled;
        GUI.enabled = wasEnabled && enabled;
        var hovered = GUI.enabled && rect.Contains(Event.current.mousePosition);
        var pressed = hovered && Event.current.type == EventType.MouseDown &&
                      Event.current.button == 0;
        if ((hovered || primary && isRecording) && studioLampGlowTexture != null)
        {
            GUI.color = new Color(accent.r, accent.g, accent.b,
                pressed ? .26f : .15f);
            GUI.DrawTexture(new Rect(rect.x + rect.width * .12f,
                rect.y + rect.height * .10f + (pressed ? 2f : 0f),
                rect.width * .76f, rect.height * .78f), studioLampGlowTexture);
        }
        GUI.color = GUI.enabled
            ? new Color(accent.r, accent.g, accent.b, .98f)
            : new Color(.30f, .28f, .34f);
        // The generated button faces sit above the full hardware-module
        // bounds. Centering against the outer module put every caption down
        // near the lower bevel, especially the two-line buttons.
        var labelLift = primary ? 8f : 17f;
        GUI.Label(new Rect(rect.x + 8f,
            rect.y + 8f - labelLift + (pressed ? 2f : 0f),
            rect.width - 16f, rect.height - 16f), label,
            primary ? beatButtonLabelStyle : beatSaveButtonStyle);
        GUI.color = Color.white;
        if (hovered) UseHandCursor(rect);
        var clicked = GUI.Button(rect, GUIContent.none, GUIStyle.none);
        GUI.enabled = wasEnabled;
        return clicked;
    }

    private void DrawMix()
    {
        var pageEnabled = GUI.enabled;
        var working = isMixing || isTranscribing;
        var plate = MixPlateLocalRect();
        if (mixHardwarePlateTexture != null)
        {
            GUI.color = Color.white;
            GUI.DrawTexture(plate, mixHardwarePlateTexture, ScaleMode.StretchToFill);
        }
        else
        {
            DrawBeatChassisPanel(plate, true);
        }

        // The generated plate owns the metal, labels and physical depth.
        // Code only updates the CRT feed and the lights that can actually change.
        var engineerScreen = MixPlateRect(93f, 214f, 908f, 496f);
        if (working)
            DrawMixEngineerAnimation(engineerScreen, true);
        else
            DrawMixTranscriptResult(engineerScreen);
        DrawMixHeaderDisplays(working);
        DrawMixChainLights();
        DrawMixProgressMeter();

        var backRect = MixPlateRect(535f, 785f, 238f, 125f);
        var previewRect = MixPlateRect(801f, 781f, 263f, 136f);
        var submitRect = MixPlateRect(1117f, 783f, 432f, 132f);

        GUI.enabled = pageEnabled;
        if (DrawMixPlateButton(backRect,
                new Rect(535f, 785f, 238f, 125f), beatLavender, true))
            NavigateBack();

        if (DrawMixPlateButton(previewRect,
                new Rect(801f, 781f, 263f, 136f), beatIce, true))
            ToggleMixPreview();

        GUI.enabled = pageEnabled && !working;
        if (DrawMixPlateButton(submitRect,
                new Rect(1117f, 783f, 432f, 132f), beatRose, !working))
        {
            GenerateRelease();
            stage = Stage.Release;
            status = "虚拟发行完成：没有任何录音离开你的电脑";
            BeginReleaseComments();
        }
        if (tutorialRunActive)
            tutorialMixSubmitRect = TutorialContentRect(submitRect);
        GUI.enabled = pageEnabled;
    }

    private static Rect MixPlateLocalRect()
    {
        return new Rect(0f, 0f, 1180f, 664f);
    }

    private static Rect MixPlateRect(float sourceX, float sourceY,
        float sourceWidth, float sourceHeight)
    {
        var plate = MixPlateLocalRect();
        const float sourceWidthPixels = 1672f;
        const float sourceHeightPixels = 941f;
        return new Rect(
            plate.x + sourceX / sourceWidthPixels * plate.width,
            plate.y + sourceY / sourceHeightPixels * plate.height,
            sourceWidth / sourceWidthPixels * plate.width,
            sourceHeight / sourceHeightPixels * plate.height);
    }

    private void DrawMixHeaderDisplays(bool working)
    {
        DrawMixDigitalOverlay(MixPlateRect(465f, 47f, 132f, 62f),
            $"{beatBpms[beatIndex]} BPM");
        DrawMixDigitalOverlay(MixPlateRect(617f, 47f, 157f, 62f),
            working ? "MIXING" : "MASTER 01");

        var waveRect = MixPlateRect(794f, 48f, 347f, 60f);
        GUI.color = new Color(.006f, .016f, .026f, .96f);
        GUI.DrawTexture(waveRect, whiteTexture);
        DrawBeatWaveform(new Rect(waveRect.x + 8f, waveRect.y + 9f,
            waveRect.width * .66f, waveRect.height - 18f));
        GUI.color = beatIce;
        var elapsed = Mathf.Clamp01(mixProgress) * 8f;
        GUI.Label(new Rect(waveRect.x + waveRect.width * .70f, waveRect.y + 4f,
                waveRect.width * .28f, waveRect.height - 8f),
            $"00:{elapsed:00.00}", phoneNavStyle);
        GUI.color = Color.white;
    }

    private void DrawMixDigitalOverlay(Rect rect, string value)
    {
        GUI.color = new Color(.006f, .016f, .026f, .96f);
        GUI.DrawTexture(rect, whiteTexture);
        GUI.color = beatIce;
        GUI.Label(rect, value, phoneNavStyle);
        GUI.color = Color.white;
    }

    private void DrawMixChainLights()
    {
        var thresholds = new[] { .25f, .52f, .78f, 1f };
        var sourceYs = new[] { 241f, 326f, 412f, 499f };
        for (var row = 0; row < thresholds.Length; row++)
        {
            var complete = mixProgress >= thresholds[row] &&
                           (row < 3 || !isTranscribing);
            for (var segment = 0; segment < 6; segment++)
            {
                // Align to the illuminated inner faces, not the black bezels.
                // The six physical slots use a 26.5 px pitch on the source art.
                var lamp = MixPlateRect(1278f + segment * 26.5f,
                    sourceYs[row], 19f, 14f);
                GUI.color = complete && segment < 4
                    ? beatIce
                    : new Color(.055f, .065f, .105f, .96f);
                GUI.DrawTexture(lamp, whiteTexture);
            }
            var stateLamp = MixPlateRect(1550f, sourceYs[row], 15f, 13f);
            GUI.color = complete ? beatRose : new Color(.15f, .08f, .13f, .92f);
            GUI.DrawTexture(stateLamp, whiteTexture);
        }
        GUI.color = Color.white;
    }

    private void DrawMixProgressMeter()
    {
        // Match the 13 physical cells baked into the progress-meter frame.
        // Their inner faces begin at source (1346, 655); the old overlay began
        // 14 px too far left and 10 px too low, so it spilled across the bezel.
        const int segments = 13;
        var active = Mathf.RoundToInt(Mathf.Clamp01(mixProgress) * segments);
        for (var index = 0; index < segments; index++)
        {
            var segment = MixPlateRect(1346f + index * 19f, 655f, 14f, 27f);
            GUI.color = index < active
                ? (index >= segments - 2 ? beatRose : beatIce)
                : new Color(.055f, .065f, .105f, .96f);
            GUI.DrawTexture(segment, whiteTexture);
        }
        GUI.color = Color.white;
    }

    private void DrawMixEngineerAnimation(Rect rect, bool working)
    {
        if (mixEngineerFramesTexture == null)
        {
            GUI.color = new Color(.008f, .018f, .032f, .94f);
            GUI.DrawTexture(rect, whiteTexture);
            GUI.color = beatLavender;
            GUI.Label(rect, working ? "ENGINEER AT WORK" : "MASTER READY",
                beatButtonLabelStyle);
            GUI.color = Color.white;
            return;
        }

        var frame = working
            ? Mathf.FloorToInt(Time.unscaledTime * 5f) % 8
            : 0;
        const int columns = 4;
        const int rows = 2;
        var frameWidth = mixEngineerFramesTexture.width / (float)columns;
        var frameHeight = mixEngineerFramesTexture.height / (float)rows;
        const float inset = 3f;
        var column = frame % columns;
        var row = frame / columns;
        var sourceX = column * frameWidth + inset;
        var sourceY = row * frameHeight + inset;
        var sourceWidth = frameWidth - inset * 2f;
        var sourceHeight = frameHeight - inset * 2f;
        var uv = new Rect(
            sourceX / mixEngineerFramesTexture.width,
            1f - (sourceY + sourceHeight) / mixEngineerFramesTexture.height,
            sourceWidth / mixEngineerFramesTexture.width,
            sourceHeight / mixEngineerFramesTexture.height);
        GUI.color = Color.white;
        GUI.DrawTextureWithTexCoords(rect, mixEngineerFramesTexture, uv, true);

        GUI.color = new Color(0f, 0f, 0f, .10f);
        for (var y = rect.y + 2f; y < rect.yMax - 2f; y += 4f)
            GUI.DrawTexture(new Rect(rect.x + 2f, y, rect.width - 4f, 1f),
                whiteTexture);
        GUI.color = Color.white;
    }

    private void DrawMixTranscriptResult(Rect rect)
    {
        // Once both mastering and local ASR are complete, the engineer feed is
        // replaced entirely by the words that were actually recognized from
        // this take. Never fall back to the lyric guide here: the screen is
        // evidence of what the microphone heard.
        GUI.color = new Color(.003f, .010f, .019f, .985f);
        GUI.DrawTexture(rect, whiteTexture);
        GUI.color = new Color(beatIce.r, beatIce.g, beatIce.b, .045f);
        GUI.DrawTextureWithTexCoords(rect, noiseTexture,
            new Rect(Time.unscaledTime * .12f, 0f, 10f, 6f));
        for (var y = rect.y + 3f; y < rect.yMax - 2f; y += 4f)
            GUI.DrawTexture(new Rect(rect.x + 2f, y,
                rect.width - 4f, 1f), whiteTexture);

        var inset = Mathf.Max(16f, rect.width * .035f);
        var headerHeight = Mathf.Max(34f, rect.height * .11f);
        GUI.color = beatIce;
        GUI.Label(new Rect(rect.x + inset, rect.y + 8f,
                rect.width * .58f, headerHeight),
            "AI VOCAL TRANSCRIPT // LOCAL", releaseHeaderStyle);
        GUI.color = new Color(.54f, .57f, .67f);
        GUI.Label(new Rect(rect.x + rect.width * .62f, rect.y + 8f,
                rect.width * .34f - inset, headerHeight),
            $"{WhisperLanguageCode().ToUpperInvariant()} / OFFLINE",
            releaseSmallStyle);

        GUI.color = new Color(beatIce.r, beatIce.g, beatIce.b, .32f);
        GUI.DrawTexture(new Rect(rect.x + inset,
            rect.y + headerHeight + 5f,
            rect.width - inset * 2f, 1f), whiteTexture);

        if (!string.IsNullOrWhiteSpace(transcribedLyrics))
        {
            var rows = SplitRecordTranscriptRows(transcribedLyrics);
            transcriptViewportTotalRows = rows.Count;
            var maximumStart = Mathf.Max(0, rows.Count - 4);
            if (transcriptViewportFollowsLatest)
                transcriptViewportStart = maximumStart;
            transcriptViewportStart = Mathf.Clamp(
                transcriptViewportStart, 0, maximumStart);
            HandleTranscriptViewportScroll(rect);
            var rowsTop = rect.y + headerHeight + 18f;
            var footerHeight = Mathf.Max(28f, rect.height * .10f);
            var rowHeight = (rect.yMax - footerHeight - rowsTop - 8f) / 4f;
            for (var index = 0; index < 4; index++)
            {
                var sourceIndex = transcriptViewportStart + index;
                var row = sourceIndex < rows.Count ? rows[sourceIndex] : "";
                var rowRect = new Rect(rect.x + inset, rowsTop + index * rowHeight,
                    rect.width - inset * 2f, rowHeight);
                GUI.color = new Color(.40f, .45f, .54f);
                GUI.Label(new Rect(rowRect.x, rowRect.y, 38f, rowRect.height),
                    $"{sourceIndex + 1:00}", lyricLineNumberStyle);
                GUI.color = Color.white;
                GUI.Label(new Rect(rowRect.x + 42f, rowRect.y,
                        rowRect.width - 42f, rowRect.height),
                    string.IsNullOrWhiteSpace(row)
                        ? "<color=#343B48>· · ·</color>"
                        : BuildLiveTranscriptMarkup(row),
                    liveTranscriptStyle);
                if (index < 3)
                {
                    GUI.color = new Color(beatIce.r, beatIce.g, beatIce.b, .065f);
                    GUI.DrawTexture(new Rect(rowRect.x, rowRect.yMax - 1f,
                        rowRect.width, 1f), whiteTexture);
                }
            }
        }
        else
        {
            GUI.color = new Color(.66f, .63f, .72f);
            GUI.Label(new Rect(rect.x + inset, rect.y + headerHeight + 38f,
                    rect.width - inset * 2f, rect.height * .42f),
                "没有识别出清晰唱词\n\n" + transcriptionStatus,
                releaseCommentStyle);
        }

        GUI.color = new Color(.48f, .52f, .61f);
        GUI.Label(new Rect(rect.x + inset, rect.yMax - rect.height * .10f,
                rect.width - inset * 2f, rect.height * .08f),
            !string.IsNullOrWhiteSpace(transcribedLyrics)
                ? $"TRANSCRIPT SAVED // {transcribedLyrics.Length} 字 // " +
                  $"{TranscriptViewportRangeLabel()} // 录音未上传"
                : $"TRANSCRIPT EMPTY // {transcriptionStatus}",
            releaseSmallStyle);
        GUI.color = Color.white;
    }

    private bool DrawMixPlateButton(Rect rect, Rect sourcePixels,
        Color accentColor, bool enabled)
    {
        var interactive = GUI.enabled && enabled;
        var hovered = interactive && rect.Contains(Event.current.mousePosition);
        var pressed = hovered && Event.current.type == EventType.MouseDown &&
                      Event.current.button == 0;
        var face = new Rect(rect.x + rect.width * .08f,
            rect.y + rect.height * .12f, rect.width * .84f, rect.height * .72f);

        if (!enabled)
        {
            GUI.color = new Color(.01f, .01f, .02f, .42f);
            GUI.DrawTexture(face, whiteTexture);
        }
        else if (hovered)
        {
            GUI.color = new Color(accentColor.r, accentColor.g,
                accentColor.b, pressed ? .20f : .10f);
            GUI.DrawTexture(face, whiteTexture);
        }

        if (pressed && mixHardwarePlateTexture != null)
        {
            GUI.color = new Color(.005f, .005f, .012f, .72f);
            GUI.DrawTexture(face, whiteTexture);
            var innerSource = new Rect(
                sourcePixels.x + sourcePixels.width * .08f,
                sourcePixels.y + sourcePixels.height * .12f,
                sourcePixels.width * .84f,
                sourcePixels.height * .72f);
            var uv = new Rect(
                innerSource.x / mixHardwarePlateTexture.width,
                1f - (innerSource.y + innerSource.height) /
                mixHardwarePlateTexture.height,
                innerSource.width / mixHardwarePlateTexture.width,
                innerSource.height / mixHardwarePlateTexture.height);
            GUI.color = Color.white;
            GUI.DrawTextureWithTexCoords(new Rect(face.x, face.y + 2f,
                face.width, face.height), mixHardwarePlateTexture, uv, true);
        }

        GUI.color = Color.white;
        if (hovered) UseHandCursor(rect);
        return interactive &&
               GUI.Button(rect, GUIContent.none, GUIStyle.none);
    }

    private void ToggleMixPreview()
    {
        if (beatSource == null || vocalSource == null) return;
        if (beatSource.isPlaying || vocalSource.isPlaying)
        {
            beatSource.Pause();
            vocalSource.Pause();
            status = "PREVIEW PAUSED // 混音师终于可以喘口气";
            return;
        }
        beatSource.UnPause();
        vocalSource.UnPause();
        status = "PREVIEW // 正在监听混音结果";
    }

    private void DrawRelease()
    {
        var elapsed = ReleaseSequenceElapsed();
        var plate = ReleasePlateLocalRect();
        GUI.color = Color.white;
        if (releaseForumPlateTexture != null)
            GUI.DrawTexture(plate, releaseForumPlateTexture, ScaleMode.StretchToFill);
        else
        {
            GUI.color = new Color(.012f, .014f, .026f);
            GUI.DrawTexture(plate, whiteTexture);
        }

        var screen = ReleasePlateRect(125f, 92f, 1320f, 742f);
        GUI.color = new Color(1f, 1f, 1f, .035f);
        GUI.DrawTextureWithTexCoords(screen, noiseTexture,
            new Rect(Time.unscaledTime * .31f, Time.unscaledTime * .07f, 14f, 8f));
        GUI.color = Color.white;

        GUI.Label(ReleasePlateRect(165f, 104f, 560f, 45f),
            "UNDERGO BBS // RELEASE THREAD", releaseHeaderStyle);
        GUI.Label(ReleasePlateRect(785f, 105f, 168f, 42f),
            "● LOCAL / OFFLINE", releaseSmallStyle);
        GUI.Label(ReleasePlateRect(970f, 105f, 112f, 42f),
            $"在线 {Mathf.Clamp(18 + releaseVisibleCommentCount * 5, 18, 99)}", releaseSmallStyle);
        GUI.Label(ReleasePlateRect(1110f, 105f, 100f, 42f),
            $"回复 {releaseVisibleCommentCount}", releaseSmallStyle);
        GUI.Label(ReleasePlateRect(1265f, 105f, 155f, 42f),
            $"THREAD #{briefIndex + 1:0000}", releaseSmallStyle);

        if (elapsed < 5.76f)
        {
            DrawReleaseCinematicScores(elapsed);
            DrawReleaseSkipButton();
            GUI.color = Color.white;
            return;
        }

        var slide = Mathf.SmoothStep(0f, 1f,
            Mathf.InverseLerp(5.76f, 6.52f, elapsed));
        var centered = new Rect(220f, 144f, 740f, 500f);
        var docked = ReleasePlateRect(145f, 174f, 370f, 588f);
        var summaryRect = LerpRect(centered, docked, slide);
        DrawReleaseSummaryPanel(summaryRect, slide);
        if (slide < .999f)
        {
            DrawReleaseSkipButton();
            GUI.color = Color.white;
            return;
        }

        GUI.Label(ReleasePlateRect(555f, 178f, 430f, 34f),
            "置顶  厂牌老板 // UNDERGO", releaseHeaderStyle);
        DrawReleaseAvatar(ReleasePlateRect(559f, 232f, 73f, 82f), 7, acid);
        GUI.Label(ReleasePlateRect(652f, 220f, 720f, 88f),
            ReleaseBossReview(), releaseCommentStyle);
        GUI.Label(ReleasePlateRect(652f, 301f, 360f, 28f),
            $"刚刚  ·  综合 {rating}/100", releaseSmallStyle);

        GUI.Label(ReleasePlateRect(548f, 355f, 300f, 34f),
            "听众评价", releaseHeaderStyle);
        DrawReleaseCommentRows();
        DrawReleaseCommentLoading();

        var nextButton = ReleasePlateRect(618f, 772f, 374f, 52f);
        var studioButton = ReleasePlateRect(1015f, 772f, 386f, 52f);
        if (ReleaseSequenceComplete())
        {
            if (GUI.Button(nextButton, GUIContent.none, GUIStyle.none))
                ResetRun();
            if (GUI.Button(studioButton, GUIContent.none, GUIStyle.none))
                ReturnToStudioAfterRelease();
            GUI.Label(nextButton, tutorialRunActive
                ? !tutorialReleaseCommentsAcknowledged
                    ? aiGenerating ? "评论加载中……" : "先看看评论区"
                    : "完成教程  [F5]"
                : "再做一首  [F5]", releaseButtonStyle);
            GUI.Label(studioButton, "返回工作室  [ESC]", releaseButtonStyle);
            if (tutorialRunActive)
                tutorialReleaseFinishRect = TutorialContentRect(nextButton);
            if (nextButton.Contains(Event.current.mousePosition))
                UseHandCursor(nextButton);
            if (studioButton.Contains(Event.current.mousePosition))
                UseHandCursor(studioButton);
        }

        GUI.color = Color.white;
    }

    private void DrawReleaseCinematicScores(float elapsed)
    {
        var panel = new Rect(190f, 118f, 800f, 525f);
        GUI.color = new Color(.005f, .009f, .018f, .97f);
        GUI.DrawTexture(panel, whiteTexture);
        GUI.color = new Color(beatLavender.r, beatLavender.g, beatLavender.b, .75f);
        DrawOutline(panel, 2f);
        GUI.color = Color.white;

        GUI.Label(new Rect(panel.x + 26f, panel.y + 16f, panel.width - 52f, 38f),
            "RELEASE RESULT // FINAL MASTER", releaseHeaderStyle);

        if (elapsed >= .30f)
        {
            var pulse = 1f + Mathf.Clamp01(1.02f - elapsed) * .12f;
            var gradeRect = ScaleRectAroundCenter(
                new Rect(panel.x + 170f, panel.y + 62f, panel.width - 340f, 96f), pulse);
            GUI.color = ReleaseGrade() == "S" ? acid : beatIce;
            GUI.Label(new Rect(panel.x + 70f, panel.y + 72f, 170f, 56f),
                SettingsText("综合等级", "GRADE"), releaseHeaderStyle);
            GUI.Label(gradeRect, ReleaseGrade(), releaseBadgeStyle);
            GUI.color = Color.white;
        }

        var recordingProgress = Mathf.SmoothStep(0f, 1f,
            Mathf.InverseLerp(.92f, 1.82f, elapsed));
        var beatProgress = Mathf.SmoothStep(0f, 1f,
            Mathf.InverseLerp(2.02f, 2.92f, elapsed));
        var totalProgress = Mathf.SmoothStep(0f, 1f,
            Mathf.InverseLerp(3.12f, 4.02f, elapsed));
        DrawCinematicScoreRow(panel, panel.y + 180f,
            SettingsText("录音评分", "VOCAL SCORE"), ReleaseRecordingScore(),
            recordingProgress, beatIce, elapsed >= .92f);
        DrawCinematicScoreRow(panel, panel.y + 270f,
            SettingsText("BEAT 评分", "BEAT SCORE"), ReleaseBeatScore(),
            beatProgress, acid, elapsed >= 2.02f);
        DrawCinematicScoreRow(panel, panel.y + 360f,
            SettingsText("综合评分", "OVERALL SCORE"), rating,
            totalProgress, beatRose, elapsed >= 3.12f);

        if (elapsed >= 4.30f)
        {
            var rewardProgress = Mathf.SmoothStep(0f, 1f,
                Mathf.InverseLerp(4.30f, 5.38f, elapsed));
            GUI.color = new Color(.025f, .045f, .06f, .95f);
            GUI.DrawTexture(new Rect(panel.x + 28f, panel.yMax - 76f,
                panel.width - 56f, 54f), whiteTexture);
            GUI.color = acid;
            GUI.Label(new Rect(panel.x + 48f, panel.yMax - 70f,
                    panel.width - 96f, 42f),
                $"▶ {Mathf.RoundToInt(plays * rewardProgress):N0}　" +
                $"¥ {Mathf.RoundToInt(releaseIncome * rewardProgress):N0}　" +
                $"{SettingsText("粉丝", "FANS")} +{Mathf.RoundToInt(releaseFanGain * rewardProgress)}　" +
                $"{SettingsText("声望", "REP")} +{Mathf.RoundToInt(releaseLabelGain * rewardProgress)}",
                releaseLabelStyle);
            GUI.color = Color.white;
        }
    }

    private void DrawCinematicScoreRow(Rect panel, float y, string label,
        int target, float progress, Color accentColor, bool visible)
    {
        if (!visible) return;
        var current = Mathf.RoundToInt(target * progress);
        GUI.Label(new Rect(panel.x + 58f, y, 230f, 42f), label, releaseLabelStyle);
        var numberStyle = new GUIStyle(releaseBadgeStyle)
        {
            alignment = TextAnchor.MiddleRight,
            fontSize = 34
        };
        GUI.color = accentColor;
        GUI.Label(new Rect(panel.x + panel.width - 285f, y - 8f, 220f, 56f),
            $"{current:000} / 100", numberStyle);
        GUI.color = Color.white;
        DrawReleaseScoreMeter(new Rect(panel.x + 58f, y + 48f,
            panel.width - 116f, 15f), current, accentColor);
    }

    private void DrawReleaseSummaryPanel(Rect panel, float compactness)
    {
        GUI.color = new Color(.005f, .009f, .018f, .97f);
        GUI.DrawTexture(panel, whiteTexture);
        GUI.color = new Color(beatLavender.r, beatLavender.g, beatLavender.b, .75f);
        DrawOutline(panel, 2f);
        GUI.color = Color.white;

        var font = Mathf.RoundToInt(Mathf.Lerp(23f, 15f, compactness));
        var title = new GUIStyle(releaseHeaderStyle) { fontSize = font };
        var label = new GUIStyle(releaseLabelStyle)
        {
            fontSize = Mathf.RoundToInt(Mathf.Lerp(21f, 14f, compactness))
        };
        var badge = new GUIStyle(releaseBadgeStyle)
        {
            fontSize = Mathf.RoundToInt(Mathf.Lerp(56f, 40f, compactness)),
            alignment = TextAnchor.MiddleCenter
        };
        GUI.Label(new Rect(panel.x + 18f, panel.y + 10f, panel.width - 36f, 38f),
            "RELEASE RESULT", title);
        GUI.color = acid;
        GUI.Label(new Rect(panel.x + panel.width * .52f, panel.y + 48f,
            panel.width * .40f, 66f), ReleaseGrade(), badge);
        GUI.color = Color.white;
        GUI.Label(new Rect(panel.x + 20f, panel.y + 58f,
            panel.width * .48f, 42f), SettingsText("综合等级", "GRADE"), label);

        var rowY = panel.y + 125f;
        var rowGap = (panel.height - 260f) / 3f;
        DrawDockedScoreRow(panel, rowY, SettingsText("录音", "VOCAL"),
            ReleaseRecordingScore(), beatIce, label);
        DrawDockedScoreRow(panel, rowY + rowGap, "BEAT",
            ReleaseBeatScore(), acid, label);
        DrawDockedScoreRow(panel, rowY + rowGap * 2f,
            SettingsText("综合", "OVERALL"), rating, beatRose, label);

        GUI.Label(new Rect(panel.x + 20f, panel.yMax - 104f,
            panel.width - 40f, 34f), $"▶ {plays:N0}　　¥ {releaseIncome:N0}", label);
        GUI.Label(new Rect(panel.x + 20f, panel.yMax - 69f,
            panel.width - 40f, 34f),
            $"{SettingsText("粉丝", "FANS")} +{releaseFanGain}　" +
            $"{SettingsText("声望", "REP")} +{releaseLabelGain}", releaseSmallStyle);
        if (releaseMemeViral)
        {
            GUI.color = acid;
            GUI.Label(new Rect(panel.x + 20f, panel.yMax - 39f,
                    panel.width - 40f, 28f),
                SettingsText($"⚡ MEME +{releaseMemeBonusPlays:N0}",
                    $"⚡ MEME +{releaseMemeBonusPlays:N0}"), releaseSmallStyle);
            GUI.color = Color.white;
        }
        else if (producerCollabReleased)
        {
            GUI.color = producerCollabSucceeded ? acid : beatRose;
            GUI.Label(new Rect(panel.x + 20f, panel.yMax - 39f,
                    panel.width - 40f, 28f),
                producerCollabSucceeded
                    ? SettingsText("制作人合作达标 +¥120", "PRODUCER GOAL CLEARED +¥120")
                    : SettingsText("制作人合作未达 B 级", "PRODUCER GOAL MISSED"),
                releaseSmallStyle);
            GUI.color = Color.white;
        }
    }

    private void DrawDockedScoreRow(Rect panel, float y, string name,
        int score, Color accentColor, GUIStyle label)
    {
        GUI.Label(new Rect(panel.x + 20f, y, panel.width - 40f, 30f),
            $"{name}　{score:000}", label);
        DrawReleaseScoreMeter(new Rect(panel.x + 20f, y + 31f,
            panel.width - 40f, 12f), score, accentColor);
    }

    private void DrawReleaseCommentLoading()
    {
        var loading = releaseVisibleCommentCount < liveComments.Count || aiGenerating;
        var rect = ReleasePlateRect(985f, 710f, 405f, 42f);
        if (!loading)
        {
            GUI.Label(rect, aiCommentStatus, releaseSmallStyle);
            return;
        }

        var frame = Mathf.FloorToInt(Time.unscaledTime * 5f) % 4;
        var dots = new string('●', frame) + new string('·', 3 - frame);
        GUI.color = beatIce;
        GUI.Label(rect, SettingsText($"评论加载中 {dots}", $"LOADING COMMENTS {dots}"),
            releaseSmallStyle);
        GUI.color = Color.white;
    }

    private void DrawReleaseSkipButton()
    {
        var skip = new Rect(925f, 676f, 190f, 42f);
        GUI.color = new Color(.01f, .02f, .035f, .94f);
        GUI.DrawTexture(skip, whiteTexture);
        GUI.color = Color.white;
        if (GUI.Button(skip, GUIContent.none, GUIStyle.none))
            SkipReleaseSequence();
        GUI.Label(skip, SettingsText("跳过  [空格]", "SKIP  [SPACE]"), releaseSmallStyle);
        if (skip.Contains(Event.current.mousePosition)) UseHandCursor(skip);
    }

    private static Rect LerpRect(Rect from, Rect to, float progress)
    {
        return new Rect(
            Mathf.Lerp(from.x, to.x, progress),
            Mathf.Lerp(from.y, to.y, progress),
            Mathf.Lerp(from.width, to.width, progress),
            Mathf.Lerp(from.height, to.height, progress));
    }

    private void DrawOutline(Rect rect, float thickness)
    {
        GUI.DrawTexture(new Rect(rect.x, rect.y, rect.width, thickness), whiteTexture);
        GUI.DrawTexture(new Rect(rect.x, rect.yMax - thickness, rect.width, thickness), whiteTexture);
        GUI.DrawTexture(new Rect(rect.x, rect.y, thickness, rect.height), whiteTexture);
        GUI.DrawTexture(new Rect(rect.xMax - thickness, rect.y, thickness, rect.height), whiteTexture);
    }

    private static Rect ScaleRectAroundCenter(Rect rect, float scale)
    {
        var width = rect.width * scale;
        var height = rect.height * scale;
        return new Rect(rect.center.x - width * .5f, rect.center.y - height * .5f,
            width, height);
    }

    private void ReturnToStudioAfterRelease()
    {
        ResetRun();
        status = "已返回工作室 · 发行数据已经结算";
    }

    private static Rect ReleasePlateLocalRect()
    {
        return new Rect(0f, 48f, 1180f, 663.4f);
    }

    private static Rect ReleasePlateRect(float x, float y, float width, float height)
    {
        var plate = ReleasePlateLocalRect();
        const float sourceWidth = 1672f;
        const float sourceHeight = 941f;
        return new Rect(
            plate.x + x / sourceWidth * plate.width,
            plate.y + y / sourceHeight * plate.height,
            width / sourceWidth * plate.width,
            height / sourceHeight * plate.height);
    }

    private string ReleaseGrade()
    {
        if (rating >= 88) return "S";
        if (rating >= 75) return "A";
        if (rating >= 58) return "B";
        if (rating >= 35) return "C";
        return "D";
    }

    private int ReleaseRecordingScore()
    {
        var kind = AnalyzeVocalTake(out _, out _);
        if (kind == VocalTakeKind.Missing || kind == VocalTakeKind.Silent)
            return Mathf.Clamp(flowScore, 0, 24);
        if (kind == VocalTakeKind.Fragmented)
            return Mathf.Clamp(flowScore, 20, 58);
        if (kind == VocalTakeKind.Simulated)
            return 45;
        if (kind == VocalTakeKind.Quiet)
            return Mathf.Clamp(CurrentLyricDraftScore(), 42, 72);
        return Mathf.Clamp(flowScore, 25, 100);
    }

    private int ReleaseBeatScore()
    {
        if (rhythmHits > 0)
            return Mathf.Clamp(Mathf.RoundToInt(RhythmGroove()), 35, 100);
        var activeSteps = 0;
        var melodySteps = 0;
        for (var track = 0; track < pattern.GetLength(0); track++)
        for (var step = 0; step < pattern.GetLength(1); step++)
        {
            if (!pattern[track, step]) continue;
            activeSteps++;
            if (track == 3) melodySteps++;
        }
        var themeBonus = beatIndex == ThemeBeatIndex() ? 5 : 0;
        return Mathf.Clamp(Mathf.RoundToInt(
            62f + activeSteps * .55f + melodySteps * 1.2f + themeBonus), 55, 96);
    }

    private void DrawReleaseScoreMeter(Rect rect, int score, Color accentColor)
    {
        GUI.color = new Color(.10f, .11f, .18f);
        GUI.DrawTexture(rect, whiteTexture);
        GUI.color = new Color(accentColor.r, accentColor.g, accentColor.b, .90f);
        GUI.DrawTexture(new Rect(rect.x + 2f, rect.y + 2f,
            (rect.width - 4f) * Mathf.Clamp01(score / 100f), rect.height - 4f), whiteTexture);
        GUI.color = new Color(.02f, .03f, .05f, .62f);
        for (var x = rect.x + 12f; x < rect.xMax; x += 14f)
            GUI.DrawTexture(new Rect(x, rect.y, 2f, rect.height), whiteTexture);
        GUI.color = Color.white;
    }

    private string ReleaseBossReview()
    {
        if (string.IsNullOrWhiteSpace(releaseBossReview))
            releaseBossReview = PickBossReview();
        return releaseBossReview;
    }

    private void DrawReleaseCommentRows()
    {
        var commentPanel = ReleasePlateRect(540f, 390f, 865f, 350f);
        var visibleCount = Mathf.Min(releaseVisibleCommentCount, liveComments.Count);
        if (commentPanel.Contains(Event.current.mousePosition) &&
            Event.current.type == EventType.ScrollWheel && visibleCount > 4)
        {
            releaseCommentFirstVisible = Mathf.Clamp(
                releaseCommentFirstVisible + (Event.current.delta.y > 0f ? 1 : -1),
                0, Mathf.Max(0, visibleCount - 4));
            Event.current.Use();
        }

        var firstComment = Mathf.Clamp(releaseCommentFirstVisible,
            0, Mathf.Max(0, visibleCount - 4));
        for (var row = 0; row < 4; row++)
        {
            // The artwork uses a 90 px row pitch. The previous 87 px spacing
            // accumulated error, leaving every subsequent avatar farther above
            // its frame. Draw inside the frame so its baked border stays visible.
            var y = 399f + row * 90f;
            var commentIndex = firstComment + row;
            if (commentIndex >= visibleCount)
                continue;
            var author = commentIndex < liveCommentAuthors.Count
                ? liveCommentAuthors[commentIndex]
                : "---";
            var persona = commentIndex < liveCommentPersonas.Count
                ? liveCommentPersonas[commentIndex]
                : CommentPersona.RapHead;
            var accent = CommentPersonaAccent(persona);
            if (commentIndex == visibleCount - 1 &&
                Time.unscaledTime < releaseCommentPopUntil)
            {
                var flash = Mathf.InverseLerp(releaseCommentPopUntil,
                    releaseCommentPopUntil - .24f, Time.unscaledTime);
                GUI.color = new Color(accent.r, accent.g, accent.b, .10f * flash);
                GUI.DrawTexture(ReleasePlateRect(543f, y - 3f, 854f, 78f), whiteTexture);
            }
            DrawReleaseAvatar(ReleasePlateRect(552f, y + 5f, 54f, 54f),
                StableCommentSeed(author), accent);
            GUI.color = accent;
            GUI.Label(ReleasePlateRect(625f, y - 2f, 230f, 28f),
                author, releaseLabelStyle);
            GUI.color = Color.white;
            GUI.Label(ReleasePlateRect(800f, y - 2f, 170f, 28f),
                $"刚刚 · #{firstComment + row + 1:00}", releaseSmallStyle);
            var comment = liveComments[commentIndex];
            GUI.Label(ReleasePlateRect(625f, y + 27f, 720f, 38f),
                comment, releaseCommentStyle);
        }
        GUI.color = Color.white;
    }

    private Color CommentPersonaAccent(CommentPersona persona)
    {
        switch (persona)
        {
            case CommentPersona.Fan: return acid;
            case CommentPersona.Hater: return beatRose;
            default: return beatIce;
        }
    }

    private static int StableCommentSeed(string author)
    {
        unchecked
        {
            var hash = 17;
            foreach (var character in author ?? "")
                hash = hash * 31 + character;
            return hash;
        }
    }

    private void DrawReleaseAvatar(Rect rect, int seed, Color accentColor)
    {
        GUI.color = new Color(.015f, .025f, .045f);
        GUI.DrawTexture(rect, whiteTexture);
        GUI.color = new Color(accentColor.r, accentColor.g, accentColor.b, .72f);
        GUI.DrawTexture(new Rect(rect.x + 3f, rect.y + 3f, rect.width - 6f, 2f), whiteTexture);
        GUI.DrawTexture(new Rect(rect.x + 3f, rect.yMax - 5f, rect.width - 6f, 2f), whiteTexture);
        var cell = Mathf.Max(3f, rect.width / 10f);
        var artTop = rect.center.y - cell * 2.5f;
        for (var y = 0; y < 5; y++)
        for (var x = 0; x < 6; x++)
        {
            if (Hash01(seed * 97 + x * 17 + y * 31) < .48f) continue;
            GUI.DrawTexture(new Rect(
                rect.center.x + (x - 3) * cell,
                artTop + y * cell,
                cell - 1f, cell - 1f), whiteTexture);
        }
        GUI.color = Color.white;
    }

    private void BeginMicrophoneWarmup()
    {
        if (microphoneInputReady || microphoneInputPreparing)
            return;
        microphoneAmbientLevel = 0f;
        microphoneInputPreparing = true;
        var generation = ++microphoneInputGeneration;
        StartCoroutine(PrepareMicrophoneInputRoutine(generation));
    }

    private bool MicrophoneInputContextActive()
    {
        return stage == Stage.Record || dissBattleOpen;
    }

    private IEnumerator PrepareMicrophoneInputRoutine(int generation)
    {
        // Let the recording page render before macOS initializes CoreAudio.
        yield return new WaitForEndOfFrame();
        yield return null;

        if (generation != microphoneInputGeneration || !MicrophoneInputContextActive())
        {
            microphoneInputPreparing = false;
            yield break;
        }

        string[] devices;
        try
        {
            devices = Microphone.devices;
        }
        catch (Exception exception)
        {
            microphoneInputPreparing = false;
            microphoneInputReady = false;
            status = $"麦克风初始化失败 · {exception.Message}";
            yield break;
        }

        if (devices == null || devices.Length == 0)
        {
            microphoneInputPreparing = false;
            microphoneInputReady = false;
            microphoneDeviceName = "";
            status = "没有检测到麦克风 · 仍可使用安静模式";
            yield break;
        }

        microphoneDeviceName = devices[0];
        status = $"正在准备麦克风：{microphoneDeviceName}";
        try
        {
            microphoneInputClip = Microphone.Start(
                microphoneDeviceName, true, MicrophoneBufferSeconds, MicrophoneSampleRate);
        }
        catch (Exception exception)
        {
            microphoneInputClip = null;
            microphoneInputPreparing = false;
            microphoneInputReady = false;
            status = $"无法打开麦克风 · {exception.Message}";
            yield break;
        }

        var waitStarted = Time.realtimeSinceStartup;
        while (generation == microphoneInputGeneration &&
               MicrophoneInputContextActive() &&
               CurrentMicrophonePosition() <= 0 &&
               Time.realtimeSinceStartup - waitStarted < 2.5f)
            yield return null;

        if (generation != microphoneInputGeneration || !MicrophoneInputContextActive())
        {
            StopMicrophoneInput();
            yield break;
        }

        microphoneInputPreparing = false;
        microphoneInputReady = microphoneInputClip != null && CurrentMicrophonePosition() > 0;
        if (microphoneInputReady)
        {
            status = $"录音输入已就绪：{microphoneDeviceName} · {gameLanguageNames[gameLanguageIndex]}";
            liveTranscriptionStatus = transcriptionUsesLyricGuide
                ? "歌词本辅助已开启 · 可以开始录音"
                : "现场发挥模式 · 可以开始录音";
        }
        else
        {
            StopMicrophoneInput();
            status = "麦克风没有返回输入 · 仍可使用安静模式";
        }
    }

    private int CurrentMicrophonePosition()
    {
        if (string.IsNullOrEmpty(microphoneDeviceName) || microphoneInputClip == null)
            return 0;
        try
        {
            return Mathf.Max(0, Microphone.GetPosition(microphoneDeviceName));
        }
        catch
        {
            return 0;
        }
    }

    private void UpdateMicrophoneAmbientBaseline()
    {
        if (!MicrophoneInputContextActive() || !microphoneInputReady ||
            microphoneInputClip == null || isRecording || isArmingRecording)
            return;

        var position = CurrentMicrophonePosition();
        if (position <= 0)
            return;

        // Learn the room floor while the player is reading the lyrics. This
        // replaces the old four-beat calibration that made RECORD feel frozen.
        var measured = MeasureRecentInputLevel(microphoneInputClip, position);
        microphoneAmbientLevel = microphoneAmbientLevel <= 0f
            ? measured
            : Mathf.Lerp(microphoneAmbientLevel, measured, .075f);
    }

    private void StopMicrophoneInput()
    {
        microphoneInputGeneration++;
        if (!string.IsNullOrEmpty(microphoneDeviceName))
        {
            try
            {
                if (Microphone.IsRecording(microphoneDeviceName))
                    Microphone.End(microphoneDeviceName);
            }
            catch
            {
                // The device may have disappeared while the page was open.
            }
        }
        microphoneInputClip = null;
        microphoneDeviceName = "";
        microphoneInputReady = false;
        microphoneInputPreparing = false;
        microphoneAmbientLevel = 0f;
    }

    private void StartRecording()
    {
        if (isRecording || isArmingRecording)
            return;

        // Change the visible state before doing any process or audio cleanup.
        // On macOS both CoreAudio startup and terminating an ASR process can
        // briefly occupy the main thread, so the button event itself must stay light.
        isArmingRecording = true;
        recordButtonPressedTimestamp = System.Diagnostics.Stopwatch.GetTimestamp();
        countInBeat = 0;
        status = microphoneInputReady
            ? "录音输入已就绪 · 准备倒数 3 秒"
            : "正在连接录音输入……";
        StartCoroutine(BeginRecordingRoutine());
    }

    private void CancelRecordingCountIn()
    {
        if (!isArmingRecording)
            return;
        isArmingRecording = false;
        countInBeat = 0;
        beatSource.Stop();
        status = "录音倒数已取消 · 准备好后再次按 RECORD";
    }

    private IEnumerator BeginRecordingRoutine()
    {
        yield return null;
        LogRecordingLatency("RECORD click → next rendered frame",
            recordButtonPressedTimestamp, 45d);
        var cleanupStartedAt = System.Diagnostics.Stopwatch.GetTimestamp();
        CancelLiveTranscription(true);
        CancelFinalTranscription();
        vocalSource.Stop();
        vocalIsFallback = false;
        quietModeTake = false;
        vocalContentMode = transcriptionUsesLyricGuide ? 1 : 2;
        transcribedLyrics = "";
        transcriptionStatus = "尚未分析实际唱词";
        ResetFlowScore();
        LogRecordingLatency("recording state cleanup",
            cleanupStartedAt, 12d);

        if (!microphoneInputReady)
        {
            BeginMicrophoneWarmup();
            var waitStarted = Time.realtimeSinceStartup;
            while (isArmingRecording &&
                   microphoneInputPreparing &&
                   Time.realtimeSinceStartup - waitStarted < 3f)
                yield return null;
        }

        if (!isArmingRecording)
            yield break;

        if (!microphoneInputReady || microphoneInputClip == null)
        {
            isArmingRecording = false;
            status = "没有检测到麦克风，已切换到安静模式";
            CreateQuietTake();
            yield break;
        }

        beatSource.Stop();
        autoToneClip = null;
        recordingLeakFloor = 0f;
        recordingGateThreshold = Mathf.Max(.009f, microphoneAmbientLevel * 1.8f);
        liveInputLevel = 0f;
        isRecording = false;
        countInBeat = 3;
        status = "倒数 3 秒 · 准备开麦";
        StartCoroutine(ArmRecordingRoutine());
    }

    private static void LogRecordingLatency(string phase, long startedAt, double warningThresholdMs)
    {
        if (startedAt <= 0)
            return;
        var elapsedMs =
            (System.Diagnostics.Stopwatch.GetTimestamp() - startedAt) * 1000d /
            System.Diagnostics.Stopwatch.Frequency;
        if (elapsedMs >= warningThresholdMs)
            Debug.LogWarning($"[REC PERF] {phase}: {elapsedMs:0.0} ms");
    }

    private IEnumerator ArmRecordingRoutine()
    {
        if (!isArmingRecording || !microphoneInputReady) yield break;

        // A visible, frame-driven countdown keeps the page responsive. Unlike
        // the old count-in, this does no CoreAudio work and no room calibration.
        for (var remaining = 3; remaining >= 1; remaining--)
        {
            countInBeat = remaining;
            recordingCountdownStepStartedAt = Time.unscaledTime;
            status = $"倒数 {remaining} 秒 · 准备开麦";
            var countdownEndsAt = Time.realtimeSinceStartup + 1f;
            while (Time.realtimeSinceStartup < countdownEndsAt)
            {
                if (!isArmingRecording)
                    yield break;
                yield return null;
            }
        }

        recordingLeakFloor = microphoneAmbientLevel;
        recordingGateThreshold = Mathf.Max(.009f, recordingLeakFloor * 1.8f);
        beatSource.Stop();
        beatSource.time = 0f;
        const double scheduleLead = .05d;
        recordingStartSample = PositiveModulo(
            CurrentMicrophonePosition() + Mathf.RoundToInt((float)scheduleLead * MicrophoneSampleRate),
            microphoneInputClip.samples);
        var dspStart = AudioSettings.dspTime + scheduleLead;
        beatSource.PlayScheduled(dspStart);
        countInBeat = 0;
        isArmingRecording = false;
        isRecording = true;
        recordStartedAt = Time.time + (float)scheduleLead;
        liveTranscriptionStatus = "正在检测输入音量";
        var liveGeneration = liveTranscriptionGeneration;
        StartCoroutine(LiveTranscriptionRoutine(liveGeneration));
        status = "● REC　从第一拍开始 · 最多录60秒 · 可随时STOP";
    }

    private void StopRecording()
    {
        if (!isRecording) return;
        var position = CurrentMicrophonePosition();
        isRecording = false;
        isArmingRecording = false;
        beatSource.volume = .55f;
        CancelLiveTranscription(false);
        liveInputLevel = 0f;
        var recordedSamples = CircularSampleDistance(
            recordingStartSample, position, microphoneInputClip != null ? microphoneInputClip.samples : 0);
        if (microphoneInputClip == null || recordedSamples <= 0)
        {
            CreateFallbackVocal();
            status = "麦克风没有返回有效声音，已使用模拟Take";
            return;
        }
        vocalClip = TrimCircularClipRange(microphoneInputClip, recordingStartSample, position);
        if (vocalClip == null)
        {
            CreateFallbackVocal();
            status = "录音缓冲区读取失败，已使用模拟Take";
            return;
        }
        SuppressRecordedBeatLeak(vocalClip, recordingGateThreshold);
        vocalIsFallback = false;
        quietModeTake = false;
        autoToneClip = null;
        FinalizeVocalPerformanceScores();
        status = "Take已保存 · 正在本地计算 FLOW SCORE";
        transcriptionStatus = "正在分析关键词与押韵……";
        flowScoreFeedback = "正在本地识别歌词并计算加分……";
        var scoreGeneration = ++transcriptionGeneration;
        if (dissBattleOpen && dissBattlePhase == 0)
            StartCoroutine(TranscribeDissVocalRoutine(scoreGeneration));
        else
            StartCoroutine(TranscribeVocalRoutine(scoreGeneration));
    }

    private IEnumerator LiveTranscriptionRoutine(int generation)
    {
        var nextSnapshotAt = Time.realtimeSinceStartup + 2.2f;
        var voiceSeenSinceSnapshot = false;
        var previousMonitorAt = Time.realtimeSinceStartup;
        while (isRecording && generation == liveTranscriptionGeneration)
        {
            var monitorAt = Time.realtimeSinceStartup;
            var monitorDelta = Mathf.Clamp(monitorAt - previousMonitorAt, 0f, .2f);
            previousMonitorAt = monitorAt;
            var position = CurrentMicrophonePosition();
            var rawLevel = MeasureRecentInputLevel(microphoneInputClip, position);
            var voiceOnlyLevel = Mathf.Max(0f, rawLevel - recordingGateThreshold);
            liveInputLevel = Mathf.Lerp(liveInputLevel, voiceOnlyLevel, .42f);
            if (liveInputLevel > .014f)
                voiceSeenSinceSnapshot = true;
            UpdateGuidedPerformance(monitorDelta);
            if (!liveTranscriptionBusy)
                liveTranscriptionStatus = liveInputLevel > .018f
                    ? "检测到人声 · 准备下一段识别"
                    : "等待人声 · 已忽略 Beat 漏音";

            if (!liveTranscriptionBusy &&
                voiceSeenSinceSnapshot &&
                Time.realtimeSinceStartup >= nextSnapshotAt &&
                CircularSampleDistance(recordingStartSample, position,
                    microphoneInputClip != null ? microphoneInputClip.samples : 0) >=
                Mathf.RoundToInt(1.8f * MicrophoneSampleRate))
            {
                var recordedSamples = CircularSampleDistance(
                    recordingStartSample, position, microphoneInputClip.samples);
                var windowSamples = Mathf.Min(recordedSamples,
                    Mathf.RoundToInt(5.5f * microphoneInputClip.frequency));
                var windowStart = PositiveModulo(position - windowSamples,
                    microphoneInputClip.samples);
                var snapshot = TrimCircularClipRange(
                    microphoneInputClip, windowStart, position);
                if (snapshot != null)
                {
                    SuppressRecordedBeatLeak(snapshot, recordingGateThreshold);
                    StartCoroutine(TranscribeAndDestroyLiveSnapshot(snapshot, generation));
                }
                nextSnapshotAt = Time.realtimeSinceStartup + 1.6f;
                voiceSeenSinceSnapshot = false;
            }
            yield return new WaitForSecondsRealtime(.08f);
        }
    }

    private IEnumerator TranscribeAndDestroyLiveSnapshot(AudioClip snapshot, int generation)
    {
        yield return StartCoroutine(TranscribeLiveSnapshot(snapshot, generation));
        if (snapshot != null)
            Destroy(snapshot);
    }

    private static float MeasureRecentInputLevel(AudioClip clip, int position)
    {
        if (clip == null || position < 0) return 0f;
        const int window = 2048;
        var length = Mathf.Min(window, clip.samples);
        var samples = new float[length * clip.channels];
        var offset = PositiveModulo(position - length, clip.samples);
        if (offset + length <= clip.samples)
        {
            if (!clip.GetData(samples, offset)) return 0f;
        }
        else
        {
            var tailFrames = clip.samples - offset;
            var tail = new float[tailFrames * clip.channels];
            var head = new float[(length - tailFrames) * clip.channels];
            if (!clip.GetData(tail, offset) || !clip.GetData(head, 0)) return 0f;
            Array.Copy(tail, 0, samples, 0, tail.Length);
            Array.Copy(head, 0, samples, tail.Length, head.Length);
        }
        var sum = 0f;
        for (var index = 0; index < samples.Length; index++)
            sum += samples[index] * samples[index];
        return Mathf.Sqrt(sum / Mathf.Max(1, samples.Length));
    }

    private static void SuppressRecordedBeatLeak(AudioClip clip, float threshold)
    {
        if (clip == null || threshold <= 0f) return;
        var channels = Mathf.Max(1, clip.channels);
        var samples = new float[clip.samples * channels];
        if (!clip.GetData(samples, 0)) return;

        var envelope = 0f;
        var gain = .52f;
        var holdFrames = 0;
        // Calibration uses an RMS window while this pass follows sample peaks,
        // so the opening threshold must be higher than the measured RMS leak.
        var openThreshold = Mathf.Max(.009f, threshold * 1.35f);
        var closeThreshold = openThreshold * .68f;
        var holdDuration = Mathf.RoundToInt(clip.frequency * .090f);

        for (var frame = 0; frame < clip.samples; frame++)
        {
            var peak = 0f;
            var sampleOffset = frame * channels;
            for (var channel = 0; channel < channels; channel++)
                peak = Mathf.Max(peak, Mathf.Abs(samples[sampleOffset + channel]));

            envelope = peak > envelope ? peak : envelope * .9985f;
            if (envelope >= openThreshold)
                holdFrames = holdDuration;
            else if (holdFrames > 0)
                holdFrames--;

            var targetGain = holdFrames > 0 || envelope >= closeThreshold ? 1f : .52f;
            var smoothing = targetGain > gain ? .10f : .0012f;
            gain += (targetGain - gain) * smoothing;
            for (var channel = 0; channel < channels; channel++)
                samples[sampleOffset + channel] *= gain;
        }
        clip.SetData(samples, 0);
    }

    private static string BuildCompactInputMeterMarkup(float level)
    {
        var activeBars = Mathf.Clamp(Mathf.RoundToInt(level * 115f), 0, 14);
        var builder = new StringBuilder("<size=20>");
        for (var index = 0; index < 14; index++)
            builder.Append(index < activeBars
                ? (index > 10 ? "<color=#FF477E>▮</color>" : "<color=#BDFF14>▮</color>")
                : "<color=#292431>▯</color>");
        builder.Append("</size>　<color=#AAA6B5>");
        builder.Append(activeBars == 0 ? "还没听到人声" :
            activeBars < 4 ? "听到了，可以再靠近一点" : "人声输入正常");
        builder.Append("</color>");
        return builder.ToString();
    }

    private IEnumerator TranscribeWithPersistentQwenRoutine(
        string wavPath,
        int generation,
        bool liveRequest,
        Action<bool, string> completed)
    {
        StartQwenLiveServer();
        if (qwenLiveServerProcess == null && !qwenLiveServerStarting)
        {
            completed(false, "");
            yield break;
        }
        var readyPath = Path.Combine(QwenLiveServerDirectory(), "ready.json");
        var readyStartedAt = Time.realtimeSinceStartup;
        var readyTimeout = liveRequest ? 14f : 30f;
        while (!QwenLiveServerIsReady() &&
               Time.realtimeSinceStartup - readyStartedAt < readyTimeout)
        {
            if (liveRequest && generation != liveTranscriptionGeneration ||
                !liveRequest && generation != transcriptionGeneration)
            {
                completed(false, "");
                yield break;
            }
            if (qwenLiveServerProcess != null)
            {
                try
                {
                    if (qwenLiveServerProcess.HasExited)
                        break;
                }
                catch { break; }
            }
            yield return null;
        }
        if (!File.Exists(readyPath) || !QwenLiveServerIsReady())
        {
            completed(false, "");
            yield break;
        }

        var requestId = DateTime.UtcNow.Ticks + "-" +
                        UnityEngine.Random.Range(1000, 9999);
        var serverDirectory = QwenLiveServerDirectory();
        var requestPath = Path.Combine(serverDirectory,
            $"request-{requestId}.json");
        var temporaryRequestPath = requestPath + ".tmp";
        var responsePath = Path.Combine(serverDirectory,
            $"response-{requestId}.json");
        try
        {
            var requestPayload = new QwenServerRequest
            {
                audio = wavPath,
                language = QwenLanguageName(),
                prompt = transcriptionUsesLyricGuide
                    ? BuildWhisperPrompt()
                    : "Rap vocal. Preserve slang, code-switching and proper nouns.",
                max_new_tokens = liveRequest ? 256 : 1024
            };
            File.WriteAllText(temporaryRequestPath,
                JsonUtility.ToJson(requestPayload));
            File.Move(temporaryRequestPath, requestPath);
        }
        catch
        {
            completed(false, "");
            yield break;
        }

        var startedAt = Time.realtimeSinceStartup;
        var timeout = liveRequest ? 18f : 60f;
        while (!File.Exists(responsePath) &&
               Time.realtimeSinceStartup - startedAt < timeout)
        {
            if (liveRequest && generation != liveTranscriptionGeneration ||
                !liveRequest && generation != transcriptionGeneration)
            {
                completed(false, "");
                yield break;
            }
            yield return null;
        }

        var succeeded = false;
        var transcript = "";
        if (File.Exists(responsePath))
        {
            try
            {
                var payload = JsonUtility.FromJson<QwenServerResponse>(
                    File.ReadAllText(responsePath));
                succeeded = payload != null && payload.ok &&
                            IsUsefulTranscript(payload.text);
                transcript = payload != null ? payload.text : "";
                File.Delete(responsePath);
            }
            catch { }
        }
        completed(succeeded, transcript);
    }

    private IEnumerator TranscribeLiveSnapshot(AudioClip snapshot, int generation)
    {
        liveTranscriptionBusy = true;
        liveTranscriptionStatus = qwenLiveServerStarting
            ? "高精度识别正在启动"
            : "正在确认最近一句";
        var workDirectory = Path.Combine(Application.temporaryCachePath, "undergo-whisper-live");
        Directory.CreateDirectory(workDirectory);
        var token = DateTime.UtcNow.Ticks.ToString();
        var wavPath = Path.Combine(workDirectory, $"live-{token}.wav");
        var outputPrefix = Path.Combine(workDirectory, $"live-{token}-text");
        try
        {
            WriteClipAsWav(snapshot, wavPath);
        }
        catch (Exception exception)
        {
            liveTranscriptionStatus = $"音频切片失败：{exception.Message}";
            liveTranscriptionBusy = false;
            yield break;
        }

        var qwenSucceeded = false;
        var qwenTranscript = "";
        yield return StartCoroutine(TranscribeWithPersistentQwenRoutine(
            wavPath, generation, true,
            (succeeded, transcript) =>
            {
                qwenSucceeded = succeeded;
                qwenTranscript = transcript;
            }));
        if (generation != liveTranscriptionGeneration)
        {
            liveTranscriptionBusy = false;
            yield break;
        }
        if (qwenSucceeded)
        {
            ApplyLiveHypothesis(qwenTranscript);
            liveTranscriptionStatus =
                $"高精度临时识别 · 已确认 {liveConfirmedTranscript.Length} 字";
            liveTranscriptionBusy = false;
            yield break;
        }

        var whisperExecutable = ResolveWhisperCliPath();
        var whisperModel = ResolveLiveWhisperModel();
        if (string.IsNullOrWhiteSpace(whisperExecutable) || !File.Exists(whisperModel))
        {
            liveTranscriptionStatus = "实时识别暂时不可用";
            liveTranscriptionBusy = false;
            yield break;
        }

        liveTranscriptionStatus = "高精度识别未就绪 · 使用兼容模式";
        try
        {
            var startInfo = new System.Diagnostics.ProcessStartInfo
            {
                FileName = whisperExecutable,
                Arguments = $"-ng -m {QuoteProcessArgument(whisperModel)} -f {QuoteProcessArgument(wavPath)} " +
                            $"-l {WhisperLanguageCode()} -t 8 -bo 1 -bs 1 -sns -nth 0.45 --prompt " +
                            $"{QuoteProcessArgument(BuildWhisperPrompt(false))} " +
                            $"-otxt -of {QuoteProcessArgument(outputPrefix)} -np -nt",
                UseShellExecute = false,
                CreateNoWindow = true
            };
            liveWhisperProcess = System.Diagnostics.Process.Start(startInfo);
        }
        catch (Exception exception)
        {
            liveTranscriptionStatus = $"识别启动失败：{exception.Message}";
            liveTranscriptionBusy = false;
            yield break;
        }

        var process = liveWhisperProcess;
        var startedAt = Time.realtimeSinceStartup;
        while (ProcessIsRunning(process) &&
               Time.realtimeSinceStartup - startedAt < 45f &&
               generation == liveTranscriptionGeneration)
            yield return null;

        if (generation != liveTranscriptionGeneration)
        {
            TerminateProcessInBackground(process);
            liveTranscriptionBusy = false;
            yield break;
        }

        if (process == null || ProcessIsRunning(process))
        {
            TerminateProcessInBackground(process);
            liveTranscriptionStatus = "实时识别暂时跟不上";
            liveTranscriptionBusy = false;
            yield break;
        }

        var transcriptPath = outputPrefix + ".txt";
        if (process.ExitCode == 0 && File.Exists(transcriptPath))
        {
            var result = CleanTranscript(File.ReadAllText(transcriptPath));
            if (IsUsefulTranscript(result))
            {
                ApplyLiveHypothesis(result);
            }
        }
        liveTranscriptionStatus = string.IsNullOrWhiteSpace(liveTranscript)
            ? "还没有听清"
            : $"临时识别 {liveTranscript.Length} 字";
        liveTranscriptionBusy = false;
        if (ReferenceEquals(liveWhisperProcess, process))
            liveWhisperProcess = null;
        process.Dispose();
    }

    private void ApplyLiveHypothesis(string incoming)
    {
        incoming = CleanTranscript(incoming);
        if (!IsUsefulTranscript(incoming))
            return;

        if (string.IsNullOrWhiteSpace(livePreviousHypothesis))
        {
            liveTentativeTranscript = incoming;
        }
        else if (TryFindStableTranscriptSpan(
                     livePreviousHypothesis, incoming,
                     out var previousEnd, out var incomingEnd))
        {
            var stableChunk = livePreviousHypothesis.Substring(0, previousEnd);
            liveConfirmedTranscript = AppendTranscriptChunk(
                liveConfirmedTranscript, stableChunk);
            liveTentativeTranscript = incoming.Substring(incomingEnd).Trim();
            UpdateGuidedAlignmentFromTranscript(liveConfirmedTranscript);
            UpdateFlowScore(liveConfirmedTranscript);
        }
        else
        {
            // Do not let one unstable window rewrite text that has already been
            // confirmed by two recognitions.
            liveTentativeTranscript = incoming;
        }

        livePreviousHypothesis = incoming;
        liveTranscript = JoinTranscriptParts(
            liveConfirmedTranscript, liveTentativeTranscript);
    }

    private static bool TryFindStableTranscriptSpan(
        string previous,
        string incoming,
        out int previousEnd,
        out int incomingEnd)
    {
        previousEnd = 0;
        incomingEnd = 0;
        if (string.IsNullOrWhiteSpace(previous) ||
            string.IsNullOrWhiteSpace(incoming))
            return false;

        var bestLength = 0;
        var bestPreviousStart = 0;
        var bestIncomingStart = 0;
        for (var previousStart = 0; previousStart < previous.Length; previousStart++)
        {
            for (var incomingStart = 0; incomingStart < incoming.Length; incomingStart++)
            {
                var length = 0;
                while (previousStart + length < previous.Length &&
                       incomingStart + length < incoming.Length &&
                       char.ToLowerInvariant(previous[previousStart + length]) ==
                       char.ToLowerInvariant(incoming[incomingStart + length]))
                    length++;
                if (length <= bestLength)
                    continue;
                bestLength = length;
                bestPreviousStart = previousStart;
                bestIncomingStart = incomingStart;
            }
        }

        var containsCjk = false;
        for (var index = 0; index < bestLength; index++)
        {
            var character = previous[bestPreviousStart + index];
            if (character >= 0x4e00 && character <= 0x9fff)
            {
                containsCjk = true;
                break;
            }
        }
        var requiredLength = containsCjk ? 2 : 5;
        if (bestLength < requiredLength)
            return false;

        previousEnd = bestPreviousStart + bestLength;
        incomingEnd = bestIncomingStart + bestLength;
        return true;
    }

    private static string AppendTranscriptChunk(string existing, string chunk)
    {
        existing = CleanTranscript(existing);
        chunk = CleanTranscript(chunk);
        if (string.IsNullOrWhiteSpace(existing)) return chunk;
        if (string.IsNullOrWhiteSpace(chunk)) return existing;
        if (existing.IndexOf(chunk, StringComparison.OrdinalIgnoreCase) >= 0)
            return existing;

        var maximumOverlap = Mathf.Min(existing.Length, chunk.Length);
        for (var overlap = maximumOverlap; overlap >= 2; overlap--)
        {
            if (string.Compare(existing, existing.Length - overlap,
                    chunk, 0, overlap, StringComparison.OrdinalIgnoreCase) != 0)
                continue;
            return existing + chunk.Substring(overlap);
        }
        return JoinTranscriptParts(existing, chunk);
    }

    private static string JoinTranscriptParts(string first, string second)
    {
        first = (first ?? "").Trim();
        second = (second ?? "").Trim();
        if (first.Length == 0) return second;
        if (second.Length == 0) return first;
        var needsSpace = char.IsLetterOrDigit(first[first.Length - 1]) &&
                         char.IsLetterOrDigit(second[0]) &&
                         first[first.Length - 1] < 0x4e00 &&
                         second[0] < 0x4e00;
        return first + (needsSpace ? " " : "") + second;
    }

    private static string MergeLiveTranscript(string existing, string incoming)
    {
        existing = CleanTranscript(existing);
        incoming = CleanTranscript(incoming);
        if (string.IsNullOrWhiteSpace(existing)) return incoming;
        if (string.IsNullOrWhiteSpace(incoming)) return existing;
        if (incoming.IndexOf(existing, StringComparison.OrdinalIgnoreCase) >= 0)
            return incoming;
        if (existing.IndexOf(incoming, StringComparison.OrdinalIgnoreCase) >= 0)
            return existing;

        // Live snapshots contain the recording from its beginning up to the
        // current moment. Prefer the more complete hypothesis, but join a clear
        // suffix/prefix overlap when the recognizer changes punctuation.
        var maximumOverlap = Mathf.Min(existing.Length, incoming.Length);
        for (var overlap = maximumOverlap; overlap >= 2; overlap--)
        {
            if (string.Compare(existing, existing.Length - overlap,
                    incoming, 0, overlap, StringComparison.OrdinalIgnoreCase) == 0)
                return existing + incoming.Substring(overlap);
        }
        return incoming.Length >= existing.Length ? incoming : existing;
    }

    private void CancelLiveTranscription(bool clearText)
    {
        liveTranscriptionGeneration++;
        var process = liveWhisperProcess;
        liveWhisperProcess = null;
        TerminateProcessInBackground(process);
        liveTranscriptionBusy = false;
        liveInputLevel = 0f;
        if (clearText)
        {
            liveTranscript = "";
            liveConfirmedTranscript = "";
            liveTentativeTranscript = "";
            livePreviousHypothesis = "";
            transcriptViewportStart = 0;
            transcriptViewportTotalRows = 0;
            transcriptViewportFollowsLatest = true;
            liveTranscriptionStatus = "等待录音";
        }
    }

    private string BuildLiveTranscriptMarkup(
        string transcript, int confirmedCharacterCount = -1)
    {
        var keyword = CurrentKeyword();
        var highlightedKeyword = MatchedKeywordToken(transcript, keyword);
        var keywordMask = new bool[transcript.Length];
        var rhymeMask = new bool[transcript.Length];
        if (!string.IsNullOrWhiteSpace(highlightedKeyword))
            MarkAllTokenMatches(transcript, highlightedKeyword, keywordMask);
        if (flowRhymeFinalized && !isRecording)
            foreach (var token in flowRhymeTokens)
                MarkLastTokenMatch(transcript, token, rhymeMask);

        var builder = new StringBuilder("<color=#AAA6B5>");
        for (var index = 0; index < transcript.Length; index++)
        {
            var tentative = confirmedCharacterCount >= 0 &&
                            index >= confirmedCharacterCount;
            var character = EscapeRichText(transcript[index].ToString());
            if (tentative)
                builder.Append("<color=#596572>").Append(character).Append("</color>");
            else if (keywordMask[index] && rhymeMask[index])
                builder.Append("<color=#FFD166><b>").Append(character)
                    .Append("</b></color>");
            else if (keywordMask[index])
                builder.Append("<color=#BDFF14><b>").Append(character)
                    .Append("</b></color>");
            else if (rhymeMask[index])
                builder.Append("<color=#C58CFF><b>").Append(character).Append("</b></color>");
            else
                builder.Append(character);
        }
        builder.Append("</color>");
        return builder.ToString();
    }

    private static void MarkAllTokenMatches(string text, string token,
        bool[] mask)
    {
        if (string.IsNullOrWhiteSpace(text) || string.IsNullOrWhiteSpace(token))
            return;
        var cursor = 0;
        while (cursor < text.Length)
        {
            var match = text.IndexOf(token, cursor,
                StringComparison.OrdinalIgnoreCase);
            if (match < 0) break;
            for (var index = match;
                 index < Mathf.Min(mask.Length, match + token.Length); index++)
                mask[index] = true;
            cursor = match + Mathf.Max(1, token.Length);
        }
    }

    private static void MarkLastTokenMatch(string text, string token,
        bool[] mask)
    {
        if (string.IsNullOrWhiteSpace(text) || string.IsNullOrWhiteSpace(token))
            return;
        var match = text.LastIndexOf(token,
            StringComparison.OrdinalIgnoreCase);
        if (match < 0) return;
        for (var index = match;
             index < Mathf.Min(mask.Length, match + token.Length); index++)
            mask[index] = true;
    }

    private void UpdateGuidedPerformance(float deltaTime)
    {
        if (!isRecording)
            return;

        UpdateLowVoiceWarning(deltaTime);
        var voicePresent = liveInputLevel > .012f;
        if (voicePresent)
        {
            flowDetectedVoiceSeconds += Mathf.Max(0f, deltaTime);
            flowClarityTotal += Mathf.InverseLerp(.0025f, .035f,
                liveInputLevel);
            flowClaritySamples++;
        }
        if (voicePresent && transcriptionUsesLyricGuide &&
            !string.IsNullOrWhiteSpace(lyrics))
        {
            guidedVoiceSeconds += Mathf.Max(0f, deltaTime);
            var lyricCharacters = Mathf.Max(1, CompactLyricText(lyrics).Length);
            var expectedVocalSeconds = Mathf.Clamp(
                lyricCharacters * .12f, 4.5f,
                MaximumRecordingSeconds - 2f);
            var voiceProgress = guidedVoiceSeconds / expectedVocalSeconds;
            var elapsedProgress = Mathf.Clamp01(
                (Time.time - recordStartedAt) /
                (MaximumRecordingSeconds - .5f));
            guidedLyricProgress = Mathf.Max(guidedLyricProgress,
                Mathf.Clamp01(Mathf.Min(voiceProgress, elapsedProgress + .16f)));
        }

        UpdateLiveVocalComponents();
        RecalculateFlowScore();

        // Detect a vocal onset rather than rewarding continuous room noise. The
        // tolerance deliberately covers almost half an eighth-note: this is a
        // welcoming rap game, not a studio-grade timing exam.
        var risingTransient = voicePresent &&
                              (flowPreviousVoiceLevel <= .011f ||
                               liveInputLevel > flowPreviousVoiceLevel * 1.42f);
        flowPreviousVoiceLevel = liveInputLevel;
        var now = Time.time;
        if (!risingTransient || now - flowLastOnsetAt < .16f ||
            flowRhythmAttempts >= 40)
            return;

        flowLastOnsetAt = now;
        flowRhythmAttempts++;
        var secondsPerBeat = 60f / Mathf.Max(1f, beatBpms[beatIndex]);
        var subdivision = secondsPerBeat * .5f;
        var elapsed = Mathf.Max(0f, now - recordStartedAt);
        var nearestGrid = Mathf.Round(elapsed / subdivision) * subdivision;
        var timingError = Mathf.Abs(elapsed - nearestGrid);
        var tolerance = Mathf.Clamp(subdivision * .44f, .085f, .145f);
        var maximumError = Mathf.Max(.001f, subdivision * .5f);
        flowTimingQualityTotal += Mathf.Clamp01(1f - timingError / maximumError);
        if (timingError <= tolerance)
        {
            flowRhythmHits++;
            flowRhythmChain++;
            guidedLastRhythmAwardAt = guidedVoiceSeconds;
            UpdateLiveVocalComponents();
            var gained = RecalculateFlowScore();
            if (gained > 0)
            {
                flowScoreFlashUntil = Time.unscaledTime + .90f;
                flowScoreFeedback =
                    $"+{gained}　踩中节拍 · FLOW CHAIN ×{flowRhythmChain}";
            }
        }
        else
        {
            flowRhythmChain = 0;
            UpdateLiveVocalComponents();
            RecalculateFlowScore();
            flowScoreFeedback = "擦过拍点 · 不扣分，下一句继续";
        }
    }

    private void UpdateLiveVocalComponents()
    {
        if (flowRhythmAttempts > 0)
        {
            var hitRate = flowRhythmHits / (float)flowRhythmAttempts;
            var timingQuality = flowTimingQualityTotal / flowRhythmAttempts;
            var measured = (hitRate * .65f + timingQuality * .35f) * 100f;
            var confidence = Mathf.InverseLerp(2f, 8f, flowRhythmAttempts);
            vocalRhythmStabilityScore = Mathf.Clamp(Mathf.RoundToInt(
                Mathf.Lerp(35f, measured, confidence)), 0, 100);
        }

        var elapsed = Mathf.Max(.1f, Time.time - recordStartedAt);
        var liveActivityRatio = flowDetectedVoiceSeconds / elapsed;
        vocalActivityScore = Mathf.Clamp(Mathf.RoundToInt(
            Mathf.InverseLerp(.08f, .58f, liveActivityRatio) * 100f), 0, 100);

        if (flowClaritySamples > 0)
            vocalClarityScore = Mathf.Clamp(Mathf.RoundToInt(
                flowClarityTotal / flowClaritySamples * 100f), 0, 100);

        if (transcriptionUsesLyricGuide && !string.IsNullOrWhiteSpace(lyrics))
        {
            var guidedProgress = Mathf.Max(guidedLyricProgress,
                guidedConfirmedProgress);
            vocalCompletenessScore = Mathf.Clamp(
                Mathf.RoundToInt(guidedProgress * 100f), 0, 100);
        }
        else
        {
            vocalCompletenessScore = Mathf.Clamp(Mathf.RoundToInt(
                Mathf.InverseLerp(2f, 12f, elapsed) * 100f), 0, 100);
        }
    }

    private void UpdateLowVoiceWarning(float deltaTime)
    {
        if (Time.time - recordStartedAt < 1.25f)
        {
            lowVoiceSeconds = 0f;
            return;
        }

        var warningThreshold = Mathf.Max(.0045f,
            recordingGateThreshold * .72f);
        if (liveInputLevel < warningThreshold)
            lowVoiceSeconds += Mathf.Max(0f, deltaTime);
        else
            lowVoiceSeconds = Mathf.Max(0f,
                lowVoiceSeconds - Mathf.Max(0f, deltaTime) * 2.4f);

        if (lowVoiceSeconds >= 1.15f)
            lowVoiceWarningUntil = Time.unscaledTime + .22f;
    }

    private void UpdateGuidedAlignmentFromTranscript(string transcript)
    {
        if (!transcriptionUsesLyricGuide || string.IsNullOrWhiteSpace(lyrics))
            return;
        var guide = CompactLyricText(lyrics);
        var heard = CompactLyricText(transcript);
        if (guide.Length == 0 || heard.Length == 0) return;

        var cursor = 0;
        var matched = 0;
        var lastMatched = -1;
        for (var index = 0; index < heard.Length; index++)
        {
            var found = guide.IndexOf(heard[index], cursor);
            if (found < 0) continue;
            matched++;
            lastMatched = found;
            cursor = found + 1;
        }

        var requiredMatches = Mathf.Clamp(Mathf.CeilToInt(heard.Length * .25f), 2, 5);
        if (matched < requiredMatches || lastMatched < 0) return;
        guidedConfirmedProgress = Mathf.Max(guidedConfirmedProgress,
            (lastMatched + 1f) / guide.Length);
        guidedLyricProgress = Mathf.Max(guidedLyricProgress, guidedConfirmedProgress);
    }

    private string[] BuildGuidedLyricRows()
    {
        var lines = SplitLyricEditorLines(lyrics);
        var totalCharacters = Mathf.Max(1, CompactLyricText(lyrics).Length);
        var estimatedCutoff = Mathf.Clamp(
            Mathf.RoundToInt(guidedLyricProgress * totalCharacters), 0, totalCharacters);
        var confirmedCutoff = Mathf.Clamp(
            Mathf.RoundToInt(guidedConfirmedProgress * totalCharacters), 0, estimatedCutoff);
        var meaningfulIndex = 0;
        var rows = new string[4];
        var rhymeEndings = CurrentTaskRhymeEndings();
        for (var skippedLine = 0;
             skippedLine < transcriptViewportStart &&
             skippedLine < lines.Length;
             skippedLine++)
            meaningfulIndex += CompactLyricText(lines[skippedLine]).Length;
        for (var visibleLine = 0; visibleLine < rows.Length; visibleLine++)
        {
            var lineIndex = transcriptViewportStart + visibleLine;
            if (lineIndex >= lines.Length)
            {
                rows[visibleLine] = "";
                continue;
            }
            var line = lines[lineIndex] ?? "";
            var keywordToken = MatchedKeywordToken(line, CurrentKeyword());
            var keywordStart = string.IsNullOrWhiteSpace(keywordToken)
                ? -1
                : line.IndexOf(keywordToken, StringComparison.OrdinalIgnoreCase);
            var rhymeToken = rhymeEndings.Length > 0
                ? rhymeEndings[lineIndex % rhymeEndings.Length]
                : "";
            var cleanLine = line.Trim()
                .TrimEnd('，', '。', '！', '？', '!', '?', ',', '.');
            var rhymeStart = !string.IsNullOrWhiteSpace(rhymeToken) &&
                             cleanLine.EndsWith(rhymeToken, StringComparison.Ordinal)
                ? line.LastIndexOf(rhymeToken, StringComparison.Ordinal)
                : -1;

            var builder = new StringBuilder();
            for (var characterIndex = 0;
                 characterIndex < line.Length;
                 characterIndex++)
            {
                var character = line[characterIndex];
                var meaningful = char.IsLetterOrDigit(character);
                var keywordCharacter = keywordStart >= 0 &&
                                       characterIndex >= keywordStart &&
                                       characterIndex < keywordStart + keywordToken.Length;
                var rhymeCharacter = rhymeStart >= 0 &&
                                     characterIndex >= rhymeStart &&
                                     characterIndex < rhymeStart + rhymeToken.Length;
                var color = rhymeCharacter
                    ? "#EF4A86"
                    : keywordCharacter
                        ? "#78DCEC"
                        : !isRecording && vocalClip == null
                            ? "#E8E1D8"
                            : meaningfulIndex < confirmedCutoff
                                ? "#78DCEC"
                                : meaningfulIndex < estimatedCutoff
                                    ? "#F4F0FA"
                                    : "#5E5869";
                builder.Append("<color=").Append(color).Append(">")
                    .Append(EscapeRichText(character.ToString())).Append("</color>");
                if (meaningful) meaningfulIndex++;
            }
            rows[visibleLine] = builder.ToString();
        }
        return rows;
    }

    private static List<string> SplitRecordTranscriptRows(string transcript)
    {
        var rows = new List<string>();
        if (string.IsNullOrWhiteSpace(transcript))
            return rows;

        var normalized = transcript.Replace("\r\n", "\n").Replace('\r', '\n');
        var builder = new StringBuilder();
        for (var index = 0; index < normalized.Length; index++)
        {
            var character = normalized[index];
            if (character != '\n')
                builder.Append(character);

            var punctuationBoundary =
                "，。！？!?；;\n".IndexOf(character) >= 0;
            var longBoundary = builder.Length >= 28 &&
                               (char.IsWhiteSpace(character) ||
                                "、,.".IndexOf(character) >= 0 ||
                                character >= 0x4e00 && character <= 0x9fff);
            if (!punctuationBoundary && !longBoundary)
                continue;

            var completedRow = builder.ToString().Trim();
            if (!string.IsNullOrWhiteSpace(completedRow))
                rows.Add(completedRow);
            builder.Length = 0;
        }

        if (builder.Length > 0)
        {
            var finalRow = builder.ToString().Trim();
            if (!string.IsNullOrWhiteSpace(finalRow))
                rows.Add(finalRow);
        }
        return rows;
    }

    private void HandleTranscriptViewportScroll(Rect rect)
    {
        if (transcriptViewportTotalRows <= 4 ||
            !rect.Contains(Event.current.mousePosition) ||
            Event.current.type != EventType.ScrollWheel)
            return;

        var direction = Event.current.delta.y > 0f ? 1 : -1;
        var maximumStart = Mathf.Max(0, transcriptViewportTotalRows - 4);
        transcriptViewportStart = Mathf.Clamp(
            transcriptViewportStart + direction, 0, maximumStart);
        transcriptViewportFollowsLatest =
            transcriptViewportStart >= maximumStart;
        Event.current.Use();
    }

    private string TranscriptViewportRangeLabel()
    {
        if (transcriptViewportTotalRows <= 0)
            return "0 / 0";
        var first = Mathf.Clamp(transcriptViewportStart + 1,
            1, transcriptViewportTotalRows);
        var last = Mathf.Min(
            transcriptViewportStart + 4, transcriptViewportTotalRows);
        return transcriptViewportTotalRows > 4
            ? $"LINES {first}-{last} / {transcriptViewportTotalRows} · SCROLL"
            : $"LINES {first}-{last} / {transcriptViewportTotalRows}";
    }

    private static string CompactLyricText(string value)
    {
        if (string.IsNullOrWhiteSpace(value)) return "";
        var builder = new StringBuilder(value.Length);
        foreach (var character in value)
            if (char.IsLetterOrDigit(character))
                builder.Append(char.ToLowerInvariant(character));
        return builder.ToString();
    }

    private void DrawFlowScorePanel()
    {
        var flashing = Time.unscaledTime < flowScoreFlashUntil;
        GUILayout.BeginHorizontal();
        GUI.color = flashing ? acid : Color.white;
        GUILayout.Label($"FLOW SCORE　{flowScore:000}", subtitleStyle);
        GUI.color = Color.white;
        GUILayout.FlexibleSpace();
        GUILayout.Label($"节奏 {flowRhythmHits}　词 {flowKeywordHits}　押韵 {(flowRhymeFinalized ? flowRhymeBonus.ToString() : "录后")}",
            smallStyle);
        GUILayout.EndHorizontal();
        GUILayout.Label(isArmingRecording
                ? "倒数结束后开始听关键词"
                : isRecording && string.IsNullOrWhiteSpace(liveTranscript)
                    ? "节奏即时计分 · 任务词与押韵等待模型确认"
                    : flowScoreFeedback,
            smallStyle, GUILayout.Height(22));
        GUILayout.Space(6);
    }

    private void ResetFlowScore()
    {
        flowScore = 0;
        flowKeywordHits = 0;
        flowRhymeHits = 0;
        flowRhymeBonus = 0;
        flowRhymeAccuracy = 0;
        flowRhymeDensity = 0;
        flowRhymeChainScore = 0;
        flowRhymeComplexity = 0;
        flowRhymeScheme = "—";
        flowRhymeFinalized = false;
        flowRhymeTokens.Clear();
        flowRhythmHits = 0;
        flowRhythmAttempts = 0;
        flowTimingQualityTotal = 0f;
        flowRhythmChain = 0;
        vocalRhythmStabilityScore = 0;
        vocalActivityScore = 0;
        vocalClarityScore = 0;
        vocalCompletenessScore = 0;
        flowDetectedVoiceSeconds = 0f;
        flowClarityTotal = 0f;
        flowClaritySamples = 0;
        flowScoreFeedback = "等待开麦";
        lastFlowScoredTranscript = "";
        flowScoreFlashUntil = 0f;
        flowPreviousVoiceLevel = 0f;
        flowLastOnsetAt = -10f;
        lowVoiceSeconds = 0f;
        lowVoiceWarningUntil = 0f;
        guidedLyricProgress = 0f;
        guidedConfirmedProgress = 0f;
        guidedVoiceSeconds = 0f;
        guidedLastRhythmAwardAt = 0f;
    }

    private void UpdateFlowScore(string transcript, bool finalizeRhyme = false)
    {
        transcript = (transcript ?? "").Trim();
        if (string.IsNullOrWhiteSpace(transcript) ||
            !finalizeRhyme && string.Equals(transcript, lastFlowScoredTranscript,
                StringComparison.Ordinal))
            return;

        var keyword = CurrentKeyword();
        var detectedKeywordHits = KeywordMatched(transcript, keyword) ? 1 : 0;
        flowKeywordHits = Mathf.Max(flowKeywordHits, detectedKeywordHits);
        if (finalizeRhyme)
        {
            var rhyme = AnalyzeRecordedRhymes(transcript);
            flowRhymeHits = rhyme.pairCount;
            flowRhymeBonus = rhyme.bonus;
            flowRhymeAccuracy = rhyme.accuracy;
            flowRhymeDensity = rhyme.density;
            flowRhymeChainScore = rhyme.chain;
            flowRhymeComplexity = rhyme.complexity;
            flowRhymeScheme = rhyme.scheme;
            flowRhymeFinalized = true;
            flowRhymeTokens.Clear();
            foreach (var token in rhyme.matchedTokens)
                flowRhymeTokens.Add(token);
        }
        lastFlowScoredTranscript = transcript;

        var gained = RecalculateFlowScore();
        if (gained > 0)
            flowScoreFlashUntil = Time.unscaledTime + 1.1f;
        flowScoreFeedback = gained == 0
            ? finalizeRhyme
                ? flowRhymeBonus > 0
                    ? $"押韵分析完成 · {flowRhymeScheme} 韵式 · +{flowRhymeBonus}"
                    : "押韵分析完成 · 没有形成稳定韵脚，不扣分"
                : "识别文字已更新 · 关键词只提供小额任务加成"
            : flowKeywordHits > 0 && flowRhymeBonus > 0
                ? $"+{gained}　任务词 +5，录完押韵 +{flowRhymeBonus}"
                : flowKeywordHits > 0
                    ? $"+{gained}　听到任务词「{keyword}」· 小额加成"
                    : flowRhymeBonus > 0
                        ? $"+{gained}　{flowRhymeScheme} 韵式 · 押韵 +{flowRhymeBonus}"
                        : "没有命中也不扣分，乱唱同样可以发行";
    }

    private int RecalculateFlowScore()
    {
        var previousScore = flowScore;
        var keywordBonus = flowKeywordHits > 0 ? 5f : 0f;
        flowScore = Mathf.Clamp(Mathf.RoundToInt(
            vocalRhythmStabilityScore * .35f +
            vocalActivityScore * .25f +
            vocalClarityScore * .20f +
            vocalCompletenessScore * .15f +
            keywordBonus + flowRhymeBonus), 0, 100);
        return Mathf.Max(0, flowScore - previousScore);
    }

    private bool KeywordMatched(string transcript, string keyword)
    {
        if (string.IsNullOrWhiteSpace(transcript) || string.IsNullOrWhiteSpace(keyword))
            return false;
        if (transcript.IndexOf(keyword, StringComparison.OrdinalIgnoreCase) >= 0)
            return true;
        if (UsesEnglishContent())
            return false;

        // 中文语音识别偶尔会漏掉短虚词。长任务词允许命中开头或结尾
        // 的两个核心字，让玩家确实提到主题时不会因为一个字识别错而丢分。
        if (keyword.Length >= 3)
        {
            var prefix = keyword.Substring(0, 2);
            var suffix = keyword.Substring(keyword.Length - 2, 2);
            return transcript.IndexOf(prefix, StringComparison.OrdinalIgnoreCase) >= 0 ||
                   transcript.IndexOf(suffix, StringComparison.OrdinalIgnoreCase) >= 0;
        }
        return false;
    }

    private string MatchedKeywordToken(string transcript, string keyword)
    {
        if (string.IsNullOrWhiteSpace(transcript) || string.IsNullOrWhiteSpace(keyword))
            return "";
        if (transcript.IndexOf(keyword, StringComparison.OrdinalIgnoreCase) >= 0)
            return keyword;
        if (UsesEnglishContent())
            return "";
        if (keyword.Length < 3) return "";
        var prefix = keyword.Substring(0, 2);
        if (transcript.IndexOf(prefix, StringComparison.OrdinalIgnoreCase) >= 0)
            return prefix;
        var suffix = keyword.Substring(keyword.Length - 2, 2);
        return transcript.IndexOf(suffix, StringComparison.OrdinalIgnoreCase) >= 0 ? suffix : "";
    }

    private static HashSet<int> FindLikelyRhymeEndings(string text)
    {
        var endings = new List<KeyValuePair<int, string>>();
        for (var index = 0; index <= text.Length; index++)
        {
            var boundary = index == text.Length ||
                           "，。！？!?；;,.、\n\r".IndexOf(text[index]) >= 0;
            if (!boundary) continue;
            var ending = index - 1;
            while (ending >= 0 && char.IsWhiteSpace(text[ending])) ending--;
            if (ending < 0) continue;
            endings.Add(new KeyValuePair<int, string>(ending, RhymeFamily(text[ending])));
        }

        var familyCounts = new Dictionary<string, int>();
        foreach (var ending in endings)
            familyCounts[ending.Value] = familyCounts.TryGetValue(ending.Value, out var count) ? count + 1 : 1;

        var result = new HashSet<int>();
        foreach (var ending in endings)
            if (familyCounts[ending.Value] >= 2)
                result.Add(ending.Key);
        return result;
    }

    private static string RhymeFamily(char character)
    {
        const string ao = "到好早老高笑掉要靠抱跑道帽少票调聊销";
        const string ang = "上想忙光场强浪样方伤当唱响张烫";
        const string ai = "来开爱在败外带海白坏台牌待徊";
        const string ou = "头口走后手楼够酒愁收";
        const string an = "难看完钱前天边脸烟年见";
        const string eng = "成生声等冷梦风疼能";
        const string ing = "命听醒情赢名星心静明";
        const string i = "你里起自己地意记离";
        const string u = "路住输苦酷书不目";
        if (ao.IndexOf(character) >= 0) return "ao";
        if (ang.IndexOf(character) >= 0) return "ang";
        if (ai.IndexOf(character) >= 0) return "ai";
        if (ou.IndexOf(character) >= 0) return "ou";
        if (an.IndexOf(character) >= 0) return "an";
        if (eng.IndexOf(character) >= 0) return "eng";
        if (ing.IndexOf(character) >= 0) return "ing";
        if (i.IndexOf(character) >= 0) return "i";
        if (u.IndexOf(character) >= 0) return "u";
        return char.ToLowerInvariant(character).ToString();
    }

    private RhymeAnalysis AnalyzeRecordedRhymes(string transcript)
    {
        var analysis = new RhymeAnalysis();
        var segments = SplitRhymeLines(transcript);
        var lines = new List<RhymeLine>();
        foreach (var segment in segments)
        {
            var line = BuildRhymeLine(segment);
            if (line.exactUnits.Count > 0)
                lines.Add(line);
        }
        if (lines.Count < 2)
            return analysis;

        var schemeFamilies = new Dictionary<string, char>();
        var scheme = new StringBuilder();
        var nextScheme = 'A';
        foreach (var line in lines)
        {
            var family = line.familyUnits[0];
            var familySeparator = family.IndexOf(':');
            if (familySeparator > 0)
                family = family.Substring(0, familySeparator);
            if (!schemeFamilies.TryGetValue(family, out var marker))
            {
                marker = nextScheme;
                schemeFamilies[family] = marker;
                if (nextScheme < 'Z') nextScheme++;
            }
            scheme.Append(marker);
        }
        analysis.scheme = scheme.ToString();

        var similarityTotal = 0f;
        var matchedLines = 0;
        var longestUnits = 0;
        var currentChain = 0;
        var longestChain = 0;
        for (var index = 1; index < lines.Count; index++)
        {
            var bestSimilarity = 0f;
            var bestUnits = 0;
            var bestPrevious = -1;
            var earliest = Mathf.Max(0, index - 3);
            for (var previous = index - 1; previous >= earliest; previous--)
            {
                var similarity = CompareRhymeLines(lines[index],
                    lines[previous], out var matchingUnits);
                if (similarity <= bestSimilarity) continue;
                bestSimilarity = similarity;
                bestUnits = matchingUnits;
                bestPrevious = previous;
            }

            if (bestSimilarity >= .45f)
            {
                matchedLines++;
                analysis.pairCount++;
                similarityTotal += bestSimilarity;
                longestUnits = Mathf.Max(longestUnits, bestUnits);
                if (!string.IsNullOrWhiteSpace(lines[index].highlightToken))
                    analysis.matchedTokens.Add(lines[index].highlightToken);
                if (bestPrevious >= 0 &&
                    !string.IsNullOrWhiteSpace(lines[bestPrevious].highlightToken))
                    analysis.matchedTokens.Add(lines[bestPrevious].highlightToken);
            }

            var adjacentSimilarity = CompareRhymeLines(lines[index],
                lines[index - 1], out _);
            currentChain = adjacentSimilarity >= .55f ? currentChain + 1 : 0;
            longestChain = Mathf.Max(longestChain, currentChain);
        }

        if (analysis.pairCount == 0)
            return analysis;

        analysis.accuracy = Mathf.RoundToInt(
            similarityTotal / analysis.pairCount * 100f);
        analysis.density = Mathf.RoundToInt(
            matchedLines / (float)(lines.Count - 1) * 100f);
        analysis.chain = Mathf.RoundToInt(
            longestChain / (float)Mathf.Max(1, lines.Count - 1) * 100f);
        analysis.complexity = longestUnits >= 3 ? 100 :
            longestUnits == 2 ? 75 : 35;
        // Each accepted rhyme link is worth a clear +5. Similarity, density,
        // multi-syllable matching and repeat-word penalties decide whether a
        // link is accepted; no fractional reward is hidden from the player.
        analysis.bonus = analysis.pairCount * 5;
        return analysis;
    }

    private List<string> SplitRhymeLines(string transcript)
    {
        var lines = new List<string>();
        if (string.IsNullOrWhiteSpace(transcript)) return lines;
        var pieces = transcript.Split(
            new[] { '，', '。', '！', '？', '!', '?', '；', ';', ',', '\n', '\r' },
            StringSplitOptions.RemoveEmptyEntries);
        foreach (var piece in pieces)
        {
            var clean = piece.Trim();
            if (clean.Length >= 2) lines.Add(clean);
        }
        if (lines.Count >= 2) return lines;

        // Some ASR results contain no punctuation. Estimate bar-sized lyric
        // lines from recording length instead of treating the whole take as
        // one sentence and losing every rhyme.
        lines.Clear();
        var secondsPerBar = 60f / Mathf.Max(1f, beatBpms[beatIndex]) * 4f;
        var estimatedLines = vocalClip == null ? 4 : Mathf.Clamp(
            Mathf.RoundToInt(vocalClip.length / secondsPerBar), 2, 12);
        var hasCjk = ContainsCjk(transcript);
        if (hasCjk)
        {
            var compact = Regex.Replace(transcript, @"\s+", "");
            var size = Mathf.Clamp(Mathf.CeilToInt(
                compact.Length / (float)estimatedLines), 5, 16);
            for (var offset = 0; offset < compact.Length; offset += size)
                lines.Add(compact.Substring(offset,
                    Mathf.Min(size, compact.Length - offset)));
        }
        else
        {
            var words = Regex.Matches(transcript.ToLowerInvariant(),
                @"[a-z][a-z']*");
            var size = Mathf.Clamp(Mathf.CeilToInt(
                words.Count / (float)estimatedLines), 3, 10);
            for (var offset = 0; offset < words.Count; offset += size)
            {
                var builder = new StringBuilder();
                for (var index = offset;
                     index < Mathf.Min(words.Count, offset + size); index++)
                {
                    if (builder.Length > 0) builder.Append(' ');
                    builder.Append(words[index].Value);
                }
                if (builder.Length > 0) lines.Add(builder.ToString());
            }
        }
        return lines;
    }

    private RhymeLine BuildRhymeLine(string segment)
    {
        var line = new RhymeLine();
        if (string.IsNullOrWhiteSpace(segment)) return line;
        EnsureRhymeDataLoaded(ContainsCjk(segment));

        var endingIndex = segment.Length - 1;
        while (endingIndex >= 0 && !char.IsLetterOrDigit(segment[endingIndex]))
            endingIndex--;
        const string particles = "的了啊呀吧吗呢嘛呐哦噢哟啦着过么哈诶欸喽";
        while (endingIndex >= 0 && particles.IndexOf(segment[endingIndex]) >= 0)
            endingIndex--;
        if (endingIndex < 0) return line;

        if (segment[endingIndex] >= 0x3400 && segment[endingIndex] <= 0x9fff)
        {
            line.lastToken = segment[endingIndex].ToString();
            var display = new StringBuilder();
            for (var index = endingIndex;
                 index >= 0 && line.exactUnits.Count < 3; index--)
            {
                var character = segment[index];
                if (character < 0x3400 || character > 0x9fff) continue;
                display.Insert(0, character);
                var exact = mandarinRhymeReadings != null &&
                            mandarinRhymeReadings.TryGetValue(character, out var reading)
                    ? reading : "char:" + character;
                line.exactUnits.Add(exact);
                line.familyUnits.Add(ChineseRhymeFamily(exact));
            }
            line.ending = display.ToString();
            line.highlightToken = line.ending.Length > 2
                ? line.ending.Substring(line.ending.Length - 2)
                : line.ending;
            return line;
        }

        var matches = Regex.Matches(segment.ToLowerInvariant(), @"[a-z][a-z']*");
        var endingWords = new List<string>();
        if (matches.Count > 0)
            line.lastToken = matches[matches.Count - 1].Value;
        for (var index = matches.Count - 1;
             index >= 0 && line.exactUnits.Count < 3; index--)
        {
            var word = matches[index].Value;
            if (!englishRhymeReadings.TryGetValue(word, out var pronunciation))
                pronunciation = EnglishSpellingRhyme(word);
            if (string.IsNullOrWhiteSpace(pronunciation)) continue;
            endingWords.Insert(0, word);
            line.exactUnits.Add(pronunciation);
            line.familyUnits.Add(EnglishRhymeFamily(pronunciation));
        }
        line.ending = string.Join(" ", endingWords);
        line.highlightToken = line.lastToken;
        return line;
    }

    private static float CompareRhymeLines(RhymeLine left, RhymeLine right,
        out int matchingUnits)
    {
        matchingUnits = 0;
        var count = Mathf.Min(left.exactUnits.Count, right.exactUnits.Count);
        if (count == 0) return 0f;
        var first = UnitRhymeSimilarity(left.exactUnits[0], left.familyUnits[0],
            right.exactUnits[0], right.familyUnits[0]);
        if (first < .40f) return first;
        matchingUnits = Mathf.Max(1, RhymeSyllableCount(left.exactUnits[0]));
        var total = first;
        var comparedUnits = 1;
        for (var index = 1; index < count; index++)
        {
            var similarity = UnitRhymeSimilarity(left.exactUnits[index],
                left.familyUnits[index], right.exactUnits[index],
                right.familyUnits[index]);
            if (similarity < .55f) break;
            matchingUnits += Mathf.Max(1,
                RhymeSyllableCount(left.exactUnits[index]));
            comparedUnits++;
            total += similarity;
        }
        var score = total / comparedUnits + Mathf.Min(.16f,
            (matchingUnits - 1) * .08f);
        if (string.Equals(left.lastToken, right.lastToken,
                StringComparison.OrdinalIgnoreCase))
            score *= .30f;
        return Mathf.Clamp01(score);
    }

    private static int RhymeSyllableCount(string exact)
    {
        if (string.IsNullOrWhiteSpace(exact) || exact.StartsWith("SPELL:"))
            return 1;
        if (exact.IndexOf(' ') < 0) return 1;
        var count = 0;
        foreach (var phone in exact.Split(' '))
            if (EnglishVowelFamily(phone) != phone)
                count++;
        return Mathf.Max(1, count);
    }

    private static float UnitRhymeSimilarity(string leftExact,
        string leftFamily, string rightExact, string rightFamily)
    {
        if (leftExact == rightExact) return 1f;
        if (leftFamily.StartsWith("char:") || rightFamily.StartsWith("char:"))
            return 0f;
        if (leftFamily == rightFamily) return .68f;
        var leftVowel = leftFamily.Split(':')[0];
        var rightVowel = rightFamily.Split(':')[0];
        return leftVowel == rightVowel ? .48f : 0f;
    }

    private static string ChineseRhymeFamily(string final)
    {
        if (final.StartsWith("char:")) return final;
        switch (final)
        {
            case "a": case "ia": case "ua": return "A";
            case "o": case "e": case "uo": return "O";
            case "ie": case "ve": return "IE";
            case "i": case "v": case "er": return "I";
            case "u": return "U";
            case "ai": case "uai": return "AI";
            case "ei": case "uei": return "EI";
            case "ao": case "iao": return "AO";
            case "ou": case "iou": return "OU";
            case "an": case "ian": case "uan": case "van": return "AN";
            case "en": case "in": case "uen": case "vn": return "EN";
            case "ang": case "iang": case "uang": return "ANG";
            case "eng": case "ing": case "ueng": case "ong": case "iong":
                return "ENG";
            default: return final.ToUpperInvariant();
        }
    }

    private static string EnglishRhymeFamily(string pronunciation)
    {
        var phones = pronunciation.Split(new[] { ' ' },
            StringSplitOptions.RemoveEmptyEntries);
        if (phones.Length == 0) return pronunciation;
        var vowel = EnglishVowelFamily(phones[0]);
        var last = phones[phones.Length - 1];
        var coda = EnglishVowelFamily(last) != last ? "_" :
            EnglishCodaFamily(last);
        return vowel + ":" + coda;
    }

    private static string EnglishVowelFamily(string phone)
    {
        switch (phone)
        {
            case "IY": case "IH": return "I";
            case "EH": case "AE": return "E";
            case "AH": case "AA": return "A";
            case "AO": case "OW": return "O";
            case "UH": case "UW": return "U";
            case "ER": return "ER";
            case "AY": return "AI";
            case "EY": return "EI";
            case "AW": return "AU";
            case "OY": return "OI";
            default: return phone;
        }
    }

    private static string EnglishCodaFamily(string phone)
    {
        switch (phone)
        {
            case "P": case "B": return "P";
            case "T": case "D": return "T";
            case "K": case "G": return "K";
            case "F": case "V": return "F";
            case "S": case "Z": return "S";
            case "SH": case "ZH": case "CH": case "JH": return "SH";
            default: return phone;
        }
    }

    private static string EnglishSpellingRhyme(string word)
    {
        if (string.IsNullOrWhiteSpace(word)) return "";
        var match = Regex.Match(word, @"[aeiouy][a-z]*$");
        return match.Success ? "SPELL:" + match.Value : "";
    }

    private void EnsureRhymeDataLoaded(bool mandarin)
    {
        if (mandarin && mandarinRhymeReadings == null)
        {
            mandarinRhymeReadings = new Dictionary<char, string>();
            var asset = Resources.Load<TextAsset>("RhymeData/MandarinRhymeMap");
            if (asset != null)
            {
                foreach (var line in asset.text.Split('\n'))
                {
                    if (line.Length < 3 || line[1] != '\t') continue;
                    mandarinRhymeReadings[line[0]] = line.Substring(2).Trim();
                }
            }
        }
        if (!mandarin && englishRhymeReadings == null)
        {
            englishRhymeReadings = new Dictionary<string, string>(
                StringComparer.OrdinalIgnoreCase);
            var asset = Resources.Load<TextAsset>("RhymeData/EnglishRhymeMap");
            if (asset != null)
            {
                foreach (var line in asset.text.Split('\n'))
                {
                    var separator = line.IndexOf('\t');
                    if (separator <= 0) continue;
                    englishRhymeReadings[line.Substring(0, separator)] =
                        line.Substring(separator + 1).Trim();
                }
            }
        }
    }

    private static bool ContainsCjk(string value)
    {
        if (string.IsNullOrEmpty(value)) return false;
        foreach (var character in value)
            if (character >= 0x3400 && character <= 0x9fff)
                return true;
        return false;
    }

    private static string EscapeRichText(string value)
    {
        return (value ?? "").Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;");
    }

    private void StartMix()
    {
        if (isRecording) StopRecording();
        StopMicrophoneInput();
        stage = Stage.Mix;
        isMixing = true;
        mixProgress = 0f;
        if (!isTranscribing && string.IsNullOrWhiteSpace(transcribedLyrics))
        {
            transcriptionStatus = "正在准备本地语音识别……";
            var currentTranscriptionGeneration = ++transcriptionGeneration;
            StartCoroutine(TranscribeVocalRoutine(currentTranscriptionGeneration));
        }
        status = "本地处理：对齐句子、压缩、EQ、制造一点奇迹";
        StartCoroutine(MixRoutine());
    }

    private IEnumerator MixRoutine()
    {
        beatSource.Stop();
        vocalSource.Stop();
        beatSource.volume = 0.42f;
        vocalSource.clip = ActiveVocalClip();
        vocalSource.volume = 0.92f;
        vocalSource.pitch = 1f;
        beatSource.time = 0f;
        vocalSource.time = vocalTimingOffset < 0f ? -vocalTimingOffset : 0f;
        var dspStart = AudioSettings.dspTime + .12d;
        beatSource.PlayScheduled(dspStart);
        vocalSource.PlayScheduled(dspStart + Mathf.Max(0f, vocalTimingOffset));
        while (isMixing && mixProgress < 1f)
        {
            // Give the engineer animation and each hardware stage enough time
            // to read as a deliberate process instead of a loading-screen flash.
            mixProgress = Mathf.Min(1f, mixProgress + Time.deltaTime / 8f);
            yield return null;
        }
        if (!isMixing) yield break;
        isMixing = false;
        status = "后期完成：人声已扶正，尊严已尽量保留";
    }

    private IEnumerator TranscribeVocalRoutine(int generation)
    {
        isTranscribing = true;
        var takeKind = AnalyzeVocalTake(out _, out _);
        if (takeKind == VocalTakeKind.Missing || takeKind == VocalTakeKind.Silent ||
            takeKind == VocalTakeKind.Simulated || takeKind == VocalTakeKind.Quiet)
        {
            transcriptionStatus = takeKind == VocalTakeKind.Quiet
                ? "安静模式 · 已使用歌词本内容"
                : takeKind == VocalTakeKind.Silent
                    ? "本地识别：没有检测到足够清晰的人声"
                    : "本地识别：本次没有真实可转写的人声";
            flowScoreFeedback = takeKind == VocalTakeKind.Quiet
                ? "关键词与押韵按歌词本计算 · 人声表现不计分"
                : takeKind == VocalTakeKind.Silent
                    ? "没有听到清晰人声，靠近麦克风重录会更容易得分"
                    : "本次 Take 不计分，但仍然可以发行";
            isTranscribing = false;
            yield break;
        }

        var workDirectory = Path.Combine(Application.temporaryCachePath, "undergo-transcription");
        Directory.CreateDirectory(workDirectory);
        var token = DateTime.UtcNow.Ticks.ToString();
        var wavPath = Path.Combine(workDirectory, $"take-{token}.wav");
        var outputPrefix = Path.Combine(workDirectory, $"take-{token}-transcript");
        try
        {
            WriteClipAsWav(vocalClip, wavPath);
        }
        catch (Exception exception)
        {
            transcriptionStatus = $"人声导出失败：{exception.Message}";
            flowScoreFeedback = RecognitionFallbackFeedback("人声分析失败");
            isTranscribing = false;
            yield break;
        }

        var highAccuracySucceeded = false;
        var highAccuracyTranscript = "";
        yield return StartCoroutine(TranscribeWithPersistentQwenRoutine(
            wavPath,
            generation,
            false,
            (succeeded, transcript) =>
            {
                highAccuracySucceeded = succeeded;
                highAccuracyTranscript = transcript;
            }));
        if (!highAccuracySucceeded && generation == transcriptionGeneration)
        {
            yield return StartCoroutine(TranscribeWithQwenRoutine(
                wavPath,
                outputPrefix + "-qwen.json",
                generation,
                (succeeded, transcript) =>
                {
                    highAccuracySucceeded = succeeded;
                    highAccuracyTranscript = transcript;
                }));
        }
        if (generation != transcriptionGeneration)
        {
            isTranscribing = false;
            yield break;
        }
        if (highAccuracySucceeded && IsUsefulTranscript(highAccuracyTranscript))
            transcribedLyrics = CleanTranscript(highAccuracyTranscript);

        var whisperExecutable = ResolveWhisperCliPath();
        var whisperModel = ResolveFinalWhisperModel();
        var canUseCompatibilityRecognition =
            !string.IsNullOrWhiteSpace(whisperExecutable) && File.Exists(whisperModel);
        if (string.IsNullOrWhiteSpace(transcribedLyrics) && !canUseCompatibilityRecognition)
        {
            if (!string.IsNullOrWhiteSpace(liveTranscript))
                transcribedLyrics = liveTranscript;
            transcriptionStatus = string.IsNullOrWhiteSpace(transcribedLyrics)
                ? "本地识别未能启动 · 本次不扣分"
                : $"本地转写完成 · {transcribedLyrics.Length} 字 · 录音未上传";
            if (!string.IsNullOrWhiteSpace(transcribedLyrics))
            {
                UpdateGuidedAlignmentFromTranscript(transcribedLyrics);
                UpdateFlowScore(transcribedLyrics, true);
            }
            else
                flowScoreFeedback = RecognitionFallbackFeedback("未找到可用的本地识别组件");
            isTranscribing = false;
            yield break;
        }

        if (!string.IsNullOrWhiteSpace(transcribedLyrics))
        {
            transcriptionStatus = $"高精度本地转写完成 · {transcribedLyrics.Length} 字 · 录音未上传";
            UpdateGuidedAlignmentFromTranscript(transcribedLyrics);
            UpdateFlowScore(transcribedLyrics, true);
            isTranscribing = false;
            yield break;
        }

        var usingTurbo = whisperModel.IndexOf("large-v3-turbo", StringComparison.OrdinalIgnoreCase) >= 0;
        transcriptionStatus = usingTurbo
            ? "正在使用兼容模式分析完整 Take……"
            : "正在使用轻量兼容模式分析完整 Take……";
        System.Diagnostics.Process process = null;
        try
        {
            var startInfo = new System.Diagnostics.ProcessStartInfo
            {
                FileName = whisperExecutable,
                Arguments = $"-ng -m {QuoteProcessArgument(whisperModel)} -f {QuoteProcessArgument(wavPath)} " +
                            $"-l {WhisperLanguageCode()} -t 8 -bo 5 -bs 5 -sns -nth 0.45 --prompt " +
                            $"{QuoteProcessArgument(BuildWhisperPrompt())} " +
                            $"-otxt -of {QuoteProcessArgument(outputPrefix)} -np -nt",
                UseShellExecute = false,
                CreateNoWindow = true
            };
            process = System.Diagnostics.Process.Start(startInfo);
            finalWhisperProcess = process;
        }
        catch (Exception exception)
        {
            transcriptionStatus = $"本地识别启动失败：{exception.Message}";
            flowScoreFeedback = RecognitionFallbackFeedback("识别没有启动");
            isTranscribing = false;
            yield break;
        }

        var startedAt = Time.realtimeSinceStartup;
        while (ProcessIsRunning(process) &&
               Time.realtimeSinceStartup - startedAt < 150f &&
               generation == transcriptionGeneration)
            yield return null;

        if (generation != transcriptionGeneration)
        {
            TerminateProcessInBackground(process);
            if (finalWhisperProcess == process) finalWhisperProcess = null;
            yield break;
        }

        if (process == null || ProcessIsRunning(process))
        {
            TerminateProcessInBackground(process);
            transcriptionStatus = "本地识别超时，评论不会擅自引用歌词";
            flowScoreFeedback = RecognitionFallbackFeedback("识别超时");
            isTranscribing = false;
            finalWhisperProcess = null;
            yield break;
        }

        var transcriptPath = outputPrefix + ".txt";
        if (process.ExitCode == 0 && File.Exists(transcriptPath))
        {
            var finalResult = CleanTranscript(File.ReadAllText(transcriptPath));
            if (IsUsefulTranscript(finalResult))
                transcribedLyrics = finalResult;
        }
        if (string.IsNullOrWhiteSpace(transcribedLyrics) && !string.IsNullOrWhiteSpace(liveTranscript))
            transcribedLyrics = liveTranscript;

        transcriptionStatus = string.IsNullOrWhiteSpace(transcribedLyrics)
            ? "本地识别没有听清实际唱词，评论不会套用任务歌词"
            : $"本地转写完成 · {transcribedLyrics.Length} 字 · 录音未上传";
        if (!string.IsNullOrWhiteSpace(transcribedLyrics))
        {
            UpdateGuidedAlignmentFromTranscript(transcribedLyrics);
            UpdateFlowScore(transcribedLyrics, true);
        }
        else
            flowScoreFeedback = RecognitionFallbackFeedback("没有听清实际唱词");
        isTranscribing = false;
        process.Dispose();
        if (finalWhisperProcess == process) finalWhisperProcess = null;
    }

    private IEnumerator TranscribeWithQwenRoutine(
        string wavPath,
        string outputPath,
        int generation,
        Action<bool, string> completed)
    {
        var pythonExecutable = ResolveQwenPythonExecutable();
        var scriptPath = ResolveQwenExperimentScript();
        if (string.IsNullOrWhiteSpace(pythonExecutable) || !File.Exists(scriptPath))
        {
            completed(false, "");
            yield break;
        }

        try
        {
            if (File.Exists(outputPath))
                File.Delete(outputPath);
        }
        catch { }

        transcriptionStatus = "高精度本地识别正在分析完整 Take……";
        System.Diagnostics.Process process = null;
        try
        {
            var model = ResolveBundledQwenModel();
            var startInfo = new System.Diagnostics.ProcessStartInfo
            {
                FileName = pythonExecutable,
                Arguments = $"-u {QuoteProcessArgument(scriptPath)} " +
                            $"{QuoteProcessArgument(wavPath)} --language {QwenLanguageName()} " +
                            $"--output {QuoteProcessArgument(outputPath)} --max-new-tokens 1024" +
                            (string.IsNullOrWhiteSpace(model)
                                ? "" : $" --model {QuoteProcessArgument(model)}"),
                UseShellExecute = false,
                CreateNoWindow = true
            };
            ConfigureQwenProcessEnvironment(startInfo);
            process = System.Diagnostics.Process.Start(startInfo);
            finalWhisperProcess = process;
        }
        catch
        {
            completed(false, "");
            yield break;
        }

        var startedAt = Time.realtimeSinceStartup;
        while (ProcessIsRunning(process) &&
               Time.realtimeSinceStartup - startedAt < 90f &&
               generation == transcriptionGeneration)
            yield return null;

        if (generation != transcriptionGeneration)
        {
            TerminateProcessInBackground(process);
            if (finalWhisperProcess == process) finalWhisperProcess = null;
            completed(false, "");
            yield break;
        }

        if (process == null || ProcessIsRunning(process))
        {
            TerminateProcessInBackground(process);
            if (finalWhisperProcess == process) finalWhisperProcess = null;
            completed(false, "");
            yield break;
        }

        var transcript = "";
        if (process.ExitCode == 0 && File.Exists(outputPath))
        {
            try
            {
                var payload = JsonUtility.FromJson<LocalTranscriptPayload>(
                    File.ReadAllText(outputPath));
                transcript = payload?.text ?? "";
            }
            catch { }
        }
        process.Dispose();
        if (finalWhisperProcess == process) finalWhisperProcess = null;
        completed(IsUsefulTranscript(transcript), transcript);
    }

    private string RecognitionFallbackFeedback(string reason)
    {
        return flowScore > 0
            ? $"{reason} · 已保留即时节奏分 {flowScore}"
            : $"{reason} · 本次不扣分，仍然可以发行";
    }

    private void CancelFinalTranscription()
    {
        transcriptionGeneration++;
        var process = finalWhisperProcess;
        finalWhisperProcess = null;
        TerminateProcessInBackground(process);
        isTranscribing = false;
    }

    private static void TerminateProcessInBackground(System.Diagnostics.Process process)
    {
        if (process == null)
            return;

        // Killing a Python/Whisper process can synchronously wait on macOS.
        // Never perform it from an IMGUI click or a rendered game frame.
        System.Threading.ThreadPool.QueueUserWorkItem(_ =>
        {
            try
            {
                if (!process.HasExited)
                    process.Kill();
            }
            catch
            {
                // The process may already have ended or been disposed by another
                // cancellation request.
            }
            finally
            {
                try { process.Dispose(); }
                catch { }
            }
        });
    }

    private static bool ProcessIsRunning(System.Diagnostics.Process process)
    {
        if (process == null)
            return false;
        try { return !process.HasExited; }
        catch { return false; }
    }

    private static void WriteClipAsWav(AudioClip clip, string path)
    {
        if (clip == null) throw new InvalidOperationException("没有人声 Take");
        var samples = new float[clip.samples * clip.channels];
        if (!clip.GetData(samples, 0)) throw new InvalidOperationException("无法读取人声采样");

        using (var writer = new BinaryWriter(File.Open(path, FileMode.Create)))
        {
            var dataSize = samples.Length * 2;
            writer.Write(Encoding.ASCII.GetBytes("RIFF"));
            writer.Write(36 + dataSize);
            writer.Write(Encoding.ASCII.GetBytes("WAVE"));
            writer.Write(Encoding.ASCII.GetBytes("fmt "));
            writer.Write(16);
            writer.Write((short)1);
            writer.Write((short)clip.channels);
            writer.Write(clip.frequency);
            writer.Write(clip.frequency * clip.channels * 2);
            writer.Write((short)(clip.channels * 2));
            writer.Write((short)16);
            writer.Write(Encoding.ASCII.GetBytes("data"));
            writer.Write(dataSize);
            for (var i = 0; i < samples.Length; i++)
                writer.Write((short)Mathf.Clamp(Mathf.RoundToInt(samples[i] * 32767f), short.MinValue, short.MaxValue));
        }
    }

    private static string QuoteProcessArgument(string value)
    {
        return "\"" + value.Replace("\\", "\\\\").Replace("\"", "\\\"") + "\"";
    }

    private static string CleanTranscript(string raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return "";
        var cleaned = raw.Replace("\r", " ").Replace("\n", " ").Trim();
        while (cleaned.Contains("  ")) cleaned = cleaned.Replace("  ", " ");
        return cleaned;
    }

    private static bool IsUsefulTranscript(string transcript)
    {
        if (string.IsNullOrWhiteSpace(transcript)) return false;
        var lower = transcript.ToLowerInvariant();
        if (lower.Contains("(cough") || lower.Contains("[cough") ||
            lower.Contains("(music") || lower.Contains("[music") ||
            lower.Contains("字幕") || lower.Contains("subtitles"))
            return false;

        var meaningful = 0;
        var cjk = 0;
        foreach (var character in transcript)
        {
            if (!char.IsLetterOrDigit(character)) continue;
            meaningful++;
            if (character >= 0x4e00 && character <= 0x9fff) cjk++;
        }
        if (cjk >= 1) return true;
        if (meaningful < 4) return false;

        // 过滤短音名序列，例如自动语言检测错误产生的 “E, E, D, D”。
        var tokens = transcript.Split(new[] { ' ', ',', '，', '.', '。', '、' },
            StringSplitOptions.RemoveEmptyEntries);
        var singleLetterTokens = 0;
        foreach (var token in tokens)
            if (token.Trim().Length == 1 && char.IsLetter(token.Trim()[0]))
                singleLetterTokens++;
        return singleLetterTokens < Mathf.Max(2, tokens.Length - 1);
    }

    private void PlayTakeTogether()
    {
        if (vocalClip == null) return;
        beatSource.Stop();
        vocalSource.Stop();
        beatSource.volume = .55f;
        vocalSource.volume = 1f;
        beatSource.time = 0f;
        vocalSource.clip = ActiveVocalClip();
        vocalSource.time = vocalTimingOffset < 0f ? -vocalTimingOffset : 0f;
        var dspStart = AudioSettings.dspTime + .1d;
        beatSource.PlayScheduled(dspStart);
        vocalSource.PlayScheduled(dspStart + Mathf.Max(0f, vocalTimingOffset));
        status = $"对齐试听 · 人声偏移 {vocalTimingOffset * 1000f:+0;-0;0}ms";
    }

    private void PlayVocalSolo()
    {
        if (vocalClip == null) return;
        beatSource.Stop();
        vocalSource.Stop();
        vocalSource.clip = ActiveVocalClip();
        vocalSource.volume = 1f;
        vocalSource.time = 0f;
        vocalSource.Play();
        status = $"正在单独试听人声 Take · {vocalClip.length:0.0} 秒";
    }

    private void StopTakePreview()
    {
        beatSource.Stop();
        vocalSource.Stop();
        status = "试听已停止 · 可以重录或使用这个 Take";
    }

    private IEnumerator WarmupLocalAi()
    {
        yield return new WaitForSecondsRealtime(1.2f);
        if (!localAiEnabled) yield break;
        var requestData = new OllamaRequest
        {
            prompt = "/no_think 只回复OK",
            options = new OllamaOptions { temperature = .1f, num_predict = 3 }
        };
        using (var request = CreateOllamaRequest(requestData, 30))
            yield return request.SendWebRequest();
    }

    private void BeginReleaseComments()
    {
        releaseGeneration++;
        liveComments.Clear();
        liveCommentAuthors.Clear();
        liveCommentPersonas.Clear();
        releaseCommentFirstVisible = 0;
        var takeKind = AnalyzeVocalTake(out _, out _);
        releaseCommentTarget = TargetReleaseCommentCount();
        if (releaseMemeViral)
        {
            var firstMemeComment = UnityEngine.Random.Range(0, MemeSpreadComments.Length);
            var secondMemeComment = (firstMemeComment +
                                     UnityEngine.Random.Range(1, MemeSpreadComments.Length)) %
                                    MemeSpreadComments.Length;
            AddReleaseComment("@nightbus.mp3", CommentPersona.Fan,
                UsesEnglishContent()
                    ? MemeSpreadComments[firstMemeComment]
                    : MemeSpreadCommentsChinese[firstMemeComment]);
            AddReleaseComment("@skipbutton", CommentPersona.Hater,
                UsesEnglishContent()
                    ? MemeSpreadComments[secondMemeComment]
                    : MemeSpreadCommentsChinese[secondMemeComment]);
        }
        if (producerCollabReleased)
        {
            AddReleaseComment("@808archive", CommentPersona.RapHead,
                UsesEnglishContent()
                    ? producerCollabSucceeded
                        ? "You stayed on my beat and left fingerprints. Sending the split before I change my mind."
                        : "I sent you a beat, not an opponent. Why did you spend the whole track fighting it?"
                    : producerCollabSucceeded
                        ? "你没被我的 Beat 甩下去，还在上面留了指纹。趁我没反悔，合作费已转。"
                        : "我发给你的是 Beat，不是对手。你为什么整首都在跟它打架？");
        }
        AddEvidenceCoverageComments(takeKind);
        releaseAiCommentSlots = localAiEnabled
            ? RandomAiCommentSlotCount(Mathf.Max(0,
                releaseCommentTarget - liveComments.Count))
            : 0;
        var offlineComments = Mathf.Max(0,
            releaseCommentTarget - releaseAiCommentSlots - liveComments.Count);
        for (var index = 0; index < offlineComments; index++)
            AddOfflinePersonaComment(takeKind, index);
        commentsScroll = Vector2.zero;

        if (!localAiEnabled || releaseAiCommentSlots == 0 && !releaseBossReviewUsesAi)
        {
            aiGenerating = false;
            aiCommentStatus = localAiEnabled
                ? $"评论区已加载 {liveComments.Count} 条"
                : "厂牌舆情组已下班 · 当前为预设评论包";
            return;
        }
        aiGenerating = true;
        aiCommentStatus = "更多网友正在赶来……";
        StartCoroutine(GenerateAiComments(releaseGeneration));
    }

    private static int RandomAiCommentSlotCount(int target)
    {
        var aiSlots = 0;
        for (var index = 0; index < target; index++)
            if (UnityEngine.Random.value < .5f)
                aiSlots++;
        // The lyric/beat specialists are already added before this runs, so
        // every remaining seat can independently use AI at the intended 50%.
        return Mathf.Clamp(aiSlots, 0, Mathf.Min(6, target));
    }

    private int TargetReleaseCommentCount()
    {
        var fanBonus = fans >= 1000 ? 6 :
            fans >= 400 ? 5 :
            fans >= 150 ? 4 :
            fans >= 60 ? 3 :
            fans >= 25 ? 2 :
            fans >= 10 ? 1 : 0;
        var gradeBonus = ReleaseGrade() == "S" ? 3 :
            ReleaseGrade() == "A" ? 2 :
            ReleaseGrade() == "B" ? 1 :
            ReleaseGrade() == "D" ? -1 : 0;
        var memeBonus = releaseMemeViral ? 3 : 0;
        return Mathf.Clamp(3 + fanBonus + gradeBonus + memeBonus +
                           UnityEngine.Random.Range(-1, 2), 3, 14);
    }

    private float ReleasePraiseChance()
    {
        var baseChance = ReleaseGrade() == "S" ? .75f :
            ReleaseGrade() == "A" ? .65f :
            ReleaseGrade() == "B" ? .45f :
            ReleaseGrade() == "C" ? .25f : .10f;
        var fanBoost = Mathf.Clamp(
            Mathf.Log10(Mathf.Max(1f, fans) / 3f) * .10f, 0f, .22f);
        return Mathf.Clamp(baseChance + fanBoost, .08f, .90f);
    }

    private void AddOfflinePersonaComment(VocalTakeKind takeKind, int sequence)
    {
        var praise = UnityEngine.Random.value < ReleasePraiseChance();
        var persona = praise
            ? (UnityEngine.Random.value < .72f ? CommentPersona.Fan : CommentPersona.RapHead)
            : (UnityEngine.Random.value < .72f ? CommentPersona.Hater : CommentPersona.RapHead);
        var author = PickCommentAuthor(persona, sequence);
        AddReleaseComment(author, persona,
            BuildPersonaComment(author, persona, praise, takeKind));
    }

    private void AddEvidenceCoverageComments(VocalTakeKind takeKind)
    {
        var beatScore = ReleaseBeatScore();
        var lyricEvidenceAvailable = !string.IsNullOrWhiteSpace(transcribedLyrics) ||
                                     (takeKind == VocalTakeKind.Performed && vocalContentMode == 1) ||
                                     takeKind == VocalTakeKind.Quiet;
        var flowEvidenceAvailable = takeKind != VocalTakeKind.Missing &&
                                    takeKind != VocalTakeKind.Silent &&
                                    takeKind != VocalTakeKind.Simulated;
        if (lyricEvidenceAvailable && liveComments.Count < releaseCommentTarget)
            AddReleaseComment("@barcounter_16", CommentPersona.RapHead,
                BuildLyricContentReaction(flowRhymeHits > 0));

        if (liveComments.Count < releaseCommentTarget)
            AddReleaseComment("@808archive", CommentPersona.RapHead,
                BuildBeatContentReaction(beatScore >= 65));

        if (!lyricEvidenceAvailable && flowEvidenceAvailable &&
            liveComments.Count < releaseCommentTarget)
            AddReleaseComment("@pocketwatcher", CommentPersona.RapHead,
                BuildPersonaComment("@pocketwatcher", CommentPersona.RapHead,
                    ReleaseRecordingScore() >= 65, takeKind));
    }

    private string BuildLyricContentReaction(bool praise)
    {
        var source = !string.IsNullOrWhiteSpace(transcribedLyrics)
            ? transcribedLyrics : lyrics ?? "";
        var separators = UsesEnglishContent()
            ? new[] { '\r', '\n', '.', '!', '?', ',' }
            : new[] { '\r', '\n', '。', '！', '？', '，' };
        var lines = source.Split(separators, StringSplitOptions.RemoveEmptyEntries);
        if (lines.Length == 0)
            return BuildPersonaComment("@barcounter_16", CommentPersona.RapHead,
                praise, VocalTakeKind.Performed);
        var anchor = lines[Mathf.Abs(briefIndex + flowRhymeHits) % lines.Length].Trim();
        var maxLength = UsesEnglishContent() ? 34 : 18;
        if (anchor.Length > maxLength) anchor = anchor.Substring(0, maxLength).Trim() + "…";
        if (UsesEnglishContent())
            return praise
                ? $"\"{anchor}\" walked in and the rest of the verse stood up straight."
                : $"\"{anchor}\" entered the bar and forgot why it came.";
        return praise
            ? $"“{anchor}”一出来，后面几句突然都坐直了。"
            : $"“{anchor}”推门进来，然后忘了自己要说什么。";
    }

    private string BuildBeatContentReaction(bool praise)
    {
        var beatName = beatNames[Mathf.Clamp(beatIndex, 0, beatNames.Length - 1)];
        if (UsesEnglishContent())
            return praise
                ? $"{beatName}'s low end walked in and paid everybody's rent."
                : $"{beatName}'s kick and 808 are still waiting to be introduced.";
        return praise
            ? $"{beatName}的低频一进门就把全场房租交了。"
            : $"{beatName}的Kick和808到现在还在等人介绍。";
    }

    private string PickCommentAuthor(CommentPersona persona, int sequence)
    {
        var ids = persona == CommentPersona.Fan ? FanCommentIds :
            persona == CommentPersona.Hater ? HaterCommentIds : RapHeadCommentIds;
        var index = Mathf.Abs(releaseGeneration * 7 + briefIndex * 3 +
                              sequence + UnityEngine.Random.Range(0, ids.Length)) % ids.Length;
        for (var offset = 0; offset < ids.Length; offset++)
        {
            var candidateIndex = (index + offset) % ids.Length;
            if (!liveCommentAuthors.Contains(ids[candidateIndex]))
                return ids[candidateIndex];
        }
        if (liveCommentAuthors.Count > 0 && ids[index] == liveCommentAuthors[liveCommentAuthors.Count - 1])
            index = (index + 1) % ids.Length;
        return ids[index];
    }

    private string ResolveCommentAuthor(string requested, CommentPersona persona, int sequence)
    {
        if (!liveCommentAuthors.Contains(requested)) return requested;
        return PickCommentAuthor(persona, sequence);
    }

    private static string PickCommentLine(params string[] lines)
    {
        return lines[UnityEngine.Random.Range(0, lines.Length)];
    }

    private string BuildPersonaComment(string author, CommentPersona persona,
        bool praise, VocalTakeKind takeKind)
    {
        if (!UsesEnglishContent())
            return BuildChinesePersonaComment(author, persona, praise, takeKind);

        if (takeKind == VocalTakeKind.Missing || takeKind == VocalTakeKind.Silent)
        {
            if (persona == CommentPersona.Fan)
                return "The mic was off. I'm calling this a teaser.";
            if (persona == CommentPersona.Hater)
                return "The beat showed up. You didn't.";
            return "No vocal take. The beat wins by default.";
        }

        if (praise && ReleaseGrade() == "S" && UnityEngine.Random.value < .28f)
            return "This better be on the GTA VI radio.";

        if (persona == CommentPersona.Fan)
        {
            if (author == "@dayone_dre")
                return praise
                    ? "Been here since the mic was still for sale."
                    : "The next one is definitely the one.";
            if (author == "@basementangel")
                return praise
                    ? "UNDERGO survived another upload. We won."
                    : "I'm defending this with my life. Don't ask why.";
            return praise
                ? "That second line had no reason to hit that hard."
                : "It's not bad. It's early.";
        }

        if (persona == CommentPersona.Hater)
        {
            if (praise)
            {
                if (author == "@skipbutton") return "I came here to hate. This is inconvenient.";
                if (author == "@refundmyears") return "Delete this before I accidentally become a fan.";
                return "This account was clearly hacked by someone talented.";
            }
            if (author == "@skipbutton") return "This made the skip button feel useful.";
            if (author == "@refundmyears") return "I listened for free and still want a refund.";
            return "Who let this guy use UNDERGO's account again?";
        }

        if (author == "@barcounter_16")
            return praise
                ? PickCommentLine("The third bar pulled the whole verse out of the river.",
                    "Those rhymes finally met without a mutual friend.")
                : PickCommentLine("Four bars entered. One bar made it out.",
                    "These rhymes keep saying the next bar will do the dishes.");
        if (author == "@pocketwatcher")
            return praise
                ? PickCommentLine("You found the pocket. Don't tell your old songs.",
                    "The vocal and beat finally accepted each other's follow request.")
                : PickCommentLine("The beat and vocal are in different time zones.",
                    "The vocal chased the beat for two blocks and still missed it.");
        return praise
            ? PickCommentLine("The low end walked in and paid the rent.",
                "The 808 just put the whole song on its family plan.")
            : PickCommentLine("The 808 is downstairs while the kick is looking for the keys.",
                "The beat is carrying, but at least you packed light.");
    }

    private string BuildChinesePersonaComment(string author, CommentPersona persona,
        bool praise, VocalTakeKind takeKind)
    {
        if (takeKind == VocalTakeKind.Missing || takeKind == VocalTakeKind.Silent)
        {
            if (persona == CommentPersona.Fan)
                return "麦没开，我先把这次算作预告片。";
            if (persona == CommentPersona.Hater)
                return "Beat到了，你本人还在路上。";
            return "没有有效人声，这轮只能判Beat单方面获胜。";
        }

        if (praise && ReleaseGrade() == "S" && UnityEngine.Random.value < .28f)
            return "这首最好赶紧出现在游戏电台里。";

        if (persona == CommentPersona.Fan)
        {
            if (author == "@dayone_dre")
                return praise ? "麦克风还在二手转卖的时候我就在了。" : "下一首肯定就是那一首。";
            if (author == "@basementangel")
                return praise ? "UNDERGO又撑过一次上传，我们赢了。" : "我用命维护这首，别问原因。";
            return praise ? "第二句没必要这么狠，真的。" : "不算难听，只能说还在发育。";
        }

        if (persona == CommentPersona.Hater)
        {
            if (praise)
            {
                if (author == "@skipbutton") return "我是来骂的，现在场面有点尴尬。";
                if (author == "@refundmyears") return "快删掉，别逼我不小心变成粉丝。";
                return "这个账号明显被一个会唱的人盗了。";
            }
            if (author == "@skipbutton") return "这首歌终于证明跳过键不是摆设。";
            if (author == "@refundmyears") return "免费听的，我还是觉得亏。";
            return "谁又让他登录UNDERGO的账号了？";
        }

        if (author == "@barcounter_16")
            return praise
                ? PickCommentLine("第三句把整段verse从水里捞出来了。",
                    "这次押韵不是亲戚介绍的，自己认识了。")
                : PickCommentLine("四句进去，只有一句活着出来。",
                    "这些押韵像室友轮流洗碗，谁都说下一句来。");
        if (author == "@pocketwatcher")
            return praise
                ? PickCommentLine("这次找到pocket了，先别告诉以前的你。",
                    "人声终于和Beat互加好友了。")
                : PickCommentLine("Beat和人声活在两个时区。",
                    "人声追了Beat两条街，最后还是没赶上。");
        return praise
            ? PickCommentLine("低频一进门就把房租交了。",
                "808把整首歌的户口办下来了。")
            : PickCommentLine("808在地下室，Kick还在楼上找钥匙。",
                "Beat背着整首歌走，幸好它体力不错。");
    }

    private void AddReleaseComment(string author, CommentPersona persona, string comment)
    {
        liveCommentAuthors.Add(author);
        liveCommentPersonas.Add(persona);
        liveComments.Add(comment);
        if (briefIndex >= 0 && briefIndex < completedTasks.Length &&
            completedTasks[briefIndex] &&
            string.IsNullOrWhiteSpace(completedTaskAudienceComments[briefIndex]))
            completedTaskAudienceComments[briefIndex] = author + "：" + comment;
        releaseCommentFirstVisible = Mathf.Max(0, liveComments.Count - 4);
    }

    private void FillOfflineCommentsToTarget(VocalTakeKind takeKind)
    {
        while (liveComments.Count < releaseCommentTarget)
            AddOfflinePersonaComment(takeKind, liveComments.Count);
    }

    private static bool TryParsePersonaComment(string raw, out string author,
        out CommentPersona persona, out string comment)
    {
        author = "";
        comment = "";
        persona = CommentPersona.RapHead;
        if (string.IsNullOrWhiteSpace(raw)) return false;
        var separator = raw.IndexOfAny(new[] { '|', '｜' });
        if (separator <= 0 || separator >= raw.Length - 1) return false;
        author = raw.Substring(0, separator).Trim();
        comment = raw.Substring(separator + 1).Trim();
        if (!TryGetCommentPersona(author, out persona) || comment.Length < 2)
            return false;
        if (comment.Length > 80) comment = comment.Substring(0, 80);
        return true;
    }

    private static bool IsNaturalAudienceComment(string comment)
    {
        if (string.IsNullOrWhiteSpace(comment)) return false;
        var lower = comment.ToLowerInvariant();
        return !lower.Contains("/100") &&
               !lower.Contains(" bpm") &&
               !lower.Contains("score") &&
               !lower.Contains("tested") &&
               !lower.Contains("detected") &&
               !lower.Contains("analysis") &&
               !comment.Contains("测试") &&
               !comment.Contains("检测") &&
               !comment.Contains("证据") &&
               !comment.Contains("命中") &&
               !comment.Contains("分，") &&
               !comment.Contains("分。") &&
               !comment.Contains("分；");
    }

    private static bool TryGetCommentPersona(string author, out CommentPersona persona)
    {
        if (Array.IndexOf(FanCommentIds, author) >= 0)
        {
            persona = CommentPersona.Fan;
            return true;
        }
        if (Array.IndexOf(HaterCommentIds, author) >= 0)
        {
            persona = CommentPersona.Hater;
            return true;
        }
        if (Array.IndexOf(RapHeadCommentIds, author) >= 0)
        {
            persona = CommentPersona.RapHead;
            return true;
        }
        persona = CommentPersona.RapHead;
        return false;
    }

    private VocalTakeKind AnalyzeVocalTake(out float rms, out float activeRatio)
    {
        rms = 0f;
        activeRatio = 0f;
        if (vocalClip == null) return VocalTakeKind.Missing;
        if (quietModeTake) return VocalTakeKind.Quiet;
        if (vocalIsFallback) return VocalTakeKind.Simulated;

        var sampleCount = vocalClip.samples * vocalClip.channels;
        if (sampleCount <= 0) return VocalTakeKind.Missing;
        var samples = new float[sampleCount];
        if (!vocalClip.GetData(samples, 0)) return VocalTakeKind.Missing;

        double energy = 0d;
        var activeSamples = 0;
        var peak = 0f;
        for (var i = 0; i < samples.Length; i++)
        {
            var magnitude = Mathf.Abs(samples[i]);
            energy += samples[i] * samples[i];
            if (magnitude > .012f) activeSamples++;
            if (magnitude > peak) peak = magnitude;
        }

        rms = Mathf.Sqrt((float)(energy / samples.Length));
        activeRatio = activeSamples / (float)samples.Length;
        if (peak < .018f || rms < .004f || activeRatio < .015f)
            return VocalTakeKind.Silent;
        if (vocalClip.length < 1.4f || activeRatio < .10f)
            return VocalTakeKind.Fragmented;
        if (string.IsNullOrWhiteSpace(lyrics) || lyrics.Trim().Length < 8)
            return VocalTakeKind.Unscripted;
        return VocalTakeKind.Performed;
    }

    private void FinalizeVocalPerformanceScores()
    {
        var kind = AnalyzeVocalTake(out var rms, out var activeRatio);
        if (kind == VocalTakeKind.Missing || kind == VocalTakeKind.Silent)
        {
            vocalRhythmStabilityScore = 0;
            vocalActivityScore = 0;
            vocalClarityScore = 0;
            vocalCompletenessScore = 0;
            RecalculateFlowScore();
            return;
        }

        if (kind == VocalTakeKind.Simulated)
        {
            vocalRhythmStabilityScore = 45;
            vocalActivityScore = 45;
            vocalClarityScore = 45;
            vocalCompletenessScore = 45;
            RecalculateFlowScore();
            return;
        }

        if (kind == VocalTakeKind.Quiet)
        {
            var lyricScore = CurrentLyricDraftScore();
            vocalRhythmStabilityScore = 0;
            vocalActivityScore = 0;
            vocalClarityScore = 0;
            vocalCompletenessScore = Mathf.Clamp(lyricScore, 0, 72);
            RecalculateFlowScore();
            return;
        }

        if (flowRhythmAttempts == 0)
            vocalRhythmStabilityScore = 30;

        vocalActivityScore = Mathf.Clamp(Mathf.RoundToInt(
            Mathf.InverseLerp(.05f, .38f, activeRatio) * 100f), 0, 100);

        var loudnessQuality = Mathf.InverseLerp(.004f, .035f, rms);
        var signalMargin = rms / Mathf.Max(.0035f,
            recordingGateThreshold * .65f);
        var separationQuality = Mathf.InverseLerp(.70f, 3.2f, signalMargin);
        vocalClarityScore = Mathf.Clamp(Mathf.RoundToInt(
            (loudnessQuality * .45f + separationQuality * .55f) * 100f),
            0, 100);

        var audibleSeconds = activeRatio * Mathf.Max(0f, vocalClip.length);
        if (transcriptionUsesLyricGuide && !string.IsNullOrWhiteSpace(lyrics))
        {
            var lyricCharacters = Mathf.Max(1, CompactLyricText(lyrics).Length);
            var expectedVocalSeconds = Mathf.Clamp(lyricCharacters * .12f,
                4.5f, MaximumRecordingSeconds - 2f);
            var voiceCoverage = Mathf.Clamp01(audibleSeconds /
                                               expectedVocalSeconds);
            var guideCoverage = Mathf.Max(guidedLyricProgress,
                guidedConfirmedProgress);
            vocalCompletenessScore = Mathf.RoundToInt(
                (voiceCoverage * .75f + guideCoverage * .25f) * 100f);
        }
        else
        {
            vocalCompletenessScore = Mathf.RoundToInt(
                Mathf.InverseLerp(2f, 10f, vocalClip.length) * 100f);
        }

        if (kind == VocalTakeKind.Fragmented)
        {
            vocalActivityScore = Mathf.Min(vocalActivityScore, 55);
            vocalClarityScore = Mathf.Min(vocalClarityScore, 65);
            vocalCompletenessScore = Mathf.Min(vocalCompletenessScore, 45);
        }

        RecalculateFlowScore();
    }

    private string VocalTakeSummary(VocalTakeKind kind, float rms, float activeRatio)
    {
        if (UsesEnglishContent())
        {
            var evidence = $"RMS {rms:0.000}, active voice {activeRatio * 100f:0}%";
            switch (kind)
            {
                case VocalTakeKind.Missing: return $"No vocal take recorded: {evidence}";
                case VocalTakeKind.Silent: return $"Near-silent: {evidence}";
                case VocalTakeKind.Fragmented: return $"Fragmented, cannot confirm full performance: {evidence}";
                case VocalTakeKind.Unscripted: return $"Audible vocal but no lyric sheet — treated as freestyle or experimental: {evidence}";
                case VocalTakeKind.Simulated: return "System-simulated: no real microphone recording, placeholder vocal used";
                case VocalTakeKind.Quiet: return "Quiet mode: lyric sheet submitted, real vocal performance not scored";
                default: return $"Normal performance: sustained active vocal detected, lyric sheet usable as evidence; {evidence}";
            }
        }
        var cnEvidence = $"本地响度 {rms:0.000}，有效声音 {activeRatio * 100f:0}%";
        switch (kind)
        {
            case VocalTakeKind.Missing: return "没录：没有人声 Take";
            case VocalTakeKind.Silent: return $"近乎静音：{cnEvidence}";
            case VocalTakeKind.Fragmented: return $"断断续续，无法确认完整演唱：{cnEvidence}";
            case VocalTakeKind.Unscripted: return $"有明显人声但歌词本为空，视为无歌词即兴或实验演唱：{cnEvidence}";
            case VocalTakeKind.Simulated: return "系统模拟：没有真实麦克风录音，使用测试人声占位";
            case VocalTakeKind.Quiet: return "安静模式：玩家提交歌词本，不评价真实人声表现";
            default: return $"正常演唱：检测到持续有效人声，歌词本可作为评论依据；{cnEvidence}";
        }
    }

    private void AddTakeAwareOfflineComments(VocalTakeKind kind)
    {
        if (kind == VocalTakeKind.Missing)
        {
            liveComments.Add("热评：人没来，Beat替他完成了出道。");
            liveComments.Add("@厂牌财务：麦克风没开，电费倒是照算。");
        }
        else if (kind == VocalTakeKind.Silent)
        {
            liveComments.Add("热评：这是实验音乐，但这场实验很失败。");
            liveComments.Add("@beat警察：人声最大的优点是不打扰鼓点。");
        }
        else if (kind == VocalTakeKind.Fragmented)
        {
            liveComments.Add("路人：每次刚要听懂，他就先消失了。");
            liveComments.Add("@地下档案馆：这不是留白，这是忘了继续唱。");
        }
        else if (kind == VocalTakeKind.Unscripted)
        {
            liveComments.Add("热评：歌词本一片空白，嘴倒是有自己的计划。");
            liveComments.Add("@beat警察：听不懂，但至少本人听起来很确定。");
        }
        else if (kind == VocalTakeKind.Simulated)
        {
            liveComments.Add("热评：这人声像厂牌从旧硬盘里临时借的。");
            liveComments.Add("@厂牌财务：没买麦克风也算一种成本控制。");
        }
        else if (kind == VocalTakeKind.Quiet)
        {
            liveComments.Add(TargetedLyricComment());
            liveComments.Add("@宿舍纪律委员：这次没开麦，但歌词本先泄露了。");
        }
        else
        {
            if (!string.IsNullOrWhiteSpace(transcribedLyrics) || vocalContentMode == 1)
            {
                liveComments.Add(TargetedLyricComment());
                liveComments.Add($"热评：{DisplayPlayerId()} 第一次听像事故，第三次已经记住那句了。");
            }
            else
            {
                liveComments.Add(vocalContentMode == 2
                    ? "热评：自由发挥得很自由，理解起来也很自由。"
                    : "路人：听见人声了，但他唱什么暂时没有证人。");
                liveComments.Add("@地下档案馆：歌词本仅供参考，本人拒绝配合调查。");
            }
        }
    }

    private string TargetedLyricComment()
    {
        var source = !string.IsNullOrWhiteSpace(transcribedLyrics) ? transcribedLyrics : lyrics ?? "";
        var lines = source.Split(new[] { '\r', '\n', '。', '！', '？' }, StringSplitOptions.RemoveEmptyEntries);
        if (lines.Length == 0) return "路人：唱得挺具体，具体哪里好再听一次。";
        var anchor = lines[Mathf.Abs(briefIndex + beatIndex) % lines.Length].Trim();
        if (anchor.Length > 18) anchor = anchor.Substring(0, 18);
        return $"路人：“{anchor}”这句到底经历了什么？";
    }

    private void RequestNewLyrics()
    {
        if (lyricsAiGenerating) return;
        lyricEditorFirstLine = 0;
        var generation = ++lyricsGeneration;
        if (!localAiEnabled)
        {
            lyrics = BuildOfflineLyricVariation(generation);
            tutorialLyricsGenerated = true;
            status = SettingsText(
                "厂牌写手已下班 · 使用备用歌词版本",
                "LABEL WRITER OFFLINE · USING A VERIFIED BACKUP DRAFT");
            return;
        }
        lyricsAiGenerating = true;
        status = SettingsText(
            "厂牌写手正在根据当前任务重写歌词……",
            "LABEL WRITER IS REWORKING THE CURRENT BRIEF...");
        StartCoroutine(GenerateNewLyrics(generation));
    }

    private IEnumerator GenerateNewLyrics(int generation)
    {
        var previous = lyrics ?? "";
        if (previous.Length > 240) previous = previous.Substring(0, 240);
        var rhymeEndings = CurrentTaskRhymeEndings();
        var prompt = UsesEnglishContent()
            ? "/no_think\n" +
              "Write four lines of original English rap lyrics for an underground rap career game.\n" +
              "Output exactly four lyric lines with no title, numbering, explanation or brackets. " +
              "Use conversational English, concrete objects or actions, and a continuous performable flow. " +
              "It may be funny, but it must still sound like lyrics. Never imitate or quote an existing song.\n" +
              $"The four lines must end respectively with these exact words: {string.Join(", ", rhymeEndings)}. " +
              "Each required word must be the final word of its line, followed only by optional punctuation.\n" +
              $"Brief: {CurrentBriefTitle()}\n" +
              $"Mood: {CurrentBriefMood()}\n" +
              $"Description: {CurrentBriefDescription()}\n" +
              $"Artist ID: {DisplayPlayerId()}\n" +
              $"Naturally include this keyword phrase once: {CurrentKeyword()}\n" +
              $"Previous draft:\n{previous}\n" +
              "Make the new version clearly different. Output exactly four lines."
            : "/no_think\n" +
              "你在为一款地下说唱生涯游戏写四句中文说唱歌词。\n" +
              "要求：只输出四行歌词，不要标题、编号、解释或括号；每行8到18个汉字；口语化；" +
              "有具体物件或动作；可以好笑但不要像段子说明；四行要能连续唱；不要模仿或引用已有歌曲。\n" +
              $"必须统一押韵：四行必须分别以“{string.Join("、", rhymeEndings)}”结尾，" +
              "这些词必须放在每行最后，不能改字、不能在后面再加语气词或标点外的文字。\n" +
              $"任务主题：{CurrentBriefTitle()}\n" +
              $"情绪：{CurrentBriefMood()}\n" +
              $"任务描述：{CurrentBriefDescription()}\n" +
              $"玩家ID：{DisplayPlayerId()}\n" +
              $"必须自然包含一次关键词：{CurrentKeyword()}\n" +
              $"上一版歌词：{previous}\n" +
              "新版本必须与上一版明显不同。只输出四行。";
        var requestData = new OllamaRequest
        {
            prompt = prompt,
            options = new OllamaOptions { temperature = .96f, num_predict = 120 }
        };
        using (var request = CreateOllamaRequest(requestData, 35))
        {
            yield return request.SendWebRequest();
            if (generation != lyricsGeneration) yield break;

            var generatedLines = new List<string>();
            if (request.result == UnityWebRequest.Result.Success)
            {
                try
                {
                    var response = JsonUtility.FromJson<OllamaResponse>(request.downloadHandler.text);
                    generatedLines = CleanAiLines(response != null ? response.response : "");
                }
                catch
                {
                    generatedLines.Clear();
                }
            }

            if (generatedLines.Count >= 2)
            {
                while (generatedLines.Count < 4)
                    generatedLines.Add(BuildOfflineLyricVariation(generation + generatedLines.Count)
                        .Split('\n')[generatedLines.Count % 4]);
                if (!string.Join("", generatedLines).Contains(CurrentKeyword()))
                    generatedLines[0] = CurrentKeyword() +
                        (UsesEnglishContent() ? " " : "，") + generatedLines[0];
                var candidate = generatedLines.GetRange(0, 4);
                if (LyricsFollowRhymeScheme(candidate, rhymeEndings))
                {
                    lyrics = string.Join("\n", candidate);
                    status = SettingsText(
                        $"厂牌写手已写出统一韵脚 · {string.Join(" / ", rhymeEndings)}",
                        $"NEW DRAFT LOCKED TO RHYMES · {string.Join(" / ", rhymeEndings)}");
                }
                else
                {
                    lyrics = BuildOfflineLyricVariation(generation);
                    status = SettingsText(
                        "厂牌写手没守住句尾韵脚 · 已换成经过校验的押韵版本",
                        "WRITER MISSED THE END RHYMES · USING A VERIFIED DRAFT");
                }
            }
            else
            {
                lyrics = BuildOfflineLyricVariation(generation);
                status = request.result == UnityWebRequest.Result.Success
                    ? SettingsText(
                        "厂牌写手这次没写满四句 · 已使用备用歌词版本",
                        "WRITER RETURNED FEWER THAN FOUR LINES · USING BACKUP")
                    : SettingsText(
                        "未连接 Ollama · 已使用离线歌词变体",
                        "OLLAMA OFFLINE · USING AN OFFLINE DRAFT");
            }
        }
        lyricsAiGenerating = false;
        tutorialLyricsGenerated = true;
    }

    private string[] CurrentTaskRhymeEndings()
    {
        var index = Mathf.Clamp(briefIndex, 0,
            taskRhymeEndings.Length - 1);
        return UsesEnglishContent()
            ? taskRhymeEndingsEnglish[index]
            : taskRhymeEndings[index];
    }

    private static bool LyricsFollowRhymeScheme(IList<string> lines, IList<string> endings)
    {
        if (lines == null || endings == null || lines.Count < 4 || endings.Count < 4)
            return false;
        for (var index = 0; index < 4; index++)
        {
            var line = (lines[index] ?? "").Trim().TrimEnd('，', '。', '！', '？', '!', '?', ',', '.');
            if (!line.EndsWith(endings[index], StringComparison.Ordinal))
                return false;
        }
        return true;
    }

    private string BuildOfflineLyricVariation(int generation)
    {
        var lines = SuggestedLyrics().Split(new[] { '\r', '\n' },
            StringSplitOptions.RemoveEmptyEntries);
        if (lines.Length == 0) return CurrentKeyword();
        var shift = Mathf.Abs(generation) % lines.Length;
        var result = new string[Mathf.Min(4, lines.Length)];
        for (var index = 0; index < result.Length; index++)
            result[index] = lines[(index + shift) % lines.Length];
        if (!string.Join("", result).Contains(CurrentKeyword()))
            result[0] = CurrentKeyword() +
                (UsesEnglishContent() ? " " : "，") + result[0];
        return string.Join("\n", result);
    }

    private IEnumerator GenerateAiComments(int generation)
    {
        var transcriptAvailable = !string.IsNullOrWhiteSpace(transcribedLyrics);
        var safeLyrics = transcriptAvailable ? transcribedLyrics : lyrics ?? "";
        if (safeLyrics.Length > 240) safeLyrics = safeLyrics.Substring(0, 240);
        var takeKind = AnalyzeVocalTake(out var takeRms, out var takeActivity);
        var lyricEvidenceAllowed = transcriptAvailable ||
                                   (takeKind == VocalTakeKind.Performed && vocalContentMode == 1);
        var takeSummary = VocalTakeSummary(takeKind, takeRms, takeActivity) +
                          (transcriptAvailable
                              ? (UsesEnglishContent()
                                  ? $"; actual transcript: {transcribedLyrics}"
                                  : $"；本地实际转写：{transcribedLyrics}")
                              : (vocalContentMode == 1
                                  ? (UsesEnglishContent()
                                      ? "; performer confirmed singing from lyric sheet"
                                      : "；玩家确认照歌词本演唱")
                                  : vocalContentMode == 2
                                      ? (UsesEnglishContent()
                                          ? "; performer claims freestyle, actual lyrics unknown"
                                          : "；玩家确认自由发挥，实际唱词未知")
                                      : (UsesEnglishContent()
                                          ? "; performer did not confirm actual lyrics"
                                          : "；玩家未确认实际演唱内容")));
        var englishMode = UsesEnglishContent();
        var bossInstruction = "";
        var audienceInstruction = "";
        var expectedAiLines = releaseAiCommentSlots + (releaseBossReviewUsesAi ? 1 : 0);
        string prompt;

        if (englishMode)
        {
            bossInstruction = releaseBossReviewUsesAi
                ? "Line 1 MUST start with \"BOSS|\" followed by one English boss review. " +
                  "The boss is a professional A&R and producer. Pick the two most noticeable aspects of this song " +
                  "from lyrics/bars, flow/pocket, and beat/drums/808, then evaluate them using the evidence below. " +
                  "Write it as two natural sentences: first evaluate the song itself, then land one short absurd or sarcastic joke. " +
                  "Do not print raw scores, list categories, use report-card phrasing, or chain three clauses with semicolons. " +
                  "Never use labels such as 'Boss note', 'summary', 'extra note', or 'advice'. " +
                  "The joke must feel like part of the review, not an appended report field. One line max, 180 characters max. " +
                  "Match the rating tier. Don't copy reference lines or invent non-existent lyrics.\n" +
                  $"Boss grade: {ReleaseGrade()}. Reference tone for this tier: " +
                  $"{string.Join(" / ", BossReviewPoolForGrade())}\n"
                : "";
            audienceInstruction = releaseAiCommentSlots > 0
                ? $"Then output {releaseAiCommentSlots} English audience comments, one per line, " +
                  "strictly using the \"@FixedID|Comment\" format.\n" +
                  "Only use these accounts, and stay in character: " +
                  "@dayone_dre, @basementangel, @nightbus.mp3 are long-time fans; " +
                  "@skipbutton, @refundmyears, @wronglabel are haters; " +
                  "@barcounter_16 only judges lyrics/wordplay, @pocketwatcher only judges flow and delivery, " +
                  "@808archive only judges the beat and low-end.\n" +
                  "Keep those specialist identities visible: when @barcounter_16 appears, react to or briefly " +
                  "quote an actual lyric only if lyric evidence is allowed; when @808archive appears, react to " +
                  "the current beat, drums, kick, or 808; when @pocketwatcher appears, react to delivery or pocket.\n" +
                  "Every line is a person's reaction, never a review form or test report. Do not force one " +
                  "comment per scoring category. A comment may notice at most one musical detail. " +
                  "Never print raw scores, BPM, hit counts, detected results, or analysis language.\n" +
                  $"Target praise ratio for this round: around {Mathf.RoundToInt(ReleasePraiseChance() * 100f)}%. " +
                  "Fans can defend a bad song with their life; haters must begrudgingly admit when a song is good; " +
                  "rap-heads judge based on evidence.\n" +
                  "Tone reference: @dayone_dre|Been here since the mic was still for sale. / " +
                  "@basementangel|I'm defending this with my life. Don't ask why. / " +
                  "@skipbutton|I came here to hate. This is inconvenient. / " +
                  "@refundmyears|I listened for free and still want a refund. / " +
                  "@barcounter_16|Four bars entered. One bar made it out. / " +
                  "@pocketwatcher|The vocal chased the beat for two blocks and still missed it. / " +
                  "@808archive|The 808 is downstairs while the kick is looking for the keys.\n" +
                  "Prefer absurd metaphors, self-owns, and specific internet reactions. Vary the accounts " +
                  "and do not repeat a handle in this batch. Match this short, real-human tone without copying it.\n" +
                  "One sentence max per comment, 80 characters max. No explaining the joke. No made-up handles.\n"
                : "Do not output audience comments.\n";
            prompt =
                "/no_think\n" +
                "You are simulating the comment section of an underground rap career game. " +
                "Write comments based on the actual evidence about this release.\n" +
                bossInstruction +
                audienceInstruction +
                "No numbering. No repeating facts. No full essays.\n" +
                "No generic praise. Never claim to hear lyrics that do not exist in the recording.\n" +
                "If the vocal state is missing, near-silent, or system-simulated: prioritize commenting on that fact. " +
                "Do not reference the lyric sheet. You may call it experimental music, " +
                "but explain specifically how the experiment failed.\n" +
                "If the vocal state is improvised or fragmented: do not pretend to have understood every word.\n" +
                "Only when \"lyric evidence allowed\" is true may you quote specific original words, objects, " +
                "or actions from the lyrics to make jokes.\n" +
                "When \"lyric evidence allowed\" is false, ignore the theme, the keyword, and the lyric sheet. " +
                "Do not claim the player sang about love, friendship, ambition, etc. " +
                "Only comment on verifiable facts: vocal delivery, beat quality, rating, gear, or inaudibility.\n" +
                $"Artist ID: {DisplayPlayerId()}\n" +
                $"Theme: {CurrentBriefTitle()} | Mood: {CurrentBriefMood()}\n" +
                $"Brief: {CurrentBriefDescription()}\n" +
                $"Keyword: {CurrentKeyword()}\n" +
                $"Keyword in lyrics: {safeLyrics.Contains(CurrentKeyword())}\n" +
                (specialDissActive ? $"Diss opponent: {DissOpponent}. The opponent is hinting the player went silent after their old crew disbanded. Don't explain this backstory.\n" : "") +
                $"Beat: {beatNames[beatIndex]}, {beatBpms[beatIndex]} BPM\n" +
                $"Beat evidence: production score {ReleaseBeatScore()}/100; active rhythm hits {rhythmHits}.\n" +
                $"Vocal evidence: score {flowScore}/100; rhythm stability {vocalRhythmStabilityScore}/100; " +
                $"active voice {vocalActivityScore}/100; clarity {vocalClarityScore}/100; " +
                $"completeness {vocalCompletenessScore}/100; keyword bonus {flowKeywordHits * 5}; " +
                $"rhyme bonus +{flowRhymeBonus} ({flowRhymeHits} accepted links ×5); scheme {flowRhymeScheme}; " +
                $"rhyme accuracy {flowRhymeAccuracy}/100; density {flowRhymeDensity}/100; " +
                $"chain {flowRhymeChainScore}/100; complexity {flowRhymeComplexity}/100.\n" +
                $"Artist gear: {EquippedGearSummary()}\n" +
                $"Rating: {rating}/100 | Plays: {plays} | Auto-tune correction: {Mathf.Clamp(105 - rating, 5, 85)}%\n" +
                $"Meme viral: {releaseMemeViral} | Meme potential: {releaseMemePotential:0.00}\n" +
                (releaseMemeViral
                    ? "This track went viral for a nonsensical but catchy phrase. Comments may be confused, meme along, or admit it's stuck in their head. Don't pretend the song became professional because it went viral.\n"
                    : "") +
                $"Vocal state: {takeSummary}\n" +
                $"Lyric evidence allowed: {lyricEvidenceAllowed}\n" +
                $"Available lyric evidence: {(lyricEvidenceAllowed ? safeLyrics : "none — do not guess")}\n" +
                $"Output exactly {expectedAiLines} lines. No other output whatsoever.";
        }
        else
        {
            bossInstruction = releaseBossReviewUsesAi
                ? "第1行必须以\"BOSS|\"开头，后面只写一条中文老板评价；老板毒舌、抽象、像真人网络短评，" +
                  "同时也是专业A&R和制作人；从歌词/押韵、玩家Flow/pocket、Beat/鼓/808中挑这首歌最明显的两个方面评价，" +
                  "并使用下方真实证据；自然写成两句话：第一句评价歌曲本身，第二句用一句简短、荒谬或毒舌的话收尾；" +
                  "禁止直接念具体分数、逐项列清单、写成评测报告，禁止用多个分号硬拼三项结论；" +
                  "禁止出现“老板补充”“总结”“额外评价”“建议”等报告式标签，抽象评论必须像评价自然延伸出来；" +
                  "最多一行、最多180个中文字符；必须符合当前等级强度；" +
                  "不要照抄参考句，也不要凭空引用不存在的歌词。\n" +
                  $"老板等级：{ReleaseGrade()}；同等级语气参考：" +
                  $"{string.Join(" / ", BossReviewPoolForGrade())}\n"
                : "";
            audienceInstruction = releaseAiCommentSlots > 0
                ? $"再输出{releaseAiCommentSlots}条中文观众评论，每行必须严格使用\"@固定ID|评论\"格式。\n" +
                  "只能使用以下固定账号，且必须遵守人设：" +
                  "@dayone_dre、@basementangel、@nightbus.mp3 是长期粉丝；" +
                  "@skipbutton、@refundmyears、@wronglabel 是黑粉；" +
                  "@barcounter_16 只看歌词结构，@pocketwatcher 只看flow与节奏，" +
                  "@808archive 只看Beat和低频。\n" +
                  "专业人格必须明显：@barcounter_16 出现时，只在允许引用歌词证据时针对或简短引用玩家真正唱的一句；" +
                  "@808archive 必须针对当前Beat、鼓、Kick或808；@pocketwatcher 必须针对唱法、节奏或pocket。\n" +
                  "每条都必须是一个人的即时反应，不是评测表或检测报告；不要强制按Beat、Flow、歌词逐项覆盖。" +
                  "每条最多提一个乐理点；禁止输出原始分数、BPM、命中次数、检测结果或分析报告用语。\n" +
                  $"本轮正面评论目标约 {Mathf.RoundToInt(ReleasePraiseChance() * 100f)}%；" +
                  "粉丝可以替差歌嘴硬，黑粉面对好歌也只能勉强承认，Rap爱好者按证据评价。\n" +
                  "风格参考：@dayone_dre|麦克风还在二手转卖的时候我就在了。 / " +
                  "@basementangel|我用性命维护这首歌，别问为什么。 / " +
                  "@skipbutton|我是来骂的，这让我很尴尬。 / " +
                  "@refundmyears|免费听的我也觉得亏。 / " +
                  "@barcounter_16|四句进去，只有一句活着出来。 / " +
                  "@pocketwatcher|人声追了Beat两条街，最后还是没赶上。 / " +
                  "@808archive|808在地下室，Kick还在楼上找钥匙。\n" +
                  "优先使用荒诞比喻、自嘲和具体的互联网反应；同一批不重复ID。" +
                  "学习这种简短、抽象、像真人留言的语气，但禁止照抄参考句。\n" +
                  "每条最多一句、最多80个中文字符；像真人短评，不解释梗，不使用陌生账号。\n"
                : "不要输出观众评论。\n";
            prompt =
                "/no_think\n" +
                "你在模拟一款地下说唱生涯游戏的评论区。根据本次作品的真实证据写评论。\n" +
                bossInstruction +
                audienceInstruction +
                "不要编号，不要重复事实，不要写完整小作文。\n" +
                "禁止通用夸奖，禁止凭空声称听到了录音里不存在的歌词。\n" +
                "若演唱状态是没录、近乎静音或系统模拟：优先评论这个事实，不得引用歌词本内容，" +
                "可以称为实验音乐，但必须指出实验具体失败在哪里。\n" +
                "若演唱状态是无歌词即兴或断断续续：不得假装逐字听懂。\n" +
                "只有\"允许引用歌词证据\"为真时，才可以抓住歌词中的具体原词、物件或行为来开玩笑。\n" +
                "\"允许引用歌词证据\"为假时，必须忽略任务主题、必须词和歌词本内容，禁止说玩家唱了失恋、恋爱等主题，" +
                "只能评论可确认的人声状态、Beat、评分、行头或无法听懂这一事实。\n" +
                $"玩家ID：{DisplayPlayerId()}\n" +
                $"主题：{CurrentBriefTitle()}；情绪：{CurrentBriefMood()}\n" +
                $"任务：{CurrentBriefDescription()}\n" +
                $"必须词：{CurrentKeyword()}\n" +
                $"是否完成必须词：{safeLyrics.Contains(CurrentKeyword())}\n" +
                (specialDissActive ? $"Diss对手：{DissOpponent}；对手正在暗示玩家旧组合解散后曾长期停麦，但不要解释完整背景。\n" : "") +
                $"Beat：{beatNames[beatIndex]}，{beatBpms[beatIndex]} BPM\n" +
                $"Beat证据：制作分 {ReleaseBeatScore()}/100；有效节奏触发 {rhythmHits} 次。\n" +
                $"人声证据：录音分 {flowScore}/100；节奏稳定 {vocalRhythmStabilityScore}/100；" +
                $"有效演唱 {vocalActivityScore}/100；声音清晰 {vocalClarityScore}/100；" +
                $"完整度 {vocalCompletenessScore}/100；关键词小额加分 {flowKeywordHits * 5}；" +
                $"押韵加分 +{flowRhymeBonus}（{flowRhymeHits} 组×5）；韵式 {flowRhymeScheme}；" +
                $"押韵准确 {flowRhymeAccuracy}/100；密度 {flowRhymeDensity}/100；" +
                $"连续性 {flowRhymeChainScore}/100；复杂度 {flowRhymeComplexity}/100。\n" +
                $"玩家行头：{EquippedGearSummary()}\n" +
                $"评分：{rating}/100；播放：{plays}；后期修正：{Mathf.Clamp(105 - rating, 5, 85)}%\n" +
                $"是否触发互联网Meme传播：{releaseMemeViral}；Meme潜力：{releaseMemePotential:0.00}\n" +
                (releaseMemeViral
                    ? "这首歌因为意义不明但容易记住的唱词意外传播；评论可以困惑、玩梗或承认上头，不能假装歌曲本身因此变专业。\n"
                    : "") +
                $"演唱状态：{takeSummary}\n" +
                $"允许引用歌词证据：{lyricEvidenceAllowed}\n" +
                $"可用的实际唱词证据：{(lyricEvidenceAllowed ? safeLyrics : "没有，禁止猜测")}\n" +
                $"严格只输出{expectedAiLines}行，不要输出任何其他内容。";
        }

        var requestData = new OllamaRequest
        {
            prompt = prompt,
            options = new OllamaOptions
            {
                temperature = .94f,
                num_predict = Mathf.Clamp(100 + expectedAiLines * 38, 160, 360)
            }
        };
        using (var request = CreateOllamaRequest(requestData, 30))
        {
            yield return request.SendWebRequest();
            if (generation != releaseGeneration) yield break;

            if (request.result != UnityWebRequest.Result.Success)
            {
                FillOfflineCommentsToTarget(takeKind);
                aiGenerating = false;
                aiCommentStatus = request.error != null && request.error.Contains("timed out")
                    ? "网友还在路上 · 已使用离线评论包"
                    : "未连接 Ollama · 已使用离线评论包";
                yield break;
            }

            OllamaResponse response;
            try
            {
                response = JsonUtility.FromJson<OllamaResponse>(request.downloadHandler.text);
            }
            catch
            {
                response = null;
            }
            var lines = CleanAiLines(response != null ? response.response : "",
                Mathf.Max(1, expectedAiLines), 120);
            if (lines.Count == 0)
            {
                FillOfflineCommentsToTarget(takeKind);
                aiGenerating = false;
                aiCommentStatus = "网友本轮保持沉默 · 评论区认为这也是态度";
                yield break;
            }

            if (releaseBossReviewUsesAi)
            {
                var bossLineIndex = lines.FindIndex(line =>
                    line.StartsWith("BOSS|", StringComparison.OrdinalIgnoreCase) ||
                    line.StartsWith("BOSS｜", StringComparison.OrdinalIgnoreCase) ||
                    line.StartsWith("BOSS:", StringComparison.OrdinalIgnoreCase) ||
                    line.StartsWith("BOSS：", StringComparison.OrdinalIgnoreCase));
                if (bossLineIndex >= 0)
                {
                    var bossLine = lines[bossLineIndex];
                    var separator = bossLine.IndexOfAny(new[] { '|', '｜', ':', '：' });
                    var generatedBossReview = separator >= 0
                        ? bossLine.Substring(separator + 1).Trim()
                        : "";
                    if (generatedBossReview.Length >= 8 &&
                        IsProfessionalBossReview(generatedBossReview) &&
                        (UsesEnglishContent() ||
                         !LooksLikeEnglishComment(generatedBossReview)))
                        releaseBossReview = generatedBossReview.Length > 180
                            ? generatedBossReview.Substring(0, 180)
                            : generatedBossReview;
                    lines.RemoveAt(bossLineIndex);
                }
                else if (lines.Count > releaseAiCommentSlots)
                {
                    // The model produced five lines but ignored the required
                    // prefix. Keep the fixed boss fallback and discard the
                    // untrusted first line rather than showing it as a fan.
                    lines.RemoveAt(0);
                }
            }
            if (briefIndex >= 0 && briefIndex < completedTasks.Length &&
                completedTasks[briefIndex])
                completedTaskBossComments[briefIndex] = releaseBossReview;
            if (lines.Count > releaseAiCommentSlots)
                lines.RemoveRange(releaseAiCommentSlots,
                    lines.Count - releaseAiCommentSlots);

            aiCommentStatus = "评论正在涌入……";
            foreach (var rawLine in lines)
            {
                if (generation != releaseGeneration) yield break;
                yield return new WaitForSecondsRealtime(.7f);
                if (TryParsePersonaComment(rawLine, out var author,
                        out var persona, out var comment))
                {
                    var praise = UnityEngine.Random.value < ReleasePraiseChance();
                    author = ResolveCommentAuthor(author, persona, liveComments.Count);
                    if ((!UsesEnglishContent() && LooksLikeEnglishComment(comment)) ||
                        !IsNaturalAudienceComment(comment))
                        comment = BuildPersonaComment(author, persona,
                            praise, takeKind);
                    AddReleaseComment(author, persona, comment);
                }
                else
                {
                    var praise = UnityEngine.Random.value < ReleasePraiseChance();
                    var fallbackPersona = praise
                        ? CommentPersona.Fan : CommentPersona.Hater;
                    var fallbackAuthor = PickCommentAuthor(
                        fallbackPersona, liveComments.Count);
                    AddReleaseComment(fallbackAuthor, fallbackPersona,
                        BuildPersonaComment(fallbackAuthor, fallbackPersona,
                            praise, takeKind));
                }
                commentsScroll.y = 100000f;
            }
            FillOfflineCommentsToTarget(takeKind);
            aiGenerating = false;
            aiCommentStatus = $"评论区已加载 {liveComments.Count} 条 · 录音未发送";
        }
    }

    private static UnityWebRequest CreateOllamaRequest(OllamaRequest data, int timeoutSeconds)
    {
        var ollamaUrl = Environment.GetEnvironmentVariable("SHOW_ME_THE_RAP_OLLAMA_URL");
        if (string.IsNullOrWhiteSpace(ollamaUrl))
        {
            var bundledOllama = ResolveBundledOllamaExecutable();
            ollamaUrl = File.Exists(bundledOllama)
                ? "http://127.0.0.1:11435/api/generate"
                : "http://127.0.0.1:11434/api/generate";
        }
        var request = new UnityWebRequest(ollamaUrl, "POST");
        var bytes = Encoding.UTF8.GetBytes(JsonUtility.ToJson(data));
        request.uploadHandler = new UploadHandlerRaw(bytes);
        request.downloadHandler = new DownloadHandlerBuffer();
        request.SetRequestHeader("Content-Type", "application/json");
        request.timeout = timeoutSeconds;
        return request;
    }

    private static string ResolveBundledOllamaExecutable()
    {
        var directory = Path.Combine(BundledAiRoot(), "Ollama");
        var candidates = new[]
        {
            Path.Combine(directory, "ollama.exe"),
            Path.Combine(directory, "ollama")
        };
        foreach (var candidate in candidates)
            if (File.Exists(candidate))
                return candidate;
        return candidates[0];
    }

    private static List<string> CleanAiLines(string raw, int maxLines = 4, int maxLength = 48)
    {
        var result = new List<string>();
        if (string.IsNullOrWhiteSpace(raw)) return result;
        raw = raw.Replace("<think>", "").Replace("</think>", "");
        var lines = raw.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
        foreach (var original in lines)
        {
            var line = original.Trim().Trim('"', '“', '”', '\'', ' ');
            line = line.TrimStart('-', '•', '*', ' ');
            if (line.Length > 2 && char.IsDigit(line[0]) && (line[1] == '.' || line[1] == '、'))
                line = line.Substring(2).Trim();
            if (line.Length < 2 || line.StartsWith("Thinking", StringComparison.OrdinalIgnoreCase))
                continue;
            if (line.Length > maxLength) line = line.Substring(0, maxLength);
            result.Add(line);
            if (result.Count == maxLines) break;
        }
        return result;
    }

    private static bool LooksLikeEnglishComment(string value)
    {
        if (string.IsNullOrWhiteSpace(value)) return false;
        var latinLetters = 0;
        var cjkCharacters = 0;
        foreach (var character in value)
        {
            if (character >= 'A' && character <= 'Z' ||
                character >= 'a' && character <= 'z')
                latinLetters++;
            else if (character >= 0x3400 && character <= 0x9fff)
                cjkCharacters++;
        }
        // Allow handles and common rap terms inside Chinese sentences, but
        // reject a full English response from a model that ignored language.
        return cjkCharacters == 0 && latinLetters >= 8;
    }

    private string MixStatus()
    {
        if (mixProgress < .25f) return "检测设备延迟……";
        if (mixProgress < .52f) return "把明显抢拍的句子推回节奏……";
        if (mixProgress < .78f) return autoToneEnabled && autoToneUnlocked
            ? "AUTO TUNE：把人声音高吸附到当前 Beat 调性……"
            : "压缩人声，给808让出一点生存空间……";
        if (mixProgress < 1f) return "母带处理中，正在说服它像一首歌……";
        return autoToneEnabled && autoToneUnlocked
            ? "节奏扶正 ✓　AUTO TUNE ✓　低音保护 ✓　人格保留 41%"
            : "节奏扶正 ✓　人声增亮 ✓　低音保护 ✓　人格保留 67%";
    }

    private void GenerateRelease()
    {
        FinalizeVocalPerformanceScores();
        var evaluatedLyrics = !string.IsNullOrWhiteSpace(transcribedLyrics) ? transcribedLyrics : lyrics ?? "";
        var takeKind = AnalyzeVocalTake(out _, out _);

        // --- Voice quality multiplier ---
        // Real recording with clean delivery earns full credit.
        // Mumbling, silent takes, or simulated takes are penalised.
        var qualityMultiplier = takeKind switch
        {
            VocalTakeKind.Performed  => 1.00f,
            VocalTakeKind.Unscripted => 0.85f,
            VocalTakeKind.Fragmented => 0.70f,
            VocalTakeKind.Quiet      => 0.65f,
            VocalTakeKind.Simulated  => 0.55f,
            VocalTakeKind.Silent     => 0.45f,
            _                        => 0.35f  // Missing
        };

        // --- Vocal contribution ---
        // Delivery metrics update live. Keyword and the final phonetic rhyme
        // analysis are applied only after the full local transcript is ready.
        var flowContribution = flowScore * 0.42f;  // 0 – 42

        var keywordBonus = KeywordMatched(evaluatedLyrics, CurrentKeyword()) ? 3f : 0f;
        // Longer lyrics still help, but the ceiling is lower and it takes
        // more text to reach it so mumbling isn't over-rewarded.
        var lengthBonus = Mathf.Clamp(evaluatedLyrics.Length / 10f, 3f, 15f);
        var beatBonus = beatIndex * 2f;               // 0 – 14
        var gearBonus = gearEquipped[2] ? 3f : 0f;    // 匪帮头巾

        var raw = 20f + flowContribution + keywordBonus + lengthBonus + beatBonus + gearBonus;
        rating = Mathf.Clamp(Mathf.RoundToInt(raw * qualityMultiplier), 20, 100);

        plays = 620 + rating * rating + (briefIndex + 1) * 731;
        if (gearEquipped[0]) plays = Mathf.RoundToInt(plays * 1.08f);
        EvaluateMemeSpread(evaluatedLyrics);
        if (releaseMemeViral)
        {
            releaseMemeBonusPlays = Mathf.RoundToInt(
                plays * UnityEngine.Random.Range(1.8f, 5.4f));
            plays += releaseMemeBonusPlays;
        }
        releaseIncome = Mathf.Max(38, plays / 23);
        if (gearEquipped[1]) releaseIncome = Mathf.RoundToInt(releaseIncome * 1.12f);
        releaseFanGain = Mathf.Max(4, plays / 420);
        releaseLabelGain = Mathf.Max(4, rating / 8);
        producerCollabReleased = producerCollabActive;
        producerCollabSucceeded = producerCollabReleased &&
                                  beatIndex == ProducerCollabBeatIndex &&
                                  rating >= 58;
        if (producerCollabReleased)
        {
            releaseFanGain += producerCollabSucceeded ? 12 : 2;
            releaseLabelGain += producerCollabSucceeded ? 3 : 0;
            if (producerCollabSucceeded) releaseIncome += 120;
            producerCollabActive = false;
        }
        cash += releaseIncome;
        fans += releaseFanGain;
        labelHealth = Mathf.Clamp(labelHealth + releaseLabelGain, 0, 100);
        daysLeft = Mathf.Max(0, daysLeft - 1);
        // Pick once per release so the boss does not change their mind every
        // time Unity repaints the result screen.
        releaseBossReview = PickBossReview();
        releaseBossReviewUsesAi = localAiEnabled && UnityEngine.Random.value < .5f;
        StoreTaskArchiveSnapshot();
        BeginReleaseSequence();
    }

    private void StoreTaskArchiveSnapshot()
    {
        if (freeSessionMode || briefIndex < 0 ||
            briefIndex >= completedTasks.Length || briefIndex >= briefs.Length)
            return;
        completedTasks[briefIndex] = true;
        completedTaskScores[briefIndex] = rating;
        completedTaskVocalScores[briefIndex] = ReleaseRecordingScore();
        completedTaskBeatScores[briefIndex] = ReleaseBeatScore();
        completedTaskGrades[briefIndex] = ReleaseGrade();
        completedTaskBossComments[briefIndex] = releaseBossReview;
        completedTaskAudienceComments[briefIndex] = "";
        completedTaskAttempts[briefIndex]++;
    }

    private void EvaluateMemeSpread(string evaluatedLyrics)
    {
        releaseMemeViral = false;
        releaseMemeBonusPlays = 0;
        releaseMemePotential = 0f;

        // Meme virality is tied to words that were actually recognized from a
        // take. A strange draft in the notebook cannot go viral by itself.
        if (string.IsNullOrWhiteSpace(transcribedLyrics) ||
            evaluatedLyrics == null || evaluatedLyrics.Length < 18)
            return;
        var takeKind = AnalyzeVocalTake(out _, out _);
        if (takeKind == VocalTakeKind.Missing ||
            takeKind == VocalTakeKind.Silent ||
            takeKind == VocalTakeKind.Fragmented ||
            takeKind == VocalTakeKind.Simulated)
            return;

        releaseMemePotential = CalculateMemePotential(evaluatedLyrics);
        if (releaseMemePotential < .38f) return;
        var chance = Mathf.Lerp(.16f, .58f,
            Mathf.InverseLerp(.38f, .82f, releaseMemePotential));
        releaseMemeViral = UnityEngine.Random.value < chance;
    }

    private float CalculateMemePotential(string source)
    {
        var lines = source.ToLowerInvariant().Split(
            new[] { '\r', '\n', '。', '！', '？', '!', '?' },
            StringSplitOptions.RemoveEmptyEntries);
        var normalizedLines = new HashSet<string>();
        var shortLines = 0;
        foreach (var rawLine in lines)
        {
            var normalized = NormalizeLyricFragment(rawLine);
            if (normalized.Length == 0) continue;
            normalizedLines.Add(normalized);
            if (normalized.Length <= 5) shortLines++;
        }
        var duplicateLineRatio = lines.Length > 1
            ? 1f - normalizedLines.Count / (float)lines.Length
            : 0f;
        var fragmentRatio = lines.Length > 0
            ? shortLines / (float)lines.Length
            : 0f;

        var tokens = ExtractMemeTokens(source.ToLowerInvariant());
        if (tokens.Count < 4) return 0f;
        var counts = new Dictionary<string, int>();
        var fillerCount = 0;
        var strangeCount = 0;
        var fillers = new HashSet<string>
        {
            "yeah", "ayy", "ay", "uh", "huh", "skrrt", "what", "okay",
            "blah", "la", "na", "da", "yo", "啊", "哈", "啦", "呃", "哦", "哟", "嘿"
        };
        foreach (var token in tokens)
        {
            if (!counts.ContainsKey(token)) counts[token] = 0;
            counts[token]++;
            if (fillers.Contains(token)) fillerCount++;
            if (IsStrangeEnglishToken(token)) strangeCount++;
        }
        var highestRepeat = 0;
        foreach (var count in counts.Values)
            highestRepeat = Mathf.Max(highestRepeat, count);
        var repeatRatio = highestRepeat / (float)tokens.Count;
        var fillerRatio = fillerCount / (float)tokens.Count;
        var strangeRatio = strangeCount / (float)tokens.Count;
        var disconnectedBonus =
            !KeywordMatched(source, CurrentKeyword()) ? .08f : 0f;
        if (vocalContentMode == 2 && disconnectedBonus > 0f)
            disconnectedBonus += .10f;

        return Mathf.Clamp01(
            repeatRatio * .72f +
            duplicateLineRatio * .42f +
            fragmentRatio * .20f +
            fillerRatio * .52f +
            strangeRatio * .45f +
            disconnectedBonus);
    }

    private static string NormalizeLyricFragment(string value)
    {
        var builder = new StringBuilder();
        foreach (var character in value)
            if (char.IsLetterOrDigit(character))
                builder.Append(char.ToLowerInvariant(character));
        return builder.ToString();
    }

    private static List<string> ExtractMemeTokens(string source)
    {
        var tokens = new List<string>();
        var word = new StringBuilder();
        var cjkRun = new StringBuilder();
        Action flushWord = () =>
        {
            if (word.Length > 0)
            {
                tokens.Add(word.ToString());
                word.Length = 0;
            }
        };
        Action flushCjk = () =>
        {
            if (cjkRun.Length == 1)
                tokens.Add(cjkRun.ToString());
            else
                for (var index = 0; index < cjkRun.Length - 1; index++)
                    tokens.Add(cjkRun.ToString(index, 2));
            cjkRun.Length = 0;
        };
        foreach (var character in source)
        {
            var cjk = character >= 0x4e00 && character <= 0x9fff;
            if (cjk)
            {
                flushWord();
                cjkRun.Append(character);
            }
            else if (character <= 127 && char.IsLetterOrDigit(character))
            {
                flushCjk();
                word.Append(char.ToLowerInvariant(character));
            }
            else
            {
                flushWord();
                flushCjk();
            }
        }
        flushWord();
        flushCjk();
        return tokens;
    }

    private static bool IsStrangeEnglishToken(string token)
    {
        if (string.IsNullOrEmpty(token) || token.Length < 5) return false;
        var hasAsciiLetter = false;
        var hasVowel = false;
        foreach (var character in token)
        {
            if (character < 'a' || character > 'z') continue;
            hasAsciiLetter = true;
            if ("aeiouy".IndexOf(character) >= 0) hasVowel = true;
        }
        return hasAsciiLetter && !hasVowel || token.Length >= 16;
    }

    private string RatingName()
    {
        if (rating >= 88) return "S · 封面上锁";
        if (rating >= 75) return "A · 立刻发行";
        if (rating >= 58) return "B · 有点东西";
        if (rating >= 35) return "C · 黑红候选";
        return "D · 烂得具体";
    }

    private string PickBossReview()
    {
        return UsesEnglishContent()
            ? BuildProfessionalBossReviewEnglish()
            : BuildProfessionalBossReview();
    }

    private string BuildProfessionalBossReview()
    {
        var takeKind = AnalyzeVocalTake(out _, out _);
        var recordingScore = ReleaseRecordingScore();
        var beatScore = ReleaseBeatScore();
        var lyricEvidenceAvailable = !string.IsNullOrWhiteSpace(transcribedLyrics) ||
                                     takeKind == VocalTakeKind.Quiet ||
                                     takeKind == VocalTakeKind.Performed && vocalContentMode == 1;
        string songReview;
        if (!lyricEvidenceAvailable)
            songReview = beatScore >= 70
                ? "Beat的骨架是立住了，但人声糊得像隔着一堵墙交稿"
                : "人声没留下足够证据，鼓和低频也没替你把场面撑起来";
        else if (recordingScore >= 75 && beatScore >= 75 && flowRhymeHits > 0)
            songReview = "词有回收，Flow也咬住了鼓点，整首歌终于不是Beat一个人在上班";
        else if (recordingScore < 50)
            songReview = "词里有东西，但每一句都还在追拍子，Beat给你的空间也被你自己堵住了";
        else if (beatScore < 58)
            songReview = "Flow勉强站住了，歌词也有几个点，可鼓和低频挤得像在一间小屋里打架";
        else if (flowRhymeHits == 0)
            songReview = "人声和Beat算是走到了一起，可歌词每次刚要落地就又飘走了";
        else if (recordingScore >= 72)
            songReview = "几处押韵接得挺顺，Flow也没掉出鼓点，只是副歌还差一句能把人留下来";
        else
            songReview = "Beat把路铺好了，歌词也不是空的，但你的Flow一路走得像刚拿到地址";
        return $"{songReview}。{BossComedyTag()}";
    }

    private string BuildProfessionalBossReviewEnglish()
    {
        var takeKind = AnalyzeVocalTake(out _, out _);
        var recordingScore = ReleaseRecordingScore();
        var beatScore = ReleaseBeatScore();
        var lyricEvidenceAvailable = !string.IsNullOrWhiteSpace(transcribedLyrics) ||
                                     takeKind == VocalTakeKind.Quiet ||
                                     takeKind == VocalTakeKind.Performed && vocalContentMode == 1;
        string songReview;
        if (!lyricEvidenceAvailable)
            songReview = beatScore >= 70
                ? "The beat has a backbone, but the vocal sounds like it was submitted through a wall"
                : "The vocal left no evidence and the low end failed to provide an alibi";
        else if (recordingScore >= 75 && beatScore >= 75 && flowRhymeHits > 0)
            songReview = "The bars connect and the flow locks into the drums, so the beat finally isn't working alone";
        else if (recordingScore < 50)
            songReview = "There are ideas in the bars, but every line is chasing the pocket and blocking the beat's breathing room";
        else if (beatScore < 58)
            songReview = "The flow is standing and a few bars land, but the drums and low end are fighting in a tiny room";
        else if (flowRhymeHits == 0)
            songReview = "The vocal and beat found each other, but every bar floats away right before the payoff";
        else if (recordingScore >= 72)
            songReview = "The rhyme links move cleanly and the flow stays with the drums, but the hook still needs one line that sticks";
        else
            songReview = "The beat paved the road and the lyrics aren't empty, but your flow sounds like it just got the address";
        return $"{songReview}. {BossComedyTagEnglish()}";
    }

    private string BossComedyTag()
    {
        string[] pool;
        switch (ReleaseGrade())
        {
            case "S":
                pool = new[]
                {
                    "所以你以前难听都是装的？",
                    "先把门锁上，别让隔壁厂牌听见。",
                    "这次先不卖麦克风了。"
                };
                break;
            case "A":
            case "B":
                pool = new[]
                {
                    "早这么唱，麦克风就不用拿去抵债。",
                    "财务听完决定再续一天电费。",
                    "差点就像个正经厂牌了。"
                };
                break;
            default:
                pool = new[]
                {
                    "发行浪费带宽，不发行浪费硬盘。",
                    "你的勇气比你的拍子稳定。",
                    "混音师做完已经离开人间。",
                    "黑粉循环也算播放量，发吧。"
                };
                break;
        }
        return pool[Mathf.Abs(releaseGeneration + briefIndex + rating) % pool.Length];
    }

    private string BossComedyTagEnglish()
    {
        string[] pool;
        switch (ReleaseGrade())
        {
            case "S":
                pool = new[]
                {
                    "So you were pretending to suck before?",
                    "Lock the door before another label hears this.",
                    "Fine, we keep the microphone."
                };
                break;
            case "A":
            case "B":
                pool = new[]
                {
                    "The microphone survives another day.",
                    "Finance just approved one more day of electricity.",
                    "We almost look like a real label."
                };
                break;
            default:
                pool = new[]
                {
                    "Releasing wastes bandwidth; keeping it wastes storage.",
                    "Your courage is tighter than your timing.",
                    "The mix engineer has left the mortal plane.",
                    "Hate-listens still count. Release it."
                };
                break;
        }
        return pool[Mathf.Abs(releaseGeneration + briefIndex + rating) % pool.Length];
    }

    private static bool IsProfessionalBossReview(string review)
    {
        if (string.IsNullOrWhiteSpace(review)) return false;
        var lower = review.ToLowerInvariant();
        var mentionsLyrics = lower.Contains("lyric") || lower.Contains("bar") ||
                             review.Contains("歌词") || review.Contains("押韵") ||
                             review.Contains("唱词") || review.Contains("词");
        var mentionsFlow = lower.Contains("flow") || lower.Contains("pocket") ||
                           review.Contains("踩拍") || review.Contains("节奏");
        var mentionsBeat = lower.Contains("beat") || lower.Contains("kick") ||
                           lower.Contains("808") || review.Contains("鼓") ||
                           review.Contains("低频");
        var usesReportLabel = lower.Contains("boss note") ||
                              lower.Contains("summary") ||
                              lower.Contains("extra note") ||
                              lower.Contains("advice") ||
                              review.Contains("老板补充") ||
                              review.Contains("总结") ||
                              review.Contains("额外评价") ||
                              review.Contains("建议");
        var firstSentenceBreak = review.IndexOfAny(
            new[] { '.', '!', '?', '。', '！', '？' });
        var hasNaturalComedyFollowup = firstSentenceBreak >= 0 &&
                                       firstSentenceBreak < review.Length - 4;
        var mentionedAreas = (mentionsLyrics ? 1 : 0) +
                             (mentionsFlow ? 1 : 0) +
                             (mentionsBeat ? 1 : 0);
        var readsLikeScorecard = review.Contains("歌词：") ||
                                 lower.Contains("lyrics:") ||
                                 lower.Contains("/100") ||
                                 review.Contains("分，") ||
                                 review.Contains("分；") ||
                                 CountCharacter(review, ';') +
                                 CountCharacter(review, '；') >= 2;
        return mentionedAreas >= 2 && hasNaturalComedyFollowup &&
               !usesReportLabel && !readsLikeScorecard;
    }

    private static int CountCharacter(string value, char target)
    {
        var count = 0;
        foreach (var character in value)
            if (character == target)
                count++;
        return count;
    }

    private string[] BossReviewPoolForGrade()
    {
        if (!UsesEnglishContent())
        {
            switch (ReleaseGrade())
            {
                case "S":
                    return new[]
                    {
                        "所以你以前难听都是装的？",
                        "先把门锁上，别让别的厂牌听见。"
                    };
                case "A":
                case "B":
                    return new[]
                    {
                        "早这么唱，我们现在还能剩两支麦克风。",
                        "看来酒和烟偶尔真的能帮助说唱。"
                    };
                case "C":
                case "D":
                    return new[]
                    {
                        "发行浪费带宽，不发行浪费硬盘。",
                        "行吧，黑粉循环也算播放量。",
                        "我需要一双从没听过这首歌的耳朵。",
                        "你有勇气唱，我没勇气听。",
                        "混音师做完这首以后离开了人间。",
                        "我昨天就该把麦克风寄走。",
                        "我花了几个小时求粉丝先别取关。",
                        "等一下，你到底是谁？为什么用UNDERGO的名字发歌？"
                    };
                default:
                    return new[] { "我昨天就该把麦克风寄走。" };
            }
        }
        switch (ReleaseGrade())
        {
            case "S":
                return new[]
                {
                    "Kendrick Llama, get out of this man's body.",
                    "So you were just pretending to suck before?"
                };
            case "A":
            case "B":
                return new[]
                {
                    "If you'd rapped like this sooner, we'd still have two microphones.",
                    "Looks like booze and cigarettes do help with rap after all."
                };
            case "C":
            case "D":
                return new[]
                {
                    "Releasing this wastes bandwidth. Keeping it wastes storage.",
                    "Fine. Hate-listens still count as streams.",
                    "I need a pair of ears that have never heard this song.",
                    "You had the guts to rap this. I didn't have the guts to listen.",
                    "The mix engineer finished this and left the mortal plane.",
                    "I should've shipped the microphone yesterday.",
                    "I spent hours begging our fans not to unfollow us.",
                    "Wait, who even are you? Why are you releasing music under UNDERGO's name?"
                };
            default:
                return new[] { "I should've shipped the microphone yesterday." };
        }
    }

    private string SuggestedLyrics()
    {
        if (specialDissActive)
            return UsesEnglishContent()
                ? "Limited chain, wholesale tag on the back\nNorthside legend with a southside address on the map\nNever takes ads unless the insoles pay the stack\nDon't mute the mic, Xiao Hao, it's your turn to answer back"
                : "链子说限量 包装写着批发\n北区的传说穿着南区校花\n广告从不接 除非鞋垫加价\n小豪别关麦 轮到你回答";
        return UsesEnglishContent()
            ? suggestedVersesEnglish[briefIndex]
            : suggestedVerses[briefIndex];
    }

    private void SyncKnownDraftToLanguage()
    {
        if (string.IsNullOrWhiteSpace(lyrics) || specialDissActive)
            return;
        for (var index = 0; index < suggestedVerses.Length; index++)
        {
            if (UsesEnglishContent() &&
                string.Equals(lyrics, suggestedVerses[index],
                    StringComparison.Ordinal))
            {
                lyrics = suggestedVersesEnglish[index];
                return;
            }
            if (!UsesEnglishContent() &&
                string.Equals(lyrics, suggestedVersesEnglish[index],
                    StringComparison.Ordinal))
            {
                lyrics = suggestedVerses[index];
                return;
            }
        }
    }

    private string CurrentKeyword()
    {
        if (specialDissActive)
            return UsesEnglishContent() ? "wholesale chain" : DissKeyword;
        return UsesEnglishContent()
            ? keywordsEnglish[briefIndex]
            : keywords[briefIndex];
    }

    private string CurrentBriefTitle()
    {
        return specialDissActive
            ? $"DISS PROGRAM：VS. {DissOpponent}"
            : BriefTitleAt(briefIndex);
    }

    private string CurrentBriefMood()
    {
        if (specialDissActive)
            return SettingsText("节目效果 / 有律师在场",
                "SHOW BUSINESS / LAWYER PRESENT");
        return UsesEnglishContent()
            ? briefMoodsEnglish[briefIndex]
            : briefMoods[briefIndex];
    }

    private string CurrentBriefDescription()
    {
        if (specialDissActive)
            return SettingsText(
                $"使用节目组 Beat，根据档案回击 {DissOpponent}。",
                $"USE THE PROGRAM BEAT AND THE DOSSIER TO ANSWER {DissOpponent}.");
        return BriefDescriptionAt(briefIndex);
    }

    private string BriefTitleAt(int index)
    {
        index = Mathf.Clamp(index, 0, briefTitles.Length - 1);
        return UsesEnglishContent()
            ? briefTitlesEnglish[index]
            : briefTitles[index];
    }

    private string BriefDescriptionAt(int index)
    {
        index = Mathf.Clamp(index, 0, briefs.Length - 1);
        return UsesEnglishContent()
            ? briefsEnglish[index]
            : briefs[index];
    }

    private void SelectBeat(int index, bool playPreview = true)
    {
        beatIndex = index;
        if (beatSource == null) return;
        if (beatClips[index] == null)
            beatClips[index] = CreateBeat(beatBpms[index], index, pattern);
        beatSource.clip = beatClips[index];
        if (playPreview)
        {
            beatSource.Play();
            status = $"正在试听：{beatNames[index]} · {beatBpms[index]} BPM";
        }
        else
        {
            beatSource.Stop();
            beatSource.time = 0f;
        }
    }

    private void LoadRealDrumKit()
    {
        kitKick = LoadMonoSample("Audio/Kits/CC0Indigo/Kick");
        kitSnare = LoadMonoSample("Audio/Kits/CC0Indigo/Snare");
        kitHat = LoadMonoSample("Audio/Kits/CC0Indigo/Hat");
        kit808 = LoadMonoSample("Audio/Kits/CC0Indigo/808");
        kitBass = LoadMonoSample("Audio/Kits/CC0Indigo/Bass");
        styleKicks = LoadStyleSamples(new[]
        {
            "bd_808", "bd_boom", "bd_fat", "bd_tek", "bd_haus", "bd_boom", "bd_tek"
        });
        styleSnares = LoadStyleSamples(new[]
        {
            "elec_hi_snare", "drum_snare_hard", "elec_filt_snare", "sn_dub",
            "sn_zome", "glitch_perc3", "elec_hi_snare"
        });
        styleHats = LoadStyleSamples(new[]
        {
            "drum_cymbal_closed", "drum_cymbal_closed", "elec_cymbal",
            "elec_cymbal", "drum_cymbal_closed", "glitch_robot1", "elec_cymbal"
        });
        styleAccents = LoadStyleSamples(new[]
        {
            "elec_chime", "elec_twang", "elec_chime", "glitch_perc3",
            "elec_twang", "glitch_robot1", "elec_chime"
        });
        styleBassSamples = LoadStyleSamples(new[]
        {
            "bass_hard_c", "bass_voxy_c", "bass_trance_c", "bass_hard_c",
            "bass_voxy_c", "bass_hard_c", "bass_trance_c"
        });
        electricPianoWave = LoadMonoSample("Audio/Kits/SamplePi/Instruments/epiano");
        acousticGuitarWave = LoadMonoSample("Audio/Kits/SamplePi/Instruments/aguitar");
        uprightPianoSamples = LoadSampleBank("Audio/Instruments/VCSLKnightPiano",
            new[] { "Cs3", "Ds3", "F3", "G3", "A3" });
        greenGuitarSamples = LoadSampleBank("Audio/Instruments/KaroryferGreenGuitar",
            new[] { "E3", "F3", "Gb3", "G3", "Ab3" });
        hulusiWave = LoadMonoSample("Audio/Kits/SamplePi/Instruments/flute");
        neonDustWave = LoadMonoSample("Audio/Kits/UserAI/NeonDustOneShot");
        neonDustLoop = LoadMonoSample("Audio/Kits/UserAI/NeonDustReferenceLoop");
        neonDustPitchLoops = new float[5][];
        for (var pitch = 0; pitch < neonDustPitchLoops.Length; pitch++)
            neonDustPitchLoops[pitch] = LoadMonoSample($"Audio/Kits/UserAI/NeonDustPitch{pitch}");
        realKitLoaded = kitKick != null && kitSnare != null && kitHat != null && kit808 != null;
    }

    private static float[][] LoadStyleSamples(string[] names)
    {
        var samples = new float[names.Length][];
        for (var i = 0; i < names.Length; i++)
            samples[i] = LoadMonoSample($"Audio/Kits/SamplePi/{names[i]}");
        return samples;
    }

    private static float[][] LoadSampleBank(string resourceDirectory, string[] noteNames)
    {
        var samples = new float[noteNames.Length][];
        for (var i = 0; i < noteNames.Length; i++)
            samples[i] = LoadMonoSample($"{resourceDirectory}/{noteNames[i]}");
        return samples;
    }

    private static float[] StyleSample(float[][] samples, int style, float[] fallback)
    {
        return samples != null && style >= 0 && style < samples.Length && samples[style] != null
            ? samples[style]
            : fallback;
    }

    private static float[] LoadMonoSample(string resourcePath)
    {
        var clip = Resources.Load<AudioClip>(resourcePath);
        if (clip == null || !clip.LoadAudioData()) return null;
        var interleaved = new float[clip.samples * clip.channels];
        if (!clip.GetData(interleaved, 0)) return null;
        var mono = new float[clip.samples];
        for (var sample = 0; sample < clip.samples; sample++)
        {
            var sum = 0f;
            for (var channel = 0; channel < clip.channels; channel++)
                sum += interleaved[sample * clip.channels + channel];
            mono[sample] = sum / clip.channels;
        }
        return mono;
    }

    private void ResetRun()
    {
        var completedTutorial = tutorialRunActive;
        lyricsGeneration++;
        lyricsAiGenerating = false;
        if (completedTutorial)
        {
            firstSongTutorialComplete = true;
            PlayerPrefs.SetInt(TutorialCompletePreference, 1);
            PlayerPrefs.Save();
        }
        tutorialRunActive = false;
        tutorialBeatEdited = false;
        tutorialMelodyTabOpened = false;
        tutorialMelodyAdded = false;
        tutorialBeatPreviewed = false;
        tutorialLyricsGenerated = false;
        tutorialTakePreviewed = false;
        tutorialReleaseCommentsAcknowledged = false;
        isRecording = false;
        isArmingRecording = false;
        StopMicrophoneInput();
        CancelLiveTranscription(true);
        releaseGeneration++;
        aiGenerating = false;
        liveComments.Clear();
        liveCommentAuthors.Clear();
        liveCommentPersonas.Clear();
        releaseCommentFirstVisible = 0;
        releaseAiCommentSlots = 0;
        releaseMemeViral = false;
        releaseMemeBonusPlays = 0;
        releaseMemePotential = 0f;
        releaseBossReview = "";
        releaseBossReviewUsesAi = false;
        producerCollabReleased = false;
        producerCollabSucceeded = false;
        releaseSequenceStartedAt = -100f;
        releaseSequenceCueMask = 0;
        releaseVisibleCommentCount = 0;
        releaseNextCommentRevealAt = 0f;
        releaseNextCountTickAt = 0f;
        releaseCommentPopUntil = 0f;
        aiCommentStatus = localAiEnabled ? "厂牌舆情组待机" : "厂牌舆情组已下班";
        stage = Stage.Brief;
        freeSessionMode = false;
        taskUnread = true;
        contactsUnread = true;
        phoneOpen = false;
        settingsOpen = false;
        storeOpen = false;
        briefIndex = (briefIndex + 1) % briefs.Length;
        lyrics = SuggestedLyrics();
        vocalClip = null;
        vocalIsFallback = false;
        quietModeTake = false;
        vocalContentMode = 0;
        transcriptionUsesLyricGuide = true;
        isTranscribing = false;
        transcribedLyrics = "";
        liveTranscript = "";
        liveConfirmedTranscript = "";
        liveTentativeTranscript = "";
        livePreviousHypothesis = "";
        lyricEditorFirstLine = 0;
        transcriptViewportStart = 0;
        transcriptViewportTotalRows = 0;
        transcriptViewportFollowsLatest = true;
        transcriptionStatus = "尚未分析实际唱词";
        autoToneClip = null;
        vocalSource.Stop();
        mixProgress = 0f;
        isMixing = false;
        vocalTimingOffset = -.08f;
        SelectBeat(beatIndex, false);
        QueueCareerEvent();
        specialDissActive = false;
        status = careerEventPending
            ? completedTutorial
                ? SettingsText("教程完成 · 一位制作人刚刚发来了合作邀请",
                    "TUTORIAL COMPLETE // A PRODUCER JUST SENT A COLLAB OFFER")
                : SettingsText("手机正在震动 · 收到新的生涯事件",
                    "PHONE BUZZING // NEW CAREER EVENT")
            : completedTutorial
                ? SettingsText("新手任务完成 · 更多联系人和委托已经开放",
                    "TUTORIAL COMPLETE // MORE CONTACTS AND JOBS UNLOCKED")
                : "新委托已送达。职业生涯暂时没有结束。";
    }

    private void ApplyStarterPattern()
    {
        ClearPatternAndMelody();
        pattern[0, 0] = pattern[0, 8] = true;
        pattern[1, 4] = pattern[1, 12] = true;
        for (var step = 0; step < 16; step += 2) pattern[2, step] = true;
        SetCuratedMelodyNote(0, 2, 3);
        SetCuratedMelodyNote(6, 3, 2);
        SetCuratedMelodyNote(10, 1, 3);
    }

    private int ThemeBeatIndex()
    {
        if (briefIndex == 2 && soundUnlocked[3]) return 3;
        if (briefIndex == 7 && soundUnlocked[4]) return 4;
        if (briefIndex == 8 && soundUnlocked[3]) return 3;
        return recommendedBeats[briefIndex];
    }

    private void ApplyThemeBeat()
    {
        if (producerCollabActive)
        {
            beatIndex = ProducerCollabBeatIndex;
            ApplyStylePattern(beatIndex);
            RebuildBeat();
            status = $"制作人合作条款：本次只能使用 {beatNames[beatIndex]}";
            return;
        }
        beatIndex = ThemeBeatIndex();
        creativeMoodIndex = 0;
        ApplyStylePattern(beatIndex);
        RebuildBeat();
        status = SettingsText(
            $"主题“{BriefTitleAt(briefIndex)}”已匹配 {beatNames[beatIndex]}",
            $"BRIEF “{BriefTitleAt(briefIndex)}” MATCHED WITH {beatNames[beatIndex]}");
    }

    private string BeatCharacterSummary()
    {
        var drumHits = 0;
        var melodyHits = 0;
        for (var step = 0; step < 16; step++)
        {
            if (pattern[0, step]) drumHits++;
            if (pattern[1, step]) drumHits++;
            if (pattern[2, step]) drumHits++;
            if (pattern[3, step]) melodyHits++;
        }

        if (melodyHits >= 6 && drumHits <= 13) return "旋律很多，像凌晨还没睡";
        if (drumHits >= 18) return "很挤，很急，像欠款短信";
        if (drumHits <= 10) return "留白很多，态度比声音大";
        if (melodyHits <= 1) return "鼓很认真，旋律暂时失联";
        return "能听，也留了一点可疑的个性";
    }

    private void ApplyCreativeMood(int mood)
    {
        ApplyStylePattern(beatIndex);
        if (mood == 1) // 留白
        {
            for (var step = 0; step < 16; step++)
            {
                if (step % 4 != 0) pattern[2, step] = false;
                if (step != 0 && step != 8) pattern[0, step] = false;
                if (step != 0 && step != 8) pattern[3, step] = false;
            }
            trackVolumes[2] = .58f;
            trackVolumes[3] = 1.18f;
        }
        else if (mood == 2) // 压迫
        {
            pattern[0, 3] = pattern[0, 7] = pattern[0, 11] = pattern[0, 15] = true;
            for (var step = 0; step < 16; step += 2) pattern[2, step] = true;
            if (bassTrackUnlocked)
                pattern[4, 0] = pattern[4, 3] = pattern[4, 8] = pattern[4, 11] = true;
            trackVolumes[0] = 1.28f;
            trackVolumes[4] = 1.32f;
        }
        else if (mood == 3) // 梦幻
        {
            Array.Clear(pattern, 0, pattern.Length);
            pattern[0, 0] = pattern[0, 9] = true;
            pattern[1, 4] = pattern[1, 12] = true;
            for (var step = 0; step < 16; step += 4) pattern[2, step] = true;
            pattern[3, 0] = pattern[3, 4] = pattern[3, 7] =
                pattern[3, 10] = pattern[3, 13] = true;
            trackVolumes[2] = .5f;
            trackVolumes[3] = 1.55f;
        }
        else if (mood == 4) // 商业
        {
            Array.Clear(pattern, 0, pattern.Length);
            pattern[0, 0] = pattern[0, 7] = pattern[0, 10] = true;
            pattern[1, 4] = pattern[1, 12] = true;
            for (var step = 0; step < 16; step += 2) pattern[2, step] = true;
            pattern[3, 0] = pattern[3, 4] = pattern[3, 8] = pattern[3, 12] = true;
            if (bassTrackUnlocked)
                pattern[4, 0] = pattern[4, 7] = pattern[4, 10] = true;
            trackVolumes[0] = 1f;
            trackVolumes[1] = .92f;
            trackVolumes[2] = .76f;
            trackVolumes[3] = 1.28f;
        }

        RebuildBeat();
        var moodNames = new[] { "原始", "留白", "压迫", "梦幻", "商业" };
        status = $"制作方向已切换为“{moodNames[mood]}” · 现在随手改两三个格子";
    }

    private void ApplyStylePattern(int style)
    {
        ClearPatternAndMelody();
        if (style == 0) // Trap
        {
            pattern[0, 0] = pattern[0, 6] = pattern[0, 11] = true;
            pattern[1, 8] = true;
            for (var step = 0; step < 16; step += 2) pattern[2, step] = true;
            pattern[2, 15] = true;
            pattern[3, 0] = pattern[3, 7] = pattern[3, 12] = true;
        }
        else if (style == 1) // Boom Bap
        {
            pattern[0, 0] = pattern[0, 7] = pattern[0, 10] = true;
            pattern[1, 4] = pattern[1, 12] = true;
            for (var step = 0; step < 16; step += 2) pattern[2, step] = true;
            pattern[3, 0] = pattern[3, 8] = true;
        }
        else if (style == 2) // PluggnB
        {
            pattern[0, 0] = pattern[0, 9] = true;
            pattern[1, 4] = pattern[1, 12] = true;
            for (var step = 0; step < 16; step += 2) pattern[2, step] = true;
            pattern[2, 15] = true;
            pattern[3, 0] = pattern[3, 4] = pattern[3, 8] = pattern[3, 12] = true;
        }
        else if (style == 3) // UK Drill
        {
            pattern[0, 0] = pattern[0, 3] = pattern[0, 10] = pattern[0, 15] = true;
            pattern[1, 6] = pattern[1, 14] = true;
            pattern[2, 0] = pattern[2, 2] = pattern[2, 5] = pattern[2, 8] =
                pattern[2, 10] = pattern[2, 13] = true;
            pattern[3, 0] = pattern[3, 8] = pattern[3, 11] = true;
        }
        else if (style == 4) // G-Funk
        {
            pattern[0, 0] = pattern[0, 7] = pattern[0, 10] = true;
            pattern[1, 4] = pattern[1, 12] = true;
            for (var step = 0; step < 16; step += 2) pattern[2, step] = true;
            pattern[3, 0] = pattern[3, 4] = pattern[3, 8] = pattern[3, 12] = true;
        }
        else if (style == 5) // Basement Chrome
        {
            pattern[0, 0] = pattern[0, 3] = pattern[0, 7] =
                pattern[0, 10] = pattern[0, 14] = true;
            pattern[1, 4] = pattern[1, 12] = true;
            for (var step = 0; step < 16; step += 2) pattern[2, step] = true;
            pattern[2, 11] = pattern[2, 15] = true;
            pattern[3, 0] = pattern[3, 6] = pattern[3, 11] = true;
        }
        else // Y2K Cyber
        {
            pattern[0, 0] = pattern[0, 6] = pattern[0, 10] = pattern[0, 15] = true;
            pattern[1, 4] = pattern[1, 12] = true;
            pattern[2, 0] = pattern[2, 2] = pattern[2, 4] = pattern[2, 6] =
                pattern[2, 8] = pattern[2, 10] = pattern[2, 12] = pattern[2, 14] = true;
            pattern[3, 0] = pattern[3, 3] = pattern[3, 7] =
                pattern[3, 10] = pattern[3, 14] = true;
        }
        ApplyCuratedMelodyPattern(style);
        if (bassTrackUnlocked)
            ApplyCuratedBassPattern(style);
    }

    private void ClearPatternAndMelody()
    {
        Array.Clear(pattern, 0, pattern.Length);
        Array.Clear(melodyPitches, 0, melodyPitches.Length);
        Array.Clear(melodyLengths, 0, melodyLengths.Length);
        Array.Clear(melodyLaneLengths, 0, melodyLaneLengths.Length);
        for (var step = 0; step < melodyPitches.Length; step++)
            melodyPitches[step] = -1;
    }

    private void SetCuratedMelodyNote(int step, int pitch, int length)
    {
        step = Mathf.Clamp(step, 0, 15);
        pitch = Mathf.Clamp(pitch, 0, safeMelodyDegrees.Length - 1);
        length = Mathf.Clamp(length, 1, 16 - step);
        pattern[3, step] = true;
        melodyPitches[step] = pitch;
        melodyLengths[step] = length;
        melodyLaneLengths[pitch, step] = length;
    }

    private void ApplyCuratedMelodyPattern(int style)
    {
        // Each preset uses a short, repeatable motif with deliberate rests.
        // This replaces the old step-derived pitches that could jump randomly
        // whenever a style inherited note data from the previous pattern.
        for (var step = 0; step < 16; step++)
            pattern[3, step] = false;
        if (style == 0) // Trap: descending, sparse answer phrase
        {
            SetCuratedMelodyNote(0, 3, 3);
            SetCuratedMelodyNote(6, 2, 2);
            SetCuratedMelodyNote(10, 1, 3);
            SetCuratedMelodyNote(14, 0, 2);
        }
        else if (style == 1) // Boom Bap: two longer sample-like chords
        {
            SetCuratedMelodyNote(0, 2, 4);
            SetCuratedMelodyNote(8, 3, 4);
        }
        else if (style == 2) // PluggnB: airy four-note loop
        {
            SetCuratedMelodyNote(0, 3, 3);
            SetCuratedMelodyNote(4, 4, 3);
            SetCuratedMelodyNote(8, 2, 3);
            SetCuratedMelodyNote(12, 3, 3);
        }
        else if (style == 3) // Drill: dark question and answer
        {
            SetCuratedMelodyNote(0, 1, 3);
            SetCuratedMelodyNote(7, 0, 2);
            SetCuratedMelodyNote(11, 2, 3);
        }
        else if (style == 4) // G-Funk: rising lead movement
        {
            SetCuratedMelodyNote(0, 2, 3);
            SetCuratedMelodyNote(4, 3, 3);
            SetCuratedMelodyNote(8, 4, 3);
            SetCuratedMelodyNote(12, 3, 3);
        }
        else if (style == 5) // Basement: leave room for the vocal
        {
            SetCuratedMelodyNote(0, 1, 4);
            SetCuratedMelodyNote(8, 3, 3);
            SetCuratedMelodyNote(13, 2, 3);
        }
        else // Y2K: short digital hook
        {
            SetCuratedMelodyNote(0, 3, 2);
            SetCuratedMelodyNote(3, 4, 2);
            SetCuratedMelodyNote(7, 2, 2);
            SetCuratedMelodyNote(10, 3, 2);
            SetCuratedMelodyNote(14, 1, 2);
        }
    }

    private void ApplyCuratedBassPattern(int style)
    {
        for (var step = 0; step < 16; step++) pattern[4, step] = false;
        int[] steps;
        switch (style)
        {
            case 0: steps = new[] { 0, 6, 11, 14 }; break;
            case 1: steps = new[] { 0, 7, 10 }; break;
            case 2: steps = new[] { 0, 4, 9, 12 }; break;
            case 3: steps = new[] { 0, 3, 10, 15 }; break;
            case 4: steps = new[] { 0, 7, 10, 14 }; break;
            case 5: steps = new[] { 0, 7, 10, 14 }; break;
            default: steps = new[] { 0, 6, 10, 15 }; break;
        }
        for (var index = 0; index < steps.Length; index++)
            pattern[4, steps[index]] = true;
    }

    private void ApplyProducerPattern()
    {
        ClearPatternAndMelody();
        pattern[0, 0] = pattern[0, 3] = pattern[0, 8] = pattern[0, 11] = true;
        pattern[1, 4] = pattern[1, 12] = true;
        for (var step = 0; step < 16; step++)
            pattern[2, step] = step % 2 == 0 || step == 7 || step == 15;
        SetCuratedMelodyNote(0, 3, 3);
        SetCuratedMelodyNote(5, 2, 2);
        SetCuratedMelodyNote(8, 4, 3);
        SetCuratedMelodyNote(14, 1, 2);
        if (bassTrackUnlocked)
            ApplyCuratedBassPattern(beatIndex);
    }

    private void ApplyBassDemoPattern()
    {
        pattern[4, 0] = pattern[4, 3] = pattern[4, 7] =
            pattern[4, 10] = pattern[4, 14] = true;
    }

    private void RandomizePattern()
    {
        Array.Clear(pattern, 0, pattern.Length);
        pattern[0, 0] = true;
        pattern[1, 4] = pattern[1, 12] = true;
        for (var step = 0; step < 16; step++)
        {
            if (step != 0 && UnityEngine.Random.value < .22f) pattern[0, step] = true;
            if (step % 2 == 0 || UnityEngine.Random.value < .18f) pattern[2, step] = true;
            if (UnityEngine.Random.value < .24f) pattern[3, step] = true;
            if (bassTrackUnlocked && (pattern[0, step] || UnityEngine.Random.value < .10f))
                pattern[4, step] = true;
        }
    }

    private void RebuildBeat(int auditionStep = -1)
    {
        if (beatSource == null) return;
        SyncMelodyRollFromPattern();
        var previousTime = beatSource.clip != null ? beatSource.time : 0f;
        beatClips[beatIndex] = CreateBeat(beatBpms[beatIndex], beatIndex, pattern);
        beatSource.clip = beatClips[beatIndex];
        if (auditionStep >= 0)
        {
            var secondsPerStep = 60f / beatBpms[beatIndex] / 4f;
            var targetStepInSecondBar = 16 + Mathf.Clamp(auditionStep, 0, 15);
            var previewStartStep = Mathf.Max(0, targetStepInSecondBar - 2);
            beatSource.time = Mathf.Min(previewStartStep * secondsPerStep,
                beatSource.clip.length - .01f);
        }
        else
        {
            beatSource.time = Mathf.Min(previousTime, beatSource.clip.length - .01f);
        }
        beatSource.Play();
        status = "Beat已更新 · 所有格子都会自动卡在节拍上";
    }

    private void SyncMelodyRollFromPattern()
    {
        for (var step = 0; step < 16; step++)
        {
            if (!pattern[3, step])
            {
                melodyPitches[step] = -1;
                melodyLengths[step] = 0;
                for (var pitch = 0; pitch < 5; pitch++)
                    melodyLaneLengths[pitch, step] = 0;
                continue;
            }
            if (melodyPitches[step] < 0)
                melodyPitches[step] = (step / 2) % safeMelodyDegrees.Length;
            if (melodyLengths[step] <= 0)
                melodyLengths[step] = 2;
            var hasLaneNote = false;
            for (var pitch = 0; pitch < 5; pitch++)
                hasLaneNote |= melodyLaneLengths[pitch, step] > 0;
            if (!hasLaneNote)
                melodyLaneLengths[Mathf.Clamp(melodyPitches[step], 0, 4), step] =
                    melodyLengths[step];
            RefreshPrimaryMelodyNote(step, melodyPitches[step]);
        }
    }

    private void RefreshPrimaryMelodyNote(int step, int preferredPitch = -1)
    {
        if (step < 0 || step >= 16) return;
        var selectedPitch = -1;
        if (preferredPitch >= 0 && preferredPitch < 5 &&
            melodyLaneLengths[preferredPitch, step] > 0)
        {
            selectedPitch = preferredPitch;
        }
        else
        {
            for (var pitch = 0; pitch < 5; pitch++)
            {
                if (melodyLaneLengths[pitch, step] <= 0) continue;
                selectedPitch = pitch;
                break;
            }
        }

        pattern[3, step] = selectedPitch >= 0;
        melodyPitches[step] = selectedPitch;
        melodyLengths[step] = selectedPitch >= 0
            ? melodyLaneLengths[selectedPitch, step]
            : 0;
    }

    private void CreateFallbackVocal()
    {
        CancelLiveTranscription(true);
        quietModeTake = false;
        const int rate = 44100;
        const float duration = 5.5f;
        var samples = new float[Mathf.RoundToInt(rate * duration)];
        for (var i = 0; i < samples.Length; i++)
        {
            var t = i / (float)rate;
            var pulse = Mathf.Max(0f, Mathf.Sin(t * Mathf.PI * 5.4f));
            var envelope = Mathf.Min(1f, t * 8f) * Mathf.Min(1f, (duration - t) * 4f);
            samples[i] = (Mathf.Sin(2f * Mathf.PI * (115f + 12f * Mathf.Sin(t * 3f)) * t) * 0.10f +
                         UnityEngine.Random.Range(-0.025f, 0.025f)) * pulse * envelope;
        }
        vocalClip = AudioClip.Create("Simulated Take", samples.Length, 1, rate, false);
        vocalClip.SetData(samples, 0);
        vocalIsFallback = true;
        vocalContentMode = 0;
        transcribedLyrics = "";
        transcriptionStatus = "模拟 Take 不进行语音转写";
        ResetFlowScore();
        flowScoreFeedback = "模拟 Take 不计分，但可以继续测试流程";
        autoToneClip = null;
        status = "模拟Take已生成，可继续验证完整流程";
    }

    private void CreateQuietTake()
    {
        CreateFallbackVocal();
        quietModeTake = true;
        transcriptionUsesLyricGuide = true;
        vocalContentMode = 1;
        transcribedLyrics = CleanTranscript(lyrics);
        transcriptionStatus = "安静模式 · 使用歌词本内容，不分析麦克风";
        ResetFlowScore();
        if (!string.IsNullOrWhiteSpace(transcribedLyrics))
            UpdateFlowScore(transcribedLyrics, true);
        flowScoreFeedback = "安静模式已启用 · 关键词与押韵按歌词本计算";
        status = "安静模式 Take 已保存 · 可以继续混音和发行";
    }

    private static AudioClip TrimClipRange(AudioClip source, int startSample, int endSample)
    {
        startSample = Mathf.Clamp(startSample, 0, source.samples - 1);
        endSample = Mathf.Clamp(endSample, startSample + 1, source.samples);
        var lengthSamples = endSample - startSample;
        var sourceData = new float[source.samples * source.channels];
        source.GetData(sourceData, 0);
        var data = new float[lengthSamples * source.channels];
        Array.Copy(sourceData, startSample * source.channels, data, 0, data.Length);
        var clip = AudioClip.Create("Recorded Verse", lengthSamples, source.channels, source.frequency, false);
        clip.SetData(data, 0);
        return clip;
    }

    private static int PositiveModulo(int value, int modulus)
    {
        if (modulus <= 0) return 0;
        var result = value % modulus;
        return result < 0 ? result + modulus : result;
    }

    private static int CircularSampleDistance(int startSample, int endSample, int totalSamples)
    {
        if (totalSamples <= 0) return 0;
        startSample = PositiveModulo(startSample, totalSamples);
        endSample = PositiveModulo(endSample, totalSamples);
        return endSample >= startSample
            ? endSample - startSample
            : totalSamples - startSample + endSample;
    }

    private static AudioClip TrimCircularClipRange(AudioClip source, int startSample, int endSample)
    {
        if (source == null || source.samples <= 0)
            return null;

        startSample = PositiveModulo(startSample, source.samples);
        endSample = PositiveModulo(endSample, source.samples);
        var lengthSamples = CircularSampleDistance(startSample, endSample, source.samples);
        if (lengthSamples <= 0)
            return null;

        var channels = Mathf.Max(1, source.channels);
        var data = new float[lengthSamples * channels];
        var tailFrames = Mathf.Min(lengthSamples, source.samples - startSample);
        var tail = new float[tailFrames * channels];
        if (!source.GetData(tail, startSample))
            return null;
        Array.Copy(tail, 0, data, 0, tail.Length);

        var headFrames = lengthSamples - tailFrames;
        if (headFrames > 0)
        {
            var head = new float[headFrames * channels];
            if (!source.GetData(head, 0))
                return null;
            Array.Copy(head, 0, data, tail.Length, head.Length);
        }

        var clip = AudioClip.Create(
            "Recorded Verse", lengthSamples, channels, source.frequency, false);
        clip.SetData(data, 0);
        return clip;
    }

    private AudioClip ActiveVocalClip()
    {
        if (!autoToneUnlocked || !autoToneEnabled || vocalClip == null)
            return vocalClip;
        if (autoToneClip == null)
            autoToneClip = CreateAutoToneClip(vocalClip);
        return autoToneClip;
    }

    private AudioClip CreateAutoToneClip(AudioClip source)
    {
        var interleaved = new float[source.samples * source.channels];
        source.GetData(interleaved, 0);
        var mono = new float[source.samples];
        for (var sample = 0; sample < source.samples; sample++)
        {
            var sum = 0f;
            for (var channel = 0; channel < source.channels; channel++)
                sum += interleaved[sample * source.channels + channel];
            mono[sample] = sum / source.channels;
        }

        const int frameSize = 1024;
        var frameCount = Mathf.CeilToInt(mono.Length / (float)frameSize);
        var targetFrequencies = new float[frameCount];
        var correctionSemitones = new float[frameCount];
        var lastFrequency = melodyRoots[beatIndex] * 2f;
        for (var frame = 0; frame < frameCount; frame++)
        {
            var start = frame * frameSize;
            var end = Mathf.Min(start + frameSize, mono.Length);
            var crossings = 0;
            var energy = 0f;
            for (var sample = start + 1; sample < end; sample++)
            {
                energy += Mathf.Abs(mono[sample]);
                if (mono[sample - 1] <= 0f && mono[sample] > 0f &&
                    Mathf.Abs(mono[sample] - mono[sample - 1]) > .006f)
                    crossings++;
            }
            var estimated = crossings * source.frequency / (float)Mathf.Max(1, end - start);
            if (energy / Mathf.Max(1, end - start) > .008f && estimated >= 65f && estimated <= 700f)
            {
                lastFrequency = QuantizeFrequencyToBeat(estimated);
                correctionSemitones[frame] = Mathf.Clamp(
                    12f * Mathf.Log(lastFrequency / estimated, 2f), -6f, 6f);
            }
            else
            {
                correctionSemitones[frame] = frame > 0 ? correctionSemitones[frame - 1] : 0f;
            }
            targetFrequencies[frame] = lastFrequency;
        }

        var pitchCorrected = new float[mono.Length];
        try
        {
            if (sm_pitch_correct(mono, mono.Length, source.frequency,
                    correctionSemitones, correctionSemitones.Length, frameSize, pitchCorrected) == 1)
            {
                autoToneEngineStatus = "SIGNALSMITH DSP · FORMANT LOCK";
                var finished = FinishMelodicTrapVocal(mono, pitchCorrected, source.frequency);
                var correctedClip = AudioClip.Create("AUTO TUNE Take · Signalsmith",
                    finished.Length, 1, source.frequency, false);
                correctedClip.SetData(finished, 0);
                return correctedClip;
            }
        }
        catch (Exception exception) when (
            exception is DllNotFoundException ||
            exception is EntryPointNotFoundException ||
            exception is BadImageFormatException)
        {
            autoToneEngineStatus = "DSP 插件不可用 · 使用旧版回退";
        }

        autoToneEngineStatus = "DSP 回退模式";
        var processed = new float[mono.Length];
        var phase = 0f;
        var envelope = 0f;
        var lowPassVoice = 0f;
        var smoothedFrequency = targetFrequencies.Length > 0 ? targetFrequencies[0] : 110f;
        for (var sample = 0; sample < mono.Length; sample++)
        {
            var frame = Mathf.Min(sample / frameSize, targetFrequencies.Length - 1);
            // Fast stepping is intentional: this is the obvious Korean rage-rap / cyber vocal mode.
            smoothedFrequency = Mathf.Lerp(smoothedFrequency, targetFrequencies[frame], .11f);
            phase += smoothedFrequency / source.frequency;
            phase -= Mathf.Floor(phase);
            envelope = Mathf.Lerp(envelope, Mathf.Abs(mono[sample]), .035f);
            lowPassVoice = Mathf.Lerp(lowPassVoice, mono[sample], .075f);
            var consonants = mono[sample] - lowPassVoice;

            var sineCarrier = Mathf.Sin(phase * Mathf.PI * 2f);
            var sawCarrier = phase * 2f - 1f;
            var octaveCarrier = Mathf.Sin(phase * Mathf.PI * 4f);
            var pulseCarrier = sineCarrier >= 0f ? 1f : -1f;
            var carrier = sineCarrier * .56f + sawCarrier * .20f +
                          octaveCarrier * .16f + pulseCarrier * .08f;
            carrier = Mathf.Round(carrier * 42f) / 42f;

            // Keep the rapper recognizable while a tightly quantized carrier colors the vowels.
            var voiceGate = Mathf.Clamp01((envelope - .003f) * 70f);
            var roboticLayer = carrier * Mathf.Pow(envelope, .44f) * voiceGate * .54f;
            var formantMotion = Mathf.Sin(phase * Mathf.PI * 6f +
                                         Mathf.Clamp(mono[sample] * 4f, -1f, 1f)) *
                                Mathf.Sqrt(envelope) * voiceGate * .07f;
            var compressedVoice = (float)Math.Tanh(mono[sample] * 2.55f) * .48f;
            var crispConsonants = consonants * .38f;
            var shortDouble = sample > 882 ? processed[sample - 882] * .075f : 0f;
            var shimmer = sample > 1764 ? processed[sample - 1764] * .035f : 0f;
            processed[sample] = Mathf.Clamp(
                compressedVoice + roboticLayer + formantMotion +
                crispConsonants + shortDouble + shimmer,
                -.96f, .96f);
        }

        var clip = AudioClip.Create("AUTO TUNE Take", processed.Length, 1, source.frequency, false);
        clip.SetData(processed, 0);
        return clip;
    }

    private static float[] FinishMelodicTrapVocal(float[] original, float[] corrected, int sampleRate)
    {
        var result = new float[corrected.Length];
        var shortDelay = Mathf.RoundToInt(sampleRate * .085f);
        var spaceDelay = Mathf.RoundToInt(sampleRate * .19f);
        var lowPass = 0f;
        for (var sample = 0; sample < corrected.Length; sample++)
        {
            lowPass = Mathf.Lerp(lowPass, corrected[sample], .16f);
            var presence = corrected[sample] - lowPass;
            var tunedLead = (float)Math.Tanh(corrected[sample] * 1.72f) * .78f;
            var identity = original[sample] * .16f;
            var doubleVoice = sample >= shortDelay ? result[sample - shortDelay] * .105f : 0f;
            var darkSpace = sample >= spaceDelay ? result[sample - spaceDelay] * .055f : 0f;
            result[sample] = Mathf.Clamp(
                tunedLead + identity + presence * .12f + doubleVoice + darkSpace,
                -.97f, .97f);
        }
        return result;
    }

    private float QuantizeFrequencyToBeat(float frequency)
    {
        var midi = Mathf.RoundToInt(69f + 12f * Mathf.Log(frequency / 440f, 2f));
        var rootMidi = Mathf.RoundToInt(69f + 12f *
                                       Mathf.Log(Mathf.Max(20f, melodyRoots[beatIndex]) / 440f, 2f));
        var bestMidi = midi;
        var bestDistance = 99;
        for (var candidate = midi - 6; candidate <= midi + 6; candidate++)
        {
            var degree = ((candidate - rootMidi) % 12 + 12) % 12;
            var allowed = false;
            for (var i = 0; i < pitchScaleDegrees.Length; i++)
                if (degree == pitchScaleDegrees[i]) allowed = true;
            if (!allowed) continue;
            var distance = Mathf.Abs(candidate - midi);
            if (distance >= bestDistance) continue;
            bestDistance = distance;
            bestMidi = candidate;
        }
        return 440f * Mathf.Pow(2f, (bestMidi - 69f) / 12f);
    }

    private AudioClip CreateBeat(int bpm, int style, bool[,] sequence)
    {
        const int rate = 44100;
        const int bars = 4;
        var secondsPerBeat = 60f / bpm;
        var samplesPerStep = secondsPerBeat * rate / 4f;
        var duration = secondsPerBeat * 4f * bars;
        var samples = new float[Mathf.CeilToInt(duration * rate)];
        var random = new System.Random(1708 + style * 97);
        var activeKick = StyleSample(styleKicks, style, kitKick);
        var activeSnare = StyleSample(styleSnares, style, kitSnare);
        var activeHat = StyleSample(styleHats, style, kitHat);
        var activeAccent = StyleSample(styleAccents, style, null);
        for (var i = 0; i < samples.Length; i++)
        {
            var t = i / (float)rate;
            var beat = t / secondsPerBeat;
            var step = Mathf.FloorToInt(beat * 4f) % 16;
            var stepPhase = (beat * 4f) - Mathf.Floor(beat * 4f);
            var eventSample = Mathf.FloorToInt(stepPhase * samplesPerStep);
            var value = 0f;

            var trackStart = value;
            if (sequence[0, step])
            {
                if (activeKick != null)
                {
                    value += ReadSample(activeKick, eventSample) *
                             (style == 1 ? .72f : style == 5 ? .94f : style == 6 ? .78f : .88f);
                    if (style == 0 || style == 2 || style == 3 || style == 5)
                        value += ReadSample(kit808, eventSample) * (style == 5 ? .52f : .38f);
                }
                else
                {
                    var kickBase = style == 0 ? 48f : style == 1 ? 62f :
                        style == 2 ? 54f : style == 3 ? 44f : style == 5 ? 46f : 68f;
                    var env = Mathf.Exp(-stepPhase * (style == 1 ? 28f : 22f));
                    value += Mathf.Sin(2f * Mathf.PI * (kickBase - stepPhase * 18f) * t) *
                             env * (style == 1 ? .56f : .68f);
                }
            }
            value = trackStart + (value - trackStart) * trackVolumes[0];
            trackStart = value;
            if (sequence[1, step])
            {
                if (activeSnare != null)
                    value += ReadSample(activeSnare, eventSample) *
                             (style == 0 ? .86f : style == 5 ? .78f : .72f);
                else
                {
                    var env = Mathf.Exp(-stepPhase * (style == 1 ? 27f : 35f));
                    var noiseAmount = style == 1 ? .38f : style == 2 ? .18f : .28f;
                    value += ((float)random.NextDouble() * 2f - 1f) * env * noiseAmount;
                    if (style == 2 || style == 4)
                        value += Mathf.Sin(2f * Mathf.PI * 190f * t) * env * .12f;
                }
                if (style == 5)
                {
                    var chromeEnv = Mathf.Exp(-stepPhase * 46f);
                    var chromeRing = Mathf.Sin(2f * Mathf.PI * 487f * t) +
                                     Mathf.Sin(2f * Mathf.PI * 731f * t) * .55f;
                    value += chromeRing * chromeEnv * .16f;
                }
                if (style == 6)
                {
                    var digitalEnv = Mathf.Exp(-stepPhase * 31f);
                    value += Mathf.Sin(2f * Mathf.PI * 238f * t) * digitalEnv * .10f;
                }
            }
            value = trackStart + (value - trackStart) * trackVolumes[1];
            trackStart = value;
            if (sequence[2, step])
            {
                var hatVelocity = step % 4 == 0 ? .24f : .16f;
                if (activeHat != null)
                    value += ReadSample(activeHat, eventSample) * hatVelocity;
                else
                {
                    var env = Mathf.Exp(-stepPhase * 55f);
                    value += ((float)random.NextDouble() * 2f - 1f) * env * 0.065f;
                }
                if (style == 6)
                {
                    var sparkleEnv = Mathf.Exp(-stepPhase * 70f);
                    value += Mathf.Sin(2f * Mathf.PI * 6200f * t) * sparkleEnv * .025f;
                }
            }
            value = trackStart + (value - trackStart) * trackVolumes[2];
            trackStart = value;
            if (sequence[3, step] && activeAccent != null)
                value += ReadSample(activeAccent, eventSample) *
                         (style == 2 || style == 6 ? .20f : .11f);

            // Turn isolated grid triggers into a connected four-bar musical phrase.
            var melodyAgeSteps = 99f;
            var melodyTriggerStep = step;
            var melodyBackSteps = 0;
            for (var back = 0; back < 16; back++)
            {
                var candidate = (step - back + 16) % 16;
                if (!sequence[3, candidate]) continue;
                melodyAgeSteps = back + stepPhase;
                melodyTriggerStep = candidate;
                melodyBackSteps = back;
                break;
            }
            var melodyNoteLength = melodyTriggerStep >= 0 && melodyTriggerStep < melodyLengths.Length &&
                                   melodyLengths[melodyTriggerStep] > 0
                ? melodyLengths[melodyTriggerStep]
                : Mathf.RoundToInt(melodySustainSteps[style]);
            var activePitchLane = melodyPitches[melodyTriggerStep] >= 0
                ? Mathf.Clamp(melodyPitches[melodyTriggerStep], 0, 4)
                : 2;
            var activeNeonLoop = neonDustPitchLoops != null &&
                                activePitchLane < neonDustPitchLoops.Length &&
                                neonDustPitchLoops[activePitchLane] != null
                ? neonDustPitchLoops[activePitchLane]
                : neonDustLoop;
            if (melodyInstrument == 4 && melodyAgeSteps < melodyNoteLength && activeNeonLoop != null)
            {
                // Preserve the harmony of the original four-bar AI phrase. Grid cells gate
                // consecutive slices instead of repitching an already harmonized sample.
                var normalizedPhraseTime = t / Mathf.Max(.01f, duration);
                var sourceIndex = Mathf.Clamp(
                    Mathf.FloorToInt(normalizedPhraseTime * activeNeonLoop.Length),
                    0, activeNeonLoop.Length - 1);
                var sliceAttack = Mathf.Clamp01(melodyAgeSteps * 9f);
                var sliceRelease = Mathf.Clamp01((melodyNoteLength - melodyAgeSteps) * 3.8f);
                value += ReadSample(activeNeonLoop, sourceIndex) *
                         sliceAttack * sliceRelease * .52f;
            }
            if (melodyInstrument != 4 && melodyAgeSteps < melodyNoteLength)
            {
                var absoluteStep = Mathf.FloorToInt(beat * 4f);
                var triggerAbsoluteStep = absoluteStep - melodyBackSteps;
                var triggerBar = ((triggerAbsoluteStep / 16) % 4 + 4) % 4;
                var pitchLane = melodyPitches[melodyTriggerStep] >= 0
                    ? Mathf.Clamp(melodyPitches[melodyTriggerStep], 0, safeMelodyDegrees.Length - 1)
                    : (melodyTriggerStep / 2) % safeMelodyDegrees.Length;
                var semitones = chordProgressions[style, triggerBar] + safeMelodyDegrees[pitchLane];
                var note = melodyRoots[style] * Mathf.Pow(2f, semitones / 12f);
                var melodyAgeSeconds = melodyAgeSteps * secondsPerBeat / 4f;
                var attack = Mathf.Clamp01(melodyAgeSeconds * (style == 1 || style == 5 ? 5f : 18f));
                var decay = Mathf.Exp(-melodyAgeSteps *
                                      (style == 1 || style == 5 ? .17f : style == 6 ? .58f : .32f));
                var melodyEnvelope = attack * decay;

                var fundamental = Mathf.Sin(2f * Mathf.PI * note * t);
                var lead = fundamental;
                if (style == 0)
                    lead = fundamental * .72f +
                           Mathf.Sin(2f * Mathf.PI * note * 2.01f * t) * .20f +
                           Mathf.Sin(2f * Mathf.PI * note * 3.99f * t) * .08f;
                else if (style == 1)
                    lead = fundamental * .55f +
                           Mathf.Sin(2f * Mathf.PI * note * 1.003f * t) * .22f +
                           Mathf.Sin(2f * Mathf.PI * note * 2f * t) * .14f;
                else if (style == 2)
                    lead = fundamental * .48f +
                           Mathf.Sin(2f * Mathf.PI * note * 2.01f * t) * .34f +
                           Mathf.Sin(2f * Mathf.PI * note * .5f * t) * .18f;
                else if (style == 3)
                    lead = fundamental * .62f +
                           Mathf.Sin(2f * Mathf.PI * note * 2.67f * t) * .25f;
                else if (style == 4)
                    lead = fundamental * .82f +
                           Mathf.Sin(2f * Mathf.PI * note * 2f * t) * .10f;
                else if (style == 5)
                    lead = Mathf.Sign(fundamental) * .42f +
                           Mathf.Sin(2f * Mathf.PI * note * .501f * t) * .30f;
                else
                    lead = fundamental * .42f +
                           Mathf.Sin(2f * Mathf.PI * note * 1.007f * t) * .30f +
                           Mathf.Sin(2f * Mathf.PI * note * 2f * t) * .18f;

                if (melodyInstrument == 1)
                {
                    // The piano sample bank starts around C#3. Pitching it far
                    // below that range stretches the attack until it no longer
                    // reads as a piano, so fold very low notes up one octave.
                    var pianoNote = note < 130f ? note * 2f : note;
                    if (HasSampleBank(uprightPianoSamples))
                    {
                        var pianoBody = ReadPitchedInstrumentSample(
                            uprightPianoSamples, uprightPianoSampleFrequencies,
                            pianoNote, melodyAgeSeconds);
                        var pianoBrightness = ReadPitchedInstrumentSample(
                            uprightPianoSamples, uprightPianoSampleFrequencies,
                            pianoNote * 2f, melodyAgeSeconds) * .13f;
                        var feltAttack = Mathf.Sin(2f * Mathf.PI * pianoNote * 5f *
                                                   melodyAgeSeconds) *
                                         Mathf.Exp(-melodyAgeSeconds * 38f) * .08f;
                        lead = pianoBody * .94f + pianoBrightness + feltAttack;
                        var noteDuration = melodyNoteLength * secondsPerBeat / 4f;
                        melodyEnvelope = Mathf.Clamp01(melodyAgeSeconds * 70f) *
                                         Mathf.Clamp01((noteDuration - melodyAgeSeconds) * 12f);
                    }
                    else
                    {
                        var pianoAttack = Mathf.Clamp01(melodyAgeSeconds * 55f);
                        var pianoDecay = Mathf.Exp(-melodyAgeSeconds * 2.15f);
                        var hammer = Mathf.Sin(2f * Mathf.PI * note * 4f *
                                               melodyAgeSeconds) *
                                     Mathf.Exp(-melodyAgeSeconds * 30f) * .30f;
                        lead = ReadWavetable(electricPianoWave, note,
                                   melodyAgeSeconds) * .78f +
                               ReadWavetable(electricPianoWave, note * .5f,
                                   melodyAgeSeconds) * .18f +
                               hammer;
                        melodyEnvelope = pianoAttack * pianoDecay;
                    }
                }
                else if (melodyInstrument == 2)
                {
                    var breathVibrato = 1f + Mathf.Sin(2f * Mathf.PI * 5.2f * t) * .008f;
                    lead = ReadWavetable(hulusiWave, note * breathVibrato, t) * .82f +
                           Mathf.Sin(2f * Mathf.PI * note * .5f * t) * .12f;
                    melodyEnvelope *= Mathf.Clamp01(melodyAgeSeconds * 4f);
                }
                else if (melodyInstrument == 3)
                {
                    // Keep the guitar in its natural mid register. Previously
                    // E3 samples were often slowed into the bass register.
                    var guitarNote = note * 2f;
                    if (HasSampleBank(greenGuitarSamples))
                    {
                        lead = ReadPitchedInstrumentSample(
                            greenGuitarSamples, greenGuitarSampleFrequencies,
                            guitarNote, melodyAgeSeconds);
                        melodyEnvelope = Mathf.Clamp01(melodyAgeSeconds * 90f);
                    }
                    else
                    {
                        var guitarAttack = Mathf.Clamp01(melodyAgeSeconds * 80f);
                        var guitarDecay = Mathf.Exp(-melodyAgeSeconds * 4.8f);
                        var pick = Mathf.Sin(2f * Mathf.PI * guitarNote * 3.01f *
                                             melodyAgeSeconds) *
                                   Mathf.Exp(-melodyAgeSeconds * 36f) * .42f;
                        lead = ReadWavetable(acousticGuitarWave, guitarNote,
                                   melodyAgeSeconds) * .82f +
                               ReadWavetable(acousticGuitarWave, guitarNote * 2.01f,
                                   melodyAgeSeconds) * .16f +
                               pick;
                        melodyEnvelope = guitarAttack * guitarDecay;
                    }
                }
                var chordThird = note * (style == 1 || style == 4 ? 1.25992f : 1.18921f);
                var chordFifth = note * 1.49831f;
                var chord = Mathf.Sin(2f * Mathf.PI * chordThird * t) * .09f +
                            Mathf.Sin(2f * Mathf.PI * chordFifth * t) * .06f;
                var echo = melodyAgeSteps > 2f
                    ? Mathf.Sin(2f * Mathf.PI * note * t) *
                      Mathf.Exp(-(melodyAgeSteps - 2f) * .7f) * .16f
                    : 0f;
                var melodyGain = style == 3 ? .085f : style == 5 ? .075f : .105f;
                var instrumentGain = melodyInstrument == 1 ? 1.34f :
                    melodyInstrument == 3 ? 1.46f : 1f;
                var sharedLayerGain = melodyInstrument == 0 ? 1f :
                    melodyInstrument == 3 ? .12f : .34f;
                value += (lead * instrumentGain +
                          (chord + echo) * sharedLayerGain) *
                         melodyEnvelope * melodyGain;

                // A melody row should not secretly add another bass instrument.
                var bassFrequency = note / (style == 4 ? 2f : 4f);
                if (melodyInstrument != 1 && melodyInstrument != 3)
                    value += Mathf.Sin(2f * Mathf.PI * bassFrequency * t) *
                             melodyEnvelope * (style == 1 ? .012f : .018f);
            }

            // Preserve additional notes placed on the same timeline step.
            // The original synth voice remains the loud primary note; extra
            // lanes become quieter chord tones instead of being discarded.
            if (melodyTriggerStep >= 0 && melodyTriggerStep < 16)
            {
                var absoluteStep = Mathf.FloorToInt(beat * 4f);
                var triggerAbsoluteStep = absoluteStep - melodyBackSteps;
                var triggerBar = ((triggerAbsoluteStep / 16) % 4 + 4) % 4;
                for (var pitchLane = 0; pitchLane < 5; pitchLane++)
                {
                    var laneLength = melodyLaneLengths[pitchLane, melodyTriggerStep];
                    if (pitchLane == activePitchLane || laneLength <= 0 ||
                        melodyAgeSteps >= laneLength)
                        continue;
                    var semitones = chordProgressions[style, triggerBar] +
                                    safeMelodyDegrees[pitchLane];
                    var laneNote = melodyRoots[style] *
                                   Mathf.Pow(2f, semitones / 12f);
                    var laneAgeSeconds = melodyAgeSteps * secondsPerBeat / 4f;
                    var laneEnvelope = Mathf.Clamp01(laneAgeSeconds * 16f) *
                                       Mathf.Clamp01((laneLength - melodyAgeSteps) * 3f);
                    value += Mathf.Sin(2f * Mathf.PI * laneNote * t) *
                             laneEnvelope * .034f;
                }
            }
            // Drum one-shots peak far above the oscillator/sample melody voices.
            // Give the melody control enough real gain to remain useful across
            // its full 0-180% range, then gently duck the drum bus only while a
            // melody note is active. This preserves punch without masking notes.
            var melodyBus = (value - trackStart) * trackVolumes[3] * 3.2f;
            melodyBus /= 1f + Mathf.Abs(melodyBus) * .48f;
            var melodyActive = melodyAgeSteps < melodyNoteLength;
            var melodyControl = Mathf.Clamp01(trackVolumes[3] / 1.8f);
            var drumDuck = melodyActive
                ? Mathf.Lerp(1f, .84f, melodyControl)
                : 1f;
            value = trackStart * drumDuck + melodyBus;
            trackStart = value;
            if (bassTrackUnlocked)
            {
                var bassAgeSteps = 99f;
                var bassTriggerStep = step;
                for (var back = 0; back < 16; back++)
                {
                    var candidate = (step - back + 16) % 16;
                    if (!sequence[4, candidate]) continue;
                    bassAgeSteps = back + stepPhase;
                    bassTriggerStep = candidate;
                    break;
                }
                if (bassAgeSteps < 3.2f)
                {
                    var bassAgeSeconds = bassAgeSteps * secondsPerBeat / 4f;
                    var bassEnvelope = Mathf.Exp(-bassAgeSteps * .72f);
                    var bassFrequency = bassRoots[Mathf.Clamp(style, 0, bassRoots.Length - 1)] *
                                        bassIntervals[(bassTriggerStep / 3) % bassIntervals.Length];
                    var slide = 1f + Mathf.Exp(-bassAgeSeconds * 18f) * .12f;
                    var bassWave = Mathf.Sin(2f * Mathf.PI * bassFrequency * slide * t);
                    bassWave += Mathf.Sin(2f * Mathf.PI * bassFrequency * 2f * t) * .18f;
                    value += (float)Math.Tanh(bassWave * 1.35f) * bassEnvelope * .34f;
                    if (realKitLoaded && kit808 != null)
                        value += ReadSample(kit808, Mathf.FloorToInt(bassAgeSeconds * rate)) *
                                 bassEnvelope * .20f;
                }
            }
            value = trackStart + (value - trackStart) * trackVolumes[4];
            // Gentle console-style saturation glues the one-shots together without flattening them.
            samples[i] = (float)Math.Tanh(value * (style == 5 ? 1.62f : 1.24f)) *
                         (style == 5 ? .76f : .82f);
        }
        var clip = AudioClip.Create($"Beat {style}", samples.Length, 1, rate, false);
        clip.SetData(samples, 0);
        return clip;
    }

    private static float ReadSample(float[] sample, int index)
    {
        return sample != null && index >= 0 && index < sample.Length ? sample[index] : 0f;
    }

    private static bool HasSampleBank(float[][] samples)
    {
        if (samples == null || samples.Length == 0) return false;
        for (var i = 0; i < samples.Length; i++)
            if (samples[i] != null && samples[i].Length > 1)
                return true;
        return false;
    }

    private static float ReadPitchedInstrumentSample(float[][] samples,
        float[] rootFrequencies, float targetFrequency, float ageSeconds)
    {
        if (!HasSampleBank(samples) || rootFrequencies == null ||
            rootFrequencies.Length != samples.Length) return 0f;
        var nearest = -1;
        var nearestDistance = float.MaxValue;
        for (var i = 0; i < samples.Length; i++)
        {
            if (samples[i] == null || samples[i].Length < 2) continue;
            var distance = Mathf.Abs(Mathf.Log(
                Mathf.Max(1f, targetFrequency) / rootFrequencies[i], 2f));
            if (distance >= nearestDistance) continue;
            nearestDistance = distance;
            nearest = i;
        }
        if (nearest < 0) return 0f;
        var playbackRate = targetFrequency / rootFrequencies[nearest];
        var position = ageSeconds * 44100f * playbackRate;
        var first = Mathf.FloorToInt(position);
        if (first < 0 || first >= samples[nearest].Length - 1) return 0f;
        return Mathf.Lerp(samples[nearest][first], samples[nearest][first + 1],
            position - first);
    }

    private static float ReadWavetable(float[] wavetable, float frequency, float time)
    {
        if (wavetable == null || wavetable.Length == 0)
            return Mathf.Sin(2f * Mathf.PI * frequency * time);
        var phase = time * frequency;
        phase -= Mathf.Floor(phase);
        var position = phase * wavetable.Length;
        var first = Mathf.FloorToInt(position) % wavetable.Length;
        var second = (first + 1) % wavetable.Length;
        return Mathf.Lerp(wavetable[first], wavetable[second], position - Mathf.Floor(position));
    }

    private void InitStyles()
    {
        // GUIStyle fields are not Unity objects, so a script hot reload can
        // clear a newly added style while keeping the generated texture alive.
        // Rebuild the style set in that case instead of silently falling back
        // to the tiny default label style.
        if (whiteTexture != null && recordCountdownStyle != null &&
            releaseCommentStyle != null && beatTrackTitleStyle != null &&
            beatSectionTitleStyle != null && beatHardwareLabelStyle != null &&
            beatHardwareSmallLabelStyle != null &&
            releaseStatIconStyle != null) return;
        whiteTexture = new Texture2D(1, 1);
        whiteTexture.SetPixel(0, 0, Color.white);
        whiteTexture.Apply();
        noiseTexture = new Texture2D(96, 96, TextureFormat.RGBA32, false);
        noiseTexture.wrapMode = TextureWrapMode.Repeat;
        var randomState = UnityEngine.Random.state;
        UnityEngine.Random.InitState(708);
        for (var y = 0; y < noiseTexture.height; y++)
        for (var x = 0; x < noiseTexture.width; x++)
        {
            var alpha = UnityEngine.Random.value > .91f ? UnityEngine.Random.Range(.10f, .28f) : 0f;
            noiseTexture.SetPixel(x, y, new Color(1f, 1f, 1f, alpha));
        }
        noiseTexture.Apply();
        UnityEngine.Random.state = randomState;

        titleStyle = new GUIStyle(GUI.skin.label)
        {
            fontSize = 36,
            fontStyle = FontStyle.Bold,
            normal = { textColor = Color.white },
            wordWrap = true,
            richText = true
        };
        subtitleStyle = new GUIStyle(titleStyle)
        {
            fontSize = 20,
            normal = { textColor = new Color(0.80f, 1f, 0.16f) }
        };
        bodyStyle = new GUIStyle(GUI.skin.label)
        {
            fontSize = 18,
            normal = { textColor = new Color(0.92f, 0.92f, 0.94f) },
            wordWrap = true,
            padding = new RectOffset(8, 8, 8, 8)
        };
        smallStyle = new GUIStyle(bodyStyle)
        {
            fontSize = 14,
            normal = { textColor = new Color(0.65f, 0.63f, 0.72f) },
            alignment = TextAnchor.MiddleLeft
        };
        phoneHeaderStyle = new GUIStyle(subtitleStyle)
        {
            fontSize = 18,
            clipping = TextClipping.Clip,
            wordWrap = false,
            normal = { textColor = new Color(.92f, .91f, .95f) }
        };
        phoneContactNameStyle = new GUIStyle(subtitleStyle)
        {
            fontSize = 16,
            clipping = TextClipping.Clip,
            wordWrap = false,
            normal = { textColor = new Color(.92f, .91f, .95f) }
        };
        phoneNavStyle = new GUIStyle(smallStyle)
        {
            fontSize = 11,
            alignment = TextAnchor.MiddleCenter,
            clipping = TextClipping.Clip,
            wordWrap = false
        };
        phoneButtonLabelStyle = new GUIStyle(smallStyle)
        {
            fontSize = 13,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleCenter,
            clipping = TextClipping.Clip,
            wordWrap = false,
            normal = { textColor = Color.white }
        };
        beatHeaderStyle = new GUIStyle(titleStyle)
        {
            fontSize = 17,
            alignment = TextAnchor.MiddleLeft,
            clipping = TextClipping.Clip,
            wordWrap = false,
            normal = { textColor = new Color(.94f, .93f, .97f) }
        };
        beatButtonLabelStyle = new GUIStyle(phoneButtonLabelStyle)
        {
            fontSize = 14,
            alignment = TextAnchor.MiddleCenter,
            normal = { textColor = Color.white }
        };
        beatSaveButtonStyle = new GUIStyle(beatButtonLabelStyle)
        {
            fontSize = 12,
            alignment = TextAnchor.MiddleCenter,
            clipping = TextClipping.Clip,
            wordWrap = false
        };
        // Used only for the temporary tutorial override. Normal Beat controls
        // use captions baked directly into BeatHardwarePlateBaked.png.
        beatHardwareLabelStyle = new GUIStyle(phoneNavStyle)
        {
            fontSize = 13,
            fontStyle = FontStyle.Normal,
            alignment = TextAnchor.MiddleCenter,
            clipping = TextClipping.Clip,
            wordWrap = false,
            normal = { textColor = new Color(.88f, .82f, .76f) }
        };
        beatHardwareSmallLabelStyle = new GUIStyle(beatHardwareLabelStyle)
        {
            fontSize = 11
        };
        beatTrackTitleStyle = new GUIStyle(phoneContactNameStyle)
        {
            fontSize = 16,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleCenter,
            clipping = TextClipping.Clip,
            wordWrap = false
        };
        beatSectionTitleStyle = new GUIStyle(phoneContactNameStyle)
        {
            fontSize = 16,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleLeft,
            clipping = TextClipping.Clip,
            wordWrap = false
        };
        releaseHeaderStyle = new GUIStyle(beatHeaderStyle)
        {
            fontSize = 16,
            fontStyle = FontStyle.Bold,
            normal = { textColor = new Color(.55f, .96f, .98f) }
        };
        releaseLabelStyle = new GUIStyle(phoneContactNameStyle)
        {
            fontSize = 14,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleLeft,
            normal = { textColor = new Color(.76f, 1f, .12f) }
        };
        releaseStatIconStyle = new GUIStyle(releaseLabelStyle)
        {
            alignment = TextAnchor.MiddleCenter,
            clipping = TextClipping.Clip,
            wordWrap = false
        };
        releaseSmallStyle = new GUIStyle(phoneNavStyle)
        {
            fontSize = 11,
            alignment = TextAnchor.MiddleLeft,
            normal = { textColor = new Color(.66f, .68f, .77f) }
        };
        releaseCommentStyle = new GUIStyle(bodyStyle)
        {
            fontSize = 14,
            alignment = TextAnchor.UpperLeft,
            clipping = TextClipping.Clip,
            wordWrap = true,
            padding = new RectOffset(0, 0, 0, 0),
            normal = { textColor = new Color(.88f, .91f, .94f) }
        };
        releaseBadgeStyle = new GUIStyle(titleStyle)
        {
            fontSize = 35,
            alignment = TextAnchor.MiddleLeft,
            clipping = TextClipping.Clip,
            wordWrap = false,
            normal = { textColor = new Color(.76f, 1f, .12f) }
        };
        releaseButtonStyle = new GUIStyle(beatButtonLabelStyle)
        {
            fontSize = 15,
            alignment = TextAnchor.MiddleCenter,
            normal = { textColor = new Color(.76f, 1f, .12f) }
        };
        lyricEditorStyle = new GUIStyle(GUI.skin.textArea)
        {
            fontSize = 18,
            fontStyle = FontStyle.Normal,
            wordWrap = false,
            richText = false,
            clipping = TextClipping.Clip,
            alignment = TextAnchor.MiddleLeft,
            padding = new RectOffset(8, 14, 4, 4),
            normal =
            {
                textColor = new Color(.94f, .90f, .82f),
                background = MakeTexture(new Color(0f, 0f, 0f, 0f))
            },
            hover =
            {
                textColor = new Color(.98f, .94f, .87f),
                background = MakeTexture(new Color(0f, 0f, 0f, 0f))
            },
            focused =
            {
                textColor = new Color(.98f, .94f, .87f),
                background = MakeTexture(new Color(0f, 0f, 0f, 0f))
            },
            active =
            {
                textColor = new Color(.98f, .94f, .87f),
                background = MakeTexture(new Color(0f, 0f, 0f, 0f))
            }
        };
        lyricLineNumberStyle = new GUIStyle(phoneNavStyle)
        {
            fontSize = 14,
            alignment = TextAnchor.MiddleCenter,
            normal = { textColor = new Color(.42f, .48f, .58f) }
        };
        lyricBriefStyle = new GUIStyle(smallStyle)
        {
            fontSize = 12,
            alignment = TextAnchor.UpperLeft,
            clipping = TextClipping.Clip,
            wordWrap = true,
            normal = { textColor = new Color(.82f, .79f, .75f) }
        };
        recordCountdownStyle = new GUIStyle(titleStyle)
        {
            fontSize = 72,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleCenter,
            clipping = TextClipping.Clip,
            wordWrap = false,
            normal = { textColor = Color.white }
        };
        liveTranscriptStyle = new GUIStyle(bodyStyle)
        {
            fontSize = 18,
            richText = true,
            wordWrap = false,
            clipping = TextClipping.Clip,
            normal = { textColor = new Color(.68f, .66f, .74f) },
            alignment = TextAnchor.MiddleLeft
        };
        buttonStyle = new GUIStyle(GUI.skin.button)
        {
            fontSize = 18,
            fontStyle = FontStyle.Bold,
            normal =
            {
                textColor = Color.white,
                background = MakeTexture(new Color(.17f, .10f, .27f, 1f))
            },
            hover =
            {
                textColor = Color.black,
                background = MakeTexture(acid)
            },
            active =
            {
                textColor = Color.white,
                background = MakeTexture(new Color(1f, .16f, .28f))
            },
            margin = new RectOffset(8, 8, 6, 6),
            padding = new RectOffset(20, 20, 12, 12),
            border = new RectOffset(1, 1, 1, 1)
        };
        cardStyle = new GUIStyle(GUI.skin.box)
        {
            padding = new RectOffset(26, 26, 24, 24),
            margin = new RectOffset(4, 4, 4, 4),
            normal = { background = MakeTexture(new Color(0.055f, 0.045f, 0.075f, 0.97f)) },
            border = new RectOffset(2, 2, 2, 2)
        };
        sceneCardStyle = new GUIStyle(cardStyle)
        {
            normal = { background = MakeTexture(new Color(0.045f, 0.03f, 0.075f, 0.78f)) }
        };
        tagStyle = new GUIStyle(GUI.skin.label)
        {
            fontSize = 13,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleCenter,
            normal = { textColor = Color.black },
            clipping = TextClipping.Clip
        };
        tooltipStyle = new GUIStyle(bodyStyle)
        {
            fontSize = 15,
            fontStyle = FontStyle.Normal,
            normal =
            {
                textColor = Color.white,
                background = MakeTexture(new Color(.055f, .035f, .085f, .98f))
            },
            padding = new RectOffset(16, 16, 12, 12),
            wordWrap = true
        };
        // The tooltip can overlap the pointer near a screen edge. Keep every
        // GUI state identical so its text never fades when that happens.
        tooltipStyle.hover.textColor = Color.white;
        tooltipStyle.hover.background = tooltipStyle.normal.background;
        tooltipStyle.active.textColor = Color.white;
        tooltipStyle.active.background = tooltipStyle.normal.background;
        tooltipStyle.focused.textColor = Color.white;
        tooltipStyle.focused.background = tooltipStyle.normal.background;
        tooltipStyle.onHover.textColor = Color.white;
        tooltipStyle.onHover.background = tooltipStyle.normal.background;
        tooltipStyle.onActive.textColor = Color.white;
        tooltipStyle.onActive.background = tooltipStyle.normal.background;
        tooltipStyle.onFocused.textColor = Color.white;
        tooltipStyle.onFocused.background = tooltipStyle.normal.background;
    }

    private void DrawTooltip()
    {
        if (string.IsNullOrEmpty(GUI.tooltip)) return;
        const float width = 330f;
        var height = tooltipStyle.CalcHeight(new GUIContent(GUI.tooltip), width);
        var mouse = Event.current.mousePosition;
        var x = Mathf.Clamp(mouse.x + 18f, 18f, 1180f - width - 18f);
        var y = Mathf.Clamp(mouse.y + 18f, 18f, 760f - height - 18f);

        GUI.color = acid;
        GUI.DrawTexture(new Rect(x - 3f, y - 3f, width + 6f, height + 6f), whiteTexture);
        GUI.color = Color.white;
        GUI.Label(new Rect(x, y, width, height), GUI.tooltip, tooltipStyle);
    }

    private static Texture2D MakeTexture(Color color)
    {
        var texture = new Texture2D(1, 1);
        texture.SetPixel(0, 0, color);
        texture.Apply();
        return texture;
    }
}
