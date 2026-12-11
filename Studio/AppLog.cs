using System.IO;

namespace Biostar.Studio;

/// <summary>Plain-text logs under %LOCALAPPDATA%. Logging failures are ignored on purpose.</summary>
internal sealed class AppLog(string directory)
{
    public void Error(string message) => Append(Path.Combine(directory, "errors.log"), message);

    public void Info(string message) => Append(Path.Combine(directory, "app.log"), message);

    /// <summary>Creates a new per-session log file and returns a writer for it.</summary>
    public Action<string> StartSession()
    {
        string path = Path.Combine(directory, $"session-{DateTime.Now:yyyyMMdd-HHmmss-fff}.log");
        return message => Append(path, message);
    }

    private void Append(string path, string message)
    {
        try
        {
            Directory.CreateDirectory(directory);
            File.AppendAllText(path, $"{DateTimeOffset.Now:O} {message}\n");
        }
        catch
        {
            // A full disk or locked file must not stop the lighting session.
        }
    }
}
