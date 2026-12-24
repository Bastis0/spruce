#if DEBUG
using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Spruce.App.Hotkeys;
using Spruce.App.Info;
using Spruce.Core.Settings;
using Spruce.Core.Storage;

namespace Spruce.App.Settings;

/// <summary>
/// Developer check (`--debug-render-settings out.png`): lays the settings window out hidden, against a temp data folder and fake
/// services (no registry, no hotkeys), and renders each section to out-aufnahme.png, -arbeitsbereiche, -darstellung and -system.
/// </summary>
internal static class SettingsDebugRender
{
    private static readonly string[] Sections = ["aufnahme", "arbeitsbereiche", "darstellung", "system"];

    public static async Task RunAsync(string outputPath)
    {
        var root = Path.Combine(Path.GetTempPath(), "spruce-render-" + Guid.NewGuid().ToString("N"));
        try
        {
            var layout = new PathLayout(root);
            layout.EnsureWorkspace(WorkspaceRegistry.DefaultWorkspace);
            WorkspaceRegistry.Create(layout, "Kunde Müller");
            WorkspaceRegistry.Create(layout, "Schulung");

            var settings = new AppSettings { ActiveWorkspace = WorkspaceRegistry.DefaultWorkspace, ColorPicker = new Hotkey(HotkeyModifiers.Ctrl, 0x2C) };
            var hotkeys = new FakeHotkeyHost(settings);
            var environment = new SettingsEnvironment(
                layout, settings, () => { }, hotkeys, new AutostartService(new FakeRunKey()), @"C:\Spruce\Spruce.exe",
                new FakePrintScreenKey(), name => settings.ActiveWorkspace = name, _ => { }, AppInfo.Version);
            var viewModel = new SettingsViewModel(environment);
            var window = new SettingsWindow(viewModel) { Width = 800, Height = 580 };

            var directory = Path.GetDirectoryName(Path.GetFullPath(outputPath))!;
            var stem = Path.GetFileNameWithoutExtension(outputPath);
            Directory.CreateDirectory(directory);

            for (var i = 0; i < Sections.Length; i++)
            {
                PrepareSection(i, viewModel);
                window.ShowSection(i);
                await Render(window, Path.Combine(directory, $"{stem}-{Sections[i]}.png"));
            }
            AppLog.Write($"[debug-render-settings] vier Abschnitte nach {directory} gerendert");
        }
        finally
        {
            try { Directory.Delete(root, true); } catch (IOException) { }
        }
    }

    /// <summary>Puts a section into a state that shows the interesting looks (notes, problems, results).</summary>
    private static void PrepareSection(int index, SettingsViewModel viewModel)
    {
        switch (index)
        {
            case 0:
                viewModel.AssignHotkey(viewModel.HotkeyRows[7], viewModel.HotkeyRows[1].Value); // refused: already used
                break;
            case 1:
                viewModel.NewWorkspaceName = "Kunde: Müller";
                break;
            case 3:
                viewModel.ClaimPrintScreen = true;
                break;
        }
    }

    private static async Task Render(SettingsWindow window, string file)
    {
        var size = new Size(800, 580);
        // An unshown Window has no HWND and does not lay out its template, so its content is rendered directly.
        var content = (FrameworkElement)window.Content;
        content.Measure(size);
        content.Arrange(new Rect(size));
        content.UpdateLayout();
        await Dispatcher.Yield(DispatcherPriority.ContextIdle);
        content.UpdateLayout();

        var background = new DrawingVisual();
        using (var dc = background.RenderOpen()) dc.DrawRectangle((Brush)window.FindResource("BackgroundBrush"), null, new Rect(size));
        var bitmap = new RenderTargetBitmap(800, 580, 96, 96, PixelFormats.Pbgra32);
        bitmap.Render(background);
        bitmap.Render(content);
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bitmap));
        await using var stream = File.Create(file);
        encoder.Save(stream);
    }

    /// <summary>Pretends Windows holds the Print key: the two capture hotkeys fall back, the other Print combinations are taken outright.</summary>
    private sealed class FakeHotkeyHost : IHotkeyHost
    {
        public FakeHotkeyHost(AppSettings settings)
        {
            var effective = new Dictionary<HotkeyAction, Hotkey>();
            var fallback = new Dictionary<HotkeyAction, bool>();
            foreach (var action in Enum.GetValues<HotkeyAction>())
            {
                var wanted = HotkeyBindings.Get(settings, action);
                var taken = wanted.VirtualKey == 0x2C && wanted.Modifiers == HotkeyModifiers.None;
                effective[action] = taken ? HotkeyPlan.FallbackFor(action) ?? Hotkey.None : wanted;
                fallback[action] = taken && HotkeyPlan.FallbackFor(action) is not null;
            }
            Effective = effective;
            UsedFallback = fallback;
        }

        public IReadOnlyDictionary<HotkeyAction, Hotkey> Effective { get; }

        public IReadOnlyDictionary<HotkeyAction, bool> UsedFallback { get; }

        public void Reregister(AppSettings settings) { }

        public void Suspend() { }

        public void Resume() { }
    }

    private sealed class FakeRunKey : IRunKey
    {
        private string? value;

        public string? Read(string name) => value;

        public void Write(string name, string newValue) => value = newValue;

        public void Delete(string name) => value = null;
    }

    private sealed class FakePrintScreenKey : IPrintScreenKey
    {
        private int? value = 1;

        public int? Read() => value;

        public void Write(int newValue) => value = newValue;
    }
}
#endif
