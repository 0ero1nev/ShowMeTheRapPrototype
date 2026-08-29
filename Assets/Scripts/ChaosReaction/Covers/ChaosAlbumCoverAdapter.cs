using System;
using System.Linq;

public static class ChaosAlbumCoverAdapter
{
    public static void Apply(AlbumCoverData cover,
        ReleaseReactionProfile profile)
    {
        if (cover == null || profile?.coverData == null) return;
        cover.title = profile.displayTitle;
        cover.printedTitle = profile.displayTitle;
        cover.tags ??= new AlbumCoverVisualTags();
        cover.tags.values ??= new System.Collections.Generic.List<string>();
        AddTag(cover, "reaction:" + profile.coverMode.ToString().ToLowerInvariant());
        if (profile.theme != ReleaseTheme.None)
            AddTag(cover, "theme:" + profile.theme.ToString().ToLowerInvariant());
        if (!string.IsNullOrWhiteSpace(profile.fakeGenre))
            AddTag(cover, profile.fakeGenre.ToLowerInvariant());

        switch (profile.coverMode)
        {
            case CoverInterpretationMode.LowEffort:
                MakeLowEffort(cover, profile);
                break;
            case CoverInterpretationMode.Overdesigned:
                AddText(cover, profile.displayTitle, .04f, .05f, .92f, .10f);
                AddText(cover, "PARENTAL ADVISORY", .54f, .82f, .40f, .10f);
                AddText(cover, profile.coverData.randomText, .08f, .72f, .60f, .08f);
                break;
            case CoverInterpretationMode.Corrupted:
                AddEffect(cover, "glitch", .78f);
                AddEffect(cover, "rgb_shift", .72f);
                DuplicateSubject(cover, .045f, -.025f);
                AddText(cover, profile.coverData.randomText, .08f, .86f, .80f, .08f);
                break;
            case CoverInterpretationMode.Meme:
                AddText(cover, profile.coverData.randomText, .04f, .04f, .92f, .13f);
                AddEffect(cover, "jpeg", .55f);
                break;
            case CoverInterpretationMode.WrongGenre:
                AddTag(cover, "deliberately_wrong_genre");
                break;
            case CoverInterpretationMode.AccidentalMasterpiece:
                cover.effects.RemoveAll(effect => effect != null &&
                    effect.strength > .45f);
                break;
        }
    }

    private static void MakeLowEffort(AlbumCoverData cover,
        ReleaseReactionProfile profile)
    {
        var background = cover.layers.FirstOrDefault(layer =>
            layer != null && layer.category == "background");
        var subject = cover.layers.FirstOrDefault(layer =>
            layer != null && layer.category == "subject");
        cover.layers.Clear();
        if (background != null) cover.layers.Add(background);
        if (subject != null)
        {
            subject.x = .42f;
            subject.y = .38f;
            subject.width = .16f;
            subject.height = .16f;
            subject.rotation = 0f;
            cover.layers.Add(subject);
        }
        AddText(cover, profile.displayTitle, .30f, .70f, .40f, .08f);
    }

    private static void DuplicateSubject(AlbumCoverData cover,
        float xOffset, float yOffset)
    {
        var source = cover.layers.FirstOrDefault(layer =>
            layer != null && layer.category == "subject");
        if (source == null) return;
        cover.layers.Add(new AlbumCoverLayer
        {
            assetId = source.assetId,
            category = source.category,
            text = source.text,
            x = source.x + xOffset,
            y = source.y + yOffset,
            width = source.width,
            height = source.height,
            rotation = source.rotation,
            opacity = .56f,
            flip = source.flip,
            tint = source.tint
        });
    }

    private static void AddText(AlbumCoverData cover, string text,
        float x, float y, float width, float height)
    {
        if (string.IsNullOrWhiteSpace(text)) return;
        cover.layers.Add(new AlbumCoverLayer
        {
            category = "text", text = text, x = x, y = y,
            width = width, height = height, tint = "#FFFFFF"
        });
    }

    private static void AddEffect(AlbumCoverData cover, string id,
        float strength)
    {
        if (cover.effects.Exists(effect => effect != null && effect.id == id)) return;
        cover.effects.Add(new AlbumCoverEffect { id = id, strength = strength });
    }

    private static void AddTag(AlbumCoverData cover, string value)
    {
        if (!cover.tags.values.Contains(value)) cover.tags.values.Add(value);
    }
}
