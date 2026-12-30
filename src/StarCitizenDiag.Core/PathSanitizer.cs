using System.Text.RegularExpressions;

namespace StarCitizenDiag.Core;

/// <summary>
/// Turns a raw string from the registry, launcher settings/logs, or Game.log into a
/// safe Windows drive path, or returns null if it cannot be made safe.
/// Malformed paths never throw; callers can skip them and keep scanning.
/// </summary>
public static class PathSanitizer
{
    private static readonly Regex TrailingIconIndex = new(@"\,\s*-?\d+\s*$", RegexOptions.CultureInvariant);
    private static readonly Regex QuotedExe = new(
        @"^""?(?<p>[A-Za-z]:\\[^""]+?\.exe)""?(\s.*)?$",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
    private static readonly Regex DrivePath = new(@"^[A-Za-z]:\\", RegexOptions.CultureInvariant);

    public static string? Sanitize(string? path)
    {
        if (string.IsNullOrWhiteSpace(path))
            return null;

        try
        {
            var clean = path.Trim();
            clean = TrailingIconIndex.Replace(clean, "");
            clean = clean.Trim().Trim('"').Trim('\'').Trim();

            var quoted = QuotedExe.Match(clean);
            if (quoted.Success && Regex.IsMatch(clean, @"\.exe""?\s+\S", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant))
                clean = quoted.Groups["p"].Value;

            clean = clean.Replace('/', '\\');
            while (clean.Contains(@"\\", StringComparison.Ordinal))
                clean = clean.Replace(@"\\", @"\", StringComparison.Ordinal);

            clean = clean.Trim().Trim('"').Trim();
            clean = TrailingIconIndex.Replace(clean, "").Trim();

            if (!DrivePath.IsMatch(clean))
                return null;

            foreach (var ch in clean)
            {
                if (ch < 32)
                    return null;
                if (ch is '"' or '<' or '>' or '|' or '*' or '?')
                    return null;
            }

            var invalid = Path.GetInvalidPathChars();
            if (clean.IndexOfAny(invalid) >= 0)
                return null;

            return clean;
        }
        catch
        {
            return null;
        }
    }

    public static bool IsSafeDrivePath(string? path) => Sanitize(path) is not null;

    /// <summary>
    /// Windows drive paths go through Sanitize. Absolute local paths (used by unit tests on Linux)
    /// are accepted only when they contain no illegal path characters.
    /// </summary>
    public static string? SanitizeWindowsOrLocal(string? path)
    {
        var windows = Sanitize(path);
        if (windows is not null)
            return windows;
        if (string.IsNullOrWhiteSpace(path))
            return null;

        try
        {
            var clean = path.Trim().Trim('"').Trim();
            if (!Path.IsPathRooted(clean))
                return null;
            foreach (var ch in clean)
            {
                if (ch < 32)
                    return null;
                if (ch is '"' or '<' or '>' or '|' or '*' or '?')
                    return null;
            }
            if (clean.IndexOfAny(Path.GetInvalidPathChars()) >= 0)
                return null;
            return clean;
        }
        catch
        {
            return null;
        }
    }

    public static string CombineWindows(string left, string right)
    {
        if (left.Contains('\\') || (left.Length >= 2 && left[1] == ':'))
            return left.TrimEnd('\\', '/') + "\\" + right.TrimStart('\\', '/');
        return Path.Combine(left, right);
    }

    public static string? GetParentWindowsOrLocal(string path)
    {
        try
        {
            if (path.Contains('\\'))
            {
                var trimmed = path.TrimEnd('\\');
                var idx = trimmed.LastIndexOf('\\');
                return idx <= 2 ? trimmed[..Math.Max(idx, 0)] : trimmed[..idx];
            }
            return Path.GetDirectoryName(path);
        }
        catch
        {
            return null;
        }
    }

    public static string GetFileNameWindowsOrLocal(string path)
    {
        var trimmed = path.TrimEnd('\\', '/');
        var slash = Math.Max(trimmed.LastIndexOf('\\'), trimmed.LastIndexOf('/'));
        return slash >= 0 ? trimmed[(slash + 1)..] : trimmed;
    }
}
