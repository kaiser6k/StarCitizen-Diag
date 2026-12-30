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
