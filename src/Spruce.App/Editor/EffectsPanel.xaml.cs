using System.Linq;
using System.Windows.Controls;
using System.Windows.Input;

namespace Spruce.App.Editor;

/// <summary>The "Bildeffekte" side panel. All values live in <see cref="EffectsPanelViewModel"/>; this class only guards the text boxes.</summary>
public partial class EffectsPanel : UserControl
{
    public EffectsPanel() => InitializeComponent();

    private void Digits_PreviewTextInput(object sender, TextCompositionEventArgs e) =>
        e.Handled = !e.Text.All(char.IsDigit);

    /// <summary>Enter takes the entry over and returns the focus to the canvas.</summary>
    private void Box_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key is not (Key.Enter or Key.Return)) return;
        ((TextBox)sender).GetBindingExpression(TextBox.TextProperty)?.UpdateSource();
        Keyboard.ClearFocus();
        e.Handled = true;
    }
}
