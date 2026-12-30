namespace StarCitizenDiag.Core;

public static class GameLogLocator
{
    public static readonly string[] Channels = ["LIVE", "PTU", "EPTU", "TECH-PREVIEW", "HOTFIX"];

    public static readonly string[] RelativeInstallRoots =
    [
        @"Program Files\Roberts Space Industries\StarCitizen",
        @"Program Files (x86)\Roberts Space Industries\StarCitizen",
        @"Roberts Space Industries\StarCitizen",
        @"Games\Roberts Space Industries\StarCitizen",
        @"Games\StarCitizen",
        @"StarCitizen"
    ];

    public static IReadOnlyList<string> CandidatePaths(IEnumerable<string> driveLetters, string? localAppData)
    {
        var candidates = new List<string>();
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
                    candidates.Add($@"{letter}:\{root}\{channel}\Game.log");
            }
        }

        if (!string.IsNullOrWhiteSpace(localAppData))
            candidates.Add(Path.Combine(localAppData, "Star Citizen", "crashes", "game.log"));

        return candidates;
    }

    public static string? PickNewestExisting(IEnumerable<string> candidates, Func<string, bool> exists, Func<string, DateTime> lastWrite)
    {
        string? best = null;
        DateTime bestTime = DateTime.MinValue;
        foreach (var candidate in candidates)
        {
            var safe = PathSanitizer.Sanitize(candidate) ?? candidate;
            try
            {
                if (!exists(safe))
                    continue;
                var written = lastWrite(safe);
                if (best is null || written > bestTime)
                {
                    best = safe;
                    bestTime = written;
                }
            }
            catch
            {
                // Skip unreadable candidates so one bad path never aborts the scan.
            }
        }
        return best;
    }
}
