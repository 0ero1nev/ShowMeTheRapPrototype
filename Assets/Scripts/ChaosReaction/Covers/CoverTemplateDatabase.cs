using System;
using System.Collections.Generic;
using UnityEngine;

[Serializable]
public sealed class CoverModeTemplate
{
    public string mode;
    public List<string> foreground = new List<string>();
    public List<string> background = new List<string>();
    public List<string> typography = new List<string>();
    public List<string> layouts = new List<string>();
    public List<string> randomText = new List<string>();
}

[Serializable]
public sealed class CoverTemplateFile
{
    public List<CoverModeTemplate> modes = new List<CoverModeTemplate>();
}

public sealed class CoverTemplateDatabase
{
    private readonly CoverTemplateFile data;

    private CoverTemplateDatabase(CoverTemplateFile data)
    {
        this.data = data;
    }

    public static CoverTemplateDatabase Load()
    {
        var asset = Resources.Load<TextAsset>("ChaosReaction/cover_templates");
        if (asset == null) throw new InvalidOperationException("Missing cover_templates.json");
        var data = JsonUtility.FromJson<CoverTemplateFile>(asset.text);
        if (data?.modes == null || data.modes.Count == 0)
            throw new InvalidOperationException("Cover template database is empty.");
        return new CoverTemplateDatabase(data);
    }

    public CoverModeTemplate For(CoverInterpretationMode mode) =>
        data.modes.Find(item => string.Equals(item.mode, mode.ToString(),
            StringComparison.OrdinalIgnoreCase));
}
