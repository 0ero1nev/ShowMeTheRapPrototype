using System;
using System.Collections.Generic;
using UnityEngine;

[Serializable]
public sealed class DrugInventory
{
    public int ownedCount;

    public DrugInventory Clone()
    {
        return new DrugInventory { ownedCount = Mathf.Max(0, ownedCount) };
    }
}

[Serializable]
public sealed class AlteredStateData
{
    public int dose;
    public float visualIntensity;
    public bool isActive;
    // Stored in game-day units, never wall-clock seconds.
    public float remainingDuration;
    public float lastGameDay;

    public AlteredStateData Clone()
    {
        return new AlteredStateData
        {
            dose = dose,
            visualIntensity = visualIntensity,
            isActive = isActive,
            remainingDuration = remainingDuration,
            lastGameDay = lastGameDay
        };
    }
}

[Serializable]
public sealed class SongAlteredStateData
{
    public bool createdUnderInfluence;
    public int doseLevel;
    public int fxSeed;
    public List<DrugFxData> bakedEffects = new List<DrugFxData>();

    public SongAlteredStateData Clone()
    {
        return new SongAlteredStateData
        {
            createdUnderInfluence = createdUnderInfluence,
            doseLevel = Mathf.Clamp(doseLevel, 0, 4),
            fxSeed = fxSeed,
            bakedEffects = bakedEffects == null
                ? new List<DrugFxData>() : new List<DrugFxData>(bakedEffects)
        };
    }

    public static SongAlteredStateData Create(int doseLevel,
        DrugFxData plannedEffect)
    {
        doseLevel = Mathf.Clamp(doseLevel, 0, 4);
        var result = new SongAlteredStateData
        {
            createdUnderInfluence = doseLevel > 0,
            doseLevel = doseLevel,
            fxSeed = plannedEffect?.seed ?? 0
        };
        if (plannedEffect != null && plannedEffect.fxType != DrugFxType.None)
            result.bakedEffects.Add(plannedEffect);
        return result;
    }
}

/// <summary>
/// Authoritative current-player altered state. Visuals and NPCs read this;
/// released-song reactions instead read SongAlteredStateData.
/// </summary>
public sealed class PlayerAlteredState
{
    public const float DefaultDurationGameDays = 1f;
    private AlteredStateData state = new AlteredStateData();

    public int CurrentLevel => state.isActive && state.remainingDuration > 0f
        ? Mathf.Clamp(state.dose, 1, 4) : 0;
    public int Dose => CurrentLevel;
    public float VisualIntensity => CurrentLevel > 0
        ? IntensityForDose(CurrentLevel) : 0f;
    public bool IsActive => state.isActive && CurrentLevel > 0 &&
                            state.remainingDuration > 0f;
    public float RemainingDuration => IsActive
        ? Mathf.Max(0f, state.remainingDuration) : 0f;

    public void Activate(int dose, float currentGameDay,
        float durationGameDays = DefaultDurationGameDays)
    {
        state.dose = Mathf.Clamp(dose, 1, 4);
        state.visualIntensity = IntensityForDose(state.dose);
        state.isActive = true;
        state.remainingDuration = Mathf.Max(.01f, durationGameDays);
        state.lastGameDay = Mathf.Max(0f, currentGameDay);
    }

    public bool Advance(float currentGameDay)
    {
        if (!state.isActive) return false;
        currentGameDay = Mathf.Max(0f, currentGameDay);
        var delta = Mathf.Max(0f, currentGameDay - state.lastGameDay);
        state.lastGameDay = currentGameDay;
        state.remainingDuration = Mathf.Max(0f,
            state.remainingDuration - delta);
        if (state.remainingDuration > 0f) return false;
        Clear(currentGameDay);
        return true;
    }

    public void Clear(float currentGameDay = 0f)
    {
        state.dose = 0;
        state.visualIntensity = 0f;
        state.isActive = false;
        state.remainingDuration = 0f;
        state.lastGameDay = Mathf.Max(0f, currentGameDay);
    }

    public AlteredStateData Snapshot()
    {
        state.visualIntensity = VisualIntensity;
        return state.Clone();
    }

    public void Restore(AlteredStateData saved, float currentGameDay)
    {
        if (saved == null || !saved.isActive || saved.dose <= 0 ||
            saved.remainingDuration <= 0f)
        {
            Clear(currentGameDay);
            return;
        }
        state = saved.Clone();
        state.dose = Mathf.Clamp(state.dose, 1, 4);
        state.visualIntensity = IntensityForDose(state.dose);
        state.lastGameDay = Mathf.Max(0f, currentGameDay);
    }

    public static float IntensityForDose(int dose)
    {
        switch (Mathf.Clamp(dose, 0, 4))
        {
            case 1: return .15f;
            case 2: return .35f;
            case 3: return .65f;
            case 4: return 1f;
            default: return 0f;
        }
    }
}
