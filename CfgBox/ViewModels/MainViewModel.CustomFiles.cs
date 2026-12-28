using System.IO;

namespace CfgBox;

public sealed partial class MainViewModel
{
    Task ChooseApplication()
    {
        if (catalog == null || !IsExport) return Task.CompletedTask;
        var request = ui.ChooseApplication(catalog.SupportedApps);
        return request == null ? Task.CompletedTask : Attach(request);
    }

    async Task Attach(AddRequest request)
    {
        if (!IsExport || catalog is not { } local) return;
        var match = await AddPaths(local, request);
        if (match == null) return;
        var files = await Task.Run(local.Scan);
        var selection = Files.SelectionKeys();
        var added = files.Where(f => f.App == request.App && match(f.Path)).ToList();
        foreach (var file in added) selection.Add((file.App, file.Key));
        if (added.Count > 0 && !Catalog.MatchesSearch(request.App, Query)) Query = "";
        await Present(local, files, null, selection, expand: request.App);
        if (added.Count == 0)
            ui.Ask("Файлы не добавлены", "Проверьте доступность файлов и не включены ли они в другое приложение.");
    }

    async Task<Func<string, bool>?> AddPaths(Catalog local, AddRequest request)
    {
        if (request.Folder)
        {
            var folder = ui.PickFolder($"Добавить папку с вложенными файлами — {request.App}");
            if (folder == null) return null;
            await Task.Run(() => local.AddCustomFolder(folder, request.App));
            var prefix = Path.TrimEndingDirectorySeparator(folder) + Path.DirectorySeparatorChar;
            return path => path.StartsWith(prefix, StringComparison.OrdinalIgnoreCase);
        }
        var paths = ui.PickFiles(request.App).ToHashSet(StringComparer.OrdinalIgnoreCase);
        if (paths.Count == 0) return null;
        await Task.Run(() => local.AddCustomFiles(paths, request.App));
        return paths.Contains;
    }

    async Task RemoveEntry(Config file, bool wholeFolder)
    {
        if (!IsExport || catalog is not { } local || !file.IsCustom) return;
        var selection = Files.SelectionKeys();
        if (wholeFolder && file.FolderKey is { } folder)
            await Task.Run(() => local.ForgetCustomFolder(folder));
        else await Task.Run(() => local.ForgetCustomFile(file.Key));
        await Present(local, await Task.Run(local.Scan), null, selection);
    }

    async Task ChangeDestination(Config file)
    {
        if (!IsImport || catalog is not { } local || !file.IsCustom) return;
        var title = file.FolderKey == null ? $"Выберите папку для файла «{file.Label}»"
            : "Выберите корневую папку для всей группы с сохранением вложенных папок";
        var folder = ui.PickFolder(title, file.FolderKey == null ? Path.GetDirectoryName(file.Path) : null);
        if (folder == null) return;
        var selection = Files.SelectionKeys();
        var original = AllFiles();
        var updated = await Task.Run(() => Relocate(local, original, file, folder));
        var unchanged = updated.Where((item, index) => imported.Contains(item) &&
            StringComparer.OrdinalIgnoreCase.Equals(item.Path, original[index].Path)).ToArray();
        imported.Clear();
        imported.Record(unchanged);
        if (file.Path.Length == 0) selection.Add((file.App, file.Key));
        await Present(local, updated, archive, selection);
    }

    static List<Config> Relocate(Catalog local, List<Config> files, Config file, string folder)
    {
        var target = local.ChooseFolder(file, folder);
        return files.Select(other =>
        {
            if (other == file) return target;
            if (file.FolderKey == null || other.FolderKey != file.FolderKey) return other;
            return local.RefreshDestination(other);
        }).ToList();
    }
}
