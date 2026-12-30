using System.Text.Json;

namespace StarCitizenDiag.Core;

public sealed class AppSettings
{
    public bool HideWelcomeNotice { get; set; }
}

/// <summary>
/// Saves the optional "Don't show this notice next time" choice under
/// %LOCALAPPDATA%\StarCitizen-Diag\settings.json.
/// A missing or damaged file means the welcome notice is shown.
/// </summary>
public static class AppSettingsStore
{
    public const string FolderName = "StarCitizen-Diag";
    public const string FileName = "settings.json";

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        WriteIndented = true
    };

    public static string GetSettingsPath(string localAppData)
        => Path.Combine(localAppData, FolderName, FileName);

    public static AppSettings LoadFromFile(string path)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
                return new AppSettings();

            var json = File.ReadAllText(path);
            if (string.IsNullOrWhiteSpace(json))
                return new AppSettings();

            return JsonSerializer.Deserialize<AppSettings>(json, JsonOptions) ?? new AppSettings();
        }
        catch
        {
            return new AppSettings();
        }
    }

    public static void SaveToFile(string path, AppSettings settings)
    {
        var directory = Path.GetDirectoryName(path);
        if (!string.IsNullOrWhiteSpace(directory))
            Directory.CreateDirectory(directory);

        var json = JsonSerializer.Serialize(settings ?? new AppSettings(), JsonOptions);
        File.WriteAllText(path, json);
    }

    public static bool ShouldShowWelcomeNotice(AppSettings? settings)
        => settings is null || !settings.HideWelcomeNotice;
}
