using System.Collections.Generic;
using System.Linq;

public sealed partial class ShowMeTheRapDemo
{
    private VocalProductionScoreData EnsureVocalProductionScore(
        MusicFileData master)
    {
        if (master == null) return null;
        if (master.vocalProduction != null &&
            master.vocalProduction.vocalSourceCount > 0)
            return master.vocalProduction;

        var vocalSources = new List<MusicFileData>();
        var instrumentalSources = new List<MusicFileData>();
        CollectAuthoredVocalSources(master, vocalSources,
            new HashSet<string>());
        CollectInstrumentalSources(master, instrumentalSources,
            new HashSet<string>());
        if (vocalSources.Count > 0)
        {
            master.vocalProduction = VocalProductionScoringPolicy.Analyze(
                vocalSources, instrumentalSources);
            return master.vocalProduction;
        }

        return master.vocalProduction;
    }

    private VocalProductionScoreData BuildVocalProductionScore(
        IReadOnlyList<MusicFileData> inputs)
    {
        var vocals = new List<MusicFileData>();
        var instruments = new List<MusicFileData>();
        var vocalVisited = new HashSet<string>();
        var instrumentalVisited = new HashSet<string>();
        if (inputs != null)
            foreach (var input in inputs)
            {
                CollectAuthoredVocalSources(input, vocals, vocalVisited);
                CollectInstrumentalSources(input, instruments,
                    instrumentalVisited);
            }
        if (vocals.Count > 0)
            return VocalProductionScoringPolicy.Analyze(vocals, instruments);

        // A flattened older mix may have lost its parents but retained the
        // authored-vocal report. Preserve that evidence across another remix.
        return inputs?.Where(file => file?.vocalProduction != null &&
                file.vocalProduction.vocalSourceCount > 0)
            .OrderByDescending(file => file.vocalProduction.total)
            .Select(file => file.vocalProduction.Clone()).FirstOrDefault();
    }

    private VocalProductionScoreData BuildVocalProductionScoreAtSelectedBpms(
        IReadOnlyList<MusicFileData> inputs, IReadOnlyList<float> inputBpms)
    {
        if (inputs == null) return null;
        var originalBpms = new float[inputs.Count];
        try
        {
            for (var index = 0; index < inputs.Count; index++)
            {
                var file = inputs[index];
                if (file == null) continue;
                originalBpms[index] = file.bpm;
                var selected = inputBpms != null && index < inputBpms.Count
                    ? inputBpms[index] : 0f;
                if (CanAdjustMixSlotBpm(file) && selected > 0f)
                    file.bpm = ClampMixSlotBpm(selected);
            }
            return BuildVocalProductionScore(inputs);
        }
        finally
        {
            for (var index = 0; index < inputs.Count; index++)
                if (inputs[index] != null)
                    inputs[index].bpm = originalBpms[index];
        }
    }

    private void CollectAuthoredVocalSources(MusicFileData file,
        List<MusicFileData> result, HashSet<string> visited)
    {
        if (file == null) return;
        var identity = string.IsNullOrWhiteSpace(file.id)
            ? "anonymous_vocal_" + result.Count : file.id;
        if (!visited.Add(identity)) return;

        if (file.type == MusicFileType.FullMix && file.parentIds != null &&
            file.parentIds.Count > 0)
        {
            var resolvedParent = false;
            foreach (var parentId in file.parentIds)
            {
                var parent = FindMusicFile(parentId);
                if (parent == null) continue;
                resolvedParent = true;
                CollectAuthoredVocalSources(parent, result, visited);
            }
            if (resolvedParent) return;
        }

        if (file.type != MusicFileType.Vocal) return;

        // A purchased, built-in or imported vocal does not have the live
        // microphone measurements stored by CaptureVocalEvidence. It still
        // deserves an honest asset-quality analysis from its decoded audio.
        // Do not require an existing vocalProduction report here: this method
        // is what discovers the source needed to create that report.
        var evidence = EnsureMusicVocalEvidence(file);
        if (evidence.takes.Any(take => take != null && take.measured))
            return;
        EnsureMusicFileClip(file);
        if (file.clip != null) result.Add(file);
    }
}
