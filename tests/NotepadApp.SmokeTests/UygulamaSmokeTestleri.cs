using System.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using NotepadApp.Core;
using NotepadApp.WinForms;
using NotepadApp.WinForms.Forms;
using NotepadApp.WinForms.Platform;
using NotepadAppProgram = NotepadApp.WinForms.Program;

namespace NotepadApp.SmokeTests;

[TestClass]
[TestCategory("Smoke")]
public sealed class UygulamaSmokeTestleri
{
    private string _klasor = null!;

    [TestInitialize]
    public void Hazirla()
    {
        _klasor = Path.Combine(Path.GetTempPath(), "notepad-smoke-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_klasor);
    }

    [TestCleanup]
    public void Temizle()
    {
        try { Directory.Delete(_klasor, recursive: true); } catch (IOException) { } catch (UnauthorizedAccessException) { }
    }

    private string NotDosyasi => Path.Combine(_klasor, "notlar.json");

    // NotepadApp.exe'deki GERCEK DI kayitlari eksiksiz mi (ValidateOnBuild), pencere olusuyor mu?
    [TestMethod]
    public void DI_GercekKayitlarlaKurulur()
    {
        using ServiceProvider servisler = NotepadAppProgram.ServisleriKur(new BosGunlukcu(), NotDosyasi);

        using AnaForm form = servisler.GetRequiredService<AnaForm>();
        Assert.IsNotNull(form);
    }

    // Gercek kayitlarla: not eklenince otomatik kayit dosyaya yazar; ikinci "acilista" ayni notlar gelir.
    [TestMethod]
    public void OtomatikKayit_DosyayaYazar_YenidenAcinca_NotlarGelir()
    {
        Guid id;
        using (ServiceProvider ilk = NotepadAppProgram.ServisleriKur(new BosGunlukcu(), NotDosyasi))
        {
            NotDefteri defter = ilk.GetRequiredService<NotDefteri>();
            OtomatikKaydedici kaydedici = ilk.GetRequiredService<OtomatikKaydedici>();
            id = defter.Ekle(new NotIcerigi("Smoke", @"{\rtf1 deneme}", "deneme", "Test")).Id;
            Assert.IsTrue(File.Exists(NotDosyasi), "ekleme hemen kaydedilmeli");
            Assert.IsFalse(kaydedici.KaydedilmemisVar);
        }

        using ServiceProvider ikinci = NotepadAppProgram.ServisleriKur(new BosGunlukcu(), NotDosyasi);
        YuklemeSonucu sonuc = ikinci.GetRequiredService<NotDeposu>().Yukle();
        Assert.AreEqual(YuklemeDurumu.Yuklendi, sonuc.Durum);
        Assert.AreEqual(id, sonuc.Notlar.Single().Id);
    }

    // Exe acilir, kapat denince duzgun kapanir. Ilk calistirma: mesaj kutusu cikmaz.
    [TestMethod]
    public void Exe_AcilirVeDuzgunKapanir()
    {
        using Process surec = ExeyiBaslat();
        try
        {
            AnaPencereyiBekle(surec);
            Thread.Sleep(1000);   // acilis isleri (yukleme) bitsin

            surec.Refresh();
            StringAssert.StartsWith(surec.MainWindowTitle, "NotepadApp —", "ana pencere yerine bir mesaj kutusu acik olmamali");
            Assert.IsTrue(surec.CloseMainWindow(), "Kapat mesaji gonderilemedi.");
            Assert.IsTrue(surec.WaitForExit(15000), "NotepadApp 15 sn icinde kapanmadi.");
            Assert.AreEqual(0, surec.ExitCode);
            Assert.IsTrue(File.Exists(Path.Combine(_klasor, "logs", "notepadapp.log")), "log gecici klasore yazilmali");
        }
        finally
        {
            if (!surec.HasExited)
            {
                surec.Kill();
            }
        }
    }

    // Bozuk notlar.json ile exe cokmez: dosya notlar.bozuk-*.json olarak kenara alinir, uyari gosterilir.
    [TestMethod]
    public void Exe_BozukDosyaylaCokmez_DosyaKenaraAlinir()
    {
        File.WriteAllText(NotDosyasi, "{ bu bozuk bir dosya");
        using Process surec = ExeyiBaslat();
        try
        {
            AnaPencereyiBekle(surec);
            var sayac = Stopwatch.StartNew();
            while (Directory.GetFiles(_klasor, "notlar.bozuk-*.json").Length == 0 && sayac.ElapsedMilliseconds < 10000)
            {
                Thread.Sleep(100);
            }
            string[] bozuklar = Directory.GetFiles(_klasor, "notlar.bozuk-*.json");
            Assert.HasCount(1, bozuklar);
            Assert.AreEqual("{ bu bozuk bir dosya", File.ReadAllText(bozuklar[0]));
            Assert.IsFalse(surec.HasExited, "uygulama cokmemeli");
        }
        finally
        {
            if (!surec.HasExited)
            {
                surec.Kill();   // uyari mesaj kutusu acik: test icin zorla kapatilir
                surec.WaitForExit(5000);
            }
        }
    }

    private Process ExeyiBaslat()
    {
        string exe = Path.Combine(AppContext.BaseDirectory, "NotepadApp.exe");
        if (!File.Exists(exe))
        {
            Assert.Inconclusive($"Exe bulunamadi: {exe}");
        }
        var bilgi = new ProcessStartInfo(exe) { UseShellExecute = false };
        bilgi.Environment[UygulamaYollari.TestKlasoruDegiskeni] = _klasor;
        return Process.Start(bilgi)!;
    }

    private void AnaPencereyiBekle(Process surec)
    {
        var sayac = Stopwatch.StartNew();
        while (surec.MainWindowHandle == IntPtr.Zero && !surec.HasExited && sayac.ElapsedMilliseconds < 15000)
        {
            Thread.Sleep(100);
            surec.Refresh();
        }
        Assert.IsFalse(surec.HasExited, $"NotepadApp acilir acilmaz kapandi. Log: {_klasor}\\logs");
        Assert.AreNotEqual(IntPtr.Zero, surec.MainWindowHandle, "Pencere 15 sn icinde acilmadi.");
    }
}
