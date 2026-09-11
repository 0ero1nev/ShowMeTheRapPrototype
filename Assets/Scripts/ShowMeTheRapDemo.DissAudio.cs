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

        dissCrispPunchClip = dissCrispPunchClip ?? LoadBundledAudioClip(
            DissImpactResourceRoot +
            "ESM_VCSFX_FX_foley_one_shot_impact_punch_crisp_attack_strike_hard_02");
        dissSubImpactClip = dissSubImpactClip ?? LoadBundledAudioClip(
            DissImpactResourceRoot + "FXT_fx_sub_impact_dry");
        dissHeavyCrackClip = dissHeavyCrackClip ?? LoadBundledAudioClip(
            DissImpactResourceRoot + "BRS_Punch_Face_Low_Crack_Big");
        dissWeaknessCrackClip = dissWeaknessCrackClip ?? LoadBundledAudioClip(
            DissImpactResourceRoot + "FF_IE_fx_short_cracked");
        dissWeaknessGlitchClip = dissWeaknessGlitchClip ?? LoadBundledAudioClip(
            DissImpactResourceRoot +
            "ESM_One_Shot_FX_Notification_UI_Arcade_Glitch_05_Random_Short_Menu_HUD_Casino_Bass_Clean_Cm");
        dissKnockoutClip = dissKnockoutClip ?? LoadBundledAudioClip(
            DissImpactResourceRoot + "FF_CRT_sfx_punch_knockout_low");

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
            source.PlayOneShot(dissKnockoutClip ?? dissHeavyCrackClip ??
                dissArrowFinalImpactClip, .92f * incomingGain);
            return;
        }

        if (weaknessHit)
        {
            source.PlayOneShot(dissWeaknessCrackClip ?? dissHeavyCrackClip ??
                dissCrispPunchClip ?? dissArrowImpactClip,
                .86f * incomingGain);
            PlayDissSubImpact(source, .14f * incomingGain);
            StartCoroutine(PlayDissWeaknessGlitchLayerRoutine(source,
                impactGeneration, .34f * incomingGain));
            return;
        }

        if (damage >= 31)
        {
            source.PlayOneShot(dissHeavyCrackClip ?? dissCrispPunchClip ??
                dissArrowImpactClip, .72f * incomingGain);
            PlayDissSubImpact(source, .17f * incomingGain);
            return;
        }

        source.PlayOneShot(dissCrispPunchClip ?? dissArrowImpactClip,
            .78f * incomingGain);
        if (damage >= 16)
            PlayDissSubImpact(source, .14f * incomingGain);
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
