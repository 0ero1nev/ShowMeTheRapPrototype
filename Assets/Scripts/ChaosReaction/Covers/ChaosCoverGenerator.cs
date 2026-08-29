using System;

public sealed class ChaosCoverGenerator
{
    private readonly CoverTemplateDatabase database;

    public ChaosCoverGenerator(CoverTemplateDatabase database)
    {
        this.database = database;
    }

    public CoverReactionData Generate(CoverInterpretationMode mode,
        ReleaseTheme theme, ReactionRandomContext random)
    {
        var template = database.For(mode) ?? database.For(CoverInterpretationMode.Normal);
        var result = new CoverReactionData
        {
            mode = mode,
            theme = theme,
            typographyStyle = random.Pick(template.typography),
            layoutStyle = random.Pick(template.layouts),
            lowResolution = mode == CoverInterpretationMode.Corrupted ||
                            mode == CoverInterpretationMode.Meme ||
                            mode == CoverInterpretationMode.LowEffort && random.Chance(.45f),
            badCrop = mode == CoverInterpretationMode.Corrupted ||
                      mode == CoverInterpretationMode.LowEffort && random.Chance(.55f),
            duplicatedImage = mode == CoverInterpretationMode.Overdesigned ||
                              mode == CoverInterpretationMode.Corrupted,
            wrongAspect = mode == CoverInterpretationMode.LowEffort && random.Chance(.35f),
            hasFakeSticker = mode == CoverInterpretationMode.Overdesigned ||
                             mode == CoverInterpretationMode.Meme,
            hasRandomText = mode == CoverInterpretationMode.Overdesigned ||
                            mode == CoverInterpretationMode.Corrupted ||
                            mode == CoverInterpretationMode.Meme
        };
        result.foregroundElements.Add(random.Pick(template.foreground));
        result.backgroundElements.Add(random.Pick(template.background));
        if (theme != ReleaseTheme.None)
            result.foregroundElements.Add("theme:" + theme.ToString().ToLowerInvariant());
        if (result.hasRandomText && template.randomText.Count > 0)
            result.randomText = random.Pick(template.randomText);
        return result;
    }
}
