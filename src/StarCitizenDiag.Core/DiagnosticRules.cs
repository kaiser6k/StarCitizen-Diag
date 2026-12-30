namespace StarCitizenDiag.Core;

/// <summary>
/// Thresholds and status labels ported from the PowerShell diagnostic tool.
/// Usable RAM is often slightly under the installed amount (for example 31.8 GB on a 32 GB PC).
/// </summary>
public static class DiagnosticRules
{
    public const double RamOkThresholdGb = 31;
    public const double RamCriticalThresholdGb = 12;
    public const int RecommendedPagefileMinMb = 16000;
    public const int RecommendedPagefileInitialMb = 16384;
    public const int RecommendedPagefileMaximumMb = 32768;
    public const double LowFreeSpaceGb = 20;
    public const int GpuOldDays = 90;
    public const int GpuOutdatedDays = 120;

    public static string EvaluateRam(double totalRamGb)
    {
        if (totalRamGb <= 0)
            return "Unknown";
        return totalRamGb < RamOkThresholdGb ? "Low" : "OK";
    }

    public static string EvaluatePagefile(double totalRamGb, int pagefileCount, int pagefileTotalMb)
    {
        if (pagefileCount <= 0)
            return "None";
        if (totalRamGb > 0 && totalRamGb < RamOkThresholdGb && pagefileTotalMb < RecommendedPagefileMinMb)
            return "Small";
        return "OK";
    }

    public static string EvaluateFreeSpace(double freeGb)
    {
        if (freeGb < 0)
            return "Unknown";
        return freeGb < LowFreeSpaceGb ? "Low" : "OK";
    }

    public static string EvaluateMedia(string? mediaType)
    {
        if (string.Equals(mediaType, "HDD", StringComparison.OrdinalIgnoreCase))
            return "Critical";
        if (string.Equals(mediaType, "SSD", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(mediaType, "SCM", StringComparison.OrdinalIgnoreCase))
            return "OK";
        return "Unknown";
    }

    public static string EvaluateGpuAge(int ageDays)
    {
        if (ageDays < 0)
            return "Unknown";
        if (ageDays > GpuOutdatedDays)
            return "Outdated";
        if (ageDays > GpuOldDays)
            return "Old";
        return "OK";
    }

    public static int AgeDays(DateTime driverDate, DateTime now)
        => (int)(now.Date - driverDate.Date).TotalDays;

    public static TrafficLight LightForStatus(string? status) => status switch
    {
        "OK" => TrafficLight.Good,
        "Low" or "Small" or "Old" or "Unknown" => TrafficLight.Warning,
        "Outdated" or "None" or "Missing" or "Critical" => TrafficLight.Issue,
        _ => TrafficLight.Unknown
    };

    public static string TrafficLabel(TrafficLight light) => light switch
    {
        TrafficLight.Good => "Looks Good",
        TrafficLight.Warning => "Warning",
        TrafficLight.Issue => "Issue Found",
        _ => "Not scanned"
    };

    public static MemoryInfo ApplyMemoryRules(MemoryInfo raw)
    {
        var notes = new List<string>(raw.Notes);
        var ramStatus = EvaluateRam(raw.TotalRamGB);
        var pagefileStatus = EvaluatePagefile(raw.TotalRamGB, raw.Pagefiles.Count, raw.PagefileTotalMB);
        var preview = new MemoryInfo
        {
            TotalRamGB = raw.TotalRamGB,
            RamStatus = ramStatus,
            Pagefiles = raw.Pagefiles,
            PagefileMode = raw.PagefileMode,
            PagefileTotalMB = raw.PagefileTotalMB,
            PagefileInitialMB = raw.PagefileInitialMB,
            PagefileMaximumMB = raw.PagefileMaximumMB,
            PagefileMediaType = raw.PagefileMediaType,
            PagefileStatus = pagefileStatus
        };
        if (ramStatus == "Low" && !HasRecommendedSsdPagefile(preview))
            notes.Add("Less than 32 GB RAM: Star Citizen strongly benefits from a 16-32 GB pagefile on an SSD.");
        else if (ramStatus == "Low" && HasRecommendedSsdPagefile(preview))
            notes.Add("RAM is under 32 GB. The recommended SSD pagefile is active.");

        if (pagefileStatus == "None")
            notes.Add("No pagefile detected. Star Citizen can crash with out-of-memory errors without a pagefile.");
        else if (pagefileStatus == "Small")
            notes.Add($"Pagefile is about {raw.PagefileTotalMB / 1024.0:N1} GB. With under 32 GB RAM, 16-32 GB on an SSD is recommended.");

        return new MemoryInfo
        {
            TotalRamGB = raw.TotalRamGB,
            RamStatus = ramStatus,
            Pagefiles = raw.Pagefiles,
            PagefileMode = raw.PagefileMode,
            PagefileTotalMB = raw.PagefileTotalMB,
            PagefileInitialMB = raw.PagefileInitialMB,
            PagefileMaximumMB = raw.PagefileMaximumMB,
            PagefileMediaType = raw.PagefileMediaType,
            PagefileStatus = pagefileStatus,
            Notes = notes
        };
    }

    public static bool HasRecommendedSsdPagefile(MemoryInfo memory)
    {
        if (!memory.PagefileOnSsd || memory.Pagefiles.Count == 0)
            return false;

        var customRecommended =
            memory.PagefileInitialMB >= RecommendedPagefileInitialMb &&
            memory.PagefileMaximumMB >= RecommendedPagefileMaximumMb;
        var allocatedEnough = memory.PagefileTotalMB >= RecommendedPagefileMinMb;
        var systemManaged = memory.PagefileMode.Contains("automatic", StringComparison.OrdinalIgnoreCase) ||
                            memory.PagefileMode.Contains("System managed", StringComparison.OrdinalIgnoreCase);

        if (customRecommended)
            return true;
        return systemManaged && allocatedEnough;
    }

    public static DiskInfo ApplyDiskRules(DiskInfo raw)
    {
        var notes = new List<string>(raw.Notes);
        var mediaStatus = EvaluateMedia(raw.MediaType);
        var freeStatus = EvaluateFreeSpace(raw.FreeGB);

        if (freeStatus == "Low")
            notes.Add("Less than 20 GB free. Star Citizen needs free space for patches, shader cache, and the pagefile.");
        if (mediaStatus == "Critical")
            notes.Add("Star Citizen is on a hard disk drive (HDD). This causes severe stutter and long loads. Move it to an SSD.");
        else if (mediaStatus == "Unknown")
            notes.Add("Could not determine SSD vs HDD (this can happen without extra permissions). Check in Task Manager > Performance.");

        return new DiskInfo
        {
            DriveLetter = raw.DriveLetter,
            MediaType = raw.MediaType,
            BusType = raw.BusType,
            FreeGB = raw.FreeGB,
            SizeGB = raw.SizeGB,
            MediaStatus = mediaStatus,
            FreeStatus = freeStatus,
            Notes = notes
        };
    }

    public static GpuInfo ApplyGpuRules(GpuInfo raw, DateTime now)
    {
        var ageDays = raw.DriverDate is DateTime date ? AgeDays(date, now) : -1;
        return new GpuInfo
        {
            Name = raw.Name,
            Vendor = raw.Vendor,
            Kind = raw.Kind,
            DriverVersion = raw.DriverVersion,
            DriverDate = raw.DriverDate,
            AgeDays = ageDays,
            Status = EvaluateGpuAge(ageDays)
        };
    }
}
