using System;
using System.Linq;
using System.Windows;
using System.Windows.Media.Imaging;

namespace Spruce.App.Info;

/// <summary>Name, version, author and licence. Opens only from the tray menu, never on its own.</summary>
public partial class InfoWindow : Window
{
    public InfoWindow()
    {
        InitializeComponent();
        // Image would pick an arbitrary size from the .ico; take the largest one and let WPF scale it down.
        var icon = BitmapDecoder.Create(new Uri("pack://application:,,,/Assets/spruce.ico"), BitmapCreateOptions.None, BitmapCacheOption.OnLoad);
        Logo.Source = icon.Frames.OrderByDescending(f => f.PixelWidth).First();
        Loaded += (_, _) => CloseButton.Focus();
    }

    /// <summary>Restore if minimised and take focus.</summary>
    public void Bring()
    {
        if (WindowState == WindowState.Minimized) WindowState = WindowState.Normal;
        Activate();
    }

    private void Close_Click(object sender, RoutedEventArgs e) => Close();
}
