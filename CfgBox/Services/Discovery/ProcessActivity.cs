namespace CfgBox;

internal sealed class ProcessActivity(Dictionary<string, AppDefinition> apps, Func<string, bool>? isRunning)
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
                var activity = CheckProcess(name, definition.WindowTitlePrefix);
                if (activity == Activity.Running) return activity;
                if (activity == Activity.Uncertain) state = activity;
            }
        }
        catch (Exception ex) when (ex is InvalidOperationException or System.ComponentModel.Win32Exception or UnauthorizedAccessException)
        {
            return Activity.Uncertain;
        }
        return state;
    }

    private static Activity CheckProcess(string name, string? titlePrefix)
    {
        var processes = System.Diagnostics.Process.GetProcessesByName(name);
        try
        {
            if (processes.Length == 0) return Activity.Closed;
            if (string.IsNullOrEmpty(titlePrefix)) return Activity.Running;

            // A JVM can belong to another application. Never inspect Java arguments.
            var matchingWindow = processes.Any(process =>
                process.MainWindowTitle.StartsWith(titlePrefix, StringComparison.OrdinalIgnoreCase));
            return matchingWindow ? Activity.Running : Activity.Uncertain;
        }
        finally
        {
            foreach (var process in processes) process.Dispose();
        }
    }

    private Activity CurrentActivity(string app)
    {
        if (isRunning == null) return DetectActivity(app);
        return isRunning(app) ? Activity.Running : Activity.Closed;
    }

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
