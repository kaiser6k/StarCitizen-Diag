namespace StarCitizenDiag.Core;

/// <summary>
/// Builds the elevated PowerShell used to set or restore the Windows pagefile.
/// The script writes OK or the exact exception text to a result file so the UI
/// can show the real Windows error.
/// </summary>
public static class PagefileScriptBuilder
{
    public static string BuildSetCustomScript(string driveLetter, int initialMb, int maximumMb, string resultPath)
    {
        var letter = NormalizeDriveLetter(driveLetter);
        var result = EscapeSingleQuoted(resultPath);
        return
            "$ErrorActionPreference = 'Stop'\r\n" +
            "$resultPath = '" + result + "'\r\n" +
            "try {\r\n" +
            "  $cs = Get-WmiObject -Class Win32_ComputerSystem -EnableAllPrivileges\r\n" +
            "  $cs.AutomaticManagedPagefile = $false\r\n" +
            "  [void]$cs.Put()\r\n" +
            "  $target = '" + letter + ":\\pagefile.sys'\r\n" +
            "  $existing = @(Get-WmiObject -Class Win32_PageFileSetting)\r\n" +
            "  $match = $existing | Where-Object { $_.Name -ieq $target } | Select-Object -First 1\r\n" +
            "  if ($match) {\r\n" +
            "    $match.InitialSize = [uint32]" + initialMb + "\r\n" +
            "    $match.MaximumSize = [uint32]" + maximumMb + "\r\n" +
            "    [void]$match.Put()\r\n" +
            "  } else {\r\n" +
            "    $created = ([wmiclass]'Win32_PageFileSetting').CreateInstance()\r\n" +
            "    $created.Name = $target\r\n" +
            "    $created.InitialSize = [uint32]" + initialMb + "\r\n" +
            "    $created.MaximumSize = [uint32]" + maximumMb + "\r\n" +
            "    [void]$created.Put()\r\n" +
            "  }\r\n" +
            "  foreach ($pf in @(Get-WmiObject -Class Win32_PageFileSetting)) {\r\n" +
            "    if ($pf.Name -ine $target) { $pf.Delete() }\r\n" +
            "  }\r\n" +
            "  Set-Content -Path $resultPath -Value 'OK' -Encoding UTF8\r\n" +
            "  exit 0\r\n" +
            "} catch {\r\n" +
            "  $message = $_.Exception.Message\r\n" +
            "  if ([string]::IsNullOrWhiteSpace($message)) { $message = $_.ToString() }\r\n" +
            "  Set-Content -Path $resultPath -Value $message -Encoding UTF8\r\n" +
            "  exit 1\r\n" +
            "}\r\n";
    }

    public static string BuildRestoreAutomaticScript(string resultPath)
    {
        var result = EscapeSingleQuoted(resultPath);
        return
            "$ErrorActionPreference = 'Stop'\r\n" +
            "$resultPath = '" + result + "'\r\n" +
            "try {\r\n" +
            "  $cs = Get-WmiObject -Class Win32_ComputerSystem -EnableAllPrivileges\r\n" +
            "  $cs.AutomaticManagedPagefile = $true\r\n" +
            "  [void]$cs.Put()\r\n" +
            "  Set-Content -Path $resultPath -Value 'OK' -Encoding UTF8\r\n" +
            "  exit 0\r\n" +
            "} catch {\r\n" +
            "  $message = $_.Exception.Message\r\n" +
            "  if ([string]::IsNullOrWhiteSpace($message)) { $message = $_.ToString() }\r\n" +
            "  Set-Content -Path $resultPath -Value $message -Encoding UTF8\r\n" +
            "  exit 1\r\n" +
            "}\r\n";
    }

    public static string NormalizeDriveLetter(string? driveLetter)
    {
        var letter = (driveLetter ?? "").Trim().TrimEnd(':').ToUpperInvariant();
        if (letter.Length != 1 || letter[0] < 'A' || letter[0] > 'Z')
            throw new ArgumentException("Drive letter must be a single A-Z letter.", nameof(driveLetter));
        return letter;
    }

    private static string EscapeSingleQuoted(string value)
        => (value ?? "").Replace("'", "''");
}
