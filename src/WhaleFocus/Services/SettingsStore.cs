using System;
using System.IO;
using System.Text.Json;

namespace WhaleFocus.Services;

public static class SettingsStore
{
    private static readonly JsonSerializerOptions SerializerOptions = new() { WriteIndented = true };

    public static string DataDirectory => StoragePaths.DataDirectory;

    private static string FilePath => Path.Combine(DataDirectory, "settings.json");
    public static string? LastError { get; private set; }

    public static AppSettings Load()
    {
        LastError = null;
        try
        {
            if (!File.Exists(FilePath)) return new AppSettings();
            var json = File.ReadAllText(FilePath);
            return JsonSerializer.Deserialize<AppSettings>(json) ?? new AppSettings();
        }
        catch (Exception ex)
        {
            // Corrupt or unreadable settings must never prevent the widget from opening.
            LastError = ex.Message;
            return new AppSettings();
        }
    }

    public static void Save(AppSettings settings)
    {
        LastError = null;
        try
        {
            Directory.CreateDirectory(DataDirectory);
            var tempPath = FilePath + ".tmp";
            File.WriteAllText(tempPath, JsonSerializer.Serialize(settings, SerializerOptions));
            File.Move(tempPath, FilePath, overwrite: true);
        }
        catch (Exception ex)
        {
            // Preferences are best-effort; a read-only profile must not interrupt the timer.
            LastError = ex.Message;
        }
    }
}
