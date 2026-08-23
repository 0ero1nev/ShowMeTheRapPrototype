public interface IRhymeAnalyzer
{
    RhymeLanguage Language { get; }

    RhymeResult Compare(string text1, string text2, RhymeConfig config);
}
