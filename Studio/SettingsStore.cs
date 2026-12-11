using System.IO;
using System.Text.Json;
using Biostar.Core.Configuration;
using Biostar.Core.Devices;

namespace Biostar.Studio;

/// <summary>Loads and saves settings.json, importing v1.2 settings on first run.</summary>
internal sealed class SettingsStore(DeviceProfile profile, string directory)
{
    private static readonly JsonSerializerOptions WriteOptions = new() { WriteIndented = true };

    private string FilePath => Path.Combine(directory, "settings.json");
    private string V12FilePath => Path.Combine(Path.GetDirectoryName(directory)!, "BiostarRgbStudioV12", "settings.json");

    /// <summary>Returns the stored settings (or defaults) and an optional message for the status line.</summary>
    public (Settings Settings, string? Message) Load()
    {
        try
        {
            if (File.Exists(FilePath))
            {
                var settings = Read(FilePath);
                SettingsValidator.Validate(settings, profile);
                return (settings, null);
            }

            if (File.Exists(V12FilePath))
            {
                var migrated = SettingsMigration.FromV12(Read(V12FilePath), profile);
                return (migrated, "v1.2 settings imported; old LED order retained in Legacy24.");
            }

            return (new Settings(), null);
        }
        catch (Exception e)
        {
            return (new Settings(), "Settings not loaded: " + e.Message);
        }
    }

    /// <summary>Writes to a temporary file first so a crash never leaves a half-written settings file.</summary>
    public void Save(Settings settings)
    {
        Directory.CreateDirectory(directory);
        string temp = $"{FilePath}.{Guid.NewGuid():N}.tmp";
        try
        {
            File.WriteAllText(temp, JsonSerializer.Serialize(settings, WriteOptions));
            File.Move(temp, FilePath, overwrite: true);
        }
        finally
        {
            try { File.Delete(temp); } catch { /* Already moved or never created. */ }
        }
    }

    private static Settings Read(string path) =>
        JsonSerializer.Deserialize<Settings>(File.ReadAllText(path)) ?? throw new InvalidDataException("Empty settings file.");
}
