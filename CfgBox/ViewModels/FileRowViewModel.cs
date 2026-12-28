namespace CfgBox;

public sealed class FileRowViewModel : ObservableObject
{
    bool selected;
    public Config File { get; }
    public ApplicationViewModel Group { get; }
    public bool Exists { get; }
    public bool Imported { get; }
    public bool Available => File.Path.Length > 0;
    public bool ShowChooser => Group.Incoming && File.IsCustom;
    public bool Last { get; internal set; }
    public string Size => DisplayFormat.Size(File.Size);
    public string Label => File.Label;
    public string ChooseLabel => File.FolderKey == null ? "Выбрать папку" : "Корень для всей папки";
    public string Destination => Available
        ? (Group.Incoming ? "Назначение · " : "Источник · ") + File.Path
        : "Укажите папку для импорта";
    public string Hint => Available ? File.Path : File.IsCustom
        ? "Выберите папку для импорта" : "Проверьте установку приложения, версию и профиль пользователя";
    public string LocationHint => !Available ? "Путь недоступен" :
        Exists ? "Показать файл в Проводнике" : "Открыть ближайшую существующую папку";
    public string State => Imported ? "✓  Импортировано" :
        !Available ? "Недоступно" : Exists ? "Заменить" : "Новый файл";
    public RelayCommand Toggle { get; }

    public bool Selected
    {
        get => selected;
        set
        {
            if (Available && Set(ref selected, value)) Group.SelectionChanged();
        }
    }

    internal FileRowViewModel(ApplicationViewModel group, Config file, bool exists, bool imported, bool initial)
    {
        Group = group;
        File = file;
        Exists = exists;
        Imported = imported;
        selected = Available && initial;
        Toggle = new(() => Selected = !Selected);
    }
}
