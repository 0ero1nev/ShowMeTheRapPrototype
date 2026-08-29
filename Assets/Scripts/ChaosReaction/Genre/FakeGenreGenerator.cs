using System;
using System.Collections.Generic;
using UnityEngine;

[Serializable]
public sealed class FakeGenreDatabaseData
{
    public List<string> modifiers = new List<string>();
    public List<string> genres = new List<string>();
    public List<string> special = new List<string>();
}

public sealed class FakeGenreGenerator
{
    private readonly FakeGenreDatabaseData data;

    private FakeGenreGenerator(FakeGenreDatabaseData data)
    {
        this.data = data;
    }

    public static FakeGenreGenerator Load()
    {
        var asset = Resources.Load<TextAsset>("ChaosReaction/fake_genres");
        if (asset == null) throw new InvalidOperationException("Missing fake_genres.json");
        var data = JsonUtility.FromJson<FakeGenreDatabaseData>(asset.text);
        if (data?.genres == null || data.genres.Count == 0)
            throw new InvalidOperationException("Fake genre database is empty.");
        return new FakeGenreGenerator(data);
    }

    public string Generate(ReleaseTheme theme, ReactionRandomContext random)
    {
        if (data.special.Count > 0 && random.Chance(.12f))
            return random.Pick(data.special);
        var modifier = theme == ReleaseTheme.None || theme == ReleaseTheme.Unknown
            ? random.Pick(data.modifiers)
            : theme.ToString();
        var genre = random.Pick(data.genres);
        if (string.Equals(genre, "Core", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(genre, "Wave", StringComparison.OrdinalIgnoreCase))
            return modifier + genre.ToLowerInvariant();
        return modifier + " " + genre;
    }
}
