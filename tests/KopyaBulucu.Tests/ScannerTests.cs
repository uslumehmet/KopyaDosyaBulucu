using KopyaBulucu.Core;

namespace KopyaBulucu.Tests;

/// <summary>Her test kendi geçici klasöründe gerçek dosyalarla çalışır.</summary>
public sealed class ScannerTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "KopyaBulucuTests", Guid.NewGuid().ToString("N"));

    public ScannerTests() => Directory.CreateDirectory(_root);

    public void Dispose()
    {
        foreach (var file in Directory.EnumerateFiles(_root, "*", SearchOption.AllDirectories))
        {
            File.SetAttributes(file, FileAttributes.Normal);
        }

        Directory.Delete(_root, recursive: true);
    }

    private string Write(string relativePath, byte[] content)
    {
        string path = Path.Combine(_root, relativePath);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllBytes(path, content);
        return path;
    }

    private string Write(string relativePath, string content) => Write(relativePath, System.Text.Encoding.UTF8.GetBytes(content));

    private ScanResult Scan(bool subfolders = true, bool skipHidden = true, long minimumSize = 1, params string[] folders) =>
        DuplicateScanner.Scan(new ScanOptions
        {
            Folders = folders.Length == 0 ? [_root] : folders,
            IncludeSubfolders = subfolders,
            SkipHiddenAndSystem = skipHidden,
            MinimumSize = minimumSize,
        });

    private static byte[] Bytes(int length, byte seed)
    {
        var data = new byte[length];
        new Random(seed).NextBytes(data);
        return data;
    }

    [Fact]
    public void FindsIdenticalFiles_EvenWithDifferentNames()
    {
        Write("tatil.jpg", "aynı içerik");
        Write(@"Yedek\tatil (1).jpg", "aynı içerik");
        Write("baska.txt", "başka içerik");

        var result = Scan();

        var group = Assert.Single(result.Groups);
        Assert.Equal(2, group.Files.Count);
        Assert.Equal(3, result.FilesScanned);
        Assert.Equal(1, result.DuplicateCount);
    }

    [Fact]
    public void SameSizeButDifferentContent_IsNotADuplicate()
    {
        Write("a.txt", "abcd");
        Write("b.txt", "abce");

        Assert.Empty(Scan().Groups);
    }

    [Fact]
    public void LargeFiles_DifferingOnlyAfterFirst64Kb_AreNotDuplicates()
    {
        var first = Bytes(DuplicateScanner.PartialHashBytes + 5000, 1);
        var second = (byte[])first.Clone();
        second[^1] ^= 0xFF;
        Write("buyuk1.bin", first);
        Write("buyuk2.bin", second);
        Write("buyuk3.bin", first);

        var group = Assert.Single(Scan().Groups);

        Assert.Equal(2, group.Files.Count);
        Assert.DoesNotContain(group.Files, f => f.Name == "buyuk2.bin");
    }

    [Fact]
    public void Groups_AreOrderedByWastedSpace()
    {
        Write("kucuk1.txt", "x");
        Write("kucuk2.txt", "x");
        Write("buyuk1.bin", Bytes(5000, 2));
        Write("buyuk2.bin", Bytes(5000, 2));

        var result = Scan();

        Assert.Equal(2, result.Groups.Count);
        Assert.Equal(5000, result.Groups[0].Size);
        Assert.Equal(5001, result.TotalWastedBytes);
    }

    [Fact]
    public void EmptyFiles_AreIgnored()
    {
        Write("bos1.txt", []);
        Write("bos2.txt", []);

        Assert.Empty(Scan().Groups);
    }

    [Fact]
    public void MinimumSize_SkipsSmallFiles()
    {
        Write("a.txt", "kısa");
        Write("b.txt", "kısa");

        Assert.Empty(Scan(minimumSize: 1024).Groups);
    }

    [Fact]
    public void Subfolders_CanBeExcluded()
    {
        Write("a.txt", "aynı");
        Write(@"alt\b.txt", "aynı");

        Assert.Empty(Scan(subfolders: false).Groups);
        Assert.Single(Scan(subfolders: true).Groups);
    }

    [Fact]
    public void HiddenFiles_AreSkippedWhenRequested()
    {
        Write("a.txt", "aynı");
        string hidden = Write("b.txt", "aynı");
        File.SetAttributes(hidden, FileAttributes.Hidden);

        Assert.Empty(Scan(skipHidden: true).Groups);
        Assert.Single(Scan(skipHidden: false).Groups);
    }

    [Fact]
    public void NestedFolders_DoNotCountTheSameFileTwice()
    {
        Write(@"ust\alt\tek.txt", "tek dosya");

        var result = Scan(folders: [Path.Combine(_root, "ust"), Path.Combine(_root, "ust", "alt")]);

        Assert.Empty(result.Groups);
        Assert.Equal(1, result.FilesScanned);
    }

    [Fact]
    public void MissingFolder_IsIgnored()
    {
        var result = Scan(folders: Path.Combine(_root, "yok"));

        Assert.Empty(result.Groups);
        Assert.Equal(0, result.FilesScanned);
    }

    [Fact]
    public void Cancellation_StopsTheScan()
    {
        Write("a.txt", "aynı");
        Write("b.txt", "aynı");
        using var cancel = new CancellationTokenSource();
        cancel.Cancel();

        Assert.ThrowsAny<OperationCanceledException>(() =>
            DuplicateScanner.Scan(new ScanOptions { Folders = [_root] }, cancellationToken: cancel.Token));
    }

    [Fact]
    public void Progress_ReachesAllCandidates()
    {
        Write("a.txt", "aynı");
        Write("b.txt", "aynı");
        Write("c.txt", "farklı içerik");
        var reports = new List<ScanProgress>();

        DuplicateScanner.Scan(new ScanOptions { Folders = [_root] }, new SyncProgress(reports));

        var last = reports[^1];
        Assert.Equal(ScanStage.Comparing, last.Stage);
        Assert.Equal(2, last.FilesToCompare);
        Assert.Equal(2, last.FilesCompared);
    }

    /// <summary>Progress&lt;T&gt; raporları başka iş parçacığında iletir; testte hemen kaydedelim.</summary>
    private sealed class SyncProgress(List<ScanProgress> reports) : IProgress<ScanProgress>
    {
        public void Report(ScanProgress value) => reports.Add(value);
    }
}
