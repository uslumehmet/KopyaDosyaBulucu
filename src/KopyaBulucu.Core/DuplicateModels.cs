namespace KopyaBulucu.Core;

/// <summary>Kopyası bulunan tek bir dosya.</summary>
public sealed record DuplicateFile(string Path, long Size, DateTime CreationTime, DateTime LastWriteTime)
{
    public string Name => System.IO.Path.GetFileName(Path);

    public string Folder => System.IO.Path.GetDirectoryName(Path) ?? string.Empty;
}

/// <summary>İçeriği birebir aynı olan dosyalar.</summary>
public sealed class DuplicateGroup
{
    public DuplicateGroup(string hash, long size, IReadOnlyList<DuplicateFile> files)
    {
        Hash = hash;
        Size = size;
        Files = files;
    }

    /// <summary>İçeriğin SHA-256 parmak izi (onaltılık).</summary>
    public string Hash { get; }

    /// <summary>Tek bir kopyanın boyutu (bayt).</summary>
    public long Size { get; }

    public IReadOnlyList<DuplicateFile> Files { get; }

    /// <summary>Biri dışında hepsi silinirse kazanılacak yer.</summary>
    public long WastedBytes => Size * (Files.Count - 1);
}

/// <summary>Taramanın ayarları.</summary>
public sealed record ScanOptions
{
    public IReadOnlyList<string> Folders { get; init; } = [];
    public bool IncludeSubfolders { get; init; } = true;
    public bool SkipHiddenAndSystem { get; init; } = true;

    /// <summary>Program, proje ve sanal makine dosyaları atlanır (bkz. <see cref="ProtectedPaths"/>).</summary>
    public bool SkipProgramFiles { get; init; } = true;

    /// <summary>Bundan küçük dosyalar atlanır. Boş dosyalar her zaman atlanır.</summary>
    public long MinimumSize { get; init; } = 1;
}

public enum ScanStage
{
    /// <summary>Klasörlerdeki dosyalar listeleniyor.</summary>
    Listing,

    /// <summary>Aynı boyuttaki dosyaların içerikleri karşılaştırılıyor.</summary>
    Comparing,
}

/// <param name="FilesFound">Şimdiye kadar bulunan dosya sayısı.</param>
/// <param name="FilesCompared">Karşılaştırması biten dosya sayısı.</param>
/// <param name="FilesToCompare">Karşılaştırılacak toplam dosya (boyutu başka bir dosyayla aynı olanlar).</param>
public sealed record ScanProgress(ScanStage Stage, int FilesFound, int FilesCompared, int FilesToCompare);

public sealed class ScanResult
{
    public ScanResult(IReadOnlyList<DuplicateGroup> groups, int filesScanned, int filesSkipped)
    {
        Groups = groups;
        FilesScanned = filesScanned;
        FilesSkipped = filesSkipped;
    }

    /// <summary>En çok yer kaplayan grup en başta.</summary>
    public IReadOnlyList<DuplicateGroup> Groups { get; }

    public int FilesScanned { get; }

    /// <summary>Okunamadığı için atlanan dosyalar (izin yok, kullanımda vb.).</summary>
    public int FilesSkipped { get; }

    public long TotalWastedBytes => Groups.Sum(g => g.WastedBytes);

    public int DuplicateCount => Groups.Sum(g => g.Files.Count - 1);
}
