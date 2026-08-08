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
    private bool cityMapOpen;
    private string cityMapMessage = "";
    private bool settingsVolumeDragging;
    private float masterVolume = .82f;
    private float volumeBeforeMute = .82f;
    private const string MasterVolumePreference = "show_me_the_rap.master_volume";
    private const string LanguagePreference = "show_me_the_rap.language";
    private const string LanguageChosenPreference =
        "show_me_the_rap.language_chosen";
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
    private bool dissOpponentVoiceGenerating;
    private bool dissOpponentVoicePlaying;
    private float dissOpponentVoiceStartedAt;
    private float dissOpponentVoiceDuration = 2.5f;
    private AudioSource dissOpponentVoiceSource;
    private AudioClip dissOpponentVoiceClip;
    private System.Diagnostics.Process dissOpponentVoiceProcess;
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
    private readonly bool[] melodyInstrumentUnlocked =
        { true, true, false, true, false, false };
    private readonly string[] melodyInstrumentNames =
    {
        "厂牌旧合成器", "立式钢琴", "葫芦丝", "短拨电吉他", "NEON DUST SAMPLE",
        "MY SAMPLE"
    };
    private const int CustomMelodyInstrumentStart = 5;
    private const int CustomMelodySlotCount = 1;
    private const float CustomMelodySampleMaxSeconds = 3f;
    private readonly float[][] customMelodySamples =
        new float[CustomMelodySlotCount][];
    private readonly float[] customMelodySampleRoots =
        { 220f };
    private bool customMelodyRecorderOpen;
    private bool customMelodyRecording;
    private bool customMelodyRecorderError;
    private int customMelodySlot;
    private string customMelodyRecorderStatus = "录下一个短声音，系统会生成 5 个音高。";
    private string customMelodyDeviceName = "";
    private AudioClip customMelodyCaptureClip;
    private float customMelodyRecordingStartedAt;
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
    private float mixStartedAt;
    private float mixElapsedSeconds;
    private int cash = 120;
    private int releaseIncome;
    private int releaseFanGain;
    private int releaseLabelGain;
    private int fans = 3;
    private int labelHealth = 18;
    private int daysLeft = 7;
    private int plays;
    private int rating;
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
    private static readonly string[] FanCommentIds =
        { "@dayone_dre", "@basementangel", "@nightbus.mp3" };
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
    private Texture2D dissBattleStagePlateTexture;
    private Texture2D dissCrowdFramesTexture;
    private Texture2D dissForegroundCrowdFramesTexture;
    private Texture2D dissPlayerFramesTexture;
    private Texture2D dissOpponentFramesTexture;
    private Texture2D dissNoteArrowTexture;
    private Texture2D dissNoteImpactFramesTexture;
    private Texture2D dissRecordButtonPressedPatchTexture;
    private Texture2D customMelodySamplerPlateTexture;
    private Texture2D careerCityMapTexture;
    private Texture2D careerCityLockMaskTexture;
    private Texture2D careerMapLauncherIconTexture;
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
        // Always begin a fresh application session at the opening comic.
        // This is explicit because projects migrated from Tuanjie can retain
        // play-mode object state when domain/scene reload settings are imported.
        showingPrologue = true;
        prologuePage = 0;
        playerId = "";
        prologuePanelRevealAt = Time.unscaledTime;
        masterVolume = Mathf.Clamp01(
            PlayerPrefs.GetFloat(MasterVolumePreference, .82f));
        volumeBeforeMute = masterVolume > .001f ? masterVolume : .82f;
        AudioListener.volume = masterVolume;
        // Follow the operating-system language until the player explicitly
        // chooses a language in Settings. Merely saving volume/fullscreen must
        // not turn an automatically detected language into a permanent choice.
        if (PlayerPrefs.GetInt(LanguageChosenPreference, 0) == 1 &&
            PlayerPrefs.HasKey(LanguagePreference))
            gameLanguageIndex = Mathf.Clamp(
                PlayerPrefs.GetInt(LanguagePreference),
                0, gameLanguageNames.Length - 1);
        else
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
        dissOpponentVoiceSource = gameObject.AddComponent<AudioSource>();
        phoneNotificationSource = gameObject.AddComponent<AudioSource>();
        releaseSfxSource = gameObject.AddComponent<AudioSource>();
        beatSource.loop = true;
        beatSource.volume = 0.55f;
        vocalSource.volume = 1f;
        padSource.volume = .82f;
        dialogueSource.playOnAwake = false;
        dialogueSource.volume = .26f;
        dissOpponentVoiceSource.playOnAwake = false;
        dissOpponentVoiceSource.loop = false;
        dissOpponentVoiceSource.spatialBlend = 0f;
        dissOpponentVoiceSource.volume = .96f;
        dissOpponentVoiceSource.pitch = .94f;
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
        dissBattleStagePlateTexture =
            Resources.Load<Texture2D>("UI/DissBattleStagePlate");
        dissCrowdFramesTexture = Resources.Load<Texture2D>("UI/DissCrowdFrames");
        dissForegroundCrowdFramesTexture =
            Resources.Load<Texture2D>("UI/DissForegroundCrowdFrames");
        dissPlayerFramesTexture = Resources.Load<Texture2D>("UI/DissPlayerFrames");
        dissOpponentFramesTexture =
            Resources.Load<Texture2D>("UI/DissOpponentFrames");
        dissNoteArrowTexture = Resources.Load<Texture2D>("UI/DissNoteArrow");
        dissNoteImpactFramesTexture =
            Resources.Load<Texture2D>("UI/DissNoteImpactFrames");
        dissRecordButtonPressedPatchTexture =
            Resources.Load<Texture2D>("UI/DissRecordButtonPressedPatch");
        ConfigureDissAnimationTexture(dissCrowdFramesTexture);
        ConfigureDissAnimationTexture(dissForegroundCrowdFramesTexture);
        ConfigureDissAnimationTexture(dissPlayerFramesTexture);
        ConfigureDissAnimationTexture(dissOpponentFramesTexture);
        ConfigureDissAnimationTexture(dissNoteArrowTexture);
        ConfigureDissAnimationTexture(dissNoteImpactFramesTexture);
        ConfigureDissAnimationTexture(dissRecordButtonPressedPatchTexture);
        customMelodySamplerPlateTexture =
            Resources.Load<Texture2D>("UI/CustomMelodySamplerPlate");
        careerCityMapTexture = Resources.Load<Texture2D>("UI/CareerCityMap");
        careerMapLauncherIconTexture =
            Resources.Load<Texture2D>("UI/CareerMapLauncherIcon");
        if (careerCityMapTexture != null)
        {
            careerCityMapTexture.filterMode = FilterMode.Point;
            careerCityMapTexture.wrapMode = TextureWrapMode.Clamp;
        }
        if (careerMapLauncherIconTexture != null)
        {
            careerMapLauncherIconTexture.filterMode = FilterMode.Point;
            careerMapLauncherIconTexture.wrapMode = TextureWrapMode.Clamp;
        }
        if (settingsButtonIconTexture != null)
        {
            settingsButtonIconTexture.filterMode = FilterMode.Point;
            settingsButtonIconTexture.wrapMode = TextureWrapMode.Clamp;
        }
        handCursorTexture = BuildPixelHandCursor();
        studioLampGlowTexture = BuildStudioLampGlowTexture();
        LoadRealDrumKit();
        LoadCustomMelodySamples();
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
        StopCustomMelodyCapture(true);
        CancelLiveTranscription(false);
        CancelFinalTranscription();
        StopQwenLiveServer();
        StopBundledOllamaServer();
        StopOpponentDissVoice();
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
        if (careerCityLockMaskTexture != null)
            Destroy(careerCityLockMaskTexture);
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
            if (customMelodyRecorderOpen)
                CloseCustomMelodyRecorder();
            else if (settingsOpen)
                CloseSettings();
            else if (cityMapOpen)
                cityMapOpen = false;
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
        if (customMelodyRecording &&
            Time.unscaledTime - customMelodyRecordingStartedAt >=
            CustomMelodySampleMaxSeconds)
            FinishCustomMelodyRecording();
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
        UpdateBeatPad();
        UpdateBeatGame();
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
        var productionFlowPage = !showingPrologue &&
                                 (stage == Stage.Beat || stage == Stage.Lyrics ||
                                  stage == Stage.Record || stage == Stage.Mix ||
                                  stage == Stage.Release);
        // Production hardware ends at y=708. It previously used the studio's
        // 760-high canvas, leaving a detached 52 px footer below the machine.
        var canvasHeight = productionFlowPage ? 708f : 760f;
        Cursor.SetCursor(null, Vector2.zero, CursorMode.Auto);
        var scale = Mathf.Min(Screen.width / 1180f, Screen.height / canvasHeight);
        var oldMatrix = GUI.matrix;
        GUI.matrix = Matrix4x4.TRS(
            new Vector3((Screen.width - 1180f * scale) * 0.5f,
                (Screen.height - canvasHeight * scale) * 0.5f, 0),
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
            GUI.enabled = !phoneOpen && !storeOpen && !tutorialRunActive &&
                          !customMelodyRecorderOpen;
            var fullHardwarePage = showingPrologue ||
                                   stage == Stage.Beat || stage == Stage.Lyrics ||
                                   stage == Stage.Record || stage == Stage.Mix ||
                                   stage == Stage.Release;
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
            }
            GUILayout.EndArea();
            GUI.enabled = true;
        }

        if (!showingPrologue && productionFlowPage && !phoneOpen && !storeOpen)
            DrawProgress();

        if (!showingPrologue && stage == Stage.Beat)
        {
            GUI.enabled = !phoneOpen && !storeOpen && !tutorialRunActive &&
                          !customMelodyRecorderOpen;
            DrawBeatAdvanceButton();
            GUI.enabled = true;
        }

        if (customMelodyRecorderOpen && stage == Stage.Beat && !showingPrologue)
            DrawCustomMelodyRecorder();

        if (!showingPrologue && stage == Stage.Brief && !dissBattleOpen &&
            !cityMapOpen)
            DrawPhone();
        if (!showingPrologue && !dissBattleOpen &&
            !cityMapOpen &&
            stage != Stage.Beat && stage != Stage.Lyrics &&
            stage != Stage.Record && stage != Stage.Mix &&
            stage != Stage.Release)
        {
            GUI.enabled = !tutorialRunActive;
            DrawStore();
            GUI.enabled = true;
        }

        if (!studioHub && !showingPrologue && !productionFlowPage)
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
        if (studioHub && cityMapOpen && !dissBattleOpen)
            DrawCareerCityMap();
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

    private static Rect SettingsDisplayRect(Rect panel)
    {
        return new Rect(panel.x + 42f, panel.y + 264f, 240f, 40f);
    }

    private static Rect SettingsQuitRect(Rect panel)
    {
        return new Rect(panel.x + 42f, panel.yMax - 52f, 180f, 36f);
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

        if (SettingsQuitRect(panel).Contains(pointer))
        {
            Application.Quit();
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#endif
            currentEvent.Use();
            return;
        }

        if (SettingsDisplayRect(panel).Contains(pointer))
        {
            ToggleFullscreen();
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
        PlayerPrefs.SetInt(LanguageChosenPreference, 1);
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
        if (PlayerPrefs.GetInt(LanguageChosenPreference, 0) == 1)
            PlayerPrefs.SetInt(LanguagePreference, gameLanguageIndex);
        PlayerPrefs.Save();
    }

    private void ToggleFullscreen()
    {
        if (Screen.fullScreenMode == FullScreenMode.Windowed ||
            Screen.fullScreenMode == FullScreenMode.MaximizedWindow)
        {
            Screen.SetResolution(
                Display.main.systemWidth,
                Display.main.systemHeight,
                FullScreenMode.FullScreenWindow);
        }
        else
        {
            Screen.SetResolution(1600, 900, FullScreenMode.Windowed);
        }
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

        // ── Display mode ──
        var isWindowed = Screen.fullScreenMode == FullScreenMode.Windowed ||
                         Screen.fullScreenMode == FullScreenMode.MaximizedWindow;
        DrawPinnedLabel(new Rect(panel.x + 42f, panel.y + 252f, 300f, 30f),
            SettingsText("显示模式", "DISPLAY MODE"),
            phoneContactNameStyle, beatLavender);
        var displayRect = SettingsDisplayRect(panel);
        DrawSettingsChoice(displayRect,
            isWindowed
                ? SettingsText("窗口模式 ▣", "WINDOWED ▣")
                : SettingsText("全屏 ■", "FULLSCREEN ■"),
            true, false);

        // ── Quit ──
        var quitRect = SettingsQuitRect(panel);
        var quitHovered = quitRect.Contains(Event.current.mousePosition);
        GUI.color = quitHovered
            ? new Color(.76f, .14f, .22f)
            : new Color(.22f, .08f, .12f);
        GUI.DrawTexture(quitRect, whiteTexture);
        GUI.color = Color.white;
        DrawPinnedLabel(quitRect,
            SettingsText("退出游戏", "QUIT GAME"),
            phoneNavStyle,
            quitHovered ? Color.white : beatRose);
        if (quitHovered) UseHandCursor(quitRect);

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
        var displayHovered = SettingsDisplayRect(panel)
            .Contains(Event.current.mousePosition);
        if (displayHovered) UseHandCursor(SettingsDisplayRect(panel));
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
                StopBeatboxRecording();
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
        var playerIdInputRect = new Rect(playerIdRect.x + 14f,
            playerIdRect.y, playerIdRect.width - 24f, playerIdRect.height);
        // TextField caret layout follows its padding more reliably than its
        // vertical alignment. Give this tall terminal field symmetric vertical
        // padding so the caret, entered text and placeholder share one baseline.
        var playerIdInputStyle = new GUIStyle(lyricEditorStyle)
        {
            alignment = TextAnchor.MiddleLeft,
            padding = new RectOffset(8, 14, 16, 16)
        };
        var nativeCursorColor = GUI.skin.settings.cursorColor;
        if (playerIdFocused)
            GUI.skin.settings.cursorColor = Color.clear;
        GUI.SetNextControlName("PlayerIdField");
        playerId = GUI.TextField(playerIdInputRect, playerId, 18,
            playerIdInputStyle);
        GUI.skin.settings.cursorColor = nativeCursorColor;
        if (elapsed < .12f)
            GUI.FocusControl("PlayerIdField");
        playerIdFocused = GUI.GetNameOfFocusedControl() == "PlayerIdField";
        if (playerIdFocused && Event.current.type == EventType.Repaint &&
            Mathf.Repeat(Time.unscaledTime, 1f) < .58f)
        {
            var editor = (TextEditor)GUIUtility.GetStateObject(
                typeof(TextEditor), GUIUtility.keyboardControl);
            var cursorIndex = Mathf.Clamp(editor.cursorIndex, 0, playerId.Length);
            var beforeCursor = playerId.Substring(0, cursorIndex);
            var caretMeasureStyle = new GUIStyle(playerIdInputStyle)
            {
                padding = new RectOffset(),
                margin = new RectOffset(),
                border = new RectOffset(),
                overflow = new RectOffset()
            };
            var caretX = playerIdInputRect.x + playerIdInputStyle.padding.left +
                         caretMeasureStyle.CalcSize(
                             new GUIContent(beforeCursor)).x;
            const float caretHeight = 24f;
            GUI.color = new Color(.94f, .96f, .98f, reveal);
            GUI.DrawTexture(new Rect(caretX,
                playerIdInputRect.center.y - caretHeight * .5f,
                2f, caretHeight), whiteTexture);
            GUI.color = new Color(1f, 1f, 1f, reveal);
        }
        if (string.IsNullOrEmpty(playerId))
        {
            var placeholderStyle = new GUIStyle(playerIdInputStyle)
            {
                fontSize = 16,
                fontStyle = FontStyle.Normal,
                alignment = TextAnchor.MiddleLeft,
                clipping = TextClipping.Clip,
                wordWrap = false
            };
            var placeholderRect = playerIdInputRect;
            if (playerIdFocused)
            {
                placeholderRect.x += 8f;
                placeholderRect.width -= 8f;
            }
            DrawPinnedLabel(placeholderRect,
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
        if (tutorialRunActive) return;
        var cnLabels = new[] { "BEAT", "歌词", "录音", "混音", "发布" };
        var enLabels = new[] { "BEAT", "LYRICS", "RECORD", "MIX", "RELEASE" };
        var labels = UsesEnglishContent() ? enLabels : cnLabels;
        // Stage.Brief is the studio task board and is intentionally excluded;
        // the production journey starts when the player opens the Beat page.
        var current = Mathf.Clamp((int)stage - (int)Stage.Beat, 0, labels.Length - 1);
        // Every production machine starts below this strip. The progress UI
        // never redraws or covers the original hardware artwork.
        // A shallow rack chassis visually connects the five displays to the
        // machine below without borrowing or replacing any page texture.
        // The progress rack ends with step five. The settings cog remains a
        // separate floating control, so the lower rail no longer looks like
        // an empty sixth step.
        DrawBeatChassisPanel(new Rect(12f, 2f, 1096f, 50f), true);
        var barY = 7f;
        var startX = 26f;
        var totalW = 1074f;
        var segW = (totalW - (labels.Length - 1) * 6f) / labels.Length;
        var progressLabelStyle = new GUIStyle(beatHardwareSmallLabelStyle)
        {
            fontSize = 12,
            alignment = TextAnchor.MiddleLeft,
            clipping = TextClipping.Clip,
            wordWrap = false,
            padding = new RectOffset(0, 0, 0, 0)
        };

        for (var i = 0; i < labels.Length; i++)
        {
            var x = startX + i * (segW + 6f);
            var done = i < current;
            var active = i == current;

            // Recessed CRT window with a tiny state lamp, matching the
            // cassette-era display modules used throughout the studio.
            var screen = new Rect(x, barY, segW, 32f);
            GUI.color = new Color(.006f, .009f, .018f, .97f);
            GUI.DrawTexture(screen, whiteTexture);
            GUI.color = new Color(.26f, .22f, .34f, .92f);
            GUI.DrawTexture(new Rect(screen.x, screen.y, screen.width, 1f), whiteTexture);
            GUI.DrawTexture(new Rect(screen.x, screen.y, 1f, screen.height), whiteTexture);
            GUI.color = new Color(.008f, .006f, .014f, .96f);
            GUI.DrawTexture(new Rect(screen.x + 3f, screen.y + 3f,
                screen.width - 6f, screen.height - 6f), whiteTexture);

            var stateColor = active ? beatIce : done
                ? new Color(.58f, .82f, .43f) : new Color(.29f, .25f, .36f);
            if (active)
            {
                GUI.color = new Color(beatIce.r, beatIce.g, beatIce.b, .28f);
                GUI.DrawTexture(new Rect(screen.x + 6f, screen.y + 7f, 17f, 17f), whiteTexture);
            }
            GUI.color = new Color(stateColor.r, stateColor.g, stateColor.b,
                active ? 1f : done ? .78f : .76f);
            GUI.DrawTexture(new Rect(screen.x + 10f, screen.y + 11f, 9f, 9f), whiteTexture);
            GUI.color = new Color(stateColor.r, stateColor.g, stateColor.b,
                active ? .72f : .38f);
            GUI.DrawTexture(new Rect(screen.x + 26f, screen.y + 7f,
                1f, screen.height - 14f), whiteTexture);
            if (active)
            {
                GUI.color = beatIce;
                GUI.DrawTexture(new Rect(screen.x + 4f, screen.yMax - 3f,
                    screen.width - 8f, 2f), whiteTexture);
            }

            // The state-lamp tint must not multiply the text colour. Without
            // this reset, inactive captions become almost black on the CRT.
            GUI.color = Color.white;
            var labelColor = active ? new Color(.82f, .98f, 1f) : done
                ? new Color(.68f, .88f, .57f) : new Color(.66f, .61f, .75f);
            var labelRect = new Rect(screen.x + 36f, screen.y + 2f,
                screen.width - 42f, 28f);
            var labelText = $"0{i + 1}  {labels[i]}";
            var fittedLabelStyle = new GUIStyle(progressLabelStyle);
            var labelContent = new GUIContent(labelText);
            while (fittedLabelStyle.fontSize > 8 &&
                   fittedLabelStyle.CalcSize(labelContent).x > labelRect.width)
                fittedLabelStyle.fontSize--;
            DrawPinnedLabel(labelRect, labelText,
                fittedLabelStyle, labelColor);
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

        // DrawBeatSectionTitle(165f, 188f, 282f, "DRUMS", null);
        DrawBeatSectionTitle(1112f, 1136f, 282f,
            null, "HIGHER = BRIGHTER");
        if (!tutorialRunActive)
        {
            DrawMelodyVolumeControl();
            var sampleButton = BeatPlateRect(1192f, 252f, 178f, 55f);
            if (DrawCustomSamplerLauncher(sampleButton))
                OpenCustomMelodyRecorder();
        }

        tutorialMelodyTabRect = TutorialContentRect(BeatPlateRect(1090f, 244f, 505f, 92f));
        DrawBeatDrumRack(BeatPlateRect(120f, 335f, 955f, 375f));
        DrawMelodyRoll(BeatPlateRect(1090f, 335f, 505f, 375f));

        DrawBeatPadButton();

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

    private bool DrawCustomSamplerLauncher(Rect rect)
    {
        var interactive = GUI.enabled;
        var hovered = interactive && rect.Contains(Event.current.mousePosition);
        var pressed = hovered && Event.current.type == EventType.MouseDown &&
                      Event.current.button == 0;
        var drawn = new Rect(rect.x, rect.y + (pressed ? 1.5f : 0f),
            rect.width, rect.height);
        if (customMelodySamplerPlateTexture != null)
        {
            // Reuse the physical RECORD key from the sampler artwork so the
            // launcher and the modal are visibly the same piece of hardware.
            var sourceUv = new Rect(
                160f / 1440f,
                1f - (881f + 142f) / 1080f,
                438f / 1440f,
                142f / 1080f);
            GUI.color = Color.white;
            GUI.DrawTextureWithTexCoords(drawn,
                customMelodySamplerPlateTexture, sourceUv, true);
        }
        else
        {
            return DrawBeatHardwareButton(drawn, "REC SAMPLE", false);
        }
        if (hovered && studioLampGlowTexture != null)
        {
            GUI.color = new Color(beatRose.r, beatRose.g, beatRose.b, .18f);
            GUI.DrawTexture(new Rect(drawn.x - 5f, drawn.y - 4f,
                drawn.width + 10f, drawn.height + 8f), studioLampGlowTexture);
        }
        if (hovered)
        {
            GUI.color = new Color(beatRose.r, beatRose.g, beatRose.b, .12f);
            GUI.DrawTexture(new Rect(drawn.x + 4f, drawn.y + 4f,
                drawn.width - 8f, drawn.height - 8f), whiteTexture);
            UseHandCursor(rect);
        }
        GUI.color = Color.white;
        return GUI.Button(rect, new GUIContent("",
            SettingsText(
                "录制一个声音，自动生成 5 个旋律音高。",
                "Record one sound and map it across 5 melody pitches.")),
            GUIStyle.none);
    }

    private void OpenCustomMelodyRecorder()
    {
        customMelodyRecorderOpen = true;
        customMelodyRecorderError = false;
        customMelodyRecorderStatus = SettingsText(
            "录下哼唱、敲击或任何短声音，系统会自动生成 5 个音高。",
            "RECORD A HUM, HIT, OR ANY SHORT SOUND. IT WILL BE MAPPED ACROSS 5 PITCHES.");
        customMelodySlot = 0;
        if (beatSource != null) beatSource.Pause();
        if (padSource != null) padSource.Stop();
    }

    private void CloseCustomMelodyRecorder()
    {
        StopCustomMelodyCapture(true);
        customMelodyRecorderOpen = false;
        if (stage == Stage.Beat)
            RestartBeatFromDownbeat();
        status = SettingsText(
            "采样器已关闭 · 自录音色已经保留",
            "SAMPLER CLOSED · YOUR RECORDED SOUNDS ARE SAVED");
    }

    private void DrawCustomMelodyRecorder()
    {
        GUI.enabled = true;
        GUI.color = new Color(0f, 0f, 0f, .88f);
        GUI.DrawTexture(new Rect(0f, 0f, 1180f, 664f), whiteTexture);
        GUI.color = Color.white;
        var plate = new Rect(150f, 2f, 880f, 660f);
        if (customMelodySamplerPlateTexture != null)
            GUI.DrawTexture(plate, customMelodySamplerPlateTexture,
                ScaleMode.StretchToFill, true);
        else
        {
            DrawBeatChassisPanel(plate, true);
            GUI.Label(new Rect(plate.x + 34f, plate.y + 24f,
                    plate.width - 68f, 40f),
                "MELODY // CUSTOM SAMPLER", beatHeaderStyle);
        }

        var selectedHasSample = customMelodySamples[0] != null &&
                                customMelodySamples[0].Length > 1;
        var elapsed = customMelodyRecording
            ? Mathf.Clamp(Time.unscaledTime - customMelodyRecordingStartedAt,
                0f, CustomMelodySampleMaxSeconds)
            : 0f;
        var inputLevel = 0f;
        if (customMelodyRecording && customMelodyCaptureClip != null)
        {
            var position = CurrentCustomMelodyCapturePosition();
            if (position > 0)
                inputLevel = Mathf.Clamp01(
                    MeasureRecentInputLevel(customMelodyCaptureClip, position) * 18f);
        }

        DrawCustomSamplerWaveform(
            CustomSamplerRect(plate, 158f, 174f, 575f, 160f),
            inputLevel, selectedHasSample);
        var counter = CustomSamplerRect(plate, 274f, 342f, 324f, 42f);
        GUI.color = new Color(.004f, .020f, .026f, .96f);
        GUI.DrawTexture(counter, whiteTexture);
        DrawPinnedLabel(counter,
            $"{elapsed:00.0} / {CustomMelodySampleMaxSeconds:00.0} SEC",
            beatHardwareLabelStyle, beatIce);

        DrawCustomSamplerInputMeter(
            CustomSamplerRect(plate, 963f, 303f, 270f, 78f), inputLevel);
        var stateRect = CustomSamplerRect(plate, 157f, 558f, 174f, 58f);
        GUI.color = new Color(.012f, .018f, .024f, .96f);
        GUI.DrawTexture(stateRect, whiteTexture);
        DrawPinnedLabel(stateRect,
            customMelodyRecording ? "SAMPLING" : customMelodyRecorderError ? "ERROR" :
                selectedHasSample ? "READY" : "EMPTY",
            beatHardwareSmallLabelStyle,
            customMelodyRecording || customMelodyRecorderError ? beatRose :
                selectedHasSample ? acid : beatLavender);
        GUI.Label(stateRect, new GUIContent("", customMelodyRecorderStatus),
            GUIStyle.none);

        if (selectedHasSample || customMelodyRecording)
        {
            var pitchXs = new[] { 408f, 579f, 748f, 915f, 1081f };
            for (var pitch = 0; pitch < pitchXs.Length; pitch++)
            {
                var pitchScreen = CustomSamplerRect(plate,
                    pitchXs[pitch], 690f, 91f, 130f);
                var pulse = customMelodyRecording
                    ? .06f + inputLevel * .14f
                    : .055f + .025f * Mathf.Sin(Time.unscaledTime * 2.2f + pitch);
                GUI.color = new Color(beatIce.r, beatIce.g, beatIce.b, pulse);
                GUI.DrawTexture(pitchScreen, whiteTexture);
            }
        }

        var recordRect = CustomSamplerRect(plate, 160f, 881f, 438f, 142f);
        var previewRect = CustomSamplerRect(plate, 640f, 881f, 342f, 142f);
        var closeRect = CustomSamplerRect(plate, 1010f, 881f, 310f, 142f);
        if (DrawCustomSamplerHotspot(recordRect, customMelodyRecording,
                beatRose, customMelodyRecording ? "STOP & SAVE" : "RECORD"))
        {
            if (customMelodyRecording) FinishCustomMelodyRecording();
            else StartCustomMelodyRecording();
        }
        GUI.enabled = !customMelodyRecording && selectedHasSample;
        if (DrawCustomSamplerHotspot(previewRect, false, beatIce, "PREVIEW"))
        {
            melodyInstrument = CustomMelodyInstrumentStart;
            padPreviewStyle = -1;
            PreviewSelectedMelodyInstrument();
        }
        GUI.enabled = true;
        if (DrawCustomSamplerHotspot(closeRect, false, beatLavender, "CLOSE"))
            CloseCustomMelodyRecorder();
        GUI.color = Color.white;
    }

    private static Rect CustomSamplerRect(Rect plate, float sourceX,
        float sourceY, float sourceWidth, float sourceHeight)
    {
        const float sourceCanvasWidth = 1440f;
        const float sourceCanvasHeight = 1080f;
        return new Rect(
            plate.x + sourceX / sourceCanvasWidth * plate.width,
            plate.y + sourceY / sourceCanvasHeight * plate.height,
            sourceWidth / sourceCanvasWidth * plate.width,
            sourceHeight / sourceCanvasHeight * plate.height);
    }

    private void DrawCustomSamplerWaveform(Rect rect, float inputLevel,
        bool hasSample)
    {
        GUI.color = new Color(.002f, .018f, .023f, .96f);
        GUI.DrawTexture(rect, whiteTexture);
        const int bars = 88;
        for (var bar = 0; bar < bars; bar++)
        {
            var normalized = bar / (float)(bars - 1);
            float amplitude;
            if (customMelodyRecording)
            {
                var carrier = .25f + .75f * Mathf.Abs(Mathf.Sin(
                    normalized * 29f + Time.unscaledTime * 5.4f));
                amplitude = inputLevel * carrier;
            }
            else if (hasSample)
            {
                var sample = customMelodySamples[0];
                var index = Mathf.Clamp(Mathf.RoundToInt(normalized *
                    (sample.Length - 1)), 0, sample.Length - 1);
                var radius = Mathf.Max(1, sample.Length / bars / 2);
                amplitude = 0f;
                for (var offset = -radius; offset <= radius; offset +=
                         Mathf.Max(1, radius / 5))
                    amplitude = Mathf.Max(amplitude,
                        Mathf.Abs(sample[Mathf.Clamp(index + offset,
                            0, sample.Length - 1)]));
                amplitude = Mathf.Clamp01(amplitude);
            }
            else
            {
                amplitude = .03f + Hash01(bar * 37 + 5) * .025f;
            }
            var height = Mathf.Max(1f, amplitude * rect.height * .88f);
            GUI.color = new Color(beatIce.r, beatIce.g, beatIce.b,
                hasSample || customMelodyRecording ? .92f : .20f);
            GUI.DrawTexture(new Rect(rect.x + bar * rect.width / bars,
                rect.center.y - height * .5f,
                Mathf.Max(1f, rect.width / bars * .56f), height), whiteTexture);
        }
        GUI.color = new Color(beatIce.r, beatIce.g, beatIce.b, .22f);
        GUI.DrawTexture(new Rect(rect.x, rect.center.y, rect.width, 1f), whiteTexture);
        GUI.color = Color.white;
    }

    private void DrawCustomSamplerInputMeter(Rect rect, float level)
    {
        GUI.color = new Color(.006f, .012f, .018f, .92f);
        GUI.DrawTexture(rect, whiteTexture);
        const int segments = 18;
        for (var row = 0; row < 2; row++)
        for (var segment = 0; segment < segments; segment++)
        {
            var active = segment / (float)segments <= level;
            GUI.color = !active ? new Color(.055f, .075f, .065f) :
                segment > 15 ? beatRose : segment > 12 ? new Color(.92f, .72f, .18f) : acid;
            GUI.DrawTexture(new Rect(
                rect.x + rect.width * .08f + segment * rect.width * .049f,
                rect.y + rect.height * (.26f + row * .42f),
                rect.width * .035f, rect.height * .18f), whiteTexture);
        }
        GUI.color = Color.white;
    }

    private bool DrawCustomSamplerHotspot(Rect rect, bool active,
        Color accent, string tooltip)
    {
        var interactive = GUI.enabled;
        var hovered = interactive && rect.Contains(Event.current.mousePosition);
        if ((active || hovered) && studioLampGlowTexture != null)
        {
            GUI.color = new Color(accent.r, accent.g, accent.b,
                active ? .20f + .08f * Mathf.Sin(Time.unscaledTime * 7f) : .14f);
            GUI.DrawTexture(new Rect(rect.x - 8f, rect.y - 7f,
                rect.width + 16f, rect.height + 14f), studioLampGlowTexture);
        }
        if (active || hovered)
        {
            GUI.color = new Color(accent.r, accent.g, accent.b,
                hovered ? .20f : .12f);
            GUI.DrawTexture(new Rect(rect.x + 6f, rect.y + 6f,
                rect.width - 12f, rect.height - 12f), whiteTexture);
        }
        GUI.color = Color.white;
        if (hovered) UseHandCursor(rect);
        return GUI.Button(rect, new GUIContent("", tooltip), GUIStyle.none);
    }

    private void StartCustomMelodyRecording()
    {
        if (customMelodyRecording) return;
        string[] devices;
        try
        {
            devices = Microphone.devices;
        }
        catch (Exception exception)
        {
            customMelodyRecorderError = true;
            customMelodyRecorderStatus = SettingsText(
                $"麦克风无法启动：{exception.Message}",
                $"MICROPHONE ERROR: {exception.Message}");
            return;
        }
        if (devices == null || devices.Length == 0)
        {
            customMelodyRecorderError = true;
            customMelodyRecorderStatus = SettingsText(
                "没有检测到麦克风。", "NO MICROPHONE DETECTED.");
            return;
        }

        StopCustomMelodyCapture(true);
        customMelodyDeviceName = devices[0];
        try
        {
            customMelodyCaptureClip = Microphone.Start(customMelodyDeviceName,
                false, Mathf.CeilToInt(CustomMelodySampleMaxSeconds) + 1,
                MicrophoneSampleRate);
        }
        catch (Exception exception)
        {
            customMelodyRecorderError = true;
            customMelodyCaptureClip = null;
            customMelodyDeviceName = "";
            customMelodyRecorderStatus = SettingsText(
                $"无法打开麦克风：{exception.Message}",
                $"COULD NOT OPEN MIC: {exception.Message}");
            return;
        }
        customMelodyRecording = customMelodyCaptureClip != null;
        if (!customMelodyRecording)
        {
            customMelodyRecorderError = true;
            customMelodyDeviceName = "";
            customMelodyRecorderStatus = SettingsText(
                "麦克风没有返回录音缓冲区。",
                "THE MICROPHONE DID NOT RETURN A RECORDING BUFFER.");
            return;
        }
        customMelodyRecorderError = false;
        customMelodyRecordingStartedAt = Time.unscaledTime;
        customMelodyRecorderStatus = SettingsText(
            "正在录入 MY SAMPLE · 发出一个短声音",
            "RECORDING MY SAMPLE · MAKE ONE SHORT SOUND");
    }

    private int CurrentCustomMelodyCapturePosition()
    {
        if (string.IsNullOrEmpty(customMelodyDeviceName) ||
            customMelodyCaptureClip == null) return 0;
        try
        {
            return Mathf.Max(0, Microphone.GetPosition(customMelodyDeviceName));
        }
        catch
        {
            return 0;
        }
    }

    private void FinishCustomMelodyRecording()
    {
        if (!customMelodyRecording || customMelodyCaptureClip == null) return;
        var clip = customMelodyCaptureClip;
        var frames = Mathf.Clamp(CurrentCustomMelodyCapturePosition(), 0, clip.samples);
        var channels = Mathf.Max(1, clip.channels);
        var interleaved = frames > 0 ? new float[frames * channels] : null;
        var read = interleaved != null && clip.GetData(interleaved, 0);
        StopCustomMelodyCapture(false);
        if (!read || frames < Mathf.RoundToInt(MicrophoneSampleRate * .08f))
        {
            customMelodyRecorderError = true;
            customMelodyRecorderStatus = SettingsText(
                "没有录到足够的声音，请重试。",
                "NOT ENOUGH AUDIO WAS CAPTURED. TRY AGAIN.");
            Destroy(clip);
            return;
        }

        var mono = new float[frames];
        for (var frame = 0; frame < frames; frame++)
        {
            var sum = 0f;
            for (var channel = 0; channel < channels; channel++)
                sum += interleaved[frame * channels + channel];
            mono[frame] = sum / channels;
        }
        var processed = PrepareCustomMelodySample(mono);
        Destroy(clip);
        if (processed == null || processed.Length < 2)
        {
            customMelodyRecorderError = true;
            customMelodyRecorderStatus = SettingsText(
                "声音太小了 · 靠近麦克风再录一次。",
                "TOO QUIET · MOVE CLOSER TO THE MICROPHONE.");
            return;
        }

        customMelodySamples[customMelodySlot] = processed;
        customMelodyRecorderError = false;
        customMelodySampleRoots[customMelodySlot] =
            EstimateCustomSampleRoot(processed);
        var instrument = CustomMelodyInstrumentStart + customMelodySlot;
        melodyInstrumentUnlocked[instrument] = true;
        melodyInstrument = instrument;
        SaveCustomMelodySample(customMelodySlot);
        padPreviewStyle = -1;
        RebuildBeat();
        if (beatSource != null) beatSource.Pause();
        PreviewSelectedMelodyInstrument();
        customMelodyRecorderStatus = SettingsText(
            "MY SAMPLE 已保存 · 已自动映射成 5 个旋律音高",
            "MY SAMPLE SAVED · AUTOMATICALLY MAPPED ACROSS 5 MELODY PITCHES");
        status = "MELODY · MY SAMPLE";
    }

    private void StopCustomMelodyCapture(bool destroyClip)
    {
        if (!string.IsNullOrEmpty(customMelodyDeviceName))
        {
            try
            {
                if (Microphone.IsRecording(customMelodyDeviceName))
                    Microphone.End(customMelodyDeviceName);
            }
            catch
            {
                // The device may disappear while the sampler is open.
            }
        }
        customMelodyRecording = false;
        customMelodyDeviceName = "";
        if (destroyClip && customMelodyCaptureClip != null)
            Destroy(customMelodyCaptureClip);
        customMelodyCaptureClip = null;
    }

    private static float[] PrepareCustomMelodySample(float[] source)
    {
        if (source == null || source.Length < 2) return null;
        var mean = 0f;
        var peak = 0f;
        for (var i = 0; i < source.Length; i++) mean += source[i];
        mean /= source.Length;
        for (var i = 0; i < source.Length; i++)
            peak = Mathf.Max(peak, Mathf.Abs(source[i] - mean));
        if (peak < .008f) return null;

        // Only remove true room silence. A recorded hum or spoken texture often
        // has a quiet tail that is part of the timbre and must not be discarded.
        var threshold = Mathf.Max(.004f, peak * .025f);
        var first = 0;
        while (first < source.Length &&
               Mathf.Abs(source[first] - mean) < threshold) first++;
        var last = source.Length - 1;
        while (last > first && Mathf.Abs(source[last] - mean) < threshold) last--;
        var padding = Mathf.RoundToInt(MicrophoneSampleRate * .030f);
        first = Mathf.Max(0, first - padding);
        last = Mathf.Min(source.Length - 1, last + padding);
        if (last - first < Mathf.RoundToInt(MicrophoneSampleRate * .06f)) return null;

        var result = new float[last - first + 1];
        var gain = .88f / peak;
        for (var i = 0; i < result.Length; i++)
            result[i] = Mathf.Clamp((source[first + i] - mean) * gain, -.96f, .96f);
        var fade = Mathf.Min(Mathf.RoundToInt(MicrophoneSampleRate * .008f),
            result.Length / 3);
        for (var i = 0; i < fade; i++)
        {
            var amount = i / (float)Mathf.Max(1, fade);
            result[i] *= amount;
            result[result.Length - 1 - i] *= amount;
        }
        return result;
    }

    private static float EstimateCustomSampleRoot(float[] sample)
    {
        if (sample == null || sample.Length < 1024) return 220f;
        var window = Mathf.Min(4096, sample.Length);
        var start = Mathf.Max(0, (sample.Length - window) / 3);
        var minimumLag = Mathf.RoundToInt(MicrophoneSampleRate / 700f);
        var maximumLag = Mathf.Min(window / 2,
            Mathf.RoundToInt(MicrophoneSampleRate / 70f));
        var bestLag = 0;
        var bestCorrelation = 0f;
        for (var lag = minimumLag; lag <= maximumLag; lag++)
        {
            var correlation = 0f;
            for (var i = 0; i < window - lag; i++)
                correlation += sample[start + i] * sample[start + i + lag];
            if (correlation <= bestCorrelation) continue;
            bestCorrelation = correlation;
            bestLag = lag;
        }
        if (bestLag <= 0) return 220f;
        return Mathf.Clamp(MicrophoneSampleRate / (float)bestLag, 70f, 700f);
    }

    private static string CustomMelodySamplePath(int slot)
    {
        return Path.Combine(Application.persistentDataPath,
            $"custom_melody_{slot + 1}.sample");
    }

    private void SaveCustomMelodySample(int slot)
    {
        if (slot < 0 || slot >= CustomMelodySlotCount ||
            customMelodySamples[slot] == null) return;
        try
        {
            using (var writer = new BinaryWriter(File.Open(
                       CustomMelodySamplePath(slot), FileMode.Create)))
            {
                writer.Write(0x524F4453); // RODS / RapOrDie sample
                writer.Write(1);
                writer.Write(customMelodySampleRoots[slot]);
                writer.Write(customMelodySamples[slot].Length);
                foreach (var value in customMelodySamples[slot])
                    writer.Write(value);
            }
        }
        catch (Exception exception)
        {
            Debug.LogWarning($"Could not save custom melody slot {slot + 1}: {exception.Message}");
        }
    }

    private void LoadCustomMelodySamples()
    {
        for (var slot = 0; slot < CustomMelodySlotCount; slot++)
        {
            var path = CustomMelodySamplePath(slot);
            if (!File.Exists(path)) continue;
            try
            {
                using (var reader = new BinaryReader(File.OpenRead(path)))
                {
                    if (reader.ReadInt32() != 0x524F4453 || reader.ReadInt32() != 1)
                        continue;
                    var root = reader.ReadSingle();
                    var length = reader.ReadInt32();
                    if (length < 2 || length > MicrophoneSampleRate * 4) continue;
                    var sample = new float[length];
                    for (var i = 0; i < length; i++) sample[i] = reader.ReadSingle();
                    customMelodySamples[slot] = sample;
                    customMelodySampleRoots[slot] = Mathf.Clamp(root, 70f, 700f);
                    melodyInstrumentUnlocked[CustomMelodyInstrumentStart + slot] = true;
                }
            }
            catch (Exception exception)
            {
                Debug.LogWarning($"Could not load custom melody slot {slot + 1}: {exception.Message}");
            }
        }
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
            case 5: return "MY SAMPLE";
            default: return "SYNTH 07";
        }
    }

    private static Rect BeatPlateLocalRect()
    {
        // Leave a dedicated strip above the untouched machine artwork.
        return new Rect(0f, 44f, 1180f, 664f);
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
        var customSlot = melodyInstrument - CustomMelodyInstrumentStart;
        var wave = customSlot >= 0 && customSlot < CustomMelodySlotCount
            ? customMelodySamples[customSlot]
            : melodyInstrument == 1 ? electricPianoWave :
            melodyInstrument == 2 ? hulusiWave :
            melodyInstrument == 3 ? acousticGuitarWave : neonDustWave;
        var frequency = melodyRoots[beatIndex] * 2f;
        var customPlaybackRate = customSlot >= 0 &&
                                 customSlot < CustomMelodySlotCount
            ? frequency / Mathf.Max(20f, customMelodySampleRoots[customSlot])
            : 1f;
        var length = customSlot >= 0 && customSlot < CustomMelodySlotCount &&
                     wave != null
            ? Mathf.Clamp(Mathf.CeilToInt(wave.Length /
                Mathf.Max(.08f, customPlaybackRate)),
                Mathf.RoundToInt(rate * .12f),
                Mathf.RoundToInt(rate * CustomMelodySampleMaxSeconds))
            : Mathf.RoundToInt(rate * .72f);
        var data = new float[length];
        for (var sample = 0; sample < length; sample++)
        {
            var t = sample / (float)rate;
            if (customSlot >= 0 && customSlot < CustomMelodySlotCount)
            {
                var envelope = Mathf.Clamp01(t * 90f) *
                               Mathf.Clamp01((length - sample) / (rate * .035f));
                data[sample] = ReadPitchedCustomMelodySample(wave,
                    customMelodySampleRoots[customSlot], frequency, t) *
                    envelope * .88f;
            }
            else if (melodyInstrument == 1)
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

    private static float ReadPitchedCustomMelodySample(float[] sample,
        float rootFrequency, float targetFrequency, float ageSeconds)
    {
        if (sample == null || sample.Length < 2) return 0f;
        var playbackRate = Mathf.Max(.08f, targetFrequency /
            Mathf.Max(20f, rootFrequency));
        var position = ageSeconds * MicrophoneSampleRate * playbackRate;
        var first = Mathf.FloorToInt(position);
        if (first < 0 || first >= sample.Length - 1) return 0f;
        return Mathf.Lerp(sample[first], sample[first + 1], position - first);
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

    private string BuildWhisperPromptArgument(bool includeLyricGuide)
    {
        // An unconstrained freestyle take must not be labelled as "rap vocal"
        // before speech is proven; that context makes ASR models invent words
        // from knocks and backing-track leakage.
        if (!transcriptionUsesLyricGuide && !dissBattleOpen)
            return "";
        return "--prompt " + QuoteProcessArgument(
            BuildWhisperPrompt(includeLyricGuide)) + " ";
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
        return new Rect(0f, 44f, 1180f, 664f);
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
        var recordStatusText = isArmingRecording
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
                            : "最多录 60 秒 // 可随时 STOP // 戴耳机识别更准";
        var recordStatusRect = RecordPlateRect(100f, 578f, 635f, 46f);
        var recordStatusStyle = new GUIStyle(phoneNavStyle)
        {
            fontSize = 10,
            alignment = TextAnchor.MiddleLeft,
            clipping = TextClipping.Clip,
            wordWrap = false,
            padding = new RectOffset(0, 0, 0, 0),
            contentOffset = Vector2.zero
        };
        var recordStatusContent = new GUIContent(recordStatusText);
        while (recordStatusStyle.fontSize > 8 &&
               recordStatusStyle.CalcSize(recordStatusContent).x >
               recordStatusRect.width)
            recordStatusStyle.fontSize--;
        GUI.Label(recordStatusRect, recordStatusContent, recordStatusStyle);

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
        return new Rect(0f, 44f, 1180f, 664f);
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
            SettingsText("卡拍", "TIMING"));
        DrawRecordMetricLabel(RecordPlateRect(1382f, 417f, 220f, 27f),
            SettingsText("FLOW", "FLOW"));
        DrawRecordMetricLabel(RecordPlateRect(1382f, 490f, 220f, 27f),
            SettingsText("能量", "ENERGY"));
        DrawRecordMetricLabel(RecordPlateRect(1382f, 562f, 220f, 27f),
            SettingsText("歌词准确", "LYRICS"));
        DrawBakedFlowValue(RecordPlateRect(1392f, 373f, 202f, 39f),
            recordingTimingScore, beatIce);
        DrawBakedFlowValue(RecordPlateRect(1392f, 446f, 202f, 39f),
            recordingFlowScore, acid);
        DrawBakedFlowValue(RecordPlateRect(1392f, 519f, 202f, 39f),
            recordingEnergyScore, new Color(.72f, 1f, .24f));
        DrawBakedFlowValue(RecordPlateRect(1392f, 591f, 202f, 39f),
            recordingLyricsAccuracyAvailable ? recordingLyricsAccuracyScore : -1,
            beatRose);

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
        var active = value >= 0;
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
        DrawPinnedLabel(rect, value < 0 ? "--" : RecordingDnaGrade(value), valueStyle,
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
        builder.Append(SettingsText("演唱指标", "VOCAL METRICS")).Append('\n');
        AppendRecordingDnaFeedMetric(builder, SettingsText("节奏", "RHYTHM"),
            recordingRhythmScore);
        AppendRecordingDnaFeedMetric(builder, "FLOW", recordingFlowScore);
        AppendRecordingDnaFeedMetric(builder, SettingsText("卡拍", "TIMING"),
            recordingTimingScore);
        AppendRecordingDnaFeedMetric(builder, SettingsText("能量", "ENERGY"),
            recordingEnergyScore);
        AppendRecordingDnaFeedMetric(builder, SettingsText("咬字", "PRONUNCIATION"),
            recordingPronunciationScore);
        AppendRecordingDnaFeedMetric(builder, SettingsText("情绪", "EMOTION"),
            recordingEmotionScore);
        builder.Append(SettingsText("歌词准确", "LYRICS ACCURACY")).Append("   ")
            .Append(recordingLyricsAccuracyAvailable
                ? RecordingDnaGrade(recordingLyricsAccuracyScore)
                : "--").Append('\n');
        AppendRecordingDnaFeedMetric(builder, SettingsText("表现", "PERFORMANCE"),
            recordingPerformanceScore);
        builder.Append('\n');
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

    private static void AppendRecordingDnaFeedMetric(StringBuilder builder,
        string label, int score)
    {
        builder.Append(label).Append("   ").Append(RecordingDnaGrade(score))
            .Append('\n');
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
        return new Rect(0f, 44f, 1180f, 664f);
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
        var elapsed = working
            ? Mathf.Max(0f, Time.realtimeSinceStartup - mixStartedAt)
            : mixElapsedSeconds;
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

        if (generation != microphoneInputGeneration)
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
               CurrentMicrophonePosition() <= 0 &&
               Time.realtimeSinceStartup - waitStarted < 2.5f)
            yield return null;

        if (generation != microphoneInputGeneration)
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
            microphoneInputClip == null)
            return;
        if (isRecording || isArmingRecording)
            return;

        var position = CurrentMicrophonePosition();
        if (position <= 0)
            return;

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
            MeasureRecentInputFeatures(microphoneInputClip, position,
                out var rawLevel, out var crestFactor,
                out var zeroCrossingRate, out var periodicity);
            var voiceOnlyLevel = Mathf.Max(0f, rawLevel - recordingGateThreshold);
            liveInputLevel = Mathf.Lerp(liveInputLevel, voiceOnlyLevel, .42f);
            // Percussive knocks have a sharp crest and little sustained vocal
            // periodicity. Require either a voiced pitch trace or a much
            // smoother speech-like waveform before it can earn rhythm points.
            var pitchedVoice = periodicity >= .16f;
            var smoothSpeech = crestFactor <= 3.8f &&
                               zeroCrossingRate >= .012f &&
                               zeroCrossingRate <= .16f;
            liveInputLikelyVoice = crestFactor <= 5.2f &&
                                   zeroCrossingRate >= .003f &&
                                   zeroCrossingRate <= .24f &&
                                   (pitchedVoice || smoothSpeech);
            if (flowVoiceGateOpen && liveInputLevel > .014f &&
                flowDetectedVoiceSeconds >= .45f)
                voiceSeenSinceSnapshot = true;
            UpdateGuidedPerformance(monitorDelta);
            if (!liveTranscriptionBusy)
                liveTranscriptionStatus = flowVoiceGateOpen && liveInputLevel > .018f
                    ? "检测到人声 · 准备下一段识别"
                    : liveInputLevel > .018f
                        ? "检测到短促声音 · 未计入演唱"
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
        MeasureRecentInputFeatures(clip, position, out var rms, out _, out _,
            out _);
        return rms;
    }

    private static void MeasureRecentInputFeatures(AudioClip clip, int position,
        out float rms, out float crestFactor, out float zeroCrossingRate,
        out float periodicity)
    {
        rms = 0f;
        crestFactor = 99f;
        zeroCrossingRate = 0f;
        periodicity = 0f;
        if (clip == null || position < 0) return;
        const int window = 2048;
        var length = Mathf.Min(window, clip.samples);
        var samples = new float[length * clip.channels];
        var offset = PositiveModulo(position - length, clip.samples);
        if (offset + length <= clip.samples)
        {
            if (!clip.GetData(samples, offset)) return;
        }
        else
        {
            var tailFrames = clip.samples - offset;
            var tail = new float[tailFrames * clip.channels];
            var head = new float[(length - tailFrames) * clip.channels];
            if (!clip.GetData(tail, offset) || !clip.GetData(head, 0)) return;
            Array.Copy(tail, 0, samples, 0, tail.Length);
            Array.Copy(head, 0, samples, tail.Length, head.Length);
        }
        var sum = 0f;
        var peak = 0f;
        var crossings = 0;
        var previous = 0f;
        for (var index = 0; index < samples.Length; index++)
        {
            sum += samples[index] * samples[index];
            peak = Mathf.Max(peak, Mathf.Abs(samples[index]));
            if (index > 0 && (previous <= 0f && samples[index] > 0f ||
                              previous >= 0f && samples[index] < 0f))
                crossings++;
            previous = samples[index];
        }
        rms = Mathf.Sqrt(sum / Mathf.Max(1, samples.Length));
        crestFactor = peak / Mathf.Max(.0001f, rms);
        zeroCrossingRate = crossings / (float)Mathf.Max(1, samples.Length - 1);

        // Normalized short-time autocorrelation. A human voice normally
        // leaves repeated pitch structure between roughly 80 and 400 Hz;
        // table taps and keyboard knocks mostly produce a single broadband
        // impulse and therefore a much lower peak correlation.
        if (rms > .001f)
        {
            var channels = Mathf.Max(1, clip.channels);
            var frames = samples.Length / channels;
            var minimumLag = Mathf.Max(2, clip.frequency / 400);
            var maximumLag = Mathf.Min(frames / 2, clip.frequency / 80);
            for (var lag = minimumLag; lag <= maximumLag; lag += 4)
            {
                double correlation = 0d;
                double energyA = 0d;
                double energyB = 0d;
                for (var frame = 0; frame < frames - lag; frame += 2)
                {
                    var a = samples[frame * channels];
                    var b = samples[(frame + lag) * channels];
                    correlation += a * b;
                    energyA += a * a;
                    energyB += b * b;
                }
                if (energyA <= 1e-9d || energyB <= 1e-9d) continue;
                periodicity = Mathf.Max(periodicity, (float)(correlation /
                    Math.Sqrt(energyA * energyB)));
            }
            periodicity = Mathf.Clamp01(periodicity);
        }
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
                    : "",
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
                            IsUsefulTranscriptForCurrentTake(payload.text,
                                liveRequest);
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
        if (!HasVerifiedVocalEvidence(false))
        {
            liveTranscriptionStatus = "短促噪声已忽略 · 等待连续人声";
            liveTranscriptionBusy = false;
            yield break;
        }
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
        if (qwenSucceeded && HasVerifiedVocalEvidence(false))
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
                            $"-l {WhisperLanguageCode()} -t 8 -bo 1 -bs 1 -sns -nth 0.45 " +
                            BuildWhisperPromptArgument(false) +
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
            if (IsUsefulTranscriptForCurrentTake(result, true))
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
        var now = Time.time;
        var rawSoundPresent = liveInputLevel > .012f;
        var risingTransient = rawSoundPresent &&
                              (flowPreviousVoiceLevel <= .011f ||
                               liveInputLevel > flowPreviousVoiceLevel * 1.42f);
        flowPreviousVoiceLevel = liveInputLevel;
        if (rawSoundPresent && liveInputLikelyVoice)
        {
            if (!flowVoiceGateOpen && flowPendingVoiceOnsetAt < 0f &&
                (risingTransient || flowVoiceCandidateSeconds <= .001f))
                flowPendingVoiceOnsetAt = now;
            flowVoiceCandidateSeconds += Mathf.Max(0f, deltaTime);
            if (flowVoiceCandidateSeconds >= .24f)
                flowVoiceGateOpen = true;
        }
        else
        {
            flowVoiceCandidateSeconds = Mathf.Max(0f,
                flowVoiceCandidateSeconds - Mathf.Max(0f, deltaTime) * 3f);
            if (flowVoiceCandidateSeconds <= .001f)
            {
                flowVoiceGateOpen = false;
                flowPendingVoiceOnsetAt = -1f;
            }
        }
        var voicePresent = rawSoundPresent && flowVoiceGateOpen;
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
        UpdateRecordingDnaLive();
        RecalculateFlowScore();

        // A candidate onset is scored only after at least 240 ms of
        // voice-like continuation. Preserve its original timestamp so the
        // validation delay does not make an on-beat syllable appear late.
        var scoredOnsetAt = -1f;
        if (voicePresent && flowPendingVoiceOnsetAt >= 0f)
        {
            scoredOnsetAt = flowPendingVoiceOnsetAt;
            flowPendingVoiceOnsetAt = -1f;
        }
        else if (voicePresent && risingTransient)
        {
            scoredOnsetAt = now;
        }
        if (scoredOnsetAt < 0f || scoredOnsetAt - flowLastOnsetAt < .16f ||
            flowRhythmAttempts >= 40)
            return;

        flowLastOnsetAt = scoredOnsetAt;
        flowRhythmAttempts++;
        var secondsPerBeat = 60f / Mathf.Max(1f, beatBpms[beatIndex]);
        var subdivision = secondsPerBeat * .5f;
        var elapsed = Mathf.Max(0f, scoredOnsetAt - recordStartedAt);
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
                Mathf.InverseLerp(1.5f, 10f,
                    flowDetectedVoiceSeconds) * 100f), 0, 100);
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
        ResetRecordingDna();
        flowDetectedVoiceSeconds = 0f;
        flowClarityTotal = 0f;
        flowClaritySamples = 0;
        flowScoreFeedback = "等待开麦";
        lastFlowScoredTranscript = "";
        flowScoreFlashUntil = 0f;
        flowPreviousVoiceLevel = 0f;
        flowLastOnsetAt = -10f;
        liveInputLikelyVoice = false;
        flowVoiceGateOpen = false;
        flowVoiceCandidateSeconds = 0f;
        flowPendingVoiceOnsetAt = -1f;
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
        UpdateRecordingDnaTextMetrics();
        var keywordBonus = flowKeywordHits > 0 ? 5f : 0f;
        flowScore = Mathf.Clamp(Mathf.RoundToInt(
            RecordingDnaOverall() +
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
        mixStartedAt = Time.realtimeSinceStartup;
        mixElapsedSeconds = 0f;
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
        // Progress is milestone-driven. There is deliberately no minimum
        // presentation delay: a take with no pending DSP or transcription can
        // finish almost immediately, while a real ASR/DSP job takes as long as
        // the machine actually needs.
        mixProgress = .08f;
        beatSource.Stop();
        vocalSource.Stop();
        yield return null;

        mixProgress = .22f;
        beatSource.volume = 0.42f;
        var requiresAutoToneRender = autoToneUnlocked && autoToneEnabled &&
                                     vocalClip != null && autoToneClip == null;
        if (requiresAutoToneRender)
            status = "正在生成 AUTO TUNE 人声……";
        vocalSource.clip = ActiveVocalClip();
        mixProgress = requiresAutoToneRender ? .68f : .58f;
        vocalSource.volume = 0.92f;
        vocalSource.pitch = 1f;
        beatSource.time = 0f;
        vocalSource.time = vocalTimingOffset < 0f ? -vocalTimingOffset : 0f;
        var dspStart = AudioSettings.dspTime + .12d;
        beatSource.PlayScheduled(dspStart);
        vocalSource.PlayScheduled(dspStart + Mathf.Max(0f, vocalTimingOffset));

        mixProgress = isTranscribing ? .78f : .92f;
        while (isMixing && isTranscribing)
        {
            // ASR does not expose reliable fractional progress, so stay on its
            // real milestone instead of inventing a time-based percentage.
            mixElapsedSeconds = Mathf.Max(0f,
                Time.realtimeSinceStartup - mixStartedAt);
            yield return null;
        }
        if (!isMixing) yield break;
        mixProgress = 1f;
        mixElapsedSeconds = Mathf.Max(0f,
            Time.realtimeSinceStartup - mixStartedAt);
        isMixing = false;
        status = $"后期完成 · 实际处理 {mixElapsedSeconds:0.00} 秒";
    }

    private IEnumerator TranscribeVocalRoutine(int generation)
    {
        isTranscribing = true;
        var takeKind = AnalyzeVocalTake(out _, out _);
        if (!quietModeTake && !vocalIsFallback &&
            !HasVerifiedVocalEvidence(false))
        {
            transcribedLyrics = "";
            transcriptionStatus = "没有检测到连续人声 · 已忽略敲击与环境噪声";
            flowScoreFeedback = "本次只有短促噪声，不进行歌词识别和歌词加分";
            isTranscribing = false;
            yield break;
        }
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
        if (highAccuracySucceeded &&
            IsUsefulTranscriptForCurrentTake(highAccuracyTranscript, false))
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
                            $"-l {WhisperLanguageCode()} -t 8 -bo 5 -bs 5 -sns -nth 0.45 " +
                            BuildWhisperPromptArgument(true) +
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
            if (IsUsefulTranscriptForCurrentTake(finalResult, false))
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
        completed(IsUsefulTranscriptForCurrentTake(transcript, false),
            transcript);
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

    private bool HasVerifiedVocalEvidence(bool liveRequest)
    {
        var duration = isRecording
            ? Mathf.Max(.1f, Time.time - recordStartedAt)
            : vocalClip != null ? Mathf.Max(.1f, vocalClip.length) : .1f;
        var minimumSeconds = liveRequest ? .55f : .45f;
        var minimumRatio = liveRequest ? .045f : .018f;
        return flowDetectedVoiceSeconds >= minimumSeconds &&
               flowDetectedVoiceSeconds / duration >= minimumRatio;
    }

    private bool IsUsefulTranscriptForCurrentTake(string transcript,
        bool liveRequest)
    {
        if (!HasVerifiedVocalEvidence(liveRequest) ||
            !IsUsefulTranscript(transcript))
            return false;
        if (transcriptionUsesLyricGuide)
            return true;

        // Freestyle has no reference text to constrain hallucinations. Demand
        // a short phrase instead of accepting the single CJK character that
        // the generic compatibility filter permits.
        var meaningful = 0;
        var cjk = 0;
        foreach (var character in transcript)
        {
            if (!char.IsLetterOrDigit(character)) continue;
            meaningful++;
            if (character >= 0x4e00 && character <= 0x9fff) cjk++;
        }
        return cjk >= 3 || cjk == 0 && meaningful >= 5;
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



































    private string MixStatus()
    {
        if (mixProgress < .22f) return "正在准备音频缓冲区……";
        if (mixProgress < .58f) return "正在建立 Beat 与人声同步预览……";
        if (mixProgress < .78f) return autoToneEnabled && autoToneUnlocked
            ? "正在生成 AUTO TUNE 人声……"
            : "正在载入原始人声……";
        if (isTranscribing) return string.IsNullOrWhiteSpace(transcriptionStatus)
            ? "正在进行本地歌词识别……"
            : transcriptionStatus;
        if (mixProgress < 1f) return "正在提交最后的处理结果……";
        return autoToneEnabled && autoToneUnlocked
            ? $"处理完成 ✓　AUTO TUNE ✓　{mixElapsedSeconds:0.00} SEC"
            : $"处理完成 ✓　原始人声保留 ✓　{mixElapsedSeconds:0.00} SEC";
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

            // Turn isolated grid triggers into sustained notes while keeping
            // every visible 16-step pass sonically identical.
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
            if (melodyInstrument >= CustomMelodyInstrumentStart)
            {
                var customSlot = melodyInstrument - CustomMelodyInstrumentStart;
                if (customSlot >= 0 && customSlot < CustomMelodySlotCount &&
                    customMelodySamples[customSlot] != null)
                {
                    var semitones = safeMelodyDegrees[activePitchLane];
                    var targetFrequency = melodyRoots[style] *
                                          Mathf.Pow(2f, semitones / 12f) * 2f;
                    var playbackRate = targetFrequency /
                                       Mathf.Max(20f,
                                           customMelodySampleRoots[customSlot]);
                    var sampleSeconds = customMelodySamples[customSlot].Length /
                                        (MicrophoneSampleRate *
                                         Mathf.Max(.08f, playbackRate));
                    var sampleSteps = Mathf.CeilToInt(sampleSeconds /
                        Mathf.Max(.01f, secondsPerBeat / 4f));
                    // Grid cells choose when a one-shot starts. They should not
                    // silently crop a longer recording after a single step.
                    melodyNoteLength = Mathf.Max(melodyNoteLength, sampleSteps);
                }
            }
            var activeNeonLoop = neonDustPitchLoops != null &&
                                activePitchLane < neonDustPitchLoops.Length &&
                                neonDustPitchLoops[activePitchLane] != null
                ? neonDustPitchLoops[activePitchLane]
                : neonDustLoop;
            if (melodyInstrument == 4 && melodyAgeSteps < melodyNoteLength && activeNeonLoop != null)
            {
                // Restart the selected one-shot at each visible trigger. Using
                // absolute song time here made each repeat play a different slice.
                var melodyAgeSeconds = melodyAgeSteps * secondsPerBeat / 4f;
                var sourceIndex = Mathf.Clamp(
                    Mathf.FloorToInt(melodyAgeSeconds * rate),
                    0, activeNeonLoop.Length - 1);
                var sliceAttack = Mathf.Clamp01(melodyAgeSteps * 9f);
                var sliceRelease = Mathf.Clamp01((melodyNoteLength - melodyAgeSteps) * 3.8f);
                value += ReadSample(activeNeonLoop, sourceIndex) *
                         sliceAttack * sliceRelease * .52f;
            }
            if (melodyInstrument != 4 && melodyAgeSteps < melodyNoteLength)
            {
                var pitchLane = melodyPitches[melodyTriggerStep] >= 0
                    ? Mathf.Clamp(melodyPitches[melodyTriggerStep], 0, safeMelodyDegrees.Length - 1)
                    : (melodyTriggerStep / 2) % safeMelodyDegrees.Length;
                var semitones = safeMelodyDegrees[pitchLane];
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
                else if (melodyInstrument >= CustomMelodyInstrumentStart)
                {
                    var customSlot = melodyInstrument - CustomMelodyInstrumentStart;
                    if (customSlot >= 0 && customSlot < CustomMelodySlotCount)
                    {
                        lead = ReadPitchedCustomMelodySample(
                            customMelodySamples[customSlot],
                            customMelodySampleRoots[customSlot], note * 2f,
                            melodyAgeSeconds);
                        var noteDuration = melodyNoteLength * secondsPerBeat / 4f;
                        melodyEnvelope = Mathf.Clamp01(melodyAgeSeconds * 90f) *
                                         Mathf.Clamp01(
                                             (noteDuration - melodyAgeSeconds) * 14f);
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
                    melodyInstrument == 3 ? 1.46f :
                    melodyInstrument >= CustomMelodyInstrumentStart ? 1.28f : 1f;
                var sharedLayerGain = melodyInstrument == 0 ? 1f :
                    melodyInstrument == 3 ? .12f :
                    melodyInstrument >= CustomMelodyInstrumentStart ? .08f : .34f;
                value += (lead * instrumentGain +
                          (chord + echo) * sharedLayerGain) *
                         melodyEnvelope * melodyGain;

                // A melody row should not secretly add another bass instrument.
                var bassFrequency = note / (style == 4 ? 2f : 4f);
                if (melodyInstrument != 1 && melodyInstrument != 3 &&
                    melodyInstrument < CustomMelodyInstrumentStart)
                    value += Mathf.Sin(2f * Mathf.PI * bassFrequency * t) *
                             melodyEnvelope * (style == 1 ? .012f : .018f);
            }

            // Preserve additional notes placed on the same timeline step.
            // The original synth voice remains the loud primary note; extra
            // lanes become quieter chord tones instead of being discarded.
            if (melodyTriggerStep >= 0 && melodyTriggerStep < 16)
            {
                for (var pitchLane = 0; pitchLane < 5; pitchLane++)
                {
                    var laneLength = melodyLaneLengths[pitchLane, melodyTriggerStep];
                    if (pitchLane == activePitchLane || laneLength <= 0 ||
                        melodyAgeSteps >= laneLength)
                        continue;
                    var semitones = safeMelodyDegrees[pitchLane];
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
