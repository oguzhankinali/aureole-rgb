namespace Aureole.Core.Audio;

/// <summary>
/// Snapshot of what is currently playing, normalized for lighting. All levels are 0..1.
/// No audio samples are kept; only these numbers leave the analyzer.
/// </summary>
/// <param name="Level">Overall loudness.</param>
/// <param name="Bass">Roughly 20–250 Hz.</param>
/// <param name="Mid">Roughly 250–2000 Hz.</param>
/// <param name="Treble">Roughly 2–8 kHz.</param>
/// <param name="Beat">1 right on a detected beat, decaying quickly afterwards.</param>
/// <param name="BeatCount">Number of beats detected so far; lets effects change color per beat.</param>
/// <param name="SecondsSinceBeat">Time since the last beat (large when there has been none).</param>
public readonly record struct AudioLevels(
    double Level,
    double Bass,
    double Mid,
    double Treble,
    double Beat,
    int BeatCount,
    double SecondsSinceBeat)
{
    public static readonly AudioLevels Silence = new(0, 0, 0, 0, 0, 0, 1e6);

    /// <summary>
    /// A synthetic 120 BPM signal so music effects can be previewed without audio.
    /// Pure function of time, like the effects themselves.
    /// </summary>
    public static AudioLevels Demo(double seconds)
    {
        const double beatInterval = 0.5;
        double sinceBeat = seconds - Math.Floor(seconds / beatInterval) * beatInterval;
        double beat = Math.Exp(-sinceBeat / 0.12);
        double bass = 0.25 + 0.7 * beat;
        double mid = 0.45 + 0.25 * Math.Sin(seconds * 2.1);
        double offBeat = Math.Exp(-Math.Pow((sinceBeat - 0.25) / 0.05, 2));
        double treble = 0.3 + 0.25 * Math.Sin(seconds * 5.3 + 1) + 0.2 * offBeat;
        double level = (bass + mid + treble) / 3;
        return new AudioLevels(level, bass, mid, Math.Clamp(treble, 0, 1), beat, (int)(seconds / beatInterval), sinceBeat);
    }
}
