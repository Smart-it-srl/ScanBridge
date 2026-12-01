using System.Text.Json;
using System.Text.Json.Serialization;

namespace ScanBridge.Settings;

/// <summary>
/// Loads and saves <see cref="AppSettings"/> as JSON. Writes are atomic
/// (temp file + replace) so a crash mid-save never corrupts settings.
/// </summary>
public sealed class SettingsStore
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.Never,
    };

    private readonly string _directory;
    private readonly string? _originsFilePath;
    private readonly Lock _sync = new();

    /// <param name="directory">Settings folder; defaults to %AppData%\ScanBridge.</param>
    /// <param name="originsFilePath">
    /// Allowed-origins text file. When omitted it defaults to the file next to the executable,
    /// but only for the real settings folder (tests that pass a folder get no origins file).
    /// </param>
    public SettingsStore(string? directory = null, string? originsFilePath = null)
    {
        _originsFilePath = originsFilePath ?? (directory is null ? OriginsFile.DefaultPath : null);
        _directory = directory ?? Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "ScanBridge");
    }

    /// <summary>True when the allowed origins come from config-url-scanbridge.txt instead of settings.json.</summary>
    public bool AllowedOriginsFromFile { get; private set; }

    public string SettingsPath => Path.Combine(_directory, "settings.json");

    public AppSettings Current { get; private set; } = new();

    /// <summary>Raised after <see cref="Save"/> persists a new snapshot.</summary>
    public event Action<AppSettings>? Changed;

    /// <summary>True when no settings file existed at load time (first run).</summary>
    public bool IsFirstRun { get; private set; }

    public AppSettings Load()
    {
        lock (_sync)
        {
            if (!File.Exists(SettingsPath))
            {
                IsFirstRun = true;
                Current = new AppSettings();
                ApplyOriginsFile(Current);
                return Current;
            }

            try
            {
                var json = File.ReadAllText(SettingsPath);
                Current = JsonSerializer.Deserialize<AppSettings>(json, JsonOptions) ?? new AppSettings();
            }
            catch (Exception ex) when (ex is JsonException or IOException)
            {
                // Unreadable settings should not brick the app; fall back to defaults.
                Current = new AppSettings();
            }

            ApplyOriginsFile(Current);
            return Current;
        }
    }

    /// <summary>The origins file, when present, replaces the origins stored in settings.json.</summary>
    private void ApplyOriginsFile(AppSettings settings)
    {
        var fromFile = _originsFilePath is null ? null : OriginsFile.Load(_originsFilePath);
        AllowedOriginsFromFile = fromFile is not null;
        if (fromFile is not null)
        {
            settings.AllowedOrigins = fromFile;
        }
    }

    public void Save(AppSettings settings)
    {
        lock (_sync)
        {
            if (AllowedOriginsFromFile)
            {
                // The file is the source of truth; the form cannot change the list.
                ApplyOriginsFile(settings);
            }

            Directory.CreateDirectory(_directory);
            var json = JsonSerializer.Serialize(settings, JsonOptions);
            var tempPath = SettingsPath + ".tmp";
            File.WriteAllText(tempPath, json);
            if (File.Exists(SettingsPath))
            {
                File.Replace(tempPath, SettingsPath, destinationBackupFileName: null);
            }
            else
            {
                File.Move(tempPath, SettingsPath);
            }

            Current = settings;
            IsFirstRun = false;
        }

        Changed?.Invoke(settings);
    }
}
