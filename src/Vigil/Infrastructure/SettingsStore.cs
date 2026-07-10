using System;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using Vigil.Models;

namespace Vigil.Infrastructure;

/// <summary>
/// Loads/saves <see cref="VigilSettings"/> as JSON under %APPDATA%\Vigil\, seeding a default
/// file on first run. (Ported from OrbitDock/Pulsar.)
/// </summary>
public sealed class SettingsStore
{
    private static readonly string Dir =
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Vigil");

    public static string FilePath => Path.Combine(Dir, "settings.json");

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter() },
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    public VigilSettings Current { get; private set; } = new();

    public void Load()
    {
        try
        {
            if (File.Exists(FilePath))
            {
                var json = File.ReadAllText(FilePath);
                Current = JsonSerializer.Deserialize<VigilSettings>(json, JsonOptions) ?? new VigilSettings();
            }
            else
            {
                Current = new VigilSettings();
                Save(); // seed-on-first-run
            }
        }
        catch
        {
            Current = new VigilSettings();
        }
    }

    public void Save()
    {
        try
        {
            Directory.CreateDirectory(Dir);
            File.WriteAllText(FilePath, JsonSerializer.Serialize(Current, JsonOptions));
        }
        catch
        {
            // Non-fatal: settings persistence is best-effort.
        }
    }
}
