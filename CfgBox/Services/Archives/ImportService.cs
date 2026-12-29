using System.IO;
using static CfgBox.ArchiveFormat;
using static CfgBox.FileTransaction;

namespace CfgBox;

public sealed class ImportService(Catalog catalog, string backupDir)
{
    public ImportPlan CreatePlan(string zip, IEnumerable<Config> selected) =>
        CreatePlan(zip, selected, new ImportPreview(catalog));

    internal static ImportPlan CreatePlan(string zip, IEnumerable<Config> selected, IImportPreview preview)
    {
        var files = selected.ToArray();
        if (files.Length is 0 or > CountLimit)
            throw new InvalidDataException($"Выберите от 1 до {CountLimit} файлов для импорта.");

        var source = Path.GetFullPath(zip);
        var index = preview.ReadEntries(source).ToDictionary(item => (item.App, item.Key));
        var paths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var file in files)
        {
            if (!index.Remove((file.App, file.Key), out var item))
                throw new InvalidDataException($"Файл отсутствует в архиве или выбран дважды: {file.Key}");
            CheckEntry(file, item);
            var resolved = preview.Resolve(file.App, file.Key);
            CheckPath(file, resolved);
            if (Same(file.Path, source) || !paths.Add(file.Path))
                throw new InvalidDataException($"Совпадение путей: {file.Path}");
        }

        return new ImportPlan(source, files, preview.RunningWarning(files), preview);
    }

    public string? Execute(ImportPlan plan, bool approveCustomFiles = false)
    {
        if (plan.CustomFiles.Count > 0 && !approveCustomFiles)
            throw new InvalidDataException("Подтвердите пути добавленных вручную файлов.");

        plan.Begin();
        var approval = catalog.ConfirmImport(plan.Files);
        return ApplyPlan(plan, approval.Resolve);
    }

    // Compatibility for callers that still confirm through Catalog.ApproveCustomFiles.
    internal string? ImportPreviouslyApproved(string zip, IReadOnlyList<Config> files)
    {
        // Even a failed preview must consume the previous one-time approval.
        var confirmation = catalog.TakeApproval();
        var plan = CreatePlan(zip, files);
        if (plan.CustomFiles.Count == 0) return Execute(plan);

        if (confirmation == null || plan.CustomFiles.Any(file => confirmation.Resolve(file) == null))
            throw new InvalidDataException("Подтвердите пути добавленных вручную файлов.");
        return Execute(plan, approveCustomFiles: true);
    }

    static void CheckEntry(Config file, Item item)
    {
        if (file.ArchiveHash is null || !Same(file.ArchiveHash, item.Sha256) || file.Size != item.Size)
            throw new InvalidDataException("Содержимое архива изменилось. Откройте его снова.");
    }

    static void CheckPath(Config file, Config? resolved)
    {
        if (resolved is null || !Path.IsPathFullyQualified(resolved.Path) || !Same(resolved.Path, file.Path))
            throw new InvalidDataException($"Нет однозначного пути для {file.Key}.");
    }

    string? ApplyPlan(ImportPlan plan, Func<Config, Config?> resolve)
    {
        var changes = new List<Change>(plan.Files.Count);
        try
        {
            StageImport(plan, resolve, changes);
            plan.CheckDestinations();
            return ApplyWithBackup(changes, backupDir);
        }
        finally
        {
            foreach (var change in changes)
                if (change.Staged != null) DeleteTemporary(change.Staged);
        }
    }

    void StageImport(ImportPlan plan, Func<Config, Config?> resolve, List<Change> changes)
    {
        var wanted = plan.Files.ToDictionary(f => (f.App, f.Key));
        Visit(plan.Zip, stage: item =>
        {
            if (!wanted.Remove((item.App, item.Key), out var choice)) return null;
            CheckEntry(choice, item);
            var file = resolve(choice);
            CheckPath(choice, file);
            return StageFile(catalog.ForBackup(file!), item.Sha256, changes);
        });
        if (wanted.Count != 0) throw new InvalidDataException("Состав архива изменился.");
    }
}
