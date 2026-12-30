using System.Diagnostics;
using System.Reflection;
using System.Runtime.Versioning;
using Microsoft.Win32;
using StarCitizenDiag.Core;

namespace StarCitizenDiag.App.Services;

[SupportedOSPlatform("windows")]
public sealed class CrashAutoFixService
{
    private readonly Action<string, string> _log;

    public CrashAutoFixService(Action<string, string> log)
    {
        _log = log;
    }

    public bool TryCloseGameAndLauncher()
    {
        foreach (var name in new[] { "StarCitizen", "RSI Launcher" })
        {
            Process[] processes;
            try { processes = Process.GetProcessesByName(name); }
            catch { continue; }

            foreach (var process in processes)
            {
                try
                {
                    _log("Asking " + name + " to close...", "INFO");
                    process.CloseMainWindow();
                    process.WaitForExit(8000);
                }
                catch (Exception ex)
                {
                    _log("Could not close " + name + ": " + ex.Message, "WARN");
                }
                finally
                {
                    process.Dispose();
                }
            }
        }

        return !WindowsScanner.IsGameOrLauncherRunning();
    }

    public string ClearShaderCacheAutomatic()
    {
        var root = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Star Citizen");
        if (!Directory.Exists(root))
        {
            _log("Shader cache folder not found: " + root, "WARN");
            return "No shader cache folder was found. Nothing needed to be deleted.";
        }

        var targets = Directory.EnumerateDirectories(root)
            .Where(dir => ShaderCacheSelector.IsShaderCacheFolderName(Path.GetFileName(dir)))
            .ToList();
        if (targets.Count == 0)
        {
            _log("No shader cache subfolders found. Nothing deleted.", "WARN");
            return "No shader cache folders were found. Nothing needed to be deleted.";
        }

        var ok = 0;
        var fail = 0;
        foreach (var target in targets)
        {
            var parent = Path.GetDirectoryName(target)?.TrimEnd('\\');
            var name = Path.GetFileName(target);
            if (name.Equals("USER", StringComparison.OrdinalIgnoreCase) ||
                name.Equals("crashes", StringComparison.OrdinalIgnoreCase) ||
                !string.Equals(parent, root.TrimEnd('\\'), StringComparison.OrdinalIgnoreCase))
            {
                _log("Skipped (safety check): " + target, "WARN");
                continue;
            }

            try
            {
                Directory.Delete(target, recursive: true);
                _log("Deleted shader cache: " + target, "OK");
                ok++;
            }
            catch (Exception ex)
            {
                _log("Could not delete " + target + ": " + ex.Message, "ERROR");
                fail++;
            }
        }

        return fail == 0
            ? $"Cleared {ok} shader cache folder(s). Crash logs and the USER folder were left alone."
            : $"Cleared {ok} folder(s), but {fail} could not be deleted. See the Activity log.";
    }

    public EasyAntiCheatSetup? FindEasyAntiCheat(string? gameLogPath)
    {
        var channels = InstallFolderDiscovery.DiscoverChannelFolders(GetFixedDrives(), ReadLauncherTexts(), gameLogPath);
        return EasyAntiCheatLocator.FindSetup(channels, File.Exists, path => File.ReadAllText(path));
    }

    public string RepairEasyAntiCheat(string? gameLogPath)
    {
        var setup = FindEasyAntiCheat(gameLogPath);
        if (setup is null)
        {
            _log("Easy Anti-Cheat setup was not found in the Star Citizen install folders.", "WARN");
            return "Easy Anti-Cheat setup was not found. After RSI Launcher opens, use Settings > Verify.";
        }

        var launch = EasyAntiCheatLocator.PlanLaunch(setup);
        _log("Repairing Easy Anti-Cheat with: " + launch.Summary, "INFO");
        var exit = RunElevatedAndWait(launch);
        if (exit == 0)
        {
            _log("Easy Anti-Cheat repair finished with exit code 0.", "OK");
            return "Easy Anti-Cheat repair finished successfully.";
        }

        if (!string.Equals(launch.Arguments, "repair", StringComparison.OrdinalIgnoreCase))
        {
            var fallback = EasyAntiCheatLocator.PlanRepairFallback(setup);
            _log("Install did not succeed (exit " + exit + "). Trying documented repair command.", "WARN");
            exit = RunElevatedAndWait(fallback);
            if (exit == 0)
            {
                _log("Easy Anti-Cheat repair finished with exit code 0.", "OK");
                return "Easy Anti-Cheat repair finished successfully.";
            }
        }

        var meaning = exit switch
        {
            1 => "invalid launch parameters",
            2 => "Administrator permission was missing",
            _ => "exit code " + exit
        };
        _log("Easy Anti-Cheat setup did not finish cleanly (" + meaning + "). Opening the setup window so you can click Repair.", "WARN");
        try
        {
            Process.Start(new ProcessStartInfo
            {
                FileName = setup.SetupPath,
                WorkingDirectory = setup.Folder,
                UseShellExecute = true,
                Verb = "runas"
            });
            return "Easy Anti-Cheat setup opened. If a window appears, click Repair / Install, then continue.";
        }
        catch (Exception ex)
        {
            _log("Could not start Easy Anti-Cheat setup: " + ex.Message, "ERROR");
            return "Could not repair Easy Anti-Cheat automatically. Open the EasyAntiCheat folder and run the setup as Administrator.";
        }
    }

    public void RunSystemRepairVisible()
    {
        var cmd = Path.Combine(Environment.SystemDirectory, "cmd.exe");
        var args = "/k title Star Citizen - Windows System Repair & echo Running sfc /scannow ... this can take a while. & sfc /scannow & echo. & echo Running DISM /Online /Cleanup-Image /RestoreHealth ... & DISM /Online /Cleanup-Image /RestoreHealth & echo. & echo Done. Restart your PC if repairs were made. You can close this window.";
        Process.Start(new ProcessStartInfo
        {
            FileName = cmd,
            Arguments = args,
            UseShellExecute = true,
            Verb = "runas"
        });
        _log("Started sfc /scannow and DISM in a visible elevated window.", "OK");
    }

    public string? FindRsiLauncher()
    {
        var extras = new List<string>();
        extras.AddRange(ReadLauncherPathsFromRegistry());
        extras.AddRange(ReadLauncherPathsFromShortcuts());
        var candidates = RsiLauncherLocator.CandidatePaths(GetFixedDrives(), extras);
        return RsiLauncherLocator.Find(candidates, File.Exists);
    }

    public string OpenRsiLauncher()
    {
        var path = FindRsiLauncher();
        if (path is null)
        {
            _log("RSI Launcher.exe was not found automatically.", "WARN");
            return "RSI Launcher was not found automatically. Open it from the Start menu, then click Settings (gear) > Verify.";
        }

        if (!RsiLauncherLocator.IsLaunchableExe(path))
        {
            _log("Refusing to open a non-launcher file: " + path, "ERROR");
            return "RSI Launcher was not found automatically. Open it from the Start menu, then click Settings (gear) > Verify.";
        }

        Process.Start(new ProcessStartInfo { FileName = path, UseShellExecute = true });
        _log("Opened RSI Launcher: " + path, "OK");
        return "RSI Launcher is opening now.";
    }

    private int RunElevatedAndWait(EasyAntiCheatLaunch launch)
    {
        try
        {
            using var process = Process.Start(new ProcessStartInfo
            {
                FileName = launch.FileName,
                Arguments = launch.Arguments,
                WorkingDirectory = launch.WorkingDirectory,
                UseShellExecute = true,
                Verb = "runas"
            });
            if (process is null)
                return -1;
            process.WaitForExit();
            _log(launch.Summary + " exited with code " + process.ExitCode, process.ExitCode == 0 ? "OK" : "WARN");
            return process.ExitCode;
        }
        catch (Exception ex)
        {
            _log("Could not run " + launch.Summary + ": " + ex.Message, "ERROR");
            return -1;
        }
    }

    private static List<string> ReadLauncherTexts()
    {
        var texts = new List<string>();
        try
        {
            var appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
            foreach (var file in new[]
                     {
                         Path.Combine(appData, "rsilauncher", "settings.json"),
                         Path.Combine(appData, "rsilauncher", "logs", "log.log")
                     })
            {
                try
                {
                    if (File.Exists(file))
                        texts.Add(File.ReadAllText(file));
                }
                catch { }
            }
        }
        catch { }
        return texts;
    }

    private static List<string> GetFixedDrives()
    {
        var drives = new List<string> { "C", "D", "E", "F" };
        try
        {
            foreach (var drive in DriveInfo.GetDrives())
            {
                if (drive.DriveType == DriveType.Fixed && drive.IsReady)
                {
                    var letter = drive.Name[..1].ToUpperInvariant();
                    if (!drives.Contains(letter))
                        drives.Add(letter);
                }
            }
        }
        catch { }
        return drives;
    }

    private static List<string> ReadLauncherPathsFromRegistry()
    {
        var paths = new List<string>();
        (RegistryKey hive, string keyPath)[] keys =
        [
            (Registry.LocalMachine, @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall"),
            (Registry.LocalMachine, @"SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall"),
            (Registry.CurrentUser, @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall")
        ];
        foreach (var (hive, keyPath) in keys)
        {
            try
            {
                using var uninstall = hive.OpenSubKey(keyPath);
                if (uninstall is null)
                    continue;
                foreach (var subName in uninstall.GetSubKeyNames())
                {
                    try
                    {
                        using var sub = uninstall.OpenSubKey(subName);
                        var display = Convert.ToString(sub?.GetValue("DisplayName")) ?? "";
                        if (!display.Contains("RSI Launcher", StringComparison.OrdinalIgnoreCase))
                            continue;
                        var install = Convert.ToString(sub?.GetValue("InstallLocation"));
                        var icon = Convert.ToString(sub?.GetValue("DisplayIcon"));
                        foreach (var candidate in RsiLauncherLocator.CandidatesFromRegistry(install, icon))
                        {
                            if (candidate.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) && File.Exists(candidate))
                                paths.Add(candidate);
                        }
                    }
                    catch { }
                }
            }
            catch { }
        }
        return paths;
    }

    private static List<string> ReadLauncherPathsFromShortcuts()
    {
        var paths = new List<string>();
        string[] roots =
        [
            Environment.GetFolderPath(Environment.SpecialFolder.CommonStartMenu),
            Environment.GetFolderPath(Environment.SpecialFolder.StartMenu),
            Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),
            Environment.GetFolderPath(Environment.SpecialFolder.CommonDesktopDirectory)
        ];
        foreach (var root in roots)
        {
            try
            {
                if (!Directory.Exists(root))
                    continue;
                foreach (var lnk in Directory.EnumerateFiles(root, "*RSI Launcher*.lnk", SearchOption.AllDirectories))
                {
                    var resolved = ResolveShortcut(lnk);
                    if (!string.IsNullOrWhiteSpace(resolved))
                        paths.Add(resolved);
                }
            }
            catch { }
        }
        return paths;
    }

    private static string? ResolveShortcut(string lnkPath)
    {
        try
        {
            var shellType = Type.GetTypeFromProgID("WScript.Shell");
            if (shellType is null)
                return null;
            var shell = Activator.CreateInstance(shellType);
            if (shell is null)
                return null;
            var shortcut = shellType.InvokeMember("CreateShortcut", BindingFlags.InvokeMethod, null, shell, [lnkPath]);
            if (shortcut is null)
                return null;
            return Convert.ToString(shortcut.GetType().InvokeMember("TargetPath", BindingFlags.GetProperty, null, shortcut, null));
        }
        catch
        {
            return null;
        }
    }
}
