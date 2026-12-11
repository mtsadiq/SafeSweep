using System.IO;

namespace SafeSweep.App.ViewModels;

public sealed class DriveItem : ObservableObject
{
    public DriveItem(string root, string displayName, double freeGb, double totalGb)
    {
        Root = root;
        DisplayName = displayName;
        FreeGb = freeGb;
        TotalGb = totalGb;
    }

    public string Root { get; }
    public string DisplayName { get; }
    public double FreeGb { get; }
    public double TotalGb { get; }

    public double FreePercent => TotalGb <= 0 ? 0 : Math.Round(FreeGb / TotalGb * 100);
    public double UsedPercent => TotalGb <= 0 ? 0 : Math.Clamp(100 - FreePercent, 0, 100);
    public string UsedPercentText => $"{UsedPercent:0}% used";

    public string MeterLevel => UsedPercent > 93 ? "crit" : UsedPercent >= 85 ? "warn" : "ok";

    public string FreeText => $"{FreeGb:0.0} GB free of {TotalGb:0} GB";
    public string DetailText => $"{FreeGb:0.0} GB free of {TotalGb:0} GB";

    public static IEnumerable<DriveItem> Load()
    {
        var systemRoot = (Environment.GetEnvironmentVariable("SystemDrive") ?? "C:").TrimEnd('\\');
        var list = new List<DriveItem>();

        foreach (var drive in DriveInfo.GetDrives())
        {
            string name;
            double total, free;
            try
            {
                if (drive.DriveType != DriveType.Fixed || !drive.IsReady)
                    continue;
                if (string.Equals(drive.VolumeLabel, "Google Drive", StringComparison.OrdinalIgnoreCase))
                    continue;

                total = drive.TotalSize / 1024d / 1024d / 1024d;
                free = drive.TotalFreeSpace / 1024d / 1024d / 1024d;
                var root = drive.Name.TrimEnd('\\');
                name = string.IsNullOrWhiteSpace(drive.VolumeLabel)
                    ? $"Local Disk ({root})"
                    : $"{drive.VolumeLabel} ({root})";

                list.Add(new DriveItem(root, name, Math.Round(free, 2), Math.Round(total, 2)));
            }
            catch
            {
                continue;
            }
        }

        return list
            .OrderByDescending(d => string.Equals(d.Root, systemRoot, StringComparison.OrdinalIgnoreCase))
            .ThenBy(d => d.Root, StringComparer.OrdinalIgnoreCase);
    }
}
