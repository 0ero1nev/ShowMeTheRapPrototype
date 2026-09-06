using System;
using System.Collections.Generic;

public enum RhymeLevel
{
    None,
    Weak,
    Good,
    Perfect
}

[Serializable]
public sealed class LyricPhrase
{
    public string id;
    public string text;
    public string english;
    public string chinese;
    public string type;
    public string theme;
    public string mood;
    public string tag;
    public string flavor;
    public string hiddenQuality;
    public bool themeMatch = true;
    public string sourceTheme;
    public int syllables;
    public string rhyme;
    public string familyId;
    public string motifId;
    public int storyScore;
    public int emotionScore;
    public int weirdScore;
    public int viralScore;
}

[Serializable]
public sealed class LyricTemplate
{
    public string id;
    public string language;
    public string theme;
    public string sentenceStart;
    public string sentenceEnd;
    public string blankType;
    public string rhymeKey;
    public List<string> hints = new List<string>();
}

[Serializable]
public sealed class VerseData
{
    public string phase;
    public string purpose;
    public List<LyricPhrase> openings = new List<LyricPhrase>();
    public List<LyricPhrase> actions = new List<LyricPhrase>();
    public List<LyricPhrase> endings = new List<LyricPhrase>();
}

[Serializable]
public sealed class RapDirectionData
{
    public string id;
    public string displayName;
    public string description;
    public string mood;
    public string[] keywords;
    public VerseData[] verses;
}

[Serializable]
public sealed class SongThemeData
{
    public string id;
    public string title;
    public string description;
    public RapDirectionData[] directions;
}

[Serializable]
public sealed class LyricLineSelection
{
    public int openingIndex = -1;
    public int actionIndex = -1;
    public int endingIndex = -1;
    public bool confirmed;
    public string rawLine = "";
    public string polishedLine = "";
}

[Serializable]
public sealed class LyricAnalysisResult
{
    public float storyScore;
    public float emotionScore;
    public float rhymeScore;
    public float themeScore;
    public float flowScore;
    public float originalityScore;
    public float weirdnessScore;
    public float viralScore;
    public float meaningScore;
    public float overallScore;
    public int nonsenseLines;
    public int rhymeHits;
    public int rhymeBonus;
    public string style;
}

public enum BossLyricFeature
{
    None,
    WeirdNumber,
    WeirdToken,
    LowEffort,
    Nonsense,
    UnexpectedTurn,
    RepeatedWord,
    TopicMismatch,
    StrongLine,
    StrongRhyme,
    SameEnding,
    WeakRhyme,
    VeryShortLine,
    VeryLongLine,
    RandomEnglish,
    GenericLine,
    ForcedRhyme,
    Cliche,
    Abstract,
    Grandiose,
    NoRhyme,
    StrongVerse
}

public enum BossReactionCategory
{
    RoastWeirdToken,
    CallOutLazy,
    ReactUnexpectedTurn,
    NoticeRepetition,
    CallOutTopic,
    PraiseSpecificLine,
    PraiseSpecificRhyme,
    ReactGenericLine,
    CallOutForcedRhyme,
    CallOutTooShort,
    CallOutTooLong,
    ReactAbstract,
    PlayAlongGrandiose,
    CallOutNoRhyme,
    ApproveVerse
}

[Serializable]
public sealed class BossLyricsAnalysis
{
    public string[] lines = Array.Empty<string>();
    public string theme = "";
    // -1 means the completed four-line verse; otherwise only this newly
    // confirmed line may become the primary reaction target.
    public int focusLineIndex = -1;
    public string standoutText = "";
    public BossLyricFeature primaryFeature;
    public List<BossLyricFeature> secondaryFeatures =
        new List<BossLyricFeature>();
    public float nonsenseScore;
    public float repetitionScore;
    public float rhymeScore;
    public float topicMismatchScore;
    public List<string> weirdTokens = new List<string>();
    public int primaryLineIndex = -1;
    public int bestLineIndex = -1;
    public int weirdestLineIndex = -1;
    public float primaryConfidence;
    public string debugReason = "";
}

[Serializable]
public sealed class BossReactionRequest
{
    public BossReactionCategory category;
    public string focus = "";
    public string sourceLine = "";
    public int lineIndex = -1;
    public float intensity;
    public string fallback = "";
    public string jokeKey = "";
    public string templateId = "";
    public string topic = "";
    public string secondaryFocus = "";
    public bool requiresFocusMention = true;
}

[Serializable]
public sealed class SongData
{
    public string theme;
    public string style;
    public string[] lyrics;
    public string[] keywords;
    public float storyScore;
    public float emotionScore;
    public float rhymeScore;
    public float themeScore;
    public float flowScore;
    public float originalityScore;
    public float weirdnessScore;
    public float viralScore;
    // Stored when the four-line lyric is committed, before recording starts.
    public int taskRelevanceScore = -1;
    public int melodyGroove;
    public int melodyEmotion;
    public int melodyCatchy;
    public string melodyDirection;
    public int bpm;
    public string drumKit;
}

[Serializable]
public sealed class PhraseDatabaseRecord
{
    public string id;
    public string themeId;
    public string themeEn;
    public string themeZh;
    public string role;
    public string phraseEn;
    public string phraseZh;
    public string flavor;
    public string hiddenQuality;
    public int weirdness;
    public int viral;
    public bool themeMatch;
    public string sourceTheme;
    public string designNote;
}

[Serializable]
public sealed class PhraseDatabaseAsset
{
    public PhraseDatabaseRecord[] phrases;
}
