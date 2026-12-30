using System.Diagnostics;
using System.Runtime.Versioning;
using System.Security.Cryptography;
using System.Windows;
using StarCitizenDiag.Core;

namespace StarCitizenDiag.App.Services;

[SupportedOSPlatform("windows")]
public sealed class FixActions
{
    private readonly Action<string, string> _log;
    private readonly Window _owner;

    public FixActions(Window owner, Action<string, string> log)
    {
        _owner = owner;
        _log = log;
    }

    public void ClearShaderCache()
    {
        _log("Clear shader cache requested.", "INFO");
        if (WindowsScanner.IsGameOrLauncherRunning())
        {
            Info("Star Citizen or the RSI Launcher is running.\n\nPlease close both completely (check Task Manager), then try again.");
            _log("Aborted: game or launcher is running.", "WARN");
            return;
        }

        var root = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Star Citizen");
        if (!Directory.Exists(root))
        {
            Info("No shader cache folder found at:\n" + root);
            _log("Shader cache folder not found: " + root, "WARN");
            return;
        }

        var targets = Directory.EnumerateDirectories(root)
            .Where(dir => ShaderCacheSelector.IsShaderCacheFolderName(Path.GetFileName(dir)))
            .ToList();
        if (targets.Count == 0)
        {
            Info("No shader cache subfolders were found under:\n" + root + "\n\nNothing was deleted.");
            _log("No shader cache subfolders found. Nothing deleted.", "WARN");
            return;
        }

        long total = 0;
        var lines = new List<string>();
        foreach (var target in targets)
        {
            var size = FolderSize(target);
            total += size;
            lines.Add($"  - {Path.GetFileName(target)}  ({FormatGb(size)})");
        }

        var msg = "This will delete these Star Citizen shader cache folders:\n\n" +
                  string.Join("\n", lines) +
                  "\n\nTotal: " + FormatGb(total) +
                  "\n\nLocation: " + root +
                  "\n\nYour keybindings and controls (the USER folder in the game install) are NOT touched." +
                  "\nCrash logs are kept. The game rebuilds shaders on the next launch, so the first load can take longer." +
                  "\n\nContinue?";
        if (!Confirm(msg, "Clear Star Citizen shader cache?"))
        {
            _log("Shader cache clear cancelled by user.", "INFO");
            return;
        }

        var ok = 0;
        var fail = 0;
        foreach (var target in targets)
        {
            var parent = Path.GetDirectoryName(target)?.TrimEnd('\\');
            var name = Path.GetFileName(target);
            if (name.Equals("USER", StringComparison.OrdinalIgnoreCase) ||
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
        Info($"Shader cache cleanup finished.\n\nDeleted: {ok}   Failed: {fail}\n\nSee the activity log for details.");
    }

    public void InstallOrRepairVcRedist()
    {
        var vc = WindowsScanner.ReadVcRedist();
        var state = vc.Installed ? $"installed ({vc.Version})" : "not found";
        if (HasWinget())
        {
            var msg = "Visual C++ 2015-2022 (x64) is currently " + state +
                      ".\n\nThis will open a visible window and run:\n  winget install --id Microsoft.VCRedist.2015+.x64 -e" +
                      "\n\nWindows may ask for Administrator permission. Continue?";
            if (!Confirm(msg, "Install/Repair Visual C++?"))
            {
                _log("Visual C++ install cancelled by user.", "INFO");
                return;
            }
            StartVisibleCmd(
                "Visual C++ Redistributable",
                "winget install --id Microsoft.VCRedist.2015+.x64 -e --accept-package-agreements --accept-source-agreements");
            _log("Started winget Visual C++ install/repair in a console window.", "OK");
            return;
        }

        const string url = "https://learn.microsoft.com/en-us/cpp/windows/latest-supported-vc-redist";
        var fallback = "Visual C++ 2015-2022 (x64) is currently " + state +
                       ".\n\nwinget is not available on this PC, so this will open Microsoft's official download page:\n" +
                       url + "\n\nDownload the X64 version (vc_redist.x64.exe). Continue?";
        if (!Confirm(fallback, "Open Visual C++ download page?"))
        {
            _log("Visual C++ download page cancelled by user.", "INFO");
            return;
        }
        OpenUrl(url, "Microsoft Visual C++ download page");
    }

    public bool RunSystemRepair()
    {
        _log("Windows system repair requested.", "INFO");
        if (!WindowsScanner.IsAdministrator())
        {
            if (Confirm("sfc /scannow and DISM need Administrator rights.\n\nRelaunch this tool as Administrator now?\n\nWindows will show a User Account Control prompt. After it reopens, click Run Windows System Repair again.",
                    "Administrator required"))
            {
                try
                {
                    var exe = Environment.ProcessPath ?? Process.GetCurrentProcess().MainModule?.FileName;
                    if (string.IsNullOrEmpty(exe))
                        throw new InvalidOperationException("Could not find this program's path.");
                    Process.Start(new ProcessStartInfo
                    {
                        FileName = exe,
                        UseShellExecute = true,
                        Verb = "runas"
                    });
                    _log("Relaunching as Administrator.", "INFO");
                    return true;
                }
                catch (Exception ex)
                {
                    _log("Elevation was cancelled or failed: " + ex.Message, "WARN");
                }
            }
            else
            {
                _log("System repair cancelled (not Administrator).", "INFO");
            }
            return false;
        }

        if (!Confirm("This will open a visible window and run:\n\n  1. sfc /scannow\n  2. DISM /Online /Cleanup-Image /RestoreHealth\n\nIt can take 10-30 minutes. Do not close the window until it says Done.\n\nContinue?",
                "Run Windows system repair?"))
        {
            _log("System repair cancelled by user.", "INFO");
            return false;
        }

        StartVisibleCmd(
            "Star Citizen - Windows System Repair",
            "echo Running sfc /scannow ... this can take a while. & sfc /scannow & echo. & echo Running DISM /Online /Cleanup-Image /RestoreHealth ... & DISM /Online /Cleanup-Image /RestoreHealth & echo. & echo Done. Restart your PC if repairs were made.");
        _log("Started sfc /scannow and DISM in a visible console window.", "OK");
        return false;
    }

    public IReadOnlyList<UserFolderInfo> BackupAndResetUserFolder(Func<IReadOnlyList<UserFolderInfo>> findFolders)
    {
        _log("Backup keybinds & reset USER folder requested.", "INFO");
        if (WindowsScanner.IsGameOrLauncherRunning())
        {
            Info("Star Citizen or the RSI Launcher is running.\n\nPlease close both completely (check Task Manager), then try again.");
            _log("Aborted: game or launcher is running.", "WARN");
            return findFolders();
        }

        var users = findFolders();
        if (users.Count == 0)
        {
            Info("No Star Citizen USER folder was found. Nothing was changed.");
            _log("No USER folder found. Nothing changed.", "WARN");
            return users;
        }

        var target = users.Count == 1 ? users[0] : PickUserFolder(users);
        if (target is null)
        {
            _log("USER folder reset cancelled by user.", "INFO");
            return users;
        }

        var stamp = DateTime.Now.ToString("yyyyMMdd-HHmmss");
        var desktop = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
        var backupDir = Path.Combine(desktop, "SC-Keybinds-Backup-" + stamp);
        var parent = Path.GetDirectoryName(target.Path.TrimEnd('\\')) ?? "";
        var renamedName = "USER.backup-" + stamp;
        var renamedPath = Path.Combine(parent, renamedName);

        var kbText = target.HasCustomKeybinds
            ? "Custom keybinding files found (" + string.Join(", ", target.MappingFiles) + ").\nThey will be copied FIRST to:\n" + backupDir
            : "No custom keybinding files were found, so no keybind backup is needed.";

        var msg = "Reset this Star Citizen USER folder?\n\n" + target.Path + "\nSize: " + target.SizeMB + " MB\n\n" +
                  kbText +
                  "\n\nThe USER folder will NOT be deleted. It will be renamed to:\n" + renamedPath +
                  "\n\nStar Citizen creates a fresh USER folder the next time it starts." +
                  "\nTo undo, close the game and rename " + renamedName + " back to USER.\n\nContinue?";
        if (!Confirm(msg, "Backup keybinds & reset USER folder?"))
        {
            _log("USER folder reset cancelled by user.", "INFO");
            return users;
        }

        if (!Path.GetFileName(target.Path.TrimEnd('\\')).Equals("USER", StringComparison.OrdinalIgnoreCase))
        {
            _log("Skipped (safety check, not a USER folder): " + target.Path, "WARN");
            return users;
        }

        if (target.HasCustomKeybinds)
        {
            try
            {
                Directory.CreateDirectory(backupDir);
                var dest = Path.Combine(backupDir, "Mappings");
                CopyDirectory(target.MappingsPath, dest);
                var copied = Directory.Exists(dest)
                    ? Directory.GetFiles(dest, "*", SearchOption.AllDirectories).Length
                    : 0;
                if (copied < target.MappingFiles.Count)
                    throw new InvalidOperationException("Backup is missing files.");
                _log($"Keybindings backed up to: {backupDir} ({copied} files)", "OK");
            }
            catch (Exception ex)
            {
                _log("Keybind backup FAILED: " + ex.Message + " The USER folder was NOT changed.", "ERROR");
                Info("The keybind backup failed, so the USER folder was NOT changed.\n\n" + ex.Message);
                return users;
            }
        }

        if (Directory.Exists(renamedPath))
        {
            _log("Target name already exists: " + renamedPath + ". Nothing changed.", "ERROR");
            return users;
        }

        try
        {
            Directory.Move(target.Path, renamedPath);
            _log("Renamed USER folder to: " + renamedPath, "OK");
        }
        catch (Exception ex)
        {
            _log("Could not rename USER folder: " + ex.Message, "ERROR");
            Info("Could not rename the USER folder. It may be in use or need permission.\n\n" + ex.Message +
                 "\n\nIf it is under Program Files, try running this tool as Administrator.");
            return users;
        }

        var done = "Done. The USER folder was renamed to:\n" + renamedPath;
        if (target.HasCustomKeybinds)
        {
            done += "\n\nYour keybindings were backed up to:\n" + backupDir +
                    "\n\nTo restore them later, copy the files from that backup's Mappings folder into:\n" +
                    Path.Combine(target.Path, "Client", "0", "Controls", "Mappings") +
                    "\n(after launching the game once so the new USER folder exists).";
        }
        Info(done);
        return findFolders();
    }

    public void VerifyOnVirusTotal()
    {
        _log("VirusTotal / SHA-256 verification requested.", "INFO");
        var path = Environment.ProcessPath;
        if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
        {
            Info("Could not find StarCitizen-Diag.exe on disk to hash it.");
            _log("Could not locate the running executable to hash.", "ERROR");
            return;
        }

        string hash;
        try
        {
            using var stream = File.OpenRead(path);
            hash = Convert.ToHexString(SHA256.HashData(stream)).ToLowerInvariant();
        }
        catch (Exception ex)
        {
            _log("Could not compute SHA-256: " + ex.Message, "ERROR");
            return;
        }

        var url = "https://www.virustotal.com/gui/file/" + hash;
        _log("SHA-256 of " + Path.GetFileName(path) + ": " + hash, "OK");
        _log("VirusTotal: " + url, "INFO");

        var choice = MessageBox.Show(_owner,
            "SHA-256 of " + Path.GetFileName(path) + ":\n\n" + hash +
            "\n\nVirusTotal link:\n" + url +
            "\n\nYes = copy the hash and open VirusTotal" +
            "\nNo = open VirusTotal without copying" +
            "\nCancel = do nothing" +
            "\n\nCompare the hash with CHECKSUMS.txt. If they match, your copy is the same file that was shared." +
            "\nIf VirusTotal says Item not found, this build is new and nobody has uploaded it yet. Upload StarCitizen-Diag.exe at https://www.virustotal.com to create the public report.",
            "Verify on VirusTotal (SHA-256)",
            MessageBoxButton.YesNoCancel,
            MessageBoxImage.Information);

        if (choice == MessageBoxResult.Cancel)
        {
            _log("VirusTotal check closed without opening the browser.", "INFO");
            return;
        }
        if (choice == MessageBoxResult.Yes)
        {
            try
            {
                Clipboard.SetText(hash);
                _log("SHA-256 copied to clipboard.", "OK");
            }
            catch (Exception ex)
            {
                _log("Could not copy hash: " + ex.Message, "ERROR");
            }
        }
        OpenUrl(url, "VirusTotal report page");
    }

    public void OpenConfirmedUrl(string url, string label)
    {
        if (!Confirm("Open " + label + "?\n\n" + url + "\n\nThis tool does not install anything by itself.", "Confirm"))
        {
            _log("Cancelled: " + label, "INFO");
            return;
        }
        OpenUrl(url, label);
    }

    public void InstallVendorUpdater(string name, string wingetId, string fallbackUrl)
    {
        if (HasWinget())
        {
            var msg = "Install " + name + " with winget?\n\n  winget install --id " + wingetId +
                      " -e\n\nA visible window will show progress. Windows may ask for permission. Continue?";
            if (!Confirm(msg, "Install " + name + "?"))
            {
                _log("Cancelled: " + name, "INFO");
                return;
            }
            StartVisibleCmd(name, "winget install --id " + wingetId + " -e --accept-source-agreements --accept-package-agreements");
            _log("Started winget install for " + name + " (" + wingetId + ").", "OK");
            return;
        }

        _log("winget is not available. Offering the official " + name + " download page.", "WARN");
        OpenConfirmedUrl(fallbackUrl, "the official " + name + " download page");
    }

    public void OpenPagefileSettings()
    {
        _log("Open Pagefile Settings requested.", "INFO");
        if (!Confirm(
                "Open Windows Performance Options so you can change Virtual Memory / pagefile settings?\n\n" +
                "This tool does not change the pagefile by itself. After the window opens, go to Advanced > Virtual memory.\n\nContinue?",
                "Open Pagefile Settings?"))
        {
            _log("Pagefile settings cancelled.", "INFO");
            return;
        }

        try
        {
            var exe = Path.Combine(Environment.SystemDirectory, "SystemPropertiesPerformance.exe");
            if (!File.Exists(exe))
                exe = Path.Combine(Environment.SystemDirectory, "SystemPropertiesAdvanced.exe");
            Process.Start(new ProcessStartInfo { FileName = exe, UseShellExecute = true });
            _log("Opened Windows Performance Options for pagefile settings.", "OK");
        }
        catch (Exception ex)
        {
            _log("Could not open pagefile settings: " + ex.Message, "ERROR");
        }
    }

    public void OpenStorageSettings()
    {
        _log("Open Storage Settings requested.", "INFO");
        if (!Confirm(
                "Open Windows Storage settings?\n\nThis tool does not delete files or change drives by itself.\n\nContinue?",
                "Open Storage Settings?"))
        {
            _log("Storage settings cancelled.", "INFO");
            return;
        }

        try
        {
            Process.Start(new ProcessStartInfo { FileName = "ms-settings:storagesense", UseShellExecute = true });
            _log("Opened Windows Storage settings.", "OK");
        }
        catch (Exception ex)
        {
            _log("Could not open Storage settings: " + ex.Message, "ERROR");
        }
    }

    public void OpenWindowsOptionalUpdates()
    {
        if (!Confirm("Open Windows Update optional updates? If that page is not available, Windows Update will open instead.",
                "Open Windows Update?"))
        {
            _log("Windows Update cancelled.", "INFO");
            return;
        }
        try
        {
            Process.Start(new ProcessStartInfo { FileName = "ms-settings:windowsupdate-optionalupdates", UseShellExecute = true });
            _log("Opened Windows optional driver updates.", "OK");
        }
        catch
        {
            try
            {
                Process.Start(new ProcessStartInfo { FileName = "ms-settings:windowsupdate", UseShellExecute = true });
                _log("Opened Windows Update.", "OK");
            }
            catch (Exception ex)
            {
                _log("Could not open Windows Update: " + ex.Message, "ERROR");
            }
        }
    }

    public void OpenDeviceManager()
    {
        if (!Confirm("Open Device Manager?", "Open Device Manager?"))
        {
            _log("Device Manager cancelled.", "INFO");
            return;
        }
        try
        {
            Process.Start(new ProcessStartInfo { FileName = "devmgmt.msc", UseShellExecute = true });
            _log("Opened Device Manager.", "OK");
        }
        catch (Exception ex)
        {
            _log("Could not open Device Manager: " + ex.Message, "ERROR");
        }
    }

    public static bool HasWinget()
    {
        try
        {
            var windowsApps = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "Microsoft", "WindowsApps", "winget.exe");
            if (File.Exists(windowsApps))
                return true;
            var path = Environment.GetEnvironmentVariable("PATH") ?? "";
            return path.Split(Path.PathSeparator).Any(dir =>
            {
                try { return File.Exists(Path.Combine(dir, "winget.exe")); }
                catch { return false; }
            });
        }
        catch
        {
            return false;
        }
    }

    private UserFolderInfo? PickUserFolder(IReadOnlyList<UserFolderInfo> users)
    {
        var picker = new UserFolderPickerWindow(users) { Owner = _owner };
        return picker.ShowDialog() == true ? picker.Selected : null;
    }

    private void StartVisibleCmd(string title, string command)
    {
        var cmd = Path.Combine(Environment.SystemDirectory, "cmd.exe");
        var args = "/k title " + title + " & " + command + " & echo. & echo Finished. You can close this window.";
        Process.Start(new ProcessStartInfo
        {
            FileName = cmd,
            Arguments = args,
            UseShellExecute = true
        });
    }

    private void OpenUrl(string url, string label)
    {
        try
        {
            Process.Start(new ProcessStartInfo { FileName = url, UseShellExecute = true });
            _log("Opened " + label + ": " + url, "OK");
        }
        catch (Exception ex)
        {
            _log("Could not open " + label + ": " + ex.Message, "ERROR");
        }
    }

    private bool Confirm(string message, string title)
        => MessageBox.Show(_owner, message, title, MessageBoxButton.YesNo, MessageBoxImage.Question) == MessageBoxResult.Yes;

    private void Info(string message)
        => MessageBox.Show(_owner, message, ToolInfo.ProductName, MessageBoxButton.OK, MessageBoxImage.Information);

    private static long FolderSize(string path)
    {
        try
        {
            return Directory.EnumerateFiles(path, "*", SearchOption.AllDirectories).Sum(f =>
            {
                try { return new FileInfo(f).Length; }
                catch { return 0L; }
            });
        }
        catch
        {
            return 0;
        }
    }

    private static string FormatGb(long bytes) => $"{bytes / (1024d * 1024d * 1024d):N1} GB";

    private static void CopyDirectory(string source, string dest)
    {
        Directory.CreateDirectory(dest);
        foreach (var file in Directory.GetFiles(source))
            File.Copy(file, Path.Combine(dest, Path.GetFileName(file)), overwrite: true);
        foreach (var dir in Directory.GetDirectories(source))
            CopyDirectory(dir, Path.Combine(dest, Path.GetFileName(dir)));
    }
}
