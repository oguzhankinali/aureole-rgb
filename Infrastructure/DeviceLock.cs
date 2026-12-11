using Biostar.Core.Devices;

namespace Biostar.Infrastructure;

/// <summary>Per-device named mutex so that Studio and Recovery never drive the same controller at once.</summary>
public sealed class DeviceLock : IDisposable
{
    private readonly Mutex mutex;

    private DeviceLock(Mutex mutex) => this.mutex = mutex;

    /// <summary>Returns null when another process already holds the lock.</summary>
    public static DeviceLock? TryAcquire(DeviceProfile profile)
    {
        var mutex = new Mutex(false, $"Local\\BiostarRgbStudio_{profile.VendorId:X4}_{profile.ProductId:X4}");
        bool owned;
        try
        {
            owned = mutex.WaitOne(0);
        }
        catch (AbandonedMutexException)
        {
            owned = true; // Previous owner crashed; the lock is ours now.
        }

        if (owned) return new DeviceLock(mutex);
        mutex.Dispose();
        return null;
    }

    public void Dispose()
    {
        mutex.ReleaseMutex();
        mutex.Dispose();
    }
}
