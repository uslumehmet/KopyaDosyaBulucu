namespace KopyaBulucu.Core;

/// <summary>
/// İçeriği aynı olsa bile silinmemesi gereken dosyalar. Programlar, proje klasörleri ve sanal makineler
/// aynı içerikli dosyaları bilerek ayrı ayrı tutar; birini silmek o programı ya da projeyi bozar.
/// Örnek: bir sanal diskin boş parçaları birebir aynıdır ama her biri diskin ayrı bir bölümüdür.
/// </summary>
public static class ProtectedPaths
{
    /// <summary>Nerede olursa olsun içine girilmeyen klasörler (yazılım projeleri ve program verileri).</summary>
    public static readonly IReadOnlyList<string> ProgramFolderNames =
    [
        "node_modules", ".git", ".svn", ".hg", "bin", "obj", ".vs", ".vscode", ".idea",
        "__pycache__", ".venv", "venv", "site-packages", ".gradle", ".nuget", ".next", "AppData",
    ];

    /// <summary>Yalnızca sürücünün kökündeyken atlanan Windows klasörleri (ör. C:\Windows).</summary>
    public static readonly IReadOnlyList<string> SystemFolderNames =
    [
        "Windows", "Program Files", "Program Files (x86)", "ProgramData", "$Recycle.Bin",
        "System Volume Information", "Recovery",
    ];

    /// <summary>Sanal makine diskleri ve durum dosyaları.</summary>
    public static readonly IReadOnlyList<string> VirtualMachineExtensions =
    [
        ".vmdk", ".vhd", ".vhdx", ".avhd", ".avhdx", ".vdi", ".qcow2", ".hdd", ".vmem", ".vmsn", ".vmss", ".nvram",
    ];

    /// <param name="parentFolder">Klasörün içinde bulunduğu klasör (ör. <c>C:\</c>).</param>
    /// <param name="name">Klasörün adı (ör. <c>node_modules</c>).</param>
    public static bool IsSkippedFolder(ReadOnlySpan<char> parentFolder, ReadOnlySpan<char> name)
    {
        if (name.EndsWith(".vmwarevm", StringComparison.OrdinalIgnoreCase) || Contains(ProgramFolderNames, name))
        {
            return true;
        }

        return IsDriveRoot(parentFolder) && Contains(SystemFolderNames, name);
    }

    public static bool IsSkippedFile(ReadOnlySpan<char> fileName) =>
        Contains(VirtualMachineExtensions, Path.GetExtension(fileName));

    private static bool IsDriveRoot(ReadOnlySpan<char> folder)
    {
        var trimmed = folder.TrimEnd(['\\', '/']);
        return trimmed.Length == 2 && trimmed[1] == ':';
    }

    private static bool Contains(IReadOnlyList<string> list, ReadOnlySpan<char> value)
    {
        foreach (string item in list)
        {
            if (value.Equals(item, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }
}
