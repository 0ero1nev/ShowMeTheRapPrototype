using System;

public static class DissWeaknessSemanticCatalog
{
    private sealed class Migration
    {
        public string id;
        public string[] targets;
        public string[] weaknesses;
        public string[] related;
        public string[] contradictions;
        public string[] positives;
        public string[] negatives;
        public string[] explicitTargets;
        public DissImplicitTargetPattern[] implicitTargetPatterns;
        public string[] competingTargets;
    }

    private static readonly Migration[] Migrations =
    {
        M("rusty_fake_chain",
            A("JEWELRY_CHAIN"),
            A("FAKE_OR_COUNTERFEIT", "CHEAP_OR_LOW_VALUE", "PLASTIC_OR_TOY",
                "MATERIAL_FAILURE"),
            A("JEWELRY_CHAIN"), A("AUTHENTICITY_CLAIM"),
            A(
                "Chain 挂满胸口，可惜没一条是真货",
                "你脖子上那堆金子怕不是批发市场拿的",
                "戴那么多链子也遮不住全是假货",
                "你那钻石亮得像塑料",
                "九块九的 chain 也敢出来 flex",
                "一身珠宝看着贵，结果全是高仿",
                "脖子都快压断了，没一件值钱",
                "你那项链的质感像儿童玩具",
                "别装富了，你这链子一眼地摊货",
                "你不是戴 ice，你是戴亚克力",
                "Your chain ain't even real",
                "That necklace came straight from the flea market"),
            A(
                "你的链子挺帅", "你那条链子是真的", "这条金链看起来很贵",
                "我也想买你这种项链", "你这个首饰搭配不错", "你的钻确实是真货",
                "Your chain is real", "I like your jewelry"),
            explicitTargets: A(
                "链", "链子", "项链", "金链", "钻石", "钻", "首饰", "珠宝",
                "chain", "chains", "necklace", "jewelry", "diamond", "diamonds", "ice",
                "bling"),
            implicitTargetPatterns: new[]
            {
                IP("wear_material_failure", .90f, true,
                    G(A("WEAR_CONTEXT"), A("MATERIAL_FAILURE"))),
                IP("wear_counterfeit", .90f, true,
                    G(A("WEAR_CONTEXT"), A("FAKE_OR_COUNTERFEIT"))),
                IP("wear_appearance_material_failure", .95f, true,
                    G(A("WEAR_CONTEXT"), A("JEWELRY_APPEARANCE"),
                        A("MATERIAL_FAILURE"))),
                IP("appearance_cheap_value", .82f, true,
                    G(A("JEWELRY_APPEARANCE"), A("CHEAP_OR_LOW_VALUE"))),
                IP("wear_cheap_value", .82f, true,
                    G(A("WEAR_CONTEXT"), A("CHEAP_OR_LOW_VALUE"))),
                IP("jewelry_slang_material_failure", .88f, true,
                    G(A("JEWELRY_CHAIN"), A("MATERIAL_FAILURE")))
            },
            competingTargets: A(
                "衣服", "鞋", "头发", "车", "灯", "手机", "屏幕", "墙", "家具",
                "shirt", "clothes", "shoe", "shoes", "hair", "car", "light",
                "phone", "screen", "wall", "furniture")),

        M("rusty_fake_street",
            A("STREET_IDENTITY"),
            A("FAKE_STREET", "FABRICATED_BACKGROUND", "PRETEND_GANGSTER",
                "NO_STREET_CRED"),
            A("STREET_IDENTITY"), A("REAL_STREET_CRED"),
            A(
                "嘴里天天 hood，你连那条街都没去过",
                "你说自己来自街头，导航都找不到那条街",
                "穿得像 gang，生活轨迹像学生会",
                "街头故事写得挺多，可惜全靠想象",
                "你不是 from the block，你是 from the bedroom",
                "照片里站巷子就算街头了？",
                "嘴里全是 block，现实全是商场",
                "你对街头最大的理解来自 MV",
                "每首歌都说 hood，可你连邻居都不认识",
                "你的人设比经历丰富多了",
                "You cosplay the hood for music videos",
                "Your street stories sound researched, not lived"),
            A(
                "你这首歌很街头", "你的 street 风格挺明显", "你确实是地下出来的",
                "你这段经历听着挺真实", "你对 hood 的描述很具体",
                "你的街头感不像装的", "Your street background sounds genuine",
                "Your hood references feel lived-in")),

        M("rusty_sellout",
            A("COMMERCIAL_PROMOTION"),
            A("SELL_OUT", "PAID_PROMOTION", "NO_PRINCIPLES", "MONEY_OVER_ART",
                "COMMERCIAL_PUPPET"),
            A("COMMERCIAL_PROMOTION"), A("PRINCIPLED_COMMERCE"),
            A(
                "谁给钱你就替谁押韵",
                "你的立场跟报价单一起变",
                "歌还没写，品牌名先填好了",
                "你不是 rapper，你是会押韵的广告位",
                "一首歌三条植入，副歌都快变二维码",
                "今天骂品牌，明天赞助一到立刻改口",
                "你最稳定的风格就是收款码",
                "别人写歌表达自己，你写歌表达甲方",
                "你每句歌词都像合同附件",
                "钱到账之前你有态度，到账之后你有 slogan",
                "You rap for whoever signs the check",
                "Your whole career is one long brand deal"),
            A(
                "你接了个品牌合作", "赚钱没什么问题", "这次广告歌做得不错",
                "商业化不代表音乐差", "你这个代言挺适合你", "合作本身没什么问题",
                "A brand deal does not make you a sellout",
                "That sponsorship actually fits your image")),

        M("vanta_fake_freestyle",
            A("FREESTYLE_PERFORMANCE"),
            A("SCRIPTED_PERFORMANCE", "PREWRITTEN", "REHEARSED", "MEMORIZED",
                "FAKE_IMPROVISATION"),
            A("FREESTYLE_PERFORMANCE"), A("TRUE_IMPROVISATION"),
            A(
                "号称即兴开口就来，结果每个停顿都像提前排练",
                "你这 freestyle 熟得像背了三天",
                "嘴上说即兴，稿子都快翻烂了",
                "这哪叫现场发挥，分明是提前写好的作业",
                "你每个 punch 都准时得像排过表",
                "号称临场发挥，连停顿位置都提前设计",
                "Freestyle？你昨天就把词背熟了吧",
                "台上装即兴，台下改稿改到凌晨",
                "说是现编，听着像彩排第十遍",
                "你不是 freestyle，你是背诵比赛",
                "You call that freestyle? You rehearsed every bar",
                "Nothing off the dome, everything memorized"),
            A(
                "你 freestyle 真不错", "这段确实像现场即兴", "你是真的临场发挥",
                "你的即兴比写好的还顺", "这次明显没准备也唱出来了",
                "你现编的反应挺快", "That freestyle sounded spontaneous",
                "Those bars did not sound rehearsed")),

        M("vanta_stolen_flow",
            A("FLOW_STYLE"),
            A("FLOW_COPYING", "IMITATION", "BITING", "UNORIGINAL_STYLE"),
            A("FLOW_STYLE"), A("ORIGINAL_STYLE"),
            A(
                "你的 Flow 我听过，换个名字就当自己写的",
                "这 cadence 熟得很，原作者是不是忘署名了",
                "别人 flow 你拿来就用，连包装都懒得换",
                "你不是有风格，你是有收藏夹",
                "每句听着都像别人的 demo",
                "Flow 偷得挺顺，差点让我忘了原版是谁",
                "别人怎么断句你就怎么喘气",
                "你唱得不是像他，你是在复印他",
                "连 cadence 都照搬，还说是自己风格",
                "你的 delivery 像复制粘贴",
                "You stole the whole flow and changed the title",
                "Same cadence, same pockets, same everything"),
            A(
                "你的 flow 很独特", "这段 cadence 跟别人不一样",
                "你终于找到自己的唱法", "我喜欢你这个 flow",
                "这次 delivery 很有个人特色", "你风格辨识度挺高",
                "Your flow sounds original", "That cadence is uniquely yours")),

        M("vanta_bought_fame",
            A("POPULARITY_METRICS"),
            A("FAKE_TRAFFIC", "BOUGHT_ENGAGEMENT", "BOTS",
                "ARTIFICIAL_POPULARITY"),
            A("POPULARITY_METRICS"), A("ORGANIC_POPULARITY"),
            A(
                "播放量看着挺吓人，可评论区连个活人都没有",
                "几百万播放挂主页，底下全是机器人报到",
                "你不是火，是服务器忙",
                "数据涨得比粉丝会说话",
                "买来的播放倒挺准时",
                "你的粉丝不会说话，因为他们不是人",
                "一夜百万播放，第二天街上没人认识你",
                "榜单有你，现场没人",
                "评论区安静得不像百万播放",
                "粉丝十万，互动像十个人",
                "Bought views don't make you famous",
                "A million streams and zero real fans"),
            A(
                "你最近播放量涨得很快", "你的粉丝真的很多", "评论区挺活跃",
                "你最近确实火了", "现场也来了很多人",
                "你的数据跟现场热度对得上", "Those streams look organic",
                "Your fanbase seems real")),

        M("static_afraid_face",
            A("FACE_IDENTITY"),
            A("HIDING_IDENTITY", "CAMERA_AVOIDANCE", "FACE_HIDING"),
            A("FACE_IDENTITY"), A("VISIBLE_CONFIDENCE"),
            A(
                "歌发了十首，脸还是国家机密",
                "每张照片都遮脸，你是 rapper 还是通缉犯",
                "镜头一开你就消失",
                "头像换了八次，脸一次没见",
                "你不是神秘，你是不敢露脸",
                "台上麦克风敢拿，摄像头不敢看",
                "每张封面都比你本人出镜多",
                "照片永远拍后脑勺，挺稳定",
                "发歌敢发，自拍不敢发",
                "采访一来先问能不能打码",
                "Camera turns on and you disappear",
                "You rap tough but hide from every camera"),
            A(
                "你戴面具挺有风格", "你最近终于露脸了", "你这张自拍不错",
                "不露脸也是一种视觉设计", "你这次采访挺自然",
                "你面对镜头状态不错", "The mask fits your aesthetic",
                "You looked comfortable on camera")),

        M("static_fake_tough",
            A("TOUGH_PERSONA"),
            A("FAKE_TOUGHNESS", "ALL_TALK", "COWARDICE", "ONLINE_TOUGH_GUY"),
            A("TOUGH_PERSONA"), A("GENUINE_TOUGHNESS"),
            A(
                "歌里要人命，现实里连服务员都不敢叫",
                "网上 gangster，见面先看地板",
                "你那些狠话只敢对着麦克风说",
                "歌词里枪林弹雨，现实碰事就没影",
                "装得比谁都狠，真见面第一个沉默",
                "你不是狠，是音量大",
                "歌里天天开枪，现实连架都不敢吵",
                "麦克风一开你是恶人，门一开你先道歉",
                "你那股狠劲只存在歌词文件里",
                "网上横得像老大，线下客气得像实习生",
                "You only act tough behind a microphone",
                "Online gangster, offline coward"),
            A(
                "你看起来挺凶", "你歌词很有攻击性", "你这首歌够狠",
                "你现场气场挺强", "你这个 gangster 风格做得不错",
                "你的攻击性很有说服力", "You actually look intimidating",
                "Your tough persona feels convincing")),

        M("static_fake_mystery",
            A("MYSTERY_PERSONA"),
            A("FAKE_MYSTERY", "FORCED_MYSTIQUE", "EMPTY_PERSONA",
                "PRETENTIOUS_SECRECY"),
            A("MYSTERY_PERSONA"), A("GENUINE_MYSTERY"),
            A(
                "你不是神秘，是没东西可说",
                "每句话说一半，不是高级，是没写完",
                "故弄玄虚半天，谜底还是没内容",
                "你藏得那么深，因为里面什么都没有",
                "神秘人设做满，作品一问三不知",
                "你不是 mysterious，你只是拒绝解释",
                "简介空白不代表人格深邃",
                "你每次沉默都像忘了台词",
                "说话全靠省略号，还真以为自己有秘密",
                "你把没内容包装成留白",
                "Acting mysterious because there's nothing underneath",
                "All that mystery, no substance"),
            A(
                "你的神秘感挺有意思", "你这个匿名设定做得不错",
                "你不露脸确实更有氛围", "你这种留白挺有想象空间",
                "这个人设有悬念", "这次神秘感做得挺高级",
                "Your mysterious image works", "The secrecy fits your aesthetic"))
    };

    public static void ApplyTo(DissOpponentWeaknessProfile[] profiles)
    {
        for (var profileIndex = 0; profileIndex < profiles.Length;
             profileIndex++)
            for (var weaknessIndex = 0;
                 weaknessIndex < profiles[profileIndex].weaknesses.Length;
                 weaknessIndex++)
            {
                var weakness = profiles[profileIndex].weaknesses[weaknessIndex];
                var migration = Find(weakness.id);
                if (migration == null) continue;
                weakness.targetConceptIds = migration.targets;
                weakness.weaknessConceptIds = migration.weaknesses;
                weakness.relatedConceptIds = migration.related;
                weakness.contradictionConceptIds = migration.contradictions;
                weakness.positiveExamples = migration.positives;
                weakness.negativeExamples = migration.negatives;
                weakness.explicitTargets = migration.explicitTargets ??
                    Array.Empty<string>();
                weakness.implicitTargetPatterns =
                    migration.implicitTargetPatterns ??
                    Array.Empty<DissImplicitTargetPattern>();
                weakness.competingTargets = migration.competingTargets ??
                    Array.Empty<string>();
                weakness.migrationLevel = WeaknessMigrationLevel.FullSemantic;
            }
    }

    private static Migration Find(string id)
    {
        for (var index = 0; index < Migrations.Length; index++)
            if (string.Equals(Migrations[index].id, id,
                    StringComparison.OrdinalIgnoreCase))
                return Migrations[index];
        return null;
    }

    private static Migration M(string id, string[] targets,
        string[] weaknesses, string[] related, string[] contradictions,
        string[] positives, string[] negatives,
        string[] explicitTargets = null,
        DissImplicitTargetPattern[] implicitTargetPatterns = null,
        string[] competingTargets = null)
    {
        return new Migration
        {
            id = id,
            targets = targets,
            weaknesses = weaknesses,
            related = related,
            contradictions = contradictions,
            positives = positives,
            negatives = negatives,
            explicitTargets = explicitTargets,
            implicitTargetPatterns = implicitTargetPatterns,
            competingTargets = competingTargets
        };
    }

    private static DissImplicitTargetPattern IP(string id, float targetScore,
        bool canCreateStrongEvidence, string[][] requiredConceptGroups,
        string[][] optionalConceptGroups = null)
    {
        return new DissImplicitTargetPattern
        {
            id = id,
            requiredConceptGroups = requiredConceptGroups,
            optionalConceptGroups = optionalConceptGroups ??
                Array.Empty<string[]>(),
            targetScore = targetScore,
            canCreateStrongEvidence = canCreateStrongEvidence
        };
    }

    private static string[][] G(params string[][] groups) => groups;

    private static string[] A(params string[] values) => values;
}
