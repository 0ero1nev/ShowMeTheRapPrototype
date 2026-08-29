using System;
using System.Collections.Generic;
using System.Linq;

[Serializable]
public sealed class MusicVocalEvidence
{
    // Unity may materialize a formerly null inline class during hot reload.
    // Only explicitly produced snapshots can declare a known instrumental.
    public int version;
    public bool unknown;
    public List<MusicVocalTake> takes = new List<MusicVocalTake>();
    public MusicVocalEvidence Clone() => new MusicVocalEvidence {
        version = version, unknown = unknown, takes = takes.Where(t => t != null).Select(t => t.Clone()).ToList() };
}

[Serializable]
public sealed class MusicVocalTake
{
    public string sourceId = "", transcript = "", draft = "";
    public ReleaseVocalEvidence kind;
    public float rms, activeRatio, duration;
    public bool measured, accuracyAvailable;
    public int rhythm, flow, timing, energy, pronunciation, emotion, performance, overall;
    public int accuracy, contentMode, rhymeHits, rhymeAccuracy;
    public int lyricScore = -1;
    public MusicVocalTake Clone() => (MusicVocalTake)MemberwiseClone();
}
