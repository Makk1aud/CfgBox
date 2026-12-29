using Microsoft.Win32;
using System.Windows;

namespace CfgBox;

public partial class MainWindow : IUserInteraction
{
    const string ZipFilter = "Архив CfgBox (*.zip)|*.zip";

    string? IUserInteraction.OpenZip()
    {
        var picker = new OpenFileDialog { Filter = ZipFilter, Title = "Выберите архив CfgBox" };
        return picker.ShowDialog(this) == true ? picker.FileName : null;
    }

    string? IUserInteraction.SaveZip()
    {
        var picker = new SaveFileDialog { Filter = ZipFilter, FileName = $"CfgBox-{DateTime.Now:yyyy-MM-dd-HHmmss}.zip" };
        return picker.ShowDialog(this) == true ? picker.FileName : null;
    }

    bool IUserInteraction.Ask(string title, string message, string? action, bool destructive,
        string? warning, IEnumerable<string>? paths) =>
        Prompt.Show(this, title, message, action, destructive, warning, paths);

    void IUserInteraction.Reveal(string path) => ExplorerView.Reveal(this, path);
}
