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
    public float overallScore;
    public int rhymeHits;
    public int rhymeBonus;
    public string style;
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
