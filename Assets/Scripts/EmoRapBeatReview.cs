using System;
using System.Collections.Generic;
using UnityEngine;

public enum EmoRapRevisionReason { None, Emotion, Guitar, Bass }

[Serializable]
public sealed class EmoRapBeatTraits
{
    public float guitar, emotion, bass;
    public EmoRapBeatTraits Clone() => (EmoRapBeatTraits)MemberwiseClone();
}

[Serializable]
public sealed class EmoRapBeatReview
{
    public bool guitar, emotion, bass;
    public bool Accepted => guitar && emotion && bass;
    // Mood first (including all three missing), then guitar, then 808.
    public EmoRapRevisionReason Reason => !emotion ? EmoRapRevisionReason.Emotion
        : !guitar ? EmoRapRevisionReason.Guitar
        : !bass ? EmoRapRevisionReason.Bass : EmoRapRevisionReason.None;
}

// Game-content evidence, not an audio genre recognizer. In particular, a file
// name, a generic Beat category or an automatically seeded 808 gene is no proof.
public static class EmoRapBeatPolicy
{
    public const float GuitarMinimum = 40f, EmotionMinimum = 60f, BassMinimum = 60f;

    public static EmoRapBeatReview Evaluate(MusicFileData file)
    {
        var traits = ReadTraits(file);
        return new EmoRapBeatReview { guitar = Score(traits.guitar) >= GuitarMinimum,
            emotion = Score(traits.emotion) >= EmotionMinimum, bass = Score(traits.bass) >= BassMinimum };
    }

    public static EmoRapBeatTraits ReadTraits(MusicFileData file)
    {
        if (file == null || file.type == MusicFileType.Vocal || file.type == MusicFileType.Adlib)
            return new EmoRapBeatTraits();
        EmoRapBeatTraits traits;
        if (file.emoRapTraits != null)
        {
            traits = file.emoRapTraits.Clone();
        }
        else
        {
            // Conservative legacy support for authored tags; never inspect the name.
            traits = new EmoRapBeatTraits {
                guitar = HasTag(file, "guitar", "acoustic guitar",
                    "electric guitar", "吉他") ? 100f : 0f,
                emotion = HasTag(file, "emo", "emo rap", "emotional", "sad",
                    "情绪", "丧") ? 75f : Score(file.darkness),
                bass = Is808Source(file)
                    ? Mathf.Min(Score(file.aggression), Score(file.energy)) : 0f
            };
        }

        // The store's GUITAR TRAP classification is authored production data,
        // not a filename guess. Older Net Drop 01 and SFX renders already saved
        // a zeroed snapshot, so merge the catalog evidence at evaluation time.
        if (HasTag(file, "guitar_trap", "guitar trap", "guitar-trap"))
        {
            traits.guitar = Mathf.Max(traits.guitar, 100f);
            traits.emotion = Mathf.Max(traits.emotion, 68f);
        }
        return traits;
    }

    public static bool Is808Source(MusicFileData file)
        => HasTag(file, "808", "808 bass");

    private static bool HasTag(MusicFileData file, params string[] tags)
    {
        if (file.tags == null) return false;
        foreach (var tag in file.tags)
            foreach (var expected in tags)
                if (string.Equals(tag?.Trim(), expected, StringComparison.OrdinalIgnoreCase)) return true;
        return false;
    }

    private static float Score(float value) => float.IsNaN(value) || float.IsInfinity(value)
        ? 0f : Mathf.Clamp(value, 0f, 100f);

    public static EmoRapBeatTraits FromPattern(bool[,] pattern, int instrument,
        float emotion, float[] volumes, bool bassUnlocked, bool kickHas808)
    {
        var hits = new int[5];
        for (var track = 0; track < 5; track++)
        for (var step = 0; step < 16; step++)
            if (pattern[track, step]) hits[track]++;
        var melodyPresence = Mathf.Clamp01(hits[3] / 2f) * Mathf.Clamp01(volumes[3]);
        var bassPresence = bassUnlocked ? Mathf.Clamp01(hits[4] / 2f) * volumes[4] : 0f;
        if (kickHas808) bassPresence = Mathf.Max(bassPresence,
            Mathf.Clamp01(hits[0] / 2f) * volumes[0]);
        // Bass alone is not a hard beat: require audible kick and snare too.
        var drumPresence = Mathf.Min(Mathf.Clamp01(hits[0] / 2f) * volumes[0],
            Mathf.Clamp01(hits[1] / 2f) * volumes[1]);
        return new EmoRapBeatTraits {
            guitar = instrument == 3 ? 100f * melodyPresence : 0f,
            emotion = Score(emotion) * melodyPresence,
            bass = Score(80f * Mathf.Min(bassPresence, drumPresence))
        };
    }

    // Match render gains so a barely audible parent does not grant full credit.
    // Snapshot the result; deleting parents later must not change the verdict.
    public static EmoRapBeatTraits Inherit(IReadOnlyList<MusicFileData> files, MixAnalysisResult mix)
    {
        var result = new EmoRapBeatTraits();
        var strongest = 0f;
        for (var i = 0; i < files.Count; i++)
            if (BeatProductionScoringPolicy.IsInstrumental(files[i]))
                strongest = Mathf.Max(strongest, AudioMixProcessor.InputGain(files[i], mix, i));
        if (strongest <= 0f) return result;
        for (var i = 0; i < files.Count; i++)
        {
            var traits = ReadTraits(files[i]);
            var presence = Mathf.Clamp01(AudioMixProcessor.InputGain(files[i], mix, i) / strongest);
            result.guitar = Mathf.Max(result.guitar, Score(traits.guitar) * presence);
            result.emotion = Mathf.Max(result.emotion, Score(traits.emotion) * presence);
            result.bass = Mathf.Max(result.bass, Score(traits.bass) * presence);
        }
        return result;
    }
}
