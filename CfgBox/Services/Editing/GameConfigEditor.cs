using System.IO;
using System.Security.Cryptography;
using System.Text;

namespace CfgBox;

public sealed class GameConfigEditor
{
    static readonly Lazy<Dictionary<string, FilePattern[]>> Profiles = new(() =>
        SettingsLoader.Read<Dictionary<string, string[]>>("editors.json").ToDictionary(
            pair => pair.Key, pair => pair.Value.Select(name => new FilePattern(name)).ToArray()));
    sealed record VideoProfile(string App, string Key, Dictionary<string, GameSetting.Rule> Fields);
    static readonly Lazy<VideoProfile> Video = new(() =>
    {
        var profile = SettingsLoader.Read<VideoProfile>("apex-video.json");
        return profile with { Fields = new(profile.Fields, StringComparer.OrdinalIgnoreCase) };
    });

    static readonly UTF8Encoding Utf8 = new(false, true);
    readonly string text;
    public Config File { get; }
    public IReadOnlyList<GameSetting> Settings { get; }
    public static IReadOnlyList<string> SupportedApps => Profiles.Value.Keys.ToArray();

    GameConfigEditor(Config file, string text)
    {
        File = file;
        this.text = text;
        var profile = Video.Value;
        bool video = file.App == profile.App && file.Key.Equals(profile.Key, StringComparison.OrdinalIgnoreCase);
        Settings = GameConfigText.Read(text, video ? profile.Fields : null);
    }

    public static bool Supports(Config file)
    {
        if (file.IsCustom || !Profiles.Value.TryGetValue(file.App, out var patterns)) return false;
        return patterns.Any(pattern => pattern.Matches(0, Path.GetFileName(file.Key)));
    }

    public static GameConfigEditor Load(Config file)
    {
        if (!Supports(file)) throw new InvalidDataException("Для этого файла нет редактора.");
        return new GameConfigEditor(file, Read(file.Path));
    }

    static string Read(string path)
    {
        if (!DiscoveryPaths.PlainPath(path)) throw new IOException("Недоступный путь к настройкам.");
        using var input = System.IO.File.OpenRead(path);
        if (input.Length > 4 * 1024 * 1024) throw new InvalidDataException("Файл слишком большой для редактора.");
        var data = new byte[input.Length];
        input.ReadExactly(data);
        return Utf8.GetString(data);
    }

    internal bool IsReadOnly => new FileInfo(File.Path).IsReadOnly;

    public string Save(string backupDir, bool allowReadOnly = false)
    {
        var edited = GameConfigText.Apply(text, Settings);
        if (edited == text) throw new InvalidOperationException("Нет изменений для сохранения.");
        if (Read(File.Path) != text) throw Changed();

        if (IsReadOnly && !allowReadOnly) throw ApprovalRequired();

        var backup = ArchiveWriter.BackupPath(backupDir);
        var hashes = ArchiveWriter.Save(backup, [File], overwrite: false);
        if (hashes[File.Path] != Hash(Utf8.GetBytes(text))) throw Changed();

        Replace(Utf8.GetBytes(edited), backup, hashes, allowReadOnly);
        return backup;
    }

    void Replace(byte[] bytes, string backup, Dictionary<string, string> hashes, bool allowReadOnly)
    {
        List<FileTransaction.Change> changes = [];
        try
        {
            if (!DiscoveryPaths.PlainPath(File.Path)) throw Changed();
            using (var output = FileTransaction.StageFile(File, Hash(bytes), changes))
            {
                if (changes[0].Original == null) throw Changed();
                output.Write(bytes);
                DiskArchiveFiles.Instance.FlushToDisk(output);
            }
            ApplyChanges(changes, hashes, backup, allowReadOnly);
        }
        finally
        {
            foreach (var change in changes)
                if (change.Staged != null) FileTransaction.DeleteTemporary(change.Staged);
        }
    }

    void ApplyChanges(List<FileTransaction.Change> changes, Dictionary<string, string> hashes,
        string backup, bool allowReadOnly)
    {
        if (!DiscoveryPaths.PlainPath(File.Path)) throw Changed();
        if (!IsReadOnly)
        {
            FileTransaction.Apply(changes, hashes, backup);
            return;
        }

        if (!allowReadOnly) throw ApprovalRequired();
        new FileInfo(File.Path).IsReadOnly = false;
        try
        {
            FileTransaction.Apply(changes, hashes, backup);
        }
        finally
        {
            // Replacement creates a new file at the same path.
            if (!DiscoveryPaths.PlainPath(File.Path)) throw Changed();
            new FileInfo(File.Path).IsReadOnly = true;
        }
    }

    static UnauthorizedAccessException ApprovalRequired() =>
        new("Файл доступен только для чтения. Нажмите «Сохранить» ещё раз и подтвердите изменение.");

    static string Hash(byte[] bytes) => Convert.ToHexString(SHA256.HashData(bytes));
    static IOException Changed() => new("Файл изменился после открытия. Откройте настройки заново.");
}
