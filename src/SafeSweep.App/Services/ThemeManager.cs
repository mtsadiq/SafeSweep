using System.IO;
using System.Windows;
using System.Windows.Media;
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

    public static void Apply(ThemeMode mode)
    {
        Current = mode;
        var effective = Resolve(mode);
        var dictionary = new ResourceDictionary
        {
            Source = new Uri($"Themes/{effective}.xaml", UriKind.Relative)
        };

        var merged = Application.Current.Resources.MergedDictionaries;
        if (merged.Count == 0)
            merged.Add(dictionary);
        else
            merged[0] = dictionary;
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
            if (Current == ThemeMode.System)
                Apply(ThemeMode.System);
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
