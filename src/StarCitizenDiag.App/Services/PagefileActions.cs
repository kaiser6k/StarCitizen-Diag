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

        var script = BuildSetScript(recommendation.TargetDriveLetter!, recommendation.InitialMB, recommendation.MaximumMB);
        if (!RunElevatedPowerShell(script, "set recommended pagefile"))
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

        var script =
            "$ErrorActionPreference = 'Stop'\r\n" +
            "$cs = Get-WmiObject -Class Win32_ComputerSystem -EnableAllPrivileges\r\n" +
            "$cs.AutomaticManagedPagefile = $true\r\n" +
            "[void]$cs.Put()\r\n";
        if (!RunElevatedPowerShell(script, "restore automatic pagefile"))
            return;

        _log("Pagefile restored to Windows System Managed (Automatic).", "OK");
        MessageBox.Show(_owner,
            "Windows is set back to Automatic pagefile management.\n\nPlease restart Windows so the change takes effect.",
            ToolInfo.ProductName,
            MessageBoxButton.OK,
            MessageBoxImage.Information);
    }

    private static string BuildSetScript(string driveLetter, int initialMb, int maximumMb)
    {
        var letter = driveLetter.Trim().TrimEnd(':').ToUpperInvariant();
        var sb = new StringBuilder();
        sb.AppendLine("$ErrorActionPreference = 'Stop'");
        sb.AppendLine("$cs = Get-WmiObject -Class Win32_ComputerSystem -EnableAllPrivileges");
        sb.AppendLine("$cs.AutomaticManagedPagefile = $false");
        sb.AppendLine("[void]$cs.Put()");
        sb.AppendLine("Get-WmiObject -Class Win32_PageFileSetting | ForEach-Object { $_.Delete() }");
        sb.AppendLine("Set-WmiInstance -Class Win32_PageFileSetting -Arguments @{");
        sb.AppendLine("  Name = '" + letter + ":\\pagefile.sys'");
        sb.AppendLine("  InitialSize = [uint32]" + initialMb);
        sb.AppendLine("  MaximumSize = [uint32]" + maximumMb);
        sb.AppendLine("} | Out-Null");
        return sb.ToString();
    }

    private bool RunElevatedPowerShell(string script, string label)
    {
        var path = Path.Combine(Path.GetTempPath(), "StarCitizen-Diag-pagefile-" + Guid.NewGuid().ToString("N") + ".ps1");
        try
        {
            File.WriteAllText(path, script);
            var powershell = Path.Combine(Environment.SystemDirectory, @"WindowsPowerShell\v1.0\powershell.exe");
            var start = new ProcessStartInfo
            {
                FileName = powershell,
                Arguments = "-NoProfile -ExecutionPolicy Bypass -File \"" + path + "\"",
                UseShellExecute = true,
                WindowStyle = ProcessWindowStyle.Hidden
            };
            if (!WindowsScanner.IsAdministrator())
                start.Verb = "runas";

            using var process = Process.Start(start);
            if (process is null)
            {
                _log("Could not start PowerShell to " + label + ".", "ERROR");
                return false;
            }

            process.WaitForExit();
            if (process.ExitCode != 0)
            {
                _log("PowerShell " + label + " exited with code " + process.ExitCode + ".", "ERROR");
                MessageBox.Show(_owner,
                    "Windows did not apply the pagefile change.\n\nIf a permission prompt appeared, click Yes. Then try again.",
                    ToolInfo.ProductName,
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);
                return false;
            }

            return true;
        }
        catch (Exception ex)
        {
            _log("Could not " + label + ": " + ex.Message, "ERROR");
            MessageBox.Show(_owner,
                "The pagefile change was cancelled or failed.\n\n" + ex.Message,
                ToolInfo.ProductName,
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
            return false;
        }
        finally
        {
            try { if (File.Exists(path)) File.Delete(path); } catch { }
        }
    }
}
