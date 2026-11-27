using NotepadApp.Core;
using NotepadApp.WinForms.Platform;

namespace NotepadApp.WinForms;

// O2 (otomatik kaydetme): NotDefteri her degistiginde (ekle, sil, editorden gelen guncelleme) notlar dosyaya yazilir.
// Yazarken her tusta degil: editor degisikligi 1 sn durunca NotDefteri'ne uygulanir (AnaForm), o an kaydedilir.
// Kaydet() elle de cagrilir (Ctrl+S, kapanis). Kayit basarisizsa notlar bellekte kalir, KaydedilmemisVar = true;
// bir sonraki degisiklikte ya da Ctrl+S'te tekrar denenir.
// Acilista dosya OKUNAMADIYSA (izin yok gibi) Etkin = false: bos listeyi kaydedip mevcut dosyanin uzerine yazmasin.
public sealed class OtomatikKaydedici
{
    private readonly NotDefteri _defter;
    private readonly NotDeposu _depo;
    private readonly ISaat _saat;
    private readonly IGunlukcu _gunlukcu;

    public OtomatikKaydedici(NotDefteri defter, NotDeposu depo, ISaat saat, IGunlukcu gunlukcu)
    {
        _defter = defter;
        _depo = depo;
        _saat = saat;
        _gunlukcu = gunlukcu;
        _defter.Degisti += () =>
        {
            KaydedilmemisVar = true;
            if (Etkin)
            {
                Kaydet();
            }
        };
    }

    // Kayit sonucu (arayuz durum cubugunda gosterir). Hata: null ise basarili.
    public event Action<DateTimeOffset, DepoHatasi?>? Kaydedildi;

    public bool Etkin { get; set; } = true;

    public bool KaydedilmemisVar { get; private set; }

    public bool Kaydet()
    {
        try
        {
            _depo.Kaydet(_defter.Notlar);
        }
        catch (DepoHatasi hata)
        {
            KaydedilmemisVar = true;
            _gunlukcu.Hata(hata, "Notlar kaydedilemedi.");
            Kaydedildi?.Invoke(_saat.Simdi, hata);
            return false;
        }
        KaydedilmemisVar = false;
        Etkin = true;   // elle basarili kayit: dosya artik bizim
        Kaydedildi?.Invoke(_saat.Simdi, null);
        return true;
    }

    // Yukleme sonrasi (dosyadaki zaten kayitli): degisiklik yok sayilir.
    public void TemizIsaretle() => KaydedilmemisVar = false;
}
