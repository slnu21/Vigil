using System.Collections.Generic;
using System.IO;
using System.Text.Json;

namespace Vigil.Sprites;

/// <summary>
/// Loads every animal manifest+sheet from the sprites directory and assigns a stable animal to
/// each project (same project → same pet).
/// </summary>
public sealed class AnimalRegistry
{
    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNameCaseInsensitive = true };

    /// <summary>App-wide registry, set once at startup so pet views (in data templates) can reach it.</summary>
    public static AnimalRegistry? Current { get; set; }

    private readonly List<SpriteSheet> _sheets = new();

    public bool Any => _sheets.Count > 0;

    public AnimalRegistry(string spritesDir)
    {
        if (!Directory.Exists(spritesDir)) return;

        foreach (var json in Directory.GetFiles(spritesDir, "*.json"))
        {
            try
            {
                var manifest = JsonSerializer.Deserialize<SpriteManifest>(File.ReadAllText(json), JsonOptions);
                if (manifest is null || string.IsNullOrEmpty(manifest.Sheet)) continue;

                var png = Path.Combine(spritesDir, manifest.Sheet);
                if (!File.Exists(png)) continue;

                _sheets.Add(new SpriteSheet(png, manifest));
            }
            catch { /* skip a bad manifest */ }
        }
    }

    /// <summary>Stable per-project pet (deterministic hash → animal), or null if none loaded.</summary>
    public SpriteSheet? PickFor(string project)
    {
        if (_sheets.Count == 0) return null;
        return _sheets[StableHash(project) % _sheets.Count];
    }

    private static int StableHash(string s)
    {
        unchecked
        {
            int h = 17;
            foreach (char c in s) h = h * 31 + c;
            return h & 0x7fffffff;
        }
    }
}
