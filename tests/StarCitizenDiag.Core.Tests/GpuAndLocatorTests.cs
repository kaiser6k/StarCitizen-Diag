using StarCitizenDiag.Core;

namespace StarCitizenDiag.Core.Tests;

public class GpuAndLocatorTests
{
    [Theory]
    [InlineData("NVIDIA GeForce RTX 4070", "NVIDIA", "Discrete")]
    [InlineData("AMD Radeon RX 7800 XT", "AMD", "Discrete")]
    [InlineData("AMD Radeon(TM) Graphics", "AMD", "Integrated")]
    [InlineData("Intel Arc A770", "Intel", "Discrete")]
    [InlineData("Intel Arc Graphics", "Intel", "Integrated")]
    [InlineData("Intel(R) Iris(R) Xe Graphics", "Intel", "Integrated")]
    [InlineData("Microsoft Basic Display Adapter", "Unknown", "Virtual")]
    public void Classifies_vendor_and_kind(string name, string vendor, string kind)
    {
        Assert.Equal(vendor, GpuClassifier.DetectVendor(name));
        Assert.Equal(kind, GpuClassifier.DetectKind(name, vendor == "Unknown" ? GpuClassifier.DetectVendor(name) : vendor));
    }

    [Fact]
    public void Virtual_adapters_are_detected()
    {
        Assert.True(GpuClassifier.IsVirtualAdapter("Parsec Virtual Display Adapter"));
        Assert.False(GpuClassifier.IsVirtualAdapter("NVIDIA GeForce RTX 3080"));
    }

    [Fact]
    public void Candidate_game_logs_include_all_channels_and_crash_folder()
    {
        var paths = GameLogLocator.CandidatePaths(["C", "D"], @"C:\Users\TestUser\AppData\Local");
        Assert.Contains(@"C:\Program Files\Roberts Space Industries\StarCitizen\LIVE\Game.log", paths);
        Assert.Contains(@"C:\Program Files\Roberts Space Industries\StarCitizen\PTU\Game.log", paths);
        Assert.Contains(@"C:\Program Files\Roberts Space Industries\StarCitizen\EPTU\Game.log", paths);
        Assert.Contains(@"C:\Program Files\Roberts Space Industries\StarCitizen\TECH-PREVIEW\Game.log", paths);
        Assert.Contains(@"C:\Program Files\Roberts Space Industries\StarCitizen\HOTFIX\Game.log", paths);
        Assert.Contains(@"D:\Program Files\Roberts Space Industries\StarCitizen\LIVE\Game.log", paths);
        Assert.Contains(paths, p => p.Replace('/', '\\').EndsWith(@"Star Citizen\crashes\game.log", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void PickNewestExisting_prefers_latest_write()
    {
        var times = new Dictionary<string, DateTime>
        {
            [@"C:\a\Game.log"] = new DateTime(2026, 1, 1),
            [@"C:\b\Game.log"] = new DateTime(2026, 6, 1)
        };
        var picked = GameLogLocator.PickNewestExisting(
            times.Keys,
            times.ContainsKey,
            p => times[p]);
        Assert.Equal(@"C:\b\Game.log", picked);
    }

    [Fact]
    public void Shader_cache_selector_keeps_crashes_and_user()
    {
        var selected = ShaderCacheSelector.SelectTargets(
        [
            "crashes",
            "USER",
            "starcitizen_(sc-alpha-4.0)",
            "shaders",
            "notes"
        ]);
        Assert.Equal(2, selected.Count);
        Assert.Contains("starcitizen_(sc-alpha-4.0)", selected);
        Assert.Contains("shaders", selected);
        Assert.DoesNotContain("USER", selected);
        Assert.DoesNotContain("crashes", selected);
    }

    [Fact]
    public void Pnp_error_text_covers_common_codes()
    {
        Assert.Equal("drivers are not installed", PnpErrorText.Describe(28));
        Assert.Equal("device problem", PnpErrorText.Describe(999));
    }
}
