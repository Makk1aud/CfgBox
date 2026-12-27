using Microsoft.Win32;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace CfgBox;

public partial class MainWindow : Window
{
    static readonly string BackupDir = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "CfgBox", "Backups");
    const string ZipFilter = "Архив CfgBox (*.zip)|*.zip";
    readonly List<(CheckBox Box, Config File)> rows = [];
    readonly List<Action> refreshGroups = [];
    readonly ImportStatus imported = new();
    readonly HashSet<string> expandedGroups = [];
    readonly HashSet<string> expandedBackups = new(StringComparer.OrdinalIgnoreCase);
    readonly Dictionary<string, BitmapSource> installedIcons = [];
    readonly Dictionary<string, TextBlock> activityLabels = [];
    readonly System.Windows.Threading.DispatcherTimer activityTimer = new() { Interval = TimeSpan.FromSeconds(3) };
    List<Config> visibleFiles = [];
    bool checkingActivity;
    Catalog? catalog;
    string? source;
    bool history;

    public MainWindow()
    {
        InitializeComponent();
        SourceInitialized += (_, _) => Prompt.DarkTitleBar(this);
        activityTimer.Tick += async (_, _) => await RefreshActivity();
        Loaded += (_, _) => activityTimer.Start();
        Closed += (_, _) => activityTimer.Stop();
        Loaded += ScanClick;
        Closing += (_, e) => e.Cancel = !Shell.IsEnabled;
    }

    void SetActivity(TextBlock label, string status)
    {
        label.Visibility = status.Length == 0 ? Visibility.Collapsed : Visibility.Visible;
        label.Text = "●  " + status;
        label.Foreground = Paint(status == "Запущено" ? "Primary" : "Warning");
    }

    async Task RefreshActivity()
    {
        if (checkingActivity || catalog == null || activityLabels.Count == 0 ||
            WindowState == WindowState.Minimized || !Shell.IsEnabled) return;
        checkingActivity = true;
        try
        {
            var local = catalog;
            var apps = activityLabels.Keys.ToArray();
            var states = await Task.Run(() => apps.ToDictionary(app => app, local.ActivityLabel));
            if (catalog != local) return;
            foreach (var (app, status) in states)
                if (activityLabels.TryGetValue(app, out var label) && label.Text != "●  " + status)
                    SetActivity(label, status);
        }
        finally { checkingActivity = false; }
    }

    async Task Run(Func<Task> operation)
    {
        if (!Shell.IsEnabled) return;
        Shell.IsEnabled = false;
        Loading.Visibility = Visibility.Visible;
        try { await operation(); }
        catch (Exception ex) { Prompt.Show(this, "Не удалось выполнить операцию", ex.Message); }
        finally
        {
            Shell.IsEnabled = true;
            Loading.Visibility = Visibility.Hidden;
        }
    }

    async void ScanClick(object sender, RoutedEventArgs e) => await Run(async () =>
    {
        var local = await Task.Run(() => new Catalog());
        var files = await Task.Run(local.Scan);
        installedIcons.Clear();
        await LoadIcons(files);
        ShowFiles(local, files, null);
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

    void SecondaryClick(object sender, RoutedEventArgs e)
    {
        if (history || source == null) ScanOrRefresh();
        else ImportClick(sender, e);
    }

    void ScanOrRefresh()
    {
        if (history) HistoryClick(this, new());
        else ScanClick(this, new());
    }

    Brush Paint(string token) => (Brush)FindResource(token);
    static string Plural(int n, string one, string few, string many) => (n % 100) is 11 or 12 or 13 or 14
        ? many : (n % 10) switch { 1 => one, 2 or 3 or 4 => few, _ => many };

    static string Size(long bytes) => bytes switch
    {
        >= 1048576 => $"{bytes / 1048576d:0.#} МБ",
        >= 1024 => $"{bytes / 1024d:0.#} КБ",
        _ => $"{bytes} Б"
    };

    void ResetView(Button active, string title, string hint)
    {
        foreach (var tab in new[] { ExportTab, ImportTab, HistoryTab })
        {
            if (tab == active)
            {
                tab.Background = Paint("Selected");
                tab.Foreground = Paint("Primary");
            }
            else
            {
                tab.ClearValue(BackgroundProperty);
                tab.ClearValue(ForegroundProperty);
            }
        }
        history = active == HistoryTab;
        Heading.Text = title;
        Hint.Text = hint;
        SecondaryLabel.Text = active == ImportTab ? "Другой архив" : "Обновить";
        SecondaryIcon.Data = (Geometry)FindResource(active == ImportTab ? "Folder" : "Refresh");
        Hint.FontFamily = active == ImportTab ? new FontFamily("Consolas") : FontFamily;
        Footer.Visibility = SelectAll.Visibility = history ? Visibility.Collapsed : Visibility.Visible;
        rows.Clear();
        activityLabels.Clear();
        visibleFiles = [];
        refreshGroups.Clear();
        Cards.Children.Clear();
        Scroll.ScrollToTop();
    }

    void ShowFiles(Catalog local, List<Config> files, string? zip, string? expandedApp = null)
    {
        var sameView = catalog == local && source == zip && !history;
        if (!sameView) expandedGroups.Clear();
        if (expandedApp != null) expandedGroups.Add(expandedApp);
        catalog = local;
        source = zip;
        bool incoming = zip != null;
        ResetView(incoming ? ImportTab : ExportTab, incoming ? "Импорт настроек" : "Экспорт настроек",
            incoming ? Path.GetFileName(zip)! : "Локальные настройки");
        visibleFiles = files;
        Hint.ToolTip = zip;
        ActionLabel.Text = incoming ? "Импортировать" : "Создать архив";
        ActionIcon.Data = (Geometry)FindResource(incoming ? "Download" : "Upload");
        Note.Text = incoming ? "Перед заменой сохраним копию текущих файлов." : "Архив ZIP без шифрования.";
        var groups = files.GroupBy(f => f.App).OrderBy(g => g.Key).ToList();
        Count.Text = $"{groups.Count} {Plural(groups.Count, "приложение", "приложения", "приложений")}   ·   {files.Count} {Plural(files.Count, "файл", "файла", "файлов")}";
        if (files.Count == 0) Empty(incoming ? "В архиве нет настроек." :
            "Конфиги пока не найдены\n\nПоддерживаются Counter-Strike 2, OBS Studio, Visual Studio Code и Minecraft Java. Запустите нужную программу, сохраните настройки и нажмите «Обновить».");
        if (incoming && !sameView && groups.Count > 0)
        {
            var first = groups.FirstOrDefault(g => g.Any(f => !string.IsNullOrEmpty(f.Path))) ?? groups[0];
            expandedGroups.Add(first.Key);
        }
        foreach (var group in groups) AddGroup(group.Key, group.ToList(), incoming, expandedGroups.Contains(group.Key));
        UpdateSelection();
    }

    TextBlock Text(string text, string color = "Muted", double size = 14) => new()
    {
        Text = text, Foreground = Paint(color), FontSize = size, VerticalAlignment = VerticalAlignment.Center,
        TextTrimming = TextTrimming.CharacterEllipsis
    };

    void Empty(string text)
    {
        var info = Text(text, "Muted", 15);
        info.TextWrapping = TextWrapping.Wrap;
        info.Margin = new Thickness(15, 32, 15, 12);
        Cards.Children.Add(info);
    }

    static void Dock(Panel panel, UIElement child, Dock side)
    {
        DockPanel.SetDock(child, side);
        panel.Children.Add(child);
    }

    System.Windows.Shapes.Path FolderIcon() => new()
    {
        Data = Geometry.Parse("M2,16 V4 Q2,2 4,2 H9 L11.5,4.5 H18 Q20,4.5 20,6.5 V8 " +
                              "M2,16 Q2,18 4,18 H18 Q19.5,18 20,16.5 L23,9.5 Q23.5,8 22,8 H7 Q5.5,8 5,9.5 L2,16"),
        Stroke = Paint("Primary"), StrokeThickness = 1.65, StrokeLineJoin = PenLineJoin.Round,
        StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round,
        Stretch = Stretch.Uniform, Width = 21, Height = 17
    };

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

    async void DeleteSettings(string name, List<Config> files, bool single = false)
    {
        if (source != null || history || catalog == null) return;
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
        var message = preview.Count > files.Count
            ? $"CfgBox сохранит в ZIP и удалит перечисленные файлы ({preview.Count}), включая копии .bak, из которых OBS может вернуть прежние настройки."
            : single
            ? "CfgBox сохранит копию в разделе «Резервные копии» и удалит только указанный файл."
            : $"Будут удалены все перечисленные файлы ({files.Count}), даже если они не отмечены. Перед удалением CfgBox сохранит их в разделе «Резервные копии».";
        if (!Prompt.Show(this, single ? $"Удалить конфиг {name}?" : $"Удалить все настройки {name}?",
            message, single ? "Удалить конфиг" : "Удалить все настройки", destructive: true,
            warning: catalog.RunningWarning(files), paths: preview.Select(f => f.Path))) return;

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

    async Task LoadIcons(IEnumerable<Config> files)
    {
        var missing = files.Select(f => f.App).Distinct()
            .Where(name => name is "Counter-Strike 2" or "OBS Studio" or "Visual Studio Code" or "Minecraft")
            .Where(name => !installedIcons.ContainsKey(name)).ToArray();
        if (missing.Length == 0) return;
        var icons = await Task.Run(() => missing.ToDictionary(name => name, InstalledIcons.Load));
        foreach (var (name, icon) in icons)
            if (icon != null) installedIcons[name] = icon;
    }

    Border AppIcon(string name, double size = 36)
    {
        if (installedIcons.TryGetValue(name, out var bitmap))
        {
            var image = new Image { Source = bitmap, Stretch = Stretch.Uniform };
            RenderOptions.SetBitmapScalingMode(image, BitmapScalingMode.HighQuality);
            return new Border { Width = size, Height = size, Margin = new(8,0,10,0), Child = image };
        }
        // An imported archive may refer to software that isn't installed yet.
        var shape = name switch
        {
            "Counter-Strike 2" => "M12 3 A9 9 0 1 1 11.99 3 M12 0 V7 M12 17 V24 M0 12 H7 M17 12 H24 M11 12 H13",
            "Visual Studio Code" => "M7 6 L1 12 7 18 M17 6 L23 12 17 18 M14 3 L10 21",
            "OBS Studio" => "M4 5 H14 Q16 5 16 7 V17 Q16 19 14 19 H4 Q2 19 2 17 V7 Q2 5 4 5 Z M16 10 L22 6 V18 L16 14 M6 9 H8",
            "Minecraft" => "M12 1 L22 6.5 22 17.5 12 23 2 17.5 2 6.5 Z M2 6.5 L12 12 22 6.5 M12 12 V23 M7 4 L17 9.25 M17 4 L7 9.25",
            _ => "M2 3 H22 V21 H2 Z M6 9 H18 M6 15 H12"
        };
        var tint = name switch
        {
            "Counter-Strike 2" => Color.FromRgb(249,171,73),
            "Visual Studio Code" => Color.FromRgb(88,171,255),
            "OBS Studio" => Color.FromRgb(173,147,250),
            "Minecraft" => Color.FromRgb(98,207,136),
            _ => Colors.Silver
        };
        return new Border
        {
            Width = size, Height = size, CornerRadius = new(size / 4),
            Background = new SolidColorBrush(tint) { Opacity = .13 },
            Margin = new(8,0,10,0),
            Child = new System.Windows.Shapes.Path
            {
                Data = Geometry.Parse(shape), Width = size * .62, Height = size * .62,
                Stroke = new SolidColorBrush(tint), StrokeThickness = 1.7, Stretch = Stretch.Uniform,
                StrokeLineJoin = PenLineJoin.Round, StrokeStartLineCap = PenLineCap.Round,
                StrokeEndLineCap = PenLineCap.Round, VerticalAlignment = VerticalAlignment.Center,
                HorizontalAlignment = HorizontalAlignment.Center
            }
        };
    }

    void AddGroup(string name, List<Config> files, bool incoming, bool expanded)
    {
        var stack = new StackPanel();
        var card = new Border
        {
            Background = Paint("Panel"), CornerRadius = new(10), Margin = new(0,0,0,10),
            BorderBrush = Paint("Hairline"), BorderThickness = new(1), Child = stack
        };
        Cards.Children.Add(card);
        var header = new DockPanel { Margin = new(7,0,12,0), MinHeight = 62 };
        stack.Children.Add(header);
        var all = new CheckBox { VerticalAlignment = VerticalAlignment.Center, ToolTip = "Все файлы • " + name };
        Dock(header, all, System.Windows.Controls.Dock.Left);

        var details = new StackPanel { Visibility = expanded ? Visibility.Visible : Visibility.Collapsed };
        stack.Children.Add(details);
        var title = new DockPanel();
        Dock(title, AppIcon(name), System.Windows.Controls.Dock.Left);
        var arrow = new System.Windows.Shapes.Path
        {
            Data = Geometry.Parse("M1 1 L7 7 13 1"), Stroke = Paint("Muted"), StrokeThickness = 1.7,
            StrokeLineJoin = PenLineJoin.Round, VerticalAlignment = VerticalAlignment.Center,
            RenderTransformOrigin = new Point(.5,.5), RenderTransform = new RotateTransform(expanded ? 180 : 0)
        };
        arrow.Margin = new(14,0,0,0);
        Dock(title, arrow, System.Windows.Controls.Dock.Right);
        Dock(title, Text(Size(files.Sum(f => f.Size)), "Muted", 12), System.Windows.Controls.Dock.Right);
        var count = Text("", "Muted", 12);
        count.Margin = new(4,0,16,0);
        Dock(title, count, System.Windows.Controls.Dock.Right);
        var heading = Text(name, "Ink", 15);
        heading.FontWeight = FontWeights.SemiBold;
        var badges = new WrapPanel { VerticalAlignment = VerticalAlignment.Center };
        heading.Margin = new(0,0,12,0);
        badges.Children.Add(heading);
        var activity = Text("", "Primary", 12);
        activity.Margin = new(0,0,12,0);
        activityLabels.Add(name, activity);
        SetActivity(activity, catalog!.ActivityLabel(name));
        badges.Children.Add(activity);
        if (incoming && imported.Label(files) is { Length: > 0 } result)
        {
            var done = Text("✓  " + result, "Primary", 12);
            done.Margin = new(0,0,8,0);
            badges.Children.Add(done);
        }
        title.Children.Add(badges);
        var expand = new Button { Style = (Style)FindResource("LinkButton"), Content = title, HorizontalContentAlignment = HorizontalAlignment.Stretch,
            Padding = new(0,10,4,10), ToolTip = "Показать или скрыть файлы" };
        System.Windows.Automation.AutomationProperties.SetName(expand, $"Список файлов — {name}");
        System.Windows.Automation.AutomationProperties.SetName(all, $"Все файлы — {name}");
        expand.Click += (_, _) =>
        {
            var show = details.Visibility != Visibility.Visible;
            if (show) expandedGroups.Add(name);
            else expandedGroups.Remove(name);
            details.Visibility = show ? Visibility.Visible : Visibility.Collapsed;
            arrow.RenderTransform = new RotateTransform(show ? 180 : 0);
        };
        header.Children.Add(expand);

        var boxes = new List<CheckBox>();
        foreach (var file in files)
        {
            bool available = !string.IsNullOrEmpty(file.Path);
            var line = new DockPanel { Margin = new(35,0,7,0), ToolTip = available ? file.Path : "Проверьте установку игры и аккаунт Steam" };
            var box = new CheckBox { IsEnabled = available, VerticalAlignment = VerticalAlignment.Center, Margin = new(0,0,6,0) };
            System.Windows.Automation.AutomationProperties.SetName(box, file.Label);
            Dock(line, box, System.Windows.Controls.Dock.Left);
            bool exists = available && File.Exists(file.Path);
            var location = new Button
            {
                Content = FolderIcon(), Style = (Style)FindResource("LinkButton"), Width = 44, Height = 44,
                Padding = new(8,6,8,6), Margin = new(12,0,0,0), VerticalAlignment = VerticalAlignment.Center,
                IsEnabled = available, Background = Brushes.Transparent,
                ToolTip = !available ? "Путь недоступен" : exists ? "Показать файл в Проводнике" : "Открыть ближайшую существующую папку"
            };
            System.Windows.Automation.AutomationProperties.SetName(location, $"{location.ToolTip} — {file.Label}");
            void Reveal(object sender, RoutedEventArgs e) => ShowInExplorer(file.Path);
            location.Click += Reveal;
            var reveal = new MenuItem
            {
                Header = available && !exists ? "Перейти к папке" : "Перейти к файлу",
                Icon = FolderIcon(), IsEnabled = available, Style = (Style)FindResource("FileCommand")
            };
            reveal.Click += Reveal;
            var menu = new ContextMenu { Style = (Style)FindResource("FileMenu"), Items = { reveal } };
            if (!incoming && available)
            {
                var delete = DeleteCommand("Удалить конфиг");
                delete.IsEnabled = exists;
                delete.Click += (_, _) => DeleteSettings(name, [file], single: true);
                menu.Items.Add(delete);
            }
            Dock(line, location, System.Windows.Controls.Dock.Right);
            Dock(line, Text(Size(file.Size), "Muted", 12), System.Windows.Controls.Dock.Right);
            if (incoming)
            {
                var state = imported.Contains(file) ? Text("✓  Импортировано", "Primary", 12) :
                    Text(!available ? "Недоступно" : exists ? "Заменить" : "Новый файл", available ? "Muted" : "Warning", 12);
                state.Margin = new(10,0,20,0);
                Dock(line, state, System.Windows.Controls.Dock.Right);
            }
            var label = Text(file.Label, "Ink", 13);
            label.TextWrapping = TextWrapping.Wrap;
            label.TextTrimming = TextTrimming.None;
            label.ToolTip = file.Label + "\n" + file.Path;
            var toggle = new Button { Style = (Style)FindResource("LinkButton"), Content = label, HorizontalContentAlignment = HorizontalAlignment.Stretch,
                Padding = new(0,11,0,11), IsEnabled = available };
            toggle.Click += (_, _) => { box.IsChecked = box.IsChecked != true; UpdateSelection(); };
            line.Children.Add(toggle);
            details.Children.Add(new Border
            {
                BorderBrush = Paint("Divider"), BorderThickness = new(0,1,0,0), Child = line,
                Background = Brushes.Transparent,
                ContextMenu = menu
            });
            if (!available) continue;
            boxes.Add(box);
            rows.Add((box,file));
            box.Click += (_, _) => UpdateSelection();
        }
        if (!incoming)
        {
            var remove = new Button
            {
                Content = "Удалить все настройки", Foreground = Paint("Danger"), Style = (Style)FindResource("LinkButton"),
                HorizontalAlignment = HorizontalAlignment.Right, Padding = new(12,7,12,7),
                Margin = new(0,4,12,8), FontSize = 14, ToolTip = $"Удалить все найденные настройки {name}"
            };
            remove.Click += (_, _) => DeleteSettings(name, files);
            details.Children.Add(remove);
        }
        all.IsEnabled = boxes.Count > 0;
        all.Click += (_, _) =>
        {
            foreach (var box in boxes) box.IsChecked = all.IsChecked == true;
            UpdateSelection();
        };
        refreshGroups.Add(() =>
        {
            int n = boxes.Count(b => b.IsChecked == true);
            all.IsChecked = n == 0 ? false : n == boxes.Count ? true : null;
            card.BorderBrush = Paint(n > 0 ? "SelectedBorder" : "Hairline");
            count.Text = boxes.Count == 0 ? "Недоступно" : $"{n} из {files.Count}";
            count.Foreground = Paint(boxes.Count == 0 ? "Warning" : "Muted");
            count.ToolTip = files.Count > boxes.Count ? $"Недоступно файлов — {files.Count - boxes.Count}" : null;
        });
    }

    List<Config> Selected() => rows.Where(r => r.Box.IsChecked == true).Select(r => r.File).ToList();

    void ToggleAll(object sender, RoutedEventArgs e)
    {
        bool value = Selected().Count < rows.Count;
        foreach (var row in rows) row.Box.IsChecked = value;
        UpdateSelection();
    }

    void UpdateSelection()
    {
        foreach (var refresh in refreshGroups) refresh();
        var files = Selected();
        SelectAll.IsEnabled = rows.Count > 0;
        SelectAll.Content = files.Count == rows.Count && rows.Count > 0 ? "Снять выбор" : "Выбрать всё";
        ActionButton.IsEnabled = files.Count > 0;
        Summary.Text = $"Выбрано {files.Count} из {visibleFiles.Count}    ·    {Size(files.Sum(f => f.Size))}";
    }

    async void ActionClick(object sender, RoutedEventArgs e)
    {
        var files = Selected();
        if (files.Count == 0) return;
        if (source == null)
        {
            var save = new SaveFileDialog { Filter = ZipFilter, FileName = $"CfgBox-{DateTime.Now:yyyy-MM-dd-HHmmss}.zip" };
            if (save.ShowDialog(this) != true) return;
            await Run(async () =>
            {
                await Task.Run(() => Archive.Export(save.FileName, files));
                Prompt.Show(this, "Архив сохранён", $"Файлов в архиве — {files.Count}.", paths: [save.FileName]);
            });
            return;
        }
        int replaced = files.Count(f => File.Exists(f.Path));
        var running = catalog!.RunningWarning(files);
        if (!Prompt.Show(this, "Импортировать настройки?",
            $"Заменить файлов — {replaced}. Создать новых — {files.Count - replaced}.\nИмпортируйте только доверенные архивы.",
            "Импортировать", warning: running)) return;
        await Run(async () =>
        {
            var offset = Scroll.VerticalOffset;
            var backup = await Task.Run(() => Archive.Import(source, files, catalog!, BackupDir));
            imported.Record(files);
            ShowFiles(catalog!, visibleFiles, source);
            Scroll.ScrollToVerticalOffset(offset);
            Prompt.Show(this, "Импорт завершён", $"Импортировано файлов — {files.Count}." +
                (backup == null ? "" : "\nПредыдущие настройки доступны в разделе «Резервные копии»."),
                paths: backup == null ? null : [backup]);
        });
    }

    MenuItem DeleteCommand(string caption) => new()
    {
        Header = caption, Style = (Style)FindResource("FileCommand"), Foreground = Paint("Danger"),
        Icon = new System.Windows.Shapes.Path
        {
            Data = Geometry.Parse("M2,5 H18 M7,5 V2 H13 V5 M4,5 L5,18 H15 L16,5 M8,8 V15 M12,8 V15"),
            Stroke = Paint("Danger"), StrokeThickness = 1.5, StrokeLineJoin = PenLineJoin.Round,
            Width = 21, Height = 20
        }
    };

    async void HistoryClick(object sender, RoutedEventArgs e) => await Run(RefreshHistory);

    async Task RefreshHistory()
    {
        var backups = await Task.Run(() => BackupHistory.List(BackupDir, new Catalog()));
        await LoadIcons(backups.SelectMany(b => b.Files));
        ShowHistory(backups);
    }

    async void DeleteBackup(BackupInfo backup)
    {
        var apps = string.Join(", ", backup.Files.Select(f => f.App).Distinct());
        var message = $"{apps}\n{backup.ModifiedUtc.ToLocalTime():dd.MM.yyyy HH:mm:ss}   ·   {Size(backup.Size)}\n" +
            $"{Path.GetFileName(backup.Path)}\n\nТекущие настройки приложений останутся на месте.";
        if (!Prompt.Show(this, "Удалить резервную копию?", message, "Удалить копию",
            destructive: true, warning: "Восстановить удалённую копию будет невозможно.")) return;
        await Run(async () =>
        {
            var offset = Scroll.VerticalOffset;
            await Task.Run(() => BackupHistory.Delete(BackupDir, backup));
            await RefreshHistory();
            Scroll.ScrollToVerticalOffset(offset);
        });
    }

    void ShowHistory(List<BackupInfo> backups)
    {
        ResetView(HistoryTab, "Резервные копии", "Сохранённые версии");
        Hint.ToolTip = BackupDir;
        Count.Text = $"{backups.Count} {Plural(backups.Count, "копия", "копии", "копий")}   ·   {Size(backups.Sum(b => b.Size))}";
        if (backups.Count == 0) Empty("Здесь появятся исходные файлы после первой замены или удаления настроек.");
        expandedBackups.IntersectWith(backups.Select(b => b.Path));
        foreach (var backup in backups) Cards.Children.Add(BackupCard(backup));
    }

    Border BackupCard(BackupInfo backup)
    {
        var groups = backup.Files.GroupBy(f => f.App).ToList();
        var stamp = backup.ModifiedUtc.ToLocalTime().ToString("dd.MM.yyyy   HH:mm:ss");
        var names = string.Join(", ", groups.Select(group => group.Key));
        var heading = backup.Error == null ? names : "Не удалось прочитать состав копии";
        var panel = new StackPanel();
        var delete = DeleteCommand("Удалить резервную копию");
        delete.Click += (_, _) => DeleteBackup(backup);
        var card = new Border
        {
            Background = Paint("Panel"), BorderBrush = Paint("Hairline"), BorderThickness = new(1),
            CornerRadius = new(10), Margin = new(0,0,0,10), Child = panel,
            ContextMenu = new ContextMenu { Style = (Style)FindResource("FileMenu"), Items = { delete } }
        };

        var header = new DockPanel { Margin = new(6,5,10,5), MinHeight = 58 };
        panel.Children.Add(header);
        var arrow = new System.Windows.Shapes.Path
        {
            Data = Geometry.Parse("M1 1 L7 7 13 1"), Stroke = Paint("Muted"), StrokeThickness = 1.7,
            StrokeLineJoin = PenLineJoin.Round, RenderTransformOrigin = new Point(.5,.5)
        };
        var toggle = new Button
        {
            Style = (Style)FindResource("LinkButton"), Content = arrow, Width = 36, Height = 36,
            Padding = new(0), Margin = new(6,0,0,0), VerticalAlignment = VerticalAlignment.Center
        };
        Dock(header, toggle, System.Windows.Controls.Dock.Right);
        var restore = new Button
        {
            Style = (Style)FindResource("LinkButton"), Content = "Восстановить", VerticalAlignment = VerticalAlignment.Center,
            ToolTip = "Открыть архив и выбрать файлы для восстановления", IsEnabled = backup.Error == null
        };
        restore.Click += (_, _) => OpenArchive(backup.Path);
        Dock(header, restore, System.Windows.Controls.Dock.Right);

        var caption = new DockPanel();
        foreach (var group in groups.Take(3))
        {
            var icon = AppIcon(group.Key, groups.Count == 1 ? 32 : 24);
            icon.Margin = new(0,0,6,0);
            icon.ToolTip = group.Key;
            Dock(caption, icon, System.Windows.Controls.Dock.Left);
        }
        var summary = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new(5,0,0,0) };
        var app = Text(heading, backup.Error == null ? "Ink" : "Danger", 15);
        app.FontWeight = FontWeights.SemiBold;
        app.ToolTip = heading;
        summary.Children.Add(app);
        var amount = backup.Files.Count;
        var count = backup.Error == null ? $"{amount} {Plural(amount, "файл", "файла", "файлов")}   ·   " : "";
        var metadata = Text($"{stamp}   ·   {count}{Size(backup.Size)}", "Muted", 12);
        metadata.Margin = new(0,3,0,0);
        metadata.TextWrapping = TextWrapping.Wrap;
        metadata.ToolTip = backup.Path;
        summary.Children.Add(metadata);
        caption.Children.Add(summary);
        var summaryButton = new Button
        {
            Style = (Style)FindResource("LinkButton"), Content = caption,
            HorizontalContentAlignment = HorizontalAlignment.Stretch, Margin = new(0,0,8,0)
        };
        header.Children.Add(summaryButton);
        System.Windows.Automation.AutomationProperties.SetName(summaryButton, $"{heading}, {stamp}");

        var details = new StackPanel();
        panel.Children.Add(details);
        void SetExpanded(bool expanded)
        {
            if (expanded && details.Children.Count == 0)
            {
                if (backup.Error != null)
                {
                    var failure = Text(Path.GetFileName(backup.Path) + "\n" + backup.Error, "Muted", 13);
                    failure.TextWrapping = TextWrapping.Wrap;
                    failure.Margin = new(18,6,18,16);
                    details.Children.Add(failure);
                }
                foreach (var group in groups)
                {
                    var block = new StackPanel();
                    if (groups.Count > 1)
                    {
                        var name = Text(group.Key, "Ink", 14);
                        name.FontWeight = FontWeights.SemiBold;
                        name.Margin = new(0,0,0,5);
                        block.Children.Add(name);
                    }
                    foreach (var file in group)
                    {
                        var row = new DockPanel { Margin = new(0,4,0,4) };
                        var size = Text(Size(file.Size), "Muted", 12);
                        size.Margin = new(14,0,0,0);
                        Dock(row, size, System.Windows.Controls.Dock.Right);
                        var label = Text(file.Label, "Muted", 13);
                        label.TextWrapping = TextWrapping.Wrap;
                        label.ToolTip = file.Key;
                        row.Children.Add(label);
                        block.Children.Add(row);
                    }
                    details.Children.Add(new Border
                    {
                        BorderThickness = new(0,1,0,0), BorderBrush = Paint("Hairline"),
                        Padding = new(18,10,18,12), Child = block
                    });
                }
            }
            details.Visibility = expanded ? Visibility.Visible : Visibility.Collapsed;
            arrow.RenderTransform = new RotateTransform(expanded ? 180 : 0);
            card.BorderBrush = Paint(expanded ? "StrongRing" : "Hairline");
            toggle.ToolTip = expanded ? "Свернуть" : "Показать содержимое";
            System.Windows.Automation.AutomationProperties.SetName(toggle, $"{toggle.ToolTip} — {stamp}");
        }
        void Toggle(object sender, RoutedEventArgs e)
        {
            if (!expandedBackups.Add(backup.Path)) expandedBackups.Remove(backup.Path);
            SetExpanded(expandedBackups.Contains(backup.Path));
        }
        toggle.Click += Toggle;
        summaryButton.Click += Toggle;
        SetExpanded(expandedBackups.Contains(backup.Path));
        return card;
    }
}
