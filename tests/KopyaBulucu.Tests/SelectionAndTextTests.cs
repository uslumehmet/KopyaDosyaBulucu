using KopyaBulucu.Core;

namespace KopyaBulucu.Tests;

public class SelectionTests
{
    private static readonly DuplicateGroup Group = new("HASH", 100,
    [
        new DuplicateFile(@"C:\Belgeler\Yedek\Eski\rapor.pdf", 100, new DateTime(2026, 3, 1), new DateTime(2026, 1, 1)),
        new DuplicateFile(@"C:\Belgeler\rapor.pdf", 100, new DateTime(2026, 1, 1), new DateTime(2026, 1, 1)),
        new DuplicateFile(@"C:\Indirilenler\rapor (1).pdf", 100, new DateTime(2026, 6, 1), new DateTime(2026, 1, 1)),
    ]);

    [Theory]
    [InlineData(KeepRule.Oldest, @"C:\Belgeler\rapor.pdf")]
    [InlineData(KeepRule.Newest, @"C:\Indirilenler\rapor (1).pdf")]
    [InlineData(KeepRule.ShortestPath, @"C:\Belgeler\rapor.pdf")]
    public void Keeper_FollowsRule(KeepRule rule, string expected)
    {
        Assert.Equal(expected, Selection.Keeper(Group, rule).Path);
    }

    [Fact]
    public void Keeper_SameDates_PrefersShorterPath()
    {
        var date = new DateTime(2026, 1, 1);
        var group = new DuplicateGroup("H", 10,
        [
            new DuplicateFile(@"C:\Belgeler\rapor - Kopya.pdf", 10, date, date),
            new DuplicateFile(@"C:\Belgeler\rapor.pdf", 10, date, date),
        ]);

        Assert.Equal(@"C:\Belgeler\rapor.pdf", Selection.Keeper(group, KeepRule.Oldest).Path);
        Assert.Equal(@"C:\Belgeler\rapor.pdf", Selection.Keeper(group, KeepRule.Newest).Path);
    }

    [Fact]
    public void DisplayFolder_IsRelativeToScannedRoot()
    {
        string[] roots = [@"C:\Users\Ali\Desktop\Arşiv", @"D:\Yedek"];

        Assert.Equal(@"Arşiv\Fotoğraflar\Eski", PathDisplay.Folder(@"C:\Users\Ali\Desktop\Arşiv\Fotoğraflar\Eski", roots));
        Assert.Equal("Arşiv", PathDisplay.Folder(@"C:\Users\Ali\Desktop\Arşiv", roots));
        Assert.Equal(@"Yedek\2025", PathDisplay.Folder(@"D:\Yedek\2025", roots));
        Assert.Equal(@"E:\Başka", PathDisplay.Folder(@"E:\Başka", roots));
    }

    [Fact]
    public void DisplayFolder_PrefersTheDeepestMatchingRoot()
    {
        string[] roots = [@"C:\A", @"C:\A\B"];

        Assert.Equal(@"B\C", PathDisplay.Folder(@"C:\A\B\C", roots));
    }

    [Fact]
    public void DisplayFolder_DoesNotMatchPartialFolderNames()
    {
        Assert.Equal(@"C:\Arşiv2\x", PathDisplay.Folder(@"C:\Arşiv2\x", [@"C:\Arşiv"]));
    }

    [Fact]
    public void FilesToRemove_LeavesExactlyOneCopy()
    {
        var remove = Selection.FilesToRemove(Group, KeepRule.Oldest);

        Assert.Equal(2, remove.Count);
        Assert.DoesNotContain(remove, f => f.Path == @"C:\Belgeler\rapor.pdf");
    }

    [Fact]
    public void GroupsLosingAllCopies_DetectsFullySelectedGroup()
    {
        var all = Group.Files.Select(f => f.Path).ToHashSet();
        var allButOne = Group.Files.Skip(1).Select(f => f.Path).ToHashSet();

        Assert.Single(Selection.GroupsLosingAllCopies([Group], all));
        Assert.Empty(Selection.GroupsLosingAllCopies([Group], allButOne));
    }

    [Fact]
    public void WastedBytes_CountsAllButOneCopy()
    {
        Assert.Equal(200, Group.WastedBytes);
    }
}

public class SizeTextTests
{
    [Theory]
    [InlineData(0, "0 B")]
    [InlineData(512, "512 B")]
    [InlineData(1536, "1,5 KB")]
    [InlineData(1048576, "1 MB")]
    [InlineData(157286400, "150 MB")]
    [InlineData(3221225472, "3 GB")]
    public void Format_Turkish(long bytes, string expected)
    {
        Assert.Equal(expected, SizeText.Format(bytes));
    }

    [Fact]
    public void Format_English_UsesDot()
    {
        using var _ = Lang.Use(AppLanguage.English);

        Assert.Equal("1.5 KB", SizeText.Format(1536));
        Assert.Equal("12,345", SizeText.Count(12345));
    }

    [Fact]
    public void Count_Turkish_UsesDot()
    {
        Assert.Equal("12.345", SizeText.Count(12345));
    }
}

public sealed class SettingsTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "KopyaBulucuTests", Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_folder))
        {
            Directory.Delete(_folder, recursive: true);
        }
    }

    [Fact]
    public void SaveAndLoad_RoundTrips()
    {
        var store = new SettingsStore(Path.Combine(_folder, "settings.json"));
        store.Save(new AppSettings
        {
            Folders = [@"C:\Fotoğraflar", @"D:\Yedek"],
            IncludeSubfolders = false,
            MinimumSizeKb = 100,
            KeepRule = KeepRule.ShortestPath,
            Language = AppLanguage.English,
        });

        var loaded = store.Load();

        Assert.NotNull(loaded);
        Assert.Equal([@"C:\Fotoğraflar", @"D:\Yedek"], loaded.Folders);
        Assert.False(loaded.IncludeSubfolders);
        Assert.Equal(100, loaded.MinimumSizeKb);
        Assert.Equal(KeepRule.ShortestPath, loaded.KeepRule);
        Assert.Equal(AppLanguage.English, loaded.Language);
    }

    [Fact]
    public void Load_CorruptFile_ReturnsNull()
    {
        Directory.CreateDirectory(_folder);
        string path = Path.Combine(_folder, "settings.json");
        File.WriteAllText(path, "{ bozuk");

        Assert.Null(new SettingsStore(path).Load());
    }

    [Fact]
    public void Normalize_RemovesDuplicateAndEmptyFolders()
    {
        var settings = new AppSettings { Folders = [@"C:\A", "  ", @"c:\a", @"C:\B"], MinimumSizeKb = -5 };

        settings.Normalize();

        Assert.Equal([@"C:\A", @"C:\B"], settings.Folders);
        Assert.Equal(0, settings.MinimumSizeKb);
    }

    [Fact]
    public void ToScanOptions_ConvertsKilobytes()
    {
        Assert.Equal(1, new AppSettings { MinimumSizeKb = 0 }.ToScanOptions().MinimumSize);
        Assert.Equal(2048, new AppSettings { MinimumSizeKb = 2 }.ToScanOptions().MinimumSize);
    }
}
