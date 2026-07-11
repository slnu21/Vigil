using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;

namespace Vigil.Sprites;

/// <summary>
/// Loads every animal manifest+sheet from the sprites directory and assigns a random animal to
/// each session, cached so a session keeps its pet for its whole lifetime (no flicker on status
/// changes). Different sessions — even in the same project — may get different animals.
/// </summary>
public sealed class AnimalRegistry
{
    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNameCaseInsensitive = true };

    /// <summary>App-wide registry, set once at startup so pet views (in data templates) can reach it.</summary>
    public static AnimalRegistry? Current { get; set; }

    private readonly List<SpriteSheet> _sheets = new();
    private readonly Dictionary<string, SpriteSheet> _assigned = new();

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

    /// <summary>
    /// Random pet for the session, cached by <paramref name="sessionKey"/> so the same session
    /// always resolves to the same animal. Returns null if no sprites are loaded.
    /// </summary>
    public SpriteSheet? PickFor(string sessionKey)
    {
        if (_sheets.Count == 0) return null;
        if (_assigned.TryGetValue(sessionKey, out var existing)) return existing;

        var pick = _sheets[Random.Shared.Next(_sheets.Count)];
        _assigned[sessionKey] = pick;
        return pick;
    }
}
