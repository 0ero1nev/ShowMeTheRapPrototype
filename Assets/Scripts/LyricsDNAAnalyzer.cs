using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEngine;

[Serializable]
public sealed class LyricsDNAAnalysis
{
    public MusicDNA dna = new MusicDNA();
    public List<string> evidence = new List<string>();
    public string analyzer = "semantic-rules-v1";
    // 0-100: how clearly the text actually says something. High confidence
    // lets lyrics drive the vocal's vibe; low confidence falls back to
    // performance-based scoring and caps the semantic dimensions.
    public float meaningConfidence;
}

/// <summary>
/// Local semantic analysis for both Chinese and English lyrics. Signals are
/// phrase/concept groups plus narrative structure and specificity; no trait is
/// awarded from a single isolated keyword count.
/// </summary>
public static class LyricsDNAAnalyzer
{
    private sealed class Concept
    {
        public string id;
        public string[][] groups;
        public Concept(string id, params string[][] groups)
        { this.id = id; this.groups = groups; }
    }

    private static readonly Concept[] Concepts =
    {
        new Concept("sad", new[]{"lost","left","gone","broken","empty","alone","emo","sad"},
            new[]{"失去","离开","破碎","空荡","孤独","没人","悲伤","难过","落泪","流泪","眼泪","哭泣","哭"}),
        new Concept("loneliness", new[]{"alone","lonely","nobody","empty room"},
            new[]{"孤独","一个人","无人","空房间"}),
        new Concept("happy", new[]{"happy","smile","laugh","celebrate","sunshine"},
            new[]{"开心","快乐","笑","庆祝","阳光"}),
        new Concept("nostalgic", new[]{"remember","back then","old days","used to"},
            new[]{"记得","那年","从前","曾经","旧日"}),
        new Concept("angry", new[]{"anger","fight","hate","rage","enemy"},
            new[]{"愤怒","恨","战斗","敌人","不服"}),
        new Concept("hopeful", new[]{"still","keep","better","tomorrow","rise","forward"},
            new[]{"还在","坚持","更好","明天","站起来","向前"}),
        new Concept("love", new[]{"love","heart","kiss","miss you"},
            new[]{"爱","心","想你","拥抱"}),
        new Concept("struggle", new[]{"floor","failed","nothing","rent","hungry","nobody believed"},
            new[]{"地板","失败","一无所有","房租","挨饿","没人相信","撑下去"}),
        new Concept("dream", new[]{"dream","someday","future","better life","make it"},
            new[]{"梦想","有一天","未来","更好的生活","出人头地"}),
        new Concept("failure", new[]{"failed","failure","lost everything","fell down"},
            new[]{"失败","输掉一切","跌倒","没成功"}),
        new Concept("success", new[]{"succeeded","made it","won","victory","top"},
            new[]{"成功","做到了","赢了","胜利","登顶"}),
        new Concept("street", new[]{"block","basement","street","corner","neighborhood"},
            new[]{"街区","地下室","街头","街角","巷子"}),
        new Concept("commercial", new[]{"money","cars","diamonds","rich","famous","brand"},
            new[]{"钱","豪车","钻石","有钱","出名","品牌"}),
        new Concept("violence", new[]{"gun","blood","kill","shoot"},
            new[]{"枪","血","杀","开火"}),
        new Concept("self_expression", new[]{"my truth","my voice","who i am","say my name"},
            new[]{"我的真相","我的声音","我是谁","记住我的名字"})
    };

    public static LyricsDNAAnalysis Analyze(string text, float rhymeComplexity = -1f)
    {
        var result = new LyricsDNAAnalysis();
        var normalized = Normalize(text);
        var lines = SplitLines(text);
        foreach (var concept in Concepts)
        {
            var matchedGroups = 0;
            foreach (var group in concept.groups)
                if (group.Any(phrase => ContainsPhrase(normalized, phrase))) matchedGroups++;
            var value = matchedGroups == 0 ? 0f : Mathf.Clamp(38f + matchedGroups * 24f +
                Math.Min(18f, EvidenceCount(normalized, concept.groups) * 4f), 0f, 100f);
            result.dna.Set(concept.id, value);
            if (value > 0) result.evidence.Add(concept.id);
        }

        var firstPerson = CountAny(normalized, " i ", " my ", " me ", "我", "我的", "自己");
        var timeMovement = CountAny(normalized, "then", "now", "before", "after", "when",
            "曾经", "后来", "现在", "那年", "以后");
        var causalMovement = CountAny(normalized, "but", "because", "so ", "still",
            "但是", "因为", "所以", "却", "仍然");
        var concreteDetails = ConcreteDetailScore(normalized);
        var questions = Regex.Matches(text ?? "", "[?？]").Count;
        var narrative = Mathf.Clamp(lines.Length * 8f + timeMovement * 14f +
            causalMovement * 10f + questions * 8f + concreteDetails * .35f,
            0f, 100f);
        var introspection = Mathf.Clamp(firstPerson * 11f + causalMovement * 12f +
            result.dna.Get("sad") * .22f + result.dna.Get("dream") * .18f, 0f, 100f);
        var confidence = Mathf.Clamp(25f + CountAny(normalized, "will", "can", "king", "prove",
            "会", "能", "王", "证明", "一定") * 14f - result.dna.Get("sad") * .15f, 0f, 100f);
        var authenticity = Mathf.Clamp(concreteDetails * .55f + narrative * .25f +
            Math.Min(25f, firstPerson * 6f), 0f, 100f);
        var streetCredibility = Mathf.Clamp(result.dna.Get("street") * .65f +
            result.dna.Get("struggle") * .25f + authenticity * .10f, 0f, 100f);

        result.dna.Set("storytelling", narrative);
        result.dna.Set("introspection", introspection);
        result.dna.Set("confidence", confidence);
        result.dna.Set("authenticity", authenticity);
        result.dna.Set("realness", authenticity);
        result.dna.Set("street_credibility", streetCredibility);
        result.dna.Set("specific_detail", concreteDetails);
        result.dna.Set("rhyme_complexity", rhymeComplexity < 0f
            ? EstimateRhymeComplexity(lines) : rhymeComplexity);
        // Cultural tendencies are descriptors, never quality verdicts.
        result.dna.Set("old_school_rap", Mathf.Clamp(narrative * .35f +
            authenticity * .30f + introspection * .20f + streetCredibility * .15f, 0f, 100f));
        result.dna.Set("modern_rap", Mathf.Clamp(result.dna.Get("commercial") * .55f +
            confidence * .30f + result.dna.Get("self_expression") * .15f, 0f, 100f));

        // Meaning confidence: real words, sentences, first person and
        // emotional/narrative concepts raise it; gibberish repetition and
        // too few words sink it. Chinese text has no spaces, so word count
        // mixes latin tokens with a character-based CJK estimate (~1.7
        // characters per word) — otherwise every Chinese lyric reads as
        // "four words" and sinks below the scarcity penalty.
        var cjkChars = Regex.Matches(normalized,
            @"[\u4e00-\u9fff]").Count;
        var latinTokens = 0;
        foreach (var token in normalized.Split(' ',
            StringSplitOptions.RemoveEmptyEntries))
            if (Regex.IsMatch(token, "[a-z0-9]"))
                latinTokens++;
        var wordCount = latinTokens +
            Mathf.RoundToInt(cjkChars / 1.6f);
        var meaningfulWords = Mathf.Clamp01(wordCount / 24f) * 30f;
        // Whisper transcripts arrive as one unpunctuated CJK run, so count
        // sentence shape by CJK volume too (~7 characters per spoken line).
        var sentenceShape = Mathf.Clamp01(Mathf.Max(lines.Length / 4f,
            cjkChars / 28f)) * 15f;
        var personalVoice = Mathf.Clamp01(firstPerson / 2f) * 12f;
        var semanticHits = 0;
        foreach (var id in new[] { "sad", "loneliness", "love", "struggle",
                     "dream", "failure", "hopeful", "angry", "street",
                     "nostalgic", "self_expression", "commercial" })
            if (result.dna.Get(id) > 0f) semanticHits++;
        var semanticDepth = Mathf.Clamp01(semanticHits / 4f) * 23f;
        var structuralCraft = Mathf.Clamp(narrative * .20f, 0f, 20f);
        // Gibberish penalty: lines made of the same tiny word repeated
        // (yeah yeah robot banana style) have almost no unique vocabulary.
        // Chinese is character-syllabic and repeats function characters
        // constantly, so the ratio compares distinct characters against
        // the estimated CJK word count, not the raw character count.
        var letters = Regex.Matches(normalized,
            "[a-zA-Z\u4e00-\u9fff]").Cast<Match>()
            .Select(match => match.Value).ToArray();
        var latinLetters = letters.Length - cjkChars;
        var uniqueUnits = Mathf.Max(1f, latinLetters + cjkChars / 1.6f);
        var uniqueRatio = letters.Length > 0
            ? letters.Distinct().Count() / uniqueUnits
            : 0f;
        var repetitionPenalty = wordCount >= 6 && uniqueRatio < .45f
            ? 30f * (1f - uniqueRatio / .45f)
            : 0f;
        var scarcityPenalty = wordCount < 6 ? 25f : 0f;
        result.meaningConfidence = Mathf.Clamp(
            meaningfulWords + sentenceShape + personalVoice +
            semanticDepth + structuralCraft - repetitionPenalty -
            scarcityPenalty, 0f, 100f);
        return result;
    }

    public static MusicDNA Performance(float rhythmAccuracy, float aggression,
        float flowComplexity, float pitchVariation, float rhymeComplexity)
    {
        var dna = new MusicDNA();
        dna.Set("rhythm_accuracy", rhythmAccuracy);
        dna.Set("aggression", aggression);
        dna.Set("flow", rhythmAccuracy * .55f + flowComplexity * .45f);
        dna.Set("flow_complexity", flowComplexity);
        dna.Set("pitch_variation", pitchVariation);
        dna.Set("rhyme_complexity", rhymeComplexity);
        return dna;
    }

    // Local whisper transcription emits traditional/mixed Chinese ("我覺得
    // 特別愛你"), while every concept table and phrase list below is
    // simplified. Map the common differing characters before matching so a
    // sung take's transcript reads as the same words the player wrote.
    private static readonly System.Collections.Generic.Dictionary<char, char>
        TraditionalToSimplified = new()
        {
            ['愛'] = '爱', ['別'] = '别', ['覺'] = '觉', ['會'] = '会',
            ['淚'] = '泪', ['為'] = '为', ['麼'] = '么', ['聽'] = '听',
            ['說'] = '说', ['話'] = '话', ['語'] = '语', ['夢'] = '梦',
            ['風'] = '风', ['飛'] = '飞', ['車'] = '车', ['雲'] = '云',
            ['開'] = '开', ['關'] = '关', ['門'] = '门', ['問'] = '问',
            ['間'] = '间', ['時'] = '时', ['過'] = '过', ['還'] = '还',
            ['沒'] = '没', ['見'] = '见', ['給'] = '给', ['們'] = '们',
            ['個'] = '个', ['來'] = '来', ['對'] = '对', ['難'] = '难',
            ['樂'] = '乐', ['戀'] = '恋', ['離'] = '离', ['棄'] = '弃',
            ['傷'] = '伤', ['靈'] = '灵', ['陽'] = '阳', ['燈'] = '灯',
            ['聲'] = '声', ['響'] = '响', ['舊'] = '旧', ['書'] = '书',
            ['學'] = '学', ['體'] = '体', ['點'] = '点', ['錢'] = '钱',
            ['買'] = '买', ['賣'] = '卖', ['親'] = '亲', ['媽'] = '妈',
            ['誰'] = '谁', ['該'] = '该', ['讓'] = '让', ['認'] = '认',
            ['識'] = '识', ['記'] = '记', ['憶'] = '忆', ['與'] = '与',
            ['從'] = '从', ['兩'] = '两', ['幾'] = '几', ['處'] = '处',
            ['邊'] = '边', ['內'] = '内', ['東'] = '东', ['轉'] = '转',
            ['臉'] = '脸', ['應'] = '应', ['亂'] = '乱', ['壞'] = '坏',
            ['滿'] = '满', ['錯'] = '错', ['動'] = '动', ['場'] = '场',
            ['歲'] = '岁', ['發'] = '发', ['頭'] = '头', ['腦'] = '脑',
            ['夠'] = '够', ['謝'] = '谢', ['談'] = '谈', ['請'] = '请',
            ['讀'] = '读', ['寫'] = '写', ['遠'] = '远', ['運'] = '运',
            ['連'] = '连', ['週'] = '周', ['選'] = '选', ['機'] = '机',
            ['橋'] = '桥', ['畫'] = '画', ['銀'] = '银', ['鐘'] = '钟',
            ['鑽'] = '钻', ['礙'] = '碍', ['礦'] = '矿', ['廳'] = '厅'
        };

    private static string Normalize(string value)
    {
        var source = (value ?? "").ToLowerInvariant().ToCharArray();
        for (var index = 0; index < source.Length; index++)
            if (TraditionalToSimplified.TryGetValue(source[index],
                    out var simplified))
                source[index] = simplified;
        return " " + Regex.Replace(new string(source),
            @"[^\p{L}\p{N}\u4e00-\u9fff]+", " ") + " ";
    }
    private static string[] SplitLines(string value) => (value ?? "")
        .Split(new[] {'\n','\r','.','!','?','。','！','？'}, StringSplitOptions.RemoveEmptyEntries)
        .Where(line => !string.IsNullOrWhiteSpace(line)).ToArray();
    private static bool ContainsPhrase(string text, string phrase) =>
        text.IndexOf(phrase, StringComparison.OrdinalIgnoreCase) >= 0;
    private static int EvidenceCount(string text, IEnumerable<string[]> groups) =>
        groups.SelectMany(group => group).Count(phrase => ContainsPhrase(text, phrase));
    private static int CountAny(string text, params string[] phrases) =>
        phrases.Sum(phrase => Regex.Matches(text, Regex.Escape(phrase), RegexOptions.IgnoreCase).Count);
    private static float ConcreteDetailScore(string text)
    {
        var sensory = CountAny(text, "room", "floor", "door", "light", "coat", "cable",
            "night", "street", "房间", "地板", "门", "灯", "外套", "线", "夜", "街");
        var numbers = Regex.Matches(text, @"\d+").Count;
        var locations = CountAny(text, "basement", "corner", "home", "studio",
            "地下室", "街角", "家", "录音室");
        return Mathf.Clamp(18f + sensory * 12f + numbers * 10f + locations * 14f, 0f, 100f);
    }
    private static float EstimateRhymeComplexity(string[] lines)
    {
        if (lines.Length < 2) return 10f;
        var endings = lines.Select(line => Normalize(line).Trim())
            .Select(line => line.Length <= 3 ? line : line.Substring(line.Length - 3)).ToArray();
        var repeats = endings.GroupBy(value => value).Sum(group => Math.Max(0, group.Count() - 1));
        return Mathf.Clamp(20f + repeats * 22f + Math.Min(30f, lines.Length * 5f), 0f, 100f);
    }
}
