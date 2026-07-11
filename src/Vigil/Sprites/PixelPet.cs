using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace Vigil.Sprites;

/// <summary>
/// An <see cref="Image"/> that plays a sprite clip frame-by-frame off the shared
/// <see cref="PetClock"/>, crisp (nearest-neighbour). Reduced-motion holds the first frame.
/// </summary>
public sealed class PixelPet : Image
{
    private SpriteSheet? _sheet;
    private SpriteClip? _clip;
    private int _frameIndex;
    private int _tickCount;
    private int _ticksPerFrame;

    public PixelPet()
    {
        RenderOptions.SetBitmapScalingMode(this, BitmapScalingMode.NearestNeighbor);
        RenderOptions.SetEdgeMode(this, EdgeMode.Aliased);
        Stretch = Stretch.Uniform;

        Loaded += (_, _) => { PetClock.EnsureRunning(); PetClock.Tick += OnTick; };
        Unloaded += (_, _) => PetClock.Tick -= OnTick;
    }

    public void Play(SpriteSheet sheet, SpriteClip clip)
    {
        _sheet = sheet;
        _clip = clip;
        _frameIndex = 0;
        _tickCount = 0;
        _ticksPerFrame = clip.Fps <= 0 ? int.MaxValue : Math.Max(1, (int)Math.Round((double)PetClock.BaseHz / clip.Fps));
        Opacity = clip.Desat ? 0.45 : 1.0;   // dead: faded (approximate desaturation)
        ShowFrame();
    }

    private void OnTick()
    {
        if (_clip is null || _clip.Frames.Length <= 1 || _ticksPerFrame == int.MaxValue) return;
        if (!SystemParameters.ClientAreaAnimation) return;   // reduced motion: hold

        if (++_tickCount >= _ticksPerFrame)
        {
            _tickCount = 0;
            _frameIndex = (_frameIndex + 1) % _clip.Frames.Length;
            ShowFrame();
        }
    }

    private void ShowFrame()
    {
        if (_sheet is null || _clip is null || _clip.Frames.Length == 0) return;
        Source = _sheet.Frame(_clip.Frames[_frameIndex]);
    }
}
