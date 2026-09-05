using System;

public sealed class ChaosReactionManager
{
    public const float MinimumSpecializedReactionChaos = 35f;

    private static ChaosReactionManager instance;
    public static ChaosReactionManager Instance => instance ??=
        new ChaosReactionManager(ChaosReactionConfigLoader.Load());

    public readonly ReleaseMemoryManager Memory = new ReleaseMemoryManager();
    private readonly ChaosReactionConfig config;
    private readonly ChaosReactionGenerator generator;

    public ChaosReactionManager(ChaosReactionConfig config)
    {
        this.config = config ?? throw new ArgumentNullException(nameof(config));
        config.Validate();
        Memory.Configure(config.recentMemoryLimit);
        generator = new ChaosReactionGenerator(config,
            FakeGenreGenerator.Load(), CoverTemplateDatabase.Load());
    }

    public ReleaseReactionProfile GenerateReaction(string releaseId,
        ChaosAudioFeatureData audioFeatureData, int baseCommentCount,
        bool english, int releaseOrder,
        ChaosGenerationOptions options = null)
    {
        if (string.IsNullOrWhiteSpace(releaseId))
            throw new ArgumentException("A stable release ID is required.", nameof(releaseId));
        audioFeatureData ??= new ChaosAudioFeatureData();
        audioFeatureData.Normalize();
        var seed = options != null && options.useFixedSeed
            ? options.fixedSeed
            : ChaosStableHash.Of(releaseId + "|" + audioFeatureData.playerSongTitle +
                                 "|" + DateTime.UtcNow.Ticks);
        var previous = Memory.PreviousRelease();
        var profile = generator.Generate(releaseId, audioFeatureData,
            baseCommentCount, english, previous, seed, options,
            Memory.RecentCommentTemplateIds(), Memory.RecentCommentTexts());
        Memory.Record(profile, audioFeatureData, releaseOrder);
        return profile;
    }

    public ReleaseReactionProfile RegenerateWithSeed(string releaseId,
        ChaosAudioFeatureData audioFeatureData, int baseCommentCount,
        bool english, int seed, ChaosGenerationOptions options = null)
    {
        options ??= new ChaosGenerationOptions();
        options.useFixedSeed = true;
        options.fixedSeed = seed;
        return generator.Generate(releaseId, audioFeatureData,
            baseCommentCount, english, Memory.PreviousRelease(), seed, options,
            Memory.RecentCommentTemplateIds(), Memory.RecentCommentTexts());
    }

    public ChaosLevel CalculateChaosLevel(float chaos) =>
        generator.CalculateChaosLevel(chaos);

    public bool HasRecentMemeRelease() => Memory.HasRecentMemeRelease();
    public ReleaseMemoryData GetRecentMemeRelease() =>
        Memory.GetRecentMemeRelease();
    public bool HasCultRelease() => Memory.HasCultRelease();
    public ReleaseMemoryData GetCultRelease() => Memory.GetCultRelease();

    public static bool ShouldUseSpecializedReaction(float chaos) =>
        !float.IsNaN(chaos) && chaos >= MinimumSpecializedReactionChaos;
}
