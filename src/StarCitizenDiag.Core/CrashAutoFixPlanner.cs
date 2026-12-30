namespace StarCitizenDiag.Core;

public sealed class CrashAutoFixPlan
{
    public bool ClearShaderCache { get; init; } = true;
    public bool RepairEasyAntiCheat { get; init; } = true;
    public bool WindowsSystemRepair { get; init; }
    public bool OpenRsiLauncherToVerify { get; init; } = true;
    public string Reason { get; init; } = "";
}

public static class CrashAutoFixPlanner
{
    public static CrashAutoFixPlan Plan(GameLogAnalysis? analysis)
    {
        var keys = analysis?.Findings.Select(f => f.Key).ToHashSet(StringComparer.OrdinalIgnoreCase)
                   ?? new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        var reason = keys.Count == 0
            ? "No specific crash cause was selected, so the usual safe crash fixes are pre-checked."
            : "Pre-checked from the crash log: " + string.Join(", ", analysis!.Findings.Select(f => f.Name)) + ".";

        // Shader cache, Easy Anti-Cheat repair, and RSI Verify stay on by default.
        // Windows System Repair stays optional and unchecked because it can take 10-30 minutes.
        return new CrashAutoFixPlan
        {
            ClearShaderCache = true,
            RepairEasyAntiCheat = true,
            WindowsSystemRepair = false,
            OpenRsiLauncherToVerify = true,
            Reason = reason
        };
    }
}
