# Kopya Dosya Bulucu

**Türkçe** | [English](README.en.md)

Bilgisayarınızdaki içeriği birebir aynı dosyaları (kopyaları) bulan ve gereksiz yer kaplayanları güvenle silmenizi sağlayan küçük bir Windows uygulaması. Dosyaların adı farklı olsa bile içerikleri aynıysa bulur.

**[KopyaBulucu.exe'yi indir](https://github.com/uslumehmet/KopyaBulucu/releases/latest/download/KopyaBulucu.exe)** · Windows 10 / 11 · Kurulum gerekmez

![Ekran görüntüsü](docs/ekran-goruntusu.png)

## Neler yapabiliyor?

- Bir ya da birden fazla klasörü (alt klasörleriyle birlikte) tarar; klasörleri pencereye sürükleyip bırakabilirsiniz
- Adı farklı olsa bile içeriği birebir aynı dosyaları gruplar; en çok yer kaplayan grup en üstte
- Her gruptan hangi kopyanın kalacağını otomatik seçer: en eski (asıl dosya), en yeni ya da klasör yolu en kısa olan
- Seçilenleri kalıcı olarak silmez, **Geri Dönüşüm Kutusu'na** gönderir
- Bir grubun bütün kopyalarının birden silinmesine izin vermez
- Gizli/sistem dosyalarını ve çok küçük dosyaları atlayabilir
- Türkçe ve İngilizce arayüz

## Nasıl çalışıyor?

Dosyalar üç adımda karşılaştırılır; her adım bir öncekinden geçenlere bakar, böylece diskten gereksiz okuma yapılmaz:

1. **Boyut:** Boyutu farklı iki dosya kopya olamaz.
2. **İlk 64 KB:** Aynı boyuttaki dosyaların yalnızca baş kısmı okunur; farklı dosyaların çoğu burada elenir.
3. **SHA-256:** Kalan dosyaların tamamının parmak izi alınır. Parmak izleri aynıysa içerik birebir aynıdır.

## Kullanım

Exe'yi indirip çift tıklayın. **Klasör ekle...** ile taranacak klasörleri seçip **Tara**'ya basın. Sonuçlarda **Diğerlerini seç** düğmesi her gruptan bir dosyayı bırakıp kalanları işaretler; listeyi kontrol edip **Seçilenleri Geri Dönüşüm Kutusu'na gönder**'e basın. Bir dosyayı görmek için üzerine çift tıklayın, Dosya Gezgini'nde açılır.

İlk açılışta Windows "Windows bilgisayarınızı korudu" uyarısı gösterebilir. Uygulama imzalı olmadığı için çıkan bu uyarıyı **Ek bilgi → Yine de çalıştır** ile geçebilirsiniz.

## Geliştirme

C# ve .NET 10 (WinForms) ile yazıldı. Kodu derlemek için [.NET 10 SDK](https://dotnet.microsoft.com/download) gerekir. Uygulamayı kullanmak için gerekmez.

```
dotnet run --project src/KopyaBulucu
dotnet test
```

- `src/KopyaBulucu`: pencere
- `src/KopyaBulucu.Core`: tarama, karşılaştırma ve seçim kuralları
- `tests`: birim testleri

## Lisans

[MIT](LICENSE)
