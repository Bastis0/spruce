using System;
using System.Windows.Input;

namespace Spruce.App.Workspace;

/// <summary>Minimal ICommand; CanExecute is re-queried by WPF after input events and on <see cref="CommandManager.InvalidateRequerySuggested"/>.</summary>
public sealed class RelayCommand(Action<object?> execute, Func<bool>? canExecute = null) : ICommand
{
    public event EventHandler? CanExecuteChanged
    {
        add => CommandManager.RequerySuggested += value;
        remove => CommandManager.RequerySuggested -= value;
    }

    public bool CanExecute(object? parameter) => canExecute?.Invoke() ?? true;

    public void Execute(object? parameter) => execute(parameter);
}
