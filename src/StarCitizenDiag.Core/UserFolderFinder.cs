using System.Text.RegularExpressions;

namespace StarCitizenDiag.Core;

/// <summary>
/// Finds Star Citizen USER folders. Every candidate path is sanitized and wrapped
/// in try/catch so a malformed path never aborts the scan.
/// </summary>
public static class UserFolderFinder
{
    public static readonly string[] RelativeBases =
    [
        @"Program Files\Roberts Space Industries\StarCitizen",
        @"Program Files (x86)\Roberts Space Industries\StarCitizen",
        @"Roberts Space Industries\StarCitizen",
        @"Games\Roberts Space Industries\StarCitizen",
        @"Games\RSI\StarCitizen",
        @"Games\StarCitizen",
        @"StarCitizen",
        @"RSI\StarCitizen"
    ];

    private static readonly Regex StarCitizenRoot = new(
        @"^(?<root>[A-Za-z]:\\(?:.*?\\)?StarCitizen)(?=\\|$)(?:\\(?<channel>[^\\]+))?",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    public static void AddRootFromPath(string? path, ISet<string> roots, ISet<string> channels)
    {
        var clean = PathSanitizer.Sanitize(path);
        if (clean is null)
            return;

        var match = StarCitizenRoot.Match(clean);
        if (match.Success)
        {
            roots.Add(match.Groups["root"].Value);
            if (match.Groups["channel"].Success && !match.Groups["channel"].Value.Contains('.'))
                channels.Add(match.Groups["root"].Value.TrimEnd('\\') + "\\" + match.Groups["channel"].Value);
            return;
        }

        if (Regex.IsMatch(clean, @"^[A-Za-z]:\\"))
        {
            roots.Add(clean.TrimEnd('\\') + @"\Roberts Space Industries\StarCitizen");
            roots.Add(clean.TrimEnd('\\') + @"\StarCitizen");
        }
    }

    public static IReadOnlyList<string> CollectKnownRoots(IEnumerable<string> driveLetters)
    {
        var roots = new List<string>();
        foreach (var raw in driveLetters)
        {
            if (string.IsNullOrWhiteSpace(raw))
                continue;
            var letter = raw.Trim().TrimEnd(':').ToUpperInvariant();
            if (letter.Length != 1)
                continue;
            foreach (var b in RelativeBases)
                roots.Add($@"{letter}:\{b}");
        }
        return roots;
    }

    public static IReadOnlyList<string> FindUserFolders(
        IEnumerable<string> roots,
        IEnumerable<string> channels,
        Func<string, bool> directoryExists,
        Func<string, IEnumerable<string>> listChildDirectories)
    {
        var found = new List<string>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var channel in channels)
        {
            try
            {
                var channelDir = PathSanitizer.SanitizeWindowsOrLocal(channel);
                if (channelDir is null)
                    continue;
                if (string.Equals(PathSanitizer.GetFileNameWindowsOrLocal(channelDir), "Bin64", StringComparison.OrdinalIgnoreCase))
                    channelDir = PathSanitizer.GetParentWindowsOrLocal(channelDir) ?? channelDir;
                channelDir = PathSanitizer.SanitizeWindowsOrLocal(channelDir);
                if (channelDir is null)
                    continue;
                TryAddUser(PathSanitizer.CombineWindows(channelDir, "USER"), directoryExists, seen, found);
            }
            catch
            {
                // Per-source isolation: a bad channel path must not abort the scan.
            }
        }

        foreach (var root in roots)
        {
            try
            {
                var safeRoot = PathSanitizer.SanitizeWindowsOrLocal(root);
                if (safeRoot is null)
                    continue;
                if (!directoryExists(safeRoot))
                    continue;

                IEnumerable<string> children;
                try
                {
                    children = listChildDirectories(safeRoot);
                }
                catch
                {
                    children = Array.Empty<string>();
                }

                foreach (var child in children)
                {
                    try
                    {
                        TryAddUser(PathSanitizer.CombineWindows(child, "USER"), directoryExists, seen, found);
                    }
                    catch
                    {
                    }
                }

                TryAddUser(PathSanitizer.CombineWindows(safeRoot, "USER"), directoryExists, seen, found);
            }
            catch
            {
            }
        }

        return found;
    }

    public static UserFolderInfo Inspect(string path)
    {
        var safePath = PathSanitizer.SanitizeWindowsOrLocal(path);
        if (safePath is null)
        {
            return new UserFolderInfo();
        }

        var channel = "";
        try
        {
            var parent = PathSanitizer.GetParentWindowsOrLocal(safePath);
            channel = parent is null ? "" : PathSanitizer.GetFileNameWindowsOrLocal(parent);
        }
        catch
        {
            channel = "";
        }

        var mappings = Path.Combine(safePath, "Client", "0", "Controls", "Mappings");
        double sizeMb = 0;
        try
        {
            if (Directory.Exists(safePath))
            {
                long sum = 0;
                foreach (var file in Directory.EnumerateFiles(safePath, "*", SearchOption.AllDirectories))
                {
                    try { sum += new FileInfo(file).Length; }
                    catch { }
                }
                sizeMb = Math.Round(sum / (1024.0 * 1024.0), 1);
            }
        }
        catch
        {
        }

        var mappingFiles = new List<string>();
        var mappingsExist = false;
        try
        {
            if (Directory.Exists(mappings))
            {
                mappingsExist = true;
                mappingFiles.AddRange(Directory.EnumerateFiles(mappings).Select(Path.GetFileName).Where(n => n is not null)!);
            }
        }
        catch
        {
        }

        return new UserFolderInfo
        {
            Path = safePath,
            Channel = channel,
            SizeMB = sizeMb,
            MappingsPath = mappings,
            MappingsExist = mappingsExist,
            MappingFiles = mappingFiles,
            HasCustomKeybinds = mappingFiles.Count > 0
        };
    }

    private static void TryAddUser(string userPath, Func<string, bool> directoryExists, HashSet<string> seen, List<string> found)
    {
        var safe = PathSanitizer.SanitizeWindowsOrLocal(userPath);
        if (safe is null)
            return;
        if (!directoryExists(safe))
            return;
        if (seen.Add(safe))
            found.Add(safe);
    }
}
