using Serilog;

namespace ScanBridge.Settings;

/// <summary>
/// Reads the allowed web origins from a plain text file shipped next to ScanBridge.exe
/// (installer and portable build alike). One origin per line; blank lines and lines
/// starting with '#' are ignored. Invalid lines are skipped and logged.
/// </summary>
public static class OriginsFile
{
    public const string FileName = "config-url-scanbridge.txt";

    /// <summary>Default location: next to the executable.</summary>
    public static string DefaultPath => Path.Combine(AppContext.BaseDirectory, FileName);

    /// <summary>
    /// Returns the normalized, de-duplicated origins, or null when the file does not exist
    /// or cannot be read (callers then keep the origins from settings.json).
    /// </summary>
    public static List<string>? Load(string path)
    {
        if (!File.Exists(path))
        {
            return null;
        }

        string[] lines;
        try
        {
            lines = File.ReadAllLines(path);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Log.Warning(ex, "Could not read {Path}; using the origins from settings.json", path);
            return null;
        }

        return Parse(lines, path);
    }

    public static List<string> Parse(IEnumerable<string> lines, string source = FileName)
    {
        var origins = new List<string>();
        var lineNumber = 0;
        foreach (var raw in lines)
        {
            lineNumber++;
            var line = raw.Trim();
            if (line.Length == 0 || line.StartsWith('#'))
            {
                continue;
            }

            if (!AppSettings.TryNormalizeOrigin(line, out var normalized))
            {
                Log.Warning("{Source} line {Line}: ignoring invalid origin '{Value}'", source, lineNumber, line);
                continue;
            }

            if (!origins.Contains(normalized, StringComparer.OrdinalIgnoreCase))
            {
                origins.Add(normalized);
            }
        }

        return origins;
    }
}
