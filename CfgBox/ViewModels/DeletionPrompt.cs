using static CfgBox.DisplayFormat;

namespace CfgBox;

internal static class DeletionPrompt
{
    internal static string Label(List<Config> files, bool single)
    {
        bool includesMods = files.Any(file => Archive.IsMod(file.App, file.Key));
        if (single) return includesMods ? "Удалить мод" : "Удалить конфиг";
        return includesMods ? "Удалить все настройки и моды" : "Удалить все настройки";
    }

    internal static bool Confirm(IUserInteraction ui, string name, List<Config> files, List<Config> preview, bool single, Catalog local)
    {
        var message = preview.Count > files.Count
            ? $"CfgBox сохранит в ZIP и удалит перечисленные файлы ({preview.Count}), включая копии .bak, из которых OBS может вернуть прежние настройки."
            : single
            ? "CfgBox сохранит копию в разделе «Резервные копии» и удалит только указанный файл."
            : $"Будут удалены перечисленные файлы ({files.Count}), даже если они не отмечены. Добавленные вручную файлы останутся на диске. Перед удалением CfgBox сохранит их в разделе «Резервные копии».";
        var action = Label(files, single);
        return ui.Ask($"{action} {name}?",
            message, action, destructive: true,
            warning: local.RunningWarning(files), paths: preview.Select(f => f.Path));
    }
}
