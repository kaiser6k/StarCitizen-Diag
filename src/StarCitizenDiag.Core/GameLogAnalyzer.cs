using System.Text.RegularExpressions;

namespace StarCitizenDiag.Core;

public static class GameLogAnalyzer
{
    private static readonly Regex NoSummary = new(@":\s*NO\s*$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
    private static readonly Regex ExitLine = new(
        @"Fatal Error|Exception Code|ExitCode|exit code|Process exited abnormally|crash handler",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
    private static readonly Regex Fatalish = new(
        @"Fatal|Exception|crash|abnormally",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
    private static readonly Regex BenignAntiCheatNotice = new(
        @"Initialize Discipline Service|Login completed|Login status moved|BeginSession|EndSession|SetSalvageRepairAmmoCount_NoTarget|eCVS_WaitForAntiCheat",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    private sealed record Signature(
        string Key,
        string Name,
        string Pattern,
        FindingSeverity Severity,
        string Detail,
        string[] Fixes);

    private static readonly Signature[] Signatures =
    [
        new(
            "OOM",
            "Out of system memory",
            @"Is out of system memory:\s*YES|out of system memory|OutOfMemory|bad_alloc|Failed to allocate memory",
            FindingSeverity.Critical,
            "Star Citizen ran out of RAM (and pagefile). This is one of the most common crash causes, especially with 16 GB of RAM.",
            [
                "Set a Windows pagefile of 16-32 GB on an SSD (System Properties > Advanced > Performance Settings > Advanced > Virtual memory).",
                "Close browsers, Discord streaming, and other apps before launching.",
                "If you have 16 GB of RAM, upgrading to 32 GB helps a lot."
            ]),
        new(
            "GPU",
            "GPU crash / driver hang",
            @"Is GPU crash:\s*YES|DXGI_ERROR_DEVICE_HUNG|DXGI_ERROR_DEVICE_REMOVED|DXGI_ERROR_DEVICE_RESET|GPU crash message|device removed|GPU hang",
            FindingSeverity.Critical,
            "The graphics card or its driver stopped responding (GPU hang / device removed). Often caused by an unstable driver, overclock, overheating, or a corrupted shader cache.",
            [
                "Update (or clean reinstall) the GPU driver from the official NVIDIA / AMD / Intel page.",
                "Clear the Star Citizen shader cache (button in this tool).",
                "Remove any GPU overclock/undervolt and check GPU temperatures.",
                "Turn off overlays (Discord, GeForce Experience, MSI Afterburner/RTSS) while testing."
            ]),
        new(
            "AV",
            "Access violation crash",
            @"EXCEPTION_ACCESS_VIOLATION|EXCEPTION_IN_PAGE_ERROR|0xC0000005",
            FindingSeverity.High,
            "The game crashed with an access violation (it tried to read memory it should not). Causes vary: corrupted game files, bad shader cache, unstable RAM/XMP, overlays, or drivers.",
            [
                "Verify game files in the RSI Launcher (Settings > Verify).",
                "Clear the Star Citizen shader cache.",
                "Run the Windows system repair (sfc / DISM) from this tool.",
                "If it keeps happening, test RAM stability (XMP/EXPO can be unstable)."
            ]),
        new(
            "EAC",
            "Easy Anti-Cheat error",
            @"Untrusted system file|Easy Anti-Cheat.{0,80}(error|fail|violation|kick|timeout|cannot|corrupt|hash|blocked|untrusted|not installed)|EasyAntiCheat.{0,80}(error|fail|violation|kick|timeout|cannot|corrupt|hash|blocked|untrusted|not installed)|\bEAC\b.{0,80}(error|fail|violation|kick|disconnected|timeout|untrusted|forbidden)|AntiCheat.{0,80}(error|fail|violation|kick|untrusted|forbidden|client integrity)|Error Code:\s*(30005|10011|20006)|(30005|10011|20006).{0,40}(EAC|Easy Anti-Cheat|AntiCheat)",
            FindingSeverity.High,
            "Easy Anti-Cheat reported a problem (for example an untrusted or modified system file, or a failed anti-cheat start).",
            [
                "Restart the PC, then launch through the RSI Launcher normally.",
                "Repair Easy Anti-Cheat with the EasyAntiCheat setup/repair tool in the game folder (run as Administrator).",
                "Run the Windows system repair (sfc / DISM) if it mentions an untrusted system file.",
                "Close cheat/macro/overlay tools and unsigned driver utilities."
            ]),
        new(
            "SHADER",
            "Shader / Vulkan / DirectX error",
            @"(Vulkan|shader|D3D11|Direct3D|DXGI).*(error|fail|crash|invalid|corrupt)|(error|fail|crash|invalid|corrupt).*(Vulkan|shader|D3D11|Direct3D)",
            FindingSeverity.Medium,
            "A graphics/shader error was logged (Vulkan, shader compile, or DirectX 11). A stale or corrupted shader cache after a patch or driver update is a common cause.",
            [
                "Clear the Star Citizen shader cache (button in this tool), then launch and let shaders rebuild.",
                "Update the GPU driver from the official vendor page.",
                "Verify game files in the RSI Launcher."
            ]),
        new(
            "P4K",
            "Corrupted game files (.p4k)",
            @"\.p4k.*(corrupt|error|fail|invalid|missing|cannot|unable)|(corrupt|CRC|checksum).*\.p4k|Data\.p4k.*(error|fail)|[Pp]ak file.*(error|corrupt)",
            FindingSeverity.High,
            "The game could not read its data archive (Data.p4k) correctly. This usually means corrupted or incomplete game files, or a failing/full drive.",
            [
                "Verify game files in the RSI Launcher (Settings > Verify).",
                "Make sure the drive has at least 20 GB free.",
                "Check drive health if verification keeps failing."
            ])
    ];

    public static IReadOnlyList<string> ReadLinesShared(string path)
    {
        var lines = new List<string>();
        using var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
        using var sr = new StreamReader(fs);
        while (sr.ReadLine() is { } line)
            lines.Add(line);
        return lines;
    }

    public static GameLogAnalysis AnalyzeFile(string? path)
    {
        if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
        {
            return new GameLogAnalysis
            {
                Path = path,
                Found = false,
                Error = "Game.log not found."
            };
        }

        try
        {
            var lines = ReadLinesShared(path);
            var lastWrite = File.GetLastWriteTime(path);
            return AnalyzeLines(path, lines, lastWrite);
        }
        catch (Exception ex)
        {
            return new GameLogAnalysis
            {
                Path = path,
                Found = false,
                Error = "Could not read Game.log: " + ex.Message
            };
        }
    }

    public static GameLogAnalysis AnalyzeLines(string? path, IReadOnlyList<string> lines, DateTime? lastWrite = null)
    {
        var findings = new List<CrashFinding>();
        foreach (var sig in Signatures)
        {
            var regex = new Regex(sig.Pattern, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
            var hits = new List<string>();
            foreach (var line in lines)
            {
                if (!regex.IsMatch(line))
                    continue;
                // "Is out of system memory: NO" / "Is GPU crash: NO" are normal summary lines.
                if (NoSummary.IsMatch(line))
                    continue;
                // Normal Star Citizen [Notice] lines mention [AntiCheat]/[EAC] during init, login, and salvage.
                if (sig.Key == "EAC" && BenignAntiCheatNotice.IsMatch(line))
                    continue;
                hits.Add(line.Trim());
                if (hits.Count >= 5)
                    break;
            }

            if (hits.Count > 0)
            {
                findings.Add(new CrashFinding
                {
                    Key = sig.Key,
                    Name = sig.Name,
                    Severity = sig.Severity,
                    Detail = sig.Detail,
                    Fixes = sig.Fixes,
                    Samples = hits
                });
            }
        }

        var exitInfo = new List<string>();
        foreach (var line in lines)
        {
            if (ExitLine.IsMatch(line))
                exitInfo.Add(line.Trim());
        }
        if (exitInfo.Count > 8)
            exitInfo = exitInfo.Skip(exitInfo.Count - 8).ToList();

        if (findings.Count == 0 && exitInfo.Count > 0)
        {
            var fatal = exitInfo.Where(e => Fatalish.IsMatch(e)).ToList();
            if (fatal.Count > 0)
            {
                findings.Add(new CrashFinding
                {
                    Key = "FATAL",
                    Name = "Fatal error (cause not identified)",
                    Severity = FindingSeverity.Medium,
                    Detail = "The log contains a fatal error or crash line, but none of the common signatures matched.",
                    Fixes =
                    [
                        "Verify game files in the RSI Launcher.",
                        "Clear the Star Citizen shader cache.",
                        "Copy the Discord report and share it so someone can look at the exact lines."
                    ],
                    Samples = fatal
                });
            }
        }

        var summary = findings.Count == 0
            ? "No known crash signature found in this Game.log."
            : "Detected: " + string.Join("; ", findings.Select(f => f.Name));

        return new GameLogAnalysis
        {
            Path = path,
            Found = true,
            LineCount = lines.Count,
            LastWrite = lastWrite,
            Findings = findings,
            Summary = summary,
            ExitInfo = exitInfo
        };
    }
}
