using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace CfgBox;

public partial class MainWindow
{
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
        foreach (var backup in backups)
        {
            var card = BackupCard(backup);
            Cards.Children.Add(card);
            cardApps.Add(card, backup.Files.Select(file => file.App).Distinct().ToArray());
        }
        FinishCards();
    }

    Border BackupCard(BackupInfo backup)
    {
        var groups = backup.Files.GroupBy(f => f.App).ToList();
        var stamp = backup.ModifiedUtc.ToLocalTime().ToString("dd.MM.yyyy   HH:mm:ss");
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
        Dock(header, RestoreButton(backup), System.Windows.Controls.Dock.Right);
        var summaryButton = BackupSummary(backup, groups, stamp);
        header.Children.Add(summaryButton);

        var details = new StackPanel();
        panel.Children.Add(details);
        void SetExpanded(bool expanded)
        {
            bool firstExpansion = expanded && details.Children.Count == 0;
            if (firstExpansion) PopulateBackupDetails(details, backup, groups);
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

    Button RestoreButton(BackupInfo backup)
    {
        var restore = new Button
        {
            Style = (Style)FindResource("LinkButton"), Content = "Восстановить", VerticalAlignment = VerticalAlignment.Center,
            ToolTip = "Открыть архив и выбрать файлы для восстановления", IsEnabled = backup.Error == null
        };
        restore.Click += (_, _) => OpenArchive(backup.Path);
        return restore;
    }

    Button BackupSummary(BackupInfo backup, List<IGrouping<string, Config>> groups, string stamp)
    {
        var names = string.Join(", ", groups.Select(group => group.Key));
        var heading = backup.Error == null ? names : "Не удалось прочитать состав копии";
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
        System.Windows.Automation.AutomationProperties.SetName(summaryButton, $"{heading}, {stamp}");
        return summaryButton;
    }

    void PopulateBackupDetails(StackPanel details, BackupInfo backup, List<IGrouping<string, Config>> groups)
    {
        if (backup.Error != null)
        {
            var failure = Text(Path.GetFileName(backup.Path) + "\n" + backup.Error, "Muted", 13);
            failure.TextWrapping = TextWrapping.Wrap;
            failure.Margin = new(18,6,18,16);
            details.Children.Add(failure);
        }
        foreach (var group in groups)
            details.Children.Add(BackupGroup(group, showName: groups.Count > 1));
    }

    Border BackupGroup(IGrouping<string, Config> group, bool showName)
    {
        var block = new StackPanel();
        if (showName)
        {
            var name = Text(group.Key, "Ink", 14);
            name.FontWeight = FontWeights.SemiBold;
            name.Margin = new(0,0,0,5);
            block.Children.Add(name);
        }
        foreach (var file in group) block.Children.Add(BackupFileRow(file));
        return new Border
        {
            BorderThickness = new(0,1,0,0), BorderBrush = Paint("Hairline"),
            Padding = new(18,10,18,12), Child = block
        };
    }

    DockPanel BackupFileRow(Config file)
    {
        var row = new DockPanel { Margin = new(0,4,0,4) };
        var size = Text(Size(file.Size), "Muted", 12);
        size.Margin = new(14,0,0,0);
        Dock(row, size, System.Windows.Controls.Dock.Right);
        var label = Text(file.Label, "Muted", 13);
        label.TextWrapping = TextWrapping.Wrap;
        label.ToolTip = file.Key;
        row.Children.Add(label);
        return row;
    }
}
