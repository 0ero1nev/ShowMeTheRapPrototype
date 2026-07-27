using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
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
        public string model = "qwen2.5:3b";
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

    private const string LabelName = "UNDERGO RECORDS";
    private const string LabelNameCn = "UNDERGO 唱片";
    private enum Stage { Brief, Beat, Lyrics, Record, Mix, Release }
    private enum VocalTakeKind { Missing, Silent, Fragmented, Unscripted, Performed, Simulated }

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
    private int beatEditorTab;
    private int creativeMoodIndex;
    private int melodyDragStart = -1;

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
        new[] { "链子", "限量", "批发", "义乌", "假货" },
        new[] { "北区", "南区", "街区", "传说", "搬家" },
        new[] { "广告", "直播", "鞋垫", "带货", "恰饭" }
    };

    private readonly string[] commentTemplates =
    {
        "热评：第一次听像事故，第三次听已经开始跟唱。",
        "黑粉：Beat没有等你，但后期老师把它拽回来了。",
        "老粉：我从AI还没修完第三句时就在听了。",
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
    private string playerId = "";
    private bool phoneOpen;
    private int phoneAppPage;
    private int selectedPublisher = -1;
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
    private bool tutorialRunActive;
    private bool tutorialBeatEdited;
    private bool tutorialMelodyTabOpened;
    private bool tutorialMelodyAdded;
    private bool tutorialBeatPreviewed;
    private bool tutorialLyricsGenerated;
    private bool tutorialTakePreviewed;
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
    private readonly bool[] melodyInstrumentUnlocked = { true, false, false, false, false };
    private readonly string[] melodyInstrumentNames = { "厂牌旧合成器", "电钢琴", "葫芦丝", "旧木吉他", "NEON DUST AI SAMPLE" };
    private readonly bool[] soundUnlocked = { true, true, true, true, true, true, true };
    private readonly bool[] storePurchased = new bool[14];
    private readonly bool[] gearEquipped = new bool[3];
    private readonly string[] storeNames =
    {
        "LONDON FOG DRILL KIT",
        "SUNSET G-FUNK PACK",
        "SLEEP MODE // 无署名 BEAT",
        "BASEMENT CHROME KIT",
        "Y2K CYBER ANGEL PACK",
        "808 BASS TRACK // EXPANSION",
        "DUSTY ELECTRIC PIANO",
        "地下室葫芦丝",
        "二手木吉他",
        "AUTO TUNE // 人声改造",
        "假钻金链 // 视觉增幅器",
        "劳力士（卖家自称）",
        "匪帮头巾 // 便利店限定",
        "NEON DUST // AI 音色切片"
    };
    private readonly string[] storeDescriptions =
    {
        "滑音低音、阴暗钢琴和不肯落在正拍的 Kick。解锁「雨夜 UK Drill」。",
        "Funk Bass、口哨 Lead 和一辆并不存在的旧敞篷。解锁「旧敞篷 G-Funk」。",
        "从旧硬盘恢复的三年前工程。作者栏损坏，只剩“02”。购买后可直接加载。",
        "冷硬 Kick、金属 Snare、失真 808，以及像坏掉地下室音箱一样的空间。解锁原创「Basement Chrome」。",
        "玻璃 Pluck、数码闪光和旧 MP3 播放器里的弹跳鼓组。解锁原创「Y2K 数码亚比」。",
        "不是换音色：给编曲器永久增加第 5 行独立 808 轨。附赠一套会震桌子的示范 Pattern。",
        "带灰尘感的柔和电钢琴。适合失恋、友情和凌晨便利店。",
        "气声、簧片感和一点不合时宜的民族气质。适合把任何主题突然吹得很深情。",
        "短促拨弦和旧琴箱共鸣。适合 Lo-fi、Boom Bap，以及假装自己会弹吉他。",
        "本地硬修音：将人声吸附到 Beat 调性并保留音色。录音页可随时关闭。",
        "镜头里至少值三张专辑。装备后模拟播放量 +8%，脖子负担 +40%。",
        "没人能看清表盘，但厂牌报价立刻自信。装备后本次发行收入 +12%。",
        "无法证明你来自哪个街区。装备后厂牌评分 +5，家人担忧 +20。",
        "从你提供的 AI Beat 分离并重制的朦胧旋律切片。不是换皮：每颗 MELODY 格都会触发真实采样。"
    };
    private readonly int[] storePrices = { 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0 };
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
    private int recordingStartSample;
    private int countInBeat;
    private float recordStartedAt;
    private float vocalTimingOffset = -.08f;
    private AudioClip vocalClip;
    private bool vocalIsFallback;
    private int vocalContentMode; // 0 未确认，1 照歌词本，2 自由发挥
    private bool isTranscribing;
    private string transcribedLyrics = "";
    private string transcriptionStatus = "尚未分析实际唱词";
    private bool liveTranscriptionBusy;
    private int liveTranscriptionGeneration;
    private string liveTranscript = "";
    private string liveTranscriptionStatus = "等待录音";
    private float liveInputLevel;
    private int flowScore;
    private int flowKeywordHits;
    private int flowRhymeHits;
    private int flowRhythmHits;
    private string flowScoreFeedback = "等待开麦";
    private string lastFlowScoredTranscript = "";
    private float flowScoreFlashUntil;
    private float guidedLyricProgress;
    private float guidedConfirmedProgress;
    private float guidedVoiceSeconds;
    private float guidedLastRhythmAwardAt;
    private float recordingLeakFloor;
    private float recordingGateThreshold = .012f;
    private System.Diagnostics.Process liveWhisperProcess;
    private System.Diagnostics.Process finalWhisperProcess;
    private int transcriptionGeneration;
    private AudioClip autoToneClip;
    private AudioSource beatSource;
    private AudioSource vocalSource;
    private AudioSource padSource;
    private AudioSource lobbyBgmSource;
    private AudioSource dialogueSource;
    private AudioSource phoneNotificationSource;
    private AudioClip dialogueBlipClip;
    private AudioClip phoneNotificationClip;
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
    private int fans = 3;
    private int labelHealth = 18;
    private int daysLeft = 7;
    private int plays;
    private int rating;
    private readonly List<string> liveComments = new List<string>();
    private bool localAiEnabled = true;
    private bool aiGenerating;
    private string aiCommentStatus = "本地 AI 待机";
    private int releaseGeneration;
    private Vector2 commentsScroll;
    private readonly bool[] careerEventSeen = new bool[3];
    private bool careerEventPending;
    private bool careerEventResolved;
    private int careerEventIndex = -1;
    private string careerEventResult = "";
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
    private GUIStyle liveTranscriptStyle;
    private GUIStyle tagStyle;
    private GUIStyle tooltipStyle;
    private Texture2D whiteTexture;
    private Texture2D noiseTexture;
    private Texture2D recordingDeskTexture;
    private Texture2D studioInteractableOutlineTexture;
    private Texture2D phoneHomeScreenTexture;
    private Texture2D hubLauncherIcons;
    private Texture2D contactAvatars;
    private Texture2D contactsAppIcon;
    private Texture2D handCursorTexture;
    private Texture2D studioLampGlowTexture;
    private bool beatDeskLaunching;
    private readonly Color acid = new Color(0.74f, 1f, 0.08f);
    private readonly Color warning = new Color(1f, 0.20f, 0.28f);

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
        if (gameLanguageIndex < 0)
            gameLanguageIndex = DetectInitialGameLanguage();
        if (FindObjectOfType<AudioListener>() == null)
            gameObject.AddComponent<AudioListener>();
        beatSource = gameObject.AddComponent<AudioSource>();
        vocalSource = gameObject.AddComponent<AudioSource>();
        padSource = gameObject.AddComponent<AudioSource>();
        lobbyBgmSource = gameObject.AddComponent<AudioSource>();
        dialogueSource = gameObject.AddComponent<AudioSource>();
        phoneNotificationSource = gameObject.AddComponent<AudioSource>();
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
        lobbyBgmSource.clip = Resources.Load<AudioClip>("Audio/Ambience/StudioLobbyMuffled");
        lobbyBgmSource.loop = true;
        lobbyBgmSource.playOnAwake = false;
        lobbyBgmSource.volume = 0f;
        beatClips = new AudioClip[beatNames.Length];
        recordingDeskTexture = Resources.Load<Texture2D>("PixelRecordingDesk");
        studioInteractableOutlineTexture = Resources.Load<Texture2D>("StudioInteractableOutline");
        phoneHomeScreenTexture = Resources.Load<Texture2D>("UI/PhoneHomeScreen");
        hubLauncherIcons = Resources.Load<Texture2D>("UI/HubLauncherIcons");
        contactAvatars = Resources.Load<Texture2D>("UI/ContactAvatars");
        contactsAppIcon = Resources.Load<Texture2D>("UI/ContactsAppIcon");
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
        StartCoroutine(WarmupLocalAi());
    }

    private void OnDestroy()
    {
        CancelLiveTranscription(false);
        CancelFinalTranscription();
        Cursor.SetCursor(null, Vector2.zero, CursorMode.Auto);
        if (handCursorTexture != null)
            Destroy(handCursorTexture);
        if (dialogueBlipClip != null)
            Destroy(dialogueBlipClip);
        if (phoneNotificationClip != null)
            Destroy(phoneNotificationClip);
        if (studioLampGlowTexture != null)
            Destroy(studioLampGlowTexture);
        if ((isRecording || isArmingRecording) && Microphone.devices.Length > 0)
            Microphone.End(null);
    }

    private void Update()
    {
        if (Input.GetKeyDown(KeyCode.Escape) && !tutorialRunActive)
        {
            if (dissBattleOpen)
                CloseDissBattle();
            else
                NavigateBack();
        }
        if (isRecording && Time.time - recordStartedAt >= 12f)
            StopRecording();
        if (trackMixDirty && !Input.GetMouseButton(0) && stage == Stage.Beat)
        {
            trackMixDirty = false;
            RebuildBeat();
            status = "轨道音量已更新 · 当前混音已重新生成";
        }
        UpdatePhoneNotificationSound();
        UpdateLobbyBgm();
        UpdateStudioMusicMeters();
        UpdateBeatGame();
    }

    private void UpdateLobbyBgm()
    {
        if (lobbyBgmSource == null || lobbyBgmSource.clip == null) return;
        var shouldPlay = !showingPrologue && stage == Stage.Brief;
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

        DrawBackground();
        if (studioHub && !dissBattleOpen)
            DrawStudioLampFlicker();
        if (studioHub && !dissBattleOpen)
            DrawStudioMusicMeters();
        if (studioHub && !dissBattleOpen)
            DrawStudioDust();
        if (!studioHub)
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
        if (!showingPrologue && !studioHub)
            DrawProgress();

        if (studioHub)
        {
            if (!dissBattleOpen)
                DrawStudioHubInteractables();
        }
        else
        {
            GUI.enabled = !phoneOpen && !storeOpen && !tutorialRunActive;
            var compactTutorialPage = stage == Stage.Beat || tutorialRunActive;
            var contentY = showingPrologue ? 134f : compactTutorialPage ? 112f : 150f;
            var contentHeight = showingPrologue ? 560f : compactTutorialPage ? 590f : 552f;
            GUILayout.BeginArea(new Rect(64, contentY, 1052, contentHeight));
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
        if (!showingPrologue && !dissBattleOpen)
        {
            GUI.enabled = !tutorialRunActive;
            DrawStore();
            GUI.enabled = true;
        }

        if (!studioHub)
        {
            GUI.Label(new Rect(65, 710, 700, 28), status, smallStyle);
            GUI.Label(new Rect(920, 710, 196, 28), $"¥ {cash}    粉丝 {fans}", smallStyle);
            if (!showingPrologue)
            {
                GUI.enabled = !tutorialRunActive;
                var aiClicked = stage == Stage.Beat || tutorialRunActive
                    ? DrawBeatHardwareButton(new Rect(780, 704, 126, 34),
                        localAiEnabled ? "AI / ON" : "AI / OFF", localAiEnabled)
                    : GUI.Button(new Rect(780, 704, 126, 34),
                        localAiEnabled ? "AI // ON" : "AI // OFF", buttonStyle);
                if (aiClicked)
                {
                    localAiEnabled = !localAiEnabled;
                    aiCommentStatus = localAiEnabled ? "本地 AI 已启用" : "本地 AI 已关闭";
                }
                GUI.enabled = true;
            }
        }
        if (tutorialRunActive && !phoneOpen && !storeOpen)
            DrawTutorialSpotlight();
        if (dissBattleOpen)
            DrawDissBattle();
        DrawTooltip();
        GUI.matrix = oldMatrix;
    }

    private void DrawBackground()
    {
        GUI.color = new Color(0.018f, 0.018f, 0.022f);
        GUI.DrawTexture(new Rect(0, 0, 1180, 760), whiteTexture);

        var studioHub = !showingPrologue && stage == Stage.Brief;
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

        GUI.color = new Color(0.35f, 0.12f, 0.64f, 0.46f);
        GUI.DrawTexture(new Rect(0, 0, 1180, 108), whiteTexture);
        GUI.color = new Color(.74f, 1f, .08f, .92f);
        GUI.DrawTexture(new Rect(0, 104, 1180, 4), whiteTexture);
        GUI.color = new Color(1f, 1f, 1f, .055f);
        GUI.DrawTexture(new Rect(0, 0, 1180, 760), noiseTexture);

        var hardwarePage = stage == Stage.Beat || tutorialRunActive;
        GUI.color = hardwarePage
            ? new Color(.21f, .10f, .27f)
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
            GUI.color = acid;
            GUI.DrawTexture(new Rect(ab.x + 7f, ab.center.y - 2f, 4f, 4f), whiteTexture);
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
            DrawPhoneInsetPanel(header, new Color(.052f, .034f, .071f), false, false);
            GUI.color = new Color(.44f, .23f, .55f);
            GUI.DrawTexture(new Rect(header.x + 4f, header.y + 4f, 3f, header.height - 8f), whiteTexture);
            GUI.color = acid;
            GUI.DrawTexture(new Rect(header.x + 16f, header.y + 18f, 9f, 9f), whiteTexture);
            GUI.color = Color.white;
            GUI.Label(new Rect(header.x + 36f, header.y + 10f, 430f, 30f),
                stage == Stage.Beat ? "SMTR // BEAT DESK" : "SMTR // FIRST RELEASE", beatHeaderStyle);
            GUI.Label(new Rect(header.x + 36f, header.y + 42f, 560f, 22f),
                tutorialRunActive
                    ? $"UNDERGO / {DisplayPlayerId()}　·　TUTORIAL {TutorialStepNumber()}/5"
                    : $"UNDERGO / {DisplayPlayerId()}　·　PATTERN 01　·　AUTO SAVE", smallStyle);

            var offline = new Rect(header.xMax - 210f, header.y + 14f, 188f, 46f);
            DrawPhoneInsetPanel(offline, new Color(.035f, .030f, .043f), false, false);
            GUI.color = acid;
            GUI.DrawTexture(new Rect(offline.x + 14f, offline.y + 18f, 7f, 7f), whiteTexture);
            GUI.color = Color.white;
            GUI.Label(new Rect(offline.x + 30f, offline.y + 8f, 142f, 18f),
                "LOCAL / OFFLINE", phoneButtonLabelStyle);
            GUI.Label(new Rect(offline.x + 30f, offline.y + 25f, 142f, 16f),
                "REC_0007", phoneNavStyle);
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
                status = "电话还没讲完 · 可以重新看上一段";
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
        if ((isRecording || isArmingRecording) && Microphone.devices.Length > 0)
            Microphone.End(null);
        isRecording = false;
        isArmingRecording = false;
        CancelLiveTranscription(false);
        beatSource.Stop();
        vocalSource.Stop();
    }

    private void DrawPrologue()
    {
        GUILayout.Space(16);
        GUILayout.BeginVertical(sceneCardStyle, GUILayout.Height(420));
        if (prologuePage == 0)
        {
            var phoneShake = Mathf.Sin(Time.unscaledTime * 34f) * 7f;
            GUI.Label(new Rect(900 + phoneShake, 18, 110, 90), ")))  ▣", titleStyle);
            GUILayout.Label("嗡——嗡——嗡——", titleStyle);
            GUILayout.Space(22);
            GUILayout.Label(
                "凌晨 03:17。\n\n" +
                "旧手机在桌上疯狂震动，成功把半杯水推向电脑。你在最后一秒接住了水，没有接住睡眠。\n\n" +
                "来电显示：老板（不要接）。",
                bodyStyle);
            GUILayout.FlexibleSpace();
            GUILayout.Label("未接来电：11　　拒接成功率：0%", smallStyle);
        }
        else if (prologuePage == 1)
        {
            GUILayout.Label("“你终于接了。”", titleStyle);
            GUILayout.Space(22);
            GUILayout.Label(
                "老板没有问你睡没睡，也没有解释为什么自己凌晨三点还醒着。\n\n" +
                "“七天内再不发一支单曲，UNDERGO 最后一支麦克风就要挂二手网站。财务已经拍完照片了。”\n\n" +
                "电话那头传来财务的声音：“包装盒还在，能多卖二十。”",
                bodyStyle);
            GUILayout.FlexibleSpace();
            GUILayout.Label("限时目标：发布单曲 ×1　　保住麦克风 ×1", smallStyle);
        }
        else
        {
            GUILayout.Label("电话挂断。第一条委托发来了。", titleStyle);
            GUILayout.Space(14);
            GUILayout.Label(
                "电脑自动开机，并提示三个插件均未购买正版。\n\n" +
                "在正式制造发行事故之前，你需要决定这次使用什么名字署名。",
                bodyStyle);
            GUILayout.Space(16);
            GUILayout.Label("输入你的 Rapper ID", subtitleStyle);
            GUI.SetNextControlName("PlayerIdField");
            playerId = GUILayout.TextField(playerId, 18, bodyStyle, GUILayout.Height(54));
            GUILayout.Label(string.IsNullOrWhiteSpace(playerId)
                ? "留空将使用厂牌临时工编号：NO.7"
                : $"发行署名预览：{playerId.Trim().ToUpperInvariant()} / UNDERGO",
                smallStyle);
            GUILayout.FlexibleSpace();
        }
        GUILayout.EndVertical();
        GUILayout.Space(20);
        var prologueAction = prologuePage == 0 ? "接听电话 →" :
            prologuePage == 1 ? "保住麦克风 →" : $"以 {DisplayPlayerId()} 的身份开工 →";
        if (GUILayout.Button(prologueAction,
                buttonStyle, GUILayout.Height(64)))
        {
            if (prologuePage < 2)
            {
                prologuePage++;
                status = prologuePage == 1 ? "老板正在通话中 · 无法静音" : "第一条委托已发送到手机";
            }
            else
            {
                playerId = DisplayPlayerId();
                showingPrologue = false;
                status = $"{playerId} 已上线 · 第一份救命委托已送达";
            }
        }
    }

    private string DisplayPlayerId()
    {
        return string.IsNullOrWhiteSpace(playerId) ? "NO.7" : playerId.Trim().ToUpperInvariant();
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

    private static Rect TutorialContentRect(Rect localRect)
    {
        return new Rect(localRect.x + 64f, localRect.y + 112f,
            localRect.width, localRect.height);
    }

    private void DrawProgress()
    {
        var labels = new[] { "任务", "BEAT", "歌词", "录音", "后期", "发行" };
        if (stage == Stage.Beat || tutorialRunActive) return;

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
                    heading = "STEP 1 // 放下一颗鼓点";
                    instruction = "点击这个暗格。亮起后，这个位置就会发声。";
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
                    heading = "STEP 2 // 打开旋律轨";
                    instruction = "鼓点负责律动，旋律负责让这段音乐被记住。";
                    action = () =>
                    {
                        beatEditorTab = 1;
                        tutorialMelodyTabOpened = true;
                        status = "教程：MELODY ROLL 已打开";
                    };
                }
                else if (!tutorialMelodyAdded)
                {
                    target = tutorialMelodyGridRect;
                    heading = "STEP 3 // 添加一个旋律音符";
                    instruction = "点击你想要的音高和位置，音符会准确落在点击的格子里。";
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
                    heading = "STEP 4 // 听一遍";
                    instruction = "点击 PLAY，听鼓点和旋律如何组合。";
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
                    heading = "STEP 5 // 保存 Beat";
                    instruction = "点击保存。之后再写歌词和录音。";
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
                    heading = "LOCAL AI // 正在写新歌词";
                    instruction = "根据任务主题和关键词生成中，请稍等。";
                }
                else if (!tutorialLyricsGenerated)
                {
                    target = tutorialLyricsGenerateRect;
                    heading = "STEP 4 // 准备歌词";
                    instruction = "点击后，本地 AI 会根据这次任务写一版新歌词。";
                    action = RequestNewLyrics;
                }
                else
                {
                    target = tutorialLyricsContinueRect;
                    heading = "STEP 5 // 带上歌词本";
                    instruction = "进入录音棚后，歌词仍会留在屏幕上。";
                    action = () => EnterRecordingStudio(true);
                }
                break;

            case Stage.Record:
                if (isArmingRecording)
                {
                    target = new Rect(78f, 160f, 630f, 292f);
                    heading = "COUNT-IN // 保持安静";
                    instruction = "正在测量扬声器漏音。四拍后照着歌词唱。";
                }
                else if (isRecording)
                {
                    target = new Rect(78f, 160f, 630f, 292f);
                    heading = "REC // 看着歌词唱";
                    instruction = "最多录 12 秒，结束后会自动保存 Take。";
                }
                else if (vocalClip == null)
                {
                    target = tutorialRecordStartRect;
                    heading = "STEP 6 // 开始录音";
                    instruction = "点击后先听四拍倒数，再从第一句开始。";
                    action = StartRecording;
                }
                else if (!tutorialTakePreviewed)
                {
                    target = tutorialTakePreviewRect;
                    heading = "STEP 7 // 配 Beat 试听";
                    instruction = "先听一遍。不满意时以后可以选择重新录制。";
                    action = () =>
                    {
                        PlayTakeTogether();
                        tutorialTakePreviewed = true;
                    };
                }
                else
                {
                    target = tutorialTakeUseRect;
                    heading = "STEP 8 // 使用这个 Take";
                    instruction = "确认后进入本地 AI 混音。";
                    action = StartMix;
                }
                break;

            case Stage.Mix:
                if (isMixing || isTranscribing)
                {
                    target = new Rect(82f, 150f, 1016f, 360f);
                    heading = "AI MIX // 本地处理中";
                    instruction = "这里不需要操作，等待进度完成。";
                }
                else
                {
                    target = tutorialMixSubmitRect;
                    heading = "STEP 9 // 提交厂牌";
                    instruction = "混音完成。提交后会得到评分和网友评论。";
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
                target = tutorialReleaseFinishRect;
                heading = "STEP 10 // 完成第一次发行";
                instruction = "评分再离谱也会发行。点击后开放完整游戏功能。";
                action = ResetRun;
                break;
        }

        if (target.width < 2f || target.height < 2f) return;
        target = new Rect(target.x - 6f, target.y - 6f,
            target.width + 12f, target.height + 12f);

        DrawTutorialDimRect(new Rect(0f, 0f, 1180f, Mathf.Max(0f, target.y)));
        DrawTutorialDimRect(new Rect(0f, target.yMax, 1180f, Mathf.Max(0f, 760f - target.yMax)));
        DrawTutorialDimRect(new Rect(0f, target.y, Mathf.Max(0f, target.x), target.height));
        DrawTutorialDimRect(new Rect(target.xMax, target.y,
            Mathf.Max(0f, 1180f - target.xMax), target.height));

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

    private void DrawEmbeddedBeatDeskHotspot()
    {
        // 只让磁带机右下角那颗真实粉色播放键响应，不再移动整块设备。
        var playButton = new Rect(830, 312, 42, 42);
        var hovered = UseHandCursor(playButton);
        var pressed = hovered && Input.GetMouseButton(0) && !beatDeskLaunching;

        if (recordingDeskTexture != null && (pressed || beatDeskLaunching))
            DrawPressedStudioControl(playButton, StudioGuiToSourceRect(playButton));

        if (hovered)
        {
            var tag = new Rect(744, 286, 128, 21);
            GUI.color = new Color(.025f, .016f, .040f, .88f);
            GUI.DrawTexture(tag, whiteTexture);
            GUI.color = beatDeskLaunching ? acid : Color.white;
            GUI.Label(new Rect(tag.x + 7f, tag.y + 1f, tag.width - 14f, 19f),
                beatDeskLaunching ? "LOADING BEAT DESK" : "PLAY // 进入编曲", smallStyle);
        }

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
        tutorialRunActive = officialTask && !firstSongTutorialComplete;
        if (tutorialRunActive)
        {
            tutorialBeatEdited = false;
            tutorialMelodyTabOpened = false;
            tutorialMelodyAdded = false;
            tutorialBeatPreviewed = false;
            tutorialLyricsGenerated = false;
            tutorialTakePreviewed = false;
        }
        stage = Stage.Beat;
        ResetRhythmSession();
        if (officialTask)
        {
            ApplyThemeBeat();
            status = $"已匹配 {beatNames[beatIndex]} · 你仍然可以手动换风格";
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

        DrawContactsAppIcon(contacts);
        DrawDesktopAppHover(contacts);
        DrawDesktopAppHover(soundrein);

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
        var jobLabel = job >= 0 ? $"查看委托 // {briefTitles[job]}  →" : "暂时没有新的委托";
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
        dissRewardClaimed = false;
        beatSource.Stop();
        status = "地下 DISS 战已开始 · 本场输赢不影响主线任务";
    }

    private void CloseDissBattle()
    {
        dissBattleGeneration++;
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

        var opponentCard = new Rect(680f, 104f, 410f, 142f);
        DrawPhoneInsetPanel(opponentCard, new Color(.070f, .022f, .046f),
            Time.unscaledTime < dissOpponentHitUntil, false);
        DrawDissAvatar(new Rect(opponentCard.x + 20f, opponentCard.y + 18f, 92f, 92f), false);
        GUI.Label(new Rect(opponentCard.x + 132f, opponentCard.y + 15f, 250f, 30f),
            "LIL HAOV // 北区传说", subtitleStyle);
        GUI.Label(new Rect(opponentCard.x + 132f, opponentCard.y + 47f, 250f, 22f),
            "CROWD CONTROL", smallStyle);
        DrawDissCrowdBar(new Rect(opponentCard.x + 132f, opponentCard.y + 76f, 244f, 20f),
            dissOpponentCrowd, warning);
        GUI.Label(new Rect(opponentCard.x + 132f, opponentCard.y + 102f, 250f, 22f),
            $"{dissOpponentCrowd:000}　假链仍在反光", phoneNavStyle);

        var playerCard = new Rect(90f, 300f, 410f, 142f);
        DrawPhoneInsetPanel(playerCard, new Color(.045f, .035f, .068f),
            Time.unscaledTime < dissPlayerHitUntil, false);
        DrawDissAvatar(new Rect(playerCard.x + 298f, playerCard.y + 18f, 92f, 92f), true);
        GUI.Label(new Rect(playerCard.x + 24f, playerCard.y + 15f, 250f, 30f),
            $"{DisplayPlayerId()} // UNDERGO", subtitleStyle);
        GUI.Label(new Rect(playerCard.x + 24f, playerCard.y + 47f, 250f, 22f),
            "CROWD CONTROL", smallStyle);
        DrawDissCrowdBar(new Rect(playerCard.x + 24f, playerCard.y + 76f, 244f, 20f),
            dissPlayerCrowd, acid);
        GUI.Label(new Rect(playerCard.x + 24f, playerCard.y + 102f, 250f, 22f),
            $"{dissPlayerCrowd:000}　厂牌还没拔网线", phoneNavStyle);

        var logPanel = new Rect(520f, 276f, 570f, 166f);
        DrawPhoneInsetPanel(logPanel, new Color(.030f, .022f, .040f), false, false);
        GUI.Label(new Rect(logPanel.x + 18f, logPanel.y + 12f, logPanel.width - 36f, 26f),
            dissBattlePhase == 1 ? "DISS BACK // 对方正在组织语言" : "BATTLE FEED",
            subtitleStyle);
        GUI.Label(new Rect(logPanel.x + 18f, logPanel.y + 44f, logPanel.width - 36f, 66f),
            dissBattleLog, bodyStyle);
        if (!string.IsNullOrWhiteSpace(dissOpponentLastBar))
            GUI.Label(new Rect(logPanel.x + 18f, logPanel.y + 111f, logPanel.width - 36f, 42f),
                $"对方：{dissOpponentLastBar}", smallStyle);

        DrawDissKnifeAnimation();

        var command = new Rect(70f, 468f, 1040f, 238f);
        DrawPhoneInsetPanel(command, new Color(.022f, .016f, .030f), false, false);
        if (dissBattlePhase == 0)
        {
            GUI.Label(new Rect(command.x + 20f, command.y + 14f, 650f, 26f),
                "YOUR VERSE // 写 2–4 句", subtitleStyle);
            GUI.Label(new Rect(command.x + 700f, command.y + 14f, 310f, 26f),
                "弱点词：链子 / 北区 / 广告", phoneNavStyle);
            dissBattleBars = GUI.TextArea(
                new Rect(command.x + 20f, command.y + 48f, 770f, 154f),
                dissBattleBars, bodyStyle);
            GUI.enabled = !string.IsNullOrWhiteSpace(dissBattleBars);
            if (DrawPhoneActionButton(new Rect(command.x + 812f, command.y + 48f, 204f, 70f),
                    "DISS // 出招", true))
                ResolvePlayerDiss();
            GUI.enabled = true;
            if (DrawPhoneActionButton(new Rect(command.x + 812f, command.y + 132f, 204f, 42f),
                    "载入示例"))
            {
                dissBattleBars =
                    "链子说限量 包装写着批发\n北区的传说 怎么住在南区家\n广告从不接 除非鞋垫加价\n别急着关麦 现在轮到你回答";
            }
            if (DrawPhoneActionButton(new Rect(command.x + 812f, command.y + 184f, 204f, 28f),
                    "退出擂台"))
                CloseDissBattle();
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

    private void ResolvePlayerDiss()
    {
        if (dissBattlePhase != 0 || string.IsNullOrWhiteSpace(dissBattleBars)) return;
        dissLastWeakHits = CountDissWeakPointHits(dissBattleBars);
        dissLastRhymeHits = FindLikelyRhymeEndings(dissBattleBars).Count / 2;
        dissLastDamage = Mathf.Clamp(8 + dissLastWeakHits * 22 + dissLastRhymeHits * 12, 8, 62);
        dissBattleLog = dissLastWeakHits > 0
            ? $"弱点命中 ×{dissLastWeakHits}！观众听见了不该公开的部分。"
            : dissLastRhymeHits > 0
                ? $"没有查档案，但押韵形成了 ×{dissLastRhymeHits} 连击。"
                : "攻击方向不明。观众礼貌性发出了一声“喔”。";
        dissBattlePhase = 1;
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
        dissBattlePhase = 0;
        dissBattleLog = "ROUND 2：刚才那句已经被剪成短视频。现在轮到你把场子抢回来。";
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
            if (briefPublishers[task] == publisher)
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
            if (selectedPublisher >= 0 && briefPublishers[task] != selectedPublisher) continue;
            taskIds.Add(task);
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
                    ? "新手委托 // " + briefTitles[task]
                    : briefTitles[task], subtitleStyle);
            GUI.Label(new Rect(card.x + 20, card.y + 45, card.width - 40, 48),
                briefs[task], smallStyle);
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
                "这个联系人目前没有适合你咖位的工作。\n先发几首歌，或者假装自己很忙。", bodyStyle);
        }
        else
        {
            if (DrawPhoneActionButton(new Rect(contentX, phone.y + 568, contentWidth, 42),
                    $"接受《{briefTitles[briefIndex]}》 >", true))
                EnterBeatWorkspace(true);
        }
    }

    private void SelectPhoneJob(int task)
    {
        briefIndex = task;
        lyrics = SuggestedLyrics();
        taskUnread = false;
        status = $"已选择委托：{briefTitles[briefIndex]} · 还没有正式接单";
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
            "《不要停拍》节目试录"
        };
        var eventSenders = new[] { "@B1MENT_RADIO", "未知号码（头像戴头巾）", "节目导演 · 已读不回你三次" };
        var eventBodies = new[]
        {
            "今晚地下室直播。没有台本，没有提词器，麦克风上可能还有上一位选手的口红。敢来吗？",
            "有人在新歌里用了十一秒评价你的发型，并宣布你不敢回应。厂牌老板已经把链接转发了八次。",
            "网络 Freestyle 节目缺一位选手。导演说看中了你的临场能力，财务说看中了通告费。"
        };
        var eventRewards = new[]
        {
            "可能获得：¥80 / 粉丝 / 一段模糊录像",
            "可能获得：热度 / 黑粉 / 永久搜索联想",
            "可能获得：¥260 / 大量曝光 / 被做成表情包"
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
                : "你拒绝了邀请。\n\n财务把“档期冲突”翻译成了“他当时在睡觉”。\n\n没有损失，也没有人记住这一天。";
            if (careerEventIndex == 1) fans = Mathf.Max(0, fans - 2);
            status = "活动已婉拒 · 经纪人正在编造档期冲突";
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
        if (!careerEventSeen[0] && fans >= 12)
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
            var isMelodyInstrument = (i >= 6 && i <= 8) || i == 13;
            var isVocalEffect = i == 9;
            var isGear = i >= 10 && i <= 12;
            var canSwitchPurchase = owned && (isSoundPack || isMelodyInstrument || isVocalEffect || isGear);
            GUI.enabled = canSwitchPurchase || (!owned && canAfford);
            var buttonText = owned ? (canSwitchPurchase ?
                    (isMelodyInstrument ? "切换旋律" :
                        isVocalEffect ? (autoToneEnabled ? "关闭效果" : "启用效果") :
                        isGear ? (gearEquipped[i - 10] ? "卸下道具" : "装备道具") : "切换试听") : "已拥有") :
                storePrices[i] == 0 ? "免费领取并试听" :
                canAfford ? $"购买　¥{storePrices[i]}" : $"余额不足　¥{storePrices[i]}";
            if (GUI.Button(new Rect(card.x + 22, card.y + 123, 244, 44), buttonText, buttonStyle))
            {
                if (owned && isVocalEffect) ToggleAutoTone();
                else if (owned && isMelodyInstrument) SelectMelodyInstrument(StoreMelodyInstrumentIndex(i));
                else if (owned && isGear) ToggleGear(i - 10);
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
        if (index >= 10 && index <= 12)
        {
            gearEquipped[index - 10] = true;
            status = $"{storeNames[index]} 已装备 · {GearEffectText(index - 10)}";
            return;
        }
        if (index == 0) soundUnlocked[3] = true;
        if (index == 1) soundUnlocked[4] = true;
        if (index == 3) soundUnlocked[5] = true;
        if (index == 4) soundUnlocked[6] = true;
        if (index == 9)
        {
            autoToneUnlocked = true;
            autoToneEnabled = true;
            autoToneClip = null;
            status = "AUTO TUNE 已解锁并启用 · 录音页可随时 A/B 对比";
            return;
        }
        if ((index >= 6 && index <= 8) || index == 13)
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
        return storeIndex == 13 ? 4 : storeIndex - 5;
    }

    private void ToggleGear(int gearIndex)
    {
        if (gearIndex < 0 || gearIndex >= gearEquipped.Length || !storePurchased[gearIndex + 10]) return;
        gearEquipped[gearIndex] = !gearEquipped[gearIndex];
        status = gearEquipped[gearIndex]
            ? $"{storeNames[gearIndex + 10]} 已装备 · {GearEffectText(gearIndex)}"
            : $"{storeNames[gearIndex + 10]} 已卸下 · 数据暂时恢复诚实";
    }

    private static string GearEffectText(int gearIndex)
    {
        if (gearIndex == 0) return "模拟播放 +8%";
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
            status = $"旋律乐器已切换：{melodyInstrumentNames[melodyInstrument]} · 正在试听";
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
        status = "还没有其他旋律乐器 · 去 SHOP 第 2/3 页免费领取";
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
        for (var offset = 1; offset <= soundUnlocked.Length; offset++)
        {
            var candidate = (beatIndex + offset) % soundUnlocked.Length;
            if (!soundUnlocked[candidate]) continue;
            beatIndex = candidate;
            ApplyStylePattern(beatIndex);
            RebuildBeat();
            status = $"已切换为 {beatNames[beatIndex]} · Pattern 同步更换";
            return;
        }
        status = "没有其他已解锁音色 · 去右上角 SHOP 看看";
    }

    private void DrawBeat()
    {
        var statusPanel = new Rect(0f, 0f, 1052f, 32f);
        DrawPhoneInsetPanel(statusPanel, new Color(.043f, .032f, .058f), false, false);
        GUI.color = acid;
        GUI.DrawTexture(new Rect(14f, 13f, 6f, 6f), whiteTexture);
        GUI.color = Color.white;
        GUI.Label(new Rect(28f, 5f, 650f, 22f),
            tutorialRunActive
                ? !tutorialBeatEdited
                    ? "TUTORIAL 1/5 // 先添加一颗鼓点"
                    : !tutorialMelodyAdded
                        ? "TUTORIAL 1/5 // 再添加一个旋律音符"
                        : "TUTORIAL 1/5 // 鼓点与旋律完成，准备试听"
                : "PATTERN 01", smallStyle);
        GUI.Label(new Rect(700f, 5f, 326f, 22f),
            $"{beatBpms[beatIndex]} BPM　/　{beatNames[beatIndex]}", phoneNavStyle);

        var drumTabRect = new Rect(0f, 40f, 522f, 36f);
        var melodyTabRect = new Rect(530f, 40f, 522f, 36f);
        if (tutorialRunActive)
            tutorialMelodyTabRect = TutorialContentRect(melodyTabRect);
        if (DrawBeatModeTab(drumTabRect,
                "DRUM MACHINE // 鼓组", beatEditorTab == 0))
            beatEditorTab = 0;
        if (DrawBeatModeTab(melodyTabRect,
                "MELODY ROLL // 旋律", beatEditorTab == 1))
            beatEditorTab = 1;

        var rack = new Rect(0f, 84f, 1052f, 336f);
        DrawPhoneInsetPanel(rack, new Color(.026f, .021f, .034f), false, false);
        if (beatEditorTab == 1)
        {
            GUILayout.BeginArea(new Rect(rack.x + 14f, rack.y + 12f,
                rack.width - 28f, rack.height - 22f));
            DrawMelodyRoll();
            GUILayout.EndArea();
        }
        else
        {
            DrawBeatDrumRack(rack);
        }

        const float controlY = 430f;
        var playRect = new Rect(0f, controlY, 142f, 44f);
        if (tutorialRunActive)
            tutorialBeatPlayRect = TutorialContentRect(playRect);
        if (DrawBeatHardwareButton(playRect,
                beatSource.isPlaying ? "PAUSE" : "PLAY", beatSource.isPlaying))
        {
            if (beatSource.isPlaying)
            {
                beatSource.Pause();
                status = "Beat 已暂停 · 先想清楚下一颗鼓放哪里";
            }
            else
            {
                beatSource.UnPause();
                status = "Beat 继续 · 听一遍，再改掉你不喜欢的地方";
            }
        }
        if (tutorialRunActive)
        {
            GUI.Label(new Rect(164f, controlY + 7f, 620f, 30f),
                tutorialMelodyAdded
                    ? "点击 PLAY 试听鼓点与旋律，然后保存。"
                    : "跟着高亮区域操作，其他制作功能会在教程后开放。",
                smallStyle);
            return;
        }
        if (DrawBeatHardwareButton(new Rect(150f, controlY, 180f, 44f),
                "MATCH THEME", false))
        {
            ApplyThemeBeat();
        }
        var moodNames = new[] { "原始", "留白", "压迫", "梦幻", "商业" };
        if (DrawBeatHardwareButton(new Rect(338f, controlY, 188f, 44f),
                $"MOOD / {moodNames[creativeMoodIndex]}", false))
        {
            creativeMoodIndex = (creativeMoodIndex + 1) % moodNames.Length;
            ApplyCreativeMood(creativeMoodIndex);
        }
        if (DrawBeatHardwareButton(new Rect(534f, controlY, 190f, 44f),
                $"KIT {UnlockedSoundCount()}/{soundUnlocked.Length}", false))
            SelectNextUnlockedSound();
        if (DrawBeatHardwareButton(new Rect(732f, controlY, 320f, 44f),
                $"MELODY / {melodyInstrumentNames[melodyInstrument]}", false))
            CycleMelodyInstrument();
    }

    private void DrawBeatAdvanceButton()
    {
        if (freeSessionMode && DrawBeatHardwareButton(
                new Rect(64, 648, 210, 52), "< BACK TO STUDIO", false))
        {
            beatSource.Stop();
            stage = Stage.Brief;
            freeSessionMode = false;
            status = "已退出 FREE SESSION · 刚才的 Pattern 仍然保留";
            return;
        }

        var advance = new Rect(704, 648, 412, 52);
        if (tutorialRunActive)
            tutorialBeatSaveRect = advance;
        var wasEnabled = GUI.enabled;
        if (tutorialRunActive && (!tutorialBeatEdited || !tutorialMelodyAdded || !tutorialBeatPreviewed))
            GUI.enabled = false;
        var advanceLabel = tutorialRunActive &&
                           (!tutorialBeatEdited || !tutorialMelodyAdded || !tutorialBeatPreviewed)
            ? "先完成鼓点、旋律与试听"
            : "SAVE BEAT // 继续写词与录音 >";
        if (DrawBeatHardwareButton(advance, advanceLabel, true))
        {
            stage = Stage.Lyrics;
            status = "不用押韵。写日记、背菜单、乱说都可以。";
        }
        GUI.enabled = wasEnabled;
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
        var drawn = DrawPhoneInsetPanel(rect,
            selected ? new Color(.12f, .070f, .16f) : new Color(.055f, .041f, .073f),
            hovered, pressed);
        GUI.color = selected ? acid : new Color(.42f, .23f, .51f);
        GUI.DrawTexture(new Rect(drawn.x + 3f, drawn.y + 3f, drawn.width - 6f, 2f), whiteTexture);
        GUI.DrawTexture(new Rect(drawn.x + 12f, drawn.center.y - 3f, 6f, 6f), whiteTexture);
        GUI.color = interactive ? Color.white : new Color(.38f, .37f, .42f);
        GUI.Label(new Rect(drawn.x + 24f, drawn.y + 6f, drawn.width - 34f, drawn.height - 12f),
            label, beatButtonLabelStyle);
        GUI.color = Color.white;
        if (hovered) UseHandCursor(rect);
        return GUI.Button(rect, GUIContent.none, GUIStyle.none);
    }

    private void DrawBeatDrumRack(Rect rack)
    {
        var visibleTracks = bassTrackUnlocked ? new[] { 0, 1, 2, 4 } : new[] { 0, 1, 2 };
        var gridX = rack.x + 132f;
        const float stepPitch = 44f;
        const float stepWidth = 39f;
        var volumeX = gridX + stepPitch * 16f + 12f;
        var rowStart = rack.y + 76f;
        var rowHeight = bassTrackUnlocked ? 50f : 65f;
        var stepHeight = bassTrackUnlocked ? 39f : 52f;

        GUI.Label(new Rect(rack.x + 18f, rack.y + 12f, rack.width - 36f, 22f),
            "STEP SEQUENCER // 16 STEPS", smallStyle);
        GUI.Label(new Rect(rack.x + 18f, rack.y + 43f, 100f, 22f), "TRACK", phoneNavStyle);
        for (var step = 0; step < 16; step++)
        {
            var marker = step % 4 == 0 ? (step / 4 + 1).ToString() : step % 4 == 2 ? "&" : "·";
            GUI.color = step == currentBeatStep ? acid : new Color(.58f, .55f, .64f);
            GUI.Label(new Rect(gridX + step * stepPitch, rack.y + 43f, stepWidth, 22f),
                marker, phoneNavStyle);
            if (step % 4 == 0)
            {
                GUI.color = new Color(.30f, .15f, .38f, .34f);
                GUI.DrawTexture(new Rect(gridX + step * stepPitch - 3f, rack.y + 68f,
                    1f, rack.height - 80f), whiteTexture);
            }
        }
        GUI.color = Color.white;
        GUI.Label(new Rect(volumeX, rack.y + 43f, 150f, 22f), "LEVEL", phoneNavStyle);

        foreach (var track in visibleTracks)
        {
            var shownRow = Array.IndexOf(visibleTracks, track);
            var rowY = rowStart + shownRow * rowHeight;
            var flashed = Time.unscaledTime < padFlashUntil[track];
            GUI.color = flashed ? acid : new Color(.90f, .89f, .94f);
            GUI.Label(new Rect(rack.x + 18f, rowY + 2f, 102f, 22f),
                trackNames[track], phoneContactNameStyle);
            GUI.color = Color.white;
            GUI.Label(new Rect(rack.x + 18f, rowY + 24f, 102f, 24f),
                trackRoles[track], smallStyle);

            for (var step = 0; step < 16; step++)
            {
                var cell = new Rect(gridX + step * stepPitch, rowY, stepWidth, stepHeight);
                if (tutorialRunActive && track == 0 && step == 1)
                    tutorialBeatKickRect = TutorialContentRect(cell);
                if (!DrawBeatStepButton(cell, pattern[track, step],
                        step == currentBeatStep, step % 4 == 0,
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
            DrawBeatVolumeSlider(new Rect(volumeX + 12f, rowY + 4f, 116f, stepHeight - 8f), track);
        }
    }

    private bool DrawBeatStepButton(Rect rect, bool active, bool playhead, bool downbeat, string tooltip)
    {
        var hovered = rect.Contains(Event.current.mousePosition);
        var pressed = hovered && Event.current.type == EventType.MouseDown && Event.current.button == 0;
        var drawn = new Rect(rect.x, rect.y + (pressed ? 1f : 0f), rect.width, rect.height);

        GUI.color = new Color(.004f, .003f, .007f);
        GUI.DrawTexture(new Rect(drawn.x + 2f, drawn.y + 3f, drawn.width, drawn.height), whiteTexture);
        GUI.color = playhead ? beatColors[beatIndex] :
            downbeat ? new Color(.20f, .11f, .25f) : new Color(.10f, .075f, .13f);
        GUI.DrawTexture(drawn, whiteTexture);
        GUI.color = active
            ? new Color(.30f, .22f, .07f)
            : hovered ? new Color(.085f, .055f, .11f) : new Color(.025f, .020f, .035f);
        GUI.DrawTexture(new Rect(drawn.x + 3f, drawn.y + 3f,
            drawn.width - 6f, drawn.height - 6f), whiteTexture);
        if (active)
        {
            GUI.color = acid;
            GUI.DrawTexture(new Rect(drawn.center.x - 5f, drawn.center.y - 5f, 10f, 10f), whiteTexture);
            GUI.color = new Color(1f, 1f, .78f);
            GUI.DrawTexture(new Rect(drawn.center.x - 2f, drawn.center.y - 3f, 4f, 4f), whiteTexture);
        }
        if (playhead)
        {
            GUI.color = Color.white;
            GUI.DrawTexture(new Rect(drawn.x + 2f, drawn.y + 1f, drawn.width - 4f, 2f), whiteTexture);
        }
        GUI.color = Color.white;
        if (hovered) UseHandCursor(rect);
        return GUI.Button(rect, new GUIContent("", tooltip), GUIStyle.none);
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

    private void DrawMelodyRoll()
    {
        GUILayout.Label(
            "按住空白处向右拖：创建并拉长音符　·　上下拖：改变高低　·　右键：删除　·　五条音高都在安全调式内",
            smallStyle);
        var roll = GUILayoutUtility.GetRect(1000, 258, GUILayout.ExpandWidth(true));
        const float labelWidth = 108f;
        const float footerWidth = 122f;
        var grid = new Rect(roll.x + labelWidth, roll.y + 2,
            roll.width - labelWidth - footerWidth, 240f);
        if (tutorialRunActive)
        {
            // DrawMelodyRoll lives in the rack's nested area at (14, 96)
            // inside the main tutorial content area. Capture the rendered
            // grid instead of maintaining a second hard-coded hit box.
            tutorialMelodyGridRect = TutorialContentRect(new Rect(
                grid.x + 14f, grid.y + 96f, grid.width, grid.height));
        }
        var cellWidth = grid.width / 16f;
        var rowHeight = grid.height / 5f;
        var pitchLabels = new[] { "高 / 明亮", "偏高", "中", "偏低", "低 / 阴暗" };
        for (var row = 0; row < 5; row++)
        {
            var pitch = 4 - row;
            GUI.color = row % 2 == 0 ? new Color(.11f, .085f, .14f) : new Color(.075f, .06f, .10f);
            GUI.DrawTexture(new Rect(grid.x, grid.y + row * rowHeight, grid.width, rowHeight), whiteTexture);
            GUI.color = Color.white;
            GUI.Label(new Rect(roll.x, grid.y + row * rowHeight + 10, labelWidth - 8, 28),
                pitchLabels[row], smallStyle);
            for (var step = 0; step < 16; step++)
            {
                GUI.color = step % 4 == 0
                    ? new Color(.65f, .48f, .86f, .34f)
                    : new Color(.50f, .45f, .62f, .16f);
                GUI.DrawTexture(new Rect(grid.x + step * cellWidth, grid.y + row * rowHeight,
                    1f, rowHeight), whiteTexture);
            }
            GUI.color = new Color(.55f, .48f, .66f, .26f);
            GUI.DrawTexture(new Rect(grid.x, grid.y + row * rowHeight, grid.width, 1f), whiteTexture);
        }

        for (var step = 0; step < 16; step++)
        {
            if (melodyPitches[step] < 0 || melodyLengths[step] <= 0) continue;
            var pitch = Mathf.Clamp(melodyPitches[step], 0, 4);
            var row = 4 - pitch;
            var note = new Rect(
                grid.x + step * cellWidth + 2,
                grid.y + row * rowHeight + 5,
                Mathf.Min(melodyLengths[step], 16 - step) * cellWidth - 4,
                rowHeight - 10);
            GUI.color = step == melodyDragStart ? Color.white : beatColors[beatIndex];
            GUI.DrawTexture(note, whiteTexture);
            GUI.color = Color.black;
            GUI.Label(new Rect(note.x + 6, note.y + 4, note.width - 10, note.height - 6),
                note.width > 70f ? $"音 {pitch + 1}　{melodyLengths[step]}格" : "◆", tagStyle);
        }

        if (currentBeatStep >= 0)
        {
            GUI.color = acid;
            GUI.DrawTexture(new Rect(grid.x + currentBeatStep * cellWidth, grid.y, 3f, grid.height), whiteTexture);
        }
        GUI.color = Color.white;

        var currentEvent = Event.current;
        if (grid.Contains(currentEvent.mousePosition) &&
            (currentEvent.type == EventType.MouseDown || currentEvent.type == EventType.MouseDrag))
        {
            var pointedStep = Mathf.Clamp(Mathf.FloorToInt((currentEvent.mousePosition.x - grid.x) / cellWidth), 0, 15);
            var pointedRow = Mathf.Clamp(Mathf.FloorToInt((currentEvent.mousePosition.y - grid.y) / rowHeight), 0, 4);
            var pointedPitch = 4 - pointedRow;
            if (currentEvent.type == EventType.MouseDown && currentEvent.button == 1)
            {
                var existing = FindMelodyNoteAt(pointedStep, pointedPitch);
                if (existing >= 0)
                {
                    pattern[3, existing] = false;
                    melodyPitches[existing] = -1;
                    melodyLengths[existing] = 0;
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
                        pattern[3, melodyDragStart] = true;
                        melodyLengths[melodyDragStart] = 1;
                    }
                }
                if (melodyDragStart >= 0)
                {
                    melodyPitches[melodyDragStart] = pointedPitch;
                    melodyLengths[melodyDragStart] =
                        Mathf.Clamp(pointedStep - melodyDragStart + 1, 1, 16 - melodyDragStart);
                    pattern[3, melodyDragStart] = true;
                }
                currentEvent.Use();
            }
        }
        if (currentEvent.type == EventType.MouseUp && melodyDragStart >= 0)
        {
            var completedStep = melodyDragStart;
            melodyDragStart = -1;
            RebuildBeat(completedStep);
            status = $"旋律音符已保存：第 {completedStep / 4 + 1} 拍开始，长度 {melodyLengths[completedStep]} 格";
            currentEvent.Use();
        }

        GUI.Label(new Rect(grid.x + grid.width + 12, grid.y + 8, footerWidth - 12, 26),
            "MELODY 音量", smallStyle);
        var oldVolume = trackVolumes[3];
        trackVolumes[3] = GUI.HorizontalSlider(
            new Rect(grid.x + grid.width + 12, grid.y + 42, footerWidth - 20, 24),
            trackVolumes[3], 0f, 1.8f);
        GUI.Label(new Rect(grid.x + grid.width + 12, grid.y + 70, footerWidth - 12, 28),
            $"{Mathf.RoundToInt(trackVolumes[3] * 100f)}%", subtitleStyle);
        if (Mathf.Abs(oldVolume - trackVolumes[3]) > .001f)
            trackMixDirty = true;
        GUI.Label(new Rect(grid.x + grid.width + 12, grid.y + 126, footerWidth - 12, 80),
            "越高越明亮\n越低越阴暗\n拖得越长\n持续越久", smallStyle);
    }

    private int FindMelodyNoteAt(int step, int pitch)
    {
        for (var start = 0; start < 16; start++)
        {
            if (melodyPitches[start] != pitch || melodyLengths[start] <= 0) continue;
            if (step >= start && step < start + melodyLengths[start])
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
            var envelope = melodyInstrument == 2
                ? Mathf.Min(1f, t * 8f) * Mathf.Min(1f, (length - sample) / (rate * .16f))
                : Mathf.Exp(-t * (melodyInstrument == 1 ? 3.2f : 5.5f));
            var vibrato = melodyInstrument == 2
                ? 1f + Mathf.Sin(2f * Mathf.PI * 5.2f * t) * .008f
                : 1f;
            data[sample] = melodyInstrument == 4
                ? ReadSample(wave, sample) * envelope * .88f
                : ReadWavetable(wave, frequency * vibrato, t) * envelope * .72f;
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

        if (!includeLyricGuide || !transcriptionUsesLyricGuide ||
            string.IsNullOrWhiteSpace(lyrics))
            return prompt;

        var guide = lyrics.Replace("\r", " ").Replace("\n", " ").Trim();
        if (guide.Length > 180) guide = guide.Substring(0, 180);
        return prompt + " Possible lyrics for recognition context only: " + guide;
    }

    private static string ResolveFinalWhisperModel()
    {
        var modelDirectory = "/Users/axis/whisper-models";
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
        var modelDirectory = "/Users/axis/whisper-models";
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

    private void EnterRecordingStudio(bool useLyricGuide)
    {
        transcriptionUsesLyricGuide = useLyricGuide && !string.IsNullOrWhiteSpace(lyrics);
        vocalContentMode = transcriptionUsesLyricGuide ? 1 : 2;
        liveTranscript = "";
        liveTranscriptionStatus = transcriptionUsesLyricGuide ? "歌词本辅助已开启" : "现场发挥，不参考歌词本";
        stage = Stage.Record;
        status = Microphone.devices.Length > 0
            ? $"检测到麦克风：{Microphone.devices[0]} · 识别语言：{gameLanguageNames[gameLanguageIndex]}"
            : "没有检测到麦克风，可使用模拟Take继续";
    }

    private void DrawLyrics()
    {
        var pageEnabled = GUI.enabled;
        GUILayout.BeginHorizontal();
        GUILayout.Label(tutorialRunActive
            ? "TUTORIAL 2/5 // 写 3–4 句，或者直接使用示例歌词"
            : specialDissActive
                ? $"DISS PROGRAM // VS. {DissOpponent}　节目指定 Beat"
                : "歌词本（可选）// 写几句能让识别更准", subtitleStyle);
        GUILayout.FlexibleSpace();
        if (!tutorialRunActive &&
            GUILayout.Button($"识别语言 // {gameLanguageNames[gameLanguageIndex]}", buttonStyle,
                GUILayout.Width(220), GUILayout.Height(38)))
            gameLanguageIndex = (gameLanguageIndex + 1) % gameLanguageNames.Length;
        GUILayout.EndHorizontal();
        GUILayout.Space(14);
        if (specialDissActive)
        {
            GUILayout.BeginVertical(cardStyle, GUILayout.Height(126));
            GUILayout.Label(DissDossier, smallStyle);
            GUILayout.EndVertical();
            GUILayout.Space(8);
        }
        lyrics = GUILayout.TextArea(lyrics, bodyStyle, GUILayout.Height(specialDissActive ? 150 : 250));
        if (tutorialRunActive)
            tutorialLyricsTextRect = TutorialContentRect(GUILayoutUtility.GetLastRect());
        GUILayout.Space(12);
        GUILayout.Label(tutorialRunActive
            ? $"当前字数：{lyrics.Length}　·　写好后带着歌词进入录音棚"
            : $"任务关键词：{CurrentKeyword()}　　建议韵脚：{string.Join(" / ", CurrentTaskRhymeEndings())}\n" +
              $"当前字数：{lyrics.Length}　　歌词只辅助识别，不会替你演唱",
            smallStyle);
        GUILayout.Space(12);
        GUILayout.BeginHorizontal();
        if (specialDissActive && GUILayout.Button(
                beatSource.isPlaying ? "暂停指定 Beat" : "播放指定 Beat", buttonStyle, GUILayout.Height(58)))
        {
            if (beatSource.isPlaying) beatSource.Pause();
            else beatSource.UnPause();
        }
        var generateLyricsClicked = GUILayout.Button(
            lyricsAiGenerating ? "本地 AI 正在写……" : "给我一版新歌词",
            buttonStyle, GUILayout.Height(58));
        if (tutorialRunActive)
            tutorialLyricsGenerateRect = TutorialContentRect(GUILayoutUtility.GetLastRect());
        if (generateLyricsClicked && !lyricsAiGenerating)
            RequestNewLyrics();
        GUI.enabled = pageEnabled && !string.IsNullOrWhiteSpace(lyrics);
        if (GUILayout.Button("带着歌词本 →", buttonStyle, GUILayout.Height(58)))
            EnterRecordingStudio(true);
        if (tutorialRunActive)
            tutorialLyricsContinueRect = TutorialContentRect(GUILayoutUtility.GetLastRect());
        GUI.enabled = pageEnabled;
        GUILayout.EndHorizontal();
        GUILayout.Space(8);
        if (!tutorialRunActive &&
            GUILayout.Button("不写歌词 // 现场发挥进入录音棚 →", buttonStyle, GUILayout.Height(46)))
            EnterRecordingStudio(false);
    }

    private void DrawRecord()
    {
        var pageEnabled = GUI.enabled;
        GUILayout.Label(tutorialRunActive
            ? "TUTORIAL 3/5 // 录几句，试听后可以重录"
            : "逐句念也行，唱出来更好", subtitleStyle);
        GUILayout.Space(12);
        GUILayout.BeginHorizontal();
        GUILayout.BeginVertical(cardStyle, GUILayout.Width(650), GUILayout.Height(330));
        if (isArmingRecording || isRecording)
        {
            GUILayout.BeginHorizontal();
            GUILayout.Label(isArmingRecording
                ? "COUNT-IN // 漏音校准"
                : "REC MONITOR // 本地实时识别", subtitleStyle);
            GUILayout.FlexibleSpace();
            GUILayout.Label(isArmingRecording
                ? "正在校准 Beat 漏音"
                : liveTranscriptionBusy ? "● Whisper 正在听" : liveTranscriptionStatus,
                smallStyle);
            GUILayout.EndHorizontal();
            GUILayout.Space(8);

            if (isArmingRecording)
            {
                if (transcriptionUsesLyricGuide && !string.IsNullOrWhiteSpace(lyrics))
                {
                    foreach (var line in lyrics.Split(new[] { '\n' },
                                 StringSplitOptions.RemoveEmptyEntries))
                        GUILayout.Label("  " + line, bodyStyle, GUILayout.Height(34));
                }
                else
                {
                    GUILayout.Label("歌词本已合上。\n看着节拍，想到什么就唱什么。", bodyStyle,
                        GUILayout.Height(112));
                }
                GUILayout.FlexibleSpace();
                GUILayout.Label("请暂时不要说话，四拍后从第一句开始。", smallStyle,
                    GUILayout.Height(30f));
            }
            else
            {
                GUILayout.BeginHorizontal();
                GUILayout.BeginVertical(GUILayout.Width(282f));
                GUILayout.Label(transcriptionUsesLyricGuide
                    ? "LYRICS ALIGN // 跟唱进度"
                    : "FREESTYLE // 现场发挥", smallStyle);
                if (transcriptionUsesLyricGuide && !string.IsNullOrWhiteSpace(lyrics))
                {
                    GUILayout.Label(BuildGuidedLyricsMarkup(), liveTranscriptStyle,
                        GUILayout.Height(116f));
                    GUILayout.Label(
                        "<color=#78DCEC>蓝色</color> 已被模型确认　白色 跟唱进度",
                        liveTranscriptStyle, GUILayout.Height(24f));
                }
                else
                {
                    GUILayout.Label("歌词本已合上。\n识别只根据真正唱出的内容。", smallStyle,
                        GUILayout.Height(92f));
                }
                GUILayout.EndVertical();
                GUILayout.Space(12f);
                GUILayout.BeginVertical(GUILayout.Width(290f));
                GUILayout.Label("LIVE TRANSCRIPT // 实际唱词", smallStyle);
                GUILayout.Label(string.IsNullOrWhiteSpace(liveTranscript)
                        ? transcriptionUsesLyricGuide
                            ? "<color=#777180>快速模型正在后台确认。\n左侧提词会先按人声与拍点推进，不会再空白等待。</color>"
                            : "<color=#777180>……等待第一段可确认语句\n节奏反馈仍会即时计分。</color>"
                        : BuildLiveTranscriptMarkup(liveTranscript),
                    liveTranscriptStyle, GUILayout.Height(112f));
                GUILayout.Label(
                    $"<color=#BDFF14>绿色</color> 任务词　<color=#C58CFF>紫色</color> 押韵",
                    liveTranscriptStyle, GUILayout.Height(26f));
                GUILayout.EndVertical();
                GUILayout.EndHorizontal();
                GUILayout.FlexibleSpace();
                GUILayout.Label(BuildCompactInputMeterMarkup(liveInputLevel),
                    liveTranscriptStyle, GUILayout.Height(42f));
            }
        }
        else if (!string.IsNullOrWhiteSpace(liveTranscript))
        {
            GUILayout.BeginHorizontal();
            GUILayout.Label("FINAL TRANSCRIPT // 本地", subtitleStyle);
            GUILayout.FlexibleSpace();
            GUILayout.Label(liveTranscriptionStatus, smallStyle);
            GUILayout.EndHorizontal();
            GUILayout.Space(8);
            GUILayout.Label(BuildLiveTranscriptMarkup(liveTranscript),
                liveTranscriptStyle, GUILayout.Height(190));
            GUILayout.FlexibleSpace();
            GUILayout.Label($"任务词 // <color=#BDFF14>{EscapeRichText(CurrentKeyword())}</color>　" +
                            "<color=#C58CFF>紫色</color> = 疑似押韵",
                liveTranscriptStyle);
        }
        else
        {
            if (transcriptionUsesLyricGuide)
            {
                GUILayout.Label("歌词本辅助 // 跟唱进度已保留，最终文字仍在校正", smallStyle);
                GUILayout.Label(BuildGuidedLyricsMarkup(), liveTranscriptStyle,
                    GUILayout.Height(190f));
            }
            else
            {
                GUILayout.Label("现场发挥模式", subtitleStyle);
                GUILayout.Space(14);
                GUILayout.Label("歌词本已合上。识别只根据你真正唱出来的声音，不会按任务主题补词。", bodyStyle);
            }
            GUILayout.FlexibleSpace();
        }
        var elapsed = isRecording ? Time.time - recordStartedAt : 0f;
        GUILayout.Label(isArmingRecording ? $"COUNT-IN　{Mathf.Clamp(5 - countInBeat, 1, 4)}" :
            isRecording ? $"● REC  {elapsed:0.0}s / 12.0s" :
            vocalClip != null ? "TAKE 已保存，可重录或试听" : "最多录12秒，唱坏了也会正常发行", subtitleStyle);
        GUILayout.EndVertical();
        GUILayout.Space(20);
        GUILayout.BeginVertical(cardStyle, GUILayout.Width(360), GUILayout.Height(330));
        DrawFlowScorePanel();
        if (!isRecording && !isArmingRecording)
        {
            if (vocalClip == null)
            {
                var startClicked = GUILayout.Button("● 开始录音", buttonStyle, GUILayout.Height(68));
                if (tutorialRunActive)
                    tutorialRecordStartRect = TutorialContentRect(GUILayoutUtility.GetLastRect());
                if (startClicked)
                    StartRecording();
                GUILayout.Space(12);
                if (GUILayout.Button("使用模拟Take", buttonStyle, GUILayout.Height(50)))
                    CreateFallbackVocal();
            }
            else
            {
                GUILayout.Label($"TAKE CHECK　{vocalClip.length:0.0}s", subtitleStyle);
                if (tutorialRunActive)
                {
                    GUILayout.Label("先配着 Beat 听一遍。不满意就重录，满意就继续。", smallStyle);
                    GUILayout.Space(14);
                    if (GUILayout.Button("▶ 配 Beat 试听", buttonStyle, GUILayout.Height(58)))
                        PlayTakeTogether();
                    tutorialTakePreviewRect = TutorialContentRect(GUILayoutUtility.GetLastRect());
                    if (GUILayout.Button("■ 停止试听", buttonStyle, GUILayout.Height(42)))
                        StopTakePreview();
                    GUILayout.FlexibleSpace();
                    GUILayout.BeginHorizontal();
                    if (GUILayout.Button("↻ 重新录制", buttonStyle, GUILayout.Height(58)))
                        StartRecording();
                    if (GUILayout.Button("使用这个 Take →", buttonStyle, GUILayout.Height(58)))
                        StartMix();
                    tutorialTakeUseRect = TutorialContentRect(GUILayoutUtility.GetLastRect());
                    GUILayout.EndHorizontal();
                }
                else
                {
                    GUILayout.BeginHorizontal();
                    var oldContentBackground = GUI.backgroundColor;
                    GUI.backgroundColor = vocalContentMode == 1 ? acid : new Color(.22f, .20f, .28f);
                    if (GUILayout.Button("照歌词唱", buttonStyle, GUILayout.Height(34)))
                    {
                        vocalContentMode = 1;
                        transcriptionUsesLyricGuide = true;
                    }
                    GUI.backgroundColor = vocalContentMode == 2 ? acid : new Color(.22f, .20f, .28f);
                    if (GUILayout.Button("自由发挥", buttonStyle, GUILayout.Height(34)))
                    {
                        vocalContentMode = 2;
                        transcriptionUsesLyricGuide = false;
                    }
                    GUI.backgroundColor = oldContentBackground;
                    GUILayout.EndHorizontal();
                    GUILayout.Label(vocalContentMode == 0
                        ? "先标记实际唱法；未标记时 AI 不会假装听懂歌词。"
                        : vocalContentMode == 1 ? "评论可引用歌词本内容。" : "评论会忽略任务歌词，只评价本次声音与制作。",
                        smallStyle);
                    if (autoToneUnlocked &&
                        GUILayout.Button(autoToneEnabled ? "AUTO TUNE // ON" : "AUTO TUNE // OFF",
                            buttonStyle, GUILayout.Height(38)))
                        ToggleAutoTone();
                    if (autoToneUnlocked && autoToneEnabled)
                        GUILayout.Label(autoToneEngineStatus, smallStyle);
                    GUILayout.Space(8);
                    GUILayout.BeginHorizontal();
                    if (GUILayout.Button("只听人声", buttonStyle, GUILayout.Height(48)))
                        PlayVocalSolo();
                    if (GUILayout.Button("配 Beat 听", buttonStyle, GUILayout.Height(48)))
                        PlayTakeTogether();
                    GUILayout.EndHorizontal();
                    if (GUILayout.Button("■ 停止试听", buttonStyle, GUILayout.Height(42)))
                        StopTakePreview();
                    GUILayout.BeginHorizontal();
                    if (GUILayout.Button("提前", buttonStyle, GUILayout.Height(38)))
                        vocalTimingOffset = Mathf.Max(-.24f, vocalTimingOffset - .04f);
                    if (GUILayout.Button($"{vocalTimingOffset * 1000f:+0;-0;0}ms", buttonStyle, GUILayout.Height(38)))
                        vocalTimingOffset = 0f;
                    if (GUILayout.Button("延后", buttonStyle, GUILayout.Height(38)))
                        vocalTimingOffset = Mathf.Min(.24f, vocalTimingOffset + .04f);
                    GUILayout.EndHorizontal();
                    GUILayout.BeginHorizontal();
                    if (GUILayout.Button("↻ 重新录制", buttonStyle, GUILayout.Height(54)))
                        StartRecording();
                    if (GUILayout.Button("使用这个 Take →", buttonStyle, GUILayout.Height(54)))
                        StartMix();
                    GUILayout.EndHorizontal();
                }
            }
        }
        else if (isArmingRecording)
        {
            GUILayout.Label($"准备录音　{Mathf.Clamp(5 - countInBeat, 1, 4)}", subtitleStyle);
            GUILayout.Label("听完四拍，Beat 会从第一格重新开始", smallStyle);
        }
        else
        {
            var stopClicked = GUILayout.Button("结束录音", buttonStyle, GUILayout.Height(64));
            if (stopClicked)
                StopRecording();
        }
        GUI.enabled = pageEnabled;
        GUILayout.EndVertical();
        GUILayout.EndHorizontal();
    }

    private void DrawMix()
    {
        var pageEnabled = GUI.enabled;
        GUILayout.Space(35);
        GUILayout.BeginVertical(cardStyle, GUILayout.Height(360));
        GUILayout.Label(tutorialRunActive
            ? isMixing
                ? "TUTORIAL 4/5 // AI 正在混音"
                : "TUTORIAL 4/5 // 混音完成，提交厂牌"
            : isMixing ? "本地后期正在工作……" : "抢救完成", titleStyle);
        GUILayout.Space(30);
        var rect = GUILayoutUtility.GetRect(900, 26);
        GUI.color = new Color(0.19f, 0.18f, 0.25f);
        GUI.DrawTexture(rect, whiteTexture);
        GUI.color = beatColors[beatIndex];
        GUI.DrawTexture(new Rect(rect.x, rect.y, rect.width * mixProgress, rect.height), whiteTexture);
        GUI.color = Color.white;
        GUILayout.Space(24);
        GUILayout.Label(MixStatus(), bodyStyle);
        GUILayout.Label(isTranscribing ? "● " + transcriptionStatus : transcriptionStatus, smallStyle);
        if (!string.IsNullOrWhiteSpace(transcribedLyrics))
            GUILayout.Label($"实际唱词：{transcribedLyrics}", smallStyle);
        GUILayout.FlexibleSpace();
        GUI.enabled = pageEnabled && !isMixing && !isTranscribing;
        if (GUILayout.Button(tutorialRunActive
                ? "提交厂牌，完成发行 →"
                : "提交厂牌审核 →", buttonStyle, GUILayout.Height(62)))
        {
            GenerateRelease();
            stage = Stage.Release;
            status = "虚拟发行完成：没有任何录音离开你的电脑";
            BeginReleaseComments();
        }
        if (tutorialRunActive)
            tutorialMixSubmitRect = TutorialContentRect(GUILayoutUtility.GetLastRect());
        GUI.enabled = pageEnabled;
        GUILayout.EndVertical();
    }

    private void DrawRelease()
    {
        GUILayout.BeginHorizontal();
        GUILayout.BeginVertical(cardStyle, GUILayout.Width(400), GUILayout.Height(475));
        GUILayout.Label(tutorialRunActive
            ? "TUTORIAL 5/5 // 第一首歌已发行"
            : "厂牌审核", subtitleStyle);
        GUILayout.Label($"{DisplayPlayerId()} · {RatingName()}", titleStyle);
        GUILayout.Space(8);
        GUILayout.Label($"综合评级  {rating}/100", bodyStyle);
        GUILayout.Label($"模拟播放  {plays:N0}", bodyStyle);
        GUILayout.Label($"本次收入  ¥{releaseIncome}", bodyStyle);
        GUILayout.Label($"行头加成  {EquippedGearSummary()}", smallStyle);
        GUILayout.Space(18);
        GUILayout.Label(LeadReview(), bodyStyle);
        GUILayout.FlexibleSpace();
        GUILayout.Label($"AI抢救程度：{Mathf.Clamp(103 - rating, 18, 91)}%", smallStyle);
        GUILayout.EndVertical();
        GUILayout.Space(20);
        GUILayout.BeginVertical(cardStyle, GUILayout.Width(630), GUILayout.Height(475));
        GUILayout.Label("模拟互联网现场", subtitleStyle);
        commentsScroll = GUILayout.BeginScrollView(commentsScroll);
        for (var i = 0; i < liveComments.Count; i++)
            GUILayout.Label(liveComments[i], bodyStyle);
        if (aiGenerating)
            GUILayout.Label($"● {aiCommentStatus}", subtitleStyle);
        else
            GUILayout.Label(aiCommentStatus, smallStyle);
        GUILayout.EndScrollView();
        GUILayout.Space(12);
        if (GUILayout.Button(tutorialRunActive
                ? "完成教程，查看新委托 →"
                : "再做一首", buttonStyle, GUILayout.Height(58)))
            ResetRun();
        if (tutorialRunActive)
            tutorialReleaseFinishRect = TutorialContentRect(GUILayoutUtility.GetLastRect());
        GUILayout.EndVertical();
        GUILayout.EndHorizontal();
    }

    private void StartRecording()
    {
        CancelLiveTranscription(true);
        CancelFinalTranscription();
        vocalSource.Stop();
        vocalIsFallback = false;
        vocalContentMode = transcriptionUsesLyricGuide ? 1 : 2;
        transcribedLyrics = "";
        transcriptionStatus = "尚未分析实际唱词";
        ResetFlowScore();
        if (Microphone.devices.Length == 0)
        {
            status = "没有检测到麦克风，已生成模拟Take供流程测试";
            CreateFallbackVocal();
            return;
        }
        beatSource.Stop();
        autoToneClip = null;
        recordingLeakFloor = 0f;
        recordingGateThreshold = .012f;
        liveInputLevel = 0f;
        vocalClip = Microphone.Start(null, false, 18, 44100);
        isArmingRecording = true;
        isRecording = false;
        countInBeat = 1;
        status = "麦克风预热中……随后进行四拍倒数";
        StartCoroutine(ArmRecordingRoutine());
    }

    private IEnumerator ArmRecordingRoutine()
    {
        var waitStarted = Time.realtimeSinceStartup;
        while (Microphone.GetPosition(null) <= 0 && Time.realtimeSinceStartup - waitStarted < 2f)
            yield return null;
        if (!isArmingRecording) yield break;

        beatSource.volume = .34f;
        beatSource.time = 0f;
        beatSource.Play();
        var secondsPerBeat = 60f / beatBpms[beatIndex];
        var calibrationTotal = 0f;
        var calibrationPeak = 0f;
        var calibrationSamples = 0;
        for (var beat = 1; beat <= 4; beat++)
        {
            countInBeat = beat;
            status = $"倒数 {5 - beat}　·　正在校准房间与扬声器漏音";
            var beatEndsAt = Time.realtimeSinceStartup + secondsPerBeat;
            while (Time.realtimeSinceStartup < beatEndsAt)
            {
                if (!isArmingRecording) yield break;
                var rawLevel = MeasureRecentInputLevel(vocalClip, Microphone.GetPosition(null));
                calibrationTotal += rawLevel;
                calibrationPeak = Mathf.Max(calibrationPeak, rawLevel);
                calibrationSamples++;
                yield return null;
            }
        }

        recordingLeakFloor = calibrationSamples > 0
            ? calibrationTotal / calibrationSamples
            : 0f;
        recordingGateThreshold = Mathf.Max(.008f,
            Mathf.Lerp(recordingLeakFloor, calibrationPeak, .48f) * 1.15f);
        beatSource.Stop();
        beatSource.time = 0f;
        const double scheduleLead = .08d;
        recordingStartSample = Mathf.Max(0,
            Microphone.GetPosition(null) + Mathf.RoundToInt((float)scheduleLead * 44100));
        var dspStart = AudioSettings.dspTime + scheduleLead;
        beatSource.PlayScheduled(dspStart);
        isArmingRecording = false;
        isRecording = true;
        recordStartedAt = Time.time + .08f;
        liveTranscriptionStatus = "正在检测输入音量";
        var liveGeneration = liveTranscriptionGeneration;
        StartCoroutine(LiveTranscriptionRoutine(liveGeneration));
        status = "● REC　从第一拍开始 · 最多录12秒";
    }

    private void StopRecording()
    {
        if (!isRecording) return;
        var position = Microphone.GetPosition(null);
        Microphone.End(null);
        isRecording = false;
        isArmingRecording = false;
        beatSource.volume = .55f;
        CancelLiveTranscription(false);
        liveInputLevel = 0f;
        if (position <= recordingStartSample)
        {
            CreateFallbackVocal();
            status = "麦克风没有返回有效声音，已使用模拟Take";
            return;
        }
        vocalClip = TrimClipRange(vocalClip, recordingStartSample, position);
        SuppressRecordedBeatLeak(vocalClip, recordingGateThreshold);
        vocalIsFallback = false;
        autoToneClip = null;
        status = "Take已保存 · 正在本地计算 FLOW SCORE";
        transcriptionStatus = "正在分析关键词与押韵……";
        flowScoreFeedback = "正在本地识别歌词并计算加分……";
        var scoreGeneration = ++transcriptionGeneration;
        StartCoroutine(TranscribeVocalRoutine(scoreGeneration));
    }

    private IEnumerator LiveTranscriptionRoutine(int generation)
    {
        var nextSnapshotAt = Time.realtimeSinceStartup + 2.0f;
        var voiceSeenSinceSnapshot = false;
        var previousMonitorAt = Time.realtimeSinceStartup;
        while (isRecording && generation == liveTranscriptionGeneration)
        {
            var monitorAt = Time.realtimeSinceStartup;
            var monitorDelta = Mathf.Clamp(monitorAt - previousMonitorAt, 0f, .2f);
            previousMonitorAt = monitorAt;
            var position = Microphone.GetPosition(null);
            var rawLevel = MeasureRecentInputLevel(vocalClip, position);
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
                position > recordingStartSample + Mathf.RoundToInt(1.8f * 44100f))
            {
                var snapshot = TrimClipRange(vocalClip, recordingStartSample, position);
                SuppressRecordedBeatLeak(snapshot, recordingGateThreshold);
                StartCoroutine(TranscribeAndDestroyLiveSnapshot(snapshot, generation));
                nextSnapshotAt = Time.realtimeSinceStartup + 3.0f;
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
        if (clip == null || position <= 0) return 0f;
        const int window = 2048;
        var length = Mathf.Min(window, position);
        var samples = new float[length * clip.channels];
        var offset = Mathf.Max(0, position - length);
        if (!clip.GetData(samples, offset)) return 0f;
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

    private IEnumerator TranscribeLiveSnapshot(AudioClip snapshot, int generation)
    {
        const string whisperExecutable = "/opt/homebrew/bin/whisper-cli";
        var whisperModel = ResolveLiveWhisperModel();
        if (!File.Exists(whisperExecutable) || !File.Exists(whisperModel))
        {
            liveTranscriptionStatus = "未找到 Whisper";
            yield break;
        }

        liveTranscriptionBusy = true;
        liveTranscriptionStatus = "正在识别临时唱词";
        var workDirectory = Path.Combine(Application.temporaryCachePath, "undergo-whisper-live");
        Directory.CreateDirectory(workDirectory);
        var token = DateTime.UtcNow.Ticks.ToString();
        var wavPath = Path.Combine(workDirectory, $"live-{token}.wav");
        var outputPrefix = Path.Combine(workDirectory, $"live-{token}-text");
        try
        {
            WriteClipAsWav(snapshot, wavPath);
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
        while (process != null && !process.HasExited &&
               Time.realtimeSinceStartup - startedAt < 45f &&
               generation == liveTranscriptionGeneration)
            yield return null;

        if (generation != liveTranscriptionGeneration)
        {
            try
            {
                if (process != null && !process.HasExited) process.Kill();
            }
            catch { }
            liveTranscriptionBusy = false;
            yield break;
        }

        if (process == null || !process.HasExited)
        {
            try { process?.Kill(); } catch { }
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
                liveTranscript = result;
                UpdateGuidedAlignmentFromTranscript(result);
                UpdateFlowScore(result);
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

    private void CancelLiveTranscription(bool clearText)
    {
        liveTranscriptionGeneration++;
        try
        {
            if (liveWhisperProcess != null && !liveWhisperProcess.HasExited)
                liveWhisperProcess.Kill();
        }
        catch { }
        liveWhisperProcess = null;
        liveTranscriptionBusy = false;
        liveInputLevel = 0f;
        if (clearText)
        {
            liveTranscript = "";
            liveTranscriptionStatus = "等待录音";
        }
    }

    private string BuildLiveTranscriptMarkup(string transcript)
    {
        var keyword = CurrentKeyword();
        var highlightedKeyword = MatchedKeywordToken(transcript, keyword);
        var rhymeIndices = FindLikelyRhymeEndings(transcript);
        var builder = new StringBuilder("<color=#AAA6B5>");
        for (var index = 0; index < transcript.Length;)
        {
            if (!string.IsNullOrWhiteSpace(highlightedKeyword) &&
                index + highlightedKeyword.Length <= transcript.Length &&
                string.Compare(transcript, index, highlightedKeyword, 0,
                    highlightedKeyword.Length, StringComparison.OrdinalIgnoreCase) == 0)
            {
                builder.Append("<color=#BDFF14><b>")
                    .Append(EscapeRichText(transcript.Substring(index, highlightedKeyword.Length)))
                    .Append("</b></color>");
                index += highlightedKeyword.Length;
                continue;
            }

            var character = EscapeRichText(transcript[index].ToString());
            if (rhymeIndices.Contains(index))
                builder.Append("<color=#C58CFF><b>").Append(character).Append("</b></color>");
            else
                builder.Append(character);
            index++;
        }
        builder.Append("</color>");
        return builder.ToString();
    }

    private void UpdateGuidedPerformance(float deltaTime)
    {
        if (!transcriptionUsesLyricGuide || string.IsNullOrWhiteSpace(lyrics) ||
            !isRecording || liveInputLevel <= .012f)
            return;

        guidedVoiceSeconds += Mathf.Max(0f, deltaTime);
        var lyricCharacters = Mathf.Max(1, CompactLyricText(lyrics).Length);
        var expectedVocalSeconds = Mathf.Clamp(lyricCharacters * .12f, 4.5f, 11f);
        var voiceProgress = guidedVoiceSeconds / expectedVocalSeconds;
        var elapsedProgress = Mathf.Clamp01((Time.time - recordStartedAt) / 11.5f);
        guidedLyricProgress = Mathf.Max(guidedLyricProgress,
            Mathf.Clamp01(Mathf.Min(voiceProgress, elapsedProgress + .16f)));

        if (guidedVoiceSeconds - guidedLastRhythmAwardAt < .62f ||
            flowRhythmHits >= 10)
            return;
        guidedLastRhythmAwardAt = guidedVoiceSeconds;
        flowRhythmHits++;
        var gained = RecalculateFlowScore();
        if (gained > 0)
        {
            flowScoreFlashUntil = Time.unscaledTime + .55f;
            flowScoreFeedback = $"+{gained}　持续踩拍 · 实际歌词仍由模型确认";
        }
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

    private string BuildGuidedLyricsMarkup()
    {
        var lines = lyrics.Split(new[] { '\n' }, StringSplitOptions.RemoveEmptyEntries);
        var totalCharacters = Mathf.Max(1, CompactLyricText(lyrics).Length);
        var estimatedCutoff = Mathf.Clamp(
            Mathf.RoundToInt(guidedLyricProgress * totalCharacters), 0, totalCharacters);
        var confirmedCutoff = Mathf.Clamp(
            Mathf.RoundToInt(guidedConfirmedProgress * totalCharacters), 0, estimatedCutoff);
        var meaningfulIndex = 0;
        var builder = new StringBuilder();
        foreach (var rawLine in lines)
        {
            var line = rawLine.Trim();
            if (line.Length == 0) continue;
            var lineStart = meaningfulIndex;
            var lineLength = CompactLyricText(line).Length;
            var currentLine = estimatedCutoff >= lineStart &&
                              estimatedCutoff < lineStart + Mathf.Max(1, lineLength);
            builder.Append(currentLine ? "<color=#BDFF14>▶</color> " : "　 ");
            foreach (var character in line)
            {
                var meaningful = char.IsLetterOrDigit(character);
                var color = meaningfulIndex < confirmedCutoff
                    ? "#78DCEC"
                    : meaningfulIndex < estimatedCutoff ? "#F4F0FA" : "#5E5869";
                builder.Append("<color=").Append(color).Append(">")
                    .Append(EscapeRichText(character.ToString())).Append("</color>");
                if (meaningful) meaningfulIndex++;
            }
            builder.Append('\n');
        }
        return builder.ToString().TrimEnd();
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
        GUILayout.Label($"节奏 {flowRhythmHits}　词 {flowKeywordHits}　押韵 {flowRhymeHits}",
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
        flowRhythmHits = 0;
        flowScoreFeedback = "等待开麦";
        lastFlowScoredTranscript = "";
        flowScoreFlashUntil = 0f;
        guidedLyricProgress = 0f;
        guidedConfirmedProgress = 0f;
        guidedVoiceSeconds = 0f;
        guidedLastRhythmAwardAt = 0f;
    }

    private void UpdateFlowScore(string transcript)
    {
        transcript = (transcript ?? "").Trim();
        if (string.IsNullOrWhiteSpace(transcript) ||
            string.Equals(transcript, lastFlowScoredTranscript, StringComparison.Ordinal))
            return;

        var keyword = CurrentKeyword();
        var detectedKeywordHits = KeywordMatched(transcript, keyword) ? 1 : 0;
        var rhymeEndingCount = FindLikelyRhymeEndings(transcript).Count;
        var detectedRhymeHits = rhymeEndingCount / 2;
        flowKeywordHits = Mathf.Max(flowKeywordHits, detectedKeywordHits);
        flowRhymeHits = Mathf.Max(flowRhymeHits, detectedRhymeHits);
        lastFlowScoredTranscript = transcript;

        var gained = RecalculateFlowScore();
        if (gained > 0)
            flowScoreFlashUntil = Time.unscaledTime + 1.1f;
        flowScoreFeedback = gained == 0
            ? "识别文字已更新 · 已获得的最高分不会被重复刷取"
            : flowKeywordHits > 0 && flowRhymeHits > 0
                ? $"+{gained}　任务词命中，句尾也押上了"
                : flowKeywordHits > 0
                    ? $"+{gained}　听到任务词「{keyword}」"
                    : flowRhymeHits > 0
                        ? $"+{gained}　检测到 {flowRhymeHits} 组句尾押韵"
                        : "没有命中也不扣分，乱唱同样可以发行";
    }

    private int RecalculateFlowScore()
    {
        var previousScore = flowScore;
        flowScore = Mathf.Clamp(
            flowRhythmHits * 3 + flowKeywordHits * 35 + flowRhymeHits * 20,
            0, 100);
        return Mathf.Max(0, flowScore - previousScore);
    }

    private static bool KeywordMatched(string transcript, string keyword)
    {
        if (string.IsNullOrWhiteSpace(transcript) || string.IsNullOrWhiteSpace(keyword))
            return false;
        if (transcript.IndexOf(keyword, StringComparison.OrdinalIgnoreCase) >= 0)
            return true;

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

    private static string MatchedKeywordToken(string transcript, string keyword)
    {
        if (string.IsNullOrWhiteSpace(transcript) || string.IsNullOrWhiteSpace(keyword))
            return "";
        if (transcript.IndexOf(keyword, StringComparison.OrdinalIgnoreCase) >= 0)
            return keyword;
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

    private static string EscapeRichText(string value)
    {
        return (value ?? "").Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;");
    }

    private void StartMix()
    {
        if (isRecording) StopRecording();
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
            mixProgress = Mathf.Min(1f, mixProgress + Time.deltaTime / 3.2f);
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
            takeKind == VocalTakeKind.Simulated)
        {
            transcriptionStatus = takeKind == VocalTakeKind.Silent
                ? "本地识别：没有检测到足够清晰的人声"
                : "本地识别：本次没有真实可转写的人声";
            flowScoreFeedback = takeKind == VocalTakeKind.Silent
                ? "没有听到清晰人声，靠近麦克风重录会更容易得分"
                : "本次 Take 不计分，但仍然可以发行";
            isTranscribing = false;
            yield break;
        }

        const string whisperExecutable = "/opt/homebrew/bin/whisper-cli";
        var whisperModel = ResolveFinalWhisperModel();
        if (!File.Exists(whisperExecutable) || !File.Exists(whisperModel))
        {
            transcriptionStatus = "未找到本地 Whisper，评论将不引用歌词本";
            flowScoreFeedback = RecognitionFallbackFeedback("未找到本地识别模型");
            isTranscribing = false;
            yield break;
        }

        var workDirectory = Path.Combine(Application.temporaryCachePath, "undergo-whisper");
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

        var usingTurbo = whisperModel.IndexOf("large-v3-turbo", StringComparison.OrdinalIgnoreCase) >= 0;
        transcriptionStatus = usingTurbo
            ? "Whisper large-v3-turbo 正在分析完整 Take……"
            : "未安装 large-v3-turbo，暂时使用 Base 回退识别……";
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
            transcriptionStatus = $"Whisper 启动失败：{exception.Message}";
            flowScoreFeedback = RecognitionFallbackFeedback("识别没有启动");
            isTranscribing = false;
            yield break;
        }

        var startedAt = Time.realtimeSinceStartup;
        while (process != null && !process.HasExited &&
               Time.realtimeSinceStartup - startedAt < 150f &&
               generation == transcriptionGeneration)
            yield return null;

        if (generation != transcriptionGeneration)
        {
            try
            {
                if (process != null && !process.HasExited) process.Kill();
            }
            catch { }
            if (process != null) process.Dispose();
            if (finalWhisperProcess == process) finalWhisperProcess = null;
            yield break;
        }

        if (process == null || !process.HasExited)
        {
            try { process?.Kill(); } catch { }
            transcriptionStatus = "Whisper 超时，评论不会擅自引用歌词";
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
            ? "Whisper 没有听清实际唱词，评论不会套用任务歌词"
            : $"本地转写完成 · {transcribedLyrics.Length} 字 · 录音未上传";
        if (!string.IsNullOrWhiteSpace(transcribedLyrics))
        {
            UpdateGuidedAlignmentFromTranscript(transcribedLyrics);
            UpdateFlowScore(transcribedLyrics);
        }
        else
            flowScoreFeedback = RecognitionFallbackFeedback("没有听清实际唱词");
        isTranscribing = false;
        process.Dispose();
        if (finalWhisperProcess == process) finalWhisperProcess = null;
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
        try
        {
            if (finalWhisperProcess != null && !finalWhisperProcess.HasExited)
                finalWhisperProcess.Kill();
        }
        catch { }
        finalWhisperProcess = null;
        isTranscribing = false;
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
        if (cleaned.Length > 240) cleaned = cleaned.Substring(0, 240);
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
        var takeKind = AnalyzeVocalTake(out var takeRms, out var takeActivity);
        if (specialDissActive)
        {
            liveComments.Add($"@{DissOpponent}：你那七个人的厂牌群，现在还剩几个在线？");
            liveComments.Add("@地下档案馆：他说你组合散了以后半年没开麦，真的假的");
            liveComments.Add("路人：等下，他第三句是不是提到了那张没发完的 mixtape");
        }
        AddTakeAwareOfflineComments(takeKind);
        liveComments.Add("前排");
        liveComments.Add("🔥🔥🔥");
        if (takeKind == VocalTakeKind.Performed)
            liveComments.Add(commentTemplates[(briefIndex + beatIndex + 4) % commentTemplates.Length]);
        commentsScroll = Vector2.zero;

        if (!localAiEnabled)
        {
            aiGenerating = false;
            aiCommentStatus = "本地 AI 已关闭 · 当前为人工评论包";
            return;
        }
        aiGenerating = true;
        aiCommentStatus = "更多网友正在赶来……";
        StartCoroutine(GenerateAiComments(releaseGeneration));
    }

    private VocalTakeKind AnalyzeVocalTake(out float rms, out float activeRatio)
    {
        rms = 0f;
        activeRatio = 0f;
        if (vocalClip == null) return VocalTakeKind.Missing;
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

    private static string VocalTakeSummary(VocalTakeKind kind, float rms, float activeRatio)
    {
        var evidence = $"本地响度 {rms:0.000}，有效声音 {activeRatio * 100f:0}%";
        switch (kind)
        {
            case VocalTakeKind.Missing: return "没录：没有人声 Take";
            case VocalTakeKind.Silent: return $"近乎静音：{evidence}";
            case VocalTakeKind.Fragmented: return $"断断续续，无法确认完整演唱：{evidence}";
            case VocalTakeKind.Unscripted: return $"有明显人声但歌词本为空，视为无歌词即兴或实验演唱：{evidence}";
            case VocalTakeKind.Simulated: return "系统模拟：没有真实麦克风录音，使用测试人声占位";
            default: return $"正常演唱：检测到持续有效人声，歌词本可作为评论依据；{evidence}";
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
        var generation = ++lyricsGeneration;
        if (!localAiEnabled)
        {
            lyrics = BuildOfflineLyricVariation(generation);
            tutorialLyricsGenerated = true;
            status = "本地 AI 已关闭 · 使用离线歌词变体";
            return;
        }
        lyricsAiGenerating = true;
        status = "本地 AI 正在根据当前任务重写歌词……";
        StartCoroutine(GenerateNewLyrics(generation));
    }

    private IEnumerator GenerateNewLyrics(int generation)
    {
        var previous = lyrics ?? "";
        if (previous.Length > 240) previous = previous.Substring(0, 240);
        var rhymeEndings = CurrentTaskRhymeEndings();
        var prompt =
            "/no_think\n" +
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
                    generatedLines[0] = CurrentKeyword() + "，" + generatedLines[0];
                var candidate = generatedLines.GetRange(0, 4);
                if (LyricsFollowRhymeScheme(candidate, rhymeEndings))
                {
                    lyrics = string.Join("\n", candidate);
                    status = $"本地 AI 已写出统一韵脚 · {string.Join(" / ", rhymeEndings)}";
                }
                else
                {
                    lyrics = BuildOfflineLyricVariation(generation);
                    status = "AI 没守住句尾韵脚 · 已换成经过校验的押韵版本";
                }
            }
            else
            {
                lyrics = BuildOfflineLyricVariation(generation);
                status = request.result == UnityWebRequest.Result.Success
                    ? "AI 这次没写满四句 · 已使用离线歌词变体"
                    : "未连接 Ollama · 已使用离线歌词变体";
            }
        }
        lyricsAiGenerating = false;
        tutorialLyricsGenerated = true;
    }

    private string[] CurrentTaskRhymeEndings()
    {
        return taskRhymeEndings[Mathf.Clamp(briefIndex, 0, taskRhymeEndings.Length - 1)];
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
            result[0] = CurrentKeyword() + "，" + result[0];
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
                          (transcriptAvailable ? $"；Whisper实际转写：{transcribedLyrics}" :
                          (vocalContentMode == 1 ? "；玩家确认照歌词本演唱" :
                           vocalContentMode == 2 ? "；玩家确认自由发挥，实际唱词未知" :
                           "；玩家未确认实际演唱内容"));
        var prompt =
            "/no_think\n" +
            "你在模拟一款地下说唱生涯游戏的中文评论区。根据本次作品的真实证据生成4条评论。\n" +
            "规则：每行一条；不要编号；每条6到22字；不要解释笑点；不要写完整小作文；" +
            "不要重复事实；口语化；四条语气必须不同；最多一条使用比喻；可以有一条只写几个字。\n" +
            "禁止通用夸奖，禁止凭空声称听到了录音里不存在的歌词。\n" +
            "若演唱状态是没录、近乎静音或系统模拟：四条都优先吐槽这个事实，不得引用歌词本内容，" +
            "可以称为实验音乐，但必须指出实验具体失败在哪里。\n" +
            "若演唱状态是无歌词即兴或断断续续：至少两条评论吐槽人声表现，不得假装逐字听懂。\n" +
            "只有“允许引用歌词证据”为真时，至少两条必须直接抓住歌词中的具体原词、物件或行为来开玩笑；" +
            "不能只说“歌词很真实”“很有感觉”。\n" +
            "“允许引用歌词证据”为假时，必须忽略任务主题、必须词和歌词本内容，禁止说玩家唱了失恋、恋爱等主题，" +
            "只能评论可确认的人声状态、Beat、评分、行头或无法听懂这一事实。\n" +
            "账号任选：@beat警察只谈节奏，@厂牌财务只谈钱，@地下档案馆翻旧账，普通路人随口说。\n" +
            $"玩家ID：{DisplayPlayerId()}\n" +
            $"主题：{CurrentBriefTitle()}；情绪：{CurrentBriefMood()}\n" +
            $"任务：{CurrentBriefDescription()}\n" +
            $"必须词：{CurrentKeyword()}\n" +
            $"是否完成必须词：{safeLyrics.Contains(CurrentKeyword())}\n" +
            (specialDissActive ? $"Diss对手：{DissOpponent}；对手正在暗示玩家旧组合解散后曾长期停麦，但不要解释完整背景。\n" : "") +
            $"Beat：{beatNames[beatIndex]}，{beatBpms[beatIndex]} BPM\n" +
            $"玩家行头：{EquippedGearSummary()}\n" +
            $"评分：{rating}/100；播放：{plays}；AI修正：{Mathf.Clamp(103 - rating, 18, 91)}%\n" +
            $"演唱状态：{takeSummary}\n" +
            $"允许引用歌词证据：{lyricEvidenceAllowed}\n" +
            $"可用的实际唱词证据：{(lyricEvidenceAllowed ? safeLyrics : "没有，禁止猜测")}\n" +
            "只输出4行评论。";

        var requestData = new OllamaRequest { prompt = prompt };
        using (var request = CreateOllamaRequest(requestData, 30))
        {
            yield return request.SendWebRequest();
            if (generation != releaseGeneration) yield break;

            if (request.result != UnityWebRequest.Result.Success)
            {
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
            var lines = CleanAiLines(response != null ? response.response : "");
            if (lines.Count == 0)
            {
                aiGenerating = false;
                aiCommentStatus = "AI 本轮保持沉默 · 评论区认为这也是态度";
                yield break;
            }

            aiCommentStatus = "评论正在涌入……";
            foreach (var line in lines)
            {
                if (generation != releaseGeneration) yield break;
                yield return new WaitForSecondsRealtime(.7f);
                liveComments.Add(line);
                commentsScroll.y = 100000f;
            }
            aiGenerating = false;
            aiCommentStatus = $"本地 AI 已追加 {lines.Count} 条 · 录音未发送";
        }
    }

    private static UnityWebRequest CreateOllamaRequest(OllamaRequest data, int timeoutSeconds)
    {
        var request = new UnityWebRequest("http://127.0.0.1:11434/api/generate", "POST");
        var bytes = Encoding.UTF8.GetBytes(JsonUtility.ToJson(data));
        request.uploadHandler = new UploadHandlerRaw(bytes);
        request.downloadHandler = new DownloadHandlerBuffer();
        request.SetRequestHeader("Content-Type", "application/json");
        request.timeout = timeoutSeconds;
        return request;
    }

    private static List<string> CleanAiLines(string raw)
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
            if (line.Length > 48) line = line.Substring(0, 48);
            result.Add(line);
            if (result.Count == 4) break;
        }
        return result;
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
        var evaluatedLyrics = !string.IsNullOrWhiteSpace(transcribedLyrics) ? transcribedLyrics : lyrics ?? "";
        var keywordBonus = KeywordMatched(evaluatedLyrics, CurrentKeyword()) ? 9 : 0;
        var rhymeBonus = Mathf.Clamp(flowRhymeHits * 3, 0, 8);
        var lengthBonus = Mathf.Clamp(evaluatedLyrics.Length / 8, 5, 20);
        rating = 55 + keywordBonus + rhymeBonus + lengthBonus + beatIndex * 3 + (gearEquipped[2] ? 5 : 0);
        rating = Mathf.Clamp(rating, 58, 93);
        plays = 620 + rating * rating + (briefIndex + 1) * 731;
        if (gearEquipped[0]) plays = Mathf.RoundToInt(plays * 1.08f);
        releaseIncome = Mathf.Max(38, plays / 23);
        if (gearEquipped[1]) releaseIncome = Mathf.RoundToInt(releaseIncome * 1.12f);
        cash += releaseIncome;
        fans += Mathf.Max(4, plays / 420);
        labelHealth = Mathf.Clamp(labelHealth + Mathf.Max(4, rating / 8), 0, 100);
        daysLeft = Mathf.Max(0, daysLeft - 1);
    }

    private string RatingName()
    {
        if (rating >= 88) return "A · 立刻发行";
        if (rating >= 76) return "B · 有点东西";
        if (rating >= 65) return "C · 黑红候选";
        return "D · 烂得具体";
    }

    private string LeadReview()
    {
        var takeKind = AnalyzeVocalTake(out _, out _);
        var actualLyrics = !string.IsNullOrWhiteSpace(transcribedLyrics) ? transcribedLyrics : lyrics ?? "";
        if (takeKind == VocalTakeKind.Missing)
            return "制作总监：你提交了一首没有人声的 Rap。概念很大胆，歌手本人更加大胆地没有出现。";
        if (takeKind == VocalTakeKind.Silent)
            return "制作总监：这是实验音乐，但这场实验很失败。我们把监听音量开到最大，只听见了厂牌的电流声。";
        if (takeKind == VocalTakeKind.Fragmented)
            return "A&R：人声断断续续，像每唱半句就收到一次欠款提醒。至少情绪非常符合厂牌现状。";
        if (takeKind == VocalTakeKind.Unscripted)
            return "制作总监：歌词本是空的，人声却很忙。我们暂时把它归类为即兴，避免归类为事故。";
        if (takeKind == VocalTakeKind.Simulated)
            return "A&R：系统替你唱完了这一段。严格来说这是厂牌历史上出勤最稳定的艺人。";
        if (string.IsNullOrWhiteSpace(transcribedLyrics) && vocalContentMode == 2)
            return "A&R：你确认这段属于自由发挥。自由是听见了，具体发挥到哪里暂时没有人能作证。";
        if (string.IsNullOrWhiteSpace(transcribedLyrics) && vocalContentMode == 0)
            return "制作总监：检测到了人声，但没有转写结果。为了避免造谣，本轮只确认你确实来过录音棚。";
        if (!actualLyrics.Contains(CurrentKeyword()))
            return $"A&R：要求你唱“{CurrentKeyword()}”，你一句没提。态度很地下，执行很地底。";
        if (specialDissActive)
            return rating >= 76
                ? $"节目导演：{DissOpponent} 的档案你用了三条，唯独没提高鞋垫。克制得像有律师在场。"
                : "节目导演：攻击点很多，但你的 Punchline 像在排队进场。对手已经开始截表情包。";
        if (actualLyrics.Length < 28)
            return "制作总监：歌词不多，但每个字都像按字收费。极简主义部门表示认可。";
        if (briefIndex == 0)
            return "A&R：你用了四句话证明自己早就放下了，其中没有一句听起来像放下。很诚实。";
        if (briefIndex == 1)
            return "制作总监：关系进度只有四天，混响已经加到了婚礼现场。建议先发行，别先求婚。";
        if (briefIndex == 2)
            return "A&R：三个人唱出了三百人的压迫感。唯一的问题是其中一位九点前必须回家。";
        if (briefIndex == 3)
            return "厂牌老板：歌里已经拿奖了，现实里还欠房租。这个落差非常具有国际巨星气质。";
        if (briefIndex == 4)
            return "A&R：前两句都在互损，最后一句差点说出舍不得。好在你及时把情绪压回去了。";
        if (briefIndex == 5)
            return "厂牌财务：这首不能立刻解决欠租，但建议发行后先打电话回家。评级不重要。";
        return $"A&R：你把“{CurrentKeyword()}”唱出了年度预算会的紧张感。第三句经过抢救，现在已经能独立呼吸。";
    }

    private string SuggestedLyrics()
    {
        if (specialDissActive)
            return "链子说限量 包装写着批发\n北区的传说穿着南区校花\n广告从不接 除非鞋垫加价\n小豪别关麦 轮到你回答";
        return suggestedVerses[briefIndex];
    }

    private string CurrentKeyword()
    {
        return specialDissActive ? DissKeyword : keywords[briefIndex];
    }

    private string CurrentBriefTitle()
    {
        return specialDissActive ? $"DISS PROGRAM：VS. {DissOpponent}" : briefTitles[briefIndex];
    }

    private string CurrentBriefMood()
    {
        return specialDissActive ? "节目效果 / 有律师在场" : briefMoods[briefIndex];
    }

    private string CurrentBriefDescription()
    {
        return specialDissActive ? $"使用节目组 Beat，根据档案回击 {DissOpponent}。" : briefs[briefIndex];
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
            firstSongTutorialComplete = true;
        tutorialRunActive = false;
        tutorialBeatEdited = false;
        tutorialMelodyTabOpened = false;
        tutorialMelodyAdded = false;
        tutorialBeatPreviewed = false;
        tutorialLyricsGenerated = false;
        tutorialTakePreviewed = false;
        CancelLiveTranscription(true);
        releaseGeneration++;
        aiGenerating = false;
        liveComments.Clear();
        aiCommentStatus = localAiEnabled ? "本地 AI 待机" : "本地 AI 已关闭";
        stage = Stage.Brief;
        freeSessionMode = false;
        taskUnread = true;
        contactsUnread = true;
        phoneOpen = false;
        storeOpen = false;
        briefIndex = (briefIndex + 1) % briefs.Length;
        lyrics = SuggestedLyrics();
        vocalClip = null;
        vocalIsFallback = false;
        vocalContentMode = 0;
        transcriptionUsesLyricGuide = true;
        isTranscribing = false;
        transcribedLyrics = "";
        transcriptionStatus = "尚未分析实际唱词";
        autoToneClip = null;
        vocalSource.Stop();
        mixProgress = 0f;
        isMixing = false;
        vocalTimingOffset = -.08f;
        SelectBeat(beatIndex, false);
        QueueCareerEvent();
        specialDissActive = false;
        status = completedTutorial
            ? "新手任务完成 · 更多联系人和委托已经开放"
            : careerEventPending
                ? "手机正在震动 · 这次不是创作委托，是活动邀约"
                : "新委托已送达。职业生涯暂时没有结束。";
    }

    private void ApplyStarterPattern()
    {
        Array.Clear(pattern, 0, pattern.Length);
        pattern[0, 0] = pattern[0, 8] = true;
        pattern[1, 4] = pattern[1, 12] = true;
        for (var step = 0; step < 16; step += 2) pattern[2, step] = true;
        pattern[3, 0] = pattern[3, 6] = pattern[3, 10] = true;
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
        beatIndex = ThemeBeatIndex();
        creativeMoodIndex = 0;
        ApplyStylePattern(beatIndex);
        RebuildBeat();
        status = $"主题“{briefTitles[briefIndex]}”已匹配 {beatNames[beatIndex]}";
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
        Array.Clear(pattern, 0, pattern.Length);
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
        if (bassTrackUnlocked)
            ApplyBassDemoPattern();
    }

    private void ApplyProducerPattern()
    {
        Array.Clear(pattern, 0, pattern.Length);
        pattern[0, 0] = pattern[0, 3] = pattern[0, 8] = pattern[0, 11] = true;
        pattern[1, 4] = pattern[1, 12] = true;
        for (var step = 0; step < 16; step++)
            pattern[2, step] = step % 2 == 0 || step == 7 || step == 15;
        pattern[3, 0] = pattern[3, 5] = pattern[3, 8] = pattern[3, 14] = true;
        if (bassTrackUnlocked)
            ApplyBassDemoPattern();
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
                continue;
            }
            if (melodyPitches[step] < 0)
                melodyPitches[step] = (step / 2) % safeMelodyDegrees.Length;
            if (melodyLengths[step] <= 0)
                melodyLengths[step] = 2;
        }
    }

    private void CreateFallbackVocal()
    {
        CancelLiveTranscription(true);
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
                    var pianoDecay = Mathf.Exp(-melodyAgeSteps * .34f);
                    lead = ReadWavetable(electricPianoWave, note, t) * .72f +
                           ReadWavetable(electricPianoWave, note * 2f, t) * .18f;
                    melodyEnvelope *= pianoDecay;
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
                    var guitarDecay = Mathf.Exp(-melodyAgeSteps * .62f);
                    lead = ReadWavetable(acousticGuitarWave, note, t) * .76f +
                           ReadWavetable(acousticGuitarWave, note * 2f, t) * .14f;
                    melodyEnvelope *= guitarDecay;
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
                value += (lead + chord + echo) * melodyEnvelope * melodyGain;

                // A melody row should not secretly add another bass instrument.
                var bassFrequency = note / (style == 4 ? 2f : 4f);
                value += Mathf.Sin(2f * Mathf.PI * bassFrequency * t) *
                         melodyEnvelope * (style == 1 ? .012f : .018f);
            }
            value = trackStart + (value - trackStart) * trackVolumes[3];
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
        if (whiteTexture != null) return;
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
            fontSize = 24,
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
        liveTranscriptStyle = new GUIStyle(bodyStyle)
        {
            fontSize = 20,
            richText = true,
            normal = { textColor = new Color(.68f, .66f, .74f) },
            alignment = TextAnchor.UpperLeft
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
