using System.Windows;
using StarCitizenDiag.App.Services;
using StarCitizenDiag.Core;

namespace StarCitizenDiag.App;

public partial class CrashAutoFixWindow : Window
{
    private readonly CrashAutoFixService _service;
    private readonly Action<string, string> _log;
    private readonly string? _gameLogPath;
    private bool _running;
    private bool _eacOnly;

    public CrashAutoFixWindow(string? gameLogPath, GameLogAnalysis? analysis, Action<string, string> log)
    {
        InitializeComponent();
        _gameLogPath = gameLogPath;
        _log = log;
        _service = new CrashAutoFixService(log);

        var plan = CrashAutoFixPlanner.Plan(analysis);
        ShaderCheck.IsChecked = plan.ClearShaderCache;
        EacCheck.IsChecked = plan.RepairEasyAntiCheat;
        RepairCheck.IsChecked = plan.WindowsSystemRepair;
        VerifyCheck.IsChecked = plan.OpenRsiLauncherToVerify;
        ReasonText.Text = plan.Reason;
        log("Auto-Fix Crash Issues opened.", "INFO");
    }

    private async void Start_Click(object sender, RoutedEventArgs e)
    {
        _eacOnly = false;
        await RunSelectedStepsAsync(shader: ShaderCheck.IsChecked == true,
            eac: EacCheck.IsChecked == true,
            repair: RepairCheck.IsChecked == true,
            verify: VerifyCheck.IsChecked == true);
    }

    private async void Retry_Click(object sender, RoutedEventArgs e)
    {
        if (_eacOnly)
        {
            await RunSelectedStepsAsync(shader: false, eac: true, repair: false, verify: false);
            return;
        }

        await RunSelectedStepsAsync(shader: ShaderCheck.IsChecked == true,
            eac: EacCheck.IsChecked == true,
            repair: RepairCheck.IsChecked == true,
            verify: VerifyCheck.IsChecked == true);
    }

    private async void EacOnly_Click(object sender, RoutedEventArgs e)
    {
        _eacOnly = true;
        ShaderCheck.IsChecked = false;
        EacCheck.IsChecked = true;
        RepairCheck.IsChecked = false;
        VerifyCheck.IsChecked = false;
        await RunSelectedStepsAsync(shader: false, eac: true, repair: false, verify: false);
    }

    private async Task RunSelectedStepsAsync(bool shader, bool eac, bool repair, bool verify)
    {
        if (_running)
            return;

        if (!shader && !eac && !repair && !verify)
        {
            MessageBox.Show(this, "Check at least one fix, then click Start Fix.", "Auto-Fix Crash Issues",
                MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        if ((shader || eac) && WindowsScanner.IsGameOrLauncherRunning())
        {
            var choice = MessageBox.Show(this,
                "Star Citizen or the RSI Launcher is still running.\n\nYes = try to close them cleanly now\nNo = I will close them myself, then click Retry",
                "Please close Star Citizen first",
                MessageBoxButton.YesNo,
                MessageBoxImage.Question);
            if (choice != MessageBoxResult.Yes)
            {
                PauseForClose("Please close Star Citizen and the RSI Launcher, then click Retry.");
                return;
            }

            if (!_service.TryCloseGameAndLauncher())
            {
                PauseForClose("Star Citizen or the RSI Launcher is still open. Close both completely (check Task Manager), then click Retry.");
                return;
            }
        }

        RetryButton.Visibility = Visibility.Collapsed;
        _running = true;
        StartButton.IsEnabled = false;
        EacOnlyButton.IsEnabled = false;
        RetryButton.IsEnabled = false;
        FinalCard.Visibility = Visibility.Collapsed;
        _log("Auto-Fix Crash Issues started.", "INFO");

        try
        {
            if (shader)
            {
                ShaderStatus.Text = "Working...";
                var summary = await Task.Run(() => _service.ClearShaderCacheAutomatic());
                ShaderStatus.Text = "✓ Done  " + summary;
            }

            if (eac)
            {
                EacStatus.Text = "Working... Windows may ask for Administrator permission.";
                var summary = await Task.Run(() => _service.RepairEasyAntiCheat(_gameLogPath));
                EacStatus.Text = summary.Contains("not found", StringComparison.OrdinalIgnoreCase) ||
                                 summary.Contains("Could not", StringComparison.OrdinalIgnoreCase)
                    ? summary
                    : "✓ Done  " + summary;
            }

            if (repair)
            {
                RepairStatus.Text = "Working... a visible window will run sfc and DISM. This can take 10-30 minutes.";
                await Task.Run(() => _service.RunSystemRepairVisible());
                RepairStatus.Text = "✓ Done  Windows System Repair was started in a visible window. Wait until it says Done.";
            }

            if (verify)
            {
                VerifyStatus.Text = "Working...";
                var summary = await Task.Run(() => _service.OpenRsiLauncher());
                VerifyStatus.Text = "✓ Done  " + summary;
                FinalCard.Visibility = Visibility.Visible;
            }

            _log("Auto-Fix Crash Issues finished.", "OK");
        }
        catch (Exception ex)
        {
            _log("Auto-Fix error: " + ex.Message, "ERROR");
            MessageBox.Show(this, "Auto-Fix hit a problem:\n\n" + ex.Message, "Auto-Fix Crash Issues",
                MessageBoxButton.OK, MessageBoxImage.Error);
        }
        finally
        {
            _running = false;
            StartButton.IsEnabled = true;
            EacOnlyButton.IsEnabled = true;
            RetryButton.IsEnabled = true;
        }
    }

    private void PauseForClose(string message)
    {
        RetryButton.Visibility = Visibility.Visible;
        _log("Auto-Fix paused: " + message, "WARN");
        MessageBox.Show(this, message, "Still running", MessageBoxButton.OK, MessageBoxImage.Information);
    }

    private void Close_Click(object sender, RoutedEventArgs e) => Close();
}
