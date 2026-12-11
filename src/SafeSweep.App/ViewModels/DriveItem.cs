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
    public double UsedPercent => 100 - FreePercent;

    public string FreeText => $"{FreeGb:0.00} GB / {TotalGb:0.##} GB";
    public string DetailText => $"{FreeGb:0.0} GB free of {TotalGb:0} GB";

    public static IEnumerable<DriveItem> Load()
    {
        foreach (var drive in DriveInfo.GetDrives())
        {
            string name;
            double total, free;
            try
            {
                if (drive.DriveType != DriveType.Fixed || !drive.IsReady)
                    continue;
                total = drive.TotalSize / 1024d / 1024d / 1024d;
                free = drive.TotalFreeSpace / 1024d / 1024d / 1024d;
                name = string.IsNullOrWhiteSpace(drive.VolumeLabel)
                    ? $"Local Disk ({drive.Name.TrimEnd('\\')})"
                    : $"{drive.VolumeLabel} ({drive.Name.TrimEnd('\\')})";
            }
            catch
            {
                continue;
            }

            yield return new DriveItem(drive.Name.TrimEnd('\\'), name, Math.Round(free, 2), Math.Round(total, 2));
        }
    }
}
