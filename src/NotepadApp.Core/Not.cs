namespace NotepadApp.Core;

// Bir not. Alanlari sadece NotDefteri degistirir (disaridan okunur): boylece her degisiklikte duzenleme tarihi
// guncellenir ve "Degisti" olayi kacmaz.
// IcerikRtf: RichTextBox'in bicimli icerigi (kalin/italik/alti cizili). IcerikMetin: ayni icerigin duz metni
// (arama ve .txt disa aktarma bunu kullanir; Core RTF cozmez).
public sealed class Not
{
    internal Not(Guid id, NotIcerigi icerik, DateTimeOffset olusturma, DateTimeOffset duzenleme)
    {
        Id = id;
        OlusturmaTarihi = olusturma;
        DuzenlemeTarihi = duzenleme;
        Uygula(icerik);
    }

    public Guid Id { get; }
    public string Baslik { get; private set; } = "";
    public string IcerikRtf { get; private set; } = "";
    public string IcerikMetin { get; private set; } = "";
    public string Kategori { get; private set; } = "";
    public DateTimeOffset OlusturmaTarihi { get; }
    public DateTimeOffset DuzenlemeTarihi { get; private set; }

    public NotIcerigi Icerik => new(Baslik, IcerikRtf, IcerikMetin, Kategori);

    internal void Degistir(NotIcerigi icerik, DateTimeOffset zaman)
    {
        Uygula(icerik);
        DuzenlemeTarihi = zaman;
    }

    private void Uygula(NotIcerigi icerik)
    {
        NotIcerigi temiz = icerik.Temizle();
        Baslik = temiz.Baslik;
        IcerikRtf = temiz.IcerikRtf;
        IcerikMetin = temiz.IcerikMetin;
        Kategori = temiz.Kategori;
    }
}

// Notun kullanicinin degistirebildigi kismi (ekleme ve guncellemede arayuzden gelir).
public sealed record NotIcerigi(string Baslik, string IcerikRtf, string IcerikMetin, string Kategori)
{
    public const string BasliksizAd = "Başlıksız not";
    public const int EnUzunBaslik = 200;
    public const int EnUzunKategori = 50;

    public static NotIcerigi Bos => new("", "", "", "");

    // Baslik ve kategori kirpilir; bos baslik "Başlıksız not" olur; cok uzunsa kesilir. null gelirse bos sayilir.
    internal NotIcerigi Temizle()
    {
        string baslik = (Baslik ?? "").Trim();
        if (baslik.Length == 0)
        {
            baslik = BasliksizAd;
        }
        string kategori = (Kategori ?? "").Trim();
        return new NotIcerigi(
            Kes(baslik, EnUzunBaslik),
            IcerikRtf ?? "",
            IcerikMetin ?? "",
            Kes(kategori, EnUzunKategori));
    }

    private static string Kes(string metin, int uzunluk) => metin.Length <= uzunluk ? metin : metin[..uzunluk].TrimEnd();
}
