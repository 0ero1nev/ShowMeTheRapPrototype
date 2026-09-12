using System;
using System.Collections.Generic;
using UnityEngine;

public enum HallucinationStyle
{
    RecordDemon,
    SealedRival,
    FinalBoss,
    PirateLegend
}

public enum HallucinationSpeaker
{
    Player,
    Owner,
    System
}

[Serializable]
public struct HallucinationDialogueLine
{
    public HallucinationSpeaker speaker;
    public string localizationKey;

    public HallucinationDialogueLine(HallucinationSpeaker speaker,
        string localizationKey)
    {
        this.speaker = speaker;
        this.localizationKey = localizationKey;
    }
}

[Serializable]
public sealed class RecordStoreHallucinationDefinition
{
    public string id;
    public int minDose;
    public float weight;
    public HallucinationStyle style;
    public Sprite ownerSprite;
    public AudioClip introSfx;
    public AudioClip loopSfx;
    public HallucinationDialogueLine[] dialogue;
    public bool useOverlay;
    public bool useBossUI;
    public float screenShake;
    public int realityStartsAtLine;
}

/// <summary>
/// Owns record-store hallucination selection and transient conversation state.
/// It deliberately has no save or economy dependencies.
/// </summary>
public sealed class RecordStoreHallucinationController
{
    public const int RecentHistoryCapacity = 2;

    private readonly List<RecordStoreHallucinationDefinition> definitions;
    private readonly Queue<string> recentRecordStoreHallucinations =
        new Queue<string>();

    public RecordStoreHallucinationDefinition ActiveDefinition { get; private set; }
    public int LineIndex { get; private set; }
    public bool IsActive => ActiveDefinition != null;
    public bool VisualsRestored => IsActive &&
        ActiveDefinition.realityStartsAtLine >= 0 &&
        LineIndex >= ActiveDefinition.realityStartsAtLine;
    public IReadOnlyCollection<string> RecentEvents =>
        recentRecordStoreHallucinations;
    public IReadOnlyList<RecordStoreHallucinationDefinition> Definitions =>
        definitions;

    public RecordStoreHallucinationController()
        : this(CreateDefaultDefinitions())
    {
    }

    public RecordStoreHallucinationController(
        IEnumerable<RecordStoreHallucinationDefinition> source)
    {
        definitions = source == null
            ? new List<RecordStoreHallucinationDefinition>()
            : new List<RecordStoreHallucinationDefinition>(source);
    }

    public static float ChanceForDose(int dose)
    {
        if (dose == 3) return .30f;
        return dose == 4 ? .50f : 0f;
    }

    public bool TryTrigger(int dose, float probabilityRoll,
        int selectionSeed)
    {
        if (IsActive || probabilityRoll >= ChanceForDose(dose)) return false;
        return ForceTrigger(ChooseDefinition(dose, selectionSeed)?.id);
    }

    public bool ForceTrigger(string id)
    {
        if (string.IsNullOrEmpty(id)) return false;
        var definition = definitions.Find(item => item != null && item.id == id);
        if (definition == null) return false;
        ActiveDefinition = definition;
        LineIndex = 0;
        Remember(id);
        return true;
    }

    public bool AdvanceLine()
    {
        if (!IsActive) return false;
        var count = ActiveDefinition.dialogue == null
            ? 0 : ActiveDefinition.dialogue.Length;
        if (LineIndex + 1 < count)
        {
            LineIndex++;
            return true;
        }
        CleanupHallucination();
        return false;
    }

    public void CleanupHallucination()
    {
        ActiveDefinition = null;
        LineIndex = 0;
    }

    private RecordStoreHallucinationDefinition ChooseDefinition(int dose,
        int selectionSeed)
    {
        var candidates = new List<RecordStoreHallucinationDefinition>();
        for (var index = 0; index < definitions.Count; index++)
        {
            var item = definitions[index];
            if (item == null || dose < item.minDose || item.weight <= 0f)
                continue;
            if (recentRecordStoreHallucinations.Contains(item.id)) continue;
            candidates.Add(item);
        }
        if (candidates.Count == 0)
            for (var index = 0; index < definitions.Count; index++)
            {
                var item = definitions[index];
                if (item != null && dose >= item.minDose && item.weight > 0f)
                    candidates.Add(item);
            }
        if (candidates.Count == 0) return null;

        var totalWeight = 0f;
        for (var index = 0; index < candidates.Count; index++)
            totalWeight += candidates[index].weight;
        var unit = PositiveModulo(selectionSeed, 100000) / 100000f;
        var target = unit * totalWeight;
        for (var index = 0; index < candidates.Count; index++)
        {
            target -= candidates[index].weight;
            if (target <= 0f) return candidates[index];
        }
        return candidates[candidates.Count - 1];
    }

    private void Remember(string id)
    {
        recentRecordStoreHallucinations.Enqueue(id);
        while (recentRecordStoreHallucinations.Count > RecentHistoryCapacity)
            recentRecordStoreHallucinations.Dequeue();
    }

    private static int PositiveModulo(int value, int divisor)
    {
        var result = value % divisor;
        return result < 0 ? result + divisor : result;
    }

    private static HallucinationDialogueLine P(string key)
    {
        return new HallucinationDialogueLine(HallucinationSpeaker.Player, key);
    }

    private static HallucinationDialogueLine O(string key)
    {
        return new HallucinationDialogueLine(HallucinationSpeaker.Owner, key);
    }

    private static HallucinationDialogueLine S(string key)
    {
        return new HallucinationDialogueLine(HallucinationSpeaker.System, key);
    }

    public static List<RecordStoreHallucinationDefinition>
        CreateDefaultDefinitions()
    {
        return new List<RecordStoreHallucinationDefinition>
        {
            new RecordStoreHallucinationDefinition
            {
                id = "record_demon", minDose = 3, weight = 1f,
                style = HallucinationStyle.RecordDemon, useOverlay = true,
                screenShake = 1.5f, realityStartsAtLine = 8,
                dialogue = new[]
                {
                    P("hallucination_record_demon_01"),
                    P("hallucination_record_demon_02"),
                    O("hallucination_record_demon_03"),
                    P("hallucination_record_demon_04"),
                    P("hallucination_record_demon_05"),
                    O("hallucination_record_demon_06"),
                    P("hallucination_record_demon_07"),
                    O("hallucination_record_demon_08"),
                    O("hallucination_record_demon_09"),
                    P("hallucination_record_demon_10"),
                    O("hallucination_record_demon_11"),
                    P("hallucination_record_demon_12"),
                    O("hallucination_record_demon_13")
                }
            },
            new RecordStoreHallucinationDefinition
            {
                id = "ninja_rival", minDose = 3, weight = 1f,
                style = HallucinationStyle.SealedRival, useOverlay = true,
                screenShake = .35f, realityStartsAtLine = 14,
                dialogue = new[]
                {
                    O("hallucination_ninja_01"),
                    P("hallucination_ninja_02"),
                    O("hallucination_ninja_03"),
                    P("hallucination_ninja_04"),
                    P("hallucination_ninja_05"),
                    O("hallucination_ninja_06"),
                    P("hallucination_ninja_07"),
                    P("hallucination_ninja_08"),
                    O("hallucination_ninja_09"),
                    P("hallucination_ninja_10"),
                    P("hallucination_ninja_11"),
                    O("hallucination_ninja_12"),
                    P("hallucination_ninja_13"),
                    P("hallucination_ninja_14"),
                    O("hallucination_ninja_16")
                }
            },
            new RecordStoreHallucinationDefinition
            {
                id = "final_boss", minDose = 3, weight = 1f,
                style = HallucinationStyle.FinalBoss, useOverlay = true,
                useBossUI = true, screenShake = .55f,
                realityStartsAtLine = 15,
                dialogue = new[]
                {
                    P("hallucination_finalboss_01"),
                    O("hallucination_finalboss_02"),
                    P("hallucination_finalboss_03"),
                    O("hallucination_finalboss_04"),
                    P("hallucination_finalboss_05"),
                    P("hallucination_finalboss_06"),
                    S("hallucination_finalboss_stats"),
                    P("hallucination_finalboss_07"),
                    P("hallucination_finalboss_08"),
                    O("hallucination_finalboss_09"),
                    P("hallucination_finalboss_10"),
                    O("hallucination_finalboss_11"),
                    S("hallucination_finalboss_used"),
                    S("hallucination_finalboss_critical"),
                    P("hallucination_finalboss_12"),
                    O("hallucination_finalboss_13"),
                    P("hallucination_finalboss_14")
                }
            },
            new RecordStoreHallucinationDefinition
            {
                id = "pirate_legend", minDose = 3, weight = 1f,
                style = HallucinationStyle.PirateLegend, useOverlay = true,
                screenShake = .25f, realityStartsAtLine = 16,
                dialogue = new[]
                {
                    P("hallucination_pirate_01"),
                    O("hallucination_pirate_02"),
                    P("hallucination_pirate_03"),
                    O("hallucination_pirate_04"),
                    P("hallucination_pirate_05"),
                    O("hallucination_pirate_06"),
                    P("hallucination_pirate_07"),
                    P("hallucination_pirate_08"),
                    P("hallucination_pirate_09"),
                    O("hallucination_pirate_10"),
                    P("hallucination_pirate_11"),
                    P("hallucination_pirate_12"),
                    O("hallucination_pirate_13"),
                    P("hallucination_pirate_14"),
                    P("hallucination_pirate_15"),
                    O("hallucination_pirate_16")
                }
            }
        };
    }
}
