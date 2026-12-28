using System.Windows.Input;

namespace CfgBox;

public sealed class RelayCommand : ICommand
{
    readonly Func<Task> execute;
    readonly Func<bool>? canExecute;

    public RelayCommand(Action action, Func<bool>? canExecute = null)
        : this(() => { action(); return Task.CompletedTask; }, canExecute) { }

    public RelayCommand(Func<Task> action, Func<bool>? canExecute = null)
    {
        execute = action;
        this.canExecute = canExecute;
    }

    public event EventHandler? CanExecuteChanged;
    public void Notify() => CanExecuteChanged?.Invoke(this, EventArgs.Empty);
    public bool CanExecute(object? parameter) => canExecute?.Invoke() ?? true;

    public Task ExecuteAsync(object? parameter) => CanExecute(parameter) ? execute() : Task.CompletedTask;

    // WPF's ICommand entry point is synchronous. Other callers can await ExecuteAsync.
    public async void Execute(object? parameter) => await ExecuteAsync(parameter);
}
