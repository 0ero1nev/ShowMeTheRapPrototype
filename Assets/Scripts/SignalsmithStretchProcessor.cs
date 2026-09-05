using System;
using System.Runtime.InteropServices;

/// <summary>Managed bridge to the vendored Signalsmith Stretch 1.3.2 native
/// plug-in. Processing is exact-length and offline; managed buffers are owned
/// by HyperVocalEffect, while the native stretcher is allocated once per
/// complete vocal render.</summary>
public static class SignalsmithStretchProcessor
{
    // Versioned name ensures Unity cannot retain an older dylib image after a
    // native ABI update during an Editor session.
    private const string Library = "libSignalsmithStretchUnityV2.dylib";

    [StructLayout(LayoutKind.Sequential)]
    public struct Diagnostics
    {
        public int inputLatency;
        public int outputLatency;
        public int blockSamples;
        public int intervalSamples;
        public int instanceCreations;
        public int presetCalls;
        public int transposeCalls;
        public int formantCalls;
        public float peak;
        public float rms;
        public long abovePositiveOne;
        public long belowNegativeOne;
        public long nonFinite;
    }

    [DllImport(Library, EntryPoint = "sm_stretch_process_diagnostic",
        ExactSpelling = true, CallingConvention = CallingConvention.Cdecl)]
    private static extern int sm_stretch_process_diagnostic(
        [In] float[] input, int frameCount, int channels, int sampleRate,
        float pitchSemitones, float formantSemitones, float formantBaseHz,
        int compensatePitch, [Out] float[] output,
        ref Diagnostics diagnostics);

    [DllImport(Library, CallingConvention = CallingConvention.Cdecl)]
    private static extern int sm_stretch_version_major();
    [DllImport(Library, CallingConvention = CallingConvention.Cdecl)]
    private static extern int sm_stretch_version_minor();
    [DllImport(Library, CallingConvention = CallingConvention.Cdecl)]
    private static extern int sm_stretch_version_patch();

    public const string Commit =
        "57b93f4e9206a089a45387eaa39bdc9f310d3308";

    public static string Version
    {
        get
        {
            try
            {
                return $"{sm_stretch_version_major()}." +
                       $"{sm_stretch_version_minor()}." +
                       $"{sm_stretch_version_patch()}";
            }
            catch (Exception)
            {
                return "unavailable";
            }
        }
    }

    public static bool Process(float[] input, float[] output, int frameCount,
        int channels, int sampleRate, float pitchSemitones,
        float formantSemitones, float formantBaseHz, bool compensatePitch,
        out int resultCode, out Diagnostics diagnostics)
    {
        resultCode = -100;
        diagnostics = default;
        if (input == null || output == null || frameCount <= 0 ||
            channels < 1 || channels > 2 ||
            input.Length < frameCount * channels ||
            output.Length < frameCount * channels)
            return false;
        try
        {
            resultCode = sm_stretch_process_diagnostic(input, frameCount,
                channels,
                sampleRate, pitchSemitones, formantSemitones, formantBaseHz,
                compensatePitch ? 1 : 0, output, ref diagnostics);
            return resultCode == 0;
        }
        catch (DllNotFoundException)
        {
            resultCode = -101;
            return false;
        }
        catch (EntryPointNotFoundException)
        {
            resultCode = -102;
            return false;
        }
    }
}
