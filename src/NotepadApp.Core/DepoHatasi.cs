namespace NotepadApp.Core;

// Beklenen dosya hatalari (izin yok, disk dolu, dosya kilitli, gecersiz yedek dosyasi...). Mesaj kullaniciya aynen
// gosterilir ve ne yapilacagini soyler. Bug'lar bu turle sarilmaz.
public sealed class DepoHatasi : Exception
{
    public DepoHatasi(string mesaj, Exception? ic = null) : base(mesaj, ic)
    {
    }

    // Dosya islemi hatasini Turkce, anlasilir mesaja cevirir.
    internal static DepoHatasi Olustur(string islem, string yol, Exception hata)
    {
        string neden = hata switch
        {
            UnauthorizedAccessException => "Erişim izni yok (dosya salt okunur olabilir ya da klasöre yazma izni yok).",
            DirectoryNotFoundException => "Klasör bulunamadı.",
            FileNotFoundException => "Dosya bulunamadı.",
            PathTooLongException => "Dosya yolu çok uzun.",
            IOException io when (io.HResult & 0xFFFF) is 0x70 or 0x27 => "Diskte yer yok.",
            IOException io when (io.HResult & 0xFFFF) is 0x20 or 0x21 => "Dosya başka bir program tarafından kullanılıyor.",
            _ => hata.Message
        };
        return new DepoHatasi($"{islem} başarısız: {yol}\n{neden}", hata);
    }
}
