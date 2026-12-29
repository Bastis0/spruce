using System.Windows.Input;

namespace Spruce.Linux.Workspace;

/// <summary>Minimal ICommand. Nothing re-queries CanExecute by itself here: the owner calls <see cref="RaiseCanExecuteChanged"/>.</summary>
public sealed class RelayCommand(Action<object?> execute, Func<bool>? canExecute = null) : ICommand
{
    public event EventHandler? CanExecuteChanged;

    public bool CanExecute(object? parameter) => canExecute?.Invoke() ?? true;

    public void Execute(object? parameter) => execute(parameter);

    public void RaiseCanExecuteChanged() => CanExecuteChanged?.Invoke(this, EventArgs.Empty);
}
