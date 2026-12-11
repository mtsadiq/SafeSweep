using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using Microsoft.Win32;

namespace SafeSweep.App.Services;

public enum ThemeMode
{
    Light,
    Dark,
    System
}

public static class ThemeManager
{
    private static readonly string SettingsPath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "SafeSweep", "theme.txt");

    public static ThemeMode Current { get; private set; } = ThemeMode.System;
    public static bool IsDark { get; private set; }
    public static event EventHandler? ThemeChanged;

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);

    public static void Apply(ThemeMode mode)
    {
        Current = mode;
        var effective = Resolve(mode);
        IsDark = string.Equals(effective, "Dark", StringComparison.OrdinalIgnoreCase);

        var dictionary = new ResourceDictionary
        {
            Source = new Uri($"Themes/{effective}.xaml", UriKind.Relative)
        };

        var app = Application.Current;
        if (app != null)
        {
            var merged = app.Resources.MergedDictionaries;
            if (merged.Count == 0)
                merged.Add(dictionary);
            else
                merged[0] = dictionary;

            foreach (Window win in app.Windows)
                ApplyWindowTitleBar(win);
        }

        ThemeChanged?.Invoke(null, EventArgs.Empty);
    }

    public static void ApplyWindowTitleBar(Window window)
    {
        try
        {
            var hwnd = new WindowInteropHelper(window).Handle;
            if (hwnd == IntPtr.Zero)
                return;

            var useDark = IsDark ? 1 : 0;
            // 20 = DWMWA_USE_IMMERSIVE_DARK_MODE (Win 10 20H1+ / Win 11); 19 = older Win 10 builds
            if (DwmSetWindowAttribute(hwnd, 20, ref useDark, sizeof(int)) != 0)
                DwmSetWindowAttribute(hwnd, 19, ref useDark, sizeof(int));
        }
        catch
        {
            // ignore on unsupported OS builds
        }
    }

    public static void Load()
    {
        var mode = ThemeMode.System;
        try
        {
            if (File.Exists(SettingsPath))
            {
                var text = File.ReadAllText(SettingsPath).Trim();
                if (Enum.TryParse<ThemeMode>(text, true, out var parsed))
                    mode = parsed;
            }
        }
        catch { }
        Apply(mode);
    }

    public static void Save(ThemeMode mode)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(SettingsPath)!);
            File.WriteAllText(SettingsPath, mode.ToString());
        }
        catch { }
    }

    public static void WatchSystem()
    {
        SystemEvents.UserPreferenceChanged += (_, _) =>
        {
            if (Current != ThemeMode.System)
                return;

            var dispatcher = Application.Current?.Dispatcher;
            if (dispatcher == null)
                return;

            if (dispatcher.CheckAccess())
                Apply(ThemeMode.System);
            else
                dispatcher.Invoke(() => Apply(ThemeMode.System));
        };
    }

    private static string Resolve(ThemeMode mode) => mode switch
    {
        ThemeMode.Light => "Light",
        ThemeMode.Dark => "Dark",
        _ => IsSystemDark() ? "Dark" : "Light"
    };

    private static bool IsSystemDark()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(
                @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
            var value = key?.GetValue("AppsUseLightTheme");
            return value is int i && i == 0;
        }
        catch
        {
            return false;
        }
    }
}
