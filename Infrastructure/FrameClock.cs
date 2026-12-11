using System.Diagnostics;
using System.Runtime.InteropServices;
using Biostar.Core.Session;
using Microsoft.Win32.SafeHandles;

namespace Biostar.Infrastructure;

/// <summary>
/// Frame clock with sub-millisecond precision. Uses a Windows high-resolution waitable timer for
/// most of the wait and spins for the last millisecond. Falls back to Sleep/spin if the timer fails.
/// </summary>
internal sealed class FrameClock : IFrameClock, IDisposable
{
    private const double SpinMs = 1.0;
    private const uint CreateHighResolutionTimer = 0x2;
    private const uint TimerAllAccess = 0x00100002;

    private readonly Stopwatch stopwatch = Stopwatch.StartNew();
    private readonly CancellationToken token;
    private readonly Action<string> log;
    private NativeWaitHandle? timer;
    private WaitHandle[]? timerOrCancel;

    public FrameClock(CancellationToken token, Action<string> log)
    {
        this.token = token;
        this.log = log;
        try
        {
            var handle = CreateWaitableTimerExW(IntPtr.Zero, null, CreateHighResolutionTimer, TimerAllAccess);
            if (handle.IsInvalid)
            {
                int error = Marshal.GetLastWin32Error();
                handle.Dispose();
                Log($"High-resolution timer unavailable ({error}); fallback.");
                return;
            }

            timer = new NativeWaitHandle(handle);
            timerOrCancel = [timer, token.WaitHandle];
            Log("High-resolution waitable timer enabled.");
        }
        catch (Exception e)
        {
            DisableTimer("Timer unavailable: " + e.Message);
        }
    }

    public double NowMs => stopwatch.ElapsedTicks * 1000.0 / Stopwatch.Frequency;

    public bool WaitUntil(double targetMs, bool cancellable = true)
    {
        while (true)
        {
            if (cancellable && token.IsCancellationRequested) return false;
            double remaining = targetMs - NowMs;
            if (remaining <= 0) return true;

            if (timer != null && remaining > SpinMs + 0.3)
            {
                if (!WaitOnTimer(remaining, cancellable)) return false;
            }
            else if (timer == null && remaining > 16)
            {
                int sleepMs = (int)Math.Clamp(Math.Floor(remaining - 15), 1, 100);
                if (cancellable)
                {
                    if (token.WaitHandle.WaitOne(sleepMs)) return false;
                }
                else
                {
                    Thread.Sleep(sleepMs);
                }
            }
            else
            {
                Thread.SpinWait(48);
                if (timer == null) Thread.Yield();
            }
        }
    }

    public void Dispose() => timer?.Dispose();

    /// <summary>Returns false only when cancelled.</summary>
    private bool WaitOnTimer(double remainingMs, bool cancellable)
    {
        long due = -Math.Max(1, (long)((remainingMs - SpinMs) * 10_000)); // Relative time in 100 ns units.
        if (!SetWaitableTimer(timer!.SafeWaitHandle, ref due, 0, IntPtr.Zero, IntPtr.Zero, false))
        {
            DisableTimer("SetWaitableTimer failed: " + Marshal.GetLastWin32Error());
            return true;
        }

        // Never wait indefinitely for a failed or unsignalled OS timer.
        int timeoutMs = (int)Math.Clamp(Math.Ceiling(remainingMs) + 25, 1, 1000);
        if (cancellable)
        {
            int result = WaitHandle.WaitAny(timerOrCancel!, timeoutMs);
            if (result == 1) return false;
            if (result == WaitHandle.WaitTimeout) DisableTimer("Timer wait timed out");
        }
        else if (!timer.WaitOne(timeoutMs))
        {
            DisableTimer("Timer wait timed out");
        }
        return true;
    }

    private void DisableTimer(string reason)
    {
        timer?.Dispose();
        timer = null;
        timerOrCancel = null;
        Log(reason + "; fallback.");
    }

    private void Log(string message)
    {
        try { log(message); }
        catch { /* Logging must not affect timing. */ }
    }

    private sealed class NativeWaitHandle : WaitHandle
    {
        public NativeWaitHandle(SafeWaitHandle handle) => SafeWaitHandle = handle;
    }

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, ExactSpelling = true, SetLastError = true)]
    private static extern SafeWaitHandle CreateWaitableTimerExW(IntPtr attributes, string? name, uint flags, uint access);

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetWaitableTimer(SafeWaitHandle timer, ref long due, int period, IntPtr callback, IntPtr argument,
        [MarshalAs(UnmanagedType.Bool)] bool resume);
}
