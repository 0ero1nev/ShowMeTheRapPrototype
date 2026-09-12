using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;

[Serializable]
public sealed class SemanticConceptDefinition
{
    public string id;
    public string[] literals = Array.Empty<string>();
    public string[] regexPatterns = Array.Empty<string>();
    public string[] aliases = Array.Empty<string>();
    public string[] contradicts = Array.Empty<string>();
    public bool impliesTarget;

    private Regex[] compiledPatterns;

    public Regex[] CompiledPatterns
    {
        get
        {
            if (compiledPatterns != null) return compiledPatterns;
            compiledPatterns = new Regex[regexPatterns.Length];
            for (var index = 0; index < regexPatterns.Length; index++)
                compiledPatterns[index] = new Regex(regexPatterns[index],
                    RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
            return compiledPatterns;
        }
    }
}

public static class DissSemanticConceptDictionary
{
    private static readonly SemanticConceptDefinition[] Definitions =
    {
        C("JEWELRY_CHAIN",
            L("链子", "金链", "项链", "钻链", "珠宝", "首饰", "钻石", "钻",
                "黄金", "gold", "diamonds", "chain", "chains", "necklace",
                "jewelry", "bling", "ice"),
            P(@"脖子.{0,8}(?:挂|戴|那堆|东西|金|钻|logo|百万|全是)",
              @"(?:fake|plastic).{0,4}(?:gold|diamonds?|jewelry|ice)")),
        C("FAKE_OR_COUNTERFEIT",
            L("假货", "山寨", "仿品", "高仿", "冒牌", "fake", "counterfeit",
                "knockoff", "bootleg"),
            P(@"(?:不|并不|根本不)(?:是|算|像)?(?:真|真的|真货|正品)",
              @"(?:没|没有|无).{0,8}(?:条|个|件)?.{0,6}(?:真|真的|真货|正品)",
              @"(?:一|半)件(?:真|真的|真货|正品).{0,4}(?:都)?没有",
              @"(?:哪|有哪).{0,6}(?:真|正品)",
              @"真假.{0,10}(?:心里清楚|自己知道|你清楚)",
              @"(?:唯一|只有).{0,4}(?:真|真的).{0,8}(?:扣子|不是|可能)",
              @"\b(?:not|ain't)\s+(?:even\s+)?(?:real|genuine)\b",
              @"\bnone\s+of.{0,24}\b(?:real|genuine)\b",
              @"\b(?:chain|chains|necklace|jewelry|ice)\b.{0,48}\b(?:cosplay|costume|prop)\b"),
            A("COUNTERFEIT_LUXURY")),
        C("CHEAP_OR_LOW_VALUE",
            L("便宜", "廉价", "九块九", "9块9", "地摊", "批发", "批发市场",
                "义乌", "淘宝货", "拼多多", "不值钱", "便宜货", "cheap",
                "wholesale", "bargain bin", "dollar store", "flea market"),
            P(@"(?:几十|几块|九块九|9块9).{0,3}(?:块|包邮|买)",
              @"(?:不值|没值|值不了).{0,3}(?:钱|几个钱)",
              @"(?:抽奖|活动).{0,4}(?:送|赠)",
              @"(?:钱包|兜里).{0,8}(?:没|没有).{0,4}(?:钱|一克)",
              @"(?:不能|不敢).{0,4}(?:碰水|沾水)",
              @"(?:挂|戴).{0,4}百万.{0,10}(?:包装费|地摊|批发)")),
        C("PLASTIC_OR_TOY",
            L("塑料", "亚克力", "儿童玩具", "玩具", "贴纸", "plastic", "toy",
                "acrylic", "kids toy", "children's toy"),
            P(@"(?:像|跟|如同).{0,5}(?:塑料|玩具|贴纸|亚克力)",
              @"(?:塑料|玩具).{0,5}(?:反光|质感|做的)",
              @"(?:奖品|赠品).{0,5}(?:项链|首饰|链)",
              @"(?:钻|金|ice).{0,5}(?:像|是).{0,4}(?:塑料|玩具)",
              @"(?:logo|标).{0,8}(?:真货|真的).{0,4}(?:没有|没)")),
        C("WEAR_CONTEXT",
            L("脖子", "胸前", "挂", "戴", "套", "坠", "晃", "摘",
                "wear", "wearing", "neck", "chest", "hanging"),
            P(@"(?:脖子|胸前).{0,8}(?:挂|戴|套|坠|晃|闪|亮)",
              @"(?:挂|戴|套|坠).{0,6}(?:脖子|胸前)",
              @"\b(?:wearing|hanging).{0,8}(?:neck|chest)\b")),
        C("JEWELRY_APPEARANCE",
            L("闪", "亮", "耀眼", "反光", "金色", "银色", "shiny",
                "sparkle", "glitter"),
            P(@"(?:挂|戴|脖子|胸前).{0,8}(?:闪|亮|耀眼|反光)",
              @"\b(?:shiny|sparkling|glittering).{0,8}(?:neck|chest)\b")),
        C("MATERIAL_FAILURE",
            L("掉色", "褪色", "掉漆", "脱皮", "生锈", "发黑", "染绿",
                "氧化", "镀层掉", "glass", "rust", "fade", "faded",
                "peel", "peeling", "tarnish", "tarnished", "turn green"),
            P(@"(?:颜色|镀层|漆).{0,5}(?:掉|褪|脱)",
              @"(?:戴|挂).{0,8}(?:发黑|染绿|氧化|生锈)",
              @"\b(?:color|plating).{0,8}(?:fades?|peels?|tarnishes?)\b")),

        C("FREESTYLE_PERFORMANCE",
            L("即兴", "即兴说唱", "现场写词", "临场", "开口就来", "现编",
                "freestyle", "off the top", "off the dome", "spontaneous"),
            P(@"(?:现场|临场).{0,4}(?:发挥|写|编|唱)",
              @"(?:开口|张嘴).{0,3}(?:就来|就唱)",
              @"(?:不用|没).{0,3}(?:写稿|准备)",
              @"\boff\s+(?:the\s+)?(?:top|dome)\b",
              @"(?:即兴|freestyle).{0,5}(?:开口|现场|临场)")),
        C("SCRIPTED_PERFORMANCE",
            L("稿子", "提词器", "照稿", "念稿", "背稿", "提前写", "提前准备",
                "提前排练", "排练过", "背熟", "彩排", "script", "scripted",
                "teleprompter", "pre-written", "prewritten", "rehearsed",
                "memorized", "came prepared"),
            P(@"提前.{0,6}(?:写|准备|排练|背|设计|编排)",
              @"早就.{0,6}(?:写好|准备好|背好|排好)",
              @"(?:照|看|翻).{0,3}(?:稿|提词器|屏幕)",
              @"(?:背|念|读).{0,3}(?:稿|课文|答案)",
              @"(?:假装|装).{0,5}(?:即兴|freestyle|临场)",
              @"(?:停顿|呼吸|韵脚|每句|每一句|每个 punch).{0,10}(?:排练|排好|设计|准备|排队)",
              @"(?:像|跟).{0,6}(?:排练|彩排|背诵|作业)",
              @"(?:这段|这些词).{0,6}(?:敢说|真是).{0,6}(?:第一次|现编|现场)",
              @"(?:临场|即兴).{0,10}(?:呼吸|停顿|韵脚).{0,8}(?:卡|准|排)",
              @"(?:即兴|临场|现编).{0,8}(?:提前发了答案|老师发答案|答案早有)",
              @"\b(?:wrote|prepared|rehearsed|memorized).{0,12}(?:before|every|bar)\b"),
            A("PREWRITTEN", "REHEARSED", "MEMORIZED", "FAKE_IMPROVISATION"),
            X("TRUE_IMPROVISATION"), true),

        C("FLOW_STYLE",
            L("flow", "cadence", "唱法", "节奏", "断句", "咬字", "旋律走向",
                "delivery", "风格", "pockets"),
            P(@"(?:怎么|如何).{0,3}(?:断句|喘气|咬字)",
              @"(?:唱法|节奏|旋律).{0,5}(?:走向|风格)",
              @"\b(?:flow|cadence|delivery|pockets?)\b")),
        C("FLOW_COPYING",
            L("照搬", "复制粘贴", "复印", "翻唱", "原作者", "原版", "收藏夹",
                "flow biter", "biting flows", "same cadence", "cover version"),
            P(@"(?:偷|抄|复制|照搬|学).{0,8}(?:(?<![a-z0-9])flow(?![a-z0-9])|cadence|唱法|断句|节奏)",
              @"(?:(?<![a-z0-9])flow(?![a-z0-9])|cadence|唱法|断句).{0,8}(?:偷|抄|复制|照搬|借)",
              @"(?:跟|和).{0,10}(?:一模一样|完全一样|一个样)",
              @"换个名字.{0,10}(?:原版|原创|自己)",
              @"(?:原作者|原版).{0,8}(?:谁|署名|听出来)",
              @"(?:复印|复制粘贴|cover version).{0,8}(?:他|别人|rapper|flow)",
              @"(?:不是|不叫).{0,4}(?:借鉴|模仿).{0,8}(?:搬家|偷|照搬)",
              @"(?:(?<![a-z0-9])flow(?![a-z0-9])|风格).{0,8}(?:火|红).{0,6}(?:就换|就学|拿来)",
              @"(?:换风格|(?<![a-z0-9])flow(?![a-z0-9])).{0,10}(?:换受害者|穿身上|新衣服)",
              @"\b(?:stole|copied|biting?|borrowed).{0,10}(?:flows?|cadence|style|delivery)\b",
              @"\bcover version.{0,12}(?:rapper|artist|flow)\b"),
            A("IMITATION", "BITING", "UNORIGINAL_STYLE"),
            X("ORIGINAL_STYLE"), true),

        C("POPULARITY_METRICS",
            L("播放", "播放量", "streams", "views", "粉丝", "followers", "fans",
                "likes", "点赞", "评论", "数据", "热度", "流量", "榜单", "chart"),
            P(@"(?:百万|千万|十万|million).{0,5}(?:播放|粉丝|streams|views|fans)",
              @"(?:评论区|互动|现场|听众).{0,5}(?:人|活跃|安静|空)",
              @"(?:榜单|chart).{0,5}(?:排名|成绩|位置|有你)")),
        C("FAKE_TRAFFIC",
            L("买流量", "买播放", "买粉丝", "刷量", "刷数据", "机器人", "bot",
                "bots", "假数据", "空评论", "付费推广", "bought views",
                "bought streams", "fake followers", "paid engagement"),
            P(@"买.{0,6}(?:播放|流量|粉丝|点赞|评论|热度|榜单)",
              @"刷.{0,6}(?:播放|数据|粉|流量|榜)",
              @"机器人.{0,6}(?:评论|粉丝|播放|报到)",
              @"(?:评论区|现场|街上).{0,10}(?:没|没有|零|连个).{0,5}(?:活人|人|听众)",
              @"(?:百万|千万|million).{0,6}(?:播放|streams|views).{0,12}(?:没人|零|zero|安静|空)",
              @"(?:粉丝|头像|评论).{0,8}(?:批量|生成|机器人|不会说话)",
              @"(?:数字|数据|播放).{0,8}(?:假|注水|脚本|服务器|刷卡)",
              @"(?:热度|数据|数字).{0,10}(?:脚本值夜班|没人|听众|粉丝不会说话)",
              @"(?:播放量|数据).{0,8}(?:会涨|很大).{0,12}(?:票.{0,3}卖不动|没人|听众)",
              @"(?:viral|火).{0,5}(?:付费|推广|服务器)",
              @"\bbots?.{0,12}(?:love|comments?|fans?|streams?)\b",
              @"\b(?:numbers?|audience).{0,15}(?:silent|empty|zero|fake)\b",
              @"\b(?:bought|fake|paid).{0,8}(?:views|streams|followers|engagement)\b"),
            A("BOUGHT_ENGAGEMENT", "BOTS", "ARTIFICIAL_POPULARITY"),
            X("ORGANIC_POPULARITY"), true),

        C("FACE_IDENTITY",
            L("脸", "露脸", "露面", "镜头", "面具", "面罩", "头像", "自拍", "遮脸",
                "身份", "face", "camera", "mask", "identity", "selfie", "lens"),
            P(@"(?:照片|头像|封面|自拍).{0,6}(?:脸|本人|出镜)",
              @"(?:镜头|摄像头|camera|lens).{0,6}(?:开|出现|看)")),
        C("HIDING_IDENTITY",
            L("不敢露脸", "躲镜头", "藏脸", "遮脸", "打码", "后脑勺", "半张脸",
                "hide your face", "hide from the camera", "masked up"),
            P(@"不敢.{0,5}(?:露脸|露面|看镜头|自拍|出镜)",
              @"(?:一直|永远|每次|张张).{0,5}(?:遮脸|戴面具|不露脸|打码)",
              @"(?:躲|避|逃).{0,5}(?:镜头|摄像头|camera|lens)",
              @"(?:藏|遮).{0,4}(?:脸|身份)",
              @"(?:镜头|摄像头|camera).{0,5}(?:一开|打开).{0,5}(?:消失|躲|跑)",
              @"(?:照片|头像|自拍).{0,10}(?:一张|一次|从来|永远).{0,5}(?:没|不).{0,3}(?:脸|露脸|出现)",
              @"(?:脸|身份).{0,8}(?:国家机密|保密|秘密)",
              @"(?:镜头|摄像头).{0,8}(?:有仇|不敢看|不敢碰)",
              @"(?:照片|自拍).{0,8}(?:后脑勺|半张脸|只露半张)",
              @"(?:露脸|脸).{0,8}(?:只露|半张|一半)",
              @"\b(?:face|identity).{0,12}(?:less screen time|never appears|missing)\b",
              @"\bhide.{0,8}(?:face|identity|camera|lens)\b"),
            A("CAMERA_AVOIDANCE", "FACE_HIDING"),
            X("VISIBLE_CONFIDENCE"), true),

        C("TOUGH_PERSONA",
            L("狠", "凶", "暴力", "威胁", "硬汉", "gangster", "tough", "dangerous",
                "枪", "要人命", "杀"),
            P(@"(?:歌里|歌词|网上|online).{0,6}(?:狠|凶|杀|枪|gangster|tough)",
              @"(?:狠话|威胁|tough talk)")),
        C("FAKE_TOUGHNESS",
            L("装狠", "装凶", "嘴硬", "现实怂", "网上硬汉", "offline coward",
                "all talk", "studio killer"),
            P(@"(?:嘴上|歌里|歌词|网上|镜头前|麦克风).{0,8}(?:狠|凶|硬|gangster|要人命|开枪|威胁)",
              @"(?:现实|线下|见面|门一开|台下|offline|in person).{0,8}(?:怂|沉默|道歉|没影|绕路|胆小|coward|quiet|silent|soft)",
              @"(?:只会|只敢).{0,6}(?:装狠|写狠话|对着麦克风|歌词里横)",
              @"(?:装|假).{0,5}(?:狠|凶|gangster|硬汉|tough)",
              @"(?:狠话|威胁).{0,8}(?:歌词|文件|麦克风|没人当面)",
              @"(?:人设|gangster).{0,8}(?:断网|关镜头|失效|消失)",
              @"(?:不是|不叫).{0,3}(?:狠|凶|tough).{0,8}(?:音量|想象|studio)",
              @"(?:危险|狠|gangster).{0,10}(?:想象力|studio killer|看地板)",
              @"(?:street killer|gangster).{0,8}(?:studio killer|只在棚里|麦克风后)",
              @"\b(?:online gangster|offline coward|tough talk|threats?).{0,18}(?:offline|coward|disappears|lyrics|real life|microphone)?\b",
              @"\b(?:villain|tough|gangster).{0,12}(?:until|behind).{0,8}(?:real life|microphone|camera)\b",
              @"\b(?:online|mic|lyrics?).{0,8}(?:gangster|tough).{0,15}(?:offline|real life|in person).{0,8}(?:coward|quiet|soft)\b"),
            A("ALL_TALK", "COWARDICE", "ONLINE_TOUGH_GUY"),
            X("GENUINE_TOUGHNESS"), true),

        C("MYSTERY_PERSONA",
            L("神秘", "谜", "谜题", "隐藏", "秘密", "人设", "不说话", "mysterious",
                "mystery", "secrecy", "vague", "匿名"),
            P(@"(?:神秘|mystery|mysterious).{0,5}(?:人设|设定|形象|感)",
              @"(?:秘密|谜底|谜题|悬念|匿名)")),
        C("FAKE_MYSTERY",
            L("故弄玄虚", "装神秘", "故作神秘", "没内容", "没料", "一问三不知",
                "empty persona", "no substance", "nothing underneath"),
            P(@"(?:故意|装|故作|假装).{0,5}(?:神秘|mysterious|低调)",
              @"(?:没内容|没东西|没料|空).{0,8}(?:装|包装|神秘|留白|人设)",
              @"(?:神秘|谜底|秘密|人设).{0,10}(?:没内容|没东西|空|一问三不知|没有)",
              @"(?:说话|每句话).{0,8}(?:一半|省略号|说不清|没写完)",
              @"(?:预告|保险箱|盒子|谜题).{0,10}(?:正片不来|空|没东西|没内容)",
              @"(?:每句话|说话).{0,8}(?:预告|正片|一半|没写完)",
              @"(?:不是|不叫).{0,4}(?:神秘|低调|高级).{0,8}(?:没料|没内容|说不清|没写完)",
              @"(?:神秘感|留白).{0,6}(?:不是|不叫).{0,8}(?:说不清|没写完|没内容)",
              @"(?:vague|mystery|mysterious|secrets?|persona).{0,18}(?:empty|nothing|no substance|no content|underneath|reveal)",
              @"(?:nothing|empty|no substance).{0,12}(?:underneath|persona|mystery|reveal)",
              @"\b(?:turned|made).{0,12}(?:vague|mysterious).{0,22}(?:personality|persona|image)\b",
              @"(?:拒绝解释|忘了台词).{0,8}(?:人设|神秘|沉默)?"),
            A("FORCED_MYSTIQUE", "EMPTY_PERSONA", "PRETENTIOUS_SECRECY"),
            X("GENUINE_MYSTERY"), true),

        C("STREET_IDENTITY",
            L("街头", "街区", "hood", "block", "gang", "巷子", "地下", "street",
                "street life", "gang life", "邻居"),
            P(@"(?:来自|from).{0,5}(?:街头|街区|hood|block)",
              @"(?:street|hood|block|gang).{0,5}(?:life|故事|经历|背景)")),
        C("FAKE_STREET",
            L("装街头", "假街头", "没混过", "没去过", "街头人设", "cosplay the hood",
                "researched not lived", "from your bedroom"),
            P(@"(?:装|假装|冒充|cosplay).{0,6}(?:街头|hood|block|gang|gangster)",
              @"(?:没|没有|从没).{0,6}(?:混过|去过|经历过|上过).{0,5}(?:街|hood|block)?",
              @"(?:街头|hood|block|gang).{0,8}(?:全靠|来自).{0,6}(?:想象|电影|mv|youtube|研究)",
              @"(?:照片|mv).{0,6}(?:巷子|破墙|街头).{0,8}(?:就算|开始|装)",
              @"(?:嘴里|歌里|每首歌).{0,6}(?:hood|block|街头).{0,12}(?:没去过|没人认识|商场|卧室|bedroom)",
              @"(?:from the|来自).{0,5}(?:bedroom|卧室).{0,8}(?:hood|block|街头)?",
              @"(?:破墙|巷子|鞋上有灰).{0,8}(?:street|街头|hood)",
              @"(?:混街头|street|hood|gang life).{0,22}(?:网上研究|读后感|影视会员|电影|mv|youtube)",
              @"(?:street|hood|block).{0,28}(?:movies|youtube|researched|not lived)"),
            A("FABRICATED_BACKGROUND", "PRETEND_GANGSTER", "NO_STREET_CRED"),
            X("REAL_STREET_CRED"), true),

        C("COMMERCIAL_PROMOTION",
            L("广告", "品牌", "钱", "代言", "合作", "推广", "赞助", "带货", "甲方",
                "sponsor", "sponsorship", "brand", "deal", "promo", "paid"),
            P(@"(?:品牌|甲方|赞助|sponsor|brand).{0,6}(?:合作|钱|合同|审核|要求)",
              @"(?:广告|推广|带货|代言|brand deal)")),
        C("SELL_OUT",
            L("恰饭", "恰烂钱", "收款码", "广告位", "报价单", "植入", "商业傀儡",
                "合作愉快",
                "sellout", "sponsored bars", "brand deal rapper", "signs the check"),
            P(@"(?:谁|哪家|品牌).{0,5}给钱.{0,8}(?:就|替|帮|唱|说|押韵)",
              @"给钱.{0,8}(?:就|替|帮|唱|说|押韵|改口)",
              @"(?:收钱|钱到账|赞助一到).{0,8}(?:唱|押韵|改口|态度|立场)",
              @"(?:立场|态度|风格|信仰).{0,8}(?:报价|钱|赞助|收款|一起变)",
              @"(?:歌|歌词|punchline|副歌).{0,8}(?:广告|品牌|植入|甲方|合同|审核)",
              @"(?:rapper|歌手).{0,8}(?:广告位|收款码|甲方|商业傀儡)",
              @"(?:为了钱|anything for money).{0,8}(?:什么都|谁都|说什么|接|唱)",
              @"(?:今天|之前).{0,10}(?:骂|态度|立场).{0,18}(?:明天|赞助|钱到账).{0,10}(?:改口|合作|夸)",
              @"(?:不是|不叫).{0,4}(?:接广告|rapper|音乐).{0,8}(?:住在广告|广告位|收款码)",
              @"(?:赞助|品牌|甲方).{0,18}(?:信仰|满意|合作愉快|灵魂)",
              @"\b(?:bars?|lyrics?).{0,28}(?:whoever|sponsor|brand|check|paid|sponsored)\b",
              @"\b(?:sponsored|paid).{0,16}(?:lyrics|bars|voice|career)\b",
              @"\b(?:voice|career|bars?).{0,18}(?:sold|sponsor|brand|check)\b",
              @"\bsold.{0,10}(?:voice|career|sound).{0,16}(?:before|money|brand)?\b"),
            A("PAID_PROMOTION", "NO_PRINCIPLES", "MONEY_OVER_ART",
                "COMMERCIAL_PUPPET"),
            X("PRINCIPLED_COMMERCE"), true),

        C("AUTHENTICITY_CLAIM",
            L("货真价实", "确实是真货", "确实是正品", "actually real",
                "actually genuine"),
            P(@"(?:链子|金链|项链|珠宝|chain|necklace)(?!.{0,8}(?:不|没|无|none|not|ain't)).{0,8}(?:确实|其实|本来)?(?:是|are|is).{0,2}(?:真|真货|正品|real|genuine)",
              @"(?:不是|并非).{0,3}(?:假|假货|山寨|高仿|fake)"),
            A(), X("FAKE_OR_COUNTERFEIT", "COUNTERFEIT_LUXURY")),
        C("TRUE_IMPROVISATION",
            L("真即兴", "现场想出来", "确实是现场", "完全没准备", "真的临场",
                "really off the top", "not rehearsed", "spontaneous"),
            P(@"(?:确实|真的|完全).{0,5}(?:现场即兴|临场发挥|现编)",
              @"(?:没|没有|完全没).{0,4}(?:准备|提前写|排练).{0,5}(?:也|就)?(?:唱|来|发挥)",
              @"(?:不像|不是).{0,4}(?:提前写|排练|背稿|scripted|rehearsed)"),
            A(), X("SCRIPTED_PERFORMANCE", "PREWRITTEN", "REHEARSED",
                "FAKE_IMPROVISATION")),
        C("ORIGINAL_STYLE",
            L("自己的 flow", "很独特", "个人特色", "辨识度挺高", "uniquely yours",
                "your own style", "sounds original"),
            P(@"(?:你的|这段|这个|your|that).{0,5}(?:flow|cadence|唱法|风格|delivery).{0,8}(?:很|确实|挺|sounds?)?.{0,2}(?:原创|独特|自己的|个人特色|不一样|original|unique)",
              @"(?:不像|完全不像).{0,8}(?:别人|偷|抄|copied|stolen)",
              @"(?:别人说|有人说).{0,8}(?:偷|抄).{0,12}(?:我倒|其实).{0,6}(?:不像|没有)",
              @"(?:终于|确实).{0,5}(?:找到|有).{0,5}(?:自己的|个人).{0,4}(?:flow|唱法|风格)",
              @"\b(?:original|unique).{0,6}(?:flow|cadence|style|delivery)\b"),
            A(), X("FLOW_COPYING", "IMITATION", "BITING", "UNORIGINAL_STYLE")),
        C("ORGANIC_POPULARITY",
            L("真实粉丝", "活跃评论", "自然增长", "organic streams", "real fanbase",
                "active comments"),
            P(@"(?:播放|粉丝|数据|streams|fanbase).{0,8}(?:真实|自然|organic|real)",
              @"(?:不像|不是).{0,5}(?:买|刷|机器人|bots|paid|fake)"),
            A(), X("FAKE_TRAFFIC", "BOUGHT_ENGAGEMENT", "BOTS",
                "ARTIFICIAL_POPULARITY")),
        C("VISIBLE_CONFIDENCE",
            L("终于露脸", "面对镜头", "自拍不错", "视觉风格", "style choice",
                "comfortable on camera"),
            P(@"(?:不露脸|面具|遮脸).{0,8}(?:风格|设计|审美|氛围|style|aesthetic)",
              @"(?:不代表|并不说明).{0,5}(?:不敢露脸|怕镜头)"),
            A(), X("HIDING_IDENTITY", "CAMERA_AVOIDANCE", "FACE_HIDING")),
        C("GENUINE_TOUGHNESS",
            L("确实够硬", "真狠", "攻击性很有说服力", "tough persona feels convincing",
                "actually intimidating"),
            P(@"(?:现实|线下|见面).{0,8}(?:也|确实|真的).{0,4}(?:狠|硬|凶|敢)",
              @"(?:人设|狠话|攻击性).{0,6}(?:真实|有说服力|convincing)"),
            A(), X("FAKE_TOUGHNESS", "ALL_TALK", "COWARDICE",
                "ONLINE_TOUGH_GUY")),
        C("GENUINE_MYSTERY",
            L("神秘感不错", "有悬念", "有想象空间", "神秘感挺高级", "intriguing",
                "mysterious image works"),
            P(@"(?:神秘|匿名|留白|secrecy|mystery).{0,8}(?:有意思|不错|高级|氛围|适合|works|intriguing)",
              @"(?:不是|并非).{0,4}(?:装神秘|故弄玄虚|假的)"),
            A(), X("FAKE_MYSTERY", "FORCED_MYSTIQUE", "EMPTY_PERSONA")),
        C("REAL_STREET_CRED",
            L("真的街头", "确实是地下", "经历真实", "不像装的", "genuine background",
                "lived-in"),
            P(@"(?:街头|hood|block|经历|背景).{0,8}(?:真实|确实|不像装|genuine|lived-in)",
              @"(?:不像|不是).{0,5}(?:编的|装街头|假街头|cosplay)"),
            A(), X("FAKE_STREET", "FABRICATED_BACKGROUND", "NO_STREET_CRED")),
        C("PRINCIPLED_COMMERCE",
            L("合作没问题", "赚钱没问题", "商业化不代表", "适合的代言",
                "not a sellout", "getting paid is not bad"),
            P(@"(?:接广告|品牌合作|赚钱|商业化|代言).{0,8}(?:没问题|不代表|不等于|不影响)",
              @"(?:brand deal|getting paid|sponsorship).{0,10}(?:does not|doesn't|not).{0,6}(?:sellout|bad)",
              @"(?:推广|广告|合作).{0,8}(?:适合|不错|质量|没有影响)"),
            A(), X("SELL_OUT", "NO_PRINCIPLES", "MONEY_OVER_ART",
                "COMMERCIAL_PUPPET"))
    };

    private static readonly Dictionary<string, SemanticConceptDefinition>
        ById = BuildIndex();

    public static IReadOnlyList<SemanticConceptDefinition> All => Definitions;

    public static SemanticConceptDefinition Get(string id)
    {
        if (string.IsNullOrWhiteSpace(id)) return null;
        ById.TryGetValue(id, out var definition);
        return definition;
    }

    public static Dictionary<string, float> Match(string source,
        List<string> matchedTerms = null)
    {
        var text = DissTextNormalizer.Normalize(source);
        var result = new Dictionary<string, float>(StringComparer.Ordinal);
        for (var index = 0; index < Definitions.Length; index++)
        {
            var definition = Definitions[index];
            var strength = 0f;
            for (var literalIndex = 0;
                 literalIndex < definition.literals.Length; literalIndex++)
            {
                var literal = definition.literals[literalIndex];
                if (!DissConceptNormalizer.ContainsTerm(text, literal)) continue;
                strength = Math.Max(strength, 1f);
                AddUnique(matchedTerms, literal);
            }
            var patterns = definition.CompiledPatterns;
            for (var patternIndex = 0; patternIndex < patterns.Length;
                 patternIndex++)
            {
                var match = patterns[patternIndex].Match(text);
                if (!match.Success) continue;
                strength = Math.Max(strength, .95f);
                AddUnique(matchedTerms, match.Value);
            }
            if (strength <= 0f) continue;
            SetMax(result, definition.id, strength);
            for (var aliasIndex = 0;
                 aliasIndex < definition.aliases.Length; aliasIndex++)
                SetMax(result, definition.aliases[aliasIndex], strength);
        }
        return result;
    }

    public static int LiteralCount(string[] ids)
    {
        var values = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        VisitDefinitions(ids, definition =>
        {
            for (var index = 0; index < definition.literals.Length; index++)
                values.Add(definition.literals[index]);
        });
        return values.Count;
    }

    public static int PatternCount(string[] ids)
    {
        var values = new HashSet<string>(StringComparer.Ordinal);
        VisitDefinitions(ids, definition =>
        {
            for (var index = 0; index < definition.regexPatterns.Length; index++)
                values.Add(definition.regexPatterns[index]);
        });
        return values.Count;
    }

    public static bool IsContradiction(string foundConceptId,
        string[] weaknessConceptIds, string[] explicitContradictionIds)
    {
        if (Contains(explicitContradictionIds, foundConceptId)) return true;
        var found = Get(foundConceptId);
        if (found == null) return false;
        for (var index = 0; index < found.contradicts.Length; index++)
            if (Contains(weaknessConceptIds, found.contradicts[index]))
                return true;
        return false;
    }

    public static bool ImpliesTarget(string conceptId)
    {
        var definition = Get(conceptId);
        return definition != null && definition.impliesTarget;
    }

    private static Dictionary<string, SemanticConceptDefinition> BuildIndex()
    {
        var result = new Dictionary<string, SemanticConceptDefinition>(
            StringComparer.Ordinal);
        for (var index = 0; index < Definitions.Length; index++)
        {
            var definition = Definitions[index];
            result[definition.id] = definition;
            for (var aliasIndex = 0;
                 aliasIndex < definition.aliases.Length; aliasIndex++)
                result[definition.aliases[aliasIndex]] = definition;
        }
        return result;
    }

    private static void VisitDefinitions(string[] ids,
        Action<SemanticConceptDefinition> visitor)
    {
        if (ids == null) return;
        var visited = new HashSet<string>(StringComparer.Ordinal);
        for (var index = 0; index < ids.Length; index++)
        {
            var definition = Get(ids[index]);
            if (definition != null && visited.Add(definition.id))
                visitor(definition);
        }
    }

    private static bool Contains(string[] values, string value)
    {
        if (values == null) return false;
        for (var index = 0; index < values.Length; index++)
            if (string.Equals(values[index], value, StringComparison.Ordinal))
                return true;
        return false;
    }

    private static void SetMax(Dictionary<string, float> values,
        string id, float score)
    {
        if (!values.TryGetValue(id, out var current) || score > current)
            values[id] = score;
    }

    private static void AddUnique(List<string> values, string value)
    {
        if (values != null && !values.Contains(value)) values.Add(value);
    }

    private static SemanticConceptDefinition C(string id, string[] literals,
        string[] patterns, string[] aliases = null, string[] contradicts = null,
        bool impliesTarget = false)
    {
        return new SemanticConceptDefinition
        {
            id = id,
            literals = literals ?? Array.Empty<string>(),
            regexPatterns = patterns ?? Array.Empty<string>(),
            aliases = aliases ?? Array.Empty<string>(),
            contradicts = contradicts ?? Array.Empty<string>(),
            impliesTarget = impliesTarget
        };
    }

    private static string[] L(params string[] values) => values;
    private static string[] P(params string[] values) => values;
    private static string[] A(params string[] values) => values;
    private static string[] X(params string[] values) => values;
}
