namespace StarCitizenDiag.App;

public static class WelcomeNoticeContent
{
    public const string ScanReads =
        "Game.log crash lines, RAM and Windows pagefile settings, drive type (SSD/HDD) and free space, graphics cards and driver versions, Windows and Visual C++ status, and Star Citizen USER folder location/size/keybind presence. Scanning changes nothing on your PC.";

    public const string FixChanges =
        "Clear Star Citizen shader cache, run Star Citizen's Easy Anti-Cheat repair tool, open RSI Launcher so you can click Verify, adjust or restore Windows pagefile size (requires Admin + restart), open official NVIDIA/AMD/Intel driver pages or run winget for official updaters/Visual C++, run Windows sfc/DISM repair (Admin), or back up custom keybinds to your Desktop and rename (never delete) your USER folder.";

    public const string NeverDoes =
        "Zero telemetry or uploads (100% offline except links you choose to open), never edits files during a scan, never silently installs drivers, never deletes your keybinds, and strips your Windows username and PC name (<user>, <pc>) from Discord reports and the optional Report Bug / Send Log preview. Nothing is ever sent automatically.";

    public const string Disclaimer =
        "Free, unofficial community troubleshooting tool — not affiliated with Cloud Imperium Games or Roberts Space Industries; provided as-is.";
}
