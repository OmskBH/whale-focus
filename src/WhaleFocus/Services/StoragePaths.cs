using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace WhaleFocus.Services;

/// <summary>
/// Resolves a writable data folder. LocalAppData is preferred; a restricted or virtualized
/// profile falls back to the user's temp folder and finally the portable app directory.
/// </summary>
public static class StoragePaths
{
    private static readonly Lazy<string> Resolved = new(Resolve, isThreadSafe: true);

    public static string DataDirectory => Resolved.Value;
    public static string? LastError { get; private set; }

    private static string Resolve()
    {
        var errors = new List<string>();
        var candidates = new List<string>();

        var overrideDirectory = Environment.GetEnvironmentVariable("WHALEFOCUS_DATA_DIR");
        if (!string.IsNullOrWhiteSpace(overrideDirectory))
            candidates.Add(overrideDirectory);

        var localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        if (!string.IsNullOrWhiteSpace(localAppData))
            candidates.Add(Path.Combine(localAppData, "WhaleFocus"));

        var temp = Path.GetTempPath();
        if (!string.IsNullOrWhiteSpace(temp))
            candidates.Add(Path.Combine(temp, "WhaleFocus"));

        candidates.Add(Path.Combine(AppContext.BaseDirectory, "WhaleFocusData"));

        foreach (var directory in candidates.Where(c => !string.IsNullOrWhiteSpace(c)).Distinct(StringComparer.OrdinalIgnoreCase))
        {
            try
            {
                Directory.CreateDirectory(directory);
                var probe = Path.Combine(directory, $".write-probe-{Environment.ProcessId}");
                File.WriteAllText(probe, "ok");
                File.Delete(probe);
                LastError = errors.Count > 0 ? string.Join(" | ", errors) : null;
                return directory;
            }
            catch (Exception ex)
            {
                errors.Add($"{directory}: {ex.Message}");
            }
        }

        LastError = string.Join(" | ", errors);
        return Path.Combine(temp ?? AppContext.BaseDirectory, "WhaleFocus");
    }
}
