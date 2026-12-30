using StarCitizenDiag.Core;

namespace StarCitizenDiag.Core.Tests;

public class GameLogAnalyzerTests
{
    [Fact]
    public void Detects_out_of_memory_yes_line()
    {
        var result = GameLogAnalyzer.AnalyzeLines("Game.log",
        [
            "<2026-01-01> Is out of system memory: YES",
            "Failed to allocate memory for texture"
        ]);

        Assert.Contains(result.Findings, f => f.Key == "OOM");
        Assert.Equal(FindingSeverity.Critical, result.Findings.First(f => f.Key == "OOM").Severity);
        Assert.Contains("out of RAM", result.Findings.First(f => f.Key == "OOM").Detail, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Ignores_out_of_memory_no_summary_line()
    {
        var result = GameLogAnalyzer.AnalyzeLines("Game.log",
        [
            "Is out of system memory: NO"
        ]);

        Assert.DoesNotContain(result.Findings, f => f.Key == "OOM");
        Assert.Equal("No known crash signature found in this Game.log.", result.Summary);
    }

    [Theory]
    [InlineData("DXGI_ERROR_DEVICE_HUNG")]
    [InlineData("DXGI_ERROR_DEVICE_REMOVED")]
    [InlineData("DXGI_ERROR_DEVICE_RESET")]
    [InlineData("Is GPU crash: YES")]
    [InlineData("GPU hang detected")]
    [InlineData("device removed")]
    public void Detects_gpu_dxgi_hang_or_removed(string line)
    {
        var result = GameLogAnalyzer.AnalyzeLines("Game.log", [line]);
        Assert.Contains(result.Findings, f => f.Key == "GPU");
    }

    [Fact]
    public void Ignores_gpu_crash_no_summary_line()
    {
        var result = GameLogAnalyzer.AnalyzeLines("Game.log", ["Is GPU crash: NO"]);
        Assert.DoesNotContain(result.Findings, f => f.Key == "GPU");
    }

    [Theory]
    [InlineData("EXCEPTION_ACCESS_VIOLATION")]
    [InlineData("EXCEPTION_IN_PAGE_ERROR")]
    [InlineData("crash code 0xC0000005")]
    public void Detects_access_violation(string line)
    {
        var result = GameLogAnalyzer.AnalyzeLines("Game.log", [line]);
        Assert.Contains(result.Findings, f => f.Key == "AV");
        Assert.Equal(FindingSeverity.High, result.Findings.First(f => f.Key == "AV").Severity);
    }

    [Theory]
    [InlineData("Easy Anti-Cheat failed to start")]
    [InlineData("EasyAntiCheat error")]
    [InlineData("Untrusted system file")]
    [InlineData("AntiCheat start fail")]
    public void Detects_easy_anti_cheat(string line)
    {
        var result = GameLogAnalyzer.AnalyzeLines("Game.log", [line]);
        Assert.Contains(result.Findings, f => f.Key == "EAC");
    }

    [Fact]
    public void Benign_anticheat_notice_lines_are_not_eac_errors()
    {
        var result = GameLogAnalyzer.AnalyzeLines("Game.log",
        [
            "<2026-12-30T14:13:01.123Z> [Notice] <Team_GameSec> [AntiCheat][EAC] Initialize Discipline Service",
            "<2026-12-30T14:13:02.123Z> [Notice] <Team_GameSec> [AntiCheat][EAC] Login completed",
            "<2026-12-30T14:13:03.123Z> [Notice] <Team_GameSec> [AntiCheat][EAC] Login status moved to LoggedIn",
            "<2026-12-30T14:13:04.123Z> [Notice] <Team_GameSec> [AntiCheat][EAC] BeginSession",
            "<2026-12-30T14:13:05.123Z> [Notice] <Team_GameSec> [AntiCheat][EAC] EndSession",
            "<2026-12-30T14:13:06.123Z> [Notice] <Team_GameSec> [AntiCheat][EAC] SetSalvageRepairAmmoCount_NoTarget",
            "<2026-12-30T14:13:07.123Z> [Notice] <Team_GameSec> [AntiCheat] eCVS_WaitForAntiCheat",
            "<2026-12-30T14:13:08.123Z> [Notice] <SystemQuit> reason=User closed the application, exitCode=0"
        ]);

        Assert.DoesNotContain(result.Findings, f => f.Key == "EAC");
        Assert.Equal("No known crash signature found in this Game.log.", result.Summary);
    }

    [Theory]
    [InlineData("<2026-12-30T14:13:01.123Z> [Error] <Team_GameSec> [AntiCheat][EAC] Easy Anti-Cheat failed to start")]
    [InlineData("<2026-12-30T14:13:01.123Z> [Error] EasyAntiCheat error: client integrity")]
    [InlineData("<2026-12-30T14:13:01.123Z> [Error] Untrusted system file: C:\\Windows\\System32\\example.dll")]
    [InlineData("<2026-12-30T14:13:01.123Z> [Error] AntiCheat start fail")]
    [InlineData("<2026-12-30T14:13:01.123Z> [Error] Easy Anti-Cheat Error Code: 30005")]
    public void Real_easy_anti_cheat_failures_still_match(string line)
    {
        var result = GameLogAnalyzer.AnalyzeLines("Game.log", [line]);
        Assert.Contains(result.Findings, f => f.Key == "EAC");
    }

    [Theory]
    [InlineData("Vulkan shader compile error")]
    [InlineData("Direct3D device failed")]
    [InlineData("error: DXGI swap chain invalid")]
    [InlineData("shader cache corrupt")]
    public void Detects_shader_vulkan_directx(string line)
    {
        var result = GameLogAnalyzer.AnalyzeLines("Game.log", [line]);
        Assert.Contains(result.Findings, f => f.Key == "SHADER");
    }

    [Theory]
    [InlineData("Data.p4k is corrupt")]
    [InlineData("CRC mismatch in Data.p4k")]
    [InlineData("Pak file error while reading")]
    [InlineData(@"C:\Games\Data.p4k cannot be opened")]
    public void Detects_corrupted_p4k(string line)
    {
        var result = GameLogAnalyzer.AnalyzeLines("Game.log", [line]);
        Assert.Contains(result.Findings, f => f.Key == "P4K");
    }

    [Fact]
    public void Collects_fatal_and_exit_code_lines()
    {
        var result = GameLogAnalyzer.AnalyzeLines("Game.log",
        [
            "Process started",
            "Fatal Error: unknown subsystem",
            "Exception Code: 0x1234",
            "ExitCode 42",
            "Process exited abnormally"
        ]);

        Assert.NotEmpty(result.ExitInfo);
        Assert.Contains(result.Findings, f => f.Key == "FATAL");
        Assert.Contains("Fatal error", result.Summary);
    }

    [Fact]
    public void Caps_samples_at_five_and_exit_info_at_eight()
    {
        var lines = new List<string>();
        for (var i = 0; i < 12; i++)
            lines.Add($"out of system memory #{i}");
        for (var i = 0; i < 12; i++)
            lines.Add($"Fatal Error line {i}");

        var result = GameLogAnalyzer.AnalyzeLines("Game.log", lines);
        Assert.Equal(5, result.Findings.First(f => f.Key == "OOM").Samples.Count);
        Assert.Equal(8, result.ExitInfo.Count);
        Assert.Equal("Fatal Error line 11", result.ExitInfo[^1]);
    }

    [Fact]
    public void Missing_file_returns_not_found()
    {
        var result = GameLogAnalyzer.AnalyzeFile(Path.Combine(Path.GetTempPath(), Guid.NewGuid() + "-missing-Game.log"));
        Assert.False(result.Found);
        Assert.Equal("Game.log not found.", result.Error);
    }

    [Fact]
    public void AnalyzeFile_reads_shared_log()
    {
        var path = Path.Combine(Path.GetTempPath(), Guid.NewGuid() + "-Game.log");
        File.WriteAllText(path, "Is out of system memory: YES\nnormal line\n");
        try
        {
            var result = GameLogAnalyzer.AnalyzeFile(path);
            Assert.True(result.Found);
            Assert.Contains(result.Findings, f => f.Key == "OOM");
            Assert.True(result.LineCount >= 2);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void Matching_is_case_insensitive()
    {
        var result = GameLogAnalyzer.AnalyzeLines("Game.log", ["dxgi_error_device_hung"]);
        Assert.Contains(result.Findings, f => f.Key == "GPU");
    }
}
