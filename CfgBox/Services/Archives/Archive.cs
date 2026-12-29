using System.IO;
using System.IO.Compression;
using static CfgBox.ArchiveFormat;
using static CfgBox.ArchiveWriter;
using static CfgBox.FileTransaction;

namespace CfgBox;

public static class Archive
{
    internal static bool IsMod(string app, string key) => ArchiveFormat.IsMod(app, key);

    static Config DescribeItem(Item item, Catalog catalog)
    {
        var local = catalog.Resolve(item.App, item.Key);
        return new Config(item.App, item.Key, local?.Label ?? item.Key, local?.Path ?? "", item.Size)
            { ConfigRoot = local?.ConfigRoot };
    }

    // Only fully verified previews carry the hash required for import.
    internal static List<Config> Describe(string zip, Catalog catalog)
    {
        using var archive = ZipFile.OpenRead(zip);
        return ReadIndex(archive).Select(item => DescribeItem(item, catalog)).ToList();
    }

    public static List<Config> Read(string zip, Catalog catalog)
    {
        var result = new List<Config>();
        Visit(zip, verified: item => result.Add(DescribeItem(item, catalog) with { ArchiveHash = item.Sha256 }));
        return result;
    }

    public static void Export(string zip, IReadOnlyList<Config> files) => Save(zip, files, true);

    public static string? Import(string zip, IReadOnlyList<Config> selected, Catalog catalog, string backupDir) =>
        new ImportService(catalog, backupDir).ImportPreviouslyApproved(zip, selected);

    public static string DeleteSettings(string app, IReadOnlyList<Config> confirmed, Catalog catalog, string backupDir,
        IReadOnlyList<Config>? preview = null)
    {
        var files = catalog.Scan().Where(f => f.App == app && !f.IsCustom).ToList();
        if (files.Count == 0 || !files.SequenceEqual(confirmed))
            throw new InvalidDataException("Список настроек изменился. Обновите список и проверьте файлы ещё раз.");

        return DeleteWithBackup(files, backupDir, catalog, preview);
    }

    public static string DeleteConfig(Config confirmed, Catalog catalog, string backupDir,
        IReadOnlyList<Config>? preview = null)
    {
        var file = catalog.Scan().FirstOrDefault(f => !f.IsCustom && f == confirmed)
            ?? throw new InvalidDataException("Конфиг изменился или недоступен. Обновите список и проверьте файл ещё раз.");
        return DeleteWithBackup([file], backupDir, catalog, preview);
    }

    static string DeleteWithBackup(IReadOnlyList<Config> selected, string backupDir, Catalog catalog,
        IReadOnlyList<Config>? preview)
    {
        var files = catalog.DeletionFiles(selected);
        if (preview != null && !files.SequenceEqual(preview))
            throw new IOException("Состав файлов изменился. Обновите список и проверьте его ещё раз.");
        var changes = files.Select(f => new Change(f, null,
            Path.Combine(Path.GetDirectoryName(f.Path)!, Path.GetRandomFileName()))).ToList();
        var backup = BackupPath(backupDir);
        var hashes = Save(backup, files, overwrite: false);
        Apply(changes, hashes, backup);
        return backup;
    }
}
