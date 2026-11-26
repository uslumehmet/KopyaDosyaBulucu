namespace KopyaBulucu.Core;

/// <summary>Sonuç listesinde klasör yolunu kısa göstermek için.</summary>
public static class PathDisplay
{
    /// <summary>
    /// Klasörü, içinde bulunduğu taranan klasöre göre yazar:
    /// <c>C:\Users\Ali\Desktop\Arşiv\Fotoğraflar</c> → <c>Arşiv\Fotoğraflar</c>.
    /// Uzun yolların başı hep aynı olduğundan, aradaki farkı görmek böylece kolaylaşır.
    /// </summary>
    public static string Folder(string folder, IEnumerable<string> scannedRoots)
    {
        string? root = scannedRoots
            .Select(r => r.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar))
            .Where(r => r.Length > 0 && IsSameOrInside(folder, r))
            .OrderByDescending(r => r.Length)
            .FirstOrDefault();
        if (root is null)
        {
            return folder;
        }

        string name = Path.GetFileName(root);
        if (name.Length == 0)
        {
            name = root; // Sürücünün kendisi (ör. "D:") taranıyorsa.
        }

        string relative = Path.GetRelativePath(root, folder);
        return relative == "." ? name : Path.Combine(name, relative);
    }

    private static bool IsSameOrInside(string folder, string root) =>
        folder.Equals(root, StringComparison.OrdinalIgnoreCase)
        || folder.StartsWith(root + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase);
}
