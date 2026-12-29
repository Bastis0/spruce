using Spruce.Core.Geometry;

namespace Spruce.Core.Settings;

public enum ThumbnailSize { Small, Medium, Large, ExtraLarge }

/// <summary>All user settings with their defaults; persisted by <see cref="SettingsStore"/>.</summary>
public sealed class AppSettings
{
    public Hotkey CaptureQuick { get; set; } = new(HotkeyModifiers.None, 0x2C);
    public Hotkey CaptureEdit { get; set; } = new(HotkeyModifiers.Ctrl, 0x2C);
    public Hotkey CaptureActiveWindow { get; set; } = new(HotkeyModifiers.Alt, 0x2C);
    public Hotkey CaptureFullScreen { get; set; } = new(HotkeyModifiers.Shift, 0x2C);
    public Hotkey CaptureLastRegion { get; set; } = Hotkey.None;
    public Hotkey CaptureDelayed { get; set; } = Hotkey.None;
    public Hotkey ColorPicker { get; set; } = Hotkey.None;
    public Hotkey OpenWorkspace { get; set; } = Hotkey.None;

    public string ActiveWorkspace { get; set; } = "Standard";
    public string DefaultAnnotationColor { get; set; } = "#1F5C3A";
    public int DefaultStrokeWidth { get; set; } = 4;
    public ThumbnailSize ThumbnailSize { get; set; } = ThumbnailSize.Medium;
    public int ThumbnailPixels { get; set; } = 160;
    public bool Autostart { get; set; }
    public bool CaptureMouseCursor { get; set; }
    public int CaptureDelaySeconds { get; set; } = 3;
    public PixelRect? LastRegion { get; set; }

    /// <summary>Linux: the size of the whole-desktop picture <see cref="LastRegion"/> was chosen in (at 0,0); another screen layout means other numbers.</summary>
    public PixelRect? LastRegionPicture { get; set; }

    /// <summary>Linux: the global shortcuts set up by the user's click; missing means the four of the first version.</summary>
    public List<string>? LinuxShortcutIds { get; set; }

    /// <summary>Folder of the last "Speichern unter …"; null until the first export (the Pictures folder is offered then).</summary>
    public string? LastExportFolder { get; set; }
    public WorkspaceWindowBounds? WorkspaceWindowBounds { get; set; }
    public WorkspaceWindowBounds? EditorWindowBounds { get; set; }
    public WorkspaceWindowBounds? SettingsWindowBounds { get; set; }

    /// <summary>Editor drawing aid: show the grid over the picture (never part of an image).</summary>
    public bool EditorGridVisible { get; set; }

    /// <summary>Editor drawing aid: points of the drawing tools snap to grid intersections (Alt suspends it).</summary>
    public bool EditorGridSnap { get; set; }

    /// <summary>Grid spacing in image pixels, <see cref="GridGeometry.MinSpacing"/>..<see cref="GridGeometry.MaxSpacing"/>.</summary>
    public int EditorGridSpacing { get; set; } = GridGeometry.DefaultSpacing;

    /// <summary>How strongly the grid lines show, 10..100 percent.</summary>
    public int EditorGridOpacityPercent { get; set; } = GridGeometry.DefaultOpacityPercent;
}
