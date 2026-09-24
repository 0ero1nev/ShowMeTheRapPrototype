using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEngine;

public enum AlchemyVibeDimension
{
    Emotional,
    Dreamy,
    Dark,
    Energetic,
    Aggressive,
    Catchy,
    Digital,
    OldSchool
}

public enum AlchemyIngredientId
{
    Cola,
    Chili,
    Sugar,
    Coffee,
    Sedative
}

[Serializable]
public sealed class AlchemyVibeVector
{
    public float emotional;
    public float dreamy;
    public float dark;
    public float energetic;
    public float aggressive;
    public float catchy;
    public float digital;
    public float oldSchool;

    public AlchemyVibeVector() { }

    public AlchemyVibeVector(float emotional, float dreamy, float dark,
        float energetic, float aggressive, float catchy, float digital,
        float oldSchool)
    {
        this.emotional = emotional;
        this.dreamy = dreamy;
        this.dark = dark;
        this.energetic = energetic;
        this.aggressive = aggressive;
        this.catchy = catchy;
        this.digital = digital;
        this.oldSchool = oldSchool;
    }

    public float Get(AlchemyVibeDimension dimension)
    {
        switch (dimension)
        {
            case AlchemyVibeDimension.Emotional: return emotional;
            case AlchemyVibeDimension.Dreamy: return dreamy;
            case AlchemyVibeDimension.Dark: return dark;
            case AlchemyVibeDimension.Energetic: return energetic;
            case AlchemyVibeDimension.Aggressive: return aggressive;
            case AlchemyVibeDimension.Catchy: return catchy;
            case AlchemyVibeDimension.Digital: return digital;
            case AlchemyVibeDimension.OldSchool: return oldSchool;
            default: return 0f;
        }
    }

    public void Add(AlchemyVibeVector other)
    {
        if (other == null) return;
        emotional += other.emotional;
        dreamy += other.dreamy;
        dark += other.dark;
        energetic += other.energetic;
        aggressive += other.aggressive;
        catchy += other.catchy;
        digital += other.digital;
        oldSchool += other.oldSchool;
    }

    public void MultiplyAndClamp(float multiplier)
    {
        emotional = Mathf.Clamp(emotional * multiplier, 0f, 100f);
        dreamy = Mathf.Clamp(dreamy * multiplier, 0f, 100f);
        dark = Mathf.Clamp(dark * multiplier, 0f, 100f);
        energetic = Mathf.Clamp(energetic * multiplier, 0f, 100f);
        aggressive = Mathf.Clamp(aggressive * multiplier, 0f, 100f);
        catchy = Mathf.Clamp(catchy * multiplier, 0f, 100f);
        digital = Mathf.Clamp(digital * multiplier, 0f, 100f);
        oldSchool = Mathf.Clamp(oldSchool * multiplier, 0f, 100f);
    }
}

[Serializable]
public sealed class AlchemyBaseDrugDefinition
{
    public string id;
    public string displayName;
    public AlchemyVibeVector vibe;
}

[Serializable]
public sealed class AlchemyIngredientDefinition
{
    public AlchemyIngredientId id;
    public int foodMixIndex;
    public string displayName;
    public AlchemyVibeVector vibe;
}

[Serializable]
public sealed class AlchemyVibeRequirement
{
    public AlchemyVibeDimension dimension;
    public bool hasMinValue;
    public float minValue;
    public bool hasMaxValue;
    // Upper bounds are exclusive, allowing requirements such as Energy < 28.
    public float maxValue;
}

[Serializable]
public sealed class AlchemySfxDefinition
{
    public string id;
    public string displayName;
    public string displayNameZh;
    public string resourcePath;
    [NonSerialized] public AudioClip audioClip;
    [NonSerialized] private AudioClip sourceAudioClip;
    public float insertStartTime;
    public float insertDuration;
    // Used only after unlock by the existing normal-song Vibe pipeline.
    public VibeProfile musicVibe = new VibeProfile();
    public AlchemyVibeRequirement[] vibeRequirements =
        new AlchemyVibeRequirement[0];
    public int minimumDose;
    public AlchemyIngredientId[] requiredIngredients =
        new AlchemyIngredientId[0];
    public AlchemyIngredientId[] forbiddenIngredients =
        new AlchemyIngredientId[0];
    public int priority;
    public SfxRarity rarity;

    public int RequirementSpecificity =>
        (vibeRequirements?.Sum(item => item == null ? 0 :
            (item.hasMinValue ? 1 : 0) + (item.hasMaxValue ? 1 : 0)) ?? 0) +
        (requiredIngredients?.Length ?? 0) +
        (forbiddenIngredients?.Length ?? 0);

    public AudioClip LoadClip()
    {
        if (audioClip != null) return audioClip;
        if (sourceAudioClip == null && !string.IsNullOrWhiteSpace(resourcePath))
            sourceAudioClip = Resources.Load<AudioClip>(resourcePath);
        if (sourceAudioClip == null) return null;
        audioClip = insertDuration > 0f
            ? CreateInsertRange(sourceAudioClip, insertStartTime,
                insertDuration, id)
            : sourceAudioClip;
        return audioClip;
    }

    public static AudioClip CreateInsertRange(AudioClip source,
        float startTime, float duration, string clipId = null)
    {
        if (source == null || duration <= 0f) return source;
        if (source.loadState == AudioDataLoadState.Unloaded &&
            !source.LoadAudioData()) return source;
        if (source.loadState != AudioDataLoadState.Loaded) return source;
        var startFrame = Mathf.Clamp(Mathf.FloorToInt(
            Mathf.Max(0f, startTime) * source.frequency), 0,
            Mathf.Max(0, source.samples - 1));
        var requestedFrames = Mathf.Max(1,
            Mathf.RoundToInt(duration * source.frequency));
        var frameCount = Mathf.Min(requestedFrames,
            source.samples - startFrame);
        var samples = new float[frameCount * source.channels];
        if (!source.GetData(samples, startFrame)) return source;
        var result = AudioClip.Create((clipId ?? source.name) + " Insert",
            frameCount, source.channels, source.frequency, false);
        if (!result.SetData(samples, 0))
        {
            UnityEngine.Object.Destroy(result);
            return source;
        }
        return result;
    }

    public SfxDefinition ToLibraryDefinition()
    {
        return new SfxDefinition
        {
            id = id,
            displayNameZh = displayNameZh,
            displayNameEn = displayName,
            resourcePath = resourcePath,
            source = SfxSource.AlteredDiscovery,
            rarity = rarity,
            clip = LoadClip()
        };
    }
}

public sealed class AlchemyVibeResult
{
    public int dose;
    public float doseMultiplier;
    public AlchemyVibeVector finalVibe;
    public List<AlchemyIngredientId> ingredients =
        new List<AlchemyIngredientId>();
    public List<AlchemySfxDefinition> eligibleSfx =
        new List<AlchemySfxDefinition>();
    public AlchemySfxDefinition selectedSfx;
    public bool selectedWasLocked;
    public bool selectedAlreadyUnlocked;
    public Dictionary<string, string> eligibleReasons =
        new Dictionary<string, string>(StringComparer.Ordinal);
    public Dictionary<string, string> rejectedReasons =
        new Dictionary<string, string>(StringComparer.Ordinal);
}

/// <summary>
/// Hidden, data-driven recipe evaluation. It is deliberately independent of
/// song VibeProfile and all visual modifier strength calculations.
/// </summary>
public static class AlchemyVibeSystem
{
    public const string DefaultBaseDrugId = "BASE_DRUG_A";
    private const string AudioRoot = "Audio/AlchemySfx/";

    private static readonly float[] DoseMultipliers =
        { 1f, 1f, 1.35f, 1.75f, 2.25f };

    private static readonly AlchemyBaseDrugDefinition[] BaseDrugs =
    {
        new AlchemyBaseDrugDefinition
        {
            id = DefaultBaseDrugId,
            displayName = "Base Drug A",
            vibe = V(2, 6, 2, 1, 0, 2, 3, 0)
        }
    };

    private static readonly AlchemyIngredientDefinition[] Ingredients =
    {
        Ingredient(AlchemyIngredientId.Cola, 0, "Cola",
            V(0, 2, 0, 6, 0, 7, 3, 0)),
        Ingredient(AlchemyIngredientId.Chili, 1, "Chili",
            V(0, 0, 2, 6, 9, 0, 0, 0)),
        Ingredient(AlchemyIngredientId.Sugar, 2, "Sugar",
            V(1, 5, 0, 4, 0, 9, 2, 0)),
        Ingredient(AlchemyIngredientId.Coffee, 3, "Coffee",
            V(0, 0, 1, 10, 3, 2, 4, 0)),
        Ingredient(AlchemyIngredientId.Sedative, 4, "Sleeping Pill",
            V(5, 10, 7, -5, 0, 0, 0, 0))
    };

    private static readonly AlchemySfxDefinition[] SfxDefinitions =
    {
        Sfx("alchemy_sfx_808_darkness_c",
            "LEX UE 808 BASS — DARKNESS C", "808 低音 · DARKNESS C",
            "LEX_UE_808_Bass_One_Shot_Darkness_C",
            MV(0, 0, 55, 76, 82, 18, 8, 0), SfxRarity.Uncommon, 0,
            RMin(AlchemyVibeDimension.Energetic, 18),
            RMin(AlchemyVibeDimension.Aggressive, 14),
            RMin(AlchemyVibeDimension.Dark, 5)),
        Sfx("alchemy_sfx_808_stains_fsharp",
            "LEX UE 808 BASS — STAINS F#", "808 低音 · STAINS F#",
            "LEX_UE_808_Bass_One_Shot_Stains_Fsharp",
            MV(0, 0, 42, 82, 88, 22, 8, 0), SfxRarity.Rare, 3,
            RMin(AlchemyVibeDimension.Energetic, 28),
            RMin(AlchemyVibeDimension.Aggressive, 20),
            RMin(AlchemyVibeDimension.Dark, 8)),
        Sfx("alchemy_sfx_robotic_glitch_05",
            "ROBOTIC SYNTH GLITCH 05", "机器人合成故障 05",
            "ESM_GV_FX_glitch_abstract_one_shot_robotic_synth_modulated_05",
            MV(0, 20, 34, 48, 28, 18, 92, 0), SfxRarity.Uncommon, 0,
            RMin(AlchemyVibeDimension.Digital, 14),
            RMax(AlchemyVibeDimension.Energetic, 28)),
        Sfx("alchemy_sfx_chopped_stutter_05",
            "CHOPPED STUTTER 05", "切片卡顿 05",
            "ESM_SCT_FX_transition_glitch_chopped_stutter_05",
            MV(0, 5, 20, 72, 32, 38, 91, 0), SfxRarity.Advanced, 0,
            RMin(AlchemyVibeDimension.Digital, 14),
            RMin(AlchemyVibeDimension.Energetic, 25)),
        Sfx("alchemy_sfx_databend_static_15",
            "DATABEND MOTION STATIC 15", "数据弯曲静电 15",
            "ESM_GV_FX_databend_one_shot_glitch_designed_motion_static_15",
            MV(0, 8, 42, 62, 38, 12, 94, 0), SfxRarity.Rare, 0,
            RMin(AlchemyVibeDimension.Digital, 17),
            RMin(AlchemyVibeDimension.Dark, 10)),
        WithInsertRange(Sfx("alchemy_sfx_reverse_swell_am",
            "VOCAL REVERSE SWELL AM", "人声反向涌动 AM",
            "BOS_EVS_Vocal_FX_One_Shot_ReverseSwell_Am",
            MV(48, 88, 25, 18, 0, 20, 8, 0), SfxRarity.Advanced, 0,
            RMin(AlchemyVibeDimension.Dreamy, 25),
            RMin(AlchemyVibeDimension.Emotional, 9)), 4.18f, 5f),
        WithInsertRange(Sfx("alchemy_sfx_drum_full_144",
            "DRUM FULL 144", "鼓组爆发 144",
            "FL_ED2_Kit03_Drum_Loop_Full_144",
            MV(0, 0, 12, 86, 58, 35, 8, 12), SfxRarity.Advanced, 0,
            RMin(AlchemyVibeDimension.Energetic, 26),
            RMin(AlchemyVibeDimension.Aggressive, 8),
            RMin(AlchemyVibeDimension.Catchy, 8)), 0f, 5f),
        WithInsertRange(Sfx("alchemy_sfx_808_jungle_dm",
            "808 JUNGLE DM", "808 丛林 DM",
            "KMRBI_TDM_140_808_bass_loop_jungle_Dm",
            MV(0, 4, 46, 84, 76, 30, 18, 5), SfxRarity.Advanced, 0,
            RMin(AlchemyVibeDimension.Energetic, 25),
            RMin(AlchemyVibeDimension.Aggressive, 17),
            RMin(AlchemyVibeDimension.Dark, 7),
            RMin(AlchemyVibeDimension.Catchy, 6)), 0f, 5f),
        WithInsertRange(Sfx("alchemy_sfx_keys_blizzard_fmin",
            "KEYS BLIZZARD FMIN", "键盘暴雪 FMIN",
            "TRKTRN_ME_130_Keys_Pluck_Blizzard_Fmin",
            MV(18, 62, 30, 42, 5, 52, 28, 5), SfxRarity.Advanced, 0,
            RMin(AlchemyVibeDimension.Dreamy, 17),
            RMin(AlchemyVibeDimension.Catchy, 17),
            RMax(AlchemyVibeDimension.Aggressive, 12)), 0f, 5f),
        WithInsertRange(Sfx("alchemy_sfx_synth_regulate_fsharp",
            "SYNTH REGULATE F#", "合成器 REGULATE F#",
            "KMRBI_TDM_170_synth_pluck_loop_regulate_Fsharp",
            MV(5, 38, 12, 58, 8, 66, 54, 5), SfxRarity.Advanced, 0,
            RMin(AlchemyVibeDimension.Catchy, 19),
            RMin(AlchemyVibeDimension.Digital, 11),
            RMin(AlchemyVibeDimension.Energetic, 15)), 0f, 5f)
    };

    public static IReadOnlyList<AlchemyBaseDrugDefinition> AllBaseDrugs =>
        BaseDrugs;
    public static IReadOnlyList<AlchemyIngredientDefinition> AllIngredients =>
        Ingredients;
    public static IReadOnlyList<AlchemySfxDefinition> AllSfx => SfxDefinitions;

    public static float DoseMultiplier(int dose)
    {
        return DoseMultipliers[Mathf.Clamp(dose, 0, 4)];
    }

    public static AlchemySfxDefinition FindSfx(string id)
    {
        return string.IsNullOrWhiteSpace(id) ? null :
            SfxDefinitions.FirstOrDefault(item => item.id == id);
    }

    public static AlchemyVibeResult Evaluate(string baseDrugId, int dose,
        IReadOnlyList<bool> activeFoodMix, ICollection<string> unlockedSfxIds,
        string selectionKey)
    {
        var result = new AlchemyVibeResult
        {
            dose = Mathf.Clamp(dose, 0, 4),
            doseMultiplier = DoseMultiplier(dose),
            finalVibe = new AlchemyVibeVector()
        };
        var baseDrug = BaseDrugs.FirstOrDefault(item => item.id == baseDrugId)
            ?? BaseDrugs[0];
        // A zero dose means no base drug was taken. Ingredients can still be
        // evaluated independently for future recipe support.
        if (result.dose > 0) result.finalVibe.Add(baseDrug.vibe);
        foreach (var ingredient in Ingredients)
        {
            if (activeFoodMix == null || ingredient.foodMixIndex < 0 ||
                ingredient.foodMixIndex >= activeFoodMix.Count ||
                !activeFoodMix[ingredient.foodMixIndex]) continue;
            result.ingredients.Add(ingredient.id);
            result.finalVibe.Add(ingredient.vibe);
        }
        result.finalVibe.MultiplyAndClamp(result.doseMultiplier);

        foreach (var definition in SfxDefinitions)
        {
            string reason;
            if (EvaluateEligibility(definition, result.finalVibe, result.dose,
                    result.ingredients, out reason))
            {
                result.eligibleSfx.Add(definition);
                result.eligibleReasons[definition.id] = reason;
            }
            else result.rejectedReasons[definition.id] = reason;
        }

        var unlocked = unlockedSfxIds == null
            ? new HashSet<string>()
            : new HashSet<string>(unlockedSfxIds, StringComparer.Ordinal);
        var locked = result.eligibleSfx.Where(item => !unlocked.Contains(item.id))
            .ToList();
        var candidates = locked.Count > 0 ? locked : result.eligibleSfx;
        result.selectedWasLocked = locked.Count > 0;
        result.selectedSfx = SelectBest(candidates, selectionKey);
        result.selectedAlreadyUnlocked = result.selectedSfx != null &&
            unlocked.Contains(result.selectedSfx.id);
        return result;
    }

    public static bool IsEligible(AlchemySfxDefinition definition,
        AlchemyVibeVector vibe, int dose,
        IReadOnlyCollection<AlchemyIngredientId> ingredients)
    {
        string reason;
        return EvaluateEligibility(definition, vibe, dose, ingredients,
            out reason);
    }

    private static bool EvaluateEligibility(AlchemySfxDefinition definition,
        AlchemyVibeVector vibe, int dose,
        IReadOnlyCollection<AlchemyIngredientId> ingredients,
        out string reason)
    {
        if (definition == null || vibe == null)
        {
            reason = "Missing definition or FinalAlchemyVibe";
            return false;
        }
        if (dose < definition.minimumDose)
        {
            reason = $"Dose {dose} < {definition.minimumDose}";
            return false;
        }
        var ingredientSet = ingredients == null
            ? new HashSet<AlchemyIngredientId>()
            : new HashSet<AlchemyIngredientId>(ingredients);
        if (definition.requiredIngredients != null &&
            definition.requiredIngredients.Any(item =>
                !ingredientSet.Contains(item)))
        {
            var missing = definition.requiredIngredients.First(item =>
                !ingredientSet.Contains(item));
            reason = "Missing ingredient: " + missing;
            return false;
        }
        if (definition.forbiddenIngredients != null &&
            definition.forbiddenIngredients.Any(ingredientSet.Contains))
        {
            var forbidden = definition.forbiddenIngredients.First(
                ingredientSet.Contains);
            reason = "Forbidden ingredient: " + forbidden;
            return false;
        }
        if (definition.vibeRequirements != null)
            foreach (var requirement in definition.vibeRequirements)
            {
                if (requirement == null)
                {
                    reason = "Null vibe requirement";
                    return false;
                }
                var value = vibe.Get(requirement.dimension);
                if (requirement.hasMinValue && value < requirement.minValue)
                {
                    reason = $"{requirement.dimension} {value:0.##} < " +
                             $"min {requirement.minValue:0.##}";
                    return false;
                }
                if (requirement.hasMaxValue && value >= requirement.maxValue)
                {
                    reason = $"{requirement.dimension} {value:0.##} >= " +
                             $"max {requirement.maxValue:0.##}";
                    return false;
                }
            }
        reason = RequirementSummary(definition);
        return true;
    }

    public static string BuildDebugReport(AlchemyVibeResult result)
    {
        if (result == null) return "[Alchemy]\nNo result";
        var builder = new StringBuilder();
        builder.AppendLine("[Alchemy]");
        builder.Append("Dose: ").Append(result.dose).Append(" (x")
            .Append(result.doseMultiplier.ToString("0.##")).AppendLine(")");
        builder.Append("Ingredients: ").AppendLine(result.ingredients.Count == 0
            ? "None" : string.Join(", ", result.ingredients));
        builder.AppendLine().AppendLine("FinalAlchemyVibe:");
        foreach (AlchemyVibeDimension dimension in Enum.GetValues(
                     typeof(AlchemyVibeDimension)))
            builder.Append(dimension).Append(": ")
                .AppendLine(result.finalVibe.Get(dimension).ToString("0.##"));
        builder.AppendLine().AppendLine("EligibleSfx:");
        if (result.eligibleSfx.Count == 0) builder.AppendLine("None");
        else foreach (var item in result.eligibleSfx)
            builder.Append(item.displayName).Append(" | WhyEligible: ")
                .AppendLine(result.eligibleReasons[item.id]);
        builder.AppendLine().AppendLine("WhyRejected:");
        if (result.rejectedReasons.Count == 0) builder.AppendLine("None");
        else foreach (var item in SfxDefinitions)
            if (result.rejectedReasons.TryGetValue(item.id, out var reason))
                builder.Append(item.displayName).Append(" | ")
                    .AppendLine(reason);
        builder.AppendLine().AppendLine("SelectedSfx:");
        builder.AppendLine(result.selectedSfx == null
            ? "None" : result.selectedSfx.displayName);
        builder.Append("AlreadyUnlocked: ")
            .Append(result.selectedAlreadyUnlocked ? "true" : "false");
        return builder.ToString();
    }

    private static AlchemySfxDefinition SelectBest(
        List<AlchemySfxDefinition> candidates, string key)
    {
        if (candidates == null || candidates.Count == 0) return null;
        var maxRarity = candidates.Max(RarityRank);
        candidates = candidates.Where(item => RarityRank(item) == maxRarity)
            .ToList();
        var maxComplexity = candidates.Max(item => item.RequirementSpecificity);
        candidates = candidates.Where(item =>
            item.RequirementSpecificity == maxComplexity).ToList();
        var maximumDose = candidates.Max(item => item.minimumDose);
        candidates = candidates.Where(item => item.minimumDose == maximumDose)
            .OrderBy(item => item.id, StringComparer.Ordinal).ToList();
        if (candidates.Count == 1) return candidates[0];
        return candidates[new System.Random(StableSeed(key)).Next(candidates.Count)];
    }

    private static int StableSeed(string value)
    {
        unchecked
        {
            var hash = (int)2166136261;
            value = value ?? "alchemy";
            for (var index = 0; index < value.Length; index++)
                hash = (hash ^ value[index]) * 16777619;
            return hash;
        }
    }

    private static AlchemyVibeVector V(float emotional, float dreamy,
        float dark, float energetic, float aggressive, float catchy,
        float digital, float oldSchool)
    {
        return new AlchemyVibeVector(emotional, dreamy, dark, energetic,
            aggressive, catchy, digital, oldSchool);
    }

    private static AlchemyIngredientDefinition Ingredient(
        AlchemyIngredientId id, int index, string name, AlchemyVibeVector vibe)
    {
        return new AlchemyIngredientDefinition
        {
            id = id, foodMixIndex = index, displayName = name, vibe = vibe
        };
    }

    private static AlchemyVibeRequirement RMin(AlchemyVibeDimension dimension,
        float minimum)
    {
        return new AlchemyVibeRequirement
        {
            dimension = dimension,
            hasMinValue = true,
            minValue = minimum
        };
    }

    private static AlchemyVibeRequirement RMax(
        AlchemyVibeDimension dimension, float maximum)
    {
        return new AlchemyVibeRequirement
        {
            dimension = dimension,
            hasMaxValue = true,
            maxValue = maximum
        };
    }

    private static VibeProfile MV(float emotional, float dreamy, float dark,
        float energetic, float aggressive, float catchy, float digital,
        float oldSchool)
    {
        return new VibeProfile
        {
            emotional = emotional, dreamy = dreamy, dark = dark,
            energetic = energetic, aggressive = aggressive, catchy = catchy,
            digital = digital, oldSchool = oldSchool
        };
    }

    private static AlchemySfxDefinition Sfx(string id, string name,
        string nameZh, string audioResource, VibeProfile musicVibe,
        SfxRarity rarity, int minimumDose,
        params AlchemyVibeRequirement[] requirements)
    {
        return new AlchemySfxDefinition
        {
            id = id,
            displayName = name,
            displayNameZh = nameZh,
            resourcePath = AudioRoot + audioResource,
            musicVibe = musicVibe,
            vibeRequirements = requirements,
            minimumDose = minimumDose,
            rarity = rarity
        };
    }

    private static AlchemySfxDefinition WithInsertRange(
        AlchemySfxDefinition definition, float startTime, float duration)
    {
        definition.insertStartTime = startTime;
        definition.insertDuration = duration;
        return definition;
    }

    private static int RarityRank(AlchemySfxDefinition definition)
    {
        if (definition == null) return -1;
        switch (definition.rarity)
        {
            case SfxRarity.Advanced: return 3;
            case SfxRarity.Rare: return 2;
            case SfxRarity.Uncommon: return 1;
            default: return 0;
        }
    }

    private static string RequirementSummary(AlchemySfxDefinition definition)
    {
        var parts = new List<string>();
        if (definition.vibeRequirements != null)
            foreach (var requirement in definition.vibeRequirements)
            {
                if (requirement == null) continue;
                if (requirement.hasMinValue)
                    parts.Add($"{requirement.dimension} >= " +
                        $"{requirement.minValue:0.##}");
                if (requirement.hasMaxValue)
                    parts.Add($"{requirement.dimension} < " +
                        $"{requirement.maxValue:0.##}");
            }
        if (definition.minimumDose > 0)
            parts.Add("Dose >= " + definition.minimumDose);
        if (definition.requiredIngredients != null)
            parts.AddRange(definition.requiredIngredients.Select(item =>
                "Requires " + item));
        if (definition.forbiddenIngredients != null)
            parts.AddRange(definition.forbiddenIngredients.Select(item =>
                "Forbids " + item));
        return parts.Count == 0 ? "No requirements" : string.Join(", ", parts);
    }
}
