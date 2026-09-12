using System.Collections;
using UnityEngine;

public sealed partial class ShowMeTheRapDemo
{
    private const float DissBattleBeatBpm = 92f;
    private const string DissBattleBeatResource = "Audio/Diss/ConcreteShadows";
    private const string DissImpactResourceRoot = "Audio/Diss/Impacts/";

    private AudioClip dissBattleBeatClip;
    private AudioSource dissDamageImpactSource;
    private AudioSource dissPlayerDamageImpactSource;
    private AudioClip dissCrispPunchClip;
    private AudioClip dissSubImpactClip;
    private AudioClip dissHeavyCrackClip;
    private AudioClip dissWeaknessCrackClip;
    private AudioClip dissWeaknessGlitchClip;
    private AudioClip dissKnockoutClip;
    private int dissDamageImpactGeneration;

    private void StartDissBattleMusic()
    {
        if (beatSource == null) return;

        // Load the one-shots before the first verse lands so the initial hit
        // does not pay a Resources-load cost on its impact frame.
        EnsureDissDamageImpactAudio();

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

    private void EnsureDissDamageImpactAudio()
    {
        if (dissDamageImpactSource == null)
            dissDamageImpactSource = CreateDissDamageImpactSource(
                "SFX · Diss Damage · Opponent", false);
        if (dissPlayerDamageImpactSource == null)
            dissPlayerDamageImpactSource = CreateDissDamageImpactSource(
                "SFX · Diss Damage · Player", true);

        // UnityEngine.Object implements a special destroyed-object null state.
        // Do not use ?? here: after a play-mode/domain reload its managed
        // wrapper can be non-null to C# while Unity correctly reports clip ==
        // null. In that state ?? keeps the dead wrapper and PlayOneShot receives
        // a null AudioClip even though the authored asset exists.
        if (dissCrispPunchClip == null)
            dissCrispPunchClip = LoadBundledAudioClip(
                DissImpactResourceRoot +
                "ESM_VCSFX_FX_foley_one_shot_impact_punch_crisp_attack_strike_hard_02");
        if (dissSubImpactClip == null)
            dissSubImpactClip = LoadBundledAudioClip(
                DissImpactResourceRoot + "FXT_fx_sub_impact_dry");
        if (dissHeavyCrackClip == null)
            dissHeavyCrackClip = LoadBundledAudioClip(
                DissImpactResourceRoot + "BRS_Punch_Face_Low_Crack_Big");
        if (dissWeaknessCrackClip == null)
            dissWeaknessCrackClip = LoadBundledAudioClip(
                DissImpactResourceRoot + "FF_IE_fx_short_cracked");
        if (dissWeaknessGlitchClip == null)
            dissWeaknessGlitchClip = LoadBundledAudioClip(
                DissImpactResourceRoot +
                "ESM_One_Shot_FX_Notification_UI_Arcade_Glitch_05_Random_Short_Menu_HUD_Casino_Bass_Clean_Cm");
        if (dissKnockoutClip == null)
            dissKnockoutClip = LoadBundledAudioClip(
                DissImpactResourceRoot + "FF_CRT_sfx_punch_knockout_low");

        // These synthesized clips normally come from Awake. Rebuild them on
        // demand as a last-resort impact rather than ever calling PlayOneShot
        // with a destroyed/null clip after hot reload.
        if (dissArrowImpactClip == null)
            dissArrowImpactClip = BuildDissArrowSfxClip(1);
        if (dissArrowFinalImpactClip == null)
            dissArrowFinalImpactClip = BuildDissArrowSfxClip(2);

        PreloadDissImpactClip(dissCrispPunchClip);
        PreloadDissImpactClip(dissSubImpactClip);
        PreloadDissImpactClip(dissHeavyCrackClip);
        PreloadDissImpactClip(dissWeaknessCrackClip);
        PreloadDissImpactClip(dissWeaknessGlitchClip);
        PreloadDissImpactClip(dissKnockoutClip);
    }

    private static void PreloadDissImpactClip(AudioClip clip)
    {
        if (clip != null && clip.loadState == AudioDataLoadState.Unloaded)
            clip.LoadAudioData();
    }

    private AudioSource CreateDissDamageImpactSource(string objectName,
        bool muffled)
    {
        var audioObject = new GameObject(objectName);
        audioObject.transform.SetParent(transform, false);
        var source = audioObject.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.loop = false;
        source.volume = 1f;
        source.spatialBlend = 0f;
        source.priority = 0;
        source.ignoreListenerPause = true;
        if (muffled)
        {
            // Incoming damage belongs to the same sound family, but the lower
            // pitch and low-pass make it feel closer to the player's body.
            var lowPass = audioObject.AddComponent<AudioLowPassFilter>();
            lowPass.cutoffFrequency = 2600f;
            lowPass.lowpassResonanceQ = 1.1f;
        }
        return source;
    }

    private void PlayDissDamageImpact(int damage, bool weaknessHit,
        bool targetIsPlayer, bool knockout)
    {
        if (damage <= 0 && !knockout) return;
        EnsureDissDamageImpactAudio();
        var source = targetIsPlayer
            ? dissPlayerDamageImpactSource : dissDamageImpactSource;
        if (source == null) return;

        dissDamageImpactGeneration++;
        var impactGeneration = dissDamageImpactGeneration;
        source.Stop();
        source.pitch = targetIsPlayer ? .82f : 1f;
        source.panStereo = targetIsPlayer ? -.10f : .10f;
        var incomingGain = targetIsPlayer ? .88f : 1f;

        // KO owns the entire transient so the player learns a unique match-end
        // sound instead of hearing a louder version of the regular hit stack.
        if (knockout)
        {
            PlayDissImpactClip(source, FirstLiveDissClip(dissKnockoutClip,
                dissHeavyCrackClip, dissArrowFinalImpactClip),
                .92f * incomingGain);
            return;
        }

        if (weaknessHit)
        {
            PlayDissImpactClip(source, FirstLiveDissClip(
                    dissWeaknessCrackClip, dissHeavyCrackClip,
                    dissCrispPunchClip, dissArrowImpactClip),
                .86f * incomingGain);
            PlayDissSubImpact(source, .14f * incomingGain);
            StartCoroutine(PlayDissWeaknessGlitchLayerRoutine(source,
                impactGeneration, .34f * incomingGain));
            return;
        }

        if (damage >= 31)
        {
            PlayDissImpactClip(source, FirstLiveDissClip(dissHeavyCrackClip,
                dissCrispPunchClip, dissArrowImpactClip),
                .72f * incomingGain);
            PlayDissSubImpact(source, .17f * incomingGain);
            return;
        }

        PlayDissImpactClip(source, FirstLiveDissClip(dissCrispPunchClip,
            dissArrowImpactClip), .78f * incomingGain);
        if (damage >= 16)
            PlayDissSubImpact(source, .14f * incomingGain);
    }

    private static AudioClip FirstLiveDissClip(params AudioClip[] clips)
    {
        for (var index = 0; index < clips.Length; index++)
            if (clips[index] != null)
                return clips[index];
        return null;
    }

    private static void PlayDissImpactClip(AudioSource source, AudioClip clip,
        float volume)
    {
        if (source != null && clip != null)
            source.PlayOneShot(clip, volume);
    }

    private void PlayDissSubImpact(AudioSource source, float volume)
    {
        if (source != null && dissSubImpactClip != null)
            source.PlayOneShot(dissSubImpactClip, volume);
    }

    private IEnumerator PlayDissWeaknessGlitchLayerRoutine(AudioSource source,
        int impactGeneration, float volume)
    {
        // Let the crack lead, then make the damage number feel as if it broke
        // the UI. The sub begins with the crack and remains intentionally low.
        yield return new WaitForSecondsRealtime(.045f);
        if (impactGeneration != dissDamageImpactGeneration || source == null ||
            dissWeaknessGlitchClip == null)
            yield break;
        source.PlayOneShot(dissWeaknessGlitchClip, volume);
    }

    private void StopDissDamageImpactAudio()
    {
        dissDamageImpactGeneration++;
        if (dissDamageImpactSource != null)
            dissDamageImpactSource.Stop();
        if (dissPlayerDamageImpactSource != null)
            dissPlayerDamageImpactSource.Stop();
    }

    private void RestoreStudioBeatAfterDiss()
    {
        StopDissDamageImpactAudio();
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
