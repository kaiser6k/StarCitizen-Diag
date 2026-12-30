namespace StarCitizenDiag.App;

public static class HelpContent
{
    public const string Text =
@"Star Citizen Diagnostic & Fix Tool
How to Use & Safety

This window is a native Windows app. Double-click StarCitizen-Diag.exe.
You do not need to install .NET or PowerShell extras.

QUICK START
1. Unzip StarCitizen-Diag-Windows.zip somewhere easy, like your Desktop.
2. Double-click StarCitizen-Diag.exe.
3. Read the Welcome / Transparency notice, tick the understand box, then Continue.
   You can reopen that notice from How to Use & Safety.
4. Click Run Full Scan and wait until the cards fill in.
5. Read the traffic lights:
     Green  = Looks Good
     Yellow = Warning
     Red    = Issue Found
6. If a card shows a warning or issue, use the Fix button on that card.
   On the Crash Log card, click Auto-Fix Crash Issues, then Start Fix.
   On the Memory card, Set Recommended Pagefile uses your RAM and SSD free space.
7. Click Copy for Discord, then paste the report into Discord with Ctrl+V.
8. To check this .exe, click Verify on VirusTotal (SHA-256) in the top-right.
9. Optional: click Report Bug / Send Log to review a redacted report, then copy it,
   save it, or open GitHub Issues. Nothing is uploaded automatically.

SAFETY
- The scan only READS information. It does not change anything.
- Every fix asks Continue? before it does anything.
- Nothing is uploaded. This tool has no telemetry.
- Report Bug / Send Log is optional. It only shows a redacted preview. You choose
  whether to copy, save, or paste it on GitHub Issues or Discord.
- Scanning never changes your Star Citizen USER folder (keybinds / controls).
- Clear Shader Cache never touches the USER folder and keeps crash logs.
- Backup Keybinds & Reset USER Folder asks first, copies custom keybinds to
  your Desktop, then RENAMES USER to USER.backup-... instead of deleting it.
- Drivers are never installed unless you confirm. Official vendor pages open
  in your browser.
- Scanning does not need Administrator. Windows System Repair (sfc / DISM),
  Easy Anti-Cheat repair, and pagefile changes need Administrator.
- The Welcome notice appears at startup. Tick ""Don't show this notice next time""
  if you want to skip it later.

WHAT THE SCAN CHECKS
- Crash Log (Game.log): LIVE, PTU, EPTU, TECH-PREVIEW, HOTFIX, custom RSI
  library folders such as F:\RSI\StarCitizen\LIVE, and
  %LOCALAPPDATA%\Star Citizen\crashes. Use Browse Game.log... if needed.
  It explains out of memory, GPU/DXGI hang, access violation, Easy Anti-Cheat,
  shader/Vulkan/DirectX, corrupted .p4k, and fatal errors in plain English.
- Memory & Pagefile: total RAM and pagefile. Under 32 GB RAM, a 16-32 GB
  pagefile on an SSD is recommended.
- Storage & Free Space: SSD vs HDD (HDD is critical) and free space under 20 GB.
- Graphics & Drivers: every GPU, discrete vs integrated, driver age
  (over 90 days warning, over 120 days outdated), plus Device Manager errors.
- Windows & Visual C++: Windows version/build and the VC++ 2015-2022 x64 runtime.
- USER Folder & Keybinds: path, size in MB, and custom files in
  USER\Client\0\Controls\Mappings.

VIRUS CHECK
See HOW-TO-USE.txt next to the .exe, or the Virus Check section in README.md.
Use Verify on VirusTotal (SHA-256) in the top-right of the window, or run:
  Get-FileHash -Algorithm SHA256 .\StarCitizen-Diag.exe
Compare the hash with CHECKSUMS.txt.

SMARTSCREEN
Windows may show ""Windows protected your PC"" for a new unsigned community .exe.
That is normal. Checking the SHA-256 hash and the VirusTotal page proves your
file matches the published build.
";
}
