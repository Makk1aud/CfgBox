using Microsoft.Win32;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace CfgBox;

public partial class MainWindow : Window
{
    static readonly string BackupDir = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "CfgBox", "Backups");
    const string ZipFilter = "Архив CfgBox (*.zip)|*.zip";
    readonly List<(CheckBox Box, Config File)> rows = [];
    readonly List<Action> refreshGroups = [];
    readonly ImportStatus imported = new();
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
        label.Foreground = Paint(status == "Запущено" ? "Primary" : "Ink");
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
        catch (Exception ex) { MessageBox.Show(this, ex.Message, "CfgBox", MessageBoxButton.OK, MessageBoxImage.Warning); }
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
            tab.BorderBrush = Paint("Sky");
            tab.BorderThickness = new Thickness(0,0,0,tab == active ? 2 : 0);
            tab.Foreground = Paint(tab == active ? "OnDark" : "BodyMuted");
            tab.FontWeight = tab == active ? FontWeights.SemiBold : FontWeights.Normal;
        }
        history = active == HistoryTab;
        Heading.Text = title;
        Hint.Text = hint;
        Secondary.Content = active == ImportTab ? "Другой архив" : "Обновить";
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
        catalog = local;
        source = zip;
        bool incoming = zip != null;
        ResetView(incoming ? ImportTab : ExportTab, incoming ? "Импорт настроек" : "Экспорт настроек",
            incoming ? "Выберите файлы из архива " + Path.GetFileName(zip)
                     : "Выберите приложения или раскройте список, чтобы отметить отдельные файлы.");
        visibleFiles = files;
        Hint.ToolTip = zip;
        ActionButton.Content = incoming ? "Импортировать" : "Создать архив";
        Note.Text = incoming ? "Перед заменой сохраним копию текущих файлов." : "ZIP без шифрования. Храните архив в надёжном месте.";
        var groups = files.GroupBy(f => f.App).OrderBy(g => g.Key).ToList();
        Count.Text = $"Приложений   {groups.Count}     ·     Файлов   {files.Count}";
        if (files.Count == 0) Empty(incoming ? "В архиве нет настроек." :
            "Конфиги пока не найдены\n\nПоддерживаются Counter-Strike 2, OBS Studio, Visual Studio Code и Minecraft Java. Запустите нужную программу, сохраните настройки и нажмите «Обновить».");
        foreach (var group in groups) AddGroup(group.Key, group.ToList(), incoming, incoming || group.Key == expandedApp);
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
            MessageBox.Show(this, "Не удалось открыть Проводник.\n" + ex.Message,
                "CfgBox", MessageBoxButton.OK, MessageBoxImage.Warning);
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
            MessageBox.Show(this, ex.Message, "Удаление настроек", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }
        var dialog = new Window
        {
            Owner = this, Title = "Удаление настроек", Width = 600, SizeToContent = SizeToContent.Height,
            ResizeMode = ResizeMode.NoResize, WindowStartupLocation = WindowStartupLocation.CenterOwner,
            Background = Paint("Canvas"), Foreground = Paint("Ink"), FontFamily = FontFamily, FontSize = 14, ShowInTaskbar = false
        };
        var panel = new StackPanel { Margin = new(24) };
        dialog.Content = panel;
        var title = Text(single ? $"Удалить конфиг {name}?" : $"Удалить все настройки {name}?", "Ink", 21);
        title.FontWeight = FontWeights.SemiBold;
        panel.Children.Add(title);
        var running = catalog.RunningWarning(files);
        if (running.Length > 0)
        {
            var notice = Text(running, "Ink", 14);
            notice.TextWrapping = TextWrapping.Wrap;
            notice.Margin = new(0,12,0,0);
            panel.Children.Add(notice);
        }
        var warning = Text(preview.Count > files.Count
            ? $"CfgBox сохранит в ZIP и удалит перечисленные файлы ({preview.Count}), включая копии .bak, из которых OBS может вернуть прежние настройки."
            : single
            ? "CfgBox сохранит копию в разделе «Резервные копии» и удалит только указанный файл."
            : $"Будут удалены все перечисленные файлы ({files.Count}), даже если они не отмечены. Перед удалением CfgBox сохранит их в разделе «Резервные копии».", "Ink", 14);
        warning.TextWrapping = TextWrapping.Wrap;
        warning.Margin = new(0,12,0,16);
        panel.Children.Add(warning);
        var list = new StackPanel();
        foreach (var file in preview)
        {
            var path = Text(file.Path, "Ink");
            path.TextWrapping = TextWrapping.Wrap;
            path.Margin = new(12,7,12,7);
            list.Children.Add(path);
        }
        panel.Children.Add(new ScrollViewer { Content = list, MaxHeight = 230, Background = Paint("Parchment"),
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto });
        var actions = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new(0,20,0,0) };
        var style = (Style)FindResource(typeof(Button));
        var cancel = new Button { Style = (Style)FindResource("OutlineButton"), Content = "Отмена", IsCancel = true, IsDefault = true };
        cancel.Click += (_, _) => dialog.DialogResult = false;
        var confirm = new Button { Style = style, Content = single ? "Удалить конфиг" : "Удалить все настройки", Margin = new(12,0,0,0) };
        confirm.Click += (_, _) => dialog.DialogResult = true;
        actions.Children.Add(cancel);
        actions.Children.Add(confirm);
        panel.Children.Add(actions);
        if (dialog.ShowDialog() != true) return;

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
            MessageBox.Show(this, $"{result} Копия доступна в разделе «Резервные копии».\n\n{backup}", "CfgBox");
        });
    }

    Border AppIcon(string name)
    {
        // Simple line symbols keep the category readable without external logos.
        var shape = name switch
        {
            "Counter-Strike 2" => "M12 3 A9 9 0 1 1 11.99 3 M12 0 V7 M12 17 V24 M0 12 H7 M17 12 H24 M11 12 H13",
            "Visual Studio Code" => "M7 6 L1 12 7 18 M17 6 L23 12 17 18 M14 3 L10 21",
            "OBS Studio" => "M4 5 H14 Q16 5 16 7 V17 Q16 19 14 19 H4 Q2 19 2 17 V7 Q2 5 4 5 Z M16 10 L22 6 V18 L16 14 M6 9 H8",
            "Minecraft" => "M12 1 L22 6.5 22 17.5 12 23 2 17.5 2 6.5 Z M2 6.5 L12 12 22 6.5 M12 12 V23 M7 4 L17 9.25 M17 4 L7 9.25",
            _ => "M2 3 H22 V21 H2 Z M6 9 H18 M6 15 H12"
        };
        return new Border
        {
            Width = 44, Height = 44, CornerRadius = new(8), Background = Paint("Parchment"),
            Margin = new(8,0,16,0),
            Child = new System.Windows.Shapes.Path
            {
                Data = Geometry.Parse(shape), Width = 24, Height = 24,
                Stroke = Paint("Ink"), StrokeThickness = 1.7, Stretch = Stretch.Uniform,
                StrokeLineJoin = PenLineJoin.Round, StrokeStartLineCap = PenLineCap.Round,
                StrokeEndLineCap = PenLineCap.Round, VerticalAlignment = VerticalAlignment.Center,
                HorizontalAlignment = HorizontalAlignment.Center
            }
        };
    }

    void AddGroup(string name, List<Config> files, bool incoming, bool expanded)
    {
        var stack = new StackPanel();
        Cards.Children.Add(new Border
        {
            Background = Paint("Canvas"), CornerRadius = new(18), Margin = new(0,0,0,12),
            BorderBrush = Paint("Hairline"), BorderThickness = new(1), Child = stack
        });
        var header = new DockPanel { Margin = new(12,12,16,12) };
        stack.Children.Add(header);
        var all = new CheckBox { VerticalAlignment = VerticalAlignment.Center, ToolTip = "Все файлы • " + name };
        Dock(header, all, System.Windows.Controls.Dock.Left);
        Dock(header, AppIcon(name), System.Windows.Controls.Dock.Left);
        var details = new StackPanel { Visibility = expanded ? Visibility.Visible : Visibility.Collapsed };
        stack.Children.Add(details);
        var title = new DockPanel();
        var arrow = new System.Windows.Shapes.Path
        {
            Data = Geometry.Parse("M1 1 L7 7 13 1"), Stroke = Paint("Primary"), StrokeThickness = 1.7,
            StrokeLineJoin = PenLineJoin.Round, VerticalAlignment = VerticalAlignment.Center,
            RenderTransformOrigin = new Point(.5,.5), RenderTransform = new RotateTransform(expanded ? 180 : 0)
        };
        arrow.Margin = new(18,0,0,0);
        Dock(title, arrow, System.Windows.Controls.Dock.Right);
        Dock(title, Text(Size(files.Sum(f => f.Size))), System.Windows.Controls.Dock.Right);
        var caption = new StackPanel();
        var heading = Text(name, "Ink", 17);
        heading.FontWeight = FontWeights.SemiBold;
        var badges = new WrapPanel();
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
        caption.Children.Add(badges);
        var count = Text("");
        caption.Children.Add(count);
        title.Children.Add(caption);
        var expand = new Button { Style = (Style)FindResource("LinkButton"), Content = title, HorizontalContentAlignment = HorizontalAlignment.Stretch,
            Background = Brushes.Transparent, Padding = new(0,4,8,4), ToolTip = "Показать или скрыть файлы" };
        expand.Click += (_, _) =>
        {
            var show = details.Visibility != Visibility.Visible;
            details.Visibility = show ? Visibility.Visible : Visibility.Collapsed;
            arrow.RenderTransform = new RotateTransform(show ? 180 : 0);
        };
        header.Children.Add(expand);

        var boxes = new List<CheckBox>();
        foreach (var file in files)
        {
            bool available = !string.IsNullOrEmpty(file.Path);
            var line = new DockPanel { Margin = new(12,0,12,0), ToolTip = available ? file.Path : "Проверьте установку игры и аккаунт Steam" };
            var box = new CheckBox { IsEnabled = available, VerticalAlignment = VerticalAlignment.Center, Margin = new(0,0,16,0) };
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
            Dock(line, Text(Size(file.Size)), System.Windows.Controls.Dock.Right);
            if (incoming)
            {
                var state = imported.Contains(file) ? Text("✓  Импортировано", "Primary") :
                    Text(!available ? "Недоступно" : exists ? "Заменить" : "Новый файл", exists ? "Ink" : available ? "Primary" : "Muted");
                state.Margin = new(10,0,20,0);
                Dock(line, state, System.Windows.Controls.Dock.Right);
            }
            var label = Text(file.Label, "Ink");
            label.ToolTip = file.Label + "\n" + file.Path;
            var toggle = new Button { Style = (Style)FindResource("LinkButton"), Content = label, HorizontalContentAlignment = HorizontalAlignment.Stretch,
                Padding = new(0,11,0,11), Background = Brushes.Transparent, IsEnabled = available };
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
                Content = "Удалить все настройки", Style = (Style)FindResource("LinkButton"),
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
            count.Text = $"Выбрано {n} из {files.Count}" +
                (files.Count > boxes.Count ? $"   ·   Недоступно {files.Count - boxes.Count}" : "");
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
        Summary.Text = $"Выбрано файлов   {files.Count}     ·     {Size(files.Sum(f => f.Size))}";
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
                MessageBox.Show(this, "Архив сохранён\n" + save.FileName, "CfgBox");
            });
            return;
        }
        int replaced = files.Count(f => File.Exists(f.Path));
        var running = catalog!.RunningWarning(files);
        if (running.Length > 0) running += "\n\n";
        if (MessageBox.Show(this, running + $"Заменить файлов — {replaced}\nСоздать новых — {files.Count - replaced}\n\n" +
            "Импортируйте только доверенные архивы.\n\nПродолжить?",
            "Импорт настроек", MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No) != MessageBoxResult.Yes) return;
        await Run(async () =>
        {
            var offset = Scroll.VerticalOffset;
            var backup = await Task.Run(() => Archive.Import(source, files, catalog!, BackupDir));
            imported.Record(files);
            ShowFiles(catalog!, visibleFiles, source);
            Scroll.ScrollToVerticalOffset(offset);
            MessageBox.Show(this, $"Импортировано файлов — {files.Count}." +
                (backup == null ? "" : "\n\nПредыдущие настройки доступны в разделе «Резервные копии».\n" + backup), "CfgBox");
        });
    }

    MenuItem DeleteCommand(string caption) => new()
    {
        Header = caption, Style = (Style)FindResource("FileCommand"), Foreground = Paint("Primary"),
        Icon = new System.Windows.Shapes.Path
        {
            Data = Geometry.Parse("M2,5 H18 M7,5 V2 H13 V5 M4,5 L5,18 H15 L16,5 M8,8 V15 M12,8 V15"),
            Stroke = Paint("Primary"), StrokeThickness = 1.5, StrokeLineJoin = PenLineJoin.Round,
            Width = 21, Height = 20
        }
    };

    async void HistoryClick(object sender, RoutedEventArgs e) => await Run(RefreshHistory);

    async Task RefreshHistory()
    {
        var backups = await Task.Run(() => BackupHistory.List(BackupDir, new Catalog()));
        ShowHistory(backups);
    }

    async void DeleteBackup(BackupInfo backup)
    {
        var apps = string.Join(", ", backup.Files.Select(f => f.App).Distinct());
        var message = $"Удалить резервную копию без возможности восстановления?\n\n" +
            $"{apps}\n{backup.ModifiedUtc.ToLocalTime():dd.MM.yyyy HH:mm:ss}   ·   {Size(backup.Size)}\n" +
            $"{Path.GetFileName(backup.Path)}\n\nТекущие настройки приложений останутся на месте.";
        if (MessageBox.Show(this, message, "Удаление резервной копии", MessageBoxButton.YesNo,
            MessageBoxImage.Warning, MessageBoxResult.No) != MessageBoxResult.Yes) return;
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
        ResetView(HistoryTab, "Резервные копии", "Выберите копию для восстановления. Чтобы удалить её, нажмите правой кнопкой мыши.");
        Hint.ToolTip = BackupDir;
        Count.Text = $"Сохранено копий   {backups.Count}     ·     {Size(backups.Sum(b => b.Size))}";
        if (backups.Count == 0) Empty("Здесь появятся исходные файлы после первой замены или удаления настроек.");
        foreach (var backup in backups)
        {
            var panel = new StackPanel();
            var header = new DockPanel();
            var stamp = Text($"{backup.ModifiedUtc.ToLocalTime():dd.MM.yyyy   HH:mm:ss}", "Muted", 14);
            var info = backup.Error == null ? $"Файлов   {backup.Files.Count}     ·     " : "";
            Dock(header, Text(info + Size(backup.Size)), System.Windows.Controls.Dock.Right);
            header.Children.Add(stamp);
            panel.Children.Add(header);
            foreach (var group in backup.Files.GroupBy(f => f.App))
            {
                var app = Text(group.Key, "Ink", 17);
                app.FontWeight = FontWeights.SemiBold;
                app.Margin = new(0,10,0,2);
                panel.Children.Add(app);
                var items = Text(string.Join("\n", group.Select(f => f.Label)), "Ink", 14);
                items.TextWrapping = TextWrapping.Wrap;
                items.LineHeight = 21;
                panel.Children.Add(items);
            }
            if (backup.Error != null)
            {
                var error = Text("Не удалось прочитать состав копии", "Primary", 15);
                error.Margin = new(0,10,0,2);
                panel.Children.Add(error);
                var filename = Text(Path.GetFileName(backup.Path));
                filename.ToolTip = backup.Error;
                panel.Children.Add(filename);
            }
            var delete = DeleteCommand("Удалить резервную копию");
            delete.Click += (_, _) => DeleteBackup(backup);
            var item = new Button
            {
                Content = panel, HorizontalContentAlignment = HorizontalAlignment.Stretch,
                Style = (Style)FindResource("CardButton"), FontWeight = FontWeights.Normal,
                Margin = new(0,0,0,16), Padding = new(24), ToolTip = backup.Path,
                ContextMenu = new ContextMenu { Style = (Style)FindResource("FileMenu"), Items = { delete } }
            };
            item.Click += (_, _) => OpenArchive(backup.Path);
            Cards.Children.Add(item);
        }
    }
}
