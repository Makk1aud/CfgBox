using System.Windows.Input;

namespace CfgBox;

public sealed class ItemCommand<T>(Func<T, Task> run) : ICommand
{
    public ItemCommand(Action<T> action) : this(item => { action(item); return Task.CompletedTask; }) { }

    public event EventHandler? CanExecuteChanged { add { } remove { } }
    public bool CanExecute(object? parameter) => parameter is T;
    public Task ExecuteAsync(object? parameter) => parameter is T item ? run(item) : Task.CompletedTask;
    public async void Execute(object? parameter) => await ExecuteAsync(parameter);
}
