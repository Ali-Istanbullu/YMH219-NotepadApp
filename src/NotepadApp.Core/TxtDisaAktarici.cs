using System.Text;

namespace NotepadApp.Core;

// Bir notu duz metin (.txt) olarak yazar: baslik, kategori, tarihler, ayirici, icerik (duz metin).
// UTF-8 BOM'lu ve Windows satir sonlu (CRLF): Not Defteri ve eski programlar Turkce harfleri dogru gosterir.
public static class TxtDisaAktarici
{
    public static void Yaz(Not not, string yol)
    {
        try
        {
            using var yazici = new StreamWriter(yol, append: false, new UTF8Encoding(encoderShouldEmitUTF8Identifier: true));
            yazici.NewLine = "\r\n";
            yazici.WriteLine(not.Baslik);
            yazici.WriteLine(new string('=', Math.Min(Math.Max(not.Baslik.Length, 10), 60)));
            if (not.Kategori.Length > 0)
            {
                yazici.WriteLine($"Kategori: {not.Kategori}");
            }
            yazici.WriteLine($"Oluşturma: {not.OlusturmaTarihi.ToLocalTime():dd.MM.yyyy HH:mm}");
            yazici.WriteLine($"Düzenleme: {not.DuzenlemeTarihi.ToLocalTime():dd.MM.yyyy HH:mm}");
            yazici.WriteLine();
            foreach (string satir in not.IcerikMetin.ReplaceLineEndings("\n").Split('\n'))
            {
                yazici.WriteLine(satir);
            }
        }
        catch (Exception hata) when (hata is IOException or UnauthorizedAccessException)
        {
            throw DepoHatasi.Olustur("Dışa aktarma", yol, hata);
        }
    }

    // Basliktan gecerli bir dosya adi onerir (Windows'ta yasak karakterler '_' olur).
    public static string DosyaAdiOner(Not not)
    {
        char[] yasak = [.. Path.GetInvalidFileNameChars(), '<', '>', ':', '"', '/', '\\', '|', '?', '*'];
        var ad = new StringBuilder();
        foreach (char c in not.Baslik.Trim())
        {
            ad.Append(yasak.Contains(c) || char.IsControl(c) ? '_' : c);
        }
        string sonuc = ad.ToString().Trim('.', ' ');
        if (sonuc.Length > 80)
        {
            sonuc = sonuc[..80].TrimEnd('.', ' ');
        }
        if (sonuc.Length == 0)
        {
            sonuc = "not";
        }
        // Windows'un ayrilmis adlari (CON, PRN, AUX, NUL, COM1-9, LPT1-9) dosya adi olamaz.
        string kok = sonuc.Split('.')[0].ToUpperInvariant();
        if (kok is "CON" or "PRN" or "AUX" or "NUL" || (kok.Length == 4 && (kok.StartsWith("COM") || kok.StartsWith("LPT")) && char.IsAsciiDigit(kok[3])))
        {
            sonuc = "_" + sonuc;
        }
        return sonuc + ".txt";
    }
}
