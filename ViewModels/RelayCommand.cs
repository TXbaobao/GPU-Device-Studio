using System.Windows.Input;

namespace GpuManager.ViewModels;

public sealed class RelayCommand : ICommand
{
    private readonly Func<object?, Task>? _asyncAction;
    private readonly Action<object?>? _action;
    private readonly Func<object?, bool>? _canExecute;

    public RelayCommand(Action<object?> action, Func<object?, bool>? canExecute = null)
    {
        _action = action;
        _canExecute = canExecute;
    }

    public RelayCommand(Func<object?, Task> asyncAction, Func<object?, bool>? canExecute = null)
    {
        _asyncAction = asyncAction;
        _canExecute = canExecute;
    }

    public event EventHandler? CanExecuteChanged;

    public bool CanExecute(object? parameter) => _canExecute?.Invoke(parameter) ?? true;

    public async void Execute(object? parameter)
    {
        if (_asyncAction is not null)
        {
            await _asyncAction(parameter);
        }
        else
        {
            _action?.Invoke(parameter);
        }
    }

    public void RaiseCanExecuteChanged() => CanExecuteChanged?.Invoke(this, EventArgs.Empty);
}
