using System.Text.RegularExpressions;

namespace StarCitizenDiag.Core;

public static class GpuClassifier
{
    private static readonly Regex VirtualName = new(
        @"Virtual|Basic Display|Remote|Parsec|Citrix",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    public static bool IsVirtualAdapter(string? name)
        => !string.IsNullOrEmpty(name) && VirtualName.IsMatch(name);

    public static string DetectVendor(string? name)
    {
        if (string.IsNullOrEmpty(name))
            return "Unknown";
        if (Regex.IsMatch(name, @"NVIDIA|GeForce|Quadro", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant))
            return "NVIDIA";
        if (Regex.IsMatch(name, @"AMD|Radeon|ATI ", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant))
            return "AMD";
        if (Regex.IsMatch(name, @"Intel", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant))
            return "Intel";
        return "Unknown";
    }

    /// <summary>
    /// Discrete vs integrated, based on the adapter name.
    /// </summary>
    public static string DetectKind(string? name, string? vendor)
    {
        name ??= "";
        vendor ??= "Unknown";
        if (IsVirtualAdapter(name))
            return "Virtual";

        if (vendor == "NVIDIA")
            return "Discrete";

        if (vendor == "AMD")
        {
            if (Regex.IsMatch(name, @"RX\s*\d|Radeon Pro|Radeon VII|\bVII\b|Fury|Nano|Vega\s*\d|XT\b",
                    RegexOptions.IgnoreCase | RegexOptions.CultureInvariant))
                return "Discrete";
            if (Regex.IsMatch(name, @"Radeon\(TM\) Graphics|Radeon Graphics|Vega\s*\d*\s*Graphics|Graphics$",
                    RegexOptions.IgnoreCase | RegexOptions.CultureInvariant))
                return "Integrated";
            return "Discrete";
        }

        if (vendor == "Intel")
        {
            // Intel Arc A/B-series cards are discrete. "Intel Arc Graphics" without a model is usually integrated.
            if (Regex.IsMatch(name, @"Arc.*\b[AB]\d{3}\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant))
                return "Discrete";
            return "Integrated";
        }

        return "Unknown";
    }

    public static string? VendorDriverUrl(string vendor) => vendor switch
    {
        "NVIDIA" => "https://www.nvidia.com/en-us/drivers/",
        "AMD" => "https://www.amd.com/en/support/download/drivers.html",
        "Intel" => "https://www.intel.com/content/www/us/en/download/785597/intel-arc-iris-xe-graphics-windows.html",
        _ => null
    };
}
