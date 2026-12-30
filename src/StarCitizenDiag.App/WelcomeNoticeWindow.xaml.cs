using System.Windows;
using StarCitizenDiag.App.Services;
using StarCitizenDiag.Core;

namespace StarCitizenDiag.App;

public partial class WelcomeNoticeWindow : Window
{
    private readonly bool _reviewMode;
    private readonly Action<string, string>? _log;

    public WelcomeNoticeWindow(bool reviewMode = false, Action<string, string>? log = null)
    {
        InitializeComponent();
        _reviewMode = reviewMode;
        _log = log;
        if (_reviewMode)
        {
            Title = "Transparency & Terms";
            ExitButtonLabel();
        }

        try
        {
            var settings = LoadSettings();
            HideNextCheck.IsChecked = settings.HideWelcomeNotice;
        }
        catch
        {
            HideNextCheck.IsChecked = false;
        }
    }

    public bool Accepted { get; private set; }

    private void Understand_Changed(object sender, RoutedEventArgs e)
        => ContinueButton.IsEnabled = UnderstandCheck.IsChecked == true;

    private void Continue_Click(object sender, RoutedEventArgs e)
    {
        if (UnderstandCheck.IsChecked != true)
            return;

        SaveHideChoice(HideNextCheck.IsChecked == true);
        Accepted = true;
        _log?.Invoke("Welcome notice accepted.", "INFO");
        DialogResult = true;
        Close();
    }

    private void VirusTotal_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            new FixActions(this, (message, level) => _log?.Invoke(message, level)).VerifyOnVirusTotal();
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, "Could not open the VirusTotal check.\n\n" + ex.Message,
                ToolInfo.ProductName, MessageBoxButton.OK, MessageBoxImage.Information);
        }
    }

    private void Exit_Click(object sender, RoutedEventArgs e)
    {
        Accepted = false;
        DialogResult = false;
        Close();
    }

    private void ExitButtonLabel()
    {
        // Review mode still uses Exit to close the notice; the main window stays open.
    }

    private static AppSettings LoadSettings()
    {
        var path = AppSettingsStore.GetSettingsPath(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData));
        return AppSettingsStore.LoadFromFile(path);
    }

    private static void SaveHideChoice(bool hide)
    {
        var path = AppSettingsStore.GetSettingsPath(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData));
        AppSettingsStore.SaveToFile(path, new AppSettings { HideWelcomeNotice = hide });
    }
}
