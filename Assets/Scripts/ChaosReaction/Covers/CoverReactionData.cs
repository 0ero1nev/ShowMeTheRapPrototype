using System;
using System.Collections.Generic;

[Serializable]
public sealed class CoverReactionData
{
    public CoverInterpretationMode mode;
    public ReleaseTheme theme;
    public List<string> foregroundElements = new List<string>();
    public List<string> backgroundElements = new List<string>();
    public string typographyStyle;
    public string layoutStyle;
    public bool lowResolution;
    public bool badCrop;
    public bool duplicatedImage;
    public bool wrongAspect;
    public bool hasFakeSticker;
    public bool hasRandomText;
    public string randomText;
}
