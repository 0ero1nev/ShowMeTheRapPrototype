using System;

public enum RhymeType
{
    None,
    Near,
    Rhyme,
    Perfect
}

[Serializable]
public sealed class RhymeResult
{
    public RhymeType Type;

    public string Ending1 = "";
    public string Ending2 = "";

    public string Pronunciation1 = "";
    public string Pronunciation2 = "";

    public string RhymeUnit1 = "";
    public string RhymeUnit2 = "";

    public string Explanation = "";

    // Near is intentionally excluded. Whether Near succeeds belongs to the
    // game rule in RhymeConfig, not to the linguistic result.
    public bool IsRhyme => Type == RhymeType.Rhyme ||
                           Type == RhymeType.Perfect;

    public static RhymeResult Create(RhymeType type, string ending1,
        string ending2, string explanation)
    {
        return new RhymeResult
        {
            Type = type,
            Ending1 = ending1 ?? "",
            Ending2 = ending2 ?? "",
            Explanation = explanation ?? ""
        };
    }
}
