using System;
using System.Collections.Generic;
using System.Linq;

public sealed class ChaosReactionGenerator
{
    private static readonly ReleaseTheme[] Themes =
    {
        ReleaseTheme.Cat, ReleaseTheme.Dog, ReleaseTheme.Printer,
        ReleaseTheme.Microwave, ReleaseTheme.Horse, ReleaseTheme.Fish,
        ReleaseTheme.Anime, ReleaseTheme.Windows, ReleaseTheme.JPEG,
        ReleaseTheme.Corruption, ReleaseTheme.StockPhoto,
        ReleaseTheme.Classical, ReleaseTheme.Y2K, ReleaseTheme.RandomFile,
        ReleaseTheme.Office, ReleaseTheme.Unknown
    };

    private readonly ChaosReactionConfig config;
    private readonly FakeGenreGenerator fakeGenreGenerator;
    private readonly CoverTemplateDatabase coverTemplates;

    public ChaosReactionGenerator(ChaosReactionConfig config,
        FakeGenreGenerator fakeGenreGenerator,
        CoverTemplateDatabase coverTemplates)
    {
        this.config = config;
        this.fakeGenreGenerator = fakeGenreGenerator;
        this.coverTemplates = coverTemplates;
    }

    public ReleaseReactionProfile Generate(string releaseId,
        ChaosAudioFeatureData features, int baseCommentCount, bool english,
        ReleaseMemoryData previous, int seed,
        ChaosGenerationOptions options = null,
        ISet<string> recentCommentTemplateIds = null,
        ISet<string> recentCommentTexts = null)
    {
        features ??= new ChaosAudioFeatureData();
        features.Normalize();
        options ??= new ChaosGenerationOptions();
        var actualSeed = options.useFixedSeed ? options.fixedSeed : seed;
        var random = new ReactionRandomContext(actualSeed);
        var level = options.forceChaosLevel ? options.chaosLevel :
            CalculateChaosLevel(features.chaosScore);
        var profile = new ReleaseReactionProfile
        {
            releaseId = releaseId,
            seed = actualSeed,
            chaosLevel = level,
            originalTitle = features.playerSongTitle,
            displayTitle = features.playerSongTitle
        };

        // Generation order is intentional. Theme is the shared anchor read by
        // genre, title, comments and cover instead of each subsystem rerolling.
        profile.theme = options.forceTheme ? options.theme :
            GenerateTheme(level, features, random);
        profile.outcome = NormalizeOutcome(options.forceOutcome
            ? options.outcome
            : Parse<ReleaseOutcomeType>(random.PickWeighted(
                config.OutcomeWeights(level)), ReleaseOutcomeType.Normal));
        GenerateScores(profile, random);
        profile.coverMode = options.forceCoverMode ? options.coverMode :
            Parse<CoverInterpretationMode>(random.PickWeighted(
                config.CoverModeWeights(level)), CoverInterpretationMode.Normal);
        var levelConfig = config.ForLevel(level);
        profile.fakeGenre = random.Chance(levelConfig.fakeGenreChance)
            ? fakeGenreGenerator.Generate(profile.theme, random) : "";
        profile.displayTitle = random.Chance(levelConfig.titleCorruptionChance)
            ? CorruptTitle(profile.originalTitle, random) : profile.originalTitle;
        profile.memorableElement = MemorableElement(features, profile, random);
        GenerateEvents(profile, features, random);
        profile.viralPhrase = ViralPhrase(profile, features, random);
        profile.comments = new ChaosCommentGenerator(config,
            CommentTemplateDatabase.Load(english), english).Generate(profile,
            features, previous, baseCommentCount, random,
            recentCommentTemplateIds, recentCommentTexts);
        profile.coverData = new ChaosCoverGenerator(coverTemplates).Generate(
            profile.coverMode, profile.theme, random);
        return profile;
    }

    public ChaosLevel CalculateChaosLevel(float chaos)
    {
        foreach (var level in config.levels.OrderBy(item => item.maxChaos))
            if (chaos <= level.maxChaos && Enum.TryParse(level.level, true,
                    out ChaosLevel parsed)) return parsed;
        return ChaosLevel.CultEvent;
    }

    private ReleaseTheme GenerateTheme(ChaosLevel level,
        ChaosAudioFeatureData features, ReactionRandomContext random)
    {
        if (random.Chance(config.ForLevel(level).noneThemeChance))
            return ReleaseTheme.None;
        var weights = Themes.Select(theme => new NamedWeight
            { id = theme.ToString(), weight = 1f }).ToList();
        foreach (var rule in config.themeFeatureWeights)
        {
            if (!FeatureMatches(features, rule.feature)) continue;
            var weight = weights.Find(item => string.Equals(item.id, rule.theme,
                StringComparison.OrdinalIgnoreCase));
            if (weight != null) weight.weight *= Math.Max(1f, rule.multiplier);
        }
        return Parse<ReleaseTheme>(random.PickWeighted(weights),
            ReleaseTheme.Unknown);
    }

    private static bool FeatureMatches(ChaosAudioFeatureData features,
        string feature)
    {
        if (string.IsNullOrWhiteSpace(feature)) return false;
        var normalized = feature.Trim().ToLowerInvariant();
        if (normalized.StartsWith("sfx:"))
            return features.sfxTypes.Exists(item => string.Equals(item,
                normalized.Substring(4), StringComparison.OrdinalIgnoreCase));
        return features.inheritedTraits.Exists(item => string.Equals(item,
            normalized, StringComparison.OrdinalIgnoreCase)) ||
            features.strangeEvents.Exists(item => string.Equals(item,
                normalized, StringComparison.OrdinalIgnoreCase));
    }

    private static void GenerateScores(ReleaseReactionProfile profile,
        ReactionRandomContext random)
    {
        profile.hateScore = random.Range(5f, 65f);
        profile.confusionScore = random.Range(5f, 65f);
        profile.memeScore = random.Range(0f, 45f);
        profile.cultScore = random.Range(0f, 25f);
        switch (profile.outcome)
        {
            case ReleaseOutcomeType.Normal:
                profile.hateScore = random.Range(0f, 28f);
                profile.confusionScore = random.Range(0f, 30f);
                break;
            case ReleaseOutcomeType.Hated:
                profile.hateScore = random.Range(70f, 100f);
                profile.confusionScore = random.Range(20f, 70f);
                profile.memeScore = random.Range(0f, 30f);
                break;
            case ReleaseOutcomeType.Confusing:
                profile.confusionScore = random.Range(72f, 100f);
                profile.memeScore = random.Range(10f, 55f);
                break;
            case ReleaseOutcomeType.IronicHit:
                profile.confusionScore = random.Range(45f, 88f);
                profile.memeScore = random.Range(52f, 86f);
                break;
            case ReleaseOutcomeType.Meme:
                profile.memeScore = random.Range(75f, 100f);
                profile.confusionScore = random.Range(40f, 90f);
                profile.hateScore = random.Range(12f, 94f);
                break;
            case ReleaseOutcomeType.Cult:
                profile.cultScore = random.Range(82f, 100f);
                profile.confusionScore = random.Range(30f, 85f);
                break;
        }
    }

    private static ReleaseOutcomeType NormalizeOutcome(
        ReleaseOutcomeType outcome)
    {
#pragma warning disable CS0618
        return outcome == ReleaseOutcomeType.Ignored
            ? ReleaseOutcomeType.Normal : outcome;
#pragma warning restore CS0618
    }

    private void GenerateEvents(ReleaseReactionProfile profile,
        ChaosAudioFeatureData features, ReactionRandomContext random)
    {
        var chaosBonus = Math.Max(0f, Math.Min(.08f,
            features.chaosScore / 100f * .08f));
        var memorableBonus = profile.memorableElement == "unknown" ? 0f : .05f;
        var coverBonus = profile.coverMode == CoverInterpretationMode.Meme ||
                         profile.coverMode == CoverInterpretationMode.Corrupted
            ? .04f : 0f;
        var outcomeBonus = profile.outcome == ReleaseOutcomeType.Meme ? .05f :
            profile.outcome == ReleaseOutcomeType.IronicHit ? .025f : 0f;
        var memeChance = Math.Min(config.maximumMemeChance,
            .01f + chaosBonus + memorableBonus + coverBonus + outcomeBonus);
        profile.becameMeme = random.Chance(memeChance);
        var cultChance = .002f + profile.cultScore / 100f * .025f +
            (profile.outcome == ReleaseOutcomeType.Cult ? .035f : 0f) +
            (profile.becameMeme ? .008f : 0f);
        profile.becameCult = random.Chance(Math.Min(config.maximumCultChance,
            cultChance));
    }

    private static string MemorableElement(ChaosAudioFeatureData features,
        ReleaseReactionProfile profile, ReactionRandomContext random)
    {
        if (features.sfxTypes.Count > 0)
        {
            var recognizable = features.sfxTypes.Where(value =>
                Themes.Any(theme => string.Equals(theme.ToString(), value,
                    StringComparison.OrdinalIgnoreCase))).ToList();
            return NormalizeFeature(random.Pick(recognizable.Count > 0
                ? recognizable : features.sfxTypes)) + "_sound";
        }
        if (features.repetitionAmount > .70f) return "repeated_vocal";
        if (features.clippingAmount > .70f) return "broken_808";
        if (features.strangeEvents.Count > 0)
            return NormalizeFeature(random.Pick(features.strangeEvents));
        if (profile.theme != ReleaseTheme.None && random.Chance(.55f))
            return "weird_cover_" + profile.theme.ToString().ToLowerInvariant();
        if (!string.IsNullOrWhiteSpace(features.playerSongTitle) &&
            random.Chance(.25f)) return "track_title";
        return "unknown";
    }

    private static string ViralPhrase(ReleaseReactionProfile profile,
        ChaosAudioFeatureData features, ReactionRandomContext random)
    {
        if (profile.outcome != ReleaseOutcomeType.Meme &&
            profile.outcome != ReleaseOutcomeType.Cult &&
            !profile.becameMeme && !profile.becameCult) return "";
        var phrases = new List<string> { "never delete this", "THAT PART" };
        if (features.sfxTypes.Count > 0)
            phrases.Add("THE " + random.Pick(features.sfxTypes).ToUpperInvariant());
        if (!string.IsNullOrWhiteSpace(profile.fakeGenre))
            phrases.Add(profile.fakeGenre.ToLowerInvariant());
        if (features.durationSeconds > 10f)
        {
            var second = random.Range(8, Math.Max(9, (int)features.durationSeconds));
            phrases.Add((second / 60) + ":" + (second % 60).ToString("00"));
        }
        return random.Pick(phrases);
    }

    private static string CorruptTitle(string original,
        ReactionRandomContext random)
    {
        var stem = string.IsNullOrWhiteSpace(original) ? "Untitled" : original;
        var variants = new[]
        {
            stem + " FINAL", stem + "_final", stem + " (real)",
            stem + " [OFFICIAL AUDIO]", stem + " 2", "Untitled 7",
            "final_final_REAL.wav"
        };
        return random.Pick(variants);
    }

    private static string NormalizeFeature(string value) =>
        string.IsNullOrWhiteSpace(value) ? "unknown" : value.Trim()
            .ToLowerInvariant().Replace(' ', '_');

    private static T Parse<T>(string value, T fallback) where T : struct =>
        Enum.TryParse(value, true, out T parsed) ? parsed : fallback;
}
