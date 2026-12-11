using System.Reflection;
using System.Text;
using System.Text.Json;
using SafeSweep.Core.Models;

namespace SafeSweep.Core.Services;

public static class CatalogLoader
{
    private const string ResourceName = "safe-sweep.catalog.json";

    public static IReadOnlyList<CatalogRule> LoadDefault()
    {
        var assembly = typeof(CatalogLoader).GetTypeInfo().Assembly;
        using var stream = assembly.GetManifestResourceStream(ResourceName)
            ?? throw new InvalidOperationException(
                $"Embedded catalog '{ResourceName}' not found. Available: " +
                string.Join(", ", assembly.GetManifestResourceNames()));
        return Load(stream);
    }

    public static IReadOnlyList<CatalogRule> LoadFromFile(string path)
    {
        using var stream = File.OpenRead(path);
        return Load(stream);
    }

    public static IReadOnlyList<CatalogRule> LoadFromJson(string json)
    {
        using var stream = new MemoryStream(Encoding.UTF8.GetBytes(json));
        return Load(stream);
    }

    public static IReadOnlyList<CatalogRule> Load(Stream stream)
    {
        using var document = JsonDocument.Parse(stream);
        if (!document.RootElement.TryGetProperty("rules", out var rulesElement)
            || rulesElement.ValueKind != JsonValueKind.Array)
        {
            throw new InvalidDataException("Catalog JSON must contain a 'rules' array.");
        }

        var rules = new List<CatalogRule>();
        foreach (var element in rulesElement.EnumerateArray())
            rules.Add(Map(element));
        return rules;
    }

    private static CatalogRule Map(JsonElement element)
    {
        return new CatalogRule
        {
            Id = GetString(element, "id") ?? throw new InvalidDataException("Rule missing 'id'."),
            Name = GetString(element, "name") ?? string.Empty,
            Category = GetString(element, "category") ?? "Other",
            Tier = CleanupTierParser.Parse(GetString(element, "tier")),
            Paths = GetStringArray(element, "paths"),
            Action = CleanupActionParser.Parse(GetString(element, "action")),
            Command = GetString(element, "command"),
            PreCommand = GetString(element, "preCommand"),
            PostCommand = GetString(element, "postCommand"),
            ProcessesToClose = GetStringArray(element, "processesToClose"),
            NeedsAdmin = GetBool(element, "needsAdmin"),
            Regenerates = element.TryGetProperty("regenerates", out var reg) && reg.ValueKind == JsonValueKind.True,
            Impact = GetString(element, "impact") ?? string.Empty,
            Why = GetString(element, "why") ?? string.Empty
        };
    }

    private static string? GetString(JsonElement element, string name)
        => element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;

    private static bool GetBool(JsonElement element, string name)
        => element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.True;

    private static IReadOnlyList<string> GetStringArray(JsonElement element, string name)
    {
        if (!element.TryGetProperty(name, out var value) || value.ValueKind != JsonValueKind.Array)
            return Array.Empty<string>();

        var list = new List<string>();
        foreach (var item in value.EnumerateArray())
        {
            if (item.ValueKind == JsonValueKind.String)
            {
                var s = item.GetString();
                if (!string.IsNullOrWhiteSpace(s))
                    list.Add(s);
            }
        }
        return list;
    }
}
