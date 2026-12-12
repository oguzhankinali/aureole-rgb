using Aureole.Core.Colors;
using Aureole.Core.Screen;

namespace Aureole.Infrastructure;

/// <summary>
/// While started, looks at the primary screen about 10 times per second and keeps the smoothed edge colors
/// available as <see cref="Current"/>. Only a few averaged colors are kept; no screenshot is stored or sent.
/// </summary>
public sealed class ScreenColorMonitor(Action<string> log) : IDisposable
{
    private const int ThumbnailWidth = 96;
    private const int ThumbnailHeight = 54;
    private const int SmoothingRate = 30;   // The colors ease toward the target this many times per second.
    private const int TicksPerCapture = 3;   // The screen itself is copied only every third tick (about 10 times per second).

    private readonly object sync = new();
    private CancellationTokenSource? cancel;
    private Thread? thread;
    private ScreenColors current;

    public bool IsRunning { get { lock (sync) return thread != null; } }

    public ScreenColors Current { get { lock (sync) return current; } }

    public void Start()
    {
        lock (sync)
        {
            if (thread != null) return;

            cancel = new CancellationTokenSource();
            var token = cancel.Token;
            thread = new Thread(() => Run(token)) { IsBackground = true, Name = "Aureole screen colors", Priority = ThreadPriority.BelowNormal };
            thread.Start();
        }
    }

    public void Stop()
    {
        Thread? finished;
        lock (sync)
        {
            if (thread == null) return;

            cancel!.Cancel();
            finished = thread;
            thread = null;
            current = default;
        }

        finished.Join(TimeSpan.FromSeconds(2));
    }

    public void Dispose() => Stop();

    private void Run(CancellationToken token)
    {
        try
        {
            using var capture = new ScreenCapture(ThumbnailWidth, ThumbnailHeight);
            var smoother = new ScreenSmoother();
            var black = new ColorF[ScreenColors.SectorCount];
            var clock = System.Diagnostics.Stopwatch.StartNew();
            double last = 0;
            bool reportedFailure = false;
            int tick = 0;
            var target = black;

            while (!token.WaitHandle.WaitOne(1000 / SmoothingRate))
            {
                if (tick++ % TicksPerCapture == 0)
                {
                    bool grabbed = capture.TryGrab();
                    if (!grabbed && !reportedFailure)
                    {
                        log("Screen colors: Windows refused to copy the screen (secure desktop?). The lights fade to black until it works again.");
                        reportedFailure = true;
                    }
                    else if (grabbed) reportedFailure = false;

                    target = grabbed ? ScreenAnalyzer.Sectors(capture.Pixels, ThumbnailWidth, ThumbnailHeight, capture.Stride) : black;
                }

                double now = clock.Elapsed.TotalSeconds;
                var smoothed = smoother.Update(target, now - last);
                last = now;

                lock (sync)
                {
                    if (!token.IsCancellationRequested) current = new ScreenColors(smoothed);
                }
            }
        }
        catch (Exception error)
        {
            log($"Screen colors stopped: {error.Message}");
            lock (sync)
            {
                current = default;
                thread = null;
            }
        }
    }
}
