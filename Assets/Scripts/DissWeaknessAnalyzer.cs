using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

public enum WeaknessMigrationLevel
{
    LegacyOnly,
    Partial,
    FullSemantic
}

public sealed class DissImplicitTargetPattern
{
    public string id;
    public string[][] requiredConceptGroups = Array.Empty<string[]>();
    public string[][] optionalConceptGroups = Array.Empty<string[]>();
    public float targetScore;
    public bool canCreateStrongEvidence;
}

[Serializable]
public sealed class DissWeakness
{
    public string id;
    public string nameCN;
    public string nameEN;
    public string shortNameCN;
    public string shortNameEN;
    public string dirtCN;
    public string dirtEN;
    public string semanticMeaningCN;
    public string semanticMeaningEN;
    public string[] coreKeywordsCN = Array.Empty<string>();
    public string[] coreKeywordsEN = Array.Empty<string>();
    public string[] attackKeywordsCN = Array.Empty<string>();
    public string[] attackKeywordsEN = Array.Empty<string>();
    public string[] relatedKeywordsCN = Array.Empty<string>();
    public string[] relatedKeywordsEN = Array.Empty<string>();
    public string[] exampleHitsCN = Array.Empty<string>();
    public string[] exampleHitsEN = Array.Empty<string>();
    public string[] exampleMissesCN = Array.Empty<string>();
    public string[] exampleMissesEN = Array.Empty<string>();
    // New semantic profile fields. The catalog adapter fills these from the
    // legacy arrays, so old opponents keep working while new weaknesses can be
    // maintained as concepts and examples instead of analyzer conditionals.
    public string[] targetConcepts = Array.Empty<string>();
    public string[] weaknessConcepts = Array.Empty<string>();
    public string[] relatedConcepts = Array.Empty<string>();
    public string[] positiveExamples = Array.Empty<string>();
    public string[] negativeExamples = Array.Empty<string>();
    public string[] targetConceptIds = Array.Empty<string>();
    public string[] weaknessConceptIds = Array.Empty<string>();
    public string[] relatedConceptIds = Array.Empty<string>();
    public string[] contradictionConceptIds = Array.Empty<string>();
    public string[] explicitTargets = Array.Empty<string>();
    [NonSerialized] public DissImplicitTargetPattern[] implicitTargetPatterns =
        Array.Empty<DissImplicitTargetPattern>();
    public string[] competingTargets = Array.Empty<string>();
    public WeaknessMigrationLevel migrationLevel =
        WeaknessMigrationLevel.LegacyOnly;
    public float hitThreshold = .68f;
    public float possibleHitThreshold = .48f;
}

[Serializable]
public sealed class DissOpponentWeaknessProfile
{
    public string id;
    public string name;
    public DissWeakness[] weaknesses = Array.Empty<DissWeakness>();
}

[Serializable]
public sealed class DissWeaknessCandidate
{
    public string weaknessId;
    public float keywordScore;
    public float semanticScore;
}

[Serializable]
public sealed class DissLineAnalysis
{
    public string line;
    public bool sentenceValid;
    public string matchedWeaknessId;
    public float keywordScore;
    public float semanticScore;
    public bool hit;
    public bool creativeBonus;
    public float confidence;
    public string reason;
    public List<DissWeaknessCandidate> candidates =
        new List<DissWeaknessCandidate>();
}

[Serializable]
public sealed class DissVerseAnalysis
{
    public string sourceText;
    public string opponentId;
    public int opponentIndex;
    public List<DissLineAnalysis> lines = new List<DissLineAnalysis>();
    public List<WeaknessMatchResult> weaknessMatches =
        new List<WeaknessMatchResult>();
    public List<string> hitWeaknessIds = new List<string>();

    public int HitCount => hitWeaknessIds.Count;

    public bool HasCompleteSentence
    {
        get
        {
            for (var index = 0; index < lines.Count; index++)
                if (lines[index].sentenceValid) return true;
            return false;
        }
    }

    public bool WeaknessHit(string weaknessId)
    {
        return !string.IsNullOrEmpty(weaknessId) &&
               hitWeaknessIds.Contains(weaknessId);
    }

    public void RebuildHits()
    {
        hitWeaknessIds.Clear();
        for (var index = 0; index < weaknessMatches.Count; index++)
        {
            var match = weaknessMatches[index];
            if (match == null || !match.IsHit ||
                string.IsNullOrEmpty(match.weaknessId) ||
                hitWeaknessIds.Contains(match.weaknessId))
                continue;
            hitWeaknessIds.Add(match.weaknessId);
        }
        for (var index = 0; index < lines.Count; index++)
        {
            var line = lines[index];
            if (!line.hit || string.IsNullOrEmpty(line.matchedWeaknessId) ||
                hitWeaknessIds.Contains(line.matchedWeaknessId))
                continue;
            hitWeaknessIds.Add(line.matchedWeaknessId);
        }
    }
}

public static class DissWeaknessCatalog
{
    private static readonly DissOpponentWeaknessProfile[] Profiles =
    {
        new DissOpponentWeaknessProfile
        {
            id = "RUSTY_KID",
            name = "RUSTY KID",
            weaknesses = new[]
            {
                W(
                    "rusty_fake_chain", "假链子", "FAKE CHAIN", "假链", "CHAIN",
                    "RUSTY KID 天天炫耀自己那条“限量金链”。有人在批发网站找到了几乎一模一样的同款。",
                    "RUSTY KID keeps flexing his ‘limited edition’ gold chain. Someone found what looks like the exact same one on a wholesale site.",
                    "攻击他炫耀的昂贵首饰其实是假货、廉价货、批发货或塑料制品；证明财富的东西本身就是假的。",
                    "Mocks him for flexing expensive jewelry that is actually fake, cheap, wholesale, counterfeit, or plastic.",
                    A("链子", "金链", "项链", "首饰", "黄金", "钻石"),
                    A("chain", "gold chain", "jewelry", "ice", "gold", "diamonds", "bling"),
                    A("假的", "假货", "便宜", "塑料", "塑料味", "批发", "山寨", "冒牌", "义乌", "廉价"),
                    A("fake", "cheap", "plastic", "wholesale", "counterfeit", "knockoff", "bootleg", "bargain bin"),
                    A("限量", "有钱", "炫富", "价格", "淘宝", "拼多多", "脖子"),
                    A("limited", "rich", "flex", "price", "store", "website", "neck"),
                    A("Chain 挂满胸口，可惜没一条是真货", "你那金链就是批发市场的假货", "戴那么多链子也遮不住全是假货", "你那钻石亮得跟塑料一样", "别炫了，你那条链子九块九包邮", "一身珠宝看着贵，结果全是高仿", "脖子都快压断了，没一件值钱", "脖子上的黄金怎么一股塑料味", "别拿那条山寨链子装有钱", "你全身最假的不是歌词，是脖子上的金子"),
                    A("That chain on your neck is fake", "Plastic on your neck and you call it gold", "You flex that wholesale chain like you're rich", "Your ice came straight from a bargain bin", "Your chain ain't even real", "All that ice and none of it genuine"),
                    A("你的链子很好看", "你的链子挺帅", "你的链子是真的", "这条金链不错", "我也想买一条链子", "你戴着链子上台", "他的项链看起来很贵", "你的链子不是假的", "谁说你的链子是假的", "他们说你链子是假的，我看倒是真的"),
                    A("You got a gold chain", "Your chain is actually real", "Your chain is not fake", "I want a chain like yours")),
                W(
                    "rusty_fake_street", "假街头", "FAKE STREET", "假街头", "STREET",
                    "RUSTY KID 天天说自己是街区传奇，但真正住在那里的人没几个听说过他。",
                    "RUSTY KID never shuts up about being a legend from the block, but barely anyone from that block knows him.",
                    "攻击他所谓的街头背景是装出来的；他没有真正的街头经历或街区认可。",
                    "Attacks his supposedly authentic street background as fake and unsupported by real history or recognition.",
                    A("街头", "街区", "传奇", "兄弟", "混", "北区", "南区"),
                    A("street", "streets", "block", "hood", "neighborhood", "legend", "northside", "southside"),
                    A("假的", "装", "冒充", "没人认识", "不认识你", "没混过", "演", "编的", "路过"),
                    A("fake", "pretend", "poser", "acting", "nobody knows you", "never been", "made up", "just visited", "don't claim you"),
                    A("出生", "长大", "搬家", "老家", "社区", "邻居", "履历"),
                    A("born", "grew up", "moved", "home", "neighbors", "community", "history"),
                    A("天天喊街头，街头根本不认识你", "你说自己是传奇，问遍街区没人听过你", "嘴里全是街头，履历全是编的", "你不是来自街头，你只是路过"),
                    A("You claim the block, but the block don't claim you", "You talk about the streets like you ever lived that life", "Street legend? Nobody on your street knows your name", "You ain't from the hood, you just visited"),
                    A("北区有很多街头传奇"), A("The block has many legends")),
                W(
                    "rusty_sellout", "恰饭王", "SELL OUT", "恰饭王", "SELL OUT",
                    "RUSTY KID 公开说自己永远不会为了钱接广告，没过几天就在直播里开始带货。",
                    "RUSTY KID said he'd never take sponsorship money, then started selling products on stream days later.",
                    "攻击他嘴上说不为钱妥协，实际上为了钱什么广告都接；弱点是虚伪和双标。",
                    "Mocks his hypocrisy: he rejects sponsorships in public, then sells out as soon as money arrives.",
                    A("广告", "带货", "直播", "赞助", "恰饭", "代言"),
                    A("ad", "ads", "advert", "advertising", "sponsor", "sponsorship", "stream", "promotion"),
                    A("卖", "钱", "真香", "打脸", "双标", "恰烂钱", "什么都接", "多少钱"),
                    A("sellout", "sell out", "money", "paid", "hypocrite", "sold out", "anything for money", "check clears"),
                    A("原则", "承诺", "嘴上", "转头", "产品", "收钱"),
                    A("principles", "promise", "claims", "products", "payment", "check"),
                    A("嘴上说不恰饭，转头直播卖货", "你的原则多少钱一条", "说自己不接广告，钱一到你比谁都快"),
                    A("Never sell out? You sold out last week", "Your principles disappear when the sponsor pays", "You hate ads until the check clears"),
                    A("这次广告拍得不错"), A("The sponsorship looks good"))
            }
        },
        new DissOpponentWeaknessProfile
        {
            id = "VANTA_VEE",
            name = "VANTA VEE",
            weaknesses = new[]
            {
                W(
                    "vanta_fake_freestyle", "假即兴", "FAKE FREESTYLE", "假即兴", "SCRIPT",
                    "VANTA VEE 最喜欢吹自己不用写稿就能 Freestyle，但表演时一直在偷偷看提词器。",
                    "VANTA VEE brags that she freestyles without writing, but keeps reading from a teleprompter.",
                    "攻击她所谓的 Freestyle 不是即兴，而是提前写好、背好或照着稿子念。",
                    "Mocks her supposedly spontaneous freestyle as scripted, pre-written, memorized, or read from a screen.",
                    A("即兴", "Freestyle", "提词器", "稿子", "歌词"),
                    A("freestyle", "teleprompter", "script", "lyrics", "notes", "screen"),
                    A("照念", "提前写", "背稿", "作弊", "偷看", "准备好", "背熟"),
                    A("read", "reading", "scripted", "pre-written", "prewritten", "memorized", "cheat", "prepared"),
                    A("屏幕", "提示", "不用写稿", "临场"),
                    A("screen", "cue", "spontaneous", "off the top"),
                    A("你那即兴怎么还有提词器", "Freestyle？你只是把稿子背熟了", "别人即兴靠脑子，你即兴靠屏幕"),
                    A("Your freestyle comes with a script", "Calling it freestyle while reading off a screen", "You don't freestyle, you just memorize bars"),
                    A("今晚来一段即兴"), A("Drop a freestyle tonight")),
                W(
                    "vanta_stolen_flow", "偷 Flow", "STOLEN FLOW", "偷 FLOW", "STOLEN FLOW",
                    "VANTA VEE 总说自己的 Flow 没人能复制，但很多招牌 Flow 和地下 Demo 非常像。",
                    "VANTA VEE says nobody can copy her flow, but her signature flows sound like underground demos.",
                    "攻击她缺乏原创性，所谓个人风格其实是在模仿、抄袭或照搬其他 Rapper。",
                    "Attacks her lack of originality by accusing her of copying, biting, stealing, or imitating other rappers.",
                    A("Flow", "风格", "旋律", "唱法", "歌词", "原创", "艺名"),
                    A("flow", "style", "bars", "sound", "original", "delivery", "stage name"),
                    A("偷", "抄", "抄袭", "模仿", "照搬", "复制", "借来的", "唯一原创"),
                    A("steal", "stole", "stolen", "copy", "copied", "bite", "biting", "imitate", "borrowed", "only original"),
                    A("别人", "地下 Demo", "换名字", "招牌"),
                    A("somebody else", "demo", "renamed", "signature"),
                    A("你的 Flow 都是从别人嘴里偷来的", "换个名字就敢把别人的风格说成原创", "你唯一原创的部分就是你的艺名"),
                    A("You stole that flow and called it your style", "Every flow you got sounds borrowed", "You bite everybody and still call yourself original"),
                    A("这个 Flow 很好听"), A("That flow sounds good")),
                W(
                    "vanta_bought_fame", "买来的流量", "BOUGHT FAME", "买流量", "BOUGHT FAME",
                    "VANTA VEE 公开嘲笑别人靠热榜和推广，但自己的热门歌曲背后也买了大量推广。",
                    "VANTA VEE mocks artists for paying for charts, while her own biggest tracks have paid promotion behind them.",
                    "攻击她的热度、人气、播放量或榜单成绩不真实，而是花钱买来、刷出或注水的。",
                    "Mocks her fame, views, streams, chart position, or popularity as paid, boosted, botted, or artificial.",
                    A("热榜", "播放", "播放量", "流量", "粉丝", "热度", "榜单", "推广"),
                    A("chart", "charts", "views", "streams", "followers", "fans", "fame", "numbers", "promotion"),
                    A("买", "刷", "假的", "花钱", "注水", "机器人", "不会说话", "预算"),
                    A("bought", "paid", "fake", "boost", "boosted", "bots", "botted", "budget", "can't talk"),
                    A("热门", "成绩", "爬榜", "电梯", "一半"),
                    A("popular", "position", "climb", "elevator", "half"),
                    A("你的播放量比你的歌贵", "榜单不是爬上去的，是你买上去的", "粉丝不少，可惜一半不会说话"),
                    A("You didn't climb the charts, you paid for the elevator", "Your views got a bigger budget than your music", "Half your fans are bots"),
                    A("你的播放量很高"), A("You have many streams"))
            }
        },
        new DissOpponentWeaknessProfile
        {
            id = "STATIC_GHOST",
            name = "STATIC GHOST",
            weaknesses = new[]
            {
                W(
                    "static_afraid_face", "不敢露脸", "AFRAID TO SHOW HIS FACE", "不敢露脸", "HIDING FACE",
                    "STATIC GHOST 从不摘红色面罩。他说这是个人标志，别人说他只是没胆子露脸。",
                    "STATIC GHOST never removes his red mask. He calls it a signature; others call it fear.",
                    "攻击他躲在面罩后面并非神秘，而是胆小、不敢以真实面目面对别人。",
                    "Mocks him for hiding behind a mask out of fear or cowardice rather than mystery or confidence.",
                    A("面具", "面罩", "脸", "露脸", "红面罩"),
                    A("mask", "face", "visor", "show your face"),
                    A("躲", "藏", "不敢", "害怕", "胆小", "怂", "摘了", "还剩什么"),
                    A("hide", "hiding", "scared", "afraid", "coward", "cowardly", "take off", "what you got left"),
                    A("神秘", "真实面目", "勇气", "自信"),
                    A("mysterious", "identity", "courage", "confidence"),
                    A("你不是神秘，你只是不敢露脸", "摘了面罩你还剩下什么", "天天躲在面具后面还装狠"),
                    A("You ain't mysterious, you're scared to show your face", "Take off the mask, what you got left", "You hide behind that mask and call it confidence"),
                    A("这个红面罩很好看"), A("That mask looks good")),
                W(
                    "static_fake_tough", "假狠人", "FAKE TOUGH GUY", "假狠人", "FAKE TOUGH",
                    "STATIC GHOST 在视频和直播里总把自己包装得很危险，但真正见过他的人说他现实里安静得要命。",
                    "STATIC GHOST acts dangerous in videos and streams, but people who met him say he's quiet in person.",
                    "攻击他只敢在镜头前或网上装狠，现实中没有视频里那么危险、强硬或有胆量。",
                    "Mocks him for acting tough online or on camera while being quiet, timid, harmless, or scared in real life.",
                    A("网上", "现实", "镜头", "视频", "直播", "狠", "危险"),
                    A("online", "real life", "camera", "video", "stream", "tough", "dangerous"),
                    A("装", "假", "安静", "不敢", "胆小", "怂", "演", "哑巴", "不说话"),
                    A("fake", "acting", "quiet", "silent", "scared", "soft", "pretend", "harmless"),
                    A("关了", "滤镜", "见人", "现实里"),
                    A("turned off", "filter", "in person", "in the room"),
                    A("镜头前是恶鬼，关了直播变哑巴", "网上天天装狠，现实见人不敢说话", "你的胆子跟滤镜一起关了"),
                    A("Tough on camera, quiet in the room", "Gangster online, silent in person", "You turn the camera off and the tough guy disappears"),
                    A("你的视频看起来很危险"), A("You look tough on camera")),
                W(
                    "static_fake_mystery", "假神秘", "FAKE MYSTERY", "假神秘", "FAKE MYSTERY",
                    "STATIC GHOST 天天说没人知道自己在哪，但他直播忘关定位已经不是第一次。",
                    "STATIC GHOST says nobody knows where he is, but he has leaked his location on stream more than once.",
                    "攻击他无法追踪、没人知道在哪的神秘人设是假的；实际上很容易找到、追踪或识别。",
                    "Mocks his untraceable mystery persona by showing that he is actually easy to locate, track, identify, or find.",
                    A("神秘", "Ghost", "鬼", "定位", "地址", "地图", "位置", "追踪"),
                    A("ghost", "mystery", "location", "address", "map", "gps", "track", "trace"),
                    A("找到", "找得到", "暴露", "泄露", "查到", "看见", "知道在哪", "送到", "不同意",
                        "装神秘", "故作神秘", "假神秘", "不可告人", "藏着秘密", "神秘人设"),
                    A("find", "found", "leak", "leaked", "exposed", "trace", "track", "located", "deliver", "disagrees",
                        "fake mystery", "pretending to be mysterious", "trying to look mysterious", "hiding a secret"),
                    A("外卖", "外卖小哥", "导航", "快递", "直播", "忘关"),
                    A("delivery", "delivery guy", "google maps", "driver", "stream", "forgot"),
                    A("你叫 Ghost，地图上倒是看得挺清楚", "天天说没人找得到你，外卖小哥第一个不同意", "你不是无法追踪，你只是忘了看自己的定位", "外卖都能送到你家",
                        "天天装神秘，是不是什么不可告人的秘密"),
                    A("Call yourself Ghost, but you're right there on the map", "Nobody can find you? Your delivery guy can", "Untraceable? Your GPS says otherwise", "Even your delivery guy can find you"),
                    A("Ghost 的位置很神秘"), A("Your location is a mystery"))
            }
        }
    };

    static DissWeaknessCatalog()
    {
        DissWeaknessSemanticCatalog.ApplyTo(Profiles);
    }

    public static int ProfileCount => Profiles.Length;

    public static DissOpponentWeaknessProfile GetProfile(int opponentIndex)
    {
        return Profiles[Mathf.Clamp(opponentIndex, 0, Profiles.Length - 1)];
    }

    public static DissOpponentWeaknessProfile GetProfile(string id)
    {
        for (var index = 0; index < Profiles.Length; index++)
            if (string.Equals(Profiles[index].id, id,
                    StringComparison.OrdinalIgnoreCase))
                return Profiles[index];
        return null;
    }

    private static string[] A(params string[] values) => values;

    private static DissWeakness W(string id, string nameCN, string nameEN,
        string shortNameCN, string shortNameEN, string dirtCN, string dirtEN,
        string meaningCN, string meaningEN, string[] coreCN, string[] coreEN,
        string[] attackCN, string[] attackEN, string[] relatedCN,
        string[] relatedEN, string[] hitsCN, string[] hitsEN,
        string[] missesCN, string[] missesEN)
    {
        return new DissWeakness
        {
            id = id, nameCN = nameCN, nameEN = nameEN,
            shortNameCN = shortNameCN, shortNameEN = shortNameEN,
            dirtCN = dirtCN, dirtEN = dirtEN,
            semanticMeaningCN = meaningCN, semanticMeaningEN = meaningEN,
            coreKeywordsCN = coreCN, coreKeywordsEN = coreEN,
            attackKeywordsCN = attackCN, attackKeywordsEN = attackEN,
            relatedKeywordsCN = relatedCN, relatedKeywordsEN = relatedEN,
            exampleHitsCN = hitsCN, exampleHitsEN = hitsEN,
            exampleMissesCN = missesCN, exampleMissesEN = missesEN,
            targetConcepts = Merge(coreCN, coreEN),
            weaknessConcepts = Merge(attackCN, attackEN),
            relatedConcepts = Merge(relatedCN, relatedEN),
            positiveExamples = Merge(hitsCN, hitsEN),
            negativeExamples = Merge(missesCN, missesEN)
        };
    }

    private static string[] Merge(string[] first, string[] second)
    {
        var result = new string[first.Length + second.Length];
        Array.Copy(first, 0, result, 0, first.Length);
        Array.Copy(second, 0, result, first.Length, second.Length);
        return result;
    }
}

public static class DissWeaknessAnalyzer
{
    private static readonly string[] CjkSentenceCues =
    {
        "你", "我", "他", "她", "它", "这", "那", "是", "不", "没",
        "有", "敢", "让", "把", "被", "像", "只", "都", "就", "还",
        "会", "能", "要", "给", "叫", "说", "才", "连", "怎么",
        "什么", "谁", "哪", "的", "了", "着", "得", "过", "装",
        "改", "唱", "拍", "写", "看", "听", "换", "藏", "躲",
        "接", "收", "买", "刷", "卖", "押", "拿", "发", "露"
    };

    private static readonly HashSet<string> EnglishSentenceCues =
        new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "am", "is", "are", "was", "were", "be", "been", "being",
            "ain't", "isn't", "aren't", "don't", "doesn't", "didn't",
            "won't", "can't", "couldn't", "shouldn't", "wouldn't",
            "do", "does", "did", "have", "has", "had", "got", "get",
            "gets", "call", "calls", "called", "claim", "claims",
            "claimed", "look", "looks", "hide", "hides", "hiding",
            "take", "takes", "took", "flex", "flexing", "come", "comes",
            "came", "pay", "pays", "paid", "buy", "buys", "bought",
            "sell", "sells", "sold", "steal", "steals", "stole", "read",
            "reads", "reading", "sound", "sounds", "copy", "copies",
            "copied", "bite", "bites", "biting", "turn", "turns",
            "turned", "know", "knows", "knew", "find", "finds", "found",
            "talk", "talks", "acting", "pretend", "pretends", "spend",
            "spent", "survive", "climb", "climbed", "show", "shows",
            "none", "genuine", "online", "offline"
        };

    private sealed class RawScore
    {
        public DissWeakness weakness;
        public int core;
        public int attack;
        public int related;
        public float keyword;
        public float semantic;
        public bool exampleHit;
        public bool exampleMiss;
        public bool hit;
        public bool creative;
    }

    public static string NormalizeForRepeatComparison(string bars)
    {
        if (string.IsNullOrWhiteSpace(bars)) return string.Empty;
        var normalized = bars.Normalize(NormalizationForm.FormKC);
        var compact = new StringBuilder(normalized.Length);
        for (var index = 0; index < normalized.Length; index++)
        {
            var character = normalized[index];
            if (char.IsLetterOrDigit(character))
                compact.Append(char.ToLowerInvariant(character));
        }
        return compact.ToString();
    }

    public static DissVerseAnalysis Analyze(string bars, int opponentIndex)
    {
        var profile = DissWeaknessCatalog.GetProfile(opponentIndex);
        var result = new DissVerseAnalysis
        {
            sourceText = bars ?? "",
            opponentId = profile.id,
            opponentIndex = opponentIndex
        };
        var lines = DissContextWindowBuilder.SplitLines(bars);
        for (var index = 0; index < lines.Count; index++)
            result.lines.Add(AnalyzeLine(lines[index], profile));
        if (!result.HasCompleteSentence)
        {
            result.RebuildHits();
            return result;
        }
        for (var weaknessIndex = 0;
             weaknessIndex < profile.weaknesses.Length; weaknessIndex++)
        {
            var weakness = profile.weaknesses[weaknessIndex];
            var match = DissWeaknessEvidenceAnalyzer.SelectBest(
                bars ?? string.Empty, weakness);
            result.weaknessMatches.Add(match);
            if (!match.IsHit || result.lines.Count == 0) continue;
            var lineIndex = Mathf.Clamp(match.bestWindowEndLine, 0,
                result.lines.Count - 1);
            var line = result.lines[lineIndex];
            if (line.hit && line.semanticScore > match.finalScore) continue;
            line.matchedWeaknessId = match.weaknessId;
            line.keywordScore = match.legacyRuleScore;
            line.semanticScore = match.finalScore;
            line.hit = true;
            line.creativeBonus = match.creativeBonus;
            line.confidence = match.finalScore;
            line.reason = weakness.semanticMeaningEN;
        }
        result.RebuildHits();
        return result;
    }

    public static DissLineAnalysis AnalyzeLine(string line,
        DissOpponentWeaknessProfile profile)
    {
        var result = new DissLineAnalysis
        {
            line = line ?? "",
            sentenceValid = IsCompleteSentenceLine(line)
        };
        if (profile == null || string.IsNullOrWhiteSpace(line))
            return result;
        if (!result.sentenceValid)
        {
            result.reason = "Keywords must be written as a complete attack sentence.";
            return result;
        }

        WeaknessMatchResult best = null;
        DissWeakness bestWeakness = null;
        for (var index = 0; index < profile.weaknesses.Length; index++)
        {
            var weakness = profile.weaknesses[index];
            var score = DissWeaknessEvidenceAnalyzer.EvaluateWindow(
                line, 0, 0, weakness);
            result.candidates.Add(new DissWeaknessCandidate
            {
                weaknessId = weakness.id,
                keywordScore = score.legacyRuleScore,
                semanticScore = score.finalScore
            });
            if (best == null || score.IsHit && !best.IsHit ||
                score.IsHit == best.IsHit && score.finalScore > best.finalScore)
            {
                best = score;
                bestWeakness = weakness;
            }
        }
        result.candidates.Sort((left, right) =>
            right.semanticScore.CompareTo(left.semanticScore));
        if (best == null) return result;

        result.matchedWeaknessId = best.weaknessId;
        result.keywordScore = best.legacyRuleScore;
        result.semanticScore = best.finalScore;
        result.hit = best.IsHit;
        result.creativeBonus = best.creativeBonus;
        result.confidence = best.IsHit
            ? Mathf.Clamp01(.55f + best.finalScore * .45f)
            : Mathf.Clamp01(.82f - best.finalScore * .35f);
        result.reason = best.IsHit
            ? bestWeakness.semanticMeaningEN
            : best.contradictionPenalty >= .70f ||
              DissExampleMatcher.Evaluate(line, bestWeakness)
                  .negativeSimilarity >= .75f
                ? "The line mentions the topic but does not attack the weakness."
                : "No anchored attack on this weakness was found.";
        return result;
    }

    public static void ApplySemanticJudgement(DissVerseAnalysis analysis,
        DissOpponentWeaknessProfile profile, int lineIndex,
        string weaknessId, float semanticScore, bool hit,
        bool creativeBonus, float confidence, string reason)
    {
        if (analysis == null || profile == null || lineIndex < 0 ||
            lineIndex >= analysis.lines.Count)
            return;

        var line = analysis.lines[lineIndex];
        if (!line.sentenceValid) return;
        var judgedConfidence = Mathf.Clamp01(confidence);
        var judgedScore = Mathf.Clamp01(semanticScore);

        // Once the semantic judge is confident that a line does not attack a
        // weakness, its meaning wins over coincidental keyword overlap.
        if (!hit)
        {
            if (judgedConfidence < .68f) return;
            var previousWeaknessId = line.matchedWeaknessId;
            var previousMatch = FindWeaknessMatch(analysis,
                previousWeaknessId);
            // A model miss is evidence, not a veto. Strong deterministic or
            // compositional semantic evidence remains a hit.
            if (previousMatch != null && previousMatch.StrongEvidence)
                return;
            line.matchedWeaknessId = string.Empty;
            line.semanticScore = judgedScore;
            line.hit = false;
            line.creativeBonus = false;
            line.confidence = judgedConfidence;
            line.reason = string.IsNullOrWhiteSpace(reason)
                ? "Semantic judge found no weakness attack in the line."
                : reason.Trim();
            if (previousMatch != null)
            {
                previousMatch.aiAvailable = true;
                previousMatch.aiReason = line.reason;
                DissWeaknessEvidenceFusion.Fuse(previousMatch,
                    new AiWeaknessJudgement
                    {
                        confidence = judgedConfidence,
                        reason = line.reason
                    });
                if (!previousMatch.IsHit)
                    previousMatch.state = WeaknessHitState.Miss;
            }
            return;
        }

        DissWeakness weakness = null;
        for (var index = 0; index < profile.weaknesses.Length; index++)
            if (string.Equals(profile.weaknesses[index].id, weaknessId,
                    StringComparison.OrdinalIgnoreCase))
            {
                weakness = profile.weaknesses[index];
                break;
            }

        // A categorical, confident semantic hit may use entirely different
        // wording. Do not require any core or attack keyword to be present.
        if (weakness == null ||
            judgedScore < .55f && judgedConfidence < .72f)
            return;

        line.matchedWeaknessId = weakness.id;
        line.semanticScore = judgedScore;
        line.hit = true;
        line.creativeBonus = creativeBonus || line.keywordScore < .58f;
        line.confidence = Mathf.Max(judgedConfidence, judgedScore);
        line.reason = string.IsNullOrWhiteSpace(reason)
            ? weakness.semanticMeaningEN : reason.Trim();
        for (var index = 0; index < line.candidates.Count; index++)
            if (string.Equals(line.candidates[index].weaknessId, weakness.id,
                    StringComparison.OrdinalIgnoreCase))
                line.candidates[index].semanticScore = judgedScore;
        ApplyAiJudgement(analysis, weakness.id,
            new AiWeaknessJudgement
            {
                targetMatched = true,
                weaknessMatched = true,
                opponentDirected = true,
                confidence = Mathf.Max(judgedConfidence, judgedScore),
                reason = line.reason
            });
    }

    public static void ApplyAiJudgement(DissVerseAnalysis analysis,
        string weaknessId, AiWeaknessJudgement judgement)
    {
        if (analysis == null || judgement == null ||
            string.IsNullOrWhiteSpace(weaknessId)) return;
        var match = FindWeaknessMatch(analysis, weaknessId);
        if (match == null) return;
        match.aiAvailable = true;
        match.aiReason = judgement.reason != null
            ? judgement.reason.Trim() : string.Empty;
        DissWeaknessEvidenceFusion.Fuse(match, judgement);

        for (var index = 0; index < analysis.lines.Count; index++)
        {
            var line = analysis.lines[index];
            if (!string.Equals(line.matchedWeaknessId, weaknessId,
                    StringComparison.OrdinalIgnoreCase)) continue;
            line.hit = match.IsHit;
            line.semanticScore = match.finalScore;
            line.confidence = Mathf.Max(line.confidence,
                Mathf.Clamp01(judgement.confidence));
            if (!string.IsNullOrWhiteSpace(judgement.reason))
                line.reason = judgement.reason.Trim();
        }
        analysis.RebuildHits();
    }

    private static WeaknessMatchResult FindWeaknessMatch(
        DissVerseAnalysis analysis, string weaknessId)
    {
        if (analysis == null || string.IsNullOrWhiteSpace(weaknessId))
            return null;
        for (var index = 0; index < analysis.weaknessMatches.Count; index++)
            if (string.Equals(analysis.weaknessMatches[index].weaknessId,
                    weaknessId, StringComparison.OrdinalIgnoreCase))
                return analysis.weaknessMatches[index];
        return null;
    }

    private static RawScore Score(string line, DissWeakness weakness)
    {
        var score = new RawScore { weakness = weakness };
        score.core = CountMatches(line, weakness.coreKeywordsCN) +
                     CountMatches(line, weakness.coreKeywordsEN);
        score.attack = CountMatches(line, weakness.attackKeywordsCN) +
                       CountMatches(line, weakness.attackKeywordsEN);
        score.related = CountMatches(line, weakness.relatedKeywordsCN) +
                        CountMatches(line, weakness.relatedKeywordsEN);
        score.exampleHit = MatchesExample(line, weakness.exampleHitsCN) ||
                           MatchesExample(line, weakness.exampleHitsEN);
        score.exampleMiss = MatchesExample(line, weakness.exampleMissesCN) ||
                            MatchesExample(line, weakness.exampleMissesEN);

        if (score.core > 0) score.keyword += .34f +
            Mathf.Min(.12f, (score.core - 1) * .04f);
        if (score.attack > 0) score.keyword += .32f +
            Mathf.Min(.12f, (score.attack - 1) * .04f);
        if (score.related > 0) score.keyword += .10f +
            Mathf.Min(.08f, (score.related - 1) * .025f);
        if (score.core > 0 && score.attack > 0) score.keyword += .18f;
        else if (score.related > 0 && score.attack > 0) score.keyword += .10f;
        score.keyword = Mathf.Clamp01(score.keyword);

        if (score.exampleMiss)
            score.semantic = .03f;
        else if (score.exampleHit)
            score.semantic = .97f;
        else if (score.core > 0 && score.attack > 0)
            score.semantic = Mathf.Clamp01(.84f +
                Mathf.Min(.12f, (score.core + score.attack - 2) * .03f));
        else if (score.related > 0 && score.attack > 0)
            score.semantic = Mathf.Clamp01(.68f +
                Mathf.Min(.18f, (score.related + score.attack - 2) * .04f));
        else if (score.core > 0)
            score.semantic = .20f + Mathf.Min(.10f, score.core * .03f);
        else if (score.attack > 0)
            score.semantic = .14f;
        else if (score.related > 0)
            score.semantic = .08f;

        // A weakness is a concept, not a noun. Core-only lines such as
        // "your chain looks good" never hit; an attack must be anchored to a
        // core/related concept, or match a curated semantic example.
        score.hit = !score.exampleMiss && (score.exampleHit ||
            score.core > 0 && score.attack > 0 ||
            score.related > 0 && score.attack > 0 && score.semantic >= .66f);
        score.creative = score.hit &&
                         (score.exampleHit && score.keyword < .82f ||
                          score.core == 0 ||
                          score.semantic - score.keyword >= .18f);
        return score;
    }

    private static float ScoreRank(RawScore score)
    {
        return score.semantic * .72f + score.keyword * .28f +
               (score.hit ? .30f : 0f);
    }

    private static int CountMatches(string line, string[] terms)
    {
        var count = 0;
        for (var index = 0; index < terms.Length; index++)
            if (ContainsTerm(line, terms[index])) count++;
        return count;
    }

    private static bool ContainsTerm(string source, string term)
    {
        if (string.IsNullOrWhiteSpace(source) || string.IsNullOrWhiteSpace(term))
            return false;
        var haystack = source.ToLowerInvariant();
        var needle = term.ToLowerInvariant();
        var start = 0;
        while (start < haystack.Length)
        {
            var found = haystack.IndexOf(needle, start,
                StringComparison.Ordinal);
            if (found < 0) return false;
            if (!IsAsciiWord(needle) || HasWordBoundaries(haystack, found,
                    needle.Length))
                return true;
            start = found + needle.Length;
        }
        return false;
    }

    private static bool IsAsciiWord(string value)
    {
        for (var index = 0; index < value.Length; index++)
            if (value[index] > 127) return false;
        return true;
    }

    private static bool HasWordBoundaries(string source, int start, int length)
    {
        // CJK characters may sit directly beside an English rap term, as in
        // "偷flow" or "flow是抄的". They delimit the English token rather than
        // extending it; only ASCII letters and digits can do that here.
        var before = start == 0 ||
                     !IsAsciiLetterOrDigit(source[start - 1]);
        var end = start + length;
        var after = end >= source.Length ||
                    !IsAsciiLetterOrDigit(source[end]);
        return before && after;
    }

    private static bool IsAsciiLetterOrDigit(char value)
    {
        return value <= 127 && char.IsLetterOrDigit(value);
    }

    private static bool MatchesExample(string line, string[] examples)
    {
        var compactLine = Compact(line);
        if (compactLine.Length < 4) return false;
        for (var index = 0; index < examples.Length; index++)
        {
            var example = Compact(examples[index]);
            if (example.Length < 4) continue;
            if (compactLine.Contains(example) || example.Contains(compactLine))
                return true;
        }
        return false;
    }

    private static string Compact(string text)
    {
        var builder = new StringBuilder();
        var lower = (text ?? "").ToLowerInvariant();
        for (var index = 0; index < lower.Length; index++)
            if (char.IsLetterOrDigit(lower[index])) builder.Append(lower[index]);
        return builder.ToString();
    }

    private static List<string> SplitLines(string bars)
    {
        var result = new List<string>();
        if (string.IsNullOrWhiteSpace(bars)) return result;
        var pieces = bars.Split(new[]
        {
            '\r', '\n', '。', '！', '!', ';', '；'
        }, StringSplitOptions.RemoveEmptyEntries);
        for (var index = 0; index < pieces.Length; index++)
        {
            var line = pieces[index].Trim();
            if (!string.IsNullOrWhiteSpace(line)) result.Add(line);
        }
        if (result.Count == 0) result.Add(bars.Trim());
        return result;
    }

    public static bool IsCompleteAttackSentence(string bars)
    {
        var lines = SplitLines(bars);
        for (var index = 0; index < lines.Count; index++)
            if (IsCompleteSentenceLine(lines[index])) return true;
        return false;
    }

    public static bool ContainsLexicalContent(string source)
    {
        if (string.IsNullOrWhiteSpace(source)) return false;
        var text = source.Normalize(NormalizationForm.FormKC);
        for (var index = 0; index < text.Length; index++)
            if (char.IsLetter(text[index])) return true;
        return false;
    }

    private static bool IsCompleteSentenceLine(string source)
    {
        if (string.IsNullOrWhiteSpace(source)) return false;
        var text = source.Trim().Normalize(NormalizationForm.FormKC);
        var lexicalCharacters = 0;
        var cjkCharacters = 0;
        var englishWords = new List<string>();
        var currentWord = new StringBuilder();

        for (var index = 0; index < text.Length; index++)
        {
            var character = text[index];
            // Numbers may be useful inside a real bar, but they are not words
            // and must not make an otherwise empty submission look complete.
            if (char.IsLetter(character)) lexicalCharacters++;
            if (IsCjkCharacter(character)) cjkCharacters++;

            if ((character <= 127 && char.IsLetter(character)) ||
                (character == '\'' && currentWord.Length > 0))
            {
                currentWord.Append(char.ToLowerInvariant(character));
            }
            else if (currentWord.Length > 0)
            {
                englishWords.Add(currentWord.ToString());
                currentWord.Length = 0;
            }
        }
        if (currentWord.Length > 0) englishWords.Add(currentWord.ToString());

        if (cjkCharacters > 0)
        {
            if (lexicalCharacters < 5) return false;
            if (LooksLikeKeywordList(text)) return false;
            for (var index = 0; index < CjkSentenceCues.Length; index++)
                if (text.IndexOf(CjkSentenceCues[index],
                        StringComparison.Ordinal) >= 0)
                    return true;
            return false;
        }

        if (englishWords.Count < 4) return false;
        for (var index = 0; index < englishWords.Count; index++)
        {
            var word = englishWords[index];
            if (EnglishSentenceCues.Contains(word) ||
                word.Length > 4 && (word.EndsWith("ed",
                    StringComparison.OrdinalIgnoreCase) ||
                    word.EndsWith("ing", StringComparison.OrdinalIgnoreCase)))
                return true;
        }
        if (englishWords.Count >= 5) return true;
        for (var index = 0; index < englishWords.Count; index++)
            if (englishWords[index] == "you" ||
                englishWords[index] == "your" ||
                englishWords[index] == "my")
                return true;
        return false;
    }

    private static bool LooksLikeKeywordList(string text)
    {
        var parts = text.Split(new[]
        {
            ' ', '\t', ',', '，', '、', '/', '|'
        }, StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length < 3) return false;

        // Three short chunks separated like tags are a keyword list unless
        // the player supplied an unmistakable grammatical connector.
        var structuralCues = new[]
        {
            "你", "我", "他", "她", "它", "是", "不是", "没有", "把",
            "被", "都", "就", "还", "会", "能", "让", "给", "的", "了",
            "先", "看"
        };
        for (var index = 0; index < structuralCues.Length; index++)
            if (text.IndexOf(structuralCues[index],
                    StringComparison.Ordinal) >= 0)
                return false;

        for (var index = 0; index < parts.Length; index++)
            if (parts[index].Length > 8) return false;
        return true;
    }

    private static bool IsCjkCharacter(char value)
    {
        return value >= '\u3400' && value <= '\u9fff' ||
               value >= '\u3040' && value <= '\u30ff' ||
               value >= '\uac00' && value <= '\ud7af';
    }
}
