using System.Text;
using NotepadApp.Core;

namespace NotepadApp.UnitTests;

[TestClass]
public sealed class NotDeposuTestleri
{
    private string _klasor = null!;
    private SahteSaat _saat = null!;

    [TestInitialize]
    public void Hazirla()
    {
        _klasor = Path.Combine(Path.GetTempPath(), "notepad-test-" + Guid.NewGuid().ToString("N"), "Notlarım şüphe");
        _saat = new SahteSaat();
    }

    [TestCleanup]
    public void Temizle()
    {
        string kok = Path.GetDirectoryName(_klasor)!;
        if (Directory.Exists(kok))
        {
            Directory.Delete(kok, recursive: true);
        }
    }

    private NotDeposu Depo() => new(Path.Combine(_klasor, "notlar.json"), _saat);

    private NotDefteri OrnekDefter()
    {
        var defter = new NotDefteri(_saat);
        defter.Ekle(new NotIcerigi("Çğıöşü İĞÜ", @"{\rtf1\ansi {\b kalın} yazı}", "kalın yazı\nikinci satır \"tırnak\"", "Ders"));
        _saat.Ilerlet(TimeSpan.FromHours(1));
        defter.Ekle(new NotIcerigi("İkinci", "", "", ""));
        return defter;
    }

    [TestMethod]
    public void KaydetYukle_HerAlanAynenGeriGelir_KlasorYoksaOlusur()
    {
        NotDefteri defter = OrnekDefter();
        NotDeposu depo = Depo();

        depo.Kaydet(defter.Notlar);
        YuklemeSonucu sonuc = Depo().Yukle();

        Assert.AreEqual(YuklemeDurumu.Yuklendi, sonuc.Durum);
        Assert.HasCount(2, sonuc.Notlar);
        for (int i = 0; i < 2; i++)
        {
            Not a = defter.Notlar[i], b = sonuc.Notlar[i];
            Assert.AreEqual(a.Id, b.Id);
            Assert.AreEqual(a.Icerik, b.Icerik);
            Assert.AreEqual(a.OlusturmaTarihi, b.OlusturmaTarihi);
            Assert.AreEqual(a.DuzenlemeTarihi, b.DuzenlemeTarihi);
        }
        string json = File.ReadAllText(depo.DosyaYolu);
        StringAssert.Contains(json, "Çğıöşü İĞÜ");          // Turkce harfler kacmadan
        StringAssert.Contains(json, "\"surum\": 1");
        Assert.IsFalse(File.Exists(depo.DosyaYolu + ".tmp"));
    }

    [TestMethod]
    public void IkinciKayitta_OncekiSurumBakOlarakKalir()
    {
        NotDefteri defter = OrnekDefter();
        NotDeposu depo = Depo();
        depo.Kaydet(defter.Notlar);
        Assert.IsFalse(File.Exists(depo.YedekYolu));

        defter.Sil(defter.Notlar[0].Id);
        depo.Kaydet(defter.Notlar);

        Assert.HasCount(1, Depo().Yukle().Notlar);
        Assert.HasCount(2, Depo().YedektenOku(depo.YedekYolu));
        Assert.IsFalse(File.Exists(depo.DosyaYolu + ".tmp"));
    }

    [TestMethod]
    public void DosyaYok_IlkCalistirma_BosListe()
    {
        YuklemeSonucu sonuc = Depo().Yukle();

        Assert.AreEqual(YuklemeDurumu.DosyaYok, sonuc.Durum);
        Assert.IsEmpty(sonuc.Notlar);
    }

    [TestMethod]
    public void AsilDosyaSilinmis_BakVarsa_OndanYuklenir()
    {
        NotDeposu depo = Depo();
        NotDefteri defter = OrnekDefter();
        depo.Kaydet(defter.Notlar);
        depo.Kaydet(defter.Notlar);   // .bak olustu
        File.Delete(depo.DosyaYolu);

        YuklemeSonucu sonuc = Depo().Yukle();

        Assert.AreEqual(YuklemeDurumu.YedektenYuklendi, sonuc.Durum);
        Assert.AreEqual(depo.YedekYolu, sonuc.Ek);
        Assert.HasCount(2, sonuc.Notlar);
    }

    [TestMethod]
    [DataRow("{ bu json degil")]
    [DataRow("")]
    [DataRow("null")]
    [DataRow("{\"surum\": 2, \"notlar\": []}")]
    [DataRow("{\"surum\": 1}")]
    [DataRow("{\"surum\": 1, \"notlar\": [{\"id\": \"6f1c2b9a-0000-0000-0000-000000000001\"}]}")]
    [DataRow("{\"surum\": 1, \"notlar\": [{\"id\": \"6f1c2b9a-0000-0000-0000-000000000001\", \"baslik\": null, \"icerikRtf\": \"\", \"icerikMetin\": \"\", \"kategori\": \"\", \"olusturmaTarihi\": \"2026-11-27T13:00:00+03:00\", \"duzenlemeTarihi\": \"2026-11-27T13:00:00+03:00\"}]}")]
    public void BozukDosya_KenaraAlinir_BosBaslanir(string icerik)
    {
        Directory.CreateDirectory(_klasor);
        NotDeposu depo = Depo();
        File.WriteAllText(depo.DosyaYolu, icerik, Encoding.UTF8);

        YuklemeSonucu sonuc = depo.Yukle();

        Assert.AreEqual(YuklemeDurumu.BozukDosyaKenaraAlindi, sonuc.Durum);
        Assert.IsEmpty(sonuc.Notlar);
        Assert.IsFalse(File.Exists(depo.DosyaYolu));
        Assert.AreEqual(Path.Combine(_klasor, "notlar.bozuk-20261127-130000.json"), sonuc.Ek);
        Assert.AreEqual(icerik, File.ReadAllText(sonuc.Ek!));   // bozuk icerik kaybolmaz
    }

    [TestMethod]
    public void AyniIdIkiNot_Bozuk_IkiBozukDosyaUstUsteBinmez()
    {
        NotDefteri defter = OrnekDefter();
        NotDeposu depo = Depo();
        depo.Kaydet(defter.Notlar);
        string json = File.ReadAllText(depo.DosyaYolu).Replace(defter.Notlar[1].Id.ToString(), defter.Notlar[0].Id.ToString());
        File.WriteAllText(depo.DosyaYolu, json);
        string ilk = depo.Yukle().Ek!;
        File.WriteAllText(depo.DosyaYolu, "bozuk");

        string ikinci = depo.Yukle().Ek!;

        Assert.AreNotEqual(ilk, ikinci);
        Assert.IsTrue(File.Exists(ilk) && File.Exists(ikinci));
    }

    [TestMethod]
    public void Yedek_KaydedilipOkunur_GecersizYedek_DepoHatasi()
    {
        NotDefteri defter = OrnekDefter();
        string yedek = Path.Combine(_klasor, "yedek klasörü", "notlarım yedek.json");
        NotDeposu depo = Depo();

        depo.YedegiKaydet(defter.Notlar, yedek);
        Assert.HasCount(2, depo.YedektenOku(yedek));
        Assert.IsFalse(File.Exists(yedek + ".bak"));

        File.WriteAllText(yedek, "[1,2,3]");
        DepoHatasi hata = Assert.ThrowsExactly<DepoHatasi>(() => depo.YedektenOku(yedek));
        StringAssert.Contains(hata.Message, "geçerli bir not yedeği değil");
        Assert.AreEqual("[1,2,3]", File.ReadAllText(yedek));   // kullanicinin dosyasina dokunulmaz

        StringAssert.Contains(Assert.ThrowsExactly<DepoHatasi>(() => depo.YedektenOku(Path.Combine(_klasor, "yok.json"))).Message,
            "bulunamadı");
    }

    // Hedef yolda ayni adli bir KLASOR var: yazilamaz -> anlasilir DepoHatasi, yarim .tmp kalmaz.
    [TestMethod]
    public void Kaydedilemezse_DepoHatasi_TmpKalmaz()
    {
        NotDeposu depo = Depo();
        Directory.CreateDirectory(depo.DosyaYolu);

        DepoHatasi hata = Assert.ThrowsExactly<DepoHatasi>(() => depo.Kaydet(OrnekDefter().Notlar));

        StringAssert.Contains(hata.Message, "kaydedilemedi");
        Assert.IsFalse(File.Exists(depo.DosyaYolu + ".tmp"));
    }

    [TestMethod]
    public void BomluDosyaDaOkunur()
    {
        NotDeposu depo = Depo();
        depo.Kaydet(OrnekDefter().Notlar);
        byte[] icerik = File.ReadAllBytes(depo.DosyaYolu);
        File.WriteAllBytes(depo.DosyaYolu, [0xEF, 0xBB, 0xBF, .. icerik]);   // Not Defteri ile kaydedilmis gibi

        Assert.HasCount(2, depo.Yukle().Notlar);
    }
}
