using System.IO.Enumeration;
using System.Security.Cryptography;

namespace KopyaBulucu.Core;

/// <summary>
/// İçeriği birebir aynı dosyaları bulur. Üç adımda ilerler; her adım bir öncekinden
/// geçenleri inceler, böylece diskten gereksiz okuma yapılmaz:
/// <list type="number">
/// <item>Boyut: boyutu farklı iki dosya kopya olamaz. (Hiç okuma yok.)</item>
/// <item>İlk 64 KB'ın parmak izi: çoğu farklı dosya burada elenir.</item>
/// <item>Tüm dosyanın SHA-256 parmak izi: aynıysa içerik birebir aynıdır.</item>
/// </list>
/// </summary>
public static class DuplicateScanner
{
    public const int PartialHashBytes = 64 * 1024;
    private const int BufferSize = 1024 * 1024;
    private const int ReportEvery = 200;

    public static ScanResult Scan(ScanOptions options, IProgress<ScanProgress>? progress = null, CancellationToken cancellationToken = default)
    {
        int skipped = 0;
        var files = ListFiles(options, progress, cancellationToken);

        // 1. adım: aynı boyutta en az iki dosya olanlar aday.
        var sizeGroups = files
            .GroupBy(f => f.Size)
            .Where(g => g.Count() > 1)
            .ToList();
        int toCompare = sizeGroups.Sum(g => g.Count());
        int compared = 0;
        progress?.Report(new ScanProgress(ScanStage.Comparing, files.Count, 0, toCompare));

        void Done(int count)
        {
            compared += count;
            progress?.Report(new ScanProgress(ScanStage.Comparing, files.Count, compared, toCompare));
        }

        var groups = new List<DuplicateGroup>();
        foreach (var sizeGroup in sizeGroups)
        {
            long size = sizeGroup.Key;
            IEnumerable<List<DuplicateFile>> candidates = [sizeGroup.ToList()];

            // 2. adım: büyük dosyalarda önce yalnızca baştaki 64 KB karşılaştırılır.
            if (size > PartialHashBytes)
            {
                var partial = HashAll(sizeGroup, PartialHashBytes, ref skipped, cancellationToken);
                Done(partial.Eliminated);
                candidates = partial.Groups;
            }

            // 3. adım: kalan adayların tamamı okunur.
            foreach (var candidate in candidates)
            {
                var full = HashAll(candidate, long.MaxValue, ref skipped, cancellationToken);
                Done(candidate.Count);
                foreach (var (hash, same) in full.Pairs)
                {
                    groups.Add(new DuplicateGroup(hash, size, same.OrderBy(f => f.Path, StringComparer.OrdinalIgnoreCase).ToList()));
                }
            }
        }

        var ordered = groups
            .OrderByDescending(g => g.WastedBytes)
            .ThenBy(g => g.Files[0].Path, StringComparer.OrdinalIgnoreCase)
            .ToList();
        return new ScanResult(ordered, files.Count, skipped);
    }

    private static List<DuplicateFile> ListFiles(ScanOptions options, IProgress<ScanProgress>? progress, CancellationToken cancellationToken)
    {
        var skip = FileAttributes.ReparsePoint | FileAttributes.Offline;
        if (options.SkipHiddenAndSystem)
        {
            skip |= FileAttributes.Hidden | FileAttributes.System;
        }

        var enumeration = new EnumerationOptions
        {
            RecurseSubdirectories = options.IncludeSubfolders,
            IgnoreInaccessible = true,
            AttributesToSkip = skip,
        };

        long minimum = Math.Max(1, options.MinimumSize);
        bool protect = options.SkipProgramFiles;
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var files = new List<DuplicateFile>();

        foreach (string folder in options.Folders)
        {
            if (!Directory.Exists(folder))
            {
                continue;
            }

            var entries = new FileSystemEnumerable<DuplicateFile>(
                Path.GetFullPath(folder),
                (ref FileSystemEntry e) => new DuplicateFile(e.ToFullPath(), e.Length, e.CreationTimeUtc.LocalDateTime, e.LastWriteTimeUtc.LocalDateTime),
                enumeration)
            {
                ShouldIncludePredicate = (ref FileSystemEntry e) => !e.IsDirectory && !(protect && ProtectedPaths.IsSkippedFile(e.FileName)),
                ShouldRecursePredicate = (ref FileSystemEntry e) => !(protect && ProtectedPaths.IsSkippedFolder(e.Directory, e.FileName)),
            };

            foreach (var file in entries)
            {
                cancellationToken.ThrowIfCancellationRequested();

                // İç içe klasörler seçildiyse (C:\A ve C:\A\B) aynı dosya iki kez sayılmasın.
                if (!seen.Add(file.Path))
                {
                    continue;
                }

                if (file.Size >= minimum)
                {
                    files.Add(file);
                }

                if (seen.Count % ReportEvery == 0)
                {
                    progress?.Report(new ScanProgress(ScanStage.Listing, seen.Count, 0, 0));
                }
            }
        }

        progress?.Report(new ScanProgress(ScanStage.Listing, seen.Count, 0, 0));
        return files;
    }

    private sealed record HashRound(List<List<DuplicateFile>> Groups, List<(string Hash, List<DuplicateFile> Files)> Pairs, int Eliminated);

    /// <summary>Dosyaların ilk <paramref name="maxBytes"/> baytının parmak izini alır ve aynı olanları gruplar.</summary>
    private static HashRound HashAll(IEnumerable<DuplicateFile> files, long maxBytes, ref int skipped, CancellationToken cancellationToken)
    {
        var byHash = new Dictionary<string, List<DuplicateFile>>(StringComparer.Ordinal);
        int total = 0;
        foreach (var file in files)
        {
            total++;
            cancellationToken.ThrowIfCancellationRequested();
            string? hash = TryHash(file.Path, maxBytes, cancellationToken);
            if (hash is null)
            {
                skipped++;
                continue;
            }

            if (!byHash.TryGetValue(hash, out var list))
            {
                byHash[hash] = list = [];
            }

            list.Add(file);
        }

        var pairs = byHash.Where(p => p.Value.Count > 1).Select(p => (p.Key, p.Value)).ToList();
        int kept = pairs.Sum(p => p.Value.Count);
        return new HashRound(pairs.Select(p => p.Value).ToList(), pairs, total - kept);
    }

    /// <summary>Dosyanın baştan <paramref name="maxBytes"/> baytının SHA-256'sı; okunamazsa null.</summary>
    public static string? TryHash(string path, long maxBytes, CancellationToken cancellationToken = default)
    {
        try
        {
            using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete, BufferSize, FileOptions.SequentialScan);
            using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
            var buffer = new byte[(int)Math.Min(BufferSize, Math.Max(1, maxBytes))];
            long remaining = maxBytes;
            while (remaining > 0)
            {
                cancellationToken.ThrowIfCancellationRequested();
                int read = stream.Read(buffer, 0, (int)Math.Min(buffer.Length, remaining));
                if (read == 0)
                {
                    break;
                }

                hash.AppendData(buffer, 0, read);
                remaining -= read;
            }

            return Convert.ToHexString(hash.GetHashAndReset());
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }
}
