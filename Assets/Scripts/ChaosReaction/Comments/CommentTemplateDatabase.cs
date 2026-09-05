using System;
using System.Collections.Generic;
using UnityEngine;

[Serializable]
public sealed class ChaosCommentTemplate
{
    public string id;
    public string archetype;
    public string text;
    public float weight = 1f;
    public List<string> requirements = new List<string>();
}

[Serializable]
public sealed class ChaosThreadTemplate
{
    public string id;
    public string type;
    public string root;
    public List<string> replies = new List<string>();
    public List<string> requirements = new List<string>();
}

[Serializable]
public sealed class CommentTemplateFile
{
    public List<string> usernames = new List<string>();
    public List<ChaosCommentTemplate> templates = new List<ChaosCommentTemplate>();
    public List<ChaosThreadTemplate> threads = new List<ChaosThreadTemplate>();
}

public sealed class CommentTemplateDatabase
{
    public readonly CommentTemplateFile data;

    private CommentTemplateDatabase(CommentTemplateFile data)
    {
        this.data = data;
    }

    public static CommentTemplateDatabase Load(bool english)
    {
        var path = english
            ? "ChaosReaction/comment_templates_en"
            : "ChaosReaction/comment_templates_zh";
        var asset = Resources.Load<TextAsset>(path);
        if (asset == null) throw new InvalidOperationException("Missing Resources/" + path + ".json");
        var file = JsonUtility.FromJson<CommentTemplateFile>(asset.text);
        if (file?.templates == null || file.templates.Count == 0)
            throw new InvalidOperationException("Comment template database is empty: " + path);
        return new CommentTemplateDatabase(file);
    }

    public List<ChaosCommentTemplate> Candidates(CommentArchetype archetype,
        ChaosAudioFeatureData features, ReleaseReactionProfile profile)
    {
        return data.templates.FindAll(template =>
            string.Equals(template.archetype, archetype.ToString(),
                StringComparison.OrdinalIgnoreCase) &&
            RequirementsMatch(template.requirements, features, profile));
    }

    public List<ChaosThreadTemplate> ThreadCandidates(
        ChaosAudioFeatureData features, ReleaseReactionProfile profile) =>
        data.threads.FindAll(template =>
            RequirementsMatch(template.requirements, features, profile));

    public static bool RequirementsMatch(List<string> requirements,
        ChaosAudioFeatureData features, ReleaseReactionProfile profile)
    {
        if (requirements == null || requirements.Count == 0) return true;
        foreach (var raw in requirements)
        {
            var requirement = (raw ?? "").Trim().ToLowerInvariant();
            if (requirement.StartsWith("sfx:") &&
                !Contains(features.sfxTypes, requirement.Substring(4))) return false;
            if (requirement.StartsWith("theme:") &&
                !string.Equals(profile.theme.ToString(), requirement.Substring(6),
                    StringComparison.OrdinalIgnoreCase)) return false;
            if (requirement == "repetition" && features.repetitionAmount <= .65f) return false;
            if (requirement == "many_voices" && features.vocalTrackCount < 4) return false;
            if (requirement == "clipping" && features.clippingAmount <= .70f) return false;
            if (requirement == "chaos:light" && features.chaosScore < 35f) return false;
            if (requirement == "chaos:medium" && features.chaosScore < 55f) return false;
            if (requirement == "chaos:heavy" && features.chaosScore < 75f) return false;
            if (requirement == "meme" && !profile.becameMeme &&
                profile.outcome != ReleaseOutcomeType.Meme) return false;
            if (requirement == "cult" && !profile.becameCult &&
                profile.outcome != ReleaseOutcomeType.Cult) return false;
        }
        return true;
    }

    private static bool Contains(List<string> values, string target)
    {
        if (values == null) return false;
        return values.Exists(value => string.Equals(value, target,
            StringComparison.OrdinalIgnoreCase));
    }
}
