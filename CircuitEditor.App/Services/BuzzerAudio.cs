using System.IO;
using System.Media;

namespace CircuitEditor.App.Services;

internal sealed class BuzzerAudio : IBuzzerAudio, IDisposable
{
    private const int SampleRate = 48_000;
    private const short SampleAmplitude = 2_400;
    private const int HighestAudibleFrequency = 20_000;
    private SoundPlayer? player;
    private MemoryStream? wave;
    private int currentFrequency;

    public void SetFrequency(int frequency)
    {
        if (frequency is < 1 or > HighestAudibleFrequency) frequency = 0;
        if (frequency == currentFrequency) return;
        Dispose();
        currentFrequency = frequency;
        if (frequency == 0) return;

        wave = CreateWave(frequency);
        player = new SoundPlayer(wave);
        try
        {
            player.PlayLooping();
        }
        catch (InvalidOperationException)
        {
            Dispose();
            currentFrequency = frequency;
        }
    }

    private static MemoryStream CreateWave(int frequency)
    {
        // Keep an integer number of periods so looping does not introduce a discontinuity.
        var cycles = Math.Max(1, frequency / 20);
        var samples = (int)Math.Round((double)SampleRate * cycles / frequency);
        var bytes = samples * sizeof(short);
        var stream = new MemoryStream(44 + bytes);
        using var writer = new BinaryWriter(stream, System.Text.Encoding.ASCII, leaveOpen: true);
        writer.Write("RIFF"u8);
        writer.Write(36 + bytes);
        writer.Write("WAVEfmt "u8);
        writer.Write(16);
        writer.Write((short)1); // PCM
        writer.Write((short)1); // Mono
        writer.Write(SampleRate);
        writer.Write(SampleRate * sizeof(short));
        writer.Write((short)sizeof(short));
        writer.Write((short)(sizeof(short) * 8));
        writer.Write("data"u8);
        writer.Write(bytes);
        for (var i = 0; i < samples; i++)
            writer.Write((short)(SampleAmplitude * Math.Sin(Math.Tau * cycles * i / samples)));
        stream.Position = 0;
        return stream;
    }

    public void Dispose()
    {
        player?.Stop();
        player?.Dispose();
        player = null;
        wave?.Dispose();
        wave = null;
        currentFrequency = 0;
    }
}
