using System.Windows;
using System.Windows.Controls;

namespace CfgBox;

public partial class MainWindow
{
    ContextMenu ApplicationMenu(IEnumerable<Config> files, MenuItem action)
    {
        var menu = new ContextMenu { Style = (Style)FindResource("FileMenu") };
        var folder = ConfigFolders.Primary(files);
        menu.Items.Add(new MenuItem
        {
            Header = "Перейти к папке конфигов", Icon = FolderIcon(),
            Style = (Style)FindResource("FileCommand"), IsEnabled = folder != null,
            ToolTip = folder, Command = model.RevealFolder, CommandParameter = files
        });
        action.Style = (Style)FindResource("FileCommand");
        menu.Items.Add(action);
        return menu;
    }

    MenuItem EditorAction(string name) => new()
    {
        Header = "Управление конфигами",
        Style = (Style)FindResource("FileCommand"),
        Command = model.EditFromExport,
        CommandParameter = name
    };

    ContextMenu MissingAppMenu(string name)
    {
        var menu = new ContextMenu { Style = (Style)FindResource("FileMenu") };
        menu.Items.Add(EditorAction(name));
        return menu;
    }

    ContextMenu GroupMenu(ApplicationViewModel app)
    {
        var toggle = new MenuItem { Command = app.Expand };
        var menu = ApplicationMenu(app.Rows.Select(row => row.File), toggle);
        if (!app.Incoming && model.HasEditor(app.Name)) menu.Items.Add(EditorAction(app.Name));
        menu.Opened += (_, _) => toggle.Header = app.Expanded ? "Свернуть список файлов" : "Показать файлы";
        return menu;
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
