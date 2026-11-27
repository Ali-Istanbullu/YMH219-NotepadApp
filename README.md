# NotepadApp (Not Defteri: Dosya İşlemleri + Serileştirme)

[![CI](https://github.com/Ali-Istanbullu/YMH219-NotepadApp/actions/workflows/ci.yml/badge.svg)](https://github.com/Ali-Istanbullu/YMH219-NotepadApp/actions/workflows/ci.yml)

<p align="center"><img src="assets/notepadapp.png" width="96" alt="NotepadApp ikonu"></p>

Notları bilgisayarda kalıcı olarak saklayan Windows Forms not defteri. Notlar (`Not` nesneleri, `List<Not>`)
System.Text.Json ile tek bir JSON dosyasına serileştirilir ve uygulama açılınca otomatik geri yüklenir.
**YMH219 Nesne Tabanlı Programlama**, ek uygulama ödevi (Not Defteri).

**Ali İstanbullu, 250542019**

## Ekran Görüntüleri

| Notlar ve biçimli editör | Arama ve kategori filtresi |
|---|---|
| ![Notlar](docs/screenshots/notlar.png) | ![Arama](docs/screenshots/arama.png) |

## Özellikler

**Notlar**
- Başlık ve içerikten oluşan not: ekle, listele, düzenle, sil (silmeden önce onay).
- Her notun **oluşturma** ve **düzenleme** tarihi tutulur. Düzenleme tarihi sadece içerik gerçekten değişince güncellenir.
- **Kategori:** her nota bir kategori; açılır kutudan seçilir ya da yeni yazılır.
- **Biçimlendirme:** kalın, italik, altı çizili (araç çubuğu, Düzen menüsü, Ctrl+B / Ctrl+I / Ctrl+U).

**Arama ve süzme**
- Başlıkta veya içerikte arama. Türkçe büyük/küçük harf duyarsız ("IŞIK" yazınca "ışık" bulunur).
- Kategoriye göre süzme. Liste en son düzenlenen not üstte olacak şekilde sıralanır.

**Kaydetme ve yükleme**
- Açılışta notlar otomatik yüklenir.
- **Otomatik kaydetme:** ekleme ve silme hemen; yazarken 1 saniye durunca. Kapanışta da kaydedilir.
  Durum çubuğunda "✓ Kaydedildi 14:05:20".
- Dosya menüsü: Kaydet (Ctrl+S), Diskten yeniden yükle, **Yedeği kaydet...**, **Yedekten yükle...**,
  Not klasörünü aç.
- **.txt dışa aktarma** (Ctrl+E): başlık, kategori, tarihler ve içerik. UTF-8, Windows satır sonlarıyla; Not Defteri'nde
  Türkçe harfler doğru görünür.

**Hata yönetimi**
- **Dosya yok:** ilk açılışta boş not defteri. Asıl dosya silinmiş ama önceki kayıt (`.bak`) varsa ondan yüklenir.
- **Dosya bozuk:** silinmez, `notlar.bozuk-<tarih>.json` adıyla kenara alınır; uyarı gösterilir, boş defterle devam edilir.
- **Kaydedilemedi** (izin yok, disk dolu, dosya kullanımda): notlar bellekte kalır, durum çubuğu kırmızı olur,
  bir sonraki değişiklikte tekrar denenir. Kapanışta kayıt başarısızsa çıkmadan önce sorulur.
- **Güvenli yazma:** önce geçici dosyaya yazılır, sonra asıl dosyanın yerine geçer. Elektrik giderse dosya yarım kalmaz;
  önceki sürüm `notlar.json.bak` olarak durur.

## Veri Dosyası

`%LocalAppData%\NotepadApp\notlar.json`:

```json
{
  "surum": 1,
  "notlar": [
    {
      "id": "3f2b…",
      "baslik": "Fizik ödevi",
      "icerikRtf": "{\\rtf1 …}",
      "icerikMetin": "Kırılma deneyi…",
      "kategori": "Ders",
      "olusturmaTarihi": "2026-11-27T13:05:00+03:00",
      "duzenlemeTarihi": "2026-11-27T14:10:00+03:00"
    }
  ]
}
```

İçerik iki biçimde saklanır: `icerikRtf` (biçimli hâli) ve `icerikMetin` (düz metin; arama ve .txt için).
Bu dosya bir veritabanı değildir: açılışta tamamı belleğe okunur, her kayıtta baştan yazılır. Bir not defteri için
yeterli olduğu ölçümle gösterildi (Testler bölümü).

## Kurulum

[Releases](https://github.com/Ali-Istanbullu/YMH219-NotepadApp/releases) sayfasından `NotepadApp-Kurulum-1.0.0.exe`
(2,2 MB) indirilip çalıştırılır.

| Gereksinim | Kurulum ne yapıyor |
|---|---|
| Windows 10/11 x64 | Windows 10 altı ve Arm64 Windows'ta kurulum başlamaz |
| .NET 10 Desktop Runtime (x64) | Yoksa indirip kurar (sadece bu adımda internet gerekir) |

Kaldırınca program klasörü silinir; notlar, yedekler ve loglar (`%LocalAppData%\NotepadApp`) kalır.

### Kaynak koddan

Windows x64, .NET SDK 10.0.401:

```powershell
dotnet build -c Release
dotnet run --project src/NotepadApp.WinForms -c Release
```

Kurulum dosyası için: `installer\kurulum-olustur.ps1` (Inno Setup gerekir).

## Testler

| Proje | Ne test ediliyor | Sayı |
|---|---|---|
| `NotepadApp.UnitTests` | NotDefteri (ekle/güncelle/sil, tarihler, Türkçe arama, kategoriler), JSON deposu (gidiş-dönüş, `.bak`, bozuk dosya türleri, yedek), .txt dışa aktarma | 29 |
| `NotepadApp.SmokeTests` | DI kayıtları, otomatik kaydın gerçek dosyaya yazması, exe açılıp kapanıyor mu, bozuk dosyayla exe çökmüyor mu | 4 |
| `NotepadApp.PerformanceTests` | 1.000 ve 10.000 notta kaydetme, yükleme, arama süreleri | 2 |

Ölçümler (geliştirici bilgisayarı: AMD Athlon Silver 7120U, 2 çekirdek, Release):

| Not sayısı | Dosya | Kaydet | Yükle | Ara | Eşik (kaydet/yükle/ara) |
|---|---|---|---|---|---|
| 1.000 | 2,7 MB | 89 ms | 98 ms | 1,9 ms | 150 / 150 / 5 ms |
| 10.000 | 26,8 MB | 1161 ms | 602 ms | 13,7 ms | 1800 / 1000 / 25 ms |

Not başına yaklaşık 1 KB metin. 1.000 notta kayıt 0,1 saniyenin altında, yani otomatik kaydetme fark edilmez.
10.000 notta kayıt 1 saniyeyi geçiyor: bu boyutta tek JSON dosyası yerine gerçek bir veritabanı (ör. SQLite) gerekir.

## Teknolojiler

C# / .NET 10, Windows Forms (ListView, RichTextBox, MenuStrip, StatusStrip), System.IO (File, FileStream,
StreamReader, StreamWriter), System.Text.Json. NuGet paketleri:
- Microsoft.Extensions.DependencyInjection 11.0.0
- Serilog 4.4.0 ve Serilog.Sinks.File 7.0.0
- MSTest 4.0.2

Kurulum Inno Setup ile, CI/CD GitHub Actions ile.

## Proje Yapısı

```
src/NotepadApp.Core       Mantık (paketsiz, WinForms'suz): Not, NotDefteri (List<Not>), NotDeposu (JSON), .txt dışa aktarma
src/NotepadApp.WinForms   NotepadApp.exe: ana pencere, otomatik kaydetme, genel hata yakalayıcı, log, DI (sadece Program.cs)
tests/...                 Birim, smoke, performans testleri
installer/                Inno Setup betiği ve kurulum oluşturma betiği
.github/workflows         CI (her push'ta derle + test), Release (v* etiketiyle kurulum dosyası)
```

## Kod Sözlüğü

| Kod | Anlamı |
|---|---|
| `Not` | Bir not: kimlik, başlık, biçimli ve düz içerik, kategori, oluşturma/düzenleme tarihi. Sadece NotDefteri değiştirir |
| `NotIcerigi` | Notun kullanıcının değiştirdiği kısmı; boş başlık "Başlıksız not" olur, uzunluklar sınırlanır |
| `NotDefteri` | `List<Not>` ve işlemleri: ekle, güncelle, sil, ara, kategoriler; her değişiklikte `Degisti` olayı |
| `NotDeposu` | JSON dosyasına güvenli yazma (`.tmp` → `.bak`), okuma, bozuk dosyayı kenara alma, yedek |
| `TxtDisaAktarici` | Notu .txt yazar; başlıktan geçerli dosya adı önerir |
| `OtomatikKaydedici` | `Degisti` olayında dosyaya yazar; hata olursa notlar bellekte kalır |
| `ISaat` | Tarih kaynağı (testlerde sabit saat) |
| `DepoHatasi` | Beklenen dosya hataları; mesajı kullanıcıya aynen gösterilir |
| `GenelHataYakalayici` | Beklenmeyen hatalar (bug): Debug'da debugger durur, Release'te log + tek mesaj |

## Sınırlamalar

- Tek JSON dosyası: aynı anda iki NotepadApp açılırsa son kaydeden diğerinin değişikliklerinin üzerine yazar.
- Her kayıtta dosyanın tamamı yazılır; çok büyük not sayılarında kayıt süresi uzar (ölçümler yukarıda).
- Yapıştırma sadece düz metindir (Word'den ya da web'den resim/biçim gelmez); biçim K/T/A ile verilir.
- Sadece Windows 10/11 x64. Kurulum dosyası imzasız: SmartScreen uyarısında "Ek bilgi → Yine de çalıştır".
- Not başlıkları ve içerikleri loga yazılmaz. Loglar `%LocalAppData%\NotepadApp\logs` altında, 1 MB × 5 dosya.

## Lisans

[MIT](LICENSE) © 2026 Ali İstanbullu.
