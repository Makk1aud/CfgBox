using System.IO;

namespace CfgBox;

public record BackupInfo(string Path, DateTime ModifiedUtc, long Size, List<Config> Files, string? Error);

public static class BackupHistory
{
    public static List<BackupInfo> List(string directory, Catalog catalog)
    {
        var folder = new DirectoryInfo(directory);
        if (!folder.Exists) return [];
        var result = new List<BackupInfo>();
        foreach (var file in folder.EnumerateFiles("*.zip"))
        {
            if ((file.Attributes & FileAttributes.ReparsePoint) != 0) continue;
            var info = new BackupInfo(file.FullName, file.LastWriteTimeUtc, file.Length, [], null);
            try { result.Add(info with { Files = Archive.Describe(info.Path, catalog) }); }
            catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException or NotSupportedException or ArgumentException)
            {
                result.Add(info with { Error = ex.Message });
            }
        }
        return result.OrderByDescending(b => b.ModifiedUtc).ToList();
    }

    public static void Delete(string directory, BackupInfo backup)
    {
        var file = new FileInfo(backup.Path);
        var root = Path.TrimEndingDirectorySeparator(Path.GetFullPath(directory));
        if (!string.Equals(file.DirectoryName, root, StringComparison.OrdinalIgnoreCase) ||
            !file.Extension.Equals(".zip", StringComparison.OrdinalIgnoreCase) ||
            !file.Exists || (file.Attributes & FileAttributes.ReparsePoint) != 0 ||
            (File.GetAttributes(root) & FileAttributes.ReparsePoint) != 0 ||
            file.LastWriteTimeUtc != backup.ModifiedUtc || file.Length != backup.Size)
            throw new IOException("Копия изменилась или недоступна. Обновите список и повторите попытку.");
        file.Delete();
    }
}
