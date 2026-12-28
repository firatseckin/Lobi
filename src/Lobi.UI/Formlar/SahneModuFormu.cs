using System.Diagnostics;
using DevExpress.LookAndFeel;
using DevExpress.XtraEditors;
using Lobi.Business;
using Lobi.Business.Servisler;
using Lobi.Entities;
using Lobi.UI.Yardimcilar;
using Lobi.Web;
using static Lobi.UI.Yardimcilar.EkranOgeleri;

namespace Lobi.UI.Formlar;

/// <summary>Sahnede ne gösterileceği; kimlikler verilmezse en uygun kaydı <see cref="SahneServisi"/> seçer.</summary>
public sealed record SahneIstegi(
    SahneGorunumu Gorunum, int? MacId = null, int? TurnuvaId = null, int? OyunId = null, string? KrallikKodu = null);

/// <summary>
/// Sahne modu: projeksiyon ya da laptop ekranı için tam ekran eleme ağacı, canlı skor ve krallıklar. Her ölçü
/// 1366x768'lik bir tasarımdan pencerenin boyuna göre büyür. Veri değişince kendini yeniler: okuma arka planda
/// yapılır, hata olursa son görüntü durur ve kısa süre sonra yeniden denenir; hiçbir durumda iletişim kutusu açılmaz.
/// </summary>
/// <remarks>Tuşlar: 1-2-3 ve sağ/sol görünüm değiştirir, yukarı/aşağı aynı görünümde başka kayda geçer, Esc ve F11 kapatır.</remarks>
public sealed class SahneModuFormu : Form
{
    private const int YenilemeBeklemeMs = 250;
    private const int HataBeklemeMs = 2000;
    private const int ImlecGizlemeMs = 3000;
    private const int EnCokKral = 13; // üç kart ve en çok on satır

    private static readonly (SahneGorunumu Gorunum, string Ad)[] Gorunumler =
        [(SahneGorunumu.Agac, "Eleme ağacı"), (SahneGorunumu.Skor, "Canlı skor"), (SahneGorunumu.Krallik, "Krallıklar")];

    private readonly SahneServisi _servis = new();
    private readonly WebYayini _yayin = WebYayini.Ortak;
    private readonly NickBulucu _nickler = new();
    private readonly System.Windows.Forms.Timer _yenileme = new();
    private readonly System.Windows.Forms.Timer _imlec = new() { Interval = 150 };
    private readonly EventHandler _temaDegisti;

    private readonly LabelControl _lblBaslik = Etiket();
    private readonly LabelControl _lblAlt = Etiket();
    private readonly SimpleButton[] _sekmeler;
    private readonly SimpleButton _btnOnceki;
    private readonly SimpleButton _btnSonraki;
    private readonly LabelControl _lblSira = Etiket();
    private readonly SimpleButton _btnKapat;

    private readonly SahneAgacCizimi _agac = new();
    private readonly SkorDuvari _duvar = new();
    private readonly KartPaneli _olayKarti = new();
    private readonly OlayListesi _olaylar = new();
    private readonly KartPaneli _oyKarti = new();
    private readonly LabelControl _lblOy = Etiket();
    private readonly LabelControl _lblOySayisi = Etiket();
    private readonly OlasilikCubugu _oylar = new();
    private readonly LabelControl _lblOyAlt = Paragraf();
    private readonly LabelControl _lblMvp = Etiket();
    private readonly LabelControl _lblMvpAlt = Etiket();
    private readonly KralKarti _kart1 = new(birinci: true) { Enabled = false };
    private readonly KralKarti _kart2 = new(birinci: false) { Enabled = false };
    private readonly KralKarti _kart3 = new(birinci: false) { Enabled = false };
    private readonly SahneSiralamasi _siralama = new();
    private readonly LabelControl _lblBosBaslik = Etiket();
    private readonly LabelControl _lblBos = Paragraf();
    private readonly QrGorunumu _qr = new() { TabStop = false, Visible = false };
    private readonly LabelControl _lblQr = Etiket("Telefonundan izle");

    private readonly List<Font> _yazilar = new();
    private SahneIstegi _istek;
    private Icerik? _gosterilen;
    private IReadOnlyList<int>? _bilinenCanlilar; // null: gösterilecek maçı sunan kişi seçti
    private IReadOnlyList<OlaySatiri> _olaySatirlari = [];
    private string _olayYok = string.Empty;
    private string? _takip;
    private bool _takipBayat = true;
    private bool _yukleniyor;
    private bool _yenidenYukle;
    private bool _kapandi;
    private bool _imlecGizli;
    private Point _imlecYeri;
    private long _imlecZamani;

    public SahneModuFormu(SahneIstegi istek)
    {
        _istek = istek;
        Text = "Lobi, sahne modu";
        Icon = Gorseller.UygulamaSimgesi;
        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.Manual;
        ShowInTaskbar = false;
        DoubleBuffered = true;
        Font = WindowsFormsSettings.DefaultFont;

        _sekmeler = Gorunumler.Select((g, i) => Buton(g.Ad, $"{g.Ad} ({i + 1})", () => GorunumeGec(g.Gorunum))).ToArray();
        _btnOnceki = Buton("‹", "Önceki (yukarı ok)", () => KaydaGec(-1));
        _btnSonraki = Buton("›", "Sonraki (aşağı ok)", () => KaydaGec(1));
        _btnKapat = Buton(string.Empty, "Sahne modunu kapat (Esc)", Close);
        _btnKapat.AccessibleName = "Sahne modunu kapat";
        _btnOnceki.AccessibleName = "Önceki";
        _btnSonraki.AccessibleName = "Sonraki";
        foreach (var etiket in new[] { _lblSira, _lblQr, _lblBosBaslik, _lblBos })
            etiket.Appearance.TextOptions.HAlignment = DevExpress.Utils.HorzAlignment.Center;
        _lblOySayisi.Appearance.TextOptions.HAlignment = DevExpress.Utils.HorzAlignment.Far;

        _olayKarti.Controls.Add(_olaylar);
        _oyKarti.Controls.AddRange(new Control[] { _lblOy, _lblOySayisi, _oylar, _lblOyAlt, _lblMvp, _lblMvpAlt });
        Controls.AddRange(new Control[] { _qr, _lblQr, _lblBaslik, _lblAlt });
        Controls.AddRange(_sekmeler);
        Controls.AddRange(new Control[]
        {
            _btnOnceki, _lblSira, _btnSonraki, _btnKapat, _duvar, _olayKarti, _oyKarti,
            _kart1, _kart2, _kart3, _siralama, _lblBosBaslik, _lblBos, _agac
        });
        foreach (Control kontrol in new Control[]
                 { _agac, _duvar, _olayKarti, _oyKarti, _kart1, _kart2, _kart3, _siralama, _lblBosBaslik, _lblBos, _lblQr, _btnOnceki, _lblSira, _btnSonraki })
            kontrol.Visible = false;

        _temaDegisti = (_, _) => TemayiUygula();
        TemayiUygula();
        UserLookAndFeel.Default.StyleChanged += _temaDegisti;
        DegisiklikYayini.Degisti += VeriDegisti;
        _yayin.Degisti += YayinDegisti;
        _yenileme.Tick += (_, _) =>
        {
            _yenileme.Stop();
            Yukle();
        };
        _imlec.Tick += (_, _) => ImleciDenetle();
        Resize += (_, _) => Yerlestir();
        Deactivate += (_, _) => ImleciGoster();
        Shown += (_, _) =>
        {
            (_imlecYeri, _imlecZamani) = (Cursor.Position, Environment.TickCount64);
            _imlec.Start();
            Yukle();
        };
    }

    /// <summary>F11 basılı tutulunca Windows tuşu yineler; sahne açılıp kapanıp durmasın diye yinelenen basış sayılmaz.</summary>
    internal static bool TusBasiliTutuluyor(Message mesaj) => ((long)mesaj.LParam & 0x40000000) != 0;

    /// <summary>Açık sahneyi başka bir görünüme ya da kayda geçirir.</summary>
    public void Goster(SahneIstegi istek)
    {
        if (istek.MacId != _istek.MacId)
            _bilinenCanlilar = null;
        _istek = istek;
        SekmeleriBoya();
        Yukle();
    }

    /// <summary>
    /// Gizli başlayan kontrollerin pencereleri de sahne görünmeden kurulur. Yoksa ağaç ya da krallık ilk kez
    /// açılınca Windows o kontrolün ilk çizimini saniyelerce bekletip alanı boş bırakabiliyor (denemede 20 sn).
    /// </summary>
    protected override void OnLoad(EventArgs e)
    {
        base.OnLoad(e);
        PencereleriKur(this);

        static void PencereleriKur(Control ust)
        {
            foreach (Control kontrol in ust.Controls)
            {
                _ = kontrol.Handle;
                PencereleriKur(kontrol);
            }
        }
    }

    protected override void OnFormClosed(FormClosedEventArgs e)
    {
        DinlemeyiBirak();
        _yenileme.Stop();
        _imlec.Stop();
        ImleciGoster();
        base.OnFormClosed(e);
    }

    private void DinlemeyiBirak()
    {
        _kapandi = true;
        UserLookAndFeel.Default.StyleChanged -= _temaDegisti;
        DegisiklikYayini.Degisti -= VeriDegisti;
        _yayin.Degisti -= YayinDegisti;
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            DinlemeyiBirak(); // hiç gösterilememiş sahne kapanmadan atılır
            _yenileme.Dispose();
            _imlec.Dispose();
        }

        base.Dispose(disposing);
        if (disposing)
            YazilariSil();
    }

    // Tuşlar

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (TusBasiliTutuluyor(msg) && keyData is Keys.F11 or Keys.Escape)
            return true;

        Action? islem = keyData switch
        {
            Keys.Escape or Keys.F11 => Close,
            Keys.D1 or Keys.NumPad1 => () => GorunumeGec(SahneGorunumu.Agac),
            Keys.D2 or Keys.NumPad2 => () => GorunumeGec(SahneGorunumu.Skor),
            Keys.D3 or Keys.NumPad3 => () => GorunumeGec(SahneGorunumu.Krallik),
            Keys.Right or Keys.PageDown => () => GorunumeGec(Komsu(1)), // sunum kumandaları Page Up/Down gönderir
            Keys.Left or Keys.PageUp => () => GorunumeGec(Komsu(-1)),
            Keys.Down => () => KaydaGec(1),
            Keys.Up => () => KaydaGec(-1),
            _ => null
        };
        if (islem is null)
            return base.ProcessCmdKey(ref msg, keyData);
        islem();
        return true;
    }

    private SahneGorunumu Komsu(int yon) =>
        Gorunumler[SahneServisi.Komsu(Gorunumler.Length, Array.FindIndex(Gorunumler, g => g.Gorunum == _istek.Gorunum), yon)].Gorunum;

    private void GorunumeGec(SahneGorunumu gorunum)
    {
        if (_istek.Gorunum != gorunum)
            Goster(_istek with { Gorunum = gorunum });
    }

    /// <summary>Aynı görünümde başka bir canlı maça, eleme turnuvasına ya da krallık tablosuna geçer.</summary>
    private void KaydaGec(int yon)
    {
        if (_gosterilen is not { } simdi || simdi.Istek.Gorunum != _istek.Gorunum || simdi.Secenekler.Count < 2)
            return;
        Goster(simdi.Secenekler[SahneServisi.Komsu(simdi.Secenekler.Count, simdi.Sira, yon)]);
    }

    // Yenileme

    /// <summary>Yazmayı yapan iş parçacığında çalışır: masaüstünden ve telefondan gelen her değişiklik buradan geçer.</summary>
    private void VeriDegisti(Degisiklik degisiklik)
    {
        var tur = degisiklik.Tur;
        ArayuzeBirak(() =>
        {
            if (tur == DegisiklikTuru.Oy && _istek.Gorunum != SahneGorunumu.Skor)
                return; // oylar ve tepkiler sık gelir, öteki görünümlerde yer almaz
            // Takip bağlantısı yenilenince genel değişiklik yayınlanır; goller anahtarı yeniden okutmaz.
            _takipBayat |= tur == DegisiklikTuru.Genel;
            YenilemeyiPlanla(YenilemeBeklemeMs);
        });
    }

    private void YayinDegisti() => ArayuzeBirak(() =>
    {
        _takipBayat = true;
        YenilemeyiPlanla(YenilemeBeklemeMs);
    });

    private void ArayuzeBirak(Action islem)
    {
        try
        {
            BeginInvoke(() =>
            {
                if (!_kapandi)
                    islem();
            });
        }
        catch (InvalidOperationException)
        {
            // Pencere henüz açılmadı ya da bu arada kapandı.
        }
    }

    /// <summary>Art arda gelen değişiklikler tek yenilemede toplanır; süren bekleme uzatılmaz ki yoğun akışta ekran donmasın.</summary>
    private void YenilemeyiPlanla(int ms)
    {
        if (_yenileme.Enabled && _yenileme.Interval <= ms)
            return;
        _yenileme.Stop();
        _yenileme.Interval = ms;
        _yenileme.Start();
    }

    private async void Yukle()
    {
        if (_kapandi)
            return;
        if (_yukleniyor)
        {
            _yenidenYukle = true;
            return;
        }

        _yukleniyor = true;
        try
        {
            do
            {
                _yenidenYukle = false;
                var istek = _istek;
                var bilinenCanlilar = _bilinenCanlilar;
                bool takipOku = _takipBayat;
                _takipBayat = false;
                var (icerik, takip) = await Task.Run(() => (Oku(istek, bilinenCanlilar), takipOku ? TakipBaglantisi() : null));
                if (_kapandi)
                    return;
                if (takipOku)
                    _takip = takip;
                if (istek != _istek)
                {
                    _yenidenYukle = true; // okurken başka görünüme geçildi
                    continue;
                }

                // Gösterilen kayıt sonraki yenilemede de aransın: biten maçın sonucu ekranda kalır.
                _istek = icerik.Istek;
                IcerigiGoster(icerik);
            }
            while (_yenidenYukle);
        }
        catch (Exception hata)
        {
            Trace.TraceError($"Sahne yenilenemedi: {hata}");
            if (!_kapandi)
            {
                _takipBayat = true;
                if (_gosterilen is null)
                    BosGoster("Veriler okunamadı", "Birazdan yeniden denenecek.");
                YenilemeyiPlanla(HataBeklemeMs);
            }
        }
        finally
        {
            _yukleniyor = false;
        }
    }

    /// <summary>Telefonlar bağlanamıyorsa null: sahnede karekodun yeri de görünmez.</summary>
    private string? TakipBaglantisi() =>
        _yayin.TelefonaAcik ? _yayin.TelefonBaglantisi(ErisimTuru.Takip, new ErisimServisi().TakipAnahtari()) : null;

    /// <summary>Okunmuş ve gösterilmeye hazır görünüm; arayüze dokunmadan arka planda hazırlanır.</summary>
    /// <param name="Istek">Gösterilen kaydın kimlikleriyle tamamlanmış istek.</param>
    /// <param name="Secenekler">Yukarı ve aşağı tuşlarıyla geçilebilecek istekler.</param>
    private sealed record Icerik(SahneIstegi Istek, IReadOnlyList<SahneIstegi> Secenekler, int Sira, object Veri);

    private sealed record SkorIcerigi(SahneSkoru Skor, IReadOnlyList<OlaySatiri> Olaylar);

    private sealed record KrallikIcerigi(SahneTablosu? Tablo, IReadOnlyList<KralSatiri> Satirlar, IReadOnlyList<string> Basliklar);

    private Icerik Oku(SahneIstegi istek, IReadOnlyList<int>? bilinenCanlilar)
    {
        switch (istek.Gorunum)
        {
            case SahneGorunumu.Agac:
                var agac = _servis.Agac(istek.TurnuvaId);
                return Hazirla(istek with { TurnuvaId = agac.Turnuva?.Id }, agac.Secenekler.Select(id => istek with { TurnuvaId = id }), agac);

            case SahneGorunumu.Skor:
                var skor = _servis.Skor(istek.MacId, bilinenCanlilar);
                return Hazirla(istek with { MacId = skor.Mac?.Id }, skor.Secenekler.Select(id => istek with { MacId = id }),
                    new SkorIcerigi(skor, skor.Mac is { } mac ? OlaySatiri.Listele(mac, _nickler) : []));

            default:
                var krallik = _servis.Krallik(istek.OyunId, istek.KrallikKodu);
                var (satirlar, basliklar) = krallik.Tablo is { } tablo ? KralSatirlari.Getir(tablo.Oyun, tablo.Tur, null, EnCokKral) : ([], []);
                return Hazirla(istek with { OyunId = krallik.Tablo?.Oyun.Id, KrallikKodu = krallik.Tablo?.Tur.Kod },
                    krallik.Secenekler.Select(t => istek with { OyunId = t.Oyun.Id, KrallikKodu = t.Tur.Kod }),
                    new KrallikIcerigi(krallik.Tablo, satirlar, basliklar));
        }
    }

    private static Icerik Hazirla(SahneIstegi gosterilen, IEnumerable<SahneIstegi> secenekler, object veri)
    {
        var liste = secenekler.ToList();
        return new Icerik(gosterilen, liste, liste.IndexOf(gosterilen), veri);
    }

    // Gösterme

    private void IcerigiGoster(Icerik icerik)
    {
        _gosterilen = icerik;
        if (icerik.Veri is SkorIcerigi { Skor.Canlilar: var canlilar })
            _bilinenCanlilar = canlilar;
        SuspendLayout();
        switch (icerik.Veri)
        {
            case SahneAgaci { Turnuva: { } turnuva }:
                AgaciGoster(turnuva);
                break;
            case SahneAgaci agac:
                BosGoster("Eleme ağacı henüz yok", agac.KayitSuren is { } ad
                    ? $"{ad} için kayıtlar sürüyor; fikstür oluşunca ağaç burada görünür."
                    : "Eleme formatında bir turnuva kurulunca ağacı burada görünür.");
                break;
            case SkorIcerigi { Skor.Mac: { } mac } skor:
                SkoruGoster(mac, skor);
                break;
            case SkorIcerigi:
                BosGoster("Henüz maç yok", "Turnuva kurulup fikstür oluşunca sıradaki maç burada görünür.");
                break;
            case KrallikIcerigi { Tablo: { } tablo, Satirlar.Count: > 0 } krallik:
                KralligiGoster(tablo, krallik);
                break;
            default:
                BosGoster("Krallıklar henüz boş", "Maçlar oynandıkça ve istatistikler girildikçe sıralamalar burada görünür.");
                break;
        }

        bool secimVar = icerik.Secenekler.Count > 1;
        _lblSira.Text = $"{icerik.Sira + 1}/{icerik.Secenekler.Count}";
        _btnOnceki.Visible = _lblSira.Visible = _btnSonraki.Visible = secimVar;
        _qr.Goster(_takip, "Turnuvayı telefonundan takip et");
        _qr.Visible = _lblQr.Visible = _takip is not null;
        _lblQr.Text = _yayin.Uyari is null ? "Telefonundan izle" : "Bağlantı bekleniyor";
        Yerlestir();
        ResumeLayout();
        Refresh(); // bölümler tek tek belirmesin, görünüm bir anda değişsin
    }

    private void AgaciGoster(ElemeTurnuvasi turnuva)
    {
        BasligiYaz(turnuva.Ad, $"{turnuva.Oyun.Ad}, {turnuva.Katilimcilar.Count} takımlı eleme");
        _agac.Goster(turnuva);
        YalnizcaGoster(_agac);
    }

    private void SkoruGoster(Mac mac, SkorIcerigi icerik)
    {
        bool espor = mac.Turnuva.Oyun.Brans.HaritaKullanir;
        bool canli = mac.Durum == MacDurumu.Canli, oynandi = mac.Durum == MacDurumu.Oynandi;
        BasligiYaz(mac.Turnuva.Ad, mac.Turnuva.TurAdi(mac.Tur) + (espor ? mac.Turnuva.SeriUzunlugu switch
        {
            null => string.Empty,
            1 => ", tek harita",
            int seri => $", {seri} haritalık seri"
        } : string.Empty));

        if (canli)
        {
            var (skor1, skor2) = mac.CanliSkor;
            int harita = mac.Olaylar.Count(o => o.Tur == OlayTuru.Harita) + 1;
            string? alt = !espor ? null
                : mac.SeriBitti ? "Seri bitti"
                : mac.AnlikSkor1 is int a1 && mac.AnlikSkor2 is int a2 ? $"{harita}. harita: {a1}–{a2}"
                : $"{harita}. harita oynanıyor";
            _duvar.Goster(mac.Takim1, mac.Takim2, skor1, skor2, "CANLI", canli: true, altEtiket: alt);
        }
        else if (oynandi)
        {
            _duvar.Goster(mac.Takim1, mac.Takim2, mac.Skor1, mac.Skor2, "MAÇ BİTTİ", bitti: true, altEtiket: Metinler.Gun(mac.Tarih));
        }
        else
        {
            _duvar.Goster(mac.Takim1, mac.Takim2, null, null, "SIRADAKİ MAÇ", kodlar: true,
                altEtiket: mac.Tarih is DateTime t ? $"{Metinler.Gun(t)} {t:HH:mm}" : "saati belli değil");
        }

        _olaySatirlari = icerik.Olaylar;
        _olayYok = oynandi ? "Bu maçta olay girilmedi." : espor ? "Henüz biten harita yok." : "Henüz gol yok.";
        bool mvpVar = oynandi && mac.MvpOyuncu is not null;
        OylariGoster(mac, icerik.Skor.Oylar, mvpVar);
        _lblMvp.Visible = _lblMvpAlt.Visible = mvpVar;
        _lblMvp.Text = $"Maçın oyuncusu: {mac.MvpOyuncu?.Nick}";
        _lblMvpAlt.Text = icerik.Skor.MvpDegerleri is { } degerler
            ? Metinler.Degerler(mac.Turnuva.Oyun.Brans.IstatistikAlanlari, degerler)
            : string.Empty;
        if (canli || oynandi)
            YalnizcaGoster(_duvar, _olayKarti, _oyKarti);
        else
            YalnizcaGoster(_duvar, _oyKarti);
    }

    /// <param name="mvpVar">Alttaki satırda maçın oyuncusu yazacak; oy sayıları için yer kalmaz.</param>
    private void OylariGoster(Mac mac, TaraftarTahmini oylar, bool mvpVar)
    {
        bool acik = mac.Durum == MacDurumu.Planlandi;
        _lblOy.Text = acik ? "Kim kazanır?" : "Taraftarın tahmini";
        _lblOySayisi.Text = oylar.Toplam > 0 ? $"{oylar.Toplam} oy" : string.Empty;
        _oylar.Visible = oylar.Toplam > 0;
        _oylar.Renk1 = CizimKontrolu.Renk(mac.Takim1.RozetRengi, MarkaRenkleri.Mor);
        _oylar.Renk2 = CizimKontrolu.Renk(mac.Takim2.RozetRengi, MarkaRenkleri.Mavi);
        _oylar.Etiket1 = mac.Takim1.Kisaltma;
        _oylar.Etiket2 = mac.Takim2.Kisaltma;
        _oylar.Oran1 = oylar.Toplam > 0 ? (double)oylar.Oy1 / oylar.Toplam : 0.5;
        _oylar.AccessibleName = $"{mac.Takim1.Ad} {oylar.Oy1} oy, {mac.Takim2.Ad} {oylar.Oy2} oy";
        _lblOyAlt.Text = oylar.Toplam == 0
            ? acik ? "Henüz oy yok. Oylar takip sayfasından verilir, maç başlayınca kapanır." : "Bu maça oy verilmedi."
            : acik ? "Oylama maç başlayınca kapanır."
            : mvpVar ? string.Empty
            : $"{mac.Takim1.Ad} {oylar.Oy1} oy, {mac.Takim2.Ad} {oylar.Oy2} oy";
        _lblOyAlt.Visible = _lblOyAlt.Text.Length > 0;
    }

    private void KralligiGoster(SahneTablosu tablo, KrallikIcerigi icerik)
    {
        BasligiYaz(tablo.Tur.Baslik, tablo.Oyun.Ad);
        _siralama.Goster(icerik.Satirlar.Skip(3).ToList(), icerik.Basliklar);
        _kart1.Satir = icerik.Satirlar[0];
        _kart2.Satir = icerik.Satirlar.ElementAtOrDefault(1);
        _kart3.Satir = icerik.Satirlar.ElementAtOrDefault(2);
        // Dolu kartlar listede olmalı: önce gizlenip sonra açılırlarsa her yenilemede yanıp sönerler.
        YalnizcaGoster([_siralama, .. new[] { _kart1, _kart2, _kart3 }.Where(k => k.Satir is not null)]);
    }

    /// <summary>Gösterecek kayıt yokken duvarda Lobi'nin kendisi durur, altında ne olacağı yazar.</summary>
    private void BosGoster(string baslik, string aciklama)
    {
        BasligiYaz("Lobi", "Turnuva Yönetim Sistemi");
        _duvar.MarkayiGoster("Turnuvan tek ekranda.");
        _lblBosBaslik.Text = baslik;
        _lblBos.Text = aciklama;
        YalnizcaGoster(_duvar, _lblBosBaslik, _lblBos);
        Yerlestir();
    }

    private void BasligiYaz(string baslik, string alt)
    {
        _lblBaslik.Text = baslik;
        _lblAlt.Text = alt;
    }

    private void YalnizcaGoster(params Control[] gorunenler)
    {
        foreach (Control kontrol in new Control[] { _agac, _duvar, _olayKarti, _oyKarti, _kart1, _kart2, _kart3, _siralama, _lblBosBaslik, _lblBos })
            kontrol.Visible = gorunenler.Contains(kontrol);
    }

    // Yerleşim

    /// <summary>1366x768'lik tasarımdaki bir ölçünün bu ekrandaki karşılığı.</summary>
    private int S(float piksel) => (int)Math.Round(piksel * Birim);

    private float Birim => Math.Min(ClientSize.Width / 1366f, ClientSize.Height / 768f);

    private void Yerlestir()
    {
        if (ClientSize.Width < 320 || ClientSize.Height < 200)
            return;

        YazilariAyarla();
        int sol = S(22), sag = ClientSize.Width - S(22), ust = S(80), alt = ClientSize.Height - S(20);
        UstuYerlestir(sol, sag);

        int genislik = sag - sol, yukseklik = alt - ust;
        // Karekod hep sağ altta: birkaç metreden okunacak kadar büyük, ağaçta finalin altındaki boşluğa sığacak kadar küçük.
        int qr = S(_istek.Gorunum == SahneGorunumu.Agac ? 206 : 232), qrYazi = S(34);
        _qr.Bounds = new Rectangle(sag - qr, alt - qr, qr, qr);
        _lblQr.Bounds = new Rectangle(sag - qr, alt - qr - qrYazi, qr, qrYazi);
        int qrSutunu = _qr.Visible ? qr + S(18) : 0;

        _agac.SahneOlcegi = Birim;
        _agac.Bounds = new Rectangle(sol, ust, genislik, yukseklik);
        SkoruYerlestir(sol, ust, genislik, yukseklik, qrSutunu);
        KralligiYerlestir(sol, ust, genislik, yukseklik, qrSutunu);
        if (_lblBosBaslik.Visible)
        {
            int blok = Math.Max(S(150), _qr.Visible ? qr + qrYazi : 0);
            _duvar.Bounds = new Rectangle(sol, ust, genislik, yukseklik - blok - S(20));
            int bos = genislik - 2 * qrSutunu, y = alt - blok + (blok - S(130)) / 2;
            _lblBosBaslik.Bounds = new Rectangle(sol + qrSutunu, y, bos, S(56));
            _lblBos.Bounds = new Rectangle(sol + qrSutunu, y + S(60), bos, S(70));
        }
    }

    private void UstuYerlestir(int sol, int sag)
    {
        int y = S(18), h = S(44), x = sag - h;
        _btnKapat.Bounds = new Rectangle(x, y, h, h);
        x -= S(12);
        for (int i = _sekmeler.Length - 1; i >= 0; i--)
        {
            int w = S(146);
            x -= w;
            _sekmeler[i].Bounds = new Rectangle(x, y, w, h);
            x -= S(6);
        }

        x -= S(10);
        if (_btnSonraki.Visible)
        {
            _btnSonraki.Bounds = new Rectangle(x - h, y, h, h);
            _lblSira.Bounds = new Rectangle(x - h - S(64), y, S(64), h);
            _btnOnceki.Bounds = new Rectangle(x - 2 * h - S(64), y, h, h);
            x = _btnOnceki.Left - S(12);
        }

        _lblBaslik.Bounds = new Rectangle(sol, S(8), Math.Max(S(100), x - sol), S(38));
        _lblAlt.Bounds = new Rectangle(sol, S(46), Math.Max(S(100), x - sol), S(26));
    }

    private void SkoruYerlestir(int x, int y, int w, int h, int qrSutunu)
    {
        int ara = S(16), pay = S(18);
        float olcek = 1.45f * Birim;
        int satir = (int)Math.Round(46 * olcek);
        // Dört olay satırı; 16:10 gibi daha yüksek ekranda beşinciye de yer vardır.
        int satirSayisi = h >= S(740) ? 5 : 4;
        int blok = satirSayisi * satir + S(12);
        _duvar.SahneOlcegi = 1.5f * Birim;
        _duvar.Bounds = new Rectangle(x, y, w, h - blok - ara);
        y += h - blok;
        w -= qrSutunu;

        int olay = _olayKarti.Visible ? (int)((w - ara) * 0.56f) : -ara;
        if (_olayKarti.Visible)
        {
            _olayKarti.Bounds = new Rectangle(x, y, olay, blok);
            _olaylar.SahneOlcegi = olcek;
            _olaylar.Bounds = new Rectangle(pay, S(6), olay - 2 * pay, satirSayisi * satir);
            _olaylar.Goster(_olaySatirlari.Take(satirSayisi).ToList(), _olayYok);
        }

        _oyKarti.Bounds = new Rectangle(x + olay + ara, y, w - olay - ara, blok);
        int ic = _oyKarti.Width - 2 * pay, sayi = S(110), mvp = _lblMvp.Visible ? S(84) : 0;
        _lblOy.Bounds = new Rectangle(pay, S(14), Math.Max(0, ic - sayi), S(36));
        _lblOySayisi.Bounds = new Rectangle(pay + ic - sayi, S(14), sayi, S(36));
        int cubukY = S(60), yazi = _lblOyAlt.Text.Length > 0 ? S(66) : 0;
        int cubuk = Math.Min(S(110), blok - cubukY - pay - mvp - yazi);
        _oylar.SahneOlcegi = (qrSutunu > 0 ? 1.35f : 1.7f) * Birim; // dar kartta küçük payın yazısı da sığsın
        _oylar.Bounds = new Rectangle(pay, cubukY, ic, cubuk);
        _lblOyAlt.Bounds = new Rectangle(pay, _oylar.Visible ? cubukY + cubuk + S(8) : cubukY, ic, S(58)); // en çok iki satır
        _lblMvp.Bounds = new Rectangle(pay, blok - pay - S(72), ic, S(40));
        _lblMvpAlt.Bounds = new Rectangle(pay, blok - pay - S(32), ic, S(32));
    }

    private void KralligiYerlestir(int x, int y, int w, int h, int qrSutunu)
    {
        int ara = S(16), kart = (int)(h * 0.46f);
        foreach (var k in new[] { _kart1, _kart2, _kart3 })
            k.SahneOlcegi = 1.35f * Birim;
        int buyuk = _kart2.Satir is null ? w : (int)((w - ara) * 0.58f), kucuk = (kart - ara) / 2;
        _kart1.Bounds = new Rectangle(x, y, buyuk, kart);
        _kart2.Bounds = new Rectangle(x + buyuk + ara, y, w - buyuk - ara, kucuk);
        _kart3.Bounds = new Rectangle(x + buyuk + ara, y + kart - kucuk, w - buyuk - ara, kucuk);
        _siralama.SahneOlcegi = Birim;
        _siralama.Bounds = new Rectangle(x, y + kart + ara, w - qrSutunu, h - kart - ara);
    }

    private float _yaziBirimi;

    private void YazilariAyarla()
    {
        if (_yaziBirimi == Birim)
            return;
        _yaziBirimi = Birim;
        var eskiler = _yazilar.ToList();
        _yazilar.Clear();
        var govde = Font.FontFamily;
        using var ornek = Tema.BaslikYazisi(10f);
        Font Yazi(FontFamily aile, float piksel, FontStyle stil = FontStyle.Regular)
        {
            var yazi = new Font(aile, Math.Max(1, piksel * Birim), stil, GraphicsUnit.Pixel);
            _yazilar.Add(yazi);
            return yazi;
        }

        _lblBaslik.Appearance.Font = Yazi(ornek.FontFamily, 30);
        _lblAlt.Appearance.Font = Yazi(govde, 19);
        _lblSira.Appearance.Font = Yazi(govde, 19);
        _lblQr.Appearance.Font = Yazi(govde, 19, FontStyle.Bold);
        _lblOy.Appearance.Font = Yazi(ornek.FontFamily, 26);
        _lblOySayisi.Appearance.Font = Yazi(govde, 22);
        _lblOyAlt.Appearance.Font = Yazi(govde, 20);
        _lblMvp.Appearance.Font = Yazi(ornek.FontFamily, 26);
        _lblMvpAlt.Appearance.Font = Yazi(govde, 22);
        _lblBosBaslik.Appearance.Font = Yazi(ornek.FontFamily, 40);
        _lblBos.Appearance.Font = Yazi(govde, 24);
        var dugme = Yazi(govde, 18);
        foreach (var d in _sekmeler)
            d.Appearance.Font = dugme;
        _btnOnceki.Appearance.Font = _btnSonraki.Appearance.Font = Yazi(govde, 26);
        int simge = Math.Max(1, (int)Math.Round(S(22) * 96f / DeviceDpi)); // DevExpress bu boyu ekran ölçeğiyle kendisi büyütür
        _btnKapat.ImageOptions.SvgImageSize = new Size(simge, simge);
        foreach (var yazi in eskiler)
            yazi.Dispose();
    }

    private void YazilariSil()
    {
        foreach (var yazi in _yazilar)
            yazi.Dispose();
        _yazilar.Clear();
    }

    // Görünüm

    private SimpleButton Buton(string yazi, string ipucu, Action islem)
    {
        // Sahnede hata penceresi açılmaz; bu düğmelerin işleri de hatayı kendileri karşılar.
        var dugme = new SimpleButton { Text = yazi, ToolTip = ipucu, AllowFocus = false, TabStop = false };
        dugme.ImageOptions.SvgImageColorizationMode = DevExpress.Utils.SvgImageColorizationMode.None;
        dugme.ImageOptions.Location = DevExpress.XtraEditors.ImageLocation.MiddleCenter;
        dugme.Click += (_, _) => islem();
        return dugme;
    }

    private void SekmeleriBoya()
    {
        for (int i = 0; i < _sekmeler.Length; i++)
        {
            bool secili = Gorunumler[i].Gorunum == _istek.Gorunum;
            Boya(_sekmeler[i], null, ana: secili);
            _sekmeler[i].AccessibleDescription = secili ? "Gösteriliyor" : string.Empty;
        }
    }

    private void TemayiUygula()
    {
        var renk = TasarimRenkleri.Secili;
        BackColor = renk.Zemin;
        _lblBaslik.Appearance.ForeColor = _lblOy.Appearance.ForeColor = _lblMvp.Appearance.ForeColor = renk.Metin;
        _lblBosBaslik.Appearance.ForeColor = _lblQr.Appearance.ForeColor = renk.Metin;
        foreach (var etiket in new[] { _lblAlt, _lblSira, _lblOySayisi, _lblOyAlt, _lblMvpAlt, _lblBos })
            etiket.Appearance.ForeColor = renk.Metin2;
        _olayKarti.TemayiUygula();
        _oyKarti.TemayiUygula();
        _olaylar.TemayiUygula();
        _btnKapat.ImageOptions.SvgImage = Simgeler.Cizgi("x", renk.Metin);
        SekmeleriBoya();
        Invalidate(true);
    }

    // Fare imleci

    /// <summary>
    /// Fare üç saniye durursa imleç gizlenir. Konum yoklanır: hareket olayları formun üstündeki kontrollere gider.
    /// </summary>
    private void ImleciDenetle()
    {
        if (Cursor.Position != _imlecYeri || ActiveForm != this)
        {
            (_imlecYeri, _imlecZamani) = (Cursor.Position, Environment.TickCount64);
            ImleciGoster();
        }
        else if (!_imlecGizli && Environment.TickCount64 - _imlecZamani >= ImlecGizlemeMs)
        {
            _imlecGizli = true;
            Cursor.Hide();
        }
    }

    /// <summary>Windows gizleme sayısını tutar; her gizlemenin tam bir karşılığı olmalıdır.</summary>
    private void ImleciGoster()
    {
        if (!_imlecGizli)
            return;
        _imlecGizli = false;
        Cursor.Show();
    }
}
