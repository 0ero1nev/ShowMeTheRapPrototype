using System;
using System.Collections.Generic;

// New chord values are appended so existing serialized songs keep their IDs.
public enum ChordId
{
    Am, F, C, G, Dm, Em,
    E, D, Cmaj7, Am7, Fmaj7, Em7, B7
}
public enum MelodyStyleId { Sad, Happy, Dreamy, Hype }
public enum MelodyEndingType { Descending, BrightResolve, HighSuspended, RisingClimax }

[Serializable]
public struct MelodyNoteEvent
{
    public int step;
    public int noteIndex;
    public int octaveOffset;
    public int duration;
    public float velocity;

    public MelodyNoteEvent(int step, int noteIndex, int duration = 1,
        int octaveOffset = 0, float velocity = 1f)
    {
        this.step = step;
        this.noteIndex = noteIndex;
        this.octaveOffset = octaveOffset;
        this.duration = duration;
        this.velocity = velocity;
    }

    public int PitchValue => noteIndex + octaveOffset * 5;
}

[Serializable]
public struct PatternNote
{
    public int localStep;
    public int chordToneIndex;
    public int octaveOffset;
    public int duration;

    public PatternNote(int localStep, int chordToneIndex, int duration = 1,
        int octaveOffset = 0)
    {
        this.localStep = localStep;
        this.chordToneIndex = chordToneIndex;
        this.octaveOffset = octaveOffset;
        this.duration = duration;
    }
}

[Serializable]
public sealed class MelodyPattern
{
    public string id;
    public MelodyStyleId style;
    public string family;
    public PatternNote[] notes;

    public MelodyPattern(string id, MelodyStyleId style, string family,
        params PatternNote[] notes)
    {
        this.id = id;
        this.style = style;
        this.family = family ?? "";
        this.notes = notes ?? Array.Empty<PatternNote>();
    }

    public MelodyPattern(string id, params PatternNote[] notes)
        : this(id, MelodyStyleId.Sad, "legacy", notes) { }
}

[Serializable]
public sealed class MelodyStyleProfile
{
    public MelodyStyleId id;
    public int minNotes;
    public int maxNotes;
    public int minRegister;
    public int maxRegister;
    public float repeatChance;
    public float leapChance;
    public float syncopationChance;
    public float ascendingBias;
    public float descendingBias;
    public float longNoteChance;
    public float rootWeight;
    public float thirdWeight;
    public float fifthWeight;
    public float octaveWeight;
    public float minVelocity;
    public float maxVelocity;
    public MelodyEndingType endingType;
    public MelodyPattern[] patterns;
}

[Serializable]
public sealed class GeneratedMelody
{
    public List<MelodyNoteEvent> events = new List<MelodyNoteEvent>();
    public MelodyStyleId style;
    public string patternFamily = "";
    public string patternId = "";
    public int variationSeed;
}

[Serializable]
public sealed class ChordModeData
{
    public bool usedChordMode;
    public string instrumentId = "";
    public MelodyStyleId style;
    public ChordId[] progression = Array.Empty<ChordId>();
    public string patternFamily = "";
    public string patternId = "";
    public int variationSeed;

    public ChordModeData Clone()
    {
        return new ChordModeData
        {
            usedChordMode = usedChordMode,
            instrumentId = instrumentId,
            style = style,
            progression = progression == null
                ? Array.Empty<ChordId>()
                : (ChordId[])progression.Clone(),
            patternFamily = patternFamily,
            patternId = patternId,
            variationSeed = variationSeed
        };
    }
}

/// <summary>
/// Creates a style-aware draft for the existing five-lane Melody system.
/// Style controls musical motion; the progression only supplies chord tones.
/// </summary>
public sealed class ChordMelodyGenerator
{
    private static PatternNote N(int step, int tone, int duration = 1,
        int octave = 0) => new PatternNote(step, tone, duration, octave);

    private static readonly MelodyPattern[] sadPatterns =
    {
        new MelodyPattern("Sad_01", MelodyStyleId.Sad, "fall", N(0, 2, 3), N(3, 1)),
        new MelodyPattern("Sad_02", MelodyStyleId.Sad, "fall", N(0, 3, 2), N(2, 1, 2)),
        new MelodyPattern("Sad_03", MelodyStyleId.Sad, "space", N(1, 2, 3)),
        new MelodyPattern("Sad_04", MelodyStyleId.Sad, "answer", N(0, 2, 2), N(3, 0)),
        new MelodyPattern("Sad_05", MelodyStyleId.Sad, "space", N(0, 1, 4)),
        new MelodyPattern("Sad_06", MelodyStyleId.Sad, "answer", N(0, 2, 3), N(3, 0)),
        new MelodyPattern("Sad_07", MelodyStyleId.Sad, "fall", N(1, 3, 2), N(3, 1)),
        new MelodyPattern("Sad_08", MelodyStyleId.Sad, "cadence", N(0, 2, 2), N(2, 0, 2))
    };

    private static readonly MelodyPattern[] happyPatterns =
    {
        new MelodyPattern("Happy_01", MelodyStyleId.Happy, "bounce", N(0, 0), N(2, 1, 2)),
        new MelodyPattern("Happy_02", MelodyStyleId.Happy, "bounce", N(0, 1), N(1, 2), N(3, 3)),
        new MelodyPattern("Happy_03", MelodyStyleId.Happy, "skip", N(0, 0), N(2, 2)),
        new MelodyPattern("Happy_04", MelodyStyleId.Happy, "skip", N(0, 1, 2), N(3, 2)),
        new MelodyPattern("Happy_05", MelodyStyleId.Happy, "sunny", N(0, 0), N(1, 1), N(3, 2)),
        new MelodyPattern("Happy_06", MelodyStyleId.Happy, "sunny", N(0, 2), N(2, 1, 2)),
        new MelodyPattern("Happy_07", MelodyStyleId.Happy, "bounce", N(0, 1), N(2, 2), N(3, 3)),
        new MelodyPattern("Happy_08", MelodyStyleId.Happy, "resolve", N(0, 2), N(2, 1), N(3, 3, 1, 1))
    };

    private static readonly MelodyPattern[] dreamyPatterns =
    {
        new MelodyPattern("Dreamy_01", MelodyStyleId.Dreamy, "float", N(1, 1, 2, 1), N(3, 2, 1, 1)),
        new MelodyPattern("Dreamy_02", MelodyStyleId.Dreamy, "sparkle", N(0, 2, 1, 1), N(2, 4, 2, 1)),
        new MelodyPattern("Dreamy_03", MelodyStyleId.Dreamy, "drift", N(1, 4, 1, 1), N(2, 1, 2, 0)),
        new MelodyPattern("Dreamy_04", MelodyStyleId.Dreamy, "float", N(0, 1, 2, 1), N(3, 4, 1, 1)),
        new MelodyPattern("Dreamy_05", MelodyStyleId.Dreamy, "sparkle", N(1, 2, 1, 0), N(2, 4, 1, 1), N(3, 1, 1, 1)),
        new MelodyPattern("Dreamy_06", MelodyStyleId.Dreamy, "drift", N(0, 4, 1, 1), N(2, 1, 2, 1)),
        new MelodyPattern("Dreamy_07", MelodyStyleId.Dreamy, "float", N(1, 1, 1, 1), N(3, 3, 1, 1)),
        new MelodyPattern("Dreamy_08", MelodyStyleId.Dreamy, "suspend", N(0, 2, 1, 1), N(2, 4, 2, 1))
    };

    private static readonly MelodyPattern[] hypePatterns =
    {
        new MelodyPattern("Hype_01", MelodyStyleId.Hype, "drive", N(0, 0), N(1, 2), N(3, 3)),
        new MelodyPattern("Hype_02", MelodyStyleId.Hype, "drive", N(0, 0), N(2, 2), N(3, 3)),
        new MelodyPattern("Hype_03", MelodyStyleId.Hype, "bounce", N(0, 2), N(1, 0), N(2, 2)),
        new MelodyPattern("Hype_04", MelodyStyleId.Hype, "bounce", N(0, 0), N(1, 2), N(2, 3)),
        new MelodyPattern("Hype_05", MelodyStyleId.Hype, "rush", N(0, 0), N(2, 2), N(3, 3)),
        new MelodyPattern("Hype_06", MelodyStyleId.Hype, "rush", N(0, 2), N(1, 3), N(3, 0)),
        new MelodyPattern("Hype_07", MelodyStyleId.Hype, "drive", N(0, 0), N(1, 2), N(2, 3)),
        new MelodyPattern("Hype_08", MelodyStyleId.Hype, "climax", N(0, 0), N(1, 2), N(3, 3, 1, 1))
    };

    private static readonly MelodyPattern[] patterns = CombinePatterns();
    private static readonly MelodyStyleProfile[] profiles =
    {
        Profile(MelodyStyleId.Sad, 5, 8, 0, 0, .15f, .10f, .10f,
            .20f, .70f, .70f, 1f, .9f, .45f, .1f, .45f, .70f,
            MelodyEndingType.Descending, sadPatterns),
        Profile(MelodyStyleId.Happy, 8, 11, 0, 1, .20f, .20f, .30f,
            .55f, .15f, .20f, 1f, 1f, .85f, .65f, .60f, .85f,
            MelodyEndingType.BrightResolve, happyPatterns),
        Profile(MelodyStyleId.Dreamy, 8, 12, 0, 1, .10f, .55f, .65f,
            .45f, .30f, .45f, .2f, 1f, 1f, .9f, .35f, .65f,
            MelodyEndingType.HighSuspended, dreamyPatterns),
        Profile(MelodyStyleId.Hype, 10, 14, 0, 1, .35f, .25f, .45f,
            .70f, .15f, .05f, 1f, .35f, 1f, .9f, .70f, 1f,
            MelodyEndingType.RisingClimax, hypePatterns)
    };

    // Root / third / fifth / octave / upper third mapped to safe UI lanes.
    private static readonly int[][] chordNoteMap =
    {
        new[] { 4, 0, 1, 4, 0 }, new[] { 2, 4, 0, 2, 4 },
        new[] { 0, 1, 3, 0, 1 }, new[] { 3, 4, 1, 3, 4 },
        new[] { 1, 2, 4, 1, 2 }, new[] { 1, 3, 4, 1, 3 },
        new[] { 1, 3, 0, 1, 3 }, new[] { 1, 3, 4, 1, 3 },
        new[] { 0, 1, 3, 4, 0 }, new[] { 4, 0, 1, 3, 4 },
        new[] { 2, 4, 0, 1, 2 }, new[] { 1, 3, 4, 0, 1 },
        new[] { 4, 1, 3, 0, 4 }
    };

    public static IReadOnlyList<MelodyPattern> Patterns => patterns;
    public static IReadOnlyList<MelodyStyleProfile> Profiles => profiles;

    public static MelodyStyleProfile GetProfile(MelodyStyleId style)
    {
        var index = (int)style;
        return profiles[index >= 0 && index < profiles.Length ? index : 0];
    }

    public static IReadOnlyList<MelodyPattern> GetPatterns(
        MelodyStyleId style) => GetProfile(style).patterns;

    public GeneratedMelody Generate(ChordId[] progression,
        MelodyStyleId style, MelodyPattern pattern, int variationSeed)
    {
        Validate(progression, pattern);
        var profile = GetProfile(style);
        var pool = profile.patterns;
        var basePattern = IndexOfPattern(pool, pattern);
        var result = new GeneratedMelody
        {
            style = style, patternId = pool[basePattern].id,
            patternFamily = pool[basePattern].family,
            variationSeed = variationSeed
        };
        var random = new Random(variationSeed ^ ((int)style + 1) * 7919);
        var structure = StructureFor(style);
        for (var bar = 0; bar < 4; bar++)
        {
            var selected = pool[PositiveModulo(
                basePattern + structure[bar], pool.Length)];
            AppendBar(result.events, progression[bar], selected, profile,
                bar, random);
        }
        ApplyRequiredEnding(result.events, progression[3], profile, random);
        if (style == MelodyStyleId.Dreamy)
            EnforceDreamyLeaps(result.events);
        if (style == MelodyStyleId.Hype) ThinFirstHalfForHype(result.events);
        EnforceProfileNoteCount(result.events, profile);
        return result;
    }

    public GeneratedMelody Generate(ChordId[] progression,
        MelodyStyleId style, int variationSeed)
    {
        var pool = GetProfile(style).patterns;
        return Generate(progression, style,
            pool[PositiveModulo(variationSeed, pool.Length)], variationSeed);
    }

    public GeneratedMelody Generate(ChordId[] progression,
        MelodyPattern pattern, int variationSeed) => Generate(
        progression, pattern == null ? MelodyStyleId.Sad : pattern.style,
        pattern, variationSeed);

    public GeneratedMelody Generate(ChordId[] progression, int variationSeed)
        => Generate(progression, MelodyStyleId.Sad, variationSeed);

    public static int ResolveChordTone(ChordId chord, int tone)
    {
        var chordIndex = (int)chord;
        if (chordIndex < 0 || chordIndex >= chordNoteMap.Length)
            chordIndex = (int)ChordId.Am;
        return chordNoteMap[chordIndex][PositiveModulo(tone, 5)];
    }

    private static void AppendBar(List<MelodyNoteEvent> output,
        ChordId chord, MelodyPattern pattern, MelodyStyleProfile profile,
        int bar, Random random)
    {
        foreach (var source in pattern.notes)
        {
            if (source.localStep < 0 || source.localStep > 3) continue;
            var octave = source.octaveOffset;
            if (profile.id == MelodyStyleId.Dreamy && octave == 0 &&
                     random.NextDouble() < profile.leapChance) octave = 1;
            else if (profile.id == MelodyStyleId.Hype && bar >= 2 &&
                     source.chordToneIndex >= 2) octave = 1;
            octave = Math.Max(profile.minRegister,
                Math.Min(profile.maxRegister, octave));

            var duration = source.duration;
            if (profile.id == MelodyStyleId.Sad && duration < 2 &&
                random.NextDouble() < profile.longNoteChance) duration = 2;
            if (profile.id == MelodyStyleId.Happy) duration = Math.Min(2, duration);
            if (profile.id == MelodyStyleId.Hype) duration = 1;
            duration = Math.Max(1, Math.Min(duration, 4 - source.localStep));
            var velocity = Lerp(profile.minVelocity, profile.maxVelocity,
                (float)random.NextDouble());
            if (profile.id == MelodyStyleId.Hype && source.localStep == 0)
                velocity = Math.Min(1f, velocity + .08f);
            output.Add(new MelodyNoteEvent(bar * 4 + source.localStep,
                ResolveChordTone(chord, source.chordToneIndex), duration,
                octave, velocity));
        }
    }

    private static void ApplyRequiredEnding(List<MelodyNoteEvent> notes,
        ChordId chord, MelodyStyleProfile profile, Random random)
    {
        notes.RemoveAll(note => note.step >= 12);
        var low = LowestChordLane(chord);
        var high = HighestChordLane(chord);
        var middle = MiddleChordLane(chord);
        if (profile.endingType == MelodyEndingType.Descending)
        {
            notes.Add(Event(12, high, 3, 0, profile, random));
            notes.Add(Event(15, low, 1, 0, profile, random));
        }
        else if (profile.endingType == MelodyEndingType.BrightResolve)
        {
            var root = ResolveChordTone(chord, 0);
            notes.Add(Event(12, middle, 1, 0, profile, random));
            notes.Add(Event(14, high, 1, 0, profile, random));
            notes.Add(Event(15, root, 1, 1, profile, random));
        }
        else if (profile.endingType == MelodyEndingType.HighSuspended)
        {
            notes.Add(Event(12, low, 1, 1, profile, random));
            notes.Add(Event(14, high, 1, 0, profile, random));
            notes.Add(Event(15, middle, 1, 1, profile, random));
        }
        else
        {
            notes.Add(Event(12, low, 1, 0, profile, random));
            notes.Add(Event(13, middle, 1, 0, profile, random));
            notes.Add(Event(14, high, 1, 0, profile, random));
            notes.Add(Event(15, high, 1, 1, profile, random));
        }
    }

    private static MelodyNoteEvent Event(int step, int lane, int duration,
        int octave, MelodyStyleProfile profile, Random random) =>
        new MelodyNoteEvent(step, lane, duration, octave,
            Lerp(profile.minVelocity, profile.maxVelocity,
                (float)random.NextDouble()));

    private static void ThinFirstHalfForHype(List<MelodyNoteEvent> notes)
    {
        for (var index = notes.Count - 1; index >= 0; index--)
        {
            if (notes[index].step >= 4) continue;
            notes.RemoveAt(index);
            return;
        }
    }

    private static void EnforceDreamyLeaps(List<MelodyNoteEvent> notes)
    {
        // Guarantee two audible register jumps instead of trusting a random
        // octave roll that can accidentally make Dreamy sound stepwise.
        if (notes.Count < 4) return;
        var first = notes[0];
        first.octaveOffset = 0;
        notes[0] = first;
        var second = notes[1];
        second.octaveOffset = 1;
        notes[1] = second;
        var third = notes[2];
        third.octaveOffset = 0;
        notes[2] = third;
        var fourth = notes[3];
        fourth.octaveOffset = 1;
        notes[3] = fourth;
    }

    private static void EnforceProfileNoteCount(List<MelodyNoteEvent> notes,
        MelodyStyleProfile profile)
    {
        while (notes.Count > profile.maxNotes)
        {
            var removable = -1;
            for (var index = notes.Count - 1; index >= 0; index--)
            {
                if (notes[index].step >= 12) continue;
                removable = index;
                break;
            }
            if (removable < 0) break;
            notes.RemoveAt(removable);
        }
    }

    private static int[] StructureFor(MelodyStyleId style)
    {
        if (style == MelodyStyleId.Happy) return new[] { 0, 2, 1, 7 };
        if (style == MelodyStyleId.Dreamy) return new[] { 0, 2, 1, 7 };
        return new[] { 0, 1, 3, 7 };
    }

    private static int LowestChordLane(ChordId chord)
    {
        var answer = 4;
        for (var tone = 0; tone < 5; tone++)
            answer = Math.Min(answer, ResolveChordTone(chord, tone));
        return answer;
    }

    private static int HighestChordLane(ChordId chord)
    {
        var answer = 0;
        for (var tone = 0; tone < 5; tone++)
            answer = Math.Max(answer, ResolveChordTone(chord, tone));
        return answer;
    }

    private static int MiddleChordLane(ChordId chord)
    {
        var low = LowestChordLane(chord);
        var high = HighestChordLane(chord);
        var best = low;
        var distance = int.MaxValue;
        for (var tone = 0; tone < 5; tone++)
        {
            var lane = ResolveChordTone(chord, tone);
            var next = Math.Abs(lane * 2 - low - high);
            if (next >= distance) continue;
            distance = next;
            best = lane;
        }
        return best;
    }

    private static int IndexOfPattern(MelodyPattern[] pool,
        MelodyPattern pattern)
    {
        for (var index = 0; index < pool.Length; index++)
            if (ReferenceEquals(pool[index], pattern) ||
                string.Equals(pool[index].id, pattern.id,
                    StringComparison.Ordinal)) return index;
        return 0;
    }

    private static void Validate(ChordId[] progression, MelodyPattern pattern)
    {
        if (progression == null || progression.Length != 4)
            throw new ArgumentException(
                "Chord Mode requires exactly four chords.",
                nameof(progression));
        if (pattern == null) throw new ArgumentNullException(nameof(pattern));
    }

    private static MelodyStyleProfile Profile(MelodyStyleId id,
        int minNotes, int maxNotes, int minRegister, int maxRegister,
        float repeat, float leap, float syncopation, float ascending,
        float descending, float longNote, float root, float third,
        float fifth, float octave, float minVelocity, float maxVelocity,
        MelodyEndingType ending, MelodyPattern[] pool) =>
        new MelodyStyleProfile
        {
            id = id, minNotes = minNotes, maxNotes = maxNotes,
            minRegister = minRegister, maxRegister = maxRegister,
            repeatChance = repeat, leapChance = leap,
            syncopationChance = syncopation, ascendingBias = ascending,
            descendingBias = descending, longNoteChance = longNote,
            rootWeight = root, thirdWeight = third, fifthWeight = fifth,
            octaveWeight = octave, minVelocity = minVelocity,
            maxVelocity = maxVelocity, endingType = ending, patterns = pool
        };

    private static MelodyPattern[] CombinePatterns()
    {
        var combined = new MelodyPattern[32];
        Array.Copy(sadPatterns, 0, combined, 0, 8);
        Array.Copy(happyPatterns, 0, combined, 8, 8);
        Array.Copy(dreamyPatterns, 0, combined, 16, 8);
        Array.Copy(hypePatterns, 0, combined, 24, 8);
        return combined;
    }

    private static float Lerp(float from, float to, float amount) =>
        from + (to - from) * amount;

    private static int PositiveModulo(int value, int length)
    {
        var result = value % length;
        return result < 0 ? result + length : result;
    }
}
