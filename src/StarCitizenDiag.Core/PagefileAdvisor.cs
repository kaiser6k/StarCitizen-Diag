namespace StarCitizenDiag.Core;

public sealed class PagefileDriveCandidate
{
    public string Letter { get; init; } = "";
    public string MediaType { get; init; } = "Unknown";
    public double FreeGB { get; init; } = -1;
    public double SizeGB { get; init; } = -1;

    public bool IsSsd =>
        MediaType.Equals("SSD", StringComparison.OrdinalIgnoreCase) ||
        MediaType.Equals("SCM", StringComparison.OrdinalIgnoreCase);
}

public sealed class PagefileRecommendation
{
    public double DetectedRamGB { get; init; }
    public double RamClassGB { get; init; }
    public bool UseSystemManaged { get; init; }
    public int InitialMB { get; init; }
    public int MaximumMB { get; init; }
    public string? TargetDriveLetter { get; init; }
    public string TargetMediaType { get; init; } = "";
    public double TargetFreeGB { get; init; } = -1;
    public double RequiredFreeGB { get; init; }
    public bool CanApply { get; init; }
    public string DisplayText { get; init; } = "";
    public string BlockReason { get; init; } = "";
}

/// <summary>
/// RAM- and SSD-aware Windows pagefile recommendation for Star Citizen.
/// Usable RAM is often a little under the installed amount (31.8 GB on a 32 GB PC,
/// 63.8 GB on a 64 GB PC), so those machines are classified by installed size.
/// </summary>
public static class PagefileAdvisor
{
    public const int HeadroomGB = 20;
    public const int SmallRamInitialMB = 16384;
    public const int SmallRamMaximumMB = 32768;
    public const int LargeRamInitialMB = 8192;
    public const int LargeRamMaximumMB = 16384;

    public static double ClassifyRamGB(double detectedRamGB)
    {
        if (detectedRamGB <= 0)
            return 0;
        if (detectedRamGB >= 63.5)
            return Math.Max(64, Math.Round(detectedRamGB));
        if (detectedRamGB >= 31)
            return Math.Max(32, Math.Round(detectedRamGB));
        return detectedRamGB;
    }

    public static (bool SystemManaged, int InitialMB, int MaximumMB) SizesForRam(double detectedRamGB)
    {
        var ramClass = ClassifyRamGB(detectedRamGB);
        if (ramClass <= 0)
            return (false, SmallRamInitialMB, SmallRamMaximumMB);
        if (ramClass < 20)
            return (false, SmallRamInitialMB, SmallRamMaximumMB);
        if (ramClass < 32)
            return (false, SmallRamInitialMB, SmallRamMaximumMB);
        if (ramClass < 64)
            return (false, LargeRamInitialMB, LargeRamMaximumMB);
        return (true, 0, 0);
    }

    public static PagefileRecommendation Recommend(
        double detectedRamGB,
        IReadOnlyList<PagefileDriveCandidate> drives,
        string? starCitizenDriveLetter)
    {
        var ramClass = ClassifyRamGB(detectedRamGB);
        var sizes = SizesForRam(detectedRamGB);
        var ramLabel = detectedRamGB > 0 ? detectedRamGB.ToString("0.0") : "unknown";

        if (sizes.SystemManaged)
        {
            return new PagefileRecommendation
            {
                DetectedRamGB = detectedRamGB,
                RamClassGB = ramClass,
                UseSystemManaged = true,
                CanApply = true,
                DisplayText = $"Recommended for your {ramLabel} GB RAM: Windows System Managed (Automatic)"
            };
        }

        var maxGB = sizes.MaximumMB / 1024.0;
        var required = maxGB + HeadroomGB;
        var pick = PickSsd(drives, starCitizenDriveLetter, required);
        if (pick is null)
        {
            var reason = ExplainNoSsd(drives, required, maxGB);
            return new PagefileRecommendation
            {
                DetectedRamGB = detectedRamGB,
                RamClassGB = ramClass,
                InitialMB = sizes.InitialMB,
                MaximumMB = sizes.MaximumMB,
                RequiredFreeGB = required,
                CanApply = false,
                BlockReason = reason,
                DisplayText = $"Recommended for your {ramLabel} GB RAM: {FormatGb(sizes.InitialMB)} – {FormatGb(sizes.MaximumMB)} on an SSD. {reason}"
            };
        }

        var initialGb = FormatGb(sizes.InitialMB);
        var maxGbText = FormatGb(sizes.MaximumMB);
        return new PagefileRecommendation
        {
            DetectedRamGB = detectedRamGB,
            RamClassGB = ramClass,
            InitialMB = sizes.InitialMB,
            MaximumMB = sizes.MaximumMB,
            TargetDriveLetter = pick.Letter,
            TargetMediaType = pick.MediaType,
            TargetFreeGB = pick.FreeGB,
            RequiredFreeGB = required,
            CanApply = true,
            DisplayText = $"Recommended for your {ramLabel} GB RAM: {initialGb} – {maxGbText} on {pick.Letter}: (SSD)"
        };
    }

    public static PagefileDriveCandidate? PickSsd(
        IReadOnlyList<PagefileDriveCandidate> drives,
        string? starCitizenDriveLetter,
        double requiredFreeGB)
    {
        var ssds = drives
            .Where(d => d.IsSsd && !string.IsNullOrWhiteSpace(d.Letter))
            .Select(d => new PagefileDriveCandidate
            {
                Letter = d.Letter.Trim().TrimEnd(':').ToUpperInvariant(),
                MediaType = d.MediaType,
                FreeGB = d.FreeGB,
                SizeGB = d.SizeGB
            })
            .Where(d => d.Letter.Length == 1)
            .ToList();

        bool HasRoom(PagefileDriveCandidate d) => d.FreeGB >= requiredFreeGB;

        var system = ssds.FirstOrDefault(d => d.Letter == "C" && HasRoom(d));
        if (system is not null)
            return system;

        var scLetter = (starCitizenDriveLetter ?? "").Trim().TrimEnd(':').ToUpperInvariant();
        if (scLetter.Length == 1)
        {
            var game = ssds.FirstOrDefault(d => d.Letter == scLetter && HasRoom(d));
            if (game is not null)
                return game;
        }

        return ssds
            .Where(HasRoom)
            .OrderByDescending(d => d.FreeGB)
            .FirstOrDefault();
    }

    private static string ExplainNoSsd(IReadOnlyList<PagefileDriveCandidate> drives, double requiredFreeGB, double maxGB)
    {
        var ssds = drives.Where(d => d.IsSsd).ToList();
        if (ssds.Count == 0)
        {
            return "No SSD was found. A Star Citizen pagefile should live on an SSD, so this tool will not put it on a hard drive.";
        }

        var best = ssds.OrderByDescending(d => d.FreeGB).First();
        var free = best.FreeGB < 0 ? "unknown" : best.FreeGB.ToString("0.0") + " GB";
        return $"No SSD has enough free space. A {maxGB:0} GB maximum pagefile needs at least {requiredFreeGB:0} GB free ({maxGB:0} GB + {HeadroomGB} GB safety room). The roomiest SSD is {best.Letter}: with {free} free. Free up space, then try again.";
    }

    private static string FormatGb(int megabytes) => (megabytes / 1024) + " GB";
}
