using StarCitizenDiag.Core;

namespace StarCitizenDiag.Core.Tests;

public class UserFolderFinderTests
{
    [Fact]
    public void Malformed_root_does_not_abort_scan()
    {
        var temp = Path.Combine(Path.GetTempPath(), "sc-user-" + Guid.NewGuid().ToString("N"));
        var live = Path.Combine(temp, "StarCitizen", "LIVE");
        var user = Path.Combine(live, "USER");
        Directory.CreateDirectory(user);
        try
        {
            var found = UserFolderFinder.FindUserFolders(
                roots: [@"C:\bad|path\StarCitizen", Path.Combine(temp, "StarCitizen"), "not a path"],
                channels: [@"C:\oops<>\LIVE"],
                directoryExists: Directory.Exists,
                listChildDirectories: dir => Directory.EnumerateDirectories(dir));

            Assert.Contains(found, p => p.Replace('\\', Path.DirectorySeparatorChar).Contains("USER"));
        }
        finally
        {
            Directory.Delete(temp, recursive: true);
        }
    }

    [Fact]
    public void Inspect_reports_size_and_custom_keybinds()
    {
        var temp = Path.Combine(Path.GetTempPath(), "sc-inspect-" + Guid.NewGuid().ToString("N"));
        var user = Path.Combine(temp, "LIVE", "USER");
        var mappings = Path.Combine(user, "Client", "0", "Controls", "Mappings");
        Directory.CreateDirectory(mappings);
        File.WriteAllText(Path.Combine(mappings, "layout_exported.xml"), "<ActionMaps />");
        File.WriteAllBytes(Path.Combine(user, "attributes.xml"), new byte[256 * 1024]);
        try
        {
            var info = UserFolderFinder.Inspect(user);
            Assert.Equal("LIVE", info.Channel);
            Assert.True(info.HasCustomKeybinds);
            Assert.Contains("layout_exported.xml", info.MappingFiles);
            Assert.True(info.SizeMB > 0);
            Assert.True(info.MappingsExist);
        }
        finally
        {
            Directory.Delete(temp, recursive: true);
        }
    }

    [Fact]
    public void Inspect_illegal_path_returns_empty_without_throwing()
    {
        var info = UserFolderFinder.Inspect(@"C:\bad|USER");
        Assert.Equal("", info.Path);
        Assert.False(info.HasCustomKeybinds);
    }

    [Fact]
    public void AddRootFromPath_extracts_starcitizen_root_and_channel()
    {
        var roots = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var channels = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        UserFolderFinder.AddRootFromPath(@"D:\Games\Roberts Space Industries\StarCitizen\LIVE\Bin64\StarCitizen.exe", roots, channels);
        Assert.Contains(@"D:\Games\Roberts Space Industries\StarCitizen", roots);
        Assert.Contains(@"D:\Games\Roberts Space Industries\StarCitizen\LIVE", channels);
    }

    [Fact]
    public void AddRootFromPath_ignores_illegal_paths()
    {
        var roots = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var channels = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        UserFolderFinder.AddRootFromPath(@"D:\Games\<StarCitizen>\LIVE", roots, channels);
        Assert.Empty(roots);
        Assert.Empty(channels);
    }
}
