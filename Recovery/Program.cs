using Biostar.Core.Devices;
using Biostar.Core.Session;
using Biostar.Infrastructure;

// Hands lighting back to the controller after an interrupted Studio session.
var profile = KnownDevices.BiostarB850MT2EDJ;

try
{
    using var deviceLock = DeviceLock.TryAcquire(profile)
        ?? throw new InvalidOperationException("Close Studio first.");
    using var connection = ControllerConnection.Open(profile, Console.WriteLine);

    Console.WriteLine("Before: " + connection.Guard.ReadState());
    Console.WriteLine("Close all RGB apps, Dynamic Lighting off. Type RESTORE to request autonomous mode:");
    if (Console.ReadLine() != "RESTORE") return;

    var packets = new LampArrayPackets(profile.Format, profile.ChannelBudget);
    var packet = packets.CreateBuffer();
    packets.Autonomous(packet, enabled: true);
    connection.Device.SendFeatureReport(packet);
    Thread.Sleep(200);

    string after = connection.Guard.ReadState();
    Console.WriteLine("After: " + after);
    Console.WriteLine(connection.Guard.IsReadyToStart(after)
        ? "Controller baseline restored. Check physical lighting."
        : "Expected baseline not restored. " + connection.Guard.ReadinessHint);
}
catch (Exception e)
{
    Console.Error.WriteLine(e);
    Environment.ExitCode = 1;
}
