using Aureole.Core.Audio;
using Xunit;

namespace Aureole.Tests;

public class AudioAnalyzerTests
{
    private const int SampleRate = 48_000;
    private const int ChunkSize = 480; // 10 ms, like a typical WASAPI buffer.

    /// <summary>Feeds <paramref name="signal"/>(t) for the given duration and returns the levels at the end.</summary>
    private static AudioLevels Feed(AudioAnalyzer analyzer, Func<double, double> signal, double startSeconds, double durationSeconds)
    {
        var chunk = new float[ChunkSize];
        int chunks = (int)(durationSeconds * SampleRate / ChunkSize);
        double now = startSeconds;
        for (int c = 0; c < chunks; c++)
        {
            for (int i = 0; i < ChunkSize; i++)
                chunk[i] = (float)signal(now + (double)i / SampleRate);
            now += (double)ChunkSize / SampleRate;
            analyzer.Process(chunk, now);
        }
        return analyzer.Read(now);
    }

    private static double Sine(double t, double hz, double amplitude = 0.5) => amplitude * Math.Sin(2 * Math.PI * hz * t);

    [Fact]
    public void FftFindsTheRightBin()
    {
        var real = new double[64];
        var imaginary = new double[64];
        for (int i = 0; i < 64; i++) real[i] = Math.Cos(2 * Math.PI * 5 * i / 64);

        Fft.Transform(real, imaginary);

        var magnitudes = real.Zip(imaginary, (r, im) => Math.Sqrt(r * r + im * im)).ToArray();
        Assert.Equal(5, Array.IndexOf(magnitudes, magnitudes.Take(32).Max()));
        Assert.Equal(32, magnitudes[5], 6);
    }

    [Fact]
    public void LowToneRaisesBassMoreThanTreble()
    {
        var analyzer = new AudioAnalyzer(SampleRate);
        // Establish a reference peak with broadband content first, then play only 80 Hz.
        Feed(analyzer, t => Sine(t, 80) + Sine(t, 4000), 0, 1);
        var levels = Feed(analyzer, t => Sine(t, 80), 1, 1);

        Assert.True(levels.Bass > 0.6, $"bass {levels.Bass}");
        Assert.True(levels.Treble < 0.2, $"treble {levels.Treble}");
    }

    [Fact]
    public void HighToneRaisesTrebleMoreThanBass()
    {
        var analyzer = new AudioAnalyzer(SampleRate);
        Feed(analyzer, t => Sine(t, 80) + Sine(t, 4000), 0, 1);
        var levels = Feed(analyzer, t => Sine(t, 4000), 1, 1);

        Assert.True(levels.Treble > 0.6, $"treble {levels.Treble}");
        Assert.True(levels.Bass < 0.2, $"bass {levels.Bass}");
    }

    [Fact]
    public void KickDrumPatternIsDetectedAsBeats()
    {
        var analyzer = new AudioAnalyzer(SampleRate);
        // 120 BPM: a 60 Hz thump decaying over 100 ms every 0.5 s, on top of a quiet hi-hat-like tone.
        double Kick(double t)
        {
            double since = t % 0.5;
            return Sine(t, 60, 0.8) * Math.Exp(-since / 0.05) + Sine(t, 6000, 0.05);
        }

        var levels = Feed(analyzer, Kick, 0, 8);

        // 16 kicks in 8 s; the first second only fills the history.
        Assert.InRange(levels.BeatCount, 12, 16);
    }

    [Fact]
    public void SteadyToneIsNotABeat()
    {
        var analyzer = new AudioAnalyzer(SampleRate);
        var levels = Feed(analyzer, t => Sine(t, 60), 0, 4);
        Assert.True(levels.BeatCount <= 1, $"beats {levels.BeatCount}");
    }

    [Fact]
    public void SilenceAndMissingDataFadeToZero()
    {
        var analyzer = new AudioAnalyzer(SampleRate);
        var playing = Feed(analyzer, t => Sine(t, 80) + Sine(t, 1000) + Sine(t, 4000), 0, 1);
        Assert.True(playing.Level > 0.3);

        // No more data arrives (WASAPI loopback goes quiet when nothing plays).
        var later = analyzer.Read(3);
        Assert.True(later.Level < 0.01 && later.Bass < 0.01 && later.Treble < 0.01);

        // Digital silence also brings the levels down.
        var silent = Feed(analyzer, _ => 0, 3, 2);
        Assert.True(silent.Level < 0.01);
    }

    [Fact]
    public void LevelsStayInRange()
    {
        var analyzer = new AudioAnalyzer(SampleRate);
        var random = new Random(7);
        var chunk = new float[ChunkSize];
        for (int c = 0; c < 500; c++)
        {
            for (int i = 0; i < ChunkSize; i++) chunk[i] = (float)(random.NextDouble() * 2 - 1);
            analyzer.Process(chunk, c * 0.01);
            var l = analyzer.Read(c * 0.01);
            foreach (double v in new[] { l.Level, l.Bass, l.Mid, l.Treble, l.Beat })
                Assert.InRange(v, 0, 1);
        }
    }

    [Fact]
    public void DemoSignalBeatsAt120Bpm()
    {
        Assert.Equal(20, AudioLevels.Demo(10.01).BeatCount);
        Assert.True(AudioLevels.Demo(10.01).Beat > 0.9);
        Assert.True(AudioLevels.Demo(10.4).Beat < 0.1);
    }

    [Fact]
    public void HigherSensitivityCatchesSofterKicks()
    {
        // A steady bass line with strong and soft kicks alternating every 0.5 s.
        static double Kicks(double t)
        {
            double since = t % 0.5;
            double amplitude = t % 1.0 < 0.5 ? 0.8 : 0.12;
            return Sine(t, 60, 0.25) + Sine(t, 60, amplitude) * Math.Exp(-since / 0.05);
        }

        int Beats(int sensitivity) => Feed(new AudioAnalyzer(SampleRate) { Sensitivity = sensitivity }, Kicks, 0, 12).BeatCount;

        Assert.True(Beats(10) > Beats(1), $"high {Beats(10)} vs low {Beats(1)}");
    }

    [Theory]
    [InlineData(-5, AudioAnalyzer.MinSensitivity)]
    [InlineData(5, 5)]
    [InlineData(99, AudioAnalyzer.MaxSensitivity)]
    public void SensitivityIsClamped(int value, int expected)
    {
        Assert.Equal(expected, new AudioAnalyzer(SampleRate) { Sensitivity = value }.Sensitivity);
    }
}
