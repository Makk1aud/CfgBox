using System.Diagnostics.CodeAnalysis;
using Microsoft.Win32;
using System.IO;
using System.Windows;

namespace CfgBox;

public partial class MainWindow
{
    const string ZipFilter = "Архив CfgBox (*.zip)|*.zip";

    async void ScanClick(object sender, RoutedEventArgs e) => await Run(async () =>
    {
        var local = await Task.Run(() => new Catalog());
        var selection = !ViewingArchive && !history ? SelectionKeys() : [];
        var files = await Task.Run(local.Scan);
        installedIcons.Clear();
        await LoadIcons(files);
        ShowFiles(local, files, null);
        RestoreSelection(selection);
    });

    void ImportClick(object sender, RoutedEventArgs e)
    {
        var picker = new OpenFileDialog { Filter = ZipFilter, Title = "Выберите архив CfgBox" };
        if (picker.ShowDialog(this) == true) OpenArchive(picker.FileName);
    }

    async void OpenArchive(string path) => await Run(async () =>
    {
        var local = await Task.Run(() => new Catalog());
        var files = await Task.Run(() => Archive.Read(path, local));
        await LoadIcons(files);
        imported.Clear();
        ShowFiles(local, files, path);
    });

    void ShowInExplorer(string path)
    {
        try
        {
            bool exists = File.Exists(path);
            var target = path;
            if (!exists)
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

    [MemberNotNullWhen(true, nameof(catalog))]
    bool ViewingLocalSettings => source is null && !history && catalog is not null;

    async void DeleteSettings(string name, List<Config> files, bool single = false)
    {
        if (!ViewingLocalSettings || name == Catalog.CustomApp) return;
        List<Config> preview;
        try
        {
            preview = catalog.DeletionFiles(files);
        }
        catch (Exception ex)
        {
            Prompt.Show(this, "Не удалось подготовить удаление", ex.Message);
            return;
        }
        if (!ConfirmSettingsDeletion(name, files, preview, single, catalog)) return;

        await Run(async () =>
        {
            var keep = Selected().Except(files).Select(f => f.Path).ToHashSet(StringComparer.OrdinalIgnoreCase);
            var offset = Scroll.VerticalOffset;
            var backup = await Task.Run(() => single
                ? Archive.DeleteConfig(files.Single(), catalog, BackupDir, preview)
                : Archive.DeleteSettings(name, files, catalog, BackupDir, preview));
            ShowFiles(catalog, await Task.Run(catalog.Scan), null, single ? name : null);
            Scroll.ScrollToVerticalOffset(offset);
            foreach (var row in rows) row.Box.IsChecked = keep.Contains(row.File.Path);
            UpdateSelection();
            var result = preview.Count == 1 ? "Конфиг удалён." : $"Удалено файлов — {preview.Count}.";
            Prompt.Show(this, result, "Копия доступна в разделе «Резервные копии».", paths: [backup]);
        });
    }

    static string DeletionLabel(List<Config> files, bool single)
    {
        bool includesMods = files.Any(file => Archive.IsMod(file.App, file.Key));
        if (single) return includesMods ? "Удалить мод" : "Удалить конфиг";
        return includesMods ? "Удалить все настройки и моды" : "Удалить все настройки";
    }

    bool ConfirmSettingsDeletion(string name, List<Config> files, List<Config> preview, bool single, Catalog local)
    {
        var message = preview.Count > files.Count
            ? $"CfgBox сохранит в ZIP и удалит перечисленные файлы ({preview.Count}), включая копии .bak, из которых OBS может вернуть прежние настройки."
            : single
            ? "CfgBox сохранит копию в разделе «Резервные копии» и удалит только указанный файл."
            : $"Будут удалены все перечисленные файлы ({files.Count}), даже если они не отмечены. Перед удалением CfgBox сохранит их в разделе «Резервные копии».";
        var action = DeletionLabel(files, single);
        return Prompt.Show(this, $"{action} {name}?",
            message, action, destructive: true,
            warning: local.RunningWarning(files), paths: preview.Select(f => f.Path));
    }

    async void ActionClick(object sender, RoutedEventArgs e)
    {
        var files = Selected();
        if (files.Count == 0) return;
        if (source is null) await ExportSelection(files);
        else await ImportSelection(source, files, catalog!);
    }

    async Task ExportSelection(List<Config> files)
    {
        var save = new SaveFileDialog { Filter = ZipFilter, FileName = $"CfgBox-{DateTime.Now:yyyy-MM-dd-HHmmss}.zip" };
        if (save.ShowDialog(this) != true) return;
        await Run(async () =>
        {
            await Task.Run(() => Archive.Export(save.FileName, files));
            Prompt.Show(this, "Архив сохранён", $"Файлов в архиве — {files.Count}.", paths: [save.FileName]);
        });
    }

    async Task ImportSelection(string archivePath, List<Config> files, Catalog local)
    {
        int replaced = files.Count(f => File.Exists(f.Path));
        var running = local.RunningWarning(files.Where(file => file.App != Catalog.CustomApp).ToList());
        var customFiles = files.Where(file => file.App == Catalog.CustomApp).ToList();
        string confirmation = customFiles.Count == 0 ? "" : "\nПроверьте пути назначения добавленных вручную файлов.";
        if (!Prompt.Show(this, "Импортировать настройки?",
            $"Заменить файлов — {replaced}. Создать новых — {files.Count - replaced}.\nИмпортируйте только доверенные архивы." + confirmation,
            "Импортировать", warning: running, paths: customFiles.Select(file => file.Path))) return;
        await Run(async () =>
        {
            var offset = Scroll.VerticalOffset;
            if (customFiles.Count > 0) local.ApproveCustomFiles(customFiles);
            var backup = await Task.Run(() => Archive.Import(archivePath, files, local, BackupDir));
            var pathWarning = RememberDestinations(local, customFiles);
            imported.Record(files);
            ShowFiles(local, visibleFiles, archivePath);
            Scroll.ScrollToVerticalOffset(offset);
            Prompt.Show(this, "Импорт завершён", $"Импортировано файлов — {files.Count}." +
                (backup == null ? "" : "\nПредыдущие настройки доступны в разделе «Резервные копии».") + pathWarning,
                paths: backup == null ? null : [backup]);
        });
    }
}
