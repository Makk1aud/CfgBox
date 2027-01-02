using System.IO;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;

namespace CfgBox;

internal static class ArchiveFormat
{
    const int FileLimit = 64 * 1024 * 1024;
    const int TotalLimit = 512 * 1024 * 1024;
    const int ManifestLimit = 4 * 1024 * 1024;
    internal const int CountLimit = 4096;

    internal record Item(string App, string Key, long Size, string Sha256);
    internal record Manifest(int Version, List<Item> Files);
    internal static string EntryName(int index) => $"data/{index:D5}.bin";
    const long ModLimit = 2L * 1024 * 1024 * 1024;
    const long ArchiveLimit = 8L * 1024 * 1024 * 1024;

    internal static bool IsMod(string app, string key) =>
        app == "Deadlock" && FilePattern.IsMod(key);

    internal sealed class SizeBudget
    {
        long total;
        long ordinary;

        public void Add(string app, string key, long size)
        {
            if (size < 0) throw new InvalidDataException("Некорректный размер файла.");
            if (IsMod(app, key))
            {
                if (size > ModLimit)
                    throw new InvalidDataException("Размер мода Deadlock превышает 2 ГиБ.");
            }
            else
            {
                if (size > FileLimit || size > TotalLimit - ordinary)
                    throw new InvalidDataException("Для обычных файлов допустимо 64 МиБ на файл и 512 МиБ суммарно.");
                ordinary += size;
            }
            if (size > ArchiveLimit - total)
                throw new InvalidDataException("Общий размер файлов превышает 8 ГиБ.");
            total += size;
        }
    }

    // Hash only the declared payload and refuse extra bytes before they reach disk.
    internal static string CopyAndHash(Stream input, Stream output, long size)
    {
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        Span<byte> buffer = stackalloc byte[16384];
        while (size > 0)
        {
            var chunk = buffer[..(int)Math.Min(size, buffer.Length)];
            input.ReadExactly(chunk);
            hash.AppendData(chunk);
            output.Write(chunk);
            size -= chunk.Length;
        }
        if (input.ReadByte() != -1) throw new InvalidDataException("Превышен размер файла.");
        return Convert.ToHexString(hash.GetHashAndReset());
    }

    internal static bool Same(string a, string b) => string.Equals(a, b, StringComparison.OrdinalIgnoreCase);

    static readonly char[] InvalidNameChars = Path.GetInvalidFileNameChars();

    static bool IsValidEntryName(string name)
    {
        if (string.IsNullOrWhiteSpace(name)) return false;
        if (name.Length > 255) return false;
        if (name.EndsWith('.') || name.EndsWith(' ')) return false;
        return name.IndexOfAny(InvalidNameChars) < 0;
    }

    static void CheckName(string name)
    {
        if (!IsValidEntryName(name))
            throw new InvalidDataException("Недопустимое имя в архиве.");
    }

    static bool IsSha256(string? digest) =>
        digest is { Length: 64 } && digest.All(char.IsAsciiHexDigit);

    static void CheckItem(Item? item)
    {
        if (item?.Key is not { Length: <= 1024 } || !IsSha256(item.Sha256))
            throw new InvalidDataException("Повреждено описание файла в архиве.");

        CheckName(item.App);
        foreach (var part in item.Key.Split('/')) CheckName(part);
    }

    internal static List<Item> CheckManifest(Manifest? manifest)
    {
        if (manifest is not { Version: 1, Files.Count: > 0 and <= CountLimit })
            throw new InvalidDataException("Нужен архив CfgBox версии 1 с файлами настроек.");

        var seen = new HashSet<string>(manifest.Files.Count, StringComparer.OrdinalIgnoreCase);
        var budget = new SizeBudget();
        foreach (var item in manifest.Files)
        {
            CheckItem(item);
            if (!seen.Add(item.App + "/" + item.Key))
                throw new InvalidDataException("В архиве есть дубликаты настроек.");
            budget.Add(item.App, item.Key, item.Size);
        }
        return manifest.Files;
    }

    // Never extract by ZIP path. Only the local catalog can supply a destination.
    static byte[] ReadBytes(ZipArchiveEntry entry, long size)
    {
        if (entry.Length != size) throw new InvalidDataException("Размер файла не совпадает.");
        using var input = entry.Open();
        var bytes = new byte[checked((int)size)];
        input.ReadExactly(bytes);
        if (input.ReadByte() != -1) throw new InvalidDataException("Превышен размер файла.");
        return bytes;
    }

    internal static List<Item> ReadIndex(ZipArchive archive)
    {
        var header = archive.GetEntry("manifest.json");
        if (header is null || header.Length is < 1 or > ManifestLimit)
            throw new InvalidDataException("Не найден корректный манифест CfgBox.");
        Manifest? manifest;
        try { manifest = JsonSerializer.Deserialize<Manifest>(ReadBytes(header, header.Length)); }
        catch (JsonException ex) { throw new InvalidDataException("Ошибка чтения манифеста.", ex); }
        var files = CheckManifest(manifest);
        if (archive.Entries.Count != files.Count + 1)
            throw new InvalidDataException("Состав архива не соответствует манифесту.");
        for (int i = 0; i < files.Count; i++)
            if (archive.GetEntry(EntryName(i))?.Length != files[i].Size)
                throw new InvalidDataException("Состав архива не соответствует манифесту.");
        return files;
    }

    internal static void Visit(string zip, Func<Item, Stream?>? stage = null, Action<Item>? verified = null,
        IArchiveFiles? storage = null)
    {
        storage ??= DiskArchiveFiles.Instance;
        using var source = storage.OpenRead(zip);
        using var archive = new ZipArchive(source, ZipArchiveMode.Read, leaveOpen: true);
        var files = ReadIndex(archive);
        for (int i = 0; i < files.Count; i++)
        {
            var item = files[i];
            var entry = archive.GetEntry(EntryName(i))
                ?? throw new InvalidDataException("В архиве отсутствует файл.");
            using var input = entry.Open();
            using var output = stage?.Invoke(item);
            var digest = CopyAndHash(input, output ?? Stream.Null, item.Size);
            if (!Same(digest, item.Sha256))
                throw new InvalidDataException($"Файл повреждён: {item.Key}");
            if (output != null) storage.FlushToDisk(output);
            verified?.Invoke(item);
        }
    }

}
