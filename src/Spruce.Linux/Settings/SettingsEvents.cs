using System;

namespace Spruce.Linux.Settings;

/// <summary>Lets the settings window tell other open windows that a setting they show or use has changed.</summary>
public static class SettingsEvents
{
    /// <summary>The thumbnail size was changed in the settings (the workspace window re-reads it).</summary>
    public static event Action? ThumbnailSizeChanged;

    /// <summary>The default colour or stroke width for new annotations changed (editors adopt it for their tools).</summary>
    public static event Action? AnnotationDefaultsChanged;

    /// <summary>Another workspace was made the active one (argument: its name).</summary>
    public static event Action<string>? ActiveWorkspaceChanged;

    public static void RaiseThumbnailSizeChanged() => ThumbnailSizeChanged?.Invoke();

    public static void RaiseAnnotationDefaultsChanged() => AnnotationDefaultsChanged?.Invoke();

    public static void RaiseActiveWorkspaceChanged(string name) => ActiveWorkspaceChanged?.Invoke(name);
}
