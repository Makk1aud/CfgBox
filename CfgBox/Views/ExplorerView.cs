using System.IO;
using System.Windows;

namespace CfgBox;

internal static class ExplorerView
{
    internal static void Reveal(Window owner, string path)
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
            Prompt.Show(owner, "Не удалось открыть Проводник", ex.Message);
        }
    }
}
