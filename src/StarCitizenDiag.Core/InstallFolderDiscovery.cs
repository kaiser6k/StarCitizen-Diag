using System.Text.RegularExpressions;

namespace StarCitizenDiag.Core;

/// <summary>
/// Shared Star Citizen install-folder discovery for Game.log, storage, USER folders,
/// and Easy Anti-Cheat. Custom RSI Launcher libraries such as F:\RSI\StarCitizen\LIVE
/// are included, including JSON-escaped paths from the launcher log.
/// </summary>
public static class InstallFolderDiscovery
{
    public static readonly string[] Channels = ["LIVE", "PTU", "EPTU", "TECH-PREVIEW", "HOTFIX"];

    public static readonly string[] RelativeInstallRoots =
    [
        @"Program Files\Roberts Space Industries\StarCitizen",
        @"Program Files (x86)\Roberts Space Industries\StarCitizen",
        @"Roberts Space Industries\StarCitizen",
        @"Games\Roberts Space Industries\StarCitizen",
        @"Games\RSI\StarCitizen",
        @"Games\StarCitizen",
        @"RSI\StarCitizen",
        @"StarCitizen"
    ];

    private static readonly Regex DrivePath = new(
        @"[A-Za-z]:(?:\\\\|\\|/)[^""\r\n<>|*?,]*",
        RegexOptions.CultureInvariant | RegexOptions.Compiled);

    private static readonly Regex StarCitizenPath = new(
        @"^(?<root>[A-Za-z]:\\(?:.*?\\)?StarCitizen)(?:\\(?<channel>LIVE|PTU|EPTU|TECH-PREVIEW|HOTFIX))?(?:\\.*)?$",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Compiled);

    public static IReadOnlyList<string> ParseLauncherText(string? text)
    {
        var found = new List<string>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if (string.IsNullOrWhiteSpace(text))
            return found;

        foreach (Match match in DrivePath.Matches(text))
        {
            foreach (var channel in ExpandToChannelFolders(match.Value))
            {
                if (seen.Add(channel))
                    found.Add(channel);
            }
        }

        return found;
    }

    public static IReadOnlyList<string> ChannelFoldersFromDriveLetters(IEnumerable<string> driveLetters)
    {
        var folders = new List<string>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var raw in driveLetters)
        {
            if (string.IsNullOrWhiteSpace(raw))
                continue;
            var letter = raw.Trim().TrimEnd(':').ToUpperInvariant();
            if (letter.Length != 1)
                continue;
            foreach (var root in RelativeInstallRoots)
            {
                foreach (var channel in Channels)
                {
                    var folder = $@"{letter}:\{root}\{channel}";
                    if (seen.Add(folder))
                        folders.Add(folder);
                }
            }
        }
        return folders;
    }

    public static IReadOnlyList<string> ChannelFoldersFromGameLog(string? gameLogPath)
    {
        var folders = new List<string>();
        var safe = PathSanitizer.SanitizeWindowsOrLocal(UnescapeWindowsPath(gameLogPath));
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

    public static IReadOnlyList<string> DiscoverChannelFolders(
        IEnumerable<string> driveLetters,
        IEnumerable<string>? launcherTexts,
        string? gameLogPath)
    {
        var folders = new List<string>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        void AddRange(IEnumerable<string> items)
        {
            foreach (var item in items)
            {
                var safe = PathSanitizer.SanitizeWindowsOrLocal(item) ?? item;
                if (seen.Add(safe))
                    folders.Add(safe);
            }
        }

        if (launcherTexts is not null)
        {
            foreach (var text in launcherTexts)
                AddRange(ParseLauncherText(text));
        }

        AddRange(ChannelFoldersFromGameLog(gameLogPath));
        AddRange(ChannelFoldersFromDriveLetters(driveLetters));
        return folders;
    }

    public static IReadOnlyList<string> GameLogCandidates(
        IEnumerable<string> driveLetters,
        IEnumerable<string>? launcherTexts,
        string? gameLogPath,
        string? localAppData)
    {
        var candidates = new List<string>();
        foreach (var channel in DiscoverChannelFolders(driveLetters, launcherTexts, gameLogPath))
            candidates.Add(PathSanitizer.CombineWindows(channel, "Game.log"));

        if (!string.IsNullOrWhiteSpace(localAppData))
            candidates.Add(Path.Combine(localAppData, "Star Citizen", "crashes", "game.log"));

        return candidates;
    }

    public static string? UnescapeWindowsPath(string? path)
    {
        if (string.IsNullOrWhiteSpace(path))
            return path;

        var clean = path.Trim().Trim('"').Replace('/', '\\');
        while (clean.Contains(@"\\", StringComparison.Ordinal))
            clean = clean.Replace(@"\\", @"\", StringComparison.Ordinal);
        return clean;
    }

    private static IEnumerable<string> ExpandToChannelFolders(string rawPath)
    {
        var unescaped = UnescapeWindowsPath(rawPath);
        var safe = PathSanitizer.Sanitize(unescaped) ?? PathSanitizer.SanitizeWindowsOrLocal(unescaped);
        if (safe is null)
            yield break;

        var match = StarCitizenPath.Match(safe.Trim().TrimEnd('\\'));
        if (!match.Success)
            yield break;

        var root = match.Groups["root"].Value;
        if (match.Groups["channel"].Success)
        {
            yield return root + "\\" + match.Groups["channel"].Value.ToUpperInvariant();
            yield break;
        }

        foreach (var channel in Channels)
            yield return root + "\\" + channel;
    }
}
