using System.Text;

namespace StarCitizenDiag.Core;

public static class CardStatusBuilder
{
    public static CardStatus GameLog(GameLogAnalysis analysis)
    {
        if (!analysis.Found)
        {
            return new CardStatus
            {
                Light = TrafficLight.Warning,
                Label = DiagnosticRules.TrafficLabel(TrafficLight.Warning),
                Headline = "Game.log was not found automatically",
                Body = (analysis.Error ?? "Game.log not found.") +
                       " Click Browse Game.log... and pick the file. Usual place: C:\\Program Files\\Roberts Space Industries\\StarCitizen\\LIVE\\Game.log. Custom RSI library folders such as F:\\RSI\\StarCitizen\\LIVE are also checked."
            };
        }

        if (analysis.Findings.Count == 0)
        {
            return new CardStatus
            {
                Light = TrafficLight.Good,
                Label = DiagnosticRules.TrafficLabel(TrafficLight.Good),
                Headline = "No known crash signature found",
                Body = $"Read {analysis.LineCount} lines from {analysis.Path}. If the game still crashes, check the other cards and share the Discord report."
                       + GameLogFreshnessNote(analysis)
            };
        }

        var worst = analysis.Findings.Any(f => f.Severity is FindingSeverity.Critical or FindingSeverity.High)
            ? TrafficLight.Issue
            : TrafficLight.Warning;

        var sb = new StringBuilder();
        foreach (var finding in analysis.Findings)
        {
            sb.AppendLine(finding.Name);
            sb.AppendLine(finding.Detail);
            sb.AppendLine("What to try:");
            var n = 1;
            foreach (var fix in finding.Fixes)
            {
                sb.AppendLine($"  {n}. {fix}");
                n++;
            }
            sb.AppendLine();
        }

        return new CardStatus
        {
            Light = worst,
            Label = DiagnosticRules.TrafficLabel(worst),
            Headline = analysis.Summary,
            Body = sb.ToString().Trim() + GameLogFreshnessNote(analysis)
        };
    }

    public static CardStatus Memory(MemoryInfo memory)
    {
        var recommendedSsd = DiagnosticRules.HasRecommendedSsdPagefile(memory);
        TrafficLight light;
        if (memory.TotalRamGB > 0 && memory.TotalRamGB < DiagnosticRules.RamCriticalThresholdGb)
            light = TrafficLight.Issue;
        else if (memory.PagefileStatus == "None")
            light = TrafficLight.Issue;
        else if (memory.RamStatus == "Low" && recommendedSsd)
            light = TrafficLight.Good;
        else if (memory.RamStatus == "Low" || memory.PagefileStatus == "Small" ||
                 (memory.RamStatus == "Low" && !memory.PagefileOnSsd && memory.PagefileMediaType != "Unknown"))
            light = TrafficLight.Warning;
        else if (memory.RamStatus == "OK" && memory.PagefileStatus == "OK")
            light = TrafficLight.Good;
        else
            light = TrafficLight.Warning;

        var sb = new StringBuilder();
        if (recommendedSsd && memory.RamStatus == "Low")
            sb.AppendLine($"Total RAM: {memory.TotalRamGB} GB");
        else
            sb.AppendLine($"Total RAM: {memory.TotalRamGB} GB ({memory.RamStatus})");
        if (memory.Pagefiles.Count == 0)
        {
            sb.AppendLine("Pagefile: none detected");
        }
        else
        {
            foreach (var p in memory.Pagefiles)
                sb.AppendLine($"Pagefile: {p.Name}  allocated {p.AllocatedMB / 1024.0:N1} GB, peak used {p.PeakMB / 1024.0:N1} GB");
        }
        if (!string.IsNullOrWhiteSpace(memory.PagefileMediaType) && memory.PagefileMediaType != "Unknown")
            sb.AppendLine($"Pagefile drive: {memory.PagefileMediaType}");
        sb.AppendLine($"Pagefile mode: {memory.PagefileMode}");
        sb.AppendLine($"Pagefile status: {memory.PagefileStatus}");
        foreach (var note in memory.Notes)
            sb.AppendLine(note);

        var headline = light == TrafficLight.Good && recommendedSsd && memory.RamStatus == "Low"
            ? "Memory & pagefile look good (recommended SSD pagefile active)"
            : light == TrafficLight.Good
                ? "Memory and pagefile look fine"
                : light == TrafficLight.Issue && memory.TotalRamGB > 0 && memory.TotalRamGB < DiagnosticRules.RamCriticalThresholdGb
                    ? "This PC has less than 12 GB RAM"
                    : light == TrafficLight.Issue
                        ? "No pagefile detected"
                        : "Memory or pagefile needs attention";

        return new CardStatus
        {
            Light = light,
            Label = DiagnosticRules.TrafficLabel(light),
            Headline = headline,
            Body = sb.ToString().Trim()
        };
    }

    private static string GameLogFreshnessNote(GameLogAnalysis analysis)
    {
        var stamp = analysis.LastWrite is DateTime written
            ? written.ToString("MMM d, yyyy h:mm tt")
            : "unknown";
        return Environment.NewLine + Environment.NewLine +
               "Log last updated: " + stamp + Environment.NewLine +
               "Launching Star Citizen writes a fresh Game.log.";
    }

    public static CardStatus Storage(DiskInfo disk)
    {
        TrafficLight light;
        if (disk.MediaStatus == "Critical")
            light = TrafficLight.Issue;
        else if (disk.FreeStatus == "Low" || disk.MediaStatus == "Unknown")
            light = TrafficLight.Warning;
        else if (disk.MediaStatus == "OK" && disk.FreeStatus == "OK")
            light = TrafficLight.Good;
        else
            light = TrafficLight.Warning;

        var mediaText = disk.MediaType;
        if (!string.IsNullOrEmpty(disk.BusType))
            mediaText += " (" + disk.BusType + ")";

        var sb = new StringBuilder();
        sb.AppendLine($"Star Citizen drive: {disk.DriveLetter}:  Type: {mediaText} [{disk.MediaStatus}]");
        if (disk.FreeGB >= 0)
            sb.AppendLine($"Free space: {disk.FreeGB} GB of {disk.SizeGB} GB [{disk.FreeStatus}]");
        else
            sb.AppendLine("Free space: unknown");
        foreach (var note in disk.Notes)
            sb.AppendLine(note);

        var headline = light == TrafficLight.Good
            ? "Drive type and free space look fine"
            : disk.MediaStatus == "Critical"
                ? "Star Citizen is on a hard drive (HDD)"
                : "Storage needs attention";

        return new CardStatus
        {
            Light = light,
            Label = DiagnosticRules.TrafficLabel(light),
            Headline = headline,
            Body = sb.ToString().Trim()
        };
    }

    public static CardStatus Graphics(IReadOnlyList<GpuInfo> gpus, IReadOnlyList<PnpError> pnpErrors)
    {
        TrafficLight light = TrafficLight.Good;
        if (gpus.Count == 0)
            light = TrafficLight.Warning;
        if (gpus.Any(g => g.Status == "Outdated") || pnpErrors.Count > 0)
            light = TrafficLight.Issue;
        else if (gpus.Any(g => g.Status is "Old" or "Unknown") && light != TrafficLight.Issue)
            light = TrafficLight.Warning;

        var sb = new StringBuilder();
        if (gpus.Count == 0)
            sb.AppendLine("No graphics adapter detected.");
        foreach (var gpu in gpus)
        {
            var dateText = gpu.DriverDate is DateTime d ? d.ToString("yyyy-MM-dd") : "unknown date";
            var ageText = gpu.AgeDays >= 0 ? $" ({gpu.AgeDays} days old)" : "";
            sb.AppendLine($"{gpu.Name} [{gpu.Vendor}, {gpu.Kind}]");
            sb.AppendLine($"  Driver {gpu.DriverVersion}  dated {dateText}{ageText} [{gpu.Status}]");
            if (gpu.Status == "Old")
                sb.AppendLine("  Driver is older than 90 days. Consider updating from the official vendor page.");
            else if (gpu.Status == "Outdated")
                sb.AppendLine("  Driver is older than 120 days. Update it from the official vendor page.");
        }

        if (pnpErrors.Count == 0)
            sb.AppendLine("Device Manager: no driver errors reported.");
        else
        {
            sb.AppendLine($"Device Manager driver errors: {pnpErrors.Count}");
            foreach (var err in pnpErrors)
            {
                var cls = string.IsNullOrEmpty(err.Class) ? "" : $" [{err.Class}]";
                sb.AppendLine($"  {err.Name}{cls} - code {err.Code}: {PnpErrorText.Describe(err.Code)}");
            }
        }

        var headline = light == TrafficLight.Good
            ? "Graphics drivers look current"
            : light == TrafficLight.Issue
                ? "Graphics driver issue found"
                : "Graphics drivers may need an update";

        return new CardStatus
        {
            Light = light,
            Label = DiagnosticRules.TrafficLabel(light),
            Headline = headline,
            Body = sb.ToString().Trim()
        };
    }

    public static CardStatus WindowsVc(WindowsInfo windows, VcRedistInfo vc)
    {
        var light = vc.Installed ? TrafficLight.Good : TrafficLight.Issue;
        var winText = windows.Caption;
        if (!string.IsNullOrEmpty(windows.DisplayVersion))
            winText += " " + windows.DisplayVersion;
        winText += $" (build {windows.Build})";

        var vcText = vc.Installed
            ? $"Visual C++ 2015-2022 Redistributable (x64): installed {vc.Version}"
            : "Visual C++ 2015-2022 Redistributable (x64): NOT found. Use Install/Repair Visual C++.";

        return new CardStatus
        {
            Light = light,
            Label = DiagnosticRules.TrafficLabel(light),
            Headline = vc.Installed ? "Windows and Visual C++ look fine" : "Visual C++ runtime is missing",
            Body = winText + Environment.NewLine + vcText
        };
    }

    public static CardStatus UserFolders(IReadOnlyList<UserFolderInfo> folders)
    {
        if (folders.Count == 0)
        {
            return new CardStatus
            {
                Light = TrafficLight.Warning,
                Label = DiagnosticRules.TrafficLabel(TrafficLight.Warning),
                Headline = "No Star Citizen USER folder found",
                Body = "It is created the first time the game runs, usually at C:\\Program Files\\Roberts Space Industries\\StarCitizen\\LIVE\\USER. Scanning only reads this folder."
            };
        }

        var sb = new StringBuilder();
        foreach (var folder in folders)
        {
            sb.AppendLine($"[{folder.Channel}] {folder.Path}");
            sb.AppendLine($"  Size: {folder.SizeMB} MB");
            if (folder.HasCustomKeybinds)
                sb.AppendLine($"  Custom keybinding files: YES ({folder.MappingFiles.Count}) in USER\\Client\\0\\Controls\\Mappings");
            else if (folder.MappingsExist)
                sb.AppendLine("  Custom keybinding files: none (Mappings folder is empty)");
            else
                sb.AppendLine("  Custom keybinding files: none (no Client\\0\\Controls\\Mappings folder)");
        }
        sb.Append("Scanning only reads this folder. To reset it safely, use Backup Keybinds & Reset USER Folder.");

        return new CardStatus
        {
            Light = TrafficLight.Good,
            Label = DiagnosticRules.TrafficLabel(TrafficLight.Good),
            Headline = folders.Count == 1 ? "USER folder found" : $"{folders.Count} USER folders found",
            Body = sb.ToString().Trim()
        };
    }
}
