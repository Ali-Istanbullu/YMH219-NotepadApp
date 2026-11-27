using System.Diagnostics;
using NotepadApp.Core;
using NotepadApp.WinForms.Platform;

namespace NotepadApp.WinForms.Forms;

// Ana pencere (Ali karari): solda arama + kategori filtresi + not listesi, sagda editor
// (baslik, kategori, B/I/U, icerik, tarihler), ustte menu, altta durum cubugu.
// Duzenleme akisi: editordeki her degisiklik 1 sn bekletilir (yazarken her tusta kayit olmasin), sonra
// NotDefteri.Guncelle ile nota uygulanir; NotDefteri.Degisti -> OtomatikKaydedici dosyaya yazar.
// Not degistirmeden, eklemeden, silmeden, disa aktarmadan, Ctrl+S'ten ve kapanmadan once bekleyen degisiklik
// hemen uygulanir: hicbir yazi kaybolmaz.
internal sealed class AnaForm : Form
{
    private const string TumKategoriler = "(Tüm kategoriler)";
    private const string YeniNotBasligi = "Yeni not";

    private readonly NotDefteri _defter;
    private readonly NotDeposu _depo;
    private readonly OtomatikKaydedici _kaydedici;
    private readonly IGunlukcu _gunlukcu;

    // Sol
    private readonly TextBox _arama = new() { Dock = DockStyle.Top, PlaceholderText = "Ara (başlık veya içerik)" };
    private readonly ComboBox _kategoriFiltresi = new() { Dock = DockStyle.Top, DropDownStyle = ComboBoxStyle.DropDownList };
    private readonly ListView _liste = new()
    {
        Dock = DockStyle.Fill, View = View.Details, FullRowSelect = true, MultiSelect = false, HideSelection = false,
        HeaderStyle = ColumnHeaderStyle.Nonclickable
    };
    private readonly Button _yeniNot = new() { Text = "+ Yeni not", AutoSize = true, MinimumSize = new Size(110, 32) };
    private readonly Button _sil = new() { Text = "Sil", AutoSize = true, MinimumSize = new Size(80, 32) };

    // Sag (editor)
    private readonly TextBox _baslik = new() { Dock = DockStyle.Fill, MaxLength = NotIcerigi.EnUzunBaslik, PlaceholderText = "Başlık" };
    private readonly ComboBox _kategori = new() { Dock = DockStyle.Fill, DropDownStyle = ComboBoxStyle.DropDown, MaxLength = NotIcerigi.EnUzunKategori };
    private readonly ToolStripButton _kalin = new("K") { CheckOnClick = false, ToolTipText = "Kalın (Ctrl+B)", Font = new Font("Segoe UI", 9.75f, FontStyle.Bold) };
    private readonly ToolStripButton _italik = new("T") { ToolTipText = "İtalik (Ctrl+I)", Font = new Font("Segoe UI", 9.75f, FontStyle.Italic) };
    private readonly ToolStripButton _alticizili = new("A") { ToolTipText = "Altı çizili (Ctrl+U)", Font = new Font("Segoe UI", 9.75f, FontStyle.Underline) };
    private readonly RichTextBox _icerik = new() { Dock = DockStyle.Fill, AcceptsTab = true, DetectUrls = false, EnableAutoDragDrop = false, BorderStyle = BorderStyle.FixedSingle };
    private readonly Label _tarihler = new() { Dock = DockStyle.Fill, AutoSize = true, ForeColor = SystemColors.GrayText, Padding = new Padding(0, 4, 0, 0) };
    private readonly Label _bosMesaj = new()
    {
        Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleCenter, ForeColor = SystemColors.GrayText,
        Text = "Soldan bir not seçin ya da \"+ Yeni not\" ile başlayın."
    };
    private readonly TableLayoutPanel _editor = new() { Dock = DockStyle.Fill, ColumnCount = 2, Padding = new Padding(8) };

    // Durum cubugu
    private readonly ToolStripStatusLabel _notSayisi = new();
    private readonly ToolStripStatusLabel _kayitDurumu = new() { Spring = true, TextAlign = ContentAlignment.MiddleRight };

    // Menu ogeleri (secili not yokken kapanir)
    private readonly ToolStripMenuItem _disaAktarMenu = new("Seçili notu .txt olarak dışa aktar...") { ShortcutKeys = Keys.Control | Keys.E };
    private readonly ToolStripMenuItem _silMenu = new("Seçili notu sil");

    // 1 sn duraksama: bekleyen editor degisikligi bu surede baska tusa basilmazsa nota uygulanir.
    private readonly System.Windows.Forms.Timer _duzenlemeZamanlayici = new() { Interval = 1000 };

    private Guid? _seciliId;
    private bool _bekleyenDuzenleme;
    private bool _editorDolduruluyor;    // editoru kod dolduruyorsa TextChanged "kullanici yazdi" sayilmaz
    private bool _listeYenileniyor;      // liste kodla yenilenirken secim olayi islenmez
    private bool _sonKayitHatali;        // ardisik kayit hatalarinda mesaj kutusu bir kez acilir
    private bool _kategorileriDolduruyor; // filtre kutusu kodla dolduruluyorken "kullanici filtreyi degistirdi" sayilmaz

    public AnaForm(NotDefteri defter, NotDeposu depo, OtomatikKaydedici kaydedici, IGunlukcu gunlukcu)
    {
        _defter = defter;
        _depo = depo;
        _kaydedici = kaydedici;
        _gunlukcu = gunlukcu;

        Text = "NotepadApp — Not Defteri";
        Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        AutoScaleDimensions = new SizeF(96F, 96F);
        AutoScaleMode = AutoScaleMode.Dpi;
        Font = new Font("Segoe UI", 9.75f);
        Size = new Size(1100, 700);
        MinimumSize = new Size(760, 480);
        StartPosition = FormStartPosition.CenterScreen;
        KeyPreview = true;

        Controls.Add(EditorPaneli());
        Controls.Add(SolPanel());
        Controls.Add(DurumCubugu());
        Controls.Add(MenuyuKur());

        _defter.Degisti += () => { ListeyiYenile(); KategorileriYenile(); };
        _kaydedici.Kaydedildi += KayitSonucu;
        _duzenlemeZamanlayici.Tick += (_, _) => BekleyenDuzenlemeyiUygula();
        Load += (_, _) => EkranaSigdir(this);
        Shown += (_, _) => NotlariYukle();
        FormClosing += Kapaniyor;
        KeyDown += KisayolTuslari;

        EditoruGoster(null);
    }

    // ============================ Yerlesim ============================

    private MenuStrip MenuyuKur()
    {
        var yeni = new ToolStripMenuItem("Yeni not", null, (_, _) => YeniNot()) { ShortcutKeys = Keys.Control | Keys.N };
        var kaydet = new ToolStripMenuItem("Kaydet", null, (_, _) => ElleKaydet()) { ShortcutKeys = Keys.Control | Keys.S };
        var yenidenYukle = new ToolStripMenuItem("Diskten yeniden yükle", null, (_, _) => DisktenYenidenYukle());
        var yedegiKaydet = new ToolStripMenuItem("Yedeği kaydet...", null, (_, _) => YedegiKaydet());
        var yedektenYukle = new ToolStripMenuItem("Yedekten yükle...", null, (_, _) => YedektenYukle());
        var klasoruAc = new ToolStripMenuItem("Not klasörünü aç", null, (_, _) => KlasoruAc());
        var cikis = new ToolStripMenuItem("Çıkış", null, (_, _) => Close());
        _disaAktarMenu.Click += (_, _) => DisaAktar();
        _silMenu.Click += (_, _) => SeciliNotuSil();

        var dosya = new ToolStripMenuItem("Dosya");
        dosya.DropDownItems.AddRange([yeni, kaydet, yenidenYukle, new ToolStripSeparator(), _disaAktarMenu,
            new ToolStripSeparator(), yedegiKaydet, yedektenYukle, klasoruAc, new ToolStripSeparator(), cikis]);
        var duzen = new ToolStripMenuItem("Düzen");
        duzen.DropDownItems.AddRange([_silMenu, new ToolStripSeparator(),
            new ToolStripMenuItem("Kalın", null, (_, _) => BicimDegistir(FontStyle.Bold)) { ShortcutKeyDisplayString = "Ctrl+B" },
            new ToolStripMenuItem("İtalik", null, (_, _) => BicimDegistir(FontStyle.Italic)) { ShortcutKeyDisplayString = "Ctrl+I" },
            new ToolStripMenuItem("Altı çizili", null, (_, _) => BicimDegistir(FontStyle.Underline)) { ShortcutKeyDisplayString = "Ctrl+U" },
            new ToolStripSeparator(),
            new ToolStripMenuItem("Ara", null, (_, _) => _arama.Focus()) { ShortcutKeys = Keys.Control | Keys.F }]);
        var menu = new MenuStrip();
        menu.Items.AddRange([dosya, duzen]);
        MainMenuStrip = menu;
        return menu;
    }

    private Control SolPanel()
    {
        _liste.Columns.Add("Başlık");
        _liste.Columns.Add("Kategori");
        _liste.Columns.Add("Düzenleme");
        _liste.Resize += (_, _) => SutunlariAyarla();   // sutunlar DPI ile olceklenmez: genislik burada hesaplanir
        var dugmeler = new FlowLayoutPanel { Dock = DockStyle.Bottom, AutoSize = true, Padding = new Padding(0, 6, 0, 0) };
        dugmeler.Controls.AddRange([_yeniNot, _sil]);
        var aralik = new Panel { Dock = DockStyle.Top, Height = 6 };
        var aralik2 = new Panel { Dock = DockStyle.Top, Height = 6 };

        var panel = new Panel { Dock = DockStyle.Left, Width = 390, Padding = new Padding(8) };
        // Dock sirasi: once eklenen en altta yerlesir; Fill en son eklenir.
        panel.Controls.Add(_liste);
        panel.Controls.Add(aralik2);
        panel.Controls.Add(_kategoriFiltresi);
        panel.Controls.Add(aralik);
        panel.Controls.Add(_arama);
        panel.Controls.Add(dugmeler);
        _liste.BringToFront();

        _arama.TextChanged += (_, _) => FiltreDegisti();
        _kategoriFiltresi.SelectedIndexChanged += (_, _) => FiltreDegisti();
        _liste.SelectedIndexChanged += (_, _) => ListeSecimiDegisti();
        _liste.KeyDown += (_, e) =>
        {
            if (e.KeyCode == Keys.Delete)
            {
                SeciliNotuSil();
                e.Handled = true;
            }
        };
        _yeniNot.Click += (_, _) => YeniNot();
        _sil.Click += (_, _) => SeciliNotuSil();
        return panel;
    }

    private Control EditorPaneli()
    {
        _editor.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        _editor.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        _editor.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        _editor.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        _editor.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        _editor.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        _editor.RowStyles.Add(new RowStyle(SizeType.AutoSize));

        _editor.Controls.Add(Etiket("Başlık:"), 0, 0);
        _editor.Controls.Add(_baslik, 1, 0);
        _editor.Controls.Add(Etiket("Kategori:"), 0, 1);
        _editor.Controls.Add(_kategori, 1, 1);
        var araclar = new ToolStrip { GripStyle = ToolStripGripStyle.Hidden, Dock = DockStyle.Fill, BackColor = SystemColors.Control };
        araclar.Items.AddRange([_kalin, _italik, _alticizili]);
        _editor.Controls.Add(araclar, 0, 2);
        _editor.SetColumnSpan(araclar, 2);
        _editor.Controls.Add(_icerik, 0, 3);
        _editor.SetColumnSpan(_icerik, 2);
        _editor.Controls.Add(_tarihler, 0, 4);
        _editor.SetColumnSpan(_tarihler, 2);

        _baslik.TextChanged += (_, _) => EditorDegisti();
        _kategori.TextChanged += (_, _) => EditorDegisti();
        _icerik.TextChanged += (_, _) => EditorDegisti();
        _icerik.SelectionChanged += (_, _) => BicimDugmeleriniGuncelle();
        _icerik.KeyDown += IcerikTusu;
        _kalin.Click += (_, _) => BicimDegistir(FontStyle.Bold);
        _italik.Click += (_, _) => BicimDegistir(FontStyle.Italic);
        _alticizili.Click += (_, _) => BicimDegistir(FontStyle.Underline);

        var kap = new Panel { Dock = DockStyle.Fill };
        kap.Controls.Add(_editor);
        kap.Controls.Add(_bosMesaj);
        return kap;
    }

    private StatusStrip DurumCubugu()
    {
        var cubuk = new StatusStrip();
        cubuk.Items.AddRange([_notSayisi, _kayitDurumu]);
        return cubuk;
    }

    private static Label Etiket(string metin) => new() { Text = metin, AutoSize = true, Anchor = AnchorStyles.Left, Margin = new Padding(0, 6, 6, 6) };

    // ============================ Yukleme / kaydetme ============================

    private void NotlariYukle()
    {
        _kaydedici.Etkin = false;   // yuklenen notlar zaten diskte: tekrar yazma
        YuklemeSonucu sonuc;
        try
        {
            sonuc = _depo.Yukle();
        }
        catch (DepoHatasi hata)
        {
            // Dosya var ama okunamiyor (izin, kilit): bos listeyle acilir, OTOMATIK KAYIT KAPALI kalir ki mevcut dosyanin
            // uzerine bos liste yazilmasin. "Diskten yeniden yükle" ile tekrar denenebilir.
            _gunlukcu.Hata(hata, "Notlar yuklenemedi.");
            KayitDurumunuGoster("✗ Notlar yüklenemedi, otomatik kaydetme kapalı", hata: true);
            Uyar(hata.Message + "\n\nOtomatik kaydetme, notlar yüklenene kadar kapalı. Sorunu giderip " +
                "Dosya → Diskten yeniden yükle'yi deneyin.", MessageBoxIcon.Error);
            return;
        }

        EditoruGoster(null);
        _defter.HepsiniDegistir(sonuc.Notlar);
        _kaydedici.TemizIsaretle();
        _kaydedici.Etkin = true;
        _gunlukcu.Bilgi($"{sonuc.Notlar.Count} not yuklendi ({sonuc.Durum}).");
        switch (sonuc.Durum)
        {
            case YuklemeDurumu.Yuklendi:
            case YuklemeDurumu.DosyaYok:
                KayitDurumunuGoster(sonuc.Durum == YuklemeDurumu.DosyaYok ? "Yeni not defteri" : $"{sonuc.Notlar.Count} not yüklendi", hata: false);
                break;
            case YuklemeDurumu.YedektenYuklendi:
                _kaydedici.Kaydet();   // asil dosya yeniden olussun
                Bilgilendir($"Not dosyası bulunamadı; son yedekten ({Path.GetFileName(sonuc.Ek)}) {sonuc.Notlar.Count} not yüklendi.");
                break;
            case YuklemeDurumu.BozukDosyaKenaraAlindi:
                Uyar("Not dosyası bozuk olduğu için okunamadı. Silinmedi, şu adla kenara alındı:\n" + sonuc.Ek +
                    "\n\nBoş not defteriyle devam ediliyor. Önceki kayıt varsa \"" + Path.GetFileName(_depo.YedekYolu) +
                    "\" dosyasını Dosya → Yedekten yükle ile açabilirsiniz.", MessageBoxIcon.Warning);
                break;
        }
        if (_defter.Notlar.Count > 0)
        {
            NotuSec(_defter.Ara(null, null)[0].Id);
        }
    }

    private void ElleKaydet()
    {
        BekleyenDuzenlemeyiUygula();
        if (!_kaydedici.Etkin && !DiskeYazmayiOnayla())
        {
            return;
        }
        _kaydedici.Kaydet();   // hata mesaji KayitSonucu'nda
    }

    // Acilista dosya okunamadiysa otomatik kayit kapali: diske yazmadan once kullaniciya sorulur.
    // Yazilirsa eski dosya File.Replace ile ".bak" olarak kalir (kaybolmaz).
    private bool DiskeYazmayiOnayla() => Onayla(
        "Not dosyası açılışta okunamamıştı. Şimdi kaydederseniz bu penceredeki notlar yazılır; diskteki eski dosya \"" +
        Path.GetFileName(_depo.YedekYolu) + "\" olarak saklanır. Kaydedilsin mi?");

    // OtomatikKaydedici'den: basarili ya da hatali kayit.
    private void KayitSonucu(DateTimeOffset zaman, DepoHatasi? hata)
    {
        if (hata is null)
        {
            _sonKayitHatali = false;
            KayitDurumunuGoster($"✓ Kaydedildi {zaman.ToLocalTime():HH:mm:ss}", hata: false);
            return;
        }
        bool ilkHata = !_sonKayitHatali;
        _sonKayitHatali = true;
        KayitDurumunuGoster($"✗ Kaydedilemedi {zaman.ToLocalTime():HH:mm:ss} — notlar bellekte, tekrar denenecek", hata: true);
        if (ilkHata)
        {
            Uyar(hata.Message + "\n\nNotlarınız kaybolmadı (bellekte). Bir sonraki değişiklikte ya da Ctrl+S ile tekrar denenecek.",
                MessageBoxIcon.Error);
        }
    }

    private void DisktenYenidenYukle()
    {
        BekleyenDuzenlemeyiUygula();
        if (_kaydedici.KaydedilmemisVar && !Onayla("Kaydedilemeyen değişiklikler var. Diskteki son kayıt yüklenirse bunlar kaybolur. Devam edilsin mi?"))
        {
            return;
        }
        Guid? onceki = _seciliId;
        NotlariYukle();
        if (onceki is { } id && _defter.Notlar.Any(n => n.Id == id))
        {
            NotuSec(id);
        }
    }

    private void YedegiKaydet()
    {
        BekleyenDuzenlemeyiUygula();
        using var pencere = new SaveFileDialog
        {
            Title = "Notların yedeğini kaydet",
            Filter = "Not yedeği (*.json)|*.json",
            FileName = $"notlar-yedek-{DateTime.Now:yyyyMMdd-HHmm}.json",
            InitialDirectory = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments)
        };
        if (pencere.ShowDialog(this) != DialogResult.OK)
        {
            return;
        }
        try
        {
            _depo.YedegiKaydet(_defter.Notlar, pencere.FileName);
            KayitDurumunuGoster($"✓ Yedek kaydedildi: {Path.GetFileName(pencere.FileName)}", hata: false);
        }
        catch (DepoHatasi hata)
        {
            _gunlukcu.Hata(hata, "Yedek kaydedilemedi.");
            Uyar(hata.Message, MessageBoxIcon.Error);
        }
    }

    private void YedektenYukle()
    {
        BekleyenDuzenlemeyiUygula();
        using var pencere = new OpenFileDialog
        {
            Title = "Yedekten yükle",
            Filter = "Not yedeği (*.json;*.bak)|*.json;*.bak|Tüm dosyalar (*.*)|*.*",
            InitialDirectory = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments)
        };
        if (pencere.ShowDialog(this) != DialogResult.OK)
        {
            return;
        }
        IReadOnlyList<Not> notlar;
        try
        {
            notlar = _depo.YedektenOku(pencere.FileName);
        }
        catch (DepoHatasi hata)
        {
            _gunlukcu.Hata(hata, "Yedek okunamadi.");
            Uyar(hata.Message, MessageBoxIcon.Error);
            return;
        }
        if (!Onayla($"Şu anki {_defter.Notlar.Count} not, yedekteki {notlar.Count} notla DEĞİŞTİRİLECEK.\n" +
            $"Şu anki hâli \"{Path.GetFileName(_depo.YedekYolu)}\" olarak saklanır. Devam edilsin mi?"))
        {
            return;
        }
        EditoruGoster(null);
        _defter.HepsiniDegistir(notlar);   // Degisti -> otomatik kayit (onceki dosya .bak olur)
        _gunlukcu.Bilgi($"Yedekten {notlar.Count} not yuklendi.");
        if (notlar.Count > 0)
        {
            NotuSec(_defter.Ara(null, null)[0].Id);
        }
    }

    private void KlasoruAc()
    {
        string klasor = Path.GetDirectoryName(Path.GetFullPath(_depo.DosyaYolu))!;
        Directory.CreateDirectory(klasor);
        Process.Start(new ProcessStartInfo("explorer.exe", $"\"{klasor}\"") { UseShellExecute = true });
    }

    private void Kapaniyor(object? sender, FormClosingEventArgs e)
    {
        _duzenlemeZamanlayici.Stop();
        BekleyenDuzenlemeyiUygula();
        if (!_kaydedici.KaydedilmemisVar)
        {
            return;
        }
        if (!_kaydedici.Etkin && !DiskeYazmayiOnayla())
        {
            return;   // kullanici diske yazilmasin dedi: kaydetmeden cikilir
        }
        if (_kaydedici.Kaydet())
        {
            return;
        }
        if (!Onayla("Notlar kaydedilemedi; çıkarsanız son değişiklikler kaybolur. Yine de çıkılsın mı?"))
        {
            e.Cancel = true;
        }
    }

    // ============================ Not islemleri ============================

    private void YeniNot()
    {
        BekleyenDuzenlemeyiUygula();
        string kategori = _kategoriFiltresi.SelectedIndex > 0 ? (string)_kategoriFiltresi.SelectedItem! : "";
        _arama.Text = "";   // yeni not filtrede kaybolmasin
        Not not = _defter.Ekle(new NotIcerigi(YeniNotBasligi, "", "", kategori));
        NotuSec(not.Id);
        _baslik.Focus();
        _baslik.SelectAll();
    }

    private void SeciliNotuSil()
    {
        if (_seciliId is not { } id)
        {
            return;
        }
        BekleyenDuzenlemeyiUygula();
        Not not = _defter.Bul(id);
        if (!Onayla($"\"{not.Baslik}\" silinsin mi?"))
        {
            return;
        }
        int sira = _liste.SelectedIndices.Count > 0 ? _liste.SelectedIndices[0] : 0;
        EditoruGoster(null);
        _defter.Sil(id);
        if (_liste.Items.Count > 0)
        {
            NotuSec((Guid)_liste.Items[Math.Min(sira, _liste.Items.Count - 1)].Tag!);
        }
    }

    private void DisaAktar()
    {
        if (_seciliId is not { } id)
        {
            return;
        }
        BekleyenDuzenlemeyiUygula();
        Not not = _defter.Bul(id);
        using var pencere = new SaveFileDialog
        {
            Title = "Notu .txt olarak dışa aktar",
            Filter = "Metin dosyası (*.txt)|*.txt",
            FileName = TxtDisaAktarici.DosyaAdiOner(not),
            InitialDirectory = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments)
        };
        if (pencere.ShowDialog(this) != DialogResult.OK)
        {
            return;
        }
        try
        {
            TxtDisaAktarici.Yaz(not, pencere.FileName);
            KayitDurumunuGoster($"✓ Dışa aktarıldı: {Path.GetFileName(pencere.FileName)}", hata: false);
        }
        catch (DepoHatasi hata)
        {
            _gunlukcu.Hata(hata, "Disa aktarilamadi.");
            Uyar(hata.Message, MessageBoxIcon.Error);
        }
    }

    // ============================ Liste ============================

    private void ListeyiYenile()
    {
        string? kategori = _kategoriFiltresi.SelectedIndex > 0 ? (string)_kategoriFiltresi.SelectedItem! : null;
        IReadOnlyList<Not> notlar = _defter.Ara(_arama.Text, kategori);
        _listeYenileniyor = true;
        _liste.BeginUpdate();
        try
        {
            _liste.Items.Clear();
            foreach (Not not in notlar)
            {
                var satir = new ListViewItem(not.Baslik) { Tag = not.Id };
                satir.SubItems.Add(not.Kategori);
                satir.SubItems.Add(not.DuzenlemeTarihi.ToLocalTime().ToString("dd.MM.yyyy HH:mm"));
                _liste.Items.Add(satir);
                if (not.Id == _seciliId)
                {
                    satir.Selected = true;
                    satir.Focused = true;
                }
            }
        }
        finally
        {
            _liste.EndUpdate();
            _listeYenileniyor = false;
        }
        _notSayisi.Text = notlar.Count == _defter.Notlar.Count
            ? $"{_defter.Notlar.Count} not"
            : $"{notlar.Count} / {_defter.Notlar.Count} not gösteriliyor";
    }

    // Arama/kategori degisti: acik not artik listede yoksa ilk sonuc acilir, sonuc yoksa editor bosalir
    // (Ali'nin denemesi: filtrede gorunmeyen not sagda acik kaliyordu). Sadece kullanici filtreyi degistirince;
    // yazarken notun kategorisi degisip filtreden cikarsa editor yerinde kalir.
    private void FiltreDegisti()
    {
        if (_kategorileriDolduruyor)
        {
            return;
        }
        BekleyenDuzenlemeyiUygula();
        ListeyiYenile();
        bool aciNotListede = _liste.Items.Cast<ListViewItem>().Any(s => (Guid)s.Tag! == _seciliId);
        if (aciNotListede)
        {
            return;
        }
        if (_liste.Items.Count > 0)
        {
            NotuSec((Guid)_liste.Items[0].Tag!);
        }
        else
        {
            EditoruGoster(null);
        }
    }

    private void SutunlariAyarla()
    {
        int kategori = LogicalToDeviceUnits(85), tarih = LogicalToDeviceUnits(115);
        _liste.Columns[1].Width = kategori;
        _liste.Columns[2].Width = tarih;
        _liste.Columns[0].Width = Math.Max(LogicalToDeviceUnits(80), _liste.ClientSize.Width - kategori - tarih - 2);
    }

    private void KategorileriYenile()
    {
        IReadOnlyList<string> kategoriler = _defter.Kategoriler();
        string? secili = _kategoriFiltresi.SelectedIndex > 0 ? (string)_kategoriFiltresi.SelectedItem! : null;
        _kategorileriDolduruyor = true;
        _kategoriFiltresi.BeginUpdate();
        _kategoriFiltresi.Items.Clear();
        _kategoriFiltresi.Items.Add(TumKategoriler);
        foreach (string k in kategoriler)
        {
            _kategoriFiltresi.Items.Add(k);
        }
        int sira = secili is null ? 0 : _kategoriFiltresi.Items.IndexOf(secili);
        _kategoriFiltresi.SelectedIndex = sira < 0 ? 0 : sira;
        _kategoriFiltresi.EndUpdate();
        _kategorileriDolduruyor = false;
        if (sira < 0)
        {
            ListeyiYenile();   // secili kategori artik yok: "Tum kategoriler"e donuldu
        }

        // Editordeki kategori kutusu: liste guncellenir, yazilan metin korunur.
        bool onceki = _editorDolduruluyor;
        _editorDolduruluyor = true;
        string yazilan = _kategori.Text;
        int imlec = _kategori.SelectionStart;
        _kategori.BeginUpdate();
        _kategori.Items.Clear();
        _kategori.Items.AddRange([.. kategoriler]);
        _kategori.EndUpdate();
        if (_kategori.Text != yazilan)
        {
            _kategori.Text = yazilan;
            _kategori.SelectionStart = Math.Min(imlec, yazilan.Length);
        }
        _editorDolduruluyor = onceki;
    }

    private void ListeSecimiDegisti()
    {
        if (_listeYenileniyor)
        {
            return;
        }
        if (_liste.SelectedItems.Count == 0)
        {
            return;   // bos alana tiklandi: acik not kalir
        }
        var id = (Guid)_liste.SelectedItems[0].Tag!;
        if (id == _seciliId)
        {
            return;
        }
        BekleyenDuzenlemeyiUygula();
        NotuSec(id);
    }

    private void NotuSec(Guid id)
    {
        EditoruGoster(_defter.Bul(id));
        ListeyiYenile();
        if (_liste.SelectedItems.Count > 0)
        {
            _liste.SelectedItems[0].EnsureVisible();
        }
    }

    // ============================ Editor ============================

    private void EditoruGoster(Not? not)
    {
        _duzenlemeZamanlayici.Stop();
        _bekleyenDuzenleme = false;
        _seciliId = not?.Id;
        _editorDolduruluyor = true;
        try
        {
            _editor.Visible = not is not null;
            _bosMesaj.Visible = not is null;
            _sil.Enabled = _silMenu.Enabled = _disaAktarMenu.Enabled = not is not null;
            _baslik.Text = not?.Baslik ?? "";
            _kategori.Text = not?.Kategori ?? "";
            IcerigiYukle(not);
            _icerik.ClearUndo();
            TarihleriGoster(not);
        }
        finally
        {
            _editorDolduruluyor = false;
        }
    }

    // Bicimli icerik (RTF) yuklenir; RTF yok/bozuksa duz metin gosterilir (bicim kaybolur, yazi kaybolmaz).
    private void IcerigiYukle(Not? not)
    {
        _icerik.Clear();
        _icerik.Font = Font;
        if (not is null)
        {
            return;
        }
        if (not.IcerikRtf.StartsWith(@"{\rtf", StringComparison.Ordinal))
        {
            try
            {
                _icerik.Rtf = not.IcerikRtf;
                return;
            }
            catch (ArgumentException hata)
            {
                _gunlukcu.Uyari($"Bicimli icerik okunamadi, duz metin gosteriliyor: {hata.Message}");
            }
        }
        _icerik.Text = not.IcerikMetin;
    }

    private void TarihleriGoster(Not? not)
    {
        _tarihler.Text = not is null ? "" :
            $"Oluşturma: {not.OlusturmaTarihi.ToLocalTime():dd.MM.yyyy HH:mm}    Düzenleme: {not.DuzenlemeTarihi.ToLocalTime():dd.MM.yyyy HH:mm}";
    }

    // Kullanici yazdi: 1 sn sayaci bastan baslar.
    private void EditorDegisti()
    {
        if (_editorDolduruluyor || _seciliId is null)
        {
            return;
        }
        _bekleyenDuzenleme = true;
        _duzenlemeZamanlayici.Stop();
        _duzenlemeZamanlayici.Start();
        KayitDurumunuGoster("● Düzenleniyor...", hata: false);
    }

    // Bekleyen editor degisikligini nota uygular (NotDefteri.Degisti -> otomatik kayit).
    private void BekleyenDuzenlemeyiUygula()
    {
        _duzenlemeZamanlayici.Stop();
        if (!_bekleyenDuzenleme || _seciliId is not { } id)
        {
            return;
        }
        _bekleyenDuzenleme = false;
        var icerik = new NotIcerigi(_baslik.Text, _icerik.Rtf ?? "", _icerik.Text, _kategori.Text);
        if (_defter.Guncelle(id, icerik))
        {
            TarihleriGoster(_defter.Bul(id));
        }
        else
        {
            KayitDurumunuGoster("Değişiklik yok", hata: false);
        }
    }

    // ============================ Bicimlendirme (O4) ============================

    // Secili metnin (secim yoksa bundan sonra yazilacak metnin) kalin/italik/alti cizili durumunu degistirir.
    private void BicimDegistir(FontStyle stil)
    {
        if (_seciliId is null)
        {
            return;
        }
        Font mevcut = _icerik.SelectionFont ?? _icerik.Font;
        FontStyle yeni = mevcut.Style.HasFlag(stil) ? mevcut.Style & ~stil : mevcut.Style | stil;
        _icerik.SelectionFont = new Font(mevcut, yeni);
        _icerik.Focus();
        BicimDugmeleriniGuncelle();
        EditorDegisti();   // sadece bicim degisti: TextChanged gelmeyebilir
    }

    private void BicimDugmeleriniGuncelle()
    {
        FontStyle stil = (_icerik.SelectionFont ?? _icerik.Font).Style;
        _kalin.Checked = stil.HasFlag(FontStyle.Bold);
        _italik.Checked = stil.HasFlag(FontStyle.Italic);
        _alticizili.Checked = stil.HasFlag(FontStyle.Underline);
    }

    // Yapistirma sadece DUZ METIN: Word/web'den resim ve gomulu nesne gelmesin (not dosyasi sismesin).
    private void IcerikTusu(object? sender, KeyEventArgs e)
    {
        bool yapistir = e.Control && e.KeyCode == Keys.V || e.Shift && e.KeyCode == Keys.Insert;
        if (!yapistir)
        {
            return;
        }
        e.SuppressKeyPress = true;
        if (Clipboard.ContainsText())
        {
            _icerik.SelectedText = Clipboard.GetText(TextDataFormat.UnicodeText);
        }
    }

    private void KisayolTuslari(object? sender, KeyEventArgs e)
    {
        if (!e.Control || e.Shift || e.Alt || !_icerik.Focused)
        {
            return;
        }
        FontStyle? stil = e.KeyCode switch
        {
            Keys.B => FontStyle.Bold,
            Keys.I => FontStyle.Italic,
            Keys.U => FontStyle.Underline,
            _ => null
        };
        if (stil is { } s)
        {
            BicimDegistir(s);
            e.SuppressKeyPress = true;
        }
    }

    // ============================ Yardimcilar ============================

    private void KayitDurumunuGoster(string metin, bool hata)
    {
        _kayitDurumu.Text = metin;
        _kayitDurumu.ForeColor = hata ? Color.Firebrick : SystemColors.ControlText;
    }

    private bool Onayla(string mesaj) =>
        MessageBox.Show(this, mesaj, "NotepadApp", MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) == DialogResult.Yes;

    private void Uyar(string mesaj, MessageBoxIcon ikon) => MessageBox.Show(this, mesaj, "NotepadApp", MessageBoxButtons.OK, ikon);

    private void Bilgilendir(string mesaj) => Uyar(mesaj, MessageBoxIcon.Information);

    // Olcekleme sonrasi pencere ekrandan buyukse calisma alanina kucultulur ve ortalanir.
    internal static void EkranaSigdir(Form pencere)
    {
        Rectangle alan = Screen.FromControl(pencere).WorkingArea;
        pencere.MinimumSize = new Size(Math.Min(pencere.MinimumSize.Width, alan.Width), Math.Min(pencere.MinimumSize.Height, alan.Height));
        pencere.Size = new Size(Math.Min(pencere.Width, alan.Width), Math.Min(pencere.Height, alan.Height));
        pencere.Location = new Point(alan.Left + (alan.Width - pencere.Width) / 2, alan.Top + (alan.Height - pencere.Height) / 2);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _duzenlemeZamanlayici.Dispose();
        }
        base.Dispose(disposing);
    }
}
