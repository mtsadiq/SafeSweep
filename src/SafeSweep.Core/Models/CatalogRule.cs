namespace SafeSweep.Core.Models;

public sealed class CatalogRule
{
    public string Id { get; init; } = string.Empty;
    public string Name { get; init; } = string.Empty;
    public string Category { get; init; } = "Other";
    public CleanupTier Tier { get; init; }
    public IReadOnlyList<string> Paths { get; init; } = Array.Empty<string>();
    public CleanupAction Action { get; init; } = CleanupAction.DeleteContents;
    public string? Command { get; init; }
    public string? PreCommand { get; init; }
    public string? PostCommand { get; init; }
    public IReadOnlyList<string> ProcessesToClose { get; init; } = Array.Empty<string>();
    public bool NeedsAdmin { get; init; }
    public bool Regenerates { get; init; } = true;
    public string Impact { get; init; } = string.Empty;
    public string Why { get; init; } = string.Empty;
}
