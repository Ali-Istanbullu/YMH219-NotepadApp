using Microsoft.Extensions.DependencyInjection;
using NotepadApp.Core;
using NotepadApp.WinForms.Forms;
using NotepadApp.WinForms.Platform;

namespace NotepadApp.WinForms;

// ================================================================================
//  NOTEPADAPP BASLANGIC NOKTASI ve "KOMPOZISYON KOKU"
//   1) Genel hata yakalayici ve log
//   2) Siniflar birbirine baglanir: DI container SADECE burada kurulur
//   3) Pencere acilir (notlar acilista yuklenir, kapanista kaydedilir)
// ================================================================================
internal static class Program
{
    [STAThread]
    private static void Main()
    {
        var genelHataYakalayici = new GenelHataYakalayici();
        genelHataYakalayici.Kur();

        ApplicationConfiguration.Initialize();

        using var gunlukcu = new SerilogGunlukcu(LogDosyasi());
        genelHataYakalayici.GunlukcuyuAta(gunlukcu);
        gunlukcu.Bilgi($"NotepadApp {Application.ProductVersion} açıldı.");

        try
        {
            using ServiceProvider servisler = ServisleriKur(gunlukcu, UygulamaYollari.NotDosyasi());
            Application.Run(servisler.GetRequiredService<AnaForm>());
        }
        catch (Exception hata) when (!DerlemeModu.HataAyiklamaMi)   // Debug'da debugger dursun
        {
            gunlukcu.Hata(hata, "NotepadApp baslatilamadi.");
            MessageBox.Show("NotepadApp başlatılamadı. Ayrıntı log dosyasında.", GenelHataYakalayici.Baslik,
                MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
        finally
        {
            gunlukcu.Bilgi("NotepadApp kapandı.");
        }
    }

    // ================= DI KURULUMU (hepsi Singleton: tek pencere, tek defter, tek dosya) =================
    // internal: smoke testleri ayni kayitlarla container'i kurabilsin.
    internal static ServiceProvider ServisleriKur(IGunlukcu gunlukcu, string notDosyasi)
    {
        var servisler = new ServiceCollection();

        servisler.AddSingleton(gunlukcu);
        servisler.AddSingleton<ISaat, SistemSaati>();
        servisler.AddSingleton<NotDefteri>();
        servisler.AddSingleton(s => new NotDeposu(notDosyasi, s.GetRequiredService<ISaat>()));
        servisler.AddSingleton<OtomatikKaydedici>();
        servisler.AddSingleton<AnaForm>();

        return servisler.BuildServiceProvider(new ServiceProviderOptions
        {
            ValidateOnBuild = true,
            ValidateScopes = true
        });
    }

    private static string LogDosyasi()
    {
        try
        {
            return UygulamaYollari.GunlukDosyasi();
        }
        catch (Exception hata) when (hata is IOException or UnauthorizedAccessException)
        {
            return Path.Combine(Path.GetTempPath(), "NotepadApp", "notepadapp.log");
        }
    }
}
