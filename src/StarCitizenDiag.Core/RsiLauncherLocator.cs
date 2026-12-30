namespace StarCitizenDiag.Core;

/// <summary>
/// Finds RSI Launcher.exe. Registry DisplayIcon values often point at
/// uninstallerIcon.ico or Uninstall*.exe; those must never be launched.
/// </summary>
public static class RsiLauncherLocator
{
    public const string LauncherExeName = "RSI Launcher.exe";

    public static readonly string[] RelativePaths =
    [
        @"Program Files\Roberts Space Industries\RSI Launcher\RSI Launcher.exe",
        @"Program Files (x86)\Roberts Space Industries\RSI Launcher\RSI Launcher.exe",
        @"Roberts Space Industries\RSI Launcher\RSI Launcher.exe"
    ];

    public static IReadOnlyList<string> CandidatePaths(
        IEnumerable<string> driveLetters,
        IEnumerable<string>? extraCandidates = null)
    {
        var paths = new List<string>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        void Add(string? candidate)
        {
            var exe = NormalizeLaunchCandidate(candidate);
            if (exe is null || !seen.Add(exe))
                return;
            paths.Add(exe);
        }

        if (extraCandidates is not null)
        {
            foreach (var extra in extraCandidates)
                Add(extra);
        }

        foreach (var raw in driveLetters)
        {
            if (string.IsNullOrWhiteSpace(raw))
                continue;
            var letter = raw.Trim().TrimEnd(':').ToUpperInvariant();
            if (letter.Length != 1)
                continue;
            foreach (var relative in RelativePaths)
                Add($@"{letter}:\{relative}");
        }

        return paths;
    }

    public static string? Find(IEnumerable<string> candidates, Func<string, bool> fileExists)
    {
        foreach (var candidate in candidates)
        {
            var exe = NormalizeLaunchCandidate(candidate);
            if (exe is null)
                continue;
            try
            {
                if (fileExists(exe) && IsLaunchableExe(exe))
                    return exe;
            }
            catch
            {
            }
        }
        return null;
    }

    /// <summary>
    /// Builds launcher candidates from an Uninstall registry entry.
    /// InstallLocation is joined with RSI Launcher.exe. DisplayIcon is never
    /// returned when it is an .ico or Uninstall*.exe; the sibling launcher exe is used instead.
    /// </summary>
    public static IReadOnlyList<string> CandidatesFromRegistry(string? installLocation, string? displayIcon)
    {
        var paths = new List<string>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        void Add(string? candidate)
        {
            var exe = NormalizeLaunchCandidate(candidate);
            if (exe is null || !seen.Add(exe))
                return;
            paths.Add(exe);
        }

        Add(LauncherExeFromInstallLocation(installLocation));
        Add(LauncherExeFromDisplayIcon(displayIcon));
        return paths;
    }

    public static string? ResolveFromRegistry(
        string? installLocation,
        string? displayIcon,
        Func<string, bool> fileExists)
        => Find(CandidatesFromRegistry(installLocation, displayIcon), fileExists);

    public static string? LauncherExeFromInstallLocation(string? installLocation)
    {
        var safe = PathSanitizer.SanitizeWindowsOrLocal(StripIconIndex(installLocation));
        if (safe is null)
            return null;

        var fileName = PathSanitizer.GetFileNameWindowsOrLocal(safe);
        if (fileName.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ||
            fileName.EndsWith(".ico", StringComparison.OrdinalIgnoreCase))
        {
            safe = PathSanitizer.GetParentWindowsOrLocal(safe) ?? "";
        }

        if (string.IsNullOrWhiteSpace(safe))
            return null;

        return NormalizeLaunchCandidate(PathSanitizer.CombineWindows(safe, LauncherExeName));
    }

    public static string? LauncherExeFromDisplayIcon(string? displayIcon)
    {
        var safe = PathSanitizer.SanitizeWindowsOrLocal(StripIconIndex(displayIcon));
        if (safe is null)
            return null;

        var fileName = PathSanitizer.GetFileNameWindowsOrLocal(safe);
        if (IsLaunchableExe(safe))
            return safe;

        if (fileName.EndsWith(".ico", StringComparison.OrdinalIgnoreCase) ||
            fileName.Contains("uninstall", StringComparison.OrdinalIgnoreCase) ||
            !fileName.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
        {
            var dir = PathSanitizer.GetParentWindowsOrLocal(safe);
            if (string.IsNullOrWhiteSpace(dir))
                return null;
            return NormalizeLaunchCandidate(PathSanitizer.CombineWindows(dir, LauncherExeName));
        }

        return null;
    }

    public static bool IsLaunchableExe(string? path)
    {
        var safe = PathSanitizer.SanitizeWindowsOrLocal(path) ?? path;
        if (string.IsNullOrWhiteSpace(safe))
            return false;
        if (!safe.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
            return false;

        var fileName = PathSanitizer.GetFileNameWindowsOrLocal(safe);
        if (!fileName.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
            return false;
        if (fileName.Contains("uninstall", StringComparison.OrdinalIgnoreCase))
            return false;
        return true;
    }

    private static string? NormalizeLaunchCandidate(string? candidate)
    {
        if (string.IsNullOrWhiteSpace(candidate))
            return null;

        var safe = PathSanitizer.SanitizeWindowsOrLocal(StripIconIndex(candidate)) ?? candidate.Trim();
        if (IsLaunchableExe(safe))
            return safe;

        // A non-exe extra such as DisplayIcon=.ico is rewritten to the sibling launcher.
        return LauncherExeFromDisplayIcon(candidate) is string rewritten && IsLaunchableExe(rewritten)
            ? rewritten
            : null;
    }

    private static string? StripIconIndex(string? path)
    {
        if (string.IsNullOrWhiteSpace(path))
            return path;
        var clean = path.Trim().Trim('"');
        var comma = clean.LastIndexOf(',');
        if (comma > 2)
        {
            var suffix = clean[(comma + 1)..].Trim();
            if (int.TryParse(suffix, out _))
                clean = clean[..comma].Trim().Trim('"');
        }
        return clean;
    }
}
