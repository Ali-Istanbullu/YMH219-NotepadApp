namespace NotepadApp.WinForms.Platform;

// Log yazma sozlesmesi (uygulamasi SerilogGunlukcu). Not basliklari ve icerikleri loglanmaz.
public interface IGunlukcu
{
    void Bilgi(string mesaj);
    void Uyari(string mesaj);
    void Hata(Exception hata, string mesaj);
}
