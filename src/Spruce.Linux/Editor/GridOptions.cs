using Avalonia.Input;
using System;
using System.ComponentModel;
using Avalonia.Threading;
using Spruce.Core.Geometry;
using Spruce.Core.Settings;

namespace Spruce.Linux.Editor;

/// <summary>
/// The editor's drawing grid options (show, snap, spacing, visibility) on top of <see cref="AppSettings"/>. All editor windows
/// share one instance (<see cref="Get"/>), so a change in one window shows in all of them through
/// <see cref="INotifyPropertyChanged"/>; changes are written to the settings file debounced
/// (<see cref="SaveDelayMilliseconds"/>), so dragging a slider does not write a file per step.
/// The grid is a view aid: nothing here ever reaches a document or an image.
/// </summary>
public sealed class GridOptions : INotifyPropertyChanged
{
    public const int SaveDelayMilliseconds = 400;

    private static GridOptions? shared;

    private readonly AppSettings settings;
    private readonly Action save;
    private DispatcherTimer? timer;
    private bool dirty;

    public GridOptions(AppSettings settings, Action save)
    {
        this.settings = settings;
        this.save = save;
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    /// <summary>The instance all editor windows share; a different settings object (tests, the debug render) gets a fresh one.</summary>
    public static GridOptions Get(AppSettings settings, Action save)
    {
        if (shared is not null && ReferenceEquals(shared.settings, settings)) return shared;
        shared?.Flush();
        return shared = new GridOptions(settings, save);
    }

    /// <summary>Writes pending changes now (window closing, app exiting).</summary>
    public static void FlushShared() => shared?.Flush();

    public bool Visible
    {
        get => settings.EditorGridVisible;
        set => Change(settings.EditorGridVisible, value, v => settings.EditorGridVisible = v, nameof(Visible));
    }

    public bool Snap
    {
        get => settings.EditorGridSnap;
        set => Change(settings.EditorGridSnap, value, v => settings.EditorGridSnap = v, nameof(Snap));
    }

    /// <summary>Spacing in image pixels, 5..100.</summary>
    public int Spacing
    {
        get => GridGeometry.ClampSpacing(settings.EditorGridSpacing);
        set => Change(Spacing, GridGeometry.ClampSpacing(value), v => settings.EditorGridSpacing = v, nameof(Spacing));
    }

    /// <summary>How strongly the lines show, 10..100 percent.</summary>
    public int OpacityPercent
    {
        get => GridGeometry.ClampOpacityPercent(settings.EditorGridOpacityPercent);
        set => Change(OpacityPercent, GridGeometry.ClampOpacityPercent(value), v => settings.EditorGridOpacityPercent = v, nameof(OpacityPercent));
    }

    /// <summary>
    /// The point a drawing aid hands to a tool: snapped to the nearest grid intersection when snapping is on and the tool
    /// draws and Alt is not held; otherwise unchanged. The canvas feeds the selection tool unsnapped points (hit tests must
    /// be exact); it asks here itself for the corner it moves and the edge it drags.
    /// </summary>
    public Spruce.Core.Geometry.Point PointForTool(Spruce.Core.Geometry.Point p, bool toolSnaps, KeyModifiers modifiers) =>
        Snap && toolSnaps && (modifiers & KeyModifiers.Alt) == 0 ? GridGeometry.Snap(p, Spacing) : p;

    public void Flush()
    {
        timer?.Stop();
        timer = null;
        if (!dirty) return;
        dirty = false;
        try
        {
            save();
        }
        catch (Exception ex)
        {
            AppLog.Error("Editor: Rastereinstellungen konnten nicht gespeichert werden", ex);
        }
    }

    private void Change<T>(T current, T value, Action<T> assign, string name) where T : IEquatable<T>
    {
        if (current.Equals(value)) return;
        assign(value);
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
        ScheduleSave();
    }

    private void ScheduleSave()
    {
        dirty = true;
        timer?.Stop();
        timer = new DispatcherTimer(TimeSpan.FromMilliseconds(SaveDelayMilliseconds), DispatcherPriority.Background, (_, _) => Flush());
        timer.Start();
    }
}
