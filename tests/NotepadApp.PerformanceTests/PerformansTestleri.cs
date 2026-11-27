using System.Diagnostics;
using NotepadApp.Core;

namespace NotepadApp.PerformanceTests;

// JSON dosyasinin "veritabani" olarak sinirlari: her kayitta dosyanin TAMAMI yazilir, acilista TAMAMI okunur,
// arama bellekte tum notlari tarar. Iki boyut olculur: 1.000 not (gercekci) ve 10.000 not (zorlayici).
// Not basina ~1 KB duz metin + ayni metnin RTF'i (~1,3 KB). Ilk tur (JIT) olcume katilmaz.
// Esikler: Ali'nin bilgisayarinda (AMD Athlon Silver 7120U, 2 cekirdek, 27.11) olculenin ~1,5 kati:
// 1.000 not 89 / 98 / 1,9 ms; 10.000 not 1161 / 602 / 13,7 ms (kaydet / yukle / ara).
// Otomatik kayit 1 sn duraksamada calistigi icin KAYIT esigi en onemlisi: yazarken takilma hissi olmamali.
[TestClass]
[TestCategory("Performans")]
public sealed class PerformansTestleri
{
    public TestContext TestContext { get; set; } = null!;

    private string _klasor = null!;

    [TestInitialize]
    public void Hazirla()
    {
        _klasor = Path.Combine(Path.GetTempPath(), "notepad-perf-" + Guid.NewGuid().ToString("N"));
    }

    [TestCleanup]
    public void Temizle()
    {
        if (Directory.Exists(_klasor))
        {
            Directory.Delete(_klasor, recursive: true);
        }
    }

    [TestMethod]
    [DataRow(1_000, 150, 150, 5)]
    [DataRow(10_000, 1800, 1000, 25)]
    public void KaydetYukleAra(int notSayisi, int kayitEsikMs, int yuklemeEsikMs, int aramaEsikMs)
    {
        NotDefteri defter = Defter(notSayisi);
        var depo = new NotDeposu(Path.Combine(_klasor, "notlar.json"), new SistemSaati());
        depo.Kaydet(defter.Notlar);   // isinma
        depo.Yukle();
        defter.Ara("isinma", null);

        double kayit = Olc(() => depo.Kaydet(defter.Notlar));
        double yukleme = Olc(() => depo.Yukle());
        double arama = Olc(() => defter.Ara("çiçek", "Kategori 3"));
        long boyut = new FileInfo(depo.DosyaYolu).Length;

        TestContext.WriteLine($"{notSayisi} not, dosya {boyut / 1024.0 / 1024.0:0.0} MB: kaydet {kayit:0} ms, yukle {yukleme:0} ms, " +
            $"ara {arama:0.0} ms. Esikler {kayitEsikMs}/{yuklemeEsikMs}/{aramaEsikMs} ms. Cekirdek: {Environment.ProcessorCount}.");
        Assert.IsLessThan(kayitEsikMs, kayit);
        Assert.IsLessThan(yuklemeEsikMs, yukleme);
        Assert.IsLessThan(aramaEsikMs, arama);
    }

    private static NotDefteri Defter(int sayi)
    {
        var defter = new NotDefteri(new SistemSaati());
        var rastgele = new Random(42);
        string[] kelimeler = ["ödev", "toplantı", "alışveriş", "çiçek", "ışık", "proje", "sınav", "görüşme", "rapor", "kitap"];
        for (int i = 0; i < sayi; i++)
        {
            var metin = new System.Text.StringBuilder();
            while (metin.Length < 1000)
            {
                metin.Append(kelimeler[rastgele.Next(kelimeler.Length)]).Append(' ');
            }
            string duz = metin.ToString();
            string rtf = @"{\rtf1\ansi\ansicpg1254\deff0{\fonttbl{\f0 Segoe UI;}}\f0\fs20 " + duz + @"\par}";
            defter.Ekle(new NotIcerigi($"Not {i}", rtf, duz, $"Kategori {i % 10}"));
        }
        return defter;
    }

    private static double Olc(Action is_)
    {
        const int Tekrar = 5;
        var sure = Stopwatch.StartNew();
        for (int i = 0; i < Tekrar; i++)
        {
            is_();
        }
        return sure.Elapsed.TotalMilliseconds / Tekrar;
    }
}
