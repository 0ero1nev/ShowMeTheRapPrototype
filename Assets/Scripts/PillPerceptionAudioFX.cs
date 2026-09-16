using System;
using System.Collections.Generic;
using UnityEngine;

public enum PillAudioRole { Music, Beat, Vocal, Instrument, Song }

public enum PillAudioEvent
{
    None,
    PitchDip,
    Stutter,
    DelayBurst,
    StereoSplit,
    FilterSweep,
    BitcrushBurst
}

[Serializable]
public struct PillAudioSettings
{
    public float pitchDriftCents;
    public float delayMix;
    public float vocalSpaceMix;
    public float stereoDrift;
    public float filterAmount;
    public float stutterFrequency;
    public float bitcrushAmount;

    public static PillAudioSettings FromIntensity(float intensity)
    {
        intensity = Mathf.Clamp01(intensity);
        return new PillAudioSettings {
            // These full-strength values are deliberately bold. The filter
            // still applies a dose-aware wet blend, so conservative maxima
            // made a dose-one library preview sound effectively clean.
            pitchDriftCents = Mathf.Lerp(0f, 48f, intensity),
            delayMix = Mathf.Lerp(0f, .36f, intensity),
            vocalSpaceMix = Mathf.Lerp(0f, .50f, intensity),
            stereoDrift = Mathf.Lerp(0f, .22f, intensity),
            filterAmount = Mathf.Lerp(0f, .50f, intensity),
            stutterFrequency = intensity,
            bitcrushAmount = Mathf.Lerp(0f, .46f, intensity)
        };
    }
}

// One instance lives beside exactly one music AudioSource. OnAudioFilterRead
// receives a temporary playback buffer; the source AudioClip is never written.
[RequireComponent(typeof(AudioSource))]
public sealed class PillPerceptionAudioFilter : MonoBehaviour
{
    private const float TwoPi = 6.28318530718f;
    private PillAudioRole role;
    private int sampleRate = 48000;
    private float[] pitchHistory;
    private float[] delayHistory;
    private float[] stutterHistory;
    private float[] lowPassState;
    private int historyFrames;
    private int pitchWriteFrame;
    private int delayWriteFrame;
    private int stutterWriteFrame;
    private double pitchPhase;
    private float smoothedIntensity;

    private volatile float requestedIntensity;
    private volatile float requestedPitchCents;
    private volatile float requestedDelayMix;
    private volatile float requestedVocalSpaceMix;
    private volatile float requestedStereoPan;
    private volatile float requestedFilterAmount;
    private volatile float requestedBitcrushAmount;
    private volatile int requestedEventSerial;
    private volatile int requestedEventType;
    private volatile float requestedEventStrength;
    private volatile float requestedEventDuration;
    private volatile int requestedResetSerial;
    private volatile int requestedResetEventSerial;
    private volatile bool processingBypassed;

    private int observedEventSerial;
    private int observedResetSerial;
    private PillAudioEvent activeEvent;
    private int eventFramesTotal;
    private int eventFramesRemaining;
    private int stutterStartFrame;
    private int stutterLoopFrames;
    private int stutterCursor;
    private int crushHoldCounter;
    private float[] crushHeld;

    public PillAudioRole Role => role;

    public void Initialize(PillAudioRole value)
    {
        role = value;
        sampleRate = Mathf.Max(8000, AudioSettings.outputSampleRate);
    }

    public void SetParameters(float intensity, PillAudioSettings settings,
        float pitchCents, float stereoPan)
    {
        requestedIntensity = Mathf.Clamp01(intensity);
        requestedPitchCents = pitchCents;
        requestedDelayMix = Mathf.Clamp01(settings.delayMix);
        requestedVocalSpaceMix = Mathf.Clamp01(settings.vocalSpaceMix);
        requestedStereoPan = Mathf.Clamp(stereoPan, -.8f, .8f);
        requestedFilterAmount = Mathf.Clamp01(settings.filterAmount);
        requestedBitcrushAmount = Mathf.Clamp01(settings.bitcrushAmount);
    }

    public void Trigger(PillAudioEvent audioEvent, float strength,
        float duration, int serial)
    {
        requestedEventType = (int)audioEvent;
        requestedEventStrength = Mathf.Clamp01(strength);
        requestedEventDuration = Mathf.Max(.05f, duration);
        requestedEventSerial = serial;
    }

    public void ResetPerceptionState()
    {
        requestedIntensity = 0f;
        requestedPitchCents = 0f;
        requestedDelayMix = 0f;
        requestedVocalSpaceMix = 0f;
        requestedStereoPan = 0f;
        requestedFilterAmount = 0f;
        requestedBitcrushAmount = 0f;
        // Capture only the events that existed when the reset was requested.
        // A new audition can enqueue its opening event before the audio thread
        // receives another buffer; that newer event must survive the reset.
        requestedResetEventSerial = requestedEventSerial;
        requestedResetSerial++;
    }

    public void SetProcessingBypassed(bool bypassed)
    {
        processingBypassed = bypassed;
        if (bypassed) ResetPerceptionState();
    }

    private void OnAudioFilterRead(float[] data, int channels)
    {
        if (data == null || data.Length == 0 || channels <= 0) return;
        EnsureBuffers(channels);
        ResetPlaybackStateIfRequested();
        if (processingBypassed) return;
        BeginRequestedEvent();

        // Lift low doses onto a perceptual curve. Dose one reaches the mix
        // screen at roughly 0.3 intensity; multiplying every DSP stage by that
        // linear value made source auditions almost indistinguishable.
        var targetIntensity = (float)Math.Sqrt(Clamp01(requestedIntensity));
        var pitchScale = role == PillAudioRole.Vocal ? 1.35f :
            role == PillAudioRole.Beat ? .55f :
            role == PillAudioRole.Instrument ? .72f : 1f;
        var delayScale = role == PillAudioRole.Vocal ? 1.28f :
            role == PillAudioRole.Beat ? .72f : 1f;
        var stereoScale = role == PillAudioRole.Beat ? 1.28f :
            role == PillAudioRole.Vocal ? .86f : 1f;
        var filterScale = role == PillAudioRole.Beat ? 1.20f : .92f;
        var spaceScale = role == PillAudioRole.Vocal ? 1f :
            role == PillAudioRole.Beat ? .20f : .42f;
        var frames = data.Length / channels;
        var smoothing = 1f - (float)Math.Exp(-1.0 / (sampleRate * .055));

        for (var frame = 0; frame < frames; frame++)
        {
            smoothedIntensity += (targetIntensity - smoothedIntensity) * smoothing;
            var eventEnvelope = EventEnvelope();
            var pitchCents = requestedPitchCents * pitchScale;
            if (activeEvent == PillAudioEvent.PitchDip)
                pitchCents -= 58f * requestedEventStrength * eventEnvelope *
                              smoothedIntensity * pitchScale;

            const float pitchLfoHz = .18f;
            pitchPhase += TwoPi * pitchLfoHz / sampleRate;
            if (pitchPhase >= TwoPi) pitchPhase -= TwoPi;
            var pitchRatioDelta = pitchCents * .00057762265f;
            var pitchDepthSeconds = Math.Min(.0105,
                Math.Abs(pitchRatioDelta) / (TwoPi * pitchLfoHz));
            var pitchDelayFrames = sampleRate * (.012f +
                (float)Math.Sin(pitchPhase) * (float)pitchDepthSeconds *
                Math.Sign(pitchCents));

            var filterAmount = requestedFilterAmount * filterScale *
                               smoothedIntensity;
            if (activeEvent == PillAudioEvent.FilterSweep)
                filterAmount = Math.Min(1f, filterAmount +
                    .52f * requestedEventStrength * eventEnvelope *
                    smoothedIntensity);
            // The slow state needs an immediately audible darker tone. Vocal
            // settles around 5 kHz at full intensity; beats stay clearer.
            var minimumCutoff = role == PillAudioRole.Vocal ? 5200f :
                role == PillAudioRole.Beat ? 7800f : 6500f;
            var toneBlend = Math.Min(1f, smoothedIntensity * 1.35f +
                filterAmount * .35f);
            var cutoff = Lerp(19500f, minimumCutoff, toneBlend);
            var lowPassRetention = (float)Math.Exp(-TwoPi * cutoff / sampleRate);
            var delaySeconds = role == PillAudioRole.Vocal
                ? .18f + .17f * (.5f + .5f * (float)Math.Sin(pitchPhase * .37))
                : .055f + .075f * (.5f + .5f * (float)Math.Sin(pitchPhase * .37));
            var delayFrames = (int)(sampleRate * delaySeconds);
            var spaceWet = requestedVocalSpaceMix * spaceScale * smoothedIntensity;
            var delayWet = (requestedDelayMix * delayScale +
                spaceWet * .42f) * smoothedIntensity;
            var delayFeedback = .10f + spaceWet * .20f;
            if (activeEvent == PillAudioEvent.DelayBurst)
            {
                delayWet += .30f * requestedEventStrength * eventEnvelope *
                            smoothedIntensity * delayScale;
                delayFeedback += .22f * requestedEventStrength * eventEnvelope *
                                 smoothedIntensity;
            }
            delayWet = Math.Min(.68f, delayWet);

            var stereoPan = requestedStereoPan * stereoScale * smoothedIntensity;
            if (activeEvent == PillAudioEvent.StereoSplit)
                stereoPan += (float)Math.Sin(eventEnvelope * Math.PI) * .42f *
                             requestedEventStrength * smoothedIntensity * stereoScale;
            stereoPan = Math.Max(-.72f, Math.Min(.72f, stereoPan));
            var leftGain = stereoPan > 0f ? 1f - stereoPan * .65f : 1f;
            var rightGain = stereoPan < 0f ? 1f + stereoPan * .65f : 1f;

            for (var channel = 0; channel < channels; channel++)
            {
                var index = frame * channels + channel;
                var dry = data[index];
                pitchHistory[pitchWriteFrame * channels + channel] = dry;
                var pitched = ReadFractional(pitchHistory,
                    pitchWriteFrame - pitchDelayFrames, channel, channels);
                var chorusWet = (role == PillAudioRole.Vocal ? .72f :
                    role == PillAudioRole.Beat ? .48f : .55f) *
                    smoothedIntensity;
                var signal = Lerp(dry, pitched, chorusWet);

                stutterHistory[stutterWriteFrame * channels + channel] = signal;
                if (activeEvent == PillAudioEvent.Stutter &&
                    eventFramesRemaining > 0 && smoothedIntensity > .02f)
                {
                    var readFrame = WrapFrame(stutterStartFrame +
                                              stutterCursor % stutterLoopFrames);
                    var repeated = stutterHistory[readFrame * channels + channel];
                    var roleMix = role == PillAudioRole.Vocal ? 1f :
                        role == PillAudioRole.Beat ? .68f :
                        role == PillAudioRole.Instrument ? .76f : .84f;
                    signal = Lerp(signal, repeated, roleMix *
                        requestedEventStrength * eventEnvelope * smoothedIntensity);
                }

                var unfiltered = signal;
                lowPassState[channel] = signal * (1f - lowPassRetention) +
                                        lowPassState[channel] * lowPassRetention;
                signal = Lerp(unfiltered, lowPassState[channel], filterAmount);
                if (channels >= 2)
                {
                    if (channel % 2 == 0) signal *= leftGain;
                    else signal *= rightGain;
                }

                var delayReadFrame = WrapFrame(delayWriteFrame - delayFrames);
                var delayed = delayHistory[delayReadFrame * channels + channel];
                var tailA = delayHistory[WrapFrame(delayWriteFrame -
                    (int)(sampleRate * .23f)) * channels + channel];
                var tailB = delayHistory[WrapFrame(delayWriteFrame -
                    (int)(sampleRate * .37f)) * channels + channel];
                var longTail = tailA * .58f + tailB * .42f;
                delayHistory[delayWriteFrame * channels + channel] =
                    signal + delayed * delayFeedback + longTail * spaceWet * .12f;
                signal = Lerp(signal, delayed, delayWet);
                signal = Lerp(signal, signal * .78f + longTail * .48f,
                    spaceWet);

                if (activeEvent == PillAudioEvent.BitcrushBurst &&
                    eventFramesRemaining > 0)
                {
                    var amount = requestedBitcrushAmount * requestedEventStrength *
                                 eventEnvelope * smoothedIntensity;
                    var steps = Math.Max(18f, 180f - amount * 145f);
                    if (crushHoldCounter == 0)
                        crushHeld[channel] = (float)Math.Round(signal * steps) / steps;
                    signal = Lerp(signal, crushHeld[channel], amount);
                }
                data[index] = Math.Max(-1f, Math.Min(1f, signal));
            }

            pitchWriteFrame = WrapFrame(pitchWriteFrame + 1);
            delayWriteFrame = WrapFrame(delayWriteFrame + 1);
            stutterWriteFrame = WrapFrame(stutterWriteFrame + 1);
            if (activeEvent == PillAudioEvent.Stutter) stutterCursor++;
            crushHoldCounter = (crushHoldCounter + 1) % 3;
            if (eventFramesRemaining > 0) eventFramesRemaining--;
            if (eventFramesRemaining == 0) activeEvent = PillAudioEvent.None;
        }
    }

    private void EnsureBuffers(int channels)
    {
        var wantedFrames = Math.Max(2048, sampleRate * 2);
        if (pitchHistory != null && historyFrames == wantedFrames &&
            lowPassState.Length == channels) return;
        historyFrames = wantedFrames;
        pitchHistory = new float[historyFrames * channels];
        delayHistory = new float[historyFrames * channels];
        stutterHistory = new float[historyFrames * channels];
        lowPassState = new float[channels];
        crushHeld = new float[channels];
        pitchWriteFrame = delayWriteFrame = stutterWriteFrame = 0;
    }

    private void BeginRequestedEvent()
    {
        if (observedEventSerial == requestedEventSerial) return;
        observedEventSerial = requestedEventSerial;
        activeEvent = (PillAudioEvent)requestedEventType;
        eventFramesTotal = eventFramesRemaining = Math.Max(1,
            (int)(requestedEventDuration * sampleRate));
        if (activeEvent != PillAudioEvent.Stutter) return;
        stutterLoopFrames = Math.Max(1, (int)(sampleRate *
            Lerp(.14f, .055f, requestedEventStrength)));
        stutterStartFrame = WrapFrame(stutterWriteFrame - stutterLoopFrames);
        stutterCursor = 0;
    }

    private void ResetPlaybackStateIfRequested()
    {
        if (observedResetSerial == requestedResetSerial) return;
        observedResetSerial = requestedResetSerial;
        if (pitchHistory != null) Array.Clear(pitchHistory, 0, pitchHistory.Length);
        if (delayHistory != null) Array.Clear(delayHistory, 0, delayHistory.Length);
        if (stutterHistory != null) Array.Clear(stutterHistory, 0, stutterHistory.Length);
        if (lowPassState != null) Array.Clear(lowPassState, 0, lowPassState.Length);
        if (crushHeld != null) Array.Clear(crushHeld, 0, crushHeld.Length);
        pitchWriteFrame = delayWriteFrame = stutterWriteFrame = 0;
        pitchPhase = 0d;
        smoothedIntensity = 0f;
        activeEvent = PillAudioEvent.None;
        eventFramesTotal = eventFramesRemaining = 0;
        observedEventSerial = Math.Max(observedEventSerial,
            requestedResetEventSerial);
    }

    private float EventEnvelope()
    {
        if (eventFramesRemaining <= 0 || eventFramesTotal <= 0) return 0f;
        var progress = 1f - eventFramesRemaining / (float)eventFramesTotal;
        var attack = Clamp01(progress / .12f);
        var release = Clamp01((1f - progress) / .18f);
        return attack * release;
    }

    private float ReadFractional(float[] buffer, float framePosition,
        int channel, int channels)
    {
        var lower = (int)Math.Floor(framePosition);
        var fraction = framePosition - lower;
        var a = buffer[WrapFrame(lower) * channels + channel];
        var b = buffer[WrapFrame(lower + 1) * channels + channel];
        return Lerp(a, b, fraction);
    }

    private int WrapFrame(int frame)
    {
        frame %= historyFrames;
        return frame < 0 ? frame + historyFrames : frame;
    }

    private static float Clamp01(float value)
        => Math.Max(0f, Math.Min(1f, value));

    private static float Lerp(float a, float b, float t)
        => a + (b - a) * t;
}

public sealed class PillAudioFXController
{
    private sealed class Binding
    {
        public AudioSource source;
        public PillPerceptionAudioFilter filter;
        public bool wasPlaying;
    }

    private readonly List<Binding> bindings = new List<Binding>();
    private readonly System.Random random = new System.Random();
    private float intensity;
    private float nextEventAt;
    private float eventBusyUntil;
    private bool releasing;
    private bool sessionActive;
    private float releaseEndsAt;
    private bool debugOverride;
    private bool debugActive;
    private float debugIntensity = .75f;
    private PillAudioSettings debugSettings = PillAudioSettings.FromIntensity(.75f);
    private int eventSerial;
    private bool cleanStateApplied = true;

    public float Intensity => intensity;
    public int BindingCount => bindings.Count;

    public void Register(AudioSource source, PillAudioRole role)
    {
        if (source == null) return;
        for (var i = 0; i < bindings.Count; i++)
            if (bindings[i].source == source) return;
        var filter = source.GetComponent<PillPerceptionAudioFilter>();
        if (filter == null) filter = source.gameObject.AddComponent<PillPerceptionAudioFilter>();
        filter.Initialize(role);
        bindings.Add(new Binding {
            source = source,
            filter = filter
        });
        cleanStateApplied = false;
    }

    public void BeginSession()
    {
        releasing = false;
        sessionActive = true;
        cleanStateApplied = false;
        ScheduleNextEvent();
    }

    public void BeginRecovery(float seconds)
    {
        releasing = true;
        sessionActive = false;
        releaseEndsAt = Time.unscaledTime + Mathf.Clamp(seconds, .5f, 1.5f);
        eventBusyUntil = releaseEndsAt;
        cleanStateApplied = false;
    }

    public void PrepareAudition(AudioSource source, PillAudioRole role,
        float targetIntensity, PillAudioEvent openingEvent)
    {
        if (source == null) return;
        Binding target = null;
        for (var index = 0; index < bindings.Count; index++)
            if (bindings[index].source == source)
            {
                target = bindings[index];
                break;
            }
        if (target == null)
        {
            Register(source, role);
            target = bindings[bindings.Count - 1];
        }
        target.filter.Initialize(role);
        releasing = false;
        if (debugOverride)
            targetIntensity = debugActive ? debugIntensity : 0f;
        sessionActive = targetIntensity > 0f;
        cleanStateApplied = false;
        intensity = Mathf.Clamp01(targetIntensity);

        var settings = debugOverride
            ? debugSettings : PillAudioSettings.FromIntensity(1f);
        var now = Time.unscaledTime;
        var pitch = Mathf.Sin(now * .31f) * settings.pitchDriftCents +
                    Mathf.Sin(now * .117f + 1.7f) *
                    settings.pitchDriftCents * .35f;
        var pan = Mathf.Sin(now * .43f + .8f) * settings.stereoDrift;
        settings.filterAmount *= .58f + .42f *
            (.5f + .5f * Mathf.Sin(now * .23f + 2.1f));
        settings.delayMix *= .78f + .22f *
            (.5f + .5f * Mathf.Sin(now * .19f));
        ApplyParameters(settings, pitch, pan, now);

        // The caller invokes Play immediately after this method. Marking this
        // binding avoids replacing the deterministic opening mutation with a
        // second random event on the following Update tick.
        target.wasPlaying = true;
        if (intensity > .04f && openingEvent != PillAudioEvent.None)
            Trigger(target, openingEvent);
        ScheduleNextEvent();
    }

    public void SetPrintedAudition(AudioSource source, bool printed)
    {
        if (source == null) return;
        for (var index = 0; index < bindings.Count; index++)
        {
            var binding = bindings[index];
            if (binding.source != source || binding.filter == null) continue;
            binding.filter.SetProcessingBypassed(printed);
            binding.wasPlaying = printed;
            return;
        }
    }

    public void UpdateEffect(bool active, float targetIntensity)
    {
        // Settings describe the full-strength character. The wet/dry blend is
        // applied once inside each filter through `intensity`; generating
        // settings from intensity here as well made the effect intensity².
        var settings = PillAudioSettings.FromIntensity(1f);
        if (debugOverride)
        {
            active = debugActive;
            targetIntensity = debugActive ? debugIntensity : 0f;
            settings = debugSettings;
            releasing = false;
        }
        else if (releasing)
        {
            active = false;
            targetIntensity = 0f;
            if (Time.unscaledTime >= releaseEndsAt)
            {
                releasing = false;
                intensity = 0f;
                ForceCleanPlayback();
            }
        }

        if (!active && !releasing)
        {
            sessionActive = false;
            intensity = 0f;
            if (!cleanStateApplied) ForceCleanPlayback();
            return;
        }
        cleanStateApplied = false;

        if (active && !sessionActive)
        {
            sessionActive = true;
            ScheduleNextEvent();
        }
        // Auditions are short, so reach the perceptible wet level quickly.
        var speed = active ? 1.8f : 1.1f;
        intensity = Mathf.MoveTowards(intensity,
            Mathf.Clamp01(targetIntensity), Time.unscaledDeltaTime * speed);
        if (!debugOverride) settings = PillAudioSettings.FromIntensity(1f);

        var now = Time.unscaledTime;
        var pitch = Mathf.Sin(now * .31f) * settings.pitchDriftCents +
                    Mathf.Sin(now * .117f + 1.7f) * settings.pitchDriftCents * .35f;
        var pan = Mathf.Sin(now * .43f + .8f) * settings.stereoDrift;
        settings.filterAmount *= .58f + .42f *
            (.5f + .5f * Mathf.Sin(now * .23f + 2.1f));
        settings.delayMix *= .78f + .22f *
            (.5f + .5f * Mathf.Sin(now * .19f));
        ApplyParameters(settings, pitch, pan, now);

        if (intensity <= .04f || now < eventBusyUntil) return;
        var musicPlaying = PollMusicPlayback(out var playbackStarted);
        if (!musicPlaying)
        {
            if (now >= nextEventAt) ScheduleNextEvent();
            return;
        }
        // A short library preview may finish before the ambient scheduler.
        // Give every newly started music source one unmistakable mutation.
        if (playbackStarted)
        {
            var openingEvents = new[] {
                PillAudioEvent.PitchDip,
                PillAudioEvent.Stutter,
                PillAudioEvent.DelayBurst,
                PillAudioEvent.StereoSplit,
                PillAudioEvent.FilterSweep,
                PillAudioEvent.BitcrushBurst
            };
            Trigger(openingEvents[random.Next(openingEvents.Length)]);
            ScheduleNextEvent();
            return;
        }
        if (now < nextEventAt) return;
        var audioEvent = RollAmbientEvent();
        Trigger(audioEvent);
        ScheduleNextEvent();
    }

    public void ConfigureDebug(bool enabled, bool active, float value,
        PillAudioSettings settings)
    {
        debugOverride = enabled;
        debugActive = active;
        debugIntensity = Mathf.Clamp01(value);
        debugSettings = settings;
        if (enabled && active && nextEventAt <= Time.unscaledTime)
            ScheduleNextEvent();
    }

    public void Trigger(PillAudioEvent audioEvent)
    {
        // Tape Stop belongs to DrugSongPostProcessor. Never create it by
        // changing AudioSource.pitch during a playback session.
        if (audioEvent == PillAudioEvent.None) return;
        var strength = Mathf.Lerp(.66f, 1f, Mathf.Clamp01(intensity));
        var duration = EventDuration(audioEvent);
        eventSerial++;
        for (var i = bindings.Count - 1; i >= 0; i--)
        {
            var binding = bindings[i];
            if (binding.source == null || binding.filter == null)
            {
                bindings.RemoveAt(i);
                continue;
            }
            binding.filter.Trigger(audioEvent, strength, duration, eventSerial);
        }
        eventBusyUntil = Time.unscaledTime + duration + .35f;
    }

    private void Trigger(Binding binding, PillAudioEvent audioEvent)
    {
        if (binding == null || binding.source == null ||
            binding.filter == null || audioEvent == PillAudioEvent.None) return;
        var strength = Mathf.Lerp(.66f, 1f, Mathf.Clamp01(intensity));
        var duration = EventDuration(audioEvent);
        eventSerial++;
        binding.filter.Trigger(audioEvent, strength, duration, eventSerial);
        eventBusyUntil = Time.unscaledTime + duration + .35f;
    }

    private void ApplyParameters(PillAudioSettings settings, float pitch,
        float pan, float now)
    {
        for (var i = bindings.Count - 1; i >= 0; i--)
        {
            var binding = bindings[i];
            if (binding.source == null || binding.filter == null)
            {
                bindings.RemoveAt(i);
                continue;
            }
            binding.filter.SetParameters(intensity, settings, pitch, pan);
        }
    }

    private void ForceCleanPlayback()
    {
        for (var i = bindings.Count - 1; i >= 0; i--)
        {
            var binding = bindings[i];
            if (binding.source == null || binding.filter == null)
            {
                bindings.RemoveAt(i);
                continue;
            }
            binding.wasPlaying = binding.source.isPlaying;
            binding.filter.ResetPerceptionState();
        }
        cleanStateApplied = true;
    }

    private bool PollMusicPlayback(out bool playbackStarted)
    {
        var anyPlaying = false;
        playbackStarted = false;
        for (var i = 0; i < bindings.Count; i++)
        {
            var binding = bindings[i];
            var playing = binding.source != null && binding.source.isPlaying;
            if (playing && !binding.wasPlaying) playbackStarted = true;
            binding.wasPlaying = playing;
            anyPlaying |= playing;
        }
        return anyPlaying;
    }

    private void ScheduleNextEvent()
    {
        var frequency = debugOverride ? debugSettings.stutterFrequency : intensity;
        var minimum = Mathf.Lerp(6f, 2f, Mathf.Clamp01(frequency));
        const float maximum = 6f;
        nextEventAt = Time.unscaledTime + Mathf.Lerp(minimum, maximum,
            (float)random.NextDouble());
    }

    private PillAudioEvent RollAmbientEvent()
    {
        var roll = random.NextDouble();
        if (roll < .14) return PillAudioEvent.Stutter;
        if (roll < .44) return PillAudioEvent.PitchDip;
        if (roll < .69) return PillAudioEvent.DelayBurst;
        if (roll < .90) return PillAudioEvent.FilterSweep;
        return PillAudioEvent.StereoSplit;
    }

    private static float EventDuration(PillAudioEvent audioEvent)
    {
        switch (audioEvent)
        {
            case PillAudioEvent.PitchDip: return .44f;
            case PillAudioEvent.Stutter: return .36f;
            case PillAudioEvent.DelayBurst: return .82f;
            case PillAudioEvent.StereoSplit: return .56f;
            case PillAudioEvent.FilterSweep: return .78f;
            case PillAudioEvent.BitcrushBurst: return .16f;
            default: return .25f;
        }
    }
}
