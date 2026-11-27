using NotepadApp.Core;

namespace NotepadApp.UnitTests;

[TestClass]
public sealed class NotDefteriTestleri
{
    private static NotIcerigi Icerik(string baslik, string metin = "", string kategori = "") =>
        new(baslik, @"{\rtf1 " + metin + "}", metin, kategori);

    [TestMethod]
    public void Ekle_IkiTarihDeSimdi_BaslikVeKategoriKirpilir_DegistiGelir()
    {
        var saat = new SahteSaat();
        var defter = new NotDefteri(saat);
        int degisti = 0;
        defter.Degisti += () => degisti++;

        Not not = defter.Ekle(Icerik("  Alışveriş  ", "süt", "  Ev "));

        Assert.AreEqual("Alışveriş", not.Baslik);
        Assert.AreEqual("Ev", not.Kategori);
        Assert.AreEqual(saat.Simdi, not.OlusturmaTarihi);
        Assert.AreEqual(saat.Simdi, not.DuzenlemeTarihi);
        Assert.AreEqual(1, degisti);
        Assert.HasCount(1, defter.Notlar);
    }

    [TestMethod]
    public void BosBaslik_BasliksizNotOlur_CokUzunBaslikKesilir()
    {
        var defter = new NotDefteri(new SahteSaat());

        Assert.AreEqual(NotIcerigi.BasliksizAd, defter.Ekle(Icerik("   ")).Baslik);
        Assert.AreEqual(NotIcerigi.EnUzunBaslik, defter.Ekle(Icerik(new string('a', 500))).Baslik.Length);
    }

    [TestMethod]
    public void Guncelle_SadeceGercekDegisiklikteTarihYenilenir()
    {
        var saat = new SahteSaat();
        var defter = new NotDefteri(saat);
        Not not = defter.Ekle(Icerik("Ders", "ödev"));
        DateTimeOffset olusturma = not.OlusturmaTarihi;
        int degisti = 0;
        defter.Degisti += () => degisti++;

        saat.Ilerlet(TimeSpan.FromMinutes(5));
        Assert.IsFalse(defter.Guncelle(not.Id, Icerik(" Ders ", "ödev")));   // ayni (kirpilinca)
        Assert.AreEqual(olusturma, not.DuzenlemeTarihi);
        Assert.AreEqual(0, degisti);

        Assert.IsTrue(defter.Guncelle(not.Id, Icerik("Ders", "ödev bitti")));
        Assert.AreEqual(olusturma, not.OlusturmaTarihi);
        Assert.AreEqual(saat.Simdi, not.DuzenlemeTarihi);
        Assert.AreEqual("ödev bitti", not.IcerikMetin);
        Assert.AreEqual(1, degisti);
    }

    [TestMethod]
    public void Sil_NotGider_OlmayanNot_Bug()
    {
        var defter = new NotDefteri(new SahteSaat());
        Not a = defter.Ekle(Icerik("A"));
        Not b = defter.Ekle(Icerik("B"));

        defter.Sil(a.Id);

        Assert.HasCount(1, defter.Notlar);
        Assert.AreEqual(b.Id, defter.Notlar[0].Id);
        Assert.ThrowsExactly<KeyNotFoundException>(() => defter.Sil(a.Id));
    }

    [TestMethod]
    public void Ara_BaslikVeIcerikte_TurkceHarfDuyarsiz_KategoriyeGore_SonDuzenlenenUstte()
    {
        var saat = new SahteSaat();
        var defter = new NotDefteri(saat);
        Not isik = defter.Ekle(Icerik("Işık faturası", "", "Ev"));
        saat.Ilerlet(TimeSpan.FromMinutes(1));
        Not ilac = defter.Ekle(Icerik("Eczane", "İlaç al", "Ev"));
        saat.Ilerlet(TimeSpan.FromMinutes(1));
        Not ders = defter.Ekle(Icerik("Fizik", "ışık kırılması", "Ders"));

        CollectionAssert.AreEqual(new[] { ders.Id, isik.Id }, defter.Ara("IŞIK", null).Select(n => n.Id).ToArray());
        CollectionAssert.AreEqual(new[] { ilac.Id }, defter.Ara("ilaç", null).Select(n => n.Id).ToArray());
        CollectionAssert.AreEqual(new[] { ilac.Id, isik.Id }, defter.Ara("", "ev").Select(n => n.Id).ToArray());
        CollectionAssert.AreEqual(new[] { isik.Id }, defter.Ara("fatura", "Ev").Select(n => n.Id).ToArray());
        Assert.IsEmpty(defter.Ara("yok", null));
        Assert.HasCount(3, defter.Ara(null, null));
    }

    [TestMethod]
    public void Kategoriler_BosOlmayan_Tekrarsiz_TurkceSirali()
    {
        var defter = new NotDefteri(new SahteSaat());
        foreach (string k in new[] { "Okul", "çarşı", "", "Ders", "okul", "İş" })
        {
            defter.Ekle(Icerik("n", "", k));
        }

        CollectionAssert.AreEqual(new[] { "çarşı", "Ders", "İş", "Okul" }, defter.Kategoriler().ToArray());
    }

    [TestMethod]
    public void HepsiniDegistir_ListeYenilenir_DegistiGelir()
    {
        var defter = new NotDefteri(new SahteSaat());
        defter.Ekle(Icerik("eski"));
        var diger = new NotDefteri(new SahteSaat());
        Not yeni = diger.Ekle(Icerik("yeni"));
        int degisti = 0;
        defter.Degisti += () => degisti++;

        defter.HepsiniDegistir([yeni]);

        Assert.HasCount(1, defter.Notlar);
        Assert.AreEqual("yeni", defter.Notlar[0].Baslik);
        Assert.AreEqual(1, degisti);
    }
}
