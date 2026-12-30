using System.Text.Json;
using System.Text.RegularExpressions;

namespace StarCitizenDiag.Core;

public sealed class EasyAntiCheatSetup
{
    public string SetupPath { get; init; } = "";
    public string Folder { get; init; } = "";
    public string ChannelFolder { get; init; } = "";
    public bool IsEos { get; init; }
    public string? SettingsPath { get; init; }
    public string? ProductId { get; init; }
    public string? GameId { get; init; }
}

public sealed class EasyAntiCheatLaunch
{
    public string FileName { get; init; } = "";
    public string Arguments { get; init; } = "";
    public string WorkingDirectory { get; init; } = "";
    public string Summary { get; init; } = "";
}

public static class EasyAntiCheatLocator
{
    public static readonly string[] SetupFileNames =
    [
        "EasyAntiCheat_EOS_Setup.exe",
        "EasyAntiCheat_Setup.exe"
    ];

    public static readonly string[] AntiCheatFolderNames =
    [
        "EasyAntiCheat",
        "EasyAntiCheat_EOS"
    ];

    public static IReadOnlyList<string> ChannelFoldersFromGameLog(string? gameLogPath)
    {
        var folders = new List<string>();
        var safe = PathSanitizer.SanitizeWindowsOrLocal(gameLogPath);
        if (safe is null)
            return folders;

        var parent = PathSanitizer.GetParentWindowsOrLocal(safe);
        if (string.IsNullOrWhiteSpace(parent))
            return folders;

        var leaf = PathSanitizer.GetFileNameWindowsOrLocal(parent);
        if (leaf.Equals("crashes", StringComparison.OrdinalIgnoreCase))
            return folders;

        folders.Add(parent);
        return folders;
    }

    public static IReadOnlyList<string> StandardChannelFolders(IEnumerable<string> driveLetters)
    {
        var folders = new List<string>();
        foreach (var raw in driveLetters)
        {
            if (string.IsNullOrWhiteSpace(raw))
                continue;
            var letter = raw.Trim().TrimEnd(':').ToUpperInvariant();
            if (letter.Length != 1)
                continue;
            foreach (var root in GameLogLocator.RelativeInstallRoots)
            {
                foreach (var channel in GameLogLocator.Channels)
                    folders.Add($@"{letter}:\{root}\{channel}");
            }
        }
        return folders;
    }

    public static EasyAntiCheatSetup? FindSetup(
        IEnumerable<string> channelFolders,
        Func<string, bool> fileExists,
        Func<string, string?> readAllText)
    {
        foreach (var channel in channelFolders)
        {
            var safeChannel = PathSanitizer.SanitizeWindowsOrLocal(channel);
            if (safeChannel is null)
                continue;

            foreach (var folderName in AntiCheatFolderNames)
            {
                var folder = PathSanitizer.CombineWindows(safeChannel, folderName);
                foreach (var setupName in SetupFileNames)
                {
                    var setupPath = PathSanitizer.CombineWindows(folder, setupName);
                    try
                    {
                        if (!fileExists(setupPath))
                            continue;
                    }
                    catch
                    {
                        continue;
                    }

                    string? settingsPath = null;
                    string? productId = null;
                    string? gameId = null;
                    foreach (var settingsName in new[] { "Settings.json", "settings.json" })
                    {
                        var candidate = PathSanitizer.CombineWindows(folder, settingsName);
                        try
                        {
                            if (!fileExists(candidate))
                                continue;
                            settingsPath = candidate;
                            var json = readAllText(candidate);
                            productId = ReadProductId(json);
                            gameId = ReadGameId(json);
                            break;
                        }
                        catch
                        {
                        }
                    }

                    return new EasyAntiCheatSetup
                    {
                        SetupPath = setupPath,
                        Folder = folder,
                        ChannelFolder = safeChannel,
                        IsEos = setupName.Contains("EOS", StringComparison.OrdinalIgnoreCase),
                        SettingsPath = settingsPath,
                        ProductId = productId,
                        GameId = gameId
                    };
                }
            }
        }

        return null;
    }

    public static string? ReadProductId(string? settingsJson)
    {
        if (string.IsNullOrWhiteSpace(settingsJson))
            return null;

        try
        {
            using var doc = JsonDocument.Parse(settingsJson);
            if (doc.RootElement.ValueKind == JsonValueKind.Object)
            {
                foreach (var prop in doc.RootElement.EnumerateObject())
                {
                    if (!prop.Name.Equals("productid", StringComparison.OrdinalIgnoreCase) &&
                        !prop.Name.Equals("productId", StringComparison.OrdinalIgnoreCase))
                        continue;
                    var value = prop.Value.GetString();
                    if (IsProductId(value))
                        return value;
                }
            }
        }
        catch
        {
            // Fall through to a regex search so a slightly messy Settings.json still works.
        }

        var match = Regex.Match(settingsJson, "\"productid\"\\s*:\\s*\"([0-9a-fA-F]{32})\"", RegexOptions.IgnoreCase);
        return match.Success ? match.Groups[1].Value : null;
    }

    public static bool IsProductId(string? value)
        => !string.IsNullOrWhiteSpace(value) && Regex.IsMatch(value.Trim(), "^[0-9a-fA-F]{32}$");

    public static string? ReadGameId(string? settingsJson)
    {
        if (string.IsNullOrWhiteSpace(settingsJson))
            return null;

        try
        {
            using var doc = JsonDocument.Parse(settingsJson);
            if (doc.RootElement.ValueKind == JsonValueKind.Object)
            {
                foreach (var prop in doc.RootElement.EnumerateObject())
                {
                    if (!prop.Name.Equals("gameid", StringComparison.OrdinalIgnoreCase) &&
                        !prop.Name.Equals("gameId", StringComparison.OrdinalIgnoreCase))
                        continue;
                    var value = prop.Value.ValueKind == JsonValueKind.Number
                        ? prop.Value.GetRawText()
                        : prop.Value.GetString();
                    if (IsGameId(value))
                        return value!.Trim();
                }
            }
        }
        catch
        {
        }

        var match = Regex.Match(settingsJson, "\"gameid\"\\s*:\\s*\"?(\\d+)\"?", RegexOptions.IgnoreCase);
        return match.Success ? match.Groups[1].Value : null;
    }

    public static bool IsGameId(string? value)
        => !string.IsNullOrWhiteSpace(value) && Regex.IsMatch(value.Trim(), "^[0-9]{1,8}$");

    /// <summary>
    /// EOS setup accepts "repair" with no product id, or "install &lt;productid&gt;" when Settings.json is present.
    /// Legacy EasyAntiCheat_Setup.exe uses "repair &lt;gameid&gt;" when a numeric game id is known.
    /// Invalid arguments make the tool exit without repairing (EOS exit code 1), so only documented verbs are used.
    /// If the legacy game id is unknown, the setup window is opened with no arguments so the user can click Repair.
    /// </summary>
    public static EasyAntiCheatLaunch PlanLaunch(EasyAntiCheatSetup setup)
    {
        if (setup.IsEos && IsProductId(setup.ProductId))
        {
            return new EasyAntiCheatLaunch
            {
                FileName = setup.SetupPath,
                Arguments = "install " + setup.ProductId,
                WorkingDirectory = setup.Folder,
                Summary = "EasyAntiCheat_EOS_Setup.exe install " + setup.ProductId
            };
        }

        if (!setup.IsEos)
        {
            if (IsGameId(setup.GameId))
            {
                return new EasyAntiCheatLaunch
                {
                    FileName = setup.SetupPath,
                    Arguments = "repair " + setup.GameId,
                    WorkingDirectory = setup.Folder,
                    Summary = PathSanitizer.GetFileNameWindowsOrLocal(setup.SetupPath) + " repair " + setup.GameId
                };
            }

            return new EasyAntiCheatLaunch
            {
                FileName = setup.SetupPath,
                Arguments = "",
                WorkingDirectory = setup.Folder,
                Summary = PathSanitizer.GetFileNameWindowsOrLocal(setup.SetupPath) + " (setup window)"
            };
        }

        return new EasyAntiCheatLaunch
        {
            FileName = setup.SetupPath,
            Arguments = "repair",
            WorkingDirectory = setup.Folder,
            Summary = PathSanitizer.GetFileNameWindowsOrLocal(setup.SetupPath) + " repair"
        };
    }

    public static EasyAntiCheatLaunch PlanRepairFallback(EasyAntiCheatSetup setup) => new()
    {
        FileName = setup.SetupPath,
        Arguments = "repair",
        WorkingDirectory = setup.Folder,
        Summary = PathSanitizer.GetFileNameWindowsOrLocal(setup.SetupPath) + " repair"
    };
}
