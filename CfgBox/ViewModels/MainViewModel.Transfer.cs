using System.IO;

namespace CfgBox;

public sealed partial class MainViewModel
{
    bool KeepExportSelection => IsExport || ((IsManagement || IsPresets) && Files.Groups.All(group => !group.Incoming));

    async Task ScanAsync()
    {
        var selection = KeepExportSelection ? Files.SelectionKeys() : [];
        var local = await Task.Run(createCatalog);
        var files = await Task.Run(local.Scan);
        await Present(local, files, null, selection, reset: true);
        if (local.ScanWarning is { Length: > 0 } warning)
            ui.Ask("Не удалось загрузить добавленные файлы", warning);
    }

    Task PickArchive() => ui.OpenZip() is { } path ? OpenArchive(path) : Task.CompletedTask;

    async Task OpenArchive(string path)
    {
        var local = await Task.Run(createCatalog);
        var files = await Task.Run(() => Archive.Read(path, local));
        await Present(local, files, path, [], reset: true);
    }

    async Task Present(Catalog local, List<Config> files, string? zip,
        HashSet<(string App, string Key)> selection, bool reset = false, string? expand = null)
    {
        var existing = await Task.Run(() => files.Select(f => f.Path).Where(File.Exists)
            .ToHashSet(StringComparer.OrdinalIgnoreCase));
        var apps = files.Select(file => file.App);
        if (zip == null) apps = apps.Concat(local.SupportedApps);
        await loadIcons(apps, reset && zip == null);
        var states = await Task.Run(() => files.Select(f => f.App).Distinct()
            .ToDictionary(app => app, local.ActivityLabel));
        if (reset && zip == null)
        {
            try { exportEditors = await Task.Run(() => ConfigEditorService.Default.SupportedApps); }
            catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException)
            {
                exportEditors = [];
                Error(ex);
            }
        }
        if (reset) imported.Clear();
        if (reset && zip != null) query = "";
        catalog = local;
        empty = files.Count == 0 ? EmptyMessage(local, zip) : "Приложения не найдены";
        Files.Load(new(files, zip != null, existing, imported, selection, local.SupportedApps), reset, expand);
        foreach (var group in Files.Groups) group.Activity = states[group.Name];
        Navigate(zip == null ? Page.Export : Page.Import, zip);
        if (Query.Trim() != Files.Query) Filter();
        if (reset || expand != null) ScrollRequested?.Invoke(expand);
    }

    static string EmptyMessage(Catalog local, string? zip) => zip != null ? "В архиве нет настроек." :
        $"Конфиги пока не найдены\n\nПоддерживаются {string.Join(", ", local.SupportedApps.Order())}. Запустите нужную программу, сохраните настройки и нажмите «Обновить».";

    Task TransferFiles() => IsImport ? ImportFiles() : ExportFiles();

    async Task ExportFiles()
    {
        if (ui.SaveZip() is not { } target) return;
        var selected = Files.Selected;
        await Task.Run(() => Archive.Export(target, selected));
        ui.Ask("Архив сохранён", $"Файлов в архиве — {selected.Count}.", paths: [target]);
    }

    List<Config> AllFiles() => Files.Groups.SelectMany(g => g.Rows).Select(r => r.File).ToList();

    async Task ImportFiles()
    {
        if (catalog is not { } local || archive is not { } zip) return;
        var service = new ImportService(local, BackupDir);
        var selected = Files.Selected;
        var plan = await Task.Run(() => service.CreatePlan(zip, selected));
        if (!Confirm(plan)) return;
        var backup = await Task.Run(() => service.Execute(plan, approveCustomFiles: true));
        var warning = await Task.Run(() => Remember(local, plan.CustomFiles));
        imported.Record(plan.Files);
        await Present(local, AllFiles(), zip, []);
        var message = $"Импортировано файлов — {plan.Files.Count}.";
        if (backup != null) message += "\nПредыдущие настройки доступны в разделе «Резервные копии».";
        ui.Ask("Импорт завершён", message + warning, paths: backup == null ? null : [backup]);
    }

    bool Confirm(ImportPlan plan)
    {
        int added = plan.Files.Count - plan.ReplacementCount;
        var message = $"Заменить файлов — {plan.ReplacementCount}. Создать новых — {added}.\nИмпортируйте только доверенные архивы.";
        if (plan.CustomFiles.Count > 0) message += "\nПроверьте пути назначения добавленных вручную файлов.";
        return ui.Ask("Импортировать настройки?", message, "Импортировать", warning: plan.RunningWarning,
            paths: plan.CustomFiles.Select(file => file.Path));
    }

    static string Remember(Catalog local, IReadOnlyList<Config> files)
    {
        if (files.Count == 0) return "";
        try { local.RememberImports(files); return ""; }
        catch (Exception ex) { return $"\nНе удалось запомнить пути — {ex.Message}"; }
    }

    async Task DeleteSettings(string name, List<Config> files, bool single)
    {
        if (!IsExport || catalog is not { } local) return;
        if (files.Count == 0 || files.Any(file => file.IsCustom)) return;
        var preview = await Task.Run(() => local.DeletionFiles(files));
        if (!DeletionPrompt.Confirm(ui, name, files, preview, single, local)) return;
        var selection = Files.SelectionKeys();
        var backup = await Task.Run(() => single
            ? Archive.DeleteConfig(files.Single(), local, BackupDir, preview)
            : Archive.DeleteSettings(name, files, local, BackupDir, preview));
        await Present(local, await Task.Run(local.Scan), null, selection);
        var result = preview.Count == 1 ? "Конфиг удалён." : $"Удалено файлов — {preview.Count}.";
        ui.Ask(result, "Копия доступна в разделе «Резервные копии».", paths: [backup]);
    }
}
