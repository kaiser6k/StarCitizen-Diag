using StarCitizenDiag.Core;

namespace StarCitizenDiag.Core.Tests;

public class BugReportBuilderTests
{
    private static readonly PrivacyContext Privacy = new()
    {
        UserProfile = @"C:\Users\TestUser",
        UserName = "TestUser",
        ComputerName = "TEST-PC"
    };

    [Fact]
    public void Report_redacts_username_profile_path_and_pc_name()
    {
        var scan = SampleScan();
        var lines = new[]
        {
            @"C:\Users\TestUser\AppData\Local\Star Citizen\Game.log",
            "User TestUser launched the game on TEST-PC"
        };

        var report = BugReportBuilder.Build(scan, Privacy, includeGameLogSnippet: true, lines);

        Assert.Contains("App version: 5.0", report);
        Assert.Contains("Scan card statuses:", report);
        Assert.Contains("<user>", report);
        Assert.Contains("<pc>", report);
        Assert.DoesNotContain("TestUser", report);
        Assert.DoesNotContain("TEST-PC", report);
        Assert.Contains(@"C:\Users\<user>", report);
    }

    [Fact]
    public void Game_log_snippet_is_included_when_checked()
    {
        var scan = SampleScan();
        var lines = Enumerable.Range(1, 40)
            .Select(i => i == 40
                ? "Fatal Error for TestUser on TEST-PC"
                : $"normal line {i}")
            .ToArray();

        var report = BugReportBuilder.Build(scan, Privacy, includeGameLogSnippet: true, lines);

        Assert.Contains("Redacted Game.log snippet:", report);
        Assert.Contains("Matched lines:", report);
        Assert.Contains("Is out of system memory: YES", report);
        Assert.Contains("Last 30 Game.log lines:", report);
        Assert.Contains("normal line 11", report);
        Assert.DoesNotContain("normal line 10", report);
        Assert.Contains("Fatal Error for <user> on <pc>", report);
        Assert.DoesNotContain("TestUser", report);
        Assert.DoesNotContain("TEST-PC", report);
    }

    [Fact]
    public void Game_log_snippet_is_omitted_when_unchecked()
    {
        var scan = SampleScan();
        var lines = new[] { "secret snippet line for TestUser on TEST-PC" };

        var report = BugReportBuilder.Build(scan, Privacy, includeGameLogSnippet: false, lines);

        Assert.DoesNotContain("Redacted Game.log snippet:", report);
        Assert.DoesNotContain("secret snippet line", report);
        Assert.DoesNotContain("Last 30 Game.log lines:", report);
        Assert.Contains("Scan card statuses:", report);
    }

    [Fact]
    public void GitHub_issue_url_is_encoded_and_points_at_new_issue()
    {
        var url = BugReportBuilder.BuildGitHubIssueUrl(
            "Bug report: crash on TEST-PC",
            "The full redacted report was copied to the clipboard. Press Ctrl+V to paste it here.");

        Assert.StartsWith("https://github.com/kaiser6k/StarCitizen-Diag/issues/new?", url);
        Assert.Contains("title=", url);
        Assert.Contains("body=", url);
        Assert.Contains(Uri.EscapeDataString("Bug report: crash on TEST-PC"), url);
        Assert.Contains(Uri.EscapeDataString("Press Ctrl+V"), url);
        Assert.DoesNotContain(" ", url);
        Assert.True(url.Length <= BugReportBuilder.MaxGitHubUrlLength);
        Assert.True(Uri.TryCreate(url, UriKind.Absolute, out var parsed));
        Assert.Equal("https", parsed!.Scheme);
        Assert.Equal("github.com", parsed.Host);
        Assert.Equal("/kaiser6k/StarCitizen-Diag/issues/new", parsed.AbsolutePath);
    }

    [Fact]
    public void Default_github_issue_url_tells_user_to_paste()
    {
        var url = BugReportBuilder.BuildGitHubIssueUrl();
        Assert.StartsWith(BugReportBuilder.GitHubNewIssueBase + "?", url);
        Assert.Contains(Uri.EscapeDataString("Bug report: StarCitizen-Diag v5.0"), url);
        Assert.Contains("Ctrl%2BV", url);
        Assert.True(url.Length <= BugReportBuilder.MaxGitHubUrlLength);
    }

    [Fact]
    public void Overlong_github_body_falls_back_under_url_limit()
    {
        var huge = new string('x', 8000);
        var url = BugReportBuilder.BuildGitHubIssueUrl("Bug report", huge);
        Assert.StartsWith(BugReportBuilder.GitHubNewIssueBase + "?", url);
        Assert.True(url.Length <= BugReportBuilder.MaxGitHubUrlLength);
        Assert.Contains("Ctrl%2BV", url);
        Assert.DoesNotContain(new string('x', 100), url);
    }

    [Fact]
    public void Save_file_name_uses_timestamp()
    {
        var name = BugReportBuilder.DefaultSaveFileName(new DateTime(2026, 12, 30, 14, 13, 5));
        Assert.Equal("StarCitizen-Diag-BugReport-20261230-141305.txt", name);
    }

    private static ScanResult SampleScan()
    {
        var analysis = GameLogAnalyzer.AnalyzeLines(
            @"C:\Users\TestUser\Games\StarCitizen\LIVE\Game.log",
            ["Is out of system memory: YES", "User TestUser on TEST-PC"],
            new DateTime(2026, 12, 30, 14, 13, 0));

        return new ScanResult
        {
            Time = new DateTime(2026, 12, 30, 14, 20, 0),
            Windows = new WindowsInfo { Caption = "Microsoft Windows 11 Pro", DisplayVersion = "24H2", Build = "26100.1" },
            Memory = DiagnosticRules.ApplyMemoryRules(new MemoryInfo
            {
                TotalRamGB = 23.3,
                Pagefiles = [new PagefileEntry { Name = @"C:\pagefile.sys", AllocatedMB = 16384 }],
                PagefileTotalMB = 16384,
                PagefileInitialMB = 16384,
                PagefileMaximumMB = 32768,
                PagefileMediaType = "SSD",
                PagefileMode = "Custom"
            }),
            Disk = DiagnosticRules.ApplyDiskRules(new DiskInfo
            {
                DriveLetter = "F",
                MediaType = "SSD",
                BusType = "NVMe",
                FreeGB = 80,
                SizeGB = 1000
            }),
            Gpus =
            [
                new GpuInfo
                {
                    Name = "NVIDIA GeForce RTX 4070",
                    Vendor = "NVIDIA",
                    Kind = "Discrete",
                    DriverVersion = "32.0.15.6094",
                    DriverDate = new DateTime(2026, 11, 1),
                    AgeDays = 59,
                    Status = "OK"
                }
            ],
            VcRedist = new VcRedistInfo { Installed = true, Version = "v14.40.33810.00", Status = "OK" },
            GameLog = analysis,
            UserFolders =
            [
                new UserFolderInfo
                {
                    Channel = "LIVE",
                    Path = @"C:\Users\TestUser\Games\StarCitizen\LIVE\USER",
                    SizeMB = 12.5
                }
            ]
        };
    }
}
