using System.Diagnostics;
using System.Security.Principal;

namespace SafeSweep.App.Services;

public static class ElevationHelper
{
    public static bool IsAdministrator()
    {
        try
        {
            using var identity = WindowsIdentity.GetCurrent();
            var principal = new WindowsPrincipal(identity);
            return principal.IsInRole(WindowsBuiltInRole.Administrator);
        }
        catch
        {
            return false;
        }
    }

    public static void RelaunchElevated()
    {
        try
        {
            var exe = Environment.ProcessPath
                      ?? Process.GetCurrentProcess().MainModule?.FileName
                      ?? string.Empty;
            if (string.IsNullOrEmpty(exe))
                return;

            var info = new ProcessStartInfo
            {
                FileName = exe,
                UseShellExecute = true,
                Verb = "runas"
            };
            Process.Start(info);
        }
        catch
        {
            // user declined UAC or launch failed
        }
    }
}
