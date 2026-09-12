using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

public enum MusicFileType
{
    Beat,
    Vocal,
    Adlib,
    Melody,
    SFX,
    Sample,
    FullMix,
    Instrument,
    FX
}

public enum MixArchetype
{
    Clean,
    Internet,
    Chaotic
}

public enum GeneType
{
    Rhythm,
    Bass,
    Vocal,
    Mood,
    Style,
    Texture,
    Tempo,
    Energy
}

[Serializable]
public sealed class AudioGene
{
    public string sourceId;
    public string geneId;
    public GeneType type;
    public float dominance;
    public float survival;
    public int age;
    public List<string> tags = new List<string>();

    public AudioGene Clone()
    {
        return new AudioGene
        {
            sourceId = sourceId,
            geneId = geneId,
            type = type,
            dominance = dominance,
            survival = survival,
            age = age,
            tags = tags == null ? new List<string>() : new List<string>(tags)
        };
    }
}

[Serializable]
public sealed class MusicFileData
{
    public string id;
    public string displayName;
    public MusicFileType type;
    public string audioPath;
    public float bpm;
    public string key;
    public float energy;
    public float chaos;
    public float darkness;
    public float cuteness;
    public float aggression;
    public float weirdness;
    public float vocalDensity;
    public List<string> tags = new List<string>();
    public int generation;
    public List<AudioGene> genes = new List<AudioGene>();
    public MusicDNA musicDNA = new MusicDNA();
    // Vocal DNA is deliberately decomposed so authored store vocals and
    // player performances travel through the same song-DNA pipeline.
    public MusicDNA audioDNA = new MusicDNA();
    public MusicDNA performanceDNA = new MusicDNA();
    public MusicDNA lyricsDNA = new MusicDNA();
    public MusicDNA mixDNA = new MusicDNA();
    public MusicDNA evaluationDNA = new MusicDNA();
    public List<MixHistoryEvent> mixHistory = new List<MixHistoryEvent>();
    public SongEvaluationResult evaluationResult;
    public int psychedelicFxLevel;
    public List<PsychedelicFxEvent> psychedelicFxEvents = new List<PsychedelicFxEvent>();
    // Explicit task provenance and the deterministic release-time FX plan.
    // A None plan is saved too, preventing a reload from rerolling the chance.
    public bool drugTaskSong;
    public DrugFxData drugFx;
    public SongAlteredStateData alteredStateData;
    // A completed master gets exactly one discovery roll. Persisting both the
    // resolved flag and outcome prevents reload/re-entry paths from rerolling.
    public bool alteredExclusiveSfxDiscoveryRolled;
    public string alteredExclusiveSfxDiscoveredId;
    public List<string> parentIds = new List<string>();
    // Render-time ancestry snapshot. Unlike parentIds, this survives removal
    // of an intermediate mix from the user's limited-capacity library.
    public List<string> sourceFileIds = new List<string>();
    // Authored one-shot placements made in the standalone SFX Sampler.  The
    // recipe stays with the rendered master so saves, remixes and release
    // checks can distinguish a real timeline arrangement from a plain mix.
    public List<SfxPlacementData> sfxPlacements =
        new List<SfxPlacementData>();
    // SFX ownership/catalog provenance. Legacy store SFX deserialize to the
    // Store enum default; altered discoveries always carry an explicit ID.
    public string sfxDefinitionId;
    public SfxSource sfxSource;
    public SfxRarity sfxRarity;
    public float mixQuality;
    public MixArchetype mixArchetype;
    // The four player-facing Voice FX macros and their resolved legacy DSP
    // snapshot. Null means the file predates the macro UI or used no Voice FX.
    public VoiceFxRenderSettings voiceFx;
    // Publication belongs to this rendered master ID, not its name or parents.
    // A fresh render starts unpublished; renaming/saving does not clear it.
    public bool hasBeenReleased;
    // Independent instrumental-production report. Vocal and adlib files are
    // never inputs to this score; null marks a legacy file that needs lineage
    // backfill before release.
    public BeatProductionScoreData beatProduction;
    // Optional raw authoring evidence for v3 Beat scoring. Store and legacy
    // audio may not have it, in which case the scorer falls back to onsets.
    // A flat event list is used because Unity's serializer does not support
    // multidimensional arrays.
    public BeatPatternData beatPattern;
    // Optional authoring provenance. Playback always uses the rendered clip
    // and ordinary Melody events, so old files and future generator changes
    // cannot alter an already-saved song.
    public ChordModeData chordModeData;
    // Offline analysis for authored/library vocals. This is intentionally
    // separate from MusicVocalEvidence: it describes the supplied audio asset,
    // never a player's microphone performance.
    public VocalProductionScoreData vocalProduction;
    // Render-time brief evidence, independent of technical production quality.
    // Null means legacy/unknown; an explicit zero must not acquire seed traits.
    public EmoRapBeatTraits emoRapTraits;
    // Null is a legacy master; an empty snapshot is a known instrumental.
    // Individual takes survive remixes, parent deletion and late transcription.
    public MusicVocalEvidence vocalEvidence;
    // A vocal's actual local transcript travels with the project file and is
    // inherited by its mixed master. It is used only for task relevance.
    public string lyricTranscript;
    public string lyricDraft;
    public int lyricTaskIndex = -1;
    // Calculated once from the completed lyric draft.  Release scoring must
    // not replace this with a guided-mode or microphone transcript score.
    public int lyricTaskRelevanceScore = -1;

    // Optional for legacy saves. The complete recipe survives parent deletion;
    // its PNG lives under the same local music-library directory.
    public AlbumCoverData albumCover;

    // Optional source board for a Beat rendered by STITCH MODE. Normal mixing
    // still sees only this file's final Beat AudioClip; the compact recipe is
    // retained solely for save migration and recovery of a missing WAV cache.
    public StitchProjectData stitchProject;

    // Generated once at the publication boundary. Store the recursive comment
    // tree as JSON so Unity's native MonoBehaviour serializer does not expand
    // CommentEntry.replies to its depth limit during domain reload.
    public string reactionProfileJson;
    [NonSerialized] public ReleaseReactionProfile reactionProfile;

    public void CaptureReactionProfile()
    {
        if (reactionProfile != null)
            reactionProfileJson = JsonUtility.ToJson(reactionProfile);
    }

    public void RestoreReactionProfile()
    {
        reactionProfile = null;
        if (string.IsNullOrWhiteSpace(reactionProfileJson)) return;
        try
        {
            reactionProfile = JsonUtility.FromJson<ReleaseReactionProfile>(
                reactionProfileJson);
        }
        catch (Exception exception)
        {
            Debug.LogWarning("Release reaction profile could not be restored: " +
                             exception.Message);
        }
    }

    [NonSerialized] public AudioClip clip;
    // Transient render control for pitch-sensitive generated material. This
    // is never persisted and therefore cannot alter legacy library records.
    [NonSerialized] public bool preserveRenderPitch;
}

[Serializable]
public sealed class SfxPlacementData
{
    public string sfxFileId;
    public float timeNormalized;
    public float gain = .72f;

    public SfxPlacementData Clone()
    {
        return new SfxPlacementData
        {
            sfxFileId = sfxFileId,
            timeNormalized = timeNormalized,
            gain = gain
        };
    }
}

[Serializable]
public sealed class BeatProductionScoreData
{
    public int version;
    public int rhythm;
    public int patternStructure;
    public int compatibility;
    public int arrangement;
    public int soundDesign;
    public int technical;
    public int total;
    public int instrumentalSourceCount;
    // Diagnostic-only v3 evidence. It is saved for QA and score migration but
    // is deliberately not presented as another player-facing sub-score.
    public float randomnessScore;
    public bool usedPatternEvents;

    public BeatProductionScoreData Clone()
    {
        return new BeatProductionScoreData
        {
            version = version,
            rhythm = rhythm,
            patternStructure = patternStructure,
            compatibility = compatibility,
            arrangement = arrangement,
            soundDesign = soundDesign,
            technical = technical,
            total = total,
            instrumentalSourceCount = instrumentalSourceCount,
            randomnessScore = randomnessScore,
            usedPatternEvents = usedPatternEvents
        };
    }
}

[Serializable]
public sealed class BeatPatternEventData
{
    public int bar;
    public int step;
    // 0 Kick, 1 Snare, 2 Hi-hat, 3 Melody, 4 Bass. Additional tracks are
    // accepted and treated as auxiliary rhythmic layers.
    public int track;
    public float velocity = 1f;

    public BeatPatternEventData Clone()
    {
        return new BeatPatternEventData
        {
            bar = bar,
            step = step,
            track = track,
            velocity = velocity
        };
    }
}

[Serializable]
public sealed class BeatPatternData
{
    public int version = 1;
    public int stepsPerBar = 16;
    public int barCount = 4;
    public int trackCount = 5;
    public List<BeatPatternEventData> events =
        new List<BeatPatternEventData>();

    public BeatPatternData Clone()
    {
        var clone = new BeatPatternData
        {
            version = version,
            stepsPerBar = stepsPerBar,
            barCount = barCount,
            trackCount = trackCount,
            events = new List<BeatPatternEventData>()
        };
        if (events != null)
            foreach (var item in events)
                if (item != null) clone.events.Add(item.Clone());
        return clone;
    }
}

[Serializable]
public sealed class VocalProductionScoreData
{
    public int rhythm;
    public int technical;
    public int energy;
    public int pitch;
    public int content;
    public int beatFit;
    public int total;
    public int vocalSourceCount;

    public VocalProductionScoreData Clone()
    {
        return new VocalProductionScoreData
        {
            rhythm = rhythm,
            technical = technical,
            energy = energy,
            pitch = pitch,
            content = content,
            beatFit = beatFit,
            total = total,
            vocalSourceCount = vocalSourceCount
        };
    }
}

[Serializable]
public sealed class MusicFileLibraryData
{
    public List<MusicFileData> files = new List<MusicFileData>();
}

public sealed class MixAnalysisResult
{
    public float compatibility;
    public float chaos;
    public float energy;
    public float quality;
    public bool accidentalBanger;
    public MixArchetype archetype;
    public int anchorIndex;
    public int generation;
    public string fileName;
    public readonly List<AudioGene> genes = new List<AudioGene>();
    public readonly List<string> parentIds = new List<string>();
    public readonly List<float> inputInfluences = new List<float>();
    public readonly List<string> dominantGeneIds = new List<string>();
    public readonly List<string> resultTags = new List<string>();
    public readonly List<string> effects = new List<string>();
    public MusicDNA musicDNA = new MusicDNA();
    public MusicDNA mixDNA = new MusicDNA();
    public readonly List<MixHistoryEvent> mixHistory = new List<MixHistoryEvent>();
}

public sealed class MixRecipeDefinition
{
    public string recipeId;
    public MixArchetype archetype;
    public float minChaos;
    public float maxChaos;
    public float minCompatibility;
    public float maxCompatibility;
    public bool requiresInternetTag;
    public int priority;
    public string[] resultTags;
    public string[] baseEffects;
}

public static class MixRecipeCatalog
{
    private static readonly MixRecipeDefinition[] Recipes =
    {
        new MixRecipeDefinition
        {
            recipeId = "chaotic_anchor_01",
            archetype = MixArchetype.Chaotic,
            minChaos = 65f, maxChaos = 100f,
            minCompatibility = 0f, maxCompatibility = 100f,
            priority = 30,
            resultTags = new[] { "CHAOTIC", "OVERCOOKED", "UNSTABLE" },
            baseEffects = new[] { "DISTORTION", "RANDOM PAN", "STUTTER" }
        },
        new MixRecipeDefinition
        {
            recipeId = "internet_tagged_01",
            archetype = MixArchetype.Internet,
            minChaos = 35f, maxChaos = 65f,
            minCompatibility = 0f, maxCompatibility = 100f,
            requiresInternetTag = true,
            priority = 25,
            resultTags = new[] { "GLITCHY", "INTERNET", "WEIRDLY GOOD" },
            baseEffects = new[] { "HARD COMPRESSION" }
        },
        new MixRecipeDefinition
        {
            recipeId = "internet_overload_01",
            archetype = MixArchetype.Internet,
            minChaos = 50f, maxChaos = 65f,
            minCompatibility = 0f, maxCompatibility = 100f,
            priority = 20,
            resultTags = new[] { "GLITCHY", "INTERNET", "WEIRDLY GOOD" },
            baseEffects = new[] { "HARD COMPRESSION" }
        },
        new MixRecipeDefinition
        {
            recipeId = "clean_auto_01",
            archetype = MixArchetype.Clean,
            minChaos = 0f, maxChaos = 100f,
            minCompatibility = 0f, maxCompatibility = 100f,
            priority = 0,
            resultTags = new[] { "CLEAN", "LOUD", "COHERENT" },
            baseEffects = new[] { "AUTO LEVEL", "LIGHT COMPRESSION", "LIMITER" }
        }
    };

    public static MixRecipeDefinition Select(float compatibility, float chaos,
        bool hasInternetTag)
    {
        MixRecipeDefinition selected = null;
        foreach (var recipe in Recipes)
        {
            if (chaos < recipe.minChaos || chaos > recipe.maxChaos ||
                compatibility < recipe.minCompatibility ||
                compatibility > recipe.maxCompatibility ||
                recipe.requiresInternetTag && !hasInternetTag)
                continue;
            if (selected == null || recipe.priority > selected.priority)
                selected = recipe;
        }
        return selected ?? Recipes[Recipes.Length - 1];
    }
}

public static class MixAlchemyPolicy
{
    private static readonly string[] InternetTags =
        { "anime", "cute", "glitch", "hyperpop", "internet", "meme" };

    public static MixAnalysisResult Analyze(
        IReadOnlyList<MusicFileData> files, int variationSeed)
    {
        if (files == null || files.Count < 1)
            throw new ArgumentException("Mixer requires at least one file.");
        var genetics = MixGeneticsSystem.Resolve(files);

        var beatCount = 0;
        var vocalCount = 0;
        var adlibCount = 0;
        var fullMixCount = 0;
        var chaosTotal = 0f;
        var energyTotal = 0f;
        var energyWeight = 0f;
        var maximumGeneration = 0;
        var hasInternetTag = false;
        var bpmConflict = 0f;
        var compatibility = 50f;

        for (var index = 0; index < files.Count; index++)
        {
            var file = files[index];
            if (file == null) continue;
            switch (file.type)
            {
                case MusicFileType.Beat: beatCount++; break;
                case MusicFileType.Vocal: vocalCount++; break;
                case MusicFileType.Adlib: adlibCount++; break;
                case MusicFileType.FullMix: fullMixCount++; break;
            }

            maximumGeneration = Mathf.Max(maximumGeneration, file.generation);
            chaosTotal += file.chaos;
            var weight = EnergyWeight(file.type);
            energyTotal += file.energy * weight;
            energyWeight += weight;
            if (HasAnyTag(file, InternetTags)) hasInternetTag = true;

            for (var other = index + 1; other < files.Count; other++)
            {
                var second = files[other];
                if (second == null || file.bpm <= 0f || second.bpm <= 0f)
                    continue;
                var difference = Mathf.Abs(file.bpm - second.bpm);
                if (difference <= 3f) compatibility += 20f;
                else if (difference <= 10f) compatibility += 10f;
                else if (difference > 20f)
                {
                    compatibility -= 15f;
                    bpmConflict += Mathf.Min(20f, 5f + (difference - 20f) * .5f);
                }
            }
        }

        if (beatCount == 1 && vocalCount == 1 && adlibCount == 0)
            compatibility += 20f;
        if (beatCount == 1 && vocalCount >= 1 && adlibCount >= 1)
            compatibility += 25f;
        if (beatCount >= 3) compatibility -= 20f;
        if (vocalCount >= 3) compatibility -= 15f;

        var chaos = chaosTotal / Mathf.Max(1, files.Count);
        chaos += Mathf.Max(0, vocalCount - 1) * 8f;
        chaos += Mathf.Max(0, beatCount - 1) * 12f;
        if (hasInternetTag) chaos += 10f;
        chaos += bpmConflict;
        chaos += Mathf.Max(0, files.Count - 4) * 7f;
        for (var index = 0; index < files.Count; index++)
            if (files[index] != null && files[index].type == MusicFileType.FullMix)
                chaos += 10f * Mathf.Max(1, files[index].generation);

        compatibility = Mathf.Clamp(compatibility, 0f, 100f);
        chaos = Mathf.Clamp(chaos, 0f, 100f);
        var energy = Mathf.Clamp(energyTotal / Mathf.Max(.01f, energyWeight),
            0f, 100f);

        var internetGene = MixGeneticsSystem.Dominance(genetics.genes,
            "anime", "cute", "glitch", "hyperpop", "internet");
        var aggressiveGene = MixGeneticsSystem.Dominance(genetics.genes,
            "aggressive", "distortion");
        if (internetGene >= 8f)
        {
            hasInternetTag = true;
            chaos = Mathf.Max(chaos, Mathf.Lerp(36f, 58f,
                Mathf.Clamp01(internetGene / 35f)));
        }
        chaos = Mathf.Clamp(chaos + aggressiveGene * .18f, 0f, 100f);
        energy = Mathf.Clamp(energy + aggressiveGene * .22f, 0f, 100f);
        var recipe = MixRecipeCatalog.Select(compatibility, chaos,
            hasInternetTag);
        var archetype = recipe.archetype;

        var random = new System.Random(variationSeed);
        var interestingness = Mathf.Clamp(100f - Mathf.Abs(chaos - 62f) * 1.25f +
            (float)(random.NextDouble() * 24d - 12d), 0f, 100f);
        var execution = archetype == MixArchetype.Clean
            ? 82f : archetype == MixArchetype.Internet ? 72f : 58f;
        execution += (float)(random.NextDouble() * 18d - 9d);
        var quality = Mathf.Clamp(compatibility * .45f + execution * .25f +
            interestingness * .30f, 0f, 100f);
        var accidentalBanger = compatibility < 50f && chaos > 55f &&
                               interestingness > 82f && quality > 68f;

        var result = new MixAnalysisResult
        {
            compatibility = compatibility,
            chaos = chaos,
            energy = energy,
            quality = quality,
            accidentalBanger = accidentalBanger,
            archetype = archetype,
            anchorIndex = FindAnchor(files),
            generation = maximumGeneration + 1
        };
        result.genes.AddRange(genetics.genes.Select(gene => gene.Clone()));
        result.parentIds.AddRange(genetics.parentIds);
        result.inputInfluences.AddRange(genetics.inputInfluences);
        result.dominantGeneIds.AddRange(genetics.dominantGeneIds);
        BuildRecipe(result, recipe, random, hasInternetTag);
        ApplyGeneRecipe(result);
        result.musicDNA = MusicDNASystem.Combine(files, genetics.inputInfluences);
        foreach (var effect in result.effects)
            result.mixHistory.Add(MusicDNASystem.Effect(effect));
        result.musicDNA = MusicDNASystem.ApplyMixHistory(result.musicDNA,
            result.mixHistory, out result.mixDNA);
        result.fileName = BuildFileName(result, random);
        return result;
    }

    private static float EnergyWeight(MusicFileType type)
    {
        switch (type)
        {
            case MusicFileType.Beat: return 1.5f;
            case MusicFileType.Vocal: return 1f;
            case MusicFileType.Adlib: return .7f;
            case MusicFileType.SFX: return .5f;
            default: return .9f;
        }
    }

    private static int FindAnchor(IReadOnlyList<MusicFileData> files)
    {
        var order = new[]
        {
            MusicFileType.Beat, MusicFileType.FullMix,
            MusicFileType.Melody, MusicFileType.Vocal
        };
        foreach (var type in order)
            for (var index = 0; index < files.Count; index++)
                if (files[index] != null && files[index].type == type)
                    return index;
        return 0;
    }

    private static bool HasAnyTag(MusicFileData file, string[] candidates)
    {
        if (file.tags == null) return false;
        foreach (var tag in file.tags)
            foreach (var candidate in candidates)
                if (string.Equals(tag, candidate,
                        StringComparison.OrdinalIgnoreCase))
                    return true;
        return false;
    }

    private static void BuildRecipe(MixAnalysisResult result,
        MixRecipeDefinition recipe, System.Random random, bool hasInternetTag)
    {
        result.resultTags.AddRange(recipe.resultTags);
        result.effects.AddRange(recipe.baseEffects);
        switch (result.archetype)
        {
            case MixArchetype.Clean:
                if (random.NextDouble() < .55d) result.effects.Add("SHORT REVERB");
                break;
            case MixArchetype.Internet:
                if (random.NextDouble() < .65d) result.effects.Add("STUTTER");
                if (random.NextDouble() < .50d) result.effects.Add("BITCRUSH");
                if (random.NextDouble() < .45d) result.effects.Add("PITCH SHIFT");
                if (hasInternetTag && random.NextDouble() < .70d)
                    result.effects.Add("MEME REPEAT");
                break;
            default:
                if (random.NextDouble() < .65d) result.effects.Add("PITCH SHIFT");
                if (random.NextDouble() < .45d) result.effects.Add("SUDDEN CUT");
                break;
        }
        if (result.accidentalBanger)
        {
            result.resultTags.Clear();
            result.resultTags.AddRange(new[]
                { "THIS SHOULD NOT WORK", "BUT IT DOES", "ACCIDENTAL BANGER" });
        }
        if (result.generation >= 4)
            result.resultTags.Add("DEEP FRIED");
    }

    private static void ApplyGeneRecipe(MixAnalysisResult result)
    {
        var bass = MixGeneticsSystem.Dominance(result.genes, "808");
        var glitch = MixGeneticsSystem.Dominance(result.genes,
            "glitch", "hyperpop");
        var anime = MixGeneticsSystem.Dominance(result.genes,
            "anime", "cute");
        var aggressive = MixGeneticsSystem.Dominance(result.genes,
            "aggressive", "distortion");
        if (bass >= 8f)
        {
            AddUnique(result.effects, "LOW END EMPHASIS");
            AddUnique(result.effects, "BASS SATURATION");
        }
        if (glitch >= 8f)
        {
            AddUnique(result.effects, "STUTTER");
            AddUnique(result.effects, "BITCRUSH");
        }
        if (anime >= 8f)
        {
            AddUnique(result.effects, "PITCH SHIFT");
            AddUnique(result.effects, "VOCAL CHOP");
        }
        if (aggressive >= 8f)
        {
            AddUnique(result.effects, "DISTORTION");
            AddUnique(result.effects, "HARD COMPRESSION");
        }

        foreach (var geneId in result.dominantGeneIds)
        {
            if (result.resultTags.Count >= 5) break;
            var tag = MixGeneticsSystem.PublicTag(geneId);
            if (!string.IsNullOrEmpty(tag)) AddUnique(result.resultTags, tag);
        }
    }

    private static void AddUnique(List<string> values, string value)
    {
        if (!values.Exists(item => string.Equals(item, value,
                StringComparison.OrdinalIgnoreCase)))
            values.Add(value);
    }

    private static string BuildFileName(MixAnalysisResult result,
        System.Random random)
    {
        string[] names;
        if (result.accidentalBanger)
            names = new[] { "this_should_not_work.wav", "accidental_banger.wav" };
        else if (result.archetype == MixArchetype.Chaotic)
            names = new[] { "DO_NOT_UPLOAD.wav", "what_happened.wav", "untitled_disaster.wav" };
        else if (result.archetype == MixArchetype.Internet)
            names = new[] { "internet_mix_07.wav", "final_final_REAL.wav", "why_is_it_louder.wav" };
        else
            names = new[] { "nightshift_mix.wav", "final_mix.wav", "demo_03.wav" };
        return names[random.Next(0, names.Length)];
    }
}
