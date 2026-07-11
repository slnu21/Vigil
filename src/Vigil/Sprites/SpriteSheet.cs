using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Media.Imaging;

namespace Vigil.Sprites;

/// <summary>
/// A loaded (transparent) sprite sheet plus its manifest. Extracts and caches individual frames
/// as frozen <see cref="CroppedBitmap"/>s.
/// </summary>
public sealed class SpriteSheet
{
    private readonly BitmapSource _bmp;
    private readonly Dictionary<int, CroppedBitmap> _frames = new();

    public SpriteManifest Manifest { get; }

    public SpriteSheet(string pngPath, SpriteManifest manifest)
    {
        Manifest = manifest;
        var bi = new BitmapImage();
        bi.BeginInit();
        bi.CacheOption = BitmapCacheOption.OnLoad;
        bi.CreateOptions = BitmapCreateOptions.PreservePixelFormat;
        bi.UriSource = new Uri(pngPath);
        bi.EndInit();
        bi.Freeze();
        _bmp = bi;
    }

    /// <summary>The frame at the given row-major index, or the whole sheet if out of range.</summary>
    public BitmapSource Frame(int index)
    {
        if (_frames.TryGetValue(index, out var cached)) return cached;

        int col = index % Manifest.Cols;
        int row = index / Manifest.Cols;
        int x = col * Manifest.FrameWidth;
        int y = row * Manifest.FrameHeight;

        if (x + Manifest.FrameWidth > _bmp.PixelWidth || y + Manifest.FrameHeight > _bmp.PixelHeight)
            return _bmp;   // manifest/sheet mismatch: fail soft

        var crop = new CroppedBitmap(_bmp, new Int32Rect(x, y, Manifest.FrameWidth, Manifest.FrameHeight));
        crop.Freeze();
        _frames[index] = crop;
        return crop;
    }
}
