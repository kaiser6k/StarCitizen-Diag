namespace StarCitizenDiag.Core.Tests;

public class XamlResourceTests
{
    [Fact]
    public void Every_wpf_xaml_static_resource_is_defined_before_use()
    {
        var appDir = FindAppDirectory();
        var errors = XamlResourceAuditor.AuditProject(appDir);
        Assert.True(errors.Count == 0, string.Join(Environment.NewLine, errors));
    }

    [Fact]
    public void CrashAutoFix_WelcomeNotice_and_BugReport_xaml_are_included_in_the_resource_audit()
    {
        var appDir = FindAppDirectory();
        var crash = Path.Combine(appDir, "CrashAutoFixWindow.xaml");
        var welcome = Path.Combine(appDir, "WelcomeNoticeWindow.xaml");
        var bugReport = Path.Combine(appDir, "BugReportWindow.xaml");
        Assert.True(File.Exists(crash), "CrashAutoFixWindow.xaml is missing.");
        Assert.True(File.Exists(welcome), "WelcomeNoticeWindow.xaml is missing.");
        Assert.True(File.Exists(bugReport), "BugReportWindow.xaml is missing.");

        var appKeys = XamlResourceAuditor.CollectDefinedKeys(
            System.Xml.Linq.XDocument.Load(Path.Combine(appDir, "App.xaml")));
        Assert.Empty(XamlResourceAuditor.AuditFile(crash, appKeys));
        Assert.Empty(XamlResourceAuditor.AuditFile(welcome, appKeys));
        Assert.Empty(XamlResourceAuditor.AuditFile(bugReport, appKeys));
    }

    [Fact]
    public void Auditor_flags_cardborder_declared_after_use()
    {
        var path = Path.Combine(Path.GetTempPath(), "bad-mainwindow-" + Guid.NewGuid().ToString("N") + ".xaml");
        File.WriteAllText(path,
            """
            <Window xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"
                    xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml">
                <Border Style="{StaticResource CardBorder}" />
                <Window.Resources>
                    <Style x:Key="CardBorder" TargetType="Border" />
                </Window.Resources>
            </Window>
            """);
        try
        {
            var errors = XamlResourceAuditor.AuditFile(path, applicationKeys: null);
            Assert.Contains(errors, e => e.Contains("CardBorder", StringComparison.Ordinal));
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void Auditor_accepts_cardborder_declared_before_use()
    {
        var path = Path.Combine(Path.GetTempPath(), "good-mainwindow-" + Guid.NewGuid().ToString("N") + ".xaml");
        File.WriteAllText(path,
            """
            <Window xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"
                    xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml">
                <Window.Resources>
                    <Style x:Key="CardBorder" TargetType="Border" />
                </Window.Resources>
                <Border Style="{StaticResource CardBorder}" />
            </Window>
            """);
        try
        {
            var errors = XamlResourceAuditor.AuditFile(path, applicationKeys: null);
            Assert.Empty(errors);
        }
        finally
        {
            File.Delete(path);
        }
    }

    private static string FindAppDirectory()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            var candidate = Path.Combine(dir.FullName, "src", "StarCitizenDiag.App");
            if (Directory.Exists(candidate) && File.Exists(Path.Combine(candidate, "App.xaml")))
                return candidate;
            dir = dir.Parent;
        }

        throw new DirectoryNotFoundException("Could not find src/StarCitizenDiag.App from " + AppContext.BaseDirectory);
    }
}
