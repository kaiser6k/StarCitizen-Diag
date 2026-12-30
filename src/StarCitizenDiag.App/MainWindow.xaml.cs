using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Microsoft.Win32;
using StarCitizenDiag.App.Services;
using StarCitizenDiag.Core;

namespace StarCitizenDiag.App;

public partial class MainWindow : Window
{
    private readonly WindowsScanner _scanner = new();
    private readonly FixActions _fixes;
    private readonly PagefileActions _pagefile;
    private ScanResult? _lastScan;
    private string? _selectedGameLog;
    private bool _keepSelectedLog;
    private IReadOnlyList<PagefileDriveCandidate> _pagefileDrives = Array.Empty<PagefileDriveCandidate>();
    private PagefileRecommendation? _pagefileRecommendation;

    public MainWindow()
    {
        InitializeComponent();
        _fixes = new FixActions(this, Log);
        _pagefile = new PagefileActions(this, Log);
        _scanner.Log = Log;
        var admin = WindowsScanner.IsAdministrator() ? "Administrator" : "Standard user";
        Log($"Tool started. Running as {admin}.", "INFO");
        StatusText.Text = $"Ready. Running as {admin}. Click Run Full Scan.";
    }

    private async void Scan_Click(object sender, RoutedEventArgs e) => await RunScanAsync(_keepSelectedLog);

    private async void BrowseGameLog_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog
        {
            Title = "Select Star Citizen Game.log",
            Filter = "Log files (*.log)|*.log|All files (*.*)|*.*",
            FileName = "Game.log"
        };
        var guess = @"C:\Program Files\Roberts Space Industries\StarCitizen\LIVE";
        if (Directory.Exists(guess))
            dialog.InitialDirectory = guess;
        if (dialog.ShowDialog(this) == true)
        {
            _selectedGameLog = dialog.FileName;
            _keepSelectedLog = true;
            Log("Selected Game.log: " + dialog.FileName, "INFO");
            await RunScanAsync(keepSelected: true);
        }
    }

    private async Task RunScanAsync(bool keepSelected)
    {
        ScanButton.IsEnabled = false;
        ScanProgress.Visibility = Visibility.Visible;
        StatusText.Text = "Scanning... this only reads information.";
        try
        {
            var selected = _selectedGameLog;
            var scan = await Task.Run(() => _scanner.RunFullScan(selected, keepSelected));
            var drives = await Task.Run(() => _scanner.ReadPagefileDrives());
            _lastScan = scan;
            _selectedGameLog = scan.GameLog.Path ?? _selectedGameLog;
            _pagefileDrives = drives;
            ApplyScan(scan);
            StatusText.Text = "Scan complete. Green = Looks Good, Yellow = Warning, Red = Issue Found.";
        }
        catch (Exception ex)
        {
            Log("Scan error: " + ex.Message, "ERROR");
            StatusText.Text = "Scan failed. See the activity log.";
        }
        finally
        {
            ScanProgress.Visibility = Visibility.Collapsed;
            ScanButton.IsEnabled = true;
        }
    }

    private void ApplyScan(ScanResult scan)
    {
        ApplyCard(CardStatusBuilder.GameLog(scan.GameLog), GameLogPill, GameLogPillText, GameLogHeadline, GameLogBody);
        ApplyCard(CardStatusBuilder.Memory(scan.Memory), MemoryPill, MemoryPillText, MemoryHeadline, MemoryBody);
        _pagefileRecommendation = PagefileAdvisor.Recommend(scan.Memory.TotalRamGB, _pagefileDrives, scan.Disk.DriveLetter);
        MemoryRecommend.Text = _pagefileRecommendation.DisplayText;
        ApplyCard(CardStatusBuilder.Storage(scan.Disk), StoragePill, StoragePillText, StorageHeadline, StorageBody);
        ApplyCard(CardStatusBuilder.Graphics(scan.Gpus, scan.PnpErrors), GpuPill, GpuPillText, GpuHeadline, GpuBody);
        ApplyCard(CardStatusBuilder.WindowsVc(scan.Windows, scan.VcRedist), WindowsPill, WindowsPillText, WindowsHeadline, WindowsBody);
        ApplyCard(CardStatusBuilder.UserFolders(scan.UserFolders), UserPill, UserPillText, UserHeadline, UserBody);
    }

    private static void ApplyCard(CardStatus status, Border pill, TextBlock pillText, TextBlock headline, TextBlock body)
    {
        pillText.Text = status.Label;
        headline.Text = status.Headline;
        body.Text = status.Body;
        var (bg, fg) = status.Light switch
        {
            TrafficLight.Good => ("#1F3D2A", "#60C878"),
            TrafficLight.Warning => ("#3D3420", "#F0BE50"),
            TrafficLight.Issue => ("#3D2222", "#F06464"),
            _ => ("#303542", "#E2E5EC")
        };
        pill.Background = (Brush)new BrushConverter().ConvertFromString(bg)!;
        pillText.Foreground = (Brush)new BrushConverter().ConvertFromString(fg)!;
    }

    private async void CopyDiscord_Click(object sender, RoutedEventArgs e)
    {
        Log("Copy for Discord requested.", "INFO");
        if (_lastScan is null)
        {
            Log("No scan yet, running a full scan before building the report.", "INFO");
            await RunScanAsync(_keepSelectedLog);
        }
        if (_lastScan is null)
        {
            MessageBox.Show(this, "The Discord report could not be built. Run Full Scan again and check the activity log.",
                ToolInfo.ProductName, MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        string report;
        try
        {
            report = DiscordReportBuilder.Build(_lastScan, CurrentPrivacy());
        }
        catch (Exception ex)
        {
            Log("Could not build the report: " + ex.Message, "ERROR");
            return;
        }

        try
        {
            Clipboard.SetText(report);
            Log("Discord report copied to clipboard (usernames and home paths removed).", "OK");
            StatusText.Text = "Copied to clipboard! Paste into Discord with Ctrl+V.";
            MessageBox.Show(this, "Copied to clipboard! Paste into Discord with Ctrl+V.\n\n" + report,
                ToolInfo.ProductName, MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (Exception ex)
        {
            Log("Clipboard copy failed: " + ex.Message, "ERROR");
            var desktop = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
            var path = Path.Combine(desktop, "StarCitizen-Discord-Report.txt");
            try
            {
                File.WriteAllText(path, report);
                MessageBox.Show(this, "Could not copy to the clipboard. The report was saved to:\n" + path,
                    ToolInfo.ProductName, MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch
            {
                MessageBox.Show(this, "Here is the report. Select it and copy it manually:\n\n" + report,
                    ToolInfo.ProductName, MessageBoxButton.OK, MessageBoxImage.Information);
            }
        }
    }

    private void Help_Click(object sender, RoutedEventArgs e)
        => new HelpWindow { Owner = this }.ShowDialog();

    private async void ReportBug_Click(object sender, RoutedEventArgs e)
    {
        Log("Report Bug / Send Log requested. Nothing is uploaded automatically.", "INFO");
        if (_lastScan is null)
        {
            Log("No scan yet, running a full scan before building the redacted bug report.", "INFO");
            await RunScanAsync(_keepSelectedLog);
        }

        IReadOnlyList<string> lines = Array.Empty<string>();
        var path = _lastScan?.GameLog.Path ?? _selectedGameLog;
        if (!string.IsNullOrWhiteSpace(path) && File.Exists(path))
        {
            try
            {
                lines = GameLogAnalyzer.ReadLinesShared(path);
            }
            catch (Exception ex)
            {
                Log("Could not re-read Game.log for the bug report: " + ex.Message, "WARN");
            }
        }

        try
        {
            new BugReportWindow(_lastScan, CurrentPrivacy(), lines, Log) { Owner = this }.ShowDialog();
        }
        catch (Exception ex)
        {
            Log("Bug report window error: " + ex.Message, "ERROR");
        }
    }

    private void Shader_Click(object sender, RoutedEventArgs e)
    {
        try { _fixes.ClearShaderCache(); }
        catch (Exception ex) { Log("Shader cache error: " + ex.Message, "ERROR"); }
    }

    private void AutoFix_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var analysis = _lastScan?.GameLog;
            var path = _selectedGameLog ?? analysis?.Path;
            new CrashAutoFixWindow(path, analysis, Log) { Owner = this }.ShowDialog();
        }
        catch (Exception ex)
        {
            Log("Auto-Fix error: " + ex.Message, "ERROR");
        }
    }

    private void Drivers_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            Log("Download & Update Drivers opened.", "INFO");
            var gpus = _lastScan?.Gpus ?? Array.Empty<GpuInfo>();
            var pnp = _lastScan?.PnpErrors ?? Array.Empty<PnpError>();
            if (_lastScan is null)
            {
                var fresh = _scanner.RunFullScan(_selectedGameLog, _keepSelectedLog);
                _lastScan = fresh;
                ApplyScan(fresh);
                gpus = fresh.Gpus;
                pnp = fresh.PnpErrors;
            }
            new DriverUpdateWindow(_fixes, gpus, pnp) { Owner = this }.ShowDialog();
        }
        catch (Exception ex)
        {
            Log("Driver page error: " + ex.Message, "ERROR");
        }
    }

    private void Vc_Click(object sender, RoutedEventArgs e)
    {
        try { _fixes.InstallOrRepairVcRedist(); }
        catch (Exception ex) { Log("Visual C++ error: " + ex.Message, "ERROR"); }
    }

    private void Repair_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            if (_fixes.RunSystemRepair())
                Close();
        }
        catch (Exception ex)
        {
            Log("System repair error: " + ex.Message, "ERROR");
        }
    }

    private void UserReset_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var users = _fixes.BackupAndResetUserFolder(() => _scanner.FindUserFolders(_selectedGameLog ?? _lastScan?.GameLog.Path));
            if (_lastScan is not null)
            {
                _lastScan = new ScanResult
                {
                    Time = _lastScan.Time,
                    GameLog = _lastScan.GameLog,
                    Memory = _lastScan.Memory,
                    Disk = _lastScan.Disk,
                    Gpus = _lastScan.Gpus,
                    Windows = _lastScan.Windows,
                    VcRedist = _lastScan.VcRedist,
                    Admin = _lastScan.Admin,
                    PnpErrors = _lastScan.PnpErrors,
                    UserFolders = users
                };
                ApplyScan(_lastScan);
            }
        }
        catch (Exception ex)
        {
            Log("USER folder reset error: " + ex.Message, "ERROR");
        }
    }

    private void VirusTotal_Click(object sender, RoutedEventArgs e)
    {
        try { _fixes.VerifyOnVirusTotal(); }
        catch (Exception ex) { Log("VirusTotal error: " + ex.Message, "ERROR"); }
    }

    private void Pagefile_Click(object sender, RoutedEventArgs e)
    {
        try { _fixes.OpenPagefileSettings(); }
        catch (Exception ex) { Log("Pagefile settings error: " + ex.Message, "ERROR"); }
    }

    private void SetPagefile_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var recommendation = EnsurePagefileRecommendation();
            if (recommendation is null)
                return;
            _pagefile.SetRecommended(recommendation);
        }
        catch (Exception ex)
        {
            Log("Set Recommended Pagefile error: " + ex.Message, "ERROR");
        }
    }

    private void RestorePagefile_Click(object sender, RoutedEventArgs e)
    {
        try { _pagefile.RestoreAutomatic(_pagefileRecommendation); }
        catch (Exception ex) { Log("Restore Automatic Pagefile error: " + ex.Message, "ERROR"); }
    }

    private PagefileRecommendation? EnsurePagefileRecommendation()
    {
        if (_pagefileRecommendation is not null)
            return _pagefileRecommendation;

        Log("No scan yet, reading RAM and SSD free space for the pagefile recommendation.", "INFO");
        var scan = _scanner.RunFullScan(_selectedGameLog, _keepSelectedLog);
        _lastScan = scan;
        _pagefileDrives = _scanner.ReadPagefileDrives();
        ApplyScan(scan);
        return _pagefileRecommendation;
    }

    private void Storage_Click(object sender, RoutedEventArgs e)
    {
        try { _fixes.OpenStorageSettings(); }
        catch (Exception ex) { Log("Storage settings error: " + ex.Message, "ERROR"); }
    }

    private void UserScan_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            Log("Scan USER Folder requested.", "INFO");
            StatusText.Text = "Scanning for Star Citizen USER folders...";
            var users = _scanner.FindUserFolders(_selectedGameLog ?? _lastScan?.GameLog.Path);
            if (_lastScan is not null)
            {
                _lastScan = new ScanResult
                {
                    Time = _lastScan.Time,
                    GameLog = _lastScan.GameLog,
                    Memory = _lastScan.Memory,
                    Disk = _lastScan.Disk,
                    Gpus = _lastScan.Gpus,
                    Windows = _lastScan.Windows,
                    VcRedist = _lastScan.VcRedist,
                    Admin = _lastScan.Admin,
                    PnpErrors = _lastScan.PnpErrors,
                    UserFolders = users
                };
                ApplyScan(_lastScan);
            }
            else
            {
                ApplyCard(CardStatusBuilder.UserFolders(users), UserPill, UserPillText, UserHeadline, UserBody);
            }

            if (users.Count == 0)
                Log("No USER folder found.", "WARN");
            else
            {
                foreach (var user in users)
                {
                    var kb = user.HasCustomKeybinds ? "custom keybind files found" : "no custom keybind files";
                    Log($"USER folder: {user.Path} ({user.SizeMB} MB, {kb})", "INFO");
                }
            }
            StatusText.Text = "USER folder scan complete. This scan only reads the folder.";
        }
        catch (Exception ex)
        {
            Log("USER folder scan error: " + ex.Message, "ERROR");
        }
    }

    private static PrivacyContext CurrentPrivacy() => new()
    {
        UserProfile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
        UserName = Environment.UserName,
        ComputerName = Environment.MachineName
    };

    private void Log(string message, string level)
    {
        var line = $"[{DateTime.Now:HH:mm:ss}] [{level}] {message}";
        if (!Dispatcher.CheckAccess())
        {
            Dispatcher.Invoke(() => Log(message, level));
            return;
        }
        LogBox.AppendText(line + Environment.NewLine);
        LogBox.ScrollToEnd();
    }
}
