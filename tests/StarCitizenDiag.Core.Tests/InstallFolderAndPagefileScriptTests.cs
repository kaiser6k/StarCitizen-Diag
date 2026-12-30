using StarCitizenDiag.Core;

namespace StarCitizenDiag.Core.Tests;

public class InstallFolderAndPagefileScriptTests
{
    [Fact]
    public void Parses_json_escaped_rsi_library_path_from_launcher_log()
    {
        const string log =
            """
            { "t":"2026-12-30", "[main][info] ": "[ComputeSizePhase] Computing required space for (SC LIVE) in F:\\RSI\\StarCitizen\\LIVE" }
            [LauncherSupport::validateNonExistantDirectories] F:\\RSI,F:\\RSI\\StarCitizen,F:\\RSI\\StarCitizen\\LIVE
            """;

        var channels = InstallFolderDiscovery.ParseLauncherText(log);
        Assert.Contains(@"F:\RSI\StarCitizen\LIVE", channels);
        Assert.DoesNotContain(channels, p => p.Contains(@"\\", StringComparison.Ordinal));
    }

    [Fact]
    public void Parses_settings_json_escaped_install_path()
    {
        const string settings = """{ "libraryFolder": "F:\\RSI\\StarCitizen" }""";
        var channels = InstallFolderDiscovery.ParseLauncherText(settings);
        Assert.Contains(@"F:\RSI\StarCitizen\LIVE", channels);
        Assert.Contains(@"F:\RSI\StarCitizen\PTU", channels);
    }

    [Fact]
    public void Drive_candidates_include_custom_rsi_library_folder()
    {
        var folders = InstallFolderDiscovery.ChannelFoldersFromDriveLetters(["F"]);
        Assert.Contains(@"F:\RSI\StarCitizen\LIVE", folders);
        Assert.Contains(@"F:\Games\StarCitizen\LIVE", folders);
        Assert.Contains(@"F:\Games\RSI\StarCitizen\LIVE", folders);
        Assert.Contains(@"F:\StarCitizen\LIVE", folders);
        Assert.Contains(@"F:\Roberts Space Industries\StarCitizen\LIVE", folders);
        Assert.Contains(@"F:\Program Files\Roberts Space Industries\StarCitizen\LIVE", folders);
    }

    [Fact]
    public void Finds_easyanticheat_eos_setup_in_custom_rsi_folder()
    {
        var discovered = InstallFolderDiscovery.DiscoverChannelFolders(
            driveLetters: ["F"],
            launcherTexts:
            [
                """{ "t":"x", "[main][info] ": "[ComputeSizePhase] Computing required space for (SC LIVE) in F:\\RSI\\StarCitizen\\LIVE" }"""
            ],
            gameLogPath: null);

        Assert.Contains(discovered, p => p.Replace('/', '\\').Equals(@"F:\RSI\StarCitizen\LIVE", StringComparison.OrdinalIgnoreCase));

        var setupPath = @"F:\RSI\StarCitizen\LIVE\EasyAntiCheat\EasyAntiCheat_EOS_Setup.exe";
        var settingsPath = @"F:\RSI\StarCitizen\LIVE\EasyAntiCheat\Settings.json";
        var setup = EasyAntiCheatLocator.FindSetup(
            discovered,
            path =>
            {
                var normalized = path.Replace('/', '\\');
                return normalized.Equals(setupPath, StringComparison.OrdinalIgnoreCase)
                       || normalized.Equals(settingsPath, StringComparison.OrdinalIgnoreCase);
            },
            path => path.Replace('/', '\\').Equals(settingsPath, StringComparison.OrdinalIgnoreCase)
                ? """{ "productid": "54540c7a80fe48ea92ead64506b4ff53" }"""
                : null);

        Assert.NotNull(setup);
        Assert.True(setup!.IsEos);
        Assert.Equal(setupPath, setup.SetupPath.Replace('/', '\\'), StringComparer.OrdinalIgnoreCase);
        Assert.Equal("54540c7a80fe48ea92ead64506b4ff53", setup.ProductId);
    }

    [Fact]
    public void Game_log_candidates_include_launcher_escaped_custom_path()
    {
        var paths = GameLogLocator.CandidatePaths(
            driveLetters: ["C"],
            localAppData: @"C:\Users\TestUser\AppData\Local",
            launcherTexts:
            [
                """[ComputeSizePhase] Computing required space for (SC LIVE) in F:\\RSI\\StarCitizen\\LIVE"""
            ],
            gameLogPath: null);
        Assert.Contains(@"F:\RSI\StarCitizen\LIVE\Game.log", paths);
    }

    [Fact]
    public void Game_log_parent_is_used_unless_it_is_the_crashes_folder()
    {
        var live = InstallFolderDiscovery.ChannelFoldersFromGameLog(@"F:\RSI\StarCitizen\LIVE\Game.log");
        Assert.Single(live);
        Assert.Equal(@"F:\RSI\StarCitizen\LIVE", live[0].Replace('/', '\\'));

        var crashes = InstallFolderDiscovery.ChannelFoldersFromGameLog(
            @"C:\Users\TestUser\AppData\Local\Star Citizen\crashes\game.log");
        Assert.Empty(crashes);
    }

    [Fact]
    public void Game_log_candidates_include_custom_rsi_path()
    {
        var paths = GameLogLocator.CandidatePaths(["F"], @"C:\Users\TestUser\AppData\Local");
        Assert.Contains(@"F:\RSI\StarCitizen\LIVE\Game.log", paths);
    }

    [Fact]
    public void Set_pagefile_script_disables_automatic_and_creates_missing_pagefile()
    {
        var script = PagefileScriptBuilder.BuildSetCustomScript("C", 16384, 32768, @"C:\Temp\pagefile-result.txt");
        Assert.Contains("AutomaticManagedPagefile = $false", script);
        Assert.Contains("[void]$cs.Put()", script);
        Assert.Contains("Win32_PageFileSetting", script);
        Assert.Contains("CreateInstance()", script);
        Assert.Contains(@"C:\pagefile.sys", script);
        Assert.Contains("[uint32]16384", script);
        Assert.Contains("[uint32]32768", script);
        Assert.Contains("-ieq $target", script);
        Assert.Contains("$match.InitialSize", script);
        Assert.Contains("$match.MaximumSize", script);
        Assert.Contains("[void]$match.Put()", script);
        Assert.Contains("Set-Content -Path $resultPath -Value 'OK'", script);
        Assert.Contains("$_.Exception.Message", script);
        Assert.Contains("exit 1", script);
        Assert.DoesNotContain("Set-WmiInstance", script);
    }

    [Fact]
    public void Restore_automatic_script_sets_automatic_managed_pagefile()
    {
        var script = PagefileScriptBuilder.BuildRestoreAutomaticScript(@"C:\Temp\pagefile-result.txt");
        Assert.Contains("AutomaticManagedPagefile = $true", script);
        Assert.Contains("[void]$cs.Put()", script);
        Assert.Contains("Set-Content -Path $resultPath -Value 'OK'", script);
        Assert.Contains("$_.Exception.Message", script);
    }
}
