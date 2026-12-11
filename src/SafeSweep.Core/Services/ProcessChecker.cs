using System.Diagnostics;

namespace SafeSweep.Core.Services;

public static class ProcessChecker
{
    public static bool IsRunning(string processName)
    {
        if (string.IsNullOrWhiteSpace(processName))
            return false;
        try
        {
            var name = Path.GetFileNameWithoutExtension(processName.Trim());
            return Process.GetProcessesByName(name).Length > 0;
        }
        catch
        {
            return false;
        }
    }

    public static IReadOnlyList<string> Running(IEnumerable<string> processNames)
    {
        var running = new List<string>();
        foreach (var name in processNames)
        {
            if (IsRunning(name))
                running.Add(Path.GetFileNameWithoutExtension(name.Trim()));
        }
        return running;
    }

    /// <summary>Force-closes all processes with the given name. Returns number terminated.</summary>
    public static int ForceClose(string processName)
    {
        if (string.IsNullOrWhiteSpace(processName))
            return 0;

        var killed = 0;
        try
        {
            var name = Path.GetFileNameWithoutExtension(processName.Trim());
            foreach (var process in Process.GetProcessesByName(name))
            {
                try
                {
                    process.Kill();
                    process.WaitForExit(4000);
                    killed++;
                }
                catch
                {
                    // ignore single-process failures
                }
                finally
                {
                    process.Dispose();
                }
            }
        }
        catch
        {
            // ignore
        }
        return killed;
    }
}
