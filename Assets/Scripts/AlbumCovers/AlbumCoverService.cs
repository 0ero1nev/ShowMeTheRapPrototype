using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

public sealed class AlbumCoverService : IDisposable
{
    private readonly AlbumCoverCatalog catalog;
    private readonly AlbumCoverRenderer renderer;
    private readonly Dictionary<AlbumCoverData, Texture2D> cache = new Dictionary<AlbumCoverData, Texture2D>();
    private readonly Queue<AlbumCoverData> cacheOrder = new Queue<AlbumCoverData>();
    private const int CacheLimit = 24;

    public AlbumCoverService(AlbumCoverCatalog catalog)
    {
        AlbumCoverGenerator.ValidateCatalog(catalog);
        this.catalog = catalog;
        renderer = new AlbumCoverRenderer(catalog);
    }

    public static AlbumCoverCatalog LoadCatalog()
    {
        var json = Resources.Load<TextAsset>("AlbumCovers/catalog");
        if (json == null) throw new InvalidOperationException("Local album cover catalog not found.");
        return JsonUtility.FromJson<AlbumCoverCatalog>(json.text);
    }

    public bool Prepare(MusicFileData file, AlbumCoverContext context, IEnumerable<AlbumCoverData> parents,
        bool publish)
    {
        if (file == null || file.type != MusicFileType.FullMix) return false;
        // Unity hot reload/inline serialization can turn a missing nested record
        // into an empty instance. Treat that just like a legacy null cover.
        var existing = file.albumCover;
        var hasRecipe = existing != null && existing.layers != null && existing.layers.Count > 0;
        if (hasRecipe && (!publish || existing.published))
        {
            if (!string.IsNullOrEmpty(existing.pngFile)) return false;
            existing.pngFile = CoverFileName(file.id, existing.seed);
            return true;
        }
        var seed = hasRecipe ? existing.seed : AlbumCoverGenerator.StableSeed(file.id);
        file.albumCover = AlbumCoverGenerator.GenerateAlbumCoverConfig(context, catalog, seed, parents);
        file.albumCover.published = publish;
        file.albumCover.pngFile = CoverFileName(file.id, seed);
        return true;
    }

    public bool PrepareWithAncestors(MusicFileData file, Func<string, MusicFileData> resolve,
        Func<MusicFileData, bool, AlbumCoverContext> context, bool publish)
    {
        return PrepareWithAncestors(file, resolve, context, publish, new HashSet<MusicFileData>());
    }

    private bool PrepareWithAncestors(MusicFileData file, Func<string, MusicFileData> resolve,
        Func<MusicFileData, bool, AlbumCoverContext> context, bool publish, HashSet<MusicFileData> visiting)
    {
        if (file == null || file.type != MusicFileType.FullMix || !visiting.Add(file)) return false;
        try
        {
            var cover = file.albumCover;
            // Saved artwork is an independent snapshot, even if its parents were
            // deleted or changed. Only resolve ancestry when creating a recipe.
            if (cover != null && cover.layers != null && cover.layers.Count > 0 && (!publish || cover.published))
                return Prepare(file, context(file, publish), null, publish);
            var changed = false;
            var parents = new List<AlbumCoverData>();
            var seen = new HashSet<MusicFileData>();
            foreach (var id in file.parentIds ?? new List<string>())
            {
                var parent = string.IsNullOrEmpty(id) ? null : resolve?.Invoke(id);
                if (parent == null || visiting.Contains(parent) || !seen.Add(parent)) continue;
                // Legacy full mixes may never have been opened in a cover-aware
                // screen. Build their recipes without rendering extra PNGs.
                changed |= PrepareWithAncestors(parent, resolve, context, false, visiting);
                if (parent.albumCover != null) parents.Add(parent.albumCover);
            }
            return Prepare(file, context(file, publish), parents, publish) || changed;
        }
        finally { visiting.Remove(file); }
    }

    private static string CoverFileName(string id, int seed) =>
        "cover_" + ((uint)AlbumCoverGenerator.StableSeed(id)).ToString("x8") +
        "_" + ((uint)seed).ToString("x8") + "_v1.png";

    public static string PngPath(string libraryDirectory, AlbumCoverData recipe)
    {
        // Never honor arbitrary absolute/traversal paths from imported save JSON.
        var name = recipe.pngFile;
        if (string.IsNullOrWhiteSpace(name) || Path.GetFileName(name) != name || name.Contains("..") ||
            name.Contains("\\") || !name.EndsWith(".png", StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("Invalid album cover filename.");
        return Path.Combine(libraryDirectory, "covers", name);
    }

    public Texture2D Get(AlbumCoverData recipe, string libraryDirectory, bool persist, bool forceRender = false)
    {
        if (recipe == null) return null;
        var cacheKey = recipe;
        if (!forceRender && cache.TryGetValue(cacheKey, out var cached) && cached != null) return cached;
        var path = PngPath(libraryDirectory, recipe);
        Texture2D texture = null;
        if (!forceRender && persist && File.Exists(path))
        {
            texture = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            try
            {
                if (!texture.LoadImage(File.ReadAllBytes(path), false) || texture.width != 512 || texture.height != 512)
                { AlbumCoverRenderer.Destroy(texture); texture = null; }
            }
            catch (Exception ex) when (ex is IOException || ex is ArgumentException)
            { AlbumCoverRenderer.Destroy(texture); texture = null; }
        }
        if (texture == null)
        {
            texture = renderer.RenderAlbumCover(recipe);
            if (persist)
            {
                try { SavePng(texture, path); }
                catch { AlbumCoverRenderer.Destroy(texture); throw; }
            }
        }
        texture.filterMode = FilterMode.Point;
        texture.wrapMode = TextureWrapMode.Clamp;
        if (cache.TryGetValue(cacheKey, out var replaced) && replaced != null) AlbumCoverRenderer.Destroy(replaced);
        if (!cache.ContainsKey(cacheKey)) cacheOrder.Enqueue(cacheKey);
        cache[cacheKey] = texture;
        while (cacheOrder.Count > CacheLimit)
        {
            var old = cacheOrder.Dequeue();
            if (cache.TryGetValue(old, out var stale)) AlbumCoverRenderer.Destroy(stale);
            cache.Remove(old);
        }
        return texture;
    }

    private static void SavePng(Texture2D texture, string path)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path));
        var temporary = path + ".tmp";
        try
        {
            File.WriteAllBytes(temporary, texture.EncodeToPNG());
            if (File.Exists(path)) File.Replace(temporary, path, null);
            else File.Move(temporary, path);
        }
        finally { if (File.Exists(temporary)) File.Delete(temporary); }
    }

    public void Dispose()
    {
        foreach (var texture in cache.Values) AlbumCoverRenderer.Destroy(texture);
        cache.Clear(); cacheOrder.Clear(); renderer.Dispose();
    }
}
