using Microsoft.Win32;

namespace Biostar.Infrastructure;

/// <summary>
/// Starts the app when the current user signs in, using the per-user Run key. Needs no administrator
/// rights and touches nothing outside the current user's registry hive.
/// </summary>
public sealed class StartupRegistration(string valueName, string runKeyPath = StartupRegistration.DefaultRunKeyPath)
{
    public const string DefaultRunKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Run";

    public bool IsEnabled
    {
        get
        {
            using var key = Registry.CurrentUser.OpenSubKey(runKeyPath);
            return key?.GetValue(valueName) is string;
        }
    }

    public void Enable(string command)
    {
        using var key = Registry.CurrentUser.CreateSubKey(runKeyPath);
        key.SetValue(valueName, command, RegistryValueKind.String);
    }

    public void Disable()
    {
        using var key = Registry.CurrentUser.OpenSubKey(runKeyPath, writable: true);
        key?.DeleteValue(valueName, throwOnMissingValue: false);
    }
}
