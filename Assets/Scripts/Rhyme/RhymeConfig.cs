using System;

[Serializable]
public sealed class RhymeConfig
{
    public bool AcceptNearRhyme;
    public int EndingSyllableLimit = 3;
    public bool UseToneAsTieBreaker = true;
    public bool UseStressAsTieBreaker = true;

    public bool Accepts(RhymeResult result)
    {
        if (result == null) return false;
        return result.IsRhyme ||
               AcceptNearRhyme && result.Type == RhymeType.Near;
    }

    public int ClampedEndingSyllableLimit()
    {
        if (EndingSyllableLimit < 1) return 1;
        return EndingSyllableLimit > 3 ? 3 : EndingSyllableLimit;
    }
}
