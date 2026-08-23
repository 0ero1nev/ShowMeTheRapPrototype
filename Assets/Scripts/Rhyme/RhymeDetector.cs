public sealed class RhymeDetector
{
    private static RhymeDetector defaultDetector;

    private readonly IRhymeAnalyzer chineseAnalyzer;
    private readonly IRhymeAnalyzer englishAnalyzer;
    private readonly RhymeConfig config;

    public RhymeDetector(IRhymeAnalyzer chinese, IRhymeAnalyzer english,
        RhymeConfig detectorConfig = null)
    {
        chineseAnalyzer = chinese;
        englishAnalyzer = english;
        config = detectorConfig ?? new RhymeConfig();
    }

    // Phase two installs the offline Chinese and English implementations here.
    // Keeping this explicit makes analyzer replacement deterministic in tests.
    public static void ConfigureDefault(IRhymeAnalyzer chinese,
        IRhymeAnalyzer english, RhymeConfig detectorConfig = null)
    {
        defaultDetector = new RhymeDetector(chinese, english, detectorConfig);
    }

    public static RhymeResult Compare(string text1, string text2,
        RhymeConfig comparisonConfig = null)
    {
        var detector = DefaultDetector();
        return detector.CompareInternal(text1, text2,
            comparisonConfig ?? detector.config);
    }

    public RhymeResult Compare(string text1, string text2)
    {
        return CompareInternal(text1, text2, config);
    }

    private RhymeResult CompareInternal(string text1, string text2,
        RhymeConfig comparisonConfig)
    {
        var language1 = LanguageDetector.DetectEndingLanguage(text1);
        var language2 = LanguageDetector.DetectEndingLanguage(text2);
        var unitLimit = comparisonConfig.ClampedEndingSyllableLimit();
        var ending1 = TextNormalizer.ExtractEnding(text1, language1, unitLimit);
        var ending2 = TextNormalizer.ExtractEnding(text2, language2, unitLimit);

        if (language1 == RhymeLanguage.Unknown ||
            language2 == RhymeLanguage.Unknown)
            return RhymeResult.Create(RhymeType.None, ending1, ending2,
                "No pronounceable ending was found.");
        if (language1 != language2)
            return RhymeResult.Create(RhymeType.None, ending1, ending2,
                "The two ending tokens use different languages.");

        var analyzer = language1 == RhymeLanguage.Chinese
            ? chineseAnalyzer : englishAnalyzer;
        if (analyzer == null)
            return RhymeResult.Create(RhymeType.None, ending1, ending2,
                "The offline pronunciation analyzer is not installed yet.");
        if (analyzer.Language != language1)
            return RhymeResult.Create(RhymeType.None, ending1, ending2,
                "The configured analyzer does not match the ending language.");
        return analyzer.Compare(text1, text2, comparisonConfig) ??
               RhymeResult.Create(RhymeType.None, ending1, ending2,
                   "The pronunciation analyzer returned no result.");
    }

    private static RhymeDetector DefaultDetector()
    {
        if (defaultDetector == null)
            defaultDetector = new RhymeDetector(
                ChineseRhymeAnalyzer.CreateDefault(), null,
                new RhymeConfig());
        return defaultDetector;
    }
}
