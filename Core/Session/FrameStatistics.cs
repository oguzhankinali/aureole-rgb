using Biostar.Core.Colors;
using Biostar.Core.Configuration;

namespace Biostar.Core.Session;

/// <summary>Collects frame pacing numbers and turns them into a preview about twice per second.</summary>
internal sealed class FrameStatistics(double startMs)
{
    private const double PublishIntervalMs = 500;

    private readonly List<double> commitGaps = new(32);
    private double windowStart = startMs;
    private bool isFirst = true;
    private int frames;
    private int reports;
    private double work;

    public void CountReport() => reports++;

    public void AddCommitGap(double gapMs) => commitGaps.Add(gapMs);

    public void AddFrame(double workMs)
    {
        frames++;
        work += workMs;
    }

    public bool IsPublishDue(double nowMs) => isFirst || nowMs - windowStart >= PublishIntervalMs;

    public FramePreview Publish(double nowMs, Rgb[] colors, Settings settings)
    {
        double elapsed = Math.Max(1, nowMs - windowStart);
        var sorted = commitGaps.Order().ToArray();
        double p95 = sorted.Length == 0 ? 0 : sorted[(int)Math.Ceiling(sorted.Length * 0.95) - 1];
        double max = sorted.Length == 0 ? 0 : sorted[^1];

        var preview = new FramePreview(
            colors,
            settings.Layout,
            settings.Effect,
            Fps: isFirst ? 0 : frames * 1000 / elapsed,
            P95Gap: p95,
            MaxGap: max,
            MeanWork: frames == 0 ? 0 : work / frames,
            Reports: reports);

        windowStart = nowMs;
        isFirst = false;
        frames = 0;
        reports = 0;
        work = 0;
        commitGaps.Clear();
        return preview;
    }
}
