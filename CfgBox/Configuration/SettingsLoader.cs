using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace CfgBox;

internal static class SettingsLoader
{
    static readonly string Folder = Path.Combine(AppContext.BaseDirectory, "Config");
    static readonly JsonSerializerOptions Options = new()
    {
        PropertyNameCaseInsensitive = true,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        RespectRequiredConstructorParameters = true,
        RespectNullableAnnotations = true
    };
    static readonly Lazy<PathSettings> PathsFile = new(LoadPaths);
    internal static PathSettings Paths => PathsFile.Value;
    internal static string BackupDirectory => Path.GetFullPath(Paths.BackupDirectory,
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData));

    internal static T Read<T>(string file) => ReadFile<T>(Path.Combine(Folder, file));

    static T ReadFile<T>(string path)
    {
        try
        {
            using var stream = File.OpenRead(path);
            return JsonSerializer.Deserialize<T>(stream, Options) ?? throw new JsonException("Пустой файл.");
        }
        catch (JsonException ex)
        {
            throw new InvalidDataException($"Ошибка в {path}\n{ex.Message}", ex);
        }
    }

    static PathSettings LoadPaths()
    {
        var settings = Read<PathSettings>("paths.json");
        if (!Catalog.SafeRelative(settings.BackupDirectory) ||
            !Catalog.SafeRelative(settings.Steam.Fallback) ||
            !Catalog.SafeRelative(settings.Steam.Libraries) ||
            settings.Steam.Registry.Any(r => r == null || string.IsNullOrWhiteSpace(r.Key)))
            throw new InvalidDataException("Проверьте пути и ключи реестра в Config/paths.json.");
        return settings;
    }

    internal static Dictionary<string, AppDefinition> LoadApps(string? directory = null)
    {
        var result = new Dictionary<string, AppDefinition>(StringComparer.OrdinalIgnoreCase);
        var folder = directory ?? Path.Combine(Folder, "Apps");
        foreach (var path in Directory.EnumerateFiles(folder, "*.json").Order())
        {
            var app = ReadFile<AppDefinition>(path);
            if (!Catalog.SafeRelative(app.Name) || app.Name.Contains('/') || app.Locations.Length == 0 ||
                app.Processes.Any(string.IsNullOrWhiteSpace) || !result.TryAdd(app.Name, app))
                throw new InvalidDataException($"Проверьте имя приложения, процессы и расположения в {path}.");

            var keys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var location in app.Locations)
            {
                if (location == null || location.Root is not ("Roaming" or "Steam" or "SteamLibrary") ||
                    !(location.Root == "Steam" && location.Directory == "" || Catalog.SafeRelative(location.Directory)) ||
                    location.Files.Length == 0)
                    throw new InvalidDataException($"Недопустимый каталог в {path}.");

                foreach (var rule in location.Files)
                {
                    if (rule == null || !FilePattern.Valid(rule) || !keys.Add(rule.Key) ||
                        rule.Companion != null && !keys.Add(rule.Key + rule.Companion))
                        throw new InvalidDataException($"Недопустимое или повторяющееся правило в {path} — {rule?.Key}.");
                }
            }
        }
        if (result.Count == 0) throw new InvalidDataException($"В {folder} нет описаний приложений.");
        return result;
    }
}
