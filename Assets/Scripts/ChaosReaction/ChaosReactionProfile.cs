using System;
using System.Collections.Generic;

public enum ChaosLevel
{
    Clean = 0,
    Off = 1,
    Weird = 2,
    Cursed = 3,
    InternetPoison = 4,
    CultEvent = 5
}

public enum ReleaseTheme
{
    None,
    Cat,
    Dog,
    Printer,
    Microwave,
    Horse,
    Fish,
    Anime,
    Windows,
    JPEG,
    Corruption,
    StockPhoto,
    Classical,
    Y2K,
    RandomFile,
    Office,
    Unknown
}

public enum CommentArchetype
{
    MusicReview,
    Confused,
    Hater,
    IronicFan,
    MemeUser,
    Pretentious,
    NormalUser,
    CultFan,
    ArgumentStarter,
    Callback
}

public enum CoverInterpretationMode
{
    Normal,
    Misunderstood,
    LowEffort,
    Overdesigned,
    Corrupted,
    WrongGenre,
    Meme,
    AccidentalMasterpiece
}

public enum ReleaseOutcomeType
{
    Normal,
    // Retained at value 1 only so older serialized profiles remain readable.
    // Generation and loading migrate this retired outcome to Normal.
    [Obsolete("Ignored reactions were removed; use Normal.")]
    Ignored,
    Hated,
    Confusing,
    IronicHit,
    Meme,
    Cult
}

[Serializable]
public sealed class ReleaseReactionProfile
{
    public string releaseId;
    public int seed;
    public ChaosLevel chaosLevel;
    public ReleaseTheme theme;
    public ReleaseOutcomeType outcome;
    public CoverInterpretationMode coverMode;
    public string fakeGenre;
    public string originalTitle;
    public string displayTitle;
    public string memorableElement;
    public string viralPhrase;
    public float hateScore;
    public float confusionScore;
    public float memeScore;
    public float cultScore;
    public bool becameMeme;
    public bool becameCult;
    public List<CommentEntry> comments = new List<CommentEntry>();
    public CoverReactionData coverData;
}
