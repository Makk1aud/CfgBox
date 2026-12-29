using System.Windows;
using System.Windows.Controls;

namespace CfgBox;

public partial class MainWindow
{
    void OpenApplicationFolder(object sender, System.Windows.Input.MouseButtonEventArgs e)
    {
        if (e.OriginalSource is not DependencyObject source) return;
        var item = ItemsControl.ContainerFromElement(FileCards, source) as ListBoxItem;
        IEnumerable<Config>? files = item?.Content switch
        {
            ApplicationViewModel app => app.Rows.Select(row => row.File),
            DirectoryEntry entry when entry.Found => entry.Files,
            _ => null
        };
        if (files == null) return;
        e.Handled = true;
        model.RevealFolder.Execute(files);
    }

    ContextMenu FileMenu(FileRowViewModel row)
    {
        var file = row.File;
        var menu = new ContextMenu { Style = (Style)FindResource("FileMenu") };
        var show = new MenuItem
        {
            Header = row.Available && !row.Exists ? "Перейти к папке" : "Перейти к файлу",
            Icon = FolderIcon(), IsEnabled = row.Available, Style = (Style)FindResource("FileCommand"),
            Command = model.Reveal, CommandParameter = file
        };
        menu.Items.Add(show);
        if (row.Group.Incoming) return menu;
        if (file.IsCustom)
        {
            menu.Items.Add(RemoveItem("Убрать из списка", model.Forget, file));
            if (file.FolderKey != null)
                menu.Items.Add(RemoveItem("Убрать всю папку из списка", model.ForgetFolder, file));
            return menu;
        }
        var delete = DeleteCommand(DeletionPrompt.Label([file], true));
        delete.Command = model.Delete;
        delete.CommandParameter = file;
        delete.IsEnabled = row.Exists;
        menu.Items.Add(delete);
        return menu;
    }

    MenuItem RemoveItem(string title, ItemCommand<Config> command, Config file) => new()
    {
        Header = title, Style = (Style)FindResource("FileCommand"),
        ToolTip = "Файлы останутся на диске", Command = command, CommandParameter = file
    };
}
