using System.Diagnostics;
using System.Runtime.Versioning;
using System.Text;
using System.Windows;
using StarCitizenDiag.Core;

namespace StarCitizenDiag.App.Services;

[SupportedOSPlatform("windows")]
public sealed class PagefileActions
{
    private readonly Window _owner;
    private readonly Action<string, string> _log;

    public PagefileActions(Window owner, Action<string, string> log)
    {
        _owner = owner;
        _log = log;
    }

    public void SetRecommended(PagefileRecommendation recommendation)
    {
        _log("Set Recommended Pagefile requested.", "INFO");
        if (recommendation.UseSystemManaged)
        {
            RestoreAutomatic(recommendation, fromRecommended: true);
            return;
        }

        if (!recommendation.CanApply || string.IsNullOrWhiteSpace(recommendation.TargetDriveLetter))
        {
            MessageBox.Show(_owner,
                recommendation.BlockReason.Length > 0
                    ? recommendation.BlockReason
                    : "A safe SSD pagefile recommendation is not available yet. Run Full Scan first.",
                "Cannot set pagefile",
                MessageBoxButton.OK,
                MessageBoxImage.Information);
            _log("Set Recommended Pagefile blocked: " + recommendation.BlockReason, "WARN");
            return;
        }

        var ram = recommendation.DetectedRamGB > 0 ? recommendation.DetectedRamGB.ToString("0.0") + " GB" : "unknown";
        var free = recommendation.TargetFreeGB >= 0 ? recommendation.TargetFreeGB.ToString("0.0") + " GB" : "unknown";
        var msg =
            "Set the recommended Windows pagefile for this PC?\n\n" +
            "Detected RAM: " + ram + "\n" +
            "Target drive: " + recommendation.TargetDriveLetter + ": (SSD)\n" +
            "Free space on that SSD: " + free + "\n" +
            "Initial size: " + recommendation.InitialMB + " MB\n" +
            "Maximum size: " + recommendation.MaximumMB + " MB\n\n" +
            "Windows may ask for Administrator permission.\n" +
            "You must restart Windows for the new pagefile size to take effect.\n\n" +
            "Continue?";
        if (MessageBox.Show(_owner, msg, "Set Recommended Pagefile?", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes)
        {
            _log("Set Recommended Pagefile cancelled by user.", "INFO");
            return;
        }

        var resultPath = NewTempPath(".txt");
        var script = PagefileScriptBuilder.BuildSetCustomScript(
            recommendation.TargetDriveLetter!,
            recommendation.InitialMB,
            recommendation.MaximumMB,
            resultPath);
        if (!RunElevatedPowerShell(script, resultPath, "set recommended pagefile"))
            return;

        _log($"Pagefile set to {recommendation.InitialMB} MB initial / {recommendation.MaximumMB} MB max on {recommendation.TargetDriveLetter}:.", "OK");
        MessageBox.Show(_owner,
            "The recommended pagefile was saved.\n\nPlease restart Windows so the new size takes effect.\n\nIf you ever want the Windows default back, click Restore Automatic.",
            ToolInfo.ProductName,
            MessageBoxButton.OK,
            MessageBoxImage.Information);
    }

    public void RestoreAutomatic(PagefileRecommendation? recommendation = null, bool fromRecommended = false)
    {
        _log(fromRecommended ? "Recommended pagefile is Windows Automatic." : "Restore Automatic Pagefile requested.", "INFO");
        var extra = recommendation is { UseSystemManaged: true }
            ? "This PC has enough RAM that Windows System Managed (Automatic) is the recommended setting.\n\n"
            : "";
        var msg = extra +
                  "Restore the Windows default pagefile (System Managed / Automatic)?\n\n" +
                  "Windows may ask for Administrator permission.\n" +
                  "You must restart Windows for the change to take effect.\n\n" +
                  "Continue?";
        if (MessageBox.Show(_owner, msg, "Restore Automatic Pagefile?", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes)
        {
            _log("Restore Automatic Pagefile cancelled by user.", "INFO");
            return;
        }

        var resultPath = NewTempPath(".txt");
        var script = PagefileScriptBuilder.BuildRestoreAutomaticScript(resultPath);
        if (!RunElevatedPowerShell(script, resultPath, "restore automatic pagefile"))
            return;

        _log("Pagefile restored to Windows System Managed (Automatic).", "OK");
        MessageBox.Show(_owner,
            "Windows is set back to Automatic pagefile management.\n\nPlease restart Windows so the change takes effect.",
            ToolInfo.ProductName,
            MessageBoxButton.OK,
            MessageBoxImage.Information);
    }

    private bool RunElevatedPowerShell(string script, string resultPath, string label)
    {
        var scriptPath = NewTempPath(".ps1");
        try
        {
            File.WriteAllText(scriptPath, script, new UTF8Encoding(encoderShouldEmitUTF8Identifier: true));
            var powershell = Path.Combine(Environment.SystemDirectory, @"WindowsPowerShell\v1.0\powershell.exe");
            var start = new ProcessStartInfo
            {
                FileName = powershell,
                Arguments = "-NoProfile -ExecutionPolicy Bypass -File \"" + scriptPath + "\"",
                UseShellExecute = true,
                Verb = "runas",
                WindowStyle = ProcessWindowStyle.Hidden,
                RedirectStandardOutput = false,
                RedirectStandardError = false,
                RedirectStandardInput = false
            };

            using var process = Process.Start(start);
            if (process is null)
            {
                _log("Could not start PowerShell to " + label + ".", "ERROR");
                ShowError("Windows could not start the Administrator helper for the pagefile change.");
                return false;
            }

            process.WaitForExit();
            var resultText = ReadResultFile(resultPath);
            if (process.ExitCode != 0 || !string.Equals(resultText, "OK", StringComparison.OrdinalIgnoreCase))
            {
                var detail = string.IsNullOrWhiteSpace(resultText)
                    ? "PowerShell exited with code " + process.ExitCode + "."
                    : resultText;
                _log("PowerShell " + label + " failed: " + detail, "ERROR");
                ShowError("Windows did not apply the pagefile change.\n\n" + detail);
                return false;
            }

            return true;
        }
        catch (Exception ex)
        {
            _log("Could not " + label + ": " + ex.Message, "ERROR");
            ShowError("The pagefile change was cancelled or failed.\n\n" + ex.Message);
            return false;
        }
        finally
        {
            TryDelete(scriptPath);
            TryDelete(resultPath);
        }
    }

    private void ShowError(string message)
        => MessageBox.Show(_owner, message, ToolInfo.ProductName, MessageBoxButton.OK, MessageBoxImage.Warning);

    private static string NewTempPath(string extension)
        => Path.Combine(Path.GetTempPath(), "StarCitizen-Diag-pagefile-" + Guid.NewGuid().ToString("N") + extension);

    private static string ReadResultFile(string path)
    {
        try
        {
            if (!File.Exists(path))
                return "";
            return File.ReadAllText(path).Trim().Trim('\uFEFF');
        }
        catch
        {
            return "";
        }
    }

    private static void TryDelete(string path)
    {
        try { if (File.Exists(path)) File.Delete(path); } catch { }
    }
}
