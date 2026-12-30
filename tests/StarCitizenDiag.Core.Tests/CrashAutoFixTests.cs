using StarCitizenDiag.Core;

namespace StarCitizenDiag.Core.Tests;

public class CrashAutoFixTests
{
    [Fact]
    public void Planner_defaults_check_shader_eac_and_verify_but_not_system_repair()
    {
        var plan = CrashAutoFixPlanner.Plan(null);
        Assert.True(plan.ClearShaderCache);
        Assert.True(plan.RepairEasyAntiCheat);
        Assert.True(plan.OpenRsiLauncherToVerify);
        Assert.False(plan.WindowsSystemRepair);
    }

    [Fact]
    public void Planner_keeps_system_repair_optional_even_for_eac_and_access_violation()
    {
        var analysis = GameLogAnalyzer.AnalyzeLines("Game.log",
        [
            "EXCEPTION_ACCESS_VIOLATION",
            "Easy Anti-Cheat failed to start"
        ]);
        var plan = CrashAutoFixPlanner.Plan(analysis);
        Assert.True(plan.RepairEasyAntiCheat);
        Assert.True(plan.OpenRsiLauncherToVerify);
        Assert.False(plan.WindowsSystemRepair);
        Assert.Contains("Easy Anti-Cheat", plan.Reason);
    }

    [Fact]
    public void Finds_eos_setup_and_reads_productid()
    {
        var temp = Path.Combine(Path.GetTempPath(), "sc-eac-" + Guid.NewGuid().ToString("N"));
        var channel = Path.Combine(temp, "LIVE");
        var eac = Path.Combine(channel, "EasyAntiCheat");
        Directory.CreateDirectory(eac);
        File.WriteAllText(Path.Combine(eac, "EasyAntiCheat_EOS_Setup.exe"), "fake");
        File.WriteAllText(Path.Combine(eac, "Settings.json"),
            """{ "productid": "54540c7a80fe48ea92ead64506b4ff53", "deploymentid": "abc" }""");
        try
        {
            var setup = EasyAntiCheatLocator.FindSetup(
                [channel],
                File.Exists,
                path => File.ReadAllText(path));
            Assert.NotNull(setup);
            Assert.True(setup!.IsEos);
            Assert.Equal("54540c7a80fe48ea92ead64506b4ff53", setup.ProductId);

            var launch = EasyAntiCheatLocator.PlanLaunch(setup);
            Assert.Equal("install 54540c7a80fe48ea92ead64506b4ff53", launch.Arguments);
            Assert.DoesNotContain("verify", launch.Arguments, StringComparison.OrdinalIgnoreCase);
        }
        finally
        {
            Directory.Delete(temp, recursive: true);
        }
    }

    [Fact]
    public void Plans_repair_when_settings_json_has_no_productid()
    {
        var setup = new EasyAntiCheatSetup
        {
            SetupPath = @"C:\Games\LIVE\EasyAntiCheat\EasyAntiCheat_EOS_Setup.exe",
            Folder = @"C:\Games\LIVE\EasyAntiCheat",
            IsEos = true,
            ProductId = null
        };
        var launch = EasyAntiCheatLocator.PlanLaunch(setup);
        Assert.Equal("repair", launch.Arguments);
    }

    [Fact]
    public void Rejects_invalid_productid_and_does_not_invent_arguments()
    {
        Assert.Null(EasyAntiCheatLocator.ReadProductId("""{ "productid": "not-a-guid" }"""));
        Assert.False(EasyAntiCheatLocator.IsProductId("repair"));
        Assert.Equal("54540c7a80fe48ea92ead64506b4ff53",
            EasyAntiCheatLocator.ReadProductId("""{ "productid": "54540c7a80fe48ea92ead64506b4ff53" }"""));
    }

    [Fact]
    public void Channel_folder_comes_from_gamelog_parent_unless_crashes_folder()
    {
        var live = EasyAntiCheatLocator.ChannelFoldersFromGameLog(
            @"C:\Program Files\Roberts Space Industries\StarCitizen\LIVE\Game.log");
        Assert.Single(live);
        Assert.EndsWith("LIVE", live[0].Replace('/', '\\'));

        var crashes = EasyAntiCheatLocator.ChannelFoldersFromGameLog(
            @"C:\Users\TestUser\AppData\Local\Star Citizen\crashes\game.log");
        Assert.Empty(crashes);
    }

    [Fact]
    public void Standard_channel_folders_include_live_and_ptu()
    {
        var folders = EasyAntiCheatLocator.StandardChannelFolders(["C", "D"]);
        Assert.Contains(@"C:\Program Files\Roberts Space Industries\StarCitizen\LIVE", folders);
        Assert.Contains(@"D:\Program Files\Roberts Space Industries\StarCitizen\PTU", folders);
    }

    [Fact]
    public void Rsi_launcher_candidates_include_default_program_files_path()
    {
        var paths = RsiLauncherLocator.CandidatePaths(["C"]);
        Assert.Contains(@"C:\Program Files\Roberts Space Industries\RSI Launcher\RSI Launcher.exe", paths);
    }

    [Fact]
    public void Legacy_setup_uses_repair_gameid_or_opens_the_setup_window()
    {
        var withId = EasyAntiCheatLocator.PlanLaunch(new EasyAntiCheatSetup
        {
            SetupPath = @"C:\Games\LIVE\EasyAntiCheat\EasyAntiCheat_Setup.exe",
            Folder = @"C:\Games\LIVE\EasyAntiCheat",
            IsEos = false,
            GameId = "123"
        });
        Assert.Equal("repair 123", withId.Arguments);

        var gui = EasyAntiCheatLocator.PlanLaunch(new EasyAntiCheatSetup
        {
            SetupPath = @"C:\Games\LIVE\EasyAntiCheat\EasyAntiCheat_Setup.exe",
            Folder = @"C:\Games\LIVE\EasyAntiCheat",
            IsEos = false
        });
        Assert.Equal("", gui.Arguments);
        Assert.DoesNotContain("verify", gui.Summary, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Rsi_launcher_find_returns_first_existing_candidate()
    {
        var found = RsiLauncherLocator.Find(
            [
                @"C:\missing\RSI Launcher.exe",
                @"D:\Program Files\Roberts Space Industries\RSI Launcher\RSI Launcher.exe"
            ],
            path => path.StartsWith("D:", StringComparison.OrdinalIgnoreCase));
        Assert.Equal(@"D:\Program Files\Roberts Space Industries\RSI Launcher\RSI Launcher.exe", found);
    }

    [Fact]
    public void Registry_displayicon_ico_resolves_to_rsi_launcher_exe_and_is_never_returned()
    {
        const string icon = @"C:\Program Files\Roberts Space Industries\RSI Launcher\uninstallerIcon.ico";
        const string launcher = @"C:\Program Files\Roberts Space Industries\RSI Launcher\RSI Launcher.exe";

        var candidates = RsiLauncherLocator.CandidatesFromRegistry(installLocation: null, displayIcon: icon);
        Assert.DoesNotContain(candidates, p => p.EndsWith(".ico", StringComparison.OrdinalIgnoreCase));
        Assert.Contains(launcher, candidates);

        var found = RsiLauncherLocator.ResolveFromRegistry(
            installLocation: null,
            displayIcon: icon + ",0",
            fileExists: path => path.Equals(launcher, StringComparison.OrdinalIgnoreCase)
                                || path.Equals(icon, StringComparison.OrdinalIgnoreCase));
        Assert.Equal(launcher, found);
        Assert.False(found!.EndsWith(".ico", StringComparison.OrdinalIgnoreCase));
        Assert.EndsWith(".exe", found, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Registry_displayicon_ico_is_skipped_when_rsi_launcher_exe_is_missing()
    {
        const string icon = @"C:\Program Files\Roberts Space Industries\RSI Launcher\uninstallerIcon.ico";
        var found = RsiLauncherLocator.ResolveFromRegistry(
            installLocation: @"C:\Program Files\Roberts Space Industries\RSI Launcher",
            displayIcon: icon,
            fileExists: path => path.EndsWith(".ico", StringComparison.OrdinalIgnoreCase));
        Assert.Null(found);
    }

    [Fact]
    public void Find_never_returns_uninstall_exe_or_non_exe_files()
    {
        var found = RsiLauncherLocator.Find(
            [
                @"C:\Program Files\Roberts Space Industries\RSI Launcher\uninstallerIcon.ico",
                @"C:\Program Files\Roberts Space Industries\RSI Launcher\Uninstall RSI Launcher.exe",
                @"C:\Program Files\Roberts Space Industries\RSI Launcher\RSI Launcher.exe"
            ],
            _ => true);
        Assert.Equal(@"C:\Program Files\Roberts Space Industries\RSI Launcher\RSI Launcher.exe", found);
        Assert.False(RsiLauncherLocator.IsLaunchableExe(@"C:\foo\uninstallerIcon.ico"));
        Assert.False(RsiLauncherLocator.IsLaunchableExe(@"C:\foo\Uninstall RSI Launcher.exe"));
        Assert.True(RsiLauncherLocator.IsLaunchableExe(@"C:\foo\RSI Launcher.exe"));
    }
}
