using System.Text.RegularExpressions;

namespace StarCitizenDiag.Core;

/// <summary>
/// Removes the Windows username, profile path and computer name from text
/// so the Discord report does not leak personal info.
/// </summary>
public static class PrivacyRedactor
{
    public static string Redact(string? text, PrivacyContext context)
    {
        if (string.IsNullOrEmpty(text))
            return text ?? "";

        var output = text;

        if (!string.IsNullOrEmpty(context.UserProfile))
        {
            output = Regex.Replace(
                output,
                Regex.Escape(context.UserProfile),
                @"C:\Users\<user>",
                RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        }

        output = Regex.Replace(
            output,
            @"([A-Za-z]:\\Users\\)[^\\\s]+",
            "${1}<user>",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        // Computer name first, so a PC name that contains the username is replaced whole.
        if (!string.IsNullOrEmpty(context.ComputerName) && context.ComputerName.Length >= 3)
        {
            output = Regex.Replace(
                output,
                @"(?<![A-Za-z0-9])" + Regex.Escape(context.ComputerName) + @"(?![A-Za-z0-9])",
                "<pc>",
                RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        }

        if (!string.IsNullOrEmpty(context.UserName) && context.UserName.Length >= 3)
        {
            output = Regex.Replace(
                output,
                @"(?<![A-Za-z0-9])" + Regex.Escape(context.UserName) + @"(?![A-Za-z0-9])",
                "<user>",
                RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        }

        return output;
    }
}
