using System.Diagnostics;
using System.Management;
using System.Runtime.Versioning;
using System.Text.RegularExpressions;
using Microsoft.Win32;
using StarCitizenDiag.Core;

namespace StarCitizenDiag.App.Services;

[SupportedOSPlatform("windows")]
public sealed class WindowsScanner
{
    public Action<string, string>? Log { get; set; }

    public ScanResult RunFullScan(string? selectedGameLog, bool keepSelected)
    {
        LogStep("Starting full scan.");
        string? gameLogPath = null;
        if (keepSelected && !string.IsNullOrWhiteSpace(selectedGameLog) && File.Exists(selectedGameLog))
        {
            gameLogPath = selectedGameLog;
            LogStep("Using selected Game.log: " + gameLogPath);
        }
        else
        {
            gameLogPath = FindGameLog();
            if (gameLogPath is not null)
                LogStep("Found Game.log: " + gameLogPath);
            else
                LogStep("Game.log not found automatically. Use Browse Game.log... if it is installed elsewhere.", "WARN");
        }

        LogStep("Reading Game.log...");
        var gameLog = GameLogAnalyzer.AnalyzeFile(gameLogPath);
        LogStep(gameLog.Found ? "Game.log: " + gameLog.Summary : "Game.log: " + gameLog.Error, gameLog.Found ? "INFO" : "WARN");

        LogStep("Checking memory and pagefile...");
        var memory = ReadMemory();
        LogStep($"RAM: {memory.TotalRamGB} GB, pagefile status: {memory.PagefileStatus}");

        LogStep("Checking drive...");
        var disk = ReadDisk(gameLogPath);
        LogStep($"Drive {disk.DriveLetter}: type {disk.MediaType}, free {disk.FreeGB} GB");

        LogStep("Checking GPU driver...");
        var gpus = ReadGpus();
        foreach (var gpu in gpus)
            LogStep($"GPU: {gpu.Name} ({gpu.Kind}) driver {gpu.DriverVersion} [{gpu.Status}]");

        LogStep("Checking Device Manager for driver errors...");
        var pnp = ReadPnpErrors();
        LogStep(pnp.Count == 0
            ? "Device Manager: no driver errors reported."
            : $"Device Manager: {pnp.Count} device(s) with driver errors.", pnp.Count == 0 ? "INFO" : "WARN");

        LogStep("Checking Windows and Visual C++...");
        var windows = ReadWindows();
        var vc = ReadVcRedist();
        LogStep("Visual C++ x64 runtime: " + vc.Status);

        LogStep("Looking for Star Citizen USER folders...");
        IReadOnlyList<UserFolderInfo> users;
        try
        {
            users = FindUserFolders(gameLogPath);
        }
        catch (Exception ex)
        {
            LogStep("USER folder scan skipped: " + ex.Message, "WARN");
            users = Array.Empty<UserFolderInfo>();
        }

        if (users.Count == 0)
            LogStep("No Star Citizen USER folder found.", "WARN");
        foreach (var user in users)
        {
            var kb = user.HasCustomKeybinds ? "custom keybind files found" : "no custom keybind files";
            LogStep($"USER folder: {user.Path} ({user.SizeMB} MB, {kb})");
        }

        LogStep("Full scan complete.", "OK");
        return new ScanResult
        {
            Time = DateTime.Now,
            GameLog = gameLog,
            Memory = memory,
            Disk = disk,
            Gpus = gpus,
            Windows = windows,
            VcRedist = vc,
            Admin = IsAdministrator(),
            PnpErrors = pnp,
            UserFolders = users
        };
    }

    public string? FindGameLog()
    {
        var drives = GetFixedDriveLetters();
        var candidates = InstallFolderDiscovery.GameLogCandidates(
            drives,
            ReadLauncherTexts(),
            gameLogPath: null,
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData)).ToList();

        try
        {
            var proc = Process.GetProcessesByName("StarCitizen").FirstOrDefault();
            if (proc?.MainModule?.FileName is string exe)
            {
                var dir = Path.GetDirectoryName(exe);
                if (!string.IsNullOrEmpty(dir))
                    candidates.Insert(0, Path.Combine(dir, "Game.log"));
            }
        }
        catch
        {
        }

        return GameLogLocator.PickNewestExisting(
            candidates,
            path =>
            {
                try { return File.Exists(path); }
                catch { return false; }
            },
            path =>
            {
                try { return File.GetLastWriteTime(path); }
                catch { return DateTime.MinValue; }
            });
    }

    public IReadOnlyList<UserFolderInfo> FindUserFolders(string? gameLogPath)
    {
        var roots = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var channels = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var root in UserFolderFinder.CollectKnownRoots(GetFixedDriveLetters()))
            roots.Add(root);
        foreach (var channel in InstallFolderDiscovery.DiscoverChannelFolders(GetFixedDriveLetters(), ReadLauncherTexts(), gameLogPath))
        {
            channels.Add(channel);
            var parent = PathSanitizer.GetParentWindowsOrLocal(channel);
            if (!string.IsNullOrWhiteSpace(parent))
                roots.Add(parent);
        }

        foreach (var letter in GetFixedDriveLetters())
        {
            try
            {
                var top = Directory.EnumerateDirectories(letter + @":\");
                foreach (var d1 in top)
                {
                    try
                    {
                        var name = Path.GetFileName(d1);
                        if (name.Equals("StarCitizen", StringComparison.OrdinalIgnoreCase))
                            roots.Add(d1);
                        if (Regex.IsMatch(name, @"^(Windows|\$Recycle\.Bin|System Volume Information|ProgramData)$", RegexOptions.IgnoreCase))
                            continue;
                        foreach (var d2 in Directory.EnumerateDirectories(d1))
                        {
                            try
                            {
                                if (Path.GetFileName(d2).Equals("StarCitizen", StringComparison.OrdinalIgnoreCase))
                                    roots.Add(d2);
                            }
                            catch { }
                        }
                    }
                    catch { }
                }
            }
            catch { }
        }

        ReadLauncherHints(roots, channels);
        ReadRegistryHints(roots, channels);
        ReadGameLogHints(gameLogPath, roots, channels);
        ReadProcessHints(roots, channels);

        var paths = UserFolderFinder.FindUserFolders(
            roots,
            channels,
            dir =>
            {
                try { return Directory.Exists(dir); }
                catch { return false; }
            },
            dir =>
            {
                try { return Directory.EnumerateDirectories(dir); }
                catch { return Array.Empty<string>(); }
            });

        var list = new List<UserFolderInfo>();
        foreach (var path in paths)
        {
            try { list.Add(UserFolderFinder.Inspect(path)); }
            catch { }
        }
        return list;
    }

    public static bool IsAdministrator()
    {
        try
        {
            using var id = System.Security.Principal.WindowsIdentity.GetCurrent();
            var principal = new System.Security.Principal.WindowsPrincipal(id);
            return principal.IsInRole(System.Security.Principal.WindowsBuiltInRole.Administrator);
        }
        catch
        {
            return false;
        }
    }

    public IReadOnlyList<PagefileDriveCandidate> ReadPagefileDrives()
    {
        var list = new List<PagefileDriveCandidate>();
        foreach (var letter in GetFixedDriveLetters())
        {
            try
            {
                var info = ReadDisk(letter + ":\\Game.log");
                list.Add(new PagefileDriveCandidate
                {
                    Letter = letter,
                    MediaType = info.MediaType,
                    FreeGB = info.FreeGB,
                    SizeGB = info.SizeGB
                });
            }
            catch (Exception ex)
            {
                LogStep("Could not read drive " + letter + ": for pagefile advice: " + ex.Message, "WARN");
            }
        }
        return list;
    }

    public static bool IsGameOrLauncherRunning()
    {
        try
        {
            return Process.GetProcessesByName("StarCitizen").Length > 0
                   || Process.GetProcessesByName("RSI Launcher").Length > 0;
        }
        catch
        {
            return false;
        }
    }

    private MemoryInfo ReadMemory()
    {
        double ramGb = 0;
        var notes = new List<string>();
        try
        {
            using var searcher = new ManagementObjectSearcher("SELECT TotalPhysicalMemory FROM Win32_ComputerSystem");
            foreach (ManagementObject obj in searcher.Get())
            {
                ramGb = Math.Round(Convert.ToDouble(obj["TotalPhysicalMemory"]) / (1024d * 1024d * 1024d), 1);
                break;
            }
        }
        catch (Exception ex)
        {
            notes.Add("Could not read total RAM: " + ex.Message);
        }

        var pagefiles = new List<PagefileEntry>();
        var totalMb = 0;
        try
        {
            using var searcher = new ManagementObjectSearcher("SELECT Name, AllocatedBaseSize, CurrentUsage, PeakUsage FROM Win32_PageFileUsage");
            foreach (ManagementObject obj in searcher.Get())
            {
                var allocated = Convert.ToInt32(obj["AllocatedBaseSize"] ?? 0);
                pagefiles.Add(new PagefileEntry
                {
                    Name = Convert.ToString(obj["Name"]) ?? "",
                    AllocatedMB = allocated,
                    CurrentUsageMB = Convert.ToInt32(obj["CurrentUsage"] ?? 0),
                    PeakMB = Convert.ToInt32(obj["PeakUsage"] ?? 0)
                });
                totalMb += allocated;
            }
        }
        catch (Exception ex)
        {
            notes.Add("Could not read pagefile usage: " + ex.Message);
        }

        var mode = "Unknown";
        var initialMb = 0;
        var maximumMb = 0;
        try
        {
            var auto = true;
            using (var searcher = new ManagementObjectSearcher("SELECT AutomaticManagedPagefile FROM Win32_ComputerSystem"))
            {
                foreach (ManagementObject obj in searcher.Get())
                {
                    auto = Convert.ToBoolean(obj["AutomaticManagedPagefile"] ?? true);
                    break;
                }
            }

            if (auto)
            {
                mode = "System managed (automatic)";
            }
            else
            {
                var parts = new List<string>();
                using var settings = new ManagementObjectSearcher("SELECT Name, InitialSize, MaximumSize FROM Win32_PageFileSetting");
                foreach (ManagementObject obj in settings.Get())
                {
                    var initial = Convert.ToInt32(obj["InitialSize"] ?? 0);
                    var maximum = Convert.ToInt32(obj["MaximumSize"] ?? 0);
                    if (initial > initialMb)
                        initialMb = initial;
                    if (maximum > maximumMb)
                        maximumMb = maximum;
                    parts.Add($"{obj["Name"]} initial {initial} MB / max {maximum} MB");
                }
                mode = parts.Count > 0 ? "Custom: " + string.Join("; ", parts) : "Custom or unknown";
            }
        }
        catch (Exception ex)
        {
            notes.Add("Could not read pagefile settings: " + ex.Message);
        }

        var media = "Unknown";
        try
        {
            var pagefilePath = pagefiles.Select(p => p.Name).FirstOrDefault(n => !string.IsNullOrWhiteSpace(n));
            var letter = DriveLetterFromPath(pagefilePath);
            if (letter is not null)
                media = ReadDisk(letter + ":\\Game.log").MediaType;
        }
        catch (Exception ex)
        {
            notes.Add("Could not tell whether the pagefile is on an SSD: " + ex.Message);
        }

        return DiagnosticRules.ApplyMemoryRules(new MemoryInfo
        {
            TotalRamGB = ramGb,
            Pagefiles = pagefiles,
            PagefileMode = mode,
            PagefileTotalMB = totalMb,
            PagefileInitialMB = initialMb,
            PagefileMaximumMB = maximumMb,
            PagefileMediaType = media,
            Notes = notes
        });
    }

    private DiskInfo ReadDisk(string? gameLogPath)
    {
        var notes = new List<string>();
        var letter = DriveLetterFromPath(gameLogPath);
        if (letter is null)
        {
            letter = DriveLetterFromDiscoveredInstall();
            if (letter is null)
            {
                letter = (Environment.GetEnvironmentVariable("SystemDrive") ?? "C:").TrimEnd(':').ToUpperInvariant();
                notes.Add($"Game.log not found, so the Windows drive ({letter}:) was checked instead.");
            }
            else
            {
                notes.Add($"Game.log not found, so the Star Citizen install drive ({letter}:) was checked instead.");
            }
        }

        double freeGb = -1, sizeGb = -1;
        try
        {
            using var searcher = new ManagementObjectSearcher($"SELECT FreeSpace, Size FROM Win32_LogicalDisk WHERE DeviceID = '{letter}:'");
            foreach (ManagementObject obj in searcher.Get())
            {
                freeGb = Math.Round(Convert.ToDouble(obj["FreeSpace"]) / (1024d * 1024d * 1024d), 1);
                sizeGb = Math.Round(Convert.ToDouble(obj["Size"]) / (1024d * 1024d * 1024d), 1);
                break;
            }
        }
        catch (Exception ex)
        {
            notes.Add("Could not read free space: " + ex.Message);
        }

        string media = "Unknown";
        string bus = "";
        uint? diskNumber = null;
        try
        {
            using var parts = new ManagementObjectSearcher($"ASSOCIATORS OF {{Win32_LogicalDisk.DeviceID='{letter}:'}} WHERE AssocClass=Win32_LogicalDiskToPartition");
            foreach (ManagementObject part in parts.Get())
            {
                diskNumber = Convert.ToUInt32(part["DiskIndex"]);
                break;
            }
        }
        catch { }

        try
        {
            var scope = new ManagementScope(@"\\.\root\Microsoft\Windows\Storage");
            scope.Connect();
            using var searcher = new ManagementObjectSearcher(scope, new ObjectQuery("SELECT DeviceId, MediaType, BusType, FriendlyName FROM MSFT_PhysicalDisk"));
            foreach (ManagementObject disk in searcher.Get())
            {
                if (diskNumber is not null && Convert.ToUInt32(disk["DeviceId"]) != diskNumber)
                    continue;
                media = Convert.ToUInt16(disk["MediaType"] ?? 0) switch
                {
                    3 => "HDD",
                    4 => "SSD",
                    5 => "SCM",
                    _ => media
                };
                bus = Convert.ToUInt16(disk["BusType"] ?? 0) switch
                {
                    17 => "NVMe",
                    11 => "SATA",
                    _ => bus
                };
                if (diskNumber is not null)
                    break;
            }
        }
        catch { }

        if ((media == "Unknown" || media == "Unspecified") && diskNumber is not null)
        {
            try
            {
                using var searcher = new ManagementObjectSearcher($"SELECT Model FROM Win32_DiskDrive WHERE Index = {diskNumber}");
                foreach (ManagementObject obj in searcher.Get())
                {
                    var model = Convert.ToString(obj["Model"]) ?? "";
                    if (Regex.IsMatch(model, "NVMe|SSD", RegexOptions.IgnoreCase))
                        media = "SSD";
                    if (Regex.IsMatch(model, "NVMe", RegexOptions.IgnoreCase))
                        bus = "NVMe";
                }
            }
            catch { }
        }

        return DiagnosticRules.ApplyDiskRules(new DiskInfo
        {
            DriveLetter = letter,
            MediaType = media,
            BusType = bus,
            FreeGB = freeGb,
            SizeGB = sizeGb,
            Notes = notes
        });
    }

    private List<GpuInfo> ReadGpus()
    {
        var list = new List<GpuInfo>();
        try
        {
            using var searcher = new ManagementObjectSearcher("SELECT Name, DriverVersion, DriverDate FROM Win32_VideoController");
            foreach (ManagementObject obj in searcher.Get())
            {
                var name = Convert.ToString(obj["Name"]) ?? "";
                if (GpuClassifier.IsVirtualAdapter(name))
                    continue;
                var vendor = GpuClassifier.DetectVendor(name);
                DateTime? driverDate = ParseCimDate(obj["DriverDate"]);
                var raw = new GpuInfo
                {
                    Name = name,
                    Vendor = vendor,
                    Kind = GpuClassifier.DetectKind(name, vendor),
                    DriverVersion = Convert.ToString(obj["DriverVersion"]) ?? "",
                    DriverDate = driverDate
                };
                list.Add(DiagnosticRules.ApplyGpuRules(raw, DateTime.Now));
            }
        }
        catch { }
        return list;
    }

    private List<PnpError> ReadPnpErrors()
    {
        var errors = new List<PnpError>();
        try
        {
            using var searcher = new ManagementObjectSearcher("SELECT Name, DeviceID, PNPClass, ConfigManagerErrorCode FROM Win32_PnPEntity");
            foreach (ManagementObject obj in searcher.Get())
            {
                var codeObj = obj["ConfigManagerErrorCode"];
                if (codeObj is null)
                    continue;
                var code = Convert.ToInt32(codeObj);
                if (code == 0)
                    continue;
                var name = Convert.ToString(obj["Name"]);
                if (string.IsNullOrWhiteSpace(name))
                    name = Convert.ToString(obj["DeviceID"]) ?? "Unknown device";
                errors.Add(new PnpError
                {
                    Name = name,
                    Class = Convert.ToString(obj["PNPClass"]) ?? "",
                    Code = code
                });
            }
        }
        catch { }
        return errors;
    }

    private static WindowsInfo ReadWindows()
    {
        var caption = "Unknown";
        var version = "";
        var build = "";
        var display = "";
        try
        {
            using var searcher = new ManagementObjectSearcher("SELECT Caption, Version, BuildNumber FROM Win32_OperatingSystem");
            foreach (ManagementObject obj in searcher.Get())
            {
                caption = Convert.ToString(obj["Caption"]) ?? "Unknown";
                version = Convert.ToString(obj["Version"]) ?? "";
                build = Convert.ToString(obj["BuildNumber"]) ?? "";
                break;
            }
        }
        catch { }

        try
        {
            using var key = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion");
            display = Convert.ToString(key?.GetValue("DisplayVersion")) ?? "";
            var ubr = key?.GetValue("UBR");
            if (ubr is not null && !string.IsNullOrEmpty(build))
                build = build + "." + ubr;
        }
        catch { }

        return new WindowsInfo
        {
            Caption = caption,
            Version = version,
            Build = build,
            DisplayVersion = display
        };
    }

    public static VcRedistInfo ReadVcRedist()
    {
        string[] paths =
        [
            @"SOFTWARE\Microsoft\VisualStudio\14.0\VC\Runtimes\x64",
            @"SOFTWARE\WOW6432Node\Microsoft\VisualStudio\14.0\VC\Runtimes\x64"
        ];
        foreach (var path in paths)
        {
            try
            {
                using var key = Registry.LocalMachine.OpenSubKey(path);
                if (key is null)
                    continue;
                if (Convert.ToInt32(key.GetValue("Installed") ?? 0) == 1)
                {
                    return new VcRedistInfo
                    {
                        Installed = true,
                        Version = Convert.ToString(key.GetValue("Version")) ?? "",
                        Status = "OK"
                    };
                }
            }
            catch { }
        }
        return new VcRedistInfo { Installed = false, Status = "Missing" };
    }

    private void ReadLauncherHints(HashSet<string> roots, HashSet<string> channels)
    {
        try
        {
            foreach (var text in ReadLauncherTexts())
            {
                try
                {
                    foreach (var channel in InstallFolderDiscovery.ParseLauncherText(text))
                    {
                        channels.Add(channel);
                        UserFolderFinder.AddRootFromPath(channel, roots, channels);
                    }
                    foreach (Match match in Regex.Matches(text, "\"(libraryFolder|library_folder|installFolder|installPath|gameFolder)\"\\s*:\\s*\"([^\"]+)\"", RegexOptions.IgnoreCase))
                        UserFolderFinder.AddRootFromPath(InstallFolderDiscovery.UnescapeWindowsPath(match.Groups[2].Value), roots, channels);
                }
                catch { }
            }
        }
        catch { }
    }

    private void ReadRegistryHints(HashSet<string> roots, HashSet<string> channels)
    {
        (RegistryKey hive, string path)[] keys =
        [
            (Registry.LocalMachine, @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall"),
            (Registry.LocalMachine, @"SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall"),
            (Registry.CurrentUser, @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall")
        ];
        foreach (var (hive, path) in keys)
        {
            try
            {
                using var uninstall = hive.OpenSubKey(path);
                if (uninstall is null)
                    continue;
                foreach (var subName in uninstall.GetSubKeyNames())
                {
                    try
                    {
                        using var sub = uninstall.OpenSubKey(subName);
                        if (sub is null)
                            continue;
                        var display = Convert.ToString(sub.GetValue("DisplayName")) ?? "";
                        var publisher = Convert.ToString(sub.GetValue("Publisher")) ?? "";
                        if (!Regex.IsMatch(display, "Star Citizen|Roberts Space Industries", RegexOptions.IgnoreCase) &&
                            !Regex.IsMatch(publisher, "Roberts Space Industries|Cloud Imperium", RegexOptions.IgnoreCase))
                            continue;
                        foreach (var prop in new[] { "InstallLocation", "DisplayIcon", "InstallSource", "UninstallString" })
                        {
                            var val = Convert.ToString(sub.GetValue(prop));
                            if (!string.IsNullOrWhiteSpace(val))
                                UserFolderFinder.AddRootFromPath(val, roots, channels);
                        }
                    }
                    catch { }
                }
            }
            catch { }
        }
    }

    private void ReadGameLogHints(string? gameLogPath, HashSet<string> roots, HashSet<string> channels)
    {
        if (string.IsNullOrWhiteSpace(gameLogPath) || !File.Exists(gameLogPath))
            return;
        try
        {
            foreach (var line in GameLogAnalyzer.ReadLinesShared(gameLogPath))
            {
                if (!Regex.IsMatch(line, @"[A-Za-z]:[\\/].*StarCitizen", RegexOptions.IgnoreCase))
                    continue;
                foreach (Match match in Regex.Matches(line, @"[A-Za-z]:[\\/][^""\r\n<>|*?]*?StarCitizen(?![A-Za-z0-9])([\\/][^\\/\s""']+)?", RegexOptions.IgnoreCase))
                    UserFolderFinder.AddRootFromPath(match.Value, roots, channels);
            }
        }
        catch { }

        try
        {
            var safe = PathSanitizer.Sanitize(gameLogPath);
            if (safe is null)
                return;
            var dir = Path.GetDirectoryName(safe);
            if (!string.IsNullOrEmpty(dir) && !Path.GetFileName(dir).Equals("crashes", StringComparison.OrdinalIgnoreCase))
                channels.Add(dir);
        }
        catch { }
    }

    private void ReadProcessHints(HashSet<string> roots, HashSet<string> channels)
    {
        try
        {
            var proc = Process.GetProcessesByName("StarCitizen").FirstOrDefault();
            var path = proc?.MainModule?.FileName;
            var safe = PathSanitizer.Sanitize(path);
            if (safe is null)
                return;
            var dir = Path.GetDirectoryName(safe);
            if (!string.IsNullOrEmpty(dir))
                channels.Add(dir);
            UserFolderFinder.AddRootFromPath(safe, roots, channels);
        }
        catch { }
    }

    private static List<string> GetFixedDriveLetters()
    {
        var drives = new List<string> { "C", "D", "E", "F" };
        try
        {
            foreach (var drive in DriveInfo.GetDrives())
            {
                if (drive.DriveType == DriveType.Fixed && drive.IsReady)
                {
                    var letter = drive.Name.Substring(0, 1).ToUpperInvariant();
                    if (!drives.Contains(letter))
                        drives.Add(letter);
                }
            }
        }
        catch { }
        return drives;
    }

    private IReadOnlyList<string> ReadLauncherTexts()
    {
        var texts = new List<string>();
        try
        {
            var appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
            string[] files =
            [
                Path.Combine(appData, "rsilauncher", "settings.json"),
                Path.Combine(appData, "rsilauncher", "logs", "log.log")
            ];
            foreach (var file in files)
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

    private string? DriveLetterFromDiscoveredInstall()
    {
        foreach (var channel in InstallFolderDiscovery.DiscoverChannelFolders(GetFixedDriveLetters(), ReadLauncherTexts(), gameLogPath: null))
        {
            try
            {
                if (Directory.Exists(channel) || File.Exists(Path.Combine(channel, "Game.log")))
                    return DriveLetterFromPath(channel);
            }
            catch { }
        }
        return null;
    }

    private static string? DriveLetterFromPath(string? path)
    {
        if (string.IsNullOrWhiteSpace(path) || path.Length < 2 || path[1] != ':')
            return null;
        return char.ToUpperInvariant(path[0]).ToString();
    }

    private static DateTime? ParseCimDate(object? value)
    {
        if (value is null)
            return null;
        if (value is DateTime dt)
            return dt;
        var text = Convert.ToString(value);
        if (string.IsNullOrWhiteSpace(text))
            return null;
        try { return ManagementDateTimeConverter.ToDateTime(text); }
        catch { }
        return DateTime.TryParse(text, out var parsed) ? parsed : null;
    }

    private void LogStep(string message, string level = "INFO") => Log?.Invoke(message, level);
}
