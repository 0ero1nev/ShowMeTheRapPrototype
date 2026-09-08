using UnityEngine;

public sealed partial class ShowMeTheRapDemo
{
    private const float DissBattleBeatBpm = 92f;
    private const string DissBattleBeatResource = "Audio/Diss/ConcreteShadows";

    private AudioClip dissBattleBeatClip;

    private void StartDissBattleMusic()
    {
        if (beatSource == null) return;

        if (dissBattleBeatClip == null)
            dissBattleBeatClip = Resources.Load<AudioClip>(DissBattleBeatResource);

        beatSource.Stop();
        if (dissBattleBeatClip != null)
        {
            beatSource.clip = dissBattleBeatClip;
        }
        else if (beatClips != null && beatIndex >= 0 && beatIndex < beatClips.Length)
        {
            beatSource.clip = beatClips[beatIndex];
            Debug.LogWarning(
                $"DISS battle beat missing at Resources/{DissBattleBeatResource}; using the current studio beat.");
        }

        if (beatSource.clip == null) return;
        beatSource.loop = true;
        beatSource.pitch = 1f;
        beatSource.volume = .55f;
        beatSource.time = 0f;
        beatSource.Play();
    }

    private void RestoreStudioBeatAfterDiss()
    {
        if (beatSource == null) return;

        beatSource.Stop();
        if (beatClips != null && beatIndex >= 0 && beatIndex < beatClips.Length)
            beatSource.clip = beatClips[beatIndex];
        beatSource.loop = true;
        beatSource.pitch = 1f;
        beatSource.volume = .55f;
        beatSource.time = 0f;
    }

    private float CurrentPerformanceBpm()
    {
        return dissBattleOpen && dissBattleBeatClip != null &&
               beatSource != null && beatSource.clip == dissBattleBeatClip
            ? DissBattleBeatBpm
            : beatBpms[Mathf.Clamp(beatIndex, 0, beatBpms.Length - 1)];
    }
}
