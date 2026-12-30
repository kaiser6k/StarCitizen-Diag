using System.IO;
using System.Windows;

namespace StarCitizenDiag.App;

public partial class HelpWindow : Window
{
    public HelpWindow()
    {
        InitializeComponent();
        HelpBox.Text = LoadHelpText();
    }

    private static string LoadHelpText()
    {
        try
        {
            var exeDir = Path.GetDirectoryName(Environment.ProcessPath ?? "") ?? AppContext.BaseDirectory;
            var howTo = Path.Combine(exeDir, "HOW-TO-USE.txt");
            if (File.Exists(howTo))
                return File.ReadAllText(howTo);
        }
        catch
        {
        }
        return HelpContent.Text;
    }

    private void Notice_Click(object sender, RoutedEventArgs e)
        => new WelcomeNoticeWindow(reviewMode: true) { Owner = this }.ShowDialog();

    private void Close_Click(object sender, RoutedEventArgs e) => Close();
}
