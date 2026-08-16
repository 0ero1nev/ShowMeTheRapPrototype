using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using UnityEngine;
using UnityEngine.Networking;


public sealed partial class ShowMeTheRapDemo : MonoBehaviour
{
    // The desk texture used to be vertically centered, placing its lamp behind
    // the career HUD. Moving the texture down by this amount makes its visible
    // top edge begin at y=108, directly below the HUD reservation.
    private const float StudioBackgroundShiftY = 60f;
    private const int InternetDistrictTrafficRequirement = 5000;
    private int cachedPhoneClockHour = -1;
    private int cachedPhoneClockMinute = -1;
    private string cachedPhoneClock = "00:00";
    private static readonly int[] InternetPianoWhiteSemitones =
        { 0, 2, 4, 5, 7, 9, 11, 12, 14, 16, 17, 19, 21, 23 };

    private void DrawStudioLampFlicker()
    {
        if (studioLampGlowTexture == null) return;

        var power = StudioLampFlickerIntensity();
        var bulbGlow = new Rect(137f, 57f + StudioBackgroundShiftY, 104f, 72f);
        var roomGlow = new Rect(102f, 69f + StudioBackgroundShiftY, 176f, 228f);

        // 暗下去时只压暗灯泡中心，不会在贴图上留下矩形色块。
        GUI.color = new Color(.008f, .004f, .018f, (1f - power) * .76f);
        GUI.DrawTexture(bulbGlow, studioLampGlowTexture);

        GUI.color = new Color(.73f, .44f, 1f, .11f + power * .26f);
        GUI.DrawTexture(bulbGlow, studioLampGlowTexture);
        GUI.color = new Color(.45f, .25f, .78f, .025f + power * .075f);
        GUI.DrawTexture(roomGlow, studioLampGlowTexture);
        GUI.color = Color.white;
    }

    private static float StudioLampFlickerIntensity()
    {
        var time = Time.unscaledTime;
        var power = .82f + Mathf.Sin(time * 1.37f) * .055f;

        // 偶发的接触不良和一组短促双闪，避免形成规律节拍。
        var noise = Hash01(Mathf.FloorToInt(time * 7.5f) * 37 + 19);
        if (noise < .055f)
            power *= Mathf.Lerp(.18f, .48f, noise / .055f);
        var doubleFlash = Mathf.Repeat(time + 1.3f, 5.8f);
        if (doubleFlash < .065f)
            power *= .12f;
        else if (doubleFlash > .12f && doubleFlash < .19f)
            power *= .34f;

        return Mathf.Clamp01(power);
    }

    private void DrawStudioMusicMeters()
    {
        if (recordingDeskTexture == null) return;

        for (var column = 0; column < studioMeterLevels.Length; column++)
        {
            var activeSegments = Mathf.Clamp(
                Mathf.CeilToInt(studioMeterLevels[column] * studioMeterSegmentSourceY.Length),
                0, studioMeterSegmentSourceY.Length);
            var peakSegment = Mathf.Clamp(
                Mathf.CeilToInt(studioMeterPeaks[column] * studioMeterSegmentSourceY.Length) - 1,
                0, studioMeterSegmentSourceY.Length - 1);

            for (var segment = 0; segment < studioMeterSegmentSourceY.Length; segment++)
            {
                var sourceSlot = new Rect(
                    700f + column * 42f,
                    studioMeterSegmentSourceY[segment],
                    17f, 12f);
                var slot = StudioSourceToGuiRect(sourceSlot);

                // 先压暗原图里固定点亮的灯，再按真实音量逐格重新点亮。
                GUI.color = new Color(.012f, .008f, .020f, .84f);
                GUI.DrawTexture(slot, whiteTexture);

                var lit = segment < activeSegments;
                var peak = segment == peakSegment && studioMeterPeaks[column] > .08f;
                if (!lit && !peak) continue;

                Color led;
                if (segment >= 7)
                    led = new Color(1f, .16f, .45f);
                else if (segment == 6)
                    led = new Color(1f, .42f, .12f);
                else if (segment >= 4)
                    led = new Color(1f, .88f, .08f);
                else
                    led = new Color(.55f, 1f, .08f);

                var pulse = lit ? .78f : .46f;
                GUI.color = new Color(led.r, led.g, led.b, pulse * .18f);
                GUI.DrawTexture(new Rect(slot.x - 2f, slot.y - 2f,
                    slot.width + 4f, slot.height + 4f), whiteTexture);
                GUI.color = new Color(led.r, led.g, led.b, pulse);
                GUI.DrawTexture(slot, whiteTexture);
                GUI.color = new Color(1f, 1f, .82f, lit ? .28f : .12f);
                GUI.DrawTexture(new Rect(slot.x + 2f, slot.y + 1f,
                    Mathf.Max(1f, slot.width - 4f), 1f), whiteTexture);
            }
        }
        GUI.color = Color.white;
    }

    private void DrawStudioDust()
    {
        var time = Time.unscaledTime;
        var lampPower = StudioLampFlickerIntensity();
        for (var i = 0; i < 104; i++)
        {
            var seedX = Hash01(i * 17 + 3);
            var seedY = Hash01(i * 31 + 11);
            var speed = 2.8f + Hash01(i * 43 + 7) * 6.8f;
            var sway = Mathf.Sin(time * (.22f + Hash01(i * 13) * .28f) + i * 1.73f);
            var x = Mathf.Repeat(seedX * 1180f + time * speed + sway * (5f + seedY * 11f), 1180f);
            var y = StudioBackgroundShiftY + 48f +
                    Mathf.Repeat(seedY * 664f - time * (1.2f + seedX * 3.1f), 664f);

            var lampDistance = Vector2.Distance(new Vector2(x, y),
                new Vector2(178f, 180f + StudioBackgroundShiftY));
            var lampLight = Mathf.Clamp01(1f - lampDistance / 330f);
            var twinkle = .55f + .45f * Mathf.Sin(time * (.7f + seedY) + i * 2.1f);
            var alpha = (.22f + lampLight * .20f) * Mathf.Lerp(.72f, 1f, twinkle) *
                        Mathf.Lerp(.48f, 1.12f, lampPower);
            var sizeRoll = Hash01(i * 59 + 19);
            var width = sizeRoll > .87f ? 5f : sizeRoll > .45f ? 4f : 3f;
            var height = sizeRoll > .82f ? 2f : 1f;

            var particle = new Rect(Mathf.Round(x), Mathf.Round(y), width, height);
            GUI.color = new Color(.30f, .20f, .46f, alpha * .42f);
            GUI.DrawTexture(new Rect(particle.x - 2f, particle.y - 2f,
                particle.width + 4f, particle.height + 4f), whiteTexture);
            GUI.color = new Color(.96f, .91f, .80f, alpha);
            GUI.DrawTexture(particle, whiteTexture);
        }

        // 灯下额外的一层慢速浮尘，让旧吊灯的光束真正“照出”空气。
        for (var i = 0; i < 14; i++)
        {
            var seedX = Hash01(900 + i * 23);
            var seedY = Hash01(1200 + i * 41);
            var x = 88f + seedX * 260f + Mathf.Sin(time * .35f + i) * 12f;
            var y = StudioBackgroundShiftY + 92f +
                    Mathf.Repeat(seedY * 360f - time * (2f + seedX * 2f), 360f);
            var alpha = (.22f + .12f * (.5f + .5f * Mathf.Sin(time * .9f + i * 1.4f))) *
                        Mathf.Lerp(.38f, 1.18f, lampPower);
            GUI.color = new Color(1f, .91f, .72f, alpha);
            GUI.DrawTexture(new Rect(Mathf.Round(x), Mathf.Round(y), i % 4 == 0 ? 4f : 3f, 2f),
                whiteTexture);
        }
        GUI.color = Color.white;
    }

    private static float Hash01(int value)
    {
        var hash = Mathf.Sin(value * 12.9898f + 78.233f) * 43758.5453f;
        return hash - Mathf.Floor(hash);
    }

    private void DrawStudioHubInteractables()
    {
        var microphone = new Rect(18, 205 + StudioBackgroundShiftY, 118, 292);
        var notebook = new Rect(970, 452 + StudioBackgroundShiftY, 205, 142);
        var blocked = phoneOpen || storeOpen || notebookOpen ||
                      microphoneInspectOpen || cityMapOpen;

        if (!blocked)
        {
            DrawStudioInteractableOutlines(microphone, notebook);
            DrawStudioMixerPads();
            DrawEmbeddedBeatDeskHotspot();
            DrawWorldHotspot(microphone, "麦克风", "录音入口");
            DrawWorldHotspot(notebook, "歌词本", "歌词与旧笔记");
            UseHandCursor(microphone);
            UseHandCursor(notebook);

            if (GUI.Button(microphone,
                    new GUIContent("", "麦克风｜一支已经被挂上二手网站的旧麦克风。"), GUIStyle.none))
            {
                microphoneInspectOpen = true;
                studioDialogueStartedAt = Time.unscaledTime;
                studioDialogueLastVisibleCount = 0;
            }
            if (GUI.Button(notebook,
                    new GUIContent("", "歌词本｜查看当前歌词草稿，以及没人承认是谁写下的旧句子。"), GUIStyle.none))
            {
                notebookOpen = true;
                studioDialogueStartedAt = Time.unscaledTime;
                studioDialogueLastVisibleCount = 0;
            }
        }

        if (notebookOpen)
            DrawStudioNotebook();
        if (microphoneInspectOpen)
            DrawMicrophoneInspection();

        if (!string.IsNullOrEmpty(studioToast) && Time.unscaledTime < studioToastUntil &&
            !phoneOpen && !storeOpen && !notebookOpen && !microphoneInspectOpen)
        {
            var toast = new Rect(330, 650, 520, 48);
            GUI.color = new Color(.035f, .025f, .052f, .94f);
            GUI.DrawTexture(toast, whiteTexture);
            GUI.color = acid;
            GUI.DrawTexture(new Rect(toast.x, toast.y, 5, toast.height), whiteTexture);
            GUI.color = Color.white;
            GUI.Label(new Rect(toast.x + 18, toast.y + 10, toast.width - 30, 30), studioToast, smallStyle);
        }
    }

    private void DrawInternetStudioHubInteractables()
    {
        var blocked = phoneOpen || storeOpen || cityMapOpen;
        var keybed = InternetStudioSourceToGuiRect(new Rect(650f, 570f,
            280f, 52f));

        if (!blocked)
        {
            UseHandCursor(keybed);
            DrawWorldHotspot(keybed,
                SettingsText("MIDI 键盘", "MIDI KEYBOARD"),
                SettingsText("点击琴键 · 每个键都有音高",
                    "CLICK A KEY · EACH KEY HAS ITS OWN PITCH"));

            var pointer = Event.current.mousePosition;
            var hoveredSemitone = keybed.Contains(pointer)
                ? InternetPianoSemitoneAt(keybed, pointer)
                : -1;
            var highlightedSemitone = Time.unscaledTime < internetPianoKeyFlashUntil
                ? internetPianoLastSemitone : hoveredSemitone;
            if (highlightedSemitone >= 0 &&
                TryGetInternetPianoKeyRect(keybed, highlightedSemitone,
                    out var keyRect, out var blackKey))
            {
                var accentColor = blackKey ? beatRose : beatIce;
                var alpha = highlightedSemitone == internetPianoLastSemitone &&
                            Time.unscaledTime < internetPianoKeyFlashUntil
                    ? .46f : .20f;
                GUI.color = new Color(accentColor.r, accentColor.g,
                    accentColor.b, alpha);
                GUI.DrawTexture(keyRect, whiteTexture);
                GUI.color = Color.white;
            }

            if (Event.current.type == EventType.MouseDown &&
                Event.current.button == 0 && hoveredSemitone >= 0)
            {
                PlayInternetPianoKey(hoveredSemitone);
                Event.current.Use();
            }
        }

        if (!string.IsNullOrEmpty(studioToast) &&
            Time.unscaledTime < studioToastUntil && !phoneOpen && !storeOpen)
        {
            var toast = new Rect(330f, 650f, 520f, 48f);
            GUI.color = new Color(.035f, .025f, .052f, .94f);
            GUI.DrawTexture(toast, whiteTexture);
            GUI.color = beatIce;
            GUI.DrawTexture(new Rect(toast.x, toast.y, 5f, toast.height),
                whiteTexture);
            GUI.color = Color.white;
            GUI.Label(new Rect(toast.x + 18f, toast.y + 10f,
                toast.width - 30f, 30f), studioToast, smallStyle);
        }
    }

    private int InternetPianoSemitoneAt(Rect keybed, Vector2 pointer)
    {
        var whiteWidth = keybed.width / InternetPianoWhiteSemitones.Length;
        for (var index = 0; index < InternetPianoWhiteSemitones.Length - 1;
             index++)
        {
            if (InternetPianoWhiteSemitones[index + 1] -
                InternetPianoWhiteSemitones[index] != 2)
                continue;
            var blackRect = new Rect(keybed.x + (index + 1) * whiteWidth -
                                     whiteWidth * .28f,
                keybed.y, whiteWidth * .56f, keybed.height * .62f);
            if (blackRect.Contains(pointer))
                return InternetPianoWhiteSemitones[index] + 1;
        }

        var whiteIndex = Mathf.Clamp(Mathf.FloorToInt(
            (pointer.x - keybed.x) / whiteWidth), 0,
            InternetPianoWhiteSemitones.Length - 1);
        return InternetPianoWhiteSemitones[whiteIndex];
    }

    private bool TryGetInternetPianoKeyRect(Rect keybed, int semitone,
        out Rect keyRect, out bool blackKey)
    {
        var whiteWidth = keybed.width / InternetPianoWhiteSemitones.Length;
        var whiteIndex = Array.IndexOf(InternetPianoWhiteSemitones, semitone);
        if (whiteIndex >= 0)
        {
            keyRect = new Rect(keybed.x + whiteIndex * whiteWidth + 1f,
                keybed.y + 1f, Mathf.Max(2f, whiteWidth - 2f),
                keybed.height - 2f);
            blackKey = false;
            return true;
        }

        for (var index = 0; index < InternetPianoWhiteSemitones.Length - 1;
             index++)
        {
            if (InternetPianoWhiteSemitones[index] + 1 != semitone ||
                InternetPianoWhiteSemitones[index + 1] -
                InternetPianoWhiteSemitones[index] != 2)
                continue;
            keyRect = new Rect(keybed.x + (index + 1) * whiteWidth -
                               whiteWidth * .28f,
                keybed.y, whiteWidth * .56f, keybed.height * .62f);
            blackKey = true;
            return true;
        }

        keyRect = Rect.zero;
        blackKey = false;
        return false;
    }

    private void PlayInternetPianoKey(int semitone)
    {
        semitone = Mathf.Clamp(semitone, 0, internetPianoKeyClips.Length - 1);
        if (internetPianoKeyClips[semitone] == null)
            internetPianoKeyClips[semitone] = BuildInternetPianoKeyClip(semitone);
        var clip = internetPianoKeyClips[semitone];
        if (clip == null) return;

        if (padSource == null)
        {
            padSource = gameObject.AddComponent<AudioSource>();
            padSource.playOnAwake = false;
            padSource.volume = .82f;
        }
        padSource.enabled = true;
        padSource.mute = false;
        padSource.loop = false;
        padSource.pitch = 1f;
        padSource.spatialBlend = 0f;
        padSource.PlayOneShot(clip, .88f);
        internetPianoLastSemitone = semitone;
        internetPianoKeyFlashUntil = Time.unscaledTime + .20f;
    }

    private AudioClip BuildInternetPianoKeyClip(int semitone)
    {
        const int rate = 44100;
        const float duration = 1.18f;
        var length = Mathf.RoundToInt(rate * duration);
        var data = new float[length];
        var frequency = 261.63f * Mathf.Pow(2f, semitone / 12f);
        for (var sample = 0; sample < length; sample++)
        {
            var time = sample / (float)rate;
            float voice;
            if (HasSampleBank(uprightPianoSamples))
            {
                var body = ReadPitchedInstrumentSample(uprightPianoSamples,
                    uprightPianoSampleFrequencies, frequency, time);
                var brightness = ReadPitchedInstrumentSample(uprightPianoSamples,
                    uprightPianoSampleFrequencies, frequency * 2f, time) * .10f;
                var hammer = Mathf.Sin(2f * Mathf.PI * frequency * 4f * time) *
                             Mathf.Exp(-time * 42f) * .07f;
                voice = body * .96f + brightness + hammer;
            }
            else
            {
                var hammer = Mathf.Sin(2f * Mathf.PI * frequency * 4f * time) *
                             Mathf.Exp(-time * 32f) * .20f;
                voice = ReadWavetable(electricPianoWave, frequency, time) * .82f +
                        ReadWavetable(electricPianoWave, frequency * .5f, time) *
                        .14f + hammer;
            }

            var attack = Mathf.Clamp01(time * 90f);
            var decay = Mathf.Exp(-time * 2.05f);
            var tail = Mathf.Clamp01((duration - time) / .09f);
            data[sample] = Mathf.Clamp(voice * attack * decay * tail * .86f,
                -1f, 1f);
        }

        var clip = AudioClip.Create($"Internet Piano {semitone:00}",
            length, 1, rate, false);
        clip.SetData(data, 0);
        return clip;
    }

    private Rect InternetStudioSourceToGuiRect(Rect source)
    {
        if (internetStudioTexture == null) return source;
        var scale = 1180f / internetStudioTexture.width;
        var top = (760f - internetStudioTexture.height * scale) * .5f +
                  StudioBackgroundShiftY;
        return new Rect(source.x * scale, top + source.y * scale,
            source.width * scale, source.height * scale);
    }

    private void DrawStudioCareerHud()
    {
        var usingFiveScreenPlate = EnsureStudioCareerHudPlateV2();
        // Five independent displays share one baseline so every career value
        // reads at the same hierarchy level.
        var plate = new Rect(10f, 7f, 1098f, 100f);
        // These bounds are calibrated to the five actual CRT wells in the V2
        // plate. The former hand-estimated positions drifted farther left on
        // every module, so the colored separators did not share equal inset
        // margins with their surrounding screens.
        var label = new Rect(96f, 20f, 181f, 62f);
        var street = new Rect(313f, 20f, 148f, 62f);
        var traffic = new Rect(497f, 20f, 146f, 62f);
        var audience = new Rect(680f, 20f, 146f, 62f);
        var funds = new Rect(862f, 20f, 156f, 62f);

        if (usingFiveScreenPlate)
        {
            GUI.color = Color.white;
            GUI.DrawTexture(plate, studioCareerHudPlateTexture,
                ScaleMode.StretchToFill);
        }
        else
        {
            DrawStudioHudModule(label, beatRose);
            DrawStudioHudModule(street, beatRose);
            DrawStudioHudModule(traffic, beatIce);
            DrawStudioHudModule(audience, acid);
            DrawStudioHudModule(funds, beatIce);
        }

        DrawStudioParallelReadout(label, SettingsText("厂牌", "LABEL"),
            CurrentLabelTitle(),
            beatRose, true);
        DrawStudioParallelReadout(street,
            SettingsText("街头声望", "STREET REP"),
            streetReputation.ToString("000"), beatRose, false);
        DrawStudioParallelReadout(traffic,
            SettingsText("互联网流量", "NET TRAFFIC"),
            FormatStudioHudCount(internetTraffic), beatIce, false);
        DrawStudioParallelReadout(audience, SettingsText("粉丝", "FANS"),
            FormatStudioHudCount(fans), acid, false);
        DrawStudioParallelReadout(funds, SettingsText("资金", "FUNDS"),
            $"¥ {cash:N0}",
            beatIce, false);

        GUI.Label(label, new GUIContent("", SettingsText(
            "厂牌头衔随发行和受众成长。",
            "Your label title grows with releases and audience.")), GUIStyle.none);
        GUI.Label(street, new GUIContent("", SettingsText(
            "发行作品和赢下 Diss 战会提高街头声望。",
            "Releases and diss-battle wins raise street reputation.")), GUIStyle.none);
        GUI.Label(traffic, new GUIContent("", SettingsText(
            "互联网流量累计发行播放和线上事件曝光。",
            "Internet traffic accumulates plays and online-event reach.")), GUIStyle.none);
        GUI.Label(audience, new GUIContent("", SettingsText(
            "粉丝是会持续关注厂牌的核心受众。",
            "Fans are the label's returning core audience.")), GUIStyle.none);
        GUI.Label(funds, new GUIContent("", SettingsText(
            "发行、演出和合作带来资金，商店与事件会消耗资金。",
            "Releases, shows and collaborations earn funds; stores and events spend them.")), GUIStyle.none);

        DrawCareerCityMapLauncher();
    }

    private bool EnsureStudioCareerHudPlateV2()
    {
        if (studioCareerHudPlateTexture != null &&
            string.Equals(studioCareerHudPlateTexture.name,
                "StudioCareerHudPlateV2", StringComparison.Ordinal))
            return true;

        var fiveScreenPlate =
            Resources.Load<Texture2D>("UI/StudioCareerHudPlateV2");
        if (fiveScreenPlate == null)
            return false;

        fiveScreenPlate.filterMode = FilterMode.Point;
        fiveScreenPlate.wrapMode = TextureWrapMode.Clamp;
        studioCareerHudPlateTexture = fiveScreenPlate;
        return true;
    }

    private void DrawStudioParallelReadout(Rect rect, string heading,
        string value, Color valueColor, bool wideValue)
    {
        var headingStyle = new GUIStyle(GUI.skin.label)
        {
            font = phoneNavStyle.font,
            alignment = TextAnchor.MiddleCenter,
            clipping = TextClipping.Clip,
            wordWrap = false,
            fontSize = 12,
            fontStyle = FontStyle.Bold,
            padding = new RectOffset(0, 0, 0, 0),
            margin = new RectOffset(0, 0, 0, 0),
            contentOffset = Vector2.zero
        };
        var valueStyle = new GUIStyle(phoneContactNameStyle)
        {
            alignment = TextAnchor.MiddleCenter,
            clipping = TextClipping.Clip,
            wordWrap = false,
            fontSize = wideValue ? 15 : 20
        };
        var headingColor = new Color(.68f, .73f, .80f);
        DrawPinnedLabel(new Rect(rect.x + 6f, rect.y + 3f,
            rect.width - 12f, 18f), heading, headingStyle, headingColor);
        GUI.color = new Color(valueColor.r, valueColor.g, valueColor.b, .42f);
        GUI.DrawTexture(new Rect(rect.x + 8f, rect.y + 22f,
            rect.width - 16f, 1f), whiteTexture);
        GUI.color = Color.white;
        DrawPinnedLabel(new Rect(rect.x + 5f, rect.y + 25f,
            rect.width - 10f, 28f), value, valueStyle, valueColor);
    }

    private void DrawCareerCityMapLauncher()
    {
        var button = new Rect(1037f, 20f, 64f, 61f);
        var blocked = phoneOpen || storeOpen || notebookOpen ||
                      microphoneInspectOpen || cityMapOpen;
        var hovered = !blocked && button.Contains(Event.current.mousePosition);

        if (careerMapLauncherIconTexture == null)
            careerMapLauncherIconTexture =
                Resources.Load<Texture2D>("UI/CareerMapLauncherIcon");
        if (careerMapLauncherIconTexture != null)
        {
            careerMapLauncherIconTexture.filterMode = FilterMode.Point;
            careerMapLauncherIconTexture.wrapMode = TextureWrapMode.Clamp;
            GUI.color = hovered ? Color.white : new Color(.86f, .88f, .96f, .96f);
            GUI.DrawTexture(new Rect(button.x + 3f, button.y + 5f,
                    button.width - 6f, button.height - 10f),
                careerMapLauncherIconTexture, ScaleMode.ScaleToFit, true);
        }
        else
        {
            var iconStyle = new GUIStyle(phoneNavStyle)
            {
                alignment = TextAnchor.MiddleCenter,
                fontSize = 12,
                fontStyle = FontStyle.Bold
            };
            iconStyle.normal.textColor = hovered ? beatIce : beatLavender;
            GUI.Label(button, "MAP", iconStyle);
        }
        GUI.color = Color.white;

        var wasEnabled = GUI.enabled;
        GUI.enabled = wasEnabled && !blocked;
        UseHandCursor(button);
        if (GUI.Button(button, new GUIContent("", SettingsText(
                "城市地图｜查看厂牌可以进入的区域。",
                "City map | View the districts your label can enter.")), GUIStyle.none))
        {
            cityMapOpen = true;
            cityMapMessage = internetStudioActive
                ? SettingsText("当前据点：互联网录音室",
                    "CURRENT BASE: INTERNET STUDIO")
                : SettingsText("当前据点：地下录音室",
                    "CURRENT BASE: UNDERGROUND STUDIO");
        }
        GUI.enabled = wasEnabled;
    }

    private void DrawCareerCityMap()
    {
        // The editor can import this large texture after the live demo object
        // has already survived a domain reload. Retry here so the map appears
        // immediately without requiring the player to restart Play Mode.
        if (careerCityMapTexture == null)
        {
            careerCityMapTexture = Resources.Load<Texture2D>("UI/CareerCityMap");
            if (careerCityMapTexture != null)
            {
                careerCityMapTexture.filterMode = FilterMode.Point;
                careerCityMapTexture.wrapMode = TextureWrapMode.Clamp;
            }
        }

        GUI.enabled = true;
        GUI.color = new Color(.002f, .003f, .012f, .96f);
        GUI.DrawTexture(new Rect(0f, 0f, 1180f, 760f), whiteTexture);

        var mapRect = new Rect(28f, 66f, 1124f, 632f);
        GUI.color = new Color(.22f, .76f, .95f, .22f);
        GUI.DrawTexture(new Rect(mapRect.x - 3f, mapRect.y - 3f,
            mapRect.width + 6f, mapRect.height + 6f), whiteTexture);
        GUI.color = Color.white;
        if (careerCityMapTexture != null)
            GUI.DrawTexture(mapRect, careerCityMapTexture,
                ScaleMode.ScaleToFit, true);
        else
        {
            GUI.color = new Color(.02f, .025f, .055f, 1f);
            GUI.DrawTexture(mapRect, whiteTexture);
        }

        var internetUnlocked = IsInternetDistrictUnlocked();
        if (careerCityLockMaskTexture == null ||
            careerCityLockMaskInternetUnlocked != internetUnlocked)
        {
            if (careerCityLockMaskTexture != null)
                Destroy(careerCityLockMaskTexture);
            careerCityLockMaskTexture = BuildCareerCityLockMask(internetUnlocked);
            careerCityLockMaskInternetUnlocked = internetUnlocked;
        }
        GUI.color = Color.white;
        GUI.DrawTexture(mapRect, careerCityLockMaskTexture,
            ScaleMode.StretchToFill, true);

        GUI.color = new Color(.006f, .006f, .016f, .88f);
        GUI.DrawTexture(new Rect(0f, 0f, 1180f, 64f), whiteTexture);
        GUI.color = beatIce;
        GUI.DrawTexture(new Rect(28f, 61f, 1124f, 3f), whiteTexture);
        GUI.color = Color.white;

        var title = new GUIStyle(titleStyle)
        {
            alignment = TextAnchor.MiddleLeft,
            fontSize = 25,
            fontStyle = FontStyle.Bold
        };
        title.normal.textColor = beatIce;
        GUI.Label(new Rect(38f, 10f, 570f, 44f),
            SettingsText("UNDERGO // 城市地图", "UNDERGO // CITY MAP"), title);

        var downtown = MapRelativeRect(mapRect, .08f, .05f, .36f, .42f);
        var internet = MapRelativeRect(mapRect, .55f, .04f, .36f, .43f);
        var studio = MapRelativeRect(mapRect, .08f, .52f, .40f, .39f);
        var industrial = MapRelativeRect(mapRect, .54f, .51f, .38f, .40f);

        DrawLockedMapDistrict(downtown,
            SettingsText("市中心", "DOWNTOWN"),
            SettingsText("未解锁 · 需要更多粉丝", "LOCKED · REQUIRES MORE FANS"));
        if (internetUnlocked)
            DrawUnlockedInternetDistrict(internet);
        else
            DrawLockedMapDistrict(internet,
                SettingsText("互联网流量区", "INTERNET DISTRICT"),
                SettingsText(
                    $"需要互联网流量 {InternetDistrictTrafficRequirement:N0} · 当前 {internetTraffic:N0}",
                    $"REQUIRES {InternetDistrictTrafficRequirement:N0} NET TRAFFIC · CURRENT {internetTraffic:N0}"));
        DrawLockedMapDistrict(industrial,
            SettingsText("工业区", "INDUSTRIAL ZONE"),
            SettingsText("未解锁 · 需要街头声望", "LOCKED · REQUIRES STREET CRED"));
        DrawUnlockedStudioDistrict(studio);

        // Keep the close control clear of the global settings button in the
        // upper-right corner; their hit areas must never overlap.
        var closeRect = new Rect(1048f, 12f, 48f, 40f);
        var closeStyle = new GUIStyle(buttonStyle)
        {
            alignment = TextAnchor.MiddleCenter,
            fontSize = 18
        };
        if (GUI.Button(closeRect, "×", closeStyle))
            cityMapOpen = false;

        GUI.color = new Color(.004f, .005f, .016f, .93f);
        GUI.DrawTexture(new Rect(170f, 704f, 840f, 38f), whiteTexture);
        GUI.color = beatIce;
        GUI.DrawTexture(new Rect(170f, 704f, 4f, 38f), whiteTexture);
        GUI.color = Color.white;
        GUI.Label(new Rect(187f, 711f, 806f, 25f), cityMapMessage,
            beatHardwareSmallLabelStyle);
    }

    private static Rect MapRelativeRect(Rect mapRect, float x, float y,
        float width, float height)
    {
        return new Rect(mapRect.x + mapRect.width * x,
            mapRect.y + mapRect.height * y,
            mapRect.width * width, mapRect.height * height);
    }

    private static Texture2D BuildCareerCityLockMask(bool internetUnlocked)
    {
        const int width = 256;
        const int height = 144;
        var texture = new Texture2D(width, height, TextureFormat.RGBA32, false)
        {
            name = "Career City Locked District Mask",
            filterMode = FilterMode.Bilinear,
            wrapMode = TextureWrapMode.Clamp
        };
        var pixels = new Color32[width * height];
        var downtown = new[]
        {
            new Vector2(0f, .03f), new Vector2(.41f, .03f),
            new Vector2(.48f, .31f), new Vector2(.45f, .56f),
            new Vector2(.08f, .64f), new Vector2(0f, .56f)
        };
        var internet = new[]
        {
            new Vector2(.48f, 0f), new Vector2(1f, 0f),
            new Vector2(1f, .56f), new Vector2(.91f, .61f),
            new Vector2(.54f, .52f), new Vector2(.45f, .31f)
        };
        var industrial = new[]
        {
            new Vector2(.53f, .49f), new Vector2(.91f, .48f),
            new Vector2(1f, .56f), new Vector2(1f, 1f),
            new Vector2(.48f, 1f), new Vector2(.44f, .69f)
        };

        for (var y = 0; y < height; y++)
        for (var x = 0; x < width; x++)
        {
            // Texture pixels start at the bottom, while map coordinates below
            // are authored from the visible top edge.
            var point = new Vector2(x / (float)(width - 1),
                1f - y / (float)(height - 1));
            var locked = PointInsideMapPolygon(point, downtown) ||
                         !internetUnlocked && PointInsideMapPolygon(point, internet) ||
                         PointInsideMapPolygon(point, industrial);
            pixels[y * width + x] = locked
                ? new Color32(1, 3, 12, 158)
                : new Color32(0, 0, 0, 0);
        }
        texture.SetPixels32(pixels);
        texture.Apply(false, false);
        return texture;
    }

    private static bool PointInsideMapPolygon(Vector2 point, Vector2[] polygon)
    {
        var inside = false;
        for (int current = 0, previous = polygon.Length - 1;
             current < polygon.Length; previous = current++)
        {
            var a = polygon[current];
            var b = polygon[previous];
            if ((a.y > point.y) == (b.y > point.y)) continue;
            var edgeX = (b.x - a.x) * (point.y - a.y) /
                        (b.y - a.y) + a.x;
            if (point.x < edgeX) inside = !inside;
        }
        return inside;
    }

    private void DrawLockedMapDistrict(Rect hotspot, string district,
        string requirement)
    {
        var hovered = hotspot.Contains(Event.current.mousePosition);
        var stateRect = new Rect(hotspot.center.x - 92f,
            hotspot.yMax - 34f, 184f, 24f);
        var stateStyle = new GUIStyle(phoneNavStyle)
        {
            alignment = TextAnchor.MiddleCenter,
            fontSize = 12,
            fontStyle = FontStyle.Bold
        };
        stateStyle.normal.textColor = hovered ? warning : beatLavender;
        GUI.Label(stateRect, SettingsText("未解锁", "LOCKED"), stateStyle);

        UseHandCursor(hotspot);
        if (GUI.Button(hotspot, GUIContent.none, GUIStyle.none))
            cityMapMessage = requirement;
    }

    private void DrawUnlockedStudioDistrict(Rect hotspot)
    {
        var hovered = hotspot.Contains(Event.current.mousePosition);
        var stateRect = new Rect(hotspot.center.x - 110f,
            hotspot.yMax - 34f, 220f, 24f);
        var stateStyle = new GUIStyle(phoneNavStyle)
        {
            alignment = TextAnchor.MiddleCenter,
            fontSize = 12,
            fontStyle = FontStyle.Bold
        };
        stateStyle.normal.textColor = hovered ? Color.white : beatIce;
        GUI.Label(stateRect,
            internetStudioActive
                ? SettingsText("已解锁 · 地下录音室", "UNLOCKED · UNDERGROUND STUDIO")
                : SettingsText("当前据点 · 已解锁", "CURRENT BASE · UNLOCKED"),
            stateStyle);

        UseHandCursor(hotspot);
        if (GUI.Button(hotspot, GUIContent.none, GUIStyle.none))
        {
            internetStudioActive = false;
            cityMapOpen = false;
            studioToast = SettingsText("已返回地下录音室",
                "RETURNED TO UNDERGROUND STUDIO");
            studioToastUntil = Time.unscaledTime + 2.4f;
        }
    }

    private bool IsInternetDistrictUnlocked()
    {
        return internetTraffic >= InternetDistrictTrafficRequirement;
    }

    private void DrawUnlockedInternetDistrict(Rect hotspot)
    {
        var hovered = hotspot.Contains(Event.current.mousePosition);
        var stateRect = new Rect(hotspot.center.x - 116f,
            hotspot.yMax - 34f, 232f, 24f);
        var stateStyle = new GUIStyle(phoneNavStyle)
        {
            alignment = TextAnchor.MiddleCenter,
            fontSize = 12,
            fontStyle = FontStyle.Bold
        };
        stateStyle.normal.textColor = hovered ? Color.white : acid;
        GUI.Label(stateRect,
            internetStudioActive
                ? SettingsText("当前据点 · 互联网录音室",
                    "CURRENT BASE · INTERNET STUDIO")
                : SettingsText("已解锁 · 点击进入", "UNLOCKED · ENTER"),
            stateStyle);

        UseHandCursor(hotspot);
        if (!GUI.Button(hotspot, GUIContent.none, GUIStyle.none)) return;
        internetStudioActive = true;
        cityMapOpen = false;
        studioToast = SettingsText(
            "互联网录音室已接入 · 点击 MIDI 键盘可以演奏",
            "INTERNET STUDIO ONLINE · CLICK THE MIDI KEYS TO PLAY");
        studioToastUntil = Time.unscaledTime + 3.2f;
    }

    private void DrawStudioHudModule(Rect rect, Color accentColor)
    {
        GUI.color = new Color(0f, 0f, 0f, .76f);
        GUI.DrawTexture(new Rect(rect.x + 4f, rect.y + 5f,
            rect.width, rect.height), whiteTexture);
        GUI.color = new Color(.19f, .13f, .27f, .96f);
        GUI.DrawTexture(rect, whiteTexture);
        GUI.color = new Color(.012f, .014f, .027f, .97f);
        GUI.DrawTexture(new Rect(rect.x + 3f, rect.y + 3f,
            rect.width - 6f, rect.height - 6f), whiteTexture);
        GUI.color = new Color(accentColor.r, accentColor.g, accentColor.b, .86f);
        GUI.DrawTexture(new Rect(rect.x + 7f, rect.y + 6f, 3f,
            rect.height - 12f), whiteTexture);
        GUI.DrawTexture(new Rect(rect.x + 12f, rect.y + 6f,
            rect.width - 19f, 1f), whiteTexture);
        GUI.color = Color.white;
    }

    private void DrawStudioIdentityGoal(Rect rect)
    {
        var signals = new Rect(rect.x + 239f, rect.y + 4f,
            rect.width - 249f, rect.height - 8f);
        GUI.color = new Color(.22f, .58f, .67f, .34f);
        GUI.DrawTexture(new Rect(signals.x - 6f, signals.y + 2f,
            1f, signals.height - 4f), whiteTexture);
        GUI.color = Color.white;

        DrawStudioCareerSignal(
            new Rect(signals.x, signals.y, signals.width, 25f),
            SettingsText("街头声望", "STREET REP"),
            streetReputation.ToString("000"),
            Mathf.InverseLerp(0f, 100f, streetReputation), beatRose);
        DrawStudioCareerSignal(
            new Rect(signals.x, signals.y + 27f, signals.width, 25f),
            SettingsText("互联网流量", "NET TRAFFIC"),
            FormatStudioHudCount(internetTraffic),
            Mathf.Clamp01(Mathf.Log10(internetTraffic + 1f) / 5f), beatIce);
    }

    private void DrawStudioCareerSignal(Rect rect, string label, string value,
        float progress, Color accentColor)
    {
        var labelStyle = new GUIStyle(phoneNavStyle)
        {
            alignment = TextAnchor.MiddleLeft,
            clipping = TextClipping.Clip,
            fontSize = UsesEnglishContent() ? 9 : 11
        };
        var valueStyle = new GUIStyle(phoneContactNameStyle)
        {
            alignment = TextAnchor.MiddleRight,
            clipping = TextClipping.Clip,
            fontSize = 14
        };
        labelStyle.normal.textColor = new Color(.62f, .68f, .76f);
        valueStyle.normal.textColor = accentColor;
        GUI.Label(new Rect(rect.x, rect.y, rect.width - 64f, 17f),
            label, labelStyle);
        GUI.Label(new Rect(rect.xMax - 66f, rect.y, 66f, 17f),
            value, valueStyle);
        DrawStudioCompactGoalBar(new Rect(rect.x, rect.y + 19f,
            rect.width, 3f), progress, accentColor);
    }

    private void DrawStudioFundsAndGoal(Rect rect)
    {
        var valueStyle = new GUIStyle(phoneContactNameStyle)
        {
            fontSize = 20,
            alignment = TextAnchor.MiddleCenter,
            normal = { textColor = beatIce }
        };
        GUI.Label(new Rect(rect.x + 8f, rect.y + 3f, rect.width - 16f, 14f),
            SettingsText("厂牌资金", "LABEL FUNDS"), phoneNavStyle);
        GUI.Label(new Rect(rect.x + 8f, rect.y + 16f, rect.width - 16f, 25f),
            $"¥ {cash:N0}", valueStyle);
        var runwayStyle = new GUIStyle(phoneNavStyle)
        {
            alignment = TextAnchor.MiddleCenter,
            fontSize = 11
        };
        runwayStyle.normal.textColor = daysLeft <= 2 ? warning : beatLavender;
        GUI.Label(new Rect(rect.x + 8f, rect.y + 42f,
                rect.width - 16f, 15f),
            SettingsText($"交租倒计时  {daysLeft} 天",
                $"RENT DUE  {daysLeft} DAYS"), runwayStyle);
        GUI.color = Color.white;
    }

    private void DrawStudioAudienceAndChart(Rect rect)
    {
        var fanStyle = new GUIStyle(phoneContactNameStyle)
        {
            fontSize = 20,
            alignment = TextAnchor.MiddleCenter,
            padding = new RectOffset(0, 0, 0, 0)
        };
        GUI.Label(new Rect(rect.x + 8f, rect.y + 3f,
            rect.width - 16f, 14f), SettingsText("粉丝", "FANS"), phoneNavStyle);
        DrawPinnedLabel(new Rect(rect.x + 8f, rect.y + 16f,
            rect.width - 16f, 23f), FormatStudioHudCount(fans), fanStyle, acid);
        var chartStyle = new GUIStyle(phoneNavStyle)
        {
            alignment = TextAnchor.MiddleCenter,
            fontSize = 11
        };
        chartStyle.normal.textColor = undergroundChartRank > 0
            ? beatRose
            : new Color(.45f, .48f, .58f);
        GUI.Label(new Rect(rect.x + 8f, rect.y + 42f,
                rect.width - 16f, 15f),
            undergroundChartRank > 0
                ? SettingsText($"地下榜  #{undergroundChartRank:00}",
                    $"UG CHART  #{undergroundChartRank:00}")
                : SettingsText("地下榜  --", "UG CHART  --"), chartStyle);
        GUI.color = Color.white;
    }

    private static string FormatStudioHudCount(int value)
    {
        if (value >= 1000000)
            return $"{value / 1000000f:0.0}M";
        if (value >= 1000)
            return $"{value / 1000f:0.0}K";
        return Mathf.Max(0, value).ToString("N0");
    }

    private void DrawStudioCompactGoalBar(Rect rect, float progress, Color accentColor)
    {
        GUI.color = new Color(.07f, .065f, .10f, .96f);
        GUI.DrawTexture(rect, whiteTexture);
        GUI.color = accentColor;
        GUI.DrawTexture(new Rect(rect.x, rect.y,
            rect.width * Mathf.Clamp01(progress), rect.height), whiteTexture);
        GUI.color = Color.white;
    }

    private string ObjectiveTitle(int objective)
    {
        if (objective == 0)
        {
            var tier = labelObjectiveTiers[0];
            if (tier >= IncomeObjectiveTargets.Length)
                return SettingsText("资金链稳定", "CASHFLOW SECURED");
            return SettingsText($"累计发行收入 ¥{IncomeObjectiveTargets[tier]:N0}",
                $"EARN ¥{IncomeObjectiveTargets[tier]:N0} FROM RELEASES");
        }
        if (objective == 1)
        {
            var tier = labelObjectiveTiers[1];
            if (tier >= ChartObjectiveTargets.Length)
                return SettingsText("登顶地下榜", "TOP THE UNDERGROUND 50");
            var target = ChartObjectiveTargets[tier];
            return target == 50
                ? SettingsText("进入地下 TOP 50", "ENTER THE UNDERGROUND TOP 50")
                : SettingsText($"排行榜升至 #{target}", $"REACH CHART #{target}");
        }
        var qualityTier = labelObjectiveTiers[2];
        if (qualityTier >= QualityObjectiveTargets.Length)
            return SettingsText("完成代表作", "MAKE A CLASSIC");
        return SettingsText($"发行综合分 {QualityObjectiveTargets[qualityTier]}+ 的歌",
            $"RELEASE A {QualityObjectiveTargets[qualityTier]}+ TRACK");
    }

    private string ObjectiveProgressText(int objective)
    {
        if (objective == 0)
        {
            var tier = labelObjectiveTiers[0];
            if (tier >= IncomeObjectiveTargets.Length) return "COMPLETE";
            return $"¥{Mathf.Min(cumulativeReleaseIncome, IncomeObjectiveTargets[tier]):N0} / " +
                   $"¥{IncomeObjectiveTargets[tier]:N0}";
        }
        if (objective == 1)
        {
            var tier = labelObjectiveTiers[1];
            if (tier >= ChartObjectiveTargets.Length) return "#01 / #01";
            return undergroundChartRank > 0
                ? $"#{undergroundChartRank:00}  →  #{ChartObjectiveTargets[tier]:00}"
                : SettingsText("当前：未上榜", "CURRENT: UNRANKED");
        }
        var qualityTier = labelObjectiveTiers[2];
        if (qualityTier >= QualityObjectiveTargets.Length) return "COMPLETE";
        return $"BEST {bestReleaseRating:000} / {QualityObjectiveTargets[qualityTier]:000}";
    }

    private float ObjectiveProgress01(int objective)
    {
        if (objective == 0)
        {
            var tier = labelObjectiveTiers[0];
            return tier >= IncomeObjectiveTargets.Length ? 1f :
                Mathf.Clamp01(cumulativeReleaseIncome /
                              (float)IncomeObjectiveTargets[tier]);
        }
        if (objective == 1)
        {
            var tier = labelObjectiveTiers[1];
            if (tier >= ChartObjectiveTargets.Length) return 1f;
            if (undergroundChartRank <= 0) return Mathf.Clamp01(releaseCount / 2f) * .28f;
            var target = ChartObjectiveTargets[tier];
            if (target == 50) return 1f;
            return Mathf.Clamp01((51f - undergroundChartRank) / (51f - target));
        }
        var qualityTier = labelObjectiveTiers[2];
        return qualityTier >= QualityObjectiveTargets.Length ? 1f :
            Mathf.Clamp01(bestReleaseRating /
                          (float)QualityObjectiveTargets[qualityTier]);
    }

    private string ObjectiveRewardText(int objective)
    {
        if (objective == 0)
        {
            var tier = labelObjectiveTiers[0];
            return tier >= IncomeObjectiveCashRewards.Length ? "CLEARED" :
                $"+¥{IncomeObjectiveCashRewards[tier]}";
        }
        if (objective == 1)
        {
            var tier = labelObjectiveTiers[1];
            return tier >= ChartObjectiveFanRewards.Length ? "CLEARED" :
                $"+{ChartObjectiveFanRewards[tier]} FANS";
        }
        var qualityTier = labelObjectiveTiers[2];
        return qualityTier >= QualityObjectiveCashRewards.Length ? "CLEARED" :
            $"+¥{QualityObjectiveCashRewards[qualityTier]}";
    }

    private string CurrentLabelTitle()
    {
        if (plays <= 0)
            return SettingsText("无名厂牌", "NO-NAME LABEL");
        if (fans < 25)
            return SettingsText("地下新声", "BASEMENT VOICE");
        if (fans < 100)
            return SettingsText("街区热议", "BLOCK BUZZ");
        if (fans < 500)
            return SettingsText("地下势力", "UNDERGROUND FORCE");
        if (fans < 2000)
            return SettingsText("独立帝国", "INDIE EMPIRE");
        return SettingsText("地下传奇", "UNDERGROUND LEGEND");
    }

    private int NextLabelTitleFanRequirement()
    {
        if (plays <= 0) return 0;
        if (fans < 25) return 25;
        if (fans < 100) return 100;
        if (fans < 500) return 500;
        if (fans < 2000) return 2000;
        return 0;
    }

    private void DrawEmbeddedBeatDeskHotspot()
    {
        // 只让磁带机右下角那颗真实粉色播放键响应，不再移动整块设备。
        var playButton = new Rect(830, 312 + StudioBackgroundShiftY, 42, 42);
        var hovered = UseHandCursor(playButton);
        var pressed = hovered && Input.GetMouseButton(0) && !beatDeskLaunching;

        if (recordingDeskTexture != null && (pressed || beatDeskLaunching))
            DrawPressedStudioControl(playButton, StudioGuiToSourceRect(playButton));

        GUI.color = Color.white;
        GUI.enabled = !beatDeskLaunching;
        if (GUI.Button(playButton,
                new GUIContent("", "粉色播放键｜点击进入自由编曲。"), GUIStyle.none))
            StartCoroutine(EnterBeatDeskFromButton());
        GUI.enabled = true;
    }

    private IEnumerator EnterBeatDeskFromButton()
    {
        if (beatDeskLaunching) yield break;
        beatDeskLaunching = true;
        status = SettingsText("磁带机启动中……", "STARTING TAPE MACHINE...");
        yield return new WaitForSecondsRealtime(.18f);
        beatDeskLaunching = false;
        EnterBeatWorkspace(false);
    }

    private void DrawStudioMixerPads()
    {
        var padMap = new[] { 0, 1, 2, 3, 0, 2, 1, 3, 0, 2, 1, 3, bassTrackUnlocked ? 4 : 0 };
        for (var i = 0; i < studioPadSourceRects.Length; i++)
        {
            var track = padMap[i];
            var sourcePad = studioPadSourceRects[i];
            var pad = StudioSourceToGuiRect(sourcePad);
            var hovered = UseHandCursor(pad);
            var pressed = hovered && Input.GetMouseButton(0);
            var active = Time.unscaledTime < studioPadActiveUntil[i];

            // 直接重绘原图中的这颗按钮，保留每一颗各自的透视、磨损和边缘。
            if (recordingDeskTexture != null && (pressed || active))
                DrawPressedStudioControl(pad, sourcePad);
            GUI.color = Color.white;
            if (hovered && Event.current.type == EventType.MouseDown && Event.current.button == 0)
            {
                PlayStudioPad(track, i);
                Event.current.Use();
            }
        }
    }

    private void DrawPressedStudioControl(Rect control, Rect sourceControl)
    {
        var uv = new Rect(
            sourceControl.x / recordingDeskTexture.width,
            1f - (sourceControl.y + sourceControl.height) / recordingDeskTexture.height,
            sourceControl.width / recordingDeskTexture.width,
            sourceControl.height / recordingDeskTexture.height);

        GUI.BeginGroup(control);
        GUI.color = new Color(.015f, .01f, .025f, .82f);
        GUI.DrawTexture(new Rect(0f, 0f, control.width, control.height), whiteTexture);

        // 向下移动原按钮本身，并利用 Group 裁切底边，形成沉入面板的感觉。
        GUI.color = new Color(.74f, .72f, .78f);
        GUI.DrawTextureWithTexCoords(new Rect(0f, 2f, control.width, control.height),
            recordingDeskTexture, uv);
        GUI.color = new Color(.01f, .006f, .018f, .52f);
        GUI.DrawTexture(new Rect(1f, 0f, control.width - 2f, 3f), whiteTexture);
        GUI.color = Color.white;
        GUI.EndGroup();
    }

    private Rect StudioSourceToGuiRect(Rect source)
    {
        if (recordingDeskTexture == null) return source;
        var scale = 1180f / recordingDeskTexture.width;
        var top = (760f - recordingDeskTexture.height * scale) * .5f +
                  StudioBackgroundShiftY;
        return new Rect(source.x * scale, top + source.y * scale, source.width * scale, source.height * scale);
    }

    private Rect StudioGuiToSourceRect(Rect gui)
    {
        if (recordingDeskTexture == null) return gui;
        var scale = 1180f / recordingDeskTexture.width;
        var top = (760f - recordingDeskTexture.height * scale) * .5f +
                  StudioBackgroundShiftY;
        return new Rect(gui.x / scale, (gui.y - top) / scale,
            gui.width / scale, gui.height / scale);
    }

    private bool DrawHubLauncher(Rect rect, int iconRow, string tooltip)
    {
        var hovered = GUI.enabled && UseHandCursor(rect);
        var pressed = hovered && Input.GetMouseButton(0);
        var drawRect = rect;
        if (pressed)
        {
            drawRect.y += 2f;
            drawRect.height -= 2f;
        }

        if (hubLauncherIcons != null)
        {
            var frame = hovered ? 1 : 0;
            var rowY = iconRow == 0 ? .5f : 0f;
            GUI.color = GUI.enabled
                ? (pressed ? new Color(.82f, .82f, .88f) : Color.white)
                : new Color(.4f, .4f, .46f, .7f);
            GUI.DrawTextureWithTexCoords(drawRect, hubLauncherIcons,
                new Rect(frame * .5f, rowY, .5f, .5f));
            GUI.color = Color.white;
        }

        return GUI.Button(rect, new GUIContent("", tooltip), GUIStyle.none);
    }

    private bool UseHandCursor(Rect rect)
    {
        if (!rect.Contains(Event.current.mousePosition)) return false;
        if (handCursorTexture != null)
            Cursor.SetCursor(handCursorTexture, new Vector2(4f, 1f), CursorMode.Auto);
        return true;
    }

    private static Texture2D BuildPixelHandCursor()
    {
        var cursor = new Texture2D(16, 16, TextureFormat.RGBA32, false)
        {
            name = "Studio Pixel Hand Cursor",
            filterMode = FilterMode.Point,
            wrapMode = TextureWrapMode.Clamp
        };
        var pixels = new Color32[16 * 16];
        var shape = new[]
        {
            "....XX..........",
            "...XWWX.........",
            "...XWWX.........",
            "...XWWX.........",
            "...XWWXXXX......",
            "...XWWXWWX......",
            ".XXXWWWWWWXX....",
            "XWWWWWWWWWWX....",
            "XWWWWWWWWWWX....",
            ".XWWWWWWWWWX....",
            ".XWWWWWWWWWX....",
            "..XWWWWWWWWX....",
            "..XWWWWWWWWX....",
            "...XXXXXXXXX....",
            "................",
            "................"
        };
        for (var y = 0; y < shape.Length; y++)
        {
            for (var x = 0; x < shape[y].Length; x++)
            {
                var symbol = shape[y][x];
                pixels[(15 - y) * 16 + x] = symbol == 'X'
                    ? new Color32(20, 12, 28, 255)
                    : symbol == 'W' ? new Color32(245, 238, 255, 255) : new Color32(0, 0, 0, 0);
            }
        }
        cursor.SetPixels32(pixels);
        cursor.Apply(false, false);
        return cursor;
    }

    private static Texture2D BuildStudioLampGlowTexture()
    {
        const int size = 64;
        var texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
        {
            name = "Studio Lamp Pixel Glow",
            filterMode = FilterMode.Point,
            wrapMode = TextureWrapMode.Clamp
        };
        var pixels = new Color32[size * size];
        var center = (size - 1) * .5f;
        for (var y = 0; y < size; y++)
        for (var x = 0; x < size; x++)
        {
            var dx = (x - center) / center;
            var dy = (y - center) / center;
            var distance = Mathf.Sqrt(dx * dx + dy * dy);
            var alpha = Mathf.Pow(Mathf.Clamp01(1f - distance), 2.2f);
            alpha = Mathf.Round(alpha * 12f) / 12f;
            pixels[y * size + x] = new Color32(255, 255, 255,
                (byte)Mathf.RoundToInt(alpha * 255f));
        }
        texture.SetPixels32(pixels);
        texture.Apply(false, false);
        return texture;
    }

    private void PlayStudioPad(int track, int studioPadIndex = -1)
    {
        BuildPadPreviewClips();
        if (padPreviewClips != null && track >= 0 && track < padPreviewClips.Length &&
            padPreviewClips[track] != null)
            padSource.PlayOneShot(padPreviewClips[track], Mathf.Max(.8f, trackVolumes[track]));
        padFlashUntil[track] = Time.unscaledTime + .22f;
        if (studioPadIndex >= 0 && studioPadIndex < studioPadActiveUntil.Length)
            studioPadActiveUntil[studioPadIndex] = Time.unscaledTime + .22f;
        status = SettingsText(
            $"调音台试玩 // {trackNames[track]} · 不接任务也可以先乱按",
            $"MIXER FREE PLAY // {trackNames[track]} · TRY SOUNDS WITHOUT A JOB");
    }

    private void EnterBeatWorkspace(bool officialTask)
    {
        var startsNewSong = stage == Stage.Brief;
        phoneOpen = false;
        freeSessionMode = !officialTask;
        if (startsNewSong && officialTask)
            ResetLyricBuilderSession();
        tutorialRunActive =
            EnableTutorialFlow && officialTask && !firstSongTutorialComplete;
        if (tutorialRunActive)
        {
            tutorialBeatEdited = false;
            tutorialMelodyTabOpened = false;
            tutorialMelodyAdded = false;
            tutorialBeatPreviewed = false;
            tutorialLyricsGenerated = false;
            tutorialTakePreviewed = false;
            tutorialReleaseCommentsAcknowledged = false;
        }
        stage = Stage.Beat;
        ResetRhythmSession();
        ResetBeatBossReactionState();

        // A new song starts from an empty, silent machine. The selected task
        // may choose the kit/BPM, but it must not compose the player's pattern
        // or start playback for them. Returning from Beat to the studio keeps
        // the existing draft because this flag is reset only after release.
        if (beatWorkspaceNeedsFreshStart && !producerCollabActive)
        {
            beatWorkspaceNeedsFreshStart = false;
            if (officialTask)
                beatIndex = ThemeBeatIndex();
            creativeMoodIndex = 0;
            ClearPatternAndMelody();
            ResetMelodyDnaState();
            RebuildBeat(playImmediately: false);
            beatPreviewHitCount = 0;
            beatEvents.Clear();
            beatBossPocket = 0f;
            beatBossFeedback = BuildOpeningBeatGuidance();
            beatBossFeedbackChangedAt = Time.unscaledTime;
            status = SettingsText(
                "鼓机已清空 · 用 J / K / L 试听，准备好后录制",
                "EMPTY DRUM MACHINE · TRY J / K / L, THEN RECORD DRUMS");
            return;
        }

        if (officialTask)
        {
            if (producerCollabActive)
            {
                beatIndex = ProducerCollabBeatIndex;
                ApplyStylePattern(beatIndex);
                if (!ApplyProducerFeatBeat(true))
                    RebuildBeat();
                status = SettingsText(
                    "@808ARCHIVE 合作进行中 · 制作人的 Beat 已从头播放",
                    "@808ARCHIVE COLLAB ACTIVE · PRODUCER BEAT RESTARTED");
            }
            else
                status = SettingsText("Beat 草稿已恢复 · 继续调整，或重新录制鼓点",
                    "BEAT DRAFT RESTORED · KEEP EDITING OR RECORD NEW DRUMS");
        }
        else
        {
            RebuildBeat();
            status = SettingsText("FREE SESSION // 没有甲方，没有必须词，先做点声音",
                "FREE SESSION // NO CLIENT, NO REQUIRED WORDS · MAKE SOME NOISE");
        }
    }

    private void DrawStudioInteractableOutlines(Rect microphone, Rect notebook)
    {
        if (studioInteractableOutlineTexture == null) return;

        var mouse = Event.current.mousePosition;
        var hovering = microphone.Contains(mouse) || notebook.Contains(mouse);
        var pulse = hovering ? .82f + Mathf.Sin(Time.unscaledTime * 7f) * .18f : .58f;
        GUI.color = new Color(1f, 1f, 1f, pulse);
        GUI.DrawTexture(new Rect(0, StudioBackgroundShiftY, 1180, 760),
            studioInteractableOutlineTexture, ScaleMode.ScaleToFit);
        GUI.color = Color.white;
    }

    private void DrawMicrophoneInspection()
    {
        DrawStudioDialogue(
            "旧麦克风",
            "一支旧得不太行的麦克风。\n旋钮有杂音，线也接触不良。\n但它还能录下我们证明自己的一首歌。",
            true);
    }

    private void DrawWorldHotspot(Rect rect, string title, string hint)
    {
        if (!rect.Contains(Event.current.mousePosition)) return;
        GUI.color = new Color(.025f, .018f, .04f, .92f);
        GUI.DrawTexture(new Rect(rect.x, rect.y - 47, 172, 42), whiteTexture);
        GUI.color = Color.white;
        GUI.DrawTexture(new Rect(rect.x, rect.y - 47, 4, 42), whiteTexture);
        GUI.color = Color.white;
        GUI.Label(new Rect(rect.x + 10, rect.y - 43, 158, 20), title, subtitleStyle);
        GUI.Label(new Rect(rect.x + 10, rect.y - 23, 158, 18), hint, smallStyle);
    }

    private void DrawStudioNotebook()
    {
        DrawStudioDialogue(
            "旧歌词本",
            "纸页上挤着好几种完全不同的字迹。\n大部分都被污渍遮住了。\n只看清一句：UNDERGO, LET'S GO.",
            false);
    }

    private void DrawStudioDialogue(string objectName, string text, bool microphoneDialogue)
    {
        const float charactersPerSecond = 18f;
        var elapsed = Mathf.Max(0f, Time.unscaledTime - studioDialogueStartedAt);
        var visibleCount = Mathf.Clamp(Mathf.FloorToInt(elapsed * charactersPerSecond), 0, text.Length);
        var complete = visibleCount >= text.Length;
        var panel = new Rect(58, 566, 1064, 150);
        UpdateStudioDialogueBlip(text, visibleCount);

        GUI.color = new Color(.01f, .008f, .018f, .98f);
        GUI.DrawTexture(panel, whiteTexture);
        GUI.color = Color.white;
        GUI.DrawTexture(new Rect(panel.x, panel.y, panel.width, 4), whiteTexture);
        GUI.DrawTexture(new Rect(panel.x, panel.yMax - 4, panel.width, 4), whiteTexture);
        GUI.DrawTexture(new Rect(panel.x, panel.y, 4, panel.height), whiteTexture);
        GUI.DrawTexture(new Rect(panel.xMax - 4, panel.y, 4, panel.height), whiteTexture);

        GUI.color = new Color(.72f, .70f, .80f);
        GUI.Label(new Rect(panel.x + 28, panel.y + 14, 250, 24), objectName, smallStyle);
        GUI.color = Color.white;
        GUI.Label(new Rect(panel.x + 34, panel.y + 42, panel.width - 72, 88),
            "＊ " + text.Substring(0, visibleCount), bodyStyle);

        if (complete)
        {
            var blink = Mathf.FloorToInt(Time.unscaledTime * 3f) % 2 == 0;
            if (blink)
                GUI.Label(new Rect(panel.xMax - 48, panel.yMax - 38, 22, 24), "▼", subtitleStyle);
        }

        GUI.color = Color.white;
        if (GUI.Button(panel, GUIContent.none, GUIStyle.none))
        {
            if (!complete)
            {
                studioDialogueStartedAt = Time.unscaledTime - text.Length / charactersPerSecond;
                studioDialogueLastVisibleCount = text.Length;
            }
            else if (microphoneDialogue)
            {
                microphoneInspectOpen = false;
            }
            else
            {
                notebookOpen = false;
            }
        }
    }

    private void UpdateStudioDialogueBlip(string text, int visibleCount)
    {
        UpdatePixelDialogueBlip(text, visibleCount,
            ref studioDialogueLastVisibleCount);
    }

    private void UpdatePixelDialogueBlip(string text, int visibleCount,
        ref int lastVisibleCount)
    {
        if (visibleCount <= lastVisibleCount)
        {
            lastVisibleCount = visibleCount;
            return;
        }

        var character = '\0';
        for (var i = lastVisibleCount; i < visibleCount && i < text.Length; i++)
        {
            if (char.IsLetterOrDigit(text[i]))
                character = text[i];
        }
        lastVisibleCount = visibleCount;

        if (character == '\0' || dialogueSource == null || dialogueBlipClip == null)
            return;

        // 轻微的确定性音高变化，让它像像素角色说话，但不会随机尖叫。
        dialogueSource.pitch = .90f + character % 7 * .025f;
        dialogueSource.PlayOneShot(dialogueBlipClip, .42f);
    }

    private static AudioClip BuildDialogueBlipClip()
    {
        const int sampleRate = 22050;
        var sampleCount = Mathf.RoundToInt(sampleRate * .045f);
        var samples = new float[sampleCount];
        const float frequency = 610f;
        var held = 0f;
        for (var i = 0; i < sampleCount; i++)
        {
            if (i % 3 == 0)
            {
                var phase = i * frequency / sampleRate;
                var square = Mathf.Sin(phase * Mathf.PI * 2f) >= 0f ? 1f : -1f;
                var triangle = 1f - 4f * Mathf.Abs(Mathf.Repeat(phase + .25f, 1f) - .5f);
                held = square * .55f + triangle * .45f;
            }

            var progress = i / (float)sampleCount;
            var attack = Mathf.Clamp01(progress / .08f);
            var decay = Mathf.Pow(1f - progress, 2.4f);
            samples[i] = held * attack * decay * .28f;
        }

        var clip = AudioClip.Create("Studio Dialogue Pixel Blip",
            sampleCount, 1, sampleRate, false);
        clip.SetData(samples, 0);
        return clip;
    }

    private static AudioClip BuildPhoneNotificationClip()
    {
        const int sampleRate = 22050;
        var sampleCount = Mathf.RoundToInt(sampleRate * .24f);
        var samples = new float[sampleCount];
        var held = 0f;
        var filtered = 0f;
        for (var i = 0; i < sampleCount; i++)
        {
            var time = i / (float)sampleRate;
            float localTime;
            float frequency;
            if (time < .078f)
            {
                localTime = time;
                frequency = 520f;
            }
            else if (time >= .108f && time < .196f)
            {
                localTime = time - .108f;
                frequency = 660f;
            }
            else
            {
                samples[i] = 0f;
                continue;
            }

            if (i % 2 == 0)
            {
                var phase = localTime * frequency;
                var sine = Mathf.Sin(phase * Mathf.PI * 2f);
                var triangle = 1f - 4f * Mathf.Abs(Mathf.Repeat(phase + .25f, 1f) - .5f);
                held = sine * .72f + triangle * .28f;
            }
            var duration = frequency < 600f ? .078f : .088f;
            var attack = Mathf.Clamp01(localTime / .014f);
            var decay = Mathf.Pow(Mathf.Clamp01(1f - localTime / duration), 1.65f);
            filtered += (held - filtered) * .16f;
            samples[i] = filtered * attack * decay * .23f;
        }

        var clip = AudioClip.Create("Phone Message Pixel Chime",
            sampleCount, 1, sampleRate, false);
        clip.SetData(samples, 0);
        return clip;
    }

    private static AudioClip BuildReleaseSfxClip(int kind)
    {
        const int sampleRate = 22050;
        var duration = kind == 1 ? .44f : kind == 2 ? .42f : .16f;
        var sampleCount = Mathf.RoundToInt(sampleRate * duration);
        var samples = new float[sampleCount];
        for (var i = 0; i < sampleCount; i++)
        {
            var time = i / (float)sampleRate;
            var progress = i / (float)sampleCount;
            var envelope = Mathf.Clamp01(time / .012f) *
                           Mathf.Pow(1f - progress, kind == 1 ? 1.25f : 2.1f);
            float signal;
            if (kind == 0)
            {
                var phase = time * 760f;
                signal = Mathf.Sin(phase * Mathf.PI * 2f) >= 0f ? .7f : -.7f;
            }
            else if (kind == 1)
            {
                var sweep = Mathf.Lerp(190f, 720f, Mathf.SmoothStep(0f, 1f, progress));
                signal = Mathf.Sin(time * sweep * Mathf.PI * 2f) * .68f +
                         Mathf.Sin(time * sweep * 2f * Mathf.PI * 2f) * .22f;
            }
            else if (kind == 2)
            {
                // Three short metallic strikes: closer to coins landing in a
                // tray than a melodic reward jingle.
                var hit = Mathf.Min(2, Mathf.FloorToInt(time / .13f));
                var local = time - hit * .13f;
                var baseFrequency = 1510f + hit * 185f;
                envelope = local < 0f ? 0f :
                    Mathf.Clamp01(local / .004f) * Mathf.Exp(-local * 25f);
                signal = Mathf.Sin(local * baseFrequency * Mathf.PI * 2f) * .62f +
                         Mathf.Sin(local * baseFrequency * 1.73f * Mathf.PI * 2f) * .26f +
                         Mathf.Sin(local * baseFrequency * 2.41f * Mathf.PI * 2f) * .12f;
            }
            else
            {
                var phase = time * 520f;
                signal = Mathf.Sin(phase * Mathf.PI * 2f) * .82f;
            }
            samples[i] = signal * envelope * .34f;
        }

        var clip = AudioClip.Create($"Release UI SFX {kind}", sampleCount, 1, sampleRate, false);
        clip.SetData(samples, 0);
        return clip;
    }

    private void DrawBrief()
    {
        GUILayout.BeginHorizontal();
        GUILayout.Label(Loc("studio.brief.countdown"), subtitleStyle);
        GUILayout.FlexibleSpace();
        var old = GUI.color;
        GUI.color = labelHealth < 30 ? warning : acid;
        GUILayout.Label(LocFormat("studio.brief.health", labelHealth), subtitleStyle);
        GUI.color = old;
        GUILayout.EndHorizontal();
        GUILayout.Space(18);
        GUILayout.BeginVertical(sceneCardStyle, GUILayout.Height(310));
        GUILayout.Label(LocFormat("studio.brief.welcome", DisplayPlayerId()), titleStyle);
        GUILayout.Label(!completedTasks[0]
                ? Loc("studio.brief.first")
                : Loc("studio.brief.later"),
            bodyStyle);
        GUILayout.Space(14);
        GUILayout.Label(Loc("studio.brief.phone"), subtitleStyle);
        GUILayout.FlexibleSpace();
        GUILayout.Label(LocFormat("studio.brief.camera", 8 - daysLeft), smallStyle);
        GUILayout.EndVertical();
        GUILayout.Space(22);
        GUILayout.Label(Loc("studio.brief.tip"), smallStyle);
    }

    private void DrawPhone()
    {
        if (storeOpen || notebookOpen || microphoneInspectOpen) return;
        var shake = taskUnread && !phoneOpen ? Mathf.Sin(Time.unscaledTime * 38f) * 5f : 0f;
        var launcher = new Rect(1072 + shake,
            98 + StudioBackgroundShiftY, 84, 92);
        if (!phoneOpen && DrawHubLauncher(launcher, 0,
                taskUnread
                    ? Loc("phone.launcher.unread")
                    : Loc("phone.launcher.open")))
        {
            phoneOpen = true;
            phoneMessagePopupActive = false;
            taskUnread = false;
            phoneNotificationSoundActive = false;
            if (phoneNotificationSource != null)
                phoneNotificationSource.Stop();
            status = Loc("phone.status.open");
        }

        if (taskUnread && !phoneOpen)
        {
            GUI.color = warning;
            var badge = new Rect(launcher.center.x + 11f, launcher.y + 4f, 21, 21);
            GUI.DrawTexture(badge, whiteTexture);
            GUI.color = Color.white;
            GUI.Label(new Rect(badge.x, badge.y - 1f, badge.width, badge.height), "1", tagStyle);
        }

        if (!phoneOpen)
            DrawPhoneMessagePopup(launcher);
        if (!phoneOpen) return;

        GUI.color = new Color(0f, 0f, 0f, .62f);
        GUI.DrawTexture(new Rect(0, 108, 1180, 602), whiteTexture);
        GUI.color = Color.white;

        var producerMessagePending = careerEventPending &&
                                     careerEventIndex == ProducerInviteEventIndex;
        var showingDesktop = phoneAppPage == 0;
        // Every app lives inside the same physical phone. Previously opening an
        // app swapped to a wide 640 x 620 panel, which made it feel like a web
        // page had replaced the handset.
        var phone = new Rect(395, 24, 390, 710);
        var currentEvent = Event.current;
        if (currentEvent.type == EventType.MouseDown && currentEvent.button == 0 &&
            !phone.Contains(currentEvent.mousePosition))
        {
            phoneOpen = false;
            status = Loc("phone.status.closed");
            currentEvent.Use();
            return;
        }

        DrawPhoneFrame(phone);
        var phoneClock = CurrentPhoneClock();

        if (showingDesktop)
        {
            var screen = new Rect(phone.x + 19, phone.y + 36, phone.width - 38, phone.height - 78);
            if (phoneHomeScreenTexture != null)
            {
                GUI.color = Color.white;
                GUI.DrawTexture(screen, phoneHomeScreenTexture, ScaleMode.ScaleAndCrop);
            }
            DrawPhoneDesktopHotspots(screen);
            GUI.color = new Color(.01f, .008f, .018f, .78f);
            GUI.DrawTexture(new Rect(screen.x, screen.y, screen.width, 26), whiteTexture);
            GUI.color = Color.white;
            GUI.Label(new Rect(screen.x + 12, screen.y + 3, 150, 20),
                phoneClock + "　● Wi-Fi", smallStyle);
        }
        else
        {
            var appScreen = new Rect(phone.x + 19f, phone.y + 36f,
                phone.width - 38f, phone.height - 78f);
            GUI.color = new Color(.01f, .008f, .016f);
            GUI.DrawTexture(appScreen, whiteTexture);
            GUI.color = new Color(.075f, .042f, .105f);
            GUI.DrawTexture(new Rect(appScreen.x, appScreen.y, appScreen.width, 58f), whiteTexture);
            GUI.color = new Color(.25f, .12f, .34f);
            GUI.DrawTexture(new Rect(appScreen.x, appScreen.y + 54f, appScreen.width, 3f), whiteTexture);
            GUI.color = acid;
            GUI.DrawTexture(new Rect(appScreen.x, appScreen.y + 54f, 48f, 3f), whiteTexture);
            var phoneHeaderGlyph = new Rect(appScreen.x + 14f,
                appScreen.y + 18f, 14f, 14f);
            if (phoneAppPage == 6 || phoneAppPage == 7)
            {
                GUI.color = beatLavender;
                GUI.Label(new Rect(phoneHeaderGlyph.x - 4f, phoneHeaderGlyph.y - 6f,
                    24f, 26f), "<", subtitleStyle);
                GUI.color = Color.white;
                var headerBack = new Rect(phoneHeaderGlyph.x - 7f,
                    phoneHeaderGlyph.y - 9f, 34f, 34f);
                if (headerBack.Contains(Event.current.mousePosition))
                    UseHandCursor(headerBack);
                if (GUI.Button(headerBack, GUIContent.none, GUIStyle.none))
                {
                    phoneAppPage = 3;
                    phoneScroll = Vector2.zero;
                }
            }
            else
                DrawPhoneHeaderGlyph(phoneHeaderGlyph);
            GUI.color = Color.white;
            GUI.Label(new Rect(appScreen.x + 38f, appScreen.y + 15f,
                appScreen.width - 124f, 28f), PhoneHeaderTitle(), phoneHeaderStyle);
            GUI.Label(new Rect(appScreen.xMax - 72f, appScreen.y + 15f, 58f, 28f),
                phoneClock, phoneNavStyle);
        }
        if (showingDesktop)
        {
            GUI.color = Color.black;
            GUI.DrawTexture(new Rect(phone.center.x - 42, phone.yMax - 21, 84, 5), whiteTexture);
            GUI.color = Color.white;
            return;
        }

        if (careerEventPending && !producerMessagePending)
        {
            DrawCareerEventPhone(phone);
            GUI.color = Color.black;
            GUI.DrawTexture(new Rect(phone.center.x - 42, phone.yMax - 16, 84, 5), whiteTexture);
            GUI.color = Color.white;
            return;
        }

        switch (phoneAppPage)
        {
            case 1: DrawPhoneContacts(phone); break;
            // Task offers now live in one-to-one chats. Page 2 only remains
            // as a hot-reload compatibility route to the contacts screen.
            case 2: DrawPhoneContacts(phone); break;
            case 3: DrawSoundrein(phone); break;
            case 4: DrawPhoneContactChat(phone); break;
            case 5: DrawPhoneArchive(phone); break;
            case 6: DrawPhoneTop50(phone); break;
            case 7: DrawSoundreinPlayerProfile(phone); break;
            default: DrawPhoneHome(phone); break;
        }
        DrawPhoneDock(phone);
        GUI.color = Color.black;
        GUI.DrawTexture(new Rect(phone.center.x - 42, phone.yMax - 16, 84, 5), whiteTexture);
        GUI.color = Color.white;
    }

    private string CurrentPhoneClock()
    {
        var now = DateTime.Now;
        if (now.Hour == cachedPhoneClockHour &&
            now.Minute == cachedPhoneClockMinute)
            return cachedPhoneClock;
        cachedPhoneClockHour = now.Hour;
        cachedPhoneClockMinute = now.Minute;
        cachedPhoneClock = $"{now.Hour:00}:{now.Minute:00}";
        return cachedPhoneClock;
    }

    private void ShowPhoneMessagePopup(int contact)
    {
        phoneMessagePopupContact = contact;
        phoneMessagePopupStartedAt = Time.unscaledTime;
        phoneMessagePopupUntil = Time.unscaledTime + 7.5f;
        phoneMessagePopupActive = true;
    }

    private void DrawPhoneMessagePopup(Rect launcher)
    {
        if (!phoneMessagePopupActive || phoneMessagePopupContact < 0)
            return;
        if (Time.unscaledTime >= phoneMessagePopupUntil)
        {
            phoneMessagePopupActive = false;
            return;
        }

        var elapsed = Time.unscaledTime - phoneMessagePopupStartedAt;
        var remaining = phoneMessagePopupUntil - Time.unscaledTime;
        var reveal = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / .28f));
        var hide = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(remaining / .28f));
        var visible = Mathf.Min(reveal, hide);
        var popup = new Rect(launcher.x - 350f + (1f - visible) * 44f,
            launcher.y + 70f, 330f, 112f);
        var hovered = popup.Contains(Event.current.mousePosition);

        // Make the notification feel wired into the wall phone instead of
        // floating independently over the room.
        var pulse = .72f + Mathf.Sin(Time.unscaledTime * 5.5f) * .18f;
        var cableColor = new Color(beatIce.r, beatIce.g, beatIce.b,
            pulse * visible);
        GUI.color = new Color(beatIce.r, beatIce.g, beatIce.b, .12f * visible);
        GUI.DrawTexture(new Rect(popup.xMax - 3f, popup.y + 40f,
            launcher.x - popup.xMax + 18f, 10f), whiteTexture);
        GUI.DrawTexture(new Rect(launcher.x + 11f, launcher.y + 47f,
            10f, popup.y + 48f - (launcher.y + 47f)), whiteTexture);
        GUI.color = cableColor;
        GUI.DrawTexture(new Rect(popup.xMax - 3f, popup.y + 43f,
            launcher.x - popup.xMax + 17f, 3f), whiteTexture);
        GUI.DrawTexture(new Rect(launcher.x + 14f, launcher.y + 50f,
            3f, popup.y + 44f - (launcher.y + 50f)), whiteTexture);
        GUI.DrawTexture(new Rect(launcher.x + 14f, launcher.y + 48f,
            19f, 3f), whiteTexture);

        GUI.color = new Color(.004f, .004f, .010f, .62f * visible);
        GUI.DrawTexture(new Rect(popup.x + 7f, popup.y + 8f,
            popup.width, popup.height), whiteTexture);
        GUI.color = new Color(.10f, .085f, .125f, visible);
        GUI.DrawTexture(popup, whiteTexture);
        GUI.color = new Color(.018f, .017f, .027f, visible);
        GUI.DrawTexture(new Rect(popup.x + 4f, popup.y + 4f,
            popup.width - 8f, popup.height - 8f), whiteTexture);
        GUI.color = new Color(.28f, .25f, .31f, visible);
        GUI.DrawTexture(new Rect(popup.x + 8f, popup.y + 8f,
            popup.width - 16f, 1f), whiteTexture);
        GUI.DrawTexture(new Rect(popup.x + 8f, popup.yMax - 9f,
            popup.width - 16f, 1f), whiteTexture);
        GUI.color = new Color(beatIce.r, beatIce.g, beatIce.b,
            (hovered ? 1f : .76f) * visible);
        GUI.DrawTexture(new Rect(popup.x + 4f, popup.y + 4f,
            popup.width - 8f, 3f), whiteTexture);
        GUI.DrawTexture(new Rect(popup.x + 4f, popup.y + 4f,
            3f, popup.height - 8f), whiteTexture);
        for (var screw = 0; screw < 4; screw++)
        {
            var sx = screw % 2 == 0 ? popup.x + 10f : popup.xMax - 14f;
            var sy = screw < 2 ? popup.y + 10f : popup.yMax - 14f;
            GUI.color = new Color(.40f, .37f, .44f, visible);
            GUI.DrawTexture(new Rect(sx, sy, 4f, 4f), whiteTexture);
        }

        var portraitFrame = new Rect(popup.x + 14f, popup.y + 16f, 76f, 80f);
        GUI.color = new Color(.28f, .11f, .34f, visible);
        GUI.DrawTexture(portraitFrame, whiteTexture);
        GUI.color = new Color(1f, 1f, 1f, visible);
        DrawContactAvatar(new Rect(portraitFrame.x + 5f, portraitFrame.y + 5f,
            portraitFrame.width - 10f, portraitFrame.height - 10f),
            phoneMessagePopupContact, true);

        var copyX = popup.x + 104f;
        var copyWidth = popup.width - 118f;
        var popupTagStyle = new GUIStyle(phoneNavStyle)
        {
            alignment = TextAnchor.MiddleLeft,
            fontSize = 11,
            fontStyle = FontStyle.Bold,
            padding = new RectOffset(0, 0, 0, 0),
            clipping = TextClipping.Clip
        };
        var popupNameStyle = new GUIStyle(phoneContactNameStyle)
        {
            alignment = TextAnchor.MiddleLeft,
            fontSize = 20,
            fontStyle = FontStyle.Bold,
            padding = new RectOffset(0, 0, 0, 0),
            clipping = TextClipping.Clip
        };
        var popupBodyStyle = new GUIStyle(smallStyle)
        {
            alignment = TextAnchor.MiddleLeft,
            fontSize = 12,
            padding = new RectOffset(0, 0, 0, 0),
            clipping = TextClipping.Clip
        };
        GUI.color = new Color(beatIce.r, beatIce.g, beatIce.b, visible);
        GUI.Label(new Rect(copyX, popup.y + 12f, copyWidth - 47f, 18f),
            phoneMessagePopupContact == ProducerContactIndex
                ? SettingsText("新合作消息", "NEW COLLAB MESSAGE")
                : phoneMessagePopupContact == DissContactIndex
                    ? SettingsText("新入口解锁", "NEW ENTRANCE UNLOCKED")
                : phoneMessagePopupContact == ListenerContactIndex
                    ? SettingsText("来自听众的新消息", "NEW LISTENER MESSAGE")
                : Loc(phoneMessagePopupContact == 0
                ? "phone.contact.new_message"
                : "phone.contact.new"), popupTagStyle);
        GUI.color = new Color(1f, 1f, 1f, visible);
        GUI.Label(new Rect(copyX, popup.y + 31f, copyWidth, 27f),
            phoneMessagePopupContact == ProducerContactIndex
                ? "@808ARCHIVE"
                : phoneMessagePopupContact == DissContactIndex
                    ? Loc("contact.diss.name")
                : phoneMessagePopupContact == ListenerContactIndex
                    ? "@LASTSEEN_2AM"
                : phoneMessagePopupContact == 1 ? "DJ MIKE" :
                  PublisherName(phoneMessagePopupContact), popupNameStyle);
        GUI.color = new Color(.88f, .85f, .91f, visible);
        GUI.Label(new Rect(copyX, popup.y + 60f, copyWidth - 10f, 22f),
            phoneMessagePopupContact == ProducerContactIndex
                ? SettingsText("给你发了个 Beat。聊聊？",
                    "SENT YOU A BEAT. TALK?")
                : phoneMessagePopupContact == DissContactIndex
                    ? SettingsText("地下 DISS 战入口已开启。",
                        "UNDERGROUND DISS ENTRANCE IS NOW OPEN.")
                : phoneMessagePopupContact == ListenerContactIndex
                    ? SettingsText("你们接受点歌吗？",
                        "YOU GUYS TAKE REQUESTS?")
                : phoneMessagePopupContact == 0
                ? completedTasks[1] && !DreamIntroComplete()
                    ? SettingsText("两首了。聊聊？",
                        "TWO TRACKS IN. LET'S TALK.")
                    : Loc("contact.boss.last")
                : phoneMessagePopupContact == 1
                    ? SettingsText("刚听了你们的新歌。聊聊？",
                        "HEARD YOUR NEW TRACK. TALK?")
                    : Loc("phone.contact.popup.job"),
            popupBodyStyle);

        var newBadge = new Rect(popup.xMax - 57f, popup.y + 11f, 41f, 22f);
        GUI.color = new Color(acid.r, acid.g, acid.b, visible);
        GUI.DrawTexture(newBadge, whiteTexture);
        GUI.color = new Color(.035f, .040f, .020f, visible);
        GUI.Label(newBadge, "NEW", tagStyle);
        GUI.color = new Color(beatIce.r, beatIce.g, beatIce.b, visible);
        GUI.Label(new Rect(popup.xMax - 34f, popup.yMax - 39f, 22f, 28f),
            ">", popupNameStyle);
        GUI.color = Color.white;

        if (hovered)
            UseHandCursor(popup);
        if (!GUI.Button(popup, GUIContent.none, GUIStyle.none))
            return;

        phoneMessagePopupActive = false;
        phoneOpen = true;
        phoneAppPage = 4;
        selectedPublisher = phoneMessagePopupContact;
        phoneScroll = Vector2.zero;
        taskUnread = false;
        contactsUnread = false;
        if (phoneMessagePopupContact == 1)
            djMikeContactNew = false;
        if (phoneMessagePopupContact == ListenerContactIndex)
            listenerContactNew = false;
        if (phoneMessagePopupContact == ProducerContactIndex)
            producerContactUnread = false;
        if (phoneMessagePopupContact == DissContactIndex)
            dissContactNew = false;
        taskUnread = listenerContactNew || dissContactNew ||
                     producerContactUnread;
        contactsUnread = taskUnread;
        phoneNotificationSoundActive = false;
        if (phoneNotificationSource != null)
            phoneNotificationSource.Stop();
        status = Loc("phone.status.open");
    }

    private void DrawPhoneFrame(Rect phone)
    {
        GUI.color = new Color(0f, 0f, 0f, .62f);
        GUI.DrawTexture(new Rect(phone.x - 8f, phone.y + 6f,
            phone.width + 16f, phone.height + 8f), whiteTexture);

        GUI.color = new Color(.035f, .036f, .046f);
        GUI.DrawTexture(phone, whiteTexture);
        GUI.color = new Color(.22f, .22f, .25f);
        GUI.DrawTexture(new Rect(phone.x + 4f, phone.y + 4f,
            phone.width - 8f, phone.height - 8f), whiteTexture);
        GUI.color = new Color(.055f, .052f, .065f);
        GUI.DrawTexture(new Rect(phone.x + 7f, phone.y + 7f,
            phone.width - 14f, phone.height - 14f), whiteTexture);
        GUI.color = new Color(.012f, .011f, .017f);
        GUI.DrawTexture(new Rect(phone.x + 12f, phone.y + 12f,
            phone.width - 24f, phone.height - 24f), whiteTexture);

        GUI.color = new Color(.34f, .33f, .37f);
        GUI.DrawTexture(new Rect(phone.x + 5f, phone.y + 18f, 2f,
            phone.height - 36f), whiteTexture);
        GUI.color = new Color(.018f, .017f, .024f);
        GUI.DrawTexture(new Rect(phone.xMax - 7f, phone.y + 18f, 2f,
            phone.height - 36f), whiteTexture);

        GUI.color = new Color(.13f, .13f, .16f);
        GUI.DrawTexture(new Rect(phone.x - 3f, phone.y + 112f, 4f, 34f), whiteTexture);
        GUI.DrawTexture(new Rect(phone.x - 3f, phone.y + 157f, 4f, 58f), whiteTexture);
        GUI.DrawTexture(new Rect(phone.xMax - 1f, phone.y + 135f, 4f, 62f), whiteTexture);
        GUI.color = Color.white;
    }

    private void DrawPhoneDesktopHotspots(Rect screen)
    {
        var contacts = new Rect(
            screen.x + screen.width * .018f,
            screen.y + screen.height * .145f,
            screen.width * .225f,
            screen.height * .185f);
        var soundrein = new Rect(
            screen.x + screen.width * .255f,
            screen.y + screen.height * .145f,
            screen.width * .225f,
            screen.height * .185f);
        var jobs = new Rect(
            screen.x + screen.width * .745f,
            screen.y + screen.height * .345f,
            screen.width * .235f,
            screen.height * .175f);
        var archive = new Rect(
            screen.x + screen.width * .255f,
            screen.y + screen.height * .545f,
            screen.width * .225f,
            screen.height * .175f);

        DrawContactsAppIcon(contacts);
        DrawDesktopAppHover(contacts);
        DrawDesktopAppHover(soundrein);
        DrawDesktopAppHover(jobs);
        DrawDesktopAppHover(archive);
        DrawDesktopAppLabel(contacts, SettingsText("通讯录", "CONTACTS"));
        DrawDesktopAppLabel(soundrein, "SOUNDREIN");
        DrawDesktopAppLabel(jobs, SettingsText("任务消息", "BRIEFS"));
        DrawDesktopAppLabel(archive, SettingsText("作品档案", "ARCHIVE"));
        DrawPinnedFreestyleInvite(screen);

        if (GUI.Button(contacts,
                new GUIContent("", Loc("phone.desktop.contacts.tooltip")), GUIStyle.none))
        {
            contactsUnread = false;
            phoneAppPage = 1;
            selectedPublisher = -1;
            phoneScroll = Vector2.zero;
            status = Loc("phone.desktop.contacts.status");
        }
        if (GUI.Button(soundrein,
                new GUIContent("", Loc("phone.desktop.soundrein.tooltip")), GUIStyle.none))
        {
            phoneAppPage = 3;
            phoneScroll = Vector2.zero;
            status = Loc("phone.desktop.soundrein.status");
        }
        if (GUI.Button(jobs,
                new GUIContent("", Loc("phone.desktop.jobs.tooltip")),
                GUIStyle.none))
        {
            selectedPublisher = -1;
            contactsUnread = false;
            phoneAppPage = 1;
            phoneScroll = Vector2.zero;
            status = SettingsText(
                "每个任务会由对应联系人单独发来。",
                "EACH JOB ARRIVES AS ITS OWN CONTACT CONVERSATION.");
        }
        if (GUI.Button(archive,
                new GUIContent("", Loc("phone.desktop.archive.tooltip")),
                GUIStyle.none))
        {
            phoneAppPage = 5;
            phoneScroll = Vector2.zero;
            status = Loc("phone.desktop.archive.status");
        }
    }

    private void DrawPinnedFreestyleInvite(Rect screen)
    {
        var card = new Rect(screen.x + 14f, screen.yMax - 104f,
            screen.width - 28f, 78f);
        var hovered = card.Contains(Event.current.mousePosition);
        GUI.color = new Color(.012f, .009f, .020f, .95f);
        GUI.DrawTexture(card, whiteTexture);
        GUI.color = hovered ? beatIce : new Color(beatRose.r, beatRose.g,
            beatRose.b, .82f);
        GUI.DrawTexture(new Rect(card.x, card.y, 4f, card.height),
            whiteTexture);
        GUI.DrawTexture(new Rect(card.x, card.y, card.width, 2f),
            whiteTexture);
        GUI.color = new Color(.18f, .15f, .22f);
        GUI.DrawTexture(new Rect(card.x, card.yMax - 2f, card.width, 2f),
            whiteTexture);

        const float rightActionWidth = 94f;
        var leftTextWidth = card.width - 14f - rightActionWidth - 10f;
        var pinnedLabel = Loc("career.event.freestyle.pinned");
        var pinnedStyle = new GUIStyle(phoneNavStyle)
        {
            alignment = TextAnchor.MiddleLeft,
            fontSize = 11,
            padding = new RectOffset(0, 0, 0, 0)
        };
        while (pinnedStyle.fontSize > 8 &&
               pinnedStyle.CalcSize(new GUIContent(pinnedLabel)).x >
               leftTextWidth)
            pinnedStyle.fontSize--;
        GUI.color = beatIce;
        GUI.Label(new Rect(card.x + 14f, card.y + 8f,
            leftTextWidth, 18f), pinnedLabel, pinnedStyle);
        GUI.color = Color.white;
        var inviteTitle = Loc("career.event.freestyle.title");
        var inviteTitleStyle = new GUIStyle(phoneContactNameStyle)
        {
            alignment = TextAnchor.MiddleLeft,
            fontSize = 16,
            padding = new RectOffset(0, 0, 0, 0)
        };
        while (inviteTitleStyle.fontSize > 12 &&
               inviteTitleStyle.CalcSize(new GUIContent(inviteTitle)).x >
               leftTextWidth)
            inviteTitleStyle.fontSize--;
        GUI.Label(new Rect(card.x + 14f, card.y + 27f,
            leftTextWidth, 30f), inviteTitle, inviteTitleStyle);
        GUI.color = hovered ? Color.white : beatRose;
        GUI.Label(new Rect(card.xMax - rightActionWidth, card.y + 24f,
                rightActionWidth - 14f, 30f),
            Loc("career.event.freestyle.open"), phoneNavStyle);
        GUI.color = Color.white;
        if (hovered) UseHandCursor(card);
        if (GUI.Button(card, GUIContent.none, GUIStyle.none))
            OpenPinnedFreestyleInvite();
    }

    private void OpenPinnedFreestyleInvite()
    {
        careerEventIndex = 0;
        careerEventPending = true;
        careerEventResolved = false;
        careerEventResult = "";
        if (careerEventSeen != null && careerEventSeen.Length > 0)
            careerEventSeen[0] = true;
        phoneAppPage = 1;
        phoneScroll = Vector2.zero;
        taskUnread = false;
        contactsUnread = false;
        status = Loc("career.event.freestyle.opened");
    }

    private void DrawContactsAppIcon(Rect contacts)
    {
        if (contactsAppIcon == null) return;

        var shake = contactsUnread
            ? Mathf.Round(Mathf.Sin(Time.unscaledTime * 31f) * 2.5f)
            : 0f;
        var shakingIcon = new Rect(
            contacts.x - 1f + shake,
            contacts.y - 5f,
            contacts.width + 2f,
            contacts.height * .92f);
        GUI.color = Color.white;
        GUI.DrawTexture(shakingIcon, contactsAppIcon, ScaleMode.ScaleToFit);

        if (!contactsUnread) return;
        GUI.color = warning;
        GUI.DrawTexture(new Rect(contacts.xMax - 17f, contacts.y + 3f, 15f, 15f), whiteTexture);
        GUI.color = Color.white;
        GUI.Label(new Rect(contacts.xMax - 17f, contacts.y + 1f, 15f, 17f), "1", tagStyle);
    }

    private void DrawDesktopAppHover(Rect rect)
    {
        if (!rect.Contains(Event.current.mousePosition)) return;
        UseHandCursor(rect);
    }

    private void DrawDesktopAppLabel(Rect rect, string label)
    {
        // phoneNavStyle inherits the general body padding, which leaves almost
        // no usable line height inside these compact desktop captions.
        var labelRect = new Rect(rect.x - 4f, rect.yMax - 28f,
            rect.width + 8f, 28f);
        var labelStyle = new GUIStyle(phoneNavStyle)
        {
            alignment = TextAnchor.MiddleCenter,
            clipping = TextClipping.Clip,
            wordWrap = false,
            padding = new RectOffset(2, 2, 0, 0),
            margin = new RectOffset(0, 0, 0, 0)
        };
        GUI.color = new Color(.008f, .006f, .014f, .82f);
        GUI.DrawTexture(labelRect, whiteTexture);
        GUI.color = Color.white;
        GUI.Label(labelRect, label, labelStyle);
    }

    private string PhoneHeaderTitle()
    {
        switch (phoneAppPage)
        {
            case 1: return Loc("phone.app.contacts");
            case 2: return Loc("phone.app.contacts");
            case 3: return "SOUNDREIN // BBS";
            case 4: return SettingsText("消息 // 对话", "MESSAGES // CHAT");
            case 5: return SettingsText("作品档案 // 已完成", "ARCHIVE // COMPLETED");
            case 6: return "SOUNDREIN // TOP 50";
            case 7: return "RAPPER PROFILE";
            default: return "UNDERGO // PHONE";
        }
    }

    private string PublisherName(int publisher)
    {
        return Loc(publisherNames[Mathf.Clamp(publisher, 0, publisherNames.Length - 1)]);
    }

    private string PublisherRole(int publisher)
    {
        return Loc(publisherRoles[Mathf.Clamp(publisher, 0, publisherRoles.Length - 1)]);
    }

    private string PublisherDescription(int publisher)
    {
        return Loc(publisherDescriptions[Mathf.Clamp(publisher, 0,
            publisherDescriptions.Length - 1)]);
    }

    private void DrawPhoneHeaderGlyph(Rect rect)
    {
        GUI.color = new Color(.02f, .015f, .028f);
        GUI.DrawTexture(new Rect(rect.x + 2f, rect.y + 2f, rect.width, rect.height), whiteTexture);
        GUI.color = new Color(.25f, .13f, .34f);
        GUI.DrawTexture(rect, whiteTexture);
        GUI.color = acid;
        GUI.DrawTexture(new Rect(rect.x + 3f, rect.y + 3f, rect.width - 6f, rect.height - 6f), whiteTexture);
        GUI.color = new Color(.05f, .035f, .07f);
        GUI.DrawTexture(new Rect(rect.x + 6f, rect.y + 3f, 2f, rect.height - 6f), whiteTexture);
        GUI.color = Color.white;
    }

    private Rect DrawPhoneInsetPanel(Rect rect, Color fill, bool hovered, bool pressed)
    {
        var drawn = new Rect(rect.x, rect.y + (pressed ? 1f : 0f), rect.width, rect.height);
        GUI.color = new Color(.005f, .004f, .008f);
        GUI.DrawTexture(new Rect(drawn.x + 2f, drawn.y + 3f, drawn.width, drawn.height), whiteTexture);
        GUI.color = hovered ? new Color(.25f, .13f, .32f) : new Color(.14f, .09f, .19f);
        GUI.DrawTexture(drawn, whiteTexture);
        GUI.color = new Color(.025f, .020f, .034f);
        GUI.DrawTexture(new Rect(drawn.x + 2f, drawn.y + 2f, drawn.width - 4f, drawn.height - 4f), whiteTexture);
        GUI.color = hovered
            ? new Color(fill.r + .025f, fill.g + .018f, fill.b + .032f, fill.a)
            : fill;
        GUI.DrawTexture(new Rect(drawn.x + 3f, drawn.y + 3f, drawn.width - 6f, drawn.height - 6f), whiteTexture);
        GUI.color = new Color(.30f, .16f, .36f, hovered ? .75f : .40f);
        GUI.DrawTexture(new Rect(drawn.x + 3f, drawn.y + 3f, drawn.width - 6f, 1f), whiteTexture);
        GUI.color = Color.white;
        return drawn;
    }

    private bool DrawPhoneActionButton(Rect rect, string label, bool emphasized = false)
    {
        var interactive = GUI.enabled;
        var hovered = interactive && rect.Contains(Event.current.mousePosition);
        var pressed = hovered && Event.current.type == EventType.MouseDown && Event.current.button == 0;
        var fill = interactive
            ? emphasized ? new Color(.13f, .075f, .18f) : new Color(.075f, .050f, .105f)
            : new Color(.035f, .032f, .043f);
        var drawn = DrawPhoneInsetPanel(rect, fill, hovered, pressed);

        GUI.color = interactive
            ? emphasized ? acid : new Color(.58f, .34f, .70f)
            : new Color(.22f, .21f, .25f);
        GUI.DrawTexture(new Rect(drawn.x + 3f, drawn.y + 3f, drawn.width - 6f, 2f), whiteTexture);
        GUI.color = interactive ? Color.white : new Color(.40f, .39f, .44f);
        GUI.Label(new Rect(drawn.x + 8f, drawn.y + 5f, drawn.width - 16f, drawn.height - 10f),
            label, phoneButtonLabelStyle);
        GUI.color = Color.white;

        if (hovered) UseHandCursor(rect);
        return GUI.Button(rect, GUIContent.none, GUIStyle.none);
    }

    private void DrawPhoneHome(Rect phone)
    {
        var contentX = phone.x + 30;
        var contentWidth = phone.width - 60;
        GUI.Label(new Rect(contentX, phone.y + 100, contentWidth, 24),
            LocFormat("phone.home.signal", CurrentPhoneClock(), fans),
            smallStyle);
        GUI.Label(new Rect(contentX, phone.y + 130, contentWidth, 34),
            LocFormat("phone.home.greeting", DisplayPlayerId()), subtitleStyle);

        var appGap = 14f;
        var appWidth = (contentWidth - appGap * 2f) / 3f;
        DrawPhoneAppIcon(new Rect(contentX, phone.y + 184, appWidth, 112),
            "☎", Loc("phone.app.contacts"), () =>
            {
                contactsUnread = false;
                phoneAppPage = 1;
            });
        DrawPhoneAppIcon(new Rect(contentX + appWidth + appGap, phone.y + 184, appWidth, 112),
            "▤", SettingsText("任务消息", "BRIEFS"), () =>
            {
                selectedPublisher = -1;
                contactsUnread = false;
                phoneAppPage = 1;
            });
        DrawPhoneAppIcon(new Rect(contentX + (appWidth + appGap) * 2f, phone.y + 184, appWidth, 112),
            "♪", "SOUNDREIN", () => phoneAppPage = 3);

        GUI.color = new Color(.12f, .08f, .18f);
        GUI.DrawTexture(new Rect(contentX, phone.y + 326, contentWidth, 126), whiteTexture);
        GUI.color = acid;
        GUI.DrawTexture(new Rect(contentX, phone.y + 326, 5, 126), whiteTexture);
        GUI.color = Color.white;
        GUI.Label(new Rect(contentX + 20, phone.y + 340, contentWidth - 40, 25),
            Loc("phone.feed.title"), subtitleStyle);
        var unlockedJobs = AvailableJobCount();
        GUI.Label(new Rect(contentX + 20, phone.y + 376, contentWidth - 40, 58),
            LocFormat("phone.feed.summary", unlockedJobs), smallStyle);
    }

    private void DrawPhoneAppIcon(Rect rect, string glyph, string label, Action action)
    {
        GUI.color = new Color(.16f, .10f, .25f);
        GUI.DrawTexture(rect, whiteTexture);
        if (rect.Contains(Event.current.mousePosition))
        {
            GUI.color = new Color(.74f, 1f, .08f, .12f);
            GUI.DrawTexture(rect, whiteTexture);
        }
        GUI.color = new Color(.58f, .34f, .72f);
        GUI.DrawTexture(new Rect(rect.x, rect.y, rect.width, 4), whiteTexture);
        GUI.color = acid;
        GUI.Label(new Rect(rect.x + 16, rect.y + 12, rect.width - 32, 46), glyph, titleStyle);
        GUI.color = Color.white;
        GUI.Label(new Rect(rect.x + 14, rect.y + 72, rect.width - 28, 26), label, subtitleStyle);
        if (GUI.Button(rect, GUIContent.none, GUIStyle.none))
        {
            phoneScroll = Vector2.zero;
            action();
        }
    }

    private void DrawPhoneContacts(Rect phone)
    {
        var contentX = phone.x + 30;
        var contentWidth = phone.width - 60;
        GUI.Label(new Rect(contentX, phone.y + 98, contentWidth, 26),
            Loc("phone.contacts.recent"), smallStyle);

        var scrollArea = new Rect(contentX, phone.y + 128, contentWidth, 438);
        var viewWidth = contentWidth - 18f;
        const float contactRowStep = 92f;
        const float contactRowHeight = 84f;
        var visiblePublisherCount = 0;
        for (var i = 0; i < publisherNames.Length; i++)
        {
            if (IsPhoneContactUnlocked(i))
                visiblePublisherCount++;
        }
        var dissUnlocked = IsPhoneContactUnlocked(DissContactIndex);
        var producerUnlocked = IsPhoneContactUnlocked(ProducerContactIndex);
        var visibleContactCount = visiblePublisherCount +
                                  (producerUnlocked ? 1 : 0) +
                                  (dissUnlocked ? 1 : 0);
        var viewHeight = Mathf.Max(scrollArea.height,
            visibleContactCount * contactRowStep);
        var contactNameStyle = new GUIStyle(phoneContactNameStyle)
        {
            fontSize = 15,
            padding = new RectOffset(0, 0, 0, 0),
            alignment = TextAnchor.MiddleLeft,
            clipping = TextClipping.Clip,
            wordWrap = false
        };
        var contactTimeStyle = new GUIStyle(phoneNavStyle)
        {
            padding = new RectOffset(0, 0, 0, 0),
            alignment = TextAnchor.MiddleRight,
            clipping = TextClipping.Clip,
            wordWrap = false
        };
        var contactPreviewStyle = new GUIStyle(smallStyle)
        {
            fontSize = 13,
            padding = new RectOffset(0, 0, 0, 0),
            alignment = TextAnchor.UpperLeft,
            clipping = TextClipping.Clip,
            wordWrap = true
        };
        phoneScroll = BeginFunctionalVerticalScrollView(scrollArea, phoneScroll,
            new Rect(0, 0, viewWidth, viewHeight));
        var visibleRowIndex = 0;
        for (var i = 0; i < publisherNames.Length; i++)
        {
            var unlocked = IsPhoneContactUnlocked(i);
            if (!unlocked)
                continue;

            var row = new Rect(0, visibleRowIndex * contactRowStep,
                viewWidth - 4f, contactRowHeight);
            visibleRowIndex++;
            var hovered = row.Contains(Event.current.mousePosition);
            var pressed = hovered && Event.current.type == EventType.MouseDown && Event.current.button == 0;
            var drawnRow = DrawPhoneInsetPanel(row,
                new Color(.058f, .042f, .078f),
                hovered, pressed);
            GUI.color = new Color(.47f, .26f, .58f);
            GUI.DrawTexture(new Rect(drawnRow.x + 3f, drawnRow.y + 3f, 2f,
                drawnRow.height - 6f), whiteTexture);

            var avatar = new Rect(drawnRow.x + 11f, drawnRow.y + 12f, 56f, 56f);
            GUI.color = new Color(.26f, .14f, .31f);
            GUI.DrawTexture(new Rect(avatar.x - 2f, avatar.y - 2f,
                avatar.width + 4f, avatar.height + 4f), whiteTexture);
            DrawContactAvatar(avatar, i, unlocked);

            GUI.color = Color.white;
            var timeRect = new Rect(drawnRow.xMax - 69f,
                drawnRow.y + 9f, 56f, 22f);
            var contactIsNew = (i == 1 && djMikeContactNew) ||
                               (i == ListenerContactIndex && listenerContactNew);
            var statusRect = contactIsNew
                ? new Rect(timeRect.x - 40f, timeRect.y,
                    timeRect.width + 40f, timeRect.height)
                : timeRect;
            var nameRect = new Rect(drawnRow.x + 78f,
                drawnRow.y + 8f,
                Mathf.Max(24f, statusRect.x - drawnRow.x - 86f), 24f);
            var publisherName = PublisherName(i);
            GUI.Label(nameRect, publisherName,
                FitPhoneContactSingleLineStyle(contactNameStyle,
                    publisherName, nameRect.width));
            if (contactIsNew)
            {
                GUI.color = acid;
                GUI.Label(statusRect, Loc("phone.contact.new"),
                    contactTimeStyle);
                GUI.color = Color.white;
            }
            else
            {
                GUI.Label(timeRect, Loc(publisherMessageTimes[i]), contactTimeStyle);
            }
            var pendingTask = NextAvailableTaskForPublisher(i);
            var preview = i == 0 && completedTasks[1] && !DreamIntroComplete()
                ? SettingsText("新消息：两首了。聊聊？",
                    "NEW MESSAGE: TWO TRACKS IN. LET'S TALK.")
                : i == 1 && !DjMikeIntroComplete()
                ? SettingsText("新消息：刚听了你们的新歌。",
                    "NEW MESSAGE: HEARD YOUR NEW TRACK.")
                : i == ListenerContactIndex && !HeartbreakIntroComplete()
                ? SettingsText("新消息：你们接受点歌吗？",
                    "NEW MESSAGE: YOU GUYS TAKE REQUESTS?")
                : pendingTask >= 0
                ? SettingsText($"新任务：《{BriefTitleAt(pendingTask)}》",
                    $"NEW JOB: {BriefTitleAt(pendingTask)}")
                : Loc(publisherLastMessages[i]);
            GUI.Label(new Rect(drawnRow.x + 78f, drawnRow.y + 38f,
                    drawnRow.width - 98f, 36f),
                preview, contactPreviewStyle);
            GUI.color = acid;
            GUI.DrawTexture(new Rect(drawnRow.xMax - 12f, drawnRow.y + 36f, 4f, 4f), whiteTexture);
            GUI.color = Color.white;

            UseHandCursor(row);
            if (GUI.Button(row, new GUIContent("", Loc("phone.contact.open")), GUIStyle.none))
            {
                if (i == 1)
                    djMikeContactNew = false;
                if (i == ListenerContactIndex)
                {
                    listenerContactNew = false;
                    taskUnread = dissContactNew || producerContactUnread;
                    phoneNotificationWasPending = false;
                }
                selectedPublisher = i;
                phoneAppPage = 4;
                phoneScroll = Vector2.zero;
            }
        }

        if (producerUnlocked)
        {
            var producerRow = new Rect(0, visibleRowIndex * contactRowStep,
                viewWidth - 4f, contactRowHeight);
            visibleRowIndex++;
            var producerHovered = producerRow.Contains(
                Event.current.mousePosition);
            var producerPressed = producerHovered &&
                                  Event.current.type == EventType.MouseDown &&
                                  Event.current.button == 0;
            var drawnProducerRow = DrawPhoneInsetPanel(producerRow,
                new Color(.048f, .036f, .073f), producerHovered,
                producerPressed);
            GUI.color = beatLavender;
            GUI.DrawTexture(new Rect(drawnProducerRow.x + 3f,
                drawnProducerRow.y + 3f, 2f,
                drawnProducerRow.height - 6f), whiteTexture);
            var producerAvatar = new Rect(drawnProducerRow.x + 11f,
                drawnProducerRow.y + 12f, 56f, 56f);
            DrawContactAvatar(producerAvatar, ProducerContactIndex, true);

            GUI.color = Color.white;
            var producerTime = new Rect(drawnProducerRow.xMax - 69f,
                drawnProducerRow.y + 9f, 56f, 22f);
            var producerStatusRect = producerContactUnread
                ? new Rect(producerTime.x - 40f, producerTime.y,
                    producerTime.width + 40f, producerTime.height)
                : producerTime;
            var producerNameRect = new Rect(drawnProducerRow.x + 78f,
                drawnProducerRow.y + 8f,
                Mathf.Max(24f, producerStatusRect.x -
                    drawnProducerRow.x - 86f), 24f);
            GUI.Label(producerNameRect, "@808ARCHIVE",
                FitPhoneContactSingleLineStyle(contactNameStyle,
                    "@808ARCHIVE", producerNameRect.width));
            if (producerContactUnread)
            {
                GUI.color = acid;
                GUI.Label(producerStatusRect,
                    Loc("phone.contact.new"), contactTimeStyle);
            }
            else
            {
                GUI.color = Color.white;
                GUI.Label(producerTime, "03:17", contactTimeStyle);
            }

            GUI.color = Color.white;
            var producerPreview = careerEventPending && !careerEventResolved
                ? SettingsText("新消息：给你发了一个指定 Beat。",
                    "NEW: SENT YOU AN ASSIGNED BEAT.")
                : producerCollabActive
                    ? SettingsText("合作进行中：Basement Chrome",
                        "COLLAB ACTIVE: BASEMENT CHROME")
                    : producerContactAccepted
                        ? SettingsText("工程发过你了，别弄丢。",
                            "I SENT THE PROJECT. DON'T LOSE IT.")
                        : SettingsText("收到。Beat 我留给别人了。",
                            "GOT IT. I GAVE THE BEAT TO SOMEONE ELSE.");
            GUI.Label(new Rect(drawnProducerRow.x + 78f,
                    drawnProducerRow.y + 38f,
                    drawnProducerRow.width - 98f, 36f),
                producerPreview, contactPreviewStyle);
            GUI.color = producerContactUnread ? acid : beatLavender;
            GUI.DrawTexture(new Rect(drawnProducerRow.xMax - 12f,
                drawnProducerRow.y + 36f, 4f, 4f), whiteTexture);
            GUI.color = Color.white;
            if (producerHovered) UseHandCursor(producerRow);
            if (GUI.Button(producerRow,
                    new GUIContent("", Loc("phone.contact.open")),
                    GUIStyle.none))
            {
                producerContactUnread = false;
                taskUnread = false;
                contactsUnread = false;
                selectedPublisher = ProducerContactIndex;
                phoneAppPage = 4;
                phoneScroll = Vector2.zero;
            }
        }

        var dissRow = new Rect(0, visibleRowIndex * contactRowStep,
            viewWidth - 4f, contactRowHeight);
        if (dissUnlocked)
        {
            var dissHovered = dissRow.Contains(Event.current.mousePosition);
            var dissPressed = dissHovered && Event.current.type == EventType.MouseDown &&
                              Event.current.button == 0;
            var drawnDissRow = DrawPhoneInsetPanel(dissRow,
                new Color(.072f, .030f, .050f), dissHovered, dissPressed);
            GUI.color = warning;
            GUI.DrawTexture(new Rect(drawnDissRow.x + 3f, drawnDissRow.y + 3f, 2f,
                drawnDissRow.height - 6f), whiteTexture);
            var dissAvatar = new Rect(drawnDissRow.x + 11f, drawnDissRow.y + 12f, 56f, 56f);
            DrawDissAvatar(dissAvatar, false);
            GUI.color = Color.white;
            var dissTimeRect = new Rect(drawnDissRow.xMax - 69f,
                drawnDissRow.y + 9f, 56f, 22f);
            var dissStatusRect = dissContactNew
                ? new Rect(dissTimeRect.x - 40f, dissTimeRect.y,
                    dissTimeRect.width + 40f, dissTimeRect.height)
                : dissTimeRect;
            var dissNameRect = new Rect(drawnDissRow.x + 78f,
                drawnDissRow.y + 8f,
                Mathf.Max(24f, dissStatusRect.x - drawnDissRow.x - 86f), 24f);
            var dissName = Loc("contact.diss.name");
            GUI.Label(dissNameRect, dissName,
                FitPhoneContactSingleLineStyle(contactNameStyle,
                    dissName, dissNameRect.width));
            GUI.Label(dissStatusRect, dissContactNew
                ? Loc("phone.contact.new")
                : Loc("contact.diss.time"), contactTimeStyle);
            GUI.Label(new Rect(drawnDissRow.x + 78f, drawnDissRow.y + 38f,
                    drawnDissRow.width - 98f, 36f),
                dissContactNew
                    ? SettingsText("地下 DISS 战入口已开启。",
                        "UNDERGROUND DISS ENTRANCE IS NOW OPEN.")
                    : Loc("contact.diss.last"), contactPreviewStyle);
            GUI.color = warning;
            GUI.DrawTexture(new Rect(drawnDissRow.xMax - 12f,
                drawnDissRow.y + 36f, 4f, 4f), whiteTexture);
            GUI.color = Color.white;
            if (dissHovered) UseHandCursor(dissRow);
            if (GUI.Button(dissRow, new GUIContent("", Loc("contact.diss.open")), GUIStyle.none))
            {
                dissContactNew = false;
                selectedPublisher = DissContactIndex;
                phoneAppPage = 4;
                phoneScroll = Vector2.zero;
            }
        }
        EndFunctionalVerticalScrollView(scrollArea, ref phoneScroll, viewHeight);

        // GUI.Label(new Rect(contentX, phone.y + 574, contentWidth, 38),
        //     "联系人会随着名气增加。对方红了以后也可能装作不认识你。", smallStyle);
    }

    private GUIStyle FitPhoneContactSingleLineStyle(GUIStyle source,
        string text, float availableWidth)
    {
        var fitted = new GUIStyle(source);
        var content = new GUIContent(text ?? "");
        while (fitted.fontSize > 10 &&
               fitted.CalcSize(content).x > availableWidth)
            fitted.fontSize--;
        return fitted;
    }

    private void DrawPhoneContactChat(Rect phone)
    {
        if (!IsPhoneContactUnlocked(selectedPublisher))
        {
            selectedPublisher = -1;
            phoneAppPage = 1;
            phoneScroll = Vector2.zero;
            return;
        }

        if (selectedPublisher == DissContactIndex)
        {
            DrawDissContactChat(phone);
            return;
        }
        if (selectedPublisher == ProducerContactIndex)
        {
            DrawProducerContactChat(phone);
            return;
        }
        if (selectedPublisher < 0 || selectedPublisher >= publisherNames.Length)
        {
            phoneAppPage = 1;
            return;
        }

        var contentX = phone.x + 30f;
        var contentWidth = phone.width - 60f;
        var identityPanel = new Rect(contentX, phone.y + 101f,
            contentWidth, 76f);
        DrawPhoneInsetPanel(identityPanel, new Color(.027f, .022f, .038f),
            false, false);

        var backButton = new Rect(identityPanel.x + 8f,
            identityPanel.y + 11f, 48f, 52f);
        if (DrawPhoneActionButton(backButton, "<"))
        {
            phoneAppPage = 1;
            phoneScroll = Vector2.zero;
            return;
        }

        var avatarFrame = new Rect(identityPanel.x + 65f,
            identityPanel.y + 8f, 60f, 60f);
        GUI.color = new Color(.28f, .12f, .34f);
        GUI.DrawTexture(avatarFrame, whiteTexture);
        DrawContactAvatar(new Rect(avatarFrame.x + 3f, avatarFrame.y + 3f,
            avatarFrame.width - 6f, avatarFrame.height - 6f),
            selectedPublisher, true);
        var identityNameStyle = new GUIStyle(phoneContactNameStyle)
        {
            alignment = TextAnchor.MiddleLeft,
            fontSize = 16,
            fontStyle = FontStyle.Bold,
            clipping = TextClipping.Clip,
            wordWrap = false,
            padding = new RectOffset(0, 0, 0, 0)
        };
        var identityRoleStyle = new GUIStyle(phoneNavStyle)
        {
            alignment = TextAnchor.MiddleLeft,
            fontSize = 11,
            clipping = TextClipping.Clip,
            wordWrap = false,
            padding = new RectOffset(0, 0, 0, 0)
        };
        var identityCopyX = avatarFrame.xMax + 12f;
        var identityCopyWidth = identityPanel.xMax - identityCopyX - 12f;
        GUI.color = Color.white;
        GUI.Label(new Rect(identityCopyX, identityPanel.y + 13f,
                identityCopyWidth, 27f),
            selectedPublisher == 1 ? "DJ MIKE" : PublisherName(selectedPublisher),
            identityNameStyle);
        GUI.color = beatLavender;
        GUI.Label(new Rect(identityCopyX, identityPanel.y + 42f,
                identityCopyWidth, 19f),
            PublisherRole(selectedPublisher), identityRoleStyle);
        GUI.color = Color.white;

        if (selectedPublisher == 0 && completedTasks[1] && !completedTasks[2])
        {
            DrawBossDreamInteractiveChat(phone, contentX, contentWidth);
            return;
        }

        // DJ Mike keeps the player's chosen replies in the conversation even
        // after Street Story is finished; do not fall back to the old fixed
        // "Who are you?" transcript.
        if (selectedPublisher == 1)
        {
            DrawDjMikeInteractiveChat(phone, contentX, contentWidth);
            return;
        }

        if (selectedPublisher == ListenerContactIndex)
        {
            DrawHeartbreakInteractiveChat(phone, contentX, contentWidth);
            return;
        }

        var job = NextAvailableTaskForPublisher(selectedPublisher);
        var messages = publisherChatMessages[selectedPublisher];
        var scrollArea = new Rect(contentX, phone.y + 187f,
            contentWidth, 292f);
        DrawPhoneInsetPanel(scrollArea, new Color(.012f, .012f, .022f),
            false, false);
        var scrollViewport = new Rect(scrollArea.x + 5f, scrollArea.y + 5f,
            scrollArea.width - 10f, scrollArea.height - 10f);
        var viewWidth = contentWidth - 18f;
        var bubbleWidth = viewWidth - 64f;
        var chatMessageStyle = new GUIStyle(smallStyle)
        {
            alignment = TextAnchor.UpperLeft,
            fontSize = 13,
            clipping = TextClipping.Clip,
            wordWrap = true,
            padding = new RectOffset(0, 0, 0, 0)
        };
        var messageTexts = new string[messages.Length];
        var messageHeights = new float[messages.Length];
        var messageContentHeight = 4f;
        for (var i = 0; i < messages.Length; i++)
        {
            messageTexts[i] = Loc(messages[i].Substring(
                messages[i].IndexOf('|') + 1));
            var textHeight = chatMessageStyle.CalcHeight(
                new GUIContent(messageTexts[i]), bubbleWidth - 24f);
            messageHeights[i] = Mathf.Max(48f, textHeight + 21f);
            messageContentHeight += messageHeights[i] + 10f;
        }
        var viewHeight = Mathf.Max(scrollViewport.height,
            messageContentHeight + 4f);
        phoneScroll = BeginFunctionalVerticalScrollView(scrollViewport, phoneScroll,
            new Rect(0, 0, viewWidth, viewHeight));
        var messageY = 4f;
        for (var i = 0; i < messages.Length; i++)
        {
            var mine = messages[i].StartsWith("ME|", StringComparison.Ordinal);
            var bubbleX = mine ? viewWidth - bubbleWidth - 5f : 42f;
            var bubble = new Rect(bubbleX, messageY, bubbleWidth,
                messageHeights[i]);

            if (!mine)
                DrawContactAvatar(new Rect(3f, messageY + 5f, 34f, 34f),
                    selectedPublisher, true);
            GUI.color = mine ? new Color(.16f, .065f, .21f) :
                new Color(.055f, .043f, .073f);
            GUI.DrawTexture(bubble, whiteTexture);
            GUI.color = mine ? beatRose : new Color(.43f, .23f, .54f);
            GUI.DrawTexture(new Rect(bubble.x, bubble.y, bubble.width, 1f),
                whiteTexture);
            GUI.DrawTexture(new Rect(mine ? bubble.xMax - 3f : bubble.x,
                bubble.y, 3f, bubble.height), whiteTexture);
            GUI.color = Color.white;
            GUI.Label(new Rect(bubble.x + 12f, bubble.y + 7f,
                    bubble.width - 24f, bubble.height - 16f),
                messageTexts[i], chatMessageStyle);
            var timeStyle = new GUIStyle(phoneNavStyle)
            {
                alignment = mine ? TextAnchor.LowerLeft : TextAnchor.LowerRight,
                fontSize = 9,
                padding = new RectOffset(0, 0, 0, 0)
            };
            GUI.color = new Color(.43f, .40f, .48f);
            GUI.Label(new Rect(mine ? bubble.x + 8f : bubble.xMax - 44f,
                    bubble.yMax - 16f, 38f, 13f),
                $"03:{17 + i * 2:00}", timeStyle);
            GUI.color = Color.white;
            messageY += bubble.height + 10f;
        }
        EndFunctionalVerticalScrollView(scrollViewport, ref phoneScroll,
            viewHeight);

        var missionCard = new Rect(contentX, phone.y + 489f,
            contentWidth, 126f);
        DrawPhoneContactMissionCard(missionCard, job);
        GUI.enabled = true;
    }

    private void DrawPhoneContactMissionCard(Rect card, int job)
    {
        var enabled = job >= 0;
        DrawPhoneInsetPanel(card,
            enabled ? new Color(.050f, .036f, .066f) :
                new Color(.025f, .023f, .032f), false, false);
        GUI.color = enabled ? acid : new Color(.25f, .23f, .29f);
        GUI.DrawTexture(new Rect(card.x + 4f, card.y + 4f, 3f,
            card.height - 8f), whiteTexture);

        var cassette = new Rect(card.x + 15f, card.y + 18f, 60f, 58f);
        DrawPhoneMissionCassette(cassette, enabled);
        var titleStyle = new GUIStyle(phoneContactNameStyle)
        {
            alignment = TextAnchor.MiddleLeft,
            fontSize = 14,
            fontStyle = FontStyle.Bold,
            clipping = TextClipping.Clip,
            padding = new RectOffset(0, 0, 0, 0)
        };
        var detailStyle = new GUIStyle(phoneNavStyle)
        {
            alignment = TextAnchor.MiddleLeft,
            fontSize = 11,
            clipping = TextClipping.Clip,
            wordWrap = true,
            padding = new RectOffset(0, 0, 0, 0)
        };
        GUI.color = enabled ? Color.white : new Color(.38f, .36f, .42f);
        GUI.Label(new Rect(card.x + 91f, card.y + 15f,
                card.width - 104f, 26f),
            enabled
                ? SettingsText($"新歌 // {BriefTitleAt(job)}",
                    $"NEW SONG // {BriefTitleAt(job)}")
                : Loc("phone.contact.no_jobs"), titleStyle);
        GUI.color = enabled ? new Color(.78f, .76f, .82f) :
            new Color(.34f, .32f, .38f);
        GUI.Label(new Rect(card.x + 87f, card.y + 38f,
                card.width - 100f, 31f),
            enabled ? PhoneMissionSummary(job) :
                Loc("phone.contact.wait_message"),
            detailStyle);

        var action = new Rect(card.x + 87f, card.y + 76f,
            card.width - 100f, 39f);
        GUI.enabled = job >= 0;
        if (DrawPhoneActionButton(action,
                Loc("phone.contact.start_making"), true))
        {
            SelectPhoneJob(job);
            EnterBeatWorkspace(true);
        }
        GUI.enabled = true;
    }

    private enum ProtagonistReplyTone
    {
        Deadpan,
        Weird,
        Savage
    }

    private void DrawDjMikeInteractiveChat(Rect phone, float contentX,
        float contentWidth)
    {
        UpdateDjMikeDialogueReveal();
        var conversation = BuildDjMikeConversation();
        var waitingForReply = DjMikeResponsePending();
        var optionsVisible = djMikeDialogueStep < 3 && !waitingForReply;
        // Keep both states inside the same phone content bounds. The longer
        // completed transcript scrolls instead of pushing the mission card
        // underneath the bottom navigation.
        const float chatHeight = 292f;
        var scrollArea = new Rect(contentX, phone.y + 187f,
            contentWidth, chatHeight);
        DrawPhoneInsetPanel(scrollArea, new Color(.012f, .012f, .022f),
            false, false);
        var viewport = new Rect(scrollArea.x + 5f, scrollArea.y + 5f,
            scrollArea.width - 10f, scrollArea.height - 10f);
        var viewWidth = contentWidth - 18f;
        var bubbleWidth = viewWidth - 64f;
        var style = new GUIStyle(smallStyle)
        {
            alignment = TextAnchor.UpperLeft,
            fontSize = 13,
            clipping = TextClipping.Clip,
            wordWrap = true,
            padding = new RectOffset(0, 0, 0, 0)
        };
        var heights = new float[conversation.Count];
        var viewHeight = 4f;
        for (var index = 0; index < conversation.Count; index++)
        {
            var textHeight = style.CalcHeight(
                new GUIContent(conversation[index].text), bubbleWidth - 24f);
            heights[index] = Mathf.Max(48f, textHeight + 21f);
            viewHeight += heights[index] + 10f;
        }
        viewHeight = Mathf.Max(viewport.height, viewHeight + 4f);
        phoneScroll = BeginFunctionalVerticalScrollView(viewport, phoneScroll,
            new Rect(0f, 0f, viewWidth, viewHeight));
        var messageY = 4f;
        for (var index = 0; index < conversation.Count; index++)
        {
            var message = conversation[index];
            var bubbleX = message.mine ? viewWidth - bubbleWidth - 5f : 42f;
            var bubble = new Rect(bubbleX, messageY, bubbleWidth,
                heights[index]);
            if (!message.mine)
                DrawContactAvatar(new Rect(3f, messageY + 5f, 34f, 34f),
                    1, true);
            GUI.color = message.mine ? new Color(.16f, .065f, .21f) :
                new Color(.055f, .043f, .073f);
            GUI.DrawTexture(bubble, whiteTexture);
            GUI.color = message.mine ? beatRose : new Color(.43f, .23f, .54f);
            GUI.DrawTexture(new Rect(bubble.x, bubble.y, bubble.width, 1f),
                whiteTexture);
            GUI.DrawTexture(new Rect(message.mine ? bubble.xMax - 3f : bubble.x,
                bubble.y, 3f, bubble.height), whiteTexture);
            GUI.color = Color.white;
            GUI.Label(new Rect(bubble.x + 12f, bubble.y + 7f,
                    bubble.width - 24f, bubble.height - 16f),
                message.text, style);
            messageY += bubble.height + 10f;
        }
        EndFunctionalVerticalScrollView(viewport, ref phoneScroll, viewHeight);

        if (waitingForReply)
        {
            var typingRect = new Rect(contentX, phone.y + 489f,
                contentWidth, 42f);
            DrawPhoneInsetPanel(typingRect, new Color(.045f, .036f, .060f),
                false, false);
            var dots = new string('.', 1 +
                Mathf.FloorToInt(Time.unscaledTime * 4f) % 3);
            GUI.color = beatLavender;
            GUI.Label(new Rect(typingRect.x + 14f, typingRect.y + 4f,
                    typingRect.width - 28f, typingRect.height - 8f),
                SettingsText($"DJ MIKE 正在输入{dots}",
                    $"DJ MIKE IS TYPING{dots}"), phoneNavStyle);
            GUI.color = Color.white;
            return;
        }

        if (optionsVisible)
        {
            var options = DjMikeReplyOptions(djMikeDialogueStep);
            var optionY = phone.y + 489f;
            for (var option = 0; option < options.Length; option++)
            {
                var rect = new Rect(contentX, optionY + option * 42f,
                    contentWidth, 38f);
                if (DrawDjMikeReplyButton(rect, options[option], option))
                {
                    SelectDjMikeReply(option, options[option].tone);
                    return;
                }
            }
            return;
        }

        var job = NextAvailableTaskForPublisher(1);
        DrawPhoneContactMissionCard(new Rect(contentX, phone.y + 489f,
            contentWidth, 126f), job);
    }

    private bool DrawDjMikeReplyButton(Rect rect, DjMikeReplyOption option,
        int optionIndex)
    {
        var interactive = GUI.enabled;
        var hovered = interactive && rect.Contains(Event.current.mousePosition);
        var pressed = hovered && Event.current.type == EventType.MouseDown &&
                      Event.current.button == 0;
        var drawn = DrawPhoneInsetPanel(rect,
            hovered ? new Color(.13f, .072f, .17f) :
                new Color(.070f, .047f, .094f), hovered, pressed);
        GUI.color = option.tone == ProtagonistReplyTone.Weird
            ? beatIce
            : option.tone == ProtagonistReplyTone.Savage
                ? beatRose
                : new Color(.82f, .79f, .87f);
        GUI.DrawTexture(new Rect(drawn.x + 3f, drawn.y + 3f, 3f,
            drawn.height - 6f), whiteTexture);
        var replyStyle = new GUIStyle(phoneButtonLabelStyle)
        {
            alignment = TextAnchor.MiddleLeft,
            fontSize = UsesEnglishContent() ? 10 : 13,
            fontStyle = FontStyle.Normal,
            clipping = TextClipping.Clip,
            wordWrap = UsesEnglishContent(),
            padding = new RectOffset(0, 0, 0, 0)
        };
        GUI.Label(new Rect(drawn.x + 14f, drawn.y + 3f,
                drawn.width - 22f, drawn.height - 6f),
            $"{(char)('A' + optionIndex)} · {option.text}",
            replyStyle);
        GUI.color = Color.white;
        if (hovered) UseHandCursor(rect);
        return GUI.Button(rect, GUIContent.none, GUIStyle.none);
    }

    private sealed class DjMikeChatLine
    {
        public bool mine;
        public string text;
    }

    private sealed class DjMikeReplyOption
    {
        public ProtagonistReplyTone tone;
        public string text;
    }

    private List<DjMikeChatLine> BuildDjMikeConversation()
    {
        var result = new List<DjMikeChatLine>
        {
            new DjMikeChatLine { text = SettingsText(
                "Yo。刚听了你们的新歌。没想到那个地下室还活着。",
                "YO. HEARD YOUR NEW TRACK. DIDN'T THINK THAT BASEMENT WAS STILL ALIVE.") }
        };
        if (djMikeDialogueStep <= 0) return result;
        AddDjMikeChoice(result, 0);
        var firstResponse = DjMikeResponseLines(0,
            djMikeDialogueChoices[0]);
        AddRevealedDjMikeLines(result, firstResponse,
            djMikeDialogueStep == 1
                ? djMikeResponseRevealCount
                : firstResponse.Count);

        if (djMikeDialogueStep <= 1) return result;
        AddDjMikeChoice(result, 1);
        var secondResponse = DjMikeResponseLines(1,
            djMikeDialogueChoices[1]);
        AddRevealedDjMikeLines(result, secondResponse,
            djMikeDialogueStep == 2
                ? djMikeResponseRevealCount
                : secondResponse.Count);

        if (djMikeDialogueStep <= 2) return result;
        AddDjMikeChoice(result, 2);
        AddRevealedDjMikeLines(result,
            DjMikeResponseLines(2, djMikeDialogueChoices[2]),
            djMikeResponseRevealCount);
        return result;
    }

    private static void AddRevealedDjMikeLines(
        List<DjMikeChatLine> target, List<DjMikeChatLine> source, int count)
    {
        for (var index = 0; index < Mathf.Min(count, source.Count); index++)
            target.Add(source[index]);
    }

    private List<DjMikeChatLine> DjMikeResponseLines(int step, int choice)
    {
        var lines = new List<DjMikeChatLine>();
        if (step == 0)
        {
            if (choice == 0)
            {
                AddDjMikeLine(lines, false,
                    "以前在那儿混过。\n你不用认识我，我认识那个地下室就行。",
                    "I USED TO HANG AROUND THERE.\nYOU DON'T NEED TO KNOW ME. I KNOW THAT BASEMENT.");
                AddDjMikeLine(lines, true,
                    "听起来更可疑了。", "THAT SOUNDS EVEN MORE SUSPICIOUS.");
                AddDjMikeLine(lines, false,
                    "那地方以前办过不少地下演出。\n现在应该没几个人记得了。",
                    "THAT PLACE USED TO HOST A LOT OF UNDERGROUND SHOWS.\nPROBABLY NOT MANY PEOPLE REMEMBER IT NOW.");
            }
            else if (choice == 1)
            {
                AddDjMikeLine(lines, false,
                    "看来还是老样子。", "SOUNDS LIKE NOTHING'S CHANGED.");
                AddDjMikeLine(lines, true,
                    "你认识它？", "YOU KNOW IT?");
                AddDjMikeLine(lines, false,
                    "比认识你早。\n以前那儿办过不少地下演出。",
                    "LONGER THAN I'VE KNOWN YOU.\nTHERE USED TO BE A LOT OF UNDERGROUND SHOWS THERE.");
                AddDjMikeLine(lines, true,
                    "那它人脉比我好。", "SO IT HAS BETTER CONNECTIONS THAN I DO.");
                AddDjMikeLine(lines, false,
                    "可惜现在应该没几个人记得了。",
                    "TOO BAD PROBABLY NOBODY REMEMBERS IT NOW.");
            }
            else
            {
                AddDjMikeLine(lines, false,
                    "地下圈子没你想的那么大。",
                    "THE UNDERGROUND ISN'T AS BIG AS YOU THINK.");
                AddDjMikeLine(lines, true,
                    "这句话没有让我更放心。", "THAT DID NOT MAKE ME FEEL SAFER.");
                AddDjMikeLine(lines, false,
                    "放心，我只是以前在那个地下室办过活动。",
                    "RELAX. I JUST USED TO RUN EVENTS IN THAT BASEMENT.");
                AddDjMikeLine(lines, true,
                    "“只是”用得很好。", "NICE USE OF 'JUST'.");
                AddDjMikeLine(lines, false,
                    "那地方以前挺热闹的。\n现在应该没几个人记得了。",
                    "THAT PLACE USED TO BE BUSY.\nPROBABLY NOT MANY PEOPLE REMEMBER IT NOW.");
            }
            return lines;
        }

        if (step == 1)
        {
            if (choice == 0)
            {
                AddDjMikeLine(lines, false,
                    "直接，我喜欢。\n我想找个人给那个地方做首歌。",
                    "DIRECT. I LIKE THAT.\nI WANT SOMEONE TO MAKE A TRACK ABOUT THAT PLACE.");
                AddDjMikeLine(lines, true, "为什么是我？", "WHY ME?");
                AddDjMikeLine(lines, false,
                    "因为你现在就蹲在里面。", "BECAUSE YOU'RE SITTING IN IT RIGHT NOW.");
                AddDjMikeLine(lines, true,
                    "选角挺严谨。", "SOLID CASTING PROCESS.");
            }
            else if (choice == 1)
            {
                AddDjMikeLine(lines, false,
                    "至少我已经搬出地下室了。", "AT LEAST I MOVED OUT OF THE BASEMENT.");
                AddDjMikeLine(lines, true, "操。", "DAMN.");
                AddDjMikeLine(lines, false,
                    "所以我打算给还没搬出去的人一个机会。",
                    "SO I'M GIVING SOMEONE WHO HASN'T MOVED OUT YET A CHANCE.");
                AddDjMikeLine(lines, true,
                    "现在听起来像扶贫。", "NOW IT SOUNDS LIKE CHARITY.");
                AddDjMikeLine(lines, false,
                    "随你怎么理解。\n给那个地方做首歌。",
                    "CALL IT WHATEVER YOU WANT.\nMAKE A TRACK ABOUT THAT PLACE.");
            }
            else
            {
                AddDjMikeLine(lines, false,
                    "墙角右边？", "THE RIGHT-HAND CORNER?");
                AddDjMikeLine(lines, true,
                    "……你真来过？", "...YOU'VE ACTUALLY BEEN HERE?");
                AddDjMikeLine(lines, false,
                    "我还知道下雨的时候左边会滴水。",
                    "I ALSO KNOW THE LEFT SIDE DRIPS WHEN IT RAINS.");
                AddDjMikeLine(lines, true,
                    "那不是漏水。", "THAT'S NOT A LEAK.");
                AddDjMikeLine(lines, false,
                    "那是什么？", "THEN WHAT IS IT?");
                AddDjMikeLine(lines, true,
                    "天然混响。", "NATURAL REVERB.");
                AddDjMikeLine(lines, false,
                    "行。给这个“天然混响”写首歌。",
                    "FINE. WRITE A TRACK FOR THIS 'NATURAL REVERB'.");
            }
            AddDjMikeLine(lines, false,
                "主题很简单。\n写写这个地方以前发生过什么，再写写它现在是什么样。",
                "THE THEME IS SIMPLE.\nWRITE WHAT USED TO HAPPEN HERE, THEN WRITE WHAT IT'S LIKE NOW.");
            return lines;
        }

        if (choice == 0)
        {
            AddDjMikeLine(lines, false, "不多。", "NOT MUCH.");
            AddDjMikeLine(lines, true,
                "这两个字我已经听腻了。", "I'M TIRED OF THOSE TWO WORDS.");
        }
        else if (choice == 1)
        {
            AddDjMikeLine(lines, false, "它还没死。", "IT'S NOT DEAD YET.");
            AddDjMikeLine(lines, true,
                "那叫病危通知书。", "THEN CALL IT A CRITICAL CONDITION NOTICE.");
        }
        else
        {
            AddDjMikeLine(lines, false, "差不多。", "PRETTY MUCH.");
            AddDjMikeLine(lines, true,
                "怀旧还开始外包了。", "EVEN NOSTALGIA GETS OUTSOURCED NOW.");
        }
        AddDjMikeLine(lines, false, "做不做？", "YOU IN OR NOT?");
        AddDjMikeLine(lines, true, "发要求。", "SEND THE BRIEF.");
        return lines;
    }

    private void AddDjMikeLine(List<DjMikeChatLine> lines, bool mine,
        string chinese, string english)
    {
        lines.Add(new DjMikeChatLine
        {
            mine = mine,
            text = SettingsText(chinese, english)
        });
    }

    private void AddDjMikeChoice(List<DjMikeChatLine> lines, int step)
    {
        var choice = djMikeDialogueChoices[step];
        if (choice < 0) return;
        lines.Add(new DjMikeChatLine
        {
            mine = true,
            text = DjMikeReplyOptions(step)[choice].text
        });
    }

    private DjMikeReplyOption[] DjMikeReplyOptions(int step)
    {
        if (step == 0)
            return new[]
            {
                DjMikeReply(ProtagonistReplyTone.Deadpan,
                    "你哪位？", "WHO'S THIS?"),
                DjMikeReply(ProtagonistReplyTone.Weird,
                    "地下室活着，我快不行了。",
                    "THE BASEMENT'S ALIVE. I'M BARELY MAKING IT."),
                DjMikeReply(ProtagonistReplyTone.Savage,
                    "你怎么有我号码的？",
                    "HOW DID YOU GET MY NUMBER?")
            };
        if (step == 1)
            return new[]
            {
                DjMikeReply(ProtagonistReplyTone.Deadpan,
                    "所以你找我干嘛？", "SO WHAT DO YOU WANT FROM ME?"),
                DjMikeReply(ProtagonistReplyTone.Savage,
                    "听起来你也没混得多好。",
                    "SOUNDS LIKE YOU DIDN'T DO THAT WELL EITHER."),
                DjMikeReply(ProtagonistReplyTone.Weird,
                    "人忘了，霉菌还记得。",
                    "PEOPLE FORGOT. THE MOLD REMEMBERS.")
            };
        return new[]
        {
            DjMikeReply(ProtagonistReplyTone.Deadpan,
                "多少钱？", "HOW MUCH?"),
            DjMikeReply(ProtagonistReplyTone.Savage,
                "听着像给地下室写悼词。",
                "SOUNDS LIKE I'M WRITING THE BASEMENT'S EULOGY."),
            DjMikeReply(ProtagonistReplyTone.Weird,
                "所以你花钱让我怀旧？",
                "SO YOU'RE PAYING ME TO FEEL NOSTALGIC?")
        };
    }

    private DjMikeReplyOption DjMikeReply(ProtagonistReplyTone tone,
        string chinese, string english)
    {
        return new DjMikeReplyOption
        {
            tone = tone,
            text = SettingsText(chinese, english)
        };
    }

    private void SelectDjMikeReply(int option, ProtagonistReplyTone tone)
    {
        if (djMikeDialogueStep < 0 || djMikeDialogueStep >= 3) return;
        PlayDialogueChoiceConfirm();
        djMikeDialogueChoices[djMikeDialogueStep] = option;
        if (tone == ProtagonistReplyTone.Deadpan) protagonistDeadpan++;
        else if (tone == ProtagonistReplyTone.Weird) protagonistWeird++;
        else protagonistSavage++;
        djMikeDialogueStep++;
        djMikeResponseRevealCount = 0;
        djMikeNextRevealAt = Time.unscaledTime + .62f;
        phoneScroll = new Vector2(0f, 99999f);
        status = SettingsText("DJ Mike 正在输入……", "DJ MIKE IS TYPING...");
    }

    private void UpdateDjMikeDialogueReveal()
    {
        if (!DjMikeResponsePending() ||
            Time.unscaledTime < djMikeNextRevealAt)
            return;
        djMikeResponseRevealCount++;
        djMikeNextRevealAt = Time.unscaledTime + .78f;
        phoneScroll = new Vector2(0f, 99999f);
        PlayReleaseSfx(releaseTickClip,
            .94f + djMikeResponseRevealCount * .025f, .30f);
        if (DjMikeResponsePending()) return;
        status = djMikeDialogueStep >= 3
            ? SettingsText("新任务已送达：Street Story",
                "NEW JOB RECEIVED: STREET STORY")
            : SettingsText("DJ Mike 等你回答。", "DJ MIKE IS WAITING.");
    }

    private bool DjMikeIntroComplete()
    {
        return djMikeDialogueStep >= 3 && !DjMikeResponsePending();
    }

    private bool DjMikeResponsePending()
    {
        if (djMikeDialogueStep <= 0) return false;
        return djMikeResponseRevealCount <
               DjMikeResponseLines(djMikeDialogueStep - 1,
                   djMikeDialogueChoices[djMikeDialogueStep - 1]).Count;
    }

    private void DrawHeartbreakInteractiveChat(Rect phone, float contentX,
        float contentWidth)
    {
        UpdateHeartbreakDialogueReveal();
        var conversation = BuildHeartbreakConversation();
        var waitingForReply = HeartbreakResponsePending();
        var optionsVisible = heartbreakDialogueStep < 3 && !waitingForReply;
        const float chatHeight = 292f;
        var scrollArea = new Rect(contentX, phone.y + 187f,
            contentWidth, chatHeight);
        DrawPhoneInsetPanel(scrollArea, new Color(.012f, .012f, .022f),
            false, false);
        var viewport = new Rect(scrollArea.x + 5f, scrollArea.y + 5f,
            scrollArea.width - 10f, scrollArea.height - 10f);
        var viewWidth = contentWidth - 18f;
        var bubbleWidth = viewWidth - 64f;
        var style = new GUIStyle(smallStyle)
        {
            alignment = TextAnchor.UpperLeft,
            fontSize = 13,
            clipping = TextClipping.Clip,
            wordWrap = true,
            padding = new RectOffset(0, 0, 0, 0)
        };
        var heights = new float[conversation.Count];
        var viewHeight = 4f;
        for (var index = 0; index < conversation.Count; index++)
        {
            var textHeight = style.CalcHeight(
                new GUIContent(conversation[index].text), bubbleWidth - 24f);
            heights[index] = Mathf.Max(48f, textHeight + 21f);
            viewHeight += heights[index] + 10f;
        }
        viewHeight = Mathf.Max(viewport.height, viewHeight + 4f);
        phoneScroll = BeginFunctionalVerticalScrollView(viewport, phoneScroll,
            new Rect(0f, 0f, viewWidth, viewHeight));
        var messageY = 4f;
        for (var index = 0; index < conversation.Count; index++)
        {
            var message = conversation[index];
            var bubbleX = message.mine ? viewWidth - bubbleWidth - 5f : 42f;
            var bubble = new Rect(bubbleX, messageY, bubbleWidth,
                heights[index]);
            if (!message.mine)
                DrawContactAvatar(new Rect(3f, messageY + 5f, 34f, 34f),
                    ListenerContactIndex, true);
            GUI.color = message.mine ? new Color(.16f, .065f, .21f) :
                new Color(.055f, .043f, .073f);
            GUI.DrawTexture(bubble, whiteTexture);
            GUI.color = message.mine ? beatRose : new Color(.43f, .23f, .54f);
            GUI.DrawTexture(new Rect(bubble.x, bubble.y, bubble.width, 1f),
                whiteTexture);
            GUI.DrawTexture(new Rect(message.mine ? bubble.xMax - 3f : bubble.x,
                bubble.y, 3f, bubble.height), whiteTexture);
            GUI.color = Color.white;
            GUI.Label(new Rect(bubble.x + 12f, bubble.y + 7f,
                    bubble.width - 24f, bubble.height - 16f),
                message.text, style);
            messageY += bubble.height + 10f;
        }
        EndFunctionalVerticalScrollView(viewport, ref phoneScroll, viewHeight);

        if (waitingForReply)
        {
            DrawPhoneTypingIndicator(new Rect(contentX, phone.y + 489f,
                contentWidth, 42f), "@LASTSEEN_2AM");
            return;
        }

        if (optionsVisible)
        {
            var options = HeartbreakReplyOptions(heartbreakDialogueStep);
            var optionY = phone.y + 489f;
            for (var option = 0; option < options.Length; option++)
            {
                var rect = new Rect(contentX, optionY + option * 42f,
                    contentWidth, 38f);
                if (!DrawDjMikeReplyButton(rect, options[option], option))
                    continue;
                SelectHeartbreakReply(option, options[option].tone);
                return;
            }
            return;
        }

        if (HeartbreakIntroComplete())
            DrawHeartbreakMissionCard(new Rect(contentX, phone.y + 489f,
                contentWidth, 126f), NextAvailableTaskForPublisher(
                    ListenerContactIndex));
    }

    private List<DjMikeChatLine> BuildHeartbreakConversation()
    {
        var result = new List<DjMikeChatLine>
        {
            new DjMikeChatLine { text = SettingsText(
                "你们接受点歌吗？", "YOU GUYS TAKE REQUESTS?") }
        };
        if (heartbreakDialogueStep <= 0) return result;
        AddHeartbreakChoice(result, 0);
        var firstResponse = HeartbreakResponseLines(0,
            heartbreakDialogueChoices[0]);
        AddRevealedDjMikeLines(result, firstResponse,
            heartbreakDialogueStep == 1
                ? heartbreakDialogueRevealCount : firstResponse.Count);

        if (heartbreakDialogueStep <= 1) return result;
        AddHeartbreakChoice(result, 1);
        var secondResponse = HeartbreakResponseLines(1,
            heartbreakDialogueChoices[1]);
        AddRevealedDjMikeLines(result, secondResponse,
            heartbreakDialogueStep == 2
                ? heartbreakDialogueRevealCount : secondResponse.Count);

        if (heartbreakDialogueStep <= 2) return result;
        AddHeartbreakChoice(result, 2);
        AddRevealedDjMikeLines(result,
            HeartbreakResponseLines(2, heartbreakDialogueChoices[2]),
            heartbreakDialogueRevealCount);
        return result;
    }

    private void AddHeartbreakChoice(List<DjMikeChatLine> lines, int step)
    {
        var choice = heartbreakDialogueChoices[step];
        if (choice < 0) return;
        lines.Add(new DjMikeChatLine
        {
            mine = true,
            text = HeartbreakReplyOptions(step)[choice].text
        });
    }

    private List<DjMikeChatLine> HeartbreakResponseLines(int step, int choice)
    {
        var lines = new List<DjMikeChatLine>();
        if (step == 0)
        {
            if (choice == 0)
            {
                AddDjMikeLine(lines, false, "没什么钱。", "DON'T HAVE MUCH.");
                AddDjMikeLine(lines, true, "那主要看故事。",
                    "THEN I MAINLY CARE ABOUT THE STORY.");
            }
            else if (choice == 1)
            {
                AddDjMikeLine(lines, false, "……那可能找对人了。",
                    "...THEN I MIGHT BE IN THE RIGHT PLACE.");
            }
            else
            {
                AddDjMikeLine(lines, false,
                    "行。\n那我尽量说得值得已读。",
                    "ALRIGHT.\nI'LL TRY TO MAKE IT WORTH READING.");
            }
            AddDjMikeLine(lines, false,
                "我跟一个人在一起四年。\n上周分了。",
                "I WAS WITH SOMEONE FOR FOUR YEARS.\nWE BROKE UP LAST WEEK.");
            AddDjMikeLine(lines, false,
                "她走的时候什么都带走了。",
                "SHE TOOK EVERYTHING WHEN SHE LEFT.");
            return lines;
        }

        if (step == 1)
        {
            if (choice == 0)
            {
                AddDjMikeLine(lines, false,
                    "我本来也这么想。\n但她东西没了以后——\n房间反而到处都是她。",
                    "THAT'S WHAT I THOUGHT.\nBUT AFTER ALL HER STUFF WAS GONE—\nSOMEHOW SHE WAS STILL EVERYWHERE.");
                AddDjMikeLine(lines, true,
                    "这句比你前面的强。",
                    "THAT LINE'S BETTER THAN EVERYTHING YOU SAID BEFORE.");
                AddDjMikeLine(lines, false,
                    "……你现在是在挑歌词？",
                    "...ARE YOU PICKING OUT LYRICS RIGHT NOW?");
                AddDjMikeLine(lines, true, "职业病。",
                    "OCCUPATIONAL HAZARD.");
            }
            else if (choice == 1)
            {
                AddDjMikeLine(lines, false,
                    "不然呢？\n要我从第一次见面开始讲？",
                    "WHAT ELSE DO YOU WANT?\nYOU WANT ME TO START FROM THE DAY WE MET?");
                AddDjMikeLine(lines, true,
                    "别。\n歌没那么长。",
                    "DON'T.\nSONG AIN'T THAT LONG.");
                AddDjMikeLine(lines, false,
                    "你这人一直这样？", "YOU ALWAYS LIKE THIS?");
                AddDjMikeLine(lines, true,
                    "按字收费。", "I CHARGE BY THE WORD.");
            }
            else
            {
                AddDjMikeLine(lines, false,
                    "……不知道。\n可能就剩一堆想删又没删的东西。",
                    "...I DON'T KNOW.\nGUESS A BUNCH OF STUFF I KEEP MEANING TO DELETE.");
                AddDjMikeLine(lines, true,
                    "那就有东西写了。", "NOW WE GOT SOMETHING TO WRITE ABOUT.");
            }
            AddDjMikeLine(lines, false,
                "其实我不是想让你写她。",
                "I DON'T REALLY WANT YOU TO WRITE ABOUT HER.");
            AddDjMikeLine(lines, false,
                "我想写那种……\n\n人已经走了，\n但生活里到处还是她的感觉。",
                "I WANT THAT FEELING WHEN...\n\nSOMEONE'S GONE,\nBUT SOMEHOW THEY'RE STILL EVERYWHERE.");
            return lines;
        }

        if (choice == 0)
        {
            AddDjMikeLine(lines, false, "所以，能做？",
                "SO, CAN YOU DO IT?");
            AddDjMikeLine(lines, true, "发要求。", "SEND THE BRIEF.");
        }
        else if (choice == 1)
        {
            AddDjMikeLine(lines, false, "……我刚失恋。",
                "...I JUST GOT DUMPED.");
            AddDjMikeLine(lines, true, "所以我忍到现在。",
                "THAT'S WHY I HELD BACK THIS LONG.");
            AddDjMikeLine(lines, false, "所以，能做吗？",
                "SO, CAN YOU DO IT?");
            AddDjMikeLine(lines, true, "发要求。", "SEND THE BRIEF.");
        }
        else
        {
            AddDjMikeLine(lines, false,
                "我刚才是在讲四年的人生。",
                "I WAS TALKING ABOUT FOUR YEARS OF MY LIFE.");
            AddDjMikeLine(lines, true, "现在是三行。",
                "NOW IT'S THREE LINES.");
            AddDjMikeLine(lines, false, "……能做吗？",
                "...CAN YOU DO IT?");
            AddDjMikeLine(lines, true, "发要求。", "SEND THE BRIEF.");
        }
        return lines;
    }

    private DjMikeReplyOption[] HeartbreakReplyOptions(int step)
    {
        if (step == 0)
            return new[]
            {
                DjMikeReply(ProtagonistReplyTone.Deadpan,
                    "看预算。", "DEPENDS ON THE BUDGET."),
                DjMikeReply(ProtagonistReplyTone.Savage,
                    "看病不接。", "WE DON'T DO THERAPY."),
                DjMikeReply(ProtagonistReplyTone.Deadpan,
                    "你先说，我再决定已不已读。",
                    "TALK FIRST. I'LL DECIDE IF I SAW IT.")
            };
        if (step == 1)
            return new[]
            {
                DjMikeReply(ProtagonistReplyTone.Deadpan,
                    "挺彻底。", "CLEAN BREAK."),
                DjMikeReply(ProtagonistReplyTone.Savage,
                    "四年就剩这几句话？",
                    "FOUR YEARS, AND THAT'S ALL YOU GOT?"),
                DjMikeReply(ProtagonistReplyTone.Weird,
                    "那你还剩什么？", "SO WHAT'D SHE LEAVE YOU WITH?")
            };
        return new[]
        {
            DjMikeReply(ProtagonistReplyTone.Weird,
                "这个能写。", "I CAN WORK WITH THAT."),
            DjMikeReply(ProtagonistReplyTone.Savage,
                "终于说到重点了。", "FINALLY. THAT'S THE POINT."),
            DjMikeReply(ProtagonistReplyTone.Deadpan,
                "早这么说能省不少字。",
                "COULD'VE SAVED US A LOT OF WORDS.")
        };
    }

    private void SelectHeartbreakReply(int option, ProtagonistReplyTone tone)
    {
        if (heartbreakDialogueStep < 0 || heartbreakDialogueStep >= 3) return;
        PlayDialogueChoiceConfirm();
        heartbreakDialogueChoices[heartbreakDialogueStep] = option;
        if (tone == ProtagonistReplyTone.Deadpan) protagonistDeadpan++;
        else if (tone == ProtagonistReplyTone.Weird) protagonistWeird++;
        else protagonistSavage++;
        heartbreakDialogueStep++;
        heartbreakDialogueRevealCount = 0;
        heartbreakDialogueNextRevealAt = Time.unscaledTime + .62f;
        phoneScroll = new Vector2(0f, 99999f);
        status = SettingsText("@LASTSEEN_2AM 正在输入……",
            "@LASTSEEN_2AM IS TYPING...");
    }

    private void UpdateHeartbreakDialogueReveal()
    {
        if (!HeartbreakResponsePending() ||
            Time.unscaledTime < heartbreakDialogueNextRevealAt)
            return;
        heartbreakDialogueRevealCount++;
        heartbreakDialogueNextRevealAt = Time.unscaledTime + .78f;
        phoneScroll = new Vector2(0f, 99999f);
        PlayReleaseSfx(releaseTickClip,
            .94f + heartbreakDialogueRevealCount * .018f, .30f);
        if (HeartbreakResponsePending()) return;
        status = heartbreakDialogueStep >= 3
            ? SettingsText("新点歌已送达：HEARTBREAK",
                "NEW REQUEST RECEIVED: HEARTBREAK")
            : SettingsText("@LASTSEEN_2AM 等你回答。",
                "@LASTSEEN_2AM IS WAITING.");
    }

    private bool HeartbreakIntroComplete()
    {
        return heartbreakDialogueStep >= 3 && !HeartbreakResponsePending();
    }

    private bool HeartbreakResponsePending()
    {
        if (heartbreakDialogueStep <= 0) return false;
        return heartbreakDialogueRevealCount <
               HeartbreakResponseLines(heartbreakDialogueStep - 1,
                   heartbreakDialogueChoices[heartbreakDialogueStep - 1]).Count;
    }

    private void ResetHeartbreakDialogue()
    {
        heartbreakDialogueStep = 0;
        for (var index = 0; index < heartbreakDialogueChoices.Length; index++)
            heartbreakDialogueChoices[index] = -1;
        heartbreakDialogueRevealCount = 0;
        heartbreakDialogueNextRevealAt = Time.unscaledTime + .34f;
    }

    private void DrawHeartbreakMissionCard(Rect card, int job)
    {
        var enabled = job == 3;
        DrawPhoneInsetPanel(card,
            enabled ? new Color(.065f, .035f, .072f) :
                new Color(.025f, .023f, .032f), false, false);
        GUI.color = enabled ? beatRose : new Color(.25f, .23f, .29f);
        GUI.DrawTexture(new Rect(card.x + 4f, card.y + 4f, 3f,
            card.height - 8f), whiteTexture);
        var requestTitleStyle = new GUIStyle(phoneContactNameStyle)
        {
            alignment = TextAnchor.MiddleLeft,
            fontSize = 14,
            fontStyle = FontStyle.Bold,
            clipping = TextClipping.Clip,
            padding = new RectOffset(0, 0, 0, 0)
        };
        var requestBodyStyle = new GUIStyle(phoneNavStyle)
        {
            alignment = TextAnchor.MiddleLeft,
            fontSize = 11,
            clipping = TextClipping.Clip,
            padding = new RectOffset(0, 0, 0, 0)
        };
        GUI.color = enabled ? beatRose : new Color(.38f, .36f, .42f);
        GUI.Label(new Rect(card.x + 16f, card.y + 8f,
                card.width - 32f, 22f),
            SettingsText("NEW REQUEST // HEARTBREAK · 失恋",
                "NEW REQUEST // HEARTBREAK"), requestTitleStyle);
        GUI.color = enabled ? Color.white : new Color(.38f, .36f, .42f);
        GUI.Label(new Rect(card.x + 16f, card.y + 31f,
                card.width - 32f, 20f),
            SettingsText("人走了。有些东西还留在原地。",
                "SOMEONE LEFT. SOME THINGS STAYED BEHIND."),
            requestBodyStyle);
        GUI.color = enabled ? beatIce : new Color(.32f, .31f, .36f);
        GUI.Label(new Rect(card.x + 16f, card.y + 52f,
                card.width - 32f, 18f),
            SettingsText("失去 // 回忆 // 放下",
                "LOSS // MEMORY // LETTING GO"), requestBodyStyle);
        GUI.color = Color.white;
        GUI.enabled = enabled;
        if (DrawPhoneActionButton(new Rect(card.x + 14f, card.y + 78f,
                card.width - 28f, 38f),
                SettingsText("开始制作 >", "START MAKING >"), true))
        {
            SelectPhoneJob(3);
            EnterBeatWorkspace(true);
        }
        GUI.enabled = true;
    }

    private void DrawBossDreamInteractiveChat(Rect phone, float contentX,
        float contentWidth)
    {
        UpdateDreamDialogueReveal();
        var conversation = BuildBossDreamConversation();
        var sequencePending = DreamDialogueSequencePending();
        var showFirstChoices = dreamDialogueStep == 0;
        var showSecondChoices = dreamDialogueStep == 1 && !sequencePending;
        const float chatHeight = 292f;
        var scrollArea = new Rect(contentX, phone.y + 187f,
            contentWidth, chatHeight);
        DrawPhoneInsetPanel(scrollArea, new Color(.012f, .012f, .022f),
            false, false);
        var viewport = new Rect(scrollArea.x + 5f, scrollArea.y + 5f,
            scrollArea.width - 10f, scrollArea.height - 10f);
        var viewWidth = contentWidth - 18f;
        var bubbleWidth = viewWidth - 64f;
        var style = new GUIStyle(smallStyle)
        {
            alignment = TextAnchor.UpperLeft,
            fontSize = 13,
            clipping = TextClipping.Clip,
            wordWrap = true,
            padding = new RectOffset(0, 0, 0, 0)
        };
        var heights = new float[conversation.Count];
        var viewHeight = 4f;
        for (var index = 0; index < conversation.Count; index++)
        {
            var textHeight = style.CalcHeight(
                new GUIContent(conversation[index].text), bubbleWidth - 24f);
            heights[index] = Mathf.Max(48f, textHeight + 21f);
            viewHeight += heights[index] + 10f;
        }
        viewHeight = Mathf.Max(viewport.height, viewHeight + 4f);
        phoneScroll = BeginFunctionalVerticalScrollView(viewport, phoneScroll,
            new Rect(0f, 0f, viewWidth, viewHeight));
        var messageY = 4f;
        for (var index = 0; index < conversation.Count; index++)
        {
            var message = conversation[index];
            var bubbleX = message.mine ? viewWidth - bubbleWidth - 5f : 42f;
            var bubble = new Rect(bubbleX, messageY, bubbleWidth,
                heights[index]);
            if (!message.mine)
                DrawContactAvatar(new Rect(3f, messageY + 5f, 34f, 34f),
                    0, true);
            GUI.color = message.mine ? new Color(.16f, .065f, .21f) :
                new Color(.055f, .043f, .073f);
            GUI.DrawTexture(bubble, whiteTexture);
            GUI.color = message.mine ? beatRose : new Color(.43f, .23f, .54f);
            GUI.DrawTexture(new Rect(bubble.x, bubble.y, bubble.width, 1f),
                whiteTexture);
            GUI.DrawTexture(new Rect(message.mine ? bubble.xMax - 3f : bubble.x,
                bubble.y, 3f, bubble.height), whiteTexture);
            GUI.color = Color.white;
            GUI.Label(new Rect(bubble.x + 12f, bubble.y + 7f,
                    bubble.width - 24f, bubble.height - 16f),
                message.text, style);
            messageY += bubble.height + 10f;
        }
        EndFunctionalVerticalScrollView(viewport, ref phoneScroll, viewHeight);

        if (sequencePending)
        {
            DrawPhoneTypingIndicator(new Rect(contentX, phone.y + 489f,
                contentWidth, 42f), SettingsText("老板", "BOSS"));
            return;
        }

        if (showFirstChoices || showSecondChoices)
        {
            var options = DreamReplyOptions(showFirstChoices ? 0 : 1);
            var optionY = phone.y + 489f;
            for (var option = 0; option < options.Length; option++)
            {
                var rect = new Rect(contentX, optionY + option * 42f,
                    contentWidth, 38f);
                if (!DrawDjMikeReplyButton(rect, options[option], option))
                    continue;
                SelectDreamReply(option, options[option].tone);
                return;
            }
            return;
        }

        if (DreamIntroComplete())
        {
            var job = NextAvailableTaskForPublisher(0);
            DrawPhoneContactMissionCard(new Rect(contentX, phone.y + 489f,
                contentWidth, 126f), job);
        }
    }

    private void DrawPhoneTypingIndicator(Rect rect, string speaker)
    {
        DrawPhoneInsetPanel(rect, new Color(.045f, .036f, .060f),
            false, false);
        var dots = new string('.', 1 +
            Mathf.FloorToInt(Time.unscaledTime * 4f) % 3);
        GUI.color = beatLavender;
        GUI.Label(new Rect(rect.x + 14f, rect.y + 4f,
                rect.width - 28f, rect.height - 8f),
            SettingsText($"{speaker} 正在输入{dots}",
                $"{speaker} IS TYPING{dots}"), phoneNavStyle);
        GUI.color = Color.white;
    }

    private List<DjMikeChatLine> BuildBossDreamConversation()
    {
        var result = new List<DjMikeChatLine>();
        var oldMessages = publisherChatMessages[0];
        for (var index = 0; index < oldMessages.Length; index++)
        {
            var split = oldMessages[index].IndexOf('|');
            result.Add(new DjMikeChatLine
            {
                mine = oldMessages[index].StartsWith("ME|",
                    StringComparison.Ordinal),
                text = Loc(oldMessages[index].Substring(split + 1))
            });
        }
        AddDjMikeLine(result, false,
            "两首了。\n居然真有人听。",
            "TWO TRACKS IN.\nSOMEHOW, PEOPLE ARE ACTUALLY LISTENING.");
        if (dreamDialogueStep <= 0) return result;
        AddDreamChoice(result, 0);
        var firstSequence = DreamFirstResponseLines(dreamDialogueChoices[0]);
        AddRevealedDreamLines(result, firstSequence,
            dreamDialogueStep == 1 ? dreamDialogueRevealCount : firstSequence.Count);
        if (dreamDialogueStep <= 1) return result;
        AddDreamChoice(result, 1);
        var secondSequence = DreamSecondResponseLines(dreamDialogueChoices[1]);
        AddRevealedDreamLines(result, secondSequence, dreamDialogueRevealCount);
        return result;
    }

    private void AddDreamChoice(List<DjMikeChatLine> lines, int step)
    {
        var choice = dreamDialogueChoices[step];
        if (choice < 0) return;
        lines.Add(new DjMikeChatLine
        {
            mine = true,
            text = DreamReplyOptions(step)[choice].text
        });
    }

    private static void AddRevealedDreamLines(List<DjMikeChatLine> target,
        List<DjMikeChatLine> source, int count)
    {
        for (var index = 0; index < Mathf.Min(count, source.Count); index++)
            target.Add(source[index]);
    }

    private List<DjMikeChatLine> DreamFirstResponseLines(int choice)
    {
        var lines = new List<DjMikeChatLine>();
        if (choice == 0)
        {
            AddDjMikeLine(lines, false, "我这是在夸你。",
                "THAT WAS A COMPLIMENT.");
            AddDjMikeLine(lines, true, "听着不像。", "WORK ON IT.");
        }
        else if (choice == 1)
        {
            AddDjMikeLine(lines, false, "几千个人一起手滑？",
                "A FEW THOUSAND MISCLICKS?");
            AddDjMikeLine(lines, true, "互联网很危险。",
                "INTERNET'S A DANGEROUS PLACE.");
        }
        else
        {
            AddDjMikeLine(lines, false, "你就没什么感觉？",
                "YOU DON'T FEEL ANYTHING?");
            AddDjMikeLine(lines, true, "有。", "I DO.");
            AddDjMikeLine(lines, false, "什么？", "WHAT?");
            AddDjMikeLine(lines, true, "播放量还能再高点。",
                "NUMBERS COULD BE HIGHER.");
        }
        AddDjMikeLine(lines, false, "行。\n那我问你个事。",
            "ALRIGHT.\nLEMME ASK YOU SOMETHING.");
        AddDjMikeLine(lines, false,
            "假如这事真让你做起来了——\n你想走到哪？",
            "SAY THIS ACTUALLY WORKS OUT—\nHOW FAR YOU TRYNA TAKE IT?");
        return lines;
    }

    private List<DjMikeChatLine> DreamSecondResponseLines(int choice)
    {
        var lines = new List<DjMikeChatLine>();
        if (choice == 0)
        {
            AddDjMikeLine(lines, false, "你现在才刚从地下室起步。",
                "YOU'RE LITERALLY STARTING FROM A BASEMENT.");
            AddDjMikeLine(lines, true, "所以只能往上。",
                "EXACTLY. ONLY WAY IS UP.");
            AddDjMikeLine(lines, false, "……行。", "...ALRIGHT.");
        }
        else if (choice == 1)
        {
            AddDjMikeLine(lines, false, "这就叫梦想？",
                "THAT'S YOUR DREAM?");
            AddDjMikeLine(lines, true, "你先看看房租。",
                "YOU SEEN RENT LATELY?");
            AddDjMikeLine(lines, false, "有道理。", "FAIR.");
        }
        else
        {
            AddDjMikeLine(lines, false, "楼上是牙医。",
                "UPSTAIRS IS A DENTIST.");
            AddDjMikeLine(lines, true, "至少有窗。", "THEY GOT WINDOWS.");
            AddDjMikeLine(lines, false, "你的梦想挺具体。",
                "WEIRDLY SPECIFIC DREAM.");
        }
        AddDjMikeLine(lines, false, "行。\n别跟我吹了。",
            "ALRIGHT.\nQUIT TALKING.");
        AddDjMikeLine(lines, false, "写进歌里。", "PUT IT IN A TRACK.");
        return lines;
    }

    private DjMikeReplyOption[] DreamReplyOptions(int step)
    {
        if (step == 0)
            return new[]
            {
                DjMikeReply(ProtagonistReplyTone.Savage,
                    "注意措辞。", "WATCH YOUR TONE."),
                DjMikeReply(ProtagonistReplyTone.Weird,
                    "他们可能手滑了。", "COULD'VE BEEN A MISCLICK."),
                DjMikeReply(ProtagonistReplyTone.Deadpan,
                    "然后呢？", "AND?")
            };
        return new[]
        {
            DjMikeReply(ProtagonistReplyTone.Savage,
                "最高点。", "ALL THE WAY TO THE TOP."),
            DjMikeReply(ProtagonistReplyTone.Deadpan,
                "先搬出地下室。", "OUTTA THIS BASEMENT FIRST."),
            DjMikeReply(ProtagonistReplyTone.Weird,
                "楼上。", "UPSTAIRS.")
        };
    }

    private void SelectDreamReply(int option, ProtagonistReplyTone tone)
    {
        if (dreamDialogueStep < 0 || dreamDialogueStep >= 2) return;
        PlayDialogueChoiceConfirm();
        dreamDialogueChoices[dreamDialogueStep] = option;
        // The first reply contributes to the protagonist's conversational
        // personality. The second reply is stored separately as ambition and
        // must not distort the deadpan/weird/savage profile.
        if (dreamDialogueStep == 0)
        {
            if (tone == ProtagonistReplyTone.Deadpan) protagonistDeadpan++;
            else if (tone == ProtagonistReplyTone.Weird) protagonistWeird++;
            else protagonistSavage++;
        }
        if (dreamDialogueStep == 1)
        {
            dreamAmbitionChoice = option == 0 ? DreamAmbitionChoice.Top :
                option == 1 ? DreamAmbitionChoice.LeaveBasement :
                DreamAmbitionChoice.Upstairs;
            DemoPreferences.SaveDreamAmbitionChoice((int)dreamAmbitionChoice);
        }
        dreamDialogueStep++;
        dreamDialogueRevealCount = 0;
        dreamDialogueNextRevealAt = Time.unscaledTime +
            (dreamDialogueStep == 2 && option == 0 ? 1f : .62f);
        phoneScroll = new Vector2(0f, 99999f);
        status = SettingsText("老板正在输入……", "BOSS IS TYPING...");
    }

    private void PlayDialogueChoiceConfirm()
    {
        if (dialogueChoiceConfirmClip == null)
            dialogueChoiceConfirmClip = Resources.Load<AudioClip>(
                "Audio/UI/DialogueChoiceConfirm");
        PlayReleaseSfx(dialogueChoiceConfirmClip, 1f, .78f);
    }

    private void UpdateDreamDialogueReveal()
    {
        if (dreamDialogueStep <= 0 || !DreamDialogueSequencePending() ||
            Time.unscaledTime < dreamDialogueNextRevealAt)
            return;
        dreamDialogueRevealCount++;
        dreamDialogueNextRevealAt = Time.unscaledTime +
            (dreamDialogueStep == 1 ? .68f : .72f);
        phoneScroll = new Vector2(0f, 99999f);
        PlayReleaseSfx(releaseTickClip, .92f + dreamDialogueRevealCount * .025f,
            .30f);
        if (DreamDialogueSequencePending()) return;
        if (dreamDialogueStep == 2)
        {
            taskUnread = true;
            contactsUnread = true;
            PlayReleaseSfx(releaseRewardClip, 1.08f, .72f);
            status = SettingsText("NEW TRACK // DREAM // 梦想",
                "NEW TRACK // DREAM");
        }
        else
        {
            status = SettingsText("老板等你回答。", "BOSS IS WAITING.");
        }
    }

    private bool DreamDialogueSequencePending()
    {
        if (dreamDialogueStep == 1)
            return dreamDialogueRevealCount <
                   DreamFirstResponseLines(dreamDialogueChoices[0]).Count;
        if (dreamDialogueStep == 2)
            return dreamDialogueRevealCount <
                   DreamSecondResponseLines(dreamDialogueChoices[1]).Count;
        return false;
    }

    private bool DreamIntroComplete()
    {
        return dreamDialogueStep >= 2 && !DreamDialogueSequencePending();
    }

    private string PhoneMissionSummary(int job)
    {
        if (job == 0)
            return Loc("phone.contact.job.still_alive");
        if (job == 1)
            return Loc("phone.contact.job.street_story");
        return BriefDescriptionAt(job);
    }

    private void DrawPhoneMissionCassette(Rect rect, bool enabled)
    {
        var edge = enabled ? beatLavender : new Color(.20f, .18f, .23f);
        GUI.color = new Color(.012f, .010f, .018f);
        GUI.DrawTexture(rect, whiteTexture);
        GUI.color = edge;
        GUI.DrawTexture(new Rect(rect.x, rect.y, rect.width, 2f), whiteTexture);
        GUI.DrawTexture(new Rect(rect.x, rect.yMax - 2f, rect.width, 2f), whiteTexture);
        GUI.DrawTexture(new Rect(rect.x, rect.y, 2f, rect.height), whiteTexture);
        GUI.DrawTexture(new Rect(rect.xMax - 2f, rect.y, 2f, rect.height), whiteTexture);
        var tape = new Rect(rect.x + 9f, rect.y + 14f, rect.width - 18f,
            rect.height - 25f);
        GUI.color = enabled ? new Color(.19f, .10f, .25f) :
            new Color(.055f, .050f, .065f);
        GUI.DrawTexture(tape, whiteTexture);
        GUI.color = enabled ? beatRose : new Color(.19f, .17f, .21f);
        GUI.DrawTexture(new Rect(tape.x + 6f, tape.y + 6f,
            tape.width - 12f, 4f), whiteTexture);
        for (var reel = 0; reel < 2; reel++)
        {
            var center = new Vector2(tape.x + 13f + reel * (tape.width - 26f),
                tape.y + 21f);
            GUI.color = new Color(.035f, .030f, .043f);
            GUI.DrawTexture(new Rect(center.x - 7f, center.y - 7f, 14f, 14f),
                whiteTexture);
            GUI.color = enabled ? beatIce : new Color(.18f, .17f, .20f);
            GUI.DrawTexture(new Rect(center.x - 2f, center.y - 2f, 4f, 4f),
                whiteTexture);
        }
        GUI.color = Color.white;
    }

    private void DrawDissContactChat(Rect phone)
    {
        if (!specialDissActive && !dissOpponentProfilePrepared)
            SelectDissOpponentProfile();
        RefreshDissWeaknessDisplayData();
        var contentX = phone.x + 30f;
        var contentWidth = phone.width - 60f;
        if (DrawPhoneActionButton(new Rect(contentX, phone.y + 106f, 92f, 34f),
                Loc("phone.contact.back")))
        {
            phoneAppPage = 1;
            phoneScroll = Vector2.zero;
            return;
        }

        DrawDissAvatar(new Rect(contentX + 102f, phone.y + 104f, 54f, 54f), false);
        GUI.Label(new Rect(contentX + 166f, phone.y + 103f, contentWidth - 166f, 30f),
            Loc("contact.diss.name"), phoneContactNameStyle);
        var contactMetaStyle = new GUIStyle(smallStyle)
        {
            fontSize = UsesEnglishContent() ? 10 : 11,
            alignment = TextAnchor.UpperLeft,
            clipping = TextClipping.Clip,
            wordWrap = true,
            padding = new RectOffset(0, 0, 0, 0)
        };
        GUI.Label(new Rect(contentX + 166f, phone.y + 134f, contentWidth - 166f, 46f),
            Loc("contact.diss.role"), contactMetaStyle);

        var messagePanel = new Rect(contentX, phone.y + 188f, contentWidth, 103f);
        DrawPhoneInsetPanel(messagePanel, new Color(.055f, .026f, .045f), false, false);
        GUI.color = warning;
        GUI.DrawTexture(new Rect(messagePanel.x + 3f, messagePanel.y + 3f, 3f,
            messagePanel.height - 6f), whiteTexture);
        GUI.color = Color.white;
        var dissRulesStyle = new GUIStyle(smallStyle)
        {
            fontSize = 11,
            alignment = TextAnchor.UpperLeft,
            clipping = TextClipping.Clip,
            wordWrap = true,
            padding = new RectOffset(0, 0, 0, 0)
        };
        GUI.Label(new Rect(messagePanel.x + 18f, messagePanel.y + 10f,
                messagePanel.width - 36f, messagePanel.height - 20f),
            LocFormat("contact.diss.rules", DissOpponent),
            dissRulesStyle);

        GUI.Label(new Rect(contentX, phone.y + 294f, contentWidth, 24f),
            Loc("contact.diss.dossier"), subtitleStyle);
        var dossierStyle = new GUIStyle(smallStyle)
        {
            fontSize = UsesEnglishContent() ? 11 : 12,
            wordWrap = false,
            clipping = TextClipping.Clip,
            alignment = TextAnchor.MiddleLeft,
            padding = new RectOffset(0, 0, 0, 0)
        };
        var dossierIndexStyle = new GUIStyle(phoneNavStyle)
        {
            fontSize = 11,
            fontStyle = FontStyle.Bold,
            wordWrap = false,
            clipping = TextClipping.Clip,
            alignment = TextAnchor.MiddleCenter,
            padding = new RectOffset(0, 0, 0, 0)
        };
        for (var i = 0; i < dissWeakPointLabels.Length; i++)
        {
            var dossier = new Rect(contentX, phone.y + 322f + i * 61f,
                contentWidth, 56f);
            DrawPhoneInsetPanel(dossier, new Color(.035f, .027f, .044f), false, false);
            GUI.color = warning;
            GUI.DrawTexture(new Rect(dossier.x + 11f,
                dossier.center.y - 3f, 6f, 6f), whiteTexture);
            GUI.Label(new Rect(dossier.x + 23f, dossier.y + 5f,
                    27f, dossier.height - 10f), $"0{i + 1}",
                dossierIndexStyle);
            GUI.color = Color.white;
            DrawDissDossierCopy(new Rect(dossier.x + 54f, dossier.y + 5f,
                    dossier.width - 68f, dossier.height - 10f),
                dissWeakPointLabels[i], dossierStyle);
        }

        if (DrawPhoneActionButton(new Rect(contentX, phone.y + 514f, contentWidth, 48f),
                Loc("contact.diss.accept"), true))
            StartDissBattle();
    }

    private void DrawDissDossierCopy(Rect rect, string text, GUIStyle style)
    {
        // Unity measures a wrapped line using the primary pixel font, while
        // Chinese glyphs come from a taller fallback font. Drawing the entire
        // paragraph in one label therefore lets the fallback glyphs collide.
        // Lay out and draw each visual line separately with an explicit pitch.
        var maxLines = 3;
        var lines = WrapDissDossierCopy(text, style, rect.width);
        while (lines.Count > maxLines && style.fontSize > 9)
        {
            style.fontSize--;
            lines = WrapDissDossierCopy(text, style, rect.width);
        }

        if (lines.Count > maxLines)
        {
            lines.RemoveRange(maxLines, lines.Count - maxLines);
            lines[maxLines - 1] = FitDissDossierEllipsis(
                lines[maxLines - 1], style, rect.width);
        }

        var linePitch = UsesEnglishContent()
            ? Mathf.Max(14f, style.fontSize + 3f)
            : Mathf.Max(17f, style.fontSize + 5f);
        var totalHeight = lines.Count * linePitch;
        var y = rect.y + Mathf.Max(0f, (rect.height - totalHeight) * .5f);
        for (var index = 0; index < lines.Count; index++)
        {
            GUI.Label(new Rect(rect.x, y + index * linePitch,
                rect.width, linePitch), lines[index], style);
        }
    }

    private static List<string> WrapDissDossierCopy(string text,
        GUIStyle style, float width)
    {
        var lines = new List<string>();
        var remaining = (text ?? string.Empty).Trim();
        while (remaining.Length > 0)
        {
            if (style.CalcSize(new GUIContent(remaining)).x <= width)
            {
                lines.Add(remaining);
                break;
            }

            var low = 1;
            var high = remaining.Length;
            while (low < high)
            {
                var middle = (low + high + 1) / 2;
                var candidate = remaining.Substring(0, middle);
                if (style.CalcSize(new GUIContent(candidate)).x <= width)
                    low = middle;
                else
                    high = middle - 1;
            }

            var take = Mathf.Max(1, low);
            if (take < remaining.Length)
            {
                var lastSpace = remaining.LastIndexOf(' ', take - 1, take);
                if (lastSpace >= Mathf.Max(1, take / 2)) take = lastSpace;
            }
            lines.Add(remaining.Substring(0, take).TrimEnd());
            remaining = remaining.Substring(take).TrimStart();
        }
        if (lines.Count == 0) lines.Add(string.Empty);
        return lines;
    }

    private static string FitDissDossierEllipsis(string text,
        GUIStyle style, float width)
    {
        const string ellipsis = "…";
        var fitted = (text ?? string.Empty).TrimEnd();
        while (fitted.Length > 0 &&
               style.CalcSize(new GUIContent(fitted + ellipsis)).x > width)
            fitted = fitted.Substring(0, fitted.Length - 1).TrimEnd();
        return fitted + ellipsis;
    }

    private void DrawDissAvatar(Rect rect, bool player)
    {
        GUI.color = new Color(.018f, .012f, .024f);
        GUI.DrawTexture(rect, whiteTexture);
        var fighterSheet = player
            ? dissPlayerFramesTexture
            : dissOpponentFramesTexture;
        if (fighterSheet != null)
        {
            var rim = player ? beatIce : warning;
            GUI.color = new Color(rim.r, rim.g, rim.b, .18f);
            GUI.DrawTexture(new Rect(rect.x + 2f, rect.y + 2f,
                rect.width - 4f, rect.height - 4f), whiteTexture);
            GUI.color = new Color(.005f, .009f, .017f, 1f);
            GUI.DrawTexture(new Rect(rect.x + 4f, rect.y + 4f,
                rect.width - 8f, rect.height - 8f), whiteTexture);

            // Use the upper body of the first animation frame so every card
            // matches the full-body fighter seen in the arena. The fixed hero
            // stays anonymous here too: the hood interior contains no face.
            GUI.color = Color.white;
            GUI.DrawTextureWithTexCoords(new Rect(rect.x + 3f, rect.y + 3f,
                    rect.width - 6f, rect.height - 6f), fighterSheet,
                new Rect(0f, .34f, .25f, .54f), true);
            GUI.color = Color.white;
            return;
        }

        GUI.color = player ? new Color(.20f, .10f, .30f) : new Color(.25f, .045f, .085f);
        GUI.DrawTexture(new Rect(rect.x + rect.width * .18f, rect.y + rect.height * .14f,
            rect.width * .64f, rect.height * .62f), whiteTexture);
        GUI.color = new Color(.035f, .025f, .045f);
        GUI.DrawTexture(new Rect(rect.x + rect.width * .10f, rect.y + rect.height * .08f,
            rect.width * .80f, rect.height * .34f), whiteTexture);
        GUI.color = player ? acid : warning;
        GUI.DrawTexture(new Rect(rect.x + rect.width * .30f, rect.y + rect.height * .46f,
            rect.width * .12f, rect.height * .08f), whiteTexture);
        GUI.DrawTexture(new Rect(rect.x + rect.width * .58f, rect.y + rect.height * .46f,
            rect.width * .12f, rect.height * .08f), whiteTexture);
        GUI.color = new Color(.07f, .035f, .08f);
        GUI.DrawTexture(new Rect(rect.x + rect.width * .12f, rect.y + rect.height * .76f,
            rect.width * .76f, rect.height * .18f), whiteTexture);
        GUI.color = Color.white;
    }

    private void StartDissBattle()
    {
        if (!completedTasks[2])
        {
            status = SettingsText(
                "先完成第三首任务《DREAM》，地下擂台才会开放。",
                "FINISH THE THIRD JOB, DREAM, TO UNLOCK THE DISS ARENA.");
            return;
        }

        if (!specialDissActive && !dissOpponentProfilePrepared)
            SelectDissOpponentProfile();
        RefreshDissWeaknessDisplayData();
        EnsureDissFighterVisualResources();

        StopOpponentDissVoice();
        ResetDissMicMeter();
        dissBattleGeneration++;
        phoneOpen = false;
        dissBattleOpen = true;
        dissBattleRound = 0;
        dissBattlePhase = 0;
        dissPlayerCrowd = 100;
        dissOpponentCrowd = 100;
        dissBattleBars = "";
        dissBattleLog = SettingsText(
            "主持人：不设回合上限。谁先把对方支持度打到零，谁赢。",
            "HOST: NO ROUND LIMIT. FIRST TO LOSE ALL CROWD SUPPORT LOSES.");
        dissOpponentLastBar = "";
        dissLastDamage = 0;
        dissLastWeakHits = 0;
        dissLastRhymeHits = 0;
        dissPreviewDamage = 0;
        dissPreviewWeakHits = 0;
        dissPreviewRhymeHits = 0;
        dissPreviewWordplay = 0;
        dissPreviewAnalysis = null;
        dissSemanticAnalysisGeneration++;
        dissTranscriptReady = false;
        dissTranscriptScroll = Vector2.zero;
        dissPreviousLyricGuide = transcriptionUsesLyricGuide;
        transcriptionUsesLyricGuide = false;
        dissRewardClaimed = false;
        StartDissBattleMusic();
        // Diss battles are text-only. Do not reserve or warm up the microphone.
        status = SettingsText("地下 DISS 战已开始 · 本场输赢不影响主线任务",
            "UNDERGROUND DISS STARTED · THIS MATCH DOES NOT BLOCK THE MAIN STORY");
    }

    private void CloseDissBattle()
    {
        dissBattleGeneration++;
        StopOpponentDissVoice();
        CancelDissRecording();
        RestoreStudioBeatAfterDiss();
        transcriptionUsesLyricGuide = dissPreviousLyricGuide;
        dissBattleOpen = false;
        dissBattlePhase = 0;
        if (!specialDissActive)
            dissOpponentProfilePrepared = false;
        phoneOpen = true;
        phoneAppPage = 1;
        selectedPublisher = DissContactIndex;
        phoneScroll = Vector2.zero;
        status = SettingsText("已离开地下擂台 · 节目组正在剪掉最危险的部分",
            "LEFT THE ARENA · THE CREW IS CUTTING THE MOST DANGEROUS PARTS");
    }

    private void DrawDissStageBattle()
    {
        var showingDefeat = dissBattlePhase == 2 && !DissPlayerWon() &&
                            dissBattleDefeatPlateTexture != null;
        var stagePlate = showingDefeat
            ? dissBattleDefeatPlateTexture
            : dissBattleStagePlateTexture;
        GUI.color = Color.white;
        GUI.DrawTexture(DissPlateRect(0f, 0f, 1672f, 941f),
            stagePlate, ScaleMode.StretchToFill);

        DrawDissStageTopHud();
        if (!showingDefeat)
        {
            DrawDissStageVersus();
            DrawDissStageFighters();
            DrawDissStageMusicAttack();
            DrawDissStageForegroundCrowd();
        }

        if (dissBattlePhase == 0)
            DrawDissStageRecordingDeck();
        else if (dissBattlePhase == 1)
            DrawDissStageProcessing();
        else
            DrawDissStageResult();

        var exit = DissPlateRect(13f, 12f, 54f, 46f);
        var exitStyle = new GUIStyle(phoneNavStyle)
        {
            fontSize = 15,
            fontStyle = FontStyle.Bold,
            normal = { textColor = new Color(.86f, .72f, .66f) }
        };
        GUI.Label(exit, "×", exitStyle);
        UseHandCursor(exit);
        if (GUI.Button(exit, new GUIContent("", SettingsText(
                "离开地下擂台", "LEAVE THE UNDERGROUND BATTLE")), GUIStyle.none))
            CloseDissBattle();
        GUI.color = Color.white;
    }

    private void DrawDissStageTopHud()
    {
        var nameStyle = new GUIStyle(phoneContactNameStyle)
        {
            fontSize = 17,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleLeft,
            clipping = TextClipping.Clip,
            wordWrap = false
        };
        var playerName = DissPlateRect(58f, 62f, 510f, 44f);
        var opponentName = DissPlateRect(1100f, 62f, 510f, 44f);
        GUI.color = new Color(.005f, .008f, .014f, .93f);
        GUI.DrawTexture(playerName, whiteTexture);
        GUI.DrawTexture(opponentName, whiteTexture);
        GUI.color = Color.white;
        nameStyle.normal.textColor = beatIce;
        GUI.Label(playerName, $"{DisplayPlayerId()} // UNDERGO", nameStyle);
        nameStyle.alignment = TextAnchor.MiddleRight;
        nameStyle.normal.textColor = warning;
        GUI.Label(opponentName, DissOpponent + " // " + DissOpponentTag,
            nameStyle);

        DrawDissStageHealth(DissPlateRect(65f, 111f, 468f, 39f),
            dissPlayerCrowd, new Color(.16f, .74f, .86f),
            Time.unscaledTime < dissPlayerHitUntil);
        DrawDissStageHealth(DissPlateRect(1120f, 111f, 492f, 39f),
            dissOpponentCrowd, new Color(.86f, .14f, .25f),
            Time.unscaledTime < dissOpponentHitUntil);

        var roundRect = DissPlateRect(746f, 252f, 181f, 60f);
        GUI.color = new Color(.025f, .006f, .011f, .96f);
        GUI.DrawTexture(new Rect(roundRect.x + 5f, roundRect.y + 5f,
            roundRect.width - 10f, roundRect.height - 10f), whiteTexture);
        GUI.color = Color.white;
        var roundStyle = new GUIStyle(phoneContactNameStyle)
        {
            fontSize = 16,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleCenter,
            normal = { textColor = warning }
        };
        GUI.Label(roundRect, dissBattlePhase == 2
            ? SettingsText("结果", "RESULT")
            : $"ROUND {dissBattleRound + 1}", roundStyle);
    }

    private void DrawDissStageHealth(Rect rect, int value, Color fill,
        bool hit)
    {
        GUI.color = new Color(.002f, .008f, .012f, .98f);
        GUI.DrawTexture(rect, whiteTexture);
        const int segments = 10;
        var gap = 4f;
        var inset = 5f;
        var width = (rect.width - inset * 2f - gap * (segments - 1)) / segments;
        var lit = Mathf.CeilToInt(Mathf.Clamp(value, 0, 100) / 10f);
        for (var index = 0; index < segments; index++)
        {
            var segment = new Rect(rect.x + inset + index * (width + gap),
                rect.y + 5f, width, rect.height - 10f);
            GUI.color = index < lit
                ? hit && Mathf.Repeat(Time.unscaledTime * 12f, 1f) > .5f
                    ? Color.Lerp(fill, Color.white, .36f)
                    : fill
                : new Color(.055f, .065f, .075f, .92f);
            GUI.DrawTexture(segment, whiteTexture);
            if (index < lit)
            {
                GUI.color = new Color(1f, 1f, 1f, .22f);
                GUI.DrawTexture(new Rect(segment.x + 2f, segment.y + 2f,
                    segment.width - 4f, 2f), whiteTexture);
            }
        }
        GUI.color = Color.white;
    }

    private void DrawDissStageVersus()
    {
        var versus = new GUIStyle(titleStyle)
        {
            fontSize = 60,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleCenter,
            normal = { textColor = new Color(1f, .24f, .28f, .90f) }
        };
        GUI.Label(DissPlateRect(710f, 338f, 252f, 140f), "VS", versus);
    }

    private void DrawDissStageFighters()
    {
        DrawDissStageFighter(dissPlayerFramesTexture,
            DissPlateRect(244f, 166f, 334f, 462f), true,
            dissBattlePhase == 0,
            dissPlayerHitUntil);
        DrawDissStageFighter(dissOpponentFramesTexture,
            DissPlateRect(1082f, 166f, 334f, 462f), false,
            dissBattlePhase == 1,
            dissOpponentHitUntil);
    }

    private void DrawDissStageFighter(Texture2D sheet, Rect slot, bool player,
        bool active, float hitUntil)
    {
        if (sheet == null) return;
        var hit = Time.unscaledTime < hitUntil;
        var speed = active ? 7.2f : 2.1f;
        var frame = Mathf.FloorToInt(Time.unscaledTime * speed +
                                    (player ? 0f : 1f)) % 4;
        var bob = active ? Mathf.Round(Mathf.Sin(Time.unscaledTime * speed) * 2f) : 0f;
        var hitProgress = hit
            ? 1f - Mathf.Clamp01((hitUntil - Time.unscaledTime) / .62f)
            : 0f;
        var recoilCurve = hit ? Mathf.Sin(hitProgress * Mathf.PI) : 0f;
        var recoil = recoilCurve * (player ? -24f : 24f);
        var shake = hit
            ? Mathf.Sin(hitProgress * Mathf.PI * 8f) * (1f - hitProgress) * 8f
            : 0f;
        var squash = hit ? 1f - recoilCurve * .07f : 1f;
        var fighter = new Rect(slot.x + recoil + shake,
            slot.y + bob + recoilCurve * 12f, slot.width,
            slot.height * squash);
        GUI.color = hit && Mathf.Repeat(Time.unscaledTime * 14f, 1f) > .5f
            ? new Color(1f, .70f, .70f)
            : Color.white;
        GUI.DrawTextureWithTexCoords(fighter, sheet,
            new Rect(frame * .25f, .14f, .25f, .72f), true);
        GUI.color = Color.white;
    }

    private void DrawDissStageMusicAttack()
    {
        if (dissNoteArrowTexture == null || dissNoteImpactFramesTexture == null)
            return;
        var elapsed = Time.unscaledTime - dissKnifeStartedAt;
        const float flightDuration = .72f;
        const float impactDuration = .56f;
        if (elapsed < 0f || elapsed > flightDuration + impactDuration) return;

        var attacksOpponent = dissKnifeTargetsOpponent;
        var attackColor = attacksOpponent
            ? new Color(.16f, .78f, 1f)
            : new Color(1f, .10f, .20f);
        var arrowTexture = attacksOpponent || dissEnemyNoteArrowTexture == null
            ? dissNoteArrowTexture : dissEnemyNoteArrowTexture;
        var impactTexture = attacksOpponent ||
                            dissEnemyNoteImpactFramesTexture == null
            ? dissNoteImpactFramesTexture : dissEnemyNoteImpactFramesTexture;
        var from = DissStagePoint(attacksOpponent
            ? new Vector2(520f, 394f)
            : new Vector2(1152f, 392f));
        var to = DissStagePoint(attacksOpponent
            ? new Vector2(1162f, 338f)
            : new Vector2(506f, 340f));

        if (elapsed < flightDuration)
        {
            var progress = Mathf.SmoothStep(0f, 1f, elapsed / flightDuration);
            var control = (from + to) * .5f +
                          (attacksOpponent ? Vector2.up * 52f :
                              Vector2.down * 34f);
            var point = DissStageBezier(from, control, to, progress);
            var arrowRect = new Rect(point.x - 112f, point.y - 25f, 224f, 50f);
            var sourceRect = attacksOpponent ? new Rect(0f, 0f, 1f, 1f)
                : new Rect(1f, 0f, -1f, 1f);
            var entrance = Mathf.SmoothStep(0f, 1f,
                Mathf.Min(1f, elapsed * 9f));

            // Three delayed copies give the note arrow a readable direction
            // even during a fast exchange. Their hue always belongs to the
            // attacker: player blue, opponent red.
            for (var trail = 3; trail >= 1; trail--)
            {
                var trailProgress = Mathf.Max(0f, progress - trail * .055f);
                var trailPoint = DissStageBezier(from, control, to,
                    trailProgress);
                var trailScale = 1f - trail * .07f;
                var trailRect = new Rect(trailPoint.x - 112f * trailScale,
                    trailPoint.y - 25f * trailScale,
                    224f * trailScale, 50f * trailScale);
                GUI.color = new Color(attackColor.r, attackColor.g,
                    attackColor.b, entrance * (.22f - trail * .04f));
                GUI.DrawTextureWithTexCoords(trailRect, arrowTexture,
                    sourceRect, true);
            }
            GUI.color = new Color(1f, 1f, 1f, entrance);
            GUI.DrawTextureWithTexCoords(arrowRect, arrowTexture,
                sourceRect, true);

            var sparkFade = Mathf.Sin(progress * Mathf.PI);
            for (var spark = 0; spark < 6; spark++)
            {
                var offset = (spark + 1) * 13f;
                var direction = attacksOpponent ? -1f : 1f;
                var sparkX = point.x + direction * offset;
                var sparkY = point.y + Mathf.Sin(spark * 2.17f) * 13f;
                GUI.color = new Color(attackColor.r, attackColor.g,
                    attackColor.b, sparkFade * (.72f - spark * .08f));
                GUI.DrawTexture(new Rect(Mathf.Round(sparkX),
                    Mathf.Round(sparkY), spark % 2 == 0 ? 4f : 2f,
                    spark % 2 == 0 ? 4f : 2f), whiteTexture);
            }
            GUI.color = Color.white;
        }
        else
        {
            var impactProgress = Mathf.Clamp01(
                (elapsed - flightDuration) / impactDuration);
            var frame = Mathf.Clamp(Mathf.FloorToInt(impactProgress * 4f), 0, 3);
            var pulse = 1f + Mathf.Sin(impactProgress * Mathf.PI) * .18f;
            var impactRect = new Rect(to.x - 78f * pulse, to.y - 78f * pulse,
                156f * pulse, 156f * pulse);
            GUI.color = Color.white;
            GUI.DrawTextureWithTexCoords(impactRect, impactTexture,
                new Rect(frame * .25f, 0f, .25f, 1f), true);

            var ringProgress = Mathf.SmoothStep(0f, 1f, impactProgress);
            var ringSize = Mathf.Lerp(88f, 205f, ringProgress);
            GUI.color = new Color(attackColor.r, attackColor.g,
                attackColor.b, (1f - impactProgress) * .84f);
            DrawOutline(new Rect(to.x - ringSize * .5f,
                to.y - ringSize * .5f, ringSize, ringSize),
                impactProgress < .30f ? 3f : 1f);

            var damageStyle = new GUIStyle(titleStyle)
            {
                fontSize = 21,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter,
                normal = { textColor = attackColor }
            };
            var numberOffset = attacksOpponent ? 58f : -58f;
            GUI.Label(new Rect(to.x + numberOffset - 48f, to.y - 88f, 96f, 34f),
                $"-{dissLastDamage:00}", damageStyle);
        }
        GUI.color = Color.white;
    }

    private Vector2 DissStagePoint(Vector2 point)
    {
        var mapped = DissPlateRect(point.x, point.y, 1f, 1f);
        return new Vector2(mapped.x, mapped.y);
    }

    private static Vector2 DissStageBezier(Vector2 from, Vector2 control,
        Vector2 to, float progress)
    {
        var inverse = 1f - progress;
        return inverse * inverse * from + 2f * inverse * progress * control +
               progress * progress * to;
    }

    private void DrawDissStageForegroundCrowd()
    {
        if (dissForegroundCrowdFramesTexture == null) return;
        var energy = isRecording || dissBattlePhase == 1 ? 6.2f : 3.5f;
        var frame = Mathf.FloorToInt(Time.unscaledTime * energy) % 4;
        var bob = Mathf.Round(Mathf.Max(0f,
            Mathf.Sin(Time.unscaledTime * energy)) * 3f);
        GUI.color = new Color(1f, 1f, 1f, .97f);
        for (var group = 0; group < 3; group++)
        {
            var groupFrame = (frame + group) % 4;
            GUI.DrawTextureWithTexCoords(
                DissPlateRect(group * 557f - 1f, 492f - bob, 560f, 218f),
                dissForegroundCrowdFramesTexture,
                new Rect(groupFrame * .25f, .23f, .25f, .45f), true);
        }
        GUI.color = Color.white;
    }

    private void DrawDissStageRecordingDeck()
    {
        var editorPanel = DissPlateRect(67f, 706f, 959f, 218f);
        var submitButton = DissPlateRect(1065f, 822f, 508f, 102f);

        GUI.color = new Color(.002f, .010f, .018f, .98f);
        GUI.DrawTexture(editorPanel, whiteTexture);
        GUI.color = beatIce;
        DrawOutline(editorPanel, 2f);
        GUI.color = Color.white;

        var titleStyle = new GUIStyle(phoneContactNameStyle)
        {
            fontSize = 12,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleLeft,
            normal = { textColor = beatIce }
        };
        GUI.Label(new Rect(editorPanel.x + 12f, editorPanel.y + 6f,
                editorPanel.width - 24f, 22f),
            SettingsText("写下攻击词 // 直接输入，不需要演唱",
                "WRITE YOUR DISS // TYPE ONLY — NO VOCALS"), titleStyle);

        var inputRect = new Rect(editorPanel.x + 11f, editorPanel.y + 31f,
            editorPanel.width - 22f, editorPanel.height - 73f);
        GUI.color = new Color(.001f, .006f, .010f, 1f);
        GUI.DrawTexture(inputRect, whiteTexture);
        GUI.color = new Color(beatIce.r, beatIce.g, beatIce.b, .55f);
        DrawOutline(inputRect, 1f);
        GUI.color = Color.white;
        var inputStyle = new GUIStyle(GUI.skin.textArea)
        {
            fontSize = UsesEnglishContent() ? 13 : 14,
            alignment = TextAnchor.UpperLeft,
            wordWrap = true,
            clipping = TextClipping.Clip,
            padding = new RectOffset(10, 10, 8, 8),
            normal =
            {
                background = null,
                textColor = new Color(.90f, .94f, .96f)
            },
            focused =
            {
                background = null,
                textColor = Color.white
            }
        };
        GUI.SetNextControlName("DissTextInput");
        var editedBars = GUI.TextArea(inputRect, dissBattleBars ?? string.Empty,
            320, inputStyle);
        if (!string.Equals(editedBars, dissBattleBars, StringComparison.Ordinal))
            UpdateDissTextDraft(editedBars);

        if (string.IsNullOrWhiteSpace(dissBattleBars) &&
            GUI.GetNameOfFocusedControl() != "DissTextInput")
        {
            var hintStyle = new GUIStyle(smallStyle)
            {
                fontSize = 11,
                alignment = TextAnchor.UpperLeft,
                normal = { textColor = new Color(.40f, .46f, .54f) }
            };
            GUI.Label(new Rect(inputRect.x + 10f, inputRect.y + 8f,
                    inputRect.width - 20f, 24f),
                SettingsText("结合对手情报写一句攻击词……",
                    "USE THE DOSSIER TO WRITE AN ATTACK BAR..."), hintStyle);
        }

        var clearButton = new Rect(editorPanel.x + 11f,
            editorPanel.yMax - 34f, 118f, 25f);
        if (DrawPhoneActionButton(clearButton,
                SettingsText("清空", "CLEAR")))
        {
            UpdateDissTextDraft(string.Empty);
            GUI.FocusControl("DissTextInput");
        }
        GUI.Label(new Rect(clearButton.xMax + 12f, clearButton.y,
                editorPanel.width - clearButton.width - 34f, 25f),
            SettingsText("弱点命中、押韵和文字表达会提高伤害",
                "WEAKNESS HITS, RHYMES AND WORDPLAY INCREASE DAMAGE"),
            phoneNavStyle);

        var submitEnabled = dissTranscriptReady &&
                            !string.IsNullOrWhiteSpace(dissBattleBars);
        var submitFace = new Rect(submitButton.x + 7f, submitButton.y + 7f,
            submitButton.width - 14f, submitButton.height - 14f);
        GUI.color = submitEnabled
            ? new Color(.16f, .018f, .045f, .94f)
            : new Color(.018f, .010f, .020f, .90f);
        GUI.DrawTexture(submitFace, whiteTexture);
        GUI.color = Color.white;
        GUI.Label(submitButton,
            SettingsText("提交攻击词 ▶", "SUBMIT ATTACK BAR ▶"),
            phoneButtonLabelStyle);
        GUI.enabled = submitEnabled;
        UseHandCursor(submitButton);
        if (GUI.Button(submitButton, GUIContent.none, GUIStyle.none))
        {
            dissSubmitPressedUntil = Time.unscaledTime + .14f;
            ResolvePlayerDiss();
        }
        GUI.enabled = true;

        DrawDissStageTargets();
    }

    private void DrawDissStageRecordingState(Rect timer)
    {
        if (isArmingRecording)
        {
            var countdownStyle = new GUIStyle(titleStyle)
            {
                fontSize = 18,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter,
                normal = { textColor = new Color(1f, .72f, .82f) }
            };
            GUI.Label(new Rect(timer.x, timer.y - 25f, timer.width, 22f),
                countInBeat > 0
                    ? SettingsText($"倒数 {countInBeat}", $"COUNT-IN {countInBeat}")
                    : SettingsText("连接麦克风", "CONNECTING MIC"), countdownStyle);
        }
        else if (isRecording)
        {
            var pulse = .68f + Mathf.Sin(Time.unscaledTime * 8f) * .25f;
            var onAirStyle = new GUIStyle(phoneNavStyle)
            {
                fontSize = 9,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter,
                normal = { textColor = new Color(1f, .28f, .48f, pulse) }
            };
            GUI.Label(new Rect(timer.x, timer.y - 20f, timer.width, 18f),
                SettingsText("● 录音中", "● ON AIR"), onAirStyle);
        }
        GUI.color = Color.white;
    }

    private void DrawDissStageTranscript()
    {
        var shown = isRecording ? liveTranscript
            : isTranscribing && string.IsNullOrWhiteSpace(dissBattleBars)
                ? liveTranscript : dissBattleBars;
        var rows = SplitRecordTranscriptRows(shown);
        var viewport = DissPlateRect(402f, 753f, 624f, 165f);
        var contentHeight = Mathf.Max(viewport.height, rows.Count * 30f);
        dissTranscriptScroll = BeginFunctionalVerticalScrollView(viewport,
            dissTranscriptScroll,
            new Rect(0f, 0f, viewport.width - 17f, contentHeight));
        var style = new GUIStyle(liveTranscriptStyle)
        {
            fontSize = 11,
            wordWrap = true,
            clipping = TextClipping.Clip,
            padding = new RectOffset(7, 7, 2, 1),
            normal = { textColor = new Color(.47f, 1f, .58f) }
        };
        if (rows.Count == 0)
        {
            var empty = isArmingRecording
                ? SettingsText("倒数结束后开始识别……", "TRANSCRIPT STARTS AFTER COUNT-IN...")
                : isRecording
                    ? SettingsText("正在听……", "LISTENING...")
                    : isTranscribing
                        ? SettingsText("正在整理完整唱词……", "PROCESSING FULL TRANSCRIPT...")
                        : SettingsText("按下 RECORD，直接对着麦克风开唱。",
                            "PRESS RECORD AND RAP INTO THE MIC.");
            // Match the first transcript row exactly: reserve the numbered
            // gutter and center the empty-state copy in the row's text cell.
            GUI.Label(new Rect(30f, 0f, viewport.width - 54f, 28f), empty, style);
        }
        for (var index = 0; index < rows.Count; index++)
        {
            var row = new Rect(0f, index * 30f, viewport.width - 20f, 28f);
            GUI.color = new Color(.006f, .055f, .050f, .66f);
            GUI.DrawTexture(row, whiteTexture);
            GUI.color = beatIce;
            GUI.Label(new Rect(row.x + 2f, row.y, 26f, row.height),
                $"{index + 1}", phoneNavStyle);
            GUI.color = Color.white;
            GUI.Label(new Rect(row.x + 30f, row.y, row.width - 34f, row.height),
                rows[index], style);
        }
        EndFunctionalVerticalScrollView(viewport, ref dissTranscriptScroll,
            contentHeight);
    }

    private void DrawDissStageTargets()
    {
        for (var index = 0; index < 3; index++)
        {
            var chip = DissPlateRect(1068f + index * 165f, 735f, 153f, 74f);
            var hit = DissWeakPointHit(dissBattleBars, index);
            DrawDissTargetChip(chip, dissWeakPointChipLabels[index], hit);
        }
        var score = DissPlateRect(1070f, 802f, 500f, 25f);
        var scoreStyle = new GUIStyle(phoneNavStyle)
        {
            fontSize = 9,
            fontStyle = FontStyle.Bold,
            normal = { textColor = beatIce }
        };
        GUI.Label(score,
            $"DISS ×{dissPreviewWeakHits}     RHYME ×{dissPreviewRhymeHits}     WORDPLAY {dissPreviewWordplay}%     DMG {dissPreviewDamage:00}",
            scoreStyle);
    }

    private void DrawDissStageProcessing()
    {
        var panel = DissPlateRect(400f, 748f, 630f, 174f);
        GUI.color = new Color(.002f, .025f, .024f, .93f);
        GUI.DrawTexture(panel, whiteTexture);
        GUI.color = Color.white;
        var visibleBar = VisibleOpponentDissBar();
        var message = !string.IsNullOrWhiteSpace(visibleBar)
            ? SettingsText($"对手：{visibleBar}", $"OPPONENT: {visibleBar}")
            : SettingsText("现场正在结算押韵、弱点命中与踩拍……",
                "CALCULATING RHYMES, DISS TARGETS AND POCKET...");
        var style = new GUIStyle(subtitleStyle)
        {
            fontSize = 13,
            alignment = TextAnchor.MiddleLeft,
            wordWrap = true,
            normal = { textColor = new Color(.95f, .55f, .59f) }
        };
        GUI.Label(new Rect(panel.x + 22f, panel.y + 18f,
            panel.width - 44f, panel.height - 52f), message, style);
        DrawDissCrowdBar(new Rect(panel.x + 22f, panel.yMax - 31f,
            panel.width - 44f, 12f), Mathf.Clamp(dissLastDamage * 2, 0, 100), warning);
    }

    private void DrawDissStageResult()
    {
        var won = DissPlayerWon();
        var panel = DissPlateRect(400f, 748f, 630f, 174f);
        GUI.color = new Color(.002f, .025f, .024f, .94f);
        GUI.DrawTexture(panel, whiteTexture);
        GUI.color = Color.white;
        var resultStyle = new GUIStyle(subtitleStyle)
        {
            alignment = TextAnchor.MiddleCenter,
            normal = { textColor = won ? acid : warning }
        };
        GUI.Label(new Rect(panel.x + 18f, panel.y + 12f,
                panel.width - 36f, 45f),
            won ? SettingsText("你控制了全场", "YOU CONTROLLED THE CROWD")
                : SettingsText("金链交出去了", "CHAIN FORFEITED"),
            resultStyle);
        GUI.Label(new Rect(panel.x + 30f, panel.y + 58f,
                panel.width - 60f, 73f), dissBattleLog, smallStyle);

        var returnButton = DissPlateRect(1065f, 822f, 508f, 102f);
        GUI.color = new Color(.13f, .012f, .025f, .90f);
        GUI.DrawTexture(new Rect(returnButton.x + 7f, returnButton.y + 7f,
            returnButton.width - 14f, returnButton.height - 14f), whiteTexture);
        GUI.color = Color.white;
        GUI.Label(returnButton, SettingsText("返回通讯录", "RETURN TO CONTACTS"),
            phoneButtonLabelStyle);
        UseHandCursor(returnButton);
        if (GUI.Button(returnButton, GUIContent.none, GUIStyle.none))
            CloseDissBattle();
    }

    private void DrawDissBattle()
    {
        EnsureCleanDissMeterPlates();
        if (dissBattleStagePlateTexture != null)
        {
            DrawDissStageBattle();
            return;
        }
        if (dissBattleRuntimePlateTexture == null)
        {
            DrawLegacyDissBattle();
            return;
        }

        GUI.color = Color.white;
        GUI.DrawTexture(DissPlateRect(0f, 0f, 1672f, 941f),
            dissBattleRuntimePlateTexture, ScaleMode.StretchToFill);
        DrawDissCrowdAnimation();
        DrawDissFighterAnimations();

        var compactHeader = new GUIStyle(phoneContactNameStyle)
        {
            fontSize = 15,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleLeft,
            clipping = TextClipping.Clip,
            wordWrap = false
        };
        var roundStyle = new GUIStyle(compactHeader)
        {
            fontSize = 17,
            alignment = TextAnchor.MiddleCenter,
            normal = { textColor = warning }
        };
        var cyanHeader = new GUIStyle(compactHeader)
        {
            normal = { textColor = beatIce }
        };
        var redHeader = new GUIStyle(compactHeader)
        {
            normal = { textColor = warning }
        };

        GUI.Label(DissPlateRect(1302f, 28f, 236f, 62f),
            dissBattlePhase == 2
                ? SettingsText("结果", "RESULT")
                : $"ROUND {dissBattleRound + 1}", roundStyle);
        DrawDissRotatedLabel(DissPlateRect(328f, 187f, 405f, 45f),
            $"{DisplayPlayerId()} // UNDERGO", cyanHeader, 6f);
        DrawDissRotatedLabel(DissPlateRect(1010f, 187f, 424f, 45f),
            DissOpponent + " // " + DissOpponentTag, redHeader, -6f);

        if (dissBattlePhase == 1 &&
            (dissOpponentVoiceGenerating ||
             !string.IsNullOrWhiteSpace(dissOpponentLastBar)))
        {
            var opponentVerseStyle = new GUIStyle(smallStyle)
            {
                fontSize = 12,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.UpperLeft,
                clipping = TextClipping.Clip,
                wordWrap = true,
                padding = new RectOffset(0, 0, 0, 0),
                normal = { textColor = new Color(.94f, .64f, .70f) }
            };
            DrawDissRotatedLabel(DissPlateRect(1020f, 225f, 350f, 68f),
                VisibleOpponentDissBar(), opponentVerseStyle, -6f);
        }

        // Keep the runtime bars inside the dark glass wells painted into the
        // battle plate. The previous full-size rectangles covered the bezel
        // and the opponent bar visibly escaped its skewed panel.
        DrawDissCrowdBar(DissPlateRect(350f, 309f, 310f, 27f),
            dissPlayerCrowd, new Color(.10f, .70f, .82f), 6f);
        DrawDissCrowdBar(DissPlateRect(1024f, 312f, 292f, 27f),
            dissOpponentCrowd, new Color(.72f, .10f, .24f), -6f);
        GUI.Label(DissPlateRect(335f, 352f, 360f, 25f),
            SettingsText($"♥ {dissPlayerCrowd:000}　观众支持",
                $"♥ {dissPlayerCrowd:000}  CROWD SUPPORT"), phoneNavStyle);
        GUI.Label(DissPlateRect(1007f, 352f, 356f, 25f),
            SettingsText($"♥ {dissOpponentCrowd:000}　观众支持",
                $"♥ {dissOpponentCrowd:000}  CROWD SUPPORT"), phoneNavStyle);

        var feedStyle = new GUIStyle(smallStyle)
        {
            fontSize = 13,
            normal = { textColor = new Color(.55f, 1f, .38f) },
            wordWrap = true,
            padding = new RectOffset(0, 0, 0, 0)
        };
        var feed = dissBattleLog;
        if (!string.IsNullOrWhiteSpace(dissOpponentLastBar))
            feed += SettingsText($"\n对方：{dissOpponentLastBar}",
                $"\nOPPONENT: {dissOpponentLastBar}");
        GUI.Label(DissPlateRect(446f, 484f, 606f, 92f), feed, feedStyle);

        DrawDissKnifeAnimation();

        if (dissBattlePhase == 0)
            DrawDissRuntimeRecordingDeck();
        else if (dissBattlePhase == 1)
            DrawDissRuntimeProcessing();
        else
            DrawDissRuntimeResult();

        var exit = DissPlateRect(22f, 18f, 205f, 96f);
        GUI.Label(DissPlateRect(66f, 78f, 116f, 22f),
            SettingsText("退出", "EXIT"), phoneNavStyle);
        UseHandCursor(exit);
        if (GUI.Button(exit, new GUIContent("", SettingsText(
                "离开地下擂台", "LEAVE THE UNDERGROUND BATTLE")), GUIStyle.none))
            CloseDissBattle();
        GUI.color = Color.white;
    }

    private void EnsureCleanDissMeterPlates()
    {
        if (dissBattleStagePlateTexture == null ||
            dissBattleStagePlateTexture.name != "DissBattleStagePlateCleanMeter")
        {
            var cleanStage =
                Resources.Load<Texture2D>("UI/DissBattleStagePlateCleanMeter");
            if (cleanStage != null)
                dissBattleStagePlateTexture = cleanStage;
        }
        if (dissBattleRuntimePlateTexture == null ||
            dissBattleRuntimePlateTexture.name != "DissBattleRuntimePlateCleanMeter")
        {
            var cleanRuntime =
                Resources.Load<Texture2D>("UI/DissBattleRuntimePlateCleanMeter");
            if (cleanRuntime != null)
                dissBattleRuntimePlateTexture = cleanRuntime;
        }
    }

    private static void ConfigureDissAnimationTexture(Texture2D texture)
    {
        if (texture == null) return;
        texture.filterMode = FilterMode.Point;
        texture.wrapMode = TextureWrapMode.Clamp;
    }

    private void DrawDissCrowdAnimation()
    {
        if (dissCrowdFramesTexture == null) return;
        var energy = isRecording || dissBattlePhase == 1 ? 1f : .66f;
        var frame = Mathf.FloorToInt(Time.unscaledTime * (3.2f + energy * 2.4f)) % 4;
        var bob = Mathf.Round(Mathf.Max(0f,
            Mathf.Sin(Time.unscaledTime * 5.4f)) * 3f);
        var crowd = DissPlateRect(570f, 154f - bob, 535f, 238f);

        // Generated sheets contain generous transparent padding. Crop to the
        // animated silhouettes and keep the overlay dark enough to sit behind
        // the metal HUD rather than looking pasted over it.
        GUI.color = new Color(1f, 1f, 1f, .72f);
        GUI.DrawTextureWithTexCoords(crowd, dissCrowdFramesTexture,
            new Rect(frame * .25f, .20f, .25f, .58f), true);

        // Restore the central meter/VS foreground from the original plate so
        // raised hands disappear behind it, preserving convincing depth.
        DrawDissPlateCrop(new Rect(720f, 102f, 245f, 354f));
        GUI.color = Color.white;
    }

    private void DrawDissFighterAnimations()
    {
        DrawDissFighterFrame(dissPlayerFramesTexture,
            DissPlateRect(48f, 157f, 236f, 242f), true,
            dissBattlePhase == 0,
            Time.unscaledTime < dissPlayerHitUntil, 6f);
        DrawDissFighterFrame(dissOpponentFramesTexture,
            DissPlateRect(1395f, 153f, 232f, 244f), false,
            dissBattlePhase == 1,
            Time.unscaledTime < dissOpponentHitUntil, -6f);
    }

    private void DrawDissFighterFrame(Texture2D sheet, Rect screen,
        bool player, bool active, bool hit, float rotation)
    {
        if (sheet == null) return;
        var speed = active ? 7.5f : 2.2f;
        var frame = Mathf.FloorToInt(Time.unscaledTime * speed +
                                    (player ? 0f : 1f)) % 4;
        var bob = active
            ? Mathf.Round(Mathf.Sin(Time.unscaledTime * speed) * 2f)
            : 0f;
        var shake = hit
            ? Mathf.Round(Mathf.Sin(Time.unscaledTime * 48f) * 5f)
            : 0f;
        var oldMatrix = GUI.matrix;
        GUIUtility.RotateAroundPivot(rotation, screen.center);

        // Cover the static baked portrait with a CRT well, then place the
        // transparent full-body animation inside without stretching it.
        GUI.color = new Color(.003f, .007f, .015f, .97f);
        GUI.DrawTexture(new Rect(screen.x + 4f, screen.y + 4f,
            screen.width - 8f, screen.height - 8f), whiteTexture);
        GUI.color = player
            ? new Color(.03f, .25f, .34f, .22f)
            : new Color(.38f, .015f, .055f, .22f);
        for (var y = screen.y + 9f; y < screen.yMax - 8f; y += 6f)
            GUI.DrawTexture(new Rect(screen.x + 6f, y,
                screen.width - 12f, 1f), whiteTexture);

        var fighterHeight = screen.height * .92f;
        var fighterWidth = fighterHeight * .62f;
        var fighter = new Rect(
            Mathf.Round(screen.center.x - fighterWidth * .5f + shake),
            Mathf.Round(screen.yMax - fighterHeight - 4f + bob),
            fighterWidth, fighterHeight);
        GUI.color = hit && Mathf.Repeat(Time.unscaledTime * 12f, 1f) > .5f
            ? new Color(1f, .72f, .72f, 1f)
            : Color.white;
        GUI.DrawTextureWithTexCoords(fighter, sheet,
            new Rect(frame * .25f, .10f, .25f, .80f), true);
        GUI.color = Color.white;
        GUI.matrix = oldMatrix;
    }

    private void DrawDissPlateCrop(Rect source)
    {
        if (dissBattleRuntimePlateTexture == null) return;
        var destination = DissPlateRect(source.x, source.y,
            source.width, source.height);
        GUI.color = Color.white;
        GUI.DrawTextureWithTexCoords(destination, dissBattleRuntimePlateTexture,
            new Rect(source.x / 1672f,
                1f - (source.y + source.height) / 941f,
                source.width / 1672f, source.height / 941f), true);
    }

    private static Rect DissPlateRect(float sourceX, float sourceY,
        float sourceWidth, float sourceHeight)
    {
        const float textureWidth = 1672f;
        const float textureHeight = 941f;
        var scale = 1180f / textureWidth;
        var top = (760f - textureHeight * scale) * .5f;
        return new Rect(sourceX * scale, top + sourceY * scale,
            sourceWidth * scale, sourceHeight * scale);
    }

    private static void DrawDissRotatedLabel(Rect rect, string text,
        GUIStyle style, float rotationDegrees)
    {
        var oldMatrix = GUI.matrix;
        GUIUtility.RotateAroundPivot(rotationDegrees, rect.center);
        GUI.Label(rect, text, style);
        GUI.matrix = oldMatrix;
    }

    private void DrawDissRuntimeRecordingDeck()
    {
        var elapsed = isRecording
            ? Mathf.Clamp(Time.time - recordStartedAt, 0f, MaximumRecordingSeconds)
            : vocalClip != null ? Mathf.Min(vocalClip.length, MaximumRecordingSeconds) : 0f;
        var timerStyle = new GUIStyle(subtitleStyle)
        {
            fontSize = 15,
            alignment = TextAnchor.MiddleCenter,
            normal = { textColor = beatIce },
            wordWrap = false
        };
        GUI.Label(DissPlateRect(137f, 827f, 176f, 55f),
            $"{Mathf.FloorToInt(elapsed / 60f):00}:{Mathf.FloorToInt(elapsed % 60f):00} / 01:00",
            timerStyle);

        DrawDissVerticalInputMeter(DissPlateRect(342f, 670f, 38f, 137f));

        var recordButton = DissPlateRect(142f, 653f, 170f, 166f);
        var stopButton = DissPlateRect(315f, 805f, 105f, 94f);
        var retakeButton = DissPlateRect(1000f, 807f, 135f, 100f);
        var submitButton = DissPlateRect(1138f, 805f, 395f, 104f);

        var recordEnabled = !isTranscribing && !isRecording;
        GUI.enabled = recordEnabled;
        UseHandCursor(recordButton);
        if (GUI.Button(recordButton, new GUIContent("", isRecording
                ? SettingsText("录音中，按 STOP 结束", "RECORDING — PRESS STOP")
                : SettingsText("开始录音", "START RECORDING")), GUIStyle.none))
        {
            dissRecordPressedUntil = Time.unscaledTime + .10f;
            if (isArmingRecording)
                CancelRecordingCountIn();
            else if (!isRecording)
                BeginDissRecording();
        }
        var stopEnabled = isRecording || isArmingRecording;
        GUI.enabled = stopEnabled;
        UseHandCursor(stopButton);
        if (GUI.Button(stopButton, GUIContent.none, GUIStyle.none))
        {
            dissStopPressedUntil = Time.unscaledTime + .14f;
            if (isArmingRecording) CancelRecordingCountIn();
            else StopRecording();
        }

        GUI.enabled = !isRecording && !isArmingRecording && !isTranscribing &&
                      (dissTranscriptReady || vocalClip != null);
        UseHandCursor(retakeButton);
        if (GUI.Button(retakeButton, GUIContent.none, GUIStyle.none))
            ResetDissTake();

        var submitEnabled = dissTranscriptReady && !isRecording &&
                            !isArmingRecording && !isTranscribing;
        GUI.enabled = submitEnabled;
        UseHandCursor(submitButton);
        if (GUI.Button(submitButton, GUIContent.none, GUIStyle.none))
        {
            dissSubmitPressedUntil = Time.unscaledTime + .14f;
            ResolvePlayerDiss();
        }
        GUI.enabled = true;

        DrawDissRecordButtonFeedback(recordButton, recordEnabled);
        DrawDissDeckButtonFeedback(stopButton, submitButton,
            stopEnabled, submitEnabled);

        DrawDissRuntimeTranscript();
        DrawDissRuntimeTargets();
    }

    private void DrawDissDeckButtonFeedback(Rect stopButton, Rect submitButton,
        bool stopEnabled, bool submitEnabled)
    {
        var mouse = Event.current.mousePosition;
        var mouseHeld = Input.GetMouseButton(0);
        var stopHovered = stopEnabled && stopButton.Contains(mouse);
        var submitHovered = submitEnabled && submitButton.Contains(mouse);
        var stopPressed = stopEnabled &&
                          (stopHovered && mouseHeld ||
                           Time.unscaledTime < dissStopPressedUntil);
        var submitPressed = submitEnabled &&
                            (submitHovered && mouseHeld ||
                             Time.unscaledTime < dissSubmitPressedUntil);

        if (studioLampGlowTexture != null && (stopHovered || stopPressed))
        {
            GUI.color = new Color(beatIce.r, beatIce.g, beatIce.b,
                stopPressed ? .24f : .15f);
            GUI.DrawTexture(new Rect(stopButton.x - 8f, stopButton.y - 8f,
                stopButton.width + 16f, stopButton.height + 16f),
                studioLampGlowTexture);
        }

        if (!stopEnabled)
        {
            GUI.color = new Color(.001f, .006f, .009f, .32f);
            if (studioLampGlowTexture != null)
                GUI.DrawTexture(stopButton, studioLampGlowTexture);
        }
        else if (stopPressed)
        {
            // Radial shading keeps the feedback inside the circular socket.
            GUI.color = new Color(.001f, .007f, .011f, .52f);
            if (studioLampGlowTexture != null)
                GUI.DrawTexture(stopButton, studioLampGlowTexture);
            var cap = new Rect(stopButton.center.x - stopButton.width * .13f,
                stopButton.center.y - stopButton.height * .10f + 2f,
                stopButton.width * .26f, stopButton.height * .20f);
            GUI.color = new Color(.07f, .52f, .62f, .96f);
            GUI.DrawTexture(cap, whiteTexture);
            GUI.color = new Color(.50f, .94f, 1f, .52f);
            GUI.DrawTexture(new Rect(cap.x + 1f, cap.y + 1f,
                cap.width - 2f, 1f), whiteTexture);
        }
        else if (stopHovered)
        {
            GUI.color = new Color(beatIce.r, beatIce.g, beatIce.b, .20f);
            GUI.DrawTexture(new Rect(stopButton.x + 6f, stopButton.y + 6f,
                stopButton.width - 12f, 2f), whiteTexture);
        }

        var submitFace = new Rect(submitButton.x + 6f, submitButton.y + 7f,
            submitButton.width - 12f, submitButton.height - 14f);
        if (!submitEnabled)
        {
            GUI.color = new Color(.008f, .004f, .009f, .42f);
            GUI.DrawTexture(submitFace, whiteTexture);
        }
        else if (submitPressed)
        {
            // Dark top edge + bright lower edge reads as a depressed hardware
            // key while preserving the art and label baked into the plate.
            GUI.color = new Color(.012f, .004f, .010f, .46f);
            GUI.DrawTexture(new Rect(submitFace.x + 2f, submitFace.y + 3f,
                submitFace.width - 4f, submitFace.height - 5f), whiteTexture);
            GUI.color = new Color(beatRose.r, beatRose.g, beatRose.b, .82f);
            GUI.DrawTexture(new Rect(submitFace.x + 3f, submitFace.yMax - 3f,
                submitFace.width - 6f, 2f), whiteTexture);
        }
        else if (submitHovered)
        {
            GUI.color = new Color(beatRose.r, beatRose.g, beatRose.b, .11f);
            GUI.DrawTexture(submitFace, whiteTexture);
            GUI.color = new Color(beatRose.r, beatRose.g, beatRose.b, .72f);
            GUI.DrawTexture(new Rect(submitFace.x + 2f, submitFace.y + 2f,
                submitFace.width - 4f, 2f), whiteTexture);
        }
        GUI.color = Color.white;
    }

    private void DrawDissRecordButtonFeedback(Rect recordButton, bool enabled)
    {
        if (!enabled || studioLampGlowTexture == null) return;

        var mouse = Event.current.mousePosition;
        var hovered = recordButton.Contains(mouse);
        var pressed = Time.unscaledTime < dissRecordPressedUntil ||
                      hovered && Input.GetMouseButton(0);
        if (!hovered && !pressed) return;

        // The hit area includes the label and bezel, but feedback belongs only
        // to the red circular cap. Never repaint or move the surrounding deck.
        var cap = new Rect(
            recordButton.center.x - recordButton.width * .34f,
            recordButton.y + recordButton.height * .04f,
            recordButton.width * .68f,
            recordButton.height * .66f);
        GUI.color = pressed
            ? new Color(.04f, .002f, .008f, .28f)
            : new Color(beatRose.r, beatRose.g, beatRose.b, .10f);
        GUI.DrawTexture(cap, studioLampGlowTexture);
        GUI.color = Color.white;
    }

    private void DrawDissRuntimeTranscript()
    {
        var shownTranscript = isRecording
            ? liveTranscript
            : isTranscribing && string.IsNullOrWhiteSpace(dissBattleBars)
                ? liveTranscript
                : dissBattleBars;
        var rows = SplitRecordTranscriptRows(shownTranscript);
        var viewport = DissPlateRect(425f, 657f, 550f, 218f);
        var contentHeight = Mathf.Max(viewport.height, rows.Count * 37f);
        dissTranscriptScroll = BeginFunctionalVerticalScrollView(viewport,
            dissTranscriptScroll,
            new Rect(0f, 0f, viewport.width - 17f, contentHeight));
        var transcriptStyle = new GUIStyle(liveTranscriptStyle)
        {
            fontSize = 12,
            wordWrap = true,
            clipping = TextClipping.Clip,
            padding = new RectOffset(8, 8, 2, 1),
            normal = { textColor = new Color(.47f, 1f, .58f) }
        };
        if (rows.Count == 0)
        {
            var empty = isArmingRecording
                ? SettingsText("倒数结束后开始识别……", "TRANSCRIPT STARTS AFTER COUNT-IN...")
                : isRecording
                    ? SettingsText("正在听……", "LISTENING...")
                    : isTranscribing
                        ? SettingsText("正在整理完整唱词……", "PROCESSING FULL TRANSCRIPT...")
                        : SettingsText("按下 RECORD，直接对着麦克风开唱。",
                            "PRESS RECORD AND RAP INTO THE MIC.");
            GUI.Label(new Rect(34f, 0f, viewport.width - 58f, 34f),
                empty, transcriptStyle);
        }
        for (var index = 0; index < rows.Count; index++)
        {
            var row = new Rect(0f, index * 37f, viewport.width - 20f, 34f);
            GUI.color = new Color(.012f, .065f, .058f, .58f);
            GUI.DrawTexture(row, whiteTexture);
            GUI.color = beatIce;
            GUI.Label(new Rect(row.x + 3f, row.y, 30f, row.height),
                $"{index + 1}", phoneNavStyle);
            GUI.color = Color.white;
            GUI.Label(new Rect(row.x + 34f, row.y, row.width - 38f, row.height),
                rows[index], transcriptStyle);
        }
        EndFunctionalVerticalScrollView(viewport, ref dissTranscriptScroll,
            contentHeight);
    }

    private void DrawDissRuntimeTargets()
    {
        for (var index = 0; index < 3; index++)
        {
            var chip = DissPlateRect(1000f + index * 154f, 657f, 144f, 58f);
            var hit = DissWeakPointHit(dissBattleBars, index);
            DrawDissTargetChip(chip, dissWeakPointChipLabels[index], hit);
        }

        DrawDissRuntimeScore(DissPlateRect(1000f, 728f, 145f, 68f),
            $"DISS HIT ×{dissPreviewWeakHits}", acid);
        DrawDissRuntimeScore(DissPlateRect(1151f, 728f, 145f, 68f),
            $"RHYME ×{dissPreviewRhymeHits}", new Color(.78f, .58f, 1f));
        DrawDissRuntimeScore(DissPlateRect(1303f, 728f, 145f, 68f),
            $"WORDPLAY {dissPreviewWordplay}%", beatIce);
        DrawDissRuntimeScore(DissPlateRect(1454f, 728f, 100f, 68f),
            $"DMG {dissPreviewDamage:00}", warning);
    }

    private void DrawDissTargetChip(Rect chip, string label, bool hit)
    {
        // The plate owns the glass, bevel, border and wear. Draw only live text
        // here so the target reads as part of the hardware instead of a patch.
        var style = new GUIStyle(phoneNavStyle)
        {
            fontSize = 10,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleCenter,
            padding = new RectOffset(0, 0, 0, 0),
            contentOffset = Vector2.zero,
            normal = { textColor = hit ? acid : new Color(.82f, .71f, .24f) }
        };
        var labelRect = new Rect(chip.x, chip.y - chip.height * .09f,
            chip.width, chip.height);
        GUI.color = Color.white;
        GUI.Label(labelRect, hit ? $"✓ {label}" : label, style);
    }

    private void DrawDissRuntimeScore(Rect rect, string text, Color color)
    {
        var style = new GUIStyle(phoneNavStyle)
        {
            fontSize = 10,
            fontStyle = FontStyle.Bold,
            normal = { textColor = color }
        };
        GUI.Label(rect, text, style);
    }

    private void DrawDissVerticalInputMeter(Rect rect)
    {
        // The microphone level is a small voice-only RMS value. The old meter
        // multiplied it by 24 and drew one solid rectangle, which made normal
        // speech look permanently clipped. Map the useful vocal range first,
        // then render it as a compact LED ladder that fits the baked bezel.
        // A level meter should represent detected voice, not merely an open
        // microphone. During count-in it stays dark; while recording, ambient
        // noise and Beat leakage are rejected by the same voice classifier
        // used by live transcription.
        var active = isRecording;
        var detectedVoice = active && liveInputLikelyVoice &&
                            liveInputLevel > .004f;
        var target = detectedVoice
            ? Mathf.Pow(Mathf.InverseLerp(.004f, .17f, liveInputLevel), .78f)
            : 0f;

        if (Event.current.type == EventType.Repaint)
        {
            var delta = Mathf.Min(Time.unscaledDeltaTime, .05f);
            if (!active)
            {
                ResetDissMicMeter();
            }
            else if (target >= dissMicDisplayLevel)
                dissMicDisplayLevel = Mathf.MoveTowards(
                    dissMicDisplayLevel, target, delta * 8.5f);
            else
                dissMicDisplayLevel = Mathf.MoveTowards(
                    dissMicDisplayLevel, target, delta * 5.5f);

            if (target <= 0f && dissMicDisplayLevel < .012f)
                dissMicDisplayLevel = 0f;

            if (target > 0f && dissMicDisplayLevel >= dissMicPeakLevel)
            {
                dissMicPeakLevel = dissMicDisplayLevel;
                dissMicPeakHoldUntil = Time.unscaledTime + .34f;
            }
            else if (Time.unscaledTime > dissMicPeakHoldUntil)
            {
                dissMicPeakLevel = Mathf.MoveTowards(
                    dissMicPeakLevel, dissMicDisplayLevel, delta * .7f);
            }
        }

        // The plate itself owns the bezel, smoked glass and dormant segments.
        // Painting nothing is the correct zero-volume state; only lit LEDs are
        // composited here, so there is no rectangular runtime patch anymore.
        var well = new Rect(rect.x + 3f, rect.y + 3f,
            rect.width - 6f, rect.height - 6f);
        var segmentCount = rect.height > 70f ? 11 : 10;
        var gap = Mathf.Max(1f, well.height * .018f);
        var segmentHeight = (well.height - gap * (segmentCount - 1)) /
                            segmentCount;
        var litPosition = dissMicDisplayLevel * segmentCount;
        var peakIndex = Mathf.Clamp(
            Mathf.CeilToInt(dissMicPeakLevel * segmentCount) - 1,
            0, segmentCount - 1);

        for (var index = 0; index < segmentCount; index++)
        {
            var y = well.yMax - (index + 1) * segmentHeight - index * gap;
            var segment = new Rect(well.x + 1f, y,
                well.width - 2f, segmentHeight);
            var amount = Mathf.Clamp01(litPosition - index);
            if (amount <= .01f) continue;
            var zoneColor = index >= segmentCount - 2
                ? new Color(1f, .18f, .34f)
                : index >= segmentCount - 4
                    ? new Color(1f, .68f, .10f)
                    : new Color(.18f, .92f, .75f);

            GUI.color = new Color(zoneColor.r, zoneColor.g, zoneColor.b,
                .12f * amount);
            GUI.DrawTexture(new Rect(segment.x - 1f, segment.y - 1f,
                segment.width + 2f, segment.height + 2f), whiteTexture);
            GUI.color = new Color(zoneColor.r, zoneColor.g, zoneColor.b,
                .92f * amount);
            GUI.DrawTexture(segment, whiteTexture);
            GUI.color = new Color(1f, 1f, 1f, .20f * amount);
            GUI.DrawTexture(new Rect(segment.x + 1f, segment.y + 1f,
                Mathf.Max(1f, segment.width - 2f),
                Mathf.Max(1f, segment.height * .20f)), whiteTexture);

            if (active && index == peakIndex && dissMicPeakLevel > .025f)
            {
                GUI.color = new Color(zoneColor.r, zoneColor.g, zoneColor.b,
                    .92f);
                GUI.DrawTexture(new Rect(segment.x - 1f, segment.y,
                    1.5f, segment.height), whiteTexture);
            }
        }
        GUI.color = Color.white;
    }

    private void ResetDissMicMeter()
    {
        dissMicDisplayLevel = 0f;
        dissMicPeakLevel = 0f;
        dissMicPeakHoldUntil = 0f;
    }

    private void DrawDissRuntimeProcessing()
    {
        var panel = DissPlateRect(425f, 657f, 550f, 218f);
        GUI.color = new Color(.004f, .025f, .025f, .88f);
        GUI.DrawTexture(panel, whiteTexture);
        GUI.color = Color.white;
        GUI.Label(new Rect(panel.x + 20f, panel.y + 24f,
                panel.width - 40f, 52f),
            SettingsText("现场正在结算押韵、弱点命中与踩拍……",
                "CALCULATING RHYMES, DISS TARGETS AND POCKET..."),
            subtitleStyle);
        DrawDissCrowdBar(new Rect(panel.x + 22f, panel.y + 91f,
                panel.width - 44f, 18f),
            Mathf.Clamp(dissLastDamage * 2, 0, 100), warning);
        GUI.Label(new Rect(panel.x + 20f, panel.y + 125f,
                panel.width - 40f, 42f),
            $"DISS HIT ×{dissLastWeakHits}   RHYME ×{dissLastRhymeHits}   DAMAGE {dissLastDamage}",
            smallStyle);
    }

    private void DrawDissRuntimeResult()
    {
        var won = DissPlayerWon();
        var panel = DissPlateRect(425f, 657f, 550f, 218f);
        GUI.color = new Color(.004f, .025f, .025f, .90f);
        GUI.DrawTexture(panel, whiteTexture);
        GUI.color = Color.white;
        var resultStyle = new GUIStyle(subtitleStyle)
        {
            alignment = TextAnchor.MiddleCenter,
            normal = { textColor = won ? acid : warning }
        };
        GUI.Label(new Rect(panel.x + 18f, panel.y + 15f,
                panel.width - 36f, 42f),
            won ? SettingsText("你控制了全场", "YOU CONTROLLED THE CROWD")
                : SettingsText("金链交出去了", "CHAIN FORFEITED"),
            resultStyle);
        GUI.Label(new Rect(panel.x + 24f, panel.y + 64f,
                panel.width - 48f, 78f),
            won
                ? SettingsText("观众开始复读你的 Punchline。对手说自己今天状态不好。",
                    "THE CROWD IS REPEATING YOUR PUNCHLINE. YOUR OPPONENT BLAMES THE ROOM.")
                : SettingsText("你单膝跪地，把金链递给了对手。观众会记住这个画面。",
                    "YOU TOOK A KNEE AND HANDED OVER THE GOLD CHAIN. THE CROWD WILL REMEMBER THIS."),
            smallStyle);

        var returnButton = DissPlateRect(1138f, 805f, 395f, 104f);
        GUI.color = new Color(.10f, .012f, .025f, .90f);
        GUI.DrawTexture(new Rect(returnButton.x + 8f, returnButton.y + 9f,
            returnButton.width - 16f, returnButton.height - 18f), whiteTexture);
        GUI.color = Color.white;
        GUI.Label(returnButton, SettingsText("返回通讯录", "RETURN TO CONTACTS"),
            phoneButtonLabelStyle);
        UseHandCursor(returnButton);
        if (GUI.Button(returnButton, GUIContent.none, GUIStyle.none))
            CloseDissBattle();
    }

    private void DrawLegacyDissBattle()
    {
        GUI.color = new Color(.003f, .002f, .007f, .96f);
        GUI.DrawTexture(new Rect(0f, 0f, 1180f, 760f), whiteTexture);
        GUI.color = new Color(.20f, .055f, .12f);
        GUI.DrawTexture(new Rect(30f, 22f, 1120f, 716f), whiteTexture);
        GUI.color = new Color(.012f, .008f, .018f);
        GUI.DrawTexture(new Rect(35f, 27f, 1110f, 706f), whiteTexture);
        GUI.color = warning;
        GUI.DrawTexture(new Rect(35f, 27f, 1110f, 5f), whiteTexture);
        GUI.color = Color.white;

        GUI.Label(new Rect(62f, 45f, 720f, 44f),
            "UNDERGROUND DISS // CROWD BATTLE", titleStyle);
        GUI.Label(new Rect(850f, 52f, 240f, 30f),
            dissBattlePhase == 2 ? "RESULT" : $"ROUND {dissBattleRound + 1}",
            subtitleStyle);

        var opponentCard = new Rect(670f, 96f, 430f, 154f);
        DrawPhoneInsetPanel(opponentCard, new Color(.070f, .022f, .046f),
            Time.unscaledTime < dissOpponentHitUntil, false);
        DrawDissAvatar(new Rect(opponentCard.x + 314f, opponentCard.y + 17f, 96f, 96f), false);
        GUI.Label(new Rect(opponentCard.x + 20f, opponentCard.y + 14f, 282f, 30f),
            DissOpponent + " // " + DissOpponentTag, subtitleStyle);
        GUI.Label(new Rect(opponentCard.x + 20f, opponentCard.y + 45f, 274f, 22f),
            "CROWD CONTROL", smallStyle);
        DrawDissCrowdBar(new Rect(opponentCard.x + 20f, opponentCard.y + 72f, 274f, 20f),
            dissOpponentCrowd, warning);
        GUI.Label(new Rect(opponentCard.x + 20f, opponentCard.y + 101f, 274f, 22f),
            SettingsText($"{dissOpponentCrowd:000}　弱点：{DissKeyword}",
                $"{dissOpponentCrowd:000}  WEAK SPOT: {DissKeyword}"),
            phoneNavStyle);

        var playerCard = new Rect(80f, 96f, 430f, 154f);
        DrawPhoneInsetPanel(playerCard, new Color(.045f, .035f, .068f),
            Time.unscaledTime < dissPlayerHitUntil, false);
        DrawDissAvatar(new Rect(playerCard.x + 20f, playerCard.y + 17f, 96f, 96f), true);
        GUI.Label(new Rect(playerCard.x + 132f, playerCard.y + 14f, 278f, 30f),
            $"{DisplayPlayerId()} // UNDERGO", subtitleStyle);
        GUI.Label(new Rect(playerCard.x + 132f, playerCard.y + 45f, 250f, 22f),
            "CROWD CONTROL", smallStyle);
        DrawDissCrowdBar(new Rect(playerCard.x + 132f, playerCard.y + 72f, 274f, 20f),
            dissPlayerCrowd, acid);
        GUI.Label(new Rect(playerCard.x + 132f, playerCard.y + 101f, 274f, 22f),
            SettingsText($"{dissPlayerCrowd:000}　厂牌还没拔网线",
                $"{dissPlayerCrowd:000}  CROWD SUPPORT"), phoneNavStyle);

        GUI.color = new Color(.035f, .018f, .045f);
        GUI.DrawTexture(new Rect(536f, 112f, 108f, 114f), whiteTexture);
        GUI.color = warning;
        var versusStyle = new GUIStyle(titleStyle)
        {
            alignment = TextAnchor.MiddleCenter,
            wordWrap = false,
            clipping = TextClipping.Clip
        };
        GUI.Label(new Rect(536f, 126f, 108f, 60f), "VS", versusStyle);
        DrawDissCrowdBar(new Rect(559f, 197f, 62f, 10f),
            Mathf.RoundToInt((dissPlayerCrowd + 100 - dissOpponentCrowd) * .5f), acid);
        GUI.color = Color.white;

        var logPanel = new Rect(80f, 266f, 1020f, 112f);
        DrawPhoneInsetPanel(logPanel, new Color(.030f, .022f, .040f), false, false);
        GUI.Label(new Rect(logPanel.x + 18f, logPanel.y + 12f, logPanel.width - 36f, 26f),
            dissBattlePhase == 1 ? "DISS BACK // 对方正在组织语言" : "BATTLE FEED",
            subtitleStyle);
        GUI.Label(new Rect(logPanel.x + 18f, logPanel.y + 42f, logPanel.width - 310f, 58f),
            dissBattleLog, bodyStyle);
        if (!string.IsNullOrWhiteSpace(dissOpponentLastBar))
            GUI.Label(new Rect(logPanel.x + 715f, logPanel.y + 40f, 285f, 58f),
                $"对方：{dissOpponentLastBar}", smallStyle);

        DrawDissKnifeAnimation();

        var command = new Rect(70f, 394f, 1040f, 326f);
        DrawPhoneInsetPanel(command, new Color(.022f, .016f, .030f), false, false);
        if (dissBattlePhase == 0)
        {
            DrawDissRecordingDeck(command);
        }
        else if (dissBattlePhase == 1)
        {
            GUI.Label(new Rect(command.x + 28f, command.y + 30f, command.width - 56f, 42f),
                "现场正在结算押韵、背景命中与对方破防程度……", subtitleStyle);
            DrawDissCrowdBar(new Rect(command.x + 28f, command.y + 92f,
                    command.width - 56f, 24f),
                Mathf.Clamp(dissLastDamage * 2, 0, 100), warning);
            GUI.Label(new Rect(command.x + 28f, command.y + 134f, command.width - 56f, 42f),
                $"BACKGROUND HIT ×{dissLastWeakHits}　　RHYME CHAIN ×{dissLastRhymeHits}　　DAMAGE {dissLastDamage}",
                bodyStyle);
        }
        else
        {
            var won = DissPlayerWon();
            GUI.Label(new Rect(command.x + 28f, command.y + 26f, command.width - 56f, 50f),
                won ? "YOU CONTROLLED THE CROWD" : "YOU BECAME A REACTION IMAGE",
                titleStyle);
            GUI.Label(new Rect(command.x + 28f, command.y + 86f, command.width - 56f, 48f),
                won
                    ? "观众开始复读你的 Punchline。对手说自己今天状态不好。"
                    : "你输了对战，但节目切片播放量很高。厂牌决定把失败算宣发。",
                bodyStyle);
            if (DrawPhoneActionButton(new Rect(command.x + 28f, command.y + 156f,
                    command.width - 56f, 48f), "返回通讯录 →", true))
                CloseDissBattle();
        }
        GUI.color = Color.white;
    }

    private void DrawDissCrowdBar(Rect rect, int value, Color fill,
        float rotationDegrees = 0f)
    {
        var oldMatrix = GUI.matrix;
        if (Mathf.Abs(rotationDegrees) > .01f)
            GUIUtility.RotateAroundPivot(rotationDegrees, rect.center);

        GUI.color = new Color(.006f, .010f, .016f, .96f);
        GUI.DrawTexture(rect, whiteTexture);

        var track = new Rect(rect.x + 2f, rect.y + 2f,
            Mathf.Max(0f, rect.width - 4f), Mathf.Max(0f, rect.height - 4f));
        GUI.color = new Color(.025f, .035f, .050f, .98f);
        GUI.DrawTexture(track, whiteTexture);

        var ratio = Mathf.Clamp01(value / 100f);
        var filledWidth = track.width * ratio;
        if (filledWidth > .5f)
        {
            var filled = new Rect(track.x, track.y, filledWidth, track.height);
            GUI.color = new Color(fill.r * .76f, fill.g * .76f,
                fill.b * .76f, 1f);
            GUI.DrawTexture(filled, whiteTexture);

            GUI.color = new Color(Mathf.Lerp(fill.r, 1f, .30f),
                Mathf.Lerp(fill.g, 1f, .30f),
                Mathf.Lerp(fill.b, 1f, .30f), .82f);
            GUI.DrawTexture(new Rect(filled.x, filled.y, filled.width, 2f),
                whiteTexture);

            // Hardware-style segment gaps make the meter feel embedded in the
            // illustrated console instead of pasted over it.
            GUI.color = new Color(.006f, .010f, .016f, .70f);
            for (var segment = 1; segment < 10; segment++)
            {
                var gapX = track.x + track.width * segment / 10f;
                if (gapX >= filled.xMax) break;
                GUI.DrawTexture(new Rect(gapX - 1f, track.y, 2f, track.height),
                    whiteTexture);
            }
        }
        GUI.color = Color.white;
        GUI.matrix = oldMatrix;
    }

    private void DrawDissRecordingDeck(Rect command)
    {
        var title = SettingsText("LIVE DISS // 实时唱词", "LIVE DISS // VOICE TRANSCRIPT");
        GUI.Label(new Rect(command.x + 20f, command.y + 10f, 590f, 28f),
            title, subtitleStyle);
        GUI.Label(new Rect(command.x + 615f, command.y + 10f, 395f, 28f),
            SettingsText("录音 → 识别 → 提交 → 伤害",
                "RECORD → RECOGNIZE → SUBMIT → DAMAGE"), phoneNavStyle);

        var controls = new Rect(command.x + 18f, command.y + 42f, 164f, 238f);
        DrawPhoneInsetPanel(controls, new Color(.030f, .020f, .042f),
            isRecording, false);
        GUI.Label(new Rect(controls.x + 10f, controls.y + 8f, controls.width - 20f, 20f),
            isRecording ? "ON AIR" : microphoneInputPreparing ? "CONNECTING" : "MIC READY",
            phoneNavStyle);
        var elapsed = isRecording
            ? Mathf.Clamp(Time.time - recordStartedAt, 0f, MaximumRecordingSeconds)
            : vocalClip != null ? Mathf.Min(vocalClip.length, MaximumRecordingSeconds) : 0f;
        GUI.Label(new Rect(controls.x + 10f, controls.y + 31f, controls.width - 20f, 27f),
            $"{Mathf.FloorToInt(elapsed / 60f):00}:{Mathf.FloorToInt(elapsed % 60f):00} / 01:00",
            subtitleStyle);
        DrawDissInputMeter(new Rect(controls.x + 16f, controls.y + 64f,
            controls.width - 32f, 14f));

        var recordLabel = isArmingRecording
            ? SettingsText($"取消倒数 {countInBeat}", $"CANCEL {countInBeat}")
            : isRecording ? "STOP" : "RECORD";
        if (DrawPhoneActionButton(new Rect(controls.x + 14f, controls.y + 91f,
                controls.width - 28f, 62f), recordLabel, true))
        {
            if (isArmingRecording)
                CancelRecordingCountIn();
            else if (isRecording)
                StopRecording();
            else if (!isTranscribing)
                BeginDissRecording();
        }

        GUI.enabled = !isRecording && !isArmingRecording && !isTranscribing &&
                      (dissTranscriptReady || vocalClip != null);
        if (DrawPhoneActionButton(new Rect(controls.x + 14f, controls.y + 162f,
                controls.width - 28f, 36f), SettingsText("重录", "RETAKE")))
            ResetDissTake();
        GUI.enabled = true;
        if (DrawPhoneActionButton(new Rect(controls.x + 14f, controls.y + 202f,
                controls.width - 28f, 30f), SettingsText("退出", "EXIT")))
            CloseDissBattle();

        var transcriptPanel = new Rect(command.x + 192f, command.y + 42f, 548f, 238f);
        DrawPhoneInsetPanel(transcriptPanel, new Color(.008f, .025f, .030f), false, false);
        var shownTranscript = isRecording
            ? liveTranscript
            : isTranscribing && string.IsNullOrWhiteSpace(dissBattleBars)
                ? liveTranscript
                : dissBattleBars;
        var rows = SplitRecordTranscriptRows(shownTranscript);
        var viewport = new Rect(transcriptPanel.x + 8f, transcriptPanel.y + 8f,
            transcriptPanel.width - 16f, transcriptPanel.height - 36f);
        var contentHeight = Mathf.Max(viewport.height - 2f, rows.Count * 42f);
        dissTranscriptScroll = BeginFunctionalVerticalScrollView(viewport,
            dissTranscriptScroll,
            new Rect(0f, 0f, viewport.width - 18f, contentHeight));
        var rowStyle = new GUIStyle(liveTranscriptStyle)
        {
            fontSize = 14,
            richText = false,
            wordWrap = false,
            clipping = TextClipping.Clip,
            padding = new RectOffset(8, 8, 0, 0)
        };
        if (rows.Count == 0)
        {
            var empty = isArmingRecording
                ? SettingsText("倒数结束后开始识别……", "TRANSCRIPT STARTS AFTER COUNT-IN...")
                : isRecording
                    ? SettingsText("正在听……", "LISTENING...")
                    : isTranscribing
                        ? SettingsText("正在整理完整唱词……", "PROCESSING FULL TRANSCRIPT...")
                        : SettingsText("按下 RECORD，直接对着麦克风开唱。",
                            "PRESS RECORD AND RAP INTO THE MIC.");
            GUI.Label(new Rect(12f, 16f, viewport.width - 42f, 52f), empty, smallStyle);
        }
        for (var index = 0; index < rows.Count; index++)
        {
            var rowRect = new Rect(2f, index * 42f, viewport.width - 24f, 38f);
            GUI.color = index % 2 == 0
                ? new Color(.025f, .075f, .080f, .92f)
                : new Color(.018f, .050f, .060f, .92f);
            GUI.DrawTexture(rowRect, whiteTexture);
            GUI.color = beatIce;
            GUI.Label(new Rect(rowRect.x + 5f, rowRect.y, 30f, rowRect.height),
                $"{index + 1:00}", phoneNavStyle);
            GUI.color = Color.white;
            GUI.Label(new Rect(rowRect.x + 36f, rowRect.y,
                rowRect.width - 82f, rowRect.height), rows[index], rowStyle);
            GUI.Label(new Rect(rowRect.xMax - 43f, rowRect.y,
                38f, rowRect.height), $"{Mathf.Clamp(94 - index * 2, 78, 97)}%", phoneNavStyle);
        }
        EndFunctionalVerticalScrollView(viewport, ref dissTranscriptScroll,
            contentHeight);
        GUI.Label(new Rect(transcriptPanel.x + 10f, transcriptPanel.yMax - 27f,
                transcriptPanel.width - 20f, 20f),
            isTranscribing ? transcriptionStatus : rows.Count > 4
                ? SettingsText($"已保留全部 {rows.Count} 行 · 滚动查看",
                    $"ALL {rows.Count} LINES KEPT · SCROLL TO REVIEW")
                : liveTranscriptionStatus, phoneNavStyle);

        var scorePanel = new Rect(command.x + 750f, command.y + 42f, 272f, 238f);
        DrawPhoneInsetPanel(scorePanel, new Color(.045f, .030f, .020f), false, false);
        GUI.Label(new Rect(scorePanel.x + 10f, scorePanel.y + 7f,
            scorePanel.width - 20f, 22f), SettingsText("DISS 命中点", "DISS TARGETS"),
            phoneNavStyle);
        for (var index = 0; index < 3; index++)
        {
            var chip = new Rect(scorePanel.x + 10f + index * 84f,
                scorePanel.y + 33f, 78f, 35f);
            var hit = DissWeakPointHit(dissBattleBars, index);
            GUI.color = hit ? acid : new Color(.16f, .12f, .18f);
            GUI.DrawTexture(chip, whiteTexture);
            GUI.color = hit ? Color.black : new Color(.72f, .66f, .76f);
            GUI.Label(chip, hit ? $"✓ {dissWeakPointChipLabels[index]}" :
                dissWeakPointChipLabels[index], phoneNavStyle);
            GUI.color = Color.white;
        }

        DrawDissScoreCell(new Rect(scorePanel.x + 10f, scorePanel.y + 78f, 122f, 39f),
            $"DISS HIT ×{dissPreviewWeakHits}", acid);
        DrawDissScoreCell(new Rect(scorePanel.x + 140f, scorePanel.y + 78f, 122f, 39f),
            $"RHYME ×{dissPreviewRhymeHits}", new Color(.72f, .48f, 1f));
        DrawDissScoreCell(new Rect(scorePanel.x + 10f, scorePanel.y + 124f, 122f, 39f),
            $"WORDPLAY {dissPreviewWordplay}%", beatIce);
        DrawDissScoreCell(new Rect(scorePanel.x + 140f, scorePanel.y + 124f, 122f, 39f),
            $"DMG {dissPreviewDamage:00}", warning);

        GUI.enabled = dissTranscriptReady && !isRecording && !isArmingRecording &&
                      !isTranscribing;
        if (DrawPhoneActionButton(new Rect(scorePanel.x + 10f, scorePanel.y + 176f,
                scorePanel.width - 20f, 52f),
                SettingsText("SUBMIT // 造成伤害", "SUBMIT // DEAL DAMAGE"), true))
            ResolvePlayerDiss();
        GUI.enabled = true;
    }

    private void DrawDissInputMeter(Rect rect)
    {
        GUI.color = new Color(.025f, .018f, .032f);
        GUI.DrawTexture(rect, whiteTexture);
        var normalized = isRecording && liveInputLikelyVoice &&
                         liveInputLevel > .004f
            ? Mathf.Clamp01((liveInputLevel - .004f) * 20f)
            : 0f;
        GUI.color = normalized > .75f ? warning : beatIce;
        GUI.DrawTexture(new Rect(rect.x + 2f, rect.y + 2f,
            (rect.width - 4f) * normalized, rect.height - 4f), whiteTexture);
        GUI.color = Color.white;
    }

    private void DrawDissScoreCell(Rect rect, string text, Color accentColor)
    {
        GUI.color = new Color(.018f, .014f, .024f);
        GUI.DrawTexture(rect, whiteTexture);
        GUI.color = accentColor;
        GUI.DrawTexture(new Rect(rect.x, rect.y, 3f, rect.height), whiteTexture);
        GUI.color = Color.white;
        var style = new GUIStyle(phoneNavStyle)
        {
            fontSize = 10,
            fontStyle = FontStyle.Bold,
            normal = { textColor = accentColor }
        };
        GUI.Label(rect, text, style);
    }

    private void BeginDissRecording()
    {
        if (!dissBattleOpen || dissBattlePhase != 0) return;
        ResetDissTake(false);
        StartRecording();
    }

    private void UpdateDissTextDraft(string draft)
    {
        dissBattleBars = draft ?? string.Empty;
        dissTranscriptScroll = Vector2.zero;
        dissPreviewAnalysis = null;
        dissSemanticAnalysisGeneration++;
        if (string.IsNullOrWhiteSpace(dissBattleBars))
        {
            dissTranscriptReady = false;
            dissPreviewDamage = 0;
            dissPreviewWeakHits = 0;
            dissPreviewRhymeHits = 0;
            dissPreviewWordplay = 0;
            return;
        }
        PrepareDissDamagePreview(false);
        dissBattleLog = dissPreviewWeakHits > 0
            ? SettingsText($"攻击词已命中 {dissPreviewWeakHits} 个对手弱点，可以提交。",
                $"ATTACK BAR HITS {dissPreviewWeakHits} WEAKNESSES — READY TO SUBMIT.")
            : SettingsText("继续结合档案完善攻击；押韵和文字表达也会增加伤害。",
                "USE THE DOSSIER TO SHARPEN THE ATTACK. RHYMES AND WORDPLAY ALSO ADD DAMAGE.");
    }

    private void ResetDissTake(bool restartMicrophone = true)
    {
        CancelDissRecording();
        ResetDissMicMeter();
        dissBattleBars = "";
        dissTranscriptReady = false;
        dissPreviewDamage = 0;
        dissPreviewWeakHits = 0;
        dissPreviewRhymeHits = 0;
        dissPreviewWordplay = 0;
        dissPreviewAnalysis = null;
        dissSemanticAnalysisGeneration++;
        dissTranscriptScroll = Vector2.zero;
        transcribedLyrics = "";
        liveTranscript = "";
        vocalClip = null;
        if (restartMicrophone && dissBattleOpen)
            BeginMicrophoneWarmup();
    }

    private void CancelDissRecording()
    {
        isRecording = false;
        isArmingRecording = false;
        countInBeat = 0;
        CancelLiveTranscription(false);
        CancelFinalTranscription();
        StopMicrophoneInput();
        ResetDissMicMeter();
    }

    private IEnumerator TranscribeDissVocalRoutine(int generation)
    {
        // Live ASR has already processed overlapping snapshots during the
        // performance. A useful phrase is enough to score a Diss, so lock it
        // immediately instead of transcribing the complete Take a second time.
        var fastTranscript = CleanTranscript(liveTranscript);
        if (IsUsefulTranscriptForCurrentTake(fastTranscript, false))
        {
            transcribedLyrics = fastTranscript;
            transcriptionStatus = SettingsText(
                "实时唱词已锁定 · 可立即提交",
                "LIVE TRANSCRIPT LOCKED · READY TO SUBMIT");
        }
        else
        {
            yield return StartCoroutine(TranscribeVocalRoutine(generation));
        }
        if (!dissBattleOpen || dissBattlePhase != 0 ||
            generation != transcriptionGeneration)
            yield break;
        dissBattleBars = CleanTranscript(!string.IsNullOrWhiteSpace(transcribedLyrics)
            ? transcribedLyrics : liveTranscript);
        if (string.IsNullOrWhiteSpace(dissBattleBars))
        {
            dissTranscriptReady = false;
            dissBattleLog = SettingsText(
                "没有听清唱词。靠近麦克风重录，这一轮不会自动提交。",
                "THE MIC DIDN'T CATCH THAT. RETAKE—NOTHING WAS SUBMITTED.");
            yield break;
        }
        PrepareDissDamagePreview();
        dissTranscriptScroll.y = 100000f;
        dissBattleLog = dissPreviewWeakHits > 0
            ? SettingsText($"已听清。真正攻击到 {dissPreviewWeakHits} 个对手弱点，提交后结算伤害。",
                $"TRANSCRIPT LOCKED. {dissPreviewWeakHits} REAL WEAKNESSES HIT—READY TO SUBMIT.")
            : SettingsText("唱词已识别。提到话题不等于攻击弱点；押韵和踩拍仍会造成伤害。",
                "TRANSCRIPT LOCKED. A TOPIC MENTION IS NOT A WEAKNESS HIT; RHYME AND TIMING STILL DEAL DAMAGE.");
    }

    private void PrepareDissDamagePreview(bool refineWithLocalAi = true)
    {
        dissPreviewAnalysis = DissWeaknessAnalyzer.Analyze(dissBattleBars,
            dissOpponentProfileIndex);
        ApplyDissPreviewAnalysis(dissPreviewAnalysis);
        LogDissAnalysis(dissPreviewAnalysis, "Rules");
        var semanticGeneration = ++dissSemanticAnalysisGeneration;
        if (refineWithLocalAi && localAiEnabled)
            StartCoroutine(RefineDissSemanticAnalysisRoutine(
                semanticGeneration, dissPreviewAnalysis));
        dissTranscriptReady = true;
    }

    private void ApplyDissPreviewAnalysis(DissVerseAnalysis analysis)
    {
        dissPreviewWeakHits = analysis != null ? analysis.HitCount : 0;
        dissPreviewRhymeHits = Mathf.Clamp(
            FindLikelyRhymeEndings(dissBattleBars).Count / 2, 0, 6);
        var compactLength = 0;
        var creativeLines = 0;
        if (analysis != null)
            for (var index = 0; index < analysis.lines.Count; index++)
            {
                var line = analysis.lines[index];
                if (line.creativeBonus) creativeLines++;
                var source = line.line ?? string.Empty;
                for (var character = 0; character < source.Length; character++)
                    if (char.IsLetterOrDigit(source[character])) compactLength++;
            }
        dissPreviewWordplay = Mathf.Clamp(compactLength * 2 +
            dissPreviewRhymeHits * 12 + creativeLines * 10, 0, 100);
        dissPreviewDamage = Mathf.Clamp(
            8 + dissPreviewWeakHits * 12 + dissPreviewRhymeHits * 5 +
            Mathf.RoundToInt(dissPreviewWordplay * .08f), 8, 62);
    }

    private bool DissWeakPointHit(string bars, int index)
    {
        var profile = DissWeaknessCatalog.GetProfile(dissOpponentProfileIndex);
        if (string.IsNullOrWhiteSpace(bars) || index < 0 ||
            index >= profile.weaknesses.Length) return false;
        return CurrentDissAnalysis(bars).WeaknessHit(
            profile.weaknesses[index].id);
    }

    private void ResolvePlayerDiss()
    {
        if (dissBattlePhase != 0 || !dissTranscriptReady ||
            string.IsNullOrWhiteSpace(dissBattleBars)) return;
        dissLastWeakHits = dissPreviewWeakHits;
        dissLastRhymeHits = dissPreviewRhymeHits;
        dissLastDamage = dissPreviewDamage;
        dissBattleLog = dissLastWeakHits > 0
            ? $"弱点命中 ×{dissLastWeakHits}！观众听见了不该公开的部分。"
            : dissLastRhymeHits > 0
                ? $"没有查档案，但押韵形成了 ×{dissLastRhymeHits} 连击。"
                : "攻击方向不明。观众礼貌性发出了一声“喔”。";
        dissBattlePhase = 1;
        StopMicrophoneInput();
        dissKnifeTargetsOpponent = true;
        dissKnifeStartedAt = Time.unscaledTime;
        PlayReleaseSfx(releaseRevealClip, 1.24f, .56f);
        StartCoroutine(ResolveDissRoundRoutine(dissBattleGeneration));
    }

    private int CountDissWeakPointHits(string bars)
    {
        return string.IsNullOrWhiteSpace(bars)
            ? 0 : CurrentDissAnalysis(bars).HitCount;
    }

    private DissVerseAnalysis CurrentDissAnalysis(string bars)
    {
        if (dissPreviewAnalysis == null ||
            dissPreviewAnalysis.opponentIndex != dissOpponentProfileIndex ||
            !string.Equals(dissPreviewAnalysis.sourceText, bars,
                StringComparison.Ordinal))
            dissPreviewAnalysis = DissWeaknessAnalyzer.Analyze(bars,
                dissOpponentProfileIndex);
        return dissPreviewAnalysis;
    }

    private void LogDissAnalysis(DissVerseAnalysis analysis, string source)
    {
        if (analysis == null) return;
        for (var lineIndex = 0; lineIndex < analysis.lines.Count; lineIndex++)
        {
            var line = analysis.lines[lineIndex];
            var candidates = new StringBuilder();
            for (var candidateIndex = 0;
                 candidateIndex < line.candidates.Count; candidateIndex++)
            {
                var candidate = line.candidates[candidateIndex];
                if (candidates.Length > 0) candidates.Append('\n');
                candidates.Append(candidate.weaknessId)
                    .Append(": keyword ")
                    .Append(candidate.keywordScore.ToString("0.00"))
                    .Append(" / semantic ")
                    .Append(candidate.semanticScore.ToString("0.00"));
            }
            Debug.Log($"[DISS ANALYSIS]\nSource: {source}" +
                      $"\nOpponent: {analysis.opponentId}" +
                      $"\nLine: {line.line}" +
                      $"\nCandidate Weaknesses:\n{candidates}" +
                      $"\nMatched: {line.matchedWeaknessId}" +
                      $"\nSemantic: {line.semanticScore:0.00}" +
                      $"\nHIT: {line.hit.ToString().ToUpperInvariant()}" +
                      $"\nCreative: {line.creativeBonus.ToString().ToUpperInvariant()}" +
                      $"\nConfidence: {line.confidence:0.00}" +
                      $"\nReason: {line.reason}");
        }
    }

    [Serializable]
    private sealed class DissSemanticAiEnvelope
    {
        public DissSemanticAiMatch[] matches =
            Array.Empty<DissSemanticAiMatch>();
    }

    [Serializable]
    private sealed class DissSemanticAiMatch
    {
        public int lineIndex;
        public string weaknessId;
        public float semanticScore;
        public bool hit;
        public bool creativeBonus;
        public float confidence;
        public string reason;
    }

    private IEnumerator RefineDissSemanticAnalysisRoutine(int generation,
        DissVerseAnalysis analysis)
    {
        if (analysis == null || analysis.lines.Count == 0) yield break;
        var prompt = BuildDissSemanticAnalysisPrompt(analysis);
        var requestData = new OllamaRequest
        {
            prompt = prompt,
            options = new OllamaOptions { temperature = .10f, num_predict = 420 }
        };
        using (var request = CreateOllamaRequest(requestData, 8))
        {
            yield return request.SendWebRequest();
            if (generation != dissSemanticAnalysisGeneration ||
                !dissBattleOpen || dissBattlePhase != 0 ||
                !ReferenceEquals(analysis, dissPreviewAnalysis))
                yield break;
            if (request.result != UnityWebRequest.Result.Success)
            {
                Debug.Log($"[DISS ANALYSIS]\nSource: Ollama fallback" +
                          $"\nReason: {request.error}");
                yield break;
            }

            DissSemanticAiEnvelope envelope = null;
            try
            {
                var response = JsonUtility.FromJson<OllamaResponse>(
                    request.downloadHandler.text);
                envelope = JsonUtility.FromJson<DissSemanticAiEnvelope>(
                    ExtractDissSemanticJson(response != null
                        ? response.response : ""));
            }
            catch (Exception exception)
            {
                Debug.Log($"[DISS ANALYSIS]\nSource: Ollama rejected" +
                          $"\nReason: {exception.Message}");
            }
            if (envelope == null || envelope.matches == null) yield break;
            var profile = DissWeaknessCatalog.GetProfile(
                dissOpponentProfileIndex);
            for (var index = 0; index < envelope.matches.Length; index++)
                ApplyDissSemanticAiMatch(analysis, profile,
                    envelope.matches[index]);
            analysis.RebuildHits();
            ApplyDissPreviewAnalysis(analysis);
            LogDissAnalysis(analysis, "Ollama semantic refinement");
            dissBattleLog = dissPreviewWeakHits > 0
                ? SettingsText(
                    $"语义分析完成。命中 {dissPreviewWeakHits} 个真正弱点。",
                    $"SEMANTIC CHECK COMPLETE. {dissPreviewWeakHits} WEAKNESSES HIT.")
                : SettingsText(
                    "语义分析完成。提到了话题，但还没有真正攻击到弱点。",
                    "SEMANTIC CHECK COMPLETE. TOPICS FOUND, BUT NO WEAKNESS ATTACKED.");
        }
    }

    private string BuildDissSemanticAnalysisPrompt(DissVerseAnalysis analysis)
    {
        var profile = DissWeaknessCatalog.GetProfile(
            dissOpponentProfileIndex);
        var prompt = new StringBuilder();
        prompt.AppendLine("/no_think");
        prompt.AppendLine("Judge whether each rap line attacks a real opponent weakness. Keywords are hints only. A topic mention without criticism is NOT a hit. Creative metaphors and jokes can hit without any listed keyword. Judge Chinese, English, and mixed-language lines by the same concept.");
        prompt.AppendLine("Return JSON only, no markdown: {\"matches\":[{\"lineIndex\":0,\"weaknessId\":\"id or empty\",\"semanticScore\":0.0,\"hit\":false,\"creativeBonus\":false,\"confidence\":0.0,\"reason\":\"short reason\"}]}");
        prompt.AppendLine("OPPONENT: " + profile.id);
        prompt.AppendLine("WEAKNESSES:");
        for (var index = 0; index < profile.weaknesses.Length; index++)
        {
            var weakness = profile.weaknesses[index];
            prompt.Append(weakness.id).Append(" | ")
                .Append(weakness.semanticMeaningEN).Append(" | ")
                .AppendLine(weakness.semanticMeaningCN);
        }
        prompt.AppendLine("LINES:");
        for (var index = 0; index < analysis.lines.Count; index++)
            prompt.Append(index).Append(": ")
                .AppendLine(analysis.lines[index].line);
        return prompt.ToString();
    }

    private static string ExtractDissSemanticJson(string response)
    {
        if (string.IsNullOrWhiteSpace(response)) return "{}";
        var start = response.IndexOf('{');
        var end = response.LastIndexOf('}');
        return start >= 0 && end > start
            ? response.Substring(start, end - start + 1)
            : "{}";
    }

    private static void ApplyDissSemanticAiMatch(DissVerseAnalysis analysis,
        DissOpponentWeaknessProfile profile, DissSemanticAiMatch match)
    {
        if (match == null || match.lineIndex < 0 ||
            match.lineIndex >= analysis.lines.Count)
            return;
        DissWeakness weakness = null;
        for (var index = 0; index < profile.weaknesses.Length; index++)
            if (string.Equals(profile.weaknesses[index].id,
                    match.weaknessId, StringComparison.OrdinalIgnoreCase))
            {
                weakness = profile.weaknesses[index];
                break;
            }
        var line = analysis.lines[match.lineIndex];
        if (weakness == null || !match.hit || match.semanticScore < .68f)
        {
            // Do not let a small local model erase a strong deterministic
            // Core + Attack hit. It only rejects genuinely ambiguous rules.
            if (line.semanticScore < .84f && match.confidence >= .72f)
            {
                line.hit = false;
                line.creativeBonus = false;
                line.reason = string.IsNullOrWhiteSpace(match.reason)
                    ? "Semantic model found no anchored weakness attack."
                    : match.reason.Trim();
            }
            return;
        }

        line.matchedWeaknessId = weakness.id;
        line.semanticScore = Mathf.Clamp01(match.semanticScore);
        line.hit = true;
        line.creativeBonus = match.creativeBonus ||
                             line.keywordScore < .58f;
        line.confidence = Mathf.Clamp01(Mathf.Max(match.confidence,
            line.semanticScore));
        line.reason = string.IsNullOrWhiteSpace(match.reason)
            ? weakness.semanticMeaningEN : match.reason.Trim();
        for (var index = 0; index < line.candidates.Count; index++)
            if (string.Equals(line.candidates[index].weaknessId, weakness.id,
                    StringComparison.OrdinalIgnoreCase))
                line.candidates[index].semanticScore = line.semanticScore;
    }

    private IEnumerator ResolveDissRoundRoutine(int generation)
    {
        yield return new WaitForSecondsRealtime(.72f);
        if (!dissBattleOpen || generation != dissBattleGeneration) yield break;
        dissOpponentCrowd = Mathf.Max(0, dissOpponentCrowd - dissLastDamage);
        dissOpponentHitUntil = Time.unscaledTime + .62f;
        PlayReleaseSfx(releaseRewardClip, .92f, .82f);
        if (dissOpponentCrowd <= 0)
        {
            FinishDissBattle();
            yield break;
        }

        yield return new WaitForSecondsRealtime(.95f);
        if (!dissBattleOpen || generation != dissBattleGeneration) yield break;
        BuildOpponentDiss(out dissOpponentLastBar, out var opponentDamage,
            out dissOpponentVoiceKey);
        dissLastDamage = opponentDamage;
        dissLastWeakHits = 1;
        dissLastRhymeHits = 1;
        dissBattleLog = SettingsText(
            "DISS BACK！他翻出了你的厂牌旧账。BACKGROUND HIT ×1，RHYME CHAIN ×1。",
            "DISS BACK! HE DUG UP YOUR LABEL'S OLD BUSINESS. BACKGROUND HIT ×1, RHYME CHAIN ×1.");
        yield return StartCoroutine(PlayOpponentDissVoiceRoutine(
            dissOpponentLastBar, generation));
        if (!dissBattleOpen || generation != dissBattleGeneration) yield break;
        dissKnifeTargetsOpponent = false;
        dissKnifeStartedAt = Time.unscaledTime;
        PlayReleaseSfx(releaseRevealClip, .82f, .54f);
        yield return new WaitForSecondsRealtime(.72f);
        if (!dissBattleOpen || generation != dissBattleGeneration) yield break;
        dissPlayerCrowd = Mathf.Max(0, dissPlayerCrowd - opponentDamage);
        dissPlayerHitUntil = Time.unscaledTime + .62f;
        PlayReleaseSfx(releaseRewardClip, .72f, .78f);
        yield return new WaitForSecondsRealtime(.80f);
        if (!dissBattleOpen || generation != dissBattleGeneration) yield break;

        dissBattleRound++;
        if (dissPlayerCrowd <= 0)
        {
            FinishDissBattle();
            yield break;
        }

        dissBattleBars = "";
        dissTranscriptReady = false;
        dissPreviewDamage = 0;
        dissPreviewWeakHits = 0;
        dissPreviewRhymeHits = 0;
        dissPreviewWordplay = 0;
        dissBattlePhase = 0;
        dissBattleLog = SettingsText(
            $"ROUND {dissBattleRound + 1}：上一轮已经被剪成短视频。继续把场子抢回来。",
            $"ROUND {dissBattleRound + 1}: THE LAST ROUND IS ALREADY A CLIP. TAKE THE ROOM BACK.");
        // The next Diss turn remains text-only; no microphone warmup is needed.
    }

    private void BuildOpponentDiss(out string opponentBar, out int damage,
        out string voiceKey)
    {
        var opponentKey = dissOpponentProfileIndex == 1 ? "vanta" :
            dissOpponentProfileIndex == 2 ? "static" : "rusty";

        // The first counter in every match carries the same required story
        // fact: KAYO was the old label's remembered name. Each opponent says
        // it in their own voice, but the information can never be skipped.
        if (dissBattleRound == 0)
        {
            voiceKey = opponentKey + "_kayo";
            opponentBar = Loc("diss.opponent." + opponentKey + ".kayo");
            damage = dissOpponentProfileIndex == 2 ? 33 : 32;
            return;
        }

        var triggers = new List<string>();
        if (dissOpponentProfileIndex == 0)
        {
            if (fans < 25) triggers.Add("fans");
            if (cash < 250) triggers.Add("cash");
            if (plays < 2500) triggers.Add("plays");
            if (streetReputation < 25) triggers.Add("street");
        }
        else if (dissOpponentProfileIndex == 1)
        {
            if (flowScore < 55) triggers.Add("flow");
            if (CurrentLyricDraftScore() < 55) triggers.Add("lyrics");
            if (plays < 2500) triggers.Add("plays");
            if (fans < 25) triggers.Add("fans");
            var melodyAverage = (melodyGrooveScore + melodyEmotionScore +
                                 melodyCatchyScore) / 3f;
            if (melodyAverage < 50f) triggers.Add("beat");
        }
        else
        {
            if (fans < 25) triggers.Add("fans");
            if (plays < 2500) triggers.Add("plays");
            if (cash < 250) triggers.Add("cash");
            if (labelHealth < 30 || daysLeft <= 3) triggers.Add("crisis");
            if (HasConsecutiveLowDissRatings()) triggers.Add("ratings");
        }

        var trigger = triggers.Count == 0
            ? "generic"
            : triggers[(dissBattleRound - 1) % triggers.Count];
        voiceKey = opponentKey + "_" + trigger;
        opponentBar = Loc("diss.opponent." + opponentKey + "." + trigger);
        damage = OpponentDissDamage(opponentKey, trigger);
    }

    private bool HasConsecutiveLowDissRatings()
    {
        var count = recentReleaseRatings.Count;
        return count >= 2 && recentReleaseRatings[count - 1] < 58 &&
               recentReleaseRatings[count - 2] < 58;
    }

    private static int OpponentDissDamage(string opponentKey, string trigger)
    {
        if (trigger == "generic") return opponentKey == "static" ? 31 : 30;
        if (trigger == "crisis" || trigger == "beat") return 36;
        if (trigger == "street" || trigger == "flow" || trigger == "ratings")
            return 35;
        if (trigger == "cash" || trigger == "lyrics") return 34;
        if (trigger == "plays") return 33;
        return 32;
    }

    private string VisibleOpponentDissBar()
    {
        if (dissOpponentVoiceGenerating)
            return SettingsText("正在合成对手人声……", "SYNTHESIZING OPPONENT VOICE...");
        if (dissOpponentVoiceQueued)
            return SettingsText("对手已经抢麦，下一小节开口……",
                "OPPONENT HAS THE MIC — DROPPING ON THE NEXT BAR...");
        if (!dissOpponentVoicePlaying ||
            string.IsNullOrEmpty(dissOpponentLastBar))
            return dissOpponentLastBar;

        var progress = Mathf.Clamp01((Time.unscaledTime -
            dissOpponentVoiceStartedAt) / Mathf.Max(.1f, dissOpponentVoiceDuration));
        var visible = Mathf.Clamp(
            Mathf.CeilToInt(dissOpponentLastBar.Length * progress),
            1, dissOpponentLastBar.Length);
        return dissOpponentLastBar.Substring(0, visible);
    }

    private IEnumerator PlayOpponentDissVoiceRoutine(string text, int generation)
    {
        StopOpponentDissVoice();
        dissOpponentVoiceGenerating = true;
        dissOpponentVoiceClip = LoadPreGeneratedOpponentDissTake(
            dissOpponentVoiceKey);
        dissOpponentVoiceClipOwned = false;
        var outputPath = "";
        var audioType = AudioType.AIFF;
        System.Diagnostics.ProcessStartInfo startInfo = null;

        // Cached expressive AI takes are the shipping path. Native system TTS
        // remains a no-network fallback for missing development assets.
        if (dissOpponentVoiceClip == null)
        {
            var performanceText = BuildOpponentPerformanceText(text);
            outputPath = Path.Combine(Application.temporaryCachePath,
                $"undergo-opponent-{generation}-{dissBattleRound}.aiff");
#if UNITY_STANDALONE_OSX || UNITY_EDITOR_OSX
            var voice = !UsesEnglishContent()
                ? "Rocko (Chinese (China mainland))"
                : "Rocko (English (US))";
            var speechRate = !UsesEnglishContent() ? 184 : 178;
            startInfo = new System.Diagnostics.ProcessStartInfo
            {
                FileName = "/usr/bin/say",
                Arguments = $"-v {QuoteProcessArgument(voice)} -r {speechRate} -o " +
                            $"{QuoteProcessArgument(outputPath)} " +
                            $"{QuoteProcessArgument(performanceText)}",
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardError = true
            };
#elif UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
            outputPath = Path.ChangeExtension(outputPath, ".wav");
            audioType = AudioType.WAV;
            var escapedPath = outputPath.Replace("'", "''");
            var escapedText = performanceText.Replace("'", "''").Replace("\n", " ");
            var script = "$v=New-Object System.Speech.Synthesis.SpeechSynthesizer;" +
                         "$v.Rate=0;$v.Volume=100;" +
                         $"$v.SetOutputToWaveFile('{escapedPath}');" +
                         $"$v.Speak('{escapedText}');$v.Dispose();";
            var encoded = Convert.ToBase64String(Encoding.Unicode.GetBytes(script));
            startInfo = new System.Diagnostics.ProcessStartInfo
            {
                FileName = "powershell.exe",
                Arguments = $"-NoProfile -NonInteractive -EncodedCommand {encoded}",
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardError = true
            };
#endif

            if (startInfo != null)
            {
                try
                {
                    if (File.Exists(outputPath)) File.Delete(outputPath);
                    dissOpponentVoiceProcess =
                        System.Diagnostics.Process.Start(startInfo);
                }
                catch
                {
                    dissOpponentVoiceProcess = null;
                }
            }

            var synthesisStartedAt = Time.realtimeSinceStartup;
            while (dissOpponentVoiceProcess != null &&
                   !dissOpponentVoiceProcess.HasExited &&
                   Time.realtimeSinceStartup - synthesisStartedAt < 15f)
            {
                if (!dissBattleOpen || generation != dissBattleGeneration)
                {
                    StopOpponentDissVoice();
                    yield break;
                }
                yield return null;
            }

            if (dissOpponentVoiceProcess != null &&
                !dissOpponentVoiceProcess.HasExited)
            {
                try { dissOpponentVoiceProcess.Kill(); }
                catch { }
            }
            if (dissOpponentVoiceProcess != null)
            {
                dissOpponentVoiceProcess.Dispose();
                dissOpponentVoiceProcess = null;
            }

            if (File.Exists(outputPath))
            {
                using (var request = UnityWebRequestMultimedia.GetAudioClip(
                           new Uri(outputPath).AbsoluteUri, audioType))
                {
                    yield return request.SendWebRequest();
                    if (request.result == UnityWebRequest.Result.Success)
                    {
                        dissOpponentVoiceClip =
                            DownloadHandlerAudioClip.GetContent(request);
                        dissOpponentVoiceClipOwned = dissOpponentVoiceClip != null;
                    }
                }
            }
        }

        dissOpponentVoiceGenerating = false;
        if (dissOpponentVoiceClip != null)
        {
            var barDelay = SecondsUntilNextDissBar();
            if (barDelay > .06f)
            {
                dissOpponentVoiceQueued = true;
                var barStartsAt = Time.unscaledTime + barDelay;
                while (Time.unscaledTime < barStartsAt)
                {
                    if (!dissBattleOpen || generation != dissBattleGeneration)
                    {
                        StopOpponentDissVoice();
                        yield break;
                    }
                    yield return null;
                }
                dissOpponentVoiceQueued = false;
            }
        }

        if (dissOpponentVoiceSource != null)
            dissOpponentVoiceSource.pitch = 1f;
        var estimatedDuration = Mathf.Clamp(text.Length * .09f, 2.2f, 6.5f);
        dissOpponentVoiceDuration = dissOpponentVoiceClip != null
            ? dissOpponentVoiceClip.length /
              Mathf.Max(.1f, dissOpponentVoiceSource.pitch)
            : estimatedDuration;
        dissOpponentVoiceStartedAt = Time.unscaledTime;
        dissOpponentVoicePlaying = true;
        var previousBeatVolume = beatSource != null ? beatSource.volume : 0f;
        if (beatSource != null) beatSource.volume = previousBeatVolume * .68f;
        if (dissOpponentVoiceSource != null && dissOpponentVoiceClip != null)
        {
            dissOpponentVoiceSource.clip = dissOpponentVoiceClip;
            dissOpponentVoiceSource.Play();
        }

        while (Time.unscaledTime - dissOpponentVoiceStartedAt <
               dissOpponentVoiceDuration)
        {
            if (!dissBattleOpen || generation != dissBattleGeneration)
            {
                if (beatSource != null) beatSource.volume = previousBeatVolume;
                StopOpponentDissVoice();
                yield break;
            }
            yield return null;
        }
        if (beatSource != null) beatSource.volume = previousBeatVolume;
        dissOpponentVoicePlaying = false;
        try
        {
            if (!string.IsNullOrEmpty(outputPath) && File.Exists(outputPath))
                File.Delete(outputPath);
        }
        catch { }
    }

    private AudioClip LoadPreGeneratedOpponentDissTake(string voiceKey)
    {
        var language = UsesEnglishContent() ? "en" : "zh";
        var safeKey = string.IsNullOrWhiteSpace(voiceKey) ? "default" : voiceKey;
        var resourcePath = $"Audio/Diss/Opponent/{language}/{safeKey}";
        var takes = Resources.LoadAll<AudioClip>(resourcePath);
        if (takes == null || takes.Length == 0) return null;
        Array.Sort(takes, (left, right) =>
            string.CompareOrdinal(left.name, right.name));

        var historyKey = $"{language}/{safeKey}";
        dissOpponentVoiceLastTakes.TryGetValue(historyKey, out var lastTake);
        var nextTake = UnityEngine.Random.Range(0, takes.Length);
        if (takes.Length > 1 && dissOpponentVoiceLastTakes.ContainsKey(historyKey))
        {
            nextTake = UnityEngine.Random.Range(0, takes.Length - 1);
            if (nextTake >= lastTake) nextTake++;
        }
        dissOpponentVoiceLastTakes[historyKey] = nextTake;
        return takes[nextTake];
    }

    private float SecondsUntilNextDissBar()
    {
        if (beatSource == null || beatSource.clip == null ||
            !beatSource.isPlaying) return 0f;
        var bpm = Mathf.Max(1f, CurrentPerformanceBpm());
        var barDuration = 240f / bpm;
        var positionInBar = Mathf.Repeat(beatSource.time, barDuration);
        if (positionInBar <= .08f) return 0f;
        var delay = barDuration - positionInBar;
        return delay <= .08f ? 0f : delay;
    }

    private string BuildOpponentPerformanceText(string text)
    {
        if (string.IsNullOrWhiteSpace(text)) return text;
        var rawLines = text.Replace("\r", "").Split('\n');
        var lines = new List<string>();
        foreach (var rawLine in rawLines)
        {
            var line = rawLine.Trim();
            if (line.Length > 0) lines.Add(line.TrimEnd('.', ',', '!', '?', '。', '，', '！', '？'));
        }
        if (lines.Count == 0) return text;
#if UNITY_STANDALONE_OSX || UNITY_EDITOR_OSX
        if (lines.Count == 1) return $"[[rate 182]]{lines[0]}!";
        return $"[[rate 188]]{lines[0]}! [[slnc 170]] " +
               $"[[rate 174]]{string.Join(". [[slnc 130]] ", lines.GetRange(1, lines.Count - 1))}!";
#else
        return string.Join("! ... ", lines) + "!";
#endif
    }

    private void StopOpponentDissVoice()
    {
        dissOpponentVoiceGenerating = false;
        dissOpponentVoicePlaying = false;
        dissOpponentVoiceQueued = false;
        if (dissOpponentVoiceSource != null)
        {
            dissOpponentVoiceSource.Stop();
            dissOpponentVoiceSource.clip = null;
        }
        if (dissOpponentVoiceProcess != null)
        {
            try
            {
                if (!dissOpponentVoiceProcess.HasExited)
                    dissOpponentVoiceProcess.Kill();
            }
            catch { }
            dissOpponentVoiceProcess.Dispose();
            dissOpponentVoiceProcess = null;
        }
        if (dissOpponentVoiceClip != null && dissOpponentVoiceClipOwned)
        {
            Destroy(dissOpponentVoiceClip);
        }
        dissOpponentVoiceClip = null;
        dissOpponentVoiceClipOwned = false;
    }

    private void FinishDissBattle()
    {
        dissBattlePhase = 2;
        var won = DissPlayerWon();
        dissBattleLog = won
            ? SettingsText("主持人：胜者 UNDERGO。输家要求删除未经授权的物流截图。",
                "HOST: UNDERGO WINS. THE LOSER REQUESTS REMOVAL OF UNAUTHORIZED SHIPPING SCREENSHOTS.")
            : SettingsText("主持人：对手获胜。你单膝跪地，把金链交给了北区传说。",
                "HOST: YOUR OPPONENT WINS. YOU DROP TO ONE KNEE AND HAND OVER THE GOLD CHAIN.");
        if (dissRewardClaimed) return;
        dissRewardClaimed = true;
        var fanReward = won ? 18 : 6;
        var cashReward = won ? 120 : 35;
        var streetReward = won ? 10 : 2;
        var trafficReward = won ? 1200 : 240;
        fans += fanReward;
        cash += cashReward;
        streetReputation = Mathf.Clamp(
            streetReputation + streetReward, 0, 999);
        internetTraffic = Mathf.Max(0, internetTraffic + trafficReward);
        status = SettingsText(
            $"DISS 战结束 · 街头声望 +{streetReward} · 流量 +{trafficReward:N0}",
            $"DISS COMPLETE · STREET REP +{streetReward} · TRAFFIC +{trafficReward:N0}");
    }

    private bool DissPlayerWon()
    {
        return dissOpponentCrowd <= 0 && dissPlayerCrowd > 0;
    }

    private void DrawDissKnifeAnimation()
    {
        var elapsed = Time.unscaledTime - dissKnifeStartedAt;
        if (elapsed < 0f || elapsed > .72f) return;
        var progress = Mathf.Clamp01(elapsed / .72f);
        var from = dissKnifeTargetsOpponent ? new Vector2(390f, 345f) : new Vector2(760f, 190f);
        var to = dissKnifeTargetsOpponent ? new Vector2(760f, 190f) : new Vector2(390f, 345f);
        var point = Vector2.Lerp(from, to, progress);
        var attackColor = dissKnifeTargetsOpponent
            ? new Color(.16f, .78f, 1f)
            : new Color(1f, .10f, .20f);
        var direction = dissKnifeTargetsOpponent ? 1f : -1f;
        for (var trail = 3; trail >= 1; trail--)
        {
            GUI.color = new Color(attackColor.r, attackColor.g,
                attackColor.b, .24f - trail * .045f);
            GUI.DrawTexture(new Rect(point.x - 23f - direction * trail * 13f,
                point.y - 3f, 40f, 6f), whiteTexture);
        }
        GUI.color = attackColor;
        GUI.DrawTexture(new Rect(point.x - 25f, point.y - 4f, 50f, 8f),
            whiteTexture);
        GUI.DrawTexture(new Rect(point.x +
            (dissKnifeTargetsOpponent ? 16f : -24f), point.y - 10f,
            9f, 20f), whiteTexture);
        GUI.color = Color.white;
    }

    private void DrawContactAvatar(Rect rect, int publisher, bool unlocked)
    {
        if (publisher == ListenerContactIndex)
        {
            DrawReleaseCommentAvatar(rect, "@lastseen_2am", beatRose);
            return;
        }
        if (publisher == ProducerContactIndex)
        {
            DrawReleaseCommentAvatar(rect, "@808archive", beatLavender);
            return;
        }
        if (publisher == DissContactIndex)
        {
            DrawDissAvatar(rect, false);
            return;
        }
        if (contactAvatars != null)
        {
            // The contact sheet predates the DJ Mike story. Its third portrait
            // is the underground DJ, while the second works better as the
            // later radio contact, so map those two story roles explicitly.
            var avatarIndex = publisher == 1 ? 2 : publisher == 2 ? 1 : publisher;
            GUI.color = unlocked ? Color.white : new Color(.20f, .20f, .24f);
            GUI.DrawTextureWithTexCoords(rect, contactAvatars,
                new Rect(avatarIndex * .25f, 0f, .25f, 1f));
            GUI.color = Color.white;
        }
        else
        {
            GUI.color = unlocked ? new Color(.20f, .10f, .28f) : new Color(.08f, .07f, .09f);
            GUI.DrawTexture(rect, whiteTexture);
            GUI.color = Color.white;
        }
    }

    private bool IsPhoneContactUnlocked(int contact)
    {
        // The debug FEAT offer can arrive before the opening contract. Keep
        // its sender reachable after the popup is opened or dismissed.
        if (DebugTriggerProducerFeatAtCareerStart &&
            contact == ProducerContactIndex &&
            careerEventSeen[ProducerInviteEventIndex])
            return true;

        // The first contract is deliberately linear. Until Still Alive is
        // released, only its publisher (the label boss) can be contacted.
        if (!completedTasks[0])
            return contact == briefPublishers[0];

        if (contact == 0)
            return true;
        if (contact == 1)
            // Task 02 belongs to DJ Mike. The old flow only unlocked this
            // contact after the optional kit-reward sequence had fully closed,
            // so the job could exist while its conversation stayed hidden.
            // A pending assignment must always make its sender reachable.
            return djMikeContactUnlocked ||
                   NextAvailableTaskForPublisher(contact) >= 0;
        if (contact == ListenerContactIndex)
            return completedTasks[2];
        if (contact == DissContactIndex)
            return completedTasks[2];
        if (contact == ProducerContactIndex)
            return careerEventSeen[ProducerInviteEventIndex] ||
                   producerCollabActive;
        if (!completedTasks[1])
            return false;
        return contact >= 0 && contact < publisherFanRequirements.Length &&
               fans >= publisherFanRequirements[contact];
    }

    private int NextAvailableTaskForPublisher(int publisher)
    {
        // One conversation exposes one assignment. Always finish the earliest
        // pending brief from this contact before they send a later one.
        for (var task = 0; task < AvailableJobCount(); task++)
        {
            if (!completedTasks[task] && briefPublishers[task] == publisher)
                return task;
        }
        return -1;
    }

    private void DrawPhoneJobs(Rect phone)
    {
        var availableLimit = AvailableJobCount();
        var taskIds = new List<int>();
        for (var task = 0; task < availableLimit; task++)
        {
            if (completedTasks[task]) continue;
            // Street Story is sent only after the player has answered all
            // three DJ Mike messages. This prevents the Jobs app from
            // bypassing the character-building conversation.
            if (task == 1 && !DjMikeIntroComplete()) continue;
            if (task == 2 && !DreamIntroComplete()) continue;
            if (task == 3 && !HeartbreakIntroComplete()) continue;
            if (selectedPublisher >= 0 && briefPublishers[task] != selectedPublisher) continue;
            taskIds.Add(task);
        }
        if (taskIds.Count > 0 && !taskIds.Contains(briefIndex))
        {
            briefIndex = taskIds[0];
            lyrics = SuggestedLyrics();
        }

        var contentX = phone.x + 30;
        var contentWidth = phone.width - 60;
        var scrollArea = new Rect(contentX, phone.y + 100, contentWidth, 452);
        var viewWidth = contentWidth - 18;
        var viewHeight = Mathf.Max(scrollArea.height, taskIds.Count * 158f + 8f);
        phoneScroll = BeginFunctionalVerticalScrollView(scrollArea, phoneScroll,
            new Rect(0, 0, viewWidth, viewHeight));
        for (var shown = 0; shown < taskIds.Count; shown++)
        {
            var task = taskIds[shown];
            var card = new Rect(0, shown * 158f, viewWidth - 4, 146f);
            DrawPhoneInsetPanel(card,
                task == briefIndex
                    ? new Color(.11f, .067f, .15f)
                    : new Color(.055f, .041f, .073f),
                false, false);
            GUI.color = task == briefIndex ? acid : new Color(.58f, .34f, .72f);
            GUI.DrawTexture(new Rect(card.x + 3f, card.y + 3f, 3f, card.height - 6f), whiteTexture);
            GUI.color = Color.white;
            GUI.Label(new Rect(card.x + 20, card.y + 12, card.width - 150, 28),
                !completedTasks[0] && task == 0
                    ? SettingsText("新手委托 // ", "FIRST JOB // ") +
                      BriefTitleAt(task)
                    : task == 1
                        ? Loc("phone.job.new_song") + " // " + BriefTitleAt(task)
                        : BriefTitleAt(task), subtitleStyle);
            GUI.Label(new Rect(card.x + 20, card.y + 44, card.width - 40, 36),
                BriefDescriptionAt(task), smallStyle);
            GUI.color = beatIce;
            GUI.Label(new Rect(card.x + 20, card.y + 81, card.width - 40, 22),
                LocFormat("phone.job.direction",
                    UsesEnglishContent() ? briefMoodsEnglish[task] : briefMoods[task]),
                smallStyle);
            GUI.color = Color.white;
            GUI.Label(new Rect(card.x + 20, card.y + 112, card.width - 150, 22),
                $"{PublisherName(briefPublishers[task])}　¥{200 + task * 15}", smallStyle);
            if (DrawPhoneActionButton(new Rect(card.xMax - 108, card.y + 108, 92, 30),
                    task == briefIndex
                        ? SettingsText("已选择", "SELECTED")
                        : SettingsText("选择", "SELECT"), task == briefIndex))
                SelectPhoneJob(task);
        }
        EndFunctionalVerticalScrollView(scrollArea, ref phoneScroll, viewHeight);

        if (taskIds.Count == 0)
        {
            GUI.Label(new Rect(contentX + 12, phone.y + 166, contentWidth - 24, 90),
                SettingsText(
                    selectedPublisher == 0 && completedTasks[1] &&
                    !DreamIntroComplete()
                        ? "先回复老板。Dream 会在聊完后出现。"
                        : selectedPublisher == 1 && !DjMikeIntroComplete()
                        ? "先回一下 DJ Mike 的消息。任务会在聊完后出现。"
                        : selectedPublisher >= 0
                        ? "这个联系人目前没有未完成的工作。\n做过的任务已经移到作品档案。"
                        : "当前没有未完成的任务。\n可以去作品档案重录以前的作品。",
                    selectedPublisher == 0 && completedTasks[1] &&
                    !DreamIntroComplete()
                        ? "ANSWER THE BOSS FIRST. DREAM APPEARS AFTER THE CONVERSATION."
                        : selectedPublisher == 1 && !DjMikeIntroComplete()
                        ? "ANSWER DJ MIKE FIRST. THE JOB APPEARS AFTER THE CONVERSATION."
                        : selectedPublisher >= 0
                        ? "NO UNFINISHED JOBS FROM THIS CONTACT.\nCOMPLETED WORK MOVED TO ARCHIVE."
                        : "NO UNFINISHED JOBS.\nRECORD AN OLD TRACK AGAIN FROM ARCHIVE."),
                bodyStyle);
        }
        else
        {
            if (DrawPhoneActionButton(new Rect(contentX, phone.y + 568, contentWidth, 42),
                    SettingsText($"接受《{BriefTitleAt(briefIndex)}》 >",
                        $"ACCEPT // {BriefTitleAt(briefIndex)} >"), true))
                EnterBeatWorkspace(true);
        }
    }

    private void SelectPhoneJob(int task)
    {
        if (task == 3 && !HeartbreakIntroComplete())
        {
            selectedPublisher = ListenerContactIndex;
            phoneAppPage = 4;
            phoneScroll = Vector2.zero;
            status = SettingsText("先回完 @LASTSEEN_2AM 的消息。",
                "FINISH THE CONVERSATION WITH @LASTSEEN_2AM FIRST.");
            return;
        }

        if (task == 2 && !DreamIntroComplete())
        {
            selectedPublisher = 0;
            phoneAppPage = 4;
            phoneScroll = Vector2.zero;
            status = SettingsText("先回复老板，他还没把话说完。",
                "ANSWER THE BOSS FIRST. HE HASN'T FINISHED.");
            return;
        }

        if (task == 1 && !DjMikeIntroComplete())
        {
            selectedPublisher = 1;
            phoneAppPage = 4;
            phoneScroll = Vector2.zero;
            status = SettingsText("先回复 DJ Mike，他还没把任务说完。",
                "ANSWER DJ MIKE FIRST. HE HASN'T FINISHED THE PITCH.");
            return;
        }

        if (!completedTasks[0] && task != 0)
        {
            briefIndex = 0;
            status = SettingsText(
                "第一首歌只能选择《Still Alive》。",
                "YOUR FIRST SONG MUST BE STILL ALIVE.");
            return;
        }

        briefIndex = task;
        lyrics = SuggestedLyrics();
        taskUnread = false;
        status = SettingsText(
            $"已选择委托：{BriefTitleAt(briefIndex)} · 还没有正式接单",
            $"JOB SELECTED: {BriefTitleAt(briefIndex)} · NOT ACCEPTED YET");
    }

    private void DrawPhoneArchive(Rect phone)
    {
        var taskIds = new List<int>();
        for (var task = 0; task < completedTasks.Length && task < briefs.Length; task++)
            if (completedTasks[task]) taskIds.Add(task);

        var contentX = phone.x + 30f;
        var contentWidth = phone.width - 60f;
        GUI.Label(new Rect(contentX, phone.y + 92f, contentWidth, 38f),
            SettingsText($"已完成 {taskIds.Count} 个任务",
                $"{taskIds.Count} COMPLETED JOBS"), subtitleStyle);
        GUI.Label(new Rect(contentX, phone.y + 126f, contentWidth, 28f),
            SettingsText("重录会覆盖旧评分与评论，不会新增重复记录。",
                "RERECORDING OVERWRITES THE OLD SCORE AND REVIEW."),
            phoneNavStyle);

        if (taskIds.Count == 0)
        {
            DrawPhoneInsetPanel(new Rect(contentX, phone.y + 180f,
                    contentWidth, 132f),
                new Color(.045f, .036f, .060f), false, false);
            GUI.Label(new Rect(contentX + 18f, phone.y + 202f,
                    contentWidth - 36f, 88f),
                SettingsText("档案还是空的。\n先完成一次发行，这里才会留下案底。",
                    "THE ARCHIVE IS EMPTY.\nFINISH A RELEASE TO LEAVE EVIDENCE."),
                bodyStyle);
            return;
        }

        var scrollArea = new Rect(contentX, phone.y + 160f, contentWidth, 398f);
        var viewWidth = contentWidth - 18f;
        var cardHeight = 174f;
        var viewHeight = Mathf.Max(scrollArea.height,
            taskIds.Count * cardHeight + 6f);
        phoneScroll = BeginFunctionalVerticalScrollView(scrollArea, phoneScroll,
            new Rect(0f, 0f, viewWidth, viewHeight));
        var archiveGradeStyle = new GUIStyle(subtitleStyle)
        {
            fontSize = 24,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleCenter,
            padding = new RectOffset(0, 0, 0, 0)
        };
        var archiveScoreStyle = new GUIStyle(archiveGradeStyle)
        {
            fontSize = 22
        };
        for (var shown = 0; shown < taskIds.Count; shown++)
        {
            var task = taskIds[shown];
            var card = new Rect(0f, shown * cardHeight, viewWidth - 4f, 160f);
            DrawPhoneInsetPanel(card, new Color(.052f, .040f, .070f),
                false, false);
            GUI.color = GradeColor(completedTaskGrades[task]);
            GUI.DrawTexture(new Rect(card.x + 3f, card.y + 3f,
                4f, card.height - 6f), whiteTexture);
            GUI.Label(new Rect(card.x + 18f, card.y + 10f,
                    card.width - 36f, 28f),
                BriefTitleAt(task), subtitleStyle);

            var gradePanel = new Rect(card.x + 18f, card.y + 44f,
                92f, 54f);
            var scorePanel = new Rect(card.x + 120f, card.y + 44f,
                card.width - 138f, 54f);
            DrawPhoneInsetPanel(gradePanel, new Color(.030f, .022f, .040f),
                false, false);
            DrawPhoneInsetPanel(scorePanel, new Color(.030f, .022f, .040f),
                false, false);
            GUI.Label(new Rect(gradePanel.x + 4f, gradePanel.y + 2f,
                    gradePanel.width - 8f, 16f),
                SettingsText("评级", "GRADE"), phoneNavStyle);
            GUI.color = GradeColor(completedTaskGrades[task]);
            GUI.Label(new Rect(gradePanel.x + 4f, gradePanel.y + 14f,
                    gradePanel.width - 8f, 36f),
                completedTaskGrades[task] ?? "—", archiveGradeStyle);
            GUI.color = Color.white;
            GUI.Label(new Rect(scorePanel.x + 4f, scorePanel.y + 2f,
                    scorePanel.width - 8f, 16f),
                SettingsText("综合分数", "FINAL SCORE"), phoneNavStyle);
            GUI.Label(new Rect(scorePanel.x + 4f, scorePanel.y + 14f,
                    scorePanel.width - 8f, 36f),
                completedTaskScores[task].ToString("000"), archiveScoreStyle);

            var buttonGap = 10f;
            var buttonWidth = (card.width - 46f) * .5f;
            var playRect = new Rect(card.x + 18f, card.y + 110f,
                buttonWidth, 38f);
            var rerecordRect = new Rect(playRect.xMax + buttonGap,
                card.y + 110f, buttonWidth, 38f);
            var hasPlayback = completedTaskBeatClips[task] != null ||
                              completedTaskVocalClips[task] != null;
            var playingThis = archivedTaskPlaybackTask == task;
            if (DrawPhoneActionButton(playRect,
                    playingThis
                        ? SettingsText("停止", "STOP")
                        : SettingsText("播放一遍", "PLAY ONCE"),
                    hasPlayback))
                ToggleArchivedTaskPlayback(task);
            if (DrawPhoneActionButton(rerecordRect,
                    SettingsText("重新录制", "RERECORD"), true))
            {
                EndFunctionalVerticalScrollView(scrollArea, ref phoneScroll,
                    viewHeight);
                BeginArchivedTaskRerecord(task);
                return;
            }
        }
        EndFunctionalVerticalScrollView(scrollArea, ref phoneScroll, viewHeight);
    }

    private Color GradeColor(string grade)
    {
        switch (grade)
        {
            case "S": return acid;
            case "A": return beatIce;
            case "B": return beatLavender;
            case "C": return new Color(.92f, .67f, .24f);
            default: return beatRose;
        }
    }

    private void BeginArchivedTaskRerecord(int task)
    {
        if (task < 0 || task >= completedTasks.Length || !completedTasks[task])
            return;
        StopArchivedTaskPlayback();
        briefIndex = task;
        CancelLiveTranscription(true);
        CancelFinalTranscription();
        vocalClip = null;
        vocalIsFallback = false;
        quietModeTake = false;
        vocalContentMode = 0;
        isTranscribing = false;
        transcribedLyrics = "";
        transcriptionStatus = SettingsText("尚未分析实际唱词",
            "VOCAL TRANSCRIPT NOT ANALYZED YET");
        autoToneClip = null;
        lyrics = SuggestedLyrics();
        lyricEditorFirstLine = 0;
        ResetFlowScore();
        EnterBeatWorkspace(true);
        status = SettingsText(
            $"正在重录《{BriefTitleAt(task)}》· 新发行会覆盖档案旧成绩",
            $"RERECORDING {BriefTitleAt(task)} · THE NEW RELEASE WILL OVERWRITE THE ARCHIVE");
    }

    private void ToggleArchivedTaskPlayback(int task)
    {
        if (archivedTaskPlaybackTask == task)
        {
            StopArchivedTaskPlayback();
            return;
        }
        StopArchivedTaskPlayback();
        if (task < 0 || task >= completedTaskBeatClips.Length) return;
        var archivedBeat = completedTaskBeatClips[task];
        var archivedVocal = completedTaskVocalClips[task];
        if (archivedBeat == null && archivedVocal == null) return;

        archivePlaybackPreviousBeatClip = beatSource.clip;
        archivePlaybackPreviousVocalClip = vocalSource.clip;
        archivePlaybackPreviousBeatLoop = beatSource.loop;
        beatSource.Stop();
        vocalSource.Stop();
        if (lobbyBgmSource != null)
        {
            lobbyBgmSource.Stop();
            lobbyBgmSource.volume = 0f;
        }
        beatSource.clip = archivedBeat;
        beatSource.loop = false;
        beatSource.volume = .55f;
        vocalSource.clip = archivedVocal;
        vocalSource.volume = 1f;
        var offset = completedTaskVocalOffsets[task];
        var dspStart = AudioSettings.dspTime + .08d;
        if (archivedBeat != null)
        {
            beatSource.time = 0f;
            beatSource.PlayScheduled(dspStart);
        }
        if (archivedVocal != null)
        {
            vocalSource.time = offset < 0f ? -offset : 0f;
            vocalSource.PlayScheduled(dspStart + Mathf.Max(0f, offset));
        }
        archivedTaskPlaybackTask = task;
        archivedTaskPlaybackEndsAt = Time.unscaledTime + Mathf.Max(
            archivedBeat != null ? archivedBeat.length : 0f,
            archivedVocal != null
                ? archivedVocal.length + Mathf.Max(0f, offset) : 0f);
        status = SettingsText($"正在播放《{BriefTitleAt(task)}》",
            $"PLAYING {BriefTitleAt(task)}");
    }

    private void UpdateArchivedTaskPlayback()
    {
        if (archivedTaskPlaybackTask < 0 ||
            Time.unscaledTime < archivedTaskPlaybackEndsAt) return;
        StopArchivedTaskPlayback();
    }

    private void StopArchivedTaskPlayback()
    {
        if (archivedTaskPlaybackTask < 0) return;
        beatSource.Stop();
        vocalSource.Stop();
        beatSource.clip = archivePlaybackPreviousBeatClip;
        beatSource.loop = archivePlaybackPreviousBeatLoop;
        vocalSource.clip = archivePlaybackPreviousVocalClip;
        if (beatSource.clip != null) beatSource.time = 0f;
        if (vocalSource.clip != null) vocalSource.time = 0f;
        archivedTaskPlaybackTask = -1;
        archivedTaskPlaybackEndsAt = 0f;
        status = SettingsText("作品播放结束", "ARCHIVE PLAYBACK ENDED");
    }

    private int AvailableJobCount()
    {
        if (!completedTasks[0]) return 1;
        if (!completedTasks[1]) return 2;
        if (!completedTasks[2]) return 3;
        if (!completedTasks[3]) return 4;
        return Mathf.Clamp(Mathf.Max(5, 2 + fans / 6), 5, briefs.Length);
    }

    private void DrawSoundrein(Rect phone)
    {
        var contentX = phone.x + 30f;
        var contentWidth = phone.width - 60f;
        var playerCard = new Rect(contentX, phone.y + 94f, contentWidth, 72f);
        var playerHovered = playerCard.Contains(Event.current.mousePosition);
        var playerDrawn = DrawPhoneInsetPanel(playerCard,
            new Color(.050f, .037f, .068f), playerHovered, false);
        DrawPlayerVoiceAvatar(new Rect(playerDrawn.x + 10f, playerDrawn.y + 9f,
            54f, 54f));
        GUI.color = acid;
        GUI.Label(new Rect(playerDrawn.x + 76f, playerDrawn.y + 8f,
            150f, 24f), "@" + DisplayPlayerId(), phoneContactNameStyle);
        GUI.color = Color.white;
        GUI.Label(new Rect(playerDrawn.x + 76f, playerDrawn.y + 31f,
            104f, 17f), "UNDERGO", phoneNavStyle);
        GUI.color = undergroundChartRank > 0 ? beatIce : acid;
        GUI.Label(new Rect(playerDrawn.xMax - 112f, playerDrawn.y + 8f,
                98f, 18f),
            undergroundChartRank > 0 ? $"#{undergroundChartRank:00}" : "UNRANKED",
            phoneNavStyle);
        GUI.color = new Color(.70f, .66f, .76f);
        GUI.Label(new Rect(playerDrawn.x + 76f, playerDrawn.y + 49f,
                playerDrawn.width - 92f, 15f),
            SettingsText($"{fans} 粉丝 · {CompletedReleaseCount()} 首歌  >",
                $"{fans} FANS · {CompletedReleaseCount()} TRACKS  >"), phoneNavStyle);
        GUI.color = Color.white;
        if (playerHovered) UseHandCursor(playerCard);
        if (GUI.Button(playerCard, GUIContent.none, GUIStyle.none))
        {
            phoneAppPage = 7;
            phoneScroll = Vector2.zero;
            return;
        }

        GUI.color = acid;
        GUI.Label(new Rect(contentX, phone.y + 177f, contentWidth, 24f),
            SettingsText("热门 RAPPER // 实时讨论", "TRENDING RAPPERS // LIVE"),
            subtitleStyle);
        GUI.color = Color.white;
        var handles = new[] { "@NEONSAINT", "@808ARCHIVE", "@MOONWIRE" };
        var ranks = new[] { "#04", "#17", "NEW" };
        var posts = new[]
        {
            SettingsText("到底是 Beat 抬了他，还是他抬了 Beat？",
                "Did the beat carry them, or did they carry the beat?"),
            SettingsText("第二段 Verse 刚刚把地下室房租唱涨了。",
                "That second verse just raised the rent."),
            SettingsText("厂牌工业品，还是地下室奇迹？",
                "Industry plant or basement miracle?")
        };
        var accents = new[] { beatIce, beatRose, acid };
        var baseReplies = new[] { 23, 18, 9 };
        var baseHeat = new[] { 127, 98, 45 };
        for (var i = 0; i < handles.Length; i++)
        {
            var card = new Rect(contentX, phone.y + 205f + i * 94f,
                contentWidth, 86f);
            var threadHovered = card.Contains(Event.current.mousePosition);
            var drawn = DrawPhoneInsetPanel(card,
                new Color(.040f, .031f, .053f), threadHovered, false);
            GUI.color = accents[i];
            GUI.DrawTexture(new Rect(drawn.x + 3f, drawn.y + 3f, 3f,
                drawn.height - 6f), whiteTexture);
            DrawReleaseCommentAvatar(
                new Rect(drawn.x + 12f, drawn.y + 13f, 56f, 56f),
                handles[i], accents[i]);
            GUI.color = accents[i];
            GUI.Label(new Rect(drawn.x + 78f, drawn.y + 7f, 42f, 18f),
                ranks[i], phoneNavStyle);
            GUI.Label(new Rect(drawn.x + 119f, drawn.y + 6f,
                drawn.width - 130f, 20f), handles[i], phoneContactNameStyle);
            GUI.color = Color.white;
            var threadPostStyle = new GUIStyle(smallStyle)
            {
                fontSize = 12,
                wordWrap = true,
                clipping = TextClipping.Clip,
                alignment = TextAnchor.UpperLeft,
                padding = new RectOffset(0, 0, 0, 0)
            };
            GUI.Label(new Rect(drawn.x + 79f, drawn.y + 29f,
                drawn.width - 92f, 31f), posts[i], threadPostStyle);
            GUI.color = new Color(.62f, .59f, .70f);
            var discussionGrowth = Mathf.Max(0, ForumDiscussionVolume() - 4);
            GUI.Label(new Rect(drawn.x + 79f, drawn.y + 62f,
                    drawn.width - 92f, 15f),
                SettingsText($"{baseReplies[i] + discussionGrowth} 回复 · 热度 {baseHeat[i] + discussionGrowth * 3}",
                    $"{baseReplies[i] + discussionGrowth} REPLIES · {baseHeat[i] + discussionGrowth * 3} HEAT"),
                phoneNavStyle);
            GUI.color = Color.white;
            if (threadHovered) UseHandCursor(card);
            if (GUI.Button(card, GUIContent.none, GUIStyle.none))
                status = SettingsText($"正在围观 {handles[i]} · 讨论还在增长",
                    $"WATCHING {handles[i]} · THREAD STILL GROWING");
        }

        var chartButton = new Rect(contentX, phone.y + 493f, contentWidth, 46f);
        var hovered = chartButton.Contains(Event.current.mousePosition);
        var chartButtonDrawn = DrawPhoneInsetPanel(chartButton,
            undergroundChartRank > 0
                ? new Color(.085f, .070f, .025f)
                : new Color(.060f, .043f, .080f), hovered, false);
        GUI.color = undergroundChartRank > 0 ? acid : beatLavender;
        GUI.DrawTexture(new Rect(chartButtonDrawn.x + 4f, chartButtonDrawn.y + 4f,
            3f, chartButtonDrawn.height - 8f), whiteTexture);
        GUI.color = Color.white;
        GUI.Label(new Rect(chartButtonDrawn.x + 14f, chartButtonDrawn.y + 8f,
                chartButtonDrawn.width - 28f, 24f),
            SettingsText("查看地下 TOP 50  >", "VIEW UNDERGROUND TOP 50  >"),
            phoneContactNameStyle);
        if (hovered) UseHandCursor(chartButton);
        if (GUI.Button(chartButton, GUIContent.none, GUIStyle.none))
        {
            phoneAppPage = 6;
            phoneScroll = Vector2.zero;
            status = SettingsText("地下榜单已打开 · 没上榜也是一种排名",
                "UNDERGROUND CHART OPEN · UNRANKED IS STILL A POSITION");
        }
        GUI.color = beatLavender;
        GUI.Label(new Rect(contentX, phone.y + 544f, contentWidth, 18f),
            undergroundChartRank > 0
                ? SettingsText($"你：#{undergroundChartRank:00} / TOP 50",
                    $"YOU: #{undergroundChartRank:00} / TOP 50")
                : SettingsText("你：... / 未上榜", "YOU: ... / UNRANKED"),
            phoneNavStyle);
        GUI.color = Color.white;
    }

    private void DrawPlayerVoiceAvatar(Rect rect)
    {
        // SOUNDREIN is the player's public profile, so it should use the same
        // fixed, faceless hooded identity as the Diss arena rather than the
        // old waveform placeholder.
        DrawDissAvatar(rect, true);
    }

    private int CompletedReleaseCount()
    {
        var count = 0;
        for (var task = 0; task < completedTasks.Length && task < briefs.Length; task++)
            if (completedTasks[task]) count++;
        return count;
    }

    private int ForumDiscussionVolume()
    {
        var rankBonus = undergroundChartRank > 0
            ? Mathf.Clamp(6 - undergroundChartRank / 10, 1, 5)
            : 0;
        var fanBonus = fans >= 500 ? 6 : fans >= 100 ? 4 :
            fans >= 25 ? 2 : fans >= 8 ? 1 : 0;
        var controversyBonus = Mathf.Clamp(releaseControversyScore / 22, 0, 5);
        return Mathf.Clamp(4 + fanBonus + rankBonus + controversyBonus,
            4, 20);
    }

    private void DrawSoundreinPlayerProfile(Rect phone)
    {
        var contentX = phone.x + 30f;
        var contentWidth = phone.width - 60f;
        var profile = new Rect(contentX, phone.y + 94f, contentWidth, 98f);
        DrawPhoneInsetPanel(profile, new Color(.048f, .036f, .066f),
            false, false);
        DrawPlayerVoiceAvatar(new Rect(profile.x + 11f, profile.y + 11f, 76f, 76f));
        GUI.color = acid;
        GUI.Label(new Rect(profile.x + 99f, profile.y + 8f,
            138f, 24f), "@" + DisplayPlayerId(), subtitleStyle);
        GUI.color = undergroundChartRank > 0 ? beatIce : acid;
        GUI.Label(new Rect(profile.xMax - 96f, profile.y + 10f,
                82f, 18f),
            undergroundChartRank > 0 ? $"#{undergroundChartRank:00}" : "UNRANKED",
            phoneNavStyle);
        GUI.color = Color.white;
        GUI.Label(new Rect(profile.x + 99f, profile.y + 34f,
            140f, 18f), "UNDERGO", phoneContactNameStyle);
        GUI.color = new Color(.68f, .64f, .74f);
        GUI.Label(new Rect(profile.x + 99f, profile.y + 55f,
                profile.width - 112f, 16f),
            SettingsText($"{fans} 粉丝 · {CompletedReleaseCount()} 首歌",
                $"{fans} FANS · {CompletedReleaseCount()} TRACKS"), phoneNavStyle);
        GUI.Label(new Rect(profile.x + 99f, profile.y + 75f,
                profile.width - 112f, 16f),
            SettingsText("简介：新声音，旧麦克风。",
                "BIO: NEW VOICE. OLD MIC."), phoneNavStyle);
        GUI.color = Color.white;

        var releasedTasks = new List<int>();
        for (var task = completedTasks.Length - 1; task >= 0; task--)
            if (task < briefs.Length && completedTasks[task])
                releasedTasks.Add(task);

        var commentCount = Mathf.Max(4, Mathf.Min(6, liveComments.Count));
        var tracksHeight = releasedTasks.Count == 0
            ? 118f
            : releasedTasks.Count * 64f + 34f;
        var wallStart = tracksHeight + 38f;
        var summaryY = wallStart + 32f + commentCount * 64f;
        var viewHeight = summaryY + 62f;
        var scrollArea = new Rect(contentX, phone.y + 202f, contentWidth, 378f);
        var viewWidth = contentWidth - 18f;
        var contentHeight = Mathf.Max(scrollArea.height, viewHeight);
        phoneScroll = BeginFunctionalVerticalScrollView(scrollArea, phoneScroll,
            new Rect(0f, 0f, viewWidth, contentHeight));

        GUI.color = acid;
        GUI.Label(new Rect(0f, 0f, viewWidth, 28f),
            SettingsText("已发行歌曲", "RELEASED TRACKS"), subtitleStyle);
        GUI.color = Color.white;
        if (releasedTasks.Count == 0)
        {
            var empty = new Rect(0f, 31f, viewWidth - 4f, 84f);
            DrawPhoneInsetPanel(empty, new Color(.034f, .029f, .046f),
                false, false);
            DrawPlayerVoiceAvatar(new Rect(empty.center.x - 22f,
                empty.y + 9f, 44f, 38f));
            GUI.color = acid;
            GUI.Label(new Rect(empty.x + 10f, empty.y + 48f,
                empty.width - 20f, 17f),
                SettingsText("还没有发行歌曲", "NO RELEASES YET"), phoneNavStyle);
            GUI.color = new Color(.62f, .59f, .69f);
            GUI.Label(new Rect(empty.x + 10f, empty.y + 64f,
                    empty.width - 20f, 15f),
                SettingsText("先发一首，给他们一点可以吵的。",
                    "DROP A TRACK. GIVE THEM SOMETHING TO ARGUE ABOUT."),
                phoneNavStyle);
        }
        else
        {
            for (var shown = 0; shown < releasedTasks.Count; shown++)
            {
                var task = releasedTasks[shown];
                var track = new Rect(0f, 31f + shown * 64f,
                    viewWidth - 4f, 56f);
                DrawPhoneInsetPanel(track, new Color(.040f, .032f, .054f),
                    false, false);
                GUI.color = GradeColor(completedTaskGrades[task]);
                GUI.DrawTexture(new Rect(track.x + 3f, track.y + 3f,
                    3f, track.height - 6f), whiteTexture);
                GUI.Label(new Rect(track.x + 12f, track.y + 7f,
                    track.width - 62f, 20f), BriefTitleAt(task),
                    phoneContactNameStyle);
                GUI.Label(new Rect(track.xMax - 43f, track.y + 7f,
                    30f, 20f), completedTaskGrades[task] ?? "—", phoneNavStyle);
                GUI.color = new Color(.67f, .64f, .72f);
                GUI.Label(new Rect(track.x + 12f, track.y + 31f,
                        track.width - 24f, 17f),
                    SettingsText(
                        $"综合 {completedTaskScores[task]:000} · 演唱 {completedTaskVocalScores[task]:000} · BEAT {completedTaskBeatScores[task]:000}",
                        $"FINAL {completedTaskScores[task]:000} · VOCAL {completedTaskVocalScores[task]:000} · BEAT {completedTaskBeatScores[task]:000}"),
                    phoneNavStyle);
                GUI.color = Color.white;
            }
        }

        GUI.color = acid;
        GUI.Label(new Rect(0f, wallStart, viewWidth, 28f),
            SettingsText("留言墙 // 粉丝 + 黑粉", "WALL // FAN MAIL + HATE MAIL"),
            subtitleStyle);
        GUI.color = Color.white;
        for (var i = 0; i < commentCount; i++)
        {
            var persona = i < liveCommentPersonas.Count
                ? liveCommentPersonas[i]
                : DefaultSoundreinPersona(i);
            var author = i < liveCommentAuthors.Count
                ? liveCommentAuthors[i]
                : DefaultSoundreinAuthor(i);
            var comment = i < liveComments.Count
                ? liveComments[i]
                : DefaultSoundreinComment(i);
            var accentColor = CommentPersonaAccent(persona);
            var row = new Rect(0f, wallStart + 31f + i * 64f,
                viewWidth - 4f, 57f);
            DrawPhoneInsetPanel(row, new Color(.038f, .030f, .050f),
                false, false);
            DrawReleaseCommentAvatar(
                new Rect(row.x + 9f, row.y + 9f, 39f, 39f),
                author, accentColor);
            GUI.color = accentColor;
            GUI.Label(new Rect(row.x + 57f, row.y + 5f, 66f, 17f),
                SoundreinPersonaLabel(persona), phoneNavStyle);
            GUI.Label(new Rect(row.x + 121f, row.y + 5f,
                row.width - 130f, 17f), author, phoneNavStyle);
            GUI.color = Color.white;
            var wallTextStyle = new GUIStyle(smallStyle)
            {
                fontSize = 12,
                wordWrap = true,
                clipping = TextClipping.Clip,
                padding = new RectOffset(0, 0, 0, 0)
            };
            GUI.Label(new Rect(row.x + 57f, row.y + 25f,
                row.width - 68f, 26f), comment, wallTextStyle);
        }

        var support = SoundreinSupportPercent();
        var summary = new Rect(0f, summaryY, viewWidth - 4f, 49f);
        DrawPhoneInsetPanel(summary, new Color(.043f, .033f, .058f),
            false, false);
        GUI.color = beatIce;
        GUI.Label(new Rect(summary.x + 9f, summary.y + 7f,
            92f, 17f), $"SUPPORT {support}%", phoneNavStyle);
        GUI.color = beatRose;
        GUI.Label(new Rect(summary.x + 108f, summary.y + 7f,
            76f, 17f), $"HATE {100 - support}%", phoneNavStyle);
        GUI.color = acid;
        GUI.Label(new Rect(summary.x + 190f, summary.y + 7f,
                summary.width - 198f, 17f),
            SettingsText($"讨论 {ForumDiscussionVolume()}",
                $"DISCUSSIONS {ForumDiscussionVolume()}"), phoneNavStyle);
        DrawStudioCompactGoalBar(new Rect(summary.x + 10f,
            summary.y + 31f, summary.width - 20f, 4f), support / 100f, beatIce);
        EndFunctionalVerticalScrollView(scrollArea, ref phoneScroll, contentHeight);
        GUI.color = Color.white;
    }

    private static CommentPersona DefaultSoundreinPersona(int index)
    {
        switch (index % 4)
        {
            case 0: return CommentPersona.Fan;
            case 1: return CommentPersona.Hater;
            case 2: return CommentPersona.RapHead;
            default: return CommentPersona.Casual;
        }
    }

    private static string DefaultSoundreinAuthor(int index)
    {
        var ids = new[]
        {
            "@basementangel", "@mutedagain", "@pocketwatcher", "@barcounter_16"
        };
        return ids[index % ids.Length];
    }

    private string DefaultSoundreinComment(int index)
    {
        var comments = new[]
        {
            SettingsText("我在第一首歌之前就在了。",
                "I WAS HERE BEFORE THE FIRST SONG."),
            SettingsText("三个粉丝，其中一个大概是老板。",
                "THREE FANS. ONE IS PROBABLY THE BOSS."),
            SettingsText("还没发歌，这套神秘宣发居然有效。",
                "NO TRACKS YET. THE MYSTERIOUS ROLLOUT IS WORKING."),
            SettingsText("没上榜，但已经有点被高估了。",
                "UNRANKED BUT SOMEHOW ALREADY OVERRATED.")
        };
        return comments[index % comments.Length];
    }

    private string SoundreinPersonaLabel(CommentPersona persona)
    {
        switch (persona)
        {
            case CommentPersona.Fan: return SettingsText("粉丝", "FAN");
            case CommentPersona.Hater: return SettingsText("黑粉", "HATER");
            case CommentPersona.Casual: return SettingsText("路人", "CASUAL");
            default: return SettingsText("专业", "PRO");
        }
    }

    private int SoundreinSupportPercent()
    {
        if (CompletedReleaseCount() == 0) return 50;
        var fanLift = Mathf.Clamp(Mathf.RoundToInt(Mathf.Log10(
            Mathf.Max(1f, fans)) * 5f), 0, 12);
        return Mathf.Clamp(Mathf.RoundToInt(20f + rating * .63f) + fanLift,
            8, 92);
    }

    private void DrawPhoneTop50(Rect phone)
    {
        var contentX = phone.x + 30f;
        var contentWidth = phone.width - 60f;
        var rankText = undergroundChartRank > 0
            ? $"#{undergroundChartRank:00}"
            : "UNRANKED";
        var playerCard = new Rect(contentX, phone.y + 94f, contentWidth, 72f);
        var playerHovered = playerCard.Contains(Event.current.mousePosition);
        var playerDrawn = DrawPhoneInsetPanel(playerCard,
            undergroundChartRank > 0
                ? new Color(.068f, .060f, .022f)
                : new Color(.052f, .040f, .070f), playerHovered, false);
        DrawPlayerVoiceAvatar(new Rect(playerDrawn.x + 9f,
            playerDrawn.y + 9f, 54f, 54f));
        GUI.color = Color.white;
        GUI.Label(new Rect(playerDrawn.x + 75f, playerDrawn.y + 8f,
            150f, 22f), "@" + DisplayPlayerId(), phoneContactNameStyle);
        GUI.color = undergroundChartRank > 0 ? acid : beatLavender;
        GUI.Label(new Rect(playerDrawn.xMax - 98f, playerDrawn.y + 8f,
            84f, 20f), rankText, phoneNavStyle);
        GUI.color = Color.white;
        GUI.Label(new Rect(playerDrawn.x + 75f, playerDrawn.y + 32f,
                playerDrawn.width - 89f, 25f),
            undergroundChartRank > 0
                ? SettingsText($"UNDERGO · 榜单热度 {undergroundChartScore:000}",
                    $"UNDERGO · CHART HEAT {undergroundChartScore:000}")
                : SettingsText("发行更高评分的歌曲，进入地下 TOP 50",
                    "RELEASE STRONGER TRACKS TO ENTER THE TOP 50"), smallStyle);
        if (playerHovered) UseHandCursor(playerCard);
        if (GUI.Button(playerCard, GUIContent.none, GUIStyle.none))
        {
            phoneAppPage = 7;
            phoneScroll = Vector2.zero;
            return;
        }

        GUI.Label(new Rect(contentX, phone.y + 177f, contentWidth, 22f),
            SettingsText("实时榜单 // 每次发行后更新",
                "LIVE CHART // UPDATES AFTER EVERY RELEASE"), phoneNavStyle);
        var scrollArea = new Rect(contentX, phone.y + 203f, contentWidth, 370f);
        var viewWidth = contentWidth - 18f;
        const float rowStep = 43f;
        var viewHeight = 50f * rowStep + 8f;
        phoneScroll = BeginFunctionalVerticalScrollView(scrollArea, phoneScroll,
            new Rect(0f, 0f, viewWidth, viewHeight));
        for (var rank = 1; rank <= 50; rank++)
        {
            var isPlayer = undergroundChartRank == rank;
            var row = new Rect(0f, (rank - 1) * rowStep,
                viewWidth - 4f, rowStep - 4f);
            var drawn = DrawPhoneInsetPanel(row,
                isPlayer ? new Color(.090f, .078f, .020f) :
                    new Color(.040f, .032f, .052f), false, false);
            if (isPlayer)
            {
                GUI.color = acid;
                GUI.DrawTexture(new Rect(drawn.x + 3f, drawn.y + 3f, 3f,
                    drawn.height - 6f), whiteTexture);
            }
            GUI.color = isPlayer ? acid : new Color(.55f, .49f, .66f);
            GUI.Label(new Rect(drawn.x + 10f, drawn.y + 8f, 42f, 22f),
                $"#{rank:00}", phoneNavStyle);
            GUI.color = Color.white;
            GUI.Label(new Rect(drawn.x + 54f, drawn.y + 6f,
                    drawn.width - 126f, 24f),
                isPlayer ? $"{DisplayPlayerId()} // UNDERGO" : ChartRapperName(rank),
                phoneContactNameStyle);
            var heat = isPlayer ? undergroundChartScore : Mathf.Clamp(101 - rank +
                ((rank * 17) % 9) - 4, 38, 100);
            GUI.color = isPlayer ? acid : beatIce;
            GUI.Label(new Rect(drawn.xMax - 66f, drawn.y + 8f, 52f, 20f),
                heat.ToString("000"), phoneNavStyle);
            if (isPlayer)
            {
                if (row.Contains(Event.current.mousePosition)) UseHandCursor(row);
                if (GUI.Button(row, GUIContent.none, GUIStyle.none))
                {
                    EndFunctionalVerticalScrollView(scrollArea, ref phoneScroll,
                        viewHeight);
                    phoneAppPage = 7;
                    phoneScroll = Vector2.zero;
                    return;
                }
            }
        }
        EndFunctionalVerticalScrollView(scrollArea, ref phoneScroll, viewHeight);
        GUI.color = Color.white;
    }

    private static string ChartRapperName(int rank)
    {
        var prefixes = new[]
        {
            "LIL", "BABY", "YUNG", "BIG", "SAINT", "DJ", "KID", "MC", "NO", "REAL"
        };
        var names = new[]
        {
            "STATIC", "MOTEL", "ASH", "NEON", "RECEIPT",
            "COBALT", "PIGEON", "MERCY", "DIALTONE", "VHS",
            "PARKING", "RUST", "JUICE", "BASEMENT", "TAXI"
        };
        return $"{prefixes[(rank * 7) % prefixes.Length]} " +
               names[(rank * 11 + rank / 3) % names.Length];
    }

    private void DrawPhoneDock(Rect phone)
    {
        var x = phone.x + 24;
        var y = phone.yMax - 86f;
        var width = phone.width - 48;
        GUI.color = new Color(.025f, .018f, .033f);
        GUI.DrawTexture(new Rect(x - 4f, y - 4f, width + 8f, 48f), whiteTexture);
        GUI.color = new Color(.18f, .10f, .23f);
        GUI.DrawTexture(new Rect(x - 3f, y - 3f, width + 6f, 1f), whiteTexture);
        GUI.color = Color.white;
        var tabWidth = width / 3f;
        DrawPhoneDockTab(new Rect(x, y, tabWidth - 2f, 40), "HOME", 0);
        DrawPhoneDockTab(new Rect(x + tabWidth, y, tabWidth - 2f, 40), "CONTACTS", 1);
        DrawPhoneDockTab(new Rect(x + tabWidth * 2f, y, tabWidth, 40), "SOUNDREIN", 3);
    }

    private void DrawPhoneDockTab(Rect rect, string label, int page)
    {
        var selected = phoneAppPage == page ||
                       (page == 1 && (phoneAppPage == 2 || phoneAppPage == 4)) ||
                       (page == 3 && (phoneAppPage == 6 || phoneAppPage == 7));
        var hovered = rect.Contains(Event.current.mousePosition);
        var pressed = hovered && Event.current.type == EventType.MouseDown && Event.current.button == 0;
        var drawn = DrawPhoneInsetPanel(rect,
            selected ? new Color(.105f, .062f, .14f) : new Color(.047f, .036f, .060f),
            hovered, pressed);
        GUI.color = selected ? acid : new Color(.35f, .21f, .43f);
        GUI.DrawTexture(new Rect(drawn.center.x - 3f, drawn.y + 7f, 6f, 6f), whiteTexture);
        if (selected)
            GUI.DrawTexture(new Rect(drawn.x + 3f, drawn.y + 3f, drawn.width - 6f, 2f), whiteTexture);
        GUI.color = selected ? Color.white : new Color(.62f, .59f, .68f);
        var dockLabelStyle = new GUIStyle(phoneNavStyle)
        {
            alignment = TextAnchor.MiddleCenter,
            clipping = TextClipping.Clip,
            wordWrap = false,
            padding = new RectOffset(2, 2, 0, 0),
            margin = new RectOffset(0, 0, 0, 0)
        };
        GUI.Label(new Rect(drawn.x + 4f, drawn.y + 14f,
            drawn.width - 8f, 23f), label, dockLabelStyle);
        GUI.color = Color.white;
        if (hovered) UseHandCursor(rect);
        if (GUI.Button(rect, GUIContent.none, GUIStyle.none))
        {
            phoneAppPage = page;
            if (page == 1)
            {
                contactsUnread = false;
                selectedPublisher = -1;
            }
            phoneScroll = Vector2.zero;
        }
    }

    private void DrawProducerContactChat(Rect phone)
    {
        UpdateProducerFeatDialogueReveal();
        var contentX = phone.x + 30f;
        var contentWidth = phone.width - 60f;
        var identityPanel = new Rect(contentX, phone.y + 101f,
            contentWidth, 76f);
        DrawPhoneInsetPanel(identityPanel, new Color(.027f, .022f, .038f),
            false, false);

        var back = new Rect(identityPanel.x + 8f,
            identityPanel.y + 11f, 48f, 52f);
        if (DrawPhoneActionButton(back, "<"))
        {
            selectedPublisher = -1;
            phoneAppPage = 1;
            phoneScroll = Vector2.zero;
            return;
        }

        var avatar = new Rect(identityPanel.x + 65f,
            identityPanel.y + 8f, 60f, 60f);
        DrawContactAvatar(avatar, ProducerContactIndex, true);
        var nameStyle = new GUIStyle(phoneContactNameStyle)
        {
            alignment = TextAnchor.MiddleLeft,
            fontSize = 16,
            fontStyle = FontStyle.Bold,
            clipping = TextClipping.Clip,
            padding = new RectOffset(0, 0, 0, 0)
        };
        var roleStyle = new GUIStyle(phoneNavStyle)
        {
            alignment = TextAnchor.MiddleLeft,
            fontSize = 11,
            clipping = TextClipping.Clip,
            padding = new RectOffset(0, 0, 0, 0)
        };
        GUI.color = Color.white;
        GUI.Label(new Rect(avatar.xMax + 12f, identityPanel.y + 13f,
            identityPanel.xMax - avatar.xMax - 24f, 27f),
            "@808ARCHIVE", nameStyle);
        GUI.color = beatLavender;
        GUI.Label(new Rect(avatar.xMax + 12f, identityPanel.y + 42f,
                identityPanel.xMax - avatar.xMax - 24f, 19f),
            SettingsText("本地制作人 · 03:17 在线",
                "LOCAL PRODUCER · ONLINE 03:17"), roleStyle);
        GUI.color = Color.white;

        DrawProducerFeatConversation(phone, contentX, contentWidth);
    }

    private void DrawProducerFeatConversation(Rect phone, float contentX,
        float contentWidth)
    {
        var lines = BuildProducerFeatConversation();
        const float chatHeight = 292f;
        var scrollArea = new Rect(contentX, phone.y + 187f,
            contentWidth, chatHeight);
        DrawPhoneInsetPanel(scrollArea, new Color(.012f, .012f, .022f),
            false, false);
        var viewport = new Rect(scrollArea.x + 5f, scrollArea.y + 5f,
            scrollArea.width - 10f, scrollArea.height - 10f);
        var viewWidth = contentWidth - 18f;
        var bubbleWidth = viewWidth - 64f;
        var style = new GUIStyle(smallStyle)
        {
            alignment = TextAnchor.UpperLeft,
            fontSize = 13,
            clipping = TextClipping.Clip,
            wordWrap = true,
            padding = new RectOffset(0, 0, 0, 0)
        };
        var heights = new float[lines.Count];
        var viewHeight = 4f;
        for (var index = 0; index < lines.Count; index++)
        {
            var textHeight = style.CalcHeight(
                new GUIContent(lines[index].text), bubbleWidth - 24f);
            heights[index] = Mathf.Max(48f, textHeight + 21f);
            viewHeight += heights[index] + 10f;
        }
        viewHeight = Mathf.Max(viewport.height, viewHeight + 4f);
        phoneScroll = BeginFunctionalVerticalScrollView(viewport, phoneScroll,
            new Rect(0f, 0f, viewWidth, viewHeight));
        var messageY = 4f;
        for (var index = 0; index < lines.Count; index++)
        {
            var line = lines[index];
            var bubbleX = line.mine ? viewWidth - bubbleWidth - 5f : 42f;
            var bubble = new Rect(bubbleX, messageY, bubbleWidth,
                heights[index]);
            if (!line.mine)
                DrawContactAvatar(new Rect(3f, messageY + 5f, 34f, 34f),
                    ProducerContactIndex, true);
            GUI.color = line.mine ? new Color(.16f, .065f, .21f) :
                new Color(.055f, .043f, .073f);
            GUI.DrawTexture(bubble, whiteTexture);
            GUI.color = line.mine ? beatRose : beatLavender;
            GUI.DrawTexture(new Rect(bubble.x, bubble.y, bubble.width, 1f),
                whiteTexture);
            GUI.DrawTexture(new Rect(line.mine ? bubble.xMax - 3f : bubble.x,
                bubble.y, 3f, bubble.height), whiteTexture);
            GUI.color = Color.white;
            GUI.Label(new Rect(bubble.x + 12f, bubble.y + 7f,
                    bubble.width - 24f, bubble.height - 16f),
                line.text, style);
            messageY += bubble.height + 10f;
        }
        EndFunctionalVerticalScrollView(viewport, ref phoneScroll, viewHeight);

        var sequencePending = ProducerFeatDialogueSequencePending();
        if (sequencePending)
        {
            DrawPhoneTypingIndicator(new Rect(contentX, phone.y + 489f,
                contentWidth, 42f), "@808ARCHIVE");
            return;
        }

        if (producerFeatOpeningRevealCount >= 2 &&
            producerFeatDialogueStep < 2)
        {
            var options = ProducerFeatReplyOptions(producerFeatDialogueStep);
            var optionY = phone.y + 489f;
            for (var option = 0; option < options.Length; option++)
            {
                var rect = new Rect(contentX, optionY + option * 42f,
                    contentWidth, 38f);
                var labelled = new DjMikeReplyOption
                {
                    tone = options[option].tone,
                    text = options[option].text
                };
                if (!DrawDjMikeReplyButton(rect, labelled, option))
                    continue;
                SelectProducerFeatReply(option, options[option].tone);
                return;
            }
            return;
        }

        if (producerFeatDialogueStep < 2)
            return;
        if (careerEventPending && !careerEventResolved)
            DrawProducerFeatMissionCard(new Rect(contentX, phone.y + 489f,
                contentWidth, 126f));
        else
        {
            GUI.color = producerContactAccepted ? acid : beatLavender;
            GUI.Label(new Rect(contentX, phone.y + 535f, contentWidth, 30f),
                producerCollabActive
                    ? SettingsText("FEAT 进行中 // 客座 VERSE",
                        "FEAT ACTIVE // FEATURE VERSE")
                    : SettingsText("FEAT 消息已处理", "FEAT MESSAGE COMPLETE"),
                phoneNavStyle);
            GUI.color = Color.white;
            if (producerCollabActive &&
                DrawPhoneActionButton(new Rect(contentX, phone.y + 573f,
                        contentWidth, 38f),
                    SettingsText("继续写 VERSE >", "CONTINUE VERSE >"), true))
                ResumeProducerFeatVerse();
        }
    }

    private List<DjMikeChatLine> BuildProducerFeatConversation()
    {
        var result = new List<DjMikeChatLine>();
        var opening = new List<DjMikeChatLine>();
        AddDjMikeLine(opening, false, "我听了你最近那首。",
            "HEARD YOUR LATEST TRACK.");
        AddDjMikeLine(opening, false, "词还行，嘴也终于跟上 Beat 了。",
            "BARS ARE SOLID. YOU FINALLY CAUGHT UP WITH THE BEAT.");
        AddRevealedDjMikeLines(result, opening,
            producerFeatOpeningRevealCount);
        if (producerFeatDialogueStep <= 0) return result;

        AddProducerFeatChoice(result, 0);
        var first = ProducerFeatResponseLines(0,
            producerFeatDialogueChoices[0]);
        AddRevealedDjMikeLines(result, first,
            producerFeatDialogueStep == 1
                ? producerFeatResponseRevealCount : first.Count);
        if (producerFeatDialogueStep <= 1) return result;

        AddProducerFeatChoice(result, 1);
        var second = ProducerFeatResponseLines(1,
            producerFeatDialogueChoices[1]);
        AddRevealedDjMikeLines(result, second,
            producerFeatResponseRevealCount);
        return result;
    }

    private void AddProducerFeatChoice(List<DjMikeChatLine> target, int step)
    {
        var choice = producerFeatDialogueChoices[step];
        if (choice < 0) return;
        target.Add(new DjMikeChatLine
        {
            mine = true,
            text = ProducerFeatReplyOptions(step)[choice].text
        });
    }

    private DjMikeReplyOption[] ProducerFeatReplyOptions(int step)
    {
        if (step == 0)
            return new[]
            {
                DjMikeReply(ProtagonistReplyTone.Savage,
                    "你夸人一直这么费劲？",
                    "COMPLIMENTS ALWAYS THIS PAINFUL FOR YOU?"),
                DjMikeReply(ProtagonistReplyTone.Deadpan,
                    "所以你来找我了。", "AND YET, HERE YOU ARE."),
                DjMikeReply(ProtagonistReplyTone.Weird,
                    "Beat 跑慢了。", "BEAT SLOWED DOWN.")
            };
        return new[]
        {
            DjMikeReply(ProtagonistReplyTone.Deadpan,
                "发来。", "SEND IT."),
            DjMikeReply(ProtagonistReplyTone.Savage,
                "他不行，所以想到我？",
                "HE COULDN'T DO IT, SO YOU CALLED ME?"),
            DjMikeReply(ProtagonistReplyTone.Weird,
                "有工资吗？", "THIS COME WITH BENEFITS?")
        };
    }

    private List<DjMikeChatLine> ProducerFeatResponseLines(int step,
        int choice)
    {
        var lines = new List<DjMikeChatLine>();
        if (step == 0)
        {
            if (choice == 0)
            {
                AddDjMikeLine(lines, false, "我还没开始夸。",
                    "I HAVEN'T COMPLIMENTED YOU YET.");
                AddDjMikeLine(lines, true, "那你继续憋着。",
                    "KEEP HOLDING IT IN.");
            }
            else if (choice == 1)
            {
                AddDjMikeLine(lines, false, "别急着得意。",
                    "DON'T GET EXCITED.");
                AddDjMikeLine(lines, true, "晚了。", "TOO LATE.");
            }
            else
            {
                AddDjMikeLine(lines, false, "……你一直这样？",
                    "...YOU ALWAYS LIKE THIS?");
                AddDjMikeLine(lines, true, "状态好的时候更严重。",
                    "WORSE ON A GOOD DAY.");
            }
            AddDjMikeLine(lines, false,
                "我手里有个 Beat。\n本来给另一个 Rapper 留的。",
                "GOT A BEAT SITTING AROUND.\nMADE IT FOR ANOTHER RAPPER.");
            AddDjMikeLine(lines, false, "他没接住。",
                "HE COULDN'T HANDLE IT.");
            AddDjMikeLine(lines, false, "你要不要试试？",
                "WANNA TAKE A SHOT?");
            return lines;
        }

        if (choice == 0)
        {
            AddDjMikeLine(lines, false, "就喜欢这种不问难度的。",
                "I LIKE PEOPLE WHO DON'T ASK HOW HARD IT IS.");
            AddDjMikeLine(lines, true, "我也没问能不能反悔。",
                "DIDN'T SAY I COULDN'T BACK OUT.");
        }
        else if (choice == 1)
        {
            AddDjMikeLine(lines, false,
                "不。\n\n他不行。\n我觉得你可能行。",
                "NAH.\n\nHE COULDN'T DO IT.\nI THINK YOU MIGHT.");
            AddDjMikeLine(lines, true, "“可能”可以删掉。",
                "DROP THE ‘MIGHT.’");
        }
        else
        {
            AddDjMikeLine(lines, false, "没有。", "NO.");
            AddDjMikeLine(lines, true, "那看来是真正的艺术。",
                "REAL ART, THEN.");
        }
        AddDjMikeLine(lines, false, "Beat 别动。\n只写你的 Verse。",
            "DON'T TOUCH THE BEAT.\nJUST WRITE YOUR VERSE.");
        AddDjMikeLine(lines, false,
            "给我留下一段值得留着的 Verse。",
            "GIVE ME A VERSE WORTH KEEPING.");
        return lines;
    }

    private void SelectProducerFeatReply(int option,
        ProtagonistReplyTone tone)
    {
        if (producerFeatDialogueStep < 0 ||
            producerFeatDialogueStep >= 2) return;
        PlayDialogueChoiceConfirm();
        producerFeatDialogueChoices[producerFeatDialogueStep] = option;
        if (tone == ProtagonistReplyTone.Deadpan) protagonistDeadpan++;
        else if (tone == ProtagonistReplyTone.Weird) protagonistWeird++;
        else protagonistSavage++;
        producerFeatDialogueStep++;
        producerFeatResponseRevealCount = 0;
        producerFeatNextRevealAt = Time.unscaledTime + .62f;
        phoneScroll = new Vector2(0f, 99999f);
        status = SettingsText("@808ARCHIVE 正在输入……",
            "@808ARCHIVE IS TYPING...");
    }

    private void UpdateProducerFeatDialogueReveal()
    {
        if (!ProducerFeatDialogueSequencePending() ||
            Time.unscaledTime < producerFeatNextRevealAt)
            return;
        if (producerFeatOpeningRevealCount < 2)
            producerFeatOpeningRevealCount++;
        else
            producerFeatResponseRevealCount++;
        var firstResponsePause = producerFeatDialogueStep == 1 &&
            producerFeatResponseRevealCount == 4;
        producerFeatNextRevealAt = Time.unscaledTime +
            (firstResponsePause ? .92f : .72f);
        phoneScroll = new Vector2(0f, 99999f);
        PlayReleaseSfx(releaseTickClip,
            .93f + producerFeatResponseRevealCount * .02f, .30f);
        if (ProducerFeatDialogueSequencePending()) return;
        status = producerFeatDialogueStep >= 2
            ? SettingsText("NEW COLLAB // FEAT // BASEMENT CHROME",
                "NEW COLLAB // FEAT // BASEMENT CHROME")
            : SettingsText("@808ARCHIVE 等你回答。",
                "@808ARCHIVE IS WAITING.");
    }

    private bool ProducerFeatDialogueSequencePending()
    {
        if (producerFeatOpeningRevealCount < 2) return true;
        if (producerFeatDialogueStep <= 0) return false;
        var response = ProducerFeatResponseLines(
            producerFeatDialogueStep - 1,
            producerFeatDialogueChoices[producerFeatDialogueStep - 1]);
        return producerFeatResponseRevealCount < response.Count;
    }

    private void DrawProducerFeatMissionCard(Rect card)
    {
        var drawn = DrawPhoneInsetPanel(card,
            new Color(.050f, .036f, .066f), false, false);
        GUI.color = acid;
        GUI.DrawTexture(new Rect(drawn.x + 4f, drawn.y + 4f, 3f,
            drawn.height - 8f), whiteTexture);
        GUI.Label(new Rect(drawn.x + 15f, drawn.y + 7f,
                drawn.width - 30f, 18f),
            "▤  BASEMENT_CHROME_FINAL_v17.mp3", phoneNavStyle);
        GUI.color = beatIce;
        GUI.Label(new Rect(drawn.x + 15f, drawn.y + 27f,
                drawn.width - 30f, 20f),
            "NEW COLLAB // FEAT   ·   BASEMENT CHROME",
            phoneNavStyle);
        GUI.color = new Color(.82f, .79f, .87f);
        var missionCopyStyle = new GUIStyle(smallStyle)
        {
            fontSize = 11,
            alignment = TextAnchor.UpperLeft,
            wordWrap = true,
            clipping = TextClipping.Clip,
            padding = new RectOffset(0, 0, 0, 0)
        };
        GUI.Label(new Rect(drawn.x + 15f, drawn.y + 49f,
                drawn.width - 30f, 31f),
            SettingsText("第一次有人把位置留给你。\n写一段值得留下的 Verse。",
                "SOMEONE SAVED YOU A SPOT.\nWRITE A VERSE WORTH KEEPING."),
            missionCopyStyle);
        GUI.color = Color.white;
        if (DrawPhoneActionButton(new Rect(drawn.x + 14f,
                drawn.yMax - 41f, drawn.width - 28f, 34f),
                SettingsText("开始任务 >", "START FEAT >"), true))
        {
            ResolveCareerEvent(true);
            StartProducerFeatVerse();
        }
    }

    private void StartProducerFeatVerse()
    {
        PlayDialogueChoiceConfirm();
        careerEventPending = false;
        careerEventResolved = false;
        producerContactUnread = false;
        phoneOpen = false;
        selectedPublisher = -1;
        freeSessionMode = true;
        tutorialRunActive = false;
        briefIndex = 3;
        beatIndex = ProducerCollabBeatIndex;
        ApplyStylePattern(beatIndex);
        if (!ApplyProducerFeatBeat(true))
        {
            RebuildBeat();
            if (beatSource != null)
            {
                beatSource.time = 0f;
                beatSource.Play();
            }
        }
        ResetLyricBuilderSession();
        lyrics = "";
        stage = Stage.Lyrics;
        status = SettingsText(
            "FEAT // BASEMENT CHROME · 制作人的 Beat 正在播放 · 写下客座 Verse",
            "FEAT // BASEMENT CHROME · PRODUCER BEAT PLAYING · WRITE YOUR VERSE");
    }

    private void ResumeProducerFeatVerse()
    {
        PlayDialogueChoiceConfirm();
        phoneOpen = false;
        selectedPublisher = -1;
        stage = Stage.Lyrics;
        beatIndex = ProducerCollabBeatIndex;
        if (!ApplyProducerFeatBeat(true))
        {
            RebuildBeat();
            if (beatSource != null)
            {
                beatSource.time = 0f;
                beatSource.Play();
            }
        }
        status = SettingsText(
            "FEAT 草稿已恢复 · 制作人的 Beat 从头播放",
            "FEAT DRAFT RESTORED · PRODUCER BEAT RESTARTED");
    }

    private void DrawProducerChatBubble(Rect bubble, string text, bool mine)
    {
        if (!mine)
            DrawContactAvatar(new Rect(bubble.x - 42f, bubble.y + 4f,
                34f, 34f), ProducerContactIndex, true);
        GUI.color = mine
            ? new Color(.14f, .070f, .19f)
            : new Color(.050f, .040f, .070f);
        GUI.DrawTexture(bubble, whiteTexture);
        GUI.color = mine ? beatRose : beatLavender;
        GUI.DrawTexture(new Rect(mine ? bubble.xMax - 3f : bubble.x,
            bubble.y, 3f, bubble.height), whiteTexture);
        GUI.DrawTexture(new Rect(bubble.x, bubble.y,
            bubble.width, 1f), whiteTexture);
        var bubbleStyle = new GUIStyle(smallStyle)
        {
            alignment = TextAnchor.MiddleLeft,
            fontSize = 12,
            wordWrap = true,
            clipping = TextClipping.Clip,
            padding = new RectOffset(0, 0, 0, 0)
        };
        GUI.color = Color.white;
        GUI.Label(new Rect(bubble.x + 11f, bubble.y + 5f,
            bubble.width - 22f, bubble.height - 10f), text, bubbleStyle);
    }

    private void FinishProducerContactEvent()
    {
        careerEventPending = false;
        careerEventResolved = false;
        producerContactUnread = false;
        selectedPublisher = -1;
        phoneAppPage = 1;
        phoneScroll = Vector2.zero;
        taskUnread = true;
        contactsUnread = true;
        phoneNotificationWasPending = false;
        status = SettingsText("合作消息已处理 · 新委托已进入联系人",
            "COLLAB MESSAGE HANDLED · NEW JOB AVAILABLE IN CONTACTS");
    }

    private void DrawCareerEventPhone(Rect phone)
    {
        var eventTitles = new[]
        {
            Loc("career.event.freestyle.title"),
            Loc("career.event.diss.title"),
            Loc("career.event.audition.title"),
            Loc("career.event.producer.title")
        };
        var eventSenders = new[]
        {
            Loc("career.event.freestyle.sender"),
            Loc("career.event.diss.sender"),
            Loc("career.event.audition.sender"),
            Loc("career.event.producer.sender")
        };
        var eventBodies = new[]
        {
            Loc("career.event.freestyle.body"),
            Loc("career.event.diss.body"),
            Loc("career.event.audition.body"),
            Loc("career.event.producer.body")
        };
        var eventRewards = new[]
        {
            Loc("career.event.freestyle.reward"),
            Loc("career.event.diss.reward"),
            Loc("career.event.audition.reward"),
            Loc("career.event.producer.reward")
        };

        var index = Mathf.Clamp(careerEventIndex, 0, eventTitles.Length - 1);
        var contentX = phone.x + 30;
        var contentWidth = phone.width - 60;
        GUI.Label(new Rect(contentX, phone.y + 100, contentWidth, 24),
            eventSenders[index] + "　● " + Loc("career.event.time"), smallStyle);
        GUI.Label(new Rect(contentX, phone.y + 134, contentWidth, 44), eventTitles[index], subtitleStyle);

        if (careerEventResolved)
        {
            GUI.color = new Color(.16f, .10f, .24f);
            GUI.DrawTexture(new Rect(contentX, phone.y + 194, contentWidth, 230), whiteTexture);
            GUI.color = Color.white;
            GUI.Label(new Rect(contentX + 20, phone.y + 214, contentWidth - 40, 188),
                careerEventResult, bodyStyle);
            if (DrawPhoneActionButton(new Rect(contentX, phone.y + 450, contentWidth, 52),
                    Loc("career.event.report.close"), true))
            {
                careerEventPending = false;
                careerEventResolved = false;
                phoneOpen = false;
                taskUnread = true;
                contactsUnread = true;
                status = Loc("career.event.report.closed");
            }
            return;
        }

        var freestyleInvite = index == 0;
        var eventBodyStyle = freestyleInvite
            ? new GUIStyle(bodyStyle)
            {
                fontSize = 17,
                wordWrap = true,
                clipping = TextClipping.Clip,
                padding = new RectOffset(8, 8, 4, 4)
            }
            : bodyStyle;
        var bodyHeight = freestyleInvite
            ? Mathf.Ceil(eventBodyStyle.CalcHeight(
                new GUIContent(eventBodies[index]), contentWidth))
            : 94f;
        if (freestyleInvite)
        {
            const float maxInviteBodyHeight = 244f;
            while (bodyHeight > maxInviteBodyHeight &&
                   eventBodyStyle.fontSize > 13)
            {
                eventBodyStyle.fontSize--;
                bodyHeight = Mathf.Ceil(eventBodyStyle.CalcHeight(
                    new GUIContent(eventBodies[index]), contentWidth));
            }
            bodyHeight = Mathf.Min(bodyHeight, maxInviteBodyHeight);
        }
        var rewardY = freestyleInvite
            ? phone.y + 190f + bodyHeight + 12f
            : phone.y + 300f;
        var actionY = freestyleInvite ? rewardY + 90f : phone.y + 430f;
        GUI.Label(new Rect(contentX, phone.y + 190, contentWidth, bodyHeight),
            eventBodies[index], eventBodyStyle);
        GUI.color = new Color(.16f, .10f, .24f);
        GUI.DrawTexture(new Rect(contentX, rewardY, contentWidth,
            index == 1 ? 112 : 76), whiteTexture);
        GUI.color = Color.white;
        GUI.Label(new Rect(contentX + 18, rewardY + 12f,
                contentWidth - 36, index == 1 ? 88 : 52),
            index == 1 ? Loc("career.event.diss.rules") : eventRewards[index],
            smallStyle);
        var actionWidth = (contentWidth - 14) / 2f;
        if (DrawPhoneActionButton(new Rect(contentX, actionY, actionWidth, 52),
                freestyleInvite ? Loc("career.event.freestyle.decline") :
                Loc("career.event.decline")))
            ResolveCareerEvent(false);
        if (DrawPhoneActionButton(new Rect(contentX + actionWidth + 14, actionY,
                actionWidth, 52), freestyleInvite
                ? Loc("career.event.freestyle.accept")
                : Loc("career.event.accept"), true))
            ResolveCareerEvent(true);
        if (!freestyleInvite)
            GUI.Label(new Rect(contentX, phone.y + 496, contentWidth, 34),
                Loc("career.event.footer"), smallStyle);
    }

    private void ResolveCareerEvent(bool accepted)
    {
        if (accepted && careerEventIndex == 1)
        {
            StartDissProgram();
            return;
        }
        if (accepted && careerEventIndex == 0)
        {
            StartFreestyleInvite();
            return;
        }
        careerEventResolved = true;
        if (!accepted)
        {
            if (careerEventIndex == ProducerInviteEventIndex)
                producerContactAccepted = false;
            careerEventResult = careerEventIndex == 1
                ? Loc("career.event.diss.declined_result")
                : careerEventIndex == ProducerInviteEventIndex
                    ? Loc("career.event.producer.declined_result")
                    : careerEventIndex == 0
                        ? Loc("career.event.freestyle.declined_result")
                        : Loc("career.event.audition.declined_result");
            if (careerEventIndex == 1) fans = Mathf.Max(0, fans - 2);
            status = Loc("career.event.status.declined");
            return;
        }

        if (careerEventIndex == ProducerInviteEventIndex)
        {
            producerContactAccepted = true;
            producerCollabActive = true;
            producerCollabReleased = false;
            producerCollabSucceeded = false;
            careerEventResult = Loc("career.event.producer.accepted_result");
            status = Loc("career.event.producer.accepted_status");
            return;
        }

        if (careerEventIndex == 0)
        {
            cash += 80;
            fans += 7;
            labelHealth = Mathf.Clamp(labelHealth + 3, 0, 100);
            careerEventResult = Loc("career.event.freestyle.legacy_result");
        }
        else if (careerEventIndex == 1)
        {
            var won = rating >= 76;
            fans += won ? 16 : 6;
            labelHealth = Mathf.Clamp(labelHealth + (won ? 5 : -2), 0, 100);
            careerEventResult = won
                ? Loc("career.event.diss.won_result")
                : Loc("career.event.diss.lost_result");
        }
        else
        {
            cash += 260;
            fans += 24;
            labelHealth = Mathf.Clamp(labelHealth + 8, 0, 100);
            careerEventResult = Loc("career.event.audition.completed_result");
        }
        status = Loc("career.event.status.completed");
    }

    private void SelectDissOpponentProfile()
    {
        var profileCount = DissOpponentNames.Length;
        var selected = UnityEngine.Random.Range(0, profileCount);
        if (profileCount > 1 && selected == dissLastOpponentProfileIndex)
            selected = (selected + UnityEngine.Random.Range(1, profileCount)) %
                       profileCount;
        dissOpponentProfileIndex = selected;
        dissLastOpponentProfileIndex = selected;
        dissOpponentProfilePrepared = true;
        if (dissOpponentFrameVariants != null &&
            selected < dissOpponentFrameVariants.Length &&
            dissOpponentFrameVariants[selected] != null)
            dissOpponentFramesTexture = dissOpponentFrameVariants[selected];
        RefreshDissWeaknessDisplayData();
    }

    private void RefreshDissWeaknessDisplayData()
    {
        var profile = DissWeaknessCatalog.GetProfile(dissOpponentProfileIndex);
        var count = profile.weaknesses.Length;
        if (dissWeakPointChipLabels == null ||
            dissWeakPointChipLabels.Length != count)
            dissWeakPointChipLabels = new string[count];
        if (dissWeakPointLabels == null || dissWeakPointLabels.Length != count)
            dissWeakPointLabels = new string[count];
        for (var index = 0; index < count; index++)
        {
            var weakness = profile.weaknesses[index];
            dissWeakPointChipLabels[index] = UsesEnglishContent()
                ? weakness.shortNameEN : weakness.shortNameCN;
            dissWeakPointLabels[index] = UsesEnglishContent()
                ? weakness.dirtEN : weakness.dirtCN;
        }
    }

    private string BuildDissWeaknessNameList()
    {
        var profile = DissWeaknessCatalog.GetProfile(dissOpponentProfileIndex);
        var names = new string[profile.weaknesses.Length];
        for (var index = 0; index < names.Length; index++)
            names[index] = UsesEnglishContent()
                ? profile.weaknesses[index].shortNameEN
                : profile.weaknesses[index].shortNameCN;
        return string.Join(" / ", names);
    }

    private string BuildDissDossier()
    {
        var profile = DissWeaknessCatalog.GetProfile(dissOpponentProfileIndex);
        var dossier = new StringBuilder(UsesEnglishContent()
            ? "SHOW DOSSIER: " : "节目组档案：");
        dossier.Append(profile.name);
        for (var index = 0; index < profile.weaknesses.Length; index++)
        {
            var weakness = profile.weaknesses[index];
            dossier.Append("\n· ").Append(UsesEnglishContent()
                ? weakness.dirtEN : weakness.dirtCN);
        }
        return dossier.ToString();
    }

    private string SuggestedDissLyrics()
    {
        if (UsesEnglishContent())
        {
            if (dissOpponentProfileIndex == 1)
                return "You call it freestyle, reading every cue\n" +
                       "Every signature flow was somebody else's too\n" +
                       "You mock the charts then pay to push the view\n" +
                       "Your talent, style, and fame all came pre-used";
            if (dissOpponentProfileIndex == 2)
                return "That mask ain't mystery, you're scared to come out\n" +
                       "Tough on camera, silent when the stream cuts out\n" +
                       "Call yourself Ghost while the map gives your route\n" +
                       "Even your delivery guy can track you down";
            return "You call it limited, it looks wholesale\n" +
                   "Claim the whole block, but nobody knows the tale\n" +
                   "You hate every sponsor till they send the mail\n" +
                   "Rusty, every proof that you're real is fake";
        }
        if (dissOpponentProfileIndex == 1)
            return "你说即兴却跟着提词器念\n" +
                   "招牌 Flow 都从别人嘴里借\n" +
                   "嘴上骂热榜转头买了推广\n" +
                   "能力原创和人气全都掺了水";
        if (dissOpponentProfileIndex == 2)
            return "戴着面罩不是神秘只是不敢露脸\n" +
                   "镜头前装狠关了直播就不敢开口\n" +
                   "你叫 Ghost 地图上倒是看得清楚\n" +
                   "外卖小哥都能找到你家门口";
        return "你说限量但它看着像批发\n" +
               "天天喊街头可街头根本不认识你\n" +
               "嘴上不接广告转头直播卖货\n" +
               "你证明自己 REAL 的东西全是假的";
    }

    private void StartDissProgram()
    {
        careerEventPending = false;
        careerEventResolved = false;
        phoneOpen = false;
        specialDissActive = true;
        SelectDissOpponentProfile();
        stage = Stage.Lyrics;
        beatIndex = soundUnlocked[3] ? 3 : 0;
        ApplyStylePattern(beatIndex);
        RebuildBeat();
        beatSource.Play();
        lyrics = SuggestedDissLyrics();
        status = SettingsText($"节目组已匹配 {DissOpponent} · 指定 Beat 正在播放",
            $"SHOW MATCHED YOU WITH {DissOpponent} · ASSIGNED BEAT PLAYING");
    }

    private void QueueCareerEvent()
    {
        // The opening chapter is linear: Still Alive must lead into DJ Mike's
        // Street Story invitation. Optional industry events begin only after
        // that second song, so they cannot cover the new-contact reveal.
        if (!completedTasks[1] || !completedTasks[2] || dissContactNew) return;

        careerEventIndex = -1;
        if (!careerEventSeen[ProducerInviteEventIndex] && fans >= 4)
            careerEventIndex = ProducerInviteEventIndex;
        else if (!careerEventSeen[0] && fans >= 12)
            careerEventIndex = 0;
        else if (!careerEventSeen[2] && fans >= 35 && labelHealth >= 30)
            careerEventIndex = 2;

        if (careerEventIndex < 0) return;
        careerEventSeen[careerEventIndex] = true;
        careerEventPending = true;
        careerEventResolved = false;
        careerEventResult = "";
        if (careerEventIndex == ProducerInviteEventIndex)
        {
            producerContactUnread = true;
            producerContactAccepted = false;
            ResetProducerFeatDialogue();
            phoneNotificationWasPending = false;
        }
        taskUnread = true;
        contactsUnread = true;
    }

    private bool TryTriggerProducerFeatDebugEvent()
    {
        if (!DebugTriggerProducerFeatAtCareerStart)
            return false;

        careerEventSeen[ProducerInviteEventIndex] = true;
        careerEventIndex = ProducerInviteEventIndex;
        careerEventPending = true;
        careerEventResolved = false;
        careerEventResult = "";
        producerContactUnread = true;
        producerContactAccepted = false;
        producerCollabActive = false;
        producerCollabReleased = false;
        producerCollabSucceeded = false;
        ResetProducerFeatDialogue();
        taskUnread = true;
        contactsUnread = true;
        phoneNotificationWasPending = false;
        ShowPhoneMessagePopup(ProducerContactIndex);
        status = SettingsText(
            "FEAT 调试事件已触发 · @808ARCHIVE 发来了指定 Beat",
            "FEAT DEBUG EVENT TRIGGERED · @808ARCHIVE SENT AN ASSIGNED BEAT");
        Debug.Log("[DEBUG] Producer FEAT event triggered at career start.");
        return true;
    }

    private bool TryTriggerHeartbreakDebugEvent()
    {
        if (!DebugTriggerHeartbreakAtCareerStart)
            return false;

        // Recreate the exact progression state immediately after DREAM without
        // producing fake archive scores or rewards. HEARTBREAK remains the
        // first unfinished fixed song and its listener becomes the active
        // incoming contact.
        completedTasks[0] = true;
        completedTasks[1] = true;
        completedTasks[2] = true;
        completedTasks[3] = false;
        briefIndex = 3;
        lyrics = SuggestedLyrics();
        ResetHeartbreakDialogue();
        listenerContactNew = true;
        djMikeContactNew = false;
        dissContactNew = false;
        careerEventPending = false;
        careerEventResolved = false;
        careerEventIndex = -1;
        producerContactUnread = false;
        producerCollabActive = false;
        taskUnread = true;
        contactsUnread = true;
        phoneNotificationWasPending = false;
        selectedPublisher = ListenerContactIndex;
        ShowPhoneMessagePopup(ListenerContactIndex);
        status = SettingsText(
            "HEARTBREAK 调试已触发 · 一位陌生听众发来了消息",
            "HEARTBREAK DEBUG TRIGGERED · A LISTENER SENT A MESSAGE");
        Debug.Log("[DEBUG] HEARTBREAK fixed job triggered at career start.");
        return true;
    }

    private void ResetProducerFeatDialogue()
    {
        producerFeatDialogueStep = 0;
        producerFeatDialogueChoices[0] = -1;
        producerFeatDialogueChoices[1] = -1;
        producerFeatOpeningRevealCount = 0;
        producerFeatResponseRevealCount = 0;
        producerFeatNextRevealAt = Time.unscaledTime + .34f;
    }

    private void DrawStore()
    {
        var launcher = new Rect(978, 98 + StudioBackgroundShiftY, 88, 92);
        if (!storeOpen && !phoneOpen && !notebookOpen && !microphoneInspectOpen &&
            DrawHubLauncher(launcher, 1, "地下商店｜购买音色、鼓组、效果器和行头。"))
        {
            storeOpen = true;
            phoneOpen = false;
            status = SettingsText("UNDERGO 地下商城 · 售后由卖家心情决定",
                "UNDERGO UNDERGROUND SHOP · SUPPORT DEPENDS ON THE SELLER'S MOOD");
        }
        if (notebookOpen || microphoneInspectOpen) return;
        if (!storeOpen) return;

        GUI.color = new Color(0f, 0f, 0f, .72f);
        GUI.DrawTexture(new Rect(0, 108, 1180, 602), whiteTexture);
        GUI.color = Color.white;

        var panel = new Rect(118, 132, 944, 548);
        GUI.color = new Color(.045f, .035f, .06f, .99f);
        GUI.DrawTexture(panel, whiteTexture);
        GUI.color = acid;
        GUI.DrawTexture(new Rect(panel.x, panel.y, panel.width, 5), whiteTexture);
        GUI.DrawTexture(new Rect(panel.x, panel.y + 62, panel.width, 2), whiteTexture);
        GUI.color = Color.white;

        GUI.Label(new Rect(panel.x + 28, panel.y + 17, 570, 38),
            "UNDERGO BLACK MARKET // 声音与行头", subtitleStyle);
        GUI.Label(new Rect(panel.x + 700, panel.y + 17, 150, 38),
            SettingsText($"余额 ¥{cash}", $"BALANCE ¥{cash}"), subtitleStyle);
        if (GUI.Button(new Rect(panel.x + 878, panel.y + 13, 48, 42), "×", buttonStyle))
        {
            storeOpen = false;
            status = SettingsText("商店已关闭 · 贫穷仍在后台运行",
                "SHOP CLOSED · POVERTY IS STILL RUNNING IN THE BACKGROUND");
        }

        const int itemsPerPage = 4;
        var pageCount = Mathf.CeilToInt(storeNames.Length / (float)itemsPerPage);
        storePage = Mathf.Clamp(storePage, 0, pageCount - 1);
        var firstItem = storePage * itemsPerPage;
        var lastItem = Mathf.Min(firstItem + itemsPerPage, storeNames.Length);
        for (var i = firstItem; i < lastItem; i++)
        {
            var visibleIndex = i - firstItem;
            var column = visibleIndex % 2;
            var row = visibleIndex / 2;
            var card = new Rect(panel.x + 28 + column * 445, panel.y + 86 + row * 205, 420, 182);
            GUI.color = new Color(.10f, .075f, .13f, .98f);
            GUI.DrawTexture(card, whiteTexture);
            GUI.color = i % 2 == 0 ? new Color(.55f, .28f, .92f) : warning;
            GUI.DrawTexture(new Rect(card.x, card.y, 7, card.height), whiteTexture);
            GUI.color = Color.white;
            GUI.Label(new Rect(card.x + 22, card.y + 16, 370, 34), storeNames[i], subtitleStyle);
            GUI.Label(new Rect(card.x + 22, card.y + 53, 370, 61), storeDescriptions[i], smallStyle);

            var owned = storePurchased[i];
            var canAfford = cash >= storePrices[i];
            var isSoundPack = i == 0 || i == 1 || i == 3 || i == 4;
            var isMelodyInstrument = i == StoreHulusiIndex || i == StoreNeonDustIndex;
            var isVocalEffect = i == StoreAutoToneIndex;
            var isGear = i >= StoreGearStartIndex && i <= StoreGearEndIndex;
            var canSwitchPurchase = owned && (isSoundPack || isMelodyInstrument || isVocalEffect || isGear);
            GUI.enabled = canSwitchPurchase || (!owned && canAfford);
            var buttonText = owned ? (canSwitchPurchase ?
                    (isMelodyInstrument ? "切换旋律" :
                        isVocalEffect ? (autoToneEnabled ? "关闭效果" : "启用效果") :
                        isGear ? (gearEquipped[i - StoreGearStartIndex] ? "卸下道具" : "装备道具") : "切换试听") : "已拥有") :
                storePrices[i] == 0 ? "免费领取并试听" :
                canAfford ? $"购买　¥{storePrices[i]}" : $"余额不足　¥{storePrices[i]}";
            if (GUI.Button(new Rect(card.x + 22, card.y + 123, 244, 44), buttonText, buttonStyle))
            {
                if (owned && isVocalEffect) ToggleAutoTone();
                else if (owned && isMelodyInstrument) SelectMelodyInstrument(StoreMelodyInstrumentIndex(i));
                else if (owned && isGear) ToggleGear(i - StoreGearStartIndex);
                else if (owned) PreviewStoreSound(i);
                else BuyStoreItem(i);
            }
            GUI.enabled = true;

            if (owned && i == 2 &&
                GUI.Button(new Rect(card.x + 276, card.y + 123, 122, 44),
                    SettingsText("加载 Beat", "LOAD BEAT"), buttonStyle))
            {
                ApplyProducerPattern();
                RebuildBeat();
                storeOpen = false;
                status = SettingsText("UNKNOWN_02 的 Pattern 已载入 · 工程备注只有“别删”",
                    "UNKNOWN_02 PATTERN LOADED · THE ONLY PROJECT NOTE SAYS 'DO NOT DELETE'");
            }
        }
        GUI.Label(new Rect(panel.x + 28, panel.y + 502, 620, 28),
            "购买协议：音色可以退款，但行业尊严不支持退款。", smallStyle);
        GUI.enabled = storePage > 0;
        if (GUI.Button(new Rect(panel.x + 690, panel.y + 494, 72, 38), "←", buttonStyle))
            storePage--;
        GUI.enabled = storePage < pageCount - 1;
        if (GUI.Button(new Rect(panel.x + 838, panel.y + 494, 72, 38), "→", buttonStyle))
            storePage++;
        GUI.enabled = true;
        GUI.Label(new Rect(panel.x + 767, panel.y + 498, 66, 30),
            $"{storePage + 1}/{pageCount}", smallStyle);
    }

    private void BuyStoreItem(int index)
    {
        if (index < 0 || index >= storePrices.Length || storePurchased[index] || cash < storePrices[index])
            return;
        cash -= storePrices[index];
        storePurchased[index] = true;
        if (index >= StoreGearStartIndex && index <= StoreGearEndIndex)
        {
            gearEquipped[index - StoreGearStartIndex] = true;
            status = SettingsText(
                $"{storeNames[index]} 已装备 · {GearEffectText(index - StoreGearStartIndex)}",
                $"{storeNames[index]} EQUIPPED · {GearEffectText(index - StoreGearStartIndex)}");
            return;
        }
        if (index == 0) soundUnlocked[3] = true;
        if (index == 1) soundUnlocked[4] = true;
        if (index == 3) soundUnlocked[5] = true;
        if (index == 4) soundUnlocked[6] = true;
        if (index == StoreAutoToneIndex)
        {
            autoToneUnlocked = true;
            autoToneEnabled = true;
            autoToneClip = null;
            status = SettingsText("AUTO TUNE 已解锁并启用 · 录音页可随时 A/B 对比",
                "AUTO TUNE UNLOCKED AND ENABLED · A/B IT ANY TIME ON THE RECORD PAGE");
            return;
        }
        if (index == StoreHulusiIndex || index == StoreNeonDustIndex)
        {
            var instrumentIndex = StoreMelodyInstrumentIndex(index);
            melodyInstrumentUnlocked[instrumentIndex] = true;
            SelectMelodyInstrument(instrumentIndex);
            return;
        }
        if (index == 5)
        {
            UnlockBassTrack();
            return;
        }
        if (index == 2)
        {
            ApplyProducerPattern();
            if (stage == Stage.Beat) RebuildBeat();
        }
        else
        {
            PreviewStoreSound(index);
        }
        status = SettingsText(
            $"{storeNames[index]} 已免费解锁" +
            (stage == Stage.Beat ? " · 已立即切换试听" : " · 进入编曲页即可试听"),
            $"{storeNames[index]} UNLOCKED FOR FREE" +
            (stage == Stage.Beat ? " · PREVIEWING NOW" : " · AVAILABLE IN BEAT LAB"));
    }

    private static int StoreMelodyInstrumentIndex(int storeIndex)
    {
        return storeIndex == StoreNeonDustIndex ? 4 : 2;
    }

    private void ToggleGear(int gearIndex)
    {
        if (gearIndex < 0 || gearIndex >= gearEquipped.Length ||
            !storePurchased[gearIndex + StoreGearStartIndex]) return;
        gearEquipped[gearIndex] = !gearEquipped[gearIndex];
        status = gearEquipped[gearIndex]
            ? $"{storeNames[gearIndex + StoreGearStartIndex]} 已装备 · {GearEffectText(gearIndex)}"
            : $"{storeNames[gearIndex + StoreGearStartIndex]} 已卸下 · 数据暂时恢复诚实";
    }

    private static string GearEffectText(int gearIndex)
    {
        if (gearIndex == 0) return "播放量 +8%";
        if (gearIndex == 1) return "发行收入 +12%";
        return "厂牌评分 +5";
    }

    private string EquippedGearSummary()
    {
        var equipped = new List<string>();
        if (gearEquipped[0]) equipped.Add("金链 +8%播放");
        if (gearEquipped[1]) equipped.Add("名表 +12%收入");
        if (gearEquipped[2]) equipped.Add("头巾 +5评分");
        return equipped.Count == 0 ? "未装备行头 · 纯靠作品硬撑" : string.Join("　/　", equipped.ToArray());
    }

    private void ToggleAutoTone()
    {
        if (!autoToneUnlocked) return;
        autoToneEnabled = !autoToneEnabled;
        if (autoToneEnabled) autoToneClip = null;
        status = autoToneEnabled
            ? "AUTO TUNE // ON · 下次试听使用硬修音版本"
            : "AUTO TUNE // OFF · 已恢复原始 Take";
    }

    private void SelectMelodyInstrument(int instrumentIndex)
    {
        if (instrumentIndex < 0 || instrumentIndex >= melodyInstrumentUnlocked.Length ||
            !melodyInstrumentUnlocked[instrumentIndex]) return;
        melodyInstrument = instrumentIndex;
        padPreviewStyle = -1;
        DisposeMelodyPadPreviewClips();
        if (stage == Stage.Beat)
        {
            RebuildBeat();
            RestartBeatFromDownbeat();
            PreviewSelectedMelodyInstrument();
            status = SettingsText(
                $"旋律乐器已切换：{melodyInstrumentNames[melodyInstrument]} · 已从第 1 拍试听",
                $"MELODY INSTRUMENT: {melodyInstrumentNames[melodyInstrument]} · PREVIEWING FROM BEAT 1");
        }
        else
        {
            status = SettingsText(
                $"旋律乐器已选择：{melodyInstrumentNames[melodyInstrument]}",
                $"MELODY INSTRUMENT SELECTED: {melodyInstrumentNames[melodyInstrument]}");
        }
    }

    private void CycleMelodyInstrument()
    {
        for (var offset = 1; offset <= melodyInstrumentUnlocked.Length; offset++)
        {
            var candidate = (melodyInstrument + offset) % melodyInstrumentUnlocked.Length;
            if (!melodyInstrumentUnlocked[candidate]) continue;
            SelectMelodyInstrument(candidate);
            return;
        }
        status = SettingsText("没有其他已解锁旋律乐器 · 去 SHOP 看看",
            "NO OTHER MELODY INSTRUMENTS UNLOCKED · CHECK THE SHOP");
    }

    private void RestartBeatFromDownbeat()
    {
        if (beatSource == null || beatSource.clip == null) return;
        beatSource.time = 0f;
        beatSource.Play();
        currentBeatStep = 0;
    }

    private void PreviewSelectedMelodyInstrument()
    {
        BuildPadPreviewClips();
        if (padSource == null || padPreviewClips == null ||
            padPreviewClips.Length <= 3 || padPreviewClips[3] == null) return;
        padSource.Stop();
        padSource.PlayOneShot(padPreviewClips[3], 1f);
    }

    private void UnlockBassTrack()
    {
        bassTrackUnlocked = true;
        pattern[4, 0] = pattern[4, 3] = pattern[4, 7] =
            pattern[4, 10] = pattern[4, 14] = true;
        stage = Stage.Beat;
        storeOpen = false;
        ResetRhythmSession();
        RebuildBeat();
        status = SettingsText("NEW TRACK UNLOCKED // 808 BASS · 第 5 行已加入并载入示范 Pattern",
            "NEW TRACK UNLOCKED // 808 BASS · ROW 5 ADDED WITH A DEMO PATTERN");
    }

    private void PreviewStoreSound(int storeIndex)
    {
        if (producerCollabActive)
        {
            status = SettingsText("制作人合作已锁定 Beat · 这一首不能临时换伴奏",
                "PRODUCER COLLAB LOCKED THE BEAT · THIS TRACK CANNOT SWITCH INSTRUMENTALS");
            return;
        }
        var soundIndex = storeIndex == 0 ? 3 :
            storeIndex == 1 ? 4 :
            storeIndex == 3 ? 5 :
            storeIndex == 4 ? 6 : -1;
        if (soundIndex < 0) return;
        beatIndex = soundIndex;
        ApplyStylePattern(beatIndex);
        if (stage == Stage.Beat)
        {
            RebuildBeat();
            status = SettingsText($"已切换为 {beatNames[beatIndex]} · 正在试听",
                $"SWITCHED TO {beatNames[beatIndex]} · PREVIEWING");
        }
        else
        {
            status = SettingsText($"已选择 {beatNames[beatIndex]} · 进入编曲页后播放",
                $"SELECTED {beatNames[beatIndex]} · PLAYS IN BEAT LAB");
        }
    }

    private int UnlockedSoundCount()
    {
        var count = 0;
        for (var i = 0; i < soundUnlocked.Length; i++)
            if (soundUnlocked[i]) count++;
        return count;
    }

    private void SelectNextUnlockedSound()
    {
        if (producerCollabActive)
        {
            status = SettingsText(
                $"@808ARCHIVE 锁定了 {beatNames[ProducerCollabBeatIndex]} · 先完成这次合作",
                $"@808ARCHIVE LOCKED {beatNames[ProducerCollabBeatIndex]} · FINISH THIS COLLAB FIRST");
            return;
        }
        for (var offset = 1; offset <= soundUnlocked.Length; offset++)
        {
            var candidate = (beatIndex + offset) % soundUnlocked.Length;
            if (!soundUnlocked[candidate]) continue;
            beatIndex = candidate;
            ApplyStylePattern(beatIndex);
            RebuildBeat();
            RestartBeatFromDownbeat();
            status = SettingsText(
                $"已切换为 {beatNames[beatIndex]} · Pattern 已更换并从第 1 拍播放",
                $"SWITCHED TO {beatNames[beatIndex]} · PATTERN CHANGED AND PLAYING FROM BEAT 1");
            return;
        }
        status = SettingsText("没有其他已解锁音色 · 去右上角 SHOP 看看",
            "NO OTHER SOUNDS UNLOCKED · CHECK THE SHOP IN THE TOP-RIGHT");
    }
}
