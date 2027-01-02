using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace CfgBox.Windows.Views;

public partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();
        SourceInitialized += (_, _) => Prompt.DarkTitleBar(this);
        PresetPanel.Content = PreviewData.Library;
        ShowPage(ExportTab);
    }

    private void HandleClick(
        object sender,
        RoutedEventArgs e)
    {
        if (e.OriginalSource is not Button button)
            return;

        switch (button.Tag)
        {
            case "Navigation":
                ShowPage(button);
                break;
            case "Add":
                new AddFilesDialog { Owner = this }.ShowDialog();
                break;
            case "Editor":
                new ConfigEditorWindow { Owner = this }.ShowDialog();
                break;
        }
    }

    private void ShowPage(
        Button active)
    {
        foreach (var tab in new[] { ExportTab, ImportTab, ManagementTab, PresetsTab, HistoryTab })
        {
            tab.ClearValue(BackgroundProperty);
            tab.ClearValue(ForegroundProperty);
        }
        active.SetResourceReference(BackgroundProperty, "Selected");
        active.SetResourceReference(ForegroundProperty, "Primary");

        bool import = active == ImportTab;
        bool presets = active == PresetsTab;
        var listVisibility = presets ? Visibility.Collapsed : Visibility.Visible;
        PresetPanel.Visibility = presets ? Visibility.Visible : Visibility.Collapsed;
        SearchHost.Visibility = ListToolbar.Visibility = FileCards.Visibility = listVisibility;
        Footer.Visibility = SelectAll.Visibility = import || active == ExportTab ? Visibility.Visible : Visibility.Collapsed;
        AddFiles.Visibility = active == ExportTab ? Visibility.Visible : Visibility.Collapsed;
        SearchHost.Query = "";
        SecondaryIcon.Data = (Geometry)FindResource(import ? "Folder" : "Refresh");
        SecondaryLabel.Text = import ? "Другой архив" : "Обновить";
        ActionIcon.Data = (Geometry)FindResource(import ? "Download" : "Upload");
        ActionLabel.Text = import ? "Импортировать" : "Создать архив";
        Note.Text = import ? "Перед заменой сохраним копию текущих файлов." : "Архив ZIP без шифрования.";

        (Heading.Text, Hint.Text, Count.Text) = active.Name switch
        {
            nameof(ImportTab) => ("Импорт настроек", "Пример.zip", "3 приложения · 6 файлов"),
            nameof(ManagementTab) => ("Управление конфигами", "Выберите игру, чтобы изменить её настройки", "1 приложение"),
            nameof(PresetsTab) => ("Пользовательские конфиги", "Выберите приложение и набор настроек для просмотра", ""),
            nameof(HistoryTab) => ("Резервные копии", "Сохранённые версии", "1 копия · 12 КБ"),
            _ => ("Экспорт настроек", "Локальные настройки", "3 приложения · 6 файлов")
        };

        FileCards.ItemsSource = null;
        if (presets)
            return;

        var template = active.Name switch
        {
            nameof(ManagementTab) => "DirectoryEntry",
            nameof(HistoryTab) => "Backup",
            _ => "ApplicationCard"
        };
        FileCards.ItemTemplate = (DataTemplate)FindResource(template);
        FileCards.ItemsSource = active.Name switch
        {
            nameof(ManagementTab) => PreviewData.Games,
            nameof(HistoryTab) => PreviewData.Backups,
            _ => PreviewData.Applications(import)
        };
    }
}
