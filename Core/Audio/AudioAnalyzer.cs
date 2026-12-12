namespace Aureole.Core.Audio;

/// <summary>
/// Turns a stream of mono samples into <see cref="AudioLevels"/>: FFT band energies with automatic
/// gain, attack/release smoothing and simple bass-onset beat detection.
/// Thread-safe: <see cref="Process"/> runs on the capture thread, <see cref="Read"/> on any other.
/// Samples are analyzed and discarded; nothing is recorded.
/// </summary>
public sealed class AudioAnalyzer
{
    public const int WindowSize = 1024;

    private const double SilenceRms = 1e-4;
    private const double StaleAfterSeconds = 0.25;   // WASAPI loopback sends nothing while silent.
    private const double StaleFadeSeconds = 0.3;
    private const double ThresholdAtDefault = 1.45;  // Bass must exceed its recent average by this factor.
    private const double ThresholdPerStep = 0.06;    // Each sensitivity step changes the factor by this much.
    public const int MinSensitivity = 1, MaxSensitivity = 10, DefaultSensitivity = 5;
    private const double MinBeatLevel = 0.3;
    private const double MinBeatIntervalSeconds = 0.28;
    private const int BeatHistoryLength = 100;       // About one second of analysis steps.

    private readonly object sync = new();
    private readonly int sampleRate;
    private readonly double[] ring = new double[WindowSize];
    private readonly double[] hann = new double[WindowSize];
    private readonly double[] real = new double[WindowSize];
    private readonly double[] imaginary = new double[WindowSize];
    private readonly Queue<double> bassHistory = new();
    private readonly BandTracker level = new(), bass = new(), mid = new(), treble = new();

    private int writeIndex;
    private double lastDataSeconds = double.NegativeInfinity;
    private double lastBeatSeconds = double.NegativeInfinity;
    private int beatCount;
    private int sensitivity = DefaultSensitivity;

    public AudioAnalyzer(int sampleRate)
    {
        if (sampleRate < 8000) throw new ArgumentOutOfRangeException(nameof(sampleRate));
        this.sampleRate = sampleRate;
        for (int i = 0; i < WindowSize; i++)
            hann[i] = 0.5 - 0.5 * Math.Cos(2 * Math.PI * i / (WindowSize - 1));
    }

    /// <summary>How easily a bass hit counts as a beat (1 = only strong hits, 10 = even soft ones).</summary>
    public int Sensitivity
    {
        get { lock (sync) return sensitivity; }
        set { lock (sync) sensitivity = Math.Clamp(value, MinSensitivity, MaxSensitivity); }
    }

    /// <summary>Adds newly captured samples (mono, -1..1) and updates the levels.</summary>
    public void Process(ReadOnlySpan<float> samples, double nowSeconds)
    {
        if (samples.IsEmpty) return;
        lock (sync)
        {
            foreach (float sample in samples)
            {
                ring[writeIndex] = sample;
                writeIndex = (writeIndex + 1) % WindowSize;
            }
            Analyze(nowSeconds);
            lastDataSeconds = nowSeconds;
        }
    }

    /// <summary>Current levels; they fade to silence when no audio has arrived recently.</summary>
    public AudioLevels Read(double nowSeconds)
    {
        lock (sync)
        {
            double stale = nowSeconds - lastDataSeconds - StaleAfterSeconds;
            double fade = stale <= 0 ? 1 : Math.Exp(-stale / StaleFadeSeconds);
            double sinceBeat = nowSeconds - lastBeatSeconds;
            double beat = double.IsFinite(sinceBeat) ? Math.Exp(-Math.Max(0, sinceBeat) / 0.15) : 0;

            return new AudioLevels(
                level.Value * fade,
                bass.Value * fade,
                mid.Value * fade,
                treble.Value * fade,
                beat,
                beatCount,
                double.IsFinite(sinceBeat) ? sinceBeat : AudioLevels.Silence.SecondsSinceBeat);
        }
    }

    private void Analyze(double nowSeconds)
    {
        double sumSquares = 0;
        for (int i = 0; i < WindowSize; i++)
        {
            double sample = ring[(writeIndex + i) % WindowSize]; // Oldest sample first.
            sumSquares += sample * sample;
            real[i] = sample * hann[i];
            imaginary[i] = 0;
        }

        double rms = Math.Sqrt(sumSquares / WindowSize);
        if (rms < SilenceRms)
        {
            level.Update(0);
            bass.Update(0);
            mid.Update(0);
            treble.Update(0);
            return;
        }

        Fft.Transform(real, imaginary);
        double bassEnergy = BandEnergy(20, 250);
        level.Update(rms);
        bass.Update(bassEnergy);
        mid.Update(BandEnergy(250, 2000));
        treble.Update(BandEnergy(2000, 8000));
        DetectBeat(bassEnergy, nowSeconds);
    }

    private double BandEnergy(double lowHz, double highHz)
    {
        double binHz = (double)sampleRate / WindowSize;
        int first = Math.Max(1, (int)Math.Round(lowHz / binHz));
        int last = Math.Min(WindowSize / 2 - 1, (int)Math.Round(highHz / binHz));
        if (last < first) return 0;

        double sum = 0;
        for (int i = first; i <= last; i++)
            sum += real[i] * real[i] + imaginary[i] * imaginary[i];
        return Math.Sqrt(sum / (last - first + 1));
    }

    private void DetectBeat(double bassEnergy, double nowSeconds)
    {
        double average = bassHistory.Count == 0 ? bassEnergy : bassHistory.Average();
        bassHistory.Enqueue(bassEnergy);
        if (bassHistory.Count > BeatHistoryLength) bassHistory.Dequeue();

        bool onset = bassHistory.Count >= 10
                     && bassEnergy > average * (ThresholdAtDefault + (DefaultSensitivity - sensitivity) * ThresholdPerStep)
                     && bass.Value > MinBeatLevel
                     && nowSeconds - lastBeatSeconds > MinBeatIntervalSeconds;
        if (!onset) return;

        beatCount++;
        lastBeatSeconds = nowSeconds;
    }

    /// <summary>Automatic gain (decaying peak) plus fast-attack / slow-release smoothing for one band.</summary>
    private sealed class BandTracker
    {
        private const double PeakDecay = 0.998;  // Per analysis step; about 3.5 s half-life at 100 steps/s.
        private const double Attack = 0.6;
        private const double Release = 0.15;

        private double peak;

        public double Value { get; private set; }

        public void Update(double raw)
        {
            peak = Math.Max(raw, peak * PeakDecay);
            double target = peak > 1e-12 ? Math.Clamp(raw / peak, 0, 1) : 0;
            Value += (target - Value) * (target > Value ? Attack : Release);
        }
    }
}
