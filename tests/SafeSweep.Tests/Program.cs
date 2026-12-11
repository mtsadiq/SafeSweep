using SafeSweep.App.ViewModels;
using SafeSweep.Core.Models;
using SafeSweep.Core.Services;

namespace SafeSweep.Tests;

internal static class Program
{
    private static int Main()
    {
        var tests = new List<(string Name, Action Run)>
        {
            ("PathGuard.IsWithin matches same/child/sibling/parent", TestIsWithin),
            ("PathGuard.IsProtected protects system roots but not cache subfolder", TestIsProtected),
            ("PathGuard.Validate enforces roots and protected paths", TestValidate),
            ("CleanupTierParser parses/keys/displays", TestTierParser),
            ("CleanupActionParser parses all actions", TestActionParser),
            ("CatalogLoader.LoadDefault loads 38 valid unique rules", TestCatalogLoadDefault),
            ("Catalog safety regressions are fixed", TestCatalogSafetyRegressions),
            ("PathExpander.ExpandVariables expands ~ and %TEMP%", TestPathExpander),
            ("ItemViewModel.FormatSize boundaries", TestFormatSize),
        };

        var passed = 0;
        var failed = 0;
        foreach (var test in tests)
        {
            try
            {
                test.Run();
                passed++;
                Console.WriteLine($"PASS  {test.Name}");
            }
            catch (Exception ex)
            {
                failed++;
                Console.WriteLine($"FAIL  {test.Name}");
                Console.WriteLine("      " + ex.Message);
            }
        }

        Console.WriteLine();
        Console.WriteLine($"{passed} passed, {failed} failed");
        return failed == 0 ? 0 : 1;
    }

    private static void TestIsWithin()
    {
        var root = @"C:\Users\Test\AppData\Local\Temp";
        Assert(PathGuard.IsWithin(root, root), "same path should be within");
        Assert(PathGuard.IsWithin(root, root + @"\sub\file.txt"), "child should be within");
        Assert(!PathGuard.IsWithin(root, @"C:\Users\Test\AppData\Local\Temp2"), "sibling prefix should not be within");
        Assert(!PathGuard.IsWithin(root, @"C:\Users\Test\AppData\Local"), "parent should not be within");
        Assert(PathGuard.IsWithin(root.ToLowerInvariant(), root.ToUpperInvariant() + @"\A.TXT"), "case-insensitive match");
        Assert(PathGuard.IsWithin(root + @"\", root + @"\child"), "trailing separator on root");
    }

    private static void TestIsProtected()
    {
        var profile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        var windows = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
        var pf = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
        var root = Path.GetPathRoot(profile) ?? @"C:\";

        Assert(PathGuard.IsProtected(root), "drive root protected");
        Assert(PathGuard.IsProtected(profile), "user profile protected");
        Assert(PathGuard.IsProtected(windows), "windows protected");
        Assert(PathGuard.IsProtected(pf), "program files protected");

        var cache = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Temp", "SafeSweepTestCache");
        Assert(!PathGuard.IsProtected(cache), "cache subfolder not protected");
    }

    private static void TestValidate()
    {
        var allowed = @"C:\Users\Test\AppData\Local\Temp";
        var inside = allowed + @"\foo\bar.txt";
        var outside = @"C:\Users\Test\AppData\Local\Other\bar.txt";
        var protectedPath = Path.GetPathRoot(allowed) ?? @"C:\";

        var ok = PathGuard.Validate(inside, new[] { allowed });
        Assert(ok.Allowed, "inside allowed root should be allowed: " + ok.Reason);

        var deniedOutside = PathGuard.Validate(outside, new[] { allowed });
        Assert(!deniedOutside.Allowed, "outside roots should be denied");

        var deniedProtected = PathGuard.Validate(protectedPath, new[] { protectedPath });
        Assert(!deniedProtected.Allowed, "protected root should be denied");
    }

    private static void TestTierParser()
    {
        Assert(CleanupTierParser.Parse("safe") == CleanupTier.Safe, "safe parses");
        Assert(CleanupTierParser.Parse("Moderate") == CleanupTier.Moderate, "moderate parses");
        Assert(CleanupTierParser.Parse("RISK") == CleanupTier.Risk, "risk parses");
        Assert(CleanupTierParser.TryParse("safe", out var t) && t == CleanupTier.Safe, "TryParse safe");
        Assert(!CleanupTierParser.TryParse("nope", out _), "TryParse invalid");

        Assert(CleanupTier.Safe.ToKey() == "safe", "safe key");
        Assert(CleanupTier.Moderate.ToKey() == "moderate", "moderate key");
        Assert(CleanupTier.Risk.ToKey() == "risk", "risk key");
        Assert(CleanupTier.Safe.ToDisplay() == "Safe", "safe display");
        Assert(CleanupTier.Moderate.ToDisplay() == "Moderate", "moderate display");
        Assert(CleanupTier.Risk.ToDisplay() == "Risk", "risk display");
    }

    private static void TestActionParser()
    {
        var cases = new Dictionary<string, CleanupAction>(StringComparer.OrdinalIgnoreCase)
        {
            ["deleteContents"] = CleanupAction.DeleteContents,
            ["deleteFiles"] = CleanupAction.DeleteFiles,
            ["deleteDir"] = CleanupAction.DeleteDir,
            ["command"] = CleanupAction.Command,
            ["recycleBin"] = CleanupAction.RecycleBin,
            ["dismCleanup"] = CleanupAction.DismCleanup,
            ["powercfg"] = CleanupAction.Powercfg,
        };

        foreach (var c in cases)
        {
            Assert(CleanupActionParser.TryParse(c.Key, out var action) && action == c.Value,
                $"action {c.Key} should parse");
        }

        Assert(!CleanupActionParser.TryParse("bogus", out _), "invalid action rejected");
    }

    private static void TestCatalogLoadDefault()
    {
        var rules = CatalogLoader.LoadDefault();
        Assert(rules.Count == 38, $"expected 38 rules, got {rules.Count}");

        var ids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var rule in rules)
        {
            Assert(!string.IsNullOrWhiteSpace(rule.Id), "rule id missing");
            Assert(ids.Add(rule.Id), $"duplicate rule id: {rule.Id}");
            Assert(Enum.IsDefined(typeof(CleanupTier), rule.Tier), $"invalid tier for {rule.Id}");
            Assert(Enum.IsDefined(typeof(CleanupAction), rule.Action), $"invalid action for {rule.Id}");
            Assert(!string.IsNullOrWhiteSpace(rule.Why), $"missing why for {rule.Id}");
        }
    }

    private static void TestCatalogSafetyRegressions()
    {
        var rules = CatalogLoader.LoadDefault();
        foreach (var rule in rules)
        {
            foreach (var p in rule.Paths)
            {
                Assert(!string.Equals(p, @"%LOCALAPPDATA%\Microsoft\WinGet", StringComparison.OrdinalIgnoreCase),
                    "WinGet root path must not be targeted");
                Assert(!string.Equals(p, @"%USERPROFILE%\.gemini\antigravity", StringComparison.OrdinalIgnoreCase),
                    "Antigravity root path must not be targeted");
            }
        }

        var winTemp = rules.FirstOrDefault(r => r.Id == "safe.temp.windows");
        Assert(winTemp != null && winTemp.NeedsAdmin, "safe.temp.windows must require admin");

        var recycle = rules.FirstOrDefault(r => r.Id == "safe.recyclebin");
        Assert(recycle != null && recycle.Action == CleanupAction.RecycleBin, "safe.recyclebin must exist with RecycleBin action");

        var winOld = rules.FirstOrDefault(r => r.Id == "risk.windowsold");
        Assert(winOld != null && winOld.Tier == CleanupTier.Risk && winOld.NeedsAdmin,
            "risk.windowsold must exist in Risk tier with NeedsAdmin");

        var (_, _) = Scanner.QueryRecycleBin();
    }

    private static void TestPathExpander()
    {
        var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        Assert(string.Equals(PathExpander.ExpandVariables("~"), home, StringComparison.OrdinalIgnoreCase),
            "~ expands to profile");
        Assert(string.Equals(PathExpander.ExpandVariables("~/foo"), Path.Combine(home, "foo"), StringComparison.OrdinalIgnoreCase),
            "~/foo expands");

        var temp = Environment.GetEnvironmentVariable("TEMP");
        if (!string.IsNullOrEmpty(temp))
        {
            var expanded = PathExpander.ExpandVariables("%TEMP%");
            Assert(string.Equals(expanded, temp, StringComparison.OrdinalIgnoreCase), "%TEMP% expands");
        }
    }

    private static void TestFormatSize()
    {
        Assert(ItemViewModel.FormatSize(0) == "0 B", "0 bytes");
        Assert(ItemViewModel.FormatSize(512) == "512 B", "bytes");
        Assert(ItemViewModel.FormatSize(1024) == "1 KB", "1 KB boundary");
        Assert(ItemViewModel.FormatSize(1536) == "2 KB", "KB rounding");
        Assert(ItemViewModel.FormatSize(1024 * 1024) == "1.0 MB", "1 MB boundary");
        Assert(ItemViewModel.FormatSize(5L * 1024 * 1024) == "5.0 MB", "MB");
        Assert(ItemViewModel.FormatSize(1024L * 1024 * 1024) == "1.00 GB", "1 GB boundary");
        Assert(ItemViewModel.FormatSize((long)(2.5 * 1024 * 1024 * 1024)) == "2.50 GB", "GB");
    }

    private static void Assert(bool condition, string message)
    {
        if (!condition)
            throw new InvalidOperationException(message);
    }
}
