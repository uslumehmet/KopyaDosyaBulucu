namespace KopyaBulucu.Core;

/// <summary>Otomatik seçimde her gruptan hangi kopyanın bırakılacağı.</summary>
public enum KeepRule
{
    /// <summary>İlk oluşturulan (genellikle asıl dosya). Windows kopyalarken oluşturma tarihini yeniler.</summary>
    Oldest,

    /// <summary>En son oluşturulan.</summary>
    Newest,

    /// <summary>Klasör yolu en kısa olan (ör. "Belgeler\rapor.pdf", "Belgeler\Yedek\Eski\rapor.pdf" yerine).</summary>
    ShortestPath,
}

public static class Selection
{
    /// <summary>Gruptan bırakılacak dosya.</summary>
    /// <remarks>
    /// Tarihler eşitse yolu kısa olan bırakılır: "rapor.pdf" ile "rapor - Kopya.pdf" arasında asıl dosya
    /// genellikle adı kısa olandır.
    /// </remarks>
    public static DuplicateFile Keeper(DuplicateGroup group, KeepRule rule)
    {
        var ordered = rule switch
        {
            KeepRule.Newest => group.Files.OrderByDescending(f => f.CreationTime),
            KeepRule.ShortestPath => group.Files.OrderBy(_ => 0),
            _ => group.Files.OrderBy(f => f.CreationTime),
        };
        return ordered
            .ThenBy(f => f.Path.Length)
            .ThenBy(f => f.Path, StringComparer.OrdinalIgnoreCase)
            .First();
    }

    /// <summary>Kural uygulanınca silinmek üzere seçilecek dosyalar (bırakılan hariç hepsi).</summary>
    public static IReadOnlyList<DuplicateFile> FilesToRemove(DuplicateGroup group, KeepRule rule)
    {
        var keeper = Keeper(group, rule);
        return group.Files.Where(f => !ReferenceEquals(f, keeper)).ToList();
    }

    /// <summary>Seçim bir grubun bütün kopyalarını içeriyorsa o grupları döner (silinirse dosya tamamen kaybolur).</summary>
    public static IReadOnlyList<DuplicateGroup> GroupsLosingAllCopies(IEnumerable<DuplicateGroup> groups, IReadOnlySet<string> selectedPaths) =>
        groups.Where(g => g.Files.All(f => selectedPaths.Contains(f.Path))).ToList();
}
