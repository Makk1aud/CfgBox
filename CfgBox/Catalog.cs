using System.IO;
using System.Security;
using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace CfgBox;

public sealed class Catalog
{
    private const string Cs = "Counter-Strike 2";
    private const string Obs = "OBS Studio";
    private const string Code = "Visual Studio Code";
    private const string Minecraft = "Minecraft";

    private static readonly Dictionary<(string App, string Key), string> Fixed = new()
    {
        [(Obs, "global.ini")] = "Общие настройки",
        [(Obs, "user.ini")] = "Интерфейс",
        [(Code, "settings.json")] = "Настройки редактора",
        [(Code, "keybindings.json")] = "Горячие клавиши",
        [(Minecraft, "options.txt")] = "Настройки Java Edition",
        [(Minecraft, "optionsof.txt")] = "Настройки OptiFine",
        [(Cs, "autoexec.cfg")] = "Команды при запуске"
    };

    private readonly string roaming;
    private readonly string steam;
    private string ObsRoot => Path.Combine(roaming, "obs-studio");
    private string Users => Path.Combine(steam, "userdata");

    public Catalog() : this(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData,
        Environment.SpecialFolderOption.DoNotVerify), FindSteam()) { }

    private readonly Func<string, bool>? isRunning;

    public Catalog(string roaming, string steam, Func<string, bool>? isRunning = null)
    {
        this.roaming = Path.GetFullPath(roaming);
        this.steam = Path.GetFullPath(steam);
        this.isRunning = isRunning;
    }

    private enum Activity { Closed, Running, Uncertain }

    private static Activity DetectActivity(string app)
    {
        string[] names = app switch
        {
            Obs => ["obs64", "obs32", "obs"],
            Cs => ["cs2"],
            Code => ["Code"],
            Minecraft => ["javaw", "java"],
            _ => []
        };
        var state = Activity.Closed;
        try
        {
            foreach (var name in names)
            {
                var processes = System.Diagnostics.Process.GetProcessesByName(name);
                try
                {
                    if (processes.Length == 0) continue;
                    if (app != Minecraft) return Activity.Running;
                    // A JVM can belong to another application. Never inspect Java arguments.
                    state = Activity.Uncertain;
                    foreach (var process in processes)
                        if (process.MainWindowTitle.StartsWith("Minecraft", StringComparison.OrdinalIgnoreCase))
                            return Activity.Running;
                }
                finally
                {
                    foreach (var process in processes) process.Dispose();
                }
            }
        }
        catch (Exception ex) when (ex is InvalidOperationException or System.ComponentModel.Win32Exception or UnauthorizedAccessException)
        {
            return Activity.Uncertain;
        }
        return state;
    }

    private Activity CurrentActivity(string app) => isRunning == null ? DetectActivity(app)
        : isRunning(app) ? Activity.Running : Activity.Closed;

    public string ActivityLabel(string app) => CurrentActivity(app) switch
    {
        Activity.Running => "Запущено",
        Activity.Uncertain => "Возможно, запущено",
        _ => ""
    };

    public string RunningWarning(IEnumerable<Config> files)
    {
        var active = new List<string>();
        foreach (var app in files.Select(f => f.App).Distinct())
        {
            var state = CurrentActivity(app);
            if (state == Activity.Running) active.Add($"{app} сейчас работает.");
            if (state == Activity.Uncertain) active.Add($"Возможно, {app} сейчас работает.");
        }
        if (active.Count == 0) return "";
        return string.Join(" ", active) + "\nИзменения могут не примениться, а при выходе прежние настройки могут вернуться. " +
            "Если приложение поддерживает смену настроек на ходу, можно продолжить.";
    }

    public List<Config> Scan()
    {
        var files = new List<Config>();
        void Add(string app, string key)
        {
            var file = Resolve(app, key);
            if (file is null) return;
            try
            {
                var info = new FileInfo(file.Path);
                if (info.Exists) files.Add(file with { Size = info.Length });
            }
            catch (Exception ex) when (Unavailable(ex)) { } // File changed during discovery.
        }

        foreach (var (app, key) in Fixed.Keys) Add(app, key);
        foreach (var scene in Children(Path.Combine(ObsRoot, "basic", "scenes"), false))
            if (scene.EndsWith(".json", StringComparison.OrdinalIgnoreCase))
                Add(Obs, $"basic/scenes/{scene}");
        foreach (var profile in Children(Path.Combine(ObsRoot, "basic", "profiles"), true))
        {
            foreach (var name in new[] { "basic.ini", "recordEncoder.json", "streamEncoder.json" })
                Add(Obs, $"basic/profiles/{profile}/{name}");
        }
        foreach (var id in Children(Users, true).Where(IsAccount))
        {
            foreach (var name in Children(Path.Combine(Users, id, "730", "local", "cfg"), false))
                Add(Cs, $"userdata/{id}/730/local/cfg/{name}");
        }
        return files.OrderBy(f => f.App).ThenBy(f => f.Label).ToList();
    }

    internal List<Config> DeletionFiles(IReadOnlyList<Config> files)
    {
        var result = files.ToList();
        foreach (var file in files)
        {
            if (file.App != Obs || !file.Key.EndsWith(".json", StringComparison.OrdinalIgnoreCase)) continue;
            var backup = Resolve(Obs, file.Key + ".bak");
            if (backup == null)
                throw new IOException($"Не удалось проверить резервный файл OBS для {file.Label}.");
            var info = new FileInfo(backup.Path);
            if (info.Exists) result.Add(backup with { Size = info.Length });
        }
        return result;
    }

    // Archive keys are logical names. Never use an absolute path supplied by an archive.
    public Config? Resolve(string app, string key)
    {
        if (string.IsNullOrEmpty(app) || string.IsNullOrEmpty(key) || key.Length > 512) return null;
        var parts = key.Split('/');
        if (!parts.All(SafeName)) return null;

        string? root = app switch
        {
            Obs => ObsRoot,
            Code => Path.Combine(roaming, "Code", "User"),
            Minecraft => Path.Combine(roaming, ".minecraft"),
            Cs when key == "autoexec.cfg" => FindCsPath(steam, @"csgo\cfg", Directory.Exists),
            Cs => steam,
            _ => null
        };
        if (root is null) return null;
        if (!Fixed.TryGetValue((app, key), out var label))
        {
            label = (app, parts) switch
            {
                (Obs, ["basic", "scenes", var backup]) when backup.Length > 9 &&
                    backup.EndsWith(".json.bak", StringComparison.OrdinalIgnoreCase) => "Копия коллекции сцен OBS",
                (Obs, ["basic", "profiles", var profile, "recordEncoder.json.bak" or "streamEncoder.json.bak"])
                    => $"Копия настроек кодировщика · {profile}",
                (Obs, ["basic", "scenes", var scene]) when scene.Length > 5 &&
                    scene.EndsWith(".json", StringComparison.OrdinalIgnoreCase) => "Коллекция сцен",
                (Obs, ["basic", "profiles", var profile, "basic.ini" or "recordEncoder.json" or "streamEncoder.json"])
                    => $"Профиль {profile}",
                (Cs, ["userdata", var id, "730", "local", "cfg", var file])
                    when IsAccount(id) && CsLabel(file) is { } description && PlainPath(Path.Combine(Users, id)) &&
                         Directory.Exists(Path.Combine(Users, id)) => $"{description} · Steam {id}",
                _ => null
            };
        }
        if (label is null) return null;
        var path = Path.Combine(root, key.Replace('/', Path.DirectorySeparatorChar));
        return PlainPath(path) && !Directory.Exists(path)
            ? new Config(app, key, $"{label} · {parts[^1]}", path, 0)
            : null;
    }

    private static string? CsLabel(string name) => name switch
    {
        "cs2_video.txt" => "Видео",
        "cs2_machine_convars.vcfg" => "Настройки ПК",
        _ when Regex.IsMatch(name, @"\Acs2_user_keys_[0-9]+_slot[0-9]+\.vcfg\z") => "Бинды",
        _ when Regex.IsMatch(name, @"\Acs2_user_convars_[0-9]+_slot[0-9]+\.vcfg\z") => "Прицел и управление",
        _ => null
    };

    private static bool IsAccount(string id) =>
        id.Length is > 0 and <= 10 && id.All(char.IsAsciiDigit) && uint.TryParse(id, out _);

    private static bool SafeName(string name) =>
        name.Length is > 0 and <= 255 && name[^1] is not (' ' or '.') &&
        name.IndexOfAny(Path.GetInvalidFileNameChars()) < 0 && !name.Contains('~') &&
        !Regex.IsMatch(name, @"\A(?:CON|PRN|AUX|NUL|CONIN\$|CONOUT\$|(?:COM|LPT)[0-9¹²³]) *(\.|\z)",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    private static bool Unavailable(Exception ex) =>
        ex is IOException or UnauthorizedAccessException or SecurityException or ArgumentException;

    // Reject junctions and links, including those above directories yet to be created.
    private static bool PlainPath(string path)
    {
        if (!Path.IsPathFullyQualified(path) || path.StartsWith(@"\\", StringComparison.Ordinal)) return false;
        var root = Path.GetPathRoot(path)!;
        var current = root;
        foreach (var part in path[root.Length..].Split(Path.DirectorySeparatorChar))
        {
            current = Path.Combine(current, part);
            try
            {
                if ((File.GetAttributes(current) & FileAttributes.ReparsePoint) != 0) return false;
            }
            catch (Exception ex) when (ex is FileNotFoundException or DirectoryNotFoundException) { return true; }
            catch (Exception ex) when (Unavailable(ex)) { return false; }
        }
        return true;
    }

    private static IEnumerable<string> Children(string folder, bool directories)
    {
        if (!PlainPath(folder)) return [];
        try
        {
            var entries = directories ? Directory.GetDirectories(folder) : Directory.GetFiles(folder);
            return entries.Select(path => Path.GetFileName(path));
        }
        catch (Exception ex) when (Unavailable(ex)) { return []; }
    }

    private static string FindSteam()
    {
        foreach (var (key, name) in new[]
        {
            (@"HKEY_CURRENT_USER\Software\Valve\Steam", "SteamPath"),
            (@"HKEY_LOCAL_MACHINE\SOFTWARE\WOW6432Node\Valve\Steam", "InstallPath")
        })
        {
            try
            {
                if (Registry.GetValue(key, name, null) is string path &&
                    Path.IsPathFullyQualified(path) && PlainPath(Path.GetFullPath(path)) && Directory.Exists(path))
                    return path;
            }
            catch (Exception ex) when (Unavailable(ex)) { }
        }
        return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), "Steam");
    }

    internal static string? FindCsExecutable() =>
        FindCsPath(FindSteam(), @"bin\win64\cs2.exe", File.Exists);

    private static string? FindCsPath(string steam, string child, Func<string, bool> exists)
    {
        var relative = Path.Combine(@"steamapps\common\Counter-Strike Global Offensive\game", child);
        var direct = Path.Combine(steam, relative);
        if (PlainPath(direct) && exists(direct)) return direct;
        var vdf = Path.Combine(steam, "steamapps", "libraryfolders.vdf");
        if (!PlainPath(vdf)) return null;
        try
        {
            foreach (var line in File.ReadLines(vdf))
            {
                var fields = line.Split('"');
                if (fields.Length < 5 || fields[1] != "path") continue;
                var library = fields[3].Replace(@"\\", @"\");
                if (!Path.IsPathFullyQualified(library)) continue;
                var candidate = Path.GetFullPath(Path.Combine(library, relative));
                if (PlainPath(candidate) && exists(candidate)) return candidate;
            }
        }
        catch (Exception ex) when (Unavailable(ex)) { }
        return null;
    }
}
