using System;
using System.Collections.Generic;

[Serializable]
public sealed class LyricPhrase
{
    public string text;
    public string type;
    public string theme;
    public string mood;
    public string tag;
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
    public int bpm;
    public string drumKit;
}
