using StarCitizenDiag.Core;

namespace StarCitizenDiag.Core.Tests;

public class AppSettingsStoreTests
{
    [Fact]
    public void Missing_settings_file_shows_the_welcome_notice()
    {
        var path = Path.Combine(Path.GetTempPath(), "sc-diag-missing-" + Guid.NewGuid().ToString("N"), "settings.json");
        var settings = AppSettingsStore.LoadFromFile(path);
        Assert.False(settings.HideWelcomeNotice);
        Assert.True(AppSettingsStore.ShouldShowWelcomeNotice(settings));
    }

    [Fact]
    public void Hide_welcome_notice_round_trips_through_settings_json()
    {
        var dir = Path.Combine(Path.GetTempPath(), "sc-diag-settings-" + Guid.NewGuid().ToString("N"));
        var path = AppSettingsStore.GetSettingsPath(dir);
        try
        {
            AppSettingsStore.SaveToFile(path, new AppSettings { HideWelcomeNotice = true });
            Assert.True(File.Exists(path));
            Assert.EndsWith(Path.Combine("StarCitizen-Diag", "settings.json"), path);

            var loaded = AppSettingsStore.LoadFromFile(path);
            Assert.True(loaded.HideWelcomeNotice);
            Assert.False(AppSettingsStore.ShouldShowWelcomeNotice(loaded));

            AppSettingsStore.SaveToFile(path, new AppSettings { HideWelcomeNotice = false });
            var shownAgain = AppSettingsStore.LoadFromFile(path);
            Assert.False(shownAgain.HideWelcomeNotice);
            Assert.True(AppSettingsStore.ShouldShowWelcomeNotice(shownAgain));
        }
        finally
        {
            if (Directory.Exists(dir))
                Directory.Delete(dir, recursive: true);
        }
    }

    [Fact]
    public void Damaged_settings_json_falls_back_to_showing_the_notice()
    {
        var dir = Path.Combine(Path.GetTempPath(), "sc-diag-bad-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        var path = Path.Combine(dir, "settings.json");
        File.WriteAllText(path, "{ this is not json");
        try
        {
            var settings = AppSettingsStore.LoadFromFile(path);
            Assert.False(settings.HideWelcomeNotice);
            Assert.True(AppSettingsStore.ShouldShowWelcomeNotice(settings));
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }
}
