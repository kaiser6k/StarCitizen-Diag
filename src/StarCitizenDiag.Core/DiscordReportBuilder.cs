using System.Text;

namespace StarCitizenDiag.Core;

public static class DiscordReportBuilder
{
    public static string Build(ScanResult scan, PrivacyContext privacy)
    {
        var sb = new StringBuilder();
        sb.AppendLine($"**Star Citizen Diagnostic Report** (tool v{ToolInfo.Version}, {scan.Time:yyyy-MM-dd HH:mm})");

        var win = scan.Windows;
        var winLine = win.Caption;
        if (!string.IsNullOrEmpty(win.DisplayVersion))
            winLine += " " + win.DisplayVersion;
        sb.AppendLine($"- **OS:** {winLine} (build {win.Build})");

        var mem = scan.Memory;
        sb.AppendLine($"- **RAM:** {mem.TotalRamGB} GB [{mem.RamStatus}]");
        if (mem.Pagefiles.Count == 0)
        {
            sb.AppendLine("- **Pagefile:** none detected");
        }
        else
        {
            var parts = mem.Pagefiles.Select(p => $"{p.Name} {p.AllocatedMB / 1024.0:N1} GB");
            sb.AppendLine($"- **Pagefile:** {string.Join(", ", parts)} - {mem.PagefileMode} [{mem.PagefileStatus}]");
        }

        var disk = scan.Disk;
        var mediaText = disk.MediaType;
        if (!string.IsNullOrEmpty(disk.BusType))
            mediaText += " (" + disk.BusType + ")";
        var freeText = "free space unknown";
        if (disk.FreeGB >= 0)
            freeText = $"{disk.FreeGB} GB free of {disk.SizeGB} GB [{disk.FreeStatus}]";
        sb.AppendLine($"- **Drive {disk.DriveLetter}:** {mediaText} [{disk.MediaStatus}], {freeText}");

        if (scan.Gpus.Count == 0)
            sb.AppendLine("- **GPU:** not detected");
        foreach (var gpu in scan.Gpus)
        {
            var dateText = gpu.DriverDate is DateTime d ? d.ToString("yyyy-MM-dd") : "unknown date";
            var kindText = string.IsNullOrEmpty(gpu.Kind) ? "" : ", " + gpu.Kind;
            var ageText = gpu.AgeDays >= 0 ? $", {gpu.AgeDays} days old" : "";
            sb.AppendLine($"- **GPU:** {gpu.Name} ({gpu.Vendor}{kindText}) - driver {gpu.DriverVersion} ({dateText}{ageText}) [{gpu.Status}]");
        }

        if (scan.PnpErrors.Count == 0)
        {
            sb.AppendLine("- **Device Manager:** no driver errors");
        }
        else
        {
            sb.AppendLine($"- **Device Manager driver errors:** {scan.PnpErrors.Count}");
            foreach (var err in scan.PnpErrors)
                sb.AppendLine($"  - {err.Name} - code {err.Code}: {PnpErrorText.Describe(err.Code)}");
        }

        if (scan.VcRedist.Installed)
            sb.AppendLine($"- **Visual C++ 2015-2022 x64:** installed {scan.VcRedist.Version}");
        else
            sb.AppendLine("- **Visual C++ 2015-2022 x64:** NOT found");

        var gl = scan.GameLog;
        if (gl.Found)
        {
            var modified = gl.LastWrite is DateTime lw ? lw.ToString("yyyy-MM-dd HH:mm") : "unknown";
            sb.AppendLine($"- **Game.log:** {gl.Path} (modified {modified})");
            sb.AppendLine($"- **Crash reason:** {gl.Summary}");
            foreach (var finding in gl.Findings)
                sb.AppendLine($"  - {finding.Name}: {finding.Detail}");
        }
        else
        {
            sb.AppendLine("- **Game.log:** not found");
        }

        if (scan.UserFolders.Count == 0)
        {
            sb.AppendLine("- **USER folder:** not found");
        }
        else
        {
            foreach (var folder in scan.UserFolders)
            {
                var kb = folder.HasCustomKeybinds
                    ? $"custom keybind files: yes ({folder.MappingFiles.Count})"
                    : "no custom keybind files";
                sb.AppendLine($"- **USER folder ({folder.Channel}):** {folder.Path} - {folder.SizeMB} MB - {kb}");
            }
        }

        return PrivacyRedactor.Redact(sb.ToString(), privacy);
    }
}
