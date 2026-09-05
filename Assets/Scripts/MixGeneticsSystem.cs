using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

public sealed class MixGeneticsResult
{
    public int generation;
    public readonly List<AudioGene> genes = new List<AudioGene>();
    public readonly List<string> parentIds = new List<string>();
    public readonly List<float> inputInfluences = new List<float>();
    public readonly List<string> dominantGeneIds = new List<string>();
}

public static class MixGeneticsSystem
{
    public const float GeneCapacity = 100f;
    private const float GeneRemovalThreshold = 3f;
    private const int MaximumGenes = 8;

    public static MixGeneticsResult Resolve(
        IReadOnlyList<MusicFileData> files)
    {
        if (files == null || files.Count == 0)
            throw new ArgumentException("Genetics requires at least one file.");

        var result = new MixGeneticsResult();
        var inherited = new Dictionary<string, AudioGene>(
            StringComparer.OrdinalIgnoreCase);
        var rawInfluences = new float[files.Count];
        var maximumGeneration = 0;

        for (var index = 0; index < files.Count; index++)
        {
            var file = files[index];
            if (file == null) continue;
            EnsureSeedGenes(file);
            maximumGeneration = Mathf.Max(maximumGeneration, file.generation);
            if (!string.IsNullOrWhiteSpace(file.id) &&
                !result.parentIds.Contains(file.id))
                result.parentIds.Add(file.id);

            var oldGeneration = file.type == MusicFileType.FullMix ||
                                file.generation > 0;
            foreach (var sourceGene in file.genes)
            {
                if (sourceGene == null ||
                    string.IsNullOrWhiteSpace(sourceGene.geneId)) continue;
                var survival = Mathf.Clamp01(sourceGene.survival);
                // A flattened parent Mix starts with a 0.70-ish old-gene
                // weight. Raw files enter at full freshness.
                var inheritanceWeight = oldGeneration
                    ? Mathf.Lerp(.55f, .86f, survival)
                    : 1f;
                var dominance = Mathf.Max(0f, sourceGene.dominance) *
                                inheritanceWeight;
                rawInfluences[index] += dominance;
                if (dominance <= 0f) continue;

                var candidate = sourceGene.Clone();
                candidate.dominance = dominance;
                candidate.age = oldGeneration ? sourceGene.age + 1 : 0;
                // Preserve the original ancestor that produced the gene.
                // Immediate lineage is recorded separately in parentIds.
                candidate.sourceId = !string.IsNullOrWhiteSpace(
                        sourceGene.sourceId)
                    ? sourceGene.sourceId
                    : !string.IsNullOrWhiteSpace(file.id)
                        ? file.id : "legacy_source";

                if (!inherited.TryGetValue(candidate.geneId, out var existing))
                {
                    inherited[candidate.geneId] = candidate;
                    continue;
                }

                // P0 does not yet implement reinforcement. The strongest
                // expression wins identity while the weaker expression only
                // nudges it, preventing duplicate genes from multiplying.
                if (candidate.dominance > existing.dominance)
                {
                    candidate.dominance += existing.dominance * .15f;
                    inherited[candidate.geneId] = candidate;
                }
                else
                    existing.dominance += candidate.dominance * .15f;
            }
        }

        var competitive = inherited.Values
            .OrderByDescending(gene => CompetitionScore(gene))
            .Take(MaximumGenes)
            .ToList();
        NormalizeToCapacity(competitive);
        competitive.RemoveAll(gene => gene.dominance < GeneRemovalThreshold);
        NormalizeToCapacity(competitive);
        result.genes.AddRange(competitive.OrderByDescending(gene =>
            gene.dominance));
        result.generation = maximumGeneration + 1;
        result.dominantGeneIds.AddRange(result.genes.Take(5)
            .Select(gene => gene.geneId));

        var influenceTotal = rawInfluences.Sum();
        var average = influenceTotal > .001f
            ? influenceTotal / Mathf.Max(1, files.Count) : 1f;
        for (var index = 0; index < files.Count; index++)
            result.inputInfluences.Add(Mathf.Clamp(
                rawInfluences[index] / average, .22f, 2.6f));
        return result;
    }

    public static void EnsureSeedGenes(MusicFileData file)
    {
        if (file == null) return;
        if (file.genes == null) file.genes = new List<AudioGene>();
        if (file.parentIds == null) file.parentIds = new List<string>();
        if (file.genes.Count > 0) return;

        var sourceId = string.IsNullOrWhiteSpace(file.id)
            ? "legacy_source" : file.id;
        switch (file.type)
        {
            case MusicFileType.Beat:
                AddSeed(file, sourceId, "drums", GeneType.Rhythm, 100f, .82f);
                AddSeed(file, sourceId, "808", GeneType.Bass,
                    Mathf.Lerp(72f, 96f, file.aggression / 100f), .94f);
                AddSeed(file, sourceId,
                    file.darkness >= 52f ? "dark" : "bright",
                    GeneType.Mood, 66f, .66f);
                break;
            case MusicFileType.Vocal:
                AddSeed(file, sourceId, "vocal", GeneType.Vocal, 100f, .90f);
                AddSeed(file, sourceId, "rap", GeneType.Style, 84f, .76f);
                AddSeed(file, sourceId,
                    file.aggression >= 58f ? "aggressive" : "flow",
                    GeneType.Energy, 68f, .72f);
                break;
            case MusicFileType.Adlib:
                AddSeed(file, sourceId, "adlib", GeneType.Vocal, 76f, .42f);
                break;
            case MusicFileType.SFX:
            case MusicFileType.Sample:
                AddSeed(file, sourceId, "sample", GeneType.Texture, 82f, .58f);
                break;
            case MusicFileType.FullMix:
                AddSeed(file, sourceId, "mixed", GeneType.Style, 62f, .64f);
                break;
            default:
                AddSeed(file, sourceId, "melody", GeneType.Style, 82f, .62f);
                break;
        }

        if (file.tags == null) return;
        foreach (var rawTag in file.tags)
        {
            var geneId = CanonicalGeneId(rawTag);
            if (string.IsNullOrEmpty(geneId) ||
                file.genes.Exists(gene => string.Equals(gene.geneId, geneId,
                    StringComparison.OrdinalIgnoreCase))) continue;
            AddSeed(file, sourceId, geneId, TypeFor(geneId), 70f,
                SurvivalFor(geneId));
        }
    }

    public static float Dominance(IReadOnlyList<AudioGene> genes,
        params string[] geneIds)
    {
        if (genes == null || geneIds == null) return 0f;
        var strongest = 0f;
        foreach (var gene in genes)
        {
            if (gene == null) continue;
            foreach (var geneId in geneIds)
                if (string.Equals(gene.geneId, geneId,
                        StringComparison.OrdinalIgnoreCase))
                    strongest = Mathf.Max(strongest, gene.dominance);
        }
        return strongest;
    }

    public static string PublicTag(string geneId)
    {
        switch (CanonicalGeneId(geneId))
        {
            case "808": return "808 LIVES";
            case "drums": return "DRUM-LED";
            case "vocal": return "VOCAL-LED";
            case "aggressive": return "AGGRESSIVE";
            case "anime": return "ANIME?";
            case "cute": return "CUTE?";
            case "glitch": return "GLITCHY";
            case "hyperpop": return "HYPERPOP";
            case "jazz_hiphop": return "JAZZ HIP-HOP";
            case "boom_bap": return "BOOM BAP";
            case "piano": return "PIANO";
            case "electric_piano": return "E-PIANO";
            case "vinyl": return "VINYL";
            case "organic": return "ORGANIC";
            case "dark": return "DARK";
            case "bright": return "BRIGHT";
            case "distortion": return "DISTORTED";
            default: return "";
        }
    }

    private static void AddSeed(MusicFileData file, string sourceId,
        string geneId, GeneType type, float dominance, float survival)
    {
        file.genes.Add(new AudioGene
        {
            sourceId = sourceId,
            geneId = geneId,
            type = type,
            dominance = dominance,
            survival = survival,
            age = 0,
            tags = new List<string> { geneId }
        });
    }

    private static float CompetitionScore(AudioGene gene)
    {
        return gene.dominance * (.72f + gene.survival * .28f) -
               gene.age * (1f - gene.survival) * 4f;
    }

    private static void NormalizeToCapacity(List<AudioGene> genes)
    {
        var total = genes.Sum(gene => Mathf.Max(0f, gene.dominance));
        if (total <= .001f) return;
        var scale = GeneCapacity / total;
        foreach (var gene in genes)
            gene.dominance = Mathf.Max(0f, gene.dominance) * scale;
    }

    private static string CanonicalGeneId(string value)
    {
        if (string.IsNullOrWhiteSpace(value)) return "";
        var id = value.Trim().ToLowerInvariant().Replace(' ', '_');
        if (id.Contains("808")) return "808";
        if (id.Contains("anime")) return "anime";
        if (id.Contains("cute")) return "cute";
        if (id.Contains("glitch")) return "glitch";
        if (id.Contains("hyperpop")) return "hyperpop";
        if (id.Contains("jazz")) return "jazz_hiphop";
        if (id.Contains("boom") && id.Contains("bap")) return "boom_bap";
        if (id.Contains("electric") && id.Contains("piano"))
            return "electric_piano";
        if (id.Contains("piano")) return "piano";
        if (id.Contains("vinyl")) return "vinyl";
        if (id.Contains("organic")) return "organic";
        if (id.Contains("internet") || id.Contains("meme")) return "internet";
        if (id.Contains("weirdly_good")) return "internet";
        if (id.Contains("distort") || id.Contains("overcook")) return "distortion";
        if (id.Contains("deep_fried")) return "distortion";
        if (id.Contains("chaotic") || id.Contains("unstable")) return "glitch";
        if (id.Contains("aggress")) return "aggressive";
        if (id == "loud") return "aggressive";
        if (id == "clean" || id == "coherent") return "clean";
        if (id == "weird") return "glitch";
        if (id.Contains("vocal") || id == "rap") return id;
        if (id.Contains("drum") || id == "beat") return "drums";
        if (id.Contains("dark")) return "dark";
        if (id.Contains("bright")) return "bright";
        return "";
    }

    private static GeneType TypeFor(string id)
    {
        switch (CanonicalGeneId(id))
        {
            case "808": return GeneType.Bass;
            case "drums": return GeneType.Rhythm;
            case "vocal":
            case "rap": return GeneType.Vocal;
            case "dark":
            case "bright":
            case "cute": return GeneType.Mood;
            case "aggressive": return GeneType.Energy;
            case "glitch":
            case "distortion": return GeneType.Texture;
            case "piano":
            case "electric_piano":
            case "vinyl":
            case "organic": return GeneType.Texture;
            default: return GeneType.Style;
        }
    }

    private static float SurvivalFor(string id)
    {
        switch (CanonicalGeneId(id))
        {
            case "808": return .94f;
            case "vocal": return .90f;
            case "anime": return .88f;
            case "distortion": return .86f;
            case "glitch": return .78f;
            case "adlib": return .40f;
            default: return .64f;
        }
    }
}
