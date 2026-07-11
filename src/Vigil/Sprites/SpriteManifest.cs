using System;
using System.Collections.Generic;

namespace Vigil.Sprites;

/// <summary>Describes one animal's sprite sheet: its frame grid and named animation clips.</summary>
public sealed class SpriteManifest
{
    public string Animal { get; set; } = "";
    public string Sheet { get; set; } = "";
    public int FrameWidth { get; set; }
    public int FrameHeight { get; set; }
    public int Cols { get; set; }
    public int Rows { get; set; }
    public Dictionary<string, SpriteClip> Clips { get; set; } = new();
}

/// <summary>One animation clip: the frame indices (row-major) to cycle and the frame rate.</summary>
public sealed class SpriteClip
{
    public int[] Frames { get; set; } = Array.Empty<int>();
    public int Fps { get; set; }
    public bool Desat { get; set; }
}
