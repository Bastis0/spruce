using System;
using System.IO;
using System.Linq;
using Spruce.App.Settings;
using Spruce.Core.Settings;
using Spruce.Core.Storage;

namespace Spruce.App;

/// <summary>Process-wide services: where data lives, the loaded settings, the active workspace.</summary>
public static class AppServices
{
    public static PathLayout Layout { get; private set; } = null!;
    public static AppSettings Settings { get; private set; } = null!;
    public static SettingsStore SettingsStore { get; private set; } = null!;
    public static WorkspaceStore Workspace { get; private set; } = null!;

    /// <summary>Throws when the data folder cannot be used; the caller must then abort startup.</summary>
    public static void Initialize()
    {
        Layout = new PathLayout(AppContext.BaseDirectory);
        AppLog.Configure(Layout);
        SettingsStore = new SettingsStore(Layout);
        Settings = SettingsStore.Load();

        Layout.EnsureWorkspace(WorkspaceRegistry.DefaultWorkspace);

        var configured = Settings.ActiveWorkspace;
        var active = WorkspaceRegistry.List(Layout)
            .FirstOrDefault(n => !n.StartsWith('.') && n.Equals(configured, StringComparison.OrdinalIgnoreCase))
            ?? WorkspaceRegistry.DefaultWorkspace;

        Settings.ActiveWorkspace = active;
        Workspace = new WorkspaceStore(Layout, active);
        if (active != configured || !File.Exists(Layout.SettingsFile)) SettingsStore.Save(Settings);

        RepairAutostart();
    }

    /// <summary>Switches the active workspace (created when missing) and remembers it in the settings.</summary>
    public static void ReloadWorkspace(string name)
    {
        WorkspaceRegistry.Create(Layout, name);
        Settings.ActiveWorkspace = name;
        Workspace = new WorkspaceStore(Layout, name);
        SettingsStore.Save(Settings);
    }

    private static void RepairAutostart()
    {
        if (!Settings.Autostart || Environment.ProcessPath is not { } exe) return;
        try
        {
            new AutostartService(new RegistryRunKey()).RepairIfStale(exe);
        }
        catch (Exception ex)
        {
            AppLog.Error("Autostart-Eintrag konnte nicht geprüft werden", ex);
        }
    }
}
