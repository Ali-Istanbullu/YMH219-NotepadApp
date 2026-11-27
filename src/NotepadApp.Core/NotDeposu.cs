using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Unicode;

namespace NotepadApp.Core;

// Notlarin kalici deposu: tek bir JSON dosyasi ({"surum":1,"notlar":[...]}). Gercek bir veritabani degil:
// dosyanin tamami okunur, her kayitta baştan yazilir.
// - Okuma: StreamReader + System.Text.Json.
// - Yazma: once "<dosya>.tmp"ye StreamWriter ile yazilir ve diske zorlanir, sonra File.Replace ile asil dosyanin
//   yerine gecer; onceki surum "<dosya>.bak" olarak kalir. Yazma yarida kesilirse asil dosya bozulmaz.
// - Dosya yok: ilk calistirma (bos liste). Ama .bak varsa (asil dosya silinmis) ondan yuklenir.
// - Dosya bozuk: "<ad>.bozuk-yyyyMMdd-HHmmss.json" olarak kenara alinir, bos listeyle devam edilir (Ali karari).
public sealed class NotDeposu
{
    public const int Surum = 1;

    internal static readonly JsonSerializerOptions Secenekler = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        Encoder = JavaScriptEncoder.Create(UnicodeRanges.All),   // Turkce harfler \u00e7 gibi kacmadan, okunur yazilir
        RespectNullableAnnotations = true,                        // "baslik": null -> gecersiz dosya
        RespectRequiredConstructorParameters = true,              // eksik alan -> gecersiz dosya
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Skip,
    };

    private static readonly Encoding Utf8 = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false);

    private readonly ISaat _saat;

    public NotDeposu(string dosyaYolu, ISaat saat)
    {
        DosyaYolu = dosyaYolu;
        _saat = saat;
    }

    public string DosyaYolu { get; }

    public string YedekYolu => DosyaYolu + ".bak";

    // Acilista: notlari yukler. Dosya yok/bozuk durumlari hata degil, sonucta bildirilir.
    // Izin yok, dosya kilitli gibi durumlar DepoHatasi.
    public YuklemeSonucu Yukle()
    {
        if (!File.Exists(DosyaYolu))
        {
            if (File.Exists(YedekYolu))
            {
                try
                {
                    return new YuklemeSonucu(Oku(YedekYolu), YuklemeDurumu.YedektenYuklendi, YedekYolu);
                }
                catch (GecersizDosya)
                {
                    // yedek de bozuk: ilk calistirma gibi devam (yedek dosyasina dokunulmaz)
                }
            }
            return new YuklemeSonucu([], YuklemeDurumu.DosyaYok, null);
        }
        try
        {
            return new YuklemeSonucu(Oku(DosyaYolu), YuklemeDurumu.Yuklendi, null);
        }
        catch (GecersizDosya)
        {
            string bozuk = BozukDosyayiKenaraAl();
            return new YuklemeSonucu([], YuklemeDurumu.BozukDosyaKenaraAlindi, bozuk);
        }
    }

    public void Kaydet(IEnumerable<Not> notlar) => Yaz(DosyaYolu, notlar, yedekBirak: true);

    // Kullanicinin sectigi yere yedek (ayni JSON bicimi).
    public void YedegiKaydet(IEnumerable<Not> notlar, string hedef) => Yaz(hedef, notlar, yedekBirak: false);

    // Kullanicinin sectigi yedek dosyasini okur. Gecersizse DepoHatasi (kullanicinin dosyasina dokunulmaz).
    public IReadOnlyList<Not> YedektenOku(string kaynak)
    {
        try
        {
            return Oku(kaynak);
        }
        catch (GecersizDosya hata)
        {
            throw new DepoHatasi($"Bu dosya geçerli bir not yedeği değil: {kaynak}\n{hata.Message}", hata);
        }
    }

    private List<Not> Oku(string yol)
    {
        string json;
        try
        {
            using var okuyucu = new StreamReader(yol, Utf8, detectEncodingFromByteOrderMarks: true);
            json = okuyucu.ReadToEnd();
        }
        catch (Exception hata) when (hata is IOException or UnauthorizedAccessException)
        {
            throw DepoHatasi.Olustur("Notlar okunamadı", yol, hata);
        }

        DosyaKaydi? kayit;
        try
        {
            kayit = JsonSerializer.Deserialize<DosyaKaydi>(json, Secenekler);
        }
        catch (JsonException hata)
        {
            throw new GecersizDosya($"JSON okunamadı (satır {hata.LineNumber + 1}).", hata);
        }
        if (kayit is null)
        {
            throw new GecersizDosya("Dosya boş (null).");
        }
        if (kayit.Surum != Surum)
        {
            throw new GecersizDosya($"Bilinmeyen dosya sürümü: {kayit.Surum} (beklenen {Surum}).");
        }
        if (kayit.Notlar.Select(n => n.Id).Distinct().Count() != kayit.Notlar.Count)
        {
            throw new GecersizDosya("Aynı kimlikli (id) iki not var.");
        }
        return kayit.Notlar
            .Select(n => new Not(n.Id, new NotIcerigi(n.Baslik, n.IcerikRtf, n.IcerikMetin, n.Kategori), n.OlusturmaTarihi, n.DuzenlemeTarihi))
            .ToList();
    }

    private void Yaz(string hedef, IEnumerable<Not> notlar, bool yedekBirak)
    {
        var kayit = new DosyaKaydi(Surum, notlar
            .Select(n => new NotKaydi(n.Id, n.Baslik, n.IcerikRtf, n.IcerikMetin, n.Kategori, n.OlusturmaTarihi, n.DuzenlemeTarihi))
            .ToList());
        string json = JsonSerializer.Serialize(kayit, Secenekler);
        string gecici = hedef + ".tmp";
        try
        {
            string? klasor = Path.GetDirectoryName(Path.GetFullPath(hedef));
            if (klasor is not null)
            {
                Directory.CreateDirectory(klasor);   // klasor silinmisse yeniden olusur
            }
            using (var akis = new FileStream(gecici, FileMode.Create, FileAccess.Write, FileShare.None))
            using (var yazici = new StreamWriter(akis, Utf8))
            {
                yazici.Write(json);
                yazici.Flush();
                akis.Flush(flushToDisk: true);   // elektrik gitse de tmp tam yazilmis olsun
            }
            if (File.Exists(hedef))
            {
                File.Replace(gecici, hedef, yedekBirak ? hedef + ".bak" : null, ignoreMetadataErrors: true);
            }
            else
            {
                File.Move(gecici, hedef);
            }
        }
        catch (Exception hata) when (hata is IOException or UnauthorizedAccessException)
        {
            try
            {
                File.Delete(gecici);
            }
            catch (Exception silme) when (silme is IOException or UnauthorizedAccessException)
            {
                // yarim tmp kalabilir; bir sonraki kayit uzerine yazar
            }
            throw DepoHatasi.Olustur("Notlar kaydedilemedi", hedef, hata);
        }
    }

    private string BozukDosyayiKenaraAl()
    {
        string klasor = Path.GetDirectoryName(Path.GetFullPath(DosyaYolu))!;
        string ad = Path.GetFileNameWithoutExtension(DosyaYolu);
        string hedef = Path.Combine(klasor, $"{ad}.bozuk-{_saat.Simdi:yyyyMMdd-HHmmss}.json");
        for (int i = 2; File.Exists(hedef); i++)
        {
            hedef = Path.Combine(klasor, $"{ad}.bozuk-{_saat.Simdi:yyyyMMdd-HHmmss}-{i}.json");
        }
        try
        {
            File.Move(DosyaYolu, hedef);
        }
        catch (Exception hata) when (hata is IOException or UnauthorizedAccessException)
        {
            throw DepoHatasi.Olustur("Bozuk not dosyası kenara alınamadı", DosyaYolu, hata);
        }
        return hedef;
    }

    // Dosyanin icerigi gecersiz (JSON degil, eksik alan, bilinmeyen surum...). Disariya DepoHatasi ya da
    // YuklemeSonucu olarak cikar.
    private sealed class GecersizDosya(string mesaj, Exception? ic = null) : Exception(mesaj, ic);

    // Dosya bicimi (sadece serilestirme icin; arayuz Not'u kullanir).
    internal sealed record DosyaKaydi(int Surum, List<NotKaydi> Notlar);

    internal sealed record NotKaydi(
        Guid Id, string Baslik, string IcerikRtf, string IcerikMetin, string Kategori,
        DateTimeOffset OlusturmaTarihi, DateTimeOffset DuzenlemeTarihi);
}

public enum YuklemeDurumu
{
    Yuklendi,
    DosyaYok,                 // ilk calistirma
    YedektenYuklendi,         // asil dosya yoktu, .bak'tan yuklendi
    BozukDosyaKenaraAlindi,   // bozuk dosya yeniden adlandirildi, bos baslandi
}

// Ek: YedektenYuklendi'de yedek dosyanin, BozukDosyaKenaraAlindi'da kenara alinan dosyanin yolu.
public sealed record YuklemeSonucu(IReadOnlyList<Not> Notlar, YuklemeDurumu Durum, string? Ek);
