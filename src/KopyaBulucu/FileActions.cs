using System.Diagnostics;
using KopyaBulucu.Core;
using Microsoft.VisualBasic.FileIO;

namespace KopyaBulucu;

/// <summary>Dosyalarla ilgili Windows işlemleri: Geri Dönüşüm Kutusu, Dosya Gezgini, açma.</summary>
internal static class FileActions
{
    /// <summary>
    /// Dosyayı kalıcı olarak silmez, Geri Dönüşüm Kutusu'na gönderir; yanlışlıkla silinen geri alınabilir.
    /// Başarılıysa null, değilse hatanın açıklamasını döner.
    /// </summary>
    public static string? SendToRecycleBin(string path)
    {
        // USB bellek ve ağ sürücülerinde Geri Dönüşüm Kutusu yoktur; Windows dosyayı sormadan kalıcı siler.
        if (!HasRecycleBin(path))
        {
            return Lang.T(
                "Bu sürücüde Geri Dönüşüm Kutusu yok, kalıcı silinmemesi için dokunulmadı.",
                "This drive has no Recycle Bin, so the file was left alone instead of being deleted permanently.");
        }

        try
        {
            FileSystem.DeleteFile(path, UIOption.OnlyErrorDialogs, RecycleOption.SendToRecycleBin, UICancelOption.ThrowException);
            return null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or OperationCanceledException or System.Security.SecurityException)
        {
            return ex.Message;
        }
    }

    private static bool HasRecycleBin(string path)
    {
        try
        {
            string? root = Path.GetPathRoot(path);
            return root is { Length: > 0 } && !root.StartsWith(@"\\", StringComparison.Ordinal) && new DriveInfo(root).DriveType == DriveType.Fixed;
        }
        catch (ArgumentException)
        {
            return false;
        }
    }

    /// <summary>Dosya Gezgini'ni açar ve dosyayı seçili gösterir.</summary>
    public static void ShowInExplorer(string path) =>
        Process.Start(new ProcessStartInfo("explorer.exe", $"/select,\"{path}\"") { UseShellExecute = true });

    public static void Open(string path) =>
        Process.Start(new ProcessStartInfo(path) { UseShellExecute = true });
}
