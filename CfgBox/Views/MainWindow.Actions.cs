using Microsoft.Win32;
using System.IO;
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

    void IUserInteraction.Reveal(string path)
    {
        try
        {
            bool exists = File.Exists(path);
            var target = path;
            if (!exists && !Directory.Exists(path))
            {
                var folder = Directory.GetParent(path);
                while (folder != null && !folder.Exists) folder = folder.Parent;
                if (folder == null) throw new DirectoryNotFoundException("Папка назначения недоступна.");
                target = folder.FullName;
            }
            var explorer = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe");
            using var process = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
            {
                FileName = explorer,
                Arguments = exists ? $"/select,\"{target}\"" : $"\"{target}\"",
                UseShellExecute = false
            });
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.ComponentModel.Win32Exception)
        {
            Prompt.Show(this, "Не удалось открыть Проводник", ex.Message);
        }
    }
}
