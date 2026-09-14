using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

public static class MaterialVibeBatchTool
{
    private const string MenuPath = "Tools/Rap Or Die/Rebuild Material Vibes";
    private const string AudioRoot = "Assets/Resources/Audio";
    private const string CatalogPath =
        "Assets/Resources/Data/MaterialVibeCatalog.json";
    private const string ReportPath = "Reports/MaterialVibeAudit.csv";

    // Only these roots feed player-authored songs. UI, ambience, dialogue,
    // battle reactions and other playback-only sounds are intentionally out.
    private static readonly string[] IncludedRoots =
    {
        "AlteredExclusiveSfx", "Beats", "EmoBoy", "Feat", "FeyaBeats",
        "Instruments", "Kits", "ReplacementEffects", "StoreBeats", "Vocals"
    };

    private sealed class AuditRow
    {
        public string name;
        public string type;
        public string path;
        public bool existingDNA;
        public VibeProfile profile;
        public float confidence;
        public bool manual;
    }

    [MenuItem(MenuPath)]
    public static void RebuildMaterialVibes()
    {
        var result = Rebuild(false);
        EditorUtility.DisplayDialog("Material Vibes rebuilt", result, "OK");
    }

    // Allows CI and one-off migrations to use the exact menu implementation.
    public static void RebuildFromCommandLine()
    {
        Debug.Log(Rebuild(true));
    }

    public static bool IsSongMaterialPath(string assetPath)
    {
        if (string.IsNullOrWhiteSpace(assetPath) ||
            !assetPath.StartsWith(AudioRoot + "/",
                StringComparison.OrdinalIgnoreCase)) return false;
        var relative = assetPath.Substring((AudioRoot + "/").Length);
        var slash = relative.IndexOf('/');
        var root = slash < 0 ? relative : relative.Substring(0, slash);
        return IncludedRoots.Any(candidate => string.Equals(candidate, root,
            StringComparison.OrdinalIgnoreCase));
    }

    private static string Rebuild(bool commandLine)
    {
        var previous = LoadCatalog();
        var previousByGuid = (previous.materials ??
            new List<MaterialVibeRecord>())
            .Where(item => item != null &&
                           !string.IsNullOrWhiteSpace(item.assetGuid))
            .GroupBy(item => item.assetGuid)
            .ToDictionary(group => group.Key, group => group.First());

        var audit = new List<AuditRow>();
        var library = RebuildPersistentLibrary(audit);
        var libraryByName = library.Where(file => file != null &&
                !string.IsNullOrWhiteSpace(file.displayName))
            .GroupBy(file => Path.GetFileNameWithoutExtension(file.displayName),
                StringComparer.OrdinalIgnoreCase)
            .ToDictionary(group => group.Key, group => group.First(),
                StringComparer.OrdinalIgnoreCase);

        var catalog = new MaterialVibeCatalog { version = 1 };
        var guids = AssetDatabase.FindAssets("t:AudioClip", new[] { AudioRoot });
        foreach (var guid in guids)
        {
            var assetPath = AssetDatabase.GUIDToAssetPath(guid);
            if (!IsSongMaterialPath(assetPath)) continue;
            var materialName = Path.GetFileNameWithoutExtension(assetPath);
            var materialType = InferMaterialType(assetPath);
            var type = InferMusicFileType(materialType);
            var classification = ClassificationFor(assetPath, materialType);
            MusicFileData source;
            if (!libraryByName.TryGetValue(materialName, out source))
            {
                source = new MusicFileData
                {
                    id = guid,
                    displayName = materialName,
                    type = type,
                    tags = new List<string> { materialType, classification }
                };
            }

            MaterialVibeRecord old;
            previousByGuid.TryGetValue(guid, out old);
            bool existingDNA;
            float confidence;
            VibeProfile profile;
            var manual = old != null && old.vibeManualOverride;
            if (manual)
            {
                // Manual means manual: even a new DNA result cannot replace it.
                profile = old.vibeProfile == null
                    ? null : old.vibeProfile.Clone();
                confidence = old.vibeConfidence;
                existingDNA = HasDNA(source);
            }
            else
            {
                profile = VibeProfileResolver.ResolveMaterialVibe(source,
                    classification, materialName, out confidence,
                    out existingDNA);
            }

            var record = new MaterialVibeRecord
            {
                assetGuid = guid,
                assetPath = assetPath,
                resourcePath = ResourcePathFor(assetPath),
                materialName = materialName,
                materialType = materialType,
                existingDNA = existingDNA,
                vibeProfile = profile ?? new VibeProfile(),
                vibeAutoGenerated = !manual,
                vibeManualOverride = manual,
                vibeConfidence = confidence
            };
            catalog.materials.Add(record);
            audit.Add(ToAudit(record));
        }

        catalog.materials = catalog.materials
            .OrderBy(item => item.resourcePath,
                StringComparer.OrdinalIgnoreCase).ToList();
        WriteJson(CatalogPath, JsonUtility.ToJson(catalog, true));
        WriteReport(audit);
        AssetDatabase.Refresh();

        var summary = string.Format(CultureInfo.InvariantCulture,
            "Rebuilt {0} authored AudioClips and {1} current library files. " +
            "{2} manual override(s) preserved.\nCatalog: {3}\nReport: {4}",
            catalog.materials.Count, library.Count,
            catalog.materials.Count(item => item.vibeManualOverride) +
            library.Count(item => item != null && item.vibeManualOverride),
            CatalogPath, ReportPath);
        if (commandLine) Debug.Log(summary);
        return summary;
    }

    private static List<MusicFileData> RebuildPersistentLibrary(
        List<AuditRow> audit)
    {
        var path = Path.Combine(Application.persistentDataPath,
            CareerResetStorage.LibraryDirectoryName, "library.json");
        if (!File.Exists(path)) return new List<MusicFileData>();
        var data = JsonUtility.FromJson<MusicFileLibraryData>(
            File.ReadAllText(path));
        var files = data?.files ?? new List<MusicFileData>();
        foreach (var file in files)
        {
            if (file == null) continue;
            // Backfill blank legacy DNA first. Existing non-empty DNA returns
            // untouched from EnsureAssetDNA and remains the highest evidence.
            MusicDNASystem.EnsureAssetDNA(file);
            VibeProfileResolver.RebuildMaterialVibe(file);
            audit.Add(new AuditRow
            {
                name = file.displayName,
                type = file.type.ToString(),
                path = "Persistent music library/" + file.id,
                existingDNA = HasDNA(file),
                profile = file.vibeProfile ?? new VibeProfile(),
                confidence = file.vibeConfidence,
                manual = file.vibeManualOverride
            });
        }
        var backup = path + ".pre-vibe-backup";
        if (!File.Exists(backup)) File.Copy(path, backup);
        File.WriteAllText(path, JsonUtility.ToJson(
            new MusicFileLibraryData { files = files }, true));
        return files;
    }

    private static bool HasDNA(MusicFileData file)
    {
        return Count(file?.musicDNA) + Count(file?.audioDNA) +
            Count(file?.performanceDNA) + Count(file?.lyricsDNA) +
            Count(file?.mixDNA) + Count(file?.evaluationDNA) > 0 ||
            file?.genes != null && file.genes.Count > 0;
    }

    private static int Count(MusicDNA dna)
    {
        return dna?.values == null ? 0 : dna.values.Count;
    }

    private static MaterialVibeCatalog LoadCatalog()
    {
        if (!File.Exists(CatalogPath)) return new MaterialVibeCatalog();
        try
        {
            return JsonUtility.FromJson<MaterialVibeCatalog>(
                File.ReadAllText(CatalogPath)) ?? new MaterialVibeCatalog();
        }
        catch (Exception exception)
        {
            Debug.LogWarning("Existing Vibe catalog could not be read: " +
                             exception.Message);
            return new MaterialVibeCatalog();
        }
    }

    private static string InferMaterialType(string path)
    {
        var text = Path.GetFileNameWithoutExtension(path).ToLowerInvariant();
        var normalizedPath = path.Replace('\\', '/');
        if (normalizedPath.IndexOf("/Vocals/", StringComparison.OrdinalIgnoreCase) >= 0 ||
            normalizedPath.IndexOf("/EmoBoy/", StringComparison.OrdinalIgnoreCase) >= 0)
            return "Main Vocal";
        if (text.Contains("vocal chop") || text.Contains("vocal_chop") ||
            text.Contains("oiia") || normalizedPath.IndexOf(
                "/ReplacementEffects/OIIA/",
                StringComparison.OrdinalIgnoreCase) >= 0)
            return "Vocal Chop";
        if (text.Contains("adlib") || text.Contains("vocal oneshot") ||
            text.Contains("vocal_oneshot")) return "Adlib";
        if (text.Contains("vocal") || text.Contains("vox")) return "Main Vocal";
        if (text.Contains("chord") || text.Contains("keys") ||
            text.Contains("piano")) return "Chord";
        if (text.Contains("bass") || text.Contains("808")) return "Bass";
        if (text.Contains("kick") || text.Contains("snare") ||
            text.Contains("hat") || text.Contains("drum") ||
            text.StartsWith("bd_") || text.StartsWith("sn_") ||
            text.Contains("perc")) return "Drum";
        if (normalizedPath.IndexOf("/Instruments/", StringComparison.OrdinalIgnoreCase) >= 0)
            return "Melody";
        if (normalizedPath.IndexOf("/ReplacementEffects/", StringComparison.OrdinalIgnoreCase) >= 0 ||
            normalizedPath.IndexOf("/AlteredExclusiveSfx/", StringComparison.OrdinalIgnoreCase) >= 0 ||
            normalizedPath.IndexOf("/ArcadeSfx/", StringComparison.OrdinalIgnoreCase) >= 0 ||
            text.Contains("sfx") || text.Contains("effect") ||
            text.Contains("siren") || text.Contains("bark") ||
            text.Contains("meow") || text.Contains("thud")) return "SFX";
        if (text.Contains("loop")) return "Loop";
        return "Beat";
    }

    private static MusicFileType InferMusicFileType(string materialType)
    {
        switch (materialType)
        {
            case "Main Vocal": return MusicFileType.Vocal;
            case "Vocal Chop": return MusicFileType.Sample;
            case "Adlib": return MusicFileType.Adlib;
            case "Chord":
            case "Melody": return MusicFileType.Melody;
            case "Bass": return MusicFileType.Instrument;
            case "Drum": return MusicFileType.Sample;
            case "SFX": return MusicFileType.SFX;
            case "Loop": return MusicFileType.Sample;
            default: return MusicFileType.Beat;
        }
    }

    private static string ClassificationFor(string path, string materialType)
    {
        var directory = Path.GetDirectoryName(path)?.Replace('\\', '/') ?? "";
        var relative = directory.StartsWith(AudioRoot,
            StringComparison.OrdinalIgnoreCase)
            ? directory.Substring(AudioRoot.Length) : directory;
        return materialType + " " + relative.Replace('/', ' ');
    }

    private static string ResourcePathFor(string assetPath)
    {
        const string prefix = "Assets/Resources/";
        var path = assetPath.StartsWith(prefix,
            StringComparison.OrdinalIgnoreCase)
            ? assetPath.Substring(prefix.Length) : assetPath;
        return path.Substring(0, path.Length - Path.GetExtension(path).Length);
    }

    private static AuditRow ToAudit(MaterialVibeRecord record)
    {
        return new AuditRow
        {
            name = record.materialName,
            type = record.materialType,
            path = record.assetPath,
            existingDNA = record.existingDNA,
            profile = record.vibeProfile,
            confidence = record.vibeConfidence,
            manual = record.vibeManualOverride
        };
    }

    private static void WriteReport(List<AuditRow> rows)
    {
        var lines = new List<string>
        {
            "Material Name,Type,Path,Existing DNA,Emotional,Dreamy,Dark," +
            "Energetic,Aggressive,Catchy,Digital,OldSchool,Confidence," +
            "Manual Override"
        };
        foreach (var row in rows.OrderBy(item => item.confidence)
                     .ThenBy(item => item.name,
                         StringComparer.OrdinalIgnoreCase))
        {
            var vibe = row.profile ?? new VibeProfile();
            lines.Add(string.Join(",", new[]
            {
                Csv(row.name), Csv(row.type), Csv(row.path),
                row.existingDNA ? "TRUE" : "FALSE", Number(vibe.emotional),
                Number(vibe.dreamy), Number(vibe.dark),
                Number(vibe.energetic), Number(vibe.aggressive),
                Number(vibe.catchy), Number(vibe.digital),
                Number(vibe.oldSchool), Number(row.confidence),
                row.manual ? "TRUE" : "FALSE"
            }));
        }
        WriteText(ReportPath, string.Join("\n", lines) + "\n");
    }

    private static string Number(float value)
    {
        return value.ToString("0.0##", CultureInfo.InvariantCulture);
    }

    private static string Csv(string value)
    {
        value = value ?? "";
        return "\"" + value.Replace("\"", "\"\"") + "\"";
    }

    private static void WriteJson(string path, string value)
    {
        WriteText(path, value + "\n");
    }

    private static void WriteText(string path, string value)
    {
        var directory = Path.GetDirectoryName(path);
        if (!string.IsNullOrWhiteSpace(directory))
            Directory.CreateDirectory(directory);
        File.WriteAllText(path, value);
    }
}
