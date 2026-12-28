using DevExpress.LookAndFeel;
using DevExpress.XtraEditors;
using DevExpress.XtraEditors.Controls;
using Lobi.Business.Servisler;
using Lobi.Entities;
using Lobi.UI.Yardimcilar;
using Lobi.Web;
using static Lobi.UI.Yardimcilar.EkranOgeleri;

namespace Lobi.UI.Formlar;

/// <summary>
/// Uygulama açılınca gelen ana sayfa. Solda skor duvarında canlı (yoksa sıradaki ya da son) maç ve altında öteki
/// maçlar; sağda takip karekodu, son şampiyon ve süren turnuvalar. Boş olan her alan orada ne olacağını anlatır ve
/// sıradaki işin düğmesini verir. Başka bir ekranda veri değişince kendini yeniler.
/// </summary>
public class AnaSayfaFormu : XtraForm, IYenilenebilir, IKendiBasligi
{
    private const int EnCokMac = 8;
    private const int EnCokTurnuva = 5;
    private const int SatirYuksekligi = 54;
    private const int SatirAraligi = 8;

    /// <summary>Kısa pencerede duvar, en az bu kadar maç satırına yer kalacak kadar küçülür.</summary>
    private const int EnAzSatir = 3;

    private readonly PanoServisi _servis = new();
    private readonly WebYayini _yayin = WebYayini.Ortak;
    private readonly LabelControl _lblBaslik = Baslik("Ana sayfa", 21f);
    private readonly LabelControl _lblTarih = Etiket();
    private readonly SimpleButton _btnYeni;
    private readonly SimpleButton _btnSahne;

    private readonly KartPaneli _macKarti = new();
    private readonly SkorDuvari _duvar = new() { AltKoseDuz = true };
    private readonly LabelControl _lblMac = Etiket();
    private readonly LabelControl _lblMacAlt = Etiket();
    private readonly SimpleButton _btnMac;

    private readonly LabelControl _lblMaclar = Baslik("Maçlar");
    private readonly SimpleButton _btnTumMaclar;
    private readonly MacBandi[] _maclar;
    private readonly KartPaneli _bosMacKarti = new();
    private readonly BosDurum _bosMac = new(kucuk: true);

    private readonly KartPaneli _qrKarti = new();
    private readonly LabelControl _lblTakip = Baslik("Takip sayfası");
    private readonly DurumEtiketi _yayinDurumu = new();
    private readonly QrGorunumu _qr = new();
    private readonly LabelControl _lblQr = Paragraf();
    private readonly SimpleButton _btnQr;

    private readonly SampiyonKarti _sampiyon = new();
    private readonly KartPaneli _bosSampiyonKarti = new();
    private readonly BosDurum _bosSampiyon = new(kucuk: true);

    private readonly KartPaneli _turnuvaKarti = new();
    private readonly LabelControl _lblTurnuvalar = Baslik("Turnuvalar");
    private readonly TurnuvaSatiri[] _turnuvalar;
    private readonly BosDurum _bosTurnuva = new(kucuk: true);

    private PanoVerisi? _veri;
    private Action? _macIslemi;
    private string? _takipBaglantisi;
    private bool _yerlesiyor;

    public AnaSayfaFormu()
    {
        Text = "Ana Sayfa";
        AutoScroll = true;

        _btnYeni = Dugme(this, "Yeni turnuva", YeniTurnuva);
        _btnSahne = Dugme(this, "Sahne modu", () => (ParentForm as AnaForm)?.SahneAc());
        _btnSahne.ToolTip = "Canlı skoru, eleme ağacını ve krallıkları projeksiyonda tam ekran göster (F11)";
        _btnMac = Dugme(this, string.Empty, () => _macIslemi?.Invoke());
        _btnTumMaclar = Dugme(this, "Tüm maçlar", Ekran<MaclarFormu>);
        _btnTumMaclar.PaintStyle = PaintStyles.Light;
        _btnQr = Dugme(this, string.Empty, QrDugmesineBasildi);
        foreach (var etiket in new[] { _lblTarih, _lblMac, _lblMacAlt, _lblQr })
            etiket.Appearance.Font = GovdeYazisi();
        foreach (var dugme in new[] { _btnYeni, _btnSahne, _btnMac, _btnTumMaclar, _btnQr })
            dugme.Appearance.Font = GovdeYazisi();
        _lblMac.Appearance.FontStyleDelta = FontStyle.Bold;

        _macKarti.Controls.AddRange(new Control[] { _duvar, _lblMac, _lblMacAlt, _btnMac });
        _maclar = Enumerable.Range(0, EnCokMac).Select(_ => new MacBandi { Visible = false }).ToArray();
        foreach (var bant in _maclar)
            bant.Click += (_, _) => { if (bant.Mac is { } mac) Islem.Guvenli(this, () => MaciAc(mac)); };
        _bosMacKarti.Controls.Add(_bosMac);

        _qrKarti.Controls.AddRange(new Control[] { _lblTakip, _yayinDurumu, _qr, _lblQr, _btnQr });
        _sampiyon.Click += (_, _) =>
        {
            if (_sampiyon.Sampiyon is { } sampiyon)
                Islem.Guvenli(this, () => FiksturFormu.Ac(ParentForm, sampiyon.TurnuvaId));
        };
        _bosSampiyonKarti.Controls.Add(_bosSampiyon);

        _turnuvalar = Enumerable.Range(0, EnCokTurnuva).Select(_ => new TurnuvaSatiri { Visible = false }).ToArray();
        foreach (var satir in _turnuvalar)
            satir.Click += (_, _) => { if (satir.Turnuva is { } turnuva) Islem.Guvenli(this, () => TurnuvayiAc(turnuva)); };
        _turnuvaKarti.Controls.Add(_lblTurnuvalar);
        _turnuvaKarti.Controls.AddRange(_turnuvalar);
        _turnuvaKarti.Controls.Add(_bosTurnuva);

        Controls.AddRange(new Control[] { _lblBaslik, _lblTarih, _btnSahne, _btnYeni, _macKarti, _lblMaclar, _btnTumMaclar });
        Controls.AddRange(_maclar);
        Controls.AddRange(new Control[] { _bosMacKarti, _qrKarti, _sampiyon, _bosSampiyonKarti, _turnuvaKarti });

        TemayiUygula();
        Resize += (_, _) => Yerlestir();
        Load += (_, _) => Islem.Guvenli(this, VerileriYenile);

        EventHandler temaDegisti = (_, _) => TemayiUygula();
        UserLookAndFeel.Default.StyleChanged += temaDegisti;
        _yayin.Degisti += YayinDegisti;
        FormClosed += (_, _) =>
        {
            UserLookAndFeel.Default.StyleChanged -= temaDegisti;
            _yayin.Degisti -= YayinDegisti;
        };
    }

    public void VerileriYenile()
    {
        var v = _servis.Getir(EnCokMac + 1); // biri duvarda durur
        _veri = v;
        _lblTarih.Text = DateTime.Now.ToString("d MMMM yyyy, dddd", ProfilBilesenleri.Turkce);

        DuvariGoster(v);
        TurnuvalariGoster(v);
        SampiyonuGoster(v);
        TakibiGoster();
        Yerlestir(); // maç satırlarını da doldurur: kaç satır sığdığı yerleşimden çıkar
    }

    // Skor duvarı

    private void DuvariGoster(PanoVerisi v)
    {
        if (v.OneCikan is not { } mac)
        {
            _duvar.MarkayiGoster("Turnuvan tek ekranda.");
            var (baslik, aciklama, dugme, islem) = v.Adim switch
            {
                PanoAdimi.OyunEkle => ("Önce oyununu ekle", "E-spor ya da saha sporu; takımlar ve turnuvalar oyunun altında durur",
                    "Oyunlara git", (Action)Ekran<OyunlarFormu>),
                PanoAdimi.KayitlariTopla => ("Takımlar toplanıyor", "Kayıtları kapatınca fikstür oluşur, ilk maç burada görünür",
                    "Başvurulara git", Ekran<BasvurularFormu>),
                _ => ("İlk turnuvanı kur", "Takımları seç ya da telefondan topla, fikstürü Lobi çıkarsın",
                    "Yeni turnuva", YeniTurnuva)
            };
            MacBilgisi(baslik, aciklama, dugme, simge: null, islem);
            return;
        }

        string tur = mac.TurAdi.ToLower(ProfilBilesenleri.Turkce) + mac.SeriUzunlugu switch
        {
            null => string.Empty,
            1 => ", tek harita",
            int seri => $", {seri} haritalık seri"
        };
        if (mac.Oynandi)
        {
            _duvar.Goster(mac.Takim1, mac.Takim2, mac.Skor1, mac.Skor2, "SON MAÇ", bitti: true, altEtiket: Metinler.Gun(mac.Tarih));
            MacBilgisi(mac.TurnuvaAdi, tur, "Maçı incele", "scale", () => MacOnuFormu.Ac(ParentForm, mac.MacId));
        }
        else if (mac.Canli)
        {
            string? alt = mac.SeriBitti ? "Seri bitti, sonuç onay bekliyor"
                : mac.CanliHarita is int harita ? $"{harita}. harita oynanıyor"
                : null;
            _duvar.Goster(mac.Takim1, mac.Takim2, mac.Skor1, mac.Skor2, "CANLI", canli: true, altEtiket: alt);
            MacBilgisi(mac.TurnuvaAdi, tur, "Canlı paneli aç", "monitor-play", () => CanliMacFormu.Ac(ParentForm, mac.MacId));
        }
        else
        {
            string zaman = mac.Tarih is DateTime t ? $"{Metinler.Gun(t)} {t:HH:mm}" : "saati belli değil";
            _duvar.Goster(mac.Takim1, mac.Takim2, null, null, "SIRADAKİ MAÇ", altEtiket: zaman, kodlar: true);
            MacBilgisi(mac.TurnuvaAdi, tur, "Canlı paneli aç", "monitor-play", () => CanliMacFormu.Ac(ParentForm, mac.MacId));
        }
    }

    private void MacBilgisi(string baslik, string alt, string dugme, string? simge, Action islem)
    {
        _lblMac.Text = baslik;
        _lblMacAlt.Text = alt;
        _btnMac.Text = dugme;
        _macIslemi = islem;
        Boya(_btnMac, simge, ana: true);
    }

    /// <summary>Canlı maç panelinde, ötekiler maç önü ekranında açılır (oynanmışta orada "kim bildi" görünür).</summary>
    private void MaciAc(PanoMaci mac)
    {
        if (mac.Canli)
            CanliMacFormu.Ac(ParentForm, mac.MacId);
        else
            MacOnuFormu.Ac(ParentForm, mac.MacId);
    }

    /// <summary>Verilen sayıda satırı doldurur; hiç maç yoksa nedenini ve sıradaki işi anlatır.</summary>
    private int MaclariGoster(PanoVerisi v, int satir)
    {
        var maclar = v.DigerMaclar(Math.Min(satir, EnCokMac));
        for (int i = 0; i < _maclar.Length; i++)
        {
            if (i < maclar.Count)
                _maclar[i].Goster(maclar[i]);
            _maclar[i].Visible = i < maclar.Count;
        }

        _bosMacKarti.Visible = maclar.Count == 0;
        _btnTumMaclar.Visible = v.OneCikan is not null;
        if (maclar.Count > 0)
            return maclar.Count;

        _bosMac.Goster(v.OneCikan is { } tek
            ? new BosBilgi(Simgeler.Takvim, "Başka maç yok", "Yeni eşleşmeler oluştukça ve sonuçlar girildikçe burada sıralanır.",
                "Fikstürü aç", () => FiksturFormu.Ac(ParentForm, tek.TurnuvaId))
            : v.TakimSayisi == 0
                ? new BosBilgi(Simgeler.Takvim, "Sıradaki maçlar burada", "Önce takımları ekle ya da kayıt bağlantısı paylaş, kaptanlar telefondan kursun.",
                    "Takımlara git", Ekran<TakimlarFormu>)
                : new BosBilgi(Simgeler.Takvim, "Sıradaki maçlar burada",
                    v.Adim == PanoAdimi.KayitlariTopla
                        ? "Kayıtlar kapanınca fikstürdeki maçlar ve sonuçları burada sıralanır."
                        : $"{v.TakimSayisi} takım kayıtlı. Turnuva kurulunca maçlar ve sonuçlar burada sıralanır.",
                    "Takımları gör", Ekran<TakimlarFormu>));
        return 0;
    }

    // Sağ sütun

    private void TurnuvalariGoster(PanoVerisi v)
    {
        for (int i = 0; i < _turnuvalar.Length && i < v.Turnuvalar.Count; i++)
            _turnuvalar[i].Goster(v.Turnuvalar[i]);

        _bosTurnuva.Visible = v.Turnuvalar.Count == 0;
        if (v.Turnuvalar.Count > 0)
            return;
        _bosTurnuva.Goster(v.TamamlananTurnuva > 0
            ? new BosBilgi("trophy", "Süren turnuva yok", "Biten turnuvaların listede. Yenisini kurunca ilerlemesi burada görünür.",
                "Turnuvalara git", Ekran<TurnuvalarFormu>)
            : new BosBilgi("trophy", "Süren turnuva yok", "Lig ya da eleme: kaç maçın oynandığını buradan izlersin.",
                "Turnuvalara git", Ekran<TurnuvalarFormu>));
    }

    private void TurnuvayiAc(PanoTurnuvasi turnuva)
    {
        if (turnuva.Kayitta)
            BasvurularFormu.Ac(ParentForm, turnuva.TurnuvaId);
        else
            FiksturFormu.Ac(ParentForm, turnuva.TurnuvaId);
    }

    private void SampiyonuGoster(PanoVerisi v)
    {
        var son = v.SonSampiyonlar.FirstOrDefault();
        _sampiyon.Visible = son is not null;
        _bosSampiyonKarti.Visible = son is null;
        if (son is not null)
        {
            _sampiyon.Goster(son);
            return;
        }

        var suren = v.Turnuvalar.FirstOrDefault(t => !t.Kayitta);
        _bosSampiyon.Goster(suren is null
            ? new BosBilgi("crown", "Kupa sahibini bekliyor", "İlk turnuva bitince şampiyon burada altın kartla durur.",
                "Krallıklara bak", Ekran<KrallikFormu>)
            : new BosBilgi("crown", "Kupa sahibini bekliyor", $"{suren.Ad} bitince şampiyon burada altın kartla durur.",
                "Fikstürü aç", () => FiksturFormu.Ac(ParentForm, suren.TurnuvaId)));
    }

    /// <summary>Karekod yalnızca telefonlar bağlanabiliyorken görünür; yoksa Paylaşım ekranına götürür.</summary>
    private void TakibiGoster()
    {
        string? baglanti = _yayin.TelefonaAcik
            ? _yayin.TelefonBaglantisi(ErisimTuru.Takip, new ErisimServisi().TakipAnahtari())
            : null;
        bool acik = baglanti is not null;
        _qr.Goster(baglanti, "Turnuvayı telefonundan takip et");
        bool uyari = _yayin.Uyari is not null;
        _yayinDurumu.Goster(
            _yayin.Aciliyor ? "Açılıyor" : !acik ? "Kapalı" : uyari ? "Bağlantı yok" : _yayin.InternetBagli ? "İnternete açık" : "Yerel ağa açık",
            acik && !uyari);
        _lblQr.Text = acik && uyari
            ? "Telefonlar şu an bağlanamıyor olabilir; ayrıntı Paylaşım ekranında."
            : acik
            ? "Okutan herkes maçları izler ve oy verir."
            : "Açınca karekod burada görünür; okutan maçları izler, oy verir.";
        if (_takipBaglantisi != baglanti || _btnQr.Text.Length == 0)
            _btnQr.Text = acik ? "Kopyala" : "Telefonlara aç";
        _takipBaglantisi = baglanti;
        Boya(_btnQr, acik ? "copy" : "wifi");
        TakibiYerlestir();
    }

    private void QrDugmesineBasildi()
    {
        if (_takipBaglantisi is null)
        {
            Ekran<PaylasimFormu>();
            return;
        }

        Paylas.Kopyala(_takipBaglantisi);
        _btnQr.Text = "Kopyalandı";
    }

    /// <summary>Arka plandan gelir; ekran bu arada kapanmış olabilir. Kullanıcının başlatmadığı bir yenileme hata penceresi açmaz.</summary>
    private void YayinDegisti()
    {
        try
        {
            BeginInvoke(() =>
            {
                if (IsDisposed || _veri is null)
                    return;
                try
                {
                    TakibiGoster();
                }
                catch (Exception hata)
                {
                    System.Diagnostics.Trace.TraceError($"Takip kartı yenilenemedi: {hata}");
                }
            });
        }
        catch (InvalidOperationException)
        {
        }
    }

    private void YeniTurnuva()
    {
        using var form = new TurnuvaOlusturFormu();
        if (form.ShowDialog(this) != DialogResult.OK)
            return;

        VerileriYenile();
        TurnuvalarFormu.OlusturulaniAc(ParentForm, this, form);
    }

    private void Ekran<TForm>() where TForm : Form, new() => (ParentForm as AnaForm)?.EkranAc<TForm>();

    // Görünüm

    private void TemayiUygula()
    {
        var renk = TasarimRenkleri.Secili;
        foreach (var kart in new[] { _macKarti, _bosMacKarti, _qrKarti, _bosSampiyonKarti, _turnuvaKarti })
            kart.TemayiUygula();
        foreach (var bos in new[] { _bosMac, _bosSampiyon, _bosTurnuva })
            bos.TemayiUygula();
        _lblTarih.Appearance.ForeColor = _lblMacAlt.Appearance.ForeColor = _lblQr.Appearance.ForeColor = renk.Metin2;
        _btnTumMaclar.Appearance.ForeColor = renk.MorMetin;
        Boya(_btnYeni, "plus", ana: true);
        Boya(_btnSahne, "presentation");
        if (_veri is not null)
        {
            DuvariGoster(_veri); // düğme simgesinin rengi
            Boya(_btnQr, _takipBaglantisi is null ? "wifi" : "copy");
        }

        Invalidate(true);
    }

    private int O(int piksel) => LogicalToDeviceUnits(piksel);

    private void Yerlestir()
    {
        if (_yerlesiyor || _veri is null || ClientSize.Width < O(300) || ClientSize.Height < O(200))
            return;
        _yerlesiyor = true;
        try
        {
            // Kaydırma çubuğu belirince ya da kalkınca kullanılabilir alan değişir; yeni alana göre bir kez daha dizilir.
            Size alan;
            int deneme = 0;
            do
            {
                alan = ClientSize;
                Diz();
            }
            while (ClientSize != alan && ++deneme < 3);
        }
        finally
        {
            _yerlesiyor = false;
        }
    }

    private void Diz()
    {
        int kaydir = AutoScrollPosition.Y;
        int sol = O(22), sag = ClientSize.Width - O(24);
        int yeni = Genislik(_btnYeni);
        int sahne = Genislik(_btnSahne);
        _btnYeni.Bounds = new Rectangle(sag - yeni, kaydir + O(12), yeni, O(36));
        _btnSahne.Bounds = new Rectangle(_btnYeni.Left - O(8) - sahne, kaydir + O(12), sahne, O(36));
        _lblBaslik.Bounds = new Rectangle(sol, kaydir + O(6), _btnSahne.Left - sol - O(8), O(34));
        _lblTarih.Bounds = new Rectangle(sol, kaydir + O(40), _btnSahne.Left - sol - O(8), O(20));

        int ust = O(74), sagSutun = Math.Clamp((int)(ClientSize.Width * 0.28), O(312), O(400));
        int solSutun = sag - sagSutun - O(20) - sol;
        int alt = Math.Max(
            SagSutunuYerlestir(sag - sagSutun, ust, sagSutun, kaydir),
            SolSutunuYerlestir(sol, ust, solSutun, kaydir));
        AutoScrollMinSize = new Size(0, alt + O(16));
        PerformLayout();
    }

    private int SolSutunuYerlestir(int x, int y, int w, int kaydir)
    {
        int satir = O(SatirYuksekligi), ara = O(SatirAraligi), kunye = O(56), baslik = O(14) + O(36) + O(6);
        int kalan = ClientSize.Height - y - O(16) - kunye - baslik;
        int duvar = Math.Clamp(kalan - (EnAzSatir * (satir + ara) - ara), O(170), O(320));

        _macKarti.Bounds = new Rectangle(x, kaydir + y, w, duvar + kunye);
        _duvar.Bounds = new Rectangle(0, 0, w, duvar);
        int dugme = Genislik(_btnMac);
        _btnMac.Bounds = new Rectangle(w - O(12) - dugme, duvar + O(10), dugme, O(36));
        int metin = Math.Max(0, _btnMac.Left - O(16) - O(12));
        int ad = Math.Min(_lblMac.CalcBestSize().Width + O(4), metin);
        _lblMac.Bounds = new Rectangle(O(16), duvar, ad, kunye);
        _lblMacAlt.Bounds = new Rectangle(O(16) + ad + O(6), duvar, Math.Max(0, metin - ad - O(6)), kunye);

        y += duvar + kunye + O(14);
        int tumu = Genislik(_btnTumMaclar);
        _lblMaclar.Bounds = new Rectangle(x, kaydir + y, w - tumu - O(8), O(36));
        _btnTumMaclar.Bounds = new Rectangle(x + w - tumu, kaydir + y, tumu, O(36));
        y += O(36) + O(6);

        int sigan = Math.Max(EnAzSatir, (ClientSize.Height - y - O(16) + ara) / (satir + ara));
        int sayi = MaclariGoster(_veri!, sigan);
        if (sayi == 0)
        {
            int ic = w - O(32), yukseklik = _bosMac.GerekenYukseklik(ic);
            _bosMacKarti.Bounds = new Rectangle(x, kaydir + y, w, yukseklik + O(32));
            _bosMac.Bounds = new Rectangle(O(16), O(16), ic, yukseklik);
            return y + _bosMacKarti.Height;
        }

        for (int i = 0; i < sayi; i++)
            _maclar[i].Bounds = new Rectangle(x, kaydir + y + i * (satir + ara), w, satir);
        return y + sayi * (satir + ara) - ara;
    }

    private int SagSutunuYerlestir(int x, int y, int w, int kaydir)
    {
        int p = O(16), ic = w - 2 * p, ara = O(14);
        _qrKarti.Bounds = new Rectangle(x, kaydir + y, w, O(204));
        TakibiYerlestir();
        y += _qrKarti.Height + ara;

        _sampiyon.Bounds = new Rectangle(x, kaydir + y, w, O(82));
        int bosSampiyon = _bosSampiyon.GerekenYukseklik(ic);
        _bosSampiyonKarti.Bounds = new Rectangle(x, kaydir + y, w, bosSampiyon + 2 * p);
        _bosSampiyon.Bounds = new Rectangle(p, p, ic, bosSampiyon);
        y += (_veri!.SonSampiyonlar.Count > 0 ? _sampiyon.Height : _bosSampiyonKarti.Height) + ara;

        _lblTurnuvalar.Bounds = new Rectangle(p, O(12), ic, O(26));
        if (_veri.Turnuvalar.Count == 0)
        {
            int bos = _bosTurnuva.GerekenYukseklik(ic);
            _bosTurnuva.Bounds = new Rectangle(p, O(42), ic, bos);
            _turnuvaKarti.Bounds = new Rectangle(x, kaydir + y, w, O(42) + bos + p);
            foreach (var satir in _turnuvalar)
                satir.Visible = false;
            return y + _turnuvaKarti.Height;
        }

        int yukseklik = O(TurnuvaSatiri.Yukseklik);
        int sigan = Math.Max(2, (ClientSize.Height - y - O(16) - O(42) - O(8)) / yukseklik);
        int sayi = Math.Min(Math.Min(sigan, EnCokTurnuva), _veri.Turnuvalar.Count);
        for (int i = 0; i < _turnuvalar.Length; i++)
        {
            _turnuvalar[i].Bounds = new Rectangle(O(8), O(42) + i * yukseklik, w - O(16), yukseklik);
            _turnuvalar[i].Visible = i < sayi;
        }

        _turnuvaKarti.Bounds = new Rectangle(x, kaydir + y, w, O(42) + sayi * yukseklik + O(8));
        return y + _turnuvaKarti.Height;
    }

    private void TakibiYerlestir()
    {
        int p = O(16), w = _qrKarti.Width, durum = _yayinDurumu.IstenenGenislik;
        _yayinDurumu.Bounds = new Rectangle(w - p - durum, p, durum, O(24));
        _lblTakip.Bounds = new Rectangle(p, p, Math.Max(0, w - 2 * p - durum - O(8)), O(24));
        _qr.Bounds = new Rectangle(p, O(52), O(136), O(136));
        int x = p + O(136) + O(14), genislik = Math.Max(0, w - p - x);
        _lblQr.Bounds = new Rectangle(x, O(52), genislik, O(92));
        _btnQr.Bounds = new Rectangle(x, O(152), genislik, O(36));
    }
}
