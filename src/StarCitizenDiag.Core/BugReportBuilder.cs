using System.Text;

namespace StarCitizenDiag.Core;

/// <summary>
/// Builds a privacy-safe bug report and a GitHub Issue URL. Nothing is uploaded;
/// the user reviews the text and chooses whether to share it.
/// </summary>
public static class BugReportBuilder
{
    public const string GitHubNewIssueBase = "https://github.com/kaiser6k/StarCitizen-Diag/issues/new";
    public const int MaxGitHubUrlLength = 1800;
    public const int GameLogTailLines = 30;

    public static string Build(
        ScanResult? scan,
        PrivacyContext privacy,
        bool includeGameLogSnippet,
        IReadOnlyList<string>? gameLogLines = null)
    {
        var sb = new StringBuilder();
        sb.AppendLine("Star Citizen Diagnostic & Fix Tool — Bug Report");
        sb.AppendLine("Optional. Nothing is uploaded automatically.");
        sb.AppendLine("Review this redacted report before sharing it on GitHub Issues or Discord.");
        sb.AppendLine();
        sb.AppendLine("App version: " + ToolInfo.Version);
        sb.AppendLine("Report time: " + DateTime.Now.ToString("yyyy-MM-dd HH:mm"));
        sb.AppendLine();

        if (scan is null)
        {
            sb.AppendLine("No scan has been run yet. Run Full Scan, then open Report Bug / Send Log again.");
            return PrivacyRedactor.Redact(sb.ToString(), privacy);
        }

        sb.AppendLine("Scan card statuses:");
        AppendCard(sb, "Crash Log", CardStatusBuilder.GameLog(scan.GameLog));
        AppendCard(sb, "Memory & Pagefile", CardStatusBuilder.Memory(scan.Memory));
        AppendCard(sb, "Storage", CardStatusBuilder.Storage(scan.Disk));
        AppendCard(sb, "Graphics", CardStatusBuilder.Graphics(scan.Gpus, scan.PnpErrors));
        AppendCard(sb, "Windows & Visual C++", CardStatusBuilder.WindowsVc(scan.Windows, scan.VcRedist));
        AppendCard(sb, "USER Folder", CardStatusBuilder.UserFolders(scan.UserFolders));
        sb.AppendLine();
        sb.AppendLine("Diagnostic summary:");
        sb.AppendLine(DiscordReportBuilder.Build(scan, privacy).TrimEnd());

        if (includeGameLogSnippet)
        {
            sb.AppendLine();
            sb.AppendLine("Redacted Game.log snippet:");
            if (!scan.GameLog.Found)
            {
                sb.AppendLine("Game.log was not found.");
            }
            else
            {
                if (scan.GameLog.Findings.Count == 0)
                {
                    sb.AppendLine("No matched crash/error lines.");
                }
                else
                {
                    sb.AppendLine("Matched lines:");
                    foreach (var finding in scan.GameLog.Findings)
                    {
                        foreach (var sample in finding.Samples)
                            sb.AppendLine("  " + sample);
                    }
                }

                var lines = gameLogLines ?? Array.Empty<string>();
                if (lines.Count == 0)
                {
                    sb.AppendLine("Last Game.log lines were not available.");
                }
                else
                {
                    sb.AppendLine("Last " + Math.Min(GameLogTailLines, lines.Count) + " Game.log lines:");
                    foreach (var line in lines.Skip(Math.Max(0, lines.Count - GameLogTailLines)))
                        sb.AppendLine(line);
                }
            }
        }

        return PrivacyRedactor.Redact(sb.ToString(), privacy);
    }

    public static string BuildGitHubIssueUrl(string? title = null, string? shortBody = null)
    {
        var issueTitle = string.IsNullOrWhiteSpace(title)
            ? "Bug report: StarCitizen-Diag v" + ToolInfo.Version
            : title.Trim();
        var body = string.IsNullOrWhiteSpace(shortBody)
            ? "The full redacted report was copied to the clipboard. Press Ctrl+V to paste it here.\n\nWhat happened?\n"
            : shortBody.Trim();

        var url = GitHubNewIssueBase
                  + "?title=" + Uri.EscapeDataString(issueTitle)
                  + "&body=" + Uri.EscapeDataString(body);

        if (url.Length <= MaxGitHubUrlLength)
            return url;

        var fallbackBody = "The full redacted report was copied to the clipboard. Press Ctrl+V to paste it here.";
        return GitHubNewIssueBase
               + "?title=" + Uri.EscapeDataString(issueTitle)
               + "&body=" + Uri.EscapeDataString(fallbackBody);
    }

    public static string DefaultSaveFileName(DateTime? now = null)
        => "StarCitizen-Diag-BugReport-" + (now ?? DateTime.Now).ToString("yyyyMMdd-HHmmss") + ".txt";

    private static void AppendCard(StringBuilder sb, string name, CardStatus card)
        => sb.AppendLine("- " + name + ": " + card.Label + " — " + card.Headline);
}
