using System;
using System.Collections.Generic;
using UnityEngine;

[Serializable]
public sealed class AlbumCoverContext
{
    public string songId, title, genre, key, lyrics, taskTheme;
    public bool taskRelease;
    public float bpm, energy, chaos, darkness, aggression, cuteness;
    public int beatScore, vocalScore;
    public List<string> tags = new List<string>();
}

[Serializable]
public sealed class AlbumCoverVisualTags
{
    public string genre, mood, theme, energy, visual;
    public float chaos;
    public List<string> values = new List<string>();
}

[Serializable]
public sealed class AlbumCoverData
{
    public int version = 1, seed, size = 512;
    public string catalogVersion, composition, palette, title, printedTitle, pngFile;
    public bool published;
    public AlbumCoverVisualTags tags;
    public List<AlbumCoverLayer> layers = new List<AlbumCoverLayer>();
    public List<AlbumCoverEffect> effects = new List<AlbumCoverEffect>();
    public List<string> inheritedFrom = new List<string>();
}

[Serializable]
public sealed class AlbumCoverLayer
{
    public string assetId, category, text, fontPreset;
    // Normalized coordinates, with y measured from the top of the cover.
    public float x, y, width, height, rotation, opacity = 1f;
    public bool flip;
    public string tint = "#FFFFFF";
}

[Serializable]
public sealed class AlbumCoverEffect
{
    public string id;
    public float strength;
}

[Serializable]
public sealed class AlbumCoverCatalog
{
    public string version;
    public int size = 512;
    // Optional background/texture inheritance. Subject, palette and composition
    // always retain a valid source anchor when a mix has a parent cover.
    public float tagBoost = 2.5f, inheritanceChance = .8f;
    public List<AlbumCoverAsset> assets = new List<AlbumCoverAsset>();
    public List<AlbumCoverTagRule> tagRules = new List<AlbumCoverTagRule>();
    public List<AlbumCoverEffectRule> effectRules = new List<AlbumCoverEffectRule>();
    public List<AlbumCoverComposition> compositions = new List<AlbumCoverComposition>();
    public List<AlbumCoverPalette> palettes = new List<AlbumCoverPalette>();
    public List<AlbumCoverChaosBand> chaosBands = new List<AlbumCoverChaosBand>();
    public List<AlbumCoverGlyph> glyphs = new List<AlbumCoverGlyph>();
    public string[] metadata, brokenTitles;
}

[Serializable]
public sealed class AlbumCoverAsset
{
    public string id, category, resource;
    public int x, y, width, height;
    public bool cutout;
    public float weight = 1f;
    public string[] tags;
}

[Serializable]
public sealed class AlbumCoverTagRule
{
    public string tag, dimension;
    public string[] keywords;
}

[Serializable]
public sealed class AlbumCoverEffectRule
{
    public string tag;
    public float chance, strength;
    public string[] effects;
}

[Serializable]
public sealed class AlbumCoverPlacement
{
    public float x, y, width, height, jitter = .04f;
}

[Serializable]
public sealed class AlbumCoverComposition
{
    public string id;
    public float weight = 1f, chaosWeight;
    public AlbumCoverPlacement subject, objects, symbols, graphic, text;
}

[Serializable]
public sealed class AlbumCoverPalette
{
    public string id, dark, light, accent;
    public float weight = 1f;
    public string[] tags;
}

[Serializable]
public sealed class AlbumCoverChaosBand
{
    public float min, memeChance, jitter, rotation, distortion, textureOpacity, effectStrength;
    public int objectMin, objectMax, symbolMin, symbolMax, extraMin, extraMax;
    public string[] effects;
}

[Serializable]
public sealed class AlbumCoverGlyph
{
    public string character, rows;
}

// This PRNG is versioned with the recipe. It never consumes UnityEngine.Random
// or platform-dependent string hashes, so UI redraws cannot change the image.
public sealed class AlbumCoverRandom
{
    private uint state;
    public AlbumCoverRandom(int seed) { state = (uint)seed; if (state == 0) state = 0x9E3779B9; }
    public uint Next() { state ^= state << 13; state ^= state >> 17; state ^= state << 5; return state; }
    public float Value() => (Next() & 0xFFFFFF) / 16777216f;
    public int Range(int min, int max) => max <= min ? min : min + (int)(Next() % (uint)(max - min));
    public float Range(float min, float max) => min + (max - min) * Value();
    public bool Chance(float chance) => Value() < chance;
}
