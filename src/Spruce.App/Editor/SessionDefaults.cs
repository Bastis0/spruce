using System;
using System.IO;
using System.Linq;
using System.Windows.Threading;
using Spruce.App.Editor.Tools;
using Spruce.Core.Editing;
using Spruce.Core.Settings;

namespace Spruce.App.Editor;

/// <summary>
/// The tool defaults shared by all editor windows, and their persistence (debounced, so dragging a slider does not write a
/// file per step): every property a tool remembers — colour, corners, fill, arrow heads, font, step size … — is kept per
/// tool in SpruceData/tool-defaults.json and restored at the next start. The last used colour and stroke width also go
/// back to the settings, which seed the tools that were never used.
/// </summary>
internal static class SessionDefaults
{
    private const int WriteDelayMilliseconds = 700;

    private static ToolDefaults? defaults;
    private static AppSettings? settings;
    private static Action? save;
    private static string? toolDefaultsPath;
    private static System.Collections.Generic.IReadOnlySet<string> notPersisted = new System.Collections.Generic.HashSet<string>();
    private static DispatcherTimer? timer;
    private static bool settingsDirty;

    public static ToolDefaults Get(AppSettings appSettings, Action saveSettings, string toolDefaultsFile)
    {
        if (defaults is not null) return defaults;
        settings = appSettings;
        save = saveSettings;
        toolDefaultsPath = toolDefaultsFile;
        defaults = new ToolDefaults(appSettings.DefaultAnnotationColor, Math.Clamp(appSettings.DefaultStrokeWidth, 1, 40), ToolRegistry.PrototypeFactories());
        ToolDefaultsStore.Load(toolDefaultsFile, defaults); // the last session's values win over the settings' start values
        notPersisted = ToolRegistry.ToolsWithoutColorPersistence();
        defaults.Changed += OnChanged;
        Spruce.App.Settings.SettingsEvents.AnnotationDefaultsChanged += ApplyFromSettings;
        return defaults;
    }

    /// <summary>
    /// The settings window changed the default colour or stroke width: every tool that follows the settings takes them over
    /// (tools with a colour of their own, such as the marker, keep theirs). Windows opened later start from the settings anyway.
    /// </summary>
    private static void ApplyFromSettings()
    {
        if (defaults is null || settings is null) return;
        var color = settings.DefaultAnnotationColor;
        var width = Math.Clamp(settings.DefaultStrokeWidth, 1, 40);
        foreach (var id in ToolRegistry.PrototypeFactories().Select(f => f.Key))
        {
            if (notPersisted.Contains(id)) continue;
            defaults.Edit(id, prototype =>
            {
                if (ObjectProperties.SupportsColor(prototype)) ObjectProperties.SetColor(prototype, color);
                if (ObjectProperties.SupportsWidth(prototype)) prototype.Width = width;
            });
        }
    }

    /// <summary>Writes pending changes now (window closing, app exiting).</summary>
    public static void Flush()
    {
        if (timer is null) return;
        timer.Stop();
        timer = null;
        if (settingsDirty)
        {
            settingsDirty = false;
            try
            {
                save?.Invoke();
            }
            catch (Exception ex)
            {
                AppLog.Error("Editor: Standardfarbe und Strichstärke konnten nicht gespeichert werden", ex);
            }
        }
        if (defaults is null || toolDefaultsPath is null) return;
        try
        {
            ToolDefaultsStore.Save(toolDefaultsPath, defaults);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            AppLog.Error("Editor: die zuletzt benutzten Werkzeugeinstellungen konnten nicht gespeichert werden", ex);
        }
    }

    private static void OnChanged(string toolId, Spruce.Core.Annotations.AnnotationObject prototype)
    {
        if (settings is null) return;
        ScheduleWrite(); // every tool keeps everything it remembers in tool-defaults.json

        // Tools with a colour of their own (marker, redaction bar) must not repaint the other tools via the settings.
        if (notPersisted.Contains(toolId)) return;

        var color = ObjectProperties.GetColor(prototype);
        var changed = false;
        if (!string.Equals(settings.DefaultAnnotationColor, color, StringComparison.OrdinalIgnoreCase))
        {
            settings.DefaultAnnotationColor = color;
            changed = true;
        }
        if (ObjectProperties.SupportsWidth(prototype) && settings.DefaultStrokeWidth != (int)prototype.Width)
        {
            settings.DefaultStrokeWidth = (int)prototype.Width;
            changed = true;
        }
        if (changed) settingsDirty = true;
    }

    private static void ScheduleWrite()
    {
        timer?.Stop();
        timer = new DispatcherTimer(TimeSpan.FromMilliseconds(WriteDelayMilliseconds), DispatcherPriority.Background, (_, _) => Flush(), Dispatcher.CurrentDispatcher);
        timer.Start();
    }
}
