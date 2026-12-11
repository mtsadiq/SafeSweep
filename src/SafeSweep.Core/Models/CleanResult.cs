namespace SafeSweep.Core.Models;

public sealed class CleanResult
{
    public long FreedBytes { get; set; }
    public int DeletedCount { get; set; }
    public int SkippedCount { get; set; }
    public List<string> Errors { get; } = new();

    public double FreedGigabytes => FreedBytes / 1024d / 1024d / 1024d;

    public void Merge(CleanResult other)
    {
        FreedBytes += other.FreedBytes;
        DeletedCount += other.DeletedCount;
        SkippedCount += other.SkippedCount;
        Errors.AddRange(other.Errors);
    }
}
