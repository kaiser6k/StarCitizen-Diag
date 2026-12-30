namespace StarCitizenDiag.Core;

public static class PnpErrorText
{
    public static string Describe(int code) => code switch
    {
        1 => "not configured correctly",
        3 => "driver may be corrupted, or the system is low on memory",
        10 => "device cannot start",
        12 => "not enough free resources",
        14 => "restart required",
        18 => "drivers need to be reinstalled",
        19 => "registry configuration is incomplete or damaged",
        21 => "Windows is removing the device",
        22 => "device is disabled",
        24 => "device is not present or not working",
        28 => "drivers are not installed",
        31 => "device is not working properly",
        32 => "driver is disabled",
        37 => "driver failed to initialize",
        39 => "driver is corrupted or missing",
        43 => "Windows stopped the device because it reported a problem",
        _ => "device problem"
    };
}
