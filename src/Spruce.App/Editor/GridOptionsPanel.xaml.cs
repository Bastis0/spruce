using System.Windows.Controls;

namespace Spruce.App.Editor;

/// <summary>The grid options (show, snap, spacing, visibility) shown in the drop-down next to the "Raster" button; its DataContext is a <see cref="GridOptions"/>.</summary>
public partial class GridOptionsPanel : UserControl
{
    public GridOptionsPanel() => InitializeComponent();
}
