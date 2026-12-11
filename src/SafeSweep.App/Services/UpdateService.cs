using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Reflection;
using System.Text.Json;

namespace SafeSweep.App.Services;

public sealed class UpdateInfo
{
    public string CurrentVersion { get; init; } = string.Empty;
    public string LatestVersion { get; init; } = string.Empty;
    public string TagName { get; init; } = string.Empty;
    public string ReleaseUrl { get; init; } = string.Empty;
    public string DownloadUrl { get; init; } = string.Empty;
    public string AssetName { get; init; } = string.Empty;
}

public static class UpdateService
{
    private const string RepoOwner = "mtsadiq";
    private const string RepoName = "SafeSweep";
    private const string LatestReleaseApi = "https://api.github.com/repos/mtsadiq/SafeSweep/releases/latest";

    public static string GetCurrentVersion()
    {
        var asm = Assembly.GetEntryAssembly() ?? Assembly.GetExecutingAssembly();
        var info = asm.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion;
        if (!string.IsNullOrWhiteSpace(info))
            return info.Split('+')[0].Trim();
        var v = asm.GetName().Version;
        return v == null ? "0.0.0" : $"{v.Major}.{v.Minor}.{v.Build}";
    }

    public static async Task<UpdateInfo?> CheckForUpdateAsync(CancellationToken cancellationToken = default)
    {
        using var http = new HttpClient();
        http.DefaultRequestHeaders.UserAgent.Add(new ProductInfoHeaderValue("SafeSweep", GetCurrentVersion()));
        http.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/vnd.github+json"));

        using var response = await http.GetAsync(LatestReleaseApi, cancellationToken);
        response.EnsureSuccessStatusCode();
        await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
        using var doc = await JsonDocument.ParseAsync(stream, cancellationToken: cancellationToken);
        var root = doc.RootElement;

        var tag = root.TryGetProperty("tag_name", out var tagEl) ? tagEl.GetString() ?? string.Empty : string.Empty;
        var html = root.TryGetProperty("html_url", out var htmlEl) ? htmlEl.GetString() ?? string.Empty : string.Empty;
        var latest = NormalizeVersion(tag);
        var current = NormalizeVersion(GetCurrentVersion());

        if (!TryParseVersion(latest, out var latestV) || !TryParseVersion(current, out var currentV))
            return null;
        if (latestV <= currentV)
            return null;

        string downloadUrl = string.Empty;
        string assetName = string.Empty;
        if (root.TryGetProperty("assets", out var assets) && assets.ValueKind == JsonValueKind.Array)
        {
            bool installed = IsInstalledViaSetup();
            string? setupUrl = null; string? setupName = null;
            string? zipUrl = null; string? zipName = null;
            string? exeUrl = null; string? exeName = null;

            foreach (var asset in assets.EnumerateArray())
            {
                var name = asset.TryGetProperty("name", out var n) ? n.GetString() ?? string.Empty : string.Empty;
                var url = asset.TryGetProperty("browser_download_url", out var u) ? u.GetString() ?? string.Empty : string.Empty;
                if (string.IsNullOrEmpty(name) || string.IsNullOrEmpty(url))
                    continue;

                if (name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) && name.Contains("Setup", StringComparison.OrdinalIgnoreCase))
                { setupUrl = url; setupName = name; }
                else if (name.EndsWith(".zip", StringComparison.OrdinalIgnoreCase) && name.Contains("win", StringComparison.OrdinalIgnoreCase))
                { zipUrl = url; zipName = name; }
                else if (name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
                { exeUrl = url; exeName = name; }
            }

            if (installed && setupUrl != null) { downloadUrl = setupUrl; assetName = setupName!; }
            else if (zipUrl != null) { downloadUrl = zipUrl; assetName = zipName!; }
            else if (setupUrl != null) { downloadUrl = setupUrl; assetName = setupName!; }
            else if (exeUrl != null) { downloadUrl = exeUrl; assetName = exeName!; }
        }

        return new UpdateInfo
        {
            CurrentVersion = current,
            LatestVersion = latest,
            TagName = tag,
            ReleaseUrl = string.IsNullOrEmpty(html) ? $"https://github.com/{RepoOwner}/{RepoName}/releases/latest" : html,
            DownloadUrl = downloadUrl,
            AssetName = assetName
        };
    }

    private static bool IsInstalledViaSetup()
    {
        var path = Environment.ProcessPath ?? string.Empty;
        var dir = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(dir) && File.Exists(Path.Combine(dir, "unins000.exe")))
            return true;

        var pf = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
        var pf86 = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86);
        var localPrograms = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "Programs");

        return (!string.IsNullOrEmpty(pf) && path.StartsWith(pf, StringComparison.OrdinalIgnoreCase))
            || (!string.IsNullOrEmpty(pf86) && path.StartsWith(pf86, StringComparison.OrdinalIgnoreCase))
            || (!string.IsNullOrEmpty(localPrograms) && path.StartsWith(localPrograms, StringComparison.OrdinalIgnoreCase));
    }

    public static async Task<string> DownloadUpdateAsync(UpdateInfo update, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(update.DownloadUrl))
            throw new InvalidOperationException("No downloadable update asset was found.");

        var updatesDir = Path.Combine(Path.GetTempPath(), "SafeSweepUpdates");
        Directory.CreateDirectory(updatesDir);
        var downloadPath = Path.Combine(updatesDir, string.IsNullOrWhiteSpace(update.AssetName) ? "SafeSweep-update.bin" : update.AssetName);

        using var http = new HttpClient();
        http.DefaultRequestHeaders.UserAgent.Add(new ProductInfoHeaderValue("SafeSweep", GetCurrentVersion()));
        using var response = await http.GetAsync(update.DownloadUrl, cancellationToken);
        response.EnsureSuccessStatusCode();
        await using (var fs = new FileStream(downloadPath, FileMode.Create, FileAccess.Write, FileShare.None))
        {
            await response.Content.CopyToAsync(fs, cancellationToken);
        }

        if (downloadPath.EndsWith(".zip", StringComparison.OrdinalIgnoreCase))
        {
            var extractDir = Path.Combine(updatesDir, "extracted_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(extractDir);
            ZipFile.ExtractToDirectory(downloadPath, extractDir);
            var exe = Directory.GetFiles(extractDir, "SafeSweep*.exe", SearchOption.AllDirectories).FirstOrDefault()
                      ?? Directory.GetFiles(extractDir, "*.exe", SearchOption.AllDirectories).FirstOrDefault();
            if (string.IsNullOrEmpty(exe))
                throw new InvalidOperationException("Update zip did not contain an exe.");
            return exe;
        }

        return downloadPath;
    }

    public static void LaunchUpdaterAndExit(string newFilePath)
    {
        var currentExe = Environment.ProcessPath ?? Process.GetCurrentProcess().MainModule?.FileName;
        if (string.IsNullOrWhiteSpace(currentExe))
            throw new InvalidOperationException("Could not locate the current executable.");

        // If we downloaded a Setup installer, run it and let the user complete install.
        if (newFilePath.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)
            && Path.GetFileName(newFilePath).Contains("Setup", StringComparison.OrdinalIgnoreCase))
        {
            Process.Start(new ProcessStartInfo
            {
                FileName = newFilePath,
                UseShellExecute = true
            });
            return;
        }

        var currentPid = Environment.ProcessId;
        var scriptPath = Path.Combine(Path.GetTempPath(), "SafeSweepUpdates", "apply-update.cmd");
        Directory.CreateDirectory(Path.GetDirectoryName(scriptPath)!);

        // Wait for current process to exit, replace exe, relaunch.
        var script = $@"@echo off
setlocal
set ""TARGET={currentExe}""
set ""SOURCE={newFilePath}""
:waitloop
tasklist /FI ""PID eq {currentPid}"" | find ""{currentPid}"" >nul
if not errorlevel 1 (
  timeout /t 1 /nobreak >nul
  goto waitloop
)
move /Y ""%TARGET%"" ""%TARGET%.old"" >nul 2>nul
copy /Y ""%SOURCE%"" ""%TARGET%"" >nul
if errorlevel 1 (
  echo Update failed. Could not replace %TARGET%.
  echo If SafeSweep is installed in Program Files, run the Setup installer from the latest release.
  pause
  exit /b 1
)
start """" ""%TARGET%""
del ""%TARGET%.old"" >nul 2>nul
";
        File.WriteAllText(scriptPath, script);

        Process.Start(new ProcessStartInfo
        {
            FileName = scriptPath,
            UseShellExecute = true,
            CreateNoWindow = true,
            WindowStyle = ProcessWindowStyle.Hidden
        });
    }

    private static string NormalizeVersion(string? value)
    {
        var v = (value ?? string.Empty).Trim();
        if (v.StartsWith("v", StringComparison.OrdinalIgnoreCase))
            v = v.Substring(1);
        var plus = v.IndexOf('+');
        if (plus >= 0) v = v.Substring(0, plus);
        return v;
    }

    private static bool TryParseVersion(string value, out Version version)
    {
        // Allow "0.1.0" or "0.1"
        if (Version.TryParse(value, out var parsed) && parsed != null)
        {
            version = parsed;
            return true;
        }

        version = new Version(0, 0, 0, 0);
        return false;
    }
}
