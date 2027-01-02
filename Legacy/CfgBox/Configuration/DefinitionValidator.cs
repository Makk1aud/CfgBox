using System.IO;

namespace CfgBox;

internal static class DefinitionValidator
{
    internal static void Validate(AppDefinition app, string path)
    {
        if (!HasValidName(app.Name))
            throw new InvalidDataException($"Недопустимое имя приложения в {path}.");
        if (app.Processes.Any(string.IsNullOrWhiteSpace))
            throw new InvalidDataException($"Пустое имя процесса в {path}.");
        if (app.Locations.Length == 0)
            throw new InvalidDataException($"В {path} нет расположений настроек.");

        var keys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var location in app.Locations)
            ValidateLocation(location, keys, path);
    }

    static bool HasValidName(string name) =>
        Catalog.SafeRelative(name) && !name.Contains('/') &&
        !name.Equals(Catalog.CustomApp, StringComparison.OrdinalIgnoreCase);

    static void ValidateLocation(ConfigLocation? location, HashSet<string> keys, string path)
    {
        if (location == null || !HasValidDirectory(location))
            throw new InvalidDataException($"Недопустимый каталог в {path}.");
        if (location.Files.Length == 0)
            throw new InvalidDataException($"Для каталога «{location.Directory}» в {path} не указаны файлы.");

        foreach (var rule in location.Files)
            ValidateRule(rule, keys, path);
    }

    static bool HasValidDirectory(ConfigLocation location) => location.Root switch
    {
        "Steam" or "Roaming" or "Local" when location.Directory == "" => true,
        "Steam" or "Local" or "Documents" or "Roaming" or "SteamLibrary" or "SavedGames" => Catalog.SafeRelative(location.Directory),
        _ => false
    };

    static void ValidateRule(ConfigRule? rule, HashSet<string> keys, string path)
    {
        if (rule == null || !FilePattern.Valid(rule))
            throw new InvalidDataException($"Недопустимое правило в {path} — {rule?.Key}.");

        if (CustomKey.IsCustom("", rule.Key))
            throw new InvalidDataException($"Ключ «{rule.Key}» в {path} зарезервирован для пользовательских файлов.");

        RegisterKey(rule.Key);
        if (rule.Companion != null) RegisterKey(rule.Key + rule.Companion);

        void RegisterKey(string key)
        {
            if (!keys.Add(key))
                throw new InvalidDataException($"Повторяющийся ключ в {path} — {key}.");
        }
    }
}
