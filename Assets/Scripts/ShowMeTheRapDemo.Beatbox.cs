using System.Collections.Generic;
using UnityEngine;

public sealed partial class ShowMeTheRapDemo : MonoBehaviour
{
    // ── Beat Pad ──
    // J=Kick  K=Snare  L=Hi-Hat
    // Press keys freely. On stop, all events are proportionally
    // mapped to the 16-step grid. No playhead, no auto-arrange.

    private struct BeatEvent
    {
        public int track;  // 0=kick 1=snare 2=hat
        public float time;
    }

    private bool beatboxMode;
    private float beatPadStartTime;
    private int beatPadBpm = 90;
    private readonly List<BeatEvent> beatEvents = new List<BeatEvent>();

    private AudioClip _kickClip;
    private AudioClip _snareClip;
    private AudioClip _hatClip;

    // ── Lifecycle ──

    private void StartBeatboxRecording()
    {
        beatSource.Stop();
        beatSource.clip = null;
        for (var t = 0; t < 5; t++)
            for (var s = 0; s < 16; s++)
                pattern[t, s] = false;
        for (var s = 0; s < 16; s++)
            melodyPitches[s] = -1;
        RebuildBeat();

        beatboxMode = true;
        beatEvents.Clear();
        beatPadStartTime = Time.time;
        beatPadBpm = Mathf.Clamp(beatBpms[beatIndex], 60, 200);
        status = SettingsText("● 鼓垫  J=咚 K=哒 L=呲", "● BEAT PAD  J=KICK K=SNARE L=HAT");
    }

    private void StopBeatboxRecording()
    {
        if (!beatboxMode) return;
        beatboxMode = false;

        beatBpms[beatIndex] = beatPadBpm;
        ConvertEventsToPattern();
        RebuildBeat();
        beatSource.time = 0f;
        beatSource.Play();

        var kc = 0; var sc = 0; var hc = 0;
        foreach (var e in beatEvents)
        {
            if (e.track == 0) kc++;
            else if (e.track == 1) sc++;
            else hc++;
        }
        status = $"YOUR GROOVE · KICK×{kc} SNARE×{sc} HAT×{hc}";
    }

    // ── Input ──

    private void UpdateBeatPad()
    {
        if (!beatboxMode) return;
        var now = Time.time - beatPadStartTime;

        if (Input.GetKeyDown(KeyCode.J))
        {
            beatEvents.Add(new BeatEvent { track = 0, time = now });
            PlayOneShot(0);
        }
        if (Input.GetKeyDown(KeyCode.K))
        {
            beatEvents.Add(new BeatEvent { track = 1, time = now });
            PlayOneShot(1);
        }
        if (Input.GetKeyDown(KeyCode.L))
        {
            beatEvents.Add(new BeatEvent { track = 2, time = now });
            PlayOneShot(2);
        }
    }

    // ── Sound ──

    private void PlayOneShot(int track)
    {
        var sample = track == 0 ? kitKick : track == 1 ? kitSnare : kitHat;
        if (sample == null || sample.Length < 32) return;
        var clip = track == 0 ? (_kickClip ??= MakeClip(kitKick))
                 : track == 1 ? (_snareClip ??= MakeClip(kitSnare))
                              : (_hatClip ??= MakeClip(kitHat));
        if (clip != null) padSource.PlayOneShot(clip, .85f);
    }

    private static AudioClip MakeClip(float[] mono)
    {
        var c = AudioClip.Create("oneshot", mono.Length, 1, MicrophoneSampleRate, false);
        c.SetData(mono, 0);
        return c;
    }

    // ── Conversion ──

    private void ConvertEventsToPattern()
    {
        for (var t = 0; t < 3; t++)
            for (var s = 0; s < 16; s++)
                pattern[t, s] = false;

        if (beatEvents.Count == 0) return;

        var firstTime = beatEvents[0].time;
        var lastTime = beatEvents[beatEvents.Count - 1].time;
        var span = lastTime - firstTime;
        if (span < .10f) span = 1f;

        foreach (var e in beatEvents)
        {
            var relative = e.time - firstTime;
            var step = Mathf.Clamp(
                Mathf.RoundToInt(relative / span * 15f), 0, 15);
            pattern[e.track, step] = true;
        }
    }

    // ── UI ──

    private void DrawBeatPadButton()
    {
        var rect = BeatPlateRect(156f, 790f, 200f, 128f);
        if (beatboxMode)
        {
            if (DrawPlateTransportControl(rect, true, new Color(1f, .24f, .18f)))
                StopBeatboxRecording();
            GUI.Label(new Rect(rect.x + 20f, rect.y + 24f, rect.width - 40f, 32f),
                SettingsText("● 鼓垫模式", "● BEAT PAD"), beatHardwareSmallLabelStyle);
            GUI.Label(new Rect(rect.x + 20f, rect.y + 58f, rect.width - 40f, 40f),
                SettingsText("J=咚 K=哒 L=呲", "J=KICK K=SNARE L=HAT"), beatHardwareSmallLabelStyle);
        }
        else
        {
            if (DrawPlateTransportControl(rect, false, new Color(.28f, .82f, 1f)))
                StartBeatboxRecording();
            GUI.Label(new Rect(rect.x + 20f, rect.y + 28f, rect.width - 40f, 32f),
                SettingsText("鼓垫", "BEAT PAD"), beatHardwareSmallLabelStyle);
            GUI.Label(new Rect(rect.x + 20f, rect.y + 60f, rect.width - 40f, 26f),
                SettingsText("J / K / L", "J / K / L"), beatHardwareSmallLabelStyle);
        }

        // BPM control (only when not recording)
        if (!beatboxMode)
        {
            var bpmRect = BeatPlateRect(370f, 820f, 120f, 38f);
            if (GUI.Button(new Rect(bpmRect.x, bpmRect.y, 32f, 38f), "◀", beatHardwareSmallLabelStyle)
                && beatPadBpm > 60) { beatPadBpm -= 5; beatBpms[beatIndex] = beatPadBpm; RebuildBeat(); }
            GUI.Label(new Rect(bpmRect.x + 34f, bpmRect.y + 4f, 52f, 28f),
                $"{beatPadBpm}", beatHardwareSmallLabelStyle);
            GUI.Label(new Rect(bpmRect.x + 34f, bpmRect.y + 24f, 52f, 14f),
                "BPM", beatHardwareSmallLabelStyle);
            if (GUI.Button(new Rect(bpmRect.x + 88f, bpmRect.y, 32f, 38f), "▶", beatHardwareSmallLabelStyle)
                && beatPadBpm < 200) { beatPadBpm += 5; beatBpms[beatIndex] = beatPadBpm; RebuildBeat(); }
        }
    }
}
