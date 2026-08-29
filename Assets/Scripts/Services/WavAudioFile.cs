using System;
using System.IO;
using System.Text;
using UnityEngine;

public static class WavAudioFile
{
    public static void Write(AudioClip clip, string path)
    {
        if (clip == null)
            throw new InvalidOperationException("没有人声 Take");

        var samples = new float[clip.samples * clip.channels];
        if (!clip.GetData(samples, 0))
            throw new InvalidOperationException("无法读取人声采样");

        WritePcm16(samples, clip.channels, clip.frequency, path);
    }

    // AudioClip.GetData must stay on Unity's main thread. Callers that need a
    // responsive UI can copy there, then encode and write these plain samples
    // on a worker thread with WriteSamples.
    public static float[] CopySamples(AudioClip clip)
    {
        if (clip == null)
            throw new InvalidOperationException("没有人声 Take");
        var samples = new float[clip.samples * clip.channels];
        if (!clip.GetData(samples, 0))
            throw new InvalidOperationException("无法读取人声采样");
        return samples;
    }

    public static void WriteSamples(float[] samples, int channels,
        int sampleRate, string path)
    {
        WritePcm16(samples, channels, sampleRate, path);
    }

    public static void WriteMix(AudioClip beat, float beatGain,
        AudioClip vocal, float vocalGain, float vocalOffset, string path)
    {
        if (beat == null && vocal == null)
            throw new InvalidOperationException("没有可导出的音频");

        var sampleRate = Math.Max(beat != null ? beat.frequency : 0,
            vocal != null ? vocal.frequency : 0);
        var channels = Math.Max(beat != null ? beat.channels : 0,
            vocal != null ? vocal.channels : 0);
        if (sampleRate <= 0 || channels <= 0)
            throw new InvalidOperationException("音频格式无效");

        var beatSamples = ReadSamples(beat, "Beat");
        var vocalSamples = ReadSamples(vocal, "人声");
        // This mirrors archive playback: a negative offset skips the start of
        // the vocal, while a positive offset inserts silence before it. Keep
        // the timeline in integer frames so float precision cannot append an
        // accidental silent sample to the exported WAV.
        var beatFrameCount = ResampledFrameCount(beat, sampleRate);
        var vocalFrameCount = ResampledFrameCount(vocal, sampleRate);
        var vocalStartFrame = (int)Math.Round(vocalOffset * sampleRate,
            MidpointRounding.AwayFromZero);
        var frameCount = Math.Max(1, Math.Max(beatFrameCount,
            vocal != null ? vocalStartFrame + vocalFrameCount : 0));
        var mix = new float[frameCount * channels];
        for (var frame = 0; frame < frameCount; frame++)
        {
            var time = (double)frame / sampleRate;
            for (var channel = 0; channel < channels; channel++)
            {
                var value = SampleAt(beat, beatSamples, time, channel) *
                            beatGain;
                value += SampleAt(vocal, vocalSamples,
                    (double)(frame - vocalStartFrame) / sampleRate,
                    channel) * vocalGain;
                mix[frame * channels + channel] = Mathf.Clamp(value, -1f, 1f);
            }
        }

        WritePcm16(mix, channels, sampleRate, path);
    }

    private static int ResampledFrameCount(AudioClip clip, int sampleRate)
    {
        if (clip == null) return 0;
        return (int)Math.Ceiling(clip.samples *
            (double)sampleRate / clip.frequency);
    }

    private static float[] ReadSamples(AudioClip clip, string label)
    {
        if (clip == null) return null;
        var samples = new float[clip.samples * clip.channels];
        if (!clip.GetData(samples, 0))
            throw new InvalidOperationException($"无法读取{label}采样");
        return samples;
    }

    private static float SampleAt(AudioClip clip, float[] samples,
        double time, int outputChannel)
    {
        if (clip == null || samples == null || time < 0d ||
            time >= clip.length)
            return 0f;

        var position = time * clip.frequency;
        var firstFrame = Math.Min((int)position, clip.samples - 1);
        var secondFrame = Math.Min(firstFrame + 1, clip.samples - 1);
        var blend = (float)(position - firstFrame);
        var sourceChannel = clip.channels == 1
            ? 0 : outputChannel % clip.channels;
        var first = samples[firstFrame * clip.channels + sourceChannel];
        var second = samples[secondFrame * clip.channels + sourceChannel];
        return Mathf.Lerp(first, second, blend);
    }

    private static void WritePcm16(float[] samples, int channels,
        int sampleRate, string path)
    {
        if (samples == null || samples.Length == 0 || channels <= 0 ||
            sampleRate <= 0)
            throw new InvalidOperationException("音频采样无效");

        using (var writer = new BinaryWriter(File.Open(path, FileMode.Create)))
        {
            var dataSize = samples.Length * 2;
            writer.Write(Encoding.ASCII.GetBytes("RIFF"));
            writer.Write(36 + dataSize);
            writer.Write(Encoding.ASCII.GetBytes("WAVE"));
            writer.Write(Encoding.ASCII.GetBytes("fmt "));
            writer.Write(16);
            writer.Write((short)1);
            writer.Write((short)channels);
            writer.Write(sampleRate);
            writer.Write(sampleRate * channels * 2);
            writer.Write((short)(channels * 2));
            writer.Write((short)16);
            writer.Write(Encoding.ASCII.GetBytes("data"));
            writer.Write(dataSize);
            for (var index = 0; index < samples.Length; index++)
            {
                // Keep this method free of Unity API calls so it is safe to
                // run on a worker thread.
                var value = (int)Math.Round(samples[index] * 32767f,
                    MidpointRounding.ToEven);
                value = Math.Max(short.MinValue,
                    Math.Min(short.MaxValue, value));
                writer.Write((short)value);
            }
        }
    }

    public static AudioClip Read(string path, string clipName)
    {
        if (string.IsNullOrWhiteSpace(path) || !File.Exists(path)) return null;

        using (var reader = new BinaryReader(File.OpenRead(path)))
        {
            if (ReadFourCc(reader) != "RIFF") return null;
            reader.ReadInt32();
            if (ReadFourCc(reader) != "WAVE") return null;

            short format = 0;
            short channels = 0;
            var sampleRate = 0;
            short bitsPerSample = 0;
            byte[] pcm = null;
            while (reader.BaseStream.Position + 8 <= reader.BaseStream.Length)
            {
                var chunkId = ReadFourCc(reader);
                var chunkSize = reader.ReadInt32();
                if (chunkSize < 0 ||
                    reader.BaseStream.Position + chunkSize >
                    reader.BaseStream.Length)
                    return null;
                var nextChunk = reader.BaseStream.Position + chunkSize;
                if (chunkId == "fmt " && chunkSize >= 16)
                {
                    format = reader.ReadInt16();
                    channels = reader.ReadInt16();
                    sampleRate = reader.ReadInt32();
                    reader.ReadInt32();
                    reader.ReadInt16();
                    bitsPerSample = reader.ReadInt16();
                }
                else if (chunkId == "data")
                {
                    pcm = reader.ReadBytes(chunkSize);
                }
                reader.BaseStream.Position = nextChunk + (chunkSize & 1);
            }

            if (format != 1 || channels <= 0 || sampleRate <= 0 ||
                bitsPerSample != 16 || pcm == null || pcm.Length < channels * 2)
                return null;
            var sampleValues = new float[pcm.Length / 2];
            for (var index = 0; index < sampleValues.Length; index++)
            {
                var value = (short)(pcm[index * 2] |
                                    pcm[index * 2 + 1] << 8);
                sampleValues[index] = value / 32768f;
            }
            var frameCount = sampleValues.Length / channels;
            if (frameCount <= 0) return null;
            var clip = AudioClip.Create(clipName, frameCount, channels,
                sampleRate, false);
            return clip.SetData(sampleValues, 0) ? clip : null;
        }
    }

    private static string ReadFourCc(BinaryReader reader)
    {
        return Encoding.ASCII.GetString(reader.ReadBytes(4));
    }
}
