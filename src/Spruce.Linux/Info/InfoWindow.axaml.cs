using Avalonia.Controls;
using Avalonia.Markup.Xaml;
using Avalonia.Media.Imaging;
using Avalonia.Platform;

namespace Spruce.Linux.Info;

/// <summary>Name, version, author and licence. Opens only from the tray menu, never on its own.</summary>
public partial class InfoWindow : Window
{
    public InfoWindow() : this(null) { }

    public InfoWindow(Action? showManual)
    {
        AvaloniaXamlLoader.Load(this);
        using (var icon = AssetLoader.Open(new Uri("avares://spruce/Assets/spruce.ico")))
            this.FindControl<Image>("Logo")!.Source = new Bitmap(icon);
        var close = this.FindControl<Button>("CloseButton")!;
        close.Click += (_, _) => Close();
        this.FindControl<Button>("ManualButton")!.Click += (_, _) => showManual?.Invoke();
        Opened += (_, _) => close.Focus();
    }

    /// <summary>Show if hidden, restore if minimised, and take focus.</summary>
    public void Bring()
    {
        if (!IsVisible) Show();
        if (WindowState == WindowState.Minimized) WindowState = WindowState.Normal;
        Activate();
    }
}
