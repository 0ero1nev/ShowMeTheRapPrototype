using System;
using System.Collections.Generic;

[Serializable]
public sealed class ChaosAudioFeatureData
{
    public float chaosScore;
    public int vocalTrackCount;
    public int beatTrackCount;
    public int sfxCount;
    public List<string> sfxTypes = new List<string>();
    public string dominantGenre;
    public float clippingAmount;
    public float repetitionAmount;
    public float distortionAmount;
    public float durationSeconds;
    public List<string> inheritedTraits = new List<string>();
    public List<string> strangeEvents = new List<string>();
    public string playerSongTitle;

    public void Normalize()
    {
        sfxTypes ??= new List<string>();
        inheritedTraits ??= new List<string>();
        strangeEvents ??= new List<string>();
        dominantGenre ??= "";
        playerSongTitle ??= "Untitled";
    }
}
