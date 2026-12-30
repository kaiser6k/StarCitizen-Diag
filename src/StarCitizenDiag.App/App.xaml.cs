using System.Windows;
using System.Windows.Threading;
using StarCitizenDiag.Core;

namespace StarCitizenDiag.App;

public partial class App : Application
{
    public App()
    {
        DispatcherUnhandledException += OnDispatcherUnhandledException;
        AppDomain.CurrentDomain.UnhandledException += OnUnhandledException;
    }

    protected override void OnStartup(StartupEventArgs e)
    {
        try
        {
            ShutdownMode = ShutdownMode.OnExplicitShutdown;
            base.OnStartup(e);

            var settingsPath = AppSettingsStore.GetSettingsPath(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData));
            var settings = AppSettingsStore.LoadFromFile(settingsPath);
            if (AppSettingsStore.ShouldShowWelcomeNotice(settings))
            {
                var notice = new WelcomeNoticeWindow();
                var accepted = notice.ShowDialog() == true && notice.Accepted;
                if (!accepted)
                {
                    Shutdown();
                    return;
                }
            }

            var main = new MainWindow();
            MainWindow = main;
            ShutdownMode = ShutdownMode.OnMainWindowClose;
            main.Show();
        }
        catch (Exception ex)
        {
            ShowReadableError(ex, "Star Citizen Diagnostic Tool failed to start");
            Shutdown(-1);
        }
    }

    private void OnDispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        ShowReadableError(e.Exception, "Star Citizen Diagnostic Tool hit an unexpected error");
        e.Handled = true;
        Shutdown(-1);
    }

    private static void OnUnhandledException(object sender, UnhandledExceptionEventArgs e)
    {
        var ex = e.ExceptionObject as Exception
                 ?? new Exception(Convert.ToString(e.ExceptionObject) ?? "Unknown error");
        ShowReadableError(ex, "Star Citizen Diagnostic Tool hit an unexpected error");
    }

    private static void ShowReadableError(Exception ex, string title)
    {
        try
        {
            var text = ex.ToString();
            if (ex.InnerException is not null)
                text = ex.Message + Environment.NewLine + Environment.NewLine + ex;

            MessageBox.Show(
                "The app ran into a problem and needs to close." +
                Environment.NewLine + Environment.NewLine +
                text,
                title,
                MessageBoxButton.OK,
                MessageBoxImage.Error);
        }
        catch
        {
            // Last-resort path: never throw from the exception handler itself.
        }
    }
}
