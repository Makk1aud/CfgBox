using Microsoft.Win32;
using System.IO;

namespace CfgBox;

public partial class MainWindow
{
    AddRequest? IUserInteraction.ChooseApplication(IEnumerable<string> names)
    {
        var dialog = new AddFilesDialog(this, names, AppIcon);
        return dialog.ShowDialog() == true ? new(dialog.SelectedApp, dialog.AddFolder) : null;
    }

    string[] IUserInteraction.PickFiles(string app)
    {
        var picker = new OpenFileDialog
        {
            Title = $"Добавить файлы — {app}", Multiselect = true,
            Filter = "Все файлы (*.*)|*.*"
        };
        return picker.ShowDialog(this) == true ? picker.FileNames : [];
    }

    string? IUserInteraction.PickFolder(string title, string? initial)
    {
        var picker = new OpenFolderDialog { Title = title };
        if (Directory.Exists(initial)) picker.InitialDirectory = initial;
        return picker.ShowDialog(this) == true ? picker.FolderName : null;
    }
}
