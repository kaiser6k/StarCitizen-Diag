using StarCitizenDiag.Core;

namespace StarCitizenDiag.Core.Tests;

public class PagefileAdvisorTests
{
    [Theory]
    [InlineData(16.0, 16384, 32768)]
    [InlineData(15.9, 16384, 32768)]
    [InlineData(19.9, 16384, 32768)]
    [InlineData(20.0, 16384, 32768)]
    [InlineData(23.3, 16384, 32768)]
    [InlineData(24.0, 16384, 32768)]
    [InlineData(30.9, 16384, 32768)]
    [InlineData(31.8, 8192, 16384)]
    [InlineData(32.0, 8192, 16384)]
    [InlineData(48.0, 8192, 16384)]
    [InlineData(63.0, 8192, 16384)]
    public void Ram_tiers_pick_the_documented_initial_and_maximum_sizes(double ram, int initial, int maximum)
    {
        var sizes = PagefileAdvisor.SizesForRam(ram);
        Assert.False(sizes.SystemManaged);
        Assert.Equal(initial, sizes.InitialMB);
        Assert.Equal(maximum, sizes.MaximumMB);
    }

    [Theory]
    [InlineData(63.8)]
    [InlineData(64.0)]
    [InlineData(128.0)]
    public void Sixty_four_gb_and_up_recommends_windows_automatic(double ram)
    {
        var sizes = PagefileAdvisor.SizesForRam(ram);
        Assert.True(sizes.SystemManaged);

        var rec = PagefileAdvisor.Recommend(ram, [Ssd("C", 200)], "C");
        Assert.True(rec.UseSystemManaged);
        Assert.True(rec.CanApply);
        Assert.Contains("Windows System Managed (Automatic)", rec.DisplayText);
        Assert.Contains(ram.ToString("0.0"), rec.DisplayText);
    }

    [Fact]
    public void Display_text_includes_detected_ram_and_chosen_ssd()
    {
        var rec = PagefileAdvisor.Recommend(23.3, [Ssd("C", 120), Hdd("D", 400)], "D");
        Assert.True(rec.CanApply);
        Assert.Equal("C", rec.TargetDriveLetter);
        Assert.Equal("Recommended for your 23.3 GB RAM: 16 GB – 32 GB on C: (SSD)", rec.DisplayText);
    }

    [Fact]
    public void Prefers_c_when_c_is_an_ssd_with_enough_headroom()
    {
        var pick = PagefileAdvisor.PickSsd(
            [Ssd("C", 80), Ssd("D", 200)],
            starCitizenDriveLetter: "D",
            requiredFreeGB: 52);
        Assert.NotNull(pick);
        Assert.Equal("C", pick!.Letter);
    }

    [Fact]
    public void Uses_star_citizen_ssd_when_c_is_a_hard_drive()
    {
        var rec = PagefileAdvisor.Recommend(
            16,
            [Hdd("C", 200), Ssd("E", 90)],
            starCitizenDriveLetter: "E");
        Assert.True(rec.CanApply);
        Assert.Equal("E", rec.TargetDriveLetter);
        Assert.Contains("on E: (SSD)", rec.DisplayText);
    }

    [Fact]
    public void Uses_star_citizen_ssd_when_c_ssd_does_not_have_enough_free_space()
    {
        var rec = PagefileAdvisor.Recommend(
            16,
            [Ssd("C", 40), Ssd("D", 80)],
            starCitizenDriveLetter: "D");
        Assert.True(rec.CanApply);
        Assert.Equal("D", rec.TargetDriveLetter);
    }

    [Fact]
    public void Blocks_apply_when_no_ssd_has_max_plus_20_gb_free()
    {
        var rec = PagefileAdvisor.Recommend(
            16,
            [Ssd("C", 40), Hdd("D", 500)],
            starCitizenDriveLetter: "C");
        Assert.False(rec.CanApply);
        Assert.Null(rec.TargetDriveLetter);
        Assert.Contains("enough free space", rec.BlockReason, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("52", rec.BlockReason);
        Assert.Contains("C:", rec.BlockReason);
    }

    [Fact]
    public void Blocks_apply_when_the_pc_has_no_ssd()
    {
        var rec = PagefileAdvisor.Recommend(16, [Hdd("C", 200)], "C");
        Assert.False(rec.CanApply);
        Assert.Contains("No SSD", rec.BlockReason);
        Assert.Contains("hard drive", rec.BlockReason, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Thirty_two_gb_tier_needs_16_plus_20_gb_free()
    {
        var rec = PagefileAdvisor.Recommend(32, [Ssd("C", 35)], "C");
        Assert.False(rec.CanApply);
        Assert.Equal(36, rec.RequiredFreeGB);

        var ok = PagefileAdvisor.Recommend(32, [Ssd("C", 36)], "C");
        Assert.True(ok.CanApply);
        Assert.Equal(8192, ok.InitialMB);
        Assert.Equal(16384, ok.MaximumMB);
    }

    private static PagefileDriveCandidate Ssd(string letter, double freeGb) => new()
    {
        Letter = letter,
        MediaType = "SSD",
        FreeGB = freeGb,
        SizeGB = 500
    };

    private static PagefileDriveCandidate Hdd(string letter, double freeGb) => new()
    {
        Letter = letter,
        MediaType = "HDD",
        FreeGB = freeGb,
        SizeGB = 1000
    };
}
