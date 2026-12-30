namespace StarCitizenDiag.Core;

/// <summary>
/// Picks shader cache folders under %LOCALAPPDATA%\Star Citizen.
/// Crash logs and anything named USER are never selected.
/// </summary>
public static class ShaderCacheSelector
{
    public static bool IsShaderCacheFolderName(string? name)
    {
        if (string.IsNullOrWhiteSpace(name))
            return false;
        if (name.Equals("USER", StringComparison.OrdinalIgnoreCase))
            return false;
        if (name.Equals("crashes", StringComparison.OrdinalIgnoreCase))
            return false;
        if (name.StartsWith("starcitizen", StringComparison.OrdinalIgnoreCase))
            return true;
        return name.Contains("shader", StringComparison.OrdinalIgnoreCase);
    }

    public static IReadOnlyList<string> SelectTargets(IEnumerable<string> folderNames)
        => folderNames.Where(IsShaderCacheFolderName).ToList();
}
