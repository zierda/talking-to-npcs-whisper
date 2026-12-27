using System;
using System.IO;

namespace WhisperNpc
{
    /// <summary>Minimal 16-bit PCM WAV save/load, enough for recording test clips.</summary>
    public static class WavUtility
    {
        public static void Save(string path, float[] samples, int frequency, int channels)
        {
            using (var w = new BinaryWriter(File.Create(path)))
            {
                int dataBytes = samples.Length * 2;
                w.Write(new[] { 'R', 'I', 'F', 'F' });
                w.Write(36 + dataBytes);
                w.Write(new[] { 'W', 'A', 'V', 'E', 'f', 'm', 't', ' ' });
                w.Write(16);                          // fmt chunk size
                w.Write((short)1);                    // PCM
                w.Write((short)channels);
                w.Write(frequency);
                w.Write(frequency * channels * 2);    // byte rate
                w.Write((short)(channels * 2));       // block align
                w.Write((short)16);                   // bits per sample
                w.Write(new[] { 'd', 'a', 't', 'a' });
                w.Write(dataBytes);
                foreach (var s in samples)
                {
                    float c = s < -1f ? -1f : (s > 1f ? 1f : s);
                    w.Write((short)(c * short.MaxValue));
                }
            }
        }

        public static float[] Load(string path, out int frequency, out int channels)
        {
            using (var r = new BinaryReader(File.OpenRead(path)))
            {
                if (new string(r.ReadChars(4)) != "RIFF") throw new InvalidDataException("Not a RIFF file: " + path);
                r.ReadInt32();
                if (new string(r.ReadChars(4)) != "WAVE") throw new InvalidDataException("Not a WAVE file: " + path);

                frequency = 16000; channels = 1;
                short bits = 16;
                while (r.BaseStream.Position < r.BaseStream.Length)
                {
                    var id = new string(r.ReadChars(4));
                    int size = r.ReadInt32();
                    if (id == "fmt ")
                    {
                        short format = r.ReadInt16();
                        channels = r.ReadInt16();
                        frequency = r.ReadInt32();
                        r.ReadInt32(); r.ReadInt16();
                        bits = r.ReadInt16();
                        if (format != 1 || bits != 16)
                            throw new InvalidDataException($"Only 16-bit PCM supported ({path})");
                        r.BaseStream.Seek(size - 16, SeekOrigin.Current);
                    }
                    else if (id == "data")
                    {
                        int n = size / 2;
                        var samples = new float[n];
                        for (int i = 0; i < n; i++) samples[i] = r.ReadInt16() / (float)short.MaxValue;
                        return samples;
                    }
                    else r.BaseStream.Seek(size + (size & 1), SeekOrigin.Current);
                }
                throw new InvalidDataException("No data chunk in " + path);
            }
        }

        public static float Rms(float[] samples)
        {
            if (samples == null || samples.Length == 0) return 0f;
            double sum = 0;
            foreach (var s in samples) sum += s * s;
            return (float)Math.Sqrt(sum / samples.Length);
        }
    }
}
