using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace CfgBox;

public partial class MainWindow
{
    void ShowFiles(Catalog local, List<Config> files, string? zip, string? expandedApp = null)
    {
        var sameView = catalog == local && source == zip && !history;
        if (!sameView) expandedGroups.Clear();
        if (expandedApp != null) expandedGroups.Add(expandedApp);
        if (zip != null && !sameView) appSearch.Clear();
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
        var groups = files.GroupBy(f => f.App)
            .OrderByDescending(g => g.Key == Catalog.CustomApp)
            .ThenBy(g => g.Key).ToList();
        Count.Text = $"{groups.Count} {Plural(groups.Count, "приложение", "приложения", "приложений")}   ·   {files.Count} {Plural(files.Count, "файл", "файла", "файлов")}";
        if (files.Count == 0) Empty(incoming ? "В архиве нет настроек." :
            $"Конфиги пока не найдены\n\nПоддерживаются {string.Join(", ", local.SupportedApps.Order())}. Запустите нужную программу, сохраните настройки и нажмите «Обновить».");
        bool openingArchive = incoming && !sameView && groups.Count > 0;
        if (openingArchive)
        {
            var first = groups.FirstOrDefault(g => g.Any(f => !string.IsNullOrEmpty(f.Path))) ?? groups[0];
            expandedGroups.Add(first.Key);
            foreach (var group in groups.Where(group => group.Any(file => file.IsCustom)))
                expandedGroups.Add(group.Key);
        }
        foreach (var group in groups) AddGroup(group.Key, group.ToList(), incoming, expandedGroups.Contains(group.Key));
        FinishCards();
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
        cardApps.Add(card, [name]);
        var header = new DockPanel { Margin = new(7,0,12,0), MinHeight = 62 };
        stack.Children.Add(header);
        var all = new CheckBox { VerticalAlignment = VerticalAlignment.Center, ToolTip = "Все файлы • " + name };
        Dock(header, all, System.Windows.Controls.Dock.Left);

        var details = new StackPanel { Visibility = expanded ? Visibility.Visible : Visibility.Collapsed };
        stack.Children.Add(details);
        System.Windows.Automation.AutomationProperties.SetName(all, $"Все файлы — {name}");
        var count = Text("", "Muted", 12);
        header.Children.Add(GroupToggle(name, files, incoming, details, count));

        var boxes = new List<CheckBox>();
        foreach (var file in files)
        {
            var box = AddFileRow(details, file, incoming);
            if (box != null) boxes.Add(box);
        }
        if (!incoming)
        {
            details.Children.Add(AddCommands(name));
            var detected = files.Where(file => !file.IsCustom).ToList();
            if (detected.Count > 0) AddDeleteAllButton(details, name, detected);
        }
        BindGroupSelection(card, all, boxes, count, files.Count);
    }

    Button GroupToggle(string name, List<Config> files, bool incoming, StackPanel details, TextBlock count)
    {
        bool expanded = details.Visibility == Visibility.Visible;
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
        count.Margin = new(4,0,16,0);
        Dock(title, count, System.Windows.Controls.Dock.Right);
        title.Children.Add(AppBadges(name, files, incoming));
        var expand = new Button { Style = (Style)FindResource("LinkButton"), Content = title, HorizontalContentAlignment = HorizontalAlignment.Stretch,
            Padding = new(0,10,4,10), ToolTip = "Показать или скрыть файлы" };
        System.Windows.Automation.AutomationProperties.SetName(expand, $"Список файлов — {name}");
        expand.Click += (_, _) =>
        {
            var show = details.Visibility != Visibility.Visible;
            if (show) expandedGroups.Add(name);
            else expandedGroups.Remove(name);
            details.Visibility = show ? Visibility.Visible : Visibility.Collapsed;
            arrow.RenderTransform = new RotateTransform(show ? 180 : 0);
        };
        return expand;
    }

    WrapPanel AppBadges(string name, List<Config> files, bool incoming)
    {
        var heading = Text(name, "Ink", 15);
        heading.FontWeight = FontWeights.SemiBold;
        var badges = new WrapPanel { VerticalAlignment = VerticalAlignment.Center };
        heading.Margin = new(0,0,12,0);
        badges.Children.Add(heading);
        if (name != Catalog.CustomApp)
        {
            var activity = Text("", "Primary", 12);
            activity.Margin = new(0,0,12,0);
            activityLabels.Add(name, activity);
            SetActivity(activity, catalog!.ActivityLabel(name));
            badges.Children.Add(activity);
        }
        if (incoming && imported.Label(files) is { Length: > 0 } result)
        {
            var done = Text("✓  " + result, "Primary", 12);
            done.Margin = new(0,0,8,0);
            badges.Children.Add(done);
        }
        return badges;
    }

    CheckBox? AddFileRow(StackPanel details, Config file, bool incoming)
    {
        bool available = !string.IsNullOrEmpty(file.Path);
        bool custom = file.IsCustom;
        string unavailable = custom ? "Выберите папку для импорта" : "Проверьте установку приложения, версию и профиль пользователя";
        var line = new DockPanel { Margin = new(35,0,7,0), ToolTip = available ? file.Path : unavailable };
        var box = new CheckBox { IsEnabled = available, VerticalAlignment = VerticalAlignment.Center, Margin = new(0,0,6,0) };
        System.Windows.Automation.AutomationProperties.SetName(box, file.Label);
        Dock(line, box, System.Windows.Controls.Dock.Left);
        bool exists = available && File.Exists(file.Path);
        var (location, menu) = FileCommands(file, incoming, available, exists);
        Dock(line, location, System.Windows.Controls.Dock.Right);
        Dock(line, Text(Size(file.Size), "Muted", 12), System.Windows.Controls.Dock.Right);
        if (incoming)
        {
            var state = ImportState(file, available, exists);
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
            BorderBrush = Paint("Divider"), BorderThickness = new(0,1,0,0),
            Child = custom ? CustomFileDetails(file, line, incoming) : line,
            Background = Brushes.Transparent,
            ContextMenu = menu
        });
        if (!available) return null;
        rows.Add((box,file));
        box.Click += (_, _) => UpdateSelection();
        return box;
    }

    TextBlock ImportState(Config file, bool available, bool exists)
    {
        if (imported.Contains(file)) return Text("✓  Импортировано", "Primary", 12);
        if (!available) return Text("Недоступно", "Warning", 12);
        return Text(exists ? "Заменить" : "Новый файл", "Muted", 12);
    }

    (Button Location, ContextMenu Menu) FileCommands(Config file, bool incoming, bool available, bool exists)
    {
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
        if (!incoming && file.IsCustom)
        {
            var forget = new MenuItem
            {
                Header = "Убрать из списка", Style = (Style)FindResource("FileCommand"),
                ToolTip = "Файл останется на диске"
            };
            forget.Click += (_, _) => ForgetCustomFile(file);
            menu.Items.Add(forget);
            if (file.FolderKey is { } folder)
            {
                var forgetFolder = new MenuItem
                {
                    Header = "Убрать всю папку из списка", Style = (Style)FindResource("FileCommand"),
                    ToolTip = $"Папка «{Path.GetFileName(folder)}» останется на диске"
                };
                forgetFolder.Click += (_, _) => ForgetCustomFile(file, wholeFolder: true);
                menu.Items.Add(forgetFolder);
            }
        }
        else if (!incoming && available)
        {
            var delete = DeleteCommand(DeletionLabel([file], single: true));
            delete.IsEnabled = exists;
            delete.Click += (_, _) => DeleteSettings(file.App, [file], single: true);
            menu.Items.Add(delete);
        }
        return (location, menu);
    }

    void AddDeleteAllButton(StackPanel details, string name, List<Config> files)
    {
        var remove = new Button
        {
            Content = DeletionLabel(files, single: false), Foreground = Paint("Danger"), Style = (Style)FindResource("LinkButton"),
            HorizontalAlignment = HorizontalAlignment.Right, Padding = new(12,7,12,7),
            Margin = new(0,4,12,8), FontSize = 14, ToolTip = $"Удалить все найденные настройки {name}"
        };
        remove.Click += (_, _) => DeleteSettings(name, files);
        details.Children.Add(remove);
    }

    void BindGroupSelection(Border card, CheckBox all, List<CheckBox> boxes, TextBlock count, int total)
    {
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
            count.Text = boxes.Count == 0 ? "Недоступно" : $"{n} из {total}";
            count.Foreground = Paint(boxes.Count == 0 ? "Warning" : "Muted");
            count.ToolTip = total > boxes.Count ? $"Недоступно файлов — {total - boxes.Count}" : null;
        });
    }

    List<Config> Selected() => rows.Where(r => r.Box.IsChecked == true).Select(r => r.File).ToList();

    void ToggleAll(object sender, RoutedEventArgs e)
    {
        var matches = MatchingBoxes();
        bool value = matches.Any(box => box.IsChecked != true);
        foreach (var box in matches) box.IsChecked = value;
        UpdateSelection();
    }

    void UpdateSelection()
    {
        foreach (var refresh in refreshGroups) refresh();
        var files = Selected();
        var matches = MatchingBoxes();
        SelectAll.IsEnabled = matches.Count > 0;
        bool allSelected = matches.Count > 0 && matches.All(box => box.IsChecked == true);
        SelectAll.Content = allSelected ? "Снять выбор" : query.Length > 0 ? "Выбрать найденное" : "Выбрать всё";
        SelectAll.ToolTip = query.Length == 0 ? null : "Только файлы найденных приложений";
        ActionButton.IsEnabled = files.Count > 0;
        Summary.Text = $"Выбрано {files.Count} из {visibleFiles.Count}    ·    {Size(files.Sum(f => f.Size))}";
        int hidden = files.Count(file => !MatchesApp(file.App, query));
        if (hidden > 0) Summary.Text += $"    ·    Скрыто {hidden}";
    }
}
