using System.IO;

namespace FFShowcase.App.Diagnostics;

public sealed class LocalLogger
{
    private readonly object _sync = new();

    public string LogDirectory { get; }
    public string LogFilePath { get; }

    public LocalLogger()
    {
        string localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        LogDirectory = Path.Combine(localAppData, "FFShowcase", "logs");
        LogFilePath = Path.Combine(LogDirectory, $"diagnostics-{DateTime.Now:yyyy-MM-dd}.log");
    }

    public void Info(string message) => Write("INFO", message);

    public void Error(string message, Exception? ex = null)
    {
        string details = ex is null ? message : $"{message} | {ex.GetType().Name}: {ex.Message}";
        Write("ERROR", details);
    }

    private void Write(string level, string message)
    {
        string line = $"{DateTime.Now:yyyy-MM-dd HH:mm:ss.fff} [{level}] {message}{Environment.NewLine}";
        try
        {
            lock (_sync)
            {
                Directory.CreateDirectory(LogDirectory);
                File.AppendAllText(LogFilePath, line);
            }
        }
        catch
        {
            // Logging must not crash the diagnostic UI.
        }
    }
}
