# Star Citizen Diagnostic & Fix Tool

Native Windows desktop app (`StarCitizen-Diag.exe`) that checks why Star Citizen may be crashing and offers a few safe, confirmation-first fixes. Built for people sharing crash reports on Discord.

This is a **Windows `.exe`**, not a web app. Double-click it on Windows 10 or Windows 11. The published build is self-contained, so users do not need to install .NET.

## Download / run

1. Unzip `StarCitizen-Diag-Windows.zip`.
2. Read `HOW-TO-USE.txt`, including the virus-check section.
3. Double-click `StarCitizen-Diag.exe`.
4. Read the **Welcome / Transparency & Terms** notice, tick the understand box, then click **Continue**. You can verify the `.exe` on VirusTotal from that screen, and reopen the notice later from **How to Use & Safety**.
5. Click **Run Full Scan**.
6. Use the buttons on each card if something needs attention. On the Crash Log card, **Auto-Fix Crash Issues** walks through shader cache cleanup, Easy Anti-Cheat repair, optional Windows System Repair, and opening the RSI Launcher to Verify. On the Memory & Pagefile card, **Set Recommended Pagefile** uses your RAM and SSD free space.
7. Click **Copy for Discord** and paste the report.
8. Click **Verify on VirusTotal (SHA-256)** in the top-right to check the `.exe`.
9. Optional: click **Report Bug / Send Log** to review a redacted report, then copy it, save it, or open GitHub Issues. Nothing is uploaded automatically.

The zip contains:

- `StarCitizen-Diag.exe`
- `HOW-TO-USE.txt`
- `CHECKSUMS.txt`

## Safety

- Full Scan is read-only.
- A startup notice explains what the scan reads, what fixes can change, and what the tool never does.
- Every fix asks for confirmation first. **Start Fix** in the Auto-Fix window is that confirmation.
- No telemetry and no uploads. **Report Bug / Send Log** is optional and never sends anything by itself.
- Discord reports and bug reports redact the Windows username, home path, and PC name as `<user>` and `<pc>`.
- Shader cache cleanup keeps crash logs and never touches the USER folder.
- USER folder reset backs up custom keybinds, then **renames** `USER` to `USER.backup-YYYYMMDD-HHmmss`. It does not delete the folder.
- Graphics drivers are never installed unless the user confirms.

## What it checks

| Card | What it looks at |
| --- | --- |
| Crash Log (`Game.log`) | LIVE / PTU / EPTU / TECH-PREVIEW / HOTFIX, custom RSI library folders such as `F:\RSI\StarCitizen\LIVE`, and `%LOCALAPPDATA%\Star Citizen\crashes`. Explains OOM, GPU/DXGI hang or removed, access violation, Easy Anti-Cheat, shader/Vulkan/DirectX, corrupted `.p4k`, and fatal errors. |
| Memory & Pagefile | Total RAM and pagefile. Under 32 GB RAM, recommends a 16–32 GB SSD pagefile. |
| Storage & Free Space | SSD vs HDD (HDD is critical) and free space under 20 GB. |
| Graphics & Drivers | Every GPU, discrete vs integrated, driver age (>90 days warning, >120 days outdated), Device Manager errors. |
| Windows & Visual C++ | Windows version/build and VC++ 2015–2022 x64. |
| USER Folder & Keybinds | Path, size in MB, custom files in `USER\Client\0\Controls\Mappings`. Path sanitization skips malformed paths so one bad string never aborts the scan. |

## Virus check

`CHECKSUMS.txt` lists the real SHA-256 of the packaged `StarCitizen-Diag.exe` and the matching VirusTotal URL.

This local build:

- SHA-256: `fcf44d426aab1b054c1f4db9786c45563916ec3f98cc04f5ecaed62b0b2210cf`
- VirusTotal: https://www.virustotal.com/gui/file/fcf44d426aab1b054c1f4db9786c45563916ec3f98cc04f5ecaed62b0b2210cf

CI rebuilds will produce a new hash; always use the `CHECKSUMS.txt` that shipped with that zip.

Verify with PowerShell:

```powershell
Get-FileHash -Algorithm SHA256 .\StarCitizen-Diag.exe
```

Or use **Verify on VirusTotal (SHA-256)** in the app.

If VirusTotal says the item was not found, this exact build has not been uploaded yet. Upload `StarCitizen-Diag.exe` at [virustotal.com](https://www.virustotal.com) to create the public report. This README does not claim a detection count.

Windows SmartScreen may show **Windows protected your PC** for a new unsigned community `.exe`. Matching the SHA-256 in `CHECKSUMS.txt` and checking the VirusTotal page for that hash proves the file is the published build.

## Build from source

Requirements: .NET 8 SDK.

```bash
dotnet test tests/StarCitizenDiag.Core.Tests/StarCitizenDiag.Core.Tests.csproj -c Release
dotnet publish src/StarCitizenDiag.App/StarCitizenDiag.App.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -o publish/win-x64
```

The WPF project targets `net8.0-windows` with `EnableWindowsTargeting`, so it can be cross-compiled on Linux. Unit tests for `StarCitizenDiag.Core` run natively on Linux.

### Solution layout

- `src/StarCitizenDiag.Core` — crash log parser, path sanitizer, diagnostic rules, Discord report builder, redacted bug-report builder, PII redactor
- `src/StarCitizenDiag.App` — WPF UI and Windows scan/fix actions
- `tests/StarCitizenDiag.Core.Tests` — xUnit tests
- `.github/workflows/build.yml` — Windows CI: test, publish, checksums, zip. Pushing a `v*` tag, or running the workflow manually with a `v*` release tag, also creates a GitHub Release with `StarCitizen-Diag-Windows.zip`, `StarCitizen-Diag.exe`, `HOW-TO-USE.txt`, and `CHECKSUMS.txt`.

## Support

If this tool helped, you can optionally support development:

[![Buy Me a Coffee](https://cdn.buymeacoffee.com/buttons/v2/default-yellow.png)](https://buymeacoffee.com/y6qukvf)

Or open [buymeacoffee.com/y6qukvf](https://buymeacoffee.com/y6qukvf).

## License

Community diagnostic helper. Share the zip together with `HOW-TO-USE.txt` and `CHECKSUMS.txt`.
