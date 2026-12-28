namespace CfgBox.Tests.Unit.ViewModels;

[Trait("Category", "Unit")]
public sealed class FileRowTests
{
    static FileRowViewModel Row(Config file, bool incoming = true, bool exists = false, bool imported = false)
    {
        var status = new ImportStatus();
        if (imported) status.Record([file]);
        var snapshot = new FileListSnapshot([file], incoming, [], status, []);
        if (exists) snapshot.Existing.Add(file.Path);
        var list = new FileListViewModel();
        list.Load(snapshot, reset: true);
        return Assert.Single(Assert.Single(list.Groups).Rows);
    }

    [Theory]
    [InlineData("prefs.ini", false, "Проверьте установку", "Выбрать папку")]
    [InlineData("@file/Editor/Documents/prefs.ini", true, "Выберите папку", "Выбрать папку")]
    [InlineData("@folder/Editor/2/Documents/Settings/prefs.ini", true, "Выберите папку", "Корень для всей папки")]
    public void UnresolvedFileOffersFolderPickerOnlyForCustomEntries(
        string key, bool custom, string hint, string chooser)
    {
        var row = Row(new("Editor", key, "Preferences", "", 1024));
        row.Selected = true;
        Assert.False(row.Selected);
        Assert.Equal("Недоступно", row.State);
        Assert.Equal("Путь недоступен", row.LocationHint);
        Assert.Equal("Укажите папку для импорта", row.Destination);
        Assert.Equal(custom, row.ShowChooser);
        Assert.StartsWith(hint, row.Hint);
        Assert.Equal(chooser, row.ChooseLabel);
        Assert.Equal("Недоступно", row.Group.CountText);
        Assert.Equal("Недоступно файлов — 1", row.Group.Hint);
    }

    [Theory]
    [InlineData(true, false, "Заменить", "Показать файл")]
    [InlineData(false, false, "Новый файл", "Открыть ближайшую")]
    [InlineData(true, true, "✓  Импортировано", "Показать файл")]
    public void DestinationShowsReplacementOrCompletedImport(
        bool exists, bool imported, string state, string location)
    {
        var row = Row(new("Editor", "prefs.ini", "Preferences", "prefs.ini", 1024),
            exists: exists, imported: imported);
        Assert.Equal(state, row.State);
        Assert.Equal("Назначение · prefs.ini", row.Destination);
        Assert.Equal("prefs.ini", row.Hint);
        Assert.StartsWith(location, row.LocationHint);
        Assert.Equal("Preferences", row.Label);
        Assert.Equal("1 КБ", row.Size);
        Assert.Equal(imported ? "✓  Импортировано" : "", row.Group.Result);
    }

    [Fact]
    public void ExportedCustomFileHasNoDestinationPickerOrDetectedConfig()
    {
        var row = Row(new("Editor", "@file/Editor/Documents/a.ini", "A", "a.ini", 1), incoming: false);
        Assert.False(row.ShowChooser);
        Assert.False(row.Group.HasDetected);
        Assert.Equal("Источник · a.ini", row.Destination);
    }

    [Fact]
    public void ImportStatusSurvivesRelocationAndCountsRepeatedKeysOncePerApplication()
    {
        var status = new ImportStatus();
        var file = new Config("Editor", "prefs.ini", "Preferences", "old", 8);
        var other = file with { App = "Game" };
        var moved = file with { Path = "new" };
        status.Record([file, file]);
        Assert.True(status.Contains(moved));
        Assert.False(status.Contains(other));
        Assert.Equal("Импортировано 1 из 2", status.Label([moved, other]));
        status.Record([other]);
        Assert.Equal("Импортировано", status.Label([moved, other]));
        status.Clear();
        Assert.Empty(status.Label([file, other]));
    }
}
