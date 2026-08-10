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
    private void DrawBeat()
    {
        var plate = BeatPlateLocalRect();
        if (beatHardwarePlateTexture != null)
        {
            GUI.color = Color.white;
            GUI.DrawTextureWithTexCoords(plate, beatHardwarePlateTexture,
                BeatPlateTextureUvRect(), true);
        }
        else
        {
            DrawBeatChassisPanel(plate, true);
        }

        DrawBeatBossHeader();

        // DrawBeatSectionTitle(165f, 188f, 282f, "DRUMS", null);
        DrawBeatSectionTitle(1112f, 1136f, 282f,
            null, "HIGHER = BRIGHTER");
        if (!tutorialRunActive)
        {
            DrawMelodyVolumeControl();
            var sampleButton = BeatPlateRect(1192f, 252f, 178f, 55f);
            if (DrawCustomSamplerLauncher(sampleButton))
                OpenCustomMelodyRecorder();
        }

        tutorialMelodyTabRect = TutorialContentRect(BeatPlateRect(1090f, 244f, 505f, 92f));
        DrawBeatDrumRack(BeatPlateRect(120f, 335f, 955f, 375f));
        DrawMelodyRoll(BeatPlateRect(1090f, 335f, 505f, 375f));

        DrawBeatPadButton();

        var playRect = BeatPlateRect(372f, 790f, 143f, 128f);
        if (tutorialRunActive)
            tutorialBeatPlayRect = TutorialContentRect(playRect);
        if (DrawPlateTransportControl(playRect, beatSource.isPlaying, beatIce))
        {
            beatSource.UnPause();
            status = "PLAY · 听一遍鼓点和旋律是否贴合";
        }
        if (tutorialRunActive)
        {
            GUI.Label(BeatPlateRect(670f, 805f, 540f, 90f),
                tutorialMelodyAdded
                    ? "PLAY THE LOOP, THEN SAVE YOUR FIRST BEAT."
                    : "FOLLOW THE HIGHLIGHT. THE REST UNLOCKS AFTER TUTORIAL.",
                smallStyle);
            return;
        }
        var pauseRect = BeatPlateRect(525f, 790f, 126f, 128f);
        if (DrawPlateTransportControl(pauseRect, !beatSource.isPlaying, beatLavender))
        {
            beatSource.Pause();
            status = "PAUSE · 当前 Pattern 已保留";
        }

        DrawBeatSelectorReadouts();
        var moodNames = new[] { "原始", "留白", "压迫", "梦幻", "商业" };
        var moodTooltip = SettingsText(
            $"MOOD // 编曲氛围\n当前：{moodNames[creativeMoodIndex]}\n" +
            "点击会自动重排节奏：留白更疏，压迫更密，梦幻突出旋律，商业更规整。",
            $"MOOD // Arrangement feel\nCurrent: {MoodEnglishName(creativeMoodIndex)}\n" +
            "Click to reshape the pattern: SPACE is sparse, PRESSURE is dense, DREAM favors melody, and RADIO is cleaner.");
        if (DrawPlateKnobControl(BeatPlateRect(672f, 785f, 178f, 133f),
                beatIce, moodTooltip))
        {
            creativeMoodIndex = (creativeMoodIndex + 1) % moodNames.Length;
            ApplyCreativeMood(creativeMoodIndex);
            status = $"MOOD · {MoodEnglishName(creativeMoodIndex)}";
        }
        var kitTooltip = SettingsText(
            $"KIT // 鼓组与节奏风格\n当前：{beatNames[beatIndex]}\n" +
            "点击切换整套鼓声和示范节奏。Kick 是底鼓，Snare 是军鼓，Hi-Hat 是踩镲。",
            $"KIT // Drums and rhythm style\nCurrent: {beatNames[beatIndex]}\n" +
            "Click to switch the full drum sound and demo pattern: Kick is the low thump, Snare is the crack, and Hi-Hat keeps time.");
        if (DrawPlateKnobControl(BeatPlateRect(852f, 785f, 178f, 133f),
                beatIce, kitTooltip))
        {
            SelectNextUnlockedSound();
            status = $"KIT · {beatNames[beatIndex]} · FROM BAR 1";
        }
        var melodyTooltip = SettingsText(
            $"MELODY // 旋律音色\n当前：{melodyInstrumentNames[melodyInstrument]}\n" +
            "点击只更换演奏旋律的乐器，不会改变你已经放好的音符。",
            $"MELODY // Instrument sound\nCurrent: {MelodyInstrumentPanelName()}\n" +
            "Click to change the instrument playing your melody. Your placed notes stay where they are.");
        if (DrawPlateKnobControl(BeatPlateRect(1032f, 785f, 178f, 133f),
                beatIce, melodyTooltip))
        {
            CycleMelodyInstrument();
            status = $"MELODY · {MelodyInstrumentPanelName()} · SOLO PREVIEW";
        }
    }

    private void DrawBeatSelectorReadouts()
    {
        DrawBeatSelectorReadout(694f, MoodEnglishName(creativeMoodIndex));
        DrawBeatSelectorReadout(874f, KitPanelName());
        DrawBeatSelectorReadout(1054f, MelodyInstrumentPanelName());
    }

    private void DrawBeatSelectorReadout(float sourceX, string value)
    {
        var readout = BeatPlateRect(sourceX, 899f, 134f, 18f);
        value = $"● {value}";

        // Small illuminated stencils keep each selector state visible
        // without adding another box on top of the painted hardware panel.
        GUI.color = new Color(0f, 0f, 0f, .86f);
        GUI.Label(new Rect(readout.x + 1f, readout.y + 1f,
            readout.width, readout.height), value, beatHardwareSmallLabelStyle);
        GUI.color = new Color(beatIce.r, beatIce.g, beatIce.b, .96f);
        GUI.Label(readout, value, beatHardwareSmallLabelStyle);
        GUI.color = Color.white;
    }

    private string KitPanelName()
    {
        switch (beatIndex)
        {
            case 1: return "BOOM BAP";
            case 2: return "PLUGGNB";
            case 3: return "UK DRILL";
            case 4: return "G-FUNK";
            case 5: return "CHROME";
            case 6: return "Y2K";
            default: return "TRAP";
        }
    }

    private void DrawMelodyVolumeControl()
    {
        DrawBakedVolumeInputControl(
            BeatPlateRect(1386f, 252f, 190f, 55f),
            BeatPlateRect(1400f, 270f, 72f, 29f),
            BeatPlateRect(1483f, 264f, 40f, 36f),
            BeatPlateRect(1528f, 264f, 40f, 36f),
            3);
    }

    private bool DrawCustomSamplerLauncher(Rect rect)
    {
        var interactive = GUI.enabled;
        var hovered = interactive && rect.Contains(Event.current.mousePosition);
        var pressed = hovered && Event.current.type == EventType.MouseDown &&
                      Event.current.button == 0;
        var drawn = new Rect(rect.x, rect.y + (pressed ? 1.5f : 0f),
            rect.width, rect.height);
        if (customMelodySamplerPlateTexture != null)
        {
            // Reuse the physical RECORD key from the sampler artwork so the
            // launcher and the modal are visibly the same piece of hardware.
            var sourceUv = new Rect(
                160f / 1440f,
                1f - (881f + 142f) / 1080f,
                438f / 1440f,
                142f / 1080f);
            GUI.color = Color.white;
            GUI.DrawTextureWithTexCoords(drawn,
                customMelodySamplerPlateTexture, sourceUv, true);
        }
        else
        {
            return DrawBeatHardwareButton(drawn, "REC SAMPLE", false);
        }
        if (hovered && studioLampGlowTexture != null)
        {
            GUI.color = new Color(beatRose.r, beatRose.g, beatRose.b, .18f);
            GUI.DrawTexture(new Rect(drawn.x - 5f, drawn.y - 4f,
                drawn.width + 10f, drawn.height + 8f), studioLampGlowTexture);
        }
        if (hovered)
        {
            GUI.color = new Color(beatRose.r, beatRose.g, beatRose.b, .12f);
            GUI.DrawTexture(new Rect(drawn.x + 4f, drawn.y + 4f,
                drawn.width - 8f, drawn.height - 8f), whiteTexture);
            UseHandCursor(rect);
        }
        GUI.color = Color.white;
        return GUI.Button(rect, new GUIContent("",
            SettingsText(
                "录制一个声音，自动生成 5 个旋律音高。",
                "Record one sound and map it across 5 melody pitches.")),
            GUIStyle.none);
    }

    private void OpenCustomMelodyRecorder()
    {
        customMelodyRecorderOpen = true;
        customMelodyRecorderError = false;
        customMelodyRecorderStatus = SettingsText(
            "录下哼唱、敲击或任何短声音，系统会自动生成 5 个音高。",
            "RECORD A HUM, HIT, OR ANY SHORT SOUND. IT WILL BE MAPPED ACROSS 5 PITCHES.");
        customMelodySlot = 0;
        if (beatSource != null) beatSource.Pause();
        if (padSource != null) padSource.Stop();
    }

    private void CloseCustomMelodyRecorder()
    {
        StopCustomMelodyCapture(true);
        customMelodyRecorderOpen = false;
        if (stage == Stage.Beat)
            RestartBeatFromDownbeat();
        status = SettingsText(
            "采样器已关闭 · 自录音色已经保留",
            "SAMPLER CLOSED · YOUR RECORDED SOUNDS ARE SAVED");
    }

    private void DrawCustomMelodyRecorder()
    {
        GUI.enabled = true;
        GUI.color = new Color(0f, 0f, 0f, .88f);
        GUI.DrawTexture(new Rect(0f, 0f, 1180f, 664f), whiteTexture);
        GUI.color = Color.white;
        var plate = new Rect(150f, 2f, 880f, 660f);
        if (customMelodySamplerPlateTexture != null)
            GUI.DrawTexture(plate, customMelodySamplerPlateTexture,
                ScaleMode.StretchToFill, true);
        else
        {
            DrawBeatChassisPanel(plate, true);
            GUI.Label(new Rect(plate.x + 34f, plate.y + 24f,
                    plate.width - 68f, 40f),
                "MELODY // CUSTOM SAMPLER", beatHeaderStyle);
        }

        var selectedHasSample = customMelodySamples[0] != null &&
                                customMelodySamples[0].Length > 1;
        var elapsed = customMelodyRecording
            ? Mathf.Clamp(Time.unscaledTime - customMelodyRecordingStartedAt,
                0f, CustomMelodySampleMaxSeconds)
            : 0f;
        var inputLevel = 0f;
        if (customMelodyRecording && customMelodyCaptureClip != null)
        {
            var position = CurrentCustomMelodyCapturePosition();
            if (position > 0)
                inputLevel = Mathf.Clamp01(
                    MeasureRecentInputLevel(customMelodyCaptureClip, position) * 18f);
        }

        DrawCustomSamplerWaveform(
            CustomSamplerRect(plate, 158f, 174f, 575f, 160f),
            inputLevel, selectedHasSample);
        var counter = CustomSamplerRect(plate, 274f, 342f, 324f, 42f);
        GUI.color = new Color(.004f, .020f, .026f, .96f);
        GUI.DrawTexture(counter, whiteTexture);
        DrawPinnedLabel(counter,
            $"{elapsed:00.0} / {CustomMelodySampleMaxSeconds:00.0} SEC",
            beatHardwareLabelStyle, beatIce);

        DrawCustomSamplerInputMeter(
            CustomSamplerRect(plate, 963f, 303f, 270f, 78f), inputLevel);
        var stateRect = CustomSamplerRect(plate, 157f, 558f, 174f, 58f);
        GUI.color = new Color(.012f, .018f, .024f, .96f);
        GUI.DrawTexture(stateRect, whiteTexture);
        DrawPinnedLabel(stateRect,
            customMelodyRecording ? "SAMPLING" : customMelodyRecorderError ? "ERROR" :
                selectedHasSample ? "READY" : "EMPTY",
            beatHardwareSmallLabelStyle,
            customMelodyRecording || customMelodyRecorderError ? beatRose :
                selectedHasSample ? acid : beatLavender);
        GUI.Label(stateRect, new GUIContent("", customMelodyRecorderStatus),
            GUIStyle.none);

        if (selectedHasSample || customMelodyRecording)
        {
            var pitchXs = new[] { 408f, 579f, 748f, 915f, 1081f };
            for (var pitch = 0; pitch < pitchXs.Length; pitch++)
            {
                var pitchScreen = CustomSamplerRect(plate,
                    pitchXs[pitch], 690f, 91f, 130f);
                var pulse = customMelodyRecording
                    ? .06f + inputLevel * .14f
                    : .055f + .025f * Mathf.Sin(Time.unscaledTime * 2.2f + pitch);
                GUI.color = new Color(beatIce.r, beatIce.g, beatIce.b, pulse);
                GUI.DrawTexture(pitchScreen, whiteTexture);
            }
        }

        var recordRect = CustomSamplerRect(plate, 160f, 881f, 438f, 142f);
        var previewRect = CustomSamplerRect(plate, 640f, 881f, 342f, 142f);
        var closeRect = CustomSamplerRect(plate, 1010f, 881f, 310f, 142f);
        if (DrawCustomSamplerHotspot(recordRect, customMelodyRecording,
                beatRose, customMelodyRecording ? "STOP & SAVE" : "RECORD"))
        {
            if (customMelodyRecording) FinishCustomMelodyRecording();
            else StartCustomMelodyRecording();
        }
        GUI.enabled = !customMelodyRecording && selectedHasSample;
        if (DrawCustomSamplerHotspot(previewRect, false, beatIce, "PREVIEW"))
        {
            melodyInstrument = CustomMelodyInstrumentStart;
            padPreviewStyle = -1;
            PreviewSelectedMelodyInstrument();
        }
        GUI.enabled = true;
        if (DrawCustomSamplerHotspot(closeRect, false, beatLavender, "CLOSE"))
            CloseCustomMelodyRecorder();
        GUI.color = Color.white;
    }

    private static Rect CustomSamplerRect(Rect plate, float sourceX,
        float sourceY, float sourceWidth, float sourceHeight)
    {
        const float sourceCanvasWidth = 1440f;
        const float sourceCanvasHeight = 1080f;
        return new Rect(
            plate.x + sourceX / sourceCanvasWidth * plate.width,
            plate.y + sourceY / sourceCanvasHeight * plate.height,
            sourceWidth / sourceCanvasWidth * plate.width,
            sourceHeight / sourceCanvasHeight * plate.height);
    }

    private void DrawCustomSamplerWaveform(Rect rect, float inputLevel,
        bool hasSample)
    {
        GUI.color = new Color(.002f, .018f, .023f, .96f);
        GUI.DrawTexture(rect, whiteTexture);
        const int bars = 88;
        for (var bar = 0; bar < bars; bar++)
        {
            var normalized = bar / (float)(bars - 1);
            float amplitude;
            if (customMelodyRecording)
            {
                var carrier = .25f + .75f * Mathf.Abs(Mathf.Sin(
                    normalized * 29f + Time.unscaledTime * 5.4f));
                amplitude = inputLevel * carrier;
            }
            else if (hasSample)
            {
                var sample = customMelodySamples[0];
                var index = Mathf.Clamp(Mathf.RoundToInt(normalized *
                    (sample.Length - 1)), 0, sample.Length - 1);
                var radius = Mathf.Max(1, sample.Length / bars / 2);
                amplitude = 0f;
                for (var offset = -radius; offset <= radius; offset +=
                         Mathf.Max(1, radius / 5))
                    amplitude = Mathf.Max(amplitude,
                        Mathf.Abs(sample[Mathf.Clamp(index + offset,
                            0, sample.Length - 1)]));
                amplitude = Mathf.Clamp01(amplitude);
            }
            else
            {
                amplitude = .03f + Hash01(bar * 37 + 5) * .025f;
            }
            var height = Mathf.Max(1f, amplitude * rect.height * .88f);
            GUI.color = new Color(beatIce.r, beatIce.g, beatIce.b,
                hasSample || customMelodyRecording ? .92f : .20f);
            GUI.DrawTexture(new Rect(rect.x + bar * rect.width / bars,
                rect.center.y - height * .5f,
                Mathf.Max(1f, rect.width / bars * .56f), height), whiteTexture);
        }
        GUI.color = new Color(beatIce.r, beatIce.g, beatIce.b, .22f);
        GUI.DrawTexture(new Rect(rect.x, rect.center.y, rect.width, 1f), whiteTexture);
        GUI.color = Color.white;
    }

    private void DrawCustomSamplerInputMeter(Rect rect, float level)
    {
        GUI.color = new Color(.006f, .012f, .018f, .92f);
        GUI.DrawTexture(rect, whiteTexture);
        const int segments = 18;
        for (var row = 0; row < 2; row++)
        for (var segment = 0; segment < segments; segment++)
        {
            var active = segment / (float)segments <= level;
            GUI.color = !active ? new Color(.055f, .075f, .065f) :
                segment > 15 ? beatRose : segment > 12 ? new Color(.92f, .72f, .18f) : acid;
            GUI.DrawTexture(new Rect(
                rect.x + rect.width * .08f + segment * rect.width * .049f,
                rect.y + rect.height * (.26f + row * .42f),
                rect.width * .035f, rect.height * .18f), whiteTexture);
        }
        GUI.color = Color.white;
    }

    private bool DrawCustomSamplerHotspot(Rect rect, bool active,
        Color accent, string tooltip)
    {
        var interactive = GUI.enabled;
        var hovered = interactive && rect.Contains(Event.current.mousePosition);
        if ((active || hovered) && studioLampGlowTexture != null)
        {
            GUI.color = new Color(accent.r, accent.g, accent.b,
                active ? .20f + .08f * Mathf.Sin(Time.unscaledTime * 7f) : .14f);
            GUI.DrawTexture(new Rect(rect.x - 8f, rect.y - 7f,
                rect.width + 16f, rect.height + 14f), studioLampGlowTexture);
        }
        if (active || hovered)
        {
            GUI.color = new Color(accent.r, accent.g, accent.b,
                hovered ? .20f : .12f);
            GUI.DrawTexture(new Rect(rect.x + 6f, rect.y + 6f,
                rect.width - 12f, rect.height - 12f), whiteTexture);
        }
        GUI.color = Color.white;
        if (hovered) UseHandCursor(rect);
        return GUI.Button(rect, new GUIContent("", tooltip), GUIStyle.none);
    }

    private void StartCustomMelodyRecording()
    {
        if (customMelodyRecording) return;
        string[] devices;
        try
        {
            devices = Microphone.devices;
        }
        catch (Exception exception)
        {
            customMelodyRecorderError = true;
            customMelodyRecorderStatus = SettingsText(
                $"麦克风无法启动：{exception.Message}",
                $"MICROPHONE ERROR: {exception.Message}");
            return;
        }
        if (devices == null || devices.Length == 0)
        {
            customMelodyRecorderError = true;
            customMelodyRecorderStatus = SettingsText(
                "没有检测到麦克风。", "NO MICROPHONE DETECTED.");
            return;
        }

        StopCustomMelodyCapture(true);
        customMelodyDeviceName = devices[0];
        try
        {
            customMelodyCaptureClip = Microphone.Start(customMelodyDeviceName,
                false, Mathf.CeilToInt(CustomMelodySampleMaxSeconds) + 1,
                MicrophoneSampleRate);
        }
        catch (Exception exception)
        {
            customMelodyRecorderError = true;
            customMelodyCaptureClip = null;
            customMelodyDeviceName = "";
            customMelodyRecorderStatus = SettingsText(
                $"无法打开麦克风：{exception.Message}",
                $"COULD NOT OPEN MIC: {exception.Message}");
            return;
        }
        customMelodyRecording = customMelodyCaptureClip != null;
        if (!customMelodyRecording)
        {
            customMelodyRecorderError = true;
            customMelodyDeviceName = "";
            customMelodyRecorderStatus = SettingsText(
                "麦克风没有返回录音缓冲区。",
                "THE MICROPHONE DID NOT RETURN A RECORDING BUFFER.");
            return;
        }
        customMelodyRecorderError = false;
        customMelodyRecordingStartedAt = Time.unscaledTime;
        customMelodyRecorderStatus = SettingsText(
            "正在录入 MY SAMPLE · 发出一个短声音",
            "RECORDING MY SAMPLE · MAKE ONE SHORT SOUND");
    }

    private int CurrentCustomMelodyCapturePosition()
    {
        if (string.IsNullOrEmpty(customMelodyDeviceName) ||
            customMelodyCaptureClip == null) return 0;
        try
        {
            return Mathf.Max(0, Microphone.GetPosition(customMelodyDeviceName));
        }
        catch
        {
            return 0;
        }
    }

    private void FinishCustomMelodyRecording()
    {
        if (!customMelodyRecording || customMelodyCaptureClip == null) return;
        var clip = customMelodyCaptureClip;
        var frames = Mathf.Clamp(CurrentCustomMelodyCapturePosition(), 0, clip.samples);
        var channels = Mathf.Max(1, clip.channels);
        var interleaved = frames > 0 ? new float[frames * channels] : null;
        var read = interleaved != null && clip.GetData(interleaved, 0);
        StopCustomMelodyCapture(false);
        if (!read || frames < Mathf.RoundToInt(MicrophoneSampleRate * .08f))
        {
            customMelodyRecorderError = true;
            customMelodyRecorderStatus = SettingsText(
                "没有录到足够的声音，请重试。",
                "NOT ENOUGH AUDIO WAS CAPTURED. TRY AGAIN.");
            Destroy(clip);
            return;
        }

        var mono = new float[frames];
        for (var frame = 0; frame < frames; frame++)
        {
            var sum = 0f;
            for (var channel = 0; channel < channels; channel++)
                sum += interleaved[frame * channels + channel];
            mono[frame] = sum / channels;
        }
        var processed = PrepareCustomMelodySample(mono);
        Destroy(clip);
        if (processed == null || processed.Length < 2)
        {
            customMelodyRecorderError = true;
            customMelodyRecorderStatus = SettingsText(
                "声音太小了 · 靠近麦克风再录一次。",
                "TOO QUIET · MOVE CLOSER TO THE MICROPHONE.");
            return;
        }

        customMelodySamples[customMelodySlot] = processed;
        customMelodyRecorderError = false;
        customMelodySampleRoots[customMelodySlot] =
            EstimateCustomSampleRoot(processed);
        var instrument = CustomMelodyInstrumentStart + customMelodySlot;
        melodyInstrumentUnlocked[instrument] = true;
        melodyInstrument = instrument;
        SaveCustomMelodySample(customMelodySlot);
        padPreviewStyle = -1;
        RebuildBeat();
        if (beatSource != null) beatSource.Pause();
        PreviewSelectedMelodyInstrument();
        customMelodyRecorderStatus = SettingsText(
            "MY SAMPLE 已保存 · 已自动映射成 5 个旋律音高",
            "MY SAMPLE SAVED · AUTOMATICALLY MAPPED ACROSS 5 MELODY PITCHES");
        status = "MELODY · MY SAMPLE";
    }

    private void StopCustomMelodyCapture(bool destroyClip)
    {
        if (!string.IsNullOrEmpty(customMelodyDeviceName))
        {
            try
            {
                if (Microphone.IsRecording(customMelodyDeviceName))
                    Microphone.End(customMelodyDeviceName);
            }
            catch
            {
                // The device may disappear while the sampler is open.
            }
        }
        customMelodyRecording = false;
        customMelodyDeviceName = "";
        if (destroyClip && customMelodyCaptureClip != null)
            Destroy(customMelodyCaptureClip);
        customMelodyCaptureClip = null;
    }

    private static float[] PrepareCustomMelodySample(float[] source)
    {
        if (source == null || source.Length < 2) return null;
        var mean = 0f;
        var peak = 0f;
        for (var i = 0; i < source.Length; i++) mean += source[i];
        mean /= source.Length;
        for (var i = 0; i < source.Length; i++)
            peak = Mathf.Max(peak, Mathf.Abs(source[i] - mean));
        if (peak < .008f) return null;

        // Only remove true room silence. A recorded hum or spoken texture often
        // has a quiet tail that is part of the timbre and must not be discarded.
        var threshold = Mathf.Max(.004f, peak * .025f);
        var first = 0;
        while (first < source.Length &&
               Mathf.Abs(source[first] - mean) < threshold) first++;
        var last = source.Length - 1;
        while (last > first && Mathf.Abs(source[last] - mean) < threshold) last--;
        var padding = Mathf.RoundToInt(MicrophoneSampleRate * .030f);
        first = Mathf.Max(0, first - padding);
        last = Mathf.Min(source.Length - 1, last + padding);
        if (last - first < Mathf.RoundToInt(MicrophoneSampleRate * .06f)) return null;

        var result = new float[last - first + 1];
        var gain = .88f / peak;
        for (var i = 0; i < result.Length; i++)
            result[i] = Mathf.Clamp((source[first + i] - mean) * gain, -.96f, .96f);
        var fade = Mathf.Min(Mathf.RoundToInt(MicrophoneSampleRate * .008f),
            result.Length / 3);
        for (var i = 0; i < fade; i++)
        {
            var amount = i / (float)Mathf.Max(1, fade);
            result[i] *= amount;
            result[result.Length - 1 - i] *= amount;
        }
        return result;
    }

    private static float EstimateCustomSampleRoot(float[] sample)
    {
        if (sample == null || sample.Length < 1024) return 220f;
        var window = Mathf.Min(4096, sample.Length);
        var start = Mathf.Max(0, (sample.Length - window) / 3);
        var minimumLag = Mathf.RoundToInt(MicrophoneSampleRate / 700f);
        var maximumLag = Mathf.Min(window / 2,
            Mathf.RoundToInt(MicrophoneSampleRate / 70f));
        var bestLag = 0;
        var bestCorrelation = 0f;
        for (var lag = minimumLag; lag <= maximumLag; lag++)
        {
            var correlation = 0f;
            for (var i = 0; i < window - lag; i++)
                correlation += sample[start + i] * sample[start + i + lag];
            if (correlation <= bestCorrelation) continue;
            bestCorrelation = correlation;
            bestLag = lag;
        }
        if (bestLag <= 0) return 220f;
        return Mathf.Clamp(MicrophoneSampleRate / (float)bestLag, 70f, 700f);
    }

    private static string CustomMelodySamplePath(int slot)
    {
        return Path.Combine(Application.persistentDataPath,
            $"custom_melody_{slot + 1}.sample");
    }

    private void SaveCustomMelodySample(int slot)
    {
        if (slot < 0 || slot >= CustomMelodySlotCount ||
            customMelodySamples[slot] == null) return;
        try
        {
            using (var writer = new BinaryWriter(File.Open(
                       CustomMelodySamplePath(slot), FileMode.Create)))
            {
                writer.Write(0x524F4453); // RODS / RapOrDie sample
                writer.Write(1);
                writer.Write(customMelodySampleRoots[slot]);
                writer.Write(customMelodySamples[slot].Length);
                foreach (var value in customMelodySamples[slot])
                    writer.Write(value);
            }
        }
        catch (Exception exception)
        {
            Debug.LogWarning($"Could not save custom melody slot {slot + 1}: {exception.Message}");
        }
    }

    private void LoadCustomMelodySamples()
    {
        for (var slot = 0; slot < CustomMelodySlotCount; slot++)
        {
            var path = CustomMelodySamplePath(slot);
            if (!File.Exists(path)) continue;
            try
            {
                using (var reader = new BinaryReader(File.OpenRead(path)))
                {
                    if (reader.ReadInt32() != 0x524F4453 || reader.ReadInt32() != 1)
                        continue;
                    var root = reader.ReadSingle();
                    var length = reader.ReadInt32();
                    if (length < 2 || length > MicrophoneSampleRate * 4) continue;
                    var sample = new float[length];
                    for (var i = 0; i < length; i++) sample[i] = reader.ReadSingle();
                    customMelodySamples[slot] = sample;
                    customMelodySampleRoots[slot] = Mathf.Clamp(root, 70f, 700f);
                    melodyInstrumentUnlocked[CustomMelodyInstrumentStart + slot] = true;
                }
            }
            catch (Exception exception)
            {
                Debug.LogWarning($"Could not load custom melody slot {slot + 1}: {exception.Message}");
            }
        }
    }

    private void DrawBakedVolumeInputControl(Rect moduleRect, Rect fieldRect,
        Rect minusRect, Rect plusRect, int track)
    {
        var controlName = $"TrackVolumeInput{track}";
        var focused = GUI.GetNameOfFocusedControl() == controlName;
        if (!focused)
            trackVolumeInput[track] =
                Mathf.RoundToInt(trackVolumes[track] * 100f).ToString();

        var hovered = GUI.enabled &&
            moduleRect.Contains(Event.current.mousePosition);
        if (DrawBakedVolumeStepButton(minusRect, "降低音量 10%"))
            SetTrackVolumePercent(track,
                Mathf.RoundToInt(trackVolumes[track] * 100f) - 10);
        if (DrawBakedVolumeStepButton(plusRect, "提高音量 10%"))
            SetTrackVolumePercent(track,
                Mathf.RoundToInt(trackVolumes[track] * 100f) + 10);

        if (focused || fieldRect.Contains(Event.current.mousePosition))
        {
            GUI.color = new Color(beatIce.r, beatIce.g, beatIce.b,
                focused ? .18f : .08f);
            GUI.DrawTexture(new Rect(fieldRect.x + 2f, fieldRect.y + 2f,
                fieldRect.width - 4f, fieldRect.height - 4f), whiteTexture);
        }

        // Keep the real text field invisible and paint its value separately.
        // The shared phone style inherits eight-pixel padding from bodyStyle;
        // Unity's TextField applies that padding differently from GUI.Label,
        // which pulled the digits above the baked display window.
        var inputStyle = new GUIStyle(GUIStyle.none)
        {
            font = phoneNavStyle.font,
            alignment = TextAnchor.MiddleCenter,
            clipping = TextClipping.Clip,
            wordWrap = false,
            fontSize = 11,
            padding = new RectOffset(0, 0, 0, 0),
            margin = new RectOffset(0, 0, 0, 0),
            contentOffset = Vector2.zero
        };
        inputStyle.normal.textColor = Color.clear;
        inputStyle.hover.textColor = Color.clear;
        inputStyle.focused.textColor = Color.clear;
        inputStyle.active.textColor = Color.clear;
        inputStyle.onNormal.textColor = Color.clear;
        inputStyle.onHover.textColor = Color.clear;
        inputStyle.onFocused.textColor = Color.clear;
        inputStyle.onActive.textColor = Color.clear;

        GUI.color = Color.white;
        GUI.SetNextControlName(controlName);
        var edited = GUI.TextField(fieldRect, trackVolumeInput[track], 3,
            inputStyle);
        var digits = "";
        for (var i = 0; i < edited.Length; i++)
            if (char.IsDigit(edited[i])) digits += edited[i];
        trackVolumeInput[track] = digits;
        if (int.TryParse(digits, out var percent))
            SetTrackVolumePercent(track, percent, false);

        focused = GUI.GetNameOfFocusedControl() == controlName;
        var displayStyle = new GUIStyle(GUI.skin.label)
        {
            font = phoneNavStyle.font,
            fontSize = 11,
            fontStyle = FontStyle.Normal,
            alignment = TextAnchor.MiddleCenter,
            clipping = TextClipping.Clip,
            wordWrap = false,
            padding = new RectOffset(0, 0, 0, 0),
            margin = new RectOffset(0, 0, 0, 0),
            contentOffset = Vector2.zero
        };
        DrawPinnedLabel(fieldRect, trackVolumeInput[track], displayStyle,
            focused ? beatIce : Color.white);

        if (focused && Event.current.type == EventType.KeyDown &&
            (Event.current.keyCode == KeyCode.Return ||
             Event.current.keyCode == KeyCode.KeypadEnter))
        {
            CommitTrackVolumeInput(track);
            GUI.FocusControl(null);
            GUIUtility.keyboardControl = 0;
            Event.current.Use();
        }
        else if (!focused && string.IsNullOrEmpty(trackVolumeInput[track]))
        {
            CommitTrackVolumeInput(track);
        }

        GUI.Label(moduleRect, new GUIContent("",
            $"{trackNames[track]} 音量：{Mathf.RoundToInt(trackVolumes[track] * 100f)}%\n点击 ± 每次调整 10%，也可以直接输入 0–180。"),
            GUIStyle.none);
        if (hovered) UseHandCursor(moduleRect);
        GUI.color = Color.white;
    }

    private bool DrawBakedVolumeStepButton(Rect rect, string tooltip)
    {
        var hovered = GUI.enabled && rect.Contains(Event.current.mousePosition);
        var clicked = GUI.Button(rect, new GUIContent("", tooltip),
            GUIStyle.none);
        if (hovered)
        {
            GUI.color = new Color(beatIce.r, beatIce.g, beatIce.b, .12f);
            GUI.DrawTexture(new Rect(rect.x + 2f, rect.y + 2f,
                rect.width - 4f, rect.height - 4f), whiteTexture);
            UseHandCursor(rect);
        }
        GUI.color = Color.white;
        return clicked;
    }

    private void SetTrackVolumePercent(int track, int percent,
        bool updateInput = true)
    {
        percent = Mathf.Clamp(percent, 0, 180);
        var next = percent / 100f;
        if (!Mathf.Approximately(trackVolumes[track], next))
        {
            trackVolumes[track] = next;
            trackMixDirty = true;
            status = $"{trackNames[track]} 音量 · {percent}%";
        }
        if (updateInput) trackVolumeInput[track] = percent.ToString();
    }

    private void CommitTrackVolumeInput(int track)
    {
        if (!int.TryParse(trackVolumeInput[track], out var percent))
            percent = Mathf.RoundToInt(trackVolumes[track] * 100f);
        SetTrackVolumePercent(track, percent);
    }

    private void DrawBeatSectionTitle(float lampX, float labelX, float railY,
        string title, string subtitle)
    {
        var lamp = BeatPlateRect(lampX, railY - 8f, 13f, 13f);
        GUI.color = new Color(.19f, .12f, .25f);
        GUI.DrawTexture(lamp, whiteTexture);
        GUI.color = beatLavender;
        GUI.DrawTexture(new Rect(lamp.x + 2f, lamp.y + 2f,
            lamp.width - 4f, lamp.height - 4f), whiteTexture);

        if (!string.IsNullOrEmpty(title))
        {
            GUI.color = beatLavender;
            GUI.Label(BeatPlateRect(labelX, railY - 22f,
                string.IsNullOrEmpty(subtitle) ? 140f : 180f, 30f),
                title, beatSectionTitleStyle);
        }
        if (!string.IsNullOrEmpty(subtitle))
        {
            GUI.color = new Color(.66f, .57f, .75f);
            GUI.Label(BeatPlateRect(labelX, railY + 7f, 250f, 24f),
                subtitle, releaseSmallStyle);
        }
        GUI.color = Color.white;
    }

    private string MelodyInstrumentPanelName()
    {
        switch (melodyInstrument)
        {
            case 1: return "UPRIGHT";
            case 2: return "HULUSI";
            case 3: return "E-GUITAR";
            case 4: return "NEON DUST";
            case 5: return "MY SAMPLE";
            default: return "SYNTH 07";
        }
    }

    private static Rect BeatPlateLocalRect()
    {
        // Leave a dedicated strip above the untouched machine artwork.
        return new Rect(0f, 44f, 1180f, 664f);
    }

    // Unlike the lyric and vocal plates, the generated beat plate contains
    // extra room/background above and to the left of the metal chassis.
    // Crop to the physical device bounds so all three screens have the same
    // apparent size, then use the same crop for every dynamic/control rect.
    private const float BeatPlateSourceWidth = 1672f;
    private const float BeatPlateSourceHeight = 940f;
    private const float BeatPlateCropX = 64f;
    private const float BeatPlateCropY = 51f;
    private const float BeatPlateCropWidth = 1577f;
    private const float BeatPlateCropHeight = 887f;

    private static Rect BeatPlateTextureUvRect()
    {
        return new Rect(
            BeatPlateCropX / BeatPlateSourceWidth,
            1f - (BeatPlateCropY + BeatPlateCropHeight) /
            BeatPlateSourceHeight,
            BeatPlateCropWidth / BeatPlateSourceWidth,
            BeatPlateCropHeight / BeatPlateSourceHeight);
    }

    private static Rect BeatPlateRect(float sourceX, float sourceY, float sourceWidth, float sourceHeight)
    {
        var plate = BeatPlateLocalRect();
        return new Rect(
            plate.x + (sourceX - BeatPlateCropX) /
            BeatPlateCropWidth * plate.width,
            plate.y + (sourceY - BeatPlateCropY) /
            BeatPlateCropHeight * plate.height,
            sourceWidth / BeatPlateCropWidth * plate.width,
            sourceHeight / BeatPlateCropHeight * plate.height);
    }

    private static Rect BeatPlateScreenRect(float sourceX, float sourceY, float sourceWidth, float sourceHeight)
    {
        return BeatPlateRect(sourceX, sourceY, sourceWidth, sourceHeight);
    }

    private static string MoodEnglishName(int mood)
    {
        switch (mood)
        {
            case 1: return "SPACE";
            case 2: return "PRESSURE";
            case 3: return "DREAM";
            case 4: return "RADIO";
            default: return "RAW";
        }
    }

    private void DrawBeatChassisPanel(Rect rect, bool screws)
    {
        GUI.color = new Color(.008f, .006f, .018f, .82f);
        GUI.DrawTexture(new Rect(rect.x + 5f, rect.y + 7f, rect.width, rect.height), whiteTexture);
        GUI.color = new Color(.19f, .13f, .27f);
        GUI.DrawTexture(rect, whiteTexture);
        GUI.color = beatMetal;
        GUI.DrawTexture(new Rect(rect.x + 3f, rect.y + 3f, rect.width - 6f, rect.height - 6f), whiteTexture);
        GUI.color = new Color(.58f, .39f, .68f, .42f);
        GUI.DrawTexture(new Rect(rect.x + 5f, rect.y + 5f, rect.width - 10f, 2f), whiteTexture);
        GUI.color = new Color(.05f, .025f, .075f, .55f);
        GUI.DrawTexture(new Rect(rect.x + 5f, rect.yMax - 7f, rect.width - 10f, 2f), whiteTexture);
        if (screws)
        {
            DrawBeatScrew(new Vector2(rect.x + 11f, rect.y + 11f));
            DrawBeatScrew(new Vector2(rect.xMax - 11f, rect.y + 11f));
            DrawBeatScrew(new Vector2(rect.x + 11f, rect.yMax - 11f));
            DrawBeatScrew(new Vector2(rect.xMax - 11f, rect.yMax - 11f));
        }
        GUI.color = Color.white;
    }

    private void DrawBeatScreenPanel(Rect rect)
    {
        GUI.color = new Color(.18f, .12f, .27f);
        GUI.DrawTexture(rect, whiteTexture);
        GUI.color = new Color(.010f, .012f, .025f);
        GUI.DrawTexture(new Rect(rect.x + 3f, rect.y + 3f, rect.width - 6f, rect.height - 6f), whiteTexture);
        GUI.color = new Color(.58f, .42f, .68f, .22f);
        GUI.DrawTexture(new Rect(rect.x + 5f, rect.y + 5f, rect.width - 10f, 1f), whiteTexture);
        GUI.color = Color.white;
    }

    private void DrawBeatModulePanel(Rect rect, string title)
    {
        GUI.color = new Color(.16f, .105f, .23f);
        GUI.DrawTexture(rect, whiteTexture);
        GUI.color = new Color(.035f, .040f, .080f);
        GUI.DrawTexture(new Rect(rect.x + 3f, rect.y + 3f, rect.width - 6f, rect.height - 6f), whiteTexture);
        GUI.color = new Color(.42f, .28f, .52f, .52f);
        GUI.DrawTexture(new Rect(rect.x + 5f, rect.y + 5f, rect.width - 10f, 2f), whiteTexture);
        GUI.color = beatLavender;
        GUI.DrawTexture(new Rect(rect.x + 14f, rect.y + 17f, 8f, 8f), whiteTexture);
        GUI.color = new Color(.88f, .82f, .94f);
        GUI.Label(new Rect(rect.x + 30f, rect.y + 9f, 180f, 26f), title, phoneContactNameStyle);
        GUI.color = new Color(.45f, .30f, .54f, .52f);
        GUI.DrawTexture(new Rect(rect.x + 105f, rect.y + 22f, rect.width - 122f, 2f), whiteTexture);
        GUI.color = Color.white;
    }

    private void DrawBeatScrew(Vector2 center)
    {
        GUI.color = new Color(.02f, .015f, .035f);
        GUI.DrawTexture(new Rect(center.x - 5f, center.y - 5f, 10f, 10f), whiteTexture);
        GUI.color = new Color(.48f, .40f, .56f);
        GUI.DrawTexture(new Rect(center.x - 3f, center.y - 3f, 6f, 6f), whiteTexture);
        GUI.color = new Color(.10f, .07f, .14f);
        GUI.DrawTexture(new Rect(center.x - 2f, center.y, 4f, 1f), whiteTexture);
    }

    private void DrawBeatWaveform(Rect rect)
    {
        var centerY = rect.center.y;
        var movement = beatSource != null && beatSource.isPlaying ? Time.unscaledTime * 4.2f : 0f;
        for (var index = 0; index < 34; index++)
        {
            var x = rect.x + 10f + index * (rect.width - 20f) / 34f;
            var wave = .5f + .5f * Mathf.Sin(index * 1.37f + movement);
            var noise = .35f + .65f * Hash01(index * 83 + beatIndex * 19);
            var height = 4f + wave * noise * 24f;
            GUI.color = new Color(beatIce.r, beatIce.g, beatIce.b, .46f + wave * .42f);
            GUI.DrawTexture(new Rect(Mathf.Round(x), Mathf.Round(centerY - height * .5f), 3f,
                Mathf.Round(height)), whiteTexture);
        }
        GUI.color = Color.white;
    }

    private void DrawMiniStereoMeter(Rect rect)
    {
        for (var row = 0; row < 2; row++)
        {
            var energy = beatSource != null && beatSource.isPlaying
                ? .48f + .38f * (.5f + .5f * Mathf.Sin(Time.unscaledTime * (4.1f + row) + row))
                : .18f;
            for (var segment = 0; segment < 10; segment++)
            {
                GUI.color = segment / 10f < energy
                    ? (segment > 7 ? beatRose : beatIce)
                    : new Color(.10f, .10f, .18f);
                GUI.DrawTexture(new Rect(rect.x + segment * 6f, rect.y + row * 14f, 4f, 7f), whiteTexture);
            }
        }
        GUI.color = Color.white;
    }

    private void DrawBeatAdvanceButton()
    {
        var back = BeatPlateScreenRect(106f, 780f, 102f, 138f);
        if (DrawPlateTransportControl(back, false, beatRose))
        {
            beatSource.Stop();
            freeSessionMode = false;
            NavigateBack();
            return;
        }

        // Match the actual generated metal frame instead of the wider placeholder
        // bounds. The face is centered around source X=1337, so both caption lines
        // share that same optical center.
        var advance = BeatPlateScreenRect(1234f, 768f, 210f, 150f);
        if (tutorialRunActive)
            tutorialBeatSaveRect = advance;
        var wasEnabled = GUI.enabled;
        if (tutorialRunActive && (!tutorialBeatEdited || !tutorialMelodyAdded || !tutorialBeatPreviewed))
            GUI.enabled = false;
        var tutorialLocked = tutorialRunActive &&
                             (!tutorialBeatEdited || !tutorialMelodyAdded || !tutorialBeatPreviewed);
        var saveLineOne = tutorialLocked ? "FINISH" : "SAVE BEAT /";
        var saveLineTwo = tutorialLocked ? "TUTORIAL" : "RECORD";
        if (DrawPlateCaptionControl(advance,
                BeatPlateScreenRect(1248f, 810f, 178f, 30f), saveLineOne,
                BeatPlateScreenRect(1248f, 846f, 178f, 30f), saveLineTwo,
                true, beatRose))
        {
            stage = Stage.Lyrics;
            status = "不用押韵。写日记、背菜单、乱说都可以。";
        }
        GUI.enabled = wasEnabled;
    }

    private bool DrawPlateTransportControl(Rect rect, bool selected, Color accent)
    {
        var interactive = GUI.enabled;
        var hovered = interactive && rect.Contains(Event.current.mousePosition);
        var pressed = hovered && Event.current.type == EventType.MouseDown && Event.current.button == 0;
        var face = new Rect(rect.x + rect.width * .12f, rect.y + rect.height * .12f + (pressed ? 2f : 0f),
            rect.width * .76f, rect.height * .73f);

        if ((selected || hovered) && studioLampGlowTexture != null)
        {
            GUI.color = new Color(accent.r, accent.g, accent.b, hovered ? .22f : .12f);
            GUI.DrawTexture(new Rect(face.x - face.width * .12f, face.y - face.height * .18f,
                face.width * 1.24f, face.height * 1.36f), studioLampGlowTexture);
        }
        if (selected || hovered)
        {
            GUI.color = new Color(accent.r, accent.g, accent.b, hovered ? .78f : .52f);
            GUI.DrawTexture(new Rect(face.x + 2f, face.y + 2f, face.width - 4f, 1f), whiteTexture);
        }

        // Button glyphs and captions are baked into BeatHardwarePlateBaked.png.
        // Only interaction feedback is drawn at runtime so the typography stays
        // pixel-identical to the lyric editor at every resolution.
        GUI.color = Color.white;
        if (hovered) UseHandCursor(rect);
        return GUI.Button(rect, GUIContent.none, GUIStyle.none);
    }

    private bool DrawPlateCaptionControl(Rect rect, Rect firstLineRect, string firstLine,
        Rect secondLineRect, string secondLine, bool selected, Color accent)
    {
        var interactive = GUI.enabled;
        var hovered = interactive && rect.Contains(Event.current.mousePosition);
        var pressed = hovered && Event.current.type == EventType.MouseDown && Event.current.button == 0;
        if ((selected || hovered) && studioLampGlowTexture != null)
        {
            GUI.color = new Color(accent.r, accent.g, accent.b, hovered ? .20f : .11f);
            GUI.DrawTexture(new Rect(rect.x + rect.width * .10f, rect.y + rect.height * .08f,
                rect.width * .80f, rect.height * .82f), studioLampGlowTexture);
        }
        var needsTutorialOverlay = firstLine != "SAVE BEAT /" || secondLine != "RECORD";
        if (needsTutorialOverlay)
        {
            GUI.color = new Color(.105f, .025f, .070f, .94f);
            GUI.DrawTexture(new Rect(rect.x + rect.width * .16f, rect.y + rect.height * .25f,
                rect.width * .68f, rect.height * .48f), whiteTexture);
            GUI.color = interactive
                ? new Color(accent.r, accent.g, accent.b, .96f)
                : new Color(.36f, .34f, .40f);
            GUI.Label(new Rect(firstLineRect.x, firstLineRect.y + (pressed ? 2f : 0f),
                firstLineRect.width, firstLineRect.height), firstLine, beatHardwareSmallLabelStyle);
            GUI.Label(new Rect(secondLineRect.x, secondLineRect.y + (pressed ? 2f : 0f),
                secondLineRect.width, secondLineRect.height), secondLine, beatHardwareSmallLabelStyle);
        }
        GUI.color = Color.white;
        if (hovered) UseHandCursor(rect);
        return GUI.Button(rect, GUIContent.none, GUIStyle.none);
    }

    private void DrawPixelTransportGlyph(Rect rect, int glyph)
    {
        var unit = Mathf.Max(2f, Mathf.Floor(Mathf.Min(rect.width, rect.height) / 9f));
        var center = rect.center;
        if (glyph == 2)
        {
            GUI.DrawTexture(new Rect(center.x - unit * 2f, center.y - unit * 2.5f,
                unit * 1.25f, unit * 5f), whiteTexture);
            GUI.DrawTexture(new Rect(center.x + unit * .75f, center.y - unit * 2.5f,
                unit * 1.25f, unit * 5f), whiteTexture);
            return;
        }

        var pointsRight = glyph == 1;
        for (var column = 0; column < 5; column++)
        {
            // A triangle is tallest at its base and shortest at its tip.
            // PLAY points right; BACK points left.
            var logicalColumn = pointsRight ? 4 - column : column;
            var height = unit * (1f + logicalColumn);
            var x = center.x + (column - 2f) * unit;
            GUI.DrawTexture(new Rect(x, center.y - height * .5f, unit, height), whiteTexture);
        }
    }

    private bool DrawPlateKnobControl(Rect rect, Color accent, string tooltip)
    {
        var interactive = GUI.enabled;
        var hovered = interactive && rect.Contains(Event.current.mousePosition);
        var pressed = hovered && Event.current.type == EventType.MouseDown && Event.current.button == 0;
        if (hovered && studioLampGlowTexture != null)
        {
            GUI.color = new Color(accent.r, accent.g, accent.b, .12f);
            GUI.DrawTexture(new Rect(rect.center.x - rect.width * .30f,
                rect.center.y - rect.width * .30f + (pressed ? 2f : 0f),
                rect.width * .60f, rect.width * .60f), studioLampGlowTexture);
        }
        if (hovered)
        {
            GUI.color = accent;
            GUI.DrawTexture(new Rect(rect.xMax - 13f, rect.y + 8f, 5f, 5f), whiteTexture);
            UseHandCursor(rect);
        }
        GUI.color = Color.white;
        return GUI.Button(rect, new GUIContent("", tooltip), GUIStyle.none);
    }

    private bool DrawBeatModeTab(Rect rect, string label, bool selected)
    {
        var hovered = rect.Contains(Event.current.mousePosition);
        var pressed = hovered && Event.current.type == EventType.MouseDown && Event.current.button == 0;
        var drawn = DrawPhoneInsetPanel(rect,
            selected ? new Color(.105f, .062f, .14f) : new Color(.038f, .030f, .050f),
            hovered, pressed);
        GUI.color = selected ? acid : new Color(.31f, .18f, .38f);
        GUI.DrawTexture(new Rect(drawn.x + 3f, drawn.y + 3f, drawn.width - 6f, 3f), whiteTexture);
        GUI.DrawTexture(new Rect(drawn.x + 16f, drawn.center.y - 3f, 6f, 6f), whiteTexture);
        GUI.color = selected ? Color.white : new Color(.66f, .63f, .71f);
        GUI.Label(new Rect(drawn.x + 28f, drawn.y + 6f, drawn.width - 42f, drawn.height - 12f),
            label, beatButtonLabelStyle);
        GUI.color = Color.white;
        if (hovered) UseHandCursor(rect);
        return GUI.Button(rect, GUIContent.none, GUIStyle.none);
    }

    private bool DrawBeatHardwareButton(Rect rect, string label, bool selected)
    {
        var interactive = GUI.enabled;
        var hovered = interactive && rect.Contains(Event.current.mousePosition);
        var pressed = hovered && Event.current.type == EventType.MouseDown && Event.current.button == 0;
        var drawn = new Rect(rect.x, rect.y + (pressed ? 2f : 0f), rect.width, rect.height - (pressed ? 2f : 0f));
        GUI.color = new Color(.012f, .008f, .025f);
        GUI.DrawTexture(new Rect(drawn.x + 3f, drawn.y + 5f, drawn.width, drawn.height), whiteTexture);
        GUI.color = hovered
            ? new Color(.18f, .16f, .29f)
            : selected ? new Color(.08f, .18f, .24f) : new Color(.070f, .060f, .125f);
        GUI.DrawTexture(drawn, whiteTexture);
        GUI.color = selected ? beatIce : new Color(.40f, .29f, .50f);
        GUI.DrawTexture(new Rect(drawn.x + 2f, drawn.y + 2f, drawn.width - 4f, 3f), whiteTexture);
        GUI.color = new Color(.65f, .53f, .72f, .45f);
        GUI.DrawTexture(new Rect(drawn.x + 3f, drawn.y + 6f, 2f, drawn.height - 10f), whiteTexture);
        GUI.color = selected ? beatRose : beatLavender;
        GUI.DrawTexture(new Rect(drawn.x + 10f, drawn.y + 11f, 6f, 6f), whiteTexture);
        GUI.color = interactive ? new Color(.93f, .90f, .96f) : new Color(.38f, .37f, .42f);
        GUI.Label(new Rect(drawn.x + 20f, drawn.y + 7f, drawn.width - 30f, drawn.height - 14f),
            label, beatButtonLabelStyle);
        GUI.color = Color.white;
        if (hovered) UseHandCursor(rect);
        return GUI.Button(rect, GUIContent.none, GUIStyle.none);
    }

    private void DrawBeatDrumRack(Rect rack)
    {
        var visibleTracks = new[] { 0, 1, 2 };
        const float padStartSourceX = 278f;
        const float padPitchSource = 43f;
        const float padWidthSource = 38f;
        const float padHeightSource = 62f;
        var gridX = BeatPlateRect(padStartSourceX, 0f, 0f, 0f).x;
        var stepPitch = BeatPlateRect(0f, 0f, padPitchSource, 0f).width;
        var stepWidth = BeatPlateRect(0f, 0f, padWidthSource, 0f).width;
        var rowCenters = new[] { 398f, 511f, 625f };

        // 生成底板误画成了 15 格。用底板自己的材质重铺严格的 16 格，
        // 视觉按钮、灯光、播放头和点击判定从此共用同一组坐标。
        for (var shownRow = 0; shownRow < visibleTracks.Length; shownRow++)
        {
            var rowCenterSource = rowCenters[shownRow];
            var tray = BeatPlateRect(270f, rowCenterSource - 40f, 693f, 80f);
            DrawBeatPlateCrop(tray, new Rect(334f, 302f, 410f, 37f));
            GUI.color = new Color(.42f, .30f, .51f, .42f);
            GUI.DrawTexture(new Rect(tray.x, tray.y, tray.width, 1f), whiteTexture);
            GUI.color = new Color(0f, 0f, 0f, .58f);
            GUI.DrawTexture(new Rect(tray.x, tray.yMax - 2f, tray.width, 2f), whiteTexture);
            GUI.color = Color.white;

            for (var step = 0; step < 16; step++)
            {
                var physicalPad = BeatPlateRect(
                    padStartSourceX + step * padPitchSource,
                    rowCenterSource - padHeightSource * .5f,
                    padWidthSource, padHeightSource);
                DrawBeatPlateCrop(physicalPad, new Rect(279f, 365f, 48f, 61f));
            }
        }

        for (var step = 0; step < 16; step++)
        {
            var marker = (step + 1).ToString();
            GUI.color = step == currentBeatStep ? beatIce :
                step % 4 == 0 ? new Color(.86f, .79f, .91f) : new Color(.48f, .45f, .56f);
            GUI.Label(new Rect(gridX + step * stepPitch,
                    BeatPlateRect(0f, 320f, 0f, 24f).y, stepWidth, 18f),
                marker, phoneNavStyle);
        }
        GUI.color = Color.white;

        for (var shownRow = 0; shownRow < visibleTracks.Length; shownRow++)
        {
            var track = visibleTracks[shownRow];
            var rowCenter = BeatPlateRect(0f, rowCenters[shownRow], 0f, 0f).y;
            var flashed = Time.unscaledTime < padFlashUntil[track];
            GUI.color = flashed ? beatIce : new Color(.90f, .86f, .94f);
            // The title and icon share the same x=199 source-pixel axis.
            GUI.Label(BeatPlateRect(132f, rowCenters[shownRow] - 39f, 134f, 25f),
                trackNames[track], beatTrackTitleStyle);
            GUI.color = Color.white;
            DrawBeatTrackIcon(BeatPlateRect(159f, rowCenters[shownRow] - 7f, 80f, 48f), shownRow);

            for (var step = 0; step < 16; step++)
            {
                var cell = new Rect(gridX + step * stepPitch,
                    BeatPlateRect(0f, rowCenters[shownRow] - padHeightSource * .5f, 0f, 0f).y,
                    stepWidth, BeatPlateRect(0f, 0f, 0f, padHeightSource).height);
                if (tutorialRunActive && track == 0 && step == 1)
                    tutorialBeatKickRect = TutorialContentRect(cell);
                if (!DrawPlateStepButton(cell, pattern[track, step],
                        step == currentBeatStep,
                        $"{trackNames[track]} · 第 {step / 4 + 1} 拍第 {step % 4 + 1} 格"))
                    continue;
                pattern[track, step] = !pattern[track, step];
                if (tutorialRunActive)
                    tutorialBeatEdited = true;
                padFlashUntil[track] = Time.unscaledTime + .28f;
                var editAction = pattern[track, step] ? "已添加" : "已移除";
                RebuildBeat(step);
                OnBeatPatternEdited();
                status = $"{trackNames[track]} {editAction}：第 {step / 4 + 1} 拍的第 {step % 4 + 1} 小格";
            }
            DrawPlateVolumeControl(shownRow, track);
        }
    }

    private void DrawBeatTrackIcon(Rect destination, int iconIndex)
    {
        if (beatTrackIconsTexture == null) return;
        var clamped = Mathf.Clamp(iconIndex, 0, 2);
        Rect sourcePixels;
        switch (clamped)
        {
            case 1:
                sourcePixels = new Rect(801f, 207f, 430f, 352f);
                break;
            case 2:
                sourcePixels = new Rect(1417f, 195f, 430f, 371f);
                break;
            default:
                sourcePixels = new Rect(193f, 206f, 369f, 349f);
                break;
        }
        var uv = new Rect(
            sourcePixels.x / beatTrackIconsTexture.width,
            1f - (sourcePixels.y + sourcePixels.height) / beatTrackIconsTexture.height,
            sourcePixels.width / beatTrackIconsTexture.width,
            sourcePixels.height / beatTrackIconsTexture.height);
        GUI.color = Color.white;
        GUI.DrawTextureWithTexCoords(destination, beatTrackIconsTexture, uv, true);
    }

    private void DrawBeatPlateCrop(Rect destination, Rect sourcePixels)
    {
        if (beatHardwarePlateTexture == null) return;
        var uv = new Rect(
            sourcePixels.x / beatHardwarePlateTexture.width,
            1f - (sourcePixels.y + sourcePixels.height) / beatHardwarePlateTexture.height,
            sourcePixels.width / beatHardwarePlateTexture.width,
            sourcePixels.height / beatHardwarePlateTexture.height);
        GUI.color = Color.white;
        GUI.DrawTextureWithTexCoords(destination, beatHardwarePlateTexture, uv, true);
    }

    private bool DrawPlateStepButton(Rect rect, bool active, bool playhead, string tooltip)
    {
        var interactive = GUI.enabled;
        var hovered = interactive && rect.Contains(Event.current.mousePosition);
        var pressed = hovered && Event.current.type == EventType.MouseDown && Event.current.button == 0;
        var inset = new Rect(rect.x + 5f, rect.y + 6f + (pressed ? 2f : 0f),
            rect.width - 10f, rect.height - 13f);

        if (hovered && !active)
        {
            GUI.color = new Color(beatLavender.r, beatLavender.g, beatLavender.b, .14f);
            GUI.DrawTexture(inset, whiteTexture);
        }
        if (active)
        {
            if (studioLampGlowTexture != null)
            {
                GUI.color = new Color(beatIce.r, beatIce.g, beatIce.b, .34f);
                GUI.DrawTexture(new Rect(inset.center.x - rect.width * .66f,
                    inset.center.y - rect.width * .66f, rect.width * 1.32f, rect.width * 1.32f),
                    studioLampGlowTexture);
            }
            GUI.color = new Color(.25f, .72f, .82f, .10f);
            GUI.DrawTexture(new Rect(inset.x + 2f, inset.y + 2f, inset.width - 4f, inset.height - 4f),
                whiteTexture);
            GUI.color = new Color(.30f, .78f, .88f, .52f);
            GUI.DrawTexture(new Rect(inset.center.x - 5f, inset.center.y - 7f, 10f, 14f), whiteTexture);
            GUI.color = new Color(.82f, 1f, 1f);
            GUI.DrawTexture(new Rect(inset.center.x - 2f, inset.center.y - 5f, 4f, 8f), whiteTexture);
        }
        if (playhead)
        {
            GUI.color = new Color(beatIce.r, beatIce.g, beatIce.b, .72f);
            GUI.DrawTexture(new Rect(rect.center.x, rect.y - 13f, 1f, rect.height + 26f), whiteTexture);
        }
        GUI.color = Color.white;
        if (hovered) UseHandCursor(rect);
        return GUI.Button(rect, new GUIContent("", tooltip), GUIStyle.none);
    }

    private void DrawPlateVolumeControl(int shownRow, int track)
    {
        // These three generated modules are not spaced at the old drum-row
        // pitch. Address every LCD and button by its measured source pixels;
        // deriving them from the former knob centers caused a different
        // vertical error on every row.
        var moduleY = new[] { 318f, 451f, 572f };
        var fieldY = new[] { 342f, 475f, 596f };
        var buttonY = new[] { 396f, 529f, 649f };
        shownRow = Mathf.Clamp(shownRow, 0, 2);
        DrawBakedVolumeInputControl(
            BeatPlateRect(964f, moduleY[shownRow], 86f, 113f),
            BeatPlateRect(977f, fieldY[shownRow], 62f, 45f),
            BeatPlateRect(974f, buttonY[shownRow], 35f, 32f),
            BeatPlateRect(1010f, buttonY[shownRow], 35f, 32f),
            track);
    }

    private static float VolumeKnobAngle(float normalized)
    {
        // Standard 270° knob path: lower-left -> top -> lower-right.
        return Mathf.Lerp(2.35f, 7.07f, Mathf.Clamp01(normalized));
    }

    private static string BeatTrackRole(int track)
    {
        switch (track)
        {
            case 0: return "PUNCH";
            case 1: return "BACKBEAT";
            case 2: return "MOTION";
            case 4: return "LOW END";
            default: return "TONE";
        }
    }

    private bool DrawBeatStepButton(Rect rect, bool active, bool playhead, bool downbeat, string tooltip)
    {
        var hovered = rect.Contains(Event.current.mousePosition);
        var pressed = hovered && Event.current.type == EventType.MouseDown && Event.current.button == 0;
        var drawn = new Rect(rect.x, rect.y + (pressed ? 2f : 0f), rect.width, rect.height - (pressed ? 2f : 0f));

        GUI.color = new Color(.006f, .005f, .015f);
        GUI.DrawTexture(new Rect(drawn.x + 2f, drawn.y + 4f, drawn.width, drawn.height), whiteTexture);
        GUI.color = playhead ? beatIceSoft :
            downbeat ? new Color(.31f, .22f, .39f) : new Color(.18f, .14f, .25f);
        GUI.DrawTexture(drawn, whiteTexture);
        GUI.color = active
            ? new Color(.095f, .25f, .31f)
            : hovered ? new Color(.13f, .11f, .20f) : new Color(.040f, .042f, .080f);
        GUI.DrawTexture(new Rect(drawn.x + 3f, drawn.y + 3f,
            drawn.width - 6f, drawn.height - 6f), whiteTexture);
        GUI.color = active ? new Color(beatIce.r, beatIce.g, beatIce.b, .22f) :
            new Color(.58f, .45f, .68f, .20f);
        GUI.DrawTexture(new Rect(drawn.x + 5f, drawn.y + 5f,
            drawn.width - 10f, 2f), whiteTexture);
        if (active)
        {
            GUI.color = new Color(beatIce.r, beatIce.g, beatIce.b, .22f);
            GUI.DrawTexture(new Rect(drawn.center.x - 9f, drawn.center.y - 9f, 18f, 18f), whiteTexture);
            GUI.color = beatIce;
            GUI.DrawTexture(new Rect(drawn.center.x - 5f, drawn.center.y - 5f, 10f, 10f), whiteTexture);
            GUI.color = new Color(.92f, 1f, 1f);
            GUI.DrawTexture(new Rect(drawn.center.x - 2f, drawn.center.y - 3f, 4f, 4f), whiteTexture);
        }
        if (playhead)
        {
            GUI.color = beatIce;
            GUI.DrawTexture(new Rect(drawn.x + 2f, drawn.y, drawn.width - 4f, 2f), whiteTexture);
            GUI.DrawTexture(new Rect(drawn.x, drawn.y + 2f, 2f, drawn.height - 4f), whiteTexture);
        }
        GUI.color = Color.white;
        if (hovered) UseHandCursor(rect);
        return GUI.Button(rect, new GUIContent("", tooltip), GUIStyle.none);
    }

    private void DrawBeatVolumeKnob(Rect rect, int track)
    {
        var input = Event.current;
        if (GUI.enabled && rect.Contains(input.mousePosition) &&
            (input.type == EventType.MouseDown || input.type == EventType.MouseDrag) &&
            input.button == 0)
        {
            trackVolumes[track] = Mathf.Clamp01(1f - (input.mousePosition.y - rect.y) / rect.height) * 1.8f;
            trackMixDirty = true;
            input.Use();
        }
        if (GUI.enabled && rect.Contains(input.mousePosition)) UseHandCursor(rect);

        var normalized = Mathf.Clamp01(trackVolumes[track] / 1.8f);
        var size = Mathf.Min(28f, rect.height - 16f);
        var knob = new Rect(rect.center.x - size * .5f, rect.y + 1f, size, size);
        GUI.color = new Color(.015f, .012f, .030f);
        GUI.DrawTexture(new Rect(knob.x - 4f, knob.y - 4f, knob.width + 8f, knob.height + 8f), whiteTexture);
        GUI.color = new Color(.31f, .22f, .39f);
        GUI.DrawTexture(new Rect(knob.x - 2f, knob.y - 2f, knob.width + 4f, knob.height + 4f), whiteTexture);
        GUI.color = new Color(.055f, .055f, .11f);
        GUI.DrawTexture(knob, whiteTexture);
        var angle = VolumeKnobAngle(normalized);
        var markerX = knob.center.x + Mathf.Cos(angle) * (knob.width * .34f);
        var markerY = knob.center.y + Mathf.Sin(angle) * (knob.height * .34f);
        GUI.color = beatIce;
        GUI.DrawTexture(new Rect(Mathf.Round(markerX) - 2f, Mathf.Round(markerY) - 2f, 4f, 4f), whiteTexture);
        GUI.color = Color.white;
        GUI.Label(new Rect(rect.x, rect.yMax - 16f, rect.width, 16f),
            $"{Mathf.RoundToInt(trackVolumes[track] * 100f)}", phoneNavStyle);
    }

    private void DrawBeatVolumeSlider(Rect rect, int track)
    {
        var rail = new Rect(rect.x, rect.center.y - 3f, rect.width - 38f, 6f);
        var normalized = Mathf.Clamp01(trackVolumes[track] / 1.8f);
        var currentEvent = Event.current;
        if (rect.Contains(currentEvent.mousePosition) &&
            (currentEvent.type == EventType.MouseDown || currentEvent.type == EventType.MouseDrag) &&
            currentEvent.button == 0)
        {
            trackVolumes[track] = Mathf.Clamp01((currentEvent.mousePosition.x - rail.x) / rail.width) * 1.8f;
            normalized = trackVolumes[track] / 1.8f;
            trackMixDirty = true;
            currentEvent.Use();
        }
        if (rect.Contains(currentEvent.mousePosition)) UseHandCursor(rect);

        GUI.color = new Color(.015f, .012f, .020f);
        GUI.DrawTexture(new Rect(rail.x - 2f, rail.y - 2f, rail.width + 4f, rail.height + 4f), whiteTexture);
        GUI.color = new Color(.20f, .11f, .25f);
        GUI.DrawTexture(rail, whiteTexture);
        GUI.color = acid;
        GUI.DrawTexture(new Rect(rail.x, rail.y, rail.width * normalized, rail.height), whiteTexture);
        var knobX = rail.x + rail.width * normalized - 5f;
        GUI.color = new Color(.48f, .31f, .55f);
        GUI.DrawTexture(new Rect(knobX, rail.y - 6f, 10f, 18f), whiteTexture);
        GUI.color = new Color(.91f, .87f, .94f);
        GUI.DrawTexture(new Rect(knobX + 2f, rail.y - 4f, 6f, 3f), whiteTexture);
        GUI.color = Color.white;
        GUI.Label(new Rect(rail.xMax + 7f, rect.y, 35f, rect.height),
            $"{Mathf.RoundToInt(trackVolumes[track] * 100f)}", phoneNavStyle);
    }

    private void DrawBeatPlayhead()
    {
        GUILayout.BeginHorizontal();
        GUILayout.Label("时间 →", smallStyle, GUILayout.Width(112), GUILayout.Height(24));
        for (var step = 0; step < 16; step++)
        {
            var old = GUI.backgroundColor;
            GUI.backgroundColor = step == currentBeatStep
                ? beatColors[beatIndex]
                : (step % 4 == 0 ? new Color(.38f, .30f, .48f) : new Color(.13f, .12f, .17f));
            var marker = step % 4 == 0 ? $"拍{step / 4 + 1}" :
                step % 4 == 2 ? "&" : "·";
            GUILayout.Label(new GUIContent(step == currentBeatStep ? "▼" : marker,
                    $"第 {step / 4 + 1} 拍 · 第 {step % 4 + 1} 小格"),
                tagStyle, GUILayout.Width(42), GUILayout.Height(24));
            GUI.backgroundColor = old;
        }
        GUILayout.Label("音量", smallStyle, GUILayout.Width(120), GUILayout.Height(24));
        GUILayout.EndHorizontal();
        GUILayout.Space(5);
    }

    private void DrawMelodyRoll(Rect panel)
    {
        var grid = BeatPlateRect(1166f, 349f, 420f, 355f);
        if (tutorialRunActive)
            tutorialMelodyGridRect = TutorialContentRect(grid);

        var cellWidth = grid.width / 16f;
        var rowHeight = grid.height / 5f;
        var pitchLabels = new[] { "AIRY", "BRIGHT", "STEADY", "DARK", "DEEP" };
        var pitchTooltips = new[]
        {
            "AIRY｜最高、最轻。适合飘起来、很明亮的旋律。",
            "BRIGHT｜偏高、清晰。适合有精神、容易被记住的旋律。",
            "STEADY｜位于中间，最稳妥。第一次写旋律可以从这里开始。",
            "DARK｜偏低、偏沉。适合夜晚、压迫或更严肃的感觉。",
            "DEEP｜最低、最厚。适合增加重量感或给一句旋律收尾。"
        };
        // The label column occupies the narrow framed strip immediately left of
        // the note grid (source X 1098..1166). Keep the label bounds identical
        // to that strip so longer words such as BRIGHT stay inside the frame.
        var labelColumn = BeatPlateRect(1098f, 349f, 68f, 355f);
        for (var row = 0; row < 5; row++)
        {
            var rowRect = new Rect(labelColumn.x, labelColumn.y + row * rowHeight,
                grid.xMax - labelColumn.x, rowHeight);
            var hovered = rowRect.Contains(Event.current.mousePosition);
            if (hovered)
            {
                GUI.color = new Color(beatIce.r, beatIce.g, beatIce.b, .075f);
                GUI.DrawTexture(rowRect, whiteTexture);
                GUI.color = new Color(beatIce.r, beatIce.g, beatIce.b, .58f);
                GUI.DrawTexture(new Rect(rowRect.x, rowRect.y, rowRect.width, 1f), whiteTexture);
                GUI.DrawTexture(new Rect(rowRect.x, rowRect.yMax - 1f, rowRect.width, 1f), whiteTexture);
            }
            GUI.color = row == 2 ? new Color(.90f, .82f, .94f) : beatLavender;
            GUI.Label(new Rect(labelColumn.x, rowRect.y, labelColumn.width, rowHeight),
                pitchLabels[row], phoneNavStyle);
            GUI.Label(rowRect, new GUIContent("", pitchTooltips[row]), GUIStyle.none);
        }

        DrawMelodyComputerNoise(grid, false);

        for (var pitch = 0; pitch < 5; pitch++)
        {
            for (var step = 0; step < 16; step++)
            {
                var noteLength = melodyLaneLengths[pitch, step];
                if (noteLength <= 0) continue;
                var row = 4 - pitch;
                var note = new Rect(
                    grid.x + step * cellWidth + 2f,
                    grid.y + row * rowHeight + rowHeight * .34f,
                    Mathf.Max(5f, Mathf.Min(noteLength, 16 - step) * cellWidth - 4f),
                    Mathf.Max(7f, rowHeight * .32f));
                GUI.color = new Color(0f, 0f, 0f, .62f);
                GUI.DrawTexture(new Rect(note.x + 2f, note.y + 3f,
                    note.width, note.height), whiteTexture);
                if (studioLampGlowTexture != null)
                {
                    GUI.color = new Color(beatIce.r, beatIce.g, beatIce.b, .27f);
                    GUI.DrawTexture(new Rect(note.x - 8f, note.y - note.height,
                        note.width + 16f, note.height * 3f), studioLampGlowTexture);
                }
                GUI.color = new Color(.12f, .42f, .53f, .92f);
                GUI.DrawTexture(new Rect(note.x - 1f, note.y - 1f,
                    note.width + 2f, note.height + 2f), whiteTexture);
                GUI.color = step == melodyDragStart && pitch == melodyDragPitch
                    ? new Color(.77f, 1f, 1f)
                    : new Color(.33f, .80f, .90f);
                GUI.DrawTexture(note, whiteTexture);
                GUI.color = new Color(.88f, 1f, 1f, .68f);
                GUI.DrawTexture(new Rect(note.x + 3f, note.y + 2f,
                    Mathf.Max(1f, note.width - 6f), 1f), whiteTexture);
            }
        }

        if (currentBeatStep >= 0)
        {
            var playheadX = grid.x + currentBeatStep * cellWidth;
            GUI.color = new Color(beatIce.r, beatIce.g, beatIce.b, .08f);
            GUI.DrawTexture(new Rect(playheadX - 3f, grid.y - 5f, 7f, grid.height + 10f), whiteTexture);
            GUI.color = new Color(beatIce.r, beatIce.g, beatIce.b, .70f);
            GUI.DrawTexture(new Rect(playheadX, grid.y - 5f, 1f, grid.height + 10f), whiteTexture);
        }
        DrawMelodyComputerNoise(grid, true);
        GUI.color = Color.white;

        var currentEvent = Event.current;
        if (GUI.enabled && grid.Contains(currentEvent.mousePosition) &&
            (currentEvent.type == EventType.MouseDown || currentEvent.type == EventType.MouseDrag))
        {
            var pointedStep = Mathf.Clamp(Mathf.FloorToInt(
                (currentEvent.mousePosition.x - grid.x) / cellWidth), 0, 15);
            var pointedRow = Mathf.Clamp(Mathf.FloorToInt(
                (currentEvent.mousePosition.y - grid.y) / rowHeight), 0, 4);
            var pointedPitch = 4 - pointedRow;
            if (currentEvent.type == EventType.MouseDown && currentEvent.button == 1)
            {
                var existing = FindMelodyNoteAt(pointedStep, pointedPitch);
                if (existing >= 0)
                {
                    melodyLaneLengths[pointedPitch, existing] = 0;
                    RefreshPrimaryMelodyNote(existing);
                    RebuildBeat(existing);
                    status = $"已删除第 {existing / 4 + 1} 拍的旋律音符";
                }
                currentEvent.Use();
            }
            else if (currentEvent.button == 0)
            {
                if (currentEvent.type == EventType.MouseDown)
                {
                    melodyDragStart = FindMelodyNoteAt(pointedStep, pointedPitch);
                    if (melodyDragStart < 0)
                    {
                        melodyDragStart = pointedStep;
                        melodyLaneLengths[pointedPitch, melodyDragStart] = 1;
                    }
                    melodyDragPitch = pointedPitch;
                }
                if (melodyDragStart >= 0)
                {
                    if (melodyDragPitch != pointedPitch)
                    {
                        var previousLength =
                            melodyLaneLengths[melodyDragPitch, melodyDragStart];
                        melodyLaneLengths[melodyDragPitch, melodyDragStart] = 0;
                        melodyLaneLengths[pointedPitch, melodyDragStart] =
                            Mathf.Max(1, previousLength);
                        melodyDragPitch = pointedPitch;
                    }
                    melodyLaneLengths[melodyDragPitch, melodyDragStart] =
                        Mathf.Clamp(pointedStep - melodyDragStart + 1, 1, 16 - melodyDragStart);
                    RefreshPrimaryMelodyNote(melodyDragStart, melodyDragPitch);
                }
                currentEvent.Use();
            }
        }
        if (GUI.enabled && grid.Contains(currentEvent.mousePosition))
            UseHandCursor(grid);
        if (GUI.enabled && currentEvent.type == EventType.MouseUp && melodyDragStart >= 0)
        {
            var completedStep = melodyDragStart;
            melodyDragStart = -1;
            var completedPitch = melodyDragPitch;
            melodyDragPitch = -1;
            RebuildBeat(completedStep);
            status = $"旋律音符已保存：第 {completedStep / 4 + 1} 拍开始，长度 " +
                     $"{melodyLaneLengths[Mathf.Clamp(completedPitch, 0, 4), completedStep]} 格";
            currentEvent.Use();
        }
    }

    private void DrawMelodyComputerNoise(Rect screen, bool foreground)
    {
        if (!foreground)
        {
            GUI.color = new Color(0f, 0f, 0f, .08f);
            for (var y = screen.y + 2f; y < screen.yMax; y += 4f)
                GUI.DrawTexture(new Rect(screen.x, y, screen.width, 1f), whiteTexture);
        }

        var frame = Mathf.FloorToInt(Time.unscaledTime * (foreground ? 13f : 7f));
        var count = foreground ? 13 : 20;
        for (var index = 0; index < count; index++)
        {
            var seed = frame * 97 + index * 173 + (foreground ? 619 : 0);
            var x = screen.x + Hash01(seed) * screen.width;
            var y = screen.y + Hash01(seed + 41) * screen.height;
            var width = foreground && index % 5 == 0 ? 5f + Hash01(seed + 7) * 16f : 1f + Hash01(seed + 11) * 3f;
            GUI.color = foreground
                ? new Color(.55f, .88f, 1f, .07f + Hash01(seed + 19) * .08f)
                : new Color(.76f, .58f, .92f, .035f + Hash01(seed + 23) * .06f);
            GUI.DrawTexture(new Rect(Mathf.Round(x), Mathf.Round(y), Mathf.Round(width), 1f), whiteTexture);
        }

        if (foreground && Mathf.Sin(Time.unscaledTime * 2.63f) > .91f)
        {
            var bandY = screen.y + Hash01(frame * 29) * screen.height;
            GUI.color = new Color(.48f, .83f, 1f, .075f);
            GUI.DrawTexture(new Rect(screen.x, Mathf.Round(bandY), screen.width, 2f), whiteTexture);
        }
        GUI.color = Color.white;
    }

    private int FindMelodyNoteAt(int step, int pitch)
    {
        for (var start = 0; start < 16; start++)
        {
            var length = melodyLaneLengths[pitch, start];
            if (length <= 0) continue;
            if (step >= start && step < start + length)
                return start;
        }
        return -1;
    }

    private void UpdateBeatGame()
    {
        if (showingPrologue || stage != Stage.Beat || phoneOpen || storeOpen ||
            beatSource == null || beatSource.clip == null || !beatSource.isPlaying)
        {
            currentBeatStep = -1;
            return;
        }

        var secondsPerBeat = 60f / beatBpms[beatIndex];
        var stepPosition = beatSource.time / secondsPerBeat * 4f;
        currentBeatStep = Mathf.FloorToInt(stepPosition) % 16;
    }

    private void HitLivePad(int track, float stepPosition)
    {
        var nearestAbsoluteStep = Mathf.RoundToInt(stepPosition);
        var targetStep = ((nearestAbsoluteStep % 16) + 16) % 16;
        var secondsPerStep = 60f / beatBpms[beatIndex] / 4f;
        var timingError = Mathf.Abs(stepPosition - nearestAbsoluteStep) * secondsPerStep;

        pattern[track, targetStep] = true;
        if (padPreviewClips != null && track < padPreviewClips.Length && padPreviewClips[track] != null)
            padSource.PlayOneShot(padPreviewClips[track], trackVolumes[track]);
        padFlashUntil[track] = Time.unscaledTime + .14f;
        rhythmHits++;
        if (timingError <= .025f)
        {
            rhythmJudgement = "PERFECT";
            rhythmCombo++;
            rhythmScore += 100 + Mathf.Min(rhythmCombo, 20) * 3;
        }
        else if (timingError <= .055f)
        {
            rhythmJudgement = "GOOD";
            rhythmCombo++;
            rhythmScore += 60 + Mathf.Min(rhythmCombo, 20);
        }
        else
        {
            rhythmJudgement = stepPosition < nearestAbsoluteStep ? "EARLY" : "LATE";
            rhythmCombo = 0;
            rhythmScore += 15;
        }
        rhythmBestCombo = Mathf.Max(rhythmBestCombo, rhythmCombo);
        rhythmJudgementUntil = Time.unscaledTime + .55f;
        RebuildBeat();
        status = $"{trackNames[track]} 落在第 {targetStep + 1} 格 · {rhythmJudgement} · BEST {rhythmBestCombo}";
    }

    private float RhythmGroove()
    {
        if (rhythmHits == 0) return 0f;
        return Mathf.Clamp(rhythmScore / (rhythmHits * 100f) * 100f, 0f, 100f);
    }

    private void BuildPadPreviewClips()
    {
        if (padPreviewClips != null && padPreviewStyle == beatIndex) return;
        var previewKick = StyleSample(styleKicks, beatIndex, kitKick);
        var previewSnare = StyleSample(styleSnares, beatIndex, kitSnare);
        var previewHat = StyleSample(styleHats, beatIndex, kitHat);
        var previewMelody = StyleSample(styleAccents, beatIndex, kitBass);
        var previewBass = StyleSample(styleBassSamples, beatIndex, kit808);
        var melodyClip = melodyInstrument == 0
            ? CreatePreviewClip("Pad Melody", previewMelody, 44100)
            : CreateInstrumentPreviewClip();
        padPreviewClips = new[]
        {
            CreatePreviewClip("Pad Kick", previewKick, 44100),
            CreatePreviewClip("Pad Snare", previewSnare, 44100),
            CreatePreviewClip("Pad Hat", previewHat, 22050),
            melodyClip,
            CreatePreviewClip("Pad 808", previewBass, 44100)
        };
        padPreviewStyle = beatIndex;
    }

    private AudioClip CreateInstrumentPreviewClip()
    {
        const int rate = 44100;
        var customSlot = melodyInstrument - CustomMelodyInstrumentStart;
        var wave = customSlot >= 0 && customSlot < CustomMelodySlotCount
            ? customMelodySamples[customSlot]
            : melodyInstrument == 1 ? electricPianoWave :
            melodyInstrument == 2 ? hulusiWave :
            melodyInstrument == 3 ? acousticGuitarWave : neonDustWave;
        var frequency = melodyRoots[beatIndex] * 2f;
        var customPlaybackRate = customSlot >= 0 &&
                                 customSlot < CustomMelodySlotCount
            ? frequency / Mathf.Max(20f, customMelodySampleRoots[customSlot])
            : 1f;
        var length = customSlot >= 0 && customSlot < CustomMelodySlotCount &&
                     wave != null
            ? Mathf.Clamp(Mathf.CeilToInt(wave.Length /
                Mathf.Max(.08f, customPlaybackRate)),
                Mathf.RoundToInt(rate * .12f),
                Mathf.RoundToInt(rate * CustomMelodySampleMaxSeconds))
            : Mathf.RoundToInt(rate * .72f);
        var data = new float[length];
        for (var sample = 0; sample < length; sample++)
        {
            var t = sample / (float)rate;
            if (customSlot >= 0 && customSlot < CustomMelodySlotCount)
            {
                var envelope = Mathf.Clamp01(t * 90f) *
                               Mathf.Clamp01((length - sample) / (rate * .035f));
                data[sample] = ReadPitchedCustomMelodySample(wave,
                    customMelodySampleRoots[customSlot], frequency, t) *
                    envelope * .88f;
            }
            else if (melodyInstrument == 1)
            {
                if (HasSampleBank(uprightPianoSamples))
                {
                    var body = ReadPitchedInstrumentSample(
                        uprightPianoSamples, uprightPianoSampleFrequencies,
                        frequency, t);
                    var brightness = ReadPitchedInstrumentSample(
                        uprightPianoSamples, uprightPianoSampleFrequencies,
                        frequency * 2f, t) * .13f;
                    var feltAttack = Mathf.Sin(2f * Mathf.PI * frequency * 5f * t) *
                                     Mathf.Exp(-t * 38f) * .08f;
                    data[sample] = (body * .94f + brightness + feltAttack) *
                                   Mathf.Clamp01(t * 80f) * .92f;
                }
                else
                {
                    var envelope = Mathf.Clamp01(t * 60f) * Mathf.Exp(-t * 2.4f);
                    var hammer = Mathf.Sin(2f * Mathf.PI * frequency * 4f * t) *
                                 Mathf.Exp(-t * 28f) * .28f;
                    data[sample] =
                        (ReadWavetable(wave, frequency, t) * .78f +
                         ReadWavetable(wave, frequency * .5f, t) * .18f +
                         hammer) * envelope * .86f;
                }
            }
            else if (melodyInstrument == 3)
            {
                if (HasSampleBank(greenGuitarSamples))
                    data[sample] = ReadPitchedInstrumentSample(
                        greenGuitarSamples, greenGuitarSampleFrequencies,
                        frequency, t) * Mathf.Clamp01(t * 100f);
                else
                {
                    var envelope = Mathf.Clamp01(t * 90f) * Mathf.Exp(-t * 5.8f);
                    var pick = Mathf.Sin(2f * Mathf.PI * frequency * 3.01f * t) *
                               Mathf.Exp(-t * 34f) * .38f;
                    data[sample] =
                        (ReadWavetable(wave, frequency, t) * .82f +
                         ReadWavetable(wave, frequency * 2.01f, t) * .16f +
                         pick) * envelope;
                }
            }
            else
            {
                var envelope = melodyInstrument == 2
                    ? Mathf.Min(1f, t * 8f) *
                      Mathf.Min(1f, (length - sample) / (rate * .16f))
                    : Mathf.Exp(-t * 5.5f);
                var vibrato = melodyInstrument == 2
                    ? 1f + Mathf.Sin(2f * Mathf.PI * 5.2f * t) * .008f
                    : 1f;
                data[sample] = melodyInstrument == 4
                    ? ReadSample(wave, sample) * envelope * .88f
                    : ReadWavetable(wave, frequency * vibrato, t) *
                      envelope * .72f;
            }
        }
        var clip = AudioClip.Create($"Pad {melodyInstrumentNames[melodyInstrument]}",
            length, 1, rate, false);
        clip.SetData(data, 0);
        return clip;
    }

    private static float ReadPitchedCustomMelodySample(float[] sample,
        float rootFrequency, float targetFrequency, float ageSeconds)
    {
        if (sample == null || sample.Length < 2) return 0f;
        var playbackRate = Mathf.Max(.08f, targetFrequency /
            Mathf.Max(20f, rootFrequency));
        var position = ageSeconds * MicrophoneSampleRate * playbackRate;
        var first = Mathf.FloorToInt(position);
        if (first < 0 || first >= sample.Length - 1) return 0f;
        return Mathf.Lerp(sample[first], sample[first + 1], position - first);
    }

    private static AudioClip CreatePreviewClip(string clipName, float[] source, int maximumSamples)
    {
        if (source == null || source.Length == 0) return null;
        var length = Mathf.Min(source.Length, maximumSamples);
        var preview = new float[length];
        Array.Copy(source, preview, length);
        var fadeSamples = Mathf.Min(2205, length);
        for (var i = 0; i < fadeSamples; i++)
            preview[length - 1 - i] *= i / (float)fadeSamples;
        var clip = AudioClip.Create(clipName, length, 1, 44100, false);
        clip.SetData(preview, 0);
        return clip;
    }

    private void ResetRhythmSession()
    {
        currentBeatStep = -1;
        rhythmCombo = 0;
        rhythmBestCombo = 0;
        rhythmScore = 0;
        rhythmHits = 0;
        rhythmJudgement = "READY";
        rhythmJudgementUntil = 0f;
        Array.Clear(padFlashUntil, 0, padFlashUntil.Length);
    }

}
