using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using Vigil.Sessions;

namespace Vigil.Sprites;

/// <summary>
/// Hosts a <see cref="PixelPet"/> for the session in its DataContext: picks the session's (random,
/// cached) animal from <see cref="AnimalRegistry.Current"/> and switches clips as the session's
/// status changes. Collapses if no sprites are available.
/// </summary>
public sealed class PetView : ContentControl
{
    private readonly PixelPet _pet = new();
    private SessionModel? _model;

    public PetView()
    {
        Content = _pet;
        DataContextChanged += (_, _) => Rebind();
    }

    private void Rebind()
    {
        if (_model is not null) _model.PropertyChanged -= OnModelChanged;
        _model = DataContext as SessionModel;
        if (_model is not null) _model.PropertyChanged += OnModelChanged;
        Apply();
    }

    private void OnModelChanged(object? sender, PropertyChangedEventArgs e)
    {
        // The animal is fixed per session (keyed by SessionId); only the clip tracks status.
        if (e.PropertyName is nameof(SessionModel.Status))
            Apply();
    }

    private void Apply()
    {
        var reg = AnimalRegistry.Current;
        if (reg is null || _model is null)
        {
            Visibility = Visibility.Collapsed;
            return;
        }

        var sheet = reg.PickFor(_model.SessionId);
        if (sheet is null)
        {
            Visibility = Visibility.Collapsed;
            return;
        }

        var clipName = SessionStatusInfo.ClipName(_model.Status);
        if (!sheet.Manifest.Clips.TryGetValue(clipName, out var clip))
            sheet.Manifest.Clips.TryGetValue("idle", out clip);

        if (clip is null)
        {
            Visibility = Visibility.Collapsed;
            return;
        }

        Visibility = Visibility.Visible;
        _pet.Play(sheet, clip);
    }
}
