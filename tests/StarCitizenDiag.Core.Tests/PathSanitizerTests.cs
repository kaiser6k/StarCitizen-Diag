using StarCitizenDiag.Core;

namespace StarCitizenDiag.Core.Tests;

public class PathSanitizerTests
{
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Empty_paths_return_null(string? path)
        => Assert.Null(PathSanitizer.Sanitize(path));

    [Fact]
    public void Accepts_normal_windows_path()
        => Assert.Equal(@"C:\Program Files\Roberts Space Industries\StarCitizen\LIVE\Game.log",
            PathSanitizer.Sanitize(@"C:\Program Files\Roberts Space Industries\StarCitizen\LIVE\Game.log"));

    [Fact]
    public void Strips_surrounding_quotes()
        => Assert.Equal(@"D:\Games\StarCitizen\LIVE",
            PathSanitizer.Sanitize("\"D:\\Games\\StarCitizen\\LIVE\""));

    [Fact]
    public void Unescapes_json_double_backslashes()
        => Assert.Equal(@"E:\RSI\StarCitizen\PTU",
            PathSanitizer.Sanitize(@"E:\\RSI\\StarCitizen\\PTU"));

    [Fact]
    public void Normalizes_forward_slashes()
        => Assert.Equal(@"C:\Games\StarCitizen\LIVE",
            PathSanitizer.Sanitize("C:/Games/StarCitizen/LIVE"));

    [Fact]
    public void Drops_registry_display_icon_index()
        => Assert.Equal(@"C:\Program Files\Roberts Space Industries\RSI Launcher\RSI Launcher.exe",
            PathSanitizer.Sanitize(@"C:\Program Files\Roberts Space Industries\RSI Launcher\RSI Launcher.exe,0"));

    [Fact]
    public void Keeps_quoted_exe_and_drops_arguments()
        => Assert.Equal(@"C:\Games\StarCitizen\LIVE\Bin64\StarCitizen.exe",
            PathSanitizer.Sanitize("\"C:\\Games\\StarCitizen\\LIVE\\Bin64\\StarCitizen.exe\" -nooverlay"));

    [Theory]
    [InlineData(@"C:\Games\StarCitizen\LIVE\<bad>")]
    [InlineData(@"C:\Games\StarCitizen\LIVE|USER")]
    [InlineData(@"C:\Games\StarCitizen\LIVE\*")]
    [InlineData(@"C:\Games\StarCitizen\LIVE?")]
    [InlineData("C:\\Games\\\"StarCitizen")]
    public void Illegal_characters_return_null(string path)
        => Assert.Null(PathSanitizer.Sanitize(path));

    [Fact]
    public void Control_characters_return_null()
        => Assert.Null(PathSanitizer.Sanitize("C:\\Games\\StarCitizen\\\nLIVE"));

    [Theory]
    [InlineData(@"relative\StarCitizen\LIVE")]
    [InlineData(@"\\server\share\StarCitizen")]
    [InlineData("/usr/bin/game")]
    public void Non_drive_paths_return_null(string path)
        => Assert.Null(PathSanitizer.Sanitize(path));

    [Fact]
    public void Sanitize_never_throws_on_garbage()
    {
        var garbage = new string('x', 5000) + "<>|*?\"\0";
        var ex = Record.Exception(() => PathSanitizer.Sanitize(garbage));
        Assert.Null(ex);
        Assert.Null(PathSanitizer.Sanitize(garbage));
    }
}
