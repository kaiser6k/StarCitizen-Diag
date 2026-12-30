namespace StarCitizenDiag.Core;

public static class GameLogLocator
{
    public static readonly string[] Channels = InstallFolderDiscovery.Channels;

    public static readonly string[] RelativeInstallRoots = InstallFolderDiscovery.RelativeInstallRoots;

    public static IReadOnlyList<string> CandidatePaths(IEnumerable<string> driveLetters, string? localAppData)
        => CandidatePaths(driveLetters, localAppData, launcherTexts: null, gameLogPath: null);

    public static IReadOnlyList<string> CandidatePaths(
        IEnumerable<string> driveLetters,
        string? localAppData,
        IEnumerable<string>? launcherTexts,
        string? gameLogPath)
        => InstallFolderDiscovery.GameLogCandidates(driveLetters, launcherTexts, gameLogPath, localAppData);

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
