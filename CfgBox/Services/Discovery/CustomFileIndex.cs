using System.IO;
using System.Text.Json;
using static CfgBox.DiscoveryPaths;

namespace CfgBox;

internal sealed class CustomFileIndex(string local)
{
    internal string FilePath { get; } = Path.GetFullPath(SettingsLoader.Paths.CustomFiles, local);
    internal string? Warning { get; private set; }

    Dictionary<string, string>? cache;
    internal IReadOnlyDictionary<string, string> Saved => cache ?? ReadForScan();

    // Only discovery may fall back to an empty list. Mutations always require a good read.
    internal Dictionary<string, string> ReadForScan()
    {
        try
        {
            cache = ReadForUpdate();
            Warning = null;
        }
        catch (InvalidDataException ex)
        {
            cache = new(StringComparer.OrdinalIgnoreCase);
            Warning = ex.Message;
        }
        return cache;
    }

    internal Dictionary<string, string> ReadForUpdate()
    {
        try
        {
            if (!PlainPath(FilePath)) throw new IOException("Недоступный путь.");
            var files = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            using var stream = File.OpenRead(FilePath);
            using var document = JsonDocument.Parse(stream);
            if (document.RootElement.ValueKind != JsonValueKind.Object) throw new JsonException();
            foreach (var entry in document.RootElement.EnumerateObject())
            {
                if (!ValidEntry(entry)) throw new JsonException();
                var path = Path.GetFullPath(entry.Value.GetString()!);
                if (!files.TryAdd(entry.Name, path)) throw new JsonException();
            }
            return files;
        }
        catch (Exception ex) when (ex is FileNotFoundException or DirectoryNotFoundException)
        {
            return new(StringComparer.OrdinalIgnoreCase);
        }
        catch (Exception ex) when (Unavailable(ex) || ex is JsonException or NotSupportedException)
        {
            throw new InvalidDataException(
                $"Не удалось прочитать список добавленных файлов. Проверьте файл {FilePath}.", ex);
        }
    }

    static bool ValidEntry(JsonProperty entry)
    {
        if (!SafeRelative(entry.Name) || !entry.Name.Contains('/')) return false;
        if (!IsValidKey(entry.Name) || entry.Value.ValueKind != JsonValueKind.String) return false;
        return Path.IsPathFullyQualified(entry.Value.GetString()!);
    }

    static bool IsValidKey(string key)
    {
        if (key.StartsWith("@watch/", StringComparison.Ordinal))
        {
            // A watched root must encode exactly the boundary before its first child.
            var group = key["@watch/".Length..];
            return CustomKey.Folder(group + "/item") == group;
        }
        if (key.StartsWith("@skip/", StringComparison.Ordinal))
            return CustomKey.Folder(key["@skip/".Length..]) != null;
        return CustomKey.Matches(CustomKey.Owner(key), key);
    }

    internal void Save(Dictionary<string, string> files)
    {
        if (!PlainPath(FilePath)) throw new IOException("Папка списка файлов недоступна.");
        var folder = Path.GetDirectoryName(FilePath)!;
        Directory.CreateDirectory(folder);
        var temp = Path.Combine(folder, Path.GetRandomFileName());
        try
        {
            using (var stream = File.Open(temp, FileMode.CreateNew, FileAccess.Write))
                JsonSerializer.Serialize(stream, files);
            File.Move(temp, FilePath, overwrite: true);
            cache = files;
            Warning = null;
        }
        finally { File.Delete(temp); }
    }
}
