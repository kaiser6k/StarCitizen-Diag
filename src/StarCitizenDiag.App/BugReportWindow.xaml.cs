using System.Diagnostics;
using System.Windows;
using Microsoft.Win32;
using StarCitizenDiag.Core;

namespace StarCitizenDiag.App;

public partial class BugReportWindow : Window
{
    private readonly ScanResult? _scan;
    private readonly PrivacyContext _privacy;
    private readonly IReadOnlyList<string> _gameLogLines;
    private readonly Action<string, string>? _log;

    public BugReportWindow(
        ScanResult? scan,
        PrivacyContext privacy,
        IReadOnlyList<string>? gameLogLines,
        Action<string, string>? log = null)
    {
        InitializeComponent();
        _scan = scan;
        _privacy = privacy;
        _gameLogLines = gameLogLines ?? Array.Empty<string>();
        _log = log;
        IncludeLogCheck.IsChecked = true;
        RefreshPreview();
    }

    private string CurrentReport()
        => BugReportBuilder.Build(_scan, _privacy, IncludeLogCheck.IsChecked == true, _gameLogLines);

    private void RefreshPreview()
    {
        if (PreviewBox is null)
            return;
        PreviewBox.Text = CurrentReport();
    }

    private void IncludeLog_Changed(object sender, RoutedEventArgs e)
        => RefreshPreview();

    private void Copy_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            Clipboard.SetText(CurrentReport());
            _log?.Invoke("Redacted bug report copied to clipboard.", "OK");
            MessageBox.Show(this, "Copied the redacted report to the clipboard.",
                ToolInfo.ProductName, MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, "Could not copy the report.\n\n" + ex.Message,
                ToolInfo.ProductName, MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private void Save_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new SaveFileDialog
        {
            Title = "Save redacted bug report",
            Filter = "Text files (*.txt)|*.txt|All files (*.*)|*.*",
            FileName = BugReportBuilder.DefaultSaveFileName(),
            InitialDirectory = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory)
        };
        if (dialog.ShowDialog(this) != true)
            return;

        try
        {
            File.WriteAllText(dialog.FileName, CurrentReport());
            _log?.Invoke("Saved redacted bug report: " + dialog.FileName, "OK");
            MessageBox.Show(this, "Saved the redacted report to:\n" + dialog.FileName,
                ToolInfo.ProductName, MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, "Could not save the report.\n\n" + ex.Message,
                ToolInfo.ProductName, MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private void GitHub_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            Clipboard.SetText(CurrentReport());
        }
        catch (Exception ex)
        {
            MessageBox.Show(this,
                "Could not copy the full report. You can still open GitHub and paste it yourself.\n\n" + ex.Message,
                ToolInfo.ProductName, MessageBoxButton.OK, MessageBoxImage.Warning);
        }

        try
        {
            var url = BugReportBuilder.BuildGitHubIssueUrl();
            Process.Start(new ProcessStartInfo { FileName = url, UseShellExecute = true });
            _log?.Invoke("Opened GitHub Issues. The redacted report was copied; paste it with Ctrl+V.", "OK");
            MessageBox.Show(this,
                "The full redacted report was copied to the clipboard.\n\nGitHub Issues is opening. Press Ctrl+V to paste the report into the issue body.",
                ToolInfo.ProductName, MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, "Could not open GitHub Issues.\n\n" + ex.Message,
                ToolInfo.ProductName, MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private void Close_Click(object sender, RoutedEventArgs e) => Close();
}
