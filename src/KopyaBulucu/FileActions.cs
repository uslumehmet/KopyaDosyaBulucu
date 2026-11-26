using System.Diagnostics;
using Microsoft.VisualBasic.FileIO;

namespace KopyaBulucu;

/// <summary>Dosyalarla ilgili Windows işlemleri: Geri Dönüşüm Kutusu, Dosya Gezgini, açma.</summary>
internal static class FileActions
{
    /// <summary>
    /// Dosyayı kalıcı olarak silmez, Geri Dönüşüm Kutusu'na gönderir; yanlışlıkla silinen geri alınabilir.
    /// </summary>
    public static bool TrySendToRecycleBin(string path, out string? error)
    {
        try
        {
            FileSystem.DeleteFile(path, UIOption.OnlyErrorDialogs, RecycleOption.SendToRecycleBin, UICancelOption.ThrowException);
            error = null;
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or OperationCanceledException or System.Security.SecurityException)
        {
            error = ex.Message;
            return false;
        }
    }

    /// <summary>Dosya Gezgini'ni açar ve dosyayı seçili gösterir.</summary>
    public static void ShowInExplorer(string path) =>
        Process.Start(new ProcessStartInfo("explorer.exe", $"/select,\"{path}\"") { UseShellExecute = true });

    public static void Open(string path) =>
        Process.Start(new ProcessStartInfo(path) { UseShellExecute = true });
}
