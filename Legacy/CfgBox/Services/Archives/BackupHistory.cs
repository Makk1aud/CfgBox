using System.IO;

namespace CfgBox;

public record BackupInfo(string Path, DateTime ModifiedUtc, long Size, List<Config> Files, string? Error);

public static class BackupHistory
{
    public static List<BackupInfo> List(string directory, Catalog catalog)
    {
        var folder = new DirectoryInfo(directory);
        if (!folder.Exists) return [];
        return folder.EnumerateFiles("*.zip")
            .Where(file => !IsLink(file.Attributes))
            .Select(file => DescribeBackup(file, catalog))
            .OrderByDescending(backup => backup.ModifiedUtc)
            .ToList();
    }

    static BackupInfo DescribeBackup(FileInfo file, Catalog catalog)
    {
        var info = new BackupInfo(file.FullName, file.LastWriteTimeUtc, file.Length, [], null);
        try
        {
            return info with { Files = Archive.Describe(info.Path, catalog) };
        }
        catch (Exception ex) when (IsReadError(ex))
        {
            return info with { Error = ex.Message };
        }
    }

    static bool IsReadError(Exception error) =>
        error is IOException or InvalidDataException or UnauthorizedAccessException
            or NotSupportedException or ArgumentException;

    static bool IsLink(FileAttributes attributes) => attributes.HasFlag(FileAttributes.ReparsePoint);

    static bool IsLocalBackup(FileInfo file, string root) =>
        string.Equals(file.DirectoryName, root, StringComparison.OrdinalIgnoreCase) &&
        file.Extension.Equals(".zip", StringComparison.OrdinalIgnoreCase) &&
        file.Exists && !IsLink(file.Attributes) && !IsLink(File.GetAttributes(root));

    static bool MatchesPreview(FileInfo file, BackupInfo backup) =>
        file.LastWriteTimeUtc == backup.ModifiedUtc && file.Length == backup.Size;

    public static void Delete(string directory, BackupInfo backup)
    {
        var file = new FileInfo(backup.Path);
        var root = Path.TrimEndingDirectorySeparator(Path.GetFullPath(directory));
        if (!IsLocalBackup(file, root) || !MatchesPreview(file, backup))
            throw new IOException("Копия изменилась или недоступна. Обновите список и повторите попытку.");

        file.Delete();
    }
}
