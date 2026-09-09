using System;
using UnityEngine;

[Serializable]
public sealed class EconomyGameClock
{
    public const float DefaultSecondsPerGameDay = 300f;

    [SerializeField] private float currentGameDay;

    public float CurrentGameDay => currentGameDay;
    public int CurrentDayNumber => Mathf.FloorToInt(currentGameDay) + 1;

    public void Advance(float unscaledDeltaTime, float secondsPerGameDay,
        bool gameIsRunning)
    {
        if (!gameIsRunning || unscaledDeltaTime <= 0f ||
            float.IsNaN(unscaledDeltaTime) ||
            float.IsInfinity(unscaledDeltaTime)) return;

        var dayLength = Mathf.Max(.01f, secondsPerGameDay);
        currentGameDay += unscaledDeltaTime / dayLength;
    }

    public void Restore(float savedGameDay)
    {
        currentGameDay = float.IsNaN(savedGameDay) ||
                         float.IsInfinity(savedGameDay)
            ? 0f
            : Mathf.Max(0f, savedGameDay);
    }
}
