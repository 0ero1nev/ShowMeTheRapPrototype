using UnityEngine;

/// <summary>
/// Store descriptions are promises about what a purchased sound can help make.
/// Give each Beat, Vocal and SFX a clear three-axis signature while retaining
/// small measured traits from its underlying material profile.
/// </summary>
public static class StoreVibeBalancePolicy
{
    private const int Emotional = 0;
    private const int Dreamy = 1;
    private const int Dark = 2;
    private const int Energetic = 3;
    private const int Aggressive = 4;
    private const int Catchy = 5;
    private const int Digital = 6;
    private const int OldSchool = 7;

    public static VibeProfile Balance(VibeProfile measured, string style,
        string mood, MusicFileType type)
    {
        var signature = type == MusicFileType.SFX
            ? SfxSignature(style, mood)
            : SongMaterialSignature(style, type);
        var values = signature.ToArray();
        var measuredValues = measured?.ToArray();
        if (measuredValues != null)
            for (var axis = 0; axis < values.Length; axis++)
                values[axis] = Mathf.Max(values[axis],
                    Mathf.Min(measuredValues[axis], 22f));
        return new VibeProfile
        {
            emotional = values[Emotional], dreamy = values[Dreamy],
            dark = values[Dark], energetic = values[Energetic],
            aggressive = values[Aggressive], catchy = values[Catchy],
            digital = values[Digital], oldSchool = values[OldSchool]
        };
    }

    private static VibeProfile SongMaterialSignature(string style,
        MusicFileType type)
    {
        var label = (style ?? "").ToUpperInvariant();
        if (label.Contains("HYPERPOP"))
            return Signature(Digital, 92, Catchy, 88, Energetic, 72);
        if (label.Contains("DIGITAL HIP-HOP"))
            return Signature(Digital, 90, Catchy, 90, Energetic, 55);
        if (label.Contains("ELECTRONIC HIP-HOP"))
            return Signature(Digital, 88, Catchy, 82, Energetic, 65);
        if (label.Contains("EMO RAP"))
            return Signature(Emotional, 98, Dreamy, 82, Dark, 66);
        if (label.Contains("JAZZ"))
            return Signature(OldSchool, 90, Dreamy, 88, Emotional, 78);
        if (label.Contains("BOOM BAP"))
            return Signature(OldSchool, 90, Catchy, 82, Energetic, 60);
        if (label.Contains("LO-FI HIP-HOP"))
            return Signature(OldSchool, 86, Dreamy, 80, Emotional, 62);
        if (label.Contains("SOUL HIP-HOP"))
            return Signature(OldSchool, 86, Dreamy, 76, Emotional, 68);
        if (label.Contains("BOUNCE HIP-HOP"))
            return Signature(OldSchool, 85, Catchy, 82, Energetic, 70);
        if (label.Contains("HARDCORE RAP") ||
            label.Contains("HARD HIP-HOP"))
            return Signature(Dark, 88, Aggressive, 86, Energetic, 68);
        if (label.Contains("CYBER TRAP"))
            return Signature(Digital, 90, Energetic, 86, Catchy, 66);
        if (label.Contains("TRAP HOOK"))
            return Signature(Catchy, 86, Energetic, 68, Dark, 65);
        if (label.Contains("GLITCH TRAP"))
            return Signature(Energetic, 87, Dark, 80, Digital, 72);
        if (label.Contains("AMBIENT TRAP") ||
            label.Contains("CLOUD TRAP"))
            return Signature(Energetic, 82, Dark, 79, Dreamy, 70);
        if (label.Contains("GUITAR TRAP"))
            return Signature(Energetic, 82, Dark, 78, Emotional, 70);
        if (label.Contains("MELODIC TRAP") ||
            label.Contains("TRAP BOUNCE"))
            return Signature(Energetic, 85, Dark, 78, Catchy, 72);
        if (label.Contains("TRAP"))
            return Signature(Energetic, 88, Dark, 82, Aggressive, 66);
        if (label.Contains("CLUB RAP"))
            return Signature(Energetic, 82, Dark, 73, Catchy, 68);
        if (label.Contains("FREESTYLE RAP"))
            return Signature(OldSchool, 80, Catchy, 74, Emotional, 58);
        return type == MusicFileType.Vocal
            ? Signature(Catchy, 78, Energetic, 68, Emotional, 55)
            : Signature(OldSchool, 82, Catchy, 76, Energetic, 58);
    }

    private static VibeProfile SfxSignature(string style, string mood)
    {
        var label = (style ?? "").ToUpperInvariant();
        var feeling = (mood ?? "").ToUpperInvariant();
        if (label.Contains("ARCADE"))
            return Signature(Digital, 90, Catchy, 78, Energetic, 68);
        if (label.Contains("SYNTH"))
            return Signature(Digital, 90, Energetic, 78, Catchy, 65);
        if (label.Contains("SIREN"))
            return Signature(Energetic, 86, Dark, 75, Digital, 60);
        if (label.Contains("WEAPON") || label.Contains("IMPACT"))
            return Signature(Aggressive, 88, Dark, 78, Energetic, 70);
        if (label.Contains("FIREWORK"))
            return Signature(Energetic, 86, Catchy, 76, Digital, 65);
        if (label.Contains("SUB-BASS"))
            return Signature(Dark, 82, Energetic, 76, Aggressive, 64);
        if (label.Contains("ANIMAL"))
            return feeling.Contains("AGGRESSIVE")
                ? Signature(Aggressive, 82, Dark, 76, Energetic, 55)
                : Signature(Catchy, 82, Energetic, 70, Dreamy, 48);
        if (feeling.Contains("OMINOUS") || feeling.Contains("DARK"))
            return Signature(Dark, 82, Aggressive, 72, Energetic, 58);
        if (feeling.Contains("MELODIC") || feeling.Contains("CATCHY") ||
            feeling.Contains("PLAYFUL") || feeling.Contains("BRIGHT"))
            return Signature(Catchy, 84, Digital, 72, Energetic, 64);
        return Signature(Energetic, 82, Catchy, 72, Digital, 58);
    }

    private static VibeProfile Signature(int first, float firstValue,
        int second, float secondValue, int third, float thirdValue)
    {
        var values = new float[8];
        values[first] = firstValue;
        values[second] = secondValue;
        values[third] = thirdValue;
        return new VibeProfile
        {
            emotional = values[Emotional], dreamy = values[Dreamy],
            dark = values[Dark], energetic = values[Energetic],
            aggressive = values[Aggressive], catchy = values[Catchy],
            digital = values[Digital], oldSchool = values[OldSchool]
        };
    }
}
