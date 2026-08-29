using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEngine;

public static class AlbumCoverGenerator
{
    public static int StableSeed(string id)
    {
        unchecked
        {
            uint hash = 2166136261;
            foreach (var c in "album-cover-v1:" + (id ?? "untitled")) { hash ^= c; hash *= 16777619; }
            return (int)hash;
        }
    }

    public static float CalculateChaos(AlbumCoverContext context) =>
        float.IsNaN(context.chaos) || float.IsInfinity(context.chaos) ? 0f : Mathf.Clamp(context.chaos, 0f, 100f);

    public static AlbumCoverVisualTags CalculateVisualTags(AlbumCoverContext context, AlbumCoverCatalog catalog)
    {
        var result = new AlbumCoverVisualTags
        {
            genre = "boom_bap", mood = "underground", theme = "underground",
            visual = "city_night", energy = context.energy < 35 ? "low" : context.energy < 72 ? "medium" : "high",
            chaos = CalculateChaos(context)
        };
        var sources = ((context.genre ?? "") + " " + string.Join(" ", context.tags ?? new List<string>()) + " " +
            (context.lyrics ?? "") + " " + (context.taskRelease ? context.taskTheme : "")).ToLowerInvariant();
        foreach (var rule in catalog.tagRules)
        {
            if (rule.keywords == null || !rule.keywords.Any(word => sources.Contains(word.ToLowerInvariant()))) continue;
            if (!result.values.Contains(rule.tag)) result.values.Add(rule.tag);
            switch (rule.dimension)
            {
                case "genre": result.genre = rule.tag; break;
                case "mood": result.mood = rule.tag; break;
                case "theme": result.theme = rule.tag; break;
                case "visual": result.visual = rule.tag; break;
            }
        }
        if (context.bpm >= 155) result.values.Add("fast");
        if (context.bpm > 0 && context.bpm < 100) result.values.Add("slow");
        if (context.darkness > 60) result.values.Add("dark");
        if (context.aggression > 70) result.values.Add("aggressive");
        if (context.cuteness > 60) result.values.Add("cute");
        if (!string.IsNullOrEmpty(context.key) && context.key.EndsWith("m", StringComparison.OrdinalIgnoreCase))
            result.values.Add("minor");
        if (context.beatScore >= 80) result.values.Add("polished");
        if (context.vocalScore >= 75) result.values.Add("vocal");
        result.values.AddRange(new[] { result.genre, result.mood, result.theme, result.visual, result.energy,
            context.taskRelease ? "task" : "free" });
        result.values = result.values.Distinct().ToList();
        return result;
    }

    public static AlbumCoverChaosBand ChaosBand(float chaos, AlbumCoverCatalog catalog)
    {
        return catalog.chaosBands.Where(b => b.min <= Mathf.Clamp(chaos, 0f, 100f))
            .OrderBy(b => b.min).Last();
    }

    private static T Pick<T>(IList<T> candidates, Func<T, float> weight, AlbumCoverRandom random)
    {
        if (candidates.Count == 0) throw new InvalidOperationException("Album cover catalog has an empty required pool.");
        var total = candidates.Sum(item => Math.Max(.001f, weight(item)));
        var cursor = random.Value() * total;
        foreach (var item in candidates)
        {
            cursor -= Math.Max(.001f, weight(item));
            if (cursor < 0) return item;
        }
        return candidates[candidates.Count - 1];
    }

    private static float TaggedWeight(float weight, string[] tags, AlbumCoverVisualTags visual, AlbumCoverCatalog catalog)
    {
        return weight * (1f + catalog.tagBoost * (tags == null ? 0 : tags.Count(visual.values.Contains)));
    }

    public static AlbumCoverData GenerateAlbumCoverConfig(AlbumCoverContext context, AlbumCoverCatalog catalog,
        int seed, IEnumerable<AlbumCoverData> parents = null)
    {
        var random = new AlbumCoverRandom(seed);
        var tags = CalculateVisualTags(context, catalog);
        var band = ChaosBand(tags.chaos, catalog);
        var composition = Pick(catalog.compositions,
            c => Mathf.Max(.01f, c.weight + c.chaosWeight * tags.chaos / 100f), random);
        var palette = Pick(catalog.palettes, p => TaggedWeight(p.weight, p.tags, tags, catalog), random);
        var parentList = (parents ?? Enumerable.Empty<AlbumCoverData>())
            .Where(p => p != null && p.version == 1 && p.layers != null && p.layers.Count > 0)
            .Distinct().ToList();
        // Keep one recognizable visual anchor, rather than independently rolling
        // every feature and occasionally losing all resemblance to the sources.
        var anchors = parentList.Where(p => ParentLayer(p, "subject", catalog) != null).ToList();
        var anchor = anchors.Count == 0 ? null : anchors[random.Range(0, anchors.Count)];
        if (anchor != null)
        {
            composition = catalog.compositions.Find(c => c.id == anchor.composition) ?? composition;
            palette = catalog.palettes.Find(p => p.id == anchor.palette) ?? palette;
        }
        var result = new AlbumCoverData
        {
            seed = seed, size = catalog.size, catalogVersion = catalog.version, tags = tags,
            composition = composition.id, palette = palette.id, title = context.title ?? "UNTITLED",
            printedTitle = PrintableTitle(context.title, seed)
        };
        // With several source covers, the background carries a second parent's
        // identity while the anchor supplies the subject, palette and layout.
        var backgroundParents = parentList.Where(p => p != anchor &&
            ParentLayer(p, "background", catalog) != null).ToList();
        var backgroundParent = anchor != null && backgroundParents.Count > 0
            ? backgroundParents[random.Range(0, backgroundParents.Count)] : null;

        Func<string, AlbumCoverAsset> select = category =>
        {
            // Inherit resolved IDs, never hold a reference to a parent's mutable recipe.
            var parent = category == "subject" ? anchor : category == "background" ? backgroundParent : null;
            if (parent == null && (category == "background" || category == "texture") &&
                parentList.Count > 0 && random.Chance(catalog.inheritanceChance))
            {
                var candidates = parentList.Where(p => ParentLayer(p, category, catalog) != null).ToList();
                if (candidates.Count > 0) parent = candidates[random.Range(0, candidates.Count)];
            }
            var inherited = ParentLayer(parent, category, catalog);
            if (inherited != null)
            {
                var key = parent.seed.ToString(System.Globalization.CultureInfo.InvariantCulture);
                if (!result.inheritedFrom.Contains(key)) result.inheritedFrom.Add(key);
                return catalog.assets.Find(a => a.id == inherited.assetId && a.category == category);
            }
            return Pick(catalog.assets.Where(a => a.category == category).ToList(),
                a => TaggedWeight(a.weight, a.tags, tags, catalog), random);
        };
        result.layers.Add(new AlbumCoverLayer { assetId = select("background").id, category = "background",
            x = 0, y = 0, width = 1, height = 1 });
        AddLayer(result, select("subject"), composition.subject, band, random, false);
        if (anchor != null)
        {
            var source = ParentLayer(anchor, "subject", catalog);
            var subject = result.layers[result.layers.Count - 1];
            // Preserve the silhouette and placement, but leave a small amount of
            // seed-driven movement. Decorations, typography and effects stay new.
            subject.x = Mathf.Lerp(source.x, subject.x, .2f);
            subject.y = Mathf.Lerp(source.y, subject.y, .2f);
            subject.width = Mathf.Lerp(source.width, subject.width, .2f);
            subject.height = Mathf.Lerp(source.height, subject.height, .2f);
            subject.rotation = Mathf.Lerp(source.rotation, subject.rotation, .2f);
            subject.flip = source.flip;
            subject.tint = source.tint;
            subject.opacity = source.opacity;
        }
        var objects = random.Range(band.objectMin, band.objectMax + 1);
        var symbols = random.Range(band.symbolMin, band.symbolMax + 1);
        for (var i = 0; i < objects; i++) AddLayer(result, select("object"), composition.objects, band, random, true);
        for (var i = 0; i < symbols; i++) AddLayer(result, select("symbol"), composition.symbols, band, random, true);
        if (random.Chance(band.memeChance))
        {
            var extraCount = random.Range(band.extraMin, band.extraMax + 1);
            for (var i = 0; i < extraCount; i++)
            {
                var asset = select("meme");
                AddLayer(result, asset, composition.objects, band, random, true);
                var layer = result.layers[result.layers.Count - 1];
                layer.x = random.Range(-band.distortion, .82f);
                layer.y = random.Range(-band.distortion, .80f);
                layer.width = random.Range(.18f, .52f + band.distortion);
                layer.height = layer.width * random.Range(1f - band.distortion, 1f + band.distortion);
            }
        }
        var graphic = select("graphic");
        AddLayer(result, graphic, composition.graphic, band, random, false);
        result.layers[result.layers.Count - 1].opacity = .26f + tags.chaos / 250f;
        if (random.Chance(.72f))
        {
            if (tags.chaos >= 70 && random.Chance(.65f))
                result.printedTitle = catalog.brokenTitles[random.Range(0, catalog.brokenTitles.Length)];
            result.layers.Add(new AlbumCoverLayer { category = "text", text = result.printedTitle,
                x = composition.text.x, y = composition.text.y, width = composition.text.width,
                height = composition.text.height, tint = palette.light });
        }
        if (random.Chance(.55f)) result.layers.Add(new AlbumCoverLayer { category = "text",
            text = catalog.metadata[random.Range(0, catalog.metadata.Length)], x = .07f, y = .89f,
            width = .7f, height = .055f, tint = palette.accent });
        result.layers.Add(new AlbumCoverLayer { category = "texture", assetId = select("texture").id,
            width = 1, height = 1, opacity = band.textureOpacity });
        foreach (var effect in band.effects ?? Array.Empty<string>())
            result.effects.Add(new AlbumCoverEffect { id = effect, strength = band.effectStrength });
        foreach (var rule in catalog.effectRules)
            if (tags.values.Contains(rule.tag) && random.Chance(rule.chance))
                foreach (var effect in rule.effects)
                    if (!result.effects.Any(e => e.id == effect))
                        result.effects.Add(new AlbumCoverEffect { id = effect, strength = rule.strength });
        return result;
    }

    private static AlbumCoverLayer ParentLayer(AlbumCoverData parent, string category, AlbumCoverCatalog catalog)
    {
        return parent?.layers?.FirstOrDefault(l => l != null && l.category == category &&
            catalog.assets.Any(a => a.id == l.assetId && a.category == category));
    }

    private static void AddLayer(AlbumCoverData target, AlbumCoverAsset asset, AlbumCoverPlacement placement,
        AlbumCoverChaosBand band, AlbumCoverRandom random, bool scatter)
    {
        var jitter = placement.jitter + band.jitter;
        var size = random.Range(.88f, 1.12f);
        target.layers.Add(new AlbumCoverLayer
        {
            category = asset.category, assetId = asset.id,
            x = placement.x + random.Range(-jitter, jitter) + (scatter ? random.Range(-.15f, .18f) : 0),
            y = placement.y + random.Range(-jitter, jitter) + (scatter ? random.Range(-.14f, .20f) : 0),
            width = placement.width * size, height = placement.height * size,
            rotation = random.Range(-band.rotation, band.rotation), flip = random.Chance(.35f)
        });
    }

    private static string PrintableTitle(string title, int seed)
    {
        var value = (title ?? "").Replace(".wav", "").ToUpperInvariant();
        // CJK file names remain intact in song data and UI. The cover's tiny
        // local bitmap font uses an intentional filename-style fallback.
        if (value.Any(c => c > 126)) return "UNTITLED_" + ((uint)seed % 100).ToString("00");
        return string.IsNullOrWhiteSpace(value) ? "UNTITLED" : value.Substring(0, Math.Min(value.Length, 36));
    }

    public static void ValidateCatalog(AlbumCoverCatalog catalog)
    {
        if (catalog == null || catalog.size != 512 || string.IsNullOrEmpty(catalog.version))
            throw new InvalidOperationException("Invalid album cover catalog/version/size.");
        if (catalog.assets.Select(a => a.id).Distinct().Count() != catalog.assets.Count)
            throw new InvalidOperationException("Duplicate album cover asset IDs.");
        foreach (var category in new[] { "background", "subject", "object", "symbol", "meme", "graphic", "texture" })
            if (!catalog.assets.Any(a => a.category == category)) throw new InvalidOperationException("Empty cover pool: " + category);
        if (catalog.compositions.Count < 8 || catalog.palettes.Count == 0 || !catalog.chaosBands.Any(b => b.min == 0))
            throw new InvalidOperationException("Missing cover composition/palette/chaos rules.");
        foreach (var asset in catalog.assets)
            if (asset.width <= 0 || asset.height <= 0 || asset.x < 0 || asset.y < 0 || string.IsNullOrEmpty(asset.resource))
                throw new InvalidOperationException("Invalid cover atlas region: " + asset.id);
    }
}
