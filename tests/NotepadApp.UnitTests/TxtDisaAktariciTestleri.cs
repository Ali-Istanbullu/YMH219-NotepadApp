using System.Text;
using NotepadApp.Core;

namespace NotepadApp.UnitTests;

[TestClass]
public sealed class TxtDisaAktariciTestleri
{
    [TestMethod]
    public void Yaz_BomluUtf8_Crlf_BaslikKategoriTarihlerIcerik()
    {
        var defter = new NotDefteri(new SahteSaat());
        Not not = defter.Ekle(new NotIcerigi("Şarkı sözleri", @"{\rtf1 x}", "birinci satır\nikinci satır", "Müzik"));
        string yol = Path.Combine(Path.GetTempPath(), $"dışa aktarım {Guid.NewGuid():N}.txt");
        try
        {
            TxtDisaAktarici.Yaz(not, yol);

            byte[] baytlar = File.ReadAllBytes(yol);
            CollectionAssert.AreEqual(new byte[] { 0xEF, 0xBB, 0xBF }, baytlar[..3]);
            string metin = Encoding.UTF8.GetString(baytlar, 3, baytlar.Length - 3);
            Assert.AreEqual(
                "Şarkı sözleri\r\n=============\r\nKategori: Müzik\r\n" +
                $"Oluşturma: {not.OlusturmaTarihi.ToLocalTime():dd.MM.yyyy HH:mm}\r\n" +
                $"Düzenleme: {not.DuzenlemeTarihi.ToLocalTime():dd.MM.yyyy HH:mm}\r\n\r\n" +
                "birinci satır\r\nikinci satır\r\n", metin);
            Assert.DoesNotContain("rtf", metin, "bicim kodlari .txt'ye girmez");
        }
        finally
        {
            File.Delete(yol);
        }
    }

    [TestMethod]
    public void YazilamayanYol_DepoHatasi()
    {
        Not not = new NotDefteri(new SahteSaat()).Ekle(NotIcerigi.Bos);
        string klasor = Path.Combine(Path.GetTempPath(), "yok-" + Guid.NewGuid().ToString("N"));

        Assert.ThrowsExactly<DepoHatasi>(() => TxtDisaAktarici.Yaz(not, Path.Combine(klasor, "a.txt")));
    }

    [TestMethod]
    [DataRow("Ders: Fizik/Kimya?", "Ders_ Fizik_Kimya_.txt")]
    [DataRow("   ", "Başlıksız not.txt")]
    [DataRow("CON", "_CON.txt")]
    [DataRow("com1", "_com1.txt")]
    [DataRow("...", "not.txt")]
    public void DosyaAdiOner_GecerliAd(string baslik, string beklenen)
    {
        Not not = new NotDefteri(new SahteSaat()).Ekle(new NotIcerigi(baslik, "", "", ""));

        Assert.AreEqual(beklenen, TxtDisaAktarici.DosyaAdiOner(not));
    }
}
