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
}
