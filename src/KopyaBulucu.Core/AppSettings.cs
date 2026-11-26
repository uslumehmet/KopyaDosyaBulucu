using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace KopyaBulucu.Core;

/// <summary>Uygulama kapanıp açıldığında hatırlanan seçimler.</summary>
public sealed class AppSettings
{
    public const int MaxMinimumSizeKb = 1024 * 1024;

    public List<string> Folders { get; set; } = [];
    public bool IncludeSubfolders { get; set; } = true;
    public bool SkipHiddenAndSystem { get; set; } = true;

    /// <summary>Program, proje ve sanal makine dosyaları taranmaz; silinirlerse o program bozulur.</summary>
    public bool SkipProgramFiles { get; set; } = true;

    /// <summary>Bundan küçük dosyalar taranmaz (KB). 0 = boş olmayan her dosya.</summary>
    public int MinimumSizeKb { get; set; } = 1;

    public KeepRule KeepRule { get; set; } = KeepRule.Oldest;

    /// <summary>Arayüz dili; boşsa Windows'un diline göre seçilir.</summary>
    public AppLanguage? Language { get; set; }

    public ScanOptions ToScanOptions() => new()
    {
        Folders = Folders.ToList(),
        IncludeSubfolders = IncludeSubfolders,
        SkipHiddenAndSystem = SkipHiddenAndSystem,
        SkipProgramFiles = SkipProgramFiles,
        MinimumSize = Math.Max(1L, MinimumSizeKb * 1024L),
    };

    public void Normalize()
    {
        Folders = (Folders ?? [])
            .Where(f => !string.IsNullOrWhiteSpace(f))
            .Select(f => f.Trim())
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
        MinimumSizeKb = Math.Clamp(MinimumSizeKb, 0, MaxMinimumSizeKb);
        if (!Enum.IsDefined(KeepRule))
        {
            KeepRule = KeepRule.Oldest;
        }

        if (Language is { } language && !Enum.IsDefined(language))
        {
            Language = null;
        }
    }
}

/// <summary>Ayarları %APPDATA%\KopyaBulucu\settings.json dosyasında saklar.</summary>
public sealed class SettingsStore
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        Converters = { new JsonStringEnumConverter() },
    };

    private readonly string _path;

    public SettingsStore()
        : this(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "KopyaBulucu", "settings.json"))
    {
    }

    public SettingsStore(string path) => _path = path;

    /// <summary>Kayıtlı ayarları okur; dosya yoksa ya da bozuksa null döner.</summary>
    public AppSettings? Load()
    {
        try
        {
            if (!File.Exists(_path))
            {
                return null;
            }

            var settings = JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(_path), JsonOptions);
            settings?.Normalize();
            return settings;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException or NotSupportedException)
        {
            return null;
        }
    }

    /// <summary>Önce geçici dosyaya yazıp sonra taşır; yarım kalmış dosya oluşmaz.</summary>
    public void Save(AppSettings settings)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(_path)!);
            string tempPath = _path + ".tmp";
            File.WriteAllText(tempPath, JsonSerializer.Serialize(settings, JsonOptions));
            File.Move(tempPath, _path, overwrite: true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Kaydedilemezse yalnızca seçimler bir sonraki açılışa taşınmaz.
        }
    }
}
