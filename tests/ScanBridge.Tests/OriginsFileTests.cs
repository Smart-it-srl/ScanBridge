using ScanBridge.Settings;
using Xunit;

namespace ScanBridge.Tests;

public class OriginsFileTests : IDisposable
{
    private readonly string _tempDir = Path.Combine(Path.GetTempPath(), "ScanBridgeOrigins-" + Guid.NewGuid().ToString("N"));

    private string WriteOriginsFile(params string[] lines)
    {
        Directory.CreateDirectory(_tempDir);
        var path = Path.Combine(_tempDir, "config-url-scanbridge.txt");
        File.WriteAllLines(path, lines);
        return path;
    }

    [Fact]
    public void ParseSkipsCommentsAndBlankLines()
    {
        var origins = OriginsFile.Parse(["# commento", "", "   ", "https://a.example.it", "  # altro"]);

        Assert.Equal(["https://a.example.it"], origins);
    }

    [Fact]
    public void ParseNormalizesAndRemovesDuplicates()
    {
        var origins = OriginsFile.Parse(["HTTPS://A.Example.it/", "https://a.example.it", "http://b.example.it:8080"]);

        Assert.Equal(["https://a.example.it", "http://b.example.it:8080"], origins);
    }

    [Fact]
    public void ParseIgnoresInvalidLines()
    {
        var origins = OriginsFile.Parse(["not a url", "ftp://x.example.it", "https://a.example.it/path", "https://ok.example.it"]);

        Assert.Equal(["https://ok.example.it"], origins);
    }

    [Fact]
    public void LoadReturnsNullWhenFileIsMissing()
    {
        Assert.Null(OriginsFile.Load(Path.Combine(_tempDir, "missing.txt")));
    }

    [Fact]
    public void LoadOfAnEmptyFileMeansNoOrigins()
    {
        var path = WriteOriginsFile("# solo commenti");

        Assert.Empty(OriginsFile.Load(path)!);
    }

    [Fact]
    public void StoreUsesTheFileInsteadOfSettingsJson()
    {
        Directory.CreateDirectory(_tempDir);
        File.WriteAllText(Path.Combine(_tempDir, "settings.json"),
            """{ "port": 7300, "allowedOrigins": ["https://old.example.it"] }""");
        var path = WriteOriginsFile("https://new.example.it");

        var store = new SettingsStore(_tempDir, path);
        var settings = store.Load();

        Assert.True(store.AllowedOriginsFromFile);
        Assert.Equal(["https://new.example.it"], settings.AllowedOrigins);
        Assert.Equal(7300, settings.Port);
    }

    [Fact]
    public void StoreKeepsSettingsJsonOriginsWhenThereIsNoFile()
    {
        Directory.CreateDirectory(_tempDir);
        File.WriteAllText(Path.Combine(_tempDir, "settings.json"),
            """{ "allowedOrigins": ["https://old.example.it"] }""");

        var store = new SettingsStore(_tempDir, Path.Combine(_tempDir, "missing.txt"));
        var settings = store.Load();

        Assert.False(store.AllowedOriginsFromFile);
        Assert.Equal(["https://old.example.it"], settings.AllowedOrigins);
    }

    [Fact]
    public void SaveCannotChangeTheOriginsFromTheFileButPortStaysEditable()
    {
        var path = WriteOriginsFile("https://file.example.it");
        var store = new SettingsStore(_tempDir, path);
        var settings = store.Load().Clone();
        settings.AllowedOrigins = ["https://other.example.it"];
        settings.Port = 7400;

        store.Save(settings);

        Assert.Equal(["https://file.example.it"], store.Current.AllowedOrigins);
        Assert.Equal(7400, store.Current.Port);
    }

    public void Dispose()
    {
        if (Directory.Exists(_tempDir))
        {
            Directory.Delete(_tempDir, recursive: true);
        }
    }
}
