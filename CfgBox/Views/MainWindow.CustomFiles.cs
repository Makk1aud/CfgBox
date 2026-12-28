using Microsoft.Win32;
using System.IO;
using System.Windows;
using System.Windows.Controls;

namespace CfgBox;

public partial class MainWindow
{
    static string RememberDestinations(Catalog local, List<Config> files)
    {
        if (files.Count == 0) return "";
        try
        {
            local.RememberImports(files);
            return "";
        }
        catch (Exception ex)
        {
            return $"\nНе удалось запомнить пути — {ex.Message}";
        }
    }

    async void AddFilesClick(object sender, RoutedEventArgs e)
    {
        if (!ViewingLocalSettings) return;
        var local = catalog;
        var picker = new OpenFileDialog
        {
            Title = "Добавить файлы настроек",
            Multiselect = true,
            Filter = "Все файлы (*.*)|*.*"
        };
        if (picker.ShowDialog(this) != true) return;

        await Run(async () =>
        {
            var paths = picker.FileNames.ToHashSet(StringComparer.OrdinalIgnoreCase);
            await Task.Run(() => local.AddCustomFiles(paths));
            var files = await Task.Run(local.Scan);
            var selection = SelectionKeys();
            foreach (var file in files.Where(file => paths.Contains(file.Path)))
                selection.Add((file.App, file.Key));
            ShowFiles(local, files, null, Catalog.CustomApp);
            RestoreSelection(selection);
        });
    }

    async void ForgetCustomFile(Config file)
    {
        if (!ViewingLocalSettings) return;
        var local = catalog;
        await Run(async () =>
        {
            var selection = SelectionKeys();
            var offset = Scroll.VerticalOffset;
            await Task.Run(() => local.ForgetCustomFile(file.Key));
            var files = await Task.Run(local.Scan);
            ShowFiles(local, files, null);
            RestoreSelection(selection);
            Scroll.ScrollToVerticalOffset(offset);
        });
    }

    HashSet<(string App, string Key)> SelectionKeys() =>
        Selected().Select(file => (file.App, file.Key)).ToHashSet();

    void RestoreSelection(HashSet<(string App, string Key)> selection)
    {
        foreach (var (box, file) in rows)
            box.IsChecked = selection.Contains((file.App, file.Key));
        UpdateSelection();
    }

    async void ChooseDestination(Config file)
    {
        if (!ViewingArchive || catalog is not { } local) return;
        var picker = new OpenFolderDialog { Title = $"Выберите папку для файла «{file.Label}»" };
        var current = Path.GetDirectoryName(file.Path);
        if (Directory.Exists(current)) picker.InitialDirectory = current;
        if (picker.ShowDialog(this) != true) return;

        await Run(() =>
        {
            var selection = SelectionKeys();
            var offset = Scroll.VerticalOffset;
            var updated = local.ChooseFolder(file, picker.FolderName);
            if (imported.Contains(file) && !StringComparer.OrdinalIgnoreCase.Equals(file.Path, updated.Path))
            {
                var unchanged = visibleFiles.Where(other => other != file && imported.Contains(other)).ToArray();
                imported.Clear();
                imported.Record(unchanged);
            }
            visibleFiles[visibleFiles.IndexOf(file)] = updated;
            if (string.IsNullOrEmpty(file.Path)) selection.Add((updated.App, updated.Key));
            ShowFiles(local, visibleFiles, source);
            RestoreSelection(selection);
            Scroll.ScrollToVerticalOffset(offset);
            return Task.CompletedTask;
        });
    }

    StackPanel CustomFileDetails(Config file, DockPanel line, bool incoming)
    {
        var panel = new StackPanel();
        panel.Children.Add(line);
        var destination = new DockPanel { Margin = new(45,0,14,12) };
        if (incoming)
        {
            var choose = new Button
            {
                Content = "Выбрать папку", Style = (Style)FindResource("OutlineButton"),
                Padding = new(10,4,10,4), Margin = new(12,0,0,0), FontSize = 12,
                MinHeight = 30, VerticalAlignment = VerticalAlignment.Center
            };
            choose.Click += (_, _) => ChooseDestination(file);
            System.Windows.Automation.AutomationProperties.SetName(choose, $"Выбрать папку — {file.Label}");
            Dock(destination, choose, System.Windows.Controls.Dock.Right);
        }
        var path = string.IsNullOrEmpty(file.Path)
            ? Text("Укажите папку для импорта", "Warning", 12)
            : Text((incoming ? "Назначение · " : "Источник · ") + file.Path, "Muted", 12);
        path.TextWrapping = TextWrapping.Wrap;
        path.TextTrimming = TextTrimming.None;
        destination.Children.Add(path);
        panel.Children.Add(destination);
        return panel;
    }
}
