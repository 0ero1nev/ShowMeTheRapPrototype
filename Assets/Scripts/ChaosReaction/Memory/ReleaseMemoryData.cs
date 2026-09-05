using System;
using System.Collections.Generic;

[Serializable]
public sealed class ReleaseMemoryData
{
    public string releaseId;
    public string originalTitle;
    public string displayTitle;
    public ReleaseTheme theme;
    public string fakeGenre;
    public float chaosScore;
    public float hateScore;
    public float memeScore;
    public float cultScore;
    public bool becameMeme;
    public bool becameCult;
    public string memorableElement;
    public string viralPhrase;
    public List<string> commentTemplateIds = new List<string>();
    public List<string> commentTexts = new List<string>();
    public int releaseOrder;
}

[Serializable]
public sealed class ReleaseMemoryStoreData
{
    public List<ReleaseMemoryData> recent = new List<ReleaseMemoryData>();
    public ReleaseMemoryData mostMemeRelease;
    public ReleaseMemoryData mostHatedRelease;
    public ReleaseMemoryData mostCultRelease;
    public ReleaseMemoryData highestChaosRelease;
}
