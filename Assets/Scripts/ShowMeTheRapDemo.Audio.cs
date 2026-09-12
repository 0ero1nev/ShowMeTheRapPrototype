using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using UnityEngine;
using UnityEngine.Networking;

public sealed partial class ShowMeTheRapDemo
{
    private struct CustomMelodyGridNote
    {
        public int startStep;
        public int pitchLane;
        public int octaveOffset;
        public float velocity;
        public float playbackLengthSteps;
    }

    private bool editorAudioFallbackReported;
    private AudioClip backboardBeatClip;

    private void SelectBeat(int index, bool playPreview = true)
    {
        beatIndex = index;
        if (beatSource == null) return;
        beatSource.loop = true;
        if (beatClips[index] == null)
            beatClips[index] = LoadBeatClip(index, false);
        beatSource.clip = beatClips[index];
        if (playPreview)
        {
            beatSource.Play();
            status = SettingsText($"正在试听：{beatNames[index]} · {beatBpms[index]} BPM",
                $"PREVIEWING: {beatNames[index]} · {beatBpms[index]} BPM");
        }
        else
        {
            beatSource.Stop();
            beatSource.time = 0f;
        }
    }

    private bool ResumeOrStartBeatPlayback()
    {
        if (beatSource == null || beatClips == null || beatIndex < 0 ||
            beatIndex >= beatClips.Length) return false;

        // The Beat workspace deliberately enters with a stopped AudioSource.
        // AudioSource.UnPause() only resumes a paused source and does nothing
        // after Stop(), which left newly purchased beats loaded but silent.
        if (beatSource.clip == null)
        {
            beatClips[beatIndex] = LoadBeatClip(beatIndex, false);
            beatSource.clip = beatClips[beatIndex];
        }
        if (beatSource.clip == null) return false;

        beatSource.loop = true;
        beatSource.UnPause();
        if (!beatSource.isPlaying)
        {
            if (beatSource.time >= beatSource.clip.length - .01f)
                beatSource.time = 0f;
            beatSource.Play();
        }
        return beatSource.isPlaying;
    }

    private AudioClip LoadBeatClip(int index, bool rebuildProcedural)
    {
        if (beatClips == null || beatClips.Length != beatNames.Length)
            beatClips = new AudioClip[beatNames.Length];
        if (index == BackboardBeatIndex)
        {
            // Backboard Beat is a mastered instrumental, not a procedural
            // drum-kit preset.  Do not trust beatClips[index] here: an older
            // session/save can leave the generated placeholder for slot 7 in
            // that cache while the UI already considers the arrangement
            // locked.  Always resolve and cache the dedicated resource first.
            if (backboardBeatClip == null)
                backboardBeatClip = LoadBundledAudioClip(
                    "Audio/Beats/BackboardBeatLoop1");
            if (backboardBeatClip != null)
            {
                beatClips[index] = backboardBeatClip;
                return backboardBeatClip;
            }

            // Keep the item usable if the bundled asset is missing from a local build.
            if (beatClips[index] == null)
                beatClips[index] = CreateBeat(beatBpms[index], 1, pattern);
            return beatClips[index];
        }

        if (!rebuildProcedural && beatClips[index] != null)
            return beatClips[index];
        return CreateBeat(beatBpms[index], index, pattern);
    }

    private void LoadRealDrumKit()
    {
        kitKick = LoadMonoSample("Audio/Kits/CC0Indigo/Kick");
        kitSnare = LoadMonoSample("Audio/Kits/CC0Indigo/Snare");
        kitHat = LoadMonoSample("Audio/Kits/CC0Indigo/Hat");
        kit808 = LoadMonoSample("Audio/Kits/CC0Indigo/808");
        kitBass = LoadMonoSample("Audio/Kits/CC0Indigo/Bass");
        styleKicks = LoadStyleSamples(new[]
        {
            "bd_808", "bd_boom", "bd_fat", "bd_tek", "bd_haus", "bd_boom", "bd_tek"
        });
        styleSnares = LoadStyleSamples(new[]
        {
            "elec_hi_snare", "drum_snare_hard", "elec_filt_snare", "sn_dub",
            "sn_zome", "glitch_perc3", "elec_hi_snare"
        });
        styleHats = LoadStyleSamples(new[]
        {
            "drum_cymbal_closed", "drum_cymbal_closed", "elec_cymbal",
            "elec_cymbal", "drum_cymbal_closed", "glitch_robot1", "elec_cymbal"
        });
        styleAccents = LoadStyleSamples(new[]
        {
            "elec_chime", "elec_twang", "elec_chime", "glitch_perc3",
            "elec_twang", "glitch_robot1", "elec_chime"
        });
        styleBassSamples = LoadStyleSamples(new[]
        {
            "bass_hard_c", "bass_voxy_c", "bass_trance_c", "bass_hard_c",
            "bass_voxy_c", "bass_hard_c", "bass_trance_c"
        });
        jazzPianoWave = LoadMonoSample(
            "Audio/Instruments/IrisKeys/JazzPianoEbmaj");
        electricPianoWave = LoadMonoSample(
            "Audio/Instruments/IrisKeys/ElectricPianoEbmaj");
        tinyBellWave = LoadMonoSample("Audio/Instruments/MOTinyBellC");
        fahWave = LoadMonoSample("Audio/Instruments/Fah");
        acousticGuitarWave = LoadMonoSample("Audio/Kits/SamplePi/Instruments/aguitar");
        uprightPianoSamples = LoadSampleBank("Audio/Instruments/VCSLKnightPiano",
            new[] { "Cs3", "Ds3", "F3", "G3", "A3" });
        greenGuitarSamples = LoadSampleBank("Audio/Instruments/KaroryferGreenGuitar",
            new[] { "E3", "F3", "Gb3", "G3", "Ab3" });
        hulusiWave = LoadMonoSample("Audio/Kits/SamplePi/Instruments/flute");
        neonDustWave = LoadMonoSample("Audio/Kits/UserAI/NeonDustOneShot");
        neonDustLoop = LoadMonoSample("Audio/Kits/UserAI/NeonDustReferenceLoop");
        neonDustPitchLoops = new float[5][];
        for (var pitch = 0; pitch < neonDustPitchLoops.Length; pitch++)
            neonDustPitchLoops[pitch] = LoadMonoSample($"Audio/Kits/UserAI/NeonDustPitch{pitch}");
        // Use the trimmed vocal phrase from the supplied source recording.
        // Keep the synthesized chop only as a safe missing-asset fallback.
        oiiaCatWave = LoadMonoSample("Audio/Instruments/OiiaCatVocalChop") ??
                       BuildOiiaCatVocalChop();
        realKitLoaded = kitKick != null && kitSnare != null && kitHat != null && kit808 != null;
    }

    private static float[] BuildOiiaCatVocalChop()
    {
        const int rate = MicrophoneSampleRate;
        const float duration = .82f;
        var samples = new float[Mathf.RoundToInt(rate * duration)];
        var starts = new[] { 0f, .19f, .36f, .54f };
        var ends = new[] { .19f, .36f, .54f, duration };
        var fundamentals = new[] { 190f, 238f, 238f, 205f };
        // O / I / I / A formant centers. This is an original synthesized
        // vocal chop, not audio copied from the referenced track.
        var firstFormants = new[] { 480f, 300f, 300f, 760f };
        var secondFormants = new[] { 920f, 2280f, 2280f, 1220f };
        var phase = 0f;

        for (var sample = 0; sample < samples.Length; sample++)
        {
            var time = sample / (float)rate;
            var syllable = time < ends[0] ? 0 : time < ends[1] ? 1 :
                time < ends[2] ? 2 : 3;
            var localTime = time - starts[syllable];
            var localDuration = ends[syllable] - starts[syllable];
            var attack = Mathf.Clamp01(localTime * 90f);
            var release = Mathf.Clamp01((localDuration - localTime) * 26f);
            var syllableEnvelope = attack * release;
            var pitchScoop = 1f + Mathf.Sin(
                Mathf.Clamp01(localTime / localDuration) * Mathf.PI) * .025f;
            var fundamental = fundamentals[syllable] * pitchScoop;
            phase += fundamental / rate;
            phase -= Mathf.Floor(phase);

            var voiced = 0f;
            var weightTotal = 0f;
            for (var harmonic = 1; harmonic <= 14; harmonic++)
            {
                var harmonicFrequency = fundamental * harmonic;
                var firstResonance = Mathf.Exp(-Mathf.Pow(
                    (harmonicFrequency - firstFormants[syllable]) / 270f, 2f));
                var secondResonance = Mathf.Exp(-Mathf.Pow(
                    (harmonicFrequency - secondFormants[syllable]) / 430f, 2f));
                var weight = (.18f + firstResonance + secondResonance * .72f) /
                             harmonic;
                voiced += Mathf.Sin(phase * Mathf.PI * 2f * harmonic) * weight;
                weightTotal += weight;
            }
            voiced /= Mathf.Max(.001f, weightTotal);
            var nasalBuzz = Mathf.Sin(phase * Mathf.PI * 6f) * .09f;
            var air = Mathf.Sin(time * 19317f + syllable * 1.7f) * .018f;
            samples[sample] = (float)Math.Tanh(
                (voiced + nasalBuzz + air) * 1.55f) *
                syllableEnvelope * .82f;
        }

        return samples;
    }

    private float[][] LoadStyleSamples(string[] names)
    {
        var samples = new float[names.Length][];
        for (var i = 0; i < names.Length; i++)
            samples[i] = LoadMonoSample($"Audio/Kits/SamplePi/{names[i]}");
        return samples;
    }

    private float[][] LoadSampleBank(string resourceDirectory, string[] noteNames)
    {
        var samples = new float[noteNames.Length][];
        for (var i = 0; i < noteNames.Length; i++)
            samples[i] = LoadMonoSample($"{resourceDirectory}/{noteNames[i]}");
        return samples;
    }

    private static float[] StyleSample(float[][] samples, int style, float[] fallback)
    {
        return samples != null && style >= 0 && style < samples.Length && samples[style] != null
            ? samples[style]
            : fallback;
    }

    private AudioClip LoadBundledAudioClip(string resourcePath)
    {
        var clip = Resources.Load<AudioClip>(resourcePath);
#if UNITY_EDITOR
        if (clip == null)
        {
            clip = UnityEditor.AssetDatabase.LoadAssetAtPath<AudioClip>(
                "Assets/Resources/" + resourcePath + ".wav");
            if (clip != null && !editorAudioFallbackReported)
            {
                editorAudioFallbackReported = true;
                Debug.LogWarning(
                    "Resources index did not return audio '" + resourcePath +
                    "'. Using its AssetDatabase path for this Editor session.");
            }
        }
#endif
        return clip;
    }

    private float[] LoadMonoSample(string resourcePath)
    {
        var clip = LoadBundledAudioClip(resourcePath);
        if (clip == null) return null;
        if (clip.loadState == AudioDataLoadState.Unloaded &&
            !clip.LoadAudioData())
            return null;
        // LoadAudioData can report that loading started while GetData is not
        // legal yet. Return null for this pass and let the pad retry instead
        // of permanently caching a silent preview.
        if (clip.loadState != AudioDataLoadState.Loaded) return null;
        var interleaved = new float[clip.samples * clip.channels];
        if (!clip.GetData(interleaved, 0)) return null;
        var mono = new float[clip.samples];
        for (var sample = 0; sample < clip.samples; sample++)
        {
            var sum = 0f;
            for (var channel = 0; channel < clip.channels; channel++)
                sum += interleaved[sample * clip.channels + channel];
            mono[sample] = sum / clip.channels;
        }
        return mono;
    }


    private void ApplyStarterPattern()
    {
        ClearPatternAndMelody();
        pattern[0, 0] = pattern[0, 8] = true;
        pattern[1, 4] = pattern[1, 12] = true;
        for (var step = 0; step < 16; step += 2) pattern[2, step] = true;
        SetCuratedMelodyNote(0, 2, 3);
        SetCuratedMelodyNote(6, 3, 2);
        SetCuratedMelodyNote(10, 1, 3);
    }

    private int ThemeBeatIndex()
    {
        if (briefIndex == 2 && soundUnlocked[3]) return 3;
        if (briefIndex == 7 && soundUnlocked[4]) return 4;
        if (briefIndex == 8 && soundUnlocked[3]) return 3;
        return recommendedBeats[briefIndex];
    }

    private void ApplyThemeBeat()
    {
        beatIndex = ThemeBeatIndex();
        creativeMoodIndex = 0;
        ApplyStylePattern(beatIndex);
        RebuildBeat();
        status = SettingsText(
            $"主题“{BriefTitleAt(briefIndex)}”已匹配 {beatNames[beatIndex]}",
            $"BRIEF “{BriefTitleAt(briefIndex)}” MATCHED WITH {beatNames[beatIndex]}");
    }

    private string BeatCharacterSummary()
    {
        var drumHits = 0;
        var melodyHits = 0;
        for (var step = 0; step < 16; step++)
        {
            if (pattern[0, step]) drumHits++;
            if (pattern[1, step]) drumHits++;
            if (pattern[2, step]) drumHits++;
            if (pattern[3, step]) melodyHits++;
        }

        if (melodyHits >= 6 && drumHits <= 13) return "旋律很多，像凌晨还没睡";
        if (drumHits >= 18) return "很挤，很急，像欠款短信";
        if (drumHits <= 10) return "留白很多，态度比声音大";
        if (melodyHits <= 1) return "鼓很认真，旋律暂时失联";
        return "能听，也留了一点可疑的个性";
    }

    private void ApplyCreativeMood(int mood)
    {
        ApplyStylePattern(beatIndex);
        if (mood == 1) // 留白
        {
            for (var step = 0; step < 16; step++)
            {
                if (step % 4 != 0) pattern[2, step] = false;
                if (step != 0 && step != 8) pattern[0, step] = false;
                if (step != 0 && step != 8) pattern[3, step] = false;
            }
            trackVolumes[2] = .58f;
            trackVolumes[3] = 1.18f;
        }
        else if (mood == 2) // 压迫
        {
            pattern[0, 3] = pattern[0, 7] = pattern[0, 11] = pattern[0, 15] = true;
            for (var step = 0; step < 16; step += 2) pattern[2, step] = true;
            if (bassTrackUnlocked)
                pattern[4, 0] = pattern[4, 3] = pattern[4, 8] = pattern[4, 11] = true;
            trackVolumes[0] = 1.28f;
            trackVolumes[4] = 1.32f;
        }
        else if (mood == 3) // 梦幻
        {
            Array.Clear(pattern, 0, pattern.Length);
            pattern[0, 0] = pattern[0, 9] = true;
            pattern[1, 4] = pattern[1, 12] = true;
            for (var step = 0; step < 16; step += 4) pattern[2, step] = true;
            pattern[3, 0] = pattern[3, 4] = pattern[3, 7] =
                pattern[3, 10] = pattern[3, 13] = true;
            trackVolumes[2] = .5f;
            trackVolumes[3] = 1.55f;
        }
        else if (mood == 4) // 商业
        {
            Array.Clear(pattern, 0, pattern.Length);
            pattern[0, 0] = pattern[0, 7] = pattern[0, 10] = true;
            pattern[1, 4] = pattern[1, 12] = true;
            for (var step = 0; step < 16; step += 2) pattern[2, step] = true;
            pattern[3, 0] = pattern[3, 4] = pattern[3, 8] = pattern[3, 12] = true;
            if (bassTrackUnlocked)
                pattern[4, 0] = pattern[4, 7] = pattern[4, 10] = true;
            trackVolumes[0] = 1f;
            trackVolumes[1] = .92f;
            trackVolumes[2] = .76f;
            trackVolumes[3] = 1.28f;
        }

        RebuildBeat();
        var moodNames = new[] { "原始", "留白", "压迫", "梦幻", "商业" };
        status = SettingsText(
            $"制作方向已切换为“{moodNames[mood]}” · 现在随手改两三个格子",
            $"DIRECTION CHANGED TO {moodNames[mood]} · TRY EDITING TWO OR THREE STEPS");
    }

    private void ApplyStylePattern(int style)
    {
        ClearPatternAndMelody();
        if (style == 0) // Trap
        {
            pattern[0, 0] = pattern[0, 6] = pattern[0, 11] = true;
            pattern[1, 8] = true;
            for (var step = 0; step < 16; step += 2) pattern[2, step] = true;
            pattern[2, 15] = true;
            pattern[3, 0] = pattern[3, 7] = pattern[3, 12] = true;
        }
        else if (style == 1) // Boom Bap
        {
            pattern[0, 0] = pattern[0, 7] = pattern[0, 10] = true;
            pattern[1, 4] = pattern[1, 12] = true;
            for (var step = 0; step < 16; step += 2) pattern[2, step] = true;
            pattern[3, 0] = pattern[3, 8] = true;
        }
        else if (style == 2) // PluggnB
        {
            pattern[0, 0] = pattern[0, 9] = true;
            pattern[1, 4] = pattern[1, 12] = true;
            for (var step = 0; step < 16; step += 2) pattern[2, step] = true;
            pattern[2, 15] = true;
            pattern[3, 0] = pattern[3, 4] = pattern[3, 8] = pattern[3, 12] = true;
        }
        else if (style == 3) // UK Drill
        {
            pattern[0, 0] = pattern[0, 3] = pattern[0, 10] = pattern[0, 15] = true;
            pattern[1, 6] = pattern[1, 14] = true;
            pattern[2, 0] = pattern[2, 2] = pattern[2, 5] = pattern[2, 8] =
                pattern[2, 10] = pattern[2, 13] = true;
            pattern[3, 0] = pattern[3, 8] = pattern[3, 11] = true;
        }
        else if (style == 4) // G-Funk
        {
            pattern[0, 0] = pattern[0, 7] = pattern[0, 10] = true;
            pattern[1, 4] = pattern[1, 12] = true;
            for (var step = 0; step < 16; step += 2) pattern[2, step] = true;
            pattern[3, 0] = pattern[3, 4] = pattern[3, 8] = pattern[3, 12] = true;
        }
        else if (style == 5) // Basement Chrome
        {
            pattern[0, 0] = pattern[0, 3] = pattern[0, 7] =
                pattern[0, 10] = pattern[0, 14] = true;
            pattern[1, 4] = pattern[1, 12] = true;
            for (var step = 0; step < 16; step += 2) pattern[2, step] = true;
            pattern[2, 11] = pattern[2, 15] = true;
            pattern[3, 0] = pattern[3, 6] = pattern[3, 11] = true;
        }
        else if (style == 6) // Y2K Cyber
        {
            pattern[0, 0] = pattern[0, 6] = pattern[0, 10] = pattern[0, 15] = true;
            pattern[1, 4] = pattern[1, 12] = true;
            pattern[2, 0] = pattern[2, 2] = pattern[2, 4] = pattern[2, 6] =
                pattern[2, 8] = pattern[2, 10] = pattern[2, 12] = pattern[2, 14] = true;
            pattern[3, 0] = pattern[3, 3] = pattern[3, 7] =
                pattern[3, 10] = pattern[3, 14] = true;
        }
        else // Backboard Beat: simple bounce matching the imported loop
        {
            pattern[0, 0] = pattern[0, 7] = pattern[0, 10] = true;
            pattern[1, 4] = pattern[1, 12] = true;
            for (var step = 0; step < 16; step += 2) pattern[2, step] = true;
            pattern[2, 14] = pattern[2, 15] = true;
            pattern[3, 0] = pattern[3, 8] = true;
        }
        ApplyCuratedMelodyPattern(style);
        if (bassTrackUnlocked)
            ApplyCuratedBassPattern(style);
    }

    private void ClearPatternAndMelody()
    {
        committedChordModeData = null;
        Array.Clear(pattern, 0, pattern.Length);
        Array.Clear(melodyPitches, 0, melodyPitches.Length);
        Array.Clear(melodyLengths, 0, melodyLengths.Length);
        Array.Clear(melodyOctaveOffsets, 0, melodyOctaveOffsets.Length);
        Array.Clear(melodyVelocities, 0, melodyVelocities.Length);
        Array.Clear(melodyLaneLengths, 0, melodyLaneLengths.Length);
        for (var step = 0; step < melodyPitches.Length; step++)
        {
            melodyPitches[step] = -1;
            melodyVelocities[step] = 1f;
        }
    }

    private void SetCuratedMelodyNote(int step, int pitch, int length)
    {
        step = Mathf.Clamp(step, 0, 15);
        pitch = Mathf.Clamp(pitch, 0, safeMelodyDegrees.Length - 1);
        length = Mathf.Clamp(length, 1, 16 - step);
        pattern[3, step] = true;
        melodyPitches[step] = pitch;
        melodyLengths[step] = length;
        melodyOctaveOffsets[step] = 0;
        melodyVelocities[step] = 1f;
        melodyLaneLengths[pitch, step] = length;
    }

    private void ApplyCuratedMelodyPattern(int style)
    {
        // Each preset uses a short, repeatable motif with deliberate rests.
        // This replaces the old step-derived pitches that could jump randomly
        // whenever a style inherited note data from the previous pattern.
        for (var step = 0; step < 16; step++)
            pattern[3, step] = false;
        if (style == 0) // Trap: descending, sparse answer phrase
        {
            SetCuratedMelodyNote(0, 3, 3);
            SetCuratedMelodyNote(6, 2, 2);
            SetCuratedMelodyNote(10, 1, 3);
            SetCuratedMelodyNote(14, 0, 2);
        }
        else if (style == 1) // Boom Bap: two longer sample-like chords
        {
            SetCuratedMelodyNote(0, 2, 4);
            SetCuratedMelodyNote(8, 3, 4);
        }
        else if (style == 2) // PluggnB: airy four-note loop
        {
            SetCuratedMelodyNote(0, 3, 3);
            SetCuratedMelodyNote(4, 4, 3);
            SetCuratedMelodyNote(8, 2, 3);
            SetCuratedMelodyNote(12, 3, 3);
        }
        else if (style == 3) // Drill: dark question and answer
        {
            SetCuratedMelodyNote(0, 1, 3);
            SetCuratedMelodyNote(7, 0, 2);
            SetCuratedMelodyNote(11, 2, 3);
        }
        else if (style == 4) // G-Funk: rising lead movement
        {
            SetCuratedMelodyNote(0, 2, 3);
            SetCuratedMelodyNote(4, 3, 3);
            SetCuratedMelodyNote(8, 4, 3);
            SetCuratedMelodyNote(12, 3, 3);
        }
        else if (style == 5) // Basement: leave room for the vocal
        {
            SetCuratedMelodyNote(0, 1, 4);
            SetCuratedMelodyNote(8, 3, 3);
            SetCuratedMelodyNote(13, 2, 3);
        }
        else if (style == 6) // Y2K: short digital hook
        {
            SetCuratedMelodyNote(0, 3, 2);
            SetCuratedMelodyNote(3, 4, 2);
            SetCuratedMelodyNote(7, 2, 2);
            SetCuratedMelodyNote(10, 3, 2);
            SetCuratedMelodyNote(14, 1, 2);
        }
        else // Backboard Beat: two restrained phrases
        {
            SetCuratedMelodyNote(0, 2, 4);
            SetCuratedMelodyNote(8, 1, 4);
        }
    }

    private void ApplyCuratedBassPattern(int style)
    {
        for (var step = 0; step < 16; step++) pattern[4, step] = false;
        int[] steps;
        switch (style)
        {
            case 0: steps = new[] { 0, 6, 11, 14 }; break;
            case 1: steps = new[] { 0, 7, 10 }; break;
            case 2: steps = new[] { 0, 4, 9, 12 }; break;
            case 3: steps = new[] { 0, 3, 10, 15 }; break;
            case 4: steps = new[] { 0, 7, 10, 14 }; break;
            case 5: steps = new[] { 0, 7, 10, 14 }; break;
            default: steps = new[] { 0, 6, 10, 15 }; break;
        }
        for (var index = 0; index < steps.Length; index++)
            pattern[4, steps[index]] = true;
    }

    private void ApplyProducerPattern()
    {
        ClearPatternAndMelody();
        pattern[0, 0] = pattern[0, 3] = pattern[0, 8] = pattern[0, 11] = true;
        pattern[1, 4] = pattern[1, 12] = true;
        for (var step = 0; step < 16; step++)
            pattern[2, step] = step % 2 == 0 || step == 7 || step == 15;
        SetCuratedMelodyNote(0, 3, 3);
        SetCuratedMelodyNote(5, 2, 2);
        SetCuratedMelodyNote(8, 4, 3);
        SetCuratedMelodyNote(14, 1, 2);
        if (bassTrackUnlocked)
            ApplyCuratedBassPattern(beatIndex);
    }

    private void ApplyBassDemoPattern()
    {
        pattern[4, 0] = pattern[4, 3] = pattern[4, 7] =
            pattern[4, 10] = pattern[4, 14] = true;
    }

    private void RandomizePattern()
    {
        Array.Clear(pattern, 0, pattern.Length);
        pattern[0, 0] = true;
        pattern[1, 4] = pattern[1, 12] = true;
        for (var step = 0; step < 16; step++)
        {
            if (step != 0 && UnityEngine.Random.value < .22f) pattern[0, step] = true;
            if (step % 2 == 0 || UnityEngine.Random.value < .18f) pattern[2, step] = true;
            if (UnityEngine.Random.value < .24f) pattern[3, step] = true;
            if (bassTrackUnlocked && (pattern[0, step] || UnityEngine.Random.value < .10f))
                pattern[4, step] = true;
        }
    }

    private void RebuildBeat(int auditionStep = -1,
        bool playImmediately = true)
    {
        if (beatSource == null) return;
        beatSource.loop = true;
        SyncMelodyRollFromPattern();
        var previousTime = beatSource.clip != null ? beatSource.time : 0f;
        beatClips[beatIndex] = LoadBeatClip(beatIndex, true);
        beatSource.clip = beatClips[beatIndex];
        if (auditionStep >= 0)
        {
            var secondsPerStep = 60f / beatBpms[beatIndex] / 4f;
            var targetStepInSecondBar = 16 + Mathf.Clamp(auditionStep, 0, 15);
            var previewStartStep = Mathf.Max(0, targetStepInSecondBar - 2);
            beatSource.time = Mathf.Min(previewStartStep * secondsPerStep,
                beatSource.clip.length - .01f);
        }
        else
        {
            beatSource.time = Mathf.Min(previousTime, beatSource.clip.length - .01f);
        }
        if (playImmediately)
        {
            beatSource.Play();
            status = SettingsText("Beat已更新 · 所有格子都会自动卡在节拍上",
                "BEAT UPDATED · EVERY STEP STAYS QUANTIZED");
        }
        else
        {
            beatSource.Stop();
            beatSource.time = 0f;
        }
    }

    private bool ApplyProducerFeatBeat(bool playFromStart)
    {
        if (beatSource == null) return false;
        if (producerFeatBeatClip == null)
            producerFeatBeatClip = Resources.Load<AudioClip>(
                "Audio/Feat/BasementChromeFeat60");
        if (producerFeatBeatClip == null)
        {
            Debug.LogWarning(
                "FEAT beat Audio/Feat/BasementChromeFeat60 was not found.");
            return false;
        }

        beatSource.Stop();
        beatSource.clip = producerFeatBeatClip;
        // The producer file is the writing-room backing track. Keep it looping
        // so the Lyrics page never falls silent after its first 60-second pass.
        beatSource.loop = true;
        beatSource.time = 0f;
        if (playFromStart)
            beatSource.Play();
        return true;
    }

    private void SyncMelodyRollFromPattern()
    {
        for (var step = 0; step < 16; step++)
        {
            if (!pattern[3, step])
            {
                melodyPitches[step] = -1;
                melodyLengths[step] = 0;
                melodyOctaveOffsets[step] = 0;
                melodyVelocities[step] = 1f;
                for (var pitch = 0; pitch < 5; pitch++)
                    melodyLaneLengths[pitch, step] = 0;
                continue;
            }
            if (melodyPitches[step] < 0)
                melodyPitches[step] = (step / 2) % safeMelodyDegrees.Length;
            if (melodyLengths[step] <= 0)
                melodyLengths[step] = 2;
            if (melodyVelocities[step] <= 0f)
                melodyVelocities[step] = 1f;
            var hasLaneNote = false;
            for (var pitch = 0; pitch < 5; pitch++)
                hasLaneNote |= melodyLaneLengths[pitch, step] > 0;
            if (!hasLaneNote)
                melodyLaneLengths[Mathf.Clamp(melodyPitches[step], 0, 4), step] =
                    melodyLengths[step];
            RefreshPrimaryMelodyNote(step, melodyPitches[step]);
        }
    }

    private void RefreshPrimaryMelodyNote(int step, int preferredPitch = -1)
    {
        if (step < 0 || step >= 16) return;
        var selectedPitch = -1;
        if (preferredPitch >= 0 && preferredPitch < 5 &&
            melodyLaneLengths[preferredPitch, step] > 0)
        {
            selectedPitch = preferredPitch;
        }
        else
        {
            for (var pitch = 0; pitch < 5; pitch++)
            {
                if (melodyLaneLengths[pitch, step] <= 0) continue;
                selectedPitch = pitch;
                break;
            }
        }

        pattern[3, step] = selectedPitch >= 0;
        melodyPitches[step] = selectedPitch;
        melodyLengths[step] = selectedPitch >= 0
            ? melodyLaneLengths[selectedPitch, step]
            : 0;
    }

    private void CreateFallbackVocal()
    {
        CancelLiveTranscription(true);
        ShowRecordedTranscriptFirstPage();
        quietModeTake = false;
        const int rate = 44100;
        const float duration = 5.5f;
        var samples = new float[Mathf.RoundToInt(rate * duration)];
        for (var i = 0; i < samples.Length; i++)
        {
            var t = i / (float)rate;
            var pulse = Mathf.Max(0f, Mathf.Sin(t * Mathf.PI * 5.4f));
            var envelope = Mathf.Min(1f, t * 8f) * Mathf.Min(1f, (duration - t) * 4f);
            samples[i] = (Mathf.Sin(2f * Mathf.PI * (115f + 12f * Mathf.Sin(t * 3f)) * t) * 0.10f +
                         UnityEngine.Random.Range(-0.025f, 0.025f)) * pulse * envelope;
        }
        vocalClip = AudioClip.Create("Simulated Take", samples.Length, 1, rate, false);
        vocalClip.SetData(samples, 0);
        vocalIsFallback = true;
        vocalContentMode = 0;
        transcribedLyrics = "";
        transcriptionStatus = "模拟 Take 不进行语音转写";
        ResetFlowScore();
        flowScoreFeedback = "模拟 Take 不计分，但可以继续测试流程";
        autoToneClip = null;
        status = SettingsText("模拟Take已生成，可继续验证完整流程",
            "SIMULATED TAKE CREATED · FULL FLOW CAN CONTINUE");
    }

    private void CreateQuietTake()
    {
        CreateFallbackVocal();
        quietModeTake = true;
        transcriptionUsesLyricGuide = true;
        vocalContentMode = 1;
        transcribedLyrics = CleanTranscript(lyrics);
        transcriptionStatus = "安静模式 · 使用歌词本内容，不分析麦克风";
        ResetFlowScore();
        if (!string.IsNullOrWhiteSpace(transcribedLyrics))
            UpdateFlowScore(transcribedLyrics, true);
        flowScoreFeedback = "安静模式已启用 · 关键词与押韵按歌词本计算";
        status = SettingsText("安静模式 Take 已保存 · 可以继续混音和发行",
            "QUIET-MODE TAKE SAVED · CONTINUE TO MIX AND RELEASE");
    }

    private static AudioClip TrimClipRange(AudioClip source, int startSample, int endSample)
    {
        startSample = Mathf.Clamp(startSample, 0, source.samples - 1);
        endSample = Mathf.Clamp(endSample, startSample + 1, source.samples);
        var lengthSamples = endSample - startSample;
        var sourceData = new float[source.samples * source.channels];
        source.GetData(sourceData, 0);
        var data = new float[lengthSamples * source.channels];
        Array.Copy(sourceData, startSample * source.channels, data, 0, data.Length);
        var clip = AudioClip.Create("Recorded Verse", lengthSamples, source.channels, source.frequency, false);
        clip.SetData(data, 0);
        return clip;
    }

    private static int PositiveModulo(int value, int modulus)
    {
        if (modulus <= 0) return 0;
        var result = value % modulus;
        return result < 0 ? result + modulus : result;
    }

    private static int CircularSampleDistance(int startSample, int endSample, int totalSamples)
    {
        if (totalSamples <= 0) return 0;
        startSample = PositiveModulo(startSample, totalSamples);
        endSample = PositiveModulo(endSample, totalSamples);
        return endSample >= startSample
            ? endSample - startSample
            : totalSamples - startSample + endSample;
    }

    private static AudioClip TrimCircularClipRange(AudioClip source, int startSample, int endSample)
    {
        if (source == null || source.samples <= 0)
            return null;

        startSample = PositiveModulo(startSample, source.samples);
        endSample = PositiveModulo(endSample, source.samples);
        var lengthSamples = CircularSampleDistance(startSample, endSample, source.samples);
        if (lengthSamples <= 0)
            return null;

        var channels = Mathf.Max(1, source.channels);
        var data = new float[lengthSamples * channels];
        var tailFrames = Mathf.Min(lengthSamples, source.samples - startSample);
        var tail = new float[tailFrames * channels];
        if (!source.GetData(tail, startSample))
            return null;
        Array.Copy(tail, 0, data, 0, tail.Length);

        var headFrames = lengthSamples - tailFrames;
        if (headFrames > 0)
        {
            var head = new float[headFrames * channels];
            if (!source.GetData(head, 0))
                return null;
            Array.Copy(head, 0, data, tail.Length, head.Length);
        }

        var clip = AudioClip.Create(
            "Recorded Verse", lengthSamples, channels, source.frequency, false);
        clip.SetData(data, 0);
        return clip;
    }

    private AudioClip ActiveVocalClip()
    {
        if (!autoToneUnlocked || !autoToneEnabled || vocalClip == null)
            return vocalClip;
        if (autoToneClip == null)
            autoToneClip = CreateAutoToneClip(vocalClip);
        return autoToneClip;
    }

    private AudioClip CreateAutoToneClip(AudioClip source)
    {
        var interleaved = new float[source.samples * source.channels];
        source.GetData(interleaved, 0);
        var mono = new float[source.samples];
        for (var sample = 0; sample < source.samples; sample++)
        {
            var sum = 0f;
            for (var channel = 0; channel < source.channels; channel++)
                sum += interleaved[sample * source.channels + channel];
            mono[sample] = sum / source.channels;
        }

        const int frameSize = 1024;
        var frameCount = Mathf.CeilToInt(mono.Length / (float)frameSize);
        var targetFrequencies = new float[frameCount];
        var correctionSemitones = new float[frameCount];
        var lastFrequency = melodyRoots[beatIndex] * 2f;
        for (var frame = 0; frame < frameCount; frame++)
        {
            var start = frame * frameSize;
            var end = Mathf.Min(start + frameSize, mono.Length);
            var crossings = 0;
            var energy = 0f;
            for (var sample = start + 1; sample < end; sample++)
            {
                energy += Mathf.Abs(mono[sample]);
                if (mono[sample - 1] <= 0f && mono[sample] > 0f &&
                    Mathf.Abs(mono[sample] - mono[sample - 1]) > .006f)
                    crossings++;
            }
            var estimated = crossings * source.frequency / (float)Mathf.Max(1, end - start);
            if (energy / Mathf.Max(1, end - start) > .008f && estimated >= 65f && estimated <= 700f)
            {
                lastFrequency = QuantizeFrequencyToBeat(estimated);
                correctionSemitones[frame] = Mathf.Clamp(
                    12f * Mathf.Log(lastFrequency / estimated, 2f), -6f, 6f);
            }
            else
            {
                correctionSemitones[frame] = frame > 0 ? correctionSemitones[frame - 1] : 0f;
            }
            targetFrequencies[frame] = lastFrequency;
        }

        var pitchCorrected = new float[mono.Length];
        try
        {
            if (sm_pitch_correct(mono, mono.Length, source.frequency,
                    correctionSemitones, correctionSemitones.Length, frameSize, pitchCorrected) == 1)
            {
                autoToneEngineStatus = "SIGNALSMITH DSP · FORMANT LOCK";
                var finished = FinishMelodicTrapVocal(mono, pitchCorrected, source.frequency);
                var correctedClip = AudioClip.Create("AUTO TUNE Take · Signalsmith",
                    finished.Length, 1, source.frequency, false);
                correctedClip.SetData(finished, 0);
                return correctedClip;
            }
        }
        catch (Exception exception) when (
            exception is DllNotFoundException ||
            exception is EntryPointNotFoundException ||
            exception is BadImageFormatException)
        {
            autoToneEngineStatus = "DSP 插件不可用 · 使用旧版回退";
        }

        autoToneEngineStatus = "DSP 回退模式";
        var processed = new float[mono.Length];
        var phase = 0f;
        var envelope = 0f;
        var lowPassVoice = 0f;
        var smoothedFrequency = targetFrequencies.Length > 0 ? targetFrequencies[0] : 110f;
        for (var sample = 0; sample < mono.Length; sample++)
        {
            var frame = Mathf.Min(sample / frameSize, targetFrequencies.Length - 1);
            // Fast stepping is intentional: this is the obvious Korean rage-rap / cyber vocal mode.
            smoothedFrequency = Mathf.Lerp(smoothedFrequency, targetFrequencies[frame], .11f);
            phase += smoothedFrequency / source.frequency;
            phase -= Mathf.Floor(phase);
            envelope = Mathf.Lerp(envelope, Mathf.Abs(mono[sample]), .035f);
            lowPassVoice = Mathf.Lerp(lowPassVoice, mono[sample], .075f);
            var consonants = mono[sample] - lowPassVoice;

            var sineCarrier = Mathf.Sin(phase * Mathf.PI * 2f);
            var sawCarrier = phase * 2f - 1f;
            var octaveCarrier = Mathf.Sin(phase * Mathf.PI * 4f);
            var pulseCarrier = sineCarrier >= 0f ? 1f : -1f;
            var carrier = sineCarrier * .56f + sawCarrier * .20f +
                          octaveCarrier * .16f + pulseCarrier * .08f;
            carrier = Mathf.Round(carrier * 42f) / 42f;

            // Keep the rapper recognizable while a tightly quantized carrier colors the vowels.
            var voiceGate = Mathf.Clamp01((envelope - .003f) * 70f);
            var roboticLayer = carrier * Mathf.Pow(envelope, .44f) * voiceGate * .54f;
            var formantMotion = Mathf.Sin(phase * Mathf.PI * 6f +
                                         Mathf.Clamp(mono[sample] * 4f, -1f, 1f)) *
                                Mathf.Sqrt(envelope) * voiceGate * .07f;
            var compressedVoice = (float)Math.Tanh(mono[sample] * 2.55f) * .48f;
            var crispConsonants = consonants * .38f;
            var shortDouble = sample > 882 ? processed[sample - 882] * .075f : 0f;
            var shimmer = sample > 1764 ? processed[sample - 1764] * .035f : 0f;
            processed[sample] = Mathf.Clamp(
                compressedVoice + roboticLayer + formantMotion +
                crispConsonants + shortDouble + shimmer,
                -.96f, .96f);
        }

        var clip = AudioClip.Create("AUTO TUNE Take", processed.Length, 1, source.frequency, false);
        clip.SetData(processed, 0);
        return clip;
    }

    private static float[] FinishMelodicTrapVocal(float[] original, float[] corrected, int sampleRate)
    {
        var result = new float[corrected.Length];
        var shortDelay = Mathf.RoundToInt(sampleRate * .085f);
        var spaceDelay = Mathf.RoundToInt(sampleRate * .19f);
        var lowPass = 0f;
        for (var sample = 0; sample < corrected.Length; sample++)
        {
            lowPass = Mathf.Lerp(lowPass, corrected[sample], .16f);
            var presence = corrected[sample] - lowPass;
            var tunedLead = (float)Math.Tanh(corrected[sample] * 1.72f) * .78f;
            var identity = original[sample] * .16f;
            var doubleVoice = sample >= shortDelay ? result[sample - shortDelay] * .105f : 0f;
            var darkSpace = sample >= spaceDelay ? result[sample - spaceDelay] * .055f : 0f;
            result[sample] = Mathf.Clamp(
                tunedLead + identity + presence * .12f + doubleVoice + darkSpace,
                -.97f, .97f);
        }
        return result;
    }

    private float QuantizeFrequencyToBeat(float frequency)
    {
        var midi = Mathf.RoundToInt(69f + 12f * Mathf.Log(frequency / 440f, 2f));
        var rootMidi = Mathf.RoundToInt(69f + 12f *
                                       Mathf.Log(Mathf.Max(20f, melodyRoots[beatIndex]) / 440f, 2f));
        var bestMidi = midi;
        var bestDistance = 99;
        for (var candidate = midi - 6; candidate <= midi + 6; candidate++)
        {
            var degree = ((candidate - rootMidi) % 12 + 12) % 12;
            var allowed = false;
            for (var i = 0; i < pitchScaleDegrees.Length; i++)
                if (degree == pitchScaleDegrees[i]) allowed = true;
            if (!allowed) continue;
            var distance = Mathf.Abs(candidate - midi);
            if (distance >= bestDistance) continue;
            bestDistance = distance;
            bestMidi = candidate;
        }
        return 440f * Mathf.Pow(2f, (bestMidi - 69f) / 12f);
    }

    private float RenderPrimaryMelodySample(int style, int pitchLane,
        float melodyAgeSteps, float melodyNoteLength, float melodyAgeSeconds,
        int octaveOffset = 0, float velocity = 1f)
    {
        if (melodyAgeSteps >= melodyNoteLength) return 0f;

        pitchLane = Mathf.Clamp(pitchLane, 0, safeMelodyDegrees.Length - 1);
        var activeNeonLoop = neonDustPitchLoops != null &&
                             pitchLane < neonDustPitchLoops.Length &&
                             neonDustPitchLoops[pitchLane] != null
            ? neonDustPitchLoops[pitchLane]
            : neonDustLoop;
        if (melodyInstrument == 4 && activeNeonLoop != null)
        {
            var sourceIndex = Mathf.Clamp(
                Mathf.FloorToInt(melodyAgeSeconds * 44100f *
                                 Mathf.Pow(2f, octaveOffset)),
                0, activeNeonLoop.Length - 1);
            var sliceAttack = Mathf.Clamp01(melodyAgeSteps * 9f);
            var sliceRelease = Mathf.Clamp01(
                (melodyNoteLength - melodyAgeSteps) * 3.8f);
            return ReadSample(activeNeonLoop, sourceIndex) *
                   sliceAttack * sliceRelease * .52f * velocity;
        }
        if (melodyInstrument == 4) return 0f;

        var semitones = safeMelodyDegrees[pitchLane];
        var note = melodyRoots[style] * Mathf.Pow(2f,
            semitones / 12f + octaveOffset);
        if (melodyInstrument == OiiaCatMelodyInstrument)
        {
            if (oiiaCatWave == null || oiiaCatWave.Length < 2)
                oiiaCatWave = BuildOiiaCatVocalChop();
            var vocal = ReadPitchedCustomMelodySample(oiiaCatWave,
                OiiaCatSampleRoot, note * 2f, melodyAgeSeconds);
            var noteDuration = melodyNoteLength *
                               (60f / beatBpms[style] / 4f);
            var envelope = Mathf.Clamp01(melodyAgeSeconds * 90f) *
                           Mathf.Clamp01(
                               (noteDuration - melodyAgeSeconds) * 18f);
            return vocal * envelope * .34f * velocity;
        }
        var attack = Mathf.Clamp01(melodyAgeSeconds *
                                   (style == 1 || style == 5 ? 5f : 18f));
        var decay = Mathf.Exp(-melodyAgeSteps *
                              (style == 1 || style == 5 ? .17f :
                                  style == 6 ? .58f : .32f));
        var melodyEnvelope = attack * decay;

        // Use note-local time so the keyboard preview and every grid trigger
        // start from the same waveform phase.
        var phaseTime = melodyAgeSeconds;
        var fundamental = Mathf.Sin(2f * Mathf.PI * note * phaseTime);
        var lead = fundamental;
        if (style == 0)
            lead = fundamental * .72f +
                   Mathf.Sin(2f * Mathf.PI * note * 2.01f * phaseTime) * .20f +
                   Mathf.Sin(2f * Mathf.PI * note * 3.99f * phaseTime) * .08f;
        else if (style == 1)
            lead = fundamental * .55f +
                   Mathf.Sin(2f * Mathf.PI * note * 1.003f * phaseTime) * .22f +
                   Mathf.Sin(2f * Mathf.PI * note * 2f * phaseTime) * .14f;
        else if (style == 2)
            lead = fundamental * .48f +
                   Mathf.Sin(2f * Mathf.PI * note * 2.01f * phaseTime) * .34f +
                   Mathf.Sin(2f * Mathf.PI * note * .5f * phaseTime) * .18f;
        else if (style == 3)
            lead = fundamental * .62f +
                   Mathf.Sin(2f * Mathf.PI * note * 2.67f * phaseTime) * .25f;
        else if (style == 4)
            lead = fundamental * .82f +
                   Mathf.Sin(2f * Mathf.PI * note * 2f * phaseTime) * .10f;
        else if (style == 5)
            lead = Mathf.Sign(fundamental) * .42f +
                   Mathf.Sin(2f * Mathf.PI * note * .501f * phaseTime) * .30f;
        else
            lead = fundamental * .42f +
                   Mathf.Sin(2f * Mathf.PI * note * 1.007f * phaseTime) * .30f +
                   Mathf.Sin(2f * Mathf.PI * note * 2f * phaseTime) * .18f;

        if (melodyInstrument == 0 || melodyInstrument == 1)
        {
            var pianoNote = note < 130f ? note * 2f : note;
            var pianoSample = melodyInstrument == 0
                ? jazzPianoWave
                : electricPianoWave;
            if (pianoSample != null && pianoSample.Length > 1)
            {
                lead = ReadPitchedCustomMelodySample(pianoSample,
                    IrisKeysSampleRoot, pianoNote, melodyAgeSeconds);
                var noteDuration = melodyNoteLength *
                                   (60f / beatBpms[style] / 4f);
                melodyEnvelope = Mathf.Clamp01(melodyAgeSeconds * 70f) *
                                 Mathf.Clamp01(
                                     (noteDuration - melodyAgeSeconds) * 12f);
            }
            else
            {
                var pianoAttack = Mathf.Clamp01(melodyAgeSeconds * 55f);
                var pianoDecay = Mathf.Exp(-melodyAgeSeconds * 2.15f);
                var hammer = Mathf.Sin(2f * Mathf.PI * note * 4f *
                                       melodyAgeSeconds) *
                             Mathf.Exp(-melodyAgeSeconds * 30f) * .30f;
                lead = ReadWavetable(electricPianoWave, note,
                           melodyAgeSeconds) * .78f +
                       ReadWavetable(electricPianoWave, note * .5f,
                           melodyAgeSeconds) * .18f + hammer;
                melodyEnvelope = pianoAttack * pianoDecay;
            }
        }
        else if (melodyInstrument == 2)
        {
            var breathVibrato = 1f + Mathf.Sin(
                2f * Mathf.PI * 5.2f * melodyAgeSeconds) * .008f;
            lead = ReadWavetable(hulusiWave, note * breathVibrato,
                       melodyAgeSeconds) * .82f +
                   Mathf.Sin(2f * Mathf.PI * note * .5f *
                             melodyAgeSeconds) * .12f;
            melodyEnvelope *= Mathf.Clamp01(melodyAgeSeconds * 4f);
        }
        else if (melodyInstrument == 3)
        {
            var guitarNote = note * 2f;
            if (HasSampleBank(greenGuitarSamples))
            {
                lead = ReadPitchedInstrumentSample(
                    greenGuitarSamples, greenGuitarSampleFrequencies,
                    guitarNote, melodyAgeSeconds);
                melodyEnvelope = Mathf.Clamp01(melodyAgeSeconds * 90f);
            }
            else
            {
                var guitarAttack = Mathf.Clamp01(melodyAgeSeconds * 80f);
                var guitarDecay = Mathf.Exp(-melodyAgeSeconds * 4.8f);
                var pick = Mathf.Sin(2f * Mathf.PI * guitarNote * 3.01f *
                                     melodyAgeSeconds) *
                           Mathf.Exp(-melodyAgeSeconds * 36f) * .42f;
                lead = ReadWavetable(acousticGuitarWave, guitarNote,
                           melodyAgeSeconds) * .82f +
                       ReadWavetable(acousticGuitarWave, guitarNote * 2.01f,
                           melodyAgeSeconds) * .16f + pick;
                melodyEnvelope = guitarAttack * guitarDecay;
            }
        }
        else if (melodyInstrument == TinyBellMelodyInstrument)
        {
            lead = ReadPitchedCustomMelodySample(tinyBellWave,
                TinyBellSampleRoot, note * 8f, melodyAgeSeconds);
            var noteDuration = melodyNoteLength *
                               (60f / beatBpms[style] / 4f);
            melodyEnvelope = Mathf.Clamp01(melodyAgeSeconds * 110f) *
                             Mathf.Clamp01(
                                 (noteDuration - melodyAgeSeconds) * 8f);
        }
        else if (melodyInstrument == FahMelodyInstrument)
        {
            lead = ReadPitchedCustomMelodySample(fahWave,
                FahSampleRoot, note * 2f, melodyAgeSeconds);
            var noteDuration = melodyNoteLength *
                               (60f / beatBpms[style] / 4f);
            melodyEnvelope = Mathf.Clamp01(melodyAgeSeconds * 100f) *
                             Mathf.Clamp01(
                                 (noteDuration - melodyAgeSeconds) * 10f);
        }
        else if (melodyInstrument == CutestBellMelodyInstrument)
        {
            // Native rendering of MO_SS_Pluck_Cutest_Bell_by_Petal.xml.
            // The source is an Astra synth preset, not an audio sample, so its
            // FM oscillators and 1.5ms / 147ms / 587ms pluck envelope are
            // reproduced here without requiring the Astra plug-in at runtime.
            lead = RenderCutestBellPreset(note * 2f, melodyAgeSeconds);
            var presetAttack = Mathf.Clamp01(melodyAgeSeconds / .0015f);
            var presetStrike = Mathf.Exp(-melodyAgeSeconds / .14739935f);
            var presetTail = Mathf.Exp(-melodyAgeSeconds / .58732724f);
            melodyEnvelope = presetAttack *
                             (presetStrike * .76f + presetTail * .24f);
        }
        else if (melodyInstrument == Startup1995BellMelodyInstrument)
        {
            // Native rendering of MO_SS_Bells_1995_Startup_by_daywaiter.xml.
            // The preset combines exponential FM, an octave oscillator and
            // asymmetric 100ms / 254ms delay into a nostalgic startup chime.
            lead = Render1995StartupBellPreset(note * 2f,
                melodyAgeSeconds);
            melodyEnvelope = 1f;
        }
        else if (IsCustomMelodyInstrument(melodyInstrument))
        {
            var customSlot = melodyInstrument - CustomMelodyInstrumentStart;
            if (customSlot >= 0 && customSlot < CustomMelodySlotCount)
            {
                lead = ReadPitchedCustomMelodySample(
                    customMelodySamples[customSlot],
                    customMelodySampleRoots[customSlot], note * 2f,
                    melodyAgeSeconds);
                var noteDuration = melodyNoteLength *
                                   (60f / beatBpms[style] / 4f);
                melodyEnvelope = Mathf.Clamp01(melodyAgeSeconds * 90f) *
                                 Mathf.Clamp01(
                                     (noteDuration - melodyAgeSeconds) * 14f);
            }
        }

        var gridRelease = Mathf.SmoothStep(0f, 1f,
            Mathf.Clamp01((melodyNoteLength - melodyAgeSteps) * 2.5f));
        melodyEnvelope *= gridRelease;
        var chordThird = note *
                         (style == 1 || style == 4 ? 1.25992f : 1.18921f);
        var chordFifth = note * 1.49831f;
        var chord = Mathf.Sin(2f * Mathf.PI * chordThird * phaseTime) * .09f +
                    Mathf.Sin(2f * Mathf.PI * chordFifth * phaseTime) * .06f;
        var echo = melodyAgeSteps > 2f
            ? Mathf.Sin(2f * Mathf.PI * note * phaseTime) *
              Mathf.Exp(-(melodyAgeSteps - 2f) * .7f) * .16f
            : 0f;
        var melodyGain = style == 3 ? .085f : style == 5 ? .075f : .105f;
        var instrumentGain = melodyInstrument == 0 ? 1.42f :
            melodyInstrument == 1 ? 1.38f :
            melodyInstrument == 3 ? 1.46f :
            melodyInstrument == TinyBellMelodyInstrument ? 1.12f :
            melodyInstrument == CutestBellMelodyInstrument ? 1.22f :
            melodyInstrument == Startup1995BellMelodyInstrument ? 1.18f :
            melodyInstrument == FahMelodyInstrument ? 1.34f :
            IsCustomMelodyInstrument(melodyInstrument) ? 1.28f : 1f;
        var sharedLayerGain = melodyInstrument == 0 ? .08f :
            melodyInstrument == 1 ? .08f :
            melodyInstrument == 3 ? .12f :
            melodyInstrument == TinyBellMelodyInstrument ? .04f :
            melodyInstrument == CutestBellMelodyInstrument ? .03f :
            melodyInstrument == Startup1995BellMelodyInstrument ? .025f :
            melodyInstrument == FahMelodyInstrument ? .035f :
            IsCustomMelodyInstrument(melodyInstrument) ? .08f : .34f;
        var voice = (lead * instrumentGain +
                     (chord + echo) * sharedLayerGain) *
                    melodyEnvelope * melodyGain;

        if (melodyInstrument != 0 && melodyInstrument != 1 &&
            melodyInstrument != 3 &&
            !IsCustomMelodyInstrument(melodyInstrument) &&
            melodyInstrument != TinyBellMelodyInstrument &&
            melodyInstrument != CutestBellMelodyInstrument &&
            melodyInstrument != Startup1995BellMelodyInstrument &&
            melodyInstrument != FahMelodyInstrument)
        {
            var bassFrequency = note / (style == 4 ? 2f : 4f);
            voice += Mathf.Sin(2f * Mathf.PI * bassFrequency * phaseTime) *
                     melodyEnvelope * (style == 1 ? .012f : .018f);
        }
        return ApplyChordModeStyleTimbre(voice * velocity, note,
            phaseTime, melodyAgeSteps);
    }

    private static float RenderCutestBellPreset(float note, float ageSeconds)
    {
        var phase = 2f * Mathf.PI * note * ageSeconds;
        var fmDecay = Mathf.Exp(-ageSeconds * 7f);

        // Astra oscillator 1: FM amount .5, 2:1 operator relationship.
        var osc1Mod = Mathf.Sin(phase * 2f) * .5f * fmDecay;
        var osc1 = Mathf.Sin(phase + osc1Mod);

        // Astra oscillator 2: very high, slightly inharmonic partial. This is
        // what gives the preset its small glass-bell sparkle.
        const float brightRatio = 10.4092469f;
        var osc2Mod = Mathf.Sin(phase * 2f) * .0545706f;
        var osc2 = Mathf.Sin(phase * brightRatio + osc2Mod) *
                   Mathf.Exp(-ageSeconds * 9f);

        // The preset also enables a -12 semitone sub oscillator and chorus.
        var sub = Mathf.Sin(phase * .5f);
        var chorus = Mathf.Sin(phase * .997f) +
                     Mathf.Sin(phase * 1.003f);
        var pick = Mathf.Sin(phase * 4.01f) *
                   Mathf.Exp(-ageSeconds * 28f);

        return osc1 * .43f + osc2 * .17f + sub * .18f +
               chorus * .08f + pick * .22f;
    }

    private static float Render1995StartupBellPreset(float note,
        float ageSeconds)
    {
        var dry = Render1995StartupBellVoice(note, ageSeconds);
        var delayLeft = ageSeconds > .1f
            ? Render1995StartupBellVoice(note, ageSeconds - .1f) * .20f
            : 0f;
        var delayRight = ageSeconds > .2544878f
            ? Render1995StartupBellVoice(note,
                ageSeconds - .2544878f) * .14f
            : 0f;
        return dry + delayLeft + delayRight;
    }

    private static float Render1995StartupBellVoice(float note,
        float voiceAge)
    {
        var attack = Mathf.Clamp01(voiceAge / .00177525f);
        var envelope = attack *
                       (.1963906f + .8036094f * Mathf.Exp(-voiceAge));
        var fineTune = Mathf.Pow(2f, -.1911563f / 12f);
        var phase = 2f * Mathf.PI * note * fineTune * voiceAge;

        // Oscillator 1 follows the preset's exponential 3.5-ratio FM.
        var fm = Mathf.Sin(phase * 3.5f) * .3967969f *
                 Mathf.Exp(-voiceAge * 2.8f);
        var body = Mathf.Sin(phase + fm * (1f + Mathf.Abs(fm) * 1.7f));

        // Oscillator 2 is one octave above with a short, glassy FM strike.
        var upperPhase = phase * 2f;
        var upperFm = Mathf.Sin(upperPhase * 2f) * .5f *
                      Mathf.Exp(-voiceAge * 5.5f);
        var upper = Mathf.Sin(upperPhase + upperFm) * .2571875f;
        var glass = Mathf.Sin(phase * 6.02f) *
                    Mathf.Exp(-voiceAge * 8f) * .13f;
        return (body * .72f + upper + glass) * envelope;
    }

    private AudioClip CreateBeat(int bpm, int style, bool[,] sequence)
    {
        const int rate = 44100;
        const int bars = 4;
        var secondsPerBeat = 60f / bpm;
        var samplesPerStep = secondsPerBeat * rate / 4f;
        var duration = secondsPerBeat * 4f * bars;
        var samples = new float[Mathf.CeilToInt(duration * rate)];
        var random = new System.Random(1708 + style * 97);
        var activeKick = ActiveKickSample(style);
        var activeSnare = ActiveSnareSample(style);
        var activeHat = ActiveHatSample(style);
        var activeAccent = StyleSample(styleAccents, style, null);
        var customMelodyNotes = BuildCustomMelodyGridNotes(
            style, sequence, secondsPerBeat / 4f);
        var renderCustomMelody = customMelodyNotes != null;
        for (var i = 0; i < samples.Length; i++)
        {
            var t = i / (float)rate;
            var beat = t / secondsPerBeat;
            var step = Mathf.FloorToInt(beat * 4f) % 16;
            var stepPhase = (beat * 4f) - Mathf.Floor(beat * 4f);
            var eventSample = Mathf.FloorToInt(stepPhase * samplesPerStep);
            var value = 0f;

            var trackStart = value;
            if (sequence[0, step])
            {
                if (activeKick != null)
                {
                    value += ReadSample(activeKick, eventSample) *
                             (style == 1 ? .72f : style == 5 ? .94f : style == 6 ? .78f : .88f);
                    if (style == 0 || style == 2 || style == 3 || style == 5)
                        value += ReadSample(kit808, eventSample) * (style == 5 ? .52f : .38f);
                }
                else
                {
                    var kickBase = style == 0 ? 48f : style == 1 ? 62f :
                        style == 2 ? 54f : style == 3 ? 44f : style == 5 ? 46f : 68f;
                    var env = Mathf.Exp(-stepPhase * (style == 1 ? 28f : 22f));
                    value += Mathf.Sin(2f * Mathf.PI * (kickBase - stepPhase * 18f) * t) *
                             env * (style == 1 ? .56f : .68f);
                }
            }
            value = trackStart + (value - trackStart) * trackVolumes[0] *
                    KickOutputGain;
            trackStart = value;
            if (sequence[1, step])
            {
                if (activeSnare != null)
                    value += ReadSample(activeSnare, eventSample) *
                             (style == 0 ? .86f : style == 5 ? .78f : .72f);
                else
                {
                    var env = Mathf.Exp(-stepPhase * (style == 1 ? 27f : 35f));
                    var noiseAmount = style == 1 ? .38f : style == 2 ? .18f : .28f;
                    value += ((float)random.NextDouble() * 2f - 1f) * env * noiseAmount;
                    if (style == 2 || style == 4)
                        value += Mathf.Sin(2f * Mathf.PI * 190f * t) * env * .12f;
                }
                if (style == 5)
                {
                    var chromeEnv = Mathf.Exp(-stepPhase * 46f);
                    var chromeRing = Mathf.Sin(2f * Mathf.PI * 487f * t) +
                                     Mathf.Sin(2f * Mathf.PI * 731f * t) * .55f;
                    value += chromeRing * chromeEnv * .16f;
                }
                if (style == 6)
                {
                    var digitalEnv = Mathf.Exp(-stepPhase * 31f);
                    value += Mathf.Sin(2f * Mathf.PI * 238f * t) * digitalEnv * .10f;
                }
            }
            value = trackStart + (value - trackStart) * trackVolumes[1];
            trackStart = value;
            if (sequence[2, step])
            {
                var hatVelocity = step % 4 == 0 ? .24f : .16f;
                if (activeHat != null)
                    value += ReadSample(activeHat, eventSample) * hatVelocity;
                else
                {
                    var env = Mathf.Exp(-stepPhase * 55f);
                    value += ((float)random.NextDouble() * 2f - 1f) * env * 0.065f;
                }
                if (style == 6)
                {
                    var sparkleEnv = Mathf.Exp(-stepPhase * 70f);
                    value += Mathf.Sin(2f * Mathf.PI * 6200f * t) * sparkleEnv * .025f;
                }
            }
            value = trackStart + (value - trackStart) * trackVolumes[2];
            trackStart = value;
            if (sequence[3, step] && activeAccent != null)
                value += ReadSample(activeAccent, eventSample) *
                         (style == 2 || style == 6 ? .20f : .11f);

            // Turn isolated grid triggers into sustained notes while keeping
            // every visible 16-step pass sonically identical.
            var melodyAgeSteps = 99f;
            var melodyTriggerStep = step;
            for (var back = 0; back < 16; back++)
            {
                var candidate = (step - back + 16) % 16;
                if (!sequence[3, candidate]) continue;
                melodyAgeSteps = back + stepPhase;
                melodyTriggerStep = candidate;
                break;
            }
            var melodyNoteLength = melodyTriggerStep >= 0 && melodyTriggerStep < melodyLengths.Length &&
                                   melodyLengths[melodyTriggerStep] > 0
                ? melodyLengths[melodyTriggerStep]
                : Mathf.RoundToInt(melodySustainSteps[style]);
            var activePitchLane = melodyPitches[melodyTriggerStep] >= 0
                ? Mathf.Clamp(melodyPitches[melodyTriggerStep], 0, 4)
                : 2;
            var activeOctaveOffset = melodyTriggerStep >= 0 &&
                                     melodyTriggerStep < melodyOctaveOffsets.Length
                ? Mathf.Clamp(melodyOctaveOffsets[melodyTriggerStep], -1, 1)
                : 0;
            var activeVelocity = melodyTriggerStep >= 0 &&
                                 melodyTriggerStep < melodyVelocities.Length &&
                                 melodyVelocities[melodyTriggerStep] > 0f
                ? Mathf.Clamp01(melodyVelocities[melodyTriggerStep])
                : 1f;
            if (IsCustomMelodyInstrument(melodyInstrument))
            {
                var customSlot = melodyInstrument - CustomMelodyInstrumentStart;
                if (customSlot >= 0 && customSlot < CustomMelodySlotCount &&
                    customMelodySamples[customSlot] != null)
                {
                    var semitones = safeMelodyDegrees[activePitchLane];
                    var targetFrequency = melodyRoots[style] *
                                          Mathf.Pow(2f, semitones / 12f +
                                                     activeOctaveOffset) * 2f;
                    var playbackRate = targetFrequency /
                                       Mathf.Max(20f,
                                           customMelodySampleRoots[customSlot]);
                    var sampleSeconds = customMelodySamples[customSlot].Length /
                                        (MicrophoneSampleRate *
                                         Mathf.Max(.08f, playbackRate));
                    var sampleSteps = Mathf.CeilToInt(sampleSeconds /
                        Mathf.Max(.01f, secondsPerBeat / 4f));
                    // Grid cells choose when a one-shot starts. They should not
                    // silently crop a longer recording after a single step.
                    melodyNoteLength = Mathf.Max(melodyNoteLength, sampleSteps);
                }
            }
            else if (melodyInstrument == TinyBellMelodyInstrument &&
                     tinyBellWave != null && tinyBellWave.Length > 1)
            {
                var semitones = safeMelodyDegrees[activePitchLane];
                var targetFrequency = melodyRoots[style] *
                                      Mathf.Pow(2f, semitones / 12f +
                                                 activeOctaveOffset) * 8f;
                var playbackRate = targetFrequency / TinyBellSampleRoot;
                var sampleSeconds = tinyBellWave.Length /
                                    (MicrophoneSampleRate *
                                     Mathf.Max(.08f, playbackRate));
                var sampleSteps = Mathf.CeilToInt(sampleSeconds /
                    Mathf.Max(.01f, secondsPerBeat / 4f));
                melodyNoteLength = Mathf.Max(melodyNoteLength, sampleSteps);
            }
            else if (melodyInstrument == FahMelodyInstrument &&
                     fahWave != null && fahWave.Length > 1)
            {
                var semitones = safeMelodyDegrees[activePitchLane];
                var targetFrequency = melodyRoots[style] *
                                      Mathf.Pow(2f, semitones / 12f +
                                                 activeOctaveOffset) * 2f;
                var playbackRate = targetFrequency / FahSampleRoot;
                var sampleSeconds = fahWave.Length /
                                    (MicrophoneSampleRate *
                                     Mathf.Max(.08f, playbackRate));
                var sampleSteps = Mathf.CeilToInt(sampleSeconds /
                    Mathf.Max(.01f, secondsPerBeat / 4f));
                melodyNoteLength = Mathf.Max(melodyNoteLength, sampleSteps);
            }
            else if (melodyInstrument == OiiaCatMelodyInstrument &&
                     oiiaCatWave != null && oiiaCatWave.Length > 1)
            {
                var semitones = safeMelodyDegrees[activePitchLane];
                var targetFrequency = melodyRoots[style] *
                                      Mathf.Pow(2f, semitones / 12f +
                                                 activeOctaveOffset) * 2f;
                var playbackRate = targetFrequency / OiiaCatSampleRoot;
                var sampleSeconds = oiiaCatWave.Length /
                                    (MicrophoneSampleRate *
                                     Mathf.Max(.08f, playbackRate));
                var sampleSteps = Mathf.CeilToInt(sampleSeconds /
                    Mathf.Max(.01f, secondsPerBeat / 4f));
                melodyNoteLength = Mathf.Max(melodyNoteLength, sampleSteps);
            }
            else if ((melodyInstrument == 0 || melodyInstrument == 1) &&
                     ((melodyInstrument == 0 && jazzPianoWave != null) ||
                      (melodyInstrument == 1 && electricPianoWave != null)))
            {
                var pianoSample = melodyInstrument == 0
                    ? jazzPianoWave
                    : electricPianoWave;
                var semitones = safeMelodyDegrees[activePitchLane];
                var targetFrequency = melodyRoots[style] *
                                      Mathf.Pow(2f, semitones / 12f +
                                                 activeOctaveOffset);
                if (targetFrequency < 130f) targetFrequency *= 2f;
                var playbackRate = targetFrequency / IrisKeysSampleRoot;
                var sampleSeconds = pianoSample.Length /
                                    (MicrophoneSampleRate *
                                     Mathf.Max(.08f, playbackRate));
                var sampleSteps = Mathf.CeilToInt(sampleSeconds /
                    Mathf.Max(.01f, secondsPerBeat / 4f));
                melodyNoteLength = Mathf.Max(melodyNoteLength, sampleSteps);
            }
            var melodyAgeSeconds = melodyAgeSteps * secondsPerBeat / 4f;
            var customMelodyActive = false;
            if (renderCustomMelody)
            {
                value += RenderCustomMelodyGridSamples(style, step, stepPhase,
                    secondsPerBeat / 4f, customMelodyNotes,
                    out customMelodyActive);
            }
            else
            {
                value += RenderPrimaryMelodySample(style, activePitchLane,
                    melodyAgeSteps, melodyNoteLength, melodyAgeSeconds,
                    activeOctaveOffset, activeVelocity);
            }

            // Preserve additional notes placed on the same timeline step.
            // The primary voice remains loud; extra lanes become quieter chord
            // tones instead of being discarded.
            if (!renderCustomMelody &&
                melodyTriggerStep >= 0 && melodyTriggerStep < 16)
            {
                for (var pitchLane = 0; pitchLane < 5; pitchLane++)
                {
                    var laneLength = melodyLaneLengths[pitchLane, melodyTriggerStep];
                    if (pitchLane == activePitchLane || laneLength <= 0 ||
                        melodyAgeSteps >= laneLength)
                        continue;
                    var semitones = safeMelodyDegrees[pitchLane];
                    var laneNote = melodyRoots[style] *
                                   Mathf.Pow(2f, semitones / 12f);
                    var laneAgeSeconds = melodyAgeSteps * secondsPerBeat / 4f;
                    var laneEnvelope = Mathf.Clamp01(laneAgeSeconds * 16f) *
                                       Mathf.Clamp01((laneLength - melodyAgeSteps) * 3f);
                    value += Mathf.Sin(2f * Mathf.PI * laneNote * t) *
                             laneEnvelope * .034f;
                }
            }
            // Drum one-shots peak far above the oscillator/sample melody voices.
            // Give the melody control enough real gain to remain useful across
            // its full 0-180% range, then gently duck the drum bus only while a
            // melody note is active. This preserves punch without masking notes.
            var melodyBus = (value - trackStart) * trackVolumes[3] * 3.2f;
            melodyBus /= 1f + Mathf.Abs(melodyBus) * .48f;
            var melodyActive = renderCustomMelody
                ? customMelodyActive
                : melodyAgeSteps < melodyNoteLength;
            var melodyControl = Mathf.Clamp01(trackVolumes[3] / 1.8f);
            var drumDuck = melodyActive
                ? Mathf.Lerp(1f, .84f, melodyControl)
                : 1f;
            value = trackStart * drumDuck + melodyBus;
            trackStart = value;
            if (bassTrackUnlocked)
            {
                var bassAgeSteps = 99f;
                var bassTriggerStep = step;
                for (var back = 0; back < 16; back++)
                {
                    var candidate = (step - back + 16) % 16;
                    if (!sequence[4, candidate]) continue;
                    bassAgeSteps = back + stepPhase;
                    bassTriggerStep = candidate;
                    break;
                }
                if (bassAgeSteps < 3.2f)
                {
                    var bassAgeSeconds = bassAgeSteps * secondsPerBeat / 4f;
                    var bassEnvelope = Mathf.Exp(-bassAgeSteps * .72f);
                    var bassFrequency = bassRoots[Mathf.Clamp(style, 0, bassRoots.Length - 1)] *
                                        bassIntervals[(bassTriggerStep / 3) % bassIntervals.Length];
                    var slide = 1f + Mathf.Exp(-bassAgeSeconds * 18f) * .12f;
                    var bassWave = Mathf.Sin(2f * Mathf.PI * bassFrequency * slide * t);
                    bassWave += Mathf.Sin(2f * Mathf.PI * bassFrequency * 2f * t) * .18f;
                    value += (float)Math.Tanh(bassWave * 1.35f) * bassEnvelope * .34f;
                    if (realKitLoaded && kit808 != null)
                        value += ReadSample(kit808, Mathf.FloorToInt(bassAgeSeconds * rate)) *
                                 bassEnvelope * .20f;
                }
            }
            value = trackStart + (value - trackStart) * trackVolumes[4];
            // Gentle console-style saturation glues the one-shots together without flattening them.
            samples[i] = (float)Math.Tanh(value * (style == 5 ? 1.62f : 1.24f)) *
                         (style == 5 ? .76f : .82f);
        }
        var clip = AudioClip.Create($"Beat {style}", samples.Length, 1, rate, false);
        clip.SetData(samples, 0);
        renderedEmoRapTraits.Add(clip, EmoRapBeatPolicy.FromPattern(sequence,
            melodyInstrument, CalculateMelodyAttributes().emotion, trackVolumes,
            bassTrackUnlocked, activeKick != null && kit808 != null &&
            (style == 0 || style == 2 || style == 3 || style == 5)));
        return clip;
    }

    private List<CustomMelodyGridNote> BuildCustomMelodyGridNotes(
        int style, bool[,] sequence, float secondsPerStep)
    {
        var customSlot = melodyInstrument - CustomMelodyInstrumentStart;
        if (customSlot < 0 || customSlot >= CustomMelodySlotCount ||
            customMelodySamples[customSlot] == null ||
            customMelodySamples[customSlot].Length < 2)
            return null;

        var notes = new List<CustomMelodyGridNote>();
        for (var start = 0; start < 16; start++)
        {
            var foundLane = false;
            for (var pitch = 0; pitch < 5; pitch++)
            {
                var authoredLength = melodyLaneLengths[pitch, start];
                if (authoredLength <= 0) continue;
                foundLane = true;
                notes.Add(new CustomMelodyGridNote
                {
                    startStep = start,
                    pitchLane = pitch,
                    octaveOffset = melodyOctaveOffsets[start],
                    velocity = melodyVelocities[start] > 0f
                        ? melodyVelocities[start] : 1f,
                    playbackLengthSteps = CustomMelodyPlaybackLengthSteps(
                        customSlot, style, pitch, secondsPerStep,
                        melodyOctaveOffsets[start])
                });
            }

            // Legacy/procedural patterns can contain a melody trigger without
            // piano-roll lane data. Preserve it as one sampled note.
            if (foundLane || !sequence[3, start]) continue;
            var fallbackPitch = melodyPitches[start] >= 0
                ? Mathf.Clamp(melodyPitches[start], 0, 4)
                : 2;
            notes.Add(new CustomMelodyGridNote
            {
                startStep = start,
                pitchLane = fallbackPitch,
                octaveOffset = melodyOctaveOffsets[start],
                velocity = melodyVelocities[start] > 0f
                    ? melodyVelocities[start] : 1f,
                playbackLengthSteps = CustomMelodyPlaybackLengthSteps(
                    customSlot, style, fallbackPitch, secondsPerStep,
                    melodyOctaveOffsets[start])
            });
        }
        return notes;
    }

    private float CustomMelodyPlaybackLengthSteps(int customSlot, int style,
        int pitchLane, float secondsPerStep, int octaveOffset = 0)
    {
        var semitones = safeMelodyDegrees[Mathf.Clamp(pitchLane, 0, 4)];
        var targetFrequency = melodyRoots[style] *
                              Mathf.Pow(2f, semitones / 12f + octaveOffset) * 2f;
        var playbackRate = targetFrequency /
                           Mathf.Max(20f, customMelodySampleRoots[customSlot]);
        var sampleSeconds = customMelodySamples[customSlot].Length /
                            (MicrophoneSampleRate *
                             Mathf.Max(.08f, playbackRate));
        return Mathf.Max(1,
            Mathf.CeilToInt(sampleSeconds / Mathf.Max(.01f, secondsPerStep)));
    }

    private float RenderCustomMelodyGridSamples(int style, int step,
        float stepPhase, float secondsPerStep,
        List<CustomMelodyGridNote> notes, out bool active)
    {
        active = false;
        if (notes == null || notes.Count == 0) return 0f;
        var mixed = 0f;
        var activeVoices = 0;
        for (var index = 0; index < notes.Count; index++)
        {
            var note = notes[index];
            var ageSteps = PositiveModulo(step - note.startStep, 16) +
                           stepPhase;
            if (ageSteps >= note.playbackLengthSteps) continue;
            mixed += RenderPrimaryMelodySample(style, note.pitchLane,
                ageSteps, note.playbackLengthSteps,
                ageSteps * secondsPerStep, note.octaveOffset, note.velocity);
            activeVoices++;
        }
        active = activeVoices > 0;
        // Avoid a five-row chord becoming dramatically louder than one note.
        return activeVoices > 1
            ? mixed / Mathf.Sqrt(activeVoices)
            : mixed;
    }

    private static float ReadSample(float[] sample, int index)
    {
        return sample != null && index >= 0 && index < sample.Length ? sample[index] : 0f;
    }

    private static bool HasSampleBank(float[][] samples)
    {
        if (samples == null || samples.Length == 0) return false;
        for (var i = 0; i < samples.Length; i++)
            if (samples[i] != null && samples[i].Length > 1)
                return true;
        return false;
    }

    private static float ReadPitchedInstrumentSample(float[][] samples,
        float[] rootFrequencies, float targetFrequency, float ageSeconds)
    {
        if (!HasSampleBank(samples) || rootFrequencies == null ||
            rootFrequencies.Length != samples.Length) return 0f;
        var nearest = -1;
        var nearestDistance = float.MaxValue;
        for (var i = 0; i < samples.Length; i++)
        {
            if (samples[i] == null || samples[i].Length < 2) continue;
            var distance = Mathf.Abs(Mathf.Log(
                Mathf.Max(1f, targetFrequency) / rootFrequencies[i], 2f));
            if (distance >= nearestDistance) continue;
            nearestDistance = distance;
            nearest = i;
        }
        if (nearest < 0) return 0f;
        var playbackRate = targetFrequency / rootFrequencies[nearest];
        var position = ageSeconds * 44100f * playbackRate;
        var first = Mathf.FloorToInt(position);
        if (first < 0 || first >= samples[nearest].Length - 1) return 0f;
        return Mathf.Lerp(samples[nearest][first], samples[nearest][first + 1],
            position - first);
    }

    private static float ReadWavetable(float[] wavetable, float frequency, float time)
    {
        if (float.IsNaN(frequency) || float.IsInfinity(frequency) ||
            float.IsNaN(time) || float.IsInfinity(time))
            return 0f;
        if (wavetable == null || wavetable.Length == 0)
            return Mathf.Sin(2f * Mathf.PI * frequency * time);

        // Audio samples may be several million frames long. Multiplying their
        // length by a float phase can round up to Length (or wrap negative for
        // a negative time), which used to throw here and abort preview-clip
        // generation. Double precision plus explicit wrapping guarantees both
        // lookup indices remain valid for every caller.
        var phase = (double)time * frequency;
        phase -= Math.Floor(phase);
        var position = phase * wavetable.Length;
        var first = Math.Max(0, Math.Min(wavetable.Length - 1,
            (int)Math.Floor(position)));
        var second = first + 1;
        if (second >= wavetable.Length) second = 0;
        var blend = (float)(position - Math.Floor(position));
        return Mathf.Lerp(wavetable[first], wavetable[second], blend);
    }

}
