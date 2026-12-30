using StarCitizenDiag.Core;

namespace StarCitizenDiag.Core.Tests;

public class PrivacyAndReportTests
{
    private static readonly PrivacyContext Privacy = new()
    {
        UserProfile = @"C:\Users\TestUser",
        UserName = "TestUser",
        ComputerName = "TEST-PC"
    };

    [Fact]
    public void Redacts_user_profile_path()
    {
        var text = PrivacyRedactor.Redact(@"Log at C:\Users\TestUser\AppData\Local\Star Citizen\crashes\game.log", Privacy);
        Assert.DoesNotContain("TestUser", text);
        Assert.Contains(@"C:\Users\<user>", text);
    }

    [Fact]
    public void Redacts_any_users_folder_name()
    {
        var text = PrivacyRedactor.Redact(@"D:\Users\OtherPerson\Documents\Game.log", Privacy);
        Assert.Contains(@"D:\Users\<user>\Documents\Game.log", text);
        Assert.DoesNotContain("OtherPerson", text);
    }

    [Fact]
    public void Redacts_username_and_pc_name_as_tokens()
    {
        var text = PrivacyRedactor.Redact("User TestUser on TEST-PC crashed", Privacy);
        Assert.Equal("User <user> on <pc> crashed", text);
    }

    [Fact]
    public void Computer_name_containing_username_is_replaced_whole()
    {
        var privacy = new PrivacyContext
        {
            UserName = "TestUser",
            ComputerName = "TestUser-PC",
            UserProfile = @"C:\Users\TestUser"
        };
        var text = PrivacyRedactor.Redact("Host TestUser-PC user TestUser", privacy);
        Assert.Contains("<pc>", text);
        Assert.DoesNotContain("TestUser-PC", text);
        Assert.Contains("<user>", text);
    }

    [Fact]
    public void Short_names_under_three_chars_are_not_replaced()
    {
        var privacy = new PrivacyContext { UserName = "Al", ComputerName = "PC" };
        var text = PrivacyRedactor.Redact("Al on PC", privacy);
        Assert.Equal("Al on PC", text);
    }

    [Fact]
    public void Discord_report_redacts_personal_info()
    {
        var scan = new ScanResult
        {
            Time = new DateTime(2026, 12, 30, 17, 45, 0),
            Windows = new WindowsInfo { Caption = "Microsoft Windows 11 Pro", DisplayVersion = "24H2", Build = "26100.1" },
            Memory = new MemoryInfo
            {
                TotalRamGB = 16,
                RamStatus = "Low",
                PagefileMode = "System managed (automatic)",
                PagefileStatus = "Small",
                PagefileTotalMB = 8192,
                Pagefiles = [new PagefileEntry { Name = @"C:\pagefile.sys", AllocatedMB = 8192 }]
            },
            Disk = new DiskInfo
            {
                DriveLetter = "C",
                MediaType = "SSD",
                BusType = "NVMe",
                MediaStatus = "OK",
                FreeGB = 40,
                SizeGB = 500,
                FreeStatus = "OK"
            },
            Gpus =
            [
                new GpuInfo
                {
                    Name = "NVIDIA GeForce RTX 4070",
                    Vendor = "NVIDIA",
                    Kind = "Discrete",
                    DriverVersion = "32.0.15.6094",
                    DriverDate = new DateTime(2026, 11, 1),
                    AgeDays = 59,
                    Status = "OK"
                }
            ],
            VcRedist = new VcRedistInfo { Installed = true, Version = "v14.40.33810.00", Status = "OK" },
            GameLog = new GameLogAnalysis
            {
                Found = true,
                Path = @"C:\Users\TestUser\AppData\Local\Star Citizen\crashes\game.log",
                LastWrite = new DateTime(2026, 12, 30, 16, 0, 0),
                Summary = "Detected: Out of system memory",
                Findings =
                [
                    new CrashFinding
                    {
                        Name = "Out of system memory",
                        Detail = "Star Citizen ran out of RAM (and pagefile)."
                    }
                ]
            },
            UserFolders =
            [
                new UserFolderInfo
                {
                    Channel = "LIVE",
                    Path = @"C:\Users\TestUser\Games\StarCitizen\LIVE\USER",
                    SizeMB = 12.5,
                    HasCustomKeybinds = true,
                    MappingFiles = ["layout_exported.xml"]
                }
            ]
        };

        var report = DiscordReportBuilder.Build(scan, Privacy);
        Assert.Contains("**Star Citizen Diagnostic Report**", report);
        Assert.Contains("tool v5.0", report);
        Assert.Contains("<user>", report);
        Assert.DoesNotContain("TestUser", report);
        Assert.DoesNotContain("TEST-PC", report);
        Assert.Contains("USER folder (LIVE)", report);
        Assert.Contains("custom keybind files: yes (1)", report);
        Assert.Contains("Visual C++ 2015-2022 x64", report);
    }
}
