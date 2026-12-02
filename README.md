# Kopya Dosya Bulucu

**Türkçe** | [English](README.en.md)

Bilgisayarınızdaki içeriği birebir aynı dosyaları (kopyaları) bulan ve gereksiz yer kaplayanları güvenle silmenizi sağlayan küçük bir Windows uygulaması. Dosyaların adı farklı olsa bile içerikleri aynıysa bulur.

**[KopyaBulucu.exe'yi indir](https://github.com/uslumehmet/KopyaDosyaBulucu/releases/latest/download/KopyaBulucu.exe)** · Windows 10 / 11 · Kurulum gerekmez

![Ekran görüntüsü](docs/ekran-goruntusu.png)

## Neler yapabiliyor?

- Bir ya da birden fazla klasörü (alt klasörleriyle birlikte) tarar; klasörleri pencereye sürükleyip bırakabilirsiniz
- Adı farklı olsa bile içeriği birebir aynı dosyaları gruplar; en çok yer kaplayan grup en üstte
- Her gruptan hangi kopyanın kalacağını otomatik seçer: en eski (asıl dosya), en yeni ya da klasör yolu en kısa olan
- Her dosyanın yanında **Kalacak** ya da **Silinecek** yazar; neyin silineceği ilk bakışta görünür
- İşaretlileri kalıcı olarak silmez, **Geri Dönüşüm Kutusu'na** gönderir
- Silmeden hemen önce her dosyayı, grubunda kalacak kopyayla **bayt bayt** yeniden karşılaştırır; taramadan sonra değişen dosyaya dokunmaz
- Bir grubun bütün kopyalarının birden silinmesine izin vermez
- Program, proje ve sanal makine dosyalarını atlar (`node_modules`, `.git`, `bin`, `obj`, `.vmdk` sanal diskleri vb.). Bunların içinde birebir aynı dosyalar bulunur ama silinirlerse o program ya da sanal makine bozulur
- Gizli/sistem dosyalarını ve çok küçük dosyaları atlayabilir
- On binlerce sonuçta da takılmadan çalışır
- Türkçe ve İngilizce arayüz

## Nasıl çalışıyor?

Dosyalar üç adımda karşılaştırılır; her adım bir öncekinden geçenlere bakar, böylece diskten gereksiz okuma yapılmaz:

1. **Boyut:** Boyutu farklı iki dosya kopya olamaz.
2. **İlk 64 KB:** Aynı boyuttaki dosyaların yalnızca baş kısmı okunur; farklı dosyaların çoğu burada elenir.
3. **SHA-256:** Kalan dosyaların tamamının parmak izi alınır. Parmak izleri aynıysa içerik birebir aynıdır.
4. **Silmeden önce:** İşaretli her dosya, grubunda kalacak kopyayla bayt bayt bir kez daha karşılaştırılır. Tek bir bayt bile farklıysa silinmez.

İçeriği farklı iki dosyanın SHA-256 parmak izinin tesadüfen aynı çıkması pratikte imkânsızdır; 4. adım ayrıca tarama ile silme arasında değişen dosyalara karşı korur.

## Kullanım

Exe'yi indirip çift tıklayın. **Klasör ekle...** ile taranacak klasörleri seçip **Tara**'ya basın.

Alttaki cümle hangi dosyanın kalacağını belirler: **Her gruptan [en eski dosyayı] koru, [Kalanları işaretle]**. Düğmeye basınca her grupta seçtiğiniz dosya **Kalacak** (yeşil) olarak bırakılır, diğerleri **Silinecek** (kırmızı) olarak işaretlenir. İşaretleri kutucuğa tıklayarak ya da boşluk tuşuyla tek tek değiştirebilirsiniz. Listeyi kontrol edip **İşaretlileri Geri Dönüşüm Kutusu'na gönder**'e basın. Bir dosyayı görmek için üzerine çift tıklayın, Dosya Gezgini'nde açılır.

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
