using System.Text;
using System.Text.RegularExpressions;

namespace CfgBox;

internal static class GameConfigText
{
    static readonly Dictionary<string, GameSetting.Rule> Rules = new(StringComparer.OrdinalIgnoreCase)
    {
        ["sensitivity"] = new("Чувствительность мыши", 0.01m, 100),
        ["mouse_sensitivity"] = new("Чувствительность мыши", 0.01m, 100),
        ["zoom_sensitivity_ratio"] = new("Чувствительность в прицеле", 0.01m, 10),
        ["cl_crosshairsize"] = new("Размер прицела", 0, 100),
        ["cl_crosshairgap"] = new("Зазор прицела", -100, 100),
        ["cl_crosshairthickness"] = new("Толщина прицела", 0, 10),
        ["viewmodel_fov"] = new("Поле зрения оружия", 54, 68),
        ["fps_max"] = new("Лимит FPS (0 — без ограничения)", 0, 1000, true),
        ["volume"] = new("Общая громкость", 0, 1),
        ["setting.sound_volume"] = new("Общая громкость", 0, 1),
        ["sound_volume_voice"] = new("Громкость голосового чата", 0, 1),
        ["sv_voiceenable"] = new("Голосовой чат", 0, 1, true),
        ["setting.defaultres"] = new("Ширина экрана", 640, 16384, true),
        ["setting.defaultresheight"] = new("Высота экрана", 480, 16384, true),
        ["setting.fullscreen"] = new("Полноэкранный режим", 0, 1, true),
        ["setting.nowindowborder"] = new("Без рамки", 0, 1, true),
        ["setting.mat_vsync"] = new("Вертикальная синхронизация", 0, 1, true)
    };

    // Match standalone numeric settings only. Bindings, compound commands and comments stay intact.
    static readonly Regex Field = new(
        """^\uFEFF?[ \t]*("?)([\w.]+)\1[ \t]+("?)(-?\d+(?:\.\d+)?)\3[ \t]*(?://[^\r\n]*)?\r?$""",
        RegexOptions.Multiline, TimeSpan.FromSeconds(1));

    internal static IReadOnlyList<GameSetting> Read(string text,
        IReadOnlyDictionary<string, GameSetting.Rule>? overrides = null)
    {
        var found = new Dictionary<string, GameSetting>(StringComparer.OrdinalIgnoreCase);
        foreach (Match match in Field.Matches(text))
        {
            var key = match.Groups[2].Value;
            var rule = overrides?.GetValueOrDefault(key) ?? Rules.GetValueOrDefault(key);
            if (rule == null) continue;
            var value = match.Groups[4];
            found[key] = new GameSetting(key, value.Value, value.Index, rule);
        }
        return found.Values.ToArray();
    }

    internal static string Apply(string text, IEnumerable<GameSetting> settings)
    {
        var result = new StringBuilder(text);
        foreach (var field in settings.Where(f => f.Value != f.Original).OrderByDescending(f => f.Index))
        {
            result.Remove(field.Index, field.Original.Length);
            result.Insert(field.Index, field.Validated());
        }
        return result.ToString();
    }
}
