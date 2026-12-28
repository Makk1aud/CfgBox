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

    void AddFilesClick(object sender, RoutedEventArgs e)
    {
        if (!ViewingLocalSettings) return;
        CreateAddDialog(catalog).ShowDialog();
    }

    Window CreateAddDialog(Catalog local)
    {
        var dialog = new Window
        {
            Title = "Добавить в архив", ShowInTaskbar = false,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            Width = 510, Height = Math.Min(560, SystemParameters.WorkArea.Height * .85),
            ResizeMode = ResizeMode.NoResize, Background = Paint("Canvas"),
            Foreground = Paint("Ink"), FontFamily = FontFamily, FontSize = 14
        };
        if (IsLoaded) dialog.Owner = this;
        dialog.SourceInitialized += (_, _) => Prompt.DarkTitleBar(dialog);
        dialog.KeyDown += (_, args) =>
        {
            if (args.Key == System.Windows.Input.Key.Escape) dialog.Close();
        };
        var apps = new StackPanel { Margin = new(18,12,18,18) };
        var scroll = new ScrollViewer
        {
            Content = apps, VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled
        };
        var heading = Text("Куда добавить настройки?", "Ink", 19);
        heading.FontWeight = FontWeights.SemiBold;
        var layout = new DockPanel { Margin = new(0,12,0,0) };
        dialog.Content = layout;
        heading.Margin = new(18,6,18,14);
        Dock(layout, heading, System.Windows.Controls.Dock.Top);
        var input = new TextBox();
        var choices = new Dictionary<string, DockPanel>();
        var empty = Text("Приложения не найдены");
        empty.Margin = new(0,14,0,0);
        empty.Visibility = Visibility.Collapsed;
        var search = SearchField(input, filter =>
        {
            int shown = 0;
            foreach (var (name, row) in choices)
            {
                bool match = MatchesApp(name, filter);
                row.Visibility = match ? Visibility.Visible : Visibility.Collapsed;
                if (match) shown++;
            }
            empty.Visibility = shown == 0 ? Visibility.Visible : Visibility.Collapsed;
            scroll.ScrollToTop();
        });
        search.Margin = new(18,0,18,0);
        Dock(layout, search, System.Windows.Controls.Dock.Top);
        layout.Children.Add(scroll);
        dialog.Loaded += (_, _) => input.Focus();
        foreach (var app in local.SupportedApps.Order().Prepend(Catalog.CustomApp))
        {
            var row = new DockPanel { Margin = new(0,4,0,4) };
            Dock(row, AddCommands(app, dialog), System.Windows.Controls.Dock.Right);
            Dock(row, AppIcon(app, 24), System.Windows.Controls.Dock.Left);
            row.Children.Add(Text(app, app == Catalog.CustomApp ? "Primary" : "Ink"));
            choices.Add(app, row);
            apps.Children.Add(row);
        }
        apps.Children.Add(empty);
        return dialog;
    }

    StackPanel AddCommands(string app, Window? picker = null)
    {
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, Margin = new(8,3,8,3) };
        Button Command(string caption, Action add)
        {
            var button = new Button
            {
                Content = caption, Style = (Style)FindResource("OutlineButton"),
                Padding = new(10,4,10,4), Margin = new(4,0,0,0), MinHeight = 32, FontSize = 13
            };
            System.Windows.Automation.AutomationProperties.SetName(button, $"{caption} — {app}");
            button.Click += (_, _) =>
            {
                picker?.Close();
                add();
            };
            return button;
        }
        buttons.Children.Add(Command("＋ Файлы", () => AddCustomFiles(app)));
        buttons.Children.Add(Command("＋ Папка", () => AddCustomFolder(app)));
        return buttons;
    }

    async void AddCustomFiles(string app)
    {
        if (!ViewingLocalSettings) return;
        var picker = new OpenFileDialog
        {
            Title = $"Добавить файлы — {app}", Multiselect = true,
            Filter = "Все файлы (*.*)|*.*"
        };
        if (picker.ShowDialog(this) != true) return;
        var paths = picker.FileNames.ToHashSet(StringComparer.OrdinalIgnoreCase);
        await AddToExport(app, local => local.AddCustomFiles(paths, app), paths.Contains);
    }

    async void AddCustomFolder(string app)
    {
        if (!ViewingLocalSettings) return;
        var picker = new OpenFolderDialog { Title = $"Добавить папку с вложенными файлами — {app}" };
        if (picker.ShowDialog(this) != true) return;
        var folder = picker.FolderName;
        var prefix = Path.EndsInDirectorySeparator(folder) ? folder : folder + Path.DirectorySeparatorChar;
        await AddToExport(app, local => local.AddCustomFolder(folder, app),
            path => path.StartsWith(prefix, StringComparison.OrdinalIgnoreCase));
    }

    Task AddToExport(string app, Action<Catalog> add, Func<string, bool> matches) => Run(async () =>
    {
        if (!ViewingLocalSettings) return;
        var local = catalog;
        var selection = SelectionKeys();
        await Task.Run(() => add(local));
        var files = await Task.Run(local.Scan);
        var added = files.Where(file => file.App == app && matches(file.Path)).ToList();
        foreach (var file in added) selection.Add((file.App, file.Key));
        var target = added.FirstOrDefault();
        if (target != null && !MatchesApp(target.App, query)) appSearch.Clear();
        ShowFiles(local, files, null, target?.App ?? app);
        RestoreSelection(selection);
        if (target == null)
            Prompt.Show(this, "Файлы не добавлены", "Проверьте доступность файлов и не включены ли они в другое приложение.");
        else
            rows.FirstOrDefault(row => row.File == target).Box?.BringIntoView();
    });

    async void ForgetCustomFile(Config file, bool wholeFolder = false)
    {
        if (!ViewingLocalSettings) return;
        var local = catalog;
        await Run(async () =>
        {
            var selection = SelectionKeys();
            var offset = Scroll.VerticalOffset;
            if (wholeFolder && file.FolderKey is { } folder)
                await Task.Run(() => local.ForgetCustomFolder(folder));
            else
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
        var picker = new OpenFolderDialog
        {
            Title = file.FolderKey == null ? $"Выберите папку для файла «{file.Label}»"
                : "Выберите корневую папку для всей группы с сохранением вложенных папок"
        };
        var current = Path.GetDirectoryName(file.Path);
        if (file.FolderKey == null && Directory.Exists(current)) picker.InitialDirectory = current;
        if (picker.ShowDialog(this) != true) return;

        await Run(() =>
        {
            var selection = SelectionKeys();
            var offset = Scroll.VerticalOffset;
            var updated = local.ChooseFolder(file, picker.FolderName);
            var unchanged = new List<Config>();
            for (int i = 0; i < visibleFiles.Count; i++)
            {
                var other = visibleFiles[i];
                bool sameFolder = file.FolderKey != null && other.FolderKey == file.FolderKey;
                var destination = other == file ? updated : sameFolder ? local.RefreshDestination(other) : other;
                visibleFiles[i] = destination;
                if (imported.Contains(other) && StringComparer.OrdinalIgnoreCase.Equals(other.Path, destination.Path))
                    unchanged.Add(other);
            }
            imported.Clear();
            imported.Record(unchanged);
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
                Content = file.FolderKey == null ? "Выбрать папку" : "Корень для всей папки",
                ToolTip = file.FolderKey == null ? null : $"Изменить назначение всей папки «{Path.GetFileName(file.FolderKey)}»",
                Style = (Style)FindResource("OutlineButton"),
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
