namespace StarCitizenDiag.Core;

public enum TrafficLight
{
    Unknown,
    Good,
    Warning,
    Issue
}

public enum FindingSeverity
{
    Medium,
    High,
    Critical
}

public sealed class CrashFinding
{
    public string Key { get; init; } = "";
    public string Name { get; init; } = "";
    public FindingSeverity Severity { get; init; }
    public string Detail { get; init; } = "";
    public IReadOnlyList<string> Fixes { get; init; } = Array.Empty<string>();
    public IReadOnlyList<string> Samples { get; init; } = Array.Empty<string>();
}

public sealed class GameLogAnalysis
{
    public string? Path { get; init; }
    public bool Found { get; init; }
    public int LineCount { get; init; }
    public DateTime? LastWrite { get; init; }
    public IReadOnlyList<CrashFinding> Findings { get; init; } = Array.Empty<CrashFinding>();
    public string Summary { get; init; } = "";
    public IReadOnlyList<string> ExitInfo { get; init; } = Array.Empty<string>();
    public string? Error { get; init; }
}

public sealed class PagefileEntry
{
    public string Name { get; init; } = "";
    public int AllocatedMB { get; init; }
    public int CurrentUsageMB { get; init; }
    public int PeakMB { get; init; }
}

public sealed class MemoryInfo
{
    public double TotalRamGB { get; init; }
    public string RamStatus { get; init; } = "Unknown";
    public IReadOnlyList<PagefileEntry> Pagefiles { get; init; } = Array.Empty<PagefileEntry>();
    public string PagefileMode { get; init; } = "Unknown";
    public int PagefileTotalMB { get; init; }
    public int PagefileInitialMB { get; init; }
    public int PagefileMaximumMB { get; init; }
    public string PagefileMediaType { get; init; } = "Unknown";
    public string PagefileStatus { get; init; } = "Unknown";
    public IReadOnlyList<string> Notes { get; init; } = Array.Empty<string>();

    public bool PagefileOnSsd =>
        PagefileMediaType.Equals("SSD", StringComparison.OrdinalIgnoreCase) ||
        PagefileMediaType.Equals("SCM", StringComparison.OrdinalIgnoreCase);
}

public sealed class DiskInfo
{
    public string? DriveLetter { get; init; }
    public string MediaType { get; init; } = "Unknown";
    public string BusType { get; init; } = "";
    public double FreeGB { get; init; } = -1;
    public double SizeGB { get; init; } = -1;
    public string MediaStatus { get; init; } = "Unknown";
    public string FreeStatus { get; init; } = "Unknown";
    public IReadOnlyList<string> Notes { get; init; } = Array.Empty<string>();
}

public sealed class GpuInfo
{
    public string Name { get; init; } = "";
    public string Vendor { get; init; } = "Unknown";
    public string Kind { get; init; } = "Unknown";
    public string DriverVersion { get; init; } = "";
    public DateTime? DriverDate { get; init; }
    public int AgeDays { get; init; } = -1;
    public string Status { get; init; } = "Unknown";
}

public sealed class PnpError
{
    public string Name { get; init; } = "";
    public string Class { get; init; } = "";
    public int Code { get; init; }
}

public sealed class WindowsInfo
{
    public string Caption { get; init; } = "Unknown";
    public string Version { get; init; } = "";
    public string Build { get; init; } = "";
    public string DisplayVersion { get; init; } = "";
}

public sealed class VcRedistInfo
{
    public bool Installed { get; init; }
    public string Version { get; init; } = "";
    public string Status { get; init; } = "Missing";
}

public sealed class UserFolderInfo
{
    public string Path { get; init; } = "";
    public string Channel { get; init; } = "";
    public double SizeMB { get; init; }
    public string MappingsPath { get; init; } = "";
    public bool MappingsExist { get; init; }
    public IReadOnlyList<string> MappingFiles { get; init; } = Array.Empty<string>();
    public bool HasCustomKeybinds { get; init; }
}

public sealed class ScanResult
{
    public DateTime Time { get; init; } = DateTime.Now;
    public GameLogAnalysis GameLog { get; init; } = new();
    public MemoryInfo Memory { get; init; } = new();
    public DiskInfo Disk { get; init; } = new();
    public IReadOnlyList<GpuInfo> Gpus { get; init; } = Array.Empty<GpuInfo>();
    public WindowsInfo Windows { get; init; } = new();
    public VcRedistInfo VcRedist { get; init; } = new();
    public bool Admin { get; init; }
    public IReadOnlyList<PnpError> PnpErrors { get; init; } = Array.Empty<PnpError>();
    public IReadOnlyList<UserFolderInfo> UserFolders { get; init; } = Array.Empty<UserFolderInfo>();
}

public sealed class PrivacyContext
{
    public string? UserProfile { get; init; }
    public string? UserName { get; init; }
    public string? ComputerName { get; init; }
}

public sealed class CardStatus
{
    public TrafficLight Light { get; init; }
    public string Label { get; init; } = "";
    public string Headline { get; init; } = "";
    public string Body { get; init; } = "";
}
