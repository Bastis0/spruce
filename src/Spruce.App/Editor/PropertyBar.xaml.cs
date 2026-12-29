using System.Linq;
using System.Windows.Controls;
using System.Windows.Input;

namespace Spruce.App.Editor;

/// <summary>
/// The bar below the picture: the properties of the selected object or, with nothing selected, the defaults of the active
/// tool. All values live in the view model; this class only guards the "Beginnen bei", "Nummer" and "Weiter mit" boxes.
/// </summary>
public partial class PropertyBar : UserControl
{
    public PropertyBar() => InitializeComponent();

    private void NumberingBox_PreviewTextInput(object sender, TextCompositionEventArgs e) =>
        e.Handled = !e.Text.All(char.IsDigit);

    private void NumberingBox_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key is not (Key.Enter or Key.Return)) return;
        ((TextBox)sender).GetBindingExpression(TextBox.TextProperty)?.UpdateSource();
        Keyboard.ClearFocus();
        e.Handled = true;
    }

    /// <summary>Mouse wheel over the box steps the number, which is quicker than typing for a few steps.</summary>
    private void NumberingBox_MouseWheel(object sender, MouseWheelEventArgs e)
    {
        if (DataContext is not EditorViewModel vm) return;
        vm.NumberingStart += e.Delta > 0 ? 1 : -1;
        e.Handled = true;
    }

    /// <summary>Mouse wheel over "Nummer": the selected step one place later (up) or earlier (down) in the sequence.</summary>
    private void StepNumberBox_MouseWheel(object sender, MouseWheelEventArgs e)
    {
        if (DataContext is not EditorViewModel vm) return;
        vm.MoveSelectedStep(e.Delta > 0 ? 1 : -1); // like the number itself: up = higher number = later
        e.Handled = true;
    }
}
