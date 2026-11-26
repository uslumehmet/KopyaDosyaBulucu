using KopyaBulucu.Core;

namespace KopyaBulucu.Tests;

/// <summary>Silinmemesi gereken dosyaları korumak ve silmeden önce son kez karşılaştırmak.</summary>
public sealed class SafetyTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "KopyaBulucuTests", Guid.NewGuid().ToString("N"));

    public SafetyTests() => Directory.CreateDirectory(_root);

    public void Dispose() => Directory.Delete(_root, recursive: true);

    private string Write(string relativePath, string content)
    {
        string path = Path.Combine(_root, relativePath);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, content);
        return path;
    }

    private ScanResult Scan(bool skipProgramFiles, string? folder = null) =>
        DuplicateScanner.Scan(new ScanOptions { Folders = [folder ?? _root], SkipProgramFiles = skipProgramFiles });

    [Theory]
    [InlineData("node_modules")]
    [InlineData(".git")]
    [InlineData("bin")]
    [InlineData("kali.vmwarevm")]
    public void ProgramFolders_AreSkipped(string folder)
    {
        Write(Path.Combine("proje", folder, "a.dll"), "aynı");
        Write(Path.Combine("proje", folder, "alt", "b.dll"), "aynı");

        Assert.Empty(Scan(skipProgramFiles: true).Groups);
        Assert.Single(Scan(skipProgramFiles: false).Groups);
    }

    [Fact]
    public void VirtualMachineDisks_AreSkipped()
    {
        Write(@"VM\disk-s007.vmdk", "boş parça");
        Write(@"VM\disk-s028.vmdk", "boş parça");

        Assert.Empty(Scan(skipProgramFiles: true).Groups);
        Assert.Single(Scan(skipProgramFiles: false).Groups);
    }

    [Fact]
    public void ChosenFolder_IsScannedEvenIfItsNameIsProtected()
    {
        Write(@"node_modules\a.txt", "aynı");
        Write(@"node_modules\b.txt", "aynı");

        Assert.Single(Scan(skipProgramFiles: true, folder: Path.Combine(_root, "node_modules")).Groups);
    }

    [Fact]
    public void SystemFolders_AreSkippedOnlyAtTheDriveRoot()
    {
        Assert.True(ProtectedPaths.IsSkippedFolder(@"C:\", "Windows"));
        Assert.True(ProtectedPaths.IsSkippedFolder(@"D:\", "Program Files"));
        Assert.False(ProtectedPaths.IsSkippedFolder(@"C:\Users\Ali\Desktop", "Windows"));
        Assert.True(ProtectedPaths.IsSkippedFolder(@"C:\Users\Ali", "AppData"));
        Assert.False(ProtectedPaths.IsSkippedFolder(@"C:\Users\Ali", "Fotoğraflar"));
    }

    [Fact]
    public void AreIdentical_ComparesEveryByte()
    {
        string a = Write("a.bin", new string('x', 3_000_000));
        string b = Write("b.bin", new string('x', 3_000_000));
        string c = Write("c.bin", new string('x', 2_999_999) + "y");
        string d = Write("d.bin", "kısa");

        Assert.True(FileComparer.AreIdentical(a, b));
        Assert.False(FileComparer.AreIdentical(a, c));
        Assert.False(FileComparer.AreIdentical(a, d));
        Assert.False(FileComparer.AreIdentical(a, Path.Combine(_root, "yok.bin")));
    }

    private static DuplicateGroup GroupOf(params string[] paths) =>
        new("H", new FileInfo(paths[0]).Length, paths.Select(p => new DuplicateFile(p, new FileInfo(p).Length, DateTime.Now, DateTime.Now)).ToList());

    private static HashSet<string> Marked(params string[] paths) => new(paths, StringComparer.OrdinalIgnoreCase);

    [Fact]
    public void Remove_SendsVerifiedCopiesAndKeepsTheRest()
    {
        string keep = Write("asil.txt", "içerik");
        string copy = Write("kopya.txt", "içerik");
        var recycled = new List<string>();

        var result = SafeRemover.Remove([GroupOf(keep, copy)], Marked(copy), p => { recycled.Add(p); return null; });

        Assert.Equal([copy], recycled);
        Assert.Single(result.Removed);
        Assert.Empty(result.Changed);
        Assert.False(result.Cancelled);
    }

    [Fact]
    public void Remove_SkipsFilesThatChangedAfterTheScan()
    {
        string keep = Write("asil.txt", "içerik");
        string copy = Write("kopya.txt", "içerik");
        var group = GroupOf(keep, copy);
        File.WriteAllText(copy, "değişti");

        var result = SafeRemover.Remove([group], Marked(copy), _ => throw new InvalidOperationException("silinmemeli"));

        Assert.Equal(copy, Assert.Single(result.Changed).Path);
        Assert.Empty(result.Removed);
    }

    [Fact]
    public void Remove_NeverDeletesTheLastCopy()
    {
        string a = Write("a.txt", "içerik");
        string b = Write("b.txt", "içerik");

        var allMarked = SafeRemover.Remove([GroupOf(a, b)], Marked(a, b), _ => throw new InvalidOperationException("silinmemeli"));
        Assert.Equal(2, allMarked.Changed.Count);

        // Kalacak kopya taramadan sonra silinmişse işaretli olan da silinmez.
        var group = GroupOf(a, b);
        File.Delete(a);
        var keeperGone = SafeRemover.Remove([group], Marked(b), _ => throw new InvalidOperationException("silinmemeli"));
        Assert.Single(keeperGone.Changed);
    }

    [Fact]
    public void Remove_ReportsFailures()
    {
        string a = Write("a.txt", "içerik");
        string b = Write("b.txt", "içerik");

        var result = SafeRemover.Remove([GroupOf(a, b)], Marked(b), _ => "kullanımda");

        Assert.Equal("kullanımda", Assert.Single(result.Failed).Error);
    }

    [Fact]
    public void Remove_StopsWhenCancelled()
    {
        string a = Write("a.txt", "içerik");
        string b = Write("b.txt", "içerik");
        using var cancel = new CancellationTokenSource();
        cancel.Cancel();

        var result = SafeRemover.Remove([GroupOf(a, b)], Marked(b), _ => null, cancellationToken: cancel.Token);

        Assert.True(result.Cancelled);
        Assert.Empty(result.Removed);
    }
}
