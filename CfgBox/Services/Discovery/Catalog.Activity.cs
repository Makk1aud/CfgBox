namespace CfgBox;

public sealed partial class Catalog
{
    private enum Activity { Closed, Running, Uncertain }

    private Activity DetectActivity(string app)
    {
        if (!apps.TryGetValue(app, out var definition)) return Activity.Closed;
        var state = Activity.Closed;
        try
        {
            foreach (var name in definition.Processes)
            {
                var processes = System.Diagnostics.Process.GetProcessesByName(name);
                try
                {
                    if (processes.Length == 0) continue;
                    if (string.IsNullOrEmpty(definition.WindowTitlePrefix)) return Activity.Running;
                    // A JVM can belong to another application. Never inspect Java arguments.
                    state = Activity.Uncertain;
                    foreach (var process in processes)
                        if (process.MainWindowTitle.StartsWith(definition.WindowTitlePrefix, StringComparison.OrdinalIgnoreCase))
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
}
