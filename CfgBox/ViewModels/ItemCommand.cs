using System.Windows.Input;

namespace CfgBox;

public sealed class ItemCommand<T>(Action<T> run) : ICommand
{
    public event EventHandler? CanExecuteChanged { add { } remove { } }
    public bool CanExecute(object? parameter) => parameter is T;
    public void Execute(object? parameter)
    {
        if (parameter is T item) run(item);
    }
}
