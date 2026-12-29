using System.Diagnostics;

namespace CfgBox;

internal interface IProcessWindows
{
    IEnumerable<string> Find(string processName, bool includeTitle);
}

internal sealed class ProcessWindows : IProcessWindows
{
    public IEnumerable<string> Find(string processName, bool includeTitle)
    {
        var processes = Process.GetProcessesByName(processName);
        try
        {
            foreach (var process in processes)
                yield return includeTitle ? process.MainWindowTitle : string.Empty;
        }
        finally
        {
            foreach (var process in processes) process.Dispose();
        }
    }
}
