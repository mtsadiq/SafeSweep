namespace SafeSweep.Core.Models;

public enum CleanupTier
{
    Safe,
    Moderate,
    Risk
}

public static class CleanupTierParser
{
    public static CleanupTier Parse(string? value)
    {
        if (TryParse(value, out var tier))
            return tier;
        throw new ArgumentException($"Unknown cleanup tier '{value}'.", nameof(value));
    }

    public static bool TryParse(string? value, out CleanupTier tier)
    {
        switch ((value ?? string.Empty).Trim().ToLowerInvariant())
        {
            case "safe":
                tier = CleanupTier.Safe;
                return true;
            case "moderate":
                tier = CleanupTier.Moderate;
                return true;
            case "risk":
                tier = CleanupTier.Risk;
                return true;
            default:
                tier = CleanupTier.Safe;
                return false;
        }
    }

    public static string ToKey(this CleanupTier tier) => tier switch
    {
        CleanupTier.Safe => "safe",
        CleanupTier.Moderate => "moderate",
        _ => "risk"
    };

    public static string ToDisplay(this CleanupTier tier) => tier switch
    {
        CleanupTier.Safe => "Safe",
        CleanupTier.Moderate => "Moderate",
        _ => "Risk"
    };
}
