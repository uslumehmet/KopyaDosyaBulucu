namespace KopyaBulucu.Core;

/// <summary>Silme işleminin sonucu.</summary>
/// <param name="Removed">Geri Dönüşüm Kutusu'na gönderilenler.</param>
/// <param name="Changed">Taramadan sonra değiştiği (artık kalan kopyayla aynı olmadığı) için dokunulmayanlar.</param>
/// <param name="Failed">Gönderilemeyenler ve nedeni.</param>
/// <param name="Cancelled">Kullanıcı yarıda durdurduysa.</param>
public sealed record RemovalResult(
    IReadOnlyList<DuplicateFile> Removed,
    IReadOnlyList<DuplicateFile> Changed,
    IReadOnlyList<(DuplicateFile File, string Error)> Failed,
    bool Cancelled);

/// <summary>
/// İşaretli kopyaları silmeden hemen önce, gruptaki kalacak dosyayla bayt bayt yeniden karşılaştırır.
/// Tarama ile silme arasında dosya değiştiyse ya da kalacak kopya ortadan kalktıysa silmez.
/// </summary>
public static class SafeRemover
{
    /// <param name="sendToRecycleBin">Dosyayı Geri Dönüşüm Kutusu'na gönderir; başarılıysa null, değilse hata metni döner.</param>
    /// <param name="progress">İşlenen dosya sayısı.</param>
    public static RemovalResult Remove(
        IEnumerable<DuplicateGroup> groups,
        IReadOnlySet<string> markedPaths,
        Func<string, string?> sendToRecycleBin,
        IProgress<int>? progress = null,
        CancellationToken cancellationToken = default)
    {
        var removed = new List<DuplicateFile>();
        var changed = new List<DuplicateFile>();
        var failed = new List<(DuplicateFile, string)>();
        int done = 0;

        try
        {
            foreach (var group in groups)
            {
                var marked = group.Files.Where(f => markedPaths.Contains(f.Path)).ToList();
                if (marked.Count == 0)
                {
                    continue;
                }

                var reference = group.Files.FirstOrDefault(f => !markedPaths.Contains(f.Path) && File.Exists(f.Path));
                foreach (var file in marked)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    if (reference is null)
                    {
                        // Kalacak kopya yok: silinirse dosyanın hiçbir kopyası kalmaz.
                        changed.Add(file);
                    }
                    else if (!FileComparer.AreIdentical(file.Path, reference.Path, cancellationToken))
                    {
                        changed.Add(file);
                    }
                    else if (sendToRecycleBin(file.Path) is { } error)
                    {
                        failed.Add((file, error));
                    }
                    else
                    {
                        removed.Add(file);
                    }

                    progress?.Report(++done);
                }
            }
        }
        catch (OperationCanceledException)
        {
            return new RemovalResult(removed, changed, failed, Cancelled: true);
        }

        return new RemovalResult(removed, changed, failed, Cancelled: false);
    }
}

public static class FileComparer
{
    private const int BufferSize = 1024 * 1024;

    /// <summary>İki dosyanın içeriği bayt bayt aynıysa true. Biri okunamazsa false.</summary>
    public static bool AreIdentical(string first, string second, CancellationToken cancellationToken = default)
    {
        try
        {
            using var a = Open(first);
            using var b = Open(second);
            if (a.Length != b.Length)
            {
                return false;
            }

            var bufferA = new byte[BufferSize];
            var bufferB = new byte[BufferSize];
            while (true)
            {
                cancellationToken.ThrowIfCancellationRequested();
                int readA = a.ReadAtLeast(bufferA, bufferA.Length, throwOnEndOfStream: false);
                int readB = b.ReadAtLeast(bufferB, bufferB.Length, throwOnEndOfStream: false);
                if (readA != readB || !bufferA.AsSpan(0, readA).SequenceEqual(bufferB.AsSpan(0, readB)))
                {
                    return false;
                }

                if (readA == 0)
                {
                    return true;
                }
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    private static FileStream Open(string path) =>
        new(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete, 1, FileOptions.SequentialScan);
}
