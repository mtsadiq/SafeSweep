namespace SafeSweep.Core.Models;

public sealed class ScanResult
{
    public string RuleId { get; init; } = string.Empty;
    public long Bytes { get; init; }
    public bool Exists { get; init; }
    public IReadOnlyList<string> ResolvedPaths { get; init; } = Array.Empty<string>();

    public double Gigabytes => Bytes / 1024d / 1024d / 1024d;
}
