using System.IO;
using System.Text.Json;
using Aureole.Core.Configuration;
using Aureole.Core.Devices;

namespace Aureole.Studio;

/// <summary>Loads and saves settings.json. On first run it imports settings from the app's earlier names (v1.3, then v1.2).</summary>
internal sealed class SettingsStore(DeviceProfile profile, string directory)
{
    private static readonly JsonSerializerOptions WriteOptions = new() { WriteIndented = true };

    private string FilePath => Path.Combine(directory, "settings.json");
    private string V13FilePath => Path.Combine(Path.GetDirectoryName(directory)!, "BiostarRgbStudioV13", "settings.json");
    private string V12FilePath => Path.Combine(Path.GetDirectoryName(directory)!, "BiostarRgbStudioV12", "settings.json");

    /// <summary>Returns the stored settings (or defaults) and an optional status message as a text key plus detail.</summary>
    public (Settings Settings, string? MessageKey, string? Detail) Load()
    {
        try
        {
            if (File.Exists(FilePath))
            {
                var settings = Read(FilePath);
                SettingsValidator.Validate(settings, profile);
                return (settings, null, null);
            }

            if (File.Exists(V13FilePath))
            {
                var imported = Read(V13FilePath);
                SettingsValidator.Validate(imported, profile);
                return (imported, null, null);
            }

            if (File.Exists(V12FilePath))
            {
                var migrated = SettingsMigration.FromV12(Read(V12FilePath), profile);
                return (migrated, "st.imported", null);
            }

            return (new Settings(), null, null);
        }
        catch (Exception e)
        {
            return (new Settings(), "st.notLoaded", e.Message);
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
