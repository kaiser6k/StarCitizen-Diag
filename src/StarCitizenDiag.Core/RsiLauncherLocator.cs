namespace StarCitizenDiag.Core;

public static class RsiLauncherLocator
{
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
        if (extraCandidates is not null)
        {
            foreach (var extra in extraCandidates)
            {
                var safe = PathSanitizer.SanitizeWindowsOrLocal(extra);
                if (safe is not null)
                    paths.Add(safe);
            }
        }

        foreach (var raw in driveLetters)
        {
            if (string.IsNullOrWhiteSpace(raw))
                continue;
            var letter = raw.Trim().TrimEnd(':').ToUpperInvariant();
            if (letter.Length != 1)
                continue;
            foreach (var relative in RelativePaths)
                paths.Add($@"{letter}:\{relative}");
        }

        return paths;
    }

    public static string? Find(IEnumerable<string> candidates, Func<string, bool> fileExists)
    {
        foreach (var candidate in candidates)
        {
            var safe = PathSanitizer.SanitizeWindowsOrLocal(candidate) ?? candidate;
            try
            {
                if (fileExists(safe))
                    return safe;
            }
            catch
            {
            }
        }
        return null;
    }
}
