using StarCitizenDiag.Core;

namespace StarCitizenDiag.Core.Tests;

public class DiagnosticRulesTests
{
    [Theory]
    [InlineData(0, "Unknown")]
    [InlineData(16, "Low")]
    [InlineData(30.9, "Low")]
    [InlineData(31, "OK")]
    [InlineData(31.8, "OK")]
    [InlineData(32, "OK")]
    [InlineData(64, "OK")]
    public void Ram_threshold_treats_31gb_as_ok(double gb, string expected)
        => Assert.Equal(expected, DiagnosticRules.EvaluateRam(gb));

    [Fact]
    public void Missing_pagefile_is_none()
        => Assert.Equal("None", DiagnosticRules.EvaluatePagefile(16, 0, 0));

    [Fact]
    public void Small_pagefile_under_32gb_ram_is_flagged()
        => Assert.Equal("Small", DiagnosticRules.EvaluatePagefile(16, 1, 8192));

    [Fact]
    public void Pagefile_at_least_16gb_is_ok_when_ram_is_low()
        => Assert.Equal("OK", DiagnosticRules.EvaluatePagefile(16, 1, 16000));

    [Fact]
    public void Small_pagefile_is_ok_when_ram_is_32gb_or_more()
        => Assert.Equal("OK", DiagnosticRules.EvaluatePagefile(32, 1, 2048));

    [Theory]
    [InlineData(-1, "Unknown")]
    [InlineData(0, "Low")]
    [InlineData(19.9, "Low")]
    [InlineData(20, "OK")]
    [InlineData(100, "OK")]
    public void Free_space_below_20gb_is_low(double free, string expected)
        => Assert.Equal(expected, DiagnosticRules.EvaluateFreeSpace(free));

    [Theory]
    [InlineData("HDD", "Critical")]
    [InlineData("hdd", "Critical")]
    [InlineData("SSD", "OK")]
    [InlineData("SCM", "OK")]
    [InlineData("Unspecified", "Unknown")]
    [InlineData(null, "Unknown")]
    public void Hdd_is_critical_ssd_is_ok(string? media, string expected)
        => Assert.Equal(expected, DiagnosticRules.EvaluateMedia(media));

    [Theory]
    [InlineData(-1, "Unknown")]
    [InlineData(0, "OK")]
    [InlineData(90, "OK")]
    [InlineData(91, "Old")]
    [InlineData(120, "Old")]
    [InlineData(121, "Outdated")]
    [InlineData(400, "Outdated")]
    public void Gpu_driver_age_thresholds(int days, string expected)
        => Assert.Equal(expected, DiagnosticRules.EvaluateGpuAge(days));

    [Fact]
    public void ApplyMemoryRules_adds_pagefile_recommendation()
    {
        var result = DiagnosticRules.ApplyMemoryRules(new MemoryInfo
        {
            TotalRamGB = 16,
            Pagefiles = [new PagefileEntry { Name = @"C:\pagefile.sys", AllocatedMB = 4096 }],
            PagefileTotalMB = 4096,
            PagefileMode = "Custom"
        });

        Assert.Equal("Low", result.RamStatus);
        Assert.Equal("Small", result.PagefileStatus);
        Assert.Contains(result.Notes, n => n.Contains("16-32 GB", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void ApplyDiskRules_flags_hdd_and_low_space()
    {
        var result = DiagnosticRules.ApplyDiskRules(new DiskInfo
        {
            DriveLetter = "D",
            MediaType = "HDD",
            FreeGB = 8,
            SizeGB = 1000
        });

        Assert.Equal("Critical", result.MediaStatus);
        Assert.Equal("Low", result.FreeStatus);
        Assert.Contains(result.Notes, n => n.Contains("HDD", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void ApplyGpuRules_marks_old_and_outdated()
    {
        var now = new DateTime(2026, 12, 30);
        var old = DiagnosticRules.ApplyGpuRules(new GpuInfo { DriverDate = now.AddDays(-100) }, now);
        var outdated = DiagnosticRules.ApplyGpuRules(new GpuInfo { DriverDate = now.AddDays(-150) }, now);
        var ok = DiagnosticRules.ApplyGpuRules(new GpuInfo { DriverDate = now.AddDays(-10) }, now);

        Assert.Equal("Old", old.Status);
        Assert.Equal("Outdated", outdated.Status);
        Assert.Equal("OK", ok.Status);
    }

    [Fact]
    public void Traffic_labels_are_plain_english()
    {
        Assert.Equal("Looks Good", DiagnosticRules.TrafficLabel(TrafficLight.Good));
        Assert.Equal("Warning", DiagnosticRules.TrafficLabel(TrafficLight.Warning));
        Assert.Equal("Issue Found", DiagnosticRules.TrafficLabel(TrafficLight.Issue));
    }
}
