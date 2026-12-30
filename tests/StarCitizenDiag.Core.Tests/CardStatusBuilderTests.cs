using StarCitizenDiag.Core;

namespace StarCitizenDiag.Core.Tests;

public class CardStatusBuilderTests
{
    [Fact]
    public void Game_log_oom_is_issue_found()
    {
        var analysis = GameLogAnalyzer.AnalyzeLines("Game.log", ["Is out of system memory: YES"]);
        var card = CardStatusBuilder.GameLog(analysis);
        Assert.Equal(TrafficLight.Issue, card.Light);
        Assert.Equal("Issue Found", card.Label);
        Assert.Contains("Out of system memory", card.Headline);
    }

    [Fact]
    public void Missing_pagefile_is_issue_found()
    {
        var memory = DiagnosticRules.ApplyMemoryRules(new MemoryInfo { TotalRamGB = 16, PagefileTotalMB = 0 });
        var card = CardStatusBuilder.Memory(memory);
        Assert.Equal(TrafficLight.Issue, card.Light);
    }

    [Fact]
    public void Game_log_card_shows_last_updated_timestamp()
    {
        var analysis = GameLogAnalyzer.AnalyzeLines(
            @"F:\RSI\StarCitizen\LIVE\Game.log",
            ["<2026-12-30T14:13:08.123Z> [Notice] <SystemQuit> reason=User closed the application, exitCode=0"],
            new DateTime(2026, 12, 30, 14, 13, 0));
        var card = CardStatusBuilder.GameLog(analysis);
        Assert.Equal(TrafficLight.Good, card.Light);
        Assert.Contains("Log last updated: Dec 30, 2026 2:13 PM", card.Body);
        Assert.Contains("Launching Star Citizen writes a fresh Game.log.", card.Body);
    }

    [Fact]
    public void Recommended_ssd_pagefile_makes_low_ram_card_green()
    {
        var memory = DiagnosticRules.ApplyMemoryRules(new MemoryInfo
        {
            TotalRamGB = 23.3,
            Pagefiles = [new PagefileEntry { Name = @"C:\pagefile.sys", AllocatedMB = 16384 }],
            PagefileTotalMB = 16384,
            PagefileInitialMB = 16384,
            PagefileMaximumMB = 32768,
            PagefileMediaType = "SSD",
            PagefileMode = "Custom: C:\\pagefile.sys initial 16384 MB / max 32768 MB"
        });
        var card = CardStatusBuilder.Memory(memory);
        Assert.Equal(TrafficLight.Good, card.Light);
        Assert.Equal("Looks Good", card.Label);
        Assert.Equal("Memory & pagefile look good (recommended SSD pagefile active)", card.Headline);
        Assert.Contains("Total RAM: 23.3 GB", card.Body);
        Assert.DoesNotContain("Total RAM: 23.3 GB (Low)", card.Body);
    }

    [Fact]
    public void System_managed_ssd_pagefile_with_16gb_allocated_is_green()
    {
        var memory = DiagnosticRules.ApplyMemoryRules(new MemoryInfo
        {
            TotalRamGB = 23.3,
            Pagefiles = [new PagefileEntry { Name = @"C:\pagefile.sys", AllocatedMB = 16384 }],
            PagefileTotalMB = 16384,
            PagefileMediaType = "SSD",
            PagefileMode = "System managed (automatic)"
        });
        var card = CardStatusBuilder.Memory(memory);
        Assert.Equal(TrafficLight.Good, card.Light);
        Assert.Contains("recommended SSD pagefile active", card.Headline);
    }

    [Fact]
    public void Low_ram_with_small_pagefile_stays_warning()
    {
        var memory = DiagnosticRules.ApplyMemoryRules(new MemoryInfo
        {
            TotalRamGB = 23.3,
            Pagefiles = [new PagefileEntry { Name = @"C:\pagefile.sys", AllocatedMB = 4096 }],
            PagefileTotalMB = 4096,
            PagefileInitialMB = 4096,
            PagefileMaximumMB = 4096,
            PagefileMediaType = "SSD",
            PagefileMode = "Custom"
        });
        var card = CardStatusBuilder.Memory(memory);
        Assert.Equal(TrafficLight.Warning, card.Light);
        Assert.Equal("Warning", card.Label);
    }

    [Fact]
    public void Low_ram_with_hdd_pagefile_stays_warning()
    {
        var memory = DiagnosticRules.ApplyMemoryRules(new MemoryInfo
        {
            TotalRamGB = 23.3,
            Pagefiles = [new PagefileEntry { Name = @"D:\pagefile.sys", AllocatedMB = 16384 }],
            PagefileTotalMB = 16384,
            PagefileInitialMB = 16384,
            PagefileMaximumMB = 32768,
            PagefileMediaType = "HDD",
            PagefileMode = "Custom"
        });
        var card = CardStatusBuilder.Memory(memory);
        Assert.Equal(TrafficLight.Warning, card.Light);
    }

    [Fact]
    public void Under_12gb_ram_is_issue_found()
    {
        var memory = DiagnosticRules.ApplyMemoryRules(new MemoryInfo
        {
            TotalRamGB = 8,
            Pagefiles = [new PagefileEntry { Name = @"C:\pagefile.sys", AllocatedMB = 16384 }],
            PagefileTotalMB = 16384,
            PagefileInitialMB = 16384,
            PagefileMaximumMB = 32768,
            PagefileMediaType = "SSD",
            PagefileMode = "Custom"
        });
        var card = CardStatusBuilder.Memory(memory);
        Assert.Equal(TrafficLight.Issue, card.Light);
        Assert.Contains("12 GB RAM", card.Headline);
    }

    [Fact]
    public void Hdd_storage_is_issue_found()
    {
        var disk = DiagnosticRules.ApplyDiskRules(new DiskInfo { DriveLetter = "C", MediaType = "HDD", FreeGB = 100, SizeGB = 500 });
        var card = CardStatusBuilder.Storage(disk);
        Assert.Equal(TrafficLight.Issue, card.Light);
        Assert.Contains("HDD", card.Headline);
    }

    [Fact]
    public void Missing_vc_redist_is_issue_found()
    {
        var card = CardStatusBuilder.WindowsVc(
            new WindowsInfo { Caption = "Windows 11", Build = "26100" },
            new VcRedistInfo { Installed = false, Status = "Missing" });
        Assert.Equal(TrafficLight.Issue, card.Light);
    }
}
