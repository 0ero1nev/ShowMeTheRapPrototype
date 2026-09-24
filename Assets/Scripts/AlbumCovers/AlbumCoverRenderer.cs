using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

// All work runs on Unity's main thread. Render targets, GL matrices and owned
// textures are restored/released even if a catalog entry or GPU draw fails.
public sealed class AlbumCoverRenderer : IDisposable
{
    private readonly AlbumCoverCatalog catalog;
    private readonly Dictionary<string, Texture2D> sprites = new Dictionary<string, Texture2D>();
    private readonly Dictionary<string, Color32[]> atlasPixels = new Dictionary<string, Color32[]>();
    private readonly Dictionary<char, string[]> glyphs;
    private Material material;

    public AlbumCoverRenderer(AlbumCoverCatalog catalog)
    {
        this.catalog = catalog;
        glyphs = catalog.glyphs.ToDictionary(g => g.character[0], g => g.rows.Split('/'));
    }

    public Texture2D RenderAlbumCover(AlbumCoverData recipe)
    {
        if (recipe == null || recipe.version != 1 || recipe.size != 512)
            throw new InvalidOperationException("Unsupported album cover recipe.");
        if (material == null)
        {
            var shader = Resources.Load<Shader>("AlbumCovers/Composite");
            if (shader == null || !shader.isSupported) throw new InvalidOperationException("Album cover composite shader is unavailable.");
            material = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
        }
        var previous = RenderTexture.active;
        var target = RenderTexture.GetTemporary(recipe.size, recipe.size, 0, RenderTextureFormat.ARGB32,
            RenderTextureReadWrite.sRGB);
        target.filterMode = FilterMode.Point;
        Texture2D output = null;
        try
        {
            RenderTexture.active = target;
            GL.Clear(true, true, Color.black);
            GL.PushMatrix();
            try
            {
                GL.LoadPixelMatrix(0, recipe.size, recipe.size, 0);
                foreach (var layer in recipe.layers)
                {
                    var isText = layer.category == "text";
                    var texture = isText
                        ? TextTexture(layer.text, layer.fontPreset)
                        : AssetTexture(layer.assetId);
                    try { Draw(texture, layer, recipe.size, isText); }
                    finally { if (isText) Destroy(texture); }
                }
            }
            finally { GL.PopMatrix(); }
            output = new Texture2D(recipe.size, recipe.size, TextureFormat.RGBA32, false, false)
                { name = "AlbumCover_" + recipe.seed, filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            output.ReadPixels(new Rect(0, 0, recipe.size, recipe.size), 0, 0);
            output.Apply(false, false);
            ApplyEffects(output, recipe, catalog.palettes.Find(p => p.id == recipe.palette));
            return output;
        }
        catch { if (output != null) Destroy(output); throw; }
        finally { RenderTexture.active = previous; RenderTexture.ReleaseTemporary(target); }
    }

    public Texture2D AssetTexture(string id)
    {
        if (sprites.TryGetValue(id, out var texture) && texture != null) return texture;
        var entry = catalog.assets.Find(a => a.id == id);
        if (entry == null) throw new InvalidOperationException("Unknown cover asset: " + id);
        var atlas = Resources.Load<Texture2D>(entry.resource);
        if (atlas == null || entry.x + entry.width > atlas.width ||
            entry.y + entry.height > atlas.height)
            throw new InvalidOperationException("Missing or invalid cover atlas: " + entry.resource + " / " + id);
        if (!atlasPixels.TryGetValue(entry.resource, out var all))
        {
            all = ReadTexturePixels(atlas);
            atlasPixels[entry.resource] = all;
        }
        var pixels = new Color32[entry.width * entry.height];
        for (var y = 0; y < entry.height; y++)
            Array.Copy(all, (atlas.height - entry.y - entry.height + y) * atlas.width + entry.x,
                pixels, y * entry.width, entry.width);
        // New standalone stickers can carry authored transparency. Keep that
        // alpha intact; matte removal is only for legacy opaque atlas cells.
        if (entry.cutout && !pixels.Any(pixel => pixel.a < 250))
            RemoveExteriorMatte(pixels, entry.width, entry.height);
        texture = new Texture2D(entry.width, entry.height, TextureFormat.RGBA32, false)
            { name = id, filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
        texture.SetPixels32(pixels);
        texture.Apply(false, false);
        sprites[id] = texture;
        return texture;
    }

    private static Color32[] ReadTexturePixels(Texture2D source)
    {
        if (source.isReadable) return source.GetPixels32();
        var previous = RenderTexture.active;
        var target = RenderTexture.GetTemporary(source.width, source.height,
            0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
        Texture2D copy = null;
        try
        {
            Graphics.Blit(source, target);
            RenderTexture.active = target;
            copy = new Texture2D(source.width, source.height,
                TextureFormat.RGBA32, false, false);
            copy.ReadPixels(new Rect(0, 0, source.width, source.height),
                0, 0);
            copy.Apply(false, false);
            return copy.GetPixels32();
        }
        finally
        {
            RenderTexture.active = previous;
            RenderTexture.ReleaseTemporary(target);
            if (copy != null) Destroy(copy);
        }
    }

    // Flood only from the cell edges: enclosed black silhouettes stay opaque.
    private static void RemoveExteriorMatte(Color32[] pixels, int width, int height)
    {
        var visited = new bool[pixels.Length];
        var queue = new Queue<int>();
        Action<int> visit = index =>
        {
            if (index < 0 || index >= pixels.Length || visited[index]) return;
            visited[index] = true;
            var p = pixels[index];
            var hi = Math.Max(p.r, Math.Max(p.g, p.b));
            var lo = Math.Min(p.r, Math.Min(p.g, p.b));
            if (hi > 43 || hi - lo > 13) return;
            p.a = 0; pixels[index] = p; queue.Enqueue(index);
        };
        for (var x = 0; x < width; x++) { visit(x); visit((height - 1) * width + x); }
        for (var y = 0; y < height; y++) { visit(y * width); visit(y * width + width - 1); }
        while (queue.Count > 0)
        {
            var index = queue.Dequeue();
            if (index % width > 0) visit(index - 1);
            if (index % width < width - 1) visit(index + 1);
            visit(index - width); visit(index + width);
        }
    }

    private void Draw(Texture2D texture, AlbumCoverLayer layer, int size, bool text)
    {
        var width = layer.width * size;
        var height = layer.height * size;
        if (text)
        {
            var scale = Math.Min(width / texture.width, height / texture.height);
            width = texture.width * scale; height = texture.height * scale;
        }
        var center = new Vector2(layer.x * size + width / 2, layer.y * size + height / 2);
        var angle = layer.rotation * Mathf.Deg2Rad;
        var cos = Mathf.Cos(angle); var sin = Mathf.Sin(angle);
        var tint = ParseColor(layer.tint, Color.white); tint.a *= layer.opacity;
        material.mainTexture = texture;
        material.SetPass(0);
        GL.Begin(GL.QUADS);
        GL.Color(tint);
        Vertex(-width / 2, -height / 2, layer.flip ? 1 : 0, 1, center, cos, sin);
        Vertex(width / 2, -height / 2, layer.flip ? 0 : 1, 1, center, cos, sin);
        Vertex(width / 2, height / 2, layer.flip ? 0 : 1, 0, center, cos, sin);
        Vertex(-width / 2, height / 2, layer.flip ? 1 : 0, 0, center, cos, sin);
        GL.End();
    }

    private static void Vertex(float x, float y, float u, float v, Vector2 center, float cos, float sin)
    {
        GL.TexCoord2(u, v); GL.Vertex3(center.x + x * cos - y * sin, center.y + x * sin + y * cos, 0);
    }

    private Texture2D TextTexture(string value, string preset)
    {
        value = (value ?? "UNTITLED").ToUpperInvariant();
        var columns = Math.Min(18, Math.Max(1, value.Length));
        var lines = (value.Length + columns - 1) / columns;
        var industrial = preset == "industrial" || preset == "gothic";
        var spacing = industrial ? 12 : preset == "handwritten" ? 8 :
            preset == "typewriter" || preset == "bold" ? 7 : 6;
        var lineHeight = industrial ? 18 : 9;
        var width = columns * spacing + 6;
        var height = Math.Max(1, lines) * lineHeight + 6;
        var pixels = new Color32[width * height];
        for (var i = 0; i < value.Length; i++)
        {
            if (!glyphs.TryGetValue(value[i], out var rows)) rows = glyphs['?'];
            for (var y = 0; y < 7; y++)
            for (var x = 0; x < 5; x++)
            {
                if (rows[y][x] != '1') continue;
                if (industrial)
                {
                    var px = i % columns * spacing + x * 2 + 4;
                    var py = height - 4 -
                             (i / columns * lineHeight + y * 2);
                    SetTextPixel(pixels, width, height, px, py);
                    SetTextPixel(pixels, width, height, px + 1, py);
                    SetTextPixel(pixels, width, height, px, py - 1);
                    SetTextPixel(pixels, width, height, px + 1, py - 1);

                    // Small slab terminals keep the face sharp without the
                    // unreadable all-over thickening of the old preset.
                    var terminal = y == 0 && rows[1][x] == '1' ||
                                   y == 6 && rows[5][x] == '1';
                    if (terminal)
                    {
                        SetTextPixel(pixels, width, height, px - 1, py);
                        SetTextPixel(pixels, width, height, px + 2, py);
                    }

                    // One deterministic chipped corner per occasional stem
                    // gives album titles a lightly printed, underground feel.
                    if ((i * 13 + x * 7 + y * 5) % 23 == 0)
                        pixels[py * width + px + 1] = default;
                    continue;
                }

                var shear = preset == "handwritten" ? (6 - y) / 3 : 0;
                var normalX = i % columns * spacing + x + 3 + shear;
                var normalY = height - 4 -
                              (i / columns * lineHeight + y);
                SetTextPixel(pixels, width, height,
                    normalX + 1, normalY - 1,
                    new Color32(0, 0, 0, 220));
                SetTextPixel(pixels, width, height, normalX, normalY);
                if (preset == "bold")
                    SetTextPixel(pixels, width, height,
                        normalX + 1, normalY);
            }
        }
        var texture = new Texture2D(width, height, TextureFormat.RGBA32, false)
            { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
        texture.SetPixels32(pixels); texture.Apply(); return texture;
    }

    private static void SetTextPixel(Color32[] pixels, int width, int height,
        int x, int y, Color32? color = null)
    {
        if (x < 0 || x >= width || y < 0 || y >= height) return;
        pixels[y * width + x] = color ??
            new Color32(255, 255, 255, 255);
    }

    public static void ApplyEffects(Texture2D texture, AlbumCoverData recipe, AlbumCoverPalette palette)
    {
        var width = texture.width; var height = texture.height;
        var pixels = texture.GetPixels32();
        var dark = ParseColor(palette?.dark, new Color(.06f, .03f, .13f));
        var light = ParseColor(palette?.light, new Color(.9f, .8f, 1f));
        var accent = ParseColor(palette?.accent, Color.magenta);
        foreach (var effect in recipe.effects)
        {
            var strength = Mathf.Clamp01(effect.strength);
            var random = new AlbumCoverRandom(recipe.seed ^ AlbumCoverGenerator.StableSeed(effect.id));
            var source = (Color32[])pixels.Clone();
            var shift = Math.Max(1, Mathf.RoundToInt(strength * 13));
            var block = Math.Max(2, Mathf.RoundToInt(2 + strength * 9));
            var rowShift = 0;
            for (var y = 0; y < height; y++)
            {
                if (y % 7 == 0) rowShift = random.Chance(strength * .4f) ? random.Range(-shift * 4, shift * 4 + 1) : 0;
                for (var x = 0; x < width; x++)
                {
                    var index = y * width + x;
                    Color c = source[index];
                    var luma = c.r * .299f + c.g * .587f + c.b * .114f;
                    switch (effect.id)
                    {
                        case "grayscale": c = Color.Lerp(c, new Color(luma, luma, luma), strength); break;
                        case "duotone": c = Color.Lerp(c, Color.Lerp(dark, light, luma), strength); break;
                        case "invert": c = Color.Lerp(c, new Color(1 - c.r, 1 - c.g, 1 - c.b), strength); break;
                        case "high_contrast": c = (c - new Color(.5f, .5f, .5f)) * (1 + strength * 1.8f) + new Color(.5f, .5f, .5f); break;
                        case "color_tint": c = Color.Lerp(c, Color.Lerp(dark, accent, luma), strength * .6f); break;
                        case "pixelate": c = source[(y / block * block) * width + (x / block * block)]; break;
                        case "posterize":
                            var levels = 12f - strength * 8f;
                            c = new Color(Mathf.Round(c.r * levels) / levels, Mathf.Round(c.g * levels) / levels, Mathf.Round(c.b * levels) / levels); break;
                        case "noise": var noise = random.Range(-.16f, .16f) * strength; c += new Color(noise, noise, noise); break;
                        case "scanline": if (y % 3 == 0) c *= 1 - .45f * strength; break;
                        case "crt":
                            if (y % 3 == 0) c *= 1 - .45f * strength;
                            var dx = (x / (float)width - .5f) * 1.4f; var dy = (y / (float)height - .5f) * 1.4f;
                            c *= 1 - Mathf.Clamp01(dx * dx + dy * dy) * strength * .6f; break;
                        case "rgb_shift":
                            c.r = source[y * width + Mathf.Clamp(x + shift, 0, width - 1)].r / 255f;
                            c.b = source[y * width + Mathf.Clamp(x - shift, 0, width - 1)].b / 255f; break;
                        case "glitch": c = source[y * width + (x + rowShift + width) % width]; break;
                        case "jpeg":
                            // Deterministic block/chroma quantization; no platform JPEG encoder differences.
                            Color sample = source[(y / 8 * 8) * width + (x / 8 * 8)];
                            c = Color.Lerp(c, sample, strength * .22f);
                            var quant = 32f - strength * 25f;
                            c = new Color(Mathf.Round(c.r * quant) / quant, Mathf.Round(c.g * quant) / quant, Mathf.Round(c.b * quant) / quant); break;
                        case "blur":
                            Color sum = source[index];
                            sum += (Color)source[y * width + Math.Max(0, x - block)];
                            sum += (Color)source[y * width + Math.Min(width - 1, x + block)];
                            sum += (Color)source[Math.Max(0, y - block) * width + x];
                            sum += (Color)source[Math.Min(height - 1, y + block) * width + x];
                            c = Color.Lerp(c, sum / 5f, strength); break;
                    }
                    c.a = 1; pixels[index] = c;
                }
            }
        }
        texture.SetPixels32(pixels); texture.Apply(false, false);
    }

    public static Color ParseColor(string html, Color fallback) =>
        !string.IsNullOrEmpty(html) && ColorUtility.TryParseHtmlString(html, out var color) ? color : fallback;

    public void Dispose()
    {
        foreach (var texture in sprites.Values) if (texture != null) Destroy(texture);
        sprites.Clear(); atlasPixels.Clear();
        if (material != null) Destroy(material);
    }

    internal static void Destroy(UnityEngine.Object value)
    {
        if (value == null) return;
        if (Application.isPlaying) UnityEngine.Object.Destroy(value); else UnityEngine.Object.DestroyImmediate(value);
    }
}
