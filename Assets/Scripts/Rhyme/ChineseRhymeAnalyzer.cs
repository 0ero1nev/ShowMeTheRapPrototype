using System;

public sealed class ChineseRhymeAnalyzer : IRhymeAnalyzer
{
    private readonly IChinesePronunciationProvider pronunciationProvider;

    public RhymeLanguage Language => RhymeLanguage.Chinese;

    public ChineseRhymeAnalyzer(
        IChinesePronunciationProvider provider)
    {
        pronunciationProvider = provider;
    }

    public static ChineseRhymeAnalyzer CreateDefault()
    {
        return new ChineseRhymeAnalyzer(
            ChinesePronunciationProvider.CreateDefault());
    }

    public RhymeResult Compare(string text1, string text2,
        RhymeConfig config)
    {
        config = config ?? new RhymeConfig();
        if (pronunciationProvider == null ||
            !pronunciationProvider.TryGetEnding(text1,
                config.ClampedEndingSyllableLimit(), out var left) ||
            !pronunciationProvider.TryGetEnding(text2,
                config.ClampedEndingSyllableLimit(), out var right))
            return RhymeResult.Create(RhymeType.None,
                TextNormalizer.ExtractEnding(text1, RhymeLanguage.Chinese,
                    config.ClampedEndingSyllableLimit()),
                TextNormalizer.ExtractEnding(text2, RhymeLanguage.Chinese,
                    config.ClampedEndingSyllableLimit()),
                "至少一个句尾缺少可用的离线中文发音数据。");

        var leftLast = left.Syllables[left.Syllables.Count - 1];
        var rightLast = right.Syllables[right.Syllables.Count - 1];
        var relation = ChineseRhymeNormalizer.Relate(leftLast.Final,
            rightLast.Final);
        var type = Classify(relation, left.Ending, right.Ending);
        var result = RhymeResult.Create(type, left.Ending, right.Ending,
            Explain(type, relation, left, right, config));
        result.Pronunciation1 = left.PronunciationText();
        result.Pronunciation2 = right.PronunciationText();
        result.RhymeUnit1 = left.RhymeUnitText();
        result.RhymeUnit2 = right.RhymeUnitText();
        return result;
    }

    private static RhymeType Classify(PhonemeRelation relation,
        string ending1, string ending2)
    {
        switch (relation)
        {
            case PhonemeRelation.Exact:
                return string.Equals(ending1, ending2,
                    StringComparison.Ordinal)
                    ? RhymeType.Rhyme : RhymeType.Perfect;
            case PhonemeRelation.NasalEquivalent:
                return RhymeType.Perfect;
            case PhonemeRelation.Compatible:
                return RhymeType.Rhyme;
            case PhonemeRelation.Similar:
                return RhymeType.Near;
            default:
                return RhymeType.None;
        }
    }

    private static string Explain(RhymeType type, PhonemeRelation relation,
        ChinesePronunciation left, ChinesePronunciation right,
        RhymeConfig config)
    {
        string explanation;
        if (relation == PhonemeRelation.NasalEquivalent)
            explanation = "韵腹一致；按当前说唱规则忽略前后鼻音差异，计为完美押韵。";
        else if (type == RhymeType.Perfect)
            explanation = "最后一个音节的标准化韵母完全一致。";
        else if (type == RhymeType.Rhyme && relation == PhonemeRelation.Exact)
            explanation = "使用了相同的句尾文本；发音一致，但属于重复用词。";
        else if (type == RhymeType.Rhyme)
            explanation = "末尾韵腹与韵尾一致，仅介音存在可兼容差异。";
        else if (type == RhymeType.Near)
            explanation = "末尾韵腹接近，前后鼻音或相邻韵尾形成近似押韵。";
        else
            explanation = "最后一个音节的核心韵腹或韵尾不同。";

        if (type != RhymeType.None && HasEarlierCompatibleUnit(left, right))
            explanation += " 前一个句尾音节也能衔接。";
        if (config.UseToneAsTieBreaker && TonesDiffer(left, right))
            explanation += " 声调不同只作为辅助信息，不否定韵母关系。";
        if (UsesFinalOnlyFallback(left) || UsesFinalOnlyFallback(right))
            explanation += " 方括号内容来自单字韵母兜底，并非伪造的完整拼音。";
        return explanation;
    }

    private static bool HasEarlierCompatibleUnit(ChinesePronunciation left,
        ChinesePronunciation right)
    {
        if (left.Syllables.Count < 2 || right.Syllables.Count < 2) return false;
        var leftEarlier = left.Syllables[left.Syllables.Count - 2];
        var rightEarlier = right.Syllables[right.Syllables.Count - 2];
        var relation = ChineseRhymeNormalizer.Relate(leftEarlier.Final,
            rightEarlier.Final);
        return relation == PhonemeRelation.Exact ||
               relation == PhonemeRelation.NasalEquivalent ||
               relation == PhonemeRelation.Compatible;
    }

    private static bool TonesDiffer(ChinesePronunciation left,
        ChinesePronunciation right)
    {
        var leftTone = left.Syllables[left.Syllables.Count - 1].Tone;
        var rightTone = right.Syllables[right.Syllables.Count - 1].Tone;
        return leftTone > 0 && rightTone > 0 && leftTone != rightTone;
    }

    private static bool UsesFinalOnlyFallback(ChinesePronunciation value)
    {
        for (var index = 0; index < value.Syllables.Count; index++)
            if (value.Syllables[index].Source ==
                ChinesePronunciationSource.CharacterFinalFallback)
                return true;
        return false;
    }
}
