using System.Globalization;

namespace NotepadApp.Core;

// Notlarin bellekteki koleksiyonu (List<Not>) ve islemleri: ekle, guncelle, sil, ara, kategoriler.
// Her degisiklikte Degisti olayi gelir (otomatik kaydetme bunu dinler). Dosyayi bilmez (NotDeposu'nun isi).
// Tek thread'den (arayuz) kullanilir.
public sealed class NotDefteri
{
    private static readonly CultureInfo Turkce = CultureInfo.GetCultureInfo("tr-TR");
    private static readonly CompareOptions AramaSecenekleri = CompareOptions.IgnoreCase | CompareOptions.IgnoreNonSpace;

    private readonly List<Not> _notlar = [];
    private readonly ISaat _saat;

    public NotDefteri(ISaat saat)
    {
        _saat = saat;
    }

    public event Action? Degisti;

    public IReadOnlyList<Not> Notlar => _notlar;

    public Not Ekle(NotIcerigi icerik)
    {
        DateTimeOffset simdi = _saat.Simdi;
        var not = new Not(Guid.NewGuid(), icerik, simdi, simdi);
        _notlar.Add(not);
        Degisti?.Invoke();
        return not;
    }

    // Icerik gercekten degistiyse gunceller, duzenleme tarihini yeniler ve true doner. Ayniysa hicbir sey yapmaz
    // (tarih bosuna degismez, gereksiz kayit olmaz).
    public bool Guncelle(Guid id, NotIcerigi icerik)
    {
        Not not = Bul(id);
        if (not.Icerik == icerik.Temizle())
        {
            return false;
        }
        not.Degistir(icerik, _saat.Simdi);
        Degisti?.Invoke();
        return true;
    }

    public void Sil(Guid id)
    {
        _notlar.Remove(Bul(id));
        Degisti?.Invoke();
    }

    // Arama: baslikta veya duz metinde gecen (Turkce buyuk/kucuk harf ve aksan farki yok sayilir: "ISIK" -> "ışık").
    // Kategori bos/null ise hepsi. Sonuc: en son duzenlenen en ustte.
    public IReadOnlyList<Not> Ara(string? metin, string? kategori)
    {
        string aranan = (metin ?? "").Trim();
        string kat = (kategori ?? "").Trim();
        return _notlar
            .Where(n => kat.Length == 0 || Esit(n.Kategori, kat))
            .Where(n => aranan.Length == 0 || Icerir(n.Baslik, aranan) || Icerir(n.IcerikMetin, aranan))
            .OrderByDescending(n => n.DuzenlemeTarihi)
            .ThenBy(n => n.Baslik, StringComparer.Create(Turkce, ignoreCase: true))
            .ToList();
    }

    // Kullanilan kategoriler (bos olmayan, tekrar etmeyen, Turkce alfabetik).
    public IReadOnlyList<string> Kategoriler() => _notlar
        .Select(n => n.Kategori)
        .Where(k => k.Length > 0)
        .Distinct(StringComparer.Create(Turkce, ignoreCase: true))
        .Order(StringComparer.Create(Turkce, ignoreCase: true))
        .ToList();

    // Dosyadan/yedekten okunan notlarla tum listeyi degistirir.
    public void HepsiniDegistir(IEnumerable<Not> notlar)
    {
        _notlar.Clear();
        _notlar.AddRange(notlar);
        Degisti?.Invoke();
    }

    public Not Bul(Guid id) =>
        _notlar.Find(n => n.Id == id) ?? throw new KeyNotFoundException($"Not bulunamadi: {id}");   // bug: arayuz olmayan notu vermez

    private static bool Icerir(string metin, string aranan) => Turkce.CompareInfo.IndexOf(metin, aranan, AramaSecenekleri) >= 0;

    private static bool Esit(string a, string b) => Turkce.CompareInfo.Compare(a, b, AramaSecenekleri) == 0;
}
