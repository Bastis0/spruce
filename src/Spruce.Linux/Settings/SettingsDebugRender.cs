#if DEBUG
using Avalonia;
using Avalonia.Media.Imaging;
using Spruce.Core.Settings;
using Spruce.Core.Storage;
using Spruce.Linux.Editor;

namespace Spruce.Linux.Settings;

/// <summary><c>--debug-render-settings out.png [scale]</c>: the four pages as out-aufnahme.png … out-system.png.</summary>
internal static class SettingsDebugRender
{
    private const int Width = 800;
    private const int Height = 580;

    private sealed class Keys : IGlobalKeys
    {
        public bool CanSetUp => true;
        public bool Installed => true;
        public string? TriggerOf(HotkeyAction action) => action switch
        {
            HotkeyAction.CaptureQuick => "Print",
            HotkeyAction.CaptureEdit => "Ctrl+Print",
            HotkeyAction.OpenWorkspace => null,
            _ => "",
        };
        public Task RefreshAsync() => Task.CompletedTask;
        public Task SetUpAsync() => Task.CompletedTask;
        public Task RemoveAsync() => Task.CompletedTask;
    }

    private sealed class NoEntry : IRunKey
    {
        public string? Read(string name) => null;
        public void Write(string name, string value) { }
        public void Delete(string name) { }
    }

    public static void Run(string output, double scale = 1)
    {
        var root = Path.Combine(Path.GetTempPath(), "spruce-render-" + Guid.NewGuid().ToString("N"));
        try
        {
            var layout = new PathLayout(root);
            var shared = new SharedSettings(new SettingsStore(layout));
            layout.EnsureWorkspace(WorkspaceRegistry.DefaultWorkspace);
            WorkspaceRegistry.Create(layout, "Anleitungen");
            var vm = new SettingsViewModel(new SettingsEnvironment(layout, shared, new Keys(), new AutostartService(new NoEntry()),
                "/tmp/Spruce.AppImage", _ => { }, _ => { }, "1.4.0"));
            var window = new SettingsWindow(vm, null);
            var pages = new[] { "aufnahme", "arbeitsbereiche", "darstellung", "system" };
            for (var i = 0; i < pages.Length; i++)
            {
                window.ShowSection(i);
                var content = EditorDebugRender.Layout(window, Width, Height);
                using var target = new RenderTargetBitmap(
                    new PixelSize((int)Math.Round(Width * scale), (int)Math.Round(Height * scale)), new Vector(96 * scale, 96 * scale));
                target.Render(content);
                target.Save(Path.ChangeExtension(output, null) + $"-{pages[i]}.png", new PngBitmapEncoderOptions());
            }
        }
        finally
        {
            try { Directory.Delete(root, true); }
            catch (IOException) { }
        }
    }
}
#endif
