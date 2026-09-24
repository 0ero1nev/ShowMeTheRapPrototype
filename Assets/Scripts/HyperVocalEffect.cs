using System;
using UnityEngine;

public enum HyperVocalDebugPreset
{
    PitchOnly,
    FormantOnly,
    HardTuneOnly,
    TextureOnly,
    CenterOnly,
    CenterTexture,
    CenterWidth,
    FullV3,
    PlasticChild
}

public enum HyperVocalTextureDebugStage
{
    Raw,
    CompressionOnly,
    CompressionSaturation,
    CompressionSaturationSoftClip,
    FullNewTexture,
    OldTexture
}

[Serializable]
public sealed class VoiceFxRenderSettings
{
    public bool enabled;
    public float correctionMacro;
    public float textureMacro;
    public float spaceMacro;
    public float voiceMacro;

    // Keep the resolved legacy controls with every render. They are not
    // player-facing, but preserve an upgrade path for a future Advanced FX UI.
    public float tuneStrength;
    public float pitchSemitones;
    public float formantSemitones;
    public float crush;
    public float width;

    public VoiceFxRenderSettings Clone() => new VoiceFxRenderSettings
    {
        enabled = enabled,
        correctionMacro = correctionMacro,
        textureMacro = textureMacro,
        spaceMacro = spaceMacro,
        voiceMacro = voiceMacro,
        tuneStrength = tuneStrength,
        pitchSemitones = pitchSemitones,
        formantSemitones = formantSemitones,
        crush = crush,
        width = width
    };
}

/// <summary>Local Plastic Child / Digicore vocal insert. Setup owns all buffers;
/// ProcessAudio performs no managed allocation. Pitch correction consumes a
/// YIN curve and uses short-window overlap/add resynthesis.</summary>
public sealed class HyperVocalEffect
{
    public struct StageBypass
    {
        public bool gate, pitchCorrection, pitch, formant, correctiveEq,
            compressor, brightEq, saturation, clipper, bitCrusher, doubler,
            shortDelay, deEsser, limiter;
    }

    public struct Parameters
    {
        public float tuneStrength, retuneMs, pitch, formant, drive,
            saturationWet, clip, clipWet, doublerWet, nasalDb, presenceDb,
            edgeDb, shelfDb,
            delayMix, chorusWet, spectralTiltDb, compressionAmount,
            transformedWet, gritWet, noiseTexture;
        public int bits, downsample;
        public TextureParameters textureParameters;
        public static Parameters At(float amount) =>
            ForControls(amount, amount, amount, amount);

        public static Parameters ForControls(float tune, float voice,
            float crush, float width)
        {
            tune = Mathf.Clamp01(tune); voice = Mathf.Clamp01(voice);
            crush = Mathf.Clamp01(crush); width = Mathf.Clamp01(width);
            return Build(tune, ChildMap(voice, false),
                ChildMap(voice, true), crush, width,
                Mathf.Clamp01(voice / .85f), voice > .001f);
        }

        /// <summary>Builds the general voice-mod chain from signed pitch and
        /// formant shifts. Negative values create deeper/larger voices while
        /// positive values create brighter/smaller voices.</summary>
        public static Parameters ForVoiceControls(float tune,
            float pitchSemitones, float formantSemitones, float crush,
            float width)
        {
            tune = Mathf.Clamp01(tune);
            pitchSemitones = Mathf.Clamp(pitchSemitones,
                MinimumPitchSemitones, MaximumPitchSemitones);
            formantSemitones = Mathf.Clamp(formantSemitones,
                MinimumFormantSemitones, MaximumFormantSemitones);
            crush = Mathf.Clamp01(crush); width = Mathf.Clamp01(width);
            var tone = Mathf.Clamp01(Mathf.Max(
                Mathf.Abs(pitchSemitones) / 2.55f,
                Mathf.Abs(formantSemitones) / 4.25f));
            var transformsCenter = tune > .001f ||
                Mathf.Abs(pitchSemitones) > .001f ||
                Mathf.Abs(formantSemitones) > .001f;
            var parameters = Build(tune, pitchSemitones,
                formantSemitones, crush, width, tone, transformsCenter);
            if (formantSemitones < -.001f)
            {
                // A lowered formant should feel broader and darker rather
                // than inheriting the child preset's presence lift.
                parameters.nasalDb = -.5f * tone;
                parameters.presenceDb = -.75f * tone;
                parameters.edgeDb = -.75f * tone;
                parameters.shelfDb = -1.5f * tone;
            }
            return parameters;
        }

        public static Parameters ForMacros(float correction, float texture,
            float space, float voice = DefaultVoiceMacro)
        {
            correction = Mathf.Clamp01(correction);
            texture = Mathf.Clamp01(texture);
            space = Mathf.Clamp01(space);
            voice = Mathf.Clamp01(voice);
            var correctionStrength = Piecewise(correction,
                0f, 0f, .5f, .55f, 1f, 1f);
            VoiceMacroShifts(voice, out var pitchSemitones,
                out var formantSemitones);
            var tone = Mathf.Clamp01(Mathf.Max(
                Mathf.Abs(pitchSemitones) / 4f,
                Mathf.Abs(formantSemitones) / 7f));
            var parameters = Build(correctionStrength, pitchSemitones,
                formantSemitones, texture, space, tone,
                correction > .001f || texture > .001f || tone > .001f);
            parameters.textureParameters = GetTextureParameters(texture);
            parameters.retuneMs = Piecewise(correction,
                0f, 58f, .5f, 25f, 1f, 5f);
            // Keep these legacy fields useful to diagnostics and saved
            // snapshots. The player path consumes textureParameters below.
            parameters.drive = parameters.textureParameters.saturationDrive;
            parameters.saturationWet = parameters.textureParameters.saturationMix;
            parameters.gritWet = parameters.textureParameters.noiseMix;
            parameters.noiseTexture = parameters.textureParameters.noiseMix;
            parameters.compressionAmount = Mathf.InverseLerp(1f, 5.6f,
                parameters.textureParameters.compressorRatio);
            parameters.clipWet = parameters.textureParameters.softClipMix;
            parameters.clip = 1f;
            parameters.shelfDb = parameters.textureParameters.highRollOffDb;
            parameters.presenceDb = parameters.textureParameters.presenceGainDb;
            parameters.edgeDb = parameters.textureParameters.edgeGainDb;
            parameters.bits = 12;
            parameters.downsample = 1;
            var widthShape = Piecewise(space,
                0f, 0f, .2f, .05f, .5f, .35f, .7f, .65f,
                .85f, .88f, 1f, 1f);
            parameters.doublerWet = widthShape * .12f;
            parameters.chorusWet = Piecewise(space,
                0f, 0f, .25f, 0f, .5f, .012f, .7f, .024f,
                .85f, .036f, 1f, .05f);
            parameters.delayMix = 0f;
            return parameters;
        }

        private static float Piecewise(float value, params float[] points)
        {
            value = Mathf.Clamp01(value);
            for (var index = 0; index < points.Length - 2; index += 2)
                if (value <= points[index + 2])
                    return Mathf.Lerp(points[index + 1], points[index + 3],
                        Mathf.InverseLerp(points[index], points[index + 2], value));
            return points[points.Length - 1];
        }

        private static Parameters Build(float tune, float pitchSemitones,
            float formantSemitones, float crush, float width, float tone,
            bool transformsCenter)
        {
            var texture = Mathf.Clamp01(crush / .55f);
            var extraTexture = Mathf.InverseLerp(.55f, 1f, crush);
            return new Parameters
            {
                tuneStrength = tune,
                retuneMs = Mathf.Lerp(35f, 5f, tune),
                pitch = pitchSemitones,
                formant = formantSemitones,
                spectralTiltDb = 0f,
                transformedWet = transformsCenter ? 1f : 0f,
                drive = Mathf.Lerp(1f, 1.5f, texture) + extraTexture * .5f,
                saturationWet = Mathf.Lerp(0f, .15f, texture) +
                    extraTexture * .15f,
                clip = Mathf.Lerp(1f, .65f, texture) - extraTexture * .05f,
                clipWet = Mathf.Lerp(0f, .10f, texture) +
                    extraTexture * .15f,
                compressionAmount = texture,
                doublerWet = width * .05f,
                chorusWet = 0f,
                delayMix = 0f,
                nasalDb = 1f * tone,
                presenceDb = .5f * tone,
                edgeDb = -1.5f * tone,
                shelfDb = .5f * tone,
                bits = 16, downsample = 1
            };
        }

        private static float ChildMap(float amount, bool formant)
        {
            var stops = ChildStops;
            var values = formant ? ChildFormant : ChildPitch;
            var segment = 0;
            while (segment < stops.Length - 2 && amount > stops[segment + 1])
                segment++;
            return Mathf.Lerp(values[segment], values[segment + 1],
                Mathf.InverseLerp(stops[segment], stops[segment + 1], amount));
        }
    }

    public struct TextureParameters
    {
        public float preGainDb;
        public float compressorThresholdDb;
        public float compressorRatio;
        public float compressorAttackMs;
        public float compressorReleaseMs;
        public float compressorMakeupDb;
        public float saturationDrive;
        public float saturationMix;
        public float positiveSoftClipDrive;
        public float negativeSoftClipDrive;
        public float softClipMix;
        public float parallelDirtyMix;
        public float dirtyDrive;
        public float lowMidGainDb;
        public float presenceGainDb;
        public float edgeGainDb;
        public float highRollOffDb;
        public float noiseMix;
        public float bitCrushMix;
        public float outputCompensationDb;
    }

    private static readonly float[] TextureStops =
        { 0f, .20f, .30f, .45f, .50f, .65f, .70f, .75f, .85f, .90f, 1f };
    private static readonly float[] TexturePreGainDb =
        { 0f, 0f, 1.2f, 3f, 4f, 6.5f, 7.3f, 8f, 9.5f, 10f, 12f };
    private static readonly float[] TextureThresholdDb =
        { -6f, -12f, -15f, -18f, -18.5f, -20f, -20.5f, -21f, -22f, -22.5f, -24f };
    private static readonly float[] TextureRatio =
        { 1f, 1.2f, 1.7f, 2.5f, 2.8f, 3.8f, 4.1f, 4.4f, 4.8f, 5f, 5.6f };
    private static readonly float[] TextureAttackMs =
        { 20f, 20f, 20f, 19f, 18f, 16f, 15.5f, 15f, 14f, 13.5f, 12f };
    private static readonly float[] TextureReleaseMs =
        { 100f, 100f, 100f, 100f, 98f, 94f, 92f, 90f, 86f, 84f, 80f };
    private static readonly float[] TextureMakeupDb =
        { 0f, 0f, .2f, .7f, .9f, 1.35f, 1.5f, 1.65f, 1.9f, 2.05f, 2.35f };
    private static readonly float[] TextureSaturationDrive =
        { 1f, 1.05f, 1.2f, 1.55f, 1.7f, 2.1f, 2.25f, 2.4f, 2.6f, 2.7f, 2.9f };
    private static readonly float[] TextureSaturationMix =
        { 0f, .02f, .08f, .20f, .25f, .42f, .48f, .55f, .68f, .72f, .82f };
    private static readonly float[] TexturePositiveClipDrive =
        { 1f, 1f, 1f, 1.20f, 1.30f, 1.65f, 1.80f, 2f, 2.35f, 2.50f, 2.90f };
    private static readonly float[] TextureNegativeClipDrive =
        { 1f, 1f, 1f, 1.10f, 1.15f, 1.40f, 1.50f, 1.60f, 1.85f, 1.95f, 2.27f };
    private static readonly float[] TextureSoftClipMix =
        { 0f, 0f, 0f, .06f, .10f, .20f, .25f, .32f, .45f, .50f, .62f };
    private static readonly float[] TextureParallelMix =
        { 0f, .02f, .04f, .08f, .10f, .15f, .18f, .207f, .26f, .287f, .34f };
    private static readonly float[] TextureDirtyDrive =
        { 1f, 1.3f, 2f, 2.65f, 3f, 4f, 4.5f, 5f, 6f, 6.35f, 7f };
    private static readonly float[] TextureLowMidDb =
        { 0f, 0f, -.2f, -.5f, -.7f, -1f, -1.15f, -1.3f, -1.55f, -1.65f, -1.8f };
    private static readonly float[] TexturePresenceDb =
        { 0f, 0f, .5f, 1f, 1.2f, 1.6f, 1.8f, 2f, 2.2f, 2.3f, 2.5f };
    private static readonly float[] TextureEdgeDb =
        { 0f, 0f, .1f, .25f, .35f, .55f, .65f, .72f, .85f, .90f, 1f };
    private static readonly float[] TextureHighRolloffDb =
        { 0f, 0f, 0f, 0f, 0f, -.1f, -.15f, -.25f, -.45f, -.55f, -.9f };
    private static readonly float[] TextureNoiseMix =
        { 0f, 0f, 0f, 0f, 0f, .001f, .002f, .003f, .007f, .012f, .03f };
    private static readonly float[] TextureBitCrushMix =
        { 0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f, .005f };
    private static readonly float[] TextureOutputCompensationDb =
        { 0f, 0f, -.3f, -.8f, -1f, -1.6f, -1.8f, -2f, -2.5f, -2.8f, -3.5f };

    public static TextureParameters GetTextureParameters(float texture)
    {
        texture = Mathf.Clamp01(texture);
        return new TextureParameters
        {
            preGainDb = TextureCurve(texture, TexturePreGainDb),
            compressorThresholdDb = TextureCurve(texture, TextureThresholdDb),
            compressorRatio = TextureCurve(texture, TextureRatio),
            compressorAttackMs = TextureCurve(texture, TextureAttackMs),
            compressorReleaseMs = TextureCurve(texture, TextureReleaseMs),
            compressorMakeupDb = TextureCurve(texture, TextureMakeupDb),
            saturationDrive = TextureCurve(texture, TextureSaturationDrive),
            saturationMix = TextureCurve(texture, TextureSaturationMix),
            positiveSoftClipDrive = TextureCurve(texture, TexturePositiveClipDrive),
            negativeSoftClipDrive = TextureCurve(texture, TextureNegativeClipDrive),
            softClipMix = TextureCurve(texture, TextureSoftClipMix),
            parallelDirtyMix = TextureCurve(texture, TextureParallelMix),
            dirtyDrive = TextureCurve(texture, TextureDirtyDrive),
            lowMidGainDb = TextureCurve(texture, TextureLowMidDb),
            presenceGainDb = TextureCurve(texture, TexturePresenceDb),
            edgeGainDb = TextureCurve(texture, TextureEdgeDb),
            highRollOffDb = TextureCurve(texture, TextureHighRolloffDb),
            noiseMix = TextureCurve(texture, TextureNoiseMix),
            bitCrushMix = TextureCurve(texture, TextureBitCrushMix),
            outputCompensationDb = TextureCurve(texture,
                TextureOutputCompensationDb)
        };
    }

    private static float TextureCurve(float value, float[] values)
    {
        var segment = 0;
        while (segment < TextureStops.Length - 2 &&
               value > TextureStops[segment + 1]) segment++;
        var amount = Mathf.InverseLerp(TextureStops[segment],
            TextureStops[segment + 1], value);
        amount = amount * amount * (3f - 2f * amount);
        return Mathf.Lerp(values[segment], values[segment + 1], amount);
    }

    public static void VoiceMacroShifts(float voice, out float pitchSemitones,
        out float formantSemitones)
    {
        var signed = Mathf.Clamp((Mathf.Clamp01(voice) - .5f) * 2f, -1f, 1f);
        var direction = Mathf.Sign(signed);
        var distance = Mathf.Abs(signed);
        if (distance <= .04f)
        {
            pitchSemitones = 0f;
            formantSemitones = 0f;
            return;
        }
        // A small center detent makes 50 reliably transparent. The shaped
        // curve reaches the old Child=.8 neighborhood around Voice=80 while
        // reserving stronger but still musical transforms for both endpoints.
        var shaped = Mathf.Pow(Mathf.InverseLerp(.04f, 1f, distance), 1.08f) *
                     direction;
        pitchSemitones = shaped >= 0f
            ? shaped * MaximumChildPitchSemitones
            : -Mathf.Abs(shaped) * Mathf.Abs(MaximumDeepPitchSemitones);
        formantSemitones = shaped >= 0f
            ? shaped * MaximumChildFormantSemitones
            : -Mathf.Abs(shaped) * Mathf.Abs(MaximumDeepFormantSemitones);
    }

    public const string PresetName = "Plastic Child — Signalsmith";
    public const float DefaultSmoothingSeconds = .05f;
    public const float DefaultTune = 0f;
    public const float DefaultChild = .8f;
    public const float DefaultPitchSemitones = 2.4f;
    public const float DefaultFormantSemitones = 4f;
    public const float MinimumPitchSemitones = -12f;
    public const float MaximumPitchSemitones = 12f;
    public const float MinimumFormantSemitones = -12f;
    public const float MaximumFormantSemitones = 12f;
    public const float DefaultCrush = 0f;
    public const float DefaultWidth = 0f;
    public const float DefaultCorrectionMacro = .65f;
    public const float DefaultTextureMacro = .58f;
    public const float DefaultSpaceMacro = .70f;
    public const float DefaultVoiceMacro = .50f;
    public const float MaximumChildPitchSemitones = 4f;
    public const float MaximumChildFormantSemitones = 7f;
    public const float MaximumDeepPitchSemitones = -5f;
    public const float MaximumDeepFormantSemitones = -7f;
    private static readonly float[] ChildStops =
        { 0f, .25f, .5f, .75f, .8f, .85f, 1f };
    private static readonly float[] ChildPitch =
        { 0f, .5f, 1.5f, 2.25f, 2.4f, 2.7f, 3.5f };
    // Signalsmith formant values are true semitones. The approved clean
    // production point is CHILD .8 = Pitch +2.4 / Formant +4.
    private static readonly float[] ChildFormant =
        { 0f, 1.5f, 3f, 3.75f, 4f, 4.5f, 7f };
    private static readonly int[] MajorScale = { 0, 2, 4, 5, 7, 9, 11 };
    private static readonly int[] MinorScale = { 0, 2, 3, 5, 7, 8, 10 };

    private readonly int sampleRate, channels, maximumFrames;
    private readonly float[] source, tuned, olaWeight, signalsmithOutput,
        doublerDelay, chorusDelay, echoDelay;
    private readonly float[] envelope, envelopeB, hpX, hpY,
        hpX2, hpY2, hpX3, hpY3,
        low250, low300, low650, low1200, nasalLow, nasalHigh, presenceLow,
        presenceHigh, edgeLow, edgeHigh, shelfLow, distortionLow,
        distortionHpX, distortionHpY, deEssLow, deEssEnvelope,
        dynamicLow4500, dynamicLow7000, dynamicEnvelope, expanderEnvelope,
        delayLow, delayHpX, delayHpY, held, limiterEnvelope,
        makeupLimiterEnvelope, gritEnvelope, gritLow, gritNoiseHigh,
        gritNoiseLow;
    private float[] pitchTimes = Array.Empty<float>();
    private float[] pitchHz = Array.Empty<float>();
    private float[] pitchConfidence = Array.Empty<float>();
    private int doublerWrite, chorusWrite, echoWrite, crushPhase, keyPitchClass;
    private float currentTune, currentPitchSemitones,
        currentFormantSemitones, currentCrush, currentWidth;
    private float targetTune, targetPitchSemitones,
        targetFormantSemitones, targetCrush, targetWidth;
    private bool chromatic = true, minorScale = true;
    private bool macroMode;
    private HyperVocalTextureDebugStage textureDebugStage =
        HyperVocalTextureDebugStage.FullNewTexture;
    private bool textureDebugComparison;
    private float targetCorrectionMacro, targetTextureMacro, targetSpaceMacro,
        targetVoiceMacro = DefaultVoiceMacro;
    private float currentCorrectionMacro, currentTextureMacro, currentSpaceMacro,
        currentVoiceMacro = DefaultVoiceMacro;
    private uint gritNoiseState = 0x6D2B79F5u;
    private bool useDebugParameters;
    private Parameters debugParameters;
    private float formantBaseHz = 175f;
    private bool signalsmithCompensatePitch = true;
    private bool signalsmithUseDefaultFormantBase;
    private float signalsmithOutputGain = 1f;
    private bool loudnessCompensationEnabled;
    private bool makeupGainInitialized;
    private float currentMakeupGain = 1f;

    public bool Enabled { get; private set; } = true;
    public StageBypass Bypass;
    public float PresenceFrequency { get; set; } = 3500f;
    public float NasalFrequency { get; set; } = 1700f;
    public float HighShelfFrequency { get; set; } = 8000f;
    public float LastPitchShiftSemitones { get; private set; }
    public float LastFormantShiftSemitones { get; private set; }
    public float LastFormantRatio { get; private set; } = 1f;
    public int FormantInvocationCount { get; private set; }
    public bool PitchProcessorFormantPreserve => signalsmithCompensatePitch;
    public bool SignalsmithCompensatePitch => signalsmithCompensatePitch;
    public float LastFormantBaseHz { get; private set; } = 175f;
    public int LastSignalsmithResultCode { get; private set; }
    public float LastMakeupGainDb { get; private set; }
    public SignalsmithStretchProcessor.Diagnostics LastSignalsmithDiagnostics
        { get; private set; }

    public HyperVocalEffect(int sampleRate, int channels, int maximumSamples)
    {
        this.sampleRate = Mathf.Max(8000, sampleRate);
        this.channels = Mathf.Clamp(channels, 1, 2);
        maximumFrames = Mathf.Max(1, maximumSamples / this.channels);
        source = new float[Mathf.Max(1, maximumSamples)];
        tuned = new float[source.Length]; olaWeight = new float[maximumFrames];
        signalsmithOutput = new float[source.Length];
        doublerDelay = new float[Mathf.CeilToInt(this.sampleRate * .025f) * this.channels];
        chorusDelay = new float[Mathf.CeilToInt(this.sampleRate * .018f) * this.channels];
        echoDelay = new float[Mathf.CeilToInt(this.sampleRate * .085f) * this.channels];
        envelope = State(); envelopeB = State();
        hpX = State(); hpY = State(); low250 = State(); low300 = State();
        hpX2 = State(); hpY2 = State(); hpX3 = State(); hpY3 = State();
        low650 = State(); low1200 = State(); nasalLow = State();
        nasalHigh = State(); presenceLow = State(); presenceHigh = State();
        edgeLow = State(); edgeHigh = State(); shelfLow = State();
        distortionLow = State(); distortionHpX = State(); distortionHpY = State();
        deEssLow = State();
        deEssEnvelope = State(); dynamicLow4500 = State();
        dynamicLow7000 = State(); dynamicEnvelope = State();
        expanderEnvelope = State(); delayLow = State(); delayHpX = State();
        delayHpY = State(); held = State();
        limiterEnvelope = State(); makeupLimiterEnvelope = State();
        gritEnvelope = State(); gritLow = State();
        gritNoiseHigh = State(); gritNoiseLow = State();
    }

    private float[] State() => new float[channels];
    public void SetEnabled(bool value) => Enabled = value;
    public void SetAmount(float value)
    {
        value = Mathf.Clamp01(value);
        SetControls(value, value, value, value);
    }
    public void SetControls(float tune, float voice, float crush, float width)
    {
        macroMode = false;
        var child = Parameters.ForControls(tune, voice, crush, width);
        SetVoiceControls(tune, child.pitch, child.formant, crush, width);
    }

    public void SetVoiceControls(float tune, float pitchSemitones,
        float formantSemitones, float crush, float width)
    {
        macroMode = false;
        useDebugParameters = false;
        textureDebugComparison = false;
        // Current clean production path leaves Formant Base on Signalsmith's
        // default estimator.  We do not push detector values per frame/block.
        signalsmithUseDefaultFormantBase = true;
        // Signalsmith can produce a small number of inter-sample overs even
        // without saturation.  Keep 6 dB of clean headroom before all later
        // stages; this does not change Pitch or Formant.
        signalsmithOutputGain = DbGain(-6f);
        signalsmithCompensatePitch = true;
        loudnessCompensationEnabled = true;
        targetTune = Mathf.Clamp01(tune);
        targetPitchSemitones = Mathf.Clamp(pitchSemitones,
            MinimumPitchSemitones, MaximumPitchSemitones);
        targetFormantSemitones = Mathf.Clamp(formantSemitones,
            MinimumFormantSemitones, MaximumFormantSemitones);
        targetCrush = Mathf.Clamp01(crush); targetWidth = Mathf.Clamp01(width);
        Bypass = CleanChildProductionBypass(targetTune, targetCrush,
            targetWidth);
    }

    public void SetMacroControls(float correction, float texture, float space,
        float voice = DefaultVoiceMacro)
    {
        macroMode = true;
        useDebugParameters = false;
        textureDebugStage = HyperVocalTextureDebugStage.FullNewTexture;
        textureDebugComparison = false;
        targetCorrectionMacro = Mathf.Clamp01(correction);
        targetTextureMacro = Mathf.Clamp01(texture);
        targetSpaceMacro = Mathf.Clamp01(space);
        targetVoiceMacro = Mathf.Clamp01(voice);
        var mapped = Parameters.ForMacros(targetCorrectionMacro,
            targetTextureMacro, targetSpaceMacro, targetVoiceMacro);
        targetTune = mapped.tuneStrength;
        targetPitchSemitones = mapped.pitch;
        targetFormantSemitones = mapped.formant;
        targetCrush = targetTextureMacro;
        targetWidth = targetSpaceMacro;
        signalsmithUseDefaultFormantBase = true;
        signalsmithOutputGain = DbGain(-6f);
        signalsmithCompensatePitch = true;
        loudnessCompensationEnabled = true;
        Bypass = MacroProductionBypass(targetCorrectionMacro,
            targetTextureMacro, targetSpaceMacro, targetVoiceMacro);
    }

    public void SetTextureDebugStage(HyperVocalTextureDebugStage stage,
        float texture = .97f, float correction = 0f, float space = 0f)
    {
        SetMacroControls(correction, texture, space);
        textureDebugStage = stage;
        textureDebugComparison = true;
    }

    public static VoiceFxRenderSettings ResolveMacros(bool enabled,
        float correction, float texture, float space,
        float voice = DefaultVoiceMacro)
    {
        correction = Mathf.Clamp01(correction);
        texture = Mathf.Clamp01(texture);
        space = Mathf.Clamp01(space);
        voice = Mathf.Clamp01(voice);
        var mapped = Parameters.ForMacros(correction, texture, space, voice);
        return new VoiceFxRenderSettings
        {
            enabled = enabled,
            correctionMacro = correction,
            textureMacro = texture,
            spaceMacro = space,
            voiceMacro = voice,
            tuneStrength = mapped.tuneStrength,
            pitchSemitones = mapped.pitch,
            formantSemitones = mapped.formant,
            crush = texture,
            width = space
        };
    }

    public static VoiceFxRenderSettings MacrosFromLegacy(bool enabled,
        float tune, float pitch, float formant, float crush, float width)
    {
        var correction = Mathf.Clamp01(tune);
        var toneContribution = Mathf.Clamp01(Mathf.Max(Mathf.Abs(pitch),
            Mathf.Abs(formant)) / 12f) * .45f;
        var texture = Mathf.Clamp01(Mathf.Max(crush, toneContribution));
        var signedVoice = Mathf.Abs(formant) >= Mathf.Abs(pitch)
            ? formant / MaximumChildFormantSemitones
            : pitch / MaximumChildPitchSemitones;
        var voice = .5f + Mathf.Clamp(signedVoice, -1f, 1f) * .5f;
        return ResolveMacros(enabled, correction, texture, width, voice);
    }

    public static float EstimateVocalClarity(float texture)
    {
        texture = Mathf.Clamp01(texture);
        if (texture <= .70f) return Mathf.Lerp(1f, .86f, texture / .70f);
        if (texture <= .85f) return Mathf.Lerp(.86f, .67f,
            Mathf.InverseLerp(.70f, .85f, texture));
        return Mathf.Lerp(.67f, .35f,
            Mathf.InverseLerp(.85f, 1f, texture));
    }

    public void SetDebugPreset(HyperVocalDebugPreset preset)
    {
        macroMode = false;
        useDebugParameters = true;
        textureDebugComparison = false;
        signalsmithUseDefaultFormantBase = true;
        signalsmithOutputGain = DbGain(-6f);
        signalsmithCompensatePitch = true;
        loudnessCompensationEnabled = false;
        Bypass = BypassEverything();
        debugParameters = Parameters.ForControls(0f, 0f, 0f, 0f);
        debugParameters.transformedWet = 1f;
        switch (preset)
        {
            case HyperVocalDebugPreset.PitchOnly:
                debugParameters.pitch = 3f;
                Bypass.pitch = false;
                break;
            case HyperVocalDebugPreset.FormantOnly:
                debugParameters.formant = 6f;
                Bypass.formant = false;
                break;
            case HyperVocalDebugPreset.HardTuneOnly:
                debugParameters.tuneStrength = 1f;
                debugParameters.retuneMs = 4f;
                Bypass.pitchCorrection = false;
                break;
            case HyperVocalDebugPreset.TextureOnly:
                debugParameters = Parameters.ForControls(0f, 0f, 1f, 1f);
                debugParameters.pitch = debugParameters.formant = 0f;
                debugParameters.tuneStrength = 0f;
                debugParameters.transformedWet = 0f;
                Bypass.compressor = Bypass.saturation = Bypass.clipper = false;
                Bypass.doubler = Bypass.shortDelay = Bypass.limiter = false;
                break;
            case HyperVocalDebugPreset.CenterOnly:
                ConfigureChildDebug(0f, 0f, false, false);
                break;
            case HyperVocalDebugPreset.CenterTexture:
                ConfigureChildDebug(.55f, 0f, true, false);
                break;
            case HyperVocalDebugPreset.CenterWidth:
                ConfigureChildDebug(0f, 1f, false, true);
                break;
            default:
                debugParameters = Parameters.ForControls(DefaultTune,
                    DefaultChild, DefaultCrush, DefaultWidth);
                Bypass = CleanChildProductionBypass(DefaultTune,
                    DefaultCrush, DefaultWidth);
                loudnessCompensationEnabled = true;
                break;
        }
    }

    private void ConfigureChildDebug(float crush, float width,
        bool texture, bool widthEnabled)
    {
        debugParameters = Parameters.ForControls(DefaultTune, DefaultChild,
            crush, width);
        Bypass = BypassEverything();
        Bypass.pitchCorrection = Bypass.pitch = Bypass.formant = false;
        Bypass.correctiveEq = Bypass.brightEq = Bypass.deEsser = false;
        Bypass.limiter = false;
        if (texture)
            Bypass.compressor = Bypass.saturation = Bypass.clipper = false;
        if (widthEnabled) Bypass.doubler = false;
    }

    /// <summary>Fixed clean Signalsmith diagnostic. Only Pitch and Formant may
    /// differ: distortion, EQ, width and every legacy spectral/transient path
    /// are bypassed.</summary>
    public void SetSignalsmithDiagnostic(float pitchSemitones,
        float formantSemitones, bool compensatePitch)
    {
        macroMode = false;
        useDebugParameters = true;
        debugParameters = Parameters.ForControls(DefaultTune, DefaultChild,
            DefaultCrush, 0f);
        debugParameters.pitch = Mathf.Clamp(pitchSemitones, 1f, 5f);
        debugParameters.formant = Mathf.Clamp(formantSemitones, 0f, 12f);
        debugParameters.transformedWet = 1f;
        signalsmithCompensatePitch = compensatePitch;
        signalsmithUseDefaultFormantBase = false;
        signalsmithOutputGain = 1f;
        loudnessCompensationEnabled = false;
        Bypass = BypassEverything();
        Bypass.pitchCorrection = Bypass.pitch = Bypass.formant = false;
        Bypass.compressor = Bypass.limiter = false;
    }

    /// <summary>Buzz isolation path: fixed Pitch/Formant for the complete file,
    /// Signalsmith's default formant-base detector, -6 dB gain and limiter.
    /// Every other stage, including pitch correction, is bypassed.</summary>
    public void SetBuzzDiagnostic(float pitchSemitones,
        float formantSemitones)
    {
        macroMode = false;
        useDebugParameters = true;
        debugParameters = Parameters.ForControls(0f, 0f, 0f, 0f);
        debugParameters.pitch = Mathf.Clamp(pitchSemitones, 0f, 5f);
        debugParameters.formant = Mathf.Clamp(formantSemitones, 0f, 12f);
        debugParameters.transformedWet = 1f;
        signalsmithCompensatePitch = true;
        signalsmithUseDefaultFormantBase = true;
        signalsmithOutputGain = DbGain(-6f);
        loudnessCompensationEnabled = false;
        Bypass = BypassEverything();
        Bypass.pitch = Mathf.Abs(debugParameters.pitch) <= .001f;
        Bypass.formant = Mathf.Abs(debugParameters.formant) <= .001f;
        Bypass.limiter = false;
    }

    public void SetChildDiagnostic(float pitchSemitones, float formantAmount) =>
        SetSignalsmithDiagnostic(pitchSemitones, formantAmount, true);
    public float Amount => Mathf.Max(Mathf.Max(targetTune,
            Mathf.Max(Mathf.Abs(targetPitchSemitones),
                Mathf.Abs(targetFormantSemitones)) / 12f),
        Mathf.Max(targetCrush, targetWidth));

    public void SetTuning(string keyAndScale)
    {
        chromatic = string.IsNullOrWhiteSpace(keyAndScale);
        if (chromatic) return;
        var text = keyAndScale.Trim().ToLowerInvariant();
        var declaresMinor = text.Contains("minor") || text.Contains("min");
        var declaresMajor = text.Contains("major") || text.Contains("maj");
        if (!declaresMinor && !declaresMajor)
        {
            chromatic = true;
            return;
        }
        minorScale = declaresMinor;
        var token = text.Split(new[] { ' ', '-' },
            StringSplitOptions.RemoveEmptyEntries)[0].ToUpperInvariant();
        keyPitchClass = NotePitchClass(token);
    }

    public void SetPitchAnalysis(VocalAnalysisResult analysis)
    {
        if (analysis == null)
        {
            pitchTimes = pitchHz = pitchConfidence = Array.Empty<float>();
            formantBaseHz = 175f;
            return;
        }
        var count = 0;
        foreach (var region in analysis.regions) count += region.pitchCurve.Count;
        pitchTimes = new float[count]; pitchHz = new float[count];
        pitchConfidence = new float[count];
        var index = 0;
        var weightedLogFrequency = 0f;
        var frequencyWeight = 0f;
        foreach (var region in analysis.regions)
        foreach (var point in region.pitchCurve)
        {
            pitchTimes[index] = point.time;
            pitchHz[index] = point.hasDetectedPitch ? point.detectedPitchHz : 0f;
            pitchConfidence[index++] = point.hasDetectedPitch
                ? point.pitchConfidence : 0f;
            if (point.hasDetectedPitch && point.pitchConfidence >= .75f &&
                point.detectedPitchHz >= 80f && point.detectedPitchHz <= 400f)
            {
                weightedLogFrequency += Mathf.Log(point.detectedPitchHz) *
                                        point.pitchConfidence;
                frequencyWeight += point.pitchConfidence;
            }
        }
        // One stable, whole-buffer estimate: never automate formantBase per
        // sample. A geometric weighted mean reduces octave-error influence.
        formantBaseHz = frequencyWeight > .001f
            ? Mathf.Clamp(Mathf.Exp(weightedLogFrequency / frequencyWeight),
                90f, 300f)
            : 175f;
    }

    // Clean and moderately textured vocals are production choices, not
    // experimental chaos. Only the clearly BROKEN end of the Texture macro
    // contributes, matching VoiceChangerVibePolicy's broken-texture band.
    public const float BrokenTextureChaosThreshold = .65f;

    public static float ChaosContribution(float amount, float weight = 1f) =>
        Mathf.Clamp01((Mathf.Clamp01(amount) -
                       BrokenTextureChaosThreshold) /
                      (1f - BrokenTextureChaosThreshold)) *
        Mathf.Max(0f, weight);

    public void Reset()
    {
        Array.Clear(doublerDelay, 0, doublerDelay.Length);
        Array.Clear(chorusDelay, 0, chorusDelay.Length);
        Array.Clear(echoDelay, 0, echoDelay.Length); ClearStates();
        doublerWrite = chorusWrite = echoWrite = crushPhase = 0;
        FormantInvocationCount = 0;
        LastFormantRatio = 1f;
        LastFormantBaseHz = formantBaseHz;
        LastSignalsmithResultCode = 0;
        LastSignalsmithDiagnostics = default;
        LastMakeupGainDb = 0f;
        gritNoiseState = 0x6D2B79F5u;
        currentMakeupGain = 1f;
        makeupGainInitialized = false;
        currentTune = targetTune;
        currentPitchSemitones = targetPitchSemitones;
        currentFormantSemitones = targetFormantSemitones;
        currentCrush = targetCrush; currentWidth = targetWidth;
        currentCorrectionMacro = targetCorrectionMacro;
        currentTextureMacro = targetTextureMacro;
        currentSpaceMacro = targetSpaceMacro;
        currentVoiceMacro = targetVoiceMacro;
    }

    public void ProcessAudio(float[] buffer) => ProcessAudio(buffer, buffer?.Length ?? 0);
    public void ProcessAudio(float[] buffer, int sampleCount)
    {
        if (!Enabled || buffer == null || sampleCount <= 0) return;
        if (!useDebugParameters && Amount <= .0001f && currentTune <= .0001f &&
            Mathf.Abs(currentPitchSemitones) <= .0001f &&
            Mathf.Abs(currentFormantSemitones) <= .0001f &&
            currentCrush <= .0001f &&
            currentWidth <= .0001f) return;
        sampleCount = Mathf.Min(sampleCount, Mathf.Min(buffer.Length, source.Length));
        var frames = Mathf.Min(maximumFrames, sampleCount / channels);
        for (var frame = 0; frame < frames; frame++)
        for (var c = 0; c < channels; c++)
        {
            var index = frame * channels + c;
            var expanded = Bypass.gate ? buffer[index] :
                DownwardExpand(buffer[index], c);
            source[index] = buffer[index] = expanded;
        }
        FormantInvocationCount = 0;
        var mapped = useDebugParameters ? debugParameters : macroMode
            ? Parameters.ForMacros(targetCorrectionMacro, targetTextureMacro,
                targetSpaceMacro, targetVoiceMacro)
            : Parameters.ForVoiceControls(targetTune, targetPitchSemitones,
                targetFormantSemitones, targetCrush, targetWidth);
        if (Bypass.pitchCorrection) mapped.tuneStrength = 0f;
        var fixedPitchSemitones = Bypass.pitch ? 0f : mapped.pitch;
        var formantSemitones = Bypass.formant ? 0f : mapped.formant;
        // The custom OLA stage now performs note correction only. Fixed pitch
        // and all formant work are exclusively handled by Signalsmith Stretch.
        mapped.pitch = 0f;
        mapped.formant = 0f;
        if (mapped.tuneStrength > .001f)
            ApplyPitchCorrection(buffer, frames, mapped);
        LastPitchShiftSemitones = fixedPitchSemitones;
        LastFormantShiftSemitones = formantSemitones;
        LastFormantRatio = Mathf.Pow(2f, formantSemitones / 12f);
        LastFormantBaseHz = signalsmithUseDefaultFormantBase ? 0f :
            formantBaseHz;
        if (Mathf.Abs(fixedPitchSemitones) > .001f ||
            Mathf.Abs(formantSemitones) > .001f)
        {
            if (SignalsmithStretchProcessor.Process(buffer, signalsmithOutput,
                    frames, channels, sampleRate, fixedPitchSemitones,
                    formantSemitones, signalsmithUseDefaultFormantBase ? 0f :
                        formantBaseHz,
                    signalsmithCompensatePitch,
                    out var signalsmithResult,
                    out var signalsmithDiagnostics))
            {
                var processedSamples = frames * channels;
                for (var index = 0; index < processedSamples; index++)
                    buffer[index] = signalsmithOutput[index] *
                        signalsmithOutputGain;
                FormantInvocationCount = Mathf.Abs(formantSemitones) > .001f
                    ? 1 : 0;
            }
            LastSignalsmithResultCode = signalsmithResult;
            LastSignalsmithDiagnostics = signalsmithDiagnostics;
        }

        var smoothing = 1f - Mathf.Exp(-1f /
            (DefaultSmoothingSeconds * sampleRate));
        for (var frame = 0; frame < frames; frame++)
        {
            currentTune += (targetTune - currentTune) * smoothing;
            currentPitchSemitones += (targetPitchSemitones -
                currentPitchSemitones) * smoothing;
            currentFormantSemitones += (targetFormantSemitones -
                currentFormantSemitones) * smoothing;
            currentCrush += (targetCrush - currentCrush) * smoothing;
            currentWidth += (targetWidth - currentWidth) * smoothing;
            currentCorrectionMacro += (targetCorrectionMacro -
                currentCorrectionMacro) * smoothing;
            currentTextureMacro += (targetTextureMacro -
                currentTextureMacro) * smoothing;
            currentSpaceMacro += (targetSpaceMacro - currentSpaceMacro) *
                                 smoothing;
            currentVoiceMacro += (targetVoiceMacro - currentVoiceMacro) *
                                 smoothing;
            var p = useDebugParameters ? debugParameters : macroMode
                ? Parameters.ForMacros(currentCorrectionMacro,
                    currentTextureMacro, currentSpaceMacro,
                    currentVoiceMacro)
                : Parameters.ForVoiceControls(currentTune,
                    currentPitchSemitones, currentFormantSemitones,
                    currentCrush, currentWidth);
            for (var c = 0; c < channels; c++)
            {
                var index = frame * channels + c;
                var x = buffer[index];
                var centerActive = p.transformedWet > .001f;
                var textureActive = p.compressionAmount > .001f;
                var toneAmount = Mathf.Clamp01(p.presenceDb / 2f);
                if (macroMode)
                {
                    if (currentTextureMacro > .001f ||
                        textureDebugStage != HyperVocalTextureDebugStage.FullNewTexture)
                        x = ProcessMacroTexture(x, source[index], c,
                            currentTextureMacro, p.textureParameters,
                            textureDebugStage);
                }
                else
                {
                    if (!Bypass.compressor && textureActive) x = Compress(x, c,
                        p.compressionAmount);
                    if (!Bypass.correctiveEq && centerActive)
                        x = CorrectiveEq(x, c, toneAmount);
                    if (!Bypass.brightEq && centerActive)
                        x = BrightEq(x, c, p.nasalDb, p.presenceDb, p.edgeDb,
                            p.shelfDb);
                    if (!Bypass.saturation && textureActive)
                        x = ParallelSaturate(x, p.drive, p.saturationWet,
                            p.clip, Bypass.clipper ? 0f : p.clipWet);
                    if (!Bypass.deEsser && centerActive)
                        x = ControlFormantHarshness(x, c, toneAmount);
                    if (!Bypass.bitCrusher && currentCrush > .95f)
                        x = BitCrush(x, c, p.bits, p.downsample,
                            Mathf.InverseLerp(.95f, 1f, currentCrush) * .08f);
                    if (!Bypass.deEsser && centerActive)
                        x = DeEss(x, c, toneAmount);
                }
                // Dry support is merged once, after the complete center chain.
                // It never enters Doubler as an independent high-level voice.
                x = Mathf.Lerp(source[index], x, p.transformedWet);
                buffer[index] = !useDebugParameters && Amount <= .0001f
                    ? source[index] : x;
            }
            if (!Bypass.doubler) ApplyDoubler(buffer, frame, p.doublerWet,
                macroMode);
            ApplyChorus(buffer, frame, p.chorusWet);
            if (!Bypass.shortDelay) ApplyShortDelay(buffer, frame, p.delayMix);
            for (var c = 0; c < channels; c++)
            {
                var index = frame * channels + c;
                var x = buffer[index];
                if (!Bypass.limiter) x = Limit(x, c);
                buffer[index] = x;
            }
        }
        if (loudnessCompensationEnabled)
            ApplyLoudnessCompensation(buffer, frames);
    }

    private void ApplyLoudnessCompensation(float[] buffer, int frames)
    {
        var sampleCount = frames * channels;
        if (sampleCount <= 0) return;
        double sourceEnergy = 0d;
        double outputEnergy = 0d;
        for (var index = 0; index < sampleCount; index++)
        {
            sourceEnergy += source[index] * source[index];
            outputEnergy += buffer[index] * buffer[index];
        }

        var sourceRms = Mathf.Sqrt((float)(sourceEnergy / sampleCount));
        var outputRms = Mathf.Sqrt((float)(outputEnergy / sampleCount));
        var minimumGain = textureDebugComparison ? DbGain(-12f) :
            macroMode ? DbGain(-3f) : 1f;
        var maximumGain = textureDebugComparison ? DbGain(12f) : DbGain(6f);
        var targetGain = sourceRms >= .001f && outputRms >= .0001f
            ? Mathf.Clamp(sourceRms / outputRms, minimumGain, maximumGain)
            : 1f;
        LastMakeupGainDb = 20f * Mathf.Log10(Mathf.Max(.0001f, targetGain));
        if (!makeupGainInitialized)
        {
            currentMakeupGain = targetGain;
            makeupGainInitialized = true;
        }

        var smoothing = 1f - Mathf.Exp(-1f /
            (DefaultSmoothingSeconds * sampleRate));
        for (var frame = 0; frame < frames; frame++)
        {
            currentMakeupGain += (targetGain - currentMakeupGain) * smoothing;
            for (var channel = 0; channel < channels; channel++)
            {
                var index = frame * channels + channel;
                buffer[index] = LimitMakeup(buffer[index] *
                    currentMakeupGain, channel);
            }
        }
    }

    private void ApplyPitchCorrection(float[] buffer, int frames, Parameters p)
    {
        if (frames < 16 || p.tuneStrength <= .001f) return;
        Array.Clear(tuned, 0, frames * channels); Array.Clear(olaWeight, 0, frames);
        const int window = 1024;
        var hop = Mathf.Clamp(Mathf.RoundToInt(sampleRate *
            Mathf.Max(.003f, p.retuneMs / 1000f)), 128, 512);
        var pitchIndex = 0;
        var voicedStartedAt = -1f;
        var heldTargetMidi = int.MinValue;
        var candidateTargetMidi = int.MinValue;
        var candidateStartedAt = 0f;
        var smoothedCorrection = 1f;
        for (var center = 0; center < frames; center += hop)
        {
            var time = center / (float)sampleRate;
            while (pitchIndex + 1 < pitchTimes.Length &&
                   pitchTimes[pitchIndex + 1] <= time) pitchIndex++;
            var detected = pitchIndex < pitchHz.Length ? pitchHz[pitchIndex] : 0f;
            var confidence = pitchIndex < pitchConfidence.Length
                ? pitchConfidence[pitchIndex] : 0f;
            var voiced = detected > 0f && confidence >= .70f;
            var correction = 1f;
            if (voiced)
            {
                if (voicedStartedAt < 0f) voicedStartedAt = time;
                if (time - voicedStartedAt >= .040f)
                {
                    var midi = 69f + 12f * Mathf.Log(detected / 440f, 2f);
                    var proposed = chromatic ? Mathf.RoundToInt(midi)
                        : Mathf.RoundToInt(NearestScaleMidi(midi));
                    if (heldTargetMidi == int.MinValue)
                        heldTargetMidi = proposed;
                    else if (proposed != heldTargetMidi &&
                             Mathf.Abs(midi - heldTargetMidi) >= .20f)
                    {
                        if (candidateTargetMidi != proposed)
                        {
                            candidateTargetMidi = proposed;
                            candidateStartedAt = time;
                        }
                        else if (time - candidateStartedAt >= .050f)
                        {
                            heldTargetMidi = proposed;
                            candidateTargetMidi = int.MinValue;
                        }
                    }
                    else candidateTargetMidi = int.MinValue;

                    var humanizedStrength = p.tuneStrength * .97f;
                    var targetCorrection = Mathf.Pow(2f,
                        (heldTargetMidi - midi) * humanizedStrength / 12f);
                    var correctionSmoothing = 1f - Mathf.Exp(-hop /
                        (Mathf.Max(5f, p.retuneMs) * .001f * sampleRate));
                    smoothedCorrection = Mathf.Lerp(smoothedCorrection,
                        targetCorrection, correctionSmoothing);
                    correction = smoothedCorrection;
                }
            }
            else
            {
                voicedStartedAt = -1f;
                heldTargetMidi = candidateTargetMidi = int.MinValue;
                smoothedCorrection = 1f;
            }
            var ratio = Mathf.Clamp(correction, .72f, 1.42f);
            for (var n = -window / 2; n < window / 2; n++)
            {
                var outputFrame = center + n;
                if (outputFrame < 0 || outputFrame >= frames) continue;
                var sourcePosition = center + n * ratio;
                if (sourcePosition < 0f || sourcePosition >= frames - 1) continue;
                var first = (int)sourcePosition;
                var blend = sourcePosition - first;
                var phase = (n + window / 2f) / window;
                var weight = .5f - .5f * Mathf.Cos(phase * Mathf.PI * 2f);
                olaWeight[outputFrame] += weight;
                for (var c = 0; c < channels; c++)
                    tuned[outputFrame * channels + c] += Mathf.Lerp(
                        source[first * channels + c],
                        source[(first + 1) * channels + c], blend) * weight;
            }
        }
        for (var frame = 0; frame < frames; frame++)
        for (var c = 0; c < channels; c++)
        {
            var index = frame * channels + c;
            buffer[index] = olaWeight[frame] > .0001f
                ? tuned[index] / olaWeight[frame] : source[index];
        }
    }

    private float NearestScaleMidi(float midi)
    {
        var scale = minorScale ? MinorScale : MajorScale;
        var center = Mathf.RoundToInt(midi); var best = center;
        var distance = float.MaxValue;
        for (var note = center - 12; note <= center + 12; note++)
        {
            var pc = (note - keyPitchClass) % 12; if (pc < 0) pc += 12;
            if (Array.IndexOf(scale, pc) < 0) continue;
            var d = Mathf.Abs(note - midi);
            if (d < distance) { best = note; distance = d; }
        }
        return best;
    }

    private float DownwardExpand(float x, int c)
    {
        const float threshold = .0125893f; // -38 dBFS
        var level = Mathf.Abs(x);
        var coefficient = level > expanderEnvelope[c]
            ? 1f - Mathf.Exp(-1f / (.005f * sampleRate))
            : 1f - Mathf.Exp(-1f / (.080f * sampleRate));
        expanderEnvelope[c] += (level - expanderEnvelope[c]) * coefficient;
        var gain = expanderEnvelope[c] >= threshold ? 1f : Mathf.Pow(
            expanderEnvelope[c] / threshold, .7f); // roughly 1.7:1
        return x * Mathf.Max(DbGain(-12f), gain);
    }

    private float CorrectiveEq(float x, int c, float amount)
    {
        var hpA = Mathf.Exp(-2f * Mathf.PI * 90f / sampleRate);
        var hp = hpA * (hpY[c] + x - hpX[c]); hpX[c] = x; hpY[c] = hp;
        var hpSecond = hpA * (hpY2[c] + hp - hpX2[c]);
        hpX2[c] = hp; hpY2[c] = hpSecond;
        var hpThird = hpA * (hpY3[c] + hpSecond - hpX3[c]);
        hpX3[c] = hpSecond; hpY3[c] = hpThird;
        hp = hpThird;
        low250[c] += (hp - low250[c]) * OnePole(200f);
        low300[c] += (hp - low300[c]) * OnePole(300f);
        low650[c] += (hp - low650[c]) * OnePole(500f);
        low1200[c] += (hp - low1200[c]) * OnePole(800f);
        var lowShelf = low250[c] * (1f - DbGain(-2f));
        var lowMid = (low650[c] - low300[c]) * (1f - DbGain(-1.5f));
        var body = (low1200[c] - low650[c]) * (1f - DbGain(-1f));
        return hp - (lowShelf + lowMid + body) * amount;
    }

    private float Compress(float x, int c, float amount)
    {
        if (amount <= .001f) return x;
        var compressed = CompressStage(x, c, envelope, .0891251f,
            Mathf.Lerp(1f, 5f, amount), .004f, .045f);
        return compressed * DbGain(Mathf.Lerp(0f, 3.5f, amount));
    }

    private float ProcessMacroTexture(float input, float dry, int channel,
        float amount, TextureParameters texture,
        HyperVocalTextureDebugStage stage)
    {
        if (stage == HyperVocalTextureDebugStage.Raw) return input;
        if (stage == HyperVocalTextureDebugStage.OldTexture)
            return ProcessOldMacroTexture(input, dry, channel, amount);

        // Keep the lower fifth nearly transparent. Above it, progressively
        // remove sub energy before adding gain so plosives do not dominate the
        // compressor or the waveshapers.
        var highPassed = TextureHighPass(input, channel);
        var highPassMix = Smooth01(Mathf.InverseLerp(.15f, .35f, amount));
        var prepared = Mathf.Lerp(input, highPassed, highPassMix) *
                       DbGain(texture.preGainDb);

        // Compression intentionally precedes saturation. Its slower attack
        // preserves consonants while sustained loud vowels push the following
        // nonlinear stages harder.
        var compressed = CompressTexture(prepared, channel, texture);
        if (stage == HyperVocalTextureDebugStage.CompressionOnly)
            return compressed;

        var main = WarmSaturate(compressed, texture.saturationDrive,
            texture.saturationMix);
        if (stage == HyperVocalTextureDebugStage.CompressionSaturation)
            return main;

        main = AsymmetricSoftClip(main, texture.positiveSoftClipDrive,
            texture.negativeSoftClipDrive, texture.softClipMix);
        if (stage ==
            HyperVocalTextureDebugStage.CompressionSaturationSoftClip)
            return main;

        // The dirty branch is deliberately band-limited and never replaces
        // the whole lead. At the top of the macro at least 66% of the main
        // vocal remains, keeping lyrics and center focus intact.
        var dirty = BuildParallelDirty(prepared, channel, texture);
        var combined = Mathf.Lerp(main, dirty, texture.parallelDirtyMix);
        combined = ApplyTexturePresenceEq(combined, channel, texture);

        // Degradation is only a final trace. Both components are gated by the
        // vocal envelope; Texture <= 65 is effectively noise-free.
        if (texture.noiseMix > .00001f)
            combined = ApplyEnvelopeGrit(combined, dry, channel,
                texture.noiseMix * 1.15f, texture.noiseMix);
        if (texture.bitCrushMix > .00001f)
            combined = BitCrush(combined, channel, 12, 1,
                texture.bitCrushMix);
        return combined * DbGain(texture.outputCompensationDb);
    }

    private float TextureHighPass(float x, int channel)
    {
        var coefficient = Mathf.Exp(-2f * Mathf.PI * 120f / sampleRate);
        var first = coefficient * (hpY[channel] + x - hpX[channel]);
        hpX[channel] = x;
        hpY[channel] = first;
        var second = coefficient * (hpY2[channel] + first - hpX2[channel]);
        hpX2[channel] = first;
        hpY2[channel] = second;
        return second;
    }

    private float CompressTexture(float x, int channel,
        TextureParameters texture)
    {
        var compressed = CompressStage(x, channel, envelope,
            DbGain(texture.compressorThresholdDb), texture.compressorRatio,
            texture.compressorAttackMs * .001f,
            texture.compressorReleaseMs * .001f);
        return compressed * DbGain(texture.compressorMakeupDb);
    }

    private static float WarmSaturate(float x, float drive, float wet)
    {
        if (wet <= .00001f) return x;
        drive = Mathf.Max(1f, drive);
        // Dividing by drive preserves the small-signal slope. Quiet phrases
        // stay comparatively clean while peaks bend into warm harmonics.
        var saturated = (float)Math.Tanh(x * drive) / drive;
        return Mathf.Lerp(x, saturated, wet);
    }

    private static float AsymmetricSoftClip(float x, float positiveDrive,
        float negativeDrive, float wet)
    {
        if (wet <= .00001f) return x;
        var drive = Mathf.Max(1f, x >= 0f ? positiveDrive : negativeDrive);
        var clipped = (float)Math.Tanh(x * drive) / drive;
        return Mathf.Lerp(x, clipped, wet);
    }

    private float BuildParallelDirty(float x, int channel,
        TextureParameters texture)
    {
        if (texture.parallelDirtyMix <= .00001f) return x;
        var hpCoefficient = Mathf.Exp(-2f * Mathf.PI * 220f / sampleRate);
        var highPassed = hpCoefficient * (distortionHpY[channel] + x -
            distortionHpX[channel]);
        distortionHpX[channel] = x;
        distortionHpY[channel] = highPassed;
        distortionLow[channel] += (highPassed - distortionLow[channel]) *
                                  OnePole(6000f);
        var drive = Mathf.Max(1f, texture.dirtyDrive);
        var dirty = (float)Math.Tanh(distortionLow[channel] * drive) /
                    Mathf.Max(.001f, (float)Math.Tanh(drive));
        dirty = CompressStage(dirty, channel, envelopeB, DbGain(-18f), 7f,
            .008f, .075f);
        return dirty * DbGain(1.5f);
    }

    private float ApplyTexturePresenceEq(float x, int channel,
        TextureParameters texture)
    {
        low300[channel] += (x - low300[channel]) * OnePole(200f);
        low650[channel] += (x - low650[channel]) * OnePole(350f);
        nasalLow[channel] += (x - nasalLow[channel]) * OnePole(1500f);
        nasalHigh[channel] += (x - nasalHigh[channel]) * OnePole(3000f);
        presenceLow[channel] += (x - presenceLow[channel]) * OnePole(4000f);
        presenceHigh[channel] += (x - presenceHigh[channel]) * OnePole(6000f);
        shelfLow[channel] += (x - shelfLow[channel]) * OnePole(10000f);
        var lowMid = low650[channel] - low300[channel];
        var presence = nasalHigh[channel] - nasalLow[channel];
        var edge = presenceHigh[channel] - presenceLow[channel];
        var air = x - shelfLow[channel];
        return x + lowMid * (DbGain(texture.lowMidGainDb) - 1f) +
               presence * (DbGain(texture.presenceGainDb) - 1f) +
               edge * (DbGain(texture.edgeGainDb) - 1f) +
               air * (DbGain(texture.highRollOffDb) - 1f);
    }

    private float ProcessOldMacroTexture(float x, float dry, int channel,
        float amount)
    {
        var old = GetOldTextureParameters(amount);
        x = Compress(x, channel, old.compressionAmount);
        x = BrightEq(x, channel, 0f, old.presenceDb, old.edgeDb,
            old.shelfDb);
        if (old.gritWet > .001f)
            x = ApplyEnvelopeGrit(x, dry, channel, old.gritWet,
                old.noiseTexture);
        x = ParallelSaturate(x, old.drive, old.saturationWet, old.clip,
            old.clipWet);
        if (amount > .95f)
            x = BitCrush(x, channel, old.bits, old.downsample,
                Mathf.InverseLerp(.95f, 1f, amount) * .08f);
        return x;
    }

    private static Parameters GetOldTextureParameters(float texture)
    {
        texture = Mathf.Clamp01(texture);
        return new Parameters
        {
            drive = LegacyCurve(texture,
                0f, 1f, .25f, 1.10f, .5f, 1.35f, .75f, 1.62f, 1f, 2.25f),
            saturationWet = LegacyCurve(texture,
                0f, 0f, .25f, .10f, .5f, .30f, .75f, .50f, 1f, .80f),
            gritWet = LegacyCurve(texture,
                0f, 0f, .25f, .05f, .5f, .35f, .75f, .65f, 1f, 1f),
            noiseTexture = LegacyCurve(texture,
                0f, 0f, .25f, .008f, .5f, .032f, .75f, .070f, 1f, .14f),
            compressionAmount = LegacyCurve(texture,
                0f, 0f, .25f, .10f, .5f, .40f, .75f, .68f, 1f, 1f),
            clipWet = LegacyCurve(texture,
                0f, 0f, .25f, 0f, .5f, .08f, .75f, .20f, 1f, .58f),
            clip = LegacyCurve(texture,
                0f, 1f, .25f, 1f, .5f, .86f, .75f, .70f, 1f, .48f),
            shelfDb = LegacyCurve(texture,
                0f, 0f, .25f, 0f, .5f, -.8f, .75f, -2f, 1f, -5f),
            presenceDb = LegacyCurve(texture,
                0f, 0f, .25f, 0f, .5f, -.15f, .75f, -.55f, 1f, -1.5f),
            edgeDb = LegacyCurve(texture,
                0f, 0f, .25f, 0f, .5f, -.15f, .75f, -.75f, 1f, -2f),
            bits = 16,
            downsample = 1
        };
    }

    private static float LegacyCurve(float value, params float[] points)
    {
        for (var index = 0; index < points.Length - 2; index += 2)
            if (value <= points[index + 2])
                return Mathf.Lerp(points[index + 1], points[index + 3],
                    Mathf.InverseLerp(points[index], points[index + 2], value));
        return points[points.Length - 1];
    }

    private static float Smooth01(float value) =>
        value * value * (3f - 2f * value);

    private float CompressStage(float x, int c, float[] state,
        float threshold, float ratio, float attack, float release)
    {
        var level = Mathf.Abs(x);
        var coefficient = level > state[c]
            ? 1f - Mathf.Exp(-1f / (attack * sampleRate))
            : 1f - Mathf.Exp(-1f / (release * sampleRate));
        state[c] += (level - state[c]) * coefficient;
        var gain = state[c] <= threshold ? 1f :
            Mathf.Pow(state[c] / threshold, -(ratio - 1f) / ratio);
        return x * gain;
    }

    private float BrightEq(float x, int c, float nasalDb, float presenceDb,
        float edgeDb, float shelfDb)
    {
        nasalLow[c] += (x - nasalLow[c]) * OnePole(NasalFrequency * .62f);
        nasalHigh[c] += (x - nasalHigh[c]) * OnePole(NasalFrequency * 1.38f);
        presenceLow[c] += (x - presenceLow[c]) * OnePole(PresenceFrequency * .72f);
        presenceHigh[c] += (x - presenceHigh[c]) * OnePole(PresenceFrequency * 1.35f);
        edgeLow[c] += (x - edgeLow[c]) * OnePole(4800f);
        edgeHigh[c] += (x - edgeHigh[c]) * OnePole(7200f);
        var nasal = nasalHigh[c] - nasalLow[c];
        var presence = presenceHigh[c] - presenceLow[c];
        var edge = edgeHigh[c] - edgeLow[c];
        shelfLow[c] += (x - shelfLow[c]) * OnePole(HighShelfFrequency);
        return x + nasal * (DbGain(nasalDb) - 1f) +
               presence * (DbGain(presenceDb) - 1f) +
               edge * (DbGain(edgeDb) - 1f) +
               (x - shelfLow[c]) * (DbGain(shelfDb) - 1f);
    }

    private static float ParallelSaturate(float x, float drive, float wet,
        float clipThreshold, float hardClipBlend)
    {
        var normalization = Mathf.Max(.001f, (float)Math.Tanh(drive));
        var soft = (float)Math.Tanh(x * drive) / normalization;
        var saturated = Mathf.Lerp(x, soft, wet);
        var clipped = Mathf.Clamp(saturated, -clipThreshold, clipThreshold);
        return Mathf.Lerp(saturated, clipped, hardClipBlend);
    }

    private float ApplyEnvelopeGrit(float x, float dry, int channel,
        float gritAmount, float noiseAmount)
    {
        var level = Mathf.Abs(dry);
        var envelopeCoefficient = level > gritEnvelope[channel]
            ? 1f - Mathf.Exp(-1f / (.004f * sampleRate))
            : 1f - Mathf.Exp(-1f / (.085f * sampleRate));
        gritEnvelope[channel] += (level - gritEnvelope[channel]) *
                                 envelopeCoefficient;
        gritLow[channel] += (dry - gritLow[channel]) * OnePole(1800f);
        var vocalEdge = dry - gritLow[channel];
        var edgeActivity = Mathf.Clamp01(Mathf.Abs(vocalEdge) /
            Mathf.Max(.012f, gritEnvelope[channel] * .55f));
        var gate = Mathf.InverseLerp(.0025f, .025f, gritEnvelope[channel]);

        // A driven copy of the vocal high band supplies consonant/breath
        // roughness. Because it is derived from the source, it cannot hiss in
        // a silent gap and becomes more audible on S/T sounds and vocal tails.
        var gritDrive = Mathf.Lerp(2.5f, 9f, gritAmount);
        var drivenEdge = (float)Math.Tanh(vocalEdge * gritDrive);
        x += drivenEdge * gritAmount * Mathf.Lerp(.025f, .11f,
            edgeActivity);

        // Deterministic band-limited noise is multiplied by the vocal
        // envelope. It fades to effectively zero when nobody is singing.
        gritNoiseState = gritNoiseState * 1664525u + 1013904223u;
        var white = ((gritNoiseState >> 8) & 0x00FFFFFFu) /
                    8388607.5f - 1f;
        gritNoiseHigh[channel] += (white - gritNoiseHigh[channel]) *
                                  OnePole(7200f);
        gritNoiseLow[channel] += (white - gritNoiseLow[channel]) *
                                 OnePole(1400f);
        var filteredNoise = gritNoiseHigh[channel] - gritNoiseLow[channel];
        var envelopeNoise = filteredNoise * gritEnvelope[channel] * gate *
            noiseAmount * Mathf.Lerp(.45f, 1.35f, edgeActivity);
        return x + envelopeNoise;
    }

    private static float Clip(float x, float threshold, float wet)
    {
        if (wet <= 0f || threshold >= .999f) return x;
        var hard = Mathf.Clamp(x, -threshold, threshold);
        var soft = (float)Math.Tanh(x / Mathf.Max(.05f, threshold)) * threshold;
        return Mathf.Lerp(x, Mathf.Lerp(hard, soft, .35f), wet);
    }

    private float BitCrush(float x, int c, int bits, int downsample, float wet)
    {
        if (crushPhase == 0)
        {
            var levels = (1 << (bits - 1)) - 1;
            held[c] = Mathf.Round(x * levels) / levels;
        }
        if (c == channels - 1) crushPhase = (crushPhase + 1) % downsample;
        return Mathf.Lerp(x, held[c], wet);
    }

    private void ApplyDoubler(float[] buffer, int frame, float wet,
        bool macroWidth)
    {
        // Do not fold a delayed copy into a mono source: it creates combing
        // and was heard as a second singer. Stereo sources receive L/R voices;
        // mono stays center-safe until the mixer gains a stereo insert bus.
        if (wet <= 0f || channels < 2) return;
        var delayFrames = doublerDelay.Length / channels;
        for (var c = 0; c < channels; c++)
        {
            var index = frame * channels + c;
            doublerDelay[doublerWrite * channels + c] = buffer[index];
            var baseMs = c == 0 ? 13f : 18f;
            // Opposite sub-millisecond Doppler motion approximates the
            // requested -3/+3 cent decorrelation without creating a pitched
            // child voice. Chorus remains disabled.
            var phase = Mathf.PI * 2f * .40f * frame / sampleRate +
                        (c == 0 ? 0f : Mathf.PI);
            var modulation = Mathf.Sin(phase) * .70f;
            var readPosition = doublerWrite - sampleRate *
                               (baseMs + modulation) / 1000f;
            while (readPosition < 0f) readPosition += delayFrames;
            var first = (int)readPosition;
            var second = (first + 1) % delayFrames;
            var doubled = Mathf.Lerp(doublerDelay[first * channels + c],
                doublerDelay[second * channels + c], readPosition - first);
            // Preserve the legacy control's restrained shadow. The player
            // Space macro reaches a clearly audible -8 dB side layer at its
            // top while the dry lead remains untouched in the center.
            var widthAmount = Mathf.Clamp01(wet / (macroWidth ? .12f : .05f));
            buffer[index] += doubled * (macroWidth ? .40f : .16f) *
                             widthAmount;
        }
        doublerWrite = (doublerWrite + 1) % delayFrames;
    }

    private void ApplyChorus(float[] buffer, int frame, float wet)
    {
        if (wet <= 0f) return;
        var delayFrames = chorusDelay.Length / channels;
        for (var c = 0; c < channels; c++)
        {
            var index = frame * channels + c;
            chorusDelay[chorusWrite * channels + c] = buffer[index];
            var phase = Mathf.PI * 2f * .7f * frame / sampleRate + c * 1.7f;
            var delayMs = 6f + Mathf.Sin(phase) * 4f;
            var readPosition = chorusWrite - sampleRate * delayMs / 1000f;
            while (readPosition < 0f) readPosition += delayFrames;
            var first = (int)readPosition;
            var second = (first + 1) % delayFrames;
            var voice = Mathf.Lerp(chorusDelay[first * channels + c],
                chorusDelay[second * channels + c], readPosition - first);
            buffer[index] = Mathf.Lerp(buffer[index], voice, wet);
        }
        chorusWrite = (chorusWrite + 1) % delayFrames;
    }

    private void ApplyShortDelay(float[] buffer, int frame, float wet)
    {
        if (wet <= 0f) return;
        var delayFrames = echoDelay.Length / channels;
        var offset = Mathf.RoundToInt(sampleRate * .065f);
        for (var c = 0; c < channels; c++)
        {
            var index = frame * channels + c;
            var read = (echoWrite - offset + delayFrames) % delayFrames;
            var delayed = echoDelay[read * channels + c];
            delayLow[c] += (delayed - delayLow[c]) * OnePole(6000f);
            var hpA = Mathf.Exp(-2f * Mathf.PI * 400f / sampleRate);
            var filtered = hpA * (delayHpY[c] + delayLow[c] - delayHpX[c]);
            delayHpX[c] = delayLow[c]; delayHpY[c] = filtered;
            buffer[index] += filtered * wet;
            echoDelay[echoWrite * channels + c] = buffer[index] + filtered * .05f;
        }
        echoWrite = (echoWrite + 1) % delayFrames;
    }

    private float ControlFormantHarshness(float x, int c, float amount)
    {
        dynamicLow4500[c] += (x - dynamicLow4500[c]) * OnePole(4500f);
        dynamicLow7000[c] += (x - dynamicLow7000[c]) * OnePole(7000f);
        var harshBand = dynamicLow7000[c] - dynamicLow4500[c];
        var level = Mathf.Abs(harshBand);
        var coefficient = level > dynamicEnvelope[c]
            ? 1f - Mathf.Exp(-1f / (.001f * sampleRate))
            : 1f - Mathf.Exp(-1f / (.040f * sampleRate));
        dynamicEnvelope[c] += (level - dynamicEnvelope[c]) * coefficient;
        var activity = Mathf.InverseLerp(.035f, .12f, dynamicEnvelope[c]);
        var gain = DbGain(Mathf.Lerp(0f, -4f, activity * amount));
        return x + harshBand * (gain - 1f);
    }

    private float DeEss(float x, int c, float amount)
    {
        deEssLow[c] += (x - deEssLow[c]) * OnePole(7500f);
        var sibilance = x - deEssLow[c];
        var level = Mathf.Abs(sibilance);
        var coefficient = level > deEssEnvelope[c]
            ? 1f - Mathf.Exp(-1f / (.001f * sampleRate))
            : 1f - Mathf.Exp(-1f / (.045f * sampleRate));
        deEssEnvelope[c] += (level - deEssEnvelope[c]) * coefficient;
        var activity = Mathf.InverseLerp(.045f, .13f, deEssEnvelope[c]);
        var reduction = DbGain(Mathf.Lerp(0f, -4f, activity * amount));
        return deEssLow[c] + sibilance * reduction;
    }

    private float Limit(float x, int c)
    {
        const float ceiling = .8912509f;
        limiterEnvelope[c] = Mathf.Max(Mathf.Abs(x), limiterEnvelope[c] *
            Mathf.Exp(-1f / (.060f * sampleRate)));
        var gain = limiterEnvelope[c] > ceiling ? ceiling / limiterEnvelope[c] : 1f;
        return Mathf.Clamp(x * gain, -ceiling, ceiling);
    }

    private float LimitMakeup(float x, int c)
    {
        const float ceiling = .8912509f;
        makeupLimiterEnvelope[c] = Mathf.Max(Mathf.Abs(x),
            makeupLimiterEnvelope[c] *
            Mathf.Exp(-1f / (.060f * sampleRate)));
        var gain = makeupLimiterEnvelope[c] > ceiling
            ? ceiling / makeupLimiterEnvelope[c] : 1f;
        return Mathf.Clamp(x * gain, -ceiling, ceiling);
    }

    private float OnePole(float frequency) => 1f - Mathf.Exp(-2f * Mathf.PI *
        Mathf.Clamp(frequency, 20f, sampleRate * .45f) / sampleRate);
    private static float DbGain(float db) => Mathf.Pow(10f, db / 20f);
    private static int NotePitchClass(string note)
    {
        switch (note)
        {
            case "C#": case "DB": return 1; case "D": return 2;
            case "D#": case "EB": return 3; case "E": return 4;
            case "F": return 5; case "F#": case "GB": return 6;
            case "G": return 7; case "G#": case "AB": return 8;
            case "A": return 9; case "A#": case "BB": return 10;
            case "B": return 11; default: return 0;
        }
    }

    private static StageBypass BypassEverything() => new StageBypass
    {
        gate = true, pitchCorrection = true, pitch = true, formant = true,
        correctiveEq = true, compressor = true, brightEq = true,
        saturation = true, clipper = true, bitCrusher = true, doubler = true,
        shortDelay = true, deEsser = true, limiter = true
    };

    private static StageBypass CleanChildProductionBypass(float tune,
        float crush, float width)
    {
        var bypass = BypassEverything();
        bypass.pitch = bypass.formant = false;
        bypass.pitchCorrection = tune <= .001f;
        if (crush > .001f)
            bypass.compressor = bypass.saturation = bypass.clipper = false;
        if (width > .001f) bypass.doubler = false;
        bypass.limiter = false;
        return bypass;
    }

    private static StageBypass MacroProductionBypass(float correction,
        float texture, float space, float voice)
    {
        var bypass = BypassEverything();
        bypass.pitchCorrection = correction <= .001f;
        var voiceActive = Mathf.Abs(voice - DefaultVoiceMacro) > .0201f;
        bypass.pitch = bypass.formant = !voiceActive;
        if (texture > .001f)
        {
            bypass.compressor = false;
            bypass.brightEq = false;
            bypass.saturation = false;
            bypass.clipper = false;
        }
        if (texture > .92f) bypass.bitCrusher = false;
        if (space > .001f) bypass.doubler = false;
        bypass.limiter = false;
        return bypass;
    }

    private void ClearStates()
    {
        var states = new[] { envelope, envelopeB, hpX, hpY,
            hpX2, hpY2, hpX3, hpY3,
            low250, low300, low650, low1200, nasalLow, nasalHigh,
            presenceLow, presenceHigh, edgeLow, edgeHigh, shelfLow,
            distortionLow, distortionHpX, distortionHpY, deEssLow,
            deEssEnvelope, dynamicLow4500, dynamicLow7000, dynamicEnvelope,
            expanderEnvelope, delayLow, delayHpX, delayHpY, held,
            limiterEnvelope, makeupLimiterEnvelope, gritEnvelope, gritLow,
            gritNoiseHigh, gritNoiseLow };
        foreach (var state in states) Array.Clear(state, 0, state.Length);
    }
}
