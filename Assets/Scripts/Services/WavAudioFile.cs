using System;
using System.IO;
using System.Text;
using UnityEngine;

internal static class WavAudioFile
{
    public static void Write(AudioClip clip, string path)
    {
        if (clip == null)
            throw new InvalidOperationException("没有人声 Take");

        var samples = new float[clip.samples * clip.channels];
        if (!clip.GetData(samples, 0))
            throw new InvalidOperationException("无法读取人声采样");

        using (var writer = new BinaryWriter(File.Open(path, FileMode.Create)))
        {
            var dataSize = samples.Length * 2;
            writer.Write(Encoding.ASCII.GetBytes("RIFF"));
            writer.Write(36 + dataSize);
            writer.Write(Encoding.ASCII.GetBytes("WAVE"));
            writer.Write(Encoding.ASCII.GetBytes("fmt "));
            writer.Write(16);
            writer.Write((short)1);
            writer.Write((short)clip.channels);
            writer.Write(clip.frequency);
            writer.Write(clip.frequency * clip.channels * 2);
            writer.Write((short)(clip.channels * 2));
            writer.Write((short)16);
            writer.Write(Encoding.ASCII.GetBytes("data"));
            writer.Write(dataSize);
            for (var index = 0; index < samples.Length; index++)
            {
                var value = Mathf.Clamp(
                    Mathf.RoundToInt(samples[index] * 32767f),
                    short.MinValue, short.MaxValue);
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
